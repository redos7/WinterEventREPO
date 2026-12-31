// Travel is a short, timestamped intention. Between decisions the room and
// the renderer evaluate the same path, including while a stroke stops time.
#[derive(Clone, Copy, Debug, PartialEq, Serialize)]
enum CatIntent {
    Explore,
    Sniff,
    Rest,
    Follow,
    Rub,
    Chase,
    Pounce,
    Home,
}

#[derive(Clone, Copy, Debug, Serialize)]
struct CatPath {
    mode: CatIntent,
    start: u64,
    turn: u64,
    span: u64,
    from: [f32; 2],
    to: [f32; 2],
    yaw: f32,
    heading: f32,
    actor: i32,
    prop: i32,
    side: f32,
    rolling: bool,
    bend: f32,  // Signed slope at departure, relative to the straight chord.
    scent: f32, // Centre of a short investigation, in fractions of travel time.
    act: CatAct,
    beat: f32, // 0 to 1. Varies the timing of the same habit.
}

fn cat_point(x: f32, z: f32) -> Vector {
    Vector::new(x, 0., z)
}
fn cat_pair(v: Vector) -> [f32; 2] {
    [v.x, v.z]
}
fn cat_flat(v: [f32; 2]) -> Vector {
    cat_point(v[0], v[1])
}

impl CatPath {
    fn end(self) -> u64 {
        self.start + self.turn + self.span
    }

    fn sample(self, time: u64) -> (Vector, f32) {
        let age = time.saturating_sub(self.start);
        let u = (age.saturating_sub(self.turn) as f32 / self.span as f32).min(1.);
        let ramp = (0.26 * TICK_HZ as f32 / self.span as f32).min(0.46);
        let rise = if self.rolling { 0. } else { ramp };
        let s = if u < rise {
            u * u / (2. * rise)
        } else if u > 1. - ramp {
            1. - (rise + ramp) * 0.5 - (1. - u) * (1. - u) / (2. * ramp)
        } else {
            u - 0.5 * rise
        };
        let area = 1. - 0.5 * (rise + ramp);
        let mut frac = s / area;
        if self.scent > 0. {
            // Spend an extra 0.56 seconds investigating over a 1.44 s window.
            // Integrate the slowdown so neither speed nor position jumps.
            let seconds = area * self.span as f32 / TICK_HZ as f32;
            let t = (0.5 + (frac - self.scent) * seconds / 1.44).clamp(0., 1.);
            frac = (frac * seconds - 0.56 * t * t * (3. - 2. * t)) / (seconds - 0.56);
        }
        let turn = (age as f32 / self.turn.max(1) as f32).min(1.);
        let entry = self.bend.atan().to_degrees();
        // Chasing its tail takes the cat right round, and round again.
        let angle = if self.act == CatAct::Spin { self.heading - self.yaw } else { cat_angle(self.heading + entry - self.yaw) };
        let yaw = self.yaw + angle * turn * turn * (3. - 2. * turn)
            + (self.bend * (1. - 2. * frac)).atan().to_degrees() - entry;
        (cat_arc(cat_flat(self.from), cat_flat(self.to), self.bend, frac), yaw)
    }

    fn new(mode: CatIntent, start: u64, at: Vector, yaw: f32, to: Vector, pace: f32, cruising: bool, obstacles: &[CatObstacle]) -> Self {
        let d = to - at;
        let chord = if d.length() < 0.01 { 0. } else { cat_angle(d.x.atan2(d.z).to_degrees() - yaw) };
        let bend = cat_bend(mode, at, to, chord, cruising, obstacles);
        let angle = cat_angle(chord + bend.atan().to_degrees());
        let rolling = cruising && angle.abs() < 38.;
        let turn = if rolling || angle.abs() < 4. { 0 } else { crate::ticks(0.09 + angle.abs() as f64 / 300.) };
        // Second-order arc length. A rolling stroll matches the incoming
        // speed at the tangent instead of speeding up at the join.
        let length = d.length() * if rolling && mode == CatIntent::Explore {
            (1. + bend * bend).sqrt()
        } else {
            1. + bend * bend / 6.
        };
        let span = if pace > 0. {
            crate::ticks((length / pace + if rolling { 0.13 } else { 0.26 }).max(0.36) as f64)
        } else {
            crate::ticks(2.)
        };
        Self {
            mode,
            start,
            turn,
            span,
            from: cat_pair(at),
            to: cat_pair(to),
            yaw,
            heading: yaw + chord,
            bend,
            scent: 0.,
            rolling,
            actor: 0,
            prop: -1,
            side: 0.,
            act: match mode {
                CatIntent::Sniff => CatAct::Sniff,
                CatIntent::Rest => CatAct::Greet,
                _ => CatAct::Look,
            },
            beat: 0.5,
        }
    }

    fn playable(self, time: u64) -> bool {
        let busy = self.act == CatAct::Roll || self.act == CatAct::Spin && time < self.start + self.turn;
        matches!(self.mode, CatIntent::Rest | CatIntent::Sniff) && time >= self.start + crate::ticks(0.35) && !busy
    }
}

fn cat_angle(angle: f32) -> f32 {
    (angle + 180.).rem_euclid(360.) - 180.
}

fn cat_arc(a: Vector, b: Vector, bend: f32, t: f32) -> Vector {
    a.lerp(b, t) + cat_point(b.z - a.z, a.x - b.x) * (bend * t * (1. - t))
}

// Try to leave along the current heading. Keep close manoeuvres, paw
// contact and the last steps to a ball on their exact lines.
fn cat_bend(mode: CatIntent, a: Vector, b: Vector, angle: f32, moving: bool, obstacles: &[CatObstacle]) -> f32 {
    let length = a.distance(b);
    if length < 0.85 || !matches!(mode, CatIntent::Explore | CatIntent::Follow | CatIntent::Home) {
        return 0.;
    }
    let wander = mode == CatIntent::Explore && !moving;
    let limit: f32 = if mode == CatIntent::Explore { 0.8 } else { 0.5 };
    let slope = -angle.signum() * angle.abs().min(39.).to_radians().tan()
        .min(limit).min(2.16 / length);
    for bend in [slope, 0.45 * slope, -slope] {
        if bend.abs() < 0.04 || (!wander && bend * slope < 0.) {
            continue;
        }
        // A quadratic deviates from each of eight sub-chords by at most
        // |bend| * length / (4 * 8²). Inflate every exclusion by that error.
        let pad = bend.abs() * length / 256.;
        let mut prev = a;
        if (1..=8).all(|i| {
            let next = cat_arc(a, b, bend, i as f32 / 8.);
            let clear = cat_clear_padded(prev, next, pad)
                && obstacles.iter().all(|o| cat_gap(prev, next, o.at) >= o.radius + pad);
            prev = next;
            clear
        }) {
            return bend;
        }
    }
    0.
}

// A short arc that leaves along the present heading and turns twice `half`
// degrees by its end, half of that in the chord and half in the bend.
fn cat_swing(mode: CatIntent, time: u64, at: Vector, yaw: f32, half: f32, chord: f32, speed: f32, obstacles: &[CatObstacle]) -> Option<CatPath> {
    let (x, z) = (yaw + half).to_radians().sin_cos();
    let to = at + cat_point(x, z) * chord;
    let bend = -half.to_radians().tan();
    let mut prev = at;
    for i in 1..=8 {
        let next = cat_arc(at, to, bend, i as f32 / 8.);
        if !cat_clear_padded(prev, next, bend.abs() * chord / 256.) || !cat_can_pass(prev, next, obstacles) {
            return None;
        }
        prev = next;
    }
    // Keep the incoming speed at the tangent.
    let pace = speed * (1. + bend * bend / 6.) / (1. + bend * bend).sqrt();
    let mut path = CatPath::new(mode, time, at, yaw, to, pace, true, obstacles);
    (path.bend, path.turn, path.rolling) = (bend, 0, true);
    path.span = crate::ticks((chord * (1. + bend * bend / 6.) / pace + 0.13).max(0.36) as f64);
    Some(path)
}

