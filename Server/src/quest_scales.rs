// «Живые весы» (2.25; replaces Весы and Противовес). Included in quest.rs.
//
// A cast-iron balance stands in the middle of the hall: a beam on a column and, under its two ends, two square pans
// that rise and sink in wells in the floor. What they weigh is the team and the weights: a robot counts sixty
// kilograms (nominal: the bodies are light in this world's physics, so whoever stands in a pan's column is counted,
// and so is a weight lying there or held by somebody standing there), a weight what is cast on it. The beam is a
// damped spring, so a load put on at once swings it past its rest and it wobbles; somebody walking about on a pan
// or landing on it from a jump shakes it again. A stage asks for a difference between the pans (level, or one pan
// heavier by a mark) held still for a few seconds. The needle that tells the difference is on the gallery, facing
// the gallery: the people on the pans cannot see it, and each stage names its reader (hard and normal), who has to be
// up there. Stages: level the mail sack (its weight not marked: find it with the needle), lift the basket to its mark,
// and level a block of ice that melts as you go. Hard hides what the weights weigh (they still feel heavier in the
// hands), lets the basket's mark wander and melts the ice faster. A load slammed on hard enough knocks the people on
// the other pan off their feet; that is a mistake.

/// The kind of the two pans (props.rs makes them kinematic).
pub(crate) const SCALE_PAN: &str = "scale_pan";
const SCALE_WEIGHT: &str = "scale_weight";
/// Seconds the room has at each level: easy the most, as in the older rooms (normal is also the room's authored limit).
const SCALES_LIMIT_EASY: u32 = 290;
const SCALES_LIMIT_NORMAL: u32 = 270;
const SCALES_LIMIT_HARD: u32 = 250;
/// What a robot counts for on a pan.
const ROBOT_KG: i32 = 60;
/// How far a pan moves up or down from level (m), and the difference (kg) that takes it all the way.
const SCALE_STROKE: f32 = 0.3;
const SCALE_FULL: f32 = 150.;
/// The beam as a damped spring: its own frequency (rad/s) and damping ratio.
const SCALE_OMEGA: f32 = 2.2;
const SCALE_DAMPING: f32 = 0.22;
/// Still enough to count as held: the pans' speed (m/s).
const SCALE_STILL: f32 = 0.035;
/// A pan coming up against its stop this fast (m/s) with this much more on the other side (kg) throws its people.
const SCALE_SLAM_SPEED: f32 = 0.42;
const SCALE_SLAM_LOAD: i32 = 90;
const SCALE_SLAM_EVERY: u64 = TICK_HZ as u64 * 4;
/// How fast a stage's sack is let down onto the left pan (kg/s).
const SCALE_SACK_RATE: f32 = 45.;
/// Stage kinds.
const STAGE_LEVEL: u8 = 0;
const STAGE_LIFT: u8 = 1;
const STAGE_ICE: u8 = 2;
/// Events for clients: a stage done, a slam, a load on, a load off.
const SEV_STAGE: u8 = 1;
const SEV_SLAM: u8 = 2;

fn scales_limit(level: Difficulty) -> u32 {
    match level {
        Difficulty::Easy => SCALES_LIMIT_EASY,
        Difficulty::Normal => SCALES_LIMIT_NORMAL,
        Difficulty::Hard => SCALES_LIMIT_HARD,
    }
}

#[derive(Clone, Debug, PartialEq)]
struct ScaleStage {
    kind: u8,
    /// On the left pan before anybody: the mail sack (kg).
    cargo: i32,
    /// Right minus left that is wanted, within `tol`, held `hold` ticks.
    target: i32,
    tol: i32,
    hold: u32,
    /// The ice (kg at the stage's start, kg lost a second).
    ice: f32,
    melt: f32,
    /// The mark wanders (hard's basket): ±10 kg every `wander` seconds.
    wander: u64,
}

