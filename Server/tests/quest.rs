//! The quest evening on the shipped map, played the way people play it:
//! simulated players walk, carry props and press buttons. A room that only
//! passes when state is set from outside would not prove it can be solved.
use red_native_world::{
    engine::Engine,
    world::{Action, Difficulty, Input, Map, QuestCommand, Room, StageRole},
};
use serde_json::{Value, json};
use std::sync::Arc;

const HOST: i32 = 9;
/// A span written in thirtieths of a second (the 2.18 world's ticks, which these tests were written in), in ticks.
fn th(thirtieths: u32) -> u32 {
    red_native_world::ticks(thirtieths as f64 / 30.) as u32
}
const HZ: i64 = red_native_world::TICK_HZ as i64;
fn map() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
/// `guests` players (actors 1..), a host (actor 9), everybody settled.
struct Game {
    r: Room,
    seq: u32,
}
/// Every evening played here is ordinary play: walking, carrying, falling into the pit, being
/// teleported and riding the train. None of it may ever reach the movement envelope.
impl Drop for Game {
    fn drop(&mut self) {
        if !std::thread::panicking() {
            assert_eq!(self.r.envelope_trips, [0; 2], "ordinary play tripped the movement envelope");
        }
    }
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
    /// `thirtieths`: how long, in thirtieths of a second (the 2.18 world's ticks, which these tests were written in).
    fn wait(&mut self, thirtieths: u32) {
        for _ in 0..red_native_world::ticks(thirtieths as f64 / 30.) {
            self.r.step();
        }
    }
    /// (2.37) A deal moves nobody any more; the evenings below begin with the dealt teams in the train, as the host's next press puts them.
    fn host(&mut self, command: QuestCommand) -> Result<(), String> {
        let deal = matches!(command, QuestCommand::Deal { .. });
        self.r.action(HOST, Action::Quest { command })?;
        if deal { let _ = self.r.action(HOST, Action::Quest { command: QuestCommand::Aboard }); }
        Ok(())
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
        self.walk_near(actor, x, z, 0.15, pull)
    }
    fn walk_near(&mut self, actor: i32, x: f32, z: f32, near: f32, pull: impl Fn([f32; 3]) -> Option<[f32; 3]>) -> bool {
        for _ in 0..red_native_world::ticks(30.) {
            let at = self.at(actor);
            let (dx, dz) = (x - at[0], z - at[2]);
            let far = (dx * dx + dz * dz).sqrt();
            if far < near {
                return true;
            }
            let scale = far.max(1.);
            self.drive(actor, Input { direction: [dx / scale, dz / scale], yaw: dx.atan2(dz).to_degrees(), pull: pull(at), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        false
    }
    /// Walk toward a point until the room has counted a mistake (a fall or a wrong tile).
    fn walk_into_trouble(&mut self, actor: i32, x: f32, z: f32, room: &str) -> bool {
        let before = self.room(room)["mistakes"].as_u64().unwrap_or(0);
        for _ in 0..red_native_world::ticks(20.) {
            if self.room(room)["mistakes"].as_u64().unwrap_or(0) > before {
                return true;
            }
            let at = self.at(actor);
            let (dx, dz) = (x - at[0], z - at[2]);
            let scale = (dx * dx + dz * dz).sqrt().max(1.);
            self.drive(actor, Input { direction: [dx / scale, dz / scale], ..Default::default() });
        }
        false
    }
    fn stand(&mut self, actor: i32, thirtieths: u32) {
        for _ in 0..red_native_world::ticks(thirtieths as f64 / 30.) {
            self.drive(actor, Input::default());
        }
    }
    fn press(&mut self, actor: i32, button: usize) -> Result<(), String> {
        self.r.action(actor, Action::QuestPress { button, begun: None, attempt: None })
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
        let at = self.at(actor);
        self.swing(actor, index, dest, 1.3, at[1] + 0.25, |g, hand| Input { pull: Some([hand[0], at[1] + 0.6, hand[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        // Carry it in front at chest height, then hold it over the destination.
        let ahead = move |at: [f32; 3]| {
            let (dx, dz) = (dest[0] - at[0], dest[2] - at[2]);
            let far = (dx * dx + dz * dz).sqrt().max(0.01);
            Some([at[0] + dx / far * 1.3, at[1] + 0.6, at[2] + dz / far * 1.3])
        };
        let (dx, dz) = (dest[0] - from[0], dest[2] - from[2]);
        let far = (dx * dx + dz * dz).sqrt().max(0.01);
        // Where exactly the carrier stands does not matter, and in the library a cabinet's corner is
        // three centimetres inside the spot: within a step of it will do.
        assert!(self.walk_near(actor, dest[0] - dx / far * 1.6, dest[2] - dz / far * 1.6, 0.3, ahead), "could not carry prop {index}");
        for _ in 0..th(90) {
            self.drive(actor, Input { pull: Some([dest[0], dest[1] + 0.45, dest[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        self.r.action(actor, Action::PropRelease).unwrap();
        self.stand(actor, 60);
    }
    /// Turn round toward `toward` with a load held at arm's length (`reach`), the way one turns with something in
    /// one's hands: the hand goes round the carrier from the load's side to the side it is to go, no faster than a
    /// half turn a second, and waits for the load to come round. A carried thing collides with its holder (a 2 kg
    /// body, as in the game), so it is never pulled through them. `hold` is the input that puts the hand at a point
    /// (only its x and z are the swing's). It is lifted where it is first, to `up` (over what stands about).
    fn swing(&mut self, actor: i32, prop: usize, toward: [f32; 3], reach: f32, up: f32, mut hold: impl FnMut(&Game, [f32; 3]) -> Input) {
        let bearing = |from: [f32; 3], to: [f32; 3]| (to[0] - from[0]).atan2(to[2] - from[2]);
        let me = self.at(actor);
        let goal = bearing(me, toward);
        let mut angle = bearing(me, self.prop(prop));
        let off = |a: f32, b: f32| (a - b + std::f32::consts::PI).rem_euclid(std::f32::consts::TAU) - std::f32::consts::PI;
        let step = std::f32::consts::PI / red_native_world::TICK_HZ as f32;
        let mut lifted = false;
        // The turn still to make; caught on something on the way (a cabinet's side), the other way round.
        let mut left = off(goal, angle);
        let (mut snagged, mut flipped, mut still) = (0, false, self.prop(prop));
        for tick in 0..red_native_world::ticks(8.) {
            lifted = lifted || self.prop(prop)[1] >= up || tick > red_native_world::ticks(2.);
            if lifted {
                let turn = left.clamp(-step, step);
                angle += turn;
                left -= turn;
            }
            let hand = [me[0] + angle.sin() * reach, 0., me[2] + angle.cos() * reach];
            let load = self.prop(prop);
            if left.abs() < 0.01 && flat(load, hand) < 0.35 {
                break;
            }
            // (Caught: held off the hand and not moving at all, which a load that only lags does.)
            if apart(load, still) > 0.05 {
                still = load;
                snagged = 0;
            }
            snagged = if lifted && flat(load, hand) > 0.5 { snagged + 1 } else { 0 };
            if snagged > red_native_world::ticks(0.4) && !flipped {
                flipped = true;
                let back = bearing(me, load);
                left = off(goal, back) - off(goal, back).signum() * std::f32::consts::TAU;
                angle = back;
            }
            let input = hold(self, hand);
            self.drive(actor, Input { yaw: angle.to_degrees(), ..input });
        }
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
    // A team (or the room) still seeing the payoff of its last room is not started again before it is back.
    finale_over(g);
    g.host(QuestCommand::Start { team, room: room.into() }).unwrap_or_else(|e| panic!("start {room}: {e}"));
    g.wait(45);
}

/// Wait out every room's end beat (2.25: the team stays 3.5 s for the payoff, 2 s after a fail).
fn finale_over(g: &mut Game) {
    for _ in 0..th(150) {
        if !g.snap()["quest"]["rooms"].as_array().unwrap().iter().any(|r| !r["finale"].is_null()) {
            return;
        }
        g.wait(1);
    }
    panic!("a beat did not end");
}
/// What a solved room pays each member (quest_score.rs, restated): round(level × (6 + speed + clean)).
fn pays(level: Difficulty, limit: u32, used: u32, mistakes: u32) -> i64 {
    let left = limit.saturating_sub(used);
    let speed = if left * 3 >= limit * 2 { 2 } else if left * 3 >= limit { 1 } else { 0 };
    let clean = if mistakes == 0 { 2 } else { 0 };
    let tenths = [6, 10, 15][level as usize];
    ((6 + speed + clean) * tenths + 5) / 10
}

#[test]
fn a_deal_moves_nobody_and_the_train_is_a_press_of_its_own() {
    let mut g = Game::new(8);
    let press = |g: &mut Game, command: QuestCommand| g.r.action(HOST, Action::Quest { command });
    let riding = |g: &Game| (1..=8).filter(|a| g.player(*a)["riding"] == true).count();
    let before: Vec<_> = (1..=8).map(|a| g.at(a)).collect();
    assert_eq!(press(&mut g, QuestCommand::Aboard).unwrap_err(), "no_free_team");
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::Aboard }).unwrap_err(), "host_required");
    press(&mut g, QuestCommand::Deal { size: 4 }).unwrap();
    g.wait(15);
    assert_eq!(riding(&g), 0, "nobody was put into the train by the deal");
    for a in 1..=8 {
        let (p, q) = (before[a as usize - 1], g.at(a));
        assert!((p[0] - q[0]).hypot(p[2] - q[2]) < 0.6, "{a} was moved by the deal: {p:?} -> {q:?}");
    }
    assert!(g.snap()["implemented"].as_array().unwrap().contains(&json!("teams_board")));
    press(&mut g, QuestCommand::Aboard).unwrap();
    g.wait(5);
    assert_eq!(riding(&g), 8);
    // Dealt anew they stay in their seats, too; the team that plays is left alone.
    press(&mut g, QuestCommand::Deal { size: 4 }).unwrap();
    assert_eq!(riding(&g), 8);
    press(&mut g, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
    g.wait(5);
    press(&mut g, QuestCommand::Aboard).unwrap();
    g.wait(5);
    let teams = g.snap()["quest"]["teams"].clone();
    assert_eq!((teams[0]["place"].clone(), teams[1]["place"].clone()), (json!("wardrobe"), json!("train")));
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
    assert_eq!(g.host(QuestCommand::Start { team: 1, room: "kitchen".into() }).unwrap_err(), "team_is_playing");
    assert_eq!(g.host(QuestCommand::Send { team: 1, place: "hall".into() }).unwrap_err(), "team_is_playing");
    // The room is a sealed box: ten seconds of walking at every wall gets nowhere.
    for (actor, dir) in [(1, [1., 0.]), (2, [-1., 0.]), (3, [0., 1.]), (4, [0., -1.])] {
        for _ in 0..th(300) {
            g.drive(actor, Input { direction: dir, sprint: true, ..Default::default() });
        }
        let at = g.at(actor);
        assert!((at[0] - c[0]).abs() < size[0] / 2. && (at[2] - c[2]).abs() < size[2] / 2., "actor {actor} left the room: {at:?}");
    }
    // And nobody walks from the estate to the wing: the estate still ends where it did.
    for _ in 0..th(600) {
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
    assert!(costumes.iter().all(|&id| matches!(id, 1..=10 | 29..=43 | 45..=49 | 61..=63)), "wardrobe must not require staff-only skins: {costumes:?}");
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
    // All four dressed and making the face while the photograph is still torn: it does not count yet.
    g.r.action(4, Action::Expression { weights }).unwrap();
    g.wait(60);
    assert_eq!(g.room("wardrobe")["team"], 1, "nothing counts before the photograph is whole");
    let _ = g.r.action(4, Action::Expression { weights: [0; 32] });
    photo_up(&mut g, 1);
    g.wait(30);
    assert_eq!(g.room("wardrobe")["team"], 1, "the photograph whole, one member is not making the face");
    g.r.action(4, Action::Expression { weights }).unwrap();
    g.wait(40);
    let result = g.result("wardrobe").expect("solved");
    assert_eq!(result["outcome"], "solved");
    assert_eq!((g.snap()["quest"]["minutes"].as_u64(), g.snap()["quest"]["solved"].as_u64()), (Some(1), Some(1)));
    // The team stays for the payoff: the room busy, the clock stopped, what it paid and that it is the record.
    let beat = g.room("wardrobe");
    assert_eq!((beat["team"].as_u64(), beat["finale"]["outcome"].as_str(), beat["finale"]["record"].as_bool()), (Some(1), Some("solved"), Some(true)), "{beat}");
    assert_eq!(beat["finale"]["points"], result["points"]);
    assert!((1..=4).all(|a| g.player(a)["wing"] == 0), "the team is still in the wardrobe for the beat");
    assert_eq!(photo_press(&mut g, 1, 0).unwrap_err(), "room_done");
    let remaining = beat["remaining"].clone();
    g.wait(60);
    assert_eq!(g.room("wardrobe")["remaining"], remaining, "the clock stops at the solve");
    g.wait(50);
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
    start(&mut g, 1, "kitchen");
    assert!(g.room("kitchen")["hint"].is_null());
    assert!(g.room("kitchen")["remaining"].as_u64().unwrap() >= 297);
    g.host(QuestCommand::Hint { room: "kitchen".into() }).unwrap();
    assert!(g.room("kitchen")["hint"].as_str().unwrap().contains("Рецепт"));
    g.wait(30 * 155);
    assert!(g.room("kitchen")["hint"].is_string(), "the hint also appears by itself");
    g.wait(30 * 150);
    let result = g.result("kitchen").unwrap();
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
    // A second input arrives before the world has run its next physics step.
    g.press(2, *code.last().unwrap()).unwrap();
    assert_eq!(g.room("telegraph")["state"]["entered"], code.len());
    assert_eq!(g.room("telegraph")["mistakes"], 1);
    g.wait(5);
    assert_eq!(g.result("telegraph").unwrap()["outcome"], "solved");
    assert_eq!(g.result("telegraph").unwrap()["mistakes"], 1);
}

/// Going round the grid is not crossing it: a walker beside it, in the strip along a wall level with its rows, is
/// sent back as from a wrong tile. (Those strips were never looked at: a walker could reach the goal round the
/// grid with nobody guiding them.)
#[test]
fn creaking_floor_sends_back_a_walker_going_round_the_grid() {
    for side in [-1f32, 1.] {
        let mut g = Game::new(2);
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        start(&mut g, 1, "floor");
        let puzzle = g.def("floor")["puzzle"].clone();
        let (origin, tile) = (p3(&puzzle["origin"]), puzzle["tile"].as_f64().unwrap() as f32);
        let cols = puzzle["cols"].as_u64().unwrap() as f32;
        let home = g.at(1);
        // Out from under the gallery, to the strip on that side (clear of the trunk and the coat rack), then on.
        let x = if side < 0. { origin[0] - 0.5 } else { origin[0] + cols * tile + 0.5 };
        assert!(g.walk(1, home[0], origin[2] - 0.7) && g.walk(1, x, origin[2] - 0.7), "could not reach the strip: {:?}", g.at(1));
        assert_eq!(g.room("floor")["mistakes"], 0, "the way to the strip is not the floor");
        assert!(g.walk_into_trouble(1, x, origin[2] + 0.6, "floor"), "a walker beside the grid was not noticed: {:?}", g.at(1));
        g.wait(1);
        assert!(apart(g.at(1), home) < 0.5, "not sent back: {:?}", g.at(1));
        assert_eq!(g.room("floor")["mistakes"], 1);
    }
}

/// Find the cheapest crossing between any first and last row tiles. Moving up or down a row
/// costs nothing, so overlapping segments and shortcuts through earlier rows count too.
fn floor_sidestep_count(safe: &[Value], cols: usize) -> usize {
    use std::{cmp::Reverse, collections::BinaryHeap};
    let mut seen = vec![false; safe.len()];
    let mut pending: BinaryHeap<_> = (0..cols).filter(|c| safe[*c] == 1).map(|c| Reverse((0, c))).collect();
    while let Some(Reverse((steps, i))) = pending.pop() {
        if seen[i] { continue; }
        seen[i] = true;
        if i + cols >= safe.len() { return steps; }
        for j in [i.checked_sub(cols), Some(i + cols), (i % cols > 0).then(|| i - 1), (i % cols + 1 < cols).then_some(i + 1)].into_iter().flatten() {
            if safe[j] == 1 && !seen[j] {
                pending.push(Reverse((steps + usize::from(i % cols != j % cols), j)));
            }
        }
    }
    panic!("disconnected floor: {safe:?}");
}

#[test]
fn creaking_floor_repeated_mistakes_reset_both_walkers_without_charging_guide() {
    let mut g = Game::new(4);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    start(&mut g, 1, "floor");
    let puzzle = g.def("floor")["puzzle"].clone();
    let origin = p3(&puzzle["origin"]);
    let tile = puzzle["tile"].as_f64().unwrap() as f32;
    let cols = puzzle["cols"].as_u64().unwrap() as usize;
    let rows = puzzle["rows"].as_u64().unwrap() as usize;
    let homes = [g.at(1), g.at(3)];
    let guide = g.at(2);
    for attempt in 1..=3 {
        let safe = g.room("floor")["state"]["safe"].as_array().unwrap().clone();
        let good = (0..cols).find(|c| safe[*c] == 1).unwrap();
        let bad = (0..cols).find(|c| safe[*c] == 0).unwrap();
        let x = origin[0] + (good as f32 + 0.5) * tile;
        assert!(g.walk(3, homes[1][0], origin[2] - 0.7) && g.walk(3, x, origin[2] - 0.7) && g.walk(3, x, origin[2] + tile * 0.5), "attempt {attempt} x{x} actor3 {:?} homes {:?} room {}", g.at(3), homes, g.room("floor"));
        assert!(g.walk_into_trouble(1, origin[0] + (bad as f32 + 0.5) * tile, origin[2] + tile * 0.5, "floor"));
        g.wait(1);
        for (actor, home) in [(1, homes[0]), (3, homes[1])] {
            assert!(apart(g.at(actor), home) < 0.5, "walker {actor} not reset on attempt {attempt}");
        }
        assert!(apart(g.at(2), guide) < 0.5, "guide was moved");
        let room = g.room("floor");
        assert_eq!(room["mistakes"], attempt, "only one mistake per offending step");
        assert_eq!(room["state"]["arrived"], 0);
        let next = room["state"]["safe"].as_array().unwrap();
        assert_ne!(next, &safe);
        assert_eq!(next.len(), cols * rows);
        floor_sidestep_count(next, cols);
        assert!(g.result("floor").is_none());
    }
    play_floor_actor(&mut g, 3);
    assert!(g.result("floor").is_none(), "one walker cannot finish for both");
    assert_eq!(g.room("floor")["state"]["arrived"], 1);
    let goal_edge = p3(&puzzle["goal"]["max"])[0] - 1.2;
    let goal_z = g.at(3)[2];
    assert!(g.walk(3, goal_edge, goal_z), "first walker makes room at the finish at {:?} target {goal_edge},{goal_z} room {}", g.at(3), g.room("floor"));
    play_floor_actor(&mut g, 1);
    g.wait(5);
    assert!(g.result("floor").is_none(), "both walkers across: the guides walk now");
    assert_eq!(g.room("floor")["state"]["half"], 1);
    // The two guides (2 and 4) walk now, the two walkers guide.
    play_floor_actor(&mut g, 2);
    let goal_z = g.at(2)[2];
    assert!(g.walk(2, goal_edge, goal_z));
    play_floor_actor(&mut g, 4);
    g.wait(5);
    assert_eq!(g.result("floor").unwrap_or_else(|| panic!("both walkers and then both guides completed: {}", g.room("floor")))["outcome"], "solved");
    assert_eq!(g.result("floor").unwrap()["mistakes"], 3);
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
    // The panel stepped on is named for the boards to give way: [panel, falls so far, actor].
    assert_eq!(g.room("floor")["state"]["fell"], serde_json::json!([bad, 1, 1]), "the wrong step's panel is published");
    let previous = safe;
    let safe: Vec<bool> = g.room("floor")["state"]["safe"].as_array().unwrap().iter().map(|s| s == 1).collect();
    assert_ne!(safe, previous, "every wrong step redraws the route");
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
    // Stepping into the goal ends the first half: the walker goes up to the gallery, the guide comes down and walks.
    g.walk(1, x, (p3(&goal["min"])[2] + p3(&goal["max"])[2]) / 2.);
    g.wait(5);
    assert!(g.result("floor").is_none());
    assert!(g.at(1)[1] > 3. && g.at(2)[1] < 1.5, "swapped: {:?} {:?}", g.at(1), g.at(2));
    // A wrong step now sends the new walker back to the floor's start, not up to the gallery.
    let start = g.at(2);
    let safe: Vec<bool> = g.room("floor")["state"]["safe"].as_array().unwrap().iter().map(|s| s == 1).collect();
    let bad = (0..cols).find(|c| !safe[*c]).unwrap();
    let (x, z) = centre(bad, 0);
    assert!(g.walk_into_trouble(2, x, z, "floor"));
    g.wait(1);
    assert!(apart(g.at(2), start) < 0.5 && g.at(1)[1] > 3., "the walker is back at the start, the guide stays: {:?} {:?}", g.at(2), g.at(1));
    play_floor_actor(&mut g, 2);
    g.wait(5);
    assert_eq!(g.result("floor").expect("solved")["outcome"], "solved");
    assert_eq!(g.result("floor").unwrap()["mistakes"], 2);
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
    for _ in 0..th(30 * 60) {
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
fn two_stokers_walk_between_their_valves_and_clear_the_boiler_at_every_level() {
    for level in LEVELS {
        let mut g = at_level(2, level, "boiler");
        let def = g.def("boiler");
        assert_eq!(def["min"], 2);
        let valves: Vec<_> = def["puzzle"]["valves"].as_array().unwrap().iter().map(p3).collect();
        let initial = state_of(&g, "boiler");
        assert_eq!(initial["owners"], json!([1, 2, 1, 2]));
        assert_eq!(initial["paired"], true);
        let (low, high) = (initial["band"][0].as_f64().unwrap() as i64, initial["band"][1].as_f64().unwrap() as i64);
        let due = (low + initial["vent"].as_f64().unwrap() as i64 + 1).max(50);
        let mut next = [0, 1];
        let mut reading = [None; 2];
        let mut tended = [false; 4];
        // Walk (no sprint), turn and check a gauge at the actual publication
        // cadence. React to an old reading, 0.68 s and 1.02 s later respectively.
        let frame = red_native_world::ticks(1. / 3.);
        for scan in 0..180 {
            let state = state_of(&g, "boiler");
            let mut controls = [Input::default(), Input::default()];
            for side in 0..2 {
                let actor = side as i32 + 1;
                let valve = next[side];
                let at = g.at(actor);
                let (x, z) = (valves[valve][0] - at[0], valves[valve][2] - at[2]);
                let d = x.hypot(z);
                controls[side].yaw = x.atan2(z).to_degrees();
                if d > 1.9 {
                    controls[side].direction = [x/d, z/d];
                } else if let Some((when, value)) = reading[side] {
                    if scan >= when {
                        if value >= due {
                            g.press(actor, valve).unwrap();
                            tended[valve] = true;
                        }
                        if value <= high { next[side] = (valve + 2) % 4; }
                        reading[side] = None;
                    }
                } else {
                    reading[side] = Some((scan + 2 + side, state["pressure"][valve].as_i64().unwrap()));
                }
            }
            for _ in 0..frame {
                for (side, input) in controls.iter().enumerate() {
                    g.seq += 1;
                    g.r.input(side as i32 + 1, Input { seq: g.seq, ..input.clone() }).unwrap();
                }
                g.r.step();
            }
            if g.result("boiler").is_some() { break; }
        }
        assert_eq!(tended, [true; 4]);
        let result = solved(&mut g, "boiler", level);
        assert_eq!(result["mistakes"], 0);
    }
}

#[test]
fn paired_boiler_cannot_clear_itself_when_other_stokers_leave() {
    for level in LEVELS {
        let mut g = at_level(4, level, "boiler");
        let full = state_of(&g, "boiler");
        assert_eq!(full["paired"], false);
        g.host(QuestCommand::Home { actor: 2 }).unwrap();
        assert_eq!(state_of(&g, "boiler")["rate"], full["rate"]);
        g.host(QuestCommand::Home { actor: 4 }).unwrap();
        let pair = state_of(&g, "boiler");
        assert_eq!(pair["paired"], true);
        assert_eq!(pair["owners"], json!([1, 3, 1, 3]));
        assert_eq!(pair["pressure"], full["pressure"]);
        assert_eq!(pair["steady"], full["steady"]);
        g.wait(30 * 50);
        assert!(g.result("boiler").is_none(), "waiting cleared the boiler on {level:?}");
        assert!(g.room("boiler")["mistakes"].as_u64().unwrap() > 0);
    }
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
    let plank = planks[1];
    lay_plank(&mut g, 1, plank, c);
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
    assert_eq!(g.host(QuestCommand::Hint { room: "kitchen".into() }).unwrap_err(), "room_idle");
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
        photo_up(&mut g, 1);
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
    for _ in 0..th(60) {
        g.drive(1, Input { direction: [0., 1.], yaw: 0., ..Default::default() });
    }
    let (cam, at) = (g.at(10), g.at(1));
    assert!((cam[0] - at[0]).abs() < 0.3 && (at[2] - cam[2] - 2.0).abs() < 0.4, "camera {cam:?} lost {at:?}");
    // The room ends: the team goes back to the hall, the camera lets go and stays in the room.
    let wing = g.player(10)["wing"].clone();
    g.host(QuestCommand::Skip { room: "warehouse".into() }).unwrap();
    g.wait(3);
    assert!(g.player(1)["wing"].is_null());
    let p = g.player(10);
    assert!(p["wing"] == wing && p["role"]["follow"] == 0 && p["role"]["flying"] == true, "the camera was carried off: {p}");
    let still = g.at(10);
    assert!((still[0] - cam[0]).abs() < 0.05 && (still[2] - cam[2]).abs() < 0.05, "the camera moved from {cam:?} to {still:?}");
    // Landing returns the operator to where they took off, in the estate.
    g.r.action(10, Action::RoleFlight).unwrap();
    g.wait(30);
    let p = g.player(10);
    assert!(p["role"]["flying"] == false && p["wing"].is_null());
    let back = g.at(10);
    assert!((back[0] - home[0]).abs() < 0.5 && (back[2] - home[2]).abs() < 0.5, "landed at {back:?}, took off from {home:?}");
}

// ---------------------------------------------------------------- the crew when a team is moved

/// The camera operator of the tests below.
const CAMERA: i32 = 10;
/// Guests 1 and 2 are team 1, waiting in the hall; the host (9) and a camera operator (10) are in no team.
fn crew() -> Game {
    let mut g = Game::new(2);
    g.r.join(CAMERA, "camera".into()).unwrap();
    g.wait(60);
    g.r.set_role(CAMERA, StageRole::Operator).unwrap();
    for actor in [1, 2] {
        g.host(QuestCommand::Assign { actor, team: 1 }).unwrap();
    }
    g
}
/// Where somebody is, and how many times the server has put them anywhere.
#[derive(Debug)]
struct Spot {
    at: [f32; 3],
    wing: Value,
    warp: Value,
}
fn spot(g: &Game, actor: i32) -> Spot {
    let p = g.player(actor);
    Spot { at: g.at(actor), wing: p["wing"].clone(), warp: p["warp"].clone() }
}
/// Neither put anywhere nor moved since `before`.
fn stayed(g: &Game, actor: i32, before: &Spot) -> bool {
    let now = spot(g, actor);
    now.wing == before.wing && now.warp == before.warp && (0..3).all(|k| (now.at[k] - before.at[k]).abs() < 0.05)
}
/// In the estate and inside the hall's walls (what `gather` calls the hall).
fn in_hall(g: &Game, actor: i32) -> bool {
    let (at, origin) = (g.at(actor), p3(&g.snap()["map"]["origin"]));
    g.player(actor)["wing"].is_null() && (at[0] - origin[0]).abs() < 7.5 && (at[2] - origin[2]).abs() < 7.5
}
#[derive(Clone, Copy, Debug)]
enum Ending {
    Solved,
    Skipped,
    Timeout,
    Reset,
}
/// Team 1 (guests 1 and 2) is done with the wardrobe, one way or another. Where `watcher` was at the
/// moment the room ended (until then a camera following a member rightly moves with them).
fn end_wardrobe(g: &mut Game, ending: Ending, watcher: i32) -> Spot {
    match ending {
        Ending::Solved => {
            photo_up(g, 1);
            let state = g.room("wardrobe")["state"].clone();
            let mut weights = [0u8; 32];
            weights[state["face"].as_u64().unwrap() as usize] = 100;
            for (actor, costume) in [1, 2].into_iter().zip(state["costumes"].as_array().unwrap()) {
                // (Both are no-ops when nothing changes.)
                let _ = g.r.action(actor, Action::Costume { preset: costume.as_u64().unwrap() as u8 });
                let _ = g.r.action(actor, Action::Expression { weights });
            }
        }
        Ending::Skipped => g.host(QuestCommand::Skip { room: "wardrobe".into() }).unwrap(),
        // Some three seconds short of the wardrobe's six minutes.
        Ending::Timeout => g.wait(30 * 356),
        Ending::Reset => g.host(QuestCommand::Reset).unwrap(),
    }
    // A command ends the room between two ticks, a solve or the clock inside one: either way this is the
    // first look after it ended.
    let mut ended = spot(g, watcher);
    for _ in 0..th(200) {
        if g.room("wardrobe")["team"] == 0 {
            break;
        }
        g.wait(1);
        ended = spot(g, watcher);
    }
    g.wait(30);
    let outcome = match ending {
        Ending::Solved => Some("solved"),
        Ending::Skipped => Some("skipped"),
        Ending::Timeout => Some("timeout"),
        // A reset forgets the results too.
        Ending::Reset => None,
    };
    assert_eq!(g.result("wardrobe").map(|r| r["outcome"].clone()), outcome.map(Value::from), "{ending:?}");
    assert_eq!(g.room("wardrobe")["team"], 0, "{ending:?}: the room is free again");
    ended
}

#[test]
fn a_camera_stays_where_it_is_when_the_team_it_watches_is_done() {
    for ending in [Ending::Solved, Ending::Skipped, Ending::Timeout, Ending::Reset] {
        for following in [false, true] {
            let case = format!("{ending:?}, the camera {}", if following { "following a member" } else { "flying on its own" });
            let mut g = crew();
            start(&mut g, 1, "wardrobe");
            let room = g.player(1)["wing"].clone();
            assert!(room.is_number());
            if following {
                g.r.action(CAMERA, Action::RoleFollow { actor: 1 }).unwrap();
                for _ in 0..th(30) {
                    g.drive(1, Input { direction: [0.6, 0.], yaw: 90., ..Default::default() });
                }
                g.stand(1, 5);
                let (cam, at) = (g.at(CAMERA), g.at(1));
                assert!(((cam[0] - at[0]).powi(2) + (cam[2] - at[2]).powi(2)).sqrt() < 2.5, "{case}: the camera is not with the player: {cam:?} {at:?}");
                assert_eq!(g.player(CAMERA)["role"]["follow"], 1, "{case}");
            } else {
                // Into the room, then a little way off and up on its own.
                g.r.action(CAMERA, Action::RoleGoto { actor: 2 }).unwrap();
                for seq in 1..=10 {
                    g.r.input(CAMERA, Input { seq, direction: [0., -1.], vertical: 0.5, ..Default::default() }).unwrap();
                    g.wait(1);
                }
                g.wait(15);
            }
            assert_eq!(g.player(CAMERA)["wing"], room, "{case}: the camera is in the team's room");
            let host = spot(&g, HOST);
            let camera = end_wardrobe(&mut g, ending, CAMERA);
            assert_eq!(camera.wing, room, "{case}: the camera was in the team's room when it ended");
            for actor in [1, 2] {
                assert!(in_hall(&g, actor), "{case}: member {actor} did not go back to the hall: {:?}", spot(&g, actor));
            }
            assert!(stayed(&g, CAMERA, &camera), "{case}: the camera was moved: {camera:?} -> {:?}", spot(&g, CAMERA));
            let p = g.player(CAMERA);
            assert!(p["role"]["flying"] == true && p["role"]["follow"] == 0, "{case}: {p}");
            assert!(stayed(&g, HOST, &host), "{case}: the host was moved: {host:?} -> {:?}", spot(&g, HOST));
            // Nor does it go anywhere later of itself.
            g.wait(60);
            assert!(stayed(&g, CAMERA, &camera), "{case}: the camera went off afterwards: {:?}", spot(&g, CAMERA));
        }
    }
}

#[test]
fn a_camera_is_not_carried_off_with_a_team_and_goes_where_the_host_sends_it() {
    let mut g = crew();
    // Behind a guest in the hall when the host starts that guest's team: the team goes in, the camera stays.
    g.r.action(CAMERA, Action::RoleFollow { actor: 1 }).unwrap();
    g.stand(1, 10);
    let camera = spot(&g, CAMERA);
    start(&mut g, 1, "wardrobe");
    assert!(g.player(1)["wing"].is_number() && g.player(2)["wing"].is_number(), "the team is in its room");
    assert!(stayed(&g, CAMERA, &camera) && g.player(CAMERA)["role"]["follow"] == 0, "the camera went in with the team: {:?}", spot(&g, CAMERA));
    g.host(QuestCommand::Skip { room: "wardrobe".into() }).unwrap();
    // Behind a guest waiting on the train when the host calls the team to the hall.
    g.host(QuestCommand::Send { team: 1, place: "train".into() }).unwrap();
    g.wait(10);
    assert_eq!(g.player(1)["riding"], true);
    g.r.action(CAMERA, Action::RoleFollow { actor: 1 }).unwrap();
    g.wait(10);
    assert_eq!(g.player(CAMERA)["role"]["follow"], 1);
    let camera = spot(&g, CAMERA);
    g.host(QuestCommand::Send { team: 1, place: "hall".into() }).unwrap();
    g.wait(10);
    assert!(in_hall(&g, 1) && in_hall(&g, 2), "the team is in the hall");
    assert!(stayed(&g, CAMERA, &camera) && g.player(CAMERA)["role"]["follow"] == 0, "the camera came along to the hall: {:?}", spot(&g, CAMERA));
    // Behind a guest the host sends to the hall on their own.
    g.host(QuestCommand::Send { team: 1, place: "train".into() }).unwrap();
    g.wait(10);
    g.r.action(CAMERA, Action::RoleFollow { actor: 2 }).unwrap();
    g.wait(10);
    let camera = spot(&g, CAMERA);
    g.host(QuestCommand::Home { actor: 2 }).unwrap();
    g.wait(10);
    assert!(in_hall(&g, 2), "the guest is in the hall");
    assert!(stayed(&g, CAMERA, &camera) && g.player(CAMERA)["role"]["follow"] == 0, "the camera came along with the guest: {:?}", spot(&g, CAMERA));
    // The host moves the camera itself only by its own «В зал».
    g.host(QuestCommand::Home { actor: CAMERA }).unwrap();
    g.wait(10);
    assert!(in_hall(&g, CAMERA) && g.player(CAMERA)["warp"] != camera.warp, "«В зал» on the camera's row brings it in: {:?}", spot(&g, CAMERA));
    assert_eq!(g.player(CAMERA)["role"]["flying"], true, "and it is still up");
}

#[test]
fn calling_everybody_in_brings_the_guests_and_leaves_the_host_and_the_crew() {
    let mut g = Game::new(2);
    g.r.join(CAMERA, "camera".into()).unwrap();
    g.wait(60);
    // Guest 1, the host and the camera operator out in the courtyard, at places guests arrive at when the
    // hall is full (clear of everything); the operator on foot, as the host is.
    let (yard, origin) = (map().arrivals[30..33].to_vec(), map().origin);
    for (actor, a) in [1, HOST, CAMERA].into_iter().zip(&yard) {
        g.r.set_down(actor, [origin[0] + a[0], origin[1] + a[1] + 0.4, origin[2] + a[2]]);
    }
    g.wait(60);
    g.r.set_role(CAMERA, StageRole::Operator).unwrap();
    for actor in [1, HOST, CAMERA] {
        assert!(!in_hall(&g, actor) && g.player(actor)["wing"].is_null(), "{actor} is out in the yard: {:?}", spot(&g, actor));
    }
    let (host, camera, guest) = (spot(&g, HOST), spot(&g, CAMERA), spot(&g, 2));
    g.host(QuestCommand::Gather).unwrap();
    g.wait(30);
    assert!(in_hall(&g, 1), "the guest in the yard was called in: {:?}", spot(&g, 1));
    assert!(stayed(&g, 2, &guest), "the guest in the hall stayed where they stood");
    assert!(stayed(&g, HOST, &host), "the host was called in by his own call: {:?}", spot(&g, HOST));
    assert!(stayed(&g, CAMERA, &camera), "the camera operator on foot was called in: {:?}", spot(&g, CAMERA));
    // Up in the air it is the same; «В зал» on the operator's row is what brings them in.
    g.r.action(CAMERA, Action::RoleFlight).unwrap();
    g.wait(10);
    let camera = spot(&g, CAMERA);
    g.host(QuestCommand::Gather).unwrap();
    g.wait(10);
    assert!(stayed(&g, CAMERA, &camera), "the flying camera was called in: {:?}", spot(&g, CAMERA));
    g.host(QuestCommand::Home { actor: CAMERA }).unwrap();
    g.wait(10);
    assert!(in_hall(&g, CAMERA), "«В зал» brings the camera in: {:?}", spot(&g, CAMERA));
    g.host(QuestCommand::Home { actor: HOST }).unwrap();
    g.wait(10);
    assert!(in_hall(&g, HOST), "and the host himself: {:?}", spot(&g, HOST));
}

#[test]
fn a_camera_stays_on_a_player_set_back_in_their_room_and_lets_go_on_landing() {
    let mut g = crew();
    start(&mut g, 1, "floor");
    g.r.action(CAMERA, Action::RoleFollow { actor: 1 }).unwrap();
    g.wait(5);
    // A wrong tile sends the walker back to their spawn: the same room, so the camera goes with them.
    let def = g.def("floor");
    let (origin, tile) = (p3(&def["puzzle"]["origin"]), def["puzzle"]["tile"].as_f64().unwrap() as f32);
    let cols = def["puzzle"]["cols"].as_u64().unwrap() as usize;
    let safe: Vec<bool> = g.room("floor")["state"]["safe"].as_array().unwrap().iter().map(|s| s == 1).collect();
    let bad = (0..cols).find(|c| !safe[*c]).unwrap();
    let (home, warp) = (g.at(1), g.player(1)["warp"].clone());
    assert!(g.walk_into_trouble(1, origin[0] + (bad as f32 + 0.5) * tile, origin[2] + 0.5 * tile, "floor"), "a wrong tile was not noticed");
    g.stand(1, 10);
    assert!(g.player(1)["warp"] != warp && (g.at(1)[0] - home[0]).abs() < 0.3 && (g.at(1)[2] - home[2]).abs() < 0.3, "the walker was set back: {:?}", g.at(1));
    let (cam, at) = (g.at(CAMERA), g.at(1));
    assert_eq!(g.player(CAMERA)["role"]["follow"], 1, "the camera still follows the walker");
    assert!(((cam[0] - at[0]).powi(2) + (cam[2] - at[2]).powi(2)).sqrt() < 2.5, "the camera is with the walker at the spawn: {cam:?} {at:?}");
    // Landing lets go: taking off again later is not a jump back to whoever it was behind.
    g.r.action(CAMERA, Action::RoleFlight).unwrap();
    g.wait(10);
    let p = g.player(CAMERA);
    assert!(p["role"]["flying"] == false && p["role"]["follow"] == 0 && p["wing"].is_null(), "{p}");
    let landed = g.at(CAMERA);
    g.r.action(CAMERA, Action::RoleFlight).unwrap();
    g.wait(30);
    let (p, up) = (g.player(CAMERA), g.at(CAMERA));
    assert!(p["role"]["flying"] == true && p["wing"].is_null() && (up[0] - landed[0]).abs() < 0.05 && (up[2] - landed[2]).abs() < 0.05, "took off at {landed:?}, now at {up:?} {}", p["wing"]);
}

#[test]
fn quest_is_described_once_and_decodes_from_the_wire() {
    let mut e = Engine::new(map());
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":3,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 524288)).unwrap()
    };
    call(json!({"op":"create","room":"r"}));
    let opened = call(json!({"op":"open","room":"r","open":true}));
    let defs = &opened["data"]["quest_defs"];
    assert_eq!(defs["rooms"].as_array().unwrap().len(), 23, "the shipped quest wing including the Aurora Loom");
    assert_eq!(defs["goal"], 12);
    assert!(serde_json::to_vec(defs).unwrap().len() < 12000, "descriptions fit a room property");
    for id in ["wardrobe", "telegraph", "chest", "warehouse", "boiler", "floor", "memory", "mirrors", "bridge", "greenhouse", "kitchen", "library", "mailrush", "scales", "range", "photolab", "cellar", "belfry", "voyage", "safe", "snowman", "curling", "loom"] {
        assert!(defs["rooms"].as_array().unwrap().iter().any(|r| r["id"] == id), "{id} missing");
    }
    assert_eq!(call(json!({"op":"join","room":"r","actor":1,"name":"a"}))["data"]["quest"]["teams"], json!([]));
    let act = |a: Value| json!({"op":"action","room":"r","actor":1,"action":a});
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"deal","size":4}})))["error"], "host_required");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"start","team":1,"room":"kitchen"}})))["error"], "host_required");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"abolish"}})))["error"], "invalid_request");
    assert_eq!(call(act(json!({"action":"quest_press","button":0})))["error"], "not_in_room");
    assert_eq!(call(act(json!({"action":"role_goto","actor":2})))["error"], "operator_required");
    assert_eq!(call(act(json!({"action":"role_follow","actor":0})))["error"], "operator_required");
}

