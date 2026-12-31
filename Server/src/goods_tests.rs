use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("goods".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn at_stall(r: &mut Room, a: i32) {
    let c = r.map.stall.as_ref().unwrap().counter;
    let at = r.map.point([c[0] - 0.65, 1., c[2]]);
    let b = r.players[&a].body;
    r.physics.bodies[b].set_translation(at, true);
}
fn place(r: &mut Room, a: i32, at: Vector) {
    let b = r.players[&a].body;
    r.physics.bodies[b].set_translation(at, true);
}
fn rich(r: &mut Room, a: i32) { r.quest.scores.entry(a).or_insert(Score { name: format!("guest {a}"), ..Default::default() }).coins = 90; }
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> {
    // As it comes over the wire.
    r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap())
}
fn wait(r: &mut Room, seconds: f64) { r.tick += crate::ticks(seconds); r.goods_step(); }
/// One of their own (bought) in the hand.
fn have(r: &mut Room, a: i32, kind: u8) {
    let tick = r.tick;
    r.goods.bags.entry(a).or_default().put(Ware::new(good(kind.into()).unwrap()), tick);
    go(r, a, json!({"op":"take","kind":kind})).unwrap();
    wait(r, 0.4);
}
fn uses(r: &Room, a: i32) -> u8 { r.goods.hand(a).map_or(0, |h| h.ware.uses) }
/// Side by side in the hall, on the floor.
fn pair(r: &mut Room, a: i32, b: i32) {
    let at = r.map.point([0., 0.9, 0.]);
    place(r, a, at);
    place(r, b, at + Vector::X * 1.2);
}

#[test]
fn bought_over_the_counter_into_the_hand_and_the_next_into_the_bag() {
    let mut r = room(1);
    at_stall(&mut r, 1);
    assert_eq!(r.tokens(1), 3);
    go(&mut r, 1, json!({"op":"buy","kind":MANDARIN})).unwrap();
    assert_eq!((r.tokens(1), r.goods.hand(1).unwrap().ware.kind, r.goods.hand(1).unwrap().from), (2, MANDARIN, -1));
    go(&mut r, 1, json!({"op":"buy","kind":CHESTNUTS})).unwrap();
    assert_eq!(r.tokens(1), 0);
    assert_eq!(r.goods.bags[&1].sealed, BTreeMap::from([(CHESTNUTS, 1)]));
    assert_eq!(go(&mut r, 1, json!({"op":"buy","kind":COOKIE})).unwrap_err(), "no_tokens");
    assert_eq!(go(&mut r, 1, json!({"op":"buy","kind":14})).unwrap_err(), "invalid_festive");
    place(&mut r, 1, Vector::ZERO);
    rich(&mut r, 1);
    assert_eq!(go(&mut r, 1, json!({"op":"buy","kind":COOKIE})).unwrap_err(), "out_of_reach");
}

/// Buying: nobody is refused because others have one. A gift to all lands with all of them.
#[test]
fn sixty_guests_buy_one_of_each_in_the_same_moment_and_hold_them_all_at_once() {
    let mut r = room(60);
    r.set_role(1, StageRole::Host).unwrap();
    for a in 1..=60 { rich(&mut r, a); at_stall(&mut r, a); }
    // (The baskets' ornaments have no price: they are never sold, goods_glass_tests.rs.)
    let kinds: Vec<u8> = GOODS.iter().filter(|g| g.ready && g.price > 0 && usize::from(g.kind) >= GOODS_FIRST).map(|g| g.kind).collect();
    for &kind in &kinds {
        for a in 1..=60 { go(&mut r, a, json!({"op":"buy","kind":kind})).unwrap(); }
        r.tick += crate::ticks(GIFT_SPACING);
        r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"gift","kind":kind,"count":3,"to":"all","press":kind}})).unwrap()).unwrap();
        assert_eq!(r.festive.gift.notes.last().unwrap().given.len(), 60);
        assert!(r.festive.gift.notes.last().unwrap().full.is_empty());
    }
    for a in 1..=60 {
        for &kind in &kinds {
            go(&mut r, a, json!({"op":"take","kind":kind})).unwrap();
            assert_eq!(r.goods.hand(a).unwrap().ware.kind, kind);
        }
        let row = r.goods_row(a);
        let all: u64 = row[2].as_array().unwrap().iter().map(|c| c[1].as_u64().unwrap()).sum();
        assert_eq!(all + 1, 4 * kinds.len() as u64, "bought one and given three of each");
    }
    // What a full hall costs: everybody holds one, and everybody has all five in the bag.
    let rows: usize = (1..=60).map(|a| r.goods_row(a).to_string().len()).sum();
    let one = r.goods_row(7).to_string().len();
    eprintln!("sixty guests with the lot: {rows} bytes in a whole state, {one} for one guest's change");
    // (Nine kinds were allowed 9000 and 150. The list has grown since: so much a guest and so much a kind, which is less for those nine.)
    let n = kinds.len();
    assert!(rows < 60 * (45 + 10 * n) && one < 45 + 10 * n, "{rows} {one} for {n} kinds");
}

