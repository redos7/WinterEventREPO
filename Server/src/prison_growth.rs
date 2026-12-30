/// What else one grows into in the mine: the pick of the mountain's heart, a lamp for the cap, a firecracker for the pocket; and
/// what all have together: the cart that grows with every load, the canary, the slate of the day. (Charms: prison_charms.rs.)
///
/// One's own is kept by name for the evening and goes with the picks at the host's reset; the cart and the canary are
/// everybody's and stay. Nothing here takes time off a sentence, opens a way out or works outside the mine.
const LAMP_CARTS: u32 = 3;
const CRACKER_EVERY: u32 = 4;
const POCKET_MOST: u8 = 2;
const CRACKER_BURNS: f64 = 2.6;
/// From the middle of a place to the crack at its side (the mod's Joint; beside a post it is .27 further), and from how far one gets at it.
const CRACK_BESIDE: f32 = 0.95;
const CRACK_REACH: f32 = 3.0;
const SOOT_LASTS: f64 = 30.;
const SOOT_REACH: f32 = 2.8;
/// Carts tipped by everybody: a bell, greased wheels, a higher rim, a lantern.
const CART_GROWS: [u32; 4] = [4, 8, 14, 22];
const CART_DEEP: usize = 8;
const CANARY_FINDS: usize = 10;

#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedGrown {
    /// Carts pushed to the hoist, collapses since the last firecracker, how many of those are in the pocket.
    #[serde(default)]
    pub carts: u32,
    #[serde(default)]
    pub falls: u32,
    #[serde(default)]
    pub pocket: u8,
    /// Was there when the heart of the mountain opened.
    #[serde(default)]
    pub heart: bool,
}
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedGrowth {
    /// Carts tipped, ever.
    #[serde(default)]
    pub carts: u32,
    #[serde(default)]
    pub people: BTreeMap<String, SavedGrown>,
    /// The best of the evening, who and how much: blocks, glints in a row, kilograms at once.
    #[serde(default)]
    pub day: [(String, u32); 3],
}
impl SavedGrowth {
    fn is_new(&self) -> bool {
        *self == Self::default()
    }
}
fn cart_step(carts: u32) -> u8 {
    // (On a stand "carts=22": as if so many had been tipped.)
    let carts = carts.max(mine_check("carts").unwrap_or(0) as u32);
    CART_GROWS.iter().filter(|n| carts >= **n).count() as u8
}

#[derive(Default)]
struct Things {
    /// Who has pushed the cart since it was last emptied.
    pushers: std::collections::BTreeSet<i32>,
    /// Firecrackers that burn: when they go off, where, whose.
    lit: Vec<(u64, usize, i32)>,
    soot: BTreeMap<i32, u64>,
    /// It is a firecracker that brings the wall down just now.
    cracks: bool,
}

