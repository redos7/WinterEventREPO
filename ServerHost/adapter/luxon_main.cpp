// Native transport adapter: the Rust simulation is NOT a Photon peer.
// This isolated executable is not the production red-luxon-host binary.
#include "json.hpp"
#include "luxon/server/apps.hpp"
#include "luxon/server/game.hpp"
#include "luxon/server/handler_gameserver.hpp"
#include "luxon/server/handler_masterserver.hpp"
#include "luxon/server/handler_nameserver.hpp"
#include "luxon/server/peer_persistence.hpp"
#include "luxon/server/server_manager.hpp"
#include "native_props.hpp"
#include "native_wire.hpp"
#include "replication.hpp"
#include "platform.hpp"
#include <bit>
#include <algorithm>
#include <cerrno>
#include <cmath>
#include <chrono>
#include <ctime>
#include <deque>
#include <fcntl.h>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <map>
#include <optional>
#include <set>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>
#include "native_password.hpp"
#include "native_wardrobe.hpp"
using J = nlohmann::json;
using Clock = std::chrono::steady_clock;
class NativeModule : public std::enable_shared_from_this<NativeModule> {
  server::ServerManager &manager;
  std::shared_ptr<server::Game> game;
  std::string socket_path, room = "RED Native Test",
                           app = "99515094-45b7-4c98-ab70-a448c548c83d",
                           version = "v0.5.4.net3.native1", map_hash;
  std::shared_ptr<NativeWire> wire;
  bool ready = false, initializing = false, wantOpen = true;
  uint64_t full_revision = 0;
  // The world's newest tick that went out to clients, and whether a snapshot is on its way from the world: the world
  // ticks fifty times a second and every tick goes out once, as soon as it is asked for after it (2.19).
  uint64_t sent_tick = 0;
  bool querying = false;
  std::shared_ptr<const J> lastWorld = std::make_shared<const J>(J::object());
  bool delta_worker = false, wake = true, interaction = false;
  bool reconnect_worker = false;
  bool admission_worker = false, publish_departures = false;
  unsigned leaving = 0;
  uint64_t sampled_epoch = 0, sampled_revision = 0;
  replication::Refresh refresh;
  Clock::time_point last_sample{}, last_force{}, last_fast{};
  uint64_t sent_props = 0, sent_direct = 0, samples = 0, unchanged = 0, skipped = 0;
  uint64_t max_gap_us = 0, max_reply_us = 0;
  double fast_credit = 12000;
  Clock::time_point last_full{}, last_query{}, last_legacy_pose{},
      last_prop_key{};
  std::string legacy_pose;
  std::vector<uint32_t> prop_sent;
  // What clients that take patches were last told (see patch()), and when they last had it whole.
  std::shared_ptr<const J> baseline;
  Clock::time_point last_tally = Clock::now();
  uint64_t sent_whole = 0, sent_patch = 0, sent_motion = 0, sent_own = 0;
  // A physical result (a snowball broken, a lump stuck, a cup spilt, somebody knocked down) goes out with the
  // next tick instead of waiting out the 200 ms between states (2.24). What that may add is a byte budget per
  // receiver: Urgent bytes a second, Burst at once; spent, the state waits its 200 ms as before.
  static constexpr double Urgent = 6000, Burst = 12000;
  double urgent_budget = Burst;
  Clock::time_point urgent_at = Clock::now();
  uint64_t sent_urgent = 0, urgent_count = 0, urgent_held = 0;
  static constexpr int Capacity = 60;
  struct WardrobeCheck {
    int32_t previous;
    std::weak_ptr<server::Peer> peer;
    Clock::time_point started;
  };
  struct Session {
    std::weak_ptr<server::Peer> peer;
    bool ready = false, joining = false, motion_ack = false,
         camera_pose = false, props = false, compact = false, patch = false,
         outgrown = false, sparse = false;
    Clock::time_point refresh{};
    // Until the first shared patch a joiner knows its own 190, which can
    // contain values that change back before the next room-wide diff.
    std::shared_ptr<const J> joined;
    Clock::time_point since = Clock::now(), window = Clock::now(), outgrown_at{}, last_input = Clock::now();
    uint32_t owner_seq = 0;
    uint64_t received_bytes = 0;
    Clock::time_point last_contact = Clock::now();
    Clock::time_point last_train_check{}, entry_retries_until{};
    std::optional<WardrobeCheck> wardrobe;
    // Verified by the private world bridge. Never a Photon property.
    std::string profile, admission_key;
    bool retiring = false, hello_received = false;
    // Rate limits as buckets: a PhysX client sends 50 inputs a second, but a path that stalls for a few seconds
    // (a home uplink, a Wi-Fi hiccup) lets them all out at once; a one-second window refused that burst and
    // the player's own walk was lost and corrected. Sustained floods are still refused.
    double input_tokens = InputBurst, action_tokens = ActionBurst;
    int denied = 0;
    std::string name;
  };
  static constexpr int PhysicsTickHz = 50, MotorProfile = 3;
  static constexpr double InputRate = PhysicsTickHz * 1.5, InputBurst = 180, ActionRate = 10, ActionBurst = 40;
  // Wall clock for the logs: the evening's trouble is matched against players' own logs by time.
  static std::string stamp() {
    auto now = std::chrono::system_clock::now();
    std::time_t t = std::chrono::system_clock::to_time_t(now);
    char text[32];
    std::strftime(text, sizeof text, "%H:%M:%S", std::localtime(&t));
    return text;
  }
  std::map<int32_t, Session> sessions;
  struct Admission {
    std::weak_ptr<server::Peer> peer;
    server::ser::OperationRequestMessage sanitized;
    bool encrypted;
    std::string reservation;
    std::string public_key;
    Clock::time_point started = Clock::now();
    std::optional<std::string> profile;
  };
  std::vector<std::shared_ptr<Admission>> admissions;
  Clock::time_point next_reservation_check{};
  size_t last_reservations = 0;
  // Luxon reserves a slot when Master issues an invitation, but only a
  // successful Game join consumes it. A dropped socket can leave the slot
  // behind even after the 30 s invitation expires. Check the actual owners
  // on the transport thread so a slow handoff keeps its reservation.
  void release_expired_reservations() {
    auto &reserved = game->expected_users;
    if (reserved.empty() && !last_reservations) return;
    const auto now = Clock::now();
    if (now < next_reservation_check) return;
    next_reservation_check = now + std::chrono::seconds(1);
    auto expired = reserved;
    auto retain_invitation = [&](const server::PeerPersistent &ticket) {
      if (ticket.has_invitation() && game->matches_game_info(ticket.get_invitation()))
        expired.erase(ticket.user_id);
    };
    for (const auto &ticket : manager.peer_persistent_data)
      if (ticket) retain_invitation(*ticket);
    for (const auto &connection : manager.get_connections()) {
      const auto &peer = connection->get_peer();
      if (!peer || !peer->persistent) continue;
      retain_invitation(*peer->persistent);
      // Game authentication consumes the invitation before JoinGame arrives.
      auto *gs = dynamic_cast<server::GameServerHandler *>(connection.get());
      if (gs && gs->get_current_game() == game)
        expired.erase(peer->persistent->user_id);
    }
    for (const auto &join : admissions) expired.erase(join->reservation);
    for (const auto &user : expired) reserved.erase(user);
    if (!expired.empty() || last_reservations != reserved.size()) {
      last_reservations = reserved.size();
      std::cerr << "NATIVE " << stamp() << " reservations pending=" << last_reservations
                << " released=" << expired.size() << std::endl;
    }
  }
  bool belongs(const std::shared_ptr<server::Peer> &p) const {
    return p && p->persistent && p->persistent->app == game->lobby->app;
  }
  // A lost disconnect can keep the previous handler alive past the next
  // authentication. Luxon normally stores its ticket in the destructor.
  // Retire that socket first and move the ticket exactly once. Luxon still
  // performs the normal token check and refresh on the receiving handler.
  void handoff_ticket(server::HandlerBase &handler, const std::string &token) {
    const bool to_master = dynamic_cast<server::MasterServerHandler *>(&handler);
    if (token.empty() || (!to_master && !dynamic_cast<server::GameServerHandler *>(&handler)))
      return;
    for (const auto &connection : manager.get_connections()) {
      if (to_master ? !dynamic_cast<server::NameServerHandler *>(connection.get())
                    : !dynamic_cast<server::MasterServerHandler *>(connection.get()))
        continue;
      auto source = connection->get_peer();
      if (!belongs(source) || source->persistent->token != token)
        continue;
      if (to_master ? source->persistent->has_invitation()
                    : !source->persistent->has_invitation() ||
                      !game->matches_game_info(source->persistent->get_invitation()))
        continue;
      // Disconnect callbacks run synchronously, but handler removal is
      // deferred. Keep the peer alive and leave nothing for a second store.
      source->disconnect();
      if (source->persistent)
        server::store_persistent_peer(manager, std::move(source->persistent));
      std::cerr << (to_master ? "NATIVE ticket handed from live Name to Master authentication"
                             : "NATIVE invitation handed from live Master to Game authentication")
                << std::endl;
      return;
    }
  }
  void event_to(const J &data, std::unordered_set<int32_t> receivers,
                uint8_t code = 182, bool unreliable = false) {
    if (receivers.empty())
      return;
    server::Event e{.code = code, .sender_actor_id = 0, .data = data.dump()};
    if(unreliable){e.delivery_mode=luxon::enet::EnetDeliveryMode::Unreliable;e.channel=1;}
    e.receivers = std::move(receivers);
    game->broadcast_event(e);
  }
  void event(const J &data, int32_t actor = 0, uint8_t code = 182, bool unreliable = false) {
    std::unordered_set<int32_t> receivers;
    if (actor)
      receivers.insert(actor);
    else
      for (auto &[id, s] : sessions)
        if (s.ready)
          receivers.insert(id);
    event_to(data, std::move(receivers), code, unreliable);
  }
  // Ephemeral lifecycle notices; never reconstructed from a snapshot. Code191 is
  // server-owned (client RaiseEvent is restricted to command180 below).
  uint64_t presence_sequence = 0;
  double presence_tokens = 12;
  Clock::time_point presence_window = Clock::now();
  void presence(int32_t actor, const Session &s, const char *phase) {
    auto now = Clock::now();
    presence_tokens = std::min(12.0, presence_tokens +
      std::chrono::duration<double>(now-presence_window).count()*4.0);
    presence_window = now;
    if (presence_tokens < 1) return;
    presence_tokens -= 1;
    event({{"seq", ++presence_sequence}, {"actor", actor},
           {"name", s.name.substr(0,192)}, {"phase", phase}}, 0, 191);
  }
  // Reliable JSON as bytes: a Photon string ends at 32767 bytes, a byte array does not. Whole
  // snapshots (event 190) and patches (event 189) for clients of the compact protocol go this way.
  void event_bytes(const std::string &text, std::unordered_set<int32_t> receivers, uint8_t code) {
    if (receivers.empty())
      return;
    server::Event e{.code = code, .sender_actor_id = 0, .data = server::ser::ByteArray(text.begin(), text.end())};
    e.receivers = std::move(receivers);
    game->broadcast_event(e);
  }
  // The host has shown somebody the door (QuestCommand::Remove): they are told so, and the
  // connection is closed a moment later, like an outgrown one.
  void removed(const J &data) {
    for (const auto &p : data.at("players")) {
      if (!p.value("removed", false))
        continue;
      auto found = sessions.find(p.at("actor").get<int>());
      if (found == sessions.end() || found->second.outgrown)
        continue;
      found->second.outgrown = true;
      found->second.outgrown_at = Clock::now();
      std::cerr << "NATIVE removed actor=" << found->first << std::endl;
      event({{"error", "The host has removed you from the room."}}, found->first, 181);
    }
  }
  // A room too large for a Photon string cannot be told to a client of the first protocol at all:
  // it is told why, once, and let go, rather than left looking at a room that no longer changes.
  void outgrown(int32_t actor) {
    auto found = sessions.find(actor);
    if (found == sessions.end() || found->second.outgrown)
      return;
    found->second.outgrown = true;
    found->second.outgrown_at = Clock::now();
    std::cerr << "NATIVE outgrown actor=" << actor << std::endl;
    // The connection is closed a moment later (see tick), so that these words arrive first.
    event({{"error", "This room has grown past what Starlight Cabaret 2.13 can show. Update the mod to 2.14 or newer."}}, actor, 181);
  }
  // A client that predicts its own walking by the first motor would fight the server at every
  // step now that the world moves as the stock game does. It is told to update, and let go.
  void outdated(int32_t actor) {
    auto found = sessions.find(actor);
    if (found == sessions.end() || found->second.outgrown)
      return;
    found->second.outgrown = true;
    found->second.outgrown_at = Clock::now();
    std::cerr << "NATIVE outdated actor=" << actor << std::endl;
    event({{"error", "This server uses the 50 Hz PhysX motor profile. Update Starlight Cabaret to 2.20 or newer. / Обновите мод Starlight Cabaret до 2.20 или новее."}}, actor, 181);
  }
  // Projector camera pitch/FOV. The operator's look direction is not a world
  // revision: negotiated clients get this ~90-byte unreliable event187 with
  // every motion sample; position and yaw already travel in NC01/NC02. Clients
  // that did not negotiate it keep the previous behaviour, a full snapshot at
  // most five times per second while the pose changes, sent to them only.
  void camera(const J &data, bool full_sent) {
    auto roles = data.find("stage_roles");
    int actor = roles == data.end() ? 0 : roles->value("broadcast", 0);
    if (actor <= 0) {
      legacy_pose.clear();
      return;
    }
    for (const auto &p : data.at("players")) {
      if (p.at("actor").get<int>() != actor)
        continue;
      J pose = {{"epoch", data.at("epoch")},
                {"tick", data.at("tick")},
                {"actor", actor},
                {"pitch", p.value("pitch", 0.0)},
                {"fov", p.value("fov", 75.0)}};
      std::unordered_set<int32_t> negotiated, legacy;
      for (auto &[id, s] : sessions)
        if (s.ready)
          (s.camera_pose ? negotiated : legacy).insert(id);
      event_to(pose, std::move(negotiated), 187, true);
      auto key = pose.at("pitch").dump() + "/" + pose.at("fov").dump();
      if (full_sent) {
        legacy_pose = std::move(key);
        last_legacy_pose = Clock::now();
      } else if (key != legacy_pose && Clock::now() - last_legacy_pose >
                                           std::chrono::milliseconds(200)) {
        legacy_pose = std::move(key);
        last_legacy_pose = Clock::now();
        event_to(data, std::move(legacy));
      }
      return;
    }
  }
  // Events 183/185 "NC01"/"NC02" for clients of the first protocol: 37-byte header + 36 bytes per
  // human, <=1117 bytes for 30. Motion is independently sequenced/unreliable; lost frames never
  // block controls.
  void motion(const J &data, bool acknowledged) {
    std::unordered_set<int32_t> receivers;
    for (auto &[id, session] : sessions)
      if (session.ready && !session.compact && session.motion_ack==acknowledged)
        receivers.insert(id);
    if (receivers.empty())
      return;
    const auto &players = data.at("players");
    // These clients take thirty players to a datagram and merge by actor: a fuller room reaches
    // them as two.
    for (size_t first = 0; first < players.size() || first == 0; first += 30) {
      size_t count = std::min<size_t>(30, players.size() - first);
      server::ser::ByteArray bytes;
      auto number = [&](uint64_t n, int width) {
        for (int i = 0; i < width; i++)
          bytes.push_back(static_cast<uint8_t>(n >> (8 * i)));
      };
      number(acknowledged ? 0x3230434e : 0x3130434e, 4);
      number(data.at("epoch").get<uint64_t>(), 8);
      number(data.at("tick").get<uint64_t>(), 8);
      for (const auto &x :
           data.at("properties").at("StarlightCabaret.loop.motion"))
        number(x.get<int32_t>(), 4);
      number(count, 1);
      for (size_t k = 0; k < count; k++) {
        const auto &p = players.at(first + k);
        number(p.at("actor").get<int32_t>(), 4);
        for (const auto *key : {"position", "velocity"})
          for (const auto &x : p.at(key))
            number(std::bit_cast<uint32_t>(x.get<float>()), 4);
        number(std::bit_cast<uint32_t>(p.at("yaw").get<float>()), 4);
        if (acknowledged) {
          number(p.at("seat").is_null() ? 255 : p.at("seat").get<uint32_t>(), 1);
          number((p.value("crouched", false) ? 1 : 0) | (p.value("riding", false) ? 2 : 0) | (p.value("tumbling", false) ? 4 : 0), 1);
          number(p.at("ack").get<uint32_t>() & 0xffff, 2);
        } else
          number(p.at("seat").is_null() ? uint32_t(-1) : p.at("seat").get<uint32_t>(), 4);
      }
      server::Event e{.code = uint8_t(acknowledged ? 185 : 183),
                      .sender_actor_id = 0,
                      .delivery_mode = luxon::enet::EnetDeliveryMode::Unreliable,
                      .channel = 1,
                      .data = std::move(bytes)};
      e.receivers = receivers;
      game->broadcast_event(e);
      if (players.empty())
        break;
    }
  }
  // Event 186: a player's own authoritative state (motor, acknowledged input), to that player
  // alone, with every motion sample. Clients of the compact protocol get only what prediction and
  // their own role read; the rest of a player reaches everybody through snapshots and patches.
  void own(const J &data) {
    for (const auto &p : data.at("players")) {
      int owner = p.at("actor").get<int>();
      auto session = sessions.find(owner);
      if (session == sessions.end() || !session->second.ready || !session->second.motion_ack)
        continue;
      auto bytes = replication::owner_frame(data, p, session->second.compact, ++session->second.owner_seq);
      sent_own += bytes.size();
      server::Event e{.code = 186, .sender_actor_id = 0,
                      .delivery_mode = luxon::enet::EnetDeliveryMode::Unreliable,
                      .channel = 1, .data = std::move(bytes)};
      e.receivers = std::unordered_set<int32_t>{owner};
      game->broadcast_event(e);
    }
  }
  // Event 185 "NC03" for clients that asked for motion 3. The 37-byte header of NC02, then 15
  // bytes a player: actor u16; position x, y, z as i16 centimetres from the map origin; velocity
  // x, y, z as i8 quarter metres a second; yaw u16 (65536 to the turn: the operator's picture on
  // the stage screen pans by it, and a 256th of a turn showed as steps); seat u8 (255 none); flags
  // u8 (1 crouched, 2 riding, 4 tumbling, high five bits pitch). Seventy-six players to a datagram (1177 bytes): sixty travel in
  // one (937), and a fuller room would go out in several, which the client merges by actor.
  void compact(const J &data) {
    std::unordered_set<int32_t> receivers;
    for (auto &[id, session] : sessions)
      if (session.ready && session.compact)
        receivers.insert(id);
    if (receivers.empty())
      return;
    const auto &players = data.at("players");
    const auto &origin = data.at("map").at("origin");
    static const char *axes[] = {"position", "velocity"};
    for (size_t first = 0; first < players.size(); first += 76) {
      size_t count = std::min<size_t>(76, players.size() - first);
      server::ser::ByteArray bytes;
      auto number = [&](uint64_t n, int width) {
        for (int i = 0; i < width; i++)
          bytes.push_back(static_cast<uint8_t>(n >> (8 * i)));
      };
      number(0x3330434e, 4);
      number(data.at("epoch").get<uint64_t>(), 8);
      number(data.at("tick").get<uint64_t>(), 8);
      for (const auto &x : data.at("properties").at("StarlightCabaret.loop.motion"))
        number(x.get<int32_t>(), 4);
      number(count, 1);
      for (size_t k = 0; k < count; k++) {
        const auto &p = players.at(first + k);
        number(uint16_t(p.at("actor").get<int32_t>()), 2);
        for (int axis = 0; axis < 3; axis++)
          number(uint16_t(int16_t(std::lround(std::clamp(
                     (p.at(axes[0]).at(axis).get<double>() - origin.at(axis).get<double>()) * 100.0, -32767.0, 32767.0)))), 2);
        for (int axis = 0; axis < 3; axis++)
          number(uint8_t(int8_t(std::lround(std::clamp(p.at(axes[1]).at(axis).get<double>() * 4.0, -127.0, 127.0)))), 1);
        double turn = std::fmod(p.at("yaw").get<double>(), 360.0);
        if (turn < 0)
          turn += 360.0;
        number(uint16_t(std::lround(turn * 65536.0 / 360.0) & 65535), 2);
        number(p.at("seat").is_null() ? 255 : p.at("seat").get<uint32_t>(), 1);
        number(replication::pose_flags(p.value("crouched", false), p.value("riding", false),
                                      p.value("tumbling", false), p.value("pitch", 0.)), 1);
      }
      sent_motion += bytes.size() * receivers.size();
      server::Event e{.code = 185,
                      .sender_actor_id = 0,
                      .delivery_mode = luxon::enet::EnetDeliveryMode::Unreliable,
                      .channel = 1,
                      .data = std::move(bytes)};
      e.receivers = receivers;
      game->broadcast_event(e);
    }
  }
  // Event 189: what changed since the last one, for clients that said patch:true in hello. Every
  // value is the new value itself (never a difference), so a patch may be applied twice or on top
  // of a newer whole snapshot without harm; that is what lets one stream serve a client who has
  // just joined. "set" replaces top-level keys; "players" lists changed fields by actor (a new
  // actor comes whole); "left" lists actors gone. What moves every tick is not here: positions,
  // velocity and yaw travel in event 185, a player's own motor in 186, camera pitch in 187, prop
  // poses in 188 and the train clock in the motion header.
  // Whether the state differs from what was last told in a physical result: a puff of snow, a lump's state
  // or snowman, a snowman made or taken apart (not a lump grown a centimetre, which rolling does all the
  // time), a cup, a festive item, a knock-down, a player starting or ending a tumble or taking or letting go
  // of something. Unknown or missing keys (an older world) are simply not physical.
  static bool physical(const J &now, const J &then) {
    auto differs = [&](const char *key) {
      auto a = now.find(key), b = then.find(key);
      if (a == now.end())
        return false;
      return b == then.end() || *a != *b;
    };
    if (differs("drinks") || differs("festive") || differs("tumble_hits"))
      return true;
    auto snow = now.find("snow"), was = then.find("snow");
    if (snow != now.end() && snow->is_object()) {
      if (was == then.end() || !was->is_object())
        return true;
      for (const char *key : {"serial", "men"})
        if (snow->value(key, J()) != was->value(key, J()))
          return true;
      auto lumps = snow->find("lumps"), before = was->find("lumps");
      if (lumps != snow->end() && lumps->is_array()) {
        if (before == was->end() || !before->is_array() || before->size() != lumps->size())
          return true;
        for (size_t i = 0; i < lumps->size(); i++) {
          const J &l = (*lumps)[i], &o = (*before)[i];
          if (!l.is_array() || !o.is_array() || l.size() != o.size())
            return true;
          for (size_t k = 1; k < l.size(); k++)
            if (l[k] != o[k])
              return true;
        }
      }
    }
    auto players = now.find("players"), known = then.find("players");
    if (players != now.end() && known != then.end() && players->is_array() && known->is_array()) {
      std::map<int, const J *> by;
      for (const auto &p : *known)
        by[p.value("actor", 0)] = &p;
      for (const auto &p : *players) {
        auto found = by.find(p.value("actor", 0));
        if (found == by.end())
          continue;
        for (const char *key : {"tumbling", "grab"})
          if (p.value(key, J()) != found->second->value(key, J()))
            return true;
      }
    }
    return false;
  }
  J patch(const J &data, const J &told) const {
    static const std::set<std::string> moving = {"position", "velocity", "yaw", "ack", "motor", "pitch", "fov", "hand_prop", "launch"};
    J out = {{"epoch", data.at("epoch")}, {"tick", data.at("tick")}, {"revision", data.at("revision")}};
    J set = J::object();
    for (const auto &[key, value] : data.items()) {
      if (key == "players" || key == "tick" || key == "revision" || key == "epoch" || key == "props")
        continue;
      auto before = told.find(key);
      if (key == "properties" && before != told.end() && before->is_object() && value.is_object()) {
        J now = value, then = *before;
        now.erase("StarlightCabaret.loop.motion");
        then.erase("StarlightCabaret.loop.motion");
        if (now != then)
          set[key] = value;
        continue;
      }
      if (before == told.end() || *before != value)
        set[key] = value;
    }
    if (!set.empty())
      out["set"] = std::move(set);
    std::map<int, const J *> known;
    if (auto previous = told.find("players"); previous != told.end())
      for (const auto &p : *previous)
        known[p.at("actor").get<int>()] = &p;
    J changed = J::array(), left = J::array();
    for (const auto &p : data.at("players")) {
      int actor = p.at("actor").get<int>();
      auto found = known.find(actor);
      if (found == known.end()) {
        changed.push_back(p);
        continue;
      }
      J delta = {{"actor", actor}};
      for (const auto &[key, value] : p.items())
        if (!moving.contains(key)) {
          auto was = found->second->find(key);
          if (was == found->second->end() || *was != value)
            delta[key] = value;
        }
      if (delta.size() > 1)
        changed.push_back(std::move(delta));
      known.erase(found);
    }
    for (const auto &[actor, gone] : known)
      left.push_back(actor);
    if (!changed.empty())
      out["players"] = std::move(changed);
    if (!left.empty())
      out["left"] = std::move(left);
    return out;
  }
  // All patch clients advance to the same baseline, including the one
  // receiving a refresh instead of this patch. Never send an isolated newer
  // baseline and then diff everyone against an older one (A -> B -> A).
  size_t state(const J &data, bool urgent, int refresh_actor) {
    size_t most = 0;
    std::unordered_set<int32_t> whole, patched, sparse, key;
    auto deliver = [&](const J &delta, std::unordered_set<int32_t> ids) {
      // Motion already carries the current tick. Skip empty reliable updates.
      if (ids.empty() || delta.size() <= 3) return;
      auto change = delta.dump();
      sent_patch += change.size() * ids.size();
      most = std::max(most, change.size());
      event_bytes(change, std::move(ids), 189);
    };
    for (auto &[id, s] : sessions) {
      if (!s.ready || s.outgrown) continue;
      if (!s.patch) {
        if (!urgent) whole.insert(id);
      } else if (id == refresh_actor || !baseline) {
        key.insert(id);
        s.joined.reset();
      } else if (s.joined) {
        auto delta = patch(data, *s.joined);
        if (s.sparse) replication::sparse(delta, *s.joined);
        deliver(delta, {id});
        s.joined.reset();
      } else {
        (s.sparse ? sparse : patched).insert(id);
      }
    }
    if (!whole.empty() || !key.empty()) {
      auto text = data.dump();
      if (!whole.empty()) {
        if (text.size() > 32767) {
          for (int32_t actor : whole) outgrown(actor);
        } else {
          sent_whole += text.size() * whole.size();
          event_to(data, std::move(whole));
        }
      }
      if (!key.empty()) {
        auto now = Clock::now();
        for (auto actor : key) sessions.at(actor).refresh = now + std::chrono::seconds(20);
        refresh.sent(now, text.size() * key.size());
        sent_whole += text.size() * key.size();
        event_bytes(text, std::move(key), 190);
      }
    }
    if (!patched.empty() || !sparse.empty()) {
      auto delta = patch(data, *baseline);
      deliver(delta, std::move(patched));
      if (!sparse.empty()) {
        replication::sparse(delta, *baseline);
        deliver(delta, std::move(sparse));
      }
    }
    baseline = lastWorld;
    return most;
  }

