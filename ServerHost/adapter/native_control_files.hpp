#pragma once
#include "json.hpp"
#include <chrono>
#include <condition_variable>
#include <filesystem>
#include <fstream>
#include <iostream>
#include <memory>
#include <mutex>
#include <optional>
#include <thread>
#include <utility>
#include <vector>

// Only immutable state crosses this boundary. The worker never holds its mutex
// during JSON processing, file I/O or calls into Luxon. A slow disk can retain
// one snapshot in progress and one newer snapshot. The panel already submits
// one command at a time, so leave further commands on disk until the reply.
class NativeControlFiles {
  using J = nlohmann::json;
  using Path = std::filesystem::path;
  using Clock = std::chrono::steady_clock;

public:
  struct State {
    J data;
    std::vector<std::shared_ptr<const J>> worlds;
    // Compare the actual world roster, not the provisional connection
    // list. Motion and unrelated room changes keep the normal full cadence.
    J roster() const {
      J result = J::array();
      for (size_t i = 0; i < worlds.size(); ++i) {
        const J &world = *worlds[i];
        auto &room = result.emplace_back(J::array({data.at("rooms").at(i).at("room"),
                                                   world.value("epoch", uint64_t{})}));
        if (auto players = world.find("players"); players != world.end())
          for (const auto &p : *players)
            room.push_back({p.at("actor"), p.value("finery", 0), p.value("fineries", 0)});
      }
      return result;
    }
    // The panel reads this four times a second. Keep diagnostics, physics
    // and the film catalogue out of the normal status and public API paths.
    J summary() const {
      J result = data;
      for (size_t i = 0; i < worlds.size(); ++i) {
        const J &world = *worlds[i];
        auto &w = result.at("rooms").at(i)["native_world"] = J::object();
        for (auto key : {"epoch","tick","paused_empty","capacity","map","stage_roles","hall_lights","screen_play"})
          if (world.contains(key)) w[key] = world.at(key);
        if (world.contains("players")) {
          auto &rows = w["players"] = J::array();
          for (const auto &p : world.at("players")) {
            J row;
            for (auto key : {"actor","role","wing"})
              if (p.contains(key)) row[key] = p.at(key);
            rows.push_back(std::move(row));
          }
        }
        if (world.contains("quest")) {
          const auto &q = world.at("quest");
          for (auto key : {"teams","scores","difficulty","solved","goal","hunt"})
            if (q.contains(key)) w["quest"][key] = q.at(key);
          if (q.contains("rooms"))
            for (const auto &room : q.at("rooms"))
              w["quest"]["rooms"].push_back({{"id",room.at("id")}});
        }
        if (world.contains("screen")) {
          const auto &s = world.at("screen");
          for (auto key : {"fetcher","queue"})
            if (s.contains(key)) w["screen"][key] = s.at(key);
          if (s.contains("films")) {
            const auto &films = s.at("films");
            w["screen"]["films"] = films.is_structured() ? J(films.size()) : films;
          }
        }
      }
      return result;
    }
    J assemble() && {
      for (size_t i = 0; i < worlds.size(); ++i)
        data.at("rooms").at(i)["native_world"] = *worlds[i];
      return std::move(data);
    }
  };
  struct Command {
    std::string id;
    J body;
    Clock::time_point received;
  };
  struct Reply {
    std::string id;
    J body;
    std::optional<State> listing;
  };

  explicit NativeControlFiles(Path dir) : root(std::move(dir)), worker([this] { run(); }) {}
  ~NativeControlFiles() {
    {
      std::lock_guard guard(lock);
      stopping = true;
    }
    wake.notify_one();
    worker.join();
  }
  static void save(const Path &path, const J &value) {
    auto tmp = path;
    tmp += ".tmp";
    std::ofstream file(tmp);
    file << value;
    file.close();
    if (!file)
      throw std::runtime_error("Native control write failed: " + path.string());
    std::filesystem::rename(tmp, path);
  }
  void publish(State state) {
    {
      std::lock_guard guard(lock);
      latest = std::move(state);
    }
    wake.notify_one();
  }
  std::optional<Command> take() {
    std::lock_guard guard(lock);
    return std::exchange(inbox, std::nullopt);
  }
  void finish(std::optional<Reply> reply, std::optional<J> definitions = {}) {
    {
      std::lock_guard guard(lock);
      if (reply)
        outbox = std::move(reply);
      if (definitions)
        rooms = std::move(definitions);
    }
    wake.notify_one();
  }

private:
  const Path root;
  std::mutex lock;
  std::condition_variable wake;
  bool stopping = false;
  std::optional<State> latest;
  std::optional<Command> inbox;
  std::optional<Reply> outbox;
  std::optional<J> rooms;
  Clock::time_point lastError{};
  std::thread worker;

