#[cfg(test)]
mod prison_chalk_tests {
    use super::*;
    use prison_tests::{HOST, evening, jail, run};

    fn mine(guests: i32) -> Room {
        let mut r = evening(guests);
        for actor in 1..=guests {
            jail(&mut r, actor, 600).unwrap();
            let at = before(0.45 * actor as f32 - 0.9, 1.);
            stand(&mut r, actor, at[0], at[1]);
        }
        r
    }
    /// Before the slate, so far to the right and so far from it.
    fn before(side: f32, off: f32) -> [f32; 2] {
        let s = &duo_plan().slate;
        let (sin, cos) = s.yaw.to_radians().sin_cos();
        [s.at[0] + cos * side - sin * off, s.at[1] - sin * side - cos * off]
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
    }
    fn told(points: &[Spot]) -> String {
        let mut out = Vec::new();
        spots_put(points, &mut out);
        text64(&out)
    }
    fn work(r: &mut Room, actor: i32, k: JailWork) -> Result<()> {
        r.action(actor, Action::Quest { command: QuestCommand::JailWork { k } })
    }
    fn chalk(r: &mut Room, actor: i32, stroke: u32, points: &[Spot]) -> Result<()> {
        work(r, actor, JailWork::Chalk { stroke, colour: 0, at: told(points) })
    }
    fn rag(r: &mut Room, actor: i32, points: &[Spot]) -> Result<()> {
        work(r, actor, JailWork::Rag { at: told(points) })
    }
    fn row(x: i16, y: i16, step: i16, count: usize) -> Vec<Spot> {
        (0..count as i16).map(|i| [x + i * step, y]).collect()
    }
    /// What a client makes of the answers.
    #[derive(Default)]
    struct Seen { count: u32, left: usize, whose: i32, own: (u32, u32), hands: usize, lines: BTreeMap<u32, (u8, Vec<Spot>)> }
    impl Seen {
        fn ask(&mut self, r: &mut Room, actor: i32) -> usize {
            let Err(text) = work(r, actor, JailWork::Slate { have: self.count, who: false }) else { return 0 };
            let parts: Vec<&str> = text.split(':').collect();
            assert_eq!((parts[0], parts.len()), ("slate", 10), "{text}");
            self.count = parts[1].parse().unwrap();
            if parts[2] == "1" { self.lines.clear(); }
            self.left = parts[3].parse().unwrap();
            self.whose = parts[4].parse().unwrap();
            self.own = (parts[5].parse().unwrap(), parts[6].parse().unwrap());
            self.hands = photo_archive::decode(parts[7].as_bytes()).unwrap().len() / 8;
            for id in photo_archive::decode(parts[8].as_bytes()).unwrap().chunks(3) {
                self.lines.remove(&u32::from_be_bytes([0, id[0], id[1], id[2]]));
            }
            let data = photo_archive::decode(parts[9].as_bytes()).unwrap();
            let mut i = 0;
            while i < data.len() {
                let count = data[i + 5] as usize;
                let id = u32::from_be_bytes([0, data[i], data[i + 1], data[i + 2]]);
                self.lines.insert(id, (data[i + 4] & !PIECE, spots_get(&data[i + 6..i + 7 + 2 * count], count).unwrap()));
                i += 7 + 2 * count;
            }
            text.len()
        }
        fn same(&self, r: &Room) {
            let here: BTreeMap<u32, (u8, Vec<Spot>)> = r.jail.slate.lines.iter().map(|l| (l.id, (l.colour, l.points.clone()))).collect();
            assert_eq!(self.lines, here);
            assert_eq!(self.count, r.jail.slate.count);
        }
    }

