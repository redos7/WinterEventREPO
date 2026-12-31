// What the guests suggest for the stage screen (screen_wishes.rs): links and limits, one more voice for the same video, who may
// decide, what becomes of a suggestion, the cards (title, picture) the fetcher makes, and that a host sees no surprise in the queue.
use red_native_world::engine::Engine;
use red_native_world::world::{Action, FetchCard, FetchStatus, FetchVideo, Map, Room, StageRole};
use serde_json::{Value, json};
use std::sync::Arc;

const ID: &str = "mN0zPOpADL4";
const ID2: &str = "eRsGyueVLvQ";
const HZ: usize = red_native_world::TICK_HZ as usize;
fn map() -> Map { Map::read(include_bytes!("../data/cabaret.json")).unwrap() }
fn room() -> Room {
    let mut r = Room::new("wishes".into(), Arc::new(map()), 1).unwrap();
    r.open = true;
    for a in 1..=6 { r.join(a, format!("guest{a}")).unwrap(); }
    r.set_role(1, StageRole::Host).unwrap();
    r
}
fn cmd(r: &mut Room, actor: i32, command: Value) -> Result<(), String> {
    let action: Action = serde_json::from_value(json!({"action": "screen", "command": command})).map_err(|e| format!("parse: {e}"))?;
    r.action(actor, action)
}
fn link(id: &str) -> String { format!("https://youtu.be/{id}") }
fn other(n: usize) -> String { format!("AAAAAAAAA{n:02}") }
fn wish(r: &mut Room, actor: i32, id: &str) -> Result<(), String> { cmd(r, actor, json!({"do": "wish", "link": link(id)})) }
fn list(r: &Room) -> Vec<Value> { r.snapshot()["screen_wishes"]["list"].as_array().unwrap().clone() }
fn n(r: &Room, i: usize) -> u64 { list(r)[i]["n"].as_u64().unwrap() }
fn state(r: &Room, i: usize) -> String { list(r)[i]["state"].as_str().unwrap().into() }
fn queue(r: &Room) -> Vec<Value> { r.snapshot()["screen"]["queue"].as_array().unwrap().clone() }
fn wait(r: &mut Room, seconds: usize) { r.tick += (seconds * HZ) as u64; }
fn now() -> f64 { std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs_f64() }
fn card(title: &str, duration: f64) -> FetchCard { FetchCard { title: title.into(), author: "An author".into(), duration, poster: true, error: String::new() } }
fn status(videos: &[(&str, FetchVideo)], cards: &[(&str, FetchCard)]) -> FetchStatus {
    FetchStatus { base: "https://event.srv.test/screen/".into(), alive: now(), sources: vec!["youtube".into(), "vk".into()],
        videos: videos.iter().map(|(k, v)| (k.to_string(), v.clone())).collect(), cards: cards.iter().map(|(k, v)| (k.to_string(), v.clone())).collect(), ..Default::default() }
}
fn ready(id: &str) -> FetchVideo { FetchVideo { state: "ready".into(), title: format!("Video {id}"), duration: 60., key: format!("{id}-v1"), seg: 2., have: vec![[0, 30]], ..Default::default() } }

#[test]
fn a_guest_suggests_and_nothing_of_it_is_in_the_queue() {
    let mut r = room();
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("screen_wishes")));
    assert_eq!(r.snapshot()["screen_wishes"], json!({"on": true, "list": []}));
    wish(&mut r, 2, ID).unwrap();
    assert!(queue(&r).is_empty(), "never in the queue by itself");
    assert!(r.screen_wanted().is_empty(), "no download of a suggestion");
    assert_eq!(r.screen_cards(), vec![ID.to_string()], "only its card is asked for");
    let row = list(&r)[0].clone();
    assert_eq!((row["id"].as_str(), row["source"].as_str(), row["state"].as_str()), (Some(ID), Some("youtube"), Some("waiting")));
    assert_eq!((row["by"].clone(), row["who"].clone()), (json!([2]), json!(["guest2"])));
    // Only the id of the link is kept.
    cmd(&mut r, 3, json!({"do": "wish", "link": format!("https://www.youtube.com/watch?v={ID2}&list=secret&t=5")})).unwrap();
    assert!(!r.snapshot().to_string().contains("secret"));
}

