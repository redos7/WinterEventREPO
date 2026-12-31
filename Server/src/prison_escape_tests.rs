#[cfg(test)]
mod prison_escape_tests {
    use super::prison_tests::{HOST, evening, jail, run};
    use super::*;

    /// (The stone: which way it is the world picks, prison_ways_tests.rs.)
    fn allow(r: &mut Room, on: bool) -> Result<()> {
        r.jail.escape.ways.forced = Some(Way::Stone);
        r.quest_command(HOST, QuestCommand::JailEscape { on })
    }
    pub(super) fn local(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point(PRISON_AT)
    }
    pub(super) fn on_estate(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point([0., 0., 0.])
    }
    pub(super) fn in_mine(r: &Room, actor: i32) -> bool {
        r.players[&actor].mine && r.is_jailed(actor) && in_cell(local(r, actor))
    }
    pub(super) fn left(r: &Room, actor: i32) -> f64 {
        (r.jail.inside[&actor].until - r.tick) as f64 / crate::ticks(1.) as f64
    }
    pub(super) fn news(r: &Room) -> Vec<String> {
        r.jail.news.iter().map(|n| format!("{} {}", n.1, n.2)).collect()
    }
    pub(super) fn told(r: &Room, kind: &str) -> bool {
        r.jail.work.events.iter().any(|e| e.2 == kind)
    }
    pub(super) fn put(r: &mut Room, actor: i32, at: [f32; 3]) {
        let to = r.map.point(PRISON_AT) + Vector::from_array(at);
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(to, true);
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
    }
    pub(super) fn place(r: &mut Room, actor: i32, at: Vector) {
        let to = r.map.point([0., 0., 0.]) + at;
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(to, true);
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
    }
    fn at_hole(r: &mut Room, actor: i32) {
        put(r, actor, [-7.0, 0.9, -0.75]);
    }
    /// The guard asleep for as long as the test needs him to be.
    pub(super) fn asleep(r: &mut Room) {
        r.jail.work.guard_do(r.tick, Guard::Nod, 0);
        r.jail.work.guard.until = r.tick + span(9999.);
    }
    pub(super) fn work(r: &mut Room, actor: i32, k: JailWork) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailWork { k })
    }
    fn scoop(r: &mut Room, actor: i32, at: [f32; 2]) -> Result<()> {
        work(r, actor, JailWork::Scoop { full: true, at })
    }
    /// Pulls the stone and digs until one sees through; how many full spoonfuls it took.
    fn dig(r: &mut Room, actor: i32) -> usize {
        asleep(r);
        while r.jail.escape.tugs < ESCAPE_TUGS {
            at_hole(r, actor);
            work(r, actor, JailWork::Tug).unwrap();
            run(r, 0.8);
        }
        let mut spoons = 0;
        while !r.jail.escape.open(r.tick) {
            at_hole(r, actor);
            let i = r.jail.escape.earth.iter().position(|e| *e > 0).unwrap();
            let e = escape_plan();
            let at = [((i % EARTH_WIDE) as f32 + 0.5) / EARTH_WIDE as f32 * e.wide - e.wide / 2., ((i / EARTH_WIDE) as f32 + 0.5) / EARTH_TALL as f32 * e.high - e.high / 2.];
            scoop(r, actor, at).unwrap();
            run(r, 0.95);
            spoons += 1;
            assert!(spoons < 200);
        }
        spoons
    }
    /// Allowed and dug by the first of `who`, all of whom sit for `seconds`.
    fn dug(guests: i32, who: &[i32], seconds: u32) -> Room {
        let mut r = evening(guests);
        allow(&mut r, true).unwrap();
        for a in who {
            jail(&mut r, *a, seconds).unwrap();
        }
        run(&mut r, 0.2);
        dig(&mut r, who[0]);
        r
    }
    /// On their own legs: crouched, along `way`, for so long.
    pub(super) fn crawl(r: &mut Room, actor: i32, way: [f32; 2], seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            let seq = r.players[&actor].last_seq + 1;
            r.input(actor, Input { seq, direction: way, crouch: true, crawl: true, ..Default::default() }).unwrap();
            r.step();
        }
    }
    fn into_chamber(r: &mut Room, actor: i32) {
        let n = actor as f32;
        put(r, actor, [-12.2 - (n % 4.) * 0.5, 0.25, -1.7 + (n % 3.) * 0.7]);
    }
    /// Everybody of `who` outside, the burst a step behind them.
    pub(super) fn out(guests: i32, who: &[i32], seconds: u32) -> Room {
        let mut r = dug(guests, who, seconds);
        for a in who {
            crawl(&mut r, *a, [0., 0.], 0.1);
            into_chamber(&mut r, *a);
        }
        for _ in 0..crate::ticks(20.) {
            if r.jail.escape.run.is_some() {
                break;
            }
            r.step();
        }
        assert!(r.jail.escape.run.is_some(), "nobody came out");
        r
    }
    /// So many seconds with everybody's client still there.
    pub(super) fn alive(r: &mut Room, who: &[i32], seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            for a in who {
                if let Some(p) = r.players.get(a) {
                    let seq = p.last_seq + 1;
                    r.input(*a, Input { seq, ..Default::default() }).unwrap();
                }
            }
            r.step();
        }
    }
    fn far() -> Vector {
        Vector::new(20., 1.2, -46.)
    }

    #[test]
    fn nothing_gives_unless_the_host_has_allowed_it() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.5);
        asleep(&mut r);
        at_hole(&mut r, 1);
        assert_eq!(work(&mut r, 1, JailWork::Tug).unwrap_err().to_string(), "escape_off");
        assert_eq!(scoop(&mut r, 1, [0., 0.]).unwrap_err().to_string(), "escape_off");
        assert!(!r.jail.escape.drift.is_some());
        crawl(&mut r, 1, [-1., 0.], 4.);
        assert!(local(&r, 1).x > -7.85, "the wall is whole: {:?}", local(&r, 1));
        for actor in [1, 2] {
            assert_eq!(r.quest_command(actor, QuestCommand::JailEscape { on: true }).unwrap_err().to_string(), "host_required");
        }
        assert_eq!(r.snapshot()["jail"]["escape"]["on"], false);
    }
    #[test]
    fn a_hole_dug_and_forbidden_again_is_a_wall() {
        let mut r = dug(1, &[1], 600);
        assert!(r.jail.escape.open(r.tick));
        allow(&mut r, false).unwrap();
        run(&mut r, 0.1);
        at_hole(&mut r, 1);
        crawl(&mut r, 1, [-1., 0.], 4.);
        assert!(local(&r, 1).x > -7.85, "{:?}", local(&r, 1));
        // What was dug stays dug for when it is allowed again.
        allow(&mut r, true).unwrap();
        run(&mut r, 0.1);
        crawl(&mut r, 1, [-1., 0.], 2.);
        assert!(local(&r, 1).x < -8.3, "{:?}", local(&r, 1));
        // Forbidden with somebody in the passage: they stand in the mine.
        allow(&mut r, false).unwrap();
        run(&mut r, 0.2);
        assert!(in_mine(&r, 1), "{:?}", local(&r, 1));
    }
    #[test]
    fn a_reset_forbids_it_and_a_new_evening_begins_whole() {
        let mut r = dug(1, &[1], 600);
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        run(&mut r, 0.1);
        let e = &r.jail.escape;
        assert!(!e.allowed && !e.used && e.tugs == 0 && e.earth == [EARTH_DEEP; 12] && e.drift.is_none() && !r.is_jailed(1));
        assert!(r.physics.colliders[r.jail.escape.plug.unwrap()].is_enabled());
    }
    #[test]
    fn the_earth_takes_a_while_and_every_spoonful_counts() {
        let mut r = evening(1);
        allow(&mut r, true).unwrap();
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.2);
        let spoons = dig(&mut r, 1);
        eprintln!("full spoonfuls: {spoons}");
        assert!((20..=40).contains(&spoons), "{spoons}");
        let mut earth = [EARTH_DEEP; 12];
        let mut before = 72;
        while earth != [0; 12] {
            // Always at the same place: what is nearest gives, so nobody has to look for the last crumb.
            assert!(earth_scoop(&mut earth, [0.3, -0.2], 1) == 1);
            let now: u8 = earth.iter().sum();
            assert_eq!(now, before - 1);
            before = now;
        }
        assert_eq!(earth_scoop(&mut earth, [0., 0.], 2), 0);
    }
    #[test]
    fn digging_has_its_pace_its_reach_and_needs_free_hands() {
        let mut r = evening(1);
        allow(&mut r, true).unwrap();
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.3);
        asleep(&mut r);
        assert_eq!(work(&mut r, 1, JailWork::Tug).unwrap_err().to_string(), "out_of_reach");
        at_hole(&mut r, 1);
        assert_eq!(scoop(&mut r, 1, [0., 0.]).unwrap_err().to_string(), "not_so", "the stone is still in");
        for _ in 0..3 {
            work(&mut r, 1, JailWork::Tug).unwrap();
            assert_eq!(work(&mut r, 1, JailWork::Tug).unwrap_err().to_string(), "too_soon");
            run(&mut r, 0.7);
        }
        assert_eq!(work(&mut r, 1, JailWork::Tug).unwrap_err().to_string(), "not_so", "it lies on the floor");
        assert_eq!(scoop(&mut r, 1, [3., 0.]).unwrap_err().to_string(), "invalid_place");
        assert_eq!(scoop(&mut r, 1, [f32::NAN, 0.]).unwrap_err().to_string(), "invalid_place");
        scoop(&mut r, 1, [0., 0.]).unwrap();
        run(&mut r, 0.6);
        let sum = |r: &Room| r.jail.escape.earth.iter().map(|e| *e as i32).sum::<i32>();
        let was = sum(&r);
        scoop(&mut r, 1, [0., 0.]).unwrap();
        assert_eq!(was - sum(&r), 1, "too soon for a full one: half a spoon");
    }
    #[test]
    fn the_guard_sees_whom_he_looks_at_and_what_lies_on_his_way() {
        let [a, b] = prison_plan().guard.route;
        type Set = Box<dyn Fn(&mut Work, u64)>;
        let stands = |state: Guard, target: i32| -> Set {
            Box::new(move |w, t| { w.guard = GuardNow { state, from: t, until: t + span(60.), target, at: [-1., -6.], to: [-1., -6.], next: None }; })
        };
        let walks = |from: [f32; 2], to: [f32; 2], next: Option<(Guard, i32)>| -> Set {
            Box::new(move |w, t| { w.guard = GuardNow { state: Guard::Walk, from: t, until: t + span(60.), target: next.map_or(0, |n| n.1), at: from, to, next }; })
        };
        let cases: Vec<(&str, Set, bool)> = vec![
            ("looks at the digger", stands(Guard::Look, 1), true),
            ("looks at another", stands(Guard::Look, 2), false),
            ("raps because of the digger", stands(Guard::Rap, 1), true),
            ("raps because of another", stands(Guard::Rap, 2), false),
            ("walks towards the stone", walks(b, a, None), true),
            ("walks away from it", walks(a, b, None), false),
            ("hurries to a mug", walks(b, a, Some((Guard::Stamp, 2))), false),
            ("asleep", stands(Guard::Nod, 0), false),
            ("stamps", stands(Guard::Stamp, 2), false),
            ("salutes", stands(Guard::Salute, 2), false),
            ("at the door", stands(Guard::Door, 2), false),
            ("at the nut", stands(Guard::Crack, 2), false),
        ];
        for (name, set, sees) in cases {
            for late in [false, true] {
                let mut r = evening(2);
                allow(&mut r, true).unwrap();
                jail(&mut r, 1, 600).unwrap();
                jail(&mut r, 2, 600).unwrap();
                run(&mut r, 0.3);
                r.jail.escape.tugs = 3;
                r.jail.escape.earth[5] = 3;
                let tick = r.tick;
                set(&mut r.jail.work, tick);
                run(&mut r, if late { 1.2 } else { 0.4 });
                at_hole(&mut r, 1);
                scoop(&mut r, 1, [0., 0.]).unwrap();
                let boarded = r.jail.escape.board > r.tick;
                assert_eq!(boarded, sees && late, "{name}, late {late}: he needs a moment to turn his head");
                if boarded {
                    assert_eq!(r.jail.work.guard.state, Guard::Stamp, "{name}");
                    assert_eq!(r.jail.escape.earth[5], 3, "{name}: nothing dug is lost");
                    assert_eq!(scoop(&mut r, 1, [0., 0.]).unwrap_err().to_string(), "boarded");
                    run(&mut r, ESCAPE_BOARD + 0.1);
                    asleep(&mut r);
                    at_hole(&mut r, 1);
                    scoop(&mut r, 1, [0., 0.]).unwrap();
                    assert!(r.jail.escape.board <= r.tick);
                }
            }
        }
    }
    #[test]
    fn a_mug_a_knock_and_the_door_draw_him_away() {
        let make = || {
            let mut r = evening(2);
            allow(&mut r, true).unwrap();
            jail(&mut r, 1, 600).unwrap();
            jail(&mut r, 2, 600).unwrap();
            run(&mut r, 0.3);
            let [a, b] = prison_plan().guard.route;
            r.jail.work.guard = GuardNow { state: Guard::Walk, from: r.tick, until: r.tick + span(9.), target: 0, at: b, to: a, next: None };
            run(&mut r, 1.);
            assert!(r.escape_seen(1));
            r
        };
        let mut r = make();
        put(&mut r, 2, [4.6, 0.9, 1.6]);
        put(&mut r, 2, [4.4, 0.9, 2.6]);
        work(&mut r, 2, JailWork::Pipe { pipe: 1 }).unwrap();
        run(&mut r, 1.5);
        assert!(!r.escape_seen(1), "he looks who knocks: {:?}", r.jail.work.guard.state);
        let mut r = make();
        put(&mut r, 2, [-2.4, 0.9, -3.5]);
        work(&mut r, 2, JailWork::Shake).unwrap();
        run(&mut r, 1.5);
        assert!(!r.escape_seen(1));
        let mut r = make();
        put(&mut r, 2, [0., 0.9, -3.5]);
        work(&mut r, 2, JailWork::Rattle).unwrap();
        run(&mut r, 1.5);
        assert!(!r.escape_seen(1));
        // Not allowed: a knock on the pipes is nothing to him, as ever.
        let mut r = make();
        allow(&mut r, false).unwrap();
        put(&mut r, 2, [4.4, 0.9, 2.6]);
        work(&mut r, 2, JailWork::Pipe { pipe: 1 }).unwrap();
        assert_eq!(r.jail.work.guard.state, Guard::Walk);
    }
    #[test]
    fn the_mouse_king_warns_whoever_digs() {
        let mut r = evening(2);
        allow(&mut r, true).unwrap();
        jail(&mut r, 1, 600).unwrap();
        jail(&mut r, 2, 600).unwrap();
        run(&mut r, 0.3);
        for (digs, target, warned) in [(true, 1, true), (true, 2, false), (false, 1, false)] {
            asleep(&mut r);
            r.jail.escape.did.clear();
            r.jail.escape.tugs = 3;
            run(&mut r, 1.);
            at_hole(&mut r, 1);
            if digs {
                scoop(&mut r, 1, [0., 0.]).unwrap();
            }
            r.jail.work.mouse = MouseNow::default();
            r.jail.work.guard_do(r.tick, Guard::Look, target);
            r.step();
            assert_eq!(r.jail.work.mouse.state == Mouse::Hide, warned, "digs {digs}, he looks at {target}");
            if warned {
                run(&mut r, 0.6);
                assert!(!r.escape_seen(1), "there is time to take the spoon away");
            }
        }
    }
    #[test]
    fn the_mouse_king_shows_the_stone_only_when_allowed_and_unwatched() {
        for on in [false, true] {
            let mut r = evening(1);
            allow(&mut r, on).unwrap();
            jail(&mut r, 1, 600).unwrap();
            let (mut shown, mut first) = (0, 0.);
            for i in 0..crate::ticks(90.) {
                r.step();
                let m = r.jail.work.mouse;
                if m.state == Mouse::Point && m.arg == MOUSE_STONE && m.from == r.tick {
                    shown += 1;
                    if shown == 1 {
                        first = i as f64 / crate::ticks(1.) as f64;
                    }
                    assert!(r.escape_unwatched(), "{:?}", r.jail.work.guard.state);
                }
            }
            eprintln!("allowed {on}: shown {shown} times in 90 s, first after {first:.1} s");
            assert_eq!(shown > 1, on);
        }
    }
    #[test]
    fn one_crawls_out_on_ones_own_hands_and_knees() {
        let mut r = dug(1, &[1], 600);
        at_hole(&mut r, 1);
        crawl(&mut r, 1, [-1., 0.], 1.5);
        assert!(local(&r, 1).x < -8.1, "through the hole: {:?}", local(&r, 1));
        assert!(r.players[&1].mine && r.is_jailed(1));
        let mut t = 1.5;
        while r.jail.escape.gather == 0 {
            crawl(&mut r, 1, [-1., 0.], 0.1);
            t += 0.1;
            assert!(t < 12., "{:?}", local(&r, 1));
        }
        eprintln!("in the chamber after {t:.1} s");
        crawl(&mut r, 1, [-1., 0.], 1.);
        let at = local(&r, 1);
        assert!(at.x < -11.5 && at.x > -14.7 && at.y < 0.4, "{at:?}");
        let sentence = left(&r, 1);
        while r.jail.escape.run.is_none() {
            crawl(&mut r, 1, [0., 0.], 0.1);
            assert!(t < 12.);
            t += 0.1;
        }
        let (at, drift) = (on_estate(&r, 1), Vector::from_array(escape_plan().drift));
        assert!((at - drift).length() < 2. && !r.players[&1].mine, "{at:?}");
        assert!(r.physics.bodies[r.players[&1].body].linvel().y > 4.);
        let (mut top, mut lands) = (0f32, 0.);
        for i in 0..crate::ticks(3.) {
            crawl(&mut r, 1, [0., 0.], 0.02);
            top = top.max(on_estate(&r, 1).y);
            if lands == 0. && i > 10 && r.players[&1].grounded {
                lands = i as f64 / crate::ticks(1.) as f64;
            }
        }
        let at = on_estate(&r, 1);
        eprintln!("flew to {top:.2}, on the ground after {lands:.2} s at {at:?}; {sentence:.1} s were left");
        assert!(top > drift.y + 1.6 && lands > 0.4 && at.y < drift.y + 1.6 && (at - drift).length() < 6.);
    }
    #[test]
    fn all_together_at_once_and_those_who_stay_sit_on() {
        // Nobody else in the mine: three seconds. Somebody still in it: fifteen, and whoever comes meanwhile comes along.
        let mut r = dug(3, &[1, 2, 3], 600);
        into_chamber(&mut r, 1);
        run(&mut r, 10.);
        assert!(r.jail.escape.run.is_none() && r.jail.escape.gather > r.tick);
        into_chamber(&mut r, 2);
        run(&mut r, 4.);
        assert!(r.jail.escape.run.is_none());
        run(&mut r, 1.2);
        assert_eq!(r.escape_runners(), [1, 2]);
        assert!(in_mine(&r, 3) && told(&r, "gone"));
        at_hole(&mut r, 3);
        crawl(&mut r, 3, [-1., 0.], 3.);
        assert!(local(&r, 3).x > -7.85, "once an evening: {:?}", local(&r, 3));
        assert_eq!(allow(&mut r, true).err().map(|e| e.to_string()), Some("escape_used".into()));
        // One comes back before the snow goes: nothing happens.
        let mut r = dug(2, &[1, 2], 600);
        into_chamber(&mut r, 1);
        run(&mut r, 5.);
        at_hole(&mut r, 1);
        run(&mut r, 15.);
        assert!(r.jail.escape.run.is_none() && r.jail.escape.gather == 0);
        assert!(in_mine(&r, 1));
    }
    #[test]
    fn a_sentence_does_not_end_under_the_snow() {
        let mut r = dug(2, &[1, 2], 600);
        r.jail.inside.get_mut(&1).unwrap().until = r.tick + span(2.);
        into_chamber(&mut r, 1);
        run(&mut r, 6.);
        assert!(r.is_jailed(1) && local(&r, 1).x < -11.);
        at_hole(&mut r, 1);
        run(&mut r, 0.2);
        assert!(!r.is_jailed(1), "back in the mine it does");
    }
    #[test]
    fn a_minute_later_one_is_free_where_one_stands() {
        let mut r = out(2, &[1], 600);
        assert!(!r.players[&1].mine && r.is_jailed(1));
        let wire = r.snapshot()["jail"]["inside"]["1"][0].as_u64().unwrap();
        alive(&mut r, &[1], 30.);
        assert_eq!(r.snapshot()["jail"]["inside"]["1"][0].as_u64().unwrap(), wire, "the sentence stands still");
        place(&mut r, 1, far());
        let warp = r.players[&1].warp;
        alive(&mut r, &[1], 31.);
        assert!(!r.is_jailed(1) && r.jail.escape.run.is_none());
        assert_eq!(r.players[&1].warp, warp, "nobody is moved");
        assert!((on_estate(&r, 1) - far()).length() < 2., "{:?}", on_estate(&r, 1));
        assert_eq!(news(&r).last().unwrap(), "fled guest1");
        // And as free as anybody.
        r.quest_command(HOST, QuestCommand::PartyOpen { mode: "tag".into(), seconds: 60 }).unwrap();
        assert!(r.party_eligible(1));
    }
    #[test]
    fn a_touch_after_six_seconds_brings_one_back_with_the_rest_of_the_sentence() {
        let mut r = out(2, &[1], 600);
        let rest = r.jail.escape.run.as_ref().unwrap().who[&1].left as f64 / crate::ticks(1.) as f64;
        place(&mut r, 1, far());
        place(&mut r, 2, far() + Vector::X * 0.9);
        alive(&mut r, &[1, 2], 5.5);
        assert!(!r.jail.caught(1), "a head start");
        place(&mut r, 2, far() + Vector::X * 0.9);
        alive(&mut r, &[1, 2], 0.7);
        assert!(r.jail.caught(1));
        let at = on_estate(&r, 1);
        for _ in 0..crate::ticks(1.) {
            let seq = r.players[&1].last_seq + 1;
            r.input(1, Input { seq, direction: [0., 1.], sprint: true, ..Default::default() }).unwrap();
            r.step();
        }
        assert!((on_estate(&r, 1) - at).length() < 3.2 && !r.players[&1].mine, "in the snow, and no further");
        run(&mut r, 0.8);
        assert!(in_mine(&r, 1));
        // (And three minutes for being caught, prison_ways_tests.rs.)
        assert!((left(&r, 1) - rest - CAUGHT_YARD).abs() < 0.6, "{} of {rest}", left(&r, 1));
        assert_eq!(news(&r).last().unwrap(), "caught guest1");
        assert!(r.jail.escape.run.is_none() && r.jail.work.picks.contains(&1));
        // Nothing comes of it a second time.
        run(&mut r, 60.);
        assert!(in_mine(&r, 1));
    }
    #[test]
    fn who_catches_and_who_does_not() {
        type Set = fn(&mut Room);
        let cases: [(&str, Set, bool); 7] = [
            ("a guest", |_| {}, true),
            ("a fugitive", |r| { r.jail.escape.run.as_mut().unwrap().who.insert(2, Runner { left: 1, ..Default::default() }); r.jail.inside.insert(2, Sentence { until: 1 << 40, total: 1, cut: 0, rung: false, own: false }); }, false),
            ("the DJ", |r| { r.leave(102).unwrap(); r.set_role(2, StageRole::Dj).unwrap(); }, false),
            ("one of a team in a room", |r| { r.quest_command(HOST, QuestCommand::Assign { actor: 2, team: 1 }).unwrap(); r.quest_command(HOST, QuestCommand::Assign { actor: 3, team: 1 }).unwrap(); r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap(); let at = r.map.point([0., 0., 0.]) + far(); r.warp(2, at, None); }, false),
            ("somebody lying down", |r| { r.input(2, Input { seq: 90000, tumble: true, ..Default::default() }).unwrap(); r.step(); }, false),
            ("somebody seated", |r| { r.seats[0] = 2; r.players.get_mut(&2).unwrap().seat = Some(0); }, false),
            ("a host", |r| { r.set_role(2, StageRole::Host).unwrap(); }, true),
        ];
        for (name, set, catches) in cases {
            let mut r = out(4, &[1], 600);
            place(&mut r, 1, far());
            alive(&mut r, &[1, 2], ESCAPE_START);
            set(&mut r);
            for _ in 0..5 {
                place(&mut r, 1, far());
                place(&mut r, 2, far() + Vector::X * 0.8);
                r.step();
            }
            assert_eq!(r.jail.caught(1), catches, "{name}");
        }
    }
    #[test]
    fn who_is_far_away_catches_whom_they_touch_on_their_own_screen() {
        // Both run the same way as fast, the catcher `gap` behind: his game draws the runner `late` s ago.
        let claim = |late: f64, gap: f32, side: f32| {
            let mut r = out(2, &[1], 600);
            place(&mut r, 1, far());
            place(&mut r, 2, Vector::new(0., 1.2, -20.));
            let begin = r.quest_command(2, QuestCommand::JailWork { k: JailWork::Catch { who: 1 } });
            assert_eq!(begin.unwrap_err().to_string(), "not_so", "not in the first seconds");
            alive(&mut r, &[1, 2], ESCAPE_START + 0.2);
            let lead = Vector::new(20., 1.2, -48.);
            let mut z = 0.;
            for _ in 0..crate::ticks(0.8) {
                z += 5.5 / crate::ticks(1.) as f32;
                place(&mut r, 1, lead + Vector::Z * z);
                place(&mut r, 2, lead + Vector::new(side, 0., z - gap));
                r.step();
            }
            assert!(!r.jail.caught(1), "nobody touches anybody by himself");
            let drawn = (gap - 5.5 * late as f32).hypot(side);
            (drawn, r.quest_command(2, QuestCommand::JailWork { k: JailWork::Catch { who: 1 } }).is_ok() && r.jail.caught(1))
        };
        for (late, gap) in [(0.1, 1.3), (0.15, 1.5), (0.2, 1.75), (0.28, 1.95)] {
            let (drawn, caught) = claim(late, gap, 0.);
            assert!(drawn < 0.8 && caught, "{late}: {drawn}");
        }
        // Further than anybody could honestly see him touched, or past him at arm's length.
        assert!(!claim(0.3, 2.3, 0.).1);
        assert!(!claim(0.15, 0., 1.6).1);
        assert!(!claim(0.15, 6., 0.).1);
    }
    #[test]
    fn a_claim_is_only_for_those_who_hunt() {
        let mut r = out(3, &[1, 2], 600);
        alive(&mut r, &[1, 2, 3], ESCAPE_START + 0.5);
        place(&mut r, 1, far());
        place(&mut r, 2, far() + Vector::X * 1.2);
        place(&mut r, 3, Vector::new(0., 1.2, -20.));
        r.step();
        let claim = |r: &mut Room, a: i32, who: i32| r.quest_command(a, QuestCommand::JailWork { k: JailWork::Catch { who } });
        assert!(claim(&mut r, 2, 1).is_err(), "a fugitive catches nobody");
        assert!(claim(&mut r, 3, 9).is_err() && claim(&mut r, 3, 3).is_err() && claim(&mut r, 3, 1).is_err());
        assert!(!r.jail.caught(1) && !r.jail.caught(2));
        place(&mut r, 3, far() - Vector::X * 1.2);
        r.step();
        claim(&mut r, 3, 1).unwrap();
        assert!(r.jail.caught(1));
        let since = r.jail.escape.run.as_ref().unwrap().who[&1].caught;
        r.step();
        claim(&mut r, 3, 1).unwrap();
        assert_eq!(r.jail.escape.run.as_ref().unwrap().who[&1].caught, since, "once is enough");
    }
    #[test]
    fn whoever_is_caught_goes_down_away_from_the_hand_and_does_not_run_on() {
        let mut r = out(2, &[1], 600);
        alive(&mut r, &[1, 2], ESCAPE_START + 0.5);
        place(&mut r, 1, far());
        place(&mut r, 2, far() - Vector::X * 0.9);
        alive(&mut r, &[2], 0.06);
        assert!(r.jail.caught(1) && r.players[&1].tumble.is_some());
        let mut most = 0.0f32;
        // All the time with every key down.
        for i in 0..crate::ticks(ESCAPE_HELD - 0.1) {
            let seq = r.players[&1].last_seq + 1;
            r.input(1, Input { seq, direction: [1., 0.], sprint: true, jump: i % 10 < 5, ..Default::default() }).unwrap();
            r.step();
            most = most.max((on_estate(&r, 1) - far()).length());
        }
        let lies = on_estate(&r, 1);
        assert!(lies.x > far().x + 0.4 && most < 3.2, "{lies:?} {most}");
        assert!(r.tumble_hits.is_empty() && r.players[&2].tumble.is_none(), "and whoever caught them stands");
        alive(&mut r, &[1, 2], 0.3);
        assert!(in_mine(&r, 1) && r.players[&1].tumble.is_none() && r.players[&1].knocked.is_none(), "on their feet in the mine");
    }
    // ---- together with the robe, the friends at the bars and the dice (prison_life.rs, prison_dice.rs)
    fn robe(r: &Room, actor: i32) -> Option<u64> {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap()["robe"].as_u64()
    }
    fn visit(r: &mut Room, actor: i32, whom: i32) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailVisit { actor: whom })
    }
    #[test]
    fn the_robe_stays_on_for_the_minute_and_comes_off_whoever_got_away() {
        let mut r = out(3, &[1, 2], 600);
        let on = robe(&r, 1);
        assert!(on.is_some_and(|n| n >= 10) && robe(&r, 2).is_some_and(|n| n >= 10));
        alive(&mut r, &[1, 2, 3], ESCAPE_START + 0.5);
        place(&mut r, 1, far());
        place(&mut r, 3, far() + Vector::X * 0.8);
        alive(&mut r, &[1, 2, 3], 2.5);
        assert!(in_mine(&r, 1) && robe(&r, 1) == on, "caught, it is still on");
        place(&mut r, 3, Vector::new(0., 1.2, -20.));
        place(&mut r, 2, far());
        assert!(robe(&r, 2).is_some_and(|n| n >= 10));
        alive(&mut r, &[1, 2, 3], ESCAPE_RUN);
        assert!(!r.is_jailed(2) && robe(&r, 2) == Some(0));
    }
    #[test]
    fn a_friend_at_the_bars_draws_his_look_and_goes_home_to_chase_or_to_cheer() {
        let mut r = evening(4);
        allow(&mut r, true).unwrap();
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        // Whoever comes has all his attention: behind his back one may dig.
        r.jail.work.guard_do(r.tick, Guard::Walk, 0);
        visit(&mut r, 2, 1).unwrap();
        run(&mut r, ESCAPE_TURN + 0.3);
        assert!(r.jail.work.guard.state == Guard::Look && r.jail.work.guard.target == 2, "{:?} {}", r.jail.work.guard.state, r.jail.work.guard.target);
        at_hole(&mut r, 1);
        work(&mut r, 1, JailWork::Tug).unwrap();
        assert!(!told(&r, "board") && r.jail.escape.tugs == 1);
        run(&mut r, 1.);
        dig(&mut r, 1);
        for _ in 0..crate::ticks(20.) {
            if r.jail.escape.run.is_none() {
                crawl(&mut r, 1, [0., 0.], 0.02);
                into_chamber(&mut r, 1);
            }
        }
        assert!(r.jail.escape.runs(1));
        assert_eq!(visit(&mut r, 3, 1).unwrap_err().to_string(), "not_jailed", "nobody is behind those bars");
        alive(&mut r, &[1, 2, 3], GUEST_LINGERS + 0.4);
        assert!(!r.players[&2].mine && r.jail.life.guests.is_empty(), "the friend is home again");
        alive(&mut r, &[1, 2, 3], ESCAPE_START);
        place(&mut r, 1, far());
        place(&mut r, 2, far() + Vector::X * 0.8);
        alive(&mut r, &[1, 2, 3], 2.5);
        assert!(in_mine(&r, 1), "and may be the one who catches");
        visit(&mut r, 2, 1).unwrap();
    }
    #[test]
    fn a_visitor_calls_him_over_and_wakes_him_if_he_sleeps() {
        let mut r = evening(3);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 5.);
        let call = |r: &mut Room, who: i32| work(r, who, JailWork::Call);
        assert_eq!(call(&mut r, 1).unwrap_err().to_string(), "not_visiting");
        assert_eq!(call(&mut r, 2).unwrap_err().to_string(), "not_visiting");
        visit(&mut r, 2, 1).unwrap();
        // On his round, or with his eyes on the one who digs: he turns to the caller at once.
        for state in [Guard::Walk, Guard::Look, Guard::Rap, Guard::Stamp] {
            run(&mut r, ESCAPE_CALL);
            r.jail.work.guard_do(r.tick, state, 1);
            r.jail.work.guard.until = r.tick + span(20.);
            call(&mut r, 2).unwrap();
            assert_eq!((r.jail.work.guard.state, r.jail.work.guard.target), (Guard::Look, 2));
            assert!(!r.escape_faces(1));
            assert_eq!(call(&mut r, 2).unwrap_err().to_string(), "too_soon");
        }
        // Asleep he wakes, and is looking at them a moment later.
        run(&mut r, ESCAPE_CALL);
        asleep(&mut r);
        call(&mut r, 2).unwrap();
        assert!(r.jail.work.guard.state == Guard::Wake);
        run(&mut r, 1.3);
        assert_eq!((r.jail.work.guard.state, r.jail.work.guard.target), (Guard::Look, 2));
        // What matters more to him goes on: he unlocks, he stamps.
        run(&mut r, ESCAPE_CALL);
        r.jail.work.guard_do(r.tick, Guard::Door, 1);
        call(&mut r, 2).unwrap();
        assert!(r.jail.work.guard.state == Guard::Door);
        run(&mut r, ESCAPE_CALL_BUSY + 0.1);
        r.jail.work.guard_do(r.tick, Guard::Walk, 0);
        call(&mut r, 2).unwrap();
        assert!(r.jail.work.guard.state == Guard::Look, "as soon as he has time");
        // On his way to rap at whoever is idle: that can wait.
        run(&mut r, ESCAPE_CALL);
        r.jail.work.guard_walk(r.tick, [-5., -5.6], Some((Guard::Rap, 1)));
        call(&mut r, 2).unwrap();
        assert_eq!((r.jail.work.guard.state, r.jail.work.guard.target), (Guard::Look, 2));
    }
    #[test]
    fn with_a_friend_who_calls_one_digs_quicker_than_alone() {
        // The one who digs stops whenever he looks their way, as a careful person does; how long until one is through.
        let through = |friend: bool| {
            let mut sum = 0.;
            for seed in 1..=6u64 {
                let mut r = evening(2);
                allow(&mut r, true).unwrap();
                jail(&mut r, 1, 600).unwrap();
                r.jail.work.seed = seed * 7919 | 1;
                if friend {
                    visit(&mut r, 2, 1).unwrap();
                }
                run(&mut r, 6.);
                let (began, mut next) = (r.tick, 0);
                while !r.jail.escape.open(r.tick) && r.tick < began + span(570.) {
                    let asleep = r.jail.work.guard.state == Guard::Nod;
                    if friend && !asleep {
                        let _ = work(&mut r, 2, JailWork::Call);
                    }
                    if r.tick >= next && !r.escape_faces(1) {
                        at_hole(&mut r, 1);
                        let i = r.jail.escape.earth.iter().position(|e| *e > 0).unwrap_or(0);
                        let e = escape_plan();
                        let at = [((i % EARTH_WIDE) as f32 + 0.5) / EARTH_WIDE as f32 * e.wide - e.wide / 2., ((i / EARTH_WIDE) as f32 + 0.5) / EARTH_TALL as f32 * e.high - e.high / 2.];
                        let done = if r.jail.escape.tugs < ESCAPE_TUGS { work(&mut r, 1, JailWork::Tug) } else { scoop(&mut r, 1, at) };
                        if done.is_ok() {
                            next = r.tick + span(1.35);
                        }
                    }
                    r.step();
                }
                assert!(r.jail.escape.open(r.tick), "seed {seed}, friend {friend}: not through within a sentence");
                assert!(!told(&r, "board"), "nobody careful is caught");
                sum += (r.tick - began) as f64 / crate::ticks(1.) as f64;
            }
            sum / 6.
        };
        let (alone, two) = (through(false), through(true));
        eprintln!("through alone in {alone:.0} s, with a friend who calls in {two:.0} s");
        assert!(two < alone - 5., "{alone:.0} {two:.0}");
    }
    #[test]
    fn the_mouse_king_finishes_his_throw_first() {
        let mut r = evening(2);
        allow(&mut r, true).unwrap();
        for a in [1, 2] {
            jail(&mut r, a, 600).unwrap();
        }
        run(&mut r, 0.5);
        r.jail.work.cart.load = vec![0, 0];
        let [x, _, z] = prison_plan().life.dice;
        put(&mut r, 2, [x - 1., 0.9, z]);
        r.step();
        work(&mut r, 2, JailWork::Dice).unwrap();
        r.jail.escape.sign = 0;
        while r.jail.work.dice.is_some() {
            asleep(&mut r);
            r.step();
            let m = &r.jail.work.mouse;
            assert!(m.state != Mouse::Hide || r.jail.work.dice.as_ref().is_none_or(|d| d.won()), "{:?} {}", m.state, m.arg);
            assert!((m.state, m.arg) != (Mouse::Point, MOUSE_STONE));
        }
        for _ in 0..crate::ticks(12.) {
            asleep(&mut r);
            r.step();
            if (r.jail.work.mouse.state, r.jail.work.mouse.arg) == (Mouse::Point, MOUSE_STONE) {
                return;
            }
        }
        panic!("then he shows it");
    }
    #[test]
    fn work_done_in_the_mine_is_not_counted_for_those_outside() {
        let mut r = out(3, &[1], 600);
        jail(&mut r, 2, 600).unwrap();
        let (until, cut, left) = (r.jail.inside[&1].until, r.jail.inside[&1].cut, r.jail.escape.run.as_ref().unwrap().who[&1].left);
        r.jail_cut(30);
        assert_eq!((r.jail.inside[&1].until, r.jail.inside[&1].cut, r.jail.escape.run.as_ref().unwrap().who[&1].left), (until, cut, left));
        assert!(r.jail.inside[&2].cut > 0);
    }
    #[test]
    fn nobody_is_caught_through_a_wall() {
        let mut r = out(2, &[1], 600);
        alive(&mut r, &[1, 2], ESCAPE_START + 0.5);
        // The courtyard's west wall stands at x -13.4.
        for _ in 0..10 {
            place(&mut r, 1, Vector::new(-13.95, 1.0, -20.));
            place(&mut r, 2, Vector::new(-12.95, 1.0, -20.));
            r.step();
        }
        let (a, b) = (on_estate(&r, 1), on_estate(&r, 2));
        assert!((a - b).length() < ESCAPE_TOUCH + 0.4, "{a:?} {b:?}");
        assert!(!r.jail.caught(1), "{a:?} {b:?}");
    }
    #[test]
    fn a_snowball_slows_for_a_moment_and_only_a_fugitive() {
        let mut r = out(2, &[1], 600);
        alive(&mut r, &[1], 3.);
        assert_eq!(r.jail.pace(1, r.tick), ESCAPE_PACE);
        r.snow_caught(vec![(1, 2, Vector::new(9., 0., 0.), 0.3), (2, 1, Vector::new(9., 0., 0.), 0.3)], &[]);
        assert_eq!((r.jail.pace(1, r.tick), r.jail.pace(2, r.tick)), (ESCAPE_SNOWED, 1.));
        // On the legs: a second of running, hit and not.
        let mut way = |r: &mut Room| {
            place(r, 1, far());
            let from = on_estate(r, 1);
            for _ in 0..crate::ticks(1.) {
                let seq = r.players[&1].last_seq + 1;
                r.input(1, Input { seq, direction: [0., 1.], sprint: true, ..Default::default() }).unwrap();
                r.step();
            }
            (on_estate(r, 1) - from).length()
        };
        let slow = way(&mut r);
        alive(&mut r, &[1], 1.);
        let fast = way(&mut r);
        eprintln!("a second of sprint: {slow:.2} m hit, {fast:.2} m not");
        assert!(slow < fast * 0.75);
    }
    #[test]
    fn leaving_counts_as_caught() {
        for wait in [0.5, 20.] {
            let mut r = out(1, &[1], 600);
            let rest = r.jail.escape.run.as_ref().unwrap().who[&1].left as f64 / crate::ticks(1.) as f64;
            alive(&mut r, &[1], wait);
            r.leave(1).unwrap();
            run(&mut r, 70.);
            assert!(r.jail.escape.run.is_none());
            r.join(5, "Guest1".into()).unwrap();
            run(&mut r, 0.3);
            assert!(in_mine(&r, 5));
            assert!((left(&r, 5) - rest - CAUGHT_YARD).abs() < 0.6, "{} of {rest}", left(&r, 5));
        }
        // From under the snow too.
        let mut r = dug(2, &[1, 2], 600);
        into_chamber(&mut r, 1);
        run(&mut r, 1.);
        r.leave(1).unwrap();
        run(&mut r, 1.);
        assert_eq!(r.jail.escape.gather, 0);
        r.join(5, "guest1".into()).unwrap();
        run(&mut r, 0.3);
        assert!(in_mine(&r, 5));
    }
    #[test]
    fn a_crash_outside_is_no_way_out() {
        // The old connection hangs on; the same name comes back.
        let mut r = out(1, &[1], 600);
        alive(&mut r, &[1], 2.);
        run(&mut r, 5.);
        r.join(5, "guest1".into()).unwrap();
        run(&mut r, 4.);
        assert!(in_mine(&r, 5) && in_mine(&r, 1) && r.jail.escape.run.is_none());
        assert!(left(&r, 5) > 400. && left(&r, 5) <= 600.);
        r.leave(1).unwrap();
        run(&mut r, 1.);
        assert!(in_mine(&r, 5) && r.jail.away.is_empty());
        // Nobody comes back: at the end of the minute the silent one sits again.
        let mut r = out(1, &[1], 600);
        alive(&mut r, &[1], 2.);
        run(&mut r, 60.);
        assert!(in_mine(&r, 1), "{:?}", news(&r));
    }
    #[test]
    fn what_a_host_does_in_the_middle_of_it() {
        type Set = fn(&mut Room);
        // (what, done, sits in the mine afterwards)
        let cases: [(&str, Set, bool); 6] = [
            ("the switch", |r| allow(r, false).unwrap(), true),
            ("a new sentence", |r| jail(r, 1, 60).unwrap(), true),
            ("lets them go", |r| r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap(), false),
            ("sends them home", |r| r.quest_command(HOST, QuestCommand::Home { actor: 1 }).unwrap(), false),
            ("makes them a host", |r| r.set_role(1, StageRole::Host).unwrap(), false),
            ("a reset", |r| r.quest_command(HOST, QuestCommand::Reset).unwrap(), false),
        ];
        for (name, act, sits) in cases {
            for caught in [false, true] {
                let mut r = out(2, &[1], 600);
                alive(&mut r, &[1], ESCAPE_START + 0.2);
                if caught {
                    let at = on_estate(&r, 1);
                    place(&mut r, 2, at + Vector::X * 0.6);
                    r.step();
                    assert!(r.jail.caught(1));
                }
                act(&mut r);
                alive(&mut r, &[1], 2.);
                assert_eq!(in_mine(&r, 1), sits, "{name}, caught {caught}");
                assert_eq!(r.is_jailed(1), sits, "{name}, caught {caught}");
                assert!(!r.jail.caught(1) && r.escape_runners().is_empty() && r.jail.escape.run.is_none(), "{name}");
                if name == "a new sentence" {
                    assert!((left(&r, 1) - 58.).abs() < 0.3, "{}", left(&r, 1));
                }
                alive(&mut r, &[1], 61.);
                assert!(!news(&r).iter().any(|n| n.starts_with("fled")), "{name}: {:?}", news(&r));
            }
        }
    }
    #[test]
    fn games_and_rooms_go_by_a_fugitive() {
        let mut r = out(5, &[1], 600);
        alive(&mut r, &[1], 2.);
        let stays = |r: &mut Room, what: &str| {
            alive(r, &[1], 0.3);
            assert!(r.jail.escape.runs(1) && r.players[&1].wing.is_none() && !r.activities.riding(&1), "{what}");
            let at = on_estate(r, 1);
            assert!((at - Vector::from_array(escape_plan().drift)).length() < 8., "{what}: {at:?}");
        };
        r.quest_command(HOST, QuestCommand::Gather).unwrap();
        stays(&mut r, "gather");
        r.quest_command(HOST, QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
        r.quest_command(HOST, QuestCommand::Assign { actor: 2, team: 1 }).unwrap();
        r.quest_command(HOST, QuestCommand::Assign { actor: 3, team: 1 }).unwrap();
        for place in ["train", "hall"] {
            r.quest_command(HOST, QuestCommand::Send { team: 1, place: place.into() }).unwrap();
            stays(&mut r, place);
        }
        r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
        stays(&mut r, "a room starts");
        r.quest_command(HOST, QuestCommand::PartyOpen { mode: "hide".into(), seconds: 0 }).unwrap();
        assert_eq!(r.action(1, Action::Quest { command: QuestCommand::PartyJoin { join: true } }).unwrap_err().to_string(), "jailed");
        assert_eq!(r.quest_command(HOST, QuestCommand::PartyStart { actors: vec![4, 5, 2] }).unwrap_err().to_string(), "escape_running");
        stays(&mut r, "hide and seek");
        for action in [Action::Sit { seat: 0 }, Action::Board { berth: 0 }, Action::SnowMake] {
            assert_eq!(r.action(1, action).unwrap_err().to_string(), "jailed");
        }
    }
    #[test]
    fn no_way_out_while_others_play() {
        let mut r = dug(5, &[1], 600);
        r.quest_command(HOST, QuestCommand::PartyOpen { mode: "tag".into(), seconds: 60 }).unwrap();
        run(&mut r, 0.1);
        assert!(r.jail.escape.open(r.tick), "a sign-up is no game yet");
        // Somebody already under the snow: the game waits.
        into_chamber(&mut r, 1);
        run(&mut r, 0.2);
        assert_eq!(r.quest_command(HOST, QuestCommand::PartyStart { actors: vec![2, 3, 4] }).unwrap_err().to_string(), "escape_running");
        at_hole(&mut r, 1);
        run(&mut r, 0.2);
        r.quest_command(HOST, QuestCommand::PartyStart { actors: vec![2, 3, 4] }).unwrap();
        run(&mut r, 0.2);
        assert!(!r.jail.escape.open(r.tick));
        at_hole(&mut r, 1);
        crawl(&mut r, 1, [-1., 0.], 3.);
        assert!(in_mine(&r, 1) && local(&r, 1).x > -7.85);
        let revision = r.revision;
        run(&mut r, 0.02);
        assert!(r.revision - revision < 3, "no news every step");
        r.quest_command(HOST, QuestCommand::PartyStop).unwrap();
        run(&mut r, 0.1);
        assert!(r.jail.escape.open(r.tick));
    }
    #[test]
    fn a_fugitive_keeps_to_the_grounds() {
        type Set = fn(&mut Room);
        let places: [(&str, Set); 4] = [
            ("a door one finds oneself", |r| { let p = r.players.get_mut(&1).unwrap(); p.set_doorway(&mut r.physics, true); }),
            ("a seat", |r| { r.seats[0] = 1; r.players.get_mut(&1).unwrap().seat = Some(0); }),
            ("a room", |r| { let at = r.map.point(r.map.quest.as_ref().unwrap().rooms[0].spawns[0]); r.warp(1, at, Some(0)); }),
            ("the train", |r| r.quest_to_train(1).unwrap()),
        ];
        for (name, set) in places {
            let mut r = out(1, &[1], 600);
            alive(&mut r, &[1], 3.);
            let was = on_estate(&r, 1);
            set(&mut r);
            alive(&mut r, &[1], 0.5);
            let p = &r.players[&1];
            assert!(!p.in_doorway() && p.seat.is_none() && p.wing.is_none() && !r.activities.riding(&1), "{name}");
            assert!((on_estate(&r, 1) - was).length() < 0.6 && r.jail.escape.runs(1), "{name}: {:?} from {was:?}", on_estate(&r, 1));
        }
    }
    #[test]
    fn twelve_at_once() {
        let who: Vec<i32> = (1..=12).collect();
        let mut r = out(13, &who, 600);
        assert_eq!(r.escape_runners(), who);
        for a in 1..=12 {
            for b in 1..a {
                assert!((on_estate(&r, a) - on_estate(&r, b)).length() > 0.4, "{a} and {b}");
            }
        }
        alive(&mut r, &who, 3.);
        for a in &who {
            let at = on_estate(&r, *a);
            assert!((at - Vector::from_array(escape_plan().drift)).length() < 7. && at.y < 2.2 && at.y > 0.3, "{a}: {at:?}");
        }
        let state = r.snapshot()["jail"].to_string();
        eprintln!("the mine's part of the state with twelve outside: {} bytes", state.len());
        // One of them is caught, one leaves, the rest are free.
        place(&mut r, 1, far());
        alive(&mut r, &who, 3.2);
        place(&mut r, 13, far() + Vector::X * 0.7);
        place(&mut r, 1, far());
        r.step();
        r.leave(2).unwrap();
        alive(&mut r, &who, 56.);
        assert!(in_mine(&r, 1), "{:?}", news(&r));
        assert!((3..=12).all(|a| !r.is_jailed(a)), "{:?}", news(&r));
        assert!(r.jail.escape.run.is_none());
    }
    #[test]
    fn everybody_hears_how_it_ended_for_all_twelve_and_that_a_host_stopped_it() {
        let who: Vec<i32> = (1..=12).collect();
        let mut r = out(14, &who, 600);
        for a in &who {
            place(&mut r, *a, far() + Vector::X * (*a as f32 * 0.4));
        }
        place(&mut r, 13, Vector::new(0., 1.2, -20.));
        place(&mut r, 14, Vector::new(0., 1.2, -20.));
        alive(&mut r, &(1..=14).collect::<Vec<_>>(), ESCAPE_RUN + 1.);
        let told = r.snapshot()["jail"]["escape"]["fates"].clone();
        let fled: std::collections::BTreeSet<i64> = told.as_array().unwrap().iter().filter(|f| f[1] == "fled").map(|f| f[3].as_i64().unwrap()).collect();
        assert_eq!(fled.len(), 12, "{told}");
        assert_eq!(r.snapshot()["jail"]["escape"]["stopped"], 0);
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        assert_eq!(r.snapshot()["jail"]["escape"]["fates"], json!([]));
        // Forbidden while nobody is on the way: nothing to tell. Stopped in the middle: told once.
        allow(&mut r, true).unwrap();
        allow(&mut r, false).unwrap();
        assert_eq!(r.snapshot()["jail"]["escape"]["stopped"], 0);
        let mut r = out(3, &[1, 2], 600);
        alive(&mut r, &[1, 2, 3], 2.);
        allow(&mut r, false).unwrap();
        assert_eq!(r.snapshot()["jail"]["escape"]["stopped"], r.tick);
        assert_eq!(r.snapshot()["jail"]["escape"]["fates"], json!([]));
    }
    #[test]
    fn the_drift_lies_there_only_while_it_may_burst() {
        let mut r = evening(1);
        assert!(r.jail.escape.drift.is_none());
        let drift = Vector::from_array(escape_plan().drift);
        place(&mut r, 1, drift + Vector::Y * 1.);
        allow(&mut r, true).unwrap();
        run(&mut r, 0.5);
        assert!(r.jail.escape.drift.is_none(), "not on top of anybody");
        place(&mut r, 1, drift + Vector::new(-5., 1., 0.));
        run(&mut r, 0.1);
        assert!(r.jail.escape.drift.is_some());
        // Solid, and free of walls: one walks against it and not through it.
        place(&mut r, 1, drift + Vector::new(0., 2.6, 0.));
        run(&mut r, 1.5);
        let at = on_estate(&r, 1);
        eprintln!("standing on the drift: {at:?}");
        assert!((at.y - 0.85 - drift.y - 1.0).abs() < 0.15, "{at:?}");
        allow(&mut r, false).unwrap();
        run(&mut r, 0.1);
        assert!(r.jail.escape.drift.is_none());
    }
    /// How long one person alone needs who digs only when it is safe, with a person's own delay, and never does anything else.
    #[test]
    fn one_alone_gets_through_within_a_sentence() {
        let (mut took, mut boards) = (vec![], 0);
        for seed in 1..=16u64 {
            let mut r = evening(1);
            r.quest.coin_seed = seed * 7919;
            allow(&mut r, true).unwrap();
            jail(&mut r, 1, 600).unwrap();
            let from = r.tick;
            let mut unseen = 0;
            while !r.jail.escape.open(r.tick) && r.tick < from + span(400.) {
                r.step();
                at_hole(&mut r, 1);
                // What a watchful person goes by: his face has not been this way for a third of a second.
                let watched = { let was = r.jail.work.guard.from; r.jail.work.guard.from = was.min(r.tick.saturating_sub(span(1.))); let s = r.escape_seen(1); r.jail.work.guard.from = was; s };
                unseen = if watched { 0 } else { unseen + 1 };
                if unseen > span(0.35) && r.tick >= r.jail.escape.board {
                    let k = if r.jail.escape.tugs < 3 { JailWork::Tug } else { JailWork::Scoop { full: true, at: [0., 0.] } };
                    if r.jail.escape.did.get(&1).is_none_or(|t| r.tick >= t + span(1.2)) {
                        work(&mut r, 1, k).unwrap();
                        boards += (r.jail.escape.board > r.tick) as i32;
                    }
                }
            }
            took.push((r.tick - from) as f64 / crate::ticks(1.) as f64);
        }
        took.sort_by(f64::total_cmp);
        eprintln!("alone: {took:.0?} s, boarded {boards} times in 16");
        assert!(took[8] < 170. && took[8] > 45., "{took:?}");
    }
}
