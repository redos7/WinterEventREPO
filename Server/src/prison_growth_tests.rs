#[cfg(test)]
mod prison_growth_tests {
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
        r.jail.work.faces = [0; 8];
        for actor in 1..=guests {
            stand(&mut r, actor, prison_plan().faces[3].at[0] + 0.5 * actor as f32 - 0.5, 4.6);
        }
        let tick = r.tick;
        r.jail.work.cart.set(tick, prison_plan().faces[3].at[0] + 6.85, Ride::Roll { v: 0., to: 0. });
        r
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let at = r.map.point(PRISON_AT) + Vector::new(x, 0.9, z);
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
    fn hit(r: &mut Room, actor: i32, glint: bool) {
        r.jail_work(actor, JailWork::Strike { face: Some(3), full: true, clean: false, glint, at: [0.1, 0.1] }).unwrap();
    }
    fn told(r: &Room, what: &str) -> Value {
        r.snapshot()["jail"][what].clone()
    }
    /// A cart with so much in it goes up and is empty again; `by` has pushed it.
    fn tip(r: &mut Room, lumps: usize, by: i32) {
        let (tick, end) = (r.tick, rail_length());
        r.jail.work.cart.load = vec![0; lumps];
        r.jail.work.things.pushers.insert(by);
        r.jail.work.cart.poured = false;
        r.jail.work.cart.set(tick, end, Ride::Tip);
        run(r, TIP_DONE + 0.1);
    }

