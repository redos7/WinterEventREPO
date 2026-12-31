use super::*;

fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("fox".into(), map, 5).unwrap();
    r.open = true;
    for a in 1..=guests {
        r.join(a, format!("G{a}")).unwrap();
    }
    r.step_fox();
    r
}
fn put(r: &mut Room, actor: i32, p: FoxSpot, vel: FoxSpot, crouch: bool) {
    let at = r.fox_point(p) + Vector::Y * if crouch { 0.52 } else { 0.87 };
    let q = r.players.get_mut(&actor).unwrap();
    q.crouched = crouch;
    let body = q.body;
    r.physics.bodies[body].set_translation(at, true);
    r.physics.bodies[body].set_linvel(Vector::new(vel[0], 0., vel[1]), true);
}
fn look(r: &mut Room, actor: i32, yaw: f32) {
    r.players.get_mut(&actor).unwrap().input = Some(Input { yaw, ..Default::default() });
}
/// Only her: the guests stay where they were put.
fn pass(r: &mut Room, seconds: f32, mut each: impl FnMut(&mut Room)) {
    for _ in 0..fox_ticks(seconds) {
        r.tick += 1;
        r.step_fox();
        each(r);
    }
}
fn here(r: &Room) -> FoxSpot {
    r.fox.plan.at(r.tick).0
}
fn stand_her(r: &mut Room, at: FoxSpot, yaw: f32) {
    let tick = r.tick;
    r.fox.steps.clear();
    r.fox.next = None;
    r.fox.plan = FoxPlan { id: 1, act: FoxAct::Sit, start: tick, turn: 0, span: fox_ticks(1.), from: at, to: at, high: 0., yaw: [yaw; 2], way: None, side: 1, beat: 0.5 };
}
fn mandarin(r: &mut Room, actor: i32) {
    let g = good(MANDARIN.into()).unwrap();
    r.goods.serial += 1;
    let id = r.goods.serial;
    let tick = r.tick;
    r.goods.bags.entry(actor).or_default().hand = Some(Held { ware: Ware::new(g), id, since: tick, busy: 0, born: tick, hold: 0, from: 0 });
}
fn mandarins(r: &Room, name: &str) -> usize {
    let s = serde_json::to_value(r.goods_saved()).unwrap();
    let b = &s["bags"][name];
    b["sealed"]["20"].as_u64().unwrap_or(0) as usize + b["open"].as_array().map_or(0, |o| o.iter().filter(|w| w["kind"] == 20).count())
}

#[test]
fn she_knows_the_ground_and_a_way_to_every_haunt() {
    let r = room(1);
    let g = r.fox_ground();
    assert!(g.open(FOX_SEAT) && g.near(FOX_DEN, 0.6).is_some());
    assert!(!g.open([4.78, -18.24]), "through the sleigh");
    assert!(!g.open([13.35, -25.]), "through the garden rail");
    assert!(!g.open([20.5, -25.]), "through the stall");
    assert!((g.height(FOX_SEAT)).abs() < 0.05 && (g.height([-19., -34.]) + 0.31).abs() < 0.25);
    for h in FOX_HAUNTS {
        let to = g.near(h, 3.).unwrap_or_else(|| panic!("nowhere to stand at {h:?}"));
        let way = g.way(FOX_SEAT, to, &[], 0.).unwrap_or_else(|| panic!("no way to {h:?}"));
        assert!(way.windows(2).all(|w| g.clear(w[0], w[1])), "{h:?} {way:?}");
    }
    if std::env::var_os("FOX_MAP").is_some() {
        for j in (0..g.nz).step_by(1) {
            println!("{:6.1} {}", g.z0 + j as f32 * FOX_CELL, (0..g.nx).map(|i| match g.kind[j * g.nx + i] { k if k & FOX_OPEN == 0 => '#', k if k & FOX_ICE != 0 => '~', k if k & FOX_RAIL != 0 => '=', k if k & FOX_DEEP != 0 => '.', _ => ',' }).collect::<String>());
        }
    }
}

