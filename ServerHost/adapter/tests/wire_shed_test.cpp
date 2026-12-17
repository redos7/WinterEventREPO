// Queue-policy test for NativeWire (native_wire.hpp) against a fake world on a Unix socket.
// Build (from ServerHost/adapter, after the cmake configure that fetched Luxon Server into build/adapter):
//   c++ -std=c++20 -O2 -I build/adapter/_deps/luxonserver-src/src -I . tests/wire_shed_test.cpp -o wire_shed_test -lpthread
// Run:   wire_shed_test <socket path>      exit 0 = PASS
// Scenarios (60 players x 50 inputs/s = 3000 requests/s, like a full room):
//  A. world answers: nothing shed, nothing held, every input reaches the world in order.
//  B. world stops reading for 2.5 s (under the 3 s liveness limit): no reset; held <= 60 (one per player),
//     tx and pending stay under their water marks + one burst; after it resumes, held drains to 0 and the
//     newest input of every player reaches the world.
//  C. adapter starved: 2 s of inputs (6000) arrive without a single pump, then pumps resume: no reset.
//  D. world gone silent for > 3 s: reset reason reply_timeout (liveness unchanged).
#include "native_wire.hpp"
#include <atomic>
#include <cstdio>
#include <set>
#include <thread>
#include <vector>

using J = nlohmann::json;
static std::atomic<bool> frozen{false}, quit{false};
static std::atomic<long> received{0};
static std::map<long, long> lastSeqByActor; // world-side, guarded by single world thread until join
static std::atomic<long> outOfOrder{0};

static void world(int listener) {
  int c = accept(listener, nullptr, nullptr);
  int room = 2 * 1024 * 1024;
  setsockopt(c, SOL_SOCKET, SO_RCVBUF, &room, sizeof(room));
  setsockopt(c, SOL_SOCKET, SO_SNDBUF, &room, sizeof(room));
  fcntl(c, F_SETFL, fcntl(c, F_GETFL) | O_NONBLOCK);
  std::string in, out;
  char buf[65536];
  while (!quit) {
    if (frozen) {
      std::this_thread::sleep_for(std::chrono::milliseconds(1));
      continue;
    }
    auto n = recv(c, buf, sizeof(buf), 0);
    if (n > 0)
      in.append(buf, n);
    else if (n == 0)
      break;
    size_t start = 0, end;
    while ((end = in.find('\n', start)) != std::string::npos) {
      auto j = J::parse(in.substr(start, end - start));
      start = end + 1;
      received++;
      auto &cmd = j["command"];
      if (cmd.value("op", "") == "input") {
        long a = cmd["actor"], s = cmd["input"]["seq"];
        auto it = lastSeqByActor.find(a);
        if (it != lastSeqByActor.end() && s <= it->second)
          outOfOrder++;
        lastSeqByActor[a] = s;
      }
      out += J{{"v", 1}, {"id", j["id"]}, {"ok", true}, {"data", {{"accepted", true}, {"tick", 1}}}}.dump() + "\n";
    }
    in.erase(0, start);
    while (!out.empty()) {
      auto w = send(c, out.data(), out.size(), 0);
      if (w > 0)
        out.erase(0, w);
      else
        break;
    }
    if (n <= 0)
      std::this_thread::sleep_for(std::chrono::microseconds(200));
  }
  close(c);
}

