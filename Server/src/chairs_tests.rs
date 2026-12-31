//! (2.30) The third chair at each of the hall's tables that had two (Server/export_map.py THIRD_CHAIRS): seats that
//! follow the ones out of doors, so no number a 2.29 client knows moves; solid as the other chairs are.
use super::*;

/// The hall's chairs: the thirty of the GLB and the six added after the seats out of doors.
fn hall_chairs(map: &Map) -> Vec<usize> {
    (0..map.seats.len()).filter(|&i| i < MAP_SEATS || map.colliders.iter().any(|c| c.name == format!("Third chair seat {}", i + 1))).collect()
}
fn third(map: &Map) -> Vec<usize> {
    hall_chairs(map).into_iter().filter(|&i| i >= MAP_SEATS).collect()
}
/// Where the chair's back is turned: away from its table (the sitter faces the table).
fn outward(s: &Seat) -> [f32; 2] {
    let yaw = 2. * s.rotation[1].atan2(s.rotation[3]);
    [yaw.sin(), yaw.cos()]
}
/// A room with `guests` guests standing behind the chair `seat` (0.9 m out, side by side).
fn behind(seat: usize, guests: i32) -> Room {
    let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    let m = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let s = &m.seats[seat];
    let o = outward(s);
    for i in 0..guests as usize {
        let side = i as f32 * 0.6;
        map["arrivals"][i] = json!([s.position[0] + o[0] * 0.95 + o[1] * side, 0.55, s.position[2] + o[1] * 0.95 - o[0] * side]);
    }
    let mut r = Room::new("chairs".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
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
fn every_table_in_the_hall_has_three_chairs_and_the_old_numbers_stand() {
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let added = third(&map);
    assert_eq!(added, (41..47).collect::<Vec<_>>(), "six chairs, after the 30 chairs and the 11 seats out of doors");
    for t in &map.tables {
        let around = hall_chairs(&map).into_iter().filter(|&i| {
            let p = map.seats[i].position;
            ((p[0] - t[0]).powi(2) + (p[2] - t[2]).powi(2)).sqrt() < 1.2
        });
        assert_eq!(around.count(), 3, "table at {t:?}");
    }
    for &i in &added {
        let s = &map.seats[i];
        let t = map.tables.iter().map(|t| ((s.position[0] - t[0]).powi(2) + (s.position[2] - t[2]).powi(2)).sqrt()).fold(f32::MAX, f32::min);
        assert!((t - 1.04).abs() < 1e-3 && s.position[1] == 0., "chair {i}: 1.04 m from its table, on the floor (mark half a metre under the seat)");
        // Facing the table: its back is turned the other way.
        let table = map.tables.iter().min_by(|a, b| {
            let d = |t: &&[f32; 3]| (s.position[0] - t[0]).powi(2) + (s.position[2] - t[2]).powi(2);
            d(a).total_cmp(&d(b))
        }).unwrap();
        let o = outward(s);
        let away = [s.position[0] - table[0], s.position[2] - table[2]];
        assert!((o[0] * away[0] + o[1] * away[1]) / 1.04 > 0.999, "chair {i} faces its table");
        // As far from any other chair as the hall's own chairs are from each other (>= 1.3 m between centres).
        for &j in &hall_chairs(&map) {
            if j == i { continue; }
            let q = map.seats[j].position;
            assert!(((s.position[0] - q[0]).powi(2) + (s.position[2] - q[2]).powi(2)).sqrt() > 1.3, "chairs {i} and {j}");
        }
        for name in [format!("Third chair seat {}", i + 1), format!("Third chair back {}", i + 1)] {
            assert_eq!(map.colliders.iter().filter(|c| c.name == name).count(), 1, "{name}");
        }
    }
}

#[test]
fn a_third_chair_is_solid_and_one_sits_on_it_alone_and_gets_up_onto_the_floor() {
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    for seat in third(&map) {
        let mut r = behind(seat, 2);
        let spot = r.map.point(r.map.seats[seat].position);
        // The world collides with the seat the client draws: from above one meets it half a metre up.
        let (_, down) = r.physics.cast_ray(&Ray::new(spot + Vector::Y * 2., Vector::NEG_Y), 3., true, QueryFilter::default()).expect("something under the chair");
        assert!((2. - down - 0.5).abs() < 0.02, "chair {seat}: its seat is {:.3} m up", 2. - down);
        assert_eq!(r.snapshot()["seats"].as_array().unwrap().len(), 51 + 20, "the map's own, then the bar's (bar_place.rs)");
        r.action(1, Action::Sit { seat }).unwrap_or_else(|e| panic!("chair {seat}: {e}"));
        assert_eq!(r.action(2, Action::Sit { seat }).unwrap_err(), "seat_occupied", "chair {seat}: two on one chair");
        assert_eq!(r.action(1, Action::Sit { seat }).unwrap_err(), "already_seated");
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let sat = r.physics.bodies[r.players[&1].body].translation();
        assert!((sat - (spot + Vector::Y * 1.4)).length() < 1e-4, "chair {seat}: sat at {sat:?}");
        let s = r.snapshot();
        assert_eq!((s["players"][0]["seat"].as_u64(), s["seats"][seat].as_i64()), (Some(seat as u64), Some(1)));
        r.action(1, Action::Stand).unwrap_or_else(|e| panic!("standing up from chair {seat}: {e}"));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let p = &r.players[&1];
        let stood = r.physics.bodies[p.body].translation();
        assert!(p.seat.is_none() && r.seats[seat] == 0 && p.grounded, "chair {seat}: up and the chair free");
        assert!((stood.y - 0.85 - r.map.point([0., 0., 0.]).y).abs() < 0.1, "chair {seat}: stood up on the hall's floor at {stood:?}, not on a table or a chair");
        let local = stood - Vector::from_array(r.map.origin);
        assert!(local.x.abs() < 7.2 && local.z.abs() < 7.2, "chair {seat}: still in the hall: {local:?}");
        // Now the other one may sit there (put back behind it: the one who got up may have stepped into them).
        let o = outward(&r.map.seats[seat]);
        let b2 = r.players[&2].body;
        r.physics.bodies[b2].set_translation(spot + Vector::new(o[0] * 0.95, 0.9, o[1] * 0.95), true);
        r.step();
        r.action(2, Action::Sit { seat }).unwrap_or_else(|e| panic!("chair {seat}, second guest: {e}"));
    }
}

#[test]
fn the_world_says_it_has_the_third_chairs() {
    let r = behind(MAP_SEATS + 11, 1);
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("third_chairs")));
}
