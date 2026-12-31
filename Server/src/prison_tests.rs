#[cfg(test)]
mod prison_tests {
    use super::*;

    pub(super) const HOST: i32 = 101;
    const DJ: i32 = 102;
    const OPERATOR: i32 = 103;

    pub(super) fn evening(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("prison".into(), map, 7).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        for (actor, role) in [(HOST, StageRole::Host), (DJ, StageRole::Dj), (OPERATOR, StageRole::Operator)] {
            r.join(actor, format!("staff{actor}")).unwrap();
            r.set_role(actor, role).unwrap();
        }
        run(&mut r, 0.2);
        r
    }
    pub(super) fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    pub(super) fn jail(r: &mut Room, actor: i32, seconds: u32) -> Result<()> {
        let press = r.tick as u32 * 100 + actor as u32;
        r.quest_command(HOST, QuestCommand::Jail { actor, seconds, press })
    }
    fn refused(what: Result<()>) -> String {
        what.expect_err("should have been refused").to_string()
    }
    fn local(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point(PRISON_AT)
    }
    fn inside(r: &Room, actor: i32) -> bool {
        let at = local(r, actor);
        at.x.abs() < PRISON_HALF[0] && at.z.abs() < PRISON_HALF[1] && (0. ..2.5).contains(&at.y)
    }
    fn in_hall(r: &Room, actor: i32) -> bool {
        let at = r.physics.bodies[r.players[&actor].body].translation() - r.map.point([0., 0., 0.]);
        at.x.abs() < 60. && at.z.abs() < 80. && !r.players[&actor].mine
    }
    fn left(r: &Room, actor: i32) -> f64 {
        (r.jail.inside[&actor].until - r.tick) as f64 / crate::ticks(1.) as f64
    }
    fn news(r: &Room) -> Vec<(String, String)> {
        r.snapshot()["jail"]["news"].as_array().unwrap().iter().map(|n| (n[1].as_str().unwrap().into(), n[2].as_str().unwrap().into())).collect()
    }

