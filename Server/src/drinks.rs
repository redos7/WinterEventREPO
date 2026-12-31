// The drinks on the tables are things of the world like any other (props.rs): one takes a cup with the
// stock grabber, carries it, sets it down, knocks it over, throws it. What is in it is the server's to
// know: three sips. A cup that moves too fast or tips too far loses all the remaining drink at once,
// as does the base game's cocktail glass. An empty cup left alone
// goes back to its table full, and so in time does a full one left lying about.

include!("mouthful.rs");
include!("pour.rs");

/// The client's models, in the order the tables are laid: `Map::drinks[i]` is of kind `i % 6`.
pub const CUP_KINDS: [&str; 6] = ["drink_cocoa", "drink_latte", "drink_tea", "drink_mulled", "drink_sparkling", "drink_berry"];
/// Half the height and the radius of each vessel as a cylinder.
const CUP_SHAPE: [(f32, f32); 6] = [(0.08, 0.064), (0.075, 0.10), (0.0725, 0.085), (0.09, 0.052), (0.13, 0.038), (0.105, 0.058)];
const CUP_SIPS: u8 = 3;
/// A prop's index kept for a cup before a third chair (data/props.json, lay_snow).
const VACANT: &str = "vacant";
// Put a single presentation tick on the confirmed spill. Input normally arrives
// at 50 Hz, even while standing still. A pause in that stream is visible here
// before the next ping report. Never change the physics or wait for a client.
const SPILL_LEAD: u64 = crate::ticks(0.12);
const SPILL_STALL_LEAD: u64 = crate::ticks(0.56);
const SPILL_CATCHUP: u64 = crate::ticks(0.08);
const SPILL_MAX_LEAD: u64 = crate::ticks(0.64);
const SPILL_PING_FRESH: u64 = crate::ticks(9.);

#[derive(Default)]
struct SpillCadence {
    last: Option<u64>,
    // Decreasing lead times with increasing expiry ticks. Only a player who
    // misses six or more ticks ever allocates, at most one entry per lead.
    recent: std::collections::VecDeque<(u64, u64)>,
}
impl SpillCadence {
    fn observe(&mut self, tick: u64) {
        // A player loading the level hasn't started sending input yet.
        let Some(previous) = self.last.replace(tick) else { return };
        let gap = tick.saturating_sub(previous);
        if gap >= crate::ticks(2.) { self.recent.clear(); return; }
        while self.recent.front().is_some_and(|&(_, until)| until <= tick) { self.recent.pop_front(); }
        if gap < crate::ticks(0.12) { return; }
        // A slightly shorter stall must still count when the largest expires.
        let lead = (SPILL_LEAD + gap + SPILL_CATCHUP).min(SPILL_STALL_LEAD);
        while self.recent.back().is_some_and(|&(prior, _)| prior <= lead) { self.recent.pop_back(); }
        self.recent.push_back((lead, tick + crate::ticks(4.)));
    }
    fn lead(&self, tick: u64) -> u64 {
        let Some(last) = self.last else { return SPILL_LEAD };
        let gap = tick.saturating_sub(last);
        if gap >= crate::ticks(2.) { return SPILL_LEAD; }
        if gap >= crate::ticks(0.12) {
            // Still in a stall. Its length isn't known yet.
            SPILL_STALL_LEAD
        } else {
            self.recent.iter().find(|&&(_, until)| tick < until).map_or(SPILL_LEAD, |&(lead, _)| lead)
        }
    }
}
fn spill_presentation(players: &BTreeMap<i32, Player>, tick: u64) -> u64 {
    let mut present = 0;
    let mut lead = SPILL_LEAD;
    for p in players.values().filter(|p| !p.removed) {
        present += 1;
        let recovery = p.spill_cadence.lead(tick);
        lead = lead.max(recovery);
        // A steady stream of inputs can still travel a long way. Use the
        // player list's smoothed RTT only while the player is sending input.
        let Some(ms) = p.ping else { continue };
        if p.ping_at == 0 || tick.saturating_sub(p.ping_at) >= SPILL_PING_FRESH { continue; }
        if !p.spill_cadence.last.is_some_and(|last| tick.saturating_sub(last) < crate::ticks(2.)) { continue; }
        // Round one-way transit up to a whole tick and allow for jitter and
        // reliable delivery. Recovery already budgets SPILL_LEAD for transit.
        // Add only the excess for this player, never another guest's latency.
        let transit = (ms * TICK_HZ as f32 / 2000.).ceil() as u64;
        let delivery = transit.min(crate::ticks(0.30)) + crate::ticks(0.06);
        lead = lead.max((recovery + delivery.saturating_sub(SPILL_LEAD)).min(SPILL_MAX_LEAD));
    }
    tick + if present > 1 { lead } else { SPILL_LEAD }
}
/// A splash carries this far, and this wide of where its thrower looks.
const SPLASH_REACH: f32 = 3.;
const SPLASH_HALF_ANGLE_COS: f32 = 0.906;
/// An empty cup is back on its table, full, this long after it was let alone; a full one that is not
/// where it belongs, after this long.
const CUP_REFILL_TICKS: u32 = 20 * TICK_HZ;
const CUP_TIDY_TICKS: u32 = 120 * TICK_HZ;
/// One buys at the stall from this near its counter.
const STALL_REACH: f32 = 3.5;
// ValuableCocktail loses everything at once when it goes faster than this, or leans past 0.4 of upright. The speed is kept;
// a leaning cup pours (pour.rs), since 2.37.
const CUP_SPILL_SPEED: f32 = 7.;
/// Height above the foot and inner radius of the lip, from LiquidShape.Kinds in the client (metres).
const CUP_LIP: [(f32, f32); 6] = [(0.144, 0.0576), (0.150, 0.0998), (0.142, 0.0790), (0.140, 0.0494), (0.256, 0.0262), (0.166, 0.0575)];
/// Stop crediting a throw once it lands, is caught, or gets returned to its place.
const CUP_LANDING_JOLT: f32 = 1.5;
const CUP_FLIGHT_TICKS: u32 = 4 * TICK_HZ;
const SPLASH_REACH_AROUND_CUP: f32 = 1.1;
/// How fast a drink runs over the lip of a tipped cup (m/s), besides the cup's own velocity.
const SPILL_POUR_SPEED: f32 = 1.1;

/// So fast the drink leaves its cup as one, wherever the lip is: a throw.
/// Nearer than this to its holder's middle (m, flat) a cup in the hand touches no guest; let go, it does again from here on.
const CUP_CLOSE: f32 = 0.7;
const CUP_CLEAR: f32 = 0.42;
/// Solid for the world, not for guests nor for what else is loose (those all look for group 1 or 2: doorway.rs).
fn cup_close_groups() -> InteractionGroups {
    let mut groups = InteractionGroups::all();
    groups.memberships = Group::GROUP_5;
    groups
}
fn cup_flung(velocity: Vector) -> bool {
    velocity.length_squared() > CUP_SPILL_SPEED * CUP_SPILL_SPEED
}

/// The market stall: one cup of each kind in stock (out of sight under its floor, and fixed there), handed
/// over the counter for a token. In the map's own measure.
#[derive(Clone, Deserialize)]
pub struct StallDef {
    /// The middle of the counter's front edge: where one stands to buy.
    pub counter: [f32; 3],
    /// Where a cup can be set down on the counter (the top of it: a cup stands on these points).
    pub serve: Vec<[f32; 3]>,
    /// Where the stock is kept.
    pub stock: [f32; 3],
}

