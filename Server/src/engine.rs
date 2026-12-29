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
    Leave {
        room: String,
        actor: i32,
        /// The connection was lost; nobody said goodbye.
        #[serde(default)]
        lost: bool,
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
    },
    Role { room: String, actor: i32, role: crate::world::StageRole },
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
        let EstateFile { rooms: mut estates, back: mut lost, mut jail, .. } = read_estate(&estate_path(path));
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
    /// (2.35) A word from this machine only: `red-native-world finery <state-dir> status|release[1-3]` leaves it in the private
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
        link.want(rooms.values().flat_map(|r| r.screen_wanted()).collect());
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
                r.action(actor, action)?;
                let mut ack = json!({"accepted":true,"tick":r.tick,"revision":r.revision,"epoch":r.epoch});
                if ledger {
                    ack["ledger"] = r.take_private_ledger();
                }
                if let Some(player) = personal {
                    ack["player"] = player;
                }
                self.dirty = true;
                Ok(ack)
            }
            Command::Role { room, actor, role } => { let r = self.room(&room)?; r.set_role(actor, role)?; Ok(r.snapshot()) },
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