// How near anybody walking comes to the cat within `seconds`. Somebody who
// gets no nearer than they are now does not count.
fn cat_miss(path: &CatPath, time: u64, seconds: f64, obstacles: &[CatObstacle]) -> f32 {
    let at = path.sample(time).0;
    let mut least = 1f32;
    for o in obstacles.iter().filter(|o| o.velocity.length() > 0.35) {
        let gap = (0..=crate::ticks(seconds)).step_by(3)
            .map(|t| path.sample(time + t).0.distance(o.at + o.velocity * (t as f32 / TICK_HZ as f32)))
            .fold(f32::INFINITY, f32::min);
        if gap < at.distance(o.at) - 0.03 {
            least = least.min(gap);
        }
    }
    least
}

// Padded outlines in stall coordinates. The front right corner includes
// the menu easel. The rear edge includes the firewood and the back step.
fn cat_safe(p: Vector) -> bool {
    p.x.abs() <= 3.46
        && (-5.3..=3.35).contains(&p.z)
        && !(p.x > -2.56 && p.x < 2.76 && p.z > -1.87 && p.z < 2.17)
        && !(p.x > 1.39 && p.x < 2.76 && p.z > -2.23 && p.z <= -1.87)
}

fn cat_clear(a: Vector, b: Vector) -> bool {
    cat_clear_padded(a, b, 0.)
}

fn cat_clear_padded(a: Vector, b: Vector, pad: f32) -> bool {
    // Clip a line against the two exclusion rectangles using slab intervals.
    if [a, b].iter().any(|p| !cat_safe(*p) || p.x.abs() > 3.46 - pad || p.z < -5.3 + pad || p.z > 3.35 - pad) {
        return false;
    }
    for (left, front) in [(-2.56, -1.87), (1.39, -2.23)] {
        let (mut lo, mut hi) = (0f32, 1f32);
        for (p, q, min, max) in [(a.x, b.x, left - pad, 2.76 + pad), (a.z, b.z, front - pad, 2.17 + pad)] {
            if (q - p).abs() < 0.00001 {
                if p <= min || p >= max {
                    hi = -1.;
                }
                continue;
            }
            let (u, v) = ((min - p) / (q - p), (max - p) / (q - p));
            lo = lo.max(u.min(v));
            hi = hi.min(u.max(v));
        }
        if lo < hi {
            return false;
        }
    }
    true
}

fn cat_waypoint(start: Vector, goal: Vector) -> Vector {
    if cat_clear(start, goal) {
        return goal;
    }
    // Shortest visible chain around the booth. A goal can lie on any side.
    let nodes = [start, cat_point(-2.88, -2.47), cat_point(3., -2.47), cat_point(3., 2.55), cat_point(-2.88, 2.55), goal];
    let mut cost = [f32::INFINITY; 6];
    let mut first = [0usize; 6];
    cost[0] = 0.;
    for _ in 0..nodes.len() {
        let mut changed = false;
        for i in 0..5 {
            if !cost[i].is_finite() {
                continue;
            }
            for j in 1..6 {
                let d = cost[i] + nodes[i].distance(nodes[j]);
                if d < cost[j] && cat_clear(nodes[i], nodes[j]) {
                    first[j] = if i == 0 { j } else { first[i] };
                    cost[j] = d;
                    changed = true;
                }
            }
        }
        if !changed {
            break;
        }
    }
    nodes[first[5]]
}

// Segment clearance in the shop plane. If someone steps into the cat, allow
// an outward step immediately, but never take a shortcut through their legs.
fn cat_gap(from: Vector, to: Vector, centre: Vector) -> f32 {
    let d = to - from;
    let t = ((centre - from).dot(d) / d.length_squared().max(0.000001)).clamp(0., 1.);
    (from + d * t).distance(centre)
}

struct CatObstacle {
    at: Vector,
    radius: f32,
    velocity: Vector, // Only of somebody on their feet.
}

fn cat_can_pass(from: Vector, to: Vector, obstacles: &[CatObstacle]) -> bool {
    obstacles.iter().all(|o| cat_gap(from, to, o.at) + 0.001 >= o.radius.min(from.distance(o.at)))
}

fn cat_around(from: Vector, goal: Vector, obstacles: &[CatObstacle]) -> Vector {
    if cat_can_pass(from, goal, obstacles) {
        return goal;
    }
    // Choose the shortest clear first step past the nearest obstruction. A
    // second corner may be needed if the destination is on the far side.
    let Some(hit) = obstacles.iter()
        .filter(|o| cat_gap(from, goal, o.at) + 0.001 < o.radius.min(from.distance(o.at)))
        .min_by(|a, b| from.distance(a.at).total_cmp(&from.distance(b.at))) else { return goal };
    let mut best = from;
    let mut cost = f32::INFINITY;
    for i in 0..24 {
        let (x, z) = (i as f32 * std::f32::consts::TAU / 24.).sin_cos();
        let via = hit.at + cat_point(x, z) * (hit.radius + 0.165);
        if via.distance(from) < 0.08 || !cat_clear(from, via) || !cat_can_pass(from, via, obstacles) {
            continue;
        }
        let mut length = from.distance(via) + via.distance(goal);
        if !cat_can_pass(via, goal, obstacles) || !cat_clear(via, goal) {
            length += 1.5 + (hit.radius - cat_gap(via, goal, hit.at)).max(0.) * 3.;
        }
        if length < cost {
            best = via;
            cost = length;
        }
    }
    best
}

#[derive(Clone, Default)]
struct CatMemory {
    next: u64,
    home: u64,
    rub_after: u64,
    startled_until: u64,
    chase_after: u64,
    bat_at: Option<u64>,
    friend: i32,
    approach: Option<CatVisitor>,
    bored: u64,
    seed: u64,
    destination: Option<[f32; 2]>,
    mood: CatMood,
    bonds: Vec<(i32, f32)>,
    recent: [Option<CatAct>; 3],
    past: [[f32; 2]; 3],
    scare: Option<Vector>,
    bed: bool, // Go home by way of the blanket.
    dash: u8,  // Legs left of a run around the snow.
    chain: u8,
    rang: u64,
    gift: Option<i32>, // Whose yarn it is digging out.
    fetch_after: u64,
    seen: Option<(Vector, u64)>,  // Where a friend was going a moment ago.
    trace: Option<(Vector, u64)>, // Where somebody stood.
    then: Option<CatErrand>,
    gaze: u64, // Looks round after a hop until then.
}
// What it set out to do at the end of a walk, and what it is looking at.
#[derive(Clone, Copy)]
struct CatErrand {
    act: CatAct,
    at: Vector,
    toward: Vector,
}
// The menu easel, the firewood and the lights over the counter.
fn cat_haunts() -> [CatErrand; 3] {
    [(CatAct::Rise, 2.05, -2.64, -1.8), (CatAct::Sniff, -1.1, 2.62, 1.8), (CatAct::Watch, 0.55, -2.75, -1.)]
        .map(|(act, x, z, look)| CatErrand { act, at: cat_point(x, z), toward: cat_point(x, look) })
}

// Where to put the yarn down: on the near side of a friend, or as far round
// them as it takes to find open snow.
fn cat_doorstep(at: Vector, friend: Vector, obstacles: &[CatObstacle]) -> Option<Vector> {
    let bearing = (at.x - friend.x).atan2(at.z - friend.z);
    [0f32, 35., -35., 70., -70., 110., -110., 150., -150.].into_iter().map(|turn| {
        let (x, z) = (bearing + turn.to_radians()).sin_cos();
        friend + cat_point(x, z) * 0.68
    }).find(|&p| cat_safe(p) && obstacles.iter().all(|o| p.distance(o.at) >= o.radius))
}

