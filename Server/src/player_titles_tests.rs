//! A player's title written by the host (player_titles.rs): only the host; what is let through; how long and how often;
//! kept over a rejoin, a restart, both resets and an older world's save; two people of one name.
use super::*;
use crate::engine::{Engine, ledger_path, read_ledger};

const HOST: i32 = 9;

fn map() -> Arc<Map> {
    Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap())
}
fn room() -> Room {
    let mut r = Room::new("titles".into(), map(), 7).unwrap();
    r.open = true;
    for a in 1..=4 {
        r.join(a, format!("guest{a}")).unwrap();
    }
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    r
}
fn command(r: &mut Room, actor: i32, v: Value) -> Result<()> {
    let command: QuestCommand = serde_json::from_value(v).unwrap();
    r.action(actor, Action::Quest { command })
}
/// A press past the rate window, with a number of its own.
fn give(r: &mut Room, actor: i32, to: i32, text: &str, colour: u8) -> Result<()> {
    r.tick += crate::ticks(TITLE_WINDOW);
    let press = r.tick as u32;
    command(r, actor, json!({"do":"title","actor":to,"text":text,"colour":colour,"press":press}))
}
fn shown(r: &Room) -> Value {
    r.snapshot()["stage_roles"]["titles"].clone()
}

#[test]
fn only_a_host_and_the_host_too_may_have_one() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("player_titles")));
    assert_eq!(shown(&r), json!([]));
    for role in [StageRole::Guest, StageRole::Dj, StageRole::Operator, StageRole::Jury] {
        r.set_role(1, role).unwrap();
        for who in [1, 2] {
            assert_eq!(give(&mut r, 1, who, "Король", 0).unwrap_err().to_string(), "host_required");
        }
    }
    give(&mut r, HOST, 2, "Королева льда", 3).unwrap();
    give(&mut r, HOST, HOST, "Хозяйка", 0).unwrap();
    assert_eq!(shown(&r), json!([[2, "guest2", "Королева льда", 3], [HOST, "Anna", "Хозяйка", 0]]));
    let notes = r.snapshot()["title_notes"].clone();
    assert_eq!(notes.as_array().unwrap().iter().map(|n| n["actor"].as_i64().unwrap()).collect::<Vec<_>>(), [HOST as i64], "the earlier note is over");
    r.tick += crate::ticks(TITLE_NOTE);
    assert_eq!(r.snapshot()["title_notes"], json!([]));
    assert_eq!(give(&mut r, HOST, 77, "Никто", 0).unwrap_err().to_string(), "target_not_joined");
    assert!(serde_json::from_value::<QuestCommand>(json!({"do":"title","actor":2,"text":"a","press":1,"x":1})).is_err(), "unknown keys refused");
}

#[test]
fn a_change_is_noted_with_the_host_and_moves_no_points() {
    let mut r = room();
    r.points_book(2, |p| p + 7, PointSource::new("host", "+", "Anna")).unwrap();
    give(&mut r, HOST, 2, "Снежный барс", 4).unwrap();
    let note = r.snapshot()["title_notes"][0].clone();
    assert_eq!((note["actor"].as_i64(), note["from"].as_str(), note["title"].as_str(), note["colour"].as_i64()), (Some(2), Some("Anna"), Some("Снежный барс"), Some(4)));
    give(&mut r, HOST, 2, "", 0).unwrap();
    assert_eq!(shown(&r), json!([]));
    let lines: Vec<_> = r.ledger.entries().filter(|e| e.kind == "title").map(|e| (e.name.clone(), e.delta, e.total, e.detail.clone(), e.by.clone())).collect();
    assert_eq!(lines, [("guest2".into(), 0, 7, "Снежный барс #4".into(), "Anna".into()), ("guest2".into(), 0, 7, String::new(), "Anna".into())]);
    assert_eq!(r.quest.scores[&2].points, 7);
    // The same again changes nothing and books nothing.
    let seq = r.ledger.seq();
    give(&mut r, HOST, 2, "", 0).unwrap();
    assert_eq!(r.ledger.seq(), seq);
}

