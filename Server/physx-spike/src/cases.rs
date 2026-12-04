//! The spike's scenarios, the same in the three columns: the Rapier world as the server runs it now (30 Hz, its
//! materials, its grab and its motor), PhysX set up as Unity sets it up (50 Hz, the stock grabber's and the stock
//! PlayerController's own laws), and the stock game itself (Mod probe PhysicsSpikeViewChecks.cs, the same cells,
//! bodies and laws in the game's PhysX). Each cell has a floor of its own, 50 x 20 m with its top at the cell's
//! origin; rows are local to that origin.
use crate::px::{Body, Combine, Material, Px, Settings, Shape};
use physx_sys::PxForceMode;
use rapier3d::prelude::*;
use red_native_world::motor::{Drive, Motor};

pub type Row = [f32; 16];
pub struct Track {
    pub name: String,
    pub rows: Vec<Row>,
}
pub const SECONDS: f32 = 6.;
const CRATE: [f32; 3] = [0.3, 0.3, 0.3];
const CRATE_MASS: f32 = 2.;
/// The tilted drop: 30 degrees about (1, 0, 0.6).
pub fn tilt() -> [f32; 4] {
    let n = (1f32 + 0.36).sqrt();
    let (s, c) = (15f32.to_radians().sin(), 15f32.to_radians().cos());
    [s / n, 0., 0.6 * s / n, c]
}
/// The server's materials now (world.rs statics 0.7; props.rs props 0.6 / 0.1; ice 0.03 taking the lesser).
pub const SRV_FLOOR: Material = Material::new(0.7, 0.7, 0., Combine::Average, Combine::Average);
pub const SRV_PROP: Material = Material::new(0.6, 0.6, 0.1, Combine::Average, Combine::Average);
pub const SRV_ICE: Material = Material::new(0.03, 0.03, 0.1, Combine::Min, Combine::Average);
/// What the probe found in the game (facts.json); the defaults are the game's project default material.
#[derive(Clone, Debug)]
pub struct Stock {
    pub floor: Material,
    pub prop: Material,
    pub walker_radius: f32,
    pub walker_height: f32,
    pub walker_center: f32,
    pub walker_mass: f32,
    pub walk_speed: f32,
    pub move_friction: f32,
    pub walker_move: Material,
    pub walker_idle: Material,
}
impl Default for Stock {
    fn default() -> Self {
        let default = Material::new(0.5, 0.1, 0.3, Combine::Average, Combine::Average);
        Self {
            floor: default,
            prop: default,
            walker_radius: 0.3,
            walker_height: 1.4,
            walker_center: 0.,
            walker_mass: 2.,
            walk_speed: 2.,
            move_friction: 10.,
            walker_move: Material::new(0., 0., 0., Combine::Min, Combine::Min),
            walker_idle: Material::new(1., 1., 0., Combine::Max, Combine::Min),
        }
    }
}
fn combine(name: &str) -> Combine {
    match name {
        "Minimum" => Combine::Min,
        "Maximum" => Combine::Max,
        "Multiply" => Combine::Multiply,
        _ => Combine::Average,
    }
}
fn material(v: &serde_json::Value) -> Option<Material> {
    Some(Material::new(
        v.get("dynamic")?.as_f64()? as f32,
        v.get("static")?.as_f64()? as f32,
        v.get("bounce")?.as_f64()? as f32,
        combine(v.get("frictionCombine")?.as_str()?),
        combine(v.get("bounceCombine")?.as_str()?),
    ))
}
impl Stock {
    pub fn from_facts(path: &str) -> Self {
        let mut s = Self::default();
        let Ok(text) = std::fs::read_to_string(path) else {
            eprintln!("no facts at {path}: placeholders for the stock materials and walker");
            return s;
        };
        let f: serde_json::Value = serde_json::from_str(&text).expect("facts.json");
        if let Some(m) = material(&f["physGrabObjectMaterial"]) {
            s.prop = m;
        }
        let p = &f["player"];
        let num = |v: &serde_json::Value| v.as_f64().map(|x| x as f32);
        if let Some(r) = num(&p["col"]["radius"]) {
            s.walker_radius = r;
        }
        if let Some(h) = num(&p["col"]["height"]) {
            s.walker_height = h;
        }
        if let Some(c) = num(&p["col"]["center"]["y"]) {
            s.walker_center = c;
        }
        // The probe made its walker as heavy as the player's own body.
        if let Some(m) = num(&p["body"]["mass"]) {
            s.walker_mass = m;
        }
        if let Some(v) = num(&p["walk"]) {
            s.walk_speed = v;
        }
        if let Some(v) = num(&p["moveFriction"]) {
            s.move_friction = v;
        }
        if let Some(m) = material(&p["materialMove"]) {
            s.walker_move = m;
        }
        if let Some(m) = material(&p["materialIdle"]) {
            s.walker_idle = m;
        }
        s
    }
}
fn cell(index: usize) -> [f32; 3] {
    [-600. + 80. * index as f32, 400., 0.]
}
fn add(a: [f32; 3], b: [f32; 3]) -> [f32; 3] {
    [a[0] + b[0], a[1] + b[1], a[2] + b[2]]
}
fn sub(a: [f32; 3], b: [f32; 3]) -> [f32; 3] {
    [a[0] - b[0], a[1] - b[1], a[2] - b[2]]
}
fn scale(a: [f32; 3], k: f32) -> [f32; 3] {
    [a[0] * k, a[1] * k, a[2] * k]
}
fn length(a: [f32; 3]) -> f32 {
    (a[0] * a[0] + a[1] * a[1] + a[2] * a[2]).sqrt()
}
fn clamp(a: [f32; 3], max: f32) -> [f32; 3] {
    let l = length(a);
    if l > max && l > 0. { scale(a, max / l) } else { a }
}
fn lerp3(a: [f32; 3], b: [f32; 3], t: f32) -> [f32; 3] {
    add(a, scale(sub(b, a), t))
}

