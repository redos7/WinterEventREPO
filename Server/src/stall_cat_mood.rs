// What the kitten feels, remembers and does next.

// The names match StallCatRoute.Activity.
#[derive(Clone, Copy, Debug, PartialEq, Eq, PartialOrd, Ord, Serialize)]
enum CatAct {
    Blanket,
    Sniff,
    Greet,
    Wash,
    Look,
    Bell,
    Loaf,
    Stretch,
    Dig,
    Scratch,
    Shake,
    Flick,
    Swat,
    Stalk,
    Watch,
    Doze,
    Sneeze,
    Groom,
    Roll,
    Spin,
    Rise,
    Fetch,
    Offer,
    Hop,
}

#[derive(Clone, Copy, Debug)]
struct CatMood {
    at: u64,
    energy: f32,
    trust: f32,
    play: f32,
    fear: f32,
    snow: f32, // Snow in the coat, from none to soaked.
}
impl Default for CatMood {
    fn default() -> Self {
        Self { at: 0, energy: 0.7, trust: 0., play: 0.35, fear: 0., snow: 0. }
    }
}
impl CatMood {
    // `effort` is the energy gained or spent each second.
    fn advance(&mut self, time: u64, effort: f32) {
        let dt = time.saturating_sub(self.at) as f32 / TICK_HZ as f32;
        self.at = time;
        let fade = |value: &mut f32, seconds: f32| *value *= (-dt / seconds).exp();
        fade(&mut self.trust, 240.);
        fade(&mut self.fear, 13.);
        fade(&mut self.snow, 90.);
        self.play = (self.play + dt * 0.006 * (0.4 + 0.6 * self.energy)).min(1.);
        self.energy = (self.energy + dt * effort).clamp(0., 1.);
    }
    fn startle(&mut self, fear: f32) {
        self.fear = (self.fear + fear).min(1.);
        self.trust = (self.trust - 0.14 * fear).max(-1.);
    }
    fn warm(&mut self, trust: f32) {
        self.trust = (self.trust + trust).min(1.);
        self.fear *= 0.4;
    }
    fn temper(&self) -> [i8; 4] {
        [self.energy, self.trust, self.play, self.fear].map(|v| (v * 100.).round() as i8)
    }
}

// How the room carries out a habit: its mode for older clients, the
// shortest time in seconds and how much longer it may take.
fn cat_habit(act: CatAct) -> (CatIntent, f64, f64) {
    use CatAct::*;
    match act {
        Sniff => (CatIntent::Sniff, 2.1, 3.2),
        Dig => (CatIntent::Sniff, 2., 1.5),
        Stalk => (CatIntent::Pounce, 2.5, 0.9),
        Look => (CatIntent::Rest, 0.95, 0.6),
        Greet => (CatIntent::Rest, 2.4, 3.2),
        Wash => (CatIntent::Rest, 4.2, 3.4),
        Loaf => (CatIntent::Rest, 6., 8.),
        Stretch => (CatIntent::Rest, 2.4, 0.5),
        Scratch => (CatIntent::Rest, 2.6, 1.2),
        Shake => (CatIntent::Rest, 1.3, 0.2),
        Flick => (CatIntent::Rest, 1.4, 0.4),
        Swat => (CatIntent::Rest, 2.4, 1.2),
        Watch => (CatIntent::Rest, 3.2, 3.2),
        Doze => (CatIntent::Rest, 5., 6.),
        Sneeze => (CatIntent::Rest, 1.5, 0.4),
        Groom => (CatIntent::Rest, 3.4, 2.6),
        Roll => (CatIntent::Rest, 4.6, 2.4),
        Spin => (CatIntent::Rest, 1.2, 0.6),
        Rise => (CatIntent::Rest, 2.4, 1.4),
        Offer => (CatIntent::Rest, 5., 2.),
        // Only ever on the move or indoors.
        Fetch | Hop | Blanket | Bell => (CatIntent::Rest, 4., 2.),
    }
}

// How much likelier one habit makes the next.
fn cat_leads(last: Option<CatAct>, next: CatAct) -> f32 {
    use CatAct::*;
    let Some(last) = last else { return 1. };
    match (last, next) {
        (Dig, Sneeze) | (Loaf | Doze, Stretch) => 6.,
        (Roll, Shake) => 5.,
        (Sniff, Sneeze) => 4.,
        (Dig | Stalk, Shake) | (Dig, Flick) => 3.,
        (Scratch, Shake) | (Doze, Loaf) => 2.5,
        (Stalk, Wash) | (Wash, Groom) => 2.2,
        (Spin, Wash | Look) | (Sneeze, Wash | Shake) | (Watch, Stalk) => 2.,
        (Sniff, Dig) | (Groom, Wash) => 1.8,
        (Watch, Swat) | (Swat, Stalk) => 1.6,
        (Stalk | Loaf | Doze | Stretch, Look) | (Roll, Stretch) | (Spin, Greet) | (Stretch, Scratch) => 1.5,
        _ => 1.,
    }
}

impl CatPath {
    fn face(&mut self, toward: Vector) {
        let at = cat_flat(self.from);
        let turn = cat_angle((toward.x - at.x).atan2(toward.z - at.z).to_degrees() - self.yaw);
        self.heading = self.yaw + turn;
        self.turn = if turn.abs() < 4. { 0 } else { crate::ticks(0.09 + turn.abs() as f64 / 300.) };
    }

    // `length` picks a duration between the shortest and the longest.
    fn stop(act: CatAct, time: u64, at: Vector, yaw: f32, side: f32, beat: f32, length: f64) -> Self {
        let (mode, least, more) = cat_habit(act);
        let mut path = Self::new(mode, time, at, yaw, at, 0., false, &[]);
        path.span = crate::ticks(least + more * length);
        (path.act, path.side, path.beat) = (act, side, beat);
        path
    }
}

