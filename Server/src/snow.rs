// Snow (2.17). Out of doors a guest packs a snowball, and it is a thing of the world like any other
// (props.rs): held by the stock grabber, thrown, pushed along. Rolled over snow it grows and grows heavy.
// A lump set on a bigger one sticks to it; two or three of them standing so are a snowman, and stand
// fast. A snowman is broken by whoever runs or falls into it, by anything thrown at it hard, or simply
// by taking a lump off it with the grab. An E throw bursts on first impact at any size, as does a loose
// lump hit by a sprint dive (2.32.1). Both leave only powder. A heavy one can knock somebody down.
// A large lump dropped hard without E can still split into smaller lumps (2.18.1). The estate's own snowmen are built of the same lumps and
// come back when they have been knocked about and nobody is by.
//
// The lumps are props after the cups: a fixed number of them, kept out of sight (and fixed) until they
// are wanted. A prop's shape is static on the wire, so a lump's size travels in the room's state
// (`snow.lumps[i].r`) and the client scales its model by it.

/// How many lumps there are in a room.
/// (36 until 2.34.46: one gave its place among the 255 props to the cups before the hall's third chairs.)
pub const SNOW_LUMPS: usize = 35;
/// The radius a lump is described with to clients; they scale by `r / SNOW_BASE`.
pub const SNOW_BASE: f32 = 0.25;
const SNOW_MIN: f32 = 0.10;
const SNOW_MAX: f32 = 0.55;
const SNOW_PROBE_LIFT: f32 = 0.05;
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
/// Snow under a dropped lump cushions the fall. This threshold applies only without an explicit throw.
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
/// What a lump picks up pace at (m/s a second, over what gravity gives it) with somebody up against it, to have been
/// pushed on by them (0.3 m/s in the 2.18 world's thirtieth of a second).
const SNOW_SHOVE: f32 = 9.;
/// What a lump must carry (kg m/s) to knock somebody down.
const SNOW_KNOCK: f32 = 3.2;
const SNOW_MAKE_TICKS: u64 = (1.5 * TICK_HZ as f32) as u64;
/// For how long a lump has to lie on another to stick to it.
const SNOW_PACK_TICKS: u32 = (0.2 * TICK_HZ as f32) as u32;
/// What a loose lump lying on snow keeps of its pace every thirtieth of a second (SNOW_DRAG_SPAN; whatever the world's
/// rate, the same a second) when nobody holds or pushes it: snow does not roll far.
const SNOW_DRAG: f32 = 0.9;
/// And of a pace under half a metre a second: it sits in the snow.
const SNOW_STICK: f32 = 0.5;
/// What one lying on the ice keeps of its pace a thirtieth of a second: it slides and rolls on further than on snow, but a
/// lump of snow is no ball, and comes to rest there too (a piece of a lump broken on the pond does not roll across it).
const SNOW_ON_ICE: f32 = 0.97;
/// The span the three above are of, seconds (the 2.18 world's tick, where they were set by eye in the game).
const SNOW_DRAG_SPAN: f32 = 1. / 30.;
const SNOW_RESPAWN_TICKS: u32 = 120 * TICK_HZ;
const SNOWMAN_TALLEST: usize = 4;
/// What the pieces of a broken lump keep of its snow together; the rest is the powder of the burst.
const SNOW_KEPT: f32 = 0.75;
/// For how long a piece just broken off does not break again (it was the one blow), nor knock anybody down.
const SNOW_PIECE_GRACE: u32 = TICK_HZ / 2;
/// (2.25, RED: "a snowball that hits a player shows nothing".) A lump flying at least this fast (m/s) that touches somebody
/// has hit them, whether or not it breaks there: one that only grazes them and flies on to burst behind them (the 2.24
/// world told nobody then), or a soft one that drops off them whole, is told as a hit too.
const SNOW_HIT_PACE: f32 = 2.5;
/// How far past the body's capsule (its 0.2 m round) a lump still touches the body as drawn: the stock avatar's head and
/// shoulders stand out a little past the capsule.
const SNOW_HIT_REACH: f32 = 0.06;
/// Ticks a lump that touched somebody has to break on them; if it has not by then, a puff of its snow is told on them.
const SNOW_HIT_TELL: u64 = 3;
/// (2.30) A snowball (under SNOW_SOFT) let go at this pace or faster has been thrown (`Lump::flung`): the pace from which the
/// world already told a snowball that touches somebody as a hit on them (SNOW_HIT_PACE). Slower it was dropped or set down.
const SNOW_FLUNG: f32 = SNOW_HIT_PACE;
/// What a thrown snowball must lose of its pace in one step (m/s, its fall taken out) to have hit something: anything it
/// meets takes more off it than this (a graze of a wall at 14 m/s takes 2-3, a toss landing on snow 2.5), the air nothing.
const SNOW_FLUNG_BLOW: f32 = 0.6;
/// (2.30, owner 20:16: a ball that falls from a height breaks too, «разбивать».) Any free snowball, however it left the hand,
/// bursts coming down on something (flying, the blow from below) harder than this (m/s): from 0.15 m (its bottom 15 cm over
/// what it lands on) it comes down at 1.7 m/s, so a ball let go from a standing hand (about 4 m/s at the ground) or a
/// crouching one (2.8) breaks; one held down to the snow and let go there, or rolled along the ground, lies whole.
const SNOW_LOOSE_BLOW: f32 = 1.7;
/// A hit pushes the one hit (a 2 kg body) along the way the lump came by this share of what the lump carried, at most
/// SNOW_NUDGE_MOST m/s, once in SNOW_NUDGE_EVERY ticks: a stagger, never a fall (a heavy lump's knock-down is its own).
const SNOW_NUDGE_SHARE: f32 = 0.6;
const SNOW_NUDGE_MOST: f32 = 1.6;
const SNOW_NUDGE_EVERY: u64 = TICK_HZ as u64 * 3 / 5;
/// For how long (ticks) the push goes on: the stock game moves a body pushed so for a moment (PlayerController.MoveForce),
/// not with one blow its own footing takes off it in a step.
const SNOW_NUDGE_TICKS: u32 = TICK_HZ * 3 / 20;
/// Not where the ground falls away this much within half a metre along the push (no pushing anybody off a ledge).
const SNOW_NUDGE_LEDGE: f32 = 0.35;
// ---- Knocked down by a snowball, by chance (2.25, RED: "even an ordinary snowball can knock one down; the bigger, the
// likelier"). All the numbers to tune are here. A lump that hits somebody knocks them down with the chance
// 1 - e^-H, H = SNOW_FELL_ODDS * size * pace * stance * the host's setting:
//   size  = 1 + SNOW_FELL_GROWTH * x^3, x = (r - SNOW_FELL_R) / 0.1 m (a hand-made snowball is SNOW_FELL_R: 1);
//   pace  = (v / SNOW_FELL_PACE)^SNOW_FELL_SPEED, v its pace at the body along the line to it, the body's own taken off
//           (none under SNOW_FELL_SLOWEST for a snowball, less for a bigger one: a graze, a ball dropping off);
//   stance = the product of what applies of HEAD, BEHIND, RUNNING, AIRBORNE, CROUCHED.
// What that gives standing, face on (r m, v m/s -> %): 0.10 at 14 (thrown) 15, at 3.5 (tossed) 5, with a run (19) 19,
// on the head 22; 0.13 at 14 16; 0.17 at 14 30; 0.20 at 12.9 49; 0.25 at 7.8 (knee-high, thrown) 71; 0.30 at 5 85;
// 0.36 at 3.4 95; 0.45 at 2.1 99; 0.55 at 1.3 99.9; one of 0.36 rolled at a sprint (5) 98. Tests: snow_fell_table.
const SNOW_FELL_ODDS: f32 = 0.1625;
const SNOW_FELL_R: f32 = 0.10;
const SNOW_FELL_GROWTH: f32 = 3.42;
const SNOW_FELL_PACE: f32 = 14.;
const SNOW_FELL_SPEED: f32 = 0.85;
const SNOW_FELL_SLOWEST: f32 = 2.;
const SNOW_FELL_HEAD: f32 = 1.5;
/// From behind (the ball going the way the victim faces, within 60 degrees).
const SNOW_FELL_BEHIND: f32 = 1.25;
/// Running (over 3.5 m/s over the ground; a sprint is 5).
const SNOW_FELL_RUNNING: f32 = 1.2;
const SNOW_FELL_AIRBORNE: f32 = 1.3;
const SNOW_FELL_CROUCHED: f32 = 0.6;
/// Whoever was down is not knocked down by snow again until this long after they are up (the stock get-up is a second).
const SNOW_FELL_CALM: u64 = TICK_HZ as u64 * 5;
/// One thrower knocks somebody down at most once in this long (a volley does not keep one person on the ground).
const SNOW_FELL_THROWER_EVERY: u64 = TICK_HZ as u64 * 3;
/// Nobody is knocked down within this far (m) of a drop of more than SNOW_FELL_DROP_DEPTH (off a ledge, a bridge, a stair).
const SNOW_FELL_DROP_NEAR: f32 = 1.5;
const SNOW_FELL_DROP_DEPTH: f32 = 0.6;
/// The fall goes along the blow at SNOW_FELL_SHOVE + SNOW_FELL_SHOVE_PER * what the lump carried (kg m/s), at most
/// SNOW_FELL_SHOVE_MOST m/s (a snowball thrown hard 2.6, a lump of 0.36 thrown 3.2, the stock knock-down by a body 5).
const SNOW_FELL_SHOVE: f32 = 1.5;
const SNOW_FELL_SHOVE_PER: f32 = 0.25;
const SNOW_FELL_SHOVE_MOST: f32 = 4.;
/// A snowman (2.25): before, anything thrown at it faster than SNOW_SMASH_THROWN knocked it all apart, a tossed snowball too.
/// Now a lump thrown at it does so by chance (snow_fell_chance with these in place of the stance): at its top lump, that
/// lump comes off (a snowball thrown hard 28 %, tossed 10 %, one of 0.25 thrown 92 %); lower, the whole snowman comes apart
/// (a snowball thrown hard 12 %, tossed 4 %, 0.25 thrown 63 %, 0.36 thrown 91 %). Anything else thrown breaks it as before.
const SNOW_TOPPLE_HEAD: f32 = 2.;
const SNOW_TOPPLE_BODY: f32 = 0.8;
/// The host's snow fight setting multiplies H: off (no knock-downs by snow at all), mild, normal, wild.
const SNOW_FELL_FIGHT: [f32; 4] = [0., 0.5, 1., 2.];

/// The chance (0 to 1) that a lump of radius `r` hitting somebody at `pace` (m/s along the line to them, their own pace
/// taken off) knocks them down, `stance` the product of what applies (SNOW_FELL_HEAD...) and the host's setting.
pub(crate) fn snow_fell_chance(r: f32, pace: f32, stance: f32) -> f32 {
    if !(pace >= snow_fell_slowest(r)) || !(stance > 0.) {
        return 0.;
    }
    let x = ((r - SNOW_FELL_R) / 0.1).max(0.);
    let h = SNOW_FELL_ODDS * (1. + SNOW_FELL_GROWTH * x * x * x) * (pace / SNOW_FELL_PACE).powf(SNOW_FELL_SPEED) * stance;
    1. - (-h).exp()
}
/// The slowest a lump of radius `r` knocks anybody down at: SNOW_FELL_SLOWEST for a snowball, less in proportion for a
/// bigger one (a lump of 0.55 m, 7 kg, leaves an arm at 1.3 m/s, and before 2.25 knocked one down for certain so).
fn snow_fell_slowest(r: f32) -> f32 {
    SNOW_FELL_SLOWEST * (SNOW_FELL_R / r.max(SNOW_FELL_R))
}
/// The dice for one lump hitting one person on one tick (0 to 1): the same every time the same play is run again.
fn snow_dice(tick: u64, lump: usize, actor: i32) -> f32 {
    let mut z = tick ^ (lump as u64).rotate_left(24) ^ (actor as u32 as u64).rotate_left(44) ^ 0x5EED_5A0B_A115_0225;
    z = z.wrapping_add(0x9E37_79B9_7F4A_7C15);
    z = (z ^ (z >> 30)).wrapping_mul(0xBF58_476D_1CE4_E5B9);
    z = (z ^ (z >> 27)).wrapping_mul(0x94D0_49BB_1331_11EB);
    z ^= z >> 31;
    (z >> 40) as f32 / (1u64 << 24) as f32
}
/// The shortest way from a lump's path this step (from `a` to `b`) to a standing body's axis (middle `q`, `half` to the
/// feet): sampled along the path, as a fast lump crosses a body in a step or two.
fn path_to_body(a: Vector, b: Vector, q: Vector, half: f32) -> f32 {
    let axis = half - crate::world::PLAYER_RADIUS;
    (0..=4)
        .map(|k| {
            let p = a + (b - a) * (k as f32 / 4.);
            let y = p.y.clamp(q.y - axis, q.y + axis);
            p.distance(Vector::new(q.x, y, q.z))
        })
        .fold(f32::MAX, f32::min)
}

