// What she wants, and the small plays it is made of. A scene is a row of steps; each step becomes one plan when the one before ends.

#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord)]
enum FoxScene {
    Watch,
    Circle,
    Visit,
    Feed,
    Beside,
    Present,
    Mouse,
    Theft,
    Yarn,
    Back,
    Nap,
    Pond,
    Idle,
    Sing,
    Gaze,
    Stroll,
    Play,
    /// Not a scene of its own: when she last heard a whistle.
    Listen,
}

#[derive(Clone, Debug, PartialEq)]
enum FoxStep {
    /// There, by whatever way is free.
    Go(FoxGait, FoxSpot),
    /// Along these points and no others.
    Via(FoxGait, Vec<FoxSpot>),
    /// So near to this guest, on the side she comes from.
    Near(FoxGait, i32, f32),
    /// Behind this guest's back.
    Behind(FoxGait, i32, f32),
    Do(FoxAct, f32),
    /// Turned to (degrees), so long, on this side.
    Face(FoxAct, f32, f32, i8),
    /// Turned to this guest, wherever they are by then.
    To(FoxAct, f32, i32),
    /// Round on the spot by so many degrees (her own tail).
    Spin(f32),
    Leap(f32),
    Slip(f32),
    Look(FoxEye),
    /// Takes a piece out of the hand.
    Bite(i32),
    Snatch(i32),
    Bury,
    Carry(u8),
    Present(i32),
    /// The mouse was there, or it was not.
    Pounced,
    Tease,
    Sleep,
}

/// A guest as she sees them.
#[derive(Clone, Debug)]
struct FoxGuest {
    id: i32,
    name: String,
    at: FoxSpot,
    vel: FoxSpot,
    /// Where they look, degrees.
    yaw: f32,
    crouched: bool,
    seated: bool,
    /// Seconds without a step.
    still: f32,
    /// Seconds since the thing in the hand was used.
    idle: f32,
    food: bool,
    trust: f32,
    far: f32,
}
impl FoxGuest {
    fn pace(&self) -> f32 {
        self.vel[0].hypot(self.vel[1])
    }
    /// Metres a second towards a place.
    fn closing(&self, to: FoxSpot) -> f32 {
        let d = far(self.at, to).max(0.1);
        (self.vel[0] * (to[0] - self.at[0]) + self.vel[1] * (to[1] - self.at[1])) / d
    }
    fn sees(&self, p: FoxSpot, wide: f32) -> bool {
        fox_angle(toward(self.at, p) - self.yaw).abs() < wide
    }
}

fn fox_ticks(seconds: f32) -> u64 {
    crate::ticks(seconds.max(0.) as f64)
}
/// How long a turn on the spot takes her.
fn fox_turning(angle: f32) -> u64 {
    if angle.abs() < 5. { 0 } else { fox_ticks(0.12 + angle.abs() / 190.) }
}

impl Room {
    /// Everybody she could meet: on their feet or sitting out of doors, on her ground.
    fn fox_guests(&self) -> Vec<FoxGuest> {
        let (here, _, _) = self.fox.plan.at(self.tick);
        let ground = self.fox_ground();
        self.players.iter().filter(|(a, p)| !p.removed && !p.role.flying && !p.role.hidden && p.role.visit.is_none() && !self.is_jailed(**a)).filter_map(|(a, p)| {
            let body = &self.physics.bodies[p.body];
            let c = body.translation();
            let at = self.fox_spot(c);
            let k = ground.cell(at)?;
            // Nobody in the hall, on a roof, on the train or under the ice is near her.
            if (c.y - p.half() - self.map.origin[1] - ground.y[k] as f32 / 100.).abs() > 0.8 || !ground.open(at) && ground.near(at, 1.1).is_none() {
                return None;
            }
            let seen = self.fox.seen.get(a);
            let since = |t: u64| self.tick.saturating_sub(t) as f32 / TICK_HZ as f32;
            let v = body.linvel();
            Some(FoxGuest {
                id: *a, name: p.name.clone(), at, vel: [v.x, v.z], yaw: p.input.as_ref().map_or(0., |i| i.yaw), crouched: p.crouched || p.crawling, seated: p.seat.is_some(),
                still: seen.map_or(0., |s| since(s.still_since)), idle: seen.map_or(0., |s| since(s.idle_since)), food: self.goods.hand(*a).is_some() && self.fox_food(*a).is_some(), trust: self.fox.trust(&p.name), far: far(at, here),
            })
        }).collect()
    }

    pub(crate) fn step_fox(&mut self) {
        if !self.fox_lives() {
            return;
        }
        if self.fox.began == 0 {
            self.fox.began = self.tick.max(1);
            self.fox.seed = self.epoch ^ 0x9e3779b97f4a7c15 ^ self.tick;
            self.fox.plan.start = self.tick;
        }
        if self.tick >= self.fox.looked {
            self.fox.looked = self.tick + 5;
            self.fox_watch();
        }
        if self.fox.next.as_ref().is_some_and(|n| self.tick >= n.start) {
            self.fox.plan = self.fox.next.take().unwrap();
        }
        if self.fox.next.is_none() && self.tick + FOX_LEAD >= self.fox.plan.end() {
            self.fox_next();
        }
    }

