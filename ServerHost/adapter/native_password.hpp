#pragma once
// Optional per-room password, checked when a Photon peer asks to join the native room on the GameServer (op 226/227):
// a refused peer never becomes an actor, so it never sees the world, voice or a join event.
//
// Storage: control/room-passwords.json (0600), one salted PBKDF2-HMAC-SHA256 record per room. The panel computes the
// record; this adapter only stores and verifies it. Plaintext is never written, logged or sent anywhere. The world
// (Rust) never sees any of it, and rooms.json is unchanged, so worlds and older adapters read their files as before
// (an older adapter simply has no passwords: rolling the adapter back OPENS password rooms).
//
// The client sends the password in JoinGame's player properties under the string key "native_password"; the module
// strips those properties to the nickname before Luxon stores them, as it always has.
#include "json.hpp"
#include <mbedtls/md.h>
#include <mbedtls/pkcs5.h>
#include <chrono>
#include <cstdio>
#include <fcntl.h>
#include <filesystem>
#include <fstream>
#include <map>
#include <optional>
#include <string>
#include <sys/stat.h>
#include <unistd.h>
#include <vector>

class RoomPasswords {
public:
  using J = nlohmann::json;
  using Clock = std::chrono::steady_clock;
  // Refusal codes the client can tell apart (OperationResponse return_code). Chosen outside Photon's own error range
  // (32736..32767) and away from its negative codes; the published client shows only the debug message.
  static constexpr short Required = 32601, Wrong = 32602, Throttled = 32603;
  enum class Verdict { Open, Pass, Required, Wrong, Throttled };
  struct Result {
    Verdict verdict = Verdict::Open;
    int retry_after = 0; // seconds, for Throttled
  };