#[test]
fn a_link_is_checked_as_the_hosts_is() {
    let mut r = room();
    for bad in ["", "hello", "https://example.com/watch?v=mN0zPOpADL4", "https://youtu.be/short", "plex0000000042", "file:///etc/passwd", "https://vk.com/id1"] {
        assert_eq!(cmd(&mut r, 2, json!({"do": "wish", "link": bad})).unwrap_err(), "invalid_link", "{bad}");
    }
    // VK only while the fetcher takes it; a refused link costs no wait.
    let vk = json!({"do": "wish", "link": "https://vkvideo.ru/video-77521_162222515"});
    assert_eq!(cmd(&mut r, 2, vk.clone()).unwrap_err(), "invalid_link");
    r.screen_status(&status(&[], &[]), now());
    cmd(&mut r, 2, vk).unwrap();
    assert_eq!((list(&r)[0]["id"].clone(), list(&r)[0]["source"].clone()), (json!("vk-77521_162222515"), json!("vk")));
}

#[test]
fn three_open_ones_a_guest_one_every_fifteen_seconds_thirty_in_all() {
    let mut r = room();
    wish(&mut r, 2, &other(0)).unwrap();
    assert_eq!(wish(&mut r, 2, &other(1)).unwrap_err(), "wish_wait:15");
    wait(&mut r, 14);
    assert_eq!(wish(&mut r, 2, &other(1)).unwrap_err(), "wish_wait:1");
    // Leaving and coming back does not shorten it.
    r.leave(2).unwrap();
    r.join(12, "guest2".into()).unwrap();
    assert_eq!(wish(&mut r, 12, &other(1)).unwrap_err(), "wish_wait:1");
    wait(&mut r, 1);
    wish(&mut r, 12, &other(1)).unwrap();
    wait(&mut r, 15);
    wish(&mut r, 12, &other(2)).unwrap();
    wait(&mut r, 15);
    assert_eq!(wish(&mut r, 12, &other(3)).unwrap_err(), "wish_most");
    // A decided one makes room.
    let first = n(&r, 0);
    cmd(&mut r, 1, json!({"do": "wish_no", "n": first})).unwrap();
    wish(&mut r, 12, &other(3)).unwrap();
    // Thirty in all: decided ones go first, then nobody gets in.
    for a in 20..48 { r.join(a, format!("more{a}")).unwrap(); }
    for a in 20..47 { wish(&mut r, a, &other(a as usize)).unwrap(); }
    assert_eq!(list(&r).len(), 30);
    assert!(list(&r).iter().all(|w| w["state"] == "waiting"), "the declined one has made room");
    assert_eq!(wish(&mut r, 47, &other(47)).unwrap_err(), "wishes_full");
}

#[test]
fn the_same_video_again_is_one_more_voice() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    wait(&mut r, 15);
    assert_eq!(wish(&mut r, 2, ID).unwrap_err(), "wish_yours");
    wish(&mut r, 3, ID).unwrap();
    wish(&mut r, 4, ID).unwrap();
    assert_eq!(list(&r).len(), 1);
    assert_eq!((list(&r)[0]["by"].clone(), list(&r)[0]["who"].clone()), (json!([2, 3, 4]), json!(["guest2", "guest3", "guest4"])));
    // A voice is no suggestion of one's own: three more may follow.
    for i in 0..3 { wait(&mut r, 15); wish(&mut r, 3, &other(i)).unwrap(); }
}

#[test]
fn taken_back_by_the_one_who_suggested_it() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    wish(&mut r, 3, ID).unwrap();
    let it = n(&r, 0);
    assert_eq!(cmd(&mut r, 4, json!({"do": "wish_back", "n": it})).unwrap_err(), "not_yours");
    cmd(&mut r, 2, json!({"do": "wish_back", "n": it})).unwrap();
    assert_eq!(list(&r)[0]["by"], json!([3]), "the other one still wants it");
    cmd(&mut r, 3, json!({"do": "wish_back", "n": it})).unwrap();
    assert!(list(&r).is_empty());
    assert_eq!(cmd(&mut r, 3, json!({"do": "wish_back", "n": it})).unwrap_err(), "unknown_wish");
    // What is decided is not taken back.
    wait(&mut r, 15);
    wish(&mut r, 2, ID).unwrap();
    let it = n(&r, 0);
    cmd(&mut r, 1, json!({"do": "wish_queue", "n": it})).unwrap();
    assert_eq!(cmd(&mut r, 2, json!({"do": "wish_back", "n": it})).unwrap_err(), "wish_decided");
}

