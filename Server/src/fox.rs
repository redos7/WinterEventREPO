// The fox of the estate: wild, shy, clever, and a thief. The world decides what she does; everybody works out the same
// movement from the plan's tick (Mod/Fox*.cs). Between two decisions nothing is sent. Places are map metres.
include!("fox_ways.rs");
include!("fox_mind.rs");

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum FoxAct {
    Go,
    Stand,
    Paw,
    Sit,
    Lie,
    Curl,
    Sniff,
    Listen,
    Crouch,
    Leap,
    Dive,
    Out,
    Dig,
    Bury,
    Shake,
    Roll,
    Stretch,
    Yawn,
    Chase,
    Shame,
    Bow,
    Sing,
    Reach,
    Eat,
    Pet,
    Snap,
    Tilt,
    Gift,
    Lick,
    Scratch,
    Hop,
    Slip,
}

#[derive(Clone, Debug)]
struct FoxPlan {
    id: u32,
    act: FoxAct,
    start: u64,
    turn: u64,
    /// Without the turn.
    span: u64,
    from: FoxSpot,
    to: FoxSpot,
    high: f32,
    yaw: [f32; 2],
    way: Option<FoxWay>,
    side: i8,
    beat: f32,
}
impl FoxPlan {
    fn end(&self) -> u64 {
        self.start + self.turn + self.span
    }
    /// Where she is, how she faces, and how fast she goes.
    fn at(&self, tick: u64) -> (FoxSpot, f32, f32) {
        let age = tick.saturating_sub(self.start);
        let turning = if self.turn == 0 { 1. } else { (age as f32 / self.turn as f32).min(1.) };
        let yaw = self.yaw[0] + (self.yaw[1] - self.yaw[0]) * turning * turning * (3. - 2. * turning);
        let t = age.saturating_sub(self.turn) as f32 / TICK_HZ as f32;
        match &self.way {
            Some(w) if age > self.turn => {
                let (at, yaw) = w.body(w.gone(t));
                (at, yaw, w.speed_at(t))
            }
            None if matches!(self.act, FoxAct::Leap | FoxAct::Hop | FoxAct::Slip) => {
                let u = (t * TICK_HZ as f32 / self.span.max(1) as f32).min(1.);
                let u = if self.act == FoxAct::Slip { 1. - (1. - u) * (1. - u) } else { u };
                ([self.from[0] + (self.to[0] - self.from[0]) * u, self.from[1] + (self.to[1] - self.from[1]) * u], yaw, 0.)
            }
            _ => (self.from, yaw, 0.),
        }
    }
    fn json(&self) -> Value {
        let c = |v: f32| (v * 100.).round() as i32;
        let d = |v: f32| (v * 10.).round() / 10.;
        json!({
            "n": self.id, "act": self.way.as_ref().map_or(json!(self.act), |w| json!(w.gait.name)), "t": self.start, "turn": self.turn, "span": self.span,
            "at": [c(self.from[0]), c(self.from[1])], "to": [c(self.to[0]), c(self.to[1])], "high": c(self.high), "yaw": [d(self.yaw[0]), d(self.yaw[1])],
            "way": self.way.as_ref().map(|w| w.points.iter().flat_map(|p| [c(p[0]), c(p[1])]).collect::<Vec<_>>()),
            "v": self.way.as_ref().map(|w| [w.v0, w.asked, w.v1].map(|v| (v * 1000.).round() / 1000.)),
            "beatat": self.way.as_ref().map(|w| (w.phase0 * 1000.).round() / 1000.), "side": self.side, "beat": self.beat,
        })
    }
}

/// Whom or what she looks at. The mod finds the live place of it, so that a glance costs nothing.
#[derive(Clone, Copy, Debug, PartialEq, Default)]
enum FoxEye {
    #[default]
    Nothing,
    Guest(i32),
    Cat,
    Place([f32; 3]),
    /// Something that is under way in the list of goods (a lantern).
    Good(u64),
}

