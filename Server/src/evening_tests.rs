//! Hold Tab (evening.rs): who may ask, answer, call and give a star; every limit; what is told to whom and what never is;
//! a rejoin, a restart, both resets and an older world's save.
use super::*;
use crate::engine::{Engine, ledger_path, read_ledger};

const HOST: i32 = 9;

fn room() -> Room {
    let mut r = Room::new("evening".into(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 7).unwrap();
    r.open = true;
    r.tick = 1000;
    for a in 1..=6 { r.join(a, format!("guest{a}")).unwrap(); }
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    r
}
fn say(r: &mut Room, actor: i32, e: Value) -> std::result::Result<(), String> {
    let action: Action = serde_json::from_value(json!({"action":"quest","command":{"do":"evening","e":e}})).unwrap();
    r.action(actor, action)
}
fn no(r: &mut Room, actor: i32, e: Value) -> String { say(r, actor, e).unwrap_err() }
fn told(r: &Room) -> Value { r.snapshot()["evening"].clone() }
fn wait(r: &mut Room, s: f64) { r.tick += crate::ticks(s); r.evening_step(); }
fn ask(r: &mut Room) -> u32 {
    say(r, HOST, json!({"op":"ask","text":"Что ставим?","answers":["Караоке","Фильм","Танцы"],"seconds":60})).unwrap();
    told(r)["poll"]["n"].as_u64().unwrap() as u32
}
fn hide(r: &mut Room) {
    r.quest.party.open("hide", 240, r.tick).unwrap();
}

#[test]
fn only_a_host_asks_and_what_is_asked_is_cleaned_and_bounded() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("evening_tab")));
    let q = json!({"op":"ask","text":" Что <b>ставим</b>? ","answers":["Караоке","Фильм"],"seconds":60});
    for role in [StageRole::Guest, StageRole::Dj, StageRole::Operator, StageRole::Jury] {
        r.set_role(1, role).unwrap();
        assert_eq!(no(&mut r, 1, q.clone()), "host_required");
        assert_eq!(no(&mut r, 1, json!({"op":"ask_end","n":1})), "host_required");
        assert_eq!(no(&mut r, 1, json!({"op":"star_announce"})), "host_required");
    }
    for bad in [json!(["а"]), json!(["а","б","в","г","д"]), json!(["а"," "]), json!(["а","б".repeat(33)])] {
        assert_eq!(no(&mut r, HOST, json!({"op":"ask","text":"?","answers":bad,"seconds":60})), "invalid_ask");
    }
    for s in [0, 14, 601] { assert_eq!(no(&mut r, HOST, json!({"op":"ask","text":"?","answers":["а","б"],"seconds":s})), "invalid_ask"); }
    assert_eq!(no(&mut r, HOST, json!({"op":"ask","text":"я".repeat(121),"answers":["а","б"],"seconds":60})), "invalid_ask");
    assert!(told(&r)["poll"].is_null());
    say(&mut r, HOST, q.clone()).unwrap();
    assert_eq!(told(&r)["poll"]["text"], "Что bставим/b?");
    assert_eq!(no(&mut r, HOST, q), "ask_open");
}

#[test]
fn one_vote_each_changed_until_the_end_and_nobody_is_told_whose() {
    let mut r = room();
    let n = ask(&mut r);
    for (a, v) in [(1, 0), (2, 0), (3, 2)] { say(&mut r, a, json!({"op":"vote","n":n,"answer":v})).unwrap(); }
    say(&mut r, 1, json!({"op":"vote","n":n,"answer":2})).unwrap();
    assert_eq!(told(&r)["poll"]["votes"], json!([1, 0, 2]));
    assert_eq!(no(&mut r, 1, json!({"op":"vote","n":n,"answer":3})), "invalid_answer");
    assert_eq!(no(&mut r, 1, json!({"op":"vote","n":n + 1,"answer":0})), "ask_closed");
    assert_eq!(no(&mut r, HOST, json!({"op":"vote","n":n,"answer":0})), "host_votes_not");
    let whole = serde_json::to_string(&told(&r)).unwrap();
    assert!((1..=6).all(|a| !whole.contains(&format!("guest{a}"))), "no voter in what is told: {whole}");
    // Leaving and coming back is the same person with the same one vote.
    r.leave(3).unwrap();
    r.join(33, "guest3".into()).unwrap();
    say(&mut r, 33, json!({"op":"vote","n":n,"answer":1})).unwrap();
    assert_eq!(told(&r)["poll"]["votes"], json!([1, 1, 1]));
    wait(&mut r, 59.);
    assert_eq!(told(&r)["poll"]["over"], false);
    wait(&mut r, 1.);
    assert_eq!(told(&r)["poll"]["over"], true);
    assert_eq!(no(&mut r, 1, json!({"op":"vote","n":n,"answer":0})), "ask_closed");
    wait(&mut r, ASK_KEPT);
    assert!(told(&r)["poll"].is_null(), "an old result goes");
}

