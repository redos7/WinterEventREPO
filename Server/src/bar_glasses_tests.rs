use super::bar_tests::*;
use super::*;

fn steps(r: &mut Room, seconds: f64) { for _ in 0..crate::ticks(seconds) { r.step(); } }
fn look(r: &mut Room, a: i32, at: Vector) {
    let p = &r.players[&a];
    let d = at - r.eye(p);
    r.input(a, Input { seq: p.last_seq + 1, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2(d.x.hypot(d.z)).to_degrees(), ..Default::default() }).unwrap();
}
/// So long with a word from the hand in every tick, looking there.
fn hold(r: &mut Room, a: i32, at: Vector, seconds: f64) { for _ in 0..crate::ticks(seconds) { look(r, a, at); r.step(); } }
fn place(r: &Room, i: usize) -> Vector { r.physics.bodies[r.props[r.glasses[i].prop].body].translation() }
fn out(r: &Room, i: usize) -> &GlassOut { r.glasses[i].out.as_ref().unwrap() }
fn all_out(r: &Room) -> usize { r.glasses.iter().filter(|g| g.out.is_some()).count() }
fn grab(r: &mut Room, a: i32, i: usize) -> Result<()> {
    let at = place(r, i);
    look(r, a, at);
    r.action(a, Action::PropGrab { prop: r.glasses[i].prop, point: None })
}
fn put(r: &mut Room, i: usize, at: Vector, rotation: Rotation) {
    let body = &mut r.physics.bodies[r.props[r.glasses[i].prop].body];
    body.set_position(Pose::from_parts(at, rotation), true);
    body.set_linvel(Vector::ZERO, true);
    body.set_angvel(Vector::ZERO, true);
}
fn ware(kind: u8) -> Ware { Ware { v: 3 << 8 | 5, ..Ware::new(good(kind.into()).unwrap()) } }
/// Straight into the bag, as if a friend had given it.
fn give(r: &mut Room, a: i32, w: Ware) { let tick = r.tick; r.goods.bags.entry(a).or_default().put(w, tick); }
fn bag(r: &Room, a: i32) -> Vec<(u8, u8)> { r.goods.bags.get(&a).map_or(vec![], |b| b.open.iter().map(|(w, _)| (w.kind, w.uses)).collect()) }
/// In the open, with nothing before anybody's eyes; the guest looks level.
fn outside(r: &mut Room, a: i32) -> Vector {
    let at = r.map.point([-30. - a as f32 * 1.5, 0.85, -30.]);
    let b = r.players[&a].body;
    r.physics.bodies[b].set_translation(at, true);
    let ahead = at + Vector::new(0., 0.65, 2.);
    hold(r, a, ahead, 0.3);
    ahead
}
fn served(r: &mut Room, kind: u8, place: u8) -> usize {
    mix(r, 1, kind, 95);
    let [x, ..] = BAR_SPOTS.counter.places[usize::from(place)];
    stand(r, 1, x, 2.4);
    bar(r, 1, json!({"op":"serve","place":place})).unwrap();
    r.bar.top[usize::from(place)].as_ref().unwrap().glass.expect("a body for it")
}

#[test]
fn the_blank_glasses_come_after_everything_and_are_said_once() {
    let mut r = evening(2);
    assert_eq!((r.map.first_glass, r.map.props.len(), r.glasses.len()), (ESTATE_PROPS, MAX_PROPS, GLASS_BLANKS));
    assert!(r.glasses.iter().all(|g| r.physics.bodies[r.props[g.prop].body].is_fixed() && g.out.is_none()));
    let defs = r.prop_defs();
    let (defs, text) = (defs.as_array().unwrap(), defs.to_string());
    assert_eq!(defs.len(), ESTATE_PROPS + 1);
    let many: u64 = defs.iter().map(|d| d["times"].as_u64().unwrap_or(1)).sum();
    assert_eq!((many as usize, defs[ESTATE_PROPS]["kind"].as_str()), (MAX_PROPS, Some(GLASS_KIND)), "the client counts as many as the prop stream says");
    eprintln!("GLASSES the descriptions of all props: {} bytes of 32767", text.len());
    assert!(text.len() < 28000, "one string to every guest at the door, 32767 bytes at the most: {}", text.len());
    assert_eq!(grab(&mut r, 2, 0).unwrap_err(), "no_item", "a blank one is nobody's to take");
    let s = r.snapshot();
    assert_eq!((s["glasses"].clone(), s["props"].as_array().unwrap().len()), (json!([]), MAX_PROPS));
    assert!(s["implemented"].as_array().unwrap().contains(&json!("glasses")));
}

#[test]
fn a_served_glass_stands_and_only_its_guest_may_take_hold_of_it() {
    let mut r = evening(4);
    bar(&mut r, 2, json!({"op":"order","kind":60})).unwrap();
    let i = served(&mut r, 60, 6);
    let was = place(&r, i);
    steps(&mut r, 2.);
    assert!(place(&r, i).distance(was) < 0.01 && out(&r, i).amount == 1. && out(&r, i).place == Some(6), "it stands: {:?} {:?}", was, place(&r, i));
    let s = r.snapshot();
    let row = s["glasses"][0].as_array().unwrap().clone();
    assert_eq!((row[0].as_u64().unwrap() as usize, &row[1], &row[3], &row[5]), (r.glasses[i].prop, &json!(60), &json!(1000), &json!(2)));
    assert_eq!((row.len(), s["bar"]["top"].clone()), (10, json!([])), "told once, as a glass");
    for (a, x) in [(2, 11.9), (4, 11.3)] { stand(&mut r, a, x, 0.45); }
    steps(&mut r, 0.1);
    assert_eq!(grab(&mut r, 4, i).unwrap_err(), "kept_for_guest");
    assert_eq!(bar(&mut r, 4, json!({"op":"take","place":6})).unwrap_err(), "kept_for_guest");
    grab(&mut r, 2, i).unwrap();
    assert_eq!((out(&r, i).whom, out(&r, i).who.as_str(), r.bar.top[6].is_none()), (0, "guest 2", true), "his star goes out, the place is free");
    let up = r.eye(&r.players[&2]) + Vector::new(0., 0.1, 1.);
    hold(&mut r, 2, up, 1.);
    assert!(r.players[&2].grab.is_some() && out(&r, i).amount > 0.97 && place(&r, i).y > was.y + 0.05, "carried and nothing spilt: {} at {:?}", out(&r, i).amount, place(&r, i));
    // After a minute anybody may.
    bar(&mut r, 3, json!({"op":"order","kind":62})).unwrap();
    let j = served(&mut r, 62, 14);
    r.tick += crate::ticks(KEPT_FOR + 1.);
    stand(&mut r, 4, BAR_SPOTS.counter.places[14][0], 0.45);
    steps(&mut r, 0.1);
    grab(&mut r, 4, j).unwrap();
}

#[test]
fn the_key_takes_it_from_the_counter_as_it_always_did() {
    let mut r = evening(3);
    bar(&mut r, 2, json!({"op":"order","kind":64})).unwrap();
    let i = served(&mut r, 64, 6);
    let v = out(&r, i).ware.v;
    stand(&mut r, 2, 11.65, 0.45);
    bar(&mut r, 2, json!({"op":"take","place":6})).unwrap();
    assert_eq!((held(&r, 2), r.goods.hand(2).unwrap().ware.v), (Some((64, COCKTAIL_GULPS)), v));
    assert!(r.players[&2].grab.is_none() && all_out(&r) == 0 && r.bar.top[6].is_none());
    assert!(r.physics.bodies[r.props[r.glasses[i].prop].body].is_fixed(), "its body is blank again");
}

