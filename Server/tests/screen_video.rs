// The stage screen (screen_video.rs): links, the host's commands, one playhead for everybody that holds while the
// segments are being made, the screen held by one at a time, readiness, the fetcher's word checked, and the two files
// the world and the fetcher talk through.
use red_native_world::engine::Engine;
use red_native_world::world::{Action, FetchStatus, FetchVideo, Map, Room, ScreenCommand, StageRole, vk_id, youtube_id};
use serde_json::{Value, json};
use std::sync::Arc;

const ID: &str = "mN0zPOpADL4";
const ID2: &str = "eRsGyueVLvQ";
fn map() -> Map { Map::read(include_bytes!("../data/cabaret.json")).unwrap() }
fn room() -> Room {
    let mut r = Room::new("screen".into(), Arc::new(map()), 1).unwrap();
    r.open = true;
    for a in 1..=4 { r.join(a, format!("guest{a}")).unwrap(); }
    r.set_role(1, StageRole::Host).unwrap();
    r
}
fn cmd(r: &mut Room, actor: i32, command: Value) -> Result<(), String> {
    let action: Action = serde_json::from_value(json!({"action": "screen", "command": command})).map_err(|e| format!("parse: {e}"))?;
    r.action(actor, action)
}
fn resolved(id: &str, duration: f64, have: &[[u32; 2]]) -> FetchVideo {
    FetchVideo { state: "ready".into(), title: format!("Video {id}"), duration, error: String::new(), key: format!("{id}-v1"), seg: 2., have: have.to_vec(), ..Default::default() }
}
fn now() -> f64 { std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs_f64() }
fn status(videos: &[(&str, FetchVideo)]) -> FetchStatus {
    FetchStatus { films: Default::default(), base: "https://event.srv.test/screen/".into(), alive: now(), videos: videos.iter().map(|(k, v)| (k.to_string(), v.clone())).collect(), sources: vec!["youtube".into(), "vk".into()], ..Default::default() }
}
fn queue(r: &Room) -> Value { r.snapshot()["screen"]["queue"].clone() }
fn play(r: &Room) -> Value { r.snapshot()["screen_play"].clone() }
fn position(r: &Room) -> f64 { r.screen_position().unwrap().1 }
fn steps(r: &mut Room, n: usize) { for _ in 0..n { r.step(); } }
/// The world's ticks in a second (30 in 2.18, 50 from 2.19).
const HZ: usize = red_native_world::TICK_HZ as usize;
fn item(r: &Room, n: usize) -> u64 { queue(r)[n]["item"].as_u64().unwrap() }
/// The host's command `what` for the n-th video in the queue.
fn by(r: &mut Room, what: &str, n: usize) -> Result<(), String> { let i = item(r, n); cmd(r, 1, json!({"do": what, "item": i})) }
/// A room with ID (231.5 s) and ID2 (60 s) queued; the fetcher has made ID's first 10 s and all of ID2.
fn queued() -> Room {
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://www.youtube.com/watch?v={ID}")})).unwrap();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{ID2}")})).unwrap();
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 5]])), (ID2, resolved(ID2, 60., &[[0, 30]]))]), now());
    r
}
/// `queued`, with ID on the screen and running from 0 (its lead over).
fn showing() -> Room {
    let mut r = queued();
    let first = item(&r, 0);
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    let start = play(&r)["tick"].as_u64().unwrap();
    while r.tick < start { r.step(); }
    r
}

#[test]
fn links_give_only_the_video_id() {
    for link in [
        format!("https://www.youtube.com/watch?v={ID}"),
        format!("https://youtube.com/watch?v={ID}&t=42s"),
        format!("http://m.youtube.com/watch?feature=share&v={ID}"),
        format!("www.youtube.com/watch?list=PL123&v={ID}#t=3"),
        format!("https://youtu.be/{ID}"),
        format!("https://youtu.be/{ID}?si=AbCdEf"),
        format!("https://www.youtube.com/shorts/{ID}"),
        format!("https://youtube.com/shorts/{ID}?feature=share"),
        format!("  https://www.youtube.com/watch?v={ID}\n"),
    ] {
        assert_eq!(youtube_id(&link).as_deref(), Some(ID), "{link}");
    }
    for link in [
        "".to_string(),
        ID.to_string(),
        format!("https://www.youtube.com/watch?v={}", &ID[..10]),
        format!("https://www.youtube.com/watch?v={ID}x"),
        format!("https://www.youtube.com/watch?vv={ID}"),
        format!("https://evilyoutube.com/watch?v={ID}"),
        format!("https://youtube.com.evil.example/watch?v={ID}"),
        format!("https://www.youtube.com/playlist?list={ID}"),
        format!("https://www.youtube.com/embed/{ID}"),
        format!("ftp://youtu.be/{ID}"),
        format!("https://youtu.be/{ID} ; rm -rf ~"),
        format!("https://youtu.be/$(touch x){ID}"),
        format!("https://www.youtube.com/watch?v={}", "a".repeat(400)),
        "javascript:alert(1)".to_string(),
    ] {
        assert_eq!(youtube_id(&link), None, "{link}");
    }
}

