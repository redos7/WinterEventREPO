use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("wine".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    for a in 1..=guests { look(&mut r, a, 0., 0.); }
    r.step();
    r
}
fn look(r: &mut Room, a: i32, yaw: f32, pitch: f32) {
    let seq = r.players[&a].last_seq + 1;
    r.input(a, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
}
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }
fn bottle(r: &mut Room, a: i32) {
    let g = GOODS.iter().find(|g| g.kind == WINE).unwrap();
    let tick = r.tick;
    r.goods.bags.entry(a).or_default().hand = Some(Held { ware: Ware::new(g), id: 1, since: tick, busy: 0, born: tick, hold: 0, from: 0 });
}
fn ware(r: &mut Room, a: i32) -> Ware { r.goods.hand_mut(a).unwrap().ware.clone() }
/// The holder looks at a cup's opening (it stands before him on nothing: held fast by the test).
fn aim_at_cup(r: &mut Room, a: i32, cup: usize) {
    let eye = r.eye(&r.players[&a]);
    let kind = cup % 6;
    let at = eye + Vector::new(0., -0.55, 1.1);
    let body = &mut r.physics.bodies[r.props[r.drinks[cup].prop].body];
    body.set_position(Pose::from_translation(at - Vector::Y * (CUP_LIP[kind].0 - CUP_SHAPE[kind].0)), true);
    body.set_linvel(Vector::ZERO, true);
    body.set_angvel(Vector::ZERO, true);
    look(r, a, 0., 0.55f32.atan2(1.1).to_degrees());
}

#[test]
fn a_bottle_is_shaken_opened_and_fills_about_eight_glasses() {
    let mut r = room(1);
    bottle(&mut r, 1);
    assert_eq!(ware(&mut r, 1).uses, 24);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    let w = ware(&mut r, 1);
    assert_eq!((w.phase, w.uses), (WINE_OPEN, 24), "not shaken, nothing is lost with the cork");
    assert!(go(&mut r, 1, json!({"op":"use"})).is_err(), "open it is poured, not opened again");
    for _ in 0..crate::ticks(1.) { look(&mut r, 1, 0., 0.); r.step(); }
    // An empty flute (kind 4) is filled in some two and a quarter seconds.
    let mut glasses = 0;
    while ware(&mut r, 1).phase == WINE_OPEN && glasses < 12 {
        let cup = 4 + 6 * (glasses % 4);
        r.drinks[cup].lose(1.);
        aim_at_cup(&mut r, 1, cup);
        assert_eq!(r.wine_goes(1), WineGoes::Cup(cup));
        go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
        let from = r.tick;
        while r.drinks[cup].amount < 1. && r.tick < from + crate::ticks(4.) && ware(&mut r, 1).phase == WINE_OPEN { aim_at_cup(&mut r, 1, cup); r.step(); }
        let took = (r.tick - from) as f32 / TICK_HZ as f32;
        go(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
        if r.drinks[cup].amount >= 1. { assert!((1.8..2.8).contains(&took), "a glass took {took} s"); glasses += 1; }
        assert!(r.drinks[cup].mix.is_none_or(|m| m[4] > 0.99));
    }
    eprintln!("WINE {glasses} glasses");
    assert!((7..=9).contains(&glasses), "{glasses} glasses");
    let w = ware(&mut r, 1);
    assert_eq!((w.phase, w.uses), (WINE_EMPTY, 1), "an empty bottle stays an empty bottle");
    assert!(go(&mut r, 1, json!({"op":"hold","on":true})).is_err());
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert!(r.goods.hand(1).is_none() && r.goods.events.iter().any(|e| e.what == DID_OUT && e.kind == WINE), "set down it stands there");
}
#[test]
fn shaken_it_foams_and_calms_down() {
    let mut r = room(1);
    bottle(&mut r, 1);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    for _ in 0..crate::ticks(3.) { look(&mut r, 1, 0., 0.); r.step(); }
    go(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
    assert_eq!(ware(&mut r, 1).v, 100);
    let mut other = room(1);
    bottle(&mut other, 1);
    other.goods.hand_mut(1).unwrap().ware.v = 100;
    for _ in 0..crate::ticks(100.) { look(&mut other, 1, 0., 0.); other.step(); }
    go(&mut other, 1, json!({"op":"use"})).unwrap();
    assert_eq!(ware(&mut other, 1).uses, 24, "left alone it has calmed down");
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert_eq!(ware(&mut r, 1).uses, 19, "five thirds went as foam");
}
#[test]
fn it_goes_where_one_looks() {
    let mut r = room(2);
    bottle(&mut r, 1);
    look(&mut r, 1, 0., -40.);
    assert_eq!(r.wine_goes(1), WineGoes::Own);
    look(&mut r, 1, 0., 60.);
    assert_eq!(r.wine_goes(1), WineGoes::Down);
    let at = r.physics.bodies[r.players[&1].body].translation();
    r.physics.bodies[r.players[&2].body].set_translation(at + Vector::Z * 1.3, true);
    look(&mut r, 2, 180., 0.);
    look(&mut r, 1, 0., 4.);
    assert_eq!(r.wine_goes(1), WineGoes::Lips(2));
}