#[test]
fn the_host_ends_a_poll_early_and_may_ask_again() {
    let mut r = room();
    let n = ask(&mut r);
    say(&mut r, HOST, json!({"op":"ask_end","n":n + 5})).unwrap();
    assert_eq!(told(&r)["poll"]["over"], false, "another poll's number ends nothing");
    say(&mut r, HOST, json!({"op":"ask_end","n":n})).unwrap();
    assert_eq!(told(&r)["poll"]["over"], true);
    assert!(ask(&mut r) > n);
}

#[test]
fn votes_and_stars_do_not_send_the_whole_room_out() {
    let mut r = room();
    let n = ask(&mut r);
    let revision = r.revision;
    for a in 1..=6 { say(&mut r, a, json!({"op":"vote","n":n,"answer":0})).unwrap(); say(&mut r, a, json!({"op":"star","actor":HOST})).unwrap(); say(&mut r, a, json!({"op":"tab","on":true})).unwrap(); }
    assert_eq!(r.revision, revision);
}

#[test]
fn one_star_each_moved_until_the_announcement_and_a_tie_names_all() {
    let mut r = room();
    assert_eq!(no(&mut r, HOST, json!({"op":"star_announce"})), "no_stars");
    assert_eq!(no(&mut r, 1, json!({"op":"star","actor":1})), "star_to_self");
    assert_eq!(no(&mut r, 1, json!({"op":"star","actor":77})), "target_not_joined");
    for (a, to) in [(1, 2), (2, 3), (3, 2), (4, 3), (5, 1)] { say(&mut r, a, json!({"op":"star","actor":to})).unwrap(); }
    say(&mut r, 5, json!({"op":"star","actor":4})).unwrap();
    say(&mut r, 6, json!({"op":"star","actor":4})).unwrap();
    say(&mut r, 6, json!({"op":"star","actor":0})).unwrap();
    assert_eq!(told(&r)["stars"], 5);
    assert!(told(&r)["result"].is_null());
    assert!((1..=6).all(|a| !serde_json::to_string(&told(&r)).unwrap().contains(&format!("guest{a}"))), "who has them is not told before");
    // The one with two stars leaves and comes back: they are theirs still, and so is the star they gave.
    r.leave(2).unwrap();
    r.join(22, "guest2".into()).unwrap();
    say(&mut r, 22, json!({"op":"star","actor":3})).unwrap();
    assert_eq!(told(&r)["stars"], 5);
    say(&mut r, HOST, json!({"op":"star_announce"})).unwrap();
    assert_eq!((told(&r)["result"]["names"].clone(), told(&r)["result"]["stars"].clone()), (json!(["guest2", "guest3"]), json!(2)));
    assert_eq!(no(&mut r, 1, json!({"op":"star","actor":3})), "stars_announced");
    let n = told(&r)["result"]["n"].clone();
    say(&mut r, HOST, json!({"op":"star_announce"})).unwrap();
    assert_eq!(told(&r)["result"]["n"], n, "announced once");
}

#[test]
fn a_call_has_its_limits_for_caller_and_receiver() {
    let mut r = room();
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":1})), "call_self");
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":77})), "target_not_joined");
    say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
    let c = &told(&r)["calls"][0];
    assert_eq!((c["by"].clone(), c["to"].clone()), (json!(1), json!(2)));
    assert!(["hall", "station", "market", "booth", "pond", "outside"].contains(&c["place"].as_str().unwrap()));
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":3})), "call_wait:20");
    r.leave(1).unwrap();
    r.join(11, "guest1".into()).unwrap();
    assert_eq!(no(&mut r, 11, json!({"op":"call","actor":3})), "call_wait:20", "leaving does not shorten it");
    wait(&mut r, 20.);
    say(&mut r, 11, json!({"op":"call","actor":2})).unwrap();
    wait(&mut r, 21.);
    assert_eq!(no(&mut r, 11, json!({"op":"call","actor":2})), "call_wait:39", "the same guest again only after a minute");
    // Four calls a minute is as many as one guest hears.
    let mut r = room();
    for a in [1, 3, 4, 5] { say(&mut r, a, json!({"op":"call","actor":2})).unwrap(); }
    assert_eq!(no(&mut r, 6, json!({"op":"call","actor":2})), "call_busy");
    wait(&mut r, 60.);
    say(&mut r, 6, json!({"op":"call","actor":2})).unwrap();
    assert_eq!(told(&r)["calls"].as_array().unwrap().len(), 1, "old calls go");
}

