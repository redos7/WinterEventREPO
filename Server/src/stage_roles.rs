// Trusted control commands assign roles; player actions cannot assign them.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all="snake_case")]
pub enum StageRole { #[default] Guest, Dj, Operator, Host, Jury, Bartender }
impl StageRole {
    /// Takes part in the evening's rooms, teams and games. The jury plays like the guests between songs, a bartender whenever he is not at the bar (bar.rs).
    pub fn plays(self) -> bool { matches!(self, Self::Guest | Self::Jury | Self::Bartender) }
}
/// (2.34.30) What `role_set` sets: the role's own switch (the operator unseen, the DJ at the desk, the host holding the
/// microphone), the operator's flight, the operator's picture on the stage screen.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Deserialize)]
#[serde(rename_all="snake_case")]
pub enum RoleSwitch { Primary, Flight, Broadcast }
#[derive(Clone, Debug, Default, Serialize)]
struct StageRoleState {
    kind: StageRole,
    hidden: bool,
    flying: bool,
    at_desk: bool,
    // Operator: the player this camera keeps station behind, 0 for free flight.
    follow: i32,
    // That player's `warp` when the camera took station: a change is the server putting them
    // somewhere else, which the camera does not follow (see `Room::step`).
    #[serde(skip)]
    follow_warp: u32,
    #[serde(skip)]
    return_position: Option<Vector>,
    // Host (2.30, host_visit.rs): the quest room the host is looking in on, if any.
    #[serde(skip_serializing_if="Option::is_none")]
    visit: Option<usize>,
}
// What the DJ at the desk is playing, for the hall to see (Action::DjTrack). The DJ's client says it; the music
// itself goes by voice. Kept bounded: the title is shown on everybody's booth, and each change is a revision.
#[derive(Clone, Debug, Serialize)]
pub struct DjTrack {
    actor: i32,
    title: String,
    decks: u8,
    fader: u8,
}
pub const DJ_TITLE_CHARS: usize = 80;
// One change a second (TICK_HZ ticks) is plenty for a title and a crossfader seen across the hall; the client
// sends the latest at most that often and puts right what was refused on its next send.
const DJ_TRACK_TICKS: u64 = crate::TICK_HZ as u64;
// How far from the desk's spot a DJ is heard through the hall's speakers (the mod's StageRoles.Amplified).
const DJ_REACH: f32 = 1.5;
// On the stage, audience's left of the microphone, behind the booth and facing the hall.
// (The deck's top is 0.47 m; a standing body's centre is 0.85 m above its feet.)
const DJ_POSITION: [f32;3] = [-2.2,1.32,5.85];
impl Room {
    fn role_clear(&self, actor:i32, pos:Vector) -> bool {
        self.players.iter().all(|(id,p)| *id==actor || {
            let d=self.physics.bodies[p.body].translation()-pos;
            d.x*d.x+d.z*d.z>=0.7*0.7
        })
    }
    // A role returns on foot in the estate. The library and other hidden floors
    // require the doorway flag, which the move clears. Never save those coordinates
    // as a landing spot or restore access to a gate that may since have closed.
    fn role_anchor(&self, actor: i32) -> Option<Vector> {
        let p = &self.players[&actor];
        if p.role.visit.is_some() || p.role.flying {
            return p.role.return_position; // Keep the first departure across visits and camera jumps.
        }
        (!p.in_doorway() && p.seat.is_none() && !self.activities.riding(&actor))
            .then(|| self.physics.bodies[p.body].translation())
    }
    fn role_return_point(&self,actor:i32) -> Result<Vector> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if let Some(pos)=p.role.return_position { if self.role_clear(actor,pos)&&!self.beyond(pos) {return Ok(pos);} }
        self.map.arrivals.iter().map(|v|self.map.point(*v)+Vector::Y*0.4)
            .find(|v|self.role_clear(actor,*v)).ok_or("no_spawn".into())
    }
    fn role_move(&mut self,actor:i32,pos:Vector,flying:bool) {
        let p=self.players.get_mut(&actor).unwrap();
        if let Some(s)=p.seat.take(){self.seats[s]=0;}
        self.activities.detach(actor);
        if p.tumble.is_some(){crate::world::untumble(p,&mut self.physics);}
        p.crouched=false;p.crawling=false;p.motor=Default::default();p.input=None;p.jump_pending=false;p.jump_held=false;p.jump_buffer=0.;p.tumble_pending=false;p.grab=None;
        // Landing always happens in the estate: an operator does not materialise inside a quest room.
        if !flying {p.wing=None;p.mine=false;}
        // A camera that jumps or lands follows nobody: taking off again later must not snap it back to
        // whoever it was behind before (role_follow sets the station again after its jump).
        p.role.follow=0;
        p.warp=p.warp.wrapping_add(1);
        (p.high, p.aloft_now, p.gliding) = (false, false, false);
        let rb=&mut self.physics.bodies[p.body];
        rb.set_body_type(if flying {RigidBodyType::KinematicPositionBased}else{RigidBodyType::Dynamic},true);
        rb.set_rotation(Rotation::IDENTITY, true);
        rb.set_translation(pos,true);rb.set_linvel(Vector::ZERO,true);
        crate::world::reshape(p,&mut self.physics,crate::world::standing());
        self.physics.colliders[p.collider].set_enabled(!flying);
    }
    pub fn set_role(&mut self,actor:i32,role:StageRole)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind==role{return Ok(());}
        if role==StageRole::Bartender&&!bar_on(){return Err("bar_closed".into());}
        if role==StageRole::Bartender&&self.bartenders()>=BARTENDERS{return Err("bartenders_full".into());}
        if role==StageRole::Host{self.jail_release(actor,"freed");}
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.visit.is_some(){self.role_back(actor)?;}
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.flying||p.role.at_desk {
            let pos=self.role_return_point(actor)?;self.role_move(actor,pos,false);
        }
        if self.broadcast==actor{self.broadcast=0;}
        if self.microphone_owner==actor{self.microphone_owner=0;}
        if self.dj_track.as_ref().is_some_and(|t|t.actor==actor){self.dj_track=None;}
        let p=self.players.get_mut(&actor).unwrap();
        let was=p.role.kind;
        p.role=StageRoleState{kind:role,..Default::default()};
        if !costume_allowed(p.costume,role) { p.costume=1; }
        if was==StageRole::Jury||role==StageRole::Jury{self.karaoke_drop_vote(actor);}
        self.party_check_host();
        self.revision+=1;Ok(())
    }
    /// The switch as it should be, not «the other way»: a second press of the same button, or a repeated packet,
    /// changes nothing. The role checks are the flips' own.
    pub(crate) fn role_set(&mut self,actor:i32,what:RoleSwitch,on:bool)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        let kind=p.role.kind;
        let now=match (what,kind) {
            (RoleSwitch::Primary,StageRole::Operator)=>p.role.hidden,
            (RoleSwitch::Primary,StageRole::Dj)=>p.role.at_desk,
            (RoleSwitch::Primary,StageRole::Host)=>self.microphone_owner==actor,
            (RoleSwitch::Primary,StageRole::Guest|StageRole::Jury|StageRole::Bartender)=>return Err("role_required".into()),
            (_,k) if k!=StageRole::Operator=>return Err("operator_required".into()),
            (RoleSwitch::Flight,_)=>p.role.flying,
            (RoleSwitch::Broadcast,_)=>self.broadcast==actor,
        };
        if now==on{return Ok(());}
        match what {
            RoleSwitch::Primary=>self.role_primary(actor),
            RoleSwitch::Flight=>self.role_flight(actor),
            RoleSwitch::Broadcast=>self.role_broadcast(actor),
        }
    }
    fn role_primary(&mut self,actor:i32)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        match p.role.kind {
            StageRole::Guest|StageRole::Jury|StageRole::Bartender=>return Err("role_required".into()),
            StageRole::Operator=>{self.players.get_mut(&actor).unwrap().role.hidden=!p.role.hidden;},
            StageRole::Dj=>{
                let active=p.role.at_desk;
                let previous=self.role_anchor(actor);
                let pos=if active {self.role_return_point(actor)?} else {self.map.point(DJ_POSITION)};
                if !self.role_clear(actor,pos){return Err("dj_place_occupied".into());}
                self.role_move(actor,pos,false);
                let role=&mut self.players.get_mut(&actor).unwrap().role;
                role.at_desk=!active;role.return_position=if active {None}else{previous};
                // Away from the desk the hall hears no music: nothing is said to be playing.
                if active&&self.dj_track.as_ref().is_some_and(|t|t.actor==actor){self.dj_track=None;}
            },
            StageRole::Host=>{
                if self.microphone_owner==actor {self.microphone_owner=0;}
                else {
                    if self.microphone_owner!=0{return Err("microphone_occupied".into());}
                    if self.physics.bodies[p.body].translation().distance(self.map.point(self.map.microphone))>2.8{return Err("out_of_reach".into());}
                    self.microphone_owner=actor;
                }
            }
        }
        self.revision+=1;Ok(())
    }
    fn role_flight(&mut self,actor:i32)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind!=StageRole::Operator{return Err("operator_required".into());}
        let flying=p.role.flying;
        let previous=self.role_anchor(actor);
        let pos=if flying {self.role_return_point(actor)?}else{self.physics.bodies[p.body].translation()};
        self.role_move(actor,pos,!flying);
        let role=&mut self.players.get_mut(&actor).unwrap().role;
        role.flying=!flying;role.return_position=if flying {None}else{previous};
        self.revision+=1;Ok(())
    }
    /// Operator camera: jump to a player wherever they are (the wing included).
    fn role_goto(&mut self,actor:i32,target:i32)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind!=StageRole::Operator{return Err("operator_required".into());}
        if target==actor{return Err("invalid_target".into());}
        let other=self.players.get(&target).ok_or("target_not_joined")?;
        let (wing,mine)=(other.wing,other.mine);
        let yaw=other.input.as_ref().map_or(0.,|i|i.yaw);
        let pos=self.physics.bodies[other.body].translation()+Rotation::from_rotation_y(yaw.to_radians())*Vector::new(0.,0.,-2.)+Vector::Y*0.9;
        let previous=self.role_anchor(actor);
        self.role_move(actor,pos,true);
        let p=self.players.get_mut(&actor).unwrap();
        p.wing=wing;p.mine=mine;p.role.flying=true;p.role.follow=0;
        p.role.return_position=previous;
        self.revision+=1;Ok(())
    }
    fn role_follow(&mut self,actor:i32,target:i32)->Result<()> {
        if target==0 {
            let p=self.players.get_mut(&actor).ok_or("not_joined")?;
            if p.role.kind!=StageRole::Operator{return Err("operator_required".into());}
            p.role.follow=0;self.revision+=1;return Ok(());
        }
        self.role_goto(actor,target)?;
        let warp=self.players[&target].warp;
        let role=&mut self.players.get_mut(&actor).unwrap().role;
        role.follow=target;role.follow_warp=warp;
        Ok(())
    }
    fn role_broadcast(&mut self,actor:i32)->Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind!=StageRole::Operator{return Err("operator_required".into());}
        if self.broadcast!=0&&self.broadcast!=actor{return Err("screen_occupied".into());}
        // The host's video has the screen (screen_video.rs) until it is taken off.
        if self.broadcast!=actor&&self.screen_busy(){return Err("screen_video".into());}
        self.broadcast=if self.broadcast==actor{0}else{actor};
        self.revision+=1;Ok(())
    }
    fn dj_track(&mut self,actor:i32,title:String,decks:u8,fader:u8)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind!=StageRole::Dj{return Err("dj_required".into());}
        // A title is one line of text: control characters (a newline, a bidi override) are refused, not cleaned.
        let title=title.trim().to_string();
        if title.chars().count()>DJ_TITLE_CHARS{return Err("title_too_long".into());}
        if title.chars().any(|c|c.is_control()||('\u{202a}'..='\u{202e}').contains(&c)||('\u{2066}'..='\u{2069}').contains(&c)){return Err("invalid_title".into());}
        if decks>3||fader>100{return Err("invalid_dj_track".into());}
        if title.is_empty(){
            // Silence is always accepted, wherever the DJ is: the hall must not go on showing a track that has stopped.
            if self.dj_track.as_ref().is_some_and(|t|t.actor==actor){self.dj_track=None;self.revision+=1;}
            return Ok(());
        }
        // At the desk: put there (F, E at the booth), or standing within its reach, as the clients amplify a DJ.
        let near=(self.physics.bodies[p.body].translation()-self.map.point(DJ_POSITION)).length()<DJ_REACH;
        if !p.role.at_desk&&!near{return Err("dj_desk_required".into());}
        if let Some(t)=&self.dj_track{if t.actor==actor&&t.title==title&&t.decks==decks&&t.fader==fader{return Ok(());}}
        if self.dj_track_at.is_some_and(|at|self.tick<at+DJ_TRACK_TICKS){return Err("dj_track_rate".into());}
        self.dj_track=Some(DjTrack{actor,title,decks,fader});self.dj_track_at=Some(self.tick);
        self.revision+=1;Ok(())
    }
}
#[cfg(test)]
mod dj_track_regression {
    use super::*;
    use std::sync::Arc;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("dj-track".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=2 { r.join(a, format!("dj{a}")).unwrap(); r.set_role(a, StageRole::Dj).unwrap(); }
        r
    }
    fn stand(r: &mut Room, actor: i32, offset: Vector) {
        let pos = r.map.point(DJ_POSITION) + offset;
        let body = &mut r.physics.bodies[r.players[&actor].body];
        body.set_translation(pos, true);
        body.set_linvel(Vector::ZERO, true);
    }
    fn track(title: &str) -> Action { Action::DjTrack { title: title.into(), decks: 1, fader: 0 } }
    #[test]
    fn a_dj_who_walked_up_to_the_desk_is_shown_and_silence_comes_from_anywhere() {
        let mut r = room();
        // Walked up, not put there (no F): the clients amplify a DJ within reach of the desk, so the hall is told too.
        stand(&mut r, 1, Vector::new(0., 0., -0.6));
        assert!(!r.players[&1].role.at_desk);
        r.action(1, track("Walked up")).unwrap();
        assert_eq!(r.snapshot()["stage_roles"]["dj_track"]["title"], "Walked up");
        // Another DJ out of reach is refused, and their silence does not take the first one's title down.
        stand(&mut r, 2, Vector::new(3., 0., -3.));
        assert_eq!(r.action(2, track("Mine")).unwrap_err(), "dj_desk_required");
        r.action(2, track("")).unwrap();
        assert_eq!(r.snapshot()["stage_roles"]["dj_track"]["title"], "Walked up");
        // Walked away, the DJ's own silence is still taken.
        stand(&mut r, 1, Vector::new(4., 0., -4.));
        r.action(1, track("")).unwrap();
        assert_eq!(r.snapshot()["stage_roles"]["dj_track"], serde_json::Value::Null);
    }
}

