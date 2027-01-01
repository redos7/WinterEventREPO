#[cfg(test)]
mod new_year_tests {
    //! Midnight in Moscow with a clock in the test's own hand.
    use super::*;

    /// 31 December 2026, 21:00:00 UTC: 1 January 2027 in Moscow.
    const MIDNIGHT: f64 = 1_798_750_800.;
    const STEP: f64 = 1. / crate::TICK_HZ as f64;

    /// A room as a world finds it that starts so many seconds from the moment (less than nothing: before it).
    fn room(from: f64) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("year".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=2 { r.join(a, format!("guest {a}")).unwrap(); }
        // (An evening that has gone on for a while.)
        r.tick = crate::ticks(3600.);
        r.new_year.wall = MIDNIGHT + from;
        r
    }
    fn now(r: &Room) -> f64 { r.new_year.wall - MIDNIGHT }
    /// One tick, which took so long by the clock.
    fn step(r: &mut Room, took: f64) { r.new_year.wall += took; r.tick += 1; r.tree_step(); }
    fn go(r: &mut Room, seconds: f64) { for _ in 0..(seconds / STEP).round() as u64 { step(r, STEP); } }
    fn tree(r: &mut Room, k: Value) -> Result<()> { r.action(1, serde_json::from_value(json!({"action":"quest","command":{"do":"tree","k":k}})).unwrap()) }
    /// Every change of the tree's phase until so many seconds after the moment: what it became, and by the clock when.
    fn watch(r: &mut Room, until: f64, took: impl Fn(u64) -> f64) -> Vec<(u8, f64)> {
        let (mut seen, mut was, mut n) = (Vec::new(), r.great_tree.phase, 0);
        while now(r) < until {
            step(r, took(n));
            n += 1;
            if r.great_tree.phase != was { was = r.great_tree.phase; seen.push((was, now(r))); }
        }
        seen
    }
    fn close(seen: &[(u8, f64)], wanted: &[(u8, f64)]) {
        assert_eq!(seen.iter().map(|s| s.0).collect::<Vec<_>>(), wanted.iter().map(|w| w.0).collect::<Vec<_>>(), "{seen:?}");
        for (s, w) in seen.iter().zip(wanted) { assert!((s.1 - w.1).abs() < 0.1, "phase {} at {:+.3} instead of {:+.3}", s.0, s.1, w.1); }
    }
    const PLAYED: [(u8, f64); 4] = [(HUSH, -16.), (COUNT, -10.), (CLIMB, 0.), (LIT, CLIMB_FOR)];

    #[test]
    fn midnight_in_moscow_is_nine_in_the_evening_of_utc() {
        for (year, at) in [(2027, 1_798_761_600.), (2028, 1_830_297_600.), (2029, 1_861_920_000.), (2001, 978_307_200.)] { assert_eq!(year_begins(year), at, "{year}"); }
        assert_eq!(year_meant(1_783_000_000., None), (MIDNIGHT, 2027), "from summer on");
        assert_eq!(year_meant(MIDNIGHT - 1., None), (MIDNIGHT, 2027));
        assert_eq!(year_meant(MIDNIGHT + 3600., None), (MIDNIGHT, 2027), "still this one");
        assert_eq!(year_meant(MIDNIGHT + YEAR_AFTER, None), (1_830_297_600. - 10_800., 2028));
        // A stand may say when; the year is the one that is near.
        assert_eq!(year_meant(MIDNIGHT - 40_000., Some((MIDNIGHT - 39_000., None))), (MIDNIGHT - 39_000., 2027));
        // ... or the one it names.
        assert_eq!(year_meant(MIDNIGHT, Some((MIDNIGHT + 300., Some(2046)))), (MIDNIGHT + 300., 2046));
        for (said, read) in [("1798750800", Some((MIDNIGHT, None))), (" 1798750800 , 2031 ", Some((MIDNIGHT, Some(2031)))), ("1798750800,x", Some((MIDNIGHT, None))), ("0", None), ("", None), ("soon", None), ("-5,2031", None)] { assert_eq!(year_set_read(said), read, "{said}"); }
    }

