#[cfg(test)]
mod come_back_tests {
    use super::prison_tests::{HOST, evening, jail, run};
    use super::*;

    const DJ: i32 = 102;
    const OPERATOR: i32 = 103;
    fn key(n: u32) -> String {
        format!("{n:032x}")
    }
    /// The room of the prison's tests, everybody with a secret of their own as the adapter gives it: key(actor).
    fn room(guests: i32) -> Room {
        let mut r = evening(guests);
        for (a, p) in r.players.iter_mut() {
            p.back = key(*a as u32);
        }
        r
    }
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - Vector::from_array(r.map.origin)
    }
    fn put(r: &mut Room, actor: i32, x: f32, z: f32) {
        let pos = Vector::from_array(r.map.origin) + Vector::new(x, 1.2, z);
        r.warp(actor, pos, None);
        run(r, 1.);
    }
    fn back(r: &mut Room, actor: i32, name: &str, was: u32) -> bool {
        r.join_back(actor, name.into(), Some(key(9000 + was)), Some(key(was))).unwrap()
    }
    fn named(r: &Room, name: &str) -> usize {
        r.players.values().filter(|p| p.name == name).count()
    }

    #[test]
    fn a_lost_guest_is_the_same_person_again() {
        let mut r = room(3);
        r.quest_command(HOST, QuestCommand::Assign { actor: 1, team: 2 }).unwrap();
        r.action(1, Action::Costume { preset: 7 }).unwrap();
        put(&mut r, 1, 3., 9.);
        let stood = at(&r, 1);
        r.leave_lost(1).unwrap();
        assert_eq!(named(&r, "guest1"), 0);
        run(&mut r, 60.);
        assert!(back(&mut r, 1, "guest1", 1));
        assert_eq!(named(&r, "guest1"), 1);
        run(&mut r, 1.);
        assert!(at(&r, 1).distance(stood) < 0.3, "{:?} {stood:?}", at(&r, 1));
        assert_eq!((r.players[&1].costume, r.quest.teams[&1]), (7, 2));
        // The record is used up: the old secret opens nothing a second time.
        r.leave(1).unwrap();
        assert!(!back(&mut r, 1, "guest1", 1));
    }
    #[test]
    fn the_name_alone_brings_neither_role_nor_place() {
        let mut r = room(1);
        put(&mut r, HOST, 3., 9.);
        let stood = at(&r, HOST);
        r.leave_lost(HOST).unwrap();
        for (n, was) in [None, Some(String::new()), Some(key(4)), Some(key(HOST as u32)[..20].to_string())].into_iter().enumerate() {
            let me = 40 + n as i32;
            assert!(!r.join_back(me, "staff101".into(), Some(key(77)), was).unwrap());
            assert_eq!(r.players[&me].role.kind, StageRole::Guest);
            assert!(at(&r, me).distance(stood) > 1.);
            r.leave(me).unwrap();
        }
        // Another name with the right secret: not the same person. The right one still finds everything.
        assert!(!back(&mut r, 50, "somebody", HOST as u32));
        assert_eq!(r.players[&50].role.kind, StageRole::Guest);
        assert!(back(&mut r, 51, "staff101", HOST as u32));
        assert_eq!(r.players[&51].role.kind, StageRole::Host);
    }
    #[test]
    fn who_goes_or_is_sent_away_has_no_record() {
        let mut r = room(2);
        r.leave(1).unwrap();
        assert!(!back(&mut r, 1, "guest1", 1));
        r.players.get_mut(&2).unwrap().removed = true;
        r.leave_lost(2).unwrap();
        assert!(r.lost.is_empty());
        // Nor somebody whose game was never given a secret (an older mod).
        r.players.get_mut(&HOST).unwrap().back.clear();
        r.leave_lost(HOST).unwrap();
        assert!(r.lost.is_empty() && !r.join_back(HOST, "staff101".into(), None, Some(String::new())).unwrap());
    }
    #[test]
    fn never_two_bodies() {
        let mut r = room(2);
        put(&mut r, 1, 3., 9.);
        let stood = at(&r, 1);
        assert!(back(&mut r, 60, "guest1", 1), "the old one is still here");
        assert_eq!((named(&r, "guest1"), r.players.contains_key(&1)), (1, false));
        run(&mut r, 1.);
        assert!(at(&r, 60).distance(stood) < 0.3);
    }
    #[test]
    fn a_place_that_is_taken_or_too_long_ago_is_the_arrivals() {
        let mut r = room(2);
        put(&mut r, 1, 3., 9.);
        let stood = at(&r, 1);
        r.leave_lost(1).unwrap();
        put(&mut r, 2, 3.2, 9.);
        assert!(back(&mut r, 1, "guest1", 1));
        run(&mut r, 1.);
        assert!(at(&r, 1).distance(stood) > 2. && at(&r, 2).distance(stood) < 0.6, "nobody is pushed");
        put(&mut r, HOST, -3., 9.);
        let stood = at(&r, HOST);
        r.leave_lost(HOST).unwrap();
        r.tick += crate::ticks(200.) as u64;
        assert!(back(&mut r, HOST, "staff101", HOST as u32));
        assert!(at(&r, HOST).distance(stood) > 1. && r.players[&HOST].role.kind == StageRole::Host, "the role is kept longer");
        r.players.get_mut(&HOST).unwrap().back = key(5);
        r.leave_lost(HOST).unwrap();
        r.tick += crate::ticks(601.) as u64;
        assert!(!back(&mut r, HOST, "staff101", 5) && r.players[&HOST].role.kind == StageRole::Guest);
    }
    #[test]
    fn beside_a_friend_is_still_ones_place() {
        let mut r = room(2);
        put(&mut r, 1, 3., 9.);
        let stood = at(&r, 1);
        put(&mut r, 2, 3.5, 9.);
        r.leave_lost(1).unwrap();
        assert!(back(&mut r, 1, "guest1", 1));
        run(&mut r, 1.);
        assert!(at(&r, 1).distance(stood) < 0.2 && at(&r, 2).distance(stood) < 0.7, "{:?} {:?}", at(&r, 1), at(&r, 2));
    }
    #[test]
    fn a_chair_is_theirs_unless_somebody_sits_there() {
        let mut r = room(2);
        let seat = r.map.point(r.map.seats[4].position) + Vector::Y * 0.6;
        r.warp(1, seat + Vector::new(0.9, 0., 0.), None);
        r.action(1, Action::Sit { seat: 4 }).unwrap();
        r.leave_lost(1).unwrap();
        assert_eq!(r.seats[4], 0);
        assert!(back(&mut r, 1, "guest1", 1));
        assert_eq!((r.seats[4], r.players[&1].seat), (1, Some(4)));
        r.players.get_mut(&1).unwrap().back = key(1);
        r.leave_lost(1).unwrap();
        r.warp(2, seat + Vector::new(0.9, 0., 0.), None);
        r.action(2, Action::Sit { seat: 4 }).unwrap();
        assert!(back(&mut r, 1, "guest1", 1));
        assert_eq!((r.seats[4], r.players[&1].seat), (2, None));
    }
    #[test]
    fn the_staff_go_on_with_what_they_did() {
        let mut r = room(1);
        r.role_primary(DJ).unwrap();
        put(&mut r, OPERATOR, 2., 6.);
        r.role_flight(OPERATOR).unwrap();
        r.role_primary(OPERATOR).unwrap();
        r.role_broadcast(OPERATOR).unwrap();
        r.leave_lost(DJ).unwrap();
        r.leave_lost(OPERATOR).unwrap();
        assert_eq!(r.broadcast, 0);
        assert!(back(&mut r, DJ, "staff102", DJ as u32) && back(&mut r, OPERATOR, "staff103", OPERATOR as u32));
        assert!(r.players[&DJ].role.at_desk && r.players[&DJ].role.kind == StageRole::Dj);
        let o = &r.players[&OPERATOR].role;
        assert!(o.flying && o.hidden && o.kind == StageRole::Operator && r.broadcast == OPERATOR);
        // The desk was taken meanwhile: a DJ all the same, beside it.
        r.players.get_mut(&DJ).unwrap().back = key(DJ as u32);
        r.leave_lost(DJ).unwrap();
        r.set_role(1, StageRole::Dj).unwrap();
        r.role_primary(1).unwrap();
        assert!(back(&mut r, DJ, "staff102", DJ as u32));
        assert!(!r.players[&DJ].role.at_desk && r.players[&DJ].role.kind == StageRole::Dj && r.players[&1].role.at_desk);
    }
    fn quest(r: &mut Room, id: &str, team: &[i32]) -> usize {
        for a in team {
            r.quest_command(HOST, QuestCommand::Assign { actor: *a, team: 1 }).unwrap();
        }
        r.quest_command(HOST, QuestCommand::Start { team: 1, room: id.into() }).unwrap();
        run(r, 1.);
        r.map.quest.as_ref().unwrap().rooms.iter().position(|d| d.id == id).unwrap()
    }
    fn some_room(r: &Room) -> String {
        r.map.quest.as_ref().unwrap().rooms.iter().find(|d| matches!(d.puzzle, PuzzleDef::Wardrobe { .. } | PuzzleDef::Sequence { .. })).unwrap().id.clone()
    }
    #[test]
    fn back_among_the_team_in_the_quest_room() {
        let mut r = room(2);
        let id = some_room(&r);
        let index = quest(&mut r, &id, &[1, 2]);
        let stood = at(&r, 1);
        r.leave_lost(1).unwrap();
        run(&mut r, 60.);
        assert!(r.quest.runs[index].as_ref().unwrap().ended.is_none());
        // Even under another number.
        assert!(back(&mut r, 70, "guest1", 1));
        run(&mut r, 0.5);
        assert_eq!(r.players[&70].wing, Some(index));
        assert!(r.quest.runs[index].as_ref().unwrap().slots.contains(&70) && at(&r, 70).distance(stood) < 0.4);
    }
    #[test]
    fn a_room_waits_a_moment_for_the_only_one_in_it() {
        let mut r = room(1);
        let id = some_room(&r);
        let index = quest(&mut r, &id, &[1]);
        r.leave_lost(1).unwrap();
        run(&mut r, 60.);
        assert!(r.quest.runs[index].as_ref().is_some_and(|x| x.ended.is_none()));
        assert!(back(&mut r, 1, "guest1", 1));
        run(&mut r, 1.);
        assert_eq!(r.players[&1].wing, Some(index));
        r.players.get_mut(&1).unwrap().back = key(1);
        r.leave_lost(1).unwrap();
        run(&mut r, 76.);
        assert!(r.quest.runs[index].as_ref().is_none_or(|x| x.ended.is_some()), "it does not wait for ever");
        // Too late for the room: the hall.
        assert!(back(&mut r, 1, "guest1", 1));
        run(&mut r, 1.);
        assert_eq!(r.players[&1].wing, None);
        // Who goes themselves is not waited for.
        run(&mut r, 20.);
        let index = quest(&mut r, &id, &[1]);
        r.leave(1).unwrap();
        run(&mut r, 1.);
        assert!(r.quest.runs[index].as_ref().is_none_or(|x| x.ended.is_some()));
    }
    #[test]
    fn a_prisoner_serves_on_and_a_lost_connection_is_no_way_out() {
        let mut r = room(2);
        put(&mut r, 1, 3., 9.);
        let stood = at(&r, 1);
        jail(&mut r, 1, 180).unwrap();
        run(&mut r, 30.);
        let left = r.jail.inside[&1].until - r.tick;
        r.leave_lost(1).unwrap();
        run(&mut r, 60.);
        assert!(back(&mut r, 1, "guest1", 1));
        assert!(r.is_jailed(1) && r.players[&1].mine && r.jail.inside[&1].until - r.tick == left);
        run(&mut r, 1.);
        assert!(at(&r, 1).distance(stood) > 3.);
    }
    #[test]
    fn a_fugitive_who_is_lost_counts_as_caught() {
        let mut r = super::prison_escape_tests::out(3, &[1], 180);
        r.players.get_mut(&1).unwrap().back = key(1);
        assert!(r.jail.escape.runs(1) && !r.players[&1].mine);
        r.leave_lost(1).unwrap();
        run(&mut r, 5.);
        assert!(back(&mut r, 1, "guest1", 1));
        run(&mut r, 0.5);
        assert!(r.is_jailed(1) && r.players[&1].mine && !r.jail.escape.runs(1), "back inside with what was left of it");
    }
    #[test]
    fn after_a_restart_everybody_is_who_they_were() {
        let mut r = room(3);
        put(&mut r, HOST, 3., 9.);
        put(&mut r, 2, -3., 9.);
        jail(&mut r, 1, 180).unwrap();
        run(&mut r, 20.);
        r.leave_lost(2).unwrap();
        run(&mut r, 5.);
        let (left, stood) = (r.jail.inside[&1].until - r.tick, at(&r, HOST));
        let text = serde_json::to_string(&r.lost_saved()).unwrap();
        let mut n = Room::restore(serde_json::from_value(serde_json::to_value(r.saved()).unwrap()).unwrap(), r.map.clone(), 8).unwrap();
        n.lost_load(serde_json::from_str(&text).unwrap());
        n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
        run(&mut n, 10.);
        assert!(back(&mut n, 1, "staff101", HOST as u32) && back(&mut n, 2, "guest1", 1) && back(&mut n, 3, "guest2", 2));
        assert_eq!(n.players[&1].role.kind, StageRole::Host);
        run(&mut n, 1.);
        assert!(at(&n, 1).distance(stood) < 0.3);
        assert!(n.is_jailed(2) && (n.jail.inside[&2].until - n.tick) as i64 - left as i64 <= 0 && (n.jail.inside[&2].until - n.tick) + crate::ticks(3.) as u64 > left);
        assert!(!n.is_jailed(3) && at(&n, 3).distance(Vector::new(-3., at(&n, 3).y, 9.)) < 0.3);
        assert!(!back(&mut n, 9, "staff102", 4), "somebody else's secret");
        // Broken records are passed over, not believed.
        let mut bad = r.lost_saved();
        bad[0].place = Some([f32::NAN, 0., 0.]);
        bad[1].seat = Some(100000);
        bad[2].back = "x".into();
        let whole = bad.len();
        n.lost_load(bad);
        assert_eq!(n.lost.len(), whole - 3);
    }
    fn restarted(r: &Room, epoch: u64) -> Room {
        let mut n = Room::restore(serde_json::from_value(serde_json::to_value(r.saved()).unwrap()).unwrap(), r.map.clone(), epoch).unwrap();
        n.lost_load(serde_json::from_value(serde_json::to_value(r.lost_saved()).unwrap()).unwrap());
        n.jail_load(serde_json::from_value(serde_json::to_value(r.jail_saved()).unwrap()).unwrap());
        n
    }
    /// RED's half hour: away for twelve minutes, the server restarted in the middle, back by the menu without any secret.
    #[test]
    fn half_an_hour_is_not_lost_by_being_away_nor_by_a_restart() {
        let mut r = room(3);
        jail(&mut r, 1, 1800).unwrap();
        jail(&mut r, 2, 1800).unwrap();
        run(&mut r, 20.);
        let left = r.jail.inside[&1].until - r.tick;
        let near = |n: &Room, who: i32| (n.jail.inside[&who].until - n.tick).abs_diff(left) <= crate::ticks(1.) as u64;
        r.leave_lost(1).unwrap();
        // The other one goes by the menu: the same.
        r.leave(2).unwrap();
        r.tick += crate::ticks(6. * 60.) as u64;
        run(&mut r, 1.);
        let mut n = restarted(&r, 8);
        n.tick += crate::ticks(6. * 60.) as u64;
        run(&mut n, 1.);
        // And once more, before anybody is back.
        let mut n = restarted(&n, 9);
        n.join(1, "guest1".into()).unwrap();
        assert!(!n.join_back(2, "guest2".into(), Some(key(70)), None).unwrap());
        assert!(n.is_jailed(1) && n.players[&1].mine && near(&n, 1) && n.is_jailed(2) && near(&n, 2));
        n.join(3, "guest3".into()).unwrap();
        assert!(!n.is_jailed(3));
        // Whoever is inside when the server goes down is inside afterwards, and the time without a server does not count.
        let mut m = restarted(&n, 10);
        m.join(5, "guest1".into()).unwrap();
        assert!(m.is_jailed(5) && near(&m, 5) && m.jail.away.len() == 1);
    }
    #[test]
    fn a_sentence_does_not_wait_for_the_next_evening_nor_outlast_a_reset() {
        let mut r = room(2);
        jail(&mut r, 1, 1800).unwrap();
        r.leave_lost(1).unwrap();
        let mut old = r.jail_saved();
        old.at -= JAIL_KEPT + 60;
        let mut n = room(0);
        n.jail_load(old);
        assert!(n.jail.away.is_empty());
        // Nonsense in the file is passed over.
        let mut bad = r.jail_saved();
        bad.who.get_mut("guest1").unwrap().until = u64::MAX;
        n.jail_load(bad);
        assert!(n.jail.away.is_empty());
        r.quest_command(HOST, QuestCommand::Reset).unwrap();
        assert!(r.jail_saved().is_empty());
    }
    #[test]
    fn a_song_asked_for_is_still_asked_for() {
        let mut r = room(2);
        r.karaoke.asks.push(KaraokeAsk { actor: 1, name: "guest1".into(), song: 77, admitted: true });
        assert_eq!(r.lost_record(1).unwrap().song, Some((77, true)));
        r.leave_lost(1).unwrap();
        assert!(r.karaoke.asks.is_empty());
        // (A song that is no longer on the list is not asked for again.)
        assert!(back(&mut r, 1, "guest1", 1) && r.karaoke.asks.is_empty());
    }
    #[test]
    fn the_secret_is_in_no_snapshot() {
        let mut r = room(2);
        r.leave_lost(1).unwrap();
        let text = r.snapshot().to_string();
        for n in [1, 2, HOST as u32] {
            assert!(!text.contains(&key(n)));
        }
    }
}
