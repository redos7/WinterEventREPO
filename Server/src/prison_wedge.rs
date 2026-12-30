// The piece for two: now and then a block stands out of one place of the wall that nobody moves alone. One holds a wedge to its
// joint, another strikes it; after every blow the wedge is loose and has to be set again. So each has half of the time in his
// hands: set, strike, set, strike. Behind it is one of five big things that furnish the mine and do something, each once.
//
// Who was too early is judged by the order things arrive in, with a little patience on both sides for the way they have come.

/// What the wedge has to be driven in by, and the steps that are seen and heard of it: two who keep the step need one blow for
/// each of the eight (3 3 5 5 5 5 5 5).
const BLOCK_POINTS: u8 = 36;
const BLOCK_STEPS: u32 = 8;
/// A tap, a full blow, one that comes right after the wedge was set; more from the third in step on, and for every shoulder.
const DRIVES: [u8; 3] = [1, 3, 4];
const DRIVES_IN_STEP: u8 = 2;
/// Nobody comes: it goes back. Begun, it waits so long after the last touch.
const BLOCK_WAITS: f64 = 60.;
const BLOCK_KEPT: f64 = 40.;
/// The next one so long after the last, or after one that nobody wanted.
const BLOCK_AGAIN: f64 = 240.;
const BLOCK_SPURNED: f64 = 120.;
/// Breaking, the light, the thing going to its place: the event is over after that.
const BLOCK_FALLS: f64 = 9.;
/// From the eye to the wall behind the block. The mod lets one take it from 2.5 m before its front, and that stands .26 out: here
/// it has to be more, or somebody presses the key and nothing happens.
const WEDGE_REACH: f32 = 3.0;
const WEDGE_FAR: f32 = 3.5;
/// He let go so shortly before the blow: on his screen, or on the striker's, he still held it. The blow came so shortly before
/// the wedge was set: it waits for him.
const WEDGE_LATE: f64 = 0.35;
const WEDGE_EARLY: f64 = 0.25;
/// After a blow the holder has so long to set it again, then it hangs loose for anybody: he dreams, or his connection is dead
/// and only his figure still stands here.
const WEDGE_KEPT: f64 = 5.;
/// It flies through the air so long.
const WEDGE_FLIES: f64 = 0.9;
/// A good blow so soon after the last one keeps the step.
const IN_STEP: f64 = 2.;
const LEANERS: usize = 2;
const BIGS: u8 = 5;
/// Not under the heart, and the posts stand between the others.
const BLOCK_FACES: [usize; 6] = [0, 1, 2, 5, 6, 7];
const TOY_REACH: f32 = 2.4;
const TOY_SECONDS: [f64; BIGS as usize] = [24., 0., 1.8, 5., 3.6];
const STAR: u8 = 1;
const HORN: u8 = 2;
const HORSE: u8 = 3;
const SHIPBELL: u8 = 4;

#[derive(Clone, Debug, Default)]
struct Pair {
    face: usize,
    points: u8,
    /// Good blows without a pause or a mistake.
    row: u32,
    holder: i32,
    /// Since when it is set to the joint (0: it is loose), and when he let go of it with no blow since.
    set: u64,
    freed: u64,
    /// The last good blow; a blow that came before the wedge was set.
    last: u64,
    early: Option<(i32, u64, u8)>,
    /// It lies at the foot of the wall and not in the joint; when it jumped.
    lies: bool,
    jumped: u64,
    leaning: std::collections::BTreeSet<i32>,
    /// Who has done something for it, by name.
    names: Vec<String>,
    /// When the block came down, and what was behind it (none: coal).
    down: u64,
    kind: Option<u8>,
}

impl Pair {
    fn step(&self) -> u32 {
        (self.points as u32 * BLOCK_STEPS).div_ceil(BLOCK_POINTS as u32)
    }
}