    /// Midnight in Moscow with which a day of a year begins (1 January: day 1).
    fn day(year: i64, month: usize, day: i64) -> f64 {
        let long = [31, if year % 4 == 0 && (year % 100 != 0 || year % 400 == 0) { 29 } else { 28 }, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];
        year_begins(year) - MOSCOW_AHEAD + (long[..month - 1].iter().sum::<i64>() + day - 1) as f64 * 86_400.
    }
    /// What a room shows at a moment of the clock, and what its greeting would say.
    fn shown(wall: f64) -> (i64, i64) {
        let mut r = room(0.);
        r.new_year.wall = wall;
        r.players.clear();
        // (Before its first tick a world says the same as after it.)
        let first = r.year_shown();
        r.year_aim();
        assert_eq!(first, r.year_shown(), "{wall}");
        assert_eq!(r.year_told()[7], first);
        (first, r.new_year.year)
    }
    #[test]
    fn the_year_that_is_shown_turns_on_the_first_of_december() {
        // Two ordinary years, one before a leap year, leap years themselves, and the last one of the hundred that fit.
        for year in [2026, 2027, 2028, 2031, 2032, 2046, 2098] {
            let (next, second) = (year + 1, 1.);
            for (at, is) in [
                (day(year, 1, 2), year), (day(year, 2, 28), year), (day(year, 7, 1), year), (day(year, 11, 30), year), (day(year, 12, 1) - second, year),
                (day(year, 12, 1), next), (day(year, 12, 31), next), (day(next, 1, 1) - second, next), (day(next, 1, 1), next), (day(next, 1, 1) + YEAR_AFTER - second, next),
                (day(next, 1, 1) + YEAR_AFTER, next), (day(next, 1, 2), next), (day(next, 1, 31), next),
            ] { assert_eq!(shown(at).0, is, "{year}, {at}"); }
            assert_eq!(day(year, 12, 1) + YEAR_AHEAD, day(next, 1, 1), "December has thirty-one days");
            // Round the moment the greeting and the pictures say one thing. (Half a day later the world aims at the next year: that is not the one to show.)
            for at in [day(next, 1, 1) - 100., day(next, 1, 1) + 1., day(next, 1, 1) + YEAR_AFTER - second] { assert_eq!(shown(at), (next, next)); }
            assert_eq!(shown(day(next, 1, 1) + YEAR_AFTER), (next, next + 1));
        }
        assert_eq!(year_runs(day(2028, 12, 31) + 86_399.), 2028, "the last second of a leap year");
    }
    #[test]
    fn in_a_test_run_everything_shows_the_year_of_its_greeting() {
        for (at, before) in [(day(2027, 7, 14), 2027), (day(2028, 2, 29), 2028), (day(2027, 1, 5), 2027)] {
            let mut r = room(0.);
            r.new_year.wall = at;
            go(&mut r, 5.);
            assert_eq!((r.year_shown(), r.year_told()[1].as_i64()), (before, Some(before + 1)));
            r.year_test(true).unwrap();
            let mut seen = 0;
            while r.new_year.test.is_some() {
                let told = r.year_told();
                assert_eq!((told[7].as_i64(), told[1].as_i64()), (Some(before + 1), Some(before + 1)));
                // (What is written for good is not the test's.)
                assert_eq!(r.year_kept(), before);
                step(&mut r, STEP);
                seen += 1;
            }
            assert!(seen as f64 * STEP >= YEAR_TEST_LEAD + YEAR_TEST_TAIL - 1.);
            assert_eq!(r.year_shown(), before);
        }
        // In December, and in the night itself, there is but one number anyway.
        let mut r = room(-7200.);
        go(&mut r, 1.);
        r.year_test(true).unwrap();
        assert_eq!((r.year_shown(), r.year_kept()), (2027, 2027));
    }
    #[test]
    fn a_world_that_runs_over_the_first_of_december_turns_by_itself() {
        let mut r = room(0.);
        r.new_year.wall = day(2027, 12, 1) - 2.;
        go(&mut r, 1.);
        let before = r.year_told();
        go(&mut r, 2.);
        let after = r.year_told();
        assert_eq!((before[7].as_i64(), after[7].as_i64()), (Some(2027), Some(2028)));
        // Whoever reads by place finds all else where it was: seven entries of the same kinds, and the year behind them.
        assert_eq!((before.as_array().unwrap().len(), before[1].as_i64(), before[4].as_bool(), before[6].as_str()), (8, Some(2028), Some(false), Some("")));
        assert!(before.as_array().unwrap()[..7] == after.as_array().unwrap()[..7] && before[0].is_u64() && before[2].is_boolean() && before[3].is_u64() && before[5].is_f64());
    }
    #[test]
    fn it_comes_by_itself_on_the_second_with_nobodys_hands() {
        let mut r = room(-30.);
        close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        assert!(r.great_tree.done && r.great_tree.pushers.is_empty());
        assert!(TREE_GAY.contains(&r.great_tree.is), "the evening goes on with its strongest pieces");
        // Not again, that night.
        assert!(watch(&mut r, 1800., |_| STEP).is_empty());
    }
    #[test]
    fn ticks_that_are_lost_do_not_make_it_late() {
        // A tired machine: every tick a quarter longer than it should be, and now and then four of them gone at once.
        let mut r = room(-130.);
        let seen = watch(&mut r, 5., |n| if n % 50 == 0 { STEP * 5. } else { STEP * 1.25 });
        close(&seen, &PLAYED[..3]);
        // The room's own tick of the moment is the one at which it came.
        assert_eq!(r.year_told()[0], r.great_tree.phase_at);
    }
    #[test]
    fn everybody_is_told_the_moment_as_a_tick_long_before() {
        let mut r = room(-600.);
        // (The evening's programme changes the pattern every half minute, and that is a revision.)
        r.great_tree.programme = false;
        step(&mut r, STEP);
        let told = r.year_told();
        assert_eq!((told[1].as_i64(), told[2].as_bool(), told[3].as_u64()), (Some(2027), Some(true), Some(0)));
        let at = told[0].as_u64().unwrap();
        assert!(at.abs_diff(r.tick + crate::ticks(600.)) <= 2, "{at}");
        // It stays the same number, and no change of it is a new revision of the room.
        let revision = r.revision;
        go(&mut r, 60.);
        assert_eq!((r.year_told()[0].as_u64().unwrap(), r.revision), (at, revision));
        // The room stood still for a minute: the tick comes nearer.
        r.new_year.wall += 60.;
        step(&mut r, STEP);
        assert!((at - r.year_told()[0].as_u64().unwrap()).abs_diff(crate::ticks(60.)) <= 3);
        assert_eq!(r.snapshot()["new_year"], r.year_told());
    }
    #[test]
    fn nobody_lights_it_by_hand_in_the_last_two_minutes() {
        let mut r = room(-122.);
        r.set_role(1, StageRole::Host).unwrap();
        // Two seconds earlier one still may; it waits for hands until the clock takes it over.
        tree(&mut r, json!({"op":"light"})).unwrap();
        go(&mut r, 10.);
        assert_eq!(r.great_tree.phase, LEVER);
        tree(&mut r, json!({"op":"off"})).unwrap();
        assert_eq!(tree(&mut r, json!({"op":"light"})).unwrap_err(), "new_year_soon");
        go(&mut r, 104.);
        assert_eq!(r.great_tree.phase, COUNT);
        assert_eq!(tree(&mut r, json!({"op":"off"})).unwrap_err(), "new_year_soon", "nobody calls it back either");
        assert_eq!(tree(&mut r, json!({"op":"light"})).unwrap_err(), "new_year_soon");
        go(&mut r, 12. + CLIMB_FOR + 1.);
        // Afterwards it is the host's again.
        tree(&mut r, json!({"op":"light"})).unwrap();
        go(&mut r, HUSH_FOR + LEVER_WAITS + 1.);
        assert_eq!(r.great_tree.phase, COUNT);
        go(&mut r, COUNT_FOR + 1.);
        assert_eq!(r.great_tree.phase, CLIMB);
    }
    #[test]
    fn a_lighting_that_still_runs_is_cut() {
        // At the lever, in the count and in the finale: whatever goes on, the yard is dark sixteen seconds before.
        for (from, on_the_way) in [(-50., LEVER), (-75., COUNT), (-85., CLIMB)] {
            let mut r = room(from);
            (r.great_tree.phase, r.great_tree.phase_at) = (HUSH, r.tick);
            go(&mut r, -16. - from - 0.1);
            assert_eq!(r.great_tree.phase, on_the_way);
            close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        }
    }
    #[test]
    fn a_world_started_anew_takes_it_up_where_the_clock_stands() {
        // Before: in the quiet, in the dark, in the middle of the count (and the digits are the right ones).
        close(&watch(&mut room(-300.), 60., |_| STEP), &PLAYED);
        let mut r = room(-12.);
        step(&mut r, STEP);
        assert_eq!((r.great_tree.phase, r.tick - r.great_tree.phase_at), (HUSH, crate::ticks(4.02)));
        let mut r = room(-6.5);
        step(&mut r, STEP);
        assert_eq!((r.great_tree.phase, r.tick - r.great_tree.phase_at), (COUNT, crate::ticks(3.52)));
        close(&watch(&mut r, 60., |_| STEP), &PLAYED[2..]);
        // Within a minute after: the finale from its beginning.
        let mut r = room(35.);
        step(&mut r, STEP);
        assert_eq!((r.great_tree.phase, r.great_tree.phase_at, r.year_told()[0].as_u64()), (CLIMB, r.tick, Some(r.tick)));
        go(&mut r, CLIMB_FOR + 1.);
        assert!(r.great_tree.phase == LIT && r.great_tree.done);
        // Later: nothing, and it counts as lit.
        let mut r = room(61.);
        assert!(watch(&mut r, 200., |_| STEP).is_empty());
        assert!(r.great_tree.done);
        // A room that has only just begun has no ticks to look back on.
        let mut r = room(-2.);
        r.tick = 0;
        close(&watch(&mut r, 60., |_| STEP)[1..], &PLAYED[2..]);
    }
    #[test]
    fn a_room_nobody_was_in_does_not_count_on_into_the_night() {
        // The last guest left in the middle of the count: the room stood still.
        let mut r = room(-8.);
        go(&mut r, 2.);
        assert_eq!(r.great_tree.phase, COUNT);
        let mut soon = r.new_year.clone();
        r.new_year.wall += 36.;
        step(&mut r, STEP);
        assert_eq!((r.great_tree.phase, r.great_tree.phase_at), (CLIMB, r.tick), "half a minute late: all of the finale");
        let mut r = room(-8.);
        go(&mut r, 2.);
        soon.wall += 600.;
        r.new_year = soon;
        step(&mut r, STEP);
        assert!(r.great_tree.phase == LIT && r.great_tree.done && !r.new_year.leads);
        // One late tick in the last second does not cost a guest any of the music.
        let mut r = room(-0.5);
        step(&mut r, STEP);
        step(&mut r, 0.9);
        assert_eq!((r.great_tree.phase, r.tick - r.great_tree.phase_at), (CLIMB, crate::ticks(0.42)));
    }
    #[test]
    fn switched_off_it_is_lit_by_hand_only() {
        let mut r = room(-200.);
        assert_eq!(tree(&mut r, json!({"op":"new_year","on":false})).unwrap_err(), "host_required");
        r.set_role(1, StageRole::Host).unwrap();
        tree(&mut r, json!({"op":"new_year","on":false})).unwrap();
        go(&mut r, 150.);
        assert!(r.year_told()[2] == false && r.year_told()[0].as_u64().unwrap() > r.tick, "the moment itself is still told");
        tree(&mut r, json!({"op":"light"})).unwrap();
        tree(&mut r, json!({"op":"off"})).unwrap();
        assert!(watch(&mut r, 90., |_| STEP).is_empty());
        assert!(!r.great_tree.done);
        // On again after it has gone by: it does not come late.
        tree(&mut r, json!({"op":"new_year","on":true})).unwrap();
        assert!(watch(&mut r, 200., |_| STEP).is_empty());
        // Off in the middle of the count the tree is itself again, and on again it counts on.
        let mut r = room(-9.);
        r.set_role(1, StageRole::Host).unwrap();
        go(&mut r, 1.);
        tree(&mut r, json!({"op":"new_year","on":false})).unwrap();
        assert_eq!(r.great_tree.phase, LIT);
        go(&mut r, 2.);
        assert_eq!(r.great_tree.phase, LIT);
        tree(&mut r, json!({"op":"new_year","on":true})).unwrap();
        step(&mut r, STEP);
        assert_eq!((r.great_tree.phase, r.tick - r.great_tree.phase_at), (COUNT, crate::ticks(4.02)));
    }
    #[test]
    fn the_evenings_own_midnight_does_not_play_it_a_second_time() {
        // Two minutes before until seventy-five seconds after: silent for the tree, though it is struck.
        for (at, answered) in [(-140., true), (-119., false), (-5., false), (20., false), (74., false), (80., true)] {
            let mut r = room(-200.);
            go(&mut r, 200. + at);
            r.quest_strike();
            let struck = r.quest.struck;
            assert_eq!(r.year_told()[3].as_u64().unwrap(), if answered { struck } else { 0 }, "{at}");
            go(&mut r, 100.);
            assert_eq!(r.year_told()[3].as_u64().unwrap(), if answered { struck } else { 0 }, "{at}, later");
        }
        // Switched off, the evening's own is the only one there is.
        let mut r = room(-60.);
        r.year_switch(false);
        go(&mut r, 30.);
        r.quest_strike();
        assert_eq!(r.year_told()[3], r.quest.struck);
    }
    // ---- the test run from the panel
    /// So long before the night that a test may be made, and it has begun.
    fn tested(from: f64) -> Room { let mut r = room(from); go(&mut r, 5.); r.year_test(true).unwrap(); r }
    /// The changes of the tree's phase for so many seconds, by the test's own moment.
    fn watch_test(r: &mut Room, seconds: f64) -> Vec<(u8, f64)> {
        let (mut seen, mut was, at) = (Vec::new(), r.great_tree.phase, r.new_year.at);
        for _ in 0..(seconds / STEP).round() as u64 { step(r, STEP); if r.great_tree.phase != was { was = r.great_tree.phase; seen.push((was, r.new_year.wall - at)); } }
        seen
    }
    /// What the tree shows and what is remembered of it, but for the ticks; and the same as the test found it when it took the tree (the programme goes on until then).
    type Dress = ((u8, u8), usize, bool, bool, u64);
    fn dress(r: &Room) -> Dress { let t = &r.great_tree; (t.is, t.place, t.programme, t.done, t.began) }
    fn taken(r: &Room) -> Option<Dress> { r.new_year.test.as_ref()?.tree.as_ref().map(|b| (b.is, b.place, b.programme, b.done, b.began)) }

