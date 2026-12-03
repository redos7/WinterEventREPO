//! How a room behaves with more people than it ships for:
//!     RED_HUMAN_LIMIT=60 cargo run --release --example bench_capacity
//! Everybody is on foot and busy (running, jumping, crouching all over the courtyard and the
//! hall), a quest room runs and props are held. It reports what one server step costs and how
//! much would have to be sent if every change went out as a whole snapshot, as it did in the first
//! protocol. With patches (see README, "Sixty to a room") a change costs about a hundred bytes; the
//! measured figures for sixty real clients are in that section.
use red_native_world::{
    HUMAN_LIMIT,
    world::{Action, Input, Map, QuestCommand, Room, StageRole},
};
use std::{sync::Arc, time::Instant};
fn main() {
    let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap_or_else(|_| {
        // The shipped map seats thirty: stretch its lists for a larger room.
        let mut value: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for key in ["arrivals", "seats", "drinks"] {
            let list = value[key].as_array_mut().unwrap();
            let shipped = list.clone();
            let mut n = 0;
            while list.len() < HUMAN_LIMIT {
                let mut extra = shipped[n % shipped.len()].clone();
                if key == "arrivals" {
                    // More places to arrive at, in rows across the courtyard.
                    extra = serde_json::json!([-8.0 + (n % 14) as f64 * 1.2, 0.9, -17.0 - (n / 14) as f64 * 1.3]);
                } else if key == "seats" {
                    extra["index"] = serde_json::json!(list.len());
                }
                list.push(extra);
                n += 1;
            }
            list.truncate(HUMAN_LIMIT);
        }
        Map::read(&serde_json::to_vec(&value).unwrap()).expect("stretched map")
    });
    map.props.truncate(map.props.len());
    let mut world = Room::new("capacity".into(), Arc::new(map), 1).unwrap();
    world.open = true;
    let n = HUMAN_LIMIT as i32;
    for a in 1..=n {
        world.join(a, format!("player-{a:02}")).unwrap();
    }
    // An evening in progress: a host, teams, one room running.
    world.set_role(n, StageRole::Host).unwrap();
    let _ = world.action(n, Action::Quest { command: QuestCommand::Deal { size: 4 } });
    let _ = world.action(n, Action::Quest { command: QuestCommand::Start { team: 1, room: "boiler".into() } });
    let _ = world.action(n, Action::Quest { command: QuestCommand::Hunt { count: 8 } });
    let (mut steps, mut encodes, mut full, mut changed) = (Vec::new(), Vec::new(), 0usize, 0u64);
    let mut dice = 99u64;
    let mut next = move || {
        dice = dice.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((dice >> 40) as f32) / (1u64 << 24) as f32
    };
    let mut headings = vec![0f32; n as usize + 1];
    let mut revision = world.revision;
    for tick in 1..=3600u32 {
        for a in 1..n {
            if tick % 90 == (a as u32 * 7) % 90 {
                headings[a as usize] = next() * std::f32::consts::TAU;
            }
            let h = headings[a as usize];
            world.input(a, Input { seq: tick, direction: [h.cos(), h.sin()], yaw: h.to_degrees(), sprint: next() < 0.6, jump: next() < 0.05, crouch: next() < 0.03, ..Default::default() }).unwrap();
        }
        let start = Instant::now();
        world.step();
        if tick > 300 {
            steps.push(start.elapsed().as_nanos() as u64);
        }
        // The adapter asks for the state twenty times a second.
        if tick % 3 == 0 && tick > 300 {
            let start = Instant::now();
            let bytes = serde_json::to_vec(&world.snapshot()).unwrap();
            encodes.push(start.elapsed().as_nanos() as u64);
            full = bytes.len();
            if world.revision != revision {
                revision = world.revision;
                changed += 1;
            }
        }
    }
    steps.sort_unstable();
    encodes.sort_unstable();
    let pick = |v: &Vec<u64>, q: f64| v[((v.len() - 1) as f64 * q) as usize] as f64 / 1e6;
    let seconds = (3600 - 300) as f64 / 30.;
    // One motion sample of the compact protocol: 37 bytes of header and 14 per player, to every player,
    // twenty times a second. (The first protocol took 36 per player and thirty players to a datagram.)
    let motion = 37 + 14 * HUMAN_LIMIT;
    let full_rate = (changed as f64 / seconds).min(5.) + 1.;
    let down = (motion as f64 * 20. + full as f64 * full_rate) * 8. / 1000.;
    println!(
        "{}",
        serde_json::json!({
            "players": HUMAN_LIMIT,
            "step_ms": {"median": pick(&steps, 0.5), "p99": pick(&steps, 0.99), "worst": pick(&steps, 1.0), "budget": 1000. / 30.},
            "snapshot_encode_ms": {"median": pick(&encodes, 0.5), "p99": pick(&encodes, 0.99)},
            "cpu_share_of_one_core": (pick(&steps, 0.5) * 30. + pick(&encodes, 0.5) * 20.) / 1000.,
            "motion_datagram_bytes": motion,
            "fits_one_datagram": motion <= 1200,
            "full_snapshot_bytes": full,
            "full_snapshots_per_second": full_rate,
            "kbit_per_second_down_per_player": down,
            "mbit_per_second_server_up": down * HUMAN_LIMIT as f64 / 1000.,
        })
    );
}