// ---------------------------------------------------------------- difficulty levels

const LEVELS: [Difficulty; 3] = [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard];
fn level_name(level: Difficulty) -> &'static str {
    match level {
        Difficulty::Easy => "easy",
        Difficulty::Normal => "normal",
        Difficulty::Hard => "hard",
    }
}
/// `guests` players in team 1 (actors 1.., in spawn-slot order), the evening at `level`, `room` started.
fn at_level(guests: i32, level: Difficulty, room: &str) -> Game {
    let mut g = Game::new(guests);
    g.host(QuestCommand::Difficulty { level }).unwrap();
    for actor in 1..=guests {
        g.host(QuestCommand::Assign { actor, team: 1 }).unwrap();
    }
    start(&mut g, 1, room);
    assert_eq!(g.room(room)["level"], level_name(level), "{room} runs at the evening's level");
    g
}
/// The room ended solved at its level; what it took goes to the log.
fn solved(g: &mut Game, room: &str, level: Difficulty) -> Value {
    for _ in 0..th(120) {
        if g.result(room).is_some() {
            break;
        }
        g.wait(1);
    }
    let result = g.result(room).unwrap_or_else(|| panic!("{room} at {level:?} is not finished: {}", g.room(room)));
    assert_eq!((result["outcome"].as_str(), result["level"].as_str()), (Some("solved"), Some(level_name(level))), "{room} at {level:?}: {result}");
    eprintln!("{room:10} {:6} solved in {:3} s, {} mistakes", level_name(level), result["seconds"], result["mistakes"]);
    result
}
fn state_of(g: &Game, room: &str) -> Value {
    g.room(room)["state"].clone()
}

fn photo_spots() -> &'static [Value] {
    static SPOTS: std::sync::OnceLock<Vec<Value>> = std::sync::OnceLock::new();
    SPOTS.get_or_init(|| {
        let raw: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        let room = raw["quest"]["rooms"].as_array().unwrap().iter().find(|r| r["id"] == "wardrobe").unwrap();
        room["puzzle"]["photo"]["spots"].as_array().unwrap().clone()
    })
}
/// Match the wording the player sees to the furniture it describes. The room definition sent to clients
/// does not give away which search point answers each riddle.
fn photo_riddle(run: &Value) -> usize {
    let p = &run["state"]["photo"];
    assert!(p["riddle"].is_string(), "expected a riddle: {p}");
    let index = photo_spots().iter().position(|spot| spot["riddle"] == p["riddle"]).expect("an authored riddle");
    let guided = run["level"] == "easy" || run["hint"].is_string();
    assert_eq!(p["clue"], if guided { json!(index) } else { Value::Null });
    assert_eq!(p["searched"][index], 0, "a new clue must be searchable");
    index
}
fn photo_action(run: &Value, button: usize) -> Action {
    Action::QuestPress { button, begun: run["begun"].as_u64(), attempt: run["state"]["photo"]["attempt"].as_u64().map(|n| n as u32) }
}
fn photo_press(g: &mut Game, actor: i32, button: usize) -> Result<(), String> {
    g.r.action(actor, photo_action(&g.room("wardrobe"), button))
}
fn photo_search(g: &mut Game, actor: i32, def: &Value, index: usize) {
    let centre = p3(&def["center"]);
    let spot = &def["puzzle"]["photo"]["spots"][index];
    let at = p3(&spot["at"]);
    let (dx, dz) = (centre[0] - at[0], centre[2] - at[2]);
    let far = dx.hypot(dz).max(0.01);
    // Approach from the open floor, including when the previous clue was behind other furniture.
    assert!(g.walk_near(actor, centre[0], centre[2], 0.65, |_| None));
    assert!(g.walk_near(actor, at[0] + dx / far * 0.9, at[2] + dz / far * 0.9, 0.3, |_| None), "could not get to {}", spot["name"]);
    photo_press(g, actor, index).unwrap_or_else(|e| panic!("{}: {e}", spot["name"]));
    g.wait(2);
}

/// Follow only the currently visible riddle. The signs revealed by the team give the buttons to press at the frame.
fn photo_buttons(g: &mut Game, actor: i32, def: &Value) -> Vec<usize> {
    let mut run = g.room("wardrobe");
    let count = def["puzzle"]["photo"]["spots"].as_array().unwrap().len();
    let need = match run["level"].as_str().unwrap() {
        "easy" => 2,
        "normal" => 3,
        "hard" => 4,
        _ => unreachable!(),
    };
    let p = &run["state"]["photo"];
    assert_eq!(p["need"], need);
    for step in p["trail"].as_array().unwrap().len()..need {
        let index = photo_riddle(&run);
        photo_search(g, actor, def, index);
        run = g.room("wardrobe");
        let p = &run["state"]["photo"];
        assert_eq!(p["trail"].as_array().unwrap().len(), step + 1);
        assert_eq!(p["trail"][step]["spot"], index);
        assert_eq!(p["found"], false, "a sign cannot reveal the photograph");
    }
    let p = &run["state"]["photo"];
    assert!(p["riddle"].is_null() && p["clue"].is_null(), "the last clue is still locked");
    let keys = def["puzzle"]["photo"]["keys"].as_array().unwrap();
    assert_eq!(keys.len(), 4);
    let mut buttons: Vec<_> = p["trail"].as_array().unwrap().iter().map(|token| {
        let sign = token["sign"].as_u64().unwrap() as usize;
        assert!(sign < keys.len());
        count + sign
    }).collect();
    if run["level"] == "hard" {
        buttons.reverse();
    }
    buttons
}

