use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("salute".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }
fn allow(r: &mut Room, a: i32, on: bool) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"salutes","allow":on}})).unwrap()) }
fn wait(r: &mut Room, seconds: f64) { for _ in 0..(seconds * 20.).round() as u64 { r.tick += crate::ticks(0.05); r.goods_step(); } }
/// Bought: the host's gifts have a rule of their own (three of a kind out at once).
fn have(r: &mut Room, a: i32, kind: u8) { let tick = r.tick; r.goods.bags.entry(a).or_default().put(Ware::new(good(kind.into()).unwrap()), tick); go(r, a, json!({"op":"take","kind":kind})).unwrap(); wait(r, 0.5); }
fn stand(r: &mut Room, a: i32, at: [f32; 3]) -> Vector {
    let top = r.map.point(at);
    let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
    let (_, d) = r.physics.cast_ray(&Ray::new(top, Vector::NEG_Y), 14., true, fixed).expect("ground");
    let feet = top - Vector::Y * d;
    let (b, half) = (r.players[&a].body, r.players[&a].half());
    r.physics.bodies[b].set_translation(feet + Vector::Y * (half + 0.01), true);
    r.players.get_mut(&a).unwrap().grounded = true;
    feet
}
/// The open field north of the hall and the ones beside it: a place for each guest with the sky over them and over the snow before them.
fn yard(r: &mut Room, a: i32) -> Vector {
    let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
    let mut n = 0;
    for z in 0..14 { for x in -14..14 {
        let (x, z) = (x as f32 * 2.7, 13. + z as f32 * 1.9);
        let open = |x: f32, z: f32| {
            let top = r.map.point([x, 40., z]);
            r.physics.cast_ray(&Ray::new(top, Vector::NEG_Y), 60., true, fixed).is_some_and(|(_, d)| top.y - d < r.map.point([x, 0.35, z]).y && !r.bonfire_covered(top - Vector::Y * (d - 1.2), 0.3))
        };
        if (-1..=1).all(|i| (0..4).all(|k| open(x + i as f32 * 0.6, z + k as f32 * 0.6))) { n += 1; if n == a { return stand(r, a, [x, 6., z]); } }
    } }
    panic!("only {n} open places");
}
fn look(r: &mut Room, a: i32, yaw: f32, pitch: f32) { let seq = r.players[&a].last_seq + 1; r.input(a, Input { seq, yaw, pitch, ..Default::default() }).unwrap(); }
fn outs(r: &Room, kind: u8) -> Vec<GoodsEvent> { r.goods.events.iter().filter(|e| e.what == DID_OUT && e.kind == kind).cloned().collect() }
const PLANTED: [u8; 8] = [BLOOM, WILLOW, FLAKE, BIRD, VEIL, GALAXY, BATTERY, VOLLEY];

#[test]
fn each_of_the_eight_is_set_down_lit_and_seen_to_its_end() {
    for kind in PLANTED {
        let mut r = room(2);
        have(&mut r, 1, kind);
        let feet = yard(&mut r, 1);
        go(&mut r, 1, json!({"op":"use"})).unwrap();
        assert!(r.goods.hand(1).is_none(), "{kind} has left the hand");
        let e = outs(&r, kind)[0].clone();
        let far = (e.at - feet).with_y(0.).length();
        assert!(e.v & FOUNTAIN_LIT == 1 && (0.9..2.3).contains(&far) && (e.at.y - feet.y).abs() < 0.6, "{kind}: {far} m off, {:?}", e.at);
        // A latecomer is told of it as well, with the moment it began.
        wait(&mut r, 6.);
        r.join(9, "late".into()).unwrap();
        let told = r.goods_told(true);
        assert!(told.as_array().unwrap().iter().any(|t| t[2] == kind && t[5] == e.start), "{told}");
        wait(&mut r, salute_burns(kind));
        assert!(outs(&r, kind).is_empty(), "{kind} is over");
    }
}

#[test]
fn under_a_roof_the_guest_is_told_why_and_keeps_it() {
    for kind in PLANTED.into_iter().chain([CANDLE]) {
        let mut r = room(1);
        have(&mut r, 1, kind);
        stand(&mut r, 1, [0., 2., 0.]);
        assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "salute_needs_sky", "{kind} in the hall");
        if kind != CANDLE { assert_eq!(go(&mut r, 1, json!({"op":"hold","on":true})).unwrap_err(), "salute_needs_sky"); }
        assert_eq!(r.goods.hand(1).unwrap().ware.kind, kind);
        assert!(r.goods.events.iter().all(|e| e.what != DID_OUT));
    }
}

