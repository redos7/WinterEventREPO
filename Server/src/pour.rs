// How a drink leaves its vessel. A vessel is its inner wall turned about its axis (the client's LiquidShape.Kinds, checked by
// a test). Leaning, it keeps what fits under a plane through the lowest point of its lip; what stands over that runs off, as
// water runs over a weir: the higher it stands, the wider and the faster. Amounts are parts of a full drink (1: as served).
// The mod runs the same rule (Mod/DrinkPour.cs), so that a stream is seen the moment one tips; the world's amount is the true one.

pub(crate) struct Vessel {
    /// Where the drink as served stands, and the top of the inner wall (m over the model's foot).
    level: f32,
    lip: f32,
    /// The inner wall from the bottom up: height, radius.
    wall: &'static [(f32, f32)],
}
pub(crate) const VESSELS: [Vessel; 6] = [
    Vessel { level: 0.1340, lip: 0.1440, wall: &[(0.0160, 0.), (0.0160, 0.0466), (0.0171, 0.0506), (0.0200, 0.0534), (0.0240, 0.0546), (0.0300, 0.0547), (0.0600, 0.0552), (0.1000, 0.0551), (0.1250, 0.0552), (0.1345, 0.0549), (0.1380, 0.0552), (0.1420, 0.0568), (0.1440, 0.0576)] },
    Vessel { level: 0.1445, lip: 0.1500, wall: &[(0.0095, 0.), (0.0095, 0.0520), (0.0110, 0.0560), (0.0140, 0.0600), (0.0180, 0.0640), (0.0220, 0.0700), (0.0300, 0.0760), (0.0400, 0.0818), (0.0500, 0.0870), (0.0600, 0.0910), (0.0700, 0.0944), (0.0800, 0.0972), (0.0900, 0.0996), (0.1000, 0.1010), (0.1100, 0.1024), (0.1200, 0.1033), (0.1300, 0.1035), (0.1350, 0.1025), (0.1400, 0.1005), (0.1455, 0.0987), (0.1500, 0.0998)] },
    Vessel { level: 0.1200, lip: 0.1420, wall: &[(0.0200, 0.), (0.0200, 0.0240), (0.0215, 0.0290), (0.0250, 0.0340), (0.0300, 0.0420), (0.0320, 0.0467), (0.0360, 0.0507), (0.0420, 0.0546), (0.0460, 0.0568), (0.0520, 0.0604), (0.0580, 0.0635), (0.0640, 0.0662), (0.0700, 0.0678), (0.0760, 0.0700), (0.0820, 0.0717), (0.0880, 0.0728), (0.0940, 0.0736), (0.1000, 0.0744), (0.1060, 0.0748), (0.1120, 0.0742), (0.1180, 0.0725), (0.1225, 0.0712), (0.1260, 0.0721), (0.1300, 0.0731), (0.1340, 0.0752), (0.1380, 0.0774), (0.1420, 0.0790)] },
    Vessel { level: 0.1318, lip: 0.1400, wall: &[(0.0560, 0.), (0.0580, 0.0150), (0.0600, 0.0205), (0.0620, 0.0250), (0.0660, 0.0300), (0.0700, 0.0328), (0.0740, 0.0352), (0.0800, 0.0381), (0.0840, 0.0394), (0.0880, 0.0404), (0.0920, 0.0420), (0.0960, 0.0426), (0.1000, 0.0434), (0.1040, 0.0440), (0.1080, 0.0444), (0.1120, 0.0451), (0.1160, 0.0458), (0.1200, 0.0462), (0.1250, 0.0466), (0.1320, 0.0475), (0.1340, 0.0480), (0.1380, 0.0487), (0.1400, 0.0494)] },
    Vessel { level: 0.2187, lip: 0.2560, wall: &[(0.1190, 0.), (0.1210, 0.0060), (0.1240, 0.0110), (0.1280, 0.0145), (0.1320, 0.0168), (0.1380, 0.0199), (0.1440, 0.0225), (0.1500, 0.0240), (0.1560, 0.0258), (0.1600, 0.0268), (0.1640, 0.0276), (0.1700, 0.0287), (0.1760, 0.0294), (0.1800, 0.0300), (0.1860, 0.0302), (0.1900, 0.0303), (0.1980, 0.0302), (0.2040, 0.0299), (0.2100, 0.0297), (0.2192, 0.0296), (0.2300, 0.0285), (0.2400, 0.0276), (0.2560, 0.0262)] },
    Vessel { level: 0.1520, lip: 0.1660, wall: &[(0.1060, 0.), (0.1080, 0.0120), (0.1100, 0.0180), (0.1120, 0.0218), (0.1140, 0.0252), (0.1160, 0.0275), (0.1200, 0.0325), (0.1240, 0.0369), (0.1280, 0.0413), (0.1320, 0.0451), (0.1360, 0.0480), (0.1400, 0.0503), (0.1440, 0.0520), (0.1480, 0.0532), (0.1520, 0.0540), (0.1575, 0.0553), (0.1620, 0.0565), (0.1660, 0.0575)] },
];

