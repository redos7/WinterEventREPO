/// What the wall hides besides coal, the shelf it is kept on, and how deep the mine has gone.
///
/// Sixteen old things and the Mouse King's six lost crowns, each once. The shelf is everybody's and stays from one evening to
/// the next (in the ledger's side file); how deep the wall is stays for the evening. None of it is worth anything.
const THINGS: u8 = 16;
const WONDERS: u8 = 22;
/// In what the clients are told of the lumps a number from here on is a find, below it the depth the lump is from.
const WONDER: u8 = 10;
const FIND_SIZE: f32 = 0.13;
const CROWN_SIZE: f32 = 0.15;
/// From this many points on the light of it comes through the cracks.
const GLEAMS: u8 = 8;
/// The first piece begun so long after somebody came into an empty mine hides one; the next ones, so long after that.
const FIND_FIRST: f64 = 9.;
const FIND_EVERY: [f64; 2] = [45., 100.];
/// Left lying for so long it is put on the shelf by itself.
const FIND_KEPT: f64 = 60.;
const FIND_HOVERS: f64 = 2.;
const DEPTHS: u8 = 4;

/// Kept in the ledger's side file (score_ledger.rs), which an older world reads without it.
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedMine {
    /// Which find, and who dug it out.
    #[serde(default)]
    pub shelf: Vec<(u8, String)>,
    #[serde(default)]
    pub crowned: bool,
    #[serde(default)]
    pub steps: u32,
    #[serde(default)]
    pub walls: Vec<u8>,
    #[serde(default)]
    pub rounds: u32,
    /// Blocks brought down this evening, by name.
    #[serde(default)]
    pub blocks: BTreeMap<String, u32>,
    /// What is drawn on the slate (prison_chalk.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub slate: Option<SavedSlate>,
    /// The big things the pieces for two hid, and who brought them down; whether the star is lit (prison_wedge.rs).
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub big: Vec<(u8, Vec<String>)>,
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub star: bool,
    /// Which way out it was last (0: none yet, else one more than its number): the next evening it is another.
    #[serde(default)]
    pub way: u8,
    /// The charms on each one's pick, by name (prison_charms.rs).
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub charms: BTreeMap<String, SavedCharms>,
    /// What else one and all have grown (prison_growth.rs).
    #[serde(default, skip_serializing_if = "SavedGrowth::is_new")]
    pub growth: SavedGrowth,
}
#[derive(Default)]
struct Finds {
    shelf: BTreeMap<u8, String>,
    /// All six crowns have been brought together once.
    crowned: bool,
    /// What the piece now standing at each place hides.
    hearts: [Option<u8>; 8],
    due: u64,
    /// Finds on their way to the shelf: by lump, which one, whose, since when.
    out: BTreeMap<usize, (u8, String, u64)>,
    /// Where each of them stops in the air before it goes down.
    hover: BTreeMap<usize, Vector>,
    /// How many steps the mine has gone down this evening, the hopper's loads since the last, and what wall each place shows.
    steps: u32,
    loads: u8,
    walls: [u8; 8],
    /// How often the heart has been opened this evening, and from when until when it stands open now.
    rounds: u32,
    opened: Option<(u64, u64)>,
    blocks: BTreeMap<String, u32>,
    charms: BTreeMap<String, SavedCharms>,
    growth: SavedGrowth,
    big: BTreeMap<u8, Vec<String>>,
    star: bool,
    edits: u64,
}

