use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("glass".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }
fn wait(r: &mut Room, seconds: f64) { r.tick += crate::ticks(seconds); r.goods_step(); }
/// One of their own (bought): the host's gifts are three of a kind out at once.
fn have(r: &mut Room, a: i32, kind: u8) { let tick = r.tick; r.goods.bags.entry(a).or_default().put(Ware::new(good(kind.into()).unwrap()), tick); go(r, a, json!({"op":"take","kind":kind})).unwrap(); wait(r, 0.4); }
fn place(r: &mut Room, a: i32, at: [f32; 3]) { let (b, p) = (r.players[&a].body, r.map.point(at)); r.physics.bodies[b].set_translation(p, true); }
fn by_tree(r: &mut Room, a: i32) { let at = great_tree_at(); place(r, a, [at[0], at[1] + 0.9, at[2] - tree_plan().radius + 0.5]); }
fn chosen(r: &mut Room, a: i32, v: u32) { have(r, a, BAUBLE); go(r, a, json!({"op":"set","n":v})).unwrap(); wait(r, 0.6); }

#[test]
fn bubbles_a_string_a_big_one_and_one_breath_too_long() {
    let mut r = room(1);
    place(&mut r, 1, [0., 0.9, 0.]);
    have(&mut r, 1, BUBBLES);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    assert_eq!(go(&mut r, 1, json!({"op":"use"})).unwrap_err(), "goods_busy");
    let e = r.goods.events.last().unwrap().clone();
    assert_eq!((e.what, e.kind, e.v & (BUBBLE_BIG | BUBBLE_COLD)), (DID_OUT, BUBBLES, 0), "small ones, and no frost in the hall");
    wait(&mut r, 2.);
    assert!(r.goods.events.is_empty(), "told once, then they fly by themselves");
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    wait(&mut r, 1.5);
    go(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
    let e = r.goods.events.last().unwrap().clone();
    assert!(e.v & BUBBLE_BIG != 0 && (90..150).contains(&(e.v >> 8 & 0xff)), "half a breath: {}", e.v >> 8 & 0xff);
    wait(&mut r, 1.);
    go(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    wait(&mut r, 3.);
    assert_eq!(r.goods.events.last().unwrap().v, CUE_GREEDY);
    assert_eq!(r.goods.hand(1).unwrap().hold, 0);
    go(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
    assert_eq!(r.goods.hand(1).unwrap().ware.uses, 27, "three breaths gone of thirty");
}

#[test]
fn a_finger_pops_a_bubble_for_everybody_and_long_things_are_not_told_again() {
    let mut r = room(2);
    have(&mut r, 1, BUBBLES);
    go(&mut r, 1, json!({"op":"use"})).unwrap();
    let id = r.goods.events.last().unwrap().id;
    go(&mut r, 2, json!({"op":"pop","id":id,"n":4})).unwrap();
    assert_eq!(r.goods.events.last().unwrap().v, CUE_POP | 4 << 4 | (id as u32) << 8);
    assert_eq!(go(&mut r, 2, json!({"op":"pop","id":id + 999,"n":4})).unwrap_err(), "cannot_use");
    let at = r.map.point([0., 9., 0.]);
    r.goods.tell(DID_OUT, LANTERN, 1, 0, r.tick, LANTERN_ALOFT, 0, at, Vector::X);
    assert_eq!((r.goods_told(true).as_array().unwrap().len(), r.goods_told(false).as_array().unwrap().iter().all(|e| e[2] == BUBBLES)), (1, true));
}

#[test]
fn a_bauble_is_chosen_hung_looked_at_and_taken_down_by_its_owner_only() {
    let mut r = room(2);
    have(&mut r, 1, BAUBLE);
    by_tree(&mut r, 1);
    assert_eq!(go(&mut r, 1, json!({"op":"hang","seat":7})).unwrap_err(), "cannot_use", "nothing chosen yet");
    go(&mut r, 1, json!({"op":"set","n":0b101_10_011})).unwrap();
    wait(&mut r, 0.6);
    place(&mut r, 1, [0., 0.9, -8.]);
    assert_eq!(go(&mut r, 1, json!({"op":"hang","seat":7})).unwrap_err(), "no_tree");
    by_tree(&mut r, 1);
    go(&mut r, 1, json!({"op":"hang","seat":7})).unwrap();
    assert!(r.goods.hand(1).is_none());
    assert_eq!(r.ornaments_told(), json!([[7, 0, 0b101_10_011, "guest 1"]]));
    by_tree(&mut r, 2);
    go(&mut r, 2, json!({"op":"touch","seat":7})).unwrap();
    assert_eq!(go(&mut r, 2, json!({"op":"unhang","seat":7})).unwrap_err(), "not_yours");
    chosen(&mut r, 2, 1);
    assert_eq!(go(&mut r, 2, json!({"op":"hang","seat":7})).unwrap_err(), "twig_taken");
    assert_eq!(go(&mut r, 2, json!({"op":"hang","seat":ORNAMENT_SEATS})).unwrap_err(), "cannot_use");
    go(&mut r, 1, json!({"op":"unhang","seat":7})).unwrap();
    let h = &r.goods.hand(1).unwrap().ware;
    assert_eq!((h.v, h.phase, h.text.as_str()), (0b101_10_011, BAUBLE_CHOSEN, "guest 1"), "as it was");
    assert_eq!(r.ornaments_told(), json!([]));
}

#[test]
fn the_tree_keeps_a_full_evening_over_a_restart_and_the_oldest_of_a_guest_makes_room() {
    let mut r = room(60);
    for k in 0..ORNAMENT_MOST as u16 { r.great_tree.hung.push(Ornament { seat: k, what: 0, v: 0, name: format!("guest {}", k % 60 + 1) }); }
    let before = |r: &Room, who: &str| r.great_tree.hung.iter().filter(|t| t.name == who).count();
    let (his, hers) = (before(&r, "guest 5"), before(&r, "guest 6"));
    by_tree(&mut r, 5);
    chosen(&mut r, 5, 9);
    go(&mut r, 5, json!({"op":"hang","seat":390})).unwrap();
    assert_eq!(r.great_tree.hung.len(), ORNAMENT_MOST);
    assert!(!r.great_tree.hung.iter().any(|t| t.seat == 4), "his oldest hung on twig 4");
    assert_eq!((before(&r, "guest 5"), before(&r, "guest 6")), (his, hers), "nobody else has lost one");
    println!("a full tree is {} bytes, told when it changes", r.ornaments_told().to_string().len());
    let saved: SavedTree = serde_json::from_value(serde_json::to_value(r.tree_saved()).unwrap()).unwrap();
    let mut next = room(1);
    next.tree_load(Some(saved.clone()));
    assert_eq!(next.great_tree.hung, r.great_tree.hung);
    let mut bad = saved;
    bad.hung.push(Ornament { seat: 390, what: 0, v: 0, name: "twice".into() });
    bad.hung.push(Ornament { seat: 391, what: 0, v: 0, name: "<b>x</b>".into() });
    bad.hung.push(Ornament { seat: 999, what: 0, v: 0, name: "nowhere".into() });
    next.tree_load(Some(bad));
    assert_eq!(next.great_tree.hung, r.great_tree.hung);
}

#[test]
fn the_host_clears_one_or_all() {
    let mut r = room(2);
    for k in 0..5 { r.great_tree.hung.push(Ornament { seat: k, what: 0, v: 0, name: "guest 2".into() }); }
    assert_eq!(tree(&mut r, 2, json!({"op":"clear"})).unwrap_err(), "host_required");
    r.set_role(1, StageRole::Host).unwrap();
    tree(&mut r, 1, json!({"op":"clear","seat":3})).unwrap();
    assert_eq!(r.great_tree.hung.len(), 4);
    tree(&mut r, 1, json!({"op":"clear"})).unwrap();
    assert!(r.great_tree.hung.is_empty());
}

fn tree(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"tree","k":k}})).unwrap()) }