#[test]
fn only_the_host_decides() {
    let mut r = room();
    r.set_role(5, StageRole::Dj).unwrap();
    r.set_role(6, StageRole::Operator).unwrap();
    wish(&mut r, 2, ID).unwrap();
    let it = n(&r, 0);
    for a in [2, 3, 5, 6] {
        for c in [json!({"do": "wish_queue", "n": it}), json!({"do": "wish_show", "n": it}), json!({"do": "wish_no", "n": it}), json!({"do": "wish_clear"}), json!({"do": "wishes", "on": false})] {
            assert_eq!(cmd(&mut r, a, c.clone()).unwrap_err(), "host_required", "{a} {c}");
        }
    }
    assert_eq!(state(&r, 0), "waiting");
    assert_eq!(cmd(&mut r, 9, json!({"do": "wish", "link": link(ID2)})).unwrap_err(), "not_joined");
}

#[test]
fn into_the_queue_onto_the_screen_or_not_tonight() {
    let mut r = room();
    r.screen_status(&status(&[], &[]), now());
    cmd(&mut r, 1, json!({"do": "add", "link": link(&other(1))})).unwrap();
    cmd(&mut r, 1, json!({"do": "add", "link": link(&other(2))})).unwrap();
    wish(&mut r, 2, ID).unwrap();
    wish(&mut r, 3, ID2).unwrap();
    wish(&mut r, 4, &other(4)).unwrap();
    r.screen_status(&status(&[], &[(ID, card("A song", 61.)), (ID2, card("Another", 0.))]), now());
    // To the end of the queue, with the title that is known.
    let it = n(&r, 0);
    cmd(&mut r, 1, json!({"do": "wish_queue", "n": it})).unwrap();
    assert_eq!((queue(&r).len(), queue(&r)[2]["id"].clone(), queue(&r)[2]["title"].clone(), queue(&r)[2]["poster"].clone()), (3, json!(ID), json!("A song"), json!(true)));
    assert_eq!(state(&r, 0), "queued");
    assert_eq!(cmd(&mut r, 1, json!({"do": "wish_queue", "n": it})).unwrap_err(), "wish_decided");
    // Onto the screen: after what is there, so that the rest of the queue follows it.
    let first = queue(&r)[0]["item"].clone();
    cmd(&mut r, 1, json!({"do": "show", "item": first})).unwrap();
    let it = n(&r, 1);
    cmd(&mut r, 1, json!({"do": "wish_show", "n": it})).unwrap();
    assert_eq!((queue(&r)[1]["id"].clone(), state(&r, 1).as_str()), (json!(ID2), "screen"));
    assert_eq!(r.snapshot()["screen_play"]["id"], ID2);
    assert_eq!(r.snapshot()["screen_play"]["poster"], true);
    // Taken off the screen: it has been shown.
    r.step();
    cmd(&mut r, 1, json!({"do": "stop"})).unwrap();
    assert_eq!(state(&r, 1), "done");
    // «Нет», and the same video is not asked again tonight.
    let it = n(&r, 2);
    cmd(&mut r, 1, json!({"do": "wish_no", "n": it})).unwrap();
    assert_eq!(state(&r, 2), "declined");
    assert_eq!(wish(&mut r, 5, &other(4)).unwrap_err(), "wish_declined");
    assert_eq!(wish(&mut r, 5, ID).unwrap_err(), "already_queued");
    // Removed from the queue unseen: done with, and it may be suggested again.
    let item = queue(&r).iter().find(|q| q["id"] == ID).unwrap()["item"].clone();
    cmd(&mut r, 1, json!({"do": "remove", "item": item})).unwrap();
    assert_eq!(state(&r, 0), "done");
    wish(&mut r, 5, ID).unwrap();
    assert_eq!(list(&r).iter().filter(|w| w["id"] == ID).count(), 1);
}

#[test]
fn a_host_who_cannot_take_it_loses_nothing() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    let it = n(&r, 0);
    for i in 0..20 { cmd(&mut r, 1, json!({"do": "add", "link": link(&other(i))})).unwrap(); }
    for what in ["wish_queue", "wish_show"] { assert_eq!(cmd(&mut r, 1, json!({"do": what, "n": it})).unwrap_err(), "queue_full"); }
    assert_eq!((state(&r, 0).as_str(), r.snapshot()["screen_play"].clone()), ("waiting", Value::Null));
    // The operator's camera has the screen: neither shown nor queued by that press.
    let item = queue(&r)[0]["item"].clone();
    cmd(&mut r, 1, json!({"do": "remove", "item": item})).unwrap();
    r.set_role(6, StageRole::Operator).unwrap();
    r.action(6, Action::RoleBroadcast).unwrap();
    assert_eq!(cmd(&mut r, 1, json!({"do": "wish_show", "n": it})).unwrap_err(), "screen_operator");
    assert_eq!((state(&r, 0).as_str(), queue(&r).len()), ("waiting", 19));
}