#[test]
fn a_mandarin_is_peeled_shared_and_eaten_to_the_last_segment() {
    let mut r = room(2);
    pair(&mut r, 1, 2);
    have(&mut r, 1, MANDARIN);
    assert_eq!(go(&mut r, 2, json!({"op":"ask","of":1,"kind":MANDARIN})).unwrap_err(), "cannot_use", "not peeled yet");
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "goods_busy");
    wait(&mut r, PEEL_SECONDS);
    assert_eq!(r.goods.hand(1).unwrap().ware.phase, PEEL_OFF);
    for n in 0..8 {
        assert_eq!(uses(&r, 1), 8 - n);
        match n % 3 { 0 => go(&mut r, 1, json!({"op":"use"})), 1 => go(&mut r, 1, json!({"op":"give","to":2})), _ => go(&mut r, 2, json!({"op":"ask","of":1,"kind":MANDARIN})) }.unwrap();
        let e = r.goods.events.last().unwrap();
        assert_eq!((e.what, e.actor, e.other, e.v & 0xff), (DID_BITE, 1, if n % 3 == 0 { 1 } else { 2 }, u32::from(8 - n)));
        wait(&mut r, 1.2);
    }
    assert!(r.goods.hand(1).is_none());
    assert_eq!(r.goods_row(1), json!(0));
}

#[test]
fn a_friend_must_be_near_and_not_behind_a_wall() {
    let mut r = room(2);
    pair(&mut r, 1, 2);
    have(&mut r, 1, CHESTNUTS);
    go(&mut r, 1, json!({"op":"give","to":2})).unwrap();
    wait(&mut r, 1.);
    let at = r.physics.bodies[r.players[&1].body].translation();
    place(&mut r, 2, at + Vector::X * 4.);
    assert_eq!(go(&mut r, 1, json!({"op":"give","to":2})).unwrap_err(), "out_of_reach");
    assert_eq!(go(&mut r, 2, json!({"op":"ask","of":1,"kind":CHESTNUTS})).unwrap_err(), "out_of_reach");
    assert_eq!(go(&mut r, 1, json!({"op":"give","to":9})).unwrap_err(), "target_not_joined");
    assert_eq!(uses(&r, 1), 5);
}

#[test]
fn a_thrown_mandarin_flies_and_bursts_on_what_it_meets() {
    let mut r = room(2);
    pair(&mut r, 1, 2);
    let (eye, face) = (r.eye(&r.players[&1]), r.eye(&r.players[&2]));
    let d = face - Vector::Y * 0.25 - eye;
    let aim = [d.x.atan2(d.z).to_degrees(), (-d.y).atan2(d.x.hypot(d.z)).to_degrees()];
    r.input(1, Input { seq: 1, yaw: aim[0], pitch: aim[1], ..Default::default() }).unwrap();
    have(&mut r, 1, MANDARIN);
    assert_eq!(r.goods_throw(1, f32::NAN, None).unwrap_err(), "invalid_throw");
    go(&mut r, 1, json!({"op":"throw","strength":0.6,"aim":aim})).unwrap();
    assert!(r.goods.hand(1).is_none());
    assert_eq!(r.goods.events.last().unwrap().what, DID_FLY);
    for _ in 0..crate::ticks(1.) { r.tick += 1; r.goods_step(); }
    let hit = r.goods.events.iter().find(|e| e.what == DID_BURST).expect("it bursts");
    assert_eq!((hit.actor, hit.other), (1, 2));
    assert!(r.goods.flights.is_empty() && r.goods.events.iter().all(|e| e.what != DID_FLY));
    // Down onto the floor: nobody is hit, and the stain lies flat.
    wait(&mut r, 15.);
    assert!(r.goods.events.is_empty());
    have(&mut r, 1, MANDARIN);
    r.input(1, Input { seq: 2, yaw: aim[0] + 180., pitch: 70., ..Default::default() }).unwrap();
    go(&mut r, 1, json!({"op":"throw","strength":0.0})).unwrap();
    for _ in 0..crate::ticks(1.5) { r.tick += 1; r.goods_step(); }
    let hit = r.goods.events.iter().find(|e| e.what == DID_BURST).expect("it lands");
    assert!(hit.other == 0 && hit.way.y > 0.9, "{hit:?}");
}