    #[test]
    fn a_test_goes_the_way_of_the_night_and_the_night_still_comes_on_its_second() {
        let mut r = room(-2000.);
        go(&mut r, 5.);
        let (real, revision) = (r.year_told(), r.revision);
        r.year_test(true).unwrap();
        let told = r.year_told();
        assert!(r.revision > revision && told[4] == true && real[4] == false && real[6] == "" && told[6] == "new_year_test_runs");
        assert_eq!((told[0].as_u64().unwrap() - r.tick, told[1].as_i64(), told[5].as_f64()), (crate::ticks(YEAR_TEST_LEAD), Some(2027), Some(r.new_year.wall + YEAR_TEST_LEAD)));
        // The same steps at the same seconds, and the tree is as it was before.
        close(&watch_test(&mut r, YEAR_TEST_LEAD + YEAR_TEST_TAIL - 0.5), &PLAYED);
        assert!(r.great_tree.done);
        let before = taken(&r).unwrap();
        assert_ne!(dress(&r), before);
        go(&mut r, 1.);
        assert!(r.new_year.test.is_none() && r.great_tree.phase == LIT);
        assert_eq!(dress(&r), before);
        let after = r.year_told();
        assert!(after[0].as_u64().unwrap().abs_diff(real[0].as_u64().unwrap()) <= 2 && after[1] == real[1] && after[4] == false && after[5] == real[5], "{real} {after}");
        // Then the real one, in the same room.
        close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        assert!(r.great_tree.done && r.new_year.past && r.present_year() == 2027);
    }
    #[test]
    fn a_test_can_be_stopped_at_any_step() {
        for (after, phase) in [(20., LIT), (77., HUSH), (85., COUNT), (95., CLIMB), (120., CLIMB), (150., LIT)] {
            let mut r = room(-2000.);
            go(&mut r, 5.);
            r.year_test(true).unwrap();
            go(&mut r, after);
            assert_eq!(r.great_tree.phase, phase, "{after}");
            let before = taken(&r).unwrap_or(dress(&r));
            r.year_test(false).unwrap();
            assert!(r.new_year.test.is_none() && !r.new_year.leads && !r.new_year.past && r.great_tree.phase == LIT);
            assert_eq!(dress(&r), before, "stopped after {after} s");
            assert_eq!(r.year_told()[5].as_f64(), Some(MIDNIGHT));
            // Stopped twice is stopped; and one may be begun again at once.
            r.year_test(false).unwrap();
            r.year_test(true).unwrap();
            close(&watch_test(&mut r, YEAR_TEST_LEAD + YEAR_TEST_TAIL + 1.), &PLAYED);
            close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        }
    }
    #[test]
    fn a_test_is_refused_beside_the_real_one_and_yields_to_it() {
        for (from, word) in [(-1199., "new_year_near"), (-10., "new_year_near"), (0.5, "new_year_near"), (290., "new_year_near")] {
            let mut r = room(from);
            step(&mut r, STEP);
            assert_eq!(r.year_told()[6], word, "said before anybody asks");
            assert_eq!(r.year_test(true).unwrap_err(), word, "{from}");
        }
        for from in [-1205., 310.] { let mut r = room(from); step(&mut r, STEP); r.year_test(true).unwrap(); }
        // Not even the world's first tick is needed for that.
        assert_eq!(room(-600.).year_test(true).unwrap_err(), "new_year_near");
        let mut r = tested(-3000.);
        assert_eq!(r.year_test(true).unwrap_err(), "new_year_test_runs");
        r.year_switch(false);
        assert!(r.new_year.test.is_none());
        assert_eq!(r.year_test(true).unwrap_err(), "new_year_off");
        // Whatever goes wrong: a minute before the real one no test runs any more. Here the machine's clock was put forward in the middle of one, in the dark and in the finale.
        for after in [80., 100.] {
            let mut r = tested(-3000.);
            go(&mut r, after);
            assert_ne!(r.great_tree.phase, LIT);
            r.new_year.wall = MIDNIGHT - 58.;
            step(&mut r, STEP);
            assert!(r.new_year.test.is_none() && r.great_tree.phase == LIT);
            close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        }
        // Put back it does not last for ever either.
        let mut r = tested(-3000.);
        go(&mut r, 30.);
        r.new_year.wall -= 3600.;
        step(&mut r, STEP);
        assert!(r.new_year.test.is_none());
    }
    #[test]
    fn a_test_after_the_night_leaves_the_night_as_it_was() {
        let mut r = room(-20.);
        close(&watch(&mut r, 60., |_| STEP), &PLAYED);
        go(&mut r, 400.);
        let (told, before) = (r.year_told(), dress(&r));
        assert_eq!((r.new_year.past, r.present_year()), (true, 2027));
        r.year_test(true).unwrap();
        close(&watch_test(&mut r, YEAR_TEST_LEAD + YEAR_TEST_TAIL - 0.5), &PLAYED);
        assert_eq!(r.present_year(), 2027, "it is that night all the while");
        go(&mut r, 1.);
        let after = r.year_told();
        assert_eq!((&after[0], &after[1], &after[4], &after[5], r.new_year.past), (&told[0], &told[1], &told[4], &told[5], true));
        assert_eq!((r.great_tree.done, r.great_tree.began), (before.3, before.4));
        assert!(watch(&mut r, 2500., |_| STEP).is_empty(), "nothing comes a second time");
    }
    #[test]
    fn a_test_needs_somebody_in_the_room_and_ends_with_the_last() {
        let mut r = room(-3000.);
        step(&mut r, STEP);
        for a in 1..=2 { r.leave(a).unwrap(); }
        assert_eq!(r.year_test(true).unwrap_err(), "new_year_nobody");
        for after in [30., 80., 100.] {
            let mut r = tested(-3000.);
            go(&mut r, after);
            r.leave(1).unwrap();
            assert!(r.new_year.test.is_some());
            r.leave(2).unwrap();
            assert!(r.new_year.test.is_none() && r.great_tree.phase == LIT && !r.great_tree.done);
            // The room stands still over the hours; somebody comes in half a minute after the real one: all of the finale.
            r.new_year.wall = MIDNIGHT + 30.;
            r.join(3, "late".into()).unwrap();
            step(&mut r, STEP);
            assert_eq!((r.great_tree.phase, r.great_tree.phase_at), (CLIMB, r.tick));
        }
    }
    #[test]
    fn a_test_gives_nothing_keeps_nothing_and_leaves_the_hosts_hands_free() {
        // No night of New Year's presents, and nothing of it in what is saved, at any step.
        let mut r = room(-3000.);
        go(&mut r, 100.);
        let (saved, presents) = (r.tree_saved(), serde_json::to_string(&r.presents_saved()).unwrap());
        r.great_tree.programme = true;
        r.year_test(true).unwrap();
        for _ in 0..170 {
            go(&mut r, 1.);
            assert_eq!(r.present_year(), 0);
            if r.new_year.test.as_ref().is_some_and(|t| t.tree.is_some()) { let now = r.tree_saved(); assert_eq!((now.pattern, now.paint, now.by_hand, now.year_off), (r.new_year.test.as_ref().unwrap().tree.as_ref().unwrap().is.0, saved.paint, false, false)); }
        }
        assert!(r.new_year.test.is_none());
        assert_eq!(serde_json::to_string(&r.presents_saved()).unwrap(), presents);
        assert!(!serde_json::to_string(&r.tree_saved()).unwrap().contains("test"));
        // Started anew in the middle of one there is only the real clock.
        let n = room(-3000.);
        assert!(n.new_year.test.is_none() && n.great_tree.phase == LIT);
        // Nobody lights it by hand into the test; after its finale one may, and that is not cut when the test ends.
        let mut r = tested(-3000.);
        r.set_role(1, StageRole::Host).unwrap();
        assert_eq!(tree(&mut r, json!({"op":"light"})).unwrap_err(), "new_year_soon");
        go(&mut r, YEAR_TEST_LEAD + CLIMB_FOR + 2.);
        tree(&mut r, json!({"op":"light"})).unwrap();
        go(&mut r, YEAR_TEST_TAIL - CLIMB_FOR);
        assert!(r.new_year.test.is_none());
        assert_eq!(r.great_tree.phase, LEVER);
        // A pattern the host chooses meanwhile stays.
        let mut r = tested(-3000.);
        r.set_role(1, StageRole::Host).unwrap();
        go(&mut r, 100.);
        tree(&mut r, json!({"op":"pattern","n":9})).unwrap();
        go(&mut r, 70.);
        assert!(r.new_year.test.is_none() && r.great_tree.is.0 == 9 && !r.great_tree.programme && !r.great_tree.done);
    }
    #[test]
    fn the_evenings_own_midnight_struck_beside_a_test_is_not_played_after_it() {
        let mut r = tested(-3000.);
        go(&mut r, YEAR_TEST_LEAD + 40.);
        r.quest_strike();
        assert_eq!(r.year_told()[3], 0);
        go(&mut r, 40.);
        assert!(r.new_year.test.is_none());
        assert_eq!(r.year_told()[3], 0, "thirty seconds late it would begin in the middle");
        go(&mut r, 100.);
        r.quest_strike();
        assert_eq!(r.year_told()[3], r.quest.struck, "the next one is answered");
    }
    #[test]
    fn the_switch_is_kept_and_old_evenings_have_it_on() {
        let mut r = room(-4000.);
        r.year_switch(false);
        let text = serde_json::to_string(&r.tree_saved()).unwrap();
        let mut n = room(-4000.);
        n.tree_load(Some(serde_json::from_str(&text).unwrap()));
        assert!(!n.new_year.on);
        n.year_switch(true);
        // On is not written at all: the save is the one an older world wrote, and reads.
        let text = serde_json::to_string(&n.tree_saved()).unwrap();
        assert!(!text.contains("year"), "{text}");
        n.new_year.on = false;
        n.tree_load(Some(serde_json::from_str(r#"{"pattern":3,"paint":1,"pace":2,"bright":2}"#).unwrap()));
        assert!(n.new_year.on);
        // (What 2.36 has for this row: a world that passes over what it does not know.)
        #[derive(Deserialize)]
        struct Older { pattern: u8, #[serde(default)] by_hand: bool }
        let old: Older = serde_json::from_str(&serde_json::to_string(&SavedTree { year_off: true, ..Default::default() }).unwrap()).unwrap();
        assert!(old.pattern == 0 && !old.by_hand);
    }
}
