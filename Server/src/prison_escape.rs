// The way out of the mine: once an evening, and only if a host has allowed it.
//
// Low in the left wall a stone sits loose. Behind it is frozen earth, dug away with a spoon while the guard looks elsewhere;
// behind that a passage one crawls through and a low chamber under a snowdrift of the courtyard. All who are in there come out
// together and have a minute: whoever a free guest touches goes back with what was left of the sentence, the rest are free.
// Fugitives stay in `Jail::inside` all that time, so a prisoner's refusals hold for them too, and their sentence stands still.

const ESCAPE_TUGS: u8 = 3;
/// The earth in the hole: so many places along and up, and how many spoonfuls each is deep, in halves.
const EARTH_WIDE: usize = 4;
const EARTH_TALL: usize = 3;
const EARTH_DEEP: u8 = 6;
/// The guard has to turn his head first: what he sees he sees so long after he began to look.
const ESCAPE_TURN: f64 = 0.9;
const ESCAPE_BOARD: f64 = 20.;
/// From the first one in the chamber until the snow goes; sooner if nobody else is in the mine.
const ESCAPE_GATHER: f64 = 15.;
const ESCAPE_ALL_IN: f64 = 3.;
const ESCAPE_RUN: f64 = 60.;
const ESCAPE_START: f64 = 6.;
/// A touch, where the world has the two of them now, as in tag. But a catcher sees a runner where he was 0.15 to 0.3 s ago, by
/// the network and by how fast either game draws, so his own game says when the two bodies meet on his screen (`JailWork::Catch`).
/// It is believed if the runner did pass so near to him within that time and is not much further by now.
const ESCAPE_TOUCH: f32 = 1.1;
const ESCAPE_PASSED: f32 = 1.3;
const ESCAPE_FURTHEST: f32 = 2.0;
const ESCAPE_LATEST: f64 = 0.35;
/// Caught, one goes head over heels into the snow, away from the hand on one's shoulder, and lies there before the mine closes
/// again: both see it, and neither stands inside the other.
const ESCAPE_HELD: f64 = 1.8;
const ESCAPE_THROWN: f32 = 1.9;
const ESCAPE_THROWN_UP: f32 = 2.3;
const ESCAPE_PACE: f32 = 0.96;
/// A snowball: the pace for so long.
const ESCAPE_SNOWED: f32 = 0.55;
const ESCAPE_SNOW_LASTS: f64 = 1.3;
const ESCAPE_UP: f32 = 10.4;
const ESCAPE_OUT: f32 = 3.0;
/// Called by a visitor he turns to them, even from rapping at whoever is idle, but not again before so long: long enough for two or three spoonfuls, never for all.
const ESCAPE_CALL: f64 = 6.;
/// Busy with the door, a nut or a parcel he does not come: one may call again soon.
const ESCAPE_CALL_BUSY: f64 = 1.5;
/// Whoever dug so lately is warned when the guard begins to turn that way.
const ESCAPE_DIGS: f64 = 2.5;
/// What the Mouse King points at when it is not a digging place.
const MOUSE_STONE: i32 = 8;

#[derive(Deserialize)]
struct EscapePlan {
    /// The middle of the hole on the wall, how wide it is along z and how high from the floor.
    hole: [f32; 3],
    wide: f32,
    high: f32,
    solids: Vec<[f32; 6]>,
    /// How far west of the mine's middle the passage goes, and from where on one is in the chamber.
    west: f32,
    chamber: f32,
    /// The snowdrift: its place on the estate, and the ball whose cap it is.
    drift: [f32; 3],
    drift_ball: f32,
    drift_sunk: f32,
}
fn escape_plan() -> &'static EscapePlan {
    static PLAN: std::sync::OnceLock<EscapePlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/prison_escape.json")).expect("invalid prison escape"))
}
/// The hole as a box, [x, y, z, w, h, d], through a wall half a metre thick.
fn escape_plug() -> [f32; 6] {
    let e = escape_plan();
    [e.hole[0] - 0.25, e.high / 2., e.hole[2], 0.5, e.high, e.wide]
}
/// A box of the mine without what the hole takes out of it (Mod/PrisonHole.cs, HoleIn).
fn escape_cut(solid: [f32; 6]) -> Vec<[f32; 6]> {
    let [x, y, z, w, h, d] = solid;
    let plug = escape_plug();
    if (x - plug[0]).abs() > 0.01 || w > 0.51 || (z - plug[2]).abs() > (d - plug[5]) / 2. {
        return vec![solid];
    }
    let (near, far) = (z - d / 2., z + d / 2.);
    let (a, b) = (plug[2] - plug[5] / 2., plug[2] + plug[5] / 2.);
    let (low, top) = (y - h / 2., y + h / 2.);
    vec![
        [x, y, (near + a) / 2., w, h, a - near],
        [x, y, (b + far) / 2., w, h, far - b],
        [x, (low + plug[4] + top) / 2., plug[2], w, top - low - plug[4], plug[5]],
    ]
}

