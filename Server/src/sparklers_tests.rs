use super::*;
fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("sparklers".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn stand(r: &mut Room, a: i32, at: [f32; 3], yaw: f32, pitch: f32) {
    let to = r.map.point(at);
    let p = &r.players[&a];
    r.physics.bodies[p.body].set_translation(to, true);
    let seq = p.last_seq + 1;
    r.input(a, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
    // (The scene query meets a moved body from the next tick on.)
}
fn act(r: &mut Room, a: i32, mode: &str) -> Result<()> {
    r.action(a, serde_json::from_value(json!({"action":"festive_use","kind":SPARKLER,"mode":mode})).unwrap())
}
fn give(r: &mut Room, a: i32, n: u8) { r.festive.bags.entry(a).or_default().counts[SPARKLER] = n; }
fn hands(r: &Room, a: i32) -> Vec<u8> { let mut h: Vec<_> = r.festive.events.iter().filter(|e| e.actor == a && e.kind == SPARKLER && e.until > r.tick).map(|e| e.hand).collect(); h.sort(); h }
const HALL: [f32; 3] = [0., 0.85, -5.];
/// Open snow west of the stall (the bonfire tests stand here too).
const SNOW: [f32; 3] = [17., 0.85, -25.];

#[test]
fn any_number_burns_one_in_each_hand_and_the_rest_put_down() {
    for (place, snow) in [(HALL, false), (SNOW, true)] {
        let mut r = room(1);
        stand(&mut r, 1, place, 0., 0.);
        r.step();
        give(&mut r, 1, 10);
        act(&mut r, 1, "equip").unwrap();
        act(&mut r, 1, "use").unwrap();
        assert_eq!((hands(&r, 1), r.festive.bags[&1].held), (vec![IN_LEFT], Some(SPARKLER)), "the next is in the hand already");
        act(&mut r, 1, "use").unwrap();
        assert_eq!((hands(&r, 1), r.festive.bags[&1].held), (vec![IN_LEFT, IN_RIGHT], None));
        for n in 3..=10 {
            act(&mut r, 1, "equip").unwrap();
            act(&mut r, 1, "use").unwrap();
            assert_eq!(hands(&r, 1).len(), n, "all burn on");
            assert_eq!(hands(&r, 1).iter().filter(|h| **h == 0).count(), n - 2);
        }
        assert_eq!(act(&mut r, 1, "equip").unwrap_err(), "no_item");
        let foot = r.physics.bodies[r.players[&1].body].translation() - Vector::Y * 0.85;
        for e in r.festive.events.iter().filter(|e| e.hand == 0) {
            let at = Vector::from_array(e.at);
            assert!((at - foot).length() < 1.3 && (at.y - foot.y).abs() < 0.35, "{at:?} beside {foot:?}");
            let up = e.up.unwrap()[1];
            assert!(if snow { up > 0.9 } else { up < 0.2 }, "stands in snow, lies on a floor: {up} at {at:?}");
        }
        // Twelve seconds each, and nothing is left.
        r.tick += crate::ticks(SPARKLER_SECONDS as f64);
        r.festive_step();
        assert!(r.festive.events.is_empty());
    }
}
#[test]
fn the_key_puts_the_burning_one_where_one_looks_and_it_outlives_its_owner() {
    let mut r = room(2);
    stand(&mut r, 1, SNOW, 0., 50.);
    r.step();
    give(&mut r, 1, 1);
    assert_eq!(act(&mut r, 1, "plant").unwrap_err(), "not_holding_item");
    act(&mut r, 1, "equip").unwrap();
    act(&mut r, 1, "use").unwrap();
    act(&mut r, 1, "plant").unwrap();
    let e = &r.festive.events[0];
    let eye = r.eye(&r.players[&1]);
    let line = (Vector::from_array(e.at) - eye).normalize();
    assert!(line.dot(aim(0., 50.)) > 0.99, "where they look");
    // It lights another guest's cracker or candle like any flame, and burns on when its owner goes home.
    let tip = r.spark_tip(e).unwrap();
    assert!(r.fire_flame_at(tip, 0., None).is_some());
    r.leave(1).unwrap();
    assert_eq!(r.festive.events.len(), 1);
}
#[test]
fn stow_still_puts_one_out_for_an_older_mod() {
    let mut r = room(1);
    stand(&mut r, 1, HALL, 0., 0.);
    give(&mut r, 1, 1);
    act(&mut r, 1, "equip").unwrap();
    act(&mut r, 1, "use").unwrap();
    act(&mut r, 1, "stow").unwrap();
    assert!(r.festive.events.is_empty());
}
#[test]
fn the_stall_never_runs_out_and_the_bag_never_fills_with_them() {
    let mut r = room(1);
    r.quest.scores.entry(1).or_insert(Score { name: "guest 1".into(), ..Default::default() }).coins = 200;
    let counter = r.map.stall.as_ref().unwrap().counter;
    let at = r.map.point([counter[0] - 0.65, 1., counter[2]]);
    r.physics.bodies[r.players[&1].body].set_translation(at, true);
    let before = r.tokens(1);
    for n in 1..=60 {
        r.action(1, serde_json::from_value(json!({"action":"festive_buy","physical":true,"kind":SPARKLER})).unwrap()).unwrap();
        assert_eq!(r.tokens(1), before - 2 * n, "two coins each");
    }
    assert!(r.festive.bags[&1].counts[SPARKLER] >= 54);
    // The other goods have their six places still.
    for _ in 0..6 { r.festive_buy(1, 0).unwrap(); }
    assert_eq!(r.festive_buy(1, 0).unwrap_err(), "bag_full");
}
#[test]
fn a_physical_one_lights_by_the_key_beside_burning_ones_and_still_by_touch() {
    let mut r = room(1);
    stand(&mut r, 1, HALL, 0., 0.);
    give(&mut r, 1, 2);
    act(&mut r, 1, "equip").unwrap(); act(&mut r, 1, "use").unwrap(); act(&mut r, 1, "use").unwrap();
    let mut all = (0..r.props.len()).filter(|&i| r.map.festive_kind(i) == Some(SPARKLER)).collect::<Vec<_>>();
    all.truncate(2);
    let hold = r.physics.bodies[r.players[&1].body].translation() + Vector::new(0., 0.4, 2.6);
    for (n, &p) in all.iter().enumerate() {
        r.festive.items.insert(p, FestiveItem { prop: p, kind: SPARKLER, owner: 0, slot: -1, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
        r.festive_place(p, Pose::from_translation(hold + Vector::X * 0.08 * n as f32), true);
    }
    r.step();
    assert!(r.sparkler_light(all[0], 1));
    assert!(!r.sparkler_lit_prop(all[1]));
    r.step();
    assert!(r.sparkler_lit_prop(all[1]), "caught from the one beside it");
    assert_eq!((hands(&r, 1).len(), hands(&r, 0).len()), (3, 1), "the one nobody holds is nobody's");
}
#[test]
fn sixty_guests_with_five_each_and_what_they_cost_on_the_wire() {
    let mut r = room(60);
    for a in 1..=60 {
        stand(&mut r, a, [(a % 10) as f32 * 1.1 - 5., 0.85, -2. - (a / 10) as f32 * 1.2], a as f32 * 30., 0.);
        give(&mut r, a, 5);
    }
    let t = std::time::Instant::now();
    for _ in 0..100 { r.step(); }
    eprintln!("a step with none: {:?}", t.elapsed() / 100);
    for _ in 0..5 { for a in 1..=60 { act(&mut r, a, "equip").unwrap(); act(&mut r, a, "use").unwrap(); } }
    assert_eq!(r.festive.events.len(), 300);
    let state = r.snapshot();
    let sparks = state["sparks"].to_string().len();
    let events = state["festive"]["events"].to_string().len();
    assert_eq!(state["sparks"].as_array().unwrap().len(), 300);
    assert_eq!(state["festive"]["events"].as_array().unwrap().len(), 60, "an older mod is told of one a guest");
    eprintln!("300 sparklers: sparks {sparks} bytes, events {events} bytes, whole state {} bytes", state.to_string().len());
    assert!(sparks < 12500 && events < 8500);
    let t = std::time::Instant::now();
    for _ in 0..100 { r.step(); }
    eprintln!("a step with them: {:?}", t.elapsed() / 100);
}
#[test]
fn only_a_client_gone_mad_meets_the_guard() {
    let mut r = room(1);
    stand(&mut r, 1, HALL, 0., 0.);
    r.step();
    give(&mut r, 1, 200);
    for _ in 0..SPARKLER_FLOOD { act(&mut r, 1, "equip").unwrap(); act(&mut r, 1, "use").unwrap(); }
    act(&mut r, 1, "equip").unwrap();
    assert_eq!(act(&mut r, 1, "use").unwrap_err(), "cannot_use");
    assert_eq!(r.festive.bags[&1].counts[SPARKLER], 200 - SPARKLER_FLOOD as u8, "and it costs nothing");
}
