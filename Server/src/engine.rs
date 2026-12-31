use crate::{
    PROTOCOL,
    world::{Action, Input, LedgerFile, Map, Room, SavedRoom},
};
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{
    collections::BTreeMap,
    fs,
    path::Path,
    sync::Arc,
    time::{Instant, SystemTime, UNIX_EPOCH},
};
mod checkpoint;
pub use checkpoint::CheckpointWriter;

type Result<T> = std::result::Result<T, String>;
#[derive(Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Request {
    pub v: u16,
    pub id: u64,
    pub command: Command,
}
#[derive(Debug, Deserialize)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum Command {
    Create {
        room: String,
    },
    Open {
        room: String,
        open: bool,
    },
    Delete {
        room: String,
    },
    Reset {
        room: String,
    },
    Join {
        room: String,
        actor: i32,
        name: String,
        /// (come_back.rs) The secret this game is given, and the one it had before its connection was lost.
        #[serde(default)]
        back: Option<String>,
        #[serde(default)]
        was: Option<String>,
    },
    /// Private adapter lookup before joining. Neither the invitation nor
    /// the resulting profile belongs in a snapshot or a log.
    Admission {
        room: String,
        invitation: String,
        proof: String,
    },
    Leave {
        room: String,
        actor: i32,
        /// The connection was lost; nobody said goodbye.
        #[serde(default)]
        lost: bool,
    },
    ResolveWardrobe {
        room: String,
        actor: i32,
        previous: i32,
        retired: bool,
    },
    /// Private transport notification. A silent passenger can still reconnect
    /// to the same session after the express has reclaimed their place.
    TrainTimeout {
        room: String,
        actor: i32,
    },
    Input {
        room: String,
        actor: i32,
        input: Input,
    },
    Action {
        room: String,
        actor: i32,
        action: Action,
        /// Negotiated by the local adapter. Old adapters still need pages in snapshots.
        #[serde(default)]
        direct: bool,
        #[serde(default)]
        reconnect: bool,
    },
    Role { room: String, actor: i32, role: RoleWord },
    /// Trusted control only: every prop back to its authored place.
    PropsReset {
        room: String,
    },
    Snapshot {
        room: String,
        #[serde(default)]
        known: Option<[u64; 3]>,
    },
    Status,
    Ping,
}
/// What the control says a role is. Every adapter there is hands the panel's «role» on as it stands, so the panel's test run of New Year comes this way too, for actor 0,
/// who is nobody: no adapter had to be changed for it on the last day of the year. Anywhere else these two words are no role.
#[derive(Clone, Copy, Debug, Deserialize)]
#[serde(untagged)]
pub enum RoleWord { Role(crate::world::StageRole), NewYear(NewYearWord) }
#[derive(Clone, Copy, Debug, Deserialize, PartialEq)]
pub enum NewYearWord {
    #[serde(rename = "new_year_test:on")] On,
    #[serde(rename = "new_year_test:off")] Off,
}
#[derive(Deserialize, Serialize)]
#[serde(deny_unknown_fields)]
struct Store {
    schema: u16,
    map_sha256: String,
    rooms: Vec<SavedRoom>,
}
pub struct Engine {
    pub map: Arc<Map>,
    pub rooms: BTreeMap<String, Room>,
    epoch: u64,
    dirty: bool,
    saved: checkpoint::Marks,
    timings: Vec<u64>,
    steps: u64,
    /// The stage screen's fetcher (screen_video.rs), when the world has a state directory for it.
    screen: Option<crate::world::ScreenLink>,
    photos: Option<Arc<crate::world::photo_archive::Writer>>,
    desk: Option<std::path::PathBuf>,
}
impl Engine {
    pub fn new(map: Map) -> Self {
        Self {
            map: Arc::new(map),
            rooms: BTreeMap::new(),
            epoch: SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap()
                .as_millis() as u64,
            dirty: false,
            saved: checkpoint::Marks::default(),
            timings: Vec::new(),
            steps: 0,
            screen: None,
            photos: None,
            desk: None,
        }
    }
    pub fn load(&mut self, path: &Path) -> Result<()> {
        if !path.exists() {
            return Ok(());
        }
        if fs::symlink_metadata(path)
            .map_err(|e| e.to_string())?
            .file_type()
            .is_symlink()
        {
            return Err("state_symlink".into());
        }
        let data = fs::read(path).map_err(|e| e.to_string())?;
        if data.len() > 2 * 1024 * 1024 {
            return Err("state_too_large".into());
        }
        let state: Store = serde_json::from_slice(&data).map_err(|e| e.to_string())?;
        if state.schema != 1 || state.map_sha256 != self.map.glb_sha256 || state.rooms.len() > 16 {
            return Err("state_map_incompatible".into());
        }
        let EstateFile { rooms: mut estates, back: mut lost, mut jail, mut sparklers, mut goods, mut bar, mut trees, mut fox, mut presents, .. } = read_estate(&estate_path(path));
        for saved in state.rooms {
            if self.rooms.contains_key(&saved.room) {
                return Err("duplicate_saved_room".into());
            }
            // (2.32) The estate's progress from the side file; a side entry the main save cannot accept (older or
            // newer than its room, a crash between the two renames) is dropped instead of refusing the whole save.
            let mut room = match estates.remove(&saved.room) {
                Some(e) => {
                    let mut merged = saved.clone();
                    merged.activities.set_estate(e);
                    Room::restore(merged, self.map.clone(), self.epoch).or_else(|err| {
                        eprintln!("estate_side_rejected: {} {err} (keeping the main save's)", saved.room);
                        Room::restore(saved, self.map.clone(), self.epoch)
                    })?
                }
                None => Room::restore(saved, self.map.clone(), self.epoch)?,
            };
            room.photos.writer = self.photos.clone();
            room.lost_load(lost.remove(&room.room).unwrap_or_default());
            room.jail_load(jail.remove(&room.room).unwrap_or_default());
            room.gift_sparklers_load(sparklers.remove(&room.room).unwrap_or_default());
            room.goods_load(goods.remove(&room.room).unwrap_or_default());
            room.bar_load(bar.remove(&room.room).unwrap_or_default());
            room.tree_load(trees.remove(&room.room));
            room.fox_load(fox.remove(&room.room).unwrap_or_default());
            room.presents_load(presents.remove(&room.room).unwrap_or_default());
            self.rooms.insert(room.room.clone(), room);
        }
        // (2.31) The score ledger lives beside the checkpoint (an older world never reads it); a missing or unreadable
        // side file only means no history: each person's points then get one `restore` line.
        let mut ledgers = read_ledger(&ledger_path(path)).rooms;
        for (name, room) in self.rooms.iter_mut() {
            room.ledger_restore(ledgers.remove(name));
        }
        // Left unrecorded, so the first save writes the side file (with any `restore` lines booked just now).
        self.saved = checkpoint::Marks::default();
        Ok(())
    }
    pub fn detach_all(&mut self) {
        for room in self.rooms.values_mut() {
            let s = room.snapshot();
            for p in s["players"].as_array().unwrap() {
                let _ = room.leave_lost(p["actor"].as_i64().unwrap() as i32);
            }
        }
        self.dirty = true;
    }
    pub fn step(&mut self) {
        let start = Instant::now();
        for room in self.rooms.values_mut() {
            room.step();
        }
        self.steps += 1;
        if self.steps % crate::ticks(1.) == 0 {
            self.desk_look();
        }
        if self.steps % crate::ticks(2.) == 0 && self.rooms.values().any(|r| r.len() > 0) {
            self.dirty = true;
        }
        if self.timings.len() == 1024 {
            self.timings.remove(0);
        }
        self.timings.push(start.elapsed().as_micros() as u64);
        if self.steps % 15 == 0 {
            self.screen_sync();
        }
    }
    pub fn attach_photos(&mut self, dir: std::path::PathBuf) -> std::io::Result<()> {
        self.photos = Some(crate::world::photo_archive::Writer::start(dir)?);
        for room in self.rooms.values_mut() {
            room.photos.writer = self.photos.clone();
        }
        Ok(())
    }
    /// Hand the stage screen's queue to the fetcher through files in `dir` (see screen_video.rs).
    pub fn attach_screen(&mut self, dir: std::path::PathBuf) -> std::io::Result<()> {
        self.screen = Some(crate::world::ScreenLink::start(dir)?);
        Ok(())
    }
    /// (2.35) A word from this machine only: `red-native-world finery <state-dir> status|release[1-6]` leaves it in the private
    /// state directory and waits for the answer beside it.
    pub fn attach_desk(&mut self, dir: std::path::PathBuf) {
        self.desk = Some(dir);
    }
    fn desk_look(&mut self) {
        let Some(dir) = &self.desk else { return };
        let ask = dir.join("finery.ask");
        let Ok(what) = std::fs::read_to_string(&ask) else { return };
        let _ = std::fs::remove_file(&ask);
        let mut said = serde_json::Map::new();
        for (name, room) in &mut self.rooms {
            if let Some(kind) = what.trim().strip_prefix("release") {
                self.dirty |= room.finery_release(kind.parse().unwrap_or(if kind.is_empty() { 0 } else { usize::MAX }));
            }
            said.insert(name.clone(), room.finery_status());
        }
        let _ = std::fs::write(dir.join("finery.said"), Value::Object(said).to_string());
    }
    /// Twice a second: tell the fetcher what the queues hold, and the rooms what it has made of them.
    pub fn screen_sync(&mut self) {
        let Self { screen, rooms, .. } = self;
        let Some(link) = screen.as_mut() else { return };
        link.want(rooms.values().flat_map(|r| r.screen_wanted()).collect(), rooms.values().flat_map(|r| r.screen_cards()).collect());
        if let Some(status) = link.latest() {
            let now = SystemTime::now().duration_since(UNIX_EPOCH).map_or(0., |d| d.as_secs_f64());
            for room in rooms.values_mut() {
                room.screen_status(status, now);
            }
        }
    }
    fn room(&mut self, id: &str) -> Result<&mut Room> {
        self.rooms.get_mut(id).ok_or("room_not_found".into())
    }
    /// One newline-delimited IPC request to one bounded reply.
    ///
    /// Player-supplied `input`/`action` JSON is embedded verbatim by the
    /// transport, so a request that does not decode is an ordinary rejected
    /// command for that caller. It must keep its own id: the transport treats
    /// an unknown reply id as a broken bridge and disconnects every room.
    pub fn reply(&mut self, line: &[u8], limit: usize) -> Vec<u8> {
        #[derive(Deserialize)]
        struct Head {
            id: u64,
        }
        let failure = |id: u64, error: &str| {
            serde_json::to_vec(&json!({"v":PROTOCOL,"id":id,"ok":false,"error":error}))
                .expect("static reply")
        };
        let req = match serde_json::from_slice::<Request>(line) {
            Ok(req) => req,
            Err(_) => {
                let id = serde_json::from_slice::<Head>(line).map_or(0, |h| h.id);
                return failure(id, "invalid_request");
            }
        };
        let id = req.id;
        match serde_json::to_vec(&self.handle(req)) {
            Ok(bytes) if bytes.len() <= limit => bytes,
            _ => failure(id, "response_too_large"),
        }
    }
    pub fn handle(&mut self, req: Request) -> Value {
        let id = req.id;
        let result = if req.v != PROTOCOL {
            Err("protocol_mismatch".into())
        } else {
            self.execute(req.command)
        };
        match result {
            Ok(data) => json!({"v":PROTOCOL,"id":id,"ok":true,"data":data}),
            Err(error) => json!({"v":PROTOCOL,"id":id,"ok":false,"error":error}),
        }
    }
    fn execute(&mut self, cmd: Command) -> Result<Value> {
        match cmd {
            Command::Create { room } => {
                if self.rooms.len() >= 16 {
                    return Err("room_limit".into());
                }
                if self.rooms.contains_key(&room) {
                    return Err("room_exists".into());
                }
                let mut r = Room::new(room.clone(), self.map.clone(), self.epoch)?;
                r.photos.writer = self.photos.clone();
                let state = r.snapshot();
                self.rooms.insert(room, r);
                self.dirty = true;
                Ok(state)
            }
            Command::Open { room, open } => {
                let r = self.room(&room)?;
                r.open = open;
                r.revision += 1;
                let mut s = r.snapshot();
                // Static prop descriptions travel once, with the room opening;
                // the transport publishes them as a room property.
                s["prop_defs"] = r.prop_defs();
                s["quest_defs"] = r.quest_defs();
                // The world's rate (ticks a second): clients count the ticks they are told of by it.
                s["tick_hz"] = json!(crate::TICK_HZ);
                s["bridge_delta"] = json!(1);
                // Knows `back`, `was` and `lost` (come_back.rs).
                s["back"] = json!(1);
                s["bridge_reconnect"] = json!(1);
                s["bridge_admission"] = json!(1);
                self.dirty = true;
                Ok(s)
            }
            Command::Reset { room } => {
                let open = self.rooms.get(&room).ok_or("room_not_found")?.open;
                self.epoch = self.epoch.wrapping_add(1);
                let mut fresh = Room::new(room.clone(), self.map.clone(), self.epoch)?;
                fresh.open = open;
                fresh.photos.writer = self.photos.clone();
                // (2.31) The history outlives a whole reset; everybody's points going to 0 is booked in it.
                if let Some(old) = self.rooms.get_mut(&room) {
                    fresh.ledger_carry(old);
                    fresh.titles_carry(old);
                    fresh.gears_carry(old);
                    fresh.finery_carry(old);
                }
                let state = fresh.snapshot();
                self.rooms.insert(room, fresh);
                self.dirty = true;
                Ok(state)
            }
            Command::Delete { room } => {
                self.rooms.remove(&room).ok_or("room_not_found")?;
                self.dirty = true;
                Ok(json!({"deleted":true}))
            }
            Command::Admission { room, invitation, proof } => {
                let r = self.rooms.get(&room).ok_or("room_not_found")?;
                let profile = r.admission_profile(&invitation, &proof)?;
                Ok(json!({"profile":format!("{profile:016x}")}))
            }
            Command::Join { room, actor, name, back, was } => {
                let r = self.room(&room)?;
                let asked = was.is_some();
                let returned = r.join_back(actor, name, back, was)?;
                let mut s = r.snapshot();
                if asked {
                    s["returned"] = json!(if returned { "restored" } else { "new" });
                }
                self.dirty = true;
                Ok(s)
            }
            Command::Leave { room, actor, lost } => {
                let r = self.room(&room)?;
                if lost { r.leave_lost(actor)? } else { r.leave(actor)? }
                let ack = json!({"left":actor,"tick":r.tick,"revision":r.revision});
                self.dirty = true;
                Ok(ack)
            }
            Command::ResolveWardrobe { room, actor, previous, retired } => {
                let incumbent = self.room(&room)?.resolve_wardrobe(actor, previous, retired)?;
                self.dirty = true;
                Ok(json!({"wardrobe_incumbent":incumbent}))
            }
            Command::TrainTimeout { room, actor } => {
                let released = self.room(&room)?.release_silent_rider(actor);
                self.dirty |= released;
                Ok(json!({"released":released}))
            }
            Command::Input { room, actor, input } => {
                let r = self.room(&room)?;
                r.input(actor, input)?;
                Ok(json!({"accepted":true,"tick":r.tick}))
            }
            Command::Action {
                room,
                actor,
                action,
                direct,
                reconnect,
            } => {
                let r = self.room(&room)?;
                let ledger = direct && matches!(&action, Action::Quest {
                    command: crate::world::QuestCommand::Ledger { .. }
                });
                // The owner can see an accepted change before the next public batch.
                // Only these simple assignments have a wire value determined by the request.
                let personal = if direct {
                    match &action {
                        Action::Expression { weights } => Some(json!({"actor":actor,"expressions":weights})),
                        Action::Costume { preset } => Some(json!({"actor":actor,"costume":preset})),
                        Action::Colors { colors } => Some(json!({"actor":actor,"colors":colors.to_ascii_lowercase()})),
                        _ => None,
                    }
                } else { None };
                let incumbent = r.bridge_action(actor, action, reconnect)?;
                let mut ack = json!({"accepted":true,"tick":r.tick,"revision":r.revision,"epoch":r.epoch});
                if let Some(old) = incumbent {
                    ack["wardrobe_incumbent"] = json!(old);
                }
                if ledger {
                    ack["ledger"] = r.take_private_ledger();
                }
                if let Some(player) = personal {
                    ack["player"] = player;
                }
                self.dirty = true;
                Ok(ack)
            }
            Command::Role { room, actor, role } => {
                let r = self.room(&room)?;
                match role {
                    RoleWord::Role(role) => r.set_role(actor, role)?,
                    RoleWord::NewYear(word) if actor == 0 => r.year_test(word == NewYearWord::On)?,
                    RoleWord::NewYear(_) => return Err("invalid_role".into()),
                }
                Ok(r.snapshot())
            }
            Command::PropsReset { room } => {
                let r = self.room(&room)?;
                r.props_reset();
                Ok(r.snapshot())
            }
            Command::Snapshot { room, known } => {
                let r = self.room(&room)?;
                if known == Some([r.epoch, r.tick, r.revision]) {
                    return Ok(json!({"unchanged":true}));
                }
                if crate::world::player_trace() {
                    eprintln!("PLAYERTRACE Q {:.1} {}", crate::world::wall_ms(), r.tick);
                }
                Ok(r.snapshot())
            }
            Command::Ping => {
                Ok(json!({"protocol":PROTOCOL,"engine":crate::physics::ENGINE,"tick_hz":crate::TICK_HZ,"epoch":self.epoch}))
            }
            Command::Status => {
                let mut samples = self.timings.clone();
                samples.sort_unstable();
                let percentile = |p: usize| {
                    if samples.is_empty() {
                        0
                    } else {
                        samples[((samples.len() - 1) * p) / 100]
                    }
                };
                Ok(
                    json!({"engine":crate::physics::ENGINE,"tick_hz":crate::TICK_HZ,"physics_errors":crate::physics::errors(),"unity":false,"epoch":self.epoch,"protocol":PROTOCOL,"physics_colliders":self.map.colliders.len(),"rooms":self.rooms.values().map(Room::snapshot).collect::<Vec<_>>(),"tick_samples":samples.len(),"step_p95_us":percentile(95),"step_p99_us":percentile(99),"step_max_us":samples.last().copied().unwrap_or(0)}),
                )
            }
        }
    }
}

