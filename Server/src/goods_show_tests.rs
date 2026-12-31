use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("show".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }
fn wait(r: &mut Room, seconds: f64) { for _ in 0..(seconds * 4.) as u64 { r.tick += crate::ticks(0.25); r.tick -= r.tick % crate::ticks(0.25); r.goods_step(); } }
/// One of their own (bought): the host's gifts are three of a kind out at once (goods_tests.rs).
fn have(r: &mut Room, a: i32, kind: u8) { let tick = r.tick; r.goods.bags.entry(a).or_default().put(Ware::new(good(kind.into()).unwrap()), tick); go(r, a, json!({"op":"take","kind":kind})).unwrap(); wait(r, 0.5); }
/// On open snow, standing: the ground is found, not guessed.
fn outside(r: &mut Room, a: i32, x: f32, z: f32) -> Vector {
    let top = r.map.point([x, 6., z]);
    let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
    let (_, d) = r.physics.cast_ray(&Ray::new(top, Vector::NEG_Y), 14., true, fixed).expect("ground");
    let feet = top - Vector::Y * d;
    let (b, half) = (r.players[&a].body, r.players[&a].half());
    r.physics.bodies[b].set_translation(feet + Vector::Y * (half + 0.01), true);
    r.players.get_mut(&a).unwrap().grounded = true;
    feet
}
/// A place out of doors with room round it, the same the bonfire's tests use.
fn yard(r: &Room) -> (f32, f32) {
    for (x, z) in [(0., 26.), (6., 28.), (-8., 27.), (12., 30.), (-14., 30.), (0., 34.)] {
        let at = r.map.point([x, 1., z]);
        if !r.bonfire_covered(at, 1.) { return (x, z); }
    }
    panic!("no open yard");
}
fn outs(r: &Room, kind: u8) -> Vec<&GoodsEvent> { r.goods.events.iter().filter(|e| e.what == DID_OUT && e.kind == kind).collect() }

#[test]
fn a_lantern_fills_pulls_and_goes_only_under_the_open_sky() {
    let mut r = room(2);
    have(&mut r, 1, LANTERN);
    let hall = r.map.point([0., 0.9, 0.]);
    let b = r.players[&1].body;
    r.physics.bodies[b].set_translation(hall, true);
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "lantern_needs_sky");
    let (x, z) = yard(&r);
    let feet = outside(&mut r, 1, x, z);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, 2.);
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "goods_busy", "not before it pulls");
    wait(&mut r, 5.);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert!(r.goods.hand(1).is_none());
    let e = outs(&r, LANTERN)[0].clone();
    assert!((e.at - feet).length() < 1.2 && e.at.y > feet.y + 0.5, "{:?} over {feet:?}", e.at);
    assert!((6.5..9.).contains(&((e.v & 0xffff) as f64 / crate::ticks(1.) as f64)), "how long it had been filling");
    // Whoever comes later still sees it, until it has gone out.
    r.join(3, "late".into()).unwrap();
    assert_eq!(r.goods_told(true).as_array().unwrap().iter().filter(|e| e[1] == DID_OUT).count(), 1);
    wait(&mut r, LANTERN_ALOFT + 1.);
    assert!(outs(&r, LANTERN).is_empty());
}

#[test]
fn a_lantern_put_away_is_folded_and_as_good_as_new() {
    let mut r = room(1);
    have(&mut r, 1, LANTERN);
    let (x, z) = yard(&r);
    outside(&mut r, 1, x, z);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, 3.);
    go(&mut r, 1, json!({"op":"stow"})).unwrap();
    assert_eq!(r.goods.bags[&1].sealed, BTreeMap::from([(LANTERN, 1)]));
    assert!(r.goods.bags[&1].open.is_empty());
}

#[test]
fn sixty_lanterns_at_once_and_nobody_is_refused() {
    let mut r = room(60);
    let (x, z) = yard(&r);
    for a in 1..=60 { have(&mut r, a, LANTERN); outside(&mut r, a, x, z); go(&mut r, a, json!({"op":"use"})).unwrap(); }
    wait(&mut r, 7.);
    for a in 1..=60 { go(&mut r, a, json!({"op":"use"})).unwrap(); }
    assert_eq!(outs(&r, LANTERN).len(), 60);
    let seeds: std::collections::BTreeSet<u32> = outs(&r, LANTERN).iter().map(|e| e.v >> 16).collect();
    assert!(seeds.len() >= 59, "each goes its own way: {}", seeds.len());
    println!("sixty lanterns aloft are {} bytes", r.goods_told(true).to_string().len());
}

