use super::*;

// What the one bag promises as a whole; each old thing's own rules are tested beside it (festive.rs, festive_props.rs, festive_gifts.rs,
// petards.rs, sparklers_tests.rs, train_ticket_tests.rs, drinks.rs).
fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("one bag".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }

/// One of everything there is, taken out one after another, put away again, and nothing is lost on the way.
#[test]
fn every_kind_there_is_comes_into_the_hand_and_goes_back() {
    let mut r = room(1);
    for g in GOODS.iter().filter(|g| g.ready) { r.stock_up(1, g.kind, 1); }
    let all: Vec<u8> = GOODS.iter().filter(|g| g.ready && !is_drink(g.kind)).map(|g| g.kind).collect();
    for &kind in &all {
        go(&mut r, 1, json!({"op":"take","kind":kind})).unwrap();
        assert_eq!(r.held(1), Some(kind));
        assert!(GOODS.iter().filter(|g| g.ready).all(|g| r.has(1, g.kind) == 1), "with {kind} in the hand");
    }
    go(&mut r, 1, json!({"op":"stow"})).unwrap();
    assert!(r.goods.hand(1).is_none() && GOODS.iter().filter(|g| g.ready).all(|g| r.has(1, g.kind) == 1));
    // The numbers are saved: none of them ever changes its meaning.
    let numbers: Vec<u8> = GOODS.iter().map(|g| g.kind).collect();
    assert_eq!(numbers[..14], [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13]);
    let mut once = numbers.clone(); once.sort(); once.dedup();
    assert_eq!(once.len(), numbers.len());
}

/// What a guest's row costs, and that only the row of whoever does something is another one.
#[test]
fn sixty_guests_with_ten_kinds_each_and_what_one_of_them_costs_the_others() {
    let mut r = room(60);
    for a in 1..=60 { for k in [0, 1, 2, 3, 5, 10, 12, 13, 20, 24] { r.stock_up(a, k, 2); } }
    let row = |r: &Room, a: i32| r.goods_row(a).to_string();
    let before: Vec<String> = (1..=60).map(|a| row(&r, a)).collect();
    let whole: usize = before.iter().map(String::len).sum();
    let festive = r.festive_snapshot().to_string().len();
    go(&mut r, 7, json!({"op":"take","kind":1})).unwrap();
    let changed: Vec<usize> = (1..=60).filter(|a| row(&r, *a as i32) != before[a - 1]).collect();
    assert_eq!(changed, [7]);
    assert_eq!(r.festive_snapshot().to_string().len(), festive, "nothing of it is told to everybody in the shop's own part");
    eprintln!("ONE BAG sixty with ten kinds each: {whole} bytes in a whole state, {} for one guest who takes something out; the shop's part {festive}", row(&r, 7).len());
    assert!(whole < 9000 && row(&r, 7).len() < 220);
}

