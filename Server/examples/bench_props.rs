//! Measured behaviour and cost of server-simulated props. Prints numbers to
//! read, not pass/fail: hold sag and wobble by mass, release speed, a kicked
//! crate, a resting stack, and the tick cost of a full room with 64 props.
use red_native_world::world::{Action, Input, Map, PropDef, PropShape, Room};
use serde_json::json;
use std::{sync::Arc, time::Instant};

const Z: f32 = -6.84;
fn cube(size: f32, mass: f32, position: [f32; 3]) -> PropDef {
    PropDef { kind: "crate".into(), shape: PropShape::Box { size: [size; 3] }, mass, position, rotation: [0., 0., 0., 1.], pushable: true, friction: 0.6, restitution: 0.1 }
}
fn room(props: Vec<PropDef>, players: i32) -> Room {
    let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    map.props = props;
    map.quest = None;
    let mut r = Room::new("bench".into(), Arc::new(map), 1).unwrap();
    r.open = true;
    for a in 1..=players {
        r.join(a, format!("p{a}")).unwrap();
    }
    for _ in 0..90 {
        r.step();
    }
    r
}
fn pos(r: &Room, i: usize) -> [f64; 3] {
    let s = r.snapshot();
    [0, 1, 2].map(|k| s["props"][i][k].as_f64().unwrap())
}
fn pct(v: &mut [u64], p: usize) -> f64 {
    v.sort_unstable();
    v[(v.len() - 1) * p / 100] as f64 / 1000.
}
fn main() {
    // Hold: steady height below the aim point and residual motion, per mass.
    for mass in [0.25f32, 0.5, 1., 2., 3., 4.] {
        let mut r = room(vec![cube(0.4, mass, [0., 0.2, Z + 1.6])], 1);
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
        let (mut low, mut high, mut peak) = (f64::MAX, f64::MIN, f64::MIN);
        for seq in 2..=240u32 {
            r.input(1, Input { seq, ..Default::default() }).unwrap();
            r.step();
            let y = pos(&r, 0)[1];
            peak = peak.max(y);
            if seq > 180 {
                low = low.min(y);
                high = high.max(y);
            }
        }
        println!("hold mass={mass}: aim_height=1.50 steady_y={:.3}..{:.3} wobble={:.3} m peak_during_lift={peak:.3}", low, high, high - low);
    }
    // Release while sweeping the aim sideways: speed handed to the prop.
    let mut r = room(vec![cube(0.4, 1., [0., 0.2, Z + 1.6])], 1);
    r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
    r.step();
    r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    for seq in 2..=120u32 {
        r.input(1, Input { seq, yaw: (seq as f32 - 90.).max(0.) * 6., ..Default::default() }).unwrap();
        r.step();
    }
    let before = pos(&r, 0);
    r.action(1, Action::PropRelease).unwrap();
    r.input(1, Input { seq: 121, yaw: 180., ..Default::default() }).unwrap();
    r.step();
    let after = pos(&r, 0);
    let speed = (0..3).map(|k| (after[k] - before[k]).powi(2)).sum::<f64>().sqrt() * 30.;
    println!("release after a 180 deg/s sweep: prop speed {speed:.2} m/s");
    // Sprint into a light and a heavy crate.
    for mass in [1f32, 20., 100.] {
        let mut r = room(vec![cube(0.5, mass, [0., 0.25, Z + 3.5])], 1);
        let mut top = 0f64;
        let mut last = pos(&r, 0)[2];
        for seq in 1..=120u32 {
            r.input(1, Input { seq, direction: [0., 1.], sprint: true, ..Default::default() }).unwrap();
            r.step();
            let z = pos(&r, 0)[2];
            top = top.max((z - last) * 30.);
            last = z;
        }
        println!("sprint (5 m/s) into {mass} kg crate: crate top speed {top:.2} m/s");
    }
    // Stack of three crates left alone.
    let mut r = room((0..3).map(|i| cube(0.4, 2., [3., 0.2 + 0.4 * i as f32, Z + 3.])).collect(), 1);
    let start: Vec<_> = (0..3).map(|i| pos(&r, i)).collect();
    for _ in 0..900 {
        r.step();
    }
    let drift = (0..3).map(|i| (0..3).map(|k| (pos(&r, i)[k] - start[i][k]).abs()).fold(0., f64::max)).fold(0., f64::max);
    let asleep = (0..3).filter(|i| r.snapshot()["props"][*i][8].as_i64().unwrap() & 1 == 1).count();
    println!("stack of three for 30 s: max drift {drift:.4} m, asleep {asleep}/3");

    // Cost: 30 walking players, 64 props scattered in front of them.
    for (label, props, holders) in [("no props", 0usize, 0), ("64 props asleep", 64, 0), ("64 props, 30 held and carried", 64, 30)] {
        let defs = (0..props).map(|i| cube(0.4, 1., [-7.2 + (i % 16) as f32 * 0.96, 0.2, Z + 1.5 + (i / 16) as f32 * 0.9])).collect();
        let mut r = room(defs, 30);
        for a in 1..=30 {
            r.input(a, Input { seq: 1, ..Default::default() }).unwrap();
        }
        r.step();
        let mut holding = 0;
        for a in 1..=holders {
            if (0..props).any(|i| r.action(a, Action::PropGrab { prop: i, point: None }).is_ok()) {
                holding += 1;
            }
        }
        let (mut ticks, mut snaps) = (Vec::new(), Vec::new());
        let mut bytes = 0;
        for n in 2..=1500u32 {
            for a in 1..=30 {
                let k = (a as f32 * 0.83 + n as f32 * 0.01).sin();
                r.input(a, Input { seq: n, direction: [k * 0.7, (k * 0.7).cos() * 0.5], yaw: k * 90., pitch: -10., sprint: n / 60 % 2 == 0, ..Default::default() }).unwrap();
            }
            let t = Instant::now();
            r.step();
            if n > 300 {
                ticks.push(t.elapsed().as_nanos() as u64);
            }
            if n % 3 == 0 && n > 300 {
                let t = Instant::now();
                bytes = serde_json::to_vec(&r.snapshot()).unwrap().len();
                snaps.push(t.elapsed().as_nanos() as u64);
            }
        }
        let s = r.snapshot();
        let awake = s["props"].as_array().unwrap().iter().filter(|p| p[8].as_i64().unwrap() & 1 == 0).count();
        let still_held = s["players"].as_array().unwrap().iter().filter(|p| !p["grab"].is_null()).count();
        let props_bytes = serde_json::to_vec(&s["props"]).unwrap().len();
        println!("{}", json!({"case":label,"players":30,"props":props,"grabbed":holding,"still_held_at_end":still_held,"awake_at_end":awake,"tick_p50_us":pct(&mut ticks,50),"tick_p95_us":pct(&mut ticks,95),"tick_p99_us":pct(&mut ticks,99),"tick_max_us":pct(&mut ticks,100),"snapshot_p95_us":pct(&mut snaps,95),"snapshot_bytes":bytes,"props_json_bytes":props_bytes}));
    }
}
