use red_native_world::{
    TICK_HZ,
    engine::{CheckpointWriter, Engine},
    world::Map,
};
use std::{
    env, fs,
    io::{Read, Write},
    os::unix::{
        fs::{FileTypeExt, MetadataExt, OpenOptionsExt, PermissionsExt},
        io::AsRawFd,
        net::{UnixListener, UnixStream},
    },
    path::PathBuf,
    time::{Duration, Instant},
};
mod latency;
/// The longest single request line (its newline not counted). One longer line, or an unfinished one already longer,
/// is refused and ends the session: that is a broken or hostile peer, not a busy one.
const MAX_FRAME: usize = 65536;
/// Unread input the world takes into memory at most. More stays in the socket, and behind it in the adapter's queue,
/// which is the back-pressure; the world never holds an unbounded backlog. Sixty players' inputs are ~570 KB/s, so
/// this is about half a second of them.
const READ_AHEAD: usize = 262144;
/// Time a pass may spend answering requests before it goes back to the tick. A backlog after a pause is worked off
/// over a few passes without starving the simulation; at ~2 µs a request this is still thousands per pass.
const ANSWER_BUDGET: Duration = Duration::from_millis(8);
/// Splits the adapter's byte stream into request lines. The limit applies to one line, never to how many whole lines
/// wait behind each other: a burst of small requests (sixty players' inputs after the world was held up for a
/// moment) is a backlog to work off, not an oversized frame.
struct Inbox {
    buffer: Vec<u8>,
    /// Start of the first unanswered line.
    start: usize,
    /// Everything from `start` to here is known to hold no newline.
    scanned: usize,
}
#[derive(Debug, PartialEq)]
struct FrameTooLarge;
impl Inbox {
    fn new() -> Self {
        Inbox { buffer: Vec::new(), start: 0, scanned: 0 }
    }
    /// Bytes taken in and not yet answered.
    fn unread(&self) -> usize {
        self.buffer.len() - self.start
    }
    fn push(&mut self, bytes: &[u8]) {
        if self.start > 0 && self.start >= self.buffer.len() / 2 {
            self.buffer.drain(..self.start);
            self.scanned -= self.start;
            self.start = 0;
        }
        self.buffer.extend_from_slice(bytes);
    }
    /// The next whole line (newline included), None if only part of one has arrived.
    fn next_line(&mut self) -> Result<Option<&[u8]>, FrameTooLarge> {
        match self.buffer[self.scanned..].iter().position(|b| *b == b'\n') {
            Some(at) => {
                let end = self.scanned + at;
                if end - self.start > MAX_FRAME {
                    return Err(FrameTooLarge);
                }
                let line = &self.buffer[self.start..=end];
                self.start = end + 1;
                self.scanned = end + 1;
                Ok(Some(line))
            }
            None => {
                self.scanned = self.buffer.len();
                if self.buffer.len() - self.start > MAX_FRAME {
                    return Err(FrameTooLarge);
                }
                Ok(None)
            }
        }
    }
}
/// A full room of sixty is some fifty kilobytes of state, more with long names: replies get room to spare.
const MAX_REPLY: usize = 524288;
static STOP: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(false);
extern "C" fn stop(_: i32) {
    STOP.store(true, std::sync::atomic::Ordering::Relaxed);
}
struct SocketGuard(PathBuf);
impl Drop for SocketGuard {
    fn drop(&mut self) {
        let _ = fs::remove_file(&self.0);
    }
}
#[cfg(not(target_os = "linux"))]
fn peer_allowed(s: &UnixStream) -> bool {
    let mut uid = 0;
    let mut gid = 0;
    unsafe { libc::getpeereid(s.as_raw_fd(), &mut uid, &mut gid) == 0 && uid == libc::geteuid() }
}
// Linux has no getpeereid: the same check through SO_PEERCRED (the uid of the connecting process).
#[cfg(target_os = "linux")]
fn peer_allowed(s: &UnixStream) -> bool {
    let mut cred: libc::ucred = unsafe { std::mem::zeroed() };
    let mut len = std::mem::size_of::<libc::ucred>() as libc::socklen_t;
    unsafe {
        libc::getsockopt(
            s.as_raw_fd(),
            libc::SOL_SOCKET,
            libc::SO_PEERCRED,
            &mut cred as *mut libc::ucred as *mut libc::c_void,
            &mut len,
        ) == 0
            && cred.uid == libc::geteuid()
    }
}
fn session(
    mut stream: UnixStream,
    engine: &mut Engine,
    writer: &mut CheckpointWriter,
) -> Result<(), Box<dyn std::error::Error>> {
    if !peer_allowed(&stream) {
        return Err("wrong_ipc_user".into());
    }
    stream.set_nonblocking(true)?;
    // A full room's state can exceed 80 KB and is requested at least fifty times a second. Through the 8 KB a
    // local socket has by default it would pass in slices of one adapter tick each, and everything
    // queued behind it (every player's input) would arrive seconds late.
    for option in [libc::SO_SNDBUF, libc::SO_RCVBUF] {
        let size: libc::c_int = 2 * 1024 * 1024;
        unsafe {
            libc::setsockopt(
                stream.as_raw_fd(),
                libc::SOL_SOCKET,
                option,
                &size as *const libc::c_int as *const libc::c_void,
                std::mem::size_of::<libc::c_int>() as libc::socklen_t,
            );
        }
    }
    let mut inbox = Inbox::new();
    let mut outgoing = Vec::new();
    let mut offset = 0;
    let mut incoming = [0u8; 65536];
    let step = Duration::from_secs_f64(1. / TICK_HZ as f64);
    let mut next = Instant::now();
    let mut saved = Instant::now();
    let mut last_write = Instant::now();
    // A pass held up this long is told on stderr, at most every ten seconds:
    // what the world was doing when sixty players' inputs piled up.
    let mut last_pass = Instant::now();
    let mut last_told = Instant::now() - Duration::from_secs(10);
    let mut metrics = latency::Metrics::default();
    let mut report = Instant::now();
    let mut held_up = 0u32;
    while !STOP.load(std::sync::atomic::Ordering::Relaxed) {
        let now = Instant::now();
        let gap = now - last_pass;
        last_pass = now;
        if gap > Duration::from_millis(100) {
            held_up += 1;
            if last_told.elapsed() >= Duration::from_secs(10) {
                eprintln!(
                    "ipc_pass_held_up ms={} save_io={} unread={} unsent={} times={held_up}",
                    gap.as_millis(),
                    writer.metrics(),
                    inbox.unread(),
                    outgoing.len() - offset
                );
                last_told = Instant::now();
                held_up = 0;
            }
        }
        let mut catchup = 0;
        while now >= next && catchup < 3 {
            metrics.tick_late.record(next.elapsed());
            let started = Instant::now();
            engine.step();
            metrics.step.record(started.elapsed());
            next += step;
            catchup += 1;
        }
        if now.saturating_duration_since(next) > step * 3 {
            metrics.skipped += (now.duration_since(next).as_nanos() / step.as_nanos()) as u64 + 1;
            next = now + step;
        }
        if saved.elapsed() >= Duration::from_secs(2) {
            let saving = Instant::now();
            writer.submit(engine);
            metrics.capture.record(saving.elapsed());
            saved = Instant::now();
        }
        if report.elapsed() >= Duration::from_secs(10) {
            metrics.report(engine, writer);
            report = Instant::now();
        }
        let mut progress = false;
        // Take in what has arrived, up to READ_AHEAD unanswered bytes; the rest waits in the socket.
        while inbox.unread() < READ_AHEAD {
            match stream.read(&mut incoming) {
                Ok(0) => return Ok(()),
                Ok(n) => {
                    progress = true;
                    inbox.push(&incoming[..n]);
                }
                Err(e) if e.kind() == std::io::ErrorKind::Interrupted => {}
                Err(e) if e.kind() == std::io::ErrorKind::WouldBlock => break,
                Err(e) => return Err(e.into()),
            }
        }
        if offset > 65536 {
            outgoing.drain(..offset);
            offset = 0;
        }
        // Answer every whole request that is here, in order (each one is waited for by the adapter), for at most
        // ANSWER_BUDGET; what is left is answered on the next pass, right after the tick.
        let answering = Instant::now();
        loop {
            let line = match inbox.next_line() {
                Ok(Some(line)) => line,
                Ok(None) => break,
                Err(FrameTooLarge) => return Err("ipc_frame_too_large".into()),
            };
            // Undecodable or oversized exchanges are answered under their own
            // id; they never end the shared session (see Engine::reply).
            let started = Instant::now();
            let bytes = engine.reply(line, MAX_REPLY);
            metrics.request(started.elapsed(), bytes.len());
            if outgoing.len() == offset {
                outgoing.clear();
                offset = 0;
                last_write = Instant::now();
            }
            if outgoing.len() + bytes.len() > 4 * 1048576 {
                return Err("ipc_backpressure_limit".into());
            }
            outgoing.extend_from_slice(&bytes);
            outgoing.push(b'\n');
            progress = true;
            if answering.elapsed() >= ANSWER_BUDGET {
                break;
            }
        }
        while offset < outgoing.len() {
            match stream.write(&outgoing[offset..]) {
                Ok(0) => return Err("ipc_write_closed".into()),
                Ok(n) => {
                    offset += n;
                    progress = true;
                    last_write = Instant::now();
                }
                Err(e) if e.kind() == std::io::ErrorKind::Interrupted => {}
                Err(e) if e.kind() == std::io::ErrorKind::WouldBlock => break,
                Err(e) => return Err(e.into()),
            }
        }
        if offset < outgoing.len() {
            if last_write.elapsed() > Duration::from_secs(5) {
                return Err("ipc_reader_stalled".into());
            }
        }
        if !progress {
            std::thread::sleep(Duration::from_millis(1));
        }
    }
    Ok(())
}

