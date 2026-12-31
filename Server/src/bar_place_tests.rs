//! The bar «Полярная звезда» (bar_place.rs): in and out by both its ways, its seats, the plot under it, and nothing an earlier client or save counts by moves.
use super::*;

fn estate() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
/// A room whose guests stand at the places given (the estate's metres). (Put there one by one: those who arrive close together are given other places.)
fn room(at: &[[f32; 2]]) -> Room {
    let mut r = Room::new("bar".into(), Arc::new(estate()), 1).unwrap();
    r.open = true;
    for (i, p) in at.iter().enumerate() {
        let actor = i as i32 + 1;
        r.join(actor, format!("guest {actor}")).unwrap();
        let to = r.map.point([p[0], 0.95, p[1]]);
        r.warp(actor, to, None);
    }
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    r
}
fn place(r: &Room, actor: i32) -> Vector {
    r.physics.bodies[r.players[&actor].body].translation() - r.map.point([0.; 3]) - Vector::Y * 0.85
}
/// Walks straight at each point in turn, as a guest who holds one key does; false if he is not there within eight seconds.
fn walk(r: &mut Room, actor: i32, seq: &mut u32, way: &[[f32; 2]]) -> bool {
    for to in way {
        let mut there = false;
        for _ in 0..crate::ticks(8.) {
            let p = place(r, actor);
            let (dx, dz) = (to[0] - p.x, to[1] - p.z);
            let far = dx.hypot(dz);
            if far < 0.25 {
                there = true;
                break;
            }
            *seq += 1;
            r.input(actor, Input { seq: *seq, direction: [dx / far, dz / far], yaw: dx.atan2(dz).to_degrees(), ..Default::default() }).unwrap();
            r.step();
        }
        if !there {
            return false;
        }
    }
    true
}

#[test]
fn the_map_keeps_its_name_and_its_numbers() {
    let raw: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    let m = estate();
    assert_eq!(m.glb_sha256, raw["glb_sha256"], "saves and guests compare this at the door");
    assert_eq!(raw["seats"].as_array().unwrap().len(), SEATS_BEFORE_BAR);
    // The seats an earlier client knows keep their numbers and (but for two benches that made way) their places:
    // the one where the bar stands (37, 38: bar.json) and the one on the great tree's square (39, 40: great_tree.json); the mod carries both by the same plans.
    let went: Vec<usize> = raw["seats"].as_array().unwrap().iter().enumerate().filter(|(i, s)| m.seats[*i].position != serde_json::from_value::<[f32; 3]>(s["position"].clone()).unwrap()).map(|(i, _)| i).collect();
    assert_eq!((went, m.seats.len()), (vec![37, 38, 39, 40], SEATS_BEFORE_BAR + bar_plan().seats.len()));
    // The file the models are built from is the same as the one the world reads.
    if let Ok(authored) = std::fs::read_to_string(concat!(env!("CARGO_MANIFEST_DIR"), "/../Authoring/Bar/bar.json")) {
        assert_eq!(authored, include_str!("../data/bar.json"), "run Authoring/Bar/plan.py");
    }
}

#[test]
fn from_the_hall_through_the_glass_wall_and_out_into_the_snow_and_back() {
    let mut r = room(&[[6.9, -3.1]]);
    let mut seq = 0;
    assert_eq!(evening_place(place(&r, 1) + Vector::Y * 0.85), "hall");
    assert!(walk(&mut r, 1, &mut seq, &[[7.0, -1.75], [8.1, -1.3], [9.6, -1.3]]), "into the bar: he stands at {:?}", place(&r, 1));
    assert_eq!(evening_place(place(&r, 1) + Vector::Y * 0.85), "bar");
    assert!(place(&r, 1).y.abs() < 0.08, "on its floor, not on the snow under it: {:?}", place(&r, 1));
    assert!(walk(&mut r, 1, &mut seq, &[[12.0, -1.1], [14.3, -1.5], [14.5, -3.2], [15.0, -4.0], [16.6, -4.0], [18.2, -4.0], [20.2, -4.0]]), "out by the street door: {:?}", place(&r, 1));
    assert!(place(&r, 1).y < -0.15, "down the steps onto the snow: {:?}", place(&r, 1));
    assert!(walk(&mut r, 1, &mut seq, &[[18.2, -4.0], [16.4, -4.0]]), "up the steps and in again: {:?}", place(&r, 1));
}

