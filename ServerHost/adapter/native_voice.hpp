#pragma once
#include <optional>
#include <cstdlib> // arc4random_buf: glibc >= 2.36 declares it in stdlib.h
// Audio is relayed by the maintained Photon Voice protocol, not a game host.
// A one-use capability delivered to the real native game peer binds each voice
// connection to that peer. Usernames/claimed actor numbers never grant access.
class NativeVoiceGate {
  using J = nlohmann::json;
  server::ServerManager &manager;
  struct Grant {
    std::weak_ptr<server::Peer> human, master, voice;
    std::weak_ptr<server::Game> game;
    server::PeerPersistent *persistent = nullptr;
    std::string ticket, token, room;
    int actor = 0;
    uint8_t zone = 1;
    bool muted = false;
    std::vector<uint8_t> hears;
    bool consumed = false;
    Clock::time_point issued = Clock::now();
  };
  std::map<server::Peer *, Grant> grants;
  Clock::time_point zoned{};
  static bool voice_app(std::string app) {
    app.erase(std::remove(app.begin(), app.end(), '-'), app.end());
    return app == "dfc40a01c3a443959707b71118816d2b";
  }
  bool valid(const Grant &grant) const {
    auto p = grant.human.lock();
    auto g = grant.game.lock();
    return p && p->persistent && g && g->find_peer(p);
  }
  bool deny(server::HandlerBase &h, server::ser::Message &m, uint8_t code) {
    auto p = h.get_peer();
    server::ser::OperationResponseMessage r{
        .operation_code = code,
        .return_code = -3,
        .debug_message =
            "A live native game connection is required for this voice room"};
    h.send(p->protocol->Serialize(r, m.encrypted));
    return true;
  }
  void issue(Grant &g) {
    unsigned char random[16];
    arc4random_buf(random, sizeof(random));
    static const char *hex = "0123456789abcdef";
    g.ticket = "nv.";
    for (auto c : random) {
      g.ticket += hex[c >> 4];
      g.ticket += hex[c & 15];
    }
    g.issued = Clock::now();
    g.consumed = false;
    if (auto game = g.game.lock()) {
      server::Event event{
          .code = 184,
          .sender_actor_id = 0,
          .data =
              J({{"ticket", g.ticket}, {"room", g.room}, {"actor", g.actor}})
                  .dump()};
      event.receivers = std::unordered_set<int32_t>{g.actor};
      game->broadcast_event(event);
    }
  }

public:
  explicit NativeVoiceGate(server::ServerManager &m) : manager(m) {}
  void tick(const std::vector<std::shared_ptr<NativeModule>> &modules) {
    std::set<server::Peer *> live;
    for (const auto &module : modules)
      for (auto &[peer, actor] : module->ready_members()) {
        live.insert(peer.get());
        auto it = grants.find(peer.get());
        if (it == grants.end() || it->second.human.lock() != peer) {
          Grant g;
          g.human = peer;
          g.game = module->game_ref();
          g.actor = actor;
          g.room = module->name() + "_voice_";
          auto [added, _] = grants.insert_or_assign(peer.get(), std::move(g));
          issue(added->second);
        }
      }
    for (auto it = grants.begin(); it != grants.end();) {
      auto &g = it->second;
      if (!live.contains(it->first) || !valid(g)) {
        if (auto p = g.master.lock())
          p->disconnect();
        if (auto p = g.voice.lock())
          p->disconnect();
        it = grants.erase(it);
        continue;
      }
      auto voice = g.voice.lock();
      auto master = g.master.lock();
      if (voice && voice->persistent &&
          voice->persistent.get() == g.persistent) {
        g.token = voice->persistent->token;
        auto app = voice->persistent->app;
        for (auto &[name, weak] : app->get_games())
          if (name == g.room)
            if (auto room = weak.lock())
              if (room->find_peer(voice)) {
                room->max_peers = 60;
                room->master_actor = -1;
                room->is_visible = false;
                voice->persistent->invite(room);
              }
      }
      if (g.consumed && !voice && !master &&
          Clock::now() - g.issued > std::chrono::seconds(30)) {
        g.token.clear();
        g.persistent = nullptr;
        issue(g);
      }
      if (!g.consumed && Clock::now() - g.issued > std::chrono::seconds(30))
        issue(g);
      ++it;
    }
    // Ten times a second everybody's voice connection is told which zones it hears, from where
    // the world has them. A client cannot subscribe itself to another team's room: whatever it
    // asks for is replaced here, and what it sends is stamped with its own zone (see message).
    if (Clock::now() - zoned < std::chrono::milliseconds(100))
      return;
    zoned = Clock::now();
    for (auto &[id, g] : grants) {
      auto voice = g.voice.lock();
      auto game = g.game.lock();
      if (!voice || !game || !voice->persistent)
        continue;
      for (const auto &module : modules) {
        if (!module->owns(game))
          continue;
        g.zone = module->voice_zone(g.actor);
        g.muted = module->voice_muted(g.actor);
        auto hears = module->voice_hears(g.actor);
        bool seated = false;
        for (auto &[name, weak] : voice->persistent->app->get_games())
          if (name == g.room)
            if (auto room = weak.lock())
              if (auto *member = room->find_peer(voice)) {
                member->interest_groups.reset();
                for (uint8_t zone : hears)
                  member->interest_groups.set(zone);
                seated = true;
              }
        if (seated && hears != g.hears) {
          std::cerr << "NATIVE voice actor=" << g.actor << " speaks=" << int(g.zone) << " hears=";
          for (uint8_t zone : hears)
            std::cerr << int(zone) << ' ';
          std::cerr << std::endl;
          g.hears = std::move(hears);
        }
      }
    }
  }
  std::optional<bool> message(server::HandlerBase &h, server::ser::Message &m) {
    auto req = m.get_if<server::ser::OperationRequestMessage>();
    auto peer = h.get_peer();
    if (!req || !peer)
      return std::nullopt;
    auto code = req->operation_code;
    if (!peer->is_authenticated()) {
      if (dynamic_cast<server::MasterServerHandler *>(&h) &&
          (code == 230 || code == 231)) {
        auto app = req->parameters.find(224);
        if (app == req->parameters.end() || !app->second.is<std::string>() ||
            !voice_app(app->second.get<std::string>()))
          return std::nullopt;
        auto ticket = req->parameters.find(225),
             version = req->parameters.find(220);
        if (ticket == req->parameters.end() ||
            !ticket->second.is<std::string>() ||
            version == req->parameters.end() ||
            !version->second.is<std::string>() ||
            version->second.get<std::string>() != "v0.5.4.net3.native1")
          return deny(h, m, code);
        for (auto &[id, g] : grants)
          if (!g.consumed && valid(g) &&
              Clock::now() - g.issued < std::chrono::seconds(30) &&
              g.ticket == ticket->second.get<std::string>()) {
            g.consumed = true;
            g.ticket.clear();
            g.master = peer;
            req->parameters[225] =
                std::string("native-voice-") + std::to_string(g.actor);
            peer->enet_peer->set_disconnect_grace(30000, 12);
            return false;
          }
        return deny(h, m, code);
      }
      if (dynamic_cast<server::GameServerHandler *>(&h) &&
          (code == 230 || code == 231)) {
        auto token = req->parameters.find(221);
        if (token == req->parameters.end() || !token->second.is<std::string>())
          return std::nullopt;
        for (auto &[id, g] : grants) {
          auto master = g.master.lock();
          bool handed =
              master && master->persistent &&
              master->persistent->token == token->second.get<std::string>();
          if (!handed && g.token != token->second.get<std::string>())
            continue;
          if (!valid(g))
            return deny(h, m, code);
          if (handed) {
            g.persistent = master->persistent.get();
            g.token = master->persistent->token;
            server::store_persistent_peer(manager,
                                          std::move(master->persistent));
          }
          g.voice = peer;
          peer->enet_peer->set_disconnect_grace(30000, 12);
          return false;
        }
      }
      return std::nullopt;
    }
    if (!voice_app(std::string(peer->persistent->app->id)))
      return std::nullopt;
    Grant *grant = nullptr;
    for (auto &[id, g] : grants)
      if (valid(g) &&
          (g.master.lock() == peer || g.persistent == peer->persistent.get())) {
        grant = &g;
        break;
      }
    if (!grant)
      return deny(h, m, code);
    auto &g = *grant;
    peer->enet_peer->set_disconnect_grace(30000, 12);
    if (dynamic_cast<server::MasterServerHandler *>(&h)) {
      if (code == 226 || code == 227) {
        auto name = req->parameters.find(255);
        if (name == req->parameters.end() || !name->second.is<std::string>() ||
            name->second.get<std::string>() != g.room)
          return deny(h, m, code);
        g.persistent = peer->persistent.get();
        g.token = peer->persistent->token;
        return false;
      }
      if (code == 225)
        return deny(h, m, code);
      return false;
    }
    auto gs = dynamic_cast<server::GameServerHandler *>(&h);
    if (!gs)
      return deny(h, m, code);
    auto game = gs->get_current_game();
    if (!game || game->id != g.room)
      return deny(h, m, code);
    g.voice = peer;
    g.token = peer->persistent->token;
    game->max_peers = 60;
    game->master_actor = -1;
    game->is_visible = false;
    if (code == 226 || code == 227) {
      auto props = std::make_shared<server::ser::Hashtable>();
      (*props)[std::string("native_game_actor")] = int32_t(g.actor);
      req->parameters[249] = props;
      for (uint8_t key : {248, 250, 251, 215, 218, 217, 233, 234, 235, 236, 237,
                          238, 239, 240, 247})
        req->parameters.erase(key);
      return false;
    }
    if (code == 252) {
      auto target = req->parameters.find(254),
           properties = req->parameters.find(251);
      auto self = game->find_peer(peer);
      if (self && target != req->parameters.end() &&
          target->second.is<int32_t>() &&
          target->second.get<int32_t>() == self->actor_id &&
          properties != req->parameters.end() &&
          properties->second.is<server::ser::HashtablePtr>()) {
        const auto &p = *properties->second.get<server::ser::HashtablePtr>();
        if (p.size() == 1) {
          const auto &[key, value] = *p.begin();
          if (key.is<uint8_t>() && key.get<uint8_t>() == 255 &&
              value.is<std::string>() && value.get<std::string>().size() <= 192)
            return false;
        }
      }
      return deny(h, m, code);
    }
    if (code == 253) {
      // Sound (event 203, or 202 carrying bytes in the older transport) goes to the speaker's own
      // zone and to nobody named by hand. Voice descriptions (202 with a table) still reach all,
      // so that a listener who walks into the zone later can decode what is already playing.
      auto kind = req->parameters.find(244), data = req->parameters.find(245);
      uint8_t event = kind != req->parameters.end() && kind->second.is<uint8_t>() ? kind->second.get<uint8_t>() : 0;
      bool sound = event == 203 || (event == 202 && data != req->parameters.end() && data->second.is<server::ser::ByteArray>());
      if (sound && g.muted)
        return true; // muted by the host: dropped here, whatever the client does
      if (sound) {
        req->parameters[240] = uint8_t(g.zone);
        req->parameters.erase(252);
        req->parameters.erase(246);
      }
    }
    return false;
  }
};
