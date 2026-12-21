//! (2.30) The host's hall hush and stage lock (host_hall.rs).
use super::*;
use std::collections::HashMap;

struct Hall {
    r: Room,
    seq: HashMap<i32, u32>,
}
impl Hall {
    fn new() -> Self {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("host-hall".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "host".into()).unwrap();
        r.set_role(1, StageRole::Host).unwrap();
        Self { r, seq: HashMap::new() }
    }
    fn join(&mut self, actor: i32, role: StageRole) {
        self.r.join(actor, format!("p{actor}")).unwrap();
        if role != StageRole::Guest {
            self.r.set_role(actor, role).unwrap();
        }
    }
    /// Put a body at map (x, z), standing on whatever is under it (centre `y` over map 0).
    fn put(&mut self, actor: i32, x: f32, y: f32, z: f32) {
        let pos = self.r.map.point([x, y, z]);
        let body = &mut self.r.physics.bodies[self.r.players[&actor].body];
        body.set_translation(pos, true);
        body.set_linvel(Vector::ZERO, true);
    }
    /// Map coordinates of a body's centre.
    fn at(&self, actor: i32) -> Vector {
        self.r.physics.bodies[self.r.players[&actor].body].translation() - Vector::from_array(self.r.map.origin)
    }
    fn on_stage(&self, actor: i32) -> bool {
        let a = self.at(actor);
        on_stage([a.x, a.z])
    }
    /// One tick of everybody in `moves` walking (a client that sends its ticks), the rest standing.
    fn tick(&mut self, moves: &[(i32, [f32; 2], bool, bool)]) {
        for &(actor, direction, sprint, jump) in moves {
            let first = *self.seq.entry(actor).or_insert(1);
            let flags = (if jump { 1. } else { 0. }) + (if sprint { 4. } else { 0. });
            let runs = vec![[direction[0], direction[1], 0., 0., flags, 1.]];
            self.r
                .input(actor, Input { seq: first, direction, sprint, jump, cmds: Some(crate::commands::Commands { first, runs }), ..Default::default() })
                .unwrap();
            self.seq.insert(actor, first + 1);
        }
        self.r.step();
    }
    fn settle(&mut self) {
        for _ in 0..crate::ticks(1.) {
            self.tick(&[]);
        }
    }
    fn hush(&mut self, level: u8) {
        self.r.quest_command(1, serde_json::from_value(json!({"do":"hall_hush","level":level})).unwrap()).unwrap();
    }
    fn lock(&mut self, on: bool) {
        self.r.quest_command(1, serde_json::from_value(json!({"do":"stage_lock","on":on})).unwrap()).unwrap();
    }
    fn row(&self, actor: i32) -> Value {
        self.r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
}

/// Which way is +z for an Input direction (yaw 0): found, not assumed.
fn towards_stage(h: &mut Hall, actor: i32) -> [f32; 2] {
    let before = h.at(actor);
    for _ in 0..10 {
        h.tick(&[(actor, [0., 1.], false, false)]);
    }
    let moved = h.at(actor) - before;
    if moved.z > 0. { [0., 1.] } else { [0., -1.] }
}

#[test]
fn the_outline_is_the_stage_and_the_fence_keeps_a_margin() {
    // The centre of the stage, the microphone, the DJ's desk spot: on it. The front row's chair, the PA stacks' side,
    // the floor beside the stage and behind the glass: off it.
    for at in [[0., 5.], [0., 4.95], [-2.2, 5.85], [3.8, 7.2], [-3.8, 4.2]] {
        assert!(on_stage(at), "{at:?} is on the stage");
    }
    for at in [[0., 2.9], [2.93, 2.57], [4.3, 5.4], [5.25, 5.65], [0., 7.6], [3.95, 4.0]] {
        assert!(!on_stage(at), "{at:?} is off the stage");
    }
    // Pushed out of the middle front: in front of the stage, the margin away, never towards the glass.
    let (p, v) = stage_fence([0., 3.2], [0., 2.]).unwrap();
    assert!((p[1] - (2.97 - STAGE_MARGIN)).abs() < 0.01 && v[1].abs() < 0.01, "{p:?} {v:?}");
    let (p, _) = stage_fence([3.7, 7.2], [0., 0.]).unwrap();
    assert!(p[0] > 3.92 + STAGE_MARGIN - 0.01 && p[1] < 7.33, "out the side, not into the glass: {p:?}");
    // Within the margin: out to it; walking along the edge keeps its pace along it.
    let (p, v) = stage_fence([0., 2.8], [1., 1.]).unwrap();
    assert!((p[1] - (2.97 - STAGE_MARGIN)).abs() < 0.01 && (v[0] - 1.).abs() < 0.05 && v[1].abs() < 0.05, "{p:?} {v:?}");
    assert!(stage_fence([0., 2.6], [0., 1.]).is_none() && stage_fence([5., 6.], [0., 0.]).is_none());
}

#[test]
fn the_hush_covers_the_hall_on_foot_and_seated_not_the_stage_staff_or_the_outside() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest); // hall floor
    h.join(3, StageRole::Dj);
    h.join(4, StageRole::Guest); // on the stage
    h.join(5, StageRole::Guest); // outdoors, just past the back door's line
    h.join(6, StageRole::Operator); // in the hall: staff, but not the stage's
    h.join(7, StageRole::Guest); // at the hall's very edge, inside
    h.put(1, 0., 1.4, 5.);
    h.put(2, 0., 0.9, 0.);
    h.put(3, -2.2, 1.4, 5.85);
    h.put(4, 1.5, 1.4, 5.5);
    h.put(5, 0., 0.9, -8.5);
    h.put(6, 3., 0.9, -3.);
    h.put(7, -7.2, 0.9, -7.2);
    h.settle();
    assert!(h.r.snapshot()["host_hall"]["hush"] == 100 && h.r.snapshot()["host_hall"]["stage_locked"] == false);
    assert!((1..=7).all(|a| h.r.hushed(a).is_none() && h.row(a).get("hushed").is_none()), "nobody while the hall is as it is");
    h.hush(25);
    let hushed: Vec<i32> = (1..=7).filter(|a| h.r.hushed(*a).is_some()).collect();
    assert_eq!(hushed, vec![2, 6, 7], "the hall's floor only: not the host, the DJ, the stage, the outside");
    assert_eq!(h.row(2)["hushed"], 25);
    assert!([1, 3, 4, 5].iter().all(|a| h.row(*a)["hushed"] == 100), "the others' rows say 100 while the hall is down");
    assert_eq!(h.r.snapshot()["host_hall"]["hush"], 25);
    // Walking out of the hall and back: the next snapshot says so.
    h.put(2, 0., 0.9, -8.5);
    h.tick(&[]);
    assert_eq!(h.row(2)["hushed"], 100, "left the hall: said, not dropped (patches never remove a key)");
    h.put(2, 0., 0.9, -7.0);
    h.tick(&[]);
    assert_eq!(h.row(2)["hushed"], 25, "back in");
    // In a quest room: not the hall.
    h.r.players.get_mut(&2).unwrap().wing = Some(0);
    assert!(h.r.hushed(2).is_none());
    h.r.players.get_mut(&2).unwrap().wing = None;
    // The role decides at once: the DJ made a guest is hushed, a guest made host is not.
    h.r.set_role(3, StageRole::Guest).unwrap();
    h.put(3, 0., 0.9, 1.);
    h.r.set_role(7, StageRole::Host).unwrap();
    assert!(h.r.hushed(3) == Some(25) && h.r.hushed(7).is_none());
    // Silent, then back to normal in one press; only the host may, and only 0..100.
    h.hush(0);
    assert_eq!(h.r.hushed(2), Some(0));
    h.hush(100);
    assert!((1..=7).all(|a| h.r.hushed(a).is_none() && h.row(a).get("hushed").is_none()), "back to normal: host_hall.hush 100 says it");
    let guest: QuestCommand = serde_json::from_value(json!({"do":"hall_hush","level":0})).unwrap();
    assert!(h.r.quest_command(2, guest).is_err() && h.r.host_hall.hush == 100);
    assert!(h.r.hall_hush(1, 101).is_err());
}

