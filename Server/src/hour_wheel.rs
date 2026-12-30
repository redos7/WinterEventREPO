// (2.35) The hour wheel's thirteenth hour (Mod/HourWorkshop.cs draws it).
//
// Whoever goes three times round the wheel against its hands hears it strike thirteen; then a gate stands open for them in
// the rail of the run below, and behind it is a workshop. Two minutes later the clocks there go again, and whoever has not
// walked out by the end is set down by the gate. The world alone counts: it knows where everybody is.
//
// Everybody counts for themselves. Those who came nearly as far beside the first are struck with them, and share the hour.
// Two rules keep it safe whatever else happens (a call to a quest, a game, a lost connection, a restart): the gate is
// open only for those whose hour is running, and anybody else found behind it is set down in the wheel.
const LOOP_RUN: f32 = 53.;
const LOOP_BEND: f32 = 5. * std::f32::consts::PI;
const LOOP: f32 = 2. * (LOOP_RUN + LOOP_BEND);
const HOUR_LAPS: f32 = 3.;
/// How far behind the first a companion may be and still be struck with them, in laps.
const HOUR_BEHIND: f32 = 0.4;
const HOUR_EVERY: u64 = crate::ticks(0.1);
/// Thirteen strokes 0.95 s apart, and the last one's ringing.
const HOUR_OPEN: u64 = crate::ticks(13.5);
const HOUR_WAIT: u64 = crate::ticks(90.);
/// The clocks stand for two minutes, start one by one, and that is all.
const HOUR_STAY: u64 = crate::ticks(140.);
/// The gate's middle, from the well's lip, and the gear on the bench.
const HOUR_GATE: [f32; 2] = [6.05, 55.8];
const HOUR_GEAR: Vector = Vector::new(15.8, -26., 55.05);
const HOUR_GEAR_REACH: f32 = 2.4;
pub const HOUR_GEAR_KEY: &str = "StarlightCabaret.hour.gear";
pub const HOUR_LAPS_KEY: &str = "StarlightCabaret.hour.laps";

/// How far round the belt: along the floor, up the far bend, back over the ceiling, down the near one (HourLoop in Mod).
fn loop_at(q: Vector) -> Option<f32> {
    let (side, below) = ((q.x - 4.5).abs(), -22. - q.y);
    if side > 5.4 || below.abs() > 5.9 || !(30. ..=99.).contains(&q.z) {
        None
    } else if q.z > 93. {
        Some(LOOP_RUN + 5. * (q.z - 93.).atan2(below))
    } else if q.z >= 40. {
        Some(if below >= 0. { q.z - 40. } else { LOOP_RUN + LOOP_BEND + 93. - q.z })
    } else if side > 2.4 {
        Some(2. * LOOP_RUN + LOOP_BEND + 5. * (40. - q.z).atan2(-below))
    } else {
        (below >= 0.).then_some(0.)
    }
}
fn loop_step(from: f32, to: f32) -> f32 {
    let d = to - from;
    if d > LOOP / 2. { d - LOOP } else if d < -LOOP / 2. { d + LOOP } else { d }
}
/// Behind the gate. A body in the wheel cannot have its middle this near the rail (it is 0.2 m round).
fn in_workshop(q: Vector) -> bool {
    (HOUR_GATE[0] - 0.14..=17.).contains(&q.x) && (51.5..=60.).contains(&q.z) && (-28. ..=-23.).contains(&q.y)
}

/// Somebody's lap, whoever it was: how long after its beginning each part was reached, and how far to the side. Kept for
/// the evening, in memory only: no actor, no name and nothing made from one.
struct PastLap {
    at: u64,
    colour: u8,
    way: bool,
    from: f32,
    marks: Vec<(u16, i8)>,
}
const LAP_MARKS: usize = 32;
const LAPS_KEPT: usize = 3;

