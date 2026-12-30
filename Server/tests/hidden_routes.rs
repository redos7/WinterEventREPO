//! Walk the shipped hidden rooms with the unmodified standing motor. Waypoints are
//! map-local floor positions, so the depth below each doorway matters too.
use red_native_world::{
    motor,
    physics::Vector,
    ticks,
    world::{Input, Map, Room},
};
use std::sync::Arc;

#[path = "hidden_routes/multiplayer.rs"]
mod multiplayer;

const BRIDGE: [f32; 3] = [-12.25, -3.65, -30.85];
const HALF_HEIGHT: f32 = 0.85;

fn start(point: [f32; 3]) -> Room {
    guests(&[point])
}

fn guests(starts: &[[f32; 3]]) -> Room {
    let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    // Change only arrivals. No set_down, host commands or puzzle unlocks.
    for (anchor, &[x, floor, z]) in map.arrivals.iter_mut().zip(starts) {
        *anchor = [x, floor + HALF_HEIGHT, z];
    }
    let mut room = Room::new("hidden-routes".into(), Arc::new(map), 1).unwrap();
    room.open = true;
    for actor in 1..=starts.len() as i32 {
        room.join(actor, format!("guest-{actor}")).unwrap();
    }
    for _ in 0..ticks(0.6) {
        room.step();
    }
    room
}

fn feet(room: &Room) -> Vector {
    let player = &room.snapshot()["players"][0];
    assert_eq!(player["warp"], 0, "teleported on tick {}", room.tick);
    location(room, player)
}

fn location(room: &Room, player: &serde_json::Value) -> Vector {
    let position = serde_json::from_value(player["position"].clone()).unwrap();
    Vector::from_array(position) - Vector::from_array(room.map.origin) - Vector::Y * HALF_HEIGHT
}

fn step(room: &mut Room, direction: [f32; 2]) {
    let input = Input {
        seq: room.tick as u32 + 1,
        direction,
        yaw: direction[0].atan2(direction[1]).to_degrees(),
        ..Default::default()
    };
    room.input(1, input).unwrap();
    room.step();
}

fn press(room: &mut Room, direction: [f32; 2], seconds: f64) {
    for _ in 0..ticks(seconds) {
        step(room, direction);
    }
}

fn walk(room: &mut Room, [x, floor, z]: [f32; 3]) {
    let mut at = feet(room);
    for _ in 0..ticks(12.) {
        let (dx, dz) = (x - at.x, z - at.z);
        let distance = dx.hypot(dz);
        if distance < 0.15 {
            assert!((at.y - floor).abs() < 0.16, "expected floor {floor} at {at:?}");
            return;
        }
        step(room, [dx / distance, dz / distance]);
        let next = feet(room);
        assert!(next.distance(at) < 0.12, "discontinuous step from {at:?} to {next:?}");
        at = next;
    }
    panic!("blocked at {at:?} walking to ({x}, {floor}, {z})");
}

fn round_trip(path: &[[f32; 3]]) {
    let mut room = start(path[0]);
    for &point in path.iter().skip(1).chain(path.iter().rev().skip(1)) {
        walk(&mut room, point);
    }
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn west_woods_to_the_lighthouse_and_back() {
    round_trip(west_path());
}

fn west_path() -> &'static [[f32; 3]] {
    &[
        [-24.7, -0.31, -24.3],
        [-15., -3.65, -24.3],
        [-12.25, -3.65, -24.3],
        BRIDGE,
        [-17.8, -3.65, -30.85],
        [-22., -5.15, -30.85],
        [-26.2, -6.65, -30.85],
        [-28.4, -6.65, -30.85],
        [-28.4, -6.65, -28.6],
        [-32.8, -6.65, -28.6],
        [-32.8, -6.65, -33.1],
        [-28.4, -6.65, -33.1],
        [-28.4, -6.65, -30.85],
    ]
}

#[test]
fn rink_stair_to_the_far_side_of_the_clock_and_back() {
    round_trip(rink_path());
}