#[test]
fn only_the_host_calls_everybody_and_once_in_two_minutes() {
    let mut r = room();
    let refused = no(&mut r, 1, json!({"op":"call"}));
    assert_eq!(refused, no(&mut r, 1, json!({"op":"star_announce"})), "as anything else that is the host's");
    assert_eq!(told(&r)["calls"], json!([]));
    say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
    wait(&mut r, 61.);
    say(&mut r, HOST, json!({"op":"call"})).unwrap();
    assert_eq!(told(&r)["calls"][0]["to"], 0);
    wait(&mut r, 30.);
    assert_eq!(no(&mut r, HOST, json!({"op":"call"})), "call_wait:90");
    say(&mut r, HOST, json!({"op":"call","actor":2})).unwrap();
    wait(&mut r, 90.);
    say(&mut r, HOST, json!({"op":"call"})).unwrap();
}

#[test]
fn an_operator_out_of_sight_and_a_muting_guest_are_not_told_apart() {
    let mut r = room();
    r.set_role(5, StageRole::Operator).unwrap();
    r.players.get_mut(&5).unwrap().role.hidden = true;
    // To one: the same answer, the same wait after it, the same "enough"; and nobody hears it.
    say(&mut r, 1, json!({"op":"call","actor":5})).unwrap();
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":5})), "call_wait:20");
    for a in [2, 3, 4] { say(&mut r, a, json!({"op":"call","actor":5})).unwrap(); }
    assert_eq!(no(&mut r, 6, json!({"op":"call","actor":5})), "call_busy");
    say(&mut r, 5, json!({"op":"call","actor":4})).unwrap();
    say(&mut r, 5, json!({"op":"tab","on":true})).unwrap();
    let s = r.snapshot();
    assert_eq!(s["evening"]["calls"], json!([]));
    assert_eq!(s["players"].as_array().unwrap().iter().find(|p| p["actor"] == 5).unwrap()["tab"], false, "a device in the air would show them");
    // Muted: dropped by the server, by name, whoever of the two comes back; and heard again when let.
    let mut r = room();
    say(&mut r, 2, json!({"op":"mute","actor":1,"on":true})).unwrap();
    r.leave(1).unwrap();
    r.join(11, "guest1".into()).unwrap();
    say(&mut r, 11, json!({"op":"call","actor":2})).unwrap();
    assert_eq!(told(&r)["calls"], json!([]));
    say(&mut r, 2, json!({"op":"mute","actor":11,"on":false})).unwrap();
    wait(&mut r, 60.);
    say(&mut r, 11, json!({"op":"call","actor":2})).unwrap();
    assert_eq!(told(&r)["calls"].as_array().unwrap().len(), 1);
}

#[test]
fn a_secret_place_reads_as_any_other_outside() {
    for (x, y, z, word) in [(0., 0.8, 0., "hall"), (2., 0.2, -50., "pond"), (26.9, 0.8, -17.1, "station"), (18., 0.8, -23., "market"), (17.2, 0.8, -30.2, "booth"), (12.8, 0.8, -2., "bar"), (8.1, 0.8, -1.3, "bar"), (18., 0.8, -4., "bar"), (12.8, 0.8, -7.2, "outside"), (19.6, 0.5, -1.5, "outside"), (-20., 0.8, -20., "outside"),
        (-39.4, 0.5, -63.5, "outside"), (-24., 1.9, -63.2, "outside"), (39.1, 2.5, -28.2, "outside"), (14., 5., -33., "outside"), (20., -2.5, -25., "outside"), (-170., 1., 0., "outside")] {
        assert_eq!(evening_place(Vector::new(x, y, z)), word, "{x} {y} {z}");
    }
}

