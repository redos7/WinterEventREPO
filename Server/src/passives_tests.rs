#[cfg(test)]
mod passives_tests {
    use super::*;
    use crate::activities::{EstateSave, Finery};

    /// Guests on the open snow (or on the platform's level floor), 1 metre apart.
    fn room(guests: i32, at: [f32; 3]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([at[0] - i as f32, at[1], at[2]]);
        }
        let mut r = Room::new("passives".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join(a, format!("guest-{a}")).unwrap();
        }
        wait(&mut r, 2.);
        r
    }
    const SNOW: [f32; 3] = [-30., 0.6, -30.];
    const FLOOR: [f32; 3] = [27.2, 0.55, -51.];
    fn wait(r: &mut Room, s: f64) {
        for _ in 0..crate::ticks(s) {
            r.step();
        }
    }
    fn dress(r: &mut Room, actor: i32, kind: usize) {
        let who = r.finery_person(actor).unwrap();
        r.activities.finery[kind] = Some(Finery { who, at: 1, taken: true, on: true });
        r.finery_known();
        r.action(actor, Action::Costume { preset: FINERY_PRESETS[kind] }).unwrap();
        r.step();
    }
    fn undress(r: &mut Room, actor: i32, kind: usize) {
        let (key, v) = if kind == 0 { (FINERY_KEY, 0) } else { (FINERIES_KEY, 10 * kind as i64) };
        r.action(actor, Action::Property { key: key.into(), expected: Value::Null, value: json!(v) }).unwrap();
        r.step();
    }
    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }

    fn sign_up(r: &mut Room, mode: &str, actors: &[i32]) {
        r.quest.party.open(mode, 0, r.tick).unwrap();
        for a in actors {
            r.quest.party.join(*a, true).unwrap();
        }
    }

    #[test]
    fn only_the_owner_only_while_it_is_on_and_kept_through_a_restart() {
        for kind in 0..FINERIES {
            let mut r = room(2, SNOW);
            assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("passives")));
            assert!(row(&r, 1).get("passive").is_none());
            // Somebody else's: not to be had by asking, whatever the client says of itself.
            dress(&mut r, 1, kind);
            assert!(r.action(2, Action::Costume { preset: FINERY_PRESETS[kind] }).is_err());
            r.input(2, Input { seq: 1, light: true, ..Default::default() }).unwrap();
            r.step();
            assert_eq!((row(&r, 1)["passive"].as_u64(), r.passive(2)), (Some(kind as u64 + 1), 0));
            assert!(row(&r, 2).get("passive").is_none());
            assert!(!r.players[&2].winged());
            undress(&mut r, 1, kind);
            assert_eq!(row(&r, 1)["passive"], 0);
            dress(&mut r, 1, kind);
            // A restart: theirs again as soon as they have it on again.
            let kept: EstateSave = serde_json::from_value(serde_json::to_value(r.estate()).unwrap()).unwrap();
            assert!(!serde_json::to_string(&kept).unwrap().contains("passive"));
            let mut later = room(2, SNOW);
            later.activities.set_estate(kept);
            wait(&mut later, 1.1);
            assert_eq!(later.passive(1), 0);
            later.action(1, Action::Costume { preset: FINERY_PRESETS[kind] }).unwrap();
            later.step();
            assert_eq!((later.passive(1), later.passive(2)), (kind as u8 + 1, 0));
        }
    }

    #[test]
    fn every_game_puts_it_to_rest_and_it_comes_back() {
        for kind in 0..FINERIES {
            let on = kind as u8 + 1;
            let mut r = room(4, SNOW);
            dress(&mut r, 1, kind);
            for mode in ["hide", "tag", "freeze"] {
                sign_up(&mut r, mode, &[1, 2, 3]);
                r.step();
                assert_eq!(r.passive(1), on, "{mode}: signing up is no game yet");
                r.quest.party.start(vec![1, 2, 3], r.tick, 7).unwrap();
                let revision = r.revision;
                r.step();
                assert_eq!((r.passive(1), row(&r, 1)["passive"].as_u64()), (0, Some(0)), "{mode}");
                assert!(r.revision > revision, "told at once");
                r.quest.party.stop();
                r.step();
                assert_eq!(r.passive(1), on, "{mode}");
                // A bystander's rests only where it would give somebody away.
                sign_up(&mut r, mode, &[2, 3, 4]);
                r.quest.party.start(vec![2, 3, 4], r.tick, 7).unwrap();
                r.step();
                assert_eq!(r.passive(1), if kind == 3 && mode == "hide" { PASSIVE_LIGHTS_DIM } else { on }, "{mode}");
                r.quest.party.stop();
            }
            // A team alone is no game; its room is, for whoever is in it.
            r.quest.teams.insert(1, 1);
            r.step();
            assert_eq!(r.passive(1), on);
            r.players.get_mut(&1).unwrap().wing = Some(0);
            r.passives_tick();
            assert_eq!(r.passive(1), 0);
            r.players.get_mut(&1).unwrap().wing = None;
            r.quest.teams.clear();
            r.quest.hunt = Some(Hunt { kind: 0, items: vec![], started: r.tick, hint: false, over: 0 });
            r.passives_tick();
            assert_eq!(r.passive(1), 0);
            r.quest.hunt.as_mut().unwrap().over = r.tick;
            r.passives_tick();
            assert_eq!(r.passive(1), on);
        }
    }

    /// Guest `actor`'s hand sparkler, lit: how many seconds it burns, `then` done after five of them.
    fn burns(r: &mut Room, actor: i32, then: impl Fn(&mut Room)) -> f32 {
        r.festive.bags.entry(actor).or_default().counts[SPARKLER] = 1;
        let core = r.fire_core(2);
        let body = r.players[&actor].body;
        let foot = r.fire_foot(2);
        r.physics.bodies[body].set_translation(foot + Vector::new(0.95, 0.9, 0.), true);
        let d = core - r.eye(&r.players[&actor]);
        let seq = r.players[&actor].last_seq + 1;
        r.input(actor, Input { seq, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2(d.x.hypot(d.z)).to_degrees(), ..Default::default() }).unwrap();
        for mode in ["equip", "use"] {
            r.action(actor, serde_json::from_value(json!({"action":"festive_use","kind":SPARKLER,"mode":mode})).unwrap()).unwrap();
        }
        let from = r.tick;
        for t in 0..crate::ticks(25.) {
            if t == crate::ticks(5.) {
                then(r);
            }
            r.step();
            if !r.festive.events.iter().any(|e| e.actor == actor && e.kind == SPARKLER && e.until > r.tick) {
                break;
            }
        }
        (r.tick - from) as f32 / TICK_HZ as f32
    }
    #[test]
    fn a_sparkler_burns_eighteen_seconds_for_its_owner_alone() {
        let mut r = room(2, SNOW);
        dress(&mut r, 1, 0);
        assert!((burns(&mut r, 2, |_| ()) - 12.).abs() < 0.1);
        assert!((burns(&mut r, 1, |_| ()) - 18.).abs() < 0.1);
        // Taken off, or a game begun, in the middle of it: as long as anybody's.
        assert!((burns(&mut r, 1, |r| undress(r, 1, 0)) - 12.).abs() < 0.1);
        dress(&mut r, 1, 0);
        assert!((burns(&mut r, 1, |r| {
            r.quest.party.force_for_test(&[1, 2]);
        }) - 12.).abs() < 0.1);
        r.quest.party.stop();
        r.step();
        // The other skins do nothing to it.
        r.activities.finery[0] = None;
        dress(&mut r, 1, 2);
        assert!((burns(&mut r, 1, |_| ()) - 12.).abs() < 0.1);
    }
    #[test]
    fn each_sparkler_the_owner_lights_has_its_own_time() {
        let mut r = room(2, SNOW);
        dress(&mut r, 1, 0);
        let prop = (0..r.props.len()).find(|&i| r.map.festive_kind(i) == Some(SPARKLER)).unwrap();
        let at = r.physics.bodies[r.players[&1].body].translation() + Vector::Y * 3.;
        r.festive_place(prop, Pose::from_translation(at), true);
        r.festive.items.insert(prop, FestiveItem { prop, kind: SPARKLER, owner: 0, slot: -1, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
        assert!(r.sparkler_light(prop, 1));
        let (start, until) = (r.festive.events[0].start, r.festive.events[0].until);
        assert_eq!(until - start, crate::ticks(18.));
        // Another one of theirs beside it, a hand one: each has its own time.
        let now = r.tick;
        let long = now + crate::ticks(r.sparkler_seconds(1) as f64);
        r.festive.serial += 1;
        r.festive.events.push(FestiveEvent { id: r.festive.serial, actor: 1, kind: SPARKLER, at: [0.; 3], prop: None, up: None, start: now, until: long, hand: 1 });
        // (The first is in nobody's hand; and one of somebody else's.)
        r.festive.events.push(FestiveEvent { id: 99, actor: 2, kind: SPARKLER, at: [0.; 3], prop: None, up: None, start: now, until: now + crate::ticks(r.sparkler_seconds(2) as f64), hand: 1 });
        r.passives_tick();
        let burn = |r: &Room| r.festive.events.iter().map(|e| e.until - e.start).collect::<Vec<_>>();
        assert_eq!(burn(&r), [18., 18., 12.].map(crate::ticks));
        let revision = r.revision;
        r.passives_tick();
        assert_eq!((burn(&r), r.revision), (vec![crate::ticks(18.), crate::ticks(18.), crate::ticks(12.)], revision));
        undress(&mut r, 1, 0);
        assert_eq!(burn(&r), [crate::ticks(12.); 3]);
    }

    #[test]
    fn two_burn_in_the_owners_hands_and_a_planted_one_keeps_its_time() {
        for (kind, seconds) in [(0, 18.), (2, 12.)] {
            let mut r = room(1, SNOW);
            dress(&mut r, 1, kind);
            r.festive.bags.entry(1).or_default().counts[SPARKLER] = 3;
            let mut lit = vec![];
            for _ in 0..3 {
                r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":SPARKLER,"mode":"equip"})).unwrap()).unwrap();
                r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":SPARKLER,"mode":"use"})).unwrap()).unwrap();
                lit.push(r.tick);
                wait(&mut r, 1.);
            }
            let burning = |r: &Room| r.festive.events.iter().filter(|e| e.kind == SPARKLER && e.until > r.tick).map(|e| (e.hand != 0, e.start, e.until - e.start)).collect::<Vec<_>>();
            let now = burning(&r);
            assert_eq!(now.iter().filter(|e| e.0).count(), 2, "{now:?}");
            assert!(!now.iter().find(|e| e.1 == lit[0]).unwrap().0, "the oldest stands in the snow: {now:?}");
            assert!(now.iter().all(|e| e.2 == crate::ticks(seconds)), "{now:?}");
            // Each goes out in its own time, the planted one first and not a tick sooner.
            for start in &lit {
                while r.tick + 1 < start + crate::ticks(seconds) {
                    r.step();
                }
                assert!(burning(&r).iter().any(|e| e.1 == *start));
                r.step();
                assert!(!burning(&r).iter().any(|e| e.1 == *start));
            }
        }
    }

    #[test]
    fn a_snowball_is_packed_in_half_the_time_and_no_more_of_them() {
        let mut r = room(2, SNOW);
        dress(&mut r, 1, 1);
        let mut every = |r: &mut Room, actor: i32| {
            r.action(actor, Action::SnowMake).unwrap();
            let from = r.tick;
            loop {
                r.step();
                match r.action(actor, Action::SnowMake) {
                    Ok(()) => return r.tick - from,
                    Err(e) => assert_eq!(e, "snow_cooldown"),
                }
            }
        };
        assert_eq!((every(&mut r, 1), every(&mut r, 2)), (SNOW_MAKE_TICKS / 2, SNOW_MAKE_TICKS));
        // Never more of them about than for anybody: one goes on packing until there is no snow left for it.
        let most = |globe: bool| {
            let mut r = room(1, SNOW);
            dress(&mut r, 1, if globe { 1 } else { 2 });
            let (all, mut most, mut refused) = (r.snow.lumps.len(), 0, 0);
            for _ in 0..60 {
                wait(&mut r, if globe { 0.76 } else { 1.52 });
                if let Err(e) = r.action(1, Action::SnowMake) {
                    assert_eq!(e, "no_snow_left");
                    refused += 1;
                }
                most = most.max(r.snow.lumps.iter().filter(|l| l.state == LumpState::Loose).count());
            }
            assert!(r.snow.lumps.len() == all);
            (most, refused > 0)
        };
        let (globe, plain) = (most(true), most(false));
        println!("snowballs about: {globe:?} with the globe, {plain:?} without");
        assert!(globe.1 && plain.1 && globe.0 <= plain.0);
    }

    /// A snowball thrown by guest 1 at guest 2 (`up` over the middle of the body), 4 m apart. (Caught by a burst, chimes.)
    fn throw(r: &mut Room, up: f32) -> (Vec<Vec<i32>>, u32, usize) {
        let two = r.physics.bodies[r.players[&2].body].translation();
        r.warp(1, two - Vector::X * 4., None);
        wait(r, 0.8);
        let from = r.physics.bodies[r.players[&1].body].translation() + Vector::new(0.5, 0.5, 0.);
        let to = r.physics.bodies[r.players[&2].body].translation() + Vector::Y * up - from;
        let flight = to.length() / 13.;
        let lump = r.snow_take().unwrap();
        r.snow_size(lump, SNOW_MIN);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_translation(from, true);
        r.snow_loose(lump, to / flight + Vector::Y * 0.5 * GRAVITY * flight);
        (r.snow.lumps[lump].holder, r.snow.lumps[lump].loosed, r.snow.lumps[lump].grounded) = (1, 0, false);
        r.snow_thrown(r.snow.lumps[lump].prop, Some(1));
        let (serial, chime) = (r.snow.serial, r.snow.chime);
        let mut hits = vec![];
        for _ in 0..crate::ticks(3.) {
            r.step();
            let known = serial + hits.len() as u32;
            hits.extend(r.snow.puffs.iter().filter(|p| p.n > known).map(|p| p.hit.clone()));
        }
        assert_eq!(r.snow.lumps[lump].state as u8, 0, "in the end it is snow again");
        (hits, r.snow.chime - chime, lump)
    }
    #[test]
    fn a_snowball_at_the_head_comes_off_the_glass_and_counts_all_the_same() {
        let mut r = room(2, SNOW);
        r.snow.fight = 0;
        assert_eq!((throw(&mut r, 0.7).0, r.snow.marks[&1]), (vec![vec![2]], 1));
        dress(&mut r, 2, 1);
        let (hits, chimes, _) = throw(&mut r, 0.7);
        // It bursts where it comes down, and has caught nobody there: counted once, at the glass.
        assert_eq!((hits, chimes, r.snow.marks[&1]), (vec![vec![]], 1, 2));
        // At the body: as ever.
        let (hits, chimes, _) = throw(&mut r, 0.);
        assert_eq!((hits, chimes, r.snow.marks[&1]), (vec![vec![2]], 0, 3));
        // In a game: as ever.
        r.quest.party.force_for_test(&[1, 2]);
        r.passives_tick();
        assert!(!r.snow_chimes(0, 2, Vector::ZERO));
        r.quest.party.stop();
        wait(&mut r, 3.2);
        assert!(r.snow.chimes.is_empty() && serde_json::to_value(&r.snow).unwrap().get("chimes").is_none());
    }
    #[test]
    fn the_glass_knocks_nobody_down_less_and_nobody_more() {
        // The same throws at the same ticks of the same room: the same people go down.
        let falls = |glass: bool| {
            let mut r = room(2, SNOW);
            r.snow.fight = 3;
            dress(&mut r, 2, if glass { 1 } else { 2 });
            (0..24).map(|_| {
                let before = r.snow.downs.get(&1).copied().unwrap_or(0);
                throw(&mut r, 0.7);
                wait(&mut r, 6.);
                r.snow.downs.get(&1).copied().unwrap_or(0) - before
            }).sum::<u32>()
        };
        let (glass, plain) = (falls(true), falls(false));
        eprintln!("knocked down of 24: {glass} with the glass, {plain} without");
        assert!(glass > 0 && glass.abs_diff(plain) <= 7);
    }

    #[derive(Debug, Clone, Copy, Default)]
    struct Leap { apex: f32, air: f32, far: f32, landing: f32 }
    /// A jump of guest 1 at a pace, onto the level it was made from.
    fn leap(r: &mut Room, direction: [f32; 2], sprint: bool, light: bool) -> Leap {
        let home = r.map.point(FLOOR);
        r.warp(1, Vector::new(home.x, r.physics.bodies[r.players[&1].body].translation().y, home.z), None);
        let mut l = Leap::default();
        let mut from = Vector::ZERO;
        let (mut floor, mut flying) = (0., false);
        for t in 0..crate::ticks(4.) {
            let seq = r.players[&1].last_seq + 1;
            r.input(1, Input { seq, direction, sprint, light, jump: t == crate::ticks(1.2), ..Default::default() }).unwrap();
            if !flying {
                from = r.physics.bodies[r.players[&1].body].translation();
                floor = from.y;
            }
            let was = r.physics.bodies[r.players[&1].body].linvel().y;
            r.step();
            let at = r.physics.bodies[r.players[&1].body].translation();
            if flying && at.y - floor < 0.05 && l.air > 0.3 {
                break;
            }
            if t >= crate::ticks(1.2) && at.y - floor > 0.05 {
                flying = true;
                l.air += crate::physics::STEP;
                l.apex = l.apex.max(at.y - floor);
                l.far = (at.x - from.x).hypot(at.z - from.z);
                l.landing = was;
            }
        }
        l
    }
    #[test]
    fn a_light_step_is_no_higher_and_hardly_farther() {
        let mut r = room(1, FLOOR);
        let plain = [leap(&mut r, [0., 0.], false, true), leap(&mut r, [0., 1.], false, true), leap(&mut r, [0., 1.], true, true)];
        dress(&mut r, 1, 3);
        // An older client does not foresee it: nothing for it.
        let old = leap(&mut r, [0., 1.], true, false);
        assert!((old.air - plain[2].air).abs() < 1e-3 && (old.far - plain[2].far).abs() < 0.01, "{old:?} {:?}", plain[2]);
        for (p, (way, sprint)) in plain.iter().zip([([0., 0.], false), ([0., 1.], false), ([0., 1.], true)]) {
            let l = leap(&mut r, way, sprint, true);
            println!("plain {p:?}\nlight {l:?}");
            assert!((l.apex - p.apex).abs() < 0.002, "{l:?} {p:?}");
            assert!(l.air > p.air + 0.03 && l.air < p.air + 0.08, "{l:?} {p:?}");
            assert!(l.far < p.far + 0.35, "{l:?} {p:?}");
            assert!(l.landing > -5.3 && p.landing < -7., "{l:?} {p:?}");
        }
        r.quest.party.force_for_test(&[1]);
        r.passives_tick();
        assert_eq!(r.passive(1), 0);
        assert!(!r.players[&1].winged());
    }
    #[test]
    fn a_hop_on_landing_is_no_higher_for_the_light_step() {
        // The key pressed again a little before the ground, at every tick there is.
        let hop = |r: &mut Room, light: bool, early: u64| {
            let home = r.map.point(FLOOR);
            r.warp(1, Vector::new(home.x, r.physics.bodies[r.players[&1].body].translation().y, home.z), None);
            wait(r, 0.6);
            let floor = r.physics.bodies[r.players[&1].body].translation().y;
            let (mut apex, mut down) = (0f32, false);
            for t in 0..crate::ticks(1.7) {
                let seq = r.players[&1].last_seq + 1;
                r.input(1, Input { seq, light, jump: t == 0 || t == early, ..Default::default() }).unwrap();
                r.step();
                let b = &r.physics.bodies[r.players[&1].body];
                let up = b.translation().y - floor;
                down |= t > early && up < 0.35;
                if down {
                    apex = apex.max(up);
                }
            }
            apex
        };
        let mut r = room(1, FLOOR);
        let plain: Vec<f32> = (24..46).map(|e| hop(&mut r, true, e)).collect();
        dress(&mut r, 1, 3);
        let light: Vec<f32> = (24..46).map(|e| hop(&mut r, true, e)).collect();
        println!("second hops, plain {plain:.2?}\nsecond hops, light {light:.2?}");
        // The fall eats into one pressed before the ground, and not a bit less for having been slower; no other is over a jump.
        assert!((0..10).all(|i| light[i] <= plain[i] + 0.005) && plain[0] < 0.6);
        assert!(light.iter().all(|h| *h < 1.48));
    }
    #[test]
    fn its_client_is_told_what_is_left_of_it_and_nobody_else() {
        let mut r = room(1, FLOOR);
        dress(&mut r, 1, 3);
        let tell = |r: &mut Room, i: u32, light: bool, jump: bool| {
            let cmds = crate::commands::Commands { first: i, runs: vec![[0., 0., 0., 0., jump as u8 as f32, 1.]] };
            r.input(1, Input { seq: i, cmds: Some(cmds), light, ..Default::default() }).unwrap();
            r.step();
            row(r, 1)["motor"].as_array().unwrap().iter().map(|v| v.as_f64().unwrap() as f32).collect::<Vec<_>>()
        };
        let plain = tell(&mut r, 1, false, false).len();
        assert_eq!(tell(&mut r, 2, true, false)[plain..], [1., 0.]);
        let mut left = vec![];
        for i in 3..60 {
            let motor = tell(&mut r, i, true, i == 6);
            assert_eq!(motor.len(), plain + 2);
            left.push(motor[plain + 1]);
        }
        let top = left.iter().copied().fold(0f32, f32::max);
        assert!((top - (SINK_SPAN - 0.02)).abs() < 1e-4, "{left:?}");
        assert_eq!(left.last(), Some(&0.));
    }
}