// All the cups go out together whenever one of them changes: what has nothing to say is left out (2.37: 8.5 kB before).
fn no_spill(s: &[f32; 6]) -> bool { s.iter().all(|x| *x == 0.) }
fn nobody(actor: &i32) -> bool { *actor == 0 }
#[derive(Clone, Serialize)]
struct Drink {
    /// Which prop is the cup.
    prop: usize,
    /// Who holds it (the first of them), or 0.
    owner: i32,
    /// What is left in thirds of a drink, begun ones counted: the measure everybody else goes by.
    sips: u8,
    /// What is left, exactly: a part of a full drink (pour.rs). Whoever sets `sips` by itself sets this with it (`measure`).
    #[serde(skip)]
    amount: f32,
    /// How its surface leans off level (pour.rs).
    #[serde(skip)]
    slosh: Slosh,
    /// Of which of the six it is made up, once something else was poured in.
    #[serde(skip)]
    mix: Option<[f32; 6]>,
    /// What of the bar's cocktails was poured in (bar_glasses.rs): their shares; then `mix` has the rest.
    #[serde(skip)]
    bar: Blend,
    /// Which of its toppings are still in it (a bit each, as many as TOPPINGS says), and what has run out since the last one went.
    #[serde(skip)]
    toppings: u8,
    /// What else floats in it: (whose, which) of the six kinds' own, come over from another cup (or, one day, chosen at the stall).
    #[serde(skip)]
    extras: Vec<(u8, u8)>,
    #[serde(skip)]
    swept: f32,
    /// What runs into a mouth just now: whose, how much so far, of how many thirds, and when last.
    #[serde(skip)]
    drunk: Option<(i32, f32, u8, u64)>,
    /// So near its holder that the two would touch: then it touches no guest.
    #[serde(skip)]
    close: bool,
    /// Remains true until the next refill, including for clients joining after the spill.
    spilled_empty: bool,
    #[serde(skip)]
    sip_tick: u64,
    serial: u64,
    /// How many times it has been emptied on the floor, and the last of them: where (world), which
    /// way, whether it was thrown, and who was in the way.
    spilt: u32,
    #[serde(skip_serializing_if = "Option::is_none")]
    spill_at: Option<u64>,
    #[serde(skip_serializing_if = "no_spill")]
    spill: [f32; 6],
    thrown: bool,
    #[serde(skip_serializing_if = "Vec::is_empty")]
    hit: Vec<i32>,
    /// Of the last spill: what somebody drank (mouthful.rs).
    #[serde(skip_serializing_if = "Option::is_none")]
    gulp: Option<Gulp>,
    /// Who bought it last (the stall's cups only).
    #[serde(skip_serializing_if = "nobody")]
    bought: i32,
    #[serde(skip)]
    idle: u32,
    // Thrown full and not come down yet.
    #[serde(skip)]
    flight: Option<Flight>,
}
#[derive(Clone)]
struct Flight {
    thrower: i32,
    ticks: u32,
    // Where it was and how it went at the end of the last tick.
    at: Vector,
    pace: Vector,
}
impl Map {
    /// The cups as props, after the authored ones (whose indices the quest rooms know by heart).
    fn lay_cups(&mut self) {
        self.first_cup = self.props.len();
        for (i, at) in self.drinks.iter().enumerate() {
            let (half_height, radius) = CUP_SHAPE[i % 6];
            self.props.push(PropDef {
                kind: CUP_KINDS[i % 6].into(),
                shape: PropShape::Cylinder { half_height, radius },
                mass: 0.3,
                // The place is marked a finger's breadth above the cloth.
                position: [at[0], at[1] - 0.006 + half_height, at[2]],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.8,
                restitution: 0.05,
            });
        }
        // The stall's stock follows the tables' cups: one of each kind.
        if let Some(stall) = self.stall.as_ref().filter(|_| self.drinks.len() % 6 == 0) {
            for kind in 0..6 {
                let (half_height, radius) = CUP_SHAPE[kind];
                self.props.push(PropDef {
                    kind: CUP_KINDS[kind].into(),
                    shape: PropShape::Cylinder { half_height, radius },
                    mass: 0.3,
                    position: [stall.stock[0] + (kind as f32 - 2.5) * 0.3, stall.stock[1], stall.stock[2]],
                    rotation: prop_identity(),
                    pushable: true,
                    friction: 0.8,
                    restitution: 0.05,
                });
            }
        }
    }
    /// The cups before the hall's third chairs (2.34.46): last among the drinks, so the stall's stock and the gift cups keep
    /// the numbers that clients know them by. As props they first take the vacant places among the earlier ones (three
    /// loose balls that lay by the courtyard's gifts, and a lump of snow), so that no other prop changes its index.
    fn lay_third_cups(&mut self) {
        self.third_cups.clear();
        for (i, at) in self.third_drinks.iter().enumerate() {
            let (half_height, radius) = CUP_SHAPE[i % 6];
            let cup = PropDef {
                kind: CUP_KINDS[i % 6].into(),
                shape: PropShape::Cylinder { half_height, radius },
                mass: 0.3,
                position: [at[0], at[1] - 0.006 + half_height, at[2]],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.8,
                restitution: 0.05,
            };
            let place = self.props.iter().position(|p| p.kind == VACANT);
            self.third_cups.push(place.unwrap_or(self.props.len()));
            match place {
                Some(place) => self.props[place] = cup,
                None => self.props.push(cup),
            }
        }
    }
    /// How many of those cups will need an index of their own.
    fn third_cups_to_come(&self) -> usize {
        self.third_drinks.len().saturating_sub(self.props.iter().filter(|p| p.kind == VACANT).count())
    }
    /// Whether a drink is a table's: the thirty of the hall as built, and the third chairs' at the end of the list.
    fn table_drink(&self, drink: usize) -> bool {
        drink < self.drinks.len() || drink >= self.cups() + self.gift_pool.cups.len()
    }
    /// How many cups there are: the tables' and the stall's.
    pub(crate) fn cups(&self) -> usize {
        self.drinks.len() + if self.stall.is_some() && self.drinks.len() % 6 == 0 { 6 } else { 0 }
    }
}
impl Room {
    fn drinks_new(map: &Map) -> Vec<Drink> {
        // A map whose props were put together by hand (a test's) has no cups laid.
        if !(0..map.cups()).all(|i| map.props.get(map.first_cup + i).is_some_and(|p| p.kind == CUP_KINDS[i % 6])) {
            return vec![];
        }
        // The host's gift cups follow the stall's (festive_gifts.rs): drink `cups() + j` is of kind `j % 6`. Then the third chairs'.
        (0..map.cups()).map(|i| map.first_cup + i).chain(map.gift_pool.cups.iter().copied()).chain(map.third_cups.iter().copied())
            .map(|prop| Drink { prop, owner: 0, sips: CUP_SIPS, amount: 1., slosh: Slosh::default(), mix: None, bar: vec![], toppings: 0xff, extras: vec![], swept: 0., drunk: None, close: false, spilled_empty: false, sip_tick: 0, serial: 0, spilt: 0, spill_at: None, spill: [0.; 6], thrown: false, hit: vec![], gulp: None, bought: 0, idle: 0, flight: None })
            .collect()
    }
    fn drink_held(&self, actor: i32, drink: usize) -> Result<usize> {
        let d = self.drinks.get(drink).ok_or("invalid_drink")?;
        let holds = self.players.get(&actor).ok_or("not_joined")?.grab.as_ref().is_some_and(|g| g.prop == d.prop);
        if holds { Ok(d.prop) } else { Err("not_holding_drink".into()) }
    }
    /// A sip is a third of a drink. With the key held one drinks on, in gulps of half that, as fast as one swallows.
    fn drink_sip(&mut self, actor: i32, drink: usize, gulp: bool) -> Result<()> {
        self.drink_held(actor, drink)?;
        let tick = self.tick;
        let d = &mut self.drinks[drink];
        d.measure();
        if d.sips == 0 {
            return Err("drink_empty".into());
        }
        if d.sip_tick > 0 && tick.saturating_sub(d.sip_tick) < if gulp { GULP_GAP } else { SIP_GAP } {
            return Err("drink_cooldown".into());
        }
        let left = d.sips;
        d.lose(if gulp { GULP } else { SIP });
        d.sip_tick = tick.max(1);
        // (Clients take a serial that moves while the sips do not fall for a cup sold at the stall.)
        if d.sips < left {
            d.serial += 1;
            // With every third but the last a marshmallow or a berry goes down too. The last one waits at the bottom.
            if d.sips > 0 { d.eat(drink % CUP_KINDS.len()); }
        }
        // (With a cocktail in it: what that does.)
        if let Some(does) = blend_does(&self.drinks[drink].bar, 0, 0) { self.cocktail_glow(actor, does); }
        Ok(())
    }
    /// The stall's stock stays put under its floor until it is bought.
    pub(crate) fn stall_stock(&mut self) {
        for drink in 0..self.drinks.len() {
            if self.map.table_drink(drink) { continue; }
            let prop = &self.props[self.drinks[drink].prop];
            let body = &mut self.physics.bodies[prop.body];
            body.set_position(prop.home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
            body.set_body_type(RigidBodyType::Fixed, true);
        }
    }
    /// A token for a drink of one's choice: into the bag, and out of it into the hand (goods.rs). Nobody waits for the one cup.
    fn drink_buy(&mut self, actor: i32, kind: usize) -> Result<()> {
        if kind >= CUP_KINDS.len() { return Err("invalid_drink".into()); }
        self.goods_buy(actor, usize::from(BAG_DRINK) + kind)?;
        self.revision += 1;
        Ok(())
    }
    /// The holder throws what is in the cup the way they look.
    fn drink_splash(&mut self, actor: i32, drink: usize) -> Result<()> {
        let prop = self.drink_held(actor, drink)?;
        self.drinks[drink].measure();
        if self.drinks[drink].sips == 0 {
            return Err("drink_empty".into());
        }
        let p = &self.players[&actor];
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH) else {
            return Err("no_aim".into());
        };
        let way = aim(input.yaw, input.pitch);
        let from = self.physics.bodies[self.props[prop].body].translation();
        let eye = self.eye(p);
        let mut hit: Vec<i32> = self
            .players
            .iter()
            .filter(|(other, q)| {
                let to = self.physics.bodies[q.body].translation() - eye;
                **other != actor && !q.role.flying && to.length() <= SPLASH_REACH && to.length() > 0.01 && to.normalize().dot(way) >= SPLASH_HALF_ANGLE_COS
            })
            .map(|(other, _)| *other)
            .collect();
        hit.sort_unstable();
        let gulp = self.drink_mouthful(Some(prop), actor, from, way * SPLASH_PACE, self.drinks[drink].sips, 0.07);
        let d = &mut self.drinks[drink];
        d.gulp = gulp;
        d.lose(1.);
        d.spilled_empty = true;
        d.spilt += 1;
        d.spill_at = Some(spill_presentation(&self.players, self.tick));
        d.spill = [from.x, from.y, from.z, way.x, way.y, way.z];
        d.thrown = true;
        d.hit = hit;
        Ok(())
    }
    /// Remember the thrower so a spill in flight can wet nearby players other than the thrower.
    fn drink_thrown(&mut self, prop: usize, actor: i32, pace: Vector) {
        let at = self.physics.bodies[self.props[prop].body].translation();
        if let Some(d) = self.drinks.iter_mut().find(|d| d.prop == prop && d.sips > 0) {
            d.flight = Some(Flight { thrower: actor, ticks: 0, at, pace });
        }
    }
    /// After the physics step: who holds each cup, what a tipped cup has lost, and the tidying.
    fn drinks_step(&mut self) {
        let mut changed = false;
        let dt = 1. / TICK_HZ as f32;
        let mut streams = vec![];
        for i in 0..self.drinks.len() {
            let index = self.drinks[i].prop;
            let owner = self.prop_holders(index).min().unwrap_or(0);
            let prop = &self.props[index];
            let body = &self.physics.bodies[prop.body];
            let up = *body.rotation() * Vector::Y;
            let at = body.translation();
            let pace = body.linvel();
            let mut poured = None;
            let (still, turning) = (body.is_sleeping() || body.is_fixed(), body.angvel());
            let d = &mut self.drinks[i];
            d.measure();
            // At somebody's own mouth a cup does not press on the body it belongs to (it threw them two metres into the air). It
            // is solid for guests again once it is out of the way of the one who let it go.
            let near = self.players.get(&if owner != 0 { owner } else { d.owner }).map_or(f32::MAX, |p| {
                let body = self.physics.bodies[p.body].translation();
                (at.x - body.x).hypot(at.z - body.z)
            });
            let close = owner != 0 && near < CUP_CLOSE || d.close && near < CUP_CLEAR;
            if d.close != close {
                d.close = close;
                self.physics.colliders[prop.collider].set_collision_groups(if close { cup_close_groups() } else { door_groups(false) });
            }
            if d.owner != owner {
                d.owner = owner;
                changed = true;
            }

            // Landing may end throw attribution, but only the glass's current tilt and speed can spill it.
            let mut thrower = None;
            if let Some(f) = &mut d.flight {
                let expected = f.pace + self.physics.gravity * dt;
                f.ticks += 1;
                if owner != 0 || at.distance(f.at + expected * dt) > 1. || f.ticks > CUP_FLIGHT_TICKS {
                    d.flight = None;
                } else {
                    thrower = Some(f.thrower);
                    if (pace - expected).length() > CUP_LANDING_JOLT {
                        d.flight = None;
                    } else {
                        f.at = at;
                        f.pace = pace;
                    }
                }
            }
            if d.sips > 0 && cup_flung(pace) {
                let kind = i % CUP_KINDS.len();
                let (lip_height, lip_radius) = CUP_LIP[kind];
                // Lowest point on the circular lip. With the cup vertical, use the leading edge.
                let radial = (up * up.y - Vector::Y).try_normalize()
                    .or_else(|| (pace - up * pace.dot(up)).try_normalize())
                    .unwrap_or_else(|| *body.rotation() * Vector::X);
                let mouth = at + up * (lip_height - CUP_SHAPE[kind].0) + radial * lip_radius;
                // The drink's own velocity as it leaves the lip: the cup's (a thrown cup's drink flies on with it, and
                // comes down about where it does) and the pour's over the lip. Clients before 2.25 take its direction.
                let way = pace + (Vector::NEG_Y + radial * 0.3).normalize() * SPILL_POUR_SPEED;
                poured = Some((if owner != 0 { owner } else { thrower.unwrap_or(0) }, mouth, way, d.sips));
                d.lose(1.);
                d.spilled_empty = true;
                d.spilt += 1;
                d.spill_at = Some(spill_presentation(&self.players, self.tick));
                d.spill = [mouth.x, mouth.y, mouth.z, way.x, way.y, way.z];
                d.thrown = thrower.is_some();
                d.hit.clear();
                if let Some(actor) = thrower {
                    for (&other, q) in &self.players {
                        if other == actor || q.role.flying { continue; }
                        let delta = mouth - self.physics.bodies[q.body].translation();
                        if delta.x * delta.x + delta.z * delta.z < SPLASH_REACH_AROUND_CUP.powi(2) && delta.y.abs() < q.half() + 0.4 {
                            d.hit.push(other);
                        }
                    }
                    d.hit.sort_unstable();
                }
                d.flight = None;
                changed = true;
            } else if d.sips > 0 {
                // Whatever stands over the lowest point of the lip runs off, however the cup came to lean or its drink to swing.
                let kind = i % CUP_KINDS.len();
                // (In a hand, or in the air between two.)
                let steady = owner != 0 || d.flight.is_some();
                let mut push = Vector::ZERO;
                if still { d.slosh = Slosh::default(); } else { push = d.slosh.step(kind, d.amount, pace + turning.cross(up * (VESSELS[kind].level - CUP_SHAPE[kind].0)), up, owner != 0, dt); }
                let level = if steady { Vector::Y } else { d.slosh.normal() };
                let lean = up.dot(level).clamp(-1., 1.).acos();
                let mut out = POURS[kind].runs(d.amount, lean, dt);
                let slop = if steady && out <= 0. { POURS[kind].slops(d.amount, push.length()) * dt } else { 0. };
                out += slop.min(d.amount);
                if out > 0. {
                    // (A splash goes over on the side it was pushed from.)
                    let radial = if slop > 0. { -push + up * push.dot(up) } else { up * up.dot(level) - level }.try_normalize().unwrap_or_else(|| *body.rotation() * Vector::X);
                    let (lip_height, lip_radius) = CUP_LIP[kind];
                    let from = at + up * (lip_height - CUP_SHAPE[kind].0) + radial * lip_radius;
                    let over = (POURS[kind].flow(d.amount, lean) * POUR_QUICKEST).sqrt();
                    let way = pace + if slop > 0. { up * 0.9 + radial * 0.7 } else { (Vector::NEG_Y + radial * 0.9).normalize() * SPILL_POUR_SPEED * (0.25 + 0.75 * over) };
                    let at_stream = streams.len();
                    streams.push(Stream { cup: i, holder: owner, from, way, out, topping: None });
                    let left = d.sips;
                    let topping = d.sweep(kind, out, up.y);
                    d.lose(out);
                    d.spilled_empty = d.sips == 0;
                    changed |= d.sips != left;
                    streams[at_stream].topping = topping;
                }
            }
            // (When it goes back, and how: tidy.rs.)
            d.idle = if owner != 0 { 0 } else { d.idle + 1 };
            if let Some((holder, from, way, sips)) = poured {
                self.drinks[i].gulp = self.drink_mouthful(Some(index), holder, from, way, sips, 0.12);
            }
        }
        for stream in streams {
            changed |= self.stream_lands(&stream);
        }
        if changed {
            self.revision += 1;
        }
    }
    /// A cup back where it is kept, full: on its table, or the stall's into stock (fixed there, and out of sight).
    fn cup_back(&mut self, drink: usize) {
        let prop = &self.props[self.drinks[drink].prop];
        let body = &mut self.physics.bodies[prop.body];
        body.set_position(prop.home, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        if !self.map.table_drink(drink) {
            body.set_body_type(RigidBodyType::Fixed, true);
        }
        let d = &mut self.drinks[drink];
        d.fill();
        self.revision += 1;
    }
}

#[cfg(test)]
mod drinks_regression {
    use super::*;