#[test]
fn a_cookie_tells_a_fortune_and_none_twice() {
    let mut r = room(1);
    let mut read = Vec::new();
    for _ in 0..FORTUNES {
        have(&mut r, 1, COOKIE);
        go(&mut r, 1, json!({"op":"use"})).unwrap();
        read.push(r.goods.hand(1).unwrap().ware.v);
        wait(&mut r, CRACK_SECONDS);
        for _ in 0..2 { go(&mut r, 1, json!({"op":"use"})).unwrap(); wait(&mut r, 1.4); }
        assert_eq!(r.goods.hand(1).unwrap().ware.phase, COOKIE_SLIP);
        go(&mut r, 1, json!({"op":"use"})).unwrap();
        assert!(r.goods.hand(1).is_none());
        wait(&mut r, 5.);
    }
    let last = *read.last().unwrap();
    read.sort(); read.dedup();
    assert_eq!(read.len(), usize::from(FORTUNES));
    have(&mut r, 1, COOKIE);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert_ne!(r.goods.hand(1).unwrap().ware.v, last);
}

#[test]
fn sushki_are_worn_with_the_hands_free_and_friends_bite_them_off() {
    let mut r = room(2);
    pair(&mut r, 1, 2);
    have(&mut r, 1, SUSHKI);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    assert!(r.goods.hand(1).is_none());
    wait(&mut r, 1.);
    have(&mut r, 1, LOLLIPOP);
    go(&mut r, 2, json!({"op":"ask","of":1,"kind":SUSHKI})).unwrap();
    wait(&mut r, 1.3);
    go(&mut r, 1, json!({"op":"ask","of":1,"kind":SUSHKI})).unwrap();
    assert_eq!(r.goods.bags[&1].worn[0].ware.uses, 7);
    wait(&mut r, 1.3);
    go(&mut r, 1, json!({"op":"take","kind":SUSHKI})).unwrap();
    assert_eq!(uses(&r, 1), 7);
    assert!(r.goods.bags[&1].worn.is_empty());
}

#[test]
fn a_lollipop_is_licked_away_and_whistled_on_meanwhile() {
    let mut r = room(1);
    have(&mut r, 1, LOLLIPOP);
    // Red or amber, and the same one after the bag.
    let colour = r.goods.hand(1).unwrap().ware.v;
    assert!((1..=2).contains(&colour));
    go(&mut r, 1, json!({"op":"stow"})).unwrap();
    go(&mut r, 1, json!({"op":"take","kind":LOLLIPOP})).unwrap();
    assert_eq!(r.goods.hand(1).unwrap().ware.v, colour);
    wait(&mut r, 0.4);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    assert!(r.goods.hand(1).unwrap().hold > 0);
    go(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
    for _ in 0..16 { go(&mut r, 1, json!({"op":"use"})).unwrap(); wait(&mut r, 1.); }
    assert!(r.goods.hand(1).is_none());
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "not_holding_item");
}

/// Snacks never stand in the way of anything else.
#[test]
fn whatever_wants_the_hand_sends_the_snack_into_the_bag_as_it_is() {
    let mut r = room(1);
    at_stall(&mut r, 1);
    have(&mut r, 1, CHESTNUTS);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    r.stock_up(1, 0, 1);
    r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":0,"mode":"equip"})).unwrap()).unwrap();
    assert_eq!(r.held(1), Some(0));
    go(&mut r, 1, json!({"op":"take","kind":CHESTNUTS})).unwrap();
    assert_eq!((r.held(1), r.has(1, 0)), (Some(CHESTNUTS), 1), "and the other way round");
    assert_eq!(uses(&r, 1), 5);
}

#[test]
fn a_bag_and_a_necklace_outlast_a_lost_connection_and_a_restart() {
    let mut r = room(2);
    have(&mut r, 1, SUSHKI);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    wait(&mut r, 1.);
    have(&mut r, 1, CHESTNUTS);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, 60.);
    r.goods.bags.get_mut(&1).unwrap().sealed.insert(COOKIE, 1);
    r.goods_land(1, MANDARIN.into());
    have(&mut r, 2, COOKIE);
    go(&mut r, 2, json!({"op":"use"})).unwrap();
    // The connection is lost, and the same guest comes back.
    r.leave_lost(1).unwrap();
    assert!(!r.goods.bags.contains_key(&1));
    r.join(3, "guest 1".into()).unwrap();
    let bag = &r.goods.bags[&3];
    assert_eq!((bag.gifts.get(&MANDARIN), bag.sealed.get(&MANDARIN)), (Some(&1), None), "a gift stays a gift");
    assert_eq!((bag.worn[0].ware.kind, bag.sealed.get(&COOKIE), bag.open[0].0.kind, bag.open[0].0.uses), (SUSHKI, Some(&1), CHESTNUTS, 5));
    assert!(r.tick - bag.open[0].1 >= crate::ticks(60.), "they are as cold as they were");
    // The server goes down with both of them here.
    let text = serde_json::to_string(&r.goods_saved()).unwrap();
    let mut s = room(0);
    s.goods_load(serde_json::from_str(&text).unwrap());
    assert_eq!(serde_json::to_string(&s.goods_saved()).unwrap(), text);
    s.join(1, "guest 1".into()).unwrap();
    assert_eq!(s.goods.bags[&1].worn[0].ware.kind, SUSHKI);
    assert_eq!(s.goods.fortunes["guest 2"].len(), 1);
    // A file with nonsense in it costs only the nonsense.
    let mut odd = room(0);
    odd.goods_load(serde_json::from_value(json!({"bags":{"x":{"sealed":{"77":3,"20":1},"open":[{"kind":20,"uses":99},{"kind":88,"uses":1}]}}})).unwrap());
    odd.join(1, "x".into()).unwrap();
    assert_eq!(odd.goods_row(1), json!([0, [], [[20, 1, 0]]]));
}

