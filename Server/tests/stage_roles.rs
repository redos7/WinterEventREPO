use red_native_world::world::{Action,Input,Map,Room,StageRole};
use std::sync::Arc;
fn room()->Room {let m=Map::read(include_bytes!("../data/cabaret.json")).unwrap();let mut r=Room::new("roles".into(),Arc::new(m),1).unwrap();r.open=true;for a in 1..=3{r.join(a,format!("guest{a}")).unwrap();}r}
#[test] fn roles_are_admin_only_and_guest_actions_fail(){let mut r=room();assert!(r.action(1,Action::RolePrimary).is_err());assert!(r.action(1,Action::RoleFlight).is_err());assert!(r.action(1,Action::RoleBroadcast).is_err());assert!(serde_json::from_str::<Action>(r#"{"action":"role","role":"operator"}"#).is_err());assert!(r.set_role(999,StageRole::Operator).is_err());}
#[test] fn screen_exclusive_and_revocation_releases_it(){let mut r=room();r.set_role(1,StageRole::Operator).unwrap();r.set_role(2,StageRole::Operator).unwrap();r.action(1,Action::RoleBroadcast).unwrap();assert!(r.action(2,Action::RoleBroadcast).is_err());assert_eq!(r.snapshot()["stage_roles"]["broadcast"],1);r.set_role(1,StageRole::Guest).unwrap();r.action(2,Action::RoleBroadcast).unwrap();r.leave(2).unwrap();assert_eq!(r.snapshot()["stage_roles"]["broadcast"],0);}
#[test] fn flight_is_bounded_stops_on_stale_input_and_revokes(){let mut r=room();r.set_role(1,StageRole::Operator).unwrap();r.action(1,Action::RolePrimary).unwrap();r.action(1,Action::RoleFlight).unwrap();let before=r.snapshot()["players"][0]["position"][1].as_f64().unwrap();r.input(1,Input{seq:1,vertical:1.,..Default::default()}).unwrap();for _ in 0..red_native_world::TICK_HZ{r.step();}let middle=r.snapshot()["players"][0]["position"][1].as_f64().unwrap();assert!(middle>before+0.5&&middle<before+2.);for _ in 0..red_native_world::TICK_HZ{r.step();}assert_eq!(r.snapshot()["players"][0]["position"][1].as_f64().unwrap(),middle);r.set_role(1,StageRole::Guest).unwrap();assert_eq!(r.snapshot()["players"][0]["role"]["flying"],false);assert_eq!(r.snapshot()["players"][0]["role"]["hidden"],false);assert!((r.snapshot()["players"][0]["position"][1].as_f64().unwrap()-before).abs()<0.01);}
#[test] fn dj_place_is_exclusive_and_other_players_stay_put(){let mut r=room();r.set_role(1,StageRole::Dj).unwrap();r.set_role(2,StageRole::Dj).unwrap();let before=r.snapshot()["players"][2]["position"].clone();r.action(1,Action::RolePrimary).unwrap();assert!(r.action(2,Action::RolePrimary).is_err());assert_eq!(r.snapshot()["players"][2]["position"],before);r.action(1,Action::RolePrimary).unwrap();r.action(2,Action::RolePrimary).unwrap();}
#[test] fn dj_stands_on_the_stage_beside_the_microphone(){
    let mut r=room();r.set_role(1,StageRole::Dj).unwrap();r.action(1,Action::RolePrimary).unwrap();
    for _ in 0..90 {r.step();}
    let snap=r.snapshot();let p=&snap["players"][0];let at:Vec<f64>=p["position"].as_array().unwrap().iter().map(|v|v.as_f64().unwrap()).collect();
    let desk:Vec<f64>=snap["stage_roles"]["dj_position"].as_array().unwrap().iter().map(|v|v.as_f64().unwrap()).collect();
    let origin:Vec<f64>=snap["map"]["origin"].as_array().unwrap().iter().map(|v|v.as_f64().unwrap()).collect();
    assert_eq!(p["role"]["at_desk"],true);
    assert!((at[0]-desk[0]).abs()<0.05&&(at[2]-desk[2]).abs()<0.05,"the DJ stays where the desk is: {at:?} vs {desk:?}");
    // Feet on the deck (0.47 m above the hall floor), not fallen through it or left hanging above it.
    let feet=at[1]-origin[1]-0.85;assert!((feet-0.47).abs()<0.06,"feet at {feet:.3} m");
    // Inside the deck, clear of the microphone at the centre.
    let (x,z)=(at[0]-origin[0],at[2]-origin[2]);assert!(x>-3.4&&x< -1.2&&z>4.6&&z<6.9,"on the left of the deck: {x:.2},{z:.2}");
}
#[test] fn host_cannot_take_microphone_from_across_map(){let mut r=room();r.set_role(1,StageRole::Host).unwrap();assert_eq!(r.action(1,Action::RolePrimary).unwrap_err(),"out_of_reach");assert_eq!(r.snapshot()["stage_roles"]["microphone"],0);}
#[test] fn flight_limits_and_untrusted_camera_input(){
 let mut r=room();r.set_role(1,StageRole::Operator).unwrap();r.action(1,Action::RoleFlight).unwrap();
 assert!(r.input(1,Input{seq:1,vertical:2.,..Default::default()}).is_err());
 assert!(r.input(1,Input{seq:1,fov:180.,..Default::default()}).is_err());
 for seq in 1..=1200 {r.input(1,Input{seq,vertical:1.,direction:[1.,0.],crouch:true,..Default::default()}).unwrap();r.step();}
 let s=r.snapshot();let p=&s["players"][0];let x=p["position"][0].as_f64().unwrap();let y=p["position"][1].as_f64().unwrap();
 assert!(x<=s["map"]["origin"][0].as_f64().unwrap()+s["map"]["bounds"][2].as_f64().unwrap()-0.299);
 assert!(y<=s["map"]["origin"][1].as_f64().unwrap()+65.001);assert_eq!(p["crouched"],false);
 r.set_role(1,StageRole::Guest).unwrap();assert!(r.action(1,Action::RoleFlight).is_err());assert!(r.action(1,Action::RoleBroadcast).is_err());
}
#[test] fn microphone_exclusive_disconnect_and_late_join(){
 let mut map=Map::read(include_bytes!("../data/cabaret.json")).unwrap();map.arrivals=vec![[0.,1.2,5.6],[1.,1.2,5.6],[-1.,1.2,5.6]];
 let mut r=Room::new("mic".into(),Arc::new(map),1).unwrap();r.open=true;r.join(1,"host1".into()).unwrap();r.join(2,"host2".into()).unwrap();
 r.set_role(1,StageRole::Host).unwrap();r.set_role(2,StageRole::Host).unwrap();r.action(1,Action::RolePrimary).unwrap();
 assert_eq!(r.action(2,Action::RolePrimary).unwrap_err(),"microphone_occupied");r.join(3,"late".into()).unwrap();assert_eq!(r.snapshot()["stage_roles"]["microphone"],1);
 r.leave(1).unwrap();r.action(2,Action::RolePrimary).unwrap();r.set_role(2,StageRole::Guest).unwrap();assert_eq!(r.snapshot()["stage_roles"]["microphone"],0);
}
// 2.19: the DJ desk says what the hall hears; the booth everybody sees shows it.
fn track(title:&str,decks:u8,fader:u8)->Action{Action::DjTrack{title:title.into(),decks,fader}}
#[test] fn dj_track_only_from_the_dj_at_the_desk(){
 let mut r=room();assert_eq!(r.snapshot()["stage_roles"]["dj_track"],serde_json::Value::Null,"the key is there (a client tells the feature by it), empty");
 assert_eq!(r.action(1,track("Song",1,0)).unwrap_err(),"dj_required");
 r.set_role(1,StageRole::Dj).unwrap();assert_eq!(r.action(1,track("Song",1,0)).unwrap_err(),"dj_desk_required");
 r.action(1,Action::RolePrimary).unwrap();let before=r.revision;r.action(1,track("  Song  ",1,0)).unwrap();assert!(r.revision>before);
 let t=&r.snapshot()["stage_roles"]["dj_track"];assert_eq!(t["title"],"Song");assert_eq!(t["actor"],1);assert_eq!(t["decks"],1);assert_eq!(t["fader"],0);
 // Leaving the desk, losing the role and leaving the room each take the title down.
 r.action(1,Action::RolePrimary).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"],serde_json::Value::Null);
 r.action(1,Action::RolePrimary).unwrap();for _ in 0..red_native_world::TICK_HZ+1{r.step();}r.action(1,track("Song",1,0)).unwrap();r.set_role(1,StageRole::Guest).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"],serde_json::Value::Null);
 r.set_role(1,StageRole::Dj).unwrap();r.action(1,Action::RolePrimary).unwrap();for _ in 0..red_native_world::TICK_HZ+1{r.step();}r.action(1,track("Song",1,0)).unwrap();r.leave(1).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"],serde_json::Value::Null);
}
#[test] fn dj_track_is_bounded(){
 let mut r=room();r.set_role(1,StageRole::Dj).unwrap();r.action(1,Action::RolePrimary).unwrap();
 let long:String="я".repeat(red_native_world::world::DJ_TITLE_CHARS);r.action(1,track(&long,1,0)).unwrap();
 assert_eq!(r.snapshot()["stage_roles"]["dj_track"]["title"].as_str().unwrap().chars().count(),80,"80 letters of any alphabet fit (chars, not bytes)");
 for _ in 0..red_native_world::TICK_HZ+1{r.step();}
 assert_eq!(r.action(1,track(&(long.clone()+"я"),1,0)).unwrap_err(),"title_too_long");
 assert_eq!(r.action(1,track("one\ntwo",1,0)).unwrap_err(),"invalid_title");
 assert_eq!(r.action(1,track("evil\u{202e}txt",1,0)).unwrap_err(),"invalid_title");
 assert_eq!(r.action(1,track("Song",4,0)).unwrap_err(),"invalid_dj_track");
 assert_eq!(r.action(1,track("Song",1,101)).unwrap_err(),"invalid_dj_track");
 assert!(serde_json::from_str::<Action>(r#"{"action":"dj_track","title":"x","volume":3}"#).is_err(),"unknown fields refused");
 match serde_json::from_str::<Action>(r#"{"action":"dj_track","title":"x"}"#).unwrap(){Action::DjTrack{decks,fader,..}=>assert_eq!((decks,fader),(0,0)),_=>panic!()}
}
#[test] fn dj_track_is_rate_limited_but_silence_always_goes(){
 let mut r=room();r.set_role(1,StageRole::Dj).unwrap();r.action(1,Action::RolePrimary).unwrap();
 r.action(1,track("First",1,0)).unwrap();let rev=r.revision;
 // The same state again is no change and no revision.
 r.action(1,track("First",1,0)).unwrap();assert_eq!(r.revision,rev);
 assert_eq!(r.action(1,track("First",3,40)).unwrap_err(),"dj_track_rate");
 for _ in 1..red_native_world::TICK_HZ{r.step();}assert_eq!(r.action(1,track("First",3,40)).unwrap_err(),"dj_track_rate");
 r.step();r.action(1,track("First",3,40)).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"]["fader"],40);
 // Stopping is never refused, however soon.
 r.action(1,track("",0,0)).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"],serde_json::Value::Null);
 let rev=r.revision;r.action(1,track("",0,0)).unwrap();assert_eq!(r.revision,rev,"silence twice is one change");
 // A stop does not open a way round the limit: the next title waits its second too.
 assert_eq!(r.action(1,track("Second",2,100)).unwrap_err(),"dj_track_rate");for _ in 0..red_native_world::TICK_HZ{r.step();}r.action(1,track("Second",2,100)).unwrap();assert_eq!(r.snapshot()["stage_roles"]["dj_track"]["title"],"Second");
}

#[test]
fn fireworks_are_a_single_host_cue_shared_with_late_arrivals() {
    let mut r = room();
    let launch = || serde_json::from_str::<Action>(r#"{"action":"quest","command":{"do":"fireworks"}}"#).unwrap();
    let until = |r: &Room| r.snapshot()["stage_roles"]["fireworks_until"].as_u64().unwrap();
    assert_eq!(until(&r), 0);
    r.set_role(2, StageRole::Dj).unwrap();
    r.set_role(3, StageRole::Operator).unwrap();
    for actor in 1..=3 {
        assert_eq!(r.action(actor, launch()).unwrap_err(), "host_required");
    }
    r.set_role(1, StageRole::Host).unwrap();
    r.step();
    r.action(1, launch()).unwrap();
    let end = 1 + red_native_world::ticks(16.);
    assert_eq!(until(&r), end);
    r.set_role(1, StageRole::Guest).unwrap();
    assert_eq!(r.action(1, launch()).unwrap_err(), "host_required");
    r.join(4, "late".into()).unwrap();
    r.set_role(4, StageRole::Host).unwrap();
    for _ in 1..end - 1 { r.step(); }
    assert_eq!(r.action(4, launch()).unwrap_err(), "fireworks_running");
    assert_eq!(until(&r), end);
    r.step();
    r.action(4, launch()).unwrap();
    assert_eq!(until(&r), end + red_native_world::ticks(16.));
    let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    let restored = Room::restore(r.saved(), Arc::new(map), 2).unwrap();
    assert_eq!(until(&restored), 0);
}

#[test]
fn fireworks_duration_is_bounded_and_locked_for_the_entire_show() {
    let mut r = room();
    let launch = |seconds: u8| serde_json::from_value::<Action>(serde_json::json!({
        "action":"quest", "command":{"do":"fireworks", "seconds":seconds}
    })).unwrap();
    assert_eq!(r.snapshot()["stage_roles"]["fireworks_seconds"], 16);
    assert_eq!(r.action(1, launch(60)).unwrap_err(), "host_required");
    r.set_role(1, StageRole::Host).unwrap();
    for seconds in [0, 7, 61, 255] {
        assert_eq!(r.action(1, launch(seconds)).unwrap_err(), "fireworks_duration");
    }
    assert_eq!(r.snapshot()["stage_roles"]["fireworks_until"], 0);
    r.action(1, launch(8)).unwrap();
    let first = red_native_world::ticks(8.);
    for _ in 0..first-1 { r.step(); }
    assert_eq!(r.action(1, launch(60)).unwrap_err(), "fireworks_running");
    r.join(4, "late".into()).unwrap();
    let state = r.snapshot();
    assert_eq!(state["stage_roles"]["fireworks_seconds"], 8);
    assert_eq!(state["stage_roles"]["fireworks_until"], first);
    r.step();
    r.action(1, launch(60)).unwrap();
    let state = r.snapshot();
    assert_eq!(state["stage_roles"]["fireworks_seconds"], 60);
    assert_eq!(state["stage_roles"]["fireworks_until"], first + red_native_world::ticks(60.));
}

/// (2.34.30, button audit R-3) A switch sent as a state holds when it is sent twice; the flips of older clients still flip.
#[test] fn role_set_is_a_state_and_the_old_flips_still_flip(){
    let mut r=room();
    let set=|r:&mut Room,actor:i32,what:&str,on:bool|r.action(actor,serde_json::from_value::<Action>(serde_json::json!({"action":"quest","command":{"do":"role_set","what":what,"on":on}})).unwrap());
    let role=|r:&Room,i:usize|r.snapshot()["players"][i]["role"].clone();
    assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&serde_json::json!("role_set")));
    for what in ["primary","flight","broadcast"]{for on in [true,false]{assert!(set(&mut r,1,what,on).is_err(),"a guest has no switches");}}
    r.set_role(1,StageRole::Operator).unwrap();
    for on in [true,true,false,false,true]{
        set(&mut r,1,"primary",on).unwrap();assert_eq!(role(&r,0)["hidden"],on);
        set(&mut r,1,"flight",on).unwrap();assert_eq!(role(&r,0)["flying"],on);
        set(&mut r,1,"broadcast",on).unwrap();assert_eq!(r.snapshot()["stage_roles"]["broadcast"],if on{1}else{0});
    }
    // An older client's flips.
    r.action(1,Action::RoleFlight).unwrap();assert_eq!(role(&r,0)["flying"],false);
    r.action(1,Action::RolePrimary).unwrap();assert_eq!(role(&r,0)["hidden"],false);
    r.action(1,Action::RoleBroadcast).unwrap();assert_eq!(r.snapshot()["stage_roles"]["broadcast"],0);
    // Somebody else's picture is not taken off by asking for mine to be off.
    r.set_role(2,StageRole::Operator).unwrap();set(&mut r,2,"broadcast",true).unwrap();
    set(&mut r,1,"broadcast",false).unwrap();assert_eq!(r.snapshot()["stage_roles"]["broadcast"],2);
    assert!(set(&mut r,1,"broadcast",true).is_err());
    // The DJ: to the desk twice is at the desk.
    r.set_role(3,StageRole::Dj).unwrap();for _ in 0..2{set(&mut r,3,"primary",true).unwrap();}assert_eq!(role(&r,2)["at_desk"],true);
    assert!(set(&mut r,3,"flight",true).is_err());
    for _ in 0..2{set(&mut r,3,"primary",false).unwrap();}assert_eq!(role(&r,2)["at_desk"],false);
}

#[test]
fn jury_has_no_stage_powers() {
    let mut r = room();
    r.set_role(1, StageRole::Jury).unwrap();
    assert_eq!(r.snapshot()["players"][0]["role"]["kind"], "jury");
    assert_eq!(r.action(1, Action::RolePrimary).unwrap_err(), "role_required");
    assert_eq!(r.action(1, Action::RoleFlight).unwrap_err(), "operator_required");
    assert_eq!(r.action(1, Action::RoleBroadcast).unwrap_err(), "operator_required");
    let role: StageRole = serde_json::from_str("\"jury\"").unwrap();
    assert_eq!(role, StageRole::Jury, "the admin panel's word for it");
}