#[test]
fn neither_switch_is_checkpointed_and_an_old_save_still_reads() {
    let mut h = Hall::new();
    h.hush(50);
    h.lock(true);
    let saved = serde_json::to_value(h.r.saved()).unwrap();
    let text = saved.to_string();
    assert!(!text.contains("hush") && !text.contains("stage_lock"), "nothing new in the save");
    let back = Room::restore(serde_json::from_value(saved).unwrap(), h.r.map.clone(), 2).unwrap();
    assert!(back.host_hall.hush == 100 && !back.host_hall.locked, "a restart opens the stage and the hall's voices");
    // The host leaving and coming back: the room keeps both.
    h.r.leave(1).unwrap();
    h.r.join(1, "host".into()).unwrap();
    assert!(h.r.host_hall.hush == 50 && h.r.host_hall.locked);
}

#[test]
fn a_guest_cannot_walk_or_jump_onto_a_locked_stage_from_the_front_or_the_sides_the_host_can() {
    for (start, way, jump) in [
        ([0.0, 1.5], [0., 1.], false),   // the front, walking
        ([0.0, 1.5], [0., 1.], true),    // the front, jumping all the way
        ([2.2, 2.0], [0., 1.], true),    // the curved corner (clear of the front row's chair)
        ([5.3, 6.0], [-1., 0.], false),  // the side, from beside the fir (towards the backstage end)
        ([-5.0, 6.6], [1., 0.], true),   // the other side, at the glass
    ] {
        let mut h = Hall::new();
        h.join(2, StageRole::Guest);
        h.put(2, start[0], 0.9, start[1]);
        h.put(1, start[0] + 0.8, 0.9, start[1] - 0.8);
        h.settle();
        let fwd = towards_stage(&mut h, 2);
        // The probe walked 10 ticks one way: back to the start.
        h.put(2, start[0], 0.9, start[1]);
        h.settle();
        h.lock(true);
        // A direction in the world's x and z, as the input wants it.
        let dir = [way[0], way[1] * fwd[1]];
        for i in 0..crate::ticks(4.) {
            h.tick(&[(2, dir, true, jump && i % 10 == 0)]);
            let a = h.at(2);
            assert!(!on_stage([a.x, a.z]), "{start:?} jump={jump}: on the stage at tick {i}: {a:?}");
        }
        let a = h.at(2);
        assert!(stage_fence([a.x, a.z], [0., 0.]).map_or(true, |(p, _)| (p[0] - a.x).abs() + (p[1] - a.z).abs() < 0.02), "held at the margin: {a:?}");
        // The host, from the same place, walks on.
        h.put(1, start[0], 0.9, start[1]);
        h.put(2, -6.5, 0.9, -5.);
        h.settle();
        let mut was_on = false;
        for _ in 0..crate::ticks(4.) {
            h.tick(&[(1, dir, true, jump)]);
            was_on |= h.on_stage(1);
        }
        assert!(was_on, "{start:?}: the host goes up");
    }
}