#[test]
fn a_candle_throws_eight_balls_over_the_heads() {
    let mut r = room(2);
    have(&mut r, 1, CANDLE);
    let feet = yard(&mut r, 1);
    look(&mut r, 1, 0., 10.);
    // A friend stands right before it, and its guest even looks down a little.
    let b = r.players[&2].body;
    r.physics.bodies[b].set_translation(feet + Vector::new(0., 1.0, 2.0), true);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert!(outs(&r, CANDLE).is_empty(), "its fuse burns first");
    let mut seen = BTreeMap::new();
    for _ in 0..260 { wait(&mut r, 0.05); for e in outs(&r, CANDLE) { seen.entry(e.v & 0xff).or_insert(e); } }
    assert_eq!(seen.keys().copied().collect::<Vec<_>>(), (0..8).collect::<Vec<_>>());
    assert!(r.goods.hand(1).is_none(), "an empty tube is thrown away");
    let head = r.eye(&r.players[&2]);
    for e in seen.values() {
        assert!((e.way.length() - 1.).abs() < 0.01 && e.way.y >= CANDLE_LOWEST.to_radians().sin() - 0.001, "never flat: {:?}", e.way);
        let near = (0..90).map(|k| (e.at + e.way * (k as f32 * 0.1)).distance(head)).fold(f32::MAX, f32::min);
        assert!(near > 0.7, "passes a face at {near} m");
        let ends = (e.v >> 8) as f32 / 1000.;
        assert!((0.05..=BALL_BURNS + 0.001).contains(&ends));
    }
    let starts: Vec<u64> = seen.values().map(|e| e.start).collect();
    for w in starts.windows(2) { let gap = (w[1] - w[0]) as f64 / crate::ticks(1.) as f64; assert!((gap - CANDLE_PACE).abs() < 0.12, "{gap}"); }
}

#[test]
fn a_candle_carried_inside_goes_out_and_keeps_its_balls() {
    let mut r = room(1);
    have(&mut r, 1, CANDLE);
    yard(&mut r, 1);
    look(&mut r, 1, 0., -40.);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, CANDLE_FUSE + CANDLE_PACE * 2. + 0.2);
    let left = r.goods.hand(1).unwrap().ware.uses;
    assert_eq!(left, 5);
    stand(&mut r, 1, [0., 2., 0.]);
    wait(&mut r, 3.);
    let h = r.goods.hand(1).unwrap().ware.clone();
    assert_eq!((h.uses, h.phase), (5, 0), "out, and nothing lost");
    go(&mut r, 1, json!({"op":"stow"})).unwrap();
    let saved: SavedGoods = serde_json::from_value(serde_json::to_value(r.goods_saved()).unwrap()).unwrap();
    assert_eq!((saved.bags["guest 1"].open[0].kind, saved.bags["guest 1"].open[0].uses), (CANDLE, 5));
    // Out in the yard again it burns on.
    yard(&mut r, 1);
    go(&mut r, 1, json!({"op":"take","kind":CANDLE})).unwrap();
    wait(&mut r, 0.5);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, CANDLE_FUSE + 0.1);
    assert_eq!(r.goods.hand(1).unwrap().ware.uses, 4);
}

#[test]
fn a_ball_ends_at_the_first_wall() {
    let mut r = room(1);
    let feet = stand(&mut r, 1, [0., 6., 14.]);
    // Towards the hall's north wall and roof, from close by.
    let from = feet + Vector::Y * 1.4;
    let hall = r.map.point([0., 4., 0.]);
    let hit = r.ball_ends(from, (hall - from).normalize());
    let free = r.ball_ends(from, Vector::new(0., 0.8, 0.6));
    assert!(hit < free && (free - BALL_BURNS).abs() < 0.001, "{hit} against {free}");
}