impl Room {
    fn grown(&self, actor: i32) -> SavedGrown {
        self.players.get(&actor).and_then(|p| self.jail.finds.growth.people.get(&kick_key(&p.name))).cloned().unwrap_or_default()
    }
    fn grown_mut(&mut self, actor: i32) -> Option<&mut SavedGrown> {
        let key = kick_key(&self.players.get(&actor)?.name);
        let people = &mut self.jail.finds.growth.people;
        if people.len() >= PICK_NAMES && !people.contains_key(&key) {
            return None;
        }
        self.jail.finds.edits += 1;
        Some(people.entry(key).or_default())
    }
    /// How much the cart takes.
    fn cart_holds(&self) -> usize {
        if cart_step(self.jail.finds.growth.carts) >= 3 { CART_DEEP } else { CART_HOLDS }
    }
    /// The hoist has emptied it: one more for all, and for those who pushed it.
    fn growth_tipped(&mut self) {
        let tick = self.tick;
        let was = cart_step(self.jail.finds.growth.carts);
        self.jail.finds.growth.carts += 1;
        self.jail.finds.edits += 1;
        let now = cart_step(self.jail.finds.growth.carts);
        if now > was {
            self.jail.work.tell_row(tick, "cartgrown", Vector::from_array(prison_plan().hopper.at) + Vector::Y, 0, now as u32);
        }
        for who in std::mem::take(&mut self.jail.work.things.pushers) {
            if !self.is_jailed(who) {
                continue;
            }
            let Some(g) = self.grown_mut(who) else { continue };
            g.carts += 1;
            if g.carts == LAMP_CARTS {
                self.jail.work.tell(tick, "lamp", Vector::from_array(prison_plan().hopper.at) + Vector::Y, who);
            }
        }
    }
    /// A collapse of one's own: every fourth leaves a firecracker in the pocket. `kilos`: for the slate.
    fn growth_fell(&mut self, actor: i32, at: Vector) {
        let tick = self.tick;
        let kilos = 240 + self.jail.work.random(180) as u32;
        self.day_best(2, actor, kilos);
        if self.jail.work.things.cracks {
            return;
        }
        let Some(g) = self.grown_mut(actor) else { return };
        if g.pocket >= POCKET_MOST {
            return;
        }
        g.falls += 1;
        if g.falls >= CRACKER_EVERY {
            g.falls = 0;
            g.pocket += 1;
            self.jail.work.tell(tick, "cracker", at, actor);
        }
    }
    fn day_best(&mut self, which: usize, actor: i32, much: u32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let best = &mut self.jail.finds.growth.day[which];
        if much > best.1 {
            *best = (name.chars().take(64).collect(), much);
        }
    }
    /// Everybody inside when the heart opens has its pick from now on.
    fn growth_heart(&mut self) {
        for who in self.jail.inside.keys().copied().collect::<Vec<_>>() {
            if let Some(g) = self.grown_mut(who) {
                g.heart = true;
            }
        }
    }