/// The leans the table knows: every 2.5 degrees from upright to upside down.
const LEANS: usize = 73;
const LEAN_STEP: f32 = 2.5;
/// Water stands so far over an edge before it runs (m): the small grace of a full cup.
const POUR_CLING: f32 = 0.0025;
/// The weir's share of the ideal flow, and the quickest any vessel empties (s for a full drink).
const POUR_WEIR: f32 = 0.8;
const POUR_QUICKEST: f32 = 0.45;
/// How fast the last of it leaves a cup that lies on its side (parts of what is left, a second).
const POUR_LYING: f32 = 4.;
/// A hand is steady: what it holds loses nothing by the swing of its drink, only by a jolt harder than this (m/s²; a walk with its
/// starts and stops pushes a held cup up to 25, a run, a jump or a whirl round 40 to 100), and then so much of a drink a second for each m/s² more.
const HAND_JOLT: f32 = 38.;
const HAND_SLOP: f32 = 0.006;

/// What the rule needs of a vessel, worked out once.
pub(crate) struct Pours {
    /// Part of a full drink that stays in it at each lean.
    holds: [f32; LEANS],
    /// A full drink (m³), and the opening's radius and area.
    full: f32,
    lip: f32,
    mouth: f32,
    /// How near the rim a full drink stands: 1 at the rim, 0 where it takes 55 degrees to reach it.
    near: f32,
}
pub(crate) static POURS: std::sync::LazyLock<[Pours; 6]> = std::sync::LazyLock::new(|| std::array::from_fn(|k| VESSELS[k].pours()));

