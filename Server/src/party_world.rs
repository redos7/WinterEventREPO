// Host-led games on the estate. Party owns the rules, Room owns the bodies, clock and score ledger.
#[path = "party.rs"]
mod party;

// Local to the estate. The same limits draw the ribbon and stop predicted movement in PartyGame.
const POND_BOUNDS: [f32; 4] = [-9., -57., 13., -42.6];

impl Room {
    // A role reassignment can remove the last host just like a disconnect.
    // Once play starts the server can finish the match without a host.
    fn party_check_host(&mut self) {
        if self.quest.party.phase() == "signup"
            && !self.players.values().any(|p| p.role.kind == StageRole::Host)
        {
            self.quest.party.stop();
        }
    }

    fn party_eligible(&self, actor: i32) -> bool {
        !self.is_jailed(actor) && self.players.get(&actor).is_some_and(|p| {
            p.role.kind.plays()
                && !p.removed
                && !p.role.flying
                && p.wing.is_none()
                && !p.mine
                && p.seat.is_none()
                && !self.activities.riding(&actor)
        })
    }

    fn party_join(&mut self, actor: i32, join: bool) -> Result<()> {
        if !self.party_eligible(actor) {
            return Err("party_ineligible".into());
        }
        self.quest.party.join(actor, join)?;
        self.revision += 1;
        Ok(())
    }

    fn party_start(&mut self, actors: Vec<i32>) -> Result<()> {
        if self.escape_busy() {
            return Err("escape_running".into());
        }
        // Validate the entire roster before moving anybody. A sign-up is only a suggestion for the host.
        if actors.iter().any(|a| !self.party_eligible(*a)) {
            return Err("party_ineligible".into());
        }
        let mut seed = self.quest.seed;
        xorshift(&mut seed, 1);
        self.quest.party.start(actors, self.tick, seed)?;
        self.quest.seed = seed;
        self.party_line_up();
        Ok(())
    }

    fn party_line_up(&mut self) {
        let actors = self.quest.party.players().to_vec();
        let n = actors.len();
        for (i, actor) in actors.into_iter().enumerate() {
            if self.quest.party.pond() {
                // Space large groups across two rings so the opening touch must be earned.
                let (slot, count, rx, rz) = if n > 16 && i >= 16 {
                    (i - 16, n - 16, 4.2, 2.6)
                } else {
                    (i, n.min(16), 7., 4.1)
                };
                let angle = std::f32::consts::TAU * slot as f32 / count as f32;
                let at = self.map.point([2. + rx * angle.cos(), 0.65, -49.8 + rz * angle.sin()]);
                self.warp(actor, at, None);
            } else {
                self.quest_to_hall(actor);
            }
        }
    }

    fn party_visible(&self, actor: i32, target: i32) -> bool {
        let (Some(a), Some(b)) = (self.players.get(&actor), self.players.get(&target)) else {
            return false;
        };
        if a.in_doorway() != b.in_doorway() {
            return false;
        }
        let eye = |p: &Player| self.physics.bodies[p.body].translation() + Vector::Y * (p.half() * 0.55);
        let from = eye(a);
        let ray = eye(b) - from;
        let length = ray.length();
        length < 0.001
            || self
                .physics
                .cast_ray(
                    &Ray::new(from, ray / length),
                    length,
                    true,
                    QueryFilter::default()
                        .groups(door_groups(a.in_doorway()))
                        .exclude_sensors()
                        .predicate(&|h, _| h != a.collider && h != b.collider),
                )
                .is_none()
    }

    fn party_catch(&mut self, actor: i32, target: i32) -> Result<()> {
        if !self.quest.party.active(actor)
            || !self.quest.party.active(target)
            || !self.party_eligible(actor)
            || !self.party_eligible(target)
        {
            return Err("party_catch".into());
        }
        let a = &self.players[&actor];
        let b = &self.players[&target];
        let delta = self.physics.bodies[b.body].translation() - self.physics.bodies[a.body].translation();
        let view = a.input.as_ref().ok_or("party_miss")?;
        let forward = aim(a.camera_yaw, view.pitch);
        // Aim anywhere along the target's body, with a little tolerance for motion in flight.
        let mut toward = delta - Vector::Y * (a.half() * 0.55);
        let height = b.half() * 0.8;
        toward.y += (forward.y * toward.dot(forward).max(0.) - toward.y).clamp(-height, height);
        if delta.length_squared() > 16.
            || toward.dot(forward) < toward.length() * 35f32.to_radians().cos()
            || !self.party_visible(actor, target)
        {
            return Err("party_miss".into());
        }
        self.quest.party.catch(actor, target, self.tick)?;
        self.party_awards();
        self.revision += 1;
        Ok(())
    }

    fn party_awards(&mut self) {
        let mode = self.quest.party.mode();
        for (actor, points) in self.quest.party.awards() {
            // Unlike a hunt find or a solved room these do not increment the token counters.
            let _ = self.points_book(actor, |old| (old + points).min(9999), PointSource::new("party", mode, ""));
        }
    }

    fn party_step(&mut self) {
        if !self.quest.party.running() {
            return;
        }
        let mut game = std::mem::take(&mut self.quest.party);
        let mut players = Vec::with_capacity(game.players().len());
        for &actor in game.players() {
            if !self.party_eligible(actor) {
                continue;
            }
            // The open train coaches can also be reached on foot without using a boarding command.
            if game.active(actor) && self.players[&actor].deck.is_some() {
                self.quest_to_hall(actor);
            }
            players.push(party::Player {
                actor,
                pos: self.physics.bodies[self.players[&actor].body].translation(),
            });
        }
        let playing = game.phase() == "play";
        let changed = game.tick(self.tick, &players, |a, b| self.party_visible(a, b));
        self.quest.party = game;
        if changed {
            if playing && self.quest.party.phase() == "break" {
                self.party_line_up();
            }
            self.party_awards();
            self.revision += 1;
        }
    }
}