/// One of those outside: where they last stood on the estate's own ground, what is left of the sentence, how long a snowball
/// slows them, and since when they are caught.
#[derive(Clone, Debug, Default)]
struct Runner { good: Vector, left: u64, slow: [u64; 2], caught: Option<(u64, i32)>, was: std::collections::VecDeque<Vector> }
#[derive(Debug)]
struct Breakout { from: u64, until: u64, who: BTreeMap<i32, Runner> }

#[derive(Default)]
struct Escape {
    allowed: bool,
    /// This evening's has been.
    used: bool,
    tugs: u8,
    earth: [u8; EARTH_WIDE * EARTH_TALL],
    /// Boards are over the hole until then.
    board: u64,
    /// When the snow goes (0: nobody is under it).
    gather: u64,
    run: Option<Breakout>,
    /// When the Mouse King next shows the stone.
    sign: u64,
    /// The guard's look or round somebody at the hole has been warned of.
    warned: u64,
    did: BTreeMap<i32, u64>,
    /// When a visitor last called him; and whom he turns to once he is awake.
    called: Option<u64>,
    turns: Option<(i32, u64)>,
    /// How it ended for each of them, in order; and when a host has put an end to it. The news of the prison keep only the last
    /// eight, and twelve may get away at once.
    fates: Vec<(u64, &'static str, String, i32)>,
    stopped: u64,
    plug: Option<ColliderHandle>,
    drift: Option<ColliderHandle>,
}
impl Escape {
    fn new(plug: Option<ColliderHandle>) -> Self {
        Escape { earth: [EARTH_DEEP; EARTH_WIDE * EARTH_TALL], plug, ..Default::default() }
    }
    /// Dug through, and nothing over it.
    fn open(&self, tick: u64) -> bool {
        self.allowed && !self.used && self.tugs >= ESCAPE_TUGS && tick >= self.board && self.earth == [0; EARTH_WIDE * EARTH_TALL]
    }
    /// Within the passage or the chamber (`at` from the mine's middle).
    fn passes(&self, tick: u64, at: Vector) -> bool {
        let e = escape_plan();
        self.open(tick) && at.x > -e.west && at.x <= -7.9 && (-0.5..1.5).contains(&at.y) && (at.z - e.hole[2]).abs() < if at.x < e.chamber { 1.5 } else { 0.5 }
    }
    fn runs(&self, actor: i32) -> bool {
        self.run.as_ref().is_some_and(|r| r.who.contains_key(&actor))
    }
}
impl Jail {
    /// How far west somebody in the mine may stand.
    fn west(&self, tick: u64) -> f32 {
        if self.escape.open(tick) { escape_plan().west } else { PRISON_HALF[0] }
    }
    fn caught(&self, actor: i32) -> bool {
        self.escape.run.as_ref().and_then(|r| r.who.get(&actor)).is_some_and(|r| r.caught.is_some())
    }
    /// Caught, and held where they are as soon as they are on their feet again.
    fn holds(&self, actor: i32, p: &Player) -> bool {
        p.tumble.is_none() && p.knocked.is_none() && self.caught(actor)
    }
    /// What a fugitive's legs are worth (Mod/PrisonEscape.cs, Pace).
    fn pace(&self, actor: i32, tick: u64) -> f32 {
        match self.escape.run.as_ref().and_then(|r| r.who.get(&actor)) {
            Some(r) if (r.slow[0]..r.slow[1]).contains(&tick) => ESCAPE_SNOWED,
            Some(_) => ESCAPE_PACE,
            None => 1.,
        }
    }
}

impl Room {
    /// The host's switch. Off at any moment: whoever is on the way or outside sits again, and what has been dug stays dug.
    fn escape_allow(&mut self, by: i32, on: bool) -> Result<()> {
        if self.players.get(&by).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        self.quest_def()?;
        if on && self.jail.escape.used {
            return Err("escape_used".into());
        }
        if self.jail.escape.allowed == on && self.jail.escape.run.is_none() {
            return Ok(());
        }
        self.jail.escape.allowed = on;
        self.jail.escape.sign = self.tick + span(4.);
        if let (true, Some(left)) = (on, mine_check("dug")) {
            // A stand that is there for the minute outside, not for the digging.
            self.jail.escape.tugs = ESCAPE_TUGS;
            self.jail.escape.earth = [0; EARTH_WIDE * EARTH_TALL];
            self.jail.escape.earth[0] = left;
        }
        if !on {
            if self.escape_busy() {
                self.jail.escape.stopped = self.tick;
            }
            self.escape_stop();
        }
        self.revision += 1;
        Ok(())
    }
    fn escape_stop(&mut self) {
        for who in self.escape_runners() {
            self.escape_return(who);
        }
        let e = &mut self.jail.escape;
        e.run = None;
        e.gather = 0;
    }
    /// A new evening: the stone sits in its place, and nobody has allowed anything.
    fn escape_forget(&mut self) {
        let old = std::mem::take(&mut self.jail.escape);
        self.jail.escape = Escape { drift: old.drift, ..Escape::new(old.plug) };
    }
    fn escape_runners(&self) -> Vec<i32> {
        self.jail.escape.run.as_ref().map_or(vec![], |r| r.who.keys().copied().collect())
    }
    /// Somebody is on the way out or outside: no game is started now.
    fn escape_busy(&self) -> bool {
        self.jail.escape.gather != 0 || self.jail.escape.run.is_some()
    }
    /// A fugitive no longer: what was left of the sentence runs again. False for whoever was none.
    fn escape_ends(&mut self, who: i32) -> bool {
        let tick = self.tick;
        let Some(r) = self.jail.escape.run.as_mut().and_then(|r| r.who.remove(&who)) else { return false };
        if let Some(s) = self.jail.inside.get_mut(&who) {
            s.until = tick + r.left;
            s.rung = false;
        }
        self.revision += 1;
        true
    }
    /// Back into the mine.
    fn escape_return(&mut self, who: i32) {
        if self.escape_ends(who) && self.is_jailed(who) && self.players.contains_key(&who) {
            self.jail_place(who);
            self.work_welcome(who);
        }
    }

