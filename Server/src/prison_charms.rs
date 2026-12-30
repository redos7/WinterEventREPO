/// The charms on the pick: with steel, crystal and gold a place on the handle becomes free, and at the bench between rack and coal one
/// chooses one of three for it.
///
/// Every charm answers to what the hands do: none digs while nobody strikes. What it strikes by itself (the bell's second blow,
/// the piece a spark brings down) never lights a glint, goes on a row, charges a pick or sets off another charm, so nothing here
/// can feed itself. They are kept by name for the evening, as the pick is, and go with it at the host's reset.
const CHARMS: u8 = 10;
const CHARM_BELL: u8 = 0;
const CHARM_MAGNET: u8 = 1;
const CHARM_FOX: u8 = 2;
const CHARM_FORK: u8 = 3;
const CHARM_SPARK: u8 = 4;
const CHARM_RING: u8 = 5;
const CHARM_MITTENS: u8 = 6;
const CHARM_ICICLE: u8 = 7;
const CHARM_TAIL: u8 = 8;
const CHARM_STAR: u8 = 9;
/// Not on the hooks yet: his spoon waits for the Mouse King's own throw (prison_king.rs).
const CHARMS_AWAY: [u8; 1] = [CHARM_TAIL];
const HOOKS: usize = 3;
const BENCH_REACH: f32 = 2.1;

/// Every so many glints in a row the bell strikes once more, so long after the blow.
const BELL_EVERY: u32 = 4;
const BELL_AFTER: f64 = 0.33;
const BELL_WORTH: u8 = 3;
/// About a second after the glint it rings once more, clearly: whoever's next blow falls on that ring gets a third blow, of gold, and it
/// brings down what it hits. A key that is only held falls later than this by itself. It is judged in the player's own game
/// (Mod/PrisonCharmRules.cs): here only whether it can be true.
const RING_ANSWERED: [f64; 2] = [0.8, 1.6];
const RING_TOLD: f64 = 0.6;
/// With the ring a full blow is worth this wherever it goes in.
const RING_WORTH: u8 = 5;
/// From the clean blow that lit two glints: both within this, and sparks run along the wall. What they do to the places one and
/// two further on, and from how many points on a piece beside comes down by them (one, the loosest).
const SPARK_BREATH: f64 = 2.8;
const SPARK_CRACKS: [u8; 2] = [4, 3];
const SPARK_RIPE: u8 = FACE_POINTS - 2;
const SPARK_RUNS: f64 = 0.16;
const BRITTLE_LASTS: f64 = 7.;
/// A friend beside one: on this place or the next, so long since their last blow.
const BESIDE_LASTS: f64 = 3.;
/// Through the air into the cart.
const MAGNET_FLIES: f64 = 0.6;
/// What the fox smells between two finds: a piece with so many lumps more behind it.
const NEST_LUMPS: usize = 3;
const NEST_FIRST: f64 = 8.;
const NEST_EVERY: [f64; 2] = [20., 35.];
const TAIL_EVERY: [f64; 2] = [35., 60.];
const TAIL_FLIES: f64 = 0.7;
/// The star's glimmer hangs so long, and is hit from so near.
const GLIMMER_LASTS: f64 = 12.;
const GLIMMER_REACH: f32 = 0.25;

#[derive(Deserialize)]
struct BenchPlan {
    /// Its foot, and the way its hooks look, degrees from z towards x.
    at: [f32; 3],
    yaw: f32,
    /// Its box: along the bench, up, across.
    solid: [f32; 3],
}
fn bench_plan() -> &'static BenchPlan {
    static PLAN: std::sync::OnceLock<BenchPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/prison_bench.json")).expect("invalid bench"))
}
impl BenchPlan {
    fn solid(&self, centre: Vector) -> Collider {
        let [w, h, d] = self.solid;
        ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
            .position(Pose::from_parts(centre + Vector::from_array(self.at) + Vector::Y * (h * 0.5), Rotation::from_rotation_y(self.yaw.to_radians())))
            .collision_groups(door_groups(false)).friction(0.6).build()
    }
}