/// Who throws, is thrown at, leaves, comes back and is saved at the worst moments: the number of things stays what it was.
#[test]
fn nothing_is_lost_or_doubled_whatever_happens_to_it() {
    let mut r = room(6);
    let kinds: Vec<u8> = vec![0, 1, 2, 3, BAG_CRACKER, BAG_TICKET, BAG_TREAT, MANDARIN];
    for a in 1..=6 { for &k in &kinds { r.stock_up(a, k, 3); } }
    let count = |r: &Room, k: u8| -> usize {
        let saved = r.goods_saved();
        saved.bags.values().map(|b| usize::from(b.sealed.get(&k).copied().unwrap_or(0) + b.gifts.get(&k).copied().unwrap_or(0)) + b.open.iter().chain(&b.worn).filter(|w| w.kind == k).count()).sum()
    };
    let mut seed = 7u64;
    let mut roll = |n: u64| { seed = goods_mix(seed, n + 1); seed % n };
    for step in 0..1500 {
        let a = 1 + roll(6) as i32;
        let k = kinds[roll(kinds.len() as u64) as usize];
        if !r.players.contains_key(&a) { r.join(a, format!("guest {a}")).unwrap(); }
        match roll(8) {
            0..=2 => { let _ = go(&mut r, a, json!({"op":"take","kind":k})); }
            3 => { let _ = go(&mut r, a, json!({"op":"stow"})); }
            4 if r.held(a).and_then(prop_kind).is_some() => { r.players.get_mut(&a).unwrap().thrown = None; let _ = go(&mut r, a, json!({"op":"throw","strength":0.3})); }
            5 if roll(6) == 0 => { r.leave(a).unwrap(); }
            6 => if let Some(p) = r.festive.items.keys().nth(roll(5) as usize).copied() {
                let yaw = 0.;
                if r.players.get(&a).is_some_and(|q| q.grab.is_none()) && r.prop_holders(p).next().is_none() {
                    r.goods_stow(a);
                    r.players.get_mut(&a).unwrap().grab = Some(Grab { prop: p, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw, rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
                    r.goods_out_step();
                    if roll(2) == 0 { let _ = go(&mut r, a, json!({"op":"keep"})); } else { r.players.get_mut(&a).unwrap().grab = None; }
                }
            },
            7 if step % 50 == 7 => {
                let text = serde_json::to_string(&r.goods_saved()).unwrap();
                let mut s = room(0);
                s.goods_load(serde_json::from_str(&text).unwrap());
                assert_eq!(serde_json::to_string(&s.goods_saved()).unwrap(), text, "a save reads back as it was");
            }
            _ => { r.tick += 5; r.goods_out_step(); r.festive_props_step(); }
        }
        for &k in &kinds { assert_eq!(count(&r, k), 18, "kind {k} after step {step}"); }
    }
}

/// What was poured and mixed is in the cup when it comes out of its cell again, to the drop; and in a save.
#[test]
fn one_long_frame_does_not_take_the_cup_out_of_the_hand() {
    let mut r = room(1);
    r.stock_up(1, BAG_DRINK + 2, 1);
    let at = r.map.point([0., 1.2, -13.]);
    r.physics.bodies[r.players[&1].body].set_translation(at, true);
    r.tick += HOLD_SILENCE * 20; // (a new room's clock stands at nothing: three seconds ago must have been)
    r.step();
    let seq = r.players[&1].last_seq + 1;
    r.input(1, Input { seq, yaw: 180., pitch: -30., ..Default::default() }).unwrap();
    go(&mut r, 1, json!({"op":"take","kind":BAG_DRINK + 2})).unwrap();
    let cup = r.festive.gift.handed.back().unwrap().1;
    let held = |r: &Room| r.players[&1].grab.as_ref().is_some_and(|g| g.prop == cup);
    assert!(held(&r));
    // A second and a half without a word, then the game goes on; three seconds are silence.
    r.players.get_mut(&1).unwrap().input_tick = r.tick - HOLD_SILENCE * 3 / 2;
    r.step();
    assert!(held(&r), "a second and a half is a long frame");
    r.players.get_mut(&1).unwrap().input_tick = r.tick - HOLD_SILENCE * 3;
    r.step();
    assert!(!held(&r), "three seconds are silence");
}

#[test]
fn a_cup_put_away_keeps_exactly_what_is_in_it() {
    let mut r = room(1);
    let d = 2; // a tea from a table
    let prop = r.drinks[d].prop;
    let hold = |r: &mut Room, prop: usize| { r.players.get_mut(&1).unwrap().grab = Some(Grab { prop, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw: 0., rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None }); };
    let kept = CupKept { kind: 2, amount: 0.63, mix: Some([0.5, 0., 0.5, 0., 0., 0.]), bar: vec![], toppings: 0b1, extras: vec![(0, 1)] };
    r.drinks[d].unpack(&kept);
    let was = r.drinks[d].pack(2);
    hold(&mut r, prop);
    go(&mut r, 1, json!({"op":"keep"})).unwrap();
    assert!(r.players[&1].grab.is_none());
    assert_eq!((r.goods.bags[&1].open[0].0.kind, r.goods.bags[&1].open[0].0.cup.as_ref()), (BAG_DRINK + 2, Some(&was)));
    assert_eq!(r.drinks[d].pack(2).amount, 1., "the cup itself is back on its table, full");
    // Over a restart, and out again.
    let text = serde_json::to_string(&r.goods_saved()).unwrap();
    r.leave(1).unwrap();
    r.goods.kept.clear();
    r.goods_load(serde_json::from_str(&text).unwrap());
    r.join(1, "guest 1".into()).unwrap();
    let at = r.map.point([0., 1.2, -13.]);
    r.physics.bodies[r.players[&1].body].set_translation(at, true);
    r.step();
    let seq = r.players[&1].last_seq + 1;
    r.input(1, Input { seq, yaw: 180., pitch: -30., ..Default::default() }).unwrap();
    go(&mut r, 1, json!({"op":"take","kind":BAG_DRINK + 2})).unwrap();
    let out = r.festive.gift.handed.back().unwrap().1;
    let e = r.drinks.iter().position(|c| c.prop == out).unwrap();
    let now = r.drinks[e].pack(2);
    assert_eq!((now.mix, now.toppings, now.extras.clone()), (was.mix, was.toppings, was.extras.clone()));
    assert!((now.amount - was.amount).abs() < 1e-3 && r.has(1, BAG_DRINK + 2) == 0);
    // One as it was served is a new one, an empty one is nothing.
    r.drinks[d].fill();
    hold(&mut r, prop);
    go(&mut r, 1, json!({"op":"keep"})).unwrap();
    assert_eq!(r.goods.bags[&1].sealed.get(&(BAG_DRINK + 2)), Some(&1));
    r.drinks[d].unpack(&CupKept { amount: 0., ..kept });
    hold(&mut r, prop);
    go(&mut r, 1, json!({"op":"keep"})).unwrap();
    assert_eq!((r.has(1, BAG_DRINK + 2), r.players[&1].grab.is_none()), (1, true));
}
