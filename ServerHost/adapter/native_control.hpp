#pragma once
#include "native_voice.hpp"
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
  std::map<std::string, Clock::time_point> pending;
  static void save(const Path &path, const J &value) {
    auto tmp = path;
    tmp += ".tmp";
    {
      std::ofstream f(tmp);
      f << value.dump(2);
      if (!f)
        throw std::runtime_error("Native control state write failed");
    }
    std::filesystem::rename(tmp, path);
  }
  void persist() {
    J definitions = J::array();
    for (auto &[name, room] : rooms)
      definitions.push_back(room->definition());
    save(root / "rooms.json", definitions);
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
  void complete(const std::string &id, J reply) {
    if (!pending.erase(id))
      return;
    save(root / "outbox" / id, reply);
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
        save(root / "outbox" / id,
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
      persist();
    }
    wire->onLost = [this] {
      for (auto &[name, room] : rooms)
        room->bridge_lost();
    };
  }
  J snapshot() const {
    J all = J::array();
    for (auto &[name, room] : rooms)
      all.push_back(room->snapshot());
    return {
        {"ok", true},
        {"backend", "rust_native"},
        {"timestamp", std::chrono::duration_cast<std::chrono::seconds>(
                          std::chrono::system_clock::now().time_since_epoch())
                          .count()},
        {"rooms", all},
        {"connections", manager.get_connection_count()},
        {"client_creation", false},
        {"gameplay_verified", false}};
  }
  void tick() {
    wire->pump();
    for (auto &[name, room] : rooms)
      room->tick();
    std::vector<std::shared_ptr<NativeModule>> current;
    for (auto &[name, room] : rooms)
      current.push_back(room);
    voice.tick(current);
    auto now = Clock::now();
    if (now < nextSnapshot)
      return;
    nextSnapshot = now + std::chrono::milliseconds(250);
    save(root / "state.json", snapshot());
    std::vector<std::string> expired;
    for (auto &[id, at] : pending)
      if (now - at > std::chrono::seconds(4))
        expired.push_back(id);
    for (const auto &id : expired)
      complete(
          id,
          {{"ok", false},
           {"error",
            "Native command timed out; refresh state, do not blindly repeat"}});
    int handled = 0;
    for (const auto &entry :
         std::filesystem::directory_iterator(root / "inbox")) {
      if (handled++ >= 16)
        break;
      auto path = entry.path();
      if (path.extension() != ".json" || entry.is_symlink() ||
          !entry.is_regular_file())
        continue;
      std::string id = path.filename();
      auto accepted = path;
      accepted.replace_extension(".pending");
      std::filesystem::rename(path, accepted);
      pending.emplace(id, now);
      try {
        if (std::filesystem::file_size(accepted) > 16384)
          throw std::runtime_error("Request too large");
        std::ifstream file(accepted);
        J req;
        file >> req;
        std::string action = req.at("action");
        if (action == "list") {
          complete(id, snapshot());
          std::filesystem::remove(accepted);
          continue;
        }
        if (action == "create") {
          add({{"room", req.at("room")}, {"requested_open", false}});
          persist();
          complete(id, {{"ok", true}, {"status", "starting-native-world"}});
          std::filesystem::remove(accepted);
          continue;
        }
        std::string name = req.at("room");
        auto it = rooms.find(name);
        if (it == rooms.end())
          throw std::runtime_error("Room not found");
        auto current = it->second->snapshot();
        if (req.value("app", "") != current.at("app").get<std::string>() ||
            req.value("version", "") !=
                current.at("version").get<std::string>())
          throw std::runtime_error("Wrong native room identity");
        if (action == "password" || action == "password_clear") {
          // Players already inside stay; only the next joins are asked. The record is a hash made by the panel.
          if (action == "password")
            RoomPasswords::instance().set(name, req.at("record"));
          else
            RoomPasswords::instance().clear(name);
          it->second->apply_lock();
          std::cerr << "NATIVE room password " << (action == "password" ? "set" : "cleared") << " room=" << name << std::endl;
          complete(id, {{"ok", true}, {"password", action == "password"}});
          std::filesystem::remove(accepted);
          continue;
        }
        it->second->admin(req, [this, id, accepted, name, action](J reply) {
          if (reply.value("ok", false)) {
            if (action == "delete") {
              rooms.erase(name);
              try { RoomPasswords::instance().clear(name); } catch (const std::exception &) {}
            }
            persist();
          }
          complete(id, std::move(reply));
          if (std::filesystem::exists(accepted))
            std::filesystem::remove(accepted);
        });
      } catch (const std::exception &e) {
        complete(id, {{"ok", false}, {"error", e.what()}});
        std::filesystem::remove(accepted);
      }
    }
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
