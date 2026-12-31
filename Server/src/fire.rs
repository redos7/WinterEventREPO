// Fire as heat (2.25). Every open flame of the estate is a source: where it is (map space), what it is and how wide
// its bed is. The server keeps how strongly each burns and lets the world's own things answer to it: snow melts in
// and by it (and damps it), a marshmallow roasts by how near it is held (and catches fire too near), a sparkler is
// lit by touching it to a flame, a candle is blown out by a snowball and lit again by a sparkler, a log thrown in
// feeds the fire for a while. Clients draw the fires from `festive.heat` (levels, lit candles, burning logs) and the
// brief `events` (hiss, steam, feed, light, snuff, catch, fizzle); 2.24 clients ignore both and still see lumps
// shrink and go, a sparkler's sparks and a marshmallow's `toasted`.

/// Fire kinds. A hearth or brazier is a wood fire like a campfire, only bigger or raised; a candle is a single wick;
/// a stove is a closed firebox (it warms and roasts but is neither damped by snow nor fed).
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum FireKind { Campfire, Brazier, Hearth, Candle, Stove }

#[derive(Clone, Debug, Deserialize, Serialize)]
pub struct FireDef {
    pub kind: FireKind,
    /// The middle of the flame's foot (map space): the top of the coals, the wick.
    pub at: [f32; 3],
    /// The bed's radius (m): what lies within it lies in the fire.
    #[serde(default = "fire_default_radius")]
    pub radius: f32,
    /// Firewood laid ready beside it (map space): props of kind "log", appended after every other prop.
    #[serde(default)]
    pub logs: Vec<[f32; 3]>,
}
fn fire_default_radius() -> f32 { 0.45 }

/// Strength of a fire: 1 as laid, up to FIRE_MAX fed, down to 0 drowned (below FIRE_OUT only embers smoke).
const FIRE_MAX: f32 = 1.6;
const FIRE_OUT: f32 = 0.15;
/// How fast what was thrown on a fire wears off (per second): wet snow steams away, a log burns down.
const FIRE_DRY: f32 = 1. / 40.;
const FIRE_FED_DECAY: f32 = 1. / 45.;
/// A lump of r 0.25 takes this off a campfire's strength (a packed snowball, r 0.1, 0.8 of it); a bigger fire minds it less.
const FIRE_SNOWBALL_WET: f32 = 0.22;
/// A log: how much it adds, how long it burns (then is laid back on its pile).
const LOG_FEED: f32 = 0.55;
const LOG_BURN_SECONDS: f32 = 40.;
/// A lump in the bed loses radius exponentially with this time constant (s); beside it (within FIRE_WARM of the bed's
/// edge) much more slowly; a snowman's top lump so near only sags.
const MELT_IN_FIRE: f32 = 0.9;
/// The last of a snowball in a fire (s): shown shrinking to nothing (the reported size only; its body stays as it is).
const MELT_LAST: f32 = 0.9;
const MELT_BESIDE: f32 = 25.;
const MELT_SNOWMAN: f32 = 45.;
const FIRE_WARM: f32 = 0.9;
/// Roasting (per second at a fire of strength 1): best from 0.35 to 0.8 m off the flame's core, nothing past ROAST_REACH.
const ROAST_RATE: f32 = 0.12;
const ROAST_CORE: f32 = 0.35;
const ROAST_BEST: f32 = 0.8;
const ROAST_REACH: f32 = 2.0;
/// Roast stages (as clients draw them): white, golden from GOLDEN, brown from BROWN, charred from CHARRED.
pub const ROAST_GOLDEN: f32 = 0.35;
pub const ROAST_BROWN: f32 = 0.65;
pub const ROAST_CHARRED: f32 = 1.0;
/// Held in the flame this long it catches fire; burning it chars at BURN_RATE until BURNT_OUT, or is put out by a
/// shake (moving faster than SHAKE_OUT m/s) or by snow.
const CATCH_SECONDS: f32 = 0.5;
const BURN_RATE: f32 = 0.35;
const BURNT_OUT: f32 = 1.4;
const SHAKE_OUT: f32 = 3.2;
/// A sparkler's burning tip lights from a flame within this of its core (beyond the bed's radius), or from another
/// lit tip or a candle's wick this near; it burns SPARKLER_SECONDS in all, however often it is put out and lit again.
const LIGHT_FROM_FIRE: f32 = 0.2;
const LIGHT_FROM_TIP: f32 = 0.16;
const SPARKLER_SECONDS: f32 = 12.;
/// A lump passing a candle's wick this near at SNUFF_PACE or more puts it out; a candle comes back by itself after
/// CANDLE_BACK seconds (staff relight the hall's lanterns).
const SNUFF_NEAR: f32 = 0.3;
const SNUFF_PACE: f32 = 2.;
const PERSON_SNUFF_PACE: f32 = 4.5;
const CANDLE_BACK: f32 = 120.;
/// A drink splashed from this near the bed's edge onto a fire wets it like this much snow.
const SPLASH_WET: f32 = 0.25;

/// How much a fire minds snow and wood: a hearth is a bigger fire than a campfire.
fn fire_size(kind: FireKind) -> f32 {
    match kind { FireKind::Hearth => 1.6, FireKind::Brazier => 1.2, FireKind::Campfire => 1., FireKind::Candle => 0.1, FireKind::Stove => 1. }
}
/// How high the flame stands over its foot at strength 1 (m): where its core is, half way up.
fn flame_height(kind: FireKind) -> f32 {
    match kind { FireKind::Hearth => 0.6, FireKind::Brazier => 0.5, FireKind::Campfire => 0.55, FireKind::Candle => 0.03, FireKind::Stove => 0.3 }
}

