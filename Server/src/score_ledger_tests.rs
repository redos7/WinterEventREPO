//! (2.31) The score ledger (score_ledger.rs): every path that changes points books exactly one line with its source;
//! each person's last line says their points; resets are booked; the ledger is bounded; the side file round-trips and
//! an older world's checkpoint loads; a guest gets only their own lines.
use super::*;
use crate::engine::{Engine, ledger_path, read_ledger};

const HOST: i32 = 9;

fn now() -> f64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs_f64()
}
fn map() -> Arc<Map> {
    Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap())
}
fn room() -> Room {
    let mut r = Room::new("ledger".into(), map(), 7).unwrap();
    r.open = true;
    for a in 1..=4 {
        r.join(a, format!("guest{a}")).unwrap();
    }
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    r
}
fn quest(r: &mut Room, actor: i32, command: Value) -> Result<()> {
    let command: QuestCommand = serde_json::from_value(command).unwrap();
    r.action(actor, Action::Quest { command })
}
fn lines(r: &Room) -> Vec<LedgerEntry> {
    r.ledger.entries().cloned().collect()
}
fn points(r: &Room, actor: i32) -> i32 {
    r.quest.scores.get(&actor).map_or(0, |s| s.points)
}
/// Each person's points equal the sum of their lines' deltas, and their last line's total.
fn consistent(r: &Room) {
    let mut sums: BTreeMap<String, i32> = BTreeMap::new();
    let mut last: BTreeMap<String, i32> = BTreeMap::new();
    for e in r.ledger.entries().filter(|e| e.kind != "coins") {
        *sums.entry(e.name.clone()).or_default() += e.delta;
        last.insert(e.name.clone(), e.total);
    }
    for s in r.quest.scores.values() {
        assert_eq!(sums.get(&s.name).copied().unwrap_or(0), s.points, "sum of deltas for {}", s.name);
        assert_eq!(last.get(&s.name).copied().unwrap_or(0), s.points, "last total for {}", s.name);
    }
}

#[test]
fn ledger_host_hand_is_booked_with_the_hosts_name() {
    let mut r = room();
    quest(&mut r, HOST, json!({"do": "score", "actor": 2, "delta": 5})).unwrap();
    quest(&mut r, HOST, json!({"do": "score", "actor": 2, "delta": -2})).unwrap();
    quest(&mut r, HOST, json!({"do": "score_set", "actor": 3, "points": 40})).unwrap();
    // A change that changes nothing (already 0, cannot go under) books nothing; a refused one neither.
    quest(&mut r, HOST, json!({"do": "score", "actor": 4, "delta": -1})).unwrap();
    assert!(quest(&mut r, HOST, json!({"do": "score_set", "actor": 4, "points": 10000})).is_err());
    assert!(quest(&mut r, 2, json!({"do": "score", "actor": 2, "delta": 50})).is_err(), "a guest has no hand on points");
    let l = lines(&r);
    assert_eq!(l.len(), 3, "{l:?}");
    assert_eq!((l[0].seq, l[0].name.as_str(), l[0].delta, l[0].total, l[0].kind.as_str(), l[0].detail.as_str(), l[0].by.as_str()), (1, "guest2", 5, 5, "host", "+5", "Anna"));
    assert_eq!((l[1].delta, l[1].total, l[1].detail.as_str()), (-2, 3, "-2"));
    assert_eq!((l[2].name.as_str(), l[2].delta, l[2].total, l[2].detail.as_str()), ("guest3", 40, 40, "=40"));
    assert!(l[0].at > 1_700_000_000, "wall clock");
    consistent(&r);
}