#[test]
fn the_cells_key_changes_how_it_is_held_and_nothing_in_it() {
    let mut r = evening(2);
    let ahead = outside(&mut r, 2);
    give(&mut r, 2, ware(66));
    // Out of the bag it comes as a glass of the world.
    goods(&mut r, 2, json!({"op":"take","kind":66})).unwrap();
    let i = r.bar_glass_held(2).expect("in the grabber");
    assert!(held(&r, 2).is_none() && r.snapshot()["festive"]["handed"].as_array().unwrap().iter().any(|h| h[0] == 2 && h[1].as_u64().unwrap() as usize == r.glasses[i].prop), "and the client is told which");
    hold(&mut r, 2, ahead, 0.6);
    bar(&mut r, 2, json!({"op":"sip"})).unwrap();
    let left = out(&r, i).amount;
    for _ in 0..2 { goods(&mut r, 2, json!({"op":"glass","real":false})).unwrap(); } // (told twice by the transport)
    assert_eq!((held(&r, 2), all_out(&r), r.players[&2].grab.is_none()), (Some((66, 5)), 0, true));
    assert_eq!(goods(&mut r, 2, json!({"op":"glass","real":true})).unwrap_err(), "goods_busy");
    hold(&mut r, 2, ahead, 0.5);
    goods(&mut r, 2, json!({"op":"use"})).unwrap();
    hold(&mut r, 2, ahead, GULP_SECONDS + 0.1);
    for _ in 0..2 { goods(&mut r, 2, json!({"op":"glass","real":true})).unwrap(); }
    let i = r.bar_glass_held(2).unwrap();
    assert!((out(&r, i).amount - (left - GLASS_GULP)).abs() < 0.01 && out(&r, i).ware.v == (3 << 8 | 5), "one gulp less: {} of {left}", out(&r, i).amount);
    // Another cell's digit puts it away.
    goods(&mut r, 2, json!({"op":"keep"})).unwrap();
    assert_eq!((held(&r, 2), bag(&r, 2), all_out(&r)), (None, vec![(66, 4)], 0));
    assert_eq!(goods(&mut r, 2, json!({"op":"glass","real":true})).unwrap_err(), "not_holding_item");
}

#[test]
fn six_gulps_and_what_it_does_begins_with_the_first() {
    let mut r = evening(2);
    let ahead = outside(&mut r, 2);
    give(&mut r, 2, ware(61));
    goods(&mut r, 2, json!({"op":"take","kind":61})).unwrap();
    let i = r.bar_glass_held(2).unwrap();
    assert!(!r.bar.glows.contains_key(&2));
    for n in 1..=6 {
        hold(&mut r, 2, ahead, GULP_SECONDS);
        bar(&mut r, 2, json!({"op":"sip"})).unwrap_or_else(|e| panic!("gulp {n}: {e}"));
        assert_eq!(r.bar.glows[&2].kind, 61);
        if n < 6 { assert_eq!(bar(&mut r, 2, json!({"op":"sip"})).unwrap_err(), "drink_cooldown"); }
    }
    assert_eq!((out(&r, i).amount, bar(&mut r, 2, json!({"op":"sip"})).unwrap_err().as_str()), (0., "drink_empty"));
    assert_eq!(bar(&mut r, 1, json!({"op":"sip"})).unwrap_err(), "not_holding_drink");
    // The empty glass is put away and nothing is in the bag of it.
    goods(&mut r, 2, json!({"op":"glass","real":false})).unwrap();
    assert_eq!((held(&r, 2), bag(&r, 2), all_out(&r)), (None, vec![], 0));
}

#[test]
fn tilted_it_runs_out_to_what_the_lean_keeps() {
    let mut r = evening(2);
    let at = outside(&mut r, 2) + Vector::Y * 2.;
    for kind in COCKTAIL..=LAST_COCKTAIL {
        let tick = r.tick;
        let i = r.bar_glass_out(&ware(kind), tick, Pose::from_translation(at), 2).unwrap();
        let lean = 60f32.to_radians();
        for _ in 0..crate::ticks(6.) { put(&mut r, i, at, Rotation::from_rotation_x(lean)); r.step(); }
        let (keeps, left) = (GLASS_POURS[out(&r, i).cocktail()].holds(lean), out(&r, i).amount);
        assert!(left >= keeps - 0.03 && left <= keeps + 0.12, "glass {kind}: {left} left, it keeps {keeps}");
        for _ in 0..crate::ticks(4.) { put(&mut r, i, at, Rotation::from_rotation_x(3.)); r.step(); }
        assert_eq!(out(&r, i).amount, 0., "glass {kind} upside down");
        r.bar_glass_home(i);
        assert!(bag(&r, 2).is_empty(), "an empty glass leaves nothing");
    }
}

#[test]
fn poured_from_one_into_another_the_volumes_add_up_and_the_greater_share_rules() {
    let mut r = evening(2);
    let at = outside(&mut r, 2);
    let tick = r.tick;
    let a = r.bar_glass_out(&ware(61), tick, Pose::from_translation(at + Vector::X), 2).unwrap();
    let b = r.bar_glass_out(&Ware { uses: 2, ..ware(65) }, tick, Pose::from_translation(at), 2).unwrap();
    r.step();
    put(&mut r, b, at, Rotation::IDENTITY);
    r.step();
    let n = out(&r, b).cocktail();
    let over = place(&r, b) + Vector::Y * (GLASS_VESSELS[n].lip - glass_shape(n).0 + 0.05);
    let had = out(&r, b).amount;
    for _ in 0..4 { r.bar_stream_lands(&GlassStream { glass: a, holder: 0, from: over, way: Vector::NEG_Y * 0.5, out: 0.125 }); }
    let came = 0.5 * GLASS_POURS[1].full / GLASS_POURS[n].full;
    let o = out(&r, b);
    assert!((o.amount - had - came).abs() < 1e-3, "{} and {came} are not {}", had, o.amount);
    let share = |k: u8| o.mix.iter().find(|m| m.0 == k).map_or(0., |m| m.1);
    assert!((share(61) - came / (had + came)).abs() < 1e-3 && (share(61) + share(65) - 1.).abs() < 1e-3, "{:?}", o.mix);
    assert_eq!(o.does(), Some(if share(61) > share(65) { 61 } else { 65 }));
    // Into the bag and out of a save it is the same mixture; one that a broken save has is its own cocktail.
    let w = o.pack().unwrap();
    let back: Ware = serde_json::from_str(&serde_json::to_string(&w).unwrap()).unwrap();
    assert!(back == w && !bar_whole(&back) && back.glass_does() == o.does() && (back.glass_amount() - o.amount.min(1.2)).abs() < 1e-4);
    let broken = Ware { glass: Some(GlassKept { amount: f32::NAN, mix: vec![(200, f32::NAN)] }), ..ware(65) };
    assert_eq!((broken.glass_amount(), broken.glass_mix(), broken.glass_does()), (1., vec![], Some(65)));
    // Of its own kind it is no mixture.
    let c = r.bar_glass_out(&Ware { uses: 1, ..ware(61) }, tick, Pose::from_translation(at - Vector::X), 2).unwrap();
    assert!(r.bar_glass_fills(c, 1e-4, &[(61, 1.)]) && out(&r, c).mix.is_empty());
    // A cup of the hall takes it as well, and does what the cocktail does; into the bag it goes as it is.
    let d = 0;
    r.drinks[d].lose(0.6);
    let cup = &r.physics.bodies[r.props[r.drinks[d].prop].body];
    let over = cup.translation() + Vector::Y * (CUP_LIP[0].0 - CUP_SHAPE[0].0 + 0.05);
    let had = r.drinks[d].amount;
    r.bar_stream_lands(&GlassStream { glass: a, holder: 0, from: over, way: Vector::NEG_Y * 0.5, out: 0.25 });
    let c = &r.drinks[d];
    let came = 0.25 * GLASS_POURS[1].full / POURS[0].full;
    assert!((c.amount - had - came).abs() < 1e-3 && (c.bar[0].1 - came / (had + came)).abs() < 1e-3, "{} {:?}", c.amount, c.bar);
    assert!((c.mix.unwrap().iter().sum::<f32>() + c.bar[0].1 - 1.).abs() < 1e-3);
    assert_eq!(blend_does(&c.bar, 0, 0), Some(61));
    let row = r.cup_rows().into_iter().find(|row| row[0] == 0).unwrap();
    assert_eq!((row.as_array().unwrap().len(), row[5][0][0].clone()), (6, json!(61)));
    let kept = r.drinks[d].pack(0);
    let kept: CupKept = serde_json::from_str(&serde_json::to_string(&kept).unwrap()).unwrap();
    r.drinks[6].unpack(&kept);
    assert_eq!(r.drinks[6].bar, r.drinks[0].bar);
    // Filled anew it is cocoa and nothing else.
    r.drinks[6].fill();
    assert!(r.drinks[6].bar.is_empty() && r.drinks[6].pack(0).bar.is_empty());
}