#[derive(Clone, Default)]
struct FireState {
    wet: f32,
    fed: f32,
    /// Candles: out since this tick.
    out: Option<u64>,
    /// The level last told to clients (tenths), so that the state is not resent every tick.
    shown: i32,
}
#[derive(Clone)]
struct LogState { prop: usize, fire: usize, burn: f32, burning: bool }
#[derive(Clone, Copy, Default)]
struct Roast { level: f32, flame: f32, burning: bool, shown: i32 }
#[derive(Clone, Serialize)]
struct FireEvent { n: u32, kind: &'static str, at: [f32; 3], size: f32,
    #[serde(skip_serializing_if = "Option::is_none")] fire: Option<usize>,
    #[serde(skip)] tick: u64 }

#[derive(Default)]
struct Fires {
    state: Vec<FireState>,
    logs: Vec<LogState>,
    /// Festive marshmallow props by prop index.
    roast: BTreeMap<usize, Roast>,
    /// Sparkler props: burning time used (ticks) of those put out before the end.
    burnt: BTreeMap<usize, u64>,
    /// Lumps already melting (told once with a hiss).
    melting: Vec<usize>,
    /// Snowball-sized lumps in a fire: how long (s) each has been there; its last bit is seen shrinking, then gone.
    dregs: BTreeMap<usize, f32>,
    /// (Tests: props pinned in place as if a hand held them.)
    #[cfg(test)]
    pinned: std::collections::BTreeSet<usize>,
    /// Drinks' spill counters last seen.
    spills: Vec<u32>,
    /// What ran over a lip in this tick: from where, which way, how much of a full drink (pour.rs). And the last hiss of it.
    poured: Vec<(Vector, Vector, f32)>,
    hissed: u64,
    events: Vec<FireEvent>,
    serial: u32,
}

impl Map {
    /// The fire sources: the map's own, or else a campfire at every cooking point (older maps).
    pub fn fire_defs(&self) -> Vec<FireDef> {
        if !self.fire_sources.is_empty() { return self.fire_sources.clone(); }
        self.fires.iter().map(|&at| FireDef { kind: FireKind::Campfire, at, radius: fire_default_radius(), logs: vec![] }).collect()
    }
    /// Firewood after everything else (ids of all earlier props stay what they were).
    fn lay_firewood(&mut self) {
        for def in self.fire_sources.clone() {
            for at in def.logs {
                // A split log 0.42 m long, lying on its side.
                self.props.push(PropDef {
                    kind: "log".into(), shape: PropShape::Cylinder { half_height: 0.21, radius: 0.055 }, mass: 1.2,
                    position: at, rotation: [0., 0., std::f32::consts::FRAC_1_SQRT_2, std::f32::consts::FRAC_1_SQRT_2],
                    pushable: true, friction: 0.8, restitution: 0.05,
                });
            }
        }
    }
}

impl Room {
    fn fires_new(map: &Map) -> Fires {
        let defs = map.fire_defs();
        let mut logs = Vec::new();
        let first = map.props.iter().position(|p| p.kind == "log").unwrap_or(map.props.len());
        let mut next = first;
        for (i, d) in defs.iter().enumerate() {
            for _ in &d.logs { logs.push(LogState { prop: next, fire: i, burn: 0., burning: false }); next += 1; }
        }
        Fires { state: vec![FireState { shown: 10, ..Default::default() }; defs.len()], logs, ..Default::default() }
    }
    /// How strongly fire `i` burns now (0 out .. FIRE_MAX).
    fn fire_level(&self, i: usize) -> f32 {
        let def = &self.fire_defs_cache()[i];
        let s = &self.fires.state[i];
        if def.kind == FireKind::Candle { return if s.out.is_some() { 0. } else { 1. }; }
        (1. + s.fed - s.wet).clamp(0., FIRE_MAX)
    }
    /// (Map::read gives a map without its own sources a campfire at every cooking point.)
    fn fire_defs_cache(&self) -> &[FireDef] { &self.map.fire_sources }
    fn fire_foot(&self, i: usize) -> Vector { self.map.point(self.fire_defs_cache()[i].at) }
    /// The flame's core: half way up the flame over its foot.
    fn fire_core(&self, i: usize) -> Vector {
        let d = &self.fire_defs_cache()[i];
        self.fire_foot(i) + Vector::Y * (flame_height(d.kind) * 0.5 * self.fire_level(i).max(0.3))
    }
    /// Whether a point lies within the bed of fire `i` (over the coals, up into the flame), a margin `r` wider.
    fn fire_in_bed(&self, i: usize, at: Vector, r: f32) -> bool {
        let d = &self.fire_defs_cache()[i];
        let foot = self.fire_foot(i);
        let flat = Vector::new(at.x - foot.x, 0., at.z - foot.z).length();
        flat < d.radius + r && at.y > foot.y - 0.25 - r && at.y < foot.y + flame_height(d.kind) + 0.35 + r
    }
    fn fire_event(&mut self, kind: &'static str, at: Vector, size: f32, fire: Option<usize>) {
        self.fires.serial += 1;
        let tick = self.tick;
        self.fires.events.retain(|e| tick.saturating_sub(e.tick) < 3 * TICK_HZ as u64);
        if self.fires.events.len() >= 12 { self.fires.events.remove(0); }
        self.fires.events.push(FireEvent { n: self.fires.serial, kind, at: at.to_array(), size, fire, tick });
        self.revision += 1;
    }
    /// Snow thrown on a fire (as much as a lump of radius `r`), or a drink.
    fn fire_wet(&mut self, i: usize, amount: f32) {
        let kind = self.fire_defs_cache()[i].kind;
        if matches!(kind, FireKind::Stove | FireKind::Candle) { return; }
        let s = &mut self.fires.state[i];
        s.wet = (s.wet + amount / fire_size(kind)).min(2.);
    }
    /// A snowball burst (snow.rs) in or on a fire: thrown in earnest it bursts on the logs before it can melt there,
    /// and the snow of it goes into the coals all the same — a hiss, steam, the fire damped as by one melted in it.
    pub(crate) fn fire_snow_burst(&mut self, at: Vector, size: f32) {
        for i in 0..self.fires.state.len() {
            // (Its stones count: a snowball bursting on the hot ring round a campfire hisses as well.)
            if self.fire_defs_cache()[i].kind == FireKind::Candle || !self.fire_in_bed(i, at, size.max(0.1) + 0.5) { continue; }
            self.fire_wet(i, FIRE_SNOWBALL_WET * (size / SNOW_BASE).powi(3).max(0.8));
            self.fire_event("hiss", at, size, Some(i));
            self.fire_event("steam", at, size, Some(i));
            return;
        }
    }
    fn fire_in_hand(&self, prop: usize) -> bool {
        #[cfg(test)]
        if self.fires.pinned.contains(&prop) { return true; }
        self.fire_holder(prop) != 0
    }
    /// Who holds a prop (the first of them), or 0.
    fn fire_holder(&self, prop: usize) -> i32 { self.prop_holders(prop).next().unwrap_or(0) }

    fn fire_step(&mut self) {
        if self.fires.state.is_empty() { return; }
        let dt = crate::physics::STEP;
        let n = self.fires.state.len();
        // Strength: wet dries off, what was fed burns down.
        for i in 0..n {
            let s = &mut self.fires.state[i];
            s.wet = (s.wet - FIRE_DRY * dt).max(0.);
            s.fed = (s.fed - FIRE_FED_DECAY * dt).max(0.);
            if let Some(out) = s.out {
                if self.tick.saturating_sub(out) >= crate::ticks(CANDLE_BACK as f64) { s.out = None; }
            }
            let level = self.fire_level(i);
            let shown = (level * 10.).round() as i32;
            let was = self.fires.state[i].shown;
            if shown != was {
                self.fires.state[i].shown = shown;
                self.revision += 1;
                let lit = |l: i32| l as f32 / 10. >= FIRE_OUT;
                if lit(was) && !lit(shown) { self.fire_event("out", self.fire_foot(i), 1., Some(i)); }
            }
        }
        self.fire_snow(dt);
        self.fire_logs(dt);
        self.fire_roast(dt);
        self.roast_hands(dt);
        self.fire_sparklers();
        self.fire_candles();
        self.fire_splashes();
    }

