// The hall's lighting scenes (2.19): the host's choice, kept by the world for everybody and over a restart.
use red_native_world::engine::Engine;
use red_native_world::world::{Action, HallScene, Map, Room, SavedRoom, StageRole};
use serde_json::{Value, json};
use std::sync::Arc;

fn map() -> Map { Map::read(include_bytes!("../data/cabaret.json")).unwrap() }
fn room() -> Room {
    let mut r = Room::new("lights".into(), Arc::new(map()), 1).unwrap();
    r.open = true;
    for a in 1..=4 { r.join(a, format!("guest{a}")).unwrap(); }
    r.set_role(1, StageRole::Host).unwrap();
    r
}
fn scene(s: HallScene) -> Action { Action::HallLights { scene: Some(s), screen_auto: None, brightness: None, music: None } }
fn wait_a_second(r: &mut Room) { for _ in 0..red_native_world::TICK_HZ { r.step(); } }
const ALL: [(HallScene, &str); 6] = [
    (HallScene::Evening, "evening"), (HallScene::Concert, "concert"), (HallScene::Cinema, "cinema"),
    (HallScene::Dance, "dance"), (HallScene::SlowDance, "slow_dance"), (HallScene::FullLight, "full_light"),
];

#[test]
fn the_evening_light_until_the_host_says_otherwise() {
    let r = room();
    assert_eq!(r.snapshot()["hall_lights"], json!({"scene":"evening","screen_auto":false,"brightness":100}));
}

#[test]
fn the_host_and_the_dj_choose_the_scene_nobody_else() {
    let mut r = room();
    r.set_role(2, StageRole::Dj).unwrap();
    r.set_role(3, StageRole::Operator).unwrap();
    for actor in [3, 4] {
        assert_eq!(r.action(actor, scene(HallScene::Dance)).unwrap_err(), "host_required", "actor {actor}");
        assert_eq!(r.action(actor, Action::HallLights { scene: None, screen_auto: Some(true), brightness: None, music: None }).unwrap_err(), "host_required");
    }
    assert_eq!(r.action(9, scene(HallScene::Dance)).unwrap_err(), "not_joined");
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "evening");
    // 2.30: the DJ chooses the scene; the screen switch and the brightness stay the host's (also within one request).
    assert_eq!(r.action(2, Action::HallLights { scene: None, screen_auto: Some(true), brightness: None, music: None }).unwrap_err(), "host_required");
    assert_eq!(r.action(2, Action::HallLights { scene: None, screen_auto: None, brightness: Some(50), music: None }).unwrap_err(), "host_required");
    assert_eq!(r.action(2, Action::HallLights { scene: Some(HallScene::Dance), screen_auto: None, brightness: Some(50), music: None }).unwrap_err(), "host_required");
    assert_eq!(r.snapshot()["hall_lights"], json!({"scene":"evening","screen_auto":false,"brightness":100}));
    r.action(2, scene(HallScene::Dance)).unwrap();
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "dance");
    // Host and DJ share the one-a-second limit; after it the last one wins.
    assert_eq!(r.action(1, scene(HallScene::Concert)).unwrap_err(), "hall_lights_too_fast");
    wait_a_second(&mut r);
    r.action(1, scene(HallScene::Concert)).unwrap();
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "concert");
    // A host or a DJ made a guest again has no say.
    r.set_role(1, StageRole::Guest).unwrap();
    r.set_role(2, StageRole::Guest).unwrap();
    wait_a_second(&mut r);
    assert_eq!(r.action(1, scene(HallScene::Dance)).unwrap_err(), "host_required");
    assert_eq!(r.action(2, scene(HallScene::Dance)).unwrap_err(), "host_required");
    assert!(red_native_world::world::HALL_SCENE_ROLES.contains(&StageRole::Dj) && red_native_world::world::HALL_SCENE_ROLES.len() == 2);
}