// Bring a friend the yarn: dig it out of the snow, carry it over and put it
// down. Some(None) keeps the present path.
fn cat_gift(memory: &mut CatMemory, old: CatPath, time: u64, guest: Option<CatVisitor>, obstacles: &[CatObstacle]) -> Option<Option<CatPath>> {
    use CatIntent::*;
    let (at, yaw) = old.sample(time);
    let finished = time >= old.end();
    let carrying = old.act == CatAct::Fetch;
    let dug = finished && old.act == CatAct::Dig && memory.gift.take().is_some();
    if dug {
        memory.home = memory.home.max(time + crate::ticks(16.));
    }
    // Nobody to give it to. Play alone.
    let alone = |memory: &mut CatMemory| {
        memory.fetch_after = time + crate::ticks(60.);
        memory.did(CatAct::Offer);
        Some(Some(memory.stop(CatAct::Offer, time, at, yaw, None)))
    };
    let Some(g) = guest.filter(|_| time < memory.home) else {
        return if carrying { alone(memory) } else { None };
    };
    let near = at.distance(g.at);
    let slow = g.velocity.length() < 0.34;
    let spot = cat_doorstep(at, g.at, obstacles);
    let next = spot.map(|s| cat_around(at, cat_waypoint(at, s), obstacles)).filter(|s| at.distance(*s) > 0.05);
    if carrying || dug {
        if slow && near < 0.9 && (finished || spot.is_some_and(|s| at.distance(s) < 0.1)) {
            memory.fetch_after = time + crate::ticks(90. + 90. * memory.pick() as f64);
            memory.bored = memory.bored.max(time + crate::ticks(9.));
            memory.friend = g.id;
            memory.did(CatAct::Offer);
            let mut p = memory.stop(CatAct::Offer, time, at, yaw, None);
            p.face(g.at);
            p.actor = g.id;
            return Some(Some(p));
        }
        let Some(next) = next else {
            return if !finished || near < 0.9 { Some(None) } else { alone(memory) };
        };
        if !finished && old.mode == Follow && cat_flat(old.to).distance(next) < 0.23 {
            return Some(None);
        }
        let moving = time > old.start + old.turn && time + crate::ticks(0.09) < old.end() && old.from != old.to;
        let mut p = CatPath::new(Follow, time, at, yaw, next, if slow { 0.86 } else { 1.4 }, moving, obstacles);
        (p.act, p.actor) = (CatAct::Fetch, g.id);
        return Some(Some(p));
    }
    let CatMood { energy, trust, play, .. } = memory.mood;
    let fond = 0.5 * trust + memory.bond(g.id);
    let idle = matches!(old.mode, Rest | Sniff) || old.mode == Explore && memory.then.is_none();
    if !finished || !idle || !slow || energy < 0.12 || fond <= 0.3 || play <= 0.3
        || !(1.2..4.4).contains(&near) || time < memory.fetch_after
    {
        return None;
    }
    memory.fetch_after = time + crate::ticks(20.);
    if next.is_none() || memory.recent[0] == Some(CatAct::Dig) || memory.pick() >= 0.55 {
        return None;
    }
    memory.gift = Some(g.id);
    memory.did(CatAct::Dig);
    Some(Some(memory.stop(CatAct::Dig, time, at, yaw, None)))
}

impl CatMemory {
    fn pick(&mut self) -> f32 {
        self.seed = self.seed.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((self.seed >> 40) as u32) as f32 / 16777216.
    }
}

// The clearest way out, provided it leads away.
fn cat_flee(at: Vector, from: Vector, reach: f32, obstacles: &[CatObstacle]) -> Option<Vector> {
    let far = |goal: &Vector| goal.distance(from);
    (0..32)
        .map(|i| {
            let (x, z) = ((i % 16) as f32 * std::f32::consts::TAU / 16.).sin_cos();
            at + cat_point(x, z) * reach * if i < 16 { 1. } else { 0.6 }
        })
        .filter(|&goal| cat_clear(at, goal) && cat_can_pass(at, goal, obstacles)
            && obstacles.iter().all(|o| goal.distance(o.at) >= o.radius))
        .max_by(|a, b| far(a).total_cmp(&far(b)))
        .filter(|goal| far(goal) > at.distance(from) + 0.35)
}

struct CatFrame {
    centre: Vector,
    right: Vector,
    forward: Vector,
}
impl CatFrame {
    fn for_room(r: &Room) -> Option<Self> {
        let stall = r.map.stall.as_ref()?;
        let counter = r.map.point(stall.counter);
        let mut centre = r.map.point(stall.stock);
        centre.y = counter.y - 0.9;
        let forward = cat_point(centre.x - counter.x, centre.z - counter.z).normalize_or_zero();
        Some(Self { centre, right: Vector::Y.cross(forward), forward })
    }
    fn flat(&self, v: Vector) -> Vector {
        cat_point(v.dot(self.right), v.dot(self.forward))
    }
    fn ground(&self, v: Vector) -> Vector {
        self.flat(v - self.centre)
    }
}

#[derive(Clone, Copy)]
struct CatVisitor {
    id: i32,
    at: Vector,
    velocity: Vector,
    right: Vector,
    treats: bool,
    idle: bool, // Has stood there so long that the cat has its own plans.
}
#[derive(Clone, Copy)]
struct CatBall {
    index: i32,
    at: Vector,
    velocity: Vector,
    radius: f32,
}

impl Room {
    // `only` looks for one player and nobody else.
    fn cat_visitor(&self, frame: &CatFrame, at: Vector, fav: i32, bored: bool, only: Option<i32>) -> Option<CatVisitor> {
        let (mut best, mut waiting) = (None, None);
        let mut score = 5.4;
        for (&id, p) in &self.players {
            if p.seat.is_some() || p.tumble.is_some() || p.role.flying || p.removed || only.is_some_and(|o| o != id) {
                continue;
            }
            let body = &self.physics.bodies[p.body];
            let centre = body.translation();
            if !(0.15..1.65).contains(&(centre.y - frame.centre.y)) {
                continue;
            }
            let spot = frame.ground(centre);
            let velocity = frame.flat(body.linvel());
            let distance = at.distance(spot);
            if spot.x.abs() > 3.7 || spot.z < -5.6 || spot.z > 3.65 || distance > 6.2 {
                continue;
            }
            // Keep one visitor through a pass. Only a substantially nearer guest
            // can attract attention while the cat is still approaching.
            let treats = self.goods.bags.get(&id).is_some_and(|b| b.has(BAG_TREAT) || b.hand.as_ref().is_some_and(|h| h.ware.kind == BAG_TREAT));
            let rank = distance - if id == fav { 1.7 } else { 0. } - if treats { 0.5 } else { 0. } - 1.1 * self.festive.cat.memory.bond(id);
            let idle = id == fav && bored && only.is_none() && velocity.length() < 0.24;
            if rank < score || idle {
                let (s, c) = p.input.as_ref().map_or(0., |i| i.yaw).to_radians().sin_cos();
                let found = Some(CatVisitor { id, at: spot, velocity, right: frame.flat(cat_point(c, -s)), treats, idle });
                if idle {
                    waiting = found;
                } else {
                    (best, score) = (found, rank);
                }
            }
        }
        best.or(waiting)
    }

    fn cat_obstacles(&self, frame: &CatFrame, chasing: i32) -> Vec<CatObstacle> {
        let mut nearby = Vec::new();
        let mut add = |at: Vector, radius, velocity| {
            let spot = frame.ground(at);
            if (-4.1..8.3).contains(&spot.x) && (-6.0..4.0).contains(&spot.z) && (0.0..1.65).contains(&(at.y - frame.centre.y)) {
                nearby.push(CatObstacle { at: spot, radius, velocity: frame.flat(velocity) });
            }
        };
        for p in self.players.values() {
            if !p.removed && !p.role.flying {
                let body = &self.physics.bodies[p.body];
                add(body.translation(), 0.465, body.linvel());
            }
        }
        let mut ball = |index: usize, radius: f32| {
            if index as i32 != chasing {
                add(self.physics.bodies[self.props[index].body].translation(), radius + 0.264, Vector::ZERO);
            }
        };
        for lump in &self.snow.lumps {
            if lump.state == LumpState::Loose {
                ball(lump.prop, lump.radius);
            }
        }
        for (index, def) in self.map.props.iter().enumerate().take(self.map.first_lump) {
            if def.kind == "snowball" {
                ball(index, def.shape.half_extent().x);
            }
        }
        nearby
    }