#[test]
fn only_the_host_runs_the_screen_and_the_queue_is_bounded() {
    let mut r = room();
    let link = json!({"do": "add", "link": format!("https://youtu.be/{ID}")});
    for actor in [2, 3] {
        assert_eq!(cmd(&mut r, actor, link.clone()).unwrap_err(), "host_required");
    }
    r.set_role(3, StageRole::Operator).unwrap();
    assert_eq!(cmd(&mut r, 3, link.clone()).unwrap_err(), "host_required", "the YouTube queue is the host's");
    cmd(&mut r, 1, link.clone()).unwrap();
    assert_eq!(cmd(&mut r, 1, link).unwrap_err(), "already_queued");
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": "https://vimeo.com/123"})).unwrap_err(), "invalid_link");
    assert!(cmd(&mut r, 1, json!({"do": "add", "link": 5})).unwrap_err().starts_with("parse"), "only text");
    assert!(cmd(&mut r, 1, json!({"do": "add", "link": "x", "shell": "y"})).unwrap_err().starts_with("parse"), "no other fields");
    for n in 1..20 {
        cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{}{n:02}", &ID[..9])})).unwrap();
    }
    assert_eq!(queue(&r).as_array().unwrap().len(), 20);
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{}zz", &ID[..9])})).unwrap_err(), "queue_full");
    assert_eq!(cmd(&mut r, 1, json!({"do": "volume", "percent": 101})).unwrap_err(), "invalid_volume");
    cmd(&mut r, 1, json!({"do": "volume", "percent": 35})).unwrap();
    assert_eq!(r.snapshot()["screen"]["volume"], 35);
    assert_eq!(cmd(&mut r, 1, json!({"do": "pause"})).unwrap_err(), "no_video");
    assert_eq!(cmd(&mut r, 1, json!({"do": "show", "item": 999})).unwrap_err(), "unknown_item");
    // Nothing but the id goes to the fetcher.
    let wanted = r.screen_wanted();
    assert_eq!(wanted.len(), 20);
    assert!(wanted.iter().all(|w| w.id.len() == 11 && !w.screen && w.from.is_none()));
}

#[test]
fn a_shown_video_waits_for_its_first_segments_then_starts_for_everybody_after_a_lead() {
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{ID}")})).unwrap();
    let first = item(&r, 0);
    assert_eq!(queue(&r)[0]["state"], "preparing");
    // Shown at once, before the fetcher knows anything of it: the screen is the video's, held at 0.
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    assert_eq!(play(&r)["waiting"], true);
    assert_eq!(r.screen_wanted()[0].from, Some(0));
    assert!(r.screen_wanted()[0].screen);
    steps(&mut r, HZ * 3);
    assert_eq!(position(&r), 0.);
    // Facts known and 4 s made: not enough ahead yet.
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 2]]))]), now());
    steps(&mut r, 5);
    assert_eq!(play(&r)["waiting"], true);
    assert_eq!(queue(&r)[0]["made"], 1);
    // 6 s made: it starts 1.5 s from now, at 0, for everybody alike.
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 3]]))]), now());
    let p = play(&r);
    assert_eq!(p["waiting"], false);
    assert_eq!(p["at"], 0.);
    assert_eq!(p["tick"].as_u64().unwrap(), r.tick + (HZ * 3 / 2) as u64);
    assert_eq!(p["base"], "https://event.srv.test/screen/");
    assert_eq!(p["key"], format!("{ID}-v1"));
    assert_eq!(p["have"], json!([[0, 3]]));
    assert_eq!(p["owner"], "host");
    steps(&mut r, HZ * 3 / 2);
    assert_eq!(position(&r), 0.);
    steps(&mut r, HZ);
    assert!((position(&r) - 1.).abs() < 1e-9);
    // A video that is too short for six seconds ahead starts once it is all there.
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{ID}")})).unwrap();
    let first = item(&r, 0);
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    r.screen_status(&status(&[(ID, resolved(ID, 3.5, &[[0, 2]]))]), now());
    assert_eq!(play(&r)["waiting"], false);
}

#[test]
fn everybody_holds_when_the_playhead_reaches_what_is_not_made_and_goes_on_together() {
    let mut r = showing();
    // 10 s made: it runs to 9.75 s and holds there.
    steps(&mut r, HZ * 9);
    assert_eq!(play(&r)["waiting"], false);
    steps(&mut r, HZ);
    let p = play(&r);
    assert_eq!(p["waiting"], true, "held before the end of what is made");
    let held = position(&r);
    assert!((9.7..=10.).contains(&held), "{held}");
    steps(&mut r, HZ * 2);
    assert_eq!(position(&r), held);
    // The fetcher catches up: on from the same place after a short lead.
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 9]]))]), now());
    let p = play(&r);
    assert_eq!(p["waiting"], false);
    assert_eq!(p["tick"].as_u64().unwrap(), r.tick + (HZ / 2) as u64);
    steps(&mut r, HZ / 2 + HZ);
    assert!((position(&r) - held - 1.).abs() < 1e-9);
    // Everything made: it plays to its end without holding.
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 116]]))]), now());
    steps(&mut r, HZ * 200);
    assert_eq!(play(&r)["waiting"], false);
}

