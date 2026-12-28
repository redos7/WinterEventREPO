#[cfg(test)]
mod prison_collapse_tests {
    use super::*;

    fn mine(guests: i32, face: usize) -> Room {
        let mut r = prison_tests::evening(guests);
        for actor in 1..=guests {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        r.step();
        r.jail.work.nut_odds = 0;
        r.jail.finds.due = u64::MAX;
        r.jail.work.event.due = u64::MAX;
        r.jail.work.faces = [0; 8];
        for actor in 1..=guests {
            let at = r.map.point(PRISON_AT) + Vector::new(prison_plan().faces[face].at[0] + 0.5 * actor as f32 - 0.5, 0.9, 4.6);
            let body = r.players[&actor].body;
            r.physics.bodies[body].set_translation(at, true);
        }
        cart_to(&mut r, prison_plan().faces[face].at[0]);
        r
    }
    fn cart_to(r: &mut Room, x: f32) {
        let tick = r.tick;
        r.jail.work.cart.set(tick, x + 6.85, Ride::Roll { v: 0., to: 0. });
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn hit(r: &mut Room, actor: i32, face: usize, full: bool, glint: bool) {
        run(r, 1.);
        r.jail.work.faces[face] = 0;
        r.jail_work(actor, JailWork::Strike { face: Some(face), full, clean: false, glint, at: [0.1, 0.1] }).unwrap();
    }
    fn news(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    fn charge(r: &mut Room, actor: i32, face: usize) {
        hit(r, actor, face, true, false);
        for _ in 0..CHARGED_BY {
            assert!(!r.jail.work.slides.charged.contains(&actor));
            hit(r, actor, face, true, true);
        }
        assert!(r.jail.work.slides.charged.contains(&actor));
    }

    #[test]
    fn eight_glints_in_a_row_charge_the_pick_and_the_next_full_blow_fills_the_cart() {
        let mut r = mine(1, 3);
        charge(&mut r, 1, 3);
        assert_eq!((news(&r, "charged"), r.snapshot()["jail"]["charged"].clone()), (1, json!([1])));
        // A miss and a short blow cost nothing.
        hit(&mut r, 1, 3, false, false);
        assert!(r.jail.work.slides.charged.contains(&1) && news(&r, "collapse") == 0);
        r.jail.work.cuts = std::array::from_fn(|_| vec![[0, 0]]);
        hit(&mut r, 1, 3, true, false);
        assert_eq!((news(&r, "collapse"), r.jail.work.slides.charged.len()), (1, 0));
        let cracked: Vec<usize> = (0..8).filter(|f| !r.jail.work.cuts[*f].is_empty()).collect();
        assert_eq!(cracked, [0, 1, 5, 6, 7], "the block and both beside it are new");
        assert!(r.jail.work.cart.load.is_empty());
        run(&mut r, 1.6);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (6, 0), "one full cart, and nothing loose");
        run(&mut r, 2.);
        hit(&mut r, 1, 3, true, false);
        assert_eq!(news(&r, "collapse"), 0, "once");
    }
    #[test]
    fn what_the_cart_does_not_take_waits_as_a_heap_until_it_comes() {
        let mut r = mine(1, 3);
        cart_to(&mut r, -6.);
        r.jail.work.slides.charged.insert(1);
        hit(&mut r, 1, 3, true, false);
        run(&mut r, 2.);
        assert_eq!((r.jail.work.cart.load.len(), r.jail.work.slides.heaps[3].len()), (0, 6));
        assert_eq!(r.snapshot()["jail"]["heaps"][3].as_array().unwrap().len(), 6);
        r.jail.work.cart.load = vec![0; 2];
        cart_to(&mut r, -1.5);
        run(&mut r, 1.);
        assert_eq!((r.jail.work.cart.load.len(), r.jail.work.slides.heaps[3].len()), (6, 2), "it slides in up to the brim");
        for _ in 0..4 {
            r.jail.work.slides.charged.insert(1);
            hit(&mut r, 1, 3, true, false);
            run(&mut r, 2.);
        }
        assert_eq!(r.jail.work.slides.heaps[3].len(), HEAP_MOST);
    }
    #[test]
    fn two_at_once_at_the_end_of_the_wall_and_a_find_in_the_block_beside() {
        let mut r = mine(2, 0);
        r.jail.finds.hearts[1] = Some(5);
        r.jail.work.slides.charged.extend([1, 2]);
        run(&mut r, 1.);
        for actor in [1, 2] {
            r.jail_work(actor, JailWork::Strike { face: Some(0), full: true, clean: true, glint: false, at: [0., 0.] }).unwrap();
        }
        assert_eq!((news(&r, "collapse"), news(&r, "found")), (2, 1));
        run(&mut r, 2.5);
        assert_eq!(r.jail.work.cart.load.len() + r.jail.work.slides.heaps[0].len(), 12);
        assert_eq!(r.jail.finds.out.values().next().unwrap().0, 5);
        assert!(in_cell(r.physics.bodies[r.players[&1].body].translation() - r.map.point(PRISON_AT)));
    }
    #[test]
    fn the_charge_goes_with_its_owner_and_the_key_held_on_never_earns_it() {
        let mut r = mine(2, 3);
        for _ in 0..12 {
            hit(&mut r, 2, 3, true, false);
        }
        assert!(r.jail.work.slides.charged.is_empty());
        r.jail.work.slides.charged.insert(1);
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.1);
        assert!(r.jail.work.slides.charged.is_empty());
    }
}
