//! (2.32) The estate's hidden-route progress lives in a side file (`worlds.estate.json`): the main checkpoint stays what
//! the 2.31 world (0445035) parses with its strict Activities, the progress survives a restart, a 2.31 checkpoint (no
//! side file) loads with empty progress, and a checkpoint written by 081ebce (progress inline) still loads.
use super::*;
use crate::engine::{Engine, estate_path, read_estate};

/// 2.31's saved Activities and SavedRoom, verbatim field lists (both deny unknown fields there).
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
#[allow(dead_code)]
struct OldActivities {
    dim: bool,
    gifts: [i32; 4],
    festival: u8,
    post: [i32; 7],
    encore: [i32; 4],
    rail: [i32; 7],
    direction: i8,
    progress: f32,
    speed: f32,
    dwell_ticks: u16,
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
#[allow(dead_code)]
struct OldSavedRoom {
    room: String,
    open: bool,
    stamp: u8,
    tick: u64,
    #[serde(default)]
    activities: Option<OldActivities>,
    #[serde(default)]
    evening: Option<Value>,
    #[serde(default)]
    hall_lights: Option<Value>,
    #[serde(default)]
    gifts: Option<Value>,
    #[serde(default)]
    gift_slots: Option<Value>,
}
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
#[allow(dead_code)]
struct OldStore {
    schema: u16,
    map_sha256: String,
    rooms: Vec<OldSavedRoom>,
}

fn engine() -> Engine {
    Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap())
}
fn progressed() -> Room {
    let mut r = Room::new("estate".into(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 7).unwrap();
    r.open = true;
    r.step();
    r.tick = 5000;
    let code = crate::world::Orrery::code(r.map.orrery().expect("the map has the orrery").target);
    let a = &mut r.activities;
    a.valves = [Some(10), Some(11)];
    a.chart = code;
    a.star_open = Some(20);
    a.first_run = Some(20 + crate::ticks(9.) + 1);
    a.mini_run = Some(1000);
    a.night.step = 5;
    a.night.called = Some(1200);
    a.night.birds = 2;
    a.owl_sorted = 3;
    a.moon_points = true;
    r
}
#[test]
fn gifted_sparklers_beyond_what_a_save_holds_wait_in_the_side_file() {
    let dir = std::env::temp_dir().join(format!("red-spark-save-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    let state = dir.join("worlds.json");
    let mut r = progressed();
    r.join(1, "Host".into()).unwrap();
    r.set_role(1, crate::world::StageRole::Host).unwrap();
    r.join(2, "guest".into()).unwrap();
    r.join(3, "gone".into()).unwrap();
    let give = |r: &mut Room, kind: usize, press: u32| {
        r.tick += crate::ticks(1.5);
        r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"gift","kind":kind,"count":3,"to":"all","press":press}})).unwrap()).unwrap();
    };
    for press in 1..=5 { give(&mut r, 1, press); }
    r.leave(3).unwrap();
    let mut e = engine();
    e.rooms.insert("estate".into(), r);
    e.save(&state).unwrap();
    // The save is what a strict older world reads: three in the slots and six in the bag for each, no word more.
    let text = std::fs::read_to_string(&state).unwrap();
    let old: OldStore = serde_json::from_str(&text).expect("an older world's strict reader takes it");
    let gifts = old.rooms[0].gifts.clone().unwrap();
    for name in ["Host", "guest", "gone"] { assert_eq!(gifts[name], json!([0, 6, 0, 0])); }
    assert_eq!(read_estate(&estate_path(&state)).sparklers["estate"]["gone"], 6);
    let count = |r: &mut Room, actor: i32, name: &str| {
        r.join(actor, name.into()).unwrap();
        let s = r.snapshot();
        let bag = s["festive"]["bags"].as_array().unwrap().iter().find(|b| b["actor"] == actor).map_or(0, |b| b["counts"][1].as_u64().unwrap());
        (bag, s["festive"]["gift_slots"].as_array().unwrap().iter().filter(|g| g[0] == actor).count())
    };
    let mut back = engine();
    back.load(&state).unwrap();
    let r = back.rooms.get_mut("estate").unwrap();
    assert_eq!(count(r, 7, "guest"), (12, 3), "all fifteen are there again");
    assert_eq!(count(r, 8, "gone"), (12, 3));
    // Without the side file (an older world has written the save): what the save holds.
    std::fs::remove_file(estate_path(&state)).unwrap();
    let mut fresh = engine();
    fresh.load(&state).unwrap();
    assert_eq!(count(fresh.rooms.get_mut("estate").unwrap(), 7, "guest"), (6, 3));
    let _ = std::fs::remove_dir_all(&dir);
}
fn check(r: &Room) {
    let a = &r.activities;
    assert_eq!((a.night.birds, a.night.step, a.owl_sorted), (2, 5, 3));
    assert!(a.moon_points);
    assert_eq!((a.valves, a.star_open, a.mini_run), ([Some(10), Some(11)], Some(20), Some(1000)));
}

