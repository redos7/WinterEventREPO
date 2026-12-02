//! Server-simulated physics props: authored bodies, the stock-like hold, and
//! the rules that keep them from becoming an exploit. The fixture is the open
//! flat floor (world y = 0) in front of the first arrival anchors.
use red_native_world::{
    engine::Engine,
    world::{Action, Input, Map, PropDef, PropShape, Room},
};
use serde_json::{Value, json};
use std::sync::Arc;

const ARRIVAL_Z: f32 = -6.84; // map-local z of the arrival row; players stand at x = 0, -0.92, 0.92, ...

fn base() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
fn boxed(kind: &str, size: [f32; 3], mass: f32, position: [f32; 3]) -> PropDef {
    PropDef {
        kind: kind.into(),
        shape: PropShape::Box { size },
        mass,
        position,
        rotation: [0., 0., 0., 1.],
        pushable: true,
        friction: 0.6,
        restitution: 0.1,
    }
}
/// A 0.4 m crate resting on the floor `ahead` metres in front (+z) of player 1.
fn crate_ahead(mass: f32, ahead: f32) -> PropDef {
    boxed("crate", [0.4, 0.4, 0.4], mass, [0., 0.2, ARRIVAL_Z + ahead])
}
fn room(props: Vec<PropDef>, players: i32) -> Room {
    let mut map = base();
    map.props = props;
    let mut r = Room::new("props".into(), Arc::new(map), 1).unwrap();
    r.open = true;
    for actor in 1..=players {
        r.join(actor, format!("p{actor}")).unwrap();
    }
    for _ in 0..90 {
        r.step();
    }
    r
}
struct P {
    pos: [f64; 3],
    rot: [f64; 4],
    holder: i64,
    asleep: bool,
    holders: i64,
}
fn prop(r: &Room, index: usize) -> P {
    let v = &r.snapshot()["props"][index];
    let n = |i: usize| v[i].as_f64().unwrap();
    let flags = v[8].as_i64().unwrap();
    P {
        pos: [n(0), n(1), n(2)],
        rot: [n(3), n(4), n(5), n(6)],
        holder: v[7].as_i64().unwrap(),
        asleep: flags & 1 == 1,
        holders: flags >> 1,
    }
}
fn player(r: &Room, index: usize) -> Value {
    r.snapshot()["players"][index].clone()
}
fn py(r: &Room, index: usize) -> f64 {
    player(r, index)["position"][1].as_f64().unwrap()
}
/// One tick in which every listed player sends a fresh aim.
fn tick(r: &mut Room, seq: u32, aims: &[(i32, f32, f32)]) {
    for (actor, yaw, pitch) in aims {
        r.input(*actor, Input { seq, yaw: *yaw, pitch: *pitch, ..Default::default() }).unwrap();
    }
    r.step();
}
fn hold(r: &mut Room, from: u32, ticks: u32, aims: &[(i32, f32, f32)]) -> u32 {
    for seq in from..from + ticks {
        tick(r, seq, aims);
    }
    from + ticks
}

#[test]
fn maps_without_props_are_unchanged_and_authored_props_rest_asleep() {
    let r = room(vec![], 1);
    assert_eq!(r.snapshot()["props"], json!([]));
    assert_eq!(player(&r, 0)["grab"], Value::Null);
    let r = room(vec![crate_ahead(1., 1.6)], 1);
    let p = prop(&r, 0);
    assert!((p.pos[0]).abs() < 0.02 && (p.pos[1] - 0.2).abs() < 0.02 && (p.pos[2] - (-68. + ARRIVAL_Z as f64 + 1.6)).abs() < 0.02, "{:?}", p.pos);
    assert!(p.asleep && p.holder == 0 && p.holders == 0);
}