    #[test]
    fn a_sentence_ends_by_itself_in_the_hall() {
        let mut r = evening(1);
        jail(&mut r, 1, 60).unwrap();
        run(&mut r, 1.);
        assert!(inside(&r, 1) && r.is_jailed(1), "{:?}", local(&r, 1));
        run(&mut r, 58.);
        assert!(inside(&r, 1) && r.is_jailed(1));
        run(&mut r, 2.);
        assert!(in_hall(&r, 1) && !r.is_jailed(1));
        assert_eq!(news(&r), [("in".to_string(), "guest1".to_string()), ("out".into(), "guest1".into())]);
    }
    #[test]
    fn news_says_whose_it_is_when_two_share_a_name() {
        let mut r = evening(2);
        r.players.get_mut(&2).unwrap().name = "guest1".into();
        jail(&mut r, 2, 60).unwrap();
        r.quest_command(HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        let state = r.snapshot();
        let whose: Vec<i64> = state["jail"]["news"].as_array().unwrap().iter().map(|n| n[4].as_i64().unwrap_or(-1)).collect();
        assert_eq!(whose, [2, 2]);
    }
    #[test]
    fn the_host_frees_early_and_home_frees_too() {
        for home in [false, true] {
            let mut r = evening(1);
            jail(&mut r, 1, 300).unwrap();
            run(&mut r, 1.);
            let free = if home { QuestCommand::Home { actor: 1 } } else { QuestCommand::JailFree { actor: 1 } };
            r.quest_command(HOST, free).unwrap();
            run(&mut r, 1.);
            assert!(in_hall(&r, 1) && !r.is_jailed(1), "home: {home}");
            assert_eq!(news(&r).last().unwrap().0, "freed");
        }
        let mut r = evening(1);
        assert_eq!(refused(r.quest_command(HOST, QuestCommand::JailFree { actor: 1 })), "not_jailed");
    }
    #[test]
    fn a_second_sentence_sets_the_new_time_and_the_same_press_counts_once() {
        let mut r = evening(1);
        r.quest_command(HOST, QuestCommand::Jail { actor: 1, seconds: 600, press: 5 }).unwrap();
        run(&mut r, 100.);
        r.quest_command(HOST, QuestCommand::Jail { actor: 1, seconds: 600, press: 5 }).unwrap();
        assert!((left(&r, 1) - 500.).abs() < 1., "a repeated packet: {}", left(&r, 1));
        let warp = r.players[&1].warp;
        r.quest_command(HOST, QuestCommand::Jail { actor: 1, seconds: 60, press: 6 }).unwrap();
        assert!((left(&r, 1) - 60.).abs() < 1.);
        assert_eq!(r.players[&1].warp, warp, "already inside: nobody is moved");
    }
    #[test]
    fn only_a_host_jails_and_never_a_host() {
        let mut r = evening(2);
        for actor in [1, DJ, OPERATOR] {
            assert_eq!(refused(r.quest_command(actor, QuestCommand::Jail { actor: 2, seconds: 60, press: 1 })), "host_required");
            assert_eq!(refused(r.quest_command(actor, QuestCommand::JailFree { actor: 2 })), "host_required");
        }
        assert_eq!(refused(jail(&mut r, HOST, 60)), "cannot_jail_host");
        assert_eq!(refused(jail(&mut r, 77, 60)), "not_joined");
        jail(&mut r, 1, 60).unwrap();
        r.set_role(1, StageRole::Host).unwrap();
        run(&mut r, 0.5);
        assert!(!r.is_jailed(1) && in_hall(&r, 1), "made a host: free");
    }
    #[test]
    fn the_thirteenth_is_refused_and_twelve_stand_apart() {
        let mut r = evening(13);
        for actor in 1..=12 {
            jail(&mut r, actor, 300).unwrap();
        }
        assert_eq!(refused(jail(&mut r, 13, 300)), "jail_full");
        run(&mut r, 1.);
        for a in 1..=12 {
            assert!(inside(&r, a), "{a}: {:?}", local(&r, a));
            for b in 1..a {
                assert!((local(&r, a) - local(&r, b)).length() > 0.7, "{a} and {b}");
            }
        }
        jail(&mut r, 12, 60).unwrap();
    }
    #[test]
    fn seconds_outside_the_list_are_refused() {
        let mut r = evening(1);
        for seconds in [0, 61, 1801, 3600] {
            assert_eq!(refused(jail(&mut r, 1, seconds)), "invalid_seconds");
        }
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&serde_json::json!("jail_long")));
        for seconds in [60, 180, 300, 600, 1200, 1800] {
            jail(&mut r, 1, seconds).unwrap();
            r.step();
            assert!((left(&r, 1) - seconds as f64).abs() < 0.1);
        }
    }
    #[test]
    fn leaving_stops_the_clock_and_coming_back_goes_on() {
        let mut r = evening(2);
        jail(&mut r, 1, 180).unwrap();
        run(&mut r, 60.);
        r.leave(1).unwrap();
        run(&mut r, 120.);
        r.join(9, "  GUEST1 ".trim().into()).unwrap();
        run(&mut r, 0.5);
        assert!(inside(&r, 9) && r.is_jailed(9), "{:?}", local(&r, 9));
        assert!((left(&r, 9) - 119.5).abs() < 1., "{}", left(&r, 9));
        run(&mut r, 121.);
        assert!(in_hall(&r, 9));
        r.leave(9).unwrap();
        r.join(10, "guest1".into()).unwrap();
        run(&mut r, 0.2);
        assert!(!r.is_jailed(10), "served: nothing waits under the name");
    }
    #[test]
    fn every_old_place_is_given_up() {
        type Set = fn(&mut Room);
        let places: [(&str, Set); 8] = [
            ("a seat", |r| { r.seats[0] = 1; r.players.get_mut(&1).unwrap().seat = Some(0); }),
            ("the train", |r| r.quest_to_train(1).unwrap()),
            ("a quest room", |r| {
                r.quest_command(HOST, QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
                r.quest_command(HOST, QuestCommand::Assign { actor: 2, team: 1 }).unwrap();
                r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
            }),
            ("a party game", |r| {
                r.quest_command(HOST, QuestCommand::PartyOpen { mode: "tag".into(), seconds: 60 }).unwrap();
                r.quest_command(HOST, QuestCommand::PartyStart { actors: vec![1, 2, 3] }).unwrap();
            }),
            ("a song", |r| {
                r.karaoke.asks.push(KaraokeAsk { actor: 1, name: "guest1".into(), song: 1, admitted: true });
                r.karaoke.run = Some(KaraokeRun { n: 1, actor: 1, name: "guest1".into(), song: 1, phase: KaraokePhase::Called, since: 0, sung_until: 0, votes: Default::default(), marks: Default::default(), marked_at: 0, lines: Default::default(), last_line: None, result: None, booked: None });
            }),
            ("a tumble", |r| { r.input(1, Input { seq: 1, tumble: true, ..Default::default() }).unwrap(); run(r, 0.1); assert!(r.players[&1].tumble.is_some()); }),
            ("the DJ's desk", |r| { r.set_role(1, StageRole::Guest).unwrap(); r.set_role(DJ, StageRole::Guest).unwrap(); r.set_role(1, StageRole::Dj).unwrap(); r.role_primary(1).unwrap(); r.dj_track(1, "song".into(), 1, 0).unwrap(); }),
            ("the camera", |r| { r.set_role(1, StageRole::Operator).unwrap(); r.role_flight(1).unwrap(); r.role_broadcast(1).unwrap(); }),
        ];
        for (name, set) in places {
            let mut r = evening(4);
            set(&mut r);
            run(&mut r, 0.3);
            jail(&mut r, 1, 60).unwrap();
            run(&mut r, 1.);
            let p = &r.players[&1];
            assert!(inside(&r, 1) && p.mine && r.is_jailed(1), "{name}: {:?}", local(&r, 1));
            assert!(p.seat.is_none() && p.wing.is_none() && p.tumble.is_none() && p.deck.is_none() && !p.role.flying && !p.role.at_desk, "{name}");
            assert!(!r.seats.contains(&1) && !r.activities.riding(&1), "{name}");
            assert!(!r.quest.party.active(1) && !r.quest.party.players().contains(&1), "{name}");
            assert!(r.karaoke.asks.iter().all(|a| a.actor != 1) && r.karaoke.run.as_ref().is_none_or(|k| k.actor != 1), "{name}");
            assert!(r.broadcast != 1 && r.microphone_owner != 1 && r.dj_track.is_none(), "{name}");
            assert!(r.physics.colliders[p.collider].is_enabled(), "{name}: walks on its own feet");
            run(&mut r, 60.);
            assert!(in_hall(&r, 1), "{name}: out in the hall");
        }
    }
    #[test]
    fn group_commands_pass_prisoners_by() {
        let mut r = evening(6);
        for actor in 1..=6 {
            r.quest_command(HOST, QuestCommand::Assign { actor, team: if actor <= 2 { 1 } else { 2 } }).unwrap();
        }
        jail(&mut r, 1, 600).unwrap();
        let stays = |r: &mut Room, what: &str| {
            run(r, 0.3);
            assert!(inside(r, 1) && r.is_jailed(1) && !r.activities.riding(&1), "{what}");
        };
        r.quest_command(HOST, QuestCommand::Gather).unwrap();
        stays(&mut r, "gather");
        for place in ["train", "hall"] {
            r.quest_command(HOST, QuestCommand::Send { team: 1, place: place.into() }).unwrap();
            stays(&mut r, place);
        }
        r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
        stays(&mut r, "start");
        let index = r.quest_room("wardrobe").unwrap();
        assert!(!r.quest.runs[index].as_ref().unwrap().slots.contains(&1));
        r.quest_command(HOST, QuestCommand::Skip { room: "wardrobe".into() }).unwrap();
        run(&mut r, 20.);
        stays(&mut r, "the room's end");
        assert_eq!(r.quest.teams.get(&1), Some(&1), "their team stays theirs");
        r.quest_command(HOST, QuestCommand::Deal { size: 2 }).unwrap();
        stays(&mut r, "deal");
        r.quest_command(HOST, QuestCommand::PartyOpen { mode: "hide".into(), seconds: 0 }).unwrap();
        assert_eq!(refused(r.quest_command(HOST, QuestCommand::PartyStart { actors: vec![1, 2, 3] })), "party_ineligible");
        r.quest_command(HOST, QuestCommand::PartyStop).unwrap();
        r.quest_command(OPERATOR, QuestCommand::RoleSet { what: RoleSwitch::Flight, on: true }).unwrap();
        r.action(OPERATOR, Action::RoleGoto { actor: 1 }).unwrap();
        r.action(OPERATOR, Action::RoleFollow { actor: 1 }).unwrap();
        run(&mut r, 0.5);
        assert!((local(&r, OPERATOR) - local(&r, 1)).length() < 3., "the camera films the mine: {:?}", local(&r, OPERATOR));
        jail(&mut r, 2, 600).unwrap();
        r.leave(3).unwrap();
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        run(&mut r, 0.3);
        assert!(!r.is_jailed(1) && !r.is_jailed(2) && in_hall(&r, 1) && in_hall(&r, 2), "a reset frees all");
    }
    #[test]
    fn into_the_train_go_whole_teams_as_long_as_there_are_seats() {
        let mut r = evening(26);
        r.quest_command(HOST, QuestCommand::Deal { size: 4 }).unwrap();
        run(&mut r, 0.3);
        let aboard = |r: &Room| (1..=26).filter(|a| r.activities.berths.contains(a)).count();
        assert_eq!(aboard(&r), 0, "the deal moves nobody");
        r.quest_command(HOST, QuestCommand::Aboard).unwrap();
        run(&mut r, 0.3);
        // Twenty seats: five teams of four sit, the two others stay where they are.
        assert_eq!(aboard(&r), 20);
        for team in 1..=7u8 {
            let of = r.quest.members(team);
            let sit = of.iter().filter(|a| r.activities.berths.contains(a)).count();
            assert_eq!(sit, if team <= 5 { of.len() } else { 0 }, "team {team}");
        }
        assert!(r.quest_command(HOST, QuestCommand::Aboard).is_ok(), "those who sit are no fault");
    }
    #[test]
    fn a_guest_goes_in_of_his_own_accord_and_comes_out_when_he_likes() {
        let mut r = evening(14);
        let me = |seconds| QuestCommand::JailMe { seconds };
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("jail_self")));
        assert_eq!(refused(r.quest_command(HOST, me(300))), "cannot_jail_host");
        assert_eq!(refused(r.quest_command(1, me(1800))), "invalid_seconds");
        assert_eq!(refused(r.quest_command(1, QuestCommand::JailOut)), "not_jailed");
        r.quest_command(1, me(300)).unwrap();
        run(&mut r, 1.);
        assert!(r.is_jailed(1) && r.players[&1].mine);
        assert_eq!(r.snapshot()["jail"]["inside"]["1"][2], json!(true), "told as of his own accord");
        assert_eq!(refused(r.quest_command(1, me(300))), "already_jailed");
        // Out by himself, into the hall; not in again at once.
        r.quest_command(1, QuestCommand::JailOut).unwrap();
        run(&mut r, 0.3);
        assert!(!r.is_jailed(1) && in_hall(&r, 1));
        assert_eq!(refused(r.quest_command(1, me(60))), "too_soon");
        run(&mut r, 16.);
        r.quest_command(1, me(60)).unwrap();
        // The time runs out as any other.
        run(&mut r, 62.);
        assert!(!r.is_jailed(1) && in_hall(&r, 1));
        // Whom the host sends stays, also when he had come by himself before.
        r.quest_command(2, me(60)).unwrap();
        jail(&mut r, 2, 600).unwrap();
        assert_eq!(refused(r.quest_command(2, QuestCommand::JailOut)), "not_of_own_accord");
        assert!(r.snapshot()["jail"]["inside"]["2"].as_array().unwrap().len() == 2);
        // From a quest room nobody goes; two places stay free for the host.
        r.quest_command(HOST, QuestCommand::Assign { actor: 3, team: 1 }).unwrap();
        r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() }).unwrap();
        run(&mut r, 1.);
        assert_eq!(refused(r.quest_command(3, me(60))), "in_a_room");
        for a in 4..=12 {
            r.quest_command(a, me(300)).unwrap();
        }
        assert_eq!(refused(r.quest_command(13, me(300))), "jail_full");
        jail(&mut r, 13, 60).unwrap();
        jail(&mut r, 14, 60).unwrap();
    }
    #[test]
    fn a_deal_leaves_no_team_too_big_for_a_prisoner_to_come_back_to() {
        let mut r = evening(7);
        r.quest_command(HOST, QuestCommand::Deal { size: 3 }).unwrap();
        for actor in [1, 7] {
            jail(&mut r, actor, 60).unwrap();
        }
        r.quest_command(HOST, QuestCommand::Deal { size: 3 }).unwrap();
        assert_eq!((r.quest.members(1).len(), r.quest.members(2).len()), (3, 2));
        assert_eq!((r.quest.teams.get(&1), r.quest.teams.get(&7)), (None, Some(&3)), "a full team is left, one with room is kept");
    }
    #[test]
    fn whoever_comes_back_before_their_old_connection_is_gone_serves_on() {
        for leaves in [None, Some(1.), Some(6.)] {
            let mut r = evening(1);
            jail(&mut r, 1, 600).unwrap();
            run(&mut r, 5.);
            r.join(2, "Guest1 ".into()).unwrap();
            if let Some(after) = leaves {
                run(&mut r, after);
                r.leave(1).unwrap();
            }
            run(&mut r, 8. - leaves.unwrap_or(0.));
            assert!(r.is_jailed(2) && inside(&r, 2), "the old one leaves: {leaves:?}");
            assert!((580. ..=596.).contains(&left(&r, 2)), "{} left", left(&r, 2));
            assert!(r.jail.away.is_empty(), "nothing waits for the next of that name");
        }
    }
    #[test]
    fn a_silent_prisoner_is_not_let_out_by_somebody_of_the_same_name() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        r.join(2, "guest1".into()).unwrap();
        run(&mut r, 8.);
        assert!(r.is_jailed(1) && inside(&r, 1), "silence is no way out");
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        run(&mut r, 0.5);
        r.leave(1).unwrap();
        r.leave(2).unwrap();
        r.join(3, "guest1".into()).unwrap();
        assert!(r.is_jailed(3), "nor is coming back");
    }
    #[test]
    fn two_crashes_in_a_row_leave_no_second_sentence_behind() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        r.join(2, "guest1".into()).unwrap();
        run(&mut r, 5.);
        r.leave(2).unwrap();
        r.join(3, "guest1".into()).unwrap();
        run(&mut r, 1.);
        r.leave(1).unwrap();
        run(&mut r, 1.);
        assert!(r.is_jailed(3) && r.jail.away.is_empty(), "{:?}", r.jail.away.keys());
    }
    #[test]
    fn of_two_sentences_under_one_name_the_hosts_last_is_served() {
        // The host sends the newcomer (2) or the old connection (1) down again, before the sentence is handed over or after.
        for (first, last) in [(60, 600), (600, 60)] {
            for (whom, wait) in [(2, 1.), (1, 1.), (2, 5.), (1, 5.)] {
                let mut r = evening(1);
                jail(&mut r, 1, first).unwrap();
                run(&mut r, 1.);
                r.join(2, "guest1".into()).unwrap();
                run(&mut r, wait);
                jail(&mut r, whom, last).unwrap();
                run(&mut r, 0.2);
                r.leave(1).unwrap();
                run(&mut r, 0.2);
                assert!(r.is_jailed(2) && (last as f64 - left(&r, 2)).abs() < 1., "{first} then {last}, {whom} after {wait} s: {} left", left(&r, 2));
                assert!(r.jail.away.is_empty() && r.jail.back.is_empty());
            }
        }
    }
    #[test]
    fn two_old_connections_leave_no_sentence_behind() {
        for gone in [[1, 2], [2, 1]] {
            let mut r = evening(1);
            jail(&mut r, 1, 600).unwrap();
            run(&mut r, 1.);
            for actor in [2, 3] {
                r.join(actor, "guest1".into()).unwrap();
                run(&mut r, 5.);
            }
            assert!(r.is_jailed(3));
            for actor in gone {
                r.leave(actor).unwrap();
                run(&mut r, 1.);
            }
            assert!(r.is_jailed(3) && r.jail.away.is_empty(), "{gone:?}");
        }
    }
    #[test]
    fn whoever_the_host_lets_out_stays_out_when_the_old_connection_goes() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        r.join(2, "guest1".into()).unwrap();
        run(&mut r, 5.);
        r.quest_command(HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        r.leave(1).unwrap();
        run(&mut r, 1.);
        assert!(!r.is_jailed(2) && r.jail.away.is_empty());
    }
    #[test]
    fn a_host_does_not_inherit_a_sentence() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        r.join(2, "guest1".into()).unwrap();
        r.set_role(2, StageRole::Host).unwrap();
        r.leave(1).unwrap();
        run(&mut r, 0.2);
        assert!(!r.is_jailed(2));
    }
    #[test]
    fn a_connection_left_behind_takes_no_place_among_the_twelve() {
        let mut r = evening(12);
        for actor in 1..=11 {
            jail(&mut r, actor, 600).unwrap();
        }
        run(&mut r, 1.);
        r.join(20, "guest1".into()).unwrap();
        run(&mut r, 5.);
        assert!(r.is_jailed(1) && r.is_jailed(20));
        jail(&mut r, 12, 600).unwrap();
        r.join(21, "guest21".into()).unwrap();
        assert_eq!(refused(jail(&mut r, 21, 600)), "jail_full");
    }
    #[test]
    fn a_namesake_of_a_prisoner_stays_free() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        r.join(2, "guest1".into()).unwrap();
        for seq in 1..=crate::ticks(8.) as u32 {
            r.input(1, Input { seq: seq.into(), ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.is_jailed(1) && !r.is_jailed(2));
    }
    #[test]
    fn a_team_of_prisoners_cannot_start_and_a_reset_forgets_those_away() {
        let mut r = evening(2);
        r.quest_command(HOST, QuestCommand::Assign { actor: 1, team: 1 }).unwrap();
        jail(&mut r, 1, 600).unwrap();
        assert_eq!(refused(r.quest_command(HOST, QuestCommand::Start { team: 1, room: "wardrobe".into() })), "empty_team");
        r.leave(1).unwrap();
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        r.join(1, "guest1".into()).unwrap();
        run(&mut r, 0.3);
        assert!(!r.is_jailed(1) && in_hall(&r, 1));
    }
    #[test]
    fn what_is_not_on_the_list_is_refused() {
        let mut r = evening(2);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.5);
        let no = [
            json!({"action":"sit","seat":0}), json!({"action":"stand"}), json!({"action":"role_primary"}), json!({"action":"role_flight"}),
            json!({"action":"role_broadcast"}), json!({"action":"stamp","button":0}), json!({"action":"property","key":"StarlightCabaret.waterEnter","expected":null,"value":1}),
            json!({"action":"property","key":"StarlightCabaret.nightRide.join","expected":null,"value":1}),
            json!({"action":"board","berth":0}), json!({"action":"disembark"}), json!({"action":"drink_buy","kind":0}), json!({"action":"festive_buy","kind":0}),
            json!({"action":"snow_make"}), json!({"action":"quest_press","button":0}), json!({"action":"role_goto","actor":2}), json!({"action":"role_follow","actor":2}),
            json!({"action":"dj_track","title":"x"}), json!({"action":"hall_lights"}), json!({"action":"snow_fight","level":1}),
            json!({"action":"quest","command":{"do":"party_join","join":true}}), json!({"action":"quest","command":{"do":"karaoke","k":{"op":"ask","song":1}}}),
            json!({"action":"quest","command":{"do":"back"}}), json!({"action":"quest","command":{"do":"reset"}}), json!({"action":"quest","command":{"do":"role_set","what":"flight","on":true}}),
        ];
        for a in no {
            let action: Action = serde_json::from_value(a.clone()).unwrap_or_else(|e| panic!("{a}: {e}"));
            assert_eq!(refused(r.action(1, action)), "jailed", "{a}");
        }
        for a in [
            json!({"action":"costume","preset":1}), json!({"action":"colors","colors":"01"}), json!({"action":"expression","weights":vec![0; 32]}),
            json!({"action":"quest","command":{"do":"ping","ms":40}}), json!({"action":"prop_release"}), json!({"action":"prop_grab","prop":0}),
            json!({"action":"prop_throw","strength":0.5}), json!({"action":"drink_sip","drink":0}),
        ] {
            let action: Action = serde_json::from_value(a.clone()).unwrap();
            if let Err(e) = r.action(1, action) {
                assert_ne!(e.to_string(), "jailed", "{a}");
            }
        }
        assert!(inside(&r, 1));
    }
    #[test]
    fn a_train_ticket_is_no_way_out() {
        let mut r = evening(1);
        let [x, _, z] = r.map.rail_stations[0];
        let at = r.map.point([x - 0.74, 1., z + 0.8]);
        r.physics.bodies[r.players[&1].body].set_translation(at, true);
        run(&mut r, 0.5);
        r.action(1, Action::FestiveBuy { kind: TRAIN_TICKET, physical: true }).unwrap();
        // One in the hand is none in the prison, and one that lies there is no way out either.
        assert_eq!(r.held(1), Some(BAG_TICKET));
        let prop = r.put_out(1, BAG_TICKET);
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 0.3);
        let front = r.physics.bodies[r.players[&1].body].translation() + Vector::new(0., 0.2, 0.9);
        r.physics.bodies[r.props[prop].body].set_translation(front, true);
        r.input(1, Input { seq: 1, yaw: 0., pitch: 0., ..Default::default() }).unwrap();
        run(&mut r, 0.04);
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        let used = r.action(1, Action::FestiveUse { kind: TRAIN_TICKET, mode: Some(FestiveMode::Activate), prop: Some(prop), slot: None });
        assert_eq!(refused(used), "ticket_in_quest");
        r.quest_to_train(1).unwrap();
        run(&mut r, 0.1);
        assert!(inside(&r, 1) && !r.activities.riding(&1), "whatever put them on the train, they are back");
    }
    #[test]
    fn whoever_gets_out_is_put_back() {
        for at in [[9.2, 1., 0.], [-9.2, 1., 0.], [0., 1., 7.6], [0., 1., -5.4], [0., 1., -9.], [0., 7., 0.], [0., -3., 0.], [6.5, 1.6, 0.]] {
            let mut r = evening(1);
            jail(&mut r, 1, 600).unwrap();
            run(&mut r, 0.5);
            let (body, to) = (r.players[&1].body, r.map.point(PRISON_AT) + Vector::from_array(at));
            r.physics.bodies[body].set_translation(to, true);
            run(&mut r, 0.5);
            let now = local(&r, 1);
            assert!(inside(&r, 1) && now.z > -4.2 && now.x < 5.3, "{at:?} -> {now:?}");
        }
    }
    #[test]
    fn walking_at_every_wall_and_the_bars_leads_nowhere() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        let mut seq = 0;
        for yaw in (0..360).step_by(30) {
            for _ in 0..crate::ticks(3.) {
                seq += 1;
                r.input(1, Input { seq, yaw: yaw as f32, direction: [0., 1.], sprint: true, jump: seq % 40 < 5, ..Default::default() }).unwrap();
                r.step();
            }
            let now = local(&r, 1);
            assert!(inside(&r, 1) && now.z > -4.2, "{yaw}: {now:?}");
        }
        assert_eq!(r.players[&1].warp, 1, "held by the walls themselves, never put back");
    }
    #[test]
    fn an_evening_saved_with_a_prisoner_loads_without_them() {
        let mut r = evening(2);
        r.quest_command(HOST, QuestCommand::Score { actor: 1, delta: 5 }).unwrap();
        jail(&mut r, 1, 600).unwrap();
        run(&mut r, 1.);
        let saved = serde_json::to_string(&r.saved()).unwrap();
        assert!(!saved.contains("jail") && saved.contains("guest1"), "{saved}");
        let map = r.map.clone();
        let mut again = Room::restore(serde_json::from_str(&saved).unwrap(), map, 8).unwrap();
        again.join(1, "guest1".into()).unwrap();
        run(&mut again, 0.3);
        assert!(!again.is_jailed(1));
    }
    #[test]
    fn a_host_looks_in_from_the_passage_and_comes_back() {
        let mut r = evening(1);
        jail(&mut r, 1, 600).unwrap();
        let before = r.physics.bodies[r.players[&HOST].body].translation();
        r.quest_command(HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        run(&mut r, 1.);
        assert!(inside(&r, HOST) && local(&r, HOST).z < -4.2, "{:?}", local(&r, HOST));
        assert!(!r.is_jailed(HOST));
        r.quest_command(HOST, QuestCommand::Visit { room: "wardrobe".into() }).unwrap();
        run(&mut r, 0.3);
        assert!(!r.players[&HOST].mine && r.players[&HOST].wing.is_some());
        r.quest_command(HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        r.quest_command(HOST, QuestCommand::Back).unwrap();
        run(&mut r, 0.3);
        assert!((r.physics.bodies[r.players[&HOST].body].translation() - before).length() < 0.3);
    }
    #[test]
    fn everybody_is_told_who_is_inside_and_until_when() {
        let mut r = evening(2);
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("jail")));
        assert_eq!(r.snapshot()["jail"]["inside"], json!({}));
        jail(&mut r, 1, 180).unwrap();
        let s = r.snapshot();
        assert_eq!(s["jail"]["inside"]["1"], json!([r.tick + crate::ticks(180.) as u64, crate::ticks(180.)]));
        let rooms = r.map.quest.as_ref().unwrap().rooms.len();
        let row = |s: &Value, who: i32| s["players"].as_array().unwrap().iter().find(|p| p["actor"] == json!(who)).unwrap()["wing"].clone();
        assert_eq!(row(&s, 1), json!(rooms), "a zone of its own for voices");
        assert_eq!(row(&s, 2), Value::Null);
    }
    #[test]
    fn work_takes_time_off_but_never_below_half() {
        let mut r = evening(2);
        jail(&mut r, 1, 60).unwrap();
        jail(&mut r, 2, 180).unwrap();
        r.jail_cut(15);
        assert!((left(&r, 1) - 45.).abs() < 0.1 && (left(&r, 2) - 165.).abs() < 0.1);
        r.jail_cut(30);
        r.jail_cut(30);
        assert!((left(&r, 1) - 30.).abs() < 0.1, "half of a minute is served: {}", left(&r, 1));
        assert!((left(&r, 2) - 105.).abs() < 0.1);
        run(&mut r, 20.);
        r.leave(1).unwrap();
        r.join(1, "guest1".into()).unwrap();
        r.jail_cut(15);
        assert!((left(&r, 1) - 10.).abs() < 0.1, "coming back does not give new time to take off");
    }
}