    // ---- ten times a second: who is there, what do they do
    fn fox_watch(&mut self) {
        let dt = 0.1;
        let tick = self.tick;
        for (a, p) in &self.players {
            let c = self.physics.bodies[p.body].translation();
            let at = [c.x - self.map.origin[0], c.z - self.map.origin[2]];
            let hand = self.goods.hand(*a).map_or((0, 0), |h| (h.id, h.ware.uses));
            let seen = self.fox.seen.entry(*a).or_insert_with(|| FoxSeen { at, still_since: tick, idle_since: tick, ..Default::default() });
            if far(seen.at, at) > 0.22 {
                (seen.at, seen.still_since) = (at, tick);
            }
            if hand != (seen.hand, seen.pieces) {
                (seen.hand, seen.pieces, seen.idle_since) = (hand.0, hand.1, tick);
            }
        }
        let (here, yaw, pace) = self.fox.plan.at(tick);
        let guests = self.fox_guests();
        let near = guests.iter().filter(|g| g.far < 6.).count();
        let asleep = self.fox.asleep && self.fox.plan.act == FoxAct::Curl;
        self.fox.mood.drift(dt, asleep, guests.iter().all(|g| g.far > 16.));
        if near > 4 {
            self.fox.mood.wary = (self.fox.mood.wary + 0.02 * (near - 4) as f32).min(0.8);
        }
        // Snow gathers on her while she lies still under the open sky; running and shaking take it off.
        let still = self.fox.plan.way.is_none();
        self.fox.coat = match self.fox.plan.act {
            FoxAct::Shake => (self.fox.coat - 9.).max(0.),
            FoxAct::Dive | FoxAct::Roll => (self.fox.coat + 3.).min(80.),
            _ if still => (self.fox.coat + if asleep { 0.075 } else { 0.03 }).min(100.),
            _ => (self.fox.coat - 0.12 * pace).max(8.),
        };
        self.fox_overdue();
        // Somebody runs at her, or stands too near.
        let busy = |g: &FoxGuest| self.fox.who == g.id && self.fox.steps.iter().any(|s| matches!(s, FoxStep::Bite(_) | FoxStep::Near(..) | FoxStep::To(..) | FoxStep::Behind(..) | FoxStep::Snatch(_) | FoxStep::Present(_)));
        let air = matches!(self.fox.plan.act, FoxAct::Leap | FoxAct::Hop | FoxAct::Dive | FoxAct::Slip) && tick < self.fox.plan.end();
        let running = self.fox.plan.way.as_ref().is_some_and(|w| w.gait == FOX_RUN);
        // With a friend who feeds or strokes her, or beside whom she lies, she minds the others less: else nobody could do it in company.
        let friend = self.fox.who;
        let led = guests.iter().any(|g| g.id == friend && g.trust >= 45. && (busy(g) || self.fox.steps.iter().any(|s| matches!(s, FoxStep::Face(FoxAct::Lie, ..) | FoxStep::Sleep)) || matches!(self.fox.plan.act, FoxAct::Pet | FoxAct::Reach | FoxAct::Lie | FoxAct::Curl) && tick < self.fox.plan.end()));
        // (Once under way she goes: with two of them about her she chose another way out ten times a second and never left.)
        let leaving = self.fox.plan.way.is_some() && tick < self.fox.plan.start + crate::ticks(1.5);
        let mut rush: Option<(f32, FoxGuest)> = None;
        let mut close: Option<FoxGuest> = None;
        for g in &guests {
            let keep = fox_radius(g.trust) * if asleep { 0.55 } else { 1. } * if led && g.id != friend { 0.2 } else { 1. };
            let speed = g.closing(here);
            let wild = speed > 2.5 && g.far < (keep + 1.6).max(if g.trust >= 60. { 0. } else { 2.4 });
            if wild && rush.as_ref().is_none_or(|r| g.far < r.0) {
                rush = Some((g.far, g.clone()));
            }
            let own = busy(g);
            if !wild && g.far < keep * if own { 0.55 } else { 1. } && (speed > 0.25 || g.far < keep * 0.6 && !own) && close.as_ref().is_none_or(|c| g.far < c.far) {
                close = Some(g.clone());
            }
        }
        if let Some((_, g)) = rush.filter(|_| !air && !running) {
            let seen = self.fox.seen.entry(g.id).or_default();
            if tick >= seen.scolded {
                seen.scolded = tick + crate::ticks(4.);
                self.fox.befriend(&g.name, -3.);
            }
            self.fox.mood.wary = (self.fox.mood.wary + 0.25).min(1.);
            self.fox_flee(g.at, 0.6, true);
            self.revision += 1;
        } else if let Some(g) = close.filter(|_| !air && pace < 0.9 && !running && !leaving) {
            // A polite animal's way of saying that this is near enough.
            self.fox.asleep = false;
            self.fox.mood.wary = (self.fox.mood.wary + 0.06).min(1.);
            if let Some(to) = self.fox_away(g.at, fox_radius(g.trust) + 2.2, fox_radius(g.trust) + 6.) {
                let gait = if g.pace() > 1.1 || g.far < 1.2 { FOX_TROT } else { FOX_WALK };
                self.fox_now(vec![FoxStep::Look(FoxEye::Guest(g.id)), FoxStep::Go(gait, to), FoxStep::To(if self.fox.mood.wary > 0.4 { FoxAct::Paw } else { FoxAct::Sit }, 3.2, g.id)]);
                self.fox.who = g.id;
                self.revision += 1;
            }
        }
        // Quiet company, seen by her: the first half of trust comes from doing nothing.
        let calm = !running && self.fox.noise.is_none_or(|n| tick > n.1 + crate::ticks(8.));
        for g in guests.iter().filter(|g| calm && g.far < 9. && g.pace() < 0.3 && g.still > 1.5) {
            let low = g.crouched || g.seated;
            let most = if low { 47. } else { 34. };
            if g.trust < most {
                let rate = if low { 0.28 } else { 0.05 } * if g.far < 3.5 { 1.5 } else { 1. } * if g.food { 1.6 } else { 1. } * if asleep { 0.3 } else { 1. };
                let new = g.trust == 0.;
                self.fox.befriend(&g.name, (rate * dt).min(most - g.trust));
                if new || (g.trust / 5.).floor() != (self.fox.trust(&g.name) / 5.).floor() {
                    self.revision += 1;
                }
            }
        }
        // The rooster on its stick can be whistled on. That goes right through a fox.
        if self.fox.steps.is_empty() && !asleep && self.fox.plan.way.is_none() && self.fox_since(FoxScene::Listen) > 18. {
            if let Some(g) = guests.iter().find(|g| g.far < 14. && self.goods.hand(g.id).is_some_and(|h| h.ware.kind == LOLLIPOP && h.hold > 0 && tick > h.hold + crate::ticks(0.4))) {
                self.fox.last.retain(|l| l.0 != FoxScene::Listen);
                self.fox.last.push((FoxScene::Listen, tick));
                self.fox_now(vec![FoxStep::To(FoxAct::Tilt, 3.6, g.id)]);
                self.revision += 1;
            }
        }
        // What she carries off is noticed when its owner looks: the creep is over.
        if let Some(FoxStep::Snatch(id)) = self.fox.steps.front().cloned().or_else(|| self.fox.steps.iter().find(|s| matches!(s, FoxStep::Snatch(_))).cloned()) {
            if let Some(g) = guests.iter().find(|g| g.id == id).filter(|g| g.far < 3.4 && g.sees(here, 38.) && self.fox.plan.way.as_ref().is_some_and(|w| w.gait == FOX_STALK)) {
                self.fox.mood.cheeky *= 0.5;
                let side = if self.fox.pick() < 0.5 { 1 } else { -1 };
                self.fox_now(vec![FoxStep::To(FoxAct::Paw, 1.1, g.id), FoxStep::Face(FoxAct::Shame, 3.4, toward(here, g.at) + 55. * side as f32, side), FoxStep::Do(FoxAct::Lick, 2.2)]);
                self.revision += 1;
            }
        }
        // A hand that is drawn away while she reaches for it.
        if self.fox.plan.act == FoxAct::Reach && self.fox.steps.iter().any(|s| matches!(s, FoxStep::Bite(_))) {
            if guests.iter().find(|g| g.id == self.fox.who).is_none_or(|g| g.pace() > 1.0 || g.far > 2.) {
                let back = ahead(here, yaw, -0.55);
                if self.fox_ground().clear(here, back) {
                    let to = self.fox.who;
                    self.fox_hop(back);
                    self.fox.steps.push_back(FoxStep::To(FoxAct::Paw, 1.6, to));
                    self.revision += 1;
                }
            }
        }
    }

    /// Things she has had long enough go home by themselves.
    fn fox_overdue(&mut self) {
        let tick = self.tick;
        if self.fox.mouth.as_ref().is_some_and(|l| tick > l.since + FOX_KEEP) {
            let l = self.fox.mouth.take().unwrap();
            self.fox_home(l);
        }
        while let Some(k) = self.fox.caches.iter().position(|c| tick > c.loot.since + FOX_KEEP) {
            let c = self.fox.caches.remove(k);
            self.fox_home(c.loot);
            if self.fox.caches.is_empty() {
                self.fox.trail.clear();
            }
        }
    }