#[test]
fn a_drop_from_above_a_throw_and_a_flight_do_not_land_anybody_on_a_locked_stage() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest);
    h.join(3, StageRole::Guest);
    h.join(4, StageRole::Operator);
    h.put(2, 0., 0.9, 0.);
    h.put(3, -1., 0.9, 0.5);
    h.settle();
    h.lock(true);
    // Dropped from the rig's height over the middle of the stage.
    h.put(2, 0.5, 5.5, 5.5);
    for _ in 0..crate::ticks(2.) {
        h.tick(&[]);
        assert!(!h.on_stage(2), "fell onto the stage: {:?}", h.at(2));
    }
    // Flung at the stage as hard as a petard or the express could (a body in the air, 18 m/s).
    h.put(3, 0., 1.5, 1.0);
    let body = h.r.players[&3].body;
    h.r.physics.bodies[body].set_linvel(Vector::new(0., 4., 18.), true);
    for _ in 0..crate::ticks(2.) {
        h.tick(&[]);
        assert!(!h.on_stage(3), "thrown onto the stage: {:?}", h.at(3));
    }
    // The operator's camera: flown or sent behind somebody standing on the stage, it is kept off it too.
    h.put(1, 0., 1.4, 5.);
    h.settle();
    h.r.action(4, Action::RoleGoto { actor: 1 }).unwrap();
    for _ in 0..crate::ticks(0.5) {
        h.tick(&[]);
    }
    let a = h.at(4);
    assert!(stage_fence([a.x, a.z], [0., 0.]).is_none(), "the flying camera is off the stage and its margin: {a:?}");
    assert!(h.r.players[&4].role.flying, "and still flying");
}

