// One writer serves all adapter sessions for the lifetime of the world. Only immutable
// game data crosses the thread boundary. No file or serialization work holds the mutex.
use super::{Engine, EstateFile, LedgerFile, Result, Room, Store, estate_path, ledger_path};
use crate::world::Ledger;
use serde::Serialize;
use std::{
    collections::BTreeMap,
    fs::{self, OpenOptions},
    io::Write,
    os::unix::fs::OpenOptionsExt,
    path::{Path, PathBuf},
    sync::{
        Arc, Condvar, Mutex,
        atomic::{AtomicU64, Ordering},
    },
    thread::{self, JoinHandle},
    time::{Duration, Instant},
};

#[derive(Default, PartialEq)]
pub(super) struct Marks {
    evening: Vec<u64>,
    // Names distinguish a room removed and another added in the same two-second interval.
    ledger: Vec<(String, u64, u64)>,
}

struct Checkpoint {
    state: Store,
    // (2.32) Written right after the main save, so a crash between the renames leaves it older, never newer.
    estate: EstateFile,
    history: Option<BTreeMap<String, Ledger>>,
}

impl Engine {
    fn capture(&self, previous: &Marks, sync: bool) -> Option<(Checkpoint, Marks)> {
        let marks = Marks {
            // Synchronous callers can manipulate rooms directly. The server sets dirty
            // on commands and every 100 occupied ticks, so skip the JSON hash there.
            evening: if sync {
                self.rooms.values().map(Room::evening_mark).collect()
            } else {
                Vec::new()
            },
            ledger: self
                .rooms
                .iter()
                .map(|(name, r)| (name.clone(), r.ledger.seq(), r.evening_edits() + r.mine_edits() + r.king_edits()))
                .collect(),
        };
        if !self.dirty && marks == *previous {
            return None;
        }
        let state = Store {
            schema: 1,
            map_sha256: self.map.glb_sha256.clone(),
            rooms: self.rooms.values().map(Room::saved).collect(),
        };
        let history = (marks.ledger != previous.ledger).then(|| {
            self.rooms
                .iter()
                .map(|(name, r)| {
                    let mut ledger = r.ledger.checkpoint();
                    ledger.titles = Some(r.titles_saved());
                    ledger.evening = Some(r.tab_saved());
                    ledger.mine = Some(r.mine_saved());
                    ledger.king = Some(r.king_saved());
                    (name.clone(), ledger)
                })
                .collect()
        });
        let estate = EstateFile {
            schema: 1,
            rooms: self.rooms.iter().map(|(name, r)| (name.clone(), r.estate())).collect(),
            back: self.rooms.iter().map(|(name, r)| (name.clone(), r.lost_saved())).filter(|(_, l)| !l.is_empty()).collect(),
            jail: self.rooms.iter().map(|(name, r)| (name.clone(), r.jail_saved())).filter(|(_, j)| !j.is_empty()).collect(),
            sparklers: self.rooms.iter().map(|(name, r)| (name.clone(), r.gift_sparklers_saved())).filter(|(_, s)| !s.is_empty()).collect(),
            goods: self.rooms.iter().map(|(name, r)| (name.clone(), r.goods_saved())).filter(|(_, g)| !g.is_empty()).collect(),
            bar: self.rooms.iter().map(|(name, r)| (name.clone(), r.bar_saved())).filter(|(_, b)| !b.is_empty()).collect(),
            trees: self.rooms.iter().map(|(name, r)| (name.clone(), r.tree_saved())).collect(),
            presents: self.rooms.iter().map(|(name, r)| (name.clone(), r.presents_saved())).filter(|(_, p)| !p.is_empty()).collect(),
            fox: self.rooms.iter().map(|(name, r)| (name.clone(), r.fox_saved())).filter(|(_, f)| !f.is_empty()).collect(),
        };
        Some((Checkpoint { state, estate, history }, marks))
    }

    /// Synchronous API for one-shot callers. The running server uses CheckpointWriter.
    pub fn save(&mut self, path: &Path) -> Result<()> {
        let Some((job, marks)) = self.capture(&self.saved, true) else {
            return Ok(());
        };
        atomic_write(path, &job.state)?;
        atomic_write(&estate_path(path), &job.estate)?;
        self.dirty = false;
        self.saved.evening = marks.evening;
        // The checkpoint remains usable even when its optional history cannot be saved.
        match job.write_history(path) {
            Ok(()) => self.saved.ledger = marks.ledger,
            Err(e) => eprintln!("ledger_save_failed: {e}"),
        }
        Ok(())
    }
}

impl Checkpoint {
    fn write_history(&self, path: &Path) -> Result<()> {
        let Some(history) = &self.history else {
            return Ok(());
        };
        let file = LedgerFile {
            schema: 1,
            rooms: history
                .iter()
                .map(|(n, l)| (n.clone(), l.saved()))
                .collect(),
        };
        atomic_write(&ledger_path(path), &file)
    }

