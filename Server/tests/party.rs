//! Exercise the actual quest wire, movement and sight checks on the shipped estate.
use red_native_world::world::{Action, Input, Map, Room, StageRole};
use serde_json::{Value, json};
use std::sync::Arc;

const HOST: i32 = 99;

fn room(n: i32) -> Room {
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let mut r = Room::new("party".into(), Arc::new(map), 71).unwrap();
    r.open = true;
    for actor in 1..=n {
        r.join(actor, format!("guest{actor}")).unwrap();
    }
    r.join(HOST, "host".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    assert_eq!(r.quest_defs()["party"], true);
    r
}

fn ask(r: &mut Room, actor: i32, command: Value) -> Result<(), String> {
    let action: Action = serde_json::from_value(json!({"action":"quest","command":command})).unwrap();
    r.action(actor, action)
}

fn game(r: &Room) -> Value {
    r.snapshot()["quest"]["party"].clone()
}

fn pos(r: &Room, id: i32) -> [f32; 3] {
    let s = r.snapshot();
    let player = s["players"].as_array().unwrap().iter().find(|p| p["actor"] == id).unwrap();
    serde_json::from_value(player["position"].clone()).unwrap()
}

fn next_phase(r: &mut Room) {
    r.tick = game(r)["until"].as_u64().unwrap() - 1;
    r.step();
}

fn trio(r: &mut Room, mode: &str) -> (i32, i32, i32) {
    ask(r, HOST, json!({"do":"party_open","mode":mode,"seconds":0})).unwrap();
    ask(r, HOST, json!({"do":"party_start","actors":[1,2,3]})).unwrap();
    let chaser = game(r)["chasers"][0].as_i64().unwrap() as i32;
    (chaser, chaser % 3 + 1, (chaser + 1) % 3 + 1)
}

#[test]
fn host_can_edit_signup_without_disturbing_other_guests() {
    let mut r = room(4);
    let open = json!({"do":"party_open","mode":"tag","seconds":60});
    assert_eq!(ask(&mut r, 1, open.clone()).unwrap_err(), "host_required");
    ask(&mut r, HOST, open).unwrap();
    ask(&mut r, 1, json!({"do":"party_join","join":true})).unwrap();
    ask(&mut r, 4, json!({"do":"party_join","join":true})).unwrap();
    ask(&mut r, 4, json!({"do":"party_join","join":false})).unwrap();
    assert_eq!(game(&r)["players"], json!([1]));
    let old = pos(&r, 1);
    assert!(ask(&mut r, HOST, json!({"do":"party_start","actors":[1,2,HOST]})).is_err());
    assert_eq!(pos(&r, 1), old);
    let spectator = pos(&r, 4);
    ask(&mut r, HOST, json!({"do":"party_start","actors":[1,2,3]})).unwrap();
    assert_eq!(pos(&r, 4), spectator);
    assert!(ask(&mut r, HOST, json!({"do":"hunt","count":1})).is_err());
    assert!(r.action(2, Action::Board { berth: 0 }).is_err());
    assert!(ask(&mut r, 1, json!({"do":"party_stop"})).is_err());
    ask(&mut r, HOST, json!({"do":"party_stop"})).unwrap();
    assert!(game(&r).is_null());
    ask(&mut r, HOST, json!({"do":"hunt","count":1})).unwrap();
    assert_eq!(
        ask(&mut r, HOST, json!({"do":"party_open","mode":"hide","seconds":240})).unwrap_err(),
        "hunt_running"
    );
}

#[test]
fn hide_checks_aim_range_and_the_hall_wall_then_books_a_single_sweep() {
    let mut r = room(3);
    let (seeker, a, b) = trio(&mut r, "hide");
    let catch = json!({"do":"party_catch","target":a});
    let start = pos(&r, seeker);
    for seq in 1..=12 {
        r.input(
            seeker,
            Input {
                seq,
                direction: [1., 0.],
                jump: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
    }
    assert!((pos(&r, seeker)[0] - start[0]).abs() < 0.01);
    assert!(ask(&mut r, seeker, catch.clone()).is_err());
    next_phase(&mut r);
    assert_eq!(game(&r)["phase"], "play");
    // The glass wall cuts across x = 7.43. No heading can catch through it.
    r.set_down(seeker, [6.5, 1.2, -71.]);
    r.set_down(a, [8.5, 1.2, -71.]);
    r.input(
        seeker,
        Input {
            seq: 13,
            yaw: 90.,
            ..Default::default()
        },
    )
    .unwrap();
    assert_eq!(ask(&mut r, seeker, catch.clone()).unwrap_err(), "party_miss");
    r.set_down(seeker, [0., 1.2, -71.]);
    r.set_down(a, [-2., 1.2, -71.]);
    r.input(
        seeker,
        Input {
            seq: 14,
            yaw: 90.,
            ..Default::default()
        },
    )
    .unwrap();
    assert!(ask(&mut r, seeker, catch.clone()).is_err());
    r.set_down(a, [4.5, 1.2, -71.]);
    assert!(ask(&mut r, seeker, catch.clone()).is_err());
    r.set_down(a, [2., 1.2, -71.]);
    ask(&mut r, seeker, catch).unwrap();
    assert_eq!(game(&r)["chasers"], json!([seeker, a]));
    r.set_down(b, [3.5, 1.2, -71.]);
    r.input(
        a,
        Input {
            seq: 1,
            yaw: 90.,
            ..Default::default()
        },
    )
    .unwrap();
    ask(&mut r, a, json!({"do":"party_catch","target":b})).unwrap();
    r.step();
    assert_eq!(game(&r)["winners"], json!([seeker]));
    let s = r.snapshot();
    let ledger = s["ledger"]["tail"].as_array().unwrap();
    assert_eq!(ledger.len(), 1);
    assert_eq!((ledger[0][3].clone(), ledger[0][6].clone()), (json!(seeker), json!(5)));
    assert_eq!(ledger[0][8], "party");
    assert_eq!(ledger[0][9], "hide");
    for line in s["quest"]["scores"].as_array().unwrap() {
        assert_eq!(line["rooms"], 0);
        assert_eq!(line["finds"], 0);
    }
}

#[test]
fn classic_transfers_at_the_pond_and_keeps_the_rounds_separate() {
    let mut r = room(3);
    let (it, other, _) = trio(&mut r, "tag");
    next_phase(&mut r);
    r.set_down(it, [2., 0.6, -117.8]);
    r.set_down(other, [2.8, 0.6, -117.8]);
    r.step();
    assert_eq!(game(&r)["chasers"], json!([other]));
    r.step();
    assert_eq!(game(&r)["immune"], json!([it]));
    next_phase(&mut r);
    assert_eq!(game(&r)["round"], 2);
    assert_eq!(game(&r)["loser"], other);
    for _ in 0..4 {
        next_phase(&mut r);
    }
    assert_eq!(game(&r)["phase"], "over");
    assert_eq!(r.snapshot()["ledger"]["tail"].as_array().unwrap().len(), 6);
}

#[test]
fn touching_a_frozen_runner_restores_movement_and_grants_protection() {
    let mut r = room(3);
    let (it, a, b) = trio(&mut r, "freeze");
    next_phase(&mut r);
    r.set_down(it, [2., 0.6, -117.8]);
    r.set_down(a, [2.8, 0.6, -117.8]);
    r.step();
    assert_eq!(game(&r)["frozen"], json!([a]));
    r.set_down(it, [7., 0.6, -117.8]);
    let ice = pos(&r, a);
    for seq in 1..=55 {
        r.input(
            a,
            Input {
                seq,
                direction: [1., 0.],
                sprint: true,
                jump: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
    }
    assert!((pos(&r, a)[0] - ice[0]).abs() < 0.01);
    r.set_down(b, [2., 0.6, -117.8]);
    r.step();
    assert_eq!(game(&r)["frozen"], json!([]));
    assert_eq!(game(&r)["immune"], json!([a]));
    for seq in 56..=80 {
        r.input(
            a,
            Input {
                seq,
                direction: [1., 0.],
                sprint: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
    }
    assert!(pos(&r, a)[0] > ice[0] + 0.25);
    ask(&mut r, HOST, json!({"do":"reset"})).unwrap();
    assert!(game(&r).is_null());
}

#[test]
fn a_reused_actor_number_cannot_inherit_the_star_or_signup() {
    let mut r = room(3);
    let (it, a, b) = trio(&mut r, "tag");
    r.leave(it).unwrap();
    r.join(it, "newcomer".into()).unwrap();
    let state = game(&r);
    assert_eq!(state["players"].as_array().unwrap().len(), 2);
    assert!(state["chasers"][0] == a || state["chasers"][0] == b);
    r.leave(a).unwrap();
    assert!(game(&r).is_null());
    ask(&mut r, HOST, json!({"do":"party_open","mode":"hide","seconds":240})).unwrap();
    ask(&mut r, b, json!({"do":"party_join","join":true})).unwrap();
    r.leave(HOST).unwrap();
    assert!(game(&r).is_null());
}

#[test]
fn signup_needs_a_host_but_can_survive_a_handoff() {
    let mut r = room(4);
    ask(&mut r, HOST, json!({"do":"party_open","mode":"tag","seconds":30})).unwrap();
    ask(&mut r, 1, json!({"do":"party_join","join":true})).unwrap();
    r.set_role(4, StageRole::Host).unwrap();
    r.set_role(HOST, StageRole::Guest).unwrap();
    r.step();
    assert_eq!(game(&r)["players"], json!([1]));
    r.set_role(4, StageRole::Guest).unwrap();
    r.step();
    assert!(game(&r).is_null());
}

#[test]
fn departed_players_do_not_leave_result_badges_on_reused_connections() {
    let mut r = room(4);
    ask(&mut r, HOST, json!({"do":"party_open","mode":"tag","seconds":30})).unwrap();
    ask(&mut r, HOST, json!({"do":"party_start","actors":[1,2,3,4]})).unwrap();
    next_phase(&mut r);
    next_phase(&mut r);
    let intermission = game(&r);
    assert_eq!(intermission["phase"], "break");
    let loser = intermission["loser"].as_i64().unwrap() as i32;
    let winner = intermission["winners"][0].as_i64().unwrap() as i32;
    for actor in [loser, winner] {
        r.leave(actor).unwrap();
        r.join(actor, format!("new{actor}")).unwrap();
    }
    let state = game(&r);
    assert_eq!(state["loser"], 0);
    assert_eq!(state["winners"], state["players"]);
    assert_eq!(state["players"].as_array().unwrap().len(), 2);
    for _ in 0..4 {
        next_phase(&mut r);
    }
    let result = game(&r);
    assert_eq!(result["phase"], "over");
    let champion = result["winners"][0].as_i64().unwrap() as i32;
    r.leave(champion).unwrap();
    r.join(champion, "new_champion".into()).unwrap();
    let updated = game(&r);
    assert_eq!(updated["phase"], "over");
    for field in ["players", "chasers", "winners"] {
        assert!(!updated[field].as_array().unwrap().contains(&json!(champion)));
    }
    assert_ne!(updated["loser"], champion);
}

#[test]
fn a_reused_connection_does_not_take_a_departed_teammates_party_points() {
    let mut r = room(3);
    let (_, winner, _) = trio(&mut r, "tag");
    ask(&mut r, HOST, json!({"do":"assign","actor":winner,"team":2})).unwrap();
    next_phase(&mut r);
    next_phase(&mut r);
    ask(&mut r, HOST, json!({"do":"party_stop"})).unwrap();
    r.leave(winner).unwrap();
    r.join(winner, "newcomer".into()).unwrap();

    let points = |r: &Room, name: &str| {
        let state = r.snapshot();
        let scores = state["quest"]["scores"].as_array().unwrap();
        let score = scores.iter().find(|s| s["name"] == name).unwrap();
        (score["points"].as_i64().unwrap(), score["here"].as_bool().unwrap())
    };
    let guest = format!("guest{winner}");
    assert_eq!(points(&r, "newcomer"), (0, true));
    assert_eq!(points(&r, &guest), (2, false));
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut restored = Room::restore(r.saved(), map, 72).unwrap();
    for world in [&mut r, &mut restored] {
        world.join(11, guest.clone()).unwrap();
        assert_eq!(points(world, &guest), (2, true));
        assert_eq!(world.snapshot()["quest"]["teams"][0]["members"], json!([11]));
        assert!(game(world).is_null());
    }
    assert_eq!(r.snapshot()["ledger"]["tail"].as_array().unwrap().len(), 2);
}

#[test]
fn thirty_players_can_start_without_an_automatic_freeze_or_a_boundary_escape() {
    let mut r = room(30);
    let actors: Vec<_> = (1..=30).collect();
    ask(&mut r, HOST, json!({"do":"party_open","mode":"freeze","seconds":120})).unwrap();
    ask(&mut r, HOST, json!({"do":"party_start","actors":actors})).unwrap();
    for _ in 0..red_native_world::ticks(3.) {
        r.step();
    }
    let state = game(&r);
    assert_eq!(state["chasers"].as_array().unwrap().len(), 4);
    assert_eq!(state["frozen"], json!([]));
    let spectator = pos(&r, HOST);
    r.set_down(1, [14., 1., -117.8]);
    r.step();
    assert!(pos(&r, 1)[0] <= 13.);
    assert!((pos(&r, HOST)[0] - spectator[0]).abs() < 0.01);
    assert!(pos(&r, HOST)[2] > -100.);
}

#[test]
fn quick_turn_catches_use_the_camera_even_while_the_motor_replays_older_steps() {
    let mut r = room(3);
    let (seeker, a, b) = trio(&mut r, "hide");
    next_phase(&mut r);
    r.set_down(seeker, [0., 1.2, -71.]);
    r.set_down(a, [2., 1.2, -71.]);
    r.set_down(b, [-2., 1.2, -71.]);
    // The movement queue is still facing left. The latest camera sample faces right.
    let input = serde_json::from_value(json!({
        "seq": 1, "direction": [0,0], "yaw": 90,
        "cmds": {"first": 1, "runs": [[0,0,-90,0,0,3], [0,0,90,0,0,1]]}
    })).unwrap();
    r.input(seeker, input).unwrap();
    r.step();
    assert_eq!(ask(&mut r, seeker, json!({"do":"party_catch","target":b})).unwrap_err(), "party_miss");
    ask(&mut r, seeker, json!({"do":"party_catch","target":a})).unwrap();
}
