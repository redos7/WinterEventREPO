// From adapter/: c++ -std=c++20 -I build/adapter/_deps/luxonserver-src/src -I . tests/replication_test.cpp -o replication_test
#include "replication.hpp"
#include <cassert>
#include <map>
#include <vector>
using namespace std::chrono_literals;
using replication::Json;
using replication::Clock;

static void refresh_test() {
  struct Session {
    bool ready = true, patch = true, outgrown = false;
    Clock::time_point refresh{};
  };
  std::map<int, Session> sessions;
  for (int i = 1; i <= 60; ++i) sessions[i] = {};
  sessions[61].ready = false;
  sessions[62].patch = false;
  sessions[63].outgrown = true;
  replication::Refresh scheduler;
  std::vector<int> counts(61);
  auto start = Clock::time_point{} + 20s;
  auto last = start - 1s;
  for (auto now = start; now < start + 60s; now += 20ms) {
    auto actor = scheduler.due(sessions, now);
    if (!actor) continue;
    assert(actor > 0 && actor <= 60);
    assert(now - last >= 300ms);
    ++counts[actor];
    sessions.at(actor).refresh = now + 20s;
    scheduler.sent(now, 88000);
    last = now;
  }
  for (int i = 1; i <= 60; ++i) assert(counts[i] == 3);
  scheduler.sent(last, 640000);
  assert(scheduler.available == last + 2s);
  assert(!replication::poll_due(false, false, false, 999ms));
  assert(replication::poll_due(false, false, false, 1s));
  assert(replication::poll_due(false, false, true, 1ms));
  assert(replication::poll_due(true, false, false, 10ms));
  assert(!replication::poll_due(true, true, true, 10ms));
}

static void sparse_test() {
  Json before = Json::parse(R"({
    "quest":{"rooms":[{"id":"a","g":0},{"id":"b","g":1}],"scores":[1,2,3]},
    "screen":{"at":5,"catalog":["a","b"]},
    "properties":{"a":0,"b":1}
  })");
  Json after = before;
  after["quest"]["rooms"][1]["g"] = 2;
  after["screen"]["at"] = 10;
  after["properties"]["a"] = nullptr;
  Json delta = {{"set",after}};
  replication::sparse(delta, before);
  assert(!delta.contains("set"));
  assert(delta.at("quest_rooms").size() == 1);
  assert(!delta.at("merge").at("screen").contains("catalog"));
  assert(!delta.at("merge").contains("quest"));
  Json client = before;
  for (auto &[key, fields] : delta.at("merge").items())
    for (auto &[name, value] : fields.items()) client[key][name] = value;
  for (auto &item : delta.at("quest_rooms"))
    client["quest"]["rooms"][item[0].get<size_t>()] = item[1];
  assert(client == after);
  std::swap(after["quest"]["rooms"][0], after["quest"]["rooms"][1]);
  after["properties"].erase("b");
  after["properties"]["c"] = 3;
  delta = {{"set",after}};
  replication::sparse(delta, before);
  assert(!delta.contains("quest_rooms"));
  assert(delta.at("merge").at("quest").at("rooms") == after["quest"]["rooms"]);
  assert(delta.at("set").at("properties") == after["properties"]);
}

static void owner_test() {
  Json data = {{"epoch",1},{"tick",22}};
  Json p = {{"actor",4},{"launch",false},{"hand_prop",{1,2,3}},{"motor",{4,5}},{"costume",55}};
  auto owner = Json::parse(replication::owner_frame(data, p, true)).at("player");
  assert(owner.at("launch") == false && owner.at("hand_prop") == p["hand_prop"]);
  assert(!owner.contains("costume"));
  assert(Json::parse(replication::owner_frame(data,p,false)).at("player") == p);
  p["hand_prop"] = std::vector<double>(150,1.123456789);
  auto packet = replication::owner_frame(data,p,true);
  assert(packet.size() <= 1150);
  owner = Json::parse(packet).at("player");
  assert(owner.at("motor") == p["motor"] && owner.contains("launch"));
  assert(!owner.contains("hand_prop"));
}

int main() {
  refresh_test();
  sparse_test();
  owner_test();
}
