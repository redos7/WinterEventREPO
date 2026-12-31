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