fn put(r: &mut Room, actor: i32, x: f32, y: f32, z: f32) {
    let at = r.map.point([x, y, z]);
    let body = r.players[&actor].body;
    r.physics.bodies[body].set_translation(at, true);
}
type Away = fn(&mut Room, i32);
/// Everywhere one cannot call from, and the word for it.
const SHUT: [(&str, &str, Away); 13] = [
    ("secret", "the library", |r, a| { let p = r.players.get_mut(&a).unwrap(); p.doorway_at_warp = Some(p.warp); }),
    ("train", "a berth of the train", |r, a| r.activities.berths[(a == HOST) as usize] = a),
    ("train", "a seat of the night express", |r, a| r.activities.night.seats[(a == HOST) as usize] = a),
    ("room", "a quest room", |r, a| r.players.get_mut(&a).unwrap().wing = Some(0)),
    ("prison", "the mine", |r, a| r.players.get_mut(&a).unwrap().mine = true),
    ("away", "a roof", |r, a| put(r, a, 14., 5., -33.)),
    ("away", "a cellar", |r, a| put(r, a, 20., -2.5, -25.)),
    ("away", "far outside", |r, a| put(r, a, -170., 1., 0.)),
    ("away", "beside the grotto", |r, a| put(r, a, -39.4, 0.5, -63.5)),
    ("away", "at the belfry", |r, a| put(r, a, -24., 1.9, -63.2)),
    ("away", "at the owls' post", |r, a| put(r, a, 39.1, 2.5, -28.2)),
    ("away", "at the forest hut", |r, a| put(r, a, -42.25, 1., 24.35)),
    ("away", "at the wagon", |r, a| put(r, a, 36.8, 1., -59.2)),
];

#[test]
fn a_call_from_where_nobody_can_be_led_is_refused_with_the_reason_and_nobody_hears_of_it() {
    for (code, place, go) in SHUT {
        let mut r = room();
        let seen = r.revision;
        go(&mut r, 1);
        go(&mut r, HOST);
        for _ in 0..3 { assert_eq!(no(&mut r, 1, json!({"op":"call","actor":2})), format!("call_from:{code}"), "{place}"); }
        // The host's call to all, and to one, as anybody's.
        for to in [0, 2] { assert_eq!(no(&mut r, HOST, json!({"op":"call","actor":to})), format!("call_from:{code}"), "{place}, the host to {to}"); }
        assert_eq!((told(&r)["calls"].clone(), r.revision), (json!([]), seen), "{place}: nobody is told, not even that somebody tried");
        assert!(r.evening.calls.is_empty() && r.evening.called.is_empty(), "{place}: no wait begins");
        // The reason is the caller's own place, whoever is called: a prisoner, a guest in a secret place, nobody at all out there.
        r.jail(HOST, 3, 60, 1).unwrap();
        assert_eq!(no(&mut r, 1, json!({"op":"call","actor":3})), format!("call_from:{code}"), "{place}, to a prisoner");
    }
}

#[test]
fn back_among_the_guests_the_call_goes_out_at_once() {
    for (code, place, go) in SHUT.into_iter().filter(|s| s.0 == "away") {
        let mut r = room();
        go(&mut r, 1);
        assert_eq!(no(&mut r, 1, json!({"op":"call","actor":2})), format!("call_from:{code}"));
        put(&mut r, 1, 2., 0.2, -50.);
        say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
        assert_eq!((told(&r)["calls"][0]["by"].clone(), told(&r)["calls"][0]["place"].clone()), (json!(1), json!("pond")), "from {place} to the pond");
    }
    let mut r = room();
    r.players.get_mut(&1).unwrap().wing = Some(0);
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":2})), "call_from:room");
    r.players.get_mut(&1).unwrap().wing = None;
    say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
    // The open ground itself, up to its edges, is a place to call from.
    for (x, y, z) in [(0., 0.8, 0.), (26.9, 0.8, -17.1), (18., 0.8, -23.), (17.2, 0.8, -30.2), (-20., 0.8, -20.), (-45., 1., -30.), (48., 1., 10.), (-35., 0.5, -63.5)] {
        let mut r = room();
        put(&mut r, 1, x, y, z);
        say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
        assert_eq!(told(&r)["calls"].as_array().unwrap().len(), 1, "{x} {y} {z}");
    }
}