#[test]
fn ledger_room_solve_books_one_line_per_member_with_the_room_and_team() {
    let mut r = room();
    for a in 1..=2 {
        quest(&mut r, HOST, json!({"do": "assign", "actor": a, "team": 1})).unwrap();
    }
    quest(&mut r, HOST, json!({"do": "rename", "team": 1, "name": "Ёлки"})).unwrap();
    quest(&mut r, HOST, json!({"do": "start", "team": 1, "room": "mirrors"})).unwrap();
    for _ in 0..crate::ticks(0.5) {
        r.step();
    }
    let index = r.quest_room("mirrors").unwrap();
    let title = r.map.quest.as_ref().unwrap().rooms[index].title.clone();
    let before = r.ledger.len();
    r.quest_finish(index, Outcome::Solved);
    let l: Vec<LedgerEntry> = lines(&r).into_iter().skip(before).collect();
    assert_eq!(l.len(), 2, "one line for each member: {l:?}");
    for e in &l {
        assert_eq!((e.kind.as_str(), e.detail.as_str(), e.by.as_str(), e.team), ("quest", title.as_str(), "Ёлки", 1));
        assert!(e.delta > 0 && e.delta == e.total);
    }
    assert_eq!(points(&r, 1), l[0].total);
    // A failed room books nothing.
    let n = r.ledger.len();
    for a in 3..=4 {
        quest(&mut r, HOST, json!({"do": "assign", "actor": a, "team": 2})).unwrap();
    }
    quest(&mut r, HOST, json!({"do": "start", "team": 2, "room": "memory"})).unwrap();
    for _ in 0..crate::ticks(0.5) {
        r.step();
    }
    r.quest_finish(r.quest_room("memory").unwrap(), Outcome::Timeout);
    assert_eq!(r.ledger.len(), n);
    consistent(&r);
}

#[test]
fn ledger_hunt_find_is_booked() {
    let mut r = room();
    r.quest_award(3, HUNT_POINTS, true, PointSource::new("hunt", "", ""));
    let l = lines(&r);
    assert_eq!((l.len(), l[0].kind.as_str(), l[0].delta, l[0].name.as_str()), (1, "hunt", HUNT_POINTS, "guest3"));
    assert_eq!(r.quest.scores[&3].finds, 1, "the find is counted as before");
    consistent(&r);
}

#[test]
fn ledger_karaoke_result_is_booked_with_the_song() {
    let mut r = room();
    let vk = "https://vk.com/video-77521_162222515";
    let id = "vk-77521_162222515";
    let fetch = |r: &mut Room| {
        let videos = [(id.to_string(), FetchVideo { state: "ready".into(), title: "Video".into(), duration: 10., error: String::new(), key: format!("{id}-v1"), seg: 2., have: vec![[0, 5]], ..Default::default() })].into_iter().collect();
        let s = FetchStatus { films: Default::default(), base: "https://event.srv.test/screen/".into(), alive: now(), videos, sources: vec!["youtube".into(), "vk".into()], ..Default::default() };
        r.screen_status(&s, now());
    };
    let k = |r: &mut Room, actor: i32, k: Value| quest(r, actor, json!({"do": "karaoke", "k": k}));
    fetch(&mut r);
    k(&mut r, HOST, json!({"op": "song_add", "link": vk, "title": "Jingle"})).unwrap();
    fetch(&mut r);
    k(&mut r, 3, json!({"op": "ask", "song": 1})).unwrap();
    k(&mut r, HOST, json!({"op": "admit", "actor": 3, "yes": true})).unwrap();
    k(&mut r, HOST, json!({"op": "call", "actor": 3})).unwrap();
    k(&mut r, HOST, json!({"op": "start"})).unwrap();
    for _ in 0..crate::ticks(2.) {
        r.step();
    }
    let n = r.karaoke.run.as_ref().unwrap().n;
    k(&mut r, HOST, json!({"op": "finish"})).unwrap();
    for a in [1, 2, 4] {
        k(&mut r, a, json!({"op": "vote", "run": n, "stars": 5})).unwrap();
    }
    for _ in 0..KARAOKE_VOTE_TICKS + 2 {
        r.step();
    }
    let got = points(&r, 3);
    assert!(got > 0, "the vote gives points");
    let l = lines(&r);
    assert_eq!(l.len(), 1, "{l:?}");
    assert_eq!((l[0].kind.as_str(), l[0].detail.as_str(), l[0].by.as_str(), l[0].delta, l[0].name.as_str()), ("karaoke", "Jingle", "3", got, "guest3"));
    consistent(&r);
}