    #[test]
    fn presentation_follows_recent_stalls_and_recovers() {
        let mut cadence = SpillCadence::default();
        assert_eq!(cadence.lead(10), SPILL_LEAD);
        for tick in [11, 12, 15, 16] {
            cadence.observe(tick);
            assert_eq!(cadence.lead(tick), SPILL_LEAD);
        }
        assert_eq!(cadence.lead(24), SPILL_STALL_LEAD);
        cadence.observe(34); // a 360 ms pause
        assert_eq!(cadence.lead(34), SPILL_STALL_LEAD);
        cadence.observe(40);
        assert_eq!(cadence.lead(40), SPILL_STALL_LEAD);
        for tick in 41..=234 { cadence.observe(tick); }
        assert_eq!(cadence.lead(234), SPILL_LEAD + 10);
        for tick in 235..=240 { cadence.observe(tick); }
        assert_eq!(cadence.lead(240), SPILL_LEAD);
        assert_eq!(cadence.lead(1000), SPILL_LEAD);
        cadence.observe(1000);
        assert_eq!(cadence.lead(1000), SPILL_LEAD);
    }

    #[test]
    fn shorter_repeated_stalls_keep_the_reserve_when_the_peak_expires() {
        let mut cadence = SpillCadence::default();
        let mut previous = 0;
        for (start, end) in [(81, 102), (134, 154), (211, 230), (262, 281)] {
            for tick in previous..=start { cadence.observe(tick); }
            cadence.observe(end);
            previous = end + 1;
        }
        for tick in previous..=334 { cadence.observe(tick); }
        assert_eq!(cadence.lead(334), SPILL_STALL_LEAD);
        assert_eq!(cadence.recent.len(), 1);
    }

    #[test]
    fn spill_delivery_uses_fresh_ping_only_after_input() {
        let (mut r, _) = room(2);
        look(&mut r, 1, 1, Vector::ZERO);
        let now = r.tick;
        r.ping_report(2, 281, None).unwrap();
        assert_eq!(spill_presentation(&r.players, now), now + SPILL_LEAD);
        look(&mut r, 2, 1, Vector::ZERO);
        // 140.5 ms of travel rounds up to eight ticks, plus three for delivery.
        assert_eq!(spill_presentation(&r.players, now), now + 11);
        assert_eq!(spill_presentation(&r.players, now + crate::ticks(2.)), now + crate::ticks(2.) + SPILL_LEAD);
        let stale = now + SPILL_PING_FRESH;
        for tick in now + 1..stale {
            for p in r.players.values_mut() { p.spill_cadence.observe(tick); }
        }
        assert_eq!(spill_presentation(&r.players, stale - 1), stale - 1 + 11);
        assert_eq!(spill_presentation(&r.players, stale), stale + SPILL_LEAD);
    }