    #[test]
    fn a_stroke_grows_and_the_others_get_only_what_is_new() {
        let mut r = mine(2);
        let (mut own, mut other) = (Seen::default(), Seen::default());
        assert_eq!(other.ask(&mut r, 2), 0, "a clean slate says nothing");
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        other.ask(&mut r, 2);
        assert_eq!((other.lines.len(), other.hands, other.own), (1, 1, (0, 0)));
        chalk(&mut r, 1, 1, &row(195, 100, 5, 20)).unwrap();
        assert_eq!(r.jail.slate.lines.len(), 1, "the same line goes on");
        assert_eq!(r.jail.slate.lines[0].points.len(), 39);
        chalk(&mut r, 1, 1, &row(290, 100, 5, 40)).unwrap();
        assert_eq!(r.jail.slate.lines.iter().map(|l| l.points.len()).collect::<Vec<_>>(), [64, 15], "and in a second one, from its last point");
        chalk(&mut r, 1, 2, &row(100, 300, 5, 10)).unwrap();
        other.ask(&mut r, 2);
        other.same(&r);
        own.ask(&mut r, 1);
        assert_eq!((own.own, own.hands, own.whose, other.whose), ((2, 10), 0, 0, -1), "whose own hand that is needs not be told");
        assert_eq!(own.left, CHALK_EACH - 89);
        assert_eq!(other.ask(&mut r, 2), 0, "nothing new, no answer");
        // Only the last line changes.
        run(&mut r, 1.);
        chalk(&mut r, 1, 2, &row(145, 300, 5, 5)).unwrap();
        assert!(other.ask(&mut r, 2) < 120);
        other.same(&r);
    }
    #[test]
    fn it_is_no_part_of_the_rooms_state_and_does_not_stir_it() {
        let mut r = mine(1);
        run(&mut r, 5.);
        r.jail.work.event.due = u64::MAX;
        let (revision, size) = (r.revision, serde_json::to_vec(&r.snapshot()).unwrap().len());
        for n in 0..12 {
            chalk(&mut r, 1, n + 1, &row(100, 20 * n as i16 + 30, 10, 20)).unwrap();
            work(&mut r, 1, JailWork::Slate { have: 0, who: false }).unwrap_err();
        }
        rag(&mut r, 1, &[[150, 40], [160, 100]]).unwrap();
        assert_eq!(r.revision, revision);
        let state = r.snapshot();
        assert!(serde_json::to_vec(&state).unwrap().len() < size + 8);
        assert_eq!(state["chalk"], json!(r.jail.slate.count));
        assert!(state["implemented"].as_array().unwrap().contains(&json!("jail_chalk")));
    }
    #[test]
    fn who_may_see_it_and_who_may_draw() {
        let mut r = mine(1);
        r.join(2, "guest2".into()).unwrap();
        run(&mut r, 0.2);
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        let look = |r: &mut Room, who: i32| work(r, who, JailWork::Slate { have: 0, who: false }).unwrap_err();
        assert_eq!(look(&mut r, 2), "out_of_reach", "from the hall");
        assert!(look(&mut r, HOST).starts_with("slate:"), "the host's desk");
        assert_eq!(chalk(&mut r, 2, 1, &row(100, 100, 5, 20)).unwrap_err(), "not_jailed");
        assert_eq!(rag(&mut r, HOST, &[[100, 100]]).unwrap_err(), "not_jailed");
        r.quest_command(2, QuestCommand::JailVisit { actor: 1 }).unwrap();
        assert!(look(&mut r, 2).starts_with("slate:"), "a friend at the bars");
        assert_eq!(chalk(&mut r, 2, 1, &row(100, 100, 5, 20)).unwrap_err(), "not_jailed");
        r.quest_command(2, QuestCommand::JailVisit { actor: 0 }).unwrap();
        run(&mut r, 2.);
        assert_eq!(look(&mut r, 2), "out_of_reach");
        // The operator's camera is in the mine: whoever looks at the stage's screen sees the slate.
        r.broadcast = 103;
        r.players.get_mut(&103).unwrap().mine = true;
        assert!(look(&mut r, 2).starts_with("slate:"));
        // Behind it, and too far before it.
        let at = before(0., -0.8);
        stand(&mut r, 1, at[0], at[1]);
        assert_eq!(chalk(&mut r, 1, 2, &row(100, 100, 5, 20)).unwrap_err(), "out_of_reach");
        let at = before(0., 3.2);
        stand(&mut r, 1, at[0], at[1]);
        assert_eq!(chalk(&mut r, 1, 2, &row(100, 100, 5, 20)).unwrap_err(), "out_of_reach");
    }
    /// Whoever is brought in must not see the back of the slate first: the places behind it are the last three of the twelve.
    #[test]
    fn nobody_arrives_behind_the_slate_while_there_is_room_before_it() {
        let s = &duo_plan().slate;
        let (sin, cos) = s.yaw.to_radians().sin_cos();
        let before = |q: &[f32; 3]| -((q[0] - s.at[0]) * sin + (q[2] - s.at[1]) * cos) - s.ahead;
        let spots = &prison_plan().spawns;
        assert_eq!(spots.len(), 12);
        assert!(spots[..9].iter().all(|q| before(q) > 0.), "{:?}", spots.iter().map(before).collect::<Vec<_>>());
        // Whoever comes first can take the chalk where he arrives.
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.3);
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
    }
    #[test]
    fn nonsense_is_refused() {
        let mut r = mine(1);
        let mut says = |at: &str| work(&mut r, 1, JailWork::Chalk { stroke: 1, colour: 0, at: at.into() }).unwrap_err();
        for at in ["", "AAA", "????", "AAAAAA=="] {
            assert_eq!(says(at), "invalid_mark", "{at:?}");
        }
        assert_eq!(says(&"A".repeat(4000)), "invalid_mark");
        assert_eq!(says(&told(&[[849, 100], [860, 100]])), "invalid_mark", "beside the slate");
        assert_eq!(work(&mut r, 1, JailWork::Chalk { stroke: 1, colour: 3, at: told(&[[1, 1], [2, 2]]) }).unwrap_err(), "invalid_mark");
        assert_eq!(chalk(&mut r, 1, 1, &row(0, 0, 1, 65)).unwrap_err(), "invalid_mark");
        chalk(&mut r, 1, 1, &[[850, 525]]).unwrap();
        assert_eq!(r.jail.slate.lines.len(), 1);
    }
    #[test]
    fn a_flood_is_held_back() {
        let mut r = mine(1);
        let mut taken = 0;
        for n in 0..40 {
            taken += chalk(&mut r, 1, n + 1, &row(100, 100, 5, 60)).is_ok() as usize;
        }
        assert_eq!(taken, 5);
        run(&mut r, 1.);
        assert!(chalk(&mut r, 1, 50, &row(100, 100, 5, 60)).is_ok());
        let look = |r: &mut Room| work(r, 1, JailWork::Slate { have: 0, who: false }).unwrap_err();
        assert!(look(&mut r).starts_with("slate:"));
        assert_eq!(look(&mut r), "too_soon", "everything again at once");
        run(&mut r, SLATE_WHOLE + 0.1);
        assert!(look(&mut r).starts_with("slate:"));
    }
    #[test]
    fn the_rag_takes_away_what_it_goes_over_and_cuts_long_lines() {
        let mut r = mine(2);
        let mut other = Seen::default();
        chalk(&mut r, 1, 1, &[[0, 100], [120, 100], [240, 100], [360, 100]]).unwrap();
        chalk(&mut r, 1, 2, &row(10, 400, 5, 30)).unwrap();
        other.ask(&mut r, 2);
        // Down across the long line, between two of its points.
        rag(&mut r, 2, &[[180, 20], [180, 120], [180, 180]]).unwrap();
        let mut left: Vec<Vec<Spot>> = r.jail.slate.lines.iter().filter(|l| l.points[0][1] == 100).map(|l| l.points.clone()).collect();
        left.sort();
        assert_eq!(left.len(), 2, "{left:?}");
        // The same numbers as in the mod's test (ci/prison-tests): both reckon alike.
        assert_eq!(left, [vec![[0, 100], [120, 100], [152, 100]], vec![[208, 100], [240, 100], [360, 100]]]);
        other.ask(&mut r, 2);
        other.same(&r);
        assert_eq!(r.jail.slate.lines.iter().find(|l| l.points[0][1] == 400).unwrap().points.len(), 30, "the other is whole");
        // Over it all.
        for y in [60, 100, 140, 380, 420] {
            run(&mut r, 0.3);
            rag(&mut r, 2, &(0..=9).map(|i| [i * 45, y]).collect::<Vec<_>>()).unwrap();
        }
        assert!(r.jail.slate.lines.is_empty(), "{:?}", r.jail.slate.lines);
        other.ask(&mut r, 2);
        other.same(&r);
        // A stroke being drawn goes on after somebody has wiped over it.
        chalk(&mut r, 1, 3, &row(100, 100, 5, 20)).unwrap();
        rag(&mut r, 2, &[[195, 100]]).unwrap();
        chalk(&mut r, 1, 3, &row(195, 100, 5, 20)).unwrap();
        assert_eq!(r.jail.slate.lines.len(), 2);
    }
    #[test]
    fn full_means_the_new_line_is_refused_and_nothing_old_goes() {
        let mut r = mine(3);
        let draw = |r: &mut Room, who: i32, most: usize| {
            for n in 0..most as i16 {
                r.jail.slate.ink.clear();
                if let Err(e) = chalk(r, who, n as u32 + 1, &(0..60).map(|i| [10 * i + who as i16, (n * 7 + who as i16 * 3) % 520]).collect::<Vec<_>>()) {
                    assert_eq!(e, "chalk_used_up");
                    return n;
                }
            }
            -1
        };
        assert_eq!(draw(&mut r, 1, 100), 50, "3000 points");
        assert_eq!(draw(&mut r, 2, 100), 50);
        assert_eq!(draw(&mut r, 3, 100), 33, "8000 in all");
        assert_eq!(r.jail.slate.lines.len(), 133);
        assert_eq!(r.jail.slate.lines[0].by, 0);
        // Under another connection it is the same person with the same chalk.
        rag(&mut r, 3, &(0..60).map(|i| [10 * i, 200]).collect::<Vec<_>>()).unwrap();
        assert!(r.jail.slate.left("GUEST1 ") > 0 || r.jail.slate.left("guest1") > 0);
        assert_eq!(draw(&mut r, 3, 1), -1, "wiped, there is room again");
    }
    /// The fullest slate there can be goes to somebody who has just come in as one text a Photon string can hold, and is as
    /// small in the save.
    #[test]
    fn the_fullest_slate_fits_into_one_answer() {
        let mut slate = Slate::default();
        slate.names = vec!["a".into()];
        for n in 0..SLATE_LINES {
            let count = if n < SLATE_LINES - 1 { 13 } else { LINE_POINTS };
            slate.line_new(0, 0, 1, row(10, (n % 500) as i16, 5, count));
        }
        assert!(slate.points() + LINE_POINTS >= SLATE_POINTS - 200);
        let (text, whole) = slate.answer(0, 100, 1, "a");
        assert!(whole && text.len() < 32000, "{}", text.len());
        assert!(serde_json::to_vec(&slate.saved()).unwrap().len() < 32000);
    }
    #[test]
    fn whoever_missed_too_much_gets_everything_anew() {
        let mut r = mine(2);
        let mut other = Seen::default();
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        other.ask(&mut r, 2);
        for n in 0..SLATE_GONE as u32 + 20 {
            r.jail.slate.ink.clear();
            chalk(&mut r, 1, n + 2, &[[400, 400], [410, 400]]).unwrap();
            rag(&mut r, 1, &[[405, 400]]).unwrap();
        }
        chalk(&mut r, 1, 5000, &[[500, 400], [510, 400]]).unwrap();
        run(&mut r, 2.);
        assert!(other.count < r.jail.slate.floor);
        other.ask(&mut r, 2);
        other.same(&r);
        assert_eq!(other.lines.len(), 2);
    }
    #[test]
    fn the_host_wipes_it_and_alone_hears_the_names() {
        let mut r = mine(2);
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        chalk(&mut r, 2, 1, &row(100, 200, 5, 20)).unwrap();
        assert_eq!(work(&mut r, 1, JailWork::Slate { have: 0, who: true }).unwrap_err(), "host_required");
        let names = work(&mut r, HOST, JailWork::Slate { have: 0, who: true }).unwrap_err();
        assert_eq!(names, format!("slatewho:{}:[\"guest1\",\"guest2\"]", r.jail.slate.count));
        rag(&mut r, 2, &(0..20).map(|i| [100 + 5 * i, 200]).collect::<Vec<_>>()).unwrap();
        assert!(work(&mut r, HOST, JailWork::Slate { have: 0, who: true }).unwrap_err().ends_with(":[\"guest1\"]"), "nothing of the other's is left");
        let mut other = Seen::default();
        other.ask(&mut r, 2);
        assert!(!serde_json::to_string(&r.snapshot()["chalk"]).unwrap().contains("guest"));
        assert_eq!(r.quest_command(1, QuestCommand::JailWipe).unwrap_err(), "host_required");
        r.quest_command(HOST, QuestCommand::JailWipe).unwrap();
        run(&mut r, 2.);
        other.ask(&mut r, 2);
        other.same(&r);
        assert!(other.lines.is_empty());
    }
    /// Whose a line is and how much chalk is left goes by the name, not by the connection.
    #[test]
    fn whoever_was_lost_draws_on_as_the_same_person() {
        let mut r = mine(2);
        let key = |n: i32| format!("{n:032x}");
        r.players.get_mut(&1).unwrap().back = key(1);
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        r.leave_lost(1).unwrap();
        run(&mut r, 40.);
        assert_eq!(r.jail.slate.lines.len(), 1);
        assert!(r.join_back(9, "guest1".into(), Some(key(99)), Some(key(1))).unwrap());
        run(&mut r, 0.5);
        let at = before(0., 1.);
        stand(&mut r, 9, at[0], at[1]);
        let mut seen = Seen::default();
        seen.ask(&mut r, 9);
        assert_eq!((seen.whose, seen.left, seen.lines.len()), (0, CHALK_EACH - 20, 1));
        // The stroke that was cut off goes on where the hand is now; what never arrived is a gap, not a line across.
        chalk(&mut r, 9, 1, &row(260, 100, 5, 10)).unwrap();
        assert_eq!((r.jail.slate.lines.len(), r.jail.slate.used(0), r.jail.slate.names.len()), (2, 30, 1));
        // And in a new world, as a newcomer with the same name.
        let saved = serde_json::to_string(&r.mine_saved()).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&saved).unwrap()));
        let mut seen = Seen::default();
        seen.ask(&mut again, 1);
        assert_eq!((seen.whose, seen.left, seen.lines.len()), (0, CHALK_EACH - 30, 2));
    }
    #[test]
    fn it_stays_over_the_evening_and_a_restart() {
        let mut r = mine(2);
        let edits = r.mine_edits();
        chalk(&mut r, 1, 1, &row(100, 100, 5, 20)).unwrap();
        chalk(&mut r, 2, 1, &[[200, 200], [210, 210], [190, 230]]).unwrap();
        run(&mut r, 2.);
        assert_eq!(r.mine_edits(), edits, "the side file waits for the hand to rest");
        run(&mut r, 3.);
        assert_eq!(r.mine_edits(), edits + 1);
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        assert_eq!(r.jail.slate.lines.len(), 2, "a new evening leaves it");
        let saved = r.mine_saved();
        let text = serde_json::to_string(&saved).unwrap();
        let mut again = mine(1);
        again.mine_restore(Some(serde_json::from_str(&text).unwrap()));
        assert_eq!(again.mine_saved().slate, saved.slate);
        let lines = |r: &Room| r.jail.slate.lines.iter().map(|l| (l.by, l.colour, l.points.clone())).collect::<Vec<_>>();
        assert_eq!(lines(&again), lines(&r));
        assert_eq!(again.jail.slate.used(0), 20, "and whose it is");
        // A save from before there was a slate, and one that is broken.
        let mut old: Value = serde_json::from_str(&text).unwrap();
        old.as_object_mut().unwrap().remove("slate");
        let mut third = mine(1);
        third.mine_restore(Some(serde_json::from_value(old.clone()).unwrap()));
        assert!(third.jail.slate.lines.is_empty() && third.mine_saved().slate.is_none());
        for lines in ["?", "AAAA", "AAAAAAAAAAAAAAAA", &"/".repeat(400)] {
            old["slate"] = json!({"names": ["x"], "lines": lines});
            third.mine_restore(Some(serde_json::from_value(old.clone()).unwrap()));
            assert!(third.jail.slate.lines.is_empty(), "{lines}");
        }
    }
}