/// The one thing there is one of: whether somebody has it, and letting it go again. For the server's own user, on its own
/// machine; the running world answers, a stopped one's save is only read.
fn finery(dir: &std::path::Path, what: &str) -> Result<(), Box<dyn std::error::Error>> {
    const RELEASE: [&str; 7] = ["release", "release1", "release2", "release3", "release4", "release5", "release6"];
    if what != "status" && !RELEASE.contains(&what) {
        return Err(format!("Usage: red-native-world finery <private-state-dir> status|{}", RELEASE.join("|")).into());
    }
    if fs::metadata(dir)?.uid() != unsafe { libc::geteuid() } {
        return Err("wrong_state_owner".into());
    }
    let (ask, said) = (dir.join("finery.ask"), dir.join("finery.said"));
    let _ = fs::remove_file(&said);
    fs::write(&ask, what)?;
    for _ in 0..50 {
        std::thread::sleep(Duration::from_millis(100));
        if let Ok(answer) = fs::read_to_string(&said) {
            let _ = fs::remove_file(&said);
            println!("{answer}");
            return Ok(());
        }
    }
    let _ = fs::remove_file(&ask);
    if what != "status" {
        return Err("the world is not running: start it, then ask again (nothing was changed)".into());
    }
    // The estate's own file has it; a world stopped before there was one has nothing to tell.
    let save: serde_json::Value = match fs::read(dir.join("worlds.estate.json")) {
        Ok(bytes) => serde_json::from_slice(&bytes)?,
        Err(e) if e.kind() == std::io::ErrorKind::NotFound => serde_json::Value::Null,
        Err(e) => return Err(e.into()),
    };
    fn find<'a>(v: &'a serde_json::Value, key: &str) -> Option<&'a serde_json::Value> {
        match v {
            serde_json::Value::Object(o) => o.get(key).or_else(|| o.values().find_map(|v| find(v, key))),
            serde_json::Value::Array(a) => a.iter().find_map(|v| find(v, key)),
            _ => None,
        }
    }
    let one = |f: Option<&serde_json::Value>| serde_json::json!({"claimed": f.is_some(), "at": f.map(|f| f["at"].clone()), "taken": f.map(|f| f["taken"].clone())});
    let mut said = one(find(&save, "finery").filter(|f| !f.is_null()));
    let later = find(&save, "fineries").and_then(|f| f.as_array()).cloned().unwrap_or_default();
    said["others"] = (0..RELEASE.len() - 1).map(|k| one(later.get(k).filter(|f| !f.is_null()))).collect();
    said["world"] = "stopped".into();
    println!("{said}");
    Ok(())
}

