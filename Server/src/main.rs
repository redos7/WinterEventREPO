use red_native_world::{
    TICK_HZ,
    engine::Engine,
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
    path::{Path, PathBuf},
    time::{Duration, Instant},
};
const MAX_FRAME: usize = 65536;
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
    state: &Path,
) -> Result<(), Box<dyn std::error::Error>> {
    if !peer_allowed(&stream) {
        return Err("wrong_ipc_user".into());
    }
    stream.set_nonblocking(true)?;
    // A full room's state is some fifty kilobytes, asked for twenty times a second. Through the 8 KB a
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
    let mut buffer = Vec::new();
    let mut outgoing = Vec::new();
    let mut offset = 0;
    let mut incoming = [0u8; 65536];
    let step = Duration::from_secs_f64(1. / TICK_HZ as f64);
    let mut next = Instant::now();
    let mut saved = Instant::now();
    let mut last_write = Instant::now();
    while !STOP.load(std::sync::atomic::Ordering::Relaxed) {
        let now = Instant::now();
        let mut catchup = 0;
        while now >= next && catchup < 3 {
            engine.step();
            next += step;
            catchup += 1;
        }
        if now.saturating_duration_since(next) > step * 3 {
            next = now + step;
        }
        if saved.elapsed() >= Duration::from_secs(2) {
            engine.save(state)?;
            saved = Instant::now();
        }
        let mut progress = false;
        match stream.read(&mut incoming) {
            Ok(0) => break,
            Ok(n) => {
                progress = true;
                buffer.extend_from_slice(&incoming[..n]);
                if buffer.len() > MAX_FRAME {
                    return Err("ipc_frame_too_large".into());
                }
            }
            Err(e)
                if matches!(
                    e.kind(),
                    std::io::ErrorKind::WouldBlock | std::io::ErrorKind::Interrupted
                ) => {}
            Err(e) => return Err(e.into()),
        }
        if offset > 65536 {
            outgoing.drain(..offset);
            offset = 0;
        }
        for _ in 0..256 {
            let Some(end) = buffer.iter().position(|b| *b == b'\n') else {
                break;
            };
            let line = buffer.drain(..=end).collect::<Vec<_>>();
            // Undecodable or oversized exchanges are answered under their own
            // id; they never end the shared session (see Engine::reply).
            let bytes = engine.reply(&line, MAX_REPLY);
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
        }
        if offset < outgoing.len() {
            match stream.write(&outgoing[offset..]) {
                Ok(0) => return Err("ipc_write_closed".into()),
                Ok(n) => {
                    offset += n;
                    progress = true;
                    last_write = Instant::now();
                }
                Err(e)
                    if matches!(
                        e.kind(),
                        std::io::ErrorKind::WouldBlock | std::io::ErrorKind::Interrupted
                    ) => {}
                Err(e) => return Err(e.into()),
            }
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

fn run() -> Result<(), Box<dyn std::error::Error>> {
    let args: Vec<_> = env::args().collect();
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
    let state = dir.join("worlds.json");
    engine.load(&state).map_err(|e| format!("state: {e}"))?;
    // The stage screen's video files are made by a fetcher of their own (tools/screen); the world only talks to it
    // through two small files here. Without it the queue says the fetcher is missing; the world runs on.
    if let Err(e) = engine.attach_screen(dir.join("screen")) {
        eprintln!("screen_link_unavailable: {e}");
    }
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
    println!(
        "native_ready protocol=1 colliders={} humans_only=true socket={}",
        engine.map.colliders.len(),
        path.display()
    );
    while !STOP.load(std::sync::atomic::Ordering::Relaxed) {
        match listener.accept() {
            Ok((stream, _)) => {
                if let Err(e) = session(stream, &mut engine, &state) {
                    eprintln!("ipc_session_closed: {e}");
                }
                engine.detach_all();
                engine.save(&state).map_err(|e| format!("save: {e}"))?;
            }
            Err(e) if e.kind() == std::io::ErrorKind::WouldBlock => {
                std::thread::sleep(Duration::from_millis(10))
            }
            Err(e) => return Err(e.into()),
        }
    }
    engine.save(&state)?;
    Ok(())
}
fn main() {
    if let Err(e) = run() {
        eprintln!("native_failed: {e}");
        std::process::exit(1);
    }
}