impl CatMemory {
    fn bond(&self, actor: i32) -> f32 {
        self.bonds.iter().find(|b| b.0 == actor).map_or(0., |b| b.1)
    }

    // Remember sixteen guests, forgetting whoever mattered least.
    fn befriend(&mut self, actor: i32, change: f32) {
        if actor == 0 {
            return;
        }
        if let Some(b) = self.bonds.iter_mut().find(|b| b.0 == actor) {
            b.1 = (b.1 + change).clamp(-1., 1.);
            return;
        }
        if self.bonds.len() == 16 {
            let least = (0..16).min_by(|&a, &b| self.bonds[a].1.abs().total_cmp(&self.bonds[b].1.abs())).unwrap();
            self.bonds.swap_remove(least);
        }
        self.bonds.push((actor, change.clamp(-1., 1.)));
    }

    // A weighted draw. What the cat did last is out, and the two habits
    // before that are unlikely.
    fn draw(&mut self, options: &[(CatAct, f32)]) -> CatAct {
        let weigh = |&(act, weight): &(CatAct, f32)| match self.recent.iter().position(|r| *r == Some(act)) {
            Some(0) => 0.,
            Some(_) => weight * 0.3,
            None => weight,
        };
        let mut left = options.iter().map(weigh).sum::<f32>();
        let weights: Vec<_> = options.iter().map(weigh).collect();
        left *= self.pick();
        let mut act = options[0].0;
        for (option, weight) in options.iter().zip(weights) {
            if weight > 0. {
                act = option.0;
                left -= weight;
                if left < 0. {
                    break;
                }
            }
        }
        self.did(act);
        act
    }

    fn did(&mut self, act: CatAct) {
        self.recent = [Some(act), self.recent[0], self.recent[1]];
    }

    fn habit(&mut self, company: bool, treats: bool) -> CatAct {
        use CatAct::*;
        let CatMood { energy, trust, play, fear, snow, .. } = self.mood;
        let ease = (1. - 1.6 * fear).max(0.); // Too wary to turn its back or lie down.
        let tired = (1. - energy).powi(2);
        let fond = trust.max(0.);
        let idle = ease * (1. - 0.7 * snow); // Not while its coat is full of snow.
        // Washing also settles the nerves once a fright has passed.
        let nerves = if (0.1..0.45).contains(&fear) { 3. } else { 1. };
        let with = |alone: f32, joined: f32| if company { joined } else { alone };
        let common = [
            (Look, 0.55 + 1.7 * fear),
            (Greet, (0.6 + 1.1 * tired + if company { 0.7 } else { 0. }) * ease),
            (Wash, (0.3 + 2.2 * snow) * ease * nerves),
            (Loaf, (0.06 + 1.9 * tired) * ease),
            (Scratch, 0.34 * ease),
            (Stretch, 0.3 * ease),
            (Shake, 0.08 + 2.2 * snow),
            (Flick, 0.2 + 1.3 * snow),
            (Swat, (0.12 + 0.6 * play) * ease),
            (Watch, with(0.3 + 0.25 * energy, 0.15) * idle),
            (Doze, with(1.5, 1.2) * tired * idle),
            (Sneeze, 0.05 + 0.35 * snow),
            (Groom, (with(0.28, 0.2) + 0.7 * snow) * ease * nerves),
            (Roll, with(0.35 * play + 0.2 * fond, 0.1 + 1.1 * fond) * idle),
            (Spin, with(0.45, 0.2) * play * energy * idle),
            (Rise, (with(0.22, 0.25 + 0.9 * fond) + if treats { 2.6 } else { 0. }) * idle),
        ];
        let last = self.recent[0];
        let led = |options: &[(CatAct, f32)]| options.iter().map(|&(act, w)| (act, w * cat_leads(last, act))).collect::<Vec<_>>();
        if company {
            return self.draw(&led(&common));
        }
        let alone = [
            (Sniff, 0.95 * (1. - 0.6 * fear)),
            (Dig, (0.2 + 0.7 * play) * (0.25 + 0.75 * energy) * ease),
            (Stalk, 1.3 * play * energy * ease),
        ];
        self.draw(&led(&[&common[..], &alone[..]].concat()))
    }

    fn stop(&mut self, act: CatAct, time: u64, at: Vector, yaw: f32, guest: Option<Vector>) -> CatPath {
        use CatAct::*;
        let side = if self.pick() < 0.5 { -1. } else { 1. };
        let beat = (self.pick() * 1000.).round() / 1000.;
        let length = self.pick() as f64;
        let mut path = CatPath::stop(act, time, at, yaw, side, beat, length);
        // Face a guest most of the time. Alone, something off to one side
        // catches its eye.
        let turn = match guest {
            Some(g) => cat_angle((g.x - at.x).atan2(g.z - at.z).to_degrees() - yaw).clamp(-120., 120.),
            None if matches!(act, Look | Stalk | Dig | Swat | Sniff) => side * (16. + 52. * self.pick()),
            None => 0.,
        };
        if turn.abs() > 12. && self.pick() < 0.6 {
            path.heading = yaw + turn;
            path.turn = crate::ticks(0.09 + turn.abs() as f64 / 300.);
        }
        if act == Spin {
            let round = 360. + 180. * self.pick();
            path.heading = yaw + side * round;
            path.turn = crate::ticks(round as f64 / 200.);
        }
        match act {
            Dig => self.mood.snow = (self.mood.snow + 0.3).min(1.),
            Stalk => {
                self.mood.snow = (self.mood.snow + 0.4).min(1.);
                self.mood.play *= 0.72;
            }
            Shake => self.mood.snow *= 0.4,
            Flick => self.mood.snow *= 0.7,
            Wash => self.mood.snow *= 0.15,
            Groom => self.mood.snow *= 0.4,
            Roll => {
                self.mood.snow = (self.mood.snow + 0.5).min(1.);
                self.mood.play *= 0.8;
            }
            Spin => {
                self.mood.play *= 0.75;
                self.mood.energy = (self.mood.energy - 0.04).max(0.);
            }
            _ => {}
        }
        path
    }