#[test]
fn a_full_house_on_and_in_front_of_the_stage_is_set_down_in_front_free_and_apart() {
    let mut h = Hall::new();
    // 1 host, 59 more: the stage full (as many as fit 0.75 m apart), the front row full, the rest in the hall.
    let mut actor = 2;
    let mut on = Vec::new();
    'stage: for row in 0..6 {
        for col in 0..10 {
            let (x, z) = (-3.1 + col as f32 * 0.7, 3.9 + row as f32 * 0.6);
            if !on_stage([x, z]) || stage_fence([x, z], [0., 0.]).is_none() && false {
                continue;
            }
            if (x + 2.2).abs() < 1.2 && (z - 4.85).abs() < 0.8 {
                continue; // the DJ's desk
            }
            h.join(actor, StageRole::Guest);
            h.put(actor, x, 1.4, z);
            on.push(actor);
            actor += 1;
            if on.len() == 28 {
                break 'stage;
            }
        }
    }
    for col in 0..16 {
        let x = -6.0 + col as f32 * 0.8;
        if actor > 60 {
            break;
        }
        h.join(actor, StageRole::Guest);
        h.put(actor, x, 0.9, 2.3);
        actor += 1;
    }
    while actor <= 60 {
        h.join(actor, StageRole::Guest);
        h.put(actor, -6.0 + (actor % 14) as f32 * 0.9, 0.9, -1.5 - (actor % 3) as f32 * 1.4);
        actor += 1;
    }
    assert_eq!(h.r.players.len(), 60);
    h.r.set_role(2, StageRole::Dj).unwrap(); // one of them is the DJ: stays
    h.put(1, 0., 1.4, 5.0);
    h.settle();
    let before: Vec<i32> = on.iter().copied().filter(|a| h.on_stage(*a)).collect();
    assert!(before.len() >= 25, "the stage is crowded first: {}", before.len());
    h.lock(true);
    assert!(h.on_stage(1) && h.on_stage(2), "the host and the DJ stay");
    for a in on.iter().filter(|a| **a != 2) {
        let p = h.at(*a);
        assert!(!h.on_stage(*a) && stage_fence([p.x, p.z], [0., 0.]).is_none(), "{a} set down off the stage and its margin: {p:?}");
        assert!(p.z < 2.97 && p.x.abs() < 7.0 && (p.y - 0.9).abs() < 0.15, "{a} on the hall floor in front: {p:?}");
    }
    let all: Vec<Vector> = (1..=60).map(|a| h.at(a)).collect();
    for i in 0..60 {
        for j in i + 1..60 {
            let d = all[i] - all[j];
            assert!(d.x * d.x + d.z * d.z > 0.69 * 0.69 || (i < 2 && j < 2) || !(on.contains(&(i as i32 + 1)) || on.contains(&(j as i32 + 1))),
                "{} and {} set down on top of each other: {:?} {:?}", i + 1, j + 1, all[i], all[j]);
        }
    }
    // A few seconds later nobody has been shoved back up, nor stuck in a table.
    for _ in 0..crate::ticks(2.) {
        h.tick(&[]);
    }
    assert!(on.iter().filter(|a| **a != 2).all(|a| !h.on_stage(*a)));
}