#[test]
fn rounded_corners_touch_nothing() {
    let mut r = room(1);
    let (mut ways, mut worst) = (0, 0u128);
    for _ in 0..400 {
        let pick = |r: &mut Room| { let (a, b) = (r.fox.pick(), r.fox.pick()); [-40. + 74. * a, -50. + 38. * b] };
        let (a, b) = (pick(&mut r), pick(&mut r));
        let g = r.fox_ground();
        let (Some(a), Some(b)) = (g.near(a, 1.), g.near(b, 1.)) else { continue };
        let t = std::time::Instant::now();
        let Some(points) = g.way(a, b, &[], 0.) else { continue };
        worst = worst.max(t.elapsed().as_micros());
        if points.len() < 2 { continue; }
        ways += 1;
        let w = FoxWay::new(points.clone(), FOX_TROT, 0., 1.9, 0., 0.);
        let n = (w.length() / 0.1) as usize;
        let off = (0..=n).filter(|i| !g.open(w.at(*i as f32 * 0.1))).count();
        assert!(off as f32 <= 0.012 * n as f32 + 1., "{off} of {n} places on a way of {:.0} m lie in something", w.length());
        assert!((w.gone(w.seconds) - w.length()).abs() < 0.01);
    }
    println!("{ways} ways, the dearest took {worst} us");
    assert!(ways > 150);
}

/// The world stands still while she thinks: half a tick is the most a way may take, with the estate full of people too.
#[test]
fn a_way_among_sixty_guests_does_not_hold_up_the_world() {
    let mut r = room(1);
    let (mut ways, mut all) = (0, vec![]);
    for _ in 0..200 {
        let pick = |r: &mut Room| { let (a, b) = (r.fox.pick(), r.fox.pick()); [-40. + 74. * a, -50. + 38. * b] };
        let crowd: Vec<(FoxSpot, f32)> = (0..60).map(|_| (pick(&mut r), 5.8)).collect();
        let (a, b) = (pick(&mut r), pick(&mut r));
        let g = r.fox_ground();
        let (Some(a), Some(b)) = (g.near(a, 1.), g.near(b, 1.)) else { continue };
        // The quickest of three: what the search costs, not what else the machine is doing.
        all.push((0..3).map(|_| { let t = std::time::Instant::now(); std::hint::black_box(g.way(a, b, &crowd, 0.6)); t.elapsed().as_micros() }).min().unwrap());
        let found = g.way(a, b, &crowd, 0.6).is_some();
        assert_eq!(found, g.part[g.cell(a).unwrap()] == g.part[g.cell(b).unwrap()], "there is a way from {a:?} to {b:?}, and she does not find it");
        ways += found as u32;
    }
    all.sort();
    println!("{ways} ways among sixty: the middle one {} us, the dearest {} us", all[all.len() / 2], all[all.len() - 1]);
    assert!(ways > 80);
    assert!(all[all.len() - 1] < 10_000 || cfg!(debug_assertions), "{all:?}");
}