    // Time out on the snow, in seconds.
    fn outing(&mut self) -> f64 {
        (20. + 30. * self.mood.energy + 12. * self.mood.play + 20. * self.pick()) as f64
    }
}

// A stay on the stall's own furniture, or at one of the two ways onto the
// snow. The way in and the way out are fixed at the start, so every client
// turns the same way. An interruption changes the hold and stamps `made`.
#[derive(Clone, Copy, Debug, Serialize)]
struct CatStay {
    start: u64,
    made: u64,
    prev: i8, // -1 after arriving on foot.
    at: usize,
    next: usize,
    act: CatAct,
    hold: u64,
    travel: u64,
    side: f32,
    beat: f32,
}
impl Default for CatStay {
    fn default() -> Self {
        Self {
            start: 0,
            made: 0,
            prev: CAT_BELL as i8,
            at: CAT_BLANKET,
            next: CAT_APRON,
            act: CatAct::Blanket,
            hold: crate::ticks(10.),
            travel: cat_leg(CAT_BLANKET, CAT_APRON).unwrap(),
            side: -1.,
            beat: 0.5,
        }
    }
}
impl CatStay {
    fn end(&self) -> u64 {
        self.start + self.hold + self.travel
    }

    // An older client only knows the fixed route. Point it at this stop.
    fn house(&self) -> i64 {
        let before: u64 = cat_stops()[..self.at].iter().map(|s| crate::ticks(s.hold + s.travel)).sum();
        self.start as i64 - before as i64
    }

    fn door(&self) -> bool {
        self.prev >= 0 && matches!(self.at, CAT_APRON | CAT_GATE)
    }
}

// Stops of StallCat.json. The counter and the room behind it appear twice.
const CAT_BLANKET: usize = 0;
const CAT_APRON: usize = 1;
const CAT_GATE: usize = 2;
const CAT_COUNTER: usize = 3;
const CAT_ROOM: usize = 4;
const CAT_TILL: usize = 5;
const CAT_ROOM_BACK: usize = 6;
const CAT_COUNTER_BACK: usize = 7;
const CAT_SHELF: usize = 8;
const CAT_BELL: usize = 9;

fn cat_place(stop: usize) -> usize {
    match stop {
        CAT_ROOM_BACK => CAT_ROOM,
        CAT_COUNTER_BACK => CAT_COUNTER,
        _ => stop,
    }
}

// Each leg of the route has clearance both ways, along the same curve.
fn cat_leg(a: usize, b: usize) -> Option<u64> {
    let stops = cat_stops();
    let ends = [cat_place(a), cat_place(b)];
    (0..stops.len())
        .find(|&i| {
            let leg = [cat_place(i), cat_place((i + 1) % stops.len())];
            leg == ends || leg == [ends[1], ends[0]]
        })
        .map(|i| crate::ticks(stops[i].travel))
}

// What the cat can see of the shop when it has to choose.
#[derive(Clone, Copy, Default)]
struct CatScene {
    waiting: bool,  // A quiet guest in front of the counter.
    portrait: bool, // Somebody in the photo booth.
    blocked: bool,  // No room to land in front of the counter.
}

impl StallCat {
    fn now(&self, tick: u64) -> u64 {
        tick.max(self.until) - self.delay
    }

    // Energy gained or spent in a second.
    fn effort(&self) -> f32 {
        let Some(path) = self.roam else {
            return match self.stay.act {
                CatAct::Blanket => 0.045,
                CatAct::Loaf => 0.014,
                CatAct::Doze => 0.01,
                _ => -0.004,
            };
        };
        match path.mode {
            CatIntent::Pounce => -0.015,
            CatIntent::Rest if path.act == CatAct::Loaf => 0.014,
            CatIntent::Rest if path.act == CatAct::Doze => 0.01,
            CatIntent::Rest | CatIntent::Sniff => -0.003,
            _ => {
                let pace = cat_flat(path.from).distance(cat_flat(path.to)) / path.span as f32 * TICK_HZ as f32;
                -0.006 - 0.024 * ((pace - 0.95) / 0.65).clamp(0., 1.)
            }
        }
    }

    fn settle(&mut self, stay: CatStay) {
        self.stay = stay;
        self.house = stay.house();
    }

    fn come_in(&mut self, time: u64) {
        let (at, next) = if self.memory.bed { (CAT_APRON, CAT_BLANKET) } else { (CAT_GATE, CAT_COUNTER) };
        self.roam = None;
        self.memory.bed = false;
        self.memory.gift = None;
        self.stay = CatStay {
            start: time,
            made: time,
            prev: -1,
            at,
            next,
            act: CatAct::Look,
            hold: crate::ticks(2.16),
            travel: cat_leg(at, next).unwrap(),
            side: 1.,
            beat: 0.5,
        };
        // Older clients resume their counter approach at 18.3 s.
        self.house = time as i64 - crate::ticks(18.3) as i64;
    }