#[derive(Default)]
struct HourWalk {
    s: Option<f32>,
    /// Against the hands, in metres; never above zero: a lap with them takes one back, but none in advance.
    wound: f32,
    laps: i32,
    struck: u64,
    entered: u64,
    /// How far they had come when it struck: who of a company was first.
    lead: f32,
    /// They have been behind the gate themselves, this hour.
    arrived: bool,
    /// Once anything was said of them it is always said: a patch never takes a key away.
    told: bool,
    // The lap being made, for those who come later.
    far: f32,
    from: f32,
    begun: u64,
    marks: Vec<(u16, i8)>,
}
impl HourWalk {
    fn forget(&mut self) {
        *self = Self { told: self.told, ..Default::default() };
    }
    fn told(&self) -> [i32; 3] {
        let clock = |t: u64| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        [self.laps, clock(self.struck), clock(self.entered)]
    }
    /// One place after another. A whole lap, once it is made.
    fn go(&mut self, tick: u64, q: Vector, s: f32) -> Option<(bool, f32, Vec<(u16, i8)>)> {
        let d = self.s.map_or(0., |from| loop_step(from, s));
        if d.abs() > 1.5 {
            self.forget();
        }
        if self.s.is_none() {
            (self.far, self.from, self.begun) = (0., s, tick);
            self.marks.clear();
        }
        self.s = Some(s);
        let d = if d.abs() > 1.5 { 0. } else { d };
        self.wound = (self.wound + d).min(0.);
        let whole = (-self.wound / LOOP).floor() as i32;
        // Standing about on the line does not make it flicker.
        if whole > self.laps || -self.wound < self.laps as f32 * LOOP - 6. {
            self.laps = whole;
        }
        let ahead = self.far.abs();
        self.far += d;
        if self.far.abs() < ahead - 0.01 && !self.marks.is_empty() && self.far.abs() < (self.marks.len() as f32 - 1.) * LOOP / LAP_MARKS as f32 - 5. {
            (self.far, self.from, self.begun) = (0., s, tick);
            self.marks.clear();
        }
        while self.marks.len() <= LAP_MARKS && self.far.abs() >= self.marks.len() as f32 * LOOP / LAP_MARKS as f32 {
            let after = ((tick - self.begun) as f64 * 10. / crate::TICK_HZ as f64).min(60_000.) as u16;
            self.marks.push((after, ((q.x - 4.5) * 10.).round().clamp(-60., 60.) as i8));
        }
        if self.marks.len() <= LAP_MARKS {
            return None;
        }
        let lap = (self.far > 0., self.from, std::mem::take(&mut self.marks));
        (self.far, self.from, self.begun) = (0., s, tick);
        Some(lap)
    }
}

#[derive(Default)]
pub(crate) struct HourWheel {
    walks: BTreeMap<i32, HourWalk>,
    past: Vec<PastLap>,
    past_at: u64,
    /// How many came in through the gate this evening.
    arrivals: u32,
}
impl HourWheel {
    /// Another evening begins: its own guests' laps.
    fn forget_laps(&mut self) {
        self.past.clear();
    }
    fn properties(&self) -> Vec<i32> {
        let mut all = vec![];
        for lap in &self.past {
            all.extend([crate::activities::Activities::clock(lap.at), lap.colour as i32 | (lap.way as i32) << 8, (lap.from * 10.) as i32]);
            all.extend(lap.marks.iter().map(|(t, x)| (*t as i32) << 8 | (*x as i32 + 128)));
        }
        all
    }
}

fn body_colour(p: &Player) -> u8 {
    p.colors.get(..2).and_then(|c| u8::from_str_radix(c, 16).ok()).unwrap_or(0)
}

/// The gate's own layer: solid for everybody in the library but those it is open for.
fn gate_groups() -> InteractionGroups {
    let mut groups = InteractionGroups::all();
    groups.memberships = Group::GROUP_3;
    groups.filter = Group::GROUP_3;
    groups
}

fn install_workshop(physics: &mut PhysicsWorld, door: Vector) {
    static PLATES: std::sync::OnceLock<Vec<[f32; 8]>> = std::sync::OnceLock::new();
    let plates = PLATES.get_or_init(|| serde_json::from_str(include_str!("../data/hour_workshop.json")).expect("invalid workshop"));
    for (i, &[x, y, z, w, h, d, ..]) in plates.iter().enumerate() {
        physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .position(Pose::from_parts(well_origin(door) + Vector::new(x, y, z), Rotation::IDENTITY))
                .collision_groups(if i == 0 { gate_groups() } else { door_groups(true) })
                .friction(0.7)
                .build(),
        );
    }
}

