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
    for _ in 0..red_native_world::ticks(20. / 30.) {
        r.step();
    }
    r.leave(1).unwrap();
    assert_eq!(r.snapshot()["authority"], "native_server");
    r.leave(2).unwrap();
    let tick = r.tick;
    for _ in 0..red_native_world::ticks(1.) {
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
    for _ in 0..red_native_world::ticks(40. / 30.) {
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
    let reply: serde_json::Value = serde_json::from_slice(&e.reply(line, 524288)).unwrap();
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
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&serde_json::json!("grinch")));
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&serde_json::json!("frost_pair")));
    for preset in (0..=10).chain(29..=43).chain(45..=49).chain(61..=63) {
        r.action(1, Action::Costume { preset }).unwrap();
        assert_eq!(r.snapshot()["players"][0]["costume"], preset);
        assert_eq!(r.snapshot()["players"][1]["costume"], 0);
    }
    // The last ones are the host's own suits (host_suits.rs) and the bartender's two (bar.rs).
    for preset in (11..=28).chain(54..=57).chain(64..=65) {
        assert_eq!(
            r.action(1, Action::Costume { preset }).unwrap_err(),
            "costume_role_required"
        );
    }
    for preset in std::iter::once(44).chain(50..=53).chain(58..=60).chain(66..=u8::MAX) {
        assert_eq!(r.action(1, Action::Costume { preset }).unwrap_err(), "invalid_costume");
    }
    assert_eq!(r.snapshot()["players"][0]["costume"], 63);
    assert_eq!(
        r.action(3, Action::Costume { preset: 1 }).unwrap_err(),
        "not_joined"
    );
    r.join(3, "later".into()).unwrap();
    let late = r.snapshot();
    assert_eq!(late["players"][0]["costume"], 63);
    assert_eq!(late["players"][2]["costume"], 0);
    r.leave(1).unwrap();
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

// The drinks are props now, and their tests stand beside them (src/drinks.rs).
/// A player's avatar colours (2.18): kept as said, passed on in the snapshot, nonsense refused, a repeat no change.
#[test]
fn avatar_colours_are_kept_and_passed_on() {
    use red_native_world::world::Action;
    let mut r = room();
    r.join(1, "a".into()).unwrap();
    r.join(2, "b".into()).unwrap();
    let colours = |r: &Room, actor: i64| r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap()["colors"].clone();
    assert_eq!(colours(&r, 1), "", "nothing said yet");
    let whole: String = (0..33).map(|i| format!("{:02x}", (i * 7) % 40)).collect();
    r.action(1, Action::Colors { colors: whole.to_ascii_uppercase() }).unwrap();
    r.action(2, Action::Colors { colors: "0c".into() }).unwrap();
    assert_eq!(colours(&r, 1), whole.as_str(), "kept as said (hex digits in small letters)");
    assert_eq!(colours(&r, 2), "0c", "two digits for the whole avatar");
    let revision = r.snapshot()["revision"].clone();
    r.action(2, Action::Colors { colors: "0C".into() }).unwrap();
    assert_eq!(r.snapshot()["revision"], revision, "the same colours again change nothing");
    for bad in ["", "0", "0g", "zz", &"00".repeat(49), "0c 0d"] {
        assert_eq!(r.action(1, Action::Colors { colors: bad.into() }).unwrap_err(), "invalid_colors", "{bad:?}");
    }
    assert_eq!(colours(&r, 1), whole.as_str(), "a refused change leaves the colours");
    assert!(serde_json::from_value::<Action>(serde_json::json!({"action":"colors","colors":"0c","alpha":1})).is_err());
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&serde_json::json!("colors")), "the server says it takes colours");
}