/// What hangs on one's pick, and the three on the hooks for the next place (none: no place is free).
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedCharms {
    #[serde(default)]
    pub has: Vec<u8>,
    #[serde(default)]
    pub offer: Vec<u8>,
}
/// The charms of one pick, a bit for each.
#[derive(Clone, Copy, Debug, Default, PartialEq)]
struct Charms(u16);
impl Charms {
    fn of(list: &[u8]) -> Self {
        Charms(list.iter().filter(|c| **c < CHARMS).fold(0u16, |all, c| all | 1u16 << *c))
    }
    fn has(self, charm: u8) -> bool {
        self.0 >> charm & 1 == 1
    }
}

/// How a blow on the coal went in: what it is worth follows from this alone.
#[derive(Clone, Copy, Default)]
struct BlowOn { full: bool, clean: bool, lit: bool, row: u32, together: bool, beside: bool, soft: bool, charms: Charms }
fn blow_worth(b: BlowOn) -> u8 {
    let bare = (if b.clean { 3 } else if b.full { 2 } else { 1 }) + if b.lit { 2 + (b.row >= 4) as u8 } else { 0 };
    let bare = if b.full && !b.lit && b.charms.has(CHARM_RING) { bare.max(RING_WORTH) } else { bare };
    // A rich place and a brittle wall are not more than one of them.
    (bare + (b.full && b.beside) as u8 + 2 * b.together as u8) * if b.soft { 2 } else { 1 }
}