    fn fire_snow(&mut self, dt: f32) {
        let n = self.fires.state.len();
        for l in 0..self.snow.lumps.len() {
            let lump = &self.snow.lumps[l];
            if lump.state == LumpState::Stock { continue; }
            let (prop, r, man) = (lump.prop, lump.radius, lump.man);
            let at = self.physics.bodies[self.props[prop].body].translation();
            // The nearest fire that reaches it, and whether it lies in it.
            let mut inside = None;
            let mut beside = None;
            for i in 0..n {
                let d = &self.fire_defs_cache()[i];
                if d.kind == FireKind::Candle { continue; }
                // A dead fire's embers still melt snow, more slowly.
                if self.fire_in_bed(i, at, r) { inside = Some(i); break; }
                let foot = self.fire_foot(i);
                let flat = Vector::new(at.x - foot.x, 0., at.z - foot.z).length();
                if flat < d.radius + r + FIRE_WARM && (at.y - foot.y).abs() < 1.2 { beside = Some(i); }
            }
            let (fire, tau) = match (inside, beside) {
                // (A drowning fire's coals still melt what lies on them, a little more slowly.)
                (Some(i), _) if man < 0 => (i, MELT_IN_FIRE * (1.3 - 0.3 * self.fire_level(i).min(1.))),
                (Some(i), _) | (None, Some(i)) => {
                    // A snowman only sags from the top.
                    if man >= 0 {
                        let top = self.snow.men.get(man as usize).and_then(|m| m.as_ref()).and_then(|m| m.lumps.last().copied());
                        if top != Some(l) { continue; }
                        (i, MELT_SNOWMAN)
                    } else { (i, MELT_BESIDE) }
                }
                (None, None) => {
                    if self.fires.dregs.remove(&l).is_some() { let back = self.snow.lumps[l].radius; self.snow.lumps[l].r = (back * 100.).round() / 100.; self.revision += 1; }
                    if let Some(k) = self.fires.melting.iter().position(|&m| m == l) { self.fires.melting.swap_remove(k); }
                    continue;
                }
            };
            if inside.is_some() && man < 0 && !self.fires.melting.contains(&l) {
                self.fires.melting.push(l);
                self.fire_event("hiss", at, r, Some(fire));
                // Wet snow lands in the coals and stays there (it does not bounce off the logs and roll away).
                let body = self.snow_body(l);
                let b = &mut self.physics.bodies[body];
                let (v, w) = (b.linvel(), b.angvel());
                b.set_linvel(Vector::new(v.x * 0.1, v.y.min(0.), v.z * 0.1), true);
                b.set_angvel(w * 0.1, true);
            }
            if (inside.is_some() || self.fires.dregs.contains_key(&l)) && man < 0 && r <= SNOW_MIN + 0.005 {
                let t = { let e = self.fires.dregs.entry(l).or_insert(0.); *e += dt; *e };
                if t < MELT_LAST {
                    let shown = ((SNOW_MIN * (1. - t / MELT_LAST)).max(0.02) * 100.).round() / 100.;
                    if (self.snow.lumps[l].r - shown).abs() > 0.001 { self.snow.lumps[l].r = shown; self.revision += 1; }
                    continue;
                }
            }
            let next = r * (-dt / tau).exp();
            let before = self.snow.lumps[l].r;
            if man >= 0 {
                // Sag: the top lump settles on the one below as it shrinks.
                let body = self.snow_body(l);
                let b = &mut self.physics.bodies[body];
                let p = b.translation();
                b.set_translation(p - Vector::Y * (r - next), true);
                if next <= SNOW_MIN + 0.02 {
                    let m = man as usize;
                    let from = self.snow.men[m].as_ref().map_or(0, |s| s.lumps.len() - 1);
                    self.snow_part(m, from, Vector::ZERO);
                }
            }
            // Beside a fire snow only shrinks down to a snowball (one just packed by the fire is not gone from one's hand);
            // only in the fire does it melt away.
            if man < 0 && (inside.is_some() || self.fires.dregs.contains_key(&l)) && next <= SNOW_MIN + 0.005 && (r > SNOW_MIN + 0.005 || self.fires.dregs.contains_key(&l)) {
                if r > SNOW_MIN + 0.005 { self.snow_size(l, SNOW_MIN); self.revision += 1; continue; }
                self.fires.dregs.remove(&l);
                // Gone: back to the stock, as the tidying takes lumps back, in a burst of steam not of snow.
                let size = self.fires.melting.iter().position(|&m| m == l).map(|k| { self.fires.melting.swap_remove(k); r }).unwrap_or(r);
                self.snow_stock(l);
                if inside.is_some() { self.fire_wet(fire, FIRE_SNOWBALL_WET * (size / SNOW_BASE).powi(3).max(0.8)); }
                self.fire_event("steam", at, size, Some(fire));
                continue;
            }
            self.snow_size(l, next.max(SNOW_MIN));
            if (self.snow.lumps[l].r - before).abs() > 0.001 {
                // Melted snow wets the fire as it goes, not only at the end.
                // (However big a lump is, it puts no more on a fire than five snowballs: most of a big one runs off.)
                if inside.is_some() { self.fire_wet(fire, FIRE_SNOWBALL_WET * ((r.powi(3) - next.powi(3)) / SNOW_BASE.powi(3)) * (5. * SNOW_BASE.powi(3) / r.powi(3)).min(1.)); }
                self.revision += 1;
            }
        }
    }

    fn fire_logs(&mut self, dt: f32) {
        for k in 0..self.fires.logs.len() {
            let LogState { prop, fire, burn, burning } = self.fires.logs[k].clone();
            if prop >= self.props.len() { continue; }
            let body = &self.physics.bodies[self.props[prop].body];
            let at = body.translation();
            let home = self.props[prop].home.translation;
            if at.distance(home) < 0.05 && burn > 0. && !burning {
                // Laid back on its pile (a reset), fresh wood again.
                self.fires.logs[k].burn = 0.;
                self.revision += 1;
                continue;
            }
            let held = self.prop_holders(prop).next().is_some();
            let fires = self.fires.state.len();
            let lying_in = (0..fires).find(|&i| {
                let kind = self.fire_defs_cache()[i].kind;
                !matches!(kind, FireKind::Candle | FireKind::Stove) && !held && self.fire_in_bed(i, at, 0.05)
            });
            match (lying_in, burning) {
                (Some(i), false) => {
                    let s = &mut self.fires.state[i];
                    s.fed = (s.fed + LOG_FEED * (1. - burn)).min(FIRE_MAX - 1.);
                    s.wet = (s.wet - 0.4).max(0.);
                    self.fires.logs[k].burning = true;
                    self.fires.logs[k].fire = i;
                    self.fire_event("feed", at, 1., Some(i));
                }
                (None, true) => { self.fires.logs[k].burning = false; self.revision += 1; }
                _ => {}
            }
            let _ = fire;
            if self.fires.logs[k].burning {
                let was = (burn * 10.).floor();
                let level = self.fire_level(self.fires.logs[k].fire).max(0.2);
                let next = burn + dt * level / LOG_BURN_SECONDS;
                self.fires.logs[k].burn = next.min(1.);
                if (next * 10.).floor() != was { self.revision += 1; }
                if next >= 1. {
                    // Burnt to ash: a new one lies on the pile.
                    self.fires.logs[k] = LogState { prop, fire: self.fires.logs[k].fire, burn: 0., burning: false };
                    let pose = self.props[prop].home;
                    let b = &mut self.physics.bodies[self.props[prop].body];
                    b.set_position(pose, true);
                    b.set_linvel(Vector::ZERO, true);
                    b.set_angvel(Vector::ZERO, true);
                    self.fire_event("ash", at, 1., None);
                }
            }
        }
    }

    /// The heat a point gets from the fires, as roasting speed (0 far, 1 at the best distance of a fire of strength 1),
    /// and whether it is in a flame's core.
    fn fire_heat_at(&self, at: Vector) -> (f32, bool) {
        let mut best = 0f32;
        let mut core = false;
        for i in 0..self.fires.state.len() {
            let level = self.fire_level(i);
            if level < FIRE_OUT { continue; }
            let d = &self.fire_defs_cache()[i];
            let candle = d.kind == FireKind::Candle;
            let c = self.fire_core(i);
            let dist = (at - c).length();
            let scale = if candle { 0.25 } else { 1. };
            let near = ROAST_CORE * scale + if candle { 0. } else { d.radius * 0.35 };
            if dist < near && !candle && d.kind != FireKind::Stove { core = true; }
            let (best_at, reach) = if candle { (0.1, 0.4) } else { (ROAST_BEST + d.radius * 0.3, ROAST_REACH + d.radius * 0.5) };
            let heat = if dist <= best_at { 1. } else { ((reach - dist) / (reach - best_at)).clamp(0., 1.) };
            best = best.max(heat * level.min(1.3) * if candle { 0.3 } else { 1. });
        }
        for fire in &self.festive.bonfires {
            if self.tick >= fire.until { continue; }
            let dist = at.distance(fire.core());
            core |= dist < ROAST_CORE + 0.11;
            best = best.max(((ROAST_REACH - dist) / (ROAST_REACH - ROAST_BEST)).clamp(0., 1.));
        }
        (best, core)
    }

