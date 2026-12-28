#[cfg(test)]
mod prison_heart_tests {
    use super::*;

    fn mine(guests: i32) -> Room {
        let mut r = prison_tests::evening(guests);
        for actor in 1..=guests {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        r.step();
        r.jail.work.nut_odds = 0;
        r.jail.finds.due = u64::MAX;
        r.jail.work.event.due = u64::MAX;
        for actor in 1..=guests {
            place(&mut r, actor);
        }
        r
    }
    fn place(r: &mut Room, actor: i32) {
        let at = r.map.point(PRISON_AT) + Vector::new(prison_plan().faces[3].at[0] + 0.5 * actor as f32 - 0.5, 0.9, 4.6);
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(at, true);
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn news(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    fn strike(r: &mut Room, actor: i32, full: bool, glint: bool) {
        run(r, 1.);
        r.jail_work(actor, JailWork::Strike { face: Some(3), full, clean: false, glint, at: [0., 0.] }).unwrap();
    }
    fn blocks(r: &mut Room, actor: i32, count: u32) {
        for _ in 0..count {
            r.jail.work.faces[3] = FACE_POINTS - 1;
            strike(r, actor, false, false);
        }
    }

    #[test]
    fn the_pick_grows_with_the_blocks_and_is_kept_for_the_next_sentence() {
        let mut r = mine(2);
        let tier = |r: &Room| r.snapshot()["jail"]["tiers"]["1"].as_u64().unwrap();
        for (more, want) in [(2, 0), (1, 1), (5, 1), (1, 2), (10, 2), (1, 3), (5, 3)] {
            blocks(&mut r, 1, more);
            assert_eq!(tier(&r), want);
        }
        assert_eq!(r.snapshot()["jail"]["tiers"]["2"], json!(0), "each has their own");
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.2);
        prison_tests::jail(&mut r, 1, 60).unwrap();
        run(&mut r, 0.1);
        assert_eq!(tier(&r), 3, "a second sentence goes on where the first ended");
        let saved = serde_json::to_string(&r.mine_saved()).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&saved).unwrap()));
        assert_eq!(again.pick_of(1), 3, "and after a restart of the server");
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert_eq!(r.pick_of(1), 0, "a new evening begins with worn iron");
    }
    #[test]
    fn crystal_cracks_the_places_beside_it_and_gold_needs_six_glints() {
        let mut r = mine(1);
        for (count, spreads, needs) in [(0, 0, 8), (9, 1, 8), (20, 1, 6)] {
            r.jail.finds.blocks.insert("guest1".into(), count);
            r.jail.work.faces = [0; 8];
            strike(&mut r, 1, true, false);
            assert_eq!((r.jail.work.faces[2], r.jail.work.faces[4], r.jail.work.faces[1]), (spreads, spreads, 0), "{count} blocks");
            assert_eq!(r.glints_needed(1), needs);
        }
        for n in 1..=6 {
            r.jail.work.faces = [0; 8];
            assert!(r.jail.work.slides.charged.is_empty(), "after {} glints", n - 1);
            strike(&mut r, 1, true, true);
        }
        assert!(r.jail.work.slides.charged.contains(&1));
        // The places beside are cracked by it, never brought down.
        r.jail.work.slides.charged.clear();
        r.jail.work.faces = [FACE_POINTS - 1; 8];
        r.pick_spreads(1, 3);
        assert_eq!(r.jail.work.faces, [FACE_POINTS - 1; 8]);
    }
    #[test]
    fn the_fourth_cart_makes_the_heart_ripe_and_one_blow_opens_it_for_all() {
        let mut r = mine(3);
        for (step, wall) in [(1, 1), (2, 2), (3, 3)] {
            r.mine_deeper();
            assert_eq!((r.jail.finds.steps, r.jail.finds.walls), (step, [wall; 8]));
        }
        let left = r.jail.inside[&1].until;
        r.mine_deeper();
        assert_eq!((news(&r, "ripe"), r.jail.work.slides.charged.len()), (1, 3), "every pick is white");
        r.mine_deeper();
        assert_eq!(r.jail.finds.steps, 4, "it waits for the blow");
        strike(&mut r, 2, false, false);
        assert_eq!(news(&r, "heart"), 0);
        strike(&mut r, 2, true, false);
        assert_eq!((news(&r, "heart"), news(&r, "collapse"), r.jail.work.slides.charged.len()), (1, 0, 0));
        assert_eq!(r.jail.work.mouse.state, Mouse::Clap);
        assert_eq!(r.snapshot()["jail"]["heart"][0], json!(0));
        assert!(r.snapshot()["jail"]["heart"][2].as_u64().unwrap() > r.tick);
        run(&mut r, 2.);
        assert_eq!(r.jail.finds.walls, [3; 8], "gold as long as it is open");
        run(&mut r, HEART_OPEN);
        assert!(r.jail.finds.walls.iter().all(|w| *w < 3) && r.jail.finds.opened.is_none(), "another wall: {:?}", r.jail.finds.walls);
        assert_eq!(r.jail.inside[&1].until, left, "it takes nothing off the sentence");
        for actor in 1..=3 {
            assert!(in_cell(r.physics.bodies[r.players[&actor].body].translation() - r.map.point(PRISON_AT)));
        }
        // And round again: a new mix, a new mix, gold, ripe.
        for step in 1..=4 {
            let was = r.jail.finds.walls;
            r.mine_deeper();
            match step {
                3 => assert_eq!(r.jail.finds.walls, [3; 8]),
                4 => assert!(r.heart_ripe()),
                _ => assert!((0..8).all(|i| r.jail.finds.walls[i] != was[i])),
            }
        }
        let mut again = mine(1);
        again.mine_restore(Some(r.mine_saved()));
        assert!(again.heart_ripe() && again.jail.finds.rounds == 1);
        // Whoever comes in while it is ripe has a white pick too.
        again.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut again, 0.2);
        prison_tests::jail(&mut again, 1, 60).unwrap();
        assert!(again.jail.work.slides.charged.contains(&1));
    }
    /// The switch for the test stands: a world that is no stand does not hear it, whatever its environment says.
    #[test]
    fn a_normal_world_ignores_the_check_switch() {
        assert!(!TEST_STAND.load(std::sync::atomic::Ordering::Relaxed), "off unless main finds the stand's own file");
        assert_eq!(mine_said(false, "full=1,event=2", "full"), None);
        assert_eq!(mine_said(true, "full=1, event=2", "event"), Some(2));
        assert_eq!(mine_said(true, "", "event"), None);
        // SAFETY: nothing else reads this variable but the switch itself, which keeps what it read first.
        unsafe { std::env::set_var("RED_MINE_CHECK", "full=1,event=2") };
        assert_eq!((mine_check("full"), mine_check("event"), hopper_full()), (None, None, HOPPER_FULL));
    }
}