    /// A place away from there: beside something, best with something between.
    fn fox_away(&mut self, from: FoxSpot, least: f32, most: f32) -> Option<FoxSpot> {
        let (here, _, _) = self.fox.plan.at(self.tick);
        let tries: Vec<(f32, f32)> = (0..42).map(|_| (self.fox.pick(), self.fox.pick())).collect();
        let shun: Vec<FoxSpot> = self.players.values().map(|p| self.fox_spot(self.physics.bodies[p.body].translation())).collect();
        let g = self.fox_ground();
        let out = toward(from, here);
        tries.into_iter().filter_map(|(a, r)| {
            let yaw = out + (a - 0.5) * 250.;
            let p = cm(ahead(here, yaw, 2.5 + (most - 1.) * r));
            let d = far(p, from);
            if !g.open(p) || d < least.min(far(here, from) + 1.5) || d > most + 9. || g.kind(p) & (FOX_RAIL | FOX_ICE) != 0 {
                return None;
            }
            let hidden = !g.clear(p, from);
            let crowd: f32 = shun.iter().map(|s| (1. - far(*s, p) / 6.).max(0.)).sum();
            let score = d.min(most) + if g.kind(p) & FOX_EDGE != 0 { 2. } else { 0. } + if hidden { 3. } else { 0. } - (yaw - out).abs() / 60. - 3.5 * crowd - 0.25 * far(p, here);
            Some((score, p))
        }).max_by(|a, b| a.0.total_cmp(&b.0)).map(|b| b.1)
    }

    /// `fear` 0..1. `known`: she knows who it was and looks back at them from her hiding place.
    fn fox_flee(&mut self, from: FoxSpot, fear: f32, known: bool) {
        if matches!(self.fox.plan.act, FoxAct::Leap | FoxAct::Hop) && self.tick < self.fox.plan.end() {
            return;
        }
        let (here, yaw, pace) = self.fox.plan.at(self.tick);
        self.fox.asleep = false;
        self.fox.mood.wary = self.fox.mood.wary.max(0.35 + 0.5 * fear);
        self.fox.mood.sleepy *= 0.5;
        let reach = 8. + 9. * fear;
        let Some(to) = self.fox_away(from, 5. + 4. * fear, reach) else { return };
        // From standing: up and back in one jump, then gone.
        let back = ahead(here, toward(from, here), 0.5);
        let jumps = pace < 0.4 && known && far(from, here) < 5. && self.fox_ground().clear(here, back) && self.fox.plan.act != FoxAct::Dive;
        let eye = match self.players.iter().map(|(a, p)| (*a, far(self.fox_spot(self.physics.bodies[p.body].translation()), from))).min_by(|a, b| a.1.total_cmp(&b.1)) {
            Some((a, d)) if d < 1.5 && known => FoxEye::Guest(a),
            _ => FoxEye::Place([from[0], self.fox_ground().height(from) + 0.6, from[1]]),
        };
        let peek = self.fox.between(3., 6.);
        let rest = vec![FoxStep::Look(eye), FoxStep::Go(FOX_RUN, to), FoxStep::Face(FoxAct::Paw, 2.2, toward(to, from), if self.fox.pick() < 0.5 { 1 } else { -1 }), FoxStep::Face(FoxAct::Stand, peek, toward(to, from), 1)];
        if jumps {
            self.fox.eye = eye;
            self.fox_hop(back);
            self.fox.steps = rest.into();
        } else {
            let _ = yaw;
            self.fox_now(rest);
        }
    }
    fn fox_hop(&mut self, to: FoxSpot) {
        let (here, yaw, _) = self.fox.plan.at(self.tick);
        self.fox.steps.clear();
        self.fox_plan(FoxPlan { id: 0, act: FoxAct::Hop, start: self.tick + 1, turn: 0, span: crate::ticks(0.34), from: cm(here), to: cm(to), high: 0.19, yaw: [yaw; 2], way: None, side: 1, beat: 0.5 });
    }

    /// Leaves off whatever she is at.
    fn fox_now(&mut self, steps: Vec<FoxStep>) {
        self.fox.steps = steps.into();
        self.fox.asleep = false;
        self.fox_step_from(self.tick + 1);
    }
    fn fox_next(&mut self) {
        let start = self.fox.plan.end().max(self.tick);
        if self.fox.steps.is_empty() {
            self.fox_decide();
        }
        self.fox_step_from(start);
    }
    fn fox_plan(&mut self, mut p: FoxPlan) {
        self.fox.serial = self.fox.serial.wrapping_add(1);
        p.id = self.fox.serial;
        p.beat = (self.fox.pick() * 100.).round() / 100.;
        if p.start > self.tick + 1 {
            self.fox.next = Some(p);
        } else {
            (self.fox.plan, self.fox.next) = (p, None);
        }
        self.revision += 1;
    }

    /// Takes steps until one of them has become a plan.
    fn fox_step_from(&mut self, start: u64) {
        for _ in 0..12 {
            let Some(step) = self.fox.steps.pop_front() else {
                let (at, yaw, _) = self.fox.plan.at(start);
                let long = self.fox.between(1.5, 3.);
                return self.fox_spot_plan(FoxAct::Stand, start, at, yaw, yaw, long, 1);
            };
            if self.fox_take_step(step, start) {
                return;
            }
        }
        let (at, yaw, _) = self.fox.plan.at(start);
        self.fox_spot_plan(FoxAct::Stand, start, at, yaw, yaw, 1.5, 1);
    }
    #[allow(clippy::too_many_arguments)]
    fn fox_spot_plan(&mut self, act: FoxAct, start: u64, at: FoxSpot, yaw: f32, to: f32, seconds: f32, side: i8) {
        let turn = fox_angle(to - yaw);
        self.fox_plan(FoxPlan { id: 0, act, start, turn: if act == FoxAct::Chase { fox_ticks(seconds) } else { fox_turning(turn) }, span: if act == FoxAct::Chase { fox_ticks(0.3) } else { fox_ticks(seconds) }, from: cm(at), to: cm(at), high: 0., yaw: [yaw, if act == FoxAct::Chase { to } else { yaw + turn }], way: None, side, beat: 0.5 });
    }
    fn fox_find(&self, id: i32) -> Option<FoxGuest> {
        self.fox_guests().into_iter().find(|g| g.id == id)
    }

