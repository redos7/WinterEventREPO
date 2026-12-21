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
        let angle = cat_angle(self.heading + entry - self.yaw);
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
        }
    }

    fn playable(self, time: u64) -> bool {
        matches!(self.mode, CatIntent::Rest | CatIntent::Sniff) && time >= self.start + crate::ticks(0.35)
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

#[derive(Default)]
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
}
impl CatMemory {
    fn pick(&mut self) -> f32 {
        self.seed = self.seed.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
        ((self.seed >> 40) as u32) as f32 / 16777216.
    }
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
}
#[derive(Clone, Copy)]
struct CatBall {
    index: i32,
    at: Vector,
    velocity: Vector,
    radius: f32,
}

impl Room {
    fn cat_visitor(&self, frame: &CatFrame, at: Vector, fav: i32, bored: bool) -> Option<CatVisitor> {
        let mut best = None;
        let mut score = 5.4;
        for (&id, p) in &self.players {
            if p.seat.is_some() || p.tumble.is_some() || p.role.flying || p.removed {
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
            if id == fav && bored && velocity.length() < 0.24 {
                continue;
            }
            // Keep one visitor through a pass. Only a substantially nearer guest
            // can attract attention while the cat is still approaching.
            let rank = distance - if id == fav { 1.7 } else { 0. };
            if rank < score {
                let (s, c) = p.input.as_ref().map_or(0., |i| i.yaw).to_radians().sin_cos();
                score = rank;
                best = Some(CatVisitor { id, at: spot, velocity, right: frame.flat(cat_point(c, -s)) });
            }
        }
        best
    }

    fn cat_obstacles(&self, frame: &CatFrame, chasing: i32) -> Vec<CatObstacle> {
        let mut nearby = Vec::new();
        let mut add = |at: Vector, radius| {
            let spot = frame.ground(at);
            if (-4.1..8.3).contains(&spot.x) && (-6.0..4.0).contains(&spot.z) && (0.0..1.65).contains(&(at.y - frame.centre.y)) {
                nearby.push(CatObstacle { at: spot, radius });
            }
        };
        for p in self.players.values() {
            if !p.removed && !p.role.flying {
                add(self.physics.bodies[p.body].translation(), 0.465);
            }
        }
        let mut ball = |index: usize, radius: f32| {
            if index as i32 != chasing {
                add(self.physics.bodies[self.props[index].body].translation(), radius + 0.264);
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
        use CatIntent::*;
        let old = self.roam?;
        let (at, yaw) = old.sample(time);
        let moving = time > old.start + old.turn && time + crate::ticks(0.09) < old.end() && old.from != old.to;
        let travel = |kind, to, pace| CatPath::new(kind, time, at, yaw, to, pace, moving, obstacles);
        let waypoint = |goal| cat_around(at, cat_waypoint(at, goal), obstacles);
        let memory = &mut self.memory;
        let approach = memory.approach.take();
        let finished = time >= old.end();
        let same_goal = |kind, to: Vector| !finished && old.mode == kind && cat_flat(old.to).distance(to) < 0.23;
        if old.mode == Pounce && !finished || time < memory.startled_until && !finished {
            return None;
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
                    return Some(path);
                }
            }
        }
        if old.mode != Home && time >= memory.chase_after {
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
        // A stationary guest gets a flank pass. Approach along the outside of
        // one boot, then brush past it. Abort if the guest moves out from under us.
        if let Some(g) = guest.filter(|_| old.mode != Home && time < memory.home) {
            if memory.friend != g.id || g.velocity.length() > 0.25 {
                memory.friend = g.id;
                memory.bored = time + crate::ticks(8.);
            }
            let near = at.distance(g.at);
            let slow = g.velocity.length() < 0.34;
            if old.mode == Rub && !finished && old.actor == g.id && slow && near < 0.58 {
                return None;
            }
            if slow && time >= memory.rub_after {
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
                        memory.rub_after = time + crate::ticks(9. + 9. * memory.pick() as f64);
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
            if cat_safe(target) && at.distance(target) > 0.21 && (!slow || near > 0.72) {
                let next = waypoint(target);
                if same_goal(Follow, next) && old.actor == g.id {
                    return None;
                }
                let mut p = travel(Follow, next, if slow { 0.87 } else { 1.52 });
                p.actor = g.id;
                return Some(p);
            }
            if near < 0.93 && (finished || !matches!(old.mode, Rest | Sniff)) {
                let mut p = travel(Rest, at, 0.);
                p.actor = g.id;
                p.span = crate::ticks(2.4 + 2.7 * memory.pick() as f64);
                return Some(p);
            }
        }

        // Once the next leg is visible past a corner, start steering onto
        // it before the braking ramp. Keep a full stop for a tight reversal.
        let gate = cat_flat([-0.04, -2.28]);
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
        // Sometimes carry the last stride into another sweep. Guest and
        // snowball interrupts take priority. Extend a free walk only once.
        if coasting && old.mode == Explore && !old.rolling && old.scent == 0.
            && memory.destination == Some(old.to) && time + crate::ticks(4.) < memory.home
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
        if time >= memory.home {
            if at.distance(gate) < 0.03 {
                // Resume on the counter approach. The blanket and interior still
                // use the tested jump clearances, independently of time spent out.
                self.house = time as i64 - crate::ticks(18.3) as i64;
                self.roam = None;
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
        if matches!(old.mode, Explore | Follow | Chase | Rub | Pounce) {
            let choice = memory.pick();
            let glance = old.mode == Explore && choice > 0.78;
            let mut p = travel(if choice < 0.58 { Sniff } else { Rest }, at, 0.);
            let duration = memory.pick() as f64;
            p.span = crate::ticks(if glance { 0.95 + duration * 0.6 } else { 2.1 + duration * 3.2 });
            return Some(p);
        }
        for _ in 0..16 {
            let goal = cat_point(memory.pick() * 6.8 - 3.4, memory.pick() * 8.5 - 5.22);
            if !cat_safe(goal) || at.distance(goal) < 0.76 {
                continue;
            }
            let next = waypoint(goal);
            if at.distance(next) > 0.15 {
                memory.destination = Some(cat_pair(goal));
                let mut path = travel(Explore, next, 0.55 + 0.34 * memory.pick());
                if path.span >= crate::ticks(2.25) && memory.pick() < 0.5 {
                    path.scent = 0.32 + 0.36 * memory.pick();
                    path.span += crate::ticks(0.56);
                }
                return Some(path);
            }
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
        if self.tick < cat.until || self.tick < cat.memory.next {
            return;
        }
        let Some(frame) = CatFrame::for_room(self) else { return };
        let occupied = self.players.values().any(|p| self.portrait_position(p).is_some());
        let time = self.tick - cat.delay;
        if cat.roam.is_none() {
            let phase = (time as i64 - cat.house) as u64 % cat_period();
            let apron = crate::ticks(11.54);
            // A quiet observer can watch the nap. Wake for a close footstep,
            // a fast approach or a moving ball, leaving time to uncurl.
            if phase > crate::ticks(1.5) && phase < crate::ticks(6.5) {
                let bed = cat_point(-1.90, -0.88);
                let awake = occupied || self.cat_visitor(&frame, bed, 0, false).is_some_and(|g| {
                    let offset = bed - g.at;
                    let range = offset.length();
                    range < 0.85 || (range < 2.8 && g.velocity.dot(offset) > 1.6 * range)
                }) || self.cat_ball(&frame, bed, -1).is_some();
                if awake {
                    self.festive.cat.house -= (crate::ticks(8.12) - phase) as i64;
                    self.revision += 1;
                }
            }
            // Wash and Greet share the same seated counter pose. Once dry,
            // keep a quiet guest company instead of always ducking behind
            // the till. The new origin also drives reach and late joins.
            if (crate::ticks(26.50)..crate::ticks(26.68)).contains(&phase) {
                let counter = cat_point(0., -1.105);
                if occupied || self.cat_visitor(&frame, counter, 0, false).is_some_and(|g|
                    g.at.z < counter.z && g.at.distance(counter) < 1.55 && g.velocity.length() < 0.4)
                {
                    self.festive.cat.house -= (crate::ticks(39.22) - phase) as i64;
                    self.revision += 1;
                }
            }
            if phase < apron || phase >= crate::ticks(12.36) {
                self.festive.cat.memory.next = self.tick + crate::ticks(0.1);
                return;
            }
            let cat = &mut self.festive.cat;
            let start = cat_point(-1.93, -1.97);
            cat.roam = Some(CatPath::new(CatIntent::Sniff, time, start, 125., start, 0., false, &[]));
            cat.memory.seed ^= self.epoch ^ self.tick;
            cat.memory.home = time + crate::ticks(32. + 24. * cat.memory.pick() as f64);
            cat.memory.bored = time + crate::ticks(7.);
            self.revision += 1;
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
        let plan = if occupied || !cat_safe(at) {
            let centre = frame.ground(self.map.point(photobooth::CENTRE.to_array()));
            let obstacles = self.cat_obstacles(&frame, -1);
            self.festive.cat.portrait_walk(time, centre, occupied, &obstacles)
        } else {
            let guest = self.cat_visitor(&frame, at, m.friend, time >= m.bored);
            let ball = self.cat_ball(&frame, at, if path.mode == CatIntent::Chase { path.prop } else { -1 });
            let obstacles = self.cat_obstacles(&frame, ball.map_or(-1, |b| b.index));
            self.festive.cat.decide(time, guest, ball, &obstacles)
        };
        let cat = &mut self.festive.cat;
        cat.memory.next = self.tick + crate::ticks(0.1);
        if let Some(plan) = plan {
            cat.roam = Some(plan);
            cat.memory.bat_at = (plan.mode == CatIntent::Pounce).then_some(plan.start + plan.turn + crate::ticks(0.56));
            cat.memory.next =
                self.tick + crate::ticks(if plan.mode == CatIntent::Follow { 0.38 } else { 0.14 });
            self.revision += 1;
        } else if cat.roam.is_none() {
            self.revision += 1;
        }
        if let Some(due) = cat.memory.bat_at {
            cat.memory.next = cat.memory.next.min(due + cat.delay);
        }
    }
}