impl Vessel {
    fn radius(&self, y: f32) -> f32 {
        self.wall.windows(2).filter(|w| y >= w[0].0 - 1e-6 && y <= w[1].0 + 1e-6).map(|w| {
            let run = w[1].0 - w[0].0;
            if run < 1e-6 { w[0].1.max(w[1].1) } else { w[0].1 + (w[1].1 - w[0].1) * ((y - w[0].0) / run).clamp(0., 1.) }
        }).fold(0., f32::max)
    }
    /// What it keeps under the lowest point of its lip, leaning so far (m³), up to `top`.
    fn under_lip(&self, lean: f32, top: f32) -> f32 {
        const SLICES: usize = 400;
        let (bottom, lip_radius) = (self.wall[0].0, self.radius(self.lip));
        let (s, c) = lean.sin_cos();
        let plane = c * self.lip - s * lip_radius;
        let h = (top - bottom) / SLICES as f32;
        (0..SLICES).map(|i| {
            let y = bottom + (i as f32 + 0.5) * h;
            let r = self.radius(y);
            // The part of this slice on the low side of the plane's line, `q` from the middle.
            let q = if s > 1e-5 { (plane - c * y) / s } else if plane > c * y { f32::MAX } else { f32::MIN };
            let part = if q >= r { std::f32::consts::PI * r * r } else if q <= -r { 0. } else { r * r * (std::f32::consts::PI - (q / r).acos()) + q * (r * r - q * q).sqrt() };
            part * h
        }).sum()
    }
    fn pours(&self) -> Pours {
        let lip = self.radius(self.lip);
        let full = self.under_lip(0., self.level);
        let mut holds: [f32; LEANS] = std::array::from_fn(|i| self.under_lip((i as f32 * LEAN_STEP).to_radians(), self.lip) / full);
        // Leaning further it never keeps more; and what a belly would keep of a glass that lies on its side rolls out of it.
        for i in 1..LEANS {
            let lies = ((i as f32 * LEAN_STEP - 75.) / 12.5).clamp(0., 1.);
            holds[i] = holds[i].min(holds[i - 1]) * (1. - lies);
        }
        let first = holds.iter().position(|h| *h < 1.).unwrap_or(LEANS - 1) as f32 * LEAN_STEP;
        Pours { holds, full, lip, mouth: std::f32::consts::PI * lip * lip, near: 1. - (first / 55.).clamp(0., 1.) }
    }
}
impl Pours {
    /// Part of a full drink that stays in the vessel, `lean` (radians) being the angle between its axis and what is up to the drink.
    pub(crate) fn holds(&self, lean: f32) -> f32 {
        let at = (lean.to_degrees() / LEAN_STEP).clamp(0., (LEANS - 1) as f32);
        let i = (at as usize).min(LEANS - 2);
        self.holds[i] + (self.holds[i + 1] - self.holds[i]) * (at - i as f32)
    }
    /// How fast it runs over (parts of a full drink a second).
    pub(crate) fn flow(&self, amount: f32, lean: f32) -> f32 {
        let over = amount - self.holds(lean);
        let head = over * self.full / self.mouth;
        // (The grace is for an upright rim: off a cup that lies down the last of it runs too.)
        if amount <= 0. || over <= 0. || head <= POUR_CLING * ((lean.cos() - 0.2) / 0.6).clamp(0., 1.) { return 0. }
        // A weir as wide as the lip is under water: 2√(2·r·h), so the flow goes with the square of the head.
        // (Lying down, what is left lies along the wall and not over the whole opening: it stands higher and runs sooner.)
        let weir = POUR_WEIR * (4. * 9.81 * self.lip).sqrt() * head * head / self.full;
        (weir + over * POUR_LYING * lean.sin().max(if lean > std::f32::consts::FRAC_PI_2 { 1. } else { 0. }).powi(2)).min(1. / POUR_QUICKEST)
    }
    /// What a jolt throws over the rim of a held cup (parts of a full drink a second).
    pub(crate) fn slops(&self, amount: f32, push: f32) -> f32 {
        (push - HAND_JOLT).max(0.) * HAND_SLOP * ((amount - 0.55) / 0.45).clamp(0., 1.) * self.near
    }
    /// What leaves it in `dt`, never more than stands over the lip.
    pub(crate) fn runs(&self, amount: f32, lean: f32, dt: f32) -> f32 {
        (self.flow(amount, lean) * dt).min((amount - self.holds(lean)).max(0.)).min(amount.max(0.))
    }
}

/// A sip, and a gulp with the key held; and how soon the next one may follow.
const SIP: f32 = 1. / 3.;
const GULP: f32 = 1. / 6.;
const SIP_GAP: u64 = crate::ticks(0.9);
const GULP_GAP: u64 = crate::ticks(0.45);
/// Less than this is a wet bottom, not a drink.
const DREGS: f32 = 0.015;

/// How many loose things float in each as it is served (Mod/DrinkLiquidShape.cs TakeApart): three marshmallows, half a slice of lemon,
/// a star of anise, a sprig and two cranberries. And how much of a drink runs out for each that goes with it.
const TOPPINGS: [u32; 6] = [3, 0, 1, 1, 0, 3];
const TOPPING_GOES: f32 = 0.16;
/// Which of them one eats along (marshmallows, cranberries; the sprig is the first of its three): and how many strangers a cup can hold.
const EATEN: [u8; 6] = [0b111, 0, 0, 0, 0, 0b110];
const EXTRAS: usize = 4;

