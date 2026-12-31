//! Regressions found by reading the server rather than by its earlier tests:
//! request decoding, the jump edge, and world revision during a broadcast.
use red_native_world::{
    engine::Engine,
    world::{Action, Input, Map, Room, StageRole},
};
use serde_json::{Value, json};
use std::{
    io::{BufRead, BufReader, Write},
    os::unix::net::UnixStream,
    process::{Child, Command, Stdio},
    sync::Arc,
    time::{Duration, Instant},
};

fn map() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
/// One player standing on the floor after the spawn drop has settled.
fn grounded() -> Room {
    let mut r = Room::new("audit".into(), Arc::new(map()), 1).unwrap();
    r.open = true;
    r.join(1, "human".into()).unwrap();
    for _ in 0..red_native_world::ticks(3.) {
        r.step();
    }
    assert!(vy(&r).abs() < 0.05, "fixture must rest on the floor");
    r
}
fn vy(r: &Room) -> f64 {
    r.snapshot()["players"][0]["velocity"][1].as_f64().unwrap()
}
fn y(r: &Room) -> f64 {
    r.snapshot()["players"][0]["position"][1].as_f64().unwrap()
}
fn input(seq: u32, jump: bool) -> Input {
    Input { seq, jump, ..Default::default() }
}

#[test]
fn jump_survives_a_later_input_in_the_same_tick() {
    let mut r = grounded();
    r.input(1, input(1, true)).unwrap();
    r.input(1, input(2, false)).unwrap();
    r.step();
    assert!(vy(&r) > 4., "press was overwritten before the step: vy={}", vy(&r));
}

#[test]
fn repeated_jump_flag_is_one_press() {
    // Reference: the flag in exactly one packet.
    let mut single = grounded();
    single.input(1, input(1, true)).unwrap();
    single.step();
    for seq in 2..=40 {
        single.input(1, input(seq, false)).unwrap();
        single.step();
    }
    // A client repeating it in three consecutive packets must fly the same arc.
    let mut repeated = grounded();
    for seq in 1..=40 {
        repeated.input(1, input(seq, seq <= 3)).unwrap();
        repeated.step();
        if seq == 1 {
            assert!(vy(&repeated) > 4.);
        }
    }
    assert!((y(&single) - y(&repeated)).abs() < 1e-6);
    assert!((vy(&single) - vy(&repeated)).abs() < 1e-6);
}

#[test]
fn held_jump_flag_does_not_bounce_forever() {
    let mut r = grounded();
    let floor = y(&r);
    let mut launches = 0;
    let mut previous = 0.;
    for seq in 1..=300 {
        r.input(1, input(seq, true)).unwrap();
        r.step();
        if vy(&r) > 4. && previous <= 4. {
            launches += 1;
        }
        previous = vy(&r);
    }
    assert_eq!(launches, 1);
    assert!((y(&r) - floor).abs() < 0.05, "landed again");
}

#[test]
fn a_new_press_after_release_jumps_again() {
    let mut r = grounded();
    r.input(1, input(1, true)).unwrap();
    r.step();
    for seq in 2..=60 {
        r.input(1, input(seq, false)).unwrap();
        r.step();
    }
    assert!(vy(&r).abs() < 0.05, "landed");
    r.input(1, input(61, true)).unwrap();
    r.step();
    assert!(vy(&r) > 4.);
}

#[test]
fn jump_pressed_while_seated_does_not_fire_on_standing() {
    let mut r = grounded();
    // Arrival 0 of the shipped map is 2.39 m from seat 24 (reach is 2.8 m).
    (0..30)
        .find(|s| r.action(1, Action::Sit { seat: *s }).is_ok())
        .expect("a chair within reach of the first arrival");
    r.input(1, input(1, true)).unwrap();
    r.step();
    r.input(1, input(2, false)).unwrap();
    r.step();
    r.action(1, Action::Stand).unwrap();
    for seq in 3..=40 {
        r.input(1, input(seq, false)).unwrap();
        r.step();
        assert!(vy(&r) < 1., "stored press fired after standing: vy={}", vy(&r));
    }
}

