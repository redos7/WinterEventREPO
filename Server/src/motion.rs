// Motion on PhysX (2.19): a body that is down lies on the ground, seats, the express and its riders, the gate and the
// operator's flight are kinematic targets and switched shapes; and a room replays bit for bit.

impl Room {
    /// The public path follows the right side of the line, including the trestle.
    /// Search along it, so another rider, a bench or a loose prop can never be the floor.
    fn train_exit(&self, actor: i32, berth: usize) -> Result<Vector> {
        let track = Track::new(&self.map);
        let s = Activities::car_at(self.activities.progress, berth / 4) - crate::activities::BERTHS[berth % 4][2];
        let origin = Vector::from_array(self.map.origin);
        let shape = standing();
        // On the inside of a bend the walkway is shorter than the rail. Search
        // farther along the rail there, but keep every landing near this berth.
        let beside = origin + crate::route::beside(&track, s, 1.88, 0.);
        for offset in [0., 0.82, -0.82, 1.6, -1.6, 2., -2., 2.4, -2.4, 2.8, -2.8] {
            let path = origin + crate::route::beside(&track, s + offset, 1.88, 0.);
            if path.distance(beside) > 1.75 {
                continue;
            }
            let ray = Ray::new(path + Vector::Y, Vector::NEG_Y);
            let Some((_, distance)) = self.physics.cast_ray(&ray, 1.3, true, QueryFilter::only_fixed().exclude_sensors()) else {
                continue;
            };
            if distance < 0.7 {
                continue;
            }
            let target = path + Vector::Y * (1.90 - distance);
            if self.role_clear(actor, target) && self.physics.intersect_shape(
                Pose::from_translation(target), shape.as_ref(),
                QueryFilter::default().exclude_collider(self.players[&actor].collider).exclude_sensors(),
            ).next().is_none() {
                return Ok(target);
            }
        }
        Err("aisle_occupied".into())
    }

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
        let gate = Pose::from_parts(self.map.point([GATE_SHUT[0] + shift, GATE_SHUT[1], GATE_SHUT[2]]), *self.physics.bodies[self.gate_body].rotation());
        let boiler = self.boiler_wall.zip(self.map.boiler.as_ref()).map(|(body, b)| {
            let progress = match self.activities.valves {
                [Some(a), Some(c)] => {
                    let elapsed = self.tick.saturating_sub(a.max(c)) as f32 / crate::TICK_HZ as f32;
                    ((elapsed - 0.6) / 1.6).clamp(0., 1.)
                }
                _ => 0.,
            };
            let shift = b.travel * progress * progress * (3. - 2. * progress);
            (body, Pose::from_translation(self.map.point(b.wall) - Vector::Z * shift))
        });
        let stars = self.star_door.zip(self.map.orrery()).map(|(body, o)| {
            let elapsed = self.activities.star_open.map_or(0., |start| {
                self.tick.saturating_sub(start) as f32 / crate::TICK_HZ as f32
            });
            let t = ((elapsed - 0.55) / 1.9).clamp(0., 1.);
            let drop = o.travel * t * t * (3. - 2. * t);
            (body, Pose::from_translation(self.map.point(o.wall) - Vector::Y * drop))
        });
        let station = self.station_door.zip(self.map.moon_line()).map(|(body, line)| {
            let elapsed = self.activities.first_run.map_or(0., |start| {
                self.tick.saturating_sub(start) as f32 / crate::TICK_HZ as f32
            });
            let t = ((elapsed - 4.8) / 1.8).clamp(0., 1.);
            let drop = line.travel * t * t * (3. - 2. * t);
            (body, Pose::from_translation(self.map.point(line.wall) - Vector::Y * drop))
        });
        for (handle, pose) in std::iter::once((self.gate_body, gate))
            .chain(boiler).chain(stars).chain(station).chain(self.deck_targets())
        {
            let rb = &mut self.physics.bodies[handle];
            if teleport {
                rb.set_position(pose, false);
            } else {
                rb.set_next_kinematic_position(pose);
            }
        }
    }
    /// The express's bodies one can stand on, in the order the "deck" of a player's row counts them (the engine,
    /// the first carriage, the carriages behind it; the client's ExcursionTrain.DeckBody counts alike).
    pub(crate) fn deck_bodies(&self) -> Vec<RigidBodyHandle> {
        [self.engine_body, self.coach_body].into_iter().chain(self.car_bodies.iter().copied()).collect()
    }
    /// Where each of them is to be at the end of this step (from the express's progress after `Activities::step`).
    fn deck_targets(&self) -> Vec<(RigidBodyHandle, Pose)> {
        let track = Track::new(&self.map);
        let origin = Vector::from_array(self.map.origin);
        let p = self.activities.progress;
        self.deck_bodies().into_iter().enumerate().map(|(i, body)| {
            let (center, turn) = if i == 0 {
                (track.at(p), track.frame(p))
            } else {
                track.coach(Activities::car_at(p, i - 1))
            };
            (body, Pose::from_parts(center + origin, turn))
        }).collect()
    }
    /// What the floor under each player on the express does to their feet this step: how fast the point of the
    /// carriage they stand on goes along the ground, from where it is to its target (the stock controller's
    /// `platformVelocity`, which it is handed by whatever carries it; horizontal, as the stock one is). Called once
    /// the targets are set and before anybody moves. A curve turns the carriage as it goes, so a rider at its end goes
    /// a little faster or slower than its middle and a little sideways: the point's own way, not the middle's.
    ///
    /// With it, how the body turns over the step (2.25): a rider's own pace over the floor turns with the carriage, as
    /// their place in it does, so that walking in a carriage going round a curve is walking on still ground in its frame.
    pub(crate) fn deck_carries(&self) -> std::collections::BTreeMap<i32, (Vector, crate::physics::Rotation)> {
        let targets = self.deck_targets();
        let mut out = std::collections::BTreeMap::new();
        for (actor, p) in &self.players {
            let Some((body, _)) = p.deck else { continue };
            let Some((_, next)) = targets.iter().find(|(b, _)| *b == body) else { continue };
            let rb = &self.physics.bodies[body];
            let at = self.physics.bodies[p.body].translation();
            let local = rb.rotation().inverse() * (at - rb.translation());
            let mut v = (next.rotation * local + next.translation - at) * crate::TICK_HZ as f32;
            v.y = 0.;
            let turn = next.rotation * rb.rotation().inverse();
            if v.is_finite() && turn.is_finite() {
                out.insert(*actor, (v, turn));
            }
        }
        out
    }
    /// For the player's row: which of the express's bodies they stand on (or last stood on, in the air) and where they
    /// are in its own frame, with how fast they go over it (the world's axes) and how long they have been off its floor:
    /// `[deck, x, y, z, vx, vy, vz, air]`. Their own
    /// client foresees them in that frame, so the answer is put back where they are in the carriage, not where the
    /// carriage was in the world when the world ran the tick.
    /// Which way each of the express's bodies faces (degrees, as a client's yaw: 0 along +z, 90 along +x), in the order
    /// `deck_bodies` counts them. A client on one of them sends its view and keys relative to it (crate::commands: the
    /// command's `deck`), and they are turned back with the body where this step's target leaves it (the frame the
    /// client foresaw the tick in: its carriage holds still through a foreseen tick): what the
    /// player sees as forward in the carriage is forward in it, at whatever point of the curve the world has it.
    pub(crate) fn deck_yaws(&self) -> Vec<f32> {
        self.deck_targets().iter().map(|(_, pose)| yaw_of(pose.rotation)).collect()
    }
    pub(crate) fn deck_row(&self, p: &Player) -> Option<Value> {
        let (body, air) = p.deck?;
        let index = self.deck_bodies().iter().position(|b| *b == body)?;
        let rb = &self.physics.bodies[body];
        let me = &self.physics.bodies[p.body];
        let r = me.translation() - rb.translation();
        // (as the row's position: the 2.24 crouched middle, `Player::lift`)
        let local = rb.rotation().inverse() * (r + Vector::Y * p.lift());
        let floor = rb.linvel() + rb.angvel().cross(r);
        // The pace over the floor in the body's own axes (2.25): the client keeps it in its carriage's frame.
        let v = rb.rotation().inverse() * (me.linvel() - floor);
        let round = |x: f32| (x * 1e4).round() / 1e4;
        Some(json!([index, round(local.x), round(local.y), round(local.z), round(v.x), round(v.y), round(v.z), round(air)]))
    }
}