/// (2.31) The score ledger's side file: `worlds.json` → `worlds.ledger.json`.
pub fn ledger_path(state: &Path) -> std::path::PathBuf {
    state.with_extension("ledger.json")
}
/// (2.32) The estate side file: `worlds.json` → `worlds.estate.json` (activities::EstateSave by room). A 2.31 world
/// never reads it; a missing or unreadable one means the main save's (default) progress.
pub fn estate_path(state: &Path) -> std::path::PathBuf {
    state.with_extension("estate.json")
}
#[derive(Serialize, Deserialize, Clone, Debug, Default)]
pub struct EstateFile {
    pub schema: u16,
    #[serde(default)]
    pub rooms: BTreeMap<String, crate::activities::EstateSave>,
    /// Who is here, for the case that the server goes down now, and who was lost (come_back.rs). An older world passes over it.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub back: BTreeMap<String, Vec<crate::world::Lost>>,
    /// Who still has to serve in the prison (come_back.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub jail: BTreeMap<String, crate::world::SavedJail>,
    /// Gifted sparklers beyond the six a name that the save itself holds (festive_gifts.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub sparklers: BTreeMap<String, BTreeMap<String, u8>>,
    /// The newer goods of the stall in bags, hands and round necks, and the fortunes read (goods.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub goods: BTreeMap<String, crate::world::SavedGoods>,
    /// The bar's switch, jar and tower (bar.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub bar: BTreeMap<String, crate::world::SavedBar>,
    /// The great tree: its lights as the host left them, and what hangs on it (great_tree.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub trees: BTreeMap<String, crate::world::SavedTree>,
    /// Whom the fox trusts, and how much (fox.rs). An older world passes over it.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub fox: BTreeMap<String, crate::world::SavedFox>,
    /// Who has opened which present under the great tree, and when the next is theirs (presents.rs). An older world passes over it.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub presents: BTreeMap<String, crate::world::SavedPresents>,
}
pub fn read_estate(path: &Path) -> EstateFile {
    let read = || -> Result<EstateFile> {
        if fs::symlink_metadata(path).map_err(|e| e.to_string())?.file_type().is_symlink() {
            return Err("estate_symlink".into());
        }
        let data = fs::read(path).map_err(|e| e.to_string())?;
        if data.len() > 2 * 1024 * 1024 {
            return Err("estate_too_large".into());
        }
        let file: EstateFile = serde_json::from_slice(&data).map_err(|e| e.to_string())?;
        if file.schema != 1 {
            return Err("estate_schema".into());
        }
        Ok(file)
    };
    if !path.exists() {
        return EstateFile::default();
    }
    read().unwrap_or_else(|e| {
        eprintln!("estate_unreadable: {e} (starting with the main save's progress)");
        EstateFile::default()
    })
}
pub fn read_ledger(path: &Path) -> LedgerFile {
    let read = || -> Result<LedgerFile> {
        if fs::symlink_metadata(path).map_err(|e| e.to_string())?.file_type().is_symlink() {
            return Err("ledger_symlink".into());
        }
        let data = fs::read(path).map_err(|e| e.to_string())?;
        if data.len() > 32 * 1024 * 1024 {
            return Err("ledger_too_large".into());
        }
        let file: LedgerFile = serde_json::from_slice(&data).map_err(|e| e.to_string())?;
        if file.schema != 1 {
            return Err("ledger_schema".into());
        }
        Ok(file)
    };
    if !path.exists() {
        return LedgerFile::default();
    }
    read().unwrap_or_else(|e| {
        eprintln!("ledger_unreadable: {e} (starting with no history)");
        LedgerFile::default()
    })
}