#[test]
fn airborne_press_is_not_stored_until_landing() {
    let mut r = grounded();
    r.input(1, input(1, true)).unwrap();
    r.step();
    r.input(1, input(2, false)).unwrap();
    r.step();
    // A second press early in the arc is forgotten long before the feet come down (the stock
    // controller remembers a press for a quarter of a second, and the jump lasts 0.69 s).
    r.input(1, input(3, true)).unwrap();
    r.step();
    let mut before = vy(&r);
    for seq in 4..=90 {
        r.input(1, input(seq, false)).unwrap();
        r.step();
        assert!(!(vy(&r) > 3. && before < 1.), "queued press fired later at seq {seq}");
        before = vy(&r);
    }
}

#[test]
fn a_press_just_before_landing_jumps_on_landing() {
    // The other half of the stock rule: pressed within a quarter of a second of the ground, the jump
    // is taken as the feet touch, without a second press.
    let mut r = grounded();
    r.input(1, input(1, true)).unwrap();
    r.step();
    let (mut seq, mut pressed, mut again) = (1, false, false);
    let mut before = vy(&r);
    for _ in 0..red_native_world::ticks(2.) {
        seq += 1;
        // Coming down fast, an eighth of a second or so from the floor.
        let press = !pressed && before < -6.5;
        pressed |= press;
        r.input(1, input(seq, press)).unwrap();
        r.step();
        again |= pressed && vy(&r) > 3. && before < 1.;
        before = vy(&r);
    }
    assert!(pressed && again, "pressed in the air: {pressed}; jumped again on landing: {again}");
}

#[test]
fn broadcaster_camera_input_is_not_a_world_revision() {
    // The same room twice, one seed: in one the operator's camera moves, in the other it stands. (Since the fox lives, the world has news of its own while nobody does anything:
    // what the camera adds to them is told here, and that is nothing.)
    let play = |moving: bool| {
        let mut r = Room::new("screen".into(), Arc::new(map()), 1).unwrap();
        r.open = true;
        r.join(1, "operator".into()).unwrap();
        r.join(2, "guest".into()).unwrap();
        for _ in 0..red_native_world::ticks(2.) {
            r.step();
        }
        r.set_role(1, StageRole::Operator).unwrap();
        r.action(1, Action::RoleBroadcast).unwrap();
        let before = r.revision;
        for seq in 1..=90u32 {
            let (pitch, yaw) = if moving { (seq as f32 / 3., seq as f32) } else { (0., 0.) };
            r.input(1, Input { seq, pitch, fov: 60., yaw, ..Default::default() }).unwrap();
            r.input(2, Input { seq, ..Default::default() }).unwrap();
            r.step();
        }
        let rise = r.revision - before;
        (r, rise)
    };
    let ((mut r, with), (_, without)) = (play(true), play(false));
    // Not a single revision: the adapter answers each with the whole room to clients of the first protocol. The
    // published "look" (2.34.19, others' heads) changes on the row and rides the adapter's once-a-second state.
    assert_eq!(with, without, "camera motion must not force state resends");
    assert!(without < 10, "a quiet room has little to tell in a second and a half: {without}");
    assert_eq!(r.snapshot()["players"][0]["look"], 30, "the operator's look is on the row all the same");
    // The pose itself is still canonical for the periodic snapshot and the
    // transport's small pose event.
    let s = r.snapshot();
    assert_eq!(s["stage_roles"]["broadcast"], 1);
    assert_eq!(s["players"][0]["pitch"], 30.0);
    assert_eq!(s["players"][0]["fov"], 60.0);
    // Ownership changes remain revisions.
    let before = r.revision;
    r.action(1, Action::RoleBroadcast).unwrap();
    assert_eq!(r.revision, before + 1);
}

