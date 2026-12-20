// Play the shipped Aurora Loom through the public room commands and clock.
// The only information used to catch a mark is what a guest can see.
use red_native_world::{
    ticks,
    world::{Action, Difficulty, Input, Map, QuestCommand, Room, StageRole},
};
use serde_json::{Value, json};
use std::sync::Arc;

fn host(r: &mut Room, command: QuestCommand) {
    r.action(9, Action::Quest { command }).unwrap();
}
fn begin(n: i32, level: Difficulty) -> Room {
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let mut r = Room::new("loom".into(), Arc::new(map), 7).unwrap();
    r.open = true;
    for a in 1..=n {
        r.join(a, format!("guest{a}")).unwrap();
    }
    r.join(9, "host".into()).unwrap();
    r.set_role(9, StageRole::Host).unwrap();
    until(&mut r, ticks(2.));
    host(&mut r, QuestCommand::Difficulty { level });
    for actor in 1..=n {
        host(&mut r, QuestCommand::Assign { actor, team: 1 });
    }
    host(
        &mut r,
        QuestCommand::Start {
            team: 1,
            room: "loom".into(),
        },
    );
    r
}
fn run(r: &Room) -> Value {
    r.snapshot()["quest"]["rooms"]
        .as_array()
        .unwrap()
        .iter()
        .find(|room| room["id"] == "loom")
        .unwrap()
        .clone()
}
fn state(r: &Room) -> Value {
    run(r)["state"].clone()
}
fn target(s: &Value) -> u64 {
    let center = s["center"].as_f64().unwrap();
    let fraction = if s["reverse"] == true { 1. - center } else { center };
    s["start"].as_u64().unwrap() + (s["duration"].as_f64().unwrap() * fraction).round() as u64
}
fn until(r: &mut Room, tick: u64) {
    assert!(tick >= r.tick);
    while r.tick < tick {
        r.step();
    }
}
fn packet(run: &Value, button: usize) -> Action {
    serde_json::from_value(json!({
        "action": "quest_press", "button": button,
        "begun": run["begun"], "attempt": run["state"]["attempt"],
    })).unwrap()
}
fn press(r: &mut Room, actor: i32, button: usize) -> Result<(), String> {
    r.action(actor, packet(&run(r), button))
}
fn catch(r: &mut Room, s: &Value, offset: u64) {
    until(r, target(s) + offset);
    for station in s["active"].as_array().unwrap() {
        let i = station.as_u64().unwrap() as usize;
        press(r, s["owners"][i].as_i64().unwrap() as i32, i).unwrap();
    }
    r.step();
}

#[test]
fn a_delayed_press_cannot_fine_or_solve_the_retry_or_trigger_the_hunt() {
    let mut r = begin(1, Difficulty::Hard);
    let first = run(&r);
    let delayed = packet(&first, 0);
    let s = &first["state"];
    until(&mut r, target(s) + s["window"].as_u64().unwrap() + s["grace"].as_u64().unwrap() + 1);
    let retry = run(&r);
    assert_eq!(retry["mistakes"], 1);
    assert_eq!(retry["penalty"], 10);
    assert_eq!(retry["state"]["attempt"], 2);
    until(&mut r, retry["state"]["start"].as_u64().unwrap() + 1);
    assert_eq!(r.action(1, delayed.clone()).unwrap_err(), "stale_sweep");
    assert_eq!(run(&r)["penalty"], 10);

    until(&mut r, target(&retry["state"]));
    let before = run(&r);
    let mut other_run = retry.clone();
    other_run["begun"] = json!(0);
    let plain: Action = serde_json::from_value(json!({"action":"quest_press","button":0})).unwrap();
    for stale in [delayed, packet(&other_run, 0), plain.clone()] {
        assert_eq!(r.action(1, stale).unwrap_err(), "stale_sweep");
        assert_eq!(run(&r), before);
    }
    r.action(1, packet(&retry, 0)).unwrap();
    assert_eq!(state(&r)["round"], 1);
    let queued = packet(&run(&r), 0);
    host(&mut r, QuestCommand::Home { actor: 1 });
    assert_eq!(r.action(1, queued).unwrap_err(), "stale_sweep");
    assert_eq!(r.action(1, plain).unwrap_err(), "not_in_room");
}

