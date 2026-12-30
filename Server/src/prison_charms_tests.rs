#[cfg(test)]
mod prison_charms_tests {
    use super::*;

    const NAMES: [&str; CHARMS as usize] = ["bell", "magnet", "fox", "fork", "spark", "ring", "mittens", "icicle", "tail", "star"];

    fn mine(guests: i32) -> Room {
        let mut r = prison_tests::evening(guests);
        for actor in 1..=guests {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        r.step();
        quiet(&mut r);
        for actor in 1..=guests {
            stand(&mut r, actor, 3);
        }
        r
    }
    /// No nut, no finds, nothing that happens by itself, a whole wall, the cart before the fourth place.
    fn quiet(r: &mut Room) {
        r.jail.work.nut_odds = 0;
        r.jail.finds.due = u64::MAX;
        r.jail.work.event.due = u64::MAX;
        r.jail.work.faces = [0; 8];
        r.jail.work.cuts = Default::default();
        cart_to(r, 3);
    }
    fn stand(r: &mut Room, actor: i32, face: usize) {
        let at = r.map.point(PRISON_AT) + Vector::new(prison_plan().faces[face].at[0] + 0.2 * actor as f32 - 0.2, 0.9, 4.6);
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(at, true);
    }
    fn at_bench(r: &mut Room, actor: i32) {
        let [x, _, z] = bench_plan().at;
        let at = r.map.point(PRISON_AT) + Vector::new(x + 1., 0.9, z);
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(at, true);
    }
    fn cart_to(r: &mut Room, face: usize) {
        let tick = r.tick;
        r.jail.work.cart.set(tick, prison_plan().faces[face].at[0] + 6.85, Ride::Roll { v: 0., to: 0. });
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn gives(r: &mut Room, actor: i32, has: &[u8]) {
        r.jail.finds.charms.insert(format!("guest{actor}"), SavedCharms { has: has.to_vec(), offer: vec![] });
    }
    fn hit(r: &mut Room, actor: i32, face: usize, clean: bool, glint: bool) {
        r.jail_work(actor, JailWork::Strike { face: Some(face), full: true, clean, glint, at: [0.1, 0.1] }).unwrap();
    }
    fn news(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    fn row(r: &Room, actor: i32) -> u32 {
        r.jail.work.rows.get(&actor).map_or(0, |x| x.2)
    }
    fn refused(what: Result<()>) -> String {
        what.expect_err("should have been refused").to_string()
    }

    #[test]
    fn a_new_pick_lays_three_on_the_hooks_and_one_of_them_is_tied_on() {
        let mut r = mine(2);
        assert_eq!((r.snapshot()["jail"]["hooks"].clone(), r.snapshot()["jail"]["charms"].clone()), (json!({}), json!({})));
        r.pick_grows(1, 3, Vector::ZERO);
        let offer: Vec<u8> = serde_json::from_value(r.snapshot()["jail"]["hooks"]["1"].clone()).unwrap();
        assert!(offer.len() == 3 && offer[0] != offer[1] && offer[1] != offer[2] && offer[0] != offer[2], "{offer:?}");
        assert!(r.snapshot()["jail"]["hooks"]["2"].is_null(), "each has their own");
        assert_eq!(refused(r.jail_work(1, JailWork::Tie { charm: offer[1] })), "out_of_reach");
        at_bench(&mut r, 1);
        at_bench(&mut r, 2);
        let other = (0..CHARMS).find(|c| !offer.contains(c)).unwrap();
        assert_eq!(refused(r.jail_work(1, JailWork::Tie { charm: other })), "not_on_the_hooks");
        assert_eq!(refused(r.jail_work(2, JailWork::Tie { charm: offer[1] })), "not_on_the_hooks");
        r.jail_work(1, JailWork::Tie { charm: offer[1] }).unwrap();
        assert_eq!((news(&r, "tied"), r.snapshot()["jail"]["charms"]["1"].clone(), r.snapshot()["jail"]["hooks"].clone()), (1, json!([offer[1]]), json!({})));
        assert_eq!(refused(r.jail_work(1, JailWork::Tie { charm: offer[0] })), "not_on_the_hooks", "one of the three");
        // Left for later, two places are free at last: one after the other.
        r.pick_grows(1, 17, Vector::ZERO);
        for n in 2..=3 {
            let offer = r.jail.finds.charms["guest1"].offer.clone();
            assert_eq!(offer.len(), 3);
            r.jail_work(1, JailWork::Tie { charm: offer[0] }).unwrap();
            assert_eq!(r.jail.finds.charms["guest1"].has.len(), n);
        }
        assert!(r.jail.finds.charms["guest1"].offer.is_empty());
    }
    #[test]
    fn the_hooks_never_hold_what_one_has_or_what_needs_a_friend_when_alone() {
        let mut r = mine(1);
        let mut seen = std::collections::BTreeSet::new();
        for n in 0..200 {
            r.jail.finds.blocks.insert("guest1".into(), 9);
            gives(&mut r, 1, &[(n % 8) as u8]);
            r.bench_lays(1);
            let offer = r.jail.finds.charms["guest1"].offer.clone();
            assert!(offer.len() == 3 && !offer.contains(&((n % 8) as u8)), "{offer:?}");
            seen.extend(offer);
        }
        let alone: Vec<u8> = (0..CHARMS).filter(|c| ![CHARM_MITTENS, CHARM_STAR, CHARM_TAIL].contains(c)).collect();
        assert_eq!(seen.into_iter().collect::<Vec<_>>(), alone);
    }
    #[test]
    fn charms_and_the_offer_outlive_leaving_a_restart_and_a_second_sentence_but_not_the_evening() {
        let mut r = mine(2);
        r.pick_grows(1, 9, Vector::ZERO);
        at_bench(&mut r, 1);
        let first = r.jail.finds.charms["guest1"].offer[2];
        r.jail_work(1, JailWork::Tie { charm: first }).unwrap();
        let mut kept = r.jail.finds.charms["guest1"].clone();
        assert!(kept.has == [first] && kept.offer.len() == 3);
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.2);
        assert!(r.snapshot()["jail"]["charms"].as_object().unwrap().is_empty(), "nothing of it outside");
        prison_tests::jail(&mut r, 1, 60).unwrap();
        run(&mut r, 0.1);
        assert_eq!(r.jail.finds.charms["guest1"], kept);
        assert_eq!(r.snapshot()["jail"]["charms"]["1"], json!([first]));
        let saved = serde_json::to_string(&r.mine_saved()).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&saved).unwrap()));
        assert_eq!(again.jail.finds.charms["guest1"], kept, "and a restart of the server");
        // A file somebody wrote nonsense into, and one from before there were charms.
        kept.has = vec![99, first, first];
        again.mine_restore(Some(SavedMine { charms: [("guest1".to_string(), kept)].into(), ..Default::default() }));
        assert_eq!(again.jail.finds.charms["guest1"].has, [first]);
        let old: SavedMine = serde_json::from_str(r#"{"shelf":[],"blocks":{"guest1":9}}"#).unwrap();
        again.mine_restore(Some(old));
        assert!(again.jail.finds.charms.is_empty());
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert!(r.jail.finds.charms.is_empty() && r.snapshot()["jail"]["hooks"] == json!({}), "another evening, another build");
    }
    #[test]
    fn a_pick_without_charms_strikes_as_it_always_did() {
        for (full, clean, lit, row, together, vein, want) in [
            (false, false, false, 0, false, false, 1), (true, false, false, 0, false, false, 2), (true, true, false, 0, false, false, 3), (false, false, true, 1, false, false, 3), (true, false, true, 3, false, false, 4),
            (true, true, true, 3, false, false, 5), (true, true, true, 4, false, false, 6), (true, true, true, 4, true, false, 8), (true, true, true, 4, true, true, 16), (true, false, false, 0, false, true, 4),
        ] {
            assert_eq!(blow_worth(BlowOn { full, clean, lit, row, together, soft: vein, ..Default::default() }), want);
        }
    }
    #[test]
    fn every_fourth_glint_the_bell_strikes_a_second_time_by_itself() {
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_BELL]);
        for n in 0..=5 {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, n > 0);
            let own = r.jail.work.faces[3];
            run(&mut r, 1.);
            assert_eq!((r.jail.work.faces[3] - own, news(&r, "echo")), if n == 4 { (BELL_WORTH, 1) } else { (0, (n > 4) as usize) }, "after {n} glints");
        }
        assert_eq!(row(&r, 1), 5, "its own blow is none of the row");
        // The last blow of a piece may be the bell's.
        r.jail.work.rows.insert(1, (3, r.tick, 3));
        r.jail.work.faces[3] = FACE_POINTS - 7;
        hit(&mut r, 1, 3, false, true);
        let blocks = r.jail.finds.blocks.get("guest1").copied().unwrap_or(0);
        run(&mut r, 1.);
        assert_eq!(r.jail.finds.blocks["guest1"], blocks + 1);
    }
    #[test]
    fn who_strikes_on_the_bells_ring_gets_a_golden_blow_and_who_does_not_loses_nothing() {
        let rings = |after: f64, wears: u8| {
            let mut r = mine(1);
            gives(&mut r, 1, &[wears]);
            r.jail.work.rows.insert(1, (3, r.tick, 3));
            hit(&mut r, 1, 3, false, true);
            run(&mut r, after);
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, true);
            let blocks = r.jail.finds.blocks.get("guest1").copied().unwrap_or(0);
            r.jail_work(1, JailWork::Rung { at: [0.1, 0.1] }).unwrap();
            // Said twice it counts once.
            r.jail_work(1, JailWork::Rung { at: [0.1, 0.1] }).unwrap();
            run(&mut r, 1.);
            assert_eq!(row(&r, 1), 5, "none of the row");
            (r.jail.finds.blocks.get("guest1").copied().unwrap_or(0) - blocks, news(&r, "golden"))
        };
        assert_eq!(rings(1., CHARM_BELL), (1, 1), "it brings the piece down, however new that is");
        assert_eq!(rings(1.3, CHARM_BELL), (1, 1), "a bad line is no miss");
        assert_eq!(rings(2., CHARM_BELL), (0, 0), "too late, whatever is said");
        assert_eq!(rings(1., CHARM_FORK), (0, 0), "nobody rang");
        // Said without a blow after the ring.
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_BELL]);
        r.jail.work.rows.insert(1, (3, r.tick, 3));
        hit(&mut r, 1, 3, false, true);
        r.jail_work(1, JailWork::Rung { at: [0.1, 0.1] }).unwrap();
        run(&mut r, 1.);
        assert_eq!((news(&r, "echo"), news(&r, "golden")), (1, 0));
        assert_eq!(refused(r.jail_work(1, JailWork::Rung { at: [9., 0.] })), "invalid_place");
    }
    #[test]
    fn the_fork_forgives_one_miss_in_a_row_and_not_the_second() {
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_FORK]);
        let mut said = Vec::new();
        for glint in [false, true, true, true, false, true, false, true, true, false] {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, glint);
            said.push((row(&r, 1), r.jail.work.faces[3]));
            run(&mut r, 1.);
        }
        assert_eq!(said, [(0, 2), (1, 4), (2, 4), (3, 4), (3, 2), (4, 5), (0, 2), (1, 4), (2, 4), (2, 2)], "a miss is worth a miss; in a new row there is another");
        assert_eq!(news(&r, "forgiven"), 1);
        gives(&mut r, 1, &[]);
        hit(&mut r, 1, 3, false, false);
        assert_eq!(row(&r, 1), 0);
    }
    #[test]
    fn both_glints_in_one_breath_send_sparks_along_the_wall() {
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_SPARK]);
        hit(&mut r, 1, 3, true, false);
        run(&mut r, 1.);
        hit(&mut r, 1, 3, false, true);
        assert_eq!(news(&r, "chain"), 0);
        run(&mut r, 1.);
        r.jail.work.faces[4] = SPARK_RIPE;
        hit(&mut r, 1, 3, true, true);
        assert_eq!(news(&r, "chain"), 1);
        r.jail.work.faces[3] = 0;
        let blocks = r.jail.finds.blocks.get("guest1").copied().unwrap_or(0);
        run(&mut r, 1.);
        assert_eq!(r.jail.work.faces, [0, 3, 4, 0, 0, 3, 0, 0], "the loose one came down, the others are cracked");
        assert_eq!(r.jail.finds.blocks["guest1"], blocks + 1);
        // The blows that took the two light none themselves; the next clean one does. Too slow, and nothing happens.
        hit(&mut r, 1, 3, true, true);
        run(&mut r, 1.);
        hit(&mut r, 1, 3, false, true);
        run(&mut r, 2.);
        hit(&mut r, 1, 3, false, true);
        assert_eq!(news(&r, "chain"), 0);
        // What is not ripe never comes down by it.
        r.jail.work.faces = [SPARK_RIPE - 1; 8];
        r.charms_struck(1, Charms::of(&[CHARM_SPARK]), 3, [0., 0.], true, 0);
        for _ in 0..2 {
            r.charms_struck(1, Charms::of(&[CHARM_SPARK]), 3, [0., 0.], false, 5);
        }
        run(&mut r, 1.);
        assert_eq!(r.jail.work.faces[2], FACE_POINTS - 1);
    }
    #[test]
    fn with_the_ring_a_held_key_digs_well_and_earns_no_collapse() {
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_RING]);
        for _ in 0..2 {
            hit(&mut r, 1, 3, false, false);
            run(&mut r, 1.2);
        }
        assert_eq!(r.jail.work.faces[3], 2 * RING_WORTH);
        for _ in 0..40 {
            hit(&mut r, 1, 3, false, false);
            run(&mut r, 1.2);
            r.jail.work.cart.load.clear();
        }
        assert!(r.jail.work.slides.charged.is_empty() && r.jail.finds.blocks["guest1"] == 14, "{:?}", r.jail.finds.blocks);
        r.jail.work.faces[3] = 0;
        r.jail_work(1, JailWork::Strike { face: Some(3), full: false, clean: false, glint: false, at: [0., 0.] }).unwrap();
        assert_eq!(r.jail.work.faces[3], 1, "tapping is tapping");
    }
    #[test]
    fn two_who_dig_side_by_side_both_feel_the_mittens() {
        let mut r = mine(2);
        gives(&mut r, 2, &[CHARM_MITTENS]);
        stand(&mut r, 2, 4);
        hit(&mut r, 1, 3, false, false);
        run(&mut r, 1.);
        hit(&mut r, 2, 4, false, false);
        run(&mut r, 1.);
        hit(&mut r, 1, 3, false, false);
        assert_eq!((r.jail.work.faces[3], r.jail.work.faces[4]), (2 + 3, 3));
        run(&mut r, 5.);
        hit(&mut r, 1, 3, false, false);
        assert_eq!(r.jail.work.faces[3], 5 + 2, "she has stopped");
    }
    #[test]
    fn the_icicle_keeps_the_wall_brittle_for_a_while_and_no_longer() {
        let mut r = mine(2);
        gives(&mut r, 1, &[CHARM_ICICLE]);
        r.jail.work.slides.charged.extend([1, 2]);
        hit(&mut r, 2, 3, false, false);
        assert!(!r.brittle(), "not everybody's");
        hit(&mut r, 1, 3, false, false);
        let until = r.jail.work.tricks.brittle;
        assert_eq!((until - r.tick, news(&r, "brittle")), (span(BRITTLE_LASTS), 1));
        run(&mut r, 1.);
        r.jail.work.faces = [0; 8];
        hit(&mut r, 2, 3, false, false);
        assert_eq!(r.jail.work.faces[3], 4, "for all of them");
        run(&mut r, 2.);
        r.jail.work.slides.charged.insert(1);
        hit(&mut r, 1, 3, false, false);
        assert_eq!(r.jail.work.tricks.brittle, until, "a second collapse adds nothing");
        run(&mut r, 8.);
        r.jail.work.faces = [0; 8];
        hit(&mut r, 2, 3, false, false);
        assert_eq!(r.jail.work.faces[3], 2);
    }
    #[test]
    fn a_friend_goes_on_from_the_stars_glimmer() {
        let mut r = mine(2);
        gives(&mut r, 1, &[CHARM_STAR]);
        gives(&mut r, 2, &[CHARM_STAR]);
        for n in 0..=CHARGED_BY {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, n > 0);
            run(&mut r, 1.);
        }
        let told = r.snapshot()["jail"]["glimmer"].clone();
        assert_eq!((told[0].clone(), told[4].clone()), (json!(3), json!(1)));
        r.jail.work.faces[3] = 0;
        r.jail_work(2, JailWork::Strike { face: Some(3), full: true, clean: false, glint: true, at: [-0.5, 0.1] }).unwrap();
        assert_eq!(row(&r, 2), 0, "beside it");
        run(&mut r, 1.);
        hit(&mut r, 2, 3, false, true);
        assert_eq!((row(&r, 2), r.jail.work.tricks.glimmer.is_none(), news(&r, "carried")), (CHARGED_BY / 2, true, 1));
        for _ in 0..CHARGED_BY / 2 {
            run(&mut r, 1.);
            r.jail.work.faces[3] = 0;
            hit(&mut r, 2, 3, false, true);
        }
        assert!(r.jail.work.slides.charged.contains(&2) && r.jail.work.tricks.glimmer.is_none(), "a row that was carried on leaves none");
        // Nobody takes their own, and it goes out.
        r.charms_charged(1, Charms::of(&[CHARM_STAR]), 3, [0.1, 0.1]);
        run(&mut r, 1.);
        r.jail.work.slides.charged.clear();
        r.jail.work.rows.clear();
        r.jail.work.faces[3] = 0;
        hit(&mut r, 1, 3, false, true);
        assert_eq!(row(&r, 1), 0);
        run(&mut r, GLIMMER_LASTS);
        assert!(r.jail.work.tricks.glimmer.is_none());
    }
    #[test]
    fn the_magnet_brings_coal_to_the_cart_wherever_it_stands() {
        let mut r = mine(1);
        cart_to(&mut r, 0);
        // (Forgotten it would come by itself to whoever digs.)
        r.jail.work.cart.pushed = r.tick + span(600.);
        r.jail.work.faces[3] = FACE_POINTS - 1;
        hit(&mut r, 1, 3, false, false);
        run(&mut r, 2.);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (0, 1), "without it, to one's feet");
        gives(&mut r, 1, &[CHARM_MAGNET]);
        r.jail.work.faces[3] = FACE_POINTS - 1;
        hit(&mut r, 1, 3, false, false);
        run(&mut r, 2.);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len(), news(&r, "flies")), (1, 1, 1));
        r.jail.work.slides.charged.insert(1);
        hit(&mut r, 1, 3, false, false);
        run(&mut r, 3.);
        assert_eq!((r.jail.work.cart.load.len(), r.jail.work.slides.heaps[3].len()), (6, 1), "until it is full");
        r.jail.work.faces[3] = FACE_POINTS - 1;
        hit(&mut r, 1, 3, false, false);
        run(&mut r, 2.);
        assert_eq!((r.jail.work.cart.load.len(), r.coal_lumps().len()), (6, 2));
        // The cart goes up while a lump is in the air: nothing is lost.
        r.jail.work.cart.load = vec![0; 2];
        r.jail.work.faces[3] = FACE_POINTS - 1;
        hit(&mut r, 1, 3, false, false);
        run(&mut r, PIECE_FALLS + 0.1);
        assert_eq!(r.jail.work.tricks.flying.len(), 1);
        let (tick, end) = (r.tick, rail_length());
        r.jail.work.cart.set(tick, end, Ride::Tip);
        run(&mut r, 1.);
        assert_eq!(r.jail.work.slides.heaps[3].len(), 2);
    }
    #[test]
    fn the_fox_smells_what_hides_and_it_has_to_be_looked_for() {
        let mut r = mine(1);
        r.jail.finds.due = 0;
        r.heart_next(3);
        assert!(r.jail.finds.hearts[3].is_some() && r.snapshot()["jail"]["nose"] == json!([]), "as ever, and nobody is told");
        r.jail.finds.hearts = [None; 8];
        gives(&mut r, 1, &[CHARM_FOX]);
        for _ in 0..30 {
            r.jail.finds.hearts = [None; 8];
            r.jail.finds.due = 0;
            r.heart_next(3);
            let there = r.jail.finds.hearts.iter().position(|h| h.is_some()).unwrap();
            assert!((2..=4).contains(&there.abs_diff(3)), "{there}");
            assert_eq!(r.snapshot()["jail"]["nose"], json!([there]));
        }
        // Between two finds: a nest of coal, soon after it is tied on, only while one digs.
        r.jail.finds.hearts = [None; 8];
        r.jail.finds.due = u64::MAX;
        run(&mut r, 20.);
        assert_eq!(r.jail.work.tricks.nest, None);
        for _ in 0..12 {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, false);
            run(&mut r, 1.);
        }
        let there = r.jail.work.tricks.nest.expect("something hides");
        assert_eq!(r.snapshot()["jail"]["nose"], json!([there]));
        stand(&mut r, 1, there);
        cart_to(&mut r, there);
        r.jail.work.cart.load.clear();
        r.jail.work.faces[there] = FACE_POINTS - 1;
        hit(&mut r, 1, there, false, false);
        run(&mut r, 2.);
        assert_eq!((r.jail.work.cart.load.len() + r.jail.work.slides.heaps[there].len() + r.coal_lumps().len(), news(&r, "nest")), (1 + NEST_LUMPS, 1));
        assert!(r.jail.work.tricks.nest_due > r.tick);
    }
    #[test]
    fn the_mouse_kings_spoon_comes_only_to_those_who_dig() {
        let mut r = mine(1);
        gives(&mut r, 1, &[CHARM_TAIL]);
        run(&mut r, 120.);
        assert_eq!(r.jail.finds.blocks.get("guest1"), None);
        for _ in 0..70 {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 1, 3, false, false);
            run(&mut r, 1.);
        }
        let got = r.jail.finds.blocks["guest1"];
        assert!((1..=2).contains(&got), "{got} pieces in 70 seconds");
    }
    /// What the clients are told must stay small: twelve with everything.
    #[test]
    fn twelve_builds_are_a_few_hundred_bytes() {
        let mut r = mine(12);
        for actor in 1..=12 {
            r.jail.finds.charms.insert(format!("guest{actor}"), SavedCharms { has: vec![0, 4, 9], offer: vec![1, 2, 3] });
        }
        r.jail.work.tricks.glimmer = Some(Glimmer { face: 3, at: [0.31, -0.12], until: 123456, by: 11 });
        let mut block = json!({});
        r.charms_put(&mut block);
        let size = block.to_string().len();
        assert!(size < 520, "{size}");
    }

    // ---- somebody who digs, by the world's own rules
    #[derive(Clone, Copy)]
    struct Hand { every: f64, jitter: f64, glint: usize, clean: usize, short: usize, pause: usize, ring: usize }
    const AIMED: Hand = Hand { every: 1.08, jitter: 0.08, glint: 90, clean: 50, short: 0, pause: 0, ring: 70 };
    const RESTING: Hand = Hand { every: 1.2, jitter: 0., glint: 5, clean: 0, short: 0, pause: 0, ring: 0 };
    const CLUMSY: Hand = Hand { every: 1.35, jitter: 0.2, glint: 45, clean: 12, short: 20, pause: 4, ring: 15 };
    /// Per minute: pieces, collapses, runs of sparks; percent of all the points that one's own blows gave.
    #[derive(Clone, Copy, Default, Debug)]
    struct Dug1 { blocks: f64, hand: f64, falls: f64, chains: f64 }

    /// The first of them digs at the fourth place, a second beside. `base`: blocks they had before, which says what pick it is.
    /// The cart is emptied under them; ways with it are not counted.
    fn dig(r: &mut Room, hands: &[(Hand, &[u8])], base: u32, minutes: f64, seed: u64) -> Dug1 {
        let mut dice = seed * 7919 + 13;
        let picks = (1..=hands.len() as i32).collect();
        r.jail.work = Work { here: true, seed: seed * 104729 + 7, picks, worked: r.tick, ..Default::default() };
        r.jail.finds.hearts = [None; 8];
        quiet(r);
        for f in 0..8 {
            r.jail.work.faces[f] = xorshift(&mut dice, 6) as u8;
        }
        let mut next = Vec::new();
        let mut at = Vec::new();
        for (n, (_, has)) in hands.iter().enumerate() {
            let actor = n as i32 + 1;
            gives(r, actor, has);
            stand(r, actor, 3 + n);
            at.push(3 + n);
            next.push(r.tick + 1 + xorshift(&mut dice, 50) as u64);
            r.jail.finds.blocks.insert(format!("guest{actor}"), base);
        }
        let (mut got, mut fell) = (Dug1::default(), 0u64);
        for _ in 0..crate::ticks(minutes * 60.) {
            r.tick += 1;
            r.work_step();
            r.jail.work.cart.load.clear();
            r.jail.work.slides.heaps = Default::default();
            for (n, (hand, _)) in hands.iter().enumerate() {
                let actor = n as i32 + 1;
                if r.tick < next[n] {
                    continue;
                }
                let mut roll = |percent: usize| xorshift(&mut dice, 100) < percent;
                let full = !roll(hand.short);
                let clean = full && roll(hand.clean);
                let mut place = [0.1, 0.1];
                let mut steps = 0.;
                // Whoever aims goes to a friend's glimmer.
                if let Some(g) = r.jail.work.tricks.glimmer.filter(|g| g.by != actor && hand.glint > 30 && row(r, actor) < 3 && !r.jail.work.slides.charged.contains(&actor)) {
                    if g.face != at[n] {
                        at[n] = g.face;
                        steps = 0.7;
                        stand(r, actor, g.face);
                    }
                    place = g.at;
                }
                let charged = r.jail.work.slides.charged.contains(&actor);
                r.jail_work(actor, JailWork::Strike { face: Some(at[n]), full, clean, glint: roll(hand.glint), at: place }).unwrap();
                // Whoever listens strikes on the bell's ring.
                if full && r.jail.work.tricks.calls.get(&actor).is_some_and(|t| *t < r.tick) && roll(hand.ring) {
                    r.jail_work(actor, JailWork::Rung { at: place }).unwrap();
                }
                if n == 0 {
                    let now = r.tick;
                    let told = |kind: &str| r.jail.work.events.iter().filter(|e| e.1 == now && e.2 == kind && e.4 == actor).count();
                    got.chains += told("chain") as f64;
                    if full && charged {
                        got.falls += 1.;
                        fell += 3 * FACE_POINTS as u64;
                    }
                }
                let jitter = (xorshift(&mut dice, 201) as f64 / 100. - 1.) * hand.jitter;
                let pause = if xorshift(&mut dice, 100) < hand.pause { 2. } else { 0. };
                next[n] = r.tick + span(hand.every + jitter + pause + steps);
            }
            // The pick stays what it is.
            let have = r.jail.finds.blocks.insert("guest1".into(), base).unwrap_or(base);
            got.blocks += (have - base) as f64;
            if hands.len() > 1 {
                r.jail.finds.blocks.insert("guest2".into(), base);
            }
        }
        let [own, other] = r.jail.work.tricks.points;
        got.hand = 100. * (own + fell) as f64 / (own + fell + other).max(1) as f64;
        got.blocks /= minutes;
        got.falls /= minutes;
        got.chains /= minutes;
        got
    }
    fn some(r: &mut Room, hand: Hand, has: &[u8], base: u32, minutes: f64, seeds: u64) -> Dug1 {
        let mut sum = Dug1::default();
        for seed in 1..=seeds {
            let d = dig(r, &[(hand, has)], base, minutes, seed);
            sum = Dug1 { blocks: sum.blocks + d.blocks, hand: sum.hand + d.hand, falls: sum.falls + d.falls, chains: sum.chains + d.chains };
        }
        let n = seeds as f64;
        Dug1 { blocks: sum.blocks / n, hand: sum.hand / n, falls: sum.falls / n, chains: sum.chains / n }
    }
    fn sets(of: usize) -> Vec<Vec<u8>> {
        (0u32..1 << CHARMS).filter(|m| m.count_ones() as usize == of).map(|m| (0..CHARMS).filter(|c| m >> c & 1 == 1).collect()).collect()
    }
    fn named(has: &[u8]) -> String {
        if has.is_empty() { "none".into() } else { has.iter().map(|c| NAMES[*c as usize]).collect::<Vec<_>>().join("+") }
    }

    /// Every pair on the crystal pick and every three on the gold one: no build runs away, and nobody does better by resting.
    #[test]
    fn no_build_digs_by_itself_or_runs_away() {
        let mut r = mine(1);
        for (of, base) in [(1, 9), (2, 9), (3, 20)] {
            let bare = some(&mut r, AIMED, &[], base, 6., 2);
            for has in sets(of) {
                let aimed = some(&mut r, AIMED, &has, base, 4., 1);
                let resting = some(&mut r, RESTING, &has, base, 3., 1);
                assert!(aimed.blocks < 1.65 * bare.blocks, "{} digs {:.1} a minute against {:.1}", named(&has), aimed.blocks, bare.blocks);
                assert!(aimed.hand > 60., "{}: only {:.0} % by hand", named(&has), aimed.hand);
                assert!(resting.blocks < 0.85 * bare.blocks && resting.blocks < 0.85 * aimed.blocks, "{} resting: {:.1} against {:.1}", named(&has), resting.blocks, bare.blocks);
            }
        }
        // And with nobody striking not one piece falls, whatever one wears.
        for has in sets(3) {
            dig(&mut r, &[(AIMED, &has)], 20, 0.5, 3);
            for _ in 0..crate::ticks(8.) {
                r.tick += 1;
                r.work_step();
            }
            let before = r.jail.finds.blocks["guest1"];
            for _ in 0..crate::ticks(90.) {
                r.tick += 1;
                r.work_step();
            }
            assert_eq!(r.jail.finds.blocks["guest1"], before, "{}", named(&has));
        }
    }
    /// The table for progress.md: cargo test --release --lib charms_table -- --ignored --nocapture
    #[test]
    #[ignore]
    fn charms_table() {
        let mut r = mine(2);
        let line = |name: String, rows: [Dug1; 3]| {
            let say = |d: Dug1| format!("{:5.1} {:3.0}% {:4.1} {:4.1}", d.blocks, d.hand, d.falls, d.chains);
            println!("TABLE {name:26} | {} | {} | {}", say(rows[0]), say(rows[1]), say(rows[2]));
        };
        let hands = [AIMED, RESTING, CLUMSY];
        for (name, base) in [("iron", 0), ("steel", 3), ("crystal", 9), ("gold", 20)] {
            line(format!("{name}, no charm"), hands.map(|h| some(&mut r, h, &[], base, 10., 3)));
        }
        for (of, base) in [(1, 9), (2, 9), (3, 20)] {
            // Every three once and shortly, only to see the ends of the scale.
            let (minutes, seeds) = if of == 3 { (4., 1) } else { (10., 2) };
            for has in sets(of) {
                line(named(&has), hands.map(|h| some(&mut r, h, &has, base, minutes, seeds)));
            }
        }
        let couples: [(&str, &[u8], &[u8]); 6] = [
            ("none / none", &[], &[]), ("mittens / none", &[CHARM_MITTENS], &[]), ("mittens / mittens", &[CHARM_MITTENS], &[CHARM_MITTENS]), ("none / star", &[], &[CHARM_STAR]),
            ("star / star", &[CHARM_STAR], &[CHARM_STAR]), ("star+mittens, both", &[CHARM_MITTENS, CHARM_STAR], &[CHARM_MITTENS, CHARM_STAR]),
        ];
        for (name, one, two) in couples {
            line(format!("two: {name}"), hands.map(|h| {
                let mut sum = Dug1::default();
                for seed in 1..=4 {
                    let d = dig(&mut r, &[(h, one), (AIMED, two)], 20, 10., seed);
                    sum = Dug1 { blocks: sum.blocks + d.blocks / 4., hand: sum.hand + d.hand / 4., falls: sum.falls + d.falls / 4., chains: sum.chains + d.chains / 4. };
                }
                sum
            }));
        }
    }
}