impl Room {
    fn hour_tick(&mut self) {
        let Some(door) = self.library_door else { return };
        if self.tick % HOUR_EVERY != 0 {
            return;
        }
        let (well, now) = (well_origin(door), self.tick.max(1));
        let mut hour = std::mem::take(&mut self.hour);
        let here: Vec<(i32, Vector, bool)> = self
            .players
            .iter()
            .filter(|(_, p)| p.in_doorway())
            .map(|(actor, p)| {
                let counts = !p.role.flying && !p.removed && !self.quest.party.active(*actor);
                (*actor, self.physics.bodies[p.body].translation() - well, counts)
            })
            .collect();
        for (actor, walk) in &mut hour.walks {
            if !here.iter().any(|h| h.0 == *actor && h.2) {
                walk.forget();
            }
        }
        for &(actor, q, _) in here.iter().filter(|h| h.2) {
            let behind = in_workshop(q);
            let place = if behind { None } else { loop_at(q) };
            if place.is_none() && !hour.walks.contains_key(&actor) {
                continue;
            }
            let walk = hour.walks.entry(actor).or_default();
            match place {
                Some(s) if walk.struck == 0 => {
                    if let Some((way, from, marks)) = walk.go(now, q, s) {
                        let p = &self.players[&actor];
                        let took = marks.last().map_or(0, |m| m.0);
                        if !p.role.hidden && (150..=1500).contains(&took) && (hour.past.is_empty() || now >= hour.past_at + crate::ticks(60.)) {
                            if hour.past.len() >= LAPS_KEPT {
                                hour.past.remove(0);
                            }
                            hour.past.push(PastLap { at: now, colour: body_colour(p), way, from, marks });
                            hour.past_at = now;
                        }
                    }
                }
                // Struck, they may go where they like in here.
                Some(s) => walk.s = Some(s),
                None if behind && walk.struck != 0 => {}
                None => walk.forget(),
            }
            walk.told |= walk.laps > 0;
        }
        // Thirteen: for the first of them, and for whoever is close behind.
        if hour.walks.values().any(|w| w.struck == 0 && -w.wound >= HOUR_LAPS * LOOP) {
            for walk in hour.walks.values_mut() {
                if walk.struck == 0 && -walk.wound >= (HOUR_LAPS - HOUR_BEHIND) * LOOP {
                    walk.lead = -walk.wound;
                    (walk.struck, walk.laps, walk.wound, walk.told) = (now, HOUR_LAPS as i32, 0., true);
                    walk.marks.clear();
                }
            }
            self.revision += 1;
        }
        // The hour of a company begins with the first of them behind the gate.
        for &(actor, q, _) in &here {
            let Some(walk) = hour.walks.get(&actor) else { continue };
            let struck = walk.struck;
            if struck != 0 && walk.entered == 0 && now >= struck + HOUR_OPEN && in_workshop(q) && q.x > 7. {
                for walk in hour.walks.values_mut().filter(|w| w.struck == struck) {
                    walk.entered = now;
                }
                self.revision += 1;
            }
        }
        // Who has come in since, the furthest in first; told one by one below, once the walks are back in their place.
        let mut arrived: Vec<(i32, f32)> = vec![];
        for &(actor, q, _) in &here {
            // Crossing the threshold starts the shared timer, but falling through it
            // must not consume a gear owner's only chance to qualify on arrival.
            if self.players[&actor].tumble.is_some() {
                continue;
            }
            if let Some(walk) = hour.walks.get_mut(&actor).filter(|w| w.entered != 0 && !w.arrived && in_workshop(q) && q.x > 7.) {
                walk.arrived = true;
                arrived.push((actor, q.x));
            }
        }
        arrived.sort_by(|a, b| b.1.total_cmp(&a.1));
        // Of several at once the one whose third lap was done first.
        let first = |a: i32| hour.walks.get(&a).map_or((u64::MAX, 0.), |w| (w.struck, -w.lead));
        let mut finders: Vec<i32> = arrived.iter().map(|a| a.0).collect();
        finders.sort_by(|a, b| { let (a, b) = (first(*a), first(*b)); a.0.cmp(&b.0).then(a.1.total_cmp(&b.1)) });
        for walk in hour.walks.values_mut().filter(|w| w.struck != 0) {
            let over = if walk.entered != 0 { now >= walk.entered + HOUR_STAY } else { now >= walk.struck + HOUR_OPEN + HOUR_WAIT };
            if over {
                walk.forget();
                self.revision += 1;
            }
        }
        for (actor, p) in &mut self.players {
            let open = hour.walks.get(actor).is_some_and(|w| w.struck != 0 && now >= w.struck + HOUR_OPEN);
            if p.hour_open != open {
                p.hour_open = open;
                self.physics.colliders[p.collider].set_collision_groups(p.walk_groups());
            }
        }
        self.hour = hour;
        for actor in finders {
            if self.finery_quest_ready(actor, 0) {
                self.finery_arrived(actor, 0);
            }
        }
        for (actor, _) in arrived {
            self.hour_arrived(actor);
        }
        for (actor, q, _) in here {
            let p = &self.players[&actor];
            if in_workshop(q) && !p.hour_open && !p.role.flying {
                self.hour_lead_out(actor, well);
            }
        }
        if self.tick % crate::ticks(1.) == 0 && !self.activities.gears.is_empty() {
            for p in self.players.values_mut() {
                p.brass_gear = p.finery_identity.is_some_and(|id| self.activities.gears.contains(&id));
            }
        }
    }
    /// THE place where somebody comes into the workshop: once for each guest and hour, in the order they came through the
    /// gate, on their own feet and with an hour of their own. Whatever is to happen on arrival is called from here.
    fn hour_arrived(&mut self, _actor: i32) {
        self.hour.arrivals += 1;
    }
    /// Beside the gate, on the run below, clear of whoever stands there.
    fn hour_lead_out(&mut self, actor: i32, well: Vector) {
        let spot = |i: usize| {
            let z = (i / 3 + 1) / 2;
            let along = if i / 3 % 2 == 0 { z as f32 } else { -(z as f32) };
            well + Vector::new(4.5 + [0., 0.8, -0.8][i % 3], -26.15, HOUR_GATE[1] + along)
        };
        let at = (0..39).map(spot).find(|at| self.role_clear(actor, *at)).unwrap_or_else(|| spot(0));
        self.warp(actor, at, None);
        if let Some(p) = self.players.get_mut(&actor) {
            p.set_doorway(&mut self.physics, true);
        }
    }
    fn hour_put(&self, state: &mut Value) {
        if self.library_door.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("thirteenth_hour"));
        state["properties"][HOUR_LAPS_KEY] = json!(self.hour.properties());
    }
    fn hour_row(&self, actor: i32, p: &Player, row: &mut Value) {
        if let Some(walk) = self.hour.walks.get(&actor).filter(|w| w.told) {
            row["hour"] = json!(walk.told());
        }
        if p.brass_gear {
            row["brass_gear"] = json!(true);
        }
    }
    /// A whole reset of the room makes another one: what a guest took home is still theirs.
    pub(crate) fn gears_carry(&mut self, old: &mut Room) {
        self.activities.gears = std::mem::take(&mut old.activities.gears);
    }
    /// The gear on the bench: one a person, for good.
    fn hour_gear(&mut self, actor: i32) -> Result<()> {
        let door = self.library_door.ok_or("unsupported_property")?;
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        let q = self.physics.bodies[p.body].translation() - well_origin(door);
        if p.removed || !p.in_doorway() || !p.hour_open || p.tumble.is_some() || !in_workshop(q) || q.distance(HOUR_GEAR) > HOUR_GEAR_REACH {
            return Err("out_of_reach".into());
        }
        let who = p.finery_identity.ok_or("out_of_reach")?;
        if !p.brass_gear {
            p.brass_gear = true;
            crate::activities::keep_gear(&mut self.activities.gears, who);
            self.revision += 1;
        }
        // The first visit can complete the quest at the workbench itself.
        if self.finery_quest_ready(actor, 0) {
            self.finery_arrived(actor, 0);
        }
        Ok(())
    }
}
