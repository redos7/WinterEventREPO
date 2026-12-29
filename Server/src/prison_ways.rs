// The two other ways out of the mine (prison_escape.rs has the first, and all that happens once somebody is outside).
//
// Which one is open the world picks for the evening: never the last one again, and the cart only where two or more sit.
//
// THE SHELF. The gold point of its crown is a latch: turned, the shelf stands off the wall. Three boards are nailed over a
// cleft behind it. A nail comes out quietly or it screeches; the guard sees nothing back there, but he hears. Through the cleft
// one squeezes into an old cellar, and out of its doors beside the hall.
//
// THE CART. One lies down in it, coal hides him, another pushes him to the hoist. It stops at the height of the guard's eyes
// and he looks in: who moves or speaks then, or is not covered, is tipped out. Else down with the coal into the truck below, and
// off under the hill. For a while after that the empty cart waits at the hoist, and whoever lies down in it pulls the lever
// himself: nobody need stay behind for having pushed.

/// After his places of digging the Mouse King points at 8 the stone, 9 the shelf, 10 the cart.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum Way { Stone, Shelf, Cart }
impl Way {
    const ALL: [Way; 3] = [Way::Stone, Way::Shelf, Way::Cart];
    /// In the save: 0 is none.
    fn told(way: Option<Way>) -> u8 {
        way.map_or(0, |w| w as u8 + 1)
    }
    fn of(told: u8) -> Option<Way> {
        Way::ALL.get((told as usize).checked_sub(1)?).copied()
    }
}
/// So long nobody has come in or gone before the world makes up its mind.
const WAY_SETTLES: f64 = 5.;
/// The cart is no way for one: left alone with it for so long, another opens.
const WAY_ALONE: f64 = 20.;

// ---- the shelf
const NAILS: usize = 6;
/// How deep a nail sits, and how much of that at most comes out in one word of the client, not sooner than so long after the last.
const NAIL_DEEP: u8 = 20;
const NAIL_MOST: u8 = 8;
const NAIL_GAP: f64 = 0.3;
const SHELF_HUSH: f64 = 10.;
/// What the guard looks at when it is nobody: -1 is the hatch (prison_life.rs).
const LOOKS_IN: i32 = -2;
const LISTENS: i32 = -3;
/// Sideways between two walls.
const CLEFT_PACE: f32 = 0.42;

// ---- the cart
/// So many lumps hide whoever lies under them, and one more for each step he is stricter by (the cart holds six).
const COVERS: usize = 4;
/// Nothing comes from his game any more for so long: the cart is not his to keep.
const CART_SILENT: f64 = 10.;
/// The hoist stops with him at the height of the eyes; how long the guard looks in, and how long at most it waits for him.
const HOIST_UP: f64 = 0.5;
const LOOKS_FOR: [f64; 3] = [3.3, 5., 6.6];
const HOIST_WAITS: f64 = 16.;
/// From the moment it tips on: the coal and whoever lies in it are out; the cart is down again.
const HOIST_POURS: f64 = 0.9;
const HOIST_DONE: f64 = 2.45;
/// Out of the hoist: through the hopper, onto the truck, away with it, into the dark.
const RIDE_LIP: f32 = 0.35;
const RIDE_LANDS: f32 = 0.9;
const RIDE_GOES: f32 = 1.9;
const RIDE_DARK: f32 = 3.9;
/// The tunnel, and how far behind one another they come to a stand before its doors.
const RIDE_LONG: f32 = 41.;
const RIDE_NEXT: f32 = 1.15;
const RIDE_PACE: f32 = 7.3;
/// How long the line waits for the next one after the last has come, at most after the first, and once nobody else is left.
const LINE_WAITS: f64 = 12.;
const LINE_MOST: f64 = 75.;
const LINE_ALL_IN: f64 = 1.5;
/// The burst: the trucks run at the doors; the first rolls to the buffer; the others are thrown out behind it.
const SIDING_DOORS: f64 = 0.8;
const SIDING_ROLLS: f64 = 0.95;
const SIDING_NEXT: f64 = 0.18;
/// Off the truck at the buffer.
const SIDING_TIPS: Vector = Vector::new(0., 5.6, 4.2);
/// Out of the cellar four at a time.
const CELLAR_NEXT: f64 = 0.28;

#[derive(Deserialize)]
struct ShelfPlan {
    hinge: [f32; 2],
    size: [f32; 3],
    turn: f32,
    latch: [f32; 3],
    mouth: [f32; 3],
    wide: f32,
    high: f32,
    nails: Vec<[f32; 3]>,
    solids: Vec<[f32; 6]>,
    /// The cleft from side to side, all its bend; from where on one is in the cellar, and that from side to side.
    bend: [f32; 2],
    cellar: f32,
    cellar_z: [f32; 2],
    west: f32,
    /// Its doors beside the hall: the ground in their middle, and what of them is solid: boxes with a tilt about z.
    door: [f32; 3],
    door_solids: Vec<[f32; 7]>,
}
#[derive(Deserialize)]
struct CartPlan {
    /// Where the guard stands to look in.
    look: [f32; 2],
    tunnel: [f32; 3],
    /// The mouth of the shed on the estate; its rails run to +z as far as the buffer.
    shed: [f32; 3],
    buffer: f32,
    shed_solids: Vec<[f32; 7]>,
    heap: [f32; 3],
    heap_ball: f32,
}