/// A blow nobody's hand makes, on its way. `falls`: it may bring the piece down.
#[derive(Clone, Copy, Debug)]
struct Later { at: u64, face: usize, place: [f32; 2], worth: u8, falls: bool, by: i32, kind: &'static str, row: u32 }
#[derive(Clone, Copy, Debug)]
struct Glimmer { face: usize, at: [f32; 2], until: u64, by: i32 }
#[derive(Default)]
struct Tricks {
    /// Whose fork has taken a miss in the row that runs now.
    forgiven: std::collections::BTreeSet<i32>,
    /// Whose row began on another's glimmer: it leaves none itself.
    carried: std::collections::BTreeSet<i32>,
    /// Two glints at once: since when, how many of them are hit.
    twins: BTreeMap<i32, (u64, u8)>,
    /// Whom the bell calls, since which blow.
    calls: BTreeMap<i32, u64>,
    later: Vec<Later>,
    /// Coal in the air: there when, from which place, of which depth, whose.
    flying: Vec<(u64, usize, u8, i32)>,
    brittle: u64,
    glimmer: Option<Glimmer>,
    nest: Option<usize>,
    nest_due: u64,
    /// When he throws his spoon for each.
    spoons: BTreeMap<i32, u64>,
    /// (For the tests: points by one's own blows, and by themselves.)
    #[cfg(test)]
    points: [u64; 2],
}
impl Tricks {
    /// How many in a row this blow makes, whether it hit a glint, and what a charm did for it.
    fn row(&mut self, charms: Charms, needed: u32, actor: i32, (face, hit): (usize, [f32; 2]), tick: u64, glint: bool, was: Option<(usize, u64, u32)>) -> (u32, bool, Option<&'static str>) {
        let runs = was.filter(|(on, when, _)| *on == face && tick <= when + span(GLINT_LASTS)).map(|w| w.2);
        let near = |g: &Glimmer| g.face == face && g.by != actor && tick < g.until && (g.at[0] - hit[0]).hypot(g.at[1] - hit[1]) <= GLIMMER_REACH;
        if glint && self.glimmer.as_ref().is_some_and(near) && runs.is_none_or(|r| r < needed / 2) {
            self.glimmer = None;
            self.carried.insert(actor);
            return (needed / 2, true, Some("carried"));
        }
        if let Some(row) = runs.filter(|_| glint) {
            return (row + 1, true, None);
        }
        if let Some((_, when, row)) = was {
            if row > 0 && charms.has(CHARM_FORK) && tick <= when + span(GLINT_LASTS) && self.forgiven.insert(actor) {
                return (row, false, Some("forgiven"));
            }
        }
        self.row_ends(actor);
        (0, false, None)
    }
    fn row_ends(&mut self, actor: i32) {
        self.forgiven.remove(&actor);
        self.carried.remove(&actor);
    }
    /// True: with this blow both glints were hit in one breath.
    fn sparks(&mut self, charms: Charms, actor: i32, tick: u64, clean: bool, lit: bool) -> bool {
        if !charms.has(CHARM_SPARK) {
            return false;
        }
        let hit = self.twins.get(&actor).filter(|(from, _)| lit && tick <= from + span(SPARK_BREATH)).copied();
        match hit {
            Some((_, 1)) => {
                self.twins.remove(&actor);
                return true;
            }
            Some((from, _)) => {
                self.twins.insert(actor, (from, 1));
            }
            None if clean => {
                self.twins.insert(actor, (tick, 0));
            }
            None => {
                self.twins.remove(&actor);
            }
        }
        false
    }
    /// The row is over and nothing of it is waited for: one works on something else now.
    fn leaves_row(&mut self, actor: i32) {
        self.row_ends(actor);
        self.twins.remove(&actor);
        self.calls.remove(&actor);
    }
    fn leaves(&mut self, actor: i32) {
        self.leaves_row(actor);
        self.spoons.remove(&actor);
    }
}

impl Room {
    fn charms_of(&self, actor: i32) -> Charms {
        self.players.get(&actor).and_then(|p| self.jail.finds.charms.get(&kick_key(&p.name))).map_or(Charms::default(), |c| Charms::of(&c.has))
    }
    /// Prisoners with this charm on their pick.
    fn wearers(&self, charm: u8) -> Vec<i32> {
        if self.jail.finds.charms.is_empty() {
            return Vec::new();
        }
        self.jail.inside.keys().copied().filter(|a| self.jail.work.picks.contains(a) && self.charms_of(*a).has(charm)).collect()
    }
    /// For whoever has a free place on the handle three hang on the hooks, and stay there until one is taken.
    fn bench_lays(&mut self, actor: i32) {
        let places = self.pick_grown(actor) as usize;
        let Some(key) = self.players.get(&actor).map(|p| kick_key(&p.name)) else { return };
        let company = self.jail.inside.keys().any(|a| *a != actor);
        let c = self.jail.finds.charms.get(&key).cloned().unwrap_or_default();
        if places <= c.has.len() || !c.offer.is_empty() || self.jail.finds.charms.len() >= PICK_NAMES && !self.jail.finds.charms.contains_key(&key) {
            return;
        }
        // Alone nobody is offered what needs a friend.
        let mut left: Vec<u8> = (0..CHARMS).filter(|k| !c.has.contains(k) && !CHARMS_AWAY.contains(k) && (company || ![CHARM_MITTENS, CHARM_STAR].contains(k))).collect();
        let mut offer = Vec::new();
        while offer.len() < HOOKS && !left.is_empty() {
            let n = self.jail.work.random(left.len());
            offer.push(left.swap_remove(n));
        }
        if let Some(said) = mine_check("hooks") {
            // On a stand its three digits are the three charms; "hook=9": and that one after them.
            let wanted: Vec<u8> = [said / 100, said / 10 % 10, said % 10].into_iter().chain(mine_check("hook")).filter(|k| !c.has.contains(k)).collect();
            offer.retain(|k| !wanted.contains(k));
            offer = wanted.into_iter().chain(offer).take(HOOKS).collect();
        }
        self.jail.finds.charms.entry(key).or_default().offer = offer;
        self.jail.finds.edits += 1;
        self.revision += 1;
    }
    /// One of the three is tied on; the others go.
    fn charm_tied(&mut self, actor: i32, charm: u8) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let (eye, key) = (self.eye(p) - self.map.point(PRISON_AT), kick_key(&p.name));
        let at = bench_plan().at;
        if (at[0] - eye.x).hypot(at[2] - eye.z) > BENCH_REACH {
            return Err("out_of_reach".into());
        }
        if !self.jail.work.picks.contains(&actor) {
            return Err("no_pick".into());
        }
        let c = self.jail.finds.charms.get_mut(&key).filter(|c| c.offer.contains(&charm)).ok_or("not_on_the_hooks")?;
        c.offer.clear();
        c.has.push(charm);
        self.jail.finds.edits += 1;
        let tick = self.tick;
        self.jail.work.worked = tick;
        self.jail.work.tell_row(tick, "tied", Vector::from_array(at) + Vector::Y, actor, charm as u32);
        self.revision += 1;
        self.bench_lays(actor);
        Ok(())
    }