/// 0 to 1, all of them drift back to what she is by nature.
#[derive(Clone, Copy, Debug)]
struct FoxMood {
    curious: f32,
    playful: f32,
    wary: f32,
    sleepy: f32,
    cheeky: f32,
}
impl Default for FoxMood {
    fn default() -> Self {
        FoxMood { curious: 0.35, playful: 0.3, wary: 0.25, sleepy: 0.1, cheeky: 0.15 }
    }
}
impl FoxMood {
    fn drift(&mut self, dt: f32, asleep: bool, alone: bool) {
        let to = |v: &mut f32, goal: f32, seconds: f32| *v += (goal - *v) * (1. - (-dt / seconds).exp());
        to(&mut self.curious, 0.35, 60.);
        to(&mut self.wary, 0.1, 36.);
        to(&mut self.cheeky, 0.15, 150.);
        self.playful = (self.playful + dt * if asleep { 0.004 } else { 0.0016 }).min(1.);
        self.sleepy = (self.sleepy + dt * if asleep { -0.011 } else if alone { 0.0016 } else { 0.0009 }).clamp(0., 1.);
    }
    fn row(&self) -> [u8; 5] {
        // Steps of a tenth: a mood that creeps is no news.
        [self.curious, self.playful, self.wary, self.sleepy, self.cheeky].map(|v| (v.clamp(0., 1.) * 10.).round() as u8 * 10)
    }
}

/// What she has in her mouth, or in the snow. It stays the guest's.
#[derive(Clone, Debug)]
struct FoxLoot {
    owner: i32,
    name: String,
    ware: Ware,
    born: u64,
    since: u64,
}
#[derive(Clone, Debug)]
struct FoxCache {
    id: u32,
    at: FoxSpot,
    loot: FoxLoot,
    /// An old find of hers lies there as well.
    coin: bool,
}
/// Not in this list when nothing: a mouse, the cat's wool, an old find for a friend.
const FOX_MOUSE: u8 = 200;
const FOX_YARN: u8 = 201;
const FOX_FIND: u8 = 202;

#[derive(Clone, Debug, Default)]
struct FoxSeen {
    at: FoxSpot,
    vel: FoxSpot,
    still_since: u64,
    /// Since when the thing in the hand has not been used.
    idle_since: u64,
    hand: u64,
    pieces: u8,
    /// Nothing more from this one for a while.
    scolded: u64,
    petted: u64,
    fed: u64,
    visited: u64,
}

pub(crate) struct Fox {
    plan: FoxPlan,
    /// Decided already, a moment before the present one ends, so that everybody has it in time.
    next: Option<FoxPlan>,
    serial: u32,
    steps: std::collections::VecDeque<FoxStep>,
    mood: FoxMood,
    eye: FoxEye,
    who: i32,
    /// Percent of snow on her back.
    coat: f32,
    asleep: bool,
    mouth: Option<FoxLoot>,
    carries: u8,
    caches: Vec<FoxCache>,
    trail: Vec<Value>,
    /// 0 to 100, by name: it lasts till the next evening.
    trust: BTreeMap<String, f32>,
    gifted: Vec<String>,
    /// By name: how low the frights of this minute can bring somebody, and when the minute is over.
    scares: BTreeMap<String, (f32, u64)>,
    seen: BTreeMap<i32, FoxSeen>,
    seed: u64,
    looked: u64,
    last: Vec<(FoxScene, u64)>,
    robbed: String,
    robbed_at: u64,
    noise: Option<(FoxSpot, u64)>,
    began: u64,
}
impl Default for Fox {
    fn default() -> Self {
        let plan = FoxPlan { id: 0, act: FoxAct::Sit, start: 0, turn: 0, span: crate::ticks(3.), from: FOX_SEAT, to: FOX_SEAT, high: 0., yaw: [135.; 2], way: None, side: 1, beat: 0.5 };
        Fox {
            plan, next: None, serial: 0, steps: Default::default(), mood: Default::default(), eye: FoxEye::Nothing, who: 0, coat: 20., asleep: false, mouth: None, carries: 0, caches: vec![], trail: vec![],
            trust: Default::default(), gifted: vec![], scares: Default::default(), seen: Default::default(), seed: 0, looked: 0, last: vec![], robbed: String::new(), robbed_at: 0, noise: None, began: 0,
        }
    }
}
/// Beside the sleigh, where she always sat.
const FOX_SEAT: FoxSpot = [6.66, -19.12];
/// In the roots of the big spruce by the east gate.
const FOX_DEN: FoxSpot = [11.35, -18.75];
const FOX_LEAD: u64 = 15;
const FOX_NAMES: usize = 1024;
const FOX_KEEP: u64 = crate::ticks(240.);

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
pub struct SavedFox {
    #[serde(default)]
    trust: BTreeMap<String, f32>,
}
impl SavedFox {
    pub(crate) fn is_empty(&self) -> bool {
        self.trust.is_empty()
    }
}

