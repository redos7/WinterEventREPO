//! The host adds time to a running quest room (quest_time.rs): only the host, only a room being played, fixed steps, ten
//! minutes a run at most; a press sent twice adds once, repeated presses add up; a press at the last moment saves the
//! room or is refused; older clients' countdown; points and records; the rooms with clocks of their own.
use super::*;

const HOST: i32 = 9;

fn started(id: &str, guests: i32, level: Difficulty) -> (Room, usize) {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("time".into(), map, 11).unwrap();
    r.open = true;
    for a in 1..=guests {
        r.join(a, format!("guest{a}")).unwrap();
    }
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    // Not in the server's first minutes: `started` for the oldest clients never goes below tick 0.
    r.tick += crate::ticks(120.);
    steps(&mut r, 1.);
    r.quest_command(HOST, QuestCommand::Difficulty { level }).unwrap();
    for actor in 1..=guests {
        r.quest_command(HOST, QuestCommand::Assign { actor, team: 1 }).unwrap();
    }
    r.quest_command(HOST, QuestCommand::Start { team: 1, room: id.into() }).unwrap();
    let index = r.map.quest.as_ref().unwrap().rooms.iter().position(|d| d.id == id).unwrap();
    (r, index)
}
fn steps(r: &mut Room, seconds: f64) {
    for _ in 0..crate::ticks(seconds) {
        r.step();
    }
}
fn send(r: &mut Room, actor: i32, v: Value) -> std::result::Result<(), String> {
    r.action(actor, Action::Quest { command: serde_json::from_value(v).unwrap() }).map_err(|e| e.to_string())
}
fn add(r: &mut Room, id: &str, seconds: u32, press: u32) -> std::result::Result<(), String> {
    send(r, HOST, json!({"do":"time","room":id,"seconds":seconds,"press":press}))
}
fn row(r: &Room, index: usize) -> Value {
    r.quest_snapshot()["rooms"][index].clone()
}
fn num(v: &Value, key: &str) -> i64 {
    v[key].as_i64().unwrap_or_else(|| panic!("{key} in {v}"))
}
/// Only the clock moves on: the room is not judged until the next step.
fn pass(r: &mut Room, seconds: f64) {
    r.tick += crate::ticks(seconds);
}
/// Judge the room now, with `left` whole seconds still on its clock.
fn until_left(r: &mut Room, index: usize, left: i64) {
    let now = num(&row(r, index), "remaining");
    pass(r, (now - left) as f64);
    assert_eq!(num(&row(r, index), "remaining"), left);
}