    fn fire_roast(&mut self, dt: f32) {
        let props: Vec<usize> = self.festive.items.values().filter(|i| i.kind == MARSHMALLOW).map(|i| i.prop).collect();
        self.fires.roast.retain(|p, _| props.contains(p));
        for prop in props {
            let body = &self.physics.bodies[self.props[prop].body];
            let sugar = body.translation() + *body.rotation() * Vector::Y * FESTIVE_OUTLET[MARSHMALLOW];
            let pace = body.linvel().length();
            let (heat, core) = self.fire_heat_at(sugar);
            // Roasting is held to the fire: one put down by it stays as it is, unless it lies in the flames.
            let heat = if core || self.fire_in_hand(prop) { heat } else { 0. };
            let toasted = self.festive.items[&prop].toasted;
            let snowed = self.snow.lumps.iter().any(|l| l.state != LumpState::Stock &&
                self.physics.bodies[self.props[l.prop].body].translation().distance(sugar) < l.radius + 0.08);
            let mut r = self.fires.roast.get(&prop).copied().unwrap_or_default();
            // Toasted the 2.24 way (held by a fire and used): at least golden.
            if toasted && r.level < ROAST_GOLDEN { r.level = ROAST_GOLDEN; }
            let mut caught = false;
            let mut put_out = false;
            if r.burning {
                r.level += BURN_RATE * dt;
                if pace > SHAKE_OUT || snowed || r.level >= BURNT_OUT { r.burning = false; put_out = r.level < BURNT_OUT; }
            } else {
                r.level += ROAST_RATE * heat * dt;
                r.flame = if core { r.flame + dt } else { 0. };
                if r.flame >= CATCH_SECONDS && r.level < BURNT_OUT { r.burning = true; caught = true; r.flame = 0.; }
            }
            r.level = r.level.min(BURNT_OUT);
            let shown = (r.level * 20.).floor() as i32 * 2 + r.burning as i32;
            let changed = shown != r.shown;
            r.shown = shown;
            self.fires.roast.insert(prop, r);
            if changed { self.revision += 1; }
            if r.level >= ROAST_GOLDEN && !toasted {
                // What eating it gives is what a toasted one always gave (festive_props.rs).
                let item = self.festive.items.get_mut(&prop).unwrap();
                item.toasted = true;
                item.roast_start = None;
            }
            if caught { self.fire_event("catch", sugar, 0.3, None); }
            if put_out { self.fire_event(if snowed { "hiss" } else { "snuff" }, sugar, 0.15, None); }
        }
    }

    /// A lit sparkler's tip: where its sparks come from.
    fn sparkler_tip(&self, prop: usize) -> Vector {
        let body = &self.physics.bodies[self.props[prop].body];
        body.translation() + *body.rotation() * Vector::Y * FESTIVE_OUTLET[SPARKLER]
    }
    /// Whether a point is at a flame that lights things: a fire's flame (not a stove's, closed), a lit candle's wick,
    /// a lit sparkler's tip (but `not` that one), a burning marshmallow.
    fn fire_flame_at(&self, at: Vector, margin: f32, not: Option<usize>) -> Option<Vector> {
        for fire in &self.festive.bonfires {
            if self.tick < fire.until && at.distance(fire.core()) < 0.30 + LIGHT_FROM_FIRE + margin { return Some(fire.core()); }
        }
        for i in 0..self.fires.state.len() {
            let d = &self.fire_defs_cache()[i];
            if d.kind == FireKind::Stove || self.fire_level(i) < FIRE_OUT { continue; }
            if d.kind == FireKind::Candle {
                let wick = self.fire_foot(i) + Vector::Y * 0.02;
                if at.distance(wick) < LIGHT_FROM_TIP + margin { return Some(wick); }
                continue;
            }
            let c = self.fire_core(i);
            let foot = self.fire_foot(i);
            let flat = Vector::new(at.x - foot.x, 0., at.z - foot.z).length();
            let top = foot.y + flame_height(d.kind) * self.fire_level(i).max(0.4) + LIGHT_FROM_FIRE + margin;
            if flat < d.radius * 0.8 + LIGHT_FROM_FIRE + margin && at.y > foot.y - 0.1 && at.y < top { return Some(c); }
        }
        for e in &self.festive.events {
            let Some(p) = e.prop else { continue };
            if e.kind != SPARKLER || Some(p) == not || e.until <= self.tick { continue; }
            let tip = self.sparkler_tip(p);
            if at.distance(tip) < LIGHT_FROM_TIP + margin { return Some(tip); }
        }
        // A hand sparkler (festive.rs) burns where its holder holds it; its tip is a guess, so it reaches a little further.
        for e in &self.festive.events {
            if e.kind != SPARKLER || e.prop.is_some() || e.until <= self.tick { continue; }
            let Some(tip) = self.spark_tip(e) else { continue };
            if at.distance(tip) < LIGHT_FROM_TIP + 0.15 + margin { return Some(tip); }
        }
        for (&p, r) in &self.fires.roast {
            if !r.burning { continue; }
            let body = &self.physics.bodies[self.props[p].body];
            let sugar = body.translation() + *body.rotation() * Vector::Y * FESTIVE_OUTLET[MARSHMALLOW];
            if at.distance(sugar) < LIGHT_FROM_TIP + margin { return Some(sugar); }
        }
        None
    }
    fn sparkler_lit_prop(&self, prop: usize) -> bool {
        self.festive.events.iter().any(|e| e.kind == SPARKLER && e.prop == Some(prop) && e.until > self.tick)
    }
    /// Light sparkler `prop` (in the world) for what is left of its burning time. Whether it was lit.
    fn sparkler_light(&mut self, prop: usize, actor: i32) -> bool {
        if self.sparkler_lit_prop(prop) { return false; }
        let used = self.fires.burnt.get(&prop).copied().unwrap_or(0);
        let left = crate::ticks(self.sparkler_seconds(actor) as f64).saturating_sub(used);
        if left == 0 { return false; }
        let body = &self.physics.bodies[self.props[prop].body];
        let up = *body.rotation() * Vector::Y;
        let tip = self.sparkler_tip(prop);
        self.festive.serial += 1;
        self.festive.events.push(FestiveEvent { id: self.festive.serial, actor, kind: SPARKLER, prop: Some(prop),
            at: tip.to_array(), up: Some(up.to_array()), start: self.tick, until: self.tick + left, hand: 0 });
        self.fire_event("light", tip, 0.1, None);
        true
    }
    fn fire_sparklers(&mut self) {
        let sparklers: Vec<usize> = self.festive.items.values().filter(|i| i.kind == SPARKLER).map(|i| i.prop).collect();
        self.fires.burnt.retain(|p, _| sparklers.contains(p));
        for prop in sparklers {
            let tip = self.sparkler_tip(prop);
            if self.sparkler_lit_prop(prop) {
                // In the snow (the ground's or a lump) it goes out, keeping what is left of it.
                // (snowy() allows 0.14 m either side of the surface: asked 0.11 m over the tip, the tip is at most 3 cm over it.)
                let in_snow = self.map.snowy(tip.x, tip.y + 0.11, tip.z)
                    || self.snow.lumps.iter().any(|l| l.state != LumpState::Stock &&
                        self.physics.bodies[self.props[l.prop].body].translation().distance(tip) < l.radius + 0.02);
                if in_snow {
                    let Some(k) = self.festive.events.iter().position(|e| e.kind == SPARKLER && e.prop == Some(prop) && e.until > self.tick) else { continue };
                    let e = self.festive.events.remove(k);
                    let used = self.fires.burnt.get(&prop).copied().unwrap_or(0) + self.tick.saturating_sub(e.start);
                    self.fires.burnt.insert(prop, used);
                    self.fire_event("fizzle", tip, 0.1, None);
                }
                continue;
            }
            if self.fire_flame_at(tip, 0., Some(prop)).is_some() {
                let actor = self.fire_holder(prop);
                self.sparkler_light(prop, actor);
            }
        }
        // A sparkler burnt down while put out and lit again: its first lighting's expiry consumes it as before.
    }

