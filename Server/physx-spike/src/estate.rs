//! The estate in both engines: every static collider of cabaret.json (the boxes, the six collision meshes and the
//! quest wing's boxes, as Room::new lays them), a crate dropped on the hall floor, a crate slid across the pond
//! (on the ice a prop rubs with 0.03, as props_settle switches it), and the step cost of a full room.
use crate::cases::{SRV_FLOOR, SRV_ICE, SRV_PROP};
use crate::px::{Body, Material, Px, Settings, Shape};
use physx_sys::PxForceMode;
use rapier3d::prelude::*;
use red_native_world::motor::{Drive, Motor};
use red_native_world::world::{Map, PropShape};
use std::time::Instant;

fn load(path: &str) -> Map {
    Map::read(&std::fs::read(path).expect("map")).expect("map parses")
}
fn yaw_q(yaw: f32) -> [f32; 4] {
    let h = yaw.to_radians() / 2.;
    [0., h.sin(), 0., h.cos()]
}
fn at(map: &Map, p: [f32; 3]) -> [f32; 3] {
    [p[0] + map.origin[0], p[1] + map.origin[1], p[2] + map.origin[2]]
}
fn statics(map: &Map) -> Vec<&red_native_world::world::BoxDef> {
    map.colliders.iter().chain(map.quest.iter().flat_map(|q| q.colliders.iter())).collect()
}
pub fn rapier_world(map: &Map) -> (PhysicsWorld, f64) {
    let started = Instant::now();
    let mut w = PhysicsWorld::new();
    w.integration_parameters.dt = 1. / 30.;
    for b in statics(map) {
        w.colliders.insert(
            ColliderBuilder::cuboid(b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.)
                .translation(Vector::from_array(at(map, b.center)))
                .rotation(Vector::new(0., b.yaw.to_radians(), 0.))
                .friction(0.7)
                .build(),
        );
    }
    for m in &map.meshes {
        let vertices = m.vertices.iter().map(|p| Vector::from_array(at(map, *p))).collect();
        w.colliders.insert(ColliderBuilder::trimesh(vertices, m.triangles.clone()).expect("trimesh").friction(0.7).build());
    }
    // One empty step builds the broad phase the ray queries below walk.
    w.step();
    (w, started.elapsed().as_secs_f64())
}
pub fn physx_world(map: &Map, settings: Settings) -> (Px, f64) {
    let started = Instant::now();
    let mut px = Px::new(settings);
    for b in statics(map) {
        px.add_static_box(at(map, b.center), [b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.], yaw_q(b.yaw), SRV_FLOOR);
    }
    for m in &map.meshes {
        let vertices: Vec<[f32; 3]> = m.vertices.iter().map(|p| at(map, *p)).collect();
        px.add_static_mesh(&vertices, &m.triangles, SRV_FLOOR);
    }
    (px, started.elapsed().as_secs_f64())
}
/// Where a ray straight down from `from` meets the estate.
fn ground(w: &PhysicsWorld, from: [f32; 3]) -> Option<f32> {
    w.cast_ray(&Ray::new(Vector::from_array(from), Vector::NEG_Y), 40., true, QueryFilter::default()).map(|(_, toi)| from[1] - toi)
}
struct Run {
    rest: f32,
    travelled: f32,
    settle: f32,
    lowest: f32,
}
fn report(name: &str, engine: &str, r: &Run) {
    println!("{name:<10} {engine:<7} came to rest {:.3} m over where it began (centre), travelled {:.2} m, still after {:.2} s, lowest centre {:.3}", r.rest, r.travelled, r.settle, r.lowest);
}
pub fn estate(path: &str) {
    let map = load(path);
    let tris: usize = map.meshes.iter().map(|m| m.triangles.len()).sum();
    let boxes = statics(&map).len();
    let (mut rw, rt) = rapier_world(&map);
    let (mut px, pt) = physx_world(&map, Settings::unity());
    println!("estate: {boxes} boxes, {} meshes, {tris} triangles; built in rapier {:.0} ms, physx {:.0} ms (cooking {:.0} ms)", map.meshes.len(), rt * 1e3, pt * 1e3, px.cooking_seconds * 1e3);
    // The hall: the first arrival anchor, a crate's bottom 1.5 m over the floor.
    let a = at(&map, map.arrivals[0]);
    let floor = ground(&rw, [a[0], a[1] + 2., a[2]]).expect("hall floor");
    let drop = [a[0], floor + 1.8, a[2]];
    // The pond: the middle of the ice, slid toward +x at 3 m/s.
    let ice = &map.ice[0];
    let n = ice.outline.len() as f32;
    let (cx, cz) = (ice.outline.iter().map(|p| p[0]).sum::<f32>() / n, ice.outline.iter().map(|p| p[1]).sum::<f32>() / n);
    let c = at(&map, [cx, ice.level[1] + 2., cz]);
    let surface = ground(&rw, c).expect("pond");
    let slide = [c[0], surface + 0.3 + 0.002, c[2]];
    println!("hall floor at {floor:.3} (anchor 0), pond ice at {surface:.3} ({cx:.1}, {cz:.1} map-local), icy there: {}", map.icy(slide[0], slide[1] - 0.4, slide[2]));
    // Rapier, as props.rs makes a crate.
    let crate_r = |w: &mut PhysicsWorld, p: [f32; 3], v: [f32; 3]| {
        w.insert(
            RigidBodyBuilder::dynamic().translation(Vector::from_array(p)).ccd_enabled(true).linear_damping(0.05).angular_damping(0.05).linvel(Vector::from_array(v)),
            ColliderBuilder::cuboid(0.3, 0.3, 0.3).mass(2.).friction(0.6).restitution(0.1),
        )
    };
    let (hall_r, _) = crate_r(&mut rw, drop, [0.; 3]);
    let (pond_r, pond_rc) = crate_r(&mut rw, slide, [3., 0., 0.]);
    let hall_p = px.add_dynamic(&Shape::Box([0.3; 3]), SRV_PROP, drop, [0., 0., 0., 1.], 2., 0.05, 0.05, false);
    let pond_p = px.add_dynamic(&Shape::Box([0.3; 3]), SRV_PROP, slide, [0., 0., 0., 1.], 2., 0.05, 0.05, false);
    px.set_velocity(pond_p, [3., 0., 0.]);
    let mut runs_r = [Run { rest: 0., travelled: 0., settle: 0., lowest: f32::MAX }, Run { rest: 0., travelled: 0., settle: 0., lowest: f32::MAX }];
    let mut runs_p = [Run { rest: 0., travelled: 0., settle: 0., lowest: f32::MAX }, Run { rest: 0., travelled: 0., settle: 0., lowest: f32::MAX }];
    let starts = [drop, slide];
    let mut iced_p = false;
    for step in 0..(12. * 30.) as usize {
        let t = step as f32 / 30.;
        for (i, h) in [hall_r, pond_r].into_iter().enumerate() {
            let b = &rw.bodies[h];
            let p = b.translation();
            let r = &mut runs_r[i];
            r.lowest = r.lowest.min(p.y);
            r.rest = p.y - starts[i][1];
            r.travelled = ((p.x - starts[i][0]).powi(2) + (p.z - starts[i][2]).powi(2)).sqrt();
            if b.linvel().length() > 0.02 || b.angvel().length() > 0.05 {
                r.settle = t + 1. / 30.;
            }
        }
        // props_settle: the ice's friction while the prop is over the ice.
        let p = rw.bodies[pond_r].translation();
        let icy = map.icy(p.x, p.y - 0.1 - 0.3, p.z);
        let c = &mut rw.colliders[pond_rc];
        c.set_friction(if icy { 0.03 } else { 0.6 });
        c.set_friction_combine_rule(if icy { CoefficientCombineRule::Min } else { CoefficientCombineRule::Average });
        rw.step();
    }
    let dt = px.settings.dt;
    for step in 0..(12. / dt) as usize {
        let t = step as f32 * dt;
        for (i, b) in [hall_p, pond_p].into_iter().enumerate() {
            let s = px.state(b);
            let r = &mut runs_p[i];
            r.lowest = r.lowest.min(s[1]);
            r.rest = s[1] - starts[i][1];
            r.travelled = ((s[0] - starts[i][0]).powi(2) + (s[2] - starts[i][2]).powi(2)).sqrt();
            if (s[3] * s[3] + s[4] * s[4] + s[5] * s[5]).sqrt() > 0.02 || (s[6] * s[6] + s[7] * s[7] + s[8] * s[8]).sqrt() > 0.05 {
                r.settle = t + dt;
            }
        }
        let s = px.state(pond_p);
        let icy = map.icy(s[0], s[1] - 0.1 - 0.3, s[2]);
        if icy != iced_p {
            px.set_material(pond_p, if icy { SRV_ICE } else { SRV_PROP });
            iced_p = icy;
        }
        px.step();
    }
    report("hall drop", "rapier", &runs_r[0]);
    report("hall drop", "physx", &runs_p[0]);
    report("pond", "rapier", &runs_r[1]);
    report("pond", "physx", &runs_p[1]);
}
fn prop_shape(s: &PropShape) -> (Shape, ColliderBuilder) {
    match *s {
        PropShape::Box { size } => (Shape::Box([size[0] / 2., size[1] / 2., size[2] / 2.]), ColliderBuilder::cuboid(size[0] / 2., size[1] / 2., size[2] / 2.)),
        PropShape::Sphere { radius } => (Shape::Sphere(radius), ColliderBuilder::ball(radius)),
        PropShape::Capsule { half_height, radius } => (Shape::Capsule(radius, half_height, 0.), ColliderBuilder::capsule_y(half_height, radius)),
        PropShape::Cylinder { half_height, radius } => (Shape::Cylinder { half_height, radius, sides: 16 }, ColliderBuilder::cylinder(half_height, radius)),
    }
}
/// A full room: every authored prop where it stands, more of them (cup-sized cylinders and snowball-sized spheres)
/// on a grid over the courtyard up to `props`, and `players` walkers going round in slow circles (a third of them
/// at a run), each engine at its own rate for twenty simulated seconds.
pub fn bench(path: &str, players: usize, props: usize) {
    let map = load(path);
    let (mut rw, _) = rapier_world(&map);
    let (mut px, _) = physx_world(&map, Settings::unity());
    let mut defs: Vec<(Shape, ColliderBuilder, [f32; 3], [f32; 4], f32, bool)> = map
        .props
        .iter()
        .map(|d| {
            let (s, c) = prop_shape(&d.shape);
            (s, c, at(&map, d.position), d.rotation, d.mass, !matches!(d.shape, PropShape::Box { .. }))
        })
        .collect();
    'grid: for i in 0..40 {
        for j in 0..20 {
            if defs.len() >= props {
                break 'grid;
            }
            let p = at(&map, [-14. + 1.4 * i as f32, 4., -18. - 1.4 * j as f32]);
            let Some(g) = ground(&rw, p) else { continue };
            if g > map.origin[1] + 1.5 {
                continue;
            }
            let (s, c, mass) = if (i + j) % 2 == 0 {
                (Shape::Cylinder { half_height: 0.07, radius: 0.05, sides: 16 }, ColliderBuilder::cylinder(0.07, 0.05), 0.3)
            } else {
                (Shape::Sphere(0.16), ColliderBuilder::ball(0.16), 0.4)
            };
            defs.push((s, c, [p[0], g + 0.25, p[2]], [0., 0., 0., 1.], mass, true));
        }
    }
    let mut prop_p = Vec::new();
    for (s, c, p, q, mass, rolls) in &defs {
        let (ld, ad) = if *rolls { (0.2, 1.5) } else { (0.05, 0.05) };
        rw.insert(
            RigidBodyBuilder::dynamic().pose(Pose::from_parts(Vector::from_array(*p), Rotation::from_xyzw(q[0], q[1], q[2], q[3]))).ccd_enabled(true).linear_damping(ld).angular_damping(ad),
            c.clone().mass(*mass).friction(0.6).restitution(0.1),
        );
        prop_p.push(px.add_dynamic(s, SRV_PROP, *p, *q, *mass, ld, ad, true));
    }
    // Walkers at the arrival anchors (the hall's and then the courtyard's rows).
    let mut walkers_r = Vec::new();
    let mut walkers_p: Vec<(Body, [f32; 3], [f32; 3])> = Vec::new();
    let mut motors = Vec::new();
    let idle = Material::new(1., 1., 0., crate::px::Combine::Max, crate::px::Combine::Min);
    for i in 0..players.min(map.arrivals.len()) {
        let a = at(&map, map.arrivals[i]);
        let (b, _) = rw.insert(
            RigidBodyBuilder::dynamic().translation(Vector::new(a[0], a[1] + 0.4, a[2])).lock_rotations().ccd_enabled(true),
            ColliderBuilder::capsule_y(0.55, 0.3).mass(60.).friction(0.).friction_combine_rule(CoefficientCombineRule::Min),
        );
        walkers_r.push(b);
        motors.push(Motor::default());
        let w = px.add_dynamic(&Shape::Capsule(0.2, 0.65, 0.), idle, [a[0], a[1] + 0.4, a[2]], [0., 0., 0., 1.], 2., 0., 0.05, true);
        px.lock_rotation(w);
        walkers_p.push((w, [0.; 3], [0.; 3]));
    }
    println!("bench: {} props, {} walkers (arrival anchors {})", defs.len(), walkers_r.len(), map.arrivals.len());
    let seconds = 20.;
    let yaw = |i: usize, t: f32| (i as f32 * 37. + 25. * t) % 360.;
    // Rapier at 30 Hz.
    let mut times = Vec::new();
    for step in 0..(seconds * 30.) as usize {
        let t = step as f32 / 30.;
        let started = Instant::now();
        for (i, b) in walkers_r.iter().enumerate() {
            let d = motors[i].advance(Drive { keys: [0., 1.], yaw: yaw(i, t), crouch: false, sprint: i % 3 == 0, grounded: true, ice: false }, 1. / 30.);
            let mut v = rw.bodies[*b].linvel();
            v.x = d[0] * 30.;
            v.z = d[1] * 30.;
            rw.bodies[*b].set_linvel(v, true);
        }
        rw.step();
        times.push(started.elapsed().as_secs_f64() * 1e6);
    }
    summary("rapier 30 Hz", &mut times, 30.);
    // PhysX at 50 Hz, the stock walk (velocity closing a fifth and the body half of what is left each step).
    let mut times = Vec::new();
    let dt = px.settings.dt;
    for step in 0..(seconds / dt) as usize {
        let t = step as f32 * dt;
        let started = Instant::now();
        for (i, (b, vrn, vr)) in walkers_p.iter_mut().enumerate() {
            let speed = if i % 3 == 0 { 5. } else { 2. };
            let (s, c) = yaw(i, t).to_radians().sin_cos();
            let target = [s * speed, 0., c * speed];
            for k in 0..3 {
                vrn[k] += (target[k] - vrn[k]) * 10. * dt;
                vr[k] += (vrn[k] - vr[k]) * 10. * dt;
            }
            let st = px.state(*b);
            px.add_force(*b, [vr[0] - st[3], 0., vr[2] - st[5]], PxForceMode::eIMPULSE);
        }
        px.step();
        times.push(started.elapsed().as_secs_f64() * 1e6);
    }
    summary("physx 50 Hz", &mut times, 1. / dt as f64);
    let _ = prop_p;
}
fn summary(name: &str, times: &mut [f64], rate: f64) {
    let warm = (2. * rate) as usize;
    let t = &mut times[warm..];
    let mean = t.iter().sum::<f64>() / t.len() as f64;
    t.sort_by(|a, b| a.partial_cmp(b).unwrap());
    let p95 = t[(t.len() as f64 * 0.95) as usize];
    let max = t[t.len() - 1];
    println!("{name:<13} step mean {mean:7.0} us, p95 {p95:7.0} us, max {max:7.0} us; {:.1} ms of CPU per second of world", mean * rate / 1e3);
}
