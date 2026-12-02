use red_native_world::world::{Action,Input,Map,Room,StageRole};
use std::sync::Arc;
fn room()->Room {let m=Map::read(include_bytes!("../data/cabaret.json")).unwrap();let mut r=Room::new("roles".into(),Arc::new(m),1).unwrap();r.open=true;for a in 1..=3{r.join(a,format!("guest{a}")).unwrap();}r}
#[test] fn roles_are_admin_only_and_guest_actions_fail(){let mut r=room();assert!(r.action(1,Action::RolePrimary).is_err());assert!(r.action(1,Action::RoleFlight).is_err());assert!(r.action(1,Action::RoleBroadcast).is_err());assert!(serde_json::from_str::<Action>(r#"{"action":"role","role":"operator"}"#).is_err());assert!(r.set_role(999,StageRole::Operator).is_err());}
#[test] fn screen_exclusive_and_revocation_releases_it(){let mut r=room();r.set_role(1,StageRole::Operator).unwrap();r.set_role(2,StageRole::Operator).unwrap();r.action(1,Action::RoleBroadcast).unwrap();assert!(r.action(2,Action::RoleBroadcast).is_err());assert_eq!(r.snapshot()["stage_roles"]["broadcast"],1);r.set_role(1,StageRole::Guest).unwrap();r.action(2,Action::RoleBroadcast).unwrap();r.leave(2).unwrap();assert_eq!(r.snapshot()["stage_roles"]["broadcast"],0);}
#[test] fn flight_is_bounded_stops_on_stale_input_and_revokes(){let mut r=room();r.set_role(1,StageRole::Operator).unwrap();r.action(1,Action::RolePrimary).unwrap();r.action(1,Action::RoleFlight).unwrap();let before=r.snapshot()["players"][0]["position"][1].as_f64().unwrap();r.input(1,Input{seq:1,vertical:1.,..Default::default()}).unwrap();for _ in 0..30{r.step();}let middle=r.snapshot()["players"][0]["position"][1].as_f64().unwrap();assert!(middle>before+0.5&&middle<before+2.);for _ in 0..30{r.step();}assert_eq!(r.snapshot()["players"][0]["position"][1].as_f64().unwrap(),middle);r.set_role(1,StageRole::Guest).unwrap();assert_eq!(r.snapshot()["players"][0]["role"]["flying"],false);assert_eq!(r.snapshot()["players"][0]["role"]["hidden"],false);assert!((r.snapshot()["players"][0]["position"][1].as_f64().unwrap()-before).abs()<0.01);}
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