    /// Somebody who digs beside, when either of the two has the mittens.
    fn digs_beside(&self, actor: i32, face: usize, charms: Charms) -> bool {
        self.jail.work.rows.iter().any(|(a, (on, when, _))| {
            *a != actor && on.abs_diff(face) <= 1 && self.tick <= when + span(BESIDE_LASTS) && (charms.has(CHARM_MITTENS) || self.charms_of(*a).has(CHARM_MITTENS))
        })
    }
    /// What a blow sets off besides itself. `row`: 0 unless it hit a glint.
    fn charms_struck(&mut self, actor: i32, charms: Charms, face: usize, place: [f32; 2], clean: bool, row: u32) {
        let tick = self.tick;
        let w = &mut self.jail.work;
        if row > 0 && row.is_multiple_of(BELL_EVERY) && charms.has(CHARM_BELL) {
            w.tricks.later.push(Later { at: tick + span(BELL_AFTER), face, place, worth: BELL_WORTH, falls: true, by: actor, kind: "echo", row });
            // (With the scale whole the next blow is the collapse.)
            if !w.slides.charged.contains(&actor) {
                w.tricks.calls.insert(actor, tick);
            }
        }
        if w.tricks.sparks(charms, actor, tick, clean, row > 0) {
            let at = Vector::from_array(prison_plan().faces[face].at) + Vector::new(place[0], place[1], 0.);
            w.tell_row(tick, "chain", at, actor, face as u32);
            let loosest = [face.checked_sub(1), (face < 7).then_some(face + 1)].into_iter().flatten().filter(|f| w.faces[*f] >= SPARK_RIPE).max_by_key(|f| w.faces[*f]);
            for (n, worth) in SPARK_CRACKS.into_iter().enumerate() {
                for (side, edge) in [(face.checked_sub(n + 1), 0.6), (Some(face + n + 1).filter(|f| *f < 8), -0.6)] {
                    let Some(side) = side else { continue };
                    let falls = loosest == Some(side);
                    let worth = if falls { FACE_POINTS } else { worth };
                    let up = w.random(80) as f32 / 100. - 0.4;
                    w.tricks.later.push(Later { at: tick + span(SPARK_RUNS * (n + 1) as f64), face: side, place: [edge, up], worth, falls, by: actor, kind: "sparked", row: n as u32 + 1 });
                }
            }
        }
    }
    /// The blow just struck fell on the bell's ring. Too late, too early, or nobody was called: nothing is lost and nothing said.
    fn bell_answered(&mut self, actor: i32, place: [f32; 2]) -> Result<()> {
        if !(place[0].abs() <= 1. && place[1].abs() <= 1.2) {
            return Err("invalid_place".into());
        }
        let tick = self.tick;
        let w = &mut self.jail.work;
        let (Some(called), Some(struck), Some((face, _, row))) = (w.tricks.calls.get(&actor).copied(), w.struck.get(&actor).copied(), w.rows.get(&actor).copied()) else { return Ok(()) };
        if struck <= called || tick > struck + span(RING_TOLD) {
            return Ok(());
        }
        w.tricks.calls.remove(&actor);
        if (called + span(RING_ANSWERED[0])..=called + span(RING_ANSWERED[1])).contains(&struck) {
            w.tricks.later.push(Later { at: struck + span(BELL_AFTER), face, place, worth: FACE_POINTS, falls: true, by: actor, kind: "golden", row });
        }
        Ok(())
    }
    /// The scale is whole: a star leaves the end of it hanging there for a friend.
    fn charms_charged(&mut self, actor: i32, charms: Charms, face: usize, at: [f32; 2]) {
        let tick = self.tick;
        let t = &mut self.jail.work.tricks;
        t.forgiven.remove(&actor);
        if charms.has(CHARM_STAR) && !t.carried.contains(&actor) {
            t.glimmer = Some(Glimmer { face, at, until: tick + span(GLIMMER_LASTS), by: actor });
        }
    }
    /// The wall came down under this one's pick.
    fn charms_collapsed(&mut self, actor: i32) {
        let (tick, charms) = (self.tick, self.charms_of(actor));
        let t = &mut self.jail.work.tricks;
        t.row_ends(actor);
        t.twins.remove(&actor);
        // Never longer by another collapse: it has to end before there is a next one.
        if charms.has(CHARM_ICICLE) && tick >= t.brittle {
            t.brittle = tick + span(BRITTLE_LASTS);
            self.jail.work.tell(tick, "brittle", Vector::new(0., 1.5, 6.4), actor);
        }
    }
    fn brittle(&self) -> bool {
        self.tick < self.jail.work.tricks.brittle
    }