impl Room {
    /// Whoever digs here and could help: not those on their way out.
    fn block_hands(&self) -> usize {
        self.jail.inside.keys().filter(|a| !self.jail.escape.runs(**a) && !self.escape_crawls(**a) && !self.jail.stows(**a)).count()
    }
    /// A place for one now: near where somebody digs, where nobody is just digging and nothing is on its way out.
    fn block_place(&self) -> Option<usize> {
        let (tick, w, f) = (self.tick, &self.jail.work, &self.jail.finds);
        if self.block_hands() < 2 || tick < w.pair_due || self.heart_ripe() || f.opened.is_some() {
            return None;
        }
        let near = w.rows.values().max_by_key(|r| r.1).map_or(2, |r| r.0) as i32;
        BLOCK_FACES.into_iter()
            .filter(|i| f.hearts[*i].is_none() && !w.falling.iter().any(|x| x.face == *i) && !w.slides.coming.iter().any(|c| c.1 == *i) && !w.rows.values().any(|r| r.0 == *i && tick < r.1 + span(8.)))
            .min_by_key(|i| (*i as i32 - near).abs())
    }
    fn block_begins(&mut self, face: usize) {
        let tick = self.tick;
        // While there is a way out the Mouse King points at that and at nothing else, and nobody's block wakes the guard by coming.
        let quiet = self.jail.escape.allowed && !self.jail.escape.used;
        let w = &mut self.jail.work;
        w.pair = Pair { face, ..Default::default() };
        w.tell(tick, "block", Vector::from_array(prison_plan().faces[face].at), 0);
        if !quiet {
            w.mouse_do(tick, Mouse::Point, face as i32, 4.);
            w.noise(tick);
        }
    }
    /// It is over: gone back into the wall, or out and its place closed again.
    fn block_over(&mut self, face: usize) {
        let tick = self.tick;
        let w = &mut self.jail.work;
        let down = w.pair.down > 0;
        w.pair_due = tick + span(if mine_check("event").is_some() { 5. } else if down { BLOCK_AGAIN } else { BLOCK_SPURNED });
        w.pair = Pair::default();
        w.faces[face] = w.random(4) as u8;
        w.cuts[face].clear();
        w.tell_row(tick, "blockback", Vector::from_array(prison_plan().faces[face].at), 0, down as u32);
    }
    fn block_touched(&mut self) {
        let e = &mut self.jail.work.event;
        e.until = e.until.max(self.tick + span(BLOCK_KEPT));
        self.jail.work.worked = self.tick;
        self.revision += 1;
    }
    fn wedge_name(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.chars().take(64).collect::<String>()) else { return };
        let names = &mut self.jail.work.pair.names;
        if !names.contains(&name) && names.len() < 4 {
            names.push(name);
        }
    }

    fn wedge_work(&mut self, actor: i32, k: JailWork) -> Result<()> {
        let tick = self.tick;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if !self.is_jailed(actor) {
            return Err("not_jailed".into());
        }
        let eye = self.eye(p) - self.map.point(PRISON_AT);
        let busy = p.grab.is_some();
        if let JailWork::Toy { which } = k {
            return self.toy_use(actor, which, eye);
        }
        let Happening::Block(face) = self.jail.work.event.what else { return Err("no_block".into()) };
        let at = Vector::from_array(prison_plan().faces[face].at);
        let pair = &mut self.jail.work.pair;
        if pair.down > 0 {
            return Err("no_block".into());
        }
        let near = (at - eye).length() < WEDGE_REACH;
        match k {
            JailWork::Wedge { on: true } => {
                if !near {
                    return Err("out_of_reach".into());
                }
                if busy {
                    return Err("hands_full".into());
                }
                if pair.holder != 0 && pair.holder != actor || tick < pair.jumped + span(WEDGE_FLIES) && pair.jumped > 0 {
                    return Err("wedge_taken".into());
                }
                if pair.set > 0 {
                    return Ok(());
                }
                (pair.holder, pair.set, pair.freed, pair.lies) = (actor, tick, 0, false);
                pair.leaning.remove(&actor);
                let early = pair.early.take().filter(|e| tick <= e.1 + span(WEDGE_EARLY));
                self.jail.work.tell(tick, "wedgeset", at, actor);
                self.block_touched();
                if let Some((by, _, worth)) = early {
                    self.wedge_driven(by, worth, at);
                }
            }
            JailWork::Wedge { on: false } => {
                if pair.holder == actor && pair.set > 0 {
                    (pair.set, pair.freed) = (0, tick);
                    self.revision += 1;
                }
            }
            JailWork::Lean { on } => {
                if on && (!near || busy || pair.holder == actor) {
                    return Err("out_of_reach".into());
                }
                let changed = if on { pair.leaning.insert(actor) } else { pair.leaning.remove(&actor) };
                if changed {
                    self.revision += 1;
                }
            }
            _ => {}
        }
        Ok(())
    }
    /// A blow at the place where the block stands goes to the wedge.
    fn wedge_struck(&mut self, actor: i32, full: bool, clean: bool, at: Vector) {
        let tick = self.tick;
        let worth = DRIVES[if clean { 2 } else { full as usize }];
        let pair = &mut self.jail.work.pair;
        if pair.down > 0 {
            return;
        }
        pair.leaning.remove(&actor);
        if pair.holder == actor {
            // He would rather strike: the wedge is free for somebody else.
            (pair.holder, pair.set, pair.freed, pair.row) = (0, 0, 0, 0);
        }
        if pair.holder == 0 {
            // Alone one only makes it ring.
            self.jail.work.tell(tick, "blockring", at, actor);
            self.revision += 1;
        } else if pair.set > 0 || pair.freed > 0 && tick <= pair.freed + span(WEDGE_LATE) {
            self.wedge_driven(actor, worth, at);
        } else {
            pair.early = Some((actor, tick, worth));
        }
    }
    fn wedge_driven(&mut self, actor: i32, worth: u8, at: Vector) {
        let tick = self.tick;
        let holder = self.jail.work.pair.holder;
        self.wedge_name(holder);
        self.wedge_name(actor);
        let pair = &mut self.jail.work.pair;
        pair.row = if pair.last > 0 && tick <= pair.last + span(IN_STEP) { pair.row + 1 } else { 1 };
        let worth = worth + if pair.row >= 3 { DRIVES_IN_STEP } else { 0 } + pair.leaning.len().min(LEANERS) as u8;
        pair.points = pair.points.saturating_add(worth).min(BLOCK_POINTS);
        (pair.last, pair.set, pair.freed, pair.early) = (tick, 0, 0, None);
        let (row, step) = (pair.row, pair.step());
        let falls = pair.points >= BLOCK_POINTS;
        self.jail.work.tell_row(tick, "drive", at, actor, step + 16 * row.min(200));
        self.jail.work.noise(tick);
        self.block_touched();
        if falls {
            self.block_falls(actor, at);
        }
    }
    fn wedge_jumps(&mut self, by: i32) {
        let tick = self.tick;
        let pair = &mut self.jail.work.pair;
        let at = Vector::from_array(prison_plan().faces[pair.face].at);
        (pair.holder, pair.set, pair.freed, pair.early, pair.row, pair.lies, pair.jumped) = (0, 0, 0, None, 0, true, tick);
        self.jail.work.tell(tick, "dzing", at, by);
        self.block_touched();
    }
    fn block_falls(&mut self, actor: i32, at: Vector) {
        let tick = self.tick;
        let left: Vec<u8> = (0..BIGS).filter(|k| !self.jail.finds.big.contains_key(k)).collect();
        let w = &mut self.jail.work;
        let kind = if left.is_empty() { None } else { Some(left[w.random(left.len())]) };
        (w.pair.down, w.pair.kind, w.pair.holder) = (tick, kind, 0);
        w.pair.leaning.clear();
        w.event.until = tick + span(BLOCK_FALLS);
        w.tell_row(tick, "blockfall", at, actor, kind.map_or(BIGS, |k| k) as u32);
        w.mouse_do(tick, Mouse::Clap, w.pair.face as i32, 4.);
        w.guard_job(tick, Guard::Salute, 0, None);
        match kind {
            // It is theirs from this moment, whatever happens to the server.
            Some(kind) => {
                let names = self.jail.work.pair.names.clone();
                self.jail.finds.big.insert(kind, names);
                self.jail.finds.edits += 1;
            }
            None => {
                let (face, depth) = (self.jail.work.pair.face, self.jail.finds.walls[self.jail.work.pair.face]);
                for n in 0..CART_HOLDS.min(8) {
                    self.jail.work.slides.coming.push((tick + span(1.4 + 0.08 * n as f64), face, depth, actor));
                }
            }
        }
        self.revision += 1;
    }
    fn pair_step(&mut self) {
        let tick = self.tick;
        let toys = self.jail.work.toys.len();
        self.jail.work.toys.retain(|_, t| tick < t.1);
        if self.jail.work.toys.len() != toys {
            self.revision += 1;
        }
        let Happening::Block(face) = self.jail.work.event.what else { return };
        let pair = &self.jail.work.pair;
        if pair.down > 0 {
            return;
        }
        // The heart opens over the whole wall: the block is in its way.
        if self.jail.finds.opened.is_some() {
            self.event_over();
            return;
        }
        if let Some((by, _, _)) = pair.early.filter(|e| tick > e.1 + span(WEDGE_EARLY)) {
            return self.wedge_jumps(by);
        }
        if pair.freed > 0 && tick > pair.freed + span(WEDGE_LATE) {
            return self.wedge_jumps(pair.holder);
        }
        let at = Vector::from_array(prison_plan().faces[face].at);
        let there = |who: i32| self.is_jailed(who) && !self.jail.stows(who) && self.players.get(&who).is_some_and(|p| p.mine && p.grab.is_none() && (self.eye(p) - self.map.point(PRISON_AT) - at).length() < WEDGE_FAR);
        let (holder, gone) = (pair.holder, pair.leaning.iter().copied().filter(|a| !there(*a)).collect::<Vec<_>>());
        let slips = holder != 0 && (!there(holder) || pair.set == 0 && pair.freed == 0 && tick > pair.last + span(WEDGE_KEPT));
        let pair = &mut self.jail.work.pair;
        if slips {
            // It hangs askew in the joint again.
            (pair.holder, pair.set, pair.freed, pair.row) = (0, 0, 0, 0);
        }
        gone.iter().for_each(|a| { pair.leaning.remove(a); });
        if slips || !gone.is_empty() {
            self.revision += 1;
        }
    }

    // ---- the five big things
    fn toy_use(&mut self, actor: i32, which: u8, eye: Vector) -> Result<()> {
        let tick = self.tick;
        if !self.jail.finds.big.contains_key(&which) {
            return Err("no_toy".into());
        }
        let at = duo_plan().big[which as usize];
        if (at[0] - eye.x).hypot(at[2] - eye.z) > TOY_REACH {
            return Err("out_of_reach".into());
        }
        if self.jail.work.did.get(&actor).is_some_and(|t| tick < t + span(0.5)) {
            return Err("too_soon".into());
        }
        self.jail.work.did.insert(actor, tick);
        if which == STAR {
            self.jail.finds.star = !self.jail.finds.star;
            self.jail.finds.edits += 1;
            self.jail.work.tell_row(tick, "toy", Vector::from_array(at), actor, STAR as u32);
            self.revision += 1;
            return Ok(());
        }
        if self.toy_sounds(which, actor) { Ok(()) } else { Err("toy_busy".into()) }
    }
    /// One thing sounds at a time; the horse only creaks.
    fn toy_sounds(&mut self, which: u8, by: i32) -> bool {
        let tick = self.tick;
        let w = &mut self.jail.work;
        if !self.jail.finds.big.contains_key(&which) || w.toys.keys().any(|k| *k == which || which != HORSE && *k != HORSE) {
            return false;
        }
        w.toys.insert(which, (tick, tick + span(TOY_SECONDS[which as usize])));
        w.tell_row(tick, "toy", Vector::from_array(duo_plan().big[which as usize]), by, which as u32);
        self.revision += 1;
        true
    }
    fn pair_put(&self, block: &mut Value) {
        let (w, f) = (&self.jail.work, &self.jail.finds);
        let p = &w.pair;
        block["pair"] = if let Happening::Block(face) = w.event.what {
            json!([face, w.event.from, p.step(), p.row, p.holder, p.set, p.lies, p.down, p.kind.map_or(-1, |k| k as i32), p.leaning])
        } else {
            Value::Null
        };
        block["big"] = json!(f.big);
        block["star"] = json!(f.star);
        block["toys"] = json!(w.toys);
    }
}