#[derive(Clone, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum FoxOp {
    /// Holds out what is in the hand (or a treat from the bag).
    Feed,
    Pet,
    /// Digs where she buried something.
    Dig { id: u32 },
    /// For films and checks on a stand. A world that was not started with RED_FOX_STAND=1 refuses it.
    Stand { #[serde(default)] scene: Option<String>, #[serde(default)] trust: Option<f32>, #[serde(default)] at: Option<[f32; 2]> },
}

impl Fox {
    fn trust(&self, name: &str) -> f32 {
        self.trust.get(name).copied().unwrap_or(0.)
    }
    /// Never more than one step of trust lost at once: what somebody does to her within a minute counts as one.
    fn befriend(&mut self, name: &str, by: f32) {
        if !self.trust.contains_key(name) && (by <= 0. || self.trust.len() >= FOX_NAMES || name.chars().count() > 64) {
            return;
        }
        let now = self.trust(name);
        let mut floor = FOX_STEPS.iter().rev().find(|s| **s <= now).map_or(0., |s| s - 10.).max(0.);
        if by < 0. {
            let tick = self.looked;
            self.scares.retain(|_, s| s.1 > tick);
            floor = self.scares.entry(name.to_owned()).or_insert((floor, tick + crate::ticks(60.))).0;
        }
        self.trust.insert(name.to_owned(), if by < 0. { (now + by).max(floor.min(now)) } else { (now + by).min(100.) });
    }
    fn pick(&mut self) -> f32 {
        self.seed = self.seed.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((self.seed >> 33) as u32 & 0xffffff) as f32 / 16777216.
    }
    fn between(&mut self, a: f32, b: f32) -> f32 {
        a + (b - a) * self.pick()
    }
}
/// Watches; stays when seen; comes up; takes food; is stroked; lies down beside; brings something.
const FOX_STEPS: [f32; 7] = [0., 15., 30., 45., 60., 80., 95.];
/// How near somebody may come before she goes.
fn fox_radius(trust: f32) -> f32 {
    match trust {
        t if t >= 60. => 0.,
        t if t >= 45. => 0.7,
        t if t >= 30. => 1.1,
        t if t >= 15. => 3.2,
        _ => 5.2,
    }
}

impl Room {
    fn fox_ground(&self) -> &FoxGround {
        self.map.fox.get_or_init(|| FoxGround::new(&self.map, &self.physics))
    }
    fn fox_lives(&self) -> bool {
        !self.map.snow.is_empty() && self.map.stall.is_some()
    }
    fn fox_spot(&self, at: Vector) -> FoxSpot {
        [at.x - self.map.origin[0], at.z - self.map.origin[2]]
    }
    fn fox_point(&self, p: FoxSpot) -> Vector {
        self.map.point([p[0], self.fox_ground().height(p), p[1]])
    }

    /// Told on its own, so that an older mod passes over it and an older world says nothing.
    fn fox_snapshot(&self) -> Value {
        if !self.fox_lives() {
            return Value::Null;
        }
        let f = &self.fox;
        let eye = match f.eye {
            FoxEye::Nothing => json!([0]),
            FoxEye::Guest(a) => json!([1, a]),
            FoxEye::Cat => json!([2]),
            FoxEye::Place(p) => json!([3, (p[0] * 100.).round(), (p[1] * 100.).round(), (p[2] * 100.).round()]),
            FoxEye::Good(id) => json!([4, id]),
        };
        let trust: Vec<_> = self.players.iter().filter_map(|(a, p)| { let t = f.trust(&p.name); (t >= 1.).then(|| json!([a, t as u32 / 5 * 5])) }).collect();
        json!({
            "plan": f.next.as_ref().unwrap_or(&f.plan).json(), "eye": eye, "who": f.who, "mood": f.mood.row(), "coat": (f.coat / 10.).round() as i32 * 10,
            "mouth": f.mouth.as_ref().map_or(f.carries, |l| l.ware.kind), "owner": f.mouth.as_ref().map_or(0, |l| l.owner),
            "caches": f.caches.iter().map(|c| json!([c.id, (c.at[0] * 100.).round() as i32, (c.at[1] * 100.).round() as i32, c.loot.owner])).collect::<Vec<_>>(),
            "trail": f.trail, "trust": trust, "den": FOX_DEN.map(|v| (v * 100.).round() as i32),
        })
    }