/// The measure of an amount: begun thirds.
fn sips_of(amount: f32) -> u8 {
    if amount < DREGS { 0 } else { ((amount * CUP_SIPS as f32 - 0.02).ceil() as u8).clamp(1, CUP_SIPS) }
}
impl Drink {
    /// As served.
    fn fill(&mut self) {
        self.sips = CUP_SIPS;
        self.amount = 1.;
        self.slosh = Slosh::default();
        self.mix = None;
        self.bar.clear();
        self.toppings = 0xff;
        self.extras.clear();
        self.swept = 0.;
        self.drunk = None;
        self.flight = None;
        self.idle = 0;
        self.spilled_empty = false;
        self.gulp = None;
    }
    /// The sips were set by themselves: the amount follows.
    fn measure(&mut self) {
        if sips_of(self.amount) != self.sips {
            if self.sips > sips_of(self.amount) { self.gulp = None; self.drunk = None; }
            self.amount = self.sips as f32 / CUP_SIPS as f32;
        }
    }
    fn lose(&mut self, part: f32) {
        self.amount = (self.amount - part).max(0.);
        self.sips = sips_of(self.amount);
        if self.sips == 0 {
            self.amount = 0.;
            self.slosh = Slosh::default();
        }
    }
    /// `part` of a full drink comes in, made up of `of`.
    fn take_in(&mut self, kind: usize, part: f32, of: [f32; 6]) { self.take_in_with(kind, part, of, &[]); }
    /// With so much of the bar's cocktails in it (`of` has the rest).
    fn take_in_with(&mut self, kind: usize, part: f32, of: [f32; 6], bar: &[(u8, f32)]) {
        let own = self.mixed(kind);
        let whole = self.amount + part;
        if whole <= 0. { return; }
        if self.amount <= 0. || !bar.is_empty() || !self.bar.is_empty() || (0..6).any(|k| (own[k] - of[k]).abs() > 1e-3) {
            self.mix = Some(std::array::from_fn(|k| (own[k] * self.amount + of[k] * part) / whole));
        }
        blend_into(&mut self.bar, self.amount, bar, part);
        self.amount = whole;
        self.sips = sips_of(whole);
        self.spilled_empty = false;
    }
    /// What runs over takes a topping along now and then, once the cup leans well over. A little spilt over the rim leaves them.
    /// Says which one went.
    fn sweep(&mut self, kind: usize, out: f32, up: f32) -> Option<(u8, u8)> {
        if up > 0.8 { return None; }
        self.swept += out;
        let left = self.toppings & ((1u16 << TOPPINGS[kind]) - 1) as u8;
        if self.swept < TOPPING_GOES { return None; }
        self.swept = 0.;
        if !self.extras.is_empty() { return Some(self.extras.remove(0)); }
        if left == 0 { return None; }
        let which = left.trailing_zeros();
        self.toppings &= !(1 << which);
        Some((kind as u8, which as u8))
    }
    /// One that can be eaten is, if there is more than one of them.
    fn eat(&mut self, kind: usize) {
        let own = if EATEN[kind] == 0 { 0 } else { self.toppings & EATEN[kind] };
        let guests = self.extras.iter().filter(|e| EATEN[e.0 as usize % 6] >> e.1 & 1 == 1).count();
        if own.count_ones() as usize + guests < 2 { return; }
        if let Some(at) = self.extras.iter().position(|e| EATEN[e.0 as usize % 6] >> e.1 & 1 == 1) { self.extras.remove(at); }
        else { self.toppings &= !(1 << own.trailing_zeros()); }
    }
    fn mixed(&self, kind: usize) -> [f32; 6] {
        self.mix.unwrap_or_else(|| std::array::from_fn(|k| if k == kind { 1. } else { 0. }))
    }
    /// All that is in it, the bar's as well.
    fn blend(&self, kind: usize) -> Blend {
        self.mixed(kind).iter().enumerate().filter(|(_, p)| **p > 0.).map(|(k, p)| (k as u8, *p)).chain(self.bar.iter().copied()).collect()
    }
}

