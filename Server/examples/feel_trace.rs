//! The keys of the private stock-reference run (a standing, a walking and a running jump, a slide,
//! three tumbles) through the server's own room on open ground, as the same table the reference
//! writes, so that the two can be laid side by side:
//!
//!     cargo run --release --example feel_trace > native.csv
use red_native_world::{TICK_HZ, world::{Input, Map, Room}};
use std::sync::Arc;
fn main() {
    let mut map: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    // West of the trestle the plain is bare for forty-five metres.
    map["arrivals"][0] = serde_json::json!([-40.0, 0.24, -48.0]);
    let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
    let mut room = Room::new("feel".into(), map, 1).unwrap();
    room.open = true;
    room.join(1, "walker".into()).unwrap();
    for _ in 0..60 {
        room.step();
    }
    // from, to, forward, sprint, crouch
    let moves: [(f32, f32, bool, bool); 7] = [
        (2.5, 4.5, false, false),
        (7.5, 9.0, true, false),
        (13.0, 14.2, true, false),
        (14.2, 16.0, false, true),
        (17.0, 18.0, false, true),
        (23.5, 24.5, false, false),
        (30.0, 31.2, true, false),
    ];
    let jumps = [1.0, 3.5, 8.4];
    let tumbles = [20.0, 22.5, 24.2, 27.0, 31.0, 34.5];
    println!("t,x,y,z,vx,vy,vz,grounded,crouching,sliding,sprinting,tumbling,tx,ty,tz,tvx,tvy,tvz,tspin,camy");
    let mut seq = 0;
    for tick in 0..(37 * TICK_HZ) {
        let t = tick as f32 / TICK_HZ as f32;
        let held = |presses: &[f32]| presses.iter().any(|p| t >= *p && t < *p + 0.1);
        let now = moves.iter().find(|m| t >= m.0 && t < m.1);
        seq += 1;
        room.input(
            1,
            Input {
                seq,
                direction: [0., if now.is_some() { 1. } else { 0. }],
                sprint: now.is_some_and(|m| m.2),
                crouch: now.is_some_and(|m| m.3),
                jump: held(&jumps),
                tumble: held(&tumbles),
                ..Default::default()
            },
        )
        .unwrap();
        room.step();
        let s = room.snapshot();
        let p = &s["players"][0];
        let f = |v: &serde_json::Value| v.as_f64().unwrap();
        let (crouched, tumbling) = (p["crouched"].as_bool().unwrap(), p["tumbling"].as_bool().unwrap());
        let half = if tumbling { 0.30 } else if crouched { 0.50 } else { 0.85 };
        let (pos, vel, motor) = (&p["position"], &p["velocity"], &p["motor"]);
        let (x, y, z) = (f(&pos[0]) - f(&s["map"]["origin"][0]), f(&pos[1]) - f(&s["map"]["origin"][1]) + 0.31, f(&pos[2]) - f(&s["map"]["origin"][2]));
        let b = |on: bool| if on { 1 } else { 0 };
        println!(
            "{:.4},{:.4},{:.4},{:.4},{:.4},{:.4},{:.4},{},{},{},{},{},{:.4},{:.4},{:.4},{:.4},{:.4},{:.4},0,0",
            t + 1. / TICK_HZ as f32,
            x,
            y - half,
            z,
            f(&vel[0]),
            f(&vel[1]),
            f(&vel[2]),
            b(f(&motor[18]) > 0.),
            b(crouched),
            b(f(&motor[13]) > 0.),
            b(f(&motor[16]) > 0.),
            b(tumbling),
            x,
            y,
            z,
            f(&vel[0]),
            f(&vel[1]),
            f(&vel[2]),
        );
    }
}
