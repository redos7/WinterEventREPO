#pragma once
#include "json.hpp"
#include <cerrno>
#include <chrono>
#include <fcntl.h>
#include <functional>
#include <iostream>
#include <map>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>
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

public:
  std::function<void()> onLost;
  explicit NativeWire(std::string p) : path(std::move(p)) {}
  ~NativeWire() {
    if (fd >= 0)
      close(fd);
  }
  bool connected() const { return fd >= 0; }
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
    if (onLost)
      onLost();
  }
  void request(J command, std::function<void(J)> completion = {}) {
    if (fd < 0)
      return;
    J j = {{"v", 1}, {"id", ++seq}, {"command", std::move(command)}};
    auto bytes = j.dump() + "\n";
    if (bytes.size() > 65536 || tx.size() + bytes.size() > 1048576 ||
        pending.size() >= 2048) {
      reset("backpressure");
      return;
    }
    tx += bytes;
    pending.emplace(seq, std::move(completion));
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
      gid_t gid;
      if (getpeereid(fd, &uid, &gid) < 0 || uid != geteuid()) {
        reset("wrong_uid");
        return;
      }
      fcntl(fd, F_SETFL, fcntl(fd, F_GETFL) | O_NONBLOCK);
      int yes = 1;
      setsockopt(fd, SOL_SOCKET, SO_NOSIGPIPE, &yes, sizeof(yes));
      lastReply = Clock::now();
    }
    if (!tx.empty()) {
      auto n = send(fd, tx.data(), tx.size(), 0);
      if (n > 0)
        tx.erase(0, n);
      else if (n < 0 && errno != EAGAIN && errno != EWOULDBLOCK) {
        reset("write_error");
        return;
      }
    }
    char buffer[16384];
    for (int i = 0; i < 32; i++) {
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
    for (int i = 0; i < 128 && fd >= 0; i++) {
      auto end = rx.find('\n');
      if (end == std::string::npos)
        break;
      auto line = rx.substr(0, end);
      rx.erase(0, end + 1);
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
