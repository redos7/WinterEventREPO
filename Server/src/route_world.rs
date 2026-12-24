// The Frost Line's things in the world (2.25, route.rs), all done with the game's own verbs: snow packed with the use key
// out of the crates on the coaches' end walls, balls taken and thrown with the stock grabber (seated too), the whistle
// cord's handle and the mail bag, props held with it. Their props come after every other (Map::lay_route): an older
// client draws them as plain boxes and cannot do anything new with them.
/// The route's props: a cord handle a coach and the mail bag (the festive stock leaves room for them).
const ROUTE_PROPS: usize = crate::activities::TRAIN_CARS + 1;
const ROUTE_CORD_KIND: &str = "route_cord";
const ROUTE_MAIL_KIND: &str = "route_mail";
impl Map {
    /// The cords' handles (one a coach) and the mail bag, as props after all the others. They start out of the way under
    /// the estate; the world puts them on the coaches and the crane at once.
    pub(crate) fn lay_route(&mut self) {
        if self.express_path.is_empty() {
            return;
        }
        let low = self.bounds;
        for i in 0..=crate::activities::TRAIN_CARS {
            let mail = i == crate::activities::TRAIN_CARS;
            self.props.push(PropDef {
                kind: if mail { ROUTE_MAIL_KIND } else { ROUTE_CORD_KIND }.into(),
                shape: PropShape::Box { size: if mail { [0.38, 0.52, 0.32] } else { [0.09, 0.2, 0.09] } },
                mass: if mail { 1.2 } else { 0.4 },
                position: [low[0] + 4. + i as f32, -8., low[1] + 4.],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.8,
                restitution: 0.05,
            });
        }
    }
}
impl Room {
    /// The first of the route's props (the first coach's cord), if this map has them.
    fn route_first(&mut self) -> Option<usize> {
        if self.activities.route.first.is_none() {
            let first = self.map.props.iter().position(|p| p.kind == ROUTE_CORD_KIND)?;
            self.activities.route.first = Some(first);
        }
        self.activities.route.first.filter(|f| f + crate::activities::TRAIN_CARS < self.props.len())
    }
    /// Whether one seated in the train may take hold of this prop: a ball of snow, a cord, the bag.
    pub(crate) fn route_holdable(&self, prop: usize) -> bool {
        self.snow_extent(prop).is_some() || self.map.props.get(prop).is_some_and(|p| p.kind == ROUTE_CORD_KIND || p.kind == ROUTE_MAIL_KIND)
    }
    /// The coach `actor` is in (seated, or standing on its deck), from where its body is.
    fn route_coach(&self, actor: i32) -> Option<usize> {
        let p = self.players.get(&actor)?;
        let at = self.physics.bodies[p.body].translation() - Vector::from_array(self.map.origin);
        crate::route::aboard(&self.activities, &self.map, actor, at)
    }
    /// How fast the coach `car` goes, the way it goes (the world's measure).
    fn route_coach_velocity(&self, car: usize) -> Vector {
        let map = self.map.clone();
        let track = crate::activities::Track::new(&map);
        let s = crate::activities::Activities::car_at(self.activities.progress, car);
        let heading = (track.at(s + 0.55) - track.at(s - 0.55)).try_normalize().unwrap_or(Vector::Z);
        heading * self.activities.speed
    }
    /// The pace a thrower's hand gives what it throws: a seated passenger's is his coach's (his body is put on the berth
    /// each step and has no pace of its own); anybody else's is his body's.
    pub(crate) fn route_runner(&self, actor: i32, runner: Vector) -> Vector {
        match self.activities.berths.iter().position(|a| *a == actor) {
            Some(berth) => self.route_coach_velocity(berth / 4),
            None => runner,
        }
    }
    /// A prop thrown: whose throw it is, and whether from the moving train (for the bells' coins).
    pub(crate) fn route_thrown(&mut self, actor: i32, prop: usize) {
        if self.snow_extent(prop).is_none() {
            return;
        }
        let from_train = self.activities.speed.abs() > crate::route::COIN_TRAIN_SPEED && self.route_coach(actor).is_some();
        let now = crate::activities::Activities::clock(self.tick);
        self.activities.route.thrown.insert(prop, (actor, from_train, now));
        // Aboard, a ball still behind the thrower's eye (packed from the crate behind his seat, the hold drags it round
        // his own head) leaves from his hand in front: else it is thrown into his own back.
        if let (Some(car), Some(p)) = (self.route_coach(actor), self.players.get(&actor)) {
            let (eye, own) = (self.eye(p), p.collider);
            let body = &self.physics.bodies[self.props[prop].body];
            let (at, ball) = (body.translation(), self.props[prop].collider);
            if let Some(way) = (body.linvel() - self.route_coach_velocity(car)).try_normalize() {
                let hand = eye + way * crate::route::HAND_REACH - Vector::Y * 0.12;
                let not_us = |h: ColliderHandle, _: &Collider| h != own && h != ball;
                let to = hand - eye;
                let clear = self.physics.cast_ray(&Ray::new(eye, to.normalize()), to.length() + 0.12, true, QueryFilter::default().predicate(&not_us)).is_none();
                if (at - eye).dot(way) < 0.35 && clear {
                    eprintln!("route: prop {prop} behind its thrower's eye ({:.2} m along the throw): let go from the hand", (at - eye).dot(way));
                    self.physics.bodies[self.props[prop].body].set_translation(hand, true);
                }
            }
        }
        if from_train {
            self.activities.route.balls += 1;
        }
        eprintln!("route: prop {prop} thrown by {actor}{}", if from_train { " from the moving train" } else { "" });
    }
    /// A bell board rung by the burst of `prop`: a coin for its thrower if he earned one.
    pub(crate) fn route_rung(&mut self, prop: Option<usize>, board: usize) {
        let now = crate::activities::Activities::clock(self.tick);
        let Some((actor, from_train, at)) = prop.and_then(|p| self.activities.route.thrown.remove(&p)) else { return };
        if crate::route::age(now, at) > crate::route::THROW_OWNED || !self.players.contains_key(&actor) {
            return;
        }
        if self.activities.route.reward(actor, board, from_train, now) {
            let name = self.players.get(&actor).map(|p| p.name.clone()).unwrap_or_default();
            self.quest.scores.entry(actor).or_insert(Score { name, ..Default::default() }).coins += 1;
            eprintln!("route: a coin to {actor} for bell {board} (ride {}, coins paid {})", self.activities.route.run, self.activities.route.coins);
        }
        self.revision += 1;
    }
    /// The use key aboard: a ball packed out of the coach's nearer snow crate, laid on it (Ok(false): not aboard, the
    /// ground's own snow then).
    pub(crate) fn route_snow_make(&mut self, actor: i32) -> Result<bool> {
        let Some(car) = self.route_coach(actor) else { return Ok(false) };
        if self.route_first().is_none() {
            return Ok(false);
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.tumble.is_some() || p.role.flying || p.wing.is_some() || p.grab.is_some() {
            return Err("busy".into());
        }
        let origin = Vector::from_array(self.map.origin);
        let at = self.physics.bodies[p.body].translation() - origin;
        let map = self.map.clone();
        let track = crate::activities::Track::new(&map);
        let progress = self.activities.progress;
        let (end, d) = (0..crate::route::CRATES.len())
            .map(|e| {
                let c = crate::route::in_coach(&track, progress, car, crate::route::CRATES[e]);
                (e, Vector::new(c.x - at.x, 0., c.z - at.z).length())
            })
            .min_by(|a, b| a.1.total_cmp(&b.1))
            .unwrap();
        if d > crate::route::CRATE_REACH {
            return Err("no_snow_here".into());
        }
        if self.snow.made.get(&actor).is_some_and(|t| self.tick.saturating_sub(*t) < self.snow_make_ticks(actor)) {
            return Err("snow_cooldown".into());
        }
        if self.activities.route.crated.iter().filter(|c| c.1 == car && c.2 == end).count() >= crate::route::CRATE_BALLS {
            return Err("crate_full".into());
        }
        let lump = self.snow_take().ok_or("no_snow_left")?;
        self.snow_size(lump, SNOW_MIN);
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_body_type(RigidBodyType::KinematicPositionBased, true);
        let l = &mut self.snow.lumps[lump];
        l.state = LumpState::Loose;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = 0.;
        l.was = Vector::ZERO;
        l.grounded = true;
        let now = crate::activities::Activities::clock(self.tick);
        self.activities.route.crated.push((lump, car, end, now));
        self.route_crates_place(true);
        self.snow.made.insert(actor, self.tick);
        self.revision += 1;
        eprintln!("route: snowball packed by {actor} out of coach {car}'s crate {end} at {progress:.1} m");
        Ok(true)
    }
    /// The balls on the crates ride with their coaches; one taken in hand is a ball like any other, one left too long
    /// falls back into the snow.
    fn route_crates_place(&mut self, at_once: bool) {
        let origin = Vector::from_array(self.map.origin);
        let map = self.map.clone();
        let track = crate::activities::Track::new(&map);
        let now = crate::activities::Activities::clock(self.tick);
        let crated = std::mem::take(&mut self.activities.route.crated);
        let mut kept = Vec::new();
        let mut slot = [[0usize; 2]; crate::activities::TRAIN_CARS];
        for (lump, car, end, made) in crated {
            let prop = self.snow.lumps[lump].prop;
            if self.snow.lumps[lump].state != LumpState::Loose {
                continue;
            }
            if self.prop_holders(prop).next().is_some() {
                // Taken: from now on it is the hand's, going with the coach as it was.
                let v = self.route_coach_velocity(car);
                let body = &mut self.physics.bodies[self.props[prop].body];
                body.set_body_type(RigidBodyType::Dynamic, true);
                body.set_linvel(v, true);
                self.snow.lumps[lump].was = v;
                self.snow.lumps[lump].pace = v.length();
                continue;
            }
            if crate::route::age(now, made) > crate::route::CRATE_KEEP {
                self.snow_stock(lump);
                self.revision += 1;
                continue;
            }
            let k = slot[car][end];
            slot[car][end] += 1;
            let mut local = crate::route::CRATES[end];
            local[0] += (k as f32 - 1.) * 0.2 * if end == 0 { -1. } else { 1. };
            let at = origin + crate::route::in_coach(&track, self.activities.progress, car, local);
            let body = &mut self.physics.bodies[self.props[prop].body];
            if at_once {
                body.set_translation(at, true);
            } else {
                body.set_next_kinematic_translation(at);
            }
            self.snow.lumps[lump].idle = 0;
            kept.push((lump, car, end, made));
        }
        self.activities.route.crated = kept;
    }
    /// Each step before the physics: the balls on the crates, the cords' handles and the mail bag.
    /// Loose things in a carriage ride in its frame, as its riders do (motion.rs deck_carries: the pace of the floor's
    /// point under them from where the carriage is to this step's target, and how it turns): what lies still in the
    /// carriage stays still in it while the train speeds up, slows and takes a curve, and what rolls or slides there goes
    /// on over its floor as on still ground. Without it a snowball put down rolled to the end board as the train started
    /// and out past the bench at the first curve, and the mail bag slid 25 cm across in curves (route_tests.rs).
    fn route_carry(&mut self) {
        let targets = self.deck_targets();
        let mut held = vec![false; self.props.len()];
        for p in self.players.values() {
            if let Some(g) = &p.grab {
                held[g.prop] = true;
            }
        }
        let tick_hz = crate::ticks(1.) as f32;
        let mut aboard = BTreeMap::new();
        for (i, prop) in self.props.iter().enumerate() {
            let b = &self.physics.bodies[prop.body];
            if held[i] || !b.is_dynamic() {
                continue;
            }
            let at = b.translation();
            // In a carriage (not the engine): over its floor, inside its end boards, under its canopy.
            for (k, (deck, next)) in targets.iter().enumerate().skip(1) {
                let rb = &self.physics.bodies[*deck];
                let local = rb.rotation().inverse() * (at - rb.translation());
                if local.x.abs() < 0.85 && local.z.abs() < 2.2 && local.y > 0.95 && local.y < 3.3 {
                    let floor = (next.rotation * local + next.translation - at) * tick_hz;
                    let turn = next.rotation * rb.rotation().inverse();
                    if floor.is_finite() && turn.is_finite() {
                        aboard.insert(i, (k, floor, turn));
                    }
                    break;
                }
            }
        }
        for (i, (k, floor, turn)) in &aboard {
            let body = self.props[*i].body;
            let (v, damping) = (self.physics.bodies[body].linvel(), self.physics.bodies[body].linear_damping());
            if let Some((_, before)) = self.activities.route.aboard.get(i).filter(|(was, _)| was == k) {
                // (The solver damps the whole pace over the step, the carriage's included, so it is given that much more:
                // a ball riding at 4.6 m/s was braked 0.9 m/s² against the floor by its rolling damping alone.)
                let over = *turn * (v - *before);
                // Barely moving over the floor, it lies still there: the solver gives a round body no rolling
                // resistance, and a ball crept 1 cm/s down the carriage's grade (25 cm in 30 s).
                let resting = over.length() < crate::route::ABOARD_REST;
                // (What flies through, a ball thrown out of the window, is left as it was thrown.)
                if over.length() > crate::route::ABOARD_FLYING {
                    continue;
                }
                // Only the carriage's own pace is given back what the solver's damping takes from it; a roll or slide over
                // the floor is damped as on still ground, and more (the solver has no rolling resistance: a ball let go
                // from a moving hand rolled from end board to end board for the whole ride, 0.4-0.7 m on the stand, c1).
                let kept = if resting { *floor * (1. + damping / tick_hz) } else { *floor * (1. + damping / tick_hz) + over / (1. + crate::route::ABOARD_ROLL / tick_hz) };
                if (kept - v).length() > 1e-4 {
                    self.physics.bodies[body].set_linvel(kept, true);
                }
                if resting {
                    self.physics.bodies[body].set_angvel(Vector::ZERO, false);
                }
            }
        }
        // (Every 5 s, where each loose thing lies in its carriage, for the stand's logs: the world's truth beside the drawn one.)
        if self.tick % crate::ticks(5.) == 0 {
            for (i, (k, _, _)) in &aboard {
                let rb = &self.physics.bodies[targets[*k].0];
                let local = rb.rotation().inverse() * (self.physics.bodies[self.props[*i].body].translation() - rb.translation());
                eprintln!("route: prop {i} lies in carriage {k} at {:.3} {:.3} {:.3} (speed {:.2})", local.x, local.y, local.z, self.activities.speed);
            }
        }
        self.activities.route.aboard = aboard.into_iter().map(|(i, (k, floor, _))| (i, (k, floor))).collect();
    }
    pub(crate) fn route_tick(&mut self) {
        let Some(first) = self.route_first() else { return };
        self.route_carry();
        self.route_crates_place(false);
        let origin = Vector::from_array(self.map.origin);
        let map = self.map.clone();
        let track = crate::activities::Track::new(&map);
        let now = crate::activities::Activities::clock(self.tick);
        let progress = self.activities.progress;
        // A ball glancing off a board rings it too, though it skims on unbroken (route.rs GLANCE_BLOW).
        let dt = 1. / crate::ticks(1.) as f32;
        let flying: Vec<usize> = self.activities.route.thrown.keys().copied().collect();
        self.activities.route.flying.retain(|p, _| flying.contains(p));
        for prop in flying {
            let body = &self.physics.bodies[self.props[prop].body];
            if !body.is_dynamic() {
                continue;
            }
            let (v, at) = (body.linvel(), body.translation() - origin);
            let Some(last) = self.activities.route.flying.insert(prop, v) else { continue };
            let expected = (last + Vector::Y * (-9.81 * dt)) * (1. / (1. + 0.2 * dt));
            if (v - expected).length() > crate::route::GLANCE_BLOW {
                if let Some(i) = self.activities.route.glance(&map, at, now) {
                    eprintln!("route: bell board {i} rung by a glancing ball (prop {prop}) at {:.2} {:.2} {:.2}", at.x, at.y, at.z);
                    self.route_rung(Some(prop), i);
                }
            }
        }
        // The cords: a handle hangs at its rest under the canopy; held, it follows the hand as far as the cord gives;
        // drawn far enough it blows the whistle (once until it is let back); let go, it swings back.
        for car in 0..crate::activities::TRAIN_CARS {
            let prop = first + car;
            let s = crate::activities::Activities::car_at(progress, car);
            let (center, q) = track.coach(s);
            let rest = origin + center + q * Vector::from_array(crate::route::CORD);
            let holder = self.prop_holders(prop).next();
            let mut off = q * Vector::from_array(self.activities.route.cord[car]);
            if let Some(actor) = holder {
                let p = &self.players[&actor];
                let grab = p.grab.as_ref().unwrap();
                let hand = match p.input.as_ref().and_then(|i| i.pull) {
                    Some(pull) => Vector::from_array(pull),
                    None => {
                        let (yaw, pitch) = p.input.as_ref().map_or((0., 0.), |i| (i.yaw, i.pitch));
                        self.eye(p) + aim(yaw, pitch) * grab.distance
                    }
                };
                let mut want = hand - rest;
                // A cord does not push up.
                want.y = want.y.min(0.04);
                off = off.lerp(clamp_length(want, crate::route::CORD_GIVE), 0.5);
                if off.length() > crate::route::CORD_PULL && !self.activities.route.cord_blown[car] {
                    self.activities.route.cord_blown[car] = true;
                    let speed = self.activities.speed;
                    if self.activities.route.blow(actor, progress, speed, now) {
                        eprintln!("route: whistle by {actor} on coach {car}'s cord at {progress:.1} m (show {})", self.activities.route.show);
                        self.revision += 1;
                    }
                }
            } else {
                off *= 0.82;
            }
            if off.length() < 0.08 {
                self.activities.route.cord_blown[car] = false;
            }
            self.activities.route.cord[car] = (q.inverse() * off).to_array();
            let body = &mut self.physics.bodies[self.props[prop].body];
            if !body.is_kinematic() {
                body.set_body_type(RigidBodyType::KinematicPositionBased, true);
                body.set_translation(rest + off, true);
            } else {
                body.set_next_kinematic_translation(rest + off);
            }
        }
        // The mail bag: on its hook until a hand takes it; then a prop like any other, hung again when it has lain a while.
        let bag = first + crate::activities::TRAIN_CARS;
        let (s, side, up) = crate::route::MAIL;
        let hook = origin + crate::route::beside(&track, s, side, up);
        let holder = self.prop_holders(bag).next();
        let route = &mut self.activities.route;
        if route.mail == 0 {
            if let Some(actor) = holder {
                route.mail = now;
                route.mail_by = actor;
                route.mails += 1;
                route.mail_held = now;
                self.physics.bodies[self.props[bag].body].set_body_type(RigidBodyType::Dynamic, true);
                eprintln!("route: mail bag taken by {actor} at {progress:.1} m (bags {})", route.mails);
                self.revision += 1;
            } else {
                let body = &mut self.physics.bodies[self.props[bag].body];
                if !body.is_kinematic() || body.translation().distance(hook) > 0.01 {
                    body.set_body_type(RigidBodyType::KinematicPositionBased, true);
                    body.set_position(Pose::from_translation(hook), true);
                    body.set_linvel(Vector::ZERO, true);
                    body.set_angvel(Vector::ZERO, true);
                    self.revision += 1;
                }
            }
        } else if holder.is_some() {
            route.mail_held = now;
        } else if crate::route::age(now, route.mail_held) > crate::route::MAIL_REHANG {
            route.mail = 0;
            self.revision += 1;
        }
    }
}
