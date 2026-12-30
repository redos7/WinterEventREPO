// A full hall with sparklers, every way there is to come by one, at the pace of people (the mod's own key spacing and a
// moment to look): what is refused, and how long the last one waits. RED, 30 Dec 2026: "people could not take them out of
// the inventory".
use super::*;
use std::collections::BTreeMap;

const HALL_ROWS: i32 = 10;
#[derive(Default)]
struct Census { ok: usize, refused: BTreeMap<String, usize>, whom: std::collections::BTreeSet<i32> }
impl Census {
    fn note<T>(&mut self, who: i32, what: &str, r: Result<T>) -> Option<T> {
        match r {
            Ok(v) => { self.ok += 1; Some(v) }
            Err(e) => { *self.refused.entry(format!("{what}: {e}")).or_default() += 1; self.whom.insert(who); None }
        }
    }
    fn say(&self, title: &str) {
        eprintln!("CENSUS {title}: {} done, {} refused to {} guests {:?}", self.ok, self.refused.values().sum::<usize>(), self.whom.len(), self.refused);
    }
}
/// What a guest is about to do.
#[derive(Clone, Copy, Debug, PartialEq)]
enum Next { Buy(u8), Take(usize), Grab(usize), Light(usize), Hold(usize), Use, Wait, Done }
struct Guest { at: u64, next: Next, yaw: f32, pitch: f32, lit: usize, first: Option<u64>, last: u64, unput: usize }

