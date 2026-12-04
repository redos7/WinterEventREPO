// Snow (2.17). Out of doors a guest packs a snowball, and it is a thing of the world like any other
// (props.rs): held by the stock grabber, thrown, pushed along. Rolled over snow it grows and grows heavy.
// A lump set on a bigger one sticks to it; two or three of them standing so are a snowman, and stand
// fast. A snowman is broken by whoever runs or falls into it, by anything thrown at it hard, or simply
// by taking a lump off it with the grab. A lump of any size thrown or dropped hard onto something breaks,
// as the game's fragile things break (2.18; the client shows the stock shatter); a heavy one that hits
// somebody knocks them down. The estate's own snowmen are built of the same lumps and come back when they
// have been knocked about and nobody is by.
//
// The lumps are props after the cups: a fixed number of them, kept out of sight (and fixed) until they
// are wanted. A prop's shape is static on the wire, so a lump's size travels in the room's state
// (`snow.lumps[i].r`) and the client scales its model by it.

/// How many lumps there are in a room.
pub const SNOW_LUMPS: usize = 36;
/// The radius a lump is described with to clients; they scale by `r / SNOW_BASE`.
pub const SNOW_BASE: f32 = 0.25;
const SNOW_MIN: f32 = 0.10;
const SNOW_MAX: f32 = 0.55;
/// Radius gained for every metre rolled over snow.
const SNOW_GROW: f32 = 0.03;
/// A snowball smaller than this knocks nobody down.
const SNOW_SOFT: f32 = 0.17;
/// A lump breaks as the stock game breaks a fragile thing (PhysGrabObjectImpactDetector): on the pace one blow
/// takes off it at once. The stock game breaks a thing when one physics step takes more than 62.5/fragility m/s
/// off its speed (the heavy break, which shatters a Weak or Weak+ valuable outright: 0.7 m/s); the mass is in
/// both sides of its sum and drops out. Packed snow is far tougher than any valuable: a snowball breaks
/// stopped short from 5.5 m/s (a throw, not a toss; fragility 11). A bigger lump breaks at less: what holds
/// snow together grows with the face it would split along and its weight with its bulk, so from SNOW_SOFT up
/// it goes at 5.5 sqrt(0.17 m / r): a lump of 0.36 m (2 kg) at 3.8 m/s, thrown at a wall or at somebody, or
/// dropped from the height of a hand onto stone; set down from lower it is not.
const SNOW_CRUMBLE_SPEED: f32 = 5.5;
/// Snow under it is softer: one tossed (a tap of the use key, props.rs) comes down whole at over five metres a
/// second from the height of a hand; one thrown in earnest bursts there too, even skimming along it (it need
/// only lose a quarter of its pace, as on anything hard, where a blow taking nearly half of it also does). A
/// bigger lump in proportion (one of 0.36 m dropped from two metres).
const SNOW_CRUMBLE_ON_SNOW: f32 = 9.;
/// What a blow must take of its pace against something hard, or what it keeps at most of it after the blow.
const SNOW_STOPPED: f32 = 0.45;
const SNOW_SKIMMED: f32 = 0.75;
/// Rolled or pushed along the ground (a sprint is 5 m/s) a lump does not break: only one that flies does.
const SNOW_ROLL: f32 = 6.;
/// Running into a snowman at this pace (a sprint is 5 m/s, a walk 2) breaks it.
const SNOW_SMASH_PACE: f32 = 3.3;
/// And anything thrown at it this fast.
const SNOW_SMASH_THROWN: f32 = 3.0;
/// What a lump must carry (kg m/s) to knock somebody down.
const SNOW_KNOCK: f32 = 3.2;
const SNOW_MAKE_TICKS: u64 = (1.5 * TICK_HZ as f32) as u64;
/// For how long a lump has to lie on another to stick to it.
const SNOW_PACK_TICKS: u32 = (0.2 * TICK_HZ as f32) as u32;
/// What a loose lump lying on snow keeps of its pace a tick when nobody holds or pushes it: snow does not roll far.
const SNOW_DRAG: f32 = 0.9;
/// And of a pace under half a metre a second: it sits in the snow.
const SNOW_STICK: f32 = 0.5;
const SNOW_RESPAWN_TICKS: u32 = 120 * TICK_HZ;
const SNOWMAN_TALLEST: usize = 4;

fn snow_mass(r: f32) -> f32 {
    (42. * r * r * r).max(0.3)
}
/// The pace from which a lump of this radius breaks, stopped short against something hard (or, `soft`, coming
/// down on snow and losing a quarter of it).
fn snow_break_pace(r: f32, soft: bool) -> f32 {
    (if soft { SNOW_CRUMBLE_ON_SNOW } else { SNOW_CRUMBLE_SPEED }) * (SNOW_SOFT / r.max(SNOW_SOFT)).sqrt()
}

/// One of the estate's own snowmen: where it stands (on the ground), which way it looks (degrees, 0 is
/// north) and the radii of its lumps from the ground up. In the map's own measure.
#[derive(Clone, Deserialize)]
pub struct SnowmanDef {
    pub at: [f32; 3],
    pub face: f32,
    pub radii: Vec<f32>,
}
/// The tops of the snow meshes seen from above, every STEP metres (the map's own measure).
#[derive(Clone, Default)]
pub struct SnowGrid {
    x0: f32,
    z0: f32,
    nx: usize,
    nz: usize,
    top: Vec<f32>,
}
impl SnowGrid {
    const STEP: f32 = 0.25;
    /// The height of the snow's top here, where there is any: between the four points of the grid
    /// round it (on the embankment's slope the nearest alone can be a fifth of a metre out), or the
    /// nearest where some of the four have no snow.
    pub fn top(&self, x: f32, z: f32) -> Option<f32> {
        if self.top.is_empty() {
            return None;
        }
        let (fx, fz) = ((x - self.x0) / Self::STEP, (z - self.z0) / Self::STEP);
        if fx < -0.5 || fz < -0.5 || fx > self.nx as f32 - 0.5 || fz > self.nz as f32 - 0.5 {
            return None;
        }
        let at = |i: f32, j: f32| self.top[(j.clamp(0., self.nz as f32 - 1.) as usize) * self.nx + i.clamp(0., self.nx as f32 - 1.) as usize];
        let (i, j) = (fx.floor(), fz.floor());
        let (u, v) = (fx - i, fz - j);
        let corners = [at(i, j), at(i + 1., j), at(i, j + 1.), at(i + 1., j + 1.)];
        if corners.iter().all(|t| t.is_finite()) {
            return Some((corners[0] * (1. - u) + corners[1] * u) * (1. - v) + (corners[2] * (1. - u) + corners[3] * u) * v);
        }
        Some(at(fx.round(), fz.round())).filter(|t| t.is_finite())
    }
}
/// Ground that is snow: a rectangle seen from above and the height of its top.
#[derive(Clone, Deserialize)]
pub struct SnowGround {
    pub min: [f32; 2],
    pub max: [f32; 2],
    pub top: f32,
}

#[derive(Clone, Copy, PartialEq, Eq, Serialize, Debug)]
#[serde(rename_all = "snake_case")]
enum LumpState {
    Stock,
    Loose,
    Packed,
}
fn snow_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_SNOW_TRACE").is_some())
}
#[derive(Clone)]
struct Lump {
    prop: usize,
    /// Radius, to the centimetre.
    r: f32,
    state: LumpState,
    /// Which snowman it is part of, or -1.
    man: i32,
    radius: f32,
    // The radius its collider was last made with.
    shaped: f32,
    idle: u32,
    // For how long it has rested on another lump, and which.
    rest: u32,
    pace: f32,
    // Its velocity after the last step, and whether it lay, rolled or slid on something then (not flying).
    was: Vector,
    grounded: bool,
    // Ticks before it may knock anybody down again.
    spent: u32,
    // Ticks before it may break again after somebody pushed it on (what a person shoves is shoved, not thrown).
    shoved: u32,
    // Ticks before it may stick to another again (what has just been knocked or taken off a snowman
    // does not at once make another where it falls).
    apart: u32,
    // Who held it last and for how many ticks it has been out of that hand: what one has just let go does
    // not knock oneself down (a lump drawn along comes on a step after its holder stops).
    holder: i32,
    loosed: u32,
}
/// On the wire a lump is three numbers, `[radius in centimetres, state (0 stock, 1 loose, 2 packed),
/// snowman or -1]`: the whole list goes to everybody whenever one of them grows a centimetre. Which
/// prop it is follows from its place in the list (`snow.first` + index).
impl Serialize for Lump {
    fn serialize<S: serde::Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        ((self.r * 100.).round() as i32, self.state as u8, self.man).serialize(to)
    }
}
#[derive(Clone, Serialize)]
struct Snowman {
    /// Lumps (indices into `snow.lumps`) from the ground up.
    lumps: Vec<usize>,
    /// The way it looks, degrees.
    yaw: f32,
    /// Which of the map's own snowmen it is, or -1 for one somebody built.
    authored: i32,
}
/// A puff of snow as clients are told of it (2.18): `n` is its `serial`, `kind` 0 a puff (melted, a snowman
/// knocked about, a cup taken back), 1 to 3 a lump broken on a blow, light, medium or heavy as the stock
/// game grades a break (by how far the blow was over what breaks it), `v` how the broken snow flies on.
#[derive(Clone, Serialize)]
struct Puff {
    n: u32,
    at: [f32; 3],
    size: f32,
    kind: u8,
    v: [f32; 3],
    hit: Vec<i32>,
    #[serde(skip)]
    tick: u64,
}
#[derive(Clone, Serialize, Default)]
struct Snow {
    /// The prop the first lump is.
    first: usize,
    lumps: Vec<Lump>,
    men: Vec<Option<Snowman>>,
    /// Counts every puff of snow (a snowball gone, a snowman broken); `puff` is where the last one was
    /// and how big, `hit` whom a snowball caught (as 2.17 clients read it: they show the last one).
    serial: u32,
    puff: [f32; 4],
    hit: Vec<i32>,
    /// The last few, newest last: a client shows each it has not seen (several can come in one state).
    puffs: Vec<Puff>,
    #[serde(skip)]
    made: BTreeMap<i32, u64>,
    // The tick of the last puff (tidy.rs spaces its own out so that clients see each).
    #[serde(skip)]
    puffed: u64,
    // For each of the map's snowmen, for how long it has been gone.
    #[serde(skip)]
    gone: Vec<u32>,
}