#[test]
fn set_down_by_hand_on_the_counter_it_is_served_and_knocked_off_it_is_not() {
    let mut r = evening(3);
    bar(&mut r, 3, json!({"op":"order","kind":63})).unwrap();
    mix(&mut r, 1, 63, 95);
    stand(&mut r, 1, 11.65, 2.3);
    let over = r.counter_place(6) + Vector::Y * 0.5;
    hold(&mut r, 1, over, 0.5);
    goods(&mut r, 1, json!({"op":"glass","real":true})).unwrap();
    let i = r.bar_glass_held(1).unwrap();
    // Let go a finger's breadth over the wood, between two places.
    let spot = r.bar_glass_stands(3, 6, 1.).translation + Vector::new(0.05, 0.01, 0.);
    r.players.get_mut(&1).unwrap().grab = None;
    put(&mut r, i, spot, Rotation::IDENTITY);
    steps(&mut r, 1.);
    let s = r.bar.top[6].as_ref().expect("the bar counts it");
    assert_eq!((s.whom, s.glass, out(&r, i).whom, r.bar.orders.len()), (3, Some(i), 3, 0), "and whoever asked for it is told");
    // Pushed along the counter it is off its place, but still his for the while.
    put(&mut r, i, spot + Vector::new(0.12, 0., 0.), Rotation::IDENTITY);
    steps(&mut r, 0.1);
    assert!(r.bar.top[6].is_none() && out(&r, i).place.is_none() && out(&r, i).whom == 3);
    stand(&mut r, 2, 11.65, 0.45);
    steps(&mut r, 0.1);
    assert_eq!(grab(&mut r, 2, i).unwrap_err(), "kept_for_guest");
}

#[test]
fn slid_along_the_counter_it_passes_the_others_and_stops_at_its_place() {
    let mut r = evening(2);
    let i = served(&mut r, 62, 4);
    let stood = place(&r, i);
    mix(&mut r, 1, 60, 95);
    stand(&mut r, 1, 10.4, 2.4);
    bar(&mut r, 1, json!({"op":"serve","place":10,"slide":true})).unwrap();
    let j = r.bar.top[10].as_ref().unwrap().glass.unwrap();
    assert!(r.physics.bodies[r.props[r.glasses[j].prop].body].is_kinematic());
    steps(&mut r, 0.3);
    let half = place(&r, j).x;
    steps(&mut r, 1.5);
    let there = r.counter_place(10);
    assert!(half > r.counter_place(0).x + 0.2 && half < there.x && (place(&r, j).x - there.x).abs() < 0.02 && r.physics.bodies[r.props[r.glasses[j].prop].body].is_dynamic(), "{half} {:?}", place(&r, j));
    assert!(place(&r, i).distance(stood) < 0.02 && out(&r, j).amount == 1. && out(&r, i).amount == 1., "nothing is knocked over or spilt");
    assert_eq!(r.bar_glass_rows()[1][8], 1);
}

#[test]
fn with_all_of_them_out_nobody_is_refused_and_the_oldest_goes_home() {
    let mut r = evening(3);
    let tick = r.tick;
    let far = r.map.point([-30., 3., -30.]);
    for n in 0..GLASS_BLANKS { r.bar_glass_out(&ware(61), tick, Pose::from_translation(far + Vector::new((n % 8) as f32, 0., (n / 8) as f32)), 2).unwrap(); }
    // Served all the same, drawn as until 2.37, and told so.
    mix(&mut r, 1, 60, 95);
    stand(&mut r, 1, 11.65, 2.4);
    bar(&mut r, 1, json!({"op":"serve","place":6})).unwrap();
    assert!(r.bar.top[6].as_ref().unwrap().glass.is_none());
    assert_eq!(r.snapshot()["bar"]["top"][0][1], 60);
    stand(&mut r, 3, 11.65, 0.45);
    bar(&mut r, 3, json!({"op":"take","place":6})).unwrap();
    let there = r.eye(&r.players[&3]) + Vector::NEG_Z;
    hold(&mut r, 3, there, 0.5);
    r.glasses.iter_mut().for_each(|g| g.out.as_mut().unwrap().idle = 0);
    assert_eq!(goods(&mut r, 3, json!({"op":"glass","real":true})).unwrap_err(), "glasses_out");
    assert_eq!(held(&r, 3), Some((60, COCKTAIL_GULPS)), "it has not moved");
    goods(&mut r, 3, json!({"op":"stow"})).unwrap();
    goods(&mut r, 3, json!({"op":"take","kind":60})).unwrap();
    assert_eq!(held(&r, 3), Some((60, COCKTAIL_GULPS)), "out of the bag into the hand, as it was");
    // One that has lain about goes home to whoever had it last; an empty one goes before it.
    r.glasses[7].out.as_mut().unwrap().idle = GLASS_LEFT + 9;
    assert!(bag(&r, 2).is_empty());
    assert_eq!((r.bar_glass_free(), bag(&r, 2)), (Some(7), vec![(61, COCKTAIL_GULPS)]));
    r.bar_glass_out(&ware(62), tick, Pose::from_translation(far), 2).unwrap();
    for (i, amount) in [(7, 1.), (9, 0.)] { let o = r.glasses[i].out.as_mut().unwrap(); (o.amount, o.idle) = (amount, GLASS_LEFT + 1); }
    assert_eq!((r.bar_glass_free(), bag(&r, 2).len()), (Some(9), 1), "of an empty one nothing comes home");
}

#[test]
fn left_about_it_is_tidied_and_what_is_in_it_goes_home() {
    let mut r = evening(2);
    // (On the bar's own floor, where they stand level; its guests are elsewhere.)
    outside(&mut r, 2);
    let floor = |cocktail: usize, x: f32| Pose::from_translation(r.map.point([x, glass_shape(cocktail).0 + 0.004, 0.4]));
    let (a, b, tick) = (floor(4, 13.4), floor(0, 14.), r.tick);
    let full = r.bar_glass_out(&ware(64), tick, a, 2).unwrap();
    let empty = r.bar_glass_out(&ware(60), tick, b, 2).unwrap();
    r.glasses[empty].out.as_mut().unwrap().amount = 0.;
    steps(&mut r, f64::from(CUP_REFILL_TICKS) / f64::from(TICK_HZ) + 2.);
    assert!(r.glasses[empty].out.is_none() && r.glasses[full].out.is_some(), "the empty one goes first");
    assert!(out(&r, full).amount == 1., "it stands where it was put, full: {} at {:?}", out(&r, full).amount, place(&r, full));
    assert!(bag(&r, 2).is_empty());
    let left = gulps_of(out(&r, full).amount);
    steps(&mut r, f64::from(LITTER_TICKS) / f64::from(TICK_HZ) - 10.);
    assert_eq!((r.glasses[full].out.is_none(), bag(&r, 2)), (true, vec![(64, left)]));
}