#[test]
fn a_call_to_somebody_in_a_secret_place_is_answered_as_any_other() {
    let answer = |go: Option<Away>| {
        let mut r = room();
        if let Some(go) = go { go(&mut r, 2); }
        let first = say(&mut r, 1, json!({"op":"call","actor":2}));
        let again = no(&mut r, 1, json!({"op":"call","actor":2}));
        let mut row = told(&r)["calls"][0].clone();
        row["n"] = json!(0);
        (first, again, row)
    };
    let plain = answer(None);
    assert!(plain.0.is_ok() && plain.2["to"] == 2);
    // (In the mine as a prisoner: that is known to all, and has its own answer, below.)
    for (_, place, go) in SHUT { assert_eq!(answer(Some(go)), plain, "{place}"); }
    // Nor does one out of sight learn anything new: nothing is said, nobody hears it.
    let mut r = room();
    r.set_role(5, StageRole::Operator).unwrap();
    r.players.get_mut(&5).unwrap().role.flying = true;
    put(&mut r, 5, 0., 9., -20.);
    say(&mut r, 5, json!({"op":"call","actor":2})).unwrap();
    assert_eq!(told(&r)["calls"], json!([]));
}

#[test]
fn a_game_of_hide_and_seek_silences_calls_new_and_old() {
    let mut r = room();
    say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
    hide(&mut r);
    assert_eq!(r.quest.party.phase(), "signup");
    say(&mut r, 3, json!({"op":"call","actor":2})).unwrap();
    r.quest.party.start(vec![1, 2, 3, 4], r.tick, 5).unwrap();
    assert!(r.evening_quiet());
    assert_eq!(no(&mut r, 4, json!({"op":"call","actor":2})), "party_running");
    r.tick = r.tick.next_multiple_of(crate::ticks(1.));
    r.evening_step();
    assert_eq!(told(&r)["calls"], json!([]));
}

#[test]
fn the_desk_is_told_how_many_can_answer() {
    let mut r = room();
    say(&mut r, 1, json!({"op":"hello"})).unwrap();
    say(&mut r, 2, json!({"op":"tab","on":true})).unwrap();
    say(&mut r, HOST, json!({"op":"hello"})).unwrap();
    assert_eq!((told(&r)["able"].clone(), told(&r)["guests"].clone()), (json!(2), json!(6)), "the host does not count");
    assert_eq!(r.snapshot()["players"].as_array().unwrap().iter().filter(|p| p["tab"] == true).count(), 1);
}

#[test]
fn a_restart_keeps_stars_and_the_open_poll_and_a_reset_clears_them() {
    let path = std::env::temp_dir().join(format!("red-evening-{}", std::process::id())).join("worlds.json");
    std::fs::create_dir_all(path.parent().unwrap()).unwrap();
    let map = || Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let mut e = Engine::new(map());
    let mut r = room();
    let n = ask(&mut r);
    say(&mut r, 1, json!({"op":"vote","n":n,"answer":1})).unwrap();
    say(&mut r, 1, json!({"op":"star","actor":2})).unwrap();
    wait(&mut r, 20.);
    e.rooms.insert("evening".into(), r);
    e.save(&path).unwrap();
    // A vote alone, no line in the ledger, is saved as well.
    say(e.rooms.get_mut("evening").unwrap(), 2, json!({"op":"vote","n":n,"answer":1})).unwrap();
    e.save(&path).unwrap();
    let mut e = Engine::new(map());
    e.load(&path).unwrap();
    let r = e.rooms.get_mut("evening").unwrap();
    r.open = true;
    assert_eq!((told(r)["poll"]["votes"].clone(), told(r)["poll"]["n"].clone(), told(r)["stars"].clone()), (json!([0, 2, 0]), json!(n), json!(1)));
    let left = told(r)["poll"]["until"].as_u64().unwrap() - r.tick;
    assert_eq!(left, crate::ticks(40.));
    r.join(4, "guest1".into()).unwrap();
    r.join(HOST, "Anna".into()).unwrap();
    r.set_role(HOST, StageRole::Host).unwrap();
    say(r, 4, json!({"op":"vote","n":n,"answer":0})).unwrap();
    say(r, 4, json!({"op":"star","actor":HOST})).unwrap();
    assert_eq!((told(r)["poll"]["votes"].clone(), told(r)["stars"].clone()), (json!([1, 1, 0]), json!(1)), "the same person, one vote, one star");
    // An older world's file has no such field: an empty evening, and the rest is there.
    let mut file = serde_json::to_value(read_ledger(&ledger_path(&path))).unwrap();
    file["rooms"]["evening"].as_object_mut().unwrap().remove("evening");
    std::fs::write(ledger_path(&path), serde_json::to_vec(&file).unwrap()).unwrap();
    let mut old = Engine::new(map());
    old.load(&path).unwrap();
    assert_eq!(told(&old.rooms["evening"])["stars"], 0);
    let r = e.rooms.get_mut("evening").unwrap();
    r.quest_command(HOST, serde_json::from_value(json!({"do":"reset"})).unwrap()).unwrap();
    assert_eq!((told(r)["poll"].clone(), told(r)["stars"].clone()), (Value::Null, json!(0)));
    std::fs::remove_dir_all(path.parent().unwrap()).unwrap();
}