#[test]
fn an_evening_has_no_jumps_and_she_never_walks_through_anything() {
    let mut r = room(4);
    let mut spots = [[5., -20.5f32], [2., -17.], [16., -24.], [-6., -21.]];
    let mut goals = spots;
    let mut pace = [0f32; 4];
    let mut last = here(&r);
    let mut acts = std::collections::BTreeMap::<String, u32>::new();
    let (mut plans, mut id, mut inside, mut total) = (0, 0, 0, 0);
    for minute in 0..25 {
        pass(&mut r, 60., |r| {
            for a in 0..4 {
                if r.fox.pick() < 0.002 {
                    let (x, z) = (r.fox.pick(), r.fox.pick());
                    let to = [-11. + 28. * x, -26. + 11. * z];
                    if r.fox_ground().open(to) { goals[a] = to; pace[a] = [1.2, 1.9, 3.4][(r.fox.pick() * 3.) as usize % 3]; }
                }
                let d = far(spots[a], goals[a]);
                let v = if d > 0.1 { [(goals[a][0] - spots[a][0]) / d * pace[a], (goals[a][1] - spots[a][1]) / d * pace[a]] } else { [0., 0.] };
                spots[a] = [spots[a][0] + v[0] * 0.02, spots[a][1] + v[1] * 0.02];
                put(r, a as i32 + 1, spots[a], v, d < 0.1 && a % 2 == 0);
            }
            let (now, _, _) = r.fox.plan.at(r.tick);
            let step = far(now, last);
            assert!(step < 0.165, "minute {minute}: {step} m in one tick, {:?}", r.fox.plan);
            last = now;
            total += 1;
            if !r.fox_ground().open(now) { inside += 1; }
            if r.fox.plan.id != id {
                id = r.fox.plan.id;
                plans += 1;
                *acts.entry(r.fox.plan.way.as_ref().map_or(format!("{:?}", r.fox.plan.act), |w| w.gait.name.into())).or_default() += 1;
            }
        });
    }
    println!("{plans} plans in 25 minutes, {inside} of {total} ticks inside of something: {acts:?}");
    println!("trust {:?}", r.fox.trust);
    assert!(inside as f32 / (total as f32) < 0.004, "{inside} of {total}");
    assert!(acts.len() > 14, "{acts:?}");
    for must in ["Leap", "Dive", "trot", "stalk", "Sit"] { assert!(acts.contains_key(must), "never {must}"); }
}

#[test]
fn quiet_company_wins_her_and_running_loses_her() {
    let mut r = room(2);
    let mut minutes = 0;
    for m in 1..=20 {
        pass(&mut r, 60., |r| { put(r, 1, [4., -21.5], [0., 0.], true); put(r, 2, [-40., 20.], [0., 0.], false); });
        minutes = m;
        println!("minute {m}: trust {:.1}, she is {:.1} m away, {:?}", r.fox.trust("G1"), far(here(&r), [4., -21.5]), r.fox.plan.act);
        if r.fox.trust("G1") >= 45. { break; }
    }
    println!("food from the hand after {minutes} minutes");
    assert!((3..=14).contains(&minutes), "{minutes}");
    assert_eq!(r.fox.trust("G2"), 0.);
    let had = r.fox.trust("G1");
    // At a run, right at her.
    for _ in 0..8 {
        let at = here(&r);
        let from = [at[0] - 2., at[1]];
        put(&mut r, 1, from, [4., 0.], false);
        pass(&mut r, 0.3, |_| ());
        put(&mut r, 1, [-30., 20.], [0., 0.], false);
        pass(&mut r, 5., |_| ());
    }
    assert!(r.fox.trust("G1") < had - 5., "{had} -> {}", r.fox.trust("G1"));
    assert!(r.fox.trust("G1") >= 29., "never more than a step at once");
}

/// One evening is luck. Twelve of them, each with its own dice, and she begins at another haunt each time.
#[test]
fn quiet_company_wins_her_on_nearly_every_evening() {
    let mut took = vec![];
    for n in 0..12u64 {
        let mut r = room(1);
        r.fox.seed = r.fox.seed.wrapping_add(n.wrapping_mul(0x9e3779b97f4a7c15));
        let from = r.fox_ground().near(FOX_HAUNTS[n as usize % FOX_HAUNTS.len()], 3.).unwrap();
        stand_her(&mut r, from, 30. * n as f32);
        let mut m = 0;
        while m < 25 && r.fox.trust("G1") < 45. {
            pass(&mut r, 60., |r| put(r, 1, [4., -21.5], [0., 0.], true));
            m += 1;
        }
        took.push(m);
    }
    println!("food from the hand after {took:?} minutes");
    assert!(took.iter().filter(|m| (3..=14).contains(*m)).count() >= 10, "{took:?}");
    assert!(took.iter().all(|m| *m <= 20), "{took:?}");
}