    pub(crate) fn fox_command(&mut self, actor: i32, op: FoxOp) -> Result<()> {
        if !self.fox_lives() {
            return Err("cannot_use".into());
        }
        if let FoxOp::Stand { scene, trust, at } = op {
            return self.fox_stand(actor, scene, trust, at);
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.removed || p.role.flying || p.role.hidden || p.seat.is_some() || p.tumble.is_some() || self.is_jailed(actor) {
            return Err("cannot_use".into());
        }
        let name = p.name.clone();
        let body = self.physics.bodies[p.body].translation();
        let here = self.fox_spot(body);
        let (at, _, _) = self.fox.plan.at(self.tick);
        let level = (body.y - p.half() - self.fox_point(at).y).abs() < 0.9;
        let d = if level { far(here, at) } else { f32::INFINITY };
        match op {
            FoxOp::Dig { id } => {
                let k = self.fox.caches.iter().position(|c| c.id == id).ok_or("no_item")?;
                if far(self.fox.caches[k].at, here) > 1.9 {
                    return Err("out_of_reach".into());
                }
                let cache = self.fox.caches.remove(k);
                self.fox_home(cache.loot);
                if cache.coin {
                    self.coin_given(actor);
                }
                // She admires a good nose.
                self.fox.befriend(&name, 4.);
                if self.fox.caches.is_empty() {
                    self.fox.trail.clear();
                }
                let mood = &mut self.fox.mood;
                (mood.curious, mood.cheeky) = ((mood.curious + 0.3).min(1.), (mood.cheeky + 0.1).min(1.));
                if d < 14. && !self.fox.asleep {
                    self.fox.eye = FoxEye::Guest(actor);
                }
            }
            FoxOp::Pet => {
                let trust = self.fox.trust(&name);
                if d > 1.75 {
                    return Err("out_of_reach".into());
                }
                if trust < 60. {
                    // A hand that grabs at her.
                    self.fox.befriend(&name, -5.);
                    self.fox_flee(here, 0.5, true);
                    return Err("fox_shy".into());
                }
                if self.fox.plan.act == FoxAct::Pet && self.tick < self.fox.plan.end() {
                    return Ok(());
                }
                if self.fox.carries != 0 || self.fox.mouth.is_some() || matches!(self.fox.plan.act, FoxAct::Leap | FoxAct::Dive | FoxAct::Hop) {
                    return Err("cannot_use".into());
                }
                let seen = self.fox.seen.entry(actor).or_default();
                if self.tick >= seen.petted {
                    seen.petted = self.tick + crate::ticks(45.);
                    self.fox.befriend(&name, 3.);
                }
                self.fox.mood.wary *= 0.3;
                self.fox.mood.sleepy = (self.fox.mood.sleepy + 0.05).min(1.);
                self.fox.who = actor;
                let side = if fox_angle(toward(at, here) - self.fox.plan.at(self.tick).1) > 0. { 1 } else { -1 };
                let was = self.fox.asleep;
                self.fox_now(vec![FoxStep::Face(FoxAct::Pet, 3.6, toward(at, here), side), if was { FoxStep::Do(FoxAct::Curl, 30.) } else { FoxStep::Do(FoxAct::Sit, 3.) }]);
                self.fox.asleep = was;
            }
            FoxOp::Feed => {
                let trust = self.fox.trust(&name);
                if self.fox_food(actor).is_none() {
                    return Err("no_item".into());
                }
                // A friend is heard from farther away.
                if d > if trust < 45. { 4.5 } else { 9. } {
                    return Err("out_of_reach".into());
                }
                if trust < 45. {
                    // Holding it out is noticed all the same.
                    self.fox.mood.curious = (self.fox.mood.curious + 0.15).min(1.);
                    self.fox.eye = FoxEye::Guest(actor);
                    return Err("fox_shy".into());
                }
                if self.fox.who == actor && self.fox.steps.iter().any(|s| matches!(s, FoxStep::Bite(_))) {
                    return Ok(());
                }
                // (On a porch or a roof: she could not come.)
                if self.fox_find(actor).is_none() {
                    return Err("out_of_reach".into());
                }
                if self.fox.carries != 0 || self.fox.mouth.is_some() || matches!(self.fox.plan.act, FoxAct::Leap | FoxAct::Dive | FoxAct::Hop) {
                    return Err("cannot_use".into());
                }
                self.fox_scene(FoxScene::Feed, actor);
            }
            FoxOp::Stand { .. } => return Err("cannot_use".into()),
        }
        self.revision += 1;
        Ok(())
    }

    fn fox_stand(&mut self, actor: i32, scene: Option<String>, trust: Option<f32>, at: Option<[f32; 2]>) -> Result<()> {
        static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
        if !*ON.get_or_init(|| std::env::var("RED_FOX_STAND").is_ok_and(|v| v == "1")) {
            return Err("cannot_use".into());
        }
        if let Some(t) = trust.filter(|t| t.is_finite()) {
            let name = self.players.get(&actor).ok_or("not_joined")?.name.clone();
            self.fox.trust.insert(name, t.clamp(0., 100.));
        }
        if let Some(p) = at.filter(|p| p.iter().all(|v| v.is_finite())) {
            let to = self.fox_ground().near(p, 2.).ok_or("out_of_reach")?;
            let (start, yaw) = (self.tick + 1, self.fox.plan.at(self.tick).1);
            self.fox.steps.clear();
            self.fox_spot_plan(FoxAct::Stand, start, to, yaw, yaw, 1.5, 1);
        }
        if let Some(name) = scene {
            let scene = fox_named(&name).ok_or("invalid_festive")?;
            (self.fox.robbed, self.fox.robbed_at) = (String::new(), 0);
            self.fox.mood.wary = 0.1;
            self.fox_scene(scene, actor);
            self.fox_step_from(self.tick + 1);
        }
        self.revision += 1;
        Ok(())
    }

    /// What this guest could give her: the kind of it.
    fn fox_food(&self, actor: i32) -> Option<u8> {
        self.goods.hand(actor).map(|h| h.ware.kind).filter(|k| [MANDARIN, COOKIE, SUSHKI, CHESTNUTS, BAG_TREAT].contains(k))
    }

    // ---- what is a guest's stays a guest's
    fn fox_home(&mut self, loot: FoxLoot) {
        let actor = self.players.iter().find(|(_, p)| p.name == loot.name).map(|(a, _)| *a);
        match actor {
            Some(a) => self.goods.bags.entry(a).or_default().put(loot.ware, loot.born),
            None => {
                let tick = self.tick;
                let ware = Ware { age: if loot.ware.fresh() { 0 } else { tick.saturating_sub(loot.born).min(u32::MAX.into()) as u32 }, ..loot.ware };
                let mut bag = GoodsBag::default();
                bag.put(ware, tick);
                let more = bag.saved(tick);
                let kept = self.goods.kept.entry(loot.name).or_default();
                for (from, to) in [(more.sealed, &mut kept.sealed), (more.gifts, &mut kept.gifts)] {
                    for (k, n) in from {
                        let have = to.entry(k).or_default();
                        *have = have.saturating_add(n).min(GOODS_PURSE);
                    }
                }
                kept.open.extend(more.open);
            }
        }
        self.revision += 1;
    }
    /// Everything of this guest's goes home (they leave), or everything there is (somebody turns the lights out).
    fn fox_gives_back(&mut self, name: Option<&str>) {
        let mine = |l: &FoxLoot| name.is_none_or(|n| l.name == n);
        let mut home = vec![];
        if self.fox.mouth.as_ref().is_some_and(mine) {
            home.extend(self.fox.mouth.take());
        }
        let (go, stay): (Vec<_>, Vec<_>) = std::mem::take(&mut self.fox.caches).into_iter().partition(|c| mine(&c.loot));
        home.extend(go.into_iter().map(|c| c.loot));
        self.fox.caches = stay;
        if self.fox.caches.is_empty() {
            self.fox.trail.clear();
        }
        for l in home {
            self.fox_home(l);
        }
    }
    pub(crate) fn fox_leave(&mut self, actor: i32) {
        if let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) {
            self.fox_gives_back(Some(&name));
        }
        self.fox.seen.remove(&actor);
        if self.fox.eye == FoxEye::Guest(actor) {
            self.fox.eye = FoxEye::Nothing;
        }
    }
    /// What she has of theirs, for a save: as if it lay in their bags.
    fn fox_owes(&self) -> Vec<(String, Ware, u64)> {
        self.fox.mouth.iter().chain(self.fox.caches.iter().map(|c| &c.loot)).map(|l| (l.name.clone(), l.ware.clone(), l.born)).collect()
    }
    pub(crate) fn fox_saved(&self) -> SavedFox {
        SavedFox { trust: self.fox.trust.iter().filter(|(_, t)| **t >= 1.).map(|(n, t)| (n.clone(), (t * 10.).round() / 10.)).collect() }
    }
    /// What was won stays, a little less of it. (Called when a world starts, not when a guest comes back.)
    pub(crate) fn fox_load(&mut self, saved: SavedFox) {
        self.fox.trust = saved.trust.into_iter().filter(|(n, t)| n.chars().count() <= 64 && t.is_finite() && *t >= 1.).take(FOX_NAMES).map(|(n, t)| (n, t.min(100.))).collect();
    }