fn decode(bytes: Vec<u8>) -> Value {
    serde_json::from_slice(&bytes).unwrap()
}
fn engine_with_player() -> Engine {
    let mut e = Engine::new(map());
    for (id, command) in [
        (1, json!({"op":"create","room":"r"})),
        (2, json!({"op":"open","room":"r","open":true})),
        (3, json!({"op":"join","room":"r","actor":1,"name":"a"})),
    ] {
        let line = serde_json::to_vec(&json!({"v":1,"id":id,"command":command})).unwrap();
        assert_eq!(decode(e.reply(&line, 524288))["ok"], true);
    }
    e
}

#[test]
fn undecodable_player_payload_is_rejected_under_its_own_id() {
    let mut e = engine_with_player();
    let bad = [
        json!({"op":"input","room":"r","actor":1,"input":{"seq":"x","direction":[0,0],"yaw":0}}),
        json!({"op":"input","room":"r","actor":1,"input":{"seq":2,"direction":[0,0],"yaw":0,"lean":1}}),
        json!({"op":"input","room":"r","actor":1,"input":{"seq":3,"direction":[0,0]}}),
        json!({"op":"input","room":"r","actor":1,"input":null}),
        json!({"op":"action","room":"r","actor":1,"action":{"action":"expression","weights":vec![0; 31]}}),
        json!({"op":"action","room":"r","actor":1,"action":{"action":"sit","seat":-1}}),
        json!({"op":"action","room":"r","actor":1,"action":{"action":"teleport"}}),
        json!({"op":"action","room":"r","actor":1,"action":[1,2,3]}),
    ];
    for (n, command) in bad.into_iter().enumerate() {
        let id = 100 + n as u64;
        let line = serde_json::to_vec(&json!({"v":1,"id":id,"command":command})).unwrap();
        let reply = decode(e.reply(&line, 524288));
        assert_eq!(reply, json!({"v":1,"id":id,"ok":false,"error":"invalid_request"}));
    }
    // The world is untouched and still answers.
    let line = br#"{"v":1,"id":200,"command":{"op":"snapshot","room":"r"}}"#;
    let reply = decode(e.reply(line, 524288));
    assert_eq!(reply["id"], 200);
    assert_eq!(reply["data"]["players"].as_array().unwrap().len(), 1);
    assert_eq!(reply["data"]["players"][0]["ack"], 0);
}

#[test]
fn only_an_unreadable_envelope_falls_back_to_id_zero() {
    let mut e = Engine::new(map());
    for line in [&b"not json\n"[..], b"{\"v\":1,\"command\":{\"op\":\"ping\"}}\n", b"[]\n", b"\n"] {
        let reply = decode(e.reply(line, 524288));
        assert_eq!(reply, json!({"v":1,"id":0,"ok":false,"error":"invalid_request"}));
    }
    // Trailing newline, as framed on the socket, is a normal request.
    let reply = decode(e.reply(b"{\"v\":1,\"id\":9,\"command\":{\"op\":\"ping\"}}\n", 524288));
    assert_eq!(reply["id"], 9);
    assert_eq!(reply["ok"], true);
}

#[test]
fn oversized_reply_is_an_error_for_that_request_only() {
    let mut e = engine_with_player();
    let line = br#"{"v":1,"id":7,"command":{"op":"status"}}"#;
    let full = e.reply(line, 524288);
    assert_eq!(decode(full.clone())["ok"], true);
    let reply = decode(e.reply(line, full.len() - 1));
    assert_eq!(reply, json!({"v":1,"id":7,"ok":false,"error":"response_too_large"}));
    assert_eq!(decode(e.reply(line, full.len()))["ok"], true);
}