#[test]
fn one_playhead_for_everybody_pause_seek_next_stop() {
    let mut r = showing();
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 20], [60, 70]])), (ID2, resolved(ID2, 60., &[[0, 30]]))]), now());
    steps(&mut r, HZ * 3);
    assert!((position(&r) - 3.).abs() < 1e-9);
    cmd(&mut r, 1, json!({"do": "pause"})).unwrap();
    steps(&mut r, HZ * 20);
    assert!((position(&r) - 3.).abs() < 1e-9, "a pause of any length holds the place");
    assert_eq!(play(&r)["playing"], false);
    cmd(&mut r, 1, json!({"do": "resume"})).unwrap();
    assert_eq!(play(&r)["waiting"], false, "made ahead: no hold");
    steps(&mut r, HZ / 2 + HZ);
    assert!((position(&r) - 4.).abs() < 1e-9);
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 10})).unwrap();
    assert!((position(&r) - 14.).abs() < 1e-9);
    steps(&mut r, HZ / 2);
    cmd(&mut r, 1, json!({"do": "seek", "seconds": -100})).unwrap();
    assert_eq!(position(&r), 0.);
    assert_eq!(cmd(&mut r, 1, json!({"do": "seek", "seconds": 601})).unwrap_err(), "invalid_seek");
    // Beyond what is made: everybody holds there, and the fetcher is told where it is wanted from.
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 50})).unwrap();
    assert_eq!(play(&r)["waiting"], true);
    assert!((position(&r) - 50.).abs() < 1e-9);
    assert_eq!(r.screen_wanted().iter().find(|w| w.id == ID).unwrap().from, Some(25));
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 20], [25, 29], [60, 70]]))]), now());
    assert_eq!(play(&r)["waiting"], false);
    // Into an island the fetcher made earlier.
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 72})).unwrap();
    assert_eq!(play(&r)["waiting"], false);
    assert!((position(&r) - 122.).abs() < 1e-9);
    // Not past the end.
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 600})).unwrap();
    assert!((position(&r) - 230.5).abs() < 1e-9);
    cmd(&mut r, 1, json!({"do": "next"})).unwrap();
    assert_eq!(play(&r)["item"], item(&r, 1));
    assert_eq!(cmd(&mut r, 1, json!({"do": "next"})).unwrap_err(), "no_next_video");
    cmd(&mut r, 1, json!({"do": "stop"})).unwrap();
    assert_eq!(play(&r), Value::Null);
    assert_eq!(queue(&r).as_array().unwrap().len(), 2, "stop leaves the queue alone");
    by(&mut r, "show", 1).unwrap();
    by(&mut r, "remove", 1).unwrap();
    assert_eq!(play(&r), Value::Null, "removing the video on the screen takes it off");
}

#[test]
fn a_video_that_ends_gives_way_to_the_next_playable_one_or_frees_the_screen() {
    let mut r = queued();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{}", "AAAAAAAAAAA")})).unwrap();
    let mut gone = FetchVideo { state: "error".into(), error: "private".into(), ..Default::default() };
    r.screen_status(&status(&[(ID, resolved(ID, 231.5, &[[0, 116]])), (ID2, resolved(ID2, 60., &[[0, 30]])), ("AAAAAAAAAAA", gone.clone())]), now());
    assert_eq!(queue(&r)[2]["state"], "error");
    assert_eq!(queue(&r)[2]["error"], "private");
    assert_eq!(by(&mut r, "show", 2).unwrap_err(), "video_error");
    by(&mut r, "show", 1).unwrap();
    steps(&mut r, HZ * 3 / 2 + HZ * 60);
    assert_eq!(play(&r), Value::Null, "the last playable one ends: the screen is free");
    by(&mut r, "show", 0).unwrap();
    steps(&mut r, HZ * 3 / 2 + HZ * 232);
    assert_eq!(play(&r)["item"], item(&r, 1), "the next one follows");
    // An unknown reason reads "failed".
    gone.error = "rm -rf".into();
    r.screen_status(&status(&[("AAAAAAAAAAA", gone)]), now());
    assert_eq!(queue(&r)[2]["error"], "failed");
}

#[test]
fn the_screen_holds_one_thing_and_who_put_it_there_takes_it_off() {
    let mut r = queued();
    r.set_role(3, StageRole::Operator).unwrap();
    // The operator's camera is on: the host's video waits its turn.
    r.action(3, Action::RoleBroadcast).unwrap();
    assert_eq!(by(&mut r, "show", 0).unwrap_err(), "screen_operator");
    assert_eq!(cmd(&mut r, 1, json!({"do": "next"})).unwrap_err(), "screen_operator");
    assert_eq!(r.snapshot()["stage_roles"]["broadcast"], 3);
    r.action(3, Action::RoleBroadcast).unwrap();
    by(&mut r, "show", 0).unwrap();
    // The video is on: the operator's R is refused, paused or not; only the host takes it off.
    assert_eq!(r.action(3, Action::RoleBroadcast).unwrap_err(), "screen_video");
    cmd(&mut r, 1, json!({"do": "pause"})).unwrap();
    assert_eq!(r.action(3, Action::RoleBroadcast).unwrap_err(), "screen_video");
    assert_eq!(cmd(&mut r, 3, json!({"do": "stop"})).unwrap_err(), "host_required");
    cmd(&mut r, 1, json!({"do": "stop"})).unwrap();
    r.action(3, Action::RoleBroadcast).unwrap();
    assert_eq!(r.snapshot()["stage_roles"]["broadcast"], 3);
}

#[test]
fn the_host_going_does_not_stop_the_video_and_any_host_runs_it() {
    let mut r = showing();
    steps(&mut r, HZ);
    r.set_role(1, StageRole::Guest).unwrap();
    assert_eq!(play(&r)["playing"], true);
    assert_eq!(cmd(&mut r, 1, json!({"do": "pause"})).unwrap_err(), "host_required");
    r.leave(1).unwrap();
    steps(&mut r, HZ);
    assert!((position(&r) - 2.).abs() < 1e-9);
    r.set_role(2, StageRole::Host).unwrap();
    cmd(&mut r, 2, json!({"do": "pause"})).unwrap();
    assert_eq!(play(&r)["playing"], false);
}