    // ---- what reaches her
    /// `loud`: 1 a firecracker at arm's length. She hears it far away.
    fn fox_hears(&mut self, at: Vector, loud: f32, by: i32) {
        if !self.fox_lives() {
            return;
        }
        let from = self.fox_spot(at);
        let (here, _, _) = self.fox.plan.at(self.tick);
        let much = loud * (1.25 - far(from, here) / 26.).clamp(0., 1.);
        if much < 0.08 {
            return;
        }
        self.fox.mood.wary = (self.fox.mood.wary + 0.7 * much).min(1.);
        self.fox.noise = Some((from, self.tick));
        if far(from, here) < 14. {
            if let Some(name) = self.players.get(&by).map(|p| p.name.clone()) {
                self.fox.befriend(&name, -3.);
            }
        }
        if much > 0.3 {
            self.fox_flee(from, much, false);
        }
        self.revision += 1;
    }
    /// A snowball breaking on her or beside her.
    fn fox_snowed(&mut self, at: Vector, by: i32) {
        if !self.fox_lives() {
            return;
        }
        let from = self.fox_spot(at);
        let (here, _, _) = self.fox.plan.at(self.tick);
        let d = far(from, here);
        let height = at.y - self.fox_point(here).y;
        if d > 2.2 || !(-0.3..1.4).contains(&height) || matches!(self.fox.plan.act, FoxAct::Dive) {
            return;
        }
        let Some(name) = self.players.get(&by).map(|p| p.name.clone()) else { return };
        let hit = d < 0.55;
        // A friend's snowball beside her is a game.
        if !hit && self.fox.trust(&name) >= 45. {
            self.fox.mood.playful = (self.fox.mood.playful + 0.25).min(1.);
            self.fox.befriend(&name, 0.5);
            if self.fox.steps.is_empty() && self.fox.plan.act != FoxAct::Go && !self.fox.asleep {
                self.fox_now(vec![FoxStep::Face(FoxAct::Snap, 1.7, toward(here, from), 1), FoxStep::Face(FoxAct::Bow, 1.6, toward(here, from), 1)]);
            }
            self.revision += 1;
            return;
        }
        self.fox.befriend(&name, if hit { -12. } else { -4. });
        self.fox.coat = if hit { 100. } else { self.fox.coat };
        let thrower = self.players.get(&by).map_or(from, |p| self.fox_spot(self.physics.bodies[p.body].translation()));
        self.fox_flee(thrower, if hit { 0.9 } else { 0.6 }, true);
        self.revision += 1;
    }
}
fn fox_angle(a: f32) -> f32 {
    (a + 180.).rem_euclid(360.) - 180.
}

#[cfg(test)]
#[path = "fox_tests.rs"]
mod fox_tests;
