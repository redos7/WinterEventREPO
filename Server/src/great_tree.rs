// The great tree of the estate, outdoors: what its garlands do, who hung what on it, and the moment it is lit together.
// Everybody works the light out from the numbers told here and the room's tick (Mod/GreatTreeLook.cs, GreatTree.cginc): one
// change of pattern is one small line on the wire, whatever the bulbs do afterwards.

const TREE_PATTERNS: u8 = 13;
const TREE_PAINTS: u8 = 7;
/// The last of them: every pattern in the family of colours it was painted for. The evening's own patterns always come so; the other six are the host's to choose.
const TREE_OWN: u8 = 6;
/// Pace and brightness are steps of the host's desk, the middle one as it is meant.
const TREE_PACES: [f32; 5] = [0.5, 0.75, 1., 1.3, 1.6];
const TREE_LEVELS: [f32; 5] = [0.35, 0.6, 1., 1.2, 1.4];
/// How long one pattern melts into the next.
const TREE_MELT: f64 = 5.;
/// Each pattern is a phrase of so many of its own seconds (GreatTree.cginc has the same row): it gathers, rises to the star and grows quiet.
const TREE_PHRASE: [f64; TREE_PATTERNS as usize] = [12., 12., 10.4, 12., 11., 12., 12., 11., 8.4, 12., 11., 12., 14.];
/// The programme stays with one for some 36 seconds, in whole phrases: the next begins to come where this one has just grown quiet.
fn tree_stay(pattern: u8, pace: u8) -> f64 {
    let phrase = TREE_PHRASE[pattern as usize];
    ((36. / phrase).round() * phrase - 1.) / TREE_PACES[pace as usize] as f64
}
/// The programme «Evening», (pattern, colours): colour is always on. The first of them is what a guest sees who comes to a tree nobody has touched.
const TREE_CALM: [(u8, u8); 8] = [(3, TREE_OWN), (6, TREE_OWN), (4, TREE_OWN), (9, TREE_OWN), (2, TREE_OWN), (12, TREE_OWN), (7, TREE_OWN), (1, TREE_OWN)];
/// For ten minutes after it has been lit together its strongest pieces only.
const TREE_GAY: [(u8, u8); 8] = [(3, TREE_OWN), (4, TREE_OWN), (6, TREE_OWN), (9, TREE_OWN), (7, TREE_OWN), (12, TREE_OWN), (2, TREE_OWN), (10, TREE_OWN)];
const TREE_GAY_FOR: f64 = 10. * 60.;
/// If the host never lights it, it lights itself, quietly, so long after the first guest has come.
const TREE_BY_ITSELF: f64 = 20. * 60.;

/// The moment. Hush: the yard grows dark. Lever: it waits for hands. Count: ten to one. Climb: the finale, forty-seven seconds.
const LIT: u8 = 0;
const HUSH: u8 = 1;
const LEVER: u8 = 2;
const COUNT: u8 = 3;
const CLIMB: u8 = 4;
const HUSH_FOR: f64 = 6.;
const COUNT_FOR: f64 = 10.;
/// (The finale: Mod/GreatTreeFinale.cs, TreeFinale.Whole.)
const CLIMB_FOR: f64 = 47.;
/// One pair of hands needs so long; everybody who helps makes it lighter. If nobody comes it goes over by its own weight.
const LEVER_ALONE: f64 = 5.;
const LEVER_WAITS: f64 = 45.;

/// Places on the boughs (GreatTreeForm.Seats): never renumbered, the evenings are kept by them.
const ORNAMENT_SEATS: u16 = 400;
/// So many hang at once: a full tree still has places free, or nobody could hang anything on it.
const ORNAMENT_MOST: usize = 380;
const ORNAMENT_KINDS: u8 = 7;
/// Where it stands, how big it is and what of it is solid: one file for the world and the mod (Authoring/GreatTree/solid.py writes it).
#[derive(Deserialize)]
struct TreePlan { at: [f32; 3], stage: f32, wide: f32, radius: f32, crank: [f32; 2], hoist: f32, colliders: Vec<BoxDef>, moved: Vec<(String, f32, f32, f32, f32, f32)>, gone: Vec<(String, f32, f32)>, cut: Vec<TreeCut>, presents: Vec<[f32; 9]> }
/// What goes of a piece of the grounds' snow, and the pieces that stay of it along the rim (Authoring/GreatTree/square.py).
#[derive(Deserialize)]
struct TreeCut { part: String, gone: Vec<usize>, vertices: Vec<[f32; 3]>, triangles: Vec<[u32; 3]> }
static TREE_PLAN: std::sync::LazyLock<Result<TreePlan>> = std::sync::LazyLock::new(|| serde_json::from_slice(include_bytes!("../data/great_tree.json")).map_err(|e| e.to_string()));
/// (Map::lay_great_tree refuses to start with a plan that cannot be read.)
fn tree_plan() -> &'static TreePlan { TREE_PLAN.as_ref().unwrap_or_else(|e| panic!("great_tree.json: {e}")) }
/// The middle of its foot, on its stage; and how far from its trunk one still reaches a bough or a basket.
fn great_tree_at() -> [f32; 3] { let p = tree_plan(); [p.at[0], p.at[1] + p.stage, p.at[2]] }
fn great_tree_reach() -> f32 { tree_plan().radius + 1.9 }
/// So many of the baskets' ornaments one guest carries, no more: the rest is for the others.
const ORNAMENT_CARRY: usize = 3;