/// Guest additions follow the existing staff IDs so saved outfits keep their roles.
pub(crate) fn costume_allowed(preset:u8, role:StageRole)->bool {
    match preset {
        0..=10 | 29..=43 | 45..=49 | GRINCH_PRESET | MOROZ_PRESET | MAIDEN_PRESET => true,
        11..=13 | 20..=21 | 26 => role == StageRole::Dj,
        14..=16 | 22..=23 | 27 => role == StageRole::Operator,
        17..=19 | 24..=25 | 28 => role == StageRole::Host,
        BARTENDER_BLACK | BARTENDER_WINE => role == StageRole::Bartender,
        _ => false,
    }
}

#[cfg(test)]
mod staff_wardrobe_tests {
    use super::*;
    use std::sync::Arc;
    #[test]
    fn staff_costumes_require_exact_role_and_are_removed_on_role_change() {
        let map=Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut room=Room::new("wardrobe".into(),map,1).unwrap();room.open=true;room.join(1,"staff".into()).unwrap();
        let staff = [
            (StageRole::Dj, [11,12,13,20,21,26]),
            (StageRole::Operator, [14,15,16,22,23,27]),
            (StageRole::Host, [17,18,19,24,25,28]),
        ];
        for (role,presets) in staff {
            for preset in presets {
                assert_eq!(room.action(1,Action::Costume{preset}).unwrap_err(),"costume_role_required");
                room.set_role(1,role).unwrap();room.action(1,Action::Costume{preset}).unwrap();
                assert_eq!(room.players[&1].costume,preset);
                room.set_role(1,StageRole::Guest).unwrap();assert_eq!(room.players[&1].costume,1);
            }
        }
        for role in [StageRole::Guest,StageRole::Jury,StageRole::Dj,StageRole::Operator,StageRole::Host] {
            room.set_role(1,role).unwrap();
            for (required, presets) in staff {
                for preset in presets {
                    assert_eq!(room.action(1,Action::Costume{preset}).is_ok(),role==required);
                }
            }
            for preset in (0..=10).chain(29..=43).chain(45..=49).chain([GRINCH_PRESET, MOROZ_PRESET, MAIDEN_PRESET]) {
                room.action(1, Action::Costume { preset }).unwrap();
                assert_eq!(room.players[&1].costume, preset);
            }
            room.set_role(1,StageRole::Guest).unwrap();
            assert_eq!(room.players[&1].costume, MAIDEN_PRESET);
        }
        for preset in [FINERY_PRESET, MAX_COSTUME_PRESET + 1, MAX_COSTUME_PRESET + 2] {
            assert_eq!(room.action(1,Action::Costume{preset}).unwrap_err(), "invalid_costume");
        }
    }
}
