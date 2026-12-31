// Where a fox can go, and how she goes there. The line, the speed and the strides are worked out exactly as in Mod/FoxWay.cs:
// change them together (the test `the_mod_goes_the_same_way` holds numbers printed by the mod's own code).

#[derive(Clone, Copy, Debug, PartialEq)]
struct FoxGait {
    name: &'static str,
    stride: f32,
    speed: f32,
    push: f32,
}
const FOX_WALK: FoxGait = FoxGait { name: "walk", stride: 0.47, speed: 0.8, push: 1.6 };
const FOX_TROT: FoxGait = FoxGait { name: "trot", stride: 0.74, speed: 1.9, push: 2.6 };
const FOX_RUN: FoxGait = FoxGait { name: "run", stride: 1.75, speed: 5.2, push: 6.5 };
const FOX_BOUND: FoxGait = FoxGait { name: "bound", stride: 1.05, speed: 2.5, push: 5. };
const FOX_SLINK: FoxGait = FoxGait { name: "slink", stride: 0.42, speed: 0.7, push: 1.6 };
const FOX_STALK: FoxGait = FoxGait { name: "stalk", stride: 0.38, speed: 0.32, push: 0.9 };
impl FoxGait {
    fn stride_at(&self, v: f32) -> f32 {
        self.stride * (0.45 + 0.55 * (v / self.speed).min(1.2))
    }
}

type FoxSpot = [f32; 2];
fn far(a: FoxSpot, b: FoxSpot) -> f32 {
    (a[0] - b[0]).hypot(a[1] - b[1])
}
fn toward(a: FoxSpot, b: FoxSpot) -> f32 {
    (b[0] - a[0]).atan2(b[1] - a[1]).to_degrees()
}
fn ahead(a: FoxSpot, yaw: f32, by: f32) -> FoxSpot {
    let (s, c) = yaw.to_radians().sin_cos();
    [a[0] + s * by, a[1] + c * by]
}
/// The nearest whole centimetre: what is sent is what is reckoned with.
fn cm(v: FoxSpot) -> FoxSpot {
    v.map(|x| (x * 100.).round() / 100.)
}