#[test]
fn a_fountain_is_set_down_lit_burns_and_is_gone() {
    let mut r = room(2);
    have(&mut r, 1, FOUNTAIN);
    let (x, z) = yard(&r);
    let feet = outside(&mut r, 1, x, z);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert!(r.goods.hand(1).is_none());
    let e = outs(&r, FOUNTAIN)[0].clone();
    assert!((0.8..2.).contains(&e.at.distance(feet)) && e.v & FOUNTAIN_LIT != 0 && e.way.y > 0.8, "{e:?}");
    wait(&mut r, FOUNTAIN_BURNS + 1.);
    assert!(outs(&r, FOUNTAIN).is_empty());
}

#[test]
fn one_set_down_unlit_waits_for_anybodys_match_and_lights_its_neighbour() {
    let mut r = room(3);
    let (x, z) = yard(&r);
    for a in [1, 2] { have(&mut r, a, FOUNTAIN); outside(&mut r, a, x, z); go(&mut r, a, json!({"op":"hold","on":true})).unwrap(); }
    assert_eq!(outs(&r, FOUNTAIN).iter().filter(|e| e.v & FOUNTAIN_LIT == 0).count(), 2);
    let gap = outs(&r, FOUNTAIN)[0].at.distance(outs(&r, FOUNTAIN)[1].at);
    assert!(gap >= 0.34, "not into one another: {gap}");
    wait(&mut r, 30.);
    assert_eq!(outs(&r, FOUNTAIN).len(), 2, "it waits");
    // A third guest, far off and then near.
    outside(&mut r, 3, x + 9., z);
    assert_eq!(go(&mut r, 3, json!({"op":"light"})).unwrap_err(), "out_of_reach");
    outside(&mut r, 3, x, z);
    go(&mut r, 3, json!({"op":"light"})).unwrap();
    assert_eq!(outs(&r, FOUNTAIN).iter().filter(|e| e.v & FOUNTAIN_LIT != 0).count(), 1);
    wait(&mut r, FOUNTAIN_FUSE + 2.);
    if gap < FOUNTAIN_CATCH { assert_eq!(outs(&r, FOUNTAIN).iter().filter(|e| e.v & FOUNTAIN_LIT != 0).count(), 2, "sparks light the next one, {gap} m off"); }
}

#[test]
fn a_fountain_nobody_lights_goes_home_and_a_save_keeps_it() {
    let mut r = room(1);
    have(&mut r, 1, FOUNTAIN);
    let (x, z) = yard(&r);
    outside(&mut r, 1, x, z);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    let saved = serde_json::to_value(r.goods_saved()).unwrap();
    assert_eq!(saved["bags"]["guest 1"]["sealed"][FOUNTAIN.to_string()], 1);
    wait(&mut r, FOUNTAIN_WAITS + 2.);
    assert!(outs(&r, FOUNTAIN).is_empty());
    assert_eq!(r.goods.bags[&1].sealed.get(&FOUNTAIN), Some(&1));
}

#[test]
fn whoever_goes_takes_an_unlit_fountain_along_but_a_burning_one_burns_on() {
    let mut r = room(2);
    let (x, z) = yard(&r);
    have(&mut r, 1, FOUNTAIN);
    outside(&mut r, 1, x, z);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    have(&mut r, 1, FOUNTAIN);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    r.goods_leave(1);
    assert_eq!(outs(&r, FOUNTAIN).iter().map(|e| e.v & FOUNTAIN_LIT).collect::<Vec<_>>(), [FOUNTAIN_LIT]);
    assert_eq!(r.goods.kept["guest 1"].sealed.get(&FOUNTAIN), Some(&1), "in the save of those who left");
    r.goods_rejoin(1);
    assert_eq!(r.goods.bags[&1].sealed.get(&FOUNTAIN), Some(&1));
}

#[test]
fn a_gifted_fountain_goes_home_as_a_gift() {
    let mut r = room(1);
    let (x, z) = yard(&r);
    outside(&mut r, 1, x, z);
    r.goods_land(1, FOUNTAIN.into());
    go(&mut r, 1, json!({"op":"take","kind":FOUNTAIN})).unwrap();
    wait(&mut r, 0.5);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    assert_eq!(serde_json::to_value(r.goods_saved()).unwrap()["bags"]["guest 1"]["gifts"][FOUNTAIN.to_string()], 1);
    r.goods_leave(1);
    assert_eq!((r.goods.kept["guest 1"].gifts.get(&FOUNTAIN), r.goods.kept["guest 1"].sealed.get(&FOUNTAIN)), (Some(&1), None));
}

