//! The presents under the great tree: who may, when, what comes out, and that there is always one shut.
use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("presents".into(), map, 1).unwrap();
    r.open = true;
    r.presents.wall = 1_000_000.;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r.tick = 500;
    r.presents_step();
    r
}
fn send(r: &mut Room, a: i32, op: &str, n: usize) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"present","k":{"op":op,"n":n}}})).unwrap()) }
/// Ticks go by, and the real clock with them.
fn go(r: &mut Room, seconds: f64) { for _ in 0..crate::ticks(seconds) { r.tick += 1; r.presents.wall += 1. / crate::TICK_HZ as f64; r.goods_step(); r.presents_step(); } }
/// A long time in one stride: what stands open meanwhile is not looked at.
fn later(r: &mut Room, seconds: f64) { r.tick += crate::ticks(seconds); r.presents.wall += seconds; go(r, 0.1); }
fn put(r: &mut Room, a: i32, at: Vector) { let b = r.players[&a].body; r.physics.bodies[b].set_translation(at, true); }
/// Before box n, on the side away from the trunk.
fn before(r: &mut Room, a: i32, n: usize) { let (at, ..) = r.present_place(n).unwrap(); let foot = r.map.point(great_tree_at()); let mut out = at - foot; out.y = 0.; put(r, a, Vector::new(at.x, foot.y + 0.88, at.z) + out.normalize() * 1.); }
/// The night of that New Year (0: none).
fn night(r: &mut Room, year: i64) { (r.new_year.past, r.new_year.year) = (year != 0, year); }
fn shut(r: &Room) -> usize { r.presents.shut() }
fn bag(r: &Room, a: i32) -> usize { r.goods.bags.get(&a).map_or(0, |b| b.sealed.values().map(|n| usize::from(*n)).sum::<usize>() + b.open.len() + b.hand.iter().count()) }