    // Choose the next stop as the cat lands on this one.
    fn land(&mut self, start: u64, scene: CatScene) {
        use CatAct::*;
        let from = self.stay;
        let m = &mut self.memory;
        let CatMood { energy, trust, play, fear, snow, .. } = m.mood;
        let tired = 1. - energy;
        let place = cat_place(from.next);
        let mut at = place;
        let (act, next, hold) = match place {
            CAT_BLANKET => {
                if fear < 0.3 && m.pick() < 0.12 + 1.3 * tired {
                    (Blanket, CAT_APRON, 8.5 + 14. * tired + 5. * m.pick())
                } else {
                    (Loaf, CAT_APRON, 5. + 7. * m.pick())
                }
            }
            CAT_APRON | CAT_GATE => {
                let act = if m.pick() < 0.3 + fear { Look } else { Sniff };
                (act, if place == CAT_APRON { CAT_GATE } else { CAT_APRON }, 2.4)
            }
            CAT_ROOM => {
                if cat_place(from.at) == CAT_COUNTER && m.pick() < 0.62 {
                    (Look, CAT_TILL, 1.4 + 0.8 * m.pick())
                } else {
                    at = CAT_ROOM_BACK;
                    (Look, CAT_COUNTER, 1.5 + (1.8 + 3. * fear) * m.pick())
                }
            }
            CAT_TILL => (Sniff, CAT_ROOM, 2. + 2.6 * m.pick()),
            CAT_SHELF => (Look, CAT_BELL, 0.76),
            CAT_BELL => {
                m.mood.play *= 0.8;
                m.rang = start;
                (Bell, CAT_BLANKET, 4.4 + 1.4 * m.pick())
            }
            _ => {
                let ease = (1. - 1.6 * fear).max(0.);
                let social = if scene.waiting { 1.2 + trust } else { 0. };
                let act = m.draw(&[
                    (Look, 0.35 + fear + 0.3 * play),
                    (Greet, 0.6 + social),
                    (Wash, (0.6 + 1.6 * snow) * ease),
                    (Loaf, (0.15 + 1.4 * tired) * ease),
                    (Watch, 0.3 * ease),
                    (Doze, 0.9 * tired * ease),
                    (Groom, (0.25 + 0.8 * snow) * ease),
                ]);
                at = if act == Wash { CAT_COUNTER } else { CAT_COUNTER_BACK };
                // The bell is dull for two minutes after a tap, and there is
                // little point in going straight back behind the counter.
                let bell = start.saturating_sub(m.rang) as f32 / crate::ticks(120.) as f32;
                let inside = if cat_place(from.at) == CAT_ROOM { 0.15 } else { 1. };
                let mut weigh = |next: usize, weight: f32| (next, weight * m.pick());
                let ways = [
                    weigh(CAT_ROOM, (0.6 + 1.5 * fear) * inside),
                    weigh(CAT_SHELF, (0.4 + 0.4 * play + 0.7 * tired) * bell.min(1.)),
                    weigh(CAT_GATE, if scene.blocked { 0. } else if scene.portrait { 50. } else { (0.45 + 0.9 * play * energy) * ease }),
                ];
                let next = ways.into_iter().max_by(|a, b| a.1.total_cmp(&b.1)).unwrap().0;
                let hold = match act {
                    Wash => 5.4 + 3. * m.pick(),
                    Loaf => 6.5 + (3. + 9. * tired) * m.pick(),
                    Look => 2.8 + 2.4 * m.pick(),
                    Doze => 6. + 9. * tired * m.pick(),
                    _ => 3.8 + 4.6 * m.pick(),
                };
                match act {
                    Wash => m.mood.snow *= 0.15,
                    Groom => m.mood.snow *= 0.4,
                    _ => {}
                }
                (act, next, hold)
            }
        };
        let side = if m.pick() < 0.5 { -1. } else { 1. };
        let beat = (m.pick() * 1000.).round() / 1000.;
        self.settle(CatStay {
            start,
            made: start,
            prev: from.at as i8,
            at,
            next,
            act,
            hold: crate::ticks(hold as f64),
            travel: cat_leg(place, next).unwrap(),
            side,
            beat,
        });
    }

    // Get up from the blanket, leaving time to uncurl and stretch.
    fn wake(&mut self, time: u64) -> bool {
        let s = &mut self.stay;
        let age = time.saturating_sub(s.start);
        if s.at != CAT_BLANKET || age <= crate::ticks(1.5) || s.hold <= age + crate::ticks(3.5) {
            return false;
        }
        s.hold = age + crate::ticks(1.88);
        s.made = time;
        // The fixed route reaches its own wake-up at 8.12 s.
        self.house = time as i64 - crate::ticks(8.12) as i64;
        true
    }

    // Leave the counter early. The cat needs 1.6 seconds to stand and turn,
    // so ignore this while it is still arriving.
    fn leave(&mut self, time: u64, next: usize) -> bool {
        let s = &mut self.stay;
        let age = time.saturating_sub(s.start);
        if cat_place(s.at) != CAT_COUNTER || age < crate::ticks(1.1) || s.hold < age + crate::ticks(1.7) {
            return false;
        }
        s.next = next;
        s.travel = cat_leg(s.at, s.next).unwrap();
        s.hold = age + crate::ticks(1.6);
        s.made = time;
        true
    }

    fn startle(&mut self, tick: u64, from: Vector, fear: f32) {
        let time = self.now(tick);
        self.memory.mood.startle(fear);
        if self.roam.is_some() {
            self.memory.scare = Some(from);
            self.memory.next = 0;
        } else if fear > 0.25 && !self.wake(time) {
            self.leave(time, CAT_ROOM);
        }
        self.temper = self.memory.mood.temper();
    }

    fn whereabouts(&self, tick: u64) -> Vector {
        let time = self.now(tick);
        match self.roam {
            Some(path) => path.sample(time).0,
            None => Vector::from_array(cat_stops()[self.stay.at].at),
        }
    }
}