#[cfg(test)]
mod new_year_word_tests {
    use super::*;
    /// The panel's test run of New Year comes as a role for nobody, the way every adapter hands a role on. (The room's own clock stands on a summer's day: world/new_year.rs.)
    #[test]
    fn the_panels_two_words_are_for_actor_nought_alone() {
        let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut call = |c: Value| -> Value { serde_json::from_slice(&e.reply(&serde_json::to_vec(&json!({"v":1,"id":3,"command":c})).unwrap(), 1 << 20)).unwrap() };
        let role = |actor: i32, role: &str| json!({"op":"role","room":"r","actor":actor,"role":role});
        call(json!({"op":"create","room":"r"}));
        call(json!({"op":"open","room":"r","open":true}));
        assert_eq!(call(role(0, "new_year_test:on"))["error"], "new_year_nobody");
        call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
        // Nobody's role can be that, and nobody has another.
        assert_eq!(call(role(1, "new_year_test:on"))["error"], "invalid_role");
        assert!(!call(role(0, "host"))["error"].is_null());
        for word in ["new_year_test", "new_year_test:", "New_Year_Test:on", "On", ""] { assert_eq!(call(role(0, word))["error"], "invalid_request", "{word}"); }
        let reply = call(role(0, "new_year_test:on"));
        assert!(reply["error"].is_null() && reply["data"]["new_year"][4] == true, "{reply}");
        assert_eq!(call(role(0, "new_year_test:on"))["error"], "new_year_test_runs");
        // A real role is given meanwhile as always.
        assert_eq!(call(role(1, "bartender"))["data"]["players"][0]["role"]["kind"], "bartender");
        assert_eq!(call(role(0, "new_year_test:off"))["data"]["new_year"][4], false);
        assert!(call(role(0, "new_year_test:off"))["error"].is_null(), "stopped twice is stopped");
    }
}

