use red_native_world::world::{Input, Map, Room};
use std::{sync::Arc, time::Instant};
fn main() {
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let mut world = Room::new("benchmark".into(), Arc::new(map), 1).unwrap();
    world.open = true;
    for a in 1..=30 {
        world.join(a, format!("benchmark-{a}")).unwrap();
    }
    let mut ticks = Vec::new();
    let mut encode = Vec::new();
    let mut bytes = 0;
    for n in 1..=1800u32 {
        for a in 1..=30 {
            let angle = (a as f32 * 0.83 + n as f32 * 0.01).sin();
            world
                .input(
                    a,
                    Input {
                        seq: n,
                        direction: [angle * 0.7, (angle * 0.7).cos() * 0.5],
                        yaw: angle,
                        jump: n % 180 == 0,
                        crouch: (n / 90 + a as u32) % 3 == 0,
                        sprint: (n / 60 + a as u32) % 2 == 0,
                        ..Default::default()
                    },
                )
                .unwrap();
        }
        let start = Instant::now();
        world.step();
        if n > 300 {
            ticks.push(start.elapsed().as_nanos() as u64);
        }
        if n % 3 == 0 && n > 300 {
            let start = Instant::now();
            bytes = serde_json::to_vec(&world.snapshot()).unwrap().len();
            encode.push(start.elapsed().as_nanos() as u64);
        }
    }
    ticks.sort_unstable();
    encode.sort_unstable();
    println!(
        "{}",
        serde_json::json!({"scope":"native capsule physics and state serialization ONLY; not full R.E.P.O. gameplay", "players":30,"static_colliders":world.map.colliders.len(),"tick_hz":30,"samples":ticks.len(),"tick_p50_us":ticks[ticks.len()/2] as f64/1000.,"tick_p95_us":ticks[ticks.len()*95/100] as f64/1000.,"tick_p99_us":ticks[ticks.len()*99/100] as f64/1000.,"tick_max_us":ticks.last().unwrap().to_owned() as f64/1000.,"serialize_p95_us":encode[encode.len()*95/100] as f64/1000.,"snapshot_bytes":bytes})
    );
}