    /// One step. False: it needed no time, or there was nothing to be done.
    fn fox_take_step(&mut self, step: FoxStep, start: u64) -> bool {
        let (at, yaw, pace) = self.fox.plan.at(start);
        let side = if self.fox.pick() < 0.5 { 1 } else { -1 };
        match step {
            FoxStep::Go(gait, to) => self.fox_go(gait, to, start),
            FoxStep::Via(gait, mut points) => {
                points.insert(0, at);
                points.dedup_by(|a, b| far(*a, *b) < 0.12);
                if points.len() < 2 || !points.windows(2).all(|w| self.fox_ground().clear(w[0], w[1])) {
                    return points.last().copied().is_some_and(|to| self.fox_go(gait, to, start));
                }
                self.fox_way(gait, points, start, 0., pace);
                true
            }
            FoxStep::Near(gait, id, r) => {
                let Some(g) = self.fox_find(id) else { return self.fox_drop() };
                let to = ahead(g.at, toward(g.at, at), r);
                far(at, to) > 0.25 && far(at, g.at) > r + 0.15 && self.fox_go(gait, to, start)
            }
            FoxStep::Behind(gait, id, r) => {
                let Some(g) = self.fox_find(id).filter(|g| g.pace() < 2.2) else { return self.fox_drop() };
                let to = ahead([g.at[0] + g.vel[0] * 0.4, g.at[1] + g.vel[1] * 0.4], g.yaw + 180. + 14. * side as f32, r);
                far(at, to) > 0.2 && self.fox_go(gait, to, start)
            }
            FoxStep::Do(act, seconds) => {
                self.fox_spot_plan(act, start, at, yaw, yaw, seconds, side);
                true
            }
            FoxStep::Face(act, seconds, to, side) => {
                self.fox_spot_plan(act, start, at, yaw, to, seconds, side);
                true
            }
            FoxStep::To(act, seconds, id) => {
                let Some(g) = self.fox_find(id) else { return self.fox_drop() };
                self.fox.eye = FoxEye::Guest(id);
                self.fox.who = id;
                let to = toward(at, g.at);
                // Nobody turns on their heels for a glance: the head does it.
                let to = if fox_angle(to - yaw).abs() < 22. { yaw } else { to };
                self.fox_spot_plan(act, start, at, yaw, to, seconds, side);
                true
            }
            FoxStep::Spin(round) => {
                self.fox_spot_plan(FoxAct::Chase, start, at, yaw, yaw + round, round.abs() / 235., if round > 0. { 1 } else { -1 });
                true
            }
            FoxStep::Leap(d) => {
                let to = ahead(at, yaw, d);
                if !self.fox_ground().clear(at, to) {
                    self.fox.steps.retain(|s| !matches!(s, FoxStep::Pounced | FoxStep::Do(FoxAct::Dive | FoxAct::Out, _)));
                    return false;
                }
                let high = 0.58 + 0.13 * d;
                self.fox_plan(FoxPlan { id: 0, act: FoxAct::Leap, start, turn: 0, span: fox_ticks(0.62 + 0.13 * d), from: cm(at), to: cm(to), high: (high * 100.).round() / 100., yaw: [yaw; 2], way: None, side, beat: 0.5 });
                true
            }
            FoxStep::Slip(d) => {
                let to = ahead(at, yaw, d);
                if !self.fox_ground().clear(at, to) {
                    return false;
                }
                self.fox_plan(FoxPlan { id: 0, act: FoxAct::Slip, start, turn: 0, span: fox_ticks(0.7 + 0.45 * d), from: cm(at), to: cm(to), high: 0., yaw: [yaw; 2], way: None, side, beat: 0.5 });
                true
            }
            FoxStep::Look(eye) => {
                self.fox.eye = eye;
                false
            }
            FoxStep::Bite(id) => {
                self.fox_bite(id);
                false
            }
            FoxStep::Snatch(id) => {
                if !self.fox_snatch(id) {
                    self.fox.steps.clear();
                    self.fox.steps.push_back(FoxStep::To(FoxAct::Sit, 3., id));
                }
                false
            }
            FoxStep::Bury => {
                if let Some(loot) = self.fox.mouth.take() {
                    let coin = self.fox.pick() < 0.34;
                    let serial = self.fox.serial;
                    let spot = cm(ahead(at, yaw, 0.44));
                    self.fox.caches.push(FoxCache { id: serial, at: spot, loot, coin });
                    self.fox.mood.cheeky = (self.fox.mood.cheeky + 0.3).min(1.);
                    self.revision += 1;
                }
                false
            }
            FoxStep::Carry(what) => {
                self.fox.carries = what;
                self.revision += 1;
                false
            }
            FoxStep::Present(id) => {
                self.fox.carries = 0;
                if let Some(g) = self.fox_find(id).filter(|g| g.far < 2.2) {
                    self.coin_given(id);
                    self.fox.gifted.push(g.name);
                }
                self.revision += 1;
                false
            }
            FoxStep::Pounced => {
                let caught = self.fox.pick() < 0.36;
                if caught {
                    // With a mouse in her teeth she is somebody. It gets away: it always does.
                    self.fox.carries = FOX_MOUSE;
                    self.fox.mood.cheeky = (self.fox.mood.cheeky + 0.25).min(1.);
                    let to = self.fox_away(at, 2., 4.).unwrap_or(at);
                    self.fox.steps.push_front(FoxStep::Spin(360.));
                    self.fox.steps.push_front(FoxStep::Do(FoxAct::Snap, 1.7));
                    self.fox.steps.push_front(FoxStep::Carry(0));
                    self.fox.steps.push_front(FoxStep::Do(FoxAct::Eat, 1.6));
                    self.fox.steps.push_front(FoxStep::Go(FOX_TROT, to));
                }
                false
            }
            FoxStep::Tease => {
                // He hisses at her; he has never liked it.
                if let Some(frame) = CatFrame::for_room(self) {
                    let from = frame.ground(self.fox_point(at));
                    self.festive.cat.startle(self.tick, from, 0.22);
                    self.revision += 1;
                }
                false
            }
            FoxStep::Sleep => {
                self.fox.asleep = true;
                false
            }
        }
    }
    /// Whom it was about is gone: so is the play.
    fn fox_drop(&mut self) -> bool {
        self.fox.steps.retain(|s| matches!(s, FoxStep::Bury | FoxStep::Carry(_)));
        false
    }

    fn fox_go(&mut self, gait: FoxGait, to: FoxSpot, start: u64) -> bool {
        let (at, yaw, pace) = self.fox.plan.at(start);
        let shy = 0.35 + 0.9 * self.fox.mood.wary;
        let shun: Vec<(FoxSpot, f32)> = self.fox_guests().iter().filter(|g| far(g.at, to) > 1.5).map(|g| (g.at, (fox_radius(g.trust) + 0.6).max(0.75))).collect();
        let begin = std::time::Instant::now();
        let Some(mut points) = self.fox_ground().way(at, to, &shun, shy) else { return false };
        self.fox_cost(begin);
        // On the move she cannot turn on the spot: first a little on as she goes, then round.
        if pace > 0.3 {
            let on = ahead(at, yaw, 0.25 + 0.16 * pace);
            if self.fox_ground().clear(at, on) && self.fox_ground().clear(on, points[1]) {
                points.insert(1, on);
            }
        }
        points.dedup_by(|a, b| far(*a, *b) < 0.12);
        if points.len() < 2 {
            return false;
        }
        // A long way goes in pieces, so that she can change her mind.
        let mut sum = 0.;
        let mut upto = 1;
        while upto < points.len() && (upto < 2 || sum < 15.) && upto < 12 {
            sum += far(points[upto], points[upto - 1]);
            upto += 1;
        }
        let mut leave = 0.;
        if upto < points.len() {
            points.truncate(upto);
            self.fox.steps.push_front(FoxStep::Go(gait, to));
            leave = gait.speed;
        } else if matches!(self.fox.steps.front(), Some(FoxStep::Go(..) | FoxStep::Near(..) | FoxStep::Behind(..))) {
            leave = 0.6 * gait.speed.min(FOX_TROT.speed);
        }
        self.fox_way(gait, points, start, leave, pace);
        true
    }
    fn fox_way(&mut self, gait: FoxGait, points: Vec<FoxSpot>, start: u64, leave: f32, pace: f32) {
        let (_, yaw, _) = self.fox.plan.at(start);
        let phase = match &self.fox.plan.way {
            Some(w) if pace > 0.05 => w.phase(start.saturating_sub(self.fox.plan.start + self.fox.plan.turn) as f32 / TICK_HZ as f32).fract(),
            _ => 0.,
        };
        // Deep snow is bounded through when there is no hurry and some joy.
        let round = |v: f32| (v * 1000.).round() / 1000.;
        let cruise = round(gait.speed * (0.93 + 0.14 * self.fox.pick()));
        let enter = round(if pace > 0.05 { pace.min(gait.speed * 1.4) } else { 0. });
        let way = FoxWay::new(points, gait, enter, cruise, round(leave), round(phase));
        let turn = if enter > 0.05 { 0. } else { fox_angle(toward(way.points[0], way.points[1]) - yaw) };
        let span = (way.seconds * TICK_HZ as f32).ceil() as u64;
        let from = way.points[0];
        let carrying = self.fox.mouth.is_some();
        self.fox_plan(FoxPlan { id: 0, act: FoxAct::Go, start, turn: fox_turning(turn), span, from, to: *way.points.last().unwrap(), high: 0., yaw: [yaw, yaw + turn], way: Some(way), side: 1, beat: 0.5 });
        if carrying && self.fox.trail.len() < 6 {
            let row = self.fox.next.as_ref().unwrap_or(&self.fox.plan).json();
            self.fox.trail.push(row);
        }
    }
    fn fox_cost(&self, begin: std::time::Instant) {
        use std::sync::atomic::{AtomicU64, Ordering::Relaxed};
        static MOST: AtomicU64 = AtomicU64::new(0);
        let us = begin.elapsed().as_micros() as u64;
        if us > MOST.fetch_max(us, Relaxed) && us > 4000 {
            eprintln!("fox: a way took {us} us");
        }
    }