#[test]
fn the_world_says_it_lets_the_dj_and_keeps_the_music_mode() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().iter().any(|v| v == "hall_lights_dj"));
    assert_eq!(r.snapshot()["hall_music"], "calm");
    r.set_role(2, StageRole::Dj).unwrap();
    r.set_role(3, StageRole::Operator).unwrap();
    let music = |m: &str| -> Action { serde_json::from_value(json!({"action":"hall_lights","music":m})).unwrap() };
    for actor in [3, 4] { assert_eq!(r.action(actor, music("off")).unwrap_err(), "host_required"); }
    assert!(serde_json::from_value::<Action>(json!({"action":"hall_lights","music":"disco"})).is_err());
    // Only on its own: with a scene or the screen in the same request it is refused.
    assert_eq!(r.action(1, serde_json::from_value(json!({"action":"hall_lights","music":"off","scene":"dance"})).unwrap()).unwrap_err(), "invalid_hall_lights");
    let rev = r.snapshot()["revision"].as_u64().unwrap();
    r.action(2, music("lively")).unwrap();
    assert_eq!(r.snapshot()["hall_music"], "lively");
    assert!(r.snapshot()["revision"].as_u64().unwrap() > rev);
    assert_eq!(r.action(1, music("off")).unwrap_err(), "hall_lights_too_fast");
    // The mode's limit is its own: a scene can follow at once.
    r.action(2, scene(HallScene::Dance)).unwrap();
    wait_a_second(&mut r);
    r.action(1, music("off")).unwrap();
    assert_eq!(r.snapshot()["hall_music"], "off");
    // Not saved: the save is what a 2.29 world reads, and a restart is calm again.
    let saved = serde_json::to_value(r.saved()).unwrap();
    assert!(!saved.to_string().contains("hall_music") && !saved.to_string().contains("lively"), "{saved}");
    let back: SavedRoom = serde_json::from_value(saved).unwrap();
    assert_eq!(Room::restore(back, Arc::new(map()), 2).unwrap().snapshot()["hall_music"], "calm");
}

#[test]
fn every_scene_reaches_the_snapshot_and_bumps_the_revision() {
    let mut r = room();
    for (s, name) in ALL.iter().skip(1).chain(ALL.iter().take(1)) {
        let before = r.revision;
        r.action(1, scene(*s)).unwrap();
        assert_eq!(r.snapshot()["hall_lights"]["scene"], *name);
        assert_eq!(r.revision, before + 1, "{name} is news for every client");
        wait_a_second(&mut r);
    }
}

#[test]
fn one_change_a_second() {
    let mut r = room();
    r.action(1, scene(HallScene::Concert)).unwrap();
    for _ in 1..red_native_world::TICK_HZ { r.step(); }
    assert_eq!(r.action(1, scene(HallScene::Dance)).unwrap_err(), "hall_lights_too_fast");
    assert_eq!(r.action(1, Action::HallLights { scene: None, screen_auto: None, brightness: Some(50), music: None }).unwrap_err(), "hall_lights_too_fast");
    // Asking for what is already so is no change, and no refusal.
    let revision = r.revision;
    r.action(1, scene(HallScene::Concert)).unwrap();
    assert_eq!(r.revision, revision);
    r.step();
    r.action(1, scene(HallScene::Dance)).unwrap();
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "dance");
}

#[test]
fn brightness_and_the_screen_switch() {
    let mut r = room();
    assert_eq!(r.action(1, Action::HallLights { scene: None, screen_auto: None, brightness: Some(19), music: None }).unwrap_err(), "invalid_brightness");
    assert_eq!(r.action(1, Action::HallLights { scene: None, screen_auto: None, brightness: Some(101), music: None }).unwrap_err(), "invalid_brightness");
    assert_eq!(r.action(1, Action::HallLights { scene: None, screen_auto: None, brightness: None, music: None }).unwrap_err(), "invalid_hall_lights");
    r.action(1, Action::HallLights { scene: None, screen_auto: Some(true), brightness: Some(60), music: None }).unwrap();
    wait_a_second(&mut r);
    r.action(1, scene(HallScene::Concert)).unwrap();
    // A scene keeps the switch and the brightness.
    assert_eq!(r.snapshot()["hall_lights"], json!({"scene":"concert","screen_auto":true,"brightness":60}));
}

#[test]
fn late_arrivals_see_the_same_light() {
    let mut r = room();
    r.action(1, Action::HallLights { scene: Some(HallScene::SlowDance), screen_auto: Some(true), brightness: Some(70), music: None }).unwrap();
    for _ in 0..10 { r.step(); }
    r.join(7, "late".into()).unwrap();
    assert_eq!(r.snapshot()["hall_lights"], json!({"scene":"slow_dance","screen_auto":true,"brightness":70}));
    // The host leaving does not put the light back.
    r.leave(1).unwrap();
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "slow_dance");
}