    fn cat_ball(&self, frame: &CatFrame, at: Vector, last: i32) -> Option<CatBall> {
        let mut found = None;
        let mut best = 4.45;
        let mut inspect = |index: usize, radius: f32, offered: bool| {
            let body = &self.physics.bodies[self.props[index].body];
            let spot = frame.ground(body.translation());
            let d = at.distance(spot);
            let velocity = frame.flat(body.linvel());
            let speed = velocity.length();
            let same = last == index as i32;
            let h = body.translation().y - frame.centre.y;
            if h < 0.
                || h > 0.69
                || !cat_safe(spot)
                || radius > 0.29
                || speed > 6.5
                || (!same && !offered && speed < 0.12)
                || d > 4.45
                || d - if same { 0.75 } else { 0. } >= best
            {
                return;
            }
            if self.prop_holders(index).next().is_some() {
                return;
            }
            best = d - if same { 0.75 } else { 0. };
            found = Some(CatBall { index: index as i32, at: spot, velocity, radius });
        };
        for lump in &self.snow.lumps {
            if lump.state == LumpState::Loose {
                // A player can also set a ball down gently for the cat.
                let offered = lump.holder != 0 && lump.loosed < 2 * TICK_HZ && !lump.shatter && lump.whole == 0;
                inspect(lump.prop, lump.radius, offered);
            }
        }
        for (index, def) in self.map.props.iter().enumerate().take(self.map.first_lump) {
            if def.kind == "snowball" {
                inspect(index, def.shape.half_extent().x, false);
            }
        }
        found
    }
}

impl StallCat {
    // Only a portrait visit can extend the walk beyond the shop. In stall
    // coordinates the open front of the studio faces -X. Keep the entire
    // crossing inside the doorway, including the return after the last guest.
    fn portrait_walk(&mut self, time: u64, centre: Vector, occupied: bool, obstacles: &[CatObstacle]) -> Option<CatPath> {
        use CatIntent::*;
        let old = self.roam?;
        let (at, yaw) = old.sample(time);
        if time < old.end() && (old.mode == Pounce || time < self.memory.startled_until) {
            return None;
        }
        self.memory.approach = None;
        self.memory.destination = None;
        let clear = |&p: &Vector| cat_can_pass(at, p, obstacles)
            && obstacles.iter().all(|o| p.distance(o.at) >= o.radius);
        let in_lane = at.x >= 2.9 && (at.z - centre.z).abs() <= 1.3;
        let gate = cat_point(3.15, centre.z);
        let goal = if occupied && in_lane {
            // Leave the embroidered stars to the players. Keep the chosen
            // spot when another guest joins unless they step onto it.
            let seat = centre - cat_point(0.62, 0.);
            let previous = cat_flat(old.to);
            let spots = [0.91, -0.91, 0., 1.28, -1.28, 0.46, -0.46].map(|z| seat + cat_point(0., z));
            spots.into_iter().find(|p| p.distance(previous) < 0.01 && clear(p))
                .or_else(|| spots.into_iter().find(clear))
        } else if in_lane {
            [0., 0.9, -0.9, 1.28, -1.28].into_iter().map(|z| gate + cat_point(0., z)).find(clear)
        } else {
            Some(cat_around(at, cat_waypoint(at, gate), obstacles))
        };
        let to = goal.unwrap_or(at);
        if at.distance(to) < 0.01 {
            if old.mode == Rest && old.from == old.to && time < old.end() {
                return None;
            }
            let mut sit = CatPath::new(Rest, time, at, yaw, at, 0., false, obstacles);
            if occupied && goal.is_some() && in_lane {
                sit.heading = yaw + cat_angle(-90. - yaw);
                sit.turn = crate::ticks((sit.heading - yaw).abs() as f64 / 300.);
                sit.span = crate::ticks(120.);
            }
            return Some(sit);
        }
        if old.mode == Follow && time < old.end() && cat_flat(old.to).distance(to) < 0.01 {
            return None;
        }
        Some(CatPath::new(Follow, time, at, yaw, to, 1.42, false, obstacles))
    }

    fn decide(&mut self, time: u64, guest: Option<CatVisitor>, ball: Option<CatBall>, obstacles: &[CatObstacle]) -> Option<CatPath> {
        let before = self.memory.clone();
        let next = self.choose(time, guest, ball, obstacles);
        if next.is_some() && time < self.memory.startled_until {
            return next;
        }
        // Keep to the present plan while a new one would cross somebody's path.
        let clear = |p: &CatPath| cat_miss(p, time, 1.1, obstacles) > 0.34;
        if self.roam.is_some_and(|old| time + crate::ticks(0.3) < old.end() && clear(&old)) && !next.as_ref().is_none_or(clear) {
            self.memory = before;
            return None;
        }
        if let Some(way) = self.make_way(time, next, obstacles) {
            let kept = std::mem::replace(&mut self.memory, before);
            self.memory.startled_until = kept.startled_until;
            self.memory.destination = kept.destination;
            self.memory.then = kept.then;
            return Some(way);
        }
        let next = next?;
        if let Some(arc) = self.swing(time, &next, guest, obstacles) {
            return Some(arc);
        }
        let Some(brake) = self.brake(time, &next, ball, obstacles) else { return Some(next) };
        self.memory = before;
        brake
    }

    // Somebody is about to tread on the cat. Take the smallest step that gets
    // it out from under them, or slow down and let them pass in front.
    fn make_way(&mut self, time: u64, next: Option<CatPath>, obstacles: &[CatObstacle]) -> Option<CatPath> {
        let old = self.roam?;
        let kept = next.unwrap_or(old);
        // A stalking cat can still get up until it springs.
        let leaping = old.act == CatAct::Hop
            || old.mode == CatIntent::Pounce && (old.act != CatAct::Stalk || time + crate::ticks(1.35) > old.end());
        if leaping && time < old.end() {
            return None;
        }
        let (at, yaw) = old.sample(time);
        let step = (at - old.sample(time.saturating_sub(1)).0) * TICK_HZ as f32;
        let speed = step.length();
        let moving = speed > 0.12 && time < old.end();
        // On the run it takes longer to swerve than to step aside.
        let now = cat_miss(&kept, time, if speed > 0.5 { 1.1 } else { 0.7 }, obstacles);
        if now > 0.34 {
            return None;
        }
        let still = |to: Vector| obstacles.iter().filter(|o| o.velocity.length() <= 0.35)
            .all(|o| cat_gap(at, to, o.at) + 0.001 >= o.radius.min(at.distance(o.at)) && to.distance(o.at) >= o.radius);
        let mut ways = Vec::new();
        for i in 0..16 {
            let (x, z) = (yaw + i as f32 * 22.5).to_radians().sin_cos();
            for reach in [0.45, 0.62, 0.8] {
                let to = at + cat_point(x, z) * reach;
                if cat_clear(at, to) && still(to) {
                    let mut p = CatPath::new(CatIntent::Explore, time, at, yaw, to, speed.max(1.35), moving, &[]);
                    if p.turn > 0 {
                        p.turn = crate::ticks(cat_angle(p.heading - yaw).abs() as f64 / 420.);
                    }
                    ways.push(p);
                }
            }
        }
        // Too close to turn round first. Spring sideways, clear of the boots.
        let under = obstacles.iter().find(|o| o.velocity.length() > 0.9 && at.distance(o.at) < 1.05).map(|o| o.at);
        if under.is_some() && !moving {
            for turn in [-105f32, -78., 78., 105.] {
                let (x, z) = (yaw + turn).to_radians().sin_cos();
                let to = at + cat_point(x, z) * 0.44;
                if cat_clear(at, to) && still(to) {
                    let mut p = CatPath::new(CatIntent::Explore, time, at, yaw, to, 1.35, false, &[]);
                    (p.heading, p.bend, p.turn, p.span) = (yaw, 0., 0, crate::ticks(0.42));
                    (p.act, p.side) = (CatAct::Hop, turn.signum());
                    ways.push(p);
                }
            }
        }
        if moving {
            for turn in [-35f32, -18., 18., 35.] {
                let (x, z) = (yaw + turn).to_radians().sin_cos();
                let to = at + cat_point(x, z) * 1.25;
                if cat_clear(at, to) && still(to) {
                    ways.push(CatPath::new(CatIntent::Explore, time, at, yaw, to, speed.max(1.), true, &[]));
                }
            }
            for half in [-38., -26., 26., 38.] {
                ways.extend(cat_swing(CatIntent::Explore, time, at, yaw, half, 0.5, speed.clamp(0.9, 1.3), &[]).filter(|p| still(cat_flat(p.to))));
            }
            let to = at + step * 0.2;
            if cat_clear(at, to) && still(to) {
                ways.push(CatPath::new(CatIntent::Explore, time, at, yaw, to, speed, true, &[]));
            }
        }
        let (miss, _, mut way) = ways.into_iter().map(|p| {
            let miss = cat_miss(&p, time, 1.2, obstacles);
            let turn = cat_angle(p.heading - yaw).abs() / 180.;
            let sudden = moving && p.turn > 0;
            let cost = 0.4 * turn + 0.3 * at.distance(cat_flat(p.to)) + if sudden { 0.8 } else { 0. };
            (miss, 5. * miss.min(0.46) - cost, p)
        }).max_by(|a, b| a.1.total_cmp(&b.1))?;
        if miss < now + 0.06 {
            return None;
        }
        if old.act == CatAct::Fetch && way.act != CatAct::Hop {
            (way.act, way.actor) = (old.act, old.actor);
        }
        self.memory.startled_until = way.end();
        self.memory.destination = Some(way.to);
        self.memory.then = under.filter(|_| way.act == CatAct::Hop)
            .map(|toward| CatErrand { act: CatAct::Look, at: cat_flat(way.to), toward });
        Some(way)
    }

