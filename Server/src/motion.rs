// Motion on PhysX (2.19): a body that is down lies on the ground, seats, the express and its riders, the gate and the
// operator's flight are kinematic targets and switched shapes; and a room replays bit for bit.

impl Room {
    /// Where the rail gate and the express are to be at the end of this step: their kinematic targets (PhysX moves a
    /// kinematic body there over the step, at the pace that takes, and pushes what it meets at that pace). `teleport`
    /// puts them there at once instead, as a new or restored room does: a body starts at the world's origin, and moved
    /// from there by a target the express crossed 90 m of the estate in its first step (4500 m/s). A rider is put on
    /// their berth at once for the same reason (`Action::Board`): driven there, they went 129 m/s for a step, and that
    /// is the speed their snapshot told.
    fn kinematic_targets(&mut self, teleport: bool) {
        let age = if self.activities.rail[5] == 0 {
            0.
        } else {
            Activities::clock(self.tick).wrapping_sub(self.activities.rail[5]) as f32 / 1000.
        };
        let t = ((age - 4.5) / 1.4).clamp(0., 1.);
        let shift = 3.05 * t * t * (3. - 2. * t);
        let track = Track::new(&self.map);
        let origin = Vector::from_array(self.map.origin);
        let rail = |s: f32| Pose::from_parts(track.at(s) + origin, track.frame(s));
        let cars = self.car_bodies.iter().enumerate().map(|(i, body)| (*body, rail(Activities::car_at(self.activities.progress, i + 1))));
        let gate = Pose::from_parts(self.map.point([shift, 1.39, -35.49]), *self.physics.bodies[self.gate_body].rotation());
        let all = [(self.gate_body, gate), (self.engine_body, rail(self.activities.progress)), (self.coach_body, rail(self.activities.progress - 5.30))];
        for (handle, pose) in all.into_iter().chain(cars) {
            let rb = &mut self.physics.bodies[handle];
            if teleport {
                rb.set_position(pose, false);
            } else {
                rb.set_next_kinematic_position(pose);
            }
        }
    }
}

/// PhysX's complaints on this thread (each test steps its rooms on its own thread).
#[cfg(test)]
fn complaints() -> u64 {
    #[cfg(not(feature = "rapier"))]
    return crate::physics::thread_errors();
    #[cfg(feature = "rapier")]
    return crate::physics::errors();
}