/// What is in a cup, to be kept while the cup itself is put away (a cell of the bag, a save): the kind of its vessel, how much
/// of a full drink, what it is mixed of (nothing said: its own drink) and which toppings float in it. Everything else about a
/// cup (its swing, who drinks from it, its spills) begins anew when it is taken out.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub(crate) struct CupKept {
    pub kind: u8,
    pub amount: f32,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub mix: Option<[f32; 6]>,
    /// The shares of the bar's cocktails in it (an older world passes over them).
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub bar: Vec<(u8, f32)>,
    pub toppings: u8,
    /// Those that came from another cup: (kind, which).
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub extras: Vec<(u8, u8)>,
}
impl Drink {
    pub(crate) fn pack(&mut self, kind: usize) -> CupKept {
        self.measure();
        CupKept { kind: kind as u8, amount: self.amount, mix: self.mix, bar: self.bar.clone(), toppings: self.toppings, extras: self.extras.clone() }
    }
    /// As it was put away, standing still. What a broken save could say is brought within bounds.
    pub(crate) fn unpack(&mut self, kept: &CupKept) {
        self.fill();
        self.amount = if kept.amount.is_finite() { kept.amount.clamp(0., 1.2) } else { 1. };
        let bar = if kept.bar.len() <= 12 && kept.bar.iter().all(|b| cocktail(b.0) && b.1.is_finite() && b.1 >= 0.) { kept.bar.clone() } else { vec![] };
        self.mix = kept.mix.filter(|m| m.iter().all(|p| p.is_finite() && *p >= 0.) && (m.iter().sum::<f32>() + bar.iter().map(|b| b.1).sum::<f32>() - 1.).abs() < 0.05);
        self.bar = if self.mix.is_some() { bar } else { vec![] };
        self.toppings = kept.toppings;
        self.extras = kept.extras.iter().copied().filter(|e| (e.0 as usize) < 6 && (e.1 as u32) < TOPPINGS[e.0 as usize]).take(EXTRAS).collect();
        self.lose(0.);
    }
}

/// The lean of a drink's surface off level: a damped spring at the vessel's first sloshing mode, driven by what the cup is
/// pushed by, as the mod draws it (Mod/DrinkLiquid.cs Slosh). x and z of the surface's normal over its y.
#[derive(Clone, Copy, Default)]
struct Slosh {
    tilt: [f32; 2],
    spin: [f32; 2],
    rough: Vector,
    smooth: Vector,
    up: Option<Vector>,
}
/// How much of the first mode's swing each vessel loses (LiquidShape.Kinds' Damping).
const SLOSH_DAMPING: [f32; 6] = [0.16, 0.22, 0.09, 0.10, 0.08, 0.10];
impl Slosh {
    fn normal(&self) -> Vector {
        Vector::new(self.tilt[0], 1., self.tilt[1]).normalize()
    }
    /// Says how hard it was pushed.
    fn step(&mut self, kind: usize, amount: f32, pace: Vector, up: Vector, held: bool, dt: f32) -> Vector {
        let Some(was) = self.up.replace(up) else {
            self.rough = pace;
            self.smooth = pace;
            return Vector::ZERO;
        };
        // Two filters of 30 ms, one after the other: what shakes a cup faster than that does not lean its drink.
        let span = dt / 0.03;
        let decay = (-span).exp();
        let before = self.smooth;
        self.smooth = pace + (self.smooth - pace + (self.rough - pace) * span) * decay;
        self.rough = pace + (self.rough - pace) * decay;
        let push = (self.smooth - before) / dt;
        let turn = up - was;
        let quiet: f32 = if held { 0.4 } else { 1. };
        let side = (push.x * push.x + push.z * push.z).sqrt();
        let ease = (side * side / (quiet * quiet)).min(1.) * if side > 0. { (side / 9.81).min(0.55) / side } else { 0. };
        let target = [push.x * ease, push.z * ease];
        let drag = 0.35 * (turn.length_squared() / (0.25 * dt * dt)).min(1.);
        let depth = amount.max(0.1);
        // g·k/R·tanh(k·h/R), k = 1.841, for a vessel about as wide as its lip and as deep as it is full.
        let (r, h) = (CUP_LIP[kind].1.max(0.01), ((VESSELS[kind].level - VESSELS[kind].wall[0].0) * depth).max(0.005));
        let w = (9.81 * 1.841 / r * (1.841 * h / r).tanh()).sqrt();
        let damping = 2. * SLOSH_DAMPING[kind] * (1. + 0.8 * (1. - amount.min(1.))) * w;
        const STEPS: usize = 5;
        let step = dt / STEPS as f32;
        for _ in 0..STEPS {
            for a in 0..2 {
                self.spin[a] += ((target[a] - self.tilt[a]) * (w * w) - damping * self.spin[a]) * step;
                self.tilt[a] += self.spin[a] * step + if a == 0 { turn.x } else { turn.z } * drag / STEPS as f32;
            }
        }
        let lean = (self.tilt[0] * self.tilt[0] + self.tilt[1] * self.tilt[1]).sqrt();
        if lean > 0.6 { for t in &mut self.tilt { *t *= 0.6 / lean; } }
        if !lean.is_finite() || !push.is_finite() { *self = Slosh::default(); return Vector::ZERO; }
        push
    }
}

