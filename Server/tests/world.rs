use red_native_world::{
    HUMAN_LIMIT,
    engine::{Engine, Request},
    world::{Input, Map, Room},
};
use std::sync::Arc;
fn map() -> Map {
    Map::read(include_bytes!("../data/cabaret.json")).unwrap()
}
fn room() -> Room {
    let mut r = Room::new("native-test".into(), Arc::new(map()), 1).unwrap();
    r.open = true;
    r
}
#[test]
fn exactly_the_limit_of_humans_no_server_entity() {
    let mut r = room();
    for actor in 1..=HUMAN_LIMIT as i32 {
        r.join(actor, format!("test-{actor}")).unwrap();
    }
    assert_eq!(r.len(), HUMAN_LIMIT);
    assert_eq!(r.join(HUMAN_LIMIT as i32 + 1, "full".into()).unwrap_err(), "room_full");
    let s = r.snapshot();
    assert_eq!(s["players"].as_array().unwrap().len(), HUMAN_LIMIT);
    assert_eq!(s["capacity"], HUMAN_LIMIT);
    // Everybody arrived somewhere of their own: the hall's anchors, then the courtyard's.
    let at: Vec<[f64; 3]> = s["players"].as_array().unwrap().iter().map(|p| serde_json::from_value(p["position"].clone()).unwrap()).collect();
    for (i, a) in at.iter().enumerate() {
        for b in &at[i + 1..] {
            assert!((a[0] - b[0]).hypot(a[2] - b[2]) > 0.69, "two guests arrived on one spot: {a:?} {b:?}");
        }
    }
    assert_eq!(s["authority"], "native_server");
    assert!(
        s["players"]
            .as_array()
            .unwrap()
            .iter()
            .all(|p| p["actor"].as_i64().unwrap() > 0)
    );
}
#[test]
fn closed_is_closed_and_actors_are_valid() {
    let mut r = room();
    r.open = false;
    assert_eq!(r.join(1, "x".into()).unwrap_err(), "room_closed");
    r.open = true;
    assert_eq!(r.join(0, "server".into()).unwrap_err(), "invalid_actor");
    assert_eq!(r.join(-1, "server".into()).unwrap_err(), "invalid_actor");
}
#[test]
fn no_promotion_and_empty_world_keeps_state() {
    let mut r = room();
    r.join(1, "first".into()).unwrap();
    r.join(2, "second".into()).unwrap();
    for _ in 0..20 {
        r.step();
    }
    r.leave(1).unwrap();
    assert_eq!(r.snapshot()["authority"], "native_server");
    r.leave(2).unwrap();
    let tick = r.tick;
    for _ in 0..30 {
        r.step();
    }
    assert_eq!(r.tick, tick);
    assert_eq!(r.snapshot()["paused_empty"], true);
    r.join(3, "late".into()).unwrap();
    assert_eq!(r.tick, tick);
    assert_eq!(r.snapshot()["players"][0]["actor"], 3);
}
#[test]
fn stale_and_invalid_input_rejected() {
    let mut r = room();
    r.join(1, "test".into()).unwrap();
    let mut input = Input {
        seq: 1,
        direction: [1., 0.],
        yaw: 0.,
        jump: false,
        ..Default::default()
    };
    r.input(1, input.clone()).unwrap();
    assert_eq!(r.input(1, input.clone()).unwrap_err(), "stale_input");
    input.seq = 2;
    input.direction = [2., 0.];
    assert_eq!(r.input(1, input.clone()).unwrap_err(), "invalid_input");
    input.direction = [f32::NAN, 0.];
    assert_eq!(r.input(1, input).unwrap_err(), "invalid_input");
}
#[test]
fn actual_map_wall_prevents_tunneling() {
    let mut r = room();
    r.join(1, "walker".into()).unwrap();
    for seq in 1..=600 {
        r.input(
            1,
            Input {
                seq,
                direction: [1., 0.],
                yaw: 0.,
                jump: false,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
    }
    let p = &r.snapshot()["players"][0]["position"];
    let x = p[0].as_f64().unwrap();
    let y = p[1].as_f64().unwrap();
    assert!(x < 7.15, "walked through actual side wall: {x}");
    assert!(y > 0.6 && y < 2., "bad ground collision: {y}");
}
#[test]
fn released_input_expires() {
    let mut r = room();
    r.join(1, "walker".into()).unwrap();
    r.input(
        1,
        Input {
            seq: 1,
            direction: [1., 0.],
            yaw: 0.,
            jump: false,
            ..Default::default()
        },
    )
    .unwrap();
    for _ in 0..40 {
        r.step();
    }
    assert!(
        r.snapshot()["players"][0]["velocity"][0]
            .as_f64()
            .unwrap()
            .abs()
            < 0.01
    );
}
#[test]
fn protocol_and_privileged_payload_validation() {
    let mut e = Engine::new(map());
    let req: Request = serde_json::from_value(
        serde_json::json!({"v":999,"id":7,"command":{"op":"create","room":"bad"}}),
    )
    .unwrap();
    assert_eq!(e.handle(req)["error"], "protocol_mismatch");
    assert!(e.rooms.is_empty());
    // A privileged extra field is refused, and refused under the caller's id:
    // an anonymous id-0 reply makes the transport drop every room.
    let line = br#"{"v":1,"id":8,"command":{"op":"join","room":"x","actor":1,"name":"x","master":true}}"#;
    let reply: serde_json::Value = serde_json::from_slice(&e.reply(line, 65536)).unwrap();
    assert_eq!(reply, serde_json::json!({"v":1,"id":8,"ok":false,"error":"invalid_request"}));
    assert!(e.rooms.is_empty());
}
#[test]
fn restored_world_has_no_phantom_connections() {
    let mut r = room();
    r.join(1, "old".into()).unwrap();
    r.step();
    let tick = r.tick;
    let restored = Room::restore(r.saved(), Arc::new(map()), 2).unwrap();
    assert_eq!(restored.len(), 0);
    assert_eq!(restored.tick, tick);
    assert_eq!(restored.epoch, 2);
    assert_eq!(
        restored.snapshot()["seats"]
            .as_array()
            .unwrap()
            .iter()
            .filter(|v| v.as_i64().unwrap() != 0)
            .count(),
        0
    );
}

#[test]
fn christmas_wardrobe_is_bounded_per_real_human() {
    use red_native_world::world::Action;
    let mut r = room();
    r.join(1, "first".into()).unwrap();
    r.join(2, "second".into()).unwrap();
    for preset in 0..=10 {
        r.action(1, Action::Costume { preset }).unwrap();
        assert_eq!(r.snapshot()["players"][0]["costume"], preset);
        assert_eq!(r.snapshot()["players"][1]["costume"], 0);
    }
    assert_eq!(
        r.action(1, Action::Costume { preset: 11 }).unwrap_err(),
        "invalid_costume"
    );
    assert_eq!(
        r.action(3, Action::Costume { preset: 1 }).unwrap_err(),
        "not_joined"
    );
    r.leave(1).unwrap();
    r.join(3, "later".into()).unwrap();
    assert_eq!(r.snapshot()["players"][1]["costume"], 0);
}

#[test]
fn expression_state_is_bounded_owned_and_visible_to_late_joiners() {
    use red_native_world::world::Action;
    let mut r=room();r.join(1,"first".into()).unwrap();
    let mut weights=[0u8;32];weights[3]=100;
    let rev=r.revision;r.action(1,Action::Expression{weights}).unwrap();
    assert!(r.revision>rev);let rev=r.revision;
    r.action(1,Action::Expression{weights}).unwrap();assert_eq!(r.revision,rev);
    r.join(2,"late".into()).unwrap();
    assert_eq!(r.snapshot()["players"][0]["expressions"][3],100);
    assert_eq!(r.snapshot()["players"][1]["expressions"][3],0);
    weights[3]=101;assert_eq!(r.action(1,Action::Expression{weights}).unwrap_err(),"invalid_expression");
    assert_eq!(r.snapshot()["players"][0]["expressions"][3],100);
    assert!(r.action(99,Action::Expression{weights:[0;32]}).is_err());
    r.action(1,Action::Expression{weights:[0;32]}).unwrap();assert_eq!(r.snapshot()["players"][0]["expressions"][3],0);
    r.leave(1).unwrap();r.join(3,"replacement".into()).unwrap();assert_eq!(r.snapshot()["players"][1]["expressions"][3],0);
    assert!(serde_json::from_value::<Action>(serde_json::json!({"action":"expression","weights":[100]})).is_err());
}

#[test]
fn shared_drinks_have_exclusive_owner_and_visible_sips() {
    use red_native_world::world::Action;
    let mut m=map();
    // Distinct, non-overlapping capsules, all within reach of the same drink.
    for i in 0..3 {m.arrivals[i]=[m.drinks[0][0]+i as f32*0.8,m.drinks[0][1]+1.,m.drinks[0][2]];}
    let mut r=Room::new("drinks".into(),Arc::new(m),1).unwrap();r.open=true;
    r.join(1,"first".into()).unwrap();r.join(2,"second".into()).unwrap();
    r.action(1,Action::DrinkTake{drink:0}).unwrap();
    assert_eq!(r.action(2,Action::DrinkTake{drink:0}).unwrap_err(),"drink_occupied");
    assert_eq!(r.action(2,Action::DrinkSip{drink:0}).unwrap_err(),"not_drink_owner");
    assert_eq!(r.action(2,Action::DrinkReturn{drink:0}).unwrap_err(),"not_drink_owner");
    r.action(1,Action::DrinkSip{drink:0}).unwrap();
    r.join(3,"late".into()).unwrap();
    let s=r.snapshot();assert_eq!(s["drinks"][0]["owner"],1);assert_eq!(s["drinks"][0]["sips"],2);assert_eq!(s["drinks"][0]["serial"],1);
    assert_eq!(r.action(1,Action::DrinkSip{drink:0}).unwrap_err(),"drink_cooldown");
    // Advance canonical clock without moving players away from the shared table.
    r.tick+=60;r.action(1,Action::DrinkSip{drink:0}).unwrap();
    r.tick+=60;r.action(1,Action::DrinkSip{drink:0}).unwrap();
    r.tick+=60;assert_eq!(r.action(1,Action::DrinkSip{drink:0}).unwrap_err(),"drink_empty");
    r.action(1,Action::DrinkReturn{drink:0}).unwrap();
    assert_eq!(r.snapshot()["drinks"][0]["owner"],0);assert_eq!(r.snapshot()["drinks"][0]["sips"],3);
    r.action(2,Action::DrinkTake{drink:0}).unwrap();r.leave(2).unwrap();
    assert_eq!(r.snapshot()["drinks"][0]["owner"],0);
}
#[test]
fn drinks_reject_remote_and_invalid_actions() {
    use red_native_world::world::Action;
    let mut m=map();m.arrivals[0]=[100.,2.,100.];
    let mut r=Room::new("reach".into(),Arc::new(m),1).unwrap();r.open=true;r.join(1,"far".into()).unwrap();
    assert_eq!(r.action(1,Action::DrinkTake{drink:0}).unwrap_err(),"out_of_reach");
    assert_eq!(r.action(1,Action::DrinkTake{drink:30}).unwrap_err(),"invalid_drink");
    assert_eq!(r.action(1,Action::DrinkSip{drink:30}).unwrap_err(),"invalid_drink");
    assert_eq!(r.action(1,Action::DrinkReturn{drink:30}).unwrap_err(),"invalid_drink");
    assert_eq!(r.action(8,Action::DrinkTake{drink:0}).unwrap_err(),"not_joined");
}