#[test]
fn the_text_is_cleaned() {
    for (raw, clean) in [
        ("  Король   зимы \n", "Король зимы"),
        ("<color=red>Red</color>", "color=redRed/color"),
        ("a\u{202e}b\u{200f}c\u{2066}d\u{feff}e", "abcde"),
        ("a\u{0}b\u{7}c\\n", "abcn"),
        ("line\r\ntwo\ttabs", "line two tabs"),
        ("З\u{336}а\u{336}л", "Зал"),
        ("\u{0438}\u{306}од е\u{308}ж", "йод ёж"),
        ("Їжак «№1» — ★ ♥ it's 100%!", "Їжак «№1» — ★ ♥ it's 100%!"),
        ("👑 King ✦", "King"),
        ("Ångström", "Ångström"),
    ] {
        assert_eq!(title_clean(raw), clean, "{raw:?}");
        assert_eq!(title_clean(clean), clean, "cleaning twice changes nothing");
    }
    let mut r = room();
    assert_eq!(give(&mut r, HOST, 2, "👑👑", 0).unwrap_err().to_string(), "invalid_title", "nothing left of it is no clearing");
    assert_eq!(give(&mut r, HOST, 2, &"я".repeat(TITLE_MOST + 1), 0).unwrap_err().to_string(), "title_too_long");
    assert_eq!(give(&mut r, HOST, 2, &" ".repeat(TITLE_RAW_MOST + 1), 0).unwrap_err().to_string(), "invalid_title");
    assert_eq!(give(&mut r, HOST, 2, "ок", TITLE_COLOURS).unwrap_err().to_string(), "invalid_title");
    assert_eq!(shown(&r), json!([]));
    give(&mut r, HOST, 2, &"я".repeat(TITLE_MOST), 5).unwrap();
    assert_eq!(shown(&r)[0][2].as_str().unwrap().chars().count(), TITLE_MOST);
}

#[test]
fn a_host_changes_so_many_in_ten_seconds() {
    let mut r = room();
    let mut press = 0;
    let mut now = |r: &mut Room, text: &str| {
        press += 1;
        command(r, HOST, json!({"do":"title","actor":2,"text":text,"press":press}))
    };
    for i in 0..TITLE_PRESSES {
        now(&mut r, &format!("t{i}")).unwrap();
    }
    assert_eq!(now(&mut r, "more").unwrap_err().to_string(), "title_too_fast");
    // A press served already is no new one.
    command(&mut r, HOST, json!({"do":"title","actor":2,"text":"again","press":3})).unwrap();
    assert_eq!(shown(&r)[0][2], format!("t{}", TITLE_PRESSES - 1));
    r.tick += crate::ticks(TITLE_WINDOW);
    now(&mut r, "more").unwrap();
    assert_eq!(shown(&r)[0][2], "more");
}

#[test]
fn it_waits_for_its_owner_and_no_reset_takes_it() {
    let mut r = room();
    give(&mut r, HOST, 2, "Снегирь", 1).unwrap();
    r.leave(2).unwrap();
    assert_eq!(shown(&r), json!([]), "away and on no board");
    r.join(12, "somebody".into()).unwrap();
    r.join(2, "other".into()).unwrap();
    assert_eq!(shown(&r), json!([]), "a connection number is nobody's");
    r.join(20, "guest2".into()).unwrap();
    assert_eq!(shown(&r), json!([[20, "guest2", "Снегирь", 1]]));
    command(&mut r, HOST, json!({"do":"reset"})).unwrap();
    command(&mut r, HOST, json!({"do":"scores_reset"})).ok();
    assert_eq!(shown(&r), json!([[20, "guest2", "Снегирь", 1]]), "a reset of the evening keeps it");
    // Somebody away who still stands on the score board keeps the title there.
    r.points_book(20, |_| 5, PointSource::new("host", "+", "Anna")).unwrap();
    r.leave(20).unwrap();
    assert_eq!(shown(&r), json!([[0, "guest2", "Снегирь", 1]]));
}

#[test]
fn two_people_of_one_name_each_have_their_own() {
    let mut r = room();
    r.join(21, "Маша".into()).unwrap();
    r.join(22, "Маша".into()).unwrap();
    give(&mut r, HOST, 21, "Первая", 0).unwrap();
    assert_eq!(shown(&r), json!([[21, "Маша", "Первая", 0]]), "not the other one's too");
    give(&mut r, HOST, 22, "Вторая", 2).unwrap();
    r.leave(22).unwrap();
    r.leave(21).unwrap();
    // As with the coins: the first back under the name has the one that waited longest.
    r.join(23, "Маша".into()).unwrap();
    assert_eq!(shown(&r), json!([[23, "Маша", "Вторая", 2]]));
    r.join(24, "Маша".into()).unwrap();
    assert_eq!(shown(&r), json!([[23, "Маша", "Вторая", 2], [24, "Маша", "Первая", 0]]));
}

