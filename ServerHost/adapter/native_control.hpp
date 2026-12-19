#pragma once
#include "native_voice.hpp"
#include "native_control_files.hpp"
#include <filesystem>
#include <fstream>
#include <map>
// Same private file-RPC surface as the LAN panel; all network/world mutations
// remain on Luxon's event loop. Never replay an unacknowledged reset/delete.
class NativeControl {
  using J = nlohmann::json;
  using Path = std::filesystem::path;
  server::ServerManager &manager;
  std::shared_ptr<NativeWire> wire;
  NativeVoiceGate voice;
  std::map<std::string, std::shared_ptr<NativeModule>> rooms;
  Path root = "control";
  Clock::time_point nextSnapshot{};
  using Files = NativeControlFiles;
  Files files{root};
  std::string pending;
  Clock::time_point deadline{};
  struct Progress {
    uint64_t epoch, tick;
    bool paused;
    Clock::time_point at;
  };
  std::map<std::string, Progress> progress;

  J definitions() const {
    J all = J::array();
    for (auto &[name, room] : rooms)
      all.push_back(room->definition());
    return all;
  }
  void add(const J &definition) {
    std::string name = definition.at("room");
    if (name.empty() || name.size() > 80 ||
        std::any_of(name.begin(), name.end(),
                    [](unsigned char c) { return c < 32; }))
      throw std::runtime_error("Invalid room name");
    if (rooms.contains(name))
      throw std::runtime_error("Room already exists");
    if (rooms.size() >= 16)
      throw std::runtime_error("Managed room limit reached");
    rooms.emplace(name, std::make_shared<NativeModule>(
                            manager, wire, name,
                            definition.value("requested_open", false)));
  }
  void complete(const std::string &id, J reply, bool persist = false,
                std::optional<Files::State> listing = {}) {
    std::optional<Files::Reply> result;
    if (pending == id) {
      pending.clear();
      result.emplace(Files::Reply{id, std::move(reply), std::move(listing)});
    }
    // A late world reply can still change the room definitions after a
    // timeout. Save that result without issuing a second acknowledgement.
    files.finish(std::move(result), persist ? std::optional<J>(definitions()) : std::nullopt);
  }
  void command(Files::Command command) {
    const auto &id = command.id;
    const auto &req = command.body;
    pending = id;
    deadline = command.received + std::chrono::seconds(4);
    try {
      if (Clock::now() >= deadline)
        throw std::runtime_error("Native command expired");
      std::string action = req.at("action");
      if (action == "list") {
        complete(id, nullptr, false, snapshot());
        return;
      }
      if (action == "create") {
        add({{"room", req.at("room")}, {"requested_open", false}});
        complete(id, {{"ok", true}, {"status", "starting-native-world"}}, true);
        return;
      }
      std::string name = req.at("room");
      auto it = rooms.find(name);
      if (it == rooms.end())
        throw std::runtime_error("Room not found");
      auto current = it->second->snapshot(false);
      if (req.value("app", "") != current.at("app").get<std::string>() ||
          req.value("version", "") != current.at("version").get<std::string>())
        throw std::runtime_error("Wrong native room identity");
      if (action == "password" || action == "password_clear") {
        // Keep the previous lock until the replacement is durably stored.
        if (action == "password")
          RoomPasswords::instance().set(name, req.at("record"));
        else
          RoomPasswords::instance().clear(name);
        it->second->apply_lock();
        std::cerr << "NATIVE room password " << (action == "password" ? "set" : "cleared") << " room=" << name << std::endl;
        complete(id, {{"ok", true}, {"password", action == "password"}});
        return;
      }
      it->second->admin(req, [this, id, name, action](J reply) {
        bool changed = reply.value("ok", false) &&
                       (action == "delete" || action == "open" || action == "close");
        if (changed && action == "delete") {
          rooms.erase(name);
          progress.erase(name);
          try {
            RoomPasswords::instance().clear(name);
          } catch (const std::exception &e) {
            std::cerr << "NATIVE room password cleanup failed: " << e.what() << std::endl;
            reply = {{"ok", false}, {"error", "Room removed but its password could not be cleared"}};
          }
        }
        complete(id, std::move(reply), changed);
      });
    } catch (const std::exception &e) {
      complete(id, {{"ok", false}, {"error", e.what()}});
    }
  }

public:
  NativeControl(server::ServerManager &m, std::shared_ptr<NativeWire> w)
      : manager(m), wire(std::move(w)), voice(m) {
    std::filesystem::create_directories(root / "inbox");
    std::filesystem::create_directories(root / "outbox");
    std::filesystem::permissions(root, std::filesystem::perms::owner_all);
    for (const auto &e : std::filesystem::directory_iterator(root / "inbox"))
      if (e.path().extension() == ".pending") {
        auto id = e.path().stem().string() + ".json";
        Files::save(root / "outbox" / id,
                    {{"ok", false},
                     {"error", "Previous command interrupted; refresh state before "
                        "deciding whether to repeat"}});
        auto cancelled = e.path();
        cancelled += ".cancelled";
        std::filesystem::rename(e.path(), cancelled);
      }
    // Before the rooms: each room advertises whether it is locked as it is made.
    RoomPasswords::instance().load(root / "room-passwords.json");
    if (std::filesystem::exists(root / "rooms.json")) {
      std::ifstream file(root / "rooms.json");
      J definitions;
      file >> definitions;
      if (!definitions.is_array() || definitions.size() > 16)
        throw std::runtime_error("Invalid native room definitions");
      for (const auto &d : definitions)
        add(d);
    } else {
      add({{"room", "RED Native Test"}, {"requested_open", true}});
      Files::save(root / "rooms.json", definitions());
    }
    wire->onLost = [this] {
      for (auto &[name, room] : rooms)
        room->bridge_lost();
    };
  }
  Files::State snapshot() {
    Files::State state;
    auto now = Clock::now();
    auto ms = std::chrono::duration_cast<std::chrono::milliseconds>(
                  std::chrono::system_clock::now().time_since_epoch()).count();
    state.data = {{"ok", true}, {"backend", "rust_native"},
                  {"timestamp", ms / 1000}, {"timestamp_ms", ms},
                  {"rooms", J::array()}, {"connections", manager.get_connection_count()},
                  {"client_creation", false}, {"gameplay_verified", false}};
    for (const auto &[name, room] : rooms) {
      auto info = room->snapshot(false);
      auto world = room->panel_world();
      if (info.value("worker_connected", false) && world->contains("tick")) {
        auto epoch = world->value("epoch", uint64_t(0));
        auto tick = world->at("tick").get<uint64_t>();
        auto paused = world->value("paused_empty", false);
        auto &last = progress[name];
        if (last.at == Clock::time_point{} || last.epoch != epoch ||
            last.tick != tick || last.paused != paused)
          last = {epoch, tick, paused, now};
        info["tick_age_ms"] = std::chrono::duration_cast<std::chrono::milliseconds>(now - last.at).count();
      } else {
        progress.erase(name);
      }
      state.worlds.push_back(std::move(world));
      state.data["rooms"].push_back(std::move(info));
    }
    return state;
  }
  void tick() {
    wire->pump();
    for (auto &[name, room] : rooms)
      room->tick();
    wire->flush();
    std::vector<std::shared_ptr<NativeModule>> current;
    for (auto &[name, room] : rooms)
      current.push_back(room);
    voice.tick(current);
    auto now = Clock::now();
    if (now >= nextSnapshot) {
      nextSnapshot = now + std::chrono::milliseconds(250);
      files.publish(snapshot());
    }
    if (!pending.empty() && now >= deadline) {
      auto id = pending;
      complete(id, {{"ok", false}, {"error", "Native command timed out; refresh state, do not blindly repeat"}});
    }
    if (auto request = files.take())
      command(std::move(*request));
  }
  bool message(server::HandlerBase &handler, server::ser::Message &message) {
    if (auto result = voice.message(handler, message); result.has_value())
      return *result;
    auto req = message.get_if<server::ser::OperationRequestMessage>();
    auto peer = handler.get_peer();
    if (!req || !peer)
      return false;
    if (!peer->is_authenticated()) {
      for (auto &[name, room] : rooms)
        if (room->on_message(handler, message))
          return true;
      return false;
    }
    if (auto gs = dynamic_cast<server::GameServerHandler *>(&handler)) {
      for (auto &[name, room] : rooms)
        if (room->owns(gs->get_current_game()))
          return room->on_message(handler, message);
    } else if (dynamic_cast<server::MasterServerHandler *>(&handler)) {
      auto target = req->parameters.find(255);
      if (target != req->parameters.end() && target->second.is<std::string>()) {
        auto it = rooms.find(target->second.get<std::string>());
        if (it != rooms.end())
          return it->second->on_message(handler, message);
      }
      if (!rooms.empty())
        return rooms.begin()->second->on_message(handler, message);
      if (req->operation_code != 226 && req->operation_code != 227 &&
          req->operation_code != 225)
        return false;
    } else
      return false;
    server::ser::OperationResponseMessage response{
        .operation_code = req->operation_code,
        .return_code = -3,
        .debug_message = "Only native server-managed rooms are permitted"};
    handler.send(peer->protocol->Serialize(response, message.encrypted));
    return true;
  }
};