#[cfg(test)]
mod admission_tests {
    use super::*;

    // Disposable RSA-2048 key, OpenSSL dgst -sha256 -sign over the UTF-8
    // admission domain, room and invitation separated by LF, no trailing LF.
    const ROOM: &str = "Winter雪";
    const INVITATION: &str = "AbCdEf0123456789AbCdEf0123456789";
    const PROOF: &str = concat!(
        "de0ac1aeb35adbe4ac9d0875f711732277b554af2080995176e306894f2e32bb5c17a01a87096477a3e81e38df022e97",
        "118fec9187216441f75a17939711ff4c14581433b4d242ed8dce8355d2a407e87d6a2d29de96e5efe2e2a03433b7a045",
        "cc316d2ac29aecc9a0eb88b252b14e724367030ff12ae73a38b0180e94570bdbf18a9c800204c620eae51c167d6dff29",
        "e0a258f98d92cd16678e8db90a8858406cc99f5a34f3e63de3f28c107a20d7fb04d27af7d2e2db5fff2a3d2a139ccb26",
        "22e6bdda48dc597b4605e84bab1d8592e64e3977ff7393739b58184c44f7e0bdd91d13fddd6a53cb9ff8def5d42f22cf",
        "91dc7f131c2fbeadc0b0e8dda23e98cb6427407a358e498c3952f300f39596c9fa16527cdfb23f31135b6e96ec4ca844",
        "0a30d5ff524b1c3844c3de07e90d4578f2a1615cc5e1844fc51596b8b1cc94cb276f1849a88e8735418f6f87d7a96cf4",
        "2cb9dfcc82b923cfabab8c1716f9b3c032d68346445420feefa06962ea817efd993542748e673a7a04cdab342500bf38",
        "41c2d45c9a09c65692f24e2b0c6a99f48b26a4a118d0b08cb9b7c0f1f9c90781b153fce000327359831c24d13495ed20",
        "427581906d374d6c3fb26caec22a2d919849608846daa166556dede891ee6bb043808e06a5a45c4c71a0072558ff35eb",
        "50c9b602fa6c6f515c21dceb44ddaf01eac0bac12cda4c17edace9d32315bf72",
    );