#[test]
fn an_evening_saved_with_glasses_about_loses_none() {
    let mut r = evening(4);
    bar(&mut r, 3, json!({"op":"order","kind":60})).unwrap();
    served(&mut r, 60, 6);
    // One in a hand, one on the ground whose guest has gone, one an old world would not understand to the drop.
    outside(&mut r, 2);
    give(&mut r, 2, ware(61));
    goods(&mut r, 2, json!({"op":"take","kind":61})).unwrap();
    let at = outside(&mut r, 4);
    let tick = r.tick;
    let i = r.bar_glass_out(&ware(65), tick, Pose::from_translation(at), 4).unwrap();
    let o = r.glasses[i].out.as_mut().unwrap();
    (o.amount, o.mix) = (0.55, vec![(65, 0.7), (3, 0.3)]);
    r.leave(4).unwrap();
    let kept = serde_json::to_value(r.goods_saved()).unwrap();
    let mut next = room(0);
    next.goods_load(serde_json::from_value(kept.clone()).unwrap());
    for (a, kind, uses) in [(2, 61, 6), (3, 60, 6), (4, 65, 4)] {
        next.join(a, format!("guest {a}")).unwrap();
        assert_eq!(bag(&next, a), [(kind, uses)], "guest {a}");
    }
    let w = &next.goods.bags[&4].open[0].0;
    assert!((w.glass_amount() - 0.55).abs() < 1e-4 && w.glass_mix() == [(65, 0.7), (3, 0.3)]);
    // An older world passes over what it does not know: the ware is whole gulps to it.
    #[derive(Deserialize)]
    struct Old { kind: u8, uses: u8 }
    let old: Old = serde_json::from_value(kept["bags"]["guest 4"]["open"][0].clone()).unwrap();
    assert_eq!((old.kind, old.uses), (65, 4));
    // The host puts everything back: the same.
    r.props_reset();
    assert_eq!((all_out(&r), bag(&r, 3), bag(&r, 2)), (0, vec![(60, 6)], vec![(61, 6)]));
    assert!(r.bar.top.iter().all(Option::is_none));
}

#[test]
fn from_hand_to_hand_the_slip_comes_off_the_rail() {
    let mut r = evening(3);
    bar(&mut r, 2, json!({"op":"order","kind":67})).unwrap();
    bar(&mut r, 3, json!({"op":"order","kind":67})).unwrap();
    mix(&mut r, 1, 67, 95);
    let over = r.counter_place(6) + Vector::Y * 0.5;
    stand(&mut r, 1, 11.65, 2.3);
    hold(&mut r, 1, over, 0.5);
    goods(&mut r, 1, json!({"op":"glass","real":true})).unwrap();
    let i = r.bar_glass_held(1).unwrap();
    stand(&mut r, 3, 11.65, 0.45);
    steps(&mut r, 0.1);
    grab(&mut r, 3, i).unwrap();
    assert_eq!(r.bar.orders.iter().map(|o| o.actor).collect::<Vec<_>>(), [2], "his own, not the older one");
    assert_eq!(goods(&mut r, 3, json!({"op":"glass","real":false})).unwrap_err(), "shared_item");
    r.players.get_mut(&1).unwrap().grab = None;
    goods(&mut r, 3, json!({"op":"glass","real":false})).unwrap();
    assert_eq!(held(&r, 3), Some((67, COCKTAIL_GULPS)));
}

/// Before a bartender's eyes the glass hangs over the very place he looks at (seen in the real game on 31 Dec: «place_taken»).
#[test]
fn the_glass_in_the_hand_is_set_down_on_the_place_it_hangs_over() {
    let mut r = evening(3);
    bar(&mut r, 2, json!({"op":"order","kind":64})).unwrap();
    mix(&mut r, 1, 64, 95);
    stand(&mut r, 1, 12.4, 2.4);
    let over = r.counter_place(9) + Vector::Y * 0.3;
    hold(&mut r, 1, over, 0.5);
    goods(&mut r, 1, json!({"op":"glass","real":true})).unwrap();
    let i = r.bar_glass_held(1).unwrap();
    let at = r.counter_place(9) + Vector::Y * 0.2;
    put(&mut r, i, at, Rotation::IDENTITY);
    bar(&mut r, 1, json!({"op":"serve","place":9})).unwrap();
    assert_eq!((r.bar.top[9].as_ref().unwrap().whom, r.bar.top[9].as_ref().unwrap().glass, r.players[&1].grab.is_none()), (2, Some(i), true));
    steps(&mut r, 1.);
    assert!(out(&r, i).place == Some(9) && out(&r, i).amount == 1., "it stands there, full");
    // One that stands about there and is nobody's still takes the place.
    let tick = r.tick;
    let pose = r.bar_glass_stands(0, 12, 1.);
    r.bar_glass_out(&ware(60), tick, pose, 3).unwrap();
    mix(&mut r, 1, 61, 95);
    stand(&mut r, 1, 13.2, 2.4);
    assert_eq!(bar(&mut r, 1, json!({"op":"serve","place":12})).unwrap_err(), "place_taken");
}

/// The guest behind the counter stands half a metre from the bar's western wall (its face is at x 8.7), looks at it with a glass or a cup in the hand and then turns away.
/// How far from the wall's face it was at the least (less than nothing: in it or through it), and how far before his eyes it is in the end. `old`: walls as they were until 2.37.
fn close_to_a_wall(cup: bool, old: bool) -> (f32, f32) {
    let mut r = evening(2);
    if old {
        let walls: Vec<ColliderHandle> = r.physics.colliders.iter().filter(|(_, c)| c.collision_groups() == ground_groups()).map(|(h, _)| h).collect();
        assert!(walls.len() > 100);
        for h in walls { r.physics.colliders[h].set_collision_groups(door_groups(false)); }
    }
    let face = r.map.point([8.7, 0., 0.]).x;
    stand(&mut r, 1, 9.6, 2.4);
    let ahead = r.eye(&r.players[&1]) + Vector::NEG_Z;
    hold(&mut r, 1, ahead, 0.3);
    let prop = if cup {
        let prop = r.drinks[0].prop;
        r.physics.bodies[r.props[prop].body].set_position(Pose::from_translation(ahead), true);
        hold(&mut r, 1, ahead, 0.04);
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        prop
    } else {
        give(&mut r, 1, ware(61));
        goods(&mut r, 1, json!({"op":"take","kind":61})).unwrap();
        let i = r.bar_glass_held(1).unwrap();
        r.glasses[i].prop
    };
    let mut least = f32::MAX;
    for tick in 0..crate::ticks(2.) {
        if tick == crate::ticks(0.5) { stand(&mut r, 1, 9.2, 2.4); }
        let to = r.eye(&r.players[&1]) - Vector::X;
        hold(&mut r, 1, to, 0.02);
        least = least.min(r.physics.bodies[r.props[prop].body].translation().x - face);
    }
    for _ in 0..crate::ticks(1.5) { let to = r.eye(&r.players[&1]) + Vector::X; hold(&mut r, 1, to, 0.02); }
    assert!(r.players[&1].grab.as_ref().is_some_and(|g| g.prop == prop), "still in the hand");
    (least, (r.physics.bodies[r.props[prop].body].translation() - r.eye(&r.players[&1])).x)
}
/// Held so near that it touches no guest it is still stopped by a wall: nobody turns round and finds it left behind it (seen in the real game on 31 Dec; the hall's cups did it as well).
#[test]
fn held_close_to_a_wall_it_stays_on_this_side_of_it() {
    for cup in [false, true] {
        let (least, ahead) = close_to_a_wall(cup, false);
        assert!(least > 0. && ahead > 0.6, "cup {cup}: {least:.2} m from the wall, then {ahead:.2} m before the eyes");
    }
    let (least, ahead) = close_to_a_wall(false, true);
    eprintln!("GLASSES with the walls as they were: {least:.2} m, then {ahead:.2} m before the eyes");
    assert!(least < 0., "this is what it was about: {least:.2}");
}

