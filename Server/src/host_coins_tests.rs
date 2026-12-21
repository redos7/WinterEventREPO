//! (2.34) Coins by the host's hand (host_coins.rs): only the host; per-press limits; never below 0; one ledger line a
//! recipient with the host's name; a note for the recipients; presses rate limited and served once; kept across a
//! restart in the old checkpoint format.
use super::*;
use crate::engine::{Engine, ledger_path, read_ledger};

const HOST: i32 = 9;

fn map() -> Arc<Map> {
    Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap())
}
fn room() -> Room {
    let mut r = Room::new("coins".into(), map(), 7).unwrap();
    r.open = true;
    for a in 1..=4 {
        r.join(a, format!("guest{a}")).unwrap();
    }
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    r
}
fn coins(r: &mut Room, actor: i32, v: Value) -> Result<()> {
    let command: QuestCommand = serde_json::from_value(v).unwrap();
    r.action(actor, Action::Quest { command })
}
fn give(r: &mut Room, actor: i32, to: i32, delta: i32, press: u32) -> Result<()> {
    coins(r, actor, json!({"do":"coins","delta":delta,"to":"player","actor":to,"press":press}))
}
/// Past the rate window, so the next press is not refused as too fast.
fn wait(r: &mut Room, seconds: f64) {
    r.tick += crate::ticks(seconds);
}
fn wallet(r: &Room, actor: i32) -> u64 {
    r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap()["tokens"].as_u64().unwrap()
}
fn coin_lines(r: &Room) -> Vec<LedgerEntry> {
    r.ledger.entries().filter(|e| e.kind == "coins").cloned().collect()
}

#[test]
fn the_host_gives_and_takes_back_coins_never_below_zero() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("host_coins")));
    assert_eq!(wallet(&r, 2), 3, "three at the door");
    give(&mut r, HOST, 2, 5, 1).unwrap();
    assert_eq!(wallet(&r, 2), 8);
    give(&mut r, HOST, 2, -1, 2).unwrap();
    assert_eq!(wallet(&r, 2), 7);
    // More than one has: takes what there is, to 0, no further.
    give(&mut r, HOST, 2, -10, 3).unwrap();
    assert_eq!(wallet(&r, 2), 0);
    assert_eq!(give(&mut r, HOST, 2, -1, 4).unwrap_err().to_string(), "coins_none");
    assert_eq!(wallet(&r, 2), 0);
    // And it can be bought with again after a gift.
    give(&mut r, HOST, 2, 1, 5).unwrap();
    assert_eq!(wallet(&r, 2), 1);
    r.token_spend(2).unwrap();
    assert_eq!(wallet(&r, 2), 0);
    // Points are untouched.
    assert_eq!(r.quest.scores[&2].points, 0);
}

#[test]
fn only_the_host_and_within_the_limits() {
    let mut r = room();
    assert_eq!(give(&mut r, 1, 2, 5, 1).unwrap_err().to_string(), "host_required", "a guest gives nobody coins");
    assert_eq!(give(&mut r, 1, 1, 5, 2).unwrap_err().to_string(), "host_required", "nor themself");
    r.set_role(1, StageRole::Dj).unwrap();
    assert_eq!(give(&mut r, 1, 2, 5, 3).unwrap_err().to_string(), "host_required", "nor the DJ");
    assert_eq!(give(&mut r, HOST, 2, 0, 4).unwrap_err().to_string(), "invalid_coins");
    assert_eq!(give(&mut r, HOST, 2, 101, 5).unwrap_err().to_string(), "invalid_coins");
    assert_eq!(give(&mut r, HOST, 2, -101, 6).unwrap_err().to_string(), "invalid_coins");
    give(&mut r, HOST, 2, 100, 7).unwrap();
    assert_eq!(give(&mut r, HOST, 77, 1, 8).unwrap_err().to_string(), "target_not_joined");
    assert!(coins(&mut r, HOST, json!({"do":"coins","delta":11,"to":"all","press":9})).is_err(), "everybody: 10 each at most");
    assert!(coins(&mut r, HOST, json!({"do":"coins","delta":1,"to":"team","press":10})).is_err());
    assert_eq!(wallet(&r, 2), 103);
    // The wallet stops at COINS_WALLET_MOST.
    for p in 0..9 {
        wait(&mut r, 1.0);
        let _ = give(&mut r, HOST, 3, 100, 100 + p);
    }
    wait(&mut r, 11.0);
    let _ = give(&mut r, HOST, 3, 100, 200);
    assert_eq!(wallet(&r, 3), COINS_WALLET_MOST as u64);
    assert_eq!(give(&mut r, HOST, 3, 1, 201).unwrap_err().to_string(), "coins_wallet_full");
}

#[test]
fn a_press_is_served_once_and_presses_are_rate_limited() {
    let mut r = room();
    give(&mut r, HOST, 1, 5, 42).unwrap();
    give(&mut r, HOST, 1, 5, 42).unwrap();
    assert_eq!(wallet(&r, 1), 8, "the same press twice gives once");
    for p in 1..COINS_PRESSES as u32 {
        give(&mut r, HOST, 1, 1, 100 + p).unwrap();
    }
    assert_eq!(give(&mut r, HOST, 1, 1, 999).unwrap_err().to_string(), "coins_too_fast", "a stuck key floods nothing");
    assert_eq!(wallet(&r, 1), 8 + COINS_PRESSES as u64 - 1);
    wait(&mut r, 10.5);
    give(&mut r, HOST, 1, 1, 999).unwrap();
    // To everybody: once every few seconds.
    coins(&mut r, HOST, json!({"do":"coins","delta":2,"to":"all","press":1000})).unwrap();
    assert_eq!(coins(&mut r, HOST, json!({"do":"coins","delta":2,"to":"all","press":1001})).unwrap_err().to_string(), "coins_too_fast");
    wait(&mut r, 3.5);
    coins(&mut r, HOST, json!({"do":"coins","delta":2,"to":"all","press":1002})).unwrap();
}