impl Room {
    fn step_cat_indoors(&mut self, frame: &CatFrame, time: u64, portrait: bool) {
        let stay = self.festive.cat.stay;
        let age = time.saturating_sub(stay.start);
        let left = stay.hold.saturating_sub(age);
        let counter = cat_point(0., -1.105);
        let gate = cat_point(-0.04, -2.28);
        let waiting = |r: &Self| r.cat_visitor(frame, counter, 0, false, None).is_some_and(|g| {
            g.at.z < counter.z && g.at.distance(counter) < 1.55 && g.velocity.length() < 0.4 && r.festive.cat.memory.bond(g.id) > -0.3
        });
        let blocked = |r: &Self| r.cat_obstacles(frame, -1).iter().any(|o| o.at.distance(gate) < o.radius + 0.12);
        let mut changed = false;
        if time >= stay.end() {
            let scene = CatScene { waiting: waiting(self), portrait, blocked: blocked(self) };
            let seed = self.epoch ^ self.tick;
            let cat = &mut self.festive.cat;
            if cat.memory.seed == 0 {
                cat.memory.seed = seed;
            }
            // Keep the beat of the route unless the room has been asleep.
            cat.land(if time < stay.end() + crate::ticks(1.) { stay.end() } else { time }, scene);
            changed = true;
        } else if stay.door() && age >= crate::ticks(0.98) {
            let cat = &mut self.festive.cat;
            cat.memory.seed ^= self.epoch ^ self.tick;
            let spot = &cat_stops()[stay.at];
            let length = cat.memory.pick() as f64;
            cat.roam = Some(CatPath::stop(stay.act, time, cat_point(spot.at[0], spot.at[2]), spot.yaw, stay.side, stay.beat, length));
            cat.memory.home = time + crate::ticks(cat.memory.outing());
            cat.memory.bored = time + crate::ticks(7.);
            cat.memory.chain = 0;
            cat.memory.did(stay.act);
            changed = true;
        } else if stay.at == CAT_BLANKET {
            // A quiet observer can watch the nap. Wake for a close footstep,
            // a fast approach or a moving ball.
            let bed = cat_point(-1.90, -0.88);
            let rushed = self.cat_visitor(frame, bed, 0, false, None).is_some_and(|g| {
                let offset = bed - g.at;
                let range = offset.length();
                range < 0.85 || (range < 2.8 && g.velocity.dot(offset) > 1.6 * range)
            });
            if portrait || rushed || self.cat_ball(frame, bed, -1).is_some() {
                changed = self.festive.cat.wake(time);
            }
        } else if cat_place(stay.at) == CAT_COUNTER && stay.prev >= 0 {
            if portrait && stay.next != CAT_GATE && !blocked(self) {
                changed = self.festive.cat.leave(time, CAT_GATE);
            } else if (crate::ticks(1.7)..crate::ticks(2.3)).contains(&left) {
                let trust = self.festive.cat.memory.mood.trust;
                if !portrait && waiting(self) && age < crate::ticks((22. + 14. * trust) as f64) {
                    // Keep a quiet guest company a little longer.
                    let cat = &mut self.festive.cat;
                    cat.stay.hold += crate::ticks(3.2 + 2.8 * cat.memory.pick() as f64);
                    cat.stay.made = time;
                    if !matches!(stay.act, CatAct::Greet | CatAct::Loaf) {
                        cat.stay.act = CatAct::Greet;
                    }
                    cat.memory.mood.warm(0.02);
                    changed = true;
                } else if stay.next == CAT_GATE && blocked(self) {
                    // Somebody stepped onto the landing spot.
                    changed = self.festive.cat.leave(time, CAT_ROOM);
                }
            }
        }
        let cat = &mut self.festive.cat;
        if changed {
            cat.temper = cat.memory.mood.temper();
            self.revision += 1;
        }
        let end = cat.stay.end().saturating_sub(time).max(1);
        cat.memory.next = self.tick + end.min(crate::ticks(0.1));
    }

    // `loud` is the fright at arm's length. It carries nine metres.
    fn cat_hears(&mut self, at: Vector, loud: f32) {
        let Some(frame) = CatFrame::for_room(self) else { return };
        let from = frame.ground(at);
        let fear = loud * (1.2 - self.festive.cat.whereabouts(self.tick).distance(from) / 7.5).clamp(0., 1.);
        if fear > 0.05 {
            self.festive.cat.startle(self.tick, from, fear);
            self.revision += 1;
        }
    }

    // A snowball breaking on or beside the cat, and who threw it.
    fn cat_snowed(&mut self, at: Vector, by: i32) {
        let Some(frame) = CatFrame::for_room(self) else { return };
        let height = at.y - frame.centre.y;
        let from = frame.ground(at);
        let cat = &mut self.festive.cat;
        let spot = cat.whereabouts(self.tick);
        if spot.z > 0. || !(-0.1..0.7).contains(&(height - spot.y)) || cat_flat(cat_pair(spot)).distance(from) > 0.55 {
            return;
        }
        cat.memory.mood.snow = 1.;
        cat.memory.befriend(by, -0.35);
        cat.startle(self.tick, from, 0.5);
        self.revision += 1;
    }
}