/// Open the frame lock, follow its last riddle and carry the half back. Returns the final spot's index.
fn photo_up(g: &mut Game, actor: i32) -> usize {
    let def = g.def("wardrobe");
    let centre = p3(&def["center"]);
    let prop = *usizes(&def["props"]).last().unwrap();
    let frame = p3(&def["puzzle"]["photo"]["frame"]);
    let buttons = photo_buttons(g, actor, &def);
    let entered = state_of(g, "wardrobe")["photo"]["entered"].as_u64().unwrap() as usize;
    assert!(g.walk(actor, frame[0], frame[2] - 1.3));
    for (step, button) in buttons.into_iter().enumerate().skip(entered) {
        photo_press(g, actor, button).unwrap();
        assert_eq!(state_of(g, "wardrobe")["photo"]["entered"], step + 1);
    }
    let run = g.room("wardrobe");
    let p = &run["state"]["photo"];
    let index = photo_riddle(&run);
    assert!(p["found"] == false && g.prop(prop)[1] < 0., "the half still needs to be searched for");
    photo_search(g, actor, &def, index);
    assert_eq!(state_of(g, "wardrobe")["photo"]["found"], true);
    // (A half found on top of something falls down first.)
    g.wait(45);
    let from = g.prop(prop);
    // Up to it from the room's side, stopping short of it (walked into, it is knocked away like anything light).
    let (dx, dz) = (centre[0] - from[0], centre[2] - from[2]);
    let far = (dx * dx + dz * dz).sqrt().max(0.01);
    assert!(g.walk_near(actor, from[0] + dx / far * 1.3, from[2] + dz / far * 1.3, 0.3, |_| None), "could not get to the half at {from:?}");
    let from = g.prop(prop);
    let me = g.at(actor);
    let (dx, dz, dy) = (from[0] - me[0], from[2] - me[2], from[1] - me[1] - 0.65);
    g.drive(actor, Input { yaw: dx.atan2(dz).to_degrees(), pitch: (-dy).atan2((dx * dx + dz * dz).sqrt()).to_degrees(), ..Default::default() });
    g.r.action(actor, Action::PropGrab { prop, point: None }).unwrap_or_else(|e| panic!("take the half at {from:?} from {me:?}: {e}"));
    // Lifted and turned toward the frame the way a 2 kg carrier turns with a load (the stock grabber on PhysX).
    let at = g.at(actor);
    g.swing(actor, prop, frame, 1.2, at[1] + 0.25, |g2, hand| Input { pull: Some([hand[0], at[1] + 0.6, hand[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    // Carried before one at chest height to the frame, which takes it.
    let ahead = move |at: [f32; 3]| {
        let (dx, dz) = (frame[0] - at[0], frame[2] - at[2]);
        let far = (dx * dx + dz * dz).sqrt().max(0.01);
        Some([at[0] + dx / far * 1.2, at[1] + 0.6, at[2] + dz / far * 1.2])
    };
    let (nx, nz) = (centre[0] - frame[0], centre[2] - frame[2]);
    let far = (nx * nx + nz * nz).sqrt().max(0.01);
    for _ in 0..3 {
        if state_of(g, "wardrobe")["photo"]["placed"] == true {
            break;
        }
        g.walk_near(actor, frame[0] + nx / far * 0.8, frame[2] + nz / far * 0.8, 0.3, ahead);
        for _ in 0..th(30) {
            g.drive(actor, Input { pull: Some([frame[0], frame[1] - 0.3, frame[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
    }
    assert_eq!(state_of(g, "wardrobe")["photo"]["placed"], true, "the half did not go up in the frame: {} at {:?}", state_of(g, "wardrobe"), g.prop(prop));
    assert!(g.player(actor)["grab"].is_null(), "up in the frame, it is out of the hand");
    index
}
fn play_wardrobe(g: &mut Game, members: &[i32]) {
    if state_of(g, "wardrobe")["photo"]["placed"] != true {
        photo_up(g, members[0]);
    }
    let state = state_of(g, "wardrobe");
    let mut weights = [0u8; 32];
    weights[state["face"].as_u64().unwrap() as usize] = 100;
    for (actor, costume) in members.iter().zip(state["costumes"].as_array().unwrap()) {
        // (Both are no-ops when nothing changes.)
        let _ = g.r.action(*actor, Action::Costume { preset: costume.as_u64().unwrap() as u8 });
        let _ = g.r.action(*actor, Action::Expression { weights });
    }
}
/// Actor 2 stands on the buttons' side of the glass and presses what the board says.
fn play_telegraph(g: &mut Game) {
    let buttons: Vec<[f32; 3]> = g.def("telegraph")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    for b in usizes(&state_of(g, "telegraph")["code"]) {
        assert!(g.walk(2, buttons[b][0] - 0.9, buttons[b][2]), "button {b} unreachable");
        g.press(2, b).unwrap();
    }
}
fn play_boiler(g: &mut Game, members: &[i32]) {
    let valves: Vec<[f32; 3]> = g.def("boiler")["puzzle"]["valves"].as_array().unwrap().iter().map(p3).collect();
    for (k, actor) in members.iter().enumerate() {
        let (v, at) = (valves[k], g.at(*actor));
        let (dx, dz) = (at[0] - v[0], at[2] - v[2]);
        let far = (dx * dx + dz * dz).sqrt();
        assert!(g.walk(*actor, v[0] + dx / far, v[2] + dz / far), "valve {k} unreachable");
    }
    let state = state_of(g, "boiler");
    // Let off a little before the top of the band: one vent (14) still leaves the gauge in it.
    let high = state["band"][1].as_f64().unwrap() as i64 - 3;
    // Hard (2.25) sends part of a let-off into the next boiler: a stoker waits while the next one is too high
    // for it, and lets off a little earlier (the band is 40-60 there, a press takes 14 off).
    let coupled = state["coupled"].as_f64().unwrap_or(0.) as i64;
    let top = state["band"][1].as_f64().unwrap() as i64;
    let owners: Vec<i64> = state["owners"].as_array().unwrap().iter().map(|o| o.as_i64().unwrap()).collect();
    for (i, o) in owners.iter().enumerate() {
        assert_eq!(*o, members[i % members.len()] as i64, "valve {i} is its stoker's");
    }
    for _ in 0..th(30 * 90) {
        let mut pressure: Vec<i64> = state_of(g, "boiler")["pressure"].as_array().map(|p| p.iter().map(|x| x.as_i64().unwrap()).collect()).unwrap_or_default();
        let n = pressure.len();
        for _pass in 0..2 {
            for i in 0..n {
                let ready = if coupled > 0 { pressure[i] >= top - 5 } else { pressure[i] > high };
                if ready && pressure[(i + 1) % n] + coupled <= top - 1 {
                    g.press(members[i % members.len()], i).unwrap();
                    pressure[i] -= 14;
                    pressure[(i + 1) % n] += coupled;
                }
            }
        }
        g.wait(1);
        if g.result("boiler").is_some() {
            return;
        }
    }
}
/// The walker (actor 1) follows the drawn path; the guide (actor 2) stays on the gallery.
/// Both halves (2.25): actor 1 walks while 2 guides, then they swap places and 2 walks a new path.
fn play_floor(g: &mut Game) {
    play_floor_actor(g, 1);
    g.wait(5);
    let state = state_of(g, "floor");
    assert_eq!((state["half"].as_u64(), state["arrived"].as_u64()), (Some(1), Some(0)), "across, the walker and the guide swap: {state}");
    assert!(g.at(1)[1] > 2.5 && g.at(2)[1] < 1.5, "the walker went up to the gallery, the guide down to the floor: {:?} {:?}", g.at(1), g.at(2));
    play_floor_actor(g, 2);
}
fn play_floor_actor(g: &mut Game, actor: i32) {
    let def = g.def("floor");
    let puzzle = &def["puzzle"];
    let (origin, tile) = (p3(&puzzle["origin"]), puzzle["tile"].as_f64().unwrap() as f32);
    let (cols, rows) = (puzzle["cols"].as_u64().unwrap() as usize, puzzle["rows"].as_u64().unwrap() as usize);
    let safe: Vec<bool> = state_of(g, "floor")["safe"].as_array().unwrap().iter().map(|s| s == 1).collect();
    let centre = |c: usize, r: usize| (origin[0] + (c as f32 + 0.5) * tile, origin[2] + (r as f32 + 0.5) * tile);
    let home = g.at(actor);
    let mut col = (0..cols).find(|c| safe[*c]).unwrap();
    let (x, z) = centre(col, 0);
    assert!(g.walk(actor, home[0], origin[2] - 0.7) && g.walk(actor, x, origin[2] - 0.7) && g.walk(actor, x, z));
    for row in 0..rows {
        // Along this row to a tile whose forward neighbour is safe (or the last row), then a step forward.
        let next = (0..cols).filter(|c| safe[row * cols + c] && (row + 1 == rows || safe[(row + 1) * cols + c])).min_by_key(|c| c.abs_diff(col)).expect("path continues");
        let range: Vec<usize> = if next >= col { (col..=next).collect() } else { (next..=col).rev().collect() };
        for c in range {
            let (x, z) = centre(c, row);
            assert!(g.walk(actor, x, z));
        }
        col = next;
        if row + 1 < rows {
            let (x, z) = centre(col, row + 1);
            assert!(g.walk(actor, x, z));
        }
    }
    // Stop when swapped. The old goal is unreachable from the gallery, and walking into its
    // glass until walk() times out would miss the start of the second crossing's lamp sweep.
    // Approach just inside the finish strip. The bench blocks its centre in the middle columns.
    let goal = p3(&puzzle["goal"]["min"])[2] + 0.25;
    for _ in 0..red_native_world::ticks(3.) {
        let [_, y, z] = g.at(actor);
        if y > 2.5 || z >= goal - 0.15 { return; }
        g.drive(actor, Input { direction: [0., (goal - z).min(1.)], ..Default::default() });
    }
    panic!("walker {actor} could not reach the goal: {:?}", g.at(actor));
}
/// Every drawer in play is looked into two at a time, then the pairs not found by luck are opened.
fn play_memory(g: &mut Game) {
    let drawers: Vec<[f32; 3]> = g.def("memory")["puzzle"]["drawers"].as_array().unwrap().iter().map(p3).collect();
    let shown = |g: &Game, d: usize| g.room("memory")["state"]["drawers"][d].as_i64().unwrap_or(-3);
    let open = |g: &mut Game, d: usize| -> i64 {
        assert!(g.walk(1, drawers[d][0], drawers[d][2] - 1.0), "drawer {d} unreachable");
        g.press(1, d).unwrap_or_else(|e| panic!("drawer {d}: {e}"));
        shown(g, d)
    };
    let live: Vec<usize> = (0..drawers.len()).filter(|d| shown(g, *d) != -2).collect();
    let mut seen = vec![-1i64; drawers.len()];
    for pair in live.chunks(2) {
        for d in pair {
            if g.result("memory").is_none() {
                seen[*d] = open(g, *d);
            }
        }
    }
    for symbol in 0..(live.len() / 2) as i64 {
        let pair: Vec<usize> = live.iter().copied().filter(|d| seen[*d] == symbol).collect();
        if g.result("memory").is_none() && shown(g, pair[0]) == -1 {
            assert_eq!(pair.len(), 2, "symbol {symbol} lies in two drawers: {seen:?}");
            open(g, pair[0]);
            open(g, pair[1]);
        }
    }
}
/// Lay a plank of the bridge across the gap (centre `c`) alone, the way one does it with a thing that heavy: a
/// plank weighs 2.6 kg and the stock grabber pulls a held point at most 28.8/m m/s² (11.1 here, against gravity's
/// 9.81), so one pair of hands holds it up only from right over it, and a plank pulled at from a step away drags
/// along the floor and drops into the gap at its near edge. Taken by its middle from beside it, lifted where it lies,
/// led along the room with the hand kept over it (moving on only as far as it keeps up) and the carrier a step to its
/// side, out over the gap from the near edge, let down onto the slots and let go.
fn lay_plank(g: &mut Game, actor: i32, plank: usize, c: [f32; 3]) {
    let from = g.prop(plank);
    // A step to the side of it, clear of its 3.8 m along the room.
    let side = from[0] - 1.3;
    assert!(g.walk(actor, side, from[2]), "could not walk up beside the plank: {:?}", g.at(actor));
    g.drive(actor, Input { yaw: 90., pitch: 40., ..Default::default() });
    g.r.action(actor, Action::PropGrab { prop: plank, point: None }).unwrap();
    // The hand's way: up where it lies (the plank then hangs half a metre up), along the room to over the gap's
    // middle, and down until the plank rests on the slots. The carrier stays on the floor before the edge.
    let high = c[1] + 0.85;
    let way = [[from[0], high, from[2]], [c[0], high, c[2]], [c[0], c[1] + 0.25, c[2]]];
    let edge = c[2] - 2.7;
    let mut hand = [from[0], from[1] + 0.35, from[2]];
    let pace = 0.6 / red_native_world::TICK_HZ as f32;
    for to in way {
        for _ in 0..red_native_world::ticks(20.) {
            let load = g.prop(plank);
            let gap = apart(hand, to);
            if gap < 0.01 && apart(load, [to[0], load[1], to[2]]) < 0.1 {
                break;
            }
            // (It hangs some 0.35 m under the hand when held up; it is let catch up when further off than that.)
            if flat(load, hand) < 0.2 && load[1] > hand[1] - 0.6 {
                let k = (pace / gap.max(0.0001)).min(1.);
                hand = [0, 1, 2].map(|i| hand[i] + (to[i] - hand[i]) * k);
            }
            let me = g.at(actor);
            let walk = heading(me, side, hand[2].min(edge), 1.);
            g.drive(actor, Input { pull: Some(hand), turn: Some([0., 0., 0., 1.]), ..walk });
        }
    }
    // Let down onto the slots, held there a moment, then let go without a throw.
    for _ in 0..th(30) {
        g.drive(actor, Input { pull: Some(hand), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    }
    let (at, q) = pose(g, plank);
    g.drive(actor, Input { pull: Some(on_prop(at, q, [0.; 3])), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    g.r.action(actor, Action::PropRelease).unwrap();
    g.stand(actor, 60);
}
fn play_bridge(g: &mut Game) {
    let def = g.def("bridge");
    let plank = usizes(&def["props"])[1];
    let (c, goal) = (p3(&def["center"]), def["puzzle"]["goal"].clone());
    lay_plank(g, 1, plank, c);
    let laid = g.prop(plank);
    assert!(g.walk(1, laid[0], c[2] - 3.2));
    g.walk(1, laid[0], (p3(&goal["min"])[2] + p3(&goal["max"])[2]) / 2.);
}
fn play_greenhouse(g: &mut Game) {
    let def = g.def("greenhouse");
    let (cols, rows) = (def["puzzle"]["cols"].as_u64().unwrap() as usize, def["puzzle"]["rows"].as_u64().unwrap() as usize);
    let state = state_of(g, "greenhouse");
    let (shape, turn) = (usizes(&state["shape"]), usizes(&state["turn"]));
    let (enter, leave) = (state["enter"].as_u64().unwrap() as usize, state["leave"].as_u64().unwrap() as usize);
    let mut path = Vec::new();
    assert!(pipe_search(enter * cols, 4, cols, rows, leave, &shape, &mut vec![false; cols * rows], &mut path), "the drawn wall has a way through");
    for (cell, mask) in path {
        // The fewest quarter turns that give the piece both openings (none if it has them): the water may
        // already run through before the last piece, and then the team is out of the room.
        let presses = (0..4).find(|k| pipe_bits(shape[cell], (turn[cell] + k) % 4) & mask == mask).unwrap();
        if presses == 0 || g.result("greenhouse").is_some() {
            continue;
        }
        let tile = p3(&def["puzzle"]["tiles"][cell]);
        g.walk(1, tile[0], tile[2] - 0.75);
        for _ in 0..presses {
            g.press(1, cell).unwrap_or_else(|e| panic!("turn piece {cell}: {e}"));
        }
    }
}
fn play_kitchen(g: &mut Game) {
    let def = g.def("kitchen");
    let kinds: Vec<String> = def["puzzle"]["kinds"].as_array().unwrap().iter().map(|k| k.as_str().unwrap().to_string()).collect();
    let props = usizes(&def["props"]);
    let shipped = map();
    let of = |kind: &str| *props.iter().find(|i| shipped.props[**i].kind == kind).unwrap();
    let (lo, hi) = (p3(&def["puzzle"]["zone"]["min"]), p3(&def["puzzle"]["zone"]["max"]));
    let zc = (lo[2] + hi[2]) / 2.;
    // Five places on the counter in two staggered rows. Things are brought from the room's south side: the far
    // row is filled first, so nothing is carried over what is already down, each at the free place nearest the
    // side it comes from.
    let mut far: Vec<[f32; 3]> = [0.3, 0.9, 1.5].iter().map(|x| [lo[0] + x, lo[1], zc + 0.2]).collect();
    let mut near: Vec<[f32; 3]> = [0.6, 1.2].iter().map(|x| [lo[0] + x, lo[1], zc - 0.2]).collect();
    for k in usizes(&state_of(g, "kitchen")["recipe"]) {
        let home = g.prop(of(&kinds[k]));
        let row = if far.is_empty() { &mut near } else { &mut far };
        let pick = (0..row.len()).min_by(|a, b| (row[*a][0] - home[0]).abs().total_cmp(&(row[*b][0] - home[0]).abs())).unwrap();
        let place = row.remove(pick);
        g.carry(1, of(&kinds[k]), place);
        g.wait(20);
    }
}
fn play_library(g: &mut Game) {
    let def = g.def("library");
    let kinds: Vec<String> = def["puzzle"]["kinds"].as_array().unwrap().iter().map(|k| k.as_str().unwrap().to_string()).collect();
    let wants = usizes(&state_of(g, "library")["wants"]);
    let shipped = map();
    for (n, i) in usizes(&def["props"]).into_iter().enumerate() {
        let kind = kinds.iter().position(|k| *k == shipped.props[i].kind).unwrap();
        let desk = wants.iter().position(|w| *w == kind).unwrap();
        let (lo, hi) = (p3(&def["puzzle"]["bins"][desk]["min"]), p3(&def["puzzle"]["bins"][desk]["max"]));
        g.carry(1, i, [(lo[0] + hi[0]) / 2. + if n < 4 { -0.3 } else { 0.3 }, lo[1], (lo[2] + hi[2]) / 2.]);
    }
}
/// One throw from `stand` straight up the range, always the same swing; how far from the thrower the ball first came down.
fn throw_ball(g: &mut Game, balls: &[usize], line: f32, stand: [f32; 2]) -> f32 {
    throw_ball_by(g, 1, balls, line, stand)
}
fn throw_ball_by(g: &mut Game, actor: i32, balls: &[usize], line: f32, stand: [f32; 2]) -> f32 {
    let ball = *balls.iter().find(|b| g.prop(**b)[2] < line - 0.2).expect("a ball behind the line");
    let b = g.prop(ball);
    assert!(g.walk(actor, b[0], b[2] - 1.1), "walk to the ball");
    g.drive(actor, Input { yaw: 0., pitch: 35., ..Default::default() });
    g.r.action(actor, Action::PropGrab { prop: ball, point: None }).unwrap();
    let chest = move |at: [f32; 3]| Some([at[0], at[1] + 0.5, at[2] + 1.0]);
    assert!(g.walk_with(actor, stand[0], stand[1], chest), "carry the ball to {stand:?}");
    let at = g.at(actor);
    let eye = [at[0], at[1] + 0.6, at[2]];
    for _ in 0..th(40) {
        g.drive(actor, Input { yaw: 0., pull: Some([eye[0], eye[1], eye[2] + 1.1]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    }
    let pitch = -20f32;
    for _ in 0..th(4) {
        g.drive(actor, Input { yaw: 0., pitch, pull: Some([eye[0], eye[1] - 3.4 * pitch.to_radians().sin(), eye[2] + 3.4 * pitch.to_radians().cos()]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    }
    g.r.action(actor, Action::PropRelease).unwrap();
    let (mut down, mut last) = (None, g.prop(ball));
    for _ in 0..th(150) {
        g.stand(actor, 1);
        let now = g.prop(ball);
        if down.is_none() && last[1] - now[1] > 0.01 && now[1] < 0.75 {
            down = Some(now[2] - at[2]);
        }
        last = now;
    }
    down.expect("the ball came down")
}
fn play_range(g: &mut Game) {
    play_range_by(g, &[1]);
}
/// The tubs hit in order, the throwers taking turns (2.25: with two or more, a hit counts only from another hand).
fn play_range_by(g: &mut Game, throwers: &[i32]) {
    let def = g.def("range");
    let balls = usizes(&def["props"]);
    let order = usizes(&state_of(g, "range")["order"]);
    let line = p3(&def["puzzle"]["field"]["min"])[2] - 0.35;
    let spawn = g.at(throwers[0]);
    let centre = |target: usize| {
        let (lo, hi) = (p3(&def["puzzle"]["targets"][target]["min"]), p3(&def["puzzle"]["targets"][target]["max"]));
        [(lo[0] + hi[0]) / 2., 0., (lo[2] + hi[2]) / 2.]
    };
    // A sighting throw up the middle, then each tub from as far behind it as the ball flies.
    let reach = throw_ball(g, &balls, line, [spawn[0], line - 0.5]);
    g.wait(30);
    for (n, target) in order.iter().enumerate() {
        let aim = centre(*target);
        let (mut distance, mut landed) = (reach, false);
        for _ in 0..6 {
            let far = throw_ball_by(g, throwers[n % throwers.len()], &balls, line, [aim[0], (aim[2] - distance).min(line - 0.35)]);
            let hit = state_of(g, "range")["hit"].as_u64().unwrap_or(order.len() as u64) as usize;
            if g.result("range").is_some() || hit == n + 1 {
                landed = true;
                break;
            }
            assert_eq!(hit, n, "a miss costs nothing: {}", g.room("range"));
            distance = far;
        }
        assert!(landed, "tub {target} at {aim:?} is hit from behind the line");
    }
}
#[test]
fn photolab_latches_the_first_correct_call_until_the_next_exposure() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "photolab");
    let state = state_of(&g, "photolab");
    let frames = g.def("photolab")["puzzle"]["buttons"].clone();
    let i = state["symbols"].as_array().unwrap().iter().position(|v| *v == state["show"]).unwrap();
    assert_eq!(state["accepted"], false);
    approach(&mut g, 2, p3(&frames[i]), 1.2);
    g.press(2, i).unwrap();
    let latched = state_of(&g, "photolab");
    assert_eq!(latched["accepted"], true);
    assert_eq!(latched["streak"], 1);
    let next = if i == 0 { 1 } else { i - 1 };
    approach(&mut g, 2, p3(&frames[next]), 1.2);
    g.press(2, next).unwrap();
    assert_eq!(g.room("photolab")["mistakes"], 0);
    assert_eq!(state_of(&g, "photolab")["streak"], 1);
    g.wait(30 * 9);
    let fresh = state_of(&g, "photolab");
    assert!(fresh["until"].as_u64().unwrap() > latched["until"].as_u64().unwrap());
    assert_eq!(fresh["accepted"], false);
}

fn play_photolab(g: &mut Game) {
    let frames: Vec<[f32; 3]> = g.def("photolab")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let frame_of = |g: &Game, sign: u64| usizes(&state_of(g, "photolab")["symbols"]).iter().position(|s| *s as u64 == sign).unwrap();
    for _ in 0..60 {
        if g.result("photolab").is_some() {
            return;
        }
        let sign = state_of(g, "photolab")["show"].as_u64().unwrap();
        let frame = frame_of(g, sign);
        approach(g, 2, frames[frame], 1.3);
        if state_of(g, "photolab")["show"].as_u64() == Some(sign) {
            let _ = g.press(2, frame);
        }
        // Until the next sign is called.
        for _ in 0..th(400) {
            if g.result("photolab").is_some() || state_of(g, "photolab")["show"].as_u64() != Some(sign) {
                break;
            }
            g.stand(2, 1);
        }
    }
}
fn play_cellar(g: &mut Game) {
    let marks: Vec<[f32; 3]> = g.def("cellar")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let state = state_of(g, "cellar");
    let (symbols, code) = (usizes(&state["symbols"]), usizes(&state["code"]));
    for sign in code {
        let mark = symbols.iter().position(|s| *s == sign).unwrap();
        approach(g, 1, marks[mark], 1.2);
        g.press(1, mark).unwrap_or_else(|e| panic!("mark {sign}: {e}"));
    }
}
/// Listen to each playing (every new beat is one bell), then ring it back.
fn play_belfry(g: &mut Game) {
    let bells: Vec<[f32; 3]> = g.def("belfry")["puzzle"]["bells"].as_array().unwrap().iter().map(p3).collect();
    for _ in 0..12 {
        if g.result("belfry").is_some() {
            return;
        }
        let s = state_of(g, "belfry");
        let (round, first) = (s["round"].as_u64().unwrap() as usize, s["first"].as_u64().unwrap() as usize);
        let (mut heard, mut beat) = (Vec::new(), s["beat"].as_u64().unwrap());
        for _ in 0..th(900) {
            let s = state_of(g, "belfry");
            if s["beat"].as_u64().unwrap() != beat {
                beat = s["beat"].as_u64().unwrap();
                heard.push(s["cue"].as_i64().unwrap() as usize);
            }
            if s["listening"] == true {
                break;
            }
            g.stand(1, 1);
        }
        assert_eq!(heard.len(), first + round, "round {round} plays {} notes: {heard:?}", first + round);
        for bell in &heard {
            approach(g, 1, bells[*bell], 1.2);
            g.press(1, *bell).unwrap_or_else(|e| panic!("ring {bell}: {e}"));
        }
        g.wait(2);
    }
}
/// Both riders key the signs in as the train leaves.
fn play_voyage(g: &mut Game) {
    ride_and_enter(g, 0);
}
/// Ride the lap and put each sign in the lock as soon as the train has passed it (2.25: not before), the two
/// riders taking turns. Checks on the way that a symbol is readable only near its sign. Returns the tick the
/// last one went in.
fn ride_and_enter(g: &mut Game, from: usize) -> u64 {
    let code = usizes(&state_of(g, "voyage")["code"]);
    let mut entered = from;
    for _ in 0..th(30 * 240) {
        let room = g.room("voyage");
        if room["team"] == 0 || !room["finale"].is_null() {
            break;
        }
        let state = &room["state"];
        let (passed, near) = (state["passed"].as_u64().unwrap() as usize, state["near"].as_u64().unwrap() as usize);
        assert!(near <= passed + 1 && near >= passed, "only the next sign is readable ahead: {state}");
        if entered < code.len() && passed > entered {
            g.press(if entered % 2 == 0 { 1 } else { 2 }, code[entered]).unwrap();
            entered += 1;
            if entered == code.len() {
                return g.snap()["tick"].as_u64().unwrap_or(0);
            }
        } else if entered < code.len() && passed == entered && near == passed {
            assert_eq!(g.press(1, code[entered]).unwrap_err(), "sign_ahead", "a sign not yet passed does not go in");
        }
        g.wait(1);
    }
    panic!("the lap ended with {entered} of {} signs in the lock: {}", code.len(), g.room("voyage"));
}

/// Every room the shipped map has, solved by the simulated players at every level from what the room shows.
fn play_at(level: Difficulty, room: &str) {
    let (guests, members): (i32, &[i32]) = match room {
        "telegraph" | "floor" | "library" | "photolab" | "voyage" | "chest" | "mirrors" => (2, &[1, 2]),
        "boiler" | "wardrobe" => (4, &[1, 2, 3, 4]),
        _ => (1, &[1]),
    };
    let mut g = at_level(guests, level, room);
    let limit = g.room(room)["limit"].as_u64().unwrap() as u32;
    match room {
        "wardrobe" => play_wardrobe(&mut g, members),
        "telegraph" => play_telegraph(&mut g),
        "boiler" => play_boiler(&mut g, members),
        "floor" => play_floor(&mut g),
        "memory" => play_memory(&mut g),
        "bridge" => play_bridge(&mut g),
        "greenhouse" => play_greenhouse(&mut g),
        "kitchen" => play_kitchen(&mut g),
        "library" => play_library(&mut g),
        "range" => play_range(&mut g),
        "photolab" => play_photolab(&mut g),
        "cellar" => play_cellar(&mut g),
        "belfry" => play_belfry(&mut g),
        "voyage" => play_voyage(&mut g),
        "chest" => {
            play_chest(&mut g, members);
        }
        "warehouse" => {
            play_warehouse(&mut g, 1);
        }
        "mirrors" => {
            // Easy never leaves the last mirror half a turn off, hard always does.
            let (_, trick) = play_mirrors(&mut g, members);
            match level {
                Difficulty::Easy => assert!(!trick, "easy needed the half turn of the last mirror"),
                Difficulty::Hard => assert!(trick, "hard did not need the half turn of the last mirror"),
                Difficulty::Normal => {}
            }
        }
        _ => unreachable!(),
    }
    let result = solved(&mut g, room, level);
    // Played without a slip (memory's mismatches are how the pairs are learnt; a gauge can blow while the
    // team walks to the valves one after another), and the team was paid for the level.
    if room != "memory" && room != "boiler" {
        assert_eq!(result["mistakes"], 0, "{room} at {level:?}");
    }
    // Paid by the 2.25 formula: the perfect team is fast, so a run without a slip pays the most there is
    // at its level (easy 6, normal 10, hard 15); the night run ends with its last sign passed, later in its lap.
    let points = g.snap()["quest"]["scores"].as_array().unwrap().iter().find(|s| s["actor"] == 1).unwrap()["points"].as_i64().unwrap();
    let mistakes = result["mistakes"].as_u64().unwrap() as u32;
    // (Memory's mismatches are counted but never fined.)
    let fines = if level == Difficulty::Hard && room != "memory" { 10 * mistakes } else { 0 };
    assert_eq!(points, pays(level, limit, result["seconds"].as_u64().unwrap() as u32 + fines, mistakes), "{room} at {level:?} pays by the formula: {result}");
    assert_eq!(result["points"].as_i64(), Some(points), "the result says what it paid");
    if mistakes == 0 && room != "voyage" {
        // At least a third of the time left and no slip (the mail's 78 s of 180 on hard is under two thirds).
        assert!(points >= pays(level, 3, 2, 0), "{room} at {level:?}: a fast clean run pays near the most ({points})");
    }
}
macro_rules! at_every_level {
    ($($name:ident: $room:literal),* $(,)?) => {$(
        #[test]
        fn $name() {
            for level in LEVELS {
                play_at(level, $room);
            }
        }
    )*};
}
/// Start `room` again and again (skipping it in between) and collect what `measure` reads off each draw.
fn draws(g: &mut Game, room: &str, times: usize, measure: impl Fn(&Value) -> f32) -> Vec<f32> {
    let mut out = Vec::new();
    for n in 0..times {
        if n > 0 {
            g.host(QuestCommand::Skip { room: room.into() }).unwrap();
            start(g, 1, room);
        }
        out.push(measure(&g.room(room)));
    }
    out
}
fn mean(v: &[f32]) -> f32 {
    v.iter().sum::<f32>() / v.len() as f32
}
/// The fewest pipe pieces a way through the drawn wall can take (breadth first over piece and side entered).
fn pipe_route(state: &Value, cols: usize, rows: usize) -> usize {
    let shape = usizes(&state["shape"]);
    let (enter, leave) = (state["enter"].as_u64().unwrap() as usize, state["leave"].as_u64().unwrap() as usize);
    let mut seen = std::collections::HashSet::new();
    let mut queue = std::collections::VecDeque::from([(enter * cols, 4u8, 1usize)]);
    while let Some((cell, from, length)) = queue.pop_front() {
        if !seen.insert((cell, from)) {
            continue;
        }
        let (c, r) = (cell % cols, cell / cols);
        for (out, dc, dr, back) in [(1u8, 1isize, 0isize, 4u8), (2, 0, 1, 8), (4, -1, 0, 1), (8, 0, -1, 2)] {
            let mask = from | out;
            if out == from || !(0..4).any(|t| pipe_bits(shape[cell], t) & mask == mask) {
                continue;
            }
            if out == 1 && c == cols - 1 && r == leave {
                return length;
            }
            let (nc, nr) = (c as isize + dc, r as isize + dr);
            if nc >= 0 && nr >= 0 && nc < cols as isize && nr < rows as isize {
                queue.push_back((nr as usize * cols + nc as usize, back, length + 1));
            }
        }
    }
    panic!("no way through {state}")
}

#[test]
fn hard_is_harder_and_easy_easier_room_by_room() {
    // What each level draws, room by room: [easy, normal, hard].
    let mut seen: std::collections::BTreeMap<&str, Vec<Value>> = Default::default();
    for level in LEVELS {
        for (room, guests) in [("wardrobe", 2), ("telegraph", 2), ("boiler", 4), ("memory", 1), ("kitchen", 1), ("range", 1), ("photolab", 2), ("cellar", 1), ("belfry", 1), ("voyage", 2), ("library", 2)] {
            let g = at_level(guests, level, room);
            seen.entry(room).or_default().push(g.room(room));
        }
    }
    let each = |room: &str, read: &dyn Fn(&Value) -> Value| -> Vec<Value> { seen[room].iter().map(read).collect() };
    let len = |key: &'static str| move |r: &Value| json!(r["state"][key].as_array().unwrap().len());
    // Time: half as long again, as authored, three quarters; the night run keeps the train's lap.
    assert_eq!(each("telegraph", &|r| r["limit"].clone()), [json!(450), json!(300), json!(225)]);
    assert_eq!(each("wardrobe", &|r| r["limit"].clone()), [json!(540), json!(360), json!(270)]);
    assert_eq!(each("voyage", &|r| r["limit"].clone()), [json!(240), json!(240), json!(240)]);
    // Lengths of codes, recipes, orders, runs and tunes.
    assert_eq!(each("telegraph", &len("code")), [json!(4), json!(6), json!(9)], "telegraph code");
    assert_eq!(each("kitchen", &len("recipe")), [json!(3), json!(4), json!(5)], "kitchen recipe");
    assert_eq!(each("range", &len("order")), [json!(3), json!(4), json!(5)], "range order");
    assert_eq!(each("cellar", &len("code")), [json!(3), json!(4), json!(4)], "cellar marks (hard moves them about instead)");
    assert_eq!(each("voyage", &len("code")), [json!(3), json!(5), json!(5)], "night run signs");
    assert_eq!(each("voyage", &|r| r["state"]["in_time"].clone()), [json!(false), json!(false), json!(true)]);
    assert_eq!(each("photolab", &|r| json!([r["state"]["length"], r["state"]["window"]])), [json!([4, 9]), json!([5, 7]), json!([6, 5])], "relay run and window");
    assert_eq!(each("belfry", &|r| json!([r["state"]["rounds"], r["state"]["first"]])), [json!([3, 2]), json!([4, 3]), json!([5, 3])], "bell rounds and first tune");
    // Tolerances and holds.
    assert_eq!(each("boiler", &|r| json!([r["state"]["band"], r["state"]["hold"]])), [json!([[30., 70.], 10]), json!([[35., 65.], 15]), json!([[40., 60.], 20])], "boiler band and hold");
    assert_eq!(each("wardrobe", &|r| r["state"]["hold"].clone()), [json!(1), json!(1), json!(4)], "wardrobe hold");
    assert_eq!(each("library", &|r| r["state"]["strict"].clone()), [json!(false), json!(false), json!(true)]);
    // Memory: two pairs fewer on easy, the last drawers out of play.
    assert_eq!(each("memory", &|r| json!([r["state"]["pairs"], r["state"]["drawers"].as_array().unwrap().iter().filter(|d| **d == -2).count()])), [json!([6, 4]), json!([8, 0]), json!([8, 0])]);
    // The hint: at half the authored time on easy, as authored, never by itself on hard.
    for (level, room) in LEVELS.iter().zip(&seen["telegraph"]) {
        assert!(room["hint"].is_null(), "{level:?}: no hint at the start");
    }

    // Drawn layouts, over many draws: the scale's target, the floor's path, the pipes' way through.
    let mut path = Vec::new();
    let mut route = Vec::new();
    for level in LEVELS {
        let mut g = at_level(2, level, "floor");
        let cols = g.def("floor")["puzzle"]["cols"].as_u64().unwrap() as usize;
        path.push(mean(&draws(&mut g, "floor", 24, |r| {
            let steps = floor_sidestep_count(r["state"]["safe"].as_array().unwrap(), cols);
            if level == Difficulty::Hard { assert!(steps >= 6, "a shortcut needs only {steps} sidesteps"); }
            steps as f32
        })));
        assert_eq!(g.room("floor")["state"]["lamp"].as_i64().unwrap() >= 0, level == Difficulty::Hard, "the lamp is hard's");
        let mut g = at_level(1, level, "greenhouse");
        let straight = draws(&mut g, "greenhouse", 24, |r| (r["state"]["enter"] == r["state"]["leave"]) as u8 as f32);
        if level == Difficulty::Easy {
            assert!(straight.iter().all(|s| *s == 1.), "an easy wall runs along one row");
        }
        route.push(mean(&draws(&mut g, "greenhouse", 24, |r| pipe_route(&r["state"], 6, 4) as f32)));
    }
    eprintln!("floor path {path:?}, pipe way through {route:?}");
    assert!(path[0] < path[1] && path[1] < path[2], "more sideways moves over the floor: {path:?}");
    assert!(route[0] < route[1] && route[1] <= route[2], "a longer way for the water: {route:?}");
}

#[test]
fn a_slip_is_forgiven_on_easy_and_costs_ten_seconds_on_hard() {
    for level in LEVELS {
        let mut g = Game::new(2);
        g.host(QuestCommand::Difficulty { level }).unwrap();
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        // Well into the backend's life, as an evening is: the published start of a hard room is minutes back.
        g.wait(30 * 120);
        g.host(QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
        // The tick the room began at, as the server keeps it.
        let begun = g.snap()["tick"].as_i64().unwrap();
        g.wait(45);
        let buttons: Vec<[f32; 3]> = g.def("telegraph")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
        let code = usizes(&state_of(&g, "telegraph")["code"]);
        let wrong = (0..6).find(|b| *b != code[0] && *b != code[1]).unwrap();
        for b in [code[0], wrong] {
            assert!(g.walk(2, buttons[b][0] - 0.9, buttons[b][2]));
            g.press(2, b).unwrap();
        }
        let room = g.room("telegraph");
        let tick = g.snap()["tick"].as_i64().unwrap();
        let (started, remaining) = (room["started"].as_i64().unwrap(), room["remaining"].as_i64().unwrap());
        let elapsed = (tick - started) / HZ;
        match level {
            Difficulty::Easy => assert_eq!((room["state"]["entered"].as_u64(), room["mistakes"].as_u64(), room["penalty"].as_u64()), (Some(1), Some(1), Some(0)), "easy keeps what was entered"),
            Difficulty::Normal => assert_eq!((room["state"]["entered"].as_u64(), room["mistakes"].as_u64(), room["penalty"].as_u64()), (Some(0), Some(1), Some(0)), "normal starts over"),
            Difficulty::Hard => assert_eq!((room["state"]["entered"].as_u64(), room["mistakes"].as_u64(), room["penalty"].as_u64()), (Some(0), Some(1), Some(10)), "hard starts over and fines"),
        }
        // What is left: the level's own limit, less the time gone, less the fines; told whole by `begun`.
        let fine = room["penalty"].as_i64().unwrap();
        assert_eq!(room["begun"].as_i64(), Some(begun));
        assert_eq!(remaining, room["limit"].as_i64().unwrap() - (tick - begun) / HZ - fine, "{level:?}");
        // A client counts down from the room's authored limit and the published start, whole seconds down (a
        // start still ahead, on easy, is a negative time gone): it is told the same time. A 2.17 client counts
        // no time gone before the start, so on easy it shows the authored five minutes until less is left.
        let _ = elapsed;
        assert_eq!(300 - (tick - started).div_euclid(HZ), remaining, "{level:?}: the clients' clock (tick {tick}, started {started})");
        assert_eq!(300 - (tick - started).max(0) / HZ, remaining.min(300), "{level:?}: a 2.17 client's clock");
    }
}

#[test]
fn hard_runs_out_of_time_sooner_and_tells_no_hint_by_itself() {
    for level in LEVELS {
        // The kitchen: five minutes and the hint at two and a half, as authored.
        let mut g = at_level(1, level, "kitchen");
        let (limit, hint) = match level {
            Difficulty::Easy => (450, Some(75)),
            Difficulty::Normal => (300, Some(150)),
            Difficulty::Hard => (225, None),
        };
        let begun = g.snap()["tick"].as_u64().unwrap() - th(45) as u64;
        let mut hinted = None;
        for _ in 0..th(30 * 480) {
            g.wait(15);
            let now = (g.snap()["tick"].as_u64().unwrap() - begun) / HZ as u64;
            if hinted.is_none() && g.result("kitchen").is_none() && g.room("kitchen")["hint"].is_string() {
                hinted = Some(now);
            }
            if g.result("kitchen").is_some() {
                let result = g.result("kitchen").unwrap();
                assert_eq!((result["outcome"].as_str(), result["level"].as_str()), (Some("timeout"), Some(level_name(level))));
                assert!((limit..=limit + 1).contains(&result["seconds"].as_u64().unwrap()), "{level:?}: out of time after {} s, not {limit}", result["seconds"]);
                break;
            }
        }
        assert!(g.result("kitchen").is_some(), "{level:?}: the room ran out of time");
        match (hint, hinted) {
            (Some(at), Some(seen)) => assert!(seen >= at && seen <= at + 1, "{level:?}: hint at {seen} s, not {at}"),
            (None, None) => {}
            _ => panic!("{level:?}: hint expected at {hint:?}, seen at {hinted:?}"),
        }
    }
    // The host can still give it on hard.
    let mut g = at_level(1, Difficulty::Hard, "kitchen");
    g.host(QuestCommand::Hint { room: "kitchen".into() }).unwrap();
    assert!(g.room("kitchen")["hint"].is_string());
}

#[test]
fn the_level_is_the_hosts_and_a_running_room_keeps_its_own() {
    let mut g = Game::new(4);
    assert_eq!(g.snap()["quest"]["difficulty"], "normal", "an evening begins at normal");
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::Difficulty { level: Difficulty::Hard } }).unwrap_err(), "host_required");
    g.host(QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
    g.host(QuestCommand::Assign { actor: 2, team: 2 }).unwrap();
    g.host(QuestCommand::Difficulty { level: Difficulty::Hard }).unwrap();
    start(&mut g, 1, "cellar");
    g.host(QuestCommand::Difficulty { level: Difficulty::Easy }).unwrap();
    start(&mut g, 2, "memory");
    let s = g.snap();
    assert_eq!(s["quest"]["difficulty"], "easy");
    assert_eq!((g.room("cellar")["level"].as_str(), g.room("memory")["level"].as_str()), (Some("hard"), Some("easy")), "each room keeps the level it started at");
    // A wrong mark on hard moves the marks about.
    let marks: Vec<[f32; 3]> = g.def("cellar")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let state = state_of(&g, "cellar");
    let (symbols, code) = (usizes(&state["symbols"]), usizes(&state["code"]));
    let wrong = symbols.iter().position(|s| !code.contains(s)).unwrap();
    approach(&mut g, 1, marks[wrong], 1.2);
    g.press(1, wrong).unwrap();
    g.wait(2);
    let after = state_of(&g, "cellar");
    assert_eq!((after["entered"].as_u64(), g.room("cellar")["mistakes"].as_u64(), g.room("cellar")["penalty"].as_u64()), (Some(0), Some(1), Some(10)));
    assert_ne!(usizes(&after["symbols"]), symbols, "the signs changed places");
    assert_eq!(usizes(&after["code"]), code, "the board's signs stay");
    play_cellar(&mut g);
    solved(&mut g, "cellar", Difficulty::Hard);
    // A reset keeps the host's level: it is a setting of the evening, not part of what is reset.
    g.host(QuestCommand::Reset).unwrap();
    assert_eq!(g.snap()["quest"]["difficulty"], "easy");
}

#[test]
fn the_level_survives_a_restart_and_an_ordinary_evening_saves_as_before() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
    // An ordinary evening's checkpoint says nothing of levels, so a server without them still reads it.
    g.host(QuestCommand::Rename { team: 1, name: "Совы".into() }).unwrap();
    let plain = serde_json::to_value(g.r.saved()).unwrap();
    assert!(plain["evening"].get("difficulty").is_none(), "{}", plain["evening"]);
    g.host(QuestCommand::Difficulty { level: Difficulty::Hard }).unwrap();
    start(&mut g, 1, "wardrobe");
    play_wardrobe(&mut g, &[1]);
    solved(&mut g, "wardrobe", Difficulty::Hard);
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let disk = serde_json::to_value(&saved).unwrap();
    assert_eq!((disk["evening"]["difficulty"].as_str(), disk["evening"]["results"][0]["level"].as_str()), (Some("hard"), Some("hard")));
    let mut again = Room::restore(saved, Arc::new(map()), 99).unwrap();
    again.open = true;
    again.join(5, "guest1".into()).unwrap();
    let s = again.snapshot();
    assert_eq!((s["quest"]["difficulty"].as_str(), s["quest"]["results"][0]["level"].as_str()), (Some("hard"), Some("hard")));
    assert_eq!(s["quest"]["scores"][0]["points"], 15, "a fast clean hard room paid fifteen");
    // A checkpoint written before levels loads as normal.
    let mut old = serde_json::to_value(g.r.saved()).unwrap();
    old["evening"].as_object_mut().unwrap().remove("difficulty");
    old["evening"]["results"][0].as_object_mut().unwrap().remove("level");
    let before = Room::restore(serde_json::from_value(old).unwrap(), Arc::new(map()), 5).unwrap();
    let s = before.snapshot();
    assert_eq!((s["quest"]["difficulty"].as_str(), s["quest"]["results"][0]["level"].as_str()), (Some("normal"), Some("normal")));
}

#[test]
fn the_level_is_set_and_shown_over_the_wire() {
    let mut e = Engine::new(map());
    let mut call = |command: Value| -> Value {
        let line = serde_json::to_vec(&json!({"v":1,"id":3,"command":command})).unwrap();
        serde_json::from_slice(&e.reply(&line, 524288)).unwrap()
    };
    call(json!({"op":"create","room":"r"}));
    let opened = call(json!({"op":"open","room":"r","open":true}));
    assert_eq!(opened["data"]["quest_defs"]["levels"], json!({"room_points":[4,6,9],"fine":10}));
    assert!(serde_json::to_vec(&opened["data"]["quest_defs"]).unwrap().len() < 12000, "descriptions still fit a room property");
    let joined = call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
    assert_eq!(joined["data"]["quest"]["difficulty"], "normal");
    let act = |a: Value| json!({"op":"action","room":"r","actor":1,"action":a});
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"difficulty","level":"hard"}})))["error"], "host_required");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"difficulty","level":"insane"}})))["error"], "invalid_request");
    assert_eq!(call(act(json!({"action":"quest","command":{"do":"difficulty"}})))["error"], "invalid_request");
}

at_every_level! {
    wardrobe_at_every_level: "wardrobe",
    telegraph_at_every_level: "telegraph",
    boiler_at_every_level: "boiler",
    floor_at_every_level: "floor",
    memory_at_every_level: "memory",
    bridge_at_every_level: "bridge",
    greenhouse_at_every_level: "greenhouse",
    kitchen_at_every_level: "kitchen",
    library_at_every_level: "library",
    range_at_every_level: "range",
    photolab_at_every_level: "photolab",
    cellar_at_every_level: "cellar",
    belfry_at_every_level: "belfry",
    voyage_at_every_level: "voyage",
    chest_at_every_level: "chest",
    warehouse_at_every_level: "warehouse",
    mirrors_at_every_level: "mirrors",
}

// ---------------------------------------------------------------- second set of rooms

fn usizes(v: &Value) -> Vec<usize> {
    v.as_array().unwrap().iter().map(|x| x.as_u64().unwrap() as usize).collect()
}
/// One player in team 1, standing in `room`.
fn solo(room: &str) -> Game {
    let mut g = Game::new(1);
    g.host(QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
    start(&mut g, 1, room);
    g
}
/// Walk to within arm's reach of a point, coming from where the player stands.
fn approach(g: &mut Game, actor: i32, point: [f32; 3], keep: f32) {
    let at = g.at(actor);
    let (dx, dz) = (at[0] - point[0], at[2] - point[2]);
    let far = (dx * dx + dz * dz).sqrt().max(0.01);
    if far > keep {
        g.walk(actor, point[0] + dx / far * keep, point[2] + dz / far * keep);
    }
}

#[test]
fn greenhouse_water_runs_when_the_pipes_are_turned() {
    let mut g = solo("greenhouse");
    let def = g.def("greenhouse");
    let (cols, rows) = (def["puzzle"]["cols"].as_u64().unwrap() as usize, def["puzzle"]["rows"].as_u64().unwrap() as usize);
    let state = g.room("greenhouse")["state"].clone();
    let (shape, turn) = (usizes(&state["shape"]), usizes(&state["turn"]));
    let (enter, leave) = (state["enter"].as_u64().unwrap() as usize, state["leave"].as_u64().unwrap() as usize);
    assert!(usizes(&state["wet"])[leave * cols + cols - 1] == 0 || g.result("greenhouse").is_none(), "drawn unsolved");
    let mut path = Vec::new();
    assert!(pipe_search(enter * cols, 4, cols, rows, leave, &shape, &mut vec![false; cols * rows], &mut path), "the drawn wall has a way through");
    assert_eq!(g.press(1, 0).unwrap_err(), "out_of_reach", "a piece is turned by hand, not from the door");
    for (cell, mask) in path {
        let want = (0..4).find(|t| pipe_bits(shape[cell], *t) & mask == mask).unwrap();
        let tile = p3(&def["puzzle"]["tiles"][cell]);
        g.walk(1, tile[0], tile[2] - 0.75);
        for _ in 0..(want + 4 - turn[cell]) % 4 {
            g.press(1, cell).unwrap_or_else(|e| panic!("turn piece {cell}: {e}"));
        }
    }
    g.wait(45);
    assert_eq!(g.result("greenhouse").expect("finished")["outcome"], "solved");
}
/// Openings of a pipe piece as bits east, north, west, south.
fn pipe_bits(s: usize, t: usize) -> u8 {
    let o = [0b0101u8, 0b0011, 0b0111][s];
    ((o << t) | (o >> (4 - t))) & 15
}
/// Find a way through by search: any piece that can offer the two openings a path needs.
fn pipe_search(cell: usize, from: u8, cols: usize, rows: usize, leave: usize, shape: &[usize], seen: &mut Vec<bool>, path: &mut Vec<(usize, u8)>) -> bool {
    seen[cell] = true;
    let (c, r) = (cell % cols, cell / cols);
    for (out, dc, dr, back) in [(1u8, 1isize, 0isize, 4u8), (2, 0, 1, 8), (8, 0, -1, 2)] {
        let mask = from | out;
        if !(0..4).any(|t| pipe_bits(shape[cell], t) & mask == mask) {
            continue;
        }
        if out == 1 && c == cols - 1 {
            if r == leave {
                path.push((cell, mask));
                return true;
            }
            continue;
        }
        let (nc, nr) = (c as isize + dc, r as isize + dr);
        if nc < 0 || nr < 0 || nc >= cols as isize || nr >= rows as isize {
            continue;
        }
        let next = nr as usize * cols + nc as usize;
        if !seen[next] && pipe_search(next, back, cols, rows, leave, shape, seen, path) {
            path.push((cell, mask));
            return true;
        }
    }
    seen[cell] = false;
    false
}

#[test]
fn kitchen_dish_is_spoiled_by_the_wrong_thing_and_made_in_order() {
    let mut g = solo("kitchen");
    let def = g.def("kitchen");
    let kinds: Vec<String> = def["puzzle"]["kinds"].as_array().unwrap().iter().map(|k| k.as_str().unwrap().to_string()).collect();
    let props = usizes(&def["props"]);
    let shipped = map();
    let of = |kind: &str| *props.iter().find(|i| shipped.props[**i].kind == kind).unwrap();
    let (lo, hi) = (p3(&def["puzzle"]["zone"]["min"]), p3(&def["puzzle"]["zone"]["max"]));
    let table = [(lo[0] + hi[0]) / 2., lo[1], (lo[2] + hi[2]) / 2.];
    let recipe = usizes(&g.room("kitchen")["state"]["recipe"]);
    assert_eq!(recipe.len(), 4);
    // Something that is not first on the list.
    let wrong = (0..kinds.len()).find(|k| *k != recipe[0]).unwrap();
    let home = g.prop(of(&kinds[wrong]));
    g.carry(1, of(&kinds[wrong]), table);
    g.wait(30);
    let room = g.room("kitchen");
    assert_eq!((room["mistakes"].as_u64(), room["state"]["done"].as_u64()), (Some(1), Some(0)), "a wrong ingredient spoils the dish");
    let back = g.prop(of(&kinds[wrong]));
    assert!((back[0] - home[0]).abs() < 0.3 && (back[2] - home[2]).abs() < 0.3, "and goes back to its place: {back:?} vs {home:?}");
    for (n, k) in recipe.iter().enumerate() {
        // Each one beside the last, so the table does not become a pile.
        g.carry(1, of(&kinds[*k]), [lo[0] + 0.3 + n as f32 * 0.4, table[1], table[2]]);
        g.wait(20);
        if n + 1 < recipe.len() {
            assert_eq!(g.room("kitchen")["state"]["done"], n + 1, "ingredient {n} taken: prop at {:?}, zone {lo:?}..{hi:?}, room {}", g.prop(of(&kinds[*k])), g.room("kitchen"));
        }
    }
    assert_eq!(g.result("kitchen").expect("finished")["outcome"], "solved");
}

#[test]
fn library_books_go_where_the_gallery_reads_them() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "library");
    let def = g.def("library");
    assert_eq!(def["puzzle"]["secret"], true, "the catalogue is not written over the desks");
    assert!(g.at(2)[1] - g.at(1)[1] > 2.0, "one member starts on the gallery");
    let kinds: Vec<String> = def["puzzle"]["kinds"].as_array().unwrap().iter().map(|k| k.as_str().unwrap().to_string()).collect();
    let wants = usizes(&g.room("library")["state"]["wants"]);
    let shipped = map();
    for (n, i) in usizes(&def["props"]).into_iter().enumerate() {
        let kind = kinds.iter().position(|k| *k == shipped.props[i].kind).unwrap();
        let desk = wants.iter().position(|w| *w == kind).unwrap();
        let (lo, hi) = (p3(&def["puzzle"]["bins"][desk]["min"]), p3(&def["puzzle"]["bins"][desk]["max"]));
        // Two books a desk: side by side.
        g.carry(1, i, [(lo[0] + hi[0]) / 2. + if n < 4 { -0.3 } else { 0.3 }, lo[1], (lo[2] + hi[2]) / 2.]);
    }
    g.wait(30);
    assert_eq!(g.result("library").expect("finished")["outcome"], "solved", "{}", g.room("library"));
}

#[test]
fn range_counts_balls_thrown_into_the_called_tubs() {
    let mut g = solo("range");
    let def = g.def("range");
    let balls = usizes(&def["props"]);
    let order = usizes(&g.room("range")["state"]["order"]);
    let field = p3(&def["puzzle"]["field"]["min"]);
    let line = field[2] - 0.35;
    // Stepping over the line sends the thrower back and counts.
    let spawn = g.at(1);
    g.walk_into_trouble(1, spawn[0], line + 1.5, "range");
    assert_eq!(g.room("range")["mistakes"], 1);
    assert!(g.at(1)[2] < line, "sent back behind the line");
    let centre = |target: usize| {
        let (lo, hi) = (p3(&def["puzzle"]["targets"][target]["min"]), p3(&def["puzzle"]["targets"][target]["max"]));
        [(lo[0] + hi[0]) / 2., 0., (lo[2] + hi[2]) / 2.]
    };
    // One throw, always the same swing, from `stand` straight up the room. Returns how far
    // from the thrower the ball first came down.
    fn throw(g: &mut Game, balls: &[usize], line: f32, stand: [f32; 2]) -> f32 {
        let ball = *balls.iter().find(|b| g.prop(**b)[2] < line - 0.2).expect("a ball behind the line");
        let b = g.prop(ball);
        assert!(g.walk(1, b[0], b[2] - 1.1), "walk to the ball");
        g.drive(1, Input { yaw: 0., pitch: 35., ..Default::default() });
        g.r.action(1, Action::PropGrab { prop: ball, point: None }).unwrap();
        let chest = move |at: [f32; 3]| Some([at[0], at[1] + 0.5, at[2] + 1.0]);
        assert!(g.walk_with(1, stand[0], stand[1], chest), "carry the ball to {stand:?}");
        let at = g.at(1);
        let eye = [at[0], at[1] + 0.6, at[2]];
        for _ in 0..th(40) {
            g.drive(1, Input { yaw: 0., pull: Some([eye[0], eye[1], eye[2] + 1.1]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        let pitch = -20f32;
        for _ in 0..th(4) {
            g.drive(1, Input { yaw: 0., pitch, pull: Some([eye[0], eye[1] - 3.4 * pitch.to_radians().sin(), eye[2] + 3.4 * pitch.to_radians().cos()]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
        }
        g.r.action(1, Action::PropRelease).unwrap();
        let (mut down, mut last) = (None, g.prop(ball));
        for _ in 0..th(150) {
            g.stand(1, 1);
            let now = g.prop(ball);
            // Falling, and then not: that is where it came down (or went into a tub).
            if down.is_none() && last[1] - now[1] > 0.01 && now[1] < 0.75 {
                down = Some(now[2] - at[2]);
            }
            last = now;
        }
        down.expect("the ball came down")
    }
    // Held out at arm's length a ball does not reach a tub: it has to fly.
    let nearest = (0..5).map(|t| centre(t)[2]).fold(f32::MAX, f32::min);
    assert!(nearest - line > 3.6, "tubs stand beyond a carried ball's reach");
    // A sighting throw up the middle of the room; it stops on the field and comes back.
    let reach = throw(&mut g, &balls, line, [spawn[0], line - 0.5]);
    assert!(reach > 4.0, "the stock hold throws {reach:.2} m");
    assert_eq!(g.room("range")["state"]["hit"], 0, "a miss costs nothing");
    g.wait(30);
    for (n, target) in order.iter().enumerate() {
        let aim = centre(*target);
        let (mut distance, mut landed) = (reach, false);
        for _ in 0..5 {
            // Stand as far behind the tub as the ball flies.
            let far = throw(&mut g, &balls, line, [aim[0], (aim[2] - distance).min(line - 0.35)]);
            let hit = g.room("range")["state"]["hit"].as_u64().unwrap_or(order.len() as u64) as usize;
            if g.result("range").is_some() || hit == n + 1 {
                landed = true;
                break;
            }
            assert_eq!(hit, n, "a miss costs nothing: {}", g.room("range"));
            distance = far;
        }
        assert!(landed, "tub {target} at {aim:?} is hit from behind the line (throws carry {distance:.2} m)");
    }
    assert_eq!(g.result("range").expect("finished")["outcome"], "solved");
}

#[test]
fn darkroom_sign_is_pressed_while_it_is_called() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "photolab");
    let def = g.def("photolab");
    let frames: Vec<[f32; 3]> = def["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let centre = p3(&def["center"]);
    assert!(g.at(1)[0] < centre[0] && g.at(2)[0] > centre[0], "the glass is between reader and presser");
    let frame_of = |g: &Game, sign: u64| usizes(&g.room("photolab")["state"]["symbols"]).iter().position(|s| *s as u64 == sign).unwrap();
    // A wrong frame breaks the run.
    let sign = g.room("photolab")["state"]["show"].as_u64().unwrap();
    let right = frame_of(&g, sign);
    let wrong = (right + 1) % frames.len();
    approach(&mut g, 2, frames[wrong], 1.3);
    g.press(2, wrong).unwrap();
    assert_eq!((g.room("photolab")["mistakes"].as_u64(), g.room("photolab")["state"]["streak"].as_u64()), (Some(1), Some(0)));
    assert_eq!(g.press(1, right).unwrap_err(), "out_of_reach", "the reader cannot press through the glass");
    let mut pressed = 0;
    for _ in 0..40 {
        if g.result("photolab").is_some() {
            break;
        }
        let sign = g.room("photolab")["state"]["show"].as_u64().unwrap();
        let frame = frame_of(&g, sign);
        approach(&mut g, 2, frames[frame], 1.3);
        if g.room("photolab")["state"]["show"].as_u64() == Some(sign) && g.press(2, frame).is_ok() {
            pressed += 1;
        }
        // Until the next sign is called.
        for _ in 0..th(240) {
            if g.result("photolab").is_some() || g.room("photolab")["state"]["show"].as_u64() != Some(sign) {
                break;
            }
            g.stand(2, 1);
        }
    }
    assert_eq!(g.result("photolab").expect("finished")["outcome"], "solved", "pressed {pressed}");
}

#[test]
fn cellar_marks_are_pressed_in_the_order_on_the_board() {
    let mut g = solo("cellar");
    let def = g.def("cellar");
    let marks: Vec<[f32; 3]> = def["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    let shipped = map();
    assert!(usizes(&def["props"]).iter().any(|i| shipped.props[*i].kind == "lantern"), "the cellar has its lantern");
    let state = g.room("cellar")["state"].clone();
    let (symbols, code) = (usizes(&state["symbols"]), usizes(&state["code"]));
    assert_eq!(code.len(), 4);
    let at_mark = |sign: usize| symbols.iter().position(|s| *s == sign).unwrap();
    // The second mark first: wrong.
    approach(&mut g, 1, marks[at_mark(code[1])], 1.2);
    g.press(1, at_mark(code[1])).unwrap();
    assert_eq!(g.room("cellar")["mistakes"], 1);
    for sign in &code {
        approach(&mut g, 1, marks[at_mark(*sign)], 1.2);
        g.press(1, at_mark(*sign)).unwrap_or_else(|e| panic!("mark {sign}: {e} at {:?}", g.at(1)));
    }
    g.wait(3);
    assert_eq!(g.result("cellar").expect("finished")["outcome"], "solved");
}

#[test]
fn belfry_tune_is_heard_and_rung_back_as_it_grows() {
    let mut g = solo("belfry");
    let def = g.def("belfry");
    let bells: Vec<[f32; 3]> = def["puzzle"]["bells"].as_array().unwrap().iter().map(p3).collect();
    let mut spoiled = false;
    for round in 0..4 {
        // Listen: every new beat is one bell.
        let (mut heard, mut beat) = (Vec::new(), g.room("belfry")["state"]["beat"].as_u64().unwrap());
        for _ in 0..th(600) {
            let s = g.room("belfry")["state"].clone();
            if s["beat"].as_u64().unwrap() != beat {
                beat = s["beat"].as_u64().unwrap();
                heard.push(s["cue"].as_i64().unwrap() as usize);
                assert_eq!(s["position"], heard.len(), "beat within a phrase");
            }
            if s["listening"] == true {
                assert_eq!(s["position"], 0, "no cue during response");
                break;
            }
            g.stand(1, 1);
        }
        assert_eq!(heard.len(), 3 + round, "round {round} plays {} notes: {heard:?}", 3 + round);
        if round == 1 && !spoiled {
            // One wrong bell: the same tune is played again, no longer.
            spoiled = true;
            let wrong = (heard[0] + 1) % bells.len();
            approach(&mut g, 1, bells[wrong], 1.2);
            g.press(1, wrong).unwrap();
            assert_eq!(g.room("belfry")["mistakes"], 1);
            assert_eq!(g.press(1, wrong).unwrap_err(), "listen", "nobody rings while the bells play");
            let mut again = Vec::new();
            for _ in 0..th(600) {
                let s = g.room("belfry")["state"].clone();
                if s["beat"].as_u64().unwrap() != beat {
                    beat = s["beat"].as_u64().unwrap();
                    again.push(s["cue"].as_i64().unwrap() as usize);
                    assert_eq!(s["position"], again.len(), "retry starts on the first beat");
                }
                if s["listening"] == true {
                    break;
                }
                g.stand(1, 1);
            }
            assert_eq!(again, heard, "the tune is repeated after a mistake");
        }
        for bell in &heard {
            approach(&mut g, 1, bells[*bell], 1.2);
            g.press(1, *bell).unwrap_or_else(|e| panic!("ring {bell}: {e}"));
        }
        g.wait(2);
    }
    assert_eq!(g.result("belfry").expect("finished")["outcome"], "solved");
}

#[test]
fn night_run_is_ridden_and_the_lock_opened_before_the_train_is_back() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    g.wait(5);
    start(&mut g, 1, "voyage");
    let def = g.def("voyage");
    assert_eq!(def["puzzle"]["signs"].as_array().unwrap().len(), 5);
    assert!(g.player(1)["riding"] == true && g.player(2)["riding"] == true, "the team rides");
    assert!(g.player(1)["wing"].is_null(), "the train is in the estate, not in the wing");
    g.wait(90);
    let state = g.room("voyage")["state"].clone();
    assert_eq!(state["departed"], true, "the round trip began by itself");
    // Nobody stops or turns the train under a team.
    let stop = Action::Property { key: "StarlightCabaret.loop.direction".into(), expected: Value::Null, value: json!(0) };
    assert_eq!(g.r.action(1, stop).unwrap_err(), "voyage_running");
    let code = usizes(&state["code"]);
    assert_eq!(g.press(1, 9).unwrap_err(), "invalid_button");
    // The whole code typed in as the train leaves (the 2.24 exploit) goes nowhere: nothing is passed yet.
    assert_eq!(state["passed"], 0);
    assert_eq!(g.press(2, code[0]).unwrap_err(), "sign_ahead");
    assert_eq!(g.room("voyage")["mistakes"], 0, "refused, not counted");
    // Past the first sign, a wrong one is a mistake.
    for _ in 0..th(30 * 120) {
        if g.room("voyage")["state"]["passed"].as_u64().unwrap() >= 1 {
            break;
        }
        g.wait(1);
    }
    g.press(2, (code[0] + 1) % 6).unwrap();
    assert_eq!(g.room("voyage")["mistakes"], 1);
    ride_and_enter(&mut g, 0);
    g.wait(3);
    assert_eq!(g.result("voyage").expect("finished")["outcome"], "solved");
    finale_over(&mut g);
    assert!(g.player(1)["riding"] != true && g.player(2)["riding"] != true, "the team is set down in the hall");
    // A second team cannot start while the train is still out, and loses if it rides the lap without the code.
    g.host(QuestCommand::Assign { actor: 1, team: 2 }).unwrap();
    assert_eq!(g.host(QuestCommand::Start { team: 2, room: "voyage".into() }).unwrap_err(), "train_away");
    let mut home = false;
    for _ in 0..th(6000) {
        g.wait(1);
        if g.host(QuestCommand::Start { team: 2, room: "voyage".into() }).is_ok() {
            home = true;
            break;
        }
    }
    assert!(home, "the train came back to the platform");
    let mut over = false;
    for _ in 0..th(7000) {
        g.wait(1);
        if let Some(result) = g.result("voyage").filter(|r| r["team"] == 2) {
            assert_eq!(result["outcome"], "timeout", "back at the platform with the lock shut");
            over = true;
            break;
        }
    }
    assert!(over, "the ride ends when the train is home");
}

#[test]
fn every_hiding_place_of_the_hunt_can_be_used_and_reached() {
    // Each authored spot: the server finds a surface under it, and a guest set down a step away
    // (the way a seat or the train sets somebody down) ends up within reach of the thing.
    let spots = map().quest.unwrap().hunt;
    assert!(spots.len() >= 20, "the estate should offer plenty of hiding places: {}", spots.len());
    let mut g = Game::new(1);
    let places = g.r.hunt_places();
    let origin = map().origin;
    for (index, place) in places.iter().enumerate() {
        let at = place.unwrap_or_else(|| panic!("nothing can lie at hiding place {index} ({}, {:?})", spots[index].area, spots[index].at));
        assert!(at[1] - origin[1] < 2.2 && at[1] - origin[1] > -1.5, "place {index} ({}) lies at height {:.2}", spots[index].area, at[1] - origin[1]);
        eprintln!("hiding place {index:2} {:22} lies at ({:6.2}, {:5.2}, {:6.2})", spots[index].area, at[0] - origin[0], at[1] - origin[1], at[2] - origin[2]);
        // From any of four sides at least one approach must work.
        let mut reached = false;
        for (dx, dz) in [(0.9, 0.), (-0.9, 0.), (0., 0.9), (0., -0.9)] {
            g.r.set_down(1, [at[0] + dx, at[1] + 1.0, at[2] + dz]);
            g.wait(40);
            let me = g.at(1);
            let far = ((me[0] - at[0]).powi(2) + (me[1] - at[1]).powi(2) + (me[2] - at[2]).powi(2)).sqrt();
            if far <= 1.9 {
                reached = true;
                break;
            }
        }
        assert!(reached, "nobody can stand within reach of hiding place {index} ({}) at {at:?}", spots[index].area);
    }
}

#[test]
fn clearing_a_hunt_is_host_only_and_does_not_erase_points_or_a_new_round() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Hunt { count: 3 }).unwrap();
    g.host(QuestCommand::HuntHint).unwrap();
    g.host(QuestCommand::Score { actor: 1, delta: 12 }).unwrap();
    let clear = || serde_json::from_value::<QuestCommand>(serde_json::json!({"do":"hunt_clear","round":1})).unwrap();
    assert_eq!(g.r.action(2, Action::Quest { command: clear() }).unwrap_err(), "host_required");
    let before = g.snap();
    assert!(before["quest"]["hunt"]["hint"].is_array());
    g.host(clear()).unwrap();
    g.wait(2);
    let after = g.snap();
    assert_eq!(after["quest"]["hunt"], Value::Null);
    for key in ["scores", "teams", "rooms", "board"] {
        assert_eq!(before["quest"][key], after["quest"][key]);
    }
    assert_eq!(g.r.action(1, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap_err(), "not_in_room");
    g.host(QuestCommand::Hunt { count: 1 }).unwrap();
    assert_eq!(g.host(clear()).unwrap_err(), "hunt_changed");
    assert_eq!(g.snap()["quest"]["hunt"]["running"], true);
    g.host(QuestCommand::HuntStop).unwrap();
    g.host(QuestCommand::HuntClear { round: 2 }).unwrap();
    assert!(g.snap()["quest"]["hunt"].is_null());
}

#[test]
fn the_hunt_is_found_on_foot_scored_and_shown() {
    let mut g = Game::new(2);
    // Only the host starts it, and a guest far from everything is told nothing about where things lie.
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::Hunt { count: 3 } }).unwrap_err(), "host_required");
    assert_eq!(g.r.action(1, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap_err(), "not_in_room");
    g.host(QuestCommand::Hunt { count: 3 }).unwrap();
    assert_eq!(g.host(QuestCommand::Hunt { count: 1 }).unwrap_err(), "hunt_running");
    g.wait(2);
    let hunt = g.snap()["quest"]["hunt"].clone();
    assert_eq!((hunt["round"].as_u64(), hunt["count"].as_u64(), hunt["running"].as_bool()), (Some(1), Some(3), Some(true)));
    assert!(hunt["items"].as_array().unwrap().is_empty(), "nothing is revealed before anybody is near: {hunt}");
    assert!(hunt["hint"].is_null() && hunt["kind"].as_u64().unwrap() < 6);
    assert_eq!(g.r.action(1, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap_err(), "out_of_reach");
    // Found the way players find things: the hint names the areas, and somebody goes to each place there and looks.
    g.host(QuestCommand::HuntHint).unwrap();
    let areas: Vec<String> = g.snap()["quest"]["hunt"]["hint"].as_array().unwrap().iter().map(|a| a.as_str().unwrap().to_string()).collect();
    assert!(!areas.is_empty());
    let spots = map().quest.unwrap().hunt;
    let places = g.r.hunt_places();
    let mut found = 0;
    for (index, _) in spots.iter().enumerate().filter(|(_, s)| areas.contains(&s.area)) {
        let at = places[index].unwrap();
        for (dx, dz) in [(0.9, 0.), (-0.9, 0.), (0., 0.9), (0., -0.9)] {
            g.r.set_down(1, [at[0] + dx, at[1] + 1.0, at[2] + dz]);
            g.wait(40);
            let shown = g.snap()["quest"]["hunt"]["items"].as_array().unwrap().clone();
            let here = shown.iter().any(|i| (i[0].as_f64().unwrap() as f32 - at[0]).abs() < 0.05 && (i[2].as_f64().unwrap() as f32 - at[2]).abs() < 0.05);
            if !here {
                break; // nothing was hidden at this place
            }
            // Staff do not play, even standing on it.
            assert_eq!(g.r.action(HOST, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap_err(), "staff_do_not_hunt");
            if g.r.action(1, Action::QuestPress { button: 0, begun: None, attempt: None }).is_ok() {
                found += 1;
                break;
            }
        }
    }
    assert_eq!(found, 3, "all three were where the hint said");
    let snap = g.snap();
    let hunt = &snap["quest"]["hunt"];
    assert_eq!(hunt["running"], false, "the round ends with the last find");
    assert_eq!(hunt["found"].as_array().unwrap().len(), 3);
    let scores = snap["quest"]["scores"].as_array().unwrap();
    assert_eq!((scores[0]["actor"].as_i64(), scores[0]["points"].as_i64(), scores[0]["finds"].as_i64()), (Some(1), Some(15), Some(3)), "a find pays five: {scores:?}");
    assert_eq!((scores[1]["actor"].as_i64(), scores[1]["points"].as_i64()), (Some(2), Some(0)), "everybody present is listed: {scores:?}");
    // Points by hand, the screen switch, and somebody who leaves keeps their line.
    g.host(QuestCommand::Score { actor: 2, delta: 7 }).unwrap();
    assert_eq!(g.host(QuestCommand::Score { actor: 77, delta: 1 }).unwrap_err(), "not_joined");
    assert_eq!(g.snap()["quest"]["board"], false);
    g.host(QuestCommand::Board { show: true }).unwrap();
    assert_eq!(g.snap()["quest"]["board"], true);
    g.r.leave(1).unwrap();
    let scores = g.snap()["quest"]["scores"].as_array().unwrap().clone();
    assert_eq!((scores[0]["actor"].as_i64(), scores[0]["here"].as_bool(), scores[0]["points"].as_i64()), (Some(1), Some(false), Some(15)));
    assert_eq!(scores[1]["points"], 7);
    g.host(QuestCommand::ScoresReset { records: false }).unwrap();
    assert!(g.snap()["quest"]["scores"].as_array().unwrap().iter().all(|s| s["points"] == 0 && s["actor"] != 1));
    // A round nobody finishes ends by the clock.
    g.host(QuestCommand::Hunt { count: 2 }).unwrap();
    g.wait(300 * 30 + 5);
    assert_eq!(g.snap()["quest"]["hunt"]["running"], false);
    // And a solved room pays its team.
    g.host(QuestCommand::Assign { actor: 2, team: 1 }).unwrap();
}

#[test]
fn the_host_turns_a_player_down_sends_them_home_and_shows_them_the_door() {
    let mut g = Game::new(4);
    assert_eq!(g.player(1)["gain"], 100);
    assert_eq!(g.player(1)["removed"], false);
    // Only the host may.
    for command in [QuestCommand::Gain { actor: 2, gain: 0 }, QuestCommand::Home { actor: 2 }, QuestCommand::Remove { actor: 2, reason: String::new() }] {
        assert_eq!(g.r.action(1, Action::Quest { command }).unwrap_err(), "host_required");
    }
    g.host(QuestCommand::Gain { actor: 2, gain: 40 }).unwrap();
    assert_eq!(g.player(2)["gain"], 40);
    assert_eq!(g.player(3)["gain"], 100);
    assert_eq!(g.host(QuestCommand::Gain { actor: 2, gain: 101 }).unwrap_err(), "invalid_gain");
    assert_eq!(g.host(QuestCommand::Gain { actor: 99, gain: 10 }).unwrap_err(), "not_joined");
    // Out of a running room and back to the hall, alone; the team plays on.
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    g.host(QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
    g.wait(30);
    assert!(g.player(2)["wing"].is_number() && g.player(3)["wing"].is_number());
    g.host(QuestCommand::Home { actor: 2 }).unwrap();
    g.wait(30);
    assert!(g.player(2)["wing"].is_null(), "the player sent home is in the estate");
    assert!(g.player(3)["wing"].is_number(), "the rest of the team is still in the room");
    // The door: a mark for the adapter, never on oneself.
    assert_eq!(g.host(QuestCommand::Remove { actor: HOST, reason: String::new() }).unwrap_err(), "invalid_target");
    g.host(QuestCommand::Remove { actor: 4, reason: String::new() }).unwrap();
    assert_eq!(g.player(4)["removed"], true);
    assert_eq!(g.player(3)["removed"], false);
    // Whoever takes that actor number next is a new guest.
    g.r.leave(4).unwrap();
    g.r.join(4, "newcomer".into()).unwrap();
    assert_eq!(g.player(4)["removed"], false);
    assert_eq!(g.player(4)["gain"], 100);
}

#[test]
fn the_evening_survives_a_restart_and_a_dropped_connection() {
    let mut g = Game::new(4);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    g.host(QuestCommand::Rename { team: 1, name: "Совы".into() }).unwrap();
    g.host(QuestCommand::Score { actor: 1, delta: 30 }).unwrap();
    g.host(QuestCommand::Score { actor: 3, delta: 10 }).unwrap();
    g.host(QuestCommand::Start { team: 2, room: "telegraph".into() }).unwrap();
    g.wait(30);
    g.host(QuestCommand::Skip { room: "telegraph".into() }).unwrap();
    g.host(QuestCommand::Board { show: true }).unwrap();
    g.wait(30);
    let team_of = |snap: &Value, name: &str| -> i64 {
        let actor = snap["players"].as_array().unwrap().iter().find(|p| p["name"] == name).map(|p| p["actor"].as_i64().unwrap()).unwrap();
        snap["quest"]["teams"].as_array().unwrap().iter().find(|t| t["members"].as_array().unwrap().iter().any(|m| m.as_i64() == Some(actor))).map_or(0, |t| t["id"].as_i64().unwrap())
    };
    let points_of = |snap: &Value, name: &str| -> i64 { snap["quest"]["scores"].as_array().unwrap().iter().find(|s| s["name"] == name).map_or(0, |s| s["points"].as_i64().unwrap()) };
    let before = g.snap();
    assert_eq!((team_of(&before, "guest1"), team_of(&before, "guest3")), (1, 2));

    // A dropped connection: the same name comes back under another actor number.
    let mark = g.r.evening_mark();
    g.r.leave(1).unwrap();
    assert_ne!(g.r.evening_mark(), mark, "a change of the evening is noticed by the checkpoint");
    g.r.join(41, "guest1".into()).unwrap();
    let after = g.snap();
    assert_eq!(team_of(&after, "guest1"), 1, "their place in the team waited for them");
    assert_eq!(points_of(&after, "guest1"), 30, "and their points");
    assert_eq!(after["quest"]["scores"].as_array().unwrap().iter().filter(|s| s["name"] == "guest1").count(), 1, "one line on the board, not two");

    // A restart: the checkpoint as it is written to disk, read back into a new room.
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let mut r = Room::restore(saved, Arc::new(map()), 99).unwrap();
    r.open = true;
    let empty = r.snapshot();
    assert_eq!(empty["quest"]["results"].as_array().unwrap().len(), 1, "results are kept");
    assert_eq!(empty["quest"]["board"], true);
    // People come back in another order, with other actor numbers; a stranger comes too.
    r.join(7, "guest3".into()).unwrap();
    r.join(8, "stranger".into()).unwrap();
    r.join(9, "guest1".into()).unwrap();
    r.join(10, "guest2".into()).unwrap();
    let back = r.snapshot();
    assert_eq!((team_of(&back, "guest1"), team_of(&back, "guest2"), team_of(&back, "guest3"), team_of(&back, "stranger")), (1, 1, 2, 0));
    assert_eq!((points_of(&back, "guest1"), points_of(&back, "guest3"), points_of(&back, "stranger")), (30, 10, 0));
    assert_eq!(back["quest"]["teams"].as_array().unwrap().iter().find(|t| t["id"] == 1).unwrap()["name"], "Совы");
    // guest4 has not come back: the place is still kept in the next checkpoint.
    let again = serde_json::to_value(r.saved()).unwrap();
    assert!(again["evening"]["people"].as_array().unwrap().iter().any(|p| p["name"] == "guest4" && p["team"] == 2));
    // An old checkpoint, written before any of this, still loads.
    let mut old = serde_json::to_value(g.r.saved()).unwrap();
    old.as_object_mut().unwrap().remove("evening");
    assert!(Room::restore(serde_json::from_value(old).unwrap(), Arc::new(map()), 5).is_ok());
}

#[test]
fn the_host_calls_in_whoever_has_wandered_off() {
    let mut g = Game::new(4);
    let origin = [0f32, 0., -68.];
    let local = |at: [f32; 3]| [at[0] - origin[0], at[2] - origin[2]];
    // Guests 3 and 4 play a room; guest 1 walks out of the hall through the south door; guest 2 stays.
    g.host(QuestCommand::Assign { actor: 3, team: 1 }).unwrap();
    g.host(QuestCommand::Assign { actor: 4, team: 1 }).unwrap();
    g.host(QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
    g.wait(30);
    let home = g.at(1);
    assert!(g.walk(1, origin[0] + home[0] - origin[0], origin[2] - 10.4), "guest 1 could not walk out of the hall from {:?}, got to {:?}", local(home), local(g.at(1)));
    assert!(local(g.at(1))[1] < -7.6, "guest 1 is out of the hall");
    let stayed = g.at(2);
    assert_eq!(g.r.action(2, Action::Quest { command: QuestCommand::Gather }).unwrap_err(), "host_required");
    g.host(QuestCommand::Gather).unwrap();
    g.wait(30);
    let back = local(g.at(1));
    assert!(back[0].abs() < 7.5 && back[1].abs() < 7.5, "guest 1 was brought back into the hall: {back:?}");
    let still = g.at(2);
    assert!((still[0] - stayed[0]).abs() < 0.05 && (still[2] - stayed[2]).abs() < 0.05, "whoever was in the hall was left where they stood");
    assert!(g.player(3)["wing"].is_number() && g.player(4)["wing"].is_number(), "the team in its room plays on");
}

// ---------------------------------------------------------------- rooms first played here: chest, warehouse, mail, workshop, mirrors
//
// Played from what the players are shown (the room's description, the props as the clients are told them,
// the room's walls and the run's public state), never from an answer the server keeps to itself, and
// whatever the run drew. Each room prints the seconds it took in the room and the mistakes counted.

/// Apart on the floor.
fn flat(a: [f32; 3], b: [f32; 3]) -> f32 {
    ((a[0] - b[0]).powi(2) + (a[2] - b[2]).powi(2)).sqrt()
}
fn zone_of(v: &Value) -> ([f32; 3], [f32; 3]) {
    (p3(&v["min"]), p3(&v["max"]))
}
/// Walking toward a point at `pace` (1 is a walk), easing off over the last third of a metre.
fn heading(at: [f32; 3], x: f32, z: f32, pace: f32) -> Input {
    let (dx, dz) = (x - at[0], z - at[2]);
    let far = (dx * dx + dz * dz).sqrt();
    if far < 0.02 {
        return Input::default();
    }
    let k = pace * (far * 3.).min(1.) / far;
    Input { direction: [dx * k, dz * k], yaw: dx.atan2(dz).to_degrees(), ..Default::default() }
}
/// How the run ended, for the log: the seconds it took in the room and the mistakes counted.
fn outcome(g: &Game, room: &str, how: &str) -> Value {
    let result = g.result(room).unwrap_or_else(|| panic!("{room} ({how}) did not finish: {}", g.room(room)));
    eprintln!("{room}, {how}: {} after {} s in the room, {} mistakes", result["outcome"], result["seconds"], result["mistakes"]);
    result
}
/// Where a prop is and how it is turned.
fn pose(g: &Game, index: usize) -> ([f32; 3], [f32; 4]) {
    let s = g.snap();
    let p = &s["props"][index];
    ([0, 1, 2].map(|k| p[k].as_f64().unwrap() as f32), [3, 4, 5, 6].map(|k| p[k].as_f64().unwrap() as f32))
}
/// A point given in a prop's own frame, in the world.
fn on_prop(at: [f32; 3], q: [f32; 4], local: [f32; 3]) -> [f32; 3] {
    let cross = |a: [f32; 3], b: [f32; 3]| [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
    let u = [q[0], q[1], q[2]];
    let t = cross(u, local).map(|x| 2. * x);
    let ut = cross(u, t);
    [0, 1, 2].map(|k| at[k] + local[k] + q[3] * t[k] + ut[k])
}
/// The edges of a box prop as the clients are told them.
fn box_size(g: &Game, index: usize) -> [f32; 3] {
    p3(&g.r.prop_defs()[index]["shape"]["size"])
}
/// From a prop's middle up to its top as it stands, from the shape the clients are told.
fn top_of(g: &Game, index: usize) -> f32 {
    let shape = &g.r.prop_defs()[index]["shape"];
    let f = |k: &str| shape[k].as_f64().unwrap_or(0.) as f32;
    match shape["type"].as_str().unwrap() {
        "box" => box_size(g, index)[1] / 2.,
        "sphere" => f("radius"),
        "capsule" => f("half_height") + f("radius"),
        _ => f("half_height"),
    }
}

/// A hand on a prop: whose, by which point of it (in the prop's own frame), and how far above where that
/// point should be the hand is held to bear the weight. Nobody is told what a thing weighs (the chest's
/// weight is set when the run starts): a holder whose load sags lifts higher, as one does.
struct Grip {
    actor: i32,
    local: [f32; 3],
    lift: f32,
}
impl Grip {
    /// Take hold of a prop by the point `local` of it, looking at that point (on its top, where the line
    /// from the eye meets the prop first).
    fn take(g: &mut Game, actor: i32, prop: usize, local: [f32; 3]) -> Grip {
        let (at, q) = pose(g, prop);
        let point = on_prop(at, q, local);
        let me = g.at(actor);
        let yaw = (point[0] - me[0]).atan2(point[2] - me[2]).to_degrees();
        g.drive(actor, Input { yaw, pitch: 35., ..Default::default() });
        g.r.action(actor, Action::PropGrab { prop, point: Some(point) }).unwrap_or_else(|e| panic!("actor {actor} takes prop {prop} at {point:?} from {me:?}: {e}"));
        // (A thing under a kilogram, as the clients are told its weight, is held by its middle.)
        let light = g.r.prop_defs()[prop]["mass"].as_f64().unwrap() < 1.;
        Grip { actor, local: if light { [0.; 3] } else { local }, lift: 0.3 }
    }
    /// The input that keeps this hand's point of the prop at `want`, the prop kept square; the walking
    /// part is `walk`'s.
    fn hold(&mut self, at: [f32; 3], q: [f32; 4], want: [f32; 3], walk: Input) -> Input {
        let now = on_prop(at, q, self.local);
        let low = want[1] - now[1];
        // The weight is learnt near the height wanted: far below it the hand pulls with all it has anyway.
        if low.abs() < 0.25 {
            self.lift = (self.lift + 0.03 * low).clamp(0., 0.6);
        }
        Input { pull: Some([want[0], want[1] + self.lift, want[2]]), turn: Some([0., 0., 0., 1.]), ..walk }
    }
    /// The input for the tick before letting go: the hand on the point itself, so that letting go does
    /// not throw what it held (a release throws whatever pull is left).
    fn ease(&self, at: [f32; 3], q: [f32; 4]) -> Input {
        Input { pull: Some(on_prop(at, q, self.local)), turn: Some([0., 0., 0., 1.]), ..Default::default() }
    }
}

/// Carry a prop (taken by the middle of its top) to `dest`, where its middle should end up, and set it
/// down there: lifted where it lies to `high`, carried a step ahead of the carrier at that height (over
/// the furniture) to where they stand to set it down (`side`, a unit vector on the floor from `dest`
/// toward them, 1.35 m off), held still over the spot, lowered onto it and let go without a throw.
fn set_prop(g: &mut Game, actor: i32, prop: usize, dest: [f32; 3], side: [f32; 2], high: f32) {
    let (from, _) = pose(g, prop);
    let top = top_of(g, prop);
    let me = g.at(actor);
    let (dx, dz) = (me[0] - from[0], me[2] - from[2]);
    let far = (dx * dx + dz * dz).sqrt().max(0.01);
    assert!(g.walk(actor, from[0] + dx / far * 1.15, from[2] + dz / far * 1.15), "could not walk up to prop {prop} at {from:?}: at {:?}", g.at(actor));
    g.stand(actor, 1);
    let mut grip = Grip::take(g, actor, prop, [0., top, 0.]);
    // (Where the hand is, from the prop's middle.)
    let hand = grip.local;
    let stand = [dest[0] + side[0] * 1.35, dest[2] + side[1] * 1.35];
    let (mut phase, mut y, mut still, mut rest) = (0, high, 0, 0);
    for tick in 0..red_native_world::ticks(50.) {
        let (at, q) = pose(g, prop);
        let me = g.at(actor);
        let (centre, walk) = match phase {
            // Up where it lies.
            0 => {
                if at[1] > high - 0.12 || tick > red_native_world::ticks(4.) {
                    phase = 1;
                    // Turned round with it first, when where it goes is the other way.
                    g.swing(actor, prop, dest, 1.1, high - 0.3, |g, at_hand| {
                        let (at, q) = pose(g, prop);
                        grip.hold(at, q, [at_hand[0] + hand[0], high + hand[1], at_hand[2] + hand[2]], Input::default())
                    });
                    continue;
                }
                ([from[0], high, from[2]], Input::default())
            }
            // Carried ahead to where the carrier stands to set it down; they wait for a load that sags.
            1 => {
                let (dx, dz) = (dest[0] - me[0], dest[2] - me[2]);
                let far = (dx * dx + dz * dz).sqrt().max(0.01);
                if flat(me, [stand[0], 0., stand[1]]) < 0.12 {
                    phase = 2;
                }
                let ok = (at[1] - high).abs() < 0.2;
                ([me[0] + dx / far * far.min(1.1), high, me[2] + dz / far * far.min(1.1)], heading(me, stand[0], stand[1], if ok { 1. } else { 0. }))
            }
            // Held still over the spot.
            2 => {
                still = if flat(at, dest) < 0.04 { still + 1 } else { 0 };
                if still > red_native_world::ticks(8. / 30.) || tick > red_native_world::ticks(40.) {
                    phase = 3;
                }
                ([dest[0], high, dest[2]], Input::default())
            }
            // Down onto it (slowly for the last stretch), and left to rest there for a moment.
            _ => {
                y = (y - if y > dest[1] + 0.2 { 0.9 } else { 0.3 } / red_native_world::TICK_HZ as f32).max(dest[1] - 0.04);
                if y <= dest[1] - 0.04 {
                    rest += 1;
                }
                if rest > red_native_world::ticks(20. / 30.) {
                    break;
                }
                ([dest[0], y, dest[2]], Input::default())
            }
        };
        let input = grip.hold(at, q, [centre[0] + hand[0], centre[1] + hand[1], centre[2] + hand[2]], walk);
        g.drive(actor, input);
    }
    let (at, q) = pose(g, prop);
    g.drive(actor, grip.ease(at, q));
    g.r.action(actor, Action::PropRelease).unwrap();
    g.stand(actor, 20);
}

// ---- the mirror gallery

fn apart(a: [f32; 3], b: [f32; 3]) -> f32 {
    (0..3).map(|k| (a[k] - b[k]).powi(2)).sum::<f32>().sqrt()
}
/// Round the furniture in the middle of a room: along x where the player is, then along z.
/// A teammate standing on that line along x is passed 0.6 m to the side of the turn: players are 2 kg bodies that
/// push each other as in the game, and one standing still holds on its Idle friction (a walker shoves it at a few
/// centimetres a second), so nobody walks a teammate across the room.
fn walk_round(g: &mut Game, actor: i32, x: f32, z: f32) {
    let from = g.at(actor);
    let (lo, hi) = (from[0].min(x) - 0.45, from[0].max(x) + 0.45);
    let blocked = g.snap()["players"].as_array().unwrap().iter().filter(|p| p["actor"] != actor).map(|p| p3(&p["position"])).any(|p| p[0] > lo && p[0] < hi && (p[2] - from[2]).abs() < 0.45 && (p[1] - from[1]).abs() < 1.);
    let lane = if blocked { from[2] + if z < from[2] { -0.6 } else { 0.6 } } else { from[2] };
    assert!(g.walk(actor, from[0], lane) && g.walk(actor, x, lane) && g.walk(actor, x, z), "actor {actor} could not walk from {from:?} to ({x}, {z}): at {:?}", g.at(actor));
    g.stand(actor, 1);
}

/// The mirror gallery turned by the beam alone. The room shows each mirror's angle and how far the beam
/// gets from the source (`lit`), never the angles it wants, so the players sweep from the source: each
/// mirror is turned until the beam passes it. A turn of mirror i also turns mirror i+1 (the last one
/// turns the first), so the sweep leaves everything right but the last mirror, and that one off by a
/// half turn or not at all: the run starts from the answer turned by presses, every press adds two
/// quarters to the sum of the angles, so what the angles are off by adds up to an even number, before
/// the sweep and after it. A half turn of the last mirror alone is the presses x_j with
/// x_j + x_{j-1} = 0 (mod 4) at every mirror but the last and 2 at it: with an odd number of mirrors,
/// the last one once and, going back from the one before it, once, three times, once, three times...
/// Then the plates (one a player, as many as there are) are stood on while it shines. The east side is
/// the first player's, the west side the last one's. Returns the result and whether the last mirror
/// needed the half turn.
fn play_mirrors(g: &mut Game, players: &[i32]) -> (Value, bool) {
    let def = g.def("mirrors");
    let c = p3(&def["center"]);
    let mirrors: Vec<[f32; 3]> = def["puzzle"]["mirrors"].as_array().unwrap().iter().map(p3).collect();
    let plates: Vec<([f32; 3], [f32; 3])> = def["puzzle"]["plates"].as_array().unwrap().iter().map(zone_of).collect();
    let n = mirrors.len();
    let who = |m: usize| if mirrors[m][0] < c[0] { players[players.len() - 1] } else { players[0] };
    let lit = |g: &Game| g.room("mirrors")["state"]["lit"].as_u64().unwrap() as usize;
    let ended = |g: &Game| g.snap()["quest"]["results"].as_array().unwrap().iter().filter(|r| r["room"] == "mirrors").count();
    let before = ended(g);
    let mut turns = vec![0usize; n];
    let mut turn = |g: &mut Game, m: usize| {
        let actor = who(m);
        // From the gallery's side of the stand, a metre off, unless it is in reach already.
        if apart(g.at(actor), mirrors[m]) > 1.9 {
            walk_round(g, actor, mirrors[m][0] + (c[0] - mirrors[m][0]).signum(), mirrors[m][2]);
        }
        g.press(actor, m).unwrap_or_else(|e| panic!("mirror {m}: {e}, the player at {:?}", g.at(actor)));
        // (The beam is traced again after the tick.)
        g.stand(actor, 1);
        turns[m] += 1;
    };
    for m in 0..n - 1 {
        let mut here = 0;
        while lit(g) <= m {
            assert!(here < 3, "mirror {m} went three quarters round and the beam never passed it: {}", g.room("mirrors"));
            turn(g, m);
            here += 1;
        }
    }
    let swept = lit(g);
    let trick = swept < n;
    if trick {
        assert!(n % 2 == 1 && swept == n - 1, "after the sweep only the last mirror can be off: {}", g.room("mirrors"));
        let times = |j: usize| if j == n - 1 || (n - 2 - j) % 2 == 0 { 1 } else { 3 };
        // In any order: each player turns what is nearest first.
        let mut left: Vec<usize> = (0..n).collect();
        while !left.is_empty() {
            let k = (0..left.len()).min_by(|a, b| apart(g.at(who(left[*a])), mirrors[left[*a]]).total_cmp(&apart(g.at(who(left[*b])), mirrors[left[*b]]))).unwrap();
            let m = left.remove(k);
            for _ in 0..times(m) {
                turn(g, m);
            }
        }
    }
    assert_eq!(lit(g), n, "the beam reaches the receiver after the turns {turns:?}: {}", g.room("mirrors"));
    assert_eq!(g.room("mirrors")["mistakes"], 0, "turning mirrors is no mistake");
    eprintln!("mirrors: the sweep left {swept} of {n} lit, turns {turns:?}{}", if trick { ", the last one set by the half-turn round" } else { "" });
    // Onto the plates, each player the one nearest.
    let mut free: Vec<usize> = (0..plates.len()).collect();
    let middle = |p: usize| [(plates[p].0[0] + plates[p].1[0]) / 2., 0., (plates[p].0[2] + plates[p].1[2]) / 2.];
    for &actor in players.iter().take(plates.len()) {
        let at = g.at(actor);
        let k = (0..free.len()).min_by(|a, b| flat(at, middle(free[*a])).total_cmp(&flat(at, middle(free[*b])))).unwrap();
        let plate = middle(free.remove(k));
        walk_round(g, actor, plate[0], plate[2]);
    }
    for _ in 0..th(90) {
        if ended(g) > before {
            break;
        }
        g.wait(1);
    }
    assert!(ended(g) > before, "the plates were stood on while it shone and nothing happened: {}", g.room("mirrors"));
    (outcome(g, "mirrors", &format!("{} player(s){}", players.len(), if trick { ", half-turn round" } else { "" })), trick)
}

#[test]
fn mirrors_are_set_by_the_beam_alone_and_a_lone_player_stands_on_one_plate() {
    let mut g = solo("mirrors");
    assert_eq!(state_of(&g, "mirrors")["plates_needed"], 1);
    // A plate is no use while the beam is broken.
    let plate = zone_of(&g.def("mirrors")["puzzle"]["plates"][0]);
    walk_round(&mut g, 1, (plate.0[0] + plate.1[0]) / 2., (plate.0[2] + plate.1[2]) / 2.);
    g.stand(1, 45);
    assert_eq!(g.room("mirrors")["team"], 1, "standing on a plate in the dark solves nothing");
    // Whatever the run draws: the sweep alone, or the sweep and the half-turn round (played here until
    // both have come up).
    let mut rounds = Vec::new();
    for round in 0..8 {
        if round > 0 {
            start(&mut g, 1, "mirrors");
        }
        let (result, trick) = play_mirrors(&mut g, &[1]);
        assert_eq!((result["outcome"].as_str(), result["mistakes"].as_u64()), (Some("solved"), Some(0)), "{result}");
        rounds.push(trick);
        if rounds.contains(&true) && rounds.contains(&false) {
            break;
        }
    }
    assert!(rounds.contains(&true), "no run of eight needed the half turn of the last mirror: {rounds:?}");
}

#[test]
fn mirrors_with_two_players_take_a_side_and_a_plate_each() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    let mut rounds = Vec::new();
    for _ in 0..8 {
        start(&mut g, 1, "mirrors");
        assert_eq!(state_of(&g, "mirrors")["plates_needed"], 2);
        let (result, trick) = play_mirrors(&mut g, &[1, 2]);
        assert_eq!((result["outcome"].as_str(), result["mistakes"].as_u64()), (Some("solved"), Some(0)), "{result}");
        rounds.push(trick);
        if rounds.contains(&true) && rounds.contains(&false) {
            break;
        }
    }
    assert!(rounds.contains(&true), "no run of eight needed the half turn of the last mirror: {rounds:?}");
}

// ---- the chest

/// One tick in which each of these players sends input, as several clients do between two ticks
/// (anybody not named keeps what they last sent).
fn drive_all(g: &mut Game, inputs: Vec<(i32, Input)>) {
    for (actor, input) in inputs {
        g.seq += 1;
        g.r.input(actor, Input { seq: g.seq, ..input }).unwrap();
    }
    g.r.step();
}

/// The chest room. The chest weighs 2.6 kg for every member of the team and one pair of hands lifts
/// some 2.9 kg, so the whole team carries it, over the two low walls across the room, onto the pedestal.
/// The carriers walk side by side behind it, each holding the lid above their own lane (all in the same
/// ticks); they wait for it when it sags or lags, and jump each wall together once the chest is over it.
/// How heavy it is nobody is told: the hands learn it as they lift.
fn play_chest(g: &mut Game, team: &[i32]) -> Value {
    let def = g.def("chest");
    let chest = usizes(&def["props"])[0];
    let (c, size) = (p3(&def["center"]), p3(&def["size"]));
    let (lo, hi) = zone_of(&def["puzzle"]["zone"]);
    let half = box_size(g, chest).map(|x| x / 2.);
    let floor = c[1];
    // The low walls across the room, as the players see them: [near face, far face, top].
    let shipped = map();
    let origin = shipped.origin;
    let mut walls: Vec<[f32; 3]> = shipped
        .quest
        .as_ref()
        .unwrap()
        .colliders
        .iter()
        .filter(|b| {
            let top = b.center[1] + b.size[1] / 2.;
            b.size[0] > size[0] * 0.9 && top > 0.05 && top < 1.2 && (b.center[0] + origin[0] - c[0]).abs() < 0.5 && (b.center[2] + origin[2] - c[2]).abs() < size[2] / 2.
        })
        .map(|b| [b.center[2] + origin[2] - b.size[2] / 2., b.center[2] + origin[2] + b.size[2] / 2., b.center[1] + origin[1] + b.size[1] / 2.])
        .collect();
    walls.sort_by(|a, b| a[0].total_cmp(&b[0]));
    assert_eq!(walls.len(), 2, "two low walls cross the chest room");
    let (goal_x, goal_z) = ((lo[0] + hi[0]) / 2., (lo[2] + hi[2]) / 2.);
    // Carried with its bottom some 0.4 m over the walls, its middle 1.4 m ahead of the carriers.
    let high = walls.iter().map(|w| w[2]).fold(floor, f32::max) + half[1] + 0.4;
    let behind = 1.4;
    let (start, _) = pose(g, chest);
    // Side by side, west to east as they stand; whoever has the way clear takes their place first.
    let mut team: Vec<i32> = team.to_vec();
    team.sort_by(|a, b| g.at(*a)[0].total_cmp(&g.at(*b)[0]));
    let k = team.len();
    let lane = |j: usize| start[0] + (j as f32 - (k as f32 - 1.) / 2.) * 0.8;
    let mut order: Vec<usize> = (0..k).collect();
    order.sort_by(|a, b| {
        let (xa, xb) = (g.at(team[*a])[0], g.at(team[*b])[0]);
        let (ea, eb) = (lane(*a) > xa, lane(*b) > xb);
        eb.cmp(&ea).then(if ea { xb.total_cmp(&xa) } else { xa.total_cmp(&xb) })
    });
    for j in order {
        assert!(g.walk(team[j], lane(j), start[2] - behind), "carrier {} could not get behind the chest: {:?}", team[j], g.at(team[j]));
        g.stand(team[j], 1);
    }
    let mut grips: Vec<Grip> = (0..k).map(|j| Grip::take(g, team[j], chest, [((lane(j) - start[0]) * 0.75).clamp(-half[0] + 0.05, half[0] - 0.05), half[1], 0.])).collect();
    assert_eq!(state_of(g, "chest")["hands"], k);
    // Where its middle should be: lifted where it lies, carried, lowered onto the pedestal.
    let mut want = [start[0], high, start[2]];
    let (mut phase, mut crossing, mut lowered, mut sag, mut released) = (0, None::<(usize, u32)>, 0, 0f32, false);
    for tick in 0..th(3600) {
        let (at, q) = pose(g, chest);
        let feet: Vec<[f32; 3]> = team.iter().map(|a| g.at(*a)).collect();
        let line = feet.iter().map(|f| f[2]).sum::<f32>() / k as f32;
        let ok = (want[1] - at[1]).abs() < 0.15 && flat(at, want) < 0.3;
        if phase == 1 {
            sag = sag.max(want[1] - at[1]);
        }
        // Where the line walks to (None: it stands), how fast, and whether it jumps.
        let (mut to, mut pace, mut jump) = (None, 0.4, false);
        match phase {
            0 => {
                if at[1] > high - 0.1 {
                    phase = 1;
                }
            }
            1 => {
                if let Some((w, since)) = crossing {
                    jump = since == 0;
                    (to, pace) = (Some(walls[w][1] + 0.6), 1.);
                    let over = feet.iter().all(|f| f[2] > walls[w][1] + 0.35 && f[1] < floor + 0.95);
                    crossing = if over || since > 60 { None } else { Some((w, since + 1)) };
                } else if ok {
                    match walls.iter().position(|w| line < w[1]) {
                        // At a wall: once the chest is over it, over it go the carriers, at a walk.
                        Some(w) if line + 0.5 >= walls[w][0] => {
                            if at[2] - half[2] > walls[w][1] + 0.05 {
                                crossing = Some((w, 0));
                                (to, pace, jump) = (Some(walls[w][1] + 0.6), 1., true);
                            }
                        }
                        Some(w) => to = Some((walls[w][0] - 0.45).min(goal_z - behind)),
                        None => to = Some(goal_z - behind),
                    }
                }
                want = [goal_x, high, (line + behind).min(goal_z)];
                if crossing.is_none() && line >= goal_z - behind - 0.08 && flat(at, [goal_x, 0., goal_z]) < 0.06 {
                    phase = 2;
                }
            }
            _ => {
                // Down until it rests on the pedestal, then let go of it together.
                want[1] = (want[1] - 0.01).max(lo[1] - 0.05);
                if want[1] <= lo[1] {
                    lowered += 1;
                }
            }
        }
        if lowered > 20 {
            let inputs = grips.iter().map(|grip| (grip.actor, grip.ease(at, q))).collect();
            drive_all(g, inputs);
            for grip in &grips {
                g.r.action(grip.actor, Action::PropRelease).unwrap();
            }
            eprintln!("chest: set down after {tick} ticks of carrying, it sagged {sag:.2} m at most on the way");
            released = true;
            break;
        }
        let inputs = grips
            .iter_mut()
            .enumerate()
            .map(|(j, grip)| {
                let walk = to.map_or(Input::default(), |z| heading(feet[j], lane(j), z, pace));
                let hand = [want[0] + grip.local[0], want[1] + grip.local[1], want[2] + grip.local[2]];
                (grip.actor, grip.hold(at, q, hand, Input { jump, ..walk }))
            })
            .collect();
        drive_all(g, inputs);
    }
    assert!(released, "the chest was not brought to the pedestal: it is at {:?} (wanted at {want:?}, phase {phase}), the carriers at {:?}", pose(g, chest).0, team.iter().map(|a| g.at(*a)).collect::<Vec<_>>());
    for &actor in &team {
        g.stand(actor, 1);
    }
    g.wait(30);
    outcome(g, "chest", &format!("carried by {}", team.len()))
}

#[test]
fn chest_is_carried_over_both_walls_onto_the_pedestal_by_a_lone_player() {
    let mut g = solo("chest");
    let result = play_chest(&mut g, &[1]);
    assert_eq!(result["outcome"], "solved", "{result}");
}

#[test]
fn chest_takes_both_pairs_of_hands_of_a_team_of_two() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 2 }).unwrap();
    start(&mut g, 1, "chest");
    let chest = usizes(&g.def("chest")["props"])[0];
    let half = box_size(&g, chest).map(|x| x / 2.);
    // One of the two alone pulls up with all they have: it does not leave the floor.
    let (from, _) = pose(&g, chest);
    assert!(g.walk(1, from[0], from[2] - 1.3));
    g.stand(1, 1);
    let grip = Grip::take(&mut g, 1, chest, [0., half[1], 0.]);
    let mut highest = from[1];
    for _ in 0..th(90) {
        let (at, q) = pose(&g, chest);
        highest = highest.max(at[1]);
        let hand = on_prop(at, q, grip.local);
        g.drive(1, Input { pull: Some([hand[0], hand[1] + 1.5, hand[2]]), turn: Some([0., 0., 0., 1.]), ..Default::default() });
    }
    assert!(highest < from[1] + 0.1, "one of two lifted the chest from {:.2} to {highest:.2}", from[1]);
    let (at, q) = pose(&g, chest);
    g.drive(1, grip.ease(at, q));
    g.r.action(1, Action::PropRelease).unwrap();
    g.stand(1, 30);
    // Both together carry it.
    let result = play_chest(&mut g, &[1, 2]);
    assert_eq!(result["outcome"], "solved", "{result}");
}

// ---- the warehouse

/// The warehouse played as the room means it: the button is up under the ceiling by a wall, out of reach
/// from the floor even at the top of a jump, so crates are carried under it and stacked into a column
/// against that wall, as high as a jump from its top needs, with a stair of one crate less a step in
/// front of it; the player goes up the stair jumping and presses the button at the top of the last jump.
fn play_warehouse(g: &mut Game, actor: i32) -> Value {
    let def = g.def("warehouse");
    let (c, size) = (p3(&def["center"]), p3(&def["size"]));
    let button = p3(&def["puzzle"]["button"]);
    let crates = usizes(&def["props"]);
    let edge = box_size(g, crates[0])[1];
    let half = edge / 2.;
    let floor = c[1];
    // The wall the button is by, and the way from it into the room.
    let walls = [
        (c[0] + size[0] / 2. - button[0], [-1f32, 0f32]),
        (button[0] - (c[0] - size[0] / 2.), [1., 0.]),
        (c[2] + size[2] / 2. - button[2], [0., -1.]),
        (button[2] - (c[2] - size[2] / 2.), [0., 1.]),
    ];
    let (gap, inward) = walls.into_iter().min_by(|a, b| a.0.total_cmp(&b.0)).unwrap();
    // A column whose top plus a jump (the feet some 1.4 m up, the body's middle 0.85 m over them) comes
    // within two metres of the button (it is pressed within 2.2 m of the body's middle).
    let jump = 1.4 + 0.85;
    let column = (1..=crates.len()).find(|n| floor + *n as f32 * edge + jump >= button[1] - 1.95).expect("a column of crates under the button reaches it");
    let stair: Vec<usize> = (1..=column).rev().collect();
    assert!(stair.iter().sum::<usize>() <= crates.len(), "{} crates make no stair up to a column of {column}", crates.len());
    let foot = [button[0] + inward[0] * (half + 0.03 - gap), button[2] + inward[1] * (half + 0.03 - gap)];
    let spot = |step: usize, level: usize| [foot[0] + inward[0] * step as f32 * (edge + 0.03), floor + half + level as f32 * edge, foot[1] + inward[1] * step as f32 * (edge + 0.03)];
    let mut free = crates.clone();
    for (step, height) in stair.iter().enumerate() {
        for level in 0..*height {
            let dest = spot(step, level);
            // The nearest crate still on the floor, carried in over what is built already.
            let k = (0..free.len()).min_by(|a, b| flat(g.prop(free[*a]), dest).total_cmp(&flat(g.prop(free[*b]), dest))).unwrap();
            let prop = free.remove(k);
            set_prop(g, actor, prop, dest, inward, dest[1].max(floor + half) + 0.45);
            let laid = g.prop(prop);
            assert!(flat(laid, dest) < 0.15 && (laid[1] - dest[1]).abs() < 0.08, "crate {prop} for step {step} level {level} lies at {laid:?}, not {dest:?}");
        }
    }
    eprintln!("warehouse: a column of {column} crates against the wall and a stair of {stair:?}: {} of {} crates", stair.iter().sum::<usize>(), crates.len());
    // Up the stair: walk into it, jump whenever on one's feet, and press at the top of a jump.
    let last = spot(stair.len() - 1, 0);
    assert!(g.walk(actor, last[0] + inward[0] * (half + 0.8), last[2] + inward[1] * (half + 0.8)), "could not walk up to the stair");
    let (mut closest, mut highest, mut was) = (f32::MAX, 0f32, g.at(actor)[1]);
    let mut pressed = false;
    for _ in 0..th(600) {
        let me = g.at(actor);
        let far = apart(me, button);
        closest = closest.min(far);
        highest = highest.max(me[1]);
        if far <= 2.1 {
            g.press(actor, 0).unwrap_or_else(|e| panic!("the button at {button:?} from {me:?}: {e}"));
            pressed = true;
            break;
        }
        let steady = (me[1] - was).abs() < 0.003;
        was = me[1];
        g.drive(actor, Input { jump: steady, ..heading(me, foot[0], foot[1], 0.7) });
    }
    assert!(pressed, "the button stayed out of reach: the body's middle came {closest:.2} m from it at best and {:.2} m over the floor at most", highest - floor);
    g.wait(5);
    outcome(g, "warehouse", "a stair of crates")
}

#[test]
fn warehouse_button_is_out_of_reach_from_the_floor() {
    let mut g = solo("warehouse");
    let button = p3(&g.def("warehouse")["puzzle"]["button"]);
    let centre = p3(&g.def("warehouse")["center"]);
    // Right under it against the wall (the back wall until 2.25, the front one since), jumping again and again.
    assert!(g.walk(1, button[0], button[2] - 0.45 * (button[2] - centre[2]).signum()));
    let mut closest = f32::MAX;
    let mut was = g.at(1)[1];
    for _ in 0..th(150) {
        let me = g.at(1);
        closest = closest.min(apart(me, button));
        let steady = (me[1] - was).abs() < 0.003;
        was = me[1];
        g.drive(1, Input { jump: steady, ..heading(me, button[0], button[2], 0.3) });
    }
    assert!(closest > 2.4, "the button is {closest:.2} m from the top of a jump off the floor");
    assert_eq!(g.press(1, 0).unwrap_err(), "out_of_reach");
}

#[test]
fn warehouse_button_is_pressed_from_the_top_of_a_stair_of_crates() {
    let mut g = solo("warehouse");
    let result = play_warehouse(&mut g, 1);
    assert_eq!((result["outcome"].as_str(), result["mistakes"].as_u64()), (Some("solved"), Some(0)), "{result}");
}

/// The way round the room the 2.18 audit found (A218 #7): the crate pile in the corner by the button's wall
/// (1.25 m high, furniture) jumped onto from the floor, a run along its top and a jump off its end toward the
/// button brought the body's middle within reach, 9 s and no crate moved. Anywhere on that wall it stays within a
/// jump of the pile or of the hand truck, so 2.25 put it on the opposite wall, over the crates' row: from the top
/// of every piece of furniture in the room (tops 0.7–1.6 m) the same run and jump end some 4 m out of reach.
#[test]
fn warehouse_button_is_out_of_reach_off_any_furniture() {
  for piece in 0..8 {
    let mut g = solo("warehouse");
    let def = g.def("warehouse");
    let (c, size) = (p3(&def["center"]), p3(&def["size"]));
    let button = p3(&def["puzzle"]["button"]);
    let crates: Vec<(usize, [f32; 3])> = usizes(&def["props"]).into_iter().map(|i| (i, g.prop(i))).collect();
    // The room's furniture a jump gets onto (a top between 1 and 1.6 m), the piece nearest the button:
    // [x from, x to, z from, z to, top].
    let shipped = map();
    let o = shipped.origin;
    let pile = shipped
        .quest
        .as_ref()
        .unwrap()
        .colliders
        .iter()
        .map(|b| [b.center[0] + o[0] - b.size[0] / 2., b.center[0] + o[0] + b.size[0] / 2., b.center[2] + o[2] - b.size[2] / 2., b.center[2] + o[2] + b.size[2] / 2., b.center[1] + o[1] + b.size[1] / 2.])
        .filter(|b| (b[0] + b[1]) / 2. - c[0] < size[0] / 2. && c[0] - (b[0] + b[1]) / 2. < size[0] / 2. && ((b[2] + b[3]) / 2. - c[2]).abs() < size[2] / 2. && b[4] - c[1] > 0.7 && b[4] - c[1] < 1.6)
        .nth(piece);
    let Some(pile) = pile else {
        assert!(piece >= 3, "the pile and the furniture by the walls were tried");
        break;
    };
    let mid = [(pile[0] + pile[1]) / 2., pile[4], (pile[2] + pile[3]) / 2.];
    // Up onto it from the button's side, walking away from the button, to its far end.
    let away = [mid[0] - button[0], mid[2] - button[2]];
    let n = (away[0] * away[0] + away[1] * away[1]).sqrt();
    let away = [away[0] / n, away[1] / n];
    let reach = ((pile[1] - pile[0]) * away[0].abs() + (pile[3] - pile[2]) * away[1].abs()) / 2.;
    if !g.walk(1, mid[0] - away[0] * (reach + 0.8), mid[2] - away[1] * (reach + 0.8)) {
        eprintln!("warehouse: furniture {piece} cannot be walked up to from the button's side");
        continue;
    }
    let end = [mid[0] + away[0] * (reach - 0.45), mid[2] + away[1] * (reach - 0.45)];
    let mut was = g.at(1)[1];
    for _ in 0..th(120) {
        let me = g.at(1);
        let steady = (me[1] - was).abs() < 0.003;
        was = me[1];
        g.drive(1, Input { jump: steady && me[1] < pile[4], ..heading(me, end[0], end[1], 0.8) });
    }
    g.stand(1, 15);
    if g.at(1)[1] < pile[4] + 0.7 {
        eprintln!("warehouse: furniture {piece} (top {:.2}) is not climbed", pile[4] - c[1]);
        continue;
    }
    // A run back along its top toward the button, a jump off its end, the button pressed in the air.
    let (mut closest, mut jumped, mut pressed) = (f32::MAX, false, false);
    let off = |x: f32, z: f32| x < pile[0] || x > pile[1] || z < pile[2] || z > pile[3];
    for _ in 0..th(60) {
        let me = g.at(1);
        let far = apart(me, button);
        closest = closest.min(far);
        if far <= 2.2 && g.press(1, 0).is_ok() {
            eprintln!("warehouse audit: pressed from {:.2} m, the body's middle {:.2} m over the floor", far, me[1] - c[1]);
            pressed = true;
            break;
        }
        let (dx, dz) = (button[0] - me[0], button[2] - me[2]);
        let n = (dx * dx + dz * dz).sqrt();
        // Off at the edge: a quarter of a metre further would be over the floor.
        let jump = jumped || (me[1] > pile[4] + 0.7 && off(me[0] + dx / n * 0.25, me[2] + dz / n * 0.25));
        g.drive(1, Input { direction: [dx / n, dz / n], yaw: dx.atan2(dz).to_degrees(), sprint: true, jump: jump && !jumped, ..Default::default() });
        jumped |= jump;
    }
    eprintln!("warehouse: off furniture {piece} (top {:.2}) the button stays {closest:.2} m away at best", pile[4] - c[1]);
    assert!(!pressed, "the button was pressed off furniture {piece}");
    assert!(g.result("warehouse").is_none());
    let _ = &crates;
  }
}

/// The chest weighs 2.6 kg for every member of the team. A member the host sends home, or one whose connection
/// drops, takes their share along, and the one left carries it over both walls as a team of one does. (The
/// weight used to be set when the run started and stay so: the rest could not lift it any more and the run
/// could only run out or be skipped.)
#[test]
fn chest_gets_lighter_with_a_member_gone_and_the_one_left_carries_it() {
    for gone in ["sent home", "dropped"] {
        let mut g = Game::new(2);
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        start(&mut g, 1, "chest");
        assert_eq!(state_of(&g, "chest")["carriers"], 2);
        if gone == "sent home" {
            g.host(QuestCommand::Home { actor: 2 }).unwrap();
        } else {
            g.r.leave(2).unwrap();
        }
        g.wait(10);
        assert_eq!(g.room("chest")["team"], 1, "the room plays on with one member ({gone})");
        assert_eq!(state_of(&g, "chest")["carriers"], 1);
        let result = play_chest(&mut g, &[1]);
        assert_eq!((result["outcome"].as_str(), result["mistakes"].as_u64()), (Some("solved"), Some(0)), "the one left ({gone}): {result}");
    }
}

/// The ways a member leaves a running room: the host sends them to the hall, their connection drops, or it
/// drops and they come back (in their team again, by their name, but in the hall).
const GONE: [&str; 3] = ["sent home", "dropped", "came back"];
fn gone(g: &mut Game, actor: i32, how: &str) {
    match how {
        "sent home" => g.host(QuestCommand::Home { actor }).unwrap(),
        "dropped" => g.r.leave(actor).unwrap(),
        _ => {
            g.r.leave(actor).unwrap();
            g.r.join(actor + 10, format!("guest{actor}")).unwrap();
            let teams = g.snap()["quest"]["teams"].clone();
            let team = teams.as_array().unwrap().iter().find(|t| t["id"] == 1).unwrap().clone();
            assert!(team["members"].as_array().unwrap().contains(&json!(actor + 10)), "back in the team: {team}");
        }
    }
    g.wait(10);
}

#[test]
fn a_redeal_keeps_the_returning_guests_score_but_not_the_old_team_number() {
    let mut g = Game::new(5);
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    g.host(QuestCommand::Score { actor: 1, delta: 7 }).unwrap();
    g.r.leave(1).unwrap();
    g.host(QuestCommand::Deal { size: 4 }).unwrap();
    g.r.join(11, "guest1".into()).unwrap();
    let q = g.snap()["quest"].clone();
    assert_eq!(q["teams"][0]["members"], json!([2, 3, 4, 5]));
    assert_eq!(q["scores"][0]["points"], 7);
    start(&mut g, 1, "wardrobe");
}

#[test]
fn a_team_in_the_hall_no_longer_blocks_the_wing_or_the_train() {
    for id in ["kitchen", "voyage"] {
        for how in GONE {
            let mut g = at_level(1, Difficulty::Normal, id);
            gone(&mut g, 1, how);
            assert_eq!(g.room(id)["team"], 0, "{id}: {how}");
            assert_eq!(g.result(id).unwrap()["outcome"], "skipped");
            assert_eq!(g.snap()["quest"]["minutes"], 0);
        }
    }
}

#[test]
fn lost_readers_and_operators_are_replaced_and_a_lone_survivor_gets_both_roles() {
    for (id, controls) in [("telegraph", 2), ("photolab", 2), ("library", 1)] {
        let mut g = at_level(3, Difficulty::Hard, id);
        // With the only person on one side gone, the third player fills it.
        gone(&mut g, 2, "came back");
        let at_controls = |g: &Game, actor| if id == "library" { g.at(actor)[1] < 2.0 } else { g.at(actor)[0] > 180.0 };
        assert_eq!(at_controls(&g, 3), controls == 2);
        assert_eq!(at_controls(&g, 1), controls == 1);
        assert!(state_of(&g, id).get("solo").is_none());
        let reader = if controls == 2 { 1 } else { 3 };
        gone(&mut g, reader, "sent home");
        let survivor = 4 - reader;
        assert_eq!(state_of(&g, id)["solo"], true);
        assert!(at_controls(&g, survivor));
        let warp = g.player(survivor)["warp"].clone();
        g.wait(8);
        assert_eq!(g.player(survivor)["warp"], warp);
    }
    let mut g = at_level(2, Difficulty::Hard, "telegraph");
    gone(&mut g, 2, "sent home");
    let buttons: Vec<_> = g.def("telegraph")["puzzle"]["buttons"].as_array().unwrap().iter().map(p3).collect();
    for b in usizes(&state_of(&g, "telegraph")["code"]) {
        assert!(g.walk(1, buttons[b][0] - 0.9, buttons[b][2]));
        g.press(1, b).unwrap();
    }
    solved(&mut g, "telegraph", Difficulty::Hard);

    let mut g = at_level(2, Difficulty::Hard, "photolab");
    gone(&mut g, 1, "dropped");
    play_photolab(&mut g);
    solved(&mut g, "photolab", Difficulty::Hard);
}

#[test]
fn the_floor_path_is_shared_only_after_the_current_guide_leaves() {
    for swapped in [false, true] {
        let mut g = at_level(2, Difficulty::Hard, "floor");
        if swapped {
            play_floor_actor(&mut g, 1);
            g.wait(5);
            assert_eq!(state_of(&g, "floor")["half"], 1);
        }
        assert!(state_of(&g, "floor").get("solo").is_none());
        let walker = if swapped { 2 } else { 1 };
        gone(&mut g, 3 - walker, "sent home");
        assert_eq!(state_of(&g, "floor")["solo"], true);
        play_floor_actor(&mut g, walker);
        solved(&mut g, "floor", Difficulty::Hard);
    }
}

#[test]
fn the_vault_releases_the_last_player_if_no_partner_can_read_the_manual() {
    let mut g = at_level(2, Difficulty::Hard, "safe");
    gone(&mut g, 1, "sent home");
    assert_eq!(g.result("safe").unwrap()["outcome"], "skipped");
    assert!(g.player(2)["wing"].is_null());
}

/// How the room ended, once it has.
fn ended(g: &mut Game, room: &str, how: &str) -> Value {
    for _ in 0..300 {
        if g.result(room).is_some() {
            break;
        }
        g.wait(1);
    }
    outcome(g, room, how)
}

/// The rooms that wait for people count the members in the room, as the chest does: one sent to the hall, one
/// who dropped, or one who came back to the hall is not waited for. (The wardrobe matched the costumes of the
/// whole team, the floor waited for every walker of the team, the mirrors and the bridge for as many as the team
/// has, and the plates' load was drawn once for the team: the rest could never finish, the run could only run
/// out or be skipped.) The floor with no walker left ends at once: its guides cannot leave the gallery.
#[test]
fn rooms_play_on_with_a_member_gone() {
    for how in GONE {
        // The wardrobe: the two left wear two of the three costumes drawn and show the face.
        let mut g = Game::new(3);
        g.host(QuestCommand::Deal { size: 3 }).unwrap();
        start(&mut g, 1, "wardrobe");
        gone(&mut g, 3, how);
        play_wardrobe(&mut g, &[1, 2]);
        assert_eq!(ended(&mut g, "wardrobe", how)["outcome"], "solved", "the wardrobe, a member {how}");

        // The floor: walkers 1 and 3, guide 2; the walker left crosses alone.
        let mut g = Game::new(3);
        g.host(QuestCommand::Deal { size: 3 }).unwrap();
        start(&mut g, 1, "floor");
        gone(&mut g, 3, how);
        play_floor(&mut g);
        assert_eq!(ended(&mut g, "floor", how)["outcome"], "solved", "the floor, a walker {how}");
        // With the only walker gone the guide, behind the gallery's glass, is not kept waiting.
        let mut g = Game::new(2);
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        start(&mut g, 1, "floor");
        gone(&mut g, 1, how);
        assert_eq!(ended(&mut g, "floor", how)["outcome"], "skipped", "the floor, its only walker {how}");

        // The mirrors: the one left stands on one plate.
        let mut g = Game::new(2);
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        start(&mut g, 1, "mirrors");
        gone(&mut g, 2, how);
        let (result, _) = play_mirrors(&mut g, &[1]);
        assert_eq!(result["outcome"], "solved", "the mirrors, a member {how}");

        // The bridge: the one left on the far side is everybody.
        let mut g = Game::new(2);
        g.host(QuestCommand::Deal { size: 2 }).unwrap();
        start(&mut g, 1, "bridge");
        gone(&mut g, 2, how);
        play_bridge(&mut g);
        assert_eq!(ended(&mut g, "bridge", how)["outcome"], "solved", "the bridge, a member {how}");

    }
}

/// A team can share clues and the lock. Mistakes only affect the current clue or the lock, and a delayed
/// press from a partner cannot undo the latest discovery or enter a sign twice.
#[test]
fn wardrobe_search_and_frame_lock_are_shared_and_retryable() {
    for level in LEVELS {
        let mut g = at_level(2, level, "wardrobe");
        let def = g.def("wardrobe");
        let count = def["puzzle"]["photo"]["spots"].as_array().unwrap().len();
        let first = g.room("wardrobe");
        let right = photo_riddle(&first);
        let wrong = (right + 1) % count;
        assert_eq!(g.press(1, wrong).unwrap_err(), "stale_sweep", "a press must identify the current clue");
        assert_eq!(photo_press(&mut g, 1, count + 4).unwrap_err(), "invalid_button");
        photo_search(&mut g, 1, &def, wrong);
        let miss = g.room("wardrobe");
        assert_eq!(photo_riddle(&miss), right);
        assert_eq!(miss["state"]["photo"]["searched"][wrong], 1);
        assert_eq!(miss["state"]["photo"]["trail"], json!([]));
        assert_eq!(g.r.action(1, photo_action(&first, wrong)).unwrap_err(), "stale_sweep");
        photo_press(&mut g, 1, wrong).unwrap();
        assert_eq!(g.room("wardrobe")["mistakes"], 1, "one slip per empty spot");
        photo_search(&mut g, 1, &def, right);
        let next = state_of(&g, "wardrobe")["photo"].clone();
        assert_eq!(next["searched"][wrong], 0, "an empty spot may answer a later clue");
        assert_eq!(next["searched"][right], 1);
        photo_press(&mut g, 1, right).unwrap();
        g.r.join(7, "late".into()).unwrap();
        g.wait(2);
        assert_eq!(state_of(&g, "wardrobe")["photo"], next);

        let buttons = photo_buttons(&mut g, 1, &def);
        let locked = state_of(&g, "wardrobe")["photo"].clone();
        let unused = usizes(&locked["searched"]).iter().position(|n| *n == 0).unwrap();
        photo_search(&mut g, 1, &def, unused);
        assert_eq!(state_of(&g, "wardrobe")["photo"], locked, "no more searches until the lock opens");
        assert_eq!(photo_press(&mut g, 2, buttons[0]).unwrap_err(), "out_of_reach");
        let frame = p3(&def["puzzle"]["photo"]["frame"]);
        assert!(g.walk(2, frame[0], frame[2] - 1.3));
        let lock = g.room("wardrobe");
        photo_press(&mut g, 2, buttons[0]).unwrap();
        assert_eq!(g.r.action(2, photo_action(&lock, buttons[0])).unwrap_err(), "stale_sweep");
        assert_eq!(state_of(&g, "wardrobe")["photo"]["entered"], 1);
        let wrong_sign = (buttons[1] - count + 1) % 4;
        photo_press(&mut g, 2, count + wrong_sign).unwrap();
        let retry = g.room("wardrobe");
        let p = &retry["state"]["photo"];
        assert_eq!(retry["mistakes"], 2);
        assert_eq!(retry["penalty"], if level == Difficulty::Hard { 20 } else { 0 });
        assert_eq!(p["entered"], usize::from(level == Difficulty::Easy));
        assert_eq!(p["trail"], lock["state"]["photo"]["trail"]);
        assert!(p["riddle"].is_null() && p["found"] == false);
        photo_up(&mut g, 2);
        assert_eq!(g.room("wardrobe")["mistakes"], 2);
    }
}

#[test]
fn wardrobe_hints_follow_only_the_current_riddle_and_restart_clears_the_trail() {
    let mut g = at_level(1, Difficulty::Hard, "wardrobe");
    let def = g.def("wardrobe");
    let initial = g.room("wardrobe");
    let index = photo_riddle(&initial);
    let key = p3(&def["puzzle"]["photo"]["keys"][0]);
    assert!(g.walk(1, key[0], key[2] - 1.2));
    photo_press(&mut g, 1, photo_spots().len()).unwrap();
    assert_eq!(state_of(&g, "wardrobe")["photo"], initial["state"]["photo"], "the lock is inactive until all tags are collected");
    g.host(QuestCommand::Hint { room: "wardrobe".into() }).unwrap();
    assert_eq!(g.room("wardrobe")["state"]["photo"]["clue"], index);
    photo_search(&mut g, 1, &def, index);
    assert_ne!(photo_riddle(&g.room("wardrobe")), index);
    g.host(QuestCommand::Skip { room: "wardrobe".into() }).unwrap();
    start(&mut g, 1, "wardrobe");
    assert_eq!(g.r.action(1, photo_action(&initial, index)).unwrap_err(), "stale_sweep");
    let fresh = g.room("wardrobe");
    let p = &fresh["state"]["photo"];
    assert!(p["clue"].is_null() && p["riddle"].is_string());
    assert_eq!(p["trail"], json!([]));
    assert!(usizes(&p["searched"]).iter().all(|v| *v == 0));
    assert_eq!(p["entered"], 0);
    assert_eq!(fresh["mistakes"], 0);
}

/// The drawn costumes stand on both halves. Only the last search reveals the prop and carrying it to
/// the frame puts it up, out of the player's hand.
#[test]
fn the_wardrobe_photograph_is_torn_found_and_put_up() {
    let mut g = Game::new(3);
    g.host(QuestCommand::Deal { size: 3 }).unwrap();
    start(&mut g, 1, "wardrobe");
    let state = state_of(&g, "wardrobe");
    let photo = state["photo"].clone();
    let mut order: Vec<u64> = photo["order"].as_array().unwrap().iter().map(|c| c.as_u64().unwrap()).collect();
    order.sort();
    assert_eq!(json!(order), state["costumes"], "the picture shows the drawn costumes: {photo}");
    let left = photo["left"].as_u64().unwrap();
    assert!((1..=2).contains(&left) && photo["hidden"].as_u64().unwrap() <= 1, "somebody stands on each half: {photo}");
    assert!(photo["found"] == false && photo["placed"] == false && photo["clue"].is_null() && photo.get("spot").is_none(), "where it is hidden is not told: {photo}");
    let def = g.def("wardrobe");
    let spots = def["puzzle"]["photo"]["spots"].as_array().unwrap().clone();
    assert!(spots.iter().all(|s| s.get("riddle").is_none()), "no answer key in the public definitions");
    let prop = *usizes(&def["props"]).last().unwrap();
    let home = g.prop(prop);
    assert!(home[1] < 0., "the half is out of sight under the floor: {home:?}");
    // Out of reach of a place, nothing is searched.
    assert_eq!(photo_press(&mut g, 1, 10).unwrap_err(), "out_of_reach");
    let index = photo_up(&mut g, 1);
    let photo = state_of(&g, "wardrobe")["photo"].clone();
    let trail = photo["trail"].as_array().unwrap();
    assert!(trail.iter().all(|t| t["spot"] != index && photo["searched"][t["spot"].as_u64().unwrap() as usize] == 1));
    assert!(photo["riddle"].is_null() && photo["clue"].is_null());
    assert!(photo["found"] == true && photo["placed"] == true, "{photo}");
    g.wait(5);
    let at = g.prop(prop);
    assert!((at[0] - home[0]).abs() < 0.01 && (at[2] - home[2]).abs() < 0.01 && at[1] < 0., "up in the frame, the card is out of the room again: {at:?}");
    // Searching again does nothing; the whole team sees the same photograph (it is the room's).
    photo_press(&mut g, 1, spots.len()).unwrap();
    assert_eq!(state_of(&g, "wardrobe")["photo"], photo);
    g.r.join(7, "late".into()).unwrap();
    g.wait(2);
    assert_eq!(g.room("wardrobe")["state"]["photo"], photo, "one come in late is told the same");
    // The level rule and the result are as before: dressed and making the face, the room is solved.
    play_wardrobe(&mut g, &[1, 2, 3]);
    assert_eq!(solved(&mut g, "wardrobe", Difficulty::Normal)["outcome"], "solved");
}

/// Where the half is hidden follows the level: easy in a place one thinks of first (and the board says which),
/// hard behind or on top of something, normal anywhere but there.
#[test]
fn the_wardrobe_photograph_hides_where_the_level_says() {
    let levels: Vec<_> = photo_spots().iter().map(|s| s["level"].as_u64().unwrap()).collect();
    for (level, allowed) in [(Difficulty::Easy, 0..=0u64), (Difficulty::Normal, 0..=1), (Difficulty::Hard, 2..=2)] {
        for _ in 0..3 {
            let mut g = at_level(1, level, "wardrobe");
            let spot = photo_up(&mut g, 1);
            assert!(allowed.contains(&levels[spot]), "{level:?} hid it at place {spot} (level {})", levels[spot]);
            assert!(state_of(&g, "wardrobe")["photo"]["clue"].is_null(), "found, the clue is not needed");
        }
    }
}

/// One-member team 1 solves the wardrobe as fast as it can (the photograph found first).
fn solve_wardrobe(g: &mut Game) -> Value {
    start(g, 1, "wardrobe");
    photo_up(g, 1);
    let state = g.room("wardrobe")["state"].clone();
    g.r.action(1, Action::Costume { preset: state["costumes"][0].as_u64().unwrap() as u8 }).ok();
    let mut weights = [0u8; 32];
    weights[state["face"].as_u64().unwrap() as usize] = 100;
    let _ = g.r.action(1, Action::Expression { weights });
    let before = g.snap()["quest"]["results"].as_array().unwrap().len();
    // (Hard holds the face for four seconds.)
    for _ in 0..th(180) {
        if g.snap()["quest"]["results"].as_array().unwrap().len() > before {
            break;
        }
        g.wait(1);
    }
    let _ = g.r.action(1, Action::Expression { weights: [0; 32] });
    let result = g.result("wardrobe").unwrap();
    assert_eq!(result["outcome"], "solved");
    result
}

#[test]
fn a_room_pays_for_time_left_and_a_clean_run_and_keeps_its_record() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    g.host(QuestCommand::Rename { team: 1, name: "Лисы".into() }).unwrap();
    let first = solve_wardrobe(&mut g);
    assert_eq!(first["points"], 10, "fast and clean at normal: 6 + 2 + 2");
    let s = g.snap();
    let record = &s["quest"]["records"]["wardrobe"];
    assert_eq!((record["team"].as_u64(), record["name"].as_str(), record["level"].as_str()), (Some(1), Some("Лисы"), Some("normal")), "{record}");
    assert_eq!(s["quest"]["alltime"]["wardrobe"], *record);
    finale_over(&mut g);
    // Team 2 times out: no points, a two-second fail beat, the record stays.
    start(&mut g, 2, "wardrobe");
    let mut beat = Value::Null;
    for _ in 0..th(30 * 400) {
        g.wait(30);
        let room = g.room("wardrobe");
        if !room["finale"].is_null() {
            beat = room;
            break;
        }
    }
    assert_eq!((beat["finale"]["outcome"].as_str(), beat["finale"]["points"].as_i64()), (Some("timeout"), Some(0)), "{beat}");
    assert!(beat["finale"]["length"].as_u64().unwrap() <= red_native_world::ticks(2.) as u64, "the fail beat is short");
    assert_eq!(g.player(2)["wing"], 0, "the team sees the fail in the room");
    finale_over(&mut g);
    assert!(g.player(2)["wing"].is_null(), "then goes back");
    assert_eq!(g.snap()["quest"]["records"]["wardrobe"]["team"], 1);
    // A harder solve beats any time at an easier level.
    g.host(QuestCommand::Difficulty { level: Difficulty::Hard }).unwrap();
    let hard = solve_wardrobe(&mut g);
    assert_eq!((hard["level"].as_str(), hard["points"].as_i64()), (Some("hard"), Some(15)));
    assert_eq!(g.snap()["quest"]["records"]["wardrobe"]["level"], "hard");
    // Saved and restored: both kinds of records and the points of each result. A reset of the evening keeps them all.
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let again = Room::restore(saved, Arc::new(map()), 7).unwrap();
    let s = again.snapshot();
    assert_eq!(s["quest"]["records"]["wardrobe"]["level"], "hard");
    assert_eq!(s["quest"]["alltime"]["wardrobe"]["level"], "hard");
    assert_eq!(s["quest"]["results"][0]["points"], 10);
    finale_over(&mut g);
    g.host(QuestCommand::Reset).unwrap();
    let s = g.snap();
    // (Owner, 10 Dec: a reset of the evening keeps points and records; only «Сбросить очки» clears them.)
    assert!(s["quest"]["records"]["wardrobe"]["level"] == "hard" && s["quest"]["alltime"]["wardrobe"]["level"] == "hard", "{}", s["quest"]);
    assert_eq!(s["quest"]["scores"][0]["points"], 25, "points survive a reset of the evening");
}

#[test]
fn the_host_edits_a_score_and_clears_points_and_records_on_purpose() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    let points = |g: &Game, a: i64| g.snap()["quest"]["scores"].as_array().unwrap().iter().find(|s| s["actor"] == a).map_or(-1, |s| s["points"].as_i64().unwrap());
    assert_eq!(points(&g, 1), 10);
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::ScoreSet { actor: 1, points: 99 } }).unwrap_err(), "host_required");
    g.host(QuestCommand::ScoreSet { actor: 1, points: 42 }).unwrap();
    assert_eq!(points(&g, 1), 42);
    g.host(QuestCommand::Score { actor: 1, delta: 8 }).unwrap();
    assert_eq!(points(&g, 1), 50);
    g.host(QuestCommand::Score { actor: 1, delta: -80 }).unwrap();
    assert_eq!(points(&g, 1), 0, "never below 0");
    assert_eq!(g.host(QuestCommand::ScoreSet { actor: 1, points: -1 }).unwrap_err(), "invalid_score");
    assert_eq!(g.host(QuestCommand::ScoreSet { actor: 1, points: 10000 }).unwrap_err(), "invalid_score");
    g.host(QuestCommand::ScoreSet { actor: 2, points: 7 }).unwrap();
    // Saved with the evening.
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let mut again = Room::restore(saved, Arc::new(map()), 7).unwrap();
    again.open = true;
    again.join(2, "guest2".into()).unwrap();
    let names: Vec<String> = g.snap()["quest"]["scores"].as_array().unwrap().iter().filter(|s| s["actor"] == 2).map(|s| s["name"].as_str().unwrap().to_owned()).collect();
    assert_eq!(names.len(), 1);
    let back = again.snapshot()["quest"]["scores"].as_array().unwrap().iter().find(|s| s["name"] == names[0].as_str()).map(|s| s["points"].clone());
    assert_eq!(back, Some(json!(7)), "the edit is in the save");
    // «Сбросить очки»: points only, the records stay; then also the records.
    finale_over(&mut g);
    g.host(QuestCommand::ScoresReset { records: false }).unwrap();
    let s = g.snap();
    assert!(s["quest"]["scores"].as_array().unwrap().iter().all(|e| e["points"] == 0) && s["quest"]["records"]["wardrobe"].is_object() && s["quest"]["alltime"]["wardrobe"].is_object());
    let decoded: QuestCommand = serde_json::from_value(json!({"do":"scores_reset","records":true})).unwrap();
    g.host(decoded).unwrap();
    let s = g.snap();
    assert!(s["quest"]["records"].as_object().unwrap().is_empty() && s["quest"]["alltime"].as_object().unwrap().is_empty());
    // The 2.24 desk's call (no scope) still decodes: points only.
    let _: QuestCommand = serde_json::from_value(json!({"do":"scores_reset"})).unwrap();
    let _: QuestCommand = serde_json::from_value(json!({"do":"score_set","actor":1,"points":3})).unwrap();
}

#[test]
fn the_host_clears_only_the_all_time_records_keeping_points_and_the_evenings_records() {
    // Owner, 10 Dec 21:48: a third scope «Сбросить только рекорды за всё время».
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    finale_over(&mut g);
    let s = g.snap();
    let points: Vec<Value> = s["quest"]["scores"].as_array().unwrap().iter().map(|e| e["points"].clone()).collect();
    assert!(s["quest"]["records"]["wardrobe"].is_object() && s["quest"]["alltime"]["wardrobe"].is_object(), "{}", s["quest"]);
    let decoded: QuestCommand = serde_json::from_value(json!({"do":"alltime_reset"})).unwrap();
    assert_eq!(g.r.action(2, Action::Quest { command: decoded.clone() }).unwrap_err(), "host_required", "a guest cannot");
    assert!(g.snap()["quest"]["alltime"]["wardrobe"].is_object());
    g.host(decoded).unwrap();
    let s = g.snap();
    assert!(s["quest"]["alltime"].as_object().unwrap().is_empty(), "all-time records gone: {}", s["quest"]["alltime"]);
    assert!(s["quest"]["records"]["wardrobe"].is_object(), "the evening's record stays");
    assert_eq!(s["quest"]["scores"].as_array().unwrap().iter().map(|e| e["points"].clone()).collect::<Vec<_>>(), points, "points stay");
    assert!(points.iter().any(|p| p.as_i64().unwrap() > 0));
    // Saved so: a restart brings no all-time record back.
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let again = Room::restore(saved, Arc::new(map()), 7).unwrap();
    let s = again.snapshot();
    assert!(s["quest"]["alltime"].as_object().unwrap().is_empty() && s["quest"]["records"]["wardrobe"].is_object());
    // The next solve sets the all-time record again.
    g.host(QuestCommand::Skip { room: "wardrobe".into() }).ok();
    solve_wardrobe(&mut g);
    assert!(g.snap()["quest"]["alltime"]["wardrobe"].is_object());
}

#[test]
fn a_skip_by_the_host_ends_at_once_and_cuts_a_beat_short() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    assert_eq!(g.host(QuestCommand::Start { team: 1, room: "kitchen".into() }).unwrap_err(), "team_is_playing", "the team is busy for its beat");
    g.host(QuestCommand::Skip { room: "wardrobe".into() }).unwrap();
    assert!(g.player(1)["wing"].is_null() && g.room("wardrobe")["team"] == 0, "the host's skip ends the beat");
    assert_eq!(g.snap()["quest"]["results"].as_array().unwrap().len(), 1, "and books nothing more");
    start(&mut g, 1, "kitchen");
    g.host(QuestCommand::Skip { room: "kitchen".into() }).unwrap();
    assert!(g.player(1)["wing"].is_null(), "a skipped room has no beat");
}

#[test]
fn midnight_comes_after_as_many_rooms_as_the_host_set() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    let s = g.snap();
    assert_eq!((s["quest"]["goal"].as_u64(), s["quest"]["goal_suggested"].as_u64()), (Some(12), Some(6)), "twelve until set; four a team, at least six");
    assert_eq!(g.r.action(1, Action::Quest { command: QuestCommand::Goal { rooms: 3 } }).unwrap_err(), "host_required");
    assert_eq!(g.host(QuestCommand::Goal { rooms: 0 }).unwrap_err(), "invalid_goal");
    assert_eq!(g.host(QuestCommand::Goal { rooms: 61 }).unwrap_err(), "invalid_goal");
    g.host(QuestCommand::Goal { rooms: 3 }).unwrap();
    solve_wardrobe(&mut g);
    solve_wardrobe(&mut g);
    let s = g.snap();
    assert_eq!((s["quest"]["solved"].as_u64(), s["quest"]["goal"].as_u64(), s["quest"]["struck"].as_u64()), (Some(2), Some(3), Some(0)));
    assert_eq!(s["quest"]["minutes"], 8, "an older client's clock shows the share of the goal: 2 of 3 is eight of twelve");
    // Saved now: the goal and the count come back.
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let again = Room::restore(saved, Arc::new(map()), 7).unwrap().snapshot();
    assert_eq!((again["quest"]["solved"].as_u64(), again["quest"]["goal"].as_u64(), again["quest"]["struck"].as_u64()), (Some(2), Some(3), Some(0)));
    // Set at what is already solved, it strikes at once (the desk asks «Точно?» first).
    g.host(QuestCommand::Goal { rooms: 2 }).unwrap();
    let s = g.snap();
    assert!(s["quest"]["struck"].as_u64().unwrap() > 0 && s["quest"]["minutes"] == 12, "struck when set at the count");
    // Not struck twice: more rooms, a higher goal.
    let struck = s["quest"]["struck"].clone();
    g.host(QuestCommand::Goal { rooms: 5 }).unwrap();
    solve_wardrobe(&mut g);
    assert_eq!(g.snap()["quest"]["struck"], struck);
    // A reset keeps the host's goal and starts the count again.
    finale_over(&mut g);
    g.host(QuestCommand::Reset).unwrap();
    let s = g.snap();
    assert_eq!((s["quest"]["solved"].as_u64(), s["quest"]["goal"].as_u64(), s["quest"]["struck"].as_u64()), (Some(0), Some(5), Some(0)));
}

#[test]
fn an_evening_saved_before_2_25_loads_with_its_clock() {
    let mut g = Game::new(1);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    // As 2.24 wrote it: `minutes` the count, no goal, no records, results without points.
    let mut old = serde_json::to_value(g.r.saved()).unwrap();
    for key in ["solved", "goal", "struck", "records", "alltime"] {
        old["evening"].as_object_mut().unwrap().remove(key);
    }
    old["evening"]["results"][0].as_object_mut().unwrap().remove("points");
    old["evening"]["minutes"] = json!(5);
    let s = Room::restore(serde_json::from_value(old.clone()).unwrap(), Arc::new(map()), 5).unwrap().snapshot();
    assert_eq!((s["quest"]["solved"].as_u64(), s["quest"]["goal"].as_u64(), s["quest"]["minutes"].as_u64(), s["quest"]["struck"].as_u64()), (Some(5), Some(12), Some(5), Some(0)));
    old["evening"]["minutes"] = json!(12);
    let s = Room::restore(serde_json::from_value(old).unwrap(), Arc::new(map()), 5).unwrap().snapshot();
    assert!(s["quest"]["struck"].as_u64().unwrap() > 0, "midnight already struck before the restart is not struck again");
    // The goal and the struck mark are written only when they are not what a 2.24 server assumes.
    let disk = serde_json::to_value(g.r.saved()).unwrap();
    let keys: Vec<&String> = disk["evening"].as_object().unwrap().keys().collect();
    assert!(!keys.iter().any(|k| ["goal", "struck"].contains(&k.as_str())), "{keys:?}");
}

fn floor_ready(g: &mut Game, actor: i32, begun: u64, swap: u64) {
    g.r.action(actor, Action::Quest { command: QuestCommand::FloorReady { begun, swap } }).unwrap();
}

/// The role travels with every owner motion sample, even between quest patches.
fn check_floor_clocks(g: &Game, expected: Option<(&[i32], [u64; 4])>) {
    let snapshot = g.snap();
    let mut found = 0;
    for player in snapshot["players"].as_array().unwrap() {
        let actor = player["actor"].as_i64().unwrap() as i32;
        let clock = player["role"].get("floor_clock");
        if let Some((_, sample)) = expected.filter(|(actors, _)| actors.contains(&actor)) {
            assert!(sample[3] <= g.r.tick);
            assert_eq!(clock, Some(&json!(sample)), "actor {actor} at tick {}", g.r.tick);
            found += 1;
        } else {
            assert!(clock.is_none(), "unexpected floor clock for actor {actor}: {clock:?}");
        }
    }
    assert_eq!(found, expected.map_or(0, |(actors, _)| actors.len()));
}

fn check_floor_waiting(g: &Game, deadline: u64, waiting: &[i32]) {
    let s = state_of(g, "floor");
    assert_eq!(s["lamp_waiting"], json!(waiting), "at tick {}", g.r.tick);
    assert_eq!(s["lamp_started"], deadline);
    assert_eq!(s["lamp"], 0);
    assert_eq!(s["lamp_rows"], 2);
}

/// Sample every tick from release. At 50 Hz, the first three windows last 38, 37 and 38 ticks.
fn check_floor_opening(g: &mut Game, release: u64) {
    assert_eq!(g.r.tick, release);
    for elapsed in 0..=113 {
        if elapsed > 0 { g.r.step(); }
        let s = state_of(g, "floor");
        assert!(s.get("lamp_waiting").is_none(), "still waiting at +{elapsed}: {s}");
        assert_eq!(s["lamp_started"], release);
        assert_eq!(s["lamp_rows"], 2);
        assert_eq!(s["lamp"], match elapsed { 0..=37 => 0, 38..=74 => 1, 75..=112 => 2, _ => 3 }, "at +{elapsed}");
    }
}

#[test]
fn hard_floor_waits_for_all_four_players_at_entry_and_after_the_swap() {
    // Inspect the very first snapshot, before the usual settling time in start().
    let mut g = Game::new(4);
    g.host(QuestCommand::Difficulty { level: Difficulty::Hard }).unwrap();
    for actor in 1..=4 { g.host(QuestCommand::Assign { actor, team: 1 }).unwrap(); }
    g.host(QuestCommand::Start { team: 1, room: "floor".into() }).unwrap();
    let begun = g.r.tick;
    let first_deadline = begun + 15 * HZ as u64;
    let initial = g.room("floor");
    assert_eq!(initial["begun"], begun);
    assert_eq!(initial["state"]["half"], 0);
    check_floor_waiting(&g, first_deadline, &[1, 2, 3, 4]);
    check_floor_clocks(&g, None);
    g.host(QuestCommand::Visit { room: "floor".into() }).unwrap();
    floor_ready(&mut g, HOST, begun, first_deadline);
    g.host(QuestCommand::Back).unwrap();
    floor_ready(&mut g, 1, begun - 1, first_deadline);
    floor_ready(&mut g, 4, begun, first_deadline - 1);
    assert_eq!(g.room("floor"), initial);

    // The last guide takes nine seconds to load the room. Three players confirming
    // out of order, even with a duplicate, must leave the entrance lit for them.
    for actor in [3, 2, 3, 1] { floor_ready(&mut g, actor, begun, first_deadline); }
    for _ in 0..9 * HZ {
        g.r.step();
        check_floor_waiting(&g, first_deadline, &[4]);
    }
    floor_ready(&mut g, 4, begun, first_deadline);
    // Even with an empty waiting list the deadline is provisional until the next step.
    check_floor_clocks(&g, None);
    let release = g.r.tick + 1;
    g.r.step();
    check_floor_clocks(&g, Some((&[1, 2, 3, 4], [begun, 0, 0, release])));
    check_floor_opening(&mut g, release);
    g.host(QuestCommand::Visit { room: "floor".into() }).unwrap();
    check_floor_clocks(&g, Some((&[1, 2, 3, 4], [begun, 0, 0, release])));
    g.host(QuestCommand::Back).unwrap();
    let opened = g.room("floor");
    assert_eq!(opened["begun"], begun);
    assert_eq!(opened["state"]["safe"], initial["state"]["safe"]);
    assert_eq!(opened["penalty"], 0);

    play_floor_actor(&mut g, 3);
    assert_eq!(state_of(&g, "floor")["arrived"], 1);
    // Park the first walker to one side of the common exit.
    let goal = g.def("floor")["puzzle"]["goal"].clone();
    let [x, _, z] = g.at(3);
    let right = p3(&goal["max"])[0] - 1.2;
    let edge = if right - x > 1.0 { right } else { p3(&goal["min"])[0] + 1.2 };
    assert!(g.walk(3, edge, z));
    play_floor_actor(&mut g, 1);
    let swapped = g.r.tick;
    let deadline = swapped + 6 * HZ as u64;
    let s = state_of(&g, "floor");
    assert_eq!(s["half"], 1);
    assert_eq!(s["lamp_started"], deadline);
    assert_eq!(s["lamp_waiting"], json!([1, 2, 3, 4]));
    check_floor_clocks(&g, None);
    assert!(g.at(1)[1] > 2.5 && g.at(3)[1] > 2.5 && g.at(2)[1] < 1.5 && g.at(4)[1] < 1.5);

    // An unrelated guest and acknowledgements for another run or swap have no effect.
    g.r.join(5, "spectator".into()).unwrap();
    floor_ready(&mut g, 5, begun, deadline);
    floor_ready(&mut g, 1, begun - 1, deadline);
    floor_ready(&mut g, 2, begun, deadline - 1);
    assert_eq!(state_of(&g, "floor"), s);
    // Out-of-order reports from both sides, including a duplicate.
    for actor in [3, 1, 3] { floor_ready(&mut g, actor, begun, deadline); }
    g.r.step();
    assert_eq!(state_of(&g, "floor")["lamp_waiting"], json!([2, 4]));
    floor_ready(&mut g, 4, begun, deadline);
    // A retransmission from the first crossing cannot release the second.
    floor_ready(&mut g, 2, begun, first_deadline);
    for _ in 0..3 * HZ {
        g.r.step();
        check_floor_waiting(&g, deadline, &[2]);
    }
    let command = serde_json::from_value(json!({"do":"floor_ready","begun":begun,"swap":deadline})).unwrap();
    g.r.action(2, Action::Quest { command }).unwrap();
    check_floor_clocks(&g, None);
    let release = g.r.tick + 1;
    g.r.step();
    assert!(release < deadline);
    check_floor_clocks(&g, Some((&[1, 2, 3, 4], [begun, 1, 0, release])));
    check_floor_opening(&mut g, release);
    check_floor_clocks(&g, Some((&[1, 2, 3, 4], [begun, 1, 0, release])));
    let released = g.room("floor");
    assert_eq!(released["begun"], begun);
    assert_eq!(released["state"]["safe"], s["safe"]);
    assert_eq!(released["penalty"], 0);
    floor_ready(&mut g, 2, begun, deadline);
    assert_eq!(g.room("floor"), released, "a late duplicate cannot restart the sweep");
}

#[test]
fn hard_floor_opens_at_each_deadline_even_if_one_player_never_answers() {
    let mut g = at_level(2, Difficulty::Hard, "floor");
    let begun = g.room("floor")["begun"].as_u64().unwrap();
    for half in 0..=1 {
        if half == 1 { play_floor_actor(&mut g, 1); }
        assert_eq!(state_of(&g, "floor")["half"], half);
        let opening = if half == 0 { begun } else { g.r.tick };
        let deadline = opening + (if half == 0 { 15 } else { 6 }) * HZ as u64;
        check_floor_waiting(&g, deadline, &[1, 2]);
        floor_ready(&mut g, 2, begun, deadline);
        while g.r.tick + 1 < deadline {
            g.r.step();
            check_floor_waiting(&g, deadline, &[1]);
        }
        check_floor_clocks(&g, None);
        g.r.step();
        check_floor_clocks(&g, Some((&[1, 2], [begun, half, 0, deadline])));
        check_floor_opening(&mut g, deadline);
        assert_eq!(g.room("floor")["mistakes"], 0);
    }
}

#[test]
fn hard_floor_opens_when_the_last_unready_player_leaves_during_entry() {
    let mut g = at_level(2, Difficulty::Hard, "floor");
    let begun = g.room("floor")["begun"].as_u64().unwrap();
    let deadline = begun + 15 * HZ as u64;
    floor_ready(&mut g, 1, begun, deadline);
    g.r.step();
    check_floor_waiting(&g, deadline, &[2]);
    g.r.leave(2).unwrap();
    let release = g.r.tick + 1;
    g.r.step();
    assert!(release < deadline);
    check_floor_opening(&mut g, release);
}

#[test]
fn floor_slots_keep_spawn_order_when_a_guest_reconnects() {
    for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
        let mut g = at_level(4, level, "floor");
        let initial = state_of(&g, "floor");
        assert_eq!(initial["slots"], json!([1, 2, 3, 4]));
        gone(&mut g, 1, "came back");
        assert_eq!(g.snap()["quest"]["teams"][0]["members"], json!([2, 3, 4, 11]));
        let remaining = state_of(&g, "floor");
        assert_eq!(remaining["slots"], initial["slots"]);
        assert_eq!(remaining["walkers"], 1);
        assert_eq!(remaining["lamp_started"], initial["lamp_started"]);
        if level == Difficulty::Hard {
            assert_eq!(remaining["lamp_waiting"], json!([2, 3, 4]));
        }
        play_floor_actor(&mut g, 3);
        let swapped = state_of(&g, "floor");
        assert_eq!(swapped["slots"], initial["slots"]);
        assert_eq!(swapped["half"], 1);
        assert_eq!(swapped["walkers"], 2);
        assert!(g.at(3)[1] > 2.5 && g.at(2)[1] < 1.5 && g.at(4)[1] < 1.5);
        if level == Difficulty::Hard {
            // The guest who came back to the hall is not in this crossing. A second
            // departure during the wait must release the others on the very next tick.
            assert_eq!(swapped["lamp_waiting"], json!([2, 3, 4]));
            let deadline = swapped["lamp_started"].as_u64().unwrap();
            let begun = g.room("floor")["begun"].as_u64().unwrap();
            for actor in [2, 3] { floor_ready(&mut g, actor, begun, deadline); }
            g.r.step();
            assert_eq!(state_of(&g, "floor")["lamp_waiting"], json!([4]));
            g.r.leave(4).unwrap();
            let release = g.r.tick + 1;
            g.r.step();
            assert_eq!(state_of(&g, "floor")["walkers"], 1);
            check_floor_opening(&mut g, release);
            check_floor_clocks(&g, Some((&[2, 3], [begun, 1, 0, release])));
        } else {
            assert!(swapped.get("lamp_waiting").is_none());
        }
    }
}

