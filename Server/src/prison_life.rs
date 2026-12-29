// Life in the prison beside the digging: the striped robe, friends at the bars, what goes through the hatch, gingerbread.
//
// The robe is worked out and never stored (`robed`), so whatever somebody has on under it comes back by itself. A visitor is
// somebody `mine` with `role.visit` set, as a host who looks in: any other way of moving them ends the visit (`warp`).

/// Friends at the bars at a time: of the six places there a host always finds one.
const GUESTS_MOST: usize = 4;
/// The one they came to is out: a moment to see the door open.
const GUEST_LINGERS: f64 = 1.6;
const HANDED_LASTS: f64 = 3.;
/// What came along hangs before them so long, for the hand to close on it.
const HAND_WAITS: f64 = 0.8;
/// How long the Nutcracker has his nose over a parcel, and how long at most it waits for him.
const SNIFF: f64 = 1.5;
const SNIFF_WAITS: f64 = 9.;
const HATCH_SLIDES: f64 = 0.45;
/// Where parcels stand on the shelf inside, along it; how far in and out of the bars, and for how long nobody need take one.
const HATCH_PLACES: [f32; 3] = [0., -0.18, 0.18];
const HATCH_IN: f32 = 0.24;
const HATCH_OUT: f32 = -0.22;
const HATCH_KEEPS: f64 = 60.;
/// Held out to it: from so near, looking at it, for a moment. Or the thing itself is on the sill.
const HATCH_REACH: f32 = 1.7;
const HATCH_LOOKS: f32 = 0.87;
const HATCH_SILL: f32 = 0.35;
const HATCH_OFFER: f64 = 0.3;
/// Gingerbread is lent by the snow as coal is.
const TREAT_SIZE: f32 = 0.13;
const TREAT_BITES: u8 = 3;
const TREATS_MOST: usize = 3;
const TREAT_LIES: f64 = 45.;
/// Where one stands on the tin, from the tin's foot, and how long after one is taken there is another.
const TIN_TOP: [f32; 3] = [0., 0.25, 0.05];
const TIN_AGAIN: f64 = 2.5;

#[derive(Deserialize)]
struct PrisonLife {
    solids: Vec<[f32; 6]>,
    /// The middle of the top of the box the dice are thrown on.
    dice: [f32; 3],
    shelf: [f32; 3],
    tin: [f32; 3],
    way_out: [f32; 3],
}

#[derive(Clone, Copy, Debug)]
struct JailGuest { whom: i32, out: u64 }
/// On its way through: `sniffed` is when he put his nose to it, `goes` when it began to slide in.
#[derive(Clone, Copy, Debug)]
struct HatchParcel { prop: usize, by: i32, place: usize, from: u64, goes: u64 }
#[derive(Clone, Copy, Debug)]
struct Treat { bites: u8, touched: u64 }
/// `handed`: when their game was told to take it up (0: it has not said yet where they look).
#[derive(Clone, Copy, Debug)]
struct Carried { prop: usize, since: u64, handed: u64 }
#[derive(Default)]
struct Life {
    guests: BTreeMap<i32, JailGuest>,
    /// In the hand of somebody who has just been moved, until their game says where they look.
    carried: BTreeMap<i32, Carried>,
    handed: std::collections::VecDeque<(i32, usize, u64)>,
    parcel: Option<HatchParcel>,
    /// Who holds what out to the hatch, and since when.
    offer: Option<(i32, usize, u64)>,
    shelf: [Option<(usize, u64)>; 3],
    treats: BTreeMap<usize, Treat>,
    /// The one on the tin, and when there will be another.
    tin: Option<usize>,
    baked: u64,
}

/// The number on somebody's robe, 10 to 99: always the same for the same name.
fn robe_number(name: &str) -> u8 {
    let hash = kick_key(name).bytes().fold(0xcbf29ce484222325u64, |h, b| (h ^ b as u64).wrapping_mul(0x100000001b3));
    10 + ((hash ^ hash >> 32) % 90) as u8
}

impl Room {
    pub(crate) fn robed(&self, actor: i32) -> bool {
        self.is_jailed(actor)
    }
    /// Said of whoever has ever had it on: a patch does not take a key away.
    fn robe_row(&self, actor: i32, p: &Player, row: &mut Value) {
        if self.jail.had.contains(&actor) {
            row["robe"] = json!(if self.robed(actor) { robe_number(&p.name) } else { 0 });
        }
    }