fn rink_path() -> &'static [[f32; 3]] {
    &[
        [-5.76, -0.31, -43.55],
        [-5.76, -3.65, -33.8],
        [-5.76, -3.65, -30.85],
        BRIDGE,
        [-12.25, -3.65, -35.05],
        [-12.25, -3.65, -38.0],
        // The narrowest part of the loop is behind the inverted tree.
        [-13.55, -3.65, -38.0],
        [-13.55, -3.65, -40.63],
        [-10.93, -3.65, -40.63],
        [-10.93, -3.65, -38.0],
        [-12.25, -3.65, -38.0],
    ]
}

#[test]
fn solid_wall_beside_each_opening_and_rails_above_the_void() {
    for (from, direction) in [
        ([-13.4, -3.65, -24.3], [0., -1.]),
        ([-5.76, -3.65, -32.], [-1., 0.]),
        ([-13.55, -3.65, -36.25], [0., 1.]),
        ([-12.25, -3.65, -28.], [1., 0.]),
        ([-15.5, -3.65, -30.85], [0., -1.]),
    ] {
        let mut room = start(from);
        press(&mut room, direction, 1.5);
        let at = feet(&room);
        let advance = at.distance(Vector::from_array(from));
        assert!(
            (0.65..1.).contains(&advance),
            "expected a barrier from {from:?}, ended at {at:?}"
        );
    }
}

fn library(x: f32, z: f32) -> [f32; 3] {
    [-42.25 + x, -0.31, 24.35 + z]
}

fn visit(room: &mut Room, point: [f32; 3]) {
    walk(room, point);
    let reader = &room.snapshot()["players"][0];
    assert_eq!(reader["doorway"], true, "left the library at {point:?}");
    assert_eq!(
        reader["motor"][motor::STATE].as_f64(),
        Some(1.),
        "lost footing at {point:?}"
    );
}

fn expect_stop(room: &mut Room, dir: [f32; 2], edge: f32) {
    press(room, dir, 4.);
    let at = feet(room) - Vector::from_array(library(0., 0.));
    let axis = if dir[0] != 0. { 0 } else { 2 };
    assert!((at[axis] - edge).abs() < 0.01, "expected contact at {edge}, got {at:?}");
    let guest = &room.snapshot()["players"][0];
    assert!(guest["velocity"][axis].as_f64().unwrap().abs() < 0.01);
    assert_eq!(guest["doorway"], true);
}

#[test]
fn solid_grove_jambs_can_be_circled_on_both_sides() {
    let door = Vector::from_array(library(0., 0.));
    for side in [-1., 1.] {
        let mut room = start(library(side * 1.145, -1.));
        press(&mut room, [0., 1.], 0.9);
        let at = feet(&room) - door;
        assert!((-0.45..-0.38).contains(&at.z), "expected an exterior jamb at {at:?}");
        walk(&mut room, library(side * 1.8, -0.75));
        walk(&mut room, library(side * 1.8, 1.2));
        assert_eq!(room.snapshot()["players"][0]["doorway"], false);
        walk(&mut room, library(0., 1.2));
        walk(&mut room, library(0., -1.));
        assert_eq!(room.snapshot()["players"][0]["doorway"], false);
        assert_eq!(room.envelope_trips, [0, 0]);
    }
}

#[test]
fn the_grove_lintel_blocks_jumping_into_the_top_of_the_opening() {
    let mut room = start(library(0., -0.65));
    let door = Vector::from_array(library(0., 0.));
    room.input(
        1,
        Input {
            seq: room.tick as u32 + 1,
            direction: [0., 1.],
            jump: true,
            ..Default::default()
        },
    )
    .unwrap();
    room.step();
    // The lintel catches the head before the body can cross the threshold.
    press(&mut room, [0., 1.], 0.42);
    let at = feet(&room) - door;
    assert!(at.y > 1. && at.z < -0.15, "missed the lintel at {at:?}");
    assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    press(&mut room, [0., 1.], 0.7);
    assert!((feet(&room) - door).z > 0.4);
    assert_eq!(room.snapshot()["players"][0]["doorway"], true);
}