#[test]
fn a_link_the_host_brought_as_well_is_the_same_video() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    cmd(&mut r, 1, json!({"do": "add", "link": link(ID)})).unwrap();
    assert_eq!(state(&r, 0), "queued");
    assert_eq!(queue(&r).len(), 1);
}

#[test]
fn all_away_and_the_switch() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    wish(&mut r, 3, ID2).unwrap();
    cmd(&mut r, 1, json!({"do": "wish_clear"})).unwrap();
    assert!(list(&r).iter().all(|w| w["state"] == "declined"));
    cmd(&mut r, 1, json!({"do": "wishes", "on": false})).unwrap();
    assert_eq!(r.snapshot()["screen_wishes"]["on"], false);
    assert_eq!(wish(&mut r, 4, &other(1)).unwrap_err(), "wishes_closed");
    cmd(&mut r, 1, json!({"do": "wishes", "on": true})).unwrap();
    wish(&mut r, 4, &other(1)).unwrap();
}

#[test]
fn a_card_brings_title_length_and_picture_or_the_reason_why_not() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    wish(&mut r, 3, ID2).unwrap();
    let before = r.revision;
    let refused = FetchCard { error: "age_restricted".into(), ..Default::default() };
    let s = status(&[], &[(ID, card("A\u{7} title\n<b>of</b>   it", 61.5)), (ID2, refused)]);
    r.screen_status(&s, now());
    let row = list(&r)[0].clone();
    assert_eq!((row["title"].clone(), row["author"].clone(), row["duration"].clone(), row["poster"].clone()), (json!("A title <b>of</b> it"), json!("An author"), json!(61.5), json!(true)));
    assert_eq!((list(&r)[1]["state"].clone(), list(&r)[1]["error"].clone()), (json!("refused"), json!("age_restricted")));
    assert!(r.revision > before);
    let told = r.revision;
    r.screen_status(&s, now());
    assert_eq!(r.revision, told, "the same word again is no news");
    assert_eq!(wish(&mut r, 4, ID2).unwrap_err(), "wish_refused");
    let it = n(&r, 1);
    assert_eq!(cmd(&mut r, 1, json!({"do": "wish_queue", "n": it})).unwrap_err(), "wish_decided");
    assert_eq!(r.screen_cards(), vec![ID.to_string()], "a refused one is not asked for again");
    // A word nobody knows and a length out of all measure do not come through.
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    r.screen_status(&status(&[], &[(ID, FetchCard { title: "x".repeat(900), duration: f64::NAN, error: "<script>".into(), ..Default::default() })]), now());
    let row = list(&r)[0].clone();
    assert_eq!((row["state"].clone(), row["error"].clone(), row["duration"].clone(), row["title"].as_str().unwrap().len()), (json!("refused"), json!("failed"), json!(0.), 100));
}

#[test]
fn refused_after_the_host_took_it_and_the_guest_hears_why() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    let it = n(&r, 0);
    cmd(&mut r, 1, json!({"do": "wish_queue", "n": it})).unwrap();
    r.screen_status(&status(&[(ID, FetchVideo { state: "error".into(), error: "too_long".into(), ..Default::default() })], &[]), now());
    assert_eq!((state(&r, 0).as_str(), list(&r)[0]["error"].clone()), ("refused", json!("too_long")));
}

#[test]
fn the_queue_has_the_card_before_the_facts() {
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": link(ID)})).unwrap();
    assert_eq!((queue(&r)[0]["title"].clone(), queue(&r)[0]["poster"].clone()), (json!(""), json!(false)));
    r.screen_status(&status(&[(ID, FetchVideo { state: "resolving".into(), ..Default::default() })], &[(ID, card("From the card", 0.))]), now());
    assert_eq!((queue(&r)[0]["title"].clone(), queue(&r)[0]["poster"].clone(), queue(&r)[0]["state"].clone()), (json!("From the card"), json!(true), json!("preparing")));
    // The facts have the last word, and an older fetcher without cards changes nothing.
    r.screen_status(&status(&[(ID, ready(ID))], &[(ID, card("From the card", 0.))]), now());
    assert_eq!((queue(&r)[0]["title"].clone(), queue(&r)[0]["duration"].clone()), (json!(format!("Video {ID}")), json!(60.)));
    let told = r.revision;
    r.screen_status(&status(&[(ID, ready(ID))], &[(ID, card("From the card", 0.))]), now());
    assert_eq!(r.revision, told, "title and card do not take turns");
}