#[test]
fn estate_progress_lives_beside_a_checkpoint_the_2_31_world_reads() {
    let dir = std::env::temp_dir().join(format!("red-estate-test-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    std::fs::create_dir_all(&dir).unwrap();
    let state = dir.join("worlds.json");
    let mut e = engine();
    e.rooms.insert("estate".into(), progressed());
    e.save(&state).unwrap();
    // The main checkpoint parses with 2.31's strict types and carries none of the new fields.
    let text = std::fs::read_to_string(&state).unwrap();
    let old: OldStore = serde_json::from_str(&text).expect("the 2.31 world's strict reader takes the new checkpoint");
    assert_eq!(old.rooms.len(), 1);
    assert!(old.rooms[0].activities.is_some());
    for k in ["night", "owl_", "valves", "chart", "star_open", "moon_points", "mini_run", "first_run"] {
        assert!(!text.contains(&format!("\"{k}")), "{k} must not be in the checkpoint");
    }
    // The side file holds the progress; a restart restores it.
    assert_eq!(read_estate(&estate_path(&state)).rooms["estate"].owl_sorted, 3);
    let mut back = engine();
    back.load(&state).unwrap();
    check(&back.rooms["estate"]);
    // A 2.31 checkpoint (no side file): loads, progress empty.
    std::fs::remove_file(estate_path(&state)).unwrap();
    let mut fresh = engine();
    fresh.load(&state).unwrap();
    let a = &fresh.rooms["estate"].activities;
    assert_eq!((a.owl_sorted, a.chart, a.moon_points, a.first_run, a.night.step), (0, 0, false, None, 0));
    // A broken side file never stops the world.
    std::fs::write(estate_path(&state), b"{not json").unwrap();
    let mut broken = engine();
    broken.load(&state).unwrap();
    assert_eq!(broken.rooms["estate"].activities.owl_sorted, 0);
    // A side entry newer than its room (crash between renames, the other order) is dropped, the room still loads.
    let mut late = read_estate(&{
        let mut e = engine();
        e.rooms.insert("estate".into(), progressed());
        e.save(&state).unwrap();
        estate_path(&state)
    });
    late.rooms.get_mut("estate").unwrap().night.called = Some(u64::MAX / 2);
    std::fs::write(estate_path(&state), serde_json::to_vec(&late).unwrap()).unwrap();
    let mut skew = engine();
    skew.load(&state).unwrap();
    assert!(skew.rooms.contains_key("estate"));
    // A checkpoint written by 081ebce (progress inline in activities, no side file) still loads with its progress,
    // and the next save moves it out of the checkpoint.
    std::fs::remove_file(estate_path(&state)).unwrap();
    let mut v: Value = serde_json::from_str(&text).unwrap();
    let side = serde_json::to_value(progressed().activities.estate()).unwrap();
    let act = v["rooms"][0]["activities"].as_object_mut().unwrap();
    for (k, x) in side.as_object().unwrap() {
        act.insert(k.clone(), x.clone());
    }
    std::fs::write(&state, serde_json::to_vec(&v).unwrap()).unwrap();
    let mut inline = engine();
    inline.load(&state).unwrap();
    check(&inline.rooms["estate"]);
    inline.rooms.get_mut("estate").unwrap().step();
    inline.save(&state).unwrap();
    let again = std::fs::read_to_string(&state).unwrap();
    let _: OldStore = serde_json::from_str(&again).expect("rewritten in the 2.31 shape");
    let mut last = engine();
    last.load(&state).unwrap();
    check(&last.rooms["estate"]);
    let _ = std::fs::remove_dir_all(&dir);
}