#[cfg(test)]
mod stall_cat_tests_mood {
    use super::*;
    use std::collections::{BTreeMap, BTreeSet};
    use CatIntent::*;

    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("moods".into(), map, 23).unwrap();
        r.open = true;
        r.join(1, "Guest".into()).unwrap();
        r
    }
    fn stand(r: &mut Room, actor: i32, at: Vector, velocity: Vector) {
        let f = CatFrame::for_room(r).unwrap();
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(f.centre + f.right * at.x + f.forward * at.z + Vector::Y * 0.8, true);
        r.physics.bodies[body].set_linvel(f.right * velocity.x + f.forward * velocity.z, true);
    }
    fn tally(m: &mut CatMemory, company: bool) -> BTreeMap<CatAct, usize> {
        let mut seen = BTreeMap::new();
        for _ in 0..4000 {
            *seen.entry(m.habit(company, false)).or_default() += 1;
        }
        seen
    }
    fn share(seen: &BTreeMap<CatAct, usize>, acts: &[CatAct]) -> f32 {
        acts.iter().filter_map(|a| seen.get(a)).sum::<usize>() as f32 / 4000.
    }

    #[test]
    fn a_nap_restores_the_energy_that_running_spends() {
        let mut m = CatMood::default();
        let fresh = m.energy;
        m.advance(crate::ticks(20.), -0.03);
        assert!(m.energy < fresh - 0.4);
        m.advance(crate::ticks(40.), 0.04);
        assert!(m.energy > fresh);
    }

    #[test]
    fn a_quiet_spell_calms_the_cat_and_makes_it_want_to_play() {
        let mut m = CatMood { trust: 0.8, fear: 1., ..Default::default() };
        let bored = m.play;
        m.advance(crate::ticks(60.), 0.);
        assert!(m.fear < 0.05 && m.play > bored + 0.1);
        assert!(m.trust > 0.4 && m.trust < 0.8);
        assert_eq!(m.temper()[1], (m.trust * 100.).round() as i8);
        assert!(m.temper()[3] < 5);
    }

    #[test]
    fn habits_never_repeat_back_to_back() {
        let mut m = CatMemory::default();
        for company in [false, true] {
            let mut last = None;
            for _ in 0..3000 {
                let next = Some(m.habit(company, false));
                assert_ne!(next, last);
                last = next;
            }
        }
        // Nor after a walk, or after what it began on the step.
        let mut last = None;
        for path in alone(20).1 {
            if path.mode == Home {
                last = None;
            } else if path.from == path.to {
                assert_ne!(Some(path.act), last, "{path:?}");
                last = Some(path.act);
            }
        }
    }

    #[test]
    fn outdoor_habits_are_many_and_none_dominates() {
        let seen = tally(&mut CatMemory::default(), false);
        assert_eq!(seen.len(), 19, "{seen:?}");
        assert!(seen.values().all(|&n| n < 1000), "{seen:?}");
    }

    #[test]
    fn mood_decides_what_the_cat_would_rather_do() {
        use CatAct::*;
        let with = |change: fn(&mut CatMood)| {
            let mut m = CatMemory::default();
            change(&mut m.mood);
            tally(&mut m, false)
        };
        let tired = with(|m| m.energy = 0.05);
        let lively = with(|m| (m.energy, m.play) = (1., 1.));
        let snowy = with(|m| m.snow = 1.);
        let wary = with(|m| m.fear = 0.9);
        assert!(share(&tired, &[Loaf, Greet]) > 2. * share(&lively, &[Loaf, Greet]), "{tired:?} {lively:?}");
        assert!(share(&lively, &[Stalk, Dig, Swat]) > 2. * share(&tired, &[Stalk, Dig, Swat]), "{tired:?} {lively:?}");
        assert!(share(&snowy, &[Shake, Flick, Wash, Groom]) > 0.5, "{snowy:?}");
        assert!(share(&wary, &[Look]) > 0.3 && share(&wary, &[Loaf, Scratch, Stalk]) < 0.05, "{wary:?}");
    }

    #[test]
    fn company_keeps_the_cat_to_what_a_guest_can_join() {
        use CatAct::*;
        let seen = tally(&mut CatMemory::default(), true);
        assert!(seen.keys().all(|a| cat_habit(*a).0 == Rest), "{seen:?}");
        assert!(seen.contains_key(&Greet) && !seen.contains_key(&Stalk));
    }

    #[test]
    fn one_thing_leads_to_another() {
        use CatAct::*;
        let share = |last: CatAct, next: CatAct| {
            let mut m = CatMemory::default();
            (m.mood.snow, m.mood.play, m.mood.energy) = (0.2, 0.5, 0.6);
            (0..4000).filter(|_| {
                m.recent = [Some(last), None, None];
                m.habit(false, false) == next
            }).count()
        };
        for (last, next) in [(Dig, Sneeze), (Doze, Stretch), (Roll, Shake), (Wash, Groom)] {
            let (led, plain) = (share(last, next), share(Flick, next));
            assert!(led as f32 > 1.6 * plain as f32, "{next:?} {led} times after {last:?}, {plain} after a flick");
        }
    }

    #[test]
    fn treats_bring_the_cat_up_on_its_hind_legs() {
        let rises = |treats| {
            let mut m = CatMemory::default();
            (0..4000).filter(|_| m.habit(true, treats) == CatAct::Rise).count()
        };
        assert!(rises(true) > 2 * rises(false), "{} and {}", rises(true), rises(false));
    }

    #[test]
    fn a_cat_chases_its_tail_all_the_way_round() {
        let mut m = CatMemory::default();
        for _ in 0..40 {
            let p = m.stop(CatAct::Spin, 100, cat_point(0., -4.), 170., None);
            let (mut last, mut round) = (p.yaw, 0.);
            for time in 101..=p.end() {
                let (at, yaw) = p.sample(time);
                let step = (yaw - last) * p.side;
                assert!((-0.01..6.1).contains(&step), "{step} degrees in a tick");
                assert!(at.distance(cat_point(0., -4.)) < 1e-4);
                (last, round) = (yaw, round + step);
                assert!(!p.playable(time) || time >= p.start + p.turn);
            }
            assert!((359.9..541.).contains(&round), "{round}");
        }
        let roll = m.stop(CatAct::Roll, 100, cat_point(0., -4.), 0., None);
        assert!((100..roll.end()).all(|t| !roll.playable(t)));
    }

    #[test]
    fn old_haunts_can_be_reached() {
        for haunt in cat_haunts() {
            for x in [-0.15, 0., 0.15] {
                assert!(cat_safe(haunt.at + cat_point(x, 0.) - cat_point(0., 0.)), "{:?}", haunt.act);
            }
        }
        let (_, paths) = alone(40);
        for haunt in cat_haunts() {
            assert!(paths.iter().any(|p| p.act == haunt.act && cat_flat(p.from).distance(haunt.at) < 0.3), "never went to {:?}", haunt.act);
        }
    }

    // Some time alone. Collect where the cat went and what it did there.
    fn alone(minutes: u64) -> (Vec<CatStay>, Vec<CatPath>) {
        let mut r = room();
        let (mut stays, mut paths): (Vec<CatStay>, Vec<CatPath>) = (vec![r.festive.cat.stay], vec![]);
        for tick in 1..minutes * crate::ticks(60.) {
            r.tick = tick;
            r.step_stall_cat();
            let cat = &r.festive.cat;
            if cat.stay.start != stays.last().unwrap().start {
                stays.push(cat.stay);
            }
            if let Some(path) = cat.roam.filter(|p| paths.last().is_none_or(|l| l.start != p.start)) {
                paths.push(path);
            }
        }
        (stays, paths)
    }

    #[test]
    fn the_cat_picks_a_different_way_through_the_stall_each_time() {
        let (stays, _) = alone(60);
        let mut exits: BTreeMap<usize, BTreeSet<usize>> = BTreeMap::new();
        let mut naps = BTreeSet::new();
        let mut tours = BTreeSet::new();
        let mut tour = vec![];
        for (a, b) in stays.iter().zip(&stays[1..]) {
            if b.prev >= 0 {
                assert_eq!(cat_place(a.next), cat_place(b.at), "{a:?} {b:?}");
                assert_eq!(b.prev as usize, a.at);
                assert_eq!(b.start, a.end());
                assert_eq!(Some(a.travel), cat_leg(a.at, a.next));
                exits.entry(cat_place(a.at)).or_default().insert(cat_place(a.next));
            } else {
                tours.insert(std::mem::take(&mut tour));
            }
            tour.push((cat_place(b.at), b.act));
            if b.act == CatAct::Blanket {
                naps.insert(b.hold / crate::ticks(1.));
            }
        }
        assert!(exits[&CAT_COUNTER].len() >= 3, "{exits:?}");
        assert!(exits[&CAT_ROOM].len() == 2, "{exits:?}");
        assert!(naps.len() >= 3, "{naps:?}");
        assert!(tours.len() >= 6, "{tours:?}");
    }

    #[test]
    fn stops_outdoors_use_both_paws_and_change_their_timing() {
        let (_, paths) = alone(20);
        let stops: Vec<_> = paths.iter().filter(|p| p.from == p.to && p.mode != Home).collect();
        assert!(stops.len() > 40);
        assert!(stops.iter().any(|p| p.side < 0.) && stops.iter().any(|p| p.side > 0.));
        let beats: BTreeSet<_> = stops.iter().map(|p| (p.beat * 20.) as i32).collect();
        assert!(beats.len() > 10);
        let kinds: BTreeSet<_> = stops.iter().map(|p| p.act).collect();
        assert!(kinds.len() >= 9, "{kinds:?}");
        // One thing can lead to another without a walk in between.
        assert!(paths.windows(2).any(|w| w[0].from == w[0].to && w[1].from == w[1].to));
    }

    #[test]
    fn a_tired_cat_heads_for_its_blanket_and_a_lively_one_for_the_counter() {
        for (energy, place) in [(0.05, CAT_BLANKET), (0.9, CAT_COUNTER)] {
            let mut cat = StallCat::default();
            let at = cat_point(-1., -3.);
            cat.memory.mood.energy = energy;
            cat.roam = Some(CatPath::new(Rest, 0, at, 0., at, 0., false, &[]));
            let mut time = cat.roam.unwrap().end();
            while cat.roam.is_some() {
                if let Some(path) = cat.decide(time, None, None, &[]) {
                    assert_eq!(path.mode, Home);
                    cat.roam = Some(path);
                }
                time += 1;
                assert!(time < crate::ticks(20.));
            }
            assert_eq!(cat.stay.next, place);
            assert_eq!(cat.stay.prev, -1);
        }
    }

    #[test]
    fn a_loud_bang_sends_the_cat_running_and_leaves_it_wary() {
        let mut r = room();
        stand(&mut r, 1, cat_point(3.2, 3.), Vector::ZERO);
        let at = cat_point(-1., -3.4);
        r.tick = crate::ticks(20.);
        r.festive.cat.memory.home = r.tick + crate::ticks(40.);
        r.festive.cat.roam = Some(CatPath::new(Rest, r.tick - 1, at, 0., at, 0., false, &[]));
        r.festive.cat.memory.mood.at = r.tick;
        let bang = cat_point(0., -3.4);
        let f = CatFrame::for_room(&r).unwrap();
        r.cat_hears(f.centre + f.right * bang.x + f.forward * bang.z, 0.9);
        r.step_stall_cat();
        let bolt = r.festive.cat.roam.unwrap();
        assert_eq!(bolt.mode, Explore);
        assert!(cat_flat(bolt.to).distance(bang) > at.distance(bang) + 0.8);
        assert!(at.distance(cat_flat(bolt.to)) / bolt.span as f32 * TICK_HZ as f32 > 1.2);
        assert!(r.festive.cat.temper[3] > 50);
        // Far away it only pricks up its ears.
        let mut quiet = room();
        quiet.festive.cat.roam = Some(CatPath::new(Rest, 0, at, 0., at, 0., false, &[]));
        quiet.cat_hears(f.centre + f.right * 30., 0.9);
        assert_eq!(quiet.festive.cat.memory.mood.fear, 0.);
    }

    #[test]
    fn a_bang_wakes_the_cat_and_sends_it_inside_from_the_counter() {
        let mut r = room();
        let f = CatFrame::for_room(&r).unwrap();
        r.tick = crate::ticks(3.);
        r.cat_hears(f.centre - f.forward * 3., 0.9);
        assert_eq!(r.festive.cat.stay.end() - r.tick, crate::ticks(1.88 + 0.56));
        let mut r = room();
        r.tick = crate::ticks(3.);
        r.festive.cat.stay = CatStay {
            prev: 2, at: CAT_COUNTER, next: CAT_GATE, act: CatAct::Greet, hold: crate::ticks(9.),
            travel: cat_leg(CAT_COUNTER, CAT_GATE).unwrap(), ..Default::default()
        };
        r.cat_hears(f.centre - f.forward * 3., 0.9);
        let s = r.festive.cat.stay;
        assert_eq!(cat_place(s.next), CAT_ROOM);
        assert_eq!((s.start, s.made), (0, r.tick));
        assert!(s.hold < crate::ticks(5.));
    }

    #[test]
    fn a_snowball_burst_on_the_cat_is_remembered_against_whoever_threw_it() {
        let mut r = room();
        let f = CatFrame::for_room(&r).unwrap();
        let at = cat_point(-1., -3.4);
        r.festive.cat.roam = Some(CatPath::new(Rest, 0, at, 0., at, 0., false, &[]));
        let world = f.centre + f.right * at.x + f.forward * at.z + Vector::Y * 0.2;
        r.snow_burst(world + f.right * 3., 0.1, 1, Vector::ZERO, vec![], 0);
        r.snow_by(1);
        assert_eq!(r.festive.cat.memory.bond(1), 0.);
        r.snow_burst(world, 0.1, 1, Vector::ZERO, vec![], 0);
        r.snow_by(1);
        let m = &r.festive.cat.memory;
        assert!(m.bond(1) < -0.25 && m.mood.fear > 0.3 && m.mood.snow > 0.5);
    }

    #[test]
    fn the_cat_seeks_out_who_feeds_it_and_gives_way_to_who_scares_it() {
        let at = cat_point(0., -3.4);
        let guest = CatVisitor { id: 7, at: at + Vector::X * 1.2, velocity: Vector::ZERO, right: Vector::Z, treats: false, idle: false };
        let go = |bond: f32| {
            let mut cat = StallCat::default();
            cat.memory.home = crate::ticks(60.);
            cat.memory.befriend(7, bond);
            cat.roam = Some(CatPath::new(Rest, 0, at, 90., at, 0., false, &[]));
            cat.decide(1, Some(guest), None, &[CatObstacle { at: guest.at, radius: 0.465, velocity: Vector::ZERO }]).unwrap()
        };
        assert_eq!(go(0.6).mode, Follow);
        let away = go(-0.6);
        assert_eq!(away.mode, Explore);
        assert!(cat_flat(away.to).distance(guest.at) > 1.7);
    }

    #[test]
    fn kindness_and_rough_handling_change_the_bond() {
        let mut r = room();
        let at = cat_point(0., -3.4);
        stand(&mut r, 1, at + Vector::Z * 0.6, Vector::ZERO);
        r.tick = crate::ticks(20.);
        r.festive.cat.roam = Some(CatPath::new(Rest, r.tick - 50, at, 0., at, 0., false, &[]));
        r.stock_up(1, BAG_TREAT, 1); r.goods_take(1, BAG_TREAT.into()).unwrap();
        r.visit_cat(1, CatVisit::Feed).unwrap();
        let fed = r.festive.cat.memory.bond(1);
        assert!(fed > 0.3 && r.festive.cat.temper[1] > 10);
        r.festive.cat.memory.befriend(1, -0.4);
        assert!(r.festive.cat.memory.bond(1) < fed);
        for actor in 2..60 {
            r.festive.cat.memory.befriend(actor, 0.01);
        }
        assert!(r.festive.cat.memory.bonds.len() <= 16);
        assert!(r.festive.cat.memory.bond(1) != 0. || (fed - 0.4).abs() < 0.02);
    }

    #[test]
    fn a_playful_cat_dashes_about_without_stopping_at_each_turn() {
        let mut cat = StallCat::default();
        (cat.memory.mood.play, cat.memory.mood.energy) = (1., 1.);
        cat.memory.home = crate::ticks(600.);
        let at = cat_point(-2.4, -3.6);
        cat.roam = Some(CatPath::new(Rest, 0, at, 90., at, 0., false, &[]));
        let (mut last, mut speeds, mut joins) = (at, vec![], 0);
        for time in 1..crate::ticks(500.) {
            if let Some(path) = cat.decide(time, None, None, &[]) {
                if path.rolling && speeds.last().is_some_and(|&v| v > 1.2) {
                    joins += 1;
                }
                cat.roam = Some(path);
            }
            let now = cat.roam.unwrap().sample(time).0;
            let speed = now.distance(last) * TICK_HZ as f32;
            assert!(speed < 2.08 && cat_safe(now), "{speed} at {now:?}");
            speeds.push(speed);
            last = now;
        }
        assert!(speeds.iter().filter(|&&v| v > 1.3).count() > 100);
        assert!(joins >= 3);
        let run = |pace| {
            let roam = Some(CatPath::new(Explore, 0, at, 90., at + Vector::X * 2., pace, false, &[]));
            StallCat { roam, ..Default::default() }.effort()
        };
        assert!(run(1.7) < 3. * run(0.6) && run(0.6) < 0.);
    }

    #[test]
    fn a_plan_tells_clients_the_habit_and_the_mood() {
        let mut r = room();
        r.tick = crate::ticks(14.);
        let at = cat_point(-1., -3.4);
        r.festive.cat.memory.home = r.tick + crate::ticks(40.);
        r.festive.cat.roam = Some(CatPath::stop(CatAct::Dig, r.tick, at, 0., -1., 0.25, 0.5));
        let cat = &r.festive_snapshot()["cat"];
        assert_eq!(cat["roam"]["act"], "Dig");
        assert_eq!(cat["roam"]["mode"], "Sniff");
        assert_eq!(cat["roam"]["side"], -1.);
        assert_eq!(cat["roam"]["beat"], 0.25);
        assert_eq!(cat["temper"].as_array().unwrap().len(), 4);
        assert_eq!(cat["stay"]["act"], "Blanket");
        assert!(cat.get("memory").is_none());
    }
}