/// Nothing that is built on this side of the moon door lets through what somebody holds close to his body: no wall, floor or door of the estate, of the bar, of the prison.
#[test]
fn no_wall_lets_through_what_is_held_close() {
    let r = evening(1);
    let loose: Vec<ColliderHandle> = r.props.iter().map(|p| p.collider).chain(r.players.values().map(|p| p.collider)).collect();
    let (walls, open): (Vec<_>, Vec<_>) = r.physics.colliders.iter().filter(|(h, c)| !loose.contains(h) && c.collision_groups().memberships.bits() & Group::GROUP_1.bits() != 0)
        .partition(|(_, c)| c.collision_groups().filter.bits() & Group::GROUP_5.bits() != 0);
    let where_: Vec<Vector> = open.iter().map(|(_, c)| c.position().translation).take(5).collect();
    assert!(walls.len() > 800 && open.is_empty(), "{} hold, {} do not, the first at {where_:?}", walls.len(), open.len());
}

/// Setting down between the others, ten times, as V played it on 31 Dec (glass7): every second place taken, eyes ahead, a glass out of the bag, eyes to a place, the key. `near`: held as the mod
/// holds it since then (Mod/GlassHold.cs: so far from the eyes, so far over the wood); none: 1.1 m out, as in 2.38.0. How many of the others were moved or spilt, and by what.
fn set_down_between_the_others(near: Option<(f32, f32)>) -> (usize, Vec<String>) {
    let (mut hurt, mut told) = (0, vec![]);
    for (standing, coming) in [([61, 65, 62, 64], [66, 63, 67, 68, 71]), ([66, 67, 71, 70], [61, 65, 69, 62, 63])] {
        let mut r = evening(2);
        stand(&mut r, 1, 11.6, 2.4);
        for (kind, place) in standing.into_iter().zip([3u8, 5, 7, 9]) {
            let (tick, pose) = (r.tick, r.bar_glass_stands(usize::from(kind - COCKTAIL), place.into(), 1.));
            let i = r.bar_glass_out(&ware(kind), tick, pose, 1).unwrap();
            r.bar_glass_placed(i, place.into(), 0, false);
            r.bar.top[usize::from(place)] = Some(Served { ware: ware(kind), born: tick, id: 1, since: tick, whom: 0, name: "guest 1".into(), slid: false, glass: Some(i) });
        }
        steps(&mut r, 0.5);
        // Eyes that way, and the hand where the game (or the mod) has it for that.
        let gaze = |r: &mut Room, way: Vector, half: f32| {
            let eye = r.eye(&r.players[&1]);
            let way = way.normalize();
            let mut pull = eye + way * 1.1;
            let flat = way.x.hypot(way.z) * 1.1;
            if let Some((near, over)) = near.filter(|n| flat > n.0) {
                pull = eye + way * 1.1 * (near / flat);
                pull.y = pull.y.max(r.counter_place(0).y + half + over);
            }
            let p = &r.players[&1];
            let input = Input { seq: p.last_seq + 1, yaw: way.x.atan2(way.z).to_degrees(), pitch: (-way.y).atan2(way.x.hypot(way.z)).to_degrees(), pull: Some(pull.to_array()), ..Default::default() };
            r.input(1, input).unwrap();
            r.step();
        };
        for (kind, place) in coming.into_iter().zip([4u8, 6, 8, 2, 10]) {
            let half = glass_shape(usize::from(kind - COCKTAIL)).0;
            let ahead = Vector::new(0., -0.14, -0.99);
            for _ in 0..crate::ticks(0.25) { gaze(&mut r, ahead, half); }
            let was: Vec<(usize, Vector, f32)> = (0..GLASS_BLANKS).filter(|i| r.glasses[*i].out.is_some()).map(|i| (i, self::place(&r, i), out(&r, i).amount)).collect();
            give(&mut r, 1, ware(kind));
            goods(&mut r, 1, json!({"op":"take","kind":kind})).unwrap();
            let mine = r.bar_glass_held(1).expect("in the grabber");
            for _ in 0..crate::ticks(0.4) { gaze(&mut r, ahead, half); }
            // The eyes go there in 0.45 s, softly, rest half a second, and the key.
            let turn = crate::ticks(0.45);
            for t in 0..=turn {
                let k = t as f32 / turn as f32;
                let to = r.counter_place(place.into()) - r.eye(&r.players[&1]);
                gaze(&mut r, ahead.lerp(to.normalize(), k * k * (3. - 2. * k)), half);
            }
            for _ in 0..crate::ticks(0.5) { let to = r.counter_place(place.into()) - r.eye(&r.players[&1]); gaze(&mut r, to, half); }
            let set = bar(&mut r, 1, json!({"op":"serve","place":place}));
            steps(&mut r, 1.);
            for (i, at, amount) in was {
                let up = (*r.physics.bodies[r.props[r.glasses[i].prop].body].rotation() * Vector::Y).y;
                let (moved, left) = (self::place(&r, i).distance(at), r.glasses[i].out.as_ref().map_or(0., |o| o.amount));
                if up < 0.95 || moved > 0.03 || amount - left > 0.02 { hurt += 1; told.push(format!("{kind} to place {place}: glass {i} moved {moved:.2} m, {left:.2} left of {amount:.2}")); }
            }
            let stands = r.glasses[mine].out.as_ref().is_some_and(|o| o.place == Some(usize::from(place)) && o.amount > 0.98);
            if near.is_some() { assert!(set.is_ok() && stands, "{kind} stands full on place {place}: {set:?}"); }
        }
    }
    (hurt, told)
}
/// The key sets it down in one jump: what fell had fallen before, to the glass that hung in the row and went along with the eyes.
#[test]
fn a_glass_out_of_the_bag_is_set_down_between_the_others_and_pushes_none() {
    let source = include_str!("../../Mod/GlassHold.cs");
    let number = |after: &str| -> f32 { source.split_once(after).unwrap().1.split('f').next().unwrap().trim().parse().unwrap() };
    let (near, over) = (number("internal const float Near = "), number(", Over = "));
    assert!(near + 0.1 < CUP_CLOSE, "so near its holder it touches nothing loose: {near}");
    let (hurt, told) = set_down_between_the_others(Some((near, over)));
    assert!(hurt == 0, "{told:#?}");
    let (hurt, told) = set_down_between_the_others(None);
    eprintln!("GLASSES set down between the others, held 1.1 m out as in 2.38.0: {hurt} hurt in ten times: {told:#?}");
}