  void log_network(Clock::time_point now) {
    if (now - last_tally < std::chrono::seconds(10)) return;
    double seconds = std::chrono::duration<double>(now - last_tally).count();
    std::cerr << "NATIVE net players=" << lastWorld->at("players").size()
              << " kbit/s whole=" << sent_whole * 8 / 1000 / seconds
              << " patch=" << sent_patch * 8 / 1000 / seconds << " compact_motion=" << sent_motion * 8 / 1000 / seconds
              << " own=" << sent_own * 8 / 1000 / seconds << " props=" << sent_props * 8 / 1000 / seconds
              << " direct=" << sent_direct * 8 / 1000 / seconds << " urgent_each=" << sent_urgent * 8 / 1000 / seconds
              << " urgent_states=" << urgent_count << " urgent_held_ticks=" << urgent_held
              << " polls=" << samples << " unchanged=" << unchanged << " missed_ticks=" << skipped
              << " max_gap_us=" << max_gap_us << " max_reply_us=" << max_reply_us
              << " pending=" << wire->debugPending() << " shed=" << wire->debugShed()
              << " room=" << J(room).dump() << std::endl;
    last_tally = now;
    sent_whole = sent_patch = sent_motion = sent_own = sent_props = sent_direct = 0;
    sent_urgent = urgent_count = urgent_held = samples = unchanged = skipped = max_gap_us = max_reply_us = 0;
  }
  // Server-simulated props, event188 "NP01", unreliable, to clients that sent
  // props:true in hello. 22-byte header (magic, epoch, tick, props in world,
  // entries here) then 24 bytes per prop: index, flags (bit0 asleep, bits1..
  // holders), holder actor (low 16 bits), position 3xf32, rotation 4xi16/32767.
  // Moving props and props whose holder/sleep state just changed go out with
  // every motion sample; everything is repeated once a second so a lost
  // datagram or a late capability cannot leave a stale pose. At most 40 props
  // per event (982 bytes). Past 255 props: native_props.hpp.
  void props(const J &data) {
    auto found = data.find("props");
    if (found == data.end() || !found->is_array() || found->empty() ||
        found->size() > native_props::Most)
      return;
    std::unordered_set<int32_t> receivers;
    for (auto &[id, s] : sessions)
      if (s.ready && s.props)
        receivers.insert(id);
    if (receivers.empty())
      return;
    bool key = Clock::now() - last_prop_key > std::chrono::seconds(1);
    if (key)
      last_prop_key = Clock::now();
    if (prop_sent.size() != found->size())
      prop_sent.assign(found->size(), 0xffffffffu), key = true;
    std::vector<uint16_t> chosen;
    for (size_t i = 0; i < found->size(); i++) {
      const auto &p = found->at(i);
      uint32_t state = (p.at(8).get<uint32_t>() & 0xffff) |
                       (uint32_t(p.at(7).get<int32_t>() & 0xffff) << 16);
      if (key || !(state & 1) || state != prop_sent[i])
        chosen.push_back(uint16_t(i));
      prop_sent[i] = state;
    }
    for (size_t first = 0; first < chosen.size(); first += native_props::EntriesMost) {
      size_t count = std::min(native_props::EntriesMost, chosen.size() - first);
      server::ser::ByteArray bytes;
      auto number = [&](uint64_t n, int width) {
        for (int i = 0; i < width; i++)
          bytes.push_back(static_cast<uint8_t>(n >> (8 * i)));
      };
      number(0x3130504e, 4);
      number(data.at("epoch").get<uint64_t>(), 8);
      number(data.at("tick").get<uint64_t>(), 8);
      const auto counts = native_props::counts(found->size(), count);
      number(counts.first, 1);
      number(counts.second, 1);
      for (size_t k = 0; k < count; k++) {
        const auto &p = found->at(chosen[first + k]);
        const auto entry = native_props::entry(chosen[first + k], p.at(8).get<uint32_t>());
        number(entry.first, 1);
        number(entry.second, 1);
        number(uint32_t(p.at(7).get<int32_t>()) & 0xffff, 2);
        for (int axis = 0; axis < 3; axis++)
          number(std::bit_cast<uint32_t>(p.at(axis).get<float>()), 4);
        for (int axis = 3; axis < 7; axis++)
          number(uint16_t(int16_t(std::lround(
                     std::clamp(p.at(axis).get<double>(), -1.0, 1.0) * 32767.0))),
                 2);
      }
      sent_props += bytes.size() * receivers.size();
      server::Event e{.code = 188,
                      .sender_actor_id = 0,
                      .delivery_mode = luxon::enet::EnetDeliveryMode::Unreliable,
                      .channel = 1,
                      .data = std::move(bytes)};
      e.receivers = receivers;
      game->broadcast_event(e);
    }
  }
  void request(J command, std::string kind,
               std::weak_ptr<server::Peer> peer = {}, uint32_t receipt = 0) {
    if (kind == "leave") ++leaving;
    auto self = weak_from_this();
    wire->request(std::move(command),
                  [self, kind = std::move(kind), peer, receipt](J j) {
                    if (auto owner = self.lock())
                      owner->response(std::move(j), kind, peer, receipt);
                  });
  }
  void lost() {
    ready = false;
    initializing = false;
    querying = false;
    sent_tick = 0;
    baseline.reset();
    lastWorld = std::make_shared<const J>(J::object());
    // An admin reset reuses this worker and its negotiated bridge features.
    // A reconnect negotiates again in the open response.
    interaction = false;
    wake = true;
    full_revision = sampled_epoch = sampled_revision = 0;
    refresh = {};
    last_sample = {};
    sessions.clear();
    leaving = 0;
    publish_departures = false;
    auto waiting = std::move(admissions);
    for (auto &join : waiting) {
      game->expected_users.erase(join->reservation);
      if (auto peer = join->peer.lock()) peer->disconnect();
    }
    std::vector<std::shared_ptr<server::Peer>> peers;
    for (auto &p : game->peers)
      if (auto peer = p.peer.lock())
        peers.push_back(peer);
    for (auto &peer : peers)
      peer->disconnect();
    set_visible(false);
  }
  void set_visible(bool open) {
    if (game->is_open == open && game->is_visible == open)
      return;
    if (!open && game->is_visible)
      for (auto &handler : game->lobby->game_list_update_handlers)
        handler.game_delete(game.get());
    game->is_open = open;
    game->is_visible = open;
    game->trigger_lobby_update();
  }
  void response(J j, const std::string &kind,
                std::weak_ptr<server::Peer> callbackPeer, uint32_t receipt) {
    bool ok = j.value("ok", false);
    J &data = j["data"];
    if (kind == "snapshot") {
      querying = false;
      if (!ok) { lost(); return; }
      auto now = Clock::now();
      ++samples;
      max_reply_us = std::max<uint64_t>(max_reply_us,
          std::chrono::duration_cast<std::chrono::microseconds>(now - last_query).count());
      if (data.value("unchanged", false)) {
        ++unchanged;
        log_network(now);
        return;
      }
      auto tick = data.at("tick").get<uint64_t>();
      bool fresh = tick != sent_tick;
      if (fresh) {
        if (last_sample != Clock::time_point{}) {
          max_gap_us = std::max<uint64_t>(max_gap_us,
              std::chrono::duration_cast<std::chrono::microseconds>(now - last_sample).count());
          if (tick > sent_tick + 1) skipped += tick - sent_tick - 1;
        }
        last_sample = now;
        motion(data,false);
        motion(data,true);
        compact(data);
        own(data);
      }
      sent_tick = tick;
      sampled_epoch = data.at("epoch").get<uint64_t>();
      sampled_revision = data.at("revision").get<uint64_t>();
      if (data.at("players").empty()) last_sample = {};
      removed(data);
      publish(std::move(data));
      auto &snapshot = *lastWorld;
      auto elapsed = std::chrono::duration<double>(now - urgent_at).count();
      urgent_budget = std::min(Burst, urgent_budget + Urgent * elapsed);
      fast_credit = std::min(Burst, fast_credit + 12000 * elapsed);
      urgent_at = now;
      bool regular = publish_departures ||
                     (sampled_revision != full_revision && now - last_full >= std::chrono::milliseconds(200)) ||
                     now - last_full >= std::chrono::seconds(1);
      bool changed = baseline && sampled_revision != baseline->at("revision").get<uint64_t>();
      bool physical_change = !regular && changed && physical(snapshot, *baseline);
      bool urgent = physical_change && urgent_budget > 0;
      if (physical_change && !urgent) ++urgent_held;
      // Action traffic has its own byte bucket so it cannot exhaust the
      // next-tick allowance reserved for physical results.
      bool fast = interaction && changed && fast_credit > 0 &&
                  now - last_fast >= std::chrono::milliseconds(40);
      auto due = refresh.due(sessions, now);
      if (regular || urgent || fast || due) {
        auto bytes = state(snapshot, !regular, due);
        interaction = false;
        if (regular) {
          publish_departures = false;
          full_revision = sampled_revision;
          last_full = now;
        } else if (urgent) {
          urgent_budget -= bytes;
          sent_urgent += bytes;
          ++urgent_count;
        } else if (fast) {
          last_fast = now;
          fast_credit -= bytes;
        }
      }
      if (fresh || regular || urgent) {
        camera(snapshot, regular);
        props(snapshot);
      }
      log_network(now);
      return;
    }
    if (kind == "create") {
      if (!ok && j.value("error", "") != "room_exists") {
        lost();
        return;
      }
      request({{"op", "open"}, {"room", room}, {"open", wantOpen}}, "open");
    } else if (kind == "open") {
      if (!ok) {
        lost();
        return;
      }
      delta_worker = data.value("bridge_delta", 0) == 1;
      reconnect_worker = data.value("bridge_reconnect", 0) == 1;
      admission_worker = data.value("bridge_admission", 0) == 1;
      game->custom_props[std::string("native_direct")] = delta_worker;
      map_hash = data.at("map").at("sha256");
      // Profile 3 describes the fixed 50 Hz PhysX predictor; never advertise it with a legacy worker.
      if (!data.contains("tick_hz") || !data.at("tick_hz").is_number_integer() || data.at("tick_hz").get<int>() != PhysicsTickHz) {
        std::cerr << "NATIVE incompatible worker tick rate; the PhysX profile requires 50 Hz" << std::endl;
        lost();
        return;
      }
      game->custom_props[std::string("native_tick_hz")] = int32_t(PhysicsTickHz);
      game->custom_props[std::string("native_map_sha256")] = map_hash;
      // Static prop descriptions (kind, shape, mass) for clients that draw them.
      if (data.contains("prop_defs") && !data.at("prop_defs").empty())
        game->custom_props[std::string("native_prop_defs")] =
            data.at("prop_defs").dump();
      // The quest wing: rooms, buttons and zones, for clients that draw them.
      // Who may run the evening is decided in Rust from the admin-assigned role.
      if (data.contains("quest_defs") && data.at("quest_defs").is_object())
        game->custom_props[std::string("native_quest")] =
            data.at("quest_defs").dump();
      ready = true;
      initializing = false;
      set_visible(wantOpen);
      publish(std::move(data));
      wake = true;
    } else if (kind == "leave") {
      if (leaving) --leaving;
      // Queue the old player's reliable removal on the same channel as
      // Photon room events before allowing a replacement to join.
      publish_departures = true;
      wake = true;
    } else if (kind == "join" || kind == "action" || kind == "wardrobe" || kind == "input" || kind == "resolve_wardrobe") {
      auto peer = callbackPeer.lock();
      if (!peer)
        return;
      auto member = game->find_peer(peer);
      if (!member)
        return;
      auto s = sessions.find(member->actor_id);
      if (s == sessions.end() || s->second.peer.lock() != peer)
        return;
      if (ok && data.contains("wardrobe_incumbent") && data.at("wardrobe_incumbent").is_number_integer()) {
        // This private reply requires a verified profile proof. Never trust a
        // nickname, a claimed actor number or a guest id to identify a peer.
        int32_t old = data.at("wardrobe_incumbent");
        auto found = sessions.find(old);
        auto incumbent = found == sessions.end() ? nullptr : found->second.peer.lock();
        s->second.wardrobe = WardrobeCheck{old, incumbent, Clock::now()};
      }
      // Publish the world's verified outfit through the same bounded
      // patch stream as interactions. A pending ownership decision is
      // not an outfit and must wait for the worker's resolution.
      if (ok && (kind == "wardrobe" || kind == "resolve_wardrobe") && !s->second.wardrobe) {
        interaction = true;
        wake = true;
      }
      if (kind == "resolve_wardrobe") {
        wake = true;
        return;
      }
      if (kind == "join") {
        s->second.joining = false;
        s->second.ready = ok;
        std::cerr << "NATIVE " << stamp() << " join actor=" << member->actor_id << (ok ? " in" : " refused " + j.value("error", std::string("?"))) << std::endl;
        if (ok) {
          presence(member->actor_id, s->second, "joined");
          wake = true;
          interaction = true;
          publish(std::move(data));
          s->second.refresh = Clock::now() + std::chrono::seconds(20);
          if (!baseline) baseline = lastWorld;
          else if (s->second.patch) s->second.joined = lastWorld;
          std::string text = lastWorld->dump();
          sent_whole += text.size();
          if (s->second.patch)
            event_bytes(text, {member->actor_id}, 190);
          else if (text.size() > 32767)
            outgrown(member->actor_id);
          else
            event(*lastWorld, member->actor_id);
        } else {
          event({{"error", j.value("error", "native_rejected")}},
                member->actor_id, 181);
          peer->disconnect();
        }
      } else if (!ok) {
        event({{"error", j.value("error", "native_rejected")}, {"receipt", receipt}},
              member->actor_id, 181);
      } else if (kind == "action" || kind == "wardrobe") {
        // Room state stays authoritative. Send accepted values directly only
        // to the requester. Cosmetics still coalesce for everyone else.
        if (!data.contains("player") && !data.contains("ledger") &&
            (!baseline || data.at("revision") != baseline->at("revision")))
          interaction = true;
        if (s->second.patch && data.contains("epoch") &&
            (receipt || data.contains("player") || data.contains("ledger"))) {
          J ack = {{"epoch",data.at("epoch")},{"tick",data.at("tick")},{"revision",data.at("revision")}};
          if (receipt) ack["receipt"] = receipt;
          if (data.contains("player")) ack["players"] = J::array({std::move(data["player"])});
          if (data.contains("ledger")) ack["set"]["ledger"] = std::move(data["ledger"]);
          auto text = ack.dump();
          sent_direct += text.size();
          event_bytes(text, {member->actor_id}, 189);
        } else if (!s->second.patch && data.contains("ledger")) {
          // Even a legacy full-state peer must never put a requested page
          // in the room baseline. Keep its event 182 within the string limit.
          J personal = *lastWorld;
          personal["ledger"] = std::move(data["ledger"]);
          auto bytes = personal.dump().size();
          if (bytes <= 32767) {
            sent_direct += bytes;
            event(personal, member->actor_id);
          } else {
            event({{"error","ledger_requires_patch_client"}}, member->actor_id, 181);
          }
        }
      }
    }
  }
  // Ordinary departure processing runs first. The private wire queues leave
  // before resolution, so the new player cannot share a live owner's items.
  void check_wardrobes() {
    struct Resolution { int32_t actor, previous; bool retired; };
    std::vector<Resolution> decisions;
    const auto now = Clock::now();
    for (auto &[actor, session] : sessions) {
      if (!session.wardrobe) continue;
      const auto &check = *session.wardrobe;
      auto found = sessions.find(check.previous);
      const bool retired = found == sessions.end();
      if (!retired) {
        auto &owner = found->second;
        auto old = check.peer.lock();
        if (owner.retiring) continue;
        if (old && owner.peer.lock() == old && owner.since <= session.since) {
          // Any traffic (including idle ACKs) counts. Allow packets already
          // in flight at proof time to drain before declaring a live copy.
          if (owner.last_contact < check.started + std::chrono::milliseconds(200)) {
            if (now - owner.last_contact < std::chrono::milliseconds(1250)) continue;
            owner.retiring = true;
            std::cerr << "NATIVE " << stamp() << " reconnect actor=" << actor
                      << " retiring silent actor=" << check.previous << std::endl;
            old->disconnect();
            continue;
          }
        }
      }
      decisions.push_back({actor, check.previous, retired});
      session.wardrobe.reset();
    }
    // A bridge failure can clear sessions synchronously during request().
    for (const auto &d : decisions) {
      if (!ready) return;
      auto peer = sessions.at(d.actor).peer;
      request({{"op", "resolve_wardrobe"}, {"room", room}, {"actor", d.actor},
               {"previous", d.previous}, {"retired", d.retired}}, "resolve_wardrobe", peer);
    }
  }
  // Delay the actual GameServer operation, not just the native avatar. Until
  // this returns true, neither the Photon roster nor the world sees a join.
  bool admit(Admission &join) {
    auto peer = join.peer.lock();
    if (!peer || !peer->is_authenticated() || !belongs(peer)) {
      game->expected_users.erase(join.reservation);
      return true;
    }
    server::GameServerHandler *handler = nullptr;
    for (auto &connection : manager.get_connections()) {
      if (connection->get_peer() != peer) continue;
      handler = dynamic_cast<server::GameServerHandler *>(connection.get());
      break;
    }
    if (!handler || handler->get_current_game() != game || game->find_peer(peer)) {
      game->expected_users.erase(join.reservation);
      return true;
    }
    auto refuse = [&](const char *reason) {
      game->expected_users.erase(join.reservation);
      server::ser::OperationResponseMessage r{.operation_code = join.sanitized.operation_code,
          .return_code = -3, .debug_message = reason};
      handler->send(peer->protocol->Serialize(r, join.encrypted));
      return true;
    };
    const auto now = Clock::now();
    if (now - join.started > std::chrono::seconds(6)) return refuse("Admission timed out");
    if (!game->is_open) return refuse("Room closed");
    if (!join.profile) return false;
    if (join.profile->empty()) return refuse("Invalid room admission");
    for (auto &[actor, previous] : sessions) {
      if (previous.profile != *join.profile) continue;
      if (previous.retiring) return false;
      if (previous.since >= join.started ||
          previous.last_contact >= join.started + std::chrono::milliseconds(200))
        return refuse("Profile already connected");
      // Both entries have a verified proof for this profile. A cut before
      // hello leaves a Photon seat with no world join to protect. Keep the
      // full grace once hello arrives, even if the world later refuses it.
      const bool provisional = !previous.hello_received && !previous.joining && !previous.ready &&
          !previous.admission_key.empty() && previous.admission_key == join.public_key;
      if (now - previous.last_contact < std::chrono::milliseconds(provisional ? 650 : 1250)) return false;
      if (auto old = previous.peer.lock()) {
        previous.retiring = true;
        std::cerr << "NATIVE " << stamp() << " retiring before admission actor=" << actor << std::endl;
        old->disconnect();
      }
      return false;
    }
    if (leaving || publish_departures) return false;
    // HandlerBase's hook already ran. Continue the stripped operation on
    // the live authenticated handler, without retaining it across ticks.
    handler->HandleOperationRequest(std::move(join.sanitized), join.encrypted, luxon::enet::EnetCommandHeader{});
    if (auto member = game->find_peer(peer)) {
      auto &session = sessions.try_emplace(member->actor_id, Session{.peer = peer}).first->second;
      // The signed room approval is reliable and often fragmented. Keep
      // its first retries short through hello and the initial world update.
      peer->enet_peer->set_admission_pending(true);
      session.profile = std::move(*join.profile);
      session.admission_key = std::move(join.public_key);
      std::cerr << "NATIVE " << stamp() << " admitted actor=" << member->actor_id
                << " players=" << game->peers.size() << std::endl;
    } else {
      game->expected_users.erase(join.reservation);
    }
    return true;
  }
  void process_admissions() {
    std::erase_if(admissions, [&](const auto &join) {
      try {
        return admit(*join);
      } catch (const std::exception &) {
        game->expected_users.erase(join->reservation);
        if (auto peer = join->peer.lock()) peer->disconnect();
        return true;
      }
    });
  }
  // Published snapshots are immutable. The panel worker and the diff baseline
  // share ownership without a deep JSON copy on every wire completion.
  void publish(J data) {
    if (auto ps = data.find("players"); ps != data.end())
      for (auto &p : *ps) p.erase("hand_prop");
    lastWorld = std::make_shared<const J>(std::move(data));
  }
  bool reject(server::HandlerBase &handler, const server::ser::Message &msg,
              const server::ser::OperationRequestMessage &req,
              std::string reason) {
    std::cerr << "NATIVE DENIED op=" << int(req.operation_code)
              << " reason=" << reason << std::endl;
    server::ser::OperationResponseMessage r{.operation_code =
                                                req.operation_code,
                                            .return_code = -3,
                                            .debug_message = std::move(reason)};
    handler.send(handler.get_peer()->protocol->Serialize(r, msg.encrypted));
    return true;
  }

public:
  NativeModule(server::ServerManager &m, std::shared_ptr<NativeWire> connection,
               std::string name = "RED Native Test", bool open = true)
      : manager(m), wire(std::move(connection)), wantOpen(open) {
    room = std::move(name);
    auto a = server::App::get(manager, app, version);
    auto lobby = a->get_lobby({"custom", 0});
    auto result = lobby->create_game(
        room,
        manager.get_random_server_base_address(server::ServerType::GameServer));
    if (!result)
      throw std::runtime_error("Native room creation failed");
    game = *result;
    game->is_created = true;
    game->is_open = false;
    game->is_visible = false;
    game->max_peers = Capacity;
    game->master_actor = -1;
    game->custom_props[std::string("server_name")] = room;
    game->custom_props[std::string("native_protocol")] = int32_t(1);
    game->custom_props[std::string("native_wardrobe_compact")] = true;
    game->custom_props[std::string("native_motion_ack")] = true;
    // 3: PhysX authority and the matching 50 Hz client predictor (mod 2.20).
    game->custom_props[std::string("native_motor")] = int32_t(MotorProfile);
    game->custom_props[std::string("native_crouch")] = true;
    game->custom_props[std::string("native_camera_pose")] = true;
    game->custom_props[std::string("native_props")] = true;
    game->custom_props[std::string("native_motion")] = int32_t(3);
    game->custom_props[std::string("native_patch")] = true;
    game->custom_props[std::string("native_capacity")] = int32_t(Capacity);
    game->custom_props[std::string("native_costume_max")] = int32_t(65);
    game->lobby_props = {"server_name", "native_protocol", "native_map_sha256", "native_locked"};
    apply_lock();
  }
  // A password room says so in the room list (never the password): the client asks before it tries.
  void apply_lock() {
    if (RoomPasswords::instance().locked(room))
      game->custom_props[std::string("native_locked")] = true;
    else
      game->custom_props.erase(server::ser::Value(std::string("native_locked")));
    if (game->is_visible)
      game->trigger_lobby_update();
  }
  void bridge_lost() { lost(); }
  const std::string &name() const { return room; }
  bool owns(const std::shared_ptr<server::Game> &g) const { return game == g; }
  void tick() {
    release_expired_reservations();
    if (!wire->connected())
      return;
    if (!ready && !initializing) {
      initializing = true;
      request({{"op", "create"}, {"room", room}}, "create");
    }
    game->master_actor = -1;
    game->max_peers = Capacity;
    if (!ready)
      return;
    std::set<int32_t> live;
    std::vector<std::shared_ptr<server::Peer>> closing;
    for (auto &p : game->peers)
      if (auto peer = p.peer.lock()) {
        live.insert(p.actor_id);
        auto found = sessions.find(p.actor_id);
        if (found != sessions.end() && found->second.peer.lock() != peer) {
          request({{"op", "leave"}, {"room", room}, {"actor", p.actor_id}},
                  "leave");
          if (found->second.ready) presence(p.actor_id, found->second, "left");
          sessions.erase(found);
        }
        auto [it, added] =
            sessions.try_emplace(p.actor_id, Session{.peer = peer});
        // An idle passenger still acknowledges traffic, including during a
        // scene load. A lost UDP disconnect otherwise holds the seat for the
        // whole connection grace period. Leave that grace intact for rejoining.
        auto &session = it->second;
        if (peer->enet_peer) {
          if (session.entry_retries_until != Clock::time_point{} && Clock::now() >= session.entry_retries_until) {
            peer->enet_peer->set_admission_pending(false);
            session.entry_retries_until = {};
          }
          auto received = peer->enet_peer->bytes_in();
          if (received != session.received_bytes) {
            session.received_bytes = received;
            session.last_contact = Clock::now();
          } else if (session.ready && Clock::now() - std::max(session.last_contact, session.last_train_check) >= std::chrono::seconds(5)) {
            session.last_train_check = Clock::now();
            auto props = lastWorld->find("properties");
            if (props != lastWorld->end()) {
              for (const auto &[key, owner] : props->items()) {
                if (key.starts_with("StarlightCabaret.loop.seat") && owner == p.actor_id) {
                  request({{"op", "train_timeout"}, {"room", room}, {"actor", p.actor_id}}, "train_timeout");
                  break;
                }
              }
            }
          }
        }
        // Closing a connection takes its peer out of game->peers: never from inside this loop.
        if (it->second.outgrown && Clock::now() - it->second.outgrown_at > std::chrono::milliseconds(1500))
          closing.push_back(peer);
        else if (!it->second.ready && !it->second.joining &&
            Clock::now() - it->second.since > std::chrono::seconds(5)) {
          std::cerr << "NATIVE no-hello actor=" << p.actor_id << std::endl;
          closing.push_back(peer);
        }
      }
    for (auto &peer : closing)
      peer->disconnect();
    for (auto it = sessions.begin(); it != sessions.end();) {
      if (!live.contains(it->first)) {
        auto stayed = std::chrono::duration_cast<std::chrono::seconds>(Clock::now() - it->second.since).count();
        auto quiet = std::chrono::duration_cast<std::chrono::milliseconds>(Clock::now() - it->second.last_input).count();
        std::cerr << "NATIVE " << stamp() << " leave actor=" << it->first << " after " << stayed << " s, last input " << quiet << " ms before" << std::endl;
        if (it->second.ready || it->second.joining)
          request({{"op", "leave"}, {"room", room}, {"actor", it->first}},
                  "leave");
        if (it->second.ready) presence(it->first, it->second, "left");
        it = sessions.erase(it);
      } else
        ++it;
    }
    auto now = Clock::now();
    if (!ready) return;
    check_wardrobes();
    if (!ready) return;
    process_admissions();
    bool occupied = !sessions.empty() || !lastWorld->at("players").empty();
    if (replication::poll_due(occupied, querying, wake, now - last_query)) {
      J query = {{"op","snapshot"},{"room",room}};
      // Unconditional periodic samples cover non-revision state (e.g. clock
      // and service status). A join, leave or admin mutation also forces one.
      if (delta_worker && sampled_epoch && !wake && now - last_force < std::chrono::seconds(5))
        query["known"] = {sampled_epoch, sent_tick, sampled_revision};
      else last_force = now;
      wake = false;
      querying = true;
      last_query = now;
      request(std::move(query), "snapshot");
    }
  }
  std::shared_ptr<server::Game> game_ref() const { return game; }
  // Voice zones, decided here and not by clients (see NativeVoiceGate). The estate is zone 1 and
  // each quest room its own (2 + room): a team in a room talks among itself, with whoever else is
  // in that room, and the hall does not overhear the answer. Zone 0 is nobody's.
  uint8_t voice_zone(int actor) const {
    auto players = lastWorld->find("players");
    if (players == lastWorld->end())
      return 1;
    for (const auto &p : *players)
      if (p.value("actor", 0) == actor) {
        auto wing = p.find("wing");
        return wing != p.end() && wing->is_number_integer() ? uint8_t(std::min(2 + wing->get<int>(), 250)) : 1;
      }
    return 1;
  }
  // The host's mute (QuestCommand::Gain 0) holds here too: the sound is not relayed at all.
  bool voice_muted(int actor) const {
    auto players = lastWorld->find("players");
    if (players == lastWorld->end())
      return false;
    for (const auto &p : *players)
      if (p.value("actor", 0) == actor)
        return p.value("gain", 100) == 0;
    return false;
  }
  // What somebody hears: their own zone; in the estate also the room the operator is showing on
  // the stage screen, which the client plays through the hall's speakers.
  std::vector<uint8_t> voice_hears(int actor) const {
    std::vector<uint8_t> zones{voice_zone(actor)};
    auto roles = lastWorld->find("stage_roles");
    int shown = roles == lastWorld->end() ? 0 : roles->value("broadcast", 0);
    if (zones[0] == 1 && shown > 0) {
      uint8_t there = voice_zone(shown);
      if (there != 1)
        zones.push_back(there);
    }
    return zones;
  }
  std::vector<std::pair<std::shared_ptr<server::Peer>, int>>
  ready_members() const {
    std::vector<std::pair<std::shared_ptr<server::Peer>, int>> result;
    for (const auto &[actor, s] : sessions)
      if (s.ready)
        if (auto peer = s.peer.lock())
          if (peer->persistent && game->find_peer(peer))
            result.emplace_back(peer, actor);
    return result;
  }
  J definition() const {
    return {{"room", room}, {"requested_open", wantOpen}};
  }
  std::shared_ptr<const J> panel_world() const { return lastWorld; }
  J snapshot(bool include_world = true) const {
    J players = J::array();
    for (const auto &p : game->peers)
      if (auto peer = p.peer.lock())
        if (peer->persistent) {
          std::string name;
          auto it = p.actor_props.find(uint8_t(255));
          if (it != p.actor_props.end() && it->second.is<std::string>())
            name = it->second.get<std::string>();
          players.push_back(
              {{"actor", p.actor_id}, {"name", name}, {"server", false}});
        }
    return {{"app", app},
            {"version", version},
            {"room", room},
            {"backend", "rust_native"},
            {"persistent", true},
            {"open", game->is_open},
            {"visible", game->is_visible},
            {"capacity", Capacity},
            {"master_actor", -1},
            {"worker_connected", ready},
            {"password", RoomPasswords::instance().locked(room)},
            {"players", players},
            {"native_world", include_world ? *lastWorld : J(nullptr)}};
  }
  void admin(const J &req, std::function<void(J)> done) {
    std::string action = req.at("action");
    if (action == "kick") {
      int actor = req.at("actor");
      auto p = game->find_peer(actor);
      if (!p) {
        done({{"ok", false}, {"error", "Player not found"}});
        return;
      }
      p->disconnect();
      done({{"ok", true}});
      return;
    }
    if (!wire->connected() || !ready) {
      done({{"ok", false}, {"error", "Native simulation is not ready"}});
      return;
    }
    J command = {{"room", room}};
    if (action == "open" || action == "close") {
      wantOpen = action == "open";
      if (!wantOpen)
        set_visible(false);
      command["op"] = "open";
      command["open"] = wantOpen;
    } else if (action == "role") {
      command["op"]="role"; command["actor"]=req.at("actor"); command["role"]=req.at("role");
    } else if (action == "props_reset") {
      command["op"] = "props_reset";
    } else if (action == "delete" || action == "reset") {
      set_visible(false);
      command["op"] = action;
    } else {
      done({{"ok", false}, {"error", "Unsupported native command"}});
      return;
    }
    auto self = weak_from_this();
    wire->request(command, [self, action, done = std::move(done)](J reply) {
      auto owner = self.lock();
      if (!owner) {
        done({{"ok", false}, {"error", "Room was removed"}});
        return;
      }
      if (reply.value("ok", false)) {
        if (action == "delete" || action == "reset")
          owner->lost();
        if (action != "delete") {
          owner->publish(std::move(reply.at("data")));
          owner->wake = true;
          owner->ready = true;
          owner->initializing = false;
          owner->set_visible(owner->wantOpen);
        }
      }
      done({{"ok", reply.value("ok", false)},
            {"error", reply.value("error", "")}});
    });
  }
  bool on_message(server::HandlerBase &handler, server::ser::Message &msg) {
    auto reqptr = msg.get_if<server::ser::OperationRequestMessage>();
    if (!reqptr)
      return false;
    auto peer = handler.get_peer();
    if (!peer)
      return false;
    peer->enet_peer->set_disconnect_grace(30000, 12);
    auto &req = *reqptr;
    auto code = req.operation_code;
    if (!peer->is_authenticated()) {
      if (code == 230 || code == 231) {
        auto token = req.parameters.find(221);
        if (token != req.parameters.end() && token->second.is<std::string>())
          handoff_ticket(handler, token->second.get<std::string>());
      }
      return false;
    }
    if (auto master = dynamic_cast<server::MasterServerHandler *>(&handler)) {
      if (code == 227)
        return reject(handler, msg, req, "Native rooms are server-created");
      if (code == 226) {
        auto id = req.parameters.find(255);
        if (!belongs(peer) || id == req.parameters.end() ||
            !id->second.is<std::string>() ||
            id->second.get<std::string>() != room || !ready)
          return reject(handler, msg, req, "Native room not available");
        req.parameters[215] = uint8_t(0);
      }
      if (code == 225)
        req.parameters[215] = uint8_t(0);
      if (code == 229 && belongs(peer)) {
        req.parameters[213] = std::string("custom");
        req.parameters[212] = uint8_t(0);
      }
      return false;
    }
    auto gs = dynamic_cast<server::GameServerHandler *>(&handler);
    if (!gs)
      return false;
    if (!belongs(peer))
      return reject(handler, msg, req, "Wrong native application");
    if (code == 226 || code == 227) {
      if (!ready || gs->get_current_game() != game)
        return reject(handler, msg, req, "Native world unavailable");
      if (std::any_of(admissions.begin(), admissions.end(),
                      [&](const auto &join) { return join->peer.lock() == peer; }))
        return reject(handler, msg, req, "Room admission pending");
      // Native Luxon treats the first peer as creator for settings application.
      // The module removes ALL creation/settings overrides; no player becomes
      // authority.
      std::string nickname;
      std::optional<std::string> admission;
      auto props = req.parameters.find(249);
      if (props != req.parameters.end() &&
          props->second.is<server::ser::HashtablePtr>() && props->second.get<server::ser::HashtablePtr>()) {
        auto &t = *props->second.get<server::ser::HashtablePtr>();
        auto proof = t.find(server::ser::Value(std::string("native_admission")));
        if (admission_worker && proof != t.end()) {
          admission = proof->second.is<std::string>() ? proof->second.get<std::string>() : "";
        }
        auto nick = t.find(uint8_t(255));
        if (nick != t.end() && nick->second.is<std::string>() &&
            nick->second.get<std::string>().size() <= 192)
          nickname = nick->second.get<std::string>();
      }
      if (RoomPasswords::instance().locked(room)) {
        std::optional<std::string> given;
        auto pp = req.parameters.find(249);
        if (pp != req.parameters.end() && pp->second.is<server::ser::HashtablePtr>() &&
            pp->second.get<server::ser::HashtablePtr>()) {
          auto &t = *pp->second.get<server::ser::HashtablePtr>();
          auto pw = t.find(server::ser::Value(std::string("native_password")));
          if (pw != t.end() && pw->second.is<std::string>())
            given = pw->second.get<std::string>();
        }
        // The asker: address + nickname (Luxon gives anonymous peers a fresh user id per connection, so that would be
        // per connection). A nickname is claimed, so the real brake against guessing is the per-address ceiling.
        std::string ip = "?", user = nickname.substr(0, 64);
        if (peer->enet_peer && peer->enet_peer->remote_endpoint())
          ip = peer->enet_peer->remote_endpoint()->get_ip();
        auto verdict = RoomPasswords::instance().check(room, ip, user, given);
        if (verdict.verdict != RoomPasswords::Verdict::Pass) {
          // Never the password itself: only what was decided, for whom.
          std::cerr << "NATIVE " << stamp() << " password " << (verdict.verdict == RoomPasswords::Verdict::Required ? "required" : verdict.verdict == RoomPasswords::Verdict::Wrong ? "wrong" : "throttled")
                    << " from " << ip << std::endl;
          server::ser::OperationResponseMessage r{
              .operation_code = req.operation_code,
              .return_code = RoomPasswords::code(verdict.verdict),
              .debug_message = RoomPasswords::message(verdict.verdict, verdict.retry_after)};
          handler.send(peer->protocol->Serialize(r, msg.encrypted));
          // The MasterServer reserved a place for this user when it sent them here (expected_users), and Luxon frees it
          // only when they enter: without this every refused guess would hold a place until the room is reset and
          // thirty wrong passwords would fill the room (seen in password_test.py's flood phase).
          if (peer->persistent)
            game->expected_users.erase(peer->persistent->user_id);
          return true;
        }
      }
      for (uint8_t key : {248, 249, 250, 251, 215, 218, 217, 233, 234, 235, 236,
                          237, 238, 239, 240, 247})
        req.parameters.erase(key);
      if (!nickname.empty()) {
        auto p = std::make_shared<server::ser::Hashtable>();
        (*p)[uint8_t(255)] = nickname;
        req.parameters[249] = p;
      }
      if (admission) {
        auto id = req.parameters.find(255);
        if (id == req.parameters.end() || !id->second.is<std::string>() ||
            id->second.get<std::string>() != game->id || admission->size() != 1024 ||
            admissions.size() >= Capacity || game->find_peer(peer)) {
          game->expected_users.erase(peer->persistent->user_id);
          return reject(handler, msg, req, "Room admission unavailable");
        }
        auto join = std::make_shared<Admission>(Admission{
            peer, std::move(req), msg.encrypted, peer->persistent->user_id, admission->substr(0, 512)});
        admissions.push_back(join);
        wire->request({{"op", "admission"}, {"room", room}, {"invitation", peer->persistent->token},
                       {"proof", std::move(*admission)}}, [join](J reply) {
          join->profile = reply.value("ok", false) ? reply.at("data").value("profile", "") : "";
        });
        return true;
      }
      return false;
    }
    if (code == 252) {
      auto target = req.parameters.find(254),
           properties = req.parameters.find(251);
      auto self = game->find_peer(peer);
      if (self && target != req.parameters.end() &&
          target->second.is<int32_t>() &&
          target->second.get<int32_t>() == self->actor_id &&
          properties != req.parameters.end() &&
          properties->second.is<server::ser::HashtablePtr>()) {
        const auto &p = *properties->second.get<server::ser::HashtablePtr>();
        if (p.size() == 1) {
          const auto &[key, value] = *p.begin();
          if (key.is<uint8_t>() && key.get<uint8_t>() == 255 &&
              value.is<std::string>() && value.get<std::string>().size() <= 192)
            return false;
        }
      }
      return reject(handler, msg, req,
                    "Native world properties are server-owned");
    }
    if (code == 253) {
      auto member = game->find_peer(peer);
      if (!member || !ready)
        return reject(handler, msg, req, "Native handshake required");
      auto ci = req.parameters.find(244), di = req.parameters.find(245);
      if (ci == req.parameters.end() || !ci->second.is<uint8_t>() ||
          ci->second.get<uint8_t>() != 180 || di == req.parameters.end() ||
          !di->second.is<std::string>() ||
          di->second.get<std::string>().size() > 4096)
        return reject(handler, msg, req,
                      "Only native protocol commands are allowed");
      try {
        auto payload = J::parse(di->second.get<std::string>());
        std::string op = payload.at("op");
        auto [it, added] =
            sessions.try_emplace(member->actor_id, Session{.peer = peer});
        auto &session = it->second;
        {
          double elapsed = std::chrono::duration<double>(Clock::now() - session.window).count();
          session.window = Clock::now();
          session.input_tokens = std::min(InputBurst, session.input_tokens + elapsed * InputRate);
          session.action_tokens = std::min(ActionBurst, session.action_tokens + elapsed * ActionRate);
        }
        if (op == "hello") {
          session.hello_received = true;
          session.motion_ack=payload.value("motion_ack",false);
          session.camera_pose=payload.value("camera_pose",false);
          session.props=payload.value("props",false);
          session.compact=payload.value("motion",0)>=3;
          session.patch=payload.value("patch",false);
          session.sparse=session.patch && payload.value("sparse",false);
          if (payload.value("protocol", 0) != 1 ||
              payload.value("map_sha256", "") != map_hash)
            return reject(handler, msg, req,
                          "Native client/map protocol mismatch");
          if (payload.value("motor", 1) != MotorProfile) {
            outdated(member->actor_id);
            return true;
          }
          if (!session.ready && !session.joining) {
            // Signed entry includes the first snapshot and private wardrobe
            // exchange. The same bounded retry policy covers that initial
            // burst, and repeated hellos cannot extend the window.
            if (!session.admission_key.empty())
              session.entry_retries_until = Clock::now() + std::chrono::milliseconds(1500);
            session.joining = true;
            std::string name = "Player";
            auto ni = member->actor_props.find(uint8_t(255));
            if (ni != member->actor_props.end() && ni->second.is<std::string>())
              name = ni->second.get<std::string>();
            session.name = name;
            presence(member->actor_id, session, "joining");
            request({{"op", "join"},
                     {"room", room},
                     {"actor", member->actor_id},
                     {"name", name}},
                    "join", peer);
          }
          return true;
        }
        if (!session.ready)
          return reject(handler, msg, req, "Native hello required");
        if (op == "input") {
          if (session.input_tokens < 1) {
            if (session.denied++ % 50 == 0)
              std::cerr << "NATIVE " << stamp() << " rate actor=" << member->actor_id << " inputs refused " << session.denied << std::endl;
            return true; // dropped quietly: a refusal for every packet of a flood is a flood back
          }
          session.input_tokens -= 1;
          session.last_input = Clock::now();
          request({{"op", "input"},
                   {"room", room},
                   {"actor", member->actor_id},
                   {"input", payload.at("input")}},
                  "input", peer);
          return true;
        }
        if (op == "action") {
          const auto action = payload.at("value").value("action", "");
          if (action != "sit" && action != "stand" && action != "property" &&
              action != "board" && action != "disembark" && action != "costume" && action != "colors" && action != "expression" && action != "drink_sip" && action != "drink_splash" && action != "drink_buy" && action != "festive_buy" && action != "festive_use" && action != "snow_make" && action != "prop_throw" && action != "role_primary" && action != "role_flight" && action != "role_broadcast" && action != "dj_track" && action != "screen" && action != "hall_lights" && action != "prop_grab" && action != "prop_release" && action != "prop_distance" && action != "quest" && action != "quest_press" && action != "role_goto" && action != "role_follow")
            return reject(handler, msg, req,
                          "Use the canonical native interaction API");
          if (session.action_tokens < 1)
            return reject(handler, msg, req, "Action rate exceeded");
          session.action_tokens -= 1;
          J command = {{"op","action"}, {"room",room}, {"actor",member->actor_id},
                       {"action", std::move(payload.at("value"))}};
          if (delta_worker) command["direct"] = true;
          const bool wardrobe = action == "property" && command.at("action").value("key", "") == "StarlightCabaret.wardrobe";
          if (wardrobe) {
            auto &value = command.at("action").at("value");
            if (!native_wardrobe::expand(value))
              return reject(handler, msg, req, "Invalid wardrobe encoding");
            // A profile switch between the two proofs must not attach one
            // player's wardrobe to a different player's transport session.
            if (!session.admission_key.empty() && value.at("key") != session.admission_key)
              return reject(handler, msg, req, "Profile changed during admission");
            if (reconnect_worker) command["reconnect"] = true;
          }
          auto receipt = payload.value("receipt", uint32_t(0));
          request(std::move(command), wardrobe ? "wardrobe" : "action", peer, receipt);
          return true;
        }
      } catch (const std::exception &) {
        return reject(handler, msg, req, "Invalid native command");
      }
      return reject(handler, msg, req, "Unknown native command");
    }
    return false;
  }
};
#include "native_control.hpp"
#include "native_voice.hpp"
int main(int argc, char **argv) {
  if (argc != 2) {
    std::cerr << "Usage: red-luxon-native <private-rust-unix-socket>\n";
    return 2;
  }
  Platform platform;
  server::ServerManager manager("config.yml");
  auto wire = std::make_shared<NativeWire>(argv[1]);
  NativeControl control(manager, wire);
  std::function<void()> tick = [&] {
    try {
      control.tick();
    } catch (const std::exception &e) {
      std::cerr << "native adapter: " << e.what() << std::endl;
      wire->reset();
    }
    manager.add_scheduled_task(5, std::function<void()>(tick));
  };
  manager.add_scheduled_task(1, std::function<void()>(tick));
  manager.hookpoints.HandlerBase_HandleENetCommand_OnMessage =
      [&](server::HandlerBase &h, server::ser::Message &m,
          luxon::enet::EnetCommandHeader &header) {
        // Ignore queued messages from a retired socket until Luxon removes
        // the handler. Only channel zero can request authentication.
        const auto &peer = h.get_peer();
        if (!peer || !peer->enet_peer) return true;
        const auto state = peer->enet_peer->state();
        if (state == luxon::enet::EnetConnectionState::Disconnecting ||
            state == luxon::enet::EnetConnectionState::Disconnected) return true;
        if (header.channel_id != 0 && !peer->is_authenticated()) return false;
        return control.message(h, m);
      };
  manager.run();
}