fn snow_mass(r: f32) -> f32 {
    (42. * r * r * r).max(0.3)
}
/// The radii a lump of radius `r` broken on a blow falls into, biggest first (2.18.1). A snowball (under SNOW_SOFT)
/// only puffs: none. A bigger lump two to five, 2 + 10 (r - 0.2) on the average (0.25 m two or three, 0.45 m four or
/// five), each a share of the snow the one before it had times q: much alike for a small lump (q 0.85, snowballs),
/// the more unequal the bigger (q 0.5 for the biggest: a lump or two and some snowballs). Together SNOW_KEPT of it.
/// None smaller than a snowball one packs (SNOW_MIN). `chance` (two numbers in 0..1) picks the count between its two
/// nearest and the sizes a few per cent either way.
fn snow_pieces(r: f32, chance: [f32; 2]) -> Vec<f32> {
    if !(r >= SNOW_SOFT) {
        return vec![];
    }
    let r = r.min(SNOW_MAX);
    let n = ((2. + 10. * (r - 0.2) + chance[0]).floor() as usize).clamp(2, 5);
    let q = 0.85 - 0.35 * (r - SNOW_SOFT) / (SNOW_MAX - SNOW_SOFT);
    let shares: Vec<f32> = (0..n).map(|k| q.powi(k as i32) * (1. + 0.12 * (((chance[1] * 7.31 + k as f32 * 0.618) % 1.) - 0.5))).collect();
    let whole = shares.iter().sum::<f32>();
    shares.iter().map(|s| (r * (SNOW_KEPT * s / whole).cbrt() * 100.).round() / 100.).filter(|p| *p >= SNOW_MIN && *p < r).collect()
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
/// One metre cells index the actual faces. Averaging sampled heights across
/// the trestle edge used to put the snow halfway down to the creek.
#[derive(Clone, Default)]
pub struct SnowGrid {
    x0: f32,
    z0: f32,
    nx: usize,
    nz: usize,
    cells: Arc<Vec<Vec<u32>>>,
    faces: Arc<Vec<[[f32; 3]; 3]>>,
}
impl SnowGrid {
    fn heights(&self, x: f32, z: f32) -> impl Iterator<Item = f32> + '_ {
        let (i, j) = ((x - self.x0).floor(), (z - self.z0).floor());
        let ids = if i >= 0. && i < self.nx as f32 && j >= 0. && j < self.nz as f32 {
            self.cells[j as usize * self.nx + i as usize].as_slice()
        } else {
            &[]
        };
        ids.iter().filter_map(move |&id| {
            let [a, b, c] = self.faces[id as usize];
            let area = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2]);
            let u = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / area;
            let v = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / area;
            // Include seams shared by neighbouring triangles.
            (u >= -1e-5 && v >= -1e-5 && u + v <= 1.00001)
                .then(|| u * a[1] + v * b[1] + (1. - u - v) * c[1])
        })
    }
    pub fn top(&self, x: f32, z: f32) -> Option<f32> {
        self.heights(x, z).reduce(f32::max)
    }
}
/// Ground that is snow: a rectangle seen from above and the height of its top.
#[derive(Clone, Debug, Deserialize)]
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
    /// Lent to the prison mine as a lump of coal (prison_work.rs).
    Coal,
}
/// Stand runs only (2.25, knock-down rates by size measured in the real game): RED_STAND_SNOWBALLS="r1,r2,...:n" makes the
/// first n snowballs made of radius r1, the next n r2, and so on. Unset, as everywhere but the stand: SNOW_MIN.
fn snow_made_radius() -> f32 {
    static PLAN: std::sync::OnceLock<Option<(Vec<f32>, usize)>> = std::sync::OnceLock::new();
    static MADE: std::sync::atomic::AtomicUsize = std::sync::atomic::AtomicUsize::new(0);
    let plan = PLAN.get_or_init(|| {
        let v = std::env::var("RED_STAND_SNOWBALLS").ok()?;
        let (sizes, n) = v.split_once(':')?;
        Some((sizes.split(',').filter_map(|x| x.trim().parse().ok()).collect(), n.trim().parse().ok()?))
    });
    match plan {
        Some((sizes, n)) if !sizes.is_empty() && *n > 0 => {
            let k = MADE.fetch_add(1, std::sync::atomic::Ordering::Relaxed);
            sizes[(k / n).min(sizes.len() - 1)].clamp(SNOW_MIN, SNOW_MAX)
        }
        _ => SNOW_MIN,
    }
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
    /// First pose valid for this use of the pooled body.
    placed: u64,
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
    // Ticks before it may break, a piece just broken off a lump (SNOW_PIECE_GRACE).
    whole: u32,
    // Who held it last and for how many ticks it has been out of that hand: what one has just let go does
    // not knock oneself down (a lump drawn along comes on a step after its holder stops).
    holder: i32,
    loosed: u32,
    // A snowball thrown (2.30): it left a hand at SNOW_FLUNG or faster, not along the ground, and has hit nothing since.
    // The first thing it hits it bursts on, whatever that is and however slowly it comes (SNOW_FLUNG_BLOW).
    flung: bool,
    // An explicit throw or a direct sprint dive bursts into particles at any size.
    // A normal release can still be used to roll, stack or split a lump.
    shatter: bool,
    // (2.30, owner 20:16) A snowball let go out of a hand (thrown or not) and not yet come to rest: it bursts on a blow over
    // SNOW_LOOSE_BLOW (a fall from a hand). One just made at one's feet, a piece, one nudged along: not this.
    released: bool,
}
/// On the wire a lump is, `[radius in centimetres, state (0 stock, 1 loose, 2 packed),
/// snowman or -1, optional placement tick]`: the whole list goes to everybody whenever one of them grows a centimetre. Which
/// prop it is follows from its place in the list (`snow.first` + index).
impl Serialize for Lump {
    fn serialize<S: serde::Serializer>(&self, to: S) -> std::result::Result<S::Ok, S::Error> {
        let cm = (self.r * 100.).round() as i32;
        // Keep stock and initial map placements compact. They have no previous pose to invalidate.
        if self.placed == 0 {
            (cm, self.state as u8, self.man).serialize(to)
        } else {
            (cm, self.state as u8, self.man, self.placed).serialize(to)
        }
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
    // Impact in each victim's upright frame, measured from the feet.
    #[serde(skip_serializing_if = "std::collections::BTreeMap::is_empty")]
    anchors: std::collections::BTreeMap<i32, [f32; 3]>,
    /// How many pieces of it lie about as lumps (2.18.1): the client's burst flings crumbs then, not clods.
    pieces: u8,
    /// Who threw it (2.25; 0 unknown): the thrower's own client shows its hit.
    by: i32,
    /// Whom it knocked down (2.25): their clients show a heavier hit.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    down: Vec<i32>,
    #[serde(skip)]
    tick: u64,
}
/// What a flying lump did last (2.25): where it was, whom it touched, when, and whether that was told.
#[derive(Clone, Copy, Default)]
struct Trail {
    at: Vector,
    seen: u64,
    touched: i32,
    on: Vector,
    when: u64,
    told: bool,
    pace: Vector,
    /// Whom it knocked down this flight (2.25; 0 nobody): its puff says so.
    felled: i32,
    /// Whose glass it came off this flight (passives.rs; 0 nobody's): where it bursts then has caught not them.
    glass: i32,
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
    /// (2.36, passives.rs) Those that came off a glass, and how many there have been.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    chimes: Vec<Chime>,
    #[serde(skip)]
    chime: u32,
    #[serde(skip)]
    made: BTreeMap<i32, u64>,
    // The tick of the last puff (tidy.rs spaces its own out so that clients see each).
    #[serde(skip)]
    puffed: u64,
    // For each of the map's snowmen, for how long it has been gone.
    #[serde(skip)]
    gone: Vec<u32>,
    /// Snowballs that caught somebody, by thrower, since the room began (2.25: "меткий стрелок" for the host's scores).
    marks: BTreeMap<i32, u32>,
    /// Of those, the ones that knocked somebody down, by thrower (2.25).
    downs: BTreeMap<i32, u32>,
    /// The host's snow fight (SNOW_FELL_FIGHT): 0 off, 1 mild, 2 normal (as it begins), 3 wild.
    fight: u8,
    // The tick each player was last seen down; the tick each thrower last knocked somebody down; each lump and person
    // already rolled for (lump, actor -> tick: one roll a blow).
    #[serde(skip)]
    downed: BTreeMap<i32, u64>,
    #[serde(skip)]
    felled: BTreeMap<i32, u64>,
    #[serde(skip)]
    rolls: BTreeMap<(usize, i32), u64>,
    // Each lump's trail (by lump) and the tick each player was last pushed by one.
    #[serde(skip)]
    trails: Vec<Trail>,
    #[serde(skip)]
    nudged: BTreeMap<i32, u64>,
    // Those being pushed: the push and for how many ticks more.
    #[serde(skip)]
    pushes: BTreeMap<i32, (Vector, u32)>,
}

/// (2.41) Snow under a roof: half-metre cells of the map (x and z times 2, floored), each with its snow's height(s).
#[derive(Clone, Default)]
pub struct SnowRoofs {
    pub cells: std::collections::HashMap<(i32, i32), Vec<f32>>,
}
/// How far above or below a roofed cell's snow a foot still counts as on it (the client's SnowPrints.RoofReach).
pub const SNOW_ROOF_REACH: f32 = 0.75;
impl Map {
    /// The lumps as props, after the cups.
    fn lay_snow(&mut self) {
        self.first_lump = self.props.len();
        if self.snow.is_empty() {
            return;
        }
        let low = self.snow.iter().map(|g| g.top).fold(f32::MAX, f32::min) - 3.;
        // (The place of the 36th is a cup's, if there are cups to lay.)
        for i in 0..SNOW_LUMPS + usize::from(!self.third_drinks.is_empty()) {
            self.props.push(PropDef {
                kind: if i < SNOW_LUMPS { "snow_lump" } else { VACANT }.into(),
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
        self.props.iter().skip(self.first_lump).take_while(|p| p.kind == "snow_lump").count()
    }
    /// Snow near a world point, excluding roofs. This map query has no
    /// information about props or boards between that point and the snow.
    /// Moving balls use Room::snow_contact with the actual physics hit.
    pub fn snowy(&self, x: f32, foot: f32, z: f32) -> bool {
        self.snow_ground(x, foot, z) && !self.roofed(x, foot, z)
    }
    /// The ground that is snow, roofed over or not.
    pub fn snow_ground(&self, x: f32, foot: f32, z: f32) -> bool {
        let [ox, oy, oz] = self.origin;
        // The bridge and the bank below it can both be snow at the same x,z.
        let drift = self.drifts.heights(x - ox, z - oz).any(|y| (foot - oy - y).abs() < 0.2);
        self.snow_at(x, foot, z, drift)
    }
    fn snow_at(&self, x: f32, foot: f32, z: f32, drift: bool) -> bool {
        self.on_snow_field(x, foot, z, drift, 0.14)
    }
    fn on_snow_field(&self, x: f32, foot: f32, z: f32, drift: bool, flat_margin: f32) -> bool {
        let (lx, ly, lz) = (x - self.origin[0], foot - self.origin[1], z - self.origin[2]);
        self.snow.iter().any(|g| {
            lx >= g.min[0] && lx <= g.max[0] && lz >= g.min[1] && lz <= g.max[1]
                && (drift || (ly - g.top).abs() < flat_margin)
        }) && !self.icy(x, foot, z)
    }
    /// (2.41) Whether a point is on snow under a roof (the snow shed over the line, the south wing's eaves, the bridges
    /// over the creek, the station canopy's edge, the lodge, the greenhouse, the wrecked boxcar): no snow falls there, so
    /// none is packed or grows there. The same cells and the same reach as the client's SnowPrints.Covered, which
    /// leaves no mark there and offers no snowball (Server/data/snow_roofs.json).
    pub fn roofed(&self, x: f32, foot: f32, z: f32) -> bool {
        let (lx, ly, lz) = (x - self.origin[0], foot - self.origin[1], z - self.origin[2]);
        self.roofs.cells.get(&((lx * 2.).floor() as i32, (lz * 2.).floor() as i32)).is_some_and(|ys| ys.iter().any(|y| (ly - y).abs() < SNOW_ROOF_REACH))
    }
    pub(crate) fn lay_roofs(&mut self) {
        let data: Value = serde_json::from_slice(include_bytes!("../data/snow_roofs.json")).unwrap_or(Value::Null);
        let mut roofs = SnowRoofs::default();
        for c in data["cells"].as_array().into_iter().flatten() {
            if let (Some(x), Some(z), Some(y)) = (c[0].as_i64(), c[1].as_i64(), c[2].as_f64()) {
                roofs.cells.entry((x as i32, z as i32)).or_default().push(y as f32);
            }
        }
        self.roofs = roofs;
    }
    /// Index snow by its horizontal footprint once per map. Cloned maps
    /// share both the candidate lists and the immutable triangle data.
    pub(crate) fn lay_drifts(&mut self) {
        self.drifts = SnowGrid::default();
        let mut bounds = [f32::INFINITY, f32::INFINITY, f32::NEG_INFINITY, f32::NEG_INFINITY];
        let mut count = 0;
        for mesh in self.meshes.iter().filter(|m| m.snow) {
            count += mesh.vertices.len();
            if count > 400_000 || !mesh.vertices.iter().flatten().all(|v| v.is_finite()) {
                return;
            }
            for &[x, _, z] in &mesh.vertices {
                bounds = [bounds[0].min(x), bounds[1].min(z), bounds[2].max(x), bounds[3].max(z)];
            }
        }
        if count == 0 {
            return;
        }
        let [x0, z0, x1, z1] = bounds;
        let nx = (x1 - x0).floor() as usize;
        let nz = (z1 - z0).floor() as usize;
        if nx > 512 || nz > 512 {
            return;
        }
        let (nx, nz) = (nx + 1, nz + 1);
        let mut cells = vec![Vec::new(); nx * nz];
        let mut faces = Vec::new();
        let mut entries = 0;
        for mesh in self.meshes.iter().filter(|m| m.snow) {
            for t in &mesh.triangles {
                let (Some(&a), Some(&b), Some(&c)) = (mesh.vertices.get(t[0] as usize), mesh.vertices.get(t[1] as usize), mesh.vertices.get(t[2] as usize)) else { continue };
                let area = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2]);
                if area.abs() < 1e-6 {
                    continue;
                }
                let i0 = (a[0].min(b[0]).min(c[0]) - x0) as usize;
                let i1 = (a[0].max(b[0]).max(c[0]) - x0) as usize;
                let j0 = (a[2].min(b[2]).min(c[2]) - z0) as usize;
                let j1 = (a[2].max(b[2]).max(c[2]) - z0) as usize;
                // Bound the index even for a malformed map of overlapping faces.
                entries += (i1 - i0 + 1) * (j1 - j0 + 1);
                if entries > 4_000_000 {
                    return;
                }
                let id = faces.len() as u32;
                faces.push([a, b, c]);
                for j in j0..=j1 {
                    for i in i0..=i1 {
                        cells[j * nx + i].push(id);
                    }
                }
            }
        }
        self.drifts = SnowGrid { x0, z0, nx, nz, cells: Arc::new(cells), faces: Arc::new(faces) };
    }
}

impl Room {
    fn snow_new(map: &Map) -> Snow {
        let lumps = (0..map.lumps())
            .map(|i| Lump { prop: map.first_lump + i, r: SNOW_BASE, state: LumpState::Stock, placed: 0, man: -1, radius: SNOW_BASE, shaped: SNOW_BASE, idle: 0, rest: 0, pace: 0., was: Vector::ZERO, grounded: true, spent: 0, shoved: 0, apart: 0, whole: 0, holder: 0, loosed: 0, flung: false, shatter: false, released: false })
            .collect();
        Snow { first: map.first_lump, lumps, gone: vec![SNOW_RESPAWN_TICKS; map.snowmen.len()], fight: 2, ..Default::default() }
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
        // (Its rolls were for the blow it is gone on: made again, it is another lump.)
        self.snow.rolls.retain(|(l, _), _| *l != lump);
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) {
                p.grab = None;
            }
            if p.hand_prop.is_some_and(|(index, _)| index == prop) { p.hand_prop = None; }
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
        l.placed = 0;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = 0.;
        l.was = Vector::ZERO;
        l.grounded = true;
        l.shoved = 0;
        l.whole = 0;
        l.flung = false;
        l.shatter = false;
        l.released = false;
    }
    fn snow_loose(&mut self, lump: usize, velocity: Vector) {
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_linvel(velocity, true);
        let l = &mut self.snow.lumps[lump];
        if l.state == LumpState::Stock { l.placed = self.tick; }
        l.state = LumpState::Loose;
        l.man = -1;
        l.idle = 0;
        l.rest = 0;
        l.pace = velocity.length();
        l.was = velocity;
        // (Coming off a snowman it stood on something: only a fall from there counts as flying.)
        l.grounded = true;
        l.flung = false;
        l.shatter = false;
        l.released = false;
    }
    fn snow_fix(&mut self, lump: usize, at: Vector, man: usize) {
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        body.set_body_type(RigidBodyType::Fixed, true);
        body.set_translation(at, true);
        if snow_trace() {
            eprintln!("snow_trace tick {} lump {lump} fixed man {man} at {:.2?}", self.tick, at.to_array());
        }
        let l = &mut self.snow.lumps[lump];
        if l.state == LumpState::Stock { l.placed = self.tick; }
        l.state = LumpState::Packed;
        l.man = man as i32;
        l.rest = 0;
        l.idle = 0;
    }
    /// A lump out of stock; when there is none, the one that has lain about longest with nobody by.
    fn snow_take(&mut self) -> Option<usize> {
        let lump = self.snow_spare(&[], &[])?;
        if self.snow.lumps[lump].state != LumpState::Stock {
            self.snow_stock(lump);
        }
        Some(lump)
    }
    /// Which lump snow_take would take, none of `taken`; the lumps of `not` (broken this tick, in stock by now) only
    /// when there is nothing else at all.
    fn snow_spare(&self, not: &[usize], taken: &[usize]) -> Option<usize> {
        let lumps = &self.snow.lumps;
        let free = |i: &usize| !taken.contains(i);
        (0..lumps.len())
            .filter(free)
            .find(|i| lumps[*i].state == LumpState::Stock && !not.contains(i))
            .or_else(|| (0..lumps.len()).filter(free).filter(|i| !not.contains(i) && self.snow_lain(*i)).max_by_key(|i| lumps[*i].idle))
            .or_else(|| not.iter().copied().filter(free).find(|i| lumps[*i].state == LumpState::Stock))
    }
    /// Whether a lump lies about loose, untouched for long enough to be taken for another when the stock is out.
    fn snow_lain(&self, lump: usize) -> bool {
        let l = &self.snow.lumps[lump];
        l.state == LumpState::Loose && l.idle > 20 * TICK_HZ && self.prop_holders(l.prop).next().is_none()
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
        // (Out of stock; when the pieces of broken lumps have drawn it short, of what has lain about longest, as a snowball.)
        if (0..self.snow.lumps.len()).filter(|i| self.snow.lumps[*i].state == LumpState::Stock || self.snow_lain(*i)).count() < def.radii.len() {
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
        self.snow_burst(at, size, 0, Vector::ZERO, hit, 0);
        self.snow_by(0);
    }
    /// Those a lump caught (2.25): each counts for its thrower (`marks`) and is pushed a little along the way it came, by
    /// how much it carried (a stagger: SNOW_NUDGE_MOST at most, once in SNOW_NUDGE_EVERY). Nobody seated, riding, in a
    /// wing room or flying (none of those are caught at all), down or just knocked down, of a team on a quest, or with
    /// the ground falling away along the push. The push is the body's own velocity, as anything that hits a body leaves
    /// it (the on-foot step closes the gap from there): its client's prediction takes it from the state as any bump.
    fn snow_caught(&mut self, caught: Vec<(i32, i32, Vector, f32)>, knocked: &[(i32, Vector)]) {
        let tick = self.tick;
        for (actor, by, pace, mass) in caught {
            if by != 0 && by != actor {
                *self.snow.marks.entry(by).or_default() += 1;
                self.escape_snowed(actor);
            }
            if knocked.iter().any(|(a, _)| *a == actor)
                || self.activities.riding(&actor)
                || self.quest.teams.contains_key(&actor)
                || self.snow.nudged.get(&actor).is_some_and(|t| tick.saturating_sub(*t) < SNOW_NUDGE_EVERY)
            {
                continue;
            }
            let Some(p) = self.players.get(&actor) else { continue };
            if p.tumble.is_some() || p.seat.is_some() || p.wing.is_some() || p.role.flying {
                continue;
            }
            let flat = Vector::new(pace.x, 0., pace.z);
            let push = (mass * flat.length() * SNOW_NUDGE_SHARE / crate::world::BODY_MASS).min(SNOW_NUDGE_MOST);
            let Some(way) = flat.try_normalize() else { continue };
            if push < 0.05 {
                continue;
            }
            let body = p.body;
            let at = self.physics.bodies[body].translation();
            let feet = at.y - p.half();
            let ahead = at + way * 0.5;
            let collider = p.collider;
            let floor = self.physics.cast_ray(&Ray::new(ahead, Vector::NEG_Y), 3., true, QueryFilter::default().exclude_sensors().exclude_collider(collider));
            if floor.map_or(true, |(_, d)| ahead.y - d < feet - SNOW_NUDGE_LEDGE) {
                continue;
            }
            self.snow.pushes.insert(actor, (way * push, SNOW_NUDGE_TICKS));
            self.snow.nudged.insert(actor, tick);
            if snow_trace() {
                eprintln!("snow_trace tick {tick} nudge {actor} by {by} {push:.2} m/s way {:.2?}", way.to_array());
            }
        }
    }
    /// Whether lump `i` (radius `r`, going `v`, thrown by `by`, 0 nobody known) that has hit `actor` at `on` knocks them
    /// down (2.25): one roll a blow (the same lump and person are not rolled for again within a second), by the chance
    /// snow_fell_chance gives and the world's own dice. Never somebody down or up again less than SNOW_FELL_CALM ago,
    /// seated, riding, in a wing room, flying, of a team on a quest, or near a drop; a thrower knocks somebody down at
    /// most once in SNOW_FELL_THROWER_EVERY; never with the host's snow fight off. The way they go down, if so.
    fn snow_fell(&mut self, i: usize, actor: i32, by: i32, r: f32, v: Vector, on: Vector) -> Option<Vector> {
        let tick = self.tick;
        if actor == by || self.snow.rolls.get(&(i, actor)).is_some_and(|t| tick.saturating_sub(*t) < TICK_HZ as u64) {
            return None;
        }
        self.snow.rolls.insert((i, actor), tick);
        let fight = SNOW_FELL_FIGHT[(self.snow.fight as usize).min(3)];
        if fight <= 0.
            || self.snow.downed.get(&actor).is_some_and(|t| tick.saturating_sub(*t) < SNOW_FELL_CALM)
            || (by != 0 && self.snow.felled.get(&by).is_some_and(|t| tick.saturating_sub(*t) < SNOW_FELL_THROWER_EVERY))
            || self.activities.riding(&actor)
            || self.quest.teams.contains_key(&actor)
        {
            return None;
        }
        let p = self.players.get(&actor)?;
        if p.tumble.is_some() || p.seat.is_some() || p.wing.is_some() || p.role.flying {
            return None;
        }
        let body = &self.physics.bodies[p.body];
        let (q, half) = (body.translation(), p.half());
        let own = Vector::new(p.motor.state[4], body.linvel().y, p.motor.state[5]);
        // (Along the line from where it hit to the body's axis, at that height.)
        let axis = Vector::new(q.x, on.y.clamp(q.y - half, q.y + half), q.z);
        let line = (axis - on).try_normalize().or_else(|| v.try_normalize()).unwrap_or(Vector::Z);
        let pace = (v - own).dot(line).max(0.).min((v - own).length());
        let mut stance = fight;
        if on.y > q.y + half - 0.32 {
            stance *= SNOW_FELL_HEAD;
        }
        let facing = p.input.as_ref().map_or(f32::NAN, |inp| inp.yaw).to_radians();
        let ahead = Vector::new(facing.sin(), 0., facing.cos());
        if Vector::new(v.x, 0., v.z).try_normalize().is_some_and(|w| w.dot(ahead) > 0.5) {
            stance *= SNOW_FELL_BEHIND;
        }
        if Vector::new(own.x, 0., own.z).length() > 3.5 {
            stance *= SNOW_FELL_RUNNING;
        }
        if !p.grounded {
            stance *= SNOW_FELL_AIRBORNE;
        } else if p.crouched {
            stance *= SNOW_FELL_CROUCHED;
        }
        let chance = snow_fell_chance(r, pace, stance);
        let dice = snow_dice(tick, i, actor);
        let flat = Vector::new(v.x, 0., v.z).try_normalize().unwrap_or(Vector::new(line.x, 0., line.z).try_normalize().unwrap_or(Vector::Z));
        let down = dice < chance && !self.snow_near_drop(p.collider, q, q.y - half);
        if snow_trace() {
            eprintln!("snow_trace tick {tick} lump {i} r {r:.2} at {actor} by {by} pace {pace:.2} stance {stance:.2} chance {chance:.3} dice {dice:.3} down {down} wall {:.1}", crate::world::wall_ms());
        }
        if !down {
            return None;
        }
        if by != 0 {
            self.snow.felled.insert(by, tick);
            *self.snow.downs.entry(by).or_default() += 1;
        }
        self.snow.downed.insert(actor, tick);
        self.snow.trails[i].felled = actor;
        let shove = (SNOW_FELL_SHOVE + SNOW_FELL_SHOVE_PER * snow_mass(r) * pace).min(SNOW_FELL_SHOVE_MOST);
        Some(flat * shove + Vector::Y * 0.5)
    }
    /// Whether the ground falls away by more than SNOW_FELL_DROP_DEPTH anywhere within SNOW_FELL_DROP_NEAR of a body.
    fn snow_near_drop(&self, collider: ColliderHandle, at: Vector, feet: f32) -> bool {
        let filter = QueryFilter::default().exclude_sensors().exclude_collider(collider);
        (0..8).any(|k| {
            let a = k as f32 * std::f32::consts::FRAC_PI_4;
            [0.75, SNOW_FELL_DROP_NEAR].iter().any(|d| {
                let from = Vector::new(at.x + a.cos() * d, at.y, at.z + a.sin() * d);
                self.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 3., true, filter).map_or(true, |(_, t)| from.y - t < feet - SNOW_FELL_DROP_DEPTH)
            })
        })
    }
    /// The pushes going on: each body pushed goes at least the push's pace along it (what it does of its own on top
    /// is kept), as long as it lasts, while it is on its feet and nothing else has taken it (a seat, a ride, a fall).
    fn snow_push(&mut self) {
        let pushes = std::mem::take(&mut self.snow.pushes);
        for (actor, (push, left)) in pushes {
            let Some(p) = self.players.get(&actor) else { continue };
            if left == 0 || p.tumble.is_some() || p.seat.is_some() || p.wing.is_some() || self.activities.riding(&actor) {
                continue;
            }
            let b = &mut self.physics.bodies[p.body];
            let v = b.linvel();
            let way = push.normalize();
            let short = push.length() - v.dot(way);
            if short > 0. {
                b.set_linvel(v + way * short, true);
            }
            self.snow.pushes.insert(actor, (push, left - 1));
        }
    }
    /// The host sets the snow fight (2.25): 0 off (no knock-downs by snow), 1 mild, 2 normal, 3 wild.
    pub(crate) fn snow_fight(&mut self, actor: i32, level: u8) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        if level > 3 {
            return Err("invalid_snow_fight".into());
        }
        if self.snow.fight != level {
            self.snow.fight = level;
            self.revision += 1;
        }
        Ok(())
    }
    /// Whom the puff just told, of lump `lump`, knocked down (2.25), if anybody.
    fn snow_down(&mut self, lump: usize) {
        let felled = self.snow.trails.get_mut(lump).map_or(0, |t| std::mem::take(&mut t.felled));
        if let (Some(p), true) = (self.snow.puffs.last_mut(), felled != 0) {
            p.down = vec![felled];
        }
    }
    /// Who threw the puff just told (2.25).
    fn snow_by(&mut self, by: i32) {
        if let Some(p) = self.snow.puffs.last_mut() {
            p.by = by;
            let at = Vector::from_array(p.at);
            self.cat_snowed(at, by);
            self.fox_snowed(at, by);
        }
    }
    /// A puff of snow (`kind` 0) or a lump broken (`kind` 1 to 3, how hard, into `pieces`), told to clients.
    pub(crate) fn snow_burst(&mut self, at: Vector, size: f32, kind: u8, velocity: Vector, hit: Vec<i32>, pieces: u8) {
        self.fire_snow_burst(at, size); // (2.25: snow burst in a fire hisses and damps it)
        // A bell board beside the line rings (2.25, route.rs).
        let local = at - self.map.point([0., 0., 0.]);
        let thrown = self.activities.route.bursting.take();
        if let Some(i) = self.activities.route.burst(&self.map, local, crate::activities::Activities::clock(self.tick)) {
            eprintln!("route: bell board {i} rung by a burst at {:.2} {:.2} {:.2}", local.x, local.y, local.z);
            self.route_rung(thrown, i);
        } else if self.activities.route.balls > 0 && crate::route::near_board(&self.map, local) < 12. {
            eprintln!("route: a burst {:.1} m from a bell board, at {:.2} {:.2} {:.2}", crate::route::near_board(&self.map, local), local.x, local.y, local.z);
        }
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
        let anchors = hit.iter().filter_map(|actor| {
            let p = self.players.get(actor)?;
            let delta = at - self.physics.bodies[p.body].translation();
            let (sin, cos) = p.input.as_ref().map_or(0., |i| i.yaw).to_radians().sin_cos();
            Some((*actor, [cos * delta.x - sin * delta.z, delta.y + p.half(), sin * delta.x + cos * delta.z]))
        }).collect();
        self.snow.puffs.push(Puff { anchors, n: self.snow.serial, at: at.to_array(), size, kind, v: v.to_array(), hit, pieces, by: 0, down: Vec::new(), tick });
        self.revision += 1;
    }
    /// A lump broken on a blow falls into pieces (2.18.1): lumps of their own, set round where it broke and flung out
    /// from there the way the blow sent it (`away`: off what it came to), carrying on a little the way it went
    /// (`velocity`), each a little its own way and spinning. Each is put where nothing is (no wall, ground, person or
    /// thing, nor another piece) and in sight of where it broke (not through a wall or the ground); one that has no
    /// such place is not made. For a moment they neither break again (it was the one blow) nor knock anybody down,
    /// nor stick to anything for a while (they do not at once make a snowman where they fall, as a snowman's lumps
    /// knocked off do not). They come out of stock; when it is out, the longest-lain lumps are taken, as for a
    /// snowball, and last of all the broken lump itself (`not`: those broken this tick, in stock by now); with none of
    /// these, fewer pieces. The broken lump (`broken`) is in stock already. How many there are.
    fn snow_split(&mut self, broken: usize, at: Vector, size: f32, velocity: Vector, away: Vector, level: u8, not: &[usize]) -> u8 {
        // Its chance from the number its puff will have.
        let mut chance = (self.snow.serial + 1).wrapping_mul(2_654_435_761) ^ 0x9E37_79B9;
        let mut roll = move || {
            chance ^= chance << 13;
            chance ^= chance >> 17;
            chance ^= chance << 5;
            (chance & 0xFF_FFFF) as f32 / 16_777_216.
        };
        let sizes = snow_pieces(size, [roll(), roll()]);
        if sizes.is_empty() || !at.is_finite() {
            return 0;
        }
        let away = away.try_normalize().unwrap_or(Vector::Y);
        let side = (if away.y.abs() < 0.9 { Vector::Y } else { Vector::X }).cross(away).normalize();
        let other = away.cross(side);
        let carry = if velocity.is_finite() { clamp_length(velocity, 4.) * 0.5 } else { Vector::ZERO };
        // (Its collider is still where it broke until the next step, as are those of the others broken this tick, and the
        // pieces' where they lay before.)
        let mut stale: Vec<ColliderHandle> = not.iter().chain([&broken]).map(|l| self.props[self.snow.lumps[*l].prop].collider).collect();
        let first = roll() * std::f32::consts::TAU;
        let mut placed: Vec<(usize, Vector, f32)> = Vec::new();
        for (k, &p) in sizes.iter().enumerate() {
            let taken: Vec<usize> = placed.iter().map(|(l, ..)| *l).collect();
            let Some(lump) = self.snow_spare(not, &taken) else { break };
            let mut skip = stale.clone();
            skip.push(self.props[self.snow.lumps[lump].prop].collider);
            let ball = SharedShape::ball(p + 0.01);
            // Ways out over a cap round the way the blow sent it (a golden spiral, out to 75 degrees from it), each as far
            // as it is clear of walls and the ground ("never down": what broke on a wall does not throw its pieces into
            // the ground).
            let ways: Vec<(Vector, f32)> = (0..16)
                .map(|j| {
                    let (turn, tilt) = (first + (k * 7 + j) as f32 * 2.399_96, 1.31 * ((j as f32 + 0.5) / 16.).sqrt());
                    let mut way = away * tilt.cos() + (side * turn.cos() + other * turn.sin()) * tilt.sin();
                    if way.y < 0.15 {
                        way = Vector::new(way.x, 0.15, way.z).normalize();
                    }
                    let clear = self.physics.cast_ray(&Ray::new(at, way), 3. * size, true, QueryFilter::only_fixed().exclude_sensors().predicate(&|h, _| !stale.contains(&h))).map_or(f32::MAX, |(_, t)| t);
                    (way, clear)
                })
                .collect();
            // The nearest place to where it broke that is clear of everything and of the other pieces: from inside the
            // lump it was, further out if need be (packed as they may be, the pieces take more room than the lump did:
            // up to its own width from where it broke). The biggest go along the blow, the others round them.
            let mut spot = None;
            'out: for step in 0..12 {
                let reach = ((size - p) * 0.7).max(p * 0.8) + step as f32 * size * 0.12;
                for (way, clear) in &ways {
                    let centre = at + *way * reach;
                    if reach + p + 0.01 > *clear || placed.iter().any(|(_, q, s)| q.distance(centre) < p + s + 0.01) {
                        continue;
                    }
                    if self.physics.intersect_shape(Pose::from_translation(centre), ball.as_ref(), QueryFilter::default().exclude_sensors()).any(|(h, _)| !skip.contains(&h)) {
                        continue;
                    }
                    spot = Some((centre, *way));
                    break 'out;
                }
            }
            let Some((centre, way)) = spot else { continue };
            if self.snow.lumps[lump].state != LumpState::Stock {
                self.snow_stock(lump);
            }
            self.snow_size(lump, p);
            // Thrown off by the blow, the small the faster, the harder the blow the faster (a metre or two a second).
            let pop = (0.8 + 0.4 * level as f32) * (1.2 - 0.6 * p / size) * (0.85 + 0.3 * roll());
            let spin = Vector::new(roll() - 0.5, roll() - 0.5, roll() - 0.5).try_normalize().unwrap_or(Vector::X) * pop / p * 0.6;
            let v = carry + way * pop;
            let body = self.snow_body(lump);
            self.physics.bodies[body].set_position(Pose::from_translation(centre), true);
            self.snow_loose(lump, v);
            self.physics.bodies[body].set_angvel(spin, true);
            let (holder, loosed) = (self.snow.lumps[broken].holder, self.snow.lumps[broken].loosed);
            let l = &mut self.snow.lumps[lump];
            (l.whole, l.spent, l.apart, l.grounded, l.holder, l.loosed) = (SNOW_PIECE_GRACE, SNOW_PIECE_GRACE, 3 * TICK_HZ, false, holder, loosed);
            stale.push(self.props[self.snow.lumps[lump].prop].collider);
            placed.push((lump, centre, p));
        }
        if !placed.is_empty() {
            self.revision += 1;
        }
        placed.len() as u8
    }
    /// A player's lower capsule can touch a steep bank uphill of its centre. For that
    /// case measure the distance to the first surface along its normal.
    fn snow_underfoot(&self, p: &Player) -> bool {
        if !p.grounded {
            return false;
        }
        let at = self.physics.bodies[p.body].translation();
        let feet = at.y - p.half();
        if self.map.roofed(at.x, feet, at.z) {
            return false;
        }
        if self.map.snow_at(at.x, feet, at.z, false) {
            return true;
        }
        // Only the first hit can support the player. In particular the snow
        // ramp extends a little way *under* the solid gravel apron.
        let cap = Vector::new(at.x, feet + PLAYER_RADIUS, at.z);
        let filter = QueryFilter::default().exclude_collider(p.collider).exclude_sensors();
        self.physics.cast_ray_and_get_normal(&Ray::new(cap, Vector::NEG_Y), 0.8, true, filter).is_some_and(|(handle, hit)| {
            self.snow_surfaces.contains(&handle)
                // Distance from the feet to the slope along its normal.
                // Match the radius of the stock footing ball in Room::step.
                && hit.normal.y > 0.
                && (hit.time_of_impact - PLAYER_RADIUS).abs() * hit.normal.y <= 0.15
                && self.map.snow_at(at.x, feet, at.z, true)
        })
    }
    /// A snowball out of the snow at one's feet.
    fn snow_make(&mut self, actor: i32) -> Result<()> {
        // Aboard the train, out of the coach's snow crate (2.25, route_world.rs).
        if self.route_snow_make(actor)? {
            return Ok(());
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.seat.is_some() || p.tumble.is_some() || p.role.flying || p.wing.is_some_and(|w| !self.quest_snow_room(w)) || p.grab.is_some() || self.activities.riding(&actor) {
            return Err("busy".into());
        }
        let at = self.physics.bodies[p.body].translation();
        let feet = at.y - p.half();
        if !self.snow_underfoot(p) {
            return Err("no_snow_here".into());
        }
        if self.snow.made.get(&actor).is_some_and(|t| self.tick.saturating_sub(*t) < self.snow_make_ticks(actor)) {
            return Err("snow_cooldown".into());
        }
        let yaw = p.input.as_ref().map_or(0., |i| i.yaw).to_radians();
        let lump = self.snow_take().ok_or("no_snow_left")?;
        self.snow_size(lump, snow_made_radius());
        let body = self.snow_body(lump);
        let body = &mut self.physics.bodies[body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        // In front of its maker, at the height of a hand.
        body.set_position(Pose::from_translation(Vector::new(at.x + yaw.sin() * 0.62, feet + 0.95, at.z + yaw.cos() * 0.62)), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let l = &mut self.snow.lumps[lump];
        if l.state == LumpState::Stock { l.placed = self.tick; }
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
        self.snow.lumps[lump].shatter = false;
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
    pub(crate) fn snow_thrown(&mut self, prop: usize, thrower: Option<i32>) {
        let Some(lump) = self.snow.lumps.iter().position(|l| l.prop == prop) else { return };
        let velocity = self.physics.bodies[self.props[prop].body].linvel();
        let l = &mut self.snow.lumps[lump];
        l.was = velocity;
        l.pace = velocity.length();
        // Only prop_throw arms a guaranteed break. A full-size lump barely moves
        // on an E tap, so neither radius nor launch speed can identify this input.
        l.shatter = thrower.is_some();
        if let Some(actor) = thrower {
            l.holder = actor;
            l.loosed = 0;
            l.shoved = 0;
            l.whole = 0;
            if let Some(trail) = self.snow.trails.get_mut(lump) {
                *trail = Trail { at: self.physics.bodies[self.props[prop].body].translation(), seen: self.tick, ..Trail::default() };
            }
        }
        // Preserve the existing break thresholds for a swing or a drop without E.
        l.flung = l.radius < SNOW_SOFT && l.pace >= SNOW_FLUNG && !l.grounded;
        l.released = l.radius < SNOW_SOFT;
    }
    /// Use the same first solid as the grounding ray. The rolling allowance
    /// is for the ball's height above its support, never for buried snow.
    fn snow_contact(&self, at: Vector, r: f32, handle: ColliderHandle, y: f32, normal_y: f32) -> bool {
        let drift = self.snow_surfaces.contains(&handle);
        let gap = (at.y - y - r).abs();
        let tolerance = if drift { 0.2 } else { 0.14 };
        if normal_y <= 0. || gap >= tolerance {
            return false;
        }
        if !drift {
            // A loose plank or another ball is never part of a flat field.
            if self.physics.colliders[handle].parent().is_some() {
                return false;
            }
            // The garden paving shares the snow slab. Match SnowPrints.OnPaving
            // only on the slab itself, leaving the drifts over its edges soft.
            let x = (at.x - self.map.origin[0]).abs();
            let z = at.z - self.map.origin[2];
            if (x.min((x - 9.).abs()) < 0.86 && z < -14.04 && z > -26.63)
                || (x < 8.47 && z < -19.96 && z > -21.36) {
                return false;
            }
        }
        self.map.on_snow_field(at.x, y, at.z, drift, 0.001) && !self.map.roofed(at.x, y, at.z)
    }
    /// Landing on another lump cushions the blow without feeding growth.
    fn snow_lump_below(&self, lump: usize, at: Vector, r: f32) -> bool {
        self.snow.lumps.iter().enumerate().any(|(j, o)| {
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
        // Test the real rotating tumble collider after the solver. At this point
        // even a fast dive can already be stationary against a heavy snowball.
        let divers: Vec<_> = self.players.values()
            .filter(|p| p.tumble.is_some_and(|t| t.sprint_dive) && p.freeze.is_none())
            .map(|p| p.collider)
            .collect();
        let mut knocked: Vec<(i32, Vector)> = Vec::new();
        // (Who is down now, for SNOW_FELL_CALM; the rolls of over a second ago are done with.)
        for (a, .., down, _) in &people {
            if *down {
                self.snow.downed.insert(*a, tick);
            }
        }
        self.snow.rolls.retain(|_, t| tick.saturating_sub(*t) < TICK_HZ as u64);
        // (Which, where, its pace after the blow, the way the blow sent it, how hard, whom it caught, who threw it.)
        let mut gone: Vec<(usize, Vector, Vector, Vector, u8, Vec<i32>, i32)> = Vec::new();
        if self.snow.trails.len() != self.snow.lumps.len() {
            self.snow.trails.resize(self.snow.lumps.len(), Trail::default());
        }
        // (Whom a lump caught, who threw it, how it came and how heavy it was: each is pushed a little, 2.25.)
        let mut caught: Vec<(i32, i32, Vector, f32)> = Vec::new();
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
            let piece = self.snow.lumps[i].whole > 0;
            self.snow.lumps[i].whole = self.snow.lumps[i].whole.saturating_sub(1);
            match held.first() {
                Some(actor) => (self.snow.lumps[i].holder, self.snow.lumps[i].loosed, self.snow.lumps[i].flung, self.snow.lumps[i].released) = (*actor, 0, false, false),
                None => self.snow.lumps[i].loosed = self.snow.lumps[i].loosed.saturating_add(1),
            }
            let own = (self.snow.lumps[i].holder, self.snow.lumps[i].loosed < 2 * TICK_HZ);
            if !at.is_finite() {
                continue;
            }
            // The two PhysX shapes each have 1 cm of contact offset. A dive
            // counts only at the snowball, never just because Q was pressed.
            let impact_radius = self.snow.lumps[i].shaped + 0.02;
            if !divers.is_empty() && self.physics.intersect_shape(
                Pose::from_translation(at), &SharedShape::ball(impact_radius),
                QueryFilter::default().predicate(&|h, _| divers.contains(&h)),
            ).next().is_some() {
                self.snow.lumps[i].shatter = true;
                self.snow.trails[i] = Trail::default();
                gone.push((i, at, velocity, Vector::Y, 2, Vec::new(), 0));
                continue;
            }
            let thrown = self.snow.lumps[i].shatter;
            // Whom it touched on its way this step (2.25): a lump flying at somebody has hit them, whether it breaks on
            // them, flies on past them or drops off them whole. Once a flight; not its own thrower for two seconds.
            let tick = self.tick;
            let trail = &mut self.snow.trails[i];
            let from = if trail.seen + 1 == tick { trail.at } else { at };
            (trail.at, trail.seen) = (at, tick);
            if !held.is_empty() || tick.saturating_sub(trail.when) > 2 * TICK_HZ as u64 {
                trail.touched = 0;
                trail.felled = 0;
                trail.glass = 0;
            }
            if !held.is_empty() {
                self.snow.rolls.retain(|(l, _), _| *l != i);
            }
            let flying = !self.snow.lumps[i].grounded;
            if held.is_empty() && trail.touched == 0
                && (thrown || !piece && flying && self.snow.lumps[i].shoved == 0 && before.max(speed) > SNOW_HIT_PACE)
            {
                // (Flying at them: its pace toward them, theirs taken off; not one rolling along the ground, run into or
                // pushed along.)
                let near = people
                    .iter()
                    .filter(|(a, q, pace, down, _)| {
                        let to = Vector::new(q.x - from.x, 0., q.z - from.z).try_normalize().unwrap_or(Vector::ZERO);
                        !(own.1 && *a == own.0) && (thrown || !*down && (last - *pace).dot(to) > SNOW_HIT_PACE)
                    })
                    .map(|(a, q, _, _, half)| (*a, *q, *half, path_to_body(from, at, *q, *half)))
                    .filter(|(.., d)| *d < crate::world::PLAYER_RADIUS + self.snow.lumps[i].radius + SNOW_HIT_REACH)
                    .min_by(|a, b| a.3.total_cmp(&b.3));
                if let Some((actor, q, half, _)) = near {
                    // (Where on them: the height it came at, on the body's surface the side it came from.)
                    let y = ((from.y + at.y) / 2.).clamp(q.y - half + 0.1, q.y + half - 0.05);
                    let side = Vector::new(from.x - q.x, 0., from.z - q.z).try_normalize().unwrap_or(-last.try_normalize().unwrap_or(Vector::Z));
                    let pace = if last.length() > velocity.length() { last } else { velocity };
                    let trail = &mut self.snow.trails[i];
                    (trail.touched, trail.when, trail.told, trail.pace) = (actor, tick, false, pace);
                    trail.on = Vector::new(q.x, y, q.z) + side * crate::world::PLAYER_RADIUS;
                    if snow_trace() {
                        eprintln!("snow_trace tick {tick} lump {i} touches {actor} at {:.2} m/s wall {:.1}", pace.length(), crate::world::wall_ms());
                    }
                    // It may knock them down, by chance, this very step (2.25).
                    let on = self.snow.trails[i].on;
                    let by = if own.1 { own.0 } else { 0 };
                    if let Some(way) = self.snow_fell(i, actor, by, self.snow.lumps[i].radius, pace, on) {
                        knocked.push((actor, way));
                    }
                    // Off a glass: it has hit them as any other, and flies on.
                    if (thrown || self.snow.lumps[i].flung) && self.snow_chimes(i, actor, on) {
                        self.snow.trails[i].felled = 0;
                        caught.push((actor, by, pace, snow_mass(r)));
                        continue;
                    }
                }
            }
            // Whether it lies, rolls or slides on something now (what comes at the ground under it faster than a metre a
            // second is coming down on it, not rolling down a slope of it), and whether it did after the last step.
            let collider = self.props[prop].collider;
            // After a fast drop a small ball's centre can pass just inside the
            // floor for one tick. Start just above centre, keeping the same
            // bottom clearance, so the ray still meets the top of that floor.
            let origin = at + Vector::Y * SNOW_PROBE_LIFT;
            let support = self.physics.cast_ray_and_get_normal(
                &Ray::new(origin, Vector::NEG_Y), SNOW_PROBE_LIFT + r * 1.25 + 0.05, true,
                QueryFilter::default().exclude_sensors().exclude_collider(collider),
            );
            let grounded = support.is_some_and(|(_, hit)| velocity.dot(hit.normal) > -1.);
            let on_snow = support.is_some_and(|(handle, hit)| {
                self.snow_contact(at, r, handle, origin.y - hit.time_of_impact, hit.normal.y)
            });
            let aloft = !std::mem::replace(&mut self.snow.lumps[i].grounded, grounded);
            // Rolled over snow, it grows.
            let flat = Vector::new(velocity.x, 0., velocity.z).length();
            // (Not while somebody is lifting it: a lump too heavy to come clear of the ground at once would grow
            // heavier still under the hand. Drawn along with the hand held low, it grows as when pushed.)
            let lifted = held.iter().any(|a| self.players.get(a).and_then(|p| p.input.as_ref()).and_then(|i| i.pull).is_some_and(|pull| pull[1] > at.y + 0.25));
            if !thrown && flat > 0.25 && r < SNOW_MAX && !lifted && grounded && on_snow {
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
            let soft = below && (on_snow || self.snow_lump_below(i, at, r));
            let needed = snow_break_pace(r, soft);
            let rolled = !aloft && before < SNOW_ROLL;
            // Run into or pushed on by somebody (it gained pace with somebody up against it), it is not thrown for a
            // second, and does not knock its pusher down as one just let go does not its holder: squeezed between a
            // runner and a wall the physics can send it off faster than they run, back at them.
            let mut own = own;
            if !thrown && held.is_empty() && speed > before && blow.length() > SNOW_SHOVE * dt {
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
            // (2.30) A thrown snowball bursts on the first thing it meets: anything that takes more than SNOW_FLUNG_BLOW off
            // its pace at once (a wall, the ground, the ice, a prop, another lump, the train), coming down on something, or
            // somebody it touched this step. However slowly it came: nothing of it is left whole.
            let touched_now = self.snow.trails[i].touched != 0 && self.snow.trails[i].when == tick;
            let snowball = r < SNOW_SOFT && !shoved && self.snow.lumps[i].released;
            // (once on the ground, having come down whole, it is a snowball lying there or rolling along: what happens to it
            // later is as for any other)
            if self.snow.lumps[i].released && held.is_empty() && !aloft && grounded && self.snow.lumps[i].loosed > 2 {
                self.snow.lumps[i].released = false;
            }
            // A slow graze may barely change velocity. Check the actual surfaces
            // within the solver margin, ignoring the thrower and triggers.
            let impact = thrown && (touched_now || {
                let thrower = self.players.get(&own.0).map(|p| p.collider);
                self.physics.intersect_shape(
                    Pose::from_translation(at), &SharedShape::ball(impact_radius),
                    QueryFilter::default().exclude_collider(collider).exclude_sensors()
                        .predicate(&|h, _| Some(h) != thrower),
                ).next().is_some()
            });
            let flung_hit = impact || !thrown && held.is_empty()
                && self.snow.lumps[i].loosed >= 2
                && (self.snow.lumps[i].flung && (blow.length() > SNOW_FLUNG_BLOW || aloft && grounded || touched_now) || snowball && aloft && below && blow.length() > SNOW_LOOSE_BLOW);
            if snow_trace() && flung_hit && !(before > needed && stopped) {
                eprintln!("snow_trace tick {} lump {i} r {r:.2} thrown snowball hits at {before:.2} m/s blow {:.2} touched {touched_now} at {:.2?}", self.tick, blow.length(), at.to_array());
            }
            if held.is_empty() && !piece && (flung_hit || !thrown && !rolled && !shoved && before > needed && stopped) {
                // (Thrown at somebody, it bursts on them, where it touched them: not on past them.)
                let at = if flung_hit && touched_now { self.snow.trails[i].on } else { at };
                // How hard, as the stock game grades a break (light, medium, heavy at 3, 4 and 5 of its measure).
                let level = 1 + (before > needed * 4. / 3.) as u8 + (before > needed * 5. / 3.) as u8;
                // It caught whoever is nearest, if anybody is that near: one lump, one person. Come down on
                // something, only somebody it came down on.
                let away = |q: &Vector| Vector::new(q.x - at.x, 0., q.z - at.z).length();
                // (Never its own thrower, just let go of it: one's own ball breaking at one's feet has caught nobody.)
                let mut hit: Vec<i32> = people
                    .iter()
                    .filter(|(a, ..)| !(own.1 && *a == own.0) && *a != self.snow.trails[i].glass)
                    .filter(|(_, q, _, _, half)| if below { away(q) < r + 0.3 && (q.y + half - (at.y - r)).abs() < 0.3 } else { away(q) < r + 0.55 && (q.y - at.y).abs() < half + r + 0.25 })
                    .min_by(|a, b| away(&a.1).total_cmp(&away(&b.1)))
                    .map(|(a, ..)| *a)
                    .into_iter()
                    .collect();
                // (One that touched somebody on its way and breaks beyond them a moment later caught them, 2.25.)
                let trail = &mut self.snow.trails[i];
                if hit.is_empty() && trail.touched != 0 && !trail.told && tick - trail.when <= TICK_HZ as u64 / 2 {
                    hit.push(trail.touched);
                }
                if !hit.is_empty() {
                    trail.told = true;
                    let by = if own.1 { own.0 } else { 0 };
                    caught.extend(hit.iter().filter(|a| **a != by || by == 0).map(|a| (*a, by, if last.length() > 0.1 { last } else { velocity }, snow_mass(r))));
                }
                // Whom it broke on it may knock down, by chance (2.25; one roll a blow: not again if it was rolled for
                // as it touched them).
                for (actor, .., down, _) in people.iter().filter(|(a, ..)| hit.contains(a)) {
                    if !*down && !(own.1 && *actor == own.0) {
                        if let Some(way) = self.snow_fell(i, *actor, if own.1 { own.0 } else { 0 }, r, last, at) {
                            knocked.push((*actor, way));
                        }
                    }
                }
                let away = if blow.length() > 0.1 { blow } else { -last };
                gone.push((i, at, velocity, away, level, hit, if own.1 { own.0 } else { 0 }));
                continue;
            }
            // A heavy one that comes at somebody knocks them down; flying at them hard enough to break, it breaks
            // on them as they go (the stock game's knock-down is a break of what hit them), where one rolled at
            // them stays whole.
            // (2.25: by chance, snow_fell. Flying, any lump of SNOW_SOFT and up; rolled along the ground, one carrying
            // SNOW_KNOCK as before.)
            if self.snow.lumps[i].spent == 0 && !piece && r >= SNOW_SOFT && speed > snow_fell_slowest(r) && (aloft || snow_mass(r) * speed > SNOW_KNOCK) {
                let mut struck = Vec::new();
                for (actor, q, _, down, half) in &people {
                    let to = Vector::new(q.x - at.x, 0., q.z - at.z);
                    if *down || held.contains(actor) || (own.1 && *actor == own.0) || to.length() > r + 0.45 || (q.y - at.y).abs() > half + r || to.dot(velocity) <= 0. {
                        continue;
                    }
                    let Some(way) = self.snow_fell(i, *actor, if own.1 { own.0 } else { 0 }, r, velocity, at) else { continue };
                    knocked.push((*actor, way));
                    self.snow.lumps[i].spent = TICK_HZ;
                    struck.push(*actor);
                }
                let needed = snow_break_pace(r, false);
                if snow_trace() && !struck.is_empty() {
                    eprintln!("snow_trace tick {} lump {i} r {r:.2} knocks {struck:?} down at {speed:.2} m/s aloft {aloft} shoved {shoved} needs {needed:.2} at {:.2?}", self.tick, at.to_array());
                }
                if !struck.is_empty() && held.is_empty() && !shoved && !piece && aloft && speed > needed {
                    let level = 1 + (speed > needed * 4. / 3.) as u8 + (speed > needed * 5. / 3.) as u8;
                    // (Its pieces come back off whom it broke on, and up.)
                    let back = people.iter().filter(|(a, ..)| struck.contains(a)).map(|(_, q, ..)| Vector::new(at.x - q.x, 0., at.z - q.z)).fold(Vector::ZERO, |s, w| s + w);
                    let away = back.try_normalize().unwrap_or(-velocity) + Vector::Y * 0.6;
                    self.snow.trails[i].told = true;
                    gone.push((i, at, velocity * 0.4, away, level, struck, if own.1 { own.0 } else { 0 }));
                    continue;
                }
            }
            // How long it has lain (snow_take takes the longest lain when the stock is out). Lain untouched a
            // minute, it melts away: tidy.rs.
            let l = &mut self.snow.lumps[i];
            l.idle = if held.is_empty() && speed < 0.05 { l.idle + 1 } else { 0 };
            // Let go on the snow it does not roll far, and lying there it sits in it: what is set down on it or
            // leans against it does not send it off (one could not build on a lump that rolled away from under
            // the next). Somebody walking into it still rolls it along. On the ice it slides on further (SNOW_ON_ICE).
            let on_ice = !on_snow && grounded && self.map.icy(at.x, at.y - r, at.z);
            if held.is_empty() && flat > 0.02 && (on_snow || on_ice) {
                let keep = (if on_ice { SNOW_ON_ICE } else if flat < 0.5 { SNOW_STICK } else { SNOW_DRAG }).powf(dt / SNOW_DRAG_SPAN);
                let body = &mut self.physics.bodies[self.props[prop].body];
                let (v, w) = (body.linvel(), body.angvel());
                body.set_linvel(Vector::new(v.x * keep, v.y, v.z * keep), false);
                body.set_angvel(w * keep, false);
            }
            // Set on a bigger one and let go, it sticks there: snow sticks to snow. It need not lie still nor
            // dead on the middle (a ball let go on a ball is rolling off it at once); it has to be on the upper
            // part of the other and not flying.
            let mut under: Option<(usize, Vector)> = None;
            // Let go out of a hand this very step (the first step out of it): set down, not knocked off. It may stick
            // even within the three seconds after it was taken off a snowman (`apart`: what falls off one does not
            // make another where it lands; a head lifted and set straight back is put there on purpose).
            let set_down = self.snow.lumps[i].holder != 0 && self.snow.lumps[i].loosed == 1;
            if !thrown && held.is_empty() && speed < 1.2 && (self.snow.lumps[i].apart == 0 || set_down) {
                for j in 0..self.snow.lumps.len() {
                    let o = &self.snow.lumps[j];
                    // (Nor on one that has broken this tick and goes back to stock below.)
                    if j == i || o.state == LumpState::Stock || o.radius < r * 0.95 || gone.iter().any(|g| g.0 == j) {
                        continue;
                    }
                    if o.state == LumpState::Loose && (o.shatter || self.prop_holders(o.prop).next().is_some() || o.pace > 0.2) {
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
            // Let go out of a hand right there (this is the first step out of it), it sticks at once: the hand
            // set it down, the one who did sees it stay where it was let go (NativeProps.Hand pins it) and the
            // snowman should be dressed with it then, not after it has lain a fifth of a second. What only
            // rolls or falls onto another still has to lie on it SNOW_PACK_TICKS first.
            if let Some((j, other)) = under.filter(|_| set_down || l.rest >= SNOW_PACK_TICKS) {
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
        // Into stock, all of them first: a piece of one is not another broken this tick, unless nothing else is left.
        let broke: Vec<usize> = gone.iter().map(|g| g.0).collect();
        let sizes: Vec<_> = broke.iter().map(|&i| {
            let lump = &self.snow.lumps[i];
            (lump.radius, lump.shatter)
        }).collect();
        for lump in &broke {
            self.snow_stock(*lump);
        }
        // A lump that touched somebody and has not broken on them since: a puff of its snow on them (2.25).
        let tick = self.tick;
        for i in 0..self.snow.lumps.len() {
            let t = self.snow.trails[i];
            if t.touched == 0 || t.told || tick - t.when < SNOW_HIT_TELL || broke.contains(&i) {
                continue;
            }
            self.snow.trails[i].told = true;
            let (r, by) = (self.snow.lumps[i].radius, if self.snow.lumps[i].loosed < 2 * TICK_HZ { self.snow.lumps[i].holder } else { 0 });
            self.snow_burst(t.on, r * 0.8, 0, t.pace * 0.3, vec![t.touched], 0);
            self.snow_by(by);
            self.snow_down(i);
            if t.touched != by {
                caught.push((t.touched, by, t.pace, snow_mass(r)));
            }
        }
        for ((lump, at, velocity, away, level, hit, by), (size, shatter)) in gone.into_iter().zip(sizes) {
            let pieces = if shatter { 0 } else { self.snow_split(lump, at, size, velocity, away, level, &broke) };
            if snow_trace() {
                eprintln!("snow_trace tick {} lump {lump} r {size:.2} broke at {:.2?} into {pieces} pieces", self.tick, at.to_array());
            }
            self.activities.route.bursting = Some(self.snow.lumps[lump].prop);
            self.snow_burst(at, size, level, velocity, hit, pieces);
            self.snow_by(by);
            self.snow_down(lump);
        }
        self.snow_caught(caught, &knocked);
        self.snow_push();
        // A snowman is broken by whoever runs or falls into it, and by anything thrown at it hard.
        // (Which, where, how its lumps go, from which lump up: 0 all of it.)
        let mut broken: Vec<(usize, Vector, Vector, usize)> = Vec::new();
        for m in 0..self.snow.men.len() {
            let Some(stack) = self.snow.men[m].clone() else { continue };
            'lumps: for (place, lump) in stack.lumps.iter().enumerate() {
                let r = self.snow.lumps[*lump].radius;
                let at = self.physics.bodies[self.snow_body(*lump)].translation();
                for (_, q, pace, down, half) in &people {
                    let to = Vector::new(at.x - q.x, 0., at.z - q.z);
                    let toward = to.try_normalize().map_or(0., |n| n.dot(*pace));
                    if to.length() < r + 0.40 && (q.y - at.y).abs() < half + r && toward > if *down { 1.2 } else { SNOW_SMASH_PACE } {
                        if snow_trace() {
                            eprintln!("snow_trace tick {} snowman {m} run into at {:.2?} pace {:.2?} down {down}", self.tick, at.to_array(), pace.to_array());
                        }
                        broken.push((m, at, *pace * 0.55 + Vector::Y * 1.2, 0));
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
                    if q.distance(at) < reach + 0.06 && v.length() > SNOW_SMASH_THROWN && (at - q).dot(v) > 0. && self.prop_holders(k).next().is_none() && !self.map.props[k].kind.starts_with("snowman_") {
                        // (A snowman's own dressing, put on it, does not knock it down: 2.25's «Снеговик».)
                        if snow_trace() {
                            eprintln!("snow_trace tick {} snowman {m} hit by prop {k} ({}) at {:.2?} v {:.2?}", self.tick, self.map.props[k].kind, q.to_array(), v.to_array());
                        }
                        // A lump of snow by chance (2.25), one roll a blow; the top one only that lump.
                        let thrown = self.snow.lumps.iter().position(|l| l.prop == k);
                        let top = place + 1 == stack.lumps.len() && place > 0;
                        if let Some(t) = thrown {
                            let key = (k, -(m as i32) - 1);
                            if self.snow.rolls.contains_key(&key) {
                                continue;
                            }
                            self.snow.rolls.insert(key, self.tick);
                            let pace = v.dot((at - q).try_normalize().unwrap_or(Vector::ZERO)).max(0.);
                            // The host's snow fight setting is about players only (owner, 2.25): snowmen come apart the same at every level.
                            let chance = snow_fell_chance(self.snow.lumps[t].radius, pace, if top { SNOW_TOPPLE_HEAD } else { SNOW_TOPPLE_BODY });
                            let dice = snow_dice(self.tick, k, -(m as i32) - 1);
                            if snow_trace() {
                                eprintln!("snow_trace tick {} snowman {m} lump {place} hit by r {:.2} at {pace:.2} chance {chance:.3} dice {dice:.3}", self.tick, self.snow.lumps[t].radius);
                            }
                            if dice >= chance {
                                continue;
                            }
                        }
                        broken.push((m, at, v * 0.5 + Vector::Y * 1.0, if top && thrown.is_some() { place } else { 0 }));
                        break 'lumps;
                    }
                }
            }
        }
        for (man, at, velocity, from) in broken {
            if self.snow.men[man].is_some() {
                self.snow_part(man, from, velocity);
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
        for _ in 0..crate::ticks(2.) {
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
    fn a_recycled_snowball_requires_a_new_pose_and_forgets_the_old_hand() {
        let mut r = field(1, OPEN);
        let at = r.map.point([-30., 1., -30.]);
        let slot = set_down(&mut r, 0.3, at);
        let prop = r.snow.lumps[slot].prop;
        let before = r.tick;
        assert_eq!(json!(&r.snow.lumps[slot]), json!([30, 1, -1, before]));
        r.players.get_mut(&1).unwrap().hand_prop = Some((prop, before));
        r.snow_stock(slot);
        assert!(r.players[&1].hand_prop.is_none());
        assert_eq!(json!(&r.snow.lumps[slot])[1], 0);
        r.step();
        assert_eq!(set_down(&mut r, 0.12, at + Vector::X), slot);
        assert_eq!(json!(&r.snow.lumps[slot]), json!([12, 1, -1, before + 1]));
    }
    #[test]
    fn packing_follows_the_players_footing_on_the_campfire_bank_and_snowy_places() {
        let mut r = field(1, OPEN);
        let body = r.players[&1].body;
        for [x, y, z] in [
            [-6.656, 1.127, 22.281], [-6.6, 0.8, 22.4], [-6.6, 0.8, 22.5],
            [-22.5, 0.478, -63.25], // belfry knoll
            [-39.5, 3.09, -63.6],   // grotto shell
            [-39.1938, 0.19, 19.0076], // lodge drift
        ] {
            r.players.get_mut(&1).unwrap().footing = None;
            r.physics.bodies[body].set_translation(r.map.point([x, y + 1., z]), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            for _ in 0..crate::ticks(3.) {
                r.step();
            }
            assert!(r.players[&1].grounded, "no footing at {x}, {z}");
            let at = r.physics.bodies[body].translation();
            assert!((at.x - r.map.origin[0] - x).abs() < 0.1 && (at.z - r.map.origin[2] - z).abs() < 0.1);
            r.players.get_mut(&1).unwrap().grounded = false;
            assert_eq!(r.action(1, Action::SnowMake).unwrap_err(), "no_snow_here");
            r.players.get_mut(&1).unwrap().grounded = true;
            r.action(1, Action::SnowMake).unwrap_or_else(|e| panic!("packing at {x}, {z}: {e}"));
        }
    }
    #[test]
    fn packing_works_on_the_station_snow_but_stays_off_the_rink_crossing_shelter_and_tracks() {
        for point in [[17., -25.], [17., -29.], [20.7, -31.8], [25.85, -32.], [26.55, -42.], [32.5, -35.], [33.4, -50.]] {
            let mut r = field(1, point);
            let p = &r.players[&1];
            assert!(p.grounded, "{point:?}");
            let at = r.physics.bodies[p.body].translation();
            assert!(r.map.snowy(at.x, at.y - p.half(), at.z), "rolling at {point:?}");
            r.action(1, Action::SnowMake).unwrap_or_else(|e| panic!("packing at {point:?}: {e}"));
        }
        for point in [[2., -50.], [17., -20.34], [17.2, -31.6], [26.55, -19.], [27.95, -42.], [29.65, -30.]] {
            let mut r = field(1, point);
            let p = &r.players[&1];
            assert!(p.grounded);
            let at = r.physics.bodies[p.body].translation();
            assert!(!r.map.snowy(at.x, at.y - p.half(), at.z), "bare at {point:?}");
            assert_eq!(r.action(1, Action::SnowMake).unwrap_err(), "no_snow_here", "{point:?}");
        }
    }
    #[test]
    fn the_first_surface_at_the_winterglass_ramps_decides_whether_a_ball_finds_snow() {
        let room = field(1, OPEN);
        // On the southeast ramp the timber is only 15 mm above the snow.
        for (point, snow) in [
            ([9.6, 3.625, -35.62], false), ([7.5, 4.587, -31.5], false),
            ([2.8, 4.806, -30.], true), ([-9., 4.089, -33.5], true),
            ([0., 3.843, -36.5], true), ([10., 4.224, -30.1], true),
        ] {
            let ground = room.map.point(point);
            for radius in [0.1, 0.6] {
                let centre = ground + Vector::Y * radius;
                let origin = centre + Vector::Y * SNOW_PROBE_LIFT;
                let (handle, hit) = room.physics.cast_ray_and_get_normal(
                    &Ray::new(origin, Vector::NEG_Y), SNOW_PROBE_LIFT + radius * 1.25 + 0.05, true,
                    QueryFilter::default().exclude_sensors(),
                ).unwrap();
                let y = origin.y - hit.time_of_impact;
                assert!((ground.y - y).abs() < 0.005, "{point:?} support at {y}");
                assert_eq!(room.snow_contact(centre, radius, handle, y, hit.normal.y), snow, "{point:?}, r={radius}");
            }
        }
    }

    #[test]
    fn rolling_on_wood_does_not_gather_the_snow_underneath() {
        // Both the boards of the lodge and the loose plank lying on them are within
        // 14 cm of the plain. Neither location is excluded by the map's roof mask.
        let roll = |at: [f32; 3], direction: Vector, on_plank: bool| {
            let mut r = field(1, OPEN);
            let radius = 0.12;
            let centre = r.map.point(at) + Vector::Y * (radius + 0.005);
            let lump = set_down(&mut r, radius, centre);
            let body = r.snow_body(lump);
            let prop = r.snow.lumps[lump].prop;
            for _ in 0..10 { r.step(); }
            let start = lump_at(&r, lump);
            let before = r.snow.lumps[lump].radius;
            r.physics.bodies[body].set_linvel(direction * 2., true);
            r.physics.bodies[body].set_angvel(Vector::Y.cross(direction) * (2. / radius), true);
            for _ in 0..18 {
                r.step();
                let now = lump_at(&r, lump);
                let filter = QueryFilter::default().exclude_sensors().exclude_collider(r.props[prop].collider);
                let (h, hit) = r.physics.cast_ray_and_get_normal(&Ray::new(now, Vector::NEG_Y), 0.25, true, filter).unwrap();
                let floor = now.y - hit.time_of_impact;
                assert!(!r.map.roofed(now.x, floor, now.z));
                assert!((floor - centre.y + radius + 0.005).abs() < 0.012, "{at:?} support at {floor}");
                if on_plank {
                    assert!(r.props.iter().enumerate().any(|(j, p)| p.collider == h && r.map.props[j].kind == "plank"));
                }
            }
            let travel = (lump_at(&r, lump) - start).dot(direction);
            assert!(travel > 0.25, "{at:?} moved only {travel}");
            r.snow.lumps[lump].radius - before
        };
        let plain = roll([37., -0.31, -29.], Vector::Z, false);
        // These three walks sit only 3, 5.5 and 9 cm above the snowy pitches.
        for board in [[0., 5.52, -31.5], [-10.15, 4.595, -31.5], [0., 4.38, -38.5]] {
            assert_eq!(roll(board, Vector::X, false), 0., "gained snow on {board:?}");
        }
        assert_eq!(roll([0.28, 0., -16.6], Vector::Z, false), 0., "gained snow on paving");
        let floor = roll([-42.12, -0.265, 16.02], Vector::Z, false);
        let plank = roll([-41.63, -0.205, 16.6], Vector::new(0.156434, 0., 0.987688), true);
        assert!(plain > 0.005, "only gained {plain} on open snow");
        assert_eq!((floor, plank), (0., 0.), "gained snow through wood");
    }

    #[test]
    fn trestle_snow_is_separate_from_the_creek_bank_below() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let (x, z) = (-36.815388, -31.929947);
        let top = map.drifts.top(x, z).unwrap();
        assert!((top - 4.12726).abs() < 0.002);
        let bank = -0.19216;
        assert!(map.drifts.heights(x, z).any(|y| (y - bank).abs() < 0.002));
        for y in [top, bank, 2.] {
            let p = map.point([x, y, z]);
            assert_eq!(map.snow_ground(p.x, p.y, p.z), y != 2.);
        }
    }

    #[test]
    fn exposed_banks_take_snow_but_the_observatory_tiles_and_roof_walk_stay_dry() {
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        for (x, y, z, soft) in [
            (13.32, 0.10, -7.85, true), (20.75, 0.10, -7.77, true),
            (20.64, 0.10, -13.79, true), (13.32, 0.10, -13.8, true),
            (14., 0., -8.75, false), (20., 0., -12.7, false),
            (31.05, 0.06, -27., true),       // Outer Frostline shoulder
            (-16.875, 2.443, -60.125, true), // Glasswater moraine
            (-27.125, -0.225, -28.375, true), // Frosted creek
            (-10., 4., -34., true), (0., 3.73, -41., true),
            (-10., 4.595, -31.5, false), (0., 4.38, -39.01, false),
        ] {
            map.arrivals[0] = [x, y + 0.91, z];
            let mut room = Room::new("surface".into(), Arc::new(map.clone()), 1).unwrap();
            room.open = true;
            room.join(1, "guest".into()).unwrap();
            for _ in 0..crate::ticks(2.) {
                room.step();
            }
            let player = &room.players[&1];
            let feet = room.physics.bodies[player.body].translation().y - player.half() - map.origin[1];
            assert!(player.grounded && (feet - y).abs() < 0.18, "feet {feet} near {x},{y},{z}");
            let result = room.action(1, Action::SnowMake);
            if soft {
                result.unwrap_or_else(|e| panic!("packing at {x},{z}: {e}"));
            } else {
                assert_eq!(result.unwrap_err(), "no_snow_here", "{x},{z}");
            }
        }
    }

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
    /// (2.41) The client's verdict (SnowPrints.Covered, from the data it ships with) for every snow cell of the probe's
    /// half-metre audit grid that it calls roofed: `ix,iz,y` (tests/data/snow_roofs_client.txt, written by the steps audit).
    fn client_roofed() -> Vec<(i32, i32, f32)> {
        include_str!("../tests/data/snow_roofs_client.txt").lines().filter_map(|l| {
            let mut f = l.split(',').map(str::trim);
            Some((f.next()?.parse().ok()?, f.next()?.parse().ok()?, f.next()?.parse().ok()?))
        }).collect()
    }
    #[test]
    fn the_world_packs_no_snow_where_the_client_says_it_lies_under_a_roof_and_vice_versa() {
        let m = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let client = client_roofed();
        let cells: std::collections::HashSet<(i32, i32)> = client.iter().map(|c| (c.0, c.1)).collect();
        assert!(client.len() > 400, "the client calls {} cells roofed", client.len());
        // Every cell the client calls roofed: the world refuses it (and it is a cell of the shared data).
        for &(ix, iz, y) in &client {
            let at = m.point([(ix as f32 + 0.5) * 0.5, y, (iz as f32 + 0.5) * 0.5]);
            assert!(m.roofed(at.x, at.y, at.z) && !m.snowy(at.x, at.y, at.z), "client roofed, world not: {ix},{iz} at {y}");
        }
        // Every cell the world calls roofed is one the client calls roofed.
        for (&(ix, iz), ys) in &m.roofs.cells {
            assert!(cells.contains(&(ix, iz)), "world roofed, client not: {ix},{iz} at {ys:?}");
        }
        // And on a half-metre grid over the whole estate, at the height of each snow there: the open snow stays snow.
        let (mut open, mut roofed) = (0, 0);
        for ix in (m.bounds[0] * 2.) as i32..(m.bounds[2] * 2.) as i32 {
            for iz in (m.bounds[1] * 2.) as i32..(m.bounds[3] * 2.) as i32 {
                let (lx, lz) = ((ix as f32 + 0.5) * 0.5, (iz as f32 + 0.5) * 0.5);
                let tops: Vec<f32> = m.drifts.top(lx, lz).into_iter().chain(m.snow.iter().filter(|g| lx >= g.min[0] && lx <= g.max[0] && lz >= g.min[1] && lz <= g.max[1]).map(|g| g.top)).collect();
                for y in tops {
                    let at = m.point([lx, y, lz]);
                    if !m.snow_ground(at.x, at.y, at.z) { continue; }
                    let world_no = !m.snowy(at.x, at.y, at.z);
                    assert_eq!(world_no, cells.contains(&(ix, iz)) && m.roofed(at.x, at.y, at.z), "cell {ix},{iz} at {y}");
                    if world_no { roofed += 1 } else { open += 1 }
                }
            }
        }
        eprintln!("ROOFS client {} cells, world {} cells; grid: open snow {open}, roofed {roofed}", client.len(), m.roofs.cells.len());
        assert!(roofed > 200 && open > 20000, "open {open} roofed {roofed}");
    }
    /// A room with one guest stood at a map point.
    fn stood(at: [f32; 3]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!(at);
        let mut r = Room::new("snow".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        r.join(1, "guest".into()).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    #[test]
    fn no_snowball_is_packed_under_the_snow_shed_or_the_eaves_but_one_is_just_outside() {
        let m = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let mut cells: Vec<(i32, i32, f32)> = client_roofed();
        // (under the snow shed: the drift over the line, a metre and more up; under the south wing's eaves: the courtyard)
        cells.sort_by(|a, b| b.2.total_cmp(&a.2));
        let shed = cells.iter().find(|c| c.2 > 1.).copied().expect("a shed cell");
        let eaves = cells.iter().filter(|c| c.2.abs() < 0.05 && c.1 > -32 && c.1 < -26).min_by_key(|c| c.0.abs()).copied().expect("an eaves cell");
        for (name, (ix, iz, y)) in [("shed", shed), ("eaves", eaves)] {
            let at = [(ix as f32 + 0.5) * 0.5, y + 0.9, (iz as f32 + 0.5) * 0.5];
            let mut r = stood(at);
            let p = &r.players[&1];
            let feet = r.physics.bodies[p.body].translation().y - p.half();
            assert!(p.grounded && (feet - m.point([0., y, 0.]).y).abs() < 0.3, "{name}: stood on the roofed snow at {y} (feet {feet})");
            assert_eq!(r.action(1, Action::SnowMake).unwrap_err(), "no_snow_here", "{name} {ix},{iz}");
        }
        // Out from under the eaves, on the courtyard's open snow: packed as ever.
        let open = (eaves.0, eaves.1 - 8);
        assert!(!cells.iter().any(|c| c.0 == open.0 && c.1 == open.1));
        let mut r = stood([(open.0 as f32 + 0.5) * 0.5, 0.6, (open.1 as f32 + 0.5) * 0.5]);
        r.action(1, Action::SnowMake).expect("open snow beside the eaves");
    }
    #[test]
    fn a_snowball_is_packed_out_of_doors_and_grows_as_it_rolls() {
        let mut r = field(1, OPEN);
        r.action(1, Action::SnowMake).unwrap();
        assert_eq!(r.action(1, Action::SnowMake).unwrap_err(), "snow_cooldown");
        let lump = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).expect("a snowball was made");
        let me = r.physics.bodies[r.players[&1].body].translation();
        assert!((r.snow.lumps[lump].radius - SNOW_MIN).abs() < 0.001 && lump_at(&r, lump).distance(me) < 1.2, "it is small and at hand");
        for _ in 0..crate::ticks(1.5) {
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
        for _ in 0..crate::ticks(8.) {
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
            for _ in 0..crate::ticks(1.) {
                r.step();
            }
            let prop = r.snow.lumps[ball].prop;
            r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
            r.step();
            r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
            let held = me + Vector::new(0.4, 0.5, 1.5);
            let mut worst = 0f32;
            let mut fastest = 0f32;
            for tick in 0..crate::ticks(5.) as u32 {
                r.input(1, Input { seq: 2 + tick, pull: Some(held.to_array()), ..Default::default() }).unwrap();
                r.step();
                if tick as u64 >= crate::ticks(2.) {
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
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let prop = r.snow.lumps[middle].prop;
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
        let under = lump_at(&r, base);
        let over = under + Vector::Y * (rb + rm + 0.06);
        // Carried over it high, then lowered onto it (a straight pull from the ground drags it through the other).
        for tick in 0..crate::ticks(5.) as u32 {
            let to = if (tick as u64) < crate::ticks(2.) { over + Vector::Y * 0.5 } else { over };
            r.input(1, Input { seq: 2 + tick, pull: Some(to.to_array()), ..Default::default() }).unwrap();
            r.step();
        }
        let held = lump_at(&r, middle);
        r.input(1, Input { seq: 400, ..Default::default() }).unwrap();
        r.action(1, Action::PropRelease).unwrap();
        let mut trace = vec![];
        for tick in 0..crate::ticks(3.) {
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
    fn a_lump_let_go_at_rest_on_another_sticks_at_once_and_one_only_laid_there_after_a_fifth_of_a_second() {
        let (rb, rm) = (0.37f32, 0.19f32);
        let mut r = field(1, OPEN);
        let me = r.physics.bodies[r.players[&1].body].translation();
        let ground = r.map.point([0., -0.31, 0.]).y;
        let base = set_down(&mut r, rb, Vector::new(me.x, ground + rb + 0.01, me.z + 1.7));
        let middle = set_down(&mut r, rm, Vector::new(me.x + 0.9, ground + rm + 0.01, me.z + 0.6));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let prop = r.snow.lumps[middle].prop;
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
        let under = lump_at(&r, base);
        let over = under + Vector::Y * (rb + rm + 0.02);
        for tick in 0..crate::ticks(5.) as u32 {
            let to = if (tick as u64) < crate::ticks(2.) { over + Vector::Y * 0.5 } else { over };
            r.input(1, Input { seq: 2 + tick, pull: Some(to.to_array()), ..Default::default() }).unwrap();
            r.step();
        }
        let speed = r.physics.bodies[r.snow_body(middle)].linvel().length();
        r.input(1, Input { seq: 400, ..Default::default() }).unwrap();
        r.action(1, Action::PropRelease).unwrap();
        r.step();
        assert!(r.snow.lumps[middle].state == LumpState::Packed, "set down still ({speed:.2} m/s) on the other, it is stuck in the first step after: {:?} at {:.2?} over {:.2?}", r.snow.lumps[middle].state, lump_at(&r, middle).to_array(), under.to_array());
        // Taken off again and set straight back (within the three seconds after it came off): it sticks at once too.
        r.input(1, Input { seq: 401, ..Default::default() }).unwrap();
        r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
        for tick in 0..crate::ticks(1.5) as u32 {
            let to = if (tick as u64) < crate::ticks(0.6) { over + Vector::Y * 0.4 } else { over };
            r.input(1, Input { seq: 402 + tick, pull: Some(to.to_array()), ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.snow.lumps[middle].state == LumpState::Loose && r.snow.lumps[middle].apart > 0, "taken off: {:?} apart {}", r.snow.lumps[middle].state, r.snow.lumps[middle].apart);
        r.input(1, Input { seq: 800, ..Default::default() }).unwrap();
        r.action(1, Action::PropRelease).unwrap();
        r.step();
        assert!(r.snow.lumps[middle].state == LumpState::Packed, "set back within the three seconds: {:?} at {:.2?}", r.snow.lumps[middle].state, lump_at(&r, middle).to_array());
        // Laid there with no hand (rolled or dropped on), it has to lie there first.
        let mut r = field(1, OPEN);
        let place = r.map.point([OPEN[0] + 4., 0., OPEN[1]]);
        let base = set_down(&mut r, 0.42, Vector::new(place.x, ground + 0.43, place.z));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let at = lump_at(&r, base);
        let middle = set_down(&mut r, 0.30, Vector::new(at.x + 0.03, at.y + 0.42 + 0.31, at.z));
        let mut stuck = None;
        for tick in 0..crate::ticks(2.) {
            r.step();
            if stuck.is_none() && r.snow.lumps[middle].state == LumpState::Packed {
                stuck = Some(tick + 1);
            }
        }
        let stuck = stuck.expect("it sticks");
        assert!(stuck >= u64::from(SNOW_PACK_TICKS), "stuck after {stuck} ticks");
    }
    #[test]
    fn lumps_set_on_each_other_make_a_snowman_and_a_lump_taken_off_unmakes_it() {
        let mut r = field(1, OPEN);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let place = r.map.point([OPEN[0] + 4., 0., OPEN[1]]);
        let men = r.snow.men.iter().flatten().count();
        let base = set_down(&mut r, 0.42, Vector::new(place.x, ground + 0.43, place.z));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let at = lump_at(&r, base);
        let middle = set_down(&mut r, 0.30, Vector::new(at.x + 0.03, at.y + 0.42 + 0.31, at.z));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let built = r.snow.men.iter().flatten().filter(|m| m.authored < 0).cloned().collect::<Vec<_>>();
        assert!(built.len() == 1 && built[0].lumps == vec![base, middle] && r.snow.men.iter().flatten().count() == men + 1, "two lumps make a snowman");
        assert!(r.snow.lumps[base].state == LumpState::Packed && r.physics.bodies[r.snow_body(middle)].is_fixed());
        let top = lump_at(&r, middle);
        let head = set_down(&mut r, 0.20, Vector::new(top.x, top.y + 0.30 + 0.21, top.z + 0.02));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let man = r.snow.men.iter().flatten().find(|m| m.authored < 0).unwrap().clone();
        assert_eq!(man.lumps, vec![base, middle, head], "the third makes it whole");
        // A small one will not carry a bigger one.
        let top = lump_at(&r, head);
        let big = set_down(&mut r, 0.34, Vector::new(top.x, top.y + 0.20 + 0.35, top.z));
        for _ in 0..crate::ticks(3.) {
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
        for _ in 0..crate::ticks(4.) {
            seq += 1;
            r.input(1, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.snow.men[man].is_some(), "a walk does not break a snowman");
        // Back off and run at it.
        let back = r.map.point([def.at[0] - 4., 0.6, def.at[2]]);
        r.warp(1, back, None);
        for _ in 0..crate::ticks(3.) {
            seq += 1;
            r.input(1, Input { seq, direction: [1., 0.], yaw: 90., sprint: true, ..Default::default() }).unwrap();
            r.step();
            if r.snow.men[man].is_none() {
                break;
            }
        }
        assert!(r.snow.men[man].is_none() && lumps.iter().all(|l| r.snow.lumps[*l].state == LumpState::Loose), "a sprint does");
        assert!(r.snapshot()["snow"]["serial"].as_u64().unwrap() >= 1, "and a puff of snow is told");
        for _ in 0..crate::ticks(3.) {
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
    fn snow_impact_anchor_keeps_the_facing_at_contact() {
        let mut r = field(1, OPEN);
        r.input(1, Input { seq: 1, yaw: 90., ..Default::default() }).unwrap();
        let p = &r.players[&1];
        let feet = r.physics.bodies[p.body].translation() - Vector::Y * p.half();
        r.snow_burst(feet + Vector::new(0.2, 1.4, -0.05), 0.1, 3, Vector::ZERO, vec![1], 0);
        r.input(1, Input { seq: 2, yaw: -90., ..Default::default() }).unwrap();
        let puff = r.snow.puffs.last().unwrap();
        let contact = Vector::from_array(puff.anchors[&1]);
        assert!((contact - Vector::new(0.05, 1.4, 0.2)).length() < 0.0001);
        assert_eq!(json!(puff)["anchors"]["1"], json!(contact.to_array()));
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
        for _ in 0..crate::ticks(40. / 30.) {
            r.step();
            if r.snow.serial > serial {
                break;
            }
        }
        assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && r.snow.hit == vec![2], "it is gone in a puff and guest 2 is told: hit {:?}", r.snow.hit);
        assert!(r.players[&2].tumble.is_none(), "this snowball's roll (13 %, dice 0.55: the same every run) does not knock them down");
        // A lump as big as one can carry, coming fast, does (2.25: 99.9 %); and flying at them that fast it breaks over them (2.18).
        let heavy = set_down(&mut r, 0.36, two + Vector::new(-3., 0.2, 0.));
        let body = r.snow_body(heavy);
        r.physics.bodies[body].set_linvel(Vector::new(7., 0.5, 0.), true);
        for _ in 0..crate::ticks(1.5) {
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
    fn thrown_with_the_key_a_snowball_bursts_on_whom_it_hits_a_toss_short_of_them_bursts_on_the_snow_and_a_lump_knocks_one_down() {
        // Guest 2 four and a half metres west of guest 1, clear of the trees about the field.
        let mut r = field(2, OPEN);
        let me = r.physics.bodies[r.players[&1].body].translation();
        r.warp(2, me + Vector::new(-4.5, 0., 0.), None);
        for _ in 0..crate::ticks(1.) {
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
            for _ in 0..crate::ticks(1.) {
                *seq += 1;
                r.input(1, Input { seq: *seq, yaw: -90., ..Default::default() }).unwrap();
                r.step();
            }
            let two = r.physics.bodies[r.players[&2].body].translation();
            look(r, seq, two);
            r.step();
            r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
        };
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let serial = r.snow.serial;
        throw(&mut r, &mut seq, ball, 1.);
        for _ in 0..crate::ticks(1.5) {
            r.step();
            if r.snow.serial > serial {
                break;
            }
        }
        assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && r.snow.hit == vec![2], "thrown hard, it is gone in a puff on guest 2: hit {:?}", r.snow.hit);
        assert!(r.players[&2].tumble.is_none() && r.players[&1].tumble.is_none(), "a snowball knocks nobody down");
        // A tap of the key only tosses one: it comes down short of guest 2, and (2.30) bursts there, catching nobody.
        for _ in 0..(SNOW_MAKE_TICKS + 2) {
            r.step();
        }
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose && l.radius < SNOW_SOFT).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let serial = r.snow.serial;
        throw(&mut r, &mut seq, ball, 0.);
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let lay = lump_at(&r, ball);
        // Short of guest 2 (4.5 m off) by more than a body and the ball: under 3.9 m along the ground. (Until 2.28.2 this
        // was "< 3.5 m" from the thrower's middle, measured on the plain's box: there the ball sank into the box as it
        // landed and kept a third of its speed, and lay at 3.33 m. Since 2.28.3 the field is the moraine's collision mesh
        // 8.5 cm over the plain (no bare stretch of the plain is left on the estate), the landing keeps more of the speed
        // and the same toss lies at 3.52 m; with that mesh taken out of this map it lies at 3.33 m again. 2.28.3 test fix.)
        // (2.30: the toss bursts where it comes down; its puff is where it lay until then.)
        let told = r.snow.puffs.last().unwrap();
        let along = Vector::new(told.at[0] - me.x, 0., told.at[2] - me.z).length();
        let _ = lay;
        assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && along < 3.9 && told.hit.is_empty(), "tossed, it bursts on the snow {along:.1} m off, catching {:?}", told.hit);
        // A lump as big as one can carry, thrown as hard as one can at somebody a couple of metres off, knocks them over.
        r.warp(2, me + Vector::new(-2.6, 0., 0.), None);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let heavy = set_down(&mut r, 0.36, Vector::new(me.x - 1.1, ground + 0.37, me.z + 0.5));
        for _ in 0..(THROW_EVERY as u32 + 30) {
            r.step();
        }
        throw(&mut r, &mut seq, heavy, 1.);
        for _ in 0..crate::ticks(1.5) {
            r.step();
            if r.players[&2].tumble.is_some() {
                break;
            }
        }
        assert!(r.players[&2].tumble.is_some() && r.players[&1].tumble.is_none(), "guest 2 is knocked down, the thrower stands");
        let burst = r.snow.puffs.last().unwrap();
        assert_eq!(burst.hit, vec![2]);
        assert_eq!(burst.pieces, 0);
        assert!(loose(&r).is_empty());
    }
    #[test]
    fn over_open_snow_any_throw_or_drop_bursts_where_it_comes_down() {
        // Thrown west over the field: up, level and down at the snow as hard as one can, and tossed or thrown half-heartedly.
        // (Until 2.30 the last three lay whole in the snow. RED, 17 Dec: «сделай чтобы снежки полностью разбивались»: any throw
        // bursts; and (owner, 20:16) one let go out of a still hand (strength -1 here: the grab released) bursts where it lands.)
        for (pitch, strength, bursts) in [(-12f32, 1f32, true), (0., 1., true), (10., 1., true), (-12., 0.25, true), (-12., 0., true), (0., 0.5, true), (0., -1., true), (-40., -1., true)] {
            let mut r = field(1, OPEN);
            r.action(1, Action::SnowMake).unwrap();
            let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
            for _ in 0..crate::ticks(1.) {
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
            if strength < 0. {
                r.action(1, Action::PropRelease).unwrap();
            } else {
                r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
            }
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
                assert!(r.snow.serial == serial + 1 && r.snow.lumps[ball].state == LumpState::Stock && far > if strength > 0.9 { 3. } else if strength >= 0. { 0.8 } else { -1. }, "thrown {pitch} degrees at strength {strength} it bursts where it comes down: {far:.1} m on");
            } else {
                assert!(r.snow.serial == serial && r.snow.lumps[ball].state == LumpState::Loose && radius < SNOW_SOFT, "strength {strength} {pitch} degrees: it lies whole {far:.1} m on, {radius:.2} m");
            }
        }
    }
    /// Letting go of the grab after a swing (without E) retains the original speed and size thresholds.
    #[test]
    fn a_thrown_snowball_bursts_on_the_fence_straight_or_skimming_slow_or_fast_one_dropped_too_one_set_down_not() {
        let mut r = field(1, BY_FENCE);
        let snow = ground(&r, BY_FENCE[0], BY_FENCE[1]);
        // (how fast at the fence, how fast along it, how big; whether it bursts)
        for (into, along, radius, bursts) in [(14f32, 0f32, 0.10f32, true), (4., 0., 0.10, true), (3., 0., 0.12, true), (2.2, 9., 0.10, true), (1.2, 13., 0.10, true), (3., 0., 0.30, false)] {
            let serial = r.snow.serial;
            let off = r.map.point([FENCE + radius + 0.3, 0., BY_FENCE[1]]);
            let at = Vector::new(off.x, snow.y + radius + 0.5, off.z);
            let lump = set_down(&mut r, radius, at);
            let body = r.snow_body(lump);
            r.physics.bodies[body].set_linvel(Vector::new(-into, 0.3, along), true);
            r.snow.lumps[lump].grounded = false;
            let prop = r.snow.lumps[lump].prop;
            r.snow_thrown(prop, None);
            let mut broke_at = None;
            for k in 0..crate::ticks(2.) {
                r.step();
                if r.snow.lumps[lump].state == LumpState::Stock {
                    broke_at = Some(k);
                    break;
                }
            }
            if bursts {
                let told = r.snow.puffs.last().unwrap();
                let wall = r.map.point([FENCE, 0., 0.]).x;
                let gap = (told.at[0] - wall).abs();
                assert!(r.snow.serial == serial + 1 && gap < radius + 0.35, "{radius} m at {into} m/s into the fence, {along} along it: it bursts on it ({gap:.2} m off it, tick {broke_at:?})");
                assert!(broke_at.is_some_and(|k| (k as f32) < 0.3 / into * TICK_HZ as f32 + 4.), "on the fence, not after a bounce: tick {broke_at:?}");
            } else {
                assert!(r.snow.serial == serial && r.snow.lumps[lump].state != LumpState::Stock, "a lump of {radius} m tossed at the fence does not burst");
                r.snow_stock(lump);
            }
            for piece in loose(&r) {
                r.snow_stock(piece);
            }
        }
        // Let go out of a still hand at the height of a hand onto the snow (owner, 20:16): it bursts there; from a crouch too.
        let mut from_hand = |r: &mut Room, at: Vector, v: Vector| {
            let serial = r.snow.serial;
            let lump = set_down(r, 0.10, at);
            let body = r.snow_body(lump);
            r.physics.bodies[body].set_linvel(v, true);
            let prop = r.snow.lumps[lump].prop;
            r.snow.lumps[lump].holder = 1;
            r.snow_thrown(prop, None);
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let burst = r.snow.serial > serial;
            for l in loose(r) {
                r.snow_stock(l);
            }
            burst
        };
        // (a little way off the guest standing here: a ball let go over one's own head or legs lands on them)
        let snow = snow + Vector::new(0., 0., 1.6);
        assert!(from_hand(&mut r, snow + Vector::Y * 0.9, Vector::new(0.4, 0., 0.)), "a snowball dropped from a standing hand bursts");
        assert!(from_hand(&mut r, snow + Vector::Y * 0.5, Vector::ZERO), "a snowball dropped from a crouching hand bursts");
        // Held down to the snow and let go there (its bottom 10 cm over it), or set rolling slowly along it: it lies whole.
        assert!(!from_hand(&mut r, snow + Vector::Y * 0.2, Vector::ZERO), "a snowball set down on the snow lies whole");
        assert!(!from_hand(&mut r, snow + Vector::Y * 0.11, Vector::new(1.2, 0., 0.)), "a snowball rolled off along the snow lies whole");
    }
    /// The ground under a place of the map's own (x, z), where a ray from above meets it.
    /// The lumps lying about loose.
    fn loose(r: &Room) -> Vec<usize> {
        (0..r.snow.lumps.len()).filter(|l| r.snow.lumps[*l].state == LumpState::Loose).collect()
    }
    fn ground(r: &Room, x: f32, z: f32) -> Vector {
        let top = r.map.point([x, 6., z]);
        let (_, t) = r.physics.cast_ray(&Ray::new(top, Vector::NEG_Y), 12., true, QueryFilter::only_fixed().exclude_sensors()).unwrap();
        top - Vector::Y * t
    }
    /// A lump of this size let go with its middle at `at` (at rest, or flying at `velocity`): whether it broke within
    /// two seconds (back in stock, the break told with its size). One that lies whole is put back, and so are the pieces
    /// of one broken (they would lie where the next comes down).
    fn let_go(r: &mut Room, radius: f32, at: Vector, velocity: Vector) -> bool {
        let serial = r.snow.serial;
        let out = loose(r);
        let lump = set_down(r, radius, at);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_linvel(velocity, true);
        for _ in 0..crate::ticks(2.) {
            r.step();
            if r.snow.lumps[lump].state != LumpState::Loose {
                break;
            }
        }
        if r.snow.lumps[lump].state == LumpState::Stock {
            let told = r.snow.puffs.last().unwrap();
            assert!(r.snow.serial == serial + 1 && told.n == r.snow.serial && (1..=3).contains(&told.kind) && (told.size - radius).abs() < 0.011, "the break is told: kind {} size {}", told.kind, told.size);
            for piece in loose(r).into_iter().filter(|l| !out.contains(l)) {
                r.snow_stock(piece);
            }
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
            for _ in 0..crate::ticks(1.) {
                r.step();
            }
            let body = r.snow_body(lump);
            r.physics.bodies[body].set_linvel(Vector::new(-5.5, 0., 0.), true);
            let serial = r.snow.serial;
            let mut fastest = 0f32;
            for _ in 0..crate::ticks(1.) {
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
            for _ in 0..crate::ticks(1.) {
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
    fn a_lump_carried_at_a_run_or_swung_round_breaks_only_on_contact_after_e() {
        // Held out before one at a sprint, or swung round with a quick turn, and thrown as hard as one can or tossed: it
        // leaves the hand whole whatever pace the hand gave it (it breaks only on what it comes to).
        for (radius, strength, sprint) in [(0.12f32, 1f32, true), (0.25, 1., true), (0.36, 1., true), (0.36, 0., true), (0.12, 1., false), (0.25, 1., false)] {
            let mut r = field(1, OPEN);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let ground = r.map.point([0., -0.31, 0.]).y;
            let lump = set_down(&mut r, radius, Vector::new(me.x, ground + radius + 0.01, me.z + 1.1));
            for _ in 0..crate::ticks(1.) {
                r.step();
            }
            let to = lump_at(&r, lump) - r.eye(&r.players[&1]);
            r.input(1, Input { seq: 1, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
            r.step();
            r.action(1, Action::PropGrab { prop: r.snow.lumps[lump].prop, point: None }).expect("within reach");
            let mut fastest = 0f32;
            for k in 0..crate::ticks(50. / 30.) as u32 {
                let me = r.physics.bodies[r.players[&1].body].translation();
                let input = if sprint {
                    // Running east, the lump held out ahead.
                    Input { seq: 2 + k, direction: [1., 0.], yaw: 90., pitch: 5., sprint: k as u64 >= crate::ticks(1. / 3.), pull: Some((me + Vector::new(1.1, 0.45, 0.)).to_array()), ..Default::default() }
                } else {
                    // Standing, then turned round fast at the end: a hundred and twenty degrees in a fifth of a second.
                    Input { seq: 2 + k, yaw: if (k as u64) < crate::ticks(44. / 30.) { 0. } else { 600. * (k as f32 / TICK_HZ as f32 - 43. / 30.) }, pitch: 5., ..Default::default() }
                };
                r.input(1, input).unwrap();
                r.step();
                fastest = fastest.max(r.snow.lumps[lump].pace);
            }
            let serial = r.snow.serial;
            // At a sprint the heaviest one drags along the ground. It must survive
            // the pull and burst immediately when thrown there, even on a tap.
            let ray = Ray::new(lump_at(&r, lump), Vector::NEG_Y);
            let dragging = r.physics.cast_ray(&ray, radius + 0.02, true, QueryFilter::only_fixed().exclude_sensors()).is_some();
            assert_eq!(dragging, radius == 0.36);
            r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
            assert_eq!(r.snow.serial, serial);
            if dragging {
                r.step();
                assert_eq!(r.snow.serial, serial + 1);
                assert_eq!(r.snow.puffs.last().unwrap().pieces, 0);
                assert!(loose(&r).is_empty());
            } else {
                for _ in 0..crate::ticks(2. / 10.) { r.step(); }
                assert!(r.snow.lumps[lump].state == LumpState::Loose && r.snow.serial == serial, "{radius} m stays whole until contact");
            }
            assert!(fastest > snow_break_pace(radius, false) * 0.7, "{radius} m: the hand moved it at {fastest:.1} m/s, too slow to matter");
        }
    }
    #[test]
    fn a_big_lump_tossed_or_thrown_with_the_key_at_the_fence_leaves_only_powder() {
        // Guest 1 stands two metres east of the fence, looking at it: a lump of 0.32 m (1.4 kg, the base of the
        // estate's small snowmen) at their feet is taken, held up at the height of the eyes a metre from the fence,
        // and thrown as hard as one can (4.4 m/s); another is tossed with a tap of the key.
        for strength in [1f32, 0.] {
            let mut r = field(1, [FENCE + 2.2, BY_FENCE[1]]);
            let me = r.physics.bodies[r.players[&1].body].translation();
            let snow = ground(&r, FENCE + 2.2, BY_FENCE[1] + 0.8);
            let lump = set_down(&mut r, 0.32, Vector::new(me.x - 0.2, snow.y + 0.33, me.z + 0.8));
            for _ in 0..crate::ticks(1.) {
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
            r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
            for _ in 0..crate::ticks(2.) {
                r.step();
                if r.snow.lumps[lump].state != LumpState::Loose {
                    break;
                }
            }
            let told = r.snow.puffs.last().unwrap();
            assert_eq!(r.snow.lumps[lump].state, LumpState::Stock);
            assert!(r.snow.serial == serial + 1 && told.kind >= 1 && told.pieces == 0 && loose(&r).is_empty());
            if strength > 0. {
                assert!(told.at[0] - wall.x < 0.6, "thrown from {:.1} m it breaks {:.2} m from the fence", from.x - wall.x, told.at[0] - wall.x);
            }
            assert!(r.players[&1].tumble.is_none() && told.hit.is_empty(), "and catches nobody");
        }
    }
    #[test]
    fn tapping_or_charging_e_bursts_each_size_once_on_landing() {
        for radius in [SNOW_MIN, SNOW_SOFT - 0.01, SNOW_SOFT, 0.32, SNOW_MAX] {
            for strength in [0., 1.] {
                let mut r = field(1, OPEN);
                let start = r.eye(&r.players[&1]) + Vector::Z * 1.5;
                let lump = set_down(&mut r, radius, start);
                let prop = r.snow.lumps[lump].prop;
                r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
                r.step();
                let serial = r.snow.serial;
                r.action(1, Action::PropGrab { prop, point: None }).unwrap();
                r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
                r.step();
                assert_eq!(r.snow.serial, serial, "no impact in mid-air at {radius} m, strength {strength}");
                for _ in 0..crate::ticks(2.) {
                    r.step();
                    if r.snow.serial != serial { break; }
                }
                let puff = r.snow.puffs.last().expect("one burst at the ground");
                assert_eq!(puff.pieces, 0);
                assert!(puff.kind > 0 && puff.hit.is_empty() && (puff.size - radius).abs() < 0.011);
                let at = Vector::from_array(puff.at);
                let ray = Ray::new(at, Vector::NEG_Y);
                assert!(r.physics.cast_ray(&ray, radius + 0.03, true, QueryFilter::only_fixed().exclude_sensors()).is_some(),
                    "on contact at {at:?}, radius {radius}, strength {strength}");
                for _ in 0..5 { r.step(); }
                assert_eq!(r.snow.serial, serial + 1);
                assert!(loose(&r).is_empty());
            }
        }
    }
    #[test]
    fn e_against_the_ground_bursts_on_the_first_step() {
        let mut r = field(1, OPEN);
        let at = ground(&r, OPEN[0], OPEN[1] + 1.2) + Vector::Y * SNOW_MAX;
        let lump = set_down(&mut r, SNOW_MAX, at);
        let prop = r.snow.lumps[lump].prop;
        let to = at - r.eye(&r.players[&1]);
        r.input(1, Input { seq: 1, pitch: (-to.y).atan2(to.z).to_degrees(), ..Default::default() }).unwrap();
        r.step();
        let serial = r.snow.serial;
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        r.action(1, Action::PropThrow { strength: 0., aim: None }).unwrap();
        r.step();
        assert_eq!(r.snow.serial, serial + 1);
        assert!(loose(&r).is_empty());
        assert_eq!(r.snow.puffs.last().unwrap().pieces, 0);
    }
    #[test]
    fn broken_lumps_are_told_each_with_its_size_kind_and_way_and_the_2_17_puff_is_the_last() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        // Three dropped from three metres onto the ice side by side come down in the same tick.
        let serial = r.snow.serial;
        let lumps: Vec<usize> = [0.12f32, 0.25, 0.4].iter().enumerate().map(|(k, radius)| set_down(&mut r, *radius, ice + Vector::new(k as f32 * 1.2, 3. + radius, 0.))).collect();
        for _ in 0..crate::ticks(40. / 30.) {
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
        // The snowman by the pond, knocked over; each of its lumps then dropped onto the ice and broken: the two bigger fall
        // into pieces (2.18.1), the head (a snowball's size) only puffs.
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let def = map.snowmen[0].clone();
        let mut r = field(1, [def.at[0] + 3., def.at[2] + 3.]);
        let man = r.snow.men.iter().position(|m| m.as_ref().is_some_and(|m| m.authored == 0)).unwrap();
        let lumps = r.snow.men[man].clone().unwrap().lumps;
        r.snow_part(man, 0, Vector::new(-2., 1.2, 0.));
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let ice = ground(&r, 2., -50.);
        let mut pieces = vec![];
        for (k, lump) in lumps.iter().enumerate() {
            if r.snow.lumps[*lump].state != LumpState::Loose {
                continue;
            }
            let radius = r.snow.lumps[*lump].radius;
            let body = r.snow_body(*lump);
            // (Four metres apart, each clear of the pieces of the one before.)
            r.physics.bodies[body].set_translation(ice + Vector::new(k as f32 * 4. - 4., 3. + radius, 0.), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            let serial = r.snow.serial;
            for _ in 0..crate::ticks(40. / 30.) {
                r.step();
            }
            let told = r.snow.puffs.iter().find(|p| p.n > serial && p.kind > 0 && (p.size - radius).abs() < 0.011);
            pieces.push((radius, told.map_or(-1, |p| p.pieces as i32)));
        }
        // (A lump broken is back in stock, and may be a piece of the next.)
        assert!(pieces.len() == 3 && pieces.iter().all(|(radius, n)| if *radius < SNOW_SOFT { *n == 0 } else { *n >= 2 }), "its lumps broke on the ice, the bigger into pieces, a head of a snowball's size only puffed: {pieces:?}");
        assert_eq!(loose(&r).len(), pieces.iter().map(|p| p.1 as usize).sum::<usize>(), "the pieces lie about");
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
    #[test]
    fn a_lump_breaks_into_pieces_by_its_size_and_they_keep_most_of_its_snow() {
        let chances: Vec<[f32; 2]> = (0..10).flat_map(|a| (0..10).map(move |b| [a as f32 * 0.1 + 0.05, b as f32 * 0.1 + 0.05])).collect();
        for radius in [0.10f32, 0.13, 0.16] {
            assert!(chances.iter().all(|c| snow_pieces(radius, *c).is_empty()), "a snowball of {radius} m only puffs");
        }
        let mut table = vec![];
        for (radius, few, many) in [(0.17f32, 2, 2), (0.25, 2, 3), (0.32, 3, 4), (0.45, 4, 5), (0.55, 5, 5)] {
            let mut counts = BTreeMap::new();
            for c in &chances {
                let p = snow_pieces(radius, *c);
                *counts.entry(p.len()).or_insert(0) += 1;
                let kept = p.iter().map(|s| s * s * s).sum::<f32>() / (radius * radius * radius);
                assert!(p.len() >= few && p.len() <= many && p.windows(2).all(|w| w[0] >= w[1]) && p.iter().all(|s| *s >= SNOW_MIN && *s < radius), "{radius} m into {p:?}");
                assert!((0.62..0.88).contains(&kept), "{radius} m into {p:?} keeps {kept:.2} of its snow");
                // A small lump falls into snowballs; a big one into lumps and snowballs, the biggest still a lump.
                if radius <= 0.25 {
                    assert!(p[0] <= 0.2, "{radius} m falls into snowballs: {p:?}");
                }
                if radius >= 0.45 {
                    assert!(p[0] >= SNOW_SOFT && p[0] > 1.5 * p[p.len() - 1], "{radius} m falls into lumps and snowballs: {p:?}");
                }
            }
            assert_eq!(counts.len(), if few == many { 1 } else { 2 }, "{radius} m: {counts:?}");
            table.push(format!("{radius:.2} m: {:?} or {:?} ({counts:?} of 100)", snow_pieces(radius, [0.05, 0.5]), snow_pieces(radius, [0.95, 0.5])));
        }
        eprintln!("the pieces of a broken lump:\n{}", table.join("\n"));
    }
    /// A lump of this size let go at `at` flying at `velocity`, broken: what was told of it, and its pieces as they were the
    /// moment it broke (which, where, how fast).
    fn break_one(r: &mut Room, radius: f32, at: Vector, velocity: Vector) -> (Puff, Vec<(usize, Vector, Vector)>) {
        let (serial, out) = (r.snow.serial, loose(r));
        let lump = set_down(r, radius, at);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_linvel(velocity, true);
        for _ in 0..crate::ticks(2.) {
            r.step();
            if r.snow.serial > serial {
                break;
            }
        }
        let told = r.snow.puffs.last().unwrap().clone();
        assert!(r.snow.serial == serial + 1 && told.kind >= 1 && (told.size - radius).abs() < 0.011, "{radius} m let go at {:.2?} flying {:.2?} breaks", at.to_array(), velocity.to_array());
        let pieces = loose(r).into_iter().filter(|l| !out.contains(l)).map(|l| (l, lump_at(r, l), r.physics.bodies[r.snow_body(l)].linvel())).collect();
        (told, pieces)
    }
    #[test]
    fn a_lump_broken_falls_into_lumps_flung_out_clear_of_everything_that_lie_by_whole_and_can_be_taken_up() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        let snow = ground(&r, BY_FENCE[0], BY_FENCE[1]);
        let fall = |v: f32| v * v / (2. * GRAVITY);
        let mut table = vec![];
        // (Its size, dropped onto the ice or thrown at the fence, and how many pieces it falls into.)
        for (radius, fence, few, many) in [(0.12f32, true, 0, 0), (0.16, false, 0, 0), (0.25, false, 2, 3), (0.45, false, 4, 5), (0.36, true, 3, 4), (0.45, true, 4, 5)] {
            let hard = snow_break_pace(radius, false);
            let (start, velocity, blown) = if fence {
                let off = r.map.point([FENCE + radius + 0.3, 0., BY_FENCE[1]]);
                (Vector::new(off.x, snow.y + radius + 0.5, off.z), Vector::new(-1.6 * hard, 0., 0.), Vector::X)
            } else {
                (ice + Vector::Y * (radius + fall(1.6 * hard)), Vector::ZERO, Vector::Y)
            };
            let (told, pieces) = break_one(&mut r, radius, start, velocity);
            let at = Vector::new(told.at[0], told.at[1], told.at[2]);
            let how = format!("{radius} m {}", if fence { "thrown at the fence" } else { "dropped onto the ice" });
            assert!(told.pieces as usize == pieces.len() && pieces.len() >= few && pieces.len() <= many, "{how}: {} pieces told, {} made", told.pieces, pieces.len());
            if pieces.is_empty() {
                table.push(format!("{how}: a puff"));
                continue;
            }
            // Where it was, each clear of everything and of the others (no wall, ground, person or thing), flung out from
            // where it broke the way the blow sent it, spinning.
            let lumps: Vec<ColliderHandle> = r.snow.lumps.iter().map(|l| r.props[l.prop].collider).collect();
            let carry = clamp_length(Vector::new(told.v[0], told.v[1], told.v[2]), 4.) * 0.5;
            let mut kept = 0.;
            let mut along = 0.;
            for (k, (l, centre, v)) in pieces.iter().enumerate() {
                let p = r.snow.lumps[*l].radius;
                kept += p * p * p / (radius * radius * radius);
                let inside: Vec<_> = r.physics.intersect_shape(Pose::from_translation(*centre), SharedShape::ball(p).as_ref(), QueryFilter::default().exclude_sensors().predicate(&|h, _| !lumps.contains(&h))).map(|(h, _)| h).collect();
                assert!(p < radius && centre.distance(at) <= 2. * radius + 0.02 && inside.is_empty(), "{how}: piece {k} ({p} m) {:.2} m from where it broke, in {inside:?}", centre.distance(at));
                for (m, c) in pieces.iter().map(|(m, c, _)| (m, c)).skip(k + 1) {
                    assert!(c.distance(*centre) >= p + r.snow.lumps[*m].radius, "{how}: pieces {l} and {m} in each other");
                }
                let out = *v - carry;
                assert!(out.dot(*centre - at) > 0. && out.length() > 0.5 && r.physics.bodies[r.snow_body(*l)].angvel().length() > 0.5, "{how}: piece {k} flung out at {:.2?}, spinning", out.to_array());
                along += out.normalize().dot(blown) / pieces.len() as f32;
            }
            assert!(along > 0.3 && (0.5..0.9).contains(&kept), "{how}: flung the way the blow sent it ({along:.2}), {kept:.2} of its snow kept");
            // Three seconds on they lie by where it broke, on the ground (on the ice still rolling a little), still whole:
            // loose lumps like any other.
            let serial = r.snow.serial;
            for _ in 0..3 * TICK_HZ {
                r.step();
            }
            let lumps: Vec<ColliderHandle> = r.snow.lumps.iter().map(|l| r.props[l.prop].collider).collect();
            let mut lie = vec![];
            for (l, ..) in &pieces {
                let (c, p) = (lump_at(&r, *l), r.snow.lumps[*l].radius);
                let flat = Vector::new(c.x - at.x, 0., c.z - at.z).length();
                let (_, down) = r.physics.cast_ray(&Ray::new(c + Vector::Y, Vector::NEG_Y), 4., true, QueryFilter::only_fixed().exclude_sensors().predicate(&|h, _| !lumps.contains(&h))).unwrap();
                let over = c.y - p - (c.y + 1. - down);
                let pace = r.physics.bodies[r.snow_body(*l)].linvel().length();
                assert!(r.snow.lumps[*l].state == LumpState::Loose && pace < 0.5 && flat < 4. && over > -0.05 && over < 0.6, "{how}: piece {l} lies {flat:.2} m off, {over:.2} m over the ground, going {pace:.2} m/s");
                lie.push(format!("{p:.2} m {flat:.1} m off{}", if pace > 0.05 { format!(" rolling {pace:.2} m/s") } else { String::new() }));
            }
            assert_eq!(r.snow.serial, serial, "{how}: no piece broke again");
            table.push(format!("{how}: {} pieces, flung {along:.2} along the blow, {kept:.2} of its snow; lying {}", pieces.len(), lie.join(", ")));
            if radius == 0.45 && fence {
                // The biggest taken up with the grab and lifted, as any lump.
                let (big, ..) = *pieces.iter().max_by(|a, b| r.snow.lumps[a.0].radius.total_cmp(&r.snow.lumps[b.0].radius)).unwrap();
                let c = lump_at(&r, big);
                r.warp(1, Vector::new(c.x + 1.3, snow.y + 1.0, c.z), None);
                for _ in 0..crate::ticks(0.5) {
                    r.step();
                }
                let prop = r.snow.lumps[big].prop;
                r.input(1, Input { seq: 900, ..Default::default() }).unwrap();
                r.step();
                r.action(1, Action::PropGrab { prop, point: None }).expect("a piece within reach can be taken");
                for tick in 0..crate::ticks(1.5) as u32 {
                    r.input(1, Input { seq: 901 + tick, pull: Some((c + Vector::Y * 0.8).to_array()), ..Default::default() }).unwrap();
                    r.step();
                }
                let up = lump_at(&r, big).y - c.y;
                assert!(r.prop_holders(prop).any(|a| a == 1) && up > 0.3, "the biggest piece is held and lifted {up:.2} m");
                r.input(1, Input { seq: 999, ..Default::default() }).unwrap();
                r.action(1, Action::PropRelease).unwrap();
            }
            for (l, ..) in pieces {
                r.snow_stock(l);
            }
        }
        eprintln!("broken lumps:\n{}", table.join("\n"));
    }
    #[test]
    fn a_piece_does_not_break_again_on_the_blow_it_came_of_but_later_breaks_as_any_lump() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        let fall = |v: f32| v * v / (2. * GRAVITY);
        let hard = snow_break_pace(0.45, false);
        let (_, pieces) = break_one(&mut r, 0.45, ice + Vector::Y * (0.45 + fall(1.6 * hard)), Vector::ZERO);
        let (piece, ..) = *pieces.iter().max_by(|a, b| r.snow.lumps[a.0].radius.total_cmp(&r.snow.lumps[b.0].radius)).unwrap();
        let p = r.snow.lumps[piece].radius;
        let its = snow_break_pace(p, false);
        // Sent straight back down at the ice at twice what breaks it, at once and again once its grace is over.
        let mut whole = vec![];
        for wait in [0, SNOW_PIECE_GRACE + 15] {
            for _ in 0..wait {
                r.step();
            }
            let c = lump_at(&r, piece);
            let serial = r.snow.serial;
            let body = r.snow_body(piece);
            r.physics.bodies[body].set_translation(Vector::new(c.x, ice.y + p + 0.3, c.z), true);
            r.physics.bodies[body].set_linvel(Vector::new(0., -2. * its, 0.), true);
            for _ in 0..crate::ticks(10. / 30.) {
                r.step();
            }
            whole.push(r.snow.serial == serial && r.snow.lumps[piece].state == LumpState::Loose);
        }
        assert_eq!(whole, vec![true, false], "a {p} m piece thrown down at the ice at {:.1} m/s: within its grace it lies whole, after it breaks", 2. * its);
    }
    #[test]
    fn with_the_stock_out_a_broken_lump_takes_the_longest_lain_and_else_falls_into_fewer_pieces() {
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        let fall = |v: f32| v * v / (2. * GRAVITY);
        // All the stock out, lying on the open field well away.
        let mut out = vec![];
        while r.snow.lumps.iter().any(|l| l.state == LumpState::Stock) {
            let k = out.len() as f32;
            let g = ground(&r, OPEN[0] + (k % 5.) * 1.3, OPEN[1] + (k / 5.).floor() * 1.3);
            out.push(set_down(&mut r, 0.2, g + Vector::Y * 0.21));
        }
        for _ in 0..TICK_HZ {
            r.step();
        }
        let drop = |r: &mut Room, lump: usize, x: f32| {
            let hard = snow_break_pace(0.45, false);
            r.snow_size(lump, 0.45);
            let body = r.snow_body(lump);
            r.physics.bodies[body].set_translation(ice + Vector::new(x, 0.45 + fall(1.6 * hard), 0.), true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            let serial = r.snow.serial;
            for _ in 0..crate::ticks(2.) {
                r.step();
                if r.snow.serial > serial {
                    break;
                }
            }
            r.snow.puffs.last().unwrap().clone()
        };
        // Nothing in stock but itself and nothing lain long: it is its own one piece, the biggest; what lies about is left.
        let big = out.pop().unwrap();
        let was: Vec<Vector> = out.iter().map(|l| lump_at(&r, *l)).collect();
        let told = drop(&mut r, big, -2.);
        let one = r.snow.lumps[big].radius;
        assert!(told.kind >= 1 && told.pieces == 1 && r.snow.lumps[big].state == LumpState::Loose && one >= SNOW_SOFT && one < 0.45, "the one piece is itself: {} pieces, {one} m {:?}", told.pieces, r.snow.lumps[big].state);
        let moved: Vec<(usize, f32)> = out.iter().zip(&was).map(|(l, w)| (*l, lump_at(&r, *l).distance(*w))).filter(|m| m.1 >= 0.3).collect();
        assert!(moved.is_empty(), "none of what lies about fresh is taken: moved {moved:?}");
        // Twenty seconds on what lies untouched may be taken: the next falls into all its pieces, the longest lain of them.
        for _ in 0..21 * TICK_HZ {
            r.step();
        }
        let next = out.pop().unwrap();
        let told = drop(&mut r, next, 2.);
        let near: Vec<usize> = out.iter().copied().filter(|l| r.snow.lumps[*l].state == LumpState::Loose && lump_at(&r, *l).distance(Vector::new(told.at[0], told.at[1], told.at[2])) < 1.5).collect();
        assert!(told.pieces >= 4 && near.len() == told.pieces as usize && r.snow.lumps[next].state == LumpState::Stock, "{} pieces, {} of them taken from what lay about", told.pieces, near.len());
    }
    /// A measurement, not a check (`cargo test --release measure_snow -- --ignored --nocapture`): which paces break a lump
    /// of each size (in steps of a twentieth of snow_break_pace, 0.6 to 1.6 of it: `x` broke), dropped onto the ice, onto
    /// the snow and flown at the fence; how far one set going along the open snow and the ice goes before it lies still.
    #[test]
    #[ignore]
    fn measure_snow() {
        let secs = |s: f32| (s * TICK_HZ as f32).round() as u32;
        let mut r = field(1, [37.5, -19.]);
        let ice = ground(&r, 2., -50.);
        let snow = ground(&r, BY_FENCE[0], BY_FENCE[1]);
        let fall = |v: f32| v * v / (2. * GRAVITY);
        let scan = |r: &mut Room, breaks: &mut dyn FnMut(&mut Room, f32) -> bool| {
            let marks: String = (0..=20).map(|k| if breaks(r, 0.6 + 0.05 * k as f32) { 'x' } else { '.' }).collect();
            let first = marks.find('x').map_or(f32::NAN, |k| 0.6 + 0.05 * k as f32);
            format!("{marks} from x{first:.2}")
        };
        eprintln!("MEASURE tick_hz {}", TICK_HZ);
        for radius in [0.10f32, 0.17, 0.25, 0.36, 0.45, 0.55] {
            let (hard, soft) = (snow_break_pace(radius, false), snow_break_pace(radius, true));
            let on_ice = scan(&mut r, &mut |r, k| let_go(r, radius, ice + Vector::Y * (radius + fall(k * hard)), Vector::ZERO));
            let on_snow = scan(&mut r, &mut |r, k| let_go(r, radius, snow + Vector::Y * (radius + fall(k * soft)), Vector::ZERO));
            let off = r.map.point([FENCE + radius + 0.3, 0., BY_FENCE[1]]);
            let at = Vector::new(off.x, snow.y + radius + 0.5, off.z);
            let fence = scan(&mut r, &mut |r, k| let_go(r, radius, at, Vector::new(-k * hard, 0., 0.)));
            eprintln!("MEASURE r {radius:.2} hard {hard:.2} soft {soft:.2} | ice {on_ice} | snow {on_snow} | fence {fence}");
        }
        for (name, place) in [("snow", ground(&r, OPEN[0], OPEN[1])), ("ice", ice)] {
            for v in [1f32, 2., 3., 5.] {
                let radius = 0.25;
                let lump = set_down(&mut r, radius, place + Vector::Y * (radius + 0.01));
                for _ in 0..secs(1.) {
                    r.step();
                }
                let start = lump_at(&r, lump);
                let body = r.snow_body(lump);
                r.physics.bodies[body].set_linvel(Vector::new(v, 0., 0.), true);
                let mut still = 0.;
                for t in 0..secs(8.) {
                    r.step();
                    if r.physics.bodies[body].linvel().length() < 0.05 {
                        still = t as f32 / TICK_HZ as f32;
                        break;
                    }
                }
                let end = lump_at(&r, lump);
                eprintln!("MEASURE roll on {name} r 0.25 at {v} m/s: {:.2} m in {still:.2} s, now r {:.3}", Vector::new(end.x - start.x, 0., end.z - start.z).length(), r.snow.lumps[lump].radius);
                r.snow_stock(lump);
            }
        }
    }

    /// A snowball let fly by guest 1 from `from` at `velocity` (as if just thrown out of its hand).
    fn let_fly(r: &mut Room, from: Vector, velocity: Vector) -> usize {
        let lump = r.snow_take().unwrap();
        r.snow_size(lump, SNOW_MIN);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_translation(from, true);
        r.snow_loose(lump, velocity);
        (r.snow.lumps[lump].holder, r.snow.lumps[lump].loosed) = (1, 0);
        r.snow.lumps[lump].grounded = false;
        lump
    }
    /// Guest 2 in a stance (`crouch`, `walk` across, `air` jumping as it comes, else standing), guest 1 `d` metres west;
    /// a snowball thrown flat at `pace` from guest 1's hand at guest 2's middle + `aim` (up, sideways). What was told
    /// within two seconds: (whom it caught, who threw it, kind) of the first puff, and guest 2's velocity after it.
    fn throw_at(r: &mut Room, stance: &str, d: f32, pace: f32, aim: Vector) -> Option<(Vec<i32>, i32, u8)> {
        let home = r.map.point([OPEN[0], 0., OPEN[1]]);
        r.warp(2, Vector::new(home.x, r.physics.bodies[r.players[&2].body].translation().y, home.z), None);
        let two = r.physics.bodies[r.players[&2].body].translation();
        r.warp(1, two + Vector::new(-d, 0., 0.), None);
        let mut input = |r: &mut Room, jump: bool| {
            let seq = r.tick as u32 + 1;
            let i = Input { seq, crouch: stance == "crouch", jump, direction: if stance == "walk" { [0., 1.] } else { [0., 0.] }, ..Default::default() };
            r.input(2, i).unwrap();
        };
        for _ in 0..crate::ticks(0.8) {
            input(r, false);
            r.step();
        }
        let q = r.physics.bodies[r.players[&2].body].translation();
        let v = r.physics.bodies[r.players[&2].body].linvel();
        let flight = (d - 0.5) / pace;
        let target = q + Vector::new(v.x, 0., v.z) * flight + aim;
        let from = r.physics.bodies[r.players[&1].body].translation() + Vector::new(0.5, 0.5, 0.);
        // (Aimed over the drop it makes on the way.)
        let to = target - from;
        let velocity = Vector::new(to.x / flight, to.y / flight + 0.5 * GRAVITY * flight, to.z / flight);
        let serial = r.snow.serial;
        let lump = let_fly(r, from, velocity);
        let mut told = None;
        for t in 0..crate::ticks(2.) {
            input(r, stance == "air" && t == ((flight - 0.12).max(0.) * TICK_HZ as f32) as u64);
            r.step();
            if told.is_none() && r.snow.serial > serial {
                let p = r.snow.puffs.iter().find(|p| p.n == serial + 1).unwrap();
                told = Some((p.hit.clone(), p.by, p.kind));
            }
        }
        if r.snow.lumps[lump].state != LumpState::Stock {
            r.snow_stock(lump);
        }
        r.snow.nudged.clear();
        told
    }
    #[test]
    fn a_snowball_that_touches_somebody_in_any_stance_is_told_as_a_hit_on_them_and_one_wide_of_them_is_not() {
        let mut r = field(2, OPEN);
        for stance in ["stand", "crouch", "walk", "air"] {
            let middle = if stance == "crouch" { 0. } else { 0.3 };
            for (part, aim) in [("legs", Vector::new(0., -0.55 * (stance != "crouch") as u8 as f32, 0.)), ("body", Vector::new(0., middle, 0.)), ("head", Vector::new(0., 0.35 + middle, 0.))] {
                if stance == "air" && part == "legs" {
                    // (A jump as it comes takes the legs over a ball aimed at them where they stood.)
                    continue;
                }
                let told = throw_at(&mut r, stance, 4., 12., aim);
                let (hit, by, _) = told.clone().unwrap_or_default();
                assert!(hit == vec![2] && by == 1, "{stance}, at the {part}: caught guest 2, thrown by guest 1: {told:?}");
            }
            // Grazing the side of the head (the capsule's edge): a hit, though it flies on.
            let told = throw_at(&mut r, stance, 4., 12., Vector::new(0., 0.35 + middle, crate::world::PLAYER_RADIUS + 0.07));
            assert!(told.as_ref().is_some_and(|t| t.0 == vec![2]), "{stance}, grazed: {told:?}");
            // Half a metre wide: nobody.
            let told = throw_at(&mut r, stance, 4., 12., Vector::new(0., middle, -0.6));
            assert!(told.as_ref().map_or(true, |t| t.0.is_empty()), "{stance}, wide: {told:?}");
        }
        // Soft (a lob at a walk's pace that does not break on them): still a hit, a puff of its snow.
        let told = throw_at(&mut r, "stand", 2.5, 3.2, Vector::new(0., 0.3, 0.));
        assert!(told.as_ref().is_some_and(|t| t.0 == vec![2] && t.2 == 0), "soft: {told:?}");
        assert!(r.snow.marks.get(&1).copied().unwrap_or(0) >= 13, "guest 1's hits are counted: {:?}", r.snow.marks);
    }
    #[test]
    fn a_snowball_staggers_whom_it_hits_a_little_and_never_the_seated_riders_or_quest_teams() {
        let mut r = field(2, OPEN);
        let nudge = |r: &mut Room| -> f32 {
            let v0 = r.physics.bodies[r.players[&2].body].linvel();
            let at0 = r.physics.bodies[r.players[&2].body].translation();
            r.snow.nudged.clear();
            let tick = r.tick;
            r.snow_caught(vec![(2, 1, Vector::new(14., -1., 0.), snow_mass(SNOW_MIN))], &[]);
            let pushed = r.snow.nudged.get(&2) == Some(&tick);
            r.snow_push();
            let v = r.physics.bodies[r.players[&2].body].linvel() - v0;
            for _ in 0..crate::ticks(0.5) {
                r.step();
            }
            let moved = r.physics.bodies[r.players[&2].body].translation() - at0;
            eprintln!("nudge pushed {pushed} dv {:.2?} moved {:.3} m", v.to_array(), Vector::new(moved.x, 0., moved.z).length());
            if pushed { v.x } else { 0. }
        };
        let dv = nudge(&mut r);
        assert!(dv > 0.5 && dv <= SNOW_NUDGE_MOST + 0.01, "a hard snowball pushes along its way: {dv:.2}");
        // Not twice in a moment.
        let tick = r.tick;
        r.snow.nudged.insert(2, tick);
        r.snow_caught(vec![(2, 1, Vector::new(14., 0., 0.), 0.3)], &[]);
        assert_eq!(r.snow.nudged[&2], tick, "rate-limited");
        // A big lump: no more than the cap.
        r.snow.nudged.clear();
        let v0 = r.physics.bodies[r.players[&2].body].linvel();
        r.snow_caught(vec![(2, 1, Vector::new(8., 0., 0.), snow_mass(0.4))], &[]);
        r.snow_push();
        let dv = (r.physics.bodies[r.players[&2].body].linvel() - v0).length();
        assert!(dv <= SNOW_NUDGE_MOST + 0.01, "capped: {dv:.2}");
        // Knocked down by it: the knock is its own.
        r.snow.nudged.clear();
        r.snow_caught(vec![(2, 1, Vector::new(8., 0., 0.), 0.3)], &[(2, Vector::X)]);
        assert!(!r.snow.nudged.contains_key(&2), "knocked, not nudged");
        // Riding, of a quest team, seated: never.
        r.activities.berths[0] = 2;
        assert_eq!(nudge(&mut r), 0., "a rider");
        r.activities.berths[0] = 0;
        r.quest.teams.insert(2, 0);
        assert_eq!(nudge(&mut r), 0., "a quest team");
        r.quest.teams.remove(&2);
        assert!(nudge(&mut r) > 0.5, "and on their feet again");
        r.players.get_mut(&2).unwrap().seat = Some(0);
        assert_eq!(nudge(&mut r), 0., "seated");
    }

    /// `n` lumps of `rad` thrown at `v` m/s at lump `part` of the estate's first snowman from 3 m, each at another tick:
    /// how many took something off it, and how many all of it.
    fn snowman_shots_at(rad: f32, v: f32, part: usize, n: usize) -> (usize, usize) {
        snowman_shots_at_fight(rad, v, part, n, 2)
    }
    /// The same with the host's snow fight at `fight` (0 off .. 3 wild).
    fn snowman_shots_at_fight(rad: f32, v: f32, part: usize, n: usize, fight: u8) -> (usize, usize) {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let def = map.snowmen[0].clone();
        let (mut parted, mut whole) = (0, 0);
        for k in 0..n {
            let mut r = field(1, [def.at[0] - 8., def.at[2] + 6.]);
            r.snow.fight = fight;
            let man = r.snow.men.iter().position(|m| m.as_ref().is_some_and(|m| m.authored == 0)).unwrap();
            let lumps = r.snow.men[man].clone().unwrap().lumps;
            for _ in 0..k {
                r.step();
            }
            let target = lump_at(&r, lumps[part.min(lumps.len() - 1)]);
            let from = target + Vector::new(-3., 0.1 + 0.004 * k as f32, 0.01 * k as f32);
            let ball = set_down(&mut r, rad, from);
            let body = r.snow_body(ball);
            let way = (target - from).normalize();
            r.physics.bodies[body].set_linvel(way * v + Vector::Y * (3. / v) * 4.9, true);
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let after = r.snow.men[man].as_ref().map_or(0, |m| m.lumps.len());
            parted += (after < lumps.len()) as usize;
            whole += (after == 0) as usize;
        }
        (parted, whole)
    }
    /// What lumps thrown at the estate's first snowman do to it: `cargo test --release snowman_shots -- --ignored --nocapture`.
    #[test]
    #[ignore]
    fn snowman_shots() {
        for (rad, v) in [(0.10f32, 14.0f32), (0.10, 3.5), (0.17, 14.), (0.25, 7.8), (0.36, 3.4)] {
            let line: Vec<String> = (0..3).map(|part| { let (p, w) = snowman_shots_at(rad, v, part, 24); format!("lump{part} {p}/24 (all apart {w})") }).collect();
            eprintln!("snowman_shots r {rad} v {v}: {}", line.join(" "));
        }
    }
    #[test]
    fn a_snowman_comes_apart_by_chance_a_snowball_now_and_then_takes_its_head_off_a_big_lump_nearly_always_all_of_it() {
        // (2.25; before, every one of these took the whole snowman apart.)
        let (heads, whole) = snowman_shots_at(0.10, 14., 2, 24);
        assert!((1..=12).contains(&heads) && whole == 0, "snowballs at its head: {heads}/24 heads off, {whole} all apart");
        let (_, whole) = snowman_shots_at(0.36, 3.4, 0, 12);
        assert!(whole >= 9, "a big lump at its foot: {whole}/12 all apart");
    }
    #[test]
    fn the_hosts_snow_fight_switch_is_about_players_only_snowmen_come_apart_the_same_at_every_level() {
        // Owner, 10 Dec 19:15: «off» stops only knock-downs of players; snowmen keep breaking by chance at every level.
        for (rad, v, part, n) in [(0.10f32, 14.0f32, 2usize, 24usize), (0.10, 14., 0, 24), (0.36, 3.4, 0, 8)] {
            let normal = snowman_shots_at_fight(rad, v, part, n, 2);
            for fight in [0u8, 1, 3] {
                assert_eq!(snowman_shots_at_fight(rad, v, part, n, fight), normal, "snowman r {rad} v {v} lump {part}: level {fight} vs normal");
            }
            if rad < 0.2 && part == 2 {
                // (at the head: 28 % a ball; at the foot only 12 %, so 24 dice may all miss there)
                assert!(normal.0 >= 1, "snowballs do take something off now and then even with the fight off: {normal:?}");
            }
        }
        // ...while the same switch does scale players: off never, wild at least as often as normal.
        let c = |f: usize| snow_fell_chance(0.10, 14., SNOW_FELL_FIGHT[f]);
        assert_eq!(c(0), 0.);
        assert!(c(1) < c(2) && c(2) < c(3), "players: {} {} {}", c(1), c(2), c(3));
    }
    // ---- 2.25: knocked down by chance
    #[test]
    fn snow_fell_table() {
        // (r, v) as thrown standing: the table in the constants' comment.
        let rows = [(0.10, 14.), (0.10, 3.5), (0.10, 19.), (0.13, 14.), (0.17, 14.), (0.20, 12.9), (0.25, 7.8), (0.30, 5.0), (0.36, 3.4), (0.45, 2.1), (0.55, 1.3), (0.36, 5.)];
        let table: Vec<String> = rows.iter().map(|(r, v)| format!("{r:.2}@{v:.1} {:.1}%", 100. * snow_fell_chance(*r, *v, 1.))).collect();
        eprintln!("snow_fell_table {}", table.join(" | "));
        let c = |r: f32, v: f32| snow_fell_chance(r, v, 1.);
        assert!((0.12..=0.18).contains(&c(0.10, 14.)), "an ordinary snowball thrown hard {:.3}", c(0.10, 14.));
        assert!((0.03..=0.06).contains(&c(0.10, 3.5)), "tossed {:.3}", c(0.10, 3.5));
        assert!((0.60..=0.75).contains(&c(0.25, 7.8)), "knee-high thrown hard {:.3}", c(0.25, 7.8));
        assert!(c(0.36, 3.4) > 0.9 && c(0.45, 2.1) > 0.95 && c(0.55, 1.3) > 0.99, "the big ones nearly always");
        assert!(snow_fell_chance(0.10, 14., SNOW_FELL_HEAD) / c(0.10, 14.) > 1.4, "a head hit about half again");
        assert!(snow_fell_chance(0.10, 14., SNOW_FELL_CROUCHED) < c(0.10, 14.), "crouched less");
        // Rises with size and pace, never past 1, nothing under SNOW_FELL_SLOWEST or with the fight off.
        for k in 0..45 {
            let r = 0.10 + k as f32 * 0.01;
            for j in 0..40 {
                let v = 2. + j as f32 * 0.5;
                let p = c(r, v);
                assert!((0. ..1.).contains(&p) || p == 1., "bounds {r} {v} {p}");
                assert!(c(r + 0.01, v) >= p && c(r, v + 0.5) >= p, "monotonic at {r} {v}");
            }
            assert_eq!(c(r, snow_fell_slowest(r) - 0.01), 0.);
            assert_eq!(snow_fell_chance(r, 10., 0.), 0.);
        }
        assert_eq!(snow_fell_chance(0.2, f32::NAN, 1.), 0.);
    }
    #[test]
    fn snow_dice_are_the_same_each_run_and_even() {
        assert_eq!(snow_dice(1234, 18, 2), snow_dice(1234, 18, 2));
        assert_ne!(snow_dice(1234, 18, 2), snow_dice(1235, 18, 2));
        assert_ne!(snow_dice(1234, 18, 2), snow_dice(1234, 19, 2));
        assert_ne!(snow_dice(1234, 18, 2), snow_dice(1234, 18, 3));
        // Even: a 15 % chance comes up 15 % of the time over consecutive ticks (as a stream of throws would roll).
        let n = 20_000;
        let mut under = [0u32; 10];
        for t in 0..n {
            let d = snow_dice(5000 + t as u64 * 7, (t % 40) as usize, 1 + (t % 3) as i32);
            assert!((0. ..1.).contains(&d));
            under[(d * 10.) as usize] += 1;
        }
        assert!(under.iter().all(|u| (1800..2200).contains(u)), "deciles {under:?}");
    }
    /// The roll itself against a room's guest 2 (a lump of `r` at `v` m/s; by guest 1 when `by`): whether it went down.
    fn roll(r: &mut Room, lump: usize, rad: f32, v: f32, by: i32) -> bool {
        let q = r.physics.bodies[r.players[&2].body].translation();
        r.snow.rolls.clear();
        r.snow_fell(lump, 2, by, rad, Vector::new(v, 0., 0.), q - Vector::new(0.25, 0., 0.)).is_some()
    }
    #[test]
    fn nobody_is_knocked_down_again_at_once_by_one_thrower_twice_or_where_they_should_not_be() {
        let mut r = field(2, OPEN);
        let two = r.physics.bodies[r.players[&2].body].translation();
        let lump = set_down(&mut r, 0.45, two + Vector::new(-3., 0.2, 0.));
        r.step();
        // (A lump of 0.45 at 8 m/s: 99.99 %.)
        assert!(snow_fell_chance(0.45, 8., 1.) > 0.999);
        assert!(roll(&mut r, lump, 0.45, 8., 1), "knocked down");
        assert_eq!((r.snow.downs.get(&1), r.snow.felled.contains_key(&1)), (Some(&1), true), "counted for the thrower");
        // Down, then up: calm for SNOW_FELL_CALM after.
        r.snow.felled.clear();
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "while it is fresh");
        r.tick += SNOW_FELL_CALM - 1;
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "a moment before calm is over");
        r.tick += 2;
        assert!(roll(&mut r, lump, 0.45, 8., 0), "after");
        // A thrower knocks somebody down at most once in SNOW_FELL_THROWER_EVERY.
        r.snow.downed.clear();
        r.snow.felled.insert(1, r.tick);
        r.tick += SNOW_FELL_THROWER_EVERY - 1;
        assert!(!roll(&mut r, lump, 0.45, 8., 1), "the thrower's cooldown");
        assert!(roll(&mut r, lump, 0.45, 8., 0), "another (unknown) thrower's ball");
        r.snow.downed.clear();
        r.tick += 2;
        assert!(roll(&mut r, lump, 0.45, 8., 1), "the thrower again after");
        r.snow.downed.clear();
        // One roll a blow.
        r.snow.rolls.clear();
        assert!(r.snow_fell(lump, 2, 0, 0.45, Vector::new(8., 0., 0.), two).is_some());
        r.snow.downed.clear();
        assert!(r.snow_fell(lump, 2, 0, 0.45, Vector::new(8., 0., 0.), two).is_none(), "rolled for already");
        // Never by one's own ball, nor riding, on a quest, flying, seated (seat stands in for it), nor with the fight off.
        r.snow.downed.clear();
        assert!(!roll(&mut r, lump, 0.45, 8., 2), "own ball");
        r.activities.berths[0] = 2;
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "a rider");
        r.activities.berths[0] = 0;
        r.quest.teams.insert(2, 0);
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "a quest team");
        r.quest.teams.remove(&2);
        r.players.get_mut(&2).unwrap().role.flying = true;
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "an operator flying");
        r.players.get_mut(&2).unwrap().role.flying = false;
        r.snow.fight = 0;
        assert!(!roll(&mut r, lump, 0.45, 8., 0), "the host's snow fight off");
        r.snow.fight = 2;
        assert!(roll(&mut r, lump, 0.45, 8., 0), "and on again");
        // The host's word only.
        assert!(r.snow_fight(1, 0).is_err() && r.snow.fight == 2);
        r.players.get_mut(&1).unwrap().role.kind = StageRole::Host;
        assert!(r.snow_fight(1, 3).is_ok() && r.snow.fight == 3 && r.snow_fight(1, 4).is_err());
        // The same switch inside the host's quest command, the one action name the Luxon adapter already forwards.
        let quest = |level: u32| {
            serde_json::from_value::<crate::world::Action>(json!({"action":"quest","command":{"do":"snow_fight","level":level}})).unwrap()
        };
        assert!(r.action(1, quest(1)).is_ok() && r.snow.fight == 1);
        assert!(r.action(1, quest(4)).is_err() && r.snow.fight == 1);
        r.players.get_mut(&1).unwrap().role.kind = StageRole::Guest;
        assert!(r.action(1, quest(0)).is_err() && r.snow.fight == 1, "a guest cannot");
        r.players.get_mut(&1).unwrap().role.kind = StageRole::Host;
        assert!(r.action(1, quest(0)).is_ok() && r.snow.fight == 0);
        // It survives a restart the way the room levels do (the evening's checkpoint), and normal is left out of it.
        let mark = r.evening_mark();
        assert!(r.action(1, quest(3)).is_ok() && r.evening_mark() != mark, "a change is saved");
        let disk = serde_json::to_vec(&r.saved()).unwrap();
        let again = Room::restore(serde_json::from_slice(&disk).unwrap(), r.map.clone(), 9).unwrap();
        assert_eq!(again.snow.fight, 3);
        assert_eq!(serde_json::from_slice::<Value>(&disk).unwrap()["evening"]["snow_fight"], 3);
        assert!(r.action(1, quest(2)).is_ok());
        let disk = serde_json::to_value(r.saved()).unwrap();
        assert!(disk["evening"].get("snow_fight").map_or(true, |v| v.is_null()), "normal is not written");
        let mut wild = disk.clone();
        wild["evening"] = json!({"minutes":0,"board":false,"team_names":[],"results":[],"people":[],"snow_fight":9});
        assert!(Room::restore(serde_json::from_value(wild).unwrap(), r.map.clone(), 9).is_err(), "a bad level is refused");
    }
    #[test]
    fn nobody_is_knocked_down_near_a_drop() {
        let mut r = field(2, OPEN);
        let two = r.physics.bodies[r.players[&2].body].translation();
        let (collider, feet) = (r.players[&2].collider, two.y - r.players[&2].half());
        assert!(!r.snow_near_drop(collider, two, feet), "open snow is no drop");
        // Two metres up over the open snow (on a ledge's edge as far as the rays see): everything round falls away.
        assert!(r.snow_near_drop(collider, two + Vector::Y * 2., feet + 2.), "above a drop");
        // Half a metre up (a step or two): no drop yet.
        assert!(!r.snow_near_drop(collider, two + Vector::Y * 0.5, feet + 0.5), "a step is no drop");
    }
    #[test]
    fn knock_down_rates_over_many_throws_are_near_the_table() {
        // 2000 blows each of three sizes, at consecutive ticks on lumps and people, by the world's own dice.
        for (rad, v) in [(0.10f32, 14.0f32), (0.25, 7.8), (0.45, 2.1)] {
            let want = snow_fell_chance(rad, v, 1.);
            let n = 2000;
            let down = (0..n).filter(|t| snow_dice(10_000 + *t as u64 * 37, (*t % 60) as usize, 2 + (*t % 5) as i32) < want).count();
            let got = down as f32 / n as f32;
            eprintln!("knock_down_rates r {rad} v {v} want {want:.3} got {got:.3} ({down}/{n})");
            assert!((got - want).abs() < 0.03, "r {rad}: {got} against {want}");
        }
    }
    /// RED (2.25): "a snowball that hits a player shows no hit". Thrown from a hand at a guest in every stance, from 3, 8
    /// and 15 m, hard and lobbed, at the legs, body, head and past their side: how many balls that touched the body
    /// (centre within the capsule's reach) were told as a hit on it. `cargo test --release hit_matrix -- --ignored --nocapture`.
    #[test]
    #[ignore]
    fn hit_matrix() {
        let mut r = field(2, OPEN);
        let home = r.physics.bodies[r.players[&2].body].translation();
        let mut seq = 0u32;
        let mut rows: Vec<String> = Vec::new();
        let (mut touched, mut told) = (0, 0);
        for stance in ["stand", "walk", "sprint", "crouch", "air"] {
            for d in [3f32, 8., 15.] {
                for (strength, lob) in [(1f32, false), (1., true), (0.6, false), (0.35, false)] {
                    for (aim_h, side) in [(0.35f32, 0f32), (1.0, 0.), (1.45, 0.), (1.0, 0.22), (1.45, 0.24)] {
                        // Guest 2 back home, settled, in its stance.
                        r.warp(2, home, None);
                        r.warp(1, home + Vector::new(-d, 0., 0.), None);
                        let input = |seq: &mut u32, jump: bool| {
                            *seq += 1;
                            Input { seq: *seq, yaw: 0., crouch: stance == "crouch", sprint: stance == "sprint", jump,
                                direction: if stance == "walk" || stance == "sprint" { [0., 1.] } else { [0., 0.] }, ..Default::default() }
                        };
                        for _ in 0..crate::ticks(0.8) {
                            let i = input(&mut seq, false);
                            r.input(2, i).unwrap();
                            r.step();
                        }
                        let feet = r.physics.bodies[r.players[&2].body].translation().y - if stance == "crouch" { 0.5 } else { 0.85 };
                        let v2 = r.physics.bodies[r.players[&2].body].linvel();
                        let pace = 14. * (0.25 + 0.75 * strength);
                        let from = r.physics.bodies[r.players[&1].body].translation() + Vector::new(0.5, 0.65, 0.);
                        // Where the guest will be when it comes (led as a thrower leads a walker).
                        let flight = d / pace;
                        let mut target = r.physics.bodies[r.players[&2].body].translation() + Vector::new(v2.x, 0., v2.z) * flight;
                        target.y = feet + aim_h;
                        target.z += side;
                        let to = target - from;
                        let flat = Vector::new(to.x, 0., to.z).length();
                        let g = GRAVITY;
                        let disc = pace.powi(4) - g * (g * flat * flat + 2. * to.y * pace * pace);
                        if disc < 0. {
                            rows.push(format!("{stance:6} {d:4.0}m s{strength:.2} lob{} h{aim_h:.2} side{side:.2}: out of reach", lob as u8));
                            continue;
                        }
                        let tan = (pace * pace + if lob { disc.sqrt() } else { -disc.sqrt() }) / (g * flat);
                        let pitch = tan.atan();
                        let flat_way = Vector::new(to.x, 0., to.z) / flat;
                        let velocity = flat_way * pace * pitch.cos() + Vector::Y * pace * pitch.sin();
                        let air_time = flat / (pace * pitch.cos());
                        let lump = r.snow_take().unwrap();
                        r.snow_size(lump, SNOW_MIN);
                        let body = r.snow_body(lump);
                        r.physics.bodies[body].set_translation(from, true);
                        r.snow_loose(lump, velocity);
                        (r.snow.lumps[lump].holder, r.snow.lumps[lump].loosed) = (1, 0);
                        r.snow.lumps[lump].grounded = false;
                        let serial = r.snow.serial;
                        let (mut contact, mut outcome, mut least) = (None::<u32>, "flew on".to_string(), f32::MAX);
                        let jump_at = ((air_time - 0.3).max(0.) * TICK_HZ as f32) as u32;
                        for t in 0..crate::ticks(2.5) as u32 {
                            let i = input(&mut seq, stance == "air" && t == jump_at);
                            r.input(2, i).unwrap();
                            r.step();
                            let q = r.physics.bodies[r.players[&2].body].translation();
                            let half = if stance == "crouch" { 0.5 } else { 0.85 };
                            if r.snow.lumps[lump].state == LumpState::Loose {
                                let at = lump_at(&r, lump);
                                let y = at.y.clamp(q.y - half + crate::world::PLAYER_RADIUS, q.y + half - crate::world::PLAYER_RADIUS);
                                let gap = at.distance(Vector::new(q.x, y, q.z));
                                least = least.min(gap);
                                if contact.is_none() && gap < crate::world::PLAYER_RADIUS + SNOW_MIN + 0.03 {
                                    contact = Some(t);
                                }
                            }
                            if r.snow.serial > serial {
                                let p = r.snow.puffs.last().unwrap();
                                outcome = format!("burst t{t} hit {:?} at h{:.2}", p.hit, p.at[1] - feet);
                                break;
                            }
                            if r.snow.lumps[lump].state == LumpState::Loose && r.snow.lumps[lump].pace < 0.3 && t > 10 {
                                outcome = "lies whole".into();
                                break;
                            }
                        }
                        if r.snow.lumps[lump].state != LumpState::Stock {
                            r.snow_stock(lump);
                        }
                        let hit = outcome.contains("[2]");
                        if contact.is_some() {
                            touched += 1;
                            told += hit as u32;
                        }
                        rows.push(format!("{stance:6} {d:4.0}m s{strength:.2} lob{} h{aim_h:.2} side{side:.2}: touch {} least {least:.2} {outcome}",
                            lob as u8, contact.map_or("-".into(), |t| format!("t{t}"))));
                        for _ in 0..crate::ticks(0.6) {
                            r.step();
                        }
                    }
                }
            }
        }
        for row in &rows {
            eprintln!("HITM {row}");
        }
        eprintln!("HITM SUMMARY touched {touched} told {told}");
    }
}
#[cfg(test)]
mod hit_place {
    use super::*;
    use crate::physics::*;
    /// Where on the grounds a snow fight can be staged for the stand (agent hit): snow underfoot all along a 20 m line,
    /// nothing in the way of a throw at 0.5-1.6 m along it. `cargo test --release --lib hit_place -- --ignored --nocapture`.
    #[test]
    #[ignore]
    fn hit_place() {
        let map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let r = Room::new("place".into(), map, 1).unwrap();
        let mut found = Vec::new();
        for x in (-44..46).step_by(2) {
            for z in (-68..31).step_by(2) {
                for (dx, dz) in [(1f32, 0f32), (0., 1.)] {
                    let start = r.map.point([x as f32, 0., z as f32]);
                    let mut ok = true;
                    let mut ys = Vec::new();
                    for k in 0..=20 {
                        let (mx, mz) = (x as f32 + dx * k as f32, z as f32 + dz * k as f32);
                        let top = r.physics.cast_ray(&Ray::new(r.map.point([mx, 6., mz]), Vector::NEG_Y), 9., true, QueryFilter::default().exclude_sensors());
                        let Some((_, d)) = top else { ok = false; break };
                        let y = r.map.point([mx, 6., mz]).y - d;
                        ys.push(y);
                        if !r.map.snowy(r.map.point([mx, 0., mz]).x, y, r.map.point([mx, 0., mz]).z) { ok = false; break; }
                    }
                    if !ok || ys.iter().cloned().fold(f32::MIN, f32::max) - ys.iter().cloned().fold(f32::MAX, f32::min) > 0.4 { continue; }
                    let y0 = ys[0];
                    for h in [0.5f32, 1.0, 1.6] {
                        for side in [-1f32, 0., 1.] {
                            let a = Vector::new(start.x + dz * side, y0 + h, start.z + dx * side);
                            if r.physics.cast_ray(&Ray::new(a, Vector::new(dx, 0., dz)), 20., true, QueryFilter::default().exclude_sensors()).is_some() { ok = false; }
                        }
                    }
                    if ok { found.push((x, z, dx as i32, dz as i32, y0)); }
                }
            }
        }
        for f in &found { eprintln!("HITPLACE map x {} z {} along ({}, {}) ground {:.2}", f.0, f.1, f.2, f.3, f.4); }
        eprintln!("HITPLACE {} lines", found.len());
    }
}