#[test]
fn a_bartender_gets_behind_his_counter_and_along_all_of_it() {
    let mut r = room(&[[9.2, -0.4]]);
    let mut seq = 0;
    assert!(!behind_bar(place(&r, 1)));
    assert!(walk(&mut r, 1, &mut seq, &[[9.18, 1.2], [9.2, 2.6], [12.0, 2.75], [14.7, 2.8]]), "{:?}", place(&r, 1));
    assert!(behind_bar(place(&r, 1)));
    // Nobody walks through the counter to him.
    let mut r = room(&[[12.3, 0.05]]);
    let mut seq = 0;
    assert!(!walk(&mut r, 1, &mut seq, &[[12.3, 2.7]]) && place(&r, 1).z < 1.2, "{:?}", place(&r, 1));
}

#[test]
fn one_sits_on_every_seat_of_the_bar_and_gets_up_inside_it() {
    let m = estate();
    for seat in SEATS_BEFORE_BAR..m.seats.len() {
        let at = m.seats[seat].position;
        let plan = &bar_plan().seats[seat - SEATS_BEFORE_BAR];
        let f = plan.face.to_radians();
        // He comes up to a stool from behind it, to a chair and the bench from the room.
        let way = if plan.on == "BarBench" { 0.75 } else { -0.75 };
        let mut r = room(&[[at[0] + f.sin() * way, at[2] + f.cos() * way]]);
        assert!(in_bar(place(&r, 1)), "seat {seat}: {:?}", place(&r, 1));
        r.action(1, Action::Sit { seat }).unwrap_or_else(|e| panic!("seat {seat} ({}): {e}", plan.on));
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
        // The sitter looks away from the seat's back: a stool's guest at the counter, a chair's at its table.
        let s = &r.map.seats[seat];
        let yaw = 2. * s.rotation[1].atan2(s.rotation[3]);
        assert!((-yaw.sin() - f.sin()).abs() < 1e-3 && (-yaw.cos() - f.cos()).abs() < 1e-3, "seat {seat} faces {}", plan.face);
        r.action(1, Action::Stand).unwrap_or_else(|e| panic!("up from seat {seat} ({}): {e}", plan.on));
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let p = place(&r, 1);
        assert!(in_bar(p) && !behind_bar(p) && p.y.abs() < 0.1, "seat {seat} ({}): stood up at {p:?}", plan.on);
    }
}

#[test]
fn all_its_seats_taken_at_once_and_all_get_up_again() {
    let plan = bar_plan();
    let at: Vec<[f32; 2]> = plan.seats.iter().map(|s| {
        let (f, k) = (s.face.to_radians(), if s.on == "BarBench" { 0.75 } else { -0.75 });
        [s.position[0] + f.sin() * k, s.position[2] + f.cos() * k]
    }).collect();
    let mut r = room(&at);
    for i in 0..at.len() {
        r.action(i as i32 + 1, Action::Sit { seat: SEATS_BEFORE_BAR + i }).unwrap_or_else(|e| panic!("seat {i}: {e}"));
    }
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    for i in 0..at.len() {
        r.action(i as i32 + 1, Action::Stand).unwrap_or_else(|e| panic!("up from seat {i}: {e}"));
        r.step();
    }
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    for i in 0..at.len() {
        let p = place(&r, i as i32 + 1);
        assert!(in_bar(p) && !behind_bar(p), "guest {i} stands at {p:?}");
    }
}

#[test]
fn the_plot_is_clear_and_what_stood_there_stands_beside_it() {
    let m = estate();
    let plan = bar_plan();
    // No snow comes up through the floor.
    for mesh in m.meshes.iter().filter(|m| m.snow) {
        for p in mesh.vertices.iter().filter(|p| plan.level.iter().any(|l| l.holds(p[0], p[2], 0.))) {
            assert!(p[1] <= -0.36, "{} at {p:?}", mesh.name);
        }
    }
    // Of the map's own things none is left in the room.
    for b in m.colliders.iter().filter(|b| !b.name.starts_with("Bar ") && b.size[0] < 9. && b.size[2] < 9.) {
        assert!(!(plan.room.holds(b.center[0], b.center[2], 0.3) && b.center[1] > -1.), "{} stands in the bar at {:?}", b.name, b.center);
    }
    assert!(m.snowmen.iter().any(|s| (s.at[0] - plan.snowman[2]).abs() < 1e-4 && (s.at[2] - plan.snowman[3]).abs() < 1e-4), "the snowman keeps the door");
    assert_eq!(plan.counter.places.len(), 24);
    for p in &plan.counter.places {
        assert_eq!(p[1], plan.counter.high);
    }
}

