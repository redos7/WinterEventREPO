//! (2.25) Crouching into the stock body and crawling under what is low (world.rs `LOW_HALF`, `headroom_blocked`).
//! A walker on the bare plain west of the trestle, a slab put over the way ahead with its underside at a set height.
use super::*;

struct Crawler {
    r: Room,
    seq: u32,
    crawl: bool,
    floor: f32,
}
const FORWARD: [f32; 2] = [0., 1.];
/// The slab: 3 m wide, 4 m along the way (2 to 6 m ahead), 0.2 m thick.
const SLAB_FROM: f32 = 2.;
const SLAB_TO: f32 = 6.;
impl Crawler {
    fn new(crawl: bool, gap: Option<f32>) -> Self {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!([-40.0, 0.24, -48.0]);
        let mut r = Room::new("crawl".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        r.join(1, "crawler".into()).unwrap();
        let mut c = Self { r, seq: 0, crawl, floor: 0. };
        for _ in 0..crate::ticks(2.) {
            c.tick(Input::default());
        }
        c.floor = c.feet();
        if let Some(gap) = gap {
            let at = c.at();
            let centre = Vector::new(at.x, c.floor + gap + 0.1, at.z + (SLAB_FROM + SLAB_TO) / 2.);
            c.r.physics.insert_collider(ColliderBuilder::cuboid(1.5, 0.1, (SLAB_TO - SLAB_FROM) / 2.).translation(centre).build(), None);
        }
        c
    }
    fn tick(&mut self, input: Input) {
        self.seq += 1;
        self.r.input(1, Input { seq: self.seq, crawl: self.crawl, ..input }).unwrap();
        self.r.step();
    }
    fn p(&self) -> &Player {
        &self.r.players[&1]
    }
    fn at(&self) -> Vector {
        self.r.physics.bodies[self.p().body].translation()
    }
    fn feet(&self) -> f32 {
        self.at().y - self.p().half()
    }
    fn top(&self) -> f32 {
        let p = self.p();
        self.at().y + if p.tumble.is_some() { 0.30 } else if p.crouched { if p.low { LOW_HALF } else { 0.50 } } else { 0.85 }
    }
    /// How far along the way from where the slab is measured (the start).
    fn along(&self, start: Vector) -> f32 {
        self.at().z - start.z
    }
    fn row(&self) -> Value {
        self.r.snapshot()["players"][0].clone()
    }
}

#[test]
fn a_client_that_crawls_crouches_into_the_stock_body_and_the_world_tells_the_old_middle() {
    let mut c = Crawler::new(true, None);
    let feet = c.feet();
    c.tick(Input { crouch: true, ..Default::default() });
    let p = c.p();
    assert!(p.crouched && p.low && !p.crawling);
    assert!((c.at().y - LOW_HALF - feet).abs() < 0.02, "feet kept: {} vs {feet}", c.at().y - LOW_HALF);
    for _ in 0..crate::ticks(0.5) {
        c.tick(Input { crouch: true, ..Default::default() });
    }
    // Everybody is told the middle a 2.24 world has (0.50 over the feet): old clients draw them where they are.
    let told = c.row()["position"][1].as_f64().unwrap() as f32;
    assert_eq!(c.row()["low"], true);
    assert!((told - LOW_LIFT - c.at().y).abs() < 0.005);
    assert!((told - 0.50 - c.feet()).abs() < 0.005, "told {told}, feet {}", c.feet());
    assert!(c.r.snapshot()["implemented"].as_array().unwrap().contains(&json!("crawl")));
    // And up again as before.
    for _ in 0..crate::ticks(0.6) {
        c.tick(Input::default());
    }
    assert!(!c.p().crouched && (c.feet() - feet).abs() < 0.03);
}

/// Crouched at a walk toward the slab for six seconds: how far along it gets, the highest the top of the body went and
/// whether it ended past the slab.
fn crouch_walk(crawl: bool, gap: f32) -> (f32, f32, bool) {
    let mut c = Crawler::new(crawl, Some(gap));
    let start = c.at();
    let mut highest = 0f32;
    for _ in 0..crate::ticks(9.) {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
        highest = highest.max(c.top());
        assert!(c.feet() > c.floor - 0.05, "never into the ground: feet {} floor {}", c.feet(), c.floor);
    }
    (c.along(start), highest - c.floor, c.along(start) > SLAB_TO + 0.3)
}

#[test]
fn crouched_into_the_stock_body_one_goes_under_what_a_2_24_crouch_does_not() {
    for gap in [1.0f32, 0.8, 0.6, 0.45] {
        let (along, highest, through) = crouch_walk(true, gap);
        eprintln!("CRAWL gap {gap}: along {along:.2} m, top of the body at most {highest:.3} m, through {through}");
        assert!(through, "the stock body (0.425 m) goes under {gap} m");
        assert!(highest < 0.425 + 0.03 || highest < gap, "never above the gap: {highest}");
    }
    let (along, _, through) = crouch_walk(true, 0.40);
    assert!(!through && along < SLAB_FROM, "0.40 m is lower than the body: stopped at {along:.2}");
    for gap in [0.8f32, 0.6] {
        let (along, _, through) = crouch_walk(false, gap);
        eprintln!("OLD gap {gap}: along {along:.2} m");
        assert!(!through && along < SLAB_FROM, "a 2.24 crouch (1 m) is stopped by {gap} m: {along:.2}");
    }
}

#[test]
fn under_the_slab_the_key_let_go_keeps_one_down_until_there_is_room() {
    let mut c = Crawler::new(true, Some(0.8));
    let start = c.at();
    while c.along(start) < SLAB_FROM + 1.5 {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
    }
    // Let go of the key, standing still under it: down, crawling, for as long as one stays.
    for _ in 0..crate::ticks(2.) {
        c.tick(Input::default());
        assert!(c.p().crouched && c.p().crawling, "no room to stand under 0.8 m");
        assert!(c.top() < c.floor + 0.8 + 0.01);
    }
    // Crouched the eyes are 0.85 m over the feet (2.24 too); crawling, the stock camera's 0.45 m lower: 0.40.
    let eye = c.at().y + c.p().eye_lift() + 0.35 - c.feet();
    assert!((eye - 0.40).abs() < 0.01, "crawling, the eyes go lower still: {eye}");
    // Walk on (key still let go): up as soon as the stock check finds room, past the slab's end.
    let mut stood_at = None;
    for _ in 0..crate::ticks(6.) {
        c.tick(Input { direction: FORWARD, ..Default::default() });
        if stood_at.is_none() && !c.p().crouched {
            stood_at = Some(c.along(start));
        }
    }
    let stood = stood_at.expect("stands once out");
    eprintln!("CRAWL stood up {:.2} m past the slab's end", stood - SLAB_TO);
    // The check's capsule (radius 0.19) clears the slab's end once the body's middle is 0.19 m past it.
    assert!(stood > SLAB_TO + 0.15 && stood < SLAB_TO + 0.5, "stood at {stood:.2}");
}

#[test]
fn sprinting_and_crouching_into_the_gap_slides_under_it() {
    let mut c = Crawler::new(true, Some(0.6));
    let start = c.at();
    let mut slid = false;
    let mut highest = 0f32;
    for _ in 0..crate::ticks(5.) {
        let near = c.along(start) > SLAB_FROM - 1.2;
        c.tick(Input { direction: FORWARD, sprint: !near, crouch: near, ..Default::default() });
        slid |= c.p().motor.sliding() && c.p().crouched;
        if c.along(start) > SLAB_FROM {
            highest = highest.max(c.top() - c.floor);
        }
        assert!(c.feet() > c.floor - 0.05);
    }
    eprintln!("SLIDE under 0.6 m: along {:.2} m, top at most {highest:.3}", c.along(start));
    assert!(slid, "a crouch out of a sprint is a slide");
    assert!(c.along(start) > SLAB_FROM + 1.0, "slid in under the slab: {:.2}", c.along(start));
    assert!(highest < 0.6, "never in the slab: {highest}");
}

#[test]
fn jumps_beside_and_under_the_gap() {
    // Beside it (standing, under open sky, 1 m before its edge): the stock jump.
    let mut c = Crawler::new(true, Some(0.8));
    let start = c.at();
    while c.along(start) < SLAB_FROM - 1.0 {
        c.tick(Input { direction: FORWARD, ..Default::default() });
    }
    for _ in 0..crate::ticks(0.5) {
        c.tick(Input::default());
    }
    let mut apex = 0f32;
    for t in 0..crate::ticks(1.) {
        c.tick(Input { jump: t < 3, ..Default::default() });
        apex = apex.max(c.feet() - c.floor);
    }
    assert!((apex - 1.474).abs() < 0.03, "the stock jump beside the gap: {apex:.3}");
    // Under it, crawling: the head meets the slab; nothing goes through it, and one lands crawling.
    while c.along(start) < SLAB_FROM + 1.5 {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
    }
    let mut highest = 0f32;
    for t in 0..crate::ticks(1.5) {
        c.tick(Input { jump: t < 3, ..Default::default() });
        highest = highest.max(c.top() - c.floor);
        assert!(c.at().y < c.floor + 0.8, "never through the slab");
    }
    eprintln!("JUMP under 0.8 m: top of the body at most {highest:.3}");
    assert!((0.55..0.62).contains(&highest) && c.p().crouched && c.p().crawling && (c.feet() - c.floor).abs() < 0.03, "{highest}");
}

#[test]
fn crawl_jump_uses_available_headroom_and_consumes_the_press_once() {
    for (gap, min, max) in [(0.45, 0., 0.01), (0.54, 0.02, 0.05), (0.8, 0.13, 0.19)] {
        let mut c = Crawler::new(true, Some(gap));
        let start = c.at();
        for _ in 0..crate::ticks(6.) {
            c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
            if c.along(start) >= SLAB_FROM + 1.5 { break; }
        }
        for _ in 0..crate::ticks(0.5) {
            c.tick(Input::default());
        }
        assert!(c.p().crawling && c.p().grounded);
        let base = c.feet();
        let mut apex = 0f32;
        let press = c.r.tick + 1;
        for _ in 0..crate::ticks(1.) {
            c.tick(Input { jump: true, ..Default::default() });
            assert!(c.p().crawling && c.top() < c.floor + gap);
            apex = apex.max(c.feet() - base);
        }
        assert_eq!(c.row()["crawl_impulse"], press);
        assert!((min..max).contains(&apex), "gap {gap}, rise {apex}");
        assert!(c.p().grounded && (c.feet() - base).abs() < 0.01);
    }
}

#[test]
fn a_crawler_does_not_go_down_where_the_fallen_body_has_no_room_and_gets_up_crawling_where_it_has() {
    // Under 0.5 m the fallen body (0.6 m upright) has no room: the key does nothing; nobody is wedged.
    let mut c = Crawler::new(true, Some(0.5));
    let start = c.at();
    while c.along(start) < SLAB_FROM + 1.5 {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
    }
    for t in 0..crate::ticks(2.) {
        c.tick(Input { tumble: t == 0, ..Default::default() });
        assert!(c.p().tumble.is_none() && c.p().crouched);
        assert!(c.at().y < c.floor + 0.5 && c.feet() > c.floor - 0.03);
    }
    // Under 0.8 m it goes down, lies, and gets up crawling, under the slab still.
    let mut c = Crawler::new(true, Some(0.8));
    let start = c.at();
    while c.along(start) < SLAB_FROM + 1.5 {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
    }
    c.tick(Input { tumble: true, ..Default::default() });
    assert!(c.p().tumble.is_some(), "down");
    for _ in 0..crate::ticks(2.) {
        c.tick(Input::default());
        assert!(c.at().y < c.floor + 0.8 && c.feet() > c.floor - 0.1, "no further than the slab and the ground");
    }
    c.tick(Input { jump: true, ..Default::default() });
    for _ in 0..crate::ticks(1.) {
        c.tick(Input::default());
    }
    assert!(c.p().tumble.is_none() && c.p().crouched && c.p().crawling, "up, crawling");
    assert!(c.top() < c.floor + 0.8 + 0.01 && (c.feet() - c.floor).abs() < 0.05, "top {} feet {}", c.top() - c.floor, c.feet() - c.floor);
}

/// Every place on the estate that the stock crouched body reaches and a 2.24 crouch (1 m) did not: a floor (a surface
/// facing up) with room for the 0.425 m body over it and none for the 1 m one. Grouped into places; for each the map
/// boxes over it (map coordinates, as cabaret.json has them). `cargo test --release crawl_tests::scan -- --ignored --nocapture`.
#[test]
#[ignore]
fn scan() {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let r = Room::new("scan".into(), map.clone(), 1).unwrap();
    let step = 0.2f32;
    let [x0, z0, x1, z1] = map.bounds;
    let solid = || QueryFilter::default().exclude_sensors();
    let fits = |at: Vector, shape: SharedShape| r.physics.intersect_shape(Pose::from_translation(at), &shape, solid()).next().is_none();
    let mut cells: Vec<(i32, i32, f32)> = Vec::new();
    let (nx, nz) = (((x1 - x0) / step) as i32, ((z1 - z0) / step) as i32);
    for i in 0..=nx {
        for k in 0..=nz {
            let (x, z) = (x0 + i as f32 * step, z0 + k as f32 * step);
            let mut top = 30f32;
            // (Under a ground mesh, one-sided to the shapes, is inside the ground: a floor box under the drifts is no place.)
            let mut ground_above = f32::MAX;
            for _ in 0..6 {
                let Some((h, hit)) = r.physics.cast_ray_and_get_normal(&Ray::new(map.point([x, top, z]), Vector::NEG_Y), top + 5., true, solid()) else { break };
                let y = top - hit.time_of_impact;
                let mesh = r.physics.colliders[h].shape().as_trimesh().is_some();
                let buried = ground_above - y < 1.2;
                if mesh && hit.normal.y > 0.5 {
                    ground_above = y;
                }
                if hit.normal.y > 0.5 && !buried {
                    let feet = map.point([x, y + 0.03, z]);
                    if fits(feet + Vector::Y * LOW_HALF, low_crouching()) && !fits(feet + Vector::Y * 0.50, crouching()) {
                        cells.push((i, k, y));
                    }
                }
                top = y - 0.05;
            }
        }
    }
    // Places: cells next to each other (8-way) at about the same height.
    let mut seen = vec![false; cells.len()];
    let index: std::collections::HashMap<(i32, i32), Vec<usize>> = cells.iter().enumerate().fold(Default::default(), |mut m, (n, c)| {
        m.entry((c.0, c.1)).or_insert_with(Vec::new).push(n);
        m
    });
    let mut places = Vec::new();
    for s in 0..cells.len() {
        if seen[s] {
            continue;
        }
        let mut group = vec![s];
        seen[s] = true;
        let mut q = 0;
        while q < group.len() {
            let (i, k, y) = cells[group[q]];
            q += 1;
            for di in -1..=1 {
                for dk in -1..=1 {
                    for &n in index.get(&(i + di, k + dk)).map(|v| v.as_slice()).unwrap_or(&[]) {
                        if !seen[n] && (cells[n].2 - y).abs() < 0.25 {
                            seen[n] = true;
                            group.push(n);
                        }
                    }
                }
            }
        }
        places.push(group);
    }
    places.sort_by_key(|g| std::cmp::Reverse(g.len()));
    eprintln!("CRAWLSCAN {} cells in {} places", cells.len(), places.len());
    for g in places.iter().filter(|g| g.len() >= 2) {
        let xs: Vec<f32> = g.iter().map(|&n| x0 + cells[n].0 as f32 * step).collect();
        let zs: Vec<f32> = g.iter().map(|&n| z0 + cells[n].1 as f32 * step).collect();
        let ys: Vec<f32> = g.iter().map(|&n| cells[n].2).collect();
        let (cx, cz) = (xs.iter().sum::<f32>() / xs.len() as f32, zs.iter().sum::<f32>() / zs.len() as f32);
        let y = ys.iter().cloned().fold(f32::MAX, f32::min);
        // What is over it: map boxes whose footprint takes in one of the cells, bottom above its floor.
        let mut over: Vec<String> = Vec::new();
        for &n in g {
            let (x, z, fy) = (x0 + cells[n].0 as f32 * step, z0 + cells[n].1 as f32 * step, cells[n].2);
            for b in &map.colliders {
                let (s, c) = b.yaw.to_radians().sin_cos();
                let (dx, dz) = (x - b.center[0], z - b.center[2]);
                let (lx, lz) = (dx * c - dz * s, dx * s + dz * c);
                let bottom = b.center[1] - b.size[1] / 2.;
                if lx.abs() <= b.size[0] / 2. + 0.2 && lz.abs() <= b.size[2] / 2. + 0.2 && bottom > fy + 0.2 && bottom < fy + 1.1 && !over.contains(&b.name) {
                    over.push(b.name.clone());
                }
            }
        }
        eprintln!(
            "PLACE {:4} cells at ({cx:6.1}, {y:5.2}, {cz:6.1}) x {:.1}..{:.1} z {:.1}..{:.1} under: {}",
            g.len(),
            xs.iter().cloned().fold(f32::MAX, f32::min),
            xs.iter().cloned().fold(f32::MIN, f32::max),
            zs.iter().cloned().fold(f32::MAX, f32::min),
            zs.iter().cloned().fold(f32::MIN, f32::max),
            if over.is_empty() { "(mesh / express / props)".to_string() } else { over.join(", ") }
        );
    }
}

/// What is over a place the scan found (`RED_CRAWL_AT="x,z;x,z"`, map coordinates): from 1.6 m over the floor down,
/// every surface met, with the kind of thing it is.
#[test]
#[ignore]
fn overhead() {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let r = Room::new("overhead".into(), map.clone(), 1).unwrap();
    let solid = || QueryFilter::default().exclude_sensors();
    for spot in std::env::var("RED_CRAWL_AT").unwrap_or_default().split(';').filter(|s| !s.is_empty()) {
        let v: Vec<f32> = spot.split(',').map(|x| x.trim().parse().unwrap()).collect();
        let mut top = 30f32;
        let mut seen = Vec::new();
        for _ in 0..6 {
            let Some((h, hit)) = r.physics.cast_ray_and_get_normal(&Ray::new(map.point([v[0], top, v[1]]), Vector::NEG_Y), top + 5., true, solid()) else { break };
            let y = top - hit.time_of_impact;
            let c = &r.physics.colliders[h];
            let kind = if c.shape().as_trimesh().is_some() { "mesh" } else if c.parent().is_some() { "body" } else { "box" };
            seen.push(format!("{y:.2} {kind} n{:.1}", hit.normal.y));
            top = y - 0.05;
        }
        eprintln!("OVER ({:.1},{:.1}): {}", v[0], v[1], seen.join(" | "));
    }
}

#[test]
fn hands_and_eyes_crouched_are_where_they_were_and_lower_crawling() {
    // Crouched in the stock body the eyes (props reach and hold from them) are 0.85 m over the feet, as a 2.24 crouch
    // has them; crawling, 0.40.
    let mut eyes = Vec::new();
    for crawl in [false, true] {
        let mut c = Crawler::new(crawl, None);
        for _ in 0..crate::ticks(0.3) {
            c.tick(Input { crouch: true, ..Default::default() });
        }
        assert!(c.p().crouched);
        eyes.push(c.r.eye(c.p()).y - c.feet());
    }
    assert!((eyes[0] - 0.85).abs() < 0.005 && (eyes[1] - eyes[0]).abs() < 0.005, "{eyes:?}");
    let mut c = Crawler::new(true, Some(0.6));
    let start = c.at();
    while c.along(start) < SLAB_FROM + 1.0 {
        c.tick(Input { direction: FORWARD, crouch: true, ..Default::default() });
    }
    assert!(c.p().crawling && (c.r.eye(c.p()).y - c.feet() - 0.40).abs() < 0.005);
}

#[test]
fn nobody_crawls_in_under_a_carriage() {
    // Crouched beside the first carriage where it stands at the start, crawling at its middle: the running gear stops
    // the body at its side; the floor (0.79 m up) never comes over more than its edge.
    let mut c = Crawler::new(true, None);
    let coach = c.r.coach_body;
    let (at, turn) = (c.r.physics.bodies[coach].translation(), *c.r.physics.bodies[coach].rotation());
    let side = turn * Vector::X;
    let spot = at + side * 1.8;
    let ground = c.r.physics.cast_ray(&Ray::new(spot + Vector::Y * 3., Vector::NEG_Y), 10., true, QueryFilter::default().exclude_sensors()).map(|(_, d)| spot.y + 3. - d).unwrap();
    let body = c.p().body;
    c.r.physics.bodies[body].set_translation(Vector::new(spot.x, ground + 0.86, spot.z), true);
    for _ in 0..crate::ticks(0.6) {
        c.tick(Input { crouch: true, ..Default::default() });
    }
    // Keys toward the carriage's middle line, in the view's frame (yaw 0: x right, z forward).
    let toward = -side;
    let mut nearest = f32::MAX;
    for _ in 0..crate::ticks(4.) {
        c.tick(Input { direction: [toward.x, toward.z], crouch: true, ..Default::default() });
        let off = c.at() - c.r.physics.bodies[coach].translation();
        nearest = nearest.min(off.dot(side).abs());
    }
    eprintln!("COACH crouched body's middle came {nearest:.2} m from the carriage's middle line (running gear half-width 0.65)");
    assert!(c.p().crouched && nearest > 0.65 + 0.18, "under the carriage: {nearest}");
}

#[test]
#[ignore]
fn under_table_11() {
    // The stand run's path (map coords): from (-0.9, -4.49) crouched, sideways (+x) in under Table 11 to its pedestal.
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("t11".into(), map.clone(), 1).unwrap();
    r.open = true;
    r.join(1, "c".into()).unwrap();
    let body = r.players[&1].body;
    r.physics.bodies[body].set_translation(map.point([-0.9, 0.86, -4.49]), true);
    let mut c = Crawler { r, seq: 0, crawl: true, floor: 0. };
    for _ in 0..crate::ticks(1.) { c.tick(Input::default()); }
    c.floor = c.feet();
    for t in 0..crate::ticks(4.5) {
        c.tick(Input { direction: if t > 10 && t < 135 { [1., 0.] } else { [0., 0.] }, crouch: t < 160, ..Default::default() });
        if t % 10 == 0 { eprintln!("T11 t {:.2} x {:.2} feet {:.3} crouched {} crawling {}", t as f32 / 50., c.at().x, c.feet() - c.floor, c.p().crouched, c.p().crawling); }
    }
}

/// (2.25 crawl-b) A client that numbers its ticks (2.24 on) says crouch in each tick (flag 2), and that is what the world
/// goes by, not the packet's own `crouch` (which only a client without ticks is heard by). A probe that cleared the
/// flag in the ticks while the packet still said crouch looked like "the real key does not crouch".
#[test]
fn a_ticked_clients_crouch_is_the_flag_in_its_ticks() {
    fn run(flag: f32, packet: bool) -> (bool, bool) {
        let mut c = Crawler::new(true, Some(0.8));
        let start = c.at();
        let mut first = 1u32;
        let (mut crouched, mut crawled) = (false, false);
        while c.along(start) < SLAB_FROM + 1.5 && first < 600 {
            let runs = vec![[FORWARD[0], FORWARD[1], 0., 0., flag, 1.]];
            c.tick(Input { direction: FORWARD, crouch: packet, cmds: Some(crate::commands::Commands { first, runs }), ..Default::default() });
            first += 1;
            crouched |= c.p().crouched;
            crawled |= c.p().crawling;
        }
        (crouched, crawled)
    }
    assert_eq!(run(2., false), (true, true), "the tick flag crouches and crawls under 0.8 m");
    let (crouched, _) = run(0., true);
    assert!(!crouched, "a packet saying crouch over ticks that do not is not heard");
}

/// (2.25 crawl-b) The crawlway in the west field (Authoring/crawlway.py, map mesh "Grounds crawlway bank"): a snow bank
/// 5 m along west-east (x -27.5 .. -22.5 at z -35), the tunnel 1.1 m wide and 0.74 m high, its mouths dug in 0.25 m.
struct Way {
    r: Room,
    seq: u32,
    crawl: bool,
}
const EAST: [f32; 2] = [1., 0.];
impl Way {
    fn new(crawl: bool, at: [f32; 3]) -> Self {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!(at);
        let mut r = Room::new("crawlway".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        r.join(1, "crawler".into()).unwrap();
        let mut w = Self { r, seq: 0, crawl };
        for _ in 0..crate::ticks(2.) {
            w.tick(Input::default());
        }
        w
    }
    fn tick(&mut self, input: Input) {
        self.seq += 1;
        self.r.input(1, Input { seq: self.seq, crawl: self.crawl, ..input }).unwrap();
        self.r.step();
    }
    fn p(&self) -> &Player {
        &self.r.players[&1]
    }
    /// Where the body is in the map's measure (cabaret.json; the world is that less the map's origin, z -68).
    fn at(&self) -> Vector {
        self.r.physics.bodies[self.p().body].translation() - Vector::from_array(self.r.map.origin)
    }
    fn feet(&self) -> f32 {
        self.at().y - self.p().half()
    }
    /// Walks east from the west side with the key held (or not) for `secs`; the farthest east reached.
    fn go(&mut self, crouch: bool, secs: f64) -> f32 {
        let mut east = f32::MIN;
        for _ in 0..crate::ticks(secs) {
            self.tick(Input { direction: EAST, yaw: 90., crouch, ..Default::default() });
            east = east.max(self.at().x);
        }
        east
    }
}
const WEST_SIDE: [f32; 3] = [-29.3, 0.24, -35.0];
/// Inside, the arch's mouths are at x -27.25 and -22.75; out of the east mouth past -21.8 (the dug mouth and the body).
const INSIDE_WEST: f32 = -27.25;
const OUT_EAST: f32 = -21.8;

#[test]
fn the_crawlway_lets_through_only_one_who_crawls() {
    // Standing, and crouched as before 2.25 (1.0 m), one stops at the north mouth.
    let mut w = Way::new(true, WEST_SIDE);
    let standing = w.go(false, 6.);
    assert!(standing < INSIDE_WEST - 0.05, "a standing player got in to z {standing:.2}");
    let mut w = Way::new(false, WEST_SIDE);
    let old = w.go(true, 8.);
    assert!(old < INSIDE_WEST - 0.05, "a 2.24 crouch got in to z {old:.2}");
    // A crawler can still get through the arch while trying to jump on every other tick.
    let mut w = Way::new(true, WEST_SIDE);
    let ground = w.feet();
    let (mut crawled, mut lowest, mut highest) = (0, f32::MAX, f32::MIN);
    let mut out = None;
    for t in 0..crate::ticks(16.) {
        w.tick(Input { direction: EAST, yaw: 90., crouch: true, ..Default::default() });
        let z = w.at().x;
        if z > INSIDE_WEST + 0.3 && z < OUT_EAST - 0.8 {
            crawled += usize::from(w.p().crawling);
            lowest = lowest.min(w.feet());
            highest = highest.max(w.feet());
            w.tick(Input { direction: EAST, yaw: 90., crouch: true, jump: true, ..Default::default() });
            assert!(w.p().crawling && w.at().y + LOW_HALF < ground + 0.74, "hit the arch at x {z:.2}");
        }
        if z > OUT_EAST {
            out = Some(t);
            break;
        }
    }
    let out = out.expect("came out of the east mouth");
    eprintln!("CRAWLWAY through in {:.1} s, crawling {} ticks inside, feet {:.3}..{:.3} (ground {:.3})", out as f32 / TICK_HZ as f32, crawled, lowest, highest, ground);
    assert!(crawled > 50, "crawling inside");
    assert!((lowest - ground).abs() < 0.08 && (0.1..0.20).contains(&(highest - ground)), "bounded hops: {lowest:.3}..{highest:.3} vs {ground:.3}");
    // Out, the key let go, one stands up.
    for _ in 0..crate::ticks(2.) {
        w.tick(Input { direction: EAST, yaw: 90., ..Default::default() });
    }
    assert!(!w.p().crouched, "stood up out of the crawlway");
}

#[test]
fn nobody_is_wedged_in_the_crawlway_or_kept_on_it() {
    // A fall halfway through: down, up crawling, and out by either mouth.
    let mut w = Way::new(true, WEST_SIDE);
    while w.at().x < -25.0 {
        w.tick(Input { direction: EAST, yaw: 90., crouch: true, ..Default::default() });
    }
    let ground = w.feet();
    w.tick(Input { tumble: true, ..Default::default() });
    let fell = w.p().tumble.is_some();
    for _ in 0..crate::ticks(2.) {
        w.tick(Input::default());
        assert!(w.at().y < ground + 0.74 + 0.31 && w.feet() > ground - 0.1, "inside the tunnel and over its floor");
    }
    w.tick(Input { jump: true, ..Default::default() });
    for _ in 0..crate::ticks(1.) {
        w.tick(Input::default());
    }
    assert!(w.p().tumble.is_none() && w.p().crouched && w.p().crawling, "up, crawling (fell: {fell})");
    let east = w.go(false, 8.);
    assert!(east > OUT_EAST, "out by the east mouth with the key let go: {east:.2}");
    // On top of the bank, standing: one walks off it.
    let mut w = Way::new(true, [-25.0, 1.6, -35.0]);
    let top = w.feet();
    assert!(top > 0.6, "stands on the bank: feet {top:.2}");
    for _ in 0..crate::ticks(4.) {
        w.tick(Input { direction: [0., -1.], yaw: 180., ..Default::default() });
    }
    assert!(w.feet() < 0.1 && w.at().z < -37.0, "walked off the bank: z {:.2} feet {:.2}", w.at().z, w.feet());
}
