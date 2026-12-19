//! Loaded world, including numbered inputs, real prop grabs, a hunt and a boiler team.
//!     cargo run --release --example bench_capacity
//! RED_HUMAN_LIMIT at compile time can vary the room size. Measures Rust only. Actual
//! payload rates depend on adapter patches, packet loss, clients and their activity.
use red_native_world::{
    HUMAN_LIMIT, TICK_HZ, commands::Commands, ticks,
    world::{Action, Input, Map, QuestCommand, Room, StageRole},
};
use std::{sync::Arc, time::Instant};

fn main() {
    let map = Map::read(include_bytes!("../data/cabaret.json")).expect("shipped map");
    let mut world = Room::new("capacity".into(), Arc::new(map), 1).unwrap();
    world.open = true;
    let n = HUMAN_LIMIT as i32;
    for a in 1..=n {
        world.join(a, format!("player-{a:02}")).unwrap();
    }
    // The boiler takes two to four. The rest stay in the estate, including the host.
    world.set_role(n, StageRole::Host).unwrap();
    let team = if n >= 3 { (n - 1).min(4) } else { 0 };
    let quest = |command| Action::Quest { command };
    if team > 0 {
        for actor in n - team..n {
            world.action(n, quest(QuestCommand::Assign { actor, team: 1 })).expect("assign boiler team");
        }
        world.action(n, quest(QuestCommand::Start { team: 1, room: "boiler".into() })).expect("start boiler");
    }
    world.action(n, quest(QuestCommand::Hunt { count: 8 })).expect("start hunt");

    // Let the bodies settle, then use the normal reach checks to pick up distinct cups.
    for _ in 0..ticks(1.) { world.step(); }
    let setup = world.snapshot();
    let cups: Vec<_> = setup["drinks"].as_array().unwrap().iter().take(world.map.drinks.len())
        .map(|cup| cup["prop"].as_u64().unwrap() as usize).collect();
    let wanted = (n - team - 1).min(4) as usize;
    let mut taken = Vec::new();
    let mut stationary_holder = None;
    for actor in 1..n - team {
        if taken.len() == wanted { break; }
        world.input(actor, Input { seq: 1, ..Default::default() }).unwrap();
        for &prop in &cups {
            if taken.contains(&prop) { continue; }
            match world.action(actor, Action::PropGrab { prop, point: None }) {
                Ok(()) => {
                    stationary_holder.get_or_insert(actor as u32);
                    taken.push(prop);
                    break;
                }
                Err(reason) if reason == "out_of_reach" || reason == "prop_obstructed" => (),
                Err(reason) => panic!("grab cup {prop} for actor {actor}: {reason}"),
            }
        }
    }
    assert_eq!(taken.len(), wanted, "could not grab the requested cups");

    let (mut inputs, mut steps, mut encodes) = (Vec::new(), Vec::new(), Vec::new());
    let mut combined = Vec::new();
    let (mut full, mut min_held, mut held) = (0, wanted, 0);
    let mut dice = 99u64;
    let mut next = move || {
        dice = dice.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((dice >> 40) as f32) / (1u64 << 24) as f32
    };
    let mut headings = vec![0f32; HUMAN_LIMIT];
    let mut history = vec![Vec::with_capacity(4); HUMAN_LIMIT];
    let mut packets = Vec::with_capacity(HUMAN_LIMIT);
    let (total, warm, turn) = (ticks(120.) as u32, ticks(10.) as u32, ticks(3.) as u32);
    for tick in 1..=total {
        for (i, h) in headings.iter_mut().enumerate() {
            let actor = i as u32 + 1;
            if tick % turn == actor * 7 % turn {
                *h = next() * std::f32::consts::TAU;
            }
            // One guest stays at the table. The others can lose a hold by tumbling or warping.
            let moving = Some(actor) != stationary_holder;
            let direction = if moving { [h.cos(), h.sin()] } else { [0., 0.] };
            let yaw = if moving { h.to_degrees() } else { 0. };
            let (sprint, jump, crouch) = (next() < 0.6 && moving, next() < 0.05 && moving, next() < 0.03 && moving);
            let flags = u8::from(jump) + 2 * u8::from(crouch) + 4 * u8::from(sprint);
            let runs = &mut history[i];
            if runs.len() == 4 { runs.remove(0); }
            runs.push([direction[0], direction[1], yaw, 0., f32::from(flags), 1.]);
            let cmds = Some(Commands { first: tick + 1 - runs.len() as u32, runs: runs.clone() });
            packets.push(Input { seq: tick + 1, direction, yaw, sprint, jump, crouch, cmds, deck: true, crawl: true, ..Default::default() });
        }
        let start = Instant::now();
        for (i, input) in packets.drain(..).enumerate() {
            world.input(i as i32 + 1, input).unwrap();
        }
        let input_time = start.elapsed();
        let start = Instant::now();
        world.step();
        if tick > warm {
            let step_time = start.elapsed();
            steps.push(step_time.as_nanos() as u64);
            inputs.push(input_time.as_nanos() as u64);
            let start = Instant::now();
            let snapshot = world.snapshot();
            let bytes = serde_json::to_vec(&snapshot).unwrap();
            let encode_time = start.elapsed();
            encodes.push(encode_time.as_nanos() as u64);
            combined.push((input_time + step_time + encode_time).as_nanos() as u64);
            full = bytes.len();
            held = snapshot["players"].as_array().unwrap().iter().filter(|p| !p["grab"].is_null()).count();
            min_held = min_held.min(held);
            if team > 0 {
                assert!(snapshot["quest"]["rooms"].as_array().unwrap().iter().any(|r| r["id"] == "boiler" && r["team"] == 1), "boiler stopped");
            }
        }
    }
    assert!(wanted == 0 || min_held > 0, "all holds ended during the sample");
    inputs.sort_unstable();
    steps.sort_unstable();
    encodes.sort_unstable();
    combined.sort_unstable();
    let pick = |v: &[u64], q: f64| v[((v.len() - 1) as f64 * q) as usize] as f64 / 1e6;
    println!(
        "{}",
        serde_json::json!({
            "scope": "world only, excluding IPC, saves and adapter",
            "players": HUMAN_LIMIT,
            "engine": red_native_world::physics::ENGINE,
            "tick_hz": TICK_HZ,
            "samples": steps.len(),
            "props": world.map.props.len(),
            "boiler_players": team,
            "holders": {"initial": taken.len(), "minimum": min_held, "final": held},
            "input_batch_ms": {"median": pick(&inputs, 0.5), "p99": pick(&inputs, 0.99)},
            "input_queues": world.input_metrics(),
            "step_ms": {"median": pick(&steps, 0.5), "p99": pick(&steps, 0.99), "worst": pick(&steps, 1.0), "budget": 1000. / TICK_HZ as f64},
            "snapshot_encode_ms": {"median": pick(&encodes, 0.5), "p99": pick(&encodes, 0.99)},
            "input_step_snapshot_ms": {"median": pick(&combined, 0.5), "p99": pick(&combined, 0.99), "worst": pick(&combined, 1.0)},
            "over_budget_ticks": combined.iter().filter(|&&ns| ns > 1_000_000_000 / u64::from(TICK_HZ)).count(),
            "full_snapshot_bytes": full,
            "compact_motion_payload_bytes_per_tick_per_player": 37 * HUMAN_LIMIT.div_ceil(76) + 15 * HUMAN_LIMIT,
        })
    );
}
