//! The quest evening on the shipped map, played the way people play it:
//! simulated players walk, carry props and press buttons. A room that only
//! passes when state is set from outside would not prove it can be solved.
use red_native_world::{
    engine::Engine,
    world::{Action, Input, Map, QuestCommand, Room, StageRole},
};
use serde_json::{Value, json};
use std::sync::Arc;

const HOST: i32 = 9;
fn map() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
/// `guests` players (actors 1..), a host (actor 9), everybody settled.
struct Game {
    r: Room,
    seq: u32,
}
impl Game {
    fn new(guests: i32) -> Self {
        let mut r = Room::new("quest".into(), Arc::new(map()), 7).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        r.join(HOST, "host".into()).unwrap();
        r.set_role(HOST, StageRole::Host).unwrap();
        let mut g = Game { r, seq: 0 };
        g.wait(60);
        g
    }
    fn wait(&mut self, ticks: u32) {
        for _ in 0..ticks {
            self.r.step();
        }
    }
    fn host(&mut self, command: QuestCommand) -> Result<(), String> {
        self.r.action(HOST, Action::Quest { command })
    }
    fn snap(&self) -> Value {
        self.r.snapshot()
    }
    fn player(&self, actor: i32) -> Value {
        self.snap()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn at(&self, actor: i32) -> [f32; 3] {
        let p = self.player(actor);
        [0, 1, 2].map(|k| p["position"][k].as_f64().unwrap() as f32)
    }
    fn prop(&self, index: usize) -> [f32; 3] {
        let s = self.snap();
        [0, 1, 2].map(|k| s["props"][index][k].as_f64().unwrap() as f32)
    }
    fn room(&self, id: &str) -> Value {
        self.snap()["quest"]["rooms"].as_array().unwrap().iter().find(|r| r["id"] == id).unwrap().clone()
    }
    fn result(&self, id: &str) -> Option<Value> {
        self.snap()["quest"]["results"].as_array().unwrap().iter().rev().find(|r| r["room"] == id).cloned()
    }
    /// One tick in which `actor` sends this input; everybody else stands.
    fn drive(&mut self, actor: i32, input: Input) {
        self.seq += 1;
        self.r.input(actor, Input { seq: self.seq, ..input }).unwrap();
        self.r.step();
    }
    /// Walk in a straight line to a world point; false if it was not reached.
    fn walk(&mut self, actor: i32, x: f32, z: f32) -> bool {
        self.walk_with(actor, x, z, |_| None)
    }
    fn walk_with(&mut self, actor: i32, x: f32, z: f32, pull: impl Fn([f32; 3]) -> Option<[f32; 3]>) -> bool {
        for _ in 0..900 {
            let at = self.at(actor);
            let (dx, dz) = (x - at[0], z - at[2]);
            let far = (dx * dx + dz * dz).sqrt();
            if far < 0.15 {
                return true;
            }
            let scale = far.max(1.);
            self.drive(actor, Input { direction: [dx / scale, dz / scale], yaw: dx.atan2(dz).to_degrees(), pull: pull(at), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        false
    }
    /// Walk toward a point until the room has counted a mistake (a fall or a wrong tile).
    fn walk_into_trouble(&mut self, actor: i32, x: f32, z: f32, room: &str) -> bool {
        for _ in 0..600 {
            if self.room(room)["mistakes"].as_u64().unwrap_or(0) > 0 {
                return true;
            }
            let at = self.at(actor);
            let (dx, dz) = (x - at[0], z - at[2]);
            let scale = (dx * dx + dz * dz).sqrt().max(1.);
            self.drive(actor, Input { direction: [dx / scale, dz / scale], ..Default::default() });
        }
        false
    }
    fn stand(&mut self, actor: i32, ticks: u32) {
        for _ in 0..ticks {
            self.drive(actor, Input::default());
        }
    }
    fn press(&mut self, actor: i32, button: usize) -> Result<(), String> {
        self.r.action(actor, Action::QuestPress { button })
    }
    /// Pick a prop up, walk it to `dest` (world) and set it down there.
    fn carry(&mut self, actor: i32, index: usize, dest: [f32; 3]) {
        let from = self.prop(index);
        let at = self.at(actor);
        let (dx, dz) = (at[0] - from[0], at[2] - from[2]);
        let far = (dx * dx + dz * dz).sqrt().max(0.01);
        // Stop a little over a metre short of it, facing it.
        assert!(self.walk(actor, from[0] + dx / far * 1.2, from[2] + dz / far * 1.2), "could not walk to prop {index}");
        self.drive(actor, Input { yaw: (-dx).atan2(-dz).to_degrees(), pitch: 30., ..Default::default() });
        self.r.action(actor, Action::PropGrab { prop: index, point: None }).unwrap_or_else(|e| panic!("grab prop {index}: {e}"));
        // Carry it in front at chest height, then hold it over the destination.
        let ahead = move |at: [f32; 3]| {
            let (dx, dz) = (dest[0] - at[0], dest[2] - at[2]);
            let far = (dx * dx + dz * dz).sqrt().max(0.01);
            Some([at[0] + dx / far * 1.3, at[1] + 0.6, at[2] + dz / far * 1.3])
        };
        let (dx, dz) = (dest[0] - from[0], dest[2] - from[2]);
        let far = (dx * dx + dz * dz).sqrt().max(0.01);
        assert!(self.walk_with(actor, dest[0] - dx / far * 1.6, dest[2] - dz / far * 1.6, ahead), "could not carry prop {index}");
        for _ in 0..90 {
            self.drive(actor, Input { pull: Some([dest[0], dest[1] + 0.45, dest[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        self.r.action(actor, Action::PropRelease).unwrap();
        self.stand(actor, 60);
    }
    fn defs(&self) -> Value {
        self.r.quest_defs()
    }
    fn def(&self, id: &str) -> Value {
        self.defs()["rooms"].as_array().unwrap().iter().find(|r| r["id"] == id).unwrap().clone()
    }
}
fn p3(v: &Value) -> [f32; 3] {
    [0, 1, 2].map(|k| v[k].as_f64().unwrap() as f32)
}
fn start(g: &mut Game, team: u8, room: &str) {
    g.host(QuestCommand::Start { team, room: room.into() }).unwrap_or_else(|e| panic!("start {room}: {e}"));
    g.wait(45);
}

#[test]
fn only_the_host_runs_the_evening_and_teams_are_dealt() {
    let mut g = Game::new(8);
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::Deal { size: 4 } }).unwrap_err(), "host_required");
    assert_eq!(g.press(1, 0).unwrap_err(), "not_in_room");
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    g.host(QuestCommand::Rename { team: 1, name: "Совы".into() }).unwrap();
    let teams = g.snap()["quest"]["teams"].clone();
    assert_eq!(teams.as_array().unwrap().len(), 2);
    assert_eq!(teams[0], json!({"id":1,"name":"Совы","members":[1,2,3,4],"place":"train"}), "teams that have not played wait on the train");
    let seats = g.snap()["properties"].clone();
    let berth = |actor: i64| (0..20).find(|i| seats[format!("StarlightCabaret.loop.seat{i}")] == json!(actor));
    assert!((1..=8).all(|a| berth(a).is_some_and(|b| b >= 4)), "dealt teams sit in the trailing carriages: {seats}");
    assert_eq!(teams[1]["members"], json!([5, 6, 7, 8]), "the host is staff, not a player");
    g.host(QuestCommand::Assign { actor: 8, team: 1 }).unwrap();
    assert_eq!(g.snap()["quest"]["teams"][0]["members"], json!([1, 2, 3, 4, 8]));
    assert_eq!(g.host(QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap_err(), "team_too_large");
    g.host(QuestCommand::Assign { actor: 8, team: 0 }).unwrap();
    assert_eq!(g.host(QuestCommand::Start { team: 3, room: "wardrobe".into() }).unwrap_err(), "empty_team");
    assert_eq!(g.host(QuestCommand::Start { team: 1, room: "attic".into() }).unwrap_err(), "unknown_room");
    assert_eq!(g.host(QuestCommand::Assign { actor: 77, team: 1 }).unwrap_err(), "not_joined");
    assert_eq!(g.host(QuestCommand::Deal { size: 0 }).unwrap_err(), "invalid_size");
    // A room built around two roles does not start for one player.
    g.host(QuestCommand::Assign { actor: 8, team: 3 }).unwrap();
    assert_eq!(g.host(QuestCommand::Start { team: 3, room: "telegraph".into() }).unwrap_err(), "team_too_small");
    assert_eq!(g.def("telegraph")["min"], 2);
    assert_eq!(g.def("wardrobe")["min"], 1);
}

#[test]
fn a_room_is_reached_only_by_teleport_and_holds_its_team() {
    let mut g = Game::new(8);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    let before = g.player(1)["warp"].as_u64().unwrap();
    let outsider = g.at(5);
    start(&mut g, 1, "wardrobe");
    let def = g.def("wardrobe");
    let (c, size) = (p3(&def["center"]), p3(&def["size"]));
    for actor in 1..=4 {
        let p = g.player(actor);
        let at = g.at(actor);
        assert_eq!(p["wing"], 0);
        assert!(p["warp"].as_u64().unwrap() > before, "a teleport is announced to the client");
        assert!((at[0] - c[0]).abs() < size[0] / 2. && (at[2] - c[2]).abs() < size[2] / 2. && at[1] > 0.7 && at[1] < 1.1, "actor {actor} at {at:?}");
    }
    assert!((g.at(5)[0] - outsider[0]).abs() < 0.01 && g.player(5)["wing"].is_null(), "other teams stay where they were");
    assert_eq!(g.room("wardrobe")["team"], 1);
    assert_eq!(g.snap()["quest"]["teams"][0]["place"], "wardrobe");
    assert_eq!(g.host(QuestCommand::Start { team: 2, room: "wardrobe".into() }).unwrap_err(), "room_busy");
    assert_eq!(g.host(QuestCommand::Start { team: 1, room: "scale".into() }).unwrap_err(), "team_is_playing");
    assert_eq!(g.host(QuestCommand::Send { team: 1, place: "hall".into() }).unwrap_err(), "team_is_playing");
    // The room is a sealed box: ten seconds of walking at every wall gets nowhere.
    for (actor, dir) in [(1, [1., 0.]), (2, [-1., 0.]), (3, [0., 1.]), (4, [0., -1.])] {
        for _ in 0..300 {
            g.drive(actor, Input { direction: dir, sprint: true, ..Default::default() });
        }
        let at = g.at(actor);
        assert!((at[0] - c[0]).abs() < size[0] / 2. && (at[2] - c[2]).abs() < size[2] / 2., "actor {actor} left the room: {at:?}");
    }
    // And nobody walks from the estate to the wing: the estate still ends where it did.
    for _ in 0..600 {
        g.drive(5, Input { direction: [1., 0.], sprint: true, ..Default::default() });
    }
    assert!(g.at(5)[0] < 49.5, "an estate player crossed toward the wing: {:?}", g.at(5));
}

#[test]
fn wardrobe_is_solved_by_costumes_and_a_shared_face() {
    let mut g = Game::new(4);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    start(&mut g, 1, "wardrobe");
    let state = g.room("wardrobe")["state"].clone();
    let costumes: Vec<u8> = state["costumes"].as_array().unwrap().iter().map(|c| c.as_u64().unwrap() as u8).collect();
    let face = state["face"].as_u64().unwrap() as usize;
    assert_eq!(costumes.len(), 4);
    assert!(costumes.windows(2).all(|w| w[0] < w[1]) && (1..=6).contains(&face));
    for (actor, costume) in (1..=4).zip(&costumes) {
        g.r.action(actor, Action::Costume { preset: *costume }).unwrap();
    }
    g.wait(60);
    assert_eq!(g.room("wardrobe")["team"], 1, "costumes alone are not enough");
    let mut weights = [0u8; 32];
    weights[face] = 100;
    for actor in 1..=3 {
        g.r.action(actor, Action::Expression { weights }).unwrap();
    }
    g.wait(60);
    assert_eq!(g.room("wardrobe")["team"], 1, "one member is not making the face");
    g.r.action(4, Action::Expression { weights }).unwrap();
    g.wait(40);
    let result = g.result("wardrobe").expect("solved");
    assert_eq!(result["outcome"], "solved");
    assert_eq!(g.snap()["quest"]["minutes"], 1);
    assert_eq!(g.room("wardrobe")["team"], 0);
    for actor in 1..=4 {
        assert!(g.player(actor)["wing"].is_null() && g.at(actor)[0].abs() < 8., "actor {actor} is back in the hall: {:?}", g.at(actor));
    }
    assert_eq!(g.snap()["quest"]["teams"][0]["place"], "hall");
}

#[test]
fn hint_appears_and_time_runs_out() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "mail");
    assert!(g.room("mail")["hint"].is_null());
    assert!(g.room("mail")["remaining"].as_u64().unwrap() >= 237);
    g.host(QuestCommand::Hint { room: "mail".into() }).unwrap();
    assert!(g.room("mail")["hint"].as_str().unwrap().contains("лотк"));
    g.wait(30 * 125);
    assert!(g.room("mail")["hint"].is_string(), "the hint also appears by itself");
    g.wait(30 * 120);
    let result = g.result("mail").unwrap();
    assert_eq!(result["outcome"], "timeout");
    assert_eq!(g.snap()["quest"]["minutes"], 0);
    assert!(g.player(1)["wing"].is_null());
}

#[test]
fn telegraph_takes_both_sides_of_the_glass() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "telegraph");
    let def = g.def("telegraph");
    let buttons: Vec<[f32; 3]> = def["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let code: Vec<usize> = g.room("telegraph")["state"]["code"].as_array().unwrap().iter().map(|c| c.as_u64().unwrap() as usize).collect();
    assert_eq!(code.len(), 6);
    // Actor 1 is on the board's side: the glass keeps them from the buttons.
    assert!(!g.walk(1, buttons[0][0] - 0.8, buttons[0][2]), "walked through the glass");
    assert_eq!(g.press(1, code[0]).unwrap_err(), "out_of_reach");
    // Actor 2 presses; a wrong button starts the code over and is counted.
    let reach = |g: &mut Game, b: usize| assert!(g.walk(2, buttons[b][0] - 0.9, buttons[b][2]), "button {b} unreachable");
    reach(&mut g, code[0]);
    g.press(2, code[0]).unwrap();
    let wrong = (0..6).find(|b| *b != code[1] && *b != code[0]).unwrap();
    reach(&mut g, wrong);
    g.press(2, wrong).unwrap();
    assert_eq!(g.room("telegraph")["state"]["entered"], 0);
    assert_eq!(g.room("telegraph")["mistakes"], 1);
    for b in &code {
        reach(&mut g, *b);
        g.press(2, *b).unwrap();
    }
    g.wait(5);
    assert_eq!(g.result("telegraph").unwrap()["outcome"], "solved");
    assert_eq!(g.result("telegraph").unwrap()["mistakes"], 1);
}

#[test]
fn scale_wants_the_exact_weight_set_down() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    start(&mut g, 1, "scale");
    let def = g.def("scale");
    let weights: Vec<usize> = def["props"].as_array().unwrap().iter().map(|i| i.as_u64().unwrap() as usize).collect();
    let masses = [0.5f32, 0.8, 1.1, 1.4, 1.7, 2.3];
    let target = g.room("scale")["state"]["target"].as_f64().unwrap() as f32;
    let pick = (0u32..64).find(|m| m.count_ones() == 3 && ((0..6).filter(|i| m >> i & 1 == 1).map(|i| masses[i]).sum::<f32>() - target).abs() < 0.01).expect("target is a sum of three weights");
    let zone = &def["puzzle"]["zone"];
    let (lo, hi) = (p3(&zone["min"]), p3(&zone["max"]));
    let mut slot = 0;
    for i in (0..6).filter(|i| pick >> i & 1 == 1) {
        // Three weights side by side on the platform.
        let dest = [lo[0] + 0.35 + 0.45 * slot as f32, lo[1] + 0.25, (lo[2] + hi[2]) / 2.];
        g.carry(1, weights[i], dest);
        slot += 1;
        let shown = g.room("scale");
        if slot < 3 {
            assert_eq!(shown["team"], 1);
            assert!(shown["state"]["current"].as_f64().unwrap() > 0., "the platform reads what stands on it: {shown}");
        }
    }
    g.wait(90);
    assert_eq!(g.result("scale").expect("solved")["outcome"], "solved", "platform shows {}", g.room("scale"));
}

#[test]
fn creaking_floor_sends_a_wrong_step_back_and_lets_the_path_through() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "floor");
    let def = g.def("floor");
    let puzzle = &def["puzzle"];
    let (origin, tile) = (p3(&puzzle["origin"]), puzzle["tile"].as_f64().unwrap() as f32);
    let (cols, rows) = (puzzle["cols"].as_u64().unwrap() as usize, puzzle["rows"].as_u64().unwrap() as usize);
    let safe: Vec<bool> = g.room("floor")["state"]["safe"].as_array().unwrap().iter().map(|s| s == 1).collect();
    assert!(g.at(2)[1] > 3., "the guide stands on the gallery: {:?}", g.at(2));
    let centre = |c: usize, r: usize| (origin[0] + (c as f32 + 0.5) * tile, origin[2] + (r as f32 + 0.5) * tile);
    // A wrong tile in the first row sends the walker back to their spawn.
    let home = g.at(1);
    let bad = (0..cols).find(|c| !safe[*c]).unwrap();
    let (x, z) = centre(bad, 0);
    assert!(g.walk_into_trouble(1, x, z, "floor"), "a wrong tile was not noticed");
    g.wait(1);
    assert!((g.at(1)[2] - home[2]).abs() < 0.3 && (g.at(1)[0] - home[0]).abs() < 0.3, "not sent back: {:?}", g.at(1));
    assert_eq!(g.room("floor")["mistakes"], 1);
    // Follow the drawn path: within a row walk along safe tiles, then step forward.
    let mut col = (0..cols).find(|c| safe[*c]).unwrap();
    let (x, z) = centre(col, 0);
    assert!(g.walk(1, x, home[2]) && g.walk(1, x, z));
    for row in 0..rows {
        // Slide sideways along this row to a tile whose forward neighbour is safe (or the last row).
        let next = (0..cols).filter(|c| safe[row * cols + c] && (row + 1 == rows || safe[(row + 1) * cols + c])).min_by_key(|c| c.abs_diff(col)).expect("path continues");
        let range: Vec<usize> = if next >= col { (col..=next).collect() } else { (next..=col).rev().collect() };
        assert!(range.iter().all(|c| safe[row * cols + c]), "row {row} is not connected from {col} to {next}");
        for c in range {
            let (x, z) = centre(c, row);
            assert!(g.walk(1, x, z));
        }
        col = next;
        if row + 1 < rows {
            let (x, z) = centre(col, row + 1);
            assert!(g.walk(1, x, z));
        }
    }
    assert_eq!(g.room("floor")["mistakes"], 1, "the drawn path has no wrong tile");
    let goal = &puzzle["goal"];
    let (x, _) = centre(col, 0);
    // Stepping into the goal ends the room (and takes the walker to the hall mid-stride).
    g.walk(1, x, (p3(&goal["min"])[2] + p3(&goal["max"])[2]) / 2.);
    g.wait(5);
    assert_eq!(g.result("floor").expect("solved")["outcome"], "solved");
    assert_eq!(g.result("floor").unwrap()["mistakes"], 1);
}

#[test]
fn boiler_needs_every_valve_tended() {
    let mut g = Game::new(4);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    start(&mut g, 1, "boiler");
    let valves: Vec<[f32; 3]> = g.def("boiler")["puzzle"]["valves"].as_array().unwrap().iter().map(p3).collect();
    // Left alone the gauges run away: a blow is a mistake and progress is lost.
    g.wait(30 * 20);
    assert!(g.room("boiler")["mistakes"].as_u64().unwrap() >= 1, "an untended gauge blows");
    assert_eq!(g.room("boiler")["team"], 1, "and the room is not solved by waiting");
    for actor in 1..=4 {
        let v = valves[actor as usize - 1];
        let at = g.at(actor);
        // Stand a metre from the valve on the side they come from.
        let (dx, dz) = (at[0] - v[0], at[2] - v[2]);
        let far = (dx * dx + dz * dz).sqrt();
        assert!(g.walk(actor, v[0] + dx / far * 1.0, v[2] + dz / far * 1.0), "valve {actor} unreachable");
    }
    assert_eq!(g.press(1, 2).unwrap_err(), "out_of_reach", "a valve across the room");
    let mut solved = false;
    for _ in 0..30 * 60 {
        let pressure: Vec<i64> = g.room("boiler")["state"]["pressure"].as_array().map(|p| p.iter().map(|x| x.as_i64().unwrap()).collect()).unwrap_or_default();
        for (i, p) in pressure.iter().enumerate() {
            if *p > 57 {
                g.press(i as i32 + 1, i).unwrap();
            }
        }
        g.wait(1);
        if g.result("boiler").is_some() {
            solved = true;
            break;
        }
    }
    assert!(solved, "tended valves never held the band: {}", g.room("boiler"));
    assert_eq!(g.result("boiler").unwrap()["outcome"], "solved");
}

#[test]
fn memory_pairs_are_found_by_opening_drawers() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    start(&mut g, 1, "memory");
    let drawers: Vec<[f32; 3]> = g.def("memory")["puzzle"]["drawers"].as_array().unwrap().iter().map(p3).collect();
    assert_eq!(drawers.len(), 16);
    assert!(g.room("memory")["state"]["drawers"].as_array().unwrap().iter().all(|d| d == -1), "closed drawers say nothing");
    let open = |g: &mut Game, d: usize| -> i64 {
        assert!(g.walk(1, drawers[d][0], drawers[d][2] - 1.0), "drawer {d} unreachable");
        g.press(1, d).unwrap_or_else(|e| panic!("drawer {d}: {e}"));
        g.room("memory")["state"]["drawers"][d].as_i64().unwrap_or(-2)
    };
    // Look into every drawer two at a time, remembering what was there.
    let mut seen = [-1i64; 16];
    for pair in 0..8 {
        let (a, b) = (pair * 2, pair * 2 + 1);
        seen[a] = open(&mut g, a);
        g.press(1, b).unwrap_or_else(|_| {
            assert!(g.walk(1, drawers[b][0], drawers[b][2] - 1.0));
            g.press(1, b).unwrap()
        });
        // A mismatched pair stays visible for a moment, a matched one for good.
        seen[b] = g.snap()["quest"]["rooms"].as_array().unwrap().iter().find(|r| r["id"] == "memory").map_or(-2, |r| r["state"]["drawers"][b].as_i64().unwrap_or(-2));
        g.wait(60);
    }
    if g.result("memory").is_none() {
        assert!(seen.iter().all(|s| (0..8).contains(s)), "every symbol was shown once: {seen:?}");
        for symbol in 0..8 {
            let pair: Vec<usize> = (0..16).filter(|d| seen[*d] == symbol).collect();
            assert_eq!(pair.len(), 2, "symbol {symbol} appears twice: {seen:?}");
            if g.room("memory")["state"]["drawers"][pair[0]] == -1 {
                open(&mut g, pair[0]);
                open(&mut g, pair[1]);
            }
        }
    }
    g.wait(5);
    assert_eq!(g.result("memory").expect("solved")["outcome"], "solved");
}

#[test]
fn bridge_is_crossed_on_planks_laid_in_their_slots() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    start(&mut g, 1, "bridge");
    let def = g.def("bridge");
    let planks: Vec<usize> = def["props"].as_array().unwrap().iter().map(|i| i.as_u64().unwrap() as usize).collect();
    let (c, goal) = (p3(&def["center"]), &def["puzzle"]["goal"]);
    let home = g.at(1);
    // Walking into the gap is a fall: back to the start, counted.
    assert!(g.walk_into_trouble(1, c[0] + 2.4, c[2], "bridge"), "walking into the gap was not a fall: {:?}", g.at(1));
    g.wait(1);
    assert!((g.at(1)[2] - home[2]).abs() < 0.5 && g.at(1)[1] > 0.5, "not put back after the fall: {:?}", g.at(1));
    assert_eq!(g.room("bridge")["mistakes"], 1);
    // Lay one plank across the middle of the gap, along the room.
    // The way a player does it: stand on the near side, off to one side of where
    // the plank will lie, push it out over the gap and lower it.
    let plank = planks[1];
    let from = g.prop(plank);
    assert!(g.walk(1, from[0] - 1.3, from[2] - 0.6));
    g.drive(1, Input { yaw: 65., pitch: 40., ..Default::default() });
    g.r.action(1, Action::PropGrab { prop: plank, point: None }).unwrap();
    let side = c[0] - 1.5;
    assert!(g.walk_with(1, side, c[2] - 3.0, |at| Some([at[0] + 1.3, at[1] + 0.5, at[2] + 1.6])), "could not carry the plank to the edge");
    for step in 0..150 {
        // Out over the gap at knee height, then down.
        let y = if step < 90 { 0.6 } else { 0.25 };
        g.drive(1, Input { pull: Some([c[0], y, c[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    }
    g.r.action(1, Action::PropRelease).unwrap();
    g.stand(1, 60);
    let laid = g.prop(plank);
    assert!((laid[2] - c[2]).abs() < 0.45 && laid[1] > -0.2 && laid[1] < 0.15, "plank did not seat across the gap: {laid:?}");
    // Cross on it. The walk onto it must not push it into the pit.
    assert!(g.walk(1, laid[0], c[2] - 3.2));
    // Reaching the far side ends the room and takes the player to the hall mid-stride.
    g.walk(1, laid[0], (p3(&goal["min"])[2] + p3(&goal["max"])[2]) / 2.);
    g.wait(5);
    let result = g.result("bridge").unwrap_or_else(|| panic!("could not cross: player {:?}, plank {:?}, room {}", g.at(1), g.prop(plank), g.room("bridge")));
    assert_eq!(result["outcome"], "solved");
    assert_eq!(result["mistakes"], 1, "the crossing itself was not a fall");
}

#[test]
fn host_moves_teams_skips_resets_and_strikes_midnight() {
    let mut g = Game::new(6);
    g.host(QuestCommand::Deal { size: 3 }).unwrap();
    g.host(QuestCommand::Send { team: 2, place: "train".into() }).unwrap();
    g.wait(5);
    assert_eq!(g.snap()["quest"]["teams"][1]["place"], "train");
    for actor in 4..=6 {
        assert_eq!(g.player(actor)["riding"], true);
    }
    assert_eq!(g.host(QuestCommand::Send { team: 2, place: "moon".into() }).unwrap_err(), "unknown_place");
    start(&mut g, 2, "memory");
    assert_eq!(g.player(4)["riding"], false, "a team taken off the train is no longer riding");
    assert_eq!(g.host(QuestCommand::Hint { room: "scale".into() }).unwrap_err(), "room_idle");
    g.host(QuestCommand::Skip { room: "memory".into() }).unwrap();
    assert_eq!(g.result("memory").unwrap()["outcome"], "skipped");
    assert_eq!(g.snap()["quest"]["minutes"], 0);
    assert!(g.player(4)["wing"].is_null());
    g.host(QuestCommand::Send { team: 2, place: "hall".into() }).unwrap();
    start(&mut g, 1, "wardrobe");
    g.host(QuestCommand::Finale).unwrap();
    let s = g.snap();
    assert_eq!(s["quest"]["minutes"], 12);
    assert!(s["quest"]["struck"].as_u64().unwrap() > 0);
    assert!(s["properties"]["StarlightCabaret.post.sky"].as_i64().unwrap() != 0 && s["properties"]["StarlightCabaret.encore.show"].as_i64().unwrap() != 0, "the estate's own finale effects are started");
    g.host(QuestCommand::Reset).unwrap();
    let s = g.snap();
    assert_eq!(s["quest"]["teams"], json!([]));
    assert_eq!(s["quest"]["results"], json!([]));
    assert_eq!(s["quest"]["minutes"], 0);
    assert!(s["players"].as_array().unwrap().iter().all(|p| p["wing"].is_null()), "everybody is back in the estate");
}

#[test]
fn waiting_teams_fill_the_trailing_carriages() {
    // Twenty-four guests in teams of four: five teams ride (twenty places), the sixth does not fit.
    let mut g = Game::new(8);
    for actor in 11..=26 {
        g.r.join(actor, format!("guest{actor}")).unwrap();
    }
    g.wait(60);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    for team in 1..=5 {
        g.host(QuestCommand::Send { team, place: "train".into() }).unwrap_or_else(|e| panic!("team {team}: {e}"));
    }
    assert_eq!(g.host(QuestCommand::Send { team: 6, place: "train".into() }).unwrap_err(), "train_full");
    g.wait(5);
    let s = g.snap();
    let riding = s["players"].as_array().unwrap().iter().filter(|p| p["riding"] == true).count();
    assert_eq!(riding, 20);
    // The first team sits in the second carriage: the first stays free for the platform until the rest are full.
    assert_eq!(s["properties"]["StarlightCabaret.loop.seat4"], 1);
    assert_eq!(s["properties"]["StarlightCabaret.loop.seat0"], 19, "the fifth team (actors 19-22) takes the first carriage last");
    // Riders are spread along the train, not stacked in one carriage.
    let seats: Vec<[f32; 3]> = [1, 5, 11, 15, 19].iter().map(|a| g.at(*a)).collect();
    for pair in seats.windows(2) {
        let apart = ((pair[0][0] - pair[1][0]).powi(2) + (pair[0][2] - pair[1][2]).powi(2)).sqrt();
        assert!(apart > 3.0, "two teams share a carriage: {seats:?}");
    }
    // Sending the same team again does not double-book, and the hall frees its places.
    g.host(QuestCommand::Send { team: 2, place: "train".into() }).unwrap();
    g.host(QuestCommand::Send { team: 2, place: "hall".into() }).unwrap();
    g.host(QuestCommand::Send { team: 6, place: "train".into() }).unwrap();
    g.wait(5);
    assert_eq!(g.snap()["players"].as_array().unwrap().iter().filter(|p| p["riding"] == true).count(), 20);
}

#[test]
fn twelve_solved_rooms_strike_midnight_by_themselves() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    for round in 0..12 {
        assert_eq!(g.snap()["quest"]["struck"], 0, "struck early at {round}");
        start(&mut g, 1, "wardrobe");
        let state = g.room("wardrobe")["state"].clone();
        g.r.action(1, Action::Costume { preset: state["costumes"][0].as_u64().unwrap() as u8 }).ok();
        let mut weights = [0u8; 32];
        weights[state["face"].as_u64().unwrap() as usize] = 100;
        // Costume and expression actions are no-ops when unchanged.
        let _ = g.r.action(1, Action::Expression { weights });
        g.wait(45);
        assert_eq!(g.snap()["quest"]["minutes"], round + 1);
        let _ = g.r.action(1, Action::Expression { weights: [0; 32] });
    }
    assert!(g.snap()["quest"]["struck"].as_u64().unwrap() > 0);
}

#[test]
fn leaving_players_do_not_strand_a_room() {
    let mut g = Game::new(3);
    g.host(QuestCommand::Deal { size: 3 }).unwrap();
    start(&mut g, 1, "telegraph");
    g.r.leave(1).unwrap();
    g.wait(5);
    assert_eq!(g.room("telegraph")["team"], 1, "the rest keep playing");
    assert_eq!(g.snap()["quest"]["teams"][0]["members"], json!([2, 3]));
    g.r.leave(2).unwrap();
    g.r.leave(3).unwrap();
    g.wait(5);
    assert_eq!(g.room("telegraph")["team"], 0, "an empty room is closed");
    assert_eq!(g.result("telegraph").unwrap()["outcome"], "skipped");
}

#[test]
fn operator_jumps_to_players_and_keeps_station_behind_one() {
    let mut g = Game::new(2);
    g.r.join(10, "camera".into()).unwrap();
    g.wait(60);
    assert_eq!(g.r.action(1, Action::RoleGoto { actor: 2 }).unwrap_err(), "operator_required");
    g.r.set_role(10, StageRole::Operator).unwrap();
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    let home = g.at(10);
    start(&mut g, 1, "warehouse");
    assert_eq!(g.r.action(10, Action::RoleGoto { actor: 77 }).unwrap_err(), "target_not_joined");
    g.r.action(10, Action::RoleGoto { actor: 1 }).unwrap();
    g.wait(2);
    let (cam, at) = (g.at(10), g.at(1));
    let apart = ((cam[0] - at[0]).powi(2) + (cam[2] - at[2]).powi(2)).sqrt();
    assert!(apart > 1.0 && apart < 3.0 && cam[1] > at[1] + 0.5, "camera {cam:?} is not just behind {at:?}");
    let p = g.player(10);
    assert_eq!(p["wing"], g.player(1)["wing"]);
    assert!(p["role"]["flying"] == true && p["role"]["follow"] == 0);
    // Follow: the camera stays behind the player as they walk.
    g.r.action(10, Action::RoleFollow { actor: 1 }).unwrap();
    assert_eq!(g.player(10)["role"]["follow"], 1);
    for _ in 0..60 {
        g.drive(1, Input { direction: [0., 1.], yaw: 0., ..Default::default() });
    }
    let (cam, at) = (g.at(10), g.at(1));
    assert!((cam[0] - at[0]).abs() < 0.3 && (at[2] - cam[2] - 2.0).abs() < 0.4, "camera {cam:?} lost {at:?}");
    // The room ends: the camera follows the player back to the hall.
    g.host(QuestCommand::Skip { room: "warehouse".into() }).unwrap();
    g.wait(3);
    assert!(g.player(10)["wing"].is_null());
    let (cam, at) = (g.at(10), g.at(1));
    assert!(((cam[0] - at[0]).powi(2) + (cam[2] - at[2]).powi(2)).sqrt() < 3.0);
    g.r.action(10, Action::RoleFollow { actor: 0 }).unwrap();
    // Landing returns the operator to where they took off, in the estate.
    g.r.action(10, Action::RoleFlight).unwrap();
    g.wait(30);
    let p = g.player(10);
    assert!(p["role"]["flying"] == false && p["wing"].is_null());
    let back = g.at(10);
    assert!((back[0] - home[0]).abs() < 0.5 && (back[2] - home[2]).abs() < 0.5, "landed at {back:?}, took off from {home:?}");
}

#[test]
fn quest_is_described_once_and_decodes_from_the_wire() {
    let mut e = Engine::new(map());
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":3,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 65536)).unwrap()
    };
    call(json!({"op":"create","room":"r"}));
    let opened = call(json!({"op":"open","room":"r","open":true}));
    let defs = &opened["data"]["quest_defs"];
    assert_eq!(defs["rooms"].as_array().unwrap().len(), 12);
    assert_eq!(defs["goal"], 12);
    assert!(serde_json::to_vec(defs).unwrap().len() < 12000, "descriptions fit a room property");
    for id in ["wardrobe", "telegraph", "scale", "chest", "warehouse", "mail", "workshop", "boiler", "floor", "memory", "mirrors", "bridge"] {
        assert!(defs["rooms"].as_array().unwrap().iter().any(|r| r["id"] == id), "{id} missing");
    }
    assert_eq!(call(json!({"op":"join","room":"r","actor":1,"name":"a"}))["data"]["quest"]["teams"], json!([]));
    let act = |a: Value| json!({"op":"action","room":"r","actor":1,"action":a});
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"deal","size":4}})))["error"], "host_required");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"start","team":1,"room":"mail"}})))["error"], "host_required");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"abolish"}})))["error"], "invalid_request");
    assert_eq!(call(act(json!({"action":"quest_press","button":0})))["error"], "not_in_room");
    assert_eq!(call(act(json!({"action":"role_goto","actor":2})))["error"], "operator_required");
    assert_eq!(call(act(json!({"action":"role_follow","actor":0})))["error"], "operator_required");
}
