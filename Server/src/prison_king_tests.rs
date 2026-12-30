#[cfg(test)]
mod prison_king_tests {
    use super::prison_tests::{evening, jail, run, HOST};
    use super::*;

    fn cell(guests: i32) -> Room {
        let mut r = evening(guests);
        for a in 1..=guests {
            jail(&mut r, a, 600).unwrap();
            away(&mut r, a);
        }
        quiet(&mut r);
        r
    }
    /// No tune, no event and no lines of his own: what is left is what a test asks for.
    fn quiet(r: &mut Room) {
        r.jail.work.tune.again = u64::MAX;
        r.jail.work.event = Event { due: u64::MAX, ..Default::default() };
        (r.jail.king.quiet, r.jail.king.prank) = (u64::MAX, u64::MAX);
        (r.jail.king.remark, r.jail.king.heard) = (None, r.jail.work.serial);
    }
    fn put(r: &mut Room, actor: i32, at: [f32; 3], yaw: f32, crouch: bool) {
        let body = r.players[&actor].body;
        let to = r.map.point(PRISON_AT) + Vector::from_array(at) + Vector::Y * 0.9;
        r.physics.bodies[body].set_translation(to, true);
        let p = r.players.get_mut(&actor).unwrap();
        p.crouched = crouch;
        if let Some(i) = p.input.as_mut() { i.yaw = yaw; i.crouch = crouch; } else { p.input = Some(Input { yaw, crouch, ..Default::default() }); }
    }
    fn away(r: &mut Room, actor: i32) { put(r, actor, [-5.6 + actor as f32 * 1.1, 0., 2.4], 0., false); }
    fn before(r: &mut Room, actor: i32) { put(r, actor, [3.9, 0., 0.1 + (actor - 1) as f32 * 0.8], 90., false); }
    fn king(r: &Room) -> Value { r.snapshot()["jail"]["king"].clone() }
    fn act(r: &Room) -> KingAct { r.jail.king.act }
    fn till(r: &mut Room, most: f64, what: impl Fn(&Room) -> bool) -> f64 {
        for i in 0..crate::ticks(most) {
            if what(r) { return i as f64 / crate::ticks(1.) as f64; }
            r.step();
        }
        panic!("not within {most} s: {}", king(r));
    }

    /// He stands at his bars, has greeted whoever is there, and neither the mine nor anybody wants anything of him.
    fn eased(r: &mut Room) {
        till(r, 60., |r| {
            let (k, m) = (&r.jail.king, &r.jail.work.mouse);
            k.act == KingAct::Stand && k.at == BARS && k.next.is_empty() && (m.state == Mouse::Sit || r.tick >= m.until) && r.king_company().iter().all(|n| k.met.contains(&n.0))
        });
    }