#[test]
fn the_light_survives_a_restart() {
    let mut r = room();
    r.action(1, Action::HallLights { scene: Some(HallScene::Cinema), screen_auto: Some(true), brightness: Some(40), music: None }).unwrap();
    let text = serde_json::to_string(&r.saved()).unwrap();
    let back: SavedRoom = serde_json::from_str(&text).unwrap();
    let mut again = Room::restore(back, Arc::new(map()), 2).unwrap();
    assert_eq!(again.snapshot()["hall_lights"], json!({"scene":"cinema","screen_auto":true,"brightness":40}));
    // The rate limit is not carried over: the host may change it at once after a restart.
    again.open = true;
    again.join(1, "host".into()).unwrap();
    again.set_role(1, StageRole::Host).unwrap();
    again.action(1, scene(HallScene::Evening)).unwrap();
}

#[test]
fn an_unchanged_light_is_left_out_of_the_save() {
    // A save of an evening that never touched the light is the same as 2.18's, and a 2.18 save loads as the evening's light.
    let r = room();
    let saved: Value = serde_json::to_value(r.saved()).unwrap();
    assert!(saved.get("hall_lights").is_none(), "{saved}");
    let mut old = saved.clone();
    old.as_object_mut().unwrap().remove("hall_lights");
    let back: SavedRoom = serde_json::from_value(old).unwrap();
    assert_eq!(Room::restore(back, Arc::new(map()), 2).unwrap().snapshot()["hall_lights"]["scene"], "evening");
    // A save that says too little light is refused, as any other broken save.
    let mut broken = saved;
    broken["hall_lights"] = json!({"scene":"dance","brightness":5});
    let back: SavedRoom = serde_json::from_value(broken).unwrap();
    assert!(Room::restore(back, Arc::new(map()), 2).is_err());
}

#[test]
fn the_wire_and_the_disk() {
    let mut e = Engine::new(map());
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":3,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 524288)).unwrap()
    };
    call(json!({"op":"create","room":"r"}));
    call(json!({"op":"open","room":"r","open":true}));
    call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
    call(json!({"op":"join","room":"r","actor":2,"name":"b"}));
    let act = |actor: i32, a: Value| json!({"op":"action","room":"r","actor":actor,"action":a});
    assert_eq!(call(act(1, json!({"action":"hall_lights","scene":"dance"})))["error"], "host_required");
    call(json!({"op":"role","room":"r","actor":1,"role":"host"}));
    for bad in [json!({"action":"hall_lights","scene":"strobe"}), json!({"action":"hall_lights","scene":"dance","colour":"red"}), json!({"action":"hall_lights","brightness":300})] {
        assert_eq!(call(act(1, bad.clone()))["error"], "invalid_request", "{bad}");
    }
    // No tick passes between these: the evening is no change, the concert is one, the rest come too soon after it.
    for (i, (_, name)) in ALL.iter().enumerate() {
        let reply = call(act(1, json!({"action":"hall_lights","scene":name})));
        if i < 2 { assert!(reply["error"].is_null(), "{name}: {reply}"); } else { assert_eq!(reply["error"], "hall_lights_too_fast", "{name}"); }
    }
    assert_eq!(call(act(2, json!({"action":"hall_lights","screen_auto":true})))["error"], "host_required");
    assert_eq!(call(json!({"op":"snapshot","room":"r"}))["data"]["hall_lights"]["scene"], "concert");
    let dir = std::env::temp_dir().join(format!("hall-lights-{}", std::process::id()));
    std::fs::create_dir_all(&dir).unwrap();
    let path = dir.join("worlds.json");
    let mut e = Engine::new(map());
    let line = |c: Value| serde_json::to_vec(&json!({"v":1,"id":4,"command":c})).unwrap();
    for c in [json!({"op":"create","room":"r"}), json!({"op":"open","room":"r","open":true}), json!({"op":"join","room":"r","actor":1,"name":"a"}), json!({"op":"role","room":"r","actor":1,"role":"host"}),
        json!({"op":"action","room":"r","actor":1,"action":{"action":"hall_lights","scene":"slow_dance","brightness":80}})] {
        let reply: Value = serde_json::from_slice(&e.reply(&line(c), 524288)).unwrap();
        assert!(reply["error"].is_null(), "{reply}");
    }
    e.save(&path).unwrap();
    let mut again = Engine::new(map());
    again.load(&path).unwrap();
    let reply: Value = serde_json::from_slice(&again.reply(&line(json!({"op":"snapshot","room":"r"})), 1 << 20)).unwrap();
    assert_eq!(reply["data"]["hall_lights"], json!({"scene":"slow_dance","screen_auto":false,"brightness":80}));
    std::fs::remove_dir_all(&dir).ok();
}

