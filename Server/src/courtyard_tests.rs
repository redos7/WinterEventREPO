//! (2.34.46) Logs to sit on round the courtyard fire, a cup before each of the hall's third chairs, and no loose balls by
//! the courtyard's gifts: none of it moves a number an earlier client knows.
use super::*;

const FIRE: [f32; 2] = [-4.9, -18.3];
fn estate() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
/// The four seats round the fire: the last of the map's own (those of the bar come after them, bar.rs).
fn logs(map: &Map) -> std::ops::Range<usize> {
    assert_eq!(map.seats.len(), SEATS_BEFORE_BAR + 20, "the map's seats, then the bar's");
    SEATS_BEFORE_BAR - 4..SEATS_BEFORE_BAR
}
fn from_fire(p: [f32; 3]) -> f32 {
    ((p[0] - FIRE[0]).powi(2) + (p[2] - FIRE[1]).powi(2)).sqrt()
}
/// A room whose first guests stand behind the logs, one behind each.
fn by_the_fire(guests: i32) -> Room {
    let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    let m = estate();
    for (i, seat) in logs(&m).enumerate() {
        let p = m.seats[seat].position;
        let k = (from_fire(p) + 0.95) / from_fire(p);
        map["arrivals"][i] = json!([FIRE[0] + (p[0] - FIRE[0]) * k, 0.95, FIRE[1] + (p[2] - FIRE[1]) * k]);
    }
    let mut r = Room::new("fire".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
    r.open = true;
    for actor in 1..=guests {
        r.join(actor, format!("guest {actor}")).unwrap();
    }
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    r
}
#[test]
fn four_guests_sit_round_the_fire_facing_it_and_get_up_clear_of_it() {
    let mut r = by_the_fire(4);
    let seats: Vec<usize> = logs(&r.map).collect();
    assert_eq!(seats, [47, 48, 49, 50], "after the 47 seats an earlier client knows");
    for (i, &seat) in seats.iter().enumerate() {
        r.action(i as i32 + 1, Action::Sit { seat }).unwrap_or_else(|e| panic!("log {seat}: {e}"));
    }
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    for (i, &seat) in seats.iter().enumerate() {
        let s = &r.map.seats[seat];
        let p = &r.players[&(i as i32 + 1)];
        assert!(p.seat == Some(seat) && r.seats[seat] == i as i32 + 1);
        // The sitter looks away from the seat's back, as in the chairs.
        let yaw = 2. * s.rotation[1].atan2(s.rotation[3]);
        let (look, to) = ([-yaw.sin(), -yaw.cos()], [FIRE[0] - s.position[0], FIRE[1] - s.position[2]]);
        let cos = (look[0] * to[0] + look[1] * to[1]) / from_fire(s.position);
        assert!(cos > 0.999, "log {seat} faces the fire: cos {cos}");
        // An arm's length between neighbours in costume.
        for &other in seats.iter().filter(|&&o| o != seat) {
            let o = r.map.seats[other].position;
            assert!((o[0] - s.position[0]).hypot(o[2] - s.position[2]) > 1.9, "logs {seat} and {other}");
        }
    }
    for (i, &seat) in seats.iter().enumerate() {
        r.action(i as i32 + 1, Action::Stand).unwrap_or_else(|e| panic!("up from log {seat}: {e}"));
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let at = r.physics.bodies[r.players[&(i as i32 + 1)].body].translation() - Vector::from_array(r.map.origin);
        let far = from_fire(at.to_array());
        assert!(far > 1.45 && (at.y - 0.85).abs() < 0.2 && r.players[&(i as i32 + 1)].seat.is_none(), "up from log {seat}: {at:?}, {far:.2} m from the fire");
    }
}
#[test]
fn one_walks_in_between_the_logs_and_all_the_way_round() {
    // Standing capsules round the fire inside the ring of logs, through each gap, and round the outside.
    let r = by_the_fire(0);
    let free = |x: f32, z: f32| {
        r.physics.intersect_shape(Pose::from_translation(r.map.point([x, 0.90, z])), standing().as_ref(), QueryFilter::default()).next().is_none()
    };
    let ring = |degrees: f32, reach: f32| {
        let t = degrees.to_radians();
        free(FIRE[0] + reach * t.cos(), FIRE[1] + reach * t.sin())
    };
    for degrees in (0..360).step_by(5) {
        assert!(ring(degrees as f32, 1.52), "inside the ring at {degrees}");
    }
    for gap in [60., 120., 176., 240., 270., 300.] {
        for reach in [1.6, 1.9, 2.2, 2.5] {
            assert!(ring(gap, reach), "the gap at {gap}, {reach} m out");
        }
    }
    // The paved walks: the cross walk south of the fire and the lanes to either side.
    for i in 0..60 {
        assert!(free(-8. + i as f32 * 0.25, -20.66), "the cross walk");
    }
    for i in 0..20 {
        assert!(free(-9., -19.4 + i as f32 * 0.2) && free(0., -21. + i as f32 * 0.2), "the lanes");
    }
}
#[test]
fn as_many_guests_arrive_and_none_of_them_among_the_logs() {
    let map = estate();
    // The places found among the courtyard's things, against the ones found before the logs stood there.
    let mut old: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    old["colliders"].as_array_mut().unwrap().retain(|c| c["name"] != "Grounds court firewood" && !(c["name"] == "Grounds LogSeat" && c["center"][2].as_f64().unwrap() < 0.));
    for z in [-19.68, -16.92] {
        old["colliders"].as_array_mut().unwrap().push(json!({"name": "Fireside log", "center": [-4.9, 0.27, z], "size": [1.52, 0.54, 0.44], "yaw": 0.}));
    }
    old.as_object_mut().unwrap().remove("third_drinks");
    let old = Map::read(&serde_json::to_vec(&{
        for i in 7..10 {
            old["props"][i]["kind"] = json!("snowball");
        }
        old
    }).unwrap()).unwrap();
    let mut full = (map.clone(), old);
    full.0.overflow();
    full.1.overflow();
    assert_eq!(full.0.arrivals.len(), full.1.arrivals.len());
    for at in &full.0.arrivals {
        // (The paved walk past the fire is 2.3 m off it, on the open side.)
        assert!(from_fire(*at) > 2.25, "nobody arrives in the ring of logs: {at:?}");
    }
}
#[test]
fn the_third_chairs_cups_shift_nothing_and_no_ball_lies_by_the_gifts() {
    let map = estate();
    // The same map as it was: without the new cups their places are not needed.
    let kinds: Vec<&str> = map.props.iter().map(|p| p.kind.as_str()).collect();
    assert_eq!(map.props.len(), MAX_PROPS);
    assert_eq!(map.third_cups, [7, 8, 9, 176, 253, 254]);
    assert_eq!((map.first_cup, map.first_lump), (105, 141));
    assert!(kinds[141..176].iter().all(|k| *k == "snow_lump") && kinds[177].starts_with("festive_"));
    assert_eq!(kinds.iter().filter(|k| **k == "festive_train_ticket").count(), 6);
    assert_eq!(kinds.iter().position(|k| *k == "festive_train_ticket"), Some(247));
    let near = |p: &PropDef| p.position[0] < -7. && p.position[0] > -11.5 && p.position[2] < -19.5 && p.position[2] > -23.;
    let heap: Vec<&str> = map.props.iter().filter(|p| near(p)).map(|p| p.kind.as_str()).collect();
    assert_eq!(heap, ["gift", "gift", "gift", "gift", "trunk", "keg", "crate"]);
    // The curling and range balls of the quest rooms stay.
    assert_eq!(kinds.iter().filter(|k| **k == "snowball").count(), 4);
    let r = Room::new("cups".into(), Arc::new(map), 1).unwrap();
    assert_eq!(r.drinks.len(), 54);
    let s = r.snapshot();
    for (i, d) in s["drinks"].as_array().unwrap().iter().enumerate() {
        let prop = d["prop"].as_u64().unwrap() as usize;
        assert_eq!(r.map.props[prop].kind, CUP_KINDS[i % 6], "drink {i}: clients take its kind from its number");
        assert_eq!(d["sips"], 3);
    }
    // Every table has three cups, no two of a kind, and room between them.
    for t in &r.map.tables {
        let mut on: Vec<(usize, [f32; 3])> = (0..r.drinks.len()).filter(|&d| r.map.table_drink(d)).map(|d| (d % 6, r.map.props[r.drinks[d].prop].position))
            .filter(|(_, p)| (p[0] - t[0]).hypot(p[2] - t[2]) < 0.9).collect();
        assert_eq!(on.len(), 3, "table {t:?}");
        for i in 0..3 {
            let (a, b) = (on[i].1, on[(i + 1) % 3].1);
            assert!((a[0] - b[0]).hypot(a[2] - b[2]) > 0.5);
        }
        on.sort_by_key(|c| c.0);
        on.dedup_by_key(|c| c.0);
        assert_eq!(on.len(), 3, "three kinds on table {t:?}");
    }
    // The stall's stock and the gift cups are put away; the tables' are not.
    for d in 0..54 {
        assert_eq!(r.physics.bodies[r.props[r.drinks[d].prop].body].is_fixed(), (30..48).contains(&d), "drink {d}");
    }
}
#[test]
fn a_third_chairs_cup_left_empty_elsewhere_is_back_and_full() {
    let mut r = by_the_fire(1);
    for d in 48..54 {
        let home = r.props[r.drinks[d].prop].home.translation;
        r.drinks[d].sips = 0;
        let body = r.props[r.drinks[d].prop].body;
        r.physics.bodies[body].set_position(Pose::from_translation(home + Vector::new(0.12, 0.02, 0.)), true);
    }
    for _ in 0..(CUP_TIDY_TICKS + 60) {
        r.step();
    }
    for d in 48..54 {
        let body = &r.physics.bodies[r.props[r.drinks[d].prop].body];
        assert!(r.drinks[d].sips == CUP_SIPS && body.is_dynamic(), "cup {d}: {} sips", r.drinks[d].sips);
        assert!(body.translation().distance(r.props[r.drinks[d].prop].home.translation) < 0.05, "cup {d} at its place");
    }
}
#[test]
fn an_evening_saved_before_loads_with_the_new_cups_and_logs() {
    let mut old: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    // The map as it was: 47 seats, no third cups, balls by the gifts.
    old["seats"].as_array_mut().unwrap().truncate(47);
    old.as_object_mut().unwrap().remove("third_drinks");
    for i in 7..10 {
        old["props"][i]["kind"] = json!("snowball");
    }
    let mut before = Room::new("evening".into(), Arc::new(Map::read(&serde_json::to_vec(&old).unwrap()).unwrap()), 1).unwrap();
    before.open = true;
    before.join(1, "guest".into()).unwrap();
    for _ in 0..50 {
        before.step();
    }
    let saved = serde_json::to_vec(&before.saved()).unwrap();
    let after = Room::restore(serde_json::from_slice(&saved).unwrap(), Arc::new(estate()), 2).unwrap();
    assert_eq!((after.drinks.len(), after.seats.len(), after.props.len()), (54, 51 + 20, MAX_PROPS));
    assert_eq!(serde_json::to_value(after.saved()).unwrap()["evening"], serde_json::from_slice::<Value>(&saved).unwrap()["evening"]);
}