#[test]
fn ledger_reset_is_booked_for_everybody_with_points_here_or_away() {
    let mut r = room();
    quest(&mut r, HOST, json!({"do": "score", "actor": 1, "delta": 7})).unwrap();
    quest(&mut r, HOST, json!({"do": "score", "actor": 2, "delta": 3})).unwrap();
    r.leave(2).unwrap();
    quest(&mut r, HOST, json!({"do": "scores_reset"})).unwrap();
    let l: Vec<LedgerEntry> = lines(&r).into_iter().skip(2).collect();
    assert_eq!(l.len(), 2, "{l:?}");
    assert!(l.iter().all(|e| e.kind == "reset" && e.total == 0 && e.by == "Anna" && e.detail == "scores"));
    assert_eq!(l.iter().map(|e| e.delta).sum::<i32>(), -10);
    // The evening's «Сброс» keeps the points: nothing is booked.
    let n = r.ledger.len();
    quest(&mut r, HOST, json!({"do": "score", "actor": 1, "delta": 2})).unwrap();
    quest(&mut r, HOST, json!({"do": "reset"})).unwrap();
    assert_eq!(r.ledger.len(), n + 1);
    consistent(&r);
}

#[test]
fn ledger_is_bounded_and_a_snapshot_carries_only_the_tail() {
    let mut r = room();
    for i in 0..LEDGER_CAP + 50 {
        quest(&mut r, HOST, json!({"do": "score_set", "actor": 1, "points": (i % 2) as i32 + 1})).unwrap();
    }
    assert_eq!(r.ledger.len(), LEDGER_CAP);
    assert_eq!(r.ledger.seq(), (LEDGER_CAP + 50) as u64);
    assert_eq!(r.ledger.entries().next().unwrap().seq, 51, "the oldest go");
    let s = r.snapshot();
    assert!(s["implemented"].as_array().unwrap().contains(&json!("ledger")));
    let tail = s["ledger"]["tail"].as_array().unwrap();
    assert_eq!(tail.len(), LEDGER_TAIL);
    assert_eq!(tail.last().unwrap()[0], json!(LEDGER_CAP + 50));
    assert_eq!((s["ledger"]["seq"].as_u64(), s["ledger"]["first"].as_u64()), (Some((LEDGER_CAP + 50) as u64), Some(51)));
    assert!(s["ledger"]["page"].is_null());
    assert!(serde_json::to_vec(&s["ledger"]).unwrap().len() < 4096, "the tail stays small");
}

#[test]
fn ledger_page_the_host_anybody_a_guest_only_their_own() {
    let mut r = room();
    for i in 0..70 {
        quest(&mut r, HOST, json!({"do": "score", "actor": 1 + (i % 2), "delta": 1})).unwrap();
    }
    // The host: everybody's, newest first, a page at a time.
    quest(&mut r, HOST, json!({"do": "ledger"})).unwrap();
    let page = r.snapshot()["ledger"]["page"].clone();
    assert_eq!((page["for"].as_i64(), page["rows"].as_array().unwrap().len(), page["more"].as_bool()), (Some(HOST as i64), LEDGER_PAGE, Some(true)));
    assert_eq!(page["rows"][0][0], json!(70));
    quest(&mut r, HOST, json!({"do": "ledger", "before": 11, "name": "guest2"})).unwrap();
    let page = r.snapshot()["ledger"]["page"].clone();
    let rows = page["rows"].as_array().unwrap();
    assert_eq!(rows.len(), 5);
    assert!(rows.iter().all(|row| row[4] == "guest2" && row[0].as_u64().unwrap() < 11));
    // A guest: their own only, whatever they ask for.
    assert_eq!(quest(&mut r, 1, json!({"do": "ledger", "name": "guest2"})).unwrap_err(), "ledger_own_only");
    quest(&mut r, 1, json!({"do": "ledger"})).unwrap();
    let page = r.snapshot()["ledger"]["page"].clone();
    assert_eq!((page["for"].as_i64(), page["name"].as_str()), (Some(1), Some("guest1")));
    assert!(page["rows"].as_array().unwrap().iter().all(|row| row[4] == "guest1"));
    assert_eq!(page["rows"].as_array().unwrap().len(), 35);
    // The page goes out of the snapshot after a while.
    for _ in 0..crate::ticks(9.) {
        r.step();
    }
    assert!(r.snapshot()["ledger"]["page"].is_null());
}

