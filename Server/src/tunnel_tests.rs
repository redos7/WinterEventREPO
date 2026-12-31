//! The train's snow tunnel south-west of the pond (Authoring/snow_tunnel.py, Mod/Grounds/tunnel.json): what the world has of it
//! touches neither the train nor whoever rides in it; guests get through everywhere they went before; under its roof lies no
//! snow to pack; the sleigh's crossing beside it is as open as it was.
use super::*;
use crate::activities::{Activities, TRAIN_CARS, Track};

const SPAN: [f32; 2] = [59.65, 99.2];
fn estate() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
fn room(map: &Map, spots: &[Vector]) -> Room {
    let mut map = map.clone();
    for (i, s) in spots.iter().enumerate() {
        map.arrivals[i] = s.to_array();
    }
    let mut r = Room::new("tunnel".into(), Arc::new(map), 1).unwrap();
    r.open = true;
    for i in 0..spots.len() {
        r.join(i as i32 + 1, format!("guest {i}")).unwrap();
    }
    r
}
/// A point `o` metres beside the rail at `s` (positive: the mountain's side), `h` over its bed; the map's own measure.
fn beside(map: &Map, s: f32, o: f32, h: f32) -> Vector {
    let t = Track::new(map);
    let way = (t.at(s + 0.55) - t.at(s - 0.55)).normalize();
    t.at(s) + Vector::new(-way.z, 0., way.x).normalize() * o + Vector::Y * h
}
fn at(r: &Room, a: i32) -> Vector {
    r.physics.bodies[r.players[&a].body].translation() - Vector::from_array(r.map.origin)
}
/// Walks guest 1 through the points one after another; the last must be reached. Jumps only when `jump` says so.
fn walk(r: &mut Room, seq: &mut u32, points: &[Vector], jump: bool) -> std::result::Result<f32, String> {
    let mut lowest = f32::MAX;
    for (n, goal) in points.iter().enumerate() {
        let mut there = false;
        let (mut last, mut stuck) = (at(r, 1), 0);
        for _ in 0..crate::ticks(14.) {
            let d = *goal - at(r, 1);
            if d.x.hypot(d.z) < 0.35 {
                there = true;
                break;
            }
            *seq += 1;
            r.input(1, Input { seq: *seq, direction: [d.x / d.x.hypot(d.z), d.z / d.x.hypot(d.z)], yaw: d.x.atan2(d.z).to_degrees(), jump: jump && stuck > 12, ..Default::default() }).unwrap();
            r.step();
            stuck = if (at(r, 1) - last).length() < 0.01 { stuck + 1 } else { 0 };
            last = at(r, 1);
            lowest = lowest.min(last.y);
        }
        if !there {
            return Err(format!("point {n} {goal:.2?} not reached, stands at {:.2?}", at(r, 1)));
        }
    }
    Ok(lowest)
}
#[test]
fn the_train_and_whoever_leans_out_of_it_pass_clear_of_every_post_and_wall() {
    let map = estate();
    let parts: Vec<_> = map.colliders.iter().filter(|c| c.name.starts_with("Snow tunnel ")).collect();
    assert_eq!(parts.iter().filter(|c| c.name.ends_with("post")).count(), 40);
    assert!(!map.colliders.iter().any(|c| c.name == "Snow shed pier"), "the old shed's posts are gone");
    let track = Track::new(&map);
    let (half, long) = (1.07 + 0.75, 2.2);
    let mut nearest = f32::MAX;
    let mut s = SPAN[0] - 4.;
    while s < SPAN[1] + 4. {
        let (middle, turn) = track.coach(s);
        for part in &parts {
            let c = Vector::from_array(part.center);
            if (c - middle).length() > 9. {
                continue;
            }
            // Points round the part's outline, seen from the coach.
            let own = Rotation::from_rotation_y(part.yaw.to_radians());
            for k in 0..=24 {
                for side in [-0.5, 0.5] {
                    let p = own * Vector::new(part.size[0] * (k as f32 / 24. - 0.5), 0., part.size[2] * side) + c;
                    let l = turn.inverse() * (p - middle);
                    let gap = (l.x.abs() - half).max(0.).hypot((l.z.abs() - long).max(0.));
                    assert!(gap > 0.2, "{} at {:?} is {gap:.2} m from a rider leaning out at s {s:.1}", part.name, part.center);
                    nearest = nearest.min(gap);
                }
            }
        }
        s += 0.1;
    }
    println!("MEASURE the nearest post or wall is {nearest:.2} m from a rider leaning 0.75 m out");
}
#[test]
fn five_guests_stand_in_the_open_coaches_all_the_way_through() {
    let map = estate();
    let mut r = room(&map, &[[-40.0, 0.24, -48.0], [-38.0, 0.24, -48.0], [-36.0, 0.24, -48.0], [-34.0, 0.24, -48.0], [-40.0, 0.24, -46.0]].map(Vector::from_array));
    let bodies: Vec<_> = std::iter::once(r.coach_body).chain(r.car_bodies.iter().copied()).collect();
    assert_eq!(bodies.len(), TRAIN_CARS);
    // One in each coach, close to its sides by turns.
    r.activities.progress = 45.;
    r.kinematic_targets(true);
    r.step();
    for (i, body) in bodies.iter().enumerate() {
        let rb = &r.physics.bodies[*body];
        let spot = rb.translation() + *rb.rotation() * Vector::new(if i % 2 == 0 { -0.35 } else { 0.35 }, 1.09 + 0.86, 0.);
        let own = r.players[&(i as i32 + 1)].body;
        r.physics.bodies[own].set_translation(spot, true);
    }
    let mut seq = 0;
    let mut go = |r: &mut Room| {
        seq += 1;
        for a in 1..=5 {
            r.input(a, Input { seq, ..Default::default() }).unwrap();
        }
        r.step();
    };
    for _ in 0..crate::ticks(1.) {
        go(&mut r);
    }
    let place = |r: &Room, i: usize| {
        let rb = &r.physics.bodies[bodies[i]];
        rb.rotation().inverse() * (r.physics.bodies[r.players[&(i as i32 + 1)].body].translation() - rb.translation())
    };
    let from: Vec<_> = (0..5).map(|i| place(&r, i)).collect();
    r.activities.direction = -2;
    let (mut worst, mut fastest) = (0f32, 0f32);
    for _ in 0..crate::ticks(60.) {
        go(&mut r);
        fastest = fastest.max(r.activities.speed);
        for (i, f) in from.iter().enumerate() {
            let d = place(&r, i) - *f;
            worst = worst.max(d.x.hypot(d.z));
            assert!(r.players[&(i as i32 + 1)].deck.is_some(), "guest {} is still in his coach at s {:.1}", i + 1, r.activities.progress);
        }
        if Activities::car_at(r.activities.progress, TRAIN_CARS - 1) > SPAN[1] + 5. {
            break;
        }
    }
    assert!(Activities::car_at(r.activities.progress, TRAIN_CARS - 1) > SPAN[1] + 5., "the last coach came out: {:.1}", r.activities.progress);
    println!("MEASURE five standing riders through the tunnel at up to {fastest:.2} m/s: moved {worst:.3} m in their coaches at most");
    assert!(worst < 0.12, "nobody was pushed: {worst:.3} m");
}
#[test]
fn guests_get_through_it_wherever_they_crossed_the_rails() {
    let map = estate();
    let mut done = vec![];
    // (s of the way through, from which side to which: metres beside the rail)
    for (name, s, stops) in [
        ("the sleigh's crossing", 52.0, [-6.5, -3.4, 0.0, 3.4, 6.5]),
        ("the doorway south of the pond", 68.2, [-5.6, -3.5, -1.9, 3.05, 4.4]),
        ("the doorway at the pond's corner", 78.87, [-5.4, -3.5, -1.9, 3.05, 4.6]),
        ("the western doorway", 89.7, [-3.6, -2.55, -1.9, 2.5, 6.0]),
    ] {
        for back in [false, true] {
            let mut points: Vec<Vector> = stops.iter().map(|&o| beside(&map, s, o, 0.9)).collect();
            if back {
                points.reverse();
            }
            let mut start = points[0];
            start.y += 0.9;
            let mut r = room(&map, &[start]);
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let mut seq = 0;
            match walk(&mut r, &mut seq, &points[1..], true) {
                Ok(_) => done.push(format!("{name}{}", if back { ", back" } else { "" })),
                Err(e) => panic!("{name}, back {back}: {e}"),
            }
        }
    }
    println!("MEASURE walked: {done:?}");
}
#[test]
fn one_walks_beside_the_rails_from_mouth_to_mouth_while_the_train_goes_by() {
    let map = estate();
    let points: Vec<Vector> = (0..22).map(|k| beside(&map, 57.5 + 2. * k as f32, -1.95, 0.9)).collect();
    let mut r = room(&map, &[points[0] + Vector::Y * 0.3]);
    r.activities.progress = 30.;
    r.kinematic_targets(true);
    for _ in 0..crate::ticks(1.) {
        r.step();
    }
    r.activities.direction = -2;
    let mut seq = 0;
    let lowest = walk(&mut r, &mut seq, &points[1..], false).unwrap();
    assert!(r.activities.progress > 75., "the train went past: {:.1}", r.activities.progress);
    assert!(lowest > points[0].y - 0.35 && at(&r, 1).y > beside(&map, 99.5, 0., 0.5).y, "he never fell off the walk: {lowest:.2}");
}
#[test]
fn the_strip_of_floor_beside_the_trestle_carries() {
    // Where the bank falls away the wall stands clear of the road: the boards between them are there to stand on.
    let map = estate();
    let spots: Vec<Vector> = [87., 90., 93., 96., 98.5].iter().map(|&s| beside(&map, s, 2.0, 1.2)).collect();
    let mut r = room(&map, &spots);
    for _ in 0..crate::ticks(2.) {
        r.step();
    }
    for (i, s) in [87f32, 90., 93., 96., 98.5].iter().enumerate() {
        let a = i as i32 + 1;
        let feet = at(&r, a).y - r.players[&a].half() - Track::new(&map).at(*s).y;
        assert!(r.players[&a].grounded && feet.abs() < 0.12, "at s {s} the feet are {feet:.2} m over the rail bed");
    }
}
#[test]
fn no_snow_under_its_roof_and_snow_beside_it() {
    let map = estate();
    let [ox, oy, oz] = map.origin;
    let mut under = 0;
    let mut s = SPAN[0] + 1.;
    while s < 92. {
        for o in [-3.0, 2.2] {
            let p = beside(&map, s, o, 0.);
            if s > 80. && o < 0. {
                continue; // the arcade's walk is the road's own gravel
            }
            assert!(map.roofed(p.x + ox, p.y + oy, p.z + oz), "roofed at s {s:.1}, o {o}");
            assert!(!map.snowy(p.x + ox, p.y + oy, p.z + oz), "no snow to pack at s {s:.1}, o {o}");
            under += 1;
        }
        s += 1.;
    }
    assert!(under > 40);
    for (s, o) in [(52., -3.2), (52., 3.2), (56., 3.0), (56., -3.2)] {
        let p = beside(&map, s, o, 0.);
        assert!(!map.roofed(p.x + ox, p.y + oy, p.z + oz), "open sky at s {s}, o {o}");
    }
}
#[test]
fn the_crossing_stands_as_open_as_before_and_the_map_keeps_its_name() {
    let map = estate();
    assert_eq!(map.glb_sha256, "2e0ff1548ec50fe5c9f37847436ee185481b8458abecb6069d05b29e9154f487", "saves and older clients go by it");
    let sign = Vector::new(10.4, 0., -60.3);
    for c in map.colliders.iter().filter(|c| c.name.starts_with("Snow tunnel ")) {
        let d = Vector::new(c.center[0], 0., c.center[2]) - sign;
        assert!(d.length() - c.size[0] / 2. > 3.6, "{} at {:?} crowds the crossing's sign", c.name, c.center);
    }
    let state = room(&map, &[]).snapshot();
    assert!(state["implemented"].as_array().unwrap().iter().any(|i| i == "snow_tunnel"), "the client is told");
}
