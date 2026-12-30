#[cfg(test)]
mod hour_tests {
    use super::*;

    const FLOOR: f32 = -26.15;
    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("hour".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn put(r: &mut Room, actor: i32, q: Vector) {
        let at = well_origin(r.library_door.unwrap()) + q;
        r.warp(actor, at, None);
        r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
    }
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - well_origin(r.library_door.unwrap())
    }
    fn go(r: &mut Room, actor: i32, direction: [f32; 2]) {
        let seq = r.tick as u32 + 1;
        r.input(actor, Input { seq, direction, sprint: true, ..Default::default() }).unwrap();
    }
    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    /// Everybody named goes the same way until the first of them is there.
    fn walk(r: &mut Room, actors: &[i32], direction: [f32; 2], done: impl Fn(Vector) -> bool) {
        for _ in 0..crate::ticks(40.) {
            if done(at(r, actors[0])) {
                return;
            }
            for a in actors {
                go(r, *a, direction);
            }
            r.step();
        }
        panic!("stuck at {:?}", at(r, actors[0]));
    }
    fn lap_against(r: &mut Room, actors: &[i32]) {
        walk(r, actors, [1., 0.], |q| q.x > 8.1);
        walk(r, actors, [0., -1.], |q| q.y > -22. && q.z > 43.);
        walk(r, actors, [-1., 0.], |q| q.x < 4.6);
        walk(r, actors, [0., -1.], |q| q.y > -22. && q.z > 92.);
        walk(r, actors, [0., -1.], |q| q.y < -22. && q.z < 43.5);
    }
    fn told(r: &Room, actor: i32) -> Vec<i64> {
        let s = r.snapshot();
        let row = s["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone();
        row["hour"].as_array().map_or(vec![], |a| a.iter().map(|v| v.as_i64().unwrap()).collect())
    }
    /// Puts somebody `laps` round against the hands without the walk.
    fn wind(r: &mut Room, actor: i32, laps: f32, z: f32) {
        put(r, actor, Vector::new(4.5, FLOOR, z));
        wait(r, 0.3);
        r.hour.walks.get_mut(&actor).unwrap().wound = -laps * LOOP;
    }

    #[test]
    fn three_laps_on_foot_against_the_hands_and_the_whole_visit() {
        let mut r = room(1);
        put(&mut r, 1, Vector::new(4.5, FLOOR, 43.4));
        wait(&mut r, 0.3);
        for lap in 1..=2 {
            lap_against(&mut r, &[1]);
            // The line is where it began: a step more and the lap is whole.
            walk(&mut r, &[1], [1., 0.], |q| q.x > 6.);
            assert!((r.hour.walks[&1].wound / LOOP + lap as f32).abs() < 0.03, "{}", r.hour.walks[&1].wound / LOOP);
            walk(&mut r, &[1], [-1., 0.], |q| q.x < 4.6);
        }
        assert_eq!(r.hour.walks[&1].struck, 0);
        lap_against(&mut r, &[1]);
        for _ in 0..crate::ticks(6.) {
            if r.hour.walks[&1].struck != 0 {
                break;
            }
            let [x, z] = if at(&r, 1).x < 8.1 { [1., 0.] } else { [0., -1.] };
            go(&mut r, 1, [x, z]);
            r.step();
        }
        assert_eq!(told(&r, 1)[0], 3);
        // While it strikes the gate is shut.
        walk(&mut r, &[1], [0., 1.], |q| q.y < -22. && q.z > 43.);
        walk(&mut r, &[1], [-1., 0.], |q| q.x < 4.6);
        walk(&mut r, &[1], [0., 1.], |q| q.z > 55.7);
        for _ in 0..crate::ticks(1.5) {
            go(&mut r, 1, [1., 0.]);
            r.step();
        }
        assert!(at(&r, 1).x < 5.9 && !r.players[&1].hour_open);
        wait(&mut r, 13.6);
        assert!(r.players[&1].hour_open);
        let warp = r.players[&1].warp;
        walk(&mut r, &[1], [1., 0.], |q| q.x > 15.2);
        assert!(told(&r, 1)[2] != 0 && (at(&r, 1).y - FLOOR).abs() < 0.03 && r.players[&1].grounded);
        assert_eq!(r.players[&1].warp, warp, "all of it on foot");
        // Out and in again, as they like; then nothing at all, to the end.
        walk(&mut r, &[1], [-1., 0.], |q| q.x < 4.6);
        walk(&mut r, &[1], [1., 0.], |q| q.x > 12.);
        wait(&mut r, 141.);
        let q = at(&r, 1);
        assert!(!in_workshop(q) && (q.x - 4.5).abs() < 1.2 && r.players[&1].in_doorway() && r.players[&1].grounded, "{q:?}");
        assert_eq!((told(&r, 1), r.players[&1].hour_open), (vec![0, 0, 0], false));
        // And it can be done again from the beginning.
        for _ in 0..crate::ticks(1.) {
            go(&mut r, 1, [1., 0.]);
            r.step();
        }
        assert!(at(&r, 1).x < 5.9);
    }

    #[test]
    fn with_the_hands_half_laps_jumping_and_being_carried_count_for_nothing() {
        let l = |w: &HourWalk| -w.wound / LOOP;
        let q = |s: f32| {
            let a = (s - LOOP_RUN) / 5.;
            if s < LOOP_RUN { Vector::new(4.5, FLOOR, 40. + s) }
            else if s < LOOP_RUN + LOOP_BEND { Vector::new(4.5, -22. - 4.15 * a.cos(), 93. + 4.15 * a.sin()) }
            else if s < 2. * LOOP_RUN + LOOP_BEND { Vector::new(4.5, -17.85, 93. - (s - LOOP_RUN - LOOP_BEND)) }
            else { let a = (s - 2. * LOOP_RUN - LOOP_BEND) / 5.; Vector::new(8.3, -22. + 4.15 * a.cos(), 40. - 4.15 * a.sin()) }
        };
        let mut w = HourWalk::default();
        let mut tick = 100;
        let mut run = |w: &mut HourWalk, from: f32, metres: f32| {
            let mut laps = 0;
            for i in 0..=(metres.abs() / 0.5) as i32 {
                tick += HOUR_EVERY;
                let s = (from + i as f32 * 0.5 * metres.signum()).rem_euclid(LOOP);
                let found = loop_at(q(s)).unwrap();
                assert!(loop_step(found, s).abs() < 0.01, "{s} {found}");
                laps += w.go(tick, q(s), found).is_some() as i32;
            }
            laps
        };
        assert_eq!(run(&mut w, 10., 3. * LOOP + 2.), 3);
        assert_eq!((w.wound, w.laps), (0., 0), "with the hands");
        // Then against them: the laps before are no debt.
        run(&mut w, 12., -1.5 * LOOP);
        assert!((l(&w) - 1.5).abs() < 0.02 && w.laps == 1);
        // Half a lap back takes half a lap off.
        run(&mut w, 12. - 1.5 * LOOP, 0.9 * LOOP);
        assert!((l(&w) - 0.6).abs() < 0.03 && w.laps == 0);
        // To and fro about one place.
        let before = l(&w);
        for _ in 0..200 {
            run(&mut w, 12. - 0.6 * LOOP, 6.);
            run(&mut w, 18. - 0.6 * LOOP, -6.);
        }
        assert!((l(&w) - before).abs() < 0.02, "{} {before}", l(&w));
        // Put down somewhere else.
        w.go(tick + 6, q(40.), 40.);
        w.go(tick + 12, q(100.), 100.);
        assert_eq!((w.wound, w.laps), (0., 0));
    }

    #[test]
    fn a_companion_goes_in_too_and_a_stranger_finds_a_rail() {
        let mut r = room(3);
        wind(&mut r, 2, 2.7, 62.);
        wind(&mut r, 3, 1., 64.);
        wind(&mut r, 1, 3., 60.);
        wait(&mut r, 0.2);
        assert!(r.hour.walks[&1].struck != 0 && r.hour.walks[&1].struck == r.hour.walks[&2].struck);
        assert_eq!(r.hour.walks[&3].struck, 0);
        wait(&mut r, 13.6);
        for (a, z) in [(1, 55.4), (2, 56.2), (3, 55.8)] {
            // In place without a warp of the wheel's own.
            let to = well_origin(r.library_door.unwrap()) + Vector::new(4.5 - 0.4 * a as f32 + 0.4, FLOOR, z);
            r.physics.bodies[r.players[&a].body].set_translation(to, true);
        }
        for _ in 0..crate::ticks(3.) {
            for a in 1..=3 {
                go(&mut r, a, [1., 0.]);
            }
            r.step();
        }
        assert!(at(&r, 1).x > 9. && at(&r, 2).x > 9., "{:?} {:?}", at(&r, 1), at(&r, 2));
        assert!(at(&r, 3).x < 5.9, "{:?}", at(&r, 3));
        assert_eq!(told(&r, 1)[2], told(&r, 2)[2]);
        assert_eq!(r.hour.arrivals, 2, "each of them once, and not the stranger");
        // Late: told all of it at once.
        r.join_fixture(4, "late".into()).unwrap();
        assert!(told(&r, 1)[1] != 0);
    }

    #[test]
    fn nobody_stays_behind_the_gate() {
        let shop = Vector::new(13., FLOOR, 55.8);
        let mut r = room(4);
        // Without an hour: out, each on a place of their own.
        for a in 1..=3 {
            put(&mut r, a, shop + Vector::Z * a as f32 * 0.6);
        }
        wait(&mut r, 0.4);
        for a in 1..=3 {
            assert!(!in_workshop(at(&r, a)) && r.players[&a].in_doorway(), "{:?}", at(&r, a));
            for b in 1..a {
                assert!(at(&r, a).distance(at(&r, b)) > 0.5);
            }
        }
        // Called away in the middle of it, lost and back, and asked into a game.
        let enter = |r: &mut Room, a: i32| {
            wind(r, a, 3., 60.);
            wait(r, 14.);
            let to = well_origin(r.library_door.unwrap()) + shop;
            r.physics.bodies[r.players[&a].body].set_translation(to, true);
            wait(r, 0.4);
            assert!(r.hour.walks[&a].entered != 0 && in_workshop(at(r, a)));
        };
        enter(&mut r, 1);
        r.quest_to_hall(1);
        wait(&mut r, 0.4);
        assert!(!r.players[&1].in_doorway() && !r.players[&1].hour_open && r.hour.walks[&1].struck == 0);
        enter(&mut r, 2);
        r.leave(2).unwrap();
        // An actor number can be reused before the next wheel sample.
        r.join_fixture(2, "guest-2".into()).unwrap();
        assert!(told(&r, 2).is_empty(), "this arrival has not walked the wheel");
        assert!(!r.hour.walks.contains_key(&2));
        wait(&mut r, 0.4);
        assert!(!r.players[&2].in_doorway());
        enter(&mut r, 3);
        r.set_role(4, StageRole::Host).unwrap();
        r.quest_command(4, QuestCommand::PartyOpen { mode: "hide".into(), seconds: 0 }).unwrap();
        r.quest_command(4, QuestCommand::PartyStart { actors: vec![1, 2, 3] }).unwrap();
        wait(&mut r, 0.4);
        assert!(!in_workshop(at(&r, 3)) || !r.players[&3].in_doorway());
        assert!(!r.players[&3].hour_open);
    }

    #[test]
    fn not_gone_in_it_closes_again() {
        let mut r = room(1);
        wind(&mut r, 1, 3., 60.);
        wait(&mut r, 14.);
        assert!(r.players[&1].hour_open);
        wait(&mut r, 90.);
        assert!(!r.players[&1].hour_open);
        assert_eq!(told(&r, 1), [0, 0, 0]);
    }

    #[test]
    fn a_gear_a_person_and_they_have_it_the_next_evening() {
        let mut r = room(2);
        // One guest lights the tree. A different guest earns the gear.
        put(&mut r, 2, Vector::new(2.17, -38.224, -11.6));
        r.moon_touch(2).unwrap();
        let take = |r: &mut Room, a| r.action(a, Action::Property { key: HOUR_GEAR_KEY.into(), expected: json!(0), value: json!(1) });
        assert_eq!(take(&mut r, 1), Err("out_of_reach".into()));
        wind(&mut r, 1, 3., 60.);
        wait(&mut r, 14.);
        let to = well_origin(r.library_door.unwrap()) + Vector::new(15., FLOOR, 55.);
        r.physics.bodies[r.players[&1].body].set_translation(to, true);
        wait(&mut r, 0.3);
        take(&mut r, 1).unwrap();
        take(&mut r, 1).unwrap();
        wait(&mut r, 1.2);
        assert_eq!(r.activities.gears.len(), 1);
        assert!(r.players[&1].brass_gear && !r.finery_quest_ready(1, 0));
        assert!(r.activities.finery[0].is_none(), "another guest's tree light cannot complete the brass suit");
        let text = serde_json::to_string(&r.estate()).unwrap();
        assert!(!text.contains("guest"));
        assert!(!serde_json::to_string(&crate::activities::EstateSave::default()).unwrap().contains("gears"));
        let mut next = room(0);
        next.activities.set_estate(serde_json::from_str(&text).unwrap());
        next.join_fixture(7, "guest-1".into()).unwrap();
        next.join_fixture(8, "guest-2".into()).unwrap();
        wait(&mut next, 1.1);
        assert_eq!((next.players[&7].brass_gear, next.players[&8].brass_gear), (true, false));
        assert_eq!(next.snapshot()["players"][0]["brass_gear"], true);
    }

    #[test]
    fn four_guests_keep_the_hour_with_the_walkers_and_the_gear_with_its_owner() {
        let mut r = room(3);
        put(&mut r, 2, Vector::new(2.17, -38.224, -11.6));
        r.moon_touch(2).unwrap();
        wind(&mut r, 2, 2.8, 62.);
        wind(&mut r, 3, 2.7, 64.);
        wind(&mut r, 1, 3., 60.);
        wait(&mut r, 0.3);
        let struck = r.hour.walks[&1].struck;
        assert_ne!(struck, 0);
        r.join_fixture(4, "late".into()).unwrap();
        r.leave(1).unwrap();
        r.join_fixture(1, "replacement".into()).unwrap();
        wait(&mut r, 14.);
        assert!(r.players[&2].hour_open && r.players[&3].hour_open);
        assert!(!r.players[&1].hour_open && !r.players[&4].hour_open);
        assert!(told(&r, 1).is_empty());
        put(&mut r, 2, Vector::new(15., FLOOR, 55.));
        wait(&mut r, 0.4);
        assert_eq!(r.hour.walks[&3].struck, struck);
        assert_eq!(r.hour.walks[&3].entered, r.hour.walks[&2].entered);
        assert_eq!(r.players[&2].finery_own, 0, "the light and a visit alone do not earn the suit");
        assert!(r.activities.finery[0].is_none());
        r.hour_gear(2).unwrap();
        wait(&mut r, 0.3);
        assert_eq!(r.players[&2].finery_own, 1, "taking the gear qualifies during this same visit");
        assert_eq!(r.players[&3].finery_own, 0);
        r.leave(2).unwrap();
        r.join_fixture(8, "guest-2".into()).unwrap();
        assert!(r.players[&8].brass_gear && !r.players[&8].hour_open);
        assert_eq!(r.players[&8].finery_own, 1);
        assert!(r.players[&3].hour_open && !r.players[&3].brass_gear);
        assert!(r.hour_gear(8).is_err());
    }

    #[test]
    fn a_few_laps_are_kept_of_nobody_in_particular() {
        let mut r = room(1);
        put(&mut r, 1, Vector::new(4.5, FLOOR, 43.4));
        wait(&mut r, 0.3);
        lap_against(&mut r, &[1]);
        lap_against(&mut r, &[1]);
        let told = r.snapshot()["properties"][HOUR_LAPS_KEY].as_array().unwrap().clone();
        assert_eq!(told.len(), 3 + LAP_MARKS + 1, "one a minute at the most");
        assert_eq!(told[1].as_i64().unwrap() >> 8, 0, "against the hands");
        let after: Vec<_> = told[3..].iter().map(|v| v.as_i64().unwrap() >> 8).collect();
        assert!(after.windows(2).all(|w| w[1] >= w[0]) && (200..600).contains(after.last().unwrap()), "{after:?}");
        assert!(!serde_json::to_string(&r.estate()).unwrap().contains("laps"));
        // The host begins the evening anew: they go; whoever is in the workshop at the time stays there, and gets out of it.
        r.set_role(1, StageRole::Host).unwrap();
        wind(&mut r, 1, 3., 60.);
        wait(&mut r, 14.);
        let to = well_origin(r.library_door.unwrap()) + Vector::new(13., FLOOR, 55.8);
        r.physics.bodies[r.players[&1].body].set_translation(to, true);
        wait(&mut r, 0.4);
        r.quest_command(1, QuestCommand::Reset).unwrap();
        assert!(r.hour.past.is_empty());
        wait(&mut r, 141.);
        assert!(!in_workshop(at(&r, 1)));
    }

    /// cargo test --release a_full_house -- --ignored --nocapture: what the wheel costs with sixty in, twenty of them in it.
    #[test]
    #[ignore]
    fn a_full_house_with_twenty_in_the_wheel() {
        let mut r = room(60);
        for a in 1..=20 {
            let z = 44. + 2.2 * a as f32;
            put(&mut r, a, Vector::new(4.5, if a % 2 == 0 { FLOOR } else { -17.85 }, z));
        }
        wait(&mut r, 1.);
        let mut run = |r: &mut Room| {
            let (mut all, mut own) = (vec![], vec![]);
            for i in 0..crate::ticks(12.) {
                for a in 1..=60 {
                    go(r, a, if a <= 20 { [0., if i / 200 % 2 == 0 { 1. } else { -1. }] } else { [((a + i as i32 / 40) % 3 - 1) as f32 * 0.6, 0.6] });
                }
                let t = std::time::Instant::now();
                r.step();
                all.push(t.elapsed().as_secs_f64() * 1e6);
                let t = std::time::Instant::now();
                r.hour_tick();
                own.push(t.elapsed().as_secs_f64() * 1e6);
            }
            all.sort_by(f64::total_cmp);
            own.sort_by(f64::total_cmp);
            (all[all.len() / 2], all[all.len() * 99 / 100], own[own.len() / 2], own[own.len() - 1])
        };
        let (median, p99, half, most) = run(&mut r);
        println!("step median {median:.0} us, p99 {p99:.0} us; the wheel's part median {half:.1} us, most {most:.1} us");
        let row = serde_json::to_string(&r.hour.properties()).unwrap().len();
        println!("laps kept: {} bytes", row);
    }
}