#[derive(Clone, Debug, PartialEq)]
pub(crate) struct ScalesRun {
    stages: Vec<ScaleStage>,
    stage: usize,
    stage_from: u64,
    held: u32,
    /// The left pan's height off level (m; the right one is the opposite) and its speed.
    s: f32,
    v: f32,
    /// What each weight weighs (by its place among the room's weights) and whether it is marked.
    values: Vec<i32>,
    marked: bool,
    /// Whether a reader on the gallery is wanted, and the load now (kg) on each pan, and the robots on each.
    reader: bool,
    left: i32,
    right: i32,
    robots: [u8; 2],
    /// Who stood on which pan last tick, and how fast they fell (for the jolt of landing).
    on: Vec<(i32, u8)>,
    last_slam: u64,
    /// The sack as it is let down onto the left pan (kg, toward the stage's), and whether the beam has been set level.
    sack: f32,
    primed: bool,
    events: Vec<(u32, u8, u8)>,
    serial: u32,
    level: Difficulty,
}

impl ScalesRun {
    fn event(&mut self, what: u8, arg: u8) {
        self.serial = self.serial.wrapping_add(1);
        self.events.push((self.serial, what, arg));
        if self.events.len() > 8 {
            self.events.remove(0);
        }
    }
    fn current(&self) -> Option<&ScaleStage> {
        self.stages.get(self.stage)
    }
    /// The ice left on the left pan now (kg).
    fn ice(&self, tick: u64) -> f32 {
        self.current().filter(|s| s.kind == STAGE_ICE).map_or(0., |s| (s.ice - s.melt * tick.saturating_sub(self.stage_from) as f32 / TICK_HZ as f32).max(0.))
    }
    /// The mark now.
    fn target(&self, tick: u64) -> i32 {
        let Some(s) = self.current() else { return 0 };
        if s.wander == 0 {
            return s.target;
        }
        let step = tick.saturating_sub(self.stage_from) / (s.wander * TICK_HZ as u64);
        s.target + [0, 10, 0, -10][(step % 4) as usize]
    }
    pub(crate) fn solved(&self) -> bool {
        self.stage >= self.stages.len()
    }
    fn public(&self, tick: u64, owner: i32) -> Value {
        let stage = self.current();
        json!({
            "stage": self.stage, "stages": self.stages.len(),
            "kind": stage.map_or(-1, |s| s.kind as i32),
            "cargo": stage.map_or(0, |s| s.cargo), "target": self.target(tick), "tol": stage.map_or(0, |s| s.tol),
            "hold": stage.map_or(0, |s| s.hold / TICK_HZ), "held": round(self.held as f32 / TICK_HZ as f32, 10.),
            "ice": round(self.ice(tick), 10.), "melt": stage.map_or(0., |s| s.melt),
            "left": self.left, "right": self.right, "diff": self.right - self.left,
            "s": round(self.s, 1e3), "v": round(self.v, 1e3), "robots": self.robots,
            // Hard: what the weights weigh is not cast on them (clients show «?»).
            "values": if self.marked { json!(self.values) } else { json!(self.values.iter().map(|_| 0).collect::<Vec<_>>()) },
            "marked": self.marked, "reader": if self.reader { owner } else { 0 },
            // Without a reader the needle is on the floor too.
            "open": !self.reader,
            "events": self.events.iter().map(|(s, w, a)| json!([s, w, a])).collect::<Vec<_>>(),
            "steps": self.stage,
        })
    }
}

impl Quest {
    fn scales_draw(&mut self, level: Difficulty, weights: &[u32], tick: u64) -> ScalesRun {
        let (tol, hold) = match level {
            Difficulty::Easy => (10, 2.),
            Difficulty::Normal => (5, 3.),
            Difficulty::Hard => (4, 4.),
        };
        let mut values: Vec<i32> = weights.iter().map(|w| *w as i32).collect();
        if level == Difficulty::Hard {
            values = self.shuffle(values.len()).into_iter().map(|i| weights[i as usize] as i32).collect();
        }
        let mut stages = Vec::new();
        // Level the sack: more than all the weights together, so somebody has to stand on the other pan.
        let total: i32 = values.iter().sum();
        let cargo = total + 10 + 10 * self.random(5) as i32;
        stages.push(ScaleStage { kind: STAGE_LEVEL, cargo, target: 0, tol, hold: crate::ticks(hold) as u32, ice: 0., melt: 0., wander: 0 });
        // Lift the basket: the right pan heavier by a mark, over a smaller sack.
        let cargo = 40 + 10 * self.random(5) as i32;
        let target = 30 + 10 * self.random(5) as i32;
        stages.push(ScaleStage { kind: STAGE_LIFT, cargo, target, tol, hold: crate::ticks(hold) as u32, ice: 0., melt: 0., wander: if level == Difficulty::Hard { 8 } else { 0 } });
        {
            // Level a melting block of ice: it passes through each load the team can make, for a few seconds.
            let cargo = 60 + 10 * self.random(4) as i32;
            let melt = match level { Difficulty::Easy => 0.4, Difficulty::Normal => 0.6, Difficulty::Hard => 0.9 };
            stages.push(ScaleStage { kind: STAGE_ICE, cargo, target: 0, tol, hold: crate::ticks(hold) as u32, ice: 60., melt, wander: 0 });
        }
        ScalesRun {
            stages,
            stage: 0,
            stage_from: tick,
            held: 0,
            s: 0.,
            v: 0.,
            values,
            marked: level != Difficulty::Hard,
            reader: level != Difficulty::Easy,
            left: 0,
            right: 0,
            robots: [0, 0],
            on: Vec::new(),
            last_slam: 0,
            sack: 0.,
            primed: false,
            events: Vec::new(),
            serial: 0,
            level,
        }
    }
}