#[test]
fn each_step_moves_the_clock_at_once_and_the_room_ends_at_the_new_time() {
    for (press, seconds) in [30u32, 60, 180].into_iter().enumerate() {
        let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("quest_time")));
        let before = row(&r, i);
        assert_eq!(num(&before, "added"), 0);
        let revision = r.revision;
        add(&mut r, "telegraph", seconds, press as u32).unwrap();
        assert!(r.revision > revision, "everybody is told now, not with the next change");
        let after = row(&r, i);
        assert_eq!(num(&after, "remaining"), num(&before, "remaining") + seconds as i64);
        assert_eq!(num(&after, "limit"), num(&before, "limit") + seconds as i64);
        assert_eq!((num(&after, "added"), &after["begun"]), (seconds as i64, &before["begun"]));
        // Past the old end it is still played; it ends at the new one.
        pass(&mut r, num(&before, "remaining") as f64 + 2.);
        r.step();
        assert!(row(&r, i)["finale"].is_null(), "the old end is not the end any more");
        until_left(&mut r, i, 1);
        r.step();
        assert!(row(&r, i)["finale"].is_null());
        pass(&mut r, 1.);
        r.step();
        assert_eq!(row(&r, i)["finale"]["outcome"], "timeout");
    }
}
#[test]
fn only_the_host_only_a_running_room_only_the_fixed_steps() {
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    let command = json!({"do":"time","room":"telegraph","seconds":60,"press":1});
    assert_eq!(send(&mut r, 1, command.clone()).unwrap_err(), "host_required", "not a guest of the team itself");
    r.set_role(2, StageRole::Operator).unwrap();
    assert_eq!(send(&mut r, 2, command).unwrap_err(), "host_required", "nor the operator");
    for seconds in [0, 1, 29, 59, 61, 90, 600, u32::MAX] {
        assert_eq!(add(&mut r, "telegraph", seconds, 2).unwrap_err(), "invalid_time");
    }
    assert!(serde_json::from_value::<QuestCommand>(json!({"do":"time","room":"telegraph","seconds":-60,"press":1})).is_err());
    assert_eq!(add(&mut r, "chest", 60, 3).unwrap_err(), "room_idle");
    assert_eq!(add(&mut r, "attic", 60, 4).unwrap_err(), "unknown_room");
    assert_eq!(num(&row(&r, i), "added"), 0, "nothing of it moved the clock");
}
#[test]
fn a_press_counts_once_and_repeated_presses_add_up_to_ten_minutes() {
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    for _ in 0..3 {
        add(&mut r, "telegraph", 60, 7).unwrap();
    }
    assert_eq!(num(&row(&r, i), "added"), 60, "one press, sent three times");
    add(&mut r, "telegraph", 60, 8).unwrap();
    add(&mut r, "telegraph", 30, 9).unwrap();
    assert_eq!(num(&row(&r, i), "added"), 150, "two more presses");
    add(&mut r, "telegraph", 180, 10).unwrap();
    add(&mut r, "telegraph", 180, 11).unwrap();
    assert_eq!(num(&row(&r, i), "added"), 510);
    assert_eq!(add(&mut r, "telegraph", 180, 12).unwrap_err(), "time_most", "not a part of it either");
    assert_eq!(num(&row(&r, i), "added"), 510);
    add(&mut r, "telegraph", 60, 13).unwrap();
    add(&mut r, "telegraph", 30, 14).unwrap();
    assert_eq!(num(&row(&r, i), "added"), 600);
    assert_eq!(add(&mut r, "telegraph", 30, 15).unwrap_err(), "time_most");
    // Another host's press of the same number is another press; a run started later has its own ten minutes.
    r.quest_command(HOST, QuestCommand::Skip { room: "telegraph".into() }).unwrap();
    r.quest_command(HOST, QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
    assert_eq!(num(&row(&r, i), "added"), 0);
    add(&mut r, "telegraph", 30, 16).unwrap();
    r.set_role(HOST, StageRole::Guest).unwrap();
    r.join(10, "Boris".into()).unwrap();
    r.set_role(10, StageRole::Host).unwrap();
    send(&mut r, 10, json!({"do":"time","room":"telegraph","seconds":30,"press":16})).unwrap();
    assert_eq!(num(&row(&r, i), "added"), 60);
}
#[test]
fn a_press_at_the_last_moment_saves_the_room_or_is_refused() {
    // The last tick before the end: saved.
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    until_left(&mut r, i, 1);
    while num(&row(&r, i), "remaining") == 1 {
        r.tick += 1;
    }
    r.tick -= 1;
    add(&mut r, "telegraph", 30, 1).unwrap();
    steps(&mut r, 1.);
    assert!(row(&r, i)["finale"].is_null(), "saved: it goes on");
    assert!((29..=30).contains(&num(&row(&r, i), "remaining")));
    // The first tick after it: refused, and the room stays over.
    until_left(&mut r, i, 0);
    r.step();
    assert_eq!(row(&r, i)["finale"]["outcome"], "timeout");
    let results = r.quest.results.len();
    for (press, seconds) in [(2, 30), (3, 60), (4, 180)] {
        assert_eq!(add(&mut r, "telegraph", seconds, press).unwrap_err(), "room_ended");
    }
    // The press that did count, repeated now, is no refusal and changes nothing.
    add(&mut r, "telegraph", 30, 1).unwrap();
    assert_eq!((num(&row(&r, i), "added"), num(&row(&r, i), "remaining")), (30, 0));
    steps(&mut r, 3.);
    assert_eq!(num(&row(&r, i), "team"), 0, "the team is back in the hall");
    assert_eq!(r.quest.results.len(), results, "one result");
    assert_eq!(add(&mut r, "telegraph", 30, 5).unwrap_err(), "room_idle");
}
#[test]
fn fines_that_already_took_more_than_the_press_gives_refuse_it() {
    let (mut r, i) = started("telegraph", 2, Difficulty::Hard);
    until_left(&mut r, i, 5);
    r.quest.runs[i].as_mut().unwrap().penalty += 40;
    assert_eq!(add(&mut r, "telegraph", 30, 1).unwrap_err(), "room_ended", "it would not have saved the room");
    add(&mut r, "telegraph", 60, 2).unwrap();
    r.step();
    assert!(row(&r, i)["finale"].is_null(), "a minute does");
    assert_eq!(num(&row(&r, i), "remaining"), 25);
}
#[test]
fn a_press_meant_for_the_run_before_never_reaches_the_next_team() {
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    let old = num(&row(&r, i), "begun");
    send(&mut r, HOST, json!({"do":"time","room":"telegraph","seconds":30,"press":1,"begun":old})).unwrap();
    r.quest_command(HOST, QuestCommand::Skip { room: "telegraph".into() }).unwrap();
    r.step();
    r.quest_command(HOST, QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
    assert_eq!(send(&mut r, HOST, json!({"do":"time","room":"telegraph","seconds":30,"press":2,"begun":old})).unwrap_err(), "room_ended");
    assert_eq!(num(&row(&r, i), "added"), 0);
}
#[test]
fn older_clients_count_down_right_after_time_was_added() {
    for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
        for id in ["telegraph", "mailrush", "scales", "safe", "voyage", "photolab", "loom"] {
            let (mut r, i) = started(id, 2, level);
            pass(&mut r, 100.);
            r.quest.runs[i].as_mut().unwrap().penalty = 10;
            add(&mut r, id, 60, 1).unwrap();
            for wait in [0., 20., 100.] {
                pass(&mut r, wait);
                let v = row(&r, i);
                // With levels (2.25 on): the run's limit from its real start, less the fines.
                let left = num(&v, "limit") - (r.tick as i64 - num(&v, "begun")) / TICK_HZ as i64 - num(&v, "penalty");
                assert_eq!(left.max(0), num(&v, "remaining"), "{id} {level:?}");
                // Before levels: the authored limit from `started`; more than that is shown as that.
                let authored = r.map.quest.as_ref().unwrap().rooms[i].limit as i64;
                let gone = (r.tick as i64 - num(&v, "started")).max(0) / TICK_HZ as i64;
                assert!(((authored - gone).max(0) - num(&v, "remaining").min(authored)).abs() <= 1, "{id} {level:?}: {} and {}", authored - gone, v["remaining"]);
            }
        }
    }
}
#[test]
fn added_time_earns_no_points_and_records_keep_the_time_played() {
    // The same solve at the same moment, with and without added time, pays the same — at every level and stage.
    for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
        for share in [0.2, 0.5, 0.9] {
            let mut paid = Vec::new();
            for extra in [false, true] {
                let (mut r, i) = started("telegraph", 2, level);
                let at = num(&row(&r, i), "limit") as f64 * share;
                if extra {
                    for press in 0..3 {
                        add(&mut r, "telegraph", 180, press).unwrap();
                    }
                }
                pass(&mut r, at);
                r.quest_finish(i, Outcome::Solved);
                let end = row(&r, i)["finale"].clone();
                paid.push((end["points"].clone(), end["speed"].clone(), end["seconds"].clone(), r.quest.scores[&1].points));
            }
            assert_eq!(paid[0], paid[1], "{level:?} at {share}");
        }
    }
    // Solved past the level's own limit: what a solve pays at the least for its time, and the seconds really taken.
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    let own = num(&row(&r, i), "limit");
    add(&mut r, "telegraph", 180, 1).unwrap();
    pass(&mut r, own as f64 + 40.);
    r.quest_finish(i, Outcome::Solved);
    let quest = r.quest_snapshot();
    let end = &quest["rooms"][i]["finale"];
    assert_eq!((num(end, "speed"), num(end, "seconds")), (0, own + 40));
    assert_eq!(num(&quest["records"]["telegraph"], "seconds"), own + 40);
    let last = quest["results"].as_array().unwrap().last().unwrap().clone();
    assert_eq!((num(&last, "seconds"), num(&last, "added")), (own + 40, 180), "the result says time was added");
    // A quicker solve without it takes the record.
    steps(&mut r, 4.);
    r.quest_command(HOST, QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
    pass(&mut r, 100.);
    r.quest_finish(i, Outcome::Solved);
    assert_eq!(num(&r.quest_snapshot()["records"]["telegraph"], "seconds"), 100);
}
#[test]
fn rooms_with_a_clock_of_their_own_go_on_to_the_new_end_with_their_puzzle_unmoved() {
    // The mail's station clock and orders, the scales' stage, the relay's window, the safe, the snowman, curling, the loom:
    // the same state right before and after the press; still played after the old end; over at the new one.
    for id in ["mailrush", "scales", "safe", "photolab", "snowman", "curling", "loom", "belfry", "boiler", "floor"] {
        let (mut r, i) = started(id, 3, Difficulty::Normal);
        steps(&mut r, 2.);
        let before = row(&r, i);
        add(&mut r, id, 60, 1).unwrap();
        let after = row(&r, i);
        assert_eq!(before["state"], after["state"], "{id}: the puzzle itself does not move");
        assert_eq!(before["hint"], after["hint"], "{id}");
        pass(&mut r, num(&before, "remaining") as f64 + 5.);
        steps(&mut r, 1.);
        let late = row(&r, i);
        assert!(num(&late, "team") == 1 && late["finale"].is_null(), "{id} is played on after its old end: {late}");
        assert_eq!(late["begun"], before["begun"]);
        until_left(&mut r, i, 0);
        r.step();
        assert_eq!(row(&r, i)["finale"]["outcome"], "timeout", "{id} ends at the new time");
    }
}
#[test]
fn a_curling_rival_who_comes_after_the_press_keeps_the_added_time() {
    let (mut r, i) = started("curling", 2, Difficulty::Normal);
    for actor in 3..=4 {
        r.join(actor, format!("guest{actor}")).unwrap();
        r.quest_command(HOST, QuestCommand::Assign { actor, team: 2 }).unwrap();
    }
    add(&mut r, "curling", 60, 1).unwrap();
    let own = num(&row(&r, i), "limit") - 60;
    r.quest_command(HOST, QuestCommand::Start { team: 2, room: "curling".into() }).unwrap();
    let v = row(&r, i);
    assert_eq!(num(&v, "added"), 60);
    assert!(num(&v, "limit") >= own + 60, "the match's own time and the minute: {v}");
}
#[test]
fn on_the_night_run_the_train_waits_at_the_platform_for_the_added_time() {
    let mut home = Vec::new();
    for extra in [0u32, 60] {
        let (mut r, i) = started("voyage", 2, Difficulty::Normal);
        if extra != 0 {
            add(&mut r, "voyage", extra, 1).unwrap();
        }
        let begun = r.tick;
        let map = r.map.clone();
        let track = crate::activities::Track::new(&map);
        let (mut away, mut back) = (false, None);
        while row(&r, i)["finale"].is_null() && num(&row(&r, i), "team") == 1 && r.tick < begun + crate::ticks(400.) {
            r.step();
            let at_home = r.activities.speed < 0.05 && track.delta(r.activities.progress, 0.).abs() < 0.3;
            away |= !at_home;
            if away && at_home && back.is_none() {
                back = Some((r.tick - begun) / TICK_HZ as u64);
            }
        }
        let v = row(&r, i);
        assert_eq!(v["finale"]["outcome"], "timeout", "{v}");
        let (ended, back) = (num(&v["finale"], "seconds") as u64, back.expect("the train came home"));
        eprintln!("night run +{extra}: home at {back} s, over at {ended} s");
        if extra == 0 {
            assert!(ended <= back + 1, "without added time the train's return is the end, as ever");
        } else {
            assert_eq!(ended, 240 + extra as u64, "over when the clock says so");
            assert!(ended > back);
            assert_eq!(v["state"]["passed"].as_u64().unwrap() as usize, v["state"]["code"].as_array().unwrap().len(), "every sign has been passed");
            assert!((1..=2).all(|a| r.activities.berths.contains(&a)), "the team stayed in its seats");
        }
        home.push(back);
    }
    assert_eq!(home[0], home[1], "the train itself runs as it did");
}
#[test]
fn on_the_night_run_the_lock_is_opened_at_the_platform_in_added_time() {
    let (mut r, i) = started("voyage", 1, Difficulty::Normal);
    add(&mut r, "voyage", 180, 1).unwrap();
    for _ in 0..crate::ticks(235.) {
        r.step();
    }
    let v = row(&r, i);
    assert!(v["finale"].is_null() && r.activities.speed < 0.05, "standing at home, still played: {v}");
    let code: Vec<usize> = v["state"]["code"].as_array().unwrap().iter().map(|c| c.as_u64().unwrap() as usize).collect();
    for sign in code {
        r.action(1, serde_json::from_value(json!({"action":"quest_press","button":sign})).unwrap()).unwrap();
        r.step();
    }
    assert_eq!(row(&r, i)["finale"]["outcome"], "solved");
}
#[test]
fn a_checkpoint_after_added_time_reads_as_before() {
    let (mut r, i) = started("telegraph", 2, Difficulty::Normal);
    add(&mut r, "telegraph", 60, 1).unwrap();
    r.quest_finish(i, Outcome::Solved);
    let saved = serde_json::to_value(r.saved()).unwrap().to_string();
    assert!(!saved.contains("\"added\"") && !saved.contains("time_presses"), "an older world denies unknown fields");
}