fn crowd(n: i32, gap: f32) -> (Room, BTreeMap<i32, Guest>) {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("crowd".into(), map, 1).unwrap();
    r.open = true;
    let mut all = BTreeMap::new();
    for a in 1..=n {
        r.join(a, format!("guest {a}")).unwrap();
        r.quest.scores.entry(a).or_insert(Score { name: format!("guest {a}"), ..Default::default() }).coins = 40;
        let at = r.map.point([((a - 1) % HALL_ROWS) as f32 * gap - gap * 4.5, 0.85, -2.5 - ((a - 1) / HALL_ROWS) as f32 * gap]);
        r.physics.bodies[r.players[&a].body].set_translation(at, true);
        // Everybody looks somewhere, as at a party, at faces and a little down.
        all.insert(a, Guest { at: crate::ticks(0.4 + (a * 37 % 100) as f64 * 0.012), next: Next::Wait, yaw: (a * 47 % 360) as f32, pitch: (a * 13 % 30) as f32 - 5., lit: 0, first: None, last: 0, unput: 0 });
    }
    r.set_role(1, StageRole::Host).unwrap();
    (r, all)
}
fn do_it(r: &mut Room, a: i32, msg: Value) -> Result<()> { r.action(a, serde_json::from_value(msg).unwrap()) }
fn bag_msg(mode: &str) -> Value { json!({"action":"festive_use","kind":SPARKLER,"mode":mode}) }
fn look(r: &mut Room, a: i32, g: &Guest) {
    let seq = r.players[&a].last_seq + 1;
    r.input(a, Input { seq, yaw: g.yaw, pitch: g.pitch, ..Default::default() }).unwrap();
}
fn look_at(r: &mut Room, a: i32, g: &mut Guest, prop: usize) {
    let d = r.physics.bodies[r.props[prop].body].translation() - r.eye(&r.players[&a]);
    g.yaw = d.x.atan2(d.z).to_degrees();
    g.pitch = (-d.y).atan2((d.x * d.x + d.z * d.z).sqrt()).to_degrees();
    look(r, a, g);
}
fn free_slot(r: &Room, a: i32) -> Option<usize> {
    (0..FESTIVE_SLOTS).find(|&s| r.gift_in_slot(a, s).is_some_and(|u| usize::from(u.kind) == SPARKLER)
        || r.festive.items.values().any(|i| i.owner == a && i.slot == s as i32 && i.kind == SPARKLER))
}
/// Plays the hall for so many seconds. What comes into the hand is lit, then the next is taken.
fn play(r: &mut Room, all: &mut BTreeMap<i32, Guest>, seconds: f64, c: &mut Census) {
    let end = r.tick + crate::ticks(seconds);
    for g in all.values_mut() { g.at += r.tick; }
    let began = r.tick;
    while r.tick < end && all.values().any(|g| g.next != Next::Done) {
        for (&a, g) in all.iter_mut() {
            if r.tick % 8 == a as u64 % 8 { look(r, a, g); }
            if r.tick < g.at { continue; }
            let now = r.tick;
            let soon = move |s: f64| now + crate::ticks(s);
            let in_bag = |r: &Room| r.festive.bags.get(&a).map_or(0, |b| b.counts[SPARKLER]);
            match g.next {
                Next::Done => {}
                Next::Wait => {
                    g.next = if in_bag(r) > 0 { Next::Use } else { free_slot(r, a).map_or(Next::Done, Next::Take) };
                }
                Next::Buy(left) => {
                    g.at = soon(1.2); // (The stall's page closes after each and is opened again.)
                    let before: Vec<_> = r.festive.items.keys().copied().collect();
                    if c.note(a, "buy", do_it(r, a, json!({"action":"festive_buy","physical":true,"kind":SPARKLER}))).is_some() {
                        let new = r.festive.items.keys().find(|k| !before.contains(k)).copied();
                        g.next = match new { Some(p) => Next::Grab(p), None if left > 1 => Next::Buy(left - 1), None => Next::Use };
                    }
                }
                Next::Take(slot) => {
                    let handed = r.festive.gift.handed.len();
                    let prop = r.festive.items.values().find(|i| i.owner == a && i.slot == slot as i32).map(|i| i.prop);
                    let mut msg = json!({"action":"festive_use","mode":"take","kind":SPARKLER,"slot":slot});
                    if let Some(p) = prop { msg["prop"] = json!(p); }
                    if c.note(a, "take out", do_it(r, a, msg)).is_some() {
                        g.at = soon(0.25);
                        let given = r.festive.gift.handed.back().filter(|h| h.0 == a && h.2 == r.tick && handed < r.festive.gift.handed.len()).map(|h| h.1);
                        g.next = match given.or(prop.filter(|p| r.festive.items.contains_key(p))) { Some(p) => Next::Grab(p), None => Next::Use };
                    } else { g.at = soon(1.); }
                }
                Next::Grab(p) => {
                    if !r.festive.items.contains_key(&p) { g.next = Next::Wait; continue; }
                    look_at(r, a, g, p);
                    if c.note(a, "grab", do_it(r, a, json!({"action":"prop_grab","prop":p}))).is_some() { g.next = Next::Light(p); g.at = soon(0.4); } else {
                        // (A step to where one sees it.)
                        g.at = soon(0.6); let to = r.physics.bodies[r.props[p].body].translation() - r.eye(&r.players[&a]);
                        let body = r.players[&a].body; let from = r.physics.bodies[body].translation();
                        r.physics.bodies[body].set_translation(from + Vector::new(to.x, 0., to.z).normalize_or_zero() * (to.length() - 0.9).clamp(-0.3, 0.6) + Vector::new(to.z, 0., -to.x).normalize_or_zero() * 0.35, true);
                    }
                }
                Next::Light(p) => {
                    // (In a crowd it may have caught from a neighbour's on its way: the mod asks for no light then.)
                    if r.sparkler_lit_prop(p) || c.note(a, "light the prop", do_it(r, a, json!({"action":"festive_use","mode":"activate","kind":SPARKLER,"prop":p}))).is_some() {
                        g.lit += 1; g.first.get_or_insert(r.tick - began); g.last = r.tick - began;
                        g.next = Next::Hold(p); g.at = soon(0.5);
                    } else { g.at = soon(0.5); g.next = Next::Wait; }
                }
                // The hand is free again when it has burnt down.
                Next::Hold(p) => { g.at = soon(0.4); if !r.festive.items.contains_key(&p) || r.players[&a].grab.is_none() { g.next = Next::Wait; } }
                Next::Use => {
                    if r.festive.bags.get(&a).is_some_and(|b| b.held != Some(SPARKLER)) {
                        g.at = soon(0.3);
                        if c.note(a, "key 7", do_it(r, a, bag_msg("equip"))).is_none() { g.at = soon(1.); }
                        continue;
                    }
                    if c.note(a, "light out of the bag", do_it(r, a, bag_msg("use"))).is_some() {
                        g.lit += 1; g.first.get_or_insert(r.tick - began); g.last = r.tick - began; g.at = soon(0.3);
                        if g.lit % 4 == 3 {
                            // (Squeezed in between furniture there may be no flat place for one: it burns on in the hand.)
                            let done = do_it(r, a, bag_msg("plant"));
                            if done.as_ref().is_err_and(|e| e == "out_of_reach") { g.unput += 1; } else { c.note(a, "plant", done); }
                        }
                        g.next = Next::Wait;
                    } else { g.at = soon(1.); }
                }
            }
        }
        r.step();
    }
    let s = |t: u64| t as f64 / crate::ticks(1.) as f64;
    let mut first: Vec<f64> = all.values().filter_map(|g| g.first).map(s).collect();
    first.sort_by(f64::total_cmp);
    let none = all.values().filter(|g| g.lit == 0).count();
    eprintln!("   lit {} by {} guests; first one after {:.1} s (half of them), {:.1} s (the last of them); {none} guests got none in {:.0} s; all done after {:.1} s",
        all.values().map(|g| g.lit).sum::<usize>(), first.len(), first.get(first.len() / 2).copied().unwrap_or(-1.), first.last().copied().unwrap_or(-1.), s(r.tick - began), s(all.values().map(|g| g.last).max().unwrap_or(0)));
}