#[test]
fn losing_the_role_on_a_locked_stage_sets_one_down_and_gaining_it_lets_one_up() {
    let mut h = Hall::new();
    h.join(2, StageRole::Dj);
    h.join(3, StageRole::Guest);
    h.put(2, 1.0, 1.4, 5.5);
    h.put(3, 0., 0.9, 2.0);
    h.settle();
    h.lock(true);
    assert!(h.on_stage(2));
    h.r.set_role(2, StageRole::Guest).unwrap();
    h.tick(&[]);
    assert!(!h.on_stage(2), "set down at the next step: {:?}", h.at(2));
    let warped = h.r.players[&2].warp;
    // The guest at the edge made DJ walks straight up.
    h.r.set_role(3, StageRole::Dj).unwrap();
    let fwd = towards_stage(&mut h, 3);
    let mut up = false;
    for _ in 0..crate::ticks(2.) {
        h.tick(&[(3, fwd, false, false)]);
        up |= h.on_stage(3);
    }
    assert!(up, "the new DJ goes up");
    assert_eq!(h.r.players[&2].warp, warped, "set down once");
    // Unlocked: anybody.
    h.lock(false);
    h.put(2, 0., 0.9, 2.2);
    h.settle();
    let fwd = towards_stage(&mut h, 2);
    let mut up = false;
    for _ in 0..crate::ticks(2.) {
        h.tick(&[(2, fwd, false, false)]);
        up |= h.on_stage(2);
    }
    assert!(up, "an open stage is anybody's");
}

#[test]
fn an_old_client_that_sends_only_its_latest_input_is_kept_out_and_props_still_land_on_the_stage() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest);
    h.put(2, 0., 0.9, 1.6);
    h.settle();
    h.lock(true);
    // A 2.29 client: no ticks, the newest input only, never told about the lock.
    let fwd = towards_stage(&mut h, 2);
    h.put(2, 0., 0.9, 1.6);
    for i in 0..crate::ticks(3.) {
        h.r.input(2, Input { seq: 1000 + i as u32, direction: fwd, sprint: true, jump: i % 25 == 0, ..Default::default() }).unwrap();
        h.r.step();
        assert!(!h.on_stage(2), "old client on the stage: {:?}", h.at(2));
    }
    // Things are not people: a prop dropped over the stage lands on it.
    let prop = (0..h.r.props.len()).find(|i| h.r.physics.bodies[h.r.props[*i].body].is_dynamic()).unwrap();
    let body = h.r.props[prop].body;
    let over = h.r.map.point([1.0, 2.0, 5.0]);
    h.r.physics.bodies[body].set_translation(over, true);
    h.r.physics.bodies[body].set_linvel(Vector::ZERO, true);
    h.r.physics.bodies[body].wake_up(true);
    for _ in 0..crate::ticks(2.) {
        h.tick(&[]);
    }
    let p = h.r.physics.bodies[body].translation() - Vector::from_array(h.r.map.origin);
    assert!(on_stage([p.x, p.z]) && p.y < 1.2, "the prop came to rest on the stage: {p:?}");
}

// ---- (2.34.29) stage passes
fn pass(h: &mut Hall, by: i32, cmd: Value) -> Result<()> {
    let mut c = json!({"do": "stage_pass"});
    c.as_object_mut().unwrap().extend(cmd.as_object().unwrap().clone());
    h.r.quest_command(by, serde_json::from_value(c).unwrap())
}
/// Walks `actor` at the stage from where they stand for two seconds; whether they got on.
fn walks_up(h: &mut Hall, actor: i32) -> bool {
    let fwd = towards_stage(h, actor);
    let mut up = false;
    for _ in 0..crate::ticks(2.) {
        h.tick(&[(actor, fwd, false, false)]);
        up |= h.on_stage(actor);
    }
    up
}