  static RoomPasswords &instance() {
    static RoomPasswords one;
    return one;
  }
  void load(const std::filesystem::path &file) {
    path = file;
    records.clear();
    if (!std::filesystem::exists(path))
      return;
    std::ifstream f(path);
    J all;
    f >> all;
    if (!all.is_object() || all.value("version", 0) != 1 || !all.contains("rooms") || !all.at("rooms").is_object())
      throw std::runtime_error("Invalid room password file");
    for (auto &[room, record] : all.at("rooms").items())
      if (valid(record))
        records[room] = record;
      else
        throw std::runtime_error("Invalid room password record");
    std::filesystem::permissions(path, std::filesystem::perms::owner_read | std::filesystem::perms::owner_write);
  }
  bool locked(const std::string &room) const { return records.contains(room); }
  // Validates a record from the panel: {"kdf":"pbkdf2-sha256","iterations":N,"salt":hex,"hash":hex}.
  static bool valid(const J &r) {
    if (!r.is_object() || r.value("kdf", "") != "pbkdf2-sha256")
      return false;
    if (!r.contains("iterations") || !r.at("iterations").is_number_integer())
      return false;
    auto n = r.at("iterations").get<int64_t>();
    if (n < 1000 || n > 20000) // verified on the event loop: see the cost note below
      return false;
    auto salt = unhex(r.value("salt", "")), hash = unhex(r.value("hash", ""));
    return salt && salt->size() >= 16 && salt->size() <= 64 && hash && hash->size() == 32;
  }
  void set(const std::string &room, const J &record) {
    if (!valid(record))
      throw std::runtime_error("Invalid password record");
    J clean = {{"kdf", "pbkdf2-sha256"},
               {"iterations", record.at("iterations")},
               {"salt", record.at("salt")},
               {"hash", record.at("hash")},
               {"set_at", std::chrono::duration_cast<std::chrono::seconds>(
                              std::chrono::system_clock::now().time_since_epoch()).count()}};
    auto previous = records;
    records[room] = clean;
    try { save(); } catch (...) { records = previous; throw; }
  }
  void clear(const std::string &room) {
    if (!records.contains(room))
      return;
    auto previous = records;
    records.erase(room);
    try { save(); } catch (...) { records = previous; throw; }
  }
  // Admission. `key` identifies the asker (source IP, and IP + Photon user id); `given` is empty when none was sent.
  Result check(const std::string &room, const std::string &ip, const std::string &user,
               const std::optional<std::string> &given) {
    auto found = records.find(room);
    if (found == records.end())
      return {Verdict::Open, 0};
    if (!given || given->empty())
      return {Verdict::Required, 0};
    if (given->size() > 128)
      return refuse(ip, user);
    auto now = Clock::now();
    prune(now);
    auto &u = bucket(per_user, ip + "|" + user, UserBurst, now, UserRate);
    auto &a = bucket(per_ip, ip, IpBurst, now, IpRate);
    refill(global, GlobalBurst, GlobalRate, now);
    if (u.tokens < 1 || a.tokens < 1) {
      double need = std::max(u.tokens < 1 ? (1 - u.tokens) / UserRate : 0.0, a.tokens < 1 ? (1 - a.tokens) / IpRate : 0.0);
      return {Verdict::Throttled, int(std::ceil(need))};
    }
    if (global.tokens < 1)
      return {Verdict::Throttled, 1};
    global.tokens -= 1;
    if (matches(found->second, *given))
      return {Verdict::Pass, 0};
    u.tokens -= 1;
    a.tokens -= 1;
    return {Verdict::Wrong, 0};
  }
  static std::string message(Verdict v, int retry_after) {
    // Read as-is by the published client ("Native join failed: <this>") and shown by the new one in its own words.
    switch (v) {
    case Verdict::Required:
      return "This room has a password. Update Starlight Cabaret to the latest version to enter it. / "
             "\xD0\x92 \xD0\xBA\xD0\xBE\xD0\xBC\xD0\xBD\xD0\xB0\xD1\x82\xD0\xB5 \xD0\xBF\xD0\xB0\xD1\x80\xD0\xBE\xD0\xBB\xD1\x8C: "
             "\xD0\xBE\xD0\xB1\xD0\xBD\xD0\xBE\xD0\xB2\xD0\xB8\xD1\x82\xD0\xB5 Starlight Cabaret, \xD1\x87\xD1\x82\xD0\xBE\xD0\xB1\xD1\x8B "
             "\xD0\xB2\xD0\xBE\xD0\xB9\xD1\x82\xD0\xB8.";
    case Verdict::Wrong:
      return "Wrong room password. / \xD0\x9D\xD0\xB5\xD0\xB2\xD0\xB5\xD1\x80\xD0\xBD\xD1\x8B\xD0\xB9 \xD0\xBF\xD0\xB0\xD1\x80\xD0\xBE\xD0\xBB\xD1\x8C "
             "\xD0\xBA\xD0\xBE\xD0\xBC\xD0\xBD\xD0\xB0\xD1\x82\xD1\x8B.";
    case Verdict::Throttled:
      return "Too many password attempts; try again in " + std::to_string(std::max(1, retry_after)) +
             " s. / \xD0\xA1\xD0\xBB\xD0\xB8\xD1\x88\xD0\xBA\xD0\xBE\xD0\xBC \xD0\xBC\xD0\xBD\xD0\xBE\xD0\xB3\xD0\xBE "
             "\xD0\xBF\xD0\xBE\xD0\xBF\xD1\x8B\xD1\x82\xD0\xBE\xD0\xBA, \xD0\xBF\xD0\xBE\xD0\xB4\xD0\xBE\xD0\xB6\xD0\xB4\xD0\xB8\xD1\x82\xD0\xB5 " +
             std::to_string(std::max(1, retry_after)) + " \xD1\x81.";
    default:
      return "";
    }
  }
  static short code(Verdict v) {
    return v == Verdict::Required ? Required : v == Verdict::Wrong ? Wrong : Throttled;
  }

private:
  struct Bucket {
    double tokens;
    Clock::time_point at;
  };
  // Failures only: a right password never spends. Per asker (address + nickname): 5, then one every 20 s; per address
  // (players behind one NAT or tunnel share it): 30, then one every 4 s. Key derivations in all: 5 a second. Each runs
  // on Luxon's event loop: 5000 PBKDF2-SHA256 rounds cost ~5 ms on an M-series core (20000 cost 20 ms = one world
  // update), so a flood of guesses can take at most ~25 ms a second from the room.
  static constexpr double UserBurst = 5, UserRate = 1.0 / 20, IpBurst = 30, IpRate = 1.0 / 4, GlobalBurst = 5,
                          GlobalRate = 5;
  std::filesystem::path path = "control/room-passwords.json";
  std::map<std::string, J> records;
  std::map<std::string, Bucket> per_user, per_ip;
  Bucket global{GlobalBurst, Clock::now()};

