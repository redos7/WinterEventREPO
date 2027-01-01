// The presents under the great tree (their places: great_tree.json, "presents"): anybody shakes them, every guest opens one when he comes and then one
// every fifteen minutes, and in the night of New Year one more, a good one. What is in a box the world decides when it lays it there; a shake tells only
// what kind of thing it is, and what is rare sounds like everything else of its kind. An opened box stands open for a while, snow falls over it, and
// a new one in other paper lies there. The large ones stay what one sits on throughout: nothing solid ever changes.
//
// The way of the box itself is reckoned by everybody from the ticks told here (Mod/GreatTreePresents.cs has the same numbers).

/// How near one stands, from the middle of the body to that of the box, level and up.
const PRESENT_REACH: f32 = 2.3;
/// Between two presses of one guest.
const PRESENT_PAUSE: f64 = 0.4;
/// A guest's next one.
const PRESENT_EVERY: f64 = 15. * 60.;
/// From the bow to where the thing has come into the hand; then it is his to use.
const PRESENT_RISES: f64 = 2.9;
/// So long it stands open, and so long the snow needs that covers it and leaves the new one there.
const PRESENT_OPEN: f64 = 20.;
const PRESENT_SNOW: f64 = 3.;
/// With fewer than so many shut the one that has stood open longest goes before its time, but never under its opener's nose.
const PRESENT_KEEP: usize = 7;
const PRESENT_LEAST: f64 = 6.;
const PRESENT_PAPERS: u8 = 5;
/// What a shake tells for so long.
const PRESENT_HEARD: f64 = 1.5;
/// Of a hundred so many hold something rare, whatever they sound like.
const PRESENT_RARE: u64 = 5;
/// Things begun that a bag may hold (a save keeps sixty-four of them).
const PRESENT_BAG: usize = 60;

/// How they sound: 0 glass, 1 paper, 2 heavy. Everyday things (kind, share), and the rare ones of the same sound.
const PRESENT_THINGS: [&[(u8, u64)]; 3] = [
    &[(BAUBLE, 5), (BUBBLES, 3)],
    &[(COOKIE, 5), (LOLLIPOP, 4), (SPARKLER as u8, 4), (0, 4), (POSTCARD, 3), (LANTERN, 3)],
    &[(MANDARIN, 6), (SUSHKI, 4), (CHESTNUTS, 4), (FOUNTAIN, 3)],
];
const PRESENT_GOOD: [&[u8]; 3] = [&[GLASSES], &[BLOOM, WILLOW, FLAKE], &[BIRD, GALAXY, BATTERY]];
/// The sounds' own share: as many boxes of each as there are things to put into them.
const PRESENT_SOUNDS: [u64; 3] = [24, 42, 34];

#[derive(Clone, Copy, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum PresentAct {
    /// The key tapped at one of them.
    Shake { n: u8 },
    /// Held for a good second.
    Open { n: u8 },
}

#[derive(Clone, Debug)]
struct PresentOpen { since: u64, until: u64, actor: i32, kind: u8, next: u8 }
#[derive(Clone, Debug)]
struct PresentBox { paper: u8, sound: u8, kind: u8, rare: bool, open: Option<PresentOpen> }
/// By the guest's name, here or away: from which tick on the next one is his, the same by the real clock (a room nobody is in stands still, the
/// quarter of an hour does not), and for which New Year he has had the extra one.
#[derive(Clone, Copy, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct PresentGuest {
    #[serde(skip)] due: u64,
    #[serde(default)] at: f64,
    #[serde(default, skip_serializing_if = "year_none")] year: i64,
}
fn year_none(y: &i64) -> bool { *y == 0 }
/// The side file's part (engine.rs, EstateFile). An older world passes over it.
pub type SavedPresents = BTreeMap<String, PresentGuest>;
struct PresentShake { id: u64, n: u8, actor: i32, tick: u64, sound: u8 }