    // Never publish history ahead of its checkpoint. After a crash between renames,
    // ledger_restore reconciles an older side file to the canonical score totals.
    fn write(&self, path: &Path) -> Result<()> {
        atomic_write(path, &self.state).map_err(|e| format!("checkpoint: {e}"))?;
        atomic_write(&estate_path(path), &self.estate).map_err(|e| format!("estate: {e}"))?;
        self.write_history(path).map_err(|e| format!("ledger: {e}"))
    }

    // An uncommitted ledger still needs to reach disk even if only the clock
    // changed between this generation and the previous one.
    fn inherit_history(&mut self, older: &mut Self) {
        if self.history.is_none() {
            self.history = older.history.take();
        }
    }
}

fn atomic_write(path: &Path, value: &impl Serialize) -> Result<()> {
    static NEXT: AtomicU64 = AtomicU64::new(0);
    let data = serde_json::to_vec(value).map_err(|e| e.to_string())?;
    let id = NEXT.fetch_add(1, Ordering::Relaxed);
    let temp = path.with_extension(format!("{}-{id}.tmp", std::process::id()));
    let mut file = OpenOptions::new()
        .write(true)
        .create_new(true)
        .mode(0o600)
        .open(&temp)
        .map_err(|e| e.to_string())?;
    if let Err(e) = file
        .write_all(&data)
        .and_then(|_| file.sync_all())
        .and_then(|_| fs::rename(&temp, path))
    {
        let _ = fs::remove_file(temp);
        return Err(e.to_string());
    }
    let parent = path
        .parent()
        .filter(|p| !p.as_os_str().is_empty())
        .unwrap_or(Path::new("."));
    fs::File::open(parent)
        .and_then(|f| f.sync_all())
        .map_err(|e| e.to_string())
}

#[derive(Default, Clone, Copy, Serialize)]
struct Stats {
    last_us: u64,
    max_us: u64,
    writes: u64,
    errors: u64,
    coalesced: u64,
    busy: bool,
}

#[derive(Default)]
struct Mailbox {
    pending: Option<Checkpoint>,
    closing: bool,
    stats: Stats,
}

type Shared = Arc<(Mutex<Mailbox>, Condvar)>;

pub struct CheckpointWriter {
    shared: Shared,
    thread: Option<JoinHandle<Result<()>>>,
    // Captured, not necessarily durable. Until both renames and directory syncs
    // succeed, either the writer or its one pending slot owns all dirty data.
    submitted: Marks,
}

impl CheckpointWriter {
    pub fn start(path: PathBuf) -> std::io::Result<Self> {
        Self::spawn(move |job| job.write(&path))
    }

    fn spawn(
        write: impl FnMut(&Checkpoint) -> Result<()> + Send + 'static,
    ) -> std::io::Result<Self> {
        let shared = Shared::default();
        let worker = shared.clone();
        let thread = thread::Builder::new()
            .name("world-save".into())
            .spawn(move || drain(worker, write))?;
        Ok(Self {
            shared,
            thread: Some(thread),
            submitted: Marks::default(),
        })
    }

    pub fn submit(&mut self, engine: &mut Engine) {
        let Some((mut job, marks)) = engine.capture(&self.submitted, false) else {
            return;
        };
        let (lock, wake) = &*self.shared;
        let mut mailbox = lock.lock().unwrap();
        let mut obsolete = mailbox.pending.take();
        if let Some(older) = &mut obsolete {
            job.inherit_history(older);
            mailbox.stats.coalesced += 1;
        }
        mailbox.pending = Some(job);
        drop(mailbox);
        self.submitted = marks;
        engine.dirty = false; // Ownership transferred. Further changes start a new generation.
        wake.notify_one();
    }

    pub fn metrics(&self) -> serde_json::Value {
        let mailbox = self.shared.0.lock().unwrap();
        let stats = mailbox.stats;
        let pending = mailbox.pending.is_some();
        drop(mailbox);
        let mut value = serde_json::to_value(stats).unwrap();
        value["pending"] = pending.into();
        value
    }

    fn stop(&mut self) -> Result<()> {
        let Some(thread) = self.thread.take() else {
            return Ok(());
        };
        self.shared.0.lock().unwrap().closing = true;
        self.shared.1.notify_one();
        thread
            .join()
            .map_err(|_| "checkpoint writer panicked".to_string())?
    }

    pub fn finish(mut self) -> Result<()> {
        self.stop()
    }
}

impl Drop for CheckpointWriter {
    fn drop(&mut self) {
        if let Err(e) = self.stop() {
            eprintln!("save_shutdown_failed: {e}");
        }
    }
}