    // ---- hands and teeth
    fn fox_bite(&mut self, id: i32) {
        let Some(g) = self.fox_find(id).filter(|g| g.far < 2.1) else { return };
        let Some(kind) = self.fox_food(id) else { return };
        let mut ate = false;
        if kind == BAG_TREAT {
            // The fish is one bite, and gone.
            self.goods.finish(id, BAG_TREAT);
            ate = true;
        } else if let Some(h) = self.goods.bags.get_mut(&id).and_then(|b| b.hand.as_mut()) {
            // One piece of it, and never the last: that stays with whoever gave.
            if h.ware.uses > 1 {
                h.ware.uses -= 1;
            }
            ate = true;
        }
        if !ate {
            return;
        }
        let tick = self.tick;
        let seen = self.fox.seen.entry(id).or_default();
        if tick >= seen.fed {
            seen.fed = tick + crate::ticks(60.);
            self.fox.befriend(&g.name, 10.);
        }
        self.fox.carries = kind;
        // Straight out of the pan: she lets go, licks her nose, and tries again more politely.
        let hot = kind == CHESTNUTS && self.goods.hand(id).is_some_and(|h| tick.saturating_sub(h.born) < crate::ticks(45.));
        if hot && self.fox.pick() < 0.6 {
            for step in [FoxStep::Carry(kind), FoxStep::To(FoxAct::Sniff, 1.6, id), FoxStep::To(FoxAct::Lick, 1.6, id), FoxStep::To(FoxAct::Paw, 0.8, id), FoxStep::Carry(0)] {
                self.fox.steps.push_front(step);
            }
        }
        self.fox.mood.wary *= 0.5;
        self.fox.mood.curious = (self.fox.mood.curious + 0.1).min(1.);
        self.revision += 1;
    }
    /// Whom she may rob just now: out of doors, careless, somebody else than the last time.
    fn fox_mark(&self, g: &FoxGuest) -> bool {
        let small = self.goods.hand(g.id).is_some_and(|h| [MANDARIN, COOKIE, LOLLIPOP, SUSHKI, POSTCARD].contains(&h.ware.kind) && h.busy <= self.tick && h.hold == 0);
        small && g.idle > 12. && !g.seated && g.pace() < 1.9 && g.name != self.fox.robbed && !self.quest.party.running() && !self.activities.riding(&g.id) && (self.fox.who != g.id || self.fox.plan.act != FoxAct::Lie)
    }
    fn fox_snatch(&mut self, id: i32) -> bool {
        let Some(g) = self.fox_find(id).filter(|g| g.far < 1.45 && self.fox_mark(g)) else { return false };
        let tick = self.tick;
        let Some(h) = self.goods.bags.get_mut(&id).and_then(|b| b.hand.take()) else { return false };
        (self.fox.robbed, self.fox.robbed_at) = (g.name.clone(), tick);
        self.fox.trail.clear();
        self.fox.mouth = Some(FoxLoot { owner: id, name: g.name, ware: h.ware, born: h.born, since: tick });
        self.fox.mood.cheeky = 1.;
        self.revision += 1;
        true
    }