    // A guest turned a corner. Curve after them instead of stopping to turn,
    // unless they are inside the tightest circle the cat can run.
    fn swing(&self, time: u64, next: &CatPath, guest: Option<CatVisitor>, obstacles: &[CatObstacle]) -> Option<CatPath> {
        let old = self.roam?;
        let (at, yaw) = old.sample(time);
        let speed = at.distance(old.sample(time.saturating_sub(1)).0) * TICK_HZ as f32;
        if next.mode != CatIntent::Follow || next.turn == 0 || next.from == next.to || speed < 0.2 || time >= old.end() {
            return None;
        }
        // Aim for where the guest will be by the end of the arc.
        let goal = cat_flat(next.to) + guest.filter(|g| g.id == next.actor).map_or(Vector::ZERO, |g| g.velocity * 0.4);
        let bearing = |from: Vector| cat_angle((goal.x - from.x).atan2(goal.z - from.z).to_degrees() - yaw);
        let side = bearing(at).signum();
        let (s, c) = yaw.to_radians().sin_cos();
        [0.62, 0.5, 0.4].into_iter().find_map(|chord| {
            let radius = chord / 1.232; // 2 sin 38°
            if goal.distance(at + cat_point(c, -s) * side * radius) < radius {
                return None;
            }
            let mut half = 38f32;
            for _ in 0..4 {
                let (x, z) = (yaw + side * half).to_radians().sin_cos();
                let rest = (bearing(at + cat_point(x, z) * chord) * side).rem_euclid(360.);
                half = (rest * 0.5).clamp(8., 38.);
            }
            let mut path = cat_swing(CatIntent::Follow, time, at, yaw, side * half, chord, speed.clamp(0.8, 1.25), obstacles)?;
            (path.actor, path.act) = (next.actor, next.act);
            Some(path)
        })
    }

    // A plan that starts with a stop or a turn on the spot would freeze a
    // running cat in mid-step. Run out the last strides, then choose again.
    // Some(None) keeps the present path, None has nothing to slow down for.
    fn brake(&self, time: u64, next: &CatPath, ball: Option<CatBall>, obstacles: &[CatObstacle]) -> Option<Option<CatPath>> {
        let old = self.roam?;
        let (at, yaw) = old.sample(time);
        let step = at - old.sample(time.saturating_sub(1)).0;
        let speed = step.length() * TICK_HZ as f32;
        if time >= old.end() || speed < 0.12 || old.mode == CatIntent::Rub || next.rolling && next.from != next.to {
            return None;
        }
        // It may pull up as close to a boot as it passes when rubbing.
        let clear = |to: Vector| cat_clear(at, to)
            && obstacles.iter().all(|o| cat_gap(at, to, o.at) + 0.001 >= (o.radius - 0.062).min(at.distance(o.at)))
            && ball.is_none_or(|b| cat_gap(at, to, b.at) > b.radius + 0.2);
        if old.end() <= time + crate::ticks(0.45) && clear(cat_flat(old.to)) {
            return Some(None);
        }
        let to = [0.28, 0.2, 0.14, 0.1].map(|s| at + step * (s * TICK_HZ as f32)).into_iter().find(|&to| clear(to))?;
        let mut p = CatPath::new(old.mode, time, at, yaw, to, speed, true, obstacles);
        (p.actor, p.prop, p.side) = (old.actor, old.prop, old.side);
        if old.act == CatAct::Fetch {
            p.act = old.act;
        }
        Some(Some(p))
    }