#[test]
fn no_fountain_under_a_low_roof() {
    let mut r = room(1);
    have(&mut r, 1, FOUNTAIN);
    r.players.get_mut(&1).unwrap().grounded = false;
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "fountain_no_room");
    assert!(r.goods.hand(1).is_some(), "and it stays in the hand");
}

#[test]
fn glasses_are_put_on_kept_and_taken_off() {
    let mut r = room(2);
    have(&mut r, 1, GLASSES);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert!(r.goods.hand(1).is_none() && r.goods.bags[&1].worn[0].ware.kind == GLASSES);
    r.goods_leave(1);
    r.goods_rejoin(1);
    assert_eq!(r.goods.bags[&1].worn[0].ware.kind, GLASSES, "still on the face after coming back");
    go(&mut r, 1, json!({"op":"take","kind":GLASSES})).unwrap();
    assert!(r.goods.bags[&1].worn.is_empty() && r.goods.hand(1).is_some());
}

/// RED, 30 Dec: the rule of three for the host's gifts does not hold for the glasses, and for them alone.
#[test]
fn ten_wear_the_glasses_they_were_given_and_other_gifts_stay_three_at_once() {
    let mut r = room(10);
    r.set_role(1, StageRole::Host).unwrap();
    let gift = |r: &mut Room, kind: u8, press: u32| r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"gift","kind":kind,"count":1,"to":"all","press":press}})).unwrap()).unwrap();
    let take = |r: &mut Room, a: i32, kind: u8| go(r, a, json!({"op":"take","kind":kind}));
    let on = |r: &Room, a: i32| r.goods.bags[&a].worn.iter().filter(|h| h.ware.kind == GLASSES && h.ware.gift).count();
    gift(&mut r, GLASSES, 1);
    // All ten hold theirs at once, then all ten put them on.
    for a in 1..=10 { take(&mut r, a, GLASSES).unwrap(); }
    assert_eq!((1..=10).filter(|a| r.goods.hand(*a).is_some_and(|h| h.ware.kind == GLASSES && h.ware.gift)).count(), 10);
    wait(&mut r, 0.5);
    for a in 1..=10 { go(&mut r, a, json!({"op":"use"})).unwrap(); }
    assert_eq!((1..=10).map(|a| on(&r, a)).sum::<usize>(), 10);
    // Off into the hand and on again while the nine others wear theirs; and whoever comes back has them on.
    wait(&mut r, 1.);
    take(&mut r, 4, GLASSES).unwrap();
    wait(&mut r, 0.5);
    go(&mut r, 4, json!({"op":"use"})).unwrap();
    r.leave(7).unwrap();
    r.join(7, "guest 7".into()).unwrap();
    assert_eq!((on(&r, 4), on(&r, 7)), (1, 1));
    // Every other gift of the newer goods: the fourth equal one is refused and stays in the bag, glasses on the face or not.
    for (n, g) in GOODS.iter().filter(|g| usize::from(g.kind) >= GOODS_FIRST && g.price > 0 && g.kind != GLASSES).enumerate() {
        wait(&mut r, 1.5); // (one press a second)
        gift(&mut r, g.kind, 2 + n as u32);
        for a in 1..=3 { take(&mut r, a, g.kind).unwrap(); }
        assert_eq!(take(&mut r, 4, g.kind).unwrap_err(), "gift_pool_busy", "kind {}", g.kind);
        assert_eq!(r.goods.bags[&4].gifts[&g.kind], 1, "kind {}", g.kind);
    }
}

