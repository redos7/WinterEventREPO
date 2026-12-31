#[cfg(test)]
mod prison_life_tests {
    use super::prison_tests::{evening, jail, run, HOST};
    use super::*;

    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn block(r: &Room) -> Value {
        r.snapshot()["jail"].clone()
    }
    fn local(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point(PRISON_AT)
    }
    fn visit(r: &mut Room, actor: i32, whom: i32) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailVisit { actor: whom })
    }
    fn work(r: &mut Room, actor: i32, k: JailWork) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailWork { k })
    }
    fn why(what: Result<()>) -> String {
        what.expect_err("should have been refused").to_string()
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
    }
    /// Their game says where they look, as it does many times a second.
    fn look(r: &mut Room, actor: i32, yaw: f32, pitch: f32) {
        let seq = r.players[&actor].last_seq + 1;
        r.input(actor, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
    }
    fn looking(r: &mut Room, actor: i32, yaw: f32, pitch: f32, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            look(r, actor, yaw, pitch);
            r.step();
        }
    }
    /// With a full cup in the hand, wherever they stand.
    fn cup(r: &mut Room, actor: i32) -> usize {
        look(r, actor, 0., 0.);
        let prop = r.drinks[2].prop;
        let at = r.eye(&r.players[&actor]) + Vector::Z * 0.8;
        r.thing_put(prop, at, true);
        r.prop_grab(actor, prop, None).unwrap();
        prop
    }
    fn at(r: &Room, prop: usize) -> Vector {
        r.physics.bodies[r.props[prop].body].translation() - r.map.point(PRISON_AT)
    }

    #[test]
    fn the_robe_is_on_for_the_sentence_and_what_was_under_it_comes_back() {
        let mut r = evening(2);
        r.action(1, Action::Costume { preset: 7 }).unwrap();
        let before = row(&r, 1);
        assert!(before.get("robe").is_none(), "nobody's row speaks of it before they have had it on");
        jail(&mut r, 1, 60).unwrap();
        let (on, n) = (row(&r, 1), row(&r, 1)["robe"].as_u64().unwrap());
        assert!((10..100).contains(&n) && on["costume"] == before["costume"] && row(&r, 2).get("robe").is_none());
        // Another choice made in there is kept for afterwards.
        r.action(1, Action::Costume { preset: 9 }).unwrap();
        assert_eq!((row(&r, 1)["robe"].as_u64(), row(&r, 1)["costume"].as_u64()), (Some(n), Some(9)));
        // Freed, sat out, reset by the host: off each time, and the choice stands.
        for way in 0..3 {
            match way {
                0 => r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap(),
                1 => run(&mut r, 61.),
                _ => r.quest_command(HOST, QuestCommand::Reset).unwrap(),
            }
            assert_eq!((row(&r, 1)["robe"].as_u64(), row(&r, 1)["costume"].as_u64()), (Some(0), Some(9)), "way {way}");
            run(&mut r, 0.1);
            jail(&mut r, 1, 60).unwrap();
            assert_eq!(row(&r, 1)["robe"].as_u64(), Some(n), "always the same number");
        }
    }
    #[test]
    fn it_is_on_again_after_coming_back_and_gone_with_the_world() {
        let mut r = evening(1);
        jail(&mut r, 1, 300).unwrap();
        let n = row(&r, 1)["robe"].clone();
        r.leave(1).unwrap();
        r.join(7, "guest1".into()).unwrap();
        run(&mut r, 0.2);
        assert_eq!(row(&r, 7)["robe"], n);
        let saved = serde_json::to_string(&r.saved()).unwrap();
        assert!(!saved.contains("robe") && !saved.contains("guests"));
        let mut again = Room::restore(serde_json::from_str(&saved).unwrap(), r.map.clone(), 8).unwrap();
        again.join(1, "guest1".into()).unwrap();
        assert!(row(&again, 1).get("robe").is_none());
    }
    #[test]
    fn a_host_suit_and_its_passives_wait_under_it() {
        let mut r = evening(1);
        r.players.get_mut(&1).unwrap().finery_on = PASSIVE_LIGHTS;
        run(&mut r, 0.1);
        assert_eq!(r.passive(1), PASSIVE_LIGHTS);
        jail(&mut r, 1, 60).unwrap();
        run(&mut r, 0.1);
        assert_eq!(r.passive(1), 0);
        r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.1);
        assert_eq!(r.passive(1), PASSIVE_LIGHTS);
    }

    #[test]
    fn a_friend_comes_to_the_bars_and_goes_back_to_where_they_stood() {
        let mut r = evening(2);
        jail(&mut r, 1, 300).unwrap();
        let before = r.physics.bodies[r.players[&2].body].translation();
        assert_eq!(why(visit(&mut r, 2, HOST)), "not_jailed");
        visit(&mut r, 2, 1).unwrap();
        run(&mut r, 1.);
        assert!(local(&r, 2).z < -4.2 && r.jail_guest(2) && !r.is_jailed(2), "{:?}", local(&r, 2));
        // One place for voices, and nobody's robe.
        assert!(row(&r, 2)["wing"] == row(&r, 1)["wing"] && row(&r, 2).get("robe").is_none());
        assert_eq!(block(&r)["guests"], json!({"2": 1}));
        assert_eq!(why(visit(&mut r, 1, 0)), "jailed", "a visit is no way out");
        visit(&mut r, 2, 0).unwrap();
        run(&mut r, 0.3);
        assert!((r.physics.bodies[r.players[&2].body].translation() - before).length() < 0.3 && !r.players[&2].mine);
        assert_eq!(why(visit(&mut r, 2, 0)), "not_visiting");
    }
    #[test]
    fn four_friends_and_a_host_find_room_and_a_fifth_does_not() {
        let mut r = evening(6);
        jail(&mut r, 1, 300).unwrap();
        for a in 2..=5 {
            visit(&mut r, a, 1).unwrap();
            run(&mut r, 0.2);
        }
        assert_eq!(why(visit(&mut r, 6, 1)), "visit_full");
        r.quest_command(HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        run(&mut r, 1.);
        for a in [2, 3, 4, 5, HOST] {
            assert!(local(&r, a).z < -4.2 && (0.5..1.2).contains(&local(&r, a).y), "{a}: {:?}", local(&r, a));
            for b in [2, 3, 4, 5, HOST] {
                assert!(a == b || (local(&r, a) - local(&r, b)).length() > 0.5, "{a} stands in {b}");
            }
        }
        assert_eq!(block(&r)["guests"].as_object().unwrap().len(), 4, "a host who looks in takes no friend's place");
        // One leaves, and there is room again.
        r.leave(3).unwrap();
        run(&mut r, 0.1);
        visit(&mut r, 6, 1).unwrap();
    }
    #[test]
    fn they_go_home_when_the_one_they_came_to_is_out() {
        let mut r = evening(4);
        jail(&mut r, 1, 300).unwrap();
        jail(&mut r, 2, 300).unwrap();
        visit(&mut r, 3, 1).unwrap();
        visit(&mut r, 4, 2).unwrap();
        r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 1.);
        assert!(r.jail_guest(3), "a moment to see the door open");
        run(&mut r, 1.);
        assert!(!r.players[&3].mine && r.jail_guest(4));
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        run(&mut r, 0.2);
        assert!(!r.players[&4].mine && r.jail.life.guests.is_empty());
    }
    #[test]
    fn nobody_who_is_busy_can_come() {
        let mut r = evening(4);
        jail(&mut r, 1, 300).unwrap();
        r.players.get_mut(&2).unwrap().role.at_desk = true;
        assert_eq!(why(visit(&mut r, 2, 1)), "visit_busy");
        r.microphone_owner = 3;
        assert_eq!(why(visit(&mut r, 3, 1)), "visit_busy");
        r.quest_command(HOST, QuestCommand::Assign { actor: 4, team: 1 }).unwrap();
        r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
        assert_eq!(why(visit(&mut r, 4, 1)), "visit_busy");
        assert!(r.players[&4].wing.is_some() && r.jail.life.guests.is_empty());
    }
    #[test]
    fn a_friend_touches_nothing_of_the_mine() {
        let mut r = evening(2);
        jail(&mut r, 1, 300).unwrap();
        visit(&mut r, 2, 1).unwrap();
        run(&mut r, 0.3);
        for k in [JailWork::Pick { on: true }, JailWork::Lever, JailWork::Pipe { pipe: 0 }, JailWork::Shake, JailWork::Talk, JailWork::Dice] {
            assert_eq!(why(work(&mut r, 2, k.clone())), "not_jailed", "{k:?}");
        }
        let lump = r.coal_take(0.15, r.map.point(PRISON_AT) + Vector::new(0.4, 0.2, -3.6), Vector::ZERO).unwrap();
        let prop = r.snow.lumps[lump].prop;
        look(&mut r, 2, 0., 20.);
        for action in [Action::PropGrab { prop, point: None }, Action::SnowMake, Action::Sit { seat: 0 }, Action::QuestPress { button: 0, begun: None, attempt: None }] {
            assert_eq!(r.action(2, action.clone()).unwrap_err(), "visiting", "{action:?}");
        }
    }
    #[test]
    fn a_mug_comes_along_goes_through_the_hatch_and_is_drunk_inside() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        let mug = cup(&mut r, 2);
        run(&mut r, 0.1);
        visit(&mut r, 2, 1).unwrap();
        looking(&mut r, 2, 0., 0., 0.2);
        assert!(block(&r)["handed"].as_array().unwrap().iter().any(|h| h[0] == 2 && h[1] == mug as u64), "their game is told to take it up again");
        r.prop_grab(2, mug, None).unwrap();
        // Before the hatch, looking at it.
        let [x, _, _] = prison_plan().life.shelf;
        stand(&mut r, 2, x, -5.35);
        looking(&mut r, 2, 0., 0., 1.);
        assert!(r.jail.life.parcel.is_some_and(|p| p.prop == mug && p.by == 2) && r.players[&2].grab.is_none(), "{:?}", at(&r, mug));
        assert!(at(&r, mug).z < -4.2, "not inside before he has had his nose to it");
        let mut sniffed = false;
        for _ in 0..crate::ticks(6.) {
            r.step();
            sniffed |= r.jail.work.guard.state == Guard::Look && r.jail.work.guard.target == PARCEL && {
                // Beside her, not in her face; near enough to smell it.
                let ([gx, gz], me) = (r.jail.work.guard_at(r.tick), local(&r, 2));
                assert!((gx - me.x).hypot(gz - me.z) > 0.8 && (gx - x).abs() < 1.8, "he stands at {gx},{gz}, she at {me:?}");
                true
            };
        }
        assert!(sniffed && r.jail.life.parcel.is_none() && at(&r, mug).z > -4.2, "{:?}", at(&r, mug));
        assert_eq!(r.drinks[2].sips, CUP_SIPS, "not a drop lost on the way");
        stand(&mut r, 1, x, -2.9);
        looking(&mut r, 1, 180., 10., 0.3);
        r.action(1, Action::PropGrab { prop: mug, point: None }).unwrap();
        looking(&mut r, 1, 180., 0., 0.3);
        r.action(1, Action::DrinkSip { drink: 2, gulp: false }).unwrap();
        assert!(r.jail.life.shelf.iter().all(Option::is_none) && r.drinks[2].sips == CUP_SIPS - 1);
    }
    #[test]
    fn a_mug_nobody_takes_goes_back_and_nothing_is_left_when_all_are_out() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        visit(&mut r, 2, 1).unwrap();
        let mug = r.drinks[2].prop;
        r.jail.life.shelf[0] = Some((mug, r.tick));
        r.thing_put(mug, r.map.point(PRISON_AT) + Vector::new(0.4, 1.05, -3.96), false);
        run(&mut r, HATCH_KEEPS + 0.5);
        assert!(r.jail.life.shelf[0].is_none() && (r.physics.bodies[r.props[mug].body].translation() - r.props[mug].home.translation).length() < 0.3);
        r.jail.life.shelf[1] = Some((mug, r.tick));
        r.thing_put(mug, r.map.point(PRISON_AT) + Vector::new(0.4, 1.05, -3.96), false);
        r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 3.);
        assert!(r.jail.life.shelf[1].is_none() && (r.physics.bodies[r.props[mug].body].translation() - r.props[mug].home.translation).length() < 0.3);
    }
    #[test]
    fn a_mug_goes_back_home_with_the_friend_who_brought_it() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        visit(&mut r, 2, 1).unwrap();
        looking(&mut r, 2, 0., 0., 0.3);
        let mug = cup(&mut r, 2);
        visit(&mut r, 2, 0).unwrap();
        looking(&mut r, 2, 0., 0., 0.2);
        let far = (r.physics.bodies[r.props[mug].body].translation() - r.physics.bodies[r.players[&2].body].translation()).length();
        assert!(far < 1.8 && !r.players[&2].mine && r.jail.life.carried.len() == 1, "{far}");
        // The hand does not close: it stands upright on the floor, full.
        looking(&mut r, 2, 0., 0., 2.);
        let body = &r.physics.bodies[r.props[mug].body];
        assert!(r.jail.life.carried.is_empty() && (*body.rotation() * Vector::Y).y > 0.95 && body.linvel().length() < 0.1 && r.drinks[2].sips == CUP_SIPS);
    }
    #[test]
    fn gingerbread_from_the_tin_is_handed_in_and_eaten_in_three_bites() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        visit(&mut r, 2, 1).unwrap();
        looking(&mut r, 2, 180., 0., 0.3);
        let [x, _, z] = prison_plan().life.tin;
        stand(&mut r, 2, x, z + 1.);
        looking(&mut r, 2, 180., 10., 0.3);
        let (lump, prop) = r.jail.life.treats.keys().map(|l| (*l, r.snow.lumps[*l].prop)).next().unwrap();
        assert_eq!(block(&r)["treats"], json!({lump.to_string(): 0}));
        assert!(!r.coal_lumps().contains(&lump), "it is no coal");
        assert!(r.jail.life.tin == Some(lump) && r.physics.bodies[r.snow_body(lump)].is_fixed(), "it waits on the tin");
        r.action(2, Action::PropGrab { prop, point: None }).unwrap();
        stand(&mut r, 2, prison_plan().life.shelf[0], -5.35);
        looking(&mut r, 2, 0., 0., 7.);
        assert!(at(&r, prop).z > -4.2, "{:?}", at(&r, prop));
        stand(&mut r, 1, prison_plan().life.shelf[0], -2.9);
        looking(&mut r, 1, 180., 10., 0.3);
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        for bite in 0..3 {
            assert!(r.jail.life.treats.contains_key(&lump), "bite {bite}");
            work(&mut r, 1, JailWork::Bite).unwrap();
            assert_eq!(why(work(&mut r, 1, JailWork::Bite)), "too_soon");
            looking(&mut r, 1, 180., 0., 0.5);
        }
        assert!(r.players[&1].grab.is_none() && r.jail.life.treats.keys().all(|l| r.jail.life.tin == Some(*l)), "eaten; what there is stands on the tin again");
    }
    #[test]
    fn gingerbread_does_not_leave_the_mine_and_is_tidied() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        visit(&mut r, 2, 1).unwrap();
        let [x, _, z] = prison_plan().life.tin;
        // Taken and let fall, one after another.
        for _ in 0..6 {
            stand(&mut r, 2, x, z + 1.);
            looking(&mut r, 2, 180., 10., 2.8);
            if let Some(lump) = r.jail.life.tin {
                r.action(2, Action::PropGrab { prop: r.snow.lumps[lump].prop, point: None }).unwrap();
                looking(&mut r, 2, 180., 10., 0.2);
                r.action(2, Action::PropRelease).unwrap();
            }
        }
        assert!(r.jail.life.treats.len() == TREATS_MOST);
        let lump = *r.jail.life.treats.keys().next_back().unwrap();
        let prop = r.snow.lumps[lump].prop;
        looking(&mut r, 2, 0., 40., 0.5);
        let _ = r.action(2, Action::PropGrab { prop, point: None });
        visit(&mut r, 2, 0).unwrap();
        run(&mut r, 0.5);
        assert!(r.jail.life.carried.is_empty() && r.players[&2].grab.is_none());
        run(&mut r, TREAT_LIES + 1.);
        assert!(r.jail.life.treats.is_empty());
    }
    #[test]
    fn the_nutcracker_keeps_his_rounds_while_a_friend_is_there() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        visit(&mut r, 2, 1).unwrap();
        let (mut walked, mut looked) = (0, 0);
        let mut seen = std::collections::BTreeMap::new();
        for _ in 0..crate::ticks(400.) {
            r.step();
            r.jail.work.worked = r.tick;
            let g = &r.jail.work.guard;
            walked += (g.state == Guard::Walk) as u32;
            looked += (g.state == Guard::Look && g.target == 2) as u32;
            *seen.entry(format!("{:?} {}", g.state, g.target)).or_insert(0) += 1;
        }
        assert!(walked > crate::ticks(80.) as u32 && looked > 0, "walked {walked} looked {looked} {seen:?} {:?}", block(&r)["guests"]);
    }
}