#[cfg(test)]
mod motion_regression {
    //! What a body down, a seat, the express, the gate and the operator's flight do on PhysX, as measured on it.
    use super::*;
    fn room_at(spots: &[[f32; 3]]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for (i, s) in spots.iter().enumerate() {
            map["arrivals"][i] = json!(s);
        }
        let mut r = Room::new("motion".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        for (i, _) in spots.iter().enumerate() {
            r.join(i as i32 + 1, format!("p{i}")).unwrap();
        }
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        r
    }
    fn at(r: &Room, a: i32) -> Vector {
        r.physics.bodies[r.players[&a].body].translation()
    }
    fn speed(r: &Room, a: i32) -> f32 {
        r.physics.bodies[r.players[&a].body].linvel().length()
    }
    /// The ground straight under a player's middle.
    fn ground(r: &Room, a: i32) -> f32 {
        let p = at(r, a);
        let c = r.players[&a].collider;
        let (_, d) = r.physics.cast_ray(&Ray::new(p + Vector::Y * 2.5, Vector::NEG_Y), 10., true, QueryFilter::default().exclude_collider(c)).unwrap();
        p.y + 2.5 - d
    }
    /// How far a player on their feet stands above the ground (a standing capsule's feet are 0.85 under its middle).
    fn feet_over_ground(r: &Room, a: i32) -> f32 {
        at(r, a).y - 0.85 - ground(r, a)
    }
    fn go(r: &mut Room, seq: &mut u32, inputs: &[(i32, Input)]) {
        *seq += 1;
        for (a, i) in inputs {
            r.input(*a, Input { seq: *seq, ..i.clone() }).unwrap();
        }
        r.step();
    }
    fn still(n: i32) -> Vec<(i32, Input)> {
        (1..=n).map(|a| (a, Input::default())).collect()
    }
    /// Next to the first carriage at the home platform, within reach of its berths.
    fn platform(r: &Room) -> Vector {
        let track = Track::new(&r.map);
        track.at(Activities::car_at(r.activities.progress, 0)) + Vector::new(-2.5, 1.3, 0.) + Vector::from_array(r.map.origin)
    }
    #[test]
    fn a_body_thrown_down_lies_on_the_ground_not_in_it() {
        // The plain, the trestle's lawn (the stand's tumble spot) and the hall's floor. Measured: its lowest point
        // 0.0 to 0.2 mm over the ground once it lies still, its two parts weighing the stock 2 kg.
        let complained = complaints();
        for spot in [[-40.0, 0.24, -48.0], [18.5, 0.6, -44.0], [0.0, 0.55, -6.84]] {
            let mut r = room_at(&[spot]);
            let mut seq = 0;
            for _ in 0..crate::ticks(0.6) {
                go(&mut r, &mut seq, &[(1, Input { direction: [0., 1.], sprint: true, ..Default::default() })]);
            }
            go(&mut r, &mut seq, &[(1, Input { direction: [0., 1.], sprint: true, tumble: true, ..Default::default() })]);
            for t in 0..crate::ticks(4.) {
                go(&mut r, &mut seq, &still(1));
                if t > crate::ticks(2.5) {
                    let rb = &r.physics.bodies[r.players[&1].body];
                    let gap = rb.translation().y + tumble_lowest(*rb.rotation()) - ground(&r, 1);
                    assert!(gap.abs() < 0.005, "at {spot:?} the body lies {gap:.4} m over the ground");
                }
            }
            assert!(r.players[&1].tumble.is_some() && (r.physics.bodies[r.players[&1].body].mass() - BODY_MASS).abs() < 1e-3);
        }
        assert_eq!(complaints(), complained, "PhysX said nothing");
    }
    #[test]
    fn a_new_or_restored_room_has_the_express_on_the_line_before_its_first_step() {
        // Moved from the origin by its first target the coach crossed 90 m in one step.
        let r = room_at(&[[-40.0, 0.24, -48.0]]);
        let mut fresh = Room::new("fresh".into(), r.map.clone(), 1).unwrap();
        let before = fresh.physics.bodies[fresh.coach_body].translation();
        fresh.open = true;
        fresh.join(1, "a".into()).unwrap();
        fresh.step();
        let moved = fresh.physics.bodies[fresh.coach_body].translation().distance(before);
        assert!(moved < 1e-4, "the coach stands at the platform: {moved:.2} m in the first step");
    }
    #[test]
    fn boarding_rides_and_gets_off_at_a_stop() {
        // One stands on the first carriage beside berth 0 when another boards it from the platform.
        let mut r = room_at(&[[-40.0, 0.24, -48.0], [-38.0, 0.24, -48.0]]);
        let origin = Vector::from_array(r.map.origin);
        let (berth0, frame) = r.activities.rider(&r.map, 0);
        let b2 = r.players[&2].body;
        r.physics.bodies[b2].set_translation(berth0 + frame * Vector::new(0.42, 0., 0.) + origin + Vector::Y * 0.05, true);
        let b1 = r.players[&1].body;
        let spot = platform(&r);
        r.physics.bodies[b1].set_translation(spot, true);
        let mut seq = 0;
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(2));
        }
        r.action(1, Action::Board { berth: 0 }).unwrap();
        // On the berth at once and at rest: driven there by its target it went 129 m/s for a step, and said so.
        let mut beside = 0f32;
        for t in 0..crate::ticks(0.5) {
            go(&mut r, &mut seq, &still(2));
            assert!((at(&r, 1) - origin).distance(r.activities.rider(&r.map, 0).0) < 1e-4, "on the berth");
            if t == 0 {
                assert!(r.snapshot()["players"][0]["velocity"] == json!([0., 0., 0.]), "boarding is not a flight: {}", r.snapshot()["players"][0]["velocity"]);
            }
            beside = beside.max(speed(&r, 2));
        }
        assert!(beside < 0.1, "the one beside the berth is not thrown: {beside:.2} m/s");
        // The ride south: on the berth every step, at the express's pace (measured: 0.0 mm off at up to 4.6 m/s).
        r.action(2, Action::Board { berth: 3 }).ok();
        r.activities.direction = -2;
        let mut fastest = 0f32;
        for _ in 0..crate::ticks(60.) {
            go(&mut r, &mut seq, &still(2));
            assert!((at(&r, 1) - origin).distance(r.activities.rider(&r.map, 0).0) < 1e-3, "riding on the berth");
            fastest = fastest.max(r.activities.speed);
            if r.activities.direction == -2 && r.activities.speed == 0. && r.activities.progress > 1. {
                break;
            }
        }
        assert!(fastest > 4. && r.activities.speed == 0., "the express went and stopped south: {fastest:.2}");
        // Off at the south platform: on its floor and still (measured: 3 mm over it, 0.8 m/s at most while it settles).
        r.action(1, Action::Disembark).unwrap();
        let mut fastest = 0f32;
        for _ in 0..crate::ticks(1.5) {
            go(&mut r, &mut seq, &still(2));
            fastest = fastest.max(speed(&r, 1));
        }
        let feet = feet_over_ground(&r, 1);
        assert!(r.physics.bodies[b1].is_dynamic() && (-0.01..0.02).contains(&feet) && fastest < 1.5 && speed(&r, 1) < 0.05, "off on the platform: feet {feet:.3}, {fastest:.2} m/s");
        assert!(r.envelope_trips == [0; 2] && (r.physics.bodies[b1].mass() - BODY_MASS).abs() < 1e-3);
    }
    #[test]
    fn one_seated_is_not_moved_by_who_walks_into_them_and_stands_up_on_the_floor() {
        let mut r = room_at(&[[-40.0, 0.24, -48.0], [-38.0, 0.24, -48.0]]);
        let seat = MAP_SEATS;
        let spot = r.map.point(r.map.seats[seat].position);
        let (b1, b2) = (r.players[&1].body, r.players[&2].body);
        r.physics.bodies[b1].set_translation(spot + Vector::new(0.9, 1.0, 0.), true);
        r.physics.bodies[b2].set_translation(spot + Vector::new(3.0, 1.2, 0.), true);
        let mut seq = 0;
        for _ in 0..crate::ticks(0.5) {
            go(&mut r, &mut seq, &still(2));
        }
        // Sat down from a run: at rest on the seat at once.
        go(&mut r, &mut seq, &[(1, Input { direction: [1., 0.], sprint: true, ..Default::default() }), (2, Input::default())]);
        r.action(1, Action::Sit { seat }).unwrap();
        let sat = at(&r, 1);
        assert!((sat - (spot + Vector::Y * 1.4)).length() < 1e-5);
        let mut walker = 0f32;
        for _ in 0..crate::ticks(2.) {
            go(&mut r, &mut seq, &[(1, Input::default()), (2, Input { direction: [-1., 0.], sprint: true, ..Default::default() })]);
            assert!(at(&r, 1).distance(sat) < 1e-4 && r.snapshot()["players"][0]["velocity"] == json!([0., 0., 0.]), "seated and still");
            walker = walker.max(speed(&r, 2));
        }
        assert!(walker < 5.5 && (at(&r, 2) - spot).x < 1.5, "the walker ran into the bench and was not thrown: {walker:.2} m/s");
        r.action(1, Action::Stand).unwrap();
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(2));
        }
        let feet = feet_over_ground(&r, 1);
        assert!(r.physics.bodies[b1].is_dynamic() && (-0.01..0.02).contains(&feet) && speed(&r, 1) < 0.05, "up on the floor: feet {feet:.3}");
        assert!(r.envelope_trips == [0; 2]);
    }
    #[test]
    fn the_gate_shoves_at_its_own_pace_and_a_flying_operator_passes_through_and_lands() {
        let complained = complaints();
        // Standing where the rail gate slides as it opens: carried along at the gate's pace (its top speed is
        // 3.05 m over 1.4 s on a smoothstep, 3.27 m/s), not thrown.
        let mut r = room_at(&[[2.2, 0.6, -35.49], [-40.0, 0.24, -48.0]]);
        let mut seq = 0;
        r.activities.rail[5] = Activities::clock(r.tick);
        let (mut peak, mut moved, start) = (0f32, 0f32, at(&r, 1));
        for _ in 0..crate::ticks(8.) {
            go(&mut r, &mut seq, &still(2));
            peak = peak.max(speed(&r, 1));
            moved = moved.max(at(&r, 1).distance(start));
        }
        assert!(moved > 1. && peak < 3.27 * 1.1 && r.envelope_trips == [0; 2], "shoved {moved:.2} m at up to {peak:.2} m/s");
        // The operator flies through a player and a prop: its shape is off, nothing is pushed.
        r.set_role(2, StageRole::Operator).unwrap();
        let b2 = r.players[&2].body;
        r.action(2, Action::RoleFlight).unwrap();
        let other = at(&r, 1);
        let prop = r.props.iter().position(|p| r.physics.bodies[p.body].is_dynamic()).unwrap();
        let prop_at = r.physics.bodies[r.props[prop].body].translation();
        for (from, target) in [(other, 1), (prop_at, 0)] {
            r.physics.bodies[b2].set_translation(from + Vector::new(-3., 0., 0.), true);
            for _ in 0..crate::ticks(1.5) {
                go(&mut r, &mut seq, &[(1, Input::default()), (2, Input { direction: [1., 0.], ..Default::default() })]);
            }
            assert!(at(&r, 2).x > from.x + 2., "flew through");
            let pushed = if target == 1 { at(&r, 1).distance(other) } else { r.physics.bodies[r.props[prop].body].translation().distance(prop_at) };
            assert!(pushed < 1e-4 && !r.physics.colliders[r.players[&2].collider].is_enabled(), "flying through pushed nothing: {pushed:.4}");
        }
        // Landed back in the estate: a walker again, on the ground.
        r.action(2, Action::RoleFlight).unwrap();
        for _ in 0..crate::ticks(1.5) {
            go(&mut r, &mut seq, &still(2));
        }
        let feet = feet_over_ground(&r, 2);
        assert!(r.physics.bodies[b2].is_dynamic() && r.physics.colliders[r.players[&2].collider].is_enabled() && (r.physics.bodies[b2].mass() - BODY_MASS).abs() < 1e-3, "a walker again");
        assert!((-0.01..0.02).contains(&feet) && speed(&r, 2) < 0.05 && r.envelope_trips == [0; 2], "on the ground: feet {feet:.3}");
        assert_eq!(complaints(), complained, "PhysX said nothing");
    }
}

