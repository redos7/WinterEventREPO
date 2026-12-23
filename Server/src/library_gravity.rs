// A walker's local X is always the library's X. Local Z is tangent to
// the floor. Both bends are concave, so the player's centre, their feet
// and the legacy crouch position lie along the same inward normal.
#[derive(Clone, Copy)]
struct WalkFrame {
    rotation: Rotation,
    // Height in an unrolled section of the walk. The movement envelope
    // measures the rise of a jump, even if the floor is a wall or a ceiling.
    level: f32,
    study: bool,
    clock: bool,
    bend_floor: Option<f32>,
}

fn in_hour_wheel(q: Vector) -> bool {
    (q.x - 4.5).abs() <= 5.6 && (-28. ..=-16.).contains(&q.y) && q.z >= 16.5
}

impl WalkFrame {
    fn upright(at: Vector) -> Self {
        Self {
            rotation: Rotation::IDENTITY,
            level: at.y,
            study: false,
            clock: false,
            bend_floor: None,
        }
    }

    fn up(self) -> Vector {
        self.rotation * Vector::Y
    }

    fn local(self, world: Vector) -> Vector {
        self.rotation.inverse() * world
    }

    // PhysX also applies the world's downward acceleration. Cancel it
    // for this body only and put the same force along its local down.
    fn gravity_impulse(self, gravity: f32) -> Vector {
        (Vector::Y - self.up()) * (gravity * BODY_MASS * crate::physics::STEP)
    }

    fn library(at: Vector, well: Vector) -> Self {
        use std::f32::consts::{FRAC_PI_2, PI};
        let q = at - well;
        let mut frame = Self::upright(at);
        frame.clock = (q.x - 4.5).abs() <= 2.55
            && (-27.35..=-22.8).contains(&q.y)
            && (6.0..=16.8).contains(&q.z);
        if in_hour_wheel(q) && q.z >= 34. {
            let below = -22. - q.y;
            let offset = if q.z > 93. {
                93. - q.z
            } else if q.z < 40. && (q.x - 4.5).abs() > 2. {
                40. - q.z
            } else {
                0.
            };
            // The slow strips are the deck's: not the passage beside it.
            frame.clock = (q.z < 47. || (q.x - 4.5).abs() < 1.75) && if below >= 0. { (56. ..=70.).contains(&q.z) } else { (75. ..=89.).contains(&q.z) };
            if offset != 0. {
                frame.rotation = Rotation::from_rotation_x(offset.atan2(below));
                frame.bend_floor = Some(well.y - 27.);
            } else if below < 0. {
                frame.rotation = Rotation::from_rotation_x(PI);
            }
            frame.level = well.y - 22. - offset.hypot(below);
            return frame;
        }
        frame.study = (11.4..=16.9).contains(&q.x) && (-13. ..=-6.).contains(&q.y) && q.z <= -2.;
        if frame.study && q.z < -6.9 {
            let south = -6.9 - q.z;
            let below = (-9.66 - q.y).max(0.);
            frame.rotation = Rotation::from_rotation_x(south.atan2(below).min(FRAC_PI_2));
            frame.level = well.y - 9.66 - south.hypot(below);
            if below > 0. {
                frame.bend_floor = Some(well.y - 12.);
            }
        } else if (-46. ..=-36.).contains(&q.y) && (q.x.abs() > 7.7 || q.z.abs() > 7.9) {
            let below = -41.187 - q.y;
            if q.z < -14.8 && q.x.abs() < 1.45 {
                let south = -14.8 - q.z;
                frame.rotation = Rotation::from_rotation_x(south.atan2(below));
                frame.level = well.y - 41.187 - south.hypot(below);
                frame.bend_floor = Some(well.y - 45.);
            } else if below < 0. {
                frame.rotation = Rotation::from_rotation_x(PI);
                frame.level = well.y - 41.187 + below;
            }
        }
        frame
    }
}

fn well_origin(door: Vector) -> Vector {
    door + Vector::new(0., -6.48, ABYSS_AXIS_Z)
}

impl Player {
    fn walk_frame(&self, door: Option<Vector>, at: Vector) -> WalkFrame {
        match door {
            _ if self.aloft(door, at) => WalkFrame::upright(at),
            Some(door) if self.in_doorway() && under_ice(door, at) => WalkFrame::water(at),
            Some(door) if self.in_doorway() && !behind_glass(door, at) => WalkFrame::library(at, well_origin(door)),
            _ => WalkFrame::upright(at),
        }
    }
}