#[test]
fn a_basket_gives_three_and_what_is_hung_comes_back_to_its_guest_only() {
    let mut r = room(2);
    place(&mut r, 1, [0., 0.9, -8.]);
    assert_eq!(tree(&mut r, 1, json!({"op":"basket","what":2,"v":5})).unwrap_err(), "no_tree");
    by_tree(&mut r, 1);
    assert_eq!(tree(&mut r, 1, json!({"op":"basket","what":0,"v":0})).unwrap_err(), "cannot_use");
    assert_eq!(tree(&mut r, 1, json!({"op":"basket","what":8,"v":0})).unwrap_err(), "cannot_use");
    for _ in 0..3 { tree(&mut r, 1, json!({"op":"basket","what":2,"v":5})).unwrap(); }
    assert_eq!(tree(&mut r, 1, json!({"op":"basket","what":2,"v":5})).unwrap_err(), "basket_enough");
    wait(&mut r, 0.6);
    go(&mut r, 1, json!({"op":"hang","seat":17})).unwrap();
    assert_eq!(r.ornaments_told(), json!([[17, 2, 5, "guest 1"]]));
    by_tree(&mut r, 2);
    assert_eq!(go(&mut r, 2, json!({"op":"unhang","seat":17})).unwrap_err(), "not_yours");
    go(&mut r, 1, json!({"op":"unhang","seat":17})).unwrap();
    let h = &r.goods.hand(1).unwrap().ware;
    assert_eq!((h.kind, h.phase, h.v), (ORNAMENT, 2, 5), "as it was");
    assert!(go(&mut r, 1, json!({"op":"buy","kind":32})).is_err(), "never sold");
    r.set_role(1, StageRole::Host).unwrap();
    let gift = r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"gift","kind":32,"count":1,"to":"all","press":1}})).unwrap());
    assert_eq!(gift.unwrap_err(), "invalid_festive", "and never given away by the host");
}

