// Firecrackers (2.25): a paper packet of three bought at the stall, opened in the hand (one stays in it, the other
// two go to free inventory slots or fall out), each cracker lit at a flame — a fire, a lit sparkler, another lit
// fuse — thrown with the stock throw, and banging when its fuse is through. Everything that touches others is
// decided here: when a fuse is lit and burns down, where the bang is, what it pushes, lights, breaks and knocks.
// Clients draw the fuse from `start`/`until` (both know the bang tick 0.6–2.8 s ahead) and the bang from `bangs`.
//
// The flame test is a thin seam (`petard_flame_at`): on its own branch it knows the map's fire points, lit
// sparklers and lit fuses; with fire.rs (agent "fire") merged it asks `fire_flame_at` as well (see PETARDS.md).
const PETARD: usize = 4;
/// Props of the kind laid per room: a packet in the hand is one of them, its other two crackers two more.
const PETARD_PROPS: usize = 12;
const PETARD_PACK: u8 = 3;
/// Cylinder half height and radius (m). The cracker is 9.5 cm of paper tube and 3 cm of fuse; the packet of three
/// is 11 cm tall and 5.6 cm across. The wire's 5 cm minimum keeps both practical for the grabber.
const PETARD_EXTENT: [f32; 2] = [0.062, 0.027];
/// The fuse's end above the collider's middle along the cracker's own up.
const PETARD_FUSE_TIP: f32 = 0.058;
const PETARD_FUSE: f64 = 2.8;
/// A fuse lit by a bang beside it is the short end of the cracker's fuse: these and a little more for each in turn.
const PETARD_CHAIN_FUSE: f64 = 0.55;
const PETARD_CHAIN_STEP: f64 = 0.3;
const PETARD_CHAIN_REACH: f32 = 0.9;
/// A flame lights a fuse whose end comes this near (fire.rs: LIGHT_FROM_TIP); asked by hand, a little more.
const PETARD_LIGHT_REACH: f32 = 0.16;
const PETARD_ASK_MARGIN: f32 = 0.25;
/// Spam limits: one lighting a player each so often, two of one's own lit at once, eight in a room.
const PETARD_COOLDOWN: f64 = 1.2;
const PETARD_LIT_PLAYER: usize = 2;
const PETARD_LIT_ROOM: usize = 8;
/// No lighting this near the DJ's place, and what comes to bang there only fizzles.
const PETARD_STAGE_QUIET: f32 = 4.0;
/// What the bang does: light props (up to this mass) within PETARD_PROP_REACH get up to PETARD_KICK m/s;
/// snowballs within PETARD_SNOW_REACH burst; a snowman's top within PETARD_MAN_REACH is knocked off;
/// people on their feet within PETARD_PERSON_REACH are shoved, no faster than PETARD_SHOVE.
const PETARD_LIGHT_MASS: f32 = 1.0;
const PETARD_PROP_REACH: f32 = 1.6;
const PETARD_KICK: f32 = 3.2;
const PETARD_SNOW_REACH: f32 = 1.0;
const PETARD_SNOWBALL: f32 = 0.14;
const PETARD_MAN_REACH: f32 = 1.2;
const PETARD_PERSON_REACH: f32 = 2.2;
const PETARD_SHOVE: f32 = 2.4;
/// 2.25 pass 2: people on their feet within PETARD_DOWN_REACH (× power: a thump under snow 0.48 m) are knocked down —
/// the stock tumble, as by a cracker gone off in the hand; the thrower too. Further out to PETARD_PERSON_REACH: the shove.
const PETARD_DOWN_REACH: f32 = 1.2;
/// Once down by a bang, not down by another for this long (a chain of three keeps nobody on the ground).
const PETARD_DOWN_CALM: f64 = 4.0;
/// Nobody is knocked down or shoved where the ground falls away by more than this nearby.
const PETARD_DROP: f32 = 0.35;
/// Under a lump of snow the bang is a thump: this much of its push.
const PETARD_MUFFLED: f32 = 0.4;
/// One in this many is a dud (fizzles and smokes).
const PETARD_DUD_ONE_IN: u64 = 14;
const PETARD_BANGS_KEPT: usize = 12;

#[derive(Default)]
struct Petards {
    /// Host's switch for the evening.
    off: bool,
    /// Unopened packets: prop -> crackers in it.
    packs: BTreeMap<usize, u8>,
    lit: Vec<PetardLit>,
    bangs: Vec<PetardBang>,
    cooldown: BTreeMap<i32, u64>,
    /// Who was knocked down by a bang, when (PETARD_DOWN_CALM).
    downed: BTreeMap<i32, u64>,
    serial: u64,
    /// The last packet each player opened (prop kept in hand and the two others), for clients' little show.
    opened: BTreeMap<i32, PetardOpened>,
}
#[derive(Serialize, Clone)]
struct PetardLit { n: u64, prop: usize, actor: i32, start: u64, until: u64,
    #[serde(skip)] dud: bool,
    /// Where it lies when it would bang now: "snow" (under a lump: a thump) or "ice"/"stage" (a fizzle).
    #[serde(skip_serializing_if = "Option::is_none")] muffle: Option<&'static str> }
#[derive(Serialize, Clone)]
struct PetardBang { n: u64, lit: u64, at: [f32; 3], tick: u64,
    /// bang | thump | fizzle
    kind: &'static str,
    actor: i32,
    /// Who held it when it went off (0: nobody).
    hand: i32,
    /// Who was shoved (only shoved).
    shoved: Vec<i32>,
    /// Who was knocked down by it (the holder of a cracker gone off in the hand too).
    downed: Vec<i32> }
#[derive(Serialize, Clone)]
struct PetardOpened { tick: u64, kept: usize, others: Vec<usize> }

impl Map {
    /// After the firewood, before the ticket pool. Older prop ids do not move.
    fn lay_petards(&mut self) {
        let Some(stall) = &self.stall else { return };
        let room = MAX_PROPS.saturating_sub(self.props.len() + self.third_cups_to_come()).min(PETARD_PROPS);
        let [h, r] = PETARD_EXTENT;
        for n in 0..room {
            self.props.push(PropDef {
                kind: FESTIVE_KINDS[PETARD].into(), shape: PropShape::Cylinder { half_height: h, radius: r }, mass: 0.25,
                // Two rows of six in the stall's underground stock, beside the other goods (inside the span they use).
                position: [stall.stock[0] + ((n % 6) as f32 - 2.5) * 0.28, stall.stock[1] - 0.8, stall.stock[2] - 0.4 - (n / 6) as f32 * 0.2],
                rotation: prop_identity(), pushable: true, friction: 0.55, restitution: 0.38,
            });
        }
    }
}

/// RED_PETARD_TRACE=1: when each fuse is lit and each bang happens (wall ms), for the stand's latency checks.
fn petard_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_PETARD_TRACE").is_some())
}
fn petard_hash(n: u64) -> u64 { n.wrapping_mul(0x9E37_79B9_7F4A_7C15).rotate_left(17) ^ 0x5851_F42D }