#[derive(Clone, Debug)]
struct FoxWay {
    gait: FoxGait,
    points: Vec<FoxSpot>,
    line: Vec<FoxSpot>,
    mark: Vec<f32>,
    v0: f32,
    v: f32,
    v1: f32,
    asked: f32,
    phase0: f32,
    t0: f32,
    t1: f32,
    d0: f32,
    d1: f32,
    seconds: f32,
}
impl FoxWay {
    fn new(points: Vec<FoxSpot>, gait: FoxGait, enter: f32, cruise: f32, leave: f32, phase0: f32) -> Self {
        let points: Vec<FoxSpot> = points.into_iter().map(cm).collect();
        let mut line: Vec<FoxSpot> = Vec::new();
        for i in 0..points.len() {
            if i == 0 || i + 1 == points.len() {
                line.push(points[i]);
                continue;
            }
            let (p, a, b) = (points[i], points[i - 1], points[i + 1]);
            let (la, lb) = (far(a, p), far(b, p));
            let r = 0.9f32.min(0.46 * la.min(lb));
            if r < 0.02 {
                line.push(p);
                continue;
            }
            let from = [p[0] + (a[0] - p[0]) * (r / la), p[1] + (a[1] - p[1]) * (r / la)];
            let to = [p[0] + (b[0] - p[0]) * (r / lb), p[1] + (b[1] - p[1]) * (r / lb)];
            for k in 0..=8 {
                let u = k as f32 / 8.;
                let (x, y, z) = ((1. - u) * (1. - u), 2. * u * (1. - u), u * u);
                line.push([from[0] * x + p[0] * y + to[0] * z, from[1] * x + p[1] * y + to[1] * z]);
            }
        }
        let mut mark = vec![0.; line.len()];
        for i in 1..line.len() {
            mark[i] = mark[i - 1] + far(line[i], line[i - 1]);
        }
        let length = *mark.last().unwrap();
        let (v0, v1, push) = (enter, leave, gait.push);
        let top = ((2. * push * length + v0 * v0 + v1 * v1) * 0.5).max(0.0001).sqrt();
        let v = cruise.min(top).max(0.05);
        let (t0, t1) = ((v - v0).abs() / push, (v - v1).abs() / push);
        let (d0, d1) = ((v0 + v) * 0.5 * t0, (v + v1) * 0.5 * t1);
        let seconds = t0 + t1 + (length - d0 - d1).max(0.) / v;
        FoxWay { gait, points, line, mark, v0, v, v1, asked: cruise, phase0, t0, t1, d0, d1, seconds }
    }
    fn length(&self) -> f32 {
        *self.mark.last().unwrap()
    }
    fn speed_at(&self, t: f32) -> f32 {
        if t <= 0. {
            self.v0
        } else if t >= self.seconds {
            self.v1
        } else if t < self.t0 {
            self.v0 + (self.v - self.v0) * t / self.t0
        } else if t > self.seconds - self.t1 {
            self.v1 + (self.v - self.v1) * (self.seconds - t) / self.t1
        } else {
            self.v
        }
    }
    fn gone(&self, t: f32) -> f32 {
        let t = t.clamp(0., self.seconds);
        if t < self.t0 {
            return (self.v0 + self.speed_at(t)) * 0.5 * t;
        }
        let rest = self.seconds - t;
        if rest < self.t1 {
            return self.length() - (self.v1 + self.speed_at(t)) * 0.5 * rest;
        }
        self.length().min(self.d0 + (t - self.t0) * self.v)
    }
    /// Strides done at the end: where the next way takes up the beat.
    fn phase(&self, t: f32) -> f32 {
        const STEPS: usize = 96;
        let h = self.seconds / STEPS as f32;
        let mut sum = self.phase0;
        let upto = t.min(self.seconds);
        for i in 0..STEPS {
            let v = self.speed_at((i as f32 + 0.5) * h);
            let part = ((upto - i as f32 * h) / h).clamp(0., 1.);
            sum += v / self.gait.stride_at(v) * h * part;
        }
        sum
    }
    fn heading(&self, mut i: usize) -> FoxSpot {
        let step = |i: usize| {
            let (a, b) = (self.line[i], self.line[i + 1]);
            let l = far(a, b);
            (l > 1e-4).then(|| [(b[0] - a[0]) / l, (b[1] - a[1]) / l])
        };
        while i + 1 < self.line.len() {
            if let Some(d) = step(i) {
                return d;
            }
            i += 1;
        }
        (0..self.line.len() - 1).rev().find_map(step).unwrap_or([0., 1.])
    }
    fn at(&self, s: f32) -> FoxSpot {
        let n = self.line.len();
        if n == 1 {
            return self.line[0];
        }
        let past = |p: FoxSpot, d: FoxSpot, by: f32| [p[0] + d[0] * by, p[1] + d[1] * by];
        if s <= 0. {
            return past(self.line[0], self.heading(0), s);
        }
        if s >= self.length() {
            return past(self.line[n - 1], self.heading(n - 2), s - self.length());
        }
        let b = self.mark.partition_point(|m| *m <= s).clamp(1, n - 1);
        let u = (s - self.mark[b - 1]) / (self.mark[b] - self.mark[b - 1]).max(1e-6);
        let (p, q) = (self.line[b - 1], self.line[b]);
        [p[0] + (q[0] - p[0]) * u, p[1] + (q[1] - p[1]) * u]
    }
    /// Her middle and her heading: she lies along the line from the hips to the shoulders.
    fn body(&self, s: f32) -> (FoxSpot, f32) {
        let (a, b) = (self.at(s + 0.19), self.at(s - 0.19));
        ([(a[0] + b[0]) * 0.5, (a[1] + b[1]) * 0.5], toward(b, a))
    }
}

/// The ground of the estate as a fox sees it, in cells of half a metre: how high it is and whether she fits there.
#[derive(Clone, Debug, Default)]
pub struct FoxGround {
    x0: f32,
    z0: f32,
    nx: usize,
    nz: usize,
    /// Centimetres.
    y: Vec<i16>,
    /// Bits below.
    kind: Vec<u8>,
    /// Which piece of ground a cell belongs to: from one piece to another there is no way.
    part: Vec<u16>,
    /// Which of the eight steps of FOX_ROUND she can take from a cell, and what it costs to tread on one.
    step: Vec<u8>,
    price: Vec<f32>,
}
const FOX_ROUND: [(isize, isize); 8] = [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)];
const FOX_CELL: f32 = 0.5;
const FOX_OPEN: u8 = 1;
const FOX_ICE: u8 = 2;
const FOX_RAIL: u8 = 4;
/// Beside something: she likes to go there when she is wary, and never lies down in the middle of it.
const FOX_EDGE: u8 = 8;
/// Deep, untrodden snow.
const FOX_DEEP: u8 = 16;

