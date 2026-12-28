#[cfg(test)]
mod prison_cart_tests {
    use super::*;

    fn mine(guests: i32) -> Room {
        let mut r = prison_tests::evening(guests);
        for actor in 1..=guests {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        run(&mut r, 0.3);
        r.jail.work.nut_odds = 0;
        r.jail.work.faces = [0; 8];
        r
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn put(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }
    fn stands(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point(PRISON_AT)
    }
    fn cart(r: &Room) -> (f32, f32) {
        r.jail.work.cart.at(r.tick)
    }
    fn body(r: &Room) -> Vector {
        r.physics.bodies[r.cart_body.unwrap().cart].translation() - r.map.point(PRISON_AT)
    }
    /// Walks after the cart along its line, always towards it.
    fn follow(r: &mut Room, actor: i32, seq: &mut u32, seconds: f64, sprint: bool, stop: impl Fn(&Room) -> bool) {
        for _ in 0..crate::ticks(seconds) {
            if stop(r) {
                return;
            }
            let ([x, z], _) = rail_at(cart(r).0);
            let at = stands(r, actor);
            let l = (x - at.x).hypot(z - at.z).max(0.01);
            *seq += 1;
            r.input(actor, Input { seq: *seq, direction: [(x - at.x) / l, (z - at.z) / l], sprint, ..Default::default() }).unwrap();
            r.step();
        }
    }

    #[test]
    fn the_rail_is_one_unbroken_line_to_the_hopper() {
        let legs = &prison_plan().rail;
        for pair in legs.windows(2) {
            let (end, way) = pair[0].at(pair[0].length());
            let (begin, on) = pair[1].at(0.);
            assert!((end[0] - begin[0]).hypot(end[1] - begin[1]) < 1e-3, "{end:?} {begin:?}");
            assert!((way[0] - on[0]).hypot(way[1] - on[1]) < 1e-3, "{way:?} {on:?}");
        }
        let ([x, z], way) = rail_at(rail_length());
        assert!((x - 2.7).abs() < 1e-3 && (z + 1.9).abs() < 1e-3 && way[1] < -0.999);
        // Clear of everything solid all the way along.
        for i in 0..=400 {
            let ([x, z], way) = rail_at(rail_length() * i as f32 / 400.);
            for &[a, b, c, w, h, d] in &prison_plan().solids {
                if b + h / 2. < 0.05 || b - h / 2. > 0.86 {
                    continue;
                }
                for (along, side) in [(0.58, 0.37), (0.58, -0.37), (-0.58, 0.37), (-0.58, -0.37), (0., 0.37), (0., -0.37)] {
                    let p = [x + way[0] * along - way[1] * side, z + way[1] * along + way[0] * side];
                    assert!((p[0] - a).abs() > w / 2. || (p[1] - c).abs() > d / 2., "the cart at {x:.2},{z:.2} is in a solid at {a},{c}");
                }
            }
        }
    }
    /// The same numbers stand in ci/prison-tests: the mod works out the cart's place by itself.
    #[test]
    fn the_mod_does_the_same_sums() {
        let near = |got: f32, want: f32| assert!((got - want).abs() < 0.002, "{got} {want}");
        for (s, x, z, tx, tz) in [(0., -6.85, 5.3, 1., 0.), (11., 4.1077, 5.0934, 0.8203, -0.5719), (13.5, 4.4517, 2.774, -0.3478, -0.9376), (16., 2.9331, 0.8261, -0.4321, -0.9018), (99., 2.7, -1.9, 0., -1.)] {
            let ([a, b], [c, d]) = rail_at(s);
            for (got, want) in [(a, x), (b, z), (c, tx), (d, tz)] { near(got, want); }
        }
        let roll = |v, to| Cart { from: 1000, s: 2., ride: Ride::Roll { v, to }, ..Default::default() };
        for (cart, tick, s, v) in [
            (roll(0., 2.), 1025, 2.325, 1.3), (roll(0., 2.), 1100, 5.231, 2.), (roll(2., 0.), 1050, 3.6, 1.2), (roll(2., 0.), 1500, 4.5, 0.),
            (roll(-2., 2.), 1050, 1.3, 0.6), (Cart { from: 1000, s: 18., ride: Ride::Glide { to: 6., until: 1300 }, ..Default::default() }, 1075, 16.125, -2.25),
        ] {
            let (a, b) = cart.at(tick);
            near(a, s);
            near(b, v);
        }
    }
    #[test]
    fn one_who_walks_into_it_pushes_it_all_the_way_and_it_tips_and_comes_home() {
        let mut r = mine(1);
        r.jail.work.cart.load = vec![0; 6];
        r.jail.work.home = 2.;
        let left = r.jail.inside[&1].until;
        let ([x, _], _) = rail_at(cart(&r).0);
        put(&mut r, 1, x - 1.1, 5.3);
        let (mut seq, began, sent) = (0, r.tick, r.revision);
        follow(&mut r, 1, &mut seq, 20., false, |r| r.jail.work.cart.ride == Ride::Tip);
        let took = (r.tick - began) as f64 / crate::ticks(1.) as f64;
        assert!(r.jail.work.cart.ride == Ride::Tip, "never got there: {:?}", cart(&r));
        assert!((5. ..10.).contains(&took), "{took} s");
        assert!((body(&r) - Vector::new(2.7, CART_HALF[1], -1.9)).length() < 0.05, "{:?}", body(&r));
        // The whole way is a handful of news, not one a step.
        assert!(r.revision - sent < 60, "{} revisions", r.revision - sent);
        assert!(in_cell(stands(&r, 1)));
        run(&mut r, 3.);
        assert_eq!((r.jail.work.hopper, r.jail.work.cart.load.len()), (0, 0));
        assert_eq!(left - r.jail.inside[&1].until, crate::ticks(15.) as u64);
        put(&mut r, 1, -4., 0.);
        run(&mut r, 12.);
        assert!((cart(&r).0 - 2.).abs() < 0.01 && cart(&r).1 == 0., "home: {:?}", cart(&r));
        assert!((body(&r).x - rail_at(2.).0[0]).abs() < 0.03);
    }
    /// The chain draws a loaded cart in by itself; the one who pushed it walks on and is kept back, untouched, until it is down.
    #[test]
    fn the_hoist_takes_it_from_the_pusher_who_stays_behind() {
        let mut r = mine(1);
        r.jail.work.cart.load = vec![0; 2];
        let (tick, at) = (r.tick, rail_length() - 2.2);
        r.jail.work.cart.set(tick, at, Ride::Roll { v: 0., to: 0. });
        let ([x, z], _) = rail_at(at - 1.1);
        run(&mut r, 0.1);
        put(&mut r, 1, x, z);
        let mut seq = 0;
        follow(&mut r, 1, &mut seq, 8., false, |r| news(r, "caught") > 0);
        let behind = stands(&r, 1).z - body(&r).z;
        follow(&mut r, 1, &mut seq, 3., false, |_| false);
        assert!(r.jail.work.cart.ride == Ride::Tip && news(&r, "tipped") == 1, "{:?}", r.jail.work.cart.ride);
        let now = stands(&r, 1).z - body(&r).z;
        assert!(now > behind + 0.5, "{behind} m behind it, then {now}");
        r.input(1, Input { seq: seq + 1, ..Default::default() }).unwrap();
        run(&mut r, 1.);
        assert!(!r.physics.colliders[r.cart_body.unwrap().heel].is_enabled(), "and the way is free again");
        // An empty cart is not taken: it only bumps into the end.
        let mut r = mine(1);
        let (tick, at) = (r.tick, rail_length() - 1.5);
        r.jail.work.cart.set(tick, at, Ride::Roll { v: 1.8, to: 0. });
        run(&mut r, 6.);
        assert_eq!((news(&r, "caught"), news(&r, "tip")), (0, 0));
    }
    /// As it goes in the game: pushed in, watched, and then the pusher walks off to the coal on his own feet.
    #[test]
    fn it_comes_home_when_its_pusher_has_walked_away() {
        let mut r = mine(1);
        r.jail.work.cart.load = vec![0; 6];
        let ([x, _], _) = rail_at(cart(&r).0);
        put(&mut r, 1, x - 1.1, 5.3);
        let mut seq = 0;
        follow(&mut r, 1, &mut seq, 20., false, |r| news(r, "caught") > 0);
        follow(&mut r, 1, &mut seq, 0.25, false, |_| false);
        for _ in 0..crate::ticks(8.) {
            seq += 1;
            r.input(1, Input { seq, ..Default::default() }).unwrap();
            r.step();
        }
        // Turning to go he leans on it once more.
        follow(&mut r, 1, &mut seq, 0.4, false, |_| false);
        let waits = cart(&r).0;
        for _ in 0..crate::ticks(14.) {
            let at = stands(&r, 1);
            let (dx, dz) = (-1.75 - at.x, 4.5 - at.z);
            let l = dx.hypot(dz);
            seq += 1;
            let direction = if l < 0.2 { [0., 0.] } else { [dx / l, dz / l] };
            r.input(1, Input { seq, direction, ..Default::default() }).unwrap();
            r.step();
        }
        assert!((cart(&r).0 - 5.9).abs() < 0.06, "it waited at {waits}, then stood at {:?} {:?}", cart(&r), r.jail.work.cart);
    }
    /// On its way home it is bumped into and goes on all the same; pushed on purpose it is left where it was taken; and once it
    /// is empty and forgotten it comes to whoever digs.
    #[test]
    fn bumped_into_it_goes_on_and_an_empty_one_comes_to_the_digger() {
        let mut r = mine(1);
        r.jail.work.home = 2.;
        r.jail.work.cart.homing = true;
        let tick = r.tick;
        r.jail.work.cart.set(tick, 10., Ride::Roll { v: 0., to: 0. });
        put(&mut r, 1, rail_at(8.9).0[0], 5.3);
        let mut seq = 0;
        follow(&mut r, 1, &mut seq, 0.7, false, |_| false);
        assert!(cart(&r).0 > 10.05, "it was bumped into: {:?}", cart(&r));
        put(&mut r, 1, 0., 0.);
        r.input(1, Input { seq: seq + 1, ..Default::default() }).unwrap();
        run(&mut r, 10.);
        assert!((cart(&r).0 - 2.).abs() < 0.06, "home all the same: {:?}", cart(&r));
        // Taken away on purpose: it stays there while nobody digs.
        r.jail.work.cart.homing = true;
        put(&mut r, 1, rail_at(2.).0[0] - 1.1, 5.3);
        seq += 2;
        follow(&mut r, 1, &mut seq, 3.5, false, |_| false);
        r.input(1, Input { seq: seq + 1, ..Default::default() }).unwrap();
        r.jail.work.worked = 0;
        run(&mut r, 9.);
        let left = cart(&r).0;
        assert!(left > 6. && cart(&r).1 == 0., "{left}");
        // Somebody digs at the first place: here it comes, but not with coal in it.
        put(&mut r, 1, -6., 4.6);
        for load in [vec![0], vec![]] {
            r.jail.work.cart.load = load.clone();
            for _ in 0..9 {
                run(&mut r, 1.);
                r.jail_work(1, JailWork::Strike { face: Some(0), full: false, clean: false, glint: false, at: [0., 0.] }).unwrap();
                r.jail.work.faces = [0; 8];
            }
            let came = (rail_at(cart(&r).0).0[0] + 6.65).abs() < 1.4;
            assert_eq!(came, load.is_empty(), "{:?}", cart(&r));
        }
    }
    fn news(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    #[test]
    fn let_go_it_rolls_on_a_little_and_stands() {
        let mut r = mine(1);
        let ([x, _], _) = rail_at(cart(&r).0);
        put(&mut r, 1, x - 1.1, 5.3);
        let mut seq = 0;
        follow(&mut r, 1, &mut seq, 1.6, false, |_| false);
        let (s, v) = cart(&r);
        assert!((1.7..=2.05).contains(&v), "a walker's pace: {v}");
        r.input(1, Input { seq: seq + 1, ..Default::default() }).unwrap();
        run(&mut r, 5.);
        let on = cart(&r).0 - s;
        assert!((1. ..3.8).contains(&on) && cart(&r).1 == 0., "rolled {on} m on, {:?}", cart(&r));
    }
    /// It stands before whoever is in its way, wherever that is, and moves nobody.
    #[test]
    fn the_cart_never_moves_into_anybody() {
        for ahead in [2.2, 5.6, 8.] {
            let mut r = mine(2);
            let (s, _) = cart(&r);
            let ([x, _], _) = rail_at(s);
            let ([bx, bz], _) = rail_at(s + ahead);
            put(&mut r, 2, bx, bz);
            put(&mut r, 1, x - 1.1, 5.3);
            run(&mut r, 0.5);
            let was = stands(&r, 2);
            let mut seq = 0;
            follow(&mut r, 1, &mut seq, 8., true, |_| false);
            let moved = (stands(&r, 2) - was).length();
            assert!(moved < 0.03, "{ahead} m ahead: moved {moved} m");
            let gap = (body(&r) - stands(&r, 2)).with_y(0.).length();
            assert!((0.7..1.4).contains(&gap) && cart(&r).1.abs() < 0.3, "{ahead} m ahead: stands {gap} m off, {:?}", cart(&r));
        }
    }
    #[test]
    fn coming_home_it_waits_for_nobody_but_stops_before_them() {
        let mut r = mine(2);
        r.jail.work.cart.load = vec![0];
        r.jail.work.home = 1.;
        let end = rail_length();
        let tick = r.tick;
        r.jail.work.cart.set(tick, end - 0.001, Ride::Roll { v: 0., to: 2. });
        put(&mut r, 2, 4.6, 3.9);
        run(&mut r, 0.3);
        let was = stands(&r, 2);
        run(&mut r, 12.);
        assert!((stands(&r, 2) - was).length() < 0.03);
        assert_eq!(r.jail.work.hopper, 1);
        let gap = (body(&r) - stands(&r, 2)).with_y(0.).length();
        assert!((0.7..1.6).contains(&gap) && cart(&r).1 == 0., "{gap} {:?}", cart(&r));
        // Out of its way: it goes on by itself.
        put(&mut r, 2, 0., 0.);
        run(&mut r, 12.);
        assert!((cart(&r).0 - 1.).abs() < 0.06, "home after all: {:?}", cart(&r));
    }
    #[test]
    fn it_does_not_tip_with_somebody_standing_on_it() {
        let mut r = mine(1);
        r.jail.work.cart.load = vec![0; 3];
        let (end, tick) = (rail_length(), r.tick);
        r.jail.work.cart.set(tick, end, Ride::Roll { v: 0., to: 0. });
        let (at, id) = (r.map.point(PRISON_AT) + Vector::new(2.7, 0.88 + 0.86, -1.9), r.players[&1].body);
        run(&mut r, 0.04);
        r.jail.work.cart.ride = Ride::Roll { v: 0., to: 0. };
        r.physics.bodies[id].set_translation(at, true);
        run(&mut r, 1.5);
        let stood = stands(&r, 1).y;
        if stood > 1.5 {
            assert!(r.jail.work.cart.ride != Ride::Tip, "tipped with a guest on it at {stood}");
        }
        put(&mut r, 1, 0., 0.);
        run(&mut r, 0.2);
        assert!(r.jail.work.cart.ride == Ride::Tip);
    }
    #[test]
    fn what_is_dug_beside_it_falls_into_it_and_the_seventh_on_the_floor() {
        let mut r = mine(1);
        let ([x, _], _) = rail_at(cart(&r).0);
        let face = prison_plan().faces.iter().position(|f| (f.at[0] - x).abs() < CART_CATCHES).unwrap();
        put(&mut r, 1, prison_plan().faces[face].at[0], 4.6);
        let mut dig = |r: &mut Room, face: usize| {
            r.jail.work.faces[face] = FACE_POINTS - 1;
            r.jail.work.struck.clear();
            r.jail_work(1, JailWork::Strike { face: Some(face), full: false, clean: false, glint: false, at: [0., 0.] }).unwrap();
            run(r, 1.5);
        };
        for n in 1..=6 {
            dig(&mut r, face);
            assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (n, 0));
        }
        dig(&mut r, face);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (6, 1));
        assert!(!r.cart_catches(0) && !r.cart_catches(7));
        assert_eq!(r.snapshot()["jail"]["cart"][6], json!([0, 0, 0, 0, 0, 0]));
    }
    #[test]
    fn a_lump_dropped_into_it_or_lying_on_the_rails_before_it_goes_in() {
        let mut r = mine(1);
        let centre = r.map.point(PRISON_AT);
        let ([x, z], _) = rail_at(cart(&r).0);
        r.coal_take(0.15, centre + Vector::new(x + 0.1, 1.6, z), Vector::ZERO).unwrap();
        put(&mut r, 1, 0., 0.);
        run(&mut r, 1.);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (1, 0), "dropped in");
        r.coal_take(0.15, centre + Vector::new(x + 1.6, 0.2, z), Vector::ZERO).unwrap();
        put(&mut r, 1, x - 1.1, 5.3);
        let mut seq = 0;
        follow(&mut r, 1, &mut seq, 3., false, |r| r.coal_lumps().is_empty());
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (2, 0), "taken up from the rails");
    }
    #[test]
    fn the_nut_springs_back_out_of_the_cart() {
        let mut r = mine(1);
        let ([x, z], _) = rail_at(cart(&r).0);
        let at = r.map.point(PRISON_AT) + Vector::new(x, 1.5, z);
        let nut = r.coal_take(NUT_SIZE, at, Vector::ZERO).unwrap();
        r.jail.work.nut = Some(nut);
        run(&mut r, 3.);
        assert!(r.jail.work.nut == Some(nut) && r.jail.work.cart.load.is_empty() && r.coal_lumps().contains(&nut));
    }
    /// Twelve of them, some digging, some pushing: nobody ends up in it, outside or stuck.
    #[test]
    fn twelve_in_the_mine_and_the_cart_harm_nobody() {
        let mut r = mine(12);
        let mut seq = 0;
        let mut dice = 7u64;
        for round in 0..crate::ticks(40.) {
            seq += 1;
            for actor in 1..=12 {
                let ([x, z], _) = rail_at(cart(&r).0);
                let at = stands(&r, actor);
                let to = if actor <= 4 { [x - at.x, z - at.z] } else { let a = xorshift(&mut dice, 628) as f32 / 100. + round as f32 * 0.01; [a.cos(), a.sin()] };
                let l = to[0].hypot(to[1]).max(0.01);
                r.input(actor, Input { seq, direction: [to[0] / l, to[1] / l], sprint: actor % 3 == 0, ..Default::default() }).unwrap();
            }
            r.step();
            for actor in 1..=12 {
                let at = stands(&r, actor);
                assert!(in_cell(at) && (0.3..2.4).contains(&at.y), "{actor} at {at:?} in round {round}");
            }
        }
    }
}