#[test]
fn bridge_replies_are_private_and_conditional_samples_track_changes() {
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = room();
    for actor in 1..=2 {
        quest(&mut r, HOST, json!({"do":"score","actor":actor,"delta":actor})).unwrap();
    }
    e.rooms.insert("ledger".into(), r);
    let mut call = |command: Value| -> Value {
        let request = json!({"id":1, "v":crate::PROTOCOL, "command":command});
        serde_json::from_slice(&e.reply(&serde_json::to_vec(&request).unwrap(), 1_000_000)).unwrap()
    };
    let snapshot = json!({"op":"snapshot","room":"ledger"});
    let first = call(snapshot.clone());
    let data = &first["data"];
    let mut check = snapshot.clone();
    check["known"] = json!([data["epoch"], data["tick"], data["revision"]]);
    assert_eq!(call(check.clone())["data"], json!({"unchanged":true}));
    let mut stale = check.clone();
    stale["known"][0] = json!(data["epoch"].as_u64().unwrap() + 1);
    assert!(call(stale)["data"]["players"].is_array());
    let mut request = json!({"op":"action", "room":"ledger", "actor":1, "direct":true,
                            "action":{"action":"quest","command":{"do":"ledger"}}});
    // Two requests arrive within one tick, without an intervening broadcast.
    let one = call(request.clone());
    request["actor"] = json!(2);
    let two = call(request.clone());
    for (actor, reply) in [(1, one), (2, two)] {
        let page = &reply["data"]["ledger"]["page"];
        assert_eq!(page["for"], actor);
        assert_eq!(page["rows"].as_array().unwrap().len(), 1);
        assert_eq!(page["rows"][0][4], format!("guest{actor}"));
    }
    assert!(call(snapshot.clone())["data"]["ledger"]["page"].is_null());
    request["action"]["command"]["name"] = json!("guest1");
    assert_eq!(call(request.clone())["error"], "ledger_own_only");
    request["action"] = json!({"action":"colors","colors":"AB05"});
    let ack = call(request.clone());
    assert_eq!(ack["data"]["player"], json!({"actor":2,"colors":"ab05"}));
    let changed = call(check);
    assert!(changed["data"]["players"].as_array().unwrap().iter()
        .any(|p| p["actor"] == 2 && p["colors"] == "ab05"));
    request["action"]["colors"] = json!("bad");
    let refused = call(request.clone());
    assert_eq!(refused["error"], "invalid_colors");
    assert!(refused.get("data").is_none());
    request.as_object_mut().unwrap().remove("direct");
    request["action"] = json!({"action":"quest","command":{"do":"ledger"}});
    assert!(call(request)["data"].get("ledger").is_none());
    assert_eq!(call(snapshot)["data"]["ledger"]["page"]["for"], 2);
}