#[test]
fn one_to_four_shuttles_finish_and_pay_once_at_all_levels() {
    for (level, rounds, window, points) in [
        (Difficulty::Easy, 6, 25, 6),
        (Difficulty::Normal, 8, 20, 10),
        (Difficulty::Hard, 12, 15, 15),
    ] {
        for n in 1..=4usize {
            let mut r = begin(n as i32, level);
            let mut s = state(&r);
            assert_eq!(s["owners"], json!((0..4).map(|i| if i < n { i + 1 } else { 0 }).collect::<Vec<_>>()));
            assert_eq!(s["rounds"], rounds);
            assert_eq!(s["window"], window);
            for j in 0..rounds {
                assert_eq!(s["round"], j);
                let mut stations = vec![j % n];
                if j + 1 == rounds && n > 1 {
                    stations.push((j + 1) % n);
                }
                assert_eq!(s["active"], json!(stations));
                // A guest sees an older snapshot and presses a few ticks after centre.
                catch(&mut r, &s, 5);
                let next = state(&r);
                assert_eq!(next["combo"], j + 1);
                assert_eq!(next["perfects"], j + 1);
                if j + 1 < rounds {
                    assert_ne!(next["reverse"], s["reverse"]);
                    assert_ne!(next["center"], s["center"]);
                    assert!(next["start"].as_u64().unwrap() > r.tick);
                }
                s = next;
            }
            assert_eq!(s["caught"], s["active"]);
            let q = &r.snapshot()["quest"];
            assert_eq!(q["solved"], 1);
            let result = &q["results"][0];
            assert_eq!(result["outcome"], "solved");
            assert_eq!(result["mistakes"], 0);
            assert_eq!(result["points"], points);
            for actor in 1..=n {
                let score = q["scores"].as_array().unwrap().iter().find(|v| v["actor"] == actor).unwrap();
                assert_eq!(score["points"], points);
            }
            assert!(press(&mut r, 1, 0).is_err());
            r.step();
            assert_eq!(r.snapshot()["quest"]["results"].as_array().unwrap().len(), 1);
            assert_eq!(r.envelope_trips, [0; 2]);
        }
    }
}

#[test]
fn ordinary_hits_use_both_edges_and_misses_retry_without_spam_or_lost_progress() {
    let mut r = begin(2, Difficulty::Hard);
    let first = state(&r);
    assert_eq!(press(&mut r, 1, usize::MAX).unwrap_err(), "invalid_button");
    assert_eq!(press(&mut r, 1, 1).unwrap_err(), "out_of_reach");
    assert_eq!(press(&mut r, 2, 1).unwrap_err(), "not_yours");
    assert_eq!(press(&mut r, 1, 0).unwrap_err(), "signal_not_ready");
    until(&mut r, target(&first) - first["window"].as_u64().unwrap());
    press(&mut r, 1, 0).unwrap();
    assert_eq!(state(&r)["last"], "good");
    let second = state(&r);
    let late = second["window"].as_u64().unwrap() + second["grace"].as_u64().unwrap();
    catch(&mut r, &second, late);
    let third = state(&r);
    assert_eq!(third["last"], "good");
    assert_eq!(third["combo"], 2);
    assert_eq!(third["perfects"], 0);
    until(&mut r, target(&third) - third["window"].as_u64().unwrap() - 1);
    press(&mut r, 1, 0).unwrap();
    for _ in 0..20 {
        assert!(press(&mut r, 1, 0).is_err());
    }
    let retry = state(&r);
    assert_eq!(retry["last"], "miss");
    assert_eq!(retry["round"], 2);
    assert_eq!(retry["combo"], 0);
    assert_eq!(retry["attempt"], 4);
    assert_eq!(run(&r)["mistakes"], 1);
    assert_eq!(run(&r)["penalty"], 10);
    until(&mut r, target(&retry) + late + 1);
    let again = state(&r);
    assert_eq!(again["last"], "late");
    assert_eq!(again["attempt"], 5);
    assert_eq!(again["round"], 2);
    assert_eq!(run(&r)["penalty"], 20);
    catch(&mut r, &again, 0);
    assert_eq!(state(&r)["round"], 3);
    assert_eq!(state(&r)["combo"], 1);
}