/// Tick by tick, as the room runs.
fn minute(r: &mut Room, seconds: f64) { for _ in 0..crate::ticks(seconds) { r.tick += 1; r.tree_step(); } }

#[test]
fn the_lighting_waits_for_hands_and_goes_on_without_them() {
    let mut r = room(3);
    assert_eq!(tree(&mut r, 2, json!({"op":"light"})).unwrap_err(), "host_required");
    r.set_role(1, StageRole::Host).unwrap();
    tree(&mut r, 1, json!({"op":"light"})).unwrap();
    assert_eq!(tree(&mut r, 1, json!({"op":"light"})).unwrap_err(), "tree_busy");
    by_tree(&mut r, 2);
    assert_eq!(tree(&mut r, 2, json!({"op":"push","on":true})).unwrap_err(), "cannot_use", "not before the yard is dark");
    minute(&mut r, HUSH_FOR + 0.2);
    assert_eq!(r.great_tree.phase, LEVER);
    // Alone it takes its time; let go of, it stays where it is.
    tree(&mut r, 2, json!({"op":"push","on":true})).unwrap();
    minute(&mut r, LEVER_ALONE * 0.5);
    tree(&mut r, 2, json!({"op":"push","on":false})).unwrap();
    let half = r.great_tree.pushed;
    assert!((0.4..0.6).contains(&half), "{half}");
    minute(&mut r, 1.);
    assert_eq!(r.great_tree.pushed, half);
    by_tree(&mut r, 3);
    for a in [2, 3] { tree(&mut r, a, json!({"op":"push","on":true})).unwrap(); }
    minute(&mut r, LEVER_ALONE * 0.5 / 1.5 + 0.2);
    assert_eq!(r.great_tree.phase, COUNT);
    minute(&mut r, COUNT_FOR + 0.1);
    assert_eq!((r.great_tree.phase, r.great_tree.is), (CLIMB, TREE_CALM[0]));
    minute(&mut r, CLIMB_FOR + 0.1);
    assert!(r.great_tree.phase == LIT && r.great_tree.done);
    // Nobody comes: it goes over by its own weight.
    tree(&mut r, 1, json!({"op":"light"})).unwrap();
    minute(&mut r, HUSH_FOR + LEVER_WAITS + 0.5);
    assert_eq!(r.great_tree.phase, COUNT);
}

