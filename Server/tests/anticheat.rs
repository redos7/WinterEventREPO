//! What a hostile client can do to move. It cannot say where it is: it sends
//! a direction of length at most one, a jump flag and a sprint flag, and the
//! server walks the body. These tests are that client trying anyway: floods,
//! every flag at once, the operator's flight input without the role, crouch
//! tricks in the air and props under somebody's feet. The fixture is the
//! entrance hall floor in front of the first arrival anchors.
use red_native_world::world::{Action, Input, Map, PropDef, PropShape, Room, StageRole, envelope_stride};
use red_native_world::physics::Vector;
use serde_json::Value;
use std::sync::Arc;

const ARRIVAL_Z: f32 = -6.84;
const SPRINT: f64 = 5.0;
const JUMP: f64 = 1.474;

fn room(props: Vec<PropDef>, players: i32) -> Room {
    let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    map.props = props;
    map.quest = None;
    let mut r = Room::new("anticheat".into(), Arc::new(map), 1).unwrap();
    r.open = true;
    for actor in 1..=players {
        r.join(actor, format!("p{actor}")).unwrap();
    }
    for _ in 0..red_native_world::ticks(3.) {
        r.step();
    }
    r
}
fn player(r: &Room, index: usize) -> Value {
    r.snapshot()["players"][index].clone()
}
fn at(r: &Room, index: usize) -> [f64; 3] {
    let p = player(r, index);
    [0, 1, 2].map(|k| p["position"][k].as_f64().unwrap())
}
/// Height of the soles: the body's centre is 0.85 m above them standing and 0.5 m crouched.
fn feet(r: &Room, index: usize) -> f64 {
    let p = player(r, index);
    p["position"][1].as_f64().unwrap() - if p["crouched"] == true { 0.5 } else { 0.85 }
}
fn flat(a: [f64; 3], b: [f64; 3]) -> f64 {
    ((a[0] - b[0]).powi(2) + (a[2] - b[2]).powi(2)).sqrt()
}
struct Dice(u64);
impl Dice {
    fn next(&mut self) -> f32 {
        self.0 = self.0.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((self.0 >> 40) as f32) / (1u64 << 24) as f32
    }
}
fn boxed(kind: &str, size: [f32; 3], mass: f32, position: [f32; 3]) -> PropDef {
    PropDef { kind: kind.into(), shape: PropShape::Box { size }, mass, position, rotation: [0., 0., 0., 1.], pushable: true, friction: 0.6, restitution: 0.1 }
}