#[derive(Default)]
struct Presents {
    boxes: Vec<PresentBox>,
    guests: SavedPresents,
    shakes: Vec<PresentShake>,
    pressed: BTreeMap<i32, u64>,
    serial: u64,
    #[cfg(test)]
    wall: f64,
}
impl Presents {
    /// A number nobody can know beforehand.
    fn roll(&mut self, salt: u64) -> u64 { self.serial += 1; goods_mix(goods_mix(self.serial, salt) ^ 0x5bd1_e995, self.serial) >> 3 }
    /// Something new for a box: how it sounds, and what makes that sound.
    fn fill(&mut self, salt: u64) -> (u8, u8, bool) {
        let mut r = self.roll(salt) % PRESENT_SOUNDS.iter().sum::<u64>();
        let mut sound = 0;
        while r >= PRESENT_SOUNDS[sound] { r -= PRESENT_SOUNDS[sound]; sound += 1; }
        if self.roll(salt) % 100 < PRESENT_RARE { return (sound as u8, self.good(sound, salt), true); }
        let things = PRESENT_THINGS[sound];
        let mut r = self.roll(salt) % things.iter().map(|t| t.1).sum::<u64>();
        let mut k = 0;
        while r >= things[k].1 { r -= things[k].1; k += 1; }
        (sound as u8, things[k].0, false)
    }
    fn good(&mut self, sound: usize, salt: u64) -> u8 { let g = PRESENT_GOOD[sound]; g[(self.roll(salt) % g.len() as u64) as usize] }
    fn shut(&self) -> usize { self.boxes.iter().filter(|b| b.open.is_none()).count() }
}

