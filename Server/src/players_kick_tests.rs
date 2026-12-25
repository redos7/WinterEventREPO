//! (2.30) Ping publication and the host's kick (players_kick.rs).
use super::*;

fn room() -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("players".into(), map, 1).unwrap();
    r.open = true;
    r.join(1, "Host".into()).unwrap();
    r.set_role(1, StageRole::Host).unwrap();
    r.join(2, "Guest Two".into()).unwrap();
    r.join(3, "Third".into()).unwrap();
    r
}
fn cmd(v: Value) -> QuestCommand {
    serde_json::from_value(v).unwrap()
}
fn quest(r: &mut Room, actor: i32, v: Value) -> Result<()> {
    r.action(actor, Action::Quest { command: cmd(v) })
}
fn row(r: &Room, actor: i32) -> Value {
    r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).cloned().unwrap()
}
fn run(r: &mut Room, seconds: f64) {
    for _ in 0..crate::ticks(seconds) {
        r.step();
    }
}

#[test]
fn the_world_announces_ping_and_kick() {
    let r = room();
    let implemented = r.snapshot()["implemented"].clone();
    assert!(implemented.as_array().unwrap().contains(&json!("ping")) && implemented.as_array().unwrap().contains(&json!("kick")));
}

#[test]
fn only_a_host_may_kick_and_never_themself_or_another_host() {
    let mut r = room();
    assert_eq!(KICK_ALLOWED, [StageRole::Host]);
    for role in [StageRole::Guest, StageRole::Dj, StageRole::Operator] {
        if role != StageRole::Guest {
            r.set_role(3, role).unwrap();
        }
        assert_eq!(quest(&mut r, 3, json!({"do":"remove","actor":2})), Err("host_required".into()), "{role:?} may not kick");
        assert_eq!(r.kick(3, 2, ""), Err("host_required".into()));
        assert!(!r.players[&2].removed);
    }
    r.set_role(3, StageRole::Guest).unwrap();
    assert_eq!(quest(&mut r, 1, json!({"do":"remove","actor":1})), Err("invalid_target".into()), "not the host themself");
    r.join(4, "Second host".into()).unwrap();
    r.set_role(4, StageRole::Host).unwrap();
    assert_eq!(quest(&mut r, 1, json!({"do":"remove","actor":4})), Err("cannot_remove_host".into()));
    assert!(!r.players[&4].removed && !r.players[&1].removed);
    assert_eq!(quest(&mut r, 1, json!({"do":"remove","actor":99})), Err("not_joined".into()));
}

#[test]
fn a_kick_marks_the_row_with_the_reason_and_stops_input_and_actions() {
    let mut r = room();
    quest(&mut r, 1, json!({"do":"remove","actor":2,"reason":"  shouting\u{7}  into the mic  "})).unwrap();
    let p = row(&r, 2);
    assert_eq!(p["removed"], true);
    assert_eq!(p["removed_reason"], "shouting  into the mic", "control characters dropped, trimmed");
    assert!(row(&r, 3).get("removed_reason").is_none(), "only on the removed row");
    assert_eq!(quest(&mut r, 2, json!({"do":"ping","ms":40,"mod":WORLD_MOD.as_str()})), Err("removed".into()), "no actions while the adapter closes");
    let long = "x".repeat(300);
    quest(&mut r, 1, json!({"do":"remove","actor":3,"reason":long})).unwrap();
    assert_eq!(r.players[&3].removed_reason.chars().count(), KICK_REASON_MAX);
}

#[test]
fn a_kicked_name_is_blocked_for_five_minutes_then_welcome_and_a_restart_forgets() {
    let mut r = room();
    quest(&mut r, 1, json!({"do":"remove","actor":2})).unwrap();
    r.leave(2).unwrap();
    let refused = r.join(7, "guest two".into()).unwrap_err();
    assert_eq!(refused, "removed_recently:5", "same name (case aside), new actor: refused with minutes left");
    r.join(8, "Third Guest".into()).unwrap();
    run(&mut r, 241.);
    assert_eq!(r.join(7, "Guest Two".into()), Err("removed_recently:1".into()));
    run(&mut r, 60.);
    r.join(7, "Guest Two".into()).unwrap();
    // Not checkpointed: a world made from the save knows nothing of the block.
    quest(&mut r, 1, json!({"do":"remove","actor":7})).unwrap();
    r.leave(7).unwrap();
    let saved = serde_json::to_value(r.saved()).unwrap();
    assert!(!saved.to_string().contains("removed_recently") && saved.get("kicked").is_none());
    let mut fresh = Room::new("players".into(), r.map.clone(), 2).unwrap();
    fresh.open = true;
    fresh.join(7, "Guest Two".into()).unwrap();
}

#[test]
fn an_old_client_hello_and_old_remove_still_work() {
    // The 2.29.0 client: joins, sends no ping, removes without a reason.
    let mut r = room();
    assert!(row(&r, 2)["ping"].is_null(), "no ping until the client reports one");
    quest(&mut r, 1, json!({"do":"remove","actor":3})).unwrap();
    assert_eq!(row(&r, 3)["removed_reason"], "");
    assert!(serde_json::from_value::<QuestCommand>(json!({"do":"remove","actor":3,"why":"x"})).is_err(), "unknown fields still refused");
}

#[test]
fn ping_is_published_smoothed_rate_limited_and_not_a_revision() {
    let mut r = room();
    let rev = r.revision;
    quest(&mut r, 3, json!({"do":"ping","ms":90,"mod":WORLD_MOD.as_str()})).unwrap();
    assert_eq!(row(&r, 3)["ping"], 90, "a guest reports their own; first report as is");
    assert_eq!(r.revision, rev, "a ping is not a world revision");
    quest(&mut r, 3, json!({"do":"ping","ms":900,"mod":WORLD_MOD.as_str()})).unwrap();
    assert_eq!(row(&r, 3)["ping"], 90, "a second report within 2 s is dropped quietly");
    run(&mut r, 2.1);
    quest(&mut r, 3, json!({"do":"ping","ms":390,"mod":WORLD_MOD.as_str()})).unwrap();
    assert_eq!(row(&r, 3)["ping"], 190, "a third of the way to the new report");
    run(&mut r, 2.1);
    quest(&mut r, 3, json!({"do":"ping","ms":4_000_000,"mod":WORLD_MOD.as_str()})).unwrap();
    assert!(row(&r, 3)["ping"].as_u64().unwrap() <= 9999, "clamped");
    assert!(row(&r, 2)["ping"].is_null(), "others untouched");
}