  static void refill(Bucket &b, double burst, double rate, Clock::time_point now) {
    b.tokens = std::min(burst, b.tokens + rate * std::chrono::duration<double>(now - b.at).count());
    b.at = now;
  }
  static Bucket &bucket(std::map<std::string, Bucket> &m, const std::string &key, double burst, Clock::time_point now,
                        double rate) {
    auto [it, added] = m.try_emplace(key, Bucket{burst, now});
    refill(it->second, burst, rate, now);
    return it->second;
  }
  void prune(Clock::time_point now) {
    auto sweep = [now](std::map<std::string, Bucket> &m, double burst, double rate) {
      if (m.size() < 4096)
        return;
      for (auto it = m.begin(); it != m.end();) {
        refill(it->second, burst, rate, now);
        it = it->second.tokens >= burst ? m.erase(it) : std::next(it);
      }
    };
    sweep(per_user, UserBurst, UserRate);
    sweep(per_ip, IpBurst, IpRate);
  }
  Result refuse(const std::string &ip, const std::string &user) {
    auto now = Clock::now();
    bucket(per_user, ip + "|" + user, UserBurst, now, UserRate).tokens -= 1;
    bucket(per_ip, ip, IpBurst, now, IpRate).tokens -= 1;
    return {Verdict::Wrong, 0};
  }
  static std::optional<std::vector<unsigned char>> unhex(const std::string &s) {
    if (s.size() % 2)
      return std::nullopt;
    std::vector<unsigned char> out;
    for (size_t i = 0; i < s.size(); i += 2) {
      auto v = [](char c) -> int {
        return c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : -1;
      };
      int hi = v(s[i]), lo = v(s[i + 1]);
      if (hi < 0 || lo < 0)
        return std::nullopt;
      out.push_back((unsigned char)(hi * 16 + lo));
    }
    return out;
  }
  static bool matches(const J &record, const std::string &given) {
    auto salt = *unhex(record.at("salt")), want = *unhex(record.at("hash"));
    unsigned char got[32];
    if (mbedtls_pkcs5_pbkdf2_hmac_ext(MBEDTLS_MD_SHA256, (const unsigned char *)given.data(), given.size(), salt.data(),
                                      salt.size(), (unsigned)record.at("iterations").get<int64_t>(), sizeof got, got) != 0)
      return false;
    unsigned char diff = 0; // constant time: every byte is compared
    for (size_t i = 0; i < sizeof got; i++)
      diff |= got[i] ^ want[i];
    return diff == 0;
  }
  void save() {
    J all = {{"version", 1}, {"rooms", J::object()}};
    for (auto &[room, record] : records)
      all["rooms"][room] = record;
    auto tmp = path;
    tmp += ".tmp";
    std::string text = all.dump(2);
    int fd = ::open(tmp.c_str(), O_WRONLY | O_CREAT | O_TRUNC, 0600);
    if (fd < 0)
      throw std::runtime_error("Room password file write failed");
    ::fchmod(fd, 0600);
    bool ok = ::write(fd, text.data(), text.size()) == (ssize_t)text.size() && ::fsync(fd) == 0;
    ::close(fd);
    if (!ok)
      throw std::runtime_error("Room password file write failed");
    std::filesystem::rename(tmp, path);
  }
};