/// RED_GLASSES=off: cocktails as they were until 2.37, for a mod that goes by the word alone.
#[test]
fn switched_off_a_cocktail_is_what_it_was() {
    // An evening with glasses is saved, one of them mixed; the world comes up without.
    let mut with = evening(2);
    let at = outside(&mut with, 2);
    let tick = with.tick;
    let i = with.bar_glass_out(&ware(65), tick, Pose::from_translation(at), 2).unwrap();
    let o = with.glasses[i].out.as_mut().unwrap();
    (o.amount, o.mix) = (0.55, vec![(65, 0.7), (3, 0.3)]);
    let kept = serde_json::to_value(with.goods_saved()).unwrap();

    GLASSES_IN_TESTS.with(|b| b.set(Some(false)));
    let mut r = room(0);
    r.goods_load(serde_json::from_value(kept).unwrap());
    r.open = true;
    for a in 1..=3 { r.join(a, format!("guest {a}")).unwrap(); }
    assert_eq!((r.map.props.len(), r.glasses.len(), r.prop_defs().as_array().unwrap().len()), (ESTATE_PROPS, 0, ESTATE_PROPS));
    let s = r.snapshot();
    assert!(s.get("glasses").is_none() && !s["implemented"].as_array().unwrap().contains(&json!("glasses")) && s["implemented"].as_array().unwrap().contains(&json!("bar")));
    // Out of the bag into the hand and drunk; mixed, set down, told, taken.
    goods(&mut r, 2, json!({"op":"take","kind":65})).unwrap();
    assert_eq!(held(&r, 2), Some((65, 4)));
    wait(&mut r, 0.5);
    goods(&mut r, 2, json!({"op":"use"})).unwrap();
    assert_eq!((held(&r, 2), r.bar.glows[&2].kind), (Some((65, 3)), 65));
    assert_eq!(goods(&mut r, 2, json!({"op":"glass","real":true})).unwrap_err(), "goods_busy");
    wait(&mut r, GULP_SECONDS + 0.1);
    let ahead = outside(&mut r, 2);
    hold(&mut r, 2, ahead, 0.1);
    assert_eq!(goods(&mut r, 2, json!({"op":"glass","real":true})).unwrap_err(), "glasses_out");
    assert_eq!(held(&r, 2), Some((65, 3)), "and it stays in the hand");
    r.set_role(1, StageRole::Bartender).unwrap();
    stand(&mut r, 1, 12.5, 2.4);
    mix(&mut r, 1, 60, 95);
    stand(&mut r, 1, 11.65, 2.4);
    bar(&mut r, 1, json!({"op":"serve","place":6})).unwrap();
    assert_eq!(r.snapshot()["bar"]["top"][0][1], 60);
    stand(&mut r, 3, 11.65, 0.45);
    bar(&mut r, 3, json!({"op":"take","place":6})).unwrap();
    assert_eq!(held(&r, 3), Some((60, COCKTAIL_GULPS)));
    steps(&mut r, 1.);
    r.props_reset();
    GLASSES_IN_TESTS.with(|b| b.set(None));
}

/// Every cocktail there is, wherever it is: how much is in each of this kind and look.
fn ledger(r: &Room) -> BTreeMap<(u8, u32), Vec<f32>> {
    let mut all: BTreeMap<(u8, u32), Vec<f32>> = BTreeMap::new();
    let mut note = |w: &Ware, amount: f32, n: usize| if cocktail(w.kind) { for _ in 0..n { all.entry((w.kind, w.v)).or_default().push(amount); } };
    for b in r.goods.bags.values() {
        for (w, _) in &b.open { note(w, w.glass_amount(), 1); }
        for h in b.hand.iter().chain(&b.worn) { note(&h.ware, h.ware.glass_amount(), 1); }
        for (k, n) in b.sealed.iter().chain(&b.gifts) { note(&Ware { kind: *k, ..Default::default() }, 1., (*n).into()); }
    }
    for b in r.goods.kept.values() {
        for w in &b.open { note(w, w.glass_amount(), 1); }
        for (k, n) in b.sealed.iter().chain(&b.gifts) { note(&Ware { kind: *k, ..Default::default() }, 1., (*n).into()); }
    }
    for o in r.glasses.iter().filter_map(|g| g.out.as_ref()) { note(&o.ware, o.amount, 1); }
    for s in r.bar.top.iter().flatten().filter(|s| s.glass.is_none()) { note(&s.ware, s.ware.glass_amount(), 1); }
    for v in all.values_mut() { v.sort_by(f32::total_cmp); }
    all
}
/// None is gone that had something in it, and none is there twice. `made`: so many new ones may have come. `still`: nothing has run or been drunk meanwhile, so there is as much in each as before.
fn compare(was: &BTreeMap<(u8, u32), Vec<f32>>, now: &BTreeMap<(u8, u32), Vec<f32>>, made: usize, still: bool, what: &str) {
    let mut new = 0;
    for (key, had) in was {
        let has = now.get(key).cloned().unwrap_or_default();
        // (In a tick no more than 0.045 of a glass runs out: what had less than that may be empty now.)
        let full = had.iter().filter(|a| **a > if still { 0. } else { 0.06 }).count();
        assert!(has.len() >= full, "LOST: {key:?} by {what}: there were {had:?}, there are {has:?}");
        if still && has.len() == had.len() { assert!(had.iter().zip(&has).all(|(a, b)| (a - b).abs() < 0.012), "LESS OR MORE in {key:?} by {what}: {had:?}, now {has:?}"); }
        new += has.len().saturating_sub(had.len());
    }
    new += now.iter().filter(|(k, _)| !was.contains_key(k)).map(|(_, v)| v.len()).sum::<usize>();
    assert!(new <= made, "TWICE by {what}: {new} new ones");
}
fn marked(kind: u8, n: u32) -> Ware { Ware { v: 1 << 20 | n << 8 | 5, ..ware(kind) } }

/// All forty-eight are out: in hands, on the counter, lying about, none long enough to be taken back. One more comes out of the bag, is mixed, given, served, taken: it is always somewhere.
#[test]
fn with_forty_eight_out_no_further_drink_is_lost_however_it_comes() {
    let mut r = evening(24);
    // (First everybody goes out, then they take theirs: who says nothing for a second lets go of what he holds, and it runs out on the ground.)
    let ahead: Vec<(i32, Vector)> = (6..=21).map(|a| (a, outside(&mut r, a))).collect();
    let tick = r.tick;
    for (a, at) in ahead.clone() {
        look(&mut r, a, at);
        r.bar_glass_to_hand(a, &marked(61, a as u32), tick).unwrap();
    }
    for place in 8..24u8 {
        let pose = r.bar_glass_stands(2, place.into(), 1.);
        let i = r.bar_glass_out(&marked(62, place.into()), tick, pose, 4).unwrap();
        r.bar_glass_placed(i, place.into(), 0, false);
        r.bar.top[usize::from(place)] = Some(Served { ware: marked(62, place.into()), born: tick, id: 1, since: r.tick, whom: 0, name: "guest 4".into(), slid: false, glass: Some(i) });
    }
    let far = r.map.point([-60., 0.5, -20.]);
    while all_out(&r) < GLASS_BLANKS { let n = all_out(&r); r.bar_glass_out(&marked(64, n as u32), tick, Pose::from_translation(far + Vector::X * n as f32), 5).unwrap(); }
    // Nobody lets go, and none has lain about for long.
    let fresh = |r: &mut Room| {
        for (a, at) in ahead.clone() { look(r, a, at); }
        for o in r.glasses.iter_mut().filter_map(|g| g.out.as_mut()) { o.idle = 0; }
    };
    let all_there = |r: &Room| {
        let held = r.glasses.iter().filter(|g| r.prop_holders(g.prop).next().is_some()).count();
        let standing = r.glasses.iter().filter(|g| g.out.as_ref().is_some_and(|o| o.place.is_some())).count();
        let full = r.glasses.iter().filter(|g| g.out.as_ref().is_some_and(|o| o.amount > 0.99)).count();
        (held, standing, full)
    };
    fresh(&mut r);
    assert_eq!(all_there(&r), (16, 16, 48), "held, on the counter, and all of them full");
    // Out of the bag: into the hand, as until 2.37; the key says that there is none; away and out again.
    give(&mut r, 3, marked(66, 100));
    stand(&mut r, 3, 11.65, 0.45);
    let was = ledger(&r);
    let mut told = |r: &mut Room, what: &str, a: i32, of: &str, k: Value, made: usize, was: &mut BTreeMap<(u8, u32), Vec<f32>>| {
        fresh(r);
        let said = command(r, a, of, k);
        let now = ledger(r);
        compare(was, &now, made, true, what);
        *was = now;
        said
    };
    let mut was = was;
    told(&mut r, "take", 3, "goods", json!({"op":"take","kind":66}), 0, &mut was).unwrap();
    assert_eq!((held(&r, 3), all_out(&r)), (Some((66, COCKTAIL_GULPS)), GLASS_BLANKS));
    wait(&mut r, 0.5);
    let ahead = r.eye(&r.players[&3]) + Vector::NEG_Z;
    look(&mut r, 3, ahead);
    assert_eq!(told(&mut r, "the key", 3, "goods", json!({"op":"glass","real":true}), 0, &mut was).unwrap_err(), "glasses_out");
    told(&mut r, "stow", 3, "goods", json!({"op":"stow"}), 0, &mut was).unwrap();
    told(&mut r, "take again", 3, "goods", json!({"op":"take","kind":66}), 0, &mut was).unwrap();
    wait(&mut r, 0.5);
    // Served and taken with the key.
    told(&mut r, "serve", 3, "bar", json!({"op":"serve","place":5}), 0, &mut was).unwrap();
    assert!(r.bar.top[5].as_ref().unwrap().glass.is_none());
    told(&mut r, "take from the counter", 3, "bar", json!({"op":"take","place":5}), 0, &mut was).unwrap();
    wait(&mut r, 0.5);
    // Given: to one with free hands, and to one who holds a glass of the world.
    stand(&mut r, 2, 12.3, 0.45);
    told(&mut r, "give", 3, "goods", json!({"op":"give","to":2}), 0, &mut was).unwrap();
    assert_eq!(held(&r, 2), Some((66, COCKTAIL_GULPS)));
    wait(&mut r, 0.5);
    let i = r.glasses.iter().position(|g| g.out.as_ref().is_some_and(|o| o.ware.kind == 64)).unwrap();
    let spot = r.eye(&r.players[&3]) + Vector::NEG_Z;
    put(&mut r, i, spot, Rotation::IDENTITY);
    fresh(&mut r);
    look(&mut r, 3, spot);
    r.step();
    grab(&mut r, 3, i).unwrap();
    assert_eq!(all_there(&r), (17, 16, 48));
    was = ledger(&r);
    told(&mut r, "give to full hands", 2, "goods", json!({"op":"give","to":3}), 0, &mut was).unwrap();
    assert!(bag(&r, 3).contains(&(66, COCKTAIL_GULPS)), "into the bag of whom it was given to");
    // Mixed.
    fresh(&mut r);
    mix(&mut r, 1, 65, 95);
    let now = ledger(&r);
    compare(&was, &now, 1, true, "mix");
    assert_eq!((held(&r, 1), all_out(&r)), (Some((65, COCKTAIL_GULPS)), GLASS_BLANKS));
}

