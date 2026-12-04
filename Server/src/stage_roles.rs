// Trusted control commands assign roles; player actions cannot assign them.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all="snake_case")]
pub enum StageRole { #[default] Guest, Dj, Operator, Host }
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
    fn role_return_point(&self,actor:i32) -> Result<Vector> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if let Some(pos)=p.role.return_position { if self.role_clear(actor,pos) {return Ok(pos);} }
        self.map.arrivals.iter().map(|v|self.map.point(*v)+Vector::Y*0.4)
            .find(|v|self.role_clear(actor,*v)).ok_or("no_spawn".into())
    }
    fn role_move(&mut self,actor:i32,pos:Vector,flying:bool) {
        let p=self.players.get_mut(&actor).unwrap();
        if let Some(s)=p.seat.take(){self.seats[s]=0;}
        self.activities.detach(actor);
        if p.tumble.is_some(){crate::world::untumble(p,&mut self.physics);}
        p.crouched=false;p.motor=Default::default();p.input=None;p.jump_pending=false;p.jump_held=false;p.jump_buffer=0.;p.tumble_pending=false;p.grab=None;
        // Landing always happens in the estate: an operator does not materialise inside a quest room.
        if !flying {p.wing=None;}
        // A camera that jumps or lands follows nobody: taking off again later must not snap it back to
        // whoever it was behind before (role_follow sets the station again after its jump).
        p.role.follow=0;
        p.warp=p.warp.wrapping_add(1);
        let rb=&mut self.physics.bodies[p.body];
        rb.set_body_type(if flying {RigidBodyType::KinematicPositionBased}else{RigidBodyType::Dynamic},true);
        rb.set_translation(pos,true);rb.set_linvel(Vector::ZERO,true);
        crate::world::reshape(p,&mut self.physics,SharedShape::capsule_y(0.55,0.3));
        self.physics.colliders[p.collider].set_enabled(!flying);
    }
    pub fn set_role(&mut self,actor:i32,role:StageRole)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind==role{return Ok(());}
        if p.role.flying||p.role.at_desk {
            let pos=self.role_return_point(actor)?;self.role_move(actor,pos,false);
        }
        if self.broadcast==actor{self.broadcast=0;}
        if self.microphone_owner==actor{self.microphone_owner=0;}
        if self.dj_track.as_ref().is_some_and(|t|t.actor==actor){self.dj_track=None;}
        self.players.get_mut(&actor).unwrap().role=StageRoleState{kind:role,..Default::default()};
        self.revision+=1;Ok(())
    }
    fn role_primary(&mut self,actor:i32)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        match p.role.kind {
            StageRole::Guest=>return Err("role_required".into()),
            StageRole::Operator=>{self.players.get_mut(&actor).unwrap().role.hidden=!p.role.hidden;},
            StageRole::Dj=>{
                let active=p.role.at_desk;
                let previous=self.physics.bodies[p.body].translation();
                let pos=if active {self.role_return_point(actor)?} else {self.map.point(DJ_POSITION)};
                if !self.role_clear(actor,pos){return Err("dj_place_occupied".into());}
                self.role_move(actor,pos,false);
                let role=&mut self.players.get_mut(&actor).unwrap().role;
                role.at_desk=!active;role.return_position=if active {None}else{Some(previous)};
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
        let previous=self.physics.bodies[p.body].translation();
        let pos=if flying {self.role_return_point(actor)?}else{previous};
        self.role_move(actor,pos,!flying);
        let role=&mut self.players.get_mut(&actor).unwrap().role;
        role.flying=!flying;role.return_position=if flying {None}else{Some(previous)};
        self.revision+=1;Ok(())
    }
    /// Operator camera: jump to a player wherever they are (the wing included).
    fn role_goto(&mut self,actor:i32,target:i32)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind!=StageRole::Operator{return Err("operator_required".into());}
        if target==actor{return Err("invalid_target".into());}
        let other=self.players.get(&target).ok_or("target_not_joined")?;
        let wing=other.wing;
        let yaw=other.input.as_ref().map_or(0.,|i|i.yaw);
        let pos=self.physics.bodies[other.body].translation()+Rotation::from_rotation_y(yaw.to_radians())*Vector::new(0.,0.,-2.)+Vector::Y*0.9;
        let previous=self.physics.bodies[p.body].translation();
        let (was_flying,saved)=(p.role.flying,p.role.return_position);
        self.role_move(actor,pos,true);
        let p=self.players.get_mut(&actor).unwrap();
        p.wing=wing;p.role.flying=true;p.role.follow=0;
        // The first jump remembers where to land; later jumps keep that point.
        p.role.return_position=if was_flying{saved}else{Some(previous)};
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
        self.broadcast=if self.broadcast==actor{0}else{actor};
        self.revision+=1;Ok(())
    }
    fn dj_track(&mut self,actor:i32,title:String,decks:u8,fader:u8)->Result<()> {
        let p=self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind!=StageRole::Dj{return Err("dj_required".into());}
        if !p.role.at_desk{return Err("dj_desk_required".into());}
        // A title is one line of text: control characters (a newline, a bidi override) are refused, not cleaned.
        let title=title.trim().to_string();
        if title.chars().count()>DJ_TITLE_CHARS{return Err("title_too_long".into());}
        if title.chars().any(|c|c.is_control()||('\u{202a}'..='\u{202e}').contains(&c)||('\u{2066}'..='\u{2069}').contains(&c)){return Err("invalid_title".into());}
        if decks>3||fader>100{return Err("invalid_dj_track".into());}
        if title.is_empty(){
            // Silence is always accepted: the hall must not go on showing a track that has stopped.
            if self.dj_track.take().is_some(){self.revision+=1;}
            return Ok(());
        }
        if let Some(t)=&self.dj_track{if t.actor==actor&&t.title==title&&t.decks==decks&&t.fader==fader{return Ok(());}}
        if self.dj_track_at.is_some_and(|at|self.tick<at+DJ_TRACK_TICKS){return Err("dj_track_rate".into());}
        self.dj_track=Some(DjTrack{actor,title,decks,fader});self.dj_track_at=Some(self.tick);
        self.revision+=1;Ok(())
    }
}