#[test]
fn a_card_is_written_cleaned_given_and_read() {
    let mut r = room(2);
    let at = r.map.point([0., 0.9, 0.]);
    for (a, x) in [(1, 0.), (2, 1.2)] { let b = r.players[&a].body; r.physics.bodies[b].set_translation(at + Vector::X * x, true); }
    have(&mut r, 1, POSTCARD);
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "cannot_use", "nothing to read yet");
    assert_eq!(go(&mut r, 1, json!({"op":"set","n":2,"text":"  \u{202e} "})).unwrap_err(), "postcard_empty");
    assert_eq!(go(&mut r, 1, json!({"op":"set","n":6,"text":"x"})).unwrap_err(), "cannot_use");
    assert_eq!(go(&mut r, 1, json!({"op":"set","n":2,"text":"я".repeat(CARD_WORDS + 1)})).unwrap_err(), "postcard_too_long");
    go(&mut r, 1, json!({"op":"set","n":2,"text":"С <b>Новым</b>\n годом\u{202e}!"})).unwrap();
    let h = r.goods.hand(1).unwrap().ware.clone();
    assert_eq!((h.v, h.phase, h.text.as_str()), (2, CARD_CLOSED, "guest 1\nС bНовым/b годом!"));
    wait(&mut r, 1.);
    go(&mut r, 1, json!({"op":"set","n":3,"text":"Лучше так"})).unwrap();
    wait(&mut r, 1.);
    go(&mut r, 1, json!({"op":"give","to":2})).unwrap();
    wait(&mut r, 1.);
    assert_eq!(r.goods.hand(2).unwrap().ware.text, "guest 1\nЛучше так");
    assert_eq!(go(&mut r, 2, json!({"op":"set","n":0,"text":"не моё"})).unwrap_err(), "cannot_use", "nobody writes over a friend's words");
    go(&mut r, 2, json!({"op":"use"})).unwrap();
    assert_eq!(r.goods.hand(2).unwrap().ware.phase, CARD_OPEN);
    // Kept in the bag for the evening, over a save too.
    go(&mut r, 2, json!({"op":"stow"})).unwrap();
    let saved: SavedGoods = serde_json::from_value(serde_json::to_value(r.goods_saved()).unwrap()).unwrap();
    assert_eq!(saved.bags["guest 2"].open[0].text, "guest 1\nЛучше так");
}

#[test]
fn whoever_was_given_cards_still_finds_the_blank_one_and_every_written_one() {
    let mut r = room(2);
    let at = r.map.point([0., 0.9, 0.]);
    for (a, x) in [(1, 0.), (2, 1.2)] { let b = r.players[&a].body; r.physics.bodies[b].set_translation(at + Vector::X * x, true); }
    for words in ["раз", "два"] {
        have(&mut r, 1, POSTCARD);
        go(&mut r, 1, json!({"op":"set","n":2,"text":words})).unwrap();
        wait(&mut r, 1.);
        go(&mut r, 1, json!({"op":"give","to":2})).unwrap();
        wait(&mut r, 1.);
        go(&mut r, 2, json!({"op":"stow"})).unwrap();
    }
    // Two written ones lie in her bag and one blank one. The digit, again and again: in the hand, away, in the hand ...
    let tick = r.tick;
    r.goods.bags.entry(2).or_default().put(Ware::new(good(POSTCARD.into()).unwrap()), tick);
    let mut seen = Vec::new();
    for _ in 0..4 {
        go(&mut r, 2, json!({"op":"take","kind":POSTCARD})).unwrap();
        let w = &r.goods.hand(2).unwrap().ware;
        seen.push(if w.phase == CARD_BLANK { "blank".to_string() } else { w.text.split(CARD_FROM).nth(1).unwrap().to_string() });
        wait(&mut r, 1.);
        go(&mut r, 2, json!({"op":"stow"})).unwrap();
        wait(&mut r, 1.);
    }
    assert_eq!(seen, ["blank", "раз", "blank", "два"]);
}

#[test]
fn the_host_switches_the_postcards_off_and_on() {
    let mut r = room(2);
    let allow = |r: &mut Room, a: i32, on: bool| r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"postcards","allow":on}})).unwrap());
    have(&mut r, 2, POSTCARD);
    go(&mut r, 2, json!({"op":"set","n":0,"text":"Привет"})).unwrap();
    assert_eq!(allow(&mut r, 2, false).unwrap_err(), "host_required");
    r.set_role(1, StageRole::Host).unwrap();
    allow(&mut r, 1, false).unwrap();
    assert!(r.goods.hand(2).is_none(), "out of sight");
    assert!(r.goods_prices().as_array().unwrap().iter().all(|p| p[0] != POSTCARD));
    go(&mut r, 2, json!({"op":"take","kind":POSTCARD})).unwrap_err();
    allow(&mut r, 1, true).unwrap();
    go(&mut r, 2, json!({"op":"take","kind":POSTCARD})).unwrap();
    assert_eq!(r.goods.hand(2).unwrap().ware.text, "guest 2\nПривет", "nothing is lost by it");
}