    // ---- what next
    fn fox_since(&self, scene: FoxScene) -> f32 {
        self.fox.last.iter().find(|l| l.0 == scene).map_or(9999., |l| self.tick.saturating_sub(l.1) as f32 / TICK_HZ as f32)
    }
    fn fox_decide(&mut self) {
        // (Startled while she ate or brought something, she left the rest of it off: with her mouth full for ever nobody could feed or stroke her again.)
        if self.fox.carries != 0 {
            self.fox.carries = 0;
            self.revision += 1;
        }
        let guests = self.fox_guests();
        let m = self.fox.mood;
        let (here, _, _) = self.fox.plan.at(self.tick);
        let since = |s| self.fox_since(s);
        let quiet = self.fox.noise.is_none_or(|n| self.tick > n.1 + crate::ticks(20.));
        let calm = (1. - 1.5 * m.wary).clamp(0., 1.);
        // Somebody who crouches and keeps still she notices from the other end of the estate, and comes to look.
        let hushed = |g: &FoxGuest| g.still > 4. && (g.crouched || g.seated);
        let mut dear: Vec<&FoxGuest> = guests.iter().filter(|g| g.far < if hushed(g) { 60. } else { 24. }).collect();
        // Whom she would rather look at: near, quiet, with something in the hand, and dear to her.
        let pull = |g: &FoxGuest| 4. - 0.22 * g.far + 0.03 * g.trust + if g.still > 3. { 1.5 } else { 0. } + if g.crouched { 1.2 } else { 0. } + if g.food { 1.4 } else { 0. };
        dear.sort_by(|a, b| pull(*b).total_cmp(&pull(*a)));
        let whom = dear.first().map(|g| (*g).clone());
        let mut say: Vec<(FoxScene, i32, f32)> = vec![];
        let mut drawn = 0.;
        let fresh = |s: FoxScene, every: f32| (since(s) / every).clamp(0., 1.).powi(2);
        if let Some(g) = &whom {
            let id = g.id;
            let by = g.far < 24.;
            let settled = by && g.still > 2.;
            // Somebody who crouches and keeps still is the most interesting thing of the evening.
            drawn = if hushed(g) && g.trust < 80. { 1. } else { 0. };
            say.push((FoxScene::Watch, id, 1.3 * (0.4 + m.curious) * (1. + 3. * drawn)));
            if g.trust >= 15. && settled {
                say.push((FoxScene::Circle, id, (1.6 + 2. * drawn) * calm * fresh(FoxScene::Circle, 40.)));
            }
            if g.trust >= 30. && settled && (g.crouched || g.seated || g.trust >= 45.) {
                say.push((FoxScene::Visit, id, (3.2 + 3. * drawn) * calm * fresh(FoxScene::Visit, 25.) * if g.food { 1.6 } else { 1. }));
            }
            if by && g.trust >= 45. && g.still > 1. {
                say.push((FoxScene::Play, id, 1.5 * calm * m.playful * fresh(FoxScene::Play, 60.)));
            }
            if by && g.trust >= 80. && g.still > 8. && (g.crouched || g.seated) {
                say.push((FoxScene::Beside, id, 4. * calm * (0.3 + m.sleepy) * fresh(FoxScene::Beside, 90.)));
            }
        }
        if let Some(g) = guests.iter().find(|g| g.trust >= 95. && g.still > 3. && g.far < 30. && !self.fox.gifted.contains(&g.name)) {
            say.push((FoxScene::Present, g.id, 5. * calm));
        }
        if self.fox.caches.len() < 3 && self.fox.mouth.is_none() && since(FoxScene::Theft) > 240. && quiet {
            if let Some(g) = guests.iter().filter(|g| g.far < 16. && self.fox_mark(g)).min_by(|a, b| a.far.total_cmp(&b.far)) {
                say.push((FoxScene::Theft, g.id, 7. * (0.4 + m.cheeky) * calm));
            }
        }
        let around = guests.iter().filter(|g| g.far < 26.).count();
        // Who keeps her quiet company keeps her: mice and errands can wait, mostly.
        let errand = 1. - 0.85 * drawn;
        say.push((FoxScene::Mouse, 0, if quiet { 3.4 * errand * calm * (0.4 + m.playful) * fresh(FoxScene::Mouse, 80.) * if around > 0 { 1.5 } else { 1. } } else { 0. }));
        say.push((FoxScene::Stroll, 0, 0.9 * errand * calm));
        say.push((FoxScene::Idle, 0, 1.1 * (0.5 + calm)));
        say.push((FoxScene::Nap, 0, errand * (2.8 * m.sleepy * m.sleepy + if around == 0 { 0.25 } else { 0. }) * fresh(FoxScene::Nap, 150.) * if quiet { 1. } else { 0.2 }));
        say.push((FoxScene::Pond, 0, 0.8 * errand * calm * m.playful * fresh(FoxScene::Pond, 260.)));
        say.push((FoxScene::Sing, 0, 1.2 * calm * fresh(FoxScene::Sing, 420.) * if since(FoxScene::Sing) > 9000. && self.tick < self.fox.began + crate::ticks(240.) { 0. } else { 1. }));
        say.push((FoxScene::Yarn, 0, 1.3 * errand * calm * m.cheeky * fresh(FoxScene::Yarn, 300.)));
        say.push((FoxScene::Back, 0, if around == 0 && m.sleepy > 0.45 { 1.2 * fresh(FoxScene::Back, 500.) } else { 0. }));
        if let Some(id) = self.fox_marvel(here) {
            say.push((FoxScene::Gaze, id as i32, 6. * fresh(FoxScene::Gaze, 25.)));
        }
        if let Some(s) = fox_ordered() {
            say.retain(|q| q.0 == s);
        }
        let mut left = say.iter().map(|s| s.2.max(0.)).sum::<f32>() * self.fox.pick();
        let mut chosen = (FoxScene::Idle, 0);
        for (scene, id, w) in say {
            if w > 0. {
                chosen = (scene, id);
                left -= w;
                if left < 0. {
                    break;
                }
            }
        }
        self.fox_scene(chosen.0, chosen.1);
    }
    /// A sky lantern or a golden fountain in sight: the event's number.
    fn fox_marvel(&self, here: FoxSpot) -> Option<u64> {
        self.goods.events.iter().filter(|e| e.what == DID_OUT && e.start <= self.tick && self.tick < e.until && (e.kind == LANTERN || e.kind == BUBBLES || e.kind == FOUNTAIN && e.v & FOUNTAIN_LIT != 0)).filter(|e| far(self.fox_spot(e.at), here) < if e.kind == BUBBLES { 11. } else { 60. }).max_by_key(|e| e.start).map(|e| e.id)
    }