    // ---- visits
    /// On the guard's side of the bars, on foot: a friend or a host.
    fn at_the_bars(&self, actor: i32) -> bool {
        self.players.get(&actor).is_some_and(|p| p.mine && p.role.visit.is_some() && !p.role.flying) && !self.is_jailed(actor)
    }
    pub(crate) fn jail_guest(&self, actor: i32) -> bool {
        self.jail.life.guests.contains_key(&actor) && self.at_the_bars(actor)
    }
    /// To the bars before `whom`; 0: back.
    fn jail_call(&mut self, actor: i32, whom: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let host = p.role.kind == StageRole::Host;
        if self.is_jailed(actor) {
            return Err("jailed".into());
        }
        if whom == 0 {
            if !self.at_the_bars(actor) {
                return Err("not_visiting".into());
            }
            self.guest_home(actor);
            return Ok(());
        }
        self.quest_def()?;
        if !self.is_jailed(whom) || self.jail.escape.runs(whom) {
            return Err("not_jailed".into());
        }
        if host {
            return self.role_visit(actor, PRISON_ROOM);
        }
        if self.jail_guest(actor) {
            self.jail.life.guests.get_mut(&actor).unwrap().whom = whom;
            return Ok(());
        }
        let p = &self.players[&actor];
        let at = self.physics.bodies[p.body].translation();
        if p.role.flying || p.role.hidden || p.role.at_desk || p.mine || p.wing.is_some() || p.role.visit.is_some() || p.in_doorway() || p.aloft(self.library_door, at) || p.gliding
            || self.activities.riding(&actor) || self.quest.party.active(actor) || self.karaoke_on_stage(actor)
            || self.microphone_owner == actor || self.broadcast == actor
        {
            return Err("visit_busy".into());
        }
        if self.jail.life.guests.len() >= GUESTS_MOST {
            return Err("visit_full".into());
        }
        self.bars_place(actor)?;
        self.jail.life.guests.insert(actor, JailGuest { whom, out: 0 });
        self.jail.work.guard_job(self.tick, Guard::Look, actor, None);
        Ok(())
    }
    /// Set down in the guard's passage, on foot, with what they have in the hand.
    fn bars_place(&mut self, actor: i32) -> Result<()> {
        let index = self.quest_def()?.rooms.len();
        let p = &self.players[&actor];
        let back = match p.role.visit {
            Some(_) => p.role.return_position,
            None => (p.seat.is_none() && !self.activities.riding(&actor)).then(|| self.physics.bodies[p.body].translation()),
        };
        let guard = self.jail.work.guard_at(self.tick);
        let at = prison_plan().look.iter().map(|s| self.map.point(PRISON_AT) + Vector::from_array(*s) + Vector::Y * 0.9)
            .find(|at| {
                let off = *at - self.map.point(PRISON_AT);
                (off.x - guard[0]).hypot(off.z - guard[1]) > 0.9 && self.role_clear(actor, *at)
            }).ok_or("visit_no_room")?;
        self.warp_with(actor, at, false);
        let p = self.players.get_mut(&actor).unwrap();
        p.mine = true;
        p.role.visit = Some(index);
        p.role.return_position = back;
        let (tick, off) = (self.tick, at - self.map.point(PRISON_AT));
        self.jail.work.tell(tick, "visit", off, actor);
        Ok(())
    }
    fn guest_home(&mut self, actor: i32) {
        let at = self.role_return_point(actor).unwrap_or_else(|_| self.hall_point(actor));
        let (tick, out) = (self.tick, Vector::from_array(prison_plan().life.way_out));
        self.jail.work.tell(tick, "leave", out, actor);
        self.warp_with(actor, at, true);
        self.players.get_mut(&actor).unwrap().role.return_position = None;
        self.jail.life.guests.remove(&actor);
    }
    /// What the hands of somebody at the bars may not do. A friend may do only what is named here.
    fn bars_refuse(&self, actor: i32, action: &Action) -> bool {
        if let Action::PropGrab { prop, .. } = action {
            return !self.giftable(*prop);
        }
        if self.players[&actor].role.kind == StageRole::Host {
            return matches!(action, Action::QuestPress { .. } | Action::SnowMake { .. });
        }
        match action {
            Action::FestiveUse { kind, .. } => *kind >= FESTIVE_STOCKED,
            Action::PropRelease | Action::PropThrow { .. } | Action::PropDistance { .. } | Action::DrinkSip { .. } | Action::DrinkSplash { .. }
            | Action::Expression { .. } | Action::Costume { .. } | Action::Colors { .. } | Action::Screen { .. } | Action::Quest { .. }
            | Action::RolePrimary | Action::RoleFlight | Action::RoleBroadcast | Action::RoleGoto { .. } | Action::RoleFollow { .. }
            | Action::DjTrack { .. } | Action::HallLights { .. } => false,
            _ => true,
        }
    }