// ---------------------------------------------------------------- PhysX, as Unity runs it
struct PxTrack {
    name: String,
    body: Body,
    origin: [f32; 3],
    rows: Vec<Row>,
}
struct Walker {
    body: Body,
    vrn: f32,
    vr: f32,
    idle: bool,
}
/// Both sets ("srv": the server's materials; "stock": the game's) in one scene, cell by cell as the probe lays them.
pub fn physx(stock: &Stock, settings: Settings) -> (Vec<Track>, f64) {
    let mut px = Px::new(settings);
    let mut tracks: Vec<PxTrack> = Vec::new();
    let mut cells = 0;
    let mut walkers: Vec<Walker> = Vec::new();
    let crate_shape = Shape::Box(CRATE);
    let mut new_cell = |px: &mut Px, floor: Material| {
        let at = cell(cells);
        cells += 1;
        px.add_static_box(add(at, [0., -0.5, 0.]), [25., 0.5, 10.], [0., 0., 0., 1.], floor);
        at
    };
    for set in ["srv", "stock"] {
        let s = set == "srv";
        let floor = if s { SRV_FLOOR } else { stock.floor };
        let prop = if s { SRV_PROP } else { stock.prop };
        let mut body = |px: &mut Px, tracks: &mut Vec<PxTrack>, name: String, at: [f32; 3], origin: [f32; 3], shape: &Shape, m: Material, rot: [f32; 4], mass: f32, damping: (f32, f32), v: [f32; 3], ccd: bool| {
            let b = px.add_dynamic(shape, m, at, rot, mass, damping.0, damping.1, ccd);
            px.set_velocity(b, v);
            tracks.push(PxTrack { name, body: b, origin, rows: Vec::new() });
            b
        };
        let id = [0., 0., 0., 1.];
        let a = new_cell(&mut px, floor);
        body(&mut px, &mut tracks, format!("{set}-drop"), add(a, [0., 1.8, 0.]), a, &crate_shape, prop, id, CRATE_MASS, (0.05, 0.05), [0.; 3], false);
        let a = new_cell(&mut px, floor);
        body(&mut px, &mut tracks, format!("{set}-droptilt"), add(a, [0., 1.8, 0.]), a, &crate_shape, prop, tilt(), CRATE_MASS, (0.05, 0.05), [0.; 3], false);
        let a = new_cell(&mut px, floor);
        for i in 0..3 {
            body(&mut px, &mut tracks, format!("{set}-stack{i}"), add(a, [0.05 * i as f32, 0.3 + 0.6 * i as f32, 0.]), a, &crate_shape, prop, id, CRATE_MASS, (0.05, 0.05), [0.; 3], false);
        }
        let a = new_cell(&mut px, floor);
        body(&mut px, &mut tracks, format!("{set}-throw"), add(a, [-15., 1.5, 0.]), a, &Shape::Sphere(0.16), prop, id, 0.4, (0.2, 1.5), [8., 2., 0.], true);
        let a = new_cell(&mut px, floor);
        body(&mut px, &mut tracks, format!("{set}-slide"), add(a, [-15., 0.3, 0.]), a, &crate_shape, prop, id, CRATE_MASS, (0.05, 0.05), [3., 0., 0.], false);
        let a = new_cell(&mut px, floor);
        body(&mut px, &mut tracks, format!("{set}-ice"), add(a, [-15., 0.3, 0.]), a, &crate_shape, SRV_ICE, id, CRATE_MASS, (0.05, 0.05), [3., 0., 0.], false);
        let a = new_cell(&mut px, floor);
        let half = stock.walker_height / 2. - stock.walker_radius;
        let feet = stock.walker_center - stock.walker_height / 2.;
        let w = body(&mut px, &mut tracks, format!("{set}-walk"), add(a, [-10., -feet + 0.02, 0.]), a, &Shape::Capsule(stock.walker_radius, half, stock.walker_center), stock.walker_idle, id, stock.walker_mass, (0., 0.05), [0.; 3], true);
        px.lock_rotation(w);
        walkers.push(Walker { body: w, vrn: 0., vr: 0., idle: true });
    }
    // Diagnostic (no game counterpart): a walker that is on the Idle material from the start, set sliding at the speed
    // the stock walker has when it goes idle. Shows whether the game's dead stop comes from the material or from
    // switching it under a contact that already exists.
    let d = new_cell(&mut px, stock.floor);
    let feet = stock.walker_center - stock.walker_height / 2.;
    let idle = px.add_dynamic(&Shape::Capsule(stock.walker_radius, stock.walker_height / 2. - stock.walker_radius, stock.walker_center), stock.walker_idle, add(d, [-10., -feet, 0.]), [0., 0., 0., 1.], stock.walker_mass, 0., 0.05, true);
    px.lock_rotation(idle);
    tracks.push(PxTrack { name: "diag-idleslide".into(), body: idle, origin: d, rows: Vec::new() });
    let g = new_cell(&mut px, stock.floor);
    let home = add(g, [0., 0.3, 0.]);
    let grab = px.add_dynamic(&crate_shape, stock.prop, home, [0., 0., 0., 1.], CRATE_MASS, 0.5, 0.5, false);
    tracks.push(PxTrack { name: "stock-grab".into(), body: grab, origin: g, rows: Vec::new() });
    let dt = settings.dt;
    let steps = (SECONDS / dt).round() as usize;
    let mut force = [0.; 3];
    let started = std::time::Instant::now();
    for step in 0..steps {
        let t = step as f32 * dt;
        for k in tracks.iter_mut() {
            let s = px.state(k.body);
            let p = sub([s[0], s[1], s[2]], k.origin);
            k.rows.push([step as f32, t, p[0], p[1], p[2], s[3], s[4], s[5], s[6], s[7], s[8], s[9], s[10], s[11], s[12], s[13]]);
        }
        if step == 25 {
            px.set_velocity(idle, [0., 0., 0.4789]);
        }
        stock_grab(&mut px, grab, home, t, dt, &mut force);
        for w in walkers.iter_mut() {
            stock_walk(&mut px, w, stock, t, dt);
        }
        px.step();
    }
    let seconds = started.elapsed().as_secs_f64();
    (tracks.into_iter().map(|k| Track { name: k.name, rows: k.rows }).collect(), seconds)
}
/// PhysGrabObject.FixedUpdate's pull for one holder of strength 1 holding the centre of mass (GrabStrengthGet 1,
/// GrabForceScaleGet 1 there), the stock 0.5 damping while held; let go at 4 s.
fn stock_grab(px: &mut Px, b: Body, home: [f32; 3], t: f32, dt: f32, force: &mut [f32; 3]) {
    if t >= 4. {
        px.set_damping(b, 0.05, 0.05);
        return;
    }
    let target = add(home, if t < 2. { [0., 1.2, 0.] } else { [1., 1.2, 0.] });
    let point = px.center(b);
    let mass = px.mass(b);
    let pull = clamp(scale(clamp(sub(target, point), 4.), 10.), 4.);
    let pv = px.velocity_at(b, point);
    let mut a = scale(clamp(sub(scale(pull, 0.9), scale(pv, 0.5)), 4.), 2. / mass * 4.);
    let near = (length(sub(target, point)) * 10.).min(1.);
    a = scale(a, near);
    let gain = 2. * 4. * near / mass;
    a = scale(a, 1. / (gain * (0.5 * dt + 0.9 * 20. * dt * dt)).max(1.));
    let applied = lerp3(*force, a, 0.8);
    *force = a;
    px.set_damping(b, 0.5, 0.5);
    px.add_force_at(b, scale(applied, mass), point, PxForceMode::eFORCE);
}
/// PlayerController.FixedUpdate's walk, 2 m/s ahead (+z) from 0.5 s to 2 s.
fn stock_walk(px: &mut Px, w: &mut Walker, stock: &Stock, t: f32, dt: f32) {
    let target = if (0.5..2.).contains(&t) { stock.walk_speed } else { 0. };
    let k = stock.move_friction * dt;
    w.vrn = if w.idle { target } else { w.vrn + (target - w.vrn) * k };
    let s = px.state(w.body);
    if w.vrn.abs() > 0.1 {
        w.idle = false;
        px.set_material(w.body, stock.walker_move);
        w.vr += (w.vrn - w.vr) * k;
        px.add_force(w.body, [-s[3], 0., w.vr - s[5]], PxForceMode::eIMPULSE);
    } else {
        w.idle = true;
        px.set_material(w.body, stock.walker_idle);
        w.vr = 0.;
    }
}

