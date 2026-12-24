//! Audit probe: the real room behind a line protocol, for the C# prediction harness.
//! args: x y z [x y z ...] arrivals. stdin: `I <actor> <json input>` | `S` (one step, prints the player rows).
use red_native_world::world::{Input, Map, Room};
use std::{io::{BufRead, Write}, sync::Arc};
fn main() {
    let a: Vec<f32> = std::env::args().skip(1).map(|x| x.parse().unwrap()).collect();
    let mut map: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    let n = a.len() / 3;
    for i in 0..n { map["arrivals"][i] = serde_json::json!([a[3 * i], a[3 * i + 1], a[3 * i + 2]]); }
    // A bare platform 40 m up: nothing on it that the harness's flat floor does not have.
    if let Some(v) = map["colliders"].as_array_mut() { v.push(serde_json::json!({"name":"Audit platform","center":[0.,39.5,-18.],"size":[110.,1.,130.],"yaw":0.})); }
    let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
    let mut room = Room::new("audit".into(), map, 1).unwrap();
    room.open = true;
    for i in 0..n { room.join(i as i32 + 1, format!("p{i}")).unwrap(); }
    // AUDIT_FINERY=3: the first has the fourth of the skins on (the light step, Server/src/passives.rs).
    if let Some(kind) = std::env::var("AUDIT_FINERY").ok().and_then(|k| k.parse().ok()) { room.finery_dress(1, kind); }
    for _ in 0..60 { room.step(); }
    let out = std::io::stdout(); let mut out = std::io::BufWriter::new(out.lock());
    for line in std::io::stdin().lock().lines() {
        let line = line.unwrap();
        if line == "S" {
            room.step();
            let s = room.snapshot();
            let rows: Vec<_> = s["players"].as_array().unwrap().iter().map(|p| serde_json::json!({"actor":p["actor"],"position":p["position"],"velocity":p["velocity"],"crouched":p["crouched"],"motor":p["motor"],"launch":p["launch"],"low":p["low"],"doorway":p["doorway"],"tumbling":p["tumbling"]})).collect();
            writeln!(out, "{}", serde_json::json!({"tick":s["tick"],"players":rows,"trips":room.envelope_trips,"clamps":room.foot_clamps})).unwrap();
            out.flush().unwrap();
        } else if let Some(rest) = line.strip_prefix("I ") {
            let (id, json) = rest.split_once(' ').unwrap();
            let input: Input = serde_json::from_str(json).unwrap();
            if let Err(e) = room.input(id.parse().unwrap(), input) { eprintln!("input {id}: {e}"); }
        }
    }
}