fn drain(shared: Shared, mut write: impl FnMut(&Checkpoint) -> Result<()>) -> Result<()> {
    let (lock, wake) = &*shared;
    let mut retry = None;
    loop {
        let mut mailbox = lock.lock().unwrap();
        if retry.is_some() {
            // Retry even if the adapter disconnected and no more ticks are being taken.
            mailbox = wake
                .wait_timeout_while(mailbox, Duration::from_secs(2), |m| {
                    m.pending.is_none() && !m.closing
                })
                .unwrap()
                .0;
        } else {
            mailbox = wake
                .wait_while(mailbox, |m| m.pending.is_none() && !m.closing)
                .unwrap();
        }
        let pending = mailbox.pending.take();
        let closing = mailbox.closing;
        mailbox.stats.busy = true;
        drop(mailbox);
        let job = match (pending, retry.take()) {
            (Some(mut newer), Some(mut failed)) => {
                newer.inherit_history(&mut failed);
                newer
            }
            (Some(job), None) | (None, Some(job)) => job,
            (None, None) => return Ok(()),
        };
        let start = Instant::now();
        let result = write(&job);
        let us = start.elapsed().as_micros() as u64;
        let mut mailbox = lock.lock().unwrap();
        let stats = &mut mailbox.stats;
        stats.busy = false;
        stats.last_us = us;
        stats.max_us = stats.max_us.max(us);
        if let Err(e) = result {
            stats.errors += 1;
            drop(mailbox);
            if closing {
                return Err(e);
            }
            eprintln!("save_failed: {e} (retrying)");
            retry = Some(job);
        } else {
            stats.writes += 1;
            drop(mailbox);
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::{
        engine::read_ledger,
        world::{Action, Map, QuestCommand, StageRole},
    };
    use std::sync::mpsc;

    fn room() -> Engine {
        let mut engine = Engine::new(Map::read(include_bytes!("../../data/cabaret.json")).unwrap());
        let mut room = Room::new("hall".into(), engine.map.clone(), 1).unwrap();
        room.open = true;
        room.join(1, "host".into()).unwrap();
        room.join(2, "guest".into()).unwrap();
        room.set_role(1, StageRole::Host).unwrap();
        engine.rooms.insert("hall".into(), room);
        engine
    }

    fn score(engine: &mut Engine) {
        engine
            .rooms
            .get_mut("hall")
            .unwrap()
            .action(
                1,
                Action::Quest {
                    command: QuestCommand::Score { actor: 2, delta: 1 },
                },
            )
            .unwrap();
    }

    #[test]
    fn slow_writer_coalesces_without_blocking_or_losing_ledger() {
        let mut engine = room();
        let (sent, received) = mpsc::channel();
        let (release, blocked) = mpsc::channel();
        let mut writer = CheckpointWriter::spawn(move |job| {
            let tick = job.state.rooms[0].tick;
            sent.send((tick, job.history.as_ref().map(|h| h["hall"].seq())))
                .unwrap();
            if tick == 0 {
                blocked.recv_timeout(Duration::from_secs(5)).unwrap();
            }
            Ok(())
        })
        .unwrap();

        writer.submit(&mut engine);
        assert_eq!(
            received.recv_timeout(Duration::from_secs(5)).unwrap(),
            (0, Some(0))
        );
        score(&mut engine);
        for _ in 0..3 {
            for _ in 0..100 {
                engine.step();
            }
            writer.submit(&mut engine);
        }
        assert_eq!(writer.metrics()["coalesced"], 2);
        release.send(()).unwrap();
        writer.finish().unwrap();
        assert_eq!(received.into_iter().collect::<Vec<_>>(), [(300, Some(1))]);
    }

    #[test]
    fn failed_ledger_rename_is_retried_on_a_clock_only_save() {
        let mut engine = room();
        score(&mut engine);
        let dir = std::env::temp_dir().join(format!("red-checkpoint-{}", std::process::id()));
        fs::create_dir(&dir).unwrap();
        let path = dir.join("worlds.json");
        let history = ledger_path(&path);
        fs::create_dir(&history).unwrap(); // Side-file rename will fail.
        let mut writer = CheckpointWriter::start(path.clone()).unwrap();
        writer.submit(&mut engine);
        let start = Instant::now();
        while writer.metrics()["errors"] == 0 {
            assert!(start.elapsed() < Duration::from_secs(5));
            thread::sleep(Duration::from_millis(2));
        }
        assert!(path.is_file());
        fs::remove_dir(&history).unwrap();
        for _ in 0..100 {
            engine.step();
        }
        writer.submit(&mut engine);
        writer.finish().unwrap();
        let state: Store = serde_json::from_slice(&fs::read(&path).unwrap()).unwrap();
        assert_eq!(state.rooms[0].tick, 100);
        assert_eq!(read_ledger(&history).rooms["hall"].entries.len(), 1);
        // The checkpoint, its ledger and (2.32) its estate side file; no temporary file.
        assert!(estate_path(&path).is_file());
        assert_eq!(
            fs::read_dir(&dir).unwrap().count(),
            3,
            "temporary file left behind"
        );
        fs::remove_dir_all(dir).unwrap();
    }

    #[test]
    fn shutdown_reports_permanent_checkpoint_failure() {
        let mut engine = room();
        let mut writer = CheckpointWriter::spawn(|_| Err("disk unavailable".into())).unwrap();
        writer.submit(&mut engine);
        assert_eq!(writer.finish(), Err("disk unavailable".into()));
    }
}