#[test]
fn who_runs_at_her_sees_a_tail() {
    let mut r = room(1);
    stand_her(&mut r, FOX_SEAT, 135.);
    let mut spot = [6.66, -24.5];
    let mut least = 99f32;
    pass(&mut r, 3.5, |r| {
        let at = here(r);
        let d = far(spot, at);
        let v = [(at[0] - spot[0]) / d * 4.4, (at[1] - spot[1]) / d * 4.4];
        spot = [spot[0] + v[0] * 0.02, spot[1] + v[1] * 0.02];
        if !r.fox_ground().open(spot) { spot = [spot[0] - v[0] * 0.02, spot[1] - v[1] * 0.02]; }
        put(r, 1, spot, v, false);
        least = least.min(far(spot, here(r)));
    });
    assert!(least > 0.8, "caught at {least} m");
    assert!(far(spot, here(&r)) > 2.5);
}

#[test]
fn food_is_taken_by_a_friend_only_and_one_piece_of_it() {
    let mut r = room(1);
    stand_her(&mut r, [6.6, -20.], 90.);
    put(&mut r, 1, [9., -20.], [0., 0.], true);
    pass(&mut r, 0.4, |_| ());
    assert_eq!(r.fox_command(1, FoxOp::Feed).unwrap_err(), "no_item");
    mandarin(&mut r, 1);
    assert_eq!(r.fox_command(1, FoxOp::Feed).unwrap_err(), "fox_shy");
    r.fox.trust.insert("G1".into(), 50.);
    stand_her(&mut r, [6.6, -20.], 90.);
    r.fox_command(1, FoxOp::Feed).unwrap();
    let had = r.goods.hand(1).unwrap().ware.uses;
    let mut acts = vec![];
    pass(&mut r, 16., |r| { if acts.last() != Some(&r.fox.plan.act) { acts.push(r.fox.plan.act); } });
    assert_eq!(r.goods.hand(1).unwrap().ware.uses, had - 1, "{acts:?}");
    assert!(acts.contains(&FoxAct::Reach) && acts.contains(&FoxAct::Eat), "{acts:?}");
    assert!(r.fox.trust("G1") >= 60. && r.fox.carries == 0);
    // A second piece at once is eaten as well, but buys nothing.
    let t = r.fox.trust("G1");
    r.fox_command(1, FoxOp::Feed).unwrap();
    pass(&mut r, 16., |_| ());
    assert!(r.fox.trust("G1") < t + 1., "{t} {}", r.fox.trust("G1"));
}

#[test]
fn a_friend_feeds_and_strokes_her_in_company() {
    let mut r = room(3);
    for (a, at) in [(1, [9., -20.]), (2, [9.6, -21.]), (3, [9.7, -19.1])] {
        put(&mut r, a, at, [0., 0.], a == 1);
    }
    r.fox.trust.insert("G1".into(), 50.);
    mandarin(&mut r, 1);
    stand_her(&mut r, [6.6, -20.], 90.);
    pass(&mut r, 0.4, |_| ());
    stand_her(&mut r, [6.6, -20.], 90.);
    r.fox_command(1, FoxOp::Feed).unwrap();
    let had = r.goods.hand(1).unwrap().ware.uses;
    let mut acts = vec![];
    pass(&mut r, 16., |r| { if acts.last() != Some(&r.fox.plan.act) { acts.push(r.fox.plan.act); } });
    assert_eq!(r.goods.hand(1).unwrap().ware.uses, had - 1, "two strangers stand beside us: {acts:?}");
    r.fox.trust.insert("G1".into(), 70.);
    stand_her(&mut r, [7.7, -20.], 90.);
    r.fox_command(1, FoxOp::Pet).unwrap();
    let mut petted = 0;
    pass(&mut r, 3., |r| petted += usize::from(r.fox.plan.act == FoxAct::Pet));
    assert!(petted as f64 > 2. * TICK_HZ as f64, "she stays for it: {petted}");
    r.fox.trust.insert("G1".into(), 90.);
    r.fox_scene(FoxScene::Beside, 1);
    let from = r.tick + 1;
    r.fox_step_from(from);
    let mut curled = 0;
    pass(&mut r, 22., |r| curled += usize::from(r.fox.plan.act == FoxAct::Curl));
    assert!(curled as f64 > 3. * TICK_HZ as f64, "she lies down beside her friend: {curled}, {:?}", r.fox.plan.act);
    // Without a friend at it the strangers are too near for her, as ever.
    r.fox.who = 0;
    stand_her(&mut r, [7.7, -20.], 90.);
    pass(&mut r, 4., |_| ());
    let here = r.fox.plan.at(r.tick).0;
    assert!(far(here, [9.6, -21.]) > 3., "{here:?}");
}