impl Room {
    fn scales_start(&mut self, index: usize, level: Difficulty) -> PuzzleState {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Scales { weights, .. } = &def.puzzle else { unreachable!() };
        let run = self.quest.scales_draw(level, weights, self.tick);
        // A weight is as heavy in the hands as what it weighs (hard: that is how one tells them apart before weighing).
        for (k, i) in def.props.iter().filter(|i| map.props[**i].kind == SCALE_WEIGHT).enumerate() {
            self.physics.colliders[self.props[*i].collider].set_mass(0.5 + run.values[k] as f32 * 0.04);
        }
        PuzzleState::Scales(Box::new(run))
    }
    /// One tick of the balance: the load on each pan, the beam, the pans moved, the stage judged. Returns the run, whether
    /// clients are to hear of it, the mistakes, and whether the last stage is done.
    fn scales_step(&mut self, index: usize, run: &ScalesRun, reader: i32, here: &[(i32, Vector)]) -> (ScalesRun, bool, u32) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Scales { pans, size, gallery, .. } = &def.puzzle else { return (run.clone(), false, 0) };
        let mut r = run.clone();
        let tick = self.tick;
        let dt = 1. / TICK_HZ as f32;
        let Some(stage) = r.current().cloned() else { return (r, false, 0) };
        // Who is on which pan: the column over it, whatever their height.
        let half = size / 2.;
        let pan_of = |at: Vector| -> Option<u8> {
            pans.iter().position(|p| {
                let c = map.point(*p);
                (at.x - c.x).abs() <= half && (at.z - c.z).abs() <= half && at.y > c.y - 1.0 && at.y < c.y + 3.0
            }).map(|i| i as u8)
        };
        let mut load = [0i32; 2];
        let mut robots = [0u8; 2];
        let mut on = Vec::new();
        let mut jolt = [0f32; 2];
        for (actor, at) in here {
            let Some(pan) = pan_of(*at) else { continue };
            load[pan as usize] += ROBOT_KG;
            robots[pan as usize] += 1;
            on.push((*actor, pan));
            let Some(p) = self.players.get(actor) else { continue };
            let vel = self.physics.bodies[p.body].linvel();
            // Landing from a jump knocks the pan down; walking about on it shakes it.
            if !r.on.iter().any(|(a, q)| a == actor && *q == pan) && vel.y < -1.2 {
                jolt[pan as usize] += vel.y * 0.08;
            }
            let pace = Vector::new(vel.x, 0., vel.z).length();
            if pace > 0.8 {
                let sign = if (tick / 7 + *actor as u64) % 2 == 0 { 1. } else { -1. };
                jolt[pan as usize] += sign * (pace - 0.8) * 0.012;
            }
        }
        let weights: Vec<usize> = def.props.iter().copied().filter(|i| map.props[*i].kind == SCALE_WEIGHT).collect();
        for (k, i) in weights.iter().enumerate() {
            let at = self.physics.bodies[self.props[*i].body].translation();
            let Some(pan) = pan_of(at) else { continue };
            // Held by somebody off this pan, it is held up, not weighed.
            if self.prop_holders(*i).all(|h| on.iter().any(|(a, q)| *a == h && *q == pan)) {
                load[pan as usize] += r.values[k];
            }
        }
        let ice = r.ice(tick);
        // A new stage's sack is let down onto the pan over a few seconds, not dropped (it would throw the beam about).
        let step = SCALE_SACK_RATE * dt;
        r.sack = if r.primed { r.sack + (stage.cargo as f32 - r.sack).clamp(-step, step) } else { stage.cargo as f32 };
        let (left, right) = (load[0] + r.sack.round() as i32 + ice.round() as i32, load[1]);
        // The beam: the left pan rises as the right gets heavier.
        let rest = ((right - left) as f32 / SCALE_FULL * SCALE_STROKE).clamp(-SCALE_STROKE, SCALE_STROKE);
        // The room opens with the beam at rest under what is on it.
        if !r.primed {
            r.primed = true;
            r.s = rest;
            r.v = 0.;
        }
        let accel = SCALE_OMEGA * SCALE_OMEGA * (rest - r.s) - 2. * SCALE_DAMPING * SCALE_OMEGA * r.v;
        // A jolt on the left pan moves it down (s is the left pan's height), one on the right moves the left up.
        r.v += accel * dt + jolt[0] - jolt[1];
        r.s += r.v * dt;
        let mut mistakes = 0;
        let mut changed = false;
        if r.s.abs() > SCALE_STROKE {
            let slam = r.v.abs() >= SCALE_SLAM_SPEED && (right - left).abs() >= SCALE_SLAM_LOAD && tick >= r.last_slam + SCALE_SLAM_EVERY;
            // The pan that comes up against its stop throws whoever is on it; with nobody on it, it only clangs.
            let up: u8 = if r.s > 0. { 0 } else { 1 };
            let thrown = on.iter().any(|(_, pan)| *pan == up);
            if slam {
                for (actor, pan) in &on {
                    if *pan == up {
                        if let Some(q) = self.players.get_mut(actor) {
                            let side = if *actor % 2 == 0 { 1.2 } else { -1.2 };
                            q.knocked = Some(Vector::new(side, 3.4, 0.8));
                            q.knock_spin = Vector::new(6., 0., 3.);
                            q.knock_down = 2.0;
                            q.knock_hold = 0;
                            q.grab = None;
                        }
                    }
                }
                r.last_slam = tick;
                r.event(SEV_SLAM, up);
                mistakes += u32::from(thrown);
                changed = true;
            }
            r.s = r.s.clamp(-SCALE_STROKE, SCALE_STROKE);
            r.v = -r.v * 0.15;
        }
        for (k, p) in pans.iter().enumerate() {
            let i = def.props[k];
            let lift = if k == 0 { r.s } else { -r.s };
            let home = map.point(*p) + Vector::new(0., lift - 0.45, 0.);
            self.physics.bodies[self.props[i].body].set_next_kinematic_translation(home);
        }
        // A solo survivor cannot both stand on a pan and watch from the gallery.
        r.reader = r.level != Difficulty::Easy && here.len() > 1;
        changed |= r.reader != run.reader;
        // Judged: the difference on the mark, the beam still, the reader on the gallery.
        let reader_up = !r.reader || here.iter().any(|(a, at)| *a == reader && gallery.contains(&map, *at));
        let target = r.target(tick);
        let ok = ((right - left) - target).abs() <= stage.tol && r.v.abs() < SCALE_STILL && (r.s - rest).abs() < 0.02 && reader_up;
        let held = if ok { r.held + 1 } else { 0 };
        if held / TICK_HZ != r.held / TICK_HZ || (held == 0) != (r.held == 0) {
            changed = true;
        }
        r.held = held;
        if held >= stage.hold {
            r.stage += 1;
            r.stage_from = tick;
            r.held = 0;
            r.event(SEV_STAGE, r.stage as u8);
            changed = true;
        }
        if (left, right, robots) != (r.left, r.right, r.robots) || (r.s - run.s).abs() > 0.004 || target != run.target(tick.saturating_sub(1)) {
            changed = true;
        }
        r.left = left;
        r.right = right;
        r.robots = robots;
        r.on = on;
        (r, changed, mistakes)
    }
}
