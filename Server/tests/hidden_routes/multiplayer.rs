//! Independent guests moving in the same authoritative room. Change only spawn
//! points. Every crossing, stance and puzzle change goes through normal input.
use super::*;
use red_native_world::world::{Action, Orrery};
use serde_json::json;

fn idle(room: &mut Room, seconds: f64) {
    for _ in 0..ticks(seconds) {
        room.step();
    }
}

fn steer(room: &mut Room, actor: i32, [x, z]: [f32; 2], crouch: bool) {
    room.input(actor, Input {
        seq: room.tick as u32 + 1,
        direction: [x, z],
        yaw: x.atan2(z).to_degrees(),
        crouch,
        crawl: true,
        ..Default::default()
    }).unwrap();
}

// Advance each route independently, feeding all guests before each simulation step.
// Send a stop on arrival, so a guest waiting for the others stays at the destination.
fn follow(room: &mut Room, paths: &[&[[f32; 3]]]) {
    let mut next = vec![0; paths.len()];
    let mut moved = vec![room.tick; paths.len()];
    let before = room.snapshot();
    loop {
        let state = room.snapshot();
        let mut finished = true;
        for (i, path) in paths.iter().enumerate() {
            let actor = i as i32 + 1;
            assert_eq!(state["players"][i]["warp"], before["players"][i]["warp"],
                "guest {actor} warped on tick {}", room.tick);
            let at = location(room, &state["players"][i]);
            let mut direction = [0., 0.];
            while let Some(&[x, y, z]) = path.get(next[i]) {
                let (dx, dz) = (x - at.x, z - at.z);
                let d = dx.hypot(dz);
                if d > 0.15 {
                    assert!(room.tick - moved[i] < ticks(12.),
                        "guest {actor} blocked at {at:?} going to ({x}, {y}, {z})");
                    direction = [dx / d, dz / d];
                    finished = false;
                    break;
                }
                assert!((at.y - y).abs() < 0.18, "guest {actor} expected floor {y} at {at:?}");
                next[i] += 1;
                moved[i] = room.tick;
            }
            steer(room, actor, direction, false);
        }
        room.step();
        if finished { break; }
    }
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn eight_sites_and_both_stairs_to_undertide_in_one_room() {
    let paths: &[&[[f32; 3]]] = &[
        &[[-36.4, -0.31, 17.4], [-38.9, -0.31, 16.7]], // lodge door
        &[[33., -0.31, -58.], [35.65, -0.31, -59.5]], // wagon
        &[[-35.338, -0.31, -59.853], [-39.2, -0.31, -63.3]], // grotto
        &[[-24., -0.31, -67.], [-24., 0.59, -63.8]], // belfry
        &[[-14.6, -0.31, 3.5], [-19.3, -0.31, 3.5]], // orangery
        &[[37., -0.31, -31.2], [37., 2.51, -40.2], [40.5, 3.17, -40.2],
          [40.5, 5.05, -33.42], [38.85, 5.05, -33.42], [38.85, 4.305, -27.98],
          [38.85, 5.05, -22.94], [38.85, 5.05, -20.34]], // treehouse
        &[[9.6, -0.31, -45.7], [9.6, 4.54, -31.5], [1.83, 5.52, -31.5],
          [-9.8, 4.60, -31.5], [1.83, 5.52, -31.5], [1.83, 4.38, -38.9], [-0.75, 4.38, -38.9]], // rooftops
        west_path(), // boiler tunnels to the lighthouse
        rink_path(), // other entrance to the clock
    ];
    let mut room = guests(&paths.iter().map(|path| path[0]).collect::<Vec<_>>());
    follow(&mut room, paths);
}

#[test]
fn two_readers_descend_together_and_split_up_at_the_clock() {
    let mut room = guests(&[library(0., -1.5), library(0., -3.), library(0., 3.5)]);
    let mut moon = abyss_path();
    let landing = well() + Vector::new(0., -45., -11.6);
    let at = |path: &[[f32; 3]], goal: Vector| {
        path.iter().position(|p| Vector::from_array(*p).distance(goal) < 0.01).unwrap()
    };
    // Follow the square spiral past the side rooms to the Moon landing.
    moon.truncate(at(&moon, landing) + 1);
    moon.retain(|p| p[0] - well().x <= 4.51 && p[2] - well().z <= 4.51);
    let fork = at(&moon, well() + Vector::new(4.5, -27., 4.5));
    let mut clock = moon[..=fork].to_vec();
    for z in [13., 21., 30., 39., 48., 57.] {
        clock.push((well() + Vector::new(4.5, -27., z)).to_array());
    }
    follow(&mut room, &[&moon, &clock]);
    tour_ceiling(&mut room);
    let state = room.snapshot();
    assert_eq!(state["players"][0]["doorway"], true);
    assert_eq!(state["players"][1]["doorway"], true);
    assert_eq!(state["players"][2]["doorway"], false);
    for (i, end) in [(1, *clock.last().unwrap()), (2, library(0., 3.5))] {
        assert!(location(&room, &state["players"][i]).distance(Vector::from_array(end)) < 0.2);
    }
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn two_crawlers_release_under_the_arch_and_stand_only_after_clearing_it() {
    let mut room = guests(&[[-29.3, -0.31, -35.], [-30.6, -0.31, -35.]]);
    let mut under = [false; 2];
    for _ in 0..ticks(20.) {
        let state = room.snapshot();
        let mut through = 0;
        for (i, row) in state["players"].as_array().unwrap().iter().enumerate() {
            assert_eq!(row["warp"], 0);
            let x = location(&room, row).x;
            if x > -25. && x < -23. {
                assert_eq!(row["crawling"], true, "guest {i} at {x}");
                under[i] = true;
            }
            if x > -21.8 {
                assert_eq!(row["crouched"], false);
                through += 1;
            }
            steer(&mut room, i as i32 + 1, [1., 0.], x < -25.);
        }
        if through == 2 {
            assert_eq!(under, [true; 2]);
            assert_eq!(room.envelope_trips, [0, 0]);
            return;
        }
        room.step();
    }
    panic!("stuck at {:?}", feet(&room));
}

fn change(key: &str, old: i32, new: i32) -> Action {
    Action::Property {
        key: format!("StarlightCabaret.{key}"),
        expected: json!(old),
        value: json!(new),
    }
}

#[test]
fn from_the_valves_to_the_village_without_any_preopened_doors() {
    let mut room = guests(&[
        [-5.68, -3.65, -24.02], [-3.54, -3.65, -24.18], // valve operators
        [-0.91, 4.38, -38.77], // telescope
        [39.65, 5.05, -20.35], [40.48, 5.05, -20.4], // sorting counter
    ]);
    let o = room.map.orrery().unwrap().clone();
    let observe = || change("orrery", 0, Orrery::code(o.start).into());
    assert!(room.action(1, observe()).is_err());
    room.action(3, observe()).unwrap();
    for (actor, mask, stamp) in [(4, 0, 20), (5, 1, 12), (4, 5, 31)] {
        room.action(actor, change("owl.sorted", mask, stamp)).unwrap();
        assert!(room.action(9 - actor, change("owl.sorted", mask, stamp)).is_err());
    }
    room.action(4, change("owl.sent", 0, 1)).unwrap();
    room.action(1, change("boiler.left", 0, 1)).unwrap();
    room.action(2, change("boiler.right", 0, 1)).unwrap();
    idle(&mut room, 2.5);
    follow(&mut room, &[
        &[[2.96, -3.65, -23.48]],
        &[[3.11, -3.65, -24.54]],
    ]);
    let mut dials = o.start;
    for (actor, dial) in [(1, 0), (2, 1), (1, 2)] {
        while dials[dial] != o.target[dial] {
            let old = Orrery::code(dials);
            dials[dial] = (dials[dial] + 1) % 8;
            let turn = || change("orrery", old.into(), Orrery::code(dials).into());
            room.action(actor, turn()).unwrap();
            assert!(room.action(3 - actor, turn()).is_err(), "stale dial turn");
        }
    }
    idle(&mut room, 2.8);
    follow(&mut room, &[
        &[[4.06, -3.65, -21.8], [4.06, -3.65, -19.5], [3.65, -3.65, -18.99]],
        &[[4.82, -3.65, -21.8], [4.82, -3.65, -19.5], [5.21, -3.65, -18.99]],
    ]);
    let ring = || change("miniRun", 0, 1);
    assert!(room.action(2, ring()).is_err());
    room.action(1, change("moonPoints", 0, 1)).unwrap();
    room.action(2, ring()).unwrap();
    idle(&mut room, 16.);
    follow(&mut room, &[
        &[[2.08, -3.65, -18.99], [2.08, -3.65, -16.15], [-1.89, -3.65, -16.15]],
        &[[2.08, -3.65, -18.99], [2.08, -3.65, -16.85], [-1.32, -3.65, -16.85]],
    ]);
    for step in 0..5 {
        let punch = || change("nightRide.step", step, step + 1);
        room.action(1 + step % 2, punch()).unwrap();
        assert!(room.action(2 - step % 2, punch()).is_err());
    }
    idle(&mut room, 5.);
    follow(&mut room, &[
        &[[-1.85, -3.65, -14.58]],
        &[[-0.73, -3.65, -14.55]],
    ]);
    room.action(1, change("nightRide.left", 0, 1)).unwrap();
    room.action(2, change("nightRide.right", 0, 2)).unwrap();
    idle(&mut room, 6.6);
    let stop = || change("nightRide.route", 0, 1);
    assert!(room.action(3, stop()).is_err());
    room.action(2, stop()).unwrap();
    assert!(room.action(1, stop()).is_err());
    idle(&mut room, 13.);
    let state = room.snapshot();
    for row in &state["players"].as_array().unwrap()[..2] {
        assert_eq!(row["riding"], false);
        assert_eq!(row["warp"], 2, "one boarding and one disembarkation");
        assert!((location(&room, row).z - 3.47).abs() < 1.);
    }
    follow(&mut room, &[&[[1.42, -3.65, 3.24]]]);
    room.action(1, change("owl.reply", 0, 1)).unwrap();
    let restored = Room::restore(room.saved(), room.map.clone(), 2).unwrap();
    let props = &restored.snapshot()["properties"];
    assert_eq!(props["StarlightCabaret.nightRide.step"], 5);
    assert_eq!(props["StarlightCabaret.owl.sorted"], 7);
    assert!(props["StarlightCabaret.owl.reply"].as_i64().unwrap() > 0);
}