/// The basket on a rope, on the tree's western side: metres of its floor over the stage, down on its boards and up under the star.
const HOIST_LOW: f32 = 0.02;
const HOIST_TOP: f32 = 12.4;
/// The middle of whoever stands in it over its floor: so high that the eyes look well over the rim (GreatTreeHoist.Rides has the same).
const HOIST_EYES: f32 = 1.12;
/// Metres a second: by one's own hands over the counterweight, by a friend at the crank, by both; and down by itself.
const HOIST_OWN: f32 = 0.5;
const HOIST_CRANK: f32 = 0.9;
const HOIST_SINK: f32 = 0.7;
/// Left hanging so long with nobody winding it comes down, so that it is there for the next.
const BASKET_WAITS: f64 = 60.;
/// How near one stands to the crank (Mod/GreatTreeHoist.cs).
const CRANK_REACH: f32 = 1.9;

/// It hangs clear of the boughs, so it comes closer to the trunk the higher it is. (GreatTreeForm.Envelope says how far those stand out.)
fn hoist_out(h: f32) -> f32 {
    let reach = |y: f32| tree_plan().wide * (1. - (y - 1.8) / 14.2).clamp(0., 1.).powf(1.06) + 0.05;
    // It stands on the edge of the stage and swings out over the steps as it rises.
    let k = (h / 1.5).clamp(0., 1.);
    let k = k * k * (3. - 2. * k);
    (tree_plan().radius - 0.17) * (1. - k) + (reach(h).max(reach(h + 0.9)) + 0.72) * k
}

/// So far away from the trunk on the basket's side, and so far to the left of that way: as metres east and north.
fn hoist_way(out: f32, left: f32) -> [f32; 2] { let (s, c) = tree_plan().hoist.to_radians().sin_cos(); [out * c - left * s, out * s + left * c] }

#[derive(Clone, Debug)]
struct Hoist {
    height: f32,
    /// What each of those who wind wants: 1 up, -1 down.
    hands: BTreeMap<i32, i8>,
    /// Its pace now, and since when and from where it has it: that is all the wire is told.
    pace: f32,
    from: f32,
    since: u64,
    wound: u64,
    leave: bool,
    /// Who was in it a tick ago.
    rider: i32,
}
impl Default for Hoist { fn default() -> Self { Hoist { height: HOIST_LOW, hands: BTreeMap::new(), pace: 0., from: HOIST_LOW, since: 0, wound: 0, leave: false, rider: 0 } } }
impl Hoist {
    /// Where the middle of whoever stands in it is, in the estate's metres.
    fn seat(&self) -> [f32; 3] { let (at, way) = (great_tree_at(), hoist_way(hoist_out(self.height), 0.)); [at[0] + way[0], at[1] + self.height + HOIST_EYES, at[2] + way[1]] }
    fn down(&self) -> bool { self.height <= HOIST_LOW + 0.02 }
}

#[derive(Clone, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum TreeAct {
    /// The host's desk.
    Pattern { n: u8 },
    Paint { n: u8 },
    Pace { n: u8 },
    Bright { n: u8 },
    Programme { on: bool },
    /// The moment begins; `off` calls it back while the lever still waits.
    Light,
    Off,
    /// By itself at midnight in Moscow (new_year.rs), or by hand only.
    NewYear { on: bool },
    /// One ornament down, or all of them.
    Clear { #[serde(default)] seat: Option<u16> },
    /// Anybody, out of a basket: what (1 to 7) and which of its kind.
    Basket { what: u8, v: u8 },
    /// Into the basket on the rope, and out of it: up there that means down first.
    Board,
    Alight,
    /// Winding: up 1, down -1, hands off 0; in the basket by the counterweight, or at the crank for a friend.
    Wind { way: i8 },
    /// Anybody's hands on the great lever, and off it.
    Push { on: bool },
}

/// One on the tree: `what` 0 a guest's own bauble (`v` its form, painting, colour), else one of the baskets'.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct Ornament { seat: u16, what: u8, v: u8, name: String }

