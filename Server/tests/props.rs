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
    map.quest = None; // the shipped quest rooms refer to the shipped props
    let mut r = Room::new("props".into(), Arc::new(map), 1).unwrap();
    r.open = true;
    for actor in 1..=players {
        r.join(actor, format!("p{actor}")).unwrap();
    }
    for _ in 0..red_native_world::ticks(3.) {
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
fn a_second_thing_waits_for_a_free_hand() {
    let mut r = room(vec![crate_ahead(1., 1.6), crate_ahead(1., 2.4)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    assert_eq!(r.action(1, Action::PropGrab { prop: 1, point: None }).unwrap_err(), "already_holding");
    assert_eq!(player(&r, 0)["grab"], 0);
}

#[test]
fn light_prop_is_lifted_follows_the_aim_and_is_released() {
    let mut r = room(vec![crate_ahead(1., 1.6)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    // (Asked for once more it stays in the hand: a cup out of the bag is there before its guest's own grabber says so. Another thing has to wait: a_second_thing_waits_for_a_free_hand.)
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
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
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    let mut seq = hold(&mut r, 2, 120, &[(1, 0., -30.), (2, 0., -30.)]);
    let alone = prop(&r, 0).pos[1];
    assert!(alone < 0.3, "one holder lifted 5 kg to {alone}");
    r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap();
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
    assert_eq!(r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap_err(), "no_aim");
    tick(&mut r, 1, &[(1, 0., 0.)]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap_err(), "prop_obstructed");
    assert_eq!(r.action(1, Action::PropGrab { prop: 9, point: None }).unwrap_err(), "invalid_prop");
    let mut r = room(vec![crate_ahead(1., 6.5)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap_err(), "out_of_reach");
    // Another player's body is not an obstacle, as with the stock grabber:
    // player 2 stands exactly between player 1 and a crate further along the row.
    let mut r = room(vec![boxed("crate", [0.4, 0.4, 0.4], 1., [-1.9, 0.2, ARRIVAL_Z])], 2);
    tick(&mut r, 1, &[(1, 270., 0.), (2, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    assert_eq!(prop(&r, 0).holder, 1);
    // Five players stand within reach; the fifth finds the prop busy.
    let mut r = room(vec![crate_ahead(40., 1.6)], 5);
    tick(&mut r, 1, &[(1, 0., 0.), (2, 0., 0.), (3, 0., 0.), (4, 0., 0.), (5, 0., 0.)]);
    for actor in 1..=4 {
        r.action(actor, Action::PropGrab { prop: 0, point: None }).unwrap();
    }
    assert_eq!(r.action(5, Action::PropGrab { prop: 0, point: None }).unwrap_err(), "prop_busy");
    assert_eq!(prop(&r, 0).holders, 4);
    let rows = r.snapshot()["players"].as_array().unwrap().clone();
    for p in &rows[..4] {
        assert_eq!(p["grab"], 0);
        assert_eq!(p["grip"].as_array().unwrap().len(), 3);
    }
    assert_ne!(rows[0]["grip"], rows[1]["grip"]);
    r.action(1, Action::PropRelease).unwrap();
    assert!(player(&r, 0)["grip"].is_null());
    assert_eq!(player(&r, 1)["grip"], rows[1]["grip"]);
    assert_eq!(prop(&r, 0).holders, 3);
}

#[test]
fn departure_seat_and_silent_input_release_the_hold() {
    let mut r = room(vec![crate_ahead(1., 1.6)], 2);
    tick(&mut r, 1, &[(1, 0., 0.), (2, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap();
    let revision = r.revision;
    r.leave(1).unwrap();
    assert_eq!(prop(&r, 0).holders, 1);
    assert!(r.revision > revision);
    // A hitch is not silence: a third of a second without input keeps the hold...
    let revision = r.revision;
    for _ in 0..red_native_world::ticks(4. / 10.) {
        r.step();
    }
    assert_eq!(prop(&r, 0).holders, 1, "a stutter must not drop what is in the hand");
    // ...and more than a second of it does not: the hold cannot be kept by a silent client.
    for _ in 0..red_native_world::ticks(22. / 30.) {
        r.step();
    }
    assert_eq!(prop(&r, 0).holders, 0);
    assert_eq!(player(&r, 0)["grab"], Value::Null);
    assert!(r.revision > revision, "a dropped hold is visible state");
    // Sitting down lets go.
    tick(&mut r, 2, &[(2, 0., 0.)]);
    r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap();
    (0..30).find(|s| r.action(2, Action::Sit { seat: *s }).is_ok()).expect("a chair within reach");
    assert_eq!(prop(&r, 0).holders, 0);
    assert_eq!(r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap_err(), "already_seated");
}

#[test]
fn walking_pushes_a_pushable_prop_and_is_stopped_by_a_fixed_one() {
    // A player weighs the stock 2 kg and leans into what they walk at with up to 200 N: a 5 kg crate that may be pushed
    // goes along; one that nobody may push is a wall, however light (the quest rooms' 2 kg crates).
    let walk = |pushable: bool| {
        let def = PropDef { pushable, ..boxed("crate", [0.8, 0.8, 0.8], if pushable { 5. } else { 2. }, [0., 0.4, ARRIVAL_Z + 1.5]) };
        let mut r = room(vec![def], 1);
        let start = prop(&r, 0).pos[2];
        for seq in 1..=red_native_world::ticks(3.) as u32 {
            r.input(1, Input { seq, direction: [0., 1.], ..Default::default() }).unwrap();
            r.step();
        }
        (prop(&r, 0).pos[2] - start, player(&r, 0)["position"][2].as_f64().unwrap() - (-68. + ARRIVAL_Z as f64))
    };
    // (Shoved, not carried: a walking player's capsule has the stock PlayerMove material, no friction at all, so the
    // crate ahead of it turns and slips aside after a third of a metre or so, as it does in the game.)
    let (moved, walked) = walk(true);
    assert!(moved > 0.25 && walked > 1.5, "pushable crate moved {moved}, player walked {walked}");
    let (moved, walked) = walk(false);
    assert!(moved.abs() < 0.02, "fixed crate moved {moved}");
    // (Its near face is 1.1 m ahead; the stock capsule is 0.2 m round.)
    assert!(walked < 0.95, "player walked through or pushed the fixed crate: {walked}");
}

#[test]
fn a_held_prop_cannot_be_ridden_or_jumped_off_in_the_air() {
    // Look straight down, hold a wide light plank under the feet and keep pressing jump.
    let plank = boxed("plank", [1.2, 0.15, 1.2], 1., [0., 0.075, ARRIVAL_Z + 1.2]);
    let mut r = room(vec![plank], 1);
    tick(&mut r, 1, &[(1, 0., 30.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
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
fn stock_grabber_hints_are_bounded_by_the_server() {
    // A claimed grab point cannot extend reach or see through things: it is
    // pulled inside the prop before the server aims at it.
    let wall = PropDef { pushable: false, ..boxed("slab", [3., 2.4, 0.3], 400., [0., 1.2, ARRIVAL_Z + 1.2]) };
    let mut r = room(vec![crate_ahead(1., 2.2), wall, crate_ahead(1., 6.5)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    let near_eye = Some([0., 1.4, -68. + ARRIVAL_Z + 0.5]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0, point: near_eye }).unwrap_err(), "prop_obstructed");
    assert_eq!(r.action(1, Action::PropGrab { prop: 2, point: near_eye }).unwrap_err(), "prop_obstructed");
    assert!(r.action(1, Action::PropGrab { prop: 0, point: Some([f32::NAN, 0., 0.]) }).is_err());
    let mut r = room(vec![crate_ahead(1., 6.5)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    assert_eq!(r.action(1, Action::PropGrab { prop: 0, point: near_eye }).unwrap_err(), "out_of_reach");

    // The pull point is the stock grabber's, but never beyond arm's length of the server's eye.
    let mut r = room(vec![crate_ahead(1., 1.6)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: Some([0.15, 0.4, -68. + ARRIVAL_Z + 1.45]) }).unwrap();
    let eye = [0., py(&r, 0) + 0.65, -68. + ARRIVAL_Z as f64];
    for seq in 2..=120u32 {
        r.input(1, Input { seq, pull: Some([0., eye[1] as f32, -68. + ARRIVAL_Z + 25.]), ..Default::default() }).unwrap();
        r.step();
    }
    let p = prop(&r, 0);
    let away = ((p.pos[0] - eye[0]).powi(2) + (p.pos[1] - eye[1]).powi(2) + (p.pos[2] - eye[2]).powi(2)).sqrt();
    assert!(p.holder == 1 && away > 2.6 && away < 4.1, "pull point 25 m away moved the prop to {away:.2} m");
    assert!(r.input(1, Input { seq: 500, pull: Some([f32::INFINITY, 0., 0.]), ..Default::default() }).is_err());
    assert!(r.input(1, Input { seq: 500, turn: Some([0., 0., 0., 0.]), ..Default::default() }).is_err());

    // The target orientation is the grabber's: a quarter turn about x is followed.
    let mut r = room(vec![crate_ahead(1., 1.6)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    let half = std::f32::consts::FRAC_PI_4;
    for seq in 2..=120u32 {
        r.input(1, Input { seq, turn: Some([half.sin(), 0., 0., half.cos()]), ..Default::default() }).unwrap();
        r.step();
    }
    let p = prop(&r, 0);
    assert!((p.rot[0].abs() - half.sin() as f64).abs() < 0.1 && (p.rot[3].abs() - half.cos() as f64).abs() < 0.1 && p.rot[1].abs() < 0.1, "turned to {:?}", p.rot);
}

#[test]
fn shipped_props_stand_where_they_were_authored() {
    // The props in the shipped map must not start inside furniture, on a slope
    // or on top of each other's edges: after ten seconds each is asleep within
    // 3 cm of its authored place (the stacked parcel included).
    let map = base();
    assert!(!map.props.is_empty(), "shipped map authors no props");
    // (The lumps of snow after them are kept out of sight or stood up as the estate's snowmen: snow.rs.)
    let authored: Vec<_> = map.props[..map.first_lump].iter().map(|p| p.position).collect();
    let origin = map.origin;
    let mut r = Room::new("shipped".into(), Arc::new(map), 1).unwrap();
    let bytes = r.prop_defs().to_string().len();
    assert!(bytes <= i16::MAX as usize, "prop descriptions exceed one Photon string: {bytes}");
    r.open = true;
    r.join(1, "visitor".into()).unwrap();
    for _ in 0..red_native_world::ticks(10.) {
        r.step();
    }
    for (index, at) in authored.iter().enumerate() {
        let p = prop(&r, index);
        let off = (0..3).map(|k| (p.pos[k] - (at[k] + origin[k]) as f64).abs()).fold(0., f64::max);
        assert!(off < 0.03, "prop {index} moved {off:.3} m from its authored place to {:?}", p.pos);
        assert!(p.asleep, "prop {index} never came to rest");
    }
    // Nothing is within arm's reach of an arrival anchor: nobody spawns into a prop.
    let map = base();
    // (The cups stand on the tables, out of anybody's way.)
    for a in &map.arrivals {
        for p in map.props[..map.first_cup].iter().filter(|p| !p.kind.starts_with("drink_")) {
            let d = ((a[0] - p.position[0]).powi(2) + (a[2] - p.position[2]).powi(2)).sqrt();
            assert!(d > 3., "prop {} is {d:.2} m from an arrival", p.kind);
        }
    }
}

#[test]
fn round_props_stop_rolling() {
    let ball = PropDef { shape: PropShape::Sphere { radius: 0.2 }, ..boxed("snowball", [0.4; 3], 0.5, [0., 0.2, ARRIVAL_Z + 1.2]) };
    let mut r = room(vec![ball], 1);
    let start = prop(&r, 0).pos[2];
    // Walk into it at 2 m/s for half a second, then stand still.
    let half = red_native_world::ticks(0.5) as u32;
    for seq in 1..=half {
        r.input(1, Input { seq, direction: [0., 1.], ..Default::default() }).unwrap();
        r.step();
    }
    let mut rested = None;
    for t in 0..red_native_world::ticks(20.) as u32 {
        r.input(1, Input { seq: half + 1 + t, ..Default::default() }).unwrap();
        r.step();
        if prop(&r, 0).asleep {
            rested = Some(t);
            break;
        }
    }
    let rolled = prop(&r, 0).pos[2] - start;
    assert!(rolled > 0.3, "the kick must move the ball: {rolled}");
    assert!(rested.is_some() && rolled < 6., "a nudged ball must come to rest nearby (rolled {rolled:.2} m, asleep after {rested:?} ticks)");
}

#[test]
fn wire_actions_decode_and_authoring_is_validated() {
    let mut value: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    value.as_object_mut().unwrap().remove("quest");
    value["props"] = json!([{"kind":"crate","shape":{"type":"box","size":[0.4,0.4,0.4]},"mass":1.0,"position":[0.0,0.2,-5.24]},
        {"kind":"ball","shape":{"type":"sphere","radius":0.2},"mass":0.5,"position":[1.0,0.2,-5.24],"rotation":[0,0,0,1]},
        {"kind":"post","shape":{"type":"capsule","half_height":0.4,"radius":0.1},"mass":2.0,"position":[-1.0,0.6,-5.24]},
        {"kind":"keg","shape":{"type":"cylinder","half_height":0.3,"radius":0.25},"mass":80.0,"position":[2.0,0.4,-5.24],"pushable":false}]);
    let good = serde_json::to_vec(&value).unwrap();
    let map = Map::read(&good).unwrap();
    // The four authored here, after them the thirty cups the tables are laid with and the six the stall keeps,
    // and after those the thirty-five lumps of snow and a cup in the place of one more, the festive stock, the host's gift pool (12 goods, 12 cups), the
    // route's five cord handles and mail bag, the campfire's four logs the twelve firecrackers and six tickets, and the other five cups of the third chairs.
    assert_eq!((map.first_cup, map.first_lump, map.props.len()), (4, 40, 157 + 48)); // (the last are the bar's blank glasses)
    for (field, bad) in [("mass", json!(0.01)), ("mass", json!(1e9)), ("position", json!([900.0, 0.2, 0.0])), ("position", json!([0.0, 500.0, 0.0])), ("rotation", json!([0, 0, 0, 0])), ("kind", json!("")), ("pushable", json!(false)), ("shape", json!({"type":"box","size":[0.0,1.0,1.0]})), ("shape", json!({"type":"mesh"}))] {
        let mut broken = value.clone();
        broken["props"][0][field] = bad.clone();
        assert!(Map::read(&serde_json::to_vec(&broken).unwrap()).is_err(), "{field}={bad} accepted");
    }
    let mut broken = value.clone();
    // Two hundred and fifty-five in all, the cups, the snow and the gift pool among them
    // (72 always laid, the campfire's 4 logs, the route's 6 and 5 of the third chairs' cups); optional stock only fills what is left. The client's prop stream
    // names a prop with one byte, so never past 255 (the bar's 48 glasses come after those).
    broken["props"] = Value::Array(vec![value["props"][0].clone(); 169]);
    assert!(Map::read(&serde_json::to_vec(&broken).unwrap()).is_err(), "more than 255 props accepted");
    broken["props"] = Value::Array(vec![value["props"][0].clone(); 168]);
    assert!(Map::read(&serde_json::to_vec(&broken).unwrap()).is_ok(), "255 props refused");

    let mut e = Engine::new(map);
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":7,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 524288)).unwrap()
    };
    assert_eq!(call(json!({"op":"create","room":"r"}))["ok"], true);
    let opened = call(json!({"op":"open","room":"r","open":true}));
    assert_eq!(opened["ok"], true);
    // Static descriptions are published once, when the room opens.
    assert_eq!(opened["data"]["prop_defs"][0], json!({"kind":"crate","shape":{"type":"box","size":[0.4,0.4,0.4]},"mass":1.0}));
    assert_eq!(opened["data"]["prop_defs"][3]["pushable"], false);
    assert_eq!(opened["data"]["prop_defs"][157]["times"], 48);
    assert_eq!(opened["data"]["prop_defs"].as_array().unwrap().len(), 158); // (the bar's glasses once, gift pool, the route's six, four logs, firecrackers, tickets and five cups)
    assert_eq!(opened["data"]["prop_defs"][133]["kind"], "log");
    assert_eq!(opened["data"]["prop_defs"][134]["kind"], "festive_firecracker");
    assert_eq!(opened["data"]["prop_defs"][40]["kind"], "snow_lump");
    assert_eq!(opened["data"]["prop_defs"][4]["kind"], "drink_cocoa");
    assert!(opened["data"]["prop_defs"][4].get("pushable").is_none());
    assert_eq!(opened["data"]["prop_defs"][4]["mat"], json!([0.8, 0.05]));
    let joined = call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
    assert_eq!(joined["data"]["props"].as_array().unwrap().len(), 157 + 48);
    // The stall sells over the wire too (nobody stands at its counter here).
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"drink_buy","kind":2}}))["error"], "out_of_reach");
    // Drinks are drunk and thrown from the hand: decoded, and judged by the world.
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"drink_sip","drink":0}}))["error"], "not_holding_drink");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"drink_splash","drink":0}}))["error"], "not_holding_drink");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"drink_take","drink":0}}))["error"], "invalid_request");
    assert!(joined["data"].get("prop_defs").is_none(), "descriptions are not repeated in every snapshot");
    assert_eq!(call(json!({"op":"input","room":"r","actor":1,"input":{"seq":1,"direction":[0,0],"yaw":0,"pull":[0,1.5,-73.0],"turn":[0,0,0,1]}}))["ok"], true);
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":2,"point":[0,0,0]}}))["ok"], false);
    assert_eq!(joined["data"]["props"][0].as_array().unwrap().len(), 9);
    // Decoded and judged by the world (which has not stepped yet), not refused as malformed. (PhysX answers a ray
    // before the first step, where Rapier's query pipeline was still empty: the crate a step ahead is in reach.)
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":0}}))["ok"], true);
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_release"}}))["ok"], true);
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_release"}}))["error"], "not_holding");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_distance","distance":1.5}}))["error"], "not_holding");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":-1}}))["error"], "invalid_request");
    assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_grab","prop":0,"force":9}}))["error"], "invalid_request");
}