    fn choose(&mut self, time: u64, guest: Option<CatVisitor>, ball: Option<CatBall>, obstacles: &[CatObstacle]) -> Option<CatPath> {
        use CatIntent::*;
        let old = self.roam?;
        let (at, yaw) = old.sample(time);
        let moving = time > old.start + old.turn && time + crate::ticks(0.09) < old.end() && old.from != old.to;
        let travel = |kind, to, pace| CatPath::new(kind, time, at, yaw, to, pace, moving, obstacles);
        let waypoint = |goal| cat_around(at, cat_waypoint(at, goal), obstacles);
        let memory = &mut self.memory;
        let approach = memory.approach.take();
        let finished = time >= old.end();
        let idle = guest.filter(|g| g.idle);
        let mut guest = guest.filter(|g| !g.idle);
        if old.act != CatAct::Dig {
            memory.gift = None;
        }
        // Now and then it goes back to a friend of its own accord.
        if finished && guest.is_none() && idle.is_some_and(|g| memory.bond(g.id) > 0.3) && memory.pick() < 0.15 {
            memory.bored = time + crate::ticks(12.);
            guest = idle;
        }
        let same_goal = |kind, to: Vector| !finished && old.mode == kind && cat_flat(old.to).distance(to) < 0.23;
        if old.mode == Pounce && !finished || time < memory.startled_until && !finished {
            return None;
        }
        if let Some(from) = memory.scare.take() {
            memory.dash = 0;
            memory.gift = None;
            memory.rub_after = memory.rub_after.max(time + crate::ticks(9.));
            if let Some(goal) = cat_flee(at, from, 2.1, obstacles) {
                let path = travel(Explore, goal, 1.7);
                memory.destination = Some(path.to);
                memory.startled_until = path.end();
                return Some(path);
            }
        }
        // Step out of a runner's path instead of greeting their boots.
        // Only commit to a clear sidestep. Give the paws time to settle
        // before a ball or another guest can call the cat back.
        if let Some(g) = guest.filter(|_| old.mode != Home && time < memory.home) {
            let toward = at - g.at;
            let dir = g.velocity.normalize_or_zero();
            let side = cat_point(dir.z, -dir.x);
            if toward.length() < 2.5 && toward.dot(g.velocity) > 2.45 * toward.length()
                && toward.dot(side).abs() < 0.74
            {
                let sign = if toward.dot(side) < 0. { -1. } else { 1. };
                for flank in [sign, -sign] {
                    let goal = at + dir * 0.33 + side * flank * 0.97;
                    if !cat_clear(at, goal) || cat_around(at, goal, obstacles) != goal {
                        continue;
                    }
                    let mut path = travel(Explore, goal, 1.62);
                    path.bend = 0.;
                    path.turn = crate::ticks((path.heading - yaw).abs() as f64 / 435.);
                    path.rolling = false;
                    memory.destination = Some(path.to);
                    memory.startled_until = path.end();
                    memory.rub_after = time + crate::ticks(4.);
                    memory.dash = 0;
                    memory.mood.startle(0.4);
                    memory.befriend(g.id, -0.12);
                    if old.act == CatAct::Fetch {
                        (path.act, path.actor) = (old.act, old.actor);
                    }
                    return Some(path);
                }
            }
        }
        let mood = memory.mood;
        if old.mode != Home && time >= memory.chase_after && mood.fear < 0.6 {
            if let Some(b) = ball {
                let offset = b.radius + 0.277;
                let away = (at - b.at).normalize_or_zero();
                let closing = b.velocity.dot(away).clamp(0., 1.5);
                // Meet an incoming ball facing it. Reversing heading here swept
                // the tail through the ball while the front paws stood still.
                let cushion = (closing * 0.48).min(0.38);
                if at.distance(b.at) < offset + cushion - 0.018 {
                    let retreat = b.at + away * (offset + cushion);
                    if cat_clear(at, retreat) && cat_around(at, retreat, obstacles) == retreat {
                        if old.mode == Chase && !finished && old.prop == b.index && cat_flat(old.to).distance(retreat) < 0.035 {
                            return None;
                        }
                        let mut p = travel(Chase, retreat, (closing + 0.55).min(1.7));
                        let angle = (-away.x).atan2(-away.z).to_degrees();
                        p.turn = 0;
                        p.heading = yaw + (angle - yaw + 180.).rem_euclid(360.) - 180.;
                        p.prop = b.index;
                        return Some(p);
                    }
                }
                if (offset - 0.018..offset + 0.06).contains(&at.distance(b.at)) && b.velocity.length() < 0.1 {
                    let mut p = travel(Pounce, at, 0.);
                    let angle = (b.at.x - at.x).atan2(b.at.z - at.z).to_degrees();
                    p.heading = yaw + (angle - yaw + 180.).rem_euclid(360.) - 180.;
                    p.turn = crate::ticks((p.heading - yaw).abs() as f64 / 360.);
                    p.span = crate::ticks(1.35);
                    p.prop = b.index;
                    memory.chase_after = time + crate::ticks(3.7);
                    memory.bored = time + crate::ticks(1.);
                    memory.mood.play *= 0.7;
                    memory.mood.snow = (mood.snow + 0.35).min(1.);
                    return Some(p);
                }
                // Reserve braking distance while a ball rolls towards us.
                let lead = ((at.distance(b.at) - offset) * 0.32).clamp(0.48, 0.65);
                let forecast = b.at + b.velocity * lead;
                let target = if cat_safe(forecast) && (forecast - at).dot(away) < 0. { forecast } else { b.at };
                let stop = target + (at - target).normalize_or_zero() * offset;
                if cat_safe(stop) {
                    let next = waypoint(stop);
                    if at.distance(b.at) < offset + 0.23 && (next - at).dot(away) > 0. {
                        if old.mode == Chase && !finished && (cat_flat(old.to) - at).dot(away) >= 0. {
                            return None;
                        }
                        let mut p = travel(Chase, at, 0.);
                        p.prop = b.index;
                        return Some(p);
                    }
                    if !finished && old.mode == Chase && old.prop == b.index && cat_flat(old.to).distance(next) < 0.095 {
                        return None;
                    }
                    if at.distance(next) > 0.055 {
                        let mut p = travel(Chase, next, if at.distance(next) < 0.36 { 0.76 } else { 1.72 });
                        p.prop = b.index;
                        return Some(p);
                    }
                    // Keep tracking the same ball as it rolls below acquisition speed.
                    let mut p = travel(Chase, at, 0.);
                    p.prop = b.index;
                    return Some(p);
                }
            }
        }
        // Give a wide berth to somebody rough, and to everybody after a fright.
        let wary = mood.fear > 0.45 || guest.is_some_and(|g| memory.bond(g.id) < -0.3);
        if let Some(g) = guest.filter(|_| wary && old.mode != Home && time < memory.home) {
            if at.distance(g.at) < 1.5 && (finished || old.mode != Explore) {
                if let Some(goal) = cat_flee(at, g.at, 1.5, obstacles) {
                    let path = travel(Explore, goal, 0.98);
                    memory.destination = Some(path.to);
                    return Some(path);
                }
            }
        }
        // Back on its feet after a hop, it looks round at the boots.
        if let Some(e) = memory.then.filter(|_| finished && old.act == CatAct::Hop && time < memory.home) {
            memory.then = None;
            memory.did(e.act);
            let mut p = memory.stop(e.act, time, at, yaw, None);
            p.face(guest.or(idle).map_or(e.toward, |g| g.at));
            memory.gaze = time + p.turn + crate::ticks(0.8);
            return Some(p);
        }
        if let Some(plan) = cat_gift(memory, old, time, guest.or(idle).filter(|_| !wary), obstacles) {
            return plan;
        }
        // Nobody else can end its game with the yarn.
        if !finished && (time < memory.gaze || old.act == CatAct::Offer && guest.is_none_or(|g| g.id != old.actor)) {
            return None;
        }
        if let Some(g) = idle {
            memory.trace = Some((g.at, time));
        }
        // A stationary guest gets a flank pass. Approach along the outside of
        // one boot, then brush past it. Abort if the guest moves out from under us.
        if let Some(g) = guest.filter(|_| !wary && old.mode != Home && time < memory.home) {
            let fond = (0.5 * mood.trust + memory.bond(g.id)).clamp(-1., 1.) as f64;
            let drowsy = mood.energy < 0.12;
            if memory.friend != g.id || g.velocity.length() > 0.25 {
                memory.friend = g.id;
                memory.bored = time + crate::ticks(8.);
            }
            let near = at.distance(g.at);
            let slow = g.velocity.length() < 0.34;
            if old.mode == Rub && !finished && old.actor == g.id && slow && near < 0.58 {
                return None;
            }
            if slow {
                memory.trace = Some((g.at, time));
            }
            if fond > 0.3 {
                memory.seen = Some((g.at + g.velocity * 1.2, time));
            }
            // Finish what it is doing for a guest before going round their legs.
            if slow && !finished && matches!(old.mode, Rest | Sniff) && (memory.gift.is_some() || old.actor == g.id && near < 1.1) {
                return None;
            }
            if slow && !drowsy && time >= memory.rub_after {
                // A player tracking the approaching cat turns their camera on every
                // step. Keep the chosen approach until their feet actually move.
                let g = approach
                    .filter(|a| old.mode == Follow && a.id == g.id && a.at.distance(g.at) < 0.06)
                    .unwrap_or(g);
                let ahead = g.right.cross(Vector::Y);
                let sign = if (at - g.at).dot(g.right) < 0. { -1. } else { 1. };
                let forward = if (at - g.at).dot(ahead) > 0. { -1. } else { 1. };
                for side in [sign, -sign] {
                    let leg = g.at + g.right * (side * 0.403);
                    let start = leg - ahead * (forward * 0.264);
                    let end = leg + ahead * (forward * 0.264);
                    if !cat_clear(start, end) {
                        continue;
                    }
                    if at.distance(start) < 0.018 {
                        let mut p = travel(Rub, end, 0.295);
                        p.side = -side * forward;
                        p.actor = g.id;
                        memory.rub_after = time + crate::ticks((9. + 9. * memory.pick() as f64) * (1.2 - 0.6 * fond));
                        memory.mood.warm(0.03);
                        memory.bored = time + crate::ticks(3.3 + 2.2 * memory.pick() as f64);
                        return Some(p);
                    }
                    memory.approach = Some(g);
                    let next = waypoint(start);
                    if same_goal(Follow, next) && old.actor == g.id {
                        return None;
                    }
                    let mut p = travel(Follow, next, if near > 1.55 { 1.33 } else { 0.72 });
                    p.actor = g.id;
                    return Some(p);
                }
            }
            let behind = if slow { (at - g.at).normalize_or_zero() } else { -g.velocity.normalize_or_zero() };
            let target = if slow {
                g.at + behind * 0.52
            } else {
                let delta = at - g.at;
                let lateral = delta - behind * delta.dot(behind);
                g.at + behind * 0.52 + lateral * 0.42
            };
            // Let a visitor who is walking across us get ahead before following.
            if !slow && (at - g.at).dot(behind) < 0.56 && near < 0.83 && old.mode == Rest {
                return None;
            }
            if !drowsy && cat_safe(target) && at.distance(target) > 0.21 && (!slow || near > 0.72) {
                let next = waypoint(target);
                if same_goal(Follow, next) && old.actor == g.id {
                    return None;
                }
                let mut p = travel(Follow, next, if slow { 0.87 } else { 1.52 });
                p.actor = g.id;
                return Some(p);
            }
            if near < 0.93 && (finished || !matches!(old.mode, Rest | Sniff)) {
                // A stranger's boots are sniffed before any other habit.
                let stranger = memory.bond(g.id).abs() < 0.03 && memory.recent[0] != Some(CatAct::Sniff);
                let act = if stranger { CatAct::Sniff } else { memory.habit(true, g.treats) };
                let mut p = memory.stop(act, time, at, yaw, Some(g.at));
                if stranger {
                    memory.did(act);
                    memory.befriend(g.id, 0.06);
                    p.face(g.at);
                }
                p.actor = g.id;
                return Some(p);
            }
        }

        // Once the next leg is visible past a corner, start steering onto
        // it before the braking ramp. Keep a full stop for a tight reversal.
        if old.mode != Home && time >= memory.home {
            memory.bed = mood.energy < 0.3 + 0.2 * memory.pick() || mood.fear > 0.55;
        }
        let gate = cat_flat(if memory.bed { [-1.93, -1.97] } else { [-0.04, -2.28] });
        let coasting = moving && time + crate::ticks(0.26) <= old.end() && time + crate::ticks(0.38) >= old.end();
        if coasting && (old.mode == Home || old.mode == Explore && time < memory.home) {
            let target = if old.mode == Home { Some(cat_pair(gate)) } else { memory.destination };
            if let Some(goal) = target.filter(|&goal| goal != old.to) {
                let beyond = waypoint(cat_flat(goal));
                if beyond.distance(at) > 0.85 && beyond.distance(cat_flat(old.to)) > 0.4 {
                    let speed = at.distance(old.sample(time - 1).0) * TICK_HZ as f32;
                    let next = travel(old.mode, beyond, speed.clamp(0.55, 0.92));
                    if next.rolling && cat_angle(next.heading + next.bend.atan().to_degrees() - yaw).abs() < 16. {
                        return Some(next);
                    }
                }
            }
        }
        // Swing out of one leg of a run into the next at full tilt.
        if coasting && old.mode == Explore && memory.dash > 0 && time < memory.home {
            let speed = at.distance(old.sample(time - 1).0) * TICK_HZ as f32;
            let sign = if memory.pick() < 0.5 { -1. } else { 1. };
            for i in 0..12 {
                let turn = sign * if i % 2 == 0 { 1. } else { -1. } * (34. - 2.5 * i as f32);
                let (x, z) = (yaw + turn).to_radians().sin_cos();
                let goal = at + cat_point(x, z) * (1.4 + 0.9 * memory.pick());
                if !cat_clear(at, goal) || !cat_can_pass(at, goal, obstacles) {
                    continue;
                }
                let next = travel(Explore, goal, speed);
                if next.rolling && (next.bend.atan().to_degrees() + turn).abs() < 1. {
                    memory.dash -= 1;
                    memory.destination = Some(next.to);
                    return Some(next);
                }
            }
        }
        // Sometimes carry the last stride into another sweep. Guest and
        // snowball interrupts take priority. Extend a free walk only once.
        if coasting && old.mode == Explore && !old.rolling && old.scent == 0. && memory.dash == 0
            && memory.destination == Some(old.to) && time + crate::ticks(4.) < memory.home
            && memory.then.is_none_or(|e| cat_pair(e.at) != old.to)
        {
            let speed = at.distance(old.sample(time - 1).0) * TICK_HZ as f32;
            let turn = 18. + 16. * memory.pick();
            let distance = 1.15 + 1.1 * memory.pick();
            let sign = if memory.pick() < 0.5 { -1. } else { 1. };
            for side in [sign, -sign] {
                let (x, z) = (yaw + side * turn).to_radians().sin_cos();
                let goal = at + cat_point(x, z) * distance;
                if !cat_clear(at, goal) {
                    continue;
                }
                let next = travel(Explore, goal, speed);
                if (next.bend.atan().to_degrees() + side * turn).abs() < 1. {
                    memory.destination = Some(next.to);
                    return Some(next);
                }
            }
        }
        if !finished && !matches!(old.mode, Follow | Chase | Rub) {
            return None;
        }
        // Sit and look after a friend who has just walked off.
        let seen = memory.seen.take().filter(|s| guest.or(idle).is_none() && time < s.1 + crate::ticks(3.));
        if let Some((spot, _)) = seen.filter(|_| old.mode != Explore && old.mode != Home && time < memory.home) {
            let act = if memory.recent[0] == Some(CatAct::Greet) { CatAct::Look } else { CatAct::Greet };
            memory.did(act);
            let mut p = memory.stop(act, time, at, yaw, None);
            p.face(spot);
            return Some(p);
        }
        if time >= memory.home {
            if at.distance(gate) < 0.03 {
                self.come_in(time);
                return None;
            }
            // A boot or snowball can cover the jump point itself. Once near
            // it, hold the last landing until it clears. Replanning around
            // an unreachable endpoint alternated between two opposite turns.
            if old.mode == Home && at.distance(gate) < 0.85
                && obstacles.iter().any(|o| o.at.distance(gate) + 0.001 < o.radius)
            {
                return None;
            }
            return Some(travel(Home, waypoint(gate), 0.86));
        }
        if old.mode == Explore {
            if let Some(dest) = memory.destination {
                let target = cat_flat(dest);
                if at.distance(target) > 0.08 {
                    return Some(travel(Explore, waypoint(target), 0.81));
                }
            }
        }
        let still = matches!(old.mode, Rest | Sniff);
        if memory.dash > 0 || still && mood.play * mood.energy > 0.3 && memory.pick() < 0.34 {
            if memory.dash == 0 {
                memory.dash = 2 + (3. * memory.pick()) as u8;
                memory.mood.play *= 0.6;
            }
            memory.dash -= 1;
            for _ in 0..16 {
                let goal = cat_point(memory.pick() * 6.8 - 3.4, memory.pick() * 8.5 - 5.22);
                if at.distance(goal) < 1.5 || !cat_clear(at, goal) || !cat_can_pass(at, goal, obstacles) {
                    continue;
                }
                memory.destination = Some(cat_pair(goal));
                return Some(travel(Explore, goal, 1.5 + 0.25 * memory.pick()));
            }
            memory.dash = 0;
        }
        // One thing leads to another, such as a shake after digging.
        let leads = matches!(memory.recent[0], Some(CatAct::Dig | CatAct::Roll | CatAct::Loaf | CatAct::Doze | CatAct::Spin));
        let again = still && memory.chain < 2 && memory.pick() < 0.2 + 0.5 * mood.snow + if leads { 0.35 } else { 0. };
        if !still || again {
            memory.chain += again as u8;
            let errand = memory.then.take().filter(|e| !still && at.distance(e.at) < 0.3 && memory.recent[0] != Some(e.act));
            let act = errand.map_or_else(|| memory.habit(false, false), |e| e.act);
            let mut p = memory.stop(act, time, at, yaw, None);
            if let Some(e) = errand {
                memory.did(act);
                p.face(e.toward);
            }
            return Some(p);
        }
        memory.chain = 0;
        let pace = (0.5 + 0.33 * memory.pick()) * (0.84 + 0.3 * mood.energy) + 0.14 * mood.fear;
        // See who has been standing there, or go and look at an old haunt.
        let left = memory.trace.filter(|t| (crate::ticks(3.)..crate::ticks(45.)).contains(&time.saturating_sub(t.1)));
        let errand = if left.is_some() && memory.pick() < 0.45 {
            memory.trace = None;
            left.map(|(spot, _)| CatErrand { act: CatAct::Sniff, at: spot + (at - spot).normalize_or_zero() * 0.24, toward: spot })
        } else if memory.pick() < 0.16 {
            let mut haunt = cat_haunts()[(memory.pick() * 3.) as usize % 3];
            haunt.at.x += 0.3 * memory.pick() - 0.15;
            Some(haunt)
        } else {
            None
        };
        if let Some(e) = errand.filter(|e| cat_safe(e.at) && at.distance(e.at) > 0.76 && obstacles.iter().all(|o| e.at.distance(o.at) >= o.radius)) {
            let next = waypoint(e.at);
            if at.distance(next) > 0.15 {
                memory.past = [cat_pair(e.at), memory.past[0], memory.past[1]];
                memory.destination = Some(cat_pair(e.at));
                memory.then = Some(e);
                return Some(travel(Explore, next, pace));
            }
        }
        let mut best: Option<(f32, Vector, Vector)> = None;
        let mut found = 0;
        for _ in 0..16 {
            let goal = cat_point(memory.pick() * 6.8 - 3.4, memory.pick() * 8.5 - 5.22);
            if !cat_safe(goal) || at.distance(goal) < 0.76 {
                continue;
            }
            let next = waypoint(goal);
            if at.distance(next) <= 0.15 {
                continue;
            }
            // Prefer somewhere it has not just been. A tired cat stays close.
            let fresh = memory.past.iter().map(|p| goal.distance(cat_flat(*p))).fold(3., f32::min);
            let score = fresh - 0.8 * (1. - mood.energy) * at.distance(goal);
            if best.is_none_or(|b| score > b.0) {
                best = Some((score, goal, next));
            }
            found += 1;
            if found == 3 {
                break;
            }
        }
        if let Some((_, goal, next)) = best {
            memory.past = [cat_pair(goal), memory.past[0], memory.past[1]];
            memory.destination = Some(cat_pair(goal));
            let mut path = travel(Explore, next, pace);
            if path.span >= crate::ticks(2.25) && memory.pick() < 0.5 {
                path.scent = 0.32 + 0.36 * memory.pick();
                path.span += crate::ticks(0.56);
            }
            return Some(path);
        }
        Some(travel(Sniff, at, 0.))
    }
}