#[test]
fn the_basket_goes_up_by_ones_own_hands_faster_with_a_friend_and_always_comes_down() {
    let mut r = room(3);
    let by_basket = |r: &mut Room, a: i32| { let s = Hoist::default().seat(); let w = hoist_way(-0.9, 0.); place(r, a, [s[0] + w[0], s[1] + 0.2, s[2] + w[1]]); };
    place(&mut r, 1, [0., 0.9, -8.]);
    assert_eq!(tree(&mut r, 1, json!({"op":"board"})).unwrap_err(), "out_of_reach");
    by_basket(&mut r, 1);
    tree(&mut r, 1, json!({"op":"board"})).unwrap();
    by_basket(&mut r, 2);
    assert_eq!(tree(&mut r, 2, json!({"op":"board"})).unwrap_err(), "hoist_taken");
    assert!(r.activities.riding(&1));
    tree(&mut r, 1, json!({"op":"wind","way":1})).unwrap();
    minute(&mut r, 4.);
    let alone = r.great_tree.hoist.height - HOIST_LOW;
    assert!((alone - 4. * HOIST_OWN).abs() < 0.05, "{alone}");
    // Somebody far from the crank cannot; at the crank he makes it quicker.
    place(&mut r, 2, [0., 0.9, -8.]);
    assert_eq!(tree(&mut r, 2, json!({"op":"wind","way":1})).unwrap_err(), "out_of_reach");
    let (at, crank) = (great_tree_at(), tree_plan().crank);
    let w = hoist_way(-0.8, 0.);
    place(&mut r, 2, [at[0] + crank[0] + w[0], at[1] + 0.5, at[2] + crank[1] + w[1]]);
    tree(&mut r, 2, json!({"op":"wind","way":1})).unwrap();
    let before = r.great_tree.hoist.height;
    minute(&mut r, 2.);
    assert!((r.great_tree.hoist.height - before - 2. * (HOIST_OWN + HOIST_CRANK)).abs() < 0.05);
    // It stops at the top, and nobody is wound against his will.
    minute(&mut r, 20.);
    assert_eq!(r.great_tree.hoist.height, HOIST_TOP);
    tree(&mut r, 1, json!({"op":"wind","way":-1})).unwrap();
    minute(&mut r, 1.);
    assert!(r.great_tree.hoist.height < HOIST_TOP - 0.5);
    // Out of it up there means down first; then one stands beside it.
    tree(&mut r, 1, json!({"op":"alight"})).unwrap();
    assert!(r.activities.riding(&1), "nobody steps into nothing");
    minute(&mut r, 25.);
    assert!(!r.activities.riding(&1) && r.great_tree.hoist.down());
    // Whoever loses the connection up there leaves it empty: it comes down by itself, also past a friend who has let go.
    by_basket(&mut r, 3);
    tree(&mut r, 3, json!({"op":"board"})).unwrap();
    tree(&mut r, 3, json!({"op":"wind","way":1})).unwrap();
    tree(&mut r, 2, json!({"op":"wind","way":0})).unwrap();
    minute(&mut r, 6.);
    r.activities.detach(3);
    minute(&mut r, 1.);
    assert!(r.great_tree.hoist.pace < 0.);
    minute(&mut r, 10.);
    assert!(r.great_tree.hoist.down() && r.hoist_told()[3] == 0);
}

#[test]
fn sixty_blow_bubbles_and_the_list_stays_short() {
    let mut r = room(60);
    for a in 1..=60 { have(&mut r, a, BUBBLES); }
    // All in the same moment, or the first are over before the last begins.
    for a in 1..=60 { go(&mut r, a, json!({"op":"use"})).unwrap(); }
    assert_eq!(r.goods_told(false).as_array().unwrap().iter().filter(|e| e[1] == DID_OUT).count(), 60);
    println!("sixty strings of bubbles are {} bytes for a second and a half", r.goods_told(false).to_string().len());
    wait(&mut r, 2.);
    assert_eq!(r.goods_told(false), json!([]));
}

#[test]
fn a_guest_without_a_name_has_the_year_on_what_is_his() {
    // 1 December 2027 in Moscow, and the second before it; a summer's day of 2046.
    let december = year_begins(2027) + 334. * 86_400. - MOSCOW_AHEAD;
    for (wall, word) in [(december - 1., "2027"), (december, "2028"), (year_begins(2046) + 180. * 86_400., "2046")] {
        let mut r = room(1);
        r.players.get_mut(&1).unwrap().name = "\u{2063}".into();
        r.new_year.wall = wall;
        chosen(&mut r, 1, 0);
        assert_eq!(r.goods.hand(1).unwrap().ware.text, word, "a ball of his own");
        by_tree(&mut r, 1);
        go(&mut r, 1, json!({"op":"hang","seat":3})).unwrap();
        assert_eq!(r.great_tree.hung.last().unwrap().name, word, "and on its bough");
    }
}