    // ---- what is brought
    /// To be eaten or drunk: a cup, a marshmallow on its stick, a gingerbread.
    fn giftable(&self, prop: usize) -> bool {
        self.drinks.iter().any(|d| d.prop == prop) || self.festive.items.get(&prop).is_some_and(|i| i.kind == MARSHMALLOW && i.owner == 0)
            || self.treat_of(prop).is_some()
    }
    fn treat_of(&self, prop: usize) -> Option<usize> {
        self.jail.life.treats.keys().copied().find(|l| self.snow.lumps[*l].prop == prop)
    }
    /// A warp that leaves in the hand what may be passed to a prisoner. Gingerbread stays in the mine.
    fn warp_with(&mut self, actor: i32, at: Vector, out: bool) {
        let gift = self.players.get(&actor).and_then(|p| p.grab.as_ref()).map(|g| g.prop)
            .filter(|prop| self.giftable(*prop) && self.prop_holders(*prop).count() == 1 && !(out && self.treat_of(*prop).is_some()));
        self.warp(actor, at, None);
        let Some(prop) = gift else { return };
        self.thing_put(prop, at + Vector::Y * 0.25, false);
        self.jail.life.carried.insert(actor, Carried { prop, since: self.tick, handed: 0 });
    }
    /// A thing set somewhere, upright and at rest, to stay there or to be moved.
    fn thing_put(&mut self, prop: usize, at: Vector, loose: bool) {
        let lying = self.festive.items.contains_key(&prop);
        let turn = if lying { Rotation::from_rotation_z(std::f32::consts::FRAC_PI_2) } else { Rotation::IDENTITY };
        self.props[prop].still = 0;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(if loose { RigidBodyType::Dynamic } else { RigidBodyType::Fixed }, true);
        body.set_position(Pose::from_parts(at, turn), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
    }
    /// How high its middle is over what it stands on.
    fn thing_stands(&self, prop: usize) -> f32 {
        if let Some(lump) = self.treat_of(prop) {
            return self.snow.lumps[lump].radius;
        }
        let half = self.map.props[prop].shape.half_extent();
        if self.festive.items.contains_key(&prop) { half.x } else { half.y }
    }
    fn thing_home(&mut self, prop: usize) {
        if let Some(drink) = self.drinks.iter().position(|d| d.prop == prop) {
            self.cup_back(drink);
        } else if let Some(lump) = self.treat_of(prop) {
            self.coal_home(lump);
        } else {
            self.physics.bodies[self.props[prop].body].set_body_type(RigidBodyType::Dynamic, true);
        }
    }
    fn hand_over(&mut self, actor: i32, prop: usize) {
        let handed = &mut self.jail.life.handed;
        handed.push_back((actor, prop, self.tick));
        if handed.len() > 16 {
            handed.pop_front();
        }
        self.revision += 1;
    }

    fn life_step(&mut self) {
        let tick = self.tick;
        if !self.jail.life.handed.is_empty() {
            self.jail.life.handed.retain(|h| tick < h.2 + span(HANDED_LASTS));
        }
        for (actor, c) in self.jail.life.carried.clone() {
            let body = self.props[c.prop].body;
            if self.prop_holders(c.prop).next().is_some() {
                self.physics.bodies[body].set_body_type(RigidBodyType::Dynamic, true);
                self.jail.life.carried.remove(&actor);
            } else if c.handed > 0 && tick > c.handed + span(HAND_WAITS) || tick > c.since + span(HANDED_LASTS) || !self.players.contains_key(&actor) {
                // Their hand is not closed: it is set down upright before their feet, and not dropped.
                self.jail.life.carried.remove(&actor);
                let at = self.physics.bodies[body].translation();
                let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
                let own = self.props[c.prop].collider;
                let floor = |handle: ColliderHandle, _: &Collider| handle != own && !people.contains(&handle);
                let down = self.physics.cast_ray(&Ray::new(at, Vector::NEG_Y), 3., true, QueryFilter::default().exclude_sensors().predicate(&floor)).map_or(0.9, |(_, d)| d);
                let stands = self.thing_stands(c.prop) + 0.005;
                self.thing_put(c.prop, at + Vector::Y * (stands - down), true);
                self.revision += 1;
            } else if c.handed == 0 && self.players[&actor].input.is_some() {
                if let Ok(pose) = self.take_pose(actor, c.prop) {
                    self.thing_put(c.prop, pose.translation, false);
                }
                self.jail.life.carried.get_mut(&actor).unwrap().handed = tick;
                self.hand_over(actor, c.prop);
            }
        }
        self.guests_step();
        self.parcel_step();
        self.tin_step();
        self.treats_step();
    }
    fn guests_step(&mut self) {
        let (tick, centre) = (self.tick, self.map.point(PRISON_AT));
        for (actor, g) in self.jail.life.guests.clone() {
            if !self.jail_guest(actor) {
                self.jail.life.guests.remove(&actor);
                continue;
            }
            let at = self.physics.bodies[self.players[&actor].body].translation() - centre;
            if g.out > 0 && tick >= g.out + span(GUEST_LINGERS) || at.z > prison_plan().shelf_line() || self.quest.party.active(actor) || self.karaoke_on_stage(actor) {
                self.guest_home(actor);
            } else if self.is_jailed(g.whom) && !self.jail.escape.runs(g.whom) {
                self.jail.life.guests.get_mut(&actor).unwrap().out = 0;
            } else if g.out == 0 {
                self.jail.life.guests.get_mut(&actor).unwrap().out = tick;
            }
        }
    }
    /// A thing held to the hatch from outside is set on the shelf, the Nutcracker comes and puts his nose to it, and it goes in.
    fn parcel_step(&mut self) {
        let (tick, centre) = (self.tick, self.map.point(PRISON_AT));
        let plan = prison_plan();
        let shelf = centre + Vector::from_array(plan.life.shelf);
        for place in 0..HATCH_PLACES.len() {
            let Some((prop, since)) = self.jail.life.shelf[place] else { continue };
            if self.prop_holders(prop).next().is_some() {
                self.physics.bodies[self.props[prop].body].set_body_type(RigidBodyType::Dynamic, true);
                self.jail.life.shelf[place] = None;
                self.revision += 1;
            } else if tick > since + span(HATCH_KEEPS) {
                self.jail.life.shelf[place] = None;
                self.thing_home(prop);
                self.revision += 1;
            }
        }
        let Some(p) = self.jail.life.parcel else {
            if !self.jail.inside.is_empty() {
                self.parcel_taken_in(shelf);
            }
            return;
        };
        let stands = Vector::Y * self.thing_stands(p.prop);
        let beside = self.guard_beside(plan.guard.hatch);
        if p.goes > 0 {
            let k = ((tick - p.goes) as f32 / span(HATCH_SLIDES).max(1) as f32).min(1.);
            let k = k * k * (3. - 2. * k);
            let at = shelf + stands + Vector::new(HATCH_PLACES[p.place] * k, 0., HATCH_OUT + (HATCH_IN - HATCH_OUT) * k);
            self.thing_put(p.prop, at, false);
            if k >= 1. {
                self.jail.life.shelf[p.place] = Some((p.prop, tick));
                self.jail.life.parcel = None;
                self.revision += 1;
            }
            return;
        }
        let w = &mut self.jail.work;
        let (looks, comes) = (w.guard.state == Guard::Look && w.guard.target == PARCEL, w.guard.next == Some((Guard::Look, PARCEL)));
        if !looks && !comes {
            if w.guard.state == Guard::Nod {
                w.guard_do(tick, Guard::Wake, 0);
            } else if w.guard.state != Guard::Wake || tick >= w.guard.until {
                w.guard_job(tick, Guard::Look, PARCEL, Some(beside));
            }
        }
        if looks && tick >= w.guard.from + span(SNIFF) || tick > p.from + span(SNIFF_WAITS) {
            w.tell(tick, "through", Vector::from_array(plan.life.shelf), p.by);
            self.jail.life.parcel.as_mut().unwrap().goes = tick;
            self.revision += 1;
        }
    }
    /// Where the Nutcracker stands for a job at that place: there, or a step aside from whoever is at the bars, who would
    /// have nothing but his back before their eyes.
    fn guard_beside(&self, to: [f32; 2]) -> [f32; 2] {
        let centre = self.map.point(PRISON_AT);
        let there: Vec<Vector> = self.players.iter().filter(|(a, _)| self.at_the_bars(**a)).map(|(_, p)| self.physics.bodies[p.body].translation() - centre).collect();
        let [low, high] = [prison_plan().guard.route[0][0], 1.35];
        [0., -1.05, 0.95, -1.7, -2.4, -3.1].iter().map(|by| [(to[0] + by).clamp(low, high), to[1]])
            .find(|at| there.iter().all(|p| (p.x - at[0]).hypot(p.z - at[1]) > 0.88)).unwrap_or(to)
    }
    fn parcel_taken_in(&mut self, shelf: Vector) {
        let Some(place) = self.jail.life.shelf.iter().position(Option::is_none) else { return };
        let hand = shelf + Vector::new(0., 0.12, HATCH_OUT);
        let offers = |a: i32, p: &Player, prop: usize| {
            let (to, input) = (shelf + Vector::Y * 0.15 - self.eye(p), p.input.as_ref());
            self.at_the_bars(a) && self.giftable(prop) && ((self.physics.bodies[self.props[prop].body].translation() - hand).length() < HATCH_SILL
                || to.length() < HATCH_REACH && input.is_some_and(|i| aim(i.yaw, i.pitch).dot(to.normalize_or(Vector::Y)) > HATCH_LOOKS))
        };
        let offer = self.players.iter().filter_map(|(a, p)| Some((*a, p, p.grab.as_ref()?.prop))).find(|(a, p, prop)| offers(*a, p, *prop)).map(|(a, _, prop)| (a, prop));
        let Some((by, prop)) = offer else {
            self.jail.life.offer = None;
            return;
        };
        let since = self.jail.life.offer.filter(|o| (o.0, o.1) == (by, prop)).map_or(self.tick, |o| o.2);
        self.jail.life.offer = Some((by, prop, since));
        if self.tick < since + span(HATCH_OFFER) {
            return;
        }
        self.jail.life.offer = None;
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) { p.grab = None; }
            if p.hand_prop.is_some_and(|(h, _)| h == prop) { p.hand_prop = None; }
        }
        let stands = Vector::Y * self.thing_stands(prop);
        self.thing_put(prop, shelf + stands + Vector::Z * HATCH_OUT, false);
        self.jail.life.parcel = Some(HatchParcel { prop, by, place, from: self.tick, goes: 0 });
        let tick = self.tick;
        self.jail.work.tell(tick, "parcel", Vector::from_array(prison_plan().life.shelf), by);
        self.revision += 1;
    }

    // ---- gingerbread
    /// A bite of the one in the hand.
    fn treat_bite(&mut self, actor: i32) -> Result<()> {
        let tick = self.tick;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if !p.mine || p.role.flying {
            return Err("out_of_reach".into());
        }
        let (centre, eye) = (self.map.point(PRISON_AT), self.eye(p));
        if self.jail.work.did.get(&actor).is_some_and(|t| tick < t + span(0.45)) {
            return Err("too_soon".into());
        }
        let lump = p.grab.as_ref().and_then(|g| self.treat_of(g.prop)).ok_or("not_holding")?;
        self.jail.work.did.insert(actor, tick);
        let treat = self.jail.life.treats.get_mut(&lump).unwrap();
        treat.bites += 1;
        let bites = treat.bites;
        if bites >= TREAT_BITES {
            self.coal_home(lump);
        }
        self.jail.work.tell_row(tick, "bite", eye - centre - Vector::Y * 0.12, actor, bites as u32);
        self.revision += 1;
        Ok(())
    }
    /// While a friend is there one stands on the tin, to be taken with the hand as anything is; a little after it another.
    fn tin_step(&mut self) {
        let (tick, centre) = (self.tick, self.map.point(PRISON_AT));
        if let Some(lump) = self.jail.life.tin {
            let prop = self.snow.lumps[lump].prop;
            if !self.jail.life.treats.contains_key(&lump) {
                self.jail.life.tin = None;
            } else if self.prop_holders(prop).next().is_some() {
                self.physics.bodies[self.props[prop].body].set_body_type(RigidBodyType::Dynamic, true);
                self.jail.life.tin = None;
                self.jail.life.baked = tick + span(TIN_AGAIN);
                let by = self.prop_holders(prop).next().unwrap_or(0);
                self.jail.work.tell(tick, "treat", Vector::from_array(prison_plan().life.tin), by);
                self.revision += 1;
            }
            return;
        }
        if tick < self.jail.life.baked || self.jail.life.treats.len() >= TREATS_MOST || self.jail.inside.is_empty() || !self.players.keys().any(|a| self.at_the_bars(*a)) {
            return;
        }
        let at = centre + Vector::from_array(prison_plan().life.tin) + Vector::from_array(TIN_TOP);
        let Some(lump) = self.coal_take(TREAT_SIZE, at, Vector::ZERO) else { return };
        self.jail.life.treats.insert(lump, Treat { bites: 0, touched: tick });
        let prop = self.snow.lumps[lump].prop;
        self.thing_put(prop, at, false);
        self.jail.life.tin = Some(lump);
    }
    fn treats_step(&mut self) {
        if self.jail.life.treats.is_empty() {
            return;
        }
        let (tick, centre) = (self.tick, self.map.point(PRISON_AT));
        for lump in self.jail.life.treats.keys().copied().collect::<Vec<_>>() {
            let prop = self.snow.lumps[lump].prop;
            let at = self.physics.bodies[self.props[prop].body].translation() - centre;
            let kept = self.prop_holders(prop).next().is_some() || self.physics.bodies[self.props[prop].body].is_fixed();
            if kept {
                self.jail.life.treats.get_mut(&lump).unwrap().touched = tick;
            }
            let lost = at.x > PRISON_HALF[0] || at.x < -self.jail.west(tick) || at.z.abs() > PRISON_HALF[1] || at.y < -0.5;
            if lost || tick > self.jail.life.treats[&lump].touched + span(TREAT_LIES) {
                self.coal_home(lump);
                self.jail.work.tell(tick, "swept", at, 0);
                self.revision += 1;
            }
        }
    }
    /// Nobody is shut in any more: what stood in the hatch goes home.
    fn life_empty(&mut self) {
        let life = &mut self.jail.life;
        let mut things: Vec<usize> = life.shelf.iter_mut().filter_map(|s| s.take()).map(|s| s.0).collect();
        things.extend(life.parcel.take().map(|p| p.prop));
        things.into_iter().for_each(|prop| self.thing_home(prop));
        for lump in self.jail.life.treats.keys().copied().collect::<Vec<_>>() {
            self.coal_home(lump);
        }
    }
    fn life_put(&self, block: &mut Value) {
        let life = &self.jail.life;
        block["guests"] = json!(life.guests.iter().map(|(a, g)| (a.to_string(), json!(g.whom))).collect::<serde_json::Map<String, Value>>());
        block["handed"] = json!(life.handed);
        block["parcel"] = life.parcel.map_or(Value::Null, |p| json!([if self.treat_of(p.prop).is_some() { "treat" } else { "thing" }, p.prop, p.by, p.from, p.goes]));
        block["treats"] = json!(life.treats.iter().map(|(l, t)| (l.to_string(), json!(t.bites))).collect::<serde_json::Map<String, Value>>());
    }
}
/// The target of a look of the guard's that means what lies in the hatch.
const PARCEL: i32 = -1;
impl PrisonPlan {
    /// Past this one would be among the prisoners.
    fn shelf_line(&self) -> f32 {
        self.life.shelf[2]
    }
}
