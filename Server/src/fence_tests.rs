//! (2.25 motion) A running jump along the express yard fence (map: x 33.30..33.43, top 1.14 m, z -46.6..-15.9): the
//! stand's "running back" jump (crawl-b, 120 ms) brushed its top on the way up.
use super::*;

struct Runner {
    r: Room,
    first: u32,
}
impl Runner {
    /// Standing at `at` (map x, z) on the wing floor, settled.
    fn new(at: [f32; 2]) -> Self {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("fence".into(), map.clone(), 1).unwrap();
        r.open = true;
        r.join(1, "runner".into()).unwrap();
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(map.point([at[0], 0.9, at[1]]), true);
        let mut c = Self { r, first: 1 };
        for _ in 0..crate::ticks(1.) {
            c.tick([0., 0.], false, false);
        }
        c
    }
    fn tick(&mut self, direction: [f32; 2], sprint: bool, jump: bool) {
        let flags = (if jump { 1. } else { 0. }) + (if sprint { 4. } else { 0. });
        let runs = vec![[direction[0], direction[1], 0., 0., flags, 1.]];
        self.r.input(1, Input { seq: self.first, direction, sprint, cmds: Some(crate::commands::Commands { first: self.first, runs }), ..Default::default() }).unwrap();
        self.first += 1;
        self.r.step();
    }
    fn at(&self) -> Vector {
        self.r.physics.bodies[self.r.players[&1].body].translation()
    }
}

/// The stand's run: sprinting back from the fence's end (32.70, -14.93), along (0.425, -0.905), into the fence, a jump
/// pressed after 0.5 s. Returns the rise of the feet over where they left, and the ticks the footing held in the air.
fn run_back(at: [f32; 2], direction: [f32; 2], trace: bool) -> (f32, u32) {
    let mut c = Runner::new(at);
    let floor = c.at().y;
    let (mut peak, mut held, mut up) = (floor, 0u32, false);
    for t in 0..crate::ticks(1.6) {
        let keys = if t < crate::ticks(0.9) { direction } else { [0., 0.] };
        c.tick(keys, true, t == crate::ticks(0.5));
        let p = &c.r.players[&1];
        let y = c.at().y;
        up |= y > floor + 0.05;
        if up && y > floor + 0.3 && p.grounded {
            held += 1;
        }
        peak = peak.max(y);
        if trace && t >= crate::ticks(0.45) && t <= crate::ticks(1.1) {
            let v = c.r.physics.bodies[p.body].linvel();
            eprintln!("FENCE t {:3} x {:.3} z {:.3} rise {:.3} vy {:5.2} grounded {}", t, c.at().x, c.at().z, y - floor, v.y, p.grounded);
        }
    }
    (peak - floor, held)
}

/// A fence like the yard's (0.13 m thick, its top `top` over the floor; the yard's is 1.14) put 0.3 m to the right of a
/// runner on the bare plain; he sprints at it slantwise as the stand's run did, is stopped by it and slides along it, and jumps.
fn plain_fence_jump(top: f32) -> (f32, u32) {
    let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    map["arrivals"][0] = json!([-40.0, 0.24, -48.0]);
    let mut r = Room::new("fence".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
    r.open = true;
    r.join(1, "runner".into()).unwrap();
    let mut c = Runner { r, first: 1 };
    for _ in 0..crate::ticks(2.) {
        c.tick([0., 0.], false, false);
    }
    let at = c.at();
    let floor = at.y - c.r.players[&1].half();
    c.r.physics.insert_collider(ColliderBuilder::cuboid(0.065, top / 2., 4.).translation(Vector::new(at.x + 0.365, floor + top / 2., at.z - 3.)).build(), None);
    let start = at.y;
    let (mut peak, mut held, mut up) = (start, 0u32, false);
    for t in 0..crate::ticks(1.6) {
        let keys = if t < crate::ticks(0.9) { [0.425, -0.905] } else { [0., 0.] };
        c.tick(keys, true, t == crate::ticks(0.5));
        let y = c.at().y;
        let rising = c.r.physics.bodies[c.r.players[&1].body].linvel().y > 0.;
        up |= y > start + 0.05;
        if up && rising && y > start + 0.3 && c.r.players[&1].grounded {
            held += 1;
        }
        peak = peak.max(y);
    }
    (peak - start, held)
}

/// (2.25 motion) Whether a running jump along a fence brushes the top of it on the way up must not matter: however high
/// the fence (0.95-1.35 m, 1 cm apart: lower, the body goes over it early; higher, the footing ball passes its corner
/// close or not), the jump rises as one in the open (1.48 m) and stands on nothing in the air. Before: brushed, the body stood at the ground's gravity
/// and rose 0.3 m higher, and which way it went was a matter of millimetres (stand, crawl-b: 47.6 cm of correction).
#[test]
fn a_jump_along_a_fence_rises_the_same_whether_it_brushes_the_top_or_not() {
    let mut seen = Vec::new();
    for i in 0..=40 {
        let top = 0.95 + i as f32 * 0.01;
        let (rise, held) = plain_fence_jump(top);
        seen.push((top, rise, held));
    }
    let bad: Vec<_> = seen.iter().filter(|(_, rise, held)| *held > 0 || (rise - 1.483).abs() > 0.02).collect();
    assert!(bad.is_empty(), "jumps along the fence (its top m, rise m, ticks stood in the air): {bad:?}");
}

/// `RED_FENCE=x,z,dx,dz` (map) to trace one run; otherwise a sweep of start points 1 cm apart across the stand's.
#[test]
#[ignore]
fn measure_running_jump_along_the_yard_fence() {
    if let Ok(s) = std::env::var("RED_FENCE") {
        let v: Vec<f32> = s.split(',').map(|x| x.parse().unwrap()).collect();
        let (rise, held) = run_back([v[0], v[1]], [v[2], v[3]], true);
        eprintln!("FENCE rise {rise:.3} held {held}");
        return;
    }
    for i in -6..=6 {
        let x = 32.70 + i as f32 * 0.01;
        let (rise, held) = run_back([x, -14.93], [0.425, -0.905], false);
        eprintln!("FENCE start x {x:.2} rise {rise:.3} held-in-air ticks {held}");
    }
}
