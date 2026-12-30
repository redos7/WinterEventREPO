// From ServerHost/adapter, after configuring the adapter:
// c++ -std=c++20 -O2 -pthread -I build/adapter/_deps/luxonserver-src/src -I . tests/control_files_test.cpp -o control_files_test
#include "native_control_files.hpp"
#include <cassert>
#include <fcntl.h>
#include <poll.h>
#include <sys/stat.h>
#include <unistd.h>

namespace fs = std::filesystem;
using Files = NativeControlFiles;
using J = nlohmann::json;
using namespace std::chrono_literals;

static Files::State sample(int tick) {
  return {{{"rooms", J::array({J{{"room", "hall"}}})}},
          {std::make_shared<J>(J{{"tick", tick}})}};
}
static J read_json(const fs::path &path) {
  std::ifstream file(path);
  return J::parse(file);
}
template<class Predicate>
static void wait_until(Predicate ready) {
  for (int i = 0; i < 2000; ++i) {
    if (ready())
      return;
    std::this_thread::sleep_for(1ms);
  }
  throw std::runtime_error("Control worker timed out");
}
int main() {
  auto full = sample(1);
  full.worlds[0] = std::make_shared<J>(J::parse(R"({
    "tick":1,"players":[{"actor":7,"role":{"kind":"host"},"wing":0,"motor":[1,2]}],
    "quest":{"rooms":[{"id":"room1","gauge":0.9}]},"screen":{"films":["a","b"]}
  })"));
  auto view = full.summary()["rooms"][0]["native_world"];
  assert(view["quest"]["rooms"][0]["id"] == "room1");
  assert(view["players"][0]["role"]["kind"] == "host");
  assert(!view["players"][0].contains("motor"));
  assert(view["screen"]["films"] == 2);
  assert(std::move(full).assemble()["rooms"][0]["native_world"]["players"][0].contains("motor"));
  char temp[] = "/tmp/native-control-XXXXXX";
  fs::path root = mkdtemp(temp);
  fs::create_directory(root / "inbox");
  fs::create_directory(root / "outbox");
  auto state = root / "state.json";
  auto pipe = root / "state.json.tmp";

  // A full snapshot normally coalesces motion. A player entering, changing
  // outfit or leaving must reach the panel even without another periodic tick.
  {
    Files files(root);
    auto publish = [&](int tick, int actor, int finery, int fineries) {
      auto frame = sample(tick);
      J world = {{"tick", tick}, {"players", J::array()}};
      if (actor)
        world["players"].push_back({{"actor", actor}, {"name", "Pip"}, {"position", tick},
                                     {"finery", finery}, {"fineries", fineries}});
      frame.worlds.front() = std::make_shared<J>(std::move(world));
      files.publish(std::move(frame));
      wait_until([&] { return fs::exists(state) &&
          read_json(state)["rooms"][0]["native_world"]["tick"] == tick; });
    };
    publish(10, 0, 0, 0);
    publish(11, 7, 0, 0);
    publish(12, 7, 2, 0);
    publish(13, 7, 2, 1);
    publish(14, 8, 2, 1); // same name, different actor
    publish(15, 0, 0, 0);
    std::cout << "PASS full panel reflects joins, verified outfits, actor replacement and departures" << std::endl;
  }

  // Hold the first write on a full FIFO while the event loop publishes more
  // frames. Only the newest waiting frame should still own its world.
  assert(mkfifo(pipe.c_str(), 0600) == 0);
  int fd = open(pipe.c_str(), O_NONBLOCK | O_RDONLY);
  assert(fd >= 0);
  {
    Files files(root);
    auto large = sample(1);
    large.data["pad"] = std::string(1024 * 1024, 'x');
    files.publish(std::move(large));
    pollfd ready{fd, POLLIN, 0};
    assert(poll(&ready, 1, 2000) == 1);
    std::weak_ptr<const J> last;
    for (int i = 2; i <= 500; ++i) {
      auto next = sample(i);
      std::weak_ptr<const J> current = next.worlds.front();
      files.publish(std::move(next));
      assert(last.expired());
      last = current;
    }
    assert(!last.expired());
    char buf[65536];
    wait_until([&] { return read(fd, buf, sizeof(buf)) == 0; });
    close(fd);
  } // shutdown must finish the last write
  assert(read_json(state)["rooms"][0]["native_world"]["tick"] == 500);

  // An unavailable snapshot path should not jam RPC. No reexecution of
  // .pending files. A failed definitions write must not acknowledge success.
  fs::create_directory(pipe);
  fs::create_directory(root / "rooms.json.tmp");
  Files::save(root / "inbox" / "operation.json", {{"action", "create"}});
  {
    Files files(root);
    files.publish(sample(501));
    std::optional<Files::Command> request;
    wait_until([&] { return (request = files.take()).has_value(); });
    assert(request->id == "operation.json");
    assert(fs::exists(root / "inbox" / "operation.pending"));
    assert(!files.take());
    files.finish(Files::Reply{request->id, {{"ok", true}}, {}}, J::array());
    auto response = root / "outbox" / "operation.json";
    wait_until([&] { return fs::exists(response); });
    assert(read_json(response)["ok"] == false);
    fs::remove(pipe);
    fs::remove(root / "rooms.json.tmp");
    Files::save(root / "inbox" / "next.json", {{"action", "list"}});
    files.publish(sample(502));
    wait_until([&] { return (request = files.take()).has_value(); });
    assert(request->id == "next.json");
    files.finish(Files::Reply{request->id, nullptr, sample(503)}, J::array({"hall"}));
  }
  assert(read_json(root / "rooms.json") == J::array({"hall"}));
  assert(read_json(root / "outbox" / "next.json")["rooms"][0]["native_world"]["tick"] == 503);
  assert(read_json(root / "summary.json")["rooms"][0]["native_world"]["tick"] == 502);
  assert(fs::is_empty(root / "inbox"));
  fs::remove_all(root);
}