#[test]
fn only_the_host_gives_a_stage_pass_and_only_to_somebody_who_needs_one() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest);
    h.join(3, StageRole::Dj);
    h.join(4, StageRole::Operator);
    for by in [2, 3, 4] {
        assert_eq!(pass(&mut h, by, json!({"actor": 2, "on": true})).unwrap_err().to_string(), "host_required", "by {by}");
    }
    assert_eq!(pass(&mut h, 1, json!({"actor": 3, "on": true})).unwrap_err().to_string(), "already_allowed", "the DJ has the stage");
    assert_eq!(pass(&mut h, 1, json!({"actor": 1, "on": true})).unwrap_err().to_string(), "already_allowed");
    assert_eq!(pass(&mut h, 1, json!({"actor": 99, "on": true})).unwrap_err().to_string(), "not_joined");
    assert_eq!(pass(&mut h, 1, json!({"on": true})).unwrap_err().to_string(), "invalid_target");
    assert_eq!(pass(&mut h, 1, json!({"name": "p2", "on": true})).unwrap_err().to_string(), "invalid_target", "a name only takes back");
    assert!(serde_json::from_value::<QuestCommand>(json!({"do":"stage_pass","actor":2,"on":true,"x":1})).is_err(), "unknown keys refused");
    assert!(serde_json::from_value::<QuestCommand>(json!({"do":"stage_pass","actor":"2","on":true})).is_err(), "a typed actor");
    let rev = h.r.revision;
    pass(&mut h, 1, json!({"actor": 2, "on": true})).unwrap();
    pass(&mut h, 1, json!({"actor": 4, "on": true})).unwrap();
    pass(&mut h, 1, json!({"actor": 2, "on": true})).unwrap();
    assert_eq!(h.r.host_hall.passes, vec!["p2".to_string(), "p4".to_string()], "once each, in order");
    assert_eq!(h.r.revision, rev + 2);
    let s = h.r.snapshot();
    assert_eq!(s["host_hall"]["stage_passes"], json!([{"name": "p2", "actor": 2}, {"name": "p4", "actor": 4}]));
    // Works with the stage open too; taking back by name.
    assert!(!h.r.host_hall.locked);
    pass(&mut h, 1, json!({"name": "p4", "on": false})).unwrap();
    pass(&mut h, 1, json!({"name": "nobody", "on": false})).unwrap();
    assert_eq!(h.r.host_hall.passes, vec!["p2".to_string()]);
    // A cap.
    for a in 10..(10 + STAGE_PASSES_MAX as i32) {
        h.join(a, StageRole::Guest);
        let r = pass(&mut h, 1, json!({"actor": a, "on": true}));
        if a < 10 + STAGE_PASSES_MAX as i32 - 1 { r.unwrap() } else { assert_eq!(r.unwrap_err().to_string(), "too_many_passes") }
    }
}