/// While one mixes, something comes into the hand: out of the bag, or from a friend. The finished cocktail does not take its place in the world.
#[test]
fn what_comes_to_a_mixing_hand_is_still_there_afterwards() {
    for by_friend in [false, true] {
        let mut r = evening(2);
        bar(&mut r, 1, json!({"op":"mix","kind":60})).unwrap();
        let steps = RECIPES[0];
        for (n, step) in steps.iter().enumerate() {
            wait(&mut r, f64::from(step.2) + 0.4);
            if n + 1 == steps.len() {
                r.stock_up(if by_friend { 2 } else { 1 }, MANDARIN, 1);
                if by_friend {
                    stand(&mut r, 2, 12.5, 1.);
                    goods(&mut r, 2, json!({"op":"take","kind":MANDARIN})).unwrap();
                    wait(&mut r, 0.5);
                    goods(&mut r, 2, json!({"op":"give","to":1})).unwrap();
                } else { goods(&mut r, 1, json!({"op":"take","kind":MANDARIN})).unwrap(); }
                assert_eq!(r.has(1, MANDARIN), 1);
            }
            bar(&mut r, 1, json!({"op":"step","n":n,"q":95})).unwrap();
        }
        assert_eq!((held(&r, 1), r.has(1, MANDARIN)), (Some((60, COCKTAIL_GULPS)), 1), "by a friend: {by_friend}");
    }
}

/// Five minutes on the counter and nobody has taken it: it goes back to whom it was made for or who set it down, if he is here and has room for it; else it is cleared away as it always was.
#[test]
fn cleared_off_the_counter_a_drink_goes_home_to_whoever_is_here() {
    for (out, gone, full) in [(0, false, false), (GLASS_BLANKS, false, false), (0, true, false), (GLASS_BLANKS, true, false), (0, false, true)] {
        let mut r = evening(3);
        let (tick, far) = (r.tick, r.map.point([-60., 0.5, -20.]));
        for n in 0..out { r.bar_glass_out(&marked(64, n as u32), tick, Pose::from_translation(far + Vector::X * n as f32), 2).unwrap(); }
        bar(&mut r, 3, json!({"op":"order","kind":61})).unwrap();
        for (kind, place) in [(61, 6), (62, 7)] {
            mix(&mut r, 1, kind, 95);
            stand(&mut r, 1, 11.65, 2.4);
            r.glasses.iter_mut().filter_map(|g| g.out.as_mut()).for_each(|o| o.idle = 0);
            bar(&mut r, 1, json!({"op":"serve","place":place})).unwrap();
            assert_eq!(r.bar.top[place as usize].as_ref().unwrap().glass.is_none(), out > 0);
        }
        if gone { r.leave(3).unwrap(); }
        if full { for n in 0..PRESENT_BAG { give(&mut r, 3, marked(66, n as u32)); } }
        wait(&mut r, STANDS_FOR + 1.);
        assert!(r.bar.top.iter().all(Option::is_none) && all_out(&r) == out, "the counter is clear");
        assert_eq!(bag(&r, 1), [(62, COCKTAIL_GULPS)], "to who set it down");
        let has = r.goods.bags.get(&3).map_or(0, |b| b.open.iter().filter(|(w, _)| w.kind == 61).count());
        assert_eq!(has, usize::from(!gone && !full), "to who had asked for it: {out} out, gone {gone}, full {full}");
        assert!(r.goods.kept.values().all(|b| b.open.iter().all(|w| w.kind != 61)), "and once only");
    }
}

