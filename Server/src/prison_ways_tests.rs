#[cfg(test)]
mod prison_ways_tests {
    use super::prison_escape_tests::*;
    use super::prison_tests::{HOST, evening, jail, run};
    use super::*;

    fn allow(r: &mut Room, way: Way) {
        r.jail.escape.ways.forced = Some(way);
        r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
        assert_eq!(r.jail.way(), Some(way));
    }
    fn stop(r: &mut Room) {
        r.quest_command(HOST, QuestCommand::JailEscape { on: false }).unwrap();
    }
    fn set(way: Way, guests: i32, who: &[i32], seconds: u32) -> Room {
        let mut r = evening(guests);
        allow(&mut r, way);
        for a in who {
            jail(&mut r, *a, seconds).unwrap();
        }
        run(&mut r, 0.2);
        r
    }
    /// Nothing of the ride is left on whoever stands somewhere again.
    fn sound(r: &Room, actor: i32, what: &str) {
        let p = &r.players[&actor];
        assert!(!r.jail.stows(actor), "{what}: still stowed");
        assert!(r.physics.colliders[p.collider].is_enabled(), "{what}: walks through walls");
        assert!(r.physics.bodies[p.body].is_dynamic(), "{what}: not on their own legs");
    }

    // ---- which way
    #[test]
    fn never_the_last_one_again_and_the_cart_only_for_two() {
        let mut seen = BTreeMap::new();
        for seed in 1..=60u64 {
            for (inside, last) in [(1, None), (1, Some(Way::Stone)), (1, Some(Way::Shelf)), (1, Some(Way::Cart)), (2, None), (2, Some(Way::Stone)), (2, Some(Way::Shelf)), (2, Some(Way::Cart))] {
                let mut r = evening(0);
                r.jail.work.seed = seed * 7919;
                r.jail.escape.ways.last = last;
                r.way_choose(inside);
                let way = r.jail.way().unwrap();
                assert!(Some(way) != last && (way != Way::Cart || inside > 1), "{way:?} after {last:?} with {inside}");
                *seen.entry((inside, Way::told(last), way as u8)).or_insert(0) += 1;
            }
        }
        eprintln!("(inside, last, way): {seen:?}");
        assert_eq!(seen.len(), 2 + 1 + 1 + 2 + 3 + 2 + 2 + 2, "every way that may come does come");
    }
    #[test]
    fn it_is_settled_once_people_sit_there_and_kept_over_evenings_and_restarts() {
        let mut r = evening(3);
        r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
        run(&mut r, 8.);
        assert_eq!(r.jail.way(), None, "nobody is there yet");
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 3.);
        jail(&mut r, 2, 600).unwrap();
        run(&mut r, 4.);
        assert_eq!(r.jail.way(), None, "somebody has only just come");
        run(&mut r, 2.);
        let first = r.jail.way().expect("settled");
        // Forbidden and allowed again it is the same.
        stop(&mut r);
        r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
        run(&mut r, 1.);
        assert_eq!(r.jail.way(), Some(first));
        let mut last = first;
        for _ in 0..8 {
            r.jail_release_all();
            assert_eq!((r.jail.way(), r.jail.escape.ways.last), (None, Some(last)));
            // A restart between two evenings.
            let saved: SavedMine = serde_json::from_str(&serde_json::to_string(&r.mine_saved()).unwrap()).unwrap();
            r.jail.escape.ways.last = None;
            r.mine_restore(Some(saved));
            r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
            for a in 1..=3 {
                jail(&mut r, a, 600).unwrap();
            }
            run(&mut r, 6.);
            let now = r.jail.way().expect("settled");
            assert_ne!(now, last);
            last = now;
        }
        // An older save knows nothing of it, and an older world reads a new one.
        let old: SavedMine = serde_json::from_str(r#"{"shelf":[[3,"a"]],"steps":2}"#).unwrap();
        assert_eq!(old.way, 0);
    }
    #[test]
    fn left_alone_with_the_cart_another_way_opens() {
        let mut r = evening(2);
        r.jail.escape.ways.last = Some(Way::Shelf);
        r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
        for a in 1..=2 {
            jail(&mut r, a, 600).unwrap();
        }
        run(&mut r, 0.2);
        r.jail.escape.ways.way = Some(Way::Cart);
        run(&mut r, 30.);
        assert_eq!(r.jail.way(), Some(Way::Cart));
        r.quest_command(HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        run(&mut r, 18.);
        assert_eq!(r.jail.way(), Some(Way::Cart));
        run(&mut r, 4.);
        assert_eq!(r.jail.way(), Some(Way::Stone), "neither the cart nor the last one");
    }
    #[test]
    fn he_points_at_the_one_and_plays_dead_for_the_cart() {
        for way in Way::ALL {
            let mut r = set(way, 2, &[1, 2], 600);
            let (mut pointed, mut slept) = (vec![], 0);
            for _ in 0..crate::ticks(90.) {
                r.step();
                let m = r.jail.work.mouse;
                if m.state == Mouse::Point && m.from == r.tick {
                    pointed.push(m.arg);
                    assert!(r.escape_unwatched());
                }
                slept += (m.state == Mouse::Sleep && m.from == r.tick && !pointed.is_empty()) as i32;
            }
            assert!(!pointed.is_empty() && pointed.iter().all(|a| *a == MOUSE_STONE + way as i32), "{way:?}: {pointed:?}");
            assert!(way != Way::Cart || slept as usize >= pointed.len() / 2, "{slept} of {pointed:?}");
        }
    }
    /// In the game (30 Dec) the tune came in the middle of the first sign, and he never played dead: the cart looked like another way.
    #[test]
    fn nothing_but_the_escape_takes_him_from_his_sign() {
        for way in Way::ALL {
            for what in ["nothing", "a tune", "a lump", "a word", "a scare"] {
                let mut r = set(way, 2, &[1, 2], 600);
                put(&mut r, 1, [4.1, 0.9, 0.1]);
                let mut waits = 0;
                while (r.jail.work.mouse.state, r.jail.work.mouse.arg, r.jail.work.mouse.from) != (Mouse::Point, MOUSE_STONE + way as i32, r.tick) {
                    r.step();
                    waits += 1;
                    assert!(waits < crate::ticks(90.), "{way:?}: no sign");
                }
                let from = r.tick;
                if what == "a tune" { r.jail.work.tune.again = from + span(3.6); }
                run(&mut r, 2.);
                let tick = r.tick;
                match what {
                    "a lump" => { r.jail.work.mouse_do(tick, Mouse::Clap, 3, 2.); r.jail.work.mouse_do(tick, Mouse::Point, 5, 3.); }
                    "a word" => { let _ = work(&mut r, 1, JailWork::Talk); }
                    "a scare" => r.escape_mouse(Mouse::Hide, 0, 3.),
                    _ => {}
                }
                let scared = what == "a scare";
                assert_eq!((r.jail.work.mouse.state, r.jail.work.mouse.from) == (Mouse::Point, from), !scared, "{way:?}, {what}");
                let (mut dead, mut knocked) = (0, 0);
                for _ in 0..crate::ticks(6.8) {
                    r.step();
                    let m = r.jail.work.mouse;
                    if dead == 0 && m.state == Mouse::Sleep && m.from == r.tick && m.from != r.jail.work.whim { dead = r.tick - from; }
                    if knocked == 0 && r.jail.work.tune.from > from { knocked = r.tick - from; }
                }
                let whole = span(MOUSE_SHOWS + if way == Way::Cart { MOUSE_MIMES } else { 0. });
                assert!(knocked == 0 || knocked >= whole || scared, "{way:?}, {what}: he knocks after {knocked} ticks");
                assert!(what != "a tune" || knocked > 0, "{way:?}: and then the tune comes");
                match (way, scared) {
                    (Way::Cart, false) => assert!((span(MOUSE_SHOWS)..=span(MOUSE_SHOWS) + 2).contains(&dead), "{what}: dead after {dead} ticks"),
                    (Way::Cart, true) => assert!(dead >= span(5.) && dead <= span(MOUSE_SHOWS + MOUSE_LATE), "scared: dead after {dead} ticks"),
                    _ => assert_eq!(dead, 0, "{way:?}, {what}: only the cart is shown like that"),
                }
            }
        }
    }
    #[test]
    fn the_other_two_give_nothing() {
        let mut r = set(Way::Shelf, 1, &[1], 600);
        asleep(&mut r);
        put(&mut r, 1, [-7.0, 0.9, -0.75]);
        assert_eq!(work(&mut r, 1, JailWork::Tug).unwrap_err(), "escape_off");
        let ([x, z], _) = rail_at(r.jail.work.cart.at(r.tick).0);
        put(&mut r, 1, [x, 0.9, z - 0.9]);
        assert_eq!(work(&mut r, 1, JailWork::Lie { on: true }).unwrap_err(), "escape_off");
        let mut r = set(Way::Stone, 1, &[1], 600);
        asleep(&mut r);
        put(&mut r, 1, [-7.0, 0.9, 4.2]);
        assert_eq!(work(&mut r, 1, JailWork::Latch).unwrap_err(), "escape_off");
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        put(&mut r, 1, [-7.0, 0.9, 4.2]);
        for k in [JailWork::Latch, JailWork::Lie { on: true }, JailWork::Tug] {
            assert_eq!(work(&mut r, 1, k).unwrap_err(), "escape_off");
        }
    }

    // ---- the shelf
    const BY_SHELF: [f32; 3] = [-7.45, 0.9, 3.45];
    fn latch(r: &mut Room, actor: i32) {
        asleep(r);
        put(r, actor, BY_SHELF);
        work(r, actor, JailWork::Latch).unwrap();
        run(r, 0.5);
    }
    /// All six nails, as fast as the world lets one; how long it took.
    fn pulls(r: &mut Room, actor: i32) -> f64 {
        let from = r.tick;
        for nail in 0..NAILS {
            while r.jail.escape.ways.nails[nail] > 0 {
                put(r, actor, BY_SHELF);
                work(r, actor, JailWork::Pull { nail, by: NAIL_MOST }).unwrap();
                run(r, NAIL_GAP + 0.02);
            }
        }
        (r.tick - from) as f64 / crate::ticks(1.) as f64
    }
    #[test]
    fn behind_the_shelf_one_walks_out_on_ones_own_legs() {
        let mut r = set(Way::Shelf, 1, &[1], 600);
        latch(&mut r, 1);
        assert!(r.jail.escape.ways.ajar.is_some());
        // Nailed up it is a wall.
        put(&mut r, 1, [-7.7, 0.9, 4.2]);
        crawl(&mut r, 1, [-1., 0.], 1.);
        assert!(local(&r, 1).x > -7.95, "{:?}", local(&r, 1));
        let took = pulls(&mut r, 1);
        eprintln!("six nails at the world's own pace: {took:.1} s");
        assert!(told(&r, "cleft") && r.jail.escape.cellar_open(r.tick));
        // From the room, round the free end of the shelf, through the bend, into the cellar: upright.
        put(&mut r, 1, [-6.6, 0.9, 3.2]);
        run(&mut r, 0.3);
        let (from, mut seq) = (r.tick, r.players[&1].last_seq);
        let mut way = vec![[-7.72f32, 3.75f32], [-7.74, 4.22], [-9.3, 4.25], [-9.32, 4.95], [-12., 4.6]];
        while let Some(to) = way.first().copied() {
            let at = local(&r, 1);
            let d = [to[0] - at.x, to[1] - at.z];
            if d[0].hypot(d[1]) < 0.07 || r.jail.escape.run.is_some() {
                way.remove(0);
                continue;
            }
            let l = d[0].hypot(d[1]);
            seq += 1;
            r.input(1, Input { seq, direction: [d[0] / l, d[1] / l], ..Default::default() }).unwrap();
            r.step();
            assert!(r.tick < from + span(20.), "stuck at {:?} on the way to {to:?}", local(&r, 1));
        }
        eprintln!("from the room into the cellar: {:.1} s", (r.tick - from) as f64 / crate::ticks(1.) as f64);
        assert!(!r.players[&1].crouched);
        // Nobody else is there: he need not wait long.
        for _ in 0..crate::ticks(5.) {
            if r.jail.escape.run.is_some() { break; }
            r.step();
        }
        assert!(r.jail.escape.runs(1));
        alive(&mut r, &[1], 2.5);
        let off = on_estate(&r, 1) - Vector::from_array(escape_plan().shelf.door);
        eprintln!("landed {off:?} from the cellar's doors");
        assert!(off.x > 1. && off.x < 7. && off.z.abs() < 3. && r.players[&1].grounded, "{off:?}");
        alive(&mut r, &[1], 59.);
        assert!(!r.is_jailed(1) && news(&r).iter().any(|n| n == "fled guest1"), "{:?}", news(&r));
        sound(&r, 1, "free");
    }
    #[test]
    fn a_nail_has_its_pace_and_a_screech_shuts_the_shelf() {
        let mut r = set(Way::Shelf, 2, &[1, 2], 600);
        put(&mut r, 1, BY_SHELF);
        assert_eq!(work(&mut r, 1, JailWork::Pull { nail: 0, by: 3 }).unwrap_err(), "not_so");
        latch(&mut r, 1);
        assert_eq!(work(&mut r, 1, JailWork::Latch).unwrap_err(), "not_so");
        for (nail, by, says) in [(6, 3, "invalid_place"), (0, 0, "invalid_place"), (0, NAIL_MOST + 1, "invalid_place")] {
            assert_eq!(work(&mut r, 1, JailWork::Pull { nail, by }).unwrap_err(), says);
        }
        work(&mut r, 1, JailWork::Pull { nail: 0, by: 6 }).unwrap();
        run(&mut r, 0.2);
        assert_eq!(work(&mut r, 1, JailWork::Pull { nail: 0, by: 6 }).unwrap_err(), "too_soon");
        run(&mut r, 0.5);
        work(&mut r, 1, JailWork::Pull { nail: 0, by: 6 }).unwrap();
        put(&mut r, 2, [-3., 0.9, 0.]);
        assert_eq!(work(&mut r, 2, JailWork::Pull { nail: 1, by: 6 }).unwrap_err(), "out_of_reach");
        assert_eq!(r.jail.escape.ways.nails[0], 8);
        // He slept; now he comes to where he can hear it best, and looks nowhere in particular.
        work(&mut r, 1, JailWork::Screech { nail: 0 }).unwrap();
        assert_eq!(r.jail.escape.ways.nails[0], 14, "half of what was out goes back");
        assert!(r.jail.work.guard.next == Some((Guard::Look, LISTENS)), "{:?}", r.jail.work.guard.state);
        run(&mut r, 0.1);
        assert!(r.jail.escape.ways.ajar.is_none(), "the shelf is to");
        assert_eq!(work(&mut r, 1, JailWork::Pull { nail: 0, by: 6 }).unwrap_err(), "boarded");
        put(&mut r, 1, [-4., 0.9, 2.]);
        run(&mut r, SHELF_HUSH);
        assert!(r.jail.escape.ways.ajar.is_some() && r.jail.escape.ways.latched, "and by itself ajar again");
    }
    #[test]
    fn he_sees_the_latch_turned_and_nothing_behind_the_shelf() {
        let mut r = set(Way::Shelf, 1, &[1], 600);
        put(&mut r, 1, BY_SHELF);
        r.jail.work.guard_do(r.tick, Guard::Look, 1);
        run(&mut r, 1.);
        work(&mut r, 1, JailWork::Latch).unwrap();
        assert!(!r.jail.escape.ways.latched && told(&r, "latch_seen") && r.jail.work.guard.state == Guard::Stamp);
        run(&mut r, ESCAPE_BOARD + 0.1);
        latch(&mut r, 1);
        r.jail.work.guard_do(r.tick, Guard::Look, 1);
        r.jail.work.guard.until = r.tick + span(99.);
        run(&mut r, 1.);
        put(&mut r, 1, BY_SHELF);
        work(&mut r, 1, JailWork::Pull { nail: 2, by: 6 }).unwrap();
        assert!(r.tick >= r.jail.escape.board && r.jail.escape.ways.nails[2] == 14);
    }
    #[test]
    fn twelve_out_of_one_cellar() {
        let who: Vec<i32> = (1..=12).collect();
        let mut r = set(Way::Shelf, 13, &who, 600);
        latch(&mut r, 1);
        pulls(&mut r, 1);
        for a in &who {
            put(&mut r, *a, [-11.0 - ((a - 1) % 4) as f32 * 0.6, 0.9, 3.4 + ((a - 1) / 4) as f32 * 0.8]);
        }
        run(&mut r, ESCAPE_GATHER);
        assert!(r.jail.escape.used, "all are in: nobody waits");
        assert_eq!(r.escape_runners(), who);
        let from = r.jail.escape.run.as_ref().unwrap().from;
        assert!(r.tick > from + span(1.));
        for a in &who {
            sound(&r, *a, "out");
            let off = on_estate(&r, *a) - Vector::from_array(escape_plan().shelf.door);
            assert!(!r.players[a].mine && off.x > -0.6 && off.length() < 20., "{a}: {off:?}");
        }
    }
    #[test]
    fn a_find_goes_on_its_shelf_whether_that_stands_open_or_not() {
        for open in [false, true] {
            let mut r = set(Way::Shelf, 1, &[1], 600);
            if open { latch(&mut r, 1); }
            r.jail.finds.shelf.insert(3, "x".into());
            let at = r.map.point(PRISON_AT) + Vector::new(-7.2, 1.2, 4.7);
            let lump = r.coal_take(FIND_SIZE, at, Vector::ZERO).unwrap();
            r.jail.finds.out.insert(lump, (5, "guest1".into(), r.tick));
            run(&mut r, 0.3);
            assert!(r.jail.finds.shelf.contains_key(&5) && r.jail.finds.shelf.contains_key(&3), "{open}");
        }
    }

    // ---- the cart
    fn by_cart(r: &mut Room, actor: i32) {
        let ([x, z], way) = rail_at(r.jail.work.cart.at(r.tick).0);
        put(r, actor, [x + way[1] * 0.95, 0.9, z - way[0] * 0.95]);
    }
    fn lie(r: &mut Room, actor: i32) {
        by_cart(r, actor);
        work(r, actor, JailWork::Lie { on: true }).unwrap();
        assert!(r.jail.stows(actor));
    }
    /// Under so many lumps, pushed to the end: up in the hoist.
    fn hoisted(r: &mut Room, who: i32, lumps: usize) {
        asleep(r);
        lie(r, who);
        r.jail.work.cart.load = vec![0; lumps];
        let (tick, end) = (r.tick, rail_length());
        r.jail.work.cart.set(tick, end - 0.001, Ride::Roll { v: 0., to: 2. });
        run(r, 0.2);
        assert!(matches!(r.jail.work.cart.ride, Ride::Hoist { over: 0 }), "{:?}", r.jail.work.cart.ride);
    }
    /// Until something is so, at most for so long; how long it took.
    fn until(r: &mut Room, most: f64, what: &str, is: impl Fn(&Room) -> bool) -> f64 {
        let from = r.tick;
        while !is(r) {
            r.step();
            assert!(r.tick < from + span(most), "never: {what}");
        }
        (r.tick - from) as f64 / crate::ticks(1.) as f64
    }
    #[test]
    fn two_go_by_the_cart_one_after_the_other() {
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        run(&mut r, 1.);
        hoisted(&mut r, 1, COVERS);
        // Whoever lies there hangs before his face until he has looked.
        let took = until(&mut r, 20., "he looks in", |r| r.cart_looked_into());
        assert!(local(&r, 1).distance(Vector::new(2.7, 1.47, -1.9)) < 0.05, "{:?}", local(&r, 1));
        let looked = until(&mut r, 6., "it tips on", |r| matches!(r.jail.work.cart.ride, Ride::Hoist { over } if over != 0));
        assert!(told(&r, "passes"));
        until(&mut r, 2., "away", |r| r.jail.escape.ways.rides.contains_key(&1));
        eprintln!("he comes in {took:.1} s and looks for {looked:.1} s more");
        assert!(r.jail.escape.ways.lies.is_none() && r.escape_crawls(1));
        // The empty cart waits at the hoist, and the other pulls the lever himself.
        until(&mut r, 4., "the cart is down", |r| matches!(r.jail.work.cart.ride, Ride::Roll { .. }));
        run(&mut r, 3.);
        assert!((r.jail.work.cart.at(r.tick).0 - rail_length()).abs() < 0.01, "it did not wait");
        // The guard is busy with the truck: even if he looks this way it is no matter now.
        looks_at(&mut r, 2);
        lie(&mut r, 2);
        run(&mut r, 0.5);
        assert!(r.jail.escape.alarm == 0 && matches!(r.jail.work.cart.ride, Ride::Roll { .. }), "not before he pulls");
        work(&mut r, 2, JailWork::Lever).unwrap();
        until(&mut r, 3., "the other away", |r| r.jail.escape.ways.rides.contains_key(&2));
        let waits = until(&mut r, 30., "the burst", |r| r.jail.escape.run.is_some());
        eprintln!("from the second leaving to the burst: {waits:.1} s");
        assert_eq!(r.escape_runners(), [1, 2]);
        alive(&mut r, &[1, 2], 4.);
        for a in [1, 2] {
            sound(&r, a, "out");
            let off = on_estate(&r, a) - Vector::from_array(escape_plan().cart.shed);
            eprintln!("{a} landed {off:?} from the mouth of the shed");
            assert!(off.z > 4. && off.z < 11. && off.x.abs() < 3.5 && off.y > 0.3, "{off:?}");
        }
        alive(&mut r, &[1, 2], 58.);
        assert!(!r.is_jailed(1) && !r.is_jailed(2), "{:?}", news(&r));
    }
    /// The time is up, and he lies in the empty cart with his hand not yet on the lever. (30 Dec, in the game: he was left behind, hoisted
    /// up after them, found, thrown out and sat a minute longer for an escape that was over.)
    #[test]
    fn whoever_lies_in_the_cart_when_the_time_is_up_goes_along() {
        let mut r = set(Way::Cart, 3, &[1, 2, 3], 600);
        run(&mut r, 1.);
        hoisted(&mut r, 1, COVERS);
        until(&mut r, 25., "the first", |r| r.jail.escape.ways.rides.contains_key(&1));
        until(&mut r, 4., "the cart is down", |r| matches!(r.jail.work.cart.ride, Ride::Roll { .. }));
        run(&mut r, 1.);
        let due = r.jail.escape.gather;
        while r.tick + span(0.3) < due {
            r.step();
        }
        lie(&mut r, 2);
        let took = until(&mut r, 5., "he goes without having pulled", |r| r.jail.escape.ways.rides.contains_key(&2));
        assert!(r.jail.escape.run.is_none() && !told(&r, "found"), "{took}");
        // The third is nowhere near it: he stays, and nothing is added to anybody.
        let rest = left(&r, 3);
        let more = until(&mut r, 40., "the burst", |r| r.jail.escape.run.is_some());
        eprintln!("he goes {took:.1} s after lying down at the last moment; to the burst {more:.1} s more");
        assert_eq!(r.escape_runners(), [1, 2]);
        run(&mut r, 5.);
        assert!(in_mine(&r, 3) && r.jail.escape.ways.lies.is_none() && !told(&r, "found"));
        assert!((rest - left(&r, 3) - more - 5.).abs() < 0.2, "{rest} {}", left(&r, 3));
    }
    /// `by` pushes the cart with `who` in it to the hoist on their own legs: how long it took, and how far he ever was from the cart.
    fn pushes(r: &mut Room, who: i32, by: i32) -> (f64, f32) {
        let (mut seq, from) = (r.players[&by].last_seq, r.tick);
        let mut along = 0f32;
        while !matches!(r.jail.work.cart.ride, Ride::Hoist { .. }) {
            let (s, _) = r.jail.work.cart.at(r.tick);
            let ([x, z], way) = rail_at(s);
            let at = local(r, by);
            let goal = [x - way[0] * 0.62, z - way[1] * 0.62];
            if r.tick == from { put(r, by, [x - way[0] * 1.0, 0.9, z - way[1] * 1.0]); }
            let d = [goal[0] - at.x + way[0] * 0.5, goal[1] - at.z + way[1] * 0.5];
            let l = d[0].hypot(d[1]).max(0.01);
            seq += 1;
            r.input(by, Input { seq, direction: [d[0] / l, d[1] / l], ..Default::default() }).unwrap();
            r.step();
            // He is where the cart is, all the way.
            let mine = local(r, who);
            let ([x, z], _) = rail_at(r.jail.work.cart.at(r.tick + 1).0);
            along = along.max((mine.x - x).hypot(mine.z - z));
            assert!(r.tick < from + span(30.), "stuck at {s}");
        }
        ((r.tick - from) as f64 / crate::ticks(1.) as f64, along)
    }
    #[test]
    fn pushed_by_a_friend_with_real_coal() {
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        asleep(&mut r);
        lie(&mut r, 1);
        // Coal thrown in from above.
        for _ in 0..COVERS {
            let ([x, z], _) = rail_at(r.jail.work.cart.at(r.tick).0);
            let at = r.map.point(PRISON_AT) + Vector::new(x, 1.3, z);
            let lump = r.coal_take(0.15, at, Vector::ZERO).unwrap();
            let tick = r.tick;
            r.jail.work.of.insert(lump, (0, tick));
            run(&mut r, 0.4);
        }
        assert_eq!(r.jail.work.cart.load.len(), COVERS);
        let (took, along) = pushes(&mut r, 1, 2);
        eprintln!("pushed there in {took:.1} s, never more than {along:.2} m from the cart");
        assert!(along < 0.15);
    }
    #[test]
    fn who_moves_speaks_or_is_not_covered_is_found() {
        for (what, lumps) in [("moves", COVERS), ("speaks", COVERS), ("bare", COVERS - 1)] {
            let mut r = set(Way::Cart, 2, &[1, 2], 600);
            hoisted(&mut r, 1, lumps);
            // On the way there one may still cough.
            work(&mut r, 1, JailWork::Stir).unwrap();
            assert!(r.jail.stows(1));
            if what == "bare" {
                until(&mut r, 20., what, |r| !r.jail.stows(1));
            } else {
                until(&mut r, 20., "he looks in", |r| r.cart_looked_into());
                run(&mut r, 0.5);
                assert!(r.jail.stows(1));
                if what == "speaks" {
                    work(&mut r, 1, JailWork::Stir).unwrap();
                } else {
                    let seq = r.players[&1].last_seq + 1;
                    r.input(1, Input { seq, direction: [1., 0.], ..Default::default() }).unwrap();
                    r.step();
                    r.step();
                }
            }
            sound(&r, 1, what);
            assert!(told(&r, "found") && r.jail.work.guard.state == Guard::Stamp, "{what}");
            run(&mut r, 1.5);
            assert!(in_mine(&r, 1), "{what}: {:?}", local(&r, 1));
            by_cart(&mut r, 2);
            assert_eq!(work(&mut r, 2, JailWork::Lie { on: true }).unwrap_err(), "boarded");
            run(&mut r, ESCAPE_BOARD + 3.);
            assert!(r.jail.work.cart.load.is_empty() && matches!(r.jail.work.cart.ride, Ride::Roll { .. } | Ride::Glide { .. }), "{what}: {:?}", r.jail.work.cart);
            lie(&mut r, 2);
        }
    }
    #[test]
    fn he_sees_legs_and_the_cart_has_room_for_one() {
        let mut r = set(Way::Cart, 3, &[1, 2, 3], 600);
        asleep(&mut r);
        lie(&mut r, 1);
        by_cart(&mut r, 2);
        assert_eq!(work(&mut r, 2, JailWork::Lie { on: true }).unwrap_err(), "cart_taken");
        assert_eq!(work(&mut r, 1, JailWork::Tally { at: [0., 0.] }).unwrap_err(), "in_the_cart");
        assert_eq!(work(&mut r, 1, JailWork::Lever).unwrap_err(), "not_so");
        // Under coal he may look as long as he likes; without it not.
        r.jail.work.cart.load = vec![0; COVERS];
        r.jail.work.guard_do(r.tick, Guard::Look, 1);
        run(&mut r, 2.);
        assert!(r.jail.stows(1));
        r.jail.work.cart.load.clear();
        r.jail.work.guard_do(r.tick, Guard::Look, 1);
        run(&mut r, 1.2);
        assert!(!r.jail.stows(1) && told(&r, "found"));
        // (Thrown out he gets up again with the next step he takes.)
        crawl(&mut r, 1, [0., -1.], 1.);
        run(&mut r, ESCAPE_BOARD);
        // And out again by one's own will.
        asleep(&mut r);
        lie(&mut r, 1);
        work(&mut r, 1, JailWork::Lie { on: false }).unwrap();
        sound(&r, 1, "climbed out");
        run(&mut r, 0.5);
        assert!(in_mine(&r, 1) && r.players[&1].grounded);
    }
    #[test]
    fn twelve_by_the_cart_as_many_as_are_quick_enough() {
        let who: Vec<i32> = (1..=12).collect();
        let mut r = set(Way::Cart, 13, &who, 600);
        hoisted(&mut r, 1, COVERS);
        until(&mut r, 25., "the first", |r| r.jail.escape.ways.rides.contains_key(&1));
        let from = r.tick;
        for a in 2..=12 {
            until(&mut r, 5., "the cart is down", |r| matches!(r.jail.work.cart.ride, Ride::Roll { .. }));
            // Somebody needs a moment to get in.
            run(&mut r, 1.);
            if r.jail.escape.used { break; }
            lie(&mut r, a);
            work(&mut r, a, JailWork::Lever).unwrap();
            until(&mut r, 3., "away", |r| r.jail.escape.ways.rides.contains_key(&a));
        }
        let state = r.snapshot()["jail"].to_string();
        eprintln!("{} of twelve in the dark after {:.0} s; the mine's part of the state: {} bytes", r.jail.escape.ways.rides.len(), (r.tick - from) as f64 / crate::ticks(1.) as f64, state.len());
        until(&mut r, 90., "the burst", |r| r.jail.escape.run.is_some());
        let gone = r.escape_runners();
        assert!(gone.len() >= 11, "{gone:?}");
        alive(&mut r, &who, 5.);
        for a in &gone {
            sound(&r, *a, "out");
            let off = on_estate(&r, *a) - Vector::from_array(escape_plan().cart.shed);
            assert!(!r.players[a].mine && off.z > 0. && off.length() < 16. && off.y > 0., "{a}: {off:?}");
        }
        for a in who.iter().filter(|a| !gone.contains(a)) {
            assert!(in_mine(&r, *a));
        }
    }

    /// The same moments as in ci/prison-tests, where the mod works them out for itself.
    #[test]
    fn the_ride_is_where_the_game_draws_it() {
        for (t, nth, at) in [(0.2, 0, [2.7, 1.093, -2.95]), (0.6, 0, [2.7, 0.723, -3.622]), (3., 0, [4.373, 0.62, -5.05]), (5., 0, [-14.39, -11.38, 0.]), (7.5, 3, [7.896, -11.38, 0.]), (12., 11, [8.35, -11.38, 0.])] {
            assert!(ride_at(t, nth).distance(Vector::from_array(at)) < 0.01, "{t} {nth}: {:?}", ride_at(t, nth));
        }
        assert!((ride_at(ride_lasts(0) - 0.001, 0) - ride_at(ride_lasts(0) + 1., 0)).length() < 0.02);
    }

    // ---- every time he notices he is stricter
    /// How often he stamps in the next twelve seconds, and whether he looks round the mine after it.
    fn anger(r: &mut Room) -> (u32, bool) {
        let (mut stamps, mut round, mut last) = (0, false, 0);
        for _ in 0..crate::ticks(14.) {
            let g = r.jail.work.guard;
            if g.state == Guard::Stamp && g.from != last {
                (stamps, last) = (stamps + 1, g.from);
            }
            round |= g.state == Guard::Look && g.target == LOOKS_ROUND && stamps > 0;
            r.step();
        }
        (stamps, round)
    }
    fn looks_at(r: &mut Room, actor: i32) {
        let tick = r.tick;
        r.jail.work.acts.clear();
        r.jail.work.guard_do(tick, Guard::Look, actor);
        r.jail.work.guard.until = tick + span(99.);
        run(r, 1.);
    }
    #[test]
    fn twice_is_stricter_and_three_times_is_as_strict_as_he_gets() {
        for (halves, level) in [(0, 0), (1, 0), (2, 0), (3, 0), (4, 1), (5, 1), (6, 2), (7, 2), (40, 2)] {
            let e = Escape { alarm: halves, ..Default::default() };
            assert_eq!(e.level(), level, "{halves}");
        }
        // At the stone.
        let mut r = set(Way::Stone, 1, &[1], 600);
        put(&mut r, 1, [-7.0, 0.9, -0.75]);
        asleep(&mut r);
        work(&mut r, 1, JailWork::Tug).unwrap();
        let mut until = r.jail.inside[&1].until;
        for (pause, stamps, round, more) in [(20., 1, false, 60.), (40., 2, false, 120.), (60., 3, true, 180.), (60., 3, true, 180.)] {
            until += span(more);
            looks_at(&mut r, 1);
            put(&mut r, 1, [-7.0, 0.9, -0.75]);
            work(&mut r, 1, JailWork::Tug).unwrap();
            assert_eq!(r.jail.escape.board, r.tick + span(pause));
            assert_eq!(anger(&mut r), (stamps, round), "after {pause} s");
            assert_eq!((r.jail.escape.tugs, r.jail.inside[&1].until), (1, until), "nothing done is lost, and he sits {more} s longer");
            run(&mut r, pause);
            assert!(r.tick >= r.jail.escape.board);
        }
    }
    #[test]
    fn a_screech_is_half_an_alarm() {
        let mut r = set(Way::Shelf, 1, &[1], 1800);
        // Seen at the crown: a whole one.
        looks_at(&mut r, 1);
        put(&mut r, 1, BY_SHELF);
        work(&mut r, 1, JailWork::Latch).unwrap();
        assert_eq!((r.jail.escape.alarm, r.jail.escape.board), (2, r.tick + span(20.)));
        run(&mut r, 20.1);
        latch(&mut r, 1);
        r.jail.escape.alarm = 0;
        let until_end = r.jail.inside[&1].until;
        for (k, hush, stamps, round) in [(1, 10., 0, false), (2, 10., 0, false), (3, 10., 0, false), (4, 20., 2, false), (5, 20., 2, false), (6, 30., 3, true), (7, 30., 3, true)] {
            asleep(&mut r);
            put(&mut r, 1, BY_SHELF);
            work(&mut r, 1, JailWork::Screech { nail: 0 }).unwrap();
            assert_eq!((r.jail.escape.alarm, r.jail.escape.board), (k, r.tick + span(hush)), "screech {k}");
            put(&mut r, 1, [-4., 0.9, 2.]);
            // He comes to listen first.
            run(&mut r, 1.);
            assert!(r.jail.work.guard.target == LISTENS, "{k}: {:?}", r.jail.work.guard.state);
            until(&mut r, 12., "he has listened", |r| r.jail.work.guard.target != LISTENS);
            assert_eq!(anger(&mut r), (stamps, round), "screech {k}");
            run(&mut r, hush);
            assert!(r.jail.escape.ways.latched && r.jail.escape.ways.ajar.is_some());
        }
        assert_eq!(r.jail.inside[&1].until, until_end, "he has seen nobody: nobody sits longer for it");
    }
    #[test]
    fn only_whom_he_catches_in_the_act_sits_longer() {
        // At the crown.
        for (halves, more) in [(0, 60.), (2, 120.), (4, 180.), (9, 180.)] {
            let mut r = set(Way::Shelf, 2, &[1, 2], 600);
            r.jail.escape.alarm = halves;
            let ends = [1, 2].map(|a| r.jail.inside[&a].until);
            looks_at(&mut r, 1);
            put(&mut r, 1, BY_SHELF);
            work(&mut r, 1, JailWork::Latch).unwrap();
            assert_eq!([1, 2].map(|a| r.jail.inside[&a].until), [ends[0] + span(more), ends[1]], "{halves}");
            assert_eq!(r.snapshot()["jail"]["inside"]["1"][0], json!(ends[0] + span(more)));
        }
        // In the cart: he who lies there, not he who pushed; and whoever is freed is free.
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        let ends = [1, 2].map(|a| r.jail.inside[&a].until);
        hoisted(&mut r, 1, COVERS - 1);
        until(&mut r, 20., "found", |r| !r.jail.stows(1));
        assert_eq!([1, 2].map(|a| r.jail.inside[&a].until), [ends[0] + span(60.), ends[1]]);
        // Work takes off what it always did: at most half of what the host had set.
        for _ in 0..40 { r.jail_cut(30); }
        assert_eq!([1, 2].map(|a| r.jail.inside[&a].until), [ends[0] + span(60.) - span(300.), ends[1] - span(300.)]);
        r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        assert!(!r.is_jailed(1));
        // In the last seconds: the bell rings again when it is time.
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        r.jail.inside.get_mut(&1).unwrap().until = r.tick + span(3.);
        run(&mut r, 0.1);
        assert!(r.jail.inside[&1].rung);
        r.escape_noticed(ALARM_SEEN, 1, ESCAPE_BOARD);
        assert!(!r.jail.inside[&1].rung && left(&r, 1) > 62.);
    }
    /// Caught out there, or gone by one's own will, costs three minutes; a bad line, a restart and what a host does cost nothing.
    #[test]
    fn what_the_yard_costs() {
        for seconds in [600, 1800] {
            let mine = |r: &Room| r.jail.escape.run.as_ref().unwrap().who[&1].left as f64 / crate::ticks(1.) as f64;
            let costs = |rest: f64| (rest + 180.).min(1800.);
            let ready = || {
                let mut r = out(2, &[1], seconds);
                r.players.get_mut(&1).unwrap().back = secret(1);
                alive(&mut r, &[1, 2], 7.);
                let rest = mine(&r);
                (r, rest)
            };
            let again = |r: &mut Room| {
                run(r, 20.);
                r.join_back(1, "guest1".into(), Some(secret(101)), Some(secret(1))).unwrap();
                assert!(r.is_jailed(1) && r.players[&1].mine);
                left(r, 1)
            };
            // A touch.
            let (mut r, rest) = ready();
            r.escape_catch(1, 2);
            until(&mut r, 3., "back in the mine", |r| r.players[&1].mine);
            assert!((left(&r, 1) - costs(rest)).abs() < 0.1, "caught: {} after {rest}", left(&r, 1));
            assert_eq!(r.snapshot()["jail"]["escape"]["adds"], json!(180));
            // By the menu.
            let (mut r, rest) = ready();
            r.leave(1).unwrap();
            let now = again(&mut r);
            assert!((now - costs(rest)).abs() < 0.1, "left: {now} after {rest}");
            // The line is gone.
            let (mut r, rest) = ready();
            r.leave_lost(1).unwrap();
            let now = again(&mut r);
            assert!((now - rest).abs() < 0.1, "lost: {now} after {rest}");
            // The line is gone, but the hand was on his shoulder already.
            let (mut r, rest) = ready();
            r.escape_catch(1, 2);
            r.leave_lost(1).unwrap();
            let now = again(&mut r);
            assert!((now - costs(rest)).abs() < 0.1, "touched and lost: {now} after {rest}");
            // A host has sent him away from the evening.
            let (mut r, rest) = ready();
            r.players.get_mut(&1).unwrap().removed = true;
            r.leave(1).unwrap();
            let now = again(&mut r);
            assert!((now - rest).abs() < 0.1, "sent away: {now} after {rest}");
            // A host stops it; nothing more comes from his game when the minute is over.
            let (mut r, rest) = ready();
            stop(&mut r);
            assert!((left(&r, 1) - rest).abs() < 0.1, "stopped: {} after {rest}", left(&r, 1));
            let (mut r, rest) = ready();
            until(&mut r, 60., "the minute is over", |r| r.jail.escape.run.is_none());
            assert!(r.is_jailed(1) && (left(&r, 1) - rest).abs() < 0.1, "silent: {} after {rest}", left(&r, 1));
            // The server starts anew.
            let (r, rest) = ready();
            let mut n = evening(0);
            n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
            n.join(1, "guest1".into()).unwrap();
            assert!(n.is_jailed(1) && (left(&n, 1) - rest).abs() < 0.1, "restart: {} after {rest}", left(&n, 1));
        }
    }
    #[test]
    fn never_more_than_half_an_hour_and_never_lost_for_it() {
        for before in [0., 7.] {
            let mut r = set(Way::Stone, 1, &[1], 1800);
            r.players.get_mut(&1).unwrap().back = secret(1);
            run(&mut r, before);
            r.jail.escape.alarm = 6;
            r.escape_noticed(ALARM_SEEN, 1, ESCAPE_BOARD);
            assert_eq!(r.jail.inside[&1].until, r.tick + longest_sentence(), "to the brim and not over it");
            // A restart in this very moment.
            let mut n = evening(0);
            n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
            n.lost_load(serde_json::from_value(serde_json::to_value(r.lost_saved()).unwrap()).unwrap());
            n.join_back(1, "guest1".into(), Some(secret(101)), Some(secret(1))).unwrap();
            assert!(n.is_jailed(1) && (left(&n, 1) - 1800.).abs() < 1., "after a restart: {}", left(&n, 1));
            // Lost, and back after a while.
            r.leave_lost(1).unwrap();
            run(&mut r, 40.);
            r.join_back(1, "guest1".into(), Some(secret(102)), Some(secret(1))).unwrap();
            assert!(r.is_jailed(1) && (left(&r, 1) - 1800.).abs() < 1., "after a lost connection: {}", left(&r, 1));
        }
    }
    #[test]
    fn he_looks_longer_into_the_cart_and_wants_more_coal() {
        for (halves, lumps, looks) in [(0, 4, 3.3), (4, 5, 5.), (6, 6, 6.6)] {
            let mut r = set(Way::Cart, 2, &[1, 2], 600);
            r.jail.escape.alarm = halves;
            hoisted(&mut r, 1, lumps);
            until(&mut r, 20., "he looks in", |r| r.cart_looked_into());
            let from = r.jail.work.guard.from;
            until(&mut r, 12., "it tips on", |r| matches!(r.jail.work.cart.ride, Ride::Hoist { over } if over != 0));
            assert!(r.jail.stows(1), "{halves}: covered by {lumps}");
            assert!(((r.tick - from) as f64 / crate::ticks(1.) as f64 - looks).abs() < 0.1, "{halves}: {} ticks", r.tick - from);
            // One lump less, and he is found.
            let mut r = set(Way::Cart, 2, &[1, 2], 600);
            r.jail.escape.alarm = halves;
            hoisted(&mut r, 1, lumps - 1);
            until(&mut r, 20., "found", |r| !r.jail.stows(1));
            assert_eq!(r.jail.escape.alarm, halves + 2);
        }
    }
    #[test]
    fn nothing_else_makes_him_stricter() {
        let mut r = set(Way::Shelf, 3, &[1, 2], 600);
        r.quest_command(3, QuestCommand::JailVisit { actor: 1 }).unwrap();
        run(&mut r, 1.);
        let _ = work(&mut r, 3, JailWork::Call);
        put(&mut r, 1, [-2.4, 0.9, -3.6]);
        work(&mut r, 1, JailWork::Shake).unwrap();
        run(&mut r, 1.);
        work(&mut r, 1, JailWork::Rattle).unwrap();
        put(&mut r, 2, [4.5, 0.9, 2.6]);
        work(&mut r, 2, JailWork::Pipe { pipe: 1 }).unwrap();
        run(&mut r, 60.);
        assert_eq!((r.jail.escape.alarm, r.jail.work.acts.len()), (0, 0));
    }
    /// Never a way that cannot be gone any more. Alone at the stone, by the same careful hands as in prison_escape_tests.rs.
    #[test]
    fn alone_past_the_strictest_guard_by_the_stone() {
        let (mut took, mut boards) = (vec![], 0);
        for seed in 1..=12u64 {
            let mut r = evening(1);
            r.quest.coin_seed = seed * 7919;
            allow(&mut r, Way::Stone);
            jail(&mut r, 1, 600).unwrap();
            r.jail.escape.alarm = 6;
            let (from, mut unseen) = (r.tick, 0);
            while !r.jail.escape.open(r.tick) {
                r.step();
                assert!(r.tick < from + span(590.), "{seed}: not within the sentence, {:?}", r.jail.escape.earth);
                put(&mut r, 1, [-7.0, 0.9, -0.75]);
                unseen = if r.escape_faces(1) { 0 } else { unseen + 1 };
                if unseen > span(0.35) && r.tick >= r.jail.escape.board && r.jail.escape.did.get(&1).is_none_or(|t| r.tick >= t + span(1.2)) {
                    let k = if r.jail.escape.tugs < ESCAPE_TUGS { JailWork::Tug } else { JailWork::Scoop { full: true, at: [0., 0.] } };
                    work(&mut r, 1, k).unwrap();
                    boards += (r.jail.escape.board > r.tick) as i32;
                }
            }
            took.push((r.tick - from) as f64 / crate::ticks(1.) as f64);
        }
        took.sort_by(f64::total_cmp);
        eprintln!("the stone alone, he as strict as he gets: {took:.0?} s, boarded {boards} times in 12");
    }
    #[test]
    fn alone_past_the_strictest_guard_by_the_shelf() {
        let mut took = vec![];
        for seed in 1..=8u64 {
            let mut r = evening(1);
            r.quest.coin_seed = seed * 7919;
            allow(&mut r, Way::Shelf);
            jail(&mut r, 1, 600).unwrap();
            r.jail.escape.alarm = 6;
            let (from, mut unseen) = (r.tick, 0);
            while !r.jail.escape.ways.latched {
                r.step();
                assert!(r.tick < from + span(120.), "{seed}: never a moment for the crown");
                put(&mut r, 1, BY_SHELF);
                unseen = if r.escape_faces(1) { 0 } else { unseen + 1 };
                if unseen > span(0.35) {
                    work(&mut r, 1, JailWork::Latch).unwrap();
                }
            }
            run(&mut r, 0.5);
            // (A hand needs about four times as long for the nails as the world asks for.)
            let nails = 4. * pulls(&mut r, 1);
            put(&mut r, 1, [-12., 0.9, 4.]);
            until(&mut r, 20., "the doors", |r| r.jail.escape.runs(1));
            took.push(((r.tick - from) as f64 / crate::ticks(1.) as f64 + nails * 0.75).round());
            alive(&mut r, &[1], 62.);
            assert!(!r.is_jailed(1), "{seed}: {:?}", news(&r));
        }
        eprintln!("the shelf alone, he as strict as he gets, with a hand's own time: {took:?} s");
        assert!(took.iter().all(|t| *t < 200.), "{took:?}");
    }
    #[test]
    fn two_past_the_strictest_guard_by_the_cart() {
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        r.jail.escape.alarm = 6;
        let from = r.tick;
        // They fill it first, and he creeps under it: six lumps.
        while r.jail.work.cart.load.len() < 6 {
            let ([x, z], _) = rail_at(r.jail.work.cart.at(r.tick).0);
            let at = r.map.point(PRISON_AT) + Vector::new(x, 1.3, z);
            let lump = r.coal_take(0.15, at, Vector::ZERO).unwrap();
            let tick = r.tick;
            r.jail.work.of.insert(lump, (0, tick));
            run(&mut r, 5.);
            assert!(r.tick < from + span(60.));
        }
        until(&mut r, 60., "he looks elsewhere", |r| !r.escape_faces(1));
        lie(&mut r, 1);
        pushes(&mut r, 1, 2);
        until(&mut r, 30., "through under his nose", |r| r.jail.escape.ways.rides.contains_key(&1));
        until(&mut r, 5., "the cart is down", |r| matches!(r.jail.work.cart.ride, Ride::Roll { .. }));
        lie(&mut r, 2);
        work(&mut r, 2, JailWork::Lever).unwrap();
        until(&mut r, 40., "the burst", |r| r.jail.escape.run.is_some());
        eprintln!("the cart for two, he as strict as he gets: {:.0} s", (r.tick - from) as f64 / crate::ticks(1.) as f64);
        assert_eq!(r.jail.escape.alarm, 0, "it is over");
        alive(&mut r, &[1, 2], 66.);
        assert!(!r.is_jailed(1) && !r.is_jailed(2), "{:?}", news(&r));
    }
    #[test]
    fn he_remembers_until_the_end_of_the_evening() {
        let mut r = set(Way::Cart, 2, &[1, 2], 600);
        r.jail.escape.alarm = 5;
        r.players.get_mut(&1).unwrap().back = secret(1);
        // The one he has it from goes and comes back; the host forbids it and allows it again.
        r.leave_lost(1).unwrap();
        run(&mut r, 40.);
        r.join_back(1, "guest1".into(), Some(secret(101)), Some(secret(1))).unwrap();
        stop(&mut r);
        allow(&mut r, Way::Cart);
        run(&mut r, 0.1);
        assert_eq!((r.jail.escape.alarm, r.jail.work.stern), (5, 1));
        assert_eq!(r.snapshot()["jail"]["escape"]["alarm"], json!(1));
        // The server starts anew, with nobody in prison any more.
        for a in [1, 2] {
            r.quest_command(HOST, QuestCommand::JailFree { actor: a }).unwrap();
        }
        let saved = serde_json::to_value(r.jail_saved()).unwrap();
        assert!(!r.jail_saved().is_empty());
        let load = |v: Value| {
            let mut n = evening(1);
            n.jail_load(serde_json::from_value(v).unwrap());
            n.jail.escape.alarm
        };
        assert_eq!(load(saved.clone()), 5);
        // The next evening; and a save of a world that knows nothing of it.
        let mut old = saved.clone();
        old["at"] = json!(saved["at"].as_u64().unwrap() - JAIL_KEPT - 60);
        assert_eq!(load(old), 0);
        let mut plain = saved;
        plain.as_object_mut().unwrap().remove("alarm");
        assert_eq!(load(plain), 0);
        r.jail_release_all();
        assert!(r.jail.escape.alarm == 0 && r.jail_saved().is_empty());
        // And somebody has got out.
        let mut r = set(Way::Shelf, 1, &[1], 600);
        latch(&mut r, 1);
        r.jail.escape.alarm = 6;
        pulls(&mut r, 1);
        put(&mut r, 1, [-12., 0.9, 4.]);
        until(&mut r, 20., "the doors", |r| r.jail.escape.runs(1));
        assert_eq!(r.jail.escape.alarm, 0);
    }

    // ---- when something comes between
    /// Somebody at every stage of both ways, by name; 2 always sits in the mine.
    fn stages() -> Vec<(&'static str, Room)> {
        let cart = || set(Way::Cart, 3, &[1, 2], 600);
        let ridden = |t: f64| {
            let mut r = cart();
            hoisted(&mut r, 1, COVERS);
            until(&mut r, 25., "away", |r| r.jail.escape.ways.rides.contains_key(&1));
            run(&mut r, t);
            r
        };
        let mut all = vec![];
        let mut r = cart();
        asleep(&mut r);
        lie(&mut r, 1);
        run(&mut r, 0.3);
        all.push(("lying", r));
        let mut r = cart();
        hoisted(&mut r, 1, COVERS);
        until(&mut r, 20., "he looks in", |r| r.cart_looked_into());
        all.push(("looked at", r));
        for (name, t) in [("falling", 0.3), ("on the truck", 2.5), ("in the dark", 6.), ("before the doors", 14.)] {
            all.push((name, ridden(t)));
        }
        for (name, t) in [("doors about to go", 0.2), ("rolling out", 1.1)] {
            let mut r = ridden(5.);
            until(&mut r, 60., "the burst", |r| r.jail.escape.run.is_some());
            run(&mut r, t);
            all.push((name, r));
        }
        let mut r = set(Way::Shelf, 3, &[1, 2], 600);
        latch(&mut r, 1);
        pulls(&mut r, 1);
        put(&mut r, 1, [-9.3, 0.9, 4.6]);
        run(&mut r, 0.2);
        all.push(("in the cleft", r));
        let mut r = set(Way::Shelf, 3, &[1, 2], 600);
        latch(&mut r, 1);
        pulls(&mut r, 1);
        put(&mut r, 1, [-12., 0.9, 4.]);
        run(&mut r, 2.);
        assert!(r.jail.escape.gather != 0);
        all.push(("in the cellar", r));
        all
    }
    #[test]
    fn a_host_stops_it_at_any_moment() {
        for (name, mut r) in stages() {
            let was = left(&r, 1);
            stop(&mut r);
            run(&mut r, 1.);
            sound(&r, 1, name);
            assert!(in_mine(&r, 1), "{name}: {:?}", local(&r, 1));
            assert!(r.jail.escape.run.is_none() && r.jail.escape.gather == 0 && r.jail.escape.ways.rides.is_empty(), "{name}");
            assert!(left(&r, 1) <= was && left(&r, 1) > 400., "{name}: {}", left(&r, 1));
            // The mine goes on: the cart comes home and can be filled again.
            run(&mut r, 12.);
            assert!(matches!(r.jail.work.cart.ride, Ride::Roll { .. } | Ride::Glide { .. }), "{name}: {:?}", r.jail.work.cart.ride);
        }
    }
    #[test]
    fn a_reset_and_a_host_who_frees_let_everybody_go() {
        for reset in [true, false] {
            for (name, mut r) in stages() {
                if reset {
                    r.jail_release_all();
                } else if r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).is_err() {
                    panic!("{name}: not freed");
                }
                run(&mut r, 1.);
                sound(&r, 1, name);
                let at = on_estate(&r, 1);
                assert!(!r.is_jailed(1) && !r.players[&1].mine && at.x.abs() < 9. && at.z.abs() < 9. && at.y > 0.3, "{name}: {at:?}");
                if reset {
                    assert!(!r.jail.escape.allowed && r.jail.way().is_none() && r.jail.escape.ways.nails == [NAIL_DEEP; NAILS], "{name}");
                    run(&mut r, 0.2);
                    assert!(r.jail.escape.ways.yard.iter().all(|y| y.is_empty()) && r.jail.escape.ways.ajar.is_none(), "{name}");
                } else {
                    assert!(in_mine(&r, 2), "{name}: the other one");
                }
                run(&mut r, 15.);
                assert!(!matches!(r.jail.work.cart.ride, Ride::Hoist { .. }), "{name}: the hoist hangs");
            }
        }
    }
    #[test]
    fn leaving_the_game_empties_the_place_and_keeps_the_sentence() {
        for (name, mut r) in stages() {
            let was = left(&r, 1).min(600.);
            // (By the menu in the minute outside: as if caught.)
            let more = if r.jail.escape.runs(1) { CAUGHT_YARD } else { 0. };
            r.leave(1).unwrap();
            run(&mut r, 20.);
            assert!(r.jail.escape.ways.lies.is_none() && !r.jail.escape.ways.rides.contains_key(&1) && !r.jail.escape.runs(1), "{name}");
            assert!(!matches!(r.jail.work.cart.ride, Ride::Hoist { .. }), "{name}: the hoist hangs");
            r.join(1, "guest1".into()).unwrap();
            run(&mut r, 1.);
            sound(&r, 1, name);
            assert!(in_mine(&r, 1), "{name}: {:?}", local(&r, 1));
            assert!((left(&r, 1) - was - more).abs() < 62., "{name}: {} of {was}", left(&r, 1));
        }
    }
    #[test]
    fn a_crash_and_back_under_the_same_name() {
        for (name, mut r) in stages() {
            // Nothing more comes over the old connection; a new one of that name is there.
            r.join(9, "guest1".into()).unwrap();
            for _ in 0..crate::ticks(6.) {
                let seq = r.players[&9].last_seq + 1;
                r.input(9, Input { seq, ..Default::default() }).unwrap();
                r.step();
            }
            assert!(r.is_jailed(9), "{name}: the newcomer sits");
            r.leave(1).unwrap();
            run(&mut r, 20.);
            assert!(r.jail.escape.ways.lies.is_none() && !r.jail.escape.ways.rides.contains_key(&1), "{name}");
            assert!(!matches!(r.jail.work.cart.ride, Ride::Hoist { .. }), "{name}: the hoist hangs");
            sound(&r, 9, name);
        }
    }
    fn secret(n: u32) -> String {
        format!("{n:032x}")
    }
    /// Half a minute the body stands where it was (the adapter's part): whoever is back by then goes on from there.
    #[test]
    fn back_within_half_a_minute_he_goes_on_where_he_was() {
        for (name, mut r) in stages() {
            let outside = r.jail.escape.runs(1);
            // Only the other one's game is still heard.
            alive(&mut r, &[2], 25.);
            assert!(r.is_jailed(1), "{name}: he still sits");
            if name == "lying" {
                sound(&r, 1, name);
                assert!(in_mine(&r, 1), "{name}: beside the cart, {:?}", local(&r, 1));
                by_cart(&mut r, 2);
                work(&mut r, 2, JailWork::Lie { on: true }).unwrap();
                assert!(r.jail.escape.ways.lying(2), "{name}: the cart is free again");
            } else if name != "in the cleft" {
                assert!(outside || r.jail.escape.runs(1) || r.jail.stows(1), "{name}: along with the rest of the way, {:?}", local(&r, 1));
            }
            // He is heard again, and the minute is his as anybody's.
            alive(&mut r, &[1, 2], 1.);
            if r.jail.escape.runs(1) {
                alive(&mut r, &[1, 2], 62.);
                assert!(!r.is_jailed(1), "{name}: {:?}", news(&r));
                sound(&r, 1, name);
            }
        }
    }
    #[test]
    fn lost_for_longer_he_comes_back_to_the_mine_and_the_way_stays_as_it_was() {
        for (name, mut r) in stages() {
            r.players.get_mut(&1).unwrap().back = secret(1);
            let (way, nails, gone) = (r.jail.way(), r.jail.escape.ways.nails, r.jail.escape.run.is_some());
            let was = r.jail.escape.run.as_ref().and_then(|e| e.who.get(&1)).map_or(left(&r, 1), |e| e.left as f64 / crate::ticks(1.) as f64);
            r.leave_lost(1).unwrap();
            assert!(!r.jail.stows(1) && r.jail.escape.ways.lies.is_none(), "{name}: his place is empty at once");
            alive(&mut r, &[2], 40.);
            assert!(r.join_back(1, "guest1".into(), Some(secret(101)), Some(secret(1))).unwrap(), "{name}: the same person");
            alive(&mut r, &[1, 2], 1.);
            sound(&r, 1, name);
            assert!(in_mine(&r, 1), "{name}: {:?}", local(&r, 1));
            assert!((left(&r, 1) - was).abs() < 1.5, "{name}: {} of {was}", left(&r, 1));
            // What was done for the way is done, and it has not been used up by him alone.
            assert!(r.jail.way() == way && r.jail.escape.ways.nails == nails && r.jail.escape.used == gone, "{name}");
            assert!(gone || way != Some(Way::Shelf) || r.jail.escape.cellar_open(r.tick), "{name}: the cleft");
            if !gone && way == Some(Way::Cart) {
                until(&mut r, 20., "the cart is at rest", |r| { let c = &r.jail.work.cart; matches!(c.ride, Ride::Roll { .. }) && c.at(r.tick).1.abs() < 0.05 });
                asleep(&mut r);
                lie(&mut r, 1);
            }
        }
    }
    #[test]
    fn a_restart_adds_nothing_and_frees_nobody_even_from_half_an_hour() {
        for (name, mut r) in stages() {
            r.players.get_mut(&1).unwrap().back = secret(1);
            // The longest there is, and hardly any of it served.
            let long = crate::ticks(1800.) as u64;
            let tick = r.tick;
            if let Some(e) = r.jail.escape.run.as_mut() {
                e.who.get_mut(&1).unwrap().left = long;
                let until = e.until;
                *r.jail.inside.get_mut(&1).unwrap() = Sentence { until: until + long, total: long, cut: 0, rung: false, own: false };
            } else {
                *r.jail.inside.get_mut(&1).unwrap() = Sentence { until: tick + long, total: long, cut: 0, rung: false, own: false };
            }
            let mut n = evening(0);
            n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
            n.lost_load(serde_json::from_value(serde_json::to_value(r.lost_saved()).unwrap()).unwrap());
            n.mine_restore(Some(serde_json::from_value(serde_json::to_value(r.mine_saved()).unwrap()).unwrap()));
            assert!(n.join_back(1, "guest1".into(), Some(secret(101)), Some(secret(1))).unwrap(), "{name}");
            alive(&mut n, &[1], 1.);
            sound(&n, 1, name);
            assert!(in_mine(&n, 1) && (left(&n, 1) - 1799.).abs() < 1.5, "{name}: {}", left(&n, 1));
            assert_eq!(n.jail.escape.ways.last, r.jail.way(), "{name}: the next one is another");
        }
    }
    #[test]
    fn a_sentence_ends_in_the_cart_but_not_in_the_dark() {
        for (name, mut r) in stages() {
            if r.jail.escape.runs(1) { continue; }
            r.jail.inside.get_mut(&1).unwrap().until = r.tick + 5;
            run(&mut r, 0.4);
            assert_eq!(r.is_jailed(1), name != "lying", "{name}");
            if name == "lying" { sound(&r, 1, name); }
        }
    }
    #[test]
    fn games_do_not_begin_over_it_and_a_role_or_a_call_takes_one_out() {
        for (name, mut r) in stages() {
            assert!(name == "in the cleft" || r.escape_busy(), "{name}");
            r.set_role(1, StageRole::Host).unwrap();
            run(&mut r, 1.);
            sound(&r, 1, name);
            assert!(!r.is_jailed(1) && !r.players[&1].mine, "{name}");
            run(&mut r, 15.);
            assert!(!matches!(r.jail.work.cart.ride, Ride::Hoist { .. }), "{name}: the hoist hangs");
        }
    }