#[test]
fn light_prop_is_lifted_follows_the_aim_and_is_released() {
    let mut r = room(vec![crate_ahead(1., 1.6)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0 }).unwrap();
    assert_eq!(r.action(1, Action::PropGrab { prop: 0 }).unwrap_err(), "already_holding");
    assert_eq!(player(&r, 0)["grab"], 0);
    let mut seq = hold(&mut r, 2, 75, &[(1, 0., 0.)]);
    let eye = [0., py(&r, 0) + 0.65, -68. + ARRIVAL_Z as f64];
    let p = prop(&r, 0);
    assert!(p.holder == 1 && p.holders == 1 && !p.asleep);
    // Level aim: the crate hangs a little below eye height, in front of the player.
    assert!(p.pos[1] > 0.9 && p.pos[1] < eye[1] + 0.1, "lifted to {:?}", p.pos);
    assert!(p.pos[0].abs() < 0.3 && p.pos[2] - eye[2] > 1.0 && p.pos[2] - eye[2] < 2.6, "{:?}", p.pos);
    // Turn right: it follows around the player and keeps its face toward them.
    seq = hold(&mut r, seq, 90, &[(1, 90., 0.)]);
    let p = prop(&r, 0);
    assert!(p.pos[0] > 1.0 && (p.pos[2] - eye[2]).abs() < 0.45 && p.pos[1] > 0.9, "after turning {:?}", p.pos);
    let half = std::f64::consts::FRAC_PI_4;
    assert!((p.rot[1].abs() - half.sin()).abs() < 0.12 && (p.rot[3].abs() - half.cos()).abs() < 0.12, "yaw-relative orientation {:?}", p.rot);
    // Hold distance is bounded.
    r.action(1, Action::PropDistance { distance: 99. }).unwrap();
    assert!(r.action(1, Action::PropDistance { distance: f32::NAN }).is_err());
    seq = hold(&mut r, seq, 60, &[(1, 90., 0.)]);
    let far = prop(&r, 0).pos[0];
    assert!(far > 2.0 && far < 2.8, "pushed out to the 2.5 m limit: {far}");
    r.action(1, Action::PropRelease).unwrap();
    assert_eq!(r.action(1, Action::PropRelease).unwrap_err(), "not_holding");
    assert_eq!(player(&r, 0)["grab"], Value::Null);
    let mut rested = false;
    for _ in 0..600 {
        seq = hold(&mut r, seq, 1, &[(1, 90., 0.)]);
        let p = prop(&r, 0);
        if p.asleep {
            assert!(p.pos[1] < 0.35 && p.holder == 0, "came to rest on the floor: {:?}", p.pos);
            rested = true;
            break;
        }
    }
    assert!(rested, "released prop never settled");
}

#[test]
fn heavy_prop_needs_two_holders() {
    // 32/mass m/s^2 per holder: 6.4 for 5 kg, below gravity alone, above it together.
    let mut r = room(vec![crate_ahead(5., 1.4)], 2);
    tick(&mut r, 1, &[(1, 0., -30.), (2, 0., -30.)]);
    r.action(1, Action::PropGrab { prop: 0 }).unwrap();
    let mut seq = hold(&mut r, 2, 120, &[(1, 0., -30.), (2, 0., -30.)]);
    let alone = prop(&r, 0).pos[1];
    assert!(alone < 0.3, "one holder lifted 5 kg to {alone}");
    r.action(2, Action::PropGrab { prop: 0 }).unwrap();
    seq = hold(&mut r, seq, 150, &[(1, 0., -30.), (2, 0., -30.)]);
    let p = prop(&r, 0);
    assert!(p.holders == 2 && p.pos[1] > 0.7, "two holders raised it only to {}", p.pos[1]);
    r.action(1, Action::PropRelease).unwrap();
    hold(&mut r, seq, 150, &[(1, 0., -30.), (2, 0., -30.)]);
    let p = prop(&r, 0);
    assert!(p.holders == 1 && p.holder == 2 && p.pos[1] < 0.3, "the remaining holder cannot keep it up: {}", p.pos[1]);
}