fn gift_to_all(n: i32, gap: f32) -> (Census, BTreeMap<i32, Guest>) {
    let (mut r, mut all) = crowd(n, gap);
    for _ in 0..25 { for (&a, g) in &all { look(&mut r, a, g); } r.step(); }
    let mut c = Census::default();
    c.note(1, "gift", do_it(&mut r, 1, json!({"action":"quest","command":{"do":"gift","kind":SPARKLER,"count":3,"to":"all","press":7}})));
    play(&mut r, &mut all, 60., &mut c);
    c.say(&format!("a sparkler gift of three to all {n}, {gap} m apart, out of the slots"));
    (c, all)
}
#[test]
fn a_gift_to_the_whole_hall_comes_out_of_everybodys_slots_at_once() {
    let mut bad = Vec::new();
    for n in [3, 4, 30, 60] {
        for gap in [1.2, 0.8] {
            let (c, all) = gift_to_all(n, gap);
            if !c.refused.is_empty() || all.values().any(|g| g.lit != 3) || all.values().map(|g| g.unput).sum::<usize>() > 2 { bad.push((n, gap, c.refused)); }
        }
    }
    assert!(bad.is_empty(), "{bad:?}");
}
#[test]
fn a_whole_hall_buys_at_the_stall_as_fast_as_the_page_opens() {
    let mut bad = Vec::new();
    for n in [30, 60] {
        let (mut r, mut all) = crowd(n, 0.8);
        // Around the counter, as many as fit in its reach; the others behind them, who come up when somebody goes.
        let counter = r.map.point(r.map.stall.as_ref().unwrap().counter);
        let mut spots = Vec::new();
        for ring in 0..12 { for k in 0..36 {
            let (d, t) = (0.65 + ring as f32 * 0.25, k as f32 * 10_f32.to_radians());
            let at = counter + Vector::new(d * t.cos(), 0.15, d * t.sin());
            if spots.iter().any(|s: &Vector| s.distance(at) < 0.68) { continue; }
            let shape = SharedShape::cuboid(0.3, 0.6, 0.3);
            let people: Vec<_> = r.players.values().map(|p| p.collider).collect();
            let not_people = |h: ColliderHandle, _: &Collider| !people.contains(&h);
            if r.physics.intersect_shape(Pose::from_translation(at + Vector::Y * 0.1), shape.as_ref(), QueryFilter::default().exclude_sensors().predicate(&not_people)).next().is_none() { spots.push(at); }
        } }
        eprintln!("   room for {} people within reach of the counter", spots.len());
        for (k, (&a, g)) in all.iter_mut().enumerate() {
            r.physics.bodies[r.players[&a].body].set_translation(spots[k % spots.len()] + Vector::Y * (k / spots.len()) as f32 * 0.01, true);
            g.next = Next::Buy(4);
        }
        let mut c = Census::default();
        play(&mut r, &mut all, 60., &mut c);
        c.say(&format!("{n} buy four each"));
        // (One on the counter may stand behind another: a step to the side, and it is had. Nobody goes without.)
        let steps = c.refused.remove("grab: prop_obstructed").unwrap_or(0);
        if !c.refused.is_empty() || steps > 6 || all.values().any(|g| g.lit == 0) { bad.push((n, c.refused)); }
    }
    assert!(bad.is_empty(), "{bad:?}");
}
#[test]
fn a_whole_hall_lights_and_plants_out_of_the_bag() {
    for n in [30, 60] {
        let (mut r, mut all) = crowd(n, 0.8);
        for a in 1..=n { r.festive.bags.entry(a).or_default().counts[SPARKLER] = 12; }
        let mut c = Census::default();
        play(&mut r, &mut all, 60., &mut c);
        c.say(&format!("{n} with twelve each in the bag"));
        assert!(c.refused.is_empty());
        assert!(all.values().all(|g| g.lit == 12));
    }
}
#[test]
fn a_bought_one_put_away_comes_out_again_in_a_dense_crowd() {
    let (mut r, mut all) = crowd(60, 0.7);
    for _ in 0..25 { for (&a, g) in &all { look(&mut r, a, g); } r.step(); }
    let props: Vec<_> = (0..r.props.len()).filter(|&i| r.map.festive_kind(i) == Some(SPARKLER) && !r.map.gift_pool.goods.contains(&i)).collect();
    assert_eq!(props.len(), FESTIVE_PER_KIND);
    for (k, &prop) in props.iter().enumerate() {
        r.festive.items.insert(prop, FestiveItem { prop, kind: SPARKLER, owner: 23 + k as i32, slot: 1, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
    }
    let mut c = Census::default();
    play(&mut r, &mut all, 40., &mut c);
    c.say("six bought ones out of the slots of six in the middle of a crowd");
    assert!(c.refused.is_empty() && all.values().map(|g| g.lit).sum::<usize>() == 6);
}
#[test]
fn what_stops_one_guest_alone() {
    // Not a matter of numbers: said here so that it is known. (slot = a gift out of slot 1, bag = the key and the light)
    let mut said = Vec::new();
    for case in ["nothing", "seated", "a cup in the hand", "a popper out of the bag in the hand", "an unlit sparkler in the hand", "on the train", "no aim for a second", "nose to a wall"] {
        let (mut r, all) = crowd(1, 1.);
        r.festive.bags.entry(1).or_default().counts = [1, 2, 0, 0, 0];
        let mut c = Census::default();
        r.tick += 400;
        for _ in 0..25 { look(&mut r, 1, &all[&1]); r.step(); }
        assert!(r.gift_land(1, GiftUnit { kind: SPARKLER as u8, toasted: false }));
        match case {
            "seated" => { let at = r.map.point(r.map.seats[0].position); r.physics.bodies[r.players[&1].body].set_translation(at, true); do_it(&mut r, 1, json!({"action":"sit","seat":0})).unwrap(); }
            "a cup in the hand" => { let p = r.drinks[0].prop; let yaw = r.players[&1].camera_yaw;
                r.players.get_mut(&1).unwrap().grab = Some(Grab { prop: p, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw, rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None }); }
            "a popper out of the bag in the hand" => do_it(&mut r, 1, json!({"action":"festive_use","kind":0,"mode":"equip"})).unwrap(),
            "an unlit sparkler in the hand" => do_it(&mut r, 1, bag_msg("equip")).unwrap(),
            "on the train" => { if let Err(e) = r.quest_to_train(1) { eprintln!("   no train: {e}"); } }
            "no aim for a second" => r.tick += crate::ticks(1.),
            "nose to a wall" => { let mut at = r.physics.bodies[r.players[&1].body].translation(); let way = Vector::Z;
                let me = r.players[&1].collider;
                let d = r.physics.cast_ray(&Ray::new(at + Vector::Y * 0.5, way), 60., true, QueryFilter::default().exclude_collider(me).exclude_sensors()).map_or(0., |(_, d)| d);
                at += way * (d - 0.32); r.physics.bodies[r.players[&1].body].set_translation(at, true); r.step();
                look(&mut r, 1, &Guest { at: 0, next: Next::Wait, yaw: 0., pitch: 0., lit: 0, first: None, last: 0, unput: 0 }); }
            _ => {}
        }
        c.note(1, "slot", do_it(&mut r, 1, json!({"action":"festive_use","mode":"take","kind":SPARKLER,"slot":0})));
        let (mut r2, c2) = (r, &mut c);
        c2.note(1, "bag", do_it(&mut r2, 1, bag_msg("equip")));
        c2.note(1, "light", do_it(&mut r2, 1, bag_msg("use")));
        said.push(format!("{case}: {} of 3 {:?}", c.ok, c.refused));
    }
    for line in said { eprintln!("ALONE {line}"); }
}