impl FoxGround {
    fn new(map: &Map, physics: &PhysicsWorld) -> Self {
        let [x0, z0, x1, z1] = map.bounds;
        let (nx, nz) = (((x1 - x0) / FOX_CELL) as usize, ((z1 - z0) / FOX_CELL) as usize);
        let mut g = FoxGround { x0, z0, nx, nz, y: vec![0; nx * nz], kind: vec![0; nx * nz], part: vec![0; nx * nz], step: vec![0; nx * nz], price: vec![0.; nx * nz] };
        let body = SharedShape::ball(0.21);
        let filter = || QueryFilter::only_fixed().exclude_sensors();
        let [ox, oy, oz] = map.origin;
        for j in 0..nz {
            for i in 0..nx {
                let (x, z) = (x0 + (i as f32 + 0.5) * FOX_CELL, z0 + (j as f32 + 0.5) * FOX_CELL);
                let flat = map.snow.iter().filter(|s| x >= s.min[0] && x <= s.max[0] && z >= s.min[1] && z <= s.max[1]).map(|s| s.top).fold(f32::NAN, f32::max);
                let ice = map.icy(x + ox, oy - 0.45, z + oz) || map.icy(x + ox, oy - 0.31, z + oz);
                let drift = map.drifts.top(x, z).filter(|y| (-0.9..1.4).contains(y));
                let Some(y) = (match (flat.is_nan(), drift) {
                    (true, None) => None,
                    (true, Some(d)) => Some(d),
                    (false, None) => Some(flat),
                    (false, Some(d)) => Some(flat.max(d)),
                }) else { continue };
                let k = j * nx + i;
                g.y[k] = (y * 100.).round() as i16;
                // Low and long as she is: nothing solid between her belly and the tips of her ears.
                let clear = [0.34, 0.56].iter().all(|h| {
                    physics.intersect_shape(Pose::from_translation(Vector::new(x + ox, y + oy + h, z + oz)), &body, filter()).next().is_none()
                });
                if clear {
                    g.kind[k] = FOX_OPEN | if ice { FOX_ICE } else { 0 };
                }
            }
        }
        for w in map.express_path.windows(2) {
            let (a, b) = ([w[0][0], w[0][2]], [w[1][0], w[1][2]]);
            if w[0][1] > 0.9 {
                continue;
            }
            let steps = (far(a, b) / 0.25).ceil().max(1.) as usize;
            for s in 0..=steps {
                let u = s as f32 / steps as f32;
                let p = [a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u];
                g.each(p, 1.5, |kind, _| *kind |= FOX_RAIL);
            }
        }
        // What stands beside something, and where nobody treads.
        let open = g.kind.clone();
        for j in 0..nz {
            for i in 0..nx {
                let k = j * nx + i;
                if open[k] & FOX_OPEN == 0 {
                    continue;
                }
                let near = |r: isize| (-r..=r).any(|b| (-r..=r).any(|a| {
                    let (i, j) = (i as isize + a, j as isize + b);
                    i < 0 || j < 0 || i >= nx as isize || j >= nz as isize || open[j as usize * nx + i as usize] & FOX_OPEN == 0
                }));
                if near(1) {
                    g.kind[k] |= FOX_EDGE;
                }
                if g.y[k] <= -25 && open[k] & (FOX_ICE | FOX_RAIL) == 0 && !near(1) {
                    g.kind[k] |= FOX_DEEP;
                }
            }
        }
        for k in 0..nx * nz {
            let extra = |what: u8, more: f32| if g.kind[k] & what != 0 { more } else { 0. };
            g.price[k] = extra(FOX_EDGE, 0.5) + extra(FOX_RAIL, 2.5) + extra(FOX_ICE, 1.5);
            g.step[k] = (0..8).filter(|s| g.steps(k, FOX_ROUND[*s])).fold(0, |all, s| all | 1 << s);
        }
        let (mut part, mut edge) = (0, vec![]);
        for k in 0..nx * nz {
            if g.kind[k] & FOX_OPEN == 0 || g.part[k] != 0 {
                continue;
            }
            part += 1;
            g.part[k] = part;
            edge.push(k);
            while let Some(k) = edge.pop() {
                for (s, (di, dj)) in FOX_ROUND.iter().enumerate() {
                    let n = (k as isize + dj * nx as isize + di) as usize;
                    if g.step[k] & 1 << s != 0 && g.part[n] == 0 {
                        g.part[n] = part;
                        edge.push(n);
                    }
                }
            }
        }
        g
    }
    fn steps(&self, k: usize, (di, dj): (isize, isize)) -> bool {
        let (i, j) = ((k % self.nx) as isize, (k / self.nx) as isize);
        let (a, c) = (i + di, j + dj);
        if a < 0 || c < 0 || a >= self.nx as isize || c >= self.nz as isize {
            return false;
        }
        let open = |i: isize, j: isize| self.kind[j as usize * self.nx + i as usize] & FOX_OPEN != 0;
        // No squeezing between two corners.
        open(i, j) && open(a, c) && (self.y[c as usize * self.nx + a as usize] - self.y[k]).abs() <= 30 && (di == 0 || dj == 0 || open(a, j) && open(i, c))
    }
    fn each(&mut self, p: FoxSpot, r: f32, mut f: impl FnMut(&mut u8, f32)) {
        let n = (r / FOX_CELL).ceil() as isize;
        let (ci, cj) = (((p[0] - self.x0) / FOX_CELL).floor() as isize, ((p[1] - self.z0) / FOX_CELL).floor() as isize);
        for j in cj - n..=cj + n {
            for i in ci - n..=ci + n {
                if i < 0 || j < 0 || i >= self.nx as isize || j >= self.nz as isize {
                    continue;
                }
                let c = self.centre((j as usize) * self.nx + i as usize);
                let d = far(c, p);
                if d <= r {
                    f(&mut self.kind[j as usize * self.nx + i as usize], d);
                }
            }
        }
    }
    fn cell(&self, p: FoxSpot) -> Option<usize> {
        let (i, j) = ((p[0] - self.x0) / FOX_CELL, (p[1] - self.z0) / FOX_CELL);
        (i >= 0. && j >= 0. && i < self.nx as f32 && j < self.nz as f32).then(|| j as usize * self.nx + i as usize)
    }
    fn centre(&self, k: usize) -> FoxSpot {
        [self.x0 + ((k % self.nx) as f32 + 0.5) * FOX_CELL, self.z0 + ((k / self.nx) as f32 + 0.5) * FOX_CELL]
    }
    fn kind(&self, p: FoxSpot) -> u8 {
        self.cell(p).map_or(0, |k| self.kind[k])
    }
    fn open(&self, p: FoxSpot) -> bool {
        self.kind(p) & FOX_OPEN != 0
    }
    fn height(&self, p: FoxSpot) -> f32 {
        self.cell(p).map_or(0., |k| self.y[k] as f32 / 100.)
    }
    /// Straight over open ground, with no step she could not take.
    fn clear(&self, a: FoxSpot, b: FoxSpot) -> bool {
        let n = (far(a, b) / 0.17).ceil().max(1.) as usize;
        let mut last = self.height(a);
        (0..=n).all(|i| {
            let u = i as f32 / n as f32;
            let p = [a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u];
            let y = self.height(p);
            let ok = self.open(p) && (y - last).abs() < 0.34;
            last = y;
            ok
        })
    }
    /// The nearest open cell.
    fn near(&self, p: FoxSpot, r: f32) -> Option<FoxSpot> {
        if self.open(p) {
            return Some(p);
        }
        let n = (r / FOX_CELL).ceil() as isize;
        let (ci, cj) = (((p[0] - self.x0) / FOX_CELL).floor() as isize, ((p[1] - self.z0) / FOX_CELL).floor() as isize);
        let mut best: Option<(f32, FoxSpot)> = None;
        for j in (cj - n).max(0)..=(cj + n).min(self.nz as isize - 1) {
            for i in (ci - n).max(0)..=(ci + n).min(self.nx as isize - 1) {
                let k = j as usize * self.nx + i as usize;
                let c = self.centre(k);
                let d = far(c, p);
                if self.kind[k] & FOX_OPEN != 0 && d <= r && best.is_none_or(|b| d < b.0) {
                    best = Some((d, c));
                }
            }
        }
        best.map(|b| b.1)
    }
    /// A way from here to there round everything that stands and, dearly, past everybody who is about. `shy` is how much she
    /// minds them. The points of it, or nothing when there is none.
    fn way(&self, from: FoxSpot, to: FoxSpot, shun: &[(FoxSpot, f32)], shy: f32) -> Option<Vec<FoxSpot>> {
        let from_open = self.near(from, 1.6)?;
        let to_open = self.near(to, 1.2)?;
        // Not nearer to anybody than she likes, or than she is already. Whoever is farther off than that needs no root.
        let free = |a: FoxSpot, b: FoxSpot| (shy <= 0. || shun.iter().all(|(g, r)| { let d = fox_gap(a, b, *g); d >= r * r || d.sqrt() >= r.min(far(a, *g) - 0.05).min(far(b, *g) + 0.4) })) && self.clear(a, b);
        if self.open(from) && self.open(to) && free(from, to) && !self.crosses(from, to, FOX_RAIL) {
            return Some(vec![from, to]);
        }
        let (start, goal) = (self.cell(from_open)?, self.cell(to_open)?);
        if self.part[start] != self.part[goal] {
            return None;
        }
        thread_local!(static BOARD: std::cell::RefCell<FoxBoard> = Default::default());
        BOARD.with(|b| {
            let b = &mut *b.borrow_mut();
            b.fresh(self.nx * self.nz);
            // What it costs to pass near somebody is laid on the board once: a search looks at thousands of cells, and there may be sixty guests.
            if shy > 0. {
                for (g, r) in shun {
                    let to = |v: f32, o: f32, n: usize| (((v - o) / FOX_CELL).floor().max(0.) as usize).min(n);
                    let (first, last) = (to(g[0] - r, self.x0, self.nx), to(g[0] + r + FOX_CELL, self.x0, self.nx));
                    let (square, most, less) = (r * r, shy * 9., shy * 9. / r);
                    for j in to(g[1] - r, self.z0, self.nz)..to(g[1] + r + FOX_CELL, self.z0, self.nz) {
                        let z = self.z0 + (j as f32 + 0.5) * FOX_CELL - g[1];
                        for i in first..last {
                            let x = self.x0 + (i as f32 + 0.5) * FOX_CELL - g[0];
                            let d = x * x + z * z;
                            if d < square {
                                b.shun(j * self.nx + i, most - less * d.sqrt());
                            }
                        }
                    }
                }
            }
            let end = self.centre(goal);
            let (gi, gj) = ((goal % self.nx) as isize, (goal / self.nx) as isize);
            // The shortest there could be with these eight steps.
            let reach = |i: isize, j: isize| {
                let (x, z) = ((i - gi).abs() as f32, (j - gj).abs() as f32);
                x.max(z) + 0.4142 * x.min(z)
            };
            b.set(start, 0., start);
            b.heap.push(FoxNode(reach((start % self.nx) as isize, (start / self.nx) as isize), start));
            while let Some(FoxNode(_, k)) = b.heap.pop() {
                if k == goal {
                    break;
                }
                if !b.close(k) {
                    continue;
                }
                let (i, j, so_far) = ((k % self.nx) as isize, (k / self.nx) as isize, b.cost(k));
                for (s, (di, dj)) in FOX_ROUND.iter().enumerate() {
                    if self.step[k] & 1 << s == 0 {
                        continue;
                    }
                    let n = (k as isize + dj * self.nx as isize + di) as usize;
                    let g = so_far + if s < 4 { 1. } else { 1.4142 } + self.price[n] + b.shunned(n);
                    if g < b.cost(n) {
                        b.set(n, g, k);
                        b.heap.push(FoxNode(g + reach(i + di, j + dj), n));
                    }
                }
            }
            if b.cost(goal) == f32::INFINITY {
                return None;
            }
            let mut cells = vec![goal];
            while *cells.last().unwrap() != start {
                cells.push(b.before(*cells.last().unwrap()));
            }
            cells.reverse();
            let mut path: Vec<FoxSpot> = cells.iter().map(|k| self.centre(*k)).collect();
            path[0] = from;
            *path.last_mut().unwrap() = if self.open(to) { to } else { end };
            Some(self.pull(path, &free))
        })
    }
    fn crosses(&self, a: FoxSpot, b: FoxSpot, what: u8) -> bool {
        let n = (far(a, b) / 0.4).ceil().max(1.) as usize;
        (0..=n).any(|i| {
            let u = i as f32 / n as f32;
            self.kind([a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u]) & what != 0
        })
    }
    /// Straight where it can be straight, and corners she can round without brushing anything.
    fn pull(&self, path: Vec<FoxSpot>, free: &dyn Fn(FoxSpot, FoxSpot) -> bool) -> Vec<FoxSpot> {
        let mut out = vec![path[0]];
        let mut i = 0;
        while i + 1 < path.len() {
            let mut j = path.len() - 1;
            while j > i + 1 && !free(path[i], path[j]) {
                j -= (1 + (j - i) / 12).min(j - i - 1);
            }
            out.push(path[j]);
            i = j;
        }
        // A corner is cut by a curve inside of it. Where that curve would touch something, two more points hold it out.
        let mut k = 1;
        while k + 1 < out.len() && out.len() < 40 {
            let (a, p, b) = (out[k - 1], out[k], out[k + 1]);
            let r = 0.9f32.min(0.46 * far(a, p).min(far(b, p)));
            let q = |o: FoxSpot, l: f32| [p[0] + (o[0] - p[0]) * l / far(o, p).max(1e-4), p[1] + (o[1] - p[1]) * l / far(o, p).max(1e-4)];
            let mid = |l: f32| { let (x, y) = (q(a, l), q(b, l)); [(x[0] + y[0]) * 0.25 + p[0] * 0.5, (x[1] + y[1]) * 0.25 + p[1] * 0.5] };
            if r > 0.3 && !(self.open(mid(r)) && self.clear(q(a, r), mid(r)) && self.clear(mid(r), q(b, r))) {
                out.splice(k..=k, [q(a, 0.42), p, q(b, 0.42)]);
                k += 2;
            }
            k += 1;
        }
        out
    }
}
/// How near the straight line from a to b comes to somebody, squared.
fn fox_gap(a: FoxSpot, b: FoxSpot, p: FoxSpot) -> f32 {
    let (dx, dz) = (b[0] - a[0], b[1] - a[1]);
    let l = dx * dx + dz * dz;
    let t = if l < 1e-9 { 0. } else { (((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / l).clamp(0., 1.) };
    let (x, z) = (a[0] + dx * t - p[0], a[1] + dz * t - p[1]);
    x * x + z * z
}

#[derive(PartialEq)]
struct FoxNode(f32, usize);
impl Eq for FoxNode {}
impl PartialOrd for FoxNode {
    fn partial_cmp(&self, o: &Self) -> Option<std::cmp::Ordering> {
        Some(self.cmp(o))
    }
}
impl Ord for FoxNode {
    fn cmp(&self, o: &Self) -> std::cmp::Ordering {
        o.0.total_cmp(&self.0).then(self.1.cmp(&o.1))
    }
}
/// The board of a search, kept from one to the next so that nothing has to be wiped.
#[derive(Default)]
struct FoxBoard {
    round: u32,
    seen: Vec<u32>,
    shut: Vec<u32>,
    cost: Vec<f32>,
    from: Vec<u32>,
    near: Vec<(u32, f32)>,
    heap: std::collections::BinaryHeap<FoxNode>,
}
impl FoxBoard {
    fn fresh(&mut self, n: usize) {
        if self.seen.len() != n {
            *self = FoxBoard { seen: vec![0; n], shut: vec![0; n], cost: vec![0.; n], from: vec![0; n], near: vec![(0, 0.); n], ..Default::default() };
        }
        self.round += 1;
        self.heap.clear();
    }
    fn cost(&self, k: usize) -> f32 {
        if self.seen[k] == self.round { self.cost[k] } else { f32::INFINITY }
    }
    fn set(&mut self, k: usize, cost: f32, from: usize) {
        self.seen[k] = self.round;
        self.cost[k] = cost;
        self.from[k] = from as u32;
    }
    fn shun(&mut self, k: usize, by: f32) {
        let v = &mut self.near[k];
        *v = (self.round, if v.0 == self.round { v.1 + by } else { by });
    }
    fn shunned(&self, k: usize) -> f32 {
        if self.near[k].0 == self.round { self.near[k].1 } else { 0. }
    }
    fn before(&self, k: usize) -> usize {
        self.from[k] as usize
    }
    fn close(&mut self, k: usize) -> bool {
        std::mem::replace(&mut self.shut[k], self.round) != self.round
    }
}