#[derive(Clone, Debug)]
struct GreatTree {
    was: (u8, u8),
    is: (u8, u8),
    /// Since when each of them goes: its own seconds are counted from there.
    since: [u64; 2],
    /// When the newer one began to come.
    turned: u64,
    pace: u8,
    bright: u8,
    programme: bool,
    /// The programme's place, and when this evening of the tree began.
    place: usize,
    began: u64,
    /// When the first guest of the evening was there.
    met: u64,
    phase: u8,
    phase_at: u64,
    pushers: std::collections::BTreeSet<i32>,
    pushed: f64,
    /// It has been lit together this evening.
    done: bool,
    hung: Vec<Ornament>,
    hoist: Hoist,
}
impl Default for GreatTree {
    fn default() -> Self {
        GreatTree { was: TREE_CALM[0], is: TREE_CALM[0], since: [0; 2], turned: 0, pace: 2, bright: 2, programme: true, place: 0, began: 0, met: 0, phase: LIT, phase_at: 0, pushers: Default::default(), pushed: 0., done: false, hung: Vec::new(), hoist: Hoist::default() }
    }
}
/// The side file's part (engine.rs, EstateFile). An older world passes over it.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct SavedTree {
    #[serde(default)] pattern: u8,
    #[serde(default)] paint: u8,
    #[serde(default)] pace: u8,
    #[serde(default)] bright: u8,
    /// (Off is what is kept: a file without it means the programme runs.)
    #[serde(default, skip_serializing_if = "std::ops::Not::not")] by_hand: bool,
    /// (Likewise: a file without it means New Year comes by itself.)
    #[serde(default, skip_serializing_if = "std::ops::Not::not")] year_off: bool,
    #[serde(default, skip_serializing_if = "Vec::is_empty")] hung: Vec<Ornament>,
}

impl Map {
    /// Its stage, trunk, rail and large presents, out of the plan the mod draws from. (The map's own file stays as it is.)
    fn lay_great_tree(&mut self) -> Result<()> {
        let plan = TREE_PLAN.as_ref().map_err(String::clone)?;
        // What stood on its square goes to the rim, the mod's picture of it alike (GreatTree.Clear); a bench takes its seats along.
        let near = |c: &[f32; 3], x: f32, z: f32| (c[0] - x).hypot(c[2] - z);
        for (name, x, z, u, v, turn) in &plan.moved {
            let b = self.colliders.iter_mut().find(|b| b.name == *name && near(&b.center, *x, *z) < 0.06).ok_or("great_tree_square")?;
            // Turned round where it stood (degrees as Unity counts them, from north to east), then carried over.
            let (s, c) = turn.to_radians().sin_cos();
            let carried = |p: &mut [f32; 3]| { let (a, b) = (p[0] - x, p[2] - z); (p[0], p[2]) = (u + a * c + b * s, v - a * s + b * c); };
            carried(&mut b.center);
            b.yaw += turn;
            if name == "Grounds Bench" {
                let (hs, hc) = (turn.to_radians() * 0.5).sin_cos();
                for seat in self.seats.iter_mut().filter(|s| near(&s.position, *x, *z) < 0.75) {
                    carried(&mut seat.position);
                    let q = seat.rotation;
                    // (About the upright only: that turn, then the one it had.)
                    seat.rotation = [q[0] * hc + q[2] * hs, q[1] * hc + q[3] * hs, q[2] * hc - q[0] * hs, q[3] * hc - q[1] * hs];
                }
            }
        }
        // Level ground: the drifts on it and the foot of the railway's bank give way, triangle by triangle as in the mod's picture.
        for cut in &plan.cut {
            let m = self.meshes.iter_mut().find(|m| m.name == cut.part).ok_or("great_tree_snow")?;
            let first = m.vertices.len() as u32;
            if cut.gone.last().is_none_or(|k| *k >= m.triangles.len()) || cut.triangles.iter().flatten().any(|k| *k as usize >= cut.vertices.len()) { return Err("great_tree_snow".into()); }
            let gone: std::collections::BTreeSet<usize> = cut.gone.iter().copied().collect();
            let mut k = 0;
            m.triangles.retain(|_| { k += 1; !gone.contains(&(k - 1)) });
            m.vertices.extend(&cut.vertices);
            m.triangles.extend(cut.triangles.iter().map(|t| t.map(|v| v + first)));
        }
        for (name, x, z) in &plan.gone { self.colliders.retain(|b| b.name != *name || near(&b.center, *x, *z) >= 0.06); }
        for b in &plan.colliders {
            let mut b = b.clone();
            for (c, a) in b.center.iter_mut().zip(plan.at) { *c += a; }
            self.colliders.push(b);
        }
        Ok(())
    }
}