#[test]
fn twenty_four_lie_there_and_are_told() {
    let mut r = room(1);
    assert_eq!(r.presents.boxes.len(), 24);
    let told = r.snapshot();
    assert_eq!((told["presents"][0].as_array().unwrap().len(), told["presents"][1].as_array().unwrap().len()), (24, 0));
    assert_eq!(told["players"][0]["present"], json!([0, false]));
    assert!(told["implemented"].as_array().unwrap().contains(&json!("presents")));
    // The papers are the plan's, so that nothing jumps for a guest who has the older picture.
    for (p, b) in tree_plan().presents.iter().zip(&r.presents.boxes) { assert_eq!(p[7] as u8, b.paper); }
    // What is in one is said to nobody before it is open.
    before(&mut r, 1, 3);
    send(&mut r, 1, "shake", 3).unwrap();
    let text = r.snapshot()["present_shakes"].to_string();
    assert_eq!(text, format!("[[{},3,1,{},{}]]", r.presents.shakes[0].id, r.tick, r.presents.boxes[3].sound));
}
#[test]
fn a_shake_is_anybodys_any_time_within_reach_once_a_press() {
    let mut r = room(2);
    before(&mut r, 1, 9);
    before(&mut r, 2, 9);
    send(&mut r, 1, "shake", 9).unwrap();
    assert_eq!(send(&mut r, 1, "shake", 9).unwrap_err(), "goods_busy");
    send(&mut r, 2, "shake", 9).unwrap();
    go(&mut r, 0.5);
    send(&mut r, 1, "shake", 9).unwrap();
    assert_eq!(r.presents.shakes.len(), 3);
    assert!(r.presents.shakes.windows(2).all(|s| s[0].id < s[1].id));
    go(&mut r, PRESENT_HEARD + 0.1);
    assert!(r.presents.shakes.is_empty(), "told for a moment only");
    // Too far, on the other side of the trunk, up on a bough, no such box.
    let (at, ..) = r.present_place(9).unwrap();
    put(&mut r, 1, at + Vector::new(PRESENT_REACH + 0.2, 0.7, 0.));
    assert_eq!(send(&mut r, 1, "shake", 9).unwrap_err(), "out_of_reach");
    assert_eq!(send(&mut r, 1, "open", 9).unwrap_err(), "out_of_reach");
    put(&mut r, 1, at + Vector::Y * 3.);
    assert_eq!(send(&mut r, 1, "shake", 9).unwrap_err(), "out_of_reach");
    assert_eq!(send(&mut r, 1, "shake", 24).unwrap_err(), "cannot_use");
    // Shaking costs nobody his present.
    assert_eq!(r.present_row("guest 1"), json!([0, false]));
}
#[test]
fn one_at_once_then_one_every_quarter_of_an_hour() {
    let mut r = room(2);
    before(&mut r, 1, 4);
    let kind = r.presents.boxes[4].kind;
    send(&mut r, 1, "open", 4).unwrap();
    let h = r.goods.hand(1).unwrap();
    assert_eq!((h.ware.kind, h.from, h.busy, h.ware.gift), (kind, PRESENT_FROM - 4, r.tick + crate::ticks(PRESENT_RISES), false));
    let told = r.presents_told();
    assert_eq!((told[1][0][0].as_u64(), told[1][0][3].as_i64(), told[1][0][4].as_u64()), (Some(4), Some(1), Some(kind.into())));
    assert_eq!(r.present_row("guest 1"), json!([r.tick + crate::ticks(PRESENT_EVERY), false]));
    // It is open now, for everybody.
    before(&mut r, 2, 4);
    assert_eq!(send(&mut r, 2, "open", 4).unwrap_err(), "present_open");
    assert_eq!(send(&mut r, 2, "shake", 4).unwrap_err(), "present_open");
    // His next one is a quarter of an hour away, whichever box; his friend's is not touched by that.
    before(&mut r, 1, 7);
    go(&mut r, 1.);
    assert_eq!(send(&mut r, 1, "open", 7).unwrap_err(), "present_later");
    // (A refused press is a press like any other: the next one after its pause.)
    assert_eq!(send(&mut r, 1, "shake", 7).unwrap_err(), "goods_busy");
    go(&mut r, 0.5);
    send(&mut r, 1, "shake", 7).unwrap();
    before(&mut r, 2, 7);
    send(&mut r, 2, "open", 7).unwrap();
    later(&mut r, PRESENT_EVERY - 1.8);
    before(&mut r, 1, 9);
    assert_eq!(send(&mut r, 1, "open", 9).unwrap_err(), "present_later");
    later(&mut r, 0.5);
    send(&mut r, 1, "open", 9).unwrap();
}
#[test]
fn it_goes_into_the_bag_when_the_hand_is_full_and_stays_shut_when_the_bag_is() {
    let mut r = room(1);
    before(&mut r, 1, 5);
    r.goods_to_hand(1, Ware::new(good(MANDARIN.into()).unwrap()), 1, 0);
    let id = r.goods.hand(1).unwrap().id;
    send(&mut r, 1, "open", 5).unwrap();
    assert_eq!((r.goods.hand(1).unwrap().id, bag(&r, 1)), (id, 2));
    later(&mut r, PRESENT_EVERY + 1.);
    let begun = Ware { uses: 1, ..Ware::new(good(COOKIE.into()).unwrap()) };
    let tick = r.tick;
    while r.goods.bags[&1].open.len() < PRESENT_BAG { r.goods.bags.get_mut(&1).unwrap().put(begun.clone(), tick); }
    before(&mut r, 1, 6);
    let (full, revision) = (bag(&r, 1), r.revision);
    assert_eq!(send(&mut r, 1, "open", 6).unwrap_err(), "present_bag");
    assert!(r.presents.boxes[6].open.is_none() && bag(&r, 1) == full && r.revision == revision);
    // Room again: it is still his to open.
    r.goods.bags.get_mut(&1).unwrap().open.truncate(3);
    go(&mut r, 0.5);
    send(&mut r, 1, "open", 6).unwrap();
}
#[test]
fn nobody_is_opened_under_and_nobody_is_thrown_off() {
    let mut r = room(2);
    for n in 0..tree_plan().presents.len() {
        let (at, half, _) = r.present_place(n).unwrap();
        // (The large ones are the solid ones, and they are where the map has them.)
        if half[1] < 0.2 { continue; }
        let top = at.y + half[1];
        assert!(r.map.colliders.iter().any(|b| r.map.point(b.center).distance(at) < 0.02 && (b.size[1] / 2. - half[1]).abs() < 0.02), "{n}");
        before(&mut r, 1, n);
        put(&mut r, 2, Vector::new(at.x, top + 0.85, at.z));
        assert!(r.present_sat_on(n), "{n}");
        go(&mut r, 0.5);
        assert_eq!(send(&mut r, 1, "open", n).unwrap_err(), "present_sat");
        // A shake is allowed: it only wobbles.
        go(&mut r, 0.5);
        send(&mut r, 1, "shake", n).unwrap();
        // Whoever stands beside it, or floats high over it, does not sit on it.
        before(&mut r, 2, n);
        assert!(!r.present_sat_on(n), "{n}");
        put(&mut r, 2, Vector::new(at.x, top + 2., at.z));
        assert!(!r.present_sat_on(n), "{n}");
    }
    // One sits down on an open one, and stays there while the next comes: a real body on the real box, for half a minute.
    let mut r = room(2);
    const LARGE: usize = 15;
    before(&mut r, 1, LARGE);
    send(&mut r, 1, "open", LARGE).unwrap();
    let (at, half, _) = r.present_place(LARGE).unwrap();
    put(&mut r, 2, Vector::new(at.x, at.y + half[1] + 0.9, at.z));
    for _ in 0..crate::ticks(PRESENT_OPEN + PRESENT_SNOW + 5.) { r.step(); }
    assert!(r.presents.boxes[LARGE].open.is_none());
    assert!(r.present_sat_on(LARGE), "still there: {:?}", r.physics.bodies[r.players[&2].body].translation() - at);
}
#[test]
fn a_new_one_in_other_paper_lies_there_after_twenty_seconds_and_the_snow() {
    let mut r = room(1);
    before(&mut r, 1, 20);
    let paper = r.presents.boxes[20].paper;
    send(&mut r, 1, "open", 20).unwrap();
    go(&mut r, PRESENT_OPEN + PRESENT_SNOW - 0.1);
    let next = r.presents.boxes[20].open.as_ref().unwrap().next;
    assert_ne!(next, paper);
    go(&mut r, 0.2);
    assert_eq!((r.presents.boxes[20].paper, r.presents.boxes[20].open.is_none(), shut(&r)), (next, true, 24));
    assert_eq!(r.presents_told()[0][20], next);
}
#[test]
fn new_years_one_is_extra_good_and_once() {
    let mut r = room(3);
    before(&mut r, 1, 1);
    before(&mut r, 2, 2);
    send(&mut r, 1, "open", 1).unwrap();
    go(&mut r, 60.);
    assert_eq!(send(&mut r, 1, "open", 1).unwrap_err(), "present_later");
    // Midnight: one more for everybody, whatever his quarter of an hour says, and that goes on beside it.
    night(&mut r, 2027);
    let due = r.present_row("guest 1")[0].clone();
    assert_eq!(r.present_row("guest 1"), json!([due, true]));
    let great: Vec<u8> = PRESENT_GOOD.iter().flat_map(|g| g.iter().copied()).collect();
    go(&mut r, 0.5);
    send(&mut r, 1, "open", 1).unwrap();
    let got = r.presents.boxes[1].open.as_ref().unwrap().kind;
    assert!(great.contains(&got), "{got}");
    assert_eq!(r.present_row("guest 1"), json!([due, false]));
    go(&mut r, 0.5);
    before(&mut r, 1, 3);
    assert_eq!(send(&mut r, 1, "open", 3).unwrap_err(), "present_later");
    // Who had not opened any yet has two: the good one first.
    send(&mut r, 2, "open", 2).unwrap();
    assert!(great.contains(&r.presents.boxes[2].open.as_ref().unwrap().kind));
    go(&mut r, 0.5);
    before(&mut r, 2, 4);
    send(&mut r, 2, "open", 4).unwrap();
    go(&mut r, 0.5);
    before(&mut r, 2, 5);
    assert_eq!(send(&mut r, 2, "open", 5).unwrap_err(), "present_later");
    // Away and back in the same night: not a second time. Whoever comes later that night still finds his.
    r.leave(1).unwrap();
    r.join(1, "guest 1".into()).unwrap();
    assert_eq!(r.present_row("guest 1")[1], false);
    r.join(9, "late".into()).unwrap();
    assert_eq!(r.present_row("late"), json!([0, true]));
    // The night is over.
    night(&mut r, 0);
    assert_eq!(r.present_row("late"), json!([0, false]));
}
#[test]
fn it_lies_there_from_the_stroke_on_by_the_rooms_own_clock() {
    // 1 January 2027 in Moscow, with the host's switch on and off, and in a world that was down over the stroke.
    const MIDNIGHT: f64 = 1_798_750_800.;
    for on in [true, false] {
        let mut r = room(1);
        r.new_year.wall = MIDNIGHT - 3.;
        r.new_year.on = on;
        let mut step = |r: &mut Room, seconds: f64| for _ in 0..crate::ticks(seconds) { r.tick += 1; r.new_year.wall += 1. / crate::TICK_HZ as f64; r.presents.wall += 1. / crate::TICK_HZ as f64; r.tree_step(); r.presents_step(); };
        step(&mut r, 2.9);
        assert_eq!(r.present_row("guest 1")[1], false, "not before");
        let revision = r.revision;
        step(&mut r, 0.2);
        assert!(r.present_row("guest 1")[1] == true && r.revision > revision, "with the stroke, and everybody is told");
        before(&mut r, 1, 3);
        send(&mut r, 1, "open", 3).unwrap();
        step(&mut r, 90.);
        assert_eq!(r.present_row("guest 1")[1], false, "once that night");
        let mut n = room(1);
        n.presents_load(r.presents_saved());
        (n.new_year.wall, n.new_year.on) = (MIDNIGHT + 1200., on);
        n.join(7, "late".into()).unwrap();
        step(&mut n, 0.1);
        assert_eq!((n.present_row("guest 1")[1].clone(), n.present_row("late")[1].clone()), (json!(false), json!(true)));
        // Half a day later the night is over.
        n.new_year.wall = MIDNIGHT + YEAR_AFTER + 1.;
        step(&mut n, 0.1);
        assert_eq!(n.present_row("late")[1], false);
    }
}
#[test]
fn nobody_gets_a_second_pair_or_what_the_host_has_switched_off() {
    for (cards, salutes) in [(false, false), (true, true)] {
        let mut r = room(1);
        (r.goods.cards_off, r.goods.salutes_off) = (cards, salutes);
        let mut had = 0;
        for round in 0..120 {
            // Each round a New Year of its own.
            night(&mut r, 2027 + round);
            before(&mut r, 1, (round % 24) as usize);
            send(&mut r, 1, "open", (round % 24) as usize).unwrap();
            let got = r.presents.boxes[(round % 24) as usize].open.as_ref().unwrap().kind;
            if got == GLASSES { had += 1; }
            if salutes { assert!(!powder(got), "{got}"); }
            go(&mut r, 24.);
        }
        assert!(had <= 3, "{had}: only out of a box that held a pair by itself");
    }
    // A card that waits in a box when the host switches them off is a cookie.
    let mut r = room(1);
    r.goods.cards_off = true;
    before(&mut r, 1, 8);
    r.presents.boxes[8].kind = POSTCARD;
    send(&mut r, 1, "open", 8).unwrap();
    assert_eq!(r.goods.hand(1).unwrap().ware.kind, COOKIE);
}
#[test]
fn a_bauble_out_of_a_box_bears_his_name_and_hangs_on_the_tree() {
    let mut r = room(1);
    before(&mut r, 1, 5);
    (r.presents.boxes[5].kind, r.presents.boxes[5].sound) = (BAUBLE, 0);
    send(&mut r, 1, "open", 5).unwrap();
    let hang = |r: &mut Room| r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":{"op":"hang","seat":7}}})).unwrap());
    assert_eq!(hang(&mut r).unwrap_err(), "goods_busy", "it is still on its way out of the box");
    go(&mut r, PRESENT_RISES + 0.1);
    hang(&mut r).unwrap();
    assert_eq!((r.great_tree.hung[0].what, r.great_tree.hung[0].name.as_str()), (0, "guest 1"));
}
#[test]
fn he_goes_and_comes_back_and_so_does_the_world() {
    let mut r = room(2);
    before(&mut r, 1, 1);
    send(&mut r, 1, "open", 1).unwrap();
    go(&mut r, 100.);
    r.leave(1).unwrap();
    // The room is empty of him for five minutes by the clock, in which it lived only one (nobody was there for the rest).
    r.tick += crate::ticks(60.);
    r.presents.wall += 300.;
    r.join(1, "guest 1".into()).unwrap();
    let left = (r.present_row("guest 1")[0].as_u64().unwrap() - r.tick) as f64 / crate::TICK_HZ as f64;
    assert!((left - 500.).abs() < 0.5, "{left}");
    // Another world, whose ticks begin anew, a minute later.
    night(&mut r, 2027);
    before(&mut r, 2, 2);
    send(&mut r, 2, "open", 2).unwrap();
    let text = serde_json::to_string(&r.presents_saved()).unwrap();
    let mut n = room(0);
    n.tick = 3;
    n.presents.wall = r.presents.wall + 60.;
    night(&mut n, 2027);
    n.presents_load(serde_json::from_str(&text).unwrap());
    for a in 1..=2 { n.join(a, format!("guest {a}")).unwrap(); }
    let row = n.present_row("guest 1");
    let left = (row[0].as_u64().unwrap() - 3) as f64 / crate::TICK_HZ as f64;
    assert!((left - 440.).abs() < 0.5 && row[1] == true, "{row}");
    assert_eq!(n.present_row("guest 2"), json!([3, false]), "New Year's is had, the other is his at once");
    // A clock put back, a damaged line: never more than a quarter of an hour, never the room.
    let mut n = room(0);
    n.presents.wall = 5.;
    n.presents_load(serde_json::from_str(r#"{"a":{"at":1e9},"b":{},"":{"at":7}}"#).unwrap());
    n.join(1, "a".into()).unwrap();
    n.join(2, "b".into()).unwrap();
    assert!(n.presents.guests.len() == 2 && n.present_row("a")[0].as_u64().unwrap() <= n.tick + crate::ticks(PRESENT_EVERY) && n.present_row("b")[0].as_u64().unwrap() <= n.tick);
}
#[test]
fn saves_old_and_new_are_read_by_both_worlds() {
    use crate::engine::{Engine, EstateFile, estate_path, read_estate};
    let dir = std::env::temp_dir().join(format!("red-presents-{}", std::process::id()));
    std::fs::create_dir_all(&dir).unwrap();
    let path = dir.join("worlds.json");
    let map = || Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let mut e = Engine::new(map());
    let mut r = room(1);
    before(&mut r, 1, 1);
    send(&mut r, 1, "open", 1).unwrap();
    e.rooms.insert(r.room.clone(), r);
    e.save(&path).unwrap();
    let file = read_estate(&estate_path(&path));
    assert_eq!(file.presents["presents"].len(), 1);
    let mut n = Engine::new(map());
    n.load(&path).unwrap();
    assert!(n.rooms["presents"].presents.guests.contains_key("guest 1"));
    // What the world before this one reads of it: the same file without this row, and it does not mind the row.
    #[derive(Deserialize)]
    struct Older { schema: u16, #[serde(default)] trees: BTreeMap<String, SavedTree> }
    let text = std::fs::read_to_string(estate_path(&path)).unwrap();
    let old: Older = serde_json::from_str(&text).unwrap();
    assert!(old.schema == 1 && old.trees.contains_key("presents"));
    // And its save, which has no such row, is read here: everybody may open one.
    let mut v: Value = serde_json::from_str(&text).unwrap();
    v.as_object_mut().unwrap().remove("presents");
    let old: EstateFile = serde_json::from_value(v.clone()).unwrap();
    assert!(old.presents.is_empty());
    std::fs::write(estate_path(&path), v.to_string()).unwrap();
    let mut n = Engine::new(map());
    n.load(&path).unwrap();
    assert!(n.rooms["presents"].presents.guests.is_empty());
    std::fs::remove_dir_all(&dir).unwrap();
}
#[test]
fn ten_thousand_openings() {
    let mut p = Presents::default();
    let (mut kinds, mut sounds, mut rare) = (BTreeMap::<u8, u32>::new(), [0u32; 3], [0u32; 3]);
    for k in 0..10_000u64 {
        let (sound, kind, seldom) = p.fill(500 + k * 7);
        *kinds.entry(kind).or_default() += 1;
        sounds[usize::from(sound)] += 1;
        if seldom { rare[usize::from(sound)] += 1; }
        // Every one is a thing a hand can hold, and sounds like what it is.
        assert!(good(kind.into()).is_some());
        assert!(if seldom { PRESENT_GOOD[usize::from(sound)].contains(&kind) } else { PRESENT_THINGS[usize::from(sound)].iter().any(|t| t.0 == kind) });
    }
    println!("{kinds:?} {sounds:?} {rare:?}");
    let all: Vec<u8> = PRESENT_THINGS.iter().flat_map(|t| t.iter().map(|t| t.0)).chain(PRESENT_GOOD.iter().flat_map(|g| g.iter().copied())).collect();
    for kind in &all { assert!(kinds.contains_key(kind), "{kind} never came"); }
    // None of the everyday ones is a third of all, none so rare that nobody ever sees it; the great ones one in twenty.
    for (kind, n) in &kinds { if PRESENT_THINGS.iter().any(|t| t.iter().any(|t| t.0 == *kind)) { assert!((300..2000).contains(n), "{kind}: {n}"); } }
    let great: u32 = rare.iter().sum();
    assert!((400..600).contains(&great), "{great}");
    // Shaking does not find them: they are as rare behind every sound.
    for s in 0..3 { let share = f64::from(rare[s]) / f64::from(sounds[s]); assert!((0.035..0.068).contains(&share), "{s}: {share}"); }
    // No coins, no ticket for the train, nothing that is only sold or given by the host elsewhere.
    for no in [BAG_TICKET, BAG_KIT, BAG_TREAT, WINE, ORNAMENT, VOLLEY, VEIL] { assert!(!all.contains(&no)); }
}
#[test]
fn with_sixty_guests_there_is_always_one_shut() {
    let guests = crate::HUMAN_LIMIT.min(60) as i32;
    let mut r = room(guests);
    for a in 1..=guests { r.presents.guests.insert(format!("guest {a}"), PresentGuest::default()); }
    let mut waiting: Vec<i32> = (1..=guests).collect();
    let (mut least, mut seconds, mut kept) = (24, 0., u64::MAX);
    // Everybody at once, each at whatever box is shut, ten tries a second.
    while !waiting.is_empty() {
        waiting.retain(|a| {
            let Some(n) = (0..24).find(|n| r.presents.boxes[*n].open.is_none()) else { return true };
            put(&mut r, *a, Vector::new(0., 50., 0.));
            before(&mut r, *a, n);
            let opened = send(&mut r, *a, "open", n);
            put(&mut r, *a, Vector::new(f32::from(*a as i16) * 3., 50., 90.));
            assert!(opened.is_ok() || ["present_wait", "goods_busy"].contains(&opened.clone().unwrap_err().as_str()), "{opened:?}");
            opened.is_err()
        });
        least = least.min(shut(&r));
        go(&mut r, 0.1);
        for o in r.presents.boxes.iter().filter_map(|b| b.open.as_ref()) { kept = kept.min(o.until - o.since); }
        seconds += 0.1;
        assert!(seconds < 120., "{} still wait", waiting.len());
    }
    println!("sixty guests: {seconds:.0} s, at least {least} shut, none open for less than {:.1} s", kept as f64 / crate::TICK_HZ as f64);
    assert!(least >= 1 && kept >= crate::ticks(PRESENT_LEAST + PRESENT_SNOW));
    go(&mut r, 30.);
    assert_eq!(shut(&r), 24);
}