    #[test]
    fn spill_delivery_and_stalls_are_bounded_per_guest() {
        let (mut r, _) = room(2);
        let now = r.tick;
        for actor in 1..=2 { look(&mut r, actor, 1, Vector::ZERO); }
        assert_eq!(spill_presentation(&r.players, now), now + SPILL_LEAD);
        r.ping_report(1, 120, None).unwrap();
        assert_eq!(spill_presentation(&r.players, now), now + SPILL_LEAD);
        r.ping_report(2, 9999, None).unwrap();
        assert_eq!(spill_presentation(&r.players, now), now + crate::ticks(0.36));
        let short = now + crate::ticks(0.12);
        r.players.get_mut(&1).unwrap().spill_cadence.observe(short);
        for t in now + 1..=short { r.players.get_mut(&2).unwrap().spill_cadence.observe(t); }
        assert_eq!(spill_presentation(&r.players, short), short + crate::ticks(0.36));
        r.players.get_mut(&2).unwrap().spill_cadence.last = Some(now);
        r.players.get_mut(&2).unwrap().spill_cadence.observe(short);
        assert_eq!(spill_presentation(&r.players, short), short + crate::ticks(0.56));
        let after = short + crate::ticks(0.36);
        for p in r.players.values_mut() { p.spill_cadence.observe(after); }
        assert_eq!(spill_presentation(&r.players, after), after + SPILL_MAX_LEAD);
        r.players.get_mut(&1).unwrap().removed = true;
        assert_eq!(spill_presentation(&r.players, after), after + SPILL_LEAD);
        r.leave(1).unwrap();
        assert_eq!(spill_presentation(&r.players, after), after + SPILL_LEAD);
    }