#[test]
fn the_hard_floor_shows_the_gallery_only_the_rows_under_its_lamp() {
    for level in [Difficulty::Easy, Difficulty::Normal] {
        let mut g = at_level(2, level, "floor");
        for half in 0..=1 {
            if half == 1 { play_floor_actor(&mut g, 1); }
            let state = state_of(&g, "floor");
            assert_eq!(state["half"], half);
            assert_eq!(state["lamp"], -1, "the entire path is chalked");
            assert_eq!(state["lamp_rows"], 3);
            assert!(state.get("lamp_started").is_none());
            assert_eq!(state["slots"], json!([1, 2]));
            assert!(state.get("lamp_waiting").is_none());
            check_floor_clocks(&g, None);
        }
    }

    // Consume one complete window. At 50 Hz a 0.75 s step lasts 37 or 38 ticks.
    fn window(g: &mut Game, started: u64, row: usize, width: usize) {
        let (min, max) = if width == 0 { (2 * HZ, 2 * HZ) } else { (3 * HZ / 4, (3 * HZ + 3) / 4) };
        for tick in 0..=max {
            let s = state_of(g, "floor");
            assert_eq!(s["lamp_started"], started, "one sweep clock across steps and blackouts");
            assert!(s.get("lamp_waiting").is_none());
            if s["lamp"] != row || s["lamp_rows"] != width {
                assert!(tick >= min, "expected lamp at {row} lighting {width} rows, changed at tick {tick}: {s}");
                return;
            }
            g.r.step();
        }
        panic!("lamp at {row} lighting {width} rows lasted longer than {max} ticks");
    }

    let mut g = at_level(2, Difficulty::Hard, "floor");
    let puzzle = g.def("floor")["puzzle"].clone();
    let (origin, tile) = (p3(&puzzle["origin"]), puzzle["tile"].as_f64().unwrap() as f32);
    let cols = puzzle["cols"].as_u64().unwrap() as usize;
    let last = puzzle["rows"].as_u64().unwrap() as usize - 2;
    assert_eq!(g.room("floor")["limit"], 315);
    let begun = g.room("floor")["begun"].as_u64().unwrap();
    for (half, minimum) in [6, 8].into_iter().enumerate() {
        let actor = half as i32 + 1;
        let state = state_of(&g, "floor");
        assert_eq!(state["half"], half);
        assert_eq!(state["slots"], json!([1, 2]));
        let opening = if half == 0 { begun } else { g.r.tick };
        let started = opening + (if half == 0 { 15 } else { 6 }) * HZ as u64;
        check_floor_waiting(&g, started, &[1, 2]);
        floor_ready(&mut g, 1, begun, started);
        let safe = state["safe"].as_array().unwrap();
        assert!(floor_sidestep_count(safe, cols) >= minimum);

        // A wrong step redraws a route for this crossing and starts a fresh sweep.
        let bad = (0..cols).find(|c| safe[*c] == 0).unwrap();
        let x = origin[0] + (bad as f32 + 0.5) * tile;
        assert!(g.walk(actor, g.at(actor)[0], origin[2] - 0.7) && g.walk(actor, x, origin[2] - 0.7));
        assert!(g.walk_into_trouble(actor, x, origin[2] + tile * 0.5, "floor"));
        let retry = g.room("floor");
        let reset = g.r.tick;
        let clock = [begun, half as u64, half as u64 + 1, reset];
        check_floor_clocks(&g, Some((&[1, 2], clock)));
        assert!(retry["state"].get("lamp_waiting").is_none());
        assert!(reset < started, "the wrong step must interrupt the wait before its deadline");
        floor_ready(&mut g, 2, begun, started);
        assert_eq!(g.room("floor"), retry, "a delayed report cannot restart a redrawn route");
        assert_eq!(retry["begun"], begun, "the room clock continues");
        assert_eq!(retry["state"]["lamp_started"], reset, "the sweep restarts on the wrong step");
        assert_eq!(retry["state"]["slots"], state["slots"]);
        assert_eq!(retry["penalty"], (half + 1) * 10);
        assert_eq!(retry["state"]["half"], half);
        let next = retry["state"]["safe"].as_array().unwrap();
        assert_ne!(next, safe);
        assert!(floor_sidestep_count(next, cols) >= minimum);

        // Both endpoints get their full lit interval before the second crossing goes dark.
        for row in 0..=last { window(&mut g, reset, row, 2); }
        if half == 1 { window(&mut g, reset, last, 0); }
        for row in (0..last).rev() { window(&mut g, reset, row, 2); }
        if half == 1 { window(&mut g, reset, 0, 0); }
        window(&mut g, reset, 1, 2);
        check_floor_clocks(&g, Some((&[1, 2], clock)));
        play_floor_actor(&mut g, actor);
    }
    assert_eq!(solved(&mut g, "floor", Difficulty::Hard)["mistakes"], 2);
    check_floor_clocks(&g, None);
}