    // ---- on the estate
    #[test]
    fn all_three_stand_outside_and_nobody_can_tell() {
        for way in Way::ALL {
            let mut r = evening(2);
            assert!(r.jail.escape.drift.is_none() && r.jail.escape.ways.yard.iter().all(|y| y.is_empty()));
            allow(&mut r, way);
            run(&mut r, 0.2);
            assert!(r.jail.escape.drift.is_some() && r.jail.escape.ways.yard.iter().all(|y| !y.is_empty()), "{way:?}");
            // Solid: one stands on the doors and before the shed.
            let (door, shed) = (Vector::from_array(escape_plan().shelf.door), Vector::from_array(escape_plan().cart.shed));
            place(&mut r, 1, door + Vector::new(0., 2., 0.));
            run(&mut r, 1.2);
            assert!(on_estate(&r, 1).y - 0.85 > door.y + 0.05 || on_estate(&r, 1).x > door.x + 0.7, "{:?}", on_estate(&r, 1));
            place(&mut r, 2, shed + Vector::new(0., 0.9, 0.6));
            crawl(&mut r, 2, [0., -1.], 1.);
            assert!(on_estate(&r, 2).z > shed.z, "{:?}", on_estate(&r, 2));
            stop(&mut r);
            run(&mut r, 0.2);
            assert!(r.jail.escape.ways.yard.iter().all(|y| y.is_empty()), "{way:?}");
            // Never built on top of anybody.
            place(&mut r, 1, door + Vector::new(0., 1., 0.));
            place(&mut r, 2, shed + Vector::new(0., 1., 6.));
            allow(&mut r, way);
            run(&mut r, 0.2);
            assert!(r.jail.escape.ways.yard.iter().all(|y| y.is_empty()), "{way:?}");
        }
    }
    /// A hunter on his own legs, sprinting, from the middle of the courtyard to both new places.
    #[test]
    fn a_hunter_gets_there_in_time() {
        let ways: [(&str, &[[f32; 2]]); 2] = [
            // (Round the bar: past its porch and the bench under its windows, and along its northern wall.)
            ("cellar", &[[8., -20.3], [15., -20.3], [24.5, -15.], [24.5, -6.], [21.2, -3.6], [18.7, -1.], [18.5, 1.4], [17.95, 3.2], [17.95, 5.3], [15.2, 6.2], [11.5, 6.3]]),
            ("shed", &[[8., -20.3], [15.4, -20.4], [16.2, -28.2], [22.6, -28.4], [25.6, -28.8], [25.4, -37.]]),
        ];
        for (name, path) in ways {
            let mut r = evening(1);
            place(&mut r, 1, Vector::new(0., 1.2, -19.));
            run(&mut r, 0.5);
            let (from, mut seq) = (r.tick, r.players[&1].last_seq);
            for to in path {
                loop {
                    let at = on_estate(&r, 1);
                    let d = [to[0] - at.x, to[1] - at.z];
                    let l = d[0].hypot(d[1]);
                    if l < 0.6 { break; }
                    seq += 1;
                    r.input(1, Input { seq, direction: [d[0] / l, d[1] / l], yaw: d[0].atan2(d[1]).to_degrees(), sprint: true, ..Default::default() }).unwrap();
                    r.step();
                    assert!(r.tick < from + span(40.), "{name}: stuck at {at:?} on the way to {to:?}");
                }
            }
            eprintln!("{name}: {:.1} s from the courtyard", (r.tick - from) as f64 / crate::ticks(1.) as f64);
        }
    }
}
