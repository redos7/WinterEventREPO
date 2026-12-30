/// The pick that grows, and the heart of the mountain.
///
/// Blocks brought down are counted by name for the whole evening: after 3, 9 and 20 the pick is of bright steel, of crystal, of
/// gold. Crystal sends its cracks into the places beside it, gold needs only six glints for the collapse; steel is easier to aim
/// (the mod's part). Every fourth cart brings the mine to its heart: all picks are charged, and the next full blow opens the wall.
const PICK_GROWS: [u32; 3] = [3, 9, 20];
const PICK_NAMES: usize = 64;
/// Carts to the heart: a wall deeper with each of the first three, the fourth makes it ripe.
const HEART_STEPS: u32 = 4;
const HEART_OPEN: f64 = 8.6;

fn pick_tier(blocks: u32) -> u8 {
    if mine_check("grow").is_some() {
        return blocks.min(3) as u8;
    }
    PICK_GROWS.iter().filter(|n| blocks >= **n).count() as u8
}

impl Room {
    /// 4: the pick of the mountain's heart, for those who were there when it opened (prison_growth.rs).
    fn pick_of(&self, actor: i32) -> u8 {
        if self.grown(actor).heart || mine_check("heart").is_some() { 4 } else { self.pick_grown(actor) }
    }
    /// What one's own blocks have earned.
    fn pick_grown(&self, actor: i32) -> u8 {
        self.players.get(&actor).map_or(0, |p| pick_tier(self.jail.finds.blocks.get(&kick_key(&p.name)).copied().unwrap_or(0)))
    }
    /// So many blocks came down under this one's pick.
    fn pick_grows(&mut self, actor: i32, blocks: u32, at: Vector) {
        let Some(key) = self.players.get(&actor).map(|p| kick_key(&p.name)) else { return };
        let was = self.pick_grown(actor);
        let f = &mut self.jail.finds;
        if f.blocks.len() >= PICK_NAMES && !f.blocks.contains_key(&key) {
            return;
        }
        let all = f.blocks.entry(key).or_default();
        *all += blocks;
        let all = *all;
        self.day_best(0, actor, all);
        let now = self.pick_grown(actor);
        if now > was {
            let tick = self.tick;
            self.jail.finds.edits += 1;
            self.jail.work.tell_row(tick, "grown", at, actor, now as u32);
            self.bench_lays(actor);
            self.revision += 1;
        }
    }
    fn glints_needed(&self, actor: i32) -> u32 {
        if self.pick_of(actor) >= 3 { CHARGED_BY - 2 } else { CHARGED_BY }
    }
    /// Crystal and gold: a full blow is felt in the places beside it.
    fn pick_spreads(&mut self, actor: i32, face: usize) {
        if self.pick_of(actor) < 2 {
            return;
        }
        for side in [face.checked_sub(1), (face < 7).then_some(face + 1)].into_iter().flatten() {
            let w = &mut self.jail.work;
            if w.faces[side] + 1 < FACE_POINTS {
                w.faces[side] += 1;
                let edge = if side < face { 80 } else { -80 };
                let up = w.random(80) as i16 - 40;
                if w.cuts[side].len() < CUTS_MOST {
                    w.cuts[side].push([edge, up]);
                }
            }
        }
    }

    fn heart_ripe(&self) -> bool {
        self.jail.finds.steps >= HEART_STEPS
    }
    /// The fourth cart is down: every pick in the mine is white.
    fn heart_ripens(&mut self) {
        let tick = self.tick;
        let inside: Vec<i32> = self.jail.inside.keys().copied().collect();
        self.jail.work.slides.charged.extend(inside);
        self.jail.work.tell(tick, "ripe", Vector::new(0., 2.8, 6.4), 0);
    }
    /// One blow for all of them.
    fn heart_opens(&mut self, place: Vector, actor: i32) {
        let tick = self.tick;
        self.jail.work.slides.charged.clear();
        self.jail.work.rows.clear();
        let f = &mut self.jail.finds;
        f.steps = 0;
        f.loads = 0;
        f.rounds += 1;
        f.edits += 1;
        f.opened = Some((tick, tick + span(HEART_OPEN)));
        self.growth_heart();
        let w = &mut self.jail.work;
        w.tell(tick, "heart", place, actor);
        w.noise(tick);
        w.mouse_do(tick, Mouse::Clap, 3, 6.);
        w.guard_job(tick, Guard::Salute, 0, None);
        self.revision += 1;
    }
    /// It shuts again, and the wall is another.
    fn heart_step(&mut self) {
        let tick = self.tick;
        if self.jail.finds.opened.is_some_and(|(_, until)| tick >= until) {
            self.jail.finds.opened = None;
            self.walls_mix();
            let rounds = self.jail.finds.rounds;
            self.jail.work.tell_row(tick, "deeper", Vector::new(0., 1.5, 6.4), 0, rounds);
            self.revision += 1;
        }
    }
    /// No place is as it was, and what was cracked is whole.
    fn walls_mix(&mut self) {
        for i in 0..8 {
            let was = self.jail.finds.walls[i];
            self.jail.finds.walls[i] = (was + 1 + self.jail.work.random(DEPTHS as usize - 1) as u8) % DEPTHS;
        }
        self.walls_fresh();
    }
    fn walls_fresh(&mut self) {
        for i in 0..8 {
            let w = &mut self.jail.work;
            w.cuts[i].clear();
            w.faces[i] = w.random(4) as u8;
        }
    }
    fn heart_put(&self, block: &mut Value) {
        let f = &self.jail.finds;
        block["tiers"] = self.jail.work.picks.iter().map(|a| (a.to_string(), json!(self.pick_of(*a)))).collect::<serde_json::Map<_, _>>().into();
        let (from, until) = f.opened.unwrap_or((0, 0));
        block["heart"] = json!([f.steps, from, until, f.rounds]);
    }
}
