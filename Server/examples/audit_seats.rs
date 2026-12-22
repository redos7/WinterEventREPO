//! Audit probe: sit on every seat, get up, print where from and where to.
use red_native_world::world::{Action, Input, Map, Room};
use std::sync::Arc;
fn main() {
    let base: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    for (i, seat) in base["seats"].as_array().unwrap().iter().enumerate() {
        let s: Vec<f64> = seat["position"].as_array().unwrap().iter().map(|v| v.as_f64().unwrap()).collect();
        let mut done = false;
        for k in 0..16 {
            let a = k as f64 * std::f64::consts::TAU / 16.;
            let mut map = base.clone();
            map["arrivals"][0] = serde_json::json!([s[0] + a.cos() * 1.0, s[1] + 0.9, s[2] + a.sin() * 1.0]);
            let Ok(map) = Map::read(&serde_json::to_vec(&map).unwrap()) else { continue };
            let mut r = Room::new("seats".into(), Arc::new(map), 1).unwrap(); r.open = true;
            if r.join(1, "p".into()).is_err() { continue; }
            for q in 1..40 { let _ = r.input(1, Input { seq: q, ..Default::default() }); r.step(); }
            if r.action(1, Action::Sit { seat: i }).is_err() { continue; }
            for q in 40..60 { let _ = r.input(1, Input { seq: q, ..Default::default() }); r.step(); }
            let e = r.action(1, Action::Stand);
            r.step();
            let p = r.snapshot()["players"][0]["position"].clone();
            println!("{}", serde_json::json!({"seat":i,"at":s,"stand":[p[0], p[1], p[2].as_f64().unwrap() + 68.],"error":e.err()}));
            done = true; break;
        }
        if !done { println!("{}", serde_json::json!({"seat":i,"at":s,"unreached":true})); }
    }
}