/// Land a ball in `target` as `actor` (from behind the line, `reach` the calibrating throw's length); the state
/// once the hit (or the refusal) is booked.
fn range_land(g: &mut Game, reach: f32, actor: i32, target: usize) -> Value {
    let def = g.def("range");
    let balls = usizes(&def["props"]);
    let line = p3(&def["puzzle"]["field"]["min"])[2] - 0.35;
    let (lo, hi) = (p3(&def["puzzle"]["targets"][target]["min"]), p3(&def["puzzle"]["targets"][target]["max"]));
    let aim = [(lo[0] + hi[0]) / 2., 0., (lo[2] + hi[2]) / 2.];
    let mut distance = reach;
    let before = state_of(g, "range");
    for _ in 0..6 {
        let far = throw_ball_by(g, actor, &balls, line, [aim[0], (aim[2] - distance).min(line - 0.35)]);
        let now = state_of(g, "range");
        if now["hit"] != before["hit"] || now["refused"] != before["refused"] || g.result("range").is_some() {
            return now;
        }
        distance = far;
    }
    panic!("tub {target} not hit by {actor}");
}
fn range_reach(g: &mut Game) -> f32 {
    let def = g.def("range");
    let line = p3(&def["puzzle"]["field"]["min"])[2] - 0.35;
    let spawn = g.at(1);
    let reach = throw_ball_by(g, 1, &usizes(&def["props"]), line, [spawn[0], line - 0.5]);
    g.wait(30);
    reach
}