impl Map {
    /// The lumps as props, after the cups.
    fn lay_snow(&mut self) {
        self.first_lump = self.props.len();
        if self.snow.is_empty() {
            return;
        }
        let low = self.snow.iter().map(|g| g.top).fold(f32::MAX, f32::min) - 3.;
        for i in 0..SNOW_LUMPS {
            self.props.push(PropDef {
                kind: "snow_lump".into(),
                shape: PropShape::Sphere { radius: SNOW_BASE },
                mass: snow_mass(SNOW_BASE),
                // In stock: under the ground at the edge of the estate.
                position: [self.bounds[0] + 2. + (i % 12) as f32 * 0.7, low - (i / 12) as f32 * 0.7, self.bounds[1] + 2.],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.9,
                restitution: 0.02,
            });
        }
    }
    fn lumps(&self) -> usize {
        // (A map whose props were set by hand, as some tests do, has none.)
        self.props.len().saturating_sub(self.first_lump)
    }
    /// Whether a point with its foot at this height (in the world) is on snow one can pack or roll on:
    /// the flat of a field, or the top of a drift or of the embankment over it.
    pub fn snowy(&self, x: f32, foot: f32, z: f32) -> bool {
        let (lx, ly, lz) = (x - self.origin[0], foot - self.origin[1], z - self.origin[2]);
        let drift = self.drifts.top(lx, lz).is_some_and(|top| (ly - top).abs() < 0.2);
        self.snow.iter().any(|g| lx >= g.min[0] && lx <= g.max[0] && lz >= g.min[1] && lz <= g.max[1] && ((ly - g.top).abs() < 0.14 || drift)) && !self.icy(x, foot, z)
    }
    /// The tops of the meshes that are snow, drawn onto a grid seen from above (the highest where they overlap).
    pub(crate) fn lay_drifts(&mut self) {
        let mut grid = SnowGrid::default();
        let tops: Vec<[f32; 3]> = self.meshes.iter().filter(|m| m.snow).flat_map(|m| m.vertices.iter().copied()).collect();
        if tops.is_empty() || tops.len() > 400_000 || !tops.iter().flatten().all(|v| v.is_finite()) {
            self.drifts = grid;
            return;
        }
        let (x0, z0) = tops.iter().fold((f32::MAX, f32::MAX), |(x, z), v| (x.min(v[0]), z.min(v[2])));
        let (x1, z1) = tops.iter().fold((f32::MIN, f32::MIN), |(x, z), v| (x.max(v[0]), z.max(v[2])));
        grid.x0 = x0;
        grid.z0 = z0;
        grid.nx = (((x1 - x0) / SnowGrid::STEP).ceil() as usize + 1).min(2048);
        grid.nz = (((z1 - z0) / SnowGrid::STEP).ceil() as usize + 1).min(2048);
        grid.top = vec![f32::NEG_INFINITY; grid.nx * grid.nz];
        for mesh in self.meshes.iter().filter(|m| m.snow) {
            for t in &mesh.triangles {
                let (Some(&a), Some(&b), Some(&c)) = (mesh.vertices.get(t[0] as usize), mesh.vertices.get(t[1] as usize), mesh.vertices.get(t[2] as usize)) else { continue };
                let area = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2]);
                if area.abs() < 1e-6 {
                    continue;
                }
                let cell = |v: f32, o: f32, n: usize| (((v - o) / SnowGrid::STEP).max(0.) as usize).min(n - 1);
                let (i0, i1) = (cell(a[0].min(b[0]).min(c[0]), x0, grid.nx), cell(a[0].max(b[0]).max(c[0]), x0, grid.nx) + 1);
                let (j0, j1) = (cell(a[2].min(b[2]).min(c[2]), z0, grid.nz), cell(a[2].max(b[2]).max(c[2]), z0, grid.nz) + 1);
                for j in j0..=j1.min(grid.nz - 1) {
                    for i in i0..=i1.min(grid.nx - 1) {
                        let (x, z) = (x0 + i as f32 * SnowGrid::STEP, z0 + j as f32 * SnowGrid::STEP);
                        let u = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / area;
                        let v = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / area;
                        // (a little over the edges, so that no point between two triangles falls through)
                        if u < -0.02 || v < -0.02 || u + v > 1.02 {
                            continue;
                        }
                        let y = u * a[1] + v * b[1] + (1. - u - v) * c[1];
                        let k = j * grid.nx + i;
                        grid.top[k] = grid.top[k].max(y);
                    }
                }
            }
        }
        self.drifts = grid;
    }
}