impl GreatTree {
    fn turn(&mut self, to: (u8, u8), tick: u64) {
        if to == self.is { return; }
        // Turned again before the last had come: what is seen most of goes on, nothing jumps back.
        if tick.saturating_sub(self.turned) >= crate::ticks(TREE_MELT / 2.) as u64 { (self.was, self.since[0]) = (self.is, self.since[1]); }
        (self.is, self.since[1], self.turned) = (to, tick, tick);
    }
    /// The finale begins. Whatever went before, it plays; and from its end the evening's programme goes on with its strongest pieces.
    /// (A pattern the host has chosen stays his.)
    fn rise(&mut self, tick: u64) {
        let then = if self.programme { TREE_CALM[0] } else { self.is };
        (self.was, self.is, self.since, self.turned, self.began, self.place, self.done) = (then, then, [tick; 2], tick, tick, 0, true);
    }
    fn hang(&mut self, o: Ornament) -> Result<()> {
        if o.seat >= ORNAMENT_SEATS || o.what > ORNAMENT_KINDS { return Err("cannot_use".into()); }
        if self.hung.iter().any(|h| h.seat == o.seat) { return Err("twig_taken".into()); }
        self.hung.push(o);
        Ok(())
    }
    /// A full tree makes room for a guest by his own oldest, else by the oldest of all.
    fn room_for(&mut self, name: &str) {
        if self.hung.len() < ORNAMENT_MOST { return; }
        let k = self.hung.iter().position(|h| h.name == name).unwrap_or(0);
        self.hung.remove(k);
    }
    fn saved(&self) -> SavedTree { SavedTree { pattern: self.is.0, paint: self.is.1, pace: self.pace, bright: self.bright, by_hand: !self.programme, year_off: false, hung: self.hung.clone() } }
    fn load(&mut self, s: SavedTree, tick: u64) {
        let mut taken = std::collections::BTreeSet::new();
        self.is = (s.pattern.min(TREE_PATTERNS - 1), if s.by_hand { s.paint.min(TREE_PAINTS - 1) } else { TREE_OWN });
        (self.was, self.since, self.began) = (self.is, [tick; 2], tick);
        (self.pace, self.bright, self.programme) = (s.pace.min(4), s.bright.min(4), !s.by_hand);
        self.hung = s.hung.into_iter().filter(|h| h.seat < ORNAMENT_SEATS && h.what <= ORNAMENT_KINDS && !h.name.is_empty() && h.name.chars().count() <= 64 && title_clean(&h.name) == h.name && taken.insert(h.seat)).collect();
        let over = self.hung.len().saturating_sub(ORNAMENT_MOST);
        self.hung.drain(..over);
    }
}