    #[test]
    fn the_cart_grows_with_every_load_and_keeps_it_from_evening_to_evening() {
        let mut r = mine(1);
        for n in 1..=22u32 {
            tip(&mut r, 1, 1);
            assert_eq!(told(&r, "carts"), json!([n, cart_step(n)]));
            assert_eq!(news(&r, "cartgrown"), CART_GROWS.contains(&n) as usize, "{n}");
            assert_eq!(r.cart_holds(), if n >= 14 { 8 } else { 6 });
            run(&mut r, 1.);
        }
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert_eq!(r.jail.finds.growth, SavedGrowth { carts: 22, ..Default::default() });
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&serde_json::to_string(&r.mine_saved()).unwrap()).unwrap()));
        assert_eq!(again.jail.finds.growth.carts, 22);
        assert!(!serde_json::to_string(&mine(1).mine_saved()).unwrap().contains("growth"), "nothing new in the file before there is something");
    }
    #[test]
    fn with_greased_wheels_a_shove_carries_the_cart_further() {
        let rolls = |carts: u32| {
            let mut r = mine(1);
            r.jail.finds.growth.carts = carts;
            stand(&mut r, 1, 6., 0.);
            let tick = r.tick;
            r.jail.work.cart.load = vec![0];
            r.jail.work.cart.pushed = tick;
            r.jail.work.cart.set(tick, 1., Ride::Roll { v: 2., to: 2. });
            run(&mut r, 6.);
            let (at, pace) = r.jail.work.cart.at(r.tick);
            assert_eq!(pace, 0., "it comes to rest");
            at - 1.
        };
        let (dry, greased) = (rolls(7), rolls(8));
        assert!((2.5..3.5).contains(&dry) && (4.5..5.5).contains(&greased), "{dry} m, greased {greased} m");
    }
    #[test]
    fn eight_lumps_count_for_what_they_are() {
        let mut r = mine(1);
        r.jail.finds.growth.carts = 14;
        let left = |r: &Room| (r.jail.inside[&1].until, r.jail.inside[&1].cut);
        let (until, _) = left(&r);
        r.jail.work.hopper = 5;
        tip(&mut r, 8, 1);
        run(&mut r, 5.);
        assert_eq!((r.jail.work.hopper, left(&r)), (1, (until - 2 * span(15.), 2 * span(15.))), "thirteen: twice six and one over");
        tip(&mut r, 8, 1);
        run(&mut r, 5.);
        assert_eq!((r.jail.work.hopper, left(&r).1), (3, 3 * span(15.)));
    }
    #[test]
    fn who_pushed_three_carts_has_a_lamp_and_only_this_evening() {
        let mut r = mine(2);
        for n in 1..=3 {
            assert_eq!(told(&r, "lamps"), json!([]), "after {}", n - 1);
            tip(&mut r, 2, 1);
        }
        assert_eq!((told(&r, "lamps"), news(&r, "lamp")), (json!([1]), 1));
        // Pushing an empty cart about counts for nothing.
        let (x, z) = (prison_plan().faces[3].at[0], 5.3);
        r.jail.work.things.pushers.clear();
        let tick = r.tick;
        r.jail.work.cart.set(tick, x + 6.85, Ride::Roll { v: 0., to: 0. });
        r.jail.work.cart.load.clear();
        stand(&mut r, 2, x - 1.1, z);
        for seq in 1..=40 {
            r.input(2, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.jail.work.things.pushers.is_empty());
        r.jail.work.cart.load = vec![0; 2];
        for seq in 41..=80 {
            r.input(2, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.jail.work.things.pushers.contains(&2), "and a loaded one does");
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert!(r.jail.finds.growth.people.is_empty());
    }
    #[test]
    fn every_fourth_collapse_leaves_a_firecracker_and_it_harms_nobody() {
        let mut r = mine(2);
        assert_eq!(r.jail_work(1, JailWork::Cracker { face: 3 }).unwrap_err().to_string(), "empty_pocket");
        for n in 1..=12 {
            r.jail.work.slides.charged.insert(1);
            hit(&mut r, 1, false);
            r.jail.work.cart.load.clear();
            run(&mut r, 1.5);
            r.jail.work.cart.load.clear();
            r.jail.work.slides.heaps = Default::default();
            assert_eq!(told(&r, "pocket")["1"].as_u64().unwrap_or(0), [0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 2][n - 1], "{n}");
        }
        assert_eq!(r.jail_work(1, JailWork::Cracker { face: 7 }).unwrap_err().to_string(), "out_of_reach");
        // With a charged pick and a row in hand: both are still there after the bang.
        r.jail.work.slides.charged.insert(1);
        r.jail.work.rows.insert(1, (3, r.tick, 5));
        let (blocks, left) = (r.jail.finds.blocks["guest1"], r.jail.inside[&1].until);
        stand(&mut r, 2, 6., 0.);
        // From the far side of the crack, as far away as the mod still offers it.
        stand(&mut r, 1, prison_plan().faces[3].at[0] + CRACK_BESIDE + 1.6, 4.4);
        r.jail_work(1, JailWork::Cracker { face: 3 }).unwrap();
        stand(&mut r, 1, prison_plan().faces[3].at[0], 4.6);
        assert_eq!((news(&r, "fuse"), told(&r, "fuses")[0][0].clone()), (1, json!(3)));
        assert_eq!(r.jail_work(1, JailWork::Cracker { face: 2 }).unwrap_err().to_string(), "too_soon", "one at a time");
        run(&mut r, CRACKER_BURNS + 0.05);
        assert_eq!((news(&r, "bang"), r.jail.finds.blocks["guest1"], told(&r, "pocket")["1"].clone()), (1, blocks + 3, json!(1)));
        assert!(r.jail.work.slides.charged.contains(&1) && r.jail.work.rows[&1].2 == 5);
        let soot = told(&r, "soot");
        assert!(soot["1"].as_u64().unwrap() > r.tick && soot["2"].is_null(), "{soot}");
        let guard = r.jail.work.guard;
        assert!(guard.state == Guard::Stamp || guard.next.is_some_and(|n| n.0 == Guard::Stamp), "he comes to look");
        run(&mut r, 2.);
        assert_eq!(r.jail.work.cart.load.len(), 6);
        assert_eq!(r.jail.inside[&1].until, left, "it takes nothing off by itself");
        assert_eq!(r.jail.finds.growth.people["guest1"].falls, 0, "and is no step to the next one");
        run(&mut r, SOOT_LASTS);
        assert_eq!(told(&r, "soot"), json!({}));
    }
    #[test]
    fn the_hearts_pick_is_for_those_who_were_there() {
        let mut r = mine(2);
        r.jail.finds.steps = HEART_STEPS;
        r.heart_ripens();
        hit(&mut r, 1, false);
        assert_eq!((r.pick_of(1), r.pick_of(2), r.glints_needed(2)), (4, 4, CHARGED_BY - 2));
        run(&mut r, HEART_OPEN + 1.);
        let mut late = mine(3);
        late.mine_restore(Some(r.mine_saved()));
        assert_eq!((late.pick_of(1), late.pick_of(3)), (4, 0));
        // It holds as many charms as one's own pick has grown for, no more.
        assert!(late.jail.finds.charms.is_empty());
        late.pick_grows(1, 3, Vector::ZERO);
        assert_eq!((late.pick_of(1), late.jail.finds.charms["guest1"].offer.len()), (4, 3));
        late.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert_eq!(late.pick_of(1), 0);
    }
    #[test]
    fn the_slate_of_the_day_and_the_canary() {
        let mut r = mine(2);
        assert_eq!((told(&r, "day"), told(&r, "canary")), (json!([["", 0], ["", 0], ["", 0]]), json!(-2)));
        for n in 0..4 {
            r.jail.work.faces[3] = 0;
            hit(&mut r, 2, n > 0);
            run(&mut r, 1.);
        }
        r.pick_grows(1, 5, Vector::ZERO);
        r.pick_grows(2, 4, Vector::ZERO);
        r.jail.work.slides.charged.insert(1);
        hit(&mut r, 1, false);
        let day = told(&r, "day");
        assert_eq!((day[0].clone(), day[1].clone(), day[2][0].clone()), (json!(["guest1", 8]), json!(["guest2", 3]), json!("guest1")));
        assert!((240..420).contains(&day[2][1].as_u64().unwrap()));
        r.jail.finds.shelf = (0..10).map(|k| (k, "x".to_string())).collect();
        assert_eq!(told(&r, "canary"), json!(-1));
        r.jail.finds.hearts[6] = Some(11);
        assert_eq!(told(&r, "canary"), json!(6));
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert_eq!(told(&r, "day")[0], json!(["", 0]));
    }
    /// A server that went down and came up again: the ledger's side file and the sentences.
    fn restarted(r: &Room, names: &[&str]) -> Room {
        let mut n = prison_tests::evening(0);
        n.mine_restore(Some(serde_json::from_str(&serde_json::to_string(&r.mine_saved()).unwrap()).unwrap()));
        n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
        for (i, name) in names.iter().enumerate() {
            n.join(i as i32 + 1, name.to_string()).unwrap();
        }
        run(&mut n, 0.2);
        n
    }
    fn a_rich_pick(r: &mut Room) -> (SavedCharms, SavedGrown) {
        r.jail.finds.blocks.insert("guest1".into(), 20);
        r.jail.finds.charms.insert("guest1".into(), SavedCharms { has: vec![CHARM_BELL, CHARM_ICICLE], offer: vec![CHARM_FOX, CHARM_SPARK, CHARM_RING] });
        r.jail.finds.growth.people.insert("guest1".into(), SavedGrown { carts: 4, falls: 2, pocket: 1, heart: true });
        r.jail.finds.edits += 1;
        (r.jail.finds.charms["guest1"].clone(), r.jail.finds.growth.people["guest1"].clone())
    }
    #[test]
    fn a_lost_connection_takes_nothing_of_ones_own() {
        let mut r = mine(2);
        let (charms, grown) = a_rich_pick(&mut r);
        r.players.get_mut(&1).unwrap().back = "a".repeat(32);
        r.leave_lost(1).unwrap();
        run(&mut r, 1.);
        assert!(told(&r, "charms")["1"].is_null() && told(&r, "lamps") == json!([]), "nobody holds that pick meanwhile");
        // Under another number, as the adapter may give them.
        assert!(r.join_back(7, "guest1".into(), Some("b".repeat(32)), Some("a".repeat(32))).unwrap());
        run(&mut r, 0.2);
        assert!(r.is_jailed(7));
        assert_eq!((&r.jail.finds.charms["guest1"], &r.jail.finds.growth.people["guest1"]), (&charms, &grown));
        assert_eq!((told(&r, "charms")["7"].clone(), told(&r, "hooks")["7"].clone()), (json!(charms.has), json!(charms.offer)));
        assert_eq!((told(&r, "lamps"), told(&r, "pocket")["7"].clone()), (json!([7]), json!(1)));
    }
    #[test]
    fn a_restart_of_the_server_takes_nothing_of_ones_own() {
        let mut r = mine(2);
        let (charms, grown) = a_rich_pick(&mut r);
        let n = restarted(&r, &["guest1"]);
        assert!(n.is_jailed(1), "the sentence goes on");
        assert_eq!((&n.jail.finds.charms["guest1"], &n.jail.finds.growth.people["guest1"]), (&charms, &grown));
        assert_eq!((told(&n, "charms")["1"].clone(), told(&n, "hooks")["1"].clone(), told(&n, "lamps")), (json!(charms.has), json!(charms.offer), json!([1])));
        assert_eq!((n.pick_of(1), n.pick_grown(1)), (4, 3), "and the pick of the heart");
    }
}