/// What a stream comes down in: which cup, which glass of the bar.
enum Below { Cup(usize), Glass(usize) }
/// What ran over a lip in one tick.
struct Stream {
    cup: usize,
    holder: i32,
    from: Vector,
    way: Vector,
    out: f32,
    /// Which topping goes with it.
    topping: Option<(u8, u8)>,
}
impl Room {
    /// Follows a stream from the lip on: into a mouth, into a cup under it, or onto whatever is there. Says whether a measure changed.
    fn stream_lands(&mut self, s: &Stream) -> bool {
        self.fires.poured.push((s.from, s.way, s.out));
        if let Some(mouth) = self.drink_mouthful(Some(self.drinks[s.cup].prop), s.holder, s.from, s.way, 1, 0.04) {
            let tick = self.tick;
            let d = &mut self.drinks[s.cup];
            let (_, so_far, of, _) = d.drunk.filter(|m| m.0 == mouth.actor && tick.saturating_sub(m.3) < crate::ticks(1.)).unwrap_or((0, 0., sips_of(d.amount + s.out), 0));
            d.drunk = Some((mouth.actor, so_far + s.out, of, tick));
            let gulp = Some(Gulp { actor: mouth.actor, sips: sips_of(so_far + s.out).clamp(1, of.max(1)), of });
            let news = d.gulp != gulp;
            d.gulp = gulp;
            // (A gulp of a cocktail that was poured into this cup: what it does.)
            let does = if so_far < GLASS_GULP && so_far + s.out >= GLASS_GULP { blend_does(&d.bar, 0, 0) } else { None };
            if let Some(does) = does { self.cocktail_glow(mouth.actor, does); }
            return news;
        }
        let from_kind = s.cup % CUP_KINDS.len();
        match self.stream_finds(self.drinks[s.cup].prop, s.from, s.way) {
            None => false,
            Some(Below::Cup(j)) => {
                let kind = j % CUP_KINDS.len();
                let of = self.drinks[s.cup].mixed(from_kind);
                let bar = self.drinks[s.cup].bar.clone();
                let d = &mut self.drinks[j];
                d.measure();
                let sips = d.sips;
                d.take_in_with(kind, s.out * POURS[from_kind].full / POURS[kind].full, of, &bar);
                let came = s.topping.filter(|_| d.extras.len() < EXTRAS);
                d.extras.extend(came);
                d.sips != sips || came.is_some()
            }
            // (Nothing floats in a cocktail but its own.)
            Some(Below::Glass(j)) => {
                let of = self.drinks[s.cup].blend(from_kind);
                self.bar_glass_fills(j, s.out * POURS[from_kind].full, &of)
            }
        }
    }
    /// What a stream from this vessel (a prop) comes down in: a cup, a glass of the bar, or neither.
    fn stream_finds(&self, source: usize, from: Vector, way: Vector) -> Option<Below> {
        const STEP: f32 = 0.02;
        // Whether the way from `at` to `to` goes in by this opening, so high over the body's middle and so wide.
        let enters = |prop: usize, over: f32, wide: f32, at: Vector, to: Vector| {
            let body = &self.physics.bodies[self.props[prop].body];
            if prop == source || body.translation().distance_squared(to) > 0.16 { return false; }
            let up = *body.rotation() * Vector::Y;
            let mouth = body.translation() + up * over;
            let (above, below) = ((at - mouth).dot(up), (to - mouth).dot(up));
            up.y > 0.35 && above >= 0. && below < 0. && (at + (to - at) * (above / (above - below))).distance(mouth) <= wide
        };
        let glasses: Vec<(usize, usize, usize)> = self.glasses.iter().enumerate().filter_map(|(j, g)| g.out.as_ref().map(|o| (j, g.prop, o.cocktail()))).collect();
        let (mut at, mut v) = (from, way);
        let mut into = None;
        for _ in 0..60 {
            v += self.physics.gravity * STEP;
            let to = at + v * STEP;
            into = (0..self.drinks.len())
                .find(|&j| { let k = j % CUP_KINDS.len(); enters(self.drinks[j].prop, CUP_LIP[k].0 - CUP_SHAPE[k].0, CUP_LIP[k].1, at, to) })
                .map(|j| (Below::Cup(j), self.drinks[j].prop))
                .or_else(|| glasses.iter().find(|(_, prop, n)| enters(*prop, GLASS_VESSELS[*n].lip - glass_shape(*n).0, GLASS_POURS[*n].lip, at, to)).map(|(j, prop, _)| (Below::Glass(*j), *prop)));
            if into.is_some() || to.y < from.y - 4. { break; }
            at = to;
        }
        let (below, found) = into?;
        let run = at - from;
        // Not through a table, a wall or a person: only the two vessels themselves are in nobody's way.
        let (own, other) = (self.props[source].collider, self.props[found].collider);
        let free = |c: ColliderHandle, _: &Collider| c != own && c != other;
        if run.length() > 0.02 && self.physics.cast_ray(&Ray::new(from, run.normalize()), run.length(), true, QueryFilter::default().exclude_sensors().predicate(&free)).is_some() { return None; }
        Some(below)
    }
    /// What the thirds do not say: [cup, thousandths of a full drink, parts of the six in hundredths if it is mixed or null, the
    /// toppings still in it (a bit each), what came into it from others: [kind, which]…]; the last three only where there is something to say.
    fn cup_rows(&self) -> Vec<Value> {
        self.drinks.iter().enumerate().filter_map(|(i, d)| {
            let plain = (d.amount - d.sips as f32 / CUP_SIPS as f32).abs() < 0.004;
            let all = ((1u16 << TOPPINGS[i % CUP_KINDS.len()]) - 1) as u8;
            let some_gone = d.toppings & all != all && d.sips > 0;
            if plain && d.mix.is_none() && !some_gone && d.extras.is_empty() { return None; }
            let amount = (d.amount * 200.).round() as u32 * 5;
            let mix = d.mix.map(|mix| mix.map(|m| (m * 100.).round() as u32));
            // (With some of the bar's cocktails in it, their shares come sixth: [[kind, hundredths]…].)
            Some(if !d.bar.is_empty() { json!([i, amount, mix, d.toppings & all, d.extras, blend_told(&d.bar)]) } else if !d.extras.is_empty() { json!([i, amount, mix, d.toppings & all, d.extras]) } else if some_gone { json!([i, amount, mix, d.toppings & all]) } else if mix.is_some() { json!([i, amount, mix]) } else { json!([i, amount]) })
        }).collect()
    }
}

