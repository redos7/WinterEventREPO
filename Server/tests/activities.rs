use red_native_world::physics::*;
use red_native_world::{
    activities::{Activities, Track},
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
    let p = t.at(a.progress - 5.3) + Vector::Y * 1.3;
    a.board(&m, 2, p, 0).unwrap();
    assert!(a.board(&m, 3, p, 0).is_err());
    a.speed = 1.;
    assert_eq!(a.release(2).unwrap_err(), "train_moving");
    a.restore();
    assert_eq!(a.berths, [0; 20]);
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
    // Sent home or south from anywhere on the line: it arrives once and stays.
    for (direction, from, target) in [(1i8, 100f32, 0f32), (1, 250., 0.), (-1, 0., t.south), (-1, 200., t.south)] {
        let mut a = Activities { direction, progress: from, ..Default::default() };
        let mut travelled = 0.;
        for tick in 1..red_native_world::ticks(200.) {
            a.step(&m, tick);
            travelled += a.speed / red_native_world::TICK_HZ as f32;
        }
        assert!(a.speed == 0. && t.delta(a.progress, target).abs() < 0.06, "direction {direction} from {from}: at {} moving {}", a.progress, a.speed);
        assert!((travelled - t.ahead(from, target)).abs() < 0.2, "no extra lap: {travelled} for {}", t.ahead(from, target));
    }
    // The round trip: south, a short stop, home, and then it waits there.
    let mut a = Activities { direction: -2, ..Default::default() };
    let (mut waited, mut left_south) = (0, false);
    for tick in 1..red_native_world::ticks(200.) {
        a.step(&m, tick);
        if a.speed == 0. && t.delta(a.progress, t.south).abs() < 0.06 {
            waited += 1;
        }
        left_south |= waited > 0 && a.speed > 1.;
    }
    assert!((red_native_world::ticks(115. / 30.)..=red_native_world::ticks(130. / 30.)).contains(&waited), "four seconds at the south platform: {waited} ticks");
    assert!(left_south && a.direction == 1 && a.speed == 0. && t.delta(a.progress, 0.).abs() < 0.06, "home again: {} {}", a.progress, a.speed);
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