#[derive(Clone, Copy, Debug)]
struct Lying { who: i32, since: u64, warp: u32 }
#[derive(Clone, Copy, Debug)]
struct Rider { from: u64, nth: usize, warp: u32 }
#[derive(Default)]
struct Ways {
    /// This evening's, once it is settled; the one before; and one a check asks for.
    way: Option<Way>,
    last: Option<Way>,
    forced: Option<Way>,
    /// How many sat there and since when; and since when one alone has had the cart before him.
    count: (usize, u64),
    alone: u64,
    mimes: u64,

    latched: bool,
    nails: [u8; NAILS],
    ajar: Option<ColliderHandle>,
    boards: Option<ColliderHandle>,

    lies: Option<Lying>,
    rides: BTreeMap<i32, Rider>,
    ridden: usize,
    /// The guard has been called to look in; the last lever pulled by whoever lay there.
    lone: bool,
    /// What stands on the estate: the cellar's doors, the shed.
    yard: [Vec<ColliderHandle>; 2],
}
impl Ways {
    fn new(boards: Option<ColliderHandle>, last: Option<Way>) -> Self {
        Ways { nails: [NAIL_DEEP; NAILS], boards, last, ..Default::default() }
    }
    fn lying(&self, actor: i32) -> bool {
        self.lies.is_some_and(|l| l.who == actor)
    }
}

/// Seconds from leaving the hoist to standing before the doors.
fn ride_lasts(nth: usize) -> f32 {
    RIDE_DARK + (RIDE_LONG - RIDE_NEXT * nth as f32) / RIDE_PACE
}
/// Where the `nth` of them is so long after the hoist let him go, from the mine's middle (PrisonRules.Ride has the same sums).
fn ride_at(t: f32, nth: usize) -> Vector {
    let ease = |k: f32| { let k = k.clamp(0., 1.); k * k * (3. - 2. * k) };
    let (lip, hopper, truck) = (Vector::new(2.7, 1.55, -2.55), Vector::new(2.7, 0.75, -3.25), Vector::new(2.7, 0.62, -5.05));
    if t < RIDE_LIP {
        return lip.lerp(hopper, (t / RIDE_LIP).max(0.));
    }
    if t < RIDE_LANDS {
        return hopper.lerp(truck, ((t - RIDE_LIP) / (RIDE_LANDS - RIDE_LIP)).powi(2));
    }
    if t < RIDE_DARK {
        return truck + Vector::X * 7.5 * ease((t - RIDE_GOES) / 3.6);
    }
    let whole = RIDE_LONG - RIDE_NEXT * nth as f32;
    let u = ((t - RIDE_DARK) * RIDE_PACE / whole).clamp(0., 1.);
    // Off at a walk, down the hill, and with a bang against whoever is there.
    Vector::from_array(escape_plan().cart.tunnel) + Vector::X * whole * (0.4 * u + 1.75 * u * u - 1.15 * u * u * u) + Vector::Y * 0.62
}
/// The shelf as a box standing off the wall.
fn shelf_ajar(middle: Vector) -> Pose {
    let s = &escape_plan().shelf;
    let (sin, cos) = s.turn.to_radians().sin_cos();
    let at = Vector::new(s.hinge[0] + sin * s.size[2] / 2. + cos * s.size[0] / 2., s.size[1] / 2., s.hinge[1] - cos * s.size[2] / 2. + sin * s.size[0] / 2.);
    Pose::from_parts(middle + at, Rotation::from_rotation_y(-s.turn.to_radians()))
}

