/// Coal in the prison mine is borrowed snow: every prop number on the wire is taken, so a lump out of the snow's pool is
/// a lump of coal for as long as somebody is inside. Its own state keeps every rule of snow off it.
const COAL_DENSITY: f32 = 170.;
const COAL_MOST: usize = 8;
const COAL_SIZES: [f32; 2] = [0.13, 0.20];
const COAL_SPLITS: f32 = 0.15;
const COAL_BREAK_PACE: f32 = 6.;
const NUT_SIZE: f32 = 0.11;
/// How much a piece of the wall takes before it comes down, and how many places of blows on it are kept for its cracks.
const FACE_POINTS: u8 = 14;
const CUTS_MOST: usize = 9;
/// The glint shown after a blow is good for so long, and only on the same place.
const GLINT_LASTS: f64 = 6.;
const TOGETHER: f64 = 0.22;
/// From the blow that did it to the piece lying on the floor.
const PIECE_FALLS: f64 = 0.52;
const HOPPER_FULL: u8 = 6;
const MOUSE_LINES: i32 = 12;
/// After his own lines come one for each crown and one for all six.
const CROWNS_HOME: i32 = 6;
const TALLY_MOST: usize = 60;
const TUNE_NOTE: f64 = 0.6;
const GUARD_PACE: f32 = 0.9;
const GUARD_HURRY: f32 = 1.8;
const GUARD_IDLE: f64 = 40.;
const CRACK_BANG: f64 = 1.2;

fn coal_mass(r: f32) -> f32 {
    (COAL_DENSITY * r * r * r).max(0.4)
}
fn span(seconds: f64) -> u64 {
    crate::ticks(seconds) as u64
}