#[test]
fn unknown_words_are_refused() {
    for e in [json!({"op":"steal"}), json!({"op":"vote","n":1,"answer":0,"x":1}), json!({"op":"star"}), json!({"op":"vote","n":-1,"answer":0})] {
        assert!(serde_json::from_value::<EveningCommand>(e.clone()).is_err(), "{e}");
    }
}

#[test]
fn a_prisoner_votes_and_gives_a_star_but_calls_nobody_and_is_called_by_nobody() {
    let mut r = room();
    let n = ask(&mut r);
    say(&mut r, 1, json!({"op":"call","actor":2})).unwrap();
    say(&mut r, 3, json!({"op":"call","actor":1})).unwrap();
    r.jail(HOST, 1, 60, 1).unwrap();
    assert!(r.is_jailed(1));
    wait(&mut r, 1.);
    r.tick = r.tick.next_multiple_of(crate::ticks(1.));
    r.evening_step();
    assert_eq!(told(&r)["calls"], json!([]), "what was called before is over");
    wait(&mut r, 21.);
    // From there: why not, for it is their own place; to there: the one sentence.
    assert_eq!(no(&mut r, 1, json!({"op":"call","actor":2})), "call_from:prison");
    assert_eq!(no(&mut r, 2, json!({"op":"call","actor":1})), "call_unreachable");
    no(&mut r, 1, json!({"op":"call"}));   // everybody at once: refused to any guest
    say(&mut r, 1, json!({"op":"tab","on":true})).unwrap();
    say(&mut r, 1, json!({"op":"vote","n":n,"answer":1})).unwrap();
    say(&mut r, 1, json!({"op":"star","actor":2})).unwrap();
    say(&mut r, 2, json!({"op":"star","actor":1})).unwrap();
    assert_eq!((told(&r)["poll"]["votes"].clone(), told(&r)["stars"].clone()), (json!([0, 1, 0]), json!(2)));
}

/// `RED_EVENING_OUT=<worlds.json>`: a save with a star and an open poll in it, for the older world to run on.
#[test]
fn a_save_for_the_older_world() {
    let Some(path) = std::env::var_os("RED_EVENING_OUT").map(std::path::PathBuf::from) else { return };
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = room();
    r.room = "RED Native Test".into();
    r.points_book(2, |p| p + 7, PointSource::new("host", "+", "Anna")).unwrap();
    let n = ask(&mut r);
    say(&mut r, 1, json!({"op":"vote","n":n,"answer":1})).unwrap();
    say(&mut r, 1, json!({"op":"star","actor":2})).unwrap();
    e.rooms.insert("RED Native Test".into(), r);
    e.save(&path).unwrap();
    assert!(read_ledger(&ledger_path(&path)).rooms["RED Native Test"].evening.is_some());
}
/// `RED_EVENING_BACK=<the same after the older world has saved it>`: everything but the stars and the poll is there.
#[test]
fn a_save_the_older_world_wrote_is_read() {
    let Some(path) = std::env::var_os("RED_EVENING_BACK").map(std::path::PathBuf::from) else { return };
    let mut e = Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    e.load(&path).unwrap();
    let r = e.rooms.get_mut("RED Native Test").unwrap();
    r.open = true;
    r.join(5, "guest2".into()).unwrap();
    assert_eq!(r.quest.scores.get(&5).map(|s| s.points), Some(7), "the points outlived the older world");
    eprintln!("back: stars {}, poll {}", told(r)["stars"], told(r)["poll"]);
}