#[cfg(test)]
mod tumble_measure {
    use super::*;
    #[test]
    #[ignore = "a measurement: run with --ignored --nocapture"]
    fn measure_how_fast_a_body_thrown_down_goes() {
        for sprint in [true, false] {
            let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
            map["arrivals"][0] = json!([-40.0, 0.24, -48.0]);
            let mut r = Room::new("m".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
            r.open = true;
            r.join(1, "a".into()).unwrap();
            let mut seq = 0;
            let mut push = |r: &mut Room, i: Input| {
                seq += 1;
                r.input(1, Input { seq, ..i }).unwrap();
                r.step();
            };
            for _ in 0..crate::ticks(1.5) {
                push(&mut r, Input { direction: [0., 1.], sprint, ..Default::default() });
            }
            push(&mut r, Input { direction: [0., 1.], sprint, tumble: true, ..Default::default() });
            let speed = |r: &Room| r.physics.bodies[r.players[&1].body].linvel().length();
            let mut curve = vec![speed(&r)];
            let (mut over2, mut over3) = (0, 0);
            for t in 0..crate::ticks(1.) {
                push(&mut r, Input::default());
                if t + 1 == crate::ticks(1. / 3.) || t + 1 == crate::ticks(0.5) {
                    curve.push(speed(&r));
                }
                over2 += u32::from(speed(&r) > TUMBLE_HURT_SPEED);
                over3 += u32::from(speed(&r) > 3.);
            }
            println!("MEASURE thrown down at {}: {:.2} m/s, then {:.2?} at 1/3 and 1/2 s; above 2 m/s for {:.2} s, above 3 for {:.2} s", if sprint { "a sprint" } else { "a walk" }, curve[0], &curve[1..], over2 as f32 / TICK_HZ as f32, over3 as f32 / TICK_HZ as f32);
        }
    }
}