    /// Coal off this one's pick flies into the cart, wherever it stands; false: it falls as any other.
    fn magnet_takes(&mut self, face: usize, depth: u8, by: i32) -> bool {
        let (w, holds) = (&self.jail.work, self.cart_holds());
        if w.cart.up() || w.cart.load.len() + w.tricks.flying.len() >= holds || !self.charms_of(by).has(CHARM_MAGNET) {
            return false;
        }
        let tick = self.tick;
        let w = &mut self.jail.work;
        w.tricks.flying.push((tick + span(MAGNET_FLIES), face, depth, by));
        w.tell_row(tick, "flies", Vector::from_array(prison_plan().faces[face].at), by, depth as u32);
        self.revision += 1;
        true
    }

    /// Where a new find hides: with a fox about not at the place just dug but somewhere along the wall, to be looked for.
    fn fox_hides(&mut self, face: usize) -> usize {
        if self.wearers(CHARM_FOX).is_empty() {
            return face;
        }
        self.somewhere_else(face).unwrap_or(face)
    }
    /// A place two to four further on, with nothing in it and not so cracked yet that one would see it.
    fn somewhere_else(&mut self, face: usize) -> Option<usize> {
        let free: Vec<usize> = (0..8usize).filter(|f| (2..=4).contains(&f.abs_diff(face)) && self.jail.finds.hearts[*f].is_none() && self.jail.work.tricks.nest != Some(*f) && self.jail.work.faces[*f] < GLEAMS).collect();
        if free.is_empty() { None } else { Some(free[self.jail.work.random(free.len())]) }
    }
    fn fox_step(&mut self) {
        let tick = self.tick;
        if self.jail.work.tricks.nest.is_some() || tick < self.jail.work.tricks.nest_due || self.jail.finds.hearts.iter().any(|h| h.is_some()) {
            return;
        }
        // Only for one who digs.
        let rows = &self.jail.work.rows;
        let Some(near) = self.wearers(CHARM_FOX).iter().filter_map(|who| rows.get(who)).find(|r| tick <= r.1 + span(8.)).map(|r| r.0) else { return };
        if self.jail.work.tricks.nest_due == 0 {
            // Just tied on.
            self.jail.work.tricks.nest_due = tick + span(NEST_FIRST);
            return;
        }
        self.jail.work.tricks.nest = self.somewhere_else(near);
        self.revision += 1;
    }
    /// A piece is down: was it the one the fox meant?
    fn nest_opens(&mut self, face: usize, by: i32) {
        if self.jail.work.tricks.nest != Some(face) {
            return;
        }
        let (tick, depth) = (self.tick, self.jail.finds.walls[face]);
        let w = &mut self.jail.work;
        w.tricks.nest = None;
        w.tricks.nest_due = tick + span(NEST_EVERY[0] + (NEST_EVERY[1] - NEST_EVERY[0]) * w.random(100) as f64 / 99.);
        for n in 0..NEST_LUMPS {
            w.slides.coming.push((tick + span(PIECE_FALLS + 0.15 * (n + 1) as f64), face, depth, by));
        }
        w.tell_row(tick, "nest", Vector::from_array(prison_plan().faces[face].at), by, depth as u32);
    }
    /// For whoever digs, now and then, the Mouse King throws his spoon.
    fn tail_step(&mut self) {
        let tick = self.tick;
        for who in self.wearers(CHARM_TAIL) {
            let w = &mut self.jail.work;
            let wait = tick + span(TAIL_EVERY[0] + (TAIL_EVERY[1] - TAIL_EVERY[0]) * w.random(100) as f64 / 99.);
            let due = *w.tricks.spoons.entry(who).or_insert(wait);
            let Some((face, _, _)) = w.rows.get(&who).copied().filter(|r| tick <= r.1 + span(6.)) else { continue };
            if tick < due {
                continue;
            }
            w.tricks.spoons.insert(who, wait);
            let side = if face < 7 { face + 1 } else { face - 1 };
            w.tell_row(tick, "flung", Vector::from_array(prison_plan().faces[side].at), who, side as u32);
            w.tricks.later.push(Later { at: tick + span(TAIL_FLIES), face: side, place: [0., 0.2], worth: FACE_POINTS, falls: true, by: who, kind: "spooned", row: 0 });
            self.revision += 1;
        }
    }