#[test]
fn whoever_was_lost_on_a_stool_comes_back_to_it_and_an_older_world_keeps_him_too() {
    let seat = SEATS_BEFORE_BAR + 2;
    let at = bar_plan().seats[2].position;
    let mut r = room(&[[at[0], at[2] - 0.75]]);
    let key = |n: u32| format!("{n:032x}");
    r.players.get_mut(&1).unwrap().back = key(1);
    r.action(1, Action::Sit { seat }).unwrap();
    r.leave_lost(1).unwrap();
    let saved = serde_json::to_value(r.lost_saved()).unwrap();
    // A world from before the bar throws away the record of whoever sits on a seat it does not know: it reads of none here, and passes over the other field.
    assert!(saved[0]["seat"].is_null(), "{saved}");
    assert_eq!(saved[0]["bar_seat"], seat);
    let mut again = room(&[]);
    again.lost_load(serde_json::from_value(saved.clone()).unwrap());
    assert!(again.join_back(7, "guest 1".into(), Some(key(2)), Some(key(1))).unwrap(), "known again");
    assert_eq!((again.players[&7].seat, again.seats[seat]), (Some(seat), 7));
    // Whoever sat elsewhere is written as before: nothing new in the file.
    let mut r = room(&[[6.9, -3.1]]);
    r.players.get_mut(&1).unwrap().back = key(1);
    r.leave_lost(1).unwrap();
    assert!(serde_json::to_value(r.lost_saved()).unwrap()[0].get("bar_seat").is_none());
}

/// Places for a body between x0, z0 and x1, z1, wherever nothing stands.
fn free(m: &Map, from: [f32; 2], to: [f32; 2], most: usize) -> Vec<[f32; 2]> {
    let mut at = Vec::new();
    let (wide, deep) = (((to[0] - from[0]) / 0.55) as i32, ((to[1] - from[1]) / 0.55) as i32);
    for i in 0..wide * deep {
        let (x, z) = (from[0] + 0.55 * (i % wide) as f32, from[1] + 0.55 * (i / wide) as f32);
        let clear = m.colliders.iter().all(|c| {
            let (s, k) = c.yaw.to_radians().sin_cos();
            let (dx, dz) = (x - c.center[0], z - c.center[2]);
            let (a, b) = (dx * k - dz * s, dx * s + dz * k);
            c.center[1] + c.size[1] / 2. < 0.05 || c.center[1] - c.size[1] / 2. > 1.9 || a.abs() > c.size[0] / 2. + 0.25 || b.abs() > c.size[2] / 2. + 0.25
        });
        if clear && at.len() < most { at.push([x, z]); }
    }
    at
}

#[test]
fn a_full_house_walks_about_in_the_bar_and_stays_on_its_floor() {
    let m = estate();
    // The same crowd in the bar and, to compare, in the hall.
    let bar = free(&m, [9.1, -5.7], [16.9, 0.4], 58);
    assert!(bar.len() >= 45, "room for {}", bar.len());
    let hall = free(&m, [-6.8, -6.2], [6.8, 1.5], bar.len());
    for (name, at) in [("bar", bar), ("hall", hall)] {
        let mut r = room(&at);
        let began = std::time::Instant::now();
        let mut seq = 0;
        for tick in 0..crate::ticks(6.) {
            seq += 1;
            for i in 0..at.len() as i32 {
                let a = (tick as f32 * 0.02 + i as f32) * 1.7;
                r.input(i + 1, Input { seq, direction: [a.cos(), a.sin()], yaw: 0., ..Default::default() }).unwrap();
            }
            r.step();
        }
        println!("MEASURE {} guests who walk about in the {name}: {:.2} ms a step", at.len(), began.elapsed().as_secs_f64() * 1000. / crate::ticks(6.) as f64);
        for i in 0..at.len() as i32 {
            let p = place(&r, i + 1);
            assert!(p.y > -0.5 && p.y < 1.4 && p.x > -9. && p.x < 21., "{name}: guest {i} is at {p:?}");
            assert!(name == "hall" || in_bar(p) || p.x < 8.8 || p.x > 16.9, "guest {i} left the bar through a wall: {p:?}");
        }
    }
}
