#pragma once
#include "json.hpp"
#include <chrono>
#include <string>
#include <algorithm>
#include <cstdint>
#include <cmath>

// Transport policy shared with the standalone replication test. All time is monotonic.
namespace replication {
using Json = nlohmann::json;
using Clock = std::chrono::steady_clock;
using namespace std::chrono_literals;

// NC03's five unused flag bits carry head pitch. Zero means the old sender
// supplied no angle. Keep all 15 bytes per player and all three posture bits.
inline uint8_t pose_flags(bool crouched, bool riding, bool tumbling, double pitch) {
  const int angle = 16 + int(std::lround(std::clamp(pitch, -90., 90.) / 6.));
  return uint8_t((angle << 3) | (crouched ? 1 : 0) | (riding ? 2 : 0) | (tumbling ? 4 : 0));
}

struct Refresh {
  // Keep joins immediate. Spread catch-up even if sixty sessions joined together
  // or the event loop has just resumed after a stall. A large snapshot buys a
  // longer quiet period, targeting at most 320 kB/s of refresh payload per room.
  Clock::time_point available{};
  template<class Sessions>
  int due(const Sessions &sessions, Clock::time_point now) const {
    if (now < available) return 0;
    int actor = 0;
    auto oldest = now;
    for (const auto &[id, s] : sessions) {
      if (s.ready && s.patch && !s.outgrown && s.refresh <= oldest) {
        oldest = s.refresh;
        actor = id;
      }
    }
    return actor;
  }
  void sent(Clock::time_point now, size_t bytes) {
    available = now + std::max(300ms, std::chrono::milliseconds((bytes + 319) / 320));
  }
};

inline bool poll_due(bool occupied, bool pending, bool wake,
                     Clock::duration elapsed) {
  if (pending) return elapsed >= 1s;
  return wake || elapsed >= (occupied ? 10ms : 1s);
}

// Large, mostly static objects: fields use absolute replacements. Quest room
// indices are valid only while the ordered IDs match the last full baseline.
inline void sparse(Json &patch, const Json &before) {
  auto set = patch.find("set");
  if (set == patch.end()) return;
  for (const char *group : {"quest", "screen", "properties"}) {
    auto next = set->find(group);
    auto prev = before.find(group);
    if (next == set->end() || prev == before.end() ||
        !next->is_object() || !prev->is_object() || next->size() != prev->size()) continue;
    bool compatible = true;
    Json fields = Json::object();
    Json rooms = Json::array();
    for (const auto &[name, value] : next->items()) {
      auto old = prev->find(name);
      if (old == prev->end()) { compatible = false; break; }
      if (value == *old || name == "StarlightCabaret.loop.motion") continue;
      if (name == "rooms" && value.is_array() && old->is_array() && value.size() == old->size()) {
        bool indexed = true;
        for (size_t i = 0; i < value.size(); ++i) {
          if (!value[i].contains("id") || !(*old)[i].contains("id") ||
              value[i]["id"] != (*old)[i]["id"]) { indexed = false; break; }
          if (value[i] != (*old)[i]) rooms.push_back({i, value[i]});
        }
        if (indexed) continue;
        rooms.clear();
      }
      fields[name] = value;
    }
    if (!compatible) continue;
    set->erase(group);
    if (!fields.empty()) patch["merge"][group] = std::move(fields);
    if (!rooms.empty()) patch["quest_rooms"] = std::move(rooms);
  }
  if (set->empty()) patch.erase("set");
}

inline std::string owner_frame(const Json &data, const Json &player, bool compact, uint32_t seq) {
  Json packet = {{"epoch", data.at("epoch")}, {"tick", data.at("tick")}, {"seq", seq}};
  if (!compact) {
    packet["player"] = player;
    return packet.dump();
  }
  auto &mine = packet["player"];
  for (const auto *key : {"actor", "position", "velocity", "yaw", "ack", "motor",
                         "crouched", "tumbling", "spin", "riding", "seat", "wing",
                         "warp", "doorway", "role", "grab", "hand_prop", "launch"})
    if (auto field = player.find(key); field != player.end())
      mine[key] = *field;
  auto text = packet.dump();
  // Keep the mandatory motor and jump support. NP01 is the existing fallback
  // for a hand sample with unusually long numeric representations.
  if (text.size() > 1150 && mine.erase("hand_prop"))
    text = packet.dump();
  return text;
}
}