#[test]
fn a_row_set_down_unlit_waits_for_any_match_and_goes_home_with_its_owner() {
    let mut r = room(3);
    for kind in [BLOOM, GALAXY] { have(&mut r, 1, kind); yard(&mut r, 1); go(&mut r, 1, json!({"op":"hold","on":true})).unwrap(); }
    assert!(outs(&r, BLOOM)[0].v & FOUNTAIN_LIT == 0 && outs(&r, GALAXY)[0].v & FOUNTAIN_LIT == 0);
    // Saved now, they belong to whoever put them there.
    assert_eq!(r.goods_saved().bags["guest 1"].sealed, BTreeMap::from([(BLOOM, 1), (GALAXY, 1)]));
    let at = outs(&r, BLOOM)[0].at;
    let half = r.players[&2].half();
    let b = r.players[&2].body;
    r.physics.bodies[b].set_translation(at + Vector::new(0.3, half, 0.3), true);
    go(&mut r, 2, json!({"op":"light"})).unwrap();
    assert!(outs(&r, BLOOM)[0].v & FOUNTAIN_LIT == 1, "a friend's match will do");
    r.goods_leave(1);
    assert!(outs(&r, GALAXY).is_empty() && outs(&r, BLOOM).len() == 1, "the unlit one goes home, the burning one burns on");
    r.goods_rejoin(1);
    assert_eq!(r.goods.bags[&1].sealed.get(&GALAXY), Some(&1));
}

#[test]
fn sixty_guests_light_sixty_and_nobody_is_refused() {
    let mut r = room(60);
    let quiet = r.goods_told(true).to_string().len();
    let kind_of = |a: i32| PLANTED[a as usize % 8];
    for a in 1..=60 { have(&mut r, a, kind_of(a)); }
    // All in the same moment.
    for a in 1..=60 { let kind = kind_of(a); yard(&mut r, a); go(&mut r, a, json!({"op":"use"})).unwrap_or_else(|e| panic!("guest {a}, {kind}: {e}")); }
    let burning = r.goods.events.iter().filter(|e| e.what == DID_OUT && e.v & FOUNTAIN_LIT != 0).count();
    let bytes = r.goods_told(true).to_string().len() - quiet;
    println!("{burning} of sixty burn at once: {bytes} bytes told once");
    assert!(burning == 60 && bytes < 5000, "{burning} {bytes}");
}

#[test]
fn the_host_has_one_switch_for_all_that_burns() {
    let mut r = room(3);
    r.set_role(1, StageRole::Host).unwrap();
    assert_eq!(allow(&mut r, 2, false).unwrap_err(), "host_required");
    have(&mut r, 2, BLOOM);
    yard(&mut r, 2);
    go(&mut r, 2, json!({"op":"use"})).unwrap();
    wait(&mut r, 5.);
    have(&mut r, 3, VEIL);
    yard(&mut r, 3);
    go(&mut r, 3, json!({"op":"use"})).unwrap();
    allow(&mut r, 1, false).unwrap();
    // One is in the air and fades within two seconds; the other's fuse had only begun: it is back in its guest's bag.
    assert!(outs(&r, VEIL).is_empty() && r.goods.bags[&3].sealed.contains_key(&VEIL));
    wait(&mut r, 2.2);
    assert!(outs(&r, BLOOM).is_empty());
    assert!(r.goods_prices().as_array().unwrap().iter().all(|p| !powder(p[0].as_u64().unwrap() as u8)), "none for sale");
    for kind in [VEIL, CANDLE] { let tick = r.tick; r.goods.bags.entry(3).or_default().put(Ware::new(good(kind.into()).unwrap()), tick); assert_eq!(go(&mut r, 3, json!({"op":"take","kind":kind})).unwrap_err(), "salutes_off"); }
    let saved: SavedGoods = serde_json::from_value(serde_json::to_value(r.goods_saved()).unwrap()).unwrap();
    assert!(saved.salutes_off, "it stays so over a restart");
    allow(&mut r, 1, true).unwrap();
    go(&mut r, 3, json!({"op":"take","kind":VEIL})).unwrap();
}

#[test]
fn a_whirling_galaxy_lights_the_rocket_beside_it() {
    let mut r = room(1);
    for (kind, lit) in [(BLOOM, false), (GALAXY, true)] { have(&mut r, 1, kind); yard(&mut r, 1); go(&mut r, 1, if lit { json!({"op":"use"}) } else { json!({"op":"hold","on":true}) }).unwrap(); }
    let near = outs(&r, BLOOM)[0].at.distance(outs(&r, GALAXY)[0].at) < FOUNTAIN_CATCH;
    wait(&mut r, 6.);
    assert_eq!(outs(&r, BLOOM)[0].v & FOUNTAIN_LIT == 1, near, "only within reach of its sparks");
}