#[test]
fn range_hits_count_from_another_hand_each_time() {
    let mut g = at_level(2, Difficulty::Normal, "range");
    let order = usizes(&state_of(&g, "range")["order"]);
    let reach = range_reach(&mut g);
    let first = range_land(&mut g, reach, 1, order[0]);
    assert_eq!((first["hit"].as_u64(), first["by"].clone()), (Some(1), json!([1])));
    // The same hand again on the right tub: not counted, not a mistake, the ball comes back.
    let again = range_land(&mut g, reach, 1, order[1]);
    assert_eq!((again["hit"].as_u64(), again["refused"].as_u64()), (Some(1), Some(1)), "{again}");
    assert_eq!(g.room("range")["mistakes"], 0);
    let other = range_land(&mut g, reach, 2, order[1]);
    assert_eq!((other["hit"].as_u64(), other["by"].clone()), (Some(2), json!([1, 2])));
}

#[test]
fn range_on_hard_wants_every_hand_once_before_anyone_twice() {
    let mut g = at_level(3, Difficulty::Hard, "range");
    let order = usizes(&state_of(&g, "range")["order"]);
    let reach = range_reach(&mut g);
    assert_eq!(range_land(&mut g, reach, 1, order[0])["hit"], 1);
    assert_eq!(range_land(&mut g, reach, 2, order[1])["hit"], 2);
    // 1 is not the last hitter, but 3 has not thrown yet this round.
    let early = range_land(&mut g, reach, 1, order[2]);
    assert_eq!((early["hit"].as_u64(), early["refused"].as_u64()), (Some(2), Some(1)), "{early}");
    assert_eq!(range_land(&mut g, reach, 3, order[2])["hit"], 3);
    // A new round: anybody may open it.
    assert_eq!(range_land(&mut g, reach, 1, order[3])["hit"], 4);
}