struct Server {
    child: Child,
    dir: std::path::PathBuf,
}
impl Drop for Server {
    fn drop(&mut self) {
        let _ = self.child.kill();
        let _ = self.child.wait();
        let _ = std::fs::remove_dir_all(&self.dir);
    }
}
/// The real executable on a private socket; nothing here touches a live world.
fn server(tag: &str) -> (Server, UnixStream) {
    // Unix socket paths are limited to ~104 bytes; keep the directory short.
    let dir = std::path::PathBuf::from(format!("/tmp/rnw-{}-{tag}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    let map_path = dir.join("map.json");
    std::fs::write(&map_path, include_bytes!("../data/cabaret.json")).unwrap();
    let child = Command::new(env!("CARGO_BIN_EXE_red-native-world"))
        .arg(dir.join("state"))
        .arg(&map_path)
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .spawn()
        .unwrap();
    let guard = Server { child, dir: dir.clone() };
    let socket = dir.join("state/bridge.sock");
    let deadline = Instant::now() + Duration::from_secs(20);
    loop {
        if let Ok(stream) = UnixStream::connect(&socket) {
            // One answer may take seconds on a busy machine (sixteen full rooms, load above 100): a slow one is not a lost one.
            stream.set_read_timeout(Some(Duration::from_secs(60))).unwrap();
            return (guard, stream);
        }
        assert!(Instant::now() < deadline, "server did not open its socket");
        std::thread::sleep(Duration::from_millis(20));
    }
}
fn call(stream: &mut UnixStream, reader: &mut BufReader<UnixStream>, line: &str) -> Value {
    stream.write_all(line.as_bytes()).unwrap();
    stream.write_all(b"\n").unwrap();
    let mut reply = String::new();
    assert!(reader.read_line(&mut reply).unwrap() > 0, "session closed after: {line}");
    serde_json::from_str(&reply).unwrap()
}

#[test]
fn real_process_keeps_the_shared_session_after_malformed_player_input() {
    let (_server, mut stream) = server("bad");
    let mut reader = BufReader::new(stream.try_clone().unwrap());
    let mut ask = |line: &str| call(&mut stream, &mut reader, line);
    assert_eq!(ask(r#"{"v":1,"id":1,"command":{"op":"create","room":"r"}}"#)["ok"], true);
    assert_eq!(ask(r#"{"v":1,"id":2,"command":{"op":"open","room":"r","open":true}}"#)["ok"], true);
    assert_eq!(ask(r#"{"v":1,"id":3,"command":{"op":"join","room":"r","actor":1,"name":"a"}}"#)["ok"], true);
    assert_eq!(ask(r#"{"v":1,"id":4,"command":{"op":"join","room":"r","actor":2,"name":"b"}}"#)["ok"], true);
    let reply = ask(r#"{"v":1,"id":5,"command":{"op":"input","room":"r","actor":1,"input":{"seq":"x","direction":[0,0],"yaw":0}}}"#);
    assert_eq!(reply, json!({"v":1,"id":5,"ok":false,"error":"invalid_request"}));
    let reply = ask(r#"{"v":1,"id":6,"command":{"op":"action","room":"r","actor":1,"action":{"action":"expression","weights":[1,2]}}}"#);
    assert_eq!(reply, json!({"v":1,"id":6,"ok":false,"error":"invalid_request"}));
    // Same connection, both players still present, the other one still plays.
    let reply = ask(r#"{"v":1,"id":7,"command":{"op":"input","room":"r","actor":2,"input":{"seq":1,"direction":[0,0],"yaw":0}}}"#);
    assert_eq!(reply["id"], 7);
    assert_eq!(reply["ok"], true);
    let reply = ask(r#"{"v":1,"id":8,"command":{"op":"snapshot","room":"r"}}"#);
    assert_eq!(reply["id"], 8);
    assert_eq!(reply["data"]["players"].as_array().unwrap().len(), 2);
}

#[test]
fn real_process_answers_an_oversized_status_instead_of_dropping_everyone() {
    let (_server, mut stream) = server("big");
    let mut reader = BufReader::new(stream.try_clone().unwrap());
    let mut id = 0u64;
    let mut ask = |command: Value| {
        id += 1;
        let line = serde_json::to_string(&json!({"v":1,"id":id,"command":command})).unwrap();
        call(&mut stream, &mut reader, &line)
    };
    // Sixteen full rooms: well past the half megabyte a reply may be.
    for room in 0..16 {
        let name = format!("room-{room}");
        assert_eq!(ask(json!({"op":"create","room":name}))["ok"], true);
        assert_eq!(ask(json!({"op":"open","room":name,"open":true}))["ok"], true);
        for actor in 1..=60 {
            let reply = ask(json!({"op":"join","room":name,"actor":actor,"name":format!("player-{actor}")}));
            assert_eq!(reply["ok"], true, "{reply}");
        }
    }
    let reply = ask(json!({"op":"status"}));
    assert_eq!(reply["ok"], false);
    assert_eq!(reply["error"], "response_too_large");
    // Nobody was detached by it.
    let reply = ask(json!({"op":"snapshot","room":"room-4"}));
    assert_eq!(reply["data"]["players"].as_array().unwrap().len(), 60);
}

/// Sixty players in one room over the real socket; returns the next free request id.
fn full_room(stream: &mut UnixStream, reader: &mut BufReader<UnixStream>) -> u64 {
    let mut id = 0u64;
    let mut ask = |command: Value| {
        id += 1;
        let line = serde_json::to_string(&json!({"v":1,"id":id,"command":command})).unwrap();
        call(stream, reader, &line)
    };
    assert_eq!(ask(json!({"op":"create","room":"r"}))["ok"], true);
    assert_eq!(ask(json!({"op":"open","room":"r","open":true}))["ok"], true);
    for actor in 1..=60 {
        assert_eq!(ask(json!({"op":"join","room":"r","actor":actor,"name":format!("p{actor}")}))["ok"], true);
    }
    id + 1
}
/// `count` inputs, sixty players' worth in turn, as the adapter forwards them (~110 bytes each).
fn inputs(first_id: u64, count: u64) -> Vec<u8> {
    let mut out = Vec::new();
    for k in 0..count {
        let actor = k % 60 + 1;
        let line = json!({"v":1,"id":first_id + k,"command":{"op":"input","room":"r","actor":actor,
            "input":{"seq":k / 60 + 1,"direction":[0.6,0.8],"yaw":(k % 360) as f64,"sprint":k % 3 == 0}}});
        out.extend_from_slice(serde_json::to_string(&line).unwrap().as_bytes());
        out.push(b'\n');
    }
    out
}
/// Sends `bytes` from a thread (a held-up world cannot take them all at once) and reads `count` replies in order.
fn burst(stream: &UnixStream, reader: &mut BufReader<UnixStream>, bytes: Vec<u8>, first_id: u64, count: u64, hold: Option<u32>) {
    // Like the adapter (native_wire.hpp): 2 MB socket buffers. With the macOS default of 8 KB a sender can never
    // get more than 8 KB ahead of the world, and the backlog this is about cannot form.
    use std::os::unix::io::AsRawFd;
    for option in [libc::SO_SNDBUF, libc::SO_RCVBUF] {
        let size: libc::c_int = 2 * 1024 * 1024;
        let set = unsafe {
            libc::setsockopt(stream.as_raw_fd(), libc::SOL_SOCKET, option,
                &size as *const libc::c_int as *const libc::c_void, std::mem::size_of::<libc::c_int>() as libc::socklen_t)
        };
        assert_eq!(set, 0);
    }
    let mut writer = stream.try_clone().unwrap();
    let sender = std::thread::spawn(move || writer.write_all(&bytes).unwrap());
    if let Some(pid) = hold {
        // The world held up as by a long save or a busy machine, while the inputs keep coming.
        std::thread::sleep(Duration::from_millis(400));
        unsafe { libc::kill(pid as i32, libc::SIGCONT) };
    }
    for k in 0..count {
        let mut reply = String::new();
        assert!(reader.read_line(&mut reply).unwrap() > 0, "session closed after {k} of {count} replies");
        let reply: Value = serde_json::from_str(&reply).unwrap();
        assert_eq!(reply["id"], first_id + k, "{reply}");
        assert_eq!(reply["ok"], true, "{reply}");
    }
    sender.join().unwrap();
}

#[test]
fn real_process_works_off_a_burst_of_inputs_far_past_one_frame() {
    let (_server, mut stream) = server("burst");
    let mut reader = BufReader::new(stream.try_clone().unwrap());
    let first = full_room(&mut stream, &mut reader);
    // 6000 inputs (two seconds of sixty players) in one write: ~10 x the 64 KB frame limit.
    let bytes = inputs(first, 6000);
    assert!(bytes.len() > 10 * 65536, "{}", bytes.len());
    burst(&stream, &mut reader, bytes, first, 6000, None);
    let reply = call(&mut stream, &mut reader, &format!(r#"{{"v":1,"id":{},"command":{{"op":"snapshot","room":"r"}}}}"#, first + 6000));
    assert_eq!(reply["data"]["players"].as_array().unwrap().len(), 60, "nobody was dropped");
}

#[test]
fn real_process_keeps_the_session_through_a_pause_with_inputs_piling_up() {
    let (server, mut stream) = server("pause");
    let mut reader = BufReader::new(stream.try_clone().unwrap());
    let first = full_room(&mut stream, &mut reader);
    let pid = server.child.id();
    unsafe { libc::kill(pid as i32, libc::SIGSTOP) };
    // 1500 inputs (half a second of sixty players, ~170 KB) arrive while the world is stopped.
    let bytes = inputs(first, 1500);
    assert!(bytes.len() > 2 * 65536);
    burst(&stream, &mut reader, bytes, first, 1500, Some(pid));
    let reply = call(&mut stream, &mut reader, &format!(r#"{{"v":1,"id":{},"command":{{"op":"snapshot","room":"r"}}}}"#, first + 1500));
    assert_eq!(reply["data"]["players"].as_array().unwrap().len(), 60, "nobody was dropped");
    // The next ordinary request is answered at once: the backlog is gone.
    let asked = Instant::now();
    let reply = call(&mut stream, &mut reader, &format!(r#"{{"v":1,"id":{},"command":{{"op":"ping"}}}}"#, first + 1501));
    assert_eq!(reply["ok"], true);
    assert!(asked.elapsed() < Duration::from_millis(500), "{:?}", asked.elapsed());
}

#[test]
fn real_process_refuses_one_oversized_frame_and_takes_the_adapter_back() {
    let (server, mut stream) = server("huge");
    let mut reader = BufReader::new(stream.try_clone().unwrap());
    assert_eq!(call(&mut stream, &mut reader, r#"{"v":1,"id":1,"command":{"op":"ping"}}"#)["ok"], true);
    // One request line longer than the 64 KB a frame may be: a broken peer, the session ends.
    let big = format!(r#"{{"v":1,"id":2,"command":{{"op":"ping","pad":"{}"}}}}"#, "x".repeat(70000));
    let mut writer = stream.try_clone().unwrap();
    let sender = std::thread::spawn(move || {
        let _ = writer.write_all(big.as_bytes());
        let _ = writer.write_all(b"\n");
    });
    let mut reply = String::new();
    let n = reader.read_line(&mut reply).unwrap_or(0);
    assert_eq!(n, 0, "an oversized frame was answered: {reply}");
    let _ = sender.join();
    // The world itself stays up and serves the adapter's next connection.
    let socket = server.dir.join("state/bridge.sock");
    let deadline = Instant::now() + Duration::from_secs(10);
    let mut again = loop {
        if let Ok(s) = UnixStream::connect(&socket) {
            s.set_read_timeout(Some(Duration::from_secs(5))).unwrap();
            break s;
        }
        assert!(Instant::now() < deadline, "world did not take a new session");
        std::thread::sleep(Duration::from_millis(20));
    };
    let mut reader = BufReader::new(again.try_clone().unwrap());
    assert_eq!(call(&mut again, &mut reader, r#"{"v":1,"id":3,"command":{"op":"ping"}}"#)["ok"], true);
}