    fn request(engine: &mut Engine, room: &str, invitation: &str, proof: &str) -> Value {
        let line = json!({"v":PROTOCOL, "id":24, "command":{
            "op":"admission", "room":room, "invitation":invitation, "proof":proof
        }});
        serde_json::from_slice(&engine.reply(line.to_string().as_bytes(), 256)).unwrap()
    }

    #[test]
    fn admission_only_reports_the_room_profile_to_the_private_bridge() {
        let mut engine = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        engine.execute(Command::Create { room: ROOM.into() }).unwrap();
        let opened = engine.execute(Command::Open { room: ROOM.into(), open: true }).unwrap();
        assert_eq!(opened["bridge_admission"], 1);
        assert_eq!(opened["bridge_reconnect"], 1);
        assert_eq!(opened["back"], 1);
        engine.execute(Command::Join { room: ROOM.into(), actor: 1, name: "Pip".into(), back: None, was: None }).unwrap();
        engine.dirty = false;
        let before = engine.rooms[ROOM].snapshot();
        assert!(before.get("bridge_admission").is_none());
        let estate = serde_json::to_vec(&engine.rooms[ROOM].estate()).unwrap();
        assert_eq!(request(&mut engine, ROOM, INVITATION, PROOF), json!({
            "v":PROTOCOL, "id":24, "ok":true, "data":{"profile":"e881fd519e984584"}
        }));
        assert!(!engine.dirty);
        assert_eq!(before, engine.rooms[ROOM].snapshot());
        assert_eq!(estate, serde_json::to_vec(&engine.rooms[ROOM].estate()).unwrap());
    }

