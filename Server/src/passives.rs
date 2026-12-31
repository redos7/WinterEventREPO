// (2.36) A small thing each of the four (finery.rs) does while its owner has it on. Nothing here is asked for by a client:
// the world knows who has which on, and says so with one number on their row, `passive` (0 nothing just now; the key is
// there once they have had any of the four). Mod/Passives.cs draws what comes of it; an older client never looks.
//
// All of it rests while its owner plays anything: a quest room, the host's hunt, tag, hide and seek, a song of theirs. The
// glow of the last one also rests for a bystander while people hide from one another: it would give away whoever is beside
// them.
//
// 1: every sparkler they light burns SPARKLER_LONG seconds, in the hand or out of it. As long as anybody's once the owner has
//    something else on, or plays.
// 2: a snowball at the head bounces off (`chimes` of the snow). It counts for its thrower, staggers and may knock down as
//    any other: the dice are the same. And a snowball is packed in half the time.
// 3: drawn only.
// 4, 5: a jump comes down at no more than SINK (5: without the glow). Never higher, and only for a client that foresees it
//    (Input.light): its motor carries two more numbers at the end.
pub(crate) const PASSIVE_CLOCK: u8 = 1;
pub(crate) const PASSIVE_GLOBE: u8 = 2;
pub(crate) const PASSIVE_LIGHTS: u8 = 4;
const PASSIVE_LIGHTS_DIM: u8 = 5;
/// The film star's: drawn and heard only. A client from before it takes any number from 4 up for the gentle jump and would
/// foresee one, so this never goes out as `passive` but as `reel`.
const PASSIVE_FILM: u8 = 6;
/// Jump plumage is cosmetic and uses its own flag for the same reason.
const PASSIVE_FIREBIRD: u8 = 7;
const SPARKLER_LONG: f32 = 18.;
/// The most a jump comes down at (m/s; a plain one lands at 8.5), and for how long after the take-off: a jump on the level
/// and a little over.
const SINK: f32 = 5.;
const SINK_SPAN: f32 = 0.76;
const JUMP_SPEED: f32 = JUMP_IMPULSE / BODY_MASS;
/// The glass round the head: its middle under the top of the body, and its radius.
const DOME_DOWN: f32 = 0.2;
const DOME_RADIUS: f32 = 0.33;
/// What of its pace a snowball keeps off the glass, and what it hops up with.
const DOME_KEEPS: f32 = 0.22;
const DOME_HOP: f32 = 1.3;

/// A snowball off the glass, told for three seconds.
#[derive(Clone, Serialize)]
struct Chime {
    n: u32,
    actor: i32,
    at: [f32; 3],
    #[serde(skip)]
    tick: u64,
}

impl Player {
    /// Whether the next jump of theirs comes down gently: the client foresees it, and it is on the estate's own ground.
    fn winged(&self) -> bool {
        self.light && matches!(self.passive, PASSIVE_LIGHTS | PASSIVE_LIGHTS_DIM) && !self.in_doorway() && !self.gliding
    }
    /// The body's speed up as the tick leaves it (before the engine's gravity): `falls`, or what the light step makes of it.
    fn sink(&mut self, before: f32, falls: f32, dt: f32) -> f32 {
        if self.wings <= 0. || self.grounded || !self.winged() {
            self.wings = 0.;
            return falls;
        }
        self.wings = (self.wings - dt).max(0.);
        falls.max(before.min(-SINK) + GRAVITY * dt)
    }
    /// What a press just before the ground builds on: the fall as it would have been, so the hop is no higher for it.
    fn sunk(&self, speed: f32) -> f32 {
        if self.wings > 0. && speed < -0.5 { speed.min(JUMP_SPEED - AIR_GRAVITY * (SINK_SPAN - self.wings)) } else { speed }
    }
}