#[test]
fn readiness_counts_the_players_here_for_the_video_on_the_screen() {
    let mut r = queued();
    let first = item(&r, 0);
    assert_eq!(cmd(&mut r, 2, json!({"do": "ready", "item": first, "ok": true})).unwrap_err(), "not_on_screen");
    assert_eq!(r.snapshot()["screen_ready"], Value::Null);
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    let count = |r: &Room| { let s = r.snapshot()["screen_ready"].clone(); (s["ready"].as_u64().unwrap(), s["failed"].as_u64().unwrap(), s["players"].as_u64().unwrap()) };
    assert_eq!(count(&r), (0, 0, 4));
    for a in [1, 2, 3] { cmd(&mut r, a, json!({"do": "ready", "item": first, "ok": true})).unwrap(); }
    cmd(&mut r, 4, json!({"do": "ready", "item": first, "ok": false})).unwrap();
    assert_eq!(count(&r), (3, 1, 4));
    let before = r.revision;
    cmd(&mut r, 2, json!({"do": "ready", "item": first, "ok": true})).unwrap();
    assert_eq!(r.revision, before, "the same word again changes nothing");
    cmd(&mut r, 4, json!({"do": "ready", "item": first, "ok": true})).unwrap();
    assert_eq!(count(&r), (4, 0, 4));
    r.leave(3).unwrap();
    assert_eq!(count(&r), (3, 0, 3));
    // Shown again (or another one): everybody says it again.
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    assert_eq!(count(&r), (0, 0, 3));
}

#[test]
fn the_fetchers_word_is_checked() {
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{ID}")})).unwrap();
    let first = item(&r, 0);
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    for (label, v) in [
        ("foreign key", FetchVideo { key: "otherVideo1-v1".into(), ..resolved(ID, 60., &[[0, 30]]) }),
        ("path in key", FetchVideo { key: format!("{ID}-../x"), ..resolved(ID, 60., &[[0, 30]]) }),
        ("no segment length", FetchVideo { seg: 0., ..resolved(ID, 60., &[[0, 30]]) }),
        ("huge segments", FetchVideo { seg: 60., ..resolved(ID, 60., &[[0, 30]]) }),
        ("no duration", resolved(ID, f64::NAN, &[[0, 30]])),
    ] {
        r.screen_status(&status(&[(ID, v)]), now());
        assert_eq!(queue(&r)[0]["state"], "error", "{label}");
        assert_eq!(play(&r)["waiting"], true, "{label}");
    }
    // Runs out of order, overlapping or past the end are cut down to what can be trusted.
    r.screen_status(&status(&[(ID, resolved(ID, 60., &[[5, 3], [0, 4], [2, 9], [20, 99]]))]), now());
    assert_eq!(play(&r)["have"], json!([[0, 4], [20, 30]]));
    // A base that is not a plain http(s) folder is not passed on.
    let mut s = status(&[(ID, resolved(ID, 60., &[[0, 30]]))]);
    s.base = "javascript:alert(1)//".into();
    r.screen_status(&s, now());
    assert_eq!(play(&r)["base"], "");
    s.base = "http://10.0.0.2:28090/screen/".into();
    r.screen_status(&s, now());
    assert_eq!(play(&r)["base"], "http://10.0.0.2:28090/screen/");
    // A fetcher that has gone quiet is said to be missing.
    assert_eq!(r.snapshot()["screen"]["fetcher"], true);
    s.alive = now() - 60.;
    r.screen_status(&s, now());
    assert_eq!(r.snapshot()["screen"]["fetcher"], false);
    // The video on the screen keeps its facts when a restarted fetcher has not got to it yet.
    r.screen_status(&status(&[(ID, FetchVideo { state: "resolving".into(), ..Default::default() })]), now());
    assert_eq!(queue(&r)[0]["state"], "ready");
}