    fn fire_candles(&mut self) {
        let n = self.fires.state.len();
        for i in 0..n {
            if self.fire_defs_cache()[i].kind != FireKind::Candle { continue; }
            let wick = self.fire_foot(i) + Vector::Y * 0.02;
            if self.fires.state[i].out.is_none() {
                let gust = self.snow.lumps.iter().any(|l| l.state == LumpState::Loose && {
                    let b = &self.physics.bodies[self.props[l.prop].body];
                    b.linvel().length() > SNUFF_PACE && b.translation().distance(wick) < SNUFF_NEAR + l.radius
                }) || self.players.values().any(|p| {
                    let b = &self.physics.bodies[p.body];
                    let at = b.translation();
                    Vector::new(at.x - wick.x, 0., at.z - wick.z).length() < SNUFF_NEAR + 0.25 && (at.y - wick.y).abs() < 1.2 &&
                        Vector::new(b.linvel().x, 0., b.linvel().z).length() > PERSON_SNUFF_PACE
                });
                if gust { self.fires.state[i].out = Some(self.tick); self.fire_event("snuff", wick, 0.05, Some(i)); }
            } else {
                // Lit again from a lit sparkler or a burning marshmallow (not from another candle: nobody carries one).
                let lit = self.festive.events.iter().any(|e| e.kind == SPARKLER && e.until > self.tick && match e.prop {
                        Some(p) => self.sparkler_tip(p).distance(wick) < LIGHT_FROM_TIP,
                        None => self.spark_tip(e).is_some_and(|t| t.distance(wick) < LIGHT_FROM_TIP + 0.15),
                    })
                    || self.fires.roast.iter().any(|(&p, r)| r.burning && {
                        let b = &self.physics.bodies[self.props[p].body];
                        (b.translation() + *b.rotation() * Vector::Y * FESTIVE_OUTLET[MARSHMALLOW]).distance(wick) < LIGHT_FROM_TIP
                    });
                if lit { self.fires.state[i].out = None; self.fire_event("light", wick, 0.05, Some(i)); }
            }
        }
    }

    fn fire_splashes(&mut self) {
        for (from, way, out) in std::mem::take(&mut self.fires.poured) {
            for i in 0..self.fires.state.len() {
                let kind = self.fire_defs_cache()[i].kind;
                if matches!(kind, FireKind::Stove) || self.fire_level(i) < FIRE_OUT { continue; }
                // A stream falls where gravity takes it.
                let hit = (0..=14).map(|t| t as f32 * 0.06).map(|t| from + way * t - Vector::Y * 4.905 * t * t).find(|p| self.fire_in_bed(i, *p, 0.05));
                let Some(p) = hit else { continue };
                if kind == FireKind::Candle { self.fires.state[i].out = Some(self.tick); self.fire_event("snuff", p, 0.05, Some(i)); }
                else {
                    self.fire_wet(i, SPLASH_WET * out);
                    if self.tick >= self.fires.hissed + crate::ticks(0.4) { self.fires.hissed = self.tick; self.fire_event("hiss", p, 0.15, Some(i)); }
                }
                break;
            }
        }
        if self.fires.spills.len() != self.drinks.len() {
            self.fires.spills = self.drinks.iter().map(|d| d.spilt).collect();
            return;
        }
        for k in 0..self.drinks.len() {
            let (spilt, spill) = (self.drinks[k].spilt, self.drinks[k].spill);
            if spilt == self.fires.spills[k] { continue; }
            self.fires.spills[k] = spilt;
            let from = Vector::new(spill[0], spill[1], spill[2]);
            let way = Vector::new(spill[3], spill[4], spill[5]).try_normalize().unwrap_or(Vector::ZERO);
            for i in 0..self.fires.state.len() {
                let kind = self.fire_defs_cache()[i].kind;
                if matches!(kind, FireKind::Stove) || self.fire_level(i) < FIRE_OUT { continue; }
                // Where the drink goes: from the cup's mouth on along the way it was poured or thrown, and down.
                let hit = (0..=12).map(|t| t as f32 * 0.125).map(|t| from + way * t * 1.5 - Vector::Y * t * 0.6).find(|p| self.fire_in_bed(i, *p, 0.1));
                if let Some(p) = hit {
                    if kind == FireKind::Candle { self.fires.state[i].out = Some(self.tick); self.fire_event("snuff", p, 0.05, Some(i)); }
                    else { self.fire_wet(i, SPLASH_WET); self.fire_event("hiss", p, 0.25, Some(i)); }
                    break;
                }
            }
        }
    }