/// A rotation's heading in degrees, as the client's yaw (Unity's: 0 along +z, 90 along +x).
pub(crate) fn yaw_of(r: crate::physics::Rotation) -> f32 {
    let f = r * Vector::new(0., 0., 1.);
    f.x.atan2(f.z).to_degrees()
}
/// A view and a direction sent relative to a body facing `deck_yaw` degrees, in the world's terms.
pub(crate) fn from_deck(direction: [f32; 2], yaw: f32, deck_yaw: f32) -> ([f32; 2], f32) {
    let (sin, cos) = deck_yaw.to_radians().sin_cos();
    ([direction[0] * cos + direction[1] * sin, -direction[0] * sin + direction[1] * cos], yaw + deck_yaw)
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
        // Start below the platform canopy so it cannot be mistaken for the floor.
        let (_, d) = r.physics.cast_ray(&Ray::new(p, Vector::NEG_Y), 10., true, QueryFilter::default().exclude_collider(c)).unwrap();
        p.y - d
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
        track.coach(Activities::car_at(r.activities.progress, 0)).0 + Vector::new(-2.5, 1.3, 0.) + Vector::from_array(r.map.origin)
    }
    /// Where a player is in the first carriage's own frame (x across, y up from the rail, z along it).
    fn in_coach(r: &Room, a: i32) -> Vector {
        let rb = &r.physics.bodies[r.coach_body];
        rb.rotation().inverse() * (at(r, a) - rb.translation())
    }
    /// Along the first carriage, its way (+1) or back (-1), as a world direction the client would send.
    fn along(r: &Room, way: f32) -> [f32; 2] {
        let z = *r.physics.bodies[r.coach_body].rotation() * Vector::Z * way;
        [z.x, z.z]
    }
    /// One player standing in the first carriage's aisle at the home platform, `z` along it from its middle.
    fn flat(v: Vector) -> Vector {
        Vector::new(v.x, 0., v.z)
    }
    fn in_carriage(z: f32) -> (Room, u32) {
        let mut r = room_at(&[[-40.0, 0.24, -48.0]]);
        let rb = &r.physics.bodies[r.coach_body];
        let spot = rb.translation() + *rb.rotation() * Vector::new(0., 1.09 + 0.86, z);
        let b = r.players[&1].body;
        r.physics.bodies[b].set_translation(spot, true);
        let mut seq = 0;
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(1));
        }
        assert!(r.players[&1].deck.is_some_and(|d| d.0 == r.coach_body), "standing in the carriage");
        (r, seq)
    }
    /// Sends the express off south and steps until it goes at its full pace.
    fn to_cruise(r: &mut Room, seq: &mut u32) -> Vec<Vector> {
        r.activities.direction = -2;
        let mut seen = vec![in_coach(r, 1)];
        for _ in 0..crate::ticks(6.) {
            go(r, seq, &still(1));
            seen.push(in_coach(r, 1));
            if r.activities.speed > 4.5 {
                break;
            }
        }
        assert!(r.activities.speed > 4.5, "the express got going: {:.2}", r.activities.speed);
        seen
    }
    /// To full pace and on until the carriage turns at more than 8 deg/s.
    fn to_first_curve(r: &mut Room, seq: &mut u32) {
        to_cruise(r, seq);
        let mut last = yaw_of(*r.physics.bodies[r.coach_body].rotation());
        for _ in 0..crate::ticks(60.) {
            go(r, seq, &still(1));
            let now = yaw_of(*r.physics.bodies[r.coach_body].rotation());
            let turning = ((now - last + 540.) % 360. - 180.) * crate::TICK_HZ as f32;
            last = now;
            if turning.abs() > 8. && r.activities.speed > 4.5 {
                break; // into the first curve at full pace
            }
        }
    }
    fn walk(r: &mut Room, seq: &mut u32, way: f32, sprint: bool, ticks: u64, jump_at: Option<u64>) {
        for t in 0..ticks {
            let i = Input { direction: if way == 0. { [0., 0.] } else { along(r, way) }, sprint, jump: jump_at == Some(t), ..Default::default() };
            go(r, seq, &[(1, i)]);
        }
    }
    #[test]
    fn one_standing_in_the_moving_carriage_stays_where_they_stand() {
        // From the platform away, along the curves and braked to a stop, nobody touching a key: carried as the floor
        // goes (the stock PlatformCarryIdle). Before 2.25 the friction of the Idle material alone carried them, and
        // it slipped.
        let (mut r, mut seq) = in_carriage(0.4);
        let start = in_coach(&r, 1);
        let mut worst = 0f32;
        for seen in to_cruise(&mut r, &mut seq) {
            worst = worst.max(flat(seen - start).length());
        }
        let mut stopped = false;
        for t in 0..crate::ticks(30.) {
            if t == crate::ticks(12.) {
                r.activities.direction = 0;
            }
            go(&mut r, &mut seq, &still(1));
            worst = worst.max(flat(in_coach(&r, 1) - start).length());
            if r.activities.speed == 0. {
                stopped = true;
                break;
            }
        }
        println!("MEASURE idle rider: drifted at most {:.4} m over the carriage through start, curves and stop", worst);
        assert!(stopped && worst < 0.02, "stood still in the carriage: drifted {worst:.3} m");
        assert!(r.envelope_trips == [0; 2]);
    }
    #[test]
    fn a_walk_along_the_moving_carriage_goes_as_far_as_one_on_the_ground() {
        // The same keys, the same ticks: once on the plain, once in the carriage at the express's full pace (both
        // ways along it), and once in it as it gets going. Over the floor they go as far as over the ground.
        let mut ground = room_at(&[[-40.0, 0.24, -48.0]]);
        let mut gs = 1;
        let g0 = at(&ground, 1);
        for t in 0..crate::ticks(0.8) {
            go(&mut ground, &mut gs, &[(1, Input { direction: [0., 1.], sprint: t >= crate::ticks(0.4), ..Default::default() })]);
        }
        for _ in 0..crate::ticks(0.6) {
            go(&mut ground, &mut gs, &still(1));
        }
        let on_ground = flat(at(&ground, 1) - g0).length();
        for (way, at_cruise) in [(-1f32, true), (1., true), (-1., false)] {
            let (mut r, mut seq) = in_carriage(1.6 * way.signum() * -1.);
            if at_cruise {
                to_cruise(&mut r, &mut seq);
            } else {
                r.activities.direction = -2;
            }
            let from = in_coach(&r, 1);
            for t in 0..crate::ticks(0.8) {
                walk(&mut r, &mut seq, way, t >= crate::ticks(0.4), 1, None);
            }
            walk(&mut r, &mut seq, 0., false, crate::ticks(0.6), None);
            let went = in_coach(&r, 1) - from;
            println!("MEASURE walk along the carriage way {way} cruise {at_cruise}: {:.4} m over the floor (ground {:.4}), {:.4} across", went.z * way, on_ground, went.x);
            assert!((went.z * way - on_ground).abs() < 0.03 && went.x.abs() < 0.02, "walked {:.3} along, {:.3} across (ground {on_ground:.3})", went.z * way, went.x);
            assert!(r.players[&1].deck.is_some() && r.envelope_trips == [0; 2]);
        }
    }
    #[test]
    fn keys_relative_to_the_carriage_walk_along_it_through_a_curve() {
        // (2.25 b) A client in a carriage sends its keys and view relative to it (crate::commands, flag bits 3 and
        // up); the world turns them with the carriage as it stands when it runs the tick. Its own picture has the
        // carriage a little further back or on round the curve, so with the world's yaw sent, "forward in the
        // carriage" came out a few degrees off and the picture was put right sideways at every answer.
        let (mut r, mut seq) = in_carriage(-1.2);
        to_cruise(&mut r, &mut seq);
        let mut last = yaw_of(*r.physics.bodies[r.coach_body].rotation());
        let mut turning = 0.;
        for _ in 0..crate::ticks(60.) {
            go(&mut r, &mut seq, &still(1));
            let now = yaw_of(*r.physics.bodies[r.coach_body].rotation());
            turning = ((now - last + 540.) % 360. - 180.) * crate::TICK_HZ as f32;
            last = now;
            if turning.abs() > 12. && r.activities.speed > 4.5 {
                break;
            }
        }
        assert!(turning.abs() > 12., "found a curve: {turning:.1} deg/s");
        let carriage = 1 + 1; // the first carriage is the express's body 1 (deck_bodies), sent as 1 + 1
        let mut ground = room_at(&[[-40.0, 0.24, -48.0]]);
        let mut gs = 1;
        let g0 = at(&ground, 1);
        let from = in_coach(&r, 1);
        let walk_ticks = crate::ticks(0.6) as u32;
        for i in 0..walk_ticks + crate::ticks(0.6) as u32 {
            let keys = if i < walk_ticks { 1. } else { 0. };
            let runs = vec![[0., keys, 0., 0., (8 * carriage) as f32, 1.]];
            seq += 1;
            r.input(1, Input { seq, cmds: Some(crate::commands::Commands { first: 1 + i, runs }), ..Default::default() }).unwrap();
            r.step();
            go(&mut ground, &mut gs, &[(1, Input { direction: [0., keys], ..Default::default() })]);
        }
        for _ in 0..crate::ticks(0.4) {
            seq += 1;
            r.input(1, Input { seq, cmds: None, ..Default::default() }).unwrap();
            r.step();
            go(&mut ground, &mut gs, &still(1));
        }
        let went = in_coach(&r, 1) - from;
        let on_ground = flat(at(&ground, 1) - g0).length();
        println!("MEASURE carriage-relative walk in a curve of {turning:.1} deg/s: {:.4} m along (ground {on_ground:.4}), {:.4} across", went.z, went.x);
        assert!((went.z - on_ground).abs() < 0.03 && went.x.abs() < 0.02, "walked {:.3} along, {:.3} across (ground {on_ground:.3})", went.z, went.x);
        assert!(r.players[&1].deck.is_some() && r.envelope_trips == [0; 2]);
    }
    #[test]
    fn a_late_tick_guessed_wrong_does_not_throw_a_rider_back_along_the_moving_carriage() {
        // (2.28 reg-b) undo_guess put a rider back at the WORLD position of the guessed steps while the carriage ran on
        // (4.6 m/s: ~9 cm back along the carriage per undone tick); against the 2.25 end boards that was a hop over the
        // board onto the coupling (stand rides r-clock0/r-noclock0/r-clock120/r-noclock120: 4 falls, each at a 0.28-0.65 m
        // server jump back). Three ticks of a step forward: on time, or late after the world guessed "standing" for them.
        let carriage = 1 + 1;
        let run = |late: bool| -> f32 {
            let (mut r, mut seq) = in_carriage(0.);
            to_cruise(&mut r, &mut seq);
            let mut cmd = 0u32;
            let send = |r: &mut Room, seq: &mut u32, first: u32, runs: Vec<[f32; 6]>| {
                *seq += 1;
                r.input(1, Input { seq: *seq, cmds: Some(crate::commands::Commands { first, runs }), ..Default::default() }).unwrap();
            };
            for _ in 0..crate::ticks(0.5) {
                cmd += 1;
                send(&mut r, &mut seq, cmd, vec![[0., 0., 0., 0., (8 * carriage) as f32, 1.]]);
                r.step();
            }
            let from = in_coach(&r, 1);
            if late {
                for _ in 0..3 {
                    seq += 1;
                    r.input(1, Input { seq, cmds: None, ..Default::default() }).unwrap();
                    r.step();
                }
                send(&mut r, &mut seq, cmd + 1, vec![[0., 1., 0., 0., (8 * carriage) as f32, 3.]]);
                cmd += 3;
            } else {
                for _ in 0..3 {
                    cmd += 1;
                    send(&mut r, &mut seq, cmd, vec![[0., 1., 0., 0., (8 * carriage) as f32, 1.]]);
                    r.step();
                }
            }
            for _ in 0..crate::ticks(1.) {
                cmd += 1;
                send(&mut r, &mut seq, cmd, vec![[0., 0., 0., 0., (8 * carriage) as f32, 1.]]);
                r.step();
            }
            assert!(r.players[&1].deck.is_some(), "still in the carriage (late {late})");
            in_coach(&r, 1).z - from.z
        };
        let (on_time, late) = (run(false), run(true));
        println!("MEASURE a step of 3 ticks in the moving carriage: on time {on_time:.3} m, late {late:.3} m");
        assert!((late - on_time).abs() < 0.05, "a late step moved the rider {late:.3} m along the carriage, on time {on_time:.3} m");
    }
    #[test]
    fn measure_a_prop_on_the_moving_carriage_floor() {
        // (2.25 b) A thing set down on the carriage's floor: where it is in the carriage as the express gets going,
        // goes round the curves and runs on (PhysX friction on the kinematic floor; nothing of ours carries it).
        let (mut r, mut seq) = in_carriage(-1.2);
        let prop = (0..r.props.len()).find(|i| r.physics.bodies[r.props[*i].body].is_dynamic()).expect("a dynamic prop");
        let rb = &r.physics.bodies[r.coach_body];
        let spot = rb.translation() + *rb.rotation() * Vector::new(0.2, 1.09 + 0.35, 0.9);
        let (b, turn) = (r.props[prop].body, *rb.rotation());
        r.physics.bodies[b].set_translation(spot, true);
        r.physics.bodies[b].set_rotation(turn, true);
        r.physics.bodies[b].set_linvel(Vector::ZERO, true);
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(1));
        }
        let local = |r: &Room| {
            let rb = &r.physics.bodies[r.coach_body];
            rb.rotation().inverse() * (r.physics.bodies[r.props[prop].body].translation() - rb.translation())
        };
        let start = local(&r);
        to_cruise(&mut r, &mut seq);
        let mut worst = 0f32;
        let mut lowest = start.y;
        for _ in 0..crate::ticks(20.) {
            go(&mut r, &mut seq, &still(1));
            let l = local(&r);
            worst = worst.max(flat(l - start).length());
            lowest = lowest.min(l.y);
        }
        println!("MEASURE prop on the carriage floor: start {:.3} {:.3} {:.3}, moved at most {worst:.3} m over the floor in 20 s at speed, lowest {lowest:.3}", start.x, start.y, start.z);
        assert!(lowest > start.y - 0.3, "it stays on the floor");
    }
    #[test]
    fn a_walk_as_the_express_speeds_up_goes_as_far_as_on_the_ground() {
        // (2.25 b) Halfway through its start (2.5 m/s and speeding up at 1.25 m/s²), both ways along the carriage.
        let mut ground = room_at(&[[-40.0, 0.24, -48.0]]);
        let mut gs = 1;
        let g0 = at(&ground, 1);
        for t in 0..crate::ticks(1.2) {
            go(&mut ground, &mut gs, &[(1, Input { direction: if t < crate::ticks(0.6) { [0., 1.] } else { [0., 0.] }, ..Default::default() })]);
        }
        let on_ground = flat(at(&ground, 1) - g0).length();
        for way in [-1f32, 1.] {
            let (mut r, mut seq) = in_carriage(0.7 * way * -1.);
            r.activities.direction = -2;
            for _ in 0..crate::ticks(2.) {
                go(&mut r, &mut seq, &still(1));
            }
            let from = in_coach(&r, 1);
            walk(&mut r, &mut seq, way, false, crate::ticks(0.6), None);
            walk(&mut r, &mut seq, 0., false, crate::ticks(0.6), None);
            let went = in_coach(&r, 1) - from;
            println!("MEASURE walk {way} as the express speeds up (now {:.2} m/s): {:.4} m over the floor, ground {on_ground:.4}", r.activities.speed, went.z * way);
            assert!((went.z * way - on_ground).abs() < 0.03, "walked {:.3}, ground {on_ground:.3}", went.z * way);
        }
    }
    #[test]
    fn a_jump_as_the_express_gets_going_lands_on_the_spot_it_left() {
        // (2.25 b) Jumping in place while the express speeds up (1.25 m/s² on the stand): in the air the rider is
        // carried as the floor speeds up (the world gives the change of the floor's pace, the client keeps the pace
        // over the floor), so they land where they left.
        let (mut r, mut seq) = in_carriage(0.);
        r.activities.direction = -2;
        for _ in 0..crate::ticks(2.) {
            go(&mut r, &mut seq, &still(1));
        }
        let from = in_coach(&r, 1);
        let v0 = r.activities.speed;
        let mut worst_row = 0f32;
        let mut last = in_coach(&r, 1);
        for t in 0..crate::ticks(1.5) {
            walk(&mut r, &mut seq, 0., false, 1, if t == 0 { Some(0) } else { None });
            // The row's pace over the floor (the carriage's axes) against how the place in the carriage really moves.
            let now = in_coach(&r, 1);
            let row = r.deck_row(&r.players[&1]).unwrap();
            let rv = Vector::new(row[4].as_f64().unwrap() as f32, 0., row[6].as_f64().unwrap() as f32);
            let real = flat(now - last) * crate::TICK_HZ as f32;
            if t > 0 && !r.players[&1].grounded { worst_row = worst_row.max((rv - real).length()); }
            last = now;
        }
        let off = flat(in_coach(&r, 1) - from).length();
        println!("MEASURE row's pace over the floor in the air vs the real one: worst {worst_row:.3} m/s");
        assert!(worst_row < 0.01, "the row tells the pace over the floor in the air: off by {worst_row:.3} m/s");
        println!("MEASURE jump as the express speeds up ({v0:.2} -> {:.2} m/s): landed {off:.4} m from where it left", r.activities.speed);
        assert!(r.activities.speed > v0 + 0.5, "it sped up");
        assert!(off < 0.02 && r.players[&1].grounded && r.players[&1].deck.is_some(), "landed {off:.3} m off");
    }
    #[test]
    fn a_jump_in_the_moving_carriage_lands_on_the_spot_it_left() {
        let (mut r, mut seq) = in_carriage(0.);
        to_cruise(&mut r, &mut seq);
        let from = in_coach(&r, 1);
        let mut high = 0f32;
        walk(&mut r, &mut seq, 0., false, crate::ticks(1.5), Some(0));
        for _ in 0..crate::ticks(0.5) {
            go(&mut r, &mut seq, &still(1));
            high = high.max(in_coach(&r, 1).y - from.y);
        }
        let off = flat(in_coach(&r, 1) - from).length();
        println!("MEASURE jump at full pace: landed {off:.4} m from where it left the floor");
        assert!(off < 0.02 && r.players[&1].grounded && r.players[&1].deck.is_some(), "landed {off:.3} m off");
        // And a jump with the keys held back the way it came lands where the same jump does on the ground.
        let from = in_coach(&r, 1);
        walk(&mut r, &mut seq, 1., false, crate::ticks(0.5), Some(0));
        walk(&mut r, &mut seq, 0., false, crate::ticks(1.), None);
        let went = (in_coach(&r, 1) - from).z;
        let mut ground = room_at(&[[-40.0, 0.24, -48.0]]);
        let mut gs = 1;
        let g0 = at(&ground, 1);
        for t in 0..crate::ticks(0.5) {
            go(&mut ground, &mut gs, &[(1, Input { direction: [0., 1.], jump: t == 0, ..Default::default() })]);
        }
        for _ in 0..crate::ticks(1.) {
            go(&mut ground, &mut gs, &still(1));
        }
        let on_ground = (at(&ground, 1) - g0).z;
        println!("MEASURE walking jump against the way: {went:.4} m over the floor, {on_ground:.4} on the ground");
        assert!((went - on_ground).abs() < 0.03, "{went:.3} over the floor, {on_ground:.3} on the ground");
    }
    #[test]
    fn jumps_in_the_curves_at_full_pace_land_on_the_spot_they_left() {
        // (2.25 train-d: in game a running jump in a curve at 4.6 m/s landed 0.3 m out, slid on and fell off the
        // open side.) A jump standing every 1.4 s from cruise to the stop south: where it lands over the floor.
        let (mut r, mut seq) = in_carriage(0.);
        to_first_curve(&mut r, &mut seq);
        let (mut worst, mut worst_rate, mut curved, mut left, mut max_rate, mut jumps, mut highest) = (0f32, 0f32, 0, 0, 0f32, 0, 9f32);
        for _ in 0..60 {
            if r.activities.speed < 3. {
                break;
            }
            let from = in_coach(&r, 1);
            let mut up = 0f32;
            let y0 = yaw_of(*r.physics.bodies[r.coach_body].rotation());
            jumps += 1;
            let mut off = 0f32;
            for t in 0..crate::ticks(1.4) {
                go(&mut r, &mut seq, &[(1, Input { jump: t == 2, ..Default::default() })]);
                off = off.max(flat(in_coach(&r, 1) - from).length());
                up = up.max(in_coach(&r, 1).y - from.y);
                if r.players[&1].deck.is_none() && r.players[&1].grounded {
                    left += 1;
                }
            }
            let rate = ((yaw_of(*r.physics.bodies[r.coach_body].rotation()) - y0 + 540.) % 360. - 180.).abs() / 1.4;
            max_rate = max_rate.max(rate);
            highest = highest.min(up);
            if rate > 5. {
                curved += 1;
            }
            if off > worst {
                worst = off;
                worst_rate = rate;
            }
        }
        println!("MEASURE {jumps} standing jumps (lowest {highest:.2} m up) through the curves at speed: worst {worst:.4} m off (curve {worst_rate:.1} deg/s), {curved} in curves (max {max_rate:.1} deg/s), ground ticks off the deck {left}");
        assert!(curved > 0 && highest > 0.3, "the ride went through a curve, every jump left the floor");
        assert!(left == 0 && worst < 0.05, "a jump in a curve landed {worst:.3} m off ({worst_rate:.1} deg/s)");
    }
    #[test]
    fn running_jumps_along_the_coach_in_the_curves_keep_to_the_aisle() {
        // (2.25 train-d: the stand's case.) A step along the aisle and a jump from the run, keys held in the air,
        // alternately to the carriage's front and back (the aisle is 0.82 m wide between the benches and 4.2 m long),
        // through the curves at speed: how far across it the jump carries one. Keys as the own client sends them on
        // the express (relative to the carriage, crate::commands) and, for comparison, as world directions.
        for relative in [true, false] {
            let (mut r, mut seq) = in_carriage(-1.);
            to_first_curve(&mut r, &mut seq);
            let (mut worst_x, mut worst_rate, mut left, mut runs, mut max_rate, mut cmd) = (0f32, 0f32, 0, 0, 0f32, 0u32);
            let (mut went, mut rose) = (9f32, 9f32);
            let mut way = 1f32;
            for _ in 0..60 {
                if r.activities.speed < 3. {
                    break;
                }
                let from = in_coach(&r, 1);
                let y0 = yaw_of(*r.physics.bodies[r.coach_body].rotation());
                runs += 1;
                let (mut x, mut up) = (0f32, 0f32);
                for t in 0..crate::ticks(1.4) {
                    let keys = t < crate::ticks(0.45);
                    let jump = t == crate::ticks(0.15);
                    if relative {
                        let carriage = 1 + 1;
                        let flags = (8 * carriage) as f32 + if jump { 1. } else { 0. };
                        let runs = vec![[0., if keys { way } else { 0. }, 0., 0., flags, 1.]];
                        seq += 1;
                        cmd += 1;
                        r.input(1, Input { seq, cmds: Some(crate::commands::Commands { first: cmd, runs }), ..Default::default() }).unwrap();
                        r.step();
                    } else {
                        let i = Input { direction: if keys { along(&r, way) } else { [0., 0.] }, jump, ..Default::default() };
                        go(&mut r, &mut seq, &[(1, i)]);
                    }
                    x = x.max((in_coach(&r, 1).x - from.x).abs());
                    up = up.max(in_coach(&r, 1).y - from.y);
                    if r.players[&1].deck.is_none() && r.players[&1].grounded {
                        left += 1;
                    }
                }
                went = went.min((in_coach(&r, 1).z - from.z).abs());
                rose = rose.min(up);
                let rate = ((yaw_of(*r.physics.bodies[r.coach_body].rotation()) - y0 + 540.) % 360. - 180.).abs() / 1.4;
                max_rate = max_rate.max(rate);
                if x > worst_x {
                    worst_x = x;
                    worst_rate = rate;
                }
                way = -way;
            }
            println!("MEASURE {runs} running jumps along the aisle at speed, keys {} (each at least {went:.2} m along, {rose:.2} m up; curves up to {max_rate:.1} deg/s): worst {worst_x:.4} m across ({worst_rate:.1} deg/s), ground ticks off the deck {left}", if relative { "relative to the carriage" } else { "as world directions" });
            if relative {
                assert!(runs > 20 && went > 0.5 && rose > 0.3 && left == 0 && worst_x < 0.1, "carried {worst_x:.3} m across the aisle in a curve of {worst_rate:.1} deg/s");
            }
        }
    }
    #[test]
    fn one_steps_off_the_carriage_at_a_stop_and_stands_on_the_ground() {
        let (mut r, mut seq) = in_carriage(0.);
        to_cruise(&mut r, &mut seq);
        // Braked by hand beside the walk south of the yard: one can get off anywhere and is on open ground.
        for _ in 0..crate::ticks(30.) {
            if r.activities.progress > 21. {
                r.activities.direction = 0;
            }
            go(&mut r, &mut seq, &still(1));
            if r.activities.speed == 0. {
                break;
            }
        }
        assert!(r.activities.speed == 0.);
        // Over the bench and off the side, to the east or the west, whichever is open ground.
        let across = *r.physics.bodies[r.coach_body].rotation() * Vector::X;
        let side = if r.physics.cast_ray(&Ray::new(at(&r, 1) + across * 2.5 + Vector::Y, Vector::NEG_Y), 4., true, QueryFilter::default()).is_some() { 1. } else { -1. };
        for t in 0..crate::ticks(1.2) {
            go(&mut r, &mut seq, &[(1, Input { direction: [across.x * side, across.z * side], jump: t == 2, ..Default::default() })]);
        }
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(1));
        }
        let local = in_coach(&r, 1);
        assert!(local.x.abs() > 1.0, "off the carriage: {local:?}");
        assert!(r.players[&1].deck.is_none() && r.players[&1].grounded && speed(&r, 1) < 0.05, "on the ground, still: {:.2} m/s", speed(&r, 1));
        assert!(r.envelope_trips == [0; 2]);
    }
    #[test]
    fn the_row_tells_the_own_client_where_in_the_carriage_they_are() {
        let (mut r, mut seq) = in_carriage(0.5);
        to_cruise(&mut r, &mut seq);
        let row = r.snapshot()["players"][0]["deck"].clone();
        let local = in_coach(&r, 1);
        assert!(row[0] == json!(1) && (row[3].as_f64().unwrap() as f32 - local.z).abs() < 1e-3, "{row}");
        let over = Vector::new(row[4].as_f64().unwrap() as f32, 0., row[6].as_f64().unwrap() as f32).length();
        assert!(over < 0.05, "standing: {over:.3} m/s over the floor at {:.2} m/s", r.activities.speed);
        // A client that asks for it (the transport hands compact clients the motor whole, not the field) has it after the
        // motor's tick: eight more numbers, the same ones.
        r.players.get_mut(&1).unwrap().commands.active = true;
        go(&mut r, &mut seq, &[(1, Input { deck: true, ..Default::default() })]);
        let row = r.snapshot()["players"][0].clone();
        let motor = row["motor"].as_array().unwrap();
        assert!(motor.len() >= 8 && motor[motor.len() - 8..] == row["deck"].as_array().unwrap()[..], "{}", row["motor"]);
        // On the ground: no such field.
        let ground = room_at(&[[-40.0, 0.24, -48.0]]);
        assert!(ground.snapshot()["players"][0].get("deck").is_none());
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
    fn boarding_from_a_crawl_and_waiting_for_a_clear_exit() {
        let mut r = room_at(&[[-40., 0.24, -48.]]);
        let body = r.players[&1].body;
        let spot = platform(&r);
        r.physics.bodies[body].set_translation(spot, true);
        let mut seq = 0;
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &[(1, Input { crouch: true, crawl: true, ..Default::default() })]);
        }
        assert!(r.players[&1].crouched);
        r.action(1, Action::Board { berth: 0 }).unwrap();
        assert_eq!(r.players[&1].half(), 0.85);
        let (seat, _) = r.activities.rider(&r.map, 0);
        let wall = seat + Vector::from_array(r.map.origin) + Vector::new(-1.4, -1., 0.);
        r.physics.insert_collider(ColliderBuilder::cuboid(0.4, 1., 2.).translation(wall).build(), None);
        r.step();
        assert_eq!(r.action(1, Action::Disembark).unwrap_err(), "aisle_occupied");
        assert_eq!(r.activities.berths[0], 1);
        assert!(!r.physics.bodies[body].is_dynamic());
    }
    #[test]
    fn silent_train_rider_returns_to_ground_without_releasing_anyone_else() {
        let mut r = room_at(&[[-40., 0.24, -48.], [-38., 0.24, -48.], [-36., 0.24, -48.]]);
        for (actor, berth) in [(1, 0), (2, 1)] {
            let spot = platform(&r);
            r.physics.bodies[r.players[&actor].body].set_translation(spot, true);
            r.action(actor, Action::Board { berth }).unwrap();
        }
        r.activities.speed = 4.6;
        let rev = r.revision;
        let warp = r.players[&2].warp;
        assert!(!r.release_silent_rider(0));
        assert!(!r.release_silent_rider(3));
        assert!(r.release_silent_rider(2));
        assert_eq!(r.revision, rev + 1);
        assert_eq!(r.players[&2].warp, warp + 1);
        assert!(r.physics.bodies[r.players[&2].body].is_dynamic());
        assert_eq!(speed(&r, 2), 0.);
        assert_eq!(&r.activities.berths[..2], &[1, 0]);
        assert_eq!(r.activities.speed, 4.6);
        assert!(!r.activities.riding(&2));
        // A delayed transport close must not evict a replacement passenger.
        r.activities.speed = 0.;
        let spot = platform(&r);
        r.physics.bodies[r.players[&3].body].set_translation(spot, true);
        r.action(3, Action::Board { berth: 1 }).unwrap();
        assert!(!r.release_silent_rider(2));
        r.leave(2).unwrap();
        assert_eq!(&r.activities.berths[..2], &[1, 3]);
    }
    #[test]
    fn getting_off_a_full_carriage_lands_each_rider_on_the_path() {
        let mut r = room_at(&[[-40., 0.24, -48.], [-38., 0.24, -48.], [-36., 0.24, -48.], [-34., 0.24, -48.]]);
        let origin = Vector::from_array(r.map.origin);
        // The platform, the walk by the rails, the tight inside bend, the elevated road and a trailing quest carriage.
        for (progress, coach) in [(0., 0), (Track::new(&r.map).south, 0), (34.3, 0), (119., 0), (202., 4)] {
            r.activities.progress = progress;
            r.kinematic_targets(true);
            r.step();
            let s = Activities::car_at(progress, coach);
            let t = Track::new(&r.map);
            let (center, turn) = t.coach(s);
            let car = origin + center;
            for actor in 1..=4 {
                let berth = coach * 4 + actor as usize - 1;
                r.physics.bodies[r.players[&actor].body].set_translation(car + turn * Vector::new(-1.8, 0.9, 0.), true);
                r.action(actor, Action::Board { berth }).unwrap();
            }
            r.step();
            // Requests can all arrive in one tick, before the next physics update.
            for actor in 1..=4 {
                r.action(actor, Action::Disembark).unwrap();
                let local = turn.inverse() * (at(&r, actor) - car);
                assert!((-2.5..-1.25).contains(&local.x) && (0.6..1.2).contains(&local.y),
                    "stop {progress}, actor {actor} left at {local:?}");
                for other in 1..actor {
                    assert!(at(&r, actor).distance(at(&r, other)) > 0.6);
                }
            }
        }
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
            // Braked on the way, beside the walk south of the yard.
            if r.activities.progress > 20. {
                r.activities.direction = 0;
            }
            if r.activities.speed == 0. && r.activities.progress > 1. {
                break;
            }
        }
        assert!(fastest > 4. && r.activities.speed == 0., "the express went and was braked: {fastest:.2}");
        // Off beside the line: on its floor and still (measured: 3 mm over it, 0.8 m/s at most while it settles).
        r.action(1, Action::Disembark).unwrap();
        let mut fastest = 0f32;
        for _ in 0..crate::ticks(1.5) {
            go(&mut r, &mut seq, &still(2));
            fastest = fastest.max(speed(&r, 1));
        }
        let feet = feet_over_ground(&r, 1);
        assert!(!r.boarding(), "on the path, clear of both benches");
        assert!(r.physics.bodies[b1].is_dynamic() && (-0.01..0.02).contains(&feet) && fastest < 1.5 && speed(&r, 1) < 0.05, "off on the platform: feet {feet:.3}, {fastest:.2} m/s");
        assert!(r.envelope_trips == [0; 2] && (r.physics.bodies[b1].mass() - BODY_MASS).abs() < 1e-3);
    }
    /// Two riders in the first carriage's aisle (`a` and `b` along it, `bx` across for the second), the express at rest
    /// or at its cruise; each tick both are asked `keys(t)` (along the carriage: +1 its way, 0 nothing; sprint; jump).
    fn two_riders(a: f32, b: f32, bx: f32, cruise: bool) -> (Room, u32) {
        let mut r = room_at(&[[-40.0, 0.24, -48.0], [-38.0, 0.24, -48.0]]);
        let rb = &r.physics.bodies[r.coach_body];
        let (t, q) = (rb.translation(), *rb.rotation());
        for (who, z, x) in [(1, a, 0.), (2, b, bx)] {
            let body = r.players[&who].body;
            r.physics.bodies[body].set_translation(t + q * Vector::new(x, 1.09 + 0.86, z), true);
        }
        let mut seq = 0;
        for _ in 0..crate::ticks(1.) {
            go(&mut r, &mut seq, &still(2));
        }
        if cruise {
            r.activities.direction = -2;
            for _ in 0..crate::ticks(6.) {
                go(&mut r, &mut seq, &still(2));
                if r.activities.speed > 4.5 {
                    break;
                }
            }
        }
        (r, seq)
    }
    fn coach_of(r: &Room, a: i32) -> Vector {
        let rb = &r.physics.bodies[r.coach_body];
        rb.rotation().inverse() * (at(r, a) - rb.translation())
    }
    fn coach_pace(r: &Room, a: i32) -> Vector {
        let rb = &r.physics.bodies[r.coach_body];
        let v = r.physics.bodies[r.players[&a].body].linvel() - rb.linvel() - rb.angvel().cross(at(r, a) - rb.translation());
        rb.rotation().inverse() * v
    }
    #[test]
    #[ignore]
    fn measure_two_riders_bumping_in_the_carriage() {
        // RED_BUMP=<scenario> prints a per-tick trace (coach frame: x across, z along; cm and cm/s).
        type Keys = fn(u64) -> ((f32, f32, bool, bool), (f32, f32, bool, bool));
        let cases: [(&str, f32, f32, f32, Keys); 8] = [
            ("walk-into-standing", -1.2, 0.4, 0., |_| ((0., 1., false, false), (0., 0., false, false))),
            ("sprint-into-standing", -1.8, 0.4, 0., |_| ((0., 1., true, false), (0., 0., false, false))),
            ("walk-toward", -1.2, 0.6, 0., |_| ((0., 1., false, false), (0., -1., false, false))),
            ("same-way-sprint-behind-walk", -1.8, -0.6, 0., |_| ((0., 1., true, false), (0., 1., false, false))),
            ("squeeze-past", -1.2, 0.6, 0.22, |_| ((0., 1., false, false), (0., -1., false, false))),
            ("brush-standing-offset", -1.2, 0.4, 0.25, |_| ((0., 1., false, false), (0., 0., false, false))),
            ("jump-onto-standing", -1.4, 0.4, 0., |t| ((0., 1., false, t == 20), (0., 0., false, false))),
            ("walk-across-into-standing", -0.6, 0.4, 0., |_| ((0.3, 1., false, false), (0., 0., false, false))),
        ];
        let trace = std::env::var("RED_BUMP").unwrap_or_default();
        for cruise in [false, true] {
            for (name, a, b, bx, keys) in cases.iter() {
                let (mut r, mut seq) = two_riders(*a, *b, *bx, cruise);
                let (a0, b0) = (coach_of(&r, 1), coach_of(&r, 2));
                let (mut closest, mut b_moved, mut a_stopped_at) = (9f32, 0f32, -1i64);
                for t in 0..crate::ticks(1.4) {
                    let rb = &r.physics.bodies[r.coach_body];
                    let q = *rb.rotation();
                    let input = |k: (f32, f32, bool, bool)| {
                        let d = q * Vector::new(k.0, 0., k.1);
                        let n = (d.x * d.x + d.z * d.z).sqrt().max(1.);
                        Input { direction: [d.x / n, d.z / n], sprint: k.2, jump: k.3, ..Default::default() }
                    };
                    let (ka, kb) = keys(t);
                    go(&mut r, &mut seq, &[(1, input(ka)), (2, input(kb))]);
                    let (pa, pb) = (coach_of(&r, 1), coach_of(&r, 2));
                    let gap = Vector::new(pb.x - pa.x, 0., pb.z - pa.z).length();
                    closest = closest.min(gap);
                    b_moved = b_moved.max(Vector::new(pb.x - b0.x, 0., pb.z - b0.z).length());
                    if a_stopped_at < 0 && t > 5 && coach_pace(&r, 1).z.abs() < 0.3 {
                        a_stopped_at = t as i64;
                    }
                    if trace.split(',').any(|s| s == *name) {
                        let (va, vb) = (coach_pace(&r, 1), coach_pace(&r, 2));
                        println!("BUMP {name} c{} t{t} A {:.1},{:.1},{:.1} v{:.0},{:.0},{:.0} B {:.1},{:.1},{:.1} v{:.0},{:.0},{:.0} gap {:.1}", cruise as u8,
                            pa.x * 100., pa.y * 100., pa.z * 100., va.x * 100., va.y * 100., va.z * 100., pb.x * 100., pb.y * 100., pb.z * 100., vb.x * 100., vb.y * 100., vb.z * 100., gap * 100.);
                    }
                }
                let (pa, pb) = (coach_of(&r, 1), coach_of(&r, 2));
                println!("MEASURE bump {name} cruise={cruise}: A ends {:.1} cm above B", (pa.y - pb.y) * 100.);
                println!("MEASURE bump {name} cruise={cruise}: closest {:.1} cm, B moved {:.1} cm (end {:+.1},{:+.1}), A went {:+.1},{:+.1} cm, A slowed <0.3 at tick {a_stopped_at}, trips {:?}",
                    closest * 100., b_moved * 100., (pb.x - b0.x) * 100., (pb.z - b0.z) * 100., (pa.x - a0.x) * 100., (pa.z - a0.z) * 100., r.envelope_trips);
            }
        }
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
                    let platform = track.coach(Activities::car_at(r.activities.progress, 0)).0 + Vector::new(-2.5, 1.3, 0.);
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
        assert!(coach.distance(track.coach(Activities::car_at(lived.activities.progress, 0)).0) < 1e-3, "the express is where it was left: {coach:?}");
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
#[cfg(test)]
mod foot_stride_edges {
    //! (2.30.4) A body coming down on the thin edge of a chair back is pushed out of it by the solver, which gives it
    //! no velocity for it: on x86_64 one such push was 13 cm in a step (6.4 m/s, anticheat's flood test). Whatever
    //! the platform, a body that touched only the still world goes no faster than its legs or its own velocity, and
    //! the push is spread over the next steps until it is out.
    use super::*;
    use crate::physics::{QueryFilter, SharedShape};
    use serde_json::{json, Value};
    use std::sync::Arc;

    /// «Third chair back 46», the board the flood test came down on: 0.48 x 0.42 x 0.105 m, turned 61°.
    struct Back { centre: Vector, top: f32, along: Vector, across: Vector }
    fn room() -> (Room, Back) {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!([3.0, 0.55, -6.84]);
        let map = Map::read(&serde_json::to_vec(&map).unwrap()).unwrap();
        let back = map.colliders.iter().find(|c| c.name == "Third chair back 46").expect("chair back 46").clone();
        let centre = map.point(back.center);
        let (sin, cos) = back.yaw.to_radians().sin_cos();
        let mut r = Room::new("edges".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "p".into()).unwrap();
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
        (r, Back { centre, top: centre.y + back.size[1] / 2., along: Vector::new(cos, 0., -sin), across: Vector::new(sin, 0., cos) })
    }
    impl Back {
        /// The body `a` along the board and `c` across it from its middle, its soles `sink` under the top, coming down
        /// slowly: its fastest step over the ground in this many.
        fn drop(&self, r: &mut Room, a: f32, c: f32, sink: f32, going: Vector, steps: u64) -> f32 {
            let body = r.players[&1].body;
            let start = self.centre + self.along * a + self.across * c;
            let mut last = Vector::new(start.x, self.top + r.players[&1].half() - sink, start.z);
            r.physics.bodies[body].set_translation(last, true);
            r.physics.bodies[body].set_linvel(going, true);
            let mut worst = 0f32;
            for _ in 0..steps {
                r.step();
                let now = r.physics.bodies[body].translation();
                worst = worst.max(Vector::new(now.x - last.x, 0., now.z - last.z).length() * TICK_HZ as f32);
                last = now;
            }
            worst
        }
    }

    #[test]
    fn a_chair_back_edge_never_throws_a_body_faster_than_its_legs() {
        let (mut r, back) = room();
        let (mut worst, mut drops, mut pushed) = (0f32, 0, 0);
        // Down on the top of the board, and down past either end of it with the end in the capsule's rounded foot (where
        // the flood test's body was: 0.44 m out along the board from its middle, its soles 15 cm under the top).
        let mut starts = vec![];
        for a in [-0.15f32, 0., 0.15] {
            for c in [-0.3f32, -0.14, 0.06, 0.22] {
                starts.push((a, c, 0.04));
            }
        }
        for a in [-0.48f32, -0.44, -0.4, 0.4, 0.44, 0.48] {
            for c in [-0.1f32, 0., 0.1] {
                for sink in [0.1f32, 0.15, 0.2] {
                    starts.push((a, c, sink));
                }
            }
        }
        for (a, c, sink) in starts {
            let clamps = r.foot_clamps;
            worst = worst.max(back.drop(&mut r, a, c, sink, Vector::new(0.03, -0.9, 0.25), crate::ticks(1.)));
            drops += 1;
            pushed += usize::from(r.foot_clamps > clamps);
            // Out of the board by then: standing on it, beside it or on the floor, not inside it.
            let inside = r.physics.intersect_shape(
                crate::physics::Pose::from_translation(r.physics.bodies[r.players[&1].body].translation()),
                &SharedShape::ball(0.05),
                QueryFilter::default().exclude_collider(r.players[&1].collider).exclude_sensors(),
            ).count();
            assert_eq!(inside, 0, "the body's middle ended inside something ({a}, {c}, {sink})");
        }
        println!("MEASURE chair-back edge: {drops} drops, {pushed} pushed out over several steps, fastest step {worst:.2} m/s");
        assert!(worst <= FOOT_SPEED * 1.001, "a step at {worst:.2} m/s (limit {FOOT_SPEED:.2})");
        assert_eq!(r.envelope_trips, [0; 2]);
    }
    /// (2.34.91) The drops above meet the push on x86_64 only; these do on arm64 too. With the table's bottles in reach and
    /// another guest beside, standing or running past: none of them touches the body, so none lets it go faster.
    #[test]
    fn a_push_out_of_the_board_keeps_the_legs_pace_whatever_is_near() {
        let (mut r, back) = room();
        let near = r.physics.intersect_shape(crate::physics::Pose::from_translation(back.centre), &SharedShape::ball(1.25), QueryFilter::default().exclude_collider(r.players[&1].collider));
        assert!(near.into_iter().any(|(_, c)| c.parent().is_some_and(|b| r.physics.bodies[b].is_dynamic())), "a table with something on it");
        r.join(2, "q".into()).unwrap();
        for pace in [0f32, 5.] {
            let (mut worst, mut drops, mut pushed) = (0f32, 0, 0);
            for a in -8..=8 {
                for c in -6..=6 {
                    for sink in [0.04f32, 0.1, 0.16, 0.2, 0.22, 0.24] {
                        let other = r.players[&2].body;
                        let beside = back.centre + back.across * 0.95 - back.along * (pace * 0.06);
                        r.physics.bodies[other].set_translation(Vector::new(beside.x, back.top + 0.85, beside.z), true);
                        r.physics.bodies[other].set_linvel(back.along * pace, true);
                        let clamps = r.foot_clamps;
                        worst = worst.max(back.drop(&mut r, a as f32 * 0.06, c as f32 * 0.04, sink, Vector::new(0.03, -0.9, 0.25), 6));
                        drops += 1;
                        pushed += usize::from(r.foot_clamps > clamps);
                    }
                }
            }
            println!("MEASURE chair-back edge, a guest beside at {pace} m/s: {drops} drops, {pushed} pushed out over several steps, fastest step {worst:.2} m/s");
            assert!(worst <= FOOT_SPEED * 1.001, "a step at {worst:.2} m/s (limit {FOOT_SPEED:.2}), a guest beside at {pace} m/s");
            assert!(pushed >= 20, "only {pushed} of {drops} drops were pushed: the table no longer tests anything");
        }
        assert_eq!(r.envelope_trips, [0; 2]);
    }
    /// (After 2.34.91) Every chair of the hall, at its ends and over its top, falling and steering as a jumper does: some of
    /// these pushes are past the envelope's own 10 m/s, and were let through at that.
    fn every_chair(starts: usize) -> (usize, usize, f32, Vec<String>, Room) {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let backs: Vec<_> = map.colliders.iter().filter(|c| c.name.contains("hair back") && !c.name.contains("Grounds")).cloned().collect();
        assert_eq!(backs.len(), 36 + 9, "the hall's, and those of the bar");
        let mut r = Room::new("chairs".into(), map.clone(), 1).unwrap();
        r.open = true;
        r.join(1, "p".into()).unwrap();
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
        let floor = r.map.origin[1];
        let mut seed = 0x9e3779b97f4a7c15u64;
        let mut draw = |a: f32, b: f32| {
            seed ^= seed << 13;
            seed ^= seed >> 7;
            seed ^= seed << 17;
            a + (b - a) * ((seed >> 40) as f32 / (1u64 << 24) as f32)
        };
        let flat = |v: Vector| Vector::new(v.x, 0., v.z).length();
        let (mut seq, mut over, mut thrown, mut worst, mut said) = (0, 0, 0, 0f32, vec![]);
        for i in 0..starts {
            let b = &backs[i % backs.len()];
            let (sin, cos) = b.yaw.to_radians().sin_cos();
            let end = if i % 2 == 0 { 1. } else { -1. };
            let c = map.point(b.center) + Vector::new(cos, 0., -sin) * (end * draw(0., 0.5)) + Vector::new(sin, 0., cos) * draw(-0.28, 0.28);
            let body = r.players[&1].body;
            let start = Vector::new(c.x, floor + draw(0.30, 0.92) + 0.85, c.z);
            let (way, pace) = (draw(0., std::f32::consts::TAU), draw(0., 5.));
            r.physics.bodies[body].set_translation(start, true);
            r.physics.bodies[body].set_linvel(Vector::new(way.cos() * pace, draw(-5., -0.5), way.sin() * pace), true);
            for _ in 0..3 {
                seq += 1;
                r.input(1, Input { seq, direction: [way.cos(), way.sin()], ..Default::default() }).unwrap();
                let (before, had) = (r.physics.bodies[body].translation(), flat(r.physics.bodies[body].linvel()));
                r.step();
                let went = flat(r.physics.bodies[body].translation() - before) * TICK_HZ as f32;
                let own = had.max(flat(r.physics.bodies[body].linvel()));
                if went > FOOT_SPEED * 1.001 {
                    over += 1;
                    said.push(format!("{} feet {:.2} up: {went:.2} m/s, its own pace {had:.2} before, {own:.2} at most", b.name, before.y - floor - 0.85));
                }
                if went > FOOT_SPEED.max(own) * 1.001 {
                    thrown += 1;
                    worst = worst.max(went);
                }
            }
        }
        (over, thrown, worst, said, r)
    }
    /// Two landings of the 80 000 below that the solver sent off at 8 and at 11 m/s from 2.4 and 1.8, with nothing near that
    /// moves; and a little round them, as another platform's last bits are others.
    #[test]
    fn a_still_chair_gives_back_no_more_speed_than_it_was_brought() {
        let (mut r, _) = room();
        let (origin, body) = (Vector::from_array(r.map.origin), r.players[&1].body);
        let flat = |v: Vector| Vector::new(v.x, 0., v.z).length();
        let (mut seq, mut went, mut left) = (0, 0f32, 0f32);
        for (at, v, way) in [
            (Vector::new(2.798263, 1.5845021, 2.679222), Vector::new(-1.4013827, -4.0935106, 3.702116), 1.9326631f32),
            (Vector::new(2.7976034, 1.4954194, -4.105957), Vector::new(1.7610528, -2.9129004, -0.17638375), 6.18336),
        ] {
            for n in 0..343 {
                let off = Vector::new((n % 7) as f32 - 3., (n / 7 % 7) as f32 - 3., (n / 49) as f32 - 3.) * 0.0005;
                r.physics.bodies[body].set_translation(origin + at + off, true);
                r.physics.bodies[body].set_linvel(v, true);
                for _ in 0..3 {
                    seq += 1;
                    r.input(1, Input { seq, direction: [way.cos(), way.sin()], ..Default::default() }).unwrap();
                    let before = r.physics.bodies[body].translation();
                    r.step();
                    went = went.max(flat(r.physics.bodies[body].translation() - before) * TICK_HZ as f32);
                    left = left.max(flat(r.physics.bodies[body].linvel()));
                }
            }
        }
        println!("MEASURE two landings, 686 starts: fastest step {went:.2} m/s, fastest pace after {left:.2} m/s");
        // (What it came down with, 5.6 m/s all told, may turn into a run.)
        assert!(went <= 5.9 && left <= 5.9, "went at {went:.2} m/s, left with {left:.2}");
        assert_eq!(r.envelope_trips, [0; 2]);
    }
    #[test]
    fn no_chair_throws_a_jumper() {
        let (over, _, _, said, r) = every_chair(12_000);
        assert!(over == 0, "{over} steps faster than the legs: {:?}", &said[..said.len().min(6)]);
        assert!(r.foot_clamps > 300, "only {} pushes: the drops no longer test anything", r.foot_clamps);
        assert_eq!(r.envelope_trips, [0; 2]);
    }
    #[test]
    #[ignore = "a measurement: run with --ignored --nocapture"]
    fn measure_every_chair() {
        let (over, thrown, worst, said, r) = every_chair(80_000);
        println!("MEASURE 240000 steps at 36 chairs: {over} over {FOOT_SPEED}, {thrown} of them not the body's own pace (up to {worst:.2} m/s), {} pushes held, envelope {:?}", r.foot_clamps, r.envelope_trips);
        for s in said.iter().take(20) { println!("MEASURE over: {s}"); }
    }
}