#[test]
fn everybody_in_the_hall_but_the_host_and_one_note_a_press() {
    let mut r = room();
    give(&mut r, HOST, 4, -3, 1).unwrap();
    wait(&mut r, 3.5);
    coins(&mut r, HOST, json!({"do":"coins","delta":-1,"to":"all","press":2})).unwrap();
    assert_eq!((1..=4).map(|a| wallet(&r, a)).collect::<Vec<_>>(), vec![2, 2, 2, 0], "an empty wallet stays at 0");
    wait(&mut r, 3.5);
    coins(&mut r, HOST, json!({"do":"coins","delta":5,"to":"all","press":3})).unwrap();
    assert_eq!((1..=4).map(|a| wallet(&r, a)).collect::<Vec<_>>(), vec![7, 7, 7, 5]);
    assert_eq!(wallet(&r, HOST), 3, "the host gives, not to themself");
    let s = r.snapshot();
    let notes = s["quest"]["coin_gifts"].as_array().unwrap();
    let last = notes.last().unwrap();
    assert_eq!((last["by"].as_i64(), last["from"].as_str(), last["delta"].as_i64(), last["all"].as_bool()), (Some(HOST as i64), Some("Anna"), Some(5), Some(true)));
    assert_eq!(last["given"].as_array().unwrap().len(), 4);
    // The take from everybody moved 1 from three wallets, nothing from the empty one.
    let take = &notes[notes.len() - 2];
    assert_eq!(take["given"], json!([[1, -1], [2, -1], [3, -1]]));
    // Notes go after a while.
    wait(&mut r, 9.0);
    assert!(r.snapshot()["quest"]["coin_gifts"].as_array().unwrap().is_empty());
}

#[test]
fn each_change_books_a_coins_line_with_the_hosts_name_and_points_stay_consistent() {
    let mut r = room();
    coins(&mut r, HOST, json!({"do":"score","actor":2,"delta":4})).unwrap();
    give(&mut r, HOST, 2, 5, 1).unwrap();
    give(&mut r, HOST, 2, -2, 2).unwrap();
    give(&mut r, HOST, 3, -10, 3).unwrap();
    let l = coin_lines(&r);
    assert_eq!(l.len(), 3, "{l:?}");
    assert_eq!((l[0].name.as_str(), l[0].delta, l[0].total, l[0].by.as_str(), l[0].detail.as_str()), ("guest2", 5, 8, "Anna", "+5"));
    assert_eq!((l[1].delta, l[1].total, l[1].detail.as_str()), (-2, 6, "-2"));
    assert_eq!((l[2].name.as_str(), l[2].delta, l[2].total, l[2].detail.as_str()), ("guest3", -3, 0, "-10"), "what moved, not what was pressed");
    // The snapshot's tail carries them like any line.
    let tail = r.snapshot()["ledger"]["tail"].as_array().unwrap().clone();
    assert!(tail.iter().any(|row| row[8] == "coins" && row[6] == 5 && row[10] == "Anna"));
    // A refused press books nothing.
    let before = r.ledger.len();
    let _ = give(&mut r, 1, 2, 5, 4);
    let _ = give(&mut r, HOST, 3, -1, 5);
    assert_eq!(r.ledger.len(), before);
    assert_eq!(r.quest.scores[&2].points, 4, "points untouched");
}

#[test]
fn given_coins_are_kept_by_name_across_a_reconnect_and_a_restart_in_the_old_format() {
    let dir = std::env::temp_dir().join(format!("red-hostcoins-test-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    let state = dir.join("worlds.json");
    let mut r = room();
    coins(&mut r, HOST, json!({"do":"score","actor":1,"delta":3})).unwrap();
    give(&mut r, HOST, 1, 10, 1).unwrap();
    give(&mut r, HOST, 2, -2, 2).unwrap();
    // A dropped connection: back under the same name, the wallet is back.
    r.leave(1).unwrap();
    r.join(11, "guest1".into()).unwrap();
    assert_eq!(wallet(&r, 11), 13);
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    e.rooms.insert("coins".into(), r);
    e.save(&state).unwrap();
    // The checkpoint keeps the old fields only: an older world's strict reader takes it.
    let text = std::fs::read_to_string(&state).unwrap();
    #[derive(Deserialize)]
    #[serde(deny_unknown_fields)]
    #[allow(dead_code)]
    struct OldStore {
        schema: u16,
        map_sha256: String,
        rooms: Vec<SavedRoom>,
    }
    let _: OldStore = serde_json::from_str(&text).expect("an older world reads it");
    assert_eq!(read_ledger(&ledger_path(&state)).rooms["coins"].entries.iter().filter(|e| e.kind == "coins").count(), 2);
    let mut back = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    back.load(&state).unwrap();
    let b = back.rooms.get_mut("coins").unwrap();
    // The coin lines come back as they were and book no `restore` line for the points.
    let lines: Vec<LedgerEntry> = b.ledger.entries().cloned().collect();
    assert!(lines.iter().all(|e| e.kind != "restore"), "{lines:?}");
    assert_eq!(lines.iter().filter(|e| e.kind == "coins").count(), 2);
    b.open = true;
    b.join(21, "guest1".into()).unwrap();
    b.join(22, "guest2".into()).unwrap();
    assert_eq!((wallet(b, 21), wallet(b, 22)), (13, 1));
    assert_eq!(b.quest.scores[&21].points, 3);
    let _ = std::fs::remove_dir_all(&dir);
}