  void error(const std::exception &e) {
    auto now = Clock::now();
    if (lastError == Clock::time_point{} || now - lastError >= std::chrono::seconds(5)) {
      std::cerr << "NATIVE control file error: " << e.what() << std::endl;
      lastError = now;
    }
  }
  void answer(const std::string &id, const J &reply) {
    save(root / "outbox" / id, reply);
    auto accepted = root / "inbox" / id;
    std::filesystem::remove(accepted.replace_extension(".pending"));
  }
  bool poll() {
    for (const auto &entry : std::filesystem::directory_iterator(root / "inbox")) {
      auto path = entry.path();
      if (path.extension() != ".json" || entry.is_symlink() || !entry.is_regular_file())
        continue;
      auto accepted = path;
      accepted.replace_extension(".pending");
      std::filesystem::rename(path, accepted);
      Command command{path.filename().string(), nullptr, Clock::now()};
      try {
        if (std::filesystem::file_size(accepted) > 16384)
          throw std::runtime_error("Request too large");
        std::ifstream file(accepted);
        file >> command.body;
      } catch (const std::exception &e) {
        answer(command.id, {{"ok", false}, {"error", e.what()}});
        return false;
      }
      std::lock_guard guard(lock);
      inbox = std::move(command);
      return true;
    }
    return false;
  }
  void run() {
    bool busy = false;
    Clock::time_point nextFull{};
    J publishedRoster;
    std::optional<State> deferred;
    for (;;) {
      std::unique_lock guard(lock);
      wake.wait(guard, [&] { return stopping || latest || outbox || rooms; });
      const bool stop = stopping;
      auto state = std::exchange(latest, std::nullopt);
      auto reply = std::exchange(outbox, std::nullopt);
      auto definitions = std::exchange(rooms, std::nullopt);
      guard.unlock();
      if (stop && !state) state = std::move(deferred);
      if (state) deferred.reset();
      // Do not acknowledge a successful room change before saving it.
      if (definitions) {
        try {
          save(root / "rooms.json", *definitions);
        } catch (const std::exception &e) {
          error(e);
          if (reply)
            reply->body = {{"ok", false}, {"error", "Room change could not be saved. Refresh state before retrying."}};
        }
      }
      if (reply) {
        busy = false;
        try {
          if (reply->listing)
            reply->body = std::move(*reply->listing).assemble();
          answer(reply->id, reply->body);
        } catch (const std::exception &e) {
          error(e); // A .pending file is cancelled on startup, never replayed.
        }
      }
      if (state) {
        try {
          save(root / "summary.json", state->summary());
        } catch (const std::exception &e) {
          error(e);
        }
        // The full panel must not keep showing a departed actor or the
        // pending outfit after the world has confirmed a new one. Only
        // commit the comparison state once the atomic write succeeds.
        try {
          auto roster = state->roster();
          if (stop || Clock::now() >= nextFull || roster != publishedRoster) {
            save(root / "state.json", std::move(*state).assemble());
            publishedRoster = std::move(roster);
            nextFull = Clock::now() + std::chrono::milliseconds(900);
          } else deferred = std::move(state);
        } catch (const std::exception &e) {
          error(e); // A missing state file must not reset the game connection.
        }
      }
      if (stop)
        return;
      if (!busy) {
        try {
          busy = poll();
        } catch (const std::exception &e) {
          error(e);
        }
      }
    }
  }
};