#[test]
fn a_client_cannot_state_a_position_a_speed_or_a_longer_stride() {
    // The wire format has no place for them, and what it has is bounded.
    for extra in [r#""position":[0,50,0]"#, r#""velocity":[90,0,0]"#, r#""speed":9"#, r#""fly":true"#, r#""teleport":[0,0,0]"#] {
        let line = format!(r#"{{"seq":1,"direction":[0,1],"yaw":0,{extra}}}"#);
        assert!(serde_json::from_str::<Input>(&line).is_err(), "accepted {extra}");
    }
    let mut r = room(vec![], 1);
    let base = Input { seq: 1, ..Default::default() };
    for bad in [
        Input { direction: [3., 0.], ..base.clone() },
        Input { direction: [0.8, 0.8], ..base.clone() },
        Input { direction: [f32::INFINITY, 0.], ..base.clone() },
        Input { vertical: 4., ..base.clone() },
        Input { vertical: f32::NAN, ..base.clone() },
        Input { yaw: f32::NAN, ..base.clone() },
    ] {
        assert_eq!(r.input(1, bad).unwrap_err(), "invalid_input");
    }
}

#[test]
fn flooding_every_flag_never_outruns_a_sprint() {
    for honest in [true, false] {
    let mut r = room(vec![], 1);
    let mut dice = Dice(7);
    let mut seq = 0u32;
    let mut trail = vec![at(&r, 0)];
    let mut fastest_second = 0f64;
    let mut fastest_step = 0f64;
    for step in 0..red_native_world::ticks(80.) {
        // Up to four packets a tick, each a full-length direction, sprinting, with every other
        // flag thrown in: more packets and more flags must not be more distance.
        for _ in 0..1 + (dice.next() * 4.) as u32 {
            seq += 1;
            // Mostly straight runs (the fastest a body can go), with sudden turns.
            let angle = if step % red_native_world::ticks(10.) < red_native_world::ticks(8.) { (step / red_native_world::ticks(10.)) as f32 * 1.7 } else { dice.next() * 6.283 };
            r.input(1, Input {
                seq,
                direction: [angle.cos(), angle.sin()],
                // An honest client looks where its keys take it; a dishonest one may send any
                // heading with any direction, and must gain nothing by it.
                yaw: if honest { angle.cos().atan2(angle.sin()).to_degrees() } else { dice.next() * 360. },
                sprint: true,
                jump: dice.next() < 0.5,
                crouch: dice.next() < 0.03,
                vertical: dice.next() * 2. - 1.,
                pitch: dice.next() * 170. - 85.,
                ..Default::default()
            }).unwrap();
        }
        r.step();
        trail.push(at(&r, 0));
        let n = trail.len();
        fastest_step = fastest_step.max(flat(trail[n - 1], trail[n - 2]) * red_native_world::TICK_HZ as f64);
        let second = red_native_world::ticks(1.) as usize;
        if n > second {
            fastest_second = fastest_second.max(flat(trail[n - 1], trail[n - 1 - second]));
        }
    }
    if honest {
        assert!(fastest_second > 4.0, "the fixture must actually be sprinting: {fastest_second:.2} m in its best second");
    }
    // A sprint is 5 m/s, and crouching out of one is a slide that peaks at 5.4 for a moment (the
    // stock game's own): nothing sent, however often or however turned, covers more ground.
    assert!(fastest_second <= SPRINT + 0.25, "covered {fastest_second:.2} m in one second (honest heading: {honest})");
    assert!(fastest_step <= SPRINT + 0.6, "one step at {fastest_step:.2} m/s (honest heading: {honest})");
    assert_eq!(r.envelope_trips, [0; 2], "ordinary running must never reach the envelope");
    }
}

#[test]
fn a_guest_stays_on_the_ground_whatever_it_presses() {
    let mut r = room(vec![], 1);
    let floor = feet(&r, 0);
    let mut dice = Dice(11);
    let (mut highest, mut jumps, mut rising, mut air, mut last) = (floor, 0, false, 0, floor);
    let minute = red_native_world::ticks(60.) as u32;
    for seq in 1..=minute {
        // Stand still: the flight input an operator uses, a jump press on every other packet,
        // and the posture flipped at random to hunt for a free lift from the capsule change.
        r.input(1, Input { seq, vertical: 1., jump: seq % 2 == 0, crouch: seq > minute / 2 && dice.next() < 0.5, sprint: true, ..Default::default() }).unwrap();
        r.step();
        let vy = player(&r, 0)["velocity"][1].as_f64().unwrap();
        if vy > 3. && !rising {
            jumps += 1;
            // Taken from the ground: the footing ball (0.15 m round the feet) was on it the step before.
            assert!(last - floor <= 0.16, "a jump taken {:.2} m up in the air", last - floor);
        }
        rising = vy > 3.;
        let now = feet(&r, 0);
        last = now;
        if now > floor + 0.05 {
            air += 1;
        }
        highest = highest.max(now);
    }
    assert!(jumps >= 20, "the fixture must actually be jumping: {jumps}");
    assert!(highest - floor <= JUMP + 0.08, "feet reached {:.2} m", highest - floor);
    // The stock jump is 0.69 s in the air, and a press is remembered for a quarter of a second, so
    // a held key jumps again on landing; it is still only ever taken from the ground.
    assert!(air < minute, "never came down");
    assert_eq!(r.envelope_trips, [0; 2], "ordinary jumping must never reach the envelope");
    // The operator's tools are refused to guests and to the other roles alike.
    for role in [StageRole::Guest, StageRole::Host, StageRole::Dj] {
        r.set_role(1, role).unwrap();
        assert_eq!(r.action(1, Action::RoleFlight).unwrap_err(), "operator_required");
        assert!(serde_json::from_str::<Action>(r#"{"action":"role_goto","actor":1}"#).is_ok());
        assert_eq!(r.action(1, serde_json::from_str(r#"{"action":"role_goto","actor":1}"#).unwrap()).unwrap_err(), "operator_required");
        assert_eq!(r.action(1, serde_json::from_str(r#"{"action":"role_follow","actor":1}"#).unwrap()).unwrap_err(), "operator_required");
    }
}

#[test]
fn four_pairs_of_hands_cannot_raise_a_player_on_a_plank() {
    // Player 1 stands on a light plank; everybody else takes hold of it and pulls straight up.
    let plank = boxed("plank", [1.2, 0.15, 1.2], 1., [0., 0.075, ARRIVAL_Z + 1.2]);
    let mut r = room(vec![plank], 5);
    // Hop onto it (walking into a one-kilo plank only shoves it along).
    for seq in 1..=31u32 {
        r.input(1, Input { seq, direction: [0., 0.6], jump: seq < 3, ..Default::default() }).unwrap();
        r.step();
    }
    for seq in 32..=90u32 {
        r.input(1, Input { seq, ..Default::default() }).unwrap();
        r.step();
    }
    let stood = feet(&r, 0);
    assert!(stood > 0.1, "player 1 must be standing on the plank: feet at {stood:.2}");
    let mut holders = 0;
    for actor in 2..=5 {
        // Face the plank from wherever the arrival anchor is.
        let me = at(&r, actor as usize - 1);
        let yaw = (0. - me[0]).atan2((ARRIVAL_Z + 1.2 - 68.) as f64 - me[2]).to_degrees() as f32;
        r.input(actor, Input { seq: 1, yaw, pitch: 35., ..Default::default() }).unwrap();
        r.step();
        if r.action(actor, Action::PropGrab { prop: 0, point: None }).is_ok() {
            r.action(actor, Action::PropDistance { distance: 2.5 }).unwrap();
            holders += 1;
        }
    }
    assert!(holders >= 2, "the fixture needs helpers holding the plank: {holders}");
    let mut highest = stood;
    let mut settled = 0.;
    for seq in 2..=600u32 {
        for actor in 2..=5 {
            let me = at(&r, actor as usize - 1);
            let yaw = (0. - me[0]).atan2((ARRIVAL_Z + 1.2 - 68.) as f64 - me[2]).to_degrees() as f32;
            // Look at the ceiling: the hold point is two and a half metres up.
            let _ = r.input(actor, Input { seq, yaw, pitch: -80., ..Default::default() });
        }
        r.input(1, Input { seq: seq + 100, ..Default::default() }).unwrap();
        r.step();
        highest = highest.max(feet(&r, 0));
        if seq > 500 {
            settled += (feet(&r, 0) - stood) / 100.;
        }
    }
    // The plank rocks under them as the hands take hold (a hand's breadth, depending on where the
    // hop landed), and that is all: they are not carried up, and they end where they stood.
    assert!(highest - stood <= 0.2, "{holders} holders raised a player {:.2} m", highest - stood);
    assert!(settled <= 0.05, "{holders} holders hold a player {settled:.2} m up");
    assert_eq!(r.envelope_trips, [0; 2], "the hold model alone must be enough here");
}

#[test]
fn a_prop_swung_at_a_player_does_not_launch_them() {
    // Player 2 holds a crate at arm's length and whips it back and forth through player 1.
    let crate_ = boxed("crate", [0.4, 0.4, 0.4], 1., [-0.92, 0.2, ARRIVAL_Z + 1.2]);
    let mut r = room(vec![crate_], 2);
    r.input(2, Input { seq: 1, yaw: 0., pitch: 30., ..Default::default() }).unwrap();
    r.step();
    r.action(2, Action::PropGrab { prop: 0, point: None }).unwrap();
    r.action(2, Action::PropDistance { distance: 1. }).unwrap();
    let (start, floor) = (at(&r, 0), feet(&r, 0));
    let (mut furthest, mut highest, mut fastest) = (0f64, floor, 0f64);
    let mut last = start;
    for seq in 2..=900u32 {
        // Player 1 stands half a metre to the right of player 2's line: sweep across them, low and high.
        let yaw = if seq % 12 < 6 { 80. } else { -20. };
        let pitch = if seq % 40 < 20 { 60. } else { -30. };
        r.input(2, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
        r.step();
        let now = at(&r, 0);
        fastest = fastest.max(flat(now, last) * red_native_world::TICK_HZ as f64);
        furthest = furthest.max(flat(now, start));
        highest = highest.max(feet(&r, 0));
        last = now;
    }
    assert!(fastest <= SPRINT, "a swung crate moved a standing player at {fastest:.2} m/s");
    assert!(highest - floor <= 0.5, "a swung crate lifted a standing player {:.2} m", highest - floor);
    assert!(furthest < 6., "a swung crate carried a standing player {furthest:.2} m");
}

#[test]
fn the_envelope_keeps_one_step_inside_what_legs_and_a_train_can_do() {
    let before = Vector::new(1., 2., 3.);
    let (same, tripped) = envelope_stride(before, before + Vector::new(0.12, 0.9, -0.12));
    assert!(!tripped && same == before + Vector::new(0.12, 0.9, -0.12));
    let (kept, tripped) = envelope_stride(before, before + Vector::new(3., 0.4, -4.));
    assert!(tripped);
    let moved = kept - before;
    assert!((Vector::new(moved.x, 0., moved.z).length() - 10. / red_native_world::TICK_HZ as f32).abs() < 1e-4, "one step is a fifth of a metre at most: {moved:?}");
    assert!((moved.x / moved.z + 0.75).abs() < 1e-4 && (moved.y - 0.4).abs() < 1e-4, "direction and height are kept: {moved:?}");
}