#[test]
fn the_world_and_the_fetcher_talk_through_two_files() {
    let dir = std::env::temp_dir().join(format!("red-screen-link-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    let mut engine = Engine::new(map());
    engine.attach_screen(dir.clone()).unwrap();
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://www.youtube.com/watch?v={ID}&list=x")})).unwrap();
    engine.rooms.insert("screen".into(), r);
    let wait = |engine: &mut Engine, test: &dyn Fn(&Engine) -> bool| {
        for _ in 0..100 { engine.screen_sync(); if test(engine) { return true; } std::thread::sleep(std::time::Duration::from_millis(50)); }
        false
    };
    let requests = dir.join("requests.json");
    assert!(wait(&mut engine, &|_| std::fs::read_to_string(&requests).is_ok_and(|t| t.contains(ID))), "the world asks for the video");
    let asked: Value = serde_json::from_str(&std::fs::read_to_string(&requests).unwrap()).unwrap();
    assert_eq!(asked, json!({"schema": 2, "videos": [{"id": ID, "screen": false, "from": null, "place": 0, "again": 0}]}));
    // A half-written or oversized status is not taken; a whole one is.
    std::fs::write(dir.join("status.json"), b"{\"alive\": 1").unwrap();
    std::thread::sleep(std::time::Duration::from_millis(600));
    engine.screen_sync();
    assert_eq!(engine.rooms["screen"].snapshot()["screen"]["queue"][0]["state"], "preparing");
    let body = json!({"schema": 2, "base": "http://127.0.0.1:28090/screen/", "alive": now(), "videos": {ID: {"state": "ready", "title": "A\u{7}title", "duration": 231.5, "key": format!("{ID}-v1"), "seg": 2.0, "have": [[0, 4]]}}});
    std::fs::write(dir.join("status.json"), body.to_string()).unwrap();
    assert!(wait(&mut engine, &|e| e.rooms["screen"].snapshot()["screen"]["queue"][0]["state"] == "ready"), "the world takes the fetcher's word");
    assert_eq!(engine.rooms["screen"].snapshot()["screen"]["queue"][0]["title"], "A title");
    // On the screen: the fetcher is told where.
    let first = engine.rooms["screen"].snapshot()["screen"]["queue"][0]["item"].as_u64().unwrap();
    cmd(engine.rooms.get_mut("screen").unwrap(), 1, json!({"do": "show", "item": first})).unwrap();
    assert!(wait(&mut engine, &|_| std::fs::read_to_string(&requests).is_ok_and(|t| t.contains("\"screen\":true") && t.contains("\"from\":0"))));
    // Removing the video tells the fetcher it is no longer needed.
    cmd(engine.rooms.get_mut("screen").unwrap(), 1, json!({"do": "remove", "item": first})).unwrap();
    assert!(wait(&mut engine, &|_| std::fs::read_to_string(&requests).is_ok_and(|t| !t.contains(ID))));
    let _ = std::fs::remove_dir_all(&dir);
}

#[test]
fn screen_commands_parse_only_their_own_fields() {
    for (text, ok) in [
        (json!({"do": "seek", "seconds": 10}), true),
        (json!({"do": "seek", "seconds": "10"}), false),
        (json!({"do": "volume", "percent": 300}), false),
        (json!({"do": "ready", "item": 1, "ok": true}), true),
        (json!({"do": "ready", "item": -1, "ok": true}), false),
        (json!({"do": "launch"}), false),
    ] {
        assert_eq!(serde_json::from_value::<ScreenCommand>(text.clone()).is_ok(), ok, "{text}");
    }
}

#[test]
fn plex_is_owned_by_host_and_operator_cannot_control_it() {
    let mut r = queued();
    r.set_role(2, StageRole::Operator).unwrap();
    let id = "plex0000000042";
    let mut st = status(&[(id, resolved(id, 7200., &[[0, 30]]))]);
    st.films.insert(id.into(), "Фильм".into());
    r.screen_status(&st, now());
    assert_eq!(cmd(&mut r, 2, json!({"do":"film","id":id})).unwrap_err(), "host_required");
    assert!(cmd(&mut r, 1, json!({"do":"film","id":"plex9999999999"})).is_err());
    cmd(&mut r, 1, json!({"do":"film","id":id})).unwrap();
    assert!(cmd(&mut r, 1, json!({"do":"add","link":format!("https://youtu.be/{id}")})).is_err());
    let film = item(&r, 2);
    by(&mut r, "show", 0).unwrap();
    assert!(cmd(&mut r, 2, json!({"do":"show","item":film})).is_err());
    cmd(&mut r, 1, json!({"do":"stop"})).unwrap();
    r.screen_status(&st, now());
    cmd(&mut r, 1, json!({"do":"show","item":film})).unwrap();
    assert_eq!(play(&r)["source"], "plex");
    assert!(cmd(&mut r, 2, json!({"do":"pause"})).is_err());
    cmd(&mut r, 1, json!({"do":"pause"})).unwrap();
    assert_eq!(play(&r)["playing"], false);
}

#[test]
fn absolute_seek_is_item_bound_role_checked_and_preserves_pause() {
    let mut r = showing();
    let first = item(&r, 0);
    r.screen_status(&status(&[(ID, resolved(ID, 7200., &[[0, 5]]))]), now());
    assert_eq!(cmd(&mut r, 2, json!({"do":"seek_to","at":3600,"item":first})).unwrap_err(), "host_required");
    assert_eq!(cmd(&mut r, 1, json!({"do":"seek_to","at":-1,"item":first})).unwrap_err(), "invalid_seek");
    cmd(&mut r, 1, json!({"do":"seek_to","at":3600,"item":first})).unwrap();
    assert_eq!(position(&r), 3600.);
    assert_eq!(play(&r)["waiting"], true);
    assert_eq!(r.screen_wanted().iter().find(|w| w.id == ID).unwrap().from, Some(1800));
    cmd(&mut r, 1, json!({"do":"pause"})).unwrap();
    cmd(&mut r, 1, json!({"do":"seek_to","at":125,"item":first})).unwrap();
    steps(&mut r, HZ);
    assert_eq!(position(&r), 125.);
    assert_eq!(play(&r)["playing"], false);
    cmd(&mut r, 1, json!({"do":"seek_to","at":99999,"item":first})).unwrap();
    assert_eq!(position(&r), 7199.);
    by(&mut r, "show", 1).unwrap();
    assert_eq!(cmd(&mut r, 1, json!({"do":"seek_to","at":10,"item":first})).unwrap_err(), "unknown_item");
}

const VK: &str = "vk-77521_162222515";
#[test]
fn vk_links_give_only_the_owner_and_the_video() {
    for link in [
        "https://vk.com/video-77521_162222515",
        "http://vk.com/video-77521_162222515?list=ln-cBjJ7S4jYYx3ADnmDT",
        "vk.com/video-77521_162222515/",
        "https://www.vk.com/video-77521_162222515#t=10",
        "https://m.vk.com/video-77521_162222515",
        "https://new.vk.com/video-77521_162222515",
        "https://vk.ru/video-77521_162222515",
        "https://m.vk.ru/video-77521_162222515",
        "https://vkvideo.ru/video-77521_162222515",
        "https://VKVIDEO.RU/video-77521_162222515",
        "https://m.vkvideo.ru/video-77521_162222515",
        "https://vksport.vkvideo.ru/video-77521_162222515",
        "https://vkvideo.ru/playlist/-77521_2/video-77521_162222515",
        "https://vk.com/video/playlist/-77521_2/video-77521_162222515",
        "https://vk.com/videos-77521?z=video-77521_162222515%2Fclub77521",
        "https://vk.com/video?z=video-77521_162222515/pl_cat_trends",
        "http://vk.com/feed?z=video-77521_162222515%2Fbb50cacd3177146d7a",
        "https://vk.com/video_ext.php?oid=-77521&id=162222515&hash=87b046504ccd8bfa",
        "https://vkvideo.ru/video_ext.php?oid=-77521&id=162222515",
        "https://vk.com/video-077521_0162222515",
        "  https://vk.com/video-77521_162222515\n",
    ] {
        assert_eq!(vk_id(link).as_deref(), Some(VK), "{link}");
        assert_eq!(youtube_id(link), None, "{link}");
    }
    assert_eq!(vk_id("https://vk.com/video205387401_165548505").as_deref(), Some("vk205387401_165548505"));
    assert_eq!(vk_id("https://vk.com/clip-74006511_456247211").as_deref(), Some("vk-74006511_456247211"));
    assert_eq!(vk_id("https://vk.com/clips-74006511?z=clip-74006511_456247211").as_deref(), Some("vk-74006511_456247211"));
    assert_eq!(vk_id("https://vk.com/clip30014565_456240946").as_deref(), Some("vk30014565_456240946"));
    for link in [
        String::new(),
        "video-77521_162222515".to_string(),
        "https://vk.com.evil.example/video-77521_162222515".to_string(),
        "https://evilvk.com/video-77521_162222515".to_string(),
        "https://vk.co/video-77521_162222515".to_string(),
        "https://vk.com./video-77521_162222515".to_string(),
        "https://vk.com:8080/video-77521_162222515".to_string(),
        "https://user@vk.com/video-77521_162222515".to_string(),
        "https://vk.com@evil.example/video-77521_162222515".to_string(),
        "https://evil.example/?z=video-77521_162222515&u=vk.com".to_string(),
        "https://evil.example/vk.com/video-77521_162222515".to_string(),
        "https://live.vkvideo.ru/panterka".to_string(),
        "https://vkplay.live/zitsmann/record/f5e6e3b5".to_string(),
        "ftp://vk.com/video-77521_162222515".to_string(),
        "https://vk.com/video-77521_162222515x".to_string(),
        "https://vk.com/video-77521_".to_string(),
        "https://vk.com/video_162222515".to_string(),
        "https://vk.com/video--77521_162222515".to_string(),
        "https://vk.com/video-0_162222515".to_string(),
        "https://vk.com/video-77521_0".to_string(),
        "https://vk.com/video-a7521_162222515".to_string(),
        "https://vk.com/video+77521_162222515".to_string(),
        "https://vk.com/video-77521_1622225e5".to_string(),
        "https://vk.com/video-1234567890123456_162222515".to_string(),
        "https://vk.com/videos-77521".to_string(),
        "https://vk.com/wall-23538238_35".to_string(),
        "https://vk.com/video/@mobidevices".to_string(),
        "https://vkvideo.ru/playlist/-204353299_426".to_string(),
        "https://vk.com/video_ext.php?oid=-77521".to_string(),
        "https://vk.com/video_ext.php?oid=-77521&id=abc".to_string(),
        "https://vk.com/video_ext.php?oid=x&id=162222515".to_string(),
        "https://vk.com/video?z=video-77521_162222515x".to_string(),
        "https://vk.com/a/b/c/d/video-77521_162222515".to_string(),
        "https://vk.com//video-77521_162222515".to_string(),
        "https://vk.com/%2e%2e/video-77521_162222515".to_string(),
        "https://vk.com/video-77521_162222515 ; rm -rf ~".to_string(),
        "https://vk.com/video-77521_$(touch x)162222515".to_string(),
        format!("https://vk.com/video-77521_162222515?x={}", "a".repeat(400)),
        "javascript:alert(1)".to_string(),
    ] {
        assert_eq!(vk_id(&link), None, "{link}");
    }
}

#[test]
fn a_vk_video_queues_plays_and_goes_on_with_youtube_in_one_lane() {
    let mut r = room();
    // Until the fetcher says it handles VK (a 2.29 fetcher never does), VK links are refused and not listed.
    assert_eq!(r.snapshot()["screen"]["sources"], json!(["youtube", "plex"]));
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": "https://vkvideo.ru/video-77521_162222515"})).unwrap_err(), "invalid_link");
    let mut old = status(&[]);
    old.sources.clear();
    r.screen_status(&old, now());
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": "https://vkvideo.ru/video-77521_162222515"})).unwrap_err(), "invalid_link");
    r.screen_status(&status(&[]), now());
    assert_eq!(r.snapshot()["screen"]["sources"], json!(["youtube", "vk", "plex"]));
    // A fetcher gone quiet keeps its word.
    let mut quiet = status(&[]);
    quiet.alive -= 600.;
    quiet.sources.clear();
    r.screen_status(&quiet, now());
    assert_eq!(r.snapshot()["screen"]["sources"], json!(["youtube", "vk", "plex"]));
    cmd(&mut r, 1, json!({"do": "add", "link": "https://vkvideo.ru/video-77521_162222515"})).unwrap();
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": "https://vk.com/video_ext.php?oid=-77521&id=162222515"})).unwrap_err(), "already_queued");
    assert_eq!(cmd(&mut r, 1, json!({"do": "add", "link": "https://vk.com.evil.example/video-77521_162222515"})).unwrap_err(), "invalid_link");
    assert_eq!(cmd(&mut r, 2, json!({"do": "add", "link": "https://vk.com/video-1_2"})).unwrap_err(), "host_required");
    cmd(&mut r, 1, json!({"do": "add", "link": format!("https://youtu.be/{ID}")})).unwrap();
    assert_eq!(queue(&r)[0]["source"], "vk");
    assert_eq!(queue(&r)[0]["id"], VK);
    assert_eq!(queue(&r)[1]["source"], "youtube");
    assert!(r.screen_wanted().iter().any(|w| w.id == VK));
    r.screen_status(&status(&[(VK, resolved(VK, 8., &[[0, 4]])), (ID, resolved(ID, 60., &[[0, 30]]))]), now());
    assert_eq!(queue(&r)[0]["state"], "ready");
    assert_eq!(queue(&r)[0]["title"], format!("Video {VK}"));
    by(&mut r, "show", 0).unwrap();
    assert_eq!(play(&r)["source"], "vk");
    assert_eq!(play(&r)["key"], format!("{VK}-v1"));
    let start = play(&r)["tick"].as_u64().unwrap();
    while r.tick < start { r.step(); }
    cmd(&mut r, 1, json!({"do": "pause"})).unwrap();
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 3.0})).unwrap();
    cmd(&mut r, 1, json!({"do": "resume"})).unwrap();
    // It plays to its end and the YouTube video after it takes the screen (one lane for links).
    steps(&mut r, 12 * HZ);
    assert_eq!(play(&r)["source"], "youtube");
    // «Следующее» from YouTube back to VK goes the same way; films stay in their own lane.
    cmd(&mut r, 1, json!({"do": "add", "link": "https://vk.com/clip-74006511_456247211"})).unwrap();
    cmd(&mut r, 1, json!({"do": "next"})).unwrap();
    assert_eq!(play(&r)["source"], "vk");
    // The fetcher's VK refusals reach the console as they are; an unknown word reads "failed".
    let mut refused = resolved("vk-74006511_456247211", 0., &[]);
    refused.state = "error".into();
    refused.error = "login_required".into();
    let mut gone = resolved(VK, 0., &[]);
    gone.state = "error".into();
    gone.error = "vk_says_no".into();
    r.screen_status(&status(&[("vk-74006511_456247211", refused), (VK, gone)]), now());
    let q = queue(&r);
    assert_eq!(q.as_array().unwrap().iter().find(|i| i["id"] == "vk-74006511_456247211").unwrap()["error"], "login_required");
    assert_eq!(q.as_array().unwrap().iter().find(|i| i["id"] == VK).unwrap()["error"], "failed");
    // A key that is not the VK id's own is refused like any other.
    let mut wrong = resolved(ID2, 60., &[[0, 30]]);
    wrong.key = format!("{ID2}-v1");
    cmd(&mut r, 1, json!({"do": "add", "link": "https://vk.com/video5_6"})).unwrap();
    r.screen_status(&status(&[("vk5_6", wrong)]), now());
    assert_eq!(q_error(&r, "vk5_6"), "failed");
}
fn q_error(r: &Room, id: &str) -> String { queue(r).as_array().unwrap().iter().find(|i| i["id"] == id).unwrap()["error"].as_str().unwrap().to_string() }