#[cfg(test)]
mod pour_tests {
    use super::*;
    /// The client's own table of the walls: one vessel, one shape.
    #[test]
    fn the_vessels_are_the_ones_the_mod_draws() {
        let source = include_str!("../../Mod/DrinkLiquidShape.cs");
        let number = |s: &str| s.trim().trim_end_matches('f').parse::<f32>().unwrap();
        let after = |s: &str, key: &str| number(s.split_once(key).unwrap().1.split(',').next().unwrap());
        let kinds: Vec<&str> = source.split("new Kind{Name=").skip(1).collect();
        assert_eq!(kinds.len(), 6);
        for (k, text) in kinds.iter().enumerate() {
            let wall: Vec<f32> = text.split_once("Wall=new[]{").unwrap().1.split('}').next().unwrap().split(',').map(number).collect();
            let wall: Vec<(f32, f32)> = wall.chunks(2).map(|p| (p[0], p[1])).collect();
            assert_eq!((after(text, ",Level="), after(text, ",Lip="), wall.as_slice()), (VESSELS[k].level, VESSELS[k].lip, VESSELS[k].wall), "kind {k}");
            assert!((VESSELS[k].lip - CUP_LIP[k].0).abs() < 1e-4 && (VESSELS[k].radius(VESSELS[k].lip) - CUP_LIP[k].1).abs() < 1e-4, "kind {k}: the lip the splash leaves from");
        }
    }
    #[test]
    fn upright_it_keeps_a_full_drink_and_upside_down_nothing() {
        for (k, p) in POURS.iter().enumerate() {
            assert!(p.holds(0.) > 1. && p.holds(std::f32::consts::PI) < 0.001, "kind {k}: {} {}", p.holds(0.), p.holds(std::f32::consts::PI));
            assert_eq!(p.flow(1., 0.), 0., "kind {k} stands and runs");
            assert!(p.holds.windows(2).all(|w| w[1] <= w[0]));
            let first = (0..720).map(|a| a as f32 / 4.).find(|a| p.flow(1., a.to_radians()) > 0.).unwrap();
            eprintln!("POUR kind {k}: {:.0} ml, runs from {first} deg, keeps at 20/40/60/80: {:.2} {:.2} {:.2} {:.2}", p.full * 1e6, p.holds(20f32.to_radians()), p.holds(40f32.to_radians()), p.holds(60f32.to_radians()), p.holds(80f32.to_radians()));
        }
    }
    /// Put away and taken out again a cup is what it was, also through a save; a broken save makes no broken cup.
    #[test]
    fn a_cup_put_away_comes_out_as_it_was() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("kept".into(), map, 1).unwrap();
        r.drinks[0].lose(0.37);
        r.drinks[0].take_in(0, 0.1, [0., 0., 0., 1., 0., 0.]);
        r.drinks[0].toppings = 0b101;
        r.drinks[0].extras = vec![(5, 1)];
        let kept = r.drinks[0].pack(0);
        let said = serde_json::to_string(&kept).unwrap();
        let back: CupKept = serde_json::from_str(&said).unwrap();
        r.drinks[6].unpack(&back);
        let (a, b) = (&r.drinks[0], &r.drinks[6]);
        assert_eq!((a.amount, a.mix, a.toppings, &a.extras, a.sips), (b.amount, b.mix, b.toppings, &b.extras, b.sips));
        assert_eq!(r.drinks[6].pack(0), kept);
        r.drinks[6].unpack(&CupKept { kind: 0, amount: f32::NAN, mix: Some([f32::NAN; 6]), bar: vec![(200, f32::NAN)], toppings: 0xff, extras: vec![(9, 9); 40] });
        assert_eq!((r.drinks[6].amount, r.drinks[6].mix, r.drinks[6].sips, r.drinks[6].extras.len()), (1., None, 3, 0));
        r.drinks[6].unpack(&CupKept { kind: 0, amount: 0., mix: None, bar: vec![], toppings: 0, extras: vec![] });
        assert_eq!((r.drinks[6].amount, r.drinks[6].sips), (0., 0), "an empty cup stays empty");
    }
    /// Three marshmallows: two go down with the drink, the last one stays; poured out they go along, into another cup if there is one.
    #[test]
    fn toppings_are_eaten_all_but_the_last_and_go_along_when_it_pours() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("toppings".into(), map, 1).unwrap();
        for left in [2, 1, 1] { r.drinks[0].eat(0); assert_eq!((r.drinks[0].toppings & 7).count_ones(), left); }
        r.drinks[2].eat(2);
        assert_eq!(r.drinks[2].toppings & 1, 1, "nobody eats the lemon");
        let d = &mut r.drinks[6];
        let mut gone = vec![];
        for _ in 0..20 { gone.extend(d.sweep(0, 0.05, 0.3)); }
        assert_eq!(gone, vec![(0, 0), (0, 1), (0, 2)], "one after the other");
        assert_eq!(d.sweep(0, 0.5, 0.95), None, "a drop over the rim takes none");
    }
    /// Tipped to a lean and held there it runs down to what the lean keeps, and no further; righted, the rest stays.
    #[test]
    fn tipped_it_runs_to_what_the_lean_keeps_and_the_rest_stays() {
        for (k, p) in POURS.iter().enumerate() {
            for lean in [30f32, 50., 70., 95., 170.] {
                let lean = lean.to_radians();
                let (mut amount, mut lost) = (1f32, 0f32);
                for _ in 0..(12 * TICK_HZ) {
                    let out = p.runs(amount, lean, 1. / TICK_HZ as f32);
                    assert!(out >= 0. && out <= 1. / (POUR_QUICKEST * TICK_HZ as f32) + 1e-6, "kind {k}: {out} in a tick");
                    amount -= out;
                    lost += out;
                }
                let cling = POUR_CLING * p.mouth / p.full;
                assert!(amount >= p.holds(lean).min(1.) - 1e-4 && amount <= p.holds(lean) + cling + 0.02, "kind {k} at {:.0} deg keeps {amount}, should {}", lean.to_degrees(), p.holds(lean));
                assert!((amount + lost - 1.).abs() < 1e-4, "kind {k}: nothing is made or lost on the way");
                assert_eq!(p.flow(amount, 0.), 0.);
            }
        }
    }
}