impl Room {
    fn passive_of(&self, actor: i32, p: &Player) -> u8 {
        if self.moon_hops(actor, p) { return PASSIVE_LIGHTS_DIM; }
        if p.finery_on == 0 || p.wing.is_some() || p.role.flying || p.removed
            || self.quest.party.active(actor)
            || self.quest_playing(actor)
            || self.robed(actor)
            || self.karaoke_on_stage(actor)
        {
            return 0;
        }
        // The Sentinel's clockwork is animated locally. Value 7 is reserved for the Firebird's passive.
        if p.finery_on == 7 {
            return 0;
        }
        if p.finery_on == 6 {
            return if self.quest.party.hiding() { 0 } else { PASSIVE_FIREBIRD };
        }
        if p.finery_on == 5 {
            return PASSIVE_FILM;
        }
        if p.finery_on == PASSIVE_LIGHTS && self.quest.party.hiding() { PASSIVE_LIGHTS_DIM } else { p.finery_on }
    }
    /// At the head of every step, before anybody moves.
    fn passives_tick(&mut self) {
        let mut changed = false;
        let now: Vec<(i32, u8)> = self.players.iter().filter(|(a, p)| p.finery_on > 0 || p.passive > 0 || self.bar.glows.contains_key(a)).map(|(a, p)| (*a, self.passive_of(*a, p))).collect();
        for (actor, passive) in now {
            let p = self.players.get_mut(&actor).unwrap();
            changed |= p.passive != passive;
            p.passive = passive;
            if passive == PASSIVE_LIGHTS_DIM && p.finery_on == 0 { self.bar.hopped.insert(actor); }
        }
        // Each sparkler that was given longer, on its own: as long as anybody's once the owner has something else on, or plays.
        for k in 0..self.festive.events.len() {
            let e = &self.festive.events[k];
            if e.kind != SPARKLER || self.passive(e.actor) == PASSIVE_CLOCK || e.until <= e.start + crate::ticks(SPARKLER_SECONDS as f64) - self.sparkler_used(e.prop) {
                continue;
            }
            // (Not before now: festive_props_step tidies its prop away once it is out.)
            let until = (e.start + crate::ticks(SPARKLER_SECONDS as f64) - self.sparkler_used(e.prop)).max(self.tick);
            changed |= self.festive.events[k].until != until;
            self.festive.events[k].until = until;
        }
        let tick = self.tick;
        self.snow.chimes.retain(|c| tick.saturating_sub(c.tick) < 3 * TICK_HZ as u64);
        self.revision += changed as u64;
    }
    pub(crate) fn passive(&self, actor: i32) -> u8 {
        self.players.get(&actor).map_or(0, |p| p.passive)
    }
    /// What of its time a sparkler had burnt before it was lit this time.
    fn sparkler_used(&self, prop: Option<usize>) -> u64 {
        prop.and_then(|p| self.fires.burnt.get(&p)).copied().unwrap_or(0).min(crate::ticks(SPARKLER_SECONDS as f64))
    }
    /// How long a sparkler lit by them burns, each of them.
    fn sparkler_seconds(&self, actor: i32) -> f32 {
        if self.passive(actor) == PASSIVE_CLOCK { SPARKLER_LONG } else { SPARKLER_SECONDS }
    }
    /// How long they wait from one snowball to the next.
    pub(crate) fn snow_make_ticks(&self, actor: i32) -> u64 {
        if self.passive(actor) == PASSIVE_GLOBE { SNOW_MAKE_TICKS / 2 } else { SNOW_MAKE_TICKS }
    }
    /// A thrown snowball `i` that has just touched `actor` at `on`: whether it is off the glass and on its way.
    fn snow_chimes(&mut self, i: usize, actor: i32, on: Vector) -> bool {
        if self.passive(actor) != PASSIVE_GLOBE || self.snow.lumps[i].radius >= SNOW_SOFT {
            return false;
        }
        let Some(p) = self.players.get(&actor).filter(|p| p.tumble.is_none()) else { return false };
        let top = self.physics.bodies[p.body].translation() + Vector::Y * p.half();
        if on.y <= top.y - 0.32 {
            return false;
        }
        let middle = top - Vector::Y * DOME_DOWN;
        let trail = self.snow.trails[i];
        // Out along the way it came in at, never down into the body.
        let mut out = (on - middle).try_normalize().unwrap_or(Vector::Y);
        out.y = out.y.max(0.15);
        let out = out.normalize();
        let came = trail.pace;
        let back = (came - out * 2. * came.dot(out).min(0.)) * DOME_KEEPS + Vector::Y * DOME_HOP;
        let at = middle + out * (DOME_RADIUS + self.snow.lumps[i].radius);
        let body = self.snow_body(i);
        self.physics.bodies[body].set_translation(at, true);
        self.physics.bodies[body].set_linvel(back, true);
        let l = &mut self.snow.lumps[i];
        (l.was, l.pace, l.grounded) = (back, back.length(), false);
        let trail = &mut self.snow.trails[i];
        (trail.at, trail.told, trail.glass) = (at, true, actor);
        self.snow.chime += 1;
        if self.snow.chimes.len() >= 8 {
            self.snow.chimes.remove(0);
        }
        self.snow.chimes.push(Chime { n: self.snow.chime, actor, at: (middle + out * DOME_RADIUS).to_array(), tick: self.tick });
        self.revision += 1;
        true
    }
}