/// (2.34.30, button audit B-2) «Показать» and «Следующее» with films only, and with links and films in one queue.
#[test]
fn next_takes_the_queue_as_it_stands_films_and_links_alike() {
    let film = |n: u32| format!("plex{n:010}");
    let feed = |r: &mut Room| {
        let mut st = status(&[(ID, resolved(ID, 231.5, &[[0, 5]])), (ID2, resolved(ID2, 60., &[[0, 30]])),
            (&film(1), resolved(&film(1), 7200., &[[0, 30]])), (&film(2), resolved(&film(2), 7200., &[[0, 30]]))]);
        for n in 1..=2 { st.films.insert(film(n), format!("Film {n}")); }
        r.screen_status(&st, now());
    };
    let mut r = room();
    feed(&mut r);
    for n in 1..=2 { cmd(&mut r, 1, json!({"do":"film","id":film(n)})).unwrap(); }
    feed(&mut r);
    // Films only, the screen free: the first one goes on, then the second, then there is nothing more.
    for n in 0..2 {
        cmd(&mut r, 1, json!({"do":"next"})).unwrap();
        assert_eq!(play(&r)["item"], item(&r, n));
    }
    assert_eq!(cmd(&mut r, 1, json!({"do":"next"})).unwrap_err(), "no_next_video");
    // A link after the films follows them.
    cmd(&mut r, 1, json!({"do":"add","link":format!("https://youtu.be/{ID}")})).unwrap();
    cmd(&mut r, 1, json!({"do":"next"})).unwrap();
    assert_eq!(play(&r)["source"], "youtube");
    // Still the host's alone.
    r.set_role(2, StageRole::Operator).unwrap();
    for actor in [2, 3] { assert_eq!(cmd(&mut r, actor, json!({"do":"next"})).unwrap_err(), "host_required"); }
}