#[test]
fn a_guest_in_the_prison_or_the_air_has_no_hand_for_it() {
    let mut r = room(1);
    r.set_role(1, StageRole::Host).unwrap();
    have(&mut r, 1, MANDARIN);
    r.players.get_mut(&1).unwrap().role.flying = true;
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "cannot_use");
    r.goods_step();
    assert!(r.goods.hand(1).is_none());
    assert_eq!(r.goods.bags[&1].sealed[&MANDARIN], 1);
}

/// RED, 30 Dec: the host's gifts of the newer goods follow the rule of his other gifts, three of a kind out at once in the room.
#[test]
fn three_gifts_of_a_kind_are_out_at_once_and_the_next_comes_when_one_is_gone() {
    let mut r = room(6);
    r.set_role(1, StageRole::Host).unwrap();
    r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"gift","kind":CHESTNUTS,"count":1,"to":"all","press":1}})).unwrap()).unwrap();
    let take = |r: &mut Room, a: i32, kind: u8| go(r, a, json!({"op":"take","kind":kind}));
    for a in 1..=3 { take(&mut r, a, CHESTNUTS).unwrap(); }
    assert_eq!(take(&mut r, 4, CHESTNUTS).unwrap_err(), "gift_pool_busy");
    assert_eq!(r.goods.bags[&4].gifts[&CHESTNUTS], 1, "a refusal takes nothing");
    assert!(r.goods.hand(4).is_none());
    // Another kind has three of its own.
    r.goods_land(4, COOKIE.into());
    take(&mut r, 4, COOKIE).unwrap();
    // One of their own comes out whatever the others hold, and does not count.
    r.goods.bags.get_mut(&5).unwrap().sealed.insert(CHESTNUTS, 1);
    take(&mut r, 5, CHESTNUTS).unwrap();
    assert!(!r.goods.hand(5).unwrap().ware.gift);
    assert_eq!(r.goods.gifts_out(CHESTNUTS), 3);
    // Put away, begun as it is: a place for the next; and then it waits its turn itself.
    wait(&mut r, 0.5);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    go(&mut r, 1, json!({"op":"stow"})).unwrap();
    take(&mut r, 6, CHESTNUTS).unwrap();
    assert_eq!(take(&mut r, 1, CHESTNUTS).unwrap_err(), "gift_pool_busy");
    // Eaten to the end: a place again.
    for _ in 0..6 { wait(&mut r, 2.5); go(&mut r, 2, json!({"op":"use"})).unwrap(); }
    take(&mut r, 1, CHESTNUTS).unwrap();
    assert_eq!(uses(&r, 1), 5);
}

#[test]
fn a_gift_worn_counts_as_out_and_a_place_lost_meanwhile_costs_nobody_their_gift() {
    let mut r = room(4);
    for a in 1..=4 { r.goods_land(a, SUSHKI.into()); }
    for a in 1..=3 {
        go(&mut r, a, json!({"op":"take","kind":SUSHKI})).unwrap();
        wait(&mut r, 0.5);
        go(&mut r, a, json!({"op":"hold","on":true})).unwrap();
    }
    assert_eq!(go(&mut r, 4, json!({"op":"take","kind":SUSHKI})).unwrap_err(), "gift_pool_busy");
    // Taken off into the hand it is the same one.
    wait(&mut r, 1.);
    go(&mut r, 3, json!({"op":"take","kind":SUSHKI})).unwrap();
    // One goes, the fourth takes hers out, the first comes back: his waits in the bag.
    r.leave(1).unwrap();
    go(&mut r, 4, json!({"op":"take","kind":SUSHKI})).unwrap();
    r.join(1, "guest 1".into()).unwrap();
    assert!(r.goods.bags[&1].worn.is_empty());
    assert_eq!(r.goods.bags[&1].gifts[&SUSHKI], 1);
    assert_eq!(r.goods.gifts_out(SUSHKI), 3);
}