#[test]
fn walk_in_standing_at_either_edge_and_back_out_beside_the_full_size_post() {
    let door = Vector::from_array(library(0., 0.));
    for side in [-1., 1.] {
        let x = side * 0.725;
        let mut room = start(library(x, -1.));
        visit(&mut room, library(x, 1.3));
        let at = feet(&room) - door;
        assert!((at.x - x).abs() < 0.003, "moved sideways on entry at {at:?}");
        assert_eq!(room.snapshot()["players"][0]["crouched"], false);

        // The inside post projects .21 m from the front wall.
        visit(&mut room, library(side * 1.145, 1.3));
        press(&mut room, [0., -1.], 1.);
        let at = feet(&room) - door;
        assert!((0.38..0.45).contains(&at.z), "expected a solid inside jamb at {at:?}");
        visit(&mut room, library(side * 0.53, 0.41));
        // Reverse through the same off-centre opening without snagging.
        for _ in 0..ticks(1.) {
            step(&mut room, [0., -1.]);
            if (feet(&room) - door).z < 0. {
                break;
            }
        }
        let at = feet(&room) - door;
        assert!((-0.05..0.).contains(&at.z) && side * at.x > 0.4, "bad exit at {at:?}");
        assert_eq!(room.snapshot()["players"][0]["doorway"], false);
        press(&mut room, [0., 1.], 0.7);
        let back = feet(&room) - door;
        assert!(
            back.z > 1. && (back.x - at.x).abs() < 0.01,
            "trapped on reversal at {back:?}"
        );
        assert_eq!(room.snapshot()["players"][0]["doorway"], true);
        assert_eq!(room.envelope_trips, [0, 0]);
    }
}