impl Room {
    /// A new piece begins at a place: now and then with something in it.
    fn heart_next(&mut self, face: usize) {
        let tick = self.tick;
        let known: Vec<u8> = self.jail.finds.out.values().map(|o| o.0).chain(self.jail.finds.hearts.iter().flatten().copied())
            .chain(self.jail.work.falling.iter().filter_map(|f| if let Dug::Find(k) = f.what { Some(k) } else { None })).collect();
        let f = &mut self.jail.finds;
        f.hearts[face] = None;
        if tick < f.due {
            return;
        }
        let left: Vec<u8> = (0..WONDERS).filter(|k| !f.shelf.contains_key(k) && !known.contains(k)).collect();
        if left.is_empty() {
            return;
        }
        let w = &mut self.jail.work;
        let k = left[w.random(left.len())];
        let there = self.fox_hides(face);
        let w = &mut self.jail.work;
        let wait = FIND_EVERY[0] + (FIND_EVERY[1] - FIND_EVERY[0]) * w.random(100) as f64 / 99.;
        let f = &mut self.jail.finds;
        f.hearts[there] = Some(k);
        f.due = tick + span(wait);
    }
    fn find_size(kind: u8) -> f32 {
        if kind >= THINGS { CROWN_SIZE } else { FIND_SIZE }
    }
    /// Out of the wall it comes slowly, as if it weighed nothing: there is time to see what it is.
    fn find_floats(&mut self, lump: usize, floats: bool) {
        let body = self.snow_body(lump);
        self.physics.bodies[body].set_gravity_scale(if floats { 0. } else { 1. }, true);
    }
    /// It stops before the shoulder of whoever dug it out, an arm's length from the eyes, and only then goes down to their feet.
    fn find_hovers(&mut self, lump: usize, at: Vector, since: u64) {
        let (tick, body) = (self.tick, self.snow_body(lump));
        if tick > since + span(FIND_HOVERS) {
            return;
        }
        if tick == since + span(FIND_HOVERS) {
            self.find_floats(lump, false);
            self.physics.bodies[body].set_linvel(Vector::new(-0.35, 1.7, -2.3), true);
            return;
        }
        let to = self.jail.finds.hover.get(&lump).copied().unwrap_or(at);
        let way = (to - at) * 4.5;
        let v = if way.length() > 1.7 { way.normalize() * 1.7 } else { way };
        self.physics.bodies[body].set_linvel(v, true);
    }
    /// Whoever holds it by the shelf, or let it fall there, puts it on its place.
    fn find_kept(&mut self, lump: usize, at: Vector, lost: bool) -> bool {
        let tick = self.tick;
        let Some((kind, who, since)) = self.jail.finds.out.get(&lump).cloned() else { return false };
        let shelf = prison_plan().shelf;
        let there = at.x < shelf[0] + 0.85 && (at.z - shelf[2]).abs() < 1.15 && at.y < 2.6;
        let held = self.prop_holders(self.snow.lumps[lump].prop).next();
        if held.is_some() {
            self.find_floats(lump, false);
            self.jail.finds.hover.remove(&lump);
            self.jail.finds.out.get_mut(&lump).unwrap().2 = tick;
        } else if self.jail.finds.hover.contains_key(&lump) {
            self.find_hovers(lump, at, since);
        }
        if !(there || lost || held.is_none() && tick >= since + span(FIND_KEPT)) {
            return false;
        }
        self.jail.finds.out.remove(&lump);
        self.jail.finds.hover.remove(&lump);
        self.coal_home(lump);
        self.shelve(kind, who, held.unwrap_or(0));
        true
    }
    fn shelve(&mut self, kind: u8, who: String, by: i32) {
        let tick = self.tick;
        let f = &mut self.jail.finds;
        f.shelf.insert(kind, who);
        f.edits += 1;
        let all = (THINGS..WONDERS).all(|k| f.shelf.contains_key(&k)) && !f.crowned;
        f.crowned |= all;
        let w = &mut self.jail.work;
        w.worked = tick;
        let shelf = Vector::from_array(prison_plan().shelf) + Vector::Y * 1.4;
        w.tell_row(tick, "shelf", shelf, by, kind as u32);
        if all {
            // Two hundred years he has waited for this. The Nutcracker salutes, once.
            w.tell(tick, "crowned", shelf, by);
            w.mouse_do(tick, Mouse::Talk, MOUSE_LINES + CROWNS_HOME, 6.);
            w.guard_job(tick, Guard::Salute, 0, None);
            w.noise(tick);
        } else if kind >= THINGS {
            w.mouse_do(tick, Mouse::Talk, MOUSE_LINES + (kind - THINGS) as i32, 5.);
        }
        self.revision += 1;
    }
    /// The hopper has opened once more: with few people inside every load, with many every second or third, takes the wall down.
    fn mine_deeper(&mut self) {
        let need = 1 + (self.jail.inside.len() / 5).min(2) as u8;
        self.jail.finds.loads = self.jail.finds.loads.saturating_add(1);
        if self.jail.finds.loads < need {
            return;
        }
        // Ripe, or open just now: the next cart counts for the next round.
        if self.heart_ripe() || self.jail.finds.opened.is_some() {
            return;
        }
        let tick = self.tick;
        self.jail.finds.loads = 0;
        self.jail.finds.steps += 1;
        self.jail.finds.edits += 1;
        let steps = self.jail.finds.steps;
        if steps >= HEART_STEPS {
            self.heart_ripens();
            return;
        }
        self.jail.work.rows.clear();
        if steps == HEART_STEPS - 1 {
            // Before the heart it is gold from end to end.
            self.jail.finds.walls = [DEPTHS - 1; 8];
            self.walls_fresh();
        } else if self.jail.finds.rounds == 0 {
            self.jail.finds.walls = [steps as u8; 8];
            self.walls_fresh();
        } else {
            self.walls_mix();
        }
        self.jail.work.tell_row(tick, "deeper", Vector::new(0., 1.5, 6.4), 0, steps);
    }
    pub(crate) fn mine_saved(&self) -> SavedMine {
        let f = &self.jail.finds;
        let mut shelf: BTreeMap<u8, String> = f.shelf.clone();
        // What is still being carried is not lost with the server.
        for (kind, who, _) in f.out.values() {
            shelf.entry(*kind).or_insert_with(|| who.clone());
        }
        SavedMine { shelf: shelf.into_iter().collect(), crowned: f.crowned, steps: f.steps, walls: if f.walls == [0; 8] { Vec::new() } else { f.walls.to_vec() }, rounds: f.rounds, blocks: f.blocks.clone(), charms: self.charms_saved(), growth: f.growth.clone(), slate: self.jail.slate.saved(), big: f.big.iter().map(|(k, who)| (*k, who.clone())).collect(), star: f.star, way: Way::told(self.jail.way().or(self.jail.escape.ways.last)) }
    }
    pub(crate) fn mine_restore(&mut self, saved: Option<SavedMine>) {
        let Some(s) = saved else { return };
        self.jail.escape.ways.last = Way::of(s.way);
        let f = &mut self.jail.finds;
        f.shelf = s.shelf.into_iter().filter(|(k, _)| *k < WONDERS).map(|(k, who)| (k, who.chars().take(64).collect())).collect();
        f.crowned = s.crowned;
        f.steps = s.steps.min(HEART_STEPS);
        f.rounds = s.rounds;
        f.big = s.big.into_iter().filter(|(k, _)| *k < BIGS).map(|(k, who)| (k, who.into_iter().take(4).map(|n| n.chars().take(64).collect()).collect())).collect();
        f.star = s.star;
        f.blocks = s.blocks.into_iter().take(PICK_NAMES).collect();
        for (i, wall) in s.walls.into_iter().take(8).enumerate() {
            f.walls[i] = wall.min(DEPTHS - 1);
        }
        self.charms_restore(s.charms);
        self.growth_restore(s.growth);
        if let Some(slate) = s.slate {
            self.jail.slate.restore(slate);
        }
    }
    pub(crate) fn mine_edits(&self) -> u64 {
        self.jail.finds.edits + self.jail.slate.edits
    }
    fn finds_put(&self, block: &mut Value) {
        let (f, w) = (&self.jail.finds, &self.jail.work);
        block["walls"] = json!(f.walls);
        block["steps"] = json!(f.steps);
        block["hearts"] = (0..8).map(|i| f.hearts[i].filter(|_| w.faces[i] >= GLEAMS).map_or(-1, |k| k as i32)).collect();
        block["shelf_of"] = json!(f.shelf);
        let kinds: BTreeMap<String, u8> = w.of.iter().map(|(l, d)| (l.to_string(), d.0)).chain(f.out.iter().map(|(l, o)| (l.to_string(), WONDER + o.0))).collect();
        block["kinds"] = json!(kinds);
    }
}