// ---------------------------------------------------------------- Rapier, as the server runs it
const TICK: f32 = 1. / 30.;
struct RTrack {
    name: String,
    body: RigidBodyHandle,
    origin: [f32; 3],
    rows: Vec<Row>,
}
fn vec(a: [f32; 3]) -> Vector {
    Vector::new(a[0], a[1], a[2])
}
/// The "srv" set as world.rs and props.rs build it now: dt 1/30, Rapier's default solver, statics at 0.7, props with
/// CCD and their damping, a player capsule of 60 kg driven by motor.rs, the grab of props_hold.
pub fn rapier() -> (Vec<Track>, f64) {
    let mut w = PhysicsWorld::new();
    w.integration_parameters.dt = TICK;
    let mut tracks: Vec<RTrack> = Vec::new();
    let mut cells = 0;
    let mut new_cell = |w: &mut PhysicsWorld| {
        let at = cell(cells);
        cells += 1;
        w.colliders.insert(ColliderBuilder::cuboid(25., 0.5, 10.).translation(vec(add(at, [0., -0.5, 0.]))).friction(0.7).build());
        at
    };
    let prop = |w: &mut PhysicsWorld, collider: ColliderBuilder, at: [f32; 3], rot: [f32; 4], damping: (f32, f32), v: [f32; 3]| {
        let rotation = Rotation::from_xyzw(rot[0], rot[1], rot[2], rot[3]);
        let (b, _) = w.insert(
            RigidBodyBuilder::dynamic().pose(Pose::from_parts(vec(at), rotation)).ccd_enabled(true).linear_damping(damping.0).angular_damping(damping.1).linvel(vec(v)),
            collider,
        );
        b
    };
    let crate_collider = |friction: f32, min: bool| {
        let c = ColliderBuilder::cuboid(0.3, 0.3, 0.3).mass(CRATE_MASS).friction(friction).restitution(0.1);
        if min { c.friction_combine_rule(CoefficientCombineRule::Min) } else { c }
    };
    let id = [0., 0., 0., 1.];
    let a = new_cell(&mut w);
    let b = prop(&mut w, crate_collider(0.6, false), add(a, [0., 1.8, 0.]), id, (0.05, 0.05), [0.; 3]);
    tracks.push(RTrack { name: "srv-drop".into(), body: b, origin: a, rows: Vec::new() });
    let a = new_cell(&mut w);
    let b = prop(&mut w, crate_collider(0.6, false), add(a, [0., 1.8, 0.]), tilt(), (0.05, 0.05), [0.; 3]);
    tracks.push(RTrack { name: "srv-droptilt".into(), body: b, origin: a, rows: Vec::new() });
    let a = new_cell(&mut w);
    for i in 0..3 {
        let b = prop(&mut w, crate_collider(0.6, false), add(a, [0.05 * i as f32, 0.3 + 0.6 * i as f32, 0.]), id, (0.05, 0.05), [0.; 3]);
        tracks.push(RTrack { name: format!("srv-stack{i}"), body: b, origin: a, rows: Vec::new() });
    }
    let a = new_cell(&mut w);
    let b = prop(&mut w, ColliderBuilder::ball(0.16).mass(0.4).friction(0.6).restitution(0.1), add(a, [-15., 1.5, 0.]), id, (0.2, 1.5), [8., 2., 0.]);
    tracks.push(RTrack { name: "srv-throw".into(), body: b, origin: a, rows: Vec::new() });
    let a = new_cell(&mut w);
    let b = prop(&mut w, crate_collider(0.6, false), add(a, [-15., 0.3, 0.]), id, (0.05, 0.05), [3., 0., 0.]);
    tracks.push(RTrack { name: "srv-slide".into(), body: b, origin: a, rows: Vec::new() });
    let a = new_cell(&mut w);
    let b = prop(&mut w, crate_collider(0.03, true), add(a, [-15., 0.3, 0.]), id, (0.05, 0.05), [3., 0., 0.]);
    tracks.push(RTrack { name: "srv-ice".into(), body: b, origin: a, rows: Vec::new() });
    let a = new_cell(&mut w);
    let (walker, _) = w.insert(
        RigidBodyBuilder::dynamic().translation(vec(add(a, [-10., 0.85 + 0.02, 0.]))).lock_rotations().ccd_enabled(true),
        ColliderBuilder::capsule_y(0.55, 0.3).mass(60.).friction(0.).friction_combine_rule(CoefficientCombineRule::Min),
    );
    tracks.push(RTrack { name: "srv-walk".into(), body: walker, origin: a, rows: Vec::new() });
    let g = new_cell(&mut w);
    let home = add(g, [0., 0.3, 0.]);
    let grab = prop(&mut w, crate_collider(0.6, false), home, id, (0.05, 0.05), [0.; 3]);
    tracks.push(RTrack { name: "srv-grab".into(), body: grab, origin: g, rows: Vec::new() });
    let mut motor = Motor::default();
    let mut force = Vector::ZERO;
    let steps = (SECONDS / TICK).round() as usize;
    let started = std::time::Instant::now();
    for step in 0..steps {
        let t = step as f32 * TICK;
        for k in tracks.iter_mut() {
            let b = &w.bodies[k.body];
            let p = b.translation();
            let (v, r, q) = (b.linvel(), b.angvel(), b.rotation());
            k.rows.push([step as f32, t, p.x - k.origin[0], p.y - k.origin[1], p.z - k.origin[2], v.x, v.y, v.z, r.x, r.y, r.z, q.x, q.y, q.z, q.w, if b.is_sleeping() { 1. } else { 0. }]);
        }
        // The walker: motor.rs over the tick, its ground speed set on the body (world.rs, on foot).
        let keys = if (0.5..2.).contains(&t) { [0., 1.] } else { [0., 0.] };
        let delta = motor.advance(Drive { keys, yaw: 0., crouch: false, sprint: false, grounded: true, ice: false }, TICK);
        let mut v = w.bodies[walker].linvel();
        v.x = delta[0] / TICK;
        v.z = delta[1] / TICK;
        w.bodies[walker].set_linvel(v, true);
        if t < 4. {
            srv_grab(&mut w, grab, home, t, &mut force);
        }
        w.step();
    }
    let seconds = started.elapsed().as_secs_f64();
    (tracks.into_iter().map(|k| Track { name: k.name, rows: k.rows }).collect(), seconds)
}
/// props_hold for one holder at the centre (props.rs): the stock law at 30 Hz, its gain bound, an impulse of the
/// force over the tick, then the hold's own 0.967 a tick and its turn to the held rotation.
fn srv_grab(w: &mut PhysicsWorld, b: RigidBodyHandle, home: [f32; 3], t: f32, force: &mut Vector) {
    let dt = TICK;
    let target = vec(add(home, if t < 2. { [0., 1.2, 0.] } else { [1., 1.2, 0.] }));
    let body = &w.bodies[b];
    let point = body.translation();
    let mass = body.mass();
    let offset = target - point;
    let cl = |v: Vector, max: f32| if v.length() > max && v.length() > 0. { v * (max / v.length()) } else { v };
    let pull = cl(cl(offset, 4.) * 10., 4.);
    let mut a = cl(pull * 0.9 - body.velocity_at_point(point) * 0.5, 4.) * 2. / mass * 4.;
    let near = (offset.length() * 10.).min(1.);
    a *= near;
    let gain = 2. * 4. * near / mass * (0.5 * dt + 0.9 * 20. * dt * dt);
    a /= gain.max(1.);
    let applied = force.lerp(a, 0.8);
    *force = a;
    let body = &mut w.bodies[b];
    body.apply_impulse_at_point(applied * mass * dt, point, true);
    body.set_linvel(body.linvel() * 0.967, true);
    let (axis, mut angle) = (Rotation::IDENTITY * body.rotation().inverse()).to_axis_angle();
    if angle > std::f32::consts::PI {
        angle -= std::f32::consts::TAU;
    }
    let desired = cl(axis * angle * 8., 10.);
    let spin = body.angvel() * 0.7;
    body.set_angvel(spin + cl(desired - spin, 60. / (1. + mass) * dt), true);
}

pub fn write(dir: &str, engine: &str, tracks: &[Track]) {
    let dir = std::path::Path::new(dir).join(engine);
    std::fs::create_dir_all(&dir).unwrap();
    for k in tracks {
        let mut out = String::from("step,t,x,y,z,vx,vy,vz,wx,wy,wz,qx,qy,qz,qw,sleep\n");
        for r in &k.rows {
            out.push_str(&r.iter().map(|x| format!("{x:?}")).collect::<Vec<_>>().join(","));
            out.push('\n');
        }
        std::fs::write(dir.join(format!("{}.csv", k.name)), out).unwrap();
    }
}
/// FNV-1a over every bit of every row: two runs that agree to the last bit hash the same.
pub fn digest(tracks: &[Track]) -> u64 {
    let mut h: u64 = 0xcbf29ce484222325;
    for k in tracks {
        for r in &k.rows {
            for x in r {
                for byte in x.to_bits().to_le_bytes() {
                    h = (h ^ byte as u64).wrapping_mul(0x100000001b3);
                }
            }
        }
    }
    h
}