#[test]
fn only_the_front_crossing_enters_the_library() {
    let mut room = start(library(1.8, -1.5));
    // On the snow we can cross the bookcase and all five footprints,
    // then approach the frame from the rear without entering.
    for (x, z) in [
        (1.8, 1.5),
        (2.7, 3.5),
        (3.9, 3.5),
        (2.7, 3.5),
        (2.7, 7.35),
        (-2.7, 7.35),
        (-2.7, 3.5),
        (0., 3.5),
        (0., -1.5),
    ] {
        walk(&mut room, library(x, z));
        assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    }
    let before = room.revision;
    walk(&mut room, library(0., 1.5));
    assert!(room.revision > before);
    assert_eq!(room.snapshot()["players"][0]["doorway"], true);
    // The same space now has four solid sides. The entrance is still open.
    expect_stop(&mut room, [1., 0.], 3.35);
    expect_stop(&mut room, [-1., 0.], -3.35);
    expect_stop(&mut room, [0., -1.], 0.2);
    walk(&mut room, library(-2., 1.5));
    walk(&mut room, library(1.75, 1.5));
    walk(&mut room, library(1.75, 6.3));
    expect_stop(&mut room, [0., 1.], 7.7); // Between desk and clock
    walk(&mut room, library(1.75, 1.5));
    walk(&mut room, library(0., 1.5));
    walk(&mut room, library(0., -1.5));
    assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn library_furniture_stops_normal_motion_but_allows_sliding_and_leaving() {
    let mut room = start(library(0., -1.5));
    walk(&mut room, library(0., 1.5));
    walk(&mut room, library(-1.86, 1.5));
    walk(&mut room, library(-1.86, 3.8));
    expect_stop(&mut room, [-1., 0.], -2.08); // Telescope
    walk(&mut room, library(-1.86, 1.5));
    walk(&mut room, library(1.85, 1.5));
    walk(&mut room, library(1.85, 3.8));
    expect_stop(&mut room, [1., 0.], 1.97); // Reading nook
    walk(&mut room, library(1.85, 5.7));
    walk(&mut room, library(-2.7, 5.7));
    expect_stop(&mut room, [0., 1.], 6.03); // Tree
    walk(&mut room, library(0., 5.7));
    expect_stop(&mut room, [0., 1.], 6.55); // Writing desk
    press(&mut room, [0.6, 0.8], 0.65);
    let at = feet(&room) - Vector::from_array(library(0., 0.));
    assert!(
        at.x > 0.5 && (at.z - 6.55).abs() < 0.01,
        "expected to slide along desk at {at:?}"
    );
    walk(&mut room, library(2.7, 5.7));
    expect_stop(&mut room, [0., 1.], 6.81); // Clock
    walk(&mut room, library(1.85, 5.7));
    walk(&mut room, library(1.85, 1.5));
    walk(&mut room, library(0., 1.5));
    walk(&mut room, library(0., -1.5));
    assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn the_threshold_stays_level_and_the_glass_guards_the_open_well() {
    let mut room = start(library(0., -1.5));
    let door = Vector::from_array(library(0., 0.));
    let mut at = feet(&room) - door;
    for sign in [1., -1.] {
        for _ in 0..ticks(2.65) {
            step(&mut room, [0., sign]);
            let next = feet(&room) - door;
            let reader = &room.snapshot()["players"][0];
            assert_eq!(reader["doorway"], next.z >= 0.);
            assert_eq!(
                reader["motor"][motor::STATE].as_f64(),
                Some(1.),
                "lost footing at {next:?}"
            );
            assert!(next.y.abs() < 0.025, "uneven floor at {next:?}");
            if (at.z < 0.) != (next.z < 0.) {
                let stride = sign * (next.z - at.z);
                assert!(
                    (0.035..0.045).contains(&stride),
                    "stride changed at the threshold: {stride}"
                );
            }
            at = next;
        }
        if sign > 0. {
            assert!(
                (2.96..3.08).contains(&at.z),
                "expected contact with central glass at {at:?}"
            );
        }
    }
    assert!(at.z < -1.);
    assert_eq!(room.envelope_trips, [0, 0]);
}

fn archive_stair() -> Vec<[f32; 3]> {
    let mut path = vec![library(0., 1.5), library(-1.03, 1.5)];
    // Follow the centre of the stair in both directions. Each landing
    // shares X and Z with the previous one but is a whole story lower.
    for i in 0..=48 {
        let turns = i as f32 / 24.;
        let (sin, cos) = (turns * std::f32::consts::TAU).sin_cos();
        let mut p = library(-1.03 * cos, 3.8 + 1.03 * sin);
        p[1] -= 3.24 * turns;
        path.push(p);
    }
    path
}

#[test]
fn descend_the_two_turns_explore_the_stacks_and_climb_out() {
    let entrance = library(0., -1.5);
    let mut room = start(entrance);
    let path = archive_stair();
    for &point in &path {
        visit(&mut room, point);
    }
    // Both aisles around the second well lead to the northern exhibit
    // beyond the estate fence. The southern alcove crosses under the door.
    for (x, z) in [
        (-1.03, 4.75),
        (-1.71, 5.55),
        (-1.71, 8.7),
        (0., 8.7),
        (1.71, 8.7),
        (1.71, 6.6),
        (2.8, 6.6),
        (2.8, 3.8),
        (4.45, 3.8),
        (2.8, 3.8),
        (2.8, 1.),
        (0., 1.),
        (0., -0.65),
        (0., 1.),
        (-2.8, 1.),
        (-2.8, 3.8),
        (-4.45, 3.8),
        (-2.8, 3.8),
        (-2.8, 5.55),
        (-1.71, 5.55),
        (-1.03, 4.75),
    ] {
        let mut p = library(x, z);
        p[1] -= 6.48;
        visit(&mut room, p);
    }
    for &point in path.iter().rev() {
        visit(&mut room, point);
    }
    walk(&mut room, entrance);
    assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    assert_eq!(room.envelope_trips, [0, 0]);
}

fn well() -> Vector {
    Vector::from_array(library(0., 6.92)) - Vector::Y * 6.48
}

// Inspect the actual network centre and velocity on every step, including
// where world Y becomes a walking direction.
fn surface_step(room: &mut Room, from: Vector, direction: [f32; 2]) -> Vector {
    step(room, direction);
    let state = room.snapshot();
    let reader = &state["players"][0];
    let position = Vector::from_array(serde_json::from_value(reader["position"].clone()).unwrap());
    let q = position - Vector::from_array(room.map.origin) - well();
    assert_eq!(reader["doorway"], true);
    assert_eq!(reader["warp"], 0);
    assert_eq!(
        reader["motor"][motor::STATE].as_f64(),
        Some(1.),
        "lost contact at {q:?}"
    );
    let v = Vector::from_array(serde_json::from_value(reader["velocity"].clone()).unwrap());
    assert!(
        (q - from).distance(v / ticks(1.) as f32) < 0.01,
        "skipped or sliding at {q:?} with velocity {v:?}"
    );
    assert!(q.distance(from) < 0.065, "skipped from {from:?} to {q:?}");
    q
}

// Both loops start by walking south. Keep holding the same input as it
// becomes a vertical climb and, for the village, a walk back to the north.
fn round_bend(room: &mut Room, study: bool, returning: bool) {
    let (lip, axis, radius) = if study {
        (-6.9, -9.66, 2.34)
    } else {
        (-14.8, -41.187, 3.813)
    };
    let mut q = feet(room) - well() + Vector::Y * HALF_HEIGHT;
    let mut curved_steps = 0;
    for _ in 0..ticks(9.) {
        q = surface_step(room, q, [0., if returning { 1. } else { -1. }]);
        if q.z < lip && (!study || q.y < axis) {
            let height = radius - (q.z - lip).hypot(q.y - axis);
            assert!((height - HALF_HEIGHT).abs() < 0.01, "left the bend at {q:?}");
            curved_steps += 1;
        }
        let arrived = if returning {
            q.y < axis && q.z > lip + 0.43
        } else if study {
            q.y > -8.57
        } else {
            q.y > axis && q.z > -13.55
        };
        if arrived {
            assert!(curved_steps > if study { 45 } else { 200 });
            return;
        }
    }
    panic!("blocked in the bend at {q:?}");
}

// On the wall local Z points down. On the ceiling it points south.
fn visit_plane(room: &mut Room, study: bool, x: f32, along: f32) {
    let mut q = feet(room) - well() + Vector::Y * HALF_HEIGHT;
    for _ in 0..ticks(8.) {
        let dx = x - q.x;
        let dz = if study { q.y } else { q.z } - along;
        let distance = dx.hypot(dz);
        if distance < 0.09 {
            return;
        }
        q = surface_step(room, q, [dx / distance, dz / distance]);
        let level = if study { q.z + 9.24 } else { -37.374 - q.y };
        assert!((level - HALF_HEIGHT).abs() < 0.01, "left the walking plane at {q:?}");
    }
    panic!("blocked approaching ({x},{along}) at {q:?}");
}

fn tour_wall(room: &mut Room) {
    visit(room, (well() + Vector::new(14.1, -12., -5.95)).to_array());
    round_bend(room, true, false);
    for (x, y) in [(15.25, -8.55), (15.25, -7.4), (15.25, -8.55), (14.1, -8.55)] {
        visit_plane(room, true, x, y);
    }
    round_bend(room, true, true);
}

fn tour_ceiling(room: &mut Room) {
    visit(room, (well() + Vector::new(0., -45., -14.)).to_array());
    round_bend(room, false, false);
    // Eight islands. Thread the gaps behind the upside-down cottages,
    // pass inside the book wheel and bell, and return around the fir.
    for (x, z) in [
        (2.17, -13.42),
        (2.17, -11.6),
        (8.77, -11.6),
        (8.77, -9.32),
        (11.3, -9.32),
        (11.3, -2.4),
        (8.73, -2.4),
        (8.73, 2.4),
        (11.3, 2.4),
        (11.3, 9.32),
        (8.77, 9.32),
        (8.77, 11.6),
        (2.3, 11.6),
        (2.3, 10.5),
        (-2.3, 10.5),
        (-2.3, 11.6),
        (-8.77, 11.6),
        (-8.77, 9.32),
        (-11.3, 9.32),
        (-11.3, 0.),
        (-11.3, -9.32),
        (-8.77, -9.32),
        (-8.77, -11.6),
        (-2.17, -11.6),
        (-2.17, -13.42),
        (0., -13.42),
    ] {
        visit_plane(room, false, x, z);
    }
    round_bend(room, false, true);
}

fn abyss_path() -> Vec<[f32; 3]> {
    let mut path = archive_stair();
    let abyss: Vec<[f32; 3]> = serde_json::from_str(include_str!("data/library_abyss_path.json")).unwrap();
    // This route starts at the foot of the first stair. The fixture is in
    // doorway coordinates, while the walker checks absolute estate levels.
    assert_eq!(abyss.first(), Some(&[-1.03, -6.48, 3.8]));
    assert!((abyss.last().unwrap()[1] + 51.48).abs() < 0.01);
    let door = Vector::from_array(library(0., 0.));
    path.extend(
        abyss
            .into_iter()
            .skip(1)
            .map(|p| (door + Vector::from_array(p)).to_array()),
    );
    path
}

#[test]
fn walk_the_full_abyss_and_its_side_galleries_then_return_to_the_snow() {
    let entrance = library(0., -1.5);
    let mut room = start(entrance);
    let path = abyss_path();
    let mut wall = false;
    let mut ceiling = false;
    let mut clock = false;
    for &point in path.iter().chain(path.iter().rev().skip(1)) {
        visit(&mut room, point);
        let q = Vector::from_array(point) - well();
        if !wall && q.distance(Vector::new(13., -12., -4.5)) < 0.01 {
            tour_wall(&mut room);
            visit(&mut room, point);
            wall = true;
        } else if !clock && q.distance(Vector::new(4.5, -27., 13.)) < 0.01 {
            for z in [21., 30., 39., 48., 57., 48., 39., 30., 21.] {
                visit(&mut room, (well() + Vector::new(4.5, -27., z)).to_array());
            }
            visit(&mut room, point);
            clock = true;
        } else if !ceiling && q.distance(Vector::new(0., -45., -11.6)) < 0.01 {
            tour_ceiling(&mut room);
            visit(&mut room, point);
            ceiling = true;
        }
    }
    assert!(wall && clock && ceiling);
    walk(&mut room, entrance);
    assert_eq!(room.snapshot()["players"][0]["doorway"], false);
    assert_eq!(room.envelope_trips, [0, 0]);
}

#[test]
fn a_reader_and_a_guest_on_the_snow_can_share_coordinates() {
    let mut room = start(library(0., -1.5));
    let mut second = library(0., 3.);
    second[1] += HALF_HEIGHT;
    Arc::make_mut(&mut room.map).arrivals[1] = second;
    room.join(2, "outside".into()).unwrap();
    walk(&mut room, library(0., 3.));
    press(&mut room, [0., 0.], 0.5);
    let state = room.snapshot();
    let (reader, guest) = (&state["players"][0], &state["players"][1]);
    assert_eq!(reader["doorway"], true);
    assert_eq!(guest["doorway"], false);
    let pos = |p: &serde_json::Value| Vector::from_array(serde_json::from_value(p["position"].clone()).unwrap());
    assert!(pos(reader).distance(pos(guest)) < 0.19);
    // A host moving the visitor back to the estate clears the private walls.
    let origin = Vector::from_array(room.map.origin);
    let snow = origin + Vector::from_array(library(0., 3.)) + Vector::Y * HALF_HEIGHT;
    room.set_down(1, (snow - Vector::Z).to_array());
    press(&mut room, [0., 1.], 0.5);
    let state = room.snapshot();
    let (reader, guest) = (&state["players"][0], &state["players"][1]);
    assert_eq!(reader["doorway"], false);
    assert!(
        pos(reader).distance(pos(guest)) > 0.37,
        "on the snow both bodies must collide"
    );
}
