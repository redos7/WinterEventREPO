// Parity with the game itself. The probe's physics spike laid these cases out in the stock game (REPO 0.5.4, Unity
// 6000.3, PhysX 4.1.2) and recorded every body before every one of its steps (tests/data/physx219-unity.csv): crates
// dropped flat and tilted, a stack of three, a ball thrown, a crate shoved along the floor and along ice, all on the
// server's own materials; a walker on the stock PlayerController's law; a crate held by the stock grabber's pull.
// Here the same bodies go through the world's own engine (src/physics), the walker through a room and its players'
// law, the held crate through the world's own pull (props.rs `grab_pull`), and each must keep within 2 mm of where it
// was in the game, every step for six seconds.
#[cfg(test)]
mod parity {
    use super::*;

    const RECORDED: &str = include_str!("../tests/data/physx219-unity.csv");
    const STEPS: usize = 300;
    const TOLERANCE: f32 = 0.002;
    /// The case's track: where the body was (x, y, z) and how it was turned, before each step.
    fn recorded(case: &str) -> Vec<(Vector, Rotation)> {
        let rows: Vec<(Vector, Rotation)> = RECORDED
            .lines()
            .filter(|l| l.starts_with(case) && l.as_bytes().get(case.len()) == Some(&b','))
            .map(|l| {
                let v: Vec<f32> = l.split(',').skip(2).map(|s| s.parse().unwrap()).collect();
                (Vector::new(v[0], v[1], v[2]), Rotation::from_xyzw(v[3], v[4], v[5], v[6]))
            })
            .collect();
        assert_eq!(rows.len(), STEPS, "{case}");
        rows
    }
    /// The worst distance and the worst turn (radians) between a track and the game's.
    fn worst(case: &str, track: &[(Vector, Rotation)]) -> (f32, f32) {
        let game = recorded(case);
        let (mut far, mut turned, mut parted) = (0f32, 0f32, None);
        for (k, ((p, q), (gp, gq))) in track.iter().zip(&game).enumerate() {
            let d = p.distance(*gp);
            if d > 1e-5 && parted.is_none() {
                parted = Some(k);
            }
            if d > far {
                far = d;
                if d > TOLERANCE {
                    eprintln!("{case}: step {k} at {p:?}, in the game {gp:?}");
                }
            }
            turned = turned.max(2. * q.dot(*gq).abs().min(1.).acos());
        }
        eprintln!("parity {case}: {:.4} mm, {:.4} deg (parts by 0.01 mm at step {parted:?})", far * 1000., turned.to_degrees());
        (far, turned)
    }
    #[derive(Clone, Copy)]
    struct Material {
        dynamic: f32,
        r#static: f32,
        bounce: f32,
        combine: CoefficientCombineRule,
    }
    // The server's (world.rs statics; props.rs props; ice taking the lesser) and the game's (its project default under
    // the levels' floors, and PhysGrabObject on every valuable).
    const FLOOR: Material = Material { dynamic: 0.7, r#static: 0.7, bounce: 0., combine: CoefficientCombineRule::Average };
    const PROP: Material = Material { dynamic: 0.6, r#static: 0.6, bounce: 0.1, combine: CoefficientCombineRule::Average };
    const ICE: Material = Material { dynamic: ICE_FRICTION, r#static: ICE_FRICTION, bounce: 0.1, combine: CoefficientCombineRule::Min };
    const STOCK_FLOOR: Material = Material { dynamic: 0.5, r#static: 0.1, bounce: 0.3, combine: CoefficientCombineRule::Average };
    const STOCK_PROP: Material = Material { dynamic: 0.25, r#static: 0.05, bounce: 0.3, combine: CoefficientCombineRule::Average };
    fn dressed(c: ColliderBuilder, m: Material) -> ColliderBuilder {
        c.frictions(m.r#static, m.dynamic)
            .restitution(m.bounce)
            .friction_combine_rule(m.combine)
            .restitution_combine_rule(CoefficientCombineRule::Average)
    }
    /// The probe's cell for a case: a floor 50 by 20 m with its top at the cell's origin, where the probe laid it (far
    /// from the game's own origin, which is where the precision of the game's floats comes from). Tracks are local to it.
    fn cell(case: &str, floor: Material) -> (PhysicsWorld, Vector) {
        const CELLS: [&str; 16] = [
            "srv-drop", "srv-droptilt", "srv-stack", "srv-throw", "srv-slide", "srv-ice", "srv-walk",
            "stock-drop", "stock-droptilt", "stock-stack", "stock-throw", "stock-slide", "stock-ice", "stock-walk", "diag-idleslide", "stock-grab",
        ];
        let index = CELLS.iter().position(|c| *c == case).unwrap();
        let origin = Vector::new(-600. + 80. * index as f32, 400., 0.);
        let mut w = PhysicsWorld::new();
        w.colliders.insert(dressed(ColliderBuilder::cuboid(25., 0.5, 10.).translation(origin + Vector::new(0., -0.5, 0.)), floor));
        (w, origin)
    }
    const CRATE: f32 = 0.3;
    fn body(w: &mut PhysicsWorld, shape: ColliderBuilder, m: Material, mass: f32, at: Vector, turn: Rotation, damping: (f32, f32), v: Vector, ccd: bool) -> RigidBodyHandle {
        let b = RigidBodyBuilder::dynamic().pose(Pose::from_parts(at, turn)).linvel(v).linear_damping(damping.0).angular_damping(damping.1).ccd_enabled(ccd);
        w.insert(b, dressed(shape, m).mass(mass)).0
    }
    fn run(w: &mut PhysicsWorld, origin: Vector, bodies: &[RigidBodyHandle], mut each: impl FnMut(&mut PhysicsWorld, usize)) -> Vec<Vec<(Vector, Rotation)>> {
        let mut tracks = vec![Vec::new(); bodies.len()];
        for k in 0..STEPS {
            for (t, b) in tracks.iter_mut().zip(bodies) {
                t.push((w.bodies[*b].translation() - origin, *w.bodies[*b].rotation()));
            }
            each(w, k);
            w.step();
        }
        tracks
    }
    fn tilt() -> Rotation {
        Rotation::from_axis_angle(Vector::new(1., 0., 0.6).normalize(), 30f32.to_radians())
    }
    fn free(case: &str, shape: ColliderBuilder, m: Material, mass: f32, at: Vector, turn: Rotation, damping: (f32, f32), v: Vector, ccd: bool) -> (f32, f32) {
        let (mut w, origin) = cell(case, FLOOR);
        let b = body(&mut w, shape, m, mass, origin + at, turn, damping, v, ccd);
        worst(case, &run(&mut w, origin, &[b], |_, _| {})[0])
    }

    #[test]
    fn the_step_is_unitys() {
        assert_eq!(PhysicsWorld::new().integration_parameters.dt, crate::physics::STEP);
        let r = Room::new("parity".into(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 1).unwrap();
        assert_eq!(r.physics.integration_parameters.dt, crate::physics::STEP);
    }

    #[test]
    fn dropped_crates_fall_bounce_and_settle_as_in_the_game() {
        let cube = || ColliderBuilder::cuboid(CRATE, CRATE, CRATE);
        let (far, _) = free("srv-drop", cube(), PROP, 2., Vector::new(0., 1.8, 0.), Rotation::IDENTITY, (0.05, 0.05), Vector::ZERO, false);
        assert!(far <= TOLERANCE, "flat drop off by {far}");
        let (far, _) = free("srv-droptilt", cube(), PROP, 2., Vector::new(0., 1.8, 0.), tilt(), (0.05, 0.05), Vector::ZERO, false);
        assert!(far <= TOLERANCE, "tilted drop off by {far}");
    }

    #[test]
    fn a_stack_of_three_settles_as_in_the_game() {
        let (mut w, origin) = cell("srv-stack", FLOOR);
        let crates: Vec<_> = (0..3)
            .map(|i| body(&mut w, ColliderBuilder::cuboid(CRATE, CRATE, CRATE), PROP, 2., origin + Vector::new(0.05 * i as f32, 0.3 + 0.6 * i as f32, 0.), Rotation::IDENTITY, (0.05, 0.05), Vector::ZERO, false))
            .collect();
        for (i, track) in run(&mut w, origin, &crates, |_, _| {}).iter().enumerate() {
            let (far, _) = worst(&format!("srv-stack{i}"), track);
            assert!(far <= TOLERANCE, "crate {i} of the stack off by {far}");
        }
    }

    #[test]
    fn a_thrown_ball_flies_bounces_and_rolls_as_in_the_game() {
        let (far, _) = free("srv-throw", ColliderBuilder::ball(0.16), PROP, 0.4, Vector::new(-15., 1.5, 0.), Rotation::IDENTITY, (0.2, 1.5), Vector::new(8., 2., 0.), true);
        assert!(far <= TOLERANCE, "thrown ball off by {far}");
    }

    #[test]
    fn a_shoved_crate_trips_on_the_floor_and_glides_on_ice_as_in_the_game() {
        let at = Vector::new(-15., 0.3, 0.);
        let (far, _) = free("srv-slide", ColliderBuilder::cuboid(CRATE, CRATE, CRATE), PROP, 2., at, Rotation::IDENTITY, (0.05, 0.05), Vector::new(3., 0., 0.), false);
        assert!(far <= TOLERANCE, "shoved crate off by {far}");
        let (far, _) = free("srv-ice", ColliderBuilder::cuboid(CRATE, CRATE, CRATE), ICE, 2., at, Rotation::IDENTITY, (0.05, 0.05), Vector::new(3., 0., 0.), false);
        assert!(far <= TOLERANCE, "crate on ice off by {far}");
    }

    #[test]
    fn a_held_crate_is_lifted_carried_and_let_go_as_in_the_game() {
        // One holder of grab strength 1 holding it by its centre of mass: up 1.2 m for two seconds, a metre aside for
        // two more, then let go. Unity's time is the step count by its step.
        let (mut w, origin) = cell("stock-grab", STOCK_FLOOR);
        let home = origin + Vector::new(0., 0.3, 0.);
        let held = body(&mut w, ColliderBuilder::cuboid(CRATE, CRATE, CRATE), STOCK_PROP, 2., home, Rotation::IDENTITY, (0.5, 0.5), Vector::ZERO, false);
        let mut force = Vector::ZERO;
        let tracks = run(&mut w, origin, &[held], |w, k| {
            let t = k as f32 * crate::physics::STEP;
            let b = &mut w.bodies[held];
            if t >= 4. {
                b.set_linear_damping(0.05);
                b.set_angular_damping(0.05);
                return;
            }
            let to = home + if t < 2. { Vector::new(0., 1.2, 0.) } else { Vector::new(1., 1.2, 0.) };
            let point = b.center_of_mass();
            let pull = grab_pull(b, point, to, 1., true, false, crate::physics::STEP);
            let applied = force.lerp(pull, 0.8);
            force = pull;
            b.set_linear_damping(HELD_DAMPING);
            b.set_angular_damping(HELD_DAMPING);
            let mass = b.mass();
            b.apply_impulse_at_point(applied * mass * crate::physics::STEP, point, true);
        });
        let (far, _) = worst("stock-grab", &tracks[0]);
        assert!(far <= TOLERANCE, "held crate off by {far}");
    }

    #[test]
    fn a_player_walks_and_stops_as_the_stock_walker() {
        // A player of the room, on the hall's floor, on the players' own law: still for half a second, ahead at a walk
        // for a second and a half, then nothing (Unity's time: walking from the 26th step to the 100th).
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        map.props.clear();
        map.quest = None;
        let mut r = Room::new("parity".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "walker".into()).unwrap();
        let mut seq = 1;
        for _ in 0..crate::ticks(3.) {
            r.input(1, Input { seq, ..Default::default() }).unwrap();
            r.step();
            seq += 1;
        }
        let body = r.players[&1].body;
        let mut track = Vec::new();
        for k in 0..STEPS {
            track.push(r.physics.bodies[body].translation());
            let walking = (26..=100).contains(&k);
            r.input(1, Input { seq, direction: if walking { [0., 1.] } else { [0., 0.] }, ..Default::default() }).unwrap();
            r.step();
            seq += 1;
        }
        // Both from where they stood when they set off (the game's walker was dropped 2 cm onto its floor first).
        let game = recorded("srv-walk");
        let (from, game_from) = (track[25], game[25].0);
        let mut far = 0f32;
        for k in 25..STEPS {
            let d = (track[k] - from).distance(game[k].0 - game_from);
            if d > far && d > TOLERANCE {
                eprintln!("srv-walk: step {k} {:?}, in the game {:?}", track[k] - from, game[k].0 - game_from);
            }
            far = far.max(d);
        }
        eprintln!("parity srv-walk: {:.4} mm", far * 1000.);
        assert!(far <= TOLERANCE, "walker off by {far}");
    }
}