#[test]
fn startled_while_eating_she_can_be_fed_again() {
    let mut r = room(1);
    put(&mut r, 1, [9., -20.], [0., 0.], true);
    r.fox.trust.insert("G1".into(), 70.);
    mandarin(&mut r, 1);
    stand_her(&mut r, [6.6, -20.], 90.);
    r.fox_command(1, FoxOp::Feed).unwrap();
    for _ in 0..fox_ticks(16.) {
        pass(&mut r, 0.02, |_| ());
        if r.fox.carries != 0 { break; }
    }
    assert!(r.fox.carries != 0, "she has the piece");
    r.fox_flee([9., -20.], 1., true);
    pass(&mut r, 40., |_| ());
    assert_eq!(r.fox.carries, 0);
    r.fox.trust.insert("G1".into(), 70.);
    stand_her(&mut r, [7.7, -20.], 90.);
    r.fox_command(1, FoxOp::Pet).unwrap();
}

#[test]
fn a_stroke_has_to_be_earned() {
    let mut r = room(1);
    stand_her(&mut r, [6.6, -20.], 90.);
    put(&mut r, 1, [7.7, -20.], [0., 0.], true);
    r.fox.trust.insert("G1".into(), 40.);
    assert_eq!(r.fox_command(1, FoxOp::Pet).unwrap_err(), "fox_shy");
    assert_eq!(r.fox.plan.act, FoxAct::Hop);
    assert!(r.fox.trust("G1") < 40.);
    let mut r = room(1);
    stand_her(&mut r, [6.6, -20.], 90.);
    put(&mut r, 1, [7.7, -20.], [0., 0.], true);
    r.fox.trust.insert("G1".into(), 62.);
    r.fox_command(1, FoxOp::Pet).unwrap();
    assert_eq!(r.fox.plan.act, FoxAct::Pet);
    assert_eq!(r.fox.trust("G1"), 65.);
    let id = r.fox.plan.id;
    r.fox_command(1, FoxOp::Pet).unwrap();
    assert_eq!(r.fox.plan.id, id, "one stroke at a time");
    put(&mut r, 1, [12., -20.], [0., 0.], true);
    assert_eq!(r.fox_command(1, FoxOp::Pet).unwrap_err(), "out_of_reach");
}

/// Lets her rob the first guest, who stands with their back to her.
fn robbed() -> Room {
    let mut r = room(2);
    put(&mut r, 1, [0., -20.], [0., 0.], false);
    put(&mut r, 2, [-40., 20.], [0., 0.], false);
    look(&mut r, 1, 0.);
    mandarin(&mut r, 1);
    stand_her(&mut r, [0.5, -25.], 0.);
    pass(&mut r, 14., |r| { let t = r.tick; if t % 50 == 0 { stand_her(r, [0.5, -25.], 0.); } });
    r.fox_scene(FoxScene::Theft, 1);
    pass(&mut r, 45., |r| { put(r, 1, [0., -20.], [0., 0.], false); });
    r
}

