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
mod replay_regression {
    //! A room is one PhysX scene stepped by one thread with no workers: the same history replays bit for bit, on any
    //! thread, beside other rooms. A room restored from worlds.json is built as a new one is (worlds.json keeps no
    //! body, only the evening and the activities), so its bodies are in the same order as a new room's and two
    //! restorations of one save replay alike.
    use super::*;
    fn map() -> Arc<Map> {
        Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap())
    }
    /// Everything every body is (pose and speeds, to the bit) and what each player is doing, one number a tick.
    fn state(r: &Room) -> u64 {
        let mut h = 0xcbf29ce484222325u64;
        let mut eat = |x: u32| {
            h ^= x as u64;
            h = h.wrapping_mul(0x100000001b3);
        };
        for (_, b) in r.physics.bodies.iter() {
            let (t, q, v, w) = (b.translation(), *b.rotation(), b.linvel(), b.angvel());
            for x in [t.x, t.y, t.z, q.x, q.y, q.z, q.w, v.x, v.y, v.z, w.x, w.y, w.z] {
                eat(x.to_bits());
            }
        }
        for (a, p) in &r.players {
            eat(*a as u32);
            eat(u32::from(p.tumble.is_some()) | u32::from(p.seat.is_some()) << 1 | u32::from(p.role.flying) << 2 | u32::from(p.crouched) << 3 | u32::from(p.grab.is_some()) << 4);
        }
        eat(r.activities.progress.to_bits());
        h
    }
    /// What the scenario did at least once: knocked somebody down, sat, rode, flew, held a prop.
    #[derive(Default, Debug, PartialEq, Clone, Copy)]
    struct Seen {
        tumbles: u32,
        knocks: usize,
        sat: bool,
        rode: bool,
        flew: bool,
        held: bool,
    }
    /// Five players for 25 s: walking, sprinting, jumping, crouching and throwing themselves about at random (a seeded
    /// generator), two running into each other and going down, one sitting down and getting up, one boarding the express
    /// and riding it south, one operator flying and landing, one grabbing a prop and throwing it.
    fn play(r: &mut Room, seed: u64) -> (Vec<u64>, Seen) {
        let mut rng = seed;
        let mut next = move || {
            rng = rng.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
            (rng >> 33) as u32
        };
        r.open = true;
        for a in 1..=5 {
            if !r.players.contains_key(&a) {
                r.join(a, format!("p{a}")).unwrap();
            }
        }
        let origin = Vector::from_array(r.map.origin);
        let (mut out, mut seen) = (Vec::new(), Seen::default());
        let mut told = Vec::new();
        for tick in 0..crate::ticks(25.) as u32 {
            let seq = tick + 1;
            for a in 1..=5 {
                let pick = next();
                let mut i = Input { seq, yaw: (pick % 360) as f32, ..Default::default() };
                i.direction = [((pick >> 9) % 3) as f32 - 1., ((pick >> 11) % 3) as f32 - 1.];
                i.sprint = (pick >> 13) % 3 == 0;
                i.jump = (pick >> 15) % 20 == 0;
                i.crouch = (pick >> 17) % 25 == 0;
                i.tumble = (pick >> 19) % 150 == 0;
                if a == 4 {
                    i.vertical = ((pick >> 21) % 3) as f32 - 1.;
                }
                if a <= 2 && (140..260).contains(&tick) {
                    // The first runs at the second, who stands still, and throws itself down 1.3 m short.
                    let gap = r.physics.bodies[r.players[&2].body].translation().z - r.physics.bodies[r.players[&1].body].translation().z;
                    i = if a == 2 || tick < 150 { Input { seq, ..Default::default() } } else { Input { seq, direction: [0., 1.], sprint: true, tumble: gap <= 1.3, ..Default::default() } };
                }
                let _ = r.input(a, i);
            }
            let mut acted = |r: &mut Room, a: i32, act: Action| told.push(format!("{tick} {a} {:?}", r.action(a, act)));
            match tick {
                140 => {
                    let at = r.physics.bodies[r.players[&2].body].translation();
                    r.physics.bodies[r.players[&1].body].set_translation(at - Vector::Z * 5., true);
                }
                40 => {
                    let track = Track::new(&r.map);
                    let platform = track.at(Activities::car_at(r.activities.progress, 0)) + Vector::new(-2.5, 1.3, 0.);
                    r.physics.bodies[r.players[&3].body].set_translation(platform + origin, true);
                }
                45 => acted(r, 3, Action::Board { berth: 0 }),
                50 => r.activities.direction = -2,
                60 => {
                    r.set_role(4, StageRole::Operator).unwrap();
                    acted(r, 4, Action::RoleFlight);
                }
                700 => acted(r, 4, Action::RoleFlight),
                80 => {
                    let seat = r.map.point(r.map.seats[0].position);
                    r.physics.bodies[r.players[&5].body].set_translation(seat + Vector::new(0.8, 1.0, 0.), true);
                }
                90 => acted(r, 5, Action::Sit { seat: 0 }),
                400 => acted(r, 5, Action::Stand),
                500 => {
                    let prop = r.props.iter().position(|p| r.physics.bodies[p.body].is_dynamic()).unwrap();
                    let at = r.physics.bodies[r.props[prop].body].translation();
                    r.physics.bodies[r.players[&2].body].set_translation(at + Vector::new(1.2, 0.9, 0.), true);
                }
                505 => {
                    let prop = r.props.iter().position(|p| r.physics.bodies[p.body].is_dynamic()).unwrap();
                    acted(r, 2, Action::PropGrab { prop, point: None });
                }
                560 => acted(r, 2, Action::PropThrow { strength: 1., aim: None }),
                t if t > 900 && t % 50 == 0 => acted(r, 3, Action::Disembark),
                _ => {}
            }
            r.step();
            seen.tumbles += r.players.values().filter(|p| p.tumble.is_some()).count() as u32;
            seen.knocks = r.tumble_hits.len().max(seen.knocks);
            seen.sat |= r.players[&5].seat.is_some();
            seen.rode |= r.activities.berths.contains(&3) && r.activities.speed > 1.;
            seen.flew |= r.players[&4].role.flying;
            seen.held |= r.players[&2].grab.is_some();
            out.push(state(r));
        }
        out.push(told.iter().fold(0u64, |h, s| s.bytes().fold(h, |h, b| (h ^ b as u64).wrapping_mul(0x100000001b3))));
        assert_eq!(complaints(), 0, "PhysX said nothing on this thread");
        (out, seen)
    }
    #[test]
    fn a_room_replays_bit_for_bit_on_any_thread_beside_other_rooms() {
        let (first, seen) = play(&mut Room::new("replay".into(), map(), 7).unwrap(), 1);
        assert!(seen.tumbles > 0 && seen.knocks > 0 && seen.sat && seen.rode && seen.flew && seen.held, "the scenario did all it should: {seen:?}");
        // The same room on another thread while a third room plays something else on a third.
        let other = std::thread::spawn(|| play(&mut Room::new("other".into(), map(), 7).unwrap(), 2).0);
        let again = std::thread::spawn(|| play(&mut Room::new("replay".into(), map(), 7).unwrap(), 1));
        let (second, seen2) = again.join().unwrap();
        let third = other.join().unwrap();
        let apart = first.iter().zip(&second).position(|(a, b)| a != b);
        assert!(apart.is_none() && first.len() == second.len() && seen == seen2, "the replay parted at tick {apart:?}");
        assert!(third != first, "a different history is a different room");
    }
    #[test]
    fn a_room_restored_from_its_save_is_built_as_a_new_one_and_replays_alike() {
        // A room that has been lived in: people came and went, the express went south, the gate was opened.
        let mut lived = Room::new("RED".into(), map(), 9).unwrap();
        play(&mut lived, 3);
        lived.leave(2).unwrap();
        lived.activities.rail[5] = Activities::clock(lived.tick);
        for _ in 0..crate::ticks(3.) {
            lived.step();
        }
        let saved = serde_json::to_string(&lived.saved()).unwrap();
        let keys: Vec<String> = serde_json::from_str::<Value>(&saved).unwrap().as_object().unwrap().keys().cloned().collect();
        assert!(keys.iter().all(|k| ["room", "open", "stamp", "tick", "activities", "evening"].contains(&k.as_str())), "worlds.json keeps the 2.18 fields: {keys:?}");
        let restore = || Room::restore(serde_json::from_str(&saved).unwrap(), map(), 9).unwrap();
        let (mut one, mut two) = (restore(), restore());
        // In the order a new room has its bodies, each where the save puts it (the express on the line, not at the
        // origin), before anybody steps it.
        let order = |r: &Room| r.physics.bodies.iter().map(|(h, b)| format!("{h:?} {:?}", b.body_type())).collect::<Vec<_>>();
        let fresh = Room::new("RED".into(), map(), 9).unwrap();
        assert_eq!(order(&one), order(&fresh), "a restored room's bodies are a new room's");
        assert_eq!(state(&one), state(&two));
        let track = Track::new(&one.map);
        let coach = one.physics.bodies[one.coach_body].translation() - Vector::from_array(one.map.origin);
        assert!(coach.distance(track.at(lived.activities.progress - 5.30)) < 1e-3, "the express is where it was left: {coach:?}");
        let (a, _) = play(&mut one, 4);
        let (b, _) = play(&mut two, 4);
        assert!(a == b, "two restorations of one save part at tick {:?}", a.iter().zip(&b).position(|(x, y)| x != y));
    }
    #[test]
    #[ignore = "a measurement: run with --ignored --nocapture"]
    fn measure_whether_a_player_who_came_and_went_changes_what_the_others_do() {
        // Without PhysX's enhanced determinism a scene does not promise the same result when other bodies were added
        // or taken away before; a restored room never meets this (it is built anew), a live one does.
        let mut quiet = Room::new("a".into(), map(), 1).unwrap();
        let mut visited = Room::new("a".into(), map(), 1).unwrap();
        visited.open = true;
        visited.join(9, "visitor".into()).unwrap();
        visited.leave(9).unwrap();
        let (a, _) = play(&mut quiet, 5);
        let (b, _) = play(&mut visited, 5);
        println!("MEASURE history: after a visitor came and went the room parts at tick {:?} of {}", a.iter().zip(&b).position(|(x, y)| x != y), a.len());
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
