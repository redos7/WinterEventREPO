#[cfg(test)]
mod prison_wedge_tests {
    use super::*;
    use prison_tests::{HOST, evening, jail, run};

    const A: i32 = 1;
    const B: i32 = 2;
    fn mine(guests: i32) -> Room {
        let mut r = evening(guests);
        for actor in 1..=guests {
            jail(&mut r, actor, 600).unwrap();
        }
        r.step();
        r.jail.work.nut_odds = 0;
        r.jail.finds.due = u64::MAX;
        r.jail.work.event.due = u64::MAX;
        for actor in 1..=guests {
            stand(&mut r, actor, -4.75 + 0.7 * (actor as f32 - 1.5), 4.6);
        }
        r
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
    }
    /// A block at the second place, as the event brings it.
    fn block(r: &mut Room) {
        let tick = r.tick;
        r.jail.work.event = Event { what: Happening::Block(1), from: tick, until: tick + span(BLOCK_WAITS), due: 0, last: 4 };
        r.block_begins(1);
    }
    fn work(r: &mut Room, actor: i32, k: JailWork) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailWork { k })
    }
    fn hold(r: &mut Room, actor: i32, on: bool) -> Result<()> {
        work(r, actor, JailWork::Wedge { on })
    }
    fn strike(r: &mut Room, actor: i32, clean: bool) -> Result<()> {
        work(r, actor, JailWork::Strike { face: Some(1), full: true, clean, glint: false, at: [0., 0.] })
    }
    fn told(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    /// Set, strike, let go, and again, `gap` seconds each half.
    fn together(r: &mut Room, gap: f64, most: usize) -> usize {
        for n in 1..=most {
            hold(r, A, true).unwrap();
            run(r, gap);
            strike(r, B, false).unwrap();
            if r.jail.work.pair.down > 0 {
                return n;
            }
            run(r, 0.1);
            hold(r, A, false).unwrap();
            run(r, gap - 0.1);
        }
        0
    }

    #[test]
    fn two_who_listen_to_each_other_bring_it_down_in_ten_seconds() {
        let mut r = mine(2);
        block(&mut r);
        let from = r.tick;
        let blows = together(&mut r, 0.62, 30);
        assert_eq!(blows, 8, "3 3 5 5 5 5 5 5");
        assert!(r.tick - from < span(10.), "{}", (r.tick - from) / span(1.));
        assert_eq!(r.jail.finds.big.len(), 1);
        assert_eq!(r.jail.finds.big.values().next().unwrap(), &vec!["guest1".to_string(), "guest2".into()]);
        assert_eq!((told(&r, "blockfall"), told(&r, "dzing")), (1, 0));
        let steps = [3, 6, 11, 16, 21, 26, 31, 36].map(|points| Pair { points, ..Default::default() }.step());
        assert_eq!(steps, [1, 2, 3, 4, 5, 6, 7, 8], "each blow a step");
        let state = r.snapshot();
        assert_eq!(state["jail"]["pair"][7], json!(r.tick));
        assert!(state["jail"]["big"].as_object().unwrap().len() == 1);
        run(&mut r, BLOCK_FALLS + 0.2);
        assert!(r.jail.work.event.what == Happening::Nothing && r.snapshot()["jail"]["pair"].is_null());
        assert_eq!(told(&r, "blockback"), 1);
        assert!(r.jail.work.pair_due > r.tick + span(200.));
    }
    #[test]
    fn slowly_it_goes_too() {
        let mut r = mine(2);
        block(&mut r);
        let from = r.tick;
        assert_eq!(together(&mut r, 1.6, 40), 12, "three at a time");
        assert!(r.tick - from < span(40.));
    }
    #[test]
    fn alone_nobody_moves_it() {
        let mut r = mine(2);
        block(&mut r);
        for _ in 0..5 {
            strike(&mut r, B, true).unwrap();
            run(&mut r, 1.);
        }
        assert_eq!((r.jail.work.pair.points, told(&r, "blockring") > 0), (0, true));
        // The holder cannot strike his own wedge: striking, he gives it up.
        hold(&mut r, B, true).unwrap();
        strike(&mut r, B, true).unwrap();
        run(&mut r, 0.5);
        assert_eq!((r.jail.work.pair.points, told(&r, "dzing"), r.jail.work.pair.holder), (0, 0, 0));
        assert_eq!(r.jail.work.faces[1], r.jail.work.faces[1].min(6), "nor is it dug at");
    }
    #[test]
    fn let_go_too_early_or_struck_too_soon_it_jumps_and_nothing_is_lost() {
        let mut r = mine(2);
        block(&mut r);
        hold(&mut r, A, true).unwrap();
        run(&mut r, 0.4);
        strike(&mut r, B, false).unwrap();
        assert_eq!(r.jail.work.pair.points, 3);
        // Struck again before he has set it.
        hold(&mut r, A, false).unwrap();
        run(&mut r, 1.);
        strike(&mut r, B, false).unwrap();
        run(&mut r, WEDGE_EARLY + 0.1);
        assert_eq!((told(&r, "dzing"), r.jail.work.pair.holder, r.jail.work.pair.lies, r.jail.work.pair.points), (1, 0, true, 3));
        assert_eq!(hold(&mut r, B, true).unwrap_err(), "wedge_taken", "it is in the air");
        run(&mut r, WEDGE_FLIES);
        // Now the other holds; he lets go before the blow.
        hold(&mut r, B, true).unwrap();
        run(&mut r, 0.5);
        hold(&mut r, B, false).unwrap();
        run(&mut r, WEDGE_LATE + 0.1);
        assert_eq!((told(&r, "dzing"), r.jail.work.pair.points), (2, 3));
        run(&mut r, WEDGE_FLIES);
        hold(&mut r, A, true).unwrap();
        strike(&mut r, B, false).unwrap();
        assert_eq!((r.jail.work.pair.points, r.jail.work.pair.row), (6, 1), "it goes on where it was");
    }
    /// Both are 170 ms away: what looks right on their own screens is right.
    #[test]
    fn what_crossed_on_the_way_is_forgiven() {
        let mut r = mine(2);
        block(&mut r);
        hold(&mut r, A, true).unwrap();
        run(&mut r, 0.4);
        hold(&mut r, A, false).unwrap();
        run(&mut r, 0.3);
        strike(&mut r, B, false).unwrap();
        assert_eq!((r.jail.work.pair.points, told(&r, "dzing")), (3, 0), "he let go a moment before the blow came");
        run(&mut r, 1.);
        strike(&mut r, B, false).unwrap();
        run(&mut r, 0.2);
        hold(&mut r, A, true).unwrap();
        assert_eq!((r.jail.work.pair.points, r.jail.work.pair.row), (6, 2), "the blow waited for him");
        run(&mut r, 0.5);
        assert_eq!(told(&r, "dzing"), 0);
        assert_eq!(r.jail.work.pair.set, 0, "and the wedge is loose again");
    }
    #[test]
    fn a_third_and_a_fourth_lean_on_it() {
        let mut r = mine(5);
        block(&mut r);
        for actor in [3, 4, 5] {
            stand(&mut r, actor, -5.6 + 0.4 * actor as f32, 5.0);
            work(&mut r, actor, JailWork::Lean { on: true }).unwrap();
        }
        hold(&mut r, A, true).unwrap();
        strike(&mut r, B, true).unwrap();
        assert_eq!(r.jail.work.pair.points, 6, "four for a clean blow and two for two of them");
        stand(&mut r, 3, 3., 0.);
        stand(&mut r, 4, 3., 1.);
        run(&mut r, 0.1);
        assert_eq!(r.jail.work.pair.leaning.len(), 1, "whoever goes away leans no more");
    }
    /// Under the coal in the cart, on his way out: he is no second pair of hands, holds nothing and draws nothing.
    #[test]
    fn whoever_lies_in_the_cart_has_no_hand_free() {
        let mut r = mine(2);
        assert_eq!(r.block_hands(), 2);
        block(&mut r);
        hold(&mut r, B, true).unwrap();
        r.jail.escape.ways.lies = Some(Lying { who: B, since: r.tick, warp: 0 });
        assert_eq!(r.block_hands(), 1);
        assert!(r.block_place().is_none());
        assert_eq!(hold(&mut r, B, true).unwrap_err(), "in_the_cart");
        assert_eq!(work(&mut r, B, JailWork::Chalk { stroke: 1, colour: 0, at: String::new() }).unwrap_err(), "in_the_cart");
        assert_eq!(work(&mut r, B, JailWork::Toy { which: 0 }).unwrap_err(), "in_the_cart");
        r.pair_step();
        assert_eq!(r.jail.work.pair.holder, 0, "what he held hangs loose");
    }
    /// With a way out open his pointing is the only sign of it, and the guard's nap the only chance.
    #[test]
    fn it_comes_without_a_sign_while_there_is_a_way_out() {
        for open in [false, true] {
            let mut r = mine(2);
            r.jail.escape.allowed = open;
            let tick = r.tick;
            r.jail.work.guard_do(tick, Guard::Nod, 0);
            block(&mut r);
            assert_eq!(r.jail.work.mouse.state == Mouse::Point, !open);
            assert_eq!(r.jail.work.guard.state == Guard::Nod, open);
            assert_eq!(told(&r, "block"), 1);
        }
    }
    #[test]
    fn he_walks_away_and_another_takes_it() {
        let mut r = mine(3);
        block(&mut r);
        hold(&mut r, A, true).unwrap();
        assert_eq!(hold(&mut r, 3, true).unwrap_err(), "wedge_taken");
        stand(&mut r, A, 4., 0.);
        run(&mut r, 0.1);
        assert_eq!((r.jail.work.pair.holder, told(&r, "dzing")), (0, 0));
        hold(&mut r, 3, true).unwrap();
        r.quest_command(HOST, QuestCommand::JailFree { actor: 3 }).unwrap();
        run(&mut r, 0.1);
        assert_eq!(r.jail.work.pair.holder, 0, "set free in the middle of it");
    }
    /// As far away as the mod offers it (2.5 m before the front, which stands .26 out of the wall), and not from across the mine.
    #[test]
    fn it_is_in_reach_wherever_the_mod_offers_it() {
        let mut r = mine(2);
        block(&mut r);
        let at = prison_plan().faces[1].at;
        for side in [-1.2, 0., 1.2f32] {
            let off = (2.5f32 * 2.5 - side * side - 0.35 * 0.35).sqrt() + 0.26;
            stand(&mut r, A, at[0] + side, at[2] - off);
            hold(&mut r, A, true).unwrap_or_else(|e| panic!("{e} from {side} {off}"));
            run(&mut r, 0.2);
            assert_eq!(r.jail.work.pair.holder, A);
            strike(&mut r, B, false).unwrap();
            run(&mut r, WEDGE_KEPT + 0.5);
            assert_eq!(r.jail.work.pair.holder, 0);
        }
        stand(&mut r, A, at[0], at[2] - 4.);
        assert_eq!(hold(&mut r, A, true).unwrap_err(), "out_of_reach");
    }
    /// The holder's connection dies: for half a minute his figure stands there, then he is gone, then he is back.
    #[test]
    fn a_lost_holder_does_not_keep_it_and_stays_a_finder() {
        let mut r = mine(3);
        let key = |n: i32| format!("{n:032x}");
        r.players.get_mut(&A).unwrap().back = key(A);
        block(&mut r);
        hold(&mut r, A, true).unwrap();
        run(&mut r, 1.);
        strike(&mut r, B, false).unwrap();
        run(&mut r, WEDGE_KEPT - 1.);
        assert_eq!((r.jail.work.pair.holder, hold(&mut r, 3, true).unwrap_err()), (A, "wedge_taken".into()));
        run(&mut r, 1.2);
        assert_eq!((r.jail.work.pair.holder, told(&r, "dzing")), (0, 0));
        hold(&mut r, 3, true).unwrap();
        run(&mut r, WEDGE_KEPT + 2.);
        assert_eq!(r.jail.work.pair.holder, 3, "while it is set nobody takes it from him");
        r.leave_lost(A).unwrap();
        strike(&mut r, B, false).unwrap();
        assert!(r.join_back(9, "guest1".into(), Some(key(99)), Some(key(A))).unwrap());
        run(&mut r, 0.5);
        assert!(r.is_jailed(9) && r.jail.work.pair.points == 6, "nothing of the work is lost");
        stand(&mut r, 9, -5.1, 4.6);
        hold(&mut r, 3, false).unwrap();
        run(&mut r, WEDGE_KEPT);
        for _ in 0..30 {
            hold(&mut r, 9, true).unwrap();
            run(&mut r, 0.6);
            strike(&mut r, B, false).unwrap();
            if r.jail.work.pair.down > 0 {
                break;
            }
            run(&mut r, 0.6);
        }
        let names = vec!["guest1".to_string(), "guest2".into(), "guest3".into()];
        assert_eq!(r.jail.finds.big.values().collect::<Vec<_>>(), [&names], "each of them once");
        let saved = serde_json::to_string(&r.mine_saved()).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&saved).unwrap()));
        assert_eq!(again.jail.finds.big, r.jail.finds.big, "and after a restart");
    }
    #[test]
    fn unwanted_it_goes_back_and_begun_it_waits() {
        let mut r = mine(2);
        block(&mut r);
        run(&mut r, BLOCK_WAITS + 0.2);
        assert!(r.jail.work.event.what == Happening::Nothing);
        assert!(r.jail.work.pair_due > r.tick && r.jail.finds.big.is_empty());
        block(&mut r);
        run(&mut r, BLOCK_WAITS - 5.);
        hold(&mut r, A, true).unwrap();
        strike(&mut r, B, false).unwrap();
        run(&mut r, BLOCK_KEPT - 2.);
        assert!(r.jail.work.event.what == Happening::Block(1), "somebody is at it");
        run(&mut r, 3.);
        assert!(r.jail.work.event.what == Happening::Nothing);
        assert_eq!(hold(&mut r, A, true).unwrap_err(), "no_block");
    }
    /// Half an hour with two at work, and with one alone.
    #[test]
    fn it_comes_now_and_then_and_only_for_two() {
        for two in [true, false] {
            let mut r = mine(if two { 2 } else { 1 });
            r.jail.inside.values_mut().for_each(|s| s.until = u64::MAX);
            r.jail.work.event = Event { due: r.tick, ..Default::default() };
            let (mut began, mut others, mut last) = (Vec::new(), 0, Happening::Nothing);
            for step in 0..crate::ticks(1800.) {
                if step % 50 == 0 {
                    r.jail.work.worked = r.tick;
                    r.jail.work.rows.insert(1, (3, r.tick, 0));
                }
                r.step();
                let now = r.jail.work.event.what;
                if now != Happening::Nothing && last == Happening::Nothing {
                    match now {
                        Happening::Block(face) => {
                            assert!(BLOCK_FACES.contains(&face));
                            began.push(r.tick);
                        }
                        _ => others += 1,
                    }
                }
                last = now;
            }
            assert!(others > 4, "the others still come: {others}");
            if two {
                assert!((2..=8).contains(&began.len()), "{} in half an hour", began.len());
                assert!(began.windows(2).all(|p| p[1] - p[0] >= span(BLOCK_SPURNED)));
            } else {
                assert!(began.is_empty());
            }
        }
    }
    #[test]
    fn each_of_the_five_comes_once_and_then_coal() {
        let mut r = mine(2);
        for n in 0..6 {
            block(&mut r);
            assert!(together(&mut r, 0.62, 30) > 0);
            assert_eq!(r.jail.finds.big.len(), (n + 1).min(5));
            if n == 5 {
                assert_eq!(r.jail.work.pair.kind, None);
            }
            run(&mut r, BLOCK_FALLS + 0.2);
        }
        let coal = r.jail.work.cart.load.len() + r.jail.work.slides.heaps.iter().map(Vec::len).sum::<usize>();
        assert!(coal >= 6, "{coal}");
        let saved = r.mine_saved();
        let text = serde_json::to_string(&saved).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&text).unwrap()));
        assert_eq!(again.jail.finds.big, r.jail.finds.big);
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        assert_eq!(r.jail.finds.big.len(), 5, "they furnish the mine for good");
        // A save of the world before knows nothing of them, one of a later world more.
        let mut old = mine(1);
        old.mine_restore(Some(serde_json::from_str(r#"{"shelf":[[3,"x"]],"crowned":false,"steps":1,"walls":[],"rounds":0}"#).unwrap()));
        assert!(old.jail.finds.big.is_empty());
        old.mine_restore(Some(serde_json::from_str(r#"{"big":[[2,["a","b"]],[77,["c"]]]}"#).unwrap()));
        assert_eq!(old.jail.finds.big.keys().copied().collect::<Vec<_>>(), [2]);
    }
    #[test]
    fn the_five_do_something_one_at_a_time() {
        let mut r = mine(2);
        let toy = |r: &mut Room, who: i32, which: u8| work(r, who, JailWork::Toy { which });
        assert_eq!(toy(&mut r, A, 0).unwrap_err(), "no_toy");
        for k in 0..BIGS {
            r.jail.finds.big.insert(k, vec!["guest1".into()]);
        }
        assert_eq!(toy(&mut r, A, 0).unwrap_err(), "out_of_reach");
        let go = |r: &mut Room, who: i32, which: usize| { let at = duo_plan().big[which]; stand(r, who, at[0] - at[0].signum() * 1.0, at[2]); run(r, 0.6); };
        go(&mut r, A, 0);
        toy(&mut r, A, 0).unwrap();
        go(&mut r, B, 4);
        assert_eq!(toy(&mut r, B, 4).unwrap_err(), "toy_busy", "the music box plays");
        go(&mut r, B, 3);
        toy(&mut r, B, 3).unwrap();
        go(&mut r, B, 1);
        toy(&mut r, B, 1).unwrap();
        assert!(r.jail.finds.star && r.mine_saved().star);
        assert_eq!(r.snapshot()["jail"]["toys"].as_object().unwrap().len(), 2);
        run(&mut r, 25.);
        assert!(r.jail.work.toys.is_empty());
        r.toy_sounds(HORN, 0);
        assert!(r.jail.work.toys.contains_key(&HORN), "by itself when a cart is tipped");
    }
    #[test]
    fn the_heart_comes_first() {
        let mut r = mine(2);
        block(&mut r);
        r.jail.finds.steps = HEART_STEPS;
        r.heart_opens(Vector::new(0., 1.2, 6.4), A);
        run(&mut r, 0.2);
        assert!(!matches!(r.jail.work.event.what, Happening::Block(_)));
        assert!(r.block_place().is_none());
    }
}