impl Room {
    // The paw lands 0.56 s after turning. Recheck the actual loose prop once
    // at contact, since a player can pick it up or move it during the jump.
    fn cat_bat(&mut self, frame: &CatFrame, path: CatPath, at: Vector) {
        let Some(b) = self.cat_ball(frame, at, path.prop).filter(|b| b.index == path.prop) else { return };
        let index = b.index as usize;
        let handle = self.props[index].body;
        let body = &self.physics.bodies[handle];
        let (s, c) = path.heading.to_radians().sin_cos();
        let dir = cat_point(s, c);
        let contact = at + dir * (b.radius + 0.277);
        if !body.is_dynamic() || body.linvel().length() > 0.3 || b.at.distance(contact) > 0.11
            || (body.translation().y - frame.centre.y - b.radius).abs() > 0.11
            || !cat_clear(at, b.at) || !cat_can_pass(at, b.at, &self.cat_obstacles(frame, b.index))
        {
            return;
        }
        // Start a gentle roll, without crediting a throw to the last holder.
        let velocity = (frame.right * s + frame.forward * c) * 2.2;
        if index >= self.map.first_lump {
            let lump = index - self.map.first_lump;
            self.snow_loose(lump, velocity);
            self.snow.lumps[lump].holder = 0;
        } else {
            self.physics.bodies[handle].set_linvel(velocity, true);
        }
        self.physics.bodies[handle].set_angvel(Vector::Y.cross(velocity) / b.radius, true);
    }