#[test]
fn she_steals_buries_and_one_digs_it_up_again() {
    let mut r = robbed();
    assert!(r.goods.hand(1).is_none(), "{:?}", r.fox.plan);
    assert_eq!(r.fox.caches.len(), 1, "mouth {:?} steps {:?}", r.fox.mouth, r.fox.steps);
    assert_eq!(mandarins(&r, "G1"), 1, "a save has it in the owner's bag");
    let snap = r.snapshot();
    assert!(!snap["fox"]["trail"].as_array().unwrap().is_empty());
    let c = r.fox.caches[0].clone();
    assert!(far(c.at, [0., -20.]) > 6.);
    // Her tracks lead there.
    let last = snap["fox"]["trail"].as_array().unwrap().last().unwrap()["to"].clone();
    assert!(far([last[0].as_f64().unwrap() as f32 / 100., last[1].as_f64().unwrap() as f32 / 100.], c.at) < 1.);
    assert_eq!(r.fox_command(2, FoxOp::Dig { id: c.id }).unwrap_err(), "out_of_reach");
    // Whoever finds it: it is the owner's.
    put(&mut r, 2, c.at, [0., 0.], true);
    let coins = r.tokens(2);
    r.fox.caches[0].coin = true;
    r.fox_command(2, FoxOp::Dig { id: c.id }).unwrap();
    assert_eq!(r.tokens(2), coins + 1);
    assert_eq!(mandarins(&r, "G1"), 1);
    assert_eq!(mandarins(&r, "G2"), 0);
    assert_eq!(r.fox_command(2, FoxOp::Dig { id: c.id }).unwrap_err(), "no_item");
    // Not the same guest again.
    mandarin(&mut r, 1);
    pass(&mut r, 14., |_| ());
    let g = r.fox_find(1).unwrap();
    assert!(!r.fox_mark(&g));
}

#[test]
fn nothing_is_lost_by_leaving_by_time_or_by_a_save() {
    let mut r = robbed();
    r.leave(1).unwrap();
    assert!(r.fox.caches.is_empty() && r.fox.trail.is_empty());
    assert_eq!(mandarins(&r, "G1"), 1);
    let mut r = robbed();
    pass(&mut r, 241., |_| ());
    assert!(r.fox.caches.is_empty() && r.fox.mouth.is_none());
    assert_eq!(mandarins(&r, "G1"), 1);
    assert_eq!(r.goods.bags[&1].sealed.get(&MANDARIN).copied().unwrap_or(0) + r.goods.bags[&1].open.len() as u16, 1);
    // Somebody whose eyes are on her keeps what is theirs.
    let mut r = room(1);
    put(&mut r, 1, [0., -20.], [0., 0.], false);
    mandarin(&mut r, 1);
    look(&mut r, 1, 180.);
    stand_her(&mut r, [0., -25.], 0.);
    pass(&mut r, 13., |r| { let t = r.tick; if t % 50 == 0 { stand_her(r, [0., -25.], 0.); } });
    r.fox_scene(FoxScene::Theft, 1);
    pass(&mut r, 30., |r| {
        let at = here(r);
        look(r, 1, toward([0., -20.], at));
    });
    assert!(r.goods.hand(1).is_some());
}