/// Evenings at a crowded bar, by dice: taken, put away, switched, set down, slid, grabbed, let go, given, mixed, gone home with, come back for, cleared away. Whatever happens, no drink is
/// ever gone that had something in it, none is there twice, and nothing but running out makes one less. There are only six blank glasses for eight guests, so that they are all out most of the time.
#[test]
fn by_dice_no_drink_is_ever_lost_or_doubled() {
    let mut done: BTreeMap<&str, usize> = BTreeMap::new();
    let (mut dry, mut turns, mut reused) = (0, 0, 0);
    for seed in 1..=12u64 {
        let mut r = evening(9);
        r.set_role(9, StageRole::Host).unwrap();
        bar(&mut r, 9, json!({"op":"open","on":true})).unwrap();
        r.glasses.truncate(6);
        let blanks = r.glasses.len();
        let (mut n, mut dice) = (0u32, seed);
        for a in 1..=8 { for k in 0..8u8 { n += 1; give(&mut r, a, marked(60 + k, n)); } }
        let place = |r: &mut Room, a: i32| if a <= 3 { stand(r, a, 10.6 + a as f32 * 1.3, 2.4) } else { stand(r, a, 9.4 + (a - 3) as f32 * 0.95, 0.45) };
        for a in 1..=8 { place(&mut r, a); }
        let mut was = ledger(&r);
        for turn in 0..1200u32 {
            turns += 1;
            let mut roll = |n: u64| { dice = goods_mix(dice, u64::from(turn) + 77); dice % n };
            let a = 1 + roll(8) as i32;
            let (kind, spot, other, act) = (60 + roll(8) as u8, roll(24) as u8, 1 + roll(8) as i32, roll(20));
            let mut made = 0;
            for g in 1..=8 {
                let at = if roll(2) == 0 { r.counter_place(roll(24) as usize) + Vector::Y * 0.1 } else { r.eye(&r.players[&g]) + Vector::new(0., -0.2, if g <= 3 { -1. } else { 1. }) };
                look(&mut r, g, at);
            }
            let full = all_out(&r) == blanks;
            let (what, went) = match act {
                0..=3 => {
                    let before = (r.bar_glass_held(a).is_some(), full);
                    let went = goods(&mut r, a, json!({"op":"take","kind":kind})).is_ok();
                    // (All were out, and yet it came as a glass: one that lay about went home for it.)
                    reused += usize::from(went && before == (false, true) && r.bar_glass_held(a).is_some());
                    (if full { "take with all out" } else { "take" }, went)
                }
                4 => ("keep", goods(&mut r, a, json!({"op":"keep"})).is_ok()),
                5 | 6 => ("glass", goods(&mut r, a, json!({"op":"glass","real":true})).is_ok()),
                7 => ("good", goods(&mut r, a, json!({"op":"glass","real":false})).is_ok()),
                8 => ("stow", goods(&mut r, a, json!({"op":"stow"})).is_ok()),
                9 => ("give", goods(&mut r, a, json!({"op":"give","to":other})).is_ok()),
                10 | 11 => (if full { "serve with all out" } else { "serve" }, bar(&mut r, a, json!({"op":"serve","place":spot,"slide":spot % 2 == 0})).is_ok()),
                12 => {
                    // (Where something stands, if anything does.)
                    let stands: Vec<usize> = (0..COUNTER).filter(|k| r.bar.top[*k].is_some()).collect();
                    let spot = stands.get(roll(24) as usize % stands.len().max(1)).copied().unwrap_or(spot.into());
                    ("take from the counter", bar(&mut r, a, json!({"op":"take","place":spot})).is_ok())
                }
                13 | 14 => {
                    let i = roll(blanks as u64) as usize;
                    ("grab", r.glasses[i].out.is_some() && grab(&mut r, a, i).is_ok())
                }
                15 => ("let go", r.action(a, Action::PropRelease).is_ok()),
                16 => {
                    r.leave(a).unwrap();
                    compare(&was, &ledger(&r), 0, true, "leave");
                    r.join(a, format!("guest {a}")).unwrap();
                    place(&mut r, a);
                    ("come back", true)
                }
                17 => {
                    // A whole recipe, and something comes to the hand in the middle of it.
                    let went = bar(&mut r, a, json!({"op":"mix","kind":60})).is_ok();
                    if went {
                        for (k, step) in RECIPES[0].iter().enumerate() {
                            wait(&mut r, f64::from(step.2));
                            compare(&was, &ledger(&r), 0, true, "waiting while mixing");
                            if k == 3 { if roll(2) == 0 { let _ = goods(&mut r, a, json!({"op":"take","kind":kind})); } else { let _ = goods(&mut r, other, json!({"op":"give","to":a})); } }
                            let _ = bar(&mut r, a, json!({"op":"step","n":k,"q":80}));
                        }
                        made = 1;
                    }
                    ("mix", went)
                }
                18 => {
                    // A minute or two go by for what lies about.
                    let ages = [LITTER_TICKS, CUP_TIDY_TICKS][roll(2) as usize] + 1;
                    for i in 0..blanks { let prop = r.glasses[i].prop; if let Some(o) = r.glasses[i].out.as_mut().filter(|o| o.holder == 0) { o.idle += ages; r.props[prop].still += ages; } }
                    ("time for what lies about", true)
                }
                _ if roll(8) == 0 => {
                    let went = r.bar.top.iter().any(Option::is_some);
                    r.tick += crate::ticks(STANDS_FOR + 1.);
                    r.bar_step();
                    ("five minutes on the counter", went)
                }
                _ if roll(25) == 0 => { r.props_reset(); ("the host puts all back", true) }
                _ => ("nothing", true),
            };
            *done.entry(what).or_default() += usize::from(went);
            let now = ledger(&r);
            compare(&was, &now, made, true, &format!("{what} (guest {a}, turn {turn}, seed {seed})"));
            was = now;
            for _ in 0..1 + roll(4) {
                r.step();
                let now = ledger(&r);
                compare(&was, &now, 0, false, &format!("a step after {what} (guest {a}, turn {turn}, seed {seed})"));
                was = now;
            }
            // (What has run out is poured anew, so that there is something to lose to the end.)
            if turn % 40 == 39 {
                let have: usize = was.values().map(Vec::len).sum();
                for _ in have..64 { n += 1; give(&mut r, 1 + (n % 8) as i32, marked(60 + (n % 8) as u8, n)); }
                was = ledger(&r);
            }
            dry += usize::from(all_out(&r) == blanks);
        }
    }
    eprintln!("GLASSES by dice: {turns} turns, all glasses out in {dry} of them, {reused} times one that lay about went home for another; done: {done:?}");
    assert!(dry * 5 > turns && reused > 20, "the pool was dry often enough to say something: {dry} of {turns}, {reused} reused");
    for what in ["take", "take with all out", "keep", "glass", "good", "stow", "give", "serve", "serve with all out", "take from the counter", "grab", "let go", "come back", "mix", "five minutes on the counter", "the host puts all back"] {
        assert!(done.get(what).is_some_and(|n| *n >= 10), "«{what}» has hardly happened: {done:?}");
    }
}

/// What it costs: cargo test --release --lib glasses_cost -- --ignored --nocapture (nothing else running).
#[test]
#[ignore]
fn glasses_cost() {
    let time = |label: &str, held: usize, lying: usize| {
        let mut r = evening(58);
        let at = |a: i32| [-40. + (a % 10) as f32 * 1.6, -40. + (a / 10) as f32 * 1.6];
        for a in 1..=58 { let [x, z] = at(a); stand(&mut r, a, x, z); }
        steps(&mut r, 1.);
        let tick = r.tick;
        for n in 0..held {
            let a = n as i32 + 1;
            let eye = r.eye(&r.players[&a]);
            look(&mut r, a, eye + Vector::X);
            // (Who has a tree before his eyes has none: the line below says how many hold one.)
            let _ = r.bar_glass_to_hand(a, &ware(COCKTAIL + (n % 12) as u8), tick);
        }
        for n in 0..lying {
            let [x, z] = at(n as i32 + 1);
            let p = r.map.point([x + 0.8, 0.2, z + 0.8]);
            r.bar_glass_out(&ware(COCKTAIL + (n % 12) as u8), tick, Pose::from_translation(p), 1).unwrap();
        }
        let (mut all, mut told) = (vec![], vec![]);
        for t in 0..crate::ticks(12.) {
            for a in 1..=58 {
                let eye = r.eye(&r.players[&a]);
                let turn = t as f32 * 0.03 + a as f32;
                look(&mut r, a, eye + Vector::new(turn.cos(), -0.1, turn.sin()));
            }
            let from = std::time::Instant::now();
            r.step();
            all.push(from.elapsed().as_secs_f64() * 1e3);
            if t % 10 == 0 { let from = std::time::Instant::now(); std::hint::black_box(r.snapshot()); told.push(from.elapsed().as_secs_f64() * 1e3); }
        }
        let still = r.glasses.iter().filter(|g| g.out.is_some() && r.prop_holders(g.prop).next().is_some()).count();
        for v in [&mut all, &mut told] { v.sort_by(f64::total_cmp); }
        let of = |v: &[f64], q: f64| v[((v.len() - 1) as f64 * q) as usize];
        eprintln!("GLASSES {label}: 58 guests, {still} in hands of {held}, {lying} about; step ms median {:.3} p99 {:.3} worst {:.3}; the whole state {:.3}", of(&all, 0.5), of(&all, 0.99), of(&all, 1.), of(&told, 0.5));
    };
    for round in 0..2 {
        time(&format!("none, round {round}"), 0, 0);
        time(&format!("48 held, round {round}"), GLASS_BLANKS, 0);
        time(&format!("48 lying, round {round}"), 0, GLASS_BLANKS);
        time(&format!("24 and 24, round {round}"), 24, 24);
    }
}