impl Room {
    fn snow_new(map: &Map) -> Snow {
        let lumps = (0..map.lumps())
            .map(|i| Lump { prop: map.first_lump + i, r: SNOW_BASE, state: LumpState::Stock, man: -1, radius: SNOW_BASE, shaped: SNOW_BASE, idle: 0, rest: 0, pace: 0., was: Vector::ZERO, grounded: true, spent: 0, shoved: 0, apart: 0, holder: 0, loosed: 0 })
            .collect();
        Snow { first: map.first_lump, lumps, gone: vec![SNOW_RESPAWN_TICKS; map.snowmen.len()], ..Default::default() }
    }
    /// At the start, and after a reset of the props: everything back in stock, the estate's snowmen built.
    pub(crate) fn snow_reset(&mut self) {
        for i in 0..self.snow.lumps.len() {
            self.snow_stock(i);
        }
        self.snow.men.clear();
        for i in 0..self.map.snowmen.len() {
            self.snow_raise(i);
        }
    }
    fn snow_body(&self, lump: usize) -> RigidBodyHandle {
        self.props[self.snow.lumps[lump].prop].body
    }
    /// A lump's size is its collider's size and its weight.
    fn snow_size(&mut self, lump: usize, r: f32) {
        let r = r.clamp(SNOW_MIN, SNOW_MAX);
        let l = &mut self.snow.lumps[lump];
        l.radius = r;
        l.r = (r * 100.).round() / 100.;
        if (r - l.shaped).abs() < 0.0095 {
            return;
        }
        l.shaped = r;
        let prop = l.prop;
        let body = self.props[prop].body;
        if let Some(mut collider) = self.physics.remove_collider(self.props[prop].collider) {
            collider.set_shape(SharedShape::ball(r));
            collider.set_mass(snow_mass(r));
            self.props[prop].collider = self.physics.insert_collider(collider, Some(body));
        }
    }
    fn snow_stock(&mut self, lump: usize) {
        let prop = self.snow.lumps[lump].prop;
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) {
                p.grab = None;
            }
        }
        self.snow_size(lump, SNOW_BASE);
        let home = self.props[prop].home;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(RigidBodyType::Fixed, true);
        body.set_position(home, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let l = &mut self.snow.lumps[lump];
        l.state = LumpState::Stock;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = 0.;
        l.was = Vector::ZERO;
        l.grounded = true;
        l.shoved = 0;
    }
    fn snow_loose(&mut self, lump: usize, velocity: Vector) {
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_linvel(velocity, true);
        let l = &mut self.snow.lumps[lump];
        l.state = LumpState::Loose;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = velocity.length();
        l.was = velocity;
        // (Coming off a snowman it stood on something: only a fall from there counts as flying.)
        l.grounded = true;
    }
    fn snow_fix(&mut self, lump: usize, at: Vector, man: usize) {
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        body.set_body_type(RigidBodyType::Fixed, true);
        body.set_translation(at, true);
        let l = &mut self.snow.lumps[lump];
        l.state = LumpState::Packed;
        l.man = man as i32;
        l.rest = 0;
        l.idle = 0;
    }
    /// A lump out of stock; when there is none, the one that has lain about longest with nobody by.
    fn snow_take(&mut self) -> Option<usize> {
        if let Some(i) = self.snow.lumps.iter().position(|l| l.state == LumpState::Stock) {
            return Some(i);
        }
        let oldest = (0..self.snow.lumps.len())
            .filter(|&i| self.snow.lumps[i].state == LumpState::Loose && self.snow.lumps[i].idle > 20 * TICK_HZ && self.prop_holders(self.snow.lumps[i].prop).next().is_none())
            .max_by_key(|&i| self.snow.lumps[i].idle)?;
        self.snow_stock(oldest);
        Some(oldest)
    }
    fn snow_slot(&mut self, man: Snowman) -> usize {
        match self.snow.men.iter().position(Option::is_none) {
            Some(i) => {
                self.snow.men[i] = Some(man);
                i
            }
            None => {
                self.snow.men.push(Some(man));
                self.snow.men.len() - 1
            }
        }
    }
    /// One of the estate's own snowmen, built where the map has it.
    fn snow_raise(&mut self, authored: usize) -> bool {
        let def = self.map.snowmen[authored].clone();
        if self.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count() < def.radii.len() {
            return false;
        }
        let slot = self.snow_slot(Snowman { lumps: vec![], yaw: def.face, authored: authored as i32 });
        let mut at = self.map.point(def.at);
        let mut below = 0.;
        let mut lumps = Vec::new();
        for (k, r) in def.radii.iter().enumerate() {
            let lump = self.snow_take().unwrap();
            self.snow_size(lump, *r);
            // The lowest sits a little into the snow; each of the others a little into the one under it.
            at.y += if k == 0 { r - 0.04 } else { (below + r) * 0.86 };
            self.snow_fix(lump, at, slot);
            below = *r;
            lumps.push(lump);
        }
        self.snow.men[slot].as_mut().unwrap().lumps = lumps;
        self.snow.gone[authored] = 0;
        true
    }
    fn snow_puff(&mut self, at: Vector, size: f32, hit: Vec<i32>) {
        self.snow_burst(at, size, 0, Vector::ZERO, hit);
    }
    /// A puff of snow (`kind` 0) or a lump broken (`kind` 1 to 3, how hard), told to clients.
    fn snow_burst(&mut self, at: Vector, size: f32, kind: u8, velocity: Vector, hit: Vec<i32>) {
        self.snow.serial += 1;
        self.snow.puffed = self.tick;
        self.snow.puff = [at.x, at.y, at.z, size];
        self.snow.hit = hit.clone();
        let tick = self.tick;
        // (Kept for three seconds and no more than eight: a state goes out several times a second.)
        self.snow.puffs.retain(|p| tick.saturating_sub(p.tick) < 3 * TICK_HZ as u64);
        if self.snow.puffs.len() >= 8 {
            self.snow.puffs.remove(0);
        }
        let v = if velocity.is_finite() { velocity } else { Vector::ZERO };
        self.snow.puffs.push(Puff { n: self.snow.serial, at: at.to_array(), size, kind, v: v.to_array(), hit, tick });
        self.revision += 1;
    }
    /// A snowball out of the snow at one's feet.
    fn snow_make(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.seat.is_some() || p.tumble.is_some() || p.role.flying || p.wing.is_some() || p.grab.is_some() || self.activities.berths.contains(&actor) {
            return Err("busy".into());
        }
        let at = self.physics.bodies[p.body].translation();
        let feet = at.y - p.half();
        if !p.grounded || !self.map.snowy(at.x, feet, at.z) {
            return Err("no_snow_here".into());
        }
        if self.snow.made.get(&actor).is_some_and(|t| self.tick.saturating_sub(*t) < SNOW_MAKE_TICKS) {
            return Err("snow_cooldown".into());
        }
        let yaw = p.input.as_ref().map_or(0., |i| i.yaw).to_radians();
        let lump = self.snow_take().ok_or("no_snow_left")?;
        self.snow_size(lump, SNOW_MIN);
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        // In front of its maker, at the height of a hand.
        body.set_position(Pose::from_translation(Vector::new(at.x + yaw.sin() * 0.62, feet + 0.95, at.z + yaw.cos() * 0.62)), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let l = &mut self.snow.lumps[lump];
        l.state = LumpState::Loose;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = 0.;
        l.was = Vector::ZERO;
        l.grounded = true;
        self.snow.made.insert(actor, self.tick);
        self.revision += 1;
        Ok(())
    }
    /// For the grab: a box well inside the lump this prop is, whatever size it is now.
    pub(crate) fn snow_extent(&self, prop: usize) -> Option<Vector> {
        self.snow.lumps.iter().find(|l| l.prop == prop).map(|l| Vector::splat(l.shaped * 0.55))
    }
    /// Somebody has taken hold of this prop: a lump taken off a snowman comes off it, with all above it.
    pub(crate) fn snow_grabbed(&mut self, prop: usize) {
        let Some(lump) = self.snow.lumps.iter().position(|l| l.prop == prop) else { return };
        if self.snow.lumps[lump].state != LumpState::Packed {
            return;
        }
        let man = self.snow.lumps[lump].man as usize;
        let Some(stack) = self.snow.men.get(man).cloned().flatten() else { return };
        let from = stack.lumps.iter().position(|l| *l == lump).unwrap_or(0);
        self.snow_part(man, from, Vector::ZERO);
    }
    /// A snowman comes apart from its lump number `from` up, the lumps going off at `velocity`.
    fn snow_part(&mut self, man: usize, from: usize, velocity: Vector) {
        let Some(mut stack) = self.snow.men.get_mut(man).and_then(Option::take) else { return };
        let off: Vec<usize> = stack.lumps.split_off(from);
        for (k, lump) in off.iter().enumerate() {
            // Each a little its own way, so that they do not fall as one.
            let turn = k as f32 * 2.4 + man as f32;
            self.snow_loose(*lump, velocity + Vector::new(turn.cos(), 0., turn.sin()) * 0.5 * velocity.length().min(1.));
            self.snow.lumps[*lump].apart = 3 * TICK_HZ;
        }
        if stack.lumps.len() >= 2 {
            self.snow.men[man] = Some(stack);
        } else {
            // One lump is not a snowman: it is a lump again, to be rolled where one likes.
            for lump in stack.lumps {
                self.snow_loose(lump, Vector::ZERO);
            }
            if stack.authored >= 0 {
                self.snow.gone[stack.authored as usize] = 0;
            }
        }
        self.revision += 1;
    }
    /// A lump let go or thrown (props.rs): the pace it leaves the hand with is the hand's doing, not a blow (one carried
    /// at a run or swung round and thrown would otherwise break at the hand).
    pub(crate) fn snow_thrown(&mut self, prop: usize) {
        let Some(lump) = self.snow.lumps.iter().position(|l| l.prop == prop) else { return };
        let velocity = self.physics.bodies[self.props[prop].body].linvel();
        let l = &mut self.snow.lumps[lump];
        l.was = velocity;
        l.pace = velocity.length();
    }
    /// Whether what a lump has come down on is snow: the snow of the ground, or another lump.
    fn snow_under(&self, lump: usize, at: Vector, r: f32) -> bool {
        self.map.snowy(at.x, at.y - r, at.z)
            || self.snow.lumps.iter().enumerate().any(|(j, o)| {
                let q = self.physics.bodies[self.props[o.prop].body].translation();
                j != lump && o.state != LumpState::Stock && q.y < at.y && q.distance(at) < (r + o.radius) * 1.15
            })
    }
    /// After the physics step.
    fn snow_step(&mut self) {
        if self.snow.lumps.is_empty() {
            return;
        }
        let dt = 1. / TICK_HZ as f32;
        let mut changed = false;
        // (Puffs older than three seconds are no longer told: the next state goes without them.)
        let tick = self.tick;
        self.snow.puffs.retain(|p| tick.saturating_sub(p.tick) < 3 * TICK_HZ as u64);
        // Where everybody is, how fast they go over the ground and whether they are down.
        let people: Vec<(i32, Vector, Vector, bool, f32)> = self
            .players
            .iter()
            .filter(|(_, p)| !p.role.flying && p.wing.is_none() && p.seat.is_none())
            .map(|(actor, p)| {
                let body = &self.physics.bodies[p.body];
                let pace = if p.tumble.is_some() { body.linvel() } else { Vector::new(p.motor.state[4], 0., p.motor.state[5]) };
                (*actor, body.translation(), pace, p.tumble.is_some(), p.half())
            })
            .collect();
        let mut knocked: Vec<(i32, Vector)> = Vec::new();
        let mut gone: Vec<(usize, Vector, Vector, u8, Vec<i32>)> = Vec::new();
        for i in 0..self.snow.lumps.len() {
            if self.snow.lumps[i].state != LumpState::Loose {
                continue;
            }
            let prop = self.snow.lumps[i].prop;
            let held: Vec<i32> = self.prop_holders(prop).collect();
            let body = &self.physics.bodies[self.props[prop].body];
            let (at, velocity) = (body.translation(), body.linvel());
            let speed = velocity.length();
            let r = self.snow.lumps[i].radius;
            let before = std::mem::replace(&mut self.snow.lumps[i].pace, speed);
            let last = std::mem::replace(&mut self.snow.lumps[i].was, velocity);
            self.snow.lumps[i].spent = self.snow.lumps[i].spent.saturating_sub(1);
            self.snow.lumps[i].shoved = self.snow.lumps[i].shoved.saturating_sub(1);
            self.snow.lumps[i].apart = self.snow.lumps[i].apart.saturating_sub(1);
            match held.first() {
                Some(actor) => (self.snow.lumps[i].holder, self.snow.lumps[i].loosed) = (*actor, 0),
                None => self.snow.lumps[i].loosed = self.snow.lumps[i].loosed.saturating_add(1),
            }
            let own = (self.snow.lumps[i].holder, self.snow.lumps[i].loosed < 2 * TICK_HZ);
            if !at.is_finite() {
                continue;
            }
            // Whether it lies, rolls or slides on something now (what comes at the ground under it faster than a metre a
            // second is coming down on it, not rolling down a slope of it), and whether it did after the last step.
            let collider = self.props[prop].collider;
            let grounded = self
                .physics
                .cast_ray_and_get_normal(&Ray::new(at, Vector::NEG_Y), r * 1.25 + 0.05, true, QueryFilter::default().exclude_sensors().exclude_collider(collider))
                .is_some_and(|(_, hit)| velocity.dot(hit.normal) > -1.);
            let aloft = !std::mem::replace(&mut self.snow.lumps[i].grounded, grounded);
            // Rolled over snow, it grows.
            let flat = Vector::new(velocity.x, 0., velocity.z).length();
            // (Not while somebody is lifting it: a lump too heavy to come clear of the ground at once would grow
            // heavier still under the hand. Drawn along with the hand held low, it grows as when pushed.)
            let lifted = held.iter().any(|a| self.players.get(a).and_then(|p| p.input.as_ref()).and_then(|i| i.pull).is_some_and(|pull| pull[1] > at.y + 0.25));
            if flat > 0.25 && r < SNOW_MAX && !lifted && self.map.snowy(at.x, at.y - r, at.z) {
                let grown = (r + SNOW_GROW * flat * dt).min(SNOW_MAX);
                let was = self.snow.lumps[i].r;
                self.snow_size(i, grown);
                if self.snow.lumps[i].shaped > r {
                    // (Its middle goes up as it grows: it stays on the ground, not in it.)
                    let lift = self.snow.lumps[i].shaped - r;
                    let body = &mut self.physics.bodies[self.props[prop].body];
                    let p = body.translation();
                    body.set_translation(p + Vector::Y * lift, true);
                }
                changed |= self.snow.lumps[i].r != was;
            }
            // Thrown or dropped onto something it breaks, as the game's fragile things break: a blow has taken much
            // of its pace off it at once. What took it off pushed it up when it came down on something; snow under
            // it (the ground, another lump) gives. Rolled or pushed along the ground it does not break.
            let blow = velocity - last + Vector::Y * GRAVITY * dt;
            let below = blow.y > 0.7 * blow.length();
            let soft = below && self.snow_under(i, at, r);
            let needed = snow_break_pace(r, soft);
            let rolled = !aloft && before < SNOW_ROLL;
            // Run into or pushed on by somebody (it gained pace with somebody up against it), it is not thrown for a
            // second, and does not knock its pusher down as one just let go does not its holder: squeezed between a
            // runner and a wall the physics can send it off faster than they run, back at them.
            let mut own = own;
            if held.is_empty() && speed > before && blow.length() > 0.3 {
                let pusher = people.iter().find(|(_, q, _, _, half)| Vector::new(at.x - q.x, 0., at.z - q.z).length() < r + 0.5 && (q.y - at.y).abs() < half + r);
                if let Some((actor, ..)) = pusher {
                    let l = &mut self.snow.lumps[i];
                    (l.shoved, l.holder, l.loosed) = (TICK_HZ, *actor, 0);
                    own = (*actor, true);
                }
            }
            let shoved = self.snow.lumps[i].shoved > 0;
            if snow_trace() && held.is_empty() && before > 1.5 && (speed < before * 0.8 || blow.length() > before * SNOW_STOPPED) {
                // RED_SNOW_TRACE=1: every blow that takes a fifth of a lump's pace or turns it hard (why it did or did not break).
                eprintln!("snow_trace tick {} lump {i} r {r:.2} blow {before:.2} -> {speed:.2} m/s {:.2?} below {below} soft {soft} aloft {aloft} shoved {shoved} needs {needed:.2} at {:.2?}",
                    self.tick, blow.to_array(), at.to_array());
            }
            // (Stone is no kinder than snow: what skims along it losing a quarter of its pace breaks there too, and what
            // hits a wall falling keeps its fall, so against anything hard the blow itself counts.)
            let stopped = speed < before * SNOW_SKIMMED || !soft && blow.length() > before * SNOW_STOPPED;
            if held.is_empty() && !rolled && !shoved && before > needed && stopped {
                // How hard, as the stock game grades a break (light, medium, heavy at 3, 4 and 5 of its measure).
                let level = 1 + (before > needed * 4. / 3.) as u8 + (before > needed * 5. / 3.) as u8;
                // It caught whoever is nearest, if anybody is that near: one lump, one person. Come down on
                // something, only somebody it came down on.
                let away = |q: &Vector| Vector::new(q.x - at.x, 0., q.z - at.z).length();
                let hit: Vec<i32> = people
                    .iter()
                    .filter(|(_, q, _, _, half)| if below { away(q) < r + 0.3 && (q.y + half - (at.y - r)).abs() < 0.3 } else { away(q) < r + 0.55 && (q.y - at.y).abs() < half + r + 0.25 })
                    .min_by(|a, b| away(&a.1).total_cmp(&away(&b.1)))
                    .map(|(a, ..)| *a)
                    .into_iter()
                    .collect();
                // A heavy one breaks on whom it knocks down (as a stock thing that knocks somebody over breaks).
                if r >= SNOW_SOFT && snow_mass(r) * before > SNOW_KNOCK {
                    for (actor, .., down, _) in people.iter().filter(|(a, ..)| hit.contains(a)) {
                        if !*down && !(own.1 && *actor == own.0) {
                            knocked.push((*actor, last * 0.6));
                        }
                    }
                }
                gone.push((i, at, velocity, level, hit));
                continue;
            }
            // A heavy one that comes at somebody knocks them down; flying at them hard enough to break, it breaks
            // on them as they go (the stock game's knock-down is a break of what hit them), where one rolled at
            // them stays whole.
            if self.snow.lumps[i].spent == 0 && r >= SNOW_SOFT && snow_mass(r) * speed > SNOW_KNOCK {
                let mut struck = Vec::new();
                for (actor, q, _, down, half) in &people {
                    let to = Vector::new(q.x - at.x, 0., q.z - at.z);
                    if *down || held.contains(actor) || (own.1 && *actor == own.0) || to.length() > r + 0.45 || (q.y - at.y).abs() > half + r || to.dot(velocity) <= 0. {
                        continue;
                    }
                    knocked.push((*actor, velocity * 0.6));
                    self.snow.lumps[i].spent = TICK_HZ;
                    struck.push(*actor);
                }
                let needed = snow_break_pace(r, false);
                if snow_trace() && !struck.is_empty() {
                    eprintln!("snow_trace tick {} lump {i} r {r:.2} knocks {struck:?} down at {speed:.2} m/s aloft {aloft} shoved {shoved} needs {needed:.2} at {:.2?}", self.tick, at.to_array());
                }
                if !struck.is_empty() && held.is_empty() && !shoved && aloft && speed > needed {
                    let level = 1 + (speed > needed * 4. / 3.) as u8 + (speed > needed * 5. / 3.) as u8;
                    gone.push((i, at, velocity * 0.4, level, struck));
                    continue;
                }
            }
            // How long it has lain (snow_take takes the longest lain when the stock is out). Lain untouched a
            // minute, it melts away: tidy.rs.
            let l = &mut self.snow.lumps[i];
            l.idle = if held.is_empty() && speed < 0.05 { l.idle + 1 } else { 0 };
            // Let go on the snow it does not roll far, and lying there it sits in it: what is set down on it or
            // leans against it does not send it off (one could not build on a lump that rolled away from under
            // the next). Somebody walking into it still rolls it along.
            if held.is_empty() && flat > 0.02 && self.map.snowy(at.x, at.y - r, at.z) {
                let keep = if flat < 0.5 { SNOW_STICK } else { SNOW_DRAG };
                let body = &mut self.physics.bodies[self.props[prop].body];
                let (v, w) = (body.linvel(), body.angvel());
                body.set_linvel(Vector::new(v.x * keep, v.y, v.z * keep), false);
                body.set_angvel(w * keep, false);
            }
            // Set on a bigger one and let go, it sticks there: snow sticks to snow. It need not lie still nor
            // dead on the middle (a ball let go on a ball is rolling off it at once); it has to be on the upper
            // part of the other and not flying.
            let mut under: Option<(usize, Vector)> = None;
            if held.is_empty() && speed < 1.2 && self.snow.lumps[i].apart == 0 {
                for j in 0..self.snow.lumps.len() {
                    let o = &self.snow.lumps[j];
                    // (Nor on one that has broken this tick and goes back to stock below.)
                    if j == i || o.state == LumpState::Stock || o.radius < r * 0.95 || gone.iter().any(|g| g.0 == j) {
                        continue;
                    }
                    if o.state == LumpState::Loose && (self.prop_holders(o.prop).next().is_some() || o.pace > 0.2) {
                        continue;
                    }
                    // Onto the top of a snowman only, and no taller than four.
                    if o.state == LumpState::Packed {
                        let Some(stack) = self.snow.men.get(o.man as usize).and_then(|m| m.as_ref()) else { continue };
                        if stack.lumps.last() != Some(&j) || stack.lumps.len() >= SNOWMAN_TALLEST {
                            continue;
                        }
                    }
                    let other = self.physics.bodies[self.props[o.prop].body].translation();
                    let (apart, reach) = (at.distance(other), r + o.radius);
                    if apart > reach * 0.7 && apart < reach * 1.08 && at.y - other.y > reach * 0.5 {
                        under = Some((j, other));
                    }
                }
            }
            if snow_trace() && self.snow.lumps[i].state == LumpState::Loose {
                // RED_SNOW_TRACE=1: what a loose lump near a bigger one sees each tick (why it did or did not stick).
                for j in 0..self.snow.lumps.len() {
                    let o = &self.snow.lumps[j];
                    if j == i || o.state == LumpState::Stock || o.radius < r * 0.95 {
                        continue;
                    }
                    let other = self.physics.bodies[self.props[o.prop].body].translation();
                    let reach = r + o.radius;
                    if at.distance(other) < reach * 1.5 {
                        eprintln!("snow_trace tick {} lump {i} holders {:?} r {r:.2} held {} speed {speed:.2} apart_ticks {} rest {} | under {j} r {:.2} {:?} pace {:.2} holders {} dist/reach {:.2} dy/reach {:.2} under={}",
                            self.tick, held, !held.is_empty(), self.snow.lumps[i].apart, self.snow.lumps[i].rest, o.radius, o.state, o.pace,
                            self.prop_holders(o.prop).count(), at.distance(other) / reach, (at.y - other.y) / reach, under.map_or(-1, |u| u.0 as i64));
                    }
                }
            }
            let l = &mut self.snow.lumps[i];
            l.rest = if under.is_some() { l.rest + 1 } else { 0 };
            if let Some((j, other)) = under.filter(|_| l.rest >= SNOW_PACK_TICKS) {
                let reach = r + self.snow.lumps[j].radius;
                // Where it lies, drawn a little toward the middle and pressed in.
                let place = Vector::new(other.x + (at.x - other.x) * 0.3, other.y + reach * 0.86, other.z + (at.z - other.z) * 0.3);
                let man = if self.snow.lumps[j].state == LumpState::Packed {
                    self.snow.lumps[j].man as usize
                } else {
                    // It looks at whoever stands nearest.
                    let yaw = people.iter().map(|(_, q, ..)| *q).min_by(|a, b| a.distance(at).total_cmp(&b.distance(at))).map_or(0., |q| (q.x - other.x).atan2(q.z - other.z).to_degrees());
                    let slot = self.snow_slot(Snowman { lumps: vec![j], yaw, authored: -1 });
                    self.snow_fix(j, other, slot);
                    slot
                };
                self.snow_fix(i, place, man);
                self.snow.men[man].as_mut().unwrap().lumps.push(i);
                changed = true;
            }
        }
        for (lump, at, velocity, level, hit) in gone {
            let size = self.snow.lumps[lump].radius;
            self.snow_stock(lump);
            self.snow_burst(at, size, level, velocity, hit);
        }
        // A snowman is broken by whoever runs or falls into it, and by anything thrown at it hard.
        let mut broken: Vec<(usize, Vector, Vector)> = Vec::new();
        for m in 0..self.snow.men.len() {
            let Some(stack) = self.snow.men[m].clone() else { continue };
            'lumps: for lump in &stack.lumps {
                let r = self.snow.lumps[*lump].radius;
                let at = self.physics.bodies[self.snow_body(*lump)].translation();
                for (_, q, pace, down, half) in &people {
                    let to = Vector::new(at.x - q.x, 0., at.z - q.z);
                    let toward = to.try_normalize().map_or(0., |n| n.dot(*pace));
                    if to.length() < r + 0.40 && (q.y - at.y).abs() < half + r && toward > if *down { 1.2 } else { SNOW_SMASH_PACE } {
                        broken.push((m, at, *pace * 0.55 + Vector::Y * 1.2));
                        break 'lumps;
                    }
                }
                for k in 0..self.props.len() {
                    let other = &self.physics.bodies[self.props[k].body];
                    if other.is_fixed() || other.is_sleeping() {
                        continue;
                    }
                    let (q, v) = (other.translation(), other.linvel());
                    let reach = r + self.snow.lumps.iter().find(|l| l.prop == k).map_or(0.28, |l| l.radius);
                    if q.distance(at) < reach + 0.06 && v.length() > SNOW_SMASH_THROWN && (at - q).dot(v) > 0. && self.prop_holders(k).next().is_none() {
                        broken.push((m, at, v * 0.5 + Vector::Y * 1.0));
                        break 'lumps;
                    }
                }
            }
        }
        for (man, at, velocity) in broken {
            if self.snow.men[man].is_some() {
                self.snow_part(man, 0, velocity);
                self.snow_puff(at, 0.5, vec![]);
            }
        }
        for (actor, push) in knocked {
            if let Some(p) = self.players.get_mut(&actor) {
                p.knocked = Some(push);
            }
        }
        // The estate's own snowmen come back when theirs has been gone a while and nobody is by.
        for a in 0..self.map.snowmen.len() {
            if self.snow.men.iter().flatten().any(|m| m.authored == a as i32) {
                self.snow.gone[a] = 0;
                continue;
            }
            self.snow.gone[a] = self.snow.gone[a].saturating_add(1);
            let place = self.map.point(self.map.snowmen[a].at);
            let clear = !people.iter().any(|(_, q, ..)| q.distance(place) < 7.)
                && !self.snow.lumps.iter().any(|l| l.state != LumpState::Stock && self.physics.bodies[self.props[l.prop].body].translation().distance(place) < 1.6);
            if self.snow.gone[a] >= SNOW_RESPAWN_TICKS && clear && self.snow_raise(a) {
                changed = true;
            }
        }
        if changed {
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod snow_regression {
    use super::*;
    /// A room with its guests standing at a place of the map's own (x, z), on the open snow.
    fn field(guests: i32, at: [f32; 2]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([at[0] - i as f32 * 1.0, 0.6, at[1]]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut r = Room::new("snow".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..60 {
            r.step();
        }
        r
    }
    fn lump_at(r: &Room, lump: usize) -> Vector {
        r.physics.bodies[r.props[r.snow.lumps[lump].prop].body].translation()
    }
    /// Sets a loose lump of this size down at a place (as if carried there) and lets it come to rest.
    fn set_down(r: &mut Room, radius: f32, at: Vector) -> usize {
        let lump = r.snow_take().unwrap();
        r.snow_size(lump, radius);
        r.snow_loose(lump, Vector::ZERO);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_translation(at, true);
        lump
    }
    // An open place on the snow, away from everything that stands on the grounds.
    const OPEN: [f32; 2] = [-30., -30.];
    #[test]
    fn the_estates_snowmen_stand_built_of_lumps() {
        let r = field(1, OPEN);
        assert!(!r.map.snowmen.is_empty(), "the map has snowmen");
        assert_eq!(r.snow.lumps.len(), SNOW_LUMPS);
        let men: Vec<&Snowman> = r.snow.men.iter().flatten().collect();
        assert_eq!(men.len(), r.map.snowmen.len());
        for man in &men {
            let def = &r.map.snowmen[man.authored as usize];
            assert_eq!(man.lumps.len(), def.radii.len());
            let mut below = f32::MIN;
            for (k, lump) in man.lumps.iter().enumerate() {
                let l = &r.snow.lumps[*lump];
                let body = &r.physics.bodies[r.props[l.prop].body];
                assert!(l.state == LumpState::Packed && body.is_fixed() && (l.radius - def.radii[k]).abs() < 0.001 && body.translation().y > below, "lump {k} of a snowman");
                below = body.translation().y;
            }
        }
        // Clients are told: the lumps as props, what is in stock, what stands.
        let s = r.snapshot();
        assert_eq!(s["snow"]["lumps"].as_array().unwrap().len(), SNOW_LUMPS);
        assert_eq!(s["snow"]["lumps"][0][1], 2, "packed");
        assert_eq!(s["snow"]["first"], r.map.first_lump);
        assert_eq!(s["snow"]["lumps"][SNOW_LUMPS - 1], json!([25, 0, -1]), "in stock");
        assert_eq!(s["snow"]["men"].as_array().unwrap().iter().filter(|m| !m.is_null()).count(), men.len());
        assert_eq!(r.prop_defs()[r.map.first_lump]["kind"], "snow_lump");
    }
    #[test]
    fn a_snowball_is_packed_out_of_doors_and_grows_as_it_rolls() {
        let mut r = field(1, OPEN);
        r.action(1, Action::SnowMake).unwrap();
        assert_eq!(r.action(1, Action::SnowMake).unwrap_err(), "snow_cooldown");
        let lump = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).expect("a snowball was made");
        let me = r.physics.bodies[r.players[&1].body].translation();
        assert!((r.snow.lumps[lump].radius - SNOW_MIN).abs() < 0.001 && lump_at(&r, lump).distance(me) < 1.2, "it is small and at hand");
        for _ in 0..45 {
            r.step();
        }
        // On the ground now. It is taken with the grab even by a point a hand's breadth beside it (where a
        // client that draws every lump at the one size it is described with would say its surface is).
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        let at = lump_at(&r, lump);
        let prop = r.snow.lumps[lump].prop;
        r.action(1, Action::PropGrab { prop, point: Some([at.x + 0.2, at.y + 0.1, at.z]) }).expect("a snowball at one's feet is within reach");
        r.action(1, Action::PropRelease).unwrap();
        // Rolled along (as a guest walking into it rolls it), it grows.
        let body = r.snow_body(lump);
        for _ in 0..240 {
            let v = r.physics.bodies[body].linvel();
            r.physics.bodies[body].set_linvel(Vector::new(2.0, v.y, 0.), true);
            r.step();
        }
        let grown = r.snow.lumps[lump].radius;
        let at = lump_at(&r, lump);
        assert!(grown > 0.45 && grown <= SNOW_MAX, "rolled sixteen metres it is {grown} m in radius");
        assert!((at.y - grown - r.map.point([0., -0.31, 0.]).y).abs() < 0.06, "and lies on the snow, not in it: middle at {}, radius {grown}", at.y);
        assert!((r.physics.bodies[body].mass() - snow_mass(r.snow.lumps[lump].shaped)).abs() < 0.2 && r.snapshot()["snow"]["lumps"][lump][0].as_i64().unwrap() > 45, "it weighs what it is");
        // In the hall there is no snow to pack.
        let mut hall = field(1, [0., 0.]);
        assert_eq!(hall.action(1, Action::SnowMake).unwrap_err(), "no_snow_here");
    }
    #[test]
    fn a_snowball_in_the_hand_hangs_still() {
        // Held out before one, a snowball of a few hundred grams comes to where it is held and stays there:
        // it does not swing about its place (let go while swinging, it flew off).
        for radius in [0.10f32, 0.12, 0.2, 0.26, 0.31] {
            let mut r = field(1, OPEN);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let ball = set_down(&mut r, radius, me + Vector::new(0., 0.2, 0.9));
            for _ in 0..30 {
                r.step();
            }
            let prop = r.snow.lumps[ball].prop;
            r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
            r.step();
            r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
            let held = me + Vector::new(0.4, 0.5, 1.5);
            let mut worst = 0f32;
            let mut fastest = 0f32;
            for tick in 0..150u32 {
                r.input(1, Input { seq: 2 + tick, pull: Some(held.to_array()), ..Default::default() }).unwrap();
                r.step();
                if tick >= 60 {
                    worst = worst.max(lump_at(&r, ball).distance(held));
                    fastest = fastest.max(r.physics.bodies[r.snow_body(ball)].linvel().length());
                }
            }
            assert!(r.players[&1].grab.is_some(), "still held");
            // (A heavy one hangs a little under the hand, as heavy things do in the game.)
            let mass = r.physics.bodies[r.snow_body(ball)].mass();
            assert!(worst < 0.07 + 0.1 * mass && fastest < 0.3, "a lump of {radius} m held out: up to {worst:.2} m from where it is held, moving at up to {fastest:.2} m/s");
            // Let go there, it drops; it is not thrown. (The stock grabber's last word before the release is an
            // input without a pull point.)
            r.input(1, Input { seq: 400, ..Default::default() }).unwrap();
            r.action(1, Action::PropRelease).unwrap();
            r.step();
            let v = r.physics.bodies[r.snow_body(ball)].linvel();
            assert!(Vector::new(v.x, 0., v.z).length() < 0.4, "let go, it leaves at {v:?}");
        }
    }
    #[test]
    fn a_lump_held_over_another_with_the_grab_and_let_go_sticks() {
        // The game's way (SnowViewChecks): the middle is held over the base with the grab and let go there.
        // Sizes as the in-game run had them (base 0.37 rolled up, middle 0.19), and the unit test's.
        for (rb, rm) in [(0.37f32, 0.19f32), (0.42, 0.30), (0.19, 0.10)] {
        let mut r = field(1, OPEN);
        let me = r.physics.bodies[r.players[&1].body].translation();
        let ground = r.map.point([0., -0.31, 0.]).y;
        let base = set_down(&mut r, rb, Vector::new(me.x, ground + rb + 0.01, me.z + 1.7));
        let middle = set_down(&mut r, rm, Vector::new(me.x + 0.9, ground + rm + 0.01, me.z + 0.6));
        for _ in 0..60 {
            r.step();
        }
        let prop = r.snow.lumps[middle].prop;
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
        let under = lump_at(&r, base);
        let over = under + Vector::Y * (rb + rm + 0.06);
        // Carried over it high, then lowered onto it (a straight pull from the ground drags it through the other).
        for tick in 0..150u32 {
            let to = if tick < 60 { over + Vector::Y * 0.5 } else { over };
            r.input(1, Input { seq: 2 + tick, pull: Some(to.to_array()), ..Default::default() }).unwrap();
            r.step();
        }
        let held = lump_at(&r, middle);
        r.input(1, Input { seq: 400, ..Default::default() }).unwrap();
        r.action(1, Action::PropRelease).unwrap();
        let mut trace = vec![];
        for tick in 0..90 {
            r.step();
            if tick % 3 == 0 {
                let l = &r.snow.lumps[middle];
                let b = &r.snow.lumps[base];
                trace.push(format!("t{tick} mid {:?} rest {} at {:.2?} v {:.2} | base {:?} pace {:.2} at {:.2?}", l.state, l.rest, lump_at(&r, middle).to_array(), r.physics.bodies[r.snow_body(middle)].linvel().length(), b.state, b.pace, lump_at(&r, base).to_array()));
            }
        }
        let built = r.snow.men.iter().flatten().filter(|m| m.authored < 0).cloned().collect::<Vec<_>>();
        assert!(built.len() == 1 && built[0].lumps == vec![base, middle], "{rb}/{rm}: held at {:.2?} over {:.2?}, let go:\n{}", held.to_array(), under.to_array(), trace.join("\n"));
        }
    }
    #[test]
    fn lumps_set_on_each_other_make_a_snowman_and_a_lump_taken_off_unmakes_it() {
        let mut r = field(1, OPEN);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let place = r.map.point([OPEN[0] + 4., 0., OPEN[1]]);
        let men = r.snow.men.iter().flatten().count();
        let base = set_down(&mut r, 0.42, Vector::new(place.x, ground + 0.43, place.z));
        for _ in 0..60 {
            r.step();
        }
        let at = lump_at(&r, base);
        let middle = set_down(&mut r, 0.30, Vector::new(at.x + 0.03, at.y + 0.42 + 0.31, at.z));
        for _ in 0..60 {
            r.step();
        }
        let built = r.snow.men.iter().flatten().filter(|m| m.authored < 0).cloned().collect::<Vec<_>>();
        assert!(built.len() == 1 && built[0].lumps == vec![base, middle] && r.snow.men.iter().flatten().count() == men + 1, "two lumps make a snowman");
        assert!(r.snow.lumps[base].state == LumpState::Packed && r.physics.bodies[r.snow_body(middle)].is_fixed());
        let top = lump_at(&r, middle);
        let head = set_down(&mut r, 0.20, Vector::new(top.x, top.y + 0.30 + 0.21, top.z + 0.02));
        for _ in 0..60 {
            r.step();
        }
        let man = r.snow.men.iter().flatten().find(|m| m.authored < 0).unwrap().clone();
        assert_eq!(man.lumps, vec![base, middle, head], "the third makes it whole");
        // A small one will not carry a bigger one.
        let top = lump_at(&r, head);
        let big = set_down(&mut r, 0.34, Vector::new(top.x, top.y + 0.20 + 0.35, top.z));
        for _ in 0..90 {
            r.step();
        }
        assert!(r.snow.lumps[big].state == LumpState::Loose, "a bigger lump does not stick on a smaller");
        // Take the head with the grab: it comes off, the rest stands.
        r.snow_grabbed(r.snow.lumps[head].prop);
        assert!(r.snow.lumps[head].state == LumpState::Loose && r.physics.bodies[r.snow_body(head)].is_dynamic());
        assert_eq!(r.snow.men.iter().flatten().find(|m| m.authored < 0).unwrap().lumps, vec![base, middle]);
        // Take the middle: one lump is not a snowman.
        r.snow_grabbed(r.snow.lumps[middle].prop);
        assert!(r.snow.men.iter().flatten().all(|m| m.authored >= 0) && r.snow.lumps[base].state == LumpState::Loose, "what is left is a lump to roll");
    }
    #[test]
    fn a_snowman_is_broken_by_a_runner_and_by_a_thing_thrown_and_comes_back() {
        // One of the estate's own: run into it.
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let def = map.snowmen[0].clone();
        let mut r = field(1, [def.at[0] - 4., def.at[2]]);
        let man = r.snow.men.iter().position(|m| m.as_ref().is_some_and(|m| m.authored == 0)).unwrap();
        let lumps = r.snow.men[man].clone().unwrap().lumps;
        let mut seq = 0;
        // Walking into it does nothing.
        for _ in 0..120 {
            seq += 1;
            r.input(1, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.snow.men[man].is_some(), "a walk does not break a snowman");
        // Back off and run at it.
        let back = r.map.point([def.at[0] - 4., 0.6, def.at[2]]);
        r.warp(1, back, None);
        for _ in 0..90 {
            seq += 1;
            r.input(1, Input { seq, direction: [1., 0.], yaw: 90., sprint: true, ..Default::default() }).unwrap();
            r.step();
            if r.snow.men[man].is_none() {
                break;
            }
        }
        assert!(r.snow.men[man].is_none() && lumps.iter().all(|l| r.snow.lumps[*l].state == LumpState::Loose), "a sprint does");
        assert!(r.snapshot()["snow"]["serial"].as_u64().unwrap() >= 1, "and a puff of snow is told");
        for _ in 0..90 {
            r.step();
        }
        let scattered = lumps.iter().map(|l| lump_at(&r, *l)).collect::<Vec<_>>();
        assert!(scattered.iter().all(|p| p.is_finite()) && scattered[0].distance(scattered[1]) > 0.3, "the lumps lie about: {scattered:?}");
        assert_eq!(r.envelope_trips, [0; 2]);
        // It comes back when its lumps have melted and nobody is by.
        let far = r.map.point([def.at[0] - 30., 0.6, def.at[2] + 20.]);
        r.warp(1, far, None);
        for _ in 0..(LITTER_TICKS + SNOW_RESPAWN_TICKS + 120) {
            r.step();
        }
        assert!(r.snow.men.iter().flatten().any(|m| m.authored == 0 && m.lumps.len() == def.radii.len()), "the estate's snowman is built again");
    }
    #[test]
    fn a_snowball_thrown_hard_is_gone_and_a_heavy_lump_knocks_one_down() {
        let mut r = field(2, OPEN);
        let two = r.physics.bodies[r.players[&2].body].translation();
        // A small one thrown at guest 2 from four metres (from the side guest 1 does not stand on).
        let ball = set_down(&mut r, 0.11, two + Vector::new(-4., 0.3, 0.));
        let body = r.snow_body(ball);
        r.physics.bodies[body].set_linvel(Vector::new(12., 1.0, 0.), true);
        let serial = r.snow.serial;
        for _ in 0..40 {
            r.step();
            if r.snow.serial > serial {
                break;
            }
        }
        assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && r.snow.hit == vec![2], "it is gone in a puff and guest 2 is told: hit {:?}", r.snow.hit);
        assert!(r.players[&2].tumble.is_none(), "a snowball does not knock anybody down");
        // A lump as big as one can carry, coming fast, does; and flying at them that fast it breaks over them (2.18).
        let heavy = set_down(&mut r, 0.36, two + Vector::new(-3., 0.2, 0.));
        let body = r.snow_body(heavy);
        r.physics.bodies[body].set_linvel(Vector::new(7., 0.5, 0.), true);
        for _ in 0..45 {
            r.step();
            if r.players[&2].tumble.is_some() {
                break;
            }
        }
        assert!(r.players[&2].tumble.is_some() && r.snapshot()["players"][1]["tumbling"] == true, "guest 2 is knocked down");
        let told = r.snow.puffs.last().unwrap();
        assert!(r.snow.lumps[heavy].state == LumpState::Stock && told.kind >= 1 && told.hit == vec![2] && (told.size - 0.36).abs() < 0.01, "the lump broke over guest 2: kind {} hit {:?}", told.kind, told.hit);
    }
    #[test]
    fn thrown_with_the_key_a_snowball_bursts_on_whom_it_hits_a_toss_does_not_and_a_lump_knocks_one_down() {
        // Guest 2 four and a half metres west of guest 1, clear of the trees about the field.
        let mut r = field(2, OPEN);
        let me = r.physics.bodies[r.players[&1].body].translation();
        r.warp(2, me + Vector::new(-4.5, 0., 0.), None);
        for _ in 0..30 {
            r.step();
        }
        let mut seq = 0;
        let look = |r: &mut Room, seq: &mut u32, at: Vector| {
            let to = at - r.eye(&r.players[&1]);
            *seq += 1;
            r.input(1, Input { seq: *seq, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
        };
        // Taken, held out west a second, and thrown at guest 2's chest.
        let throw = |r: &mut Room, seq: &mut u32, lump: usize, strength: f32| {
            let prop = r.snow.lumps[lump].prop;
            let at = lump_at(r, lump);
            look(r, seq, at);
            r.step();
            r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
            for _ in 0..30 {
                *seq += 1;
                r.input(1, Input { seq: *seq, yaw: -90., ..Default::default() }).unwrap();
                r.step();
            }
            let two = r.physics.bodies[r.players[&2].body].translation();
            look(r, seq, two);
            r.step();
            r.action(1, Action::PropThrow { strength }).unwrap();
        };
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
        for _ in 0..30 {
            r.step();
        }
        let serial = r.snow.serial;
        throw(&mut r, &mut seq, ball, 1.);
        for _ in 0..45 {
            r.step();
            if r.snow.serial > serial {
                break;
            }
        }
        assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && r.snow.hit == vec![2], "thrown hard, it is gone in a puff on guest 2: hit {:?}", r.snow.hit);
        assert!(r.players[&2].tumble.is_none() && r.players[&1].tumble.is_none(), "a snowball knocks nobody down");
        // A tap of the key only tosses one: it comes down whole short of guest 2.
        for _ in 0..(SNOW_MAKE_TICKS + 2) {
            r.step();
        }
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose && l.radius < SNOW_SOFT).unwrap();
        for _ in 0..30 {
            r.step();
        }
        let serial = r.snow.serial;
        throw(&mut r, &mut seq, ball, 0.);
        for _ in 0..60 {
            r.step();
        }
        let lay = lump_at(&r, ball);
        assert!(r.snow.serial == serial && r.snow.lumps[ball].state == LumpState::Loose && lay.distance(me) < 3.5, "tossed, it lies in the snow {:.1} m off", Vector::new(lay.x - me.x, 0., lay.z - me.z).length());
        // A lump as big as one can carry, thrown as hard as one can at somebody a couple of metres off, knocks them over.
        r.warp(2, me + Vector::new(-2.6, 0., 0.), None);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let heavy = set_down(&mut r, 0.36, Vector::new(me.x - 1.1, ground + 0.37, me.z + 0.5));
        for _ in 0..(THROW_EVERY as u32 + 30) {
            r.step();
        }
        throw(&mut r, &mut seq, heavy, 1.);
        for _ in 0..45 {
            r.step();
            if r.players[&2].tumble.is_some() {
                break;
            }
        }
        assert!(r.players[&2].tumble.is_some() && r.players[&1].tumble.is_none(), "guest 2 is knocked down, the thrower stands");
    }
    #[test]
    fn over_open_snow_a_hard_throw_bursts_where_it_comes_down_and_a_toss_lies_whole() {
        // Thrown west over the field: up, level and down at the snow as hard as one can, and tossed or thrown half-heartedly.
        for (pitch, strength, bursts) in [(-12f32, 1f32, true), (0., 1., true), (10., 1., true), (-12., 0.25, false), (-12., 0., false), (0., 0.5, false)] {
            let mut r = field(1, OPEN);
            r.action(1, Action::SnowMake).unwrap();
            let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
            for _ in 0..30 {
                r.step();
            }
            let to = lump_at(&r, ball) - r.eye(&r.players[&1]);
            r.input(1, Input { seq: 1, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
            r.step();
            r.action(1, Action::PropGrab { prop: r.snow.lumps[ball].prop, point: None }).unwrap();
            for seq in 2..32 {
                r.input(1, Input { seq, yaw: -90., pitch, ..Default::default() }).unwrap();
                r.step();
            }
            let (from, serial) = (lump_at(&r, ball), r.snow.serial);
            r.action(1, Action::PropThrow { strength }).unwrap();
            let mut last = from;
            for _ in 0..(4 * TICK_HZ) {
                r.step();
                if r.snow.lumps[ball].state != LumpState::Loose {
                    break;
                }
                last = lump_at(&r, ball);
            }
            let (far, radius) = (Vector::new(last.x - from.x, 0., last.z - from.z).length(), r.snow.lumps[ball].radius);
            if bursts {
                assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && far > 3., "thrown {pitch} degrees as hard as one can it bursts where it comes down: {far:.1} m on");
            } else {
                assert!(r.snow.serial == serial && r.snow.lumps[ball].state == LumpState::Loose && radius < SNOW_SOFT, "strength {strength} {pitch} degrees: it lies whole {far:.1} m on, {radius:.2} m");
            }
        }
    }
    /// The ground under a place of the map's own (x, z), where a ray from above meets it.
    fn ground(r: &Room, x: f32, z: f32) -> Vector {
        let top = r.map.point([x, 6., z]);
        let (_, t) = r.physics.cast_ray(&Ray::new(top, Vector::NEG_Y), 12., true, QueryFilter::only_fixed().exclude_sensors()).unwrap();
        top - Vector::Y * t
    }
    /// A lump of this size let go with its middle at `at` (at rest, or flying at `velocity`): whether it broke within
    /// two seconds (back in stock, the break told with its size). One that lies whole is put back.
    fn let_go(r: &mut Room, radius: f32, at: Vector, velocity: Vector) -> bool {
        let serial = r.snow.serial;
        let lump = set_down(r, radius, at);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_linvel(velocity, true);
        for _ in 0..60 {
            r.step();
            if r.snow.lumps[lump].state != LumpState::Loose {
                break;
            }
        }
        if r.snow.lumps[lump].state == LumpState::Stock {
            let told = r.snow.puffs.last().unwrap();
            assert!(r.snow.serial == serial + 1 && told.n == r.snow.serial && (1..=3).contains(&told.kind) && (told.size - radius).abs() < 0.011, "the break is told: kind {} size {}", told.kind, told.size);
            return true;
        }
        assert_eq!(r.snow.serial, serial, "a lump that lies whole makes no puff");
        r.snow_stock(lump);
        false
    }
    // The east face of the express yard's fence, and the snow before it (map's own measure).
    const FENCE: f32 = 33.425;
    const BY_FENCE: [f32; 2] = [34.6, -22.];
    #[test]
    fn a_lump_of_any_size_breaks_thrown_or_dropped_hard_and_not_set_down() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        let snow = ground(&r, BY_FENCE[0], BY_FENCE[1]);
        assert!(r.map.icy(ice.x, ice.y, ice.z) && !r.map.snowy(ice.x, ice.y, ice.z) && r.map.snowy(snow.x, snow.y, snow.z), "the pond is ice, the field by the fence snow");
        let fall = |v: f32| v * v / (2. * GRAVITY);
        let mut table = Vec::new();
        for radius in [0.10f32, 0.17, 0.25, 0.36, 0.45] {
            let (hard, soft) = (snow_break_pace(radius, false), snow_break_pace(radius, true));
            // Dropped onto the ice: from where it comes down at three quarters of what breaks it, whole; from a
            // third more, broken. Let go just over it (set down), whole.
            let low = let_go(&mut r, radius, ice + Vector::Y * (radius + fall(0.75 * hard)), Vector::ZERO);
            let high = let_go(&mut r, radius, ice + Vector::Y * (radius + fall(1.3 * hard)), Vector::ZERO);
            let set = let_go(&mut r, radius, ice + Vector::Y * (radius + 0.03), Vector::ZERO);
            assert!(!low && high && !set, "{radius} m onto the ice: dropped {:.2} m {low}, {:.2} m {high}, set down {set}", fall(0.75 * hard), fall(1.3 * hard));
            // Onto the snow: it gives (a fifth either side of what breaks it there).
            let low = let_go(&mut r, radius, snow + Vector::Y * (radius + fall(0.8 * soft)), Vector::ZERO);
            let high = let_go(&mut r, radius, snow + Vector::Y * (radius + fall(1.2 * soft)), Vector::ZERO);
            let set = let_go(&mut r, radius, snow + Vector::Y * (radius + 0.03), Vector::ZERO);
            assert!(!low && high && !set, "{radius} m onto the snow: dropped {:.2} m {low}, {:.2} m {high}, set down {set}", fall(0.8 * soft), fall(1.2 * soft));
            // Flying at the fence from a little way off, half a metre up.
            let off = r.map.point([FENCE + radius + 0.3, 0., BY_FENCE[1]]);
            let at = Vector::new(off.x, snow.y + radius + 0.5, off.z);
            let slow = let_go(&mut r, radius, at, Vector::new(-0.75 * hard, 0., 0.));
            let fast = let_go(&mut r, radius, at, Vector::new(-1.3 * hard, 0., 0.));
            assert!(!slow && fast, "{radius} m at the fence: at {:.1} m/s {slow}, at {:.1} m/s {fast}", 0.75 * hard, 1.3 * hard);
            // Thrown down at the ice at a shallow angle (twenty degrees), it breaks skimming along it.
            let skim = Vector::new(-(20f32.to_radians().cos()), -(20f32.to_radians().sin()), 0.) * 1.5 * hard;
            assert!(let_go(&mut r, radius, ice + Vector::new(1.5, radius + 0.35, 0.), skim), "{radius} m skimming the ice at {:.1} m/s breaks", 1.5 * hard);
            table.push(format!("{radius:.2} m ({:.2} kg): {hard:.1} m/s on anything hard (a drop of {:.2} m), {soft:.1} on snow ({:.2} m)", snow_mass(radius), fall(hard), fall(soft)));
        }
        eprintln!("what breaks a lump:\n{}", table.join("\n"));
        // Rolled or pushed along the ground into the fence it does not break, even at a sprint's pace (a lump that
        // flew at it that fast would).
        for radius in [0.25f32, 0.36, 0.45] {
            let off = r.map.point([FENCE + radius + 0.6, 0., BY_FENCE[1] + 1.]);
            let lump = set_down(&mut r, radius, Vector::new(off.x, snow.y + radius + 0.01, off.z));
            for _ in 0..30 {
                r.step();
            }
            let body = r.snow_body(lump);
            r.physics.bodies[body].set_linvel(Vector::new(-5.5, 0., 0.), true);
            let serial = r.snow.serial;
            let mut fastest = 0f32;
            for _ in 0..30 {
                r.step();
                fastest = fastest.max(r.snow.lumps[lump].pace);
            }
            let at = lump_at(&r, lump);
            assert!(r.snow.lumps[lump].state == LumpState::Loose && r.snow.serial == serial && fastest > snow_break_pace(radius, false), "{radius} m rolled into the fence at up to {fastest:.1} m/s lies whole by it: {:.2} m off", at.x - r.map.point([FENCE, 0., 0.]).x - radius);
            r.snow_stock(lump);
        }
    }
    #[test]
    fn a_lump_run_into_and_pushed_along_into_the_fence_lies_whole() {
        // Guest 1 four metres east of the fence sprints west at it through a lump lying in the way, and on into the
        // fence with the lump before them: whatever pace the run gives it, it was pushed, not thrown.
        for radius in [0.12f32, 0.25, 0.36] {
            let mut r = field(1, [FENCE + 4.5, BY_FENCE[1]]);
            let snow = ground(&r, FENCE + 2.9, BY_FENCE[1]);
            let lump = set_down(&mut r, radius, snow + Vector::Y * (radius + 0.01));
            for _ in 0..30 {
                r.step();
            }
            let serial = r.snow.serial;
            let (mut fastest, mut fell) = (0f32, false);
            for seq in 1..(3 * TICK_HZ) {
                r.input(1, Input { seq, direction: [-1., 0.], yaw: -90., sprint: true, ..Default::default() }).unwrap();
                r.step();
                fastest = fastest.max(r.snow.lumps[lump].pace);
                fell |= r.players[&1].tumble.is_some();
            }
            assert!(!fell, "{radius} m: the lump one pushes does not knock one down");
            let at = lump_at(&r, lump);
            assert!(r.snow.lumps[lump].state == LumpState::Loose && r.snow.serial == serial, "{radius} m run into and pushed at up to {fastest:.1} m/s: whole, {:.2} m off the fence ({:?}, {} puffs)", at.x - r.map.point([FENCE, 0., 0.]).x - radius, r.snow.lumps[lump].state, r.snow.serial - serial);
            assert!(fastest > 1.5, "{radius} m: the run moved it ({fastest:.1} m/s)");
        }
    }
    #[test]
    fn a_lump_carried_at_a_run_or_swung_round_and_thrown_leaves_the_hand_whole() {
        // Held out before one at a sprint, or swung round with a quick turn, and thrown as hard as one can or tossed: it
        // leaves the hand whole whatever pace the hand gave it (it breaks only on what it comes to).
        for (radius, strength, sprint) in [(0.12f32, 1f32, true), (0.25, 1., true), (0.36, 1., true), (0.36, 0., true), (0.12, 1., false), (0.25, 1., false)] {
            let mut r = field(1, OPEN);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let ground = r.map.point([0., -0.31, 0.]).y;
            let lump = set_down(&mut r, radius, Vector::new(me.x, ground + radius + 0.01, me.z + 1.1));
            for _ in 0..30 {
                r.step();
            }
            let to = lump_at(&r, lump) - r.eye(&r.players[&1]);
            r.input(1, Input { seq: 1, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
            r.step();
            r.action(1, Action::PropGrab { prop: r.snow.lumps[lump].prop, point: None }).expect("within reach");
            let mut fastest = 0f32;
            for k in 0..50u32 {
                let me = r.physics.bodies[r.players[&1].body].translation();
                let input = if sprint {
                    // Running east, the lump held out ahead.
                    Input { seq: 2 + k, direction: [1., 0.], yaw: 90., pitch: 5., sprint: k >= 10, pull: Some((me + Vector::new(1.1, 0.45, 0.)).to_array()), ..Default::default() }
                } else {
                    // Standing, then turned round fast at the end: a hundred and twenty degrees in a fifth of a second.
                    Input { seq: 2 + k, yaw: if k < 44 { 0. } else { 20. * (k - 43) as f32 }, pitch: 5., ..Default::default() }
                };
                r.input(1, input).unwrap();
                r.step();
                fastest = fastest.max(r.snow.lumps[lump].pace);
            }
            let serial = r.snow.serial;
            r.action(1, Action::PropThrow { strength }).unwrap();
            for _ in 0..6 {
                r.step();
            }
            assert!(r.snow.lumps[lump].state == LumpState::Loose && r.snow.serial == serial, "{radius} m carried at up to {fastest:.1} m/s ({}) and thrown at strength {strength}: whole out of the hand", if sprint { "a sprint" } else { "a quick turn" });
            assert!(fastest > snow_break_pace(radius, false) * 0.7, "{radius} m: the hand moved it at {fastest:.1} m/s, too slow to matter");
        }
    }
    #[test]
    fn a_big_lump_thrown_with_the_key_at_the_fence_breaks_and_one_tossed_lies_whole() {
        // Guest 1 stands two metres east of the fence, looking at it: a lump of 0.32 m (1.4 kg, the base of the
        // estate's small snowmen) at their feet is taken, held up at the height of the eyes a metre from the fence,
        // and thrown as hard as one can (4.4 m/s); another is tossed with a tap of the key.
        for (strength, breaks) in [(1f32, true), (0., false)] {
            let mut r = field(1, [FENCE + 2.2, BY_FENCE[1]]);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let snow = ground(&r, FENCE + 2.2, BY_FENCE[1] + 0.8);
            let lump = set_down(&mut r, 0.32, Vector::new(me.x - 0.2, snow.y + 0.33, me.z + 0.8));
            for _ in 0..30 {
                r.step();
            }
            let look = |r: &mut Room, seq: u32, at: Vector| {
                let to = at - r.eye(&r.players[&1]);
                r.input(1, Input { seq, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
            };
            let at = lump_at(&r, lump);
            look(&mut r, 1, at);
            r.step();
            r.action(1, Action::PropGrab { prop: r.snow.lumps[lump].prop, point: None }).expect("within reach");
            let wall = r.map.point([FENCE, 0., BY_FENCE[1]]);
            let eye = r.eye(&r.players[&1]);
            let hold = Vector::new(wall.x + 1.32, eye.y, me.z);
            for seq in 2..40 {
                r.input(1, Input { seq, yaw: -90., pull: Some(hold.to_array()), ..Default::default() }).unwrap();
                r.step();
            }
            let (serial, from) = (r.snow.serial, lump_at(&r, lump));
            r.action(1, Action::PropThrow { strength }).unwrap();
            for _ in 0..60 {
                r.step();
                if r.snow.lumps[lump].state != LumpState::Loose {
                    break;
                }
            }
            if breaks {
                let told = r.snow.puffs.last().unwrap();
                assert!(r.snow.lumps[lump].state == LumpState::Stock && r.snow.serial == serial + 1 && told.kind >= 1 && told.at[0] - wall.x < 0.6, "thrown at the fence from {:.1} m it breaks there: kind {} at {:.2} m from it", from.x - wall.x, told.kind, told.at[0] - wall.x);
                assert!(r.players[&1].tumble.is_none() && told.hit.is_empty(), "and catches nobody");
            } else {
                assert!(r.snow.lumps[lump].state == LumpState::Loose && r.snow.serial == serial, "tossed it lies whole");
            }
        }
    }
    #[test]
    fn broken_lumps_are_told_each_with_its_size_kind_and_way_and_the_2_17_puff_is_the_last() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        // Three dropped from three metres onto the ice side by side come down in the same tick.
        let serial = r.snow.serial;
        let lumps: Vec<usize> = [0.12f32, 0.25, 0.4].iter().enumerate().map(|(k, radius)| set_down(&mut r, *radius, ice + Vector::new(k as f32 * 1.2, 3. + radius, 0.))).collect();
        for _ in 0..40 {
            r.step();
        }
        assert!(lumps.iter().all(|l| r.snow.lumps[*l].state == LumpState::Stock) && r.snow.serial == serial + 3, "all three broke");
        let s = r.snapshot();
        let puffs = s["snow"]["puffs"].as_array().unwrap();
        let told: Vec<&Value> = puffs.iter().filter(|p| p["n"].as_u64().unwrap() > serial as u64).collect();
        assert_eq!(told.len(), 3, "each is told: {puffs:?}");
        for (p, radius) in told.iter().zip([0.12f32, 0.25, 0.4]) {
            let at = Vector::new(p["at"][0].as_f64().unwrap() as f32, p["at"][1].as_f64().unwrap() as f32, p["at"][2].as_f64().unwrap() as f32);
            assert!((p["size"].as_f64().unwrap() as f32 - radius).abs() < 0.011 && (1..=3u64).contains(&p["kind"].as_u64().unwrap()) && p["v"].as_array().unwrap().len() == 3 && (at.y - ice.y - radius).abs() < 0.3, "{p}");
        }
        // The 2.17 fields say the last.
        assert!(s["snow"]["serial"] == serial + 3 && s["snow"]["puff"][3].as_f64().unwrap() > 0.39 && s["snow"]["hit"] == json!([]));
        // A puff of the old kind (melted) is kind 0; puffs older than three seconds are no longer sent.
        r.snow_puff(ice, 0.12, vec![]);
        assert_eq!(r.snow.puffs.last().unwrap().kind, 0);
        for _ in 0..(3 * TICK_HZ + 1) {
            r.step();
        }
        r.snow_puff(ice, 0.12, vec![]);
        assert_eq!(r.snow.puffs.len(), 1, "only the newest is left");
    }
    #[test]
    fn the_estates_snowman_knocked_over_and_its_lumps_broken_stands_again_of_lumps_out_of_stock() {
        // The snowman by the pond, knocked over; each of its lumps then dropped onto the ice and broken.
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let def = map.snowmen[0].clone();
        let mut r = field(1, [def.at[0] + 3., def.at[2] + 3.]);
        let man = r.snow.men.iter().position(|m| m.as_ref().is_some_and(|m| m.authored == 0)).unwrap();
        let lumps = r.snow.men[man].clone().unwrap().lumps;
        r.snow_part(man, 0, Vector::new(-2., 1.2, 0.));
        for _ in 0..60 {
            r.step();
        }
        let ice = ground(&r, 2., -50.);
        for (k, lump) in lumps.iter().enumerate() {
            if r.snow.lumps[*lump].state != LumpState::Loose {
                continue;
            }
            let radius = r.snow.lumps[*lump].radius;
            let body = r.snow_body(*lump);
            r.physics.bodies[body].set_translation(ice + Vector::new(k as f32 * 1.5, 3. + radius, 0.), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            for _ in 0..40 {
                r.step();
            }
        }
        assert!(lumps.iter().all(|l| r.snow.lumps[*l].state == LumpState::Stock), "its lumps broke on the ice");
        assert!(r.snow.men.iter().flatten().all(|m| m.authored != 0), "it is gone");
        // Nobody by: it stands again, of lumps out of stock, as it stood; so do the others still.
        let far = r.map.point([def.at[0] - 30., 0.6, def.at[2] + 20.]);
        r.warp(1, far, None);
        for _ in 0..(SNOW_RESPAWN_TICKS + 60) {
            r.step();
        }
        let again = r.snow.men.iter().flatten().find(|m| m.authored == 0).expect("the estate's snowman is built again").clone();
        for (k, lump) in again.lumps.iter().enumerate() {
            assert!(r.snow.lumps[*lump].state == LumpState::Packed && (r.snow.lumps[*lump].radius - def.radii[k]).abs() < 0.001, "lump {k} of it");
        }
        assert_eq!(r.snow.men.iter().flatten().filter(|m| m.authored >= 0).count(), r.map.snowmen.len(), "all the estate's snowmen stand");
        assert_eq!(r.snow.lumps.iter().filter(|l| l.state == LumpState::Packed).count(), r.map.snowmen.iter().map(|m| m.radii.len()).sum::<usize>());
    }
}