    /// Lays out a scene.
    fn fox_scene(&mut self, scene: FoxScene, id: i32) {
        self.fox.last.retain(|l| l.0 != scene);
        self.fox.last.push((scene, self.tick));
        self.fox.asleep = false;
        let (here, yaw, _) = self.fox.plan.at(self.tick);
        let g = self.fox_find(id);
        let mut out: Vec<FoxStep> = vec![];
        let long = self.fox.between(0., 1.);
        let side: f32 = if self.fox.pick() < 0.5 { 1. } else { -1. };
        use FoxAct::*;
        use FoxStep as S;
        match (scene, g) {
            (FoxScene::Watch, Some(g)) => {
                self.fox.who = id;
                out.push(S::Look(FoxEye::Guest(id)));
                let keep = fox_radius(g.trust).max(1.6);
                let good = g.far > keep + 0.5 && g.far < keep + 3.8;
                if !good || long > 0.7 {
                    if let Some(to) = self.fox_perch(g.at, keep + 0.8, keep + 3.6) {
                        out.push(S::Go(if g.trust < 15. { FOX_SLINK } else { FOX_TROT }, to));
                    }
                }
                let look = if g.trust < 15. { if long < 0.5 { Paw } else { Stand } } else if long < 0.3 { Tilt } else { Sit };
                out.push(S::To(look, 3.5 + 4. * long, id));
                if long > 0.6 {
                    out.push(S::To(Tilt, 3.2, id));
                }
            }
            (FoxScene::Circle, Some(g)) => {
                self.fox.who = id;
                out.push(S::Look(FoxEye::Guest(id)));
                let r = (fox_radius(g.trust) + 0.5).clamp(1.5, 4.);
                let a = toward(g.at, here);
                let ring: Vec<FoxSpot> = (1..=5).map(|k| ahead(g.at, a + side * 38. * k as f32, r + (g.far - r).max(0.) * (1. - k as f32 / 3.).max(0.))).collect();
                let ring: Vec<FoxSpot> = ring.into_iter().take_while(|p| self.fox_ground().open(*p)).collect();
                if ring.len() > 1 {
                    out.push(S::Via(if g.trust < 30. { FOX_SLINK } else { FOX_WALK }, ring));
                }
                out.push(S::To(Paw, 1.8, id));
                out.push(S::To(if long < 0.5 { Sniff } else { Sit }, 3. + 2. * long, id));
            }
            (FoxScene::Visit, Some(g)) => {
                self.fox.who = id;
                let near = fox_radius(g.trust).max(0.95);
                out.extend([S::Look(FoxEye::Guest(id)), S::Near(FOX_WALK, id, near + 1.1), S::To(Paw, 1.3, id), S::Near(if g.trust < 45. { FOX_STALK } else { FOX_WALK }, id, near), S::To(Sniff, 2.4, id), S::To(Sit, 4. + 5. * long, id)]);
                if g.trust >= 60. && long > 0.4 {
                    out.push(S::To(Tilt, 3., id));
                }
            }
            (FoxScene::Feed, Some(_)) => {
                self.fox.who = id;
                out.extend([S::Look(FoxEye::Guest(id)), S::Near(FOX_WALK, id, 1.75), S::To(Paw, 0.8, id), S::Near(FOX_STALK, id, 1.02), S::To(Reach, 1.75, id), S::Bite(id)]);
                let to = self.fox_away(here, 1.5, 3.).unwrap_or(here);
                out.extend([S::Go(FOX_TROT, to), S::To(Eat, 2.9, id), S::Carry(0), S::To(Lick, 1.8, id), S::To(Sit, 3.5, id)]);
            }
            (FoxScene::Beside, Some(g)) => {
                self.fox.who = id;
                let to = ahead(g.at, g.yaw + 78. * side, 0.72);
                out.extend([S::Look(FoxEye::Guest(id)), S::Near(FOX_WALK, id, 1.3), S::To(Sniff, 1.6, id), S::Go(FOX_WALK, to), S::Face(Lie, 5., g.yaw, side as i8), S::Sleep, S::Do(Curl, 45. + 60. * long), S::Do(Stretch, 3.), S::Do(Yawn, 2.2)]);
            }
            (FoxScene::Present, Some(_)) => {
                self.fox.who = id;
                out.extend([S::Look(FoxEye::Nothing), S::Go(FOX_TROT, FOX_DEN), S::Do(Dig, 1.8), S::Carry(FOX_FIND), S::Look(FoxEye::Guest(id)), S::Near(FOX_TROT, id, 1.7), S::To(Paw, 0.8, id), S::Near(FOX_WALK, id, 0.98), S::To(Gift, 1.1, id), S::Present(id), S::To(Tilt, 3.4, id), S::To(Bow, 1.6, id)]);
            }
            (FoxScene::Play, Some(g)) => {
                self.fox.who = id;
                let a = toward(g.at, here);
                out.extend([S::Look(FoxEye::Guest(id)), S::Near(FOX_TROT, id, 2.2), S::To(Bow, 1.9, id)]);
                for k in 1..=2 {
                    let to = ahead(g.at, a + side * 75. * k as f32, 2.6);
                    if self.fox_ground().open(to) {
                        out.extend([S::Go(FOX_BOUND, to), S::To(Bow, 1.3, id)]);
                    }
                }
                out.push(S::Spin(360. * side));
            }
            (FoxScene::Theft, Some(g)) => {
                self.fox.who = id;
                let away = self.fox_away(g.at, 5., 8.);
                out.extend([S::Look(FoxEye::Guest(id)), S::Behind(if g.far > 5. { FOX_TROT } else { FOX_SLINK }, id, 3.), S::Behind(FOX_STALK, id, 0.82), S::Snatch(id)]);
                if let Some(first) = away {
                    // Not far: there she stops, looks back once. Then she is gone.
                    out.extend([S::Go(FOX_RUN, first), S::To(Paw, 1.4, id)]);
                }
                if let Some(to) = self.fox_deep(here, 9., 22.) {
                    out.extend([S::Look(FoxEye::Nothing), S::Go(FOX_RUN, to)]);
                }
                out.extend([S::Do(Stand, 0.7), S::Do(Dig, 1.9), S::Bury, S::Do(FoxAct::Bury, 2.9), S::Do(Paw, 1.2)]);
                if let Some(to) = self.fox_perch(g.at, 6., 11.) {
                    out.extend([S::Go(FOX_TROT, to), S::To(Sit, 6., id)]);
                }
            }
            (FoxScene::Mouse, _) => {
                self.fox.eye = FoxEye::Nothing;
                // Where somebody may see it, if anybody is about.
                let near = self.fox_guests().into_iter().filter(|g| g.far < 16.).min_by(|a, b| a.far.total_cmp(&b.far)).map_or(here, |g| g.at);
                let d = self.fox.between(1.25, 1.75);
                // The place where it is needs open snow on the way there and behind it: she looks farther and farther out for one.
                'places: for far_out in 0..8 {
                    let Some(to) = self.fox_deep(near, if near == here { 1.5 } else { 4.5 }, 11. + 2. * far_out as f32) else { continue };
                    for _ in 0..12 {
                        let (yaw, on) = (self.fox.between(0., 360.), self.fox.between(0.55, 1.1));
                        let next = ahead(to, yaw, on);
                        if !self.fox_ground().clear(to, ahead(next, yaw, d + 0.6)) {
                            continue;
                        }
                        out.extend([S::Go(FOX_TROT, to), S::Do(Sniff, 1.8)]);
                        if long < 0.5 {
                            // First she thinks it is over there.
                            out.push(S::Face(Listen, 1.8, yaw + 70. * side, side as i8));
                        }
                        out.extend([S::Face(Listen, 2.2 + 1.6 * long, yaw, side as i8), S::Go(FOX_STALK, next), S::Do(Listen, 1.5), S::Do(Crouch, 1.25), S::Leap(d), S::Do(Dive, 2.6 + 1.2 * long), S::Do(Out, 3.8), S::Pounced]);
                        break 'places;
                    }
                }
            }
            (FoxScene::Gaze, _) => {
                let event = id as u64;
                if let Some((at, kind)) = self.goods.events.iter().find(|e| e.id == event).map(|e| (e.at, e.kind)) {
                    let at = self.fox_spot(at);
                    out.push(S::Look(FoxEye::Good(event)));
                    if kind == BUBBLES {
                        // Round things that float and are not there any more when one bites them.
                        let near = ahead(at, toward(at, here), 0.9);
                        if far(here, at) > 1.6 {
                            out.push(S::Go(FOX_TROT, near));
                        }
                        for k in 0..2 {
                            out.push(S::Face(Snap, 1.7, toward(near, at) + 35. * k as f32 * side, side as i8));
                        }
                        out.push(S::Do(if long < 0.5 { Tilt } else { Lick }, 2.4));
                        self.fox.steps = out.into();
                        self.fox.mood.playful = (self.fox.mood.playful + 0.1).min(1.);
                        return;
                    }
                    let least = if kind == FOUNTAIN { 7. } else { 3. };
                    if far(here, at) < least {
                        if let Some(to) = self.fox_away(at, least, least + 6.) {
                            out.push(S::Go(FOX_TROT, to));
                            out.push(S::Face(Sit, 9., toward(to, at), 1));
                        }
                    }
                    if out.len() < 2 {
                        out.push(S::Face(Sit, 9., toward(here, at), 1));
                    }
                }
            }
            (FoxScene::Nap, _) => {
                self.fox.eye = FoxEye::Nothing;
                out.extend([S::Go(FOX_WALK, FOX_DEN), S::Do(Sniff, 1.6), S::Spin(380. * side), S::Do(Lie, 4.), S::Sleep, S::Do(Curl, 60. + 90. * long), S::Do(Stretch, 3.), S::Do(Shake, 1.5), S::Do(Yawn, 2.2)]);
            }
            (FoxScene::Pond, _) => {
                self.fox.eye = FoxEye::Nothing;
                if let Some((a, b)) = self.fox_ice() {
                    let half = [(a[0] * 0.55 + b[0] * 0.45), (a[1] * 0.55 + b[1] * 0.45)];
                    out.extend([S::Go(FOX_TROT, a), S::Go(FOX_TROT, half), S::Slip(1.5), S::Do(Lick, 3.4), S::Do(Stand, 1.2), S::Go(FOX_WALK, b), S::Do(Shake, 1.5)]);
                }
            }
            (FoxScene::Sing, _) => {
                self.fox.eye = FoxEye::Nothing;
                if let Some(to) = self.fox_perch(here, 3., 12.) {
                    out.push(S::Go(FOX_WALK, to));
                }
                out.extend([S::Face(Sit, 2., 0., 1), S::Face(Sing, 8.6, 0., 1), S::Do(Sit, 3.)]);
            }
            (FoxScene::Yarn, _) => {
                // Up to his counter, a bow, a dash; he does not think it funny.
                if let Some(cat) = self.fox_cat() {
                    let near = ahead(cat, toward(cat, here), 2.1);
                    if let Some(near) = self.fox_ground().near(near, 1.5) {
                        let a = toward(near, cat);
                        out.extend([S::Look(FoxEye::Cat), S::Go(FOX_TROT, ahead(near, a + 180., 1.5)), S::Go(FOX_STALK, near), S::Face(Paw, 1.2, a, 1), S::Face(Bow, 1.8, a, 1), S::Tease]);
                        if let Some(to) = self.fox_away(cat, 4., 7.) {
                            out.extend([S::Go(FOX_RUN, to), S::Face(Bow, 1.6, toward(to, cat), 1), S::Face(Sit, 4., toward(to, cat), 1)]);
                        }
                    }
                }
            }
            (FoxScene::Back, _) => {
                if let Some(cat) = self.fox_cat() {
                    if let Some(to) = self.fox_ground().near(ahead(cat, toward(cat, here), 0.95), 1.2) {
                        let a = toward(cat, to);
                        out.extend([S::Look(FoxEye::Cat), S::Go(FOX_WALK, to), S::Look(FoxEye::Nothing), S::Face(Sit, 6., a, 1), S::Do(Lie, 26. + 20. * long), S::Do(Stretch, 3.)]);
                    }
                }
            }
            (FoxScene::Stroll, _) => {
                self.fox.eye = FoxEye::Nothing;
                let haunt = FOX_HAUNTS[(self.fox.pick() * FOX_HAUNTS.len() as f32) as usize % FOX_HAUNTS.len()];
                let (dx, dz) = (self.fox.between(-3., 3.), self.fox.between(-3., 3.));
                if let Some(to) = self.fox_ground().near([haunt[0] + dx, haunt[1] + dz], 3.) {
                    let gait = if self.fox.mood.playful > 0.55 && self.fox_ground().kind(to) & FOX_DEEP != 0 { FOX_BOUND } else { FOX_TROT };
                    out.extend([S::Go(gait, to), S::Do(if long < 0.5 { Paw } else { Stand }, 1.6 + long)]);
                }
            }
            _ => {
                let m = self.fox.mood;
                let coat = self.fox.coat;
                let some = [(Shake, 1.5, 0.3 + coat / 40.), (Sniff, 2.6, 1.), (Sit, 4.5, 1.), (Stretch, 3., 0.4), (Yawn, 2.2, 0.15 + m.sleepy), (Roll, 3.4, 0.9 * m.playful), (Dig, 2.2, 0.6 * m.curious), (Scratch, 2.4, 0.4), (Chase, 0., 0.7 * m.playful), (Lie, 7., 0.2 + m.sleepy), (Tilt, 3., 0.3)];
                let mut left = some.iter().map(|s| s.2).sum::<f32>() * self.fox.pick();
                let mut act = some[0];
                for s in some {
                    act = s;
                    left -= s.2;
                    if left < 0. {
                        break;
                    }
                }
                match act.0 {
                    Chase => out.extend([S::Spin(side * (720. + 300. * long)), S::Do(Stand, 0.6), S::Face(Shame, 4., yaw + 40., side as i8)]),
                    Roll => out.extend([S::Do(Roll, 3.4), S::Do(Shake, 1.5)]),
                    Dig => out.extend([S::Do(Sniff, 1.6), S::Do(Dig, 2.2), S::Do(Stand, 0.8)]),
                    a => out.push(S::Do(a, act.1 + long)),
                }
            }
        }
        if out.is_empty() {
            out.push(S::Do(Sit, 2.5 + 2. * long));
        }
        if scene == FoxScene::Feed {
            return self.fox_now(out);
        }
        self.fox.steps = out.into();
    }

    /// A place to look from: beside something, at that distance.
    fn fox_perch(&mut self, about: FoxSpot, least: f32, most: f32) -> Option<FoxSpot> {
        let (here, _, _) = self.fox.plan.at(self.tick);
        let tries: Vec<(f32, f32)> = (0..30).map(|_| (self.fox.pick(), self.fox.pick())).collect();
        let g = self.fox_ground();
        tries.into_iter().map(|(a, r)| cm(ahead(about, a * 360., least + (most - least) * r))).filter(|p| g.open(*p) && g.kind(*p) & (FOX_RAIL | FOX_ICE) == 0).max_by(|a, b| {
            let score = |p: &FoxSpot| if g.kind(*p) & FOX_EDGE != 0 { 2.5 } else { 0. } - 0.3 * far(*p, here) + if g.clear(*p, about) { 1. } else { 0. };
            score(a).total_cmp(&score(b))
        })
    }
    /// Deep, untrodden snow at that distance.
    fn fox_deep(&mut self, about: FoxSpot, least: f32, most: f32) -> Option<FoxSpot> {
        let (here, _, _) = self.fox.plan.at(self.tick);
        let tries: Vec<(f32, f32)> = (0..60).map(|_| (self.fox.pick(), self.fox.pick())).collect();
        let g = self.fox_ground();
        tries.into_iter().map(|(a, r)| cm(ahead(about, a * 360., least + (most - least) * r))).filter(|p| g.kind(*p) & (FOX_DEEP | FOX_RAIL | FOX_ICE) == FOX_DEEP).min_by(|a, b| far(*a, here).total_cmp(&far(*b, here)))
    }
    /// Two banks of the pond with ice between.
    fn fox_ice(&mut self) -> Option<(FoxSpot, FoxSpot)> {
        let (here, _, _) = self.fox.plan.at(self.tick);
        let ice = self.map.ice.first()?;
        let n = ice.outline.len() as f32;
        let c = ice.outline.iter().fold([0., 0.], |s, p| [s[0] + p[0] / n, s[1] + p[1] / n]);
        let a = toward(c, here) + self.fox.between(-40., 40.);
        let g = self.fox_ground();
        let bank = |yaw: f32| (4..40).map(|k| ahead(c, yaw, 0.5 * k as f32)).find(|p| g.kind(*p) & (FOX_ICE | FOX_OPEN) == FOX_OPEN);
        Some((bank(a)?, bank(a + 180.)?))
    }
    /// Where the market's cat is, when he is out of doors.
    fn fox_cat(&self) -> Option<FoxSpot> {
        let frame = CatFrame::for_room(self)?;
        let at = self.festive.cat.roam?.sample(self.festive.cat.now(self.tick)).0;
        Some(self.fox_spot(frame.centre + frame.right * at.x + frame.forward * at.z))
    }
}
/// Where her walks take her: the courtyard, the den, the market, the pond, the forest's edge, the station.
const FOX_HAUNTS: [FoxSpot; 9] = [[6.7, -19.4], [-7.5, -21.], [0., -17.], [15.5, -22.], [16.5, -28.], [1.5, -43.2], [-19., -34.], [30., -40.], [-19., -16.5]];

fn fox_named(name: &str) -> Option<FoxScene> {
    use FoxScene::*;
    [Watch, Circle, Visit, Feed, Beside, Present, Mouse, Theft, Yarn, Back, Nap, Pond, Idle, Sing, Gaze, Stroll, Play].into_iter().find(|s| format!("{s:?}").to_lowercase() == name)
}
/// For the stand and for films: `RED_FOX=mouse` makes every decision this scene.
fn fox_ordered() -> Option<FoxScene> {
    static ORDER: std::sync::OnceLock<Option<FoxScene>> = std::sync::OnceLock::new();
    *ORDER.get_or_init(|| fox_named(&std::env::var("RED_FOX").ok()?))
}
