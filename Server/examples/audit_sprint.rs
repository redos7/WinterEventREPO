//! Audit probe: guests run/walk over the estate from a grid in eight directions; one CSV line a tick
//! while grounded or in the air, to see what vertical speed the world reports on slopes and stairs.
use red_native_world::world::{Input, Map, Room};
use std::sync::Arc;
fn main() {
    let sprint = std::env::args().nth(1).as_deref() == Some("sprint");
    let base: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    let b: Vec<f32> = base["bounds"].as_array().unwrap().iter().map(|v| v.as_f64().unwrap() as f32).collect();
    let mut spots = vec![];
    let mut x = b[0] + 4.; while x < b[2] - 3. { let mut z = b[1] + 4.; while z < b[3] - 3. { spots.push((x, z)); z += 6.; } x += 6.; }
    println!("run,actor,dir,t,x,y,z,vx,vy,vz,grounded");
    for (run, chunk) in spots.chunks(30).enumerate() {
        let mut map = base.clone();
        for (i, (x, z)) in chunk.iter().enumerate() { map["arrivals"][i] = serde_json::json!([x, 6.0, z]); }
        let Ok(map) = Map::read(&serde_json::to_vec(&map).unwrap()) else { eprintln!("map {run} refused"); continue };
        let mut room = Room::new("audit".into(), Arc::new(map), 1).unwrap(); room.open = true;
        let n = chunk.len() as i32;
        for a in 1..=n { if let Err(e) = room.join(a, format!("p{a}")) { eprintln!("join {run}/{a}: {e}"); } }
        let mut seq = 0;
        for tick in 0..(100 + 8 * 125) {
            seq += 1;
            let dir = if tick < 100 { None } else { Some((tick - 100) / 125) };
            for a in 1..=n {
                let d = dir.map_or([0., 0.], |k| { let r = k as f32 * 135f32.to_radians(); [r.sin(), r.cos()] });
                let _ = room.input(a, Input { seq, direction: d, sprint, ..Default::default() });
            }
            room.step();
            if tick < 100 || tick % 2 != 0 { continue; }
            let s = room.snapshot();
            for p in s["players"].as_array().unwrap() {
                let f = |v: &serde_json::Value| v.as_f64().unwrap_or(f64::NAN);
                let (q, v) = (&p["position"], &p["velocity"]);
                println!("{run},{},{},{:.2},{:.3},{:.3},{:.3},{:.2},{:.2},{:.2},{}", p["actor"], dir.unwrap(), tick as f32 * 0.02, f(&q[0]), f(&q[1]), f(&q[2]), f(&v[0]), f(&v[1]), f(&v[2]), if f(&p["motor"][18]) > 0. { 1 } else { 0 });
            }
        }
        eprintln!("run {run} trips {:?} clamps {}", room.envelope_trips, room.foot_clamps);
    }
}
