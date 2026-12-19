// A seated passenger crosses the open-sky copy of Songbird Square. The client
// renders the same spline. Position, drop windows and returns are server-owned.
impl crate::activities::SkyFlight {
    fn finale(&self, now: u64, gifts: u8) -> f32 {
        if gifts != 7 { return -1.; }
        let elapsed = (now - self.finish.unwrap_or(self.start)) as f32 / TICK_HZ as f32;
        if self.finish.is_some() { elapsed } else { elapsed - 21. }
    }

    fn seat(&self, now: u64, gifts: u8) -> [f32; 3] {
        // Four seconds per span. Knots 1, 3, 5 are the roof centres.
        let path = [
            [-10.85, 2.], [-7.27, -2.36], [-4.3, -5.5], [-1.3, -6.7],
            [1.75, -5.39], [4.67, -2.36], [6.2, 3.6], [-2., 6.9],
        ];
        let lane = (now - self.start) as f32 / (4 * TICK_HZ) as f32;
        let i = lane.floor() as usize;
        let t = lane.fract();
        let axis = |k: usize| {
            let [a,b,c,d] = [7,0,1,2].map(|j| path[(i+j)%8][k]);
            b+0.5*t*((c-a)+t*((2.*a-5.*b+4.*c-d)+t*(3.*(b-c)+d-a)))
        };
        let u = ((self.finale(now,gifts)-1.)/6.).clamp(0.,1.);
        let k = u*u*(3.-2.*u);
        let y = 43.1 + 0.29*(lane*std::f32::consts::PI).cos();
        [axis(0)*(1.-k)-1.3*k, y*(1.-k)+43.15*k, axis(1)*(1.-k)+2.25*k]
    }
}

impl Room {
    fn sky_intent(&mut self, actor: i32, key: &str, expected: &Value, value: &Value) -> Result<()> {
        let activity = &self.activities;
        if activity.owl_deer != 3 || activity.owl_sleigh.is_none() {
            return Err("sleigh_locked".into());
        }
        let pilot = activity.sky.map_or(0, |s| s.actor);
        let request = value.as_i64().ok_or("invalid_flight")?;
        let mask = activity.owl_parcels;
        if key == "gifts" {
            let sky = self.activities.sky.as_mut().filter(|s| s.actor == actor).ok_or("not_pilot")?;
            if expected.as_u64() != Some(mask as u64) || !(0..3).contains(&request) || mask & (1 << request) != 0 {
                return Err("wrong_present".into());
            }
            // A gift can be released 1.55 s either side of the roof. The extra
            // 300 ms on the trailing edge only covers receipt of a late packet.
            let phase = (self.tick-sky.start)%crate::ticks(32.);
            let over = crate::ticks(4. + 8.*request as f64);
            if phase+crate::ticks(1.55) < over || phase > over+crate::ticks(1.85) {
                return Err("wrong_chimney".into());
            }
            self.activities.owl_parcels |= 1 << request;
            if self.activities.owl_parcels == 7 { sky.finish = Some(self.tick); }
            return Ok(());
        }
        if key != "pilot" || expected.as_i64() != Some(pilot as i64) {
            return Err("state_changed".into());
        }
        if actor == pilot && request == 0 { return self.land_sleigh(actor); }
        let p = &self.players[&actor];
        if pilot != 0 || request != actor as i64 || activity.riding(&actor)
            || p.seat.is_some() || p.tumble.is_some() || p.wing.is_some() || p.role.flying {
            return Err("cannot_board".into());
        }
        let local = self.physics.bodies[p.body].translation() - Vector::from_array(self.map.origin);
        if local.z < -23.37 || local.distance(Vector::new(21.16,0.82,-23.2)) > 2.1 {
            return Err("out_of_reach".into());
        }
        let sky = crate::activities::SkyFlight { actor, start:self.tick, finish:None };
        let target = self.map.point(sky.seat(self.tick,mask));
        self.activities.sky=Some(sky);
        let p = self.players.get_mut(&actor).unwrap();
        p.grab=None;
        if p.crouched {
            reshape(p,&mut self.physics,standing());
            p.crouched=false;
            p.crawling=false;
        }
        p.deck=None;
        p.motor=Default::default();
        p.jump_buffer=0.;
        p.warp=p.warp.wrapping_add(1);
        let rb=&mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::KinematicPositionBased,true);
        rb.set_translation(target,true);
        rb.set_linvel(Vector::ZERO,true);
        Ok(())
    }

    fn land_sleigh(&mut self, actor: i32) -> Result<()> {
        let p=&self.players[&actor];
        // Another visitor can be using the music window. Search clear snow in
        // front of the shop, and retry automatically if the crowd fills it.
        let mut exit=None;
        'rows: for row in 0..4 {
            for x in [21.16,20.32,22.,19.48,22.84] {
                let at=self.map.point([x,0.98,-21.82+row as f32*0.87]);
                if self.physics.intersect_shape(Pose::from_translation(at),
                    self.physics.colliders[p.collider].shape(),
                    QueryFilter::default().exclude_collider(p.collider).exclude_sensors())
                    .next().is_none() {
                    exit=Some(at);
                    break 'rows;
                }
            }
        }
        let at=exit.ok_or("landing_occupied")?;
        self.activities.sky=None;
        let p=self.players.get_mut(&actor).unwrap();
        p.warp=p.warp.wrapping_add(1);
        p.motor=Default::default();
        let rb=&mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::Dynamic,true);
        rb.set_translation(at,true);
        rb.set_linvel(Vector::ZERO,true);
        Ok(())
    }

    fn sky_arrival(&mut self) {
        if let Some(sky)=self.activities.sky {
            let done=if self.activities.owl_parcels == 7 {
                sky.finale(self.tick,7)>=17.
            } else { self.tick-sky.start>=crate::ticks(64.) };
            if done && self.land_sleigh(sky.actor).is_ok() { self.revision+=1; }
        }
    }
}