fn folder(name: &str) -> std::path::PathBuf {
    let dir = std::env::temp_dir().join(format!("red-titles-{name}-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    dir
}

#[test]
fn a_restart_keeps_them_and_so_does_an_older_worlds_save() {
    let dir = folder("restart");
    let path = dir.join("worlds.json");
    let fresh = || Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut e = fresh();
    e.rooms.insert("titles".into(), room());
    {
        let r = e.rooms.get_mut("titles").unwrap();
        give(r, HOST, 2, "Снегирь #2", 0).unwrap();
        give(r, HOST, 3, "Was", 1).unwrap();
        give(r, HOST, 3, "", 0).unwrap();
        give(r, HOST, HOST, "Хозяйка", 5).unwrap();
        r.leave(2).unwrap();
    }
    e.save(&path).unwrap();
    // The checkpoint itself has nothing an older world would refuse.
    assert!(!std::fs::read_to_string(&path).unwrap().contains("Снегирь"));
    let back = |path: &std::path::Path| {
        let mut e = fresh();
        e.load(path).unwrap();
        let r = e.rooms.get_mut("titles").unwrap();
        r.join(31, "guest2".into()).unwrap();
        r.join(32, "guest3".into()).unwrap();
        r.join(33, "Anna".into()).unwrap();
        assert_eq!(shown(r), json!([[31, "guest2", "Снегирь #2", 0], [33, "Anna", "Хозяйка", 5]]));
        assert!(!r.ledger.entries().any(|e| e.kind == "restore"), "a title moves nobody's points");
    };
    back(&path);
    // An older world reads the ledger without the field and writes it so; the lines still tell.
    let side = ledger_path(&path);
    let mut file = read_ledger(&side);
    assert!(file.rooms["titles"].titles.is_some());
    file.rooms.get_mut("titles").unwrap().titles = None;
    std::fs::write(&side, serde_json::to_vec(&file).unwrap()).unwrap();
    back(&path);
    // Without the side file there are none, and nothing else is wrong.
    std::fs::remove_file(&side).unwrap();
    let mut e = fresh();
    e.load(&path).unwrap();
    std::fs::remove_dir_all(dir).unwrap();
}

#[test]
fn a_whole_room_reset_keeps_them() {
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    e.rooms.insert("titles".into(), room());
    give(e.rooms.get_mut("titles").unwrap(), HOST, 2, "Снегирь", 0).unwrap();
    let ask = serde_json::from_value(json!({"v":crate::world::PROTOCOL,"id":1,"command":{"op":"reset","room":"titles"}})).unwrap();
    assert_eq!(e.handle(ask)["ok"], true);
    let r = e.rooms.get_mut("titles").unwrap();
    r.join(2, "guest2".into()).unwrap();
    assert_eq!(shown(r), json!([[2, "guest2", "Снегирь", 0]]));
}

/// `RED_TITLES_SAVE=<a scratch copy of worlds.json, its side files beside it>`: a real save read, titled, saved, read.
#[test]
fn a_real_save_takes_titles_and_keeps_the_rest() {
    let Some(path) = std::env::var_os("RED_TITLES_SAVE").map(std::path::PathBuf::from) else { return };
    let load = || {
        let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        e.load(&path).unwrap();
        e
    };
    let mut e = load();
    let name = e.rooms.keys().next().unwrap().clone();
    let before = read_ledger(&ledger_path(&path)).rooms.remove(&name).unwrap_or_default().entries;
    let r = e.rooms.get_mut(&name).unwrap();
    r.open = true;
    r.join(1, "Title host".into()).unwrap();
    r.set_role(1, StageRole::Host).unwrap();
    give(r, 1, 1, "Проверка", 2).unwrap();
    r.leave(1).unwrap();
    e.save(&path).unwrap();
    let mut e = load();
    let r = e.rooms.get_mut(&name).unwrap();
    r.join(5, "Title host".into()).unwrap();
    assert_eq!(shown(r)[0], json!([5, "Title host", "Проверка", 2]));
    let after = read_ledger(&ledger_path(&path)).rooms.remove(&name).unwrap().entries;
    assert_eq!(after[..before.len()], before[..]);
    eprintln!("room {name}: {} lines before, {} after", before.len(), after.len());
}

/// `RED_TITLES_BACK=<the same copy after the installed older world has run on it>`: the titles are told by the lines.
#[test]
fn a_save_the_older_world_wrote_still_tells_them() {
    let Some(path) = std::env::var_os("RED_TITLES_BACK").map(std::path::PathBuf::from) else { return };
    assert!(read_ledger(&ledger_path(&path)).rooms.values().all(|r| r.titles.is_none()), "the older world has written it");
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    e.load(&path).unwrap();
    let r = e.rooms.values_mut().next().unwrap();
    r.open = true;
    r.join(5, "Title host".into()).unwrap();
    assert_eq!(shown(r)[0], json!([5, "Title host", "Проверка", 2]));
    eprintln!("back: {}, {} restore lines of today", shown(r), r.ledger.entries().filter(|e| e.kind == "restore" && e.name == "Title host").count());
}