/// The checkpoint as an older world writes and reads it: SavedRoom without any ledger (the struct denies unknown
/// fields), so the side file is the only place the history may live.
#[test]
fn ledger_side_file_round_trips_and_the_checkpoint_stays_the_old_format() {
    let dir = std::env::temp_dir().join(format!("red-ledger-test-{}", std::process::id()));
    let _ = fs_remove(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    let state = dir.join("worlds.json");
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = room();
    quest(&mut r, HOST, json!({"do": "score", "actor": 1, "delta": 5})).unwrap();
    quest(&mut r, HOST, json!({"do": "score", "actor": 2, "delta": 8})).unwrap();
    e.rooms.insert("ledger".into(), r);
    e.save(&state).unwrap();
    // New save → what an older world reads: the checkpoint has no ledger anywhere and parses strictly.
    let text = std::fs::read_to_string(&state).unwrap();
    assert!(!text.contains("ledger\":{") && !text.contains("\"seq\""), "no ledger in the checkpoint");
    #[derive(Deserialize)]
    #[serde(deny_unknown_fields)]
    #[allow(dead_code)]
    struct OldStore {
        schema: u16,
        map_sha256: String,
        rooms: Vec<SavedRoom>,
    }
    let old: OldStore = serde_json::from_str(&text).expect("an older world's strict reader takes it");
    assert_eq!(old.rooms.len(), 1);
    let side = read_ledger(&ledger_path(&state));
    assert_eq!(side.rooms["ledger"].entries.len(), 2);
    // ... and back: the new world has the same history, nothing added.
    let mut back = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    back.load(&state).unwrap();
    let l: Vec<LedgerEntry> = back.rooms["ledger"].ledger.entries().cloned().collect();
    assert_eq!(l, side.rooms["ledger"].entries, "the same lines after a restart");
    assert_eq!(back.rooms["ledger"].ledger.seq(), 2);
    // An older world's checkpoint (no side file): the new world loads it; the history starts with one `restore` line
    // a person, so each person's last line still says their points.
    std::fs::remove_file(ledger_path(&state)).unwrap();
    let mut fresh = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    fresh.load(&state).unwrap();
    let l: Vec<LedgerEntry> = fresh.rooms["ledger"].ledger.entries().cloned().collect();
    assert_eq!(l.len(), 2);
    assert!(l.iter().all(|e| e.kind == "restore" && e.delta == e.total));
    assert_eq!(l.iter().map(|e| e.total).sum::<i32>(), 13);
    // ... and they reach the side file at the first save, so a restart books nothing more.
    fresh.save(&state).unwrap();
    assert_eq!(read_ledger(&ledger_path(&state)).rooms["ledger"].entries.len(), 2);
    let mut twice = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    twice.load(&state).unwrap();
    assert_eq!(twice.rooms["ledger"].ledger.len(), 2, "no second restore");
    std::fs::remove_file(ledger_path(&state)).unwrap();
    // A checkpoint with no points and no side file: an empty ledger.
    let mut empty = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    empty.rooms.insert("ledger".into(), room());
    let state2 = dir.join("w2.json");
    empty.save(&state2).unwrap();
    std::fs::remove_file(ledger_path(&state2)).ok();
    let mut again = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    again.load(&state2).unwrap();
    assert_eq!(again.rooms["ledger"].ledger.len(), 0);
    // A broken side file never stops the world: no history, the points still restored.
    std::fs::write(ledger_path(&state), b"{not json").unwrap();
    let mut broken = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    broken.load(&state).unwrap();
    assert_eq!(broken.rooms["ledger"].ledger.len(), 2);
    let _ = fs_remove(&dir);
}
fn fs_remove(dir: &std::path::Path) -> std::io::Result<()> {
    std::fs::remove_dir_all(dir)
}

#[test]
fn ledger_survives_a_whole_room_reset_and_books_it() {
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = room();
    quest(&mut r, HOST, json!({"do": "score", "actor": 1, "delta": 4})).unwrap();
    e.rooms.insert("ledger".into(), r);
    let req: crate::engine::Request = serde_json::from_value(json!({"v": 1, "id": 1, "command": {"op": "reset", "room": "ledger"}})).unwrap();
    let _ = e.handle(req);
    let l: Vec<LedgerEntry> = e.rooms["ledger"].ledger.entries().cloned().collect();
    assert_eq!(l.len(), 2, "{l:?}");
    assert_eq!((l[1].kind.as_str(), l[1].delta, l[1].total, l[1].detail.as_str()), ("reset", -4, 0, "room_reset"));
}