#[test]
fn valves_and_bells_have_owners_and_hard_couples_the_valves() {
    // Two stokers for four valves: 1 has valves 0 and 2, 2 has 1 and 3; somebody else's is refused, not counted.
    let mut g = at_level(2, Difficulty::Hard, "boiler");
    let state = state_of(&g, "boiler");
    assert_eq!(state["owners"], json!([1, 2, 1, 2]));
    assert_eq!(state["coupled"], 5.0);
    let valves: Vec<[f32; 3]> = g.def("boiler")["puzzle"]["valves"].as_array().unwrap().iter().map(p3).collect();
    approach(&mut g, 1, valves[1], 1.0);
    assert_eq!(g.press(1, 1).unwrap_err(), "not_yours");
    approach(&mut g, 1, valves[0], 1.0);
    let before: Vec<i64> = state_of(&g, "boiler")["pressure"].as_array().unwrap().iter().map(|x| x.as_i64().unwrap()).collect();
    g.press(1, 0).unwrap();
    g.wait(11);
    let after: Vec<i64> = state_of(&g, "boiler")["pressure"].as_array().unwrap().iter().map(|x| x.as_i64().unwrap()).collect();
    assert!(after[0] < before[0] - 8, "the valve let off: {before:?} -> {after:?}");
    assert!(after[1] >= before[1] + 5, "and on hard the next boiler took some of it: {before:?} -> {after:?}");
    assert_eq!(g.room("boiler")["mistakes"], 0);
    // One left in the room tends all of them.
    g.host(QuestCommand::Home { actor: 2 }).unwrap();
    g.wait(2);
    assert_eq!(state_of(&g, "boiler")["owners"], json!([1, 1, 1, 1]));
    // The bells: a choir of two, five bells dealt round; hard plays the tune to be heard, not seen.
    let g = at_level(2, Difficulty::Hard, "belfry");
    let state = state_of(&g, "belfry");
    assert_eq!((state["owners"].clone(), state["by_ear"].as_bool()), (json!([1, 2, 1, 2, 1]), Some(true)));
}

