#[cfg(test)]
mod prison_events_tests {
    use super::*;

    fn mine() -> Room {
        let mut r = prison_tests::evening(1);
        prison_tests::jail(&mut r, 1, 600).unwrap();
        r.step();
        r.jail.work.nut_odds = 0;
        r.jail.finds.due = u64::MAX;
        r
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn put(r: &mut Room, x: f32, z: f32) {
        let (body, at) = (r.players[&1].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }
    fn begin(r: &mut Room, what: Happening, seconds: f64) {
        let tick = r.tick;
        r.jail.work.event = Event { what, from: tick, until: tick + span(seconds), due: 0, last: 0 };
    }

    /// Somebody digs for a quarter of an hour: never two things within a minute and a half, never the same twice running.
    #[test]
    fn something_happens_now_and_then_but_only_while_people_work() {
        let mut r = mine();
        r.jail.inside.get_mut(&1).unwrap().until = u64::MAX;
        r.jail.finds.walls = [1; 8];
        let (mut began, mut last, mut kinds) = (Vec::new(), Happening::Nothing, std::collections::BTreeSet::new());
        for step in 0..crate::ticks(1500.) {
            if step % 50 == 0 {
                r.jail.work.worked = r.tick;
                if r.jail.work.cart.load.is_empty() {
                    r.jail.work.cart.load = vec![1];
                }
            }
            let was = r.jail.work.event.last;
            r.step();
            let e = r.jail.work.event;
            if e.what != Happening::Nothing && last == Happening::Nothing {
                began.push(r.tick);
                assert_ne!(e.last, was, "the same twice running");
                kinds.insert(e.last);
            }
            last = e.what;
        }
        assert!(began.windows(2).all(|p| p[1] - p[0] >= span(90.)), "{began:?}");
        assert!((7..=14).contains(&began.len()), "{} in 25 minutes", began.len());
        assert_eq!(kinds.len(), 3, "{kinds:?}");
        r.jail.work.event = Event { due: r.tick, ..Default::default() };
        r.jail.work.worked = 0;
        run(&mut r, 30.);
        assert!(r.jail.work.event.what == Happening::Nothing, "nobody works, nothing happens");
    }
    /// On bare coal there would be nothing to see by.
    #[test]
    fn the_lantern_never_goes_out_before_a_wall_that_does_not_shine() {
        let mut r = mine();
        r.jail.inside.get_mut(&1).unwrap().until = u64::MAX;
        let mut began = 0;
        for _ in 0..crate::ticks(1200.) {
            r.jail.work.worked = r.tick;
            let was = r.jail.work.event.what;
            r.step();
            let now = r.jail.work.event.what;
            assert!(now != Happening::Dark);
            began += (was == Happening::Nothing && now != Happening::Nothing) as i32;
        }
        assert!(began >= 3, "{began}");
    }
    #[test]
    fn a_rich_place_gives_twice_as_fast_and_two_lumps() {
        let mut r = mine();
        begin(&mut r, Happening::Vein(6), 20.);
        r.jail.work.faces = [0; 8];
        put(&mut r, 4.75, 4.65);
        let blow = JailWork::Strike { face: Some(6), full: true, clean: false, glint: false, at: [0., 0.] };
        run(&mut r, 1.);
        r.jail_work(1, blow.clone()).unwrap();
        assert_eq!(r.jail.work.faces[6], 4);
        r.jail.work.faces[6] = FACE_POINTS - 1;
        run(&mut r, 1.);
        r.jail_work(1, blow).unwrap();
        run(&mut r, 1.5);
        assert_eq!(r.coal_lumps().len(), 2);
        assert_eq!(r.snapshot()["jail"]["event"][0], json!(1));
        run(&mut r, 20.);
        assert_eq!(r.snapshot()["jail"]["event"][0], json!(0));
    }
    #[test]
    fn the_mouse_king_gives_the_lump_back_when_asked_and_in_the_end_anyway() {
        for asked in [true, false] {
            let mut r = mine();
            begin(&mut r, Happening::Thief(2), 12.);
            put(&mut r, 4.2, 0.4);
            if asked {
                run(&mut r, 1.);
                r.jail_work(1, JailWork::Talk).unwrap();
            } else {
                run(&mut r, 11.);
                assert!(r.coal_lumps().is_empty());
            }
            run(&mut r, 3.);
            let lumps = r.coal_lumps();
            assert_eq!(lumps.len(), 1, "asked {asked}");
            assert_eq!(r.jail.work.of[&lumps[0]].0, 2);
            let body = r.snow_body(lumps[0]);
            assert!(in_cell(r.physics.bodies[body].translation() - r.map.point(PRISON_AT)));
            assert!(r.jail.work.event.what == Happening::Nothing && r.jail.work.event.due >= r.tick + span(80.));
        }
    }
}