    #[test]
    fn he_walks_as_the_mod_reckons() {
        // Printed by dpw-033-notes/mouse-king/bench for the same places.
        assert_eq!(king_steps(KING_PLACES[RISEN], KING_PLACES[BARS], KING_WALKS.0), 14);
        assert_eq!(king_steps(KING_PLACES[BARS], KING_PLACES[BENCH], KING_WALKS.0), 20);
    }
    #[test]
    fn he_comes_to_whoever_stands_at_his_bars_and_goes_back_to_his_bench() {
        let mut r = cell(1);
        run(&mut r, 5.);
        assert_eq!((act(&r), king(&r)[5].as_i64()), (KingAct::Seat, Some(-1)), "nobody there: he reigns");
        before(&mut r, 1);
        let mut seen = vec![];
        till(&mut r, 20., |r| r.jail.king.act == KingAct::Rise);
        for _ in 0..crate::ticks(16.) {
            if seen.last() != Some(&act(&r)) { seen.push(act(&r)); }
            r.step();
        }
        assert_eq!(seen, [KingAct::Rise, KingAct::Walk, KingAct::Talk, KingAct::Stand], "up, over to the bars, a word, and he stays");
        assert!(r.jail.king.at == BARS);
        away(&mut r, 1);
        run(&mut r, KING_WAITS - 1.);
        assert_eq!(act(&r), KingAct::Stand, "he waits a little for whoever may come back");
        till(&mut r, 4., |r| r.jail.king.act == KingAct::Walk);
        till(&mut r, 9., |r| r.jail.king.act == KingAct::Sit);
        till(&mut r, 5., |r| r.jail.king.act == KingAct::Seat);
        let told = king(&r);
        assert_eq!((told[3].as_u64(), told[4].as_u64()), (Some(0), Some(0)));
    }
    #[test]
    fn he_knows_who_it_is_and_tells_the_rarest_first() {
        let m = KingKnows { times: 3, row: -1, lost: 1, ..Default::default() };
        assert_eq!(m.truths(false, 0), [36, 137, 32, 142, 31]);
        let m = KingKnows { times: 5, hearts: 1, crowns: 2, took: true, snow: true, lost: 3, row: -3, dug: 60, bowed: true, noble: true, ..Default::default() };
        assert_eq!(m.truths(true, 20)[..7], [131, 132, 130, 133, 128, 127, 138]);
        assert!(!KingKnows { times: 9, bowed: true, ..Default::default() }.truths(false, 0).contains(&137), "who has bowed is not told off for it");
        let mut r = cell(1);
        let greet = |r: &mut Room| { r.jail.king.said.clear(); r.king_greeting(1, false).unwrap() };
        let first = greet(&mut r);
        assert!(SAYS_HELLO.contains(&first) || SAYS_ROBE.contains(&first), "a new face: {first}");
        // Something new is told most of the time, but not always, and once told it is old.
        let (mut told, mut last) = (0, 0);
        for _ in 0..200 {
            r.king_escaped(1, false);
            let line = greet(&mut r);
            assert!(line != last || !(31..=37).contains(&line) && !(126..=143).contains(&line), "{line} twice running");
            last = line;
            if line == 35 { told += 1; assert!(!r.jail.king.knows("guest1").news.contains(&35)); }
        }
        assert!((60..150).contains(&told), "left behind {told} times of 200");
        // Three lost in a row, then one won: what he says follows.
        for _ in 0..3 { r.king_diced(1, false); }
        assert!(r.jail.king.knows("guest1").truths(false, 0).contains(&135));
        r.king_diced(1, true);
        let k = r.jail.king.knows("guest1").clone();
        assert!(k.row == 1 && k.won == 1 && k.lost == 3 && !k.truths(false, 0).contains(&135) && k.news.contains(&33));
    }
    #[test]
    fn he_has_a_word_on_what_happens_and_remembers_who_did_it() {
        let mut r = cell(2);
        before(&mut r, 1);
        eased(&mut r);
        (r.jail.king.quiet, r.jail.king.spoke) = (0, 0);
        let tick = r.tick;
        r.jail.work.tell(tick, "collapse", Vector::ZERO, 2);
        till(&mut r, 2., |r| r.jail.king.act == KingAct::Talk);
        assert!([63, 64].contains(&r.jail.king.line));
        // What comes right after it is let go: he does not talk all the time.
        run(&mut r, 1.);
        let tick = r.tick;
        r.jail.work.tell(tick, "tip", Vector::ZERO, 0);
        run(&mut r, 8.);
        assert!([63, 64].contains(&r.jail.king.line) || r.jail.king.act != KingAct::Talk);
        for _ in 0..3 { let tick = r.tick; r.jail.work.tell_row(tick, "lump", Vector::ZERO, 2, 0); }
        let tick = r.tick;
        r.jail.work.tell_row(tick, "shelf", Vector::ZERO, 2, THINGS as u32);
        r.jail.work.tell(tick, "heart", Vector::ZERO, 1);
        run(&mut r, 0.1);
        let k = r.jail.king.knows("guest2").clone();
        assert_eq!((k.dug, k.crowns, k.hearts), (3, 1, 1));
        assert_eq!(r.jail.king.knows("guest1").hearts, 1, "whoever was there when the heart opened");
    }
    #[test]
    fn alone_he_lives_and_leaves_it_when_somebody_comes() {
        let mut r = cell(1);
        r.jail.inside.get_mut(&1).unwrap().until = u64::MAX;
        let mut done = std::collections::BTreeSet::new();
        let (mut row, mut last) = (Vec::new(), 0);
        for _ in 0..crate::ticks(900.) {
            done.insert(format!("{:?}", act(&r)));
            if r.jail.king.from != last && !matches!(act(&r), KingAct::Seat | KingAct::Stand | KingAct::Rise | KingAct::Walk | KingAct::Sit | KingAct::Talk) { row.push(act(&r)); }
            last = r.jail.king.from;
            r.step();
        }
        assert!(row.len() >= 12 && row.windows(KING_VARIES).all(|w| (1..w.len()).all(|i| !w[..i].contains(&w[i]))), "never the same again so soon: {row:?}");
        for throw in 0..95 { assert!(king_fancies(throw, &[KingAct::Eat, KingAct::Nap, KingAct::Draw, KingAct::Polish, KingAct::Yawn, KingAct::Box].into()).is_some()); }
        for what in ["Seat", "Eat", "Polish", "Nap", "Draw", "Walk", "Sit", "Rise"] { assert!(done.contains(what), "never {what}: {done:?}"); }
        // (Six other things come before he naps again.)
        till(&mut r, 900., |r| r.jail.king.act == KingAct::Nap && r.tick > r.jail.king.from + span(3.));
        before(&mut r, 1);
        let woke = till(&mut r, 6., |r| r.jail.king.act != KingAct::Nap);
        assert!(woke < 2., "he sleeps on for {woke} s");
        till(&mut r, 12., |r| r.jail.king.at == BARS && r.jail.king.act == KingAct::Talk);
    }
    #[test]
    fn one_can_play_with_him_but_not_for_ever() {
        let mut r = cell(2);
        for a in [1, 2] { r.jail.inside.get_mut(&a).unwrap().until = u64::MAX; }
        let asks = |r: &mut Room, who: i32, k: JailWork| r.quest_command(who, QuestCommand::JailWork { k });
        assert!(asks(&mut r, 1, JailWork::Paw).is_err(), "he is on his bench");
        before(&mut r, 1);
        before(&mut r, 2);
        eased(&mut r);
        asks(&mut r, 1, JailWork::Paw).unwrap();
        assert!(matches!(act(&r), KingAct::Paw | KingAct::Trick) && r.jail.king.whom == 1);
        assert!(asks(&mut r, 2, JailWork::Paw).is_err(), "one at a time");
        eased(&mut r);
        // An ear, long enough and too short.
        asks(&mut r, 1, JailWork::Ear { on: true }).unwrap();
        run(&mut r, 4.);
        assert_eq!(act(&r), KingAct::Ear);
        asks(&mut r, 1, JailWork::Ear { on: false }).unwrap();
        run(&mut r, EAR_ENDS + 0.2);
        assert_eq!(act(&r), KingAct::Stand);
        asks(&mut r, 1, JailWork::Ear { on: true }).unwrap();
        run(&mut r, 0.8);
        asks(&mut r, 1, JailWork::Ear { on: false }).unwrap();
        run(&mut r, 0.3);
        assert_eq!(act(&r), KingAct::Earmore, "that was too short for him");
        // Stone, scissors, paper: he cheats now and then, and only to win.
        let (mut cheated, mut rounds) = (0, 0);
        assert!(asks(&mut r, 1, JailWork::Hand { hand: 7 }).is_err());
        while rounds < 400 {
            (r.jail.king.act, r.jail.king.until, r.jail.king.plays) = (KingAct::Stand, 0, None);
            r.jail.king.next.clear();
            r.jail.king.business.clear();
            let hand = (rounds % 3) as u8;
            asks(&mut r, 1, JailWork::Hand { hand }).unwrap();
            let [theirs, first, last] = r.jail.king.hands;
            assert_eq!(theirs, hand);
            if first != last { cheated += 1; assert_eq!((last + 1) % 3, theirs, "he changes it for the one that wins"); }
            rounds += 1;
        }
        assert!((12..60).contains(&cheated), "cheated {cheated} times of {rounds}");
        // For ever nobody has him.
        (r.jail.king.act, r.jail.king.until, r.jail.king.plays) = (KingAct::Stand, 0, None);
        let mut refused = 0.;
        for i in 0..60 { run(&mut r, 1.); if asks(&mut r, 1, JailWork::Paw).is_err_and(|e| e.to_string() == "mouse_busy") && r.jail.king.act == KingAct::Stand { refused = i as f64; break; } }
        assert!((15. ..45.).contains(&refused), "{refused}");
    }
    #[test]
    fn he_nods_to_a_bow_and_dances_to_many() {
        let mut r = cell(1);
        before(&mut r, 1);
        eased(&mut r);
        let mut bow = |r: &mut Room, down: f64, up: f64| { for (crouch, long) in [(true, down), (false, up)] { for _ in 0..crate::ticks(long) { put(r, 1, [3.9, 0., 0.1], 90., crouch); r.step(); } } };
        bow(&mut r, 0.4, 0.3);
        assert_eq!(act(&r), KingAct::Bow);
        assert!(r.jail.king.knows("guest1").bowed);
        till(&mut r, 4., |r| r.jail.king.act == KingAct::Stand);
        run(&mut r, 2.);
        eased(&mut r);
        for _ in 0..4 { bow(&mut r, 0.3, 0.4); }
        assert_eq!(act(&r), KingAct::Dance);
        assert!((60..=80).contains(&r.jail.king.title), "on their beat of 0.7 s: {}", r.jail.king.title);
        // The same with nothing but the key, tapped as people tap it: three times a second, twice, once.
        for tap in [0.17, 0.33, 0.5] {
            till(&mut r, 6., |r| r.jail.king.act == KingAct::Stand);
            run(&mut r, 2.5);
            eased(&mut r);
            // He would like to say something in a second: not in the middle of somebody's bows.
            r.jail.king.quiet = r.tick + span(1.);
            let mut danced = 0;
            for i in 0..crate::ticks(9.) {
                r.players.get_mut(&1).unwrap().input.as_mut().unwrap().crouch = (i as f64 / crate::ticks(1.) as f64 / tap) as u64 % 2 == 0;
                r.step();
                danced += u32::from(r.jail.king.act == KingAct::Dance);
            }
            assert!(danced > crate::ticks(2.5) as u32, "a tap of {tap} s: danced {danced} ticks, {:?}", r.jail.king.bows);
            r.players.get_mut(&1).unwrap().input.as_mut().unwrap().crouch = false;
        }
        // A face for a face.
        eased(&mut r);
        r.players.get_mut(&1).unwrap().expressions[5] = 100;
        run(&mut r, 0.2);
        assert_eq!((act(&r), r.jail.king.title), (KingAct::Face, 5));
    }
    #[test]
    fn the_lantern_goes_on_a_string_and_comes_home() {
        let mut r = cell(1);
        r.jail.king.prank = 0;
        till(&mut r, 400., |r| r.jail.king.lamp.0 == 1);
        assert!(r.jail.king.act == KingAct::Angle && r.jail.work.guard.state == Guard::Nod);
        till(&mut r, 8., |r| r.jail.king.lamp.0 == 2);
        till(&mut r, 14., |r| r.jail.work.guard.state == Guard::Stamp);
        assert_eq!(act(&r), KingAct::Innocent);
        till(&mut r, 14., |r| r.jail.king.lamp.0 == 3);
        till(&mut r, 4., |r| r.jail.king.lamp.0 == 0);
    }
    #[test]
    fn he_never_says_the_same_twice_in_ten_minutes_and_is_quiet_more_than_he_talks() {
        let mut r = cell(2);
        for a in [1, 2] { r.jail.inside.get_mut(&a).unwrap().until = u64::MAX; }
        (r.jail.king.quiet, r.jail.king.spoke) = (0, 0);
        before(&mut r, 1);
        let (mut said, mut last, mut talks) = (BTreeMap::<i64, u64>::new(), 0, 0);
        let all = crate::ticks(1200.);
        for i in 0..all {
            if i % crate::ticks(35.) == 0 { if (i / crate::ticks(35.)) % 2 == 0 { before(&mut r, 2) } else { away(&mut r, 2) } r.jail.king.met.remove(&2); }
            r.step();
            let k = &r.jail.king;
            if matches!(k.act, KingAct::Talk | KingAct::Knight) {
                talks += 1;
                if k.from != last {
                    last = k.from;
                    if let Some(then) = said.insert(k.line as i64, k.from) { assert!(k.from - then >= span(KING_AGAIN), "line {} again after {} s", k.line, (k.from - then) / span(1.)); }
                }
            }
        }
        assert!(said.len() >= 8, "he does talk: {said:?}");
        assert!(talks * 4 < all, "he talked {talks} of {all} ticks");
        assert!(said.len() as f64 * 25. < 1200. * 1.3, "{} lines in twenty minutes", said.len());
    }
    #[test]
    fn a_whim_gives_way_to_whoever_plays_with_him_and_a_sign_does_not() {
        let mut r = at_ease(1);
        for (state, whim, taken) in [(Mouse::Tease, true, true), (Mouse::Sleep, true, true), (Mouse::Sleep, false, false), (Mouse::Point, false, false)] {
            eased(&mut r);
            (r.jail.king.plays, r.jail.king.business) = (None, BTreeMap::new());
            let tick = r.tick;
            r.jail.work.mouse = MouseNow { state, from: tick, until: tick + span(2.6), arg: if state == Mouse::Point { 8 } else { 0 } };
            r.jail.work.whim = if whim { tick } else { 0 };
            assert_eq!(r.jail_work(1, JailWork::Hand { hand: 1 }).is_ok(), taken, "{state:?} whim {whim}");
            run(&mut r, 0.1);
            assert_eq!((r.jail.king.act == KingAct::Hands, r.jail.work.mouse.state == Mouse::Sit), (taken, taken), "{state:?} whim {whim}");
            run(&mut r, KING_HANDS + 1.);
        }
        // In the middle of his tune: when he has knocked it to its end.
        eased(&mut r);
        (r.jail.king.plays, r.jail.king.business) = (None, BTreeMap::new());
        r.jail.work.mouse = MouseNow { state: Mouse::Knock, from: r.tick, until: r.tick + span(2.), arg: 0 };
        assert!(r.jail_work(1, JailWork::Ear { on: true }).is_err());
        r.jail_work(1, JailWork::Hand { hand: 2 }).unwrap();
        run(&mut r, 1.8);
        assert_eq!((act(&r), r.jail.work.mouse.state), (KingAct::Stand, Mouse::Knock));
        till(&mut r, 0.6, |r| r.jail.king.act == KingAct::Hands && r.jail.king.whom == 1 && r.jail.king.hands[0] == 2);
        run(&mut r, KING_HANDS + 1.);
        // And none begins while they play: ten rounds in a row, each is taken.
        for round in 0..10 {
            till(&mut r, 30., |r| r.jail.king.act == KingAct::Stand && r.jail.king.next.is_empty() && !r.king_busy());
            (r.jail.king.plays, r.jail.king.business) = (None, BTreeMap::new());
            r.jail_work(1, JailWork::Paw).unwrap();
            for _ in 0..crate::ticks(1.7) {
                r.step();
                assert!(r.jail.work.mouse.from != r.jail.work.whim || r.jail.work.mouse.state == Mouse::Sit, "round {round}");
            }
        }
    }
    #[test]
    fn after_a_round_of_dice_he_has_a_word_on_it() {
        let mut r = at_ease(1);
        for (won, lines) in [(false, SAYS_MINE), (true, SAYS_CROOKED)] {
            r.king_diced(1, won);
            till(&mut r, 1., |r| r.jail.king.act == KingAct::Talk);
            assert!(lines.contains(&r.jail.king.line) && r.jail.king.whom == 1, "{}", king(&r));
            eased(&mut r);
        }
        r.king_diced(1, true);
        r.jail.work.mouse = MouseNow { state: Mouse::Talk, from: r.tick, until: r.tick + span(DICE_FRESH + 1.), arg: 21 };
        run(&mut r, DICE_FRESH + 2.);
        assert!(r.jail.king.act == KingAct::Stand && r.jail.king.diced.is_none(), "he has whispered a secret: enough said");
    }
    #[test]
    fn however_much_happens_he_keeps_his_pace() {
        let mut r = cell(2);
        for a in [1, 2] { r.jail.inside.get_mut(&a).unwrap().until = u64::MAX; }
        r.jail.king.quiet = 0;
        let kinds = ["collapse", "tip", "found", "lever", "stop", "visit", "chalk", "dzing", "through"];
        let mut began: Vec<u64> = vec![];
        for i in 0..crate::ticks(600.) {
            if i % crate::ticks(5.) == 0 {
                let tick = r.tick;
                r.jail.work.tell(tick, kinds[(i / crate::ticks(5.)) as usize % kinds.len()], Vector::ZERO, 2);
            }
            r.step();
            let k = &r.jail.king;
            if k.line != 0 && began.last() != Some(&k.from) { began.push(k.from); }
        }
        assert!(began.len() >= 8, "he does remark on it: {} times", began.len());
        assert!(began.windows(2).all(|w| w[1] - w[0] >= span(KING_QUIET)), "{:?}", began.windows(2).map(|w| (w[1] - w[0]) / span(1.)).collect::<Vec<_>>());
    }
    #[test]
    fn asked_he_always_answers_and_seldom_the_same() {
        let mut r = cell(1);
        r.jail.inside.get_mut(&1).unwrap().until = u64::MAX;
        before(&mut r, 1);
        eased(&mut r);
        let mut told = Vec::new();
        for _ in 0..30 {
            r.jail.king.pesters.clear();
            r.quest_command(1, QuestCommand::JailWork { k: JailWork::Talk }).unwrap();
            assert_eq!(act(&r), KingAct::Talk);
            assert_eq!(r.jail.work.mouse.state, Mouse::Talk, "an older mod hears one of the twelve");
            told.push(r.jail.king.line);
            till(&mut r, 12., |r| r.jail.king.act == KingAct::Stand && r.jail.work.mouse.state != Mouse::Talk);
        }
        let mut many = told.clone();
        many.sort();
        many.dedup();
        assert!(many.len() >= 28, "{told:?}");
    }
    #[test]
    fn a_knight_is_one_only_in_here_and_only_while_he_is_polite() {
        let mut r = cell(2);
        r.quest_command(HOST, QuestCommand::Title { actor: 1, text: "Капитан".into(), colour: 2, press: 5 }).unwrap();
        before(&mut r, 1);
        eased(&mut r);
        // Put there once: whoever is set down in the air anew every tick has no floor to crouch on.
        put(&mut r, 1, [4.1, 0., 0.1], 90., true);
        till(&mut r, 20., |r| r.jail.king.titles.contains_key(&1));
        let title = r.jail.king.titles[&1];
        assert!((1..=KING_TITLES).contains(&title));
        let s = r.snapshot();
        assert_eq!(s["jail"]["titled"]["1"], json!(title));
        assert_eq!(s["stage_roles"]["titles"][0][2], json!("Капитан"), "the host's title is another thing and stays");
        // Asked and asked again: he is offended and takes it back, and then says nothing to that one.
        away(&mut r, 1);
        put(&mut r, 1, [4.1, 0., 0.1], 90., false);
        for _ in 0..PESTERS { run(&mut r, 1.); let _ = r.quest_command(1, QuestCommand::JailWork { k: JailWork::Talk }); }
        assert!(!r.jail.king.titles.contains_key(&1) && r.jail.king.sulks.is_some_and(|s| s.0 == 1));
        run(&mut r, 5.);
        let mouse = r.jail.work.mouse.from;
        r.quest_command(1, QuestCommand::JailWork { k: JailWork::Talk }).unwrap();
        assert!(r.jail.work.mouse.from == mouse || r.jail.work.mouse.state != Mouse::Talk, "offended he does not answer");
        // Out of the mine nothing of it is left.
        r.jail.king.titles.insert(2, 7);
        r.quest_command(HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        assert!(!r.jail.king.titles.contains_key(&2));
        assert!(r.jail.king.knows.len() == 2);
    }
    #[test]
    fn what_he_knows_is_kept_and_bounded() {
        let mut r = cell(1);
        for i in 0..KING_KNOWS * 2 { r.jail.king.knows(&format!("somebody {i}")).times = 1; }
        r.jail.king.knows("Guest1 ").gave = 2;
        for i in 0..KING_KNOWS { for l in 126..140 { r.jail.king.knows(&format!("somebody {}", i + KING_KNOWS)).learn(l); } }
        r.jail.king.knows("guest1").gave = 2;
        assert_eq!(r.jail.king.knows.len(), KING_KNOWS);
        let saved = r.king_saved();
        let text = serde_json::to_string(&saved).unwrap();
        assert!(text.len() < 72 * 1024, "{} bytes", text.len());
        let mut again = evening(1);
        again.king_restore(Some(serde_json::from_str(&text).unwrap()));
        assert_eq!(again.jail.king.knows("GUEST1").gave, 2, "a name is a name however it is written");
        assert_eq!(again.jail.king.knows.len(), KING_KNOWS);
        // A save without him (an older world wrote it) and one with nonsense in it.
        again.king_restore(None);
        assert!(again.jail.king.knows.is_empty());
        let odd: SavedLedger = serde_json::from_str(r#"{"seq":1,"king":[{"who":"a","row":100},{"who":""}],"later":1}"#).unwrap();
        again.king_restore(odd.king);
        assert_eq!((again.jail.king.knows.len(), again.jail.king.knows["a"].row), (1, 100));
    }
    #[test]
    fn a_reset_of_the_evening_does_not_make_him_forget_anybody() {
        let mut r = at_ease(2);
        r.king_diced(1, false);
        r.jail.king.act = KingAct::Angle;
        r.jail.king.lamp = (2, r.tick);
        let before = r.jail.king.knows("guest1").clone();
        assert_eq!((before.times, before.lost), (1, 1));
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        run(&mut r, 1.);
        assert!(r.jail.inside.is_empty(), "everybody is out");
        let after = r.jail.king.knows("guest1").clone();
        assert_eq!((after.times, after.lost, after.row), (1, 1, -1), "and he knows them all the same");
        assert!(after.day > 0, "since today");
        assert!(matches!(r.jail.king.act, KingAct::Stand | KingAct::Seat) && r.jail.king.lamp.0 == 0, "whoever looks in now sees him at rest: {:?}", r.jail.king.act);
        // A restart: what the side file holds comes back.
        let file = serde_json::to_string(&r.king_saved()).unwrap();
        let mut again = evening(1);
        again.king_restore(serde_json::from_str(&file).unwrap());
        assert_eq!(again.jail.king.knows("Guest1").lost, 1);
    }
    #[test]
    fn a_lost_connection_is_no_second_visit_and_takes_no_title_away() {
        let key = |n: i32| format!("{n:032x}");
        let mut r = at_ease(2);
        for (a, p) in r.players.iter_mut() { p.back = key(*a); }
        put(&mut r, 1, [4.1, 0., 0.1], 90., true);
        till(&mut r, 20., |r| r.jail.king.titles.contains_key(&1));
        let title = r.jail.king.titles[&1];
        // Gone and back again, under another number.
        r.leave_lost(1).unwrap();
        run(&mut r, 1.);
        assert!(r.jail.king.titles.is_empty(), "nobody walks about with it meanwhile");
        r.join_back(7, "guest1".into(), Some(key(70)), Some(key(1))).unwrap();
        run(&mut r, 1.);
        assert!(r.is_jailed(7) && r.jail.king.titles.get(&7) == Some(&title), "a baron comes back as a baron");
        let knows = r.jail.king.knows("guest1").clone();
        assert!((knows.times, knows.here) == (1, true) && knows.day > 0 && r.jail.king.met.contains(&7), "no second time, and nobody is greeted for it");
        // The server is started again.
        let (kings, jails) = (serde_json::to_string(&r.king_saved()).unwrap(), serde_json::to_value(r.jail_saved()).unwrap());
        let mut n = evening(0);
        n.king_restore(serde_json::from_str(&kings).unwrap());
        n.jail_load(serde_json::from_value(jails).unwrap());
        n.join(5, "guest1".into()).unwrap();
        run(&mut n, 1.);
        assert!(n.is_jailed(5) && n.jail.king.titles.get(&5) == Some(&title) && n.jail.king.knows("guest1").times == 1);
        // Out, and in once more: that is another time, and the title was for the last one.
        n.quest_command(HOST, QuestCommand::JailFree { actor: 5 }).unwrap();
        run(&mut n, 1.);
        jail(&mut n, 5, 600).unwrap();
        run(&mut n, 1.);
        assert!(n.jail.king.titles.is_empty() && n.jail.king.knows("guest1").times == 2 && n.jail.king.knows("guest1").noble);
    }
    /// He stands at his bars with somebody before them, and has said what he had to say.
    fn at_ease(guests: i32) -> Room {
        let mut r = cell(guests);
        before(&mut r, 1);
        eased(&mut r);
        r
    }
    #[test]
    fn what_happens_moves_him_and_not_only_his_tongue() {
        let mut r = at_ease(2);
        let (tick, at) = (r.tick, Vector::ZERO);
        r.jail.work.tell(tick, "dark", at, 0);
        till(&mut r, 1., |r| r.jail.king.act == KingAct::Peep);
        assert_eq!(king(&r)[0], "peep");
        till(&mut r, KING_PEEPS + 8., |r| r.jail.king.act == KingAct::Stand);
        let tick = r.tick;
        r.jail.work.tell(tick, "leave", at, 2);
        till(&mut r, 1., |r| r.jail.king.act == KingAct::Bye);
        assert_eq!(king(&r)[5].as_i64(), Some(2), "waved after whoever goes");
        till(&mut r, 20., |r| r.jail.king.act == KingAct::Stand);
        r.jail.king.orchestra = 0;
        let tick = r.tick;
        r.jail.work.tell_row(tick, "together", at, 2, 1);
        till(&mut r, 1., |r| r.jail.king.act == KingAct::Conduct);
        run(&mut r, KING_CONDUCTS - 1.);
        assert_eq!(act(&r), KingAct::Conduct, "somebody at his bars does not take him from his orchestra");
        till(&mut r, 3., |r| r.jail.king.act != KingAct::Conduct);
        let tick = r.tick;
        r.jail.work.tell_row(tick, "together", at, 2, 1);
        run(&mut r, 1.);
        assert_ne!(act(&r), KingAct::Conduct, "once is enough for a while");
    }
    #[test]
    fn he_holds_his_ears_as_long_as_it_is_loud() {
        let mut r = at_ease(2);
        r.jail_work(2, JailWork::Voice { loud: true }).unwrap();
        assert_eq!(act(&r), KingAct::Stand, "from over there he does not mind");
        r.jail_work(1, JailWork::Voice { loud: true }).unwrap();
        assert_eq!(act(&r), KingAct::Loud);
        let first = r.jail.king.until;
        run(&mut r, KING_LOUD - LOUD_ENDS - 0.3);
        r.jail_work(1, JailWork::Voice { loud: true }).unwrap();
        assert!(r.jail.king.until > first, "still loud: he goes on holding them");
        for _ in 0..60 {
            run(&mut r, 0.5);
            r.jail_work(1, JailWork::Voice { loud: true }).unwrap();
        }
        assert!(r.tick < r.jail.king.from + span(30.) || act(&r) != KingAct::Loud, "nobody holds him there for ever");
        till(&mut r, 20., |r| r.jail.king.act == KingAct::Stand);
        r.jail.king.ears = 0;
        r.jail_work(1, JailWork::Voice { loud: false }).unwrap();
        assert_eq!(act(&r), KingAct::Hark, "a whisper: pardon?");
        till(&mut r, KING_HARKS + 1., |r| r.jail.king.act == KingAct::Stand);
        r.jail_work(1, JailWork::Voice { loud: false }).unwrap();
        assert_eq!(act(&r), KingAct::Stand, "not at every breath");
    }
    #[test]
    fn he_ducks_from_a_lump_and_takes_the_second_one_amiss() {
        let mut r = at_ease(1);
        let centre = r.map.point(PRISON_AT);
        let throw = |r: &mut Room, z: f32| {
            let lump = r.coal_take(0.13, centre + Vector::new(3.2, 1.2, z), Vector::new(7., 0.8, 0.)).unwrap();
            r.snow.lumps[lump].holder = 1;
        };
        throw(&mut r, -1.6);
        run(&mut r, 1.);
        assert_eq!(act(&r), KingAct::Stand, "that one was not meant for him");
        throw(&mut r, 0.1);
        let after = till(&mut r, 1., |r| r.jail.king.act == KingAct::Dodge);
        assert!(after < 0.3, "in time: {after}");
        assert!(r.jail.king.sulks.is_none(), "once he lets it pass");
        till(&mut r, 5., |r| r.jail.king.act == KingAct::Stand);
        run(&mut r, 1.5);
        throw(&mut r, 0.1);
        till(&mut r, 1., |r| r.jail.king.act == KingAct::Dodge);
        assert!(r.jail.king.sulks.is_some(), "twice is no accident");
        till(&mut r, 15., |r| r.jail.king.act == KingAct::Sulk);
    }
    #[test]
    fn he_poses_for_the_camera_and_only_when_it_is_on() {
        const OPERATOR: i32 = 103;
        let mut r = at_ease(1);
        // A camera comes into the mine by a jump to somebody there; one that only flies ends at the estate's fence.
        r.role_goto(OPERATOR, 1).unwrap();
        // (Nothing to say of his own just now: what he is saying he would finish first.)
        r.jail.king.quiet = u64::MAX;
        let films = |r: &mut Room, yaw: f32| {
            let at = r.map.point(PRISON_AT) + Vector::new(1.9, 1.3, 0.1);
            r.role_move(OPERATOR, at, true);
            r.players.get_mut(&OPERATOR).unwrap().input = Some(Input { yaw, ..Default::default() });
        };
        films(&mut r, 90.);
        run(&mut r, 2.);
        assert_eq!(act(&r), KingAct::Stand, "nobody sees that picture");
        r.role_broadcast(OPERATOR).unwrap();
        films(&mut r, -90.);
        run(&mut r, 2.);
        assert_eq!(act(&r), KingAct::Stand, "it looks the other way");
        films(&mut r, 90.);
        run(&mut r, 0.2);
        assert!(r.king_in_view(), "{:?}", r.physics.bodies[r.players[&OPERATOR].body].translation() - r.map.point(PRISON_AT));
        till(&mut r, 4., |r| r.jail.king.act == KingAct::Pose);
        till(&mut r, KING_POSES + 1., |r| r.jail.king.act == KingAct::Stand);
        run(&mut r, 5.);
        assert_eq!(act(&r), KingAct::Stand, "not all evening");
    }
    /// In a mine at work, with everything that goes on there: the lantern goes on its string about every five minutes, the Nutcracker
    /// wakes and stamps; while an escape is allowed the king has other things to do.
    #[test]
    fn his_prank_comes_when_he_is_due_but_not_during_an_escape() {
        let mut r = cell(2);
        for a in [1, 2] { r.jail.inside.get_mut(&a).unwrap().until = u64::MAX; put(&mut r, a, [-1. - a as f32, 0., 1.], 0., false); }
        r.jail.work.tune.again = r.tick + span(6.);
        r.jail.work.event.due = r.tick + span(50.);
        r.jail.king.prank = r.tick + span(90.);
        let watch = |r: &mut Room, seconds: f64| {
            let (mut pranks, mut stamps, mut was, mut stood) = (0, 0, 0, Guard::Walk);
            for i in 0..crate::ticks(seconds) {
                if i % 50 == 0 { r.jail.work.worked = r.tick; }
                r.step();
                let (lamp, guard) = (r.jail.king.lamp.0, r.jail.work.guard.state);
                pranks += u32::from(lamp == 1 && was == 0);
                stamps += u32::from(guard == Guard::Stamp && stood != Guard::Stamp && r.jail.king.act == KingAct::Innocent);
                (was, stood) = (lamp, guard);
            }
            (pranks, stamps)
        };
        let (pranks, stamps) = watch(&mut r, 1500.);
        assert!((3..=6).contains(&pranks) && stamps >= pranks - 1, "{pranks} pranks, {stamps} times he stamped, in 25 minutes");
        till(&mut r, 60., |r| r.jail.king.lamp.0 == 0 && r.jail.king.next.is_empty());
        r.quest_command(HOST, QuestCommand::JailEscape { on: true }).unwrap();
        r.jail.king.prank = 0;
        assert_eq!(watch(&mut r, 200.), (0, 0), "an escape is on");
        // He stays where he can be asked and shows the way from there.
        assert!(r.jail.king.at == BARS && r.jail.way().is_some());
        let mut shown = 0;
        for _ in 0..crate::ticks(120.) {
            r.step();
            let m = r.jail.work.mouse;
            if m.state == Mouse::Point && m.arg >= MOUSE_STONE && m.from == r.tick { shown += 1; assert!(r.king_shows(), "{}", king(&r)); }
        }
        assert!(shown >= 2 && r.jail.king.at == BARS, "{shown} times in two minutes");
    }
    /// With the tune he knocks for the mine, as it is in an evening: he has a life all the same, and is at the pipes' service.
    #[test]
    fn between_his_tunes_he_lives() {
        let mut r = cell(2);
        for a in [1, 2] { r.jail.inside.get_mut(&a).unwrap().until = u64::MAX; }
        // In the middle of the mine, at no pipe.
        for a in [1, 2] { put(&mut r, a, [-1. - a as f32, 0., 1.], 0., false); }
        r.jail.work.tune.again = r.tick + span(6.);
        r.jail.king.quiet = 0;
        let (mut seen, mut last, mut tunes, mut heard) = (BTreeMap::<String, u32>::new(), 0, 0, 0);
        for _ in 0..crate::ticks(900.) {
            r.step();
            if r.jail.work.tune.from != heard { heard = r.jail.work.tune.from; tunes += 1; }
            let k = &r.jail.king;
            if k.from != last { last = k.from; *seen.entry(format!("{:?}", k.act)).or_default() += 1; }
        }
        let own: u32 = ["Yawn", "Hindfoot", "Sneeze", "Days", "Wave", "Ball", "Squeeze", "Box", "Eat", "Polish", "Draw", "Nap"].iter().filter_map(|a| seen.get(*a)).sum();
        assert!(own >= 9 && seen.len() >= 8, "in a quarter of an hour {own} of his own: {seen:?}");
        assert!((7..=14).contains(&tunes), "{tunes} tunes");
        // Somebody goes to a pipe: soon there is one, and the next again after half a minute.
        let q = prison_plan().pipes[0];
        put(&mut r, 1, [q[0] - 0.6 * q[0].signum(), 0., q[2] - 0.6 * q[2].signum()], 0., false);
        let waits = till(&mut r, 40., |r| r.jail.work.tune.from != heard);
        assert!(waits <= TUNE_CALLED + 4., "{waits} s");
        assert_eq!(r.jail.king.at, BARS, "he knocks it from where he is seen");
        assert!(r.jail.work.tune.again <= r.jail.work.tune.over() + span(TUNE_AGAIN));
    }
    #[test]
    fn whoever_comes_does_not_wait_until_he_has_sat_down_again() {
        let mut r = cell(1);
        r.jail.king.go(ANGLING);
        r.jail.king.next.push_back(king_step(KingAct::Box, ANGLING, 170. / 30.));
        r.jail.king.go(BENCH);
        till(&mut r, 30., |r| r.jail.king.act == KingAct::Box);
        before(&mut r, 1);
        run(&mut r, 1.);
        assert_eq!(act(&r), KingAct::Box, "he brings it to its end");
        let mut seen = vec![];
        for _ in 0..crate::ticks(12.) {
            if seen.last() != Some(&act(&r)) { seen.push(act(&r)); }
            r.step();
        }
        assert!(!seen.contains(&KingAct::Sit) && r.jail.king.at == BARS, "{seen:?}");
    }
    #[test]
    fn his_duties_go_first() {
        let mut r = cell(1);
        r.jail.work.tune.again = r.tick + span(14.);
        till(&mut r, 3., |r| r.jail.king.act == KingAct::Rise);
        till(&mut r, 16., |r| r.jail.work.mouse.state == Mouse::Knock);
        assert_eq!((r.jail.king.at, act(&r)), (BARS, KingAct::Stand), "at the pipes before the first note");
        before(&mut r, 1);
        while r.jail.work.mouse.state == Mouse::Knock && r.tick < r.jail.work.mouse.until { assert!(act(&r) != KingAct::Talk, "no word while he knocks"); r.step(); }
        till(&mut r, 4., |r| r.jail.king.act == KingAct::Talk);
    }
}