    #[test]
    fn reliable_repeats_keep_the_original_spill_deadline() {
        let (mut r, first) = room(2);
        let mut seq = 0;
        look(&mut r, 2, 1, Vector::ZERO);
        take(&mut r, 1, &mut seq, first);
        assert!(r.snapshot()["drinks"][0].get("spill_at").is_none());
        r.action(1, Action::DrinkSplash { drink: 0 }).unwrap();
        let due = r.tick + SPILL_STALL_LEAD;
        assert_eq!(r.snapshot()["drinks"][0]["spill_at"], due);
        for _ in 0..30 { r.step(); }
        assert_eq!(r.snapshot()["drinks"][0]["spill_at"], due);
        r.leave(2).unwrap();
        assert_eq!(spill_presentation(&r.players, r.tick), r.tick + SPILL_LEAD);
    }
    /// A room with player 1 standing by the first table, looking at its first cup.
    fn room(guests: i32) -> (Room, usize) {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        let cup = map["drinks"][0].clone();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([cup[0].as_f64().unwrap() + 0.9 + i as f64 * 0.7, 0.55, cup[2].as_f64().unwrap() + 0.9]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let first = map.first_cup;
        let mut r = Room::new("drinks".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        (r, first)
    }
    fn look(r: &mut Room, actor: i32, seq: u32, at: Vector) {
        let p = &r.players[&actor];
        let to = at - r.eye(p);
        let (yaw, pitch) = (to.x.atan2(to.z).to_degrees(), (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees());
        r.input(actor, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
    }
    fn take(r: &mut Room, actor: i32, seq: &mut u32, prop: usize) {
        let at = r.physics.bodies[r.props[prop].body].translation();
        *seq += 1;
        look(r, actor, *seq, at);
        r.step();
        r.action(actor, Action::PropGrab { prop, point: None }).unwrap_or_else(|e| panic!("taking the cup: {e}"));
        for _ in 0..crate::ticks(1.) {
            *seq += 1;
            look(r, actor, *seq, at + Vector::Y * 0.5);
            r.step();
        }
    }
    /// A room with its guests standing at a place of the map's own (x, z), on the open ground.
    fn outdoors(guests: i32, at: [f64; 2]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([at[0] - i as f64 * 0.8, 0.6, at[1]]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut r = Room::new("outdoors".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    #[test]
    fn every_market_serving_position_can_be_used() {
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.unwrap();
        assert_eq!(stall.serve.len(), CUP_KINDS.len());
        for (kind, spot) in stall.serve.iter().enumerate() {
            let mut room = outdoors(1, [stall.counter[0] as f64, spot[2] as f64]);
            let drink = room.map.drinks.len() + kind;
            room.serve_cup(1, kind);
            for _ in 0..crate::ticks(1.5) {
                room.step();
            }
            let cup = room.drinks[drink].prop;
            let at = room.physics.bodies[room.props[cup].body].translation();
            assert!(at.distance(room.map.point(*spot)) < 0.2, "wrong serving position for {} at {at:?}", CUP_KINDS[kind]);
            let mut seq = 0;
            take(&mut room, 1, &mut seq, cup);
            room.action(1, Action::DrinkSip { drink, gulp: false }).unwrap();
            assert_eq!(room.drinks[drink].sips, 2);
        }
    }
    /// RED's rule, for drinks as for everything else since the one bag: nobody is refused because others have one.
    #[test]
    fn a_token_buys_a_drink_and_nobody_waits_for_the_one_cup() {
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.clone().expect("the map has a stall");
        let mut r = outdoors(2, [stall.counter[0] as f64, stall.counter[2] as f64]);
        let tables = r.map.drinks.len();
        // In stock: under the floor, fixed, and nobody's.
        for d in &r.drinks[tables..tables + 6 + 12] {
            let body = &r.physics.bodies[r.props[d.prop].body];
            assert!(body.body_type() == RigidBodyType::Fixed && body.translation().y < r.map.point(stall.counter).y - 1.5, "stock is out of sight");
        }
        assert_eq!(r.snapshot()["players"][0]["tokens"], 3);
        assert_eq!(r.action(1, Action::DrinkBuy { kind: 6 }).unwrap_err(), "invalid_drink");
        // Looking away from the counter there is room for a cup before the eyes: it comes into the hand.
        let mut seq = 0;
        let away = r.map.point([stall.counter[0] - 0.65, 1., stall.counter[2]]);
        r.physics.bodies[r.players[&1].body].set_translation(away, true);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        let ahead = |r: &Room| r.eye(&r.players[&1]) + Vector::new(-1., 1., 0.); // (over the other guest's head)
        let to = ahead(&r);
        look(&mut r, 1, seq + 1, to); seq += 1;
        r.action(1, Action::DrinkBuy { kind: 3 }).unwrap();
        let cup = r.festive.gift.handed.back().expect("which cup it is").1;
        let drink = r.drinks.iter().position(|d| d.prop == cup).unwrap();
        assert!(drink % 6 == 3 && !r.map.table_drink(drink) && r.physics.bodies[r.props[cup].body].is_dynamic());
        let s = r.snapshot();
        assert_eq!((s["players"][0]["tokens"].as_u64(), s["players"][1]["tokens"].as_u64()), (Some(2), Some(3)));
        assert_eq!((s["drinks"][drink]["bought"].as_i64(), s["drinks"][drink]["sips"].as_u64()), (Some(1), Some(3)));
        // It is a cup like any other: taken with the grab and drunk from.
        take(&mut r, 1, &mut seq, cup);
        r.action(1, Action::DrinkSip { drink, gulp: false }).unwrap();
        // The same kind is sold to the next one at the same moment, and with nothing before the eyes it waits in the bag.
        r.players.get_mut(&2).unwrap().input = None;
        r.action(2, Action::DrinkBuy { kind: 3 }).unwrap();
        r.action(2, Action::DrinkBuy { kind: 3 }).unwrap();
        assert_eq!((r.has(2, BAG_DRINK + 3), r.tokens(2)), (2, 1));
        r.action(2, Action::DrinkBuy { kind: 1 }).unwrap();
        assert_eq!(r.action(2, Action::DrinkBuy { kind: 4 }).unwrap_err(), "no_tokens");
        // Let alone, a cup that was taken out is back in stock within a couple of minutes, fixed again.
        r.action(1, Action::PropRelease).unwrap();
        for _ in 0..(CUP_TIDY_TICKS + 30) { r.step(); }
        assert!(r.physics.bodies[r.props[cup].body].is_fixed(), "back in stock");
        assert!(r.goods.out.is_empty());
        // Too far from the counter, nothing is sold.
        let far = r.physics.bodies[r.players[&1].body].translation() + Vector::new(-8., 0., 0.);
        r.physics.bodies[r.players[&1].body].set_translation(far, true);
        assert_eq!(r.action(1, Action::DrinkBuy { kind: 5 }).unwrap_err(), "out_of_reach");
    }
    #[test]
    fn one_sits_on_the_benches_and_the_logs() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        assert!(map.seats.len() > crate::MAP_SEATS, "seats out of doors follow the chairs");
        let bench = map.seats[crate::MAP_SEATS].position;
        let mut r = outdoors(2, [bench[0] as f64, bench[2] as f64 - 1.2]);
        let seat = crate::MAP_SEATS;
        assert_eq!(r.action(1, Action::Sit { seat: map.seats.len() }).unwrap_err(), "invalid_seat");
        r.action(1, Action::Sit { seat }).unwrap();
        assert_eq!(r.action(2, Action::Sit { seat }).unwrap_err(), "seat_occupied");
        r.action(2, Action::Sit { seat: seat + 1 }).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!((s["players"][0]["seat"].as_u64(), s["seats"][seat].as_i64(), s["seats"][seat + 1].as_i64(), s["seats"].as_array().unwrap().len()), (Some(seat as u64), Some(1), Some(2), map.seats.len()));
        let sat = r.physics.bodies[r.players[&1].body].translation();
        assert!((sat - r.map.point(bench)).length() < 1.5, "sat at the bench: {sat:?}");
        // Both get up onto the ground: from neither place does one find oneself standing on the bench.
        for actor in [1, 2] {
            r.action(actor, Action::Stand).unwrap();
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let p = &r.players[&actor];
            let stood = r.physics.bodies[p.body].translation();
            assert!(p.seat.is_none() && r.seats[seat + actor as usize - 1] == 0 && p.grounded && (stood.y - 0.85 - r.map.point([0., -0.31, 0.]).y).abs() < 0.1, "guest {actor} stood up on the ground: {stood:?}");
        }
        // And from every seat out of doors, whoever sits there alone.
        for seat in crate::MAP_SEATS..map.seats.len() {
            let at = map.seats[seat].position;
            let mut r = outdoors(1, [at[0] as f64 + 0.9, at[2] as f64 + 0.9]);
            r.action(1, Action::Sit { seat }).unwrap_or_else(|e| panic!("seat {seat}: {e}"));
            r.step();
            r.action(1, Action::Stand).unwrap_or_else(|e| panic!("standing up from seat {seat}: {e}"));
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let stood = r.physics.bodies[r.players[&1].body].translation();
            // (2.30: the hall's third chairs follow the seats out of doors; one gets up on the hall's floor there.)
            // (2.34.46: and the logs round the courtyard's fire stand on its paving, at the same height.)
            // (And in the bar one gets up on its floor, which is the hall's height.)
            let floor = if (at[1] == 0. && at[0].abs() < 7.5 && at[2].abs() < 7.5) || at[1] == -0.04 || seat >= SEATS_BEFORE_BAR { 0. } else { -0.31 };
            assert!((stood.y - 0.85 - r.map.point([0., floor, 0.]).y).abs() < 0.1, "from seat {seat} one stood up at {stood:?}");
        }
    }
    #[test]
    fn the_pond_is_ice_and_the_snow_is_not() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let sheet = &map.ice[0];
        let n = sheet.outline.len() as f32;
        let middle = [sheet.outline.iter().map(|p| p[0]).sum::<f32>() / n, sheet.outline.iter().map(|p| p[1]).sum::<f32>() / n];
        // Walk a second and a half east, let go, and see how far the body goes on.
        let glide = |at: [f32; 2]| {
            let mut r = outdoors(1, [at[0] as f64, at[1] as f64]);
            let mut seq = 0;
            for _ in 0..crate::ticks(1.5) {
                seq += 1;
                r.input(1, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
                r.step();
            }
            let let_go = r.physics.bodies[r.players[&1].body].translation();
            let pace = r.physics.bodies[r.players[&1].body].linvel().x;
            for _ in 0..crate::ticks(5.) {
                seq += 1;
                r.input(1, Input { seq, yaw: 90., ..Default::default() }).unwrap();
                r.step();
            }
            (pace, r.physics.bodies[r.players[&1].body].translation().x - let_go.x, r.envelope_trips)
        };
        let (pace, on_ice, trips) = glide([middle[0] - 3., middle[1]]);
        assert!(pace > 1.2 && pace < 2.01 && on_ice > 1.5 && on_ice < 3.5 && trips == [0; 2], "on the pond: let go at {pace} m/s, glided {on_ice} m, trips {trips:?}");
        let (pace, on_snow, _) = glide([middle[0] - 3., middle[1] + 12.]);
        // (The stock walk takes a third of a metre to stop anywhere.)
        assert!(pace > 1.95 && on_snow < 0.45 && on_ice > 4. * on_snow, "on the snow: let go at {pace} m/s, went on {on_snow} m (on the ice {on_ice} m)");
        // A crate on the ice rubs on next to nothing.
        let r = outdoors(1, [middle[0] as f64, middle[1] as f64]);
        assert!(r.map.icy(r.map.point([middle[0], 0., middle[1]]).x, r.map.point([0., -0.31, 0.]).y + 0.02, r.map.point([0., 0., middle[1]]).z) && !r.map.icy(r.map.point([middle[0], 0., 0.]).x, r.map.point([0., 2.0, 0.]).y, r.map.point([0., 0., middle[1]]).z), "ice is at the ground, not above it");
    }
    #[test]
    fn the_cups_are_things_of_the_world() {
        let (r, first) = room(1);
        assert_eq!(r.map.first_lump, first + 36, "thirty cups on the tables and six in the stall after the authored props (and the snow after them)");
        let defs = r.prop_defs();
        assert_eq!(defs[first]["kind"], "drink_cocoa");
        assert_eq!(defs[first + 4]["kind"], "drink_sparkling");
        let s = r.snapshot();
        // (And the host's twelve gift cups after them: festive_gifts.rs; and the third chairs' six.)
        assert_eq!(s["drinks"].as_array().unwrap().len(), 36 + 12 + 6);
        assert_eq!(s["drinks"][0]["prop"], first);
        assert_eq!(s["drinks"][0]["sips"], 3);
        // They stand on their tables, upright and at rest.
        for d in &r.drinks {
            let body = &r.physics.bodies[r.props[d.prop].body];
            assert!((*body.rotation() * Vector::Y).y > 0.99 && body.translation().distance(r.props[d.prop].home.translation) < 0.03, "cup {} has not stayed on its table", d.prop);
        }
    }
    #[test]
    fn a_cup_is_drunk_from_only_in_the_hand() {
        let (mut r, first) = room(2);
        let mut seq = 0;
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap_err(), "not_holding_drink");
        assert_eq!(r.action(1, Action::DrinkSip { drink: 54, gulp: false }).unwrap_err(), "invalid_drink");
        take(&mut r, 1, &mut seq, first);
        assert_eq!(r.snapshot()["drinks"][0]["owner"], 1);
        assert_eq!(r.action(2, Action::DrinkSip { drink: 0, gulp: false }).unwrap_err(), "not_holding_drink");
        r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap();
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap_err(), "drink_cooldown");
        r.tick += crate::ticks(2.);
        r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap();
        r.tick += crate::ticks(2.);
        r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap();
        r.tick += crate::ticks(2.);
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap_err(), "drink_empty");
        assert_eq!(r.snapshot()["drinks"][0]["sips"], 0);
        assert_eq!(r.snapshot()["drinks"][0]["serial"], 3);
        assert_eq!(r.snapshot()["drinks"][0]["spilled_empty"], false);
    }
    #[test]
    fn a_drink_thrown_wets_whoever_stands_in_the_way() {
        let (mut r, first) = room(3);
        let mut seq = 0;
        take(&mut r, 1, &mut seq, first);
        // Look at guest 2 and throw; guest 3 stands behind the thrower's shoulder.
        let two = r.physics.bodies[r.players[&2].body].translation();
        seq += 1;
        look(&mut r, 1, seq, two);
        r.step();
        r.action(1, Action::DrinkSplash { drink: 0 }).unwrap();
        let s = r.snapshot();
        let d = &s["drinks"][0];
        assert_eq!(d["sips"], 0);
        assert_eq!(d["spilt"], 1);
        assert_eq!(d["thrown"], true);
        assert_eq!(d["spilled_empty"], true);
        assert_eq!(d["hit"], json!([2]), "the one looked at, and nobody else");
        assert_eq!(r.action(1, Action::DrinkSplash { drink: 0 }).unwrap_err(), "drink_empty");
        assert_eq!(r.action(2, Action::DrinkSplash { drink: 1 }).unwrap_err(), "not_holding_drink");
    }
    #[test]
    fn a_fast_throw_spills_at_launch_and_a_slow_catch_keeps_its_drink() {
        // Out of doors on the open snow: guest 1 with three of the tables' cups at their feet, guest 2 four
        // metres to the west.
        let mut r = outdoors(2, [-30., -30.]);
        let me = r.physics.bodies[r.players[&1].body].translation();
        r.warp(2, me + Vector::new(-4., 0., 0.), None);
        let ground = r.map.point([0., -0.31, 0.]).y;
        for k in 0..3 {
            let body = r.props[r.drinks[k].prop].body;
            let b = &mut r.physics.bodies[body];
            b.set_position(Pose::from_translation(Vector::new(me.x - 1.0, ground + 0.15, me.z - 0.5 + k as f32 * 0.5)), true);
            b.set_linvel(Vector::ZERO, true);
        }
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let mut seq = 0;
        let aim_at = |r: &mut Room, seq: &mut u32, at: Vector| {
            *seq += 1;
            look(r, 1, *seq, at);
            r.step();
        };
        // A half-strength throw is over 7 m/s. The bystander at the release point gets splashed immediately.
        let cup = r.drinks[0].prop;
        take(&mut r, 1, &mut seq, cup);
        let two = r.physics.bodies[r.players[&2].body].translation();
        for _ in 0..30 {
            aim_at(&mut r, &mut seq, two);
        }
        let launch = r.physics.bodies[r.props[cup].body].translation();
        r.warp(2, launch + Vector::Z * 0.7, None);
        r.action(1, Action::PropThrow { strength: 0.5, aim: None }).unwrap();
        r.step();
        let d = r.snapshot()["drinks"][0].clone();
        let at = Vector::new(d["spill"][0].as_f64().unwrap() as f32, d["spill"][1].as_f64().unwrap() as f32, d["spill"][2].as_f64().unwrap() as f32);
        assert!(d["sips"] == 0 && d["spilt"] == 1 && d["thrown"] == true && d["hit"] == json!([2]), "it splashed on guest 2: {d}");
        // It leaves the lip at launch with the cup's velocity: it flies on with the cup, out along the throw (2.25; before, it
        // was sent straight down from the hand and splashed at the thrower's feet).
        let way = Vector::new(d["spill"][3].as_f64().unwrap() as f32, d["spill"][4].as_f64().unwrap() as f32, d["spill"][5].as_f64().unwrap() as f32);
        let pace = r.physics.bodies[r.props[cup].body].linvel();
        assert!(at.distance(launch) < 0.5, "spilt from the lip on the first step: {d}");
        assert!(way.length() > 7. && (way - pace).length() < SPILL_POUR_SPEED + 0.5 && Vector::new(way.x, 0., way.z).normalize().dot(Vector::new(two.x - launch.x, 0., two.z - launch.z).normalize()) > 0.8, "the drink flies on with the cup toward guest 2: {way:?} against the cup's {pace:?}: {d}");
        r.warp(2, two, None);
        // Tossed and caught again before it comes down, it keeps its drink.
        for _ in 0..THROW_EVERY {
            r.step();
        }
        let cup = r.drinks[1].prop;
        take(&mut r, 1, &mut seq, cup);
        r.action(1, Action::PropThrow { strength: 0., aim: None }).unwrap();
        let cup = r.physics.bodies[r.props[r.drinks[1].prop].body].translation();
        aim_at(&mut r, &mut seq, cup);
        r.action(1, Action::PropGrab { prop: r.drinks[1].prop, point: None }).expect("caught");
        for _ in 0..crate::ticks(2.) {
            seq += 1;
            look(&mut r, 1, seq, me + Vector::new(-1.5, 0.6, 0.));
            r.step();
        }
        assert!(r.drinks[1].sips == 3 && r.drinks[1].spilt == 0, "caught, it is full: {} sips, spilt {}", r.drinks[1].sips, r.drinks[1].spilt);
        r.action(1, Action::PropRelease).unwrap();
        // An empty cup thrown is a cup thrown.
        for _ in 0..THROW_EVERY {
            r.step();
        }
        r.drinks[2].sips = 0;
        let cup = r.drinks[2].prop;
        take(&mut r, 1, &mut seq, cup);
        for _ in 0..30 {
            aim_at(&mut r, &mut seq, two);
        }
        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        assert_eq!(r.drinks[2].spilt, 0, "nothing in it, nothing splashes");
        // The old splash out of a held cup is still taken from clients that send it.
        assert_eq!(r.action(1, Action::DrinkSplash { drink: 2 }).unwrap_err(), "not_holding_drink");
    }
    #[test]
    fn a_cup_fetched_out_of_the_air_is_not_spilt_by_it() {
        // A full cup in the air that the server sets down somewhere close to where it was going (bought again over
        // the counter it was tossed at; put back on its table by the host's reset as it came down by it) has not come
        // down: it stays full. (The stop used to be taken for the landing and the drink splashed out.)
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.clone().expect("the map has a stall");
        let mut r = outdoors(2, [stall.counter[0] as f64, stall.counter[2] as f64]);
        let tables = r.map.drinks.len();
        let gone = |r: &Room, f: &Flight, prop: usize| {
            let now = r.physics.bodies[r.props[prop].body].translation();
            now.distance(f.at + (f.pace + r.physics.gravity / TICK_HZ as f32) / TICK_HZ as f32)
        };
        // Served, taken, held over the counter and tossed at it; it is served to guest 2 the tick after.
        r.serve_cup(1, 3);
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        let (drink, mut seq) = (tables + 3, 0);
        let cup = r.drinks[drink].prop;
        take(&mut r, 1, &mut seq, cup);
        // The first guest stands directly over stall.counter. Looking at the
        // point underfoot can release into their capsule or the countertop as
        // snow changes their footing. Aim above the actual serving position.
        let over_counter = r.map.point(stall.serve[3]) + Vector::Y * 0.45;
        for _ in 0..crate::ticks(20. / 30.) {
            seq += 1;
            look(&mut r, 1, seq, over_counter);
            r.step();
        }
        assert_eq!(r.drinks[drink].sips, CUP_SIPS, "still full before the toss");
        r.action(1, Action::PropThrow { strength: 0., aim: None }).unwrap();
        r.step();
        let f = r.drinks[drink].flight.clone().expect("tossed full, it is in the air");
        r.serve_cup(2, 3);
        let off = gone(&r, &f, cup);
        assert!(off < 1., "set up: fetched {off:.2} m from where it was going (it must be close enough to be taken for a landing)");
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let d = &r.drinks[drink];
        assert!(d.sips == CUP_SIPS && d.spilt == 0, "bought out of the air: {} sips, spilt {}", d.sips, d.spilt);
        // A table's cup coming down by its own place when the host puts the props back.
        let cup = r.drinks[0].prop;
        let home = r.props[cup].home.translation;
        let at = home + Vector::new(0.3, 0.4, 0.);
        let b = r.props[cup].body;
        r.physics.bodies[b].set_position(Pose::from_translation(at), true);
        r.physics.bodies[b].set_linvel(Vector::new(-2., -1., 0.), true);
        let f = Flight { thrower: 1, ticks: 1, at, pace: Vector::new(-2., -1., 0.) };
        r.drinks[0].flight = Some(f.clone());
        r.props_reset();
        let off = gone(&r, &f, cup);
        assert!(off < 1., "set up: put back {off:.2} m from where it was going");
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let d = &r.drinks[0];
        assert!(d.sips == CUP_SIPS && d.spilt == 0, "put back out of the air: {} sips, spilt {}", d.sips, d.spilt);
    }
    /// (Until 2.37 a cup lost everything in one tick at 66 degrees, as the stock cocktail does, and nothing before that.)
    #[test]
    fn a_leaning_cup_pours_what_stands_over_its_lip_and_a_flung_one_loses_it_all() {
        assert!(!cup_flung(Vector::Y * 7.) && cup_flung(Vector::new(5., 0., 5.)) && cup_flung(Vector::NEG_Y * 7.01));
        let (mut r, first) = room(1);
        let mut seq = 0;
        take(&mut r, 1, &mut seq, first);
        let body = r.props[first].body;
        let at = r.physics.bodies[body].translation();
        // Held leaning by the test, the world only looks: what leaves it, from where, and what stays.
        let mut lean = |r: &mut Room, degrees: f32, seconds: f64| {
            for _ in 0..crate::ticks(seconds) {
                r.physics.bodies[body].set_position(Pose::from_parts(at, Rotation::from_rotation_z(degrees.to_radians())), true);
                r.physics.bodies[body].set_linvel(Vector::ZERO, true);
                r.physics.bodies[body].set_angvel(Vector::ZERO, true);
                r.drinks_step();
            }
            r.drinks[0].amount
        };
        assert_eq!(lean(&mut r, 6., 1.), 1., "six degrees do not reach the lip of a full mug");
        let half = lean(&mut r, 45., 2.);
        assert!(half > 0.4 && half < 0.7, "at 45 degrees part of it stays: {half}");
        assert_eq!((r.drinks[0].sips, r.drinks[0].spilt, r.drinks[0].spilled_empty), (2, 0, false));
        assert_eq!(lean(&mut r, 0., 1.), half, "righted, not a drop more");
        assert!((r.cup_rows()[0][1].as_u64().unwrap() as f32 / 1000. - half).abs() < 0.004, "and everybody is told how much");
        assert_eq!((lean(&mut r, 100., 2.5), r.drinks[0].sips, r.drinks[0].spilled_empty), (0., 0, true));
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0, gulp: false }).unwrap_err(), "drink_empty");
        r.props_reset();
        assert_eq!((r.drinks[0].amount, r.snapshot()["drinks"][0]["spilled_empty"].as_bool(), r.cup_rows().len()), (1., Some(false), 0));
    }
    /// What it costs to go about with a full cup: a walk nothing at all, whatever the vessel; a run a few drops; and how far the
    /// surface leans meanwhile (RED_CUP_TABLE prints it for every kind).
    #[test]
    fn a_full_cup_is_carried_at_a_walk_without_losing_a_drop() {
        for kind in 0..6usize {
            let mut said = String::new();
            for (what, sprint, jump) in [("walk", false, false), ("run", true, false), ("jump", false, true)] {
                let mut r = outdoors(1, [-30., -30.]);
                let me = r.physics.bodies[r.players[&1].body].translation();
                let prop = r.drinks[kind].prop;
                let body = r.props[prop].body;
                r.physics.bodies[body].set_position(Pose::from_translation(me + Vector::new(0., 0.1, 1.1)), true);
                r.physics.bodies[body].set_linvel(Vector::ZERO, true);
                let mut seq = 0;
                r.step();
                take(&mut r, 1, &mut seq, prop);
                r.drinks[kind].fill();
                let (mut most, mut tipped, mut fastest) = (0f32, 0f32, 0f32);
                // Off, on, stop short, back again: twice.
                for step in 0..crate::ticks(9.) {
                    let t = step as f32 / TICK_HZ as f32;
                    let leg = (t / 1.5) as i32;
                    let go = !jump && t % 1.5 < 1.0;
                    seq += 1;
                    r.input(1, Input { seq, direction: if go { [0., if leg % 2 == 0 { 1. } else { -1. }] } else { [0., 0.] }, yaw: 0., pitch: 10., sprint, jump: jump && step % crate::ticks(1.5) as u64 == 10, ..Default::default() }).unwrap();
                    r.step();
                    let b = &r.physics.bodies[body];
                    assert!(r.players[&1].grab.is_some(), "kind {kind} {what}: dropped");
                    fastest = fastest.max(b.linvel().length());
                    tipped = tipped.max((*b.rotation() * Vector::Y).y.clamp(-1., 1.).acos().to_degrees());
                    let up = *b.rotation() * Vector::Y;
                    most = most.max(up.dot(r.drinks[kind].slosh.normal()).clamp(-1., 1.).acos().to_degrees());
                }
                let lost = 1. - r.drinks[kind].amount;
                said += &format!("  {what}: {fastest:.1} m/s, cup {tipped:.1} deg, surface against it {most:.1} deg, lost {:.1} %;", lost * 100.);
                match what {
                    "walk" => assert_eq!(lost, 0., "kind {kind} at a walk:{said}"),
                    _ => assert!(lost < 0.12, "kind {kind}:{said}"),
                }
            }
            eprintln!("CARRY kind {kind}:{said}");
        }
    }
    /// Whipped to the mouth and held there, whatever the vessel, a cup leaves its holder standing; and let go there it falls and is a cup.
    #[test]
    fn a_cup_at_ones_own_mouth_moves_nobody() {
        for kind in 0..6usize {
            let mut r = outdoors(1, [-30., -30.]);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let prop = r.drinks[kind].prop;
            let body = r.props[prop].body;
            r.physics.bodies[body].set_position(Pose::from_translation(me + Vector::new(0., 0.1, 1.1)), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            let mut seq = 0;
            r.step();
            take(&mut r, 1, &mut seq, prop);
            let stood = r.physics.bodies[r.players[&1].body].translation();
            let (mut moved, mut nearest) = (0f32, f32::MAX);
            for step in 0..crate::ticks(3.) {
                let eye = r.eye(&r.players[&1]);
                // Far too near and far too fast: right into the body.
                let pull = if step < 5 { eye + Vector::Z * 0.6 } else { eye + Vector::new(0., -0.25, 0.12) };
                seq += 1;
                r.input(1, Input { seq, yaw: 0., pitch: -30., pull: Some(pull.to_array()), turn: Some(Rotation::from_rotation_x(-1.1).to_array()), ..Default::default() }).unwrap();
                r.step();
                let at = r.physics.bodies[r.players[&1].body].translation();
                moved = moved.max(at.distance(stood));
                let cup = r.physics.bodies[body].translation();
                nearest = nearest.min((cup.x - at.x).hypot(cup.z - at.z));
            }
            eprintln!("MOUTHED kind {kind}: the cup came to {nearest:.2} m of the middle, its holder moved {moved:.3} m");
            assert!(nearest < 0.25, "kind {kind}: set up: it came as near as {nearest}");
            assert!(moved < 0.05, "kind {kind}: its holder was moved {moved} m");
            r.action(1, Action::PropRelease).unwrap();
            for _ in 0..crate::ticks(2.) { r.step(); }
            let at = r.physics.bodies[r.players[&1].body].translation();
            assert!((at.y - stood.y).abs() < 0.08, "kind {kind}: let go, it lifted its holder by {}", at.y - stood.y);
        }
    }
    #[test]
    fn poured_into_another_cup_it_fills_it_and_mixes() {
        let (mut r, _) = room(1);
        let (from, to) = (0usize, 2usize);
        let set = |r: &mut Room, d: usize, at: Vector, degrees: f32| {
            let body = r.props[r.drinks[d].prop].body;
            r.physics.bodies[body].set_position(Pose::from_parts(at, Rotation::from_rotation_z(degrees.to_radians())), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            r.physics.bodies[body].set_angvel(Vector::ZERO, true);
        };
        let place = r.map.point([0., 1.2, -5.]);
        r.drinks[to].lose(0.8);
        // The lip of the leaning cup over the other one's mouth.
        let up = Rotation::from_rotation_z(80f32.to_radians()) * Vector::Y;
        let radial = (up * up.y - Vector::Y).normalize();
        let lip = place + Vector::Y * 0.22;
        for _ in 0..crate::ticks(1.) {
            set(&mut r, to, place, 0.);
            set(&mut r, from, lip - up * (CUP_LIP[0].0 - CUP_SHAPE[0].0) - radial * (CUP_LIP[0].1 - 0.03), 80.);
            r.drinks_step();
        }
        let (gone, came) = ((1. - r.drinks[from].amount) * POURS[0].full, (r.drinks[to].amount - 0.2) * POURS[2].full);
        eprintln!("POUR over: {:.0} ml left the one, {:.0} ml came into the other", gone * 1e6, came * 1e6);
        assert!(gone > 0. && came > gone * 0.9 && came < gone * 1.001, "{gone} left, {came} came");
        let mix = r.drinks[to].mix.expect("two kinds in one cup");
        assert!(mix[0] > 0.3 && mix[2] > 0.1 && (mix.iter().sum::<f32>() - 1.).abs() < 1e-3, "{mix:?}");
        // (Its row says the mixture; a marshmallow has come over with the cocoa, and the row says that too.)
        let rows = r.cup_rows();
        let row = rows.iter().find(|row| row[0] == to).expect("told");
        assert_eq!(row[2].as_array().map(Vec::len), Some(6), "{row}");
        assert!(row[4].as_array().is_some_and(|came| !came.is_empty() && came.iter().all(|t| t[0] == 0)), "{row}");
    }

    #[test]
    fn an_upright_slow_throw_does_not_spill_on_a_jolt_or_a_timeout() {
        let (mut r, first) = room(1);
        for ticks in [0, CUP_FLIGHT_TICKS] {
            let body = r.props[first].body;
            let at = r.physics.bodies[body].translation();
            r.physics.bodies[body].set_position(Pose::from_translation(at), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            r.drinks[0].flight = Some(Flight { thrower: 1, ticks, at, pace: Vector::X * 5. });
            r.drinks_step();
            let d = &r.drinks[0];
            assert_eq!((d.sips, d.spilt, d.spilled_empty), (3, 0, false));
            assert!(d.flight.is_none());
        }
    }
    #[test]
    fn a_cup_is_carried_by_its_rim_without_flying_off() {
        // As the game's grabber does it: held by the point the crosshair met (the rim, off the
        // centre of a body of 300 g) and pulled to a point that swings about in front of the eye.
        let (mut r, first) = room(1);
        let mut seq = 0;
        let body = r.props[first].body;
        let at = r.physics.bodies[body].translation();
        seq += 1;
        look(&mut r, 1, seq, at);
        r.step();
        let rim = at + Vector::new(0.07, 0.06, 0.);
        r.action(1, Action::PropGrab { prop: first, point: Some(rim.to_array()) }).unwrap_or_else(|e| panic!("taking the cup: {e}"));
        let (mut worst, mut fastest, mut lowest) = (0f32, 0f32, 1f32);
        for step in 0..(8 * TICK_HZ) {
            let t = step as f32 / TICK_HZ as f32;
            let eye = r.eye(&r.players[&1]);
            // Swung about back over the table (south, -z): north of this spot the 2.28.3 map stands the band's PA stack
            // (x -4.52..-4.0, z 4.0..4.47, 1.97 m tall) right where the swing used to go (2.28.3 test fix). Over the
            // table the hand stays clear of it and of the chairs (tops 0.78 and 0.89 m, the cup's lowest ~1.2 m).
            let pull = eye + Vector::new((t * 2.3).sin() * 0.9, 0.1 + (t * 1.7).sin() * 0.35, -(1.3 + (t * 1.1).cos() * 0.5));
            seq += 1;
            r.input(1, Input { seq, yaw: 180. + (t * 40.).sin() * 30., pull: Some(pull.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() }).unwrap();
            r.step();
            let b = &r.physics.bodies[body];
            assert!(r.players[&1].grab.is_some(), "the cup left the hand at {t:.2} s, {:.1} m away", b.translation().distance(eye));
            if step > TICK_HZ {
                worst = worst.max(b.translation().distance(pull));
                fastest = fastest.max(b.linvel().length());
                lowest = lowest.min((*b.rotation() * Vector::Y).y);
            }
        }
        assert!(worst < 0.6, "the cup strayed {worst:.2} m from the hand");
        assert!(fastest < 6., "the cup went at {fastest:.1} m/s in the hand");
        assert!(lowest > 0.7, "carried upright, the cup leaned to {lowest:.2}");
        assert_eq!(r.snapshot()["drinks"][0]["sips"], 3, "carried, it has not spilt");
    }
    #[test]
    fn a_cup_waved_about_anyhow_stays_in_the_room() {
        // Whatever the hand does with it (through the table, into the wall, by a corner of the cup,
        // turned every which way), a cup stays a cup: in reach while held, inside the hall always.
        for kind in 0..6usize {
            let (mut r, first) = room(1);
            let mut seq = 0;
            let prop = first + kind;
            let body = r.props[prop].body;
            let home = r.physics.bodies[body].translation();
            let (hh, rad) = CUP_SHAPE[kind];
            let mut rng = 0x9e3779b9u32.wrapping_mul(kind as u32 + 1);
            let mut next = move || {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                rng as f32 / u32::MAX as f32 * 2. - 1.
            };
            let (mut fastest, mut furthest) = (0f32, 0f32);
            let mut pull = home;
            let mut turn = [0., 0., 0., 1.];
            for step in 0..(20 * TICK_HZ) {
                let eye = r.eye(&r.players[&1]);
                let at = r.physics.bodies[body].translation();
                if r.players[&1].grab.is_none() {
                    seq += 1;
                    look(&mut r, 1, seq, at);
                    r.step();
                    let _ = r.action(1, Action::PropGrab { prop, point: Some((at + Vector::new(rad * next(), hh * next(), rad * next())).to_array()) });
                }
                if step % 7 == 0 {
                    pull = eye + Vector::new(next() * 3.5, next() * 2., next() * 3.5);
                    let q = Rotation::from_rotation_x(next() * 3.) * Rotation::from_rotation_y(next() * 3.) * Rotation::from_rotation_z(next() * 3.);
                    turn = [q.x, q.y, q.z, q.w];
                }
                seq += 1;
                r.input(1, Input { seq, yaw: next() * 180., pitch: next() * 60., pull: Some(pull.to_array()), turn: Some(turn), ..Default::default() }).unwrap();
                r.step();
                let b = &r.physics.bodies[body];
                fastest = fastest.max(b.linvel().length());
                furthest = furthest.max(b.translation().distance(home));
            }
            eprintln!("cup {kind}: fastest {fastest:.1} m/s, furthest {furthest:.1} m from its table");
            assert!(fastest <= 12., "cup {kind} went at {fastest:.1} m/s");
            assert!(furthest < 9., "cup {kind} got {furthest:.1} m from its table");
        }
    }
    #[test]
    fn a_cup_knocked_over_is_empty_and_comes_back_full() {
        let (mut r, first) = room(1);
        // Laid on its side by whatever knocked it.
        let body = r.props[first].body;
        let at = r.physics.bodies[body].translation();
        r.physics.bodies[body].set_position(Pose::from_parts(at + Vector::Y * 0.1, Rotation::from_rotation_z(1.6)), true);
        // (It runs out, which takes a moment.)
        for _ in 0..crate::ticks(2.5) {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!(s["drinks"][0]["sips"], 0, "tipped over, it has run out");
        // (It ran out over its lip; only what is flung out counts as a spill of one moment.)
        assert_eq!(s["drinks"][0]["spilt"], 0);
        assert_eq!(s["drinks"][0]["thrown"], false);
        assert_eq!(s["drinks"][0]["spilled_empty"], true);
        assert_eq!(s["drinks"][1]["sips"], 3, "its neighbour has not");
        // Twenty seconds on it stands on its table again, full.
        for _ in 0..(21 * TICK_HZ) {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!(s["drinks"][0]["sips"], 3);
        assert_eq!(s["drinks"][0]["spilled_empty"], false);
        let b = &r.physics.bodies[body];
        assert!((*b.rotation() * Vector::Y).y > 0.99 && b.translation().distance(r.props[first].home.translation) < 0.05);
    }
    /// Standing 0.9 m out behind a chair, away from its table.
    fn behind_chair(r: &Room, seat: usize) -> Vector {
        let mark = r.map.point(r.map.seats[seat].position);
        let table = r.map.tables.iter().map(|t| r.map.point(*t)).min_by(|a, b| a.distance(mark).total_cmp(&b.distance(mark))).unwrap();
        let mut out = mark - table;
        out.y = 0.;
        mark + out.normalize() * 0.9 + Vector::Y * 0.9
    }
    /// (server after 2.34.28) Seated at a hall table, a cup is had as standing: taken from the table, turned every way the stock
    /// grabber turns it, drunk from and put back; a cup on another table stays out of reach; sitting down with a cup in
    /// hand keeps it, and so does a bench out of doors. Before, the server refused the hold ("already_seated").
    #[test]
    fn seated_at_a_table_a_cup_is_taken_turned_drunk_from_and_put_back() {
        let (mut r, _) = room(1);
        let mut seq = 0;
        let chairs: Vec<usize> = (0..r.map.seats.len()).filter(|&i| i < crate::MAP_SEATS || r.map.colliders.iter().any(|c| c.name == format!("Third chair seat {}", i + 1))).collect();
        assert_eq!(chairs.len(), 36);
        let mut own = std::collections::BTreeSet::new();
        let cup_at = |r: &Room, d: usize| r.physics.bodies[r.props[r.drinks[d].prop].body].translation();
        let up_of = |r: &Room, d: usize| (*r.physics.bodies[r.props[r.drinks[d].prop].body].rotation() * Vector::Y).y;
        for &seat in &chairs {
            let mark = r.map.point(r.map.seats[seat].position);
            r.warp(1, behind_chair(&r, seat), None);
            for _ in 0..crate::ticks(0.3) { r.step(); }
            r.action(1, Action::Sit { seat }).unwrap_or_else(|e| panic!("seat {seat}: {e}"));
            for _ in 0..crate::ticks(0.5) { r.step(); }
            // The cup nearest the chair, on its own table.
            let d = (0..r.drinks.len()).filter(|&d| r.map.table_drink(d)).min_by(|&a, &b| cup_at(&r, a).distance(mark).total_cmp(&cup_at(&r, b).distance(mark))).unwrap();
            assert!(own.insert(d), "seat {seat}: its nearest cup {d} is another chair's");
            let home = cup_at(&r, d);
            assert!(home.distance(mark) < 1.8, "seat {seat}: nearest cup {:.2} m away", home.distance(mark));
            let prop = r.drinks[d].prop;
            take(&mut r, 1, &mut seq, prop);
            let eye = r.eye(&r.players[&1]);
            assert_eq!(r.players[&1].grab.as_ref().map(|g| g.prop), Some(r.drinks[d].prop), "seat {seat}: the cup is held a second on");
            assert!(cup_at(&r, d).distance(home) > 0.15 && cup_at(&r, d).distance(eye) < 2.5, "seat {seat}: lifted off the table toward the eye");
            // Turned on each axis with the grabber's turn, as standing: about the upright first, and drunk from;
            // then tipped over either way, when it spills as it does standing.
            for (axis, name) in [(Vector::Y, "y"), (Vector::X, "x"), (Vector::Z, "z")] {
                let turn = Rotation::from_axis_angle(axis, 1.6);
                for _ in 0..crate::ticks(if name == "y" { 1.2 } else { 3. }) {
                    seq += 1;
                    let to = home + Vector::Y * 0.5 - r.eye(&r.players[&1]);
                    let (yaw, pitch) = (to.x.atan2(to.z).to_degrees(), (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees());
                    r.input(1, Input { seq, yaw, pitch, turn: Some(turn.to_array()), ..Default::default() }).unwrap();
                    r.step();
                }
                let q = *r.physics.bodies[r.props[r.drinks[d].prop].body].rotation();
                assert!((q * turn.inverse()).to_axis_angle().1.abs() < 0.35, "seat {seat}: turned about {name} the cup is {:.2} rad off", (q * turn.inverse()).to_axis_angle().1);
                assert!(r.players[&1].grab.is_some(), "seat {seat}: still held after the {name} turn");
                if name == "y" {
                    r.drinks[d].serial = 0;
                    r.action(1, Action::DrinkSip { drink: d, gulp: false }).unwrap_or_else(|e| panic!("seat {seat}: sip: {e}"));
                    assert_eq!(r.drinks[d].sips, CUP_SIPS - 1, "seat {seat}: one sip");
                } else {
                    assert!(up_of(&r, d) < 0.2 && r.drinks[d].sips == 0, "seat {seat}: tipped about {name}, it has spilt");
                }
            }
            // Upright again and set down on the table where it was.
            for _ in 0..crate::ticks(1.) {
                seq += 1;
                look(&mut r, 1, seq, home + Vector::Y * 0.12);
                r.step();
            }
            r.action(1, Action::PropRelease).unwrap();
            for _ in 0..crate::ticks(2.) { r.step(); }
            assert!(up_of(&r, d) > 0.95 && cup_at(&r, d).distance(home) < 0.45 && (cup_at(&r, d).y - home.y).abs() < 0.08, "seat {seat}: put back on the table, {:?} against {home:?}", cup_at(&r, d));
            // A cup at another table is not within a seated guest's reach.
            let far = (0..r.map.drinks.len()).find(|&o| cup_at(&r, o).distance(mark) > 5.).unwrap();
            let at = cup_at(&r, far);
            seq += 1;
            look(&mut r, 1, seq, at);
            r.step();
            let far_prop = r.drinks[far].prop;
            let refused = r.action(1, Action::PropGrab { prop: far_prop, point: None }).unwrap_err();
            assert!(refused == "out_of_reach" || refused == "prop_obstructed", "seat {seat}: {refused}");
            r.drinks[d].sips = CUP_SIPS;
            r.action(1, Action::Stand).unwrap_or_else(|e| panic!("standing from {seat}: {e}"));
            for _ in 0..crate::ticks(0.5) { r.step(); }
        }
        // Taken standing, kept on sitting down.
        let seat = chairs[0];
        let mark = r.map.point(r.map.seats[seat].position);
        r.warp(1, behind_chair(&r, seat), None);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        let d = (0..r.map.drinks.len()).min_by(|&a, &b| cup_at(&r, a).distance(mark).total_cmp(&cup_at(&r, b).distance(mark))).unwrap();
        let prop = r.drinks[d].prop;
        take(&mut r, 1, &mut seq, prop);
        r.action(1, Action::Sit { seat }).unwrap();
        for _ in 0..crate::ticks(1.) {
            seq += 1;
            look(&mut r, 1, seq, mark + Vector::Y * 1.3);
            r.step();
        }
        assert_eq!(r.players[&1].grab.as_ref().map(|g| g.prop), Some(r.drinks[d].prop), "sitting down, the cup stays in hand");
    }
}

#[cfg(test)]
#[path = "mouthful_tests.rs"]
mod mouthful_tests;