impl Jail {
    fn way(&self) -> Option<Way> {
        self.escape.ways.way
    }
    /// In the cart, on the truck, in the dark or rolling out of it: the world moves them, not their legs.
    fn stows(&self, actor: i32) -> bool {
        self.escape.ways.lying(actor) || self.escape.ways.rides.contains_key(&actor)
            || self.escape.run.as_ref().and_then(|r| r.who.get(&actor)).is_some_and(|r| r.rolls.is_some())
    }
    /// Where they are to be at the end of the next step, on the map.
    fn carried(&self, actor: i32, tick: u64) -> Option<Vector> {
        let w = &self.escape.ways;
        let mine = Vector::from_array(PRISON_AT);
        if w.lying(actor) {
            let cart = &self.work.cart;
            let ([x, z], _) = rail_at(cart.at(tick + 1).0);
            let up = if let Ride::Hoist { .. } = cart.ride { ((tick - cart.from) as f32 / span(HOIST_UP) as f32).min(1.) } else { 0. };
            return Some(mine + Vector::new(x, 0.62 + 0.85 * up * up * (3. - 2. * up), z));
        }
        if let Some(r) = w.rides.get(&actor) {
            return Some(mine + ride_at((tick + 1).saturating_sub(r.from) as f32 / crate::TICK_HZ as f32, r.nth));
        }
        let since = self.escape.run.as_ref()?.who.get(&actor)?.rolls?;
        let c = &escape_plan().cart;
        let k = ((tick + 1).saturating_sub(since) as f32 / span(SIDING_ROLLS) as f32).min(1.);
        Some(Vector::from_array(c.shed) + Vector::new(0., 0.62, 0.3 + (c.buffer - 0.9) * k))
    }
    /// How a pair of legs gets on sideways between two walls (Mod/PrisonWays.cs, Squeeze). `at` from the mine's middle.
    fn squeeze(&self, at: Vector) -> f32 {
        let s = &escape_plan().shelf;
        let within = at.x < -7.95 && at.x > s.cellar && at.z > s.bend[0] - 0.1 && at.z < s.bend[1] + 0.1 && at.y < 2.;
        if within && self.way() == Some(Way::Shelf) { CLEFT_PACE } else { 1. }
    }
}
impl Escape {
    fn nailed(&self) -> bool {
        self.ways.nails != [0; NAILS]
    }
    fn cellar_open(&self, tick: u64) -> bool {
        self.allowed && !self.used && self.ways.way == Some(Way::Shelf) && self.ways.latched && tick >= self.board && !self.nailed()
    }
    fn cellar_passes(&self, tick: u64, at: Vector) -> bool {
        let s = &escape_plan().shelf;
        let z = if at.x < s.cellar { s.cellar_z } else { s.bend };
        self.cellar_open(tick) && at.x > -s.west && at.x <= -7.9 && (-0.5..2.).contains(&at.y) && at.z > z[0] - 0.1 && at.z < z[1] + 0.1
    }
    fn covers(&self) -> usize {
        COVERS + self.level()
    }
    /// Whoever comes now needs no coal over him: the first is through, and the guard is busy with the truck.
    fn line_open(&self) -> bool {
        self.allowed && !self.used && !self.ways.rides.is_empty()
    }
}

impl Room {
    /// The world makes up its mind which way it is this evening.
    fn way_step(&mut self) {
        let tick = self.tick;
        let inside = self.jail.inside.keys().filter(|a| self.players.get(a).is_some_and(|p| p.mine)).count();
        let e = &mut self.jail.escape;
        if e.ways.count.0 != inside {
            e.ways.count = (inside, tick);
        }
        if !e.allowed || e.used {
            return;
        }
        let begun = e.ways.lies.is_some() || !e.ways.rides.is_empty();
        if e.ways.way == Some(Way::Cart) && inside == 1 && !begun && e.ways.forced.is_none() {
            if e.ways.alone == 0 {
                e.ways.alone = tick;
            } else if tick >= e.ways.alone + span(WAY_ALONE) {
                e.ways.way = None;
            }
        } else {
            e.ways.alone = 0;
        }
        if e.ways.way.is_none() && inside > 0 && tick >= e.ways.count.1 + span(WAY_SETTLES) {
            self.way_choose(inside);
        }
    }
    fn way_choose(&mut self, inside: usize) {
        let said = mine_check("way").and_then(Way::of);
        let e = &self.jail.escape.ways;
        let open: Vec<Way> = Way::ALL.into_iter().filter(|w| Some(*w) != e.last && (*w != Way::Cart || inside > 1)).collect();
        let asked = e.forced.or(said);
        let pick = match asked { Some(way) => way, None => open[self.jail.work.random(open.len())] };
        self.jail.escape.ways.way = Some(pick);
        self.jail.escape.ways.alone = 0;
        self.jail.finds.edits += 1;
        self.revision += 1;
    }
    /// What nobody has begun yet he shows more often.
    fn way_begun(&self) -> bool {
        let e = &self.jail.escape;
        match e.ways.way {
            Some(Way::Shelf) => e.ways.latched,
            Some(Way::Cart) => e.ways.lies.is_some(),
            _ => e.tugs > 0,
        }
    }