impl Room {
    fn present_clock(&self) -> f64 {
        #[cfg(test)]
        return self.presents.wall;
        #[cfg(not(test))]
        return wall_ms() / 1e3;
    }
    /// The New Year whose night it is, 0 in no such night: from the stroke on, for half a day (new_year.rs), whether the tree lights itself for it or not. A test run makes no such night: the real one counts.
    fn present_year(&self) -> i64 { let y = &self.new_year; let (year, past) = y.test.as_ref().map_or((y.year, y.past), |t| (t.real.1, t.real.3)); if past { year } else { 0 } }
    /// Its middle in the world, its half size and how it is turned.
    fn present_place(&self, n: usize) -> Option<(Vector, [f32; 3], f32)> {
        let (p, at) = (tree_plan().presents.get(n)?, great_tree_at());
        Some((self.map.point([at[0] + p[0], at[1] + p[1], at[2] + p[2]]), [p[3], p[4], p[5]], p[6]))
    }
    /// One of the large ones, with somebody on it.
    fn present_sat_on(&self, n: usize) -> bool {
        let Some((at, half, turn)) = self.present_place(n) else { return false };
        let (s, c) = turn.to_radians().sin_cos();
        self.players.values().any(|p| {
            let to = self.physics.bodies[p.body].translation() - at;
            // (Its own axes; a body whose middle is over it or over its edge.)
            let (x, z) = (to.x * c - to.z * s, to.x * s + to.z * c);
            let feet = to.y - p.half() - half[1];
            x.abs() < half[0] + 0.1 && z.abs() < half[2] + 0.1 && (-0.12..0.45).contains(&feet)
        })
    }
    fn present_near(&self, actor: i32, n: u8) -> Result<usize> {
        let n = usize::from(n);
        let (at, ..) = self.present_place(n).ok_or("cannot_use")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let body = self.physics.bodies[p.body].translation();
        if p.removed || p.seat.is_some() || p.wing.is_some() || p.tumble.is_some() || p.role.flying || p.role.visit.is_some() || self.activities.riding(&actor) || self.is_jailed(actor) { return Err("cannot_use".into()); }
        let to = body - at;
        if to.x.hypot(to.z) > PRESENT_REACH || !(-0.6..2.2).contains(&to.y) { return Err("out_of_reach".into()); }
        Ok(n)
    }
    fn present_act(&mut self, actor: i32, k: PresentAct) -> Result<()> {
        let (PresentAct::Shake { n } | PresentAct::Open { n }) = k;
        let n = self.present_near(actor, n)?;
        let tick = self.tick;
        // (No words for it: the key says the same.)
        if self.presents.pressed.get(&actor).is_some_and(|t| tick < t + crate::ticks(PRESENT_PAUSE)) { return Err("goods_busy".into()); }
        if self.presents.boxes.get(n).is_none_or(|b| b.open.is_some()) { return Err("present_open".into()); }
        self.presents.pressed.insert(actor, tick);
        if let PresentAct::Shake { n } = k {
            let sound = self.presents.boxes[usize::from(n)].sound;
            self.presents.serial += 1;
            let id = self.presents.serial;
            self.presents.shakes.push(PresentShake { id, n, actor, tick, sound });
            self.revision += 1;
            return Ok(());
        }
        self.present_open(actor, n)
    }
    fn present_open(&mut self, actor: i32, n: usize) -> Result<()> {
        let (tick, year, name) = (self.tick, self.present_year(), self.players[&actor].name.clone());
        let mut g = self.presents.guests.get(&name).copied().unwrap_or_default();
        let extra = year != 0 && g.year != year;
        if !extra && tick < g.due { return Err("present_later".into()); }
        if self.present_sat_on(n) { return Err("present_sat".into()); }
        // The last of them stays shut until the next lies there: nobody ever comes to a tree without one.
        if self.presents.shut() < 2 { return Err("present_wait".into()); }
        let salt = self.present_salt();
        let b = &self.presents.boxes[n];
        let (sound, mut kind, rare) = (usize::from(b.sound), b.kind, b.rare);
        let has = |r: &Room, kind: u8| r.goods.bags.get(&actor).is_some_and(|b| b.sealed.contains_key(&kind) || b.worn.iter().chain(&b.hand).any(|h| h.ware.kind == kind) || b.open.iter().any(|(w, _)| w.kind == kind));
        if extra && !rare {
            kind = self.presents.good(sound, salt);
            // (Nobody needs two pairs.)
            if kind == GLASSES && has(self, GLASSES) { kind = self.presents.good(1, salt); }
        }
        // What the host has switched off nobody could take out of the bag.
        if self.goods.salutes_off && powder(kind) { kind = if extra && !has(self, GLASSES) { GLASSES } else { CHESTNUTS }; }
        if self.goods.cards_off && kind == POSTCARD { kind = COOKIE; }
        let mut ware = Ware::new(good(kind.into()).ok_or("invalid_festive")?);
        if kind == BAUBLE {
            // It bears his name already, and is only waiting for a bough.
            let own = title_clean(&name);
            (ware.phase, ware.v, ware.text) = (BAUBLE_CHOSEN, (self.presents.roll(salt) & 0xff) as u32, if own.is_empty() { self.year_kept().to_string() } else { own });
        }
        let bag = self.goods.bags.entry(actor).or_default();
        if bag.open.len() >= PRESENT_BAG || bag.sealed.get(&kind).is_some_and(|n| *n >= GOODS_PURSE) { return Err("present_bag".into()); }
        let free = p_hand_free(&self.players[&actor]) && self.goods.hand(actor).is_none();
        if free {
            // (His at once, whatever happens to him or to the world; to be used when it has come out of the box.)
            self.goods_to_hand(actor, ware, tick, PRESENT_FROM - n as i32);
            if let Some(h) = self.goods.hand_mut(actor) { h.busy = tick + crate::ticks(PRESENT_RISES); }
        } else { self.goods.bags.entry(actor).or_default().put(ware, tick); }
        if extra { g.year = year; } else { (g.due, g.at) = (tick + crate::ticks(PRESENT_EVERY), self.present_clock() + PRESENT_EVERY); }
        self.present_remember(name, g);
        let turn = 1 + (self.presents.roll(salt) % u64::from(PRESENT_PAPERS - 1)) as u8;
        let b = &mut self.presents.boxes[n];
        b.open = Some(PresentOpen { since: tick, until: tick + crate::ticks(PRESENT_OPEN + PRESENT_SNOW), actor, kind, next: (b.paper + turn) % PRESENT_PAPERS });
        self.revision += 1;
        Ok(())
    }
    fn present_salt(&self) -> u64 { self.tick ^ self.epoch << 20 }
    fn present_remember(&mut self, name: String, g: PresentGuest) {
        let guests = &mut self.presents.guests;
        if guests.len() >= GOODS_NAMES && !guests.contains_key(&name) {
            // Whoever may open one anyway loses nothing by being forgotten; else the one who may soonest.
            if let Some(old) = guests.iter().min_by(|a, b| a.1.at.total_cmp(&b.1.at)).map(|(n, _)| n.clone()) { guests.remove(&old); }
        }
        guests.insert(name, g);
    }
    /// Back again, or in a world that has started anew: what is left of the quarter of an hour by the real clock.
    fn present_rejoin(&mut self, actor: i32) {
        let (now, tick) = (self.present_clock(), self.tick);
        let Some(p) = self.players.get(&actor) else { return };
        if let Some(g) = self.presents.guests.get_mut(&p.name) { g.due = tick + crate::ticks((g.at - now).clamp(0., PRESENT_EVERY)); }
    }
    fn presents_step(&mut self) {
        let (tick, salt) = (self.tick, self.present_salt());
        if self.presents.boxes.is_empty() {
            for p in &tree_plan().presents { let (sound, kind, rare) = self.presents.fill(salt); self.presents.boxes.push(PresentBox { paper: (p[7] as u8).min(PRESENT_PAPERS - 1), sound, kind, rare, open: None }); }
        }
        let said = self.presents.shakes.len();
        self.presents.shakes.retain(|s| tick < s.tick + crate::ticks(PRESENT_HEARD));
        let mut changed = said != self.presents.shakes.len();
        if self.presents.shut() < PRESENT_KEEP {
            // One after another, or the snow would fall on all of them at once: only when nothing is on its way already that makes up for it.
            let snow = crate::ticks(PRESENT_SNOW);
            let coming = self.presents.boxes.iter().filter(|b| b.open.as_ref().is_some_and(|o| o.until <= tick + snow)).count();
            if self.presents.shut() + coming < PRESENT_KEEP {
                let oldest = self.presents.boxes.iter_mut().filter_map(|b| b.open.as_mut()).filter(|o| o.until > tick + snow && tick >= o.since + crate::ticks(PRESENT_LEAST)).min_by_key(|o| o.since);
                if let Some(o) = oldest { o.until = tick + snow; changed = true; }
            }
        }
        for n in 0..self.presents.boxes.len() {
            let Some(next) = self.presents.boxes[n].open.as_ref().filter(|o| tick >= o.until).map(|o| o.next) else { continue };
            let (sound, kind, rare) = self.presents.fill(salt);
            self.presents.boxes[n] = PresentBox { paper: next, sound, kind, rare, open: None };
            changed = true;
        }
        if changed { self.revision += 1; }
    }
    /// [the paper of each, [[which stands open, since, until the new one lies there, who opened it, what was in it, the next paper]]].
    fn presents_told(&self) -> Value {
        let open: Vec<Value> = self.presents.boxes.iter().enumerate().filter_map(|(n, b)| b.open.as_ref().map(|o| json!([n, o.since, o.until, o.actor, o.kind, o.next]))).collect();
        json!([self.presents.boxes.iter().map(|b| b.paper).collect::<Vec<_>>(), open])
    }
    /// [its number, which box, who, when, how it sounds].
    fn present_shakes_told(&self) -> Value { self.presents.shakes.iter().map(|s| json!([s.id, s.n, s.actor, s.tick, s.sound])).collect() }
    /// On the guest's own row, always there: [from which tick on the next one is his, whether New Year's lies there for him].
    fn present_row(&self, name: &str) -> Value {
        let (g, year) = (self.presents.guests.get(name).copied().unwrap_or_default(), self.present_year());
        json!([g.due, year != 0 && g.year != year])
    }
    /// Only those for whom there is something to remember.
    pub(crate) fn presents_saved(&self) -> SavedPresents {
        let now = self.present_clock();
        self.presents.guests.iter().filter(|(_, g)| g.at > now || g.year != 0).map(|(n, g)| (n.clone(), *g)).collect()
    }
    pub(crate) fn presents_load(&mut self, saved: SavedPresents) {
        self.presents.guests = saved.into_iter().filter(|(name, g)| !name.is_empty() && name.chars().count() <= 64 && g.at.is_finite()).take(GOODS_NAMES).collect();
    }
}
/// Where a thing in a hand came from (`Held.from`): out of present n, as this less n.
const PRESENT_FROM: i32 = -100;