impl Room {
    fn petard_lit_prop(&self, prop: usize) -> bool { self.festive.petards.lit.iter().any(|l| l.prop == prop) }
    fn petard_free_props(&self) -> Vec<usize> {
        (0..self.props.len()).filter(|&i| self.map.festive_kind(i) == Some(PETARD) && !self.festive.items.contains_key(&i)).collect()
    }
    /// A packet is sold only while its three crackers are all in stock (an unopened one still owes two).
    fn petard_can_sell(&self) -> Result<()> {
        if self.festive.petards.off { return Err("petards_off".into()); }
        let owed: usize = self.festive.petards.packs.values().map(|n| usize::from(n.saturating_sub(1))).sum();
        if self.petard_free_props().len() < PETARD_PACK as usize + owed { return Err("festive_sold_out".into()); }
        Ok(())
    }
    fn petard_fuse_tip(&self, prop: usize) -> Vector {
        let b = &self.physics.bodies[self.props[prop].body];
        b.translation() + *b.rotation() * Vector::Y * PETARD_FUSE_TIP
    }
    fn petard_near_stage(&self, at: Vector) -> bool { at.distance(self.map.point(DJ_POSITION)) < PETARD_STAGE_QUIET }
    fn petard_in_wing(&self, at: Vector) -> bool {
        let local = at - Vector::from_array(self.map.origin);
        self.map.quest.as_ref().is_some_and(|q| { let b = q.bounds; local.x >= b[0] && local.x <= b[2] && local.z >= b[1] && local.z <= b[3] })
    }
    /// THE SEAM: a flame that lights a fuse at `at`. Without fire.rs: the map's fire points, the tip of a lit sparkler
    /// and the end of another lit fuse. With fire.rs merged, add first:
    ///     `if self.fire_flame_at(at, margin, None).is_some() { return true; }`
    /// and drop the `map.fires` loop (fire.rs knows when a fire is out).
    fn petard_flame_at(&self, at: Vector, margin: f32, not: Option<usize>) -> bool {
        let reach = PETARD_LIGHT_REACH + margin;
        // (2.25 int, PETARDS.md seam: fire.rs knows every open flame — campfire, hearth, brazier, a lit candle — and
        // when one is out or a stove is closed; it replaces the map's plain fire points.)
        if self.fire_flame_at(at, margin, None).is_some() { return true; }
        let sparkler = self.festive.events.iter().filter(|e| e.kind == SPARKLER && e.until > self.tick).any(|e| match e.prop {
            Some(p) => {
                let b = &self.physics.bodies[self.props[p].body];
                (b.translation() + *b.rotation() * Vector::Y * FESTIVE_OUTLET[SPARKLER]).distance(at) < reach
            }
            // A bag sparkler burns in its holder's hand (0.7 m over the middle, as its event says).
            None if e.hand == 0 => self.spark_tip(e).is_some_and(|t| t.distance(at) < reach),
            None => self.players.get(&e.actor).is_some_and(|p| (self.physics.bodies[p.body].translation() + Vector::Y * 0.7).distance(at) < reach + 0.15),
        });
        sparkler || self.festive.petards.lit.iter().any(|l| Some(l.prop) != not && self.petard_fuse_tip(l.prop).distance(at) < reach)
    }
    /// Whether `actor` may light one now (and where they stand allows it).
    fn petard_rules(&self, actor: i32, at: Vector) -> Result<()> {
        let s = &self.festive.petards;
        if s.off { return Err("petards_off".into()); }
        if actor != 0 {
            if self.quest.teams.contains_key(&actor) || self.petard_in_wing(at) { return Err("petards_here".into()); }
            if s.cooldown.get(&actor).is_some_and(|t| *t > self.tick) { return Err("festive_cooldown".into()); }
            if s.lit.iter().filter(|l| l.actor == actor).count() >= PETARD_LIT_PLAYER { return Err("festive_cooldown".into()); }
        } else if self.petard_in_wing(at) { return Err("petards_here".into()); }
        if self.petard_near_stage(at) { return Err("petards_here".into()); }
        if s.lit.len() >= PETARD_LIT_ROOM { return Err("festive_busy".into()); }
        Ok(())
    }
    fn petard_light(&mut self, prop: usize, actor: i32, fuse: f64) {
        let s = &mut self.festive.petards;
        s.serial += 1;
        let n = s.serial;
        s.lit.push(PetardLit { n, prop, actor, start: self.tick, until: self.tick + crate::ticks(fuse).max(1), dud: petard_hash(n) % PETARD_DUD_ONE_IN == 0, muffle: None });
        if actor != 0 { s.cooldown.insert(actor, self.tick + crate::ticks(PETARD_COOLDOWN)); }
        if petard_trace() { eprintln!("PETARD lit n {n} prop {prop} actor {actor} tick {} fuse {fuse:.2} wall {:.1}", self.tick, wall_ms()); }
        self.revision += 1;
    }
    /// Activate on a held firecracker item: open a packet, or light a cracker whose fuse is at a flame.
    fn petard_activate(&mut self, actor: i32, prop: usize) -> Result<()> {
        if let Some(&left) = self.festive.petards.packs.get(&prop) { return self.petard_open(actor, prop, left); }
        let tip = self.petard_fuse_tip(prop);
        let at = self.physics.bodies[self.players[&actor].body].translation();
        self.petard_rules(actor, at)?;
        if !self.petard_flame_at(tip, PETARD_ASK_MARGIN, Some(prop)) { return Err("needs_flame".into()); }
        self.petard_light(prop, actor, PETARD_FUSE);
        Ok(())
    }
    fn petard_open(&mut self, actor: i32, prop: usize, left: u8) -> Result<()> {
        let others: Vec<usize> = self.petard_free_props().into_iter().take(usize::from(left.saturating_sub(1))).collect();
        if others.len() + 1 < usize::from(left) { return Err("festive_sold_out".into()); }
        self.festive.petards.packs.remove(&prop);
        let body = &self.physics.bodies[self.props[prop].body];
        let (from, turn) = (body.translation(), *body.rotation());
        let p = &self.players[&actor];
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        // (2.25 int: a slot holding a host's gift is taken too — red/225-gift's slots 1-3 are the same three.)
        let mut free: Vec<i32> = (0..FESTIVE_SLOTS as i32).filter(|s| !self.festive.items.values().any(|i| i.owner == actor && i.slot == *s) && self.gift_in_slot(actor, *s as usize).is_none()).collect();
        for (k, &q) in others.iter().enumerate() {
            let slot = if free.is_empty() { -1 } else { free.remove(0) };
            self.festive.items.insert(q, FestiveItem { prop: q, kind: PETARD, owner: if slot < 0 { 0 } else { actor }, slot, world_tick: self.tick, toasted: false, roast_start: None, cook: 0 });
            if slot >= 0 { self.festive_park(q); continue; }
            // No room in the pockets: it falls out of the torn paper, beside the hand, and rolls to the feet.
            let side = turn * Vector::X * if k == 0 { 0.07 } else { -0.07 };
            self.festive_place(q, Pose::from_parts(from + side, turn), true);
            let v = side * 6. - Vector::Y * 0.3 + (feet - from).with_y(0.).normalize_or_zero() * 0.4;
            self.physics.bodies[self.props[q].body].set_linvel(v, true);
        }
        self.festive.petards.opened.insert(actor, PetardOpened { tick: self.tick, kept: prop, others });
        self.revision += 1;
        Ok(())
    }
    /// Host's switch: off puts out every lit fuse (a fizzle) and stops sales and lighting for the evening.
    fn petards_allow(&mut self, actor: i32, allow: bool) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if self.festive.petards.off == !allow { return Ok(()); }
        self.festive.petards.off = !allow;
        if !allow {
            for l in std::mem::take(&mut self.festive.petards.lit) { self.petard_bang(l, Some("fizzle")); }
        }
        self.revision += 1;
        Ok(())
    }

    fn petard_step(&mut self) {
        let items = &self.festive.items;
        self.festive.petards.packs.retain(|p, _| items.contains_key(p));
        self.festive.petards.lit.retain(|l| items.get(&l.prop).is_some_and(|i| i.owner == 0));
        let keep = crate::ticks(3.);
        let tick = self.tick;
        self.festive.petards.bangs.retain(|b| tick.saturating_sub(b.tick) < keep);
        self.festive.petards.opened.retain(|_, o| tick.saturating_sub(o.tick) < keep);
        let calm = crate::ticks(PETARD_DOWN_CALM);
        self.festive.petards.downed.retain(|_, t| tick.saturating_sub(*t) < calm);
        // What it would do if it banged now, for clients to play the right one on time.
        for k in 0..self.festive.petards.lit.len() {
            let prop = self.festive.petards.lit[k].prop;
            let m = self.petard_muffle(self.physics.bodies[self.props[prop].body].translation());
            if self.festive.petards.lit[k].muffle != m { self.festive.petards.lit[k].muffle = m; self.revision += 1; }
        }
        let due: Vec<PetardLit> = self.festive.petards.lit.iter().filter(|l| l.until <= tick).cloned().collect();
        self.festive.petards.lit.retain(|l| l.until > tick);
        for l in due { self.petard_bang(l, None); }
        // Unlit crackers in the world whose fuse end touches a flame catch (thrown into the campfire, held to a
        // friend's sparkler or a lit fuse). Packets are sealed in paper and do not.
        let unlit: Vec<usize> = self.festive.items.values()
            .filter(|i| i.kind == PETARD && i.owner == 0 && !self.festive.petards.packs.contains_key(&i.prop) && !self.petard_lit_prop(i.prop))
            .map(|i| i.prop).collect();
        for prop in unlit {
            if !self.petard_flame_at(self.petard_fuse_tip(prop), 0., Some(prop)) { continue; }
            let actor = self.prop_holders(prop).next().unwrap_or(0);
            let at = self.physics.bodies[self.props[prop].body].translation();
            if self.petard_rules(actor, at).is_ok() { self.petard_light(prop, actor, PETARD_FUSE); }
        }
    }
    fn petard_muffle(&self, at: Vector) -> Option<&'static str> {
        if self.petard_near_stage(at) { return Some("stage"); }
        if self.map.icy(at.x, at.y - PETARD_EXTENT[1] - 0.03, at.z) { return Some("ice"); }
        let buried = self.snow.lumps.iter().any(|l| l.state != LumpState::Stock &&
            self.physics.bodies[self.props[l.prop].body].translation().distance(at) < l.radius + 0.02);
        buried.then_some("snow")
    }

    fn petard_bang(&mut self, l: PetardLit, forced: Option<&'static str>) {
        let prop = l.prop;
        let at = self.physics.bodies[self.props[prop].body].translation();
        let muffle = self.petard_muffle(at);
        let kind = forced.unwrap_or(if l.dud || matches!(muffle, Some("ice" | "stage")) { "fizzle" } else if muffle.is_some() { "thump" } else { "bang" });
        let hand = self.prop_holders(prop).next().unwrap_or(0);
        let (mut shoved, mut downed) = (Vec::new(), Vec::new());
        if kind != "fizzle" {
            let power = if kind == "thump" { PETARD_MUFFLED } else { 1. };
            if hand != 0 && self.petard_hand(hand, at) { downed.push(hand); }
            self.petard_kick_props(at, prop, power);
            self.petard_snow(at, power);
            self.cat_hears(at, 0.95 * power);
            // (2.25 int, PETARDS.md: a bang blows out a candle within 1.2 m; fire.rs relights it from a sparkler.)
            for i in 0..self.fires.state.len() {
                if self.fire_defs_cache()[i].kind == FireKind::Candle && self.fires.state[i].out.is_none() && self.fire_foot(i).distance(at) < 1.2 * power {
                    self.fires.state[i].out = Some(self.tick);
                    self.fire_event("snuff", self.fire_foot(i), 0.05, Some(i));
                }
            }
            let (s, d) = self.petard_shove(at, hand, power);
            shoved = s;
            downed.extend(d);
            // The next ones along a chain.
            let mut near: Vec<(f32, usize)> = self.festive.items.values()
                .filter(|i| i.kind == PETARD && i.owner == 0 && i.prop != prop && !self.festive.petards.packs.contains_key(&i.prop) && !self.petard_lit_prop(i.prop))
                .map(|i| (self.physics.bodies[self.props[i.prop].body].translation().distance(at), i.prop))
                .filter(|(d, _)| *d < PETARD_CHAIN_REACH).collect();
            near.sort_by(|a, b| a.0.total_cmp(&b.0));
            for (k, (_, q)) in near.into_iter().enumerate() {
                let qa = self.physics.bodies[self.props[q].body].translation();
                if self.petard_rules(0, qa).is_ok() { self.petard_light(q, l.actor, PETARD_CHAIN_FUSE + k as f64 * PETARD_CHAIN_STEP); }
            }
        }
        let s = &mut self.festive.petards;
        s.serial += 1;
        s.bangs.push(PetardBang { n: s.serial, lit: l.n, at: at.to_array(), tick: self.tick, kind, actor: l.actor, hand, shoved, downed });
        if s.bangs.len() > PETARD_BANGS_KEPT { s.bangs.remove(0); }
        if petard_trace() { eprintln!("PETARD bang n {} lit {} {kind} at {:?} hand {hand} tick {} wall {:.1}", s.serial, l.n, at.to_array(), self.tick, wall_ms()); }
        // The paper is spent: back to stock.
        self.festive.items.remove(&prop);
        self.festive_park(prop);
        self.revision += 1;
    }
    /// Gone off in the hand: harmless, a flash and a hop back, down for a moment (the stock knock, no damage).
    /// Whether it knocked the holder down (not when seated, riding, flying, in a quest team, down already or calm).
    fn petard_hand(&mut self, actor: i32, at: Vector) -> bool {
        let tick = self.tick;
        let barred = self.activities.riding(&actor) || self.quest.teams.contains_key(&actor)
            || self.festive.petards.downed.get(&actor).is_some_and(|t| tick.saturating_sub(*t) < crate::ticks(PETARD_DOWN_CALM));
        let Some(p) = self.players.get_mut(&actor) else { return false };
        p.grab = None;
        if p.seat.is_some() || barred || p.role.flying || p.tumble.is_some() || p.knocked.is_some() { return false; }
        let middle = self.physics.bodies[p.body].translation();
        let back = Vector::new(middle.x - at.x, 0., middle.z - at.z).normalize_or_zero();
        p.knocked = Some(back * 1.4 + Vector::Y * 2.2);
        p.knock_down = 1.;
        self.festive.petards.downed.insert(actor, tick);
        true
    }
    /// Whether the ground falls away by more than PETARD_DROP anywhere within 1.5 m of a body (where a fall could roll it).
    fn petard_near_drop(&self, collider: ColliderHandle, at: Vector, feet: f32) -> bool {
        let filter = QueryFilter::default().exclude_sensors().exclude_collider(collider);
        (0..8).any(|k| {
            let a = k as f32 * std::f32::consts::FRAC_PI_4;
            [0.75f32, 1.5].iter().any(|d| {
                let from = Vector::new(at.x + a.cos() * d, at.y, at.z + a.sin() * d);
                self.physics.cast_ray(&Ray::new(from, -Vector::Y), 3., true, filter).map_or(true, |(_, t)| from.y - t < feet - PETARD_DROP)
            })
        })
    }
    fn petard_kick_props(&mut self, at: Vector, own: usize, power: f32) {
        for i in 0..self.props.len() {
            if i == own || self.map.props[i].mass > PETARD_LIGHT_MASS || self.prop_holders(i).next().is_some() { continue; }
            if self.snow.lumps.iter().any(|l| l.prop == i) { continue; } // petard_snow
            let b = &self.physics.bodies[self.props[i].body];
            if !b.is_dynamic() { continue; }
            let to = b.translation() - at;
            let d = to.length();
            if d >= PETARD_PROP_REACH { continue; }
            let way = (to.normalize_or_zero() + Vector::Y * 0.6).normalize_or_zero();
            // Lighter things fly further; a full cup only rattles and hops.
            let kick = (PETARD_KICK * (1. - d / PETARD_PROP_REACH) * power * (0.25 / self.map.props[i].mass.max(0.25)).min(1.)).max(0.);
            let v = self.physics.bodies[self.props[i].body].linvel() + way * kick;
            self.physics.bodies[self.props[i].body].set_linvel(v, true);
            self.props[i].still = 0;
        }
    }
    fn petard_snow(&mut self, at: Vector, power: f32) {
        // A snowman's top lump is knocked off.
        for m in 0..self.snow.men.len() {
            let Some(top) = self.snow.men[m].as_ref().and_then(|s| s.lumps.last().copied()) else { continue };
            let n = self.snow.men[m].as_ref().unwrap().lumps.len();
            let q = self.physics.bodies[self.props[self.snow.lumps[top].prop].body].translation();
            if q.distance(at) - self.snow.lumps[top].radius < PETARD_MAN_REACH * power.max(0.6) {
                let away = (q - at).with_y(0.).normalize_or_zero() * 2.2 * power + Vector::Y * 1.2;
                self.snow_part(m, n - 1, away);
            }
        }
        // Snowballs burst; a bigger lump on its own is rocked.
        let near: Vec<usize> = (0..self.snow.lumps.len()).filter(|&k| {
            let l = &self.snow.lumps[k];
            l.state == LumpState::Loose && l.man < 0 &&
                self.physics.bodies[self.props[l.prop].body].translation().distance(at) - l.radius < PETARD_SNOW_REACH
        }).collect();
        for k in near {
            let (prop, radius) = (self.snow.lumps[k].prop, self.snow.lumps[k].radius);
            let q = self.physics.bodies[self.props[prop].body].translation();
            let away = (q - at).normalize_or_zero();
            if radius <= PETARD_SNOWBALL && power >= 1. {
                self.snow_stock(k);
                self.snow_burst(q, radius, 1, away * 2., vec![], 0);
            } else {
                self.snow_loose(k, away * 1.2 * power / radius.max(0.15) * 0.15 + Vector::Y * 0.6 * power);
            }
        }
    }
    /// People on their feet near it: within PETARD_DOWN_REACH × power knocked down (the stock tumble, away from it; the
    /// thrower as anyone), further out to PETARD_PERSON_REACH shoved away from it. Never somebody seated, riding, flying,
    /// down already, in a quest team or the wing, nor where the ground falls away by more than PETARD_DROP; a body
    /// down by a bang less than PETARD_DOWN_CALM ago is only shoved. No damage. (Shoved, knocked down.)
    fn petard_shove(&mut self, at: Vector, hand: i32, power: f32) -> (Vec<i32>, Vec<i32>) {
        let (mut shoved, mut downed) = (Vec::new(), Vec::new());
        let tick = self.tick;
        let who: Vec<i32> = self.players.iter().filter(|(a, p)| **a != hand && p.seat.is_none() && p.tumble.is_none() && p.knocked.is_none()
            && !p.role.flying && p.wing.is_none() && !self.activities.riding(a) && !self.quest.teams.contains_key(a)).map(|(a, _)| *a).collect();
        for actor in who {
            let p = &self.players[&actor];
            let middle = self.physics.bodies[p.body].translation();
            let feet = middle.y - p.half();
            let flat = Vector::new(middle.x - at.x, 0., middle.z - at.z);
            let d = flat.length();
            if d >= PETARD_PERSON_REACH || at.y > middle.y + p.half() + 0.4 || at.y < feet - 0.6 { continue; }
            let way = flat.try_normalize().unwrap_or(Vector::X);
            let calm = self.festive.petards.downed.get(&actor).is_some_and(|t| tick.saturating_sub(*t) < crate::ticks(PETARD_DOWN_CALM));
            if d < PETARD_DOWN_REACH * power && !calm && !self.petard_near_drop(p.collider, middle, feet) {
                let near = d / (PETARD_DOWN_REACH * power);
                let p = self.players.get_mut(&actor).unwrap();
                p.knocked = Some(way * (2.0 - 0.8 * near) * power.max(0.6) + Vector::Y * 1.8);
                p.knock_down = 1.;
                self.festive.petards.downed.insert(actor, tick);
                downed.push(actor);
                continue;
            }
            let near = d.min(PETARD_PERSON_REACH) / PETARD_PERSON_REACH;
            let speed = (PETARD_SHOVE * (1. - near * near) * power).min(PETARD_SHOVE);
            if speed < 0.3 { continue; }
            // Ground where it would take them, no lower than PETARD_DROP below their feet.
            let ahead = Vector::new(middle.x, middle.y, middle.z) + way * 0.8;
            let filter = QueryFilter::default().exclude_collider(p.collider).exclude_sensors();
            let ground = self.physics.cast_ray(&Ray::new(ahead, -Vector::Y), p.half() + PETARD_DROP, true, filter).is_some();
            if !ground { continue; }
            // As the stock game's shove does (the express, a thrown crate): the body is given the pace, here with a
            // little lift so that its idle grip does not stop it dead; it lands a step or so away.
            let body = self.players[&actor].body;
            let v = self.physics.bodies[body].linvel();
            let flat = (Vector::new(v.x, 0., v.z) + way * speed).clamp_length_max(PETARD_SHOVE.max(Vector::new(v.x, 0., v.z).length()));
            self.physics.bodies[body].set_linvel(Vector::new(flat.x, v.y.max(0.) + 1.0 + 0.3 * speed, flat.z), true);
            shoved.push(actor);
        }
        (shoved, downed)
    }

    fn petard_snapshot(&self) -> Value {
        let s = &self.festive.petards;
        let packs: Vec<[usize; 2]> = s.packs.iter().map(|(p, n)| [*p, usize::from(*n)]).collect();
        let opened: Vec<Value> = s.opened.iter().map(|(a, o)| json!({"actor":a,"tick":o.tick,"kept":o.kept,"others":o.others})).collect();
        json!({"off":s.off,"packs":packs,"lit":s.lit,"bangs":s.bangs,"opened":opened,"fuse":PETARD_FUSE})
    }
}