#[cfg(test)]
mod gravity_tests {
    use super::*;
    use std::f32::consts::{FRAC_PI_2, FRAC_PI_4};

    fn arrive(q: Vector) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut room = Room::new("gravity".into(), map, 1).unwrap();
        room.open = true;
        room.join(1, "reader".into()).unwrap();
        let at = well_origin(room.library_door.unwrap()) + q;
        let p = room.players.get_mut(&1).unwrap();
        p.set_doorway(&mut room.physics, true);
        room.physics.bodies[p.body].set_translation(at, true);
        for _ in 0..12 {
            room.step();
        }
        room
    }

    fn tick(room: &mut Room, input: Input) {
        room.input(
            1,
            Input {
                seq: room.tick as u32 + 1,
                ..input
            },
        )
        .unwrap();
        room.step();
        assert!(room.players[&1].in_doorway());
        assert_eq!(room.players[&1].warp, 0);
        assert_eq!(room.envelope_trips, [0, 0]);
    }

    fn at(room: &Room) -> Vector {
        room.physics.bodies[room.players[&1].body].translation() - well_origin(room.library_door.unwrap())
    }

    fn up(room: &Room) -> Vector {
        room.physics.bodies[room.players[&1].body].rotation() * Vector::Y
    }

    #[test]
    fn hour_wheel_runs_both_returns_without_a_warp() {
        fn walk(room: &mut Room, direction: [f32; 2], done: impl Fn(Vector) -> bool) {
            for _ in 0..crate::ticks(55.) {
                let prev = at(room);
                if done(prev) { return; }
                tick(room, Input { direction, ..Default::default() });
                assert!(at(room).distance(prev) < 0.18, "jump from {prev:?} to {:?}", at(room));
            }
            panic!("blocked at {:?}, up {:?}", at(room), up(room));
        }
        let mut room = arrive(Vector::new(4.5, -26.15, 14.));
        let forward = [0., 1.];
        for side in [-1., 1.] {
            walk(&mut room, forward, |q| q.z > 96. && q.y >= -22.);
            assert!(up(&room).z < -0.98);
            walk(&mut room, forward, |q| q.z <= 44.);
            assert!(up(&room).y < -0.99);
            walk(&mut room, [side, 0.], |q| side * (q.x - 4.5) > 3.65);
            walk(&mut room, forward, |q| q.z < 37. && q.y <= -22.);
            assert!(up(&room).z > 0.98);
            walk(&mut room, forward, |q| q.z >= 43.);
            assert!(up(&room).y > 0.99);
            walk(&mut room, [-side, 0.], |q| side * (q.x - 4.5) < 0.15);
        }
        walk(&mut room, [0., -1.], |q| q.z <= 13.);
        assert!(room.players[&1].grounded);
    }

    #[test]
    fn jumps_crossing_a_slow_strip_land_on_the_same_run() {
        for (y, z, side) in [(-26.15, 55.94, 1.), (-17.85, 89.06, -1.)] {
            let mut room = arrive(Vector::new(4.5, y, z));
            let mut height = 0f32;
            for i in 0..crate::ticks(2.5) {
                tick(&mut room, Input { jump: i == 0, direction: [0., 1.], ..Default::default() });
                height = height.max((at(&room).y - y)*side);
            }
            assert!((1.3..1.9).contains(&height), "height {height}");
            assert!(room.players[&1].grounded && (at(&room).y-y).abs()<0.02);
            assert!((at(&room).z-z)*side>4.);
        }
    }

    #[test]
    fn clock_gallery_stretches_a_jump_without_raising_the_ceiling() {
        for (z, clock) in [(14.1, true), (5.2, false), (63., true), (80., false)] {
            let mut room = arrive(Vector::new(4.5, -26.15, z));
            assert!(room.players[&1].grounded);
            let start = at(&room).y;
            let mut peak = start;
            let mut flight = 0;
            for i in 0..crate::ticks(2.1) {
                tick(&mut room, Input { jump: i == 0, ..Default::default() });
                peak = peak.max(at(&room).y);
                if room.players[&1].grounded { break; }
                flight += 1;
            }
            let height = peak - start;
            assert!((1.3..1.8).contains(&height), "{z}: {height}m");
            assert_eq!(flight > crate::ticks(1.4), clock, "{z}: {flight} ticks");
            // The foot probe finds the floor slightly before contact.
            for _ in 0..12 { tick(&mut room, Input::default()); }
            assert!(room.players[&1].grounded && (at(&room).y - start).abs() < 0.03,
                "z={z} start={start} end={:?}", at(&room));
        }
    }

    #[test]
    fn the_same_input_walks_towards_the_fir_above_and_away_from_it_below() {
        let mut room = arrive(Vector::new(0., -38.224, -13.65));
        room.join(2, "below".into()).unwrap();
        let origin = well_origin(room.library_door.unwrap());
        let other = room.players.get_mut(&2).unwrap();
        let body = other.body;
        other.set_doorway(&mut room.physics, true);
        room.physics.bodies[body].set_translation(origin + Vector::new(0., -44.15, -11.6), true);
        for _ in 0..crate::ticks(1.) {
            let input = Input {
                seq: room.tick as u32 + 1,
                yaw: 180.,
                direction: [0., -1.],
                ..Default::default()
            };
            room.input(2, input.clone()).unwrap();
            tick(&mut room, input);
        }
        let top = at(&room);
        let bottom = room.physics.bodies[body].translation() - origin;
        assert!((top.z + 12.55).abs() < 0.03, "missed the tree at {top:?}");
        assert!(
            bottom.z < -13. && (bottom.y + 44.15).abs() < 0.01,
            "unexpected contact below at {bottom:?}"
        );
        assert!(up(&room).y < -0.99 && (room.physics.bodies[body].rotation() * Vector::Y).y > 0.99);
        assert!(room.players.values().all(|p| p.grounded && p.warp == 0));
    }

    #[test]
    fn a_wall_blocks_strafing_and_both_crouches_keep_the_wire_feet() {
        let mut room = arrive(Vector::new(15.22, -7.51, -8.39));
        for _ in 0..crate::ticks(0.9) {
            tick(
                &mut room,
                Input {
                    direction: [-1., 0.],
                    ..Default::default()
                },
            );
        }
        assert!(
            (at(&room).x - 14.3).abs() < 0.025,
            "went through the chair at {:?}",
            at(&room)
        );
        // Move away from the chair so it is clear of the stand-up probe.
        for _ in 0..crate::ticks(0.27) {
            tick(
                &mut room,
                Input {
                    direction: [1., 0.],
                    ..Default::default()
                },
            );
        }
        let origin = well_origin(room.library_door.unwrap());
        for crawl in [false, true] {
            for crouch in [true, false] {
                for _ in 0..crate::ticks(0.6) {
                    tick(
                        &mut room,
                        Input {
                            crouch,
                            crawl,
                            ..Default::default()
                        },
                    );
                }
                assert_eq!(room.players[&1].crouched, crouch);
                let s = room.snapshot();
                let centre =
                    Vector::from_array(serde_json::from_value(s["players"][0]["position"].clone()).unwrap()) - origin;
                let sole = centre - up(&room) * if crouch { 0.5 } else { 0.85 };
                assert!((sole.z + 9.24).abs() < 0.01, "wire centre {centre:?}");
                assert!(room.players[&1].grounded);
            }
        }
    }

    #[test]
    fn tumbling_getting_up_and_returning_home_reset_the_local_up_axis() {
        let mut room = arrive(Vector::new(0., -38.224, -13.55));
        tick(
            &mut room,
            Input {
                tumble: true,
                ..Default::default()
            },
        );
        assert!(room.players[&1].tumble.is_some());
        for _ in 0..crate::ticks(1.2) {
            tick(&mut room, Input::default());
            assert!(at(&room).y > -37.9, "fell off the ceiling at {:?}", at(&room));
        }
        tick(
            &mut room,
            Input {
                jump: true,
                ..Default::default()
            },
        );
        for _ in 0..crate::ticks(0.5) {
            tick(&mut room, Input::default());
        }
        assert!(room.players[&1].tumble.is_none() && room.players[&1].grounded);
        assert!(up(&room).y < -0.99 && (at(&room).y + 38.224).abs() < 0.01);
        let home = room.library_door.unwrap() + Vector::new(0., 0.85, -2.1);
        room.set_down(1, home.to_array());
        assert_eq!(up(&room), Vector::Y);
        for _ in 0..crate::ticks(0.5) {
            room.step();
        }
        let p = &room.players[&1];
        assert!(p.grounded && !p.in_doorway() && p.warp == 1);
        assert!(room.physics.bodies[p.body].translation().distance(home) < 0.02);
    }

    #[test]
    fn sprint_and_crawl_round_both_bends() {
        for study in [true, false] {
            let (start, axis, radius) = if study {
                (Vector::new(14.1, -11.15, -5.35), Vector::new(14.1, -9.66, -6.9), 2.34)
            } else {
                (Vector::new(0., -44.15, -13.1), Vector::new(0., -41.187, -14.8), 3.813)
            };
            let mut room = arrive(start);
            for sign in [-1., 1.] {
                let crawl = sign > 0.;
                let mut max_err = 0f32;
                let mut max_v = 0f32;
                let mut min_v = 10f32;
                let mut reached = false;
                for _ in 0..crate::ticks(20.) {
                    let old = at(&room);
                    tick(
                        &mut room,
                        Input {
                            direction: [0., sign],
                            sprint: !crawl,
                            crouch: crawl,
                            crawl,
                            ..Default::default()
                        },
                    );
                    let q = at(&room);
                    let p = &room.players[&1];
                    let rb = &room.physics.bodies[p.body];
                    assert!(p.grounded && p.launch, "lost footing at {q:?}");
                    let sole = q - up(&room) * p.half();
                    let v = rb.rotation().inverse() * rb.linvel();
                    if sole.z < axis.z && !(study && sole.y > axis.y) {
                        max_err = max_err.max(((sole - axis).length() - radius).abs());
                        max_v = max_v.max(v.y.abs());
                        min_v = min_v.min(v.z * sign);
                        assert!(q.distance(old) < 0.13, "step {old:?} to {q:?}");
                    }
                    reached = if crawl {
                        q.z > axis.z + 0.6 && up(&room).y > 0.99
                    } else if study {
                        q.y > axis.y + 0.85
                    } else {
                        q.z > axis.z + 0.55 && up(&room).y < -0.99
                    };
                    if reached {
                        break;
                    }
                }
                assert!(reached, "blocked on the bend at {:?}", at(&room));
                assert!(
                    max_err < 0.005 && max_v < 0.002,
                    "sole error {max_err}, radial speed {max_v}"
                );
                assert!(min_v > if crawl { 0.85 } else { 3.9 }, "snagged at {min_v} m/s");
                assert_eq!(room.players[&1].crouched, crawl);
            }
        }
    }

    #[test]
    fn jumps_land_along_local_gravity_on_bends_wall_and_ceiling() {
        for (centre, orientation, apex) in [
            (
                Vector::new(14.1, -9.66, -6.9) - Rotation::from_rotation_x(FRAC_PI_4) * Vector::Y * 1.49,
                Rotation::from_rotation_x(FRAC_PI_4) * Vector::Y,
                0.6,
            ),
            (Vector::new(14.5, -8.4, -8.39), Vector::Z, 0.6),
            (
                Vector::new(0., -41.187, -17.763),
                Rotation::from_rotation_x(FRAC_PI_2) * Vector::Y,
                1.47,
            ),
            (Vector::new(0., -38.224, -13.4), Vector::NEG_Y, 1.47),
            (Vector::new(4.5, -22., 97.15), Vector::NEG_Z, 1.47),
            (Vector::new(0.7, -22., 35.85), Vector::Z, 1.47),
            (Vector::new(4.5, -17.85, 82.), Vector::NEG_Y, 1.53),
        ] {
            let mut room = arrive(centre);
            let start = at(&room);
            assert!(up(&room).distance(orientation) < 0.01);
            let mut high = 0f32;
            for i in 0..crate::ticks(2.1) {
                tick(
                    &mut room,
                    Input {
                        jump: i == 0,
                        ..Default::default()
                    },
                );
                let height = (at(&room) - start).dot(orientation);
                high = high.max(height);
                if i == 0 {
                    assert!(!room.players[&1].grounded);
                    assert!(height > 0.06);
                }
            }
            assert!((high - apex).abs() < 0.09);
            assert!(room.players[&1].grounded && at(&room).distance(start) < 0.095);
        }
    }
}