#[test]
fn a_passed_guest_walks_onto_a_locked_stage_another_is_stopped_and_a_pass_taken_back_sets_one_down() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest); // A
    h.join(3, StageRole::Guest); // B
    h.put(1, -6., 0.9, -5.);
    h.put(2, -1.0, 0.9, 1.8);
    h.put(3, 1.0, 0.9, 1.8);
    h.settle();
    h.lock(true);
    pass(&mut h, 1, json!({"actor": 2, "on": true})).unwrap();
    assert!(walks_up(&mut h, 2), "A with a pass goes up: {:?}", h.at(2));
    assert!(!walks_up(&mut h, 3), "B without one is stopped: {:?}", h.at(3));
    // A stays up there.
    h.settle();
    assert!(h.on_stage(2));
    let warp = h.r.players[&2].warp;
    pass(&mut h, 1, json!({"actor": 2, "on": false})).unwrap();
    assert!(!h.on_stage(2), "taken back: set down at once: {:?}", h.at(2));
    assert_ne!(h.r.players[&2].warp, warp, "a warp, so the game says why");
    let a = h.at(2);
    assert!(a.z < 2.97 && a.z > -7., "in the hall, in front: {a:?}");
    h.settle();
    assert!(!walks_up(&mut h, 2), "and kept out again");
    // On an open stage a pass taken back moves nobody.
    pass(&mut h, 1, json!({"actor": 3, "on": true})).unwrap();
    assert!(walks_up(&mut h, 3));
    h.lock(false);
    h.settle();
    pass(&mut h, 1, json!({"actor": 3, "on": false})).unwrap();
    h.settle();
    assert!(h.on_stage(3), "open stage: stays");
    // Locking with B up there now sets B down.
    h.lock(true);
    assert!(!h.on_stage(3));
}

#[test]
fn a_stage_pass_outlives_a_dropped_connection_not_a_reset_a_kick_or_a_restart() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest);
    h.join(3, StageRole::Guest);
    h.lock(true);
    pass(&mut h, 1, json!({"actor": 2, "on": true})).unwrap();
    pass(&mut h, 1, json!({"actor": 3, "on": true})).unwrap();
    // A drops out: the pass stays with the name; the list says nobody is in under it.
    h.r.leave(2).unwrap();
    assert_eq!(h.r.snapshot()["host_hall"]["stage_passes"][0], json!({"name": "p2", "actor": null}));
    // Back under another actor number: still passed, and walks up.
    h.r.join(7, "p2".into()).unwrap();
    assert_eq!(h.r.snapshot()["host_hall"]["stage_passes"][0], json!({"name": "p2", "actor": 7}));
    h.put(7, 0., 0.9, 1.8);
    h.put(3, 2.5, 0.9, -3.);
    h.put(1, -6., 0.9, -5.);
    h.settle();
    assert!(walks_up(&mut h, 7), "the pass came back with the name");
    // Not in the save (nor is the lock).
    let saved = serde_json::to_value(h.r.saved()).unwrap();
    assert!(!saved.to_string().contains("stage_pass") && !saved.to_string().contains("passes"));
    let back = Room::restore(serde_json::from_value(saved).unwrap(), h.r.map.clone(), 2).unwrap();
    assert!(back.host_hall.passes.is_empty());
    // A kick takes it.
    h.r.quest_command(1, serde_json::from_value(json!({"do":"remove","actor":3})).unwrap()).unwrap();
    assert_eq!(h.r.host_hall.passes, vec!["p2".to_string()]);
    // The evening's reset takes the rest (the lock stays) and sets the passed one down.
    assert!(h.on_stage(7));
    h.r.quest_command(1, serde_json::from_value(json!({"do":"reset"})).unwrap()).unwrap();
    assert!(h.r.host_hall.passes.is_empty() && h.r.host_hall.locked);
    assert!(!h.on_stage(7), "after the reset off the locked stage: {:?}", h.at(7));
}

#[test]
fn a_host_demoted_with_a_pass_stays_up_and_an_old_snapshot_reader_sees_the_same_keys() {
    let mut h = Hall::new();
    h.join(2, StageRole::Guest);
    h.put(2, 1.0, 1.4, 5.5);
    h.settle();
    pass(&mut h, 1, json!({"actor": 2, "on": true})).unwrap();
    h.r.set_role(2, StageRole::Dj).unwrap();
    h.lock(true);
    h.r.set_role(2, StageRole::Guest).unwrap();
    h.tick(&[]);
    assert!(h.on_stage(2), "a pass given before still counts after the role goes");
    let s = h.r.snapshot();
    for key in ["hush", "host_hush", "stage_locked", "stage_roles"] {
        assert!(s["host_hall"].get(key).is_some(), "{key}");
    }
}