#[test]
fn final_pair_must_land_in_one_sweep_and_either_guest_can_go_first() {
    let mut r = begin(2, Difficulty::Easy);
    for _ in 0..5 {
        let s = state(&r);
        catch(&mut r, &s, 0);
    }
    let pair = state(&r);
    assert_eq!(pair["active"], json!([1, 0]));
    until(&mut r, target(&pair));
    press(&mut r, 1, 0).unwrap();
    assert_eq!(state(&r)["caught"], json!([0]));
    assert_eq!(state(&r)["hits"], json!([2, 0, 0, 0]));
    assert!(press(&mut r, 1, 0).is_err());
    until(&mut r, target(&pair) + 32);
    let retry = state(&r);
    assert_eq!(retry["round"], 5);
    assert_eq!(retry["caught"], json!([]));
    assert_eq!(retry["by"], 1);
    assert_eq!(run(&r)["penalty"], 0);
    until(&mut r, target(&retry));
    press(&mut r, 2, 1).unwrap();
    r.step();
    assert!(r.snapshot()["quest"]["results"].as_array().unwrap().is_empty());
    press(&mut r, 1, 0).unwrap();
    assert!(press(&mut r, 2, 1).is_err());
    r.step();
    assert_eq!(run(&r)["finale"]["outcome"], "solved");
    assert_eq!(r.snapshot()["quest"]["results"][0]["mistakes"], 1);
}

#[test]
fn a_departure_rearms_only_affected_turns_and_a_return_to_the_hall_does_not_block_the_last_guest() {
    let mut r = begin(4, Difficulty::Easy);
    let first = state(&r);
    r.leave(2).unwrap();
    r.join(8, "guest2".into()).unwrap();
    r.step();
    assert_eq!(state(&r)["owners"], json!([1, 0, 3, 4]));
    assert_eq!(state(&r)["start"], first["start"]);
    assert!(press(&mut r, 8, 1).is_err());
    host(&mut r, QuestCommand::Home { actor: 1 });
    r.step();
    let remap = state(&r);
    assert_eq!(remap["last"], "remap");
    assert_eq!(remap["active"], json!([2]));
    for _ in 0..5 {
        let s = state(&r);
        catch(&mut r, &s, 0);
    }
    let pair = state(&r);
    assert_eq!(pair["active"], json!([3, 2]));
    until(&mut r, target(&pair));
    press(&mut r, 3, 2).unwrap();
    r.leave(4).unwrap();
    r.step();
    let solo = state(&r);
    assert_eq!(solo["active"], json!([2]));
    assert_eq!(solo["caught"], json!([]));
    assert_eq!(solo["round"], 5);
    assert_eq!(solo["combo"], 5);
    catch(&mut r, &solo, 0);
    assert_eq!(run(&r)["finale"]["outcome"], "solved");
    assert_eq!(run(&r)["mistakes"], 0);
}

#[test]
fn walking_away_cannot_trigger_the_shuttle_and_an_unattended_loom_times_out() {
    let mut r = begin(1, Difficulty::Hard);
    let first = state(&r);
    for seq in 1..=60 {
        r.input(
            1,
            Input {
                seq,
                direction: [0., -1.],
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
    }
    until(&mut r, target(&first));
    assert_eq!(press(&mut r, 1, 0).unwrap_err(), "out_of_reach");
    for _ in 0..ticks(140.) {
        r.step();
        if r.tick % 25 == 0 && !r.snapshot()["quest"]["results"].as_array().unwrap().is_empty() {
            break;
        }
    }
    let q = &r.snapshot()["quest"];
    assert_eq!(q["results"][0]["outcome"], "timeout");
    assert_eq!(q["results"][0]["points"], 0);
    assert_eq!(q["solved"], 0);
}
