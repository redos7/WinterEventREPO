#pragma once
#include "json.hpp"
#include <cerrno>
#include <chrono>
#include <fcntl.h>
#include <functional>
#include <iostream>
#include <map>
#include <utility>
#include <vector>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>
#include <cstring>
// Linux has neither getpeereid nor SO_NOSIGPIPE: the same peer check through SO_PEERCRED, and
// MSG_NOSIGNAL on every send instead of the socket option. macOS keeps its calls unchanged.
#if defined(__linux__)
inline int native_peer_uid(int fd, uid_t *uid) {
  struct ucred cred {};
  socklen_t len = sizeof(cred);
  if (getsockopt(fd, SOL_SOCKET, SO_PEERCRED, &cred, &len) < 0)
    return -1;
  *uid = cred.uid;
  return 0;
}
constexpr int NATIVE_SEND_FLAGS = MSG_NOSIGNAL;
#else
inline int native_peer_uid(int fd, uid_t *uid) {
  gid_t gid;
  return getpeereid(fd, uid, &gid);
}
constexpr int NATIVE_SEND_FLAGS = 0;
#endif
// One private multiplexed connection to the Rust process for all native rooms.
// The Luxon event loop owns this object and every completion callback.
class NativeWire {
  using J = nlohmann::json;
  using Clock = std::chrono::steady_clock;
  int fd = -1;
  uint64_t seq = 0;
  std::string path, tx, rx;
  Clock::time_point lastConnect{}, lastReply{}, lastPing{};
  std::map<uint64_t, std::function<void(J)>> pending;
  // Queue policy (bounded, sheds stale per-player state instead of dropping everyone).
  // A movement input is the only request that a newer one from the same player replaces: the transport
  // already carries inputs unreliably and the client repeats its recent ticks, so a lost input is a lost
  // packet, not lost state. While the wire is behind (tx >= INPUT_TX_WATER or pending >= INPUT_PENDING_WATER)
  // inputs are not written; each player keeps only the newest one in `held` (an older one is shed) and the
  // held inputs go out once the wire has room again. Every other request (join, leave, action, snapshot,
  // ping, control) is always queued in order; the hard caps below are the memory bound for those and for a
  // world that stopped reading — a liveness failure (reply_timeout 3 s) normally comes first.
  static constexpr size_t INPUT_TX_WATER = 262144, INPUT_PENDING_WATER = 4096;
  static constexpr size_t HARD_TX = 4194304, HARD_PENDING = 16384, RX_READ_AHEAD = 1048576;
  struct Held {
    J command;
    std::function<void(J)> completion;
  };
  std::map<std::pair<std::string, int64_t>, Held> held;
  std::vector<std::pair<std::string, int64_t>> heldOrder;
  uint64_t shed = 0, shedLogged = 0;
  Clock::time_point lastShedLog{};
  bool behind() const {
    return tx.size() >= INPUT_TX_WATER || pending.size() >= INPUT_PENDING_WATER;
  }
  void write(J command, std::function<void(J)> completion) {
    J j = {{"v", 1}, {"id", ++seq}, {"command", std::move(command)}};
    auto bytes = j.dump() + "\n";
    if (bytes.size() > 65536 || tx.size() + bytes.size() > HARD_TX ||
        pending.size() >= HARD_PENDING) {
      reset("backpressure");
      return;
    }
    tx += bytes;
    pending.emplace(seq, std::move(completion));
  }
  void flushHeld() {
    size_t i = 0;
    for (; i < heldOrder.size() && fd >= 0 && !behind(); i++) {
      auto it = held.find(heldOrder[i]);
      if (it == held.end())
        continue;
      auto h = std::move(it->second);
      held.erase(it);
      write(std::move(h.command), std::move(h.completion));
    }
    if (fd >= 0)
      heldOrder.erase(heldOrder.begin(), heldOrder.begin() + i);
    if (shed != shedLogged && Clock::now() - lastShedLog > std::chrono::seconds(5)) {
      std::cerr << "NATIVE wire shed stale_inputs=" << shed - shedLogged << " total=" << shed
                << " held=" << held.size() << " pending=" << pending.size() << " tx=" << tx.size()
                << std::endl;
      shedLogged = shed;
      lastShedLog = Clock::now();
    }
  }

public:
  std::function<void()> onLost;
  explicit NativeWire(std::string p) : path(std::move(p)) {}
  ~NativeWire() {
    if (fd >= 0)
      close(fd);
  }
  bool connected() const { return fd >= 0; }
  size_t debugHeld() const { return held.size(); }
  size_t debugTx() const { return tx.size(); }
  size_t debugPending() const { return pending.size(); }
  uint64_t debugShed() const { return shed; }
  void reset(const char *reason = "explicit") {
    std::cerr << "NATIVE wire reset reason=" << reason
              << " pending=" << pending.size() << " tx=" << tx.size()
              << " rx=" << rx.size() << " reply_age_ms="
              << std::chrono::duration_cast<std::chrono::milliseconds>(
                     Clock::now() - lastReply)
                     .count()
              << std::endl;
    if (fd >= 0)
      close(fd);
    fd = -1;
    tx.clear();
    rx.clear();
    pending.clear();
    held.clear();
    heldOrder.clear();
    if (onLost)
      onLost();
  }
  void request(J command, std::function<void(J)> completion = {}) {
    if (fd < 0)
      return;
    if (command.value("op", "") == "input" && command.contains("room") && command.contains("actor") &&
        (!held.empty() || behind())) {
      std::pair<std::string, int64_t> key{command.value("room", ""), command["actor"].get<int64_t>()};
      auto it = held.find(key);
      if (it != held.end()) {
        shed++; // the older input of this player never reached the world: superseded, like a lost packet
        it->second = Held{std::move(command), std::move(completion)};
      } else {
        held.emplace(key, Held{std::move(command), std::move(completion)});
        heldOrder.push_back(std::move(key));
      }
      return;
    }
    write(std::move(command), std::move(completion));
  }
  // Also used at the end of a control tick. Do not wait another scheduler
  // interval before publishing a snapshot request made during this tick.
  void flush() {
    if (fd < 0)
      return;
    flushHeld();
    if (fd < 0 || tx.empty())
      return;
    auto n = send(fd, tx.data(), tx.size(), NATIVE_SEND_FLAGS);
    if (n > 0)
      tx.erase(0, n);
    else if (n < 0 && errno != EAGAIN && errno != EWOULDBLOCK && errno != EINTR)
      reset("write_error");
  }
  void pump() {
    if (fd < 0) {
      if (Clock::now() - lastConnect < std::chrono::milliseconds(250))
        return;
      lastConnect = Clock::now();
      if (path.size() >= sizeof(sockaddr_un::sun_path))
        throw std::runtime_error("IPC path too long");
      fd = socket(AF_UNIX, SOCK_STREAM, 0);
      if (fd < 0)
        return;
      sockaddr_un addr{};
      addr.sun_family = AF_UNIX;
      strcpy(addr.sun_path, path.c_str());
      if (connect(fd, reinterpret_cast<sockaddr *>(&addr), sizeof(addr)) < 0) {
        close(fd);
        fd = -1;
        return;
      }
      uid_t uid;
      if (native_peer_uid(fd, &uid) < 0 || uid != geteuid()) {
        reset("wrong_uid");
        return;
      }
      fcntl(fd, F_SETFL, fcntl(fd, F_GETFL) | O_NONBLOCK);
#if defined(SO_NOSIGPIPE)
      int yes = 1;
      setsockopt(fd, SOL_SOCKET, SO_NOSIGPIPE, &yes, sizeof(yes));
#endif
      // The world answers with the whole room twenty times a second: far more than the 8 KB a
      // local socket holds by default.
      int room = 2 * 1024 * 1024;
      setsockopt(fd, SOL_SOCKET, SO_RCVBUF, &room, sizeof(room));
      setsockopt(fd, SOL_SOCKET, SO_SNDBUF, &room, sizeof(room));
      lastReply = Clock::now();
    }
    flush();
    if (fd < 0)
      return;
    char buffer[65536];
    // Read at most ~1 MB ahead per pass (the rest waits in the socket); everything read is parsed below.
    for (int i = 0; i < 32 && rx.size() < RX_READ_AHEAD; i++) {
      auto n = recv(fd, buffer, sizeof(buffer), 0);
      if (n > 0)
        rx.append(buffer, n);
      else if (n == 0) {
        reset("backend_closed");
        return;
      } else if (errno == EAGAIN || errno == EWOULDBLOCK)
        break;
      else {
        reset("read_error");
        return;
      }
      if (rx.size() > 2097152) {
        reset("receive_limit");
        return;
      }
    }
    // Every reply that has arrived is handled now: answered requests must leave `pending` as fast as
    // they come back, however rarely this loop gets the CPU.
    size_t start = 0;
    struct Consume {
      std::string &rx;
      size_t &start;
      ~Consume() { rx.erase(0, std::min(start, rx.size())); } // reset() may have cleared rx
    } consume{rx, start};
    while (fd >= 0) {
      auto end = rx.find('\n', start);
      if (end == std::string::npos)
        break;
      auto line = rx.substr(start, end - start);
      start = end + 1;
      try {
        auto j = J::parse(line);
        if (j.value("v", 0) != 1 || !j.contains("id")) {
          reset("bad_version");
          return;
        }
        auto it = pending.find(j.at("id").get<uint64_t>());
        if (it == pending.end()) {
          reset("unknown_reply");
          return;
        }
        auto callback = std::move(it->second);
        pending.erase(it);
        lastReply = Clock::now();
        if (callback)
          callback(std::move(j));
      } catch (const std::exception &e) {
        std::cerr << "NATIVE bridge callback type=" << typeid(e).name()
                  << " what=" << e.what() << std::endl;
        reset("parse_or_callback");
        return;
      }
    }
    if (fd >= 0 && Clock::now() - lastReply > std::chrono::seconds(3)) {
      reset("reply_timeout");
      return;
    }
    if (fd >= 0 && Clock::now() - lastPing > std::chrono::milliseconds(500)) {
      lastPing = Clock::now();
      request({{"op", "ping"}});
    }
  }
};