    fn step_stall_cat(&mut self) {
        let cat = &self.festive.cat;
        // Between decisions keep an eye out for somebody walking up.
        let due = self.tick >= cat.memory.next;
        if self.tick < cat.until || !due && (cat.roam.is_none() || self.tick % 5 != 0) {
            return;
        }
        let Some(frame) = CatFrame::for_room(self) else { return };
        let occupied = self.players.values().any(|p| self.portrait_position(p).is_some());
        let time = self.tick - cat.delay;
        let effort = cat.effort();
        self.festive.cat.memory.mood.advance(time, effort);
        if self.festive.cat.roam.is_none() {
            self.step_cat_indoors(&frame, time, occupied);
            if self.festive.cat.roam.is_none() {
                return;
            }
        }
        let cat = &self.festive.cat;
        let path = cat.roam.unwrap();
        let (at, _) = path.sample(time);
        if cat.memory.bat_at.is_some_and(|due| time >= due) {
            self.festive.cat.memory.bat_at = None;
            if !occupied && path.mode == CatIntent::Pounce && time < path.end() {
                self.cat_bat(&frame, path, at);
            }
        }
        let m = &self.festive.cat.memory;
        let plan = if !due {
            if occupied || !cat_safe(at) {
                return;
            }
            let obstacles = self.cat_obstacles(&frame, path.prop);
            let Some(way) = self.festive.cat.make_way(time, None, &obstacles) else { return };
            Some(way)
        } else if occupied || !cat_safe(at) {
            let centre = frame.ground(self.map.point(photobooth::CENTRE.to_array()));
            let obstacles = self.cat_obstacles(&frame, -1);
            let cat = &mut self.festive.cat;
            cat.portrait_walk(time, centre, occupied, &obstacles).and_then(|p| cat.brake(time, &p, None, &obstacles).unwrap_or(Some(p)))
        } else {
            // With the yarn out it has eyes for one friend only.
            let dear = match path.act {
                CatAct::Fetch => Some(path.actor),
                CatAct::Dig => m.gift,
                _ => None,
            };
            let guest = self.cat_visitor(&frame, at, m.friend, time >= m.bored, dear);
            let ball = if path.act == CatAct::Fetch { None } else { self.cat_ball(&frame, at, if path.mode == CatIntent::Chase { path.prop } else { -1 }) };
            let obstacles = self.cat_obstacles(&frame, ball.map_or(-1, |b| b.index));
            self.festive.cat.decide(time, guest, ball, &obstacles)
        };
        let cat = &mut self.festive.cat;
        cat.memory.next = self.tick + crate::ticks(0.1);
        if let Some(plan) = plan {
            cat.roam = Some(plan);
            cat.temper = cat.memory.mood.temper();
            cat.memory.bat_at = (plan.mode == CatIntent::Pounce && plan.prop >= 0).then_some(plan.start + plan.turn + crate::ticks(0.56));
            // Look again before a short leg starts to brake.
            let coast = (plan.turn + plan.span).saturating_sub(crate::ticks(0.3));
            cat.memory.next = self.tick
                + if plan.mode == CatIntent::Follow { coast.clamp(crate::ticks(0.14), crate::ticks(0.38)) } else { crate::ticks(0.14) };
            self.revision += 1;
        } else if cat.roam.is_none() {
            self.revision += 1;
        }
        if let Some(due) = cat.memory.bat_at {
            cat.memory.next = cat.memory.next.min(due + cat.delay);
        }
    }
}