    #[test]
    fn admission_rejects_other_rooms_invitations_bad_signatures_and_malformed_encodings() {
        let mut engine = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        for room in [ROOM, "Winter"] {
            engine.execute(Command::Create { room: room.into() }).unwrap();
        }
        engine.dirty = false;
        let mut changed = PROOF.to_owned();
        changed.replace_range(512..513, if &PROOF[512..513] == "0" { "1" } else { "0" });
        let uppercase = PROOF.to_ascii_uppercase();
        let unicode = format!("雪{}", &PROOF[3..]);
        for (room, invitation, proof) in [
            ("Winter", INVITATION, PROOF),
            (ROOM, "ZbCdEf0123456789AbCdEf0123456789", PROOF),
            (ROOM, &INVITATION[1..], PROOF),
            (ROOM, "_bCdEf0123456789AbCdEf0123456789", PROOF),
            (ROOM, INVITATION, changed.as_str()),
            (ROOM, INVITATION, uppercase.as_str()),
            (ROOM, INVITATION, unicode.as_str()),
            (ROOM, INVITATION, &PROOF[1..]),
        ] {
            assert_eq!(request(&mut engine, room, invitation, proof),
                json!({"v":PROTOCOL, "id":24, "ok":false, "error":"invalid_admission"}));
        }
        assert!(!engine.dirty);
        assert!(engine.rooms.values().all(|r| r.len() == 0));
    }
}