fn run() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<_> = env::args().collect();
    if args.len() == 4 && args[1] == "finery" {
        return finery(&PathBuf::from(&args[2]), &args[3]);
    }
    if args.len() != 3 {
        return Err("Usage: red-native-world <private-state-dir> <cabaret-map.json>".into());
    }
    let dir = PathBuf::from(&args[1]);
    if dir.exists() && fs::symlink_metadata(&dir)?.file_type().is_symlink() {
        return Err("state_dir_symlink".into());
    }
    fs::create_dir_all(&dir)?;
    fs::set_permissions(&dir, fs::Permissions::from_mode(0o700))?;
    if fs::metadata(&dir)?.uid() != unsafe { libc::geteuid() } {
        return Err("wrong_state_owner".into());
    }
    // Hold an OS lock for the process lifetime; SIGKILL releases it too.
    let lock = fs::OpenOptions::new()
        .read(true)
        .write(true)
        .create(true)
        .mode(0o600)
        .custom_flags(libc::O_NOFOLLOW)
        .open(dir.join("owner.lock"))?;
    if lock.metadata()?.uid() != unsafe { libc::geteuid() }
        || unsafe { libc::flock(lock.as_raw_fd(), libc::LOCK_EX | libc::LOCK_NB) } != 0
    {
        return Err("native_world_already_running".into());
    }
    lock.set_permissions(fs::Permissions::from_mode(0o600))?;

    let map = Map::read(&fs::read(&args[2])?).map_err(|e| format!("map: {e}"))?;
    let mut engine = Engine::new(map);
    red_native_world::world::old_mod_read(&dir);
    if dir.join("TEST_STAND").is_file() {
        eprintln!("test_stand: checks of the mine are allowed here");
        red_native_world::world::allow_mine_checks();
    }
    let state = dir.join("worlds.json");
    engine.load(&state).map_err(|e| format!("state: {e}"))?;
    // The stage screen's video files are made by a fetcher of their own (tools/screen); the world only talks to it
    // through two small files here. Without it the queue says the fetcher is missing; the world runs on.
    if let Err(e) = engine.attach_screen(dir.join("screen")) {
        eprintln!("screen_link_unavailable: {e}");
    }
    if let Err(e) = engine.attach_photos(dir.join("photos")) {
        eprintln!("photo_archive_unavailable: {e}");
    }
    engine.attach_desk(dir.clone());
    let path = dir.join("bridge.sock");
    if let Ok(meta) = fs::symlink_metadata(&path) {
        if !meta.file_type().is_socket() || meta.uid() != unsafe { libc::geteuid() } {
            return Err("unsafe_existing_ipc_path".into());
        }
        match UnixStream::connect(&path) {
            Ok(_) => return Err("IPC listener is already active".into()),
            Err(e) if e.kind() == std::io::ErrorKind::ConnectionRefused => fs::remove_file(&path)?,
            Err(e) => return Err(e.into()),
        }
    }
    unsafe {
        libc::signal(libc::SIGTERM, stop as *const () as libc::sighandler_t);
        libc::signal(libc::SIGINT, stop as *const () as libc::sighandler_t);
    }
    let listener = UnixListener::bind(&path)?;
    listener.set_nonblocking(true)?;
    let _guard = SocketGuard(path.clone());
    fs::set_permissions(&path, fs::Permissions::from_mode(0o600))?;
    let mut writer = CheckpointWriter::start(state)?;
    println!(
        "native_ready protocol=1 colliders={} humans_only=true socket={}",
        engine.map.colliders.len(),
        path.display()
    );
    while !STOP.load(std::sync::atomic::Ordering::Relaxed) {
        match listener.accept() {
            Ok((stream, _)) => {
                if let Err(e) = session(stream, &mut engine, &mut writer) {
                    eprintln!("ipc_session_closed: {e}");
                }
                engine.detach_all();
                writer.submit(&mut engine);
            }
            Err(e) if e.kind() == std::io::ErrorKind::WouldBlock => {
                std::thread::sleep(Duration::from_millis(10))
            }
            Err(e) => return Err(e.into()),
        }
    }
    writer.submit(&mut engine);
    writer.finish().map_err(|e| format!("save: {e}"))?;
    Ok(())
}
fn main() {
    if let Err(e) = run() {
        eprintln!("native_failed: {e}");
        std::process::exit(1);
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn lines(inbox: &mut Inbox) -> Result<Vec<Vec<u8>>, FrameTooLarge> {
        let mut out = Vec::new();
        while let Some(line) = inbox.next_line()? {
            out.push(line.to_vec());
        }
        Ok(out)
    }
    #[test]
    fn a_backlog_of_small_lines_far_past_one_frame_is_all_read() {
        let mut inbox = Inbox::new();
        let one = format!("{{\"v\":1,\"id\":1,\"command\":{{\"op\":\"input\",\"pad\":\"{}\"}}}}\n", "x".repeat(150));
        let burst = one.repeat(4000); // ~770 KB: twelve times the frame limit
        // Arrives in arbitrary slices, cut mid-line, as a socket hands it over.
        let mut got = 0;
        for chunk in burst.as_bytes().chunks(65536) {
            inbox.push(chunk);
            got += lines(&mut inbox).unwrap().len();
        }
        assert_eq!(got, 4000);
        assert_eq!(inbox.unread(), 0);
        assert!(inbox.buffer.len() < 2 * 65536, "consumed input is released");
    }
    #[test]
    fn one_line_longer_than_a_frame_is_refused() {
        let mut inbox = Inbox::new();
        inbox.push(b"{\"ok\":1}\n");
        inbox.push(&vec![b'a'; MAX_FRAME + 1]);
        assert_eq!(inbox.next_line().unwrap().unwrap(), b"{\"ok\":1}\n");
        // Unfinished and already too long: refused before its end arrives.
        assert_eq!(inbox.next_line(), Err(FrameTooLarge));
        let mut inbox = Inbox::new();
        let mut big = vec![b'a'; MAX_FRAME + 1];
        big.push(b'\n');
        inbox.push(&big);
        assert_eq!(inbox.next_line(), Err(FrameTooLarge));
        // Exactly the limit is still one frame.
        let mut inbox = Inbox::new();
        let mut edge = vec![b'a'; MAX_FRAME];
        edge.push(b'\n');
        inbox.push(&edge);
        assert_eq!(inbox.next_line().unwrap().unwrap().len(), MAX_FRAME + 1);
    }
}