    // ---- the shelf
    fn shelf_work(&mut self, actor: i32, k: JailWork) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let (tick, s) = (self.tick, &escape_plan().shelf);
        if !self.is_jailed(actor) {
            return Err("not_jailed".into());
        }
        let e = &self.jail.escape;
        if !e.allowed || e.used || e.ways.way != Some(Way::Shelf) {
            return Err("escape_off".into());
        }
        if p.grab.is_some() {
            return Err("hands_full".into());
        }
        if tick < e.board {
            return Err("boarded".into());
        }
        let eye = self.eye(p) - self.map.point(PRISON_AT);
        let since = e.did.get(&actor).map_or(u64::MAX, |t| tick - t);
        let latch = Vector::from_array(s.latch);
        let (nail, place) = match k {
            JailWork::Latch if !e.ways.latched => (0, latch),
            JailWork::Pull { nail, by } if e.ways.latched => {
                let at = Vector::from_array(*s.nails.get(nail).ok_or("invalid_place")?);
                if !(1..=NAIL_MOST).contains(&by) {
                    return Err("invalid_place".into());
                }
                (nail, at)
            }
            JailWork::Screech { nail } if e.ways.latched => (nail, Vector::from_array(*s.nails.get(nail).ok_or("invalid_place")?)),
            _ => return Err("not_so".into()),
        };
        if (place.x - eye.x).hypot(place.z - eye.z) > 2.2 {
            return Err("out_of_reach".into());
        }
        if k != JailWork::Latch && e.ways.nails[nail] == 0 {
            return Err("not_so".into());
        }
        // (A screech follows the last word of the pull by as little as it likes.)
        if !matches!(k, JailWork::Screech { .. }) && since < span(NAIL_GAP) {
            return Err("too_soon".into());
        }
        self.jail.escape.did.insert(actor, tick);
        self.revision += 1;
        match k {
            JailWork::Latch => {
                if self.escape_seen(actor) {
                    self.jail.work.tell(tick, "latch_seen", latch, actor);
                    self.escape_noticed(ALARM_SEEN, actor, ESCAPE_BOARD);
                    return Ok(());
                }
                self.jail.escape.ways.latched = true;
                self.jail.work.tell(tick, "latch", latch, actor);
            }
            JailWork::Pull { by, .. } => {
                let left = self.jail.escape.ways.nails[nail].saturating_sub(by);
                self.jail.escape.ways.nails[nail] = left;
                if left == 0 {
                    self.jail.work.tell_row(tick, "nail", place, actor, nail as u32);
                    if !self.jail.escape.nailed() {
                        self.jail.work.tell(tick, "cleft", Vector::from_array(s.mouth), actor);
                        self.escape_mouse(Mouse::Clap, MOUSE_STONE + 1, 2.5);
                    }
                }
            }
            _ => {
                let left = &mut self.jail.escape.ways.nails[nail];
                *left = NAIL_DEEP - (NAIL_DEEP - *left) / 2;
                let w = &mut self.jail.work;
                w.tell_row(tick, "screech", place, actor, nail as u32);
                w.noise(tick);
                w.guard_job(tick, Guard::Look, LISTENS, Some([prison_plan().guard.route[0][0], prison_plan().guard.route[0][1]]));
                // Somebody claps it to: whoever is behind it stands in the dark and holds his breath.
                self.escape_noticed(ALARM_HEARD, actor, SHELF_HUSH);
            }
        }
        Ok(())
    }
    /// The boards over the cleft, and the shelf where it stands: never put on top of anybody.
    fn shelf_step(&mut self) {
        let tick = self.tick;
        let e = &self.jail.escape;
        let open = e.cellar_open(tick);
        if let Some(b) = e.ways.boards {
            if self.physics.colliders[b].is_enabled() == open {
                self.physics.colliders[b].set_enabled(!open);
                self.revision += 1;
            }
        }
        let stands = e.allowed && !e.used && e.ways.way == Some(Way::Shelf) && e.ways.latched && tick >= e.board;
        if stands == e.ways.ajar.is_some() {
            return;
        }
        if let Some(old) = self.jail.escape.ways.ajar.take() {
            self.physics.remove_collider(old);
            self.revision += 1;
            return;
        }
        let (pose, size) = (shelf_ajar(self.map.point(PRISON_AT)), escape_plan().shelf.size);
        let within = |p: &Player| {
            let off = pose.rotation.inverse() * (self.physics.bodies[p.body].translation() - pose.translation);
            p.mine && off.x.abs() < size[0] / 2. + PLAYER_RADIUS + 0.03 && off.z.abs() < size[2] / 2. + PLAYER_RADIUS + 0.03
        };
        if self.players.values().any(within) {
            return;
        }
        let made = ColliderBuilder::cuboid(size[0] / 2., size[1] / 2., size[2] / 2.).position(pose).collision_groups(door_groups(false)).friction(0.3).build();
        self.jail.escape.ways.ajar = Some(self.physics.colliders.insert(made));
        self.revision += 1;
    }

    // ---- the cart
    /// In or out of it.
    fn cart_lie(&mut self, actor: i32, on: bool) -> Result<()> {
        if !on {
            if !self.jail.escape.ways.lying(actor) || matches!(self.jail.work.cart.ride, Ride::Hoist { .. }) {
                return Err("not_so".into());
            }
            self.cart_out(actor, false);
            return Ok(());
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let tick = self.tick;
        let e = &self.jail.escape;
        if !e.allowed || e.used || e.ways.way != Some(Way::Cart) {
            return Err("escape_off".into());
        }
        if p.grab.is_some() {
            return Err("hands_full".into());
        }
        if tick < e.board {
            return Err("boarded".into());
        }
        if e.ways.lies.is_some() {
            return Err("cart_taken".into());
        }
        let cart = &self.jail.work.cart;
        let (s, v) = cart.at(tick);
        if !matches!(cart.ride, Ride::Roll { .. }) || v.abs() > 0.1 || p.tumble.is_some() {
            return Err("not_so".into());
        }
        let ([x, z], _) = rail_at(s);
        let at = self.physics.bodies[p.body].translation() - self.map.point(PRISON_AT);
        if (at.x - x).hypot(at.z - z) > 1.7 {
            return Err("out_of_reach".into());
        }
        self.revision += 1;
        // (Once the first is through he has eyes only for the truck.)
        if self.escape_seen(actor) && !self.jail.escape.line_open() {
            self.cart_stamps(actor);
            return Ok(());
        }
        let p = self.players.get_mut(&actor).unwrap();
        (p.motor, p.knocked, p.jump_pending) = (Default::default(), None, false);
        let (body, collider, warp) = (p.body, p.collider, p.warp);
        self.stow(body, collider);
        self.jail.escape.ways.lies = Some(Lying { who: actor, since: tick, warp });
        self.jail.work.worked = tick;
        self.jail.work.tell(tick, "lies", Vector::new(x, 0.7, z), actor);
        Ok(())
    }
    /// From here on the world moves them, and nothing is in their way.
    fn stow(&mut self, body: RigidBodyHandle, collider: ColliderHandle) {
        self.physics.colliders[collider].set_enabled(false);
        let body = &mut self.physics.bodies[body];
        body.set_linvel(Vector::ZERO, true);
        body.set_body_type(RigidBodyType::KinematicPositionBased, true);
    }
    /// He has seen it: a stamp, and for a while nobody tries again.
    fn cart_stamps(&mut self, actor: i32) {
        let tick = self.tick;
        let ([x, z], _) = rail_at(self.jail.work.cart.at(tick).0);
        self.jail.work.tell(tick, "found", Vector::new(x, 0.8, z), actor);
        self.escape_noticed(ALARM_SEEN, actor, ESCAPE_BOARD);
    }
    /// Out of the cart, beside it; thrown out he goes head over heels.
    fn cart_out(&mut self, actor: i32, thrown: bool) {
        if !self.jail.escape.ways.lying(actor) {
            return;
        }
        let ([x, z], way) = rail_at(self.jail.work.cart.at(self.tick).0);
        self.unstow(actor);
        let off = CART_HALF[2] + PLAYER_RADIUS + 0.18;
        let middle = self.map.point(PRISON_AT);
        let side = [-1f32, 1.].map(|k| Vector::new(x - way[1] * off * k, 0.9, z + way[0] * off * k));
        let free = side.into_iter().find(|at| in_cell(*at + Vector::new(0., 0., 0.2)) && self.role_clear(actor, middle + *at));
        let Some(at) = free else {
            self.jail_place(actor);
            return;
        };
        self.warp(actor, middle + at, None);
        let p = self.players.get_mut(&actor).unwrap();
        p.mine = true;
        if thrown {
            p.knocked = Some((at - Vector::new(x, 0.9, z)).normalize_or(Vector::X) * 2.2 + Vector::Y * 3.);
        }
    }
    /// No longer in cart or truck, wherever they are put next.
    fn unstow(&mut self, actor: i32) {
        if !self.jail.stows(actor) {
            return;
        }
        let w = &mut self.jail.escape.ways;
        w.lies = w.lies.filter(|l| l.who != actor);
        w.rides.remove(&actor);
        if let Some(r) = self.jail.escape.run.as_mut().and_then(|r| r.who.get_mut(&actor)) {
            r.rolls = None;
        }
        if let Some(p) = self.players.get(&actor) {
            self.physics.colliders[p.collider].set_enabled(true);
            if !p.role.flying {
                self.physics.bodies[p.body].set_body_type(RigidBodyType::Dynamic, true);
            }
        }
        self.revision += 1;
    }
    /// The first is through: whoever lies in the empty cart at the hoist now goes by his own hand on the lever.
    fn cart_goes(&mut self, actor: i32) -> Result<()> {
        let (tick, end) = (self.tick, rail_length());
        let cart = &self.jail.work.cart;
        if !self.jail.escape.ways.lying(actor) || !self.jail.escape.line_open() || !matches!(cart.ride, Ride::Roll { .. }) || cart.at(tick).0 < end - 0.05 {
            return Err("not_so".into());
        }
        let w = &mut self.jail.work;
        w.cart.set(tick, end, Ride::Hoist { over: tick + span(HOIST_UP) });
        w.cart.poured = false;
        w.tell(tick, "tip", Vector::from_array(prison_plan().lever), actor);
        self.jail.escape.ways.lone = true;
        self.revision += 1;
        Ok(())
    }
    /// A word of the game of whoever lies there: he has moved, or was heard.
    fn cart_stirs(&mut self, actor: i32) -> Result<()> {
        if !self.jail.escape.ways.lying(actor) {
            return Err("not_so".into());
        }
        if self.cart_looked_into() {
            self.cart_finds(actor);
        }
        Ok(())
    }
    /// The guard's nose is over the rim.
    fn cart_looked_into(&self) -> bool {
        let g = &self.jail.work.guard;
        matches!(self.jail.work.cart.ride, Ride::Hoist { over: 0 }) && g.state == Guard::Look && g.target == LOOKS_IN && self.tick >= g.from + span(ESCAPE_TURN)
    }
    fn cart_finds(&mut self, actor: i32) {
        let tick = self.tick;
        self.cart_stamps(actor);
        // The coal goes where coal goes.
        self.jail.work.cart.ride = Ride::Hoist { over: tick };
        self.jail.work.cart.poured = false;
        self.cart_out(actor, true);
    }
    /// Up in the hoist with somebody under the coal.
    fn hoist_step(&mut self) {
        let tick = self.tick;
        let Ride::Hoist { over } = self.jail.work.cart.ride else { return };
        let from = self.jail.work.cart.from;
        let who = self.jail.escape.ways.lies.map(|l| l.who);
        if over == 0 {
            let Some(who) = who else {
                self.jail.work.cart.ride = Ride::Hoist { over: tick.max(from + span(HOIST_UP)) };
                self.revision += 1;
                return;
            };
            if tick < from + span(HOIST_UP) {
                return;
            }
            if tick == from + span(HOIST_UP) {
                self.jail.work.tell(tick, "hoist", Vector::new(2.7, 1.8, -2.5), who);
                self.revision += 1;
            }
            // The stricter he is, the longer his nose stays over the rim.
            let looks = LOOKS_FOR[self.jail.escape.level()];
            let g = &mut self.jail.work.guard;
            if g.state == Guard::Look && g.target == LOOKS_IN && g.until < g.from + span(looks + 0.2) {
                g.until = g.from + span(looks + 0.2);
                self.revision += 1;
            }
            let g = self.jail.work.guard;
            let comes = g.target == LOOKS_IN && (g.state == Guard::Look || g.next.is_some());
            if !comes && tick < from + span(HOIST_WAITS) {
                self.jail.work.guard_job(tick, Guard::Look, LOOKS_IN, Some(escape_plan().cart.look));
                self.revision += (self.jail.work.guard.target == LOOKS_IN) as u64;
            }
            if self.cart_looked_into() {
                let stirs = self.players.get(&who).and_then(|p| p.input.as_ref()).is_some_and(|i| i.direction[0].hypot(i.direction[1]) > 0.3);
                if stirs || self.jail.work.cart.load.len() < self.jail.escape.covers() {
                    self.cart_finds(who);
                    return;
                }
            }
            // Coal, he thinks; or he had no time for it at all.
            let looked = g.state == Guard::Look && g.target == LOOKS_IN && tick >= g.from + span(looks);
            if looked || tick >= from + span(HOIST_WAITS) && !comes {
                self.jail.work.cart.ride = Ride::Hoist { over: tick };
                self.jail.work.cart.poured = false;
                self.jail.work.tell(tick, "passes", Vector::new(2.7, 1.6, -2.5), who);
                self.revision += 1;
            }
            return;
        }
        if tick >= over + span(HOIST_POURS) && !self.jail.work.cart.poured {
            let w = &mut self.jail.work;
            w.cart.poured = true;
            let load = std::mem::take(&mut w.cart.load).len() as u8;
            w.hopper = w.hopper.saturating_add(load);
            w.worked = tick;
            let hopper = Vector::from_array(prison_plan().hopper.at);
            w.tell(tick, "tipped", hopper, 0);
            if let Some(who) = who {
                self.cart_away(who);
            } else if self.jail.work.hopper >= hopper_full() {
                self.jail.work.opens = tick + span(1.5);
            }
            self.revision += 1;
        } else if tick >= over + span(HOIST_DONE) {
            let stays = self.jail.escape.line_open();
            let w = &mut self.jail.work;
            w.cart.homing = !stays;
            w.cart.set(tick, rail_length(), Ride::Roll { v: 0., to: 0. });
            self.jail.escape.ways.lone = false;
            self.revision += 1;
        }
    }
    /// Down through the hopper with him: its floor opens under him, whatever else lies in it.
    fn cart_away(&mut self, who: i32) {
        let tick = self.tick;
        let e = &mut self.jail.escape.ways;
        let Some(l) = e.lies.take() else { return };
        let nth = e.ridden;
        e.ridden += 1;
        e.rides.insert(who, Rider { from: tick, nth, warp: l.warp });
        let w = &mut self.jail.work;
        let hopper = Vector::from_array(prison_plan().hopper.at);
        w.tell_row(tick, "away", hopper, who, nth as u32);
        w.guard_job(tick, Guard::Salute, 0, None);
        if self.jail.work.hopper >= hopper_full() {
            self.hopper_opens(who);
        } else {
            self.jail.work.hopper = 0;
            self.jail.work.tell(tick, "lever", hopper, who);
        }
        self.jail.escape.sign = tick + span(3.);
    }
    /// Who has been moved by anything else is not in the cart any more; and when those in the dark go.
    fn cart_step(&mut self) {
        let tick = self.tick;
        let stowed: Vec<(i32, u32)> = self.jail.escape.ways.lies.iter().map(|l| (l.who, l.warp)).chain(self.jail.escape.ways.rides.iter().map(|(a, r)| (*a, r.warp))).collect();
        for (who, warp) in stowed {
            if !self.is_jailed(who) || self.players.get(&who).is_none_or(|p| p.warp != warp || !p.mine) {
                self.unstow(who);
            }
        }
        let playing = self.quest.party.running() && self.quest.party.phase() != "signup";
        let hoisted = matches!(self.jail.work.cart.ride, Ride::Hoist { .. });
        if let Some(l) = self.jail.escape.ways.lies.filter(|_| !hoisted && (playing || !self.jail.escape.allowed || self.jail.escape.used)) {
            self.cart_out(l.who, false);
        }
        // His connection is gone: he is set down beside it, and somebody else can lie there. Up in the hoist and beyond he goes along,
        // and if he is back within the half minute his body is kept (come_back.rs) he is with the others.
        if let Some(l) = self.jail.escape.ways.lies.filter(|_| !hoisted) {
            if self.players.get(&l.who).is_some_and(|p| tick > p.input_tick.max(l.since) + span(CART_SILENT)) {
                self.cart_out(l.who, false);
            }
        }
        // Seen while his legs still stick out.
        if let Some(l) = self.jail.escape.ways.lies.filter(|l| !hoisted && tick > l.since + span(1.)) {
            if self.jail.work.cart.load.len() < self.jail.escape.covers() && !self.jail.escape.line_open() && self.escape_seen(l.who) {
                self.cart_stamps(l.who);
                self.cart_out(l.who, true);
            }
        }
        if self.jail.escape.run.is_some() || self.jail.way() != Some(Way::Cart) {
            return;
        }
        let e = &self.jail.escape;
        if e.ways.rides.is_empty() {
            if e.gather != 0 {
                self.jail.escape.gather = 0;
                self.revision += 1;
            }
            self.jail.escape.ways.ridden = 0;
            return;
        }
        let comes = |r: &Rider| r.from + span(ride_lasts(r.nth) as f64);
        let (first, last) = (e.ways.rides.values().map(comes).min().unwrap(), e.ways.rides.values().map(comes).max().unwrap());
        let still = self.jail.inside.keys().filter(|a| !e.ways.rides.contains_key(a) && self.players.get(a).is_some_and(|p| p.mine)).count();
        let due = if still == 0 { last + span(LINE_ALL_IN) } else { (last + span(LINE_WAITS)).min(first + span(LINE_MOST)).max(last + span(LINE_ALL_IN)) };
        if e.gather != due {
            self.jail.escape.gather = due;
            self.revision += 1;
        }
        // Somebody is on his way down to them: they hear him come. And whoever lies in the cart by then goes along, lever or no lever.
        let coming = hoisted && self.jail.escape.ways.lies.is_some();
        if tick >= due && !coming {
            if let Some(l) = self.jail.escape.ways.lies {
                if self.cart_goes(l.who).is_ok() {
                    return;
                }
                self.cart_out(l.who, false);
            }
            self.escape_bursts();
        }
    }

    // ---- on the estate
    /// Cellar doors and shed stand there as the drift does, all evening long as somebody may come out, and the one they came out
    /// of until the next evening: nobody outside can tell beforehand which it will be.
    fn yard_step(&mut self) {
        let e = &self.jail.escape;
        for (k, way) in [Way::Shelf, Way::Cart].into_iter().enumerate() {
            let wanted = e.allowed && !e.used || e.used && e.ways.way == Some(way);
            if wanted == !e.ways.yard[k].is_empty() {
                continue;
            }
            for old in std::mem::take(&mut self.jail.escape.ways.yard[k]) {
                self.physics.remove_collider(old);
            }
            self.revision += 1;
            if wanted {
                self.yard_builds(k);
            }
            return;
        }
    }
    fn yard_builds(&mut self, k: usize) {
        let plan = escape_plan();
        let (solids, middle, reach) = if k == 0 { (&plan.shelf.door_solids, plan.shelf.door, 1.6) } else { (&plan.cart.shed_solids, plan.cart.shed, 0.) };
        let origin = self.map.point([0.; 3]);
        let mut shapes: Vec<ColliderBuilder> = solids.iter().map(|[x, y, z, w, h, d, tilt]| {
            ColliderBuilder::cuboid(w / 2., h / 2., d / 2.).position(Pose::from_parts(origin + Vector::new(*x, *y, *z), Rotation::from_rotation_z(tilt.to_radians())))
        }).collect();
        if k == 1 {
            shapes.push(ColliderBuilder::ball(plan.cart.heap_ball).translation(origin + Vector::from_array(plan.cart.heap)));
        }
        // Never on top of anybody.
        let there = |at: Vector| {
            let off = at - self.map.point(middle);
            if k == 0 { off.x.hypot(off.z) < reach } else { off.x.abs() < 2.2 && off.z > -3.4 && off.z < 8.4 }
        };
        if self.players.values().any(|p| p.wing.is_none() && !p.mine && !p.in_doorway() && there(self.physics.bodies[p.body].translation())) {
            return;
        }
        let made = shapes.into_iter().map(|s| self.physics.colliders.insert(s.collision_groups(door_groups(false)).friction(0.6).build())).collect();
        self.jail.escape.ways.yard[k] = made;
    }
    /// How each of them comes out: when, from where on the estate, how fast; the first out of the shed on the truck.
    fn way_exits(&self, who: &[i32]) -> Vec<(u64, Vector, Vector, bool)> {
        let (tick, plan) = (self.tick, escape_plan());
        let rides = &self.jail.escape.ways.rides;
        let mut order: Vec<(usize, i32)> = who.iter().map(|a| (rides.get(a).map_or(0, |r| r.nth), *a)).collect();
        order.sort();
        who.iter().map(|a| {
            let i = order.iter().position(|o| o.1 == *a).unwrap();
            if self.jail.way() == Some(Way::Cart) {
                let shed = self.map.point(plan.cart.shed);
                if i == 0 {
                    return (tick + span(SIDING_DOORS), shed + Vector::new(0., 0.9, 0.3), SIDING_TIPS, true);
                }
                let side = ((i * 5) % 7) as f32 / 3. - 1.;
                (tick + span(SIDING_DOORS + SIDING_ROLLS + SIDING_NEXT * i as f64), shed + Vector::new(side * 0.25, 1., 0.3), Vector::new(side * 1.7, 6.2 + 0.2 * (i % 3) as f32, 8.), false)
            } else {
                let (row, col) = (i / 4, i % 4);
                let across = (col as f32 - (who.len().min(4) as f32 - 1.) / 2.) * 0.46;
                let way = Vector::new(1., 0., across * 0.9 + 0.12).normalize();
                (tick + span(CELLAR_NEXT * row as f64), self.map.point(plan.shelf.door) + Vector::new(0.25, 1.35, across), way * (2.6 + 0.5 * (row % 2) as f32) + Vector::Y * 7.6, false)
            }
        }).collect()
    }
    /// Out by shelf or cart: all of them are on the run from here on, and come out one after another within moments.
    fn ways_burst(&mut self, out: Vec<i32>, until: u64) {
        let tick = self.tick;
        let exits = self.way_exits(&out);
        let mut who = BTreeMap::new();
        for (actor, exit) in out.into_iter().zip(exits) {
            let s = self.jail.inside.get_mut(&actor).unwrap();
            let left = s.until.saturating_sub(tick).max(1);
            s.until = until + left;
            who.insert(actor, Runner { good: exit.1, left, waits: Some(exit), ..Default::default() });
        }
        let place = if self.jail.way() == Some(Way::Cart) { prison_plan().hopper.at } else { escape_plan().shelf.mouth };
        let e = &mut self.jail.escape;
        (e.used, e.gather, e.run, e.alarm) = (true, 0, Some(Breakout { from: tick, until, who }), 0);
        let w = &mut self.jail.work;
        w.tell(tick, "gone", Vector::from_array(place), 0);
        w.guard_job(tick, Guard::Stamp, 0, Some(prison_plan().guard.door));
        self.revision += 1;
    }
    /// One of them on the way from the dark into the snow.
    fn way_out(&mut self, who: i32, r: Runner) {
        let tick = self.tick;
        let row = |room: &mut Room, change: &dyn Fn(&mut Runner)| if let Some(r) = room.jail.escape.run.as_mut().and_then(|r| r.who.get_mut(&who)) { change(r) };
        if let Some((due, at, v, truck)) = r.waits {
            if tick < due {
                return;
            }
            self.work_leave(who);
            self.warp(who, at, None);
            let (body, collider) = (self.players[&who].body, self.players[&who].collider);
            if truck {
                self.stow(body, collider);
            } else {
                self.physics.bodies[body].set_linvel(v, true);
            }
            row(self, &|r| (r.waits, r.good, r.rolls) = (None, at, truck.then_some(tick)));
        } else if r.rolls.is_some_and(|since| tick >= since + span(SIDING_ROLLS)) {
            let at = self.physics.bodies[self.players[&who].body].translation() + Vector::Y * 0.5;
            self.unstow(who);
            self.warp(who, at, None);
            let body = self.players[&who].body;
            self.physics.bodies[body].set_linvel(SIDING_TIPS, true);
            row(self, &|r| r.good = at);
        }
        self.revision += 1;
    }
    fn ways_put(&self, block: &mut Value) {
        let (e, w) = (&self.jail.escape, &self.jail.escape.ways);
        let rides: serde_json::Map<String, Value> = w.rides.iter().map(|(a, r)| (a.to_string(), json!([r.from, r.nth]))).collect();
        block["escape"]["way"] = json!(Way::told(w.way) as i32 - 1);
        block["escape"]["ways"] = json!({
            "latch": w.latched, "nails": w.nails, "ajar": w.ajar.is_some(), "clear": e.cellar_open(self.tick),
            "lies": w.lies.map_or(0, |l| l.who), "since": w.lies.map_or(0, |l| l.since), "line": e.line_open(), "rides": rides,
            "yard": [!w.yard[0].is_empty(), !w.yard[1].is_empty()],
        });
    }
}