// ---- 2.30.2: four more scenes (disco, club, romance, show)
const MORE: [(HallScene, &str, &str); 4] = [
    (HallScene::Disco, "disco", "dance"), (HallScene::Club, "club", "dance"),
    (HallScene::Romance, "romance", "slow_dance"), (HallScene::Show, "show", "concert"),
];
/// The hall light as a 2.30.1 world reads a save (its HallLights: six scenes, no unknown fields).
#[derive(serde::Deserialize, Debug)]
#[serde(rename_all = "snake_case")]
#[allow(dead_code)]
enum OldScene { Evening, Concert, Cinema, Dance, SlowDance, FullLight }
#[derive(serde::Deserialize, Debug)]
#[serde(deny_unknown_fields)]
#[allow(dead_code)]
struct OldHallLights { #[serde(default)] scene: Option<OldScene>, #[serde(default)] screen_auto: bool, #[serde(default)] brightness: Option<u8> }

#[test]
fn the_new_scenes_reach_a_new_client_and_an_old_one_sees_the_nearest_known() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().iter().any(|v| v == "hall_scenes_more"));
    r.set_role(2, StageRole::Dj).unwrap();
    for (i, (s, name, classic)) in MORE.iter().enumerate() {
        // The host and the DJ alike (HALL_SCENE_ROLES), by the wire's own words.
        let who = if i % 2 == 0 { 1 } else { 2 };
        let before = r.revision;
        r.action(who, serde_json::from_value(json!({"action":"hall_lights","scene":name})).unwrap()).unwrap();
        assert_eq!(r.revision, before + 1);
        let lights = r.snapshot()["hall_lights"].clone();
        // A client before 2.30.2 reads `scene` (one of the six it knows) and ignores `look`.
        assert_eq!(lights, json!({"scene":classic,"look":name,"screen_auto":false,"brightness":100}), "{name}");
        assert_eq!(s.classic(), serde_json::from_value::<HallScene>(json!(classic)).unwrap());
        wait_a_second(&mut r);
    }
    // Back to a classic scene: no `look` key, exactly the 2.30.1 state.
    r.action(1, scene(HallScene::Dance)).unwrap();
    assert_eq!(r.snapshot()["hall_lights"], json!({"scene":"dance","screen_auto":false,"brightness":100}));
}

#[test]
fn guests_and_operators_cannot_set_the_new_scenes() {
    let mut r = room();
    r.set_role(3, StageRole::Operator).unwrap();
    for (s, _, _) in MORE {
        assert_eq!(r.action(3, scene(s)).unwrap_err(), "host_required");
        assert_eq!(r.action(4, scene(s)).unwrap_err(), "host_required");
    }
    assert_eq!(r.snapshot()["hall_lights"]["scene"], "evening");
    assert!(r.snapshot()["hall_lights"].get("look").is_none());
    // Not a scene at all: the action does not even parse (as before).
    assert!(serde_json::from_value::<Action>(json!({"action":"hall_lights","scene":"strobe"})).is_err());
}

#[test]
fn a_new_scene_saves_as_the_nearest_known_one_the_installed_world_can_read() {
    for (s, _, classic) in MORE {
        let mut r = room();
        r.action(1, Action::HallLights { scene: Some(s), screen_auto: Some(true), brightness: Some(60), music: None }).unwrap();
        let saved = serde_json::to_value(r.saved()).unwrap();
        let hall = saved["hall_lights"].clone();
        assert_eq!(hall, json!({"scene":classic,"screen_auto":true,"brightness":60}));
        // What the 2.30.1 world (the installed one) does with it: reads it.
        serde_json::from_value::<OldHallLights>(hall).unwrap();
        let back: SavedRoom = serde_json::from_value(saved).unwrap();
        let again = Room::restore(back, Arc::new(map()), 2).unwrap();
        assert_eq!(again.snapshot()["hall_lights"], json!({"scene":classic,"screen_auto":true,"brightness":60}));
    }
}