    /// Does the guard see what `actor` does at the hole? He sees whomever he looks at, and the stone when his round takes him
    /// towards it. On an errand, at the nut, at the door, asleep he sees nothing.
    fn escape_seen(&self, actor: i32) -> bool {
        self.tick >= self.jail.work.guard.from + span(ESCAPE_TURN) && self.escape_faces(actor)
    }
    fn escape_faces(&self, actor: i32) -> bool {
        let g = &self.jail.work.guard;
        match g.state {
            Guard::Look | Guard::Rap => g.target == actor,
            Guard::Walk => g.next.is_none() && g.to[0] < g.at[0] - 0.05 && self.tick < g.until,
            _ => false,
        }
    }
    /// A safe moment to show somebody the stone: he sleeps, or goes the other way.
    fn escape_unwatched(&self) -> bool {
        let g = &self.jail.work.guard;
        match g.state {
            Guard::Nod => true,
            Guard::Walk => g.next.is_none() && g.to[0] > g.at[0] + 0.8,
            _ => false,
        }
    }
    /// Which way a knock or a shaken door draws him, once there is something to be drawn away from.
    fn escape_draws(&mut self, job: Guard, actor: i32, to: Option<[f32; 2]>) {
        if self.jail.escape.allowed && !self.jail.escape.used && self.jail.work.guard.state != Guard::Nod {
            self.jail.work.guard_job(self.tick, job, actor, to);
        }
    }
    /// A visitor calls the Nutcracker: he looks at them and not at the hole. One who sleeps wakes up first, which is no help
    /// at all. Works on any evening: nobody can tell by it whether there is a way out.
    fn escape_call(&mut self, actor: i32) -> Result<()> {
        if !self.at_the_bars(actor) {
            return Err("not_visiting".into());
        }
        let tick = self.tick;
        if self.jail.escape.called.is_some_and(|t| tick < t + span(ESCAPE_CALL)) {
            return Err("too_soon".into());
        }
        let at = self.eye(&self.players[&actor]) - self.map.point(PRISON_AT);
        let parcel = self.jail.life.parcel.is_some();
        let w = &mut self.jail.work;
        let asleep = w.guard.state == Guard::Nod;
        let on = w.guard.next.map_or(w.guard.state, |n| n.0);
        let comes = asleep || !parcel && on.rank() <= Guard::Stamp.rank();
        w.tell_row(tick, "call", at, actor, comes as u32);
        w.noise(tick);
        if asleep {
            self.jail.escape.turns = Some((actor, w.guard.until));
        } else if comes {
            w.guard_do(tick, Guard::Look, actor);
        }
        self.jail.escape.called = Some(if comes { tick } else { (tick + span(ESCAPE_CALL_BUSY)).saturating_sub(span(ESCAPE_CALL)) });
        self.revision += 1;
        Ok(())
    }
    fn escape_work(&mut self, actor: i32, k: JailWork) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if !self.is_jailed(actor) {
            return Err("not_jailed".into());
        }
        let (tick, plan) = (self.tick, escape_plan());
        if !self.jail.escape.allowed || self.jail.escape.used {
            return Err("escape_off".into());
        }
        if p.grab.is_some() {
            return Err("hands_full".into());
        }
        let eye = self.eye(p) - self.map.point(PRISON_AT);
        if (plan.hole[0] - eye.x).hypot(plan.hole[2] - eye.z) > 2.2 {
            return Err("out_of_reach".into());
        }
        if tick < self.jail.escape.board {
            return Err("boarded".into());
        }
        let since = self.jail.escape.did.get(&actor).map_or(u64::MAX, |t| tick - t);
        if since < span(0.55) {
            return Err("too_soon".into());
        }
        let hole = Vector::from_array(plan.hole);
        let out = self.jail.escape.tugs >= ESCAPE_TUGS;
        let place = match k {
            JailWork::Tug if !out => hole,
            JailWork::Scoop { at, .. } if out => {
                if !(at[0].abs() <= plan.wide / 2. + 0.2 && at[1].abs() <= plan.high / 2. + 0.2) {
                    return Err("invalid_place".into());
                }
                hole + Vector::new(0., at[1], at[0])
            }
            JailWork::Tug | JailWork::Scoop { .. } => return Err("not_so".into()),
            _ => unreachable!("only the hole's own"),
        };
        if out && self.jail.escape.earth == [0; EARTH_WIDE * EARTH_TALL] {
            return Err("not_so".into());
        }
        self.jail.escape.did.insert(actor, tick);
        self.revision += 1;
        if self.escape_seen(actor) {
            self.jail.escape.board = tick + span(ESCAPE_BOARD);
            let w = &mut self.jail.work;
            w.tell(tick, "board", hole, actor);
            w.guard_job(tick, Guard::Stamp, actor, None);
            self.escape_mouse(Mouse::Hide, 0, 2.5);
            return Ok(());
        }
        if let JailWork::Scoop { full, at } = k {
            let much = if full && since >= span(0.9) { 2 } else { 1 };
            let e = &mut self.jail.escape;
            let taken = earth_scoop(&mut e.earth, at, much);
            let through = e.earth == [0; EARTH_WIDE * EARTH_TALL];
            let w = &mut self.jail.work;
            w.tell_row(tick, if much == 2 { "scoop" } else { "pick_at" }, place, actor, taken as u32);
            if through {
                w.tell(tick, "daylight", hole, actor);
                self.escape_mouse(Mouse::Clap, MOUSE_STONE, 2.5);
            }
        } else {
            self.jail.escape.tugs += 1;
            let tugs = self.jail.escape.tugs;
            self.jail.work.tell_row(tick, if tugs >= ESCAPE_TUGS { "stoneout" } else { "tug" }, hole, actor, tugs as u32);
        }
        Ok(())
    }