#[test]
fn trust_is_kept_in_the_side_file_and_a_bad_word_never_enters() {
    let mut r = room(2);
    r.fox.befriend("G1", 66.);
    r.fox.befriend("G2", -5.);
    let text = serde_json::to_string(&r.fox_saved()).unwrap();
    assert_eq!(text, r#"{"trust":{"G1":66.0}}"#);
    let mut s = room(1);
    s.fox_load(serde_json::from_str(&text).unwrap());
    assert_eq!(s.fox.trust("G1"), 66.);
    s.fox_load(serde_json::from_value(json!({"trust":{"a":4000.0,"b":-3.0}})).unwrap());
    assert_eq!((s.fox.trust("a"), s.fox.trust("b")), (100., 0.));
}

#[test]
fn bangs_and_snowballs_are_remembered() {
    let mut r = room(1);
    r.fox.trust.insert("G1".into(), 70.);
    stand_her(&mut r, [0., -20.], 0.);
    put(&mut r, 1, [5., -20.], [0., 0.], false);
    let at = r.fox_point([3., -20.]);
    r.fox_hears(at, 1., 1);
    assert_eq!(r.fox.trust("G1"), 67.);
    assert!(r.fox.mood.wary > 0.5);
    pass(&mut r, 4., |_| ());
    assert!(far(here(&r), [3., -20.]) > 6., "{:?}", here(&r));
    let on = here(&r);
    let at = r.fox_point(on) + Vector::Y * 0.3;
    r.fox_snowed(at, 1);
    assert_eq!(r.fox.trust("G1"), 55.);
}

#[test]
fn a_late_comer_works_out_the_same_fox() {
    let mut r = room(3);
    for _ in 0..200 {
        pass(&mut r, 1.7, |_| ());
        let p = r.snapshot()["fox"]["plan"].clone();
        let Some(flat) = p["way"].as_array() else { continue };
        let points: Vec<FoxSpot> = flat.chunks(2).map(|c| [c[0].as_f64().unwrap() as f32 / 100., c[1].as_f64().unwrap() as f32 / 100.]).collect();
        let v: Vec<f32> = p["v"].as_array().unwrap().iter().map(|v| v.as_f64().unwrap() as f32).collect();
        let gait = [FOX_WALK, FOX_TROT, FOX_RUN, FOX_BOUND, FOX_SLINK, FOX_STALK].into_iter().find(|g| p["act"] == g.name).unwrap();
        let w = FoxWay::new(points, gait, v[0], v[1], v[2], p["beatat"].as_f64().unwrap() as f32);
        let mine = r.fox.next.as_ref().unwrap_or(&r.fox.plan).way.as_ref().unwrap();
        assert!((w.seconds - mine.seconds).abs() < 0.002 && (w.phase(9999.) - mine.phase(9999.)).abs() < 0.01);
        for i in 0..20 {
            let t = mine.seconds * i as f32 / 19.;
            assert!(far(w.body(w.gone(t)).0, mine.body(mine.gone(t)).0) < 0.004);
        }
    }
}

#[test]
fn the_mod_goes_the_same_way() {
    // Printed by the mod's own FoxWay (dpw-033-notes/fox/bench, `foxbench numbers`).
    let w = FoxWay::new(vec![[0., 0.], [2., 1.], [2.5, 4.], [-1., 5.2]], FOX_TROT, 0.4, 1.9, 0.6, 0.25);
    let got: Vec<f32> = [0.5, 1.3, 2.6, 4.].iter().flat_map(|t| { let s = w.gone(*t); let p = w.at(s); [s, p[0], p[1], w.phase(*t)] }).chain([w.length(), w.seconds]).collect();
    let mod_says: Vec<f32> = include_str!("../data/fox_way.txt").split_whitespace().map(|v| v.parse().unwrap()).collect();
    assert_eq!(got.len(), mod_says.len());
    for (a, b) in got.iter().zip(&mod_says) {
        assert!((a - b).abs() < 0.004, "{got:?}\n{mod_says:?}");
    }
}

#[test]
fn sixty_guests_cost_little() {
    let mut r = room(60);
    for a in 1..=60 {
        put(&mut r, a, [-12. + 0.4 * a as f32, -22. + (a % 7) as f32], [0., 0.], a % 3 == 0);
    }
    let (mut bytes, mut news, mut worst, mut last) = (0usize, 0, 0u128, Value::Null);
    let t0 = std::time::Instant::now();
    let ticks = fox_ticks(300.);
    for _ in 0..ticks {
        r.tick += 1;
        let t = std::time::Instant::now();
        r.step_fox();
        worst = worst.max(t.elapsed().as_micros());
    }
    let mean = t0.elapsed().as_micros() as f64 / ticks as f64;
    for _ in 0..ticks {
        r.tick += 1;
        r.step_fox();
        if r.tick % 10 == 0 {
            let now = r.fox_snapshot();
            if now != last {
                news += 1;
                // The adapter sends the keys that changed.
                bytes += now.as_object().unwrap().iter().filter(|(k, v)| last.get(k.as_str()) != Some(*v)).map(|(k, v)| k.len() + 4 + v.to_string().len()).sum::<usize>();
                last = now;
            }
        }
    }
    println!("sixty guests: {mean:.1} us a tick, the worst {worst} us; {} bytes a second to each, {news} changes in five minutes; whole {} bytes", bytes / 300, r.fox_snapshot().to_string().len());
    assert!(mean < 90. || cfg!(debug_assertions), "{mean}");
    assert!(bytes / 300 < 400, "{}", bytes / 300);
}

#[test]
fn orders_for_the_stand_are_refused_in_a_real_world() {
    let mut r = room(1);
    let op: FoxOp = serde_json::from_value(json!({"op":"stand","scene":"mouse","trust":100})).unwrap();
    assert_eq!(r.fox_command(1, op).unwrap_err(), "cannot_use");
    assert_eq!(r.fox.trust("G1"), 0.);
    for s in ["mouse", "theft", "back", "sing"] { assert!(fox_named(s).is_some()); }
}

#[test]
fn she_snaps_at_soap_bubbles_and_tilts_her_head_at_a_whistle() {
    let mut r = room(1);
    r.fox.trust.insert("G1".into(), 65.);
    put(&mut r, 1, [3., -20.], [0., 0.], false);
    stand_her(&mut r, [6.6, -20.], 90.);
    let (tick, at) = (r.tick, r.fox_point([4., -20.]) + Vector::Y);
    r.goods.tell(DID_OUT, BUBBLES, 1, 0, tick, 20., 0, at, Vector::X * 0.1);
    let here_ = here(&r);
    let id = r.fox_marvel(here_).expect("bubbles are a marvel");
    r.fox_scene(FoxScene::Gaze, id as i32);
    let mut snaps = 0;
    let mut last = 0;
    pass(&mut r, 9., |r| { if r.fox.plan.id != last { last = r.fox.plan.id; snaps += (r.fox.plan.act == FoxAct::Snap) as u32; } });
    assert!(snaps >= 2, "{snaps}");
    let g = good(LOLLIPOP.into()).unwrap();
    stand_her(&mut r, [6.6, -20.], 90.);
    let tick = r.tick;
    r.goods.bags.entry(1).or_default().hand = Some(Held { ware: Ware::new(g), id: 99, since: tick, busy: 0, born: tick, hold: tick + 1, from: 0 });
    let mut tilted = false;
    pass(&mut r, 1.5, |r| tilted |= r.fox.plan.act == FoxAct::Tilt);
    assert!(tilted);
}

#[test]
fn a_hunt_nearly_always_ends_with_the_leap() {
    let mut leaps = 0;
    let mut r = room(1);
    put(&mut r, 1, [-40., 20.], [0., 0.], false);
    for n in 0..20 {
        let at = [[-19., -34.], [16.5, -28.], [-19., -16.5], [2., -20.]][n % 4];
        let at = r.fox_ground().near(at, 3.).unwrap();
        stand_her(&mut r, at, 40. * n as f32);
        r.fox_scene(FoxScene::Mouse, 0);
        leaps += r.fox.steps.iter().any(|s| matches!(s, FoxStep::Leap(_))) as u32;
    }
    assert!(leaps >= 17, "{leaps} of 20");
}