impl Room {
    fn tree_act(&mut self, actor: i32, k: TreeAct) -> Result<()> {
        let host = self.players.get(&actor).ok_or("not_joined")?.role.kind == StageRole::Host;
        if !host && !matches!(k, TreeAct::Push { .. } | TreeAct::Basket { .. } | TreeAct::Board | TreeAct::Alight | TreeAct::Wind { .. }) { return Err("host_required".into()); }
        if let TreeAct::Basket { what, v } = k { return self.ornament_take(actor, what, v); }
        match k { TreeAct::Board => return self.hoist_board(actor), TreeAct::Alight => return self.hoist_alight(actor), TreeAct::Wind { way } => return self.hoist_wind(actor, way), _ => {} }
        if matches!(k, TreeAct::Push { on: true }) { self.at_great_tree(actor)?; }
        if let TreeAct::NewYear { on } = k { self.year_switch(on); return Ok(()); }
        if k == TreeAct::Light && self.year_near() || k == TreeAct::Off && self.new_year.leads { return Err("new_year_soon".into()); }
        let tick = self.tick;
        let t = &mut self.great_tree;
        match k {
            // A pattern chosen by hand stays: the programme waits until it is switched on again.
            TreeAct::Pattern { n } if n < TREE_PATTERNS => { let paint = t.is.1; t.turn((n, paint), tick); t.programme = false; }
            TreeAct::Paint { n } if n < TREE_PAINTS => { let pattern = t.is.0; t.turn((pattern, n), tick); t.programme = false; }
            TreeAct::Pace { n } if n < 5 => {
                // Its own seconds go on from where they are, only faster or slower.
                let (old, new) = (TREE_PACES[t.pace as usize] as f64, TREE_PACES[n as usize] as f64);
                for s in &mut t.since { *s = tick - ((tick.saturating_sub(*s)) as f64 * old / new).min(tick as f64) as u64; }
                t.pace = n;
            }
            TreeAct::Bright { n } if n < 5 => t.bright = n,
            TreeAct::Programme { on } => { t.programme = on; if on { t.turned = tick; } }
            TreeAct::Light => {
                if t.phase != LIT { return Err("tree_busy".into()); }
                (t.phase, t.phase_at, t.pushed) = (HUSH, tick, 0.);
                t.pushers.clear();
            }
            TreeAct::Off => {
                if !matches!(t.phase, HUSH | LEVER) { return Err("tree_busy".into()); }
                (t.phase, t.phase_at) = (LIT, tick);
                t.pushers.clear();
            }
            TreeAct::Clear { seat } => t.hung.retain(|h| seat.is_some_and(|s| s != h.seat)),
            // (Letting go is never refused.)
            TreeAct::Push { on: false } => { t.pushers.remove(&actor); }
            TreeAct::Push { on: true } => { if t.phase != LEVER { return Err("cannot_use".into()); } t.pushers.insert(actor); }
            _ => return Err("cannot_use".into()),
        }
        self.revision += 1;
        Ok(())
    }
    // ---- the basket on the rope
    fn hoist_board(&mut self, actor: i32) -> Result<()> {
        if self.activities.hoisted != 0 { return Err("hoist_taken".into()); }
        if !self.great_tree.hoist.down() { return Err("hoist_up".into()); }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.removed || p.seat.is_some() || p.tumble.is_some() || p.wing.is_some() || p.role.flying || p.role.visit.is_some() || self.activities.riding(&actor) || self.is_jailed(actor) { return Err("cannot_board".into()); }
        let target = self.map.point(self.great_tree.hoist.seat());
        let to = self.physics.bodies[p.body].translation() - target;
        if to.x.hypot(to.z) > 2.6 || to.y.abs() > 1.6 { return Err("out_of_reach".into()); }
        self.activities.hoisted = actor;
        (self.great_tree.hoist.leave, self.great_tree.hoist.wound) = (false, self.tick);
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        p.grab = None;
        if p.crouched { reshape(p, &mut self.physics, standing()); (p.crouched, p.crawling) = (false, false); }
        p.deck = None;
        p.motor = Default::default();
        p.jump_buffer = 0.;
        p.warp = p.warp.wrapping_add(1);
        let rb = &mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::KinematicPositionBased, true);
        rb.set_translation(target, true);
        self.revision += 1;
        Ok(())
    }
    fn hoist_alight(&mut self, actor: i32) -> Result<()> {
        if self.activities.hoisted != actor || actor == 0 { return Err("not_in_basket".into()); }
        self.great_tree.hoist.leave = true;
        if self.great_tree.hoist.down() { self.hoist_land(actor)?; }
        self.revision += 1;
        Ok(())
    }
    /// Beside it, where there is room; if the crowd fills every place, one stays in it and it is tried again.
    fn hoist_land(&mut self, actor: i32) -> Result<()> {
        let s = self.great_tree.hoist.seat();
        let p = &self.players[&actor];
        let shape = self.physics.colliders[p.collider].shape();
        let free = [[-1.1, 0.], [-1., 0.8], [-1., -0.8], [1.4, 0.], [1.3, 0.9], [1.3, -0.9], [-0.1, 1.2], [2.1, 0.]].into_iter().map(|[out, left]| { let w = hoist_way(out, left); self.map.point([s[0] + w[0], s[1] - HOIST_EYES + 0.92, s[2] + w[1]]) })
            .find(|at| self.physics.intersect_shape(Pose::from_translation(*at), shape, QueryFilter::default().exclude_collider(p.collider).exclude_sensors()).next().is_none());
        let at = free.ok_or("landing_occupied")?;
        self.activities.hoisted = 0;
        self.great_tree.hoist.leave = false;
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        p.warp = p.warp.wrapping_add(1);
        p.motor = Default::default();
        let rb = &mut self.physics.bodies[p.body];
        rb.set_body_type(RigidBodyType::Dynamic, true);
        rb.set_translation(at, true);
        rb.set_linvel(Vector::ZERO, true);
        Ok(())
    }
    fn at_crank(&self, actor: i32) -> bool {
        self.players.get(&actor).is_some_and(|p| {
            let to = self.physics.bodies[p.body].translation() - self.map.point({ let (at, crank) = (great_tree_at(), tree_plan().crank); [at[0] + crank[0], at[1], at[2] + crank[1]] });
            p.wing.is_none() && p.tumble.is_none() && to.x.hypot(to.z) < CRANK_REACH && to.y.abs() < 2.
        })
    }
    fn hoist_wind(&mut self, actor: i32, way: i8) -> Result<()> {
        // (Letting go is never refused.)
        if way == 0 { self.great_tree.hoist.hands.remove(&actor); self.revision += 1; return Ok(()); }
        if self.activities.hoisted != actor && !self.at_crank(actor) { return Err("out_of_reach".into()); }
        self.great_tree.hoist.hands.insert(actor, way.signum());
        self.revision += 1;
        Ok(())
    }
    fn basket_step(&mut self) {
        let (tick, rider) = (self.tick, self.activities.hoisted);
        let gone: Vec<i32> = self.great_tree.hoist.hands.keys().copied().filter(|a| *a != rider && !self.at_crank(*a)).collect();
        let h = &mut self.great_tree.hoist;
        for a in gone { h.hands.remove(&a); }
        // Whoever has left it, by the step or by a lost connection, winds no longer, though he stands beside the crank now.
        if h.rider != rider { let was = std::mem::replace(&mut h.rider, rider); h.hands.remove(&was); if rider == 0 { h.leave = false; } }
        // The rider's word counts before the crank's: nobody is wound up who wants down.
        let own = h.hands.get(&rider).copied().unwrap_or(0) as f32;
        let crank: f32 = h.hands.iter().filter(|(a, _)| **a != rider).map(|(_, w)| f32::from(*w)).sum::<f32>().clamp(-1., 1.);
        if own != 0. || crank != 0. { h.wound = tick; }
        let idle = tick.saturating_sub(h.wound) as f64 >= crate::ticks(BASKET_WAITS) as f64;
        // (An empty one always comes down, whoever turns the crank: it shall be there for the next.)
        let mut pace = if rider == 0 || h.leave { -HOIST_SINK } else if own < 0. { -HOIST_SINK } else { own * HOIST_OWN + crank * HOIST_CRANK };
        // One forgotten up there sinks by its own weight.
        if pace == 0. && idle { pace = -HOIST_SINK; }
        let next = (h.height + pace / crate::ticks(1.) as f32).clamp(HOIST_LOW, HOIST_TOP);
        if next == h.height { pace = 0.; }
        if pace != h.pace { (h.pace, h.from, h.since) = (pace, h.height, tick); self.revision += 1; }
        h.height = next;
        if h.leave && h.down() && rider != 0 && self.hoist_land(rider).is_ok() { self.revision += 1; }
    }
    /// [height it had, its pace, since when, who is in it, how many wind].
    fn hoist_told(&self) -> Value { let h = &self.great_tree.hoist; json!([(h.from * 1000.).round() / 1000., h.pace, h.since, self.activities.hoisted, h.hands.len()]) }

    // ---- ornaments
    fn at_great_tree(&self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let to = self.physics.bodies[p.body].translation() - self.map.point(great_tree_at());
        if p.wing.is_some() || to.x.hypot(to.z) > great_tree_reach() || !(-1.5..18.).contains(&to.y) { return Err("no_tree".into()); }
        Ok(())
    }
    fn ornament_take(&mut self, actor: i32, what: u8, v: u8) -> Result<()> {
        self.at_great_tree(actor)?;
        let p = &self.players[&actor];
        if p.removed || p.role.flying || p.tumble.is_some() || self.is_jailed(actor) || what == 0 || what > ORNAMENT_KINDS { return Err("cannot_use".into()); }
        let has = self.goods.bags.get(&actor).map_or(0, |b| b.open.iter().filter(|(w, _)| w.kind == ORNAMENT).count() + b.hand.iter().filter(|h| h.ware.kind == ORNAMENT).count());
        if has >= ORNAMENT_CARRY { return Err("basket_enough".into()); }
        let mut ware = Ware::new(good(ORNAMENT.into()).ok_or("invalid_festive")?);
        (ware.phase, ware.v) = (what, v.into());
        self.ornament_give(actor, ware);
        self.revision += 1;
        Ok(())
    }
    /// Into the hand, with something in it already into the bag.
    fn ornament_give(&mut self, actor: i32, ware: Ware) {
        let tick = self.tick;
        let free = p_hand_free(&self.players[&actor]) && self.goods.hand(actor).is_none();
        if free { self.goods_to_hand(actor, ware, tick, 0); } else { self.goods.bags.entry(actor).or_default().put(ware, tick); }
    }
    fn ornament_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, ORNAMENT)?;
        match k {
            GoodsAct::Hang { seat } => self.ornament_hang(actor, *seat),
            GoodsAct::Give { to } => self.goods_pass(actor, *to),
            _ => Err("cannot_use".into()),
        }
    }
    /// What the hand holds, a guest's own bauble or one of the baskets', onto a place.
    fn ornament_hang(&mut self, actor: i32, seat: u16) -> Result<()> {
        self.at_great_tree(actor)?;
        let own = title_clean(&self.players[&actor].name);
        let h = &self.goods.hand(actor).ok_or("not_holding_item")?.ware;
        // A bauble bears the name written on it, whoever hangs it; anything else that of the hand it came from.
        let (what, name) = if h.kind == BAUBLE { (0, h.text.clone()) } else { (h.phase, if own.is_empty() { self.year_kept().to_string() } else { own }) };
        let one = Ornament { seat, what, v: h.v as u8, name };
        // (An ornament that came out of no basket is none.)
        if seat >= ORNAMENT_SEATS || h.kind == ORNAMENT && what == 0 { return Err("cannot_use".into()); }
        if self.great_tree.hung.iter().any(|t| t.seat == seat) { return Err("twig_taken".into()); }
        self.great_tree.room_for(&one.name);
        self.great_tree.hang(one)?;
        let kind = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?.ware.kind;
        self.goods.tell(DID_CUE, kind, actor, i32::from(seat), self.tick, 1.5, CUE_TING | 1 << 4, Vector::ZERO, Vector::ZERO);
        Ok(())
    }
    /// Down again: only one's own.
    fn ornament_down(&mut self, actor: i32, seat: u16) -> Result<()> {
        self.at_great_tree(actor)?;
        let own = title_clean(&self.players[&actor].name);
        let k = self.great_tree.hung.iter().position(|t| t.seat == seat).ok_or("no_item")?;
        if self.great_tree.hung[k].name != own { return Err("not_yours".into()); }
        let t = self.great_tree.hung.remove(k);
        let mut ware = Ware::new(good(if t.what == 0 { BAUBLE } else { ORNAMENT }.into()).ok_or("invalid_festive")?);
        ware.v = t.v.into();
        if t.what == 0 { (ware.phase, ware.text) = (BAUBLE_CHOSEN, t.name); } else { ware.phase = t.what; }
        self.ornament_give(actor, ware);
        Ok(())
    }
    fn ornament_touch(&mut self, actor: i32, seat: u16) -> Result<()> {
        self.at_great_tree(actor)?;
        let what = self.great_tree.hung.iter().find(|t| t.seat == seat).ok_or("no_item")?.what;
        self.goods.tell(DID_CUE, if what == 0 { BAUBLE } else { ORNAMENT }, actor, i32::from(seat), self.tick, 1.5, CUE_TING, Vector::ZERO, Vector::ZERO);
        Ok(())
    }
    fn tree_step(&mut self) {
        self.basket_step();
        self.year_step();
        let (tick, clock) = (self.tick, self.new_year.leads);
        let guests = !self.players.is_empty();
        let here: Vec<i32> = self.great_tree.pushers.iter().copied().filter(|a| self.at_great_tree(*a).is_err()).collect();
        let t = &mut self.great_tree;
        for a in here { t.pushers.remove(&a); }
        if t.began == 0 { t.began = tick.max(1); }
        if t.met == 0 && guests { t.met = tick.max(1); }
        if !t.done && t.phase == LIT && t.met > 0 && tick.saturating_sub(t.met) >= crate::ticks(TREE_BY_ITSELF) as u64 {
            t.done = true;
            self.revision += 1;
            return;
        }
        let age = tick.saturating_sub(t.phase_at) as f64 / crate::ticks(1.) as f64;
        let next = match t.phase {
            // (What the real clock leads goes on when that says so.)
            HUSH | COUNT if clock => None,
            HUSH if age >= HUSH_FOR => Some(LEVER),
            LEVER => {
                let hands = t.pushers.len() as f64;
                // Two do it in two thirds of the time, five in a third: more hands always help, no crowd makes it a jerk.
                if hands > 0. { t.pushed += (1. + (hands - 1.) * 0.5).min(4.) / LEVER_ALONE / crate::ticks(1.) as f64; }
                (t.pushed >= 1. || age >= LEVER_WAITS).then_some(COUNT)
            }
            COUNT if age >= COUNT_FOR => Some(CLIMB),
            CLIMB if age >= CLIMB_FOR => Some(LIT),
            _ => None,
        };
        if let Some(phase) = next {
            (t.phase, t.phase_at) = (phase, tick);
            if phase == COUNT { t.pushed = 1.; t.pushers.clear(); }
            if phase == CLIMB { t.rise(tick); }
            self.revision += 1;
            return;
        }
        if t.programme && t.phase == LIT && tick.saturating_sub(t.turned) >= crate::ticks(tree_stay(t.is.0, t.pace)) as u64 {
            t.place += 1;
            let great = t.done && tick.saturating_sub(t.began) < crate::ticks(TREE_GAY_FOR) as u64;
            let to = if great { TREE_GAY[t.place % TREE_GAY.len()] } else { TREE_CALM[t.place % TREE_CALM.len()] };
            t.turn(to, tick);
            t.turned = tick;
            self.revision += 1;
        }
    }
    /// [was, its colours, since, is, its colours, since, when it began to come, pace, brightness, programme, phase, since, pushed, hands, lit together].
    fn tree_shown(&self) -> Value {
        let t = &self.great_tree;
        json!([t.was.0, t.was.1, t.since[0], t.is.0, t.is.1, t.since[1], t.turned, t.pace, t.bright, t.programme, t.phase, t.phase_at, (t.pushed * 20.).floor() / 20., t.pushers.len(), t.done])
    }
    /// [place, what, which, whose].
    fn ornaments_told(&self) -> Value { self.great_tree.hung.iter().map(|h| json!([h.seat, h.what, h.v, h.name])).collect() }
    pub(crate) fn tree_saved(&self) -> SavedTree {
        let mut s = SavedTree { year_off: !self.new_year.on, ..self.great_tree.saved() };
        // (A test run of New Year has turned the pattern: what was before is kept.)
        if let Some(b) = self.new_year.test.as_ref().and_then(|t| t.tree.as_ref()).filter(|b| b.programme && self.great_tree.programme) { (s.pattern, s.paint) = b.is; }
        s
    }
    /// (None: a save from before the tree, or a new room.)
    pub(crate) fn tree_load(&mut self, s: Option<SavedTree>) { let tick = self.tick; if let Some(s) = s { self.new_year.on = !s.year_off; self.great_tree.load(s, tick); } }
}