#[test]
fn grab_needs_reach_line_of_sight_and_a_free_slot() {
    let wall = PropDef { pushable: false, ..boxed("slab", [3., 2.4, 0.3], 400., [0., 1.2, ARRIVAL_Z + 1.2]) };
    let mut r = room(vec![crate_ahead(1., 2.2), wall, crate_ahead(1., 6.5)], 1);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0 }).unwrap_err(), "no_aim");
    tick(&mut r, 1, &[(1, 0., 0.)]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0 }).unwrap_err(), "prop_obstructed");
    assert_eq!(r.action(1, Action::PropGrab { prop: 9 }).unwrap_err(), "invalid_prop");
    let mut r = room(vec![crate_ahead(1., 6.5)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0 }).unwrap_err(), "out_of_reach");
    // Five players stand within reach; the fifth finds the prop busy.
    let mut r = room(vec![crate_ahead(40., 1.6)], 5);
    tick(&mut r, 1, &[(1, 0., 0.), (2, 0., 0.), (3, 0., 0.), (4, 0., 0.), (5, 0., 0.)]);
    for actor in 1..=4 {
        r.action(actor, Action::PropGrab { prop: 0 }).unwrap();
    }
    assert_eq!(r.action(5, Action::PropGrab { prop: 0 }).unwrap_err(), "prop_busy");
    assert_eq!(prop(&r, 0).holders, 4);
}