// ---- 2.34.78: the players are waited for, the host starts all the same, a refused video is tried again
fn able(r: &mut Room, actor: i32) { cmd(r, actor, json!({"do": "able"})).unwrap(); }
fn load(r: &mut Room, actor: i32, pct: u8, ok: bool) { let i = play(r)["item"].clone(); cmd(r, actor, json!({"do": "load", "item": i, "pct": pct, "ok": ok, "why": "slow"})).unwrap(); }
fn net(r: &Room) -> Value { r.snapshot()["screen_net"].clone() }
#[test]
fn a_start_waits_for_the_players_who_say_how_they_load_and_not_longer_than_eight_seconds() {
    let mut r = queued();
    for a in 1..=3 { able(&mut r, a); }
    by(&mut r, "show", 0).unwrap();
    assert_eq!(play(&r)["waiting"], true);
    assert!(play(&r)["gate"].is_u64());
    assert_eq!(net(&r)["wait"], 3);
    assert_eq!(net(&r)["old"], json!([4]), "4 has a mod that does not say: never waited for");
    let before = r.revision;
    load(&mut r, 1, 100, true);
    load(&mut r, 2, 40, false);
    assert_eq!(r.revision, before, "a report moves no revision");
    assert_eq!(net(&r)["behind"], json!([[2, 40, "slow", 0], [3, 0, "busy", 0]]));
    load(&mut r, 2, 100, true);
    steps(&mut r, HZ);
    assert_eq!(play(&r)["waiting"], true);
    load(&mut r, 3, 100, true);
    r.step();
    assert_eq!(play(&r)["waiting"], false, "all have it: it starts");
    // One who never has it holds the room eight seconds, no more.
    by(&mut r, "show", 1).unwrap();
    for a in 1..=2 { load(&mut r, a, 100, true); }
    steps(&mut r, 7 * HZ);
    assert_eq!(play(&r)["waiting"], true);
    steps(&mut r, HZ + 2);
    assert_eq!(play(&r)["waiting"], false);
    steps(&mut r, 3 * HZ);
    let row = net(&r)["behind"][0].clone();
    assert_eq!((row[0].as_i64(), row[3].as_u64()), (Some(3), Some(10)), "news for the hosts");
    assert_eq!(r.snapshot()["screen_ready"]["failed"], 1);
    load(&mut r, 3, 100, true);
    assert_eq!(net(&r)["behind"], json!([]));
    assert_eq!(r.snapshot()["screen_ready"], json!({"item": 2, "ready": 3, "failed": 0, "players": 4}));
}
#[test]
fn the_host_starts_at_once_or_for_the_whole_evening() {
    let mut r = queued();
    for a in 1..=4 { able(&mut r, a); }
    by(&mut r, "show", 0).unwrap();
    assert_eq!(cmd(&mut r, 2, json!({"do": "force"})), Err("host_required".into()));
    assert_eq!(cmd(&mut r, 2, json!({"do": "wait", "on": false})), Err("host_required".into()));
    cmd(&mut r, 1, json!({"do": "force"})).unwrap();
    assert_eq!(play(&r)["waiting"], false);
    cmd(&mut r, 1, json!({"do": "wait", "on": false})).unwrap();
    assert_eq!(r.snapshot()["screen"]["wait"], false);
    by(&mut r, "show", 1).unwrap();
    assert_eq!(play(&r)["waiting"], false, "no waiting tonight");
    cmd(&mut r, 1, json!({"do": "stop"})).unwrap();
    assert_eq!(cmd(&mut r, 1, json!({"do": "force"})), Err("no_video".into()));
}
#[test]
fn who_leaves_is_not_waited_for_and_a_seek_or_a_pause_waits_for_nobody() {
    let mut r = queued();
    for a in 1..=4 { able(&mut r, a); }
    by(&mut r, "show", 1).unwrap();
    for a in 1..=3 { load(&mut r, a, 100, true); }
    r.leave(4);
    r.step();
    assert_eq!(play(&r)["waiting"], false);
    steps(&mut r, 2 * HZ);
    cmd(&mut r, 1, json!({"do": "seek", "seconds": 20})).unwrap();
    assert_eq!(play(&r)["waiting"], false);
}
#[test]
fn a_refused_video_is_tried_again_and_its_word_is_passed_on() {
    let mut r = queued();
    let failed = FetchVideo { state: "error".into(), error: "site_refused".into(), phase: "error".into(), tries: 14, last: "site_refused".into(), ..Default::default() };
    assert_eq!(cmd(&mut r, 1, json!({"do": "again", "item": 1})), Err("not_failed".into()));
    r.screen_status(&status(&[(ID, failed.clone())]), now());
    assert_eq!(queue(&r)[0]["error"], "site_refused");
    assert!(!r.screen_wanted().iter().any(|w| w.id == ID));
    assert_eq!(cmd(&mut r, 2, json!({"do": "again", "item": 1})), Err("host_required".into()));
    by(&mut r, "again", 0).unwrap();
    let w = r.screen_wanted().into_iter().find(|w| w.id == ID).unwrap();
    assert_eq!((w.again, w.place), (1, 0));
    r.screen_status(&status(&[(ID, failed)]), now());
    assert_eq!(queue(&r)[0]["state"], "preparing", "the old word is not believed");
    let before = r.revision;
    r.screen_status(&status(&[(ID, FetchVideo { state: "resolving".into(), phase: "wait".into(), tries: 3, last: "bot_check".into(), next: Some(5), pct: Some(130), via: "http://x".into(), ..Default::default() })]), now());
    assert_eq!(r.snapshot()["screen_work"][0], json!({"item": 1, "phase": "wait", "pct": 100, "tries": 3, "last": "bot_check", "next": 5, "via": ""}));
    assert_eq!(r.revision, before);
}
#[test]
fn every_checked_address_is_passed_to_the_clients() {
    let mut r = queued();
    let mut s = status(&[(ID, FetchVideo { small: true, ..resolved(ID, 231.5, &[[0, 5]]) })]);
    s.bases = vec!["https://a.test/screen/".into(), "ftp://b.test/".into(), "http://c.test:28090/screen/".into(), "https://a.test/screen/".into(), "http://d.test/no\"/".into()];
    r.screen_status(&s, now());
    by(&mut r, "show", 0).unwrap();
    assert_eq!(play(&r)["bases"], json!(["https://a.test/screen/", "http://c.test:28090/screen/"]));
    assert_eq!(play(&r)["small"], true);
}