#[cfg(test)]
mod great_tree_tests {
    use super::*;
    fn one(seat: u16, name: &str) -> Ornament { Ornament { seat, what: 1, v: 0, name: name.into() } }

    #[test]
    fn a_pattern_melts_and_a_second_turn_does_not_jump_back() {
        let mut t = GreatTree::default();
        let melt = crate::ticks(TREE_MELT) as u64;
        t.turn((7, 0), 10 * melt);
        assert_eq!((t.was.0, t.is.0), (TREE_CALM[0].0, 7));
        // Straight away another: the old one is still what is seen most of.
        t.turn((8, 0), 10 * melt + 1);
        assert_eq!((t.was.0, t.is.0), (TREE_CALM[0].0, 8));
        // After it has come, that one is what goes.
        t.turn((9, 0), 12 * melt);
        assert_eq!((t.was.0, t.is.0), (8, 9));
    }
    #[test]
    fn the_evening_changes_where_a_phrase_ends() {
        for (n, phrase) in TREE_PHRASE.iter().enumerate() {
            for pace in 0..5 {
                let own = tree_stay(n as u8, pace) * TREE_PACES[pace as usize] as f64 + 1.;
                assert!((own / phrase).fract() < 1e-6 || (own / phrase).fract() > 1. - 1e-6, "{n} {pace}: {own}");
                assert!((24.0..=48.).contains(&own), "{n}: {own}");
            }
        }
        for (pattern, paint) in TREE_CALM.iter().chain(&TREE_GAY) { assert!(*pattern < TREE_PATTERNS && *paint < TREE_PAINTS); }
        // Colour is always on: plain gold is the host's choice only.
        assert!(TREE_CALM.iter().chain(&TREE_GAY).all(|(pattern, paint)| *pattern != 0 && *paint != 0));
    }
    #[test]
    fn a_place_is_taken_once_and_a_guests_oldest_makes_room() {
        let mut t = GreatTree::default();
        for s in 0..ORNAMENT_MOST as u16 { t.hang(one(s, if s == 7 || s == 9 { "Anna" } else { "Boris" })).unwrap(); }
        assert_eq!(t.hang(one(3, "Anna")), Err("twig_taken".into()));
        assert_eq!(t.hang(one(ORNAMENT_SEATS, "Anna")), Err("cannot_use".into()));
        t.room_for("Anna");
        assert!(t.hung.iter().all(|h| h.seat != 7) && t.hung.iter().any(|h| h.seat == 9));
        // Somebody new: the oldest of all goes.
        t.hang(one(7, "Anna")).unwrap();
        t.room_for("Clara");
        assert!(t.hung.iter().all(|h| h.seat != 0) && t.hung.len() == ORNAMENT_MOST - 1);
    }
    #[test]
    fn the_evening_is_kept_and_a_damaged_one_does_no_harm() {
        let mut t = GreatTree::default();
        t.turn((9, 5), 5000);
        (t.pace, t.bright, t.programme) = (4, 1, false);
        t.hang(one(12, "Anna")).unwrap();
        let text = serde_json::to_string(&t.saved()).unwrap();
        let mut n = GreatTree::default();
        n.load(serde_json::from_str(&text).unwrap(), 77);
        assert_eq!(n.saved(), t.saved());
        let bad = r#"{"pattern":200,"paint":99,"pace":9,"bright":9,"hung":[{"seat":5,"what":1,"v":0,"name":"A"},{"seat":5,"what":1,"v":0,"name":"B"},{"seat":900,"what":1,"v":0,"name":"C"},{"seat":6,"what":77,"v":0,"name":"D"},{"seat":8,"what":1,"v":0,"name":""}]}"#;
        n.load(serde_json::from_str(bad).unwrap(), 77);
        assert_eq!((n.is.0, n.is.1, n.pace, n.bright), (TREE_PATTERNS - 1, TREE_PAINTS - 1, 4, 4));
        assert_eq!(n.hung.iter().map(|h| h.seat).collect::<Vec<_>>(), vec![5]);
    }
}