#[cfg(test)]
mod petard_tests {
    use super::*;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("petards".into(), map, 1).unwrap(); r.open = true;
        for actor in 1..=3 { r.join(actor, format!("guest {actor}")).unwrap(); }
        for actor in 1..=3 { r.quest.scores.entry(actor).or_default().coins = 20; }
        let counter = r.map.stall.as_ref().unwrap().counter;
        let at = r.map.point([counter[0] - 0.65, 1., counter[2]]);
        let body = r.players[&1].body; r.physics.bodies[body].set_translation(at, true);
        for _ in 0..crate::ticks(1.) { r.step(); }
        r
    }
    fn secs(r: &mut Room, s: f64) { for _ in 0..crate::ticks(s) { r.step(); } }
    fn act(r: &mut Room, actor: i32, prop: usize, mode: &str, slot: usize) -> Result<()> {
        r.action(actor, serde_json::from_value(json!({"action":"festive_use","kind":PETARD,"prop":prop,"slot":slot,"mode":mode})).unwrap())
    }
    fn aim_at(r: &mut Room, actor: i32, at: Vector) {
        let p = &r.players[&actor];
        let d = at - r.eye(p);
        r.input(actor, Input { seq: p.last_seq + 1, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2((d.x * d.x + d.z * d.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
    }
    fn buy(r: &mut Room) -> Result<usize> {
        let before: Vec<_> = r.festive.items.keys().copied().collect();
        r.action(1, serde_json::from_value(json!({"action":"festive_buy","physical":true,"kind":PETARD})).unwrap())?;
        Ok(*r.festive.items.keys().find(|k| !before.contains(k)).unwrap())
    }
    fn grab(r: &mut Room, actor: i32, prop: usize) {
        let at = r.physics.bodies[r.props[prop].body].translation();
        aim_at(r, actor, at); r.step();
        r.action(actor, Action::PropGrab { prop, point: None }).unwrap();
    }
    /// Somewhere open on the snow of the estate, away from the stall, fires, stage and other people.
    fn field(r: &Room) -> Vector {
        let fire = r.map.point(r.map.fires[2]);
        fire + Vector::new(3.5, 0., 0.)
    }
    fn stand(r: &mut Room, actor: i32, at: Vector) {
        let b = r.players[&actor].body; r.physics.bodies[b].set_translation(at, true); r.physics.bodies[b].set_linvel(Vector::ZERO, true);
    }
    /// A single cracker of player 1's, lying in the world at `at`.
    fn single(r: &mut Room, at: Vector) -> usize {
        let q = r.petard_free_props()[0];
        r.festive.items.insert(q, FestiveItem { prop: q, kind: PETARD, owner: 0, slot: -1, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
        r.festive_place(q, Pose::from_translation(at), true);
        q
    }

    #[test]
    fn the_kind_is_laid_after_every_2_24_prop_and_priced_like_a_sparkler() {
        let r = room();
        let first = (0..r.props.len()).find(|&i| r.map.festive_kind(i) == Some(PETARD)).unwrap();
        let last = first + PETARD_PROPS;
        assert!((first..last).all(|i| r.map.festive_kind(i) == Some(PETARD)));
        assert!((last..r.props.len()).all(|i| r.map.festive_kind(i) == Some(TRAIN_TICKET) || r.map.third_cups.contains(&i)));
        assert!(r.props.len() <= MAX_PROPS);
        let old = (0..first).filter(|&i| r.map.festive_kind(i).is_some() && !r.map.gift_pool.goods.contains(&i)).count(); // (2.25 int: not the gift pool)
        assert_eq!(old, 4 * FESTIVE_PER_KIND, "the four 2.24 kinds keep their sets and ids");
        assert_eq!(FESTIVE_PRICES[PETARD], FESTIVE_PRICES[SPARKLER]);
        assert_eq!(r.festive_snapshot()["prices"].as_array().unwrap().len(), 5);
    }

    #[test]
    fn a_packet_is_bought_opened_into_one_in_hand_and_two_in_pockets_and_refunds_nothing_once_opened() {
        let mut r = room();
        let pack = buy(&mut r).unwrap();
        assert_eq!(r.tokens(1), 20 + 3 - 2);
        assert_eq!(r.festive.petards.packs[&pack], 3);
        secs(&mut r, 0.5);
        grab(&mut r, 1, pack);
        act(&mut r, 1, pack, "activate", 0).unwrap();
        assert!(r.festive.petards.packs.is_empty());
        let mine: Vec<_> = r.festive.items.values().filter(|i| i.owner == 1).map(|i| i.slot).collect();
        assert_eq!(mine, vec![0, 1], "two into the free slots");
        assert_eq!(r.players[&1].grab.as_ref().unwrap().prop, pack, "one stays in the hand");
        // Pockets nearly full (two taken, one left): of the next packet one goes in, one falls out beside the hand.
        r.action(1, Action::PropRelease).unwrap();
        let other = buy(&mut r).unwrap(); secs(&mut r, 0.5);
        grab(&mut r, 1, other);
        act(&mut r, 1, other, "activate", 0).unwrap();
        assert_eq!(r.festive.items.values().filter(|i| i.owner == 1).count(), 3);
        let fell: Vec<_> = r.festive.items.values().filter(|i| i.kind == PETARD && i.owner == 0 && i.prop != pack && i.prop != other).map(|i| i.prop).collect();
        assert_eq!(fell.len(), 1);
        assert!(r.physics.bodies[r.props[fell[0]].body].is_dynamic());
        // Leaving drops what is in the pockets into the world as usual; the spent coins stay spent (opened).
        r.leave(1).unwrap();
        assert!(r.festive.items.values().all(|i| i.owner == 0));
    }

    #[test]
    fn a_packet_opened_beside_a_host_gift_does_not_put_a_cracker_into_the_gifts_slot() {
        // 2.25 int: red/225-gift's gifts and these pockets are the same three slots.
        let mut r = room();
        let mut slots: crate::world::GiftSlots = Default::default();
        slots[0] = Some(crate::world::GiftUnit { kind: 0, toasted: false });
        r.festive.gift.slots.insert(1, slots);
        let pack = buy(&mut r).unwrap();
        secs(&mut r, 0.5);
        grab(&mut r, 1, pack);
        act(&mut r, 1, pack, "activate", 0).unwrap();
        let mut mine: Vec<_> = r.festive.items.values().filter(|i| i.owner == 1).map(|i| i.slot).collect();
        mine.sort();
        assert_eq!(mine, vec![1, 2], "the crackers go round the gift");
        assert!(r.gift_in_slot(1, 0).is_some(), "the gift stays");
    }

    #[test]
    fn a_fuse_lights_at_fire_rs_flames_and_a_bang_blows_a_candle_out() {
        // 2.25 int (PETARDS.md seams with red/225-fire): fire.rs' flames light a fuse — a lit candle's wick too, which the
        // map's plain fire points never knew — and a bang within 1.2 m snuffs a candle.
        let mut r = room();
        let i = (0..r.fires.state.len()).find(|&i| r.fire_defs_cache()[i].kind == FireKind::Candle).expect("a candle on the map");
        let wick = r.fire_foot(i) + Vector::Y * 0.02;
        assert!(r.fires.state[i].out.is_none() && r.petard_flame_at(wick, 0., None), "a lit candle lights a fuse");
        let at = r.fire_foot(i) + Vector::new(0.6, 0.05, 0.);
        let q = single(&mut r, at);
        let lit = PetardLit { n: 1, prop: q, actor: 1, start: r.tick, until: r.tick, dud: false, muffle: None };
        r.petard_bang(lit, Some("bang"));
        assert!(r.fires.state[i].out.is_some(), "the bang blew the candle out");
        assert!(!r.petard_flame_at(wick, 0., None) || (0..r.fires.state.len()).any(|j| j != i && r.fires.state[j].out.is_none() && r.fire_foot(j).distance(wick) < 0.3),
            "an out candle lights nothing");
        // A fire put out by snow is no flame either; the campfire burning is.
        let c = (0..r.fires.state.len()).find(|&j| r.fire_defs_cache()[j].kind == FireKind::Campfire).expect("the campfire");
        let core = r.fire_foot(c) + Vector::Y * 0.3;
        assert!(r.petard_flame_at(core, 0., None), "the campfire lights a fuse");
    }

    #[test]
    fn sold_out_keeps_three_for_every_packet_and_the_host_switch_stops_sales() {
        let mut r = room();
        for _ in 0..4 { buy(&mut r).unwrap(); }
        let balance = r.tokens(1);
        assert_eq!(buy(&mut r).unwrap_err(), "festive_sold_out", "4 packets owe all 12");
        assert_eq!(r.tokens(1), balance);
        let mut r = room();
        assert_eq!(r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":4,"mode":"disable"})).unwrap()).unwrap_err(), "host_required");
        r.players.get_mut(&1).unwrap().role.kind = StageRole::Host;
        r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":4,"mode":"disable"})).unwrap()).unwrap();
        assert_eq!(buy(&mut r).unwrap_err(), "petards_off");
        assert_eq!(r.festive_snapshot()["petards"]["off"], true);
        r.action(1, serde_json::from_value(json!({"action":"festive_use","kind":4,"mode":"enable"})).unwrap()).unwrap();
        buy(&mut r).unwrap();
    }

    #[test]
    fn a_fuse_lights_only_at_a_flame_and_bangs_on_time_with_its_cooldown_and_caps() {
        let mut r = room();
        let fire = r.map.point(r.map.fires[2]);
        let q = single(&mut r, fire + Vector::new(2.5, 0.3, 0.));
        stand(&mut r, 1, fire + Vector::new(3.0, 0.2, 0.)); secs(&mut r, 0.3);
        grab(&mut r, 1, q);
        assert_eq!(act(&mut r, 1, q, "activate", 0).unwrap_err(), "needs_flame");
        // Held to the fire.
        let b = r.props[q].body; r.physics.bodies[b].set_translation(fire + Vector::new(0.45, 0.1, 0.), true);
        act(&mut r, 1, q, "activate", 0).unwrap();
        let lit = r.festive.petards.lit[0].clone();
        assert_eq!(lit.until - lit.start, crate::ticks(PETARD_FUSE));
        assert_eq!(act(&mut r, 1, q, "store", 0).unwrap_err(), "item_lit");
        r.action(1, Action::PropThrow { strength: 0.6, aim: None }).unwrap();
        let bangs = r.festive.petards.bangs.len();
        for _ in 0..crate::ticks(PETARD_FUSE) - 2 { r.step(); }
        assert_eq!(r.festive.petards.bangs.len(), bangs, "not before its time");
        secs(&mut r, 0.1);
        let bang = r.festive.petards.bangs.last().unwrap().clone();
        assert_eq!(bang.lit, lit.n); assert_eq!(bang.tick, lit.until);
        assert!(!r.festive.items.contains_key(&q) && r.physics.bodies[b].is_fixed(), "spent paper is back in stock");
        // Cooldown, and no more than two of one's own at once.
        let a = single(&mut r, fire + Vector::new(2.45, 0.2, 0.));
        r.festive.petards.cooldown.insert(1, r.tick + 10);
        assert_eq!(r.petard_rules(1, fire + Vector::X * 3.), Err("festive_cooldown".into()));
        r.festive.petards.cooldown.clear();
        for _ in 0..2 { r.petard_light(a, 1, 9.); }
        assert_eq!(r.petard_rules(1, fire + Vector::X * 3.), Err("festive_cooldown".into()));
        for _ in 0..6 { r.petard_light(a, 2, 9.); }
        r.festive.petards.cooldown.clear();
        assert_eq!(r.petard_rules(3, fire + Vector::X * 3.), Err("festive_busy".into()));
    }

    #[test]
    fn a_friends_lit_sparkler_or_a_lit_fuse_lights_a_cracker_touched_to_it() {
        let mut r = room();
        let at = field(&r) + Vector::Y * 0.4;
        // A lit sparkler event at a prop's tip (as festive_props makes it).
        let spark = (0..r.props.len()).find(|&i| r.map.festive_kind(i) == Some(SPARKLER)).unwrap();
        r.festive.items.insert(spark, FestiveItem { prop: spark, kind: SPARKLER, owner: 0, slot: -1, world_tick: r.tick, toasted: false, roast_start: None, cook: 0 });
        r.festive_place(spark, Pose::from_translation(at), true);
        r.physics.bodies[r.props[spark].body].set_gravity_scale(0., true);
        r.festive.serial += 1;
        let tip = at + Vector::Y * FESTIVE_OUTLET[SPARKLER];
        r.festive.events.push(FestiveEvent { id: r.festive.serial, actor: 2, kind: SPARKLER, prop: Some(spark), at: tip.to_array(), up: Some([0., 1., 0.]), start: r.tick, until: r.tick + 500, hand: 0 });
        let q = single(&mut r, tip - Vector::Y * PETARD_FUSE_TIP + Vector::X * 0.05);
        r.physics.bodies[r.props[q].body].set_gravity_scale(0., true);
        r.step();
        assert_eq!(r.festive.petards.lit.len(), 1, "caught from the sparkler");
        // Its lit fuse lights the next one's.
        let near = r.petard_fuse_tip(q) + Vector::new(0.1, -PETARD_FUSE_TIP, 0.);
        let next = single(&mut r, near);
        r.physics.bodies[r.props[next].body].set_gravity_scale(0., true);
        r.festive.events.clear();
        r.step();
        assert_eq!(r.festive.petards.lit.len(), 2, "caught from the lit fuse");
    }

    #[test]
    fn a_bang_lights_a_chain_of_three_kicks_light_props_bursts_snowballs_and_shoves_but_not_the_seated() {
        let mut r = room();
        let at = field(&r);
        let ground = r.physics.cast_ray(&Ray::new(at + Vector::Y * 3., -Vector::Y), 6., true, QueryFilter::default()).unwrap().1;
        let floor = at + Vector::Y * (3. - ground);
        let a = single(&mut r, floor + Vector::Y * 0.03);
        let b = single(&mut r, floor + Vector::new(0.5, 0.03, 0.));
        let c = single(&mut r, floor + Vector::new(1.0, 0.03, 0.));
        secs(&mut r, 0.3);
        stand(&mut r, 2, floor + Vector::new(-1.0, 0.95, 0.));
        stand(&mut r, 3, floor + Vector::new(0., 0.95, -1.0));
        let three = r.players[&3].body;
        r.players.get_mut(&3).unwrap().seat = Some(0);
        secs(&mut r, 0.2);
        let before2 = r.physics.bodies[r.players[&2].body].translation();
        r.petard_light(a, 1, 0.1);
        secs(&mut r, 0.2);
        assert_eq!(r.festive.petards.bangs.last().unwrap().kind, "bang");
        assert_eq!(r.festive.petards.bangs.last().unwrap().shoved, Vec::<i32>::new());
        assert_eq!(r.festive.petards.bangs.last().unwrap().downed, vec![2], "1 m off: down; the seated one not");
        secs(&mut r, 0.3);
        let moved = r.physics.bodies[r.players[&2].body].translation() - before2;
        assert!(moved.x < -0.2 && moved.length() < 1.5, "down away from it: {moved:?}");
        assert!(r.players[&2].tumble.is_some(), "a knock-down");
        assert!(r.players[&3].tumble.is_none() && r.players[&3].seat.is_some());
        let _ = three;
        assert!(r.festive.petards.lit.iter().any(|l| l.prop == b), "the next caught");
        secs(&mut r, 2.5);
        let kinds: Vec<_> = r.festive.petards.bangs.iter().map(|x| x.lit).collect();
        assert_eq!(kinds.len(), 3, "a chain of three: {kinds:?}");
        assert!(!r.festive.items.contains_key(&c));
    }

    #[test]
    fn a_bang_by_a_snowman_knocks_its_top_lump_off_and_a_thump_does_not_burst_a_snowball() {
        let mut r = room();
        let man = r.snow.men.iter().position(|m| m.as_ref().is_some_and(|m| m.authored >= 0)).unwrap();
        let (n, top) = { let m = r.snow.men[man].as_ref().unwrap(); (m.lumps.len(), *m.lumps.last().unwrap()) };
        let at = r.physics.bodies[r.props[r.snow.lumps[top].prop].body].translation();
        let q = single(&mut r, at + Vector::new(0.7, -0.3, 0.));
        let l = PetardLit { n: 1, prop: q, actor: 1, start: r.tick, until: r.tick, dud: false, muffle: None };
        r.petard_bang(l, None);
        assert_eq!(r.festive.petards.bangs.last().unwrap().kind, "bang");
        assert!(r.snow.men[man].as_ref().map_or(0, |m| m.lumps.len()) < n, "the top came off");
        assert_eq!(r.snow.lumps[top].state, LumpState::Loose);
    }

    #[test]
    fn a_cracker_not_thrown_goes_off_in_the_hand_harmlessly_and_knocks_the_holder_down_briefly() {
        let mut r = room();
        let at = field(&r);
        stand(&mut r, 1, at + Vector::Y * 1.); secs(&mut r, 0.5);
        let eye = r.eye(&r.players[&1]);
        let q = single(&mut r, eye + Vector::new(0., -0.3, 0.6));
        grab(&mut r, 1, q);
        r.petard_light(q, 1, 0.3);
        secs(&mut r, 0.4);
        let bang = r.festive.petards.bangs.last().unwrap().clone();
        assert_eq!((bang.kind, bang.hand), ("bang", 1));
        assert!(r.players[&1].grab.is_none());
        secs(&mut r, 0.1);
        assert!(r.players[&1].tumble.is_some(), "a hop back onto the ground");
        secs(&mut r, 3.);
    }

    #[test]
    fn inside_a_snow_lump_it_thumps_on_ice_or_by_the_stage_it_fizzles() {
        let mut r = room();
        let at = field(&r) + Vector::Y * 0.5;
        let q = single(&mut r, at);
        assert_eq!(r.petard_muffle(r.map.point(DJ_POSITION)), Some("stage"));
        // A lump of snow round it.
        let k = r.snow.lumps.iter().position(|l| l.state == LumpState::Stock).unwrap();
        r.snow_loose(k, Vector::ZERO);
        let lump = r.snow.lumps[k].prop;
        r.physics.bodies[r.props[lump].body].set_translation(at, true);
        assert_eq!(r.petard_muffle(at), Some("snow"));
        r.festive.petards.serial = 0;
        let l = PetardLit { n: 1, prop: q, actor: 1, start: r.tick, until: r.tick, dud: false, muffle: None };
        r.petard_bang(l, None);
        assert_eq!(r.festive.petards.bangs.last().unwrap().kind, "thump");
        let ice = &r.map.ice[0];
        let (cx, cz) = ice.outline.iter().fold((0., 0.), |s, p| (s.0 + p[0] / ice.outline.len() as f32, s.1 + p[1] / ice.outline.len() as f32));
        let on_ice = Vector::from_array(r.map.origin) + Vector::new(cx, ice.level[0] + 0.01 + PETARD_EXTENT[1] + 0.03, cz);
        assert_eq!(r.petard_muffle(on_ice), Some("ice"));
    }

    #[test]
    fn duds_are_rare_and_the_host_switch_puts_out_what_burns() {
        let duds = (1..=1400u64).filter(|n| petard_hash(*n) % PETARD_DUD_ONE_IN == 0).count();
        assert!((60..=140).contains(&duds), "{duds} duds in 1400");
        let mut r = room();
        let spot = field(&r) + Vector::Y * 0.3;
        let q = single(&mut r, spot);
        r.petard_light(q, 1, 5.);
        r.players.get_mut(&2).unwrap().role.kind = StageRole::Host;
        r.action(2, serde_json::from_value(json!({"action":"festive_use","kind":4,"mode":"disable"})).unwrap()).unwrap();
        assert!(r.festive.petards.lit.is_empty());
        assert_eq!(r.festive.petards.bangs.last().unwrap().kind, "fizzle");
        assert_eq!(r.petard_rules(1, field(&r)), Err("petards_off".into()));
    }

    #[test]
    fn no_lighting_for_a_quest_team_or_in_the_wing() {
        let mut r = room();
        r.quest.teams.insert(1, 1);
        assert_eq!(r.petard_rules(1, field(&r)), Err("petards_here".into()));
        let b = r.map.quest.as_ref().unwrap().bounds;
        let wing = Vector::from_array(r.map.origin) + Vector::new((b[0] + b[2]) / 2., 0., (b[1] + b[3]) / 2.);
        assert_eq!(r.petard_rules(2, wing), Err("petards_here".into()));
        assert!(r.petard_rules(2, field(&r)).is_ok());
    }
    /// A bare bang at `at` on the ground (a lit cracker of player 1's, fuse out now).
    fn bang_at(r: &mut Room, at: Vector) -> PetardBang {
        let q = single(r, at);
        r.petard_light(q, 1, 0.02);
        for _ in 0..crate::ticks(0.1) { r.step(); }
        r.festive.petards.bangs.last().unwrap().clone()
    }
    /// Seconds until `actor`, keys held forward from now, is up again.
    fn get_up(r: &mut Room, actor: i32) -> f32 {
        for t in 0..crate::ticks(8.) {
            let seq = r.players[&actor].last_seq + 1;
            r.input(actor, Input { seq, direction: [0., 1.], ..Default::default() }).unwrap();
            r.step();
            if r.players[&actor].tumble.is_none() { return t as f32 / TICK_HZ as f32; }
        }
        99.
    }
    fn floor_of(r: &Room, at: Vector) -> Vector {
        let ground = r.physics.cast_ray(&Ray::new(at + Vector::Y * 3., -Vector::Y), 6., true, QueryFilter::default()).unwrap().1;
        at + Vector::Y * (3. - ground)
    }

    #[test]
    fn a_bang_knocks_down_everyone_within_1_2_m_the_thrower_too_and_only_shoves_out_to_2_2_m() {
        let mut r = room();
        r.join(4, "guest 4".into()).unwrap();
        let floor = floor_of(&r, field(&r));
        stand(&mut r, 1, floor + Vector::new(0.7, 0.95, 0.));   // the thrower, close
        stand(&mut r, 2, floor + Vector::new(-0.3, 0.95, 0.));  // at his feet
        stand(&mut r, 3, floor + Vector::new(0., 0.95, 1.9));   // 1.9 m
        stand(&mut r, 4, floor + Vector::new(0., 0.95, -3.0));  // out of reach
        secs(&mut r, 0.3);
        // The drop guard: ground 0.35 m and more below one's feet within 1.5 m.
        let p = &r.players[&2];
        let middle = r.physics.bodies[p.body].translation();
        let feet = middle.y - p.half();
        assert!(!r.petard_near_drop(p.collider, middle, feet));
        assert!(r.petard_near_drop(p.collider, middle, feet + 0.4), "as on a ledge 0.4 m high");
        assert!(!r.petard_near_drop(p.collider, middle, feet + 0.3), "a step of 0.3 m is not a drop");
        let three = r.physics.bodies[r.players[&3].body].translation();
        let bang = bang_at(&mut r, floor + Vector::Y * 0.03);
        assert_eq!(bang.kind, "bang");
        let mut downed = bang.downed.clone(); downed.sort();
        assert_eq!(downed, vec![1, 2], "the thrower and the one at his feet are down");
        assert_eq!(bang.shoved, vec![3], "1.9 m: only a shove");
        secs(&mut r, 0.2);
        assert!(r.players[&1].tumble.is_some() && r.players[&2].tumble.is_some());
        assert!(r.players[&3].tumble.is_none() && r.players[&4].tumble.is_none());
        let moved = r.physics.bodies[r.players[&3].body].translation() - three;
        assert!(moved.z > 0.03 && moved.length() < 0.8, "shoved a little away: {moved:?}");
        // Down for the stock lock (1 s), then up on a walking key once lain still (the world has no damage at all).
        let lay = get_up(&mut r, 2);
        assert!(lay + 0.3 > 0.95 && lay < 4., "down {lay:.2} s + 0.3, then up");
    }

    #[test]
    fn nobody_seated_riding_flying_in_a_quest_team_or_the_wing_or_by_a_drop_is_knocked_down() {
        let mut r = room();
        r.join(4, "guest 4".into()).unwrap();
        r.join(5, "guest 5".into()).unwrap();
        let floor = floor_of(&r, field(&r));
        for (k, a) in [1, 2, 3, 4, 5].iter().enumerate() {
            let w = k as f32 * std::f32::consts::TAU / 5.;
            stand(&mut r, *a, floor + Vector::new(w.cos() * 0.6, 0.95, w.sin() * 0.6));
        }
        secs(&mut r, 0.3);
        r.players.get_mut(&1).unwrap().seat = Some(0);
        r.activities.berths[0] = 2;
        r.players.get_mut(&3).unwrap().role.flying = true;
        r.quest.teams.insert(4, 1);
        r.players.get_mut(&5).unwrap().wing = Some(0);
        let bang = bang_at(&mut r, floor + Vector::Y * 0.03);
        assert!(bang.downed.is_empty() && bang.shoved.is_empty(), "{:?} {:?}", bang.downed, bang.shoved);
    }

    #[test]
    fn a_chain_of_three_knocks_one_down_once_and_after_the_calm_again() {
        let mut r = room();
        let floor = floor_of(&r, field(&r));
        stand(&mut r, 2, floor + Vector::new(0.5, 0.95, 0.5));
        secs(&mut r, 0.3);
        let a = single(&mut r, floor + Vector::new(0., 0.03, 0.));
        let _ = single(&mut r, floor + Vector::new(0.4, 0.03, 0.));
        let _ = single(&mut r, floor + Vector::new(0.8, 0.03, 0.));
        secs(&mut r, 0.2);
        r.petard_light(a, 1, 0.05);
        let mut seen: Vec<PetardBang> = Vec::new();
        for _ in 0..crate::ticks(2.) {
            r.step();
            for b in &r.festive.petards.bangs { if !seen.iter().any(|x| x.n == b.n) { seen.push(b.clone()); } }
        }
        let down = 2. + get_up(&mut r, 2);
        let bangs: Vec<_> = seen.iter().filter(|b| b.kind == "bang").collect();
        assert_eq!(bangs.len(), 3);
        assert_eq!(bangs.iter().map(|b| b.downed.len()).sum::<usize>(), 1, "down once for the three");
        assert!(bangs[0].downed == vec![2]);
        assert!(down < 4., "not kept on the ground: {down:.2} s from the first bang");
        // Still within the calm: a shove only. After it: down again.
        stand(&mut r, 2, floor + Vector::new(0.4, 0.95, 0.)); secs(&mut r, 0.3);
        r.festive.petards.downed.insert(2, r.tick - crate::ticks(PETARD_DOWN_CALM) + crate::ticks(1.));
        let b = bang_at(&mut r, floor + Vector::Y * 0.03);
        assert!(b.downed.is_empty() && b.shoved == vec![2], "calm: {:?} {:?}", b.downed, b.shoved);
        secs(&mut r, 1.5);
        stand(&mut r, 2, floor + Vector::new(0.4, 0.95, 0.)); secs(&mut r, 0.3);
        let b = bang_at(&mut r, floor + Vector::Y * 0.03);
        assert_eq!(b.downed, vec![2], "calm over");
    }

    #[test]
    fn a_thump_under_snow_knocks_down_only_within_half_a_metre_and_a_fizzle_nobody() {
        let mut r = room();
        let floor = floor_of(&r, field(&r));
        stand(&mut r, 2, floor + Vector::new(0.35, 0.95, 0.));
        stand(&mut r, 3, floor + Vector::new(-0.8, 0.95, 0.));
        secs(&mut r, 0.3);
        let at = floor + Vector::Y * 0.1;
        let q = single(&mut r, at);
        let k = r.snow.lumps.iter().position(|l| l.state == LumpState::Stock).unwrap();
        r.snow_loose(k, Vector::ZERO);
        let lump = r.snow.lumps[k].prop;
        r.physics.bodies[r.props[lump].body].set_translation(at, true);
        let l = PetardLit { n: 1, prop: q, actor: 1, start: r.tick, until: r.tick, dud: false, muffle: None };
        r.petard_bang(l, None);
        let b = r.festive.petards.bangs.last().unwrap().clone();
        assert_eq!(b.kind, "thump");
        assert_eq!((b.downed.clone(), b.shoved.clone()), (vec![2], vec![3]), "0.35 m down, 0.8 m shoved");
        let mut r = room();
        stand(&mut r, 2, floor + Vector::new(0.3, 0.95, 0.)); secs(&mut r, 0.3);
        let q = single(&mut r, floor + Vector::Y * 0.03);
        let l = PetardLit { n: 1, prop: q, actor: 1, start: r.tick, until: r.tick, dud: true, muffle: None };
        r.petard_bang(l, None);
        let b = r.festive.petards.bangs.last().unwrap().clone();
        assert!(b.kind == "fizzle" && b.downed.is_empty() && b.shoved.is_empty());
    }
}