    /// The Mouse King has a part in it too, but never in the middle of a throw of dice.
    fn escape_mouse(&mut self, state: Mouse, arg: i32, seconds: f64) {
        if self.jail.work.dice.is_none() {
            self.jail.work.mouse_do(self.tick, state, arg, seconds);
        }
    }
    fn escape_step(&mut self) {
        let tick = self.tick;
        self.escape_drift();
        self.escape_run();
        if let Some((who, _)) = self.jail.escape.turns.filter(|t| tick >= t.1) {
            self.jail.escape.turns = None;
            if self.at_the_bars(who) {
                self.jail.work.guard_job(tick, Guard::Look, who, None);
                self.revision += 1;
            }
        }
        let playing = self.quest.party.running() && self.quest.party.phase() != "signup";
        let e = &mut self.jail.escape;
        // While people hide from one another or play tag the boards stay on.
        if playing && e.allowed && !e.used && e.board <= tick + span(ESCAPE_BOARD) {
            e.board = tick + span(36000.);
            self.revision += 1;
        } else if !playing && e.board > tick + span(ESCAPE_BOARD) {
            e.board = tick;
            self.revision += 1;
        }
        let open = e.open(tick);
        if let Some(plug) = e.plug {
            if self.physics.colliders[plug].is_enabled() == open {
                self.physics.colliders[plug].set_enabled(!open);
                self.revision += 1;
            }
        }
        if !e.allowed || e.used {
            return;
        }
        // The Mouse King keeps a lookout: he ducks with a squeak as soon as the guard begins to turn to somebody at the hole.
        let began = self.jail.work.guard.from;
        if self.jail.escape.warned != began {
            let digs: Vec<i32> = self.jail.escape.did.iter().filter(|(_, t)| tick < **t + span(ESCAPE_DIGS)).map(|(a, _)| *a).collect();
            if digs.into_iter().any(|a| self.escape_faces(a)) {
                self.jail.escape.warned = began;
                self.escape_mouse(Mouse::Hide, 0, 1.4);
                self.revision += 1;
            }
        }
        if open {
            self.escape_under();
        } else if self.jail.escape.gather != 0 {
            self.jail.escape.gather = 0;
            self.revision += 1;
        }
        if self.jail.work.here && self.jail.work.dice.is_none() && tick >= self.jail.escape.sign.max(self.jail.escape.board) && !open
            && matches!(self.jail.work.mouse.state, Mouse::Sit | Mouse::Sleep | Mouse::Tease) && self.escape_unwatched()
        {
            self.jail.work.mouse_do(tick, Mouse::Point, MOUSE_STONE, 2.6);
            self.jail.escape.sign = tick + span(if self.jail.escape.tugs == 0 { 9. } else { 40. });
            self.revision += 1;
        }
    }
    /// From the mine's middle; none for whoever is not in it.
    fn escape_at(&self, who: i32) -> Option<Vector> {
        let p = self.players.get(&who).filter(|p| p.mine)?;
        Some(self.physics.bodies[p.body].translation() - self.map.point(PRISON_AT))
    }
    /// In the passage or the chamber: the sentence does not end there.
    fn escape_crawls(&self, who: i32) -> bool {
        self.escape_at(who).is_some_and(|at| at.x < -8.3 && self.jail.escape.passes(self.tick, at))
    }
    fn escape_under(&mut self) {
        let tick = self.tick;
        let (mut under, mut still) = (0, 0);
        for who in self.jail.inside.keys() {
            match self.escape_at(*who) {
                Some(at) if at.x < escape_plan().chamber => under += 1,
                Some(_) => still += 1,
                None => {}
            }
        }
        let e = &mut self.jail.escape;
        if under == 0 {
            if e.gather != 0 {
                e.gather = 0;
                self.revision += 1;
            }
            return;
        }
        if e.gather == 0 {
            e.gather = tick + span(ESCAPE_GATHER);
            self.revision += 1;
        }
        if still == 0 && e.gather > tick + span(ESCAPE_ALL_IN) {
            e.gather = tick + span(ESCAPE_ALL_IN);
            self.revision += 1;
        }
        if tick >= e.gather {
            self.escape_bursts();
        }
    }
    /// The snow goes: everybody in the passage flies out of the drift.
    fn escape_bursts(&mut self) {
        let tick = self.tick;
        let out: Vec<i32> = self.jail.inside.keys().copied().filter(|who| self.escape_crawls(*who)).collect();
        if let Some(drift) = self.jail.escape.drift.take() {
            self.physics.remove_collider(drift);
        }
        let until = tick + span(ESCAPE_RUN);
        let centre = self.map.point(escape_plan().drift);
        let ring = if out.len() > 1 { (out.len() as f32 * 0.5 / std::f32::consts::TAU).max(0.3) } else { 0. };
        let mut who = BTreeMap::new();
        for (i, actor) in out.iter().copied().enumerate() {
            let turn = std::f32::consts::TAU * i as f32 / out.len() as f32;
            let way = Vector::new(turn.sin(), 0., -turn.cos());
            let at = centre + way * ring + Vector::Y * 1.15;
            let s = self.jail.inside.get_mut(&actor).unwrap();
            let left = s.until.saturating_sub(tick).max(1);
            // The sentence stands still: what everybody is told does not change for as long as the minute lasts.
            s.until = until + left;
            self.work_leave(actor);
            self.warp(actor, at, None);
            let body = self.players[&actor].body;
            self.physics.bodies[body].set_linvel(way * ESCAPE_OUT + Vector::Y * ESCAPE_UP, true);
            who.insert(actor, Runner { good: at, left, ..Default::default() });
        }
        let e = &mut self.jail.escape;
        (e.used, e.gather, e.run) = (true, 0, Some(Breakout { from: tick, until, who }));
        // Whoever stayed sees him find out.
        let w = &mut self.jail.work;
        w.tell(tick, "gone", Vector::from_array(escape_plan().hole), 0);
        w.guard_job(tick, Guard::Stamp, 0, Some(prison_plan().guard.door));
        self.revision += 1;
    }
    /// Free, on foot on the estate, and not in the middle of a room, a ride, a show or a song.
    fn escape_hunts(&self, actor: i32, p: &Player) -> bool {
        (p.role.kind.plays() || p.role.kind == StageRole::Host)
            && !p.removed && !p.role.flying && !p.mine && !p.in_doorway()
            && p.wing.is_none() && p.seat.is_none() && p.tumble.is_none() && p.deck.is_none()
            && !self.is_jailed(actor) && !self.activities.riding(&actor) && !self.karaoke_on_stage(actor)
            && !self.quest.teams.get(&actor).is_some_and(|t| self.quest.running(*t).is_some())
    }
    fn escape_run(&mut self) {
        let tick = self.tick;
        let Some(run) = &self.jail.escape.run else { return };
        let (from, until) = (run.from, run.until);
        let hunters: Vec<(i32, Vector)> = if tick < from + span(ESCAPE_START) { vec![] } else {
            self.players.iter().filter(|(a, p)| self.escape_hunts(**a, p)).map(|(a, p)| (*a, self.physics.bodies[p.body].translation())).collect()
        };
        for who in self.escape_runners() {
            let r = self.jail.escape.run.as_ref().unwrap().who[&who].clone();
            if let Some((since, _)) = r.caught {
                if tick >= since + span(ESCAPE_HELD) {
                    self.escape_return(who);
                    if let Some(name) = self.players.get(&who).map(|p| p.name.clone()) {
                        self.escape_fate("caught", name, who);
                    }
                }
                continue;
            }
            let Some(p) = self.players.get(&who).filter(|_| self.is_jailed(who)) else {
                self.escape_ends(who);
                continue;
            };
            let at = self.physics.bodies[p.body].translation();
            // The grounds and nothing else: no train, no room, none of the places one finds by oneself.
            if p.in_doorway() || p.wing.is_some() || p.mine || p.seat.is_some() || p.deck.is_some() || p.role.flying || self.activities.riding(&who) {
                self.warp(who, r.good, None);
                continue;
            }
            let (stands, silent) = (p.grounded && p.launch && p.tumble.is_none(), tick > p.input_tick + span(3.));
            if tick >= until {
                // Whoever is no longer there has not got away.
                if silent { self.escape_return(who) } else { self.escape_free(who) }
                continue;
            }
            let by = hunters.iter().filter(|(_, h)| h.distance(at) <= ESCAPE_TOUCH && self.party_visible_at(*h, at)).min_by(|a, b| a.1.distance(at).total_cmp(&b.1.distance(at))).map(|h| h.0);
            let r = self.jail.escape.run.as_mut().unwrap().who.get_mut(&who).unwrap();
            if stands {
                r.good = at;
            }
            r.was.push_front(at);
            r.was.truncate(span(ESCAPE_LATEST) as usize + 1);
            if let Some(by) = by {
                self.escape_catch(who, by);
            }
        }
        if self.jail.escape.run.as_ref().is_some_and(|r| r.who.is_empty()) {
            self.jail.escape.run = None;
            self.revision += 1;
        }
    }
    /// Nothing solid of the estate between two bodies.
    fn party_visible_at(&self, a: Vector, b: Vector) -> bool {
        let ray = b - a;
        let length = ray.length();
        let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
        length < 0.001 || self.physics.cast_ray(&Ray::new(a, ray / length), length, true,
            QueryFilter::default().groups(door_groups(false)).exclude_sensors().predicate(&|h, _| !people.contains(&h))).is_none()
    }
    /// Caught by `by`: down into the snow, and there until the mine closes again.
    fn escape_catch(&mut self, who: i32, by: i32) {
        let tick = self.tick;
        let Some(r) = self.jail.escape.run.as_mut().and_then(|r| r.who.get_mut(&who)).filter(|r| r.caught.is_none()) else { return };
        r.caught = Some((tick, by));
        self.revision += 1;
        let place = |a: i32| self.players.get(&a).map(|p| (self.physics.bodies[p.body].translation(), self.physics.bodies[p.body].linvel()));
        let (Some((at, going)), Some((from, _))) = (place(who), place(by)) else { return };
        let flat = |v: Vector| Vector::new(v.x, 0., v.z);
        let going = flat(going).clamp_length_max(5.);
        let away = flat(at - from).try_normalize().or(going.try_normalize()).unwrap_or(Vector::Z);
        let p = self.players.get_mut(&who).unwrap();
        if p.tumble.is_none() {
            p.knocked = Some(away * ESCAPE_THROWN + going * 0.3 + Vector::Y * ESCAPE_THROWN_UP);
        }
    }
    /// The catcher's game says that the two have met on its screen.
    fn escape_claim(&mut self, actor: i32, who: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let run = self.jail.escape.run.as_ref().ok_or("escape_off")?;
        let r = run.who.get(&who).ok_or("not_so")?;
        if self.tick < run.from + span(ESCAPE_START) || self.tick >= run.until || !self.escape_hunts(actor, p) {
            return Err("not_so".into());
        }
        let from = self.physics.bodies[p.body].translation();
        let at = self.physics.bodies[self.players.get(&who).ok_or("not_so")?.body].translation();
        if from.distance(at) > ESCAPE_FURTHEST || !r.was.iter().chain([&at]).any(|w| w.distance(from) <= ESCAPE_PASSED) || !self.party_visible_at(from, at) {
            return Err("too_far".into());
        }
        self.escape_catch(who, actor);
        Ok(())
    }
    fn escape_fate(&mut self, how: &'static str, name: String, who: i32) {
        self.jail.escape.fates.push((self.tick, how, name.clone(), who));
        self.jail_news(how, name, 0, who);
    }
    /// The minute is over: free, right where one stands.
    fn escape_free(&mut self, who: i32) {
        self.escape_ends(who);
        self.jail.inside.remove(&who);
        if let Some(name) = self.players.get(&who).map(|p| p.name.clone()) {
            self.escape_fate("fled", name, who);
        }
    }
    /// A snowball on a fugitive: for a moment the legs are slow.
    fn escape_snowed(&mut self, who: i32) {
        let tick = self.tick;
        if let Some(r) = self.jail.escape.run.as_mut().and_then(|r| r.who.get_mut(&who)) {
            if tick >= r.slow[1] {
                r.slow = [tick, tick + span(ESCAPE_SNOW_LASTS)];
                self.revision += 1;
            }
        }
    }
    /// The drift lies in the courtyard while there is something to come out of it; never on top of anybody.
    fn escape_drift(&mut self) {
        let wanted = self.jail.escape.allowed && !self.jail.escape.used;
        if wanted == self.jail.escape.drift.is_some() {
            return;
        }
        if let Some(drift) = self.jail.escape.drift.take() {
            self.physics.remove_collider(drift);
            self.revision += 1;
            return;
        }
        let plan = escape_plan();
        let at = self.map.point(plan.drift);
        if self.players.values().any(|p| (self.physics.bodies[p.body].translation() - at).length() < plan.drift_ball + 0.8) {
            return;
        }
        let ball = ColliderBuilder::ball(plan.drift_ball).translation(at - Vector::Y * plan.drift_sunk).collision_groups(door_groups(false)).friction(0.7).build();
        self.jail.escape.drift = Some(self.physics.colliders.insert(ball));
        self.revision += 1;
    }
    fn escape_put(&self, block: &mut Value) {
        let e = &self.jail.escape;
        let run = e.run.as_ref().map(|r| {
            let who: serde_json::Map<String, Value> = r.who.iter().map(|(a, r)| (a.to_string(), json!([r.slow[0], r.slow[1], r.caught.map_or(0, |c| c.0), r.caught.map_or(0, |c| c.1)]))).collect();
            json!({"from": r.from, "until": r.until, "start": r.from + span(ESCAPE_START), "who": who})
        });
        block["escape"] = json!({"on": e.allowed, "used": e.used, "tugs": e.tugs, "earth": e.earth, "board": e.board, "gather": e.gather, "drift": e.drift.is_some(), "open": e.open(self.tick), "run": run, "fates": e.fates, "stopped": e.stopped});
    }
}
/// A spoonful out of the earth round `at` (metres from the hole's middle, along and up): the nearest place that still has some
/// gives `much`, and one beside it, the deepest, crumbles after a full one. How much came away.
fn earth_scoop(earth: &mut [u8; EARTH_WIDE * EARTH_TALL], at: [f32; 2], much: u8) -> u8 {
    let e = escape_plan();
    let middle = |i: usize| [((i % EARTH_WIDE) as f32 + 0.5) / EARTH_WIDE as f32 * e.wide - e.wide / 2., ((i / EARTH_WIDE) as f32 + 0.5) / EARTH_TALL as f32 * e.high - e.high / 2.];
    let off = |i: usize| (middle(i)[0] - at[0]).hypot(middle(i)[1] - at[1]);
    let Some(i) = (0..earth.len()).filter(|i| earth[*i] > 0).min_by(|a, b| off(*a).total_cmp(&off(*b))) else { return 0 };
    let first = much.min(earth[i]);
    earth[i] -= first;
    if much < 2 {
        return first;
    }
    let (x, y) = (i % EARTH_WIDE, i / EARTH_WIDE);
    let beside = (0..earth.len()).filter(|k| (k % EARTH_WIDE).abs_diff(x) + (k / EARTH_WIDE).abs_diff(y) == 1 && earth[*k] > 0).max_by_key(|k| (earth[*k], usize::MAX - *k));
    if let Some(k) = beside {
        earth[k] -= 1;
        return first + 1;
    }
    first
}