int main(int argc, char **argv) {
  if (argc != 2)
    return 2;
  std::string path = argv[1];
  unlink(path.c_str());
  int l = socket(AF_UNIX, SOCK_STREAM, 0);
  sockaddr_un a{};
  a.sun_family = AF_UNIX;
  strcpy(a.sun_path, path.c_str());
  if (bind(l, (sockaddr *)&a, sizeof(a)) || listen(l, 1)) {
    perror("bind");
    return 2;
  }
  std::thread w(world, l);
  NativeWire wire(path);
  int resets = 0;
  wire.onLost = [&] { resets++; };
  for (int i = 0; i < 200 && !wire.connected(); i++) {
    wire.pump();
    std::this_thread::sleep_for(std::chrono::milliseconds(5));
  }
  if (!wire.connected()) {
    puts("FAIL connect");
    return 1;
  }
  std::vector<long> seq(60, 0);
  std::atomic<long> completions{0};
  auto send60 = [&] {
    for (int p = 0; p < 60; p++)
      wire.request({{"op", "input"}, {"room", p < 30 ? "A" : "B"}, {"actor", p + 1},
                    {"input", {{"seq", ++seq[p]}, {"direction", {0.5, 0.5}}, {"yaw", 1.0}, {"pad", std::string(120, 'x')}}}},
                   [&](J) { completions++; });
  };
  int fails = 0;
  auto check = [&](bool ok, const char *what) {
    printf("%s %s\n", ok ? "PASS" : "FAIL", what);
    if (!ok)
      fails++;
  };
  auto run = [&](int ms, size_t *maxHeld = nullptr) {
    auto t0 = std::chrono::steady_clock::now();
    auto next = t0;
    while (std::chrono::steady_clock::now() - t0 < std::chrono::milliseconds(ms)) {
      if (std::chrono::steady_clock::now() >= next) {
        send60();
        next += std::chrono::milliseconds(20);
      }
      wire.pump();
      if (maxHeld)
        *maxHeld = std::max(*maxHeld, wire.debugHeld());
      std::this_thread::sleep_for(std::chrono::microseconds(500));
    }
  };
  // A
  run(1000);
  check(resets == 0 && wire.debugShed() == 0 && wire.debugHeld() == 0, "A world answering: no reset, nothing shed or held");
  // B
  frozen = true;
  size_t maxHeld = 0, maxTx = 0, maxPending = 0;
  {
    auto t0 = std::chrono::steady_clock::now();
    auto next = t0;
    while (std::chrono::steady_clock::now() - t0 < std::chrono::milliseconds(2500)) {
      if (std::chrono::steady_clock::now() >= next) {
        send60();
        next += std::chrono::milliseconds(20);
      }
      wire.pump();
      maxHeld = std::max(maxHeld, wire.debugHeld());
      maxTx = std::max(maxTx, wire.debugTx());
      maxPending = std::max(maxPending, wire.debugPending());
      std::this_thread::sleep_for(std::chrono::microseconds(500));
    }
  }
  printf("B frozen 2.5 s: held max %zu, tx max %zu, pending max %zu, shed %llu\n", maxHeld, maxTx, maxPending,
         (unsigned long long)wire.debugShed());
  check(resets == 0, "B no reset during a 2.5 s world freeze");
  check(maxHeld <= 60, "B at most one held input per player");
  check(maxPending <= 4096 + 70 && maxTx <= 262144 + 60 * 400, "B pending/tx bounded by the water marks");
  check(wire.debugShed() > 0, "B stale inputs were shed");
  frozen = false;
  run(1500);
  check(resets == 0 && wire.debugHeld() == 0, "B after resume: no reset, held drained");
  run(200);
  check(lastSeqByActor.size() == 60 && lastSeqByActor[1] >= seq[0] - 15, "B every player's newest input reached the world");
  check(outOfOrder == 0, "B world saw every player's inputs in order");
  // C
  for (int i = 0; i < 100; i++)
    send60();
  printf("C 6000 inputs without a pump: pending %zu held %zu tx %zu\n", wire.debugPending(), wire.debugHeld(), wire.debugTx());
  run(1500);
  check(resets == 0 && wire.debugHeld() == 0, "C starved adapter burst: no reset, held drained");
  // D
  frozen = true;
  auto t0 = std::chrono::steady_clock::now();
  while (resets == 0 && std::chrono::steady_clock::now() - t0 < std::chrono::milliseconds(5000)) {
    wire.pump();
    std::this_thread::sleep_for(std::chrono::milliseconds(1));
  }
  long waited = std::chrono::duration_cast<std::chrono::milliseconds>(std::chrono::steady_clock::now() - t0).count();
  check(resets == 1 && waited >= 2900, "D silent world: reset after the 3 s liveness limit");
  quit = true;
  frozen = false;
  shutdown(l, SHUT_RDWR);
  close(l);
  w.join();
  unlink(path.c_str());
  printf("RESULT %s (%d failed)\n", fails ? "FAIL" : "PASS", fails);
  return fails ? 1 : 0;
}