    /// Into a crack of that place, and lit.
    fn cracker_lit(&mut self, actor: i32, face: usize) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let eye = self.eye(p) - self.map.point(PRISON_AT);
        let at = Vector::from_array(prison_plan().faces.get(face).ok_or("invalid_face")?.at);
        // The crack is beside the place, and one is offered it from 2.6 m: here a little further, or a step back does nothing.
        let crack = at + Vector::X * if face + 1 < prison_plan().faces.len() { CRACK_BESIDE } else { -CRACK_BESIDE };
        if (crack - eye).length() > CRACK_REACH {
            return Err("out_of_reach".into());
        }
        if self.jail.work.things.lit.iter().any(|l| l.1.abs_diff(face) <= 1) || self.jail.finds.opened.is_some() {
            return Err("too_soon".into());
        }
        // Nor beside the block for two (prison_wedge.rs).
        if matches!(self.jail.work.event.what, Happening::Block(f) if f == face || f == face + 1) {
            return Err("too_soon".into());
        }
        if self.grown(actor).pocket == 0 {
            return Err("empty_pocket".into());
        }
        self.grown_mut(actor).ok_or("empty_pocket")?.pocket -= 1;
        let tick = self.tick;
        let w = &mut self.jail.work;
        w.things.lit.push((tick + span(CRACKER_BURNS), face, actor));
        w.worked = tick;
        w.tell_row(tick, "fuse", at, actor, face as u32);
        self.revision += 1;
        Ok(())
    }
    /// (On a stand "pocket=2": two firecrackers from the start.)
    fn growth_enters(&mut self, who: i32) {
        if let Some(n) = mine_check("pocket") {
            if let Some(g) = self.grown_mut(who) {
                g.pocket = n.min(POCKET_MOST);
            }
        }
    }
    fn growth_step(&mut self) {
        let tick = self.tick;
        while let Some(i) = self.jail.work.things.lit.iter().position(|l| tick >= l.0) {
            let (_, face, who) = self.jail.work.things.lit.remove(i);
            self.cracker_bangs(face, who);
        }
        let soot = self.jail.work.things.soot.len();
        self.jail.work.things.soot.retain(|_, until| tick < *until);
        if self.jail.work.things.soot.len() != soot {
            self.revision += 1;
        }
    }
    /// Three pieces at once, soot on the nose of whoever stood too near, and the guard wants to know who that was.
    fn cracker_bangs(&mut self, face: usize, who: i32) {
        let tick = self.tick;
        let plan = prison_plan();
        let at = Vector::from_array(plan.faces[face].at);
        self.jail.work.tell_row(tick, "bang", at, who, face as u32);
        // It takes nothing from a charged pick or a row, and is no collapse of one's own.
        let charged = self.jail.work.slides.charged.contains(&who);
        let row = self.jail.work.rows.get(&who).copied();
        self.jail.work.things.cracks = true;
        self.collapse(face, at, who);
        self.jail.work.things.cracks = false;
        if charged {
            self.jail.work.slides.charged.insert(who);
        }
        if let Some(row) = row {
            self.jail.work.rows.insert(who, row);
        }
        self.pick_grows(who, 3, at);
        let centre = self.map.point(PRISON_AT);
        let near: Vec<i32> = self.jail.inside.keys().copied().filter(|a| {
            self.players.get(a).is_some_and(|p| {
                let off = self.physics.bodies[p.body].translation() - centre - at;
                off.x.hypot(off.z) < SOOT_REACH
            })
        }).collect();
        for a in near {
            self.jail.work.things.soot.insert(a, tick + span(SOOT_LASTS));
        }
        let beside = self.guard_beside([at.x.clamp(plan.guard.route[0][0], 1.2), plan.guard.door[1]]);
        self.jail.work.noise(tick);
        self.jail.work.guard_job(tick, Guard::Stamp, who, Some(beside));
        self.revision += 1;
    }

    fn growth_put(&self, block: &mut Value) {
        let (g, t) = (&self.jail.finds.growth, &self.jail.work.things);
        let mut lamps = Vec::new();
        let mut pocket = serde_json::Map::new();
        if !g.people.is_empty() || mine_check("lamp").is_some() {
            for who in self.jail.inside.keys() {
                let own = self.grown(*who);
                if own.carts >= LAMP_CARTS || mine_check("lamp").is_some() {
                    lamps.push(*who);
                }
                if own.pocket > 0 {
                    pocket.insert(who.to_string(), json!(own.pocket));
                }
            }
        }
        block["lamps"] = json!(lamps);
        block["pocket"] = pocket.into();
        block["soot"] = t.soot.iter().map(|(a, until)| (a.to_string(), json!(until))).collect::<serde_json::Map<_, _>>().into();
        block["fuses"] = t.lit.iter().map(|(at, face, who)| json!([face, at, who])).collect();
        block["carts"] = json!([g.carts, cart_step(g.carts)]);
        // -2: no canary yet; else where something hides that shows itself soon (-1: nowhere).
        let hides = (0..8).find(|i| self.jail.finds.hearts[*i].is_some()).map_or(-1, |i| i as i32);
        block["canary"] = json!(if self.jail.finds.shelf.len() < CANARY_FINDS { -2 } else { hides });
        block["day"] = json!(g.day);
    }
    fn growth_restore(&mut self, mut saved: SavedGrowth) {
        while saved.people.len() > PICK_NAMES {
            saved.people.pop_last();
        }
        for g in saved.people.values_mut() {
            g.pocket = g.pocket.min(POCKET_MOST);
        }
        for d in &mut saved.day {
            d.0 = d.0.chars().take(64).collect();
        }
        self.jail.finds.growth = saved;
    }
    /// A new evening: the cart stays as it has grown, everything of one's own goes.
    fn growth_reset(&mut self) {
        let carts = self.jail.finds.growth.carts;
        self.jail.finds.growth = SavedGrowth { carts, ..Default::default() };
    }
}