#[test]
fn departure_seat_and_silent_input_release_the_hold() {
    let mut r = room(vec![crate_ahead(1., 1.6)], 2);
    tick(&mut r, 1, &[(1, 0., 0.), (2, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0 }).unwrap();
    r.action(2, Action::PropGrab { prop: 0 }).unwrap();
    let revision = r.revision;
    r.leave(1).unwrap();
    assert_eq!(prop(&r, 0).holders, 1);
    assert!(r.revision > revision);
    // No input for more than nine ticks: the hold cannot be kept by a silent client.
    let revision = r.revision;
    for _ in 0..12 {
        r.step();
    }
    assert_eq!(prop(&r, 0).holders, 0);
    assert_eq!(player(&r, 0)["grab"], Value::Null);
    assert!(r.revision > revision, "a dropped hold is visible state");
    // Sitting down lets go.
    tick(&mut r, 2, &[(2, 0., 0.)]);
    r.action(2, Action::PropGrab { prop: 0 }).unwrap();
    (0..30).find(|s| r.action(2, Action::Sit { seat: *s }).is_ok()).expect("a chair within reach");
    assert_eq!(prop(&r, 0).holders, 0);
    assert_eq!(r.action(2, Action::PropGrab { prop: 0 }).unwrap_err(), "already_seated");
}

#[test]
fn walking_pushes_a_pushable_prop_and_is_stopped_by_a_fixed_one() {
    let walk = |pushable: bool| {
        let def = PropDef { pushable, ..boxed("crate", [0.8, 0.8, 0.8], 100., [0., 0.4, ARRIVAL_Z + 1.5]) };
        let mut r = room(vec![def], 1);
        let start = prop(&r, 0).pos[2];
        for seq in 1..=90 {
            r.input(1, Input { seq, direction: [0., 1.], ..Default::default() }).unwrap();
            r.step();
        }
        (prop(&r, 0).pos[2] - start, player(&r, 0)["position"][2].as_f64().unwrap() - (-68. + ARRIVAL_Z as f64))
    };
    let (moved, walked) = walk(true);
    assert!(moved > 1.0 && walked > 1.5, "pushable crate moved {moved}, player walked {walked}");
    let (moved, walked) = walk(false);
    assert!(moved.abs() < 0.02, "fixed crate moved {moved}");
    assert!(walked < 0.85, "player walked through or pushed the fixed crate: {walked}");
}

#[test]
fn a_held_prop_cannot_be_ridden_or_jumped_off_in_the_air() {
    // Look straight down, hold a wide light plank under the feet and keep pressing jump.
    let plank = boxed("plank", [1.2, 0.15, 1.2], 1., [0., 0.075, ARRIVAL_Z + 1.2]);
    let mut r = room(vec![plank], 1);
    tick(&mut r, 1, &[(1, 0., 30.)]);
    r.action(1, Action::PropGrab { prop: 0 }).unwrap();
    r.action(1, Action::PropDistance { distance: 1. }).unwrap();
    let floor = py(&r, 0);
    let mut highest = floor;
    let mut jumps = 0;
    let mut rising = false;
    for seq in 2..=600u32 {
        // Walk onto it during the first second, then stand still and look down.
        let direction = if seq < 30 { [0., 0.6] } else { [0., 0.] };
        r.input(1, Input { seq, yaw: 0., pitch: 89., direction, jump: seq % 6 < 3, ..Default::default() }).unwrap();
        r.step();
        let vy = player(&r, 0)["velocity"][1].as_f64().unwrap();
        if vy > 4. && !rising {
            jumps += 1;
        }
        rising = vy > 4.;
        highest = highest.max(py(&r, 0));
    }
    assert!(jumps >= 1, "the fixture must actually be jumping: {jumps}");
    // One jump rises 1.27 m; the plank is 0.15 m thick. Anything above that is a climb.
    assert!(highest - floor < 1.75, "climbed {:.2} m on a held prop", highest - floor);
    // Let go: the same presses jump again, including off the resting plank.
    r.action(1, Action::PropRelease).unwrap();
    let mut after = 0;
    let mut rising = false;
    for seq in 601..=900u32 {
        r.input(1, Input { seq, yaw: 0., pitch: 89., jump: seq % 6 < 3, ..Default::default() }).unwrap();
        r.step();
        let vy = player(&r, 0)["velocity"][1].as_f64().unwrap();
        if vy > 4. && !rising {
            after += 1;
        }
        rising = vy > 4.;
    }
    assert!(after >= 3, "jumping must work again once nothing is held: {after}");
}

#[test]
fn wire_actions_decode_and_authoring_is_validated() {
    let mut value: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    value["props"] = json!([{"kind":"crate","shape":{"type":"box","size":[0.4,0.4,0.4]},"mass":1.0,"position":[0.0,0.2,-5.24]},
        {"kind":"ball","shape":{"type":"sphere","radius":0.2},"mass":0.5,"position":[1.0,0.2,-5.24],"rotation":[0,0,0,1]},
        {"kind":"post","shape":{"type":"capsule","half_height":0.4,"radius":0.1},"mass":2.0,"position":[-1.0,0.6,-5.24]},
        {"kind":"keg","shape":{"type":"cylinder","half_height":0.3,"radius":0.25},"mass":80.0,"position":[2.0,0.4,-5.24],"pushable":false}]);
    let good = serde_json::to_vec(&value).unwrap();
    let map = Map::read(&good).unwrap();
    assert_eq!(map.props.len(), 4);
    for (field, bad) in [("mass", json!(0.01)), ("mass", json!(1e9)), ("position", json!([900.0, 0.2, 0.0])), ("position", json!([0.0, 500.0, 0.0])), ("rotation", json!([0, 0, 0, 0])), ("kind", json!("")), ("pushable", json!(false)), ("shape", json!({"type":"box","size":[0.0,1.0,1.0]})), ("shape", json!({"type":"mesh"}))] {
        let mut broken = value.clone();
        broken["props"][0][field] = bad.clone();
        assert!(Map::read(&serde_json::to_vec(&broken).unwrap()).is_err(), "{field}={bad} accepted");
    }
    let mut broken = value.clone();
    broken["props"] = Value::Array(vec![value["props"][0].clone(); 65]);
    assert!(Map::read(&serde_json::to_vec(&broken).unwrap()).is_err(), "more than 64 props accepted");

    let mut e = Engine::new(map);
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":7,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 65536)).unwrap()
    };
    assert_eq!(call(json!({"op":"create","room":"r"}))["ok"], true);
    assert_eq!(call(json!({"op":"open","room":"r","open":true}))["ok"], true);
    let joined = call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
    assert_eq!(joined["data"]["props"].as_array().unwrap().len(), 4);
    assert_eq!(joined["data"]["props"][0].as_array().unwrap().len(), 9);
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":0}}))["error"], "no_aim");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_release"}}))["error"], "not_holding");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_distance","distance":1.5}}))["error"], "not_holding");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":-1}}))["error"], "invalid_request");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":0,"point":[0,0,0]}}))["error"], "invalid_request");
}