#[test]
fn who_leaves_keeps_theirs_and_who_is_put_out_does_not() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    wish(&mut r, 3, ID2).unwrap();
    r.leave(2).unwrap();
    assert_eq!((list(&r)[0]["by"].clone(), list(&r)[0]["who"].clone()), (json!([0]), json!(["guest2"])));
    r.join(22, "guest2".into()).unwrap();
    assert_eq!(list(&r)[0]["by"], json!([22]), "theirs again");
    let it = n(&r, 0);
    cmd(&mut r, 22, json!({"do": "wish_back", "n": it})).unwrap();
    assert_eq!(list(&r).len(), 1);
    r.action(1, serde_json::from_value(json!({"action": "quest", "command": {"do": "remove", "actor": 3, "reason": "test"}})).unwrap()).unwrap();
    let _ = r.leave(3);
    assert!(list(&r).is_empty());
}

#[test]
fn the_evening_over_they_are_gone_and_nothing_is_saved() {
    let mut r = room();
    wish(&mut r, 2, ID).unwrap();
    let saved = serde_json::to_value(r.saved()).unwrap();
    assert!(!saved.to_string().contains(ID), "saved as little as the queue is");
    // A save of an older world (the same thing: it never said a word of them) opens with none.
    let back = Room::restore(serde_json::from_value(saved).unwrap(), Arc::new(map()), 2).unwrap();
    assert_eq!(back.snapshot()["screen_wishes"], json!({"on": true, "list": []}));
    let _ = r.action(1, serde_json::from_value(json!({"action": "quest", "command": {"do": "reset"}})).unwrap());
    assert!(list(&r).is_empty());
}

#[test]
fn the_fetcher_is_asked_for_cards_beside_the_videos() {
    let dir = std::env::temp_dir().join(format!("red-wishes-{}", std::process::id()));
    let _ = std::fs::remove_dir_all(&dir);
    let mut engine = Engine::new(map());
    engine.attach_screen(dir.clone()).unwrap();
    let mut r = room();
    cmd(&mut r, 1, json!({"do": "add", "link": link(ID)})).unwrap();
    wish(&mut r, 2, ID2).unwrap();
    engine.rooms.insert("wishes".into(), r);
    let asked = |engine: &mut Engine, test: &dyn Fn(&Value) -> bool| {
        for _ in 0..100 {
            engine.screen_sync();
            let v: Value = std::fs::read(dir.join("requests.json")).ok().and_then(|b| serde_json::from_slice(&b).ok()).unwrap_or(Value::Null);
            if test(&v) { return v; }
            std::thread::sleep(std::time::Duration::from_millis(50));
        }
        panic!("not asked for");
    };
    // (An older fetcher reads `videos` alone, and so never downloads what is only suggested.)
    let v = asked(&mut engine, &|v| v["cards"] == json!([ID2]));
    assert_eq!((v["videos"].as_array().unwrap().len(), v["videos"][0]["id"].clone()), (1, json!(ID)));
    std::fs::write(dir.join("status.json"), json!({"alive": now(), "base": "http://127.0.0.1:1/screen/", "videos": {}, "cards": {ID2: {"title": "Told", "poster": true, "more": 1}}}).to_string()).unwrap();
    for _ in 0..100 { engine.screen_sync(); if list(&engine.rooms["wishes"])[0]["title"] == "Told" { break; } std::thread::sleep(std::time::Duration::from_millis(50)); }
    assert_eq!(list(&engine.rooms["wishes"])[0]["title"], "Told");
    let it = n(&engine.rooms["wishes"], 0);
    cmd(engine.rooms.get_mut("wishes").unwrap(), 1, json!({"do": "wish_no", "n": it})).unwrap();
    asked(&mut engine, &|v| v["cards"].is_null() && v["videos"].is_array());
    let _ = std::fs::remove_dir_all(&dir);
}