#[test]
fn only_the_host_clears_or_edits_points_and_a_guest_is_told_why() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    finale_over(&mut g);
    let before = g.snap()["quest"].clone();
    assert!(before["scores"].as_array().unwrap().iter().any(|s| s["points"].as_i64().unwrap() > 0));
    for command in [QuestCommand::ScoresReset { records: false }, QuestCommand::ScoresReset { records: true }, QuestCommand::Score { actor: 1, delta: 5 }, QuestCommand::ScoreSet { actor: 2, points: 0 }] {
        assert_eq!(g.r.action(1, Action::Quest { command }).unwrap_err(), "host_required", "a guest is refused (the desk says «Нужна роль ведущего»)");
    }
    let after = g.snap()["quest"].clone();
    for key in ["scores", "records", "alltime"] {
        assert_eq!(before[key], after[key], "a refused call changes nothing: {key}");
    }
    assert_eq!(g.host(QuestCommand::ScoreSet { actor: 77, points: 3 }).unwrap_err(), "not_joined", "nobody of that number on the board");
}

/// The checkpoint as written to disk, read into a new room, and everybody back in (the host with the host's role).
fn reborn(g: &mut Game) {
    let saved: red_native_world::world::SavedRoom = serde_json::from_slice(&serde_json::to_vec(&g.r.saved()).unwrap()).unwrap();
    let mut r = Room::restore(saved, Arc::new(map()), 7).unwrap();
    r.open = true;
    for actor in [1, 2] {
        r.join(actor, format!("guest{actor}")).unwrap();
    }
    r.join(HOST, "host".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    g.r = r;
}

#[test]
fn points_and_records_outlast_restarts_and_resets_until_the_host_clears_them() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    solve_wardrobe(&mut g);
    finale_over(&mut g);
    g.host(QuestCommand::Score { actor: 2, delta: 4 }).unwrap();
    let points = |g: &Game, name: &str| g.snap()["quest"]["scores"].as_array().unwrap().iter().find(|s| s["name"] == name).map_or(0, |s| s["points"].as_i64().unwrap());
    let has_records = |g: &Game| {
        let s = g.snap();
        s["quest"]["records"]["wardrobe"].is_object() && s["quest"]["alltime"]["wardrobe"].is_object()
    };
    let (p1, p2) = (points(&g, "guest1"), points(&g, "guest2"));
    assert!(p1 > 0 && p2 >= 4 && has_records(&g));
    // Nothing clears them by itself: two restarts, and a reset of the evening between them.
    reborn(&mut g);
    assert_eq!((points(&g, "guest1"), points(&g, "guest2")), (p1, p2), "points survive a restart");
    assert!(has_records(&g), "both kinds of records survive a restart");
    g.host(QuestCommand::Reset).unwrap();
    reborn(&mut g);
    assert_eq!((points(&g, "guest1"), points(&g, "guest2")), (p1, p2), "and a reset of the evening plus a restart");
    assert!(has_records(&g));
    // The host edits one player; the next snapshot (what the stage board and «Очки» draw) has it, and so does the save.
    g.host(QuestCommand::ScoreSet { actor: 1, points: 33 }).unwrap();
    assert_eq!(points(&g, "guest1"), 33);
    g.host(QuestCommand::Score { actor: 1, delta: -3 }).unwrap();
    reborn(&mut g);
    assert_eq!(points(&g, "guest1"), 30, "the edit is kept over a restart");
    // Somebody away keeps their line and can be edited there; «Сбросить очки» clears their points too.
    g.r.leave(2).unwrap();
    g.host(QuestCommand::Score { actor: 2, delta: 1 }).unwrap();
    assert_eq!(points(&g, "guest2"), p2 + 1, "an away player's line is edited");
    g.host(QuestCommand::ScoresReset { records: false }).unwrap();
    assert!(g.snap()["quest"]["scores"].as_array().unwrap().iter().all(|s| s["points"] == 0));
    g.r.join(2, "guest2".into()).unwrap();
    assert_eq!(points(&g, "guest2"), 0, "an away player does not bring cleared points back");
    reborn(&mut g);
    assert_eq!((points(&g, "guest1"), points(&g, "guest2")), (0, 0), "cleared points stay cleared after a restart");
    assert!(has_records(&g), "«Сбросить очки» alone keeps the records, over a restart too");
    g.host(QuestCommand::ScoresReset { records: true }).unwrap();
    reborn(&mut g);
    let s = g.snap();
    assert!(s["quest"]["records"].as_object().unwrap().is_empty() && s["quest"]["alltime"].as_object().unwrap().is_empty(), "the records scope clears both, for good");
}

#[test]
fn a_2_24_checkpoint_still_loads_and_takes_the_new_score_calls() {
    let mut g = Game::new(2);
    g.host(QuestCommand::Deal { size: 1 }).unwrap();
    g.host(QuestCommand::Score { actor: 1, delta: 12 }).unwrap();
    // As 2.24 wrote it: no goal, no struck mark, no records.
    let mut old = serde_json::to_value(g.r.saved()).unwrap();
    for key in ["solved", "goal", "struck", "records", "alltime"] {
        old["evening"].as_object_mut().unwrap().remove(key);
    }
    let saved: red_native_world::world::SavedRoom = serde_json::from_value(old).unwrap();
    let mut r = Room::restore(saved, Arc::new(map()), 7).unwrap();
    r.open = true;
    for actor in [1, 2] {
        r.join(actor, format!("guest{actor}")).unwrap();
    }
    r.join(HOST, "host".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    g.r = r;
    let points = |g: &Game, name: &str| g.snap()["quest"]["scores"].as_array().unwrap().iter().find(|s| s["name"] == name).map_or(-1, |s| s["points"].as_i64().unwrap());
    assert_eq!(points(&g, "guest1"), 12, "the 2.24 points are back");
    g.host(QuestCommand::ScoreSet { actor: 2, points: 5 }).unwrap();
    g.host(QuestCommand::ScoresReset { records: true }).unwrap();
    assert_eq!((points(&g, "guest1"), points(&g, "guest2")), (0, 0));
}