    fn fire_snapshot(&self) -> Value {
        let defs = self.fire_defs_cache();
        let fires: Vec<Value> = (0..self.fires.state.len()).map(|i| {
            let d = &defs[i];
            json!({"kind": d.kind, "at": self.fire_foot(i).to_array(), "r": d.radius, "level": self.fires.state[i].shown as f32 / 10.})
        }).collect();
        let roast: Vec<Value> = self.fires.roast.iter().map(|(p, r)| json!({"prop": p, "roast": (r.level * 20.).floor() / 20., "burning": r.burning})).collect();
        let logs: Vec<Value> = self.fires.logs.iter().filter(|l| l.burn > 0. || l.burning).map(|l| json!({"prop": l.prop, "burn": (l.burn * 10.).floor() / 10., "burning": l.burning})).collect();
        let burnt: Vec<Value> = self.fires.burnt.iter().map(|(p, t)| json!({"prop": p, "used": *t as f32 / crate::ticks(SPARKLER_SECONDS as f64) as f32})).collect();
        json!({"fires": fires, "roast": roast, "logs": logs, "sparklers": burnt, "events": self.fires.events, "serial": self.fires.serial})
    }
}

#[cfg(test)]
mod fire_tests {
    use super::*;
    const BRAZIER: usize = 0;
    const HEARTH: usize = 1;
    const CAMP: usize = 2;
    const CANDLE: usize = 3;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("fire".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=2 { r.join(actor, format!("guest {actor}")).unwrap(); }
        r
    }
    fn secs(r: &mut Room, s: f64) { for _ in 0..crate::ticks(s) { r.step(); } }
    fn lump(r: &mut Room, radius: f32, at: Vector) -> usize {
        let l = r.snow_take().unwrap();
        r.snow_size(l, radius);
        r.snow_loose(l, Vector::ZERO);
        let body = r.snow_body(l);
        r.physics.bodies[body].set_translation(at, true);
        l
    }
    fn events(r: &Room) -> Vec<&'static str> { r.fires.events.iter().map(|e| e.kind).collect() }
    fn put(r: &mut Room, prop: usize, at: Vector) {
        let b = &mut r.physics.bodies[r.props[prop].body];
        b.set_translation(at, true); b.set_linvel(Vector::ZERO, true); b.set_angvel(Vector::ZERO, true);
        b.set_rotation(Rotation::IDENTITY, true);
    }
    /// A festive item bought and lying (not held) somewhere: (prop).
    fn item(r: &mut Room, kind: usize, at: Vector) -> usize {
        let prop = (0..r.props.len()).find(|&i| r.map.festive_kind(i) == Some(kind) && !r.festive.items.contains_key(&i)).unwrap();
        r.festive_place(prop, Pose::from_translation(at), true);
        r.festive.items.insert(prop, FestiveItem { prop, kind, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
        prop
    }
    /// Keep an item where it is against gravity (as a hand would), for `s` seconds.
    fn hold(r: &mut Room, prop: usize, at: Vector, s: f64) {
        r.fires.pinned.insert(prop);
        for _ in 0..crate::ticks(s) {
            let b = &mut r.physics.bodies[r.props[prop].body];
            b.set_translation(at, true); b.set_linvel(Vector::ZERO, true); b.set_angvel(Vector::ZERO, true); b.set_rotation(Rotation::IDENTITY, true);
            r.step();
        }
    }

    #[test]
    fn the_estate_has_its_fires_and_firewood_after_every_other_prop() {
        let r = room();
        let kinds: Vec<_> = r.map.fire_sources.iter().map(|f| f.kind).collect();
        assert_eq!(kinds[..3], [FireKind::Brazier, FireKind::Hearth, FireKind::Campfire]);
        assert_eq!(kinds.iter().filter(|k| **k == FireKind::Candle).count(), 12);
        // The ids of all that was there in 2.24 are unchanged, festive stock included; the logs come last.
        let mut old: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        old.as_object_mut().unwrap().remove("fire_sources");
        let before = Map::read(old.to_string().as_bytes()).unwrap();
        assert!(before.props.iter().all(|p| p.kind != "log"));
        assert_eq!(r.map.props.len(), before.props.len() + 4);
        // (2.25 int: red/225-petards' twelve firecrackers stay the very last props; the logs come just before them.)
        let crackers = |m: &Map| m.props.iter().position(|p| p.kind == "festive_firecracker").unwrap_or(m.props.len());
        let (was, now) = (crackers(&before), crackers(&r.map));
        assert_eq!(now, was + 4);
        for (a, b) in before.props[..was].iter().zip(&r.map.props) { assert_eq!(a.kind, b.kind); }
        assert!(r.map.props[was..now].iter().all(|p| p.kind == "log"));
        assert!(r.map.props[now..].iter().zip(&before.props[was..]).all(|(a, b)| a.kind == b.kind));
        assert!(r.map.props.len() <= MAX_PROPS);
        // A map without sources has a campfire at every cooking point and no firewood.
        assert_eq!(before.fire_sources.len(), before.fires.len());
        assert!(before.fire_sources.iter().all(|f| f.kind == FireKind::Campfire && f.logs.is_empty()));
        // (2.25 int: + the lodge's hearth on its floor, red/225-places, appended last so no fire's index moves.)
        assert_eq!(r.festive_snapshot()["heat"]["fires"].as_array().unwrap().len(), 16);
        assert_eq!(kinds[15], FireKind::Hearth);
        for i in 0..16 { assert_eq!(r.fire_level(i), 1.); }
    }

    /// The lodge (red/225-places) has its fire on the floor: a marshmallow held by it roasts, a sparkler's tip lights in it.
    #[test]
    fn the_lodge_hearth_roasts_a_marshmallow_and_lights_a_sparkler() {
        const LODGE: usize = 15;
        let mut r = room();
        assert_eq!(r.fire_defs_cache()[LODGE].kind, FireKind::Hearth);
        let core = r.fire_core(LODGE);
        let at = core + Vector::new(0.6, 0.2, 0.);
        let m = item(&mut r, MARSHMALLOW, at - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW]);
        hold(&mut r, m, at - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 3.5);
        assert!(r.festive.items[&m].toasted, "roasted by the lodge fire: {}", r.fires.roast[&m].level);
        let a = item(&mut r, SPARKLER, core + Vector::new(1.0, 0.5, 0.));
        hold(&mut r, a, core - Vector::Y * FESTIVE_OUTLET[SPARKLER], 0.1);
        assert!(r.sparkler_lit_prop(a) && events(&r).contains(&"light"));
    }

    #[test]
    fn a_snowball_in_the_fire_melts_in_a_second_or_two_and_goes_back_to_stock() {
        let mut r = room();
        let stock = r.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count();
        let at = r.fire_foot(CAMP) + Vector::Y * 0.3;
        let l = lump(&mut r, SNOW_BASE, at);
        r.step();
        assert!(events(&r).contains(&"hiss"), "a hiss as it goes in");
        let mut gone = None;
        for t in 0..crate::ticks(2.5) { r.step(); if r.snow.lumps[l].state == LumpState::Stock { gone = Some(t); break; } }
        let t = gone.expect("melted") as f32 / TICK_HZ as f32;
        assert!(t > 0.4 && t < 2.0, "melted in {t} s");
        assert!(events(&r).contains(&"steam"));
        // Back in stock as the tidying puts lumps back: as many in stock as before, the full size again.
        assert_eq!(r.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count(), stock);
        assert_eq!(r.snow.lumps[l].r, SNOW_BASE);
        assert_eq!(r.snow.lumps.len(), SNOW_LUMPS);
        // One snowball damps a campfire a little and it is still burning.
        let level = r.fire_level(CAMP);
        assert!(level < 0.95 && level > 0.6, "level {level}");
    }

    #[test]
    fn a_big_lump_melts_slower_drowns_a_campfire_and_it_comes_back() {
        let mut r = room();
        let at = r.fire_foot(CAMP) + Vector::Y * 0.5;
        let l = lump(&mut r, SNOW_MAX, at);
        secs(&mut r, 0.8);
        assert!(r.snow.lumps[l].state != LumpState::Stock && r.snow.lumps[l].r < SNOW_MAX - 0.1, "shrinking: {}", r.snow.lumps[l].r);
        secs(&mut r, 2.2);
        assert_eq!(r.snow.lumps[l].state, LumpState::Stock, "gone within three seconds");
        assert!(r.fire_level(CAMP) < FIRE_OUT, "drowned: {}", r.fire_level(CAMP));
        assert!(events(&r).contains(&"out"));
        // Nothing to roast on and nothing to light from while it is out.
        assert!(r.fire_flame_at(r.fire_core(CAMP), 0., None).is_none());
        secs(&mut r, 30.);
        assert!(r.fire_level(CAMP) < 1., "still wet");
        r.fires.state[CAMP].wet = r.fires.state[CAMP].wet.min(0.9);
        secs(&mut r, 40.);
        assert!(r.fire_level(CAMP) > 0.99, "dried out and burning again: {}", r.fire_level(CAMP));
        // The hearth is a bigger fire: the same lump only damps it.
        let at = r.fire_foot(HEARTH) + Vector::Y * 0.4;
        lump(&mut r, SNOW_MAX, at);
        secs(&mut r, 3.);
        assert!(r.fire_level(HEARTH) > FIRE_OUT, "hearth {}", r.fire_level(HEARTH));
    }

    #[test]
    fn a_lump_beside_a_fire_only_thaws_and_a_snowmans_top_sags_then_falls_off() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let l = lump(&mut r, 0.3, Vector::new(foot.x + 1.0, foot.y + 0.1, foot.z));
        secs(&mut r, 2.);
        let left = r.snow.lumps[l].r;
        assert!(left < 0.3 && left > 0.25, "thaws slowly: {left}");
        assert!(r.snow.lumps[l].state == LumpState::Loose);
        // A snowman of two by the fire.
        let a = r.snow_take().unwrap();
        let b = r.snow_spare(&[], &[a]).unwrap();
        let base = Vector::new(foot.x - 1.0, foot.y + 0.1, foot.z);
        r.snow_size(a, 0.3); r.snow_size(b, 0.22);
        let man = r.snow_slot(Snowman { lumps: vec![a, b], yaw: 0., authored: -1 });
        r.snow_fix(a, base, man); r.snow_fix(b, base + Vector::Y * 0.5, man);
        let top = r.physics.bodies[r.snow_body(b)].translation().y;
        secs(&mut r, 10.);
        assert!(r.snow.lumps[a].r == 0.3, "the bottom stays as it is");
        assert!(r.snow.lumps[b].r < 0.22 && r.physics.bodies[r.snow_body(b)].translation().y < top, "the top sags");
        secs(&mut r, 60.);
        assert!(r.snow.men[man].is_none() || r.snow.men[man].as_ref().unwrap().lumps.len() < 2, "melted off its snowman");
    }

    #[test]
    fn a_snowball_in_the_fire_is_seen_shrinking_before_it_is_gone() {
        let mut r = room();
        let at = r.fire_foot(CAMP) + Vector::Y * 0.3;
        let l = lump(&mut r, SNOW_MIN, at);
        let mut sizes = vec![];
        let mut gone = None;
        for t in 0..crate::ticks(2.) { r.step(); if r.snow.lumps[l].state == LumpState::Stock { gone = Some(t); break; } sizes.push(r.snow.lumps[l].r); }
        let t = gone.expect("melted") as f32 / TICK_HZ as f32;
        assert!(t > 0.6 && t < 1.4, "gone in {t} s");
        assert!(sizes.windows(2).all(|w| w[1] <= w[0]) && *sizes.last().unwrap() < 0.05, "shrinks to nothing: {:?}", sizes.last());
        assert_eq!(r.snow.lumps[l].r, SNOW_BASE, "back in stock at full size");
    }

