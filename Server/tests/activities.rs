use red_native_world::physics::*;
use red_native_world::{
    activities::{Activities, Track, TRAIN_CARS},
    world::Map,
};
use serde_json::{Value, json};
fn map() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
fn edit(
    a: &mut Activities,
    m: &Map,
    actor: i32,
    pos: [f32; 3],
    thirtieths: u64,
    key: &str,
    value: Value,
) -> Result<(), String> {
    // (These were written in the ticks of the 2.18 world, thirty a second.)
    let tick = red_native_world::ticks(thirtieths as f64 / 30.);
    let full = format!("StarlightCabaret.{key}");
    let old = a.properties(tick)[&full].clone();
    a.intent(m, actor, Vector::from_array(pos), tick, &full, &old, &value)
}
#[test]
fn stage_distance_and_compare_exchange() {
    let m = map();
    let mut a = Activities::default();
    assert_eq!(
        edit(&mut a, &m, 2, [100., 0., 100.], 1, "v1.light", json!(false)).unwrap_err(),
        "out_of_reach"
    );
    edit(&mut a, &m, 2, m.microphone, 1, "v1.light", json!(false)).unwrap();
    assert!(a.dim);
    assert_eq!(
        a.intent(
            &m,
            3,
            Vector::from_array(m.microphone),
            1,
            "StarlightCabaret.v1.light",
            &json!(true),
            &json!(true)
        )
        .unwrap_err(),
        "state_changed"
    );
    assert!(
        a.intent(
            &m,
            2,
            Vector::ZERO,
            1,
            "is_open",
            &Value::Null,
            &json!(true)
        )
        .is_err()
    );
}
#[test]
fn gift_ownership_and_departure_cleanup() {
    let m = map();
    let mut a = Activities::default();
    edit(&mut a, &m, 2, m.gifts[0], 1, "v1.gift0", json!(-2)).unwrap();
    assert!(edit(&mut a, &m, 3, m.gifts[0], 1, "v1.gift0", json!(-3)).is_err());
    assert!(edit(&mut a, &m, 2, m.gifts[1], 1, "v1.gift1", json!(-2)).is_err());
    assert!(edit(&mut a, &m, 2, m.gifts[0], 1, "v1.gift0", json!(1)).is_err());
    edit(&mut a, &m, 2, m.tables[0], 1, "v1.gift0", json!(1)).unwrap();
    edit(&mut a, &m, 3, m.tables[0], 1, "v1.gift0", json!(-3)).unwrap();
    a.detach(3);
    assert_eq!(a.gifts[0], 0);
}
#[test]
fn dispatch_clues_and_server_timestamps() {
    let m = map();
    let mut a = Activities::default();
    assert_eq!(
        edit(&mut a, &m, 2, m.seal_buttons[1], 900, "post.lock", json!(1)).unwrap_err(),
        "missing_clues"
    );
    for (i, k) in ["letter", "tag", "atlas"].iter().enumerate() {
        edit(
            &mut a,
            &m,
            2,
            m.post_clues[i],
            900,
            &format!("post.{k}"),
            json!(1),
        )
        .unwrap();
    }
    for (i, b) in [1, 0, 2].iter().enumerate() {
        edit(
            &mut a,
            &m,
            2,
            m.seal_buttons[*b],
            900,
            "post.lock",
            json!(i + 1),
        )
        .unwrap();
    }
    assert_eq!(a.post[3], 3);
    assert_eq!(a.post[4], 30000);
    assert!(
        edit(
            &mut a,
            &m,
            2,
            m.seal_buttons[0],
            901,
            "post.music",
            json!(i32::MAX)
        )
        .is_err()
    );
    edit(
        &mut a,
        &m,
        2,
        m.seal_buttons[0],
        1200,
        "post.music",
        json!(i32::MAX),
    )
    .unwrap();
    assert_eq!(a.post[4], 40000);
    assert!(edit(&mut a, &m, 2, m.telescope, 1200, "post.sky", json!(123)).is_err());
}
#[test]
fn festival_never_skips_the_melody() {
    let m = map();
    let mut a = Activities::default();
    assert!(
        edit(
            &mut a,
            &m,
            1,
            m.festival_stations[0],
            1,
            "v1.festival",
            json!(5)
        )
        .is_err()
    );
    edit(
        &mut a,
        &m,
        1,
        m.festival_stations[0],
        1,
        "v1.festival",
        json!(1),
    )
    .unwrap();
    for (state, bell) in [(2, 0), (3, 2), (4, 1)] {
        let mut p = m.festival_stations[1];
        p[0] += (bell as f32 - 1.) * 0.92;
        edit(&mut a, &m, 1, p, 1, "v1.festival", json!(state)).unwrap();
    }
    edit(
        &mut a,
        &m,
        1,
        m.festival_stations[2],
        1,
        "v1.festival",
        json!(5),
    )
    .unwrap();
    assert_eq!(a.festival, 5);
}
#[test]
fn rail_gate_requires_puzzle_and_cooldown() {
    let m = map();
    let mut a = Activities::default();
    assert!(
        edit(
            &mut a,
            &m,
            2,
            m.rail_stations[4],
            60,
            "rail.trip",
            json!(999)
        )
        .is_err()
    );
    edit(
        &mut a,
        &m,
        2,
        m.rail_stations[0],
        60,
        "rail.ticket",
        json!(1),
    )
    .unwrap();
    for (i, k) in ["west", "north", "east"].iter().enumerate() {
        edit(
            &mut a,
            &m,
            2,
            m.rail_stations[i + 1],
            60,
            &format!("rail.{k}"),
            json!(1),
        )
        .unwrap();
    }
    edit(
        &mut a,
        &m,
        2,
        m.rail_stations[4],
        60,
        "rail.trip",
        json!(999),
    )
    .unwrap();
    assert_eq!(a.rail[4], 2000);
    assert_eq!(a.rail[5], 2000);
    assert!(edit(&mut a, &m, 2, m.rail_stations[1], 60, "rail.west", json!(0)).is_err());
    assert!(
        edit(
            &mut a,
            &m,
            2,
            m.rail_stations[4],
            61,
            "rail.trip",
            json!(999)
        )
        .is_err()
    );
    edit(
        &mut a,
        &m,
        2,
        m.rail_stations[5],
        61,
        "rail.globe",
        json!(999),
    )
    .unwrap();
    // (61 thirtieths of a second is tick 102 at 50 Hz: 2.04 s on the clock.)
    assert_eq!(a.rail[6], 2040);
}
#[test]
fn encore_clock_is_server_owned_and_requires_three_rows() {
    let m = map();
    let mut a = Activities::default();
    for (i, k) in ["front", "middle", "back"].iter().enumerate() {
        edit(
            &mut a,
            &m,
            2,
            m.tables[i * 4],
            300,
            &format!("encore.{k}"),
            json!(i32::MAX),
        )
        .unwrap();
    }
    assert_eq!(a.encore, [10000; 4]);
    assert!(edit(&mut a, &m, 2, m.tables[0], 301, "encore.front", json!(1)).is_err());
}
#[test]
fn train_motion_occupancy_and_restore_are_native() {
    let m = map();
    let mut a = Activities::default();
    let t = Track::new(&m);
    let platform = (t.at(-5.3) + Vector::new(-3.23, 1., 0.)).to_array();
    edit(&mut a, &m, 2, platform, 1, "loop.direction", json!(-2)).unwrap();
    for tick in 1..1 + red_native_world::ticks(40.) {
        a.step(&m, tick);
    }
    assert!(a.progress > 0.);
    assert!(a.speed <= 4.6);
    assert!(a.board(&m, 2, Vector::ZERO, 0).is_err());
    a.direction = 0;
    a.speed = 0.;
    let p = t.coach(Activities::car_at(a.progress, 0)).0 + Vector::Y * 1.3;
    a.board(&m, 2, p, 0).unwrap();
    assert!(a.board(&m, 3, p, 0).is_err());
    a.speed = 1.;
    assert_eq!(a.release(2).unwrap_err(), "train_moving");
    a.restore();
    assert_eq!(a.berths, [0; 20]);
}
#[test]
fn train_coach_canopies_clear_one_another_for_a_full_lap() {
    let m = map();
    let track = Track::new(&m);
    // The full canopy envelope including the trim. The projected half-extent of a
    // rectangle along a separating axis is the sum of the two projected edges.
    let extent = |turn: Rotation, axis: Vector| {
        1.055 * (turn * Vector::X).dot(axis).abs() + 2.20 * (turn * Vector::Z).dot(axis).abs()
    };
    // Every adjacent pair follows the same line. Sweep at 2 cm intervals, including the seam.
    for i in 0..=(track.length / 0.02).ceil() as usize {
        let progress = i as f32 * 0.02;
        let s = Activities::car_at(progress, 0);
        let (a, qa) = track.coach(s);
        let (b, qb) = track.coach(Activities::car_at(progress, 1));
        assert!((a.y - track.at(s).y).abs() < 1e-5 && (qa * Vector::Y).distance(Vector::Y) < 1e-5);
        let gap = [qa * Vector::X, qa * Vector::Z, qb * Vector::X, qb * Vector::Z]
            .into_iter()
            .map(|axis| (b - a).dot(axis).abs() - extent(qa, axis) - extent(qb, axis))
            .fold(f32::NEG_INFINITY, f32::max);
        assert!(gap > 0.05, "coach canopy gap {gap:.3} m at {s:.2} m");

        // Inside a bend the decks can pinch a jumping player and launch them
        // upward. Allow the 40 cm capsule and two 1 cm contact offsets per side.
        let delta = Vector::new(b.x - a.x, 0., b.z - a.z);
        let axis = delta.normalize();
        let deck = |q: Rotation| {
            0.81 * (q * Vector::X).dot(axis).abs() + 2.21 * (q * Vector::Z).dot(axis).abs()
        };
        let clearance = delta.length() - deck(qa) - deck(qb);
        assert!(clearance > 0.44, "coach deck gap {clearance:.3} m at {s:.2} m");
    }
}
#[test]
fn express_holds_the_bend_limit_until_the_last_coach_is_round_it() {
    let m = map();
    let t = Track::new(&m);
    let mut a = Activities { direction: -2, ..Default::default() };
    let mut cleared = [false; TRAIN_CARS + 1];
    let (mut cruised, mut returned) = (false, false);
    for tick in 1..red_native_world::ticks(100.) {
        let before = a.speed;
        a.step(&m, tick);
        let acceleration = (a.speed - before) * red_native_world::TICK_HZ as f32;
        assert!((-2.351..=1.251).contains(&acceleration));
        for (deck, seen) in cleared.iter_mut().enumerate() {
            let s = if deck == 0 { a.progress } else { Activities::car_at(a.progress, deck - 1) };
            if (30.0..32.5).contains(&s) {
                assert!(a.speed <= 2.66, "deck {deck} at {s} m, speed {}", a.speed);
                *seen = true;
            }
        }
        cruised |= (80.0..100.0).contains(&a.progress) && a.speed > 4.59;
        if (260.0..271.0).contains(&a.progress) {
            assert!(a.speed <= 3.11);
            returned = true;
        }
        if a.idle(&m) { break; }
    }
    assert!(cleared.into_iter().all(|seen| seen) && cruised && returned && a.idle(&m));
}
#[test]
fn express_reverser_is_operable_from_beside_the_handle() {
    let m = map();
    let t = Track::new(&m);
    for progress in [0., 120., 230.] {
        let mut a = Activities { progress, ..Default::default() };
        let beside = |z| (t.at(progress) + t.frame(progress) * Vector::new(-1.85, 0.86, z)).to_array();
        edit(&mut a, &m, 2, beside(2.54), 1, "loop.direction", json!(-2)).unwrap();
        assert_eq!(edit(&mut a, &m, 2, beside(-1.5), 2, "loop.direction", json!(0)).unwrap_err(), "out_of_reach");
        assert_eq!(a.direction, -2);
    }
}
#[test]
fn train_stops_at_the_station_it_is_sent_to() {
    let m = map();
    let t = Track::new(&m);
    // Sent off from anywhere on the line, by any order a client ever had (or a save holds): it comes home once and stays.
    for (direction, from, target) in [(1i8, 100f32, 0f32), (1, 250., 0.), (-2, 200., 0.), (-1, 100., 0.), (-1, t.south, 0.), (-2, t.south, 0.)] {
        let mut a = Activities { direction, progress: from, ..Default::default() };
        let mut travelled = 0.;
        for tick in 1..red_native_world::ticks(200.) {
            a.step(&m, tick);
            travelled += a.speed / red_native_world::TICK_HZ as f32;
        }
        assert!(a.speed == 0. && t.delta(a.progress, target).abs() < 0.06, "direction {direction} from {from}: at {} moving {}", a.progress, a.speed);
        assert!((travelled - t.ahead(from, target)).abs() < 0.2, "no extra lap: {travelled} for {}", t.ahead(from, target));
    }
    // The round: a whole lap from the platform without a stop, and then it waits there. The old order for the halt is the same.
    for order in [-2, -1] {
        let mut a = Activities::default();
        let handle = (t.at(0.) + t.frame(0.) * Vector::new(-1.85, 0.86, 2.54)).to_array();
        edit(&mut a, &m, 2, handle, 1, "loop.direction", json!(order)).unwrap();
        let (mut travelled, mut slowest, mut told) = (0., f32::MAX, 0.);
        for tick in 1..red_native_world::ticks(200.) {
            a.step(&m, tick);
            travelled += a.speed / red_native_world::TICK_HZ as f32;
            if (15.0..t.length - 15.).contains(&travelled) {
                slowest = slowest.min(a.speed);
            }
            if a.direction < 0 {
                told = a.progress;
            }
        }
        assert!((travelled - t.length).abs() < 0.2, "one lap: {travelled} of {}", t.length);
        assert!(slowest > 2.6, "no stop, only the bends: {slowest}");
        assert!(told < 2.2, "older clients are told the way home before they would brake for the halt: {told}");
        assert!(a.direction == 1 && a.speed == 0. && t.delta(a.progress, 0.).abs() < 0.06, "home again: {} {}", a.progress, a.speed);
    }
    // Nobody can call it from where the halt was.
    let mut a = Activities::default();
    let halt = (t.at(Activities::car_at(t.south, 0)) + Vector::new(-3.23, 1.14, 0.)).to_array();
    assert_eq!(edit(&mut a, &m, 2, halt, 1, "loop.direction", json!(-2)).unwrap_err(), "out_of_reach");
}
#[test]
fn invalid_saved_state_and_metadata_fail_closed() {
    let m = map();
    let mut a = Activities::default();
    a.post[3] = 4;
    assert!(a.validate(&m).is_err());
    let mut data = serde_json::from_slice::<Value>(include_bytes!("../data/cabaret.json")).unwrap();
    data["express_path"][1] = data["express_path"][0].clone();
    assert!(Map::read(&serde_json::to_vec(&data).unwrap()).is_err());
}
#[test]
fn shared_room_cues_follow_accepted_actions_and_clear_on_restore() {
    let m = map();
    let mut a = Activities::default();
    let prop =
        |a: &Activities, k: &str| a.properties(900)[&format!("StarlightCabaret.{k}")].clone();
    let dial = [-2.03, 1.1, -8.8];
    edit(&mut a, &m, 1, dial, 30, "parlour.dial", json!(1)).unwrap();
    let route = prop(&a, "parlour.dial");
    assert_eq!(route, json!([1, 1000]));
    // A second player racing the same turn cannot replace an accepted choice.
    assert!(
        a.intent(
            &m,
            2,
            Vector::from_array(dial),
            80,
            "StarlightCabaret.parlour.dial",
            &json!([0, 0]),
            &json!(1)
        )
        .is_err()
    );
    assert!(edit(&mut a, &m, 2, [0., 1., -20.], 60, "parlour.dial", json!(1)).is_err());
    assert_eq!(prop(&a, "parlour.dial"), route);
    edit(&mut a, &m, 2, dial, 60, "parlour.dial", json!(1)).unwrap();
    assert_eq!(prop(&a, "parlour.dial"), json!([2, 2000]));

    let middle = m.festival_stations[1];
    edit(&mut a, &m, 1, middle, 90, "v1.festival", json!(0)).unwrap();
    assert_eq!(prop(&a, "cue.bell1"), 3000);
    edit(
        &mut a,
        &m,
        2,
        m.festival_stations[0],
        120,
        "v1.festival",
        json!(1),
    )
    .unwrap();
    assert_eq!(prop(&a, "cue.workshop"), 4000);
    // A wrong note rings even when the melody stays at step one.
    edit(&mut a, &m, 1, middle, 150, "v1.festival", json!(1)).unwrap();
    assert_eq!(prop(&a, "cue.bell1"), 5000);
    assert!(edit(&mut a, &m, 1, middle, 180, "v1.festival", json!(2)).is_err());
    assert_eq!(prop(&a, "cue.bell1"), 5000);
    assert!(edit(&mut a, &m, 1, middle, 180, "cue.bell1", json!(17)).is_err());

    for (i, key) in ["post.letter", "post.tag", "post.atlas"].iter().enumerate() {
        edit(&mut a, &m, 1, m.post_clues[i], 180, key, json!(1)).unwrap();
    }
    edit(&mut a, &m, 2, m.post_clues[0], 210, "post.letter", json!(1)).unwrap();
    assert_eq!(prop(&a, "cue.letter"), 7000);
    edit(&mut a, &m, 1, m.seal_buttons[0], 240, "post.lock", json!(0)).unwrap();
    assert_eq!(prop(&a, "cue.seal0"), 8000);
    edit(&mut a, &m, 2, m.seal_buttons[1], 270, "post.lock", json!(1)).unwrap();
    assert_eq!(prop(&a, "cue.seal1"), 9000);
    edit(&mut a, &m, 2, m.telescope, 300, "post.bearing", json!(1)).unwrap();
    assert_eq!(prop(&a, "cue.scope"), 10000);
    for actor in 1..=2 {
        edit(
            &mut a,
            &m,
            actor,
            m.rail_stations[0],
            300 + actor as u64 * 30,
            "rail.ticket",
            json!(1),
        )
        .unwrap();
    }
    assert_eq!(prop(&a, "cue.rail0"), 12000);
    for (i, key) in ["rail.west", "rail.north", "rail.east"].iter().enumerate() {
        edit(&mut a, &m, 2, m.rail_stations[i + 1], 390, key, json!(1)).unwrap();
        assert_eq!(prop(&a, &format!("cue.rail{}", i + 1)), 13000);
    }
    a.restore();
    assert_eq!(prop(&a, "parlour.dial"), json!([0, 0]));
    assert_eq!(prop(&a, "rail.ticket"), 1);
    assert_eq!(prop(&a, "post.lock"), 1);
    assert!(
        a.properties(900)
            .iter()
            .all(|(k, v)| !k.starts_with("StarlightCabaret.cue.") || v == 0)
    );
}