#[test]
fn owner_hand_sample_matches_the_acked_step_and_stream_pose() {
    let mut r = room(vec![crate_ahead(0.5, 1.4)], 2);
    assert!(player(&r, 0).get("hand_prop").is_none());
    tick(&mut r, 1, &[(1, 0., 0.), (2, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();

    let mut moved = false;
    for seq in 2..=15 {
        r.input(1, Input { seq, ..Default::default() }).unwrap();
        let before = r.snapshot();
        assert_eq!(before["players"][0]["ack"], seq - 1);
        r.step();
        let after = r.snapshot();
        let own = &after["players"][0];
        let motion = own["hand_prop"].as_array().unwrap();
        let pose = after["props"][0].as_array().unwrap();
        assert_eq!(after["tick"].as_u64().unwrap(), before["tick"].as_u64().unwrap() + 1);
        assert_eq!(own["ack"], seq);
        assert_eq!(motion.len(), 16);
        assert_eq!(motion[0], 0);
        assert_eq!(&motion[1..8], &pose[..7]);
        assert_eq!(&motion[14..16], &pose[7..9]);
        assert_eq!(motion[14], 1);
        assert_eq!(motion[15].as_u64().unwrap() >> 1, 1);
        assert!(motion[8..14].iter().all(|v| v.as_f64().is_some_and(f64::is_finite)));
        moved |= motion[9].as_f64().unwrap().abs() > 0.2;
        assert!(after["players"][1].get("hand_prop").is_none());
    }
    assert!(moved, "the lifting body has a vertical velocity on the owner frame");
    r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap();
    let two = r.snapshot();
    assert_eq!(two["players"][0]["hand_prop"], two["players"][1]["hand_prop"]);
    assert_eq!(two["players"][1]["hand_prop"][15].as_u64().unwrap() >> 1, 2);
}

#[test]
fn owner_hand_sample_covers_short_grabs_and_expires_after_release() {
    let mut r = room(vec![crate_ahead(0.5, 1.4)], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    r.action(1, Action::PropRelease).unwrap(); // Both commands arrived between steps.
    assert_eq!(player(&r, 0)["hand_prop"][14], 0);
    for _ in 0..red_native_world::ticks(3.) { r.step(); }
    let last = r.snapshot();
    assert_eq!(last["players"][0]["hand_prop"][15], last["props"][0][8]);
    r.step();
    assert!(player(&r, 0).get("hand_prop").is_none());
}

#[test]
fn new_hold_replaces_the_released_prop_on_the_owner_frame() {
    let mut first = crate_ahead(0.5, 1.4);
    first.position[0] = -0.6;
    let mut second = crate_ahead(0.5, 1.4);
    second.position[0] = 0.6;
    let mut r = room(vec![first, second], 1);
    tick(&mut r, 1, &[(1, 0., 0.)]);
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    r.action(1, Action::PropRelease).unwrap();
    assert_eq!(player(&r, 0)["hand_prop"][0], 0);
    r.action(1, Action::PropGrab { prop: 1, point: None }).unwrap();
    assert_eq!(player(&r, 0)["hand_prop"][0], 1);
}