#[derive(Clone, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum JailWork {
    /// Take a pick off the rack, or put it back.
    Pick { on: bool },
    /// `face`: which digging place, or none for a blow on stone or iron. `full`: raised all the way. `clean`: let go right at
    /// the top. `glint`: it hit the glint the last blow left. `at`: where on that place, metres from its middle.
    Strike {
        #[serde(default)] face: Option<usize>, full: bool,
        #[serde(default)] clean: bool, #[serde(default)] glint: bool, #[serde(default)] at: [f32; 2],
    },
    Lever,
    Pipe { pipe: usize },
    Rattle,
    Shake,
    /// Along the wall and up from the middle of the marks, metres.
    Tally { at: [f32; 2] },
    Talk,
    /// The way out (prison_escape.rs): the loose stone, and a spoonful of the earth behind it, `at` metres from the hole's middle.
    Tug,
    Scoop { full: bool, at: [f32; 2] },
    /// From the guard's side of the bars: a visitor calls him over (prison_escape.rs).
    Call,
    /// The shelf (prison_ways.rs): its latch; so much of a nail drawn out quietly; and one that screeched.
    Latch,
    Pull { nail: usize, by: u8 },
    Screech { nail: usize },
    /// The cart: in or out of it; and whoever lies there has moved or was heard.
    Lie { on: bool },
    Stir,
    /// Outside: a free guest has touched that fugitive on their own screen.
    Catch { who: i32 },
    /// A round of dice with the Mouse King (prison_dice.rs).
    Dice,
    /// A bite of the gingerbread in the hand (prison_life.rs).
    Bite,
    /// The slate (prison_chalk.rs): what is new on it since `have` (`who`: the host asks for names), points of a stroke, a wipe.
    Slate { #[serde(default)] have: u32, #[serde(default)] who: bool },
    Chalk { stroke: u32, colour: u8, at: String },
    Rag { at: String },
    /// The piece for two (prison_wedge.rs): the wedge set to the joint or let go, a shoulder against the block; one of the big things.
    Wedge { on: bool },
    Lean { on: bool },
    Toy { which: u8 },
    /// With the Mouse King through his bars (prison_king.rs): a high five; a scratch behind the ear while the key is held; stone,
    /// scissors, paper (0, 1, 2).
    Paw,
    Ear { on: bool },
    Hand { hand: u8 },
    Voice { loud: bool },
    /// One of the three charms on the bench's hooks goes on the pick (prison_charms.rs).
    Tie { charm: u8 },
    /// The blow just struck fell on the bell's ring; `at` as there. The player's own game judges it (prison_charms.rs).
    Rung { #[serde(default)] at: [f32; 2] },
    /// A firecracker into a crack of that place, and lit (prison_growth.rs).
    Cracker { face: usize },
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum Guard { #[default] Walk, Look, Nod, Wake, Rap, Stamp, Salute, Door, Crack }
impl Guard {
    fn rank(self) -> u8 {
        match self {
            Guard::Walk | Guard::Look | Guard::Nod | Guard::Wake => 0,
            Guard::Rap | Guard::Stamp => 1,
            Guard::Salute => 2,
            Guard::Door => 3,
            Guard::Crack => 4,
        }
    }
    fn seconds(self) -> f64 {
        match self {
            Guard::Walk => 0.,
            Guard::Look => 3.5,
            Guard::Nod => 14.,
            Guard::Wake => 1.2,
            Guard::Rap => 1.8,
            Guard::Stamp => 1.6,
            Guard::Salute => 2.5,
            Guard::Door => 2.6,
            Guard::Crack => 2.8,
        }
    }
}
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum Mouse { #[default] Sit, Tease, Sleep, Point, Clap, Knock, Talk, Hide }

/// Walking he goes in a line from `at` to `to`, there at `until`; else he stands at `at`.
#[derive(Clone, Copy)]
struct GuardNow { state: Guard, from: u64, until: u64, target: i32, at: [f32; 2], to: [f32; 2], next: Option<(Guard, i32)> }
impl Default for GuardNow {
    fn default() -> Self {
        let at = prison_plan().guard.door;
        GuardNow { state: Guard::Walk, from: 0, until: 0, target: 0, at, to: at, next: None }
    }
}
#[derive(Clone, Copy, Default)]
struct MouseNow { state: Mouse, from: u64, until: u64, arg: i32 }
/// `from`: when the Mouse King began to knock it (0: not heard yet, nobody can repeat it). `again`: when he next will.
#[derive(Default)]
/// `deaf`: so many in a row nobody has answered.
struct Tune { notes: Vec<u8>, from: u64, got: usize, by: i32, again: u64, deaf: u8 }
/// He knocks every half minute; what nobody answers twice running, more seldom (he has a life of his own, prison_king.rs), until
/// somebody goes to the pipes: then he is there in a moment.
const TUNE_AGAIN: f64 = 30.;
const TUNE_RARE: f64 = 100.;
const TUNE_CALLED: f64 = 14.;
const PIPE_NEAR: f32 = 1.4;
impl Tune {
    fn over(&self) -> u64 {
        self.from + span(TUNE_NOTE) * self.notes.len() as u64
    }
}

/// What was in a piece.
#[derive(Clone, Copy, Debug, PartialEq)]
enum Dug { Coal(u8), Nut, Find(u8) }
/// It is on the floor (or out of the wall) at `at`.
#[derive(Clone, Copy, Debug)]
struct Falls { at: u64, face: usize, r: f32, what: Dug, by: i32 }
#[derive(Default)]
struct Work {
    here: bool,
    seed: u64,
    faces: [u8; 8],
    /// Where the blows on the piece now standing went in, centimetres from the middle of the place.
    cuts: [Vec<[i16; 2]>; 8],
    /// The last blow of each: on which place, when, and how many glints in a row.
    rows: BTreeMap<i32, (usize, u64, u32)>,
    /// How many blows on the piece now standing two people struck as one.
    joint: [u8; 8],
    /// Pieces on their way down.
    falling: Vec<Falls>,
    /// Of which depth each lump lying about is, and since when it lies there.
    of: BTreeMap<usize, (u8, u64)>,
    picks: std::collections::BTreeSet<i32>,
    struck: BTreeMap<i32, u64>,
    did: BTreeMap<i32, u64>,
    flew: BTreeMap<usize, Vector>,
    nut: Option<usize>,
    /// One lump in this many is the nut (0: none).
    nut_odds: usize,
    hopper: u8,
    /// When the full hopper opens by itself (0: it does not).
    opens: u64,
    event: Event,
    slides: Slides,
    tricks: Tricks,
    things: Things,
    cart: Cart,
    /// Where the cart goes back to: beside the place last dug at.
    home: f32,
    /// The nut lies on the guard's side of the hatch, not cracked yet.
    shelf: bool,
    tune: Tune,
    guard: GuardNow,
    /// What he does next, one after the other: which job, at whom, how long; and how strict he is by now (prison_escape.rs).
    acts: std::collections::VecDeque<(Guard, i32, f64)>,
    stern: usize,
    mouse: MouseNow,
    dice: Option<Dice>,
    thrown: u32,
    paid: Pays,
    unsaid: Vec<i32>,
    /// The block that stands out for two, and when there may be another.
    pair: Pair,
    pair_due: u64,
    /// Which of the big things is at it, from when until when.
    toys: BTreeMap<u8, (u64, u64)>,
    worked: u64,
    /// When the guard last rapped because nobody worked: that is no work, and nothing happens for it.
    rapped: u64,
    /// When the Mouse King began to tease the other or to doze off for no reason but his own (`mouse.from` is the same then).
    whim: u64,
    /// Until then he shows the way of the day: no tune, no lump dug out and no word to him takes him from it, only the escape itself.
    shows: u64,
    tally: std::collections::VecDeque<[f32; 2]>,
    serial: u32,
    /// Serial, tick, kind, place, who, and for a blow the glints in a row it makes (0: none).
    events: std::collections::VecDeque<(u32, u64, &'static str, Vector, i32, u32)>,
}

impl Work {
    fn random(&mut self, below: usize) -> usize {
        xorshift(&mut self.seed, below)
    }
    fn tell(&mut self, tick: u64, kind: &'static str, at: Vector, actor: i32) {
        self.tell_row(tick, kind, at, actor, 0);
    }
    fn tell_row(&mut self, tick: u64, kind: &'static str, at: Vector, actor: i32, row: u32) {
        self.serial += 1;
        self.events.push_back((self.serial, tick, kind, at, actor, row));
        if self.events.len() > 64 {
            self.events.pop_front();
        }
    }
    fn new_tune(&mut self, tick: u64, length: usize) {
        let mut notes: Vec<u8> = Vec::new();
        while notes.len() < length {
            let n = self.random(3) as u8;
            if !notes.ends_with(&[n, n]) {
                notes.push(n);
            }
        }
        self.tune = Tune { notes, again: tick + span(3.), ..Default::default() };
    }
    fn guard_at(&self, tick: u64) -> [f32; 2] {
        let g = &self.guard;
        if g.state != Guard::Walk {
            return g.at;
        }
        let k = ((tick - g.from) as f32 / (g.until - g.from).max(1) as f32).min(1.);
        [g.at[0] + (g.to[0] - g.at[0]) * k, g.at[1] + (g.to[1] - g.at[1]) * k]
    }
    fn guard_do(&mut self, tick: u64, state: Guard, target: i32) {
        let at = self.guard_at(tick);
        self.guard = GuardNow { state, from: tick, until: tick + span(state.seconds() * if state == Guard::Nod { STERN_ROUND[self.stern] } else { 1. }), target, at, to: at, next: None };
    }
    fn guard_walk(&mut self, tick: u64, to: [f32; 2], next: Option<(Guard, i32)>) {
        let at = self.guard_at(tick);
        let pace = if next.is_some() { GUARD_HURRY } else { GUARD_PACE / STERN_ROUND[self.stern] as f32 };
        let way = (to[0] - at[0]).hypot(to[1] - at[1]);
        self.guard = GuardNow { state: Guard::Walk, from: tick, until: tick + span((way / pace) as f64).max(1), target: next.map_or(0, |n| n.1), at, to, next };
    }
    /// Something for him to do, unless he is on something more important.
    fn guard_job(&mut self, tick: u64, job: Guard, target: i32, to: Option<[f32; 2]>) {
        let on = self.guard.next.map_or(self.guard.state, |n| n.0);
        if on.rank() > job.rank() && tick < self.guard.until {
            return;
        }
        match to {
            Some(to) => self.guard_walk(tick, to, Some((job, target))),
            None => self.guard_do(tick, job, target),
        }
    }
    fn mouse_do(&mut self, tick: u64, state: Mouse, arg: i32, seconds: f64) {
        if tick < self.shows {
            return;
        }
        let rank = |m: Mouse| match m {
            Mouse::Sit => 0,
            Mouse::Tease | Mouse::Sleep => 1,
            Mouse::Point | Mouse::Clap => 2,
            Mouse::Knock => 3,
            Mouse::Talk => 4,
            Mouse::Hide => 5,
        };
        if rank(state) >= rank(self.mouse.state) || tick >= self.mouse.until {
            self.mouse = MouseNow { state, from: tick, until: tick + span(seconds), arg };
        }
    }
    fn noise(&mut self, tick: u64) {
        if self.guard.state == Guard::Nod {
            self.guard_do(tick, Guard::Wake, 0);
        }
    }
}

impl Room {
    fn coal_take(&mut self, r: f32, at: Vector, velocity: Vector) -> Option<usize> {
        let lump = self.snow_take()?;
        self.snow_size(lump, r);
        self.snow_loose(lump, velocity);
        self.snow.lumps[lump].state = LumpState::Coal;
        self.coal_weigh(lump);
        let body = self.snow_body(lump);
        self.physics.bodies[body].set_translation(at, true);
        self.revision += 1;
        Some(lump)
    }
    fn coal_weigh(&mut self, lump: usize) {
        let l = &self.snow.lumps[lump];
        let (prop, r) = (l.prop, l.radius);
        self.physics.colliders[self.props[prop].collider].set_mass(coal_mass(r));
    }
    fn coal_lumps(&self) -> Vec<usize> {
        (0..self.snow.lumps.len()).filter(|i| self.snow.lumps[*i].state == LumpState::Coal && !self.jail.life.treats.contains_key(i)).collect()
    }
    fn coal_home(&mut self, lump: usize) {
        self.find_floats(lump, false);
        self.snow_stock(lump);
        self.jail.life.treats.remove(&lump);
        let w = &mut self.jail.work;
        w.flew.remove(&lump);
        w.of.remove(&lump);
        if w.nut == Some(lump) {
            w.nut = None;
        }
        self.revision += 1;
    }

    /// The door opens for somebody who comes in.
    fn work_welcome(&mut self, who: i32) {
        let (tick, plan) = (self.tick, prison_plan());
        let seed = self.quest.coin_seed;
        if !self.jail.work.here {
            self.king_wakes();
        }
        let w = &mut self.jail.work;
        if !w.here {
            if w.seed == 0 {
                w.seed = seed ^ tick.rotate_left(17) | 1;
            }
            w.here = true;
            w.nut_odds = 10;
            w.home = Cart::default().s;
            // Somebody has been digging here before: no place is quite whole.
            for face in 0..8 {
                w.faces[face] = w.random(6) as u8;
            }
            self.jail.finds.due = tick + span(FIND_FIRST);
            if let Some(coal) = mine_check("coal") {
                w.cart.load = vec![0; coal as usize];
            }
            if let Some(depth) = mine_check("depth") {
                (self.jail.finds.steps, self.jail.finds.walls) = (depth as u32, [depth.min(DEPTHS - 1); 8]);
            }
            if let Some(full) = mine_check("shelf") {
                self.jail.finds.shelf = (0..WONDERS).filter(|k| full == 1 || *k != THINGS).map(|k| (k, "Кирилл".into())).collect();
            }
            if let Some(big) = mine_check("big") {
                self.jail.finds.big = (0..big.min(BIGS)).map(|k| (k, vec!["Кирилл".into(), "Марта".into()])).collect();
            }
            w.event.due = tick + span(if mine_check("event").is_some() { 8. } else { EVENT_FIRST });
            w.worked = tick;
            w.guard = GuardNow::default();
            w.mouse = MouseNow::default();
            w.new_tune(tick, 3);
            w.tune.again = tick + span(6.);
            w.guard_do(tick, Guard::Door, who);
        } else {
            w.guard_job(tick, Guard::Door, who, Some(plan.guard.door));
        }
        // The guard puts a pick into the hands of whoever comes in.
        w.picks.insert(who);
        if self.jail.finds.steps >= HEART_STEPS {
            w.slides.charged.insert(who);
        }
        w.tell(tick, "in", Vector::from_array(plan.door), who);
        self.bench_lays(who);
        self.growth_enters(who);
    }
    /// The last seconds of a sentence: the bell, and he goes to unlock.
    fn work_bell(&mut self, who: i32) {
        let (tick, plan) = (self.tick, prison_plan());
        let w = &mut self.jail.work;
        w.tell(tick, "bell", Vector::from_array(plan.door), who);
        w.guard_job(tick, Guard::Door, who, Some(plan.guard.door));
        self.toy_sounds(SHIPBELL, 0);
        self.revision += 1;
    }
    fn work_leave(&mut self, who: i32) {
        self.king_forgets(who);
        self.unstow(who);
        let w = &mut self.jail.work;
        w.picks.remove(&who);
        w.struck.remove(&who);
        w.rows.remove(&who);
        w.slides.charged.remove(&who);
        w.did.remove(&who);
        w.tricks.leaves(who);
        w.things.pushers.remove(&who);
    }
    /// Nobody is inside any more: the lumps are snow again and the mine is as it was, but for the marks on the wall.
    fn work_empty(&mut self) {
        if !self.jail.work.here {
            return;
        }
        self.life_empty();
        self.king_alone();
        // Nothing found is lost: what nobody carried there goes on the shelf by itself.
        for (_, (kind, who, _)) in std::mem::take(&mut self.jail.finds.out) {
            self.shelve(kind, who, 0);
        }
        self.jail.finds.hearts = [None; 8];
        for lump in self.coal_lumps() {
            self.find_floats(lump, false);
            self.snow_stock(lump);
        }
        let old = std::mem::take(&mut self.jail.work);
        self.jail.work = Work {
            seed: old.seed, serial: old.serial, events: old.events, tally: old.tally, unsaid: old.unsaid,
            // A host may still be looking in.
            guard: old.guard, mouse: old.mouse, tune: old.tune, worked: old.worked, rapped: old.rapped, thrown: old.thrown, paid: old.paid, pair_due: old.pair_due, ..Default::default()
        };
        self.revision += 1;
    }

    fn jail_work(&mut self, actor: i32, k: JailWork) -> Result<()> {
        if matches!(k, JailWork::Tug | JailWork::Scoop { .. }) {
            return self.escape_work(actor, k);
        }
        match k {
            JailWork::Call => return self.escape_call(actor),
            JailWork::Latch | JailWork::Pull { .. } | JailWork::Screech { .. } => return self.shelf_work(actor, k),
            JailWork::Stir => return self.cart_stirs(actor),
            JailWork::Lever if self.jail.stows(actor) => return self.cart_goes(actor),
            _ if self.is_jailed(actor) => {
                if let JailWork::Lie { on } = k {
                    return self.cart_lie(actor, on);
                }
                if self.jail.stows(actor) {
                    return Err("in_the_cart".into());
                }
            }
            _ => {}
        }
        if let JailWork::Catch { who } = k {
            return self.escape_claim(actor, who);
        }
        if k == JailWork::Bite {
            return self.treat_bite(actor);
        }
        if matches!(k, JailWork::Slate { .. } | JailWork::Chalk { .. } | JailWork::Rag { .. }) {
            return self.slate_work(actor, k);
        }
        if matches!(k, JailWork::Wedge { .. } | JailWork::Lean { .. } | JailWork::Toy { .. }) {
            return self.wedge_work(actor, k);
        }
        if !self.players.contains_key(&actor) {
            return Err("not_joined".into());
        }
        if !self.is_jailed(actor) {
            return Err("not_jailed".into());
        }
        if k == JailWork::Dice {
            return self.dice_begin(actor);
        }
        if let JailWork::Tie { charm } = k {
            return self.charm_tied(actor, charm);
        }
        if let JailWork::Rung { at } = k {
            return self.bell_answered(actor, at);
        }
        if let JailWork::Cracker { face } = k {
            return self.cracker_lit(actor, face);
        }
        if k == JailWork::Talk && self.king_heard(actor)? {
            return Ok(());
        }
        if matches!(k, JailWork::Paw | JailWork::Ear { .. } | JailWork::Hand { .. } | JailWork::Voice { .. }) {
            return self.king_plays(actor, k);
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let (tick, plan) = (self.tick, prison_plan());
        let needed = self.glints_needed(actor);
        let charms = self.charms_of(actor);
        let friend = matches!(k, JailWork::Strike { face: Some(face), .. } if self.digs_beside(actor, face, charms));
        let centre = self.map.point(PRISON_AT);
        let eye = self.eye(p) - centre;
        let yaw = p.input.as_ref().map_or(0., |i| i.yaw).to_radians();
        let busy = p.grab.is_some();
        let beside = self.guard_beside([eye.x.clamp(plan.guard.route[0][0], 1.2), plan.guard.door[1]]);
        let near = |at: [f32; 3], reach: f32| -> Result<()> {
            if (at[0] - eye.x).hypot(at[2] - eye.z) > reach { Err("out_of_reach".into()) } else { Ok(()) }
        };
        let rested = |w: &Work, seconds: f64| -> Result<()> {
            if w.did.get(&actor).is_some_and(|t| tick < t + span(seconds)) { Err("too_soon".into()) } else { Ok(()) }
        };
        let w = &mut self.jail.work;
        match k {
            JailWork::Pick { on } => {
                if on {
                    near(plan.rack, 2.)?;
                    if w.picks.insert(actor) {
                        w.tell(tick, "pick", Vector::from_array(plan.rack), actor);
                    }
                } else {
                    w.picks.remove(&actor);
                }
            }
            JailWork::Strike { face, full, clean, glint, at: hit } => {
                if !w.picks.contains(&actor) {
                    return Err("no_pick".into());
                }
                if busy {
                    return Err("hands_full".into());
                }
                let since = w.struck.get(&actor).map_or(u64::MAX, |t| tick - t);
                if since < span(0.55) {
                    return Err("too_soon".into());
                }
                let full = full && since >= span(0.9);
                let Some(face) = face else {
                    w.struck.insert(actor, tick);
                    w.rows.remove(&actor);
                    w.tricks.row_ends(actor);
                    w.tell(tick, "ring", eye + Vector::new(yaw.sin(), -0.2, yaw.cos()) * 1.1, actor);
                    w.noise(tick);
                    self.revision += 1;
                    return Ok(());
                };
                let at = Vector::from_array(plan.faces.get(face).ok_or("invalid_face")?.at);
                if (at - eye).length() > 2.6 {
                    return Err("out_of_reach".into());
                }
                if !(hit[0].abs() <= 1. && hit[1].abs() <= 1.2) {
                    return Err("invalid_place".into());
                }
                let clean = clean && full;
                if w.event.what == Happening::Block(face) {
                    w.struck.insert(actor, tick);
                    w.rows.remove(&actor);
                    w.tricks.leaves_row(actor);
                    self.wedge_struck(actor, full, clean, at + Vector::new(hit[0], hit[1], 0.));
                    return Ok(());
                }
                let was = w.rows.get(&actor).copied();
                let (row, lit, charmed) = w.tricks.row(charms, needed, actor, (face, hit), tick, glint, was);
                // Two at the same moment on the same place: one great blow, and what comes down is the bigger for it.
                let together = w.rows.iter().any(|(a, (on, when, _))| *a != actor && *on == face && tick <= when + span(TOGETHER));
                w.rows.insert(actor, (face, tick, row));
                let falls = full && w.slides.charged.contains(&actor);
                w.struck.insert(actor, tick);
                w.worked = tick;
                w.home = (at.x - plan.rail[0].at(0.).0[0]).clamp(0., plan.rail[0].length());
                let place = at + Vector::new(hit[0], hit[1], 0.);
                w.tell_row(tick, if clean { "clean" } else if full { "blow" } else { "hit" }, place, actor, if lit { row } else { 0 });
                if let Some(charmed) = charmed {
                    w.tell_row(tick, charmed, place, actor, row);
                }
                if full {
                    w.noise(tick);
                }
                if falls {
                    if self.heart_ripe() {
                        self.heart_opens(place, actor);
                    } else {
                        self.collapse(face, place, actor);
                        self.pick_grows(actor, 3, place);
                    }
                    self.revision += 1;
                    return Ok(());
                }
                // The whole scale: the pick is charged, and stays so until it is used.
                let whole = lit && row >= needed && w.slides.charged.insert(actor);
                if whole {
                    w.tell(tick, "charged", place, actor);
                }
                if together {
                    w.joint[face] = w.joint[face].saturating_add(1);
                    w.tell_row(tick, "together", place, actor, row);
                }
                let soft = w.event.what == Happening::Vein(face) || tick < w.tricks.brittle;
                let worth = blow_worth(BlowOn { full, clean, lit, row, together, beside: friend, soft, charms });
                #[cfg(test)]
                {
                    w.tricks.points[0] += worth.min(FACE_POINTS.saturating_sub(w.faces[face])) as u64;
                }
                w.faces[face] = w.faces[face].saturating_add(worth);
                if w.cuts[face].len() < CUTS_MOST {
                    w.cuts[face].push([(hit[0] * 100.).round() as i16, (hit[1] * 100.).round() as i16]);
                }
                if full {
                    self.pick_spreads(actor, face);
                }
                if whole {
                    self.charms_charged(actor, charms, face, hit);
                }
                self.charms_struck(actor, charms, face, hit, clean, if lit { row } else { 0 });
                if lit {
                    self.day_best(1, actor, row);
                }
                self.work_dug(face, at, actor);
            }
            JailWork::Lever => {
                near(plan.lever, 2.)?;
                if w.hopper < HOPPER_FULL {
                    return Err("hopper_not_full".into());
                }
                w.opens = 0;
                self.hopper_opens(actor);
            }
            JailWork::Pipe { pipe } => {
                let at = *plan.pipes.get(pipe).ok_or("invalid_pipe")?;
                near(at, 2.2)?;
                rested(w, 0.14)?;
                w.did.insert(actor, tick);
                w.worked = tick;
                w.tell(tick, "knock", Vector::from_array(at), actor);
                self.escape_draws(Guard::Look, actor, None);
                let w = &mut self.jail.work;
                if w.tune.from == 0 || tick < w.tune.over() {
                    self.revision += 1;
                    return Ok(());
                }
                if w.tune.notes[w.tune.got] as usize != pipe {
                    w.tune = Tune { notes: std::mem::take(&mut w.tune.notes), again: tick + span(1.5), ..Default::default() };
                    w.tell(tick, "wrong", Vector::from_array(plan.mouse), actor);
                } else if w.tune.got + 1 < w.tune.notes.len() {
                    w.tune.got += 1;
                    w.tune.by = actor;
                    w.tune.again = w.tune.again.max(tick + span(8.));
                } else {
                    let length = w.tune.notes.len();
                    w.new_tune(tick, if length >= 6 { 3 } else { length + 1 });
                    w.tell(tick, "tune", Vector::from_array(plan.mouse), actor);
                    w.mouse_do(tick, Mouse::Clap, 0, 2.5);
                    self.jail_cut(15);
                }
            }
            JailWork::Rattle => {
                if eye.z > -3. {
                    return Err("out_of_reach".into());
                }
                rested(w, 0.8)?;
                w.did.insert(actor, tick);
                w.tell(tick, "rattle", Vector::new(eye.x, 1.2, -4.2), actor);
                w.noise(tick);
                w.guard_job(tick, Guard::Stamp, actor, Some(beside));
            }
            JailWork::Shake => {
                near(plan.door, 1.9)?;
                rested(w, 0.8)?;
                w.did.insert(actor, tick);
                w.tell(tick, "shake", Vector::from_array(plan.door), actor);
                w.noise(tick);
                self.escape_draws(Guard::Stamp, actor, Some(plan.guard.door));
            }
            JailWork::Tally { at } => {
                near(plan.tally, 2.)?;
                rested(w, 0.4)?;
                if !(at[0].abs() <= 1. && at[1].abs() <= 0.9) {
                    return Err("invalid_mark".into());
                }
                w.did.insert(actor, tick);
                w.tally.push_back(at);
                if w.tally.len() > TALLY_MOST {
                    w.tally.pop_front();
                }
                w.tell(tick, "tally", Vector::from_array(plan.tally) + Vector::new(0., at[1], at[0]), actor);
            }
            JailWork::Talk => {
                near(plan.mouse, 2.6)?;
                rested(w, 0.8)?;
                w.did.insert(actor, tick);
                if let Happening::Thief(depth) = w.event.what {
                    w.event.what = Happening::Nothing;
                    w.mouse_do(tick, Mouse::Talk, MOUSE_LINES + CROWNS_HOME + 2, 4.);
                    self.thief_gives(depth, actor);
                    self.event_over();
                    return Ok(());
                }
                if w.unsaid.is_empty() {
                    w.unsaid = (0..MOUSE_LINES).collect();
                }
                let pick = w.random(w.unsaid.len());
                let line = w.unsaid.swap_remove(pick);
                w.mouse_do(tick, Mouse::Talk, line, 4.);
            }
            JailWork::Tug | JailWork::Scoop { .. } => unreachable!("handled above"),
            JailWork::Dice | JailWork::Bite | JailWork::Call | JailWork::Catch { .. } | JailWork::Slate { .. } | JailWork::Chalk { .. } | JailWork::Rag { .. }
            | JailWork::Wedge { .. } | JailWork::Lean { .. } | JailWork::Toy { .. }
            | JailWork::Latch | JailWork::Pull { .. } | JailWork::Screech { .. } | JailWork::Lie { .. } | JailWork::Stir
            | JailWork::Paw | JailWork::Ear { .. } | JailWork::Hand { .. } | JailWork::Voice { .. }
            | JailWork::Tie { .. } | JailWork::Rung { .. } | JailWork::Cracker { .. } => {}
        }
        self.revision += 1;
        Ok(())
    }
    /// Enough points and room for one more lump: it comes off the face, now and then with the nut in it.
    fn work_dug(&mut self, face: usize, at: Vector, actor: i32) {
        let tick = self.tick;
        let mut out = self.coal_lumps().len() + self.jail.work.falling.len();
        if out >= COAL_MOST && self.jail.work.faces[face] >= FACE_POINTS && self.coal_tidied() {
            out -= 1;
        }
        let w = &mut self.jail.work;
        if w.faces[face] < FACE_POINTS || out >= COAL_MOST {
            w.faces[face] = w.faces[face].min(FACE_POINTS - 1);
            if w.faces[face] >= FACE_POINTS - 3 {
                w.mouse_do(tick, Mouse::Point, face as i32, 3.);
            }
            return;
        }
        let heart = self.jail.finds.hearts[face];
        let golden = heart.is_none() && w.nut.is_none() && !w.falling.iter().any(|f| f.what == Dug::Nut) && !w.shelf && w.nut_odds > 0 && w.random(w.nut_odds) == 0;
        let r = if golden { NUT_SIZE } else { COAL_SIZES[0] + (COAL_SIZES[1] - COAL_SIZES[0]) * w.random(100) as f32 / 99. };
        let what = match heart {
            Some(kind) => Dug::Find(kind),
            None if golden => Dug::Nut,
            None => Dug::Coal(self.jail.finds.walls[face]),
        };
        // A find comes out of the hollow while the piece is still falling.
        let after = if heart.is_some() { 0.24 } else { PIECE_FALLS };
        w.falling.push(Falls { at: tick + span(after), face, r, what, by: actor });
        // A rich place gives another lump behind the first, and so does one two people broke together.
        let more = w.event.what == Happening::Vein(face) || w.joint[face] >= 2;
        w.joint[face] = 0;
        if more && out + 1 < COAL_MOST {
            w.falling.push(Falls { at: tick + span(after + 0.22), face, r: COAL_SIZES[0], what: Dug::Coal(self.jail.finds.walls[face]), by: actor });
        }
        w.faces[face] = 0;
        w.cuts[face].clear();
        w.tell_row(tick, match what { Dug::Nut => "nut", Dug::Find(_) => "find", Dug::Coal(_) => "lump" }, at, actor, heart.unwrap_or(0) as u32);
        w.mouse_do(tick, Mouse::Clap, face as i32, 2.);
        self.nest_opens(face, actor);
        self.heart_next(face);
        self.pick_grows(actor, 1, at);
    }

    fn work_step(&mut self) {
        let tick = self.tick;
        let events = self.jail.work.events.len();
        self.jail.work.events.retain(|e| tick < e.1 + span(3.));
        if self.jail.work.events.len() != events {
            self.revision += 1;
        }
        self.work_cart();
        self.hoist_step();
        self.charms_step();
        self.growth_step();
        self.work_falls();
        self.slides_step();
        self.heart_step();
        self.dice_step();
        self.work_coal();
        self.work_guard();
        self.work_mouse();
        self.pair_step();
        self.king_live();
        self.event_step();
    }
    /// The wall never stops giving because the floor is full: the lump that has lain there longest makes room. It goes into the
    /// cart, or if that is full or up in the hoist it falls to dust.
    fn coal_tidied(&mut self) -> bool {
        let oldest = self.coal_lumps().into_iter()
            .filter(|l| self.jail.work.nut != Some(*l) && !self.jail.finds.out.contains_key(l) && self.prop_holders(self.snow.lumps[*l].prop).next().is_none() && !self.staked(self.snow.lumps[*l].prop))
            .min_by_key(|l| self.jail.work.of.get(l).map_or(0, |o| o.1));
        let Some(lump) = oldest else { return false };
        let depth = self.jail.work.of.get(&lump).map_or(0, |o| o.0);
        let body = self.snow_body(lump);
        let at = self.physics.bodies[body].translation() - self.map.point(PRISON_AT);
        let tick = self.tick;
        self.coal_home(lump);
        if self.jail.work.cart.load.len() < self.cart_holds() && !self.jail.work.cart.up() {
            self.cart_takes(depth, 0);
        }
        self.jail.work.tell(tick, "swept", at, 0);
        true
    }
    /// A piece is on the floor: what was in it rolls out of the dust.
    fn work_falls(&mut self) {
        let tick = self.tick;
        while let Some(i) = self.jail.work.falling.iter().position(|f| tick >= f.at) {
            let Falls { face, r, what, by, .. } = self.jail.work.falling.remove(i);
            if let Dug::Coal(depth) = what {
                if self.jail.work.cart.load.len() < self.cart_holds() && self.cart_catches(face) {
                    self.cart_takes(depth, by);
                    continue;
                }
                if self.magnet_takes(face, depth, by) {
                    continue;
                }
            }
            let side = self.jail.work.random(100) as f32 / 99. - 0.5;
            let at = Vector::from_array(prison_plan().faces[face].at);
            let centre = self.map.point(PRISON_AT);
            let lump = if let Dug::Find(kind) = what {
                // Over the cart, if it stands there, to the feet of whoever dug it out.
                self.coal_take(Self::find_size(kind), centre + Vector::new(at.x, at.y + 0.1, at.z - 0.3), Vector::new(side * 0.4, 0.5, -1.2))
            } else {
                self.coal_take(r, centre + Vector::new(at.x + side * 0.3, r + 0.12, at.z - 0.42), Vector::new(side * 1.6, 0.9, -1.2))
            };
            let name = self.players.get(&by).map_or(String::new(), |p| p.name.clone());
            match (what, lump) {
                (Dug::Nut, _) => self.jail.work.nut = lump,
                (Dug::Coal(depth), Some(lump)) => { self.jail.work.of.insert(lump, (depth, tick)); }
                (Dug::Find(kind), Some(lump)) => {
                    self.find_floats(lump, true);
                    // To the left of the digger's eyes: on the right the pick is in the way.
                    let eye = self.players.get(&by).map_or(at, |p| self.eye(p) - centre);
                    self.jail.finds.hover.insert(lump, Vector::new((eye.x - 0.44).clamp(at.x - 0.62, at.x + 0.5), (eye.y - 0.12).clamp(1.2, 1.55), (eye.z + 1.05).clamp(5.2, 5.75)));
                    self.jail.finds.out.insert(lump, (kind, name, tick));
                }
                (Dug::Find(kind), None) => self.shelve(kind, name, by),
                _ => {}
            }
        }
    }
    fn work_coal(&mut self) {
        let (tick, plan) = (self.tick, prison_plan());
        let centre = self.map.point(PRISON_AT);
        let hopper = Vector::from_array(plan.hopper.at);
        let hatch = Vector::from_array(plan.hatch);
        for lump in self.coal_lumps() {
            if self.staked(self.snow.lumps[lump].prop) {
                continue;
            }
            let body = self.snow_body(lump);
            let (at, v) = (self.physics.bodies[body].translation() - centre, self.physics.bodies[body].linvel());
            if self.find_kept(lump, at, !in_cell(at)) {
                continue;
            }
            if !in_cell(at) {
                self.coal_home(lump);
                continue;
            }
            let held = self.prop_holders(self.snow.lumps[lump].prop).next().is_some();
            if self.cart_scoops(lump, at, held) {
                continue;
            }
            let nut = self.jail.work.nut == Some(lump);
            if nut && !self.jail.work.shelf && (at - hatch).length() < 0.65 {
                let by = self.prop_holders(self.snow.lumps[lump].prop).next().unwrap_or(self.snow.lumps[lump].holder);
                self.coal_home(lump);
                let w = &mut self.jail.work;
                w.shelf = true;
                w.worked = tick;
                w.tell(tick, "given", hatch, by);
                w.guard_job(tick, Guard::Crack, by, Some(plan.guard.hatch));
                continue;
            }
            let off = at - hopper;
            let within = |by: f32| off.x.abs() < plan.hopper.size[0] / 2. + by && off.z.abs() < plan.hopper.size[2] / 2. + by;
            let (inside, r) = (within(-0.06), self.snow.lumps[lump].radius);
            let full = self.jail.work.hopper;
            let refuses = nut || full >= HOPPER_FULL || self.jail.finds.out.contains_key(&lump);
            let held: Vec<i32> = self.prop_holders(self.snow.lumps[lump].prop).collect();
            if !held.is_empty() {
                self.jail.work.flew.remove(&lump);
                // Pulled at the hopper it would stick to its side: it slides up over the rim.
                let inward = held.iter().filter_map(|a| self.players[a].grab.as_ref()).any(|g| g.force.x * off.x + g.force.z * off.z < 0.);
                if inward && !refuses && !inside && within(r + 0.08) && at.y < plan.hopper.size[1] + r {
                    self.physics.bodies[body].set_linvel(Vector::new(v.x, v.y.max(2.), v.z), true);
                }
                continue;
            }
            let last = self.jail.work.flew.insert(lump, v);
            if inside && refuses && at.y < 0.95 {
                self.physics.bodies[body].set_linvel(Vector::new(0., 3.2, 2.4), true);
                self.jail.work.flew.remove(&lump);
                continue;
            }
            if inside && !refuses && at.y < 0.55 + 0.08 * full as f32 {
                self.coal_home(lump);
                let w = &mut self.jail.work;
                w.hopper += 1;
                w.worked = tick;
                w.tell(tick, "hopper", at, 0);
                continue;
            }
            if let Some(last) = last.filter(|l| !nut && !self.jail.finds.out.contains_key(&lump) && r >= COAL_SPLITS && l.length() > COAL_BREAK_PACE && (v - *l).length() > 2.5) {
                self.coal_split(lump, at, last, v);
            }
        }
    }
    fn coal_split(&mut self, lump: usize, at: Vector, came: Vector, goes: Vector) {
        if self.coal_lumps().len() >= COAL_MOST {
            return;
        }
        let r = self.snow.lumps[lump].radius * 0.76;
        let side = Vector::new(came.z, 0., -came.x).normalize_or(Vector::X);
        let goes = goes * 0.5 + Vector::Y;
        let centre = self.map.point(PRISON_AT);
        let Some(half) = self.coal_take(r, centre + at + side * r * 1.05, goes + side * 1.2) else { return };
        if let Some(depth) = self.jail.work.of.get(&lump).copied() {
            self.jail.work.of.insert(half, depth);
        }
        self.snow_size(lump, r);
        self.coal_weigh(lump);
        let body = self.snow_body(lump);
        self.physics.bodies[body].set_translation(centre + at - side * r * 1.05, true);
        self.physics.bodies[body].set_linvel(goes - side * 1.2, true);
        let (tick, by) = (self.tick, self.snow.lumps[lump].holder);
        let w = &mut self.jail.work;
        w.flew.remove(&lump);
        w.tell(tick, "break", at, by);
        w.noise(tick);
        self.revision += 1;
    }
    fn work_guard(&mut self) {
        let (tick, plan) = (self.tick, prison_plan());
        let centre = self.map.point(PRISON_AT);
        let g = self.jail.work.guard;
        if g.state == Guard::Crack && tick == g.from + span(CRACK_BANG) && self.jail.work.shelf {
            let w = &mut self.jail.work;
            w.shelf = false;
            w.tell(tick, "crack", Vector::from_array(plan.hatch), g.target);
            w.mouse_do(tick, Mouse::Hide, 0, 3.);
            self.jail_cut(30);
        }
        let rapping = |g: &GuardNow| g.state == Guard::Rap || g.next.is_some_and(|n| n.0 == Guard::Rap);
        let nearest = |from: [f32; 2]| {
            self.jail.inside.keys().filter_map(|a| {
                let at = self.physics.bodies[self.players.get(a)?.body].translation() - centre;
                Some((*a, at.x, (at.x - from[0]).hypot(at.z - from[1])))
            }).min_by(|a, b| a.2.total_cmp(&b.2))
        };
        let near = nearest(self.jail.work.guard_at(tick));
        let beside = near.map(|(_, x, _)| self.guard_beside([x.clamp(plan.guard.route[0][0], 1.2), plan.guard.door[1]]));
        // A host he never takes his eyes off. Friends stay for minutes: he goes on with his rounds and looks at one now and then.
        let guest = self.players.iter().find(|(a, p)| p.mine && !p.role.flying && !self.is_jailed(**a) && !self.jail.life.guests.contains_key(a)).map(|(a, _)| *a);
        let friends: Vec<i32> = self.jail.life.guests.keys().copied().collect();
        let schemes = self.king_schemes();
        let w = &mut self.jail.work;
        if tick >= w.worked.max(w.rapped) + span(GUARD_IDLE) && !rapping(&w.guard) && w.guard.state != Guard::Nod {
            if let Some((who, _, _)) = near {
                w.guard_job(tick, Guard::Rap, who, beside);
                if rapping(&w.guard) {
                    w.rapped = tick;
                    self.revision += 1;
                }
                return;
            }
        }
        if tick < w.guard.until {
            return;
        }
        self.revision += 1;
        if w.guard.state == Guard::Walk {
            w.guard.at = w.guard.to;
            if let Some((job, who)) = w.guard.next {
                w.guard.from = tick;
                w.guard_do(tick, job, who);
                if job == Guard::Rap {
                    w.tell(tick, "rap", Vector::new(w.guard.at[0], 1.4, -4.2), 0);
                }
                return;
            }
        }
        if let Some((job, who, seconds)) = w.acts.pop_front() {
            w.guard_do(tick, job, who);
            w.guard.until = tick + span(seconds);
            return;
        }
        let stove = plan.guard.stove;
        if w.shelf {
            w.guard_walk(tick, plan.guard.hatch, Some((Guard::Crack, 0)));
        } else if w.guard.state == Guard::Nod {
            w.guard_do(tick, Guard::Wake, 0);
        } else if let Some(guest) = guest {
            w.guard_do(tick, Guard::Look, guest);
        } else if w.guard.state == Guard::Walk && w.guard.at == stove {
            w.guard_do(tick, Guard::Nod, 0);
        } else if w.guard.state == Guard::Walk && w.random(2) == 0 {
            let friend = if friends.is_empty() || w.random(2) == 0 { None } else { Some(friends[w.random(friends.len())]) };
            w.guard_do(tick, Guard::Look, friend.or(near.map(|n| n.0)).unwrap_or(0));
        } else if w.random(6) == 0 && tick < w.worked.max(w.rapped) + span(20.) || schemes {
            w.guard_walk(tick, stove, None);
        } else {
            let [a, b] = plan.guard.route;
            let x = a[0] + (b[0] - a[0]) * w.random(100) as f32 / 99.;
            w.guard_walk(tick, [x, a[1]], None);
        }
    }
    fn work_mouse(&mut self) {
        let tick = self.tick;
        if self.jail.work.tune.deaf >= 2 {
            let centre = self.map.point(PRISON_AT);
            let called = self.jail.inside.keys().filter_map(|a| self.players.get(a)).any(|p| {
                let at = self.physics.bodies[p.body].translation() - centre;
                prison_plan().pipes.iter().any(|q| (at.x - q[0]).hypot(at.z - q[2]) < PIPE_NEAR)
            });
            if called {
                let t = &mut self.jail.work.tune;
                (t.deaf, t.again) = (0, t.again.min(tick.max(t.over()) + span(TUNE_CALLED)));
            }
        }
        let w = &mut self.jail.work;
        if tick >= w.tune.again && tick >= w.shows {
            w.tune.deaf = if w.tune.from > 0 && w.tune.got == 0 { w.tune.deaf.saturating_add(1) } else { 0 };
            w.tune.from = tick;
            w.tune.got = 0;
            w.tune.again = w.tune.over() + span(if w.tune.deaf >= 2 { TUNE_RARE } else { TUNE_AGAIN });
            w.mouse_do(tick, Mouse::Knock, 0, TUNE_NOTE * w.tune.notes.len() as f64);
            self.revision += 1;
        }
        if tick < w.mouse.until {
            return;
        }
        // A whim comes when he has nothing else to do; never in the middle of what somebody plays with him.
        let k = &self.jail.king;
        let rests = matches!(k.act, KingAct::Seat | KingAct::Stand) && k.next.is_empty() && k.plays.is_none_or(|p| tick > p.1 + span(KING_PLAYS));
        let away = w.guard.state == Guard::Walk && w.guard.to[0] < w.guard.at[0] && rests;
        let teases = away && w.mouse.state == Mouse::Sit && w.random(2) == 0;
        let (state, seconds) = match w.mouse.state {
            Mouse::Tease if rests => (Mouse::Sleep, 3.),
            _ if teases => (Mouse::Tease, 3.),
            _ => (Mouse::Sit, 3. + w.random(5) as f64),
        };
        w.mouse_do(tick, state, 0, seconds);
        if state != Mouse::Sit {
            w.whim = tick;
        }
        self.revision += 1;
    }
    fn work_put(&self, block: &mut Value) {
        let w = &self.jail.work;
        let (g, m) = (&w.guard, &w.mouse);
        block["faces"] = json!(w.faces);
        block["tough"] = json!(FACE_POINTS);
        block["cuts"] = json!(w.cuts);
        block["picks"] = json!(w.picks);
        block["nut"] = json!(w.nut.map_or(-1, |n| n as i32));
        block["hopper"] = json!(w.hopper);
        self.cart_put(block);
        block["shelf"] = json!(w.shelf);
        block["tune"] = json!({"notes": w.tune.notes, "from": w.tune.from, "got": w.tune.got, "by": w.tune.by});
        block["guard"] = json!([g.state, g.from, g.until, g.target, g.at[0], g.at[1], g.to[0], g.to[1]]);
        block["mouse"] = json!([m.state, m.from, m.until, m.arg]);
        block["tally"] = json!(w.tally);
        block["events"] = w.events.iter().map(|(n, t, kind, at, who, row)| json!([n, t, kind, at.x, at.y, at.z, who, row])).collect();
    }
}