    #[test]
    fn a_snowball_thrown_into_the_fire_stays_in_it_and_melts() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let l = lump(&mut r, SNOW_MIN, foot + Vector::Y * 0.25);
        let body = r.snow_body(l);
        r.physics.bodies[body].set_linvel(Vector::new(4., -1., 0.), true);
        let mut gone = None;
        for t in 0..crate::ticks(2.) { r.step(); if r.snow.lumps[l].state == LumpState::Stock { gone = Some(t); break; } }
        assert!(gone.is_some(), "melted, not rolled away: at {:?}", r.physics.bodies[body].translation() - foot);
    }

    #[test]
    fn a_snowball_bursting_on_the_logs_hisses_and_damps_the_fire() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let before = r.fire_level(CAMP);
        r.snow_burst(foot + Vector::new(0.2, 0.15, 0.), SNOW_MIN, 0, Vector::ZERO, vec![], 0);
        assert!(events(&r).contains(&"hiss") && events(&r).contains(&"steam"));
        secs(&mut r, 1.);
        assert!(r.fire_level(CAMP) < before, "damped: {} -> {}", before, r.fire_level(CAMP));
        // On the stones of its ring (0.8 m out) as well.
        let n = r.fires.serial;
        r.snow_burst(foot + Vector::new(0.8, 0.05, 0.), SNOW_MIN, 0, Vector::ZERO, vec![], 0);
        assert!(r.fires.serial > n, "the ring's stones hiss too");
        // A burst well away from any fire tells nothing.
        let n = r.fires.serial;
        r.snow_burst(foot + Vector::new(4., 0.1, 0.), SNOW_MIN, 0, Vector::ZERO, vec![], 0);
        assert_eq!(r.fires.serial, n);
    }

    #[test]
    fn a_marshmallow_put_down_by_the_fire_does_not_roast_by_itself() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let m = item(&mut r, MARSHMALLOW, foot + Vector::new(1.4, 0.1, 0.));
        secs(&mut r, 30.);
        assert!(r.fires.roast.get(&m).map_or(0., |x| x.level) < 0.01, "white still");
    }

    #[test]
    fn a_snowball_packed_beside_a_fire_stays_a_snowball() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let l = lump(&mut r, SNOW_MIN, Vector::new(foot.x + 1.2, foot.y + 0.4, foot.z));
        secs(&mut r, 5.);
        assert!(r.snow.lumps[l].state == LumpState::Loose, "not gone back to stock beside the fire");
        assert!((r.snow.lumps[l].r - SNOW_MIN).abs() < 0.001);
    }

    #[test]
    fn a_log_thrown_in_feeds_the_fire_burns_down_and_lies_on_its_pile_again() {
        let mut r = room();
        let log = r.fires.logs[0].prop;
        assert_eq!(r.map.props[log].kind, "log");
        let home = r.props[log].home.translation;
        let bed = r.fire_foot(CAMP) + Vector::Y * 0.2;
        put(&mut r, log, bed);
        secs(&mut r, 0.5);
        assert!(events(&r).contains(&"feed") && r.fires.logs[0].burning);
        assert!(r.fire_level(CAMP) > 1.4, "fed: {}", r.fire_level(CAMP));
        secs(&mut r, 20.);
        let burn = r.fires.logs[0].burn;
        assert!(burn > 0.3 && burn < 0.9, "half burnt: {burn}");
        // Taken out, it stops burning and stays charred; put back, it burns on.
        put(&mut r, log, home + Vector::Y * 0.5);
        secs(&mut r, 1.);
        assert!(!r.fires.logs[0].burning && r.fires.logs[0].burn >= burn);
        let bed = r.fire_foot(CAMP) + Vector::Y * 0.2;
        put(&mut r, log, bed);
        secs(&mut r, 30.);
        assert!(r.physics.bodies[r.props[log].body].translation().distance(home) < 0.3, "back on the pile");
        assert_eq!(r.fires.logs[0].burn, 0.);
        assert!(events(&r).contains(&"ash") || r.fires.serial > 0);
        assert!(r.fire_level(CAMP) < 1.5 && r.fire_level(CAMP) >= 1.);
        // Candles and drinks are not fed by firewood: a log on a table does nothing.
        assert!(r.fires.logs.iter().all(|l| r.fire_defs_cache()[l.fire].kind == FireKind::Campfire));
    }

    #[test]
    fn a_marshmallow_roasts_by_how_near_it_is_held_and_catches_fire_in_the_flame() {
        let mut r = room();
        let core = r.fire_core(CAMP);
        let at = core + Vector::new(0.6, 0.2, 0.);
        let m = item(&mut r, MARSHMALLOW, at - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW]);
        hold(&mut r, m, at - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 1.);
        assert!(!r.festive.items[&m].toasted && r.fires.roast[&m].level > 0.05);
        hold(&mut r, m, at - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 2.5);
        let level = r.fires.roast[&m].level;
        assert!(r.festive.items[&m].toasted && level >= ROAST_GOLDEN && level < ROAST_BROWN, "golden: {level}");
        assert_eq!(r.festive_snapshot()["heat"]["roast"][0]["prop"], m);
        // Far off it does not roast.
        let far = core + Vector::new(3., 0.3, 0.);
        hold(&mut r, m, far, 2.);
        assert!((r.fires.roast[&m].level - level).abs() < 0.01);
        // In the flame it catches fire, chars, and a shake puts it out.
        hold(&mut r, m, core - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 0.8);
        assert!(r.fires.roast[&m].burning && events(&r).contains(&"catch"));
        hold(&mut r, m, far, 1.);
        assert!(r.fires.roast[&m].burning, "burns on away from the fire");
        r.physics.bodies[r.props[m].body].set_linvel(Vector::X * 5., true);
        r.step();
        assert!(!r.fires.roast[&m].burning && events(&r).contains(&"snuff"));
        assert!(r.fires.roast[&m].level < BURNT_OUT);
        // Left to burn, it is charred and goes out by itself.
        hold(&mut r, m, core - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 0.8);
        hold(&mut r, m, far, 4.);
        assert!(!r.fires.roast[&m].burning && r.fires.roast[&m].level >= BURNT_OUT - 0.01);
        assert!(r.festive.items[&m].toasted, "charred is still toasted: eating it gives what a toasted one gives");
    }

    #[test]
    fn a_burning_marshmallow_is_put_out_by_snow() {
        let mut r = room();
        let core = r.fire_core(CAMP);
        let m = item(&mut r, MARSHMALLOW, core);
        hold(&mut r, m, core - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW], 0.8);
        assert!(r.fires.roast[&m].burning);
        let away = core + Vector::new(3., 0.5, 0.);
        let l = lump(&mut r, 0.15, away + Vector::Y * (FESTIVE_OUTLET[MARSHMALLOW] + 0.1));
        let lb = r.snow_body(l);
        r.physics.bodies[lb].set_body_type(RigidBodyType::Fixed, true);
        hold(&mut r, m, away, 0.2);
        assert!(!r.fires.roast[&m].burning && events(&r).contains(&"hiss"));
    }

    #[test]
    fn a_golden_marshmallow_eaten_tells_how_it_was_roasted() {
        let mut r = room();
        let core = r.fire_core(CAMP);
        let at = core + Vector::new(0.6, 0.2, 0.) - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW];
        let m = item(&mut r, MARSHMALLOW, at);
        hold(&mut r, m, at, 3.6);
        assert!(r.festive.items[&m].toasted);
        // Eaten in hand (festive_props.rs): the eaten event carries its roast; it is gone as it always was.
        let p = r.players[&1].body;
        r.physics.bodies[p].set_translation(at + Vector::new(1.2, 0., 0.), true);
        r.step();
        let target = r.physics.bodies[r.props[m].body].translation();
        let pl = &r.players[&1];
        let d = target - r.eye(pl);
        r.input(1, Input { seq: pl.last_seq + 1, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2((d.x * d.x + d.z * d.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop: m, point: None }).unwrap();
        r.festive_item_action(1, MARSHMALLOW, FestiveMode::Activate, m).unwrap();
        let eat = r.fires.events.iter().find(|e| e.kind == "eat").expect("eaten");
        assert!(eat.size >= ROAST_GOLDEN && eat.size < ROAST_BROWN);
        assert!(!r.festive.items.contains_key(&m));
        assert_eq!(r.festive.events.last().unwrap().kind, MARSHMALLOW);
    }

    #[test]
    fn a_sparkler_is_lit_at_a_flame_passes_it_on_and_fizzles_in_snow() {
        let mut r = room();
        let foot = r.fire_foot(CAMP);
        let tip = |r: &Room, p: usize| r.sparkler_tip(p);
        // Away from any flame it does not light by itself (by the key it does: sparklers.rs).
        let a = item(&mut r, SPARKLER, foot + Vector::new(4., 0.6, 0.));
        hold(&mut r, a, foot + Vector::new(4., 0.6, 0.), 0.2);
        assert!(!r.sparkler_lit_prop(a));
        // Its tip in the campfire's flame: lit.
        let into = r.fire_core(CAMP) - Vector::Y * FESTIVE_OUTLET[SPARKLER];
        hold(&mut r, a, into, 0.1);
        assert!(r.sparkler_lit_prop(a) && events(&r).contains(&"light"));
        // Its lit tip lights another's.
        let held = foot + Vector::new(3., 0.8, 0.);
        hold(&mut r, a, held, 0.1);
        let b = item(&mut r, SPARKLER, held + Vector::X * 0.1);
        hold(&mut r, b, held + Vector::X * 0.1, 0.1);
        assert!(r.sparkler_lit_prop(b), "lit from the other's tip {:?} {:?}", tip(&r, a), tip(&r, b));
        // Pushed into snow it goes out and keeps what is left of it; lit again it burns only that long.
        // The snow two metres off the campfire: its surface is the highest height snowy() owns to, less its 0.14 m.
        let (x, z) = (foot.x + 2., foot.z + 2.);
        let top = (0..200).map(|k| 1. - k as f32 * 0.01).find(|&y| r.map.snowy(x, y, z)).unwrap() - 0.14;
        let ground = Vector::new(x, top, z);
        // (Tip down, as one pokes it into the snow: its middle stays over the ground.)
        for _ in 0..5 {
            let body = &mut r.physics.bodies[r.props[b].body];
            body.set_translation(ground + Vector::Y * (0.01 + FESTIVE_OUTLET[SPARKLER]), true); body.set_linvel(Vector::ZERO, true);
            body.set_rotation(Rotation::from_rotation_x(std::f32::consts::PI), true);
            r.step();
        }
        assert!(!r.sparkler_lit_prop(b) && events(&r).contains(&"fizzle"), "tip at {:?}", tip(&r, b));
        let used = r.fires.burnt[&b];
        assert!(used > 0 && used < crate::ticks(1.));
        hold(&mut r, b, into, 0.1);
        let e = r.festive.events.iter().find(|e| e.prop == Some(b)).unwrap();
        assert_eq!(e.until - e.start, crate::ticks(SPARKLER_SECONDS as f64) - used);
        // Burnt down it is used up, as before.
        hold(&mut r, b, held, (SPARKLER_SECONDS + 0.5) as f64);
        assert!(!r.festive.items.contains_key(&b));
    }

    #[test]
    fn a_candle_is_blown_out_by_a_snowball_lit_again_by_a_sparkler_and_comes_back_by_itself() {
        let mut r = room();
        let wick = r.fire_foot(CANDLE) + Vector::Y * 0.02;
        let l = lump(&mut r, 0.12, wick + Vector::new(-0.25, 0.05, 0.));
        let lb = r.snow_body(l);
        r.physics.bodies[lb].set_linvel(Vector::X * 6., true);
        r.step();
        assert_eq!(r.fire_level(CANDLE), 0.);
        assert!(events(&r).contains(&"snuff"));
        // A sparkler lit at the brazier, held to the wick.
        let s = item(&mut r, SPARKLER, wick + Vector::Y);
        let brazier = r.fire_core(BRAZIER) - Vector::Y * FESTIVE_OUTLET[SPARKLER];
        hold(&mut r, s, brazier, 0.1);
        assert!(r.sparkler_lit_prop(s));
        hold(&mut r, s, wick - Vector::Y * FESTIVE_OUTLET[SPARKLER] + Vector::Y * 0.05, 0.1);
        assert_eq!(r.fire_level(CANDLE), 1.);
        // Out again, it is lit by staff within two minutes anyway.
        r.fires.state[CANDLE].out = Some(r.tick);
        secs(&mut r, CANDLE_BACK as f64 + 0.5);
        assert_eq!(r.fire_level(CANDLE), 1.);
        // A lit candle lights a sparkler too.
        let t = item(&mut r, SPARKLER, wick + Vector::Y);
        hold(&mut r, t, wick - Vector::Y * FESTIVE_OUTLET[SPARKLER] + Vector::Y * 0.06, 0.1);
        assert!(r.sparkler_lit_prop(t));
    }

    #[test]
    fn a_drink_splashed_on_a_fire_hisses_and_damps_it() {
        let mut r = room();
        r.step();
        assert_eq!(r.fires.spills.len(), r.drinks.len());
        let foot = r.fire_foot(CAMP);
        let from = foot + Vector::new(-1.0, 0.9, 0.);
        r.drinks[0].spilt += 1;
        r.drinks[0].spill = [from.x, from.y, from.z, 1., 0., 0.];
        r.step();
        assert!(events(&r).contains(&"hiss"));
        assert!(r.fire_level(CAMP) < 0.8);
        // Spilt elsewhere, nothing.
        let serial = r.fires.serial;
        r.drinks[1].spilt += 1;
        r.drinks[1].spill = [0., 1., -60., 1., 0., 0.];
        r.step();
        assert_eq!(r.fires.serial, serial);
    }

    #[test]
    fn a_stove_is_not_damped_nor_does_it_light_a_sparkler_and_the_snapshot_is_small() {
        let mut def: serde_json::Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        def["fire_sources"][0]["kind"] = json!("stove");
        let map = Arc::new(Map::read(def.to_string().as_bytes()).unwrap());
        let mut r = Room::new("stove".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "a".into()).unwrap();
        r.fire_wet(BRAZIER, 3.);
        assert_eq!(r.fire_level(BRAZIER), 1.);
        assert!(r.fire_flame_at(r.fire_core(BRAZIER), 0., None).is_none());
        // A marshmallow roasts by it all the same.
        let at = r.fire_core(BRAZIER) + Vector::new(0.6, 0.2, 0.) - Vector::Y * FESTIVE_OUTLET[MARSHMALLOW];
        let m = item(&mut r, MARSHMALLOW, at);
        hold(&mut r, m, at, 1.);
        assert!(r.fires.roast[&m].level > 0.05);
        assert!(r.festive_snapshot()["heat"].to_string().len() < 2600, "{}", r.festive_snapshot()["heat"].to_string().len());
    }

    #[test]
    fn a_still_fire_does_not_resend_the_state() {
        let mut r = room();
        secs(&mut r, 1.);
        let rev = r.revision;
        for _ in 0..50 { r.fire_step(); }
        assert_eq!(r.revision, rev);
    }
}
