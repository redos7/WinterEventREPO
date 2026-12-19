use crate::activities::NightRoute;

impl NightRoute {
    fn empty(self) -> bool {
        matches!(self, Self::FetchHall | Self::FetchVillage)
    }
    fn from_village(self) -> bool {
        matches!(self, Self::Return | Self::FetchHall)
    }
    fn to_village(self) -> bool {
        matches!(self, Self::Stop | Self::FetchVillage)
    }
}

#[derive(Clone, Deserialize)]
pub struct SnowVillage {
    pub platform: [f32; 3],
    pub birds: [[f32; 3]; 3],
    pub globe: [f32; 3],
}

// The miniature opens the ticket hall. Only the full-size train moves players.
#[derive(Clone, Deserialize)]
pub struct MidnightTrack {
    pub punch: [f32; 3],
    pub clock: [f32; 3],
    pub platform: [f32; 3],
    pub dock: [f32; 3],
    pub straight: f32,
    pub radius: f32,
    pub spacing: f32,
    pub boarding: f32,
    pub duration: f32,
    pub approach: f32,
    pub village: SnowVillage,
}

impl MidnightTrack {
    fn valid(&self) -> bool {
        self.punch
            .iter()
            .chain(&self.clock)
            .chain(&self.platform)
            .chain(&self.dock)
            .chain(&self.village.platform)
            .chain(&self.village.globe)
            .chain(self.village.birds.iter().flatten())
            .all(|v| v.is_finite())
            && (8.0..=40.0).contains(&self.straight)
            && (5.0..=20.0).contains(&self.radius)
            && (0.45..=0.9).contains(&self.spacing)
            && (3.0..=15.0).contains(&self.boarding)
            && (10.0..=60.0).contains(&self.duration)
            && (2.0..=12.0).contains(&self.approach)
    }

    fn gate(&self, village: bool) -> Vector {
        Vector::from_array(if village {
            self.village.platform
        } else {
            self.platform
        })
    }

    fn at_gate(&self, local: Vector, village: bool) -> bool {
        let delta = local - self.gate(village);
        delta.length() <= 1.65 && delta.z <= 0.92
    }

    fn run_time(&self, route: NightRoute) -> f32 {
        // Each half-trip has its own three-second acceleration and braking ramps.
        if route == NightRoute::Loop {
            self.duration
        } else {
            (self.duration + 3.) * 0.5
        }
    }

    fn journey(&self, route: NightRoute) -> f32 {
        self.run_time(route) + if route.empty() { 0. } else { self.boarding }
    }

    // Start midway along the near straight. The two half-circles are tangent
    // to the straights. Seat offsets stay in the rigid carriage frame on bends.
    fn passenger(&self, elapsed: f32, slot: usize, route: NightRoute) -> Vector {
        let duration = self.run_time(route);
        let t = (elapsed - self.boarding).clamp(0., duration);
        let ramp = 3.;
        let area = if t < ramp {
            0.5 * t * t / ramp
        } else if t > duration - ramp {
            duration - ramp - 0.5 * (duration - t).powi(2) / ramp
        } else {
            t - ramp / 2.
        };
        let r = self.radius;
        let half = self.straight + std::f32::consts::PI * r;
        let start = if route.from_village() { half } else { 0. };
        let s = start + 2. * half * area / (self.duration - ramp) + self.straight / 2.;
        let sign = if s.rem_euclid(2. * half) < half {
            1.
        } else {
            -1.
        };
        let u = s.rem_euclid(half);
        let a = (u - self.straight).max(0.) / r;
        let offset = if slot == 0 {
            -self.spacing
        } else {
            self.spacing
        };
        let x = u.min(self.straight) - self.straight / 2. + r * a.sin() + offset * a.cos();
        let z = -r * a.cos() + offset * a.sin();
        Vector::from_array(self.dock) + Vector::new(sign * x, 0., r + sign * z)
    }
}