    fn charms_step(&mut self) {
        let tick = self.tick;
        while let Some(i) = self.jail.work.tricks.later.iter().position(|l| tick >= l.at) {
            let l = self.jail.work.tricks.later.remove(i);
            self.later_lands(l);
        }
        while let Some(i) = self.jail.work.tricks.flying.iter().position(|f| tick >= f.0) {
            let (_, face, depth, by) = self.jail.work.tricks.flying.remove(i);
            let holds = self.cart_holds();
            let w = &mut self.jail.work;
            if !w.cart.up() && w.cart.load.len() < holds {
                self.cart_takes(depth, by);
            } else if w.slides.heaps[face].len() < HEAP_MOST {
                // Full or gone while it was in the air: it waits at the wall.
                w.slides.heaps[face].push(depth);
                self.revision += 1;
            }
        }
        if self.jail.work.tricks.glimmer.is_some_and(|g| tick >= g.until) {
            self.jail.work.tricks.glimmer = None;
            self.revision += 1;
        }
        if tick.is_multiple_of(25) {
            self.fox_step();
            self.tail_step();
        }
    }
    fn later_lands(&mut self, l: Later) {
        let tick = self.tick;
        // The block for two stands before that place meanwhile (prison_wedge.rs): only a wedge goes into it.
        if self.jail.work.event.what == Happening::Block(l.face) {
            return;
        }
        let worth = l.worth * if self.brittle() && l.kind == "echo" { 2 } else { 1 };
        let at = Vector::from_array(prison_plan().faces[l.face].at);
        let w = &mut self.jail.work;
        let was = w.faces[l.face];
        let most = if l.falls { u8::MAX } else { (FACE_POINTS - 1).max(was) };
        w.faces[l.face] = was.saturating_add(worth).min(most);
        #[cfg(test)]
        {
            w.tricks.points[1] += (w.faces[l.face].min(FACE_POINTS) - was) as u64;
        }
        if w.cuts[l.face].len() < CUTS_MOST {
            w.cuts[l.face].push([(l.place[0] * 100.).round() as i16, (l.place[1] * 100.).round() as i16]);
        }
        w.tell_row(tick, l.kind, at + Vector::new(l.place[0], l.place[1], 0.), l.by, l.row);
        self.revision += 1;
        if l.falls {
            self.work_dug(l.face, at, l.by);
        }
    }

    fn charms_put(&self, block: &mut Value) {
        let (f, t) = (&self.jail.finds, &self.jail.work.tricks);
        let mut worn = serde_json::Map::new();
        let mut hooks = serde_json::Map::new();
        if !f.charms.is_empty() {
            for who in self.jail.inside.keys() {
                let Some(c) = self.players.get(who).and_then(|p| f.charms.get(&kick_key(&p.name))) else { continue };
                if !c.has.is_empty() {
                    worn.insert(who.to_string(), json!(c.has));
                }
                if !c.offer.is_empty() {
                    hooks.insert(who.to_string(), json!(c.offer));
                }
            }
        }
        block["charms"] = worn.into();
        block["hooks"] = hooks.into();
        block["brittle"] = json!(t.brittle);
        block["glimmer"] = t.glimmer.map_or(Value::Null, |g| json!([g.face, g.at[0], g.at[1], g.until, g.by]));
        // Where something hides, only while a fox is there to smell it.
        let nose: Vec<usize> = if self.wearers(CHARM_FOX).is_empty() { Vec::new() } else { (0..8).filter(|i| f.hearts[*i].is_some() || t.nest == Some(*i)).collect() };
        block["nose"] = json!(nose);
    }
    fn charms_saved(&self) -> BTreeMap<String, SavedCharms> {
        self.jail.finds.charms.clone()
    }
    fn charms_restore(&mut self, saved: BTreeMap<String, SavedCharms>) {
        let known = |list: Vec<u8>| {
            let mut kept: Vec<u8> = Vec::new();
            for c in list {
                if c < CHARMS && !kept.contains(&c) && kept.len() < HOOKS {
                    kept.push(c);
                }
            }
            kept
        };
        self.jail.finds.charms = saved.into_iter().take(PICK_NAMES).map(|(who, c)| (who, SavedCharms { has: known(c.has), offer: known(c.offer) })).collect();
    }
}
