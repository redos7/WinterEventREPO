// Native transport adapter: the Rust simulation is NOT a Photon peer.
// This isolated executable is not the production red-luxon-host binary.
#include "json.hpp"
#include "luxon/server/apps.hpp"
#include "luxon/server/game.hpp"
#include "luxon/server/handler_gameserver.hpp"
#include "luxon/server/handler_masterserver.hpp"
#include "luxon/server/peer_persistence.hpp"
#include "luxon/server/server_manager.hpp"
#include "native_wire.hpp"
#include "platform.hpp"
#include <bit>
#include <algorithm>
#include <cerrno>
#include <cmath>
#include <chrono>
#include <deque>
#include <fcntl.h>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <map>
#include <set>
#include <sys/socket.h>
#include <sys/un.h>
#include <unistd.h>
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
  J lastWorld = J::object();
  Clock::time_point last_full{}, last_query{}, last_legacy_pose{},
      last_prop_key{};
  std::string legacy_pose;
  std::vector<uint32_t> prop_sent;
  struct Session {
    std::weak_ptr<server::Peer> peer;
    bool ready = false, joining = false, motion_ack = false,
         camera_pose = false, props = false;
    Clock::time_point since = Clock::now(), window = Clock::now();
    int input_count = 0, action_count = 0;
  };
  std::map<int32_t, Session> sessions;
  bool belongs(const std::shared_ptr<server::Peer> &p) const {
    return p && p->persistent && p->persistent->app == game->lobby->app;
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
  // 37-byte header + 36 bytes per human: <=1117 bytes for 30. Motion
  // is independently sequenced/unreliable; lost frames never block controls.
  void motion(const J &data, bool acknowledged) {
    server::ser::ByteArray bytes;
    auto number = [&](uint64_t n, int count) {
      for (int i = 0; i < count; i++)
        bytes.push_back(static_cast<uint8_t>(n >> (8 * i)));
    };
    number(acknowledged ? 0x3230434e : 0x3130434e, 4);
    number(data.at("epoch").get<uint64_t>(), 8);
    number(data.at("tick").get<uint64_t>(), 8);
    for (const auto &x :
         data.at("properties").at("StarlightCabaret.loop.motion"))
      number(x.get<int32_t>(), 4);
    const auto &players = data.at("players");
    if (players.size() > 30)
      return;
    number(players.size(), 1);
    for (const auto &p : players) {
      int owner=p.at("actor").get<int>();
      auto session=sessions.find(owner);
      if(acknowledged && session!=sessions.end() && session->second.ready && session->second.motion_ack)
        event({{"epoch",data.at("epoch")},{"tick",data.at("tick")},{"player",p}},owner,186,true);
      number(p.at("actor").get<int32_t>(), 4);
      for (const auto *key : {"position", "velocity"})
        for (const auto &x : p.at(key))
          number(std::bit_cast<uint32_t>(x.get<float>()), 4);
      number(std::bit_cast<uint32_t>(p.at("yaw").get<float>()), 4);
      if(acknowledged){
        number(p.at("seat").is_null()?255:p.at("seat").get<uint32_t>(),1);
        number((p.value("crouched",false)?1:0)|(p.value("riding",false)?2:0),1);
        number(p.at("ack").get<uint32_t>()&0xffff,2);
      }else{
      number(p.at("seat").is_null() ? uint32_t(-1)
                                    : p.at("seat").get<uint32_t>(),
             4);
      }
    }
    server::Event e{.code = uint8_t(acknowledged?185:183),
                    .sender_actor_id = 0,
                    .delivery_mode = luxon::enet::EnetDeliveryMode::Unreliable,
                    .channel = 1,
                    .data = std::move(bytes)};
    std::unordered_set<int32_t> receivers;
    for (auto &[id, session] : sessions)
      if (session.ready && session.motion_ack==acknowledged)
        receivers.insert(id);
    if (receivers.empty())
      return;
    e.receivers = std::move(receivers);
    game->broadcast_event(e);
  }
  // Server-simulated props, event188 "NP01", unreliable, to clients that sent
  // props:true in hello. 22-byte header (magic, epoch, tick, props in world,
  // entries here) then 24 bytes per prop: index, flags (bit0 asleep, bits1..
  // holders), holder actor (low 16 bits), position 3xf32, rotation 4xi16/32767.
  // Moving props and props whose holder/sleep state just changed go out with
  // every motion sample; everything is repeated once a second so a lost
  // datagram or a late capability cannot leave a stale pose. At most 40 props
  // per event (982 bytes).
  void props(const J &data) {
    auto found = data.find("props");
    if (found == data.end() || !found->is_array() || found->empty() ||
        found->size() > 64)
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
    std::vector<uint8_t> chosen;
    for (size_t i = 0; i < found->size(); i++) {
      const auto &p = found->at(i);
      uint32_t state = (p.at(8).get<uint32_t>() & 0xffff) |
                       (uint32_t(p.at(7).get<int32_t>() & 0xffff) << 16);
      if (key || !(state & 1) || state != prop_sent[i])
        chosen.push_back(uint8_t(i));
      prop_sent[i] = state;
    }
    for (size_t first = 0; first < chosen.size(); first += 40) {
      size_t count = std::min<size_t>(40, chosen.size() - first);
      server::ser::ByteArray bytes;
      auto number = [&](uint64_t n, int width) {
        for (int i = 0; i < width; i++)
          bytes.push_back(static_cast<uint8_t>(n >> (8 * i)));
      };
      number(0x3130504e, 4);
      number(data.at("epoch").get<uint64_t>(), 8);
      number(data.at("tick").get<uint64_t>(), 8);
      number(found->size(), 1);
      number(count, 1);
      for (size_t k = 0; k < count; k++) {
        const auto &p = found->at(chosen[first + k]);
        number(chosen[first + k], 1);
        number(p.at(8).get<uint32_t>() & 0xff, 1);
        number(uint32_t(p.at(7).get<int32_t>()) & 0xffff, 2);
        for (int axis = 0; axis < 3; axis++)
          number(std::bit_cast<uint32_t>(p.at(axis).get<float>()), 4);
        for (int axis = 3; axis < 7; axis++)
          number(uint16_t(int16_t(std::lround(
                     std::clamp(p.at(axis).get<double>(), -1.0, 1.0) * 32767.0))),
                 2);
      }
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
               std::weak_ptr<server::Peer> peer = {}) {
    auto self = weak_from_this();
    wire->request(std::move(command),
                  [self, kind = std::move(kind), peer](J j) {
                    if (auto owner = self.lock())
                      owner->response(std::move(j), kind, peer);
                  });
  }
  void lost() {
    ready = false;
    initializing = false;
    sessions.clear();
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
                std::weak_ptr<server::Peer> callbackPeer) {
    bool ok = j.value("ok", false);
    auto data = j.value("data", J::object());
    if (ok && data.contains("players"))
      lastWorld = data;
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
      map_hash = data.at("map").at("sha256");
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
    } else if (kind == "snapshot") {
      if (ok) {
        motion(data,false);
        motion(data,true);
        auto revision = data.at("revision").get<uint64_t>();
        bool full = (revision != full_revision &&
                     Clock::now() - last_full > std::chrono::milliseconds(200)) ||
                    Clock::now() - last_full > std::chrono::seconds(1);
        if (full) {
          event(data);
          full_revision = revision;
          last_full = Clock::now();
        }
        camera(data, full);
        props(data);
      } else
        lost();
    } else if (kind == "join" || kind == "action" || kind == "input") {
      auto peer = callbackPeer.lock();
      if (!peer)
        return;
      auto member = game->find_peer(peer);
      if (!member)
        return;
      auto s = sessions.find(member->actor_id);
      if (s == sessions.end() || s->second.peer.lock() != peer)
        return;
      if (kind == "join") {
        s->second.joining = false;
        s->second.ready = ok;
        if (ok)
          event(data, member->actor_id);
        else {
          event({{"error", j.value("error", "native_rejected")}},
                member->actor_id, 181);
          peer->disconnect();
        }
      } else if (!ok)
        event({{"error", j.value("error", "native_rejected")}},
              member->actor_id, 181);
      // Successful actions are batched into the next canonical state update,
      // never one whole reliable snapshot per clicking participant.
    }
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
    game->max_peers = 30;
    game->master_actor = -1;
    game->custom_props[std::string("server_name")] = room;
    game->custom_props[std::string("native_protocol")] = int32_t(1);
    game->custom_props[std::string("native_motion_ack")] = true;
    game->custom_props[std::string("native_motor")] = int32_t(1);
    game->custom_props[std::string("native_crouch")] = true;
    game->custom_props[std::string("native_camera_pose")] = true;
    game->custom_props[std::string("native_props")] = true;
    game->custom_props[std::string("native_costume_max")] = int32_t(43);
    game->lobby_props = {"server_name", "native_protocol", "native_map_sha256"};
  }
  void bridge_lost() { lost(); }
  const std::string &name() const { return room; }
  bool owns(const std::shared_ptr<server::Game> &g) const { return game == g; }
  void tick() {
    if (!wire->connected())
      return;
    if (!ready && !initializing) {
      initializing = true;
      request({{"op", "create"}, {"room", room}}, "create");
    }
    game->master_actor = -1;
    game->max_peers = 30;
    if (!ready)
      return;
    std::set<int32_t> live;
    for (auto &p : game->peers)
      if (auto peer = p.peer.lock()) {
        live.insert(p.actor_id);
        auto found = sessions.find(p.actor_id);
        if (found != sessions.end() && found->second.peer.lock() != peer) {
          request({{"op", "leave"}, {"room", room}, {"actor", p.actor_id}},
                  "leave");
          sessions.erase(found);
        }
        auto [it, added] =
            sessions.try_emplace(p.actor_id, Session{.peer = peer});
        if (!it->second.ready && !it->second.joining &&
            Clock::now() - it->second.since > std::chrono::seconds(5)) {
          std::cerr << "NATIVE no-hello actor=" << p.actor_id << std::endl;
          peer->disconnect();
        }
      }
    for (auto it = sessions.begin(); it != sessions.end();) {
      if (!live.contains(it->first)) {
        if (it->second.ready || it->second.joining)
          request({{"op", "leave"}, {"room", room}, {"actor", it->first}},
                  "leave");
        it = sessions.erase(it);
      } else
        ++it;
    }
    if (Clock::now() - last_query > std::chrono::milliseconds(50)) {
      last_query = Clock::now();
      request({{"op", "snapshot"}, {"room", room}}, "snapshot");
    }
  }
  std::shared_ptr<server::Game> game_ref() const { return game; }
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
  J snapshot() const {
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
            {"capacity", 30},
            {"master_actor", -1},
            {"worker_connected", ready},
            {"players", players},
            {"native_world", lastWorld}};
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
          owner->lastWorld = reply.at("data");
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
    if (!peer->is_authenticated() &&
        dynamic_cast<server::GameServerHandler *>(&handler) &&
        (code == 230 || code == 231)) {
      // A local SDK can reach GameServer before MasterServer's zero-delay
      // handler destruction has stored the ticket. Transfer the already-issued
      // invitation exactly once; never accept a claimed user id/name as
      // authority.
      auto token = req.parameters.find(221);
      if (token != req.parameters.end() && token->second.is<std::string>()) {
        for (auto &connection : manager.get_connections()) {
          if (!dynamic_cast<server::MasterServerHandler *>(connection.get()))
            continue;
          auto source = connection->get_peer();
          if (!source->persistent ||
              source->persistent->token != token->second.get<std::string>() ||
              !belongs(source) || !source->persistent->has_invitation() ||
              !game->matches_game_info(source->persistent->get_invitation()))
            continue;
          server::store_persistent_peer(manager, std::move(source->persistent));
          std::cerr << "NATIVE invitation handed from live Master to Game "
                       "authentication"
                    << std::endl;
          break;
        }
      }
    }
    if (!peer->is_authenticated())
      return false;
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
      // Native Luxon treats the first peer as creator for settings application.
      // The module removes ALL creation/settings overrides; no player becomes
      // authority.
      std::string nickname;
      auto props = req.parameters.find(249);
      if (props != req.parameters.end() &&
          props->second.is<server::ser::HashtablePtr>()) {
        auto &t = *props->second.get<server::ser::HashtablePtr>();
        auto nick = t.find(uint8_t(255));
        if (nick != t.end() && nick->second.is<std::string>() &&
            nick->second.get<std::string>().size() <= 192)
          nickname = nick->second.get<std::string>();
      }
      for (uint8_t key : {248, 249, 250, 251, 215, 218, 217, 233, 234, 235, 236,
                          237, 238, 239, 240, 247})
        req.parameters.erase(key);
      if (!nickname.empty()) {
        auto p = std::make_shared<server::ser::Hashtable>();
        (*p)[uint8_t(255)] = nickname;
        req.parameters[249] = p;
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
        if (Clock::now() - session.window > std::chrono::seconds(1)) {
          session.window = Clock::now();
          session.input_count = session.action_count = 0;
        }
        if (op == "hello") {
          session.motion_ack=payload.value("motion_ack",false);
          session.camera_pose=payload.value("camera_pose",false);
          session.props=payload.value("props",false);
          if (payload.value("protocol", 0) != 1 ||
              payload.value("map_sha256", "") != map_hash)
            return reject(handler, msg, req,
                          "Native client/map protocol mismatch");
          if (!session.ready && !session.joining) {
            session.joining = true;
            std::string name = "Player";
            auto ni = member->actor_props.find(uint8_t(255));
            if (ni != member->actor_props.end() && ni->second.is<std::string>())
              name = ni->second.get<std::string>();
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
          if (++session.input_count > 60)
            return reject(handler, msg, req, "Input rate exceeded");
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
              action != "festive_buy" && action != "festive_use" &&
              action != "board" && action != "disembark" && action != "costume" && action != "expression" && action != "drink_take" && action != "drink_sip" && action != "drink_return" && action != "role_primary" && action != "role_flight" && action != "role_broadcast" && action != "prop_grab" && action != "prop_release" && action != "prop_distance" && action != "quest" && action != "quest_press" && action != "role_goto" && action != "role_follow")
            return reject(handler, msg, req,
                          "Use the canonical native interaction API");
          if (++session.action_count > 10)
            return reject(handler, msg, req, "Action rate exceeded");
          request({{"op", "action"},
                   {"room", room},
                   {"actor", member->actor_id},
                   {"action", payload.at("value")}},
                  "action", peer);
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
    manager.add_scheduled_task(10, std::function<void()>(tick));
  };
  manager.add_scheduled_task(1, std::function<void()>(tick));
  manager.hookpoints.HandlerBase_HandleENetCommand_OnMessage =
      [&](server::HandlerBase &h, server::ser::Message &m,
          luxon::enet::EnetCommandHeader &) { return control.message(h, m); };
  manager.run();
}