impl Room {
    fn night_intent(
        &mut self,
        actor: i32,
        key: &str,
        expected: &Value,
        value: &Value,
    ) -> Result<()> {
        let track = self.map.midnight_track().ok_or("no_midnight_train")?;
        if self.activities.sky.is_some_and(|s| s.actor == actor) {
            return Err("land_first".into());
        }
        if self
            .activities
            .first_run
            .is_none_or(|d| self.tick < d + crate::ticks(6.6))
        {
            return Err("station_locked".into());
        }
        let p = &self.players[&actor];
        let local = self.physics.bodies[p.body].translation() - Vector::from_array(self.map.origin);
        let state = &mut self.activities.night;
        if key == "step" {
            if expected.as_i64() != Some(state.step as i64)
                || state.step >= 5
                || value.as_i64() != Some(state.step as i64 + 1)
            {
                return Err("invalid_ticket_step".into());
            }
            let target = if state.step < 2 {
                track.punch
            } else {
                track.clock
            };
            if local.distance(Vector::from_array(target)) > 2.1 || local.x < -3.0 {
                return Err("out_of_reach".into());
            }
            state.step += 1;
            if state.step == 5 {
                state.called = Some(self.tick);
            }
            return Ok(());
        }
        if state
            .called
            .is_none_or(|at| self.tick < at + crate::ticks(track.approach as f64))
        {
            return Err("train_not_here".into());
        }
        if key == "route" {
            if expected.as_u64() != Some(state.route as u64) {
                return Err("state_changed".into());
            }
            match (state.route, value.as_u64(), state.trip) {
                (NightRoute::Loop, Some(1), Some(start)) if state.seats.contains(&actor) => {
                    let age = self.tick - start;
                    let brake = track.boarding + track.run_time(NightRoute::Stop) - 3.;
                    if age < crate::ticks(track.boarding as f64)
                        || age >= crate::ticks(brake as f64)
                    {
                        return Err("bell_closed".into());
                    }
                    state.route = NightRoute::Stop;
                }
                (NightRoute::Loop, Some(3), None) if track.at_gate(local, true) => {
                    state.route = NightRoute::FetchVillage;
                    state.trip = Some(self.tick);
                }
                (NightRoute::Return, Some(4), None) if track.at_gate(local, false) => {
                    state.route = NightRoute::FetchHall;
                    state.trip = Some(self.tick);
                }
                _ => return Err("invalid_stop".into()),
            }
            return Ok(());
        }
        if key == "birds" || key == "music" {
            if state.seats.contains(&actor)
                || p.tumble.is_some()
                || p.wing.is_some()
                || p.seat.is_some()
            {
                return Err("on_foot_only".into());
            }
            if key == "music" {
                if state.birds != 7
                    || local.distance(Vector::from_array(track.village.globe)) > 2.25
                    || state
                        .music
                        .is_some_and(|t| self.tick < t + crate::ticks(6.))
                {
                    return Err("globe_locked".into());
                }
                state.music = Some(self.tick);
                return Ok(());
            }
            let old = state.birds;
            let next = value.as_u64().filter(|v| *v <= 7).ok_or("invalid_bird")? as u8;
            let changed = old ^ next;
            if expected.as_u64() != Some(old as u64) || !changed.is_power_of_two() || next < old {
                return Err("invalid_bird".into());
            }
            let shelf = Vector::from_array(track.village.birds[changed.trailing_zeros() as usize]);
            if local.distance(shelf) > 1.96 || local.z < shelf.z - 0.2 {
                return Err("out_of_reach".into());
            }
            state.birds = next;
            return Ok(());
        }
        if state.route.empty() {
            return Err("train_moving".into());
        }
        let slot = match key {
            "left" => 0,
            "right" => 1,
            _ => return Err("unsupported_property".into()),
        };
        let owner = state.seats[slot];
        if expected.as_i64() != Some(owner as i64) {
            return Err("state_changed".into());
        }
        if state
            .trip
            .is_some_and(|t| self.tick >= t + crate::ticks(track.boarding as f64))
        {
            return Err("train_moving".into());
        }
        if owner == actor && value.as_i64() == Some(0) {
            let village = state.route.from_village();
            return self.leave_midnight(slot, village);
        }
        if owner != 0
            || value.as_i64() != Some(actor as i64)
            || state.seats.contains(&actor)
            || self.activities.berths.contains(&actor)
            || p.seat.is_some()
            || p.tumble.is_some()
            || p.wing.is_some()
        {
            return Err("cannot_board".into());
        }
        if !track.at_gate(local, state.route.from_village()) {
            return Err("out_of_reach".into());
        }
        state.seats[slot] = actor;
        state.trip.get_or_insert(self.tick);
        let target = self
            .map
            .point(track.passenger(0., slot, state.route).to_array());
        let p = self.players.get_mut(&actor).unwrap();
        p.grab = None;
        if p.crouched {
            reshape(p, &mut self.physics, standing());
            p.crouched = false;
            p.crawling = false;
        }
        p.warp = p.warp.wrapping_add(1);
        p.deck = None;
        p.motor = Default::default();
        p.jump_buffer = 0.;
        let rb = &mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::KinematicPositionBased, true);
        rb.set_translation(target, true);
        rb.set_linvel(Vector::ZERO, true);
        Ok(())
    }

    fn leave_midnight(&mut self, slot: usize, village: bool) -> Result<()> {
        let actor = self.activities.night.seats[slot];
        let p = self.players.get(&actor).ok_or("not_aboard")?;
        let track = self.map.midnight_track().ok_or("no_midnight_train")?;
        let platform = self.map.point(track.gate(village).to_array());
        let sign = if (slot == 0) != village { -1. } else { 1. };
        let mut exit = None;
        // Avoid returning through another passenger or a guest at the gate.
        for row in 0..3 {
            for dx in [track.spacing, -track.spacing, 0., 1.28, -1.28] {
                let at = platform + Vector::new(dx * sign, 0.05, -(row as f32) * 0.82);
                if self
                    .physics
                    .intersect_shape(
                        Pose::from_translation(at),
                        self.physics.colliders[p.collider].shape(),
                        QueryFilter::default()
                            .exclude_collider(p.collider)
                            .exclude_sensors(),
                    )
                    .next()
                    .is_none()
                {
                    exit = Some(at);
                    break;
                }
            }
            if exit.is_some() {
                break;
            }
        }
        let at = exit.ok_or("aisle_occupied")?;
        self.activities.night.seats[slot] = 0;
        if self.activities.night.seats == [0; 2] {
            self.activities.night.trip = None;
        }
        let p = self.players.get_mut(&actor).unwrap();
        p.warp = p.warp.wrapping_add(1);
        p.motor = Default::default();
        let rb = &mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::Dynamic, true);
        rb.set_translation(at, true);
        rb.set_linvel(Vector::ZERO, true);
        Ok(())
    }

    fn midnight_arrival(&mut self) {
        let Some(start) = self.activities.night.trip else {
            return;
        };
        let Some(track) = self.map.midnight_track() else {
            return;
        };
        let route = self.activities.night.route;
        if self.tick < start + crate::ticks(track.journey(route) as f64) {
            return;
        }
        for slot in 0..2 {
            if self.activities.night.seats[slot] != 0
                && self.leave_midnight(slot, route.to_village()).is_ok()
            {
                self.revision += 1;
            }
        }
        if self.activities.night.seats == [0; 2] {
            self.activities.night.trip = None;
            self.activities.night.route = if route.to_village() {
                NightRoute::Return
            } else {
                NightRoute::Loop
            };
            self.revision += 1;
        }
    }
}
