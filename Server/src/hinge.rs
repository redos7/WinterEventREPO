// Hinged props (2.25, the places off the paths: the lodge's door, lanterns hung from a beam, a wagon's hatch).
//
// A prop with a `hinge` in data/props.json (export_map.py moves it into the map's `hinges`, by the prop's index) is an ordinary dynamic body of the solver (players shove it, thrown things
// and snowballs knock it, holders pull it with the stock grabber's spring) that turns about one fixed axis. The engine
// has no joints in the words the world speaks, so the joint is kept the way a joint's solver keeps it: after each step
// the body's motion is reduced to the turn about the axis that has the same angular momentum about that axis (what a
// frictionless pin's impulse leaves of it), the turn is limited to the authored range (with a bounce off the stop), and
// pose and velocities are set back on the circle round the pin. Gravity is the world's own, applied here as the torque
// about the pin (the body itself has none, so a door at rest is at rest and sleeps like any other prop): a door on an
// upright pin is not turned by it at all, a lantern or a bell on a level pin swings as a pendulum.
//
// Hinged props are never tidied away: they cannot leave their pins.


#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Hinge {
    /// Which prop of the map's `props` turns on this pin.
    pub prop: usize,
    /// A point of the pin, map-local like the prop's position.
    pub anchor: [f32; 3],
    /// Direction of the pin (any length); turning is right-handed about it.
    pub axis: [f32; 3],
    /// Range of the turn from where it was authored, degrees.
    #[serde(default = "hinge_min")]
    pub min: f32,
    #[serde(default = "hinge_max")]
    pub max: f32,
    /// Friction of the pin: the turning speed lost per second, as a fraction (0.0-20.0).
    #[serde(default = "hinge_drag")]
    pub drag: f32,
    /// What part of the speed comes back off a stop (0-1).
    #[serde(default = "hinge_bounce")]
    pub bounce: f32,
}
fn hinge_min() -> f32 {
    -180.
}
fn hinge_max() -> f32 {
    180.
}
fn hinge_drag() -> f32 {
    0.6
}
fn hinge_bounce() -> f32 {
    0.25
}
impl Hinge {
    pub fn valid(&self, position: [f32; 3]) -> bool {
        let axis = Vector::from_array(self.axis);
        let arm = Vector::from_array(position) - Vector::from_array(self.anchor);
        self.anchor.iter().chain(self.axis.iter()).all(|x| x.is_finite())
            && axis.length() > 0.1
            && arm.length() <= 4.
            && (-180. ..=0.).contains(&self.min)
            && (0. ..=180.).contains(&self.max)
            && (0. ..=20.).contains(&self.drag)
            && (0. ..=1.).contains(&self.bounce)
    }
    fn unit(&self) -> Vector {
        Vector::from_array(self.axis).normalize()
    }
}

/// The turn about `axis` that `q` makes (its twist), in radians, -pi..pi.
fn twist_angle(q: Rotation, axis: Vector) -> f32 {
    let along = Vector::new(q.x, q.y, q.z).dot(axis);
    let angle = 2. * along.atan2(q.w);
    if angle > std::f32::consts::PI {
        angle - 2. * std::f32::consts::PI
    } else if angle < -std::f32::consts::PI {
        angle + 2. * std::f32::consts::PI
    } else {
        angle
    }
}

/// Turning slower than this (rad/s) with nothing to swing it further is at rest.
const HINGE_REST: f32 = 0.04;

impl Map {
    pub fn hinged(&self, prop: usize) -> Option<&Hinge> {
        self.hinges.iter().find(|h| h.prop == prop)
    }
}

impl Room {
    /// Right after the physics step.
    fn props_hinge(&mut self) {
        let g = 9.81_f32;
        for h in 0..self.map.hinges.len() {
            let hinge = self.map.hinges[h].clone();
            let index = hinge.prop;
            if index >= self.props.len() || !hinge.valid(self.map.props[index].position) {
                continue;
            }
            let prop = &self.props[index];
            let body = &mut self.physics.bodies[prop.body];
            if body.is_fixed() {
                continue;
            }
            let asleep = body.is_sleeping();
            let axis = hinge.unit();
            let anchor = self.map.point(hinge.anchor);
            let home = prop.home;
            // Lever from the pin to the middle of the body at the authored turn, square to the pin.
            let arm0 = home.translation - anchor;
            let radial = arm0 - axis * arm0.dot(axis);
            let mass = body.mass();
            // Moment of inertia about the pin: the body's own about its middle (principal axes) plus m r².
            let frame = *body.rotation() * body.inertia_rotation();
            let local = frame.inverse() * axis;
            let principal = body.principal_inertia();
            let own = principal.x * local.x * local.x + principal.y * local.y * local.y + principal.z * local.z * local.z;
            let inertia = (own + mass * radial.length_squared()).max(1e-4);
            // Where the step left it, and its momentum about the pin.
            let rel = *body.rotation() * home.rotation.inverse();
            let mut angle = twist_angle(rel, axis);
            let arm = body.translation() - anchor;
            let momentum = own * body.angvel().dot(axis) + mass * arm.cross(body.linvel()).dot(axis);
            let mut spin = momentum / inertia;
            // Gravity about the pin, applied for the step just taken.
            let turned = Rotation::from_axis_angle(axis, angle);
            let lever = turned * radial;
            let torque = lever.cross(Vector::new(0., -g * mass, 0.)).dot(axis);
            // Asleep, it stays so only at rest by this pin's own measure (a door on an upright pin anywhere, a bell or a
            // lantern hanging plumb). The solver puts a body to sleep when it moves slowly for a while, and a pendulum moves
            // slowly at the turn of each small swing: the belfry's bell was put to sleep there and hung frozen 3.4 degrees
            // off plumb (2.28.3; -1.1 degrees with the 2.28.2 map, the moment of falling asleep is chance). Gravity still
            // turns it there, so it is woken and swings on until it rests.
            if asleep {
                if torque.abs() < 0.05 * mass {
                    continue;
                }
                body.wake_up(true);
            }
            spin += torque / inertia * crate::physics::STEP;
            spin *= (1. - hinge.drag * crate::physics::STEP).max(0.);
            let (lo, hi) = (hinge.min.to_radians(), hinge.max.to_radians());
            if angle <= lo {
                angle = lo;
                if spin < 0. {
                    spin = -spin * hinge.bounce;
                }
            } else if angle >= hi {
                angle = hi;
                if spin > 0. {
                    spin = -spin * hinge.bounce;
                }
            }
            if std::env::var("HINGE_TRACE").is_ok() && self.tick < 60 {
                eprintln!("HINGE {} prop {index} angle {:.4} spin {:.4} torque {:.3} v {:?} w {:?} p {:?}", self.tick, angle.to_degrees(), spin, torque, body.linvel(), body.angvel(), body.translation() - anchor);
            }
            let resting = spin.abs() < HINGE_REST && torque.abs() < 0.05 * mass;
            if resting {
                spin = 0.;
            }
            let turn = Rotation::from_axis_angle(axis, angle);
            let pose = Pose::from_parts(anchor + turn * arm0, (turn * home.rotation).normalize());
            body.set_position(pose, false);
            body.set_linvel(axis.cross(turn * arm0) * spin, false);
            body.set_angvel(axis * spin, false);
        }
    }
}

#[cfg(test)]
mod hinge_tests {
    use super::*;

    fn door_room(hinge: Hinge, position: [f32; 3], size: [f32; 3], mass: f32) -> (Room, usize) {
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        map.quest = None;
        // (The estate uses every index there is: the last cup gives its own to the door.)
        if map.props.len() == MAX_PROPS {
            map.props.pop();
            map.third_cups.pop();
        }
        let index = map.props.len();
        map.props.push(PropDef {
            kind: "lodge_door".into(),
            shape: PropShape::Box { size },
            mass,
            position,
            rotation: [0., 0., 0., 1.],
            pushable: true,
            friction: 0.6,
            restitution: 0.1,
        });
        map.hinges = vec![Hinge { prop: index, ..hinge }];
        let mut r = Room::new("hinge".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        // (An empty room does not step its world.)
        r.join(1, "human".into()).unwrap();
        (r, index)
    }
    fn angle_of(r: &Room, index: usize, axis: Vector) -> f32 {
        let body = &r.physics.bodies[r.props[index].body];
        twist_angle(*body.rotation() * r.props[index].home.rotation.inverse(), axis.normalize()).to_degrees()
    }
    #[test]
    fn looking_around_without_pulling_does_not_steer_a_hinge() {
        let h = Hinge { prop: 0, anchor: [-40.5, 10., 17.], axis: [0., 1., 0.], min: -100., max: 100., drag: 0.6, bounce: 0.2 };
        let (mut r, i) = door_room(h, [-40., 10., 17.], [1., 1.9, 0.06], 2.);
        let home = r.props[i].home.translation;
        let player = r.players[&1].body;
        r.physics.bodies[player].set_translation(home - Vector::Z * 2. - Vector::Y * 0.65, true);
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.prop_grab(1, i, None).unwrap();
        let point = home + r.players[&1].grab.as_ref().unwrap().local_point;
        r.input(1, Input { seq: 2, pull: Some(point.to_array()), turn: Some(Rotation::from_rotation_y(1.).to_array()), ..Default::default() }).unwrap();
        r.step();
        assert!(angle_of(&r, i, Vector::Y).abs() < 0.001, "camera rotated the door");
    }
    #[test]
    fn a_door_pushed_against_its_stop_stays_shut_and_pushed_the_other_way_opens_no_further_than_its_range() {
        // A door 1 m wide in the air (nothing about it), its pin upright at its left edge; it opens to -100 degrees only.
        let anchor = [-40.5, 10.0, 17.0];
        let hinge = Hinge { prop: 0, anchor, axis: [0., 1., 0.], min: -100., max: 0., drag: 0.6, bounce: 0.2 };
        let (mut r, i) = door_room(hinge, [-40.0, 10.05, 17.0], [1.0, 1.9, 0.06], 20.);
        let point = r.map.point([-39.55, 10.05, 17.0]);
        // -z at +x of the pin turns it about +y by a positive angle: into the stop.
        r.physics.bodies[r.props[i].body].apply_impulse_at_point(Vector::new(0., 0., -40.), point, true);
        for _ in 0..50 {
            r.step();
            assert!(angle_of(&r, i, Vector::Y) <= 0.01, "through its stop: {}", angle_of(&r, i, Vector::Y));
        }
        // Hard the other way: it opens, and stops at -100.
        r.physics.bodies[r.props[i].body].apply_impulse_at_point(Vector::new(0., 0., 400.), point, true);
        let mut widest: f32 = 0.;
        for _ in 0..200 {
            r.step();
            widest = widest.min(angle_of(&r, i, Vector::Y));
            let body = &r.physics.bodies[r.props[i].body];
            let arm = body.translation() - r.map.point(anchor);
            assert!((Vector::new(arm.x, 0., arm.z).length() - 0.5).abs() < 0.01, "off the pin: {arm:?}");
            assert!((arm.y - 0.05).abs() < 0.01, "sagged: {arm:?}");
        }
        assert!(widest < -90. && widest >= -100.01, "widest {widest}");
    }

    #[test]
    fn a_door_swings_open_the_way_it_is_pushed_slows_and_comes_to_rest() {
        let anchor = [-40.5, 10.0, 17.0];
        let hinge = Hinge { prop: 0, anchor, axis: [0., 1., 0.], min: -100., max: 100., drag: 1.2, bounce: 0.2 };
        let (mut r, i) = door_room(hinge, [-40.0, 10.05, 17.0], [1.0, 1.9, 0.06], 20.);
        let point = r.map.point([-39.55, 10.05, 17.0]);
        // +z at +x of the pin: right-handed about +y that is a negative turn.
        r.physics.bodies[r.props[i].body].apply_impulse_at_point(Vector::new(0., 0., 30.), point, true);
        r.step();
        r.step();
        let early = angle_of(&r, i, Vector::Y);
        assert!(early < -0.5, "did not start turning the way it was pushed: {early}");
        for _ in 0..50 * 8 {
            r.step();
        }
        let end = angle_of(&r, i, Vector::Y);
        assert!(end < -20. && end >= -100.5, "swung to {end}");
        let body = &r.physics.bodies[r.props[i].body];
        assert!(body.angvel().length() < 0.05, "still turning after 8 s: {:?}", body.angvel());
    }

    #[test]
    fn a_lantern_on_a_level_pin_swings_like_a_pendulum_and_settles_hanging() {
        // A lantern 0.6 m under a level pin along x, let go turned 30 degrees.
        let anchor = [-40.5, 12.0, 17.0];
        let hinge = Hinge { prop: 0, anchor, axis: [1., 0., 0.], min: -80., max: 80., drag: 0.15, bounce: 0.3 };
        let (mut r, i) = door_room(hinge, [-40.5, 11.4, 17.0], [0.2, 0.3, 0.2], 1.5);
        let pin = r.map.point(anchor);
        let turn = Rotation::from_axis_angle(Vector::X, 30f32.to_radians());
        {
            let home = r.props[i].home;
            let body = &mut r.physics.bodies[r.props[i].body];
            body.set_position(Pose::from_parts(pin + turn * (home.translation - pin), turn * home.rotation), true);
        }
        let mut signs = Vec::new();
        let mut last = 30.;
        for _ in 0..50 * 4 {
            r.step();
            let a = angle_of(&r, i, Vector::X);
            if (a > 0.) != (last > 0.) {
                signs.push(r.tick);
            }
            last = a;
        }
        // A 0.6 m pendulum swings through the bottom about every 0.78 s: five times in four seconds.
        assert!((4..=6).contains(&signs.len()), "crossed the bottom {} times in 4 s", signs.len());
        let amplitude: f32 = (0..50).map(|_| {
            r.step();
            angle_of(&r, i, Vector::X).abs()
        }).fold(0., f32::max);
        assert!(amplitude < 30., "not losing swing: {amplitude}");
        let body = &r.physics.bodies[r.props[i].body];
        let arm = body.translation() - pin;
        assert!((arm.length() - 0.6).abs() < 0.01, "off the pin: {}", arm.length());
    }

    #[test]
    fn the_shipped_door_and_lantern_hang_still_until_touched() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let pinned: Vec<usize> = map.hinges.iter().map(|h| h.prop).collect();
        assert!(!pinned.is_empty(), "the lodge has its door and lantern on pins");
        let mut r = Room::new("hinge".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        let start: Vec<Vector> = pinned.iter().map(|&i| r.physics.bodies[r.props[i].body].translation()).collect();
        for second in 0..60 {
            for _ in 0..50 {
                r.step();
            }
            for (k, &i) in pinned.iter().enumerate() {
                let body = &r.physics.bodies[r.props[i].body];
                let moved = body.translation().distance(start[k]);
                assert!(moved < 0.01, "prop {i} ({}) moved {moved} by {second} s: v {:?} w {:?} asleep {}", r.map.props[i].kind, body.linvel(), body.angvel(), body.is_sleeping());
            }
        }
    }

    #[test]
    fn walking_into_the_lodge_door_swings_it_open_and_one_walks_in_on_the_floor() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let door = map.props.iter().position(|p| p.kind == "lodge_door").unwrap();
        let mut r = Room::new("hinge".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        let outside = r.map.point([-36.4, 0.6, 17.4]);
        let inside = r.map.point([-38.9, 0., 16.7]);
        for _ in 0..20 {
            put(&mut r, 1, outside);
            r.step();
        }
        let home = r.props[door].home.rotation;
        let mut widest: f32 = 0.;
        let mut highest: f32 = -9.;
        for seq in 1..=200u32 {
            let at = r.physics.bodies[r.players[&1].body].translation();
            let way = inside - at;
            let yaw = way.x.atan2(way.z).to_degrees();
            let flat = Vector::new(way.x, 0., way.z).normalize_or_zero();
            r.input(1, Input { seq, direction: [flat.x, flat.z], yaw, ..Default::default() }).unwrap();
            r.step();
            let q = *r.physics.bodies[r.props[door].body].rotation();
            widest = widest.max(twist_angle(q * home.inverse(), Vector::Y).to_degrees().abs());
            highest = highest.max(r.physics.bodies[r.players[&1].body].translation().y - r.map.origin[1]);
        }
        let end = r.physics.bodies[r.players[&1].body].translation() - Vector::from_array(r.map.origin);
        if std::env::var("HINGE_TRACE").is_ok() {
            eprintln!("DOOR widest {widest} highest {highest} end {end:?}");
        }
        assert!(widest > 30., "the door opened only {widest} degrees");
        assert!(highest < 1.2, "climbed up to {highest} on the way in");
        assert!(end.x < -38.2, "did not get in: {end:?}");
    }
    fn put(r: &mut Room, actor: i32, at: Vector) {
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(at, true);
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
    }
}

#[cfg(test)]
mod places_tests {
    //! The places of 2.25's second pass (Authoring/places.py): one walks into the grotto by its mouth and out again but
    //! not through its low passage upright; one walks into the orangery by its door; up the belfry's knoll, and the bell
    //! swings when walked into or knocked, on its pin and within its range, and comes to rest.
    use super::*;

    fn room() -> Room {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let mut r = Room::new("places".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        r
    }
    /// The body's middle, map-local (standing on the plain, -0.31, it is at about 0.55).
    fn feet(r: &Room) -> Vector {
        r.physics.bodies[r.players[&1].body].translation() - Vector::from_array(r.map.origin)
    }
    /// Walk toward `to` (map x, z) for `steps` ticks from where one stands; the highest the body got, and the end.
    fn walk(r: &mut Room, seq: &mut u32, to: [f32; 2], steps: u32, crouch: bool) -> (f32, Vector) {
        let mut highest: f32 = -9.;
        for _ in 0..steps {
            let at = feet(r);
            let way = Vector::new(to[0] - at.x, 0., to[1] - at.z);
            if way.length() < 0.25 {
                r.input(1, Input { seq: *seq, direction: [0., 0.], yaw: 0., crouch, ..Default::default() }).unwrap();
            } else {
                let flat = way.normalize_or_zero();
                let yaw = flat.x.atan2(flat.z).to_degrees();
                r.input(1, Input { seq: *seq, direction: [flat.x, flat.z], yaw, crouch, ..Default::default() }).unwrap();
            }
            *seq += 1;
            r.step();
            highest = highest.max(feet(r).y);
        }
        (highest, feet(r))
    }
    fn stand(r: &mut Room, at: [f32; 3]) {
        let p = r.map.point(at);
        for _ in 0..25 {
            let body = r.players[&1].body;
            r.physics.bodies[body].set_translation(p, true);
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            r.step();
        }
    }
    fn polar(c: [f32; 2], deg: f32, d: f32) -> [f32; 2] {
        [c[0] + d * deg.to_radians().cos(), c[1] + d * deg.to_radians().sin()]
    }
    #[test]
    fn boiler_valves_share_a_persistent_passage_and_only_turn_in_reach() {
        let turn = |side: &str| Action::Property {
            key: format!("StarlightCabaret.boiler.{side}"),
            expected: json!(0),
            value: json!(900_000),
        };
        let mut r = room();
        let mut seq = 1;
        stand(&mut r, [-5.68, 0.57, -23.92]);
        assert_eq!(r.action(1, turn("left")).unwrap_err(), "out_of_reach");
        stand(&mut r, [-5.68, -2.8, -24.02]);
        r.action(1, turn("left")).unwrap();
        assert_eq!(r.activities.valves, [Some(r.tick), None]);
        assert!(r.action(1, turn("left")).is_err());
        let saved = r.saved();
        let mut r = Room::restore(saved, r.map.clone(), 2).unwrap();
        r.join(1, "returning".into()).unwrap();
        stand(&mut r, [-3.88, -2.8, -23.54]);
        let (_, closed) = walk(&mut r, &mut seq, [1., -23.48], 160, false);
        assert!(closed.x < -2.71 && closed.x > -3.1, "closed wall {closed:?}");
        r.join(2, "helper".into()).unwrap();
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.map.point([-3.54, -2.8, -24.18]), true);
        r.action(2, turn("right")).unwrap();
        assert_eq!(r.activities.valves[1], Some(r.tick));
        for _ in 0..121 { r.step(); }
        let (_, open) = walk(&mut r, &mut seq, [2.94, -23.48], 250, false);
        assert!(open.x > 2.6 && (open.y + 2.8).abs() < 0.15, "vault {open:?}");
        let saved = r.saved();
        let mut r = Room::restore(saved, r.map.clone(), 3).unwrap();
        r.join(1, "returning".into()).unwrap();
        stand(&mut r, [2.94, -2.8, -23.48]);
        let (_, back) = walk(&mut r, &mut seq, [-4.8, -23.89], 310, false);
        assert!(back.x < -4.46 && (back.y + 2.8).abs() < 0.15, "return {back:?}");
    }

    #[test]
    fn orrery_requires_the_roof_and_three_independent_dials_to_open_the_railway() {
        let mut r = room();
        let change = |old: u16, new: u16| Action::Property {
            key: "StarlightCabaret.orrery".into(), expected: json!(old), value: json!(new),
        };
        let o = r.map.orrery().unwrap();
        let start = Orrery::code(o.start);
        let target = Orrery::code(o.target);
        let mut dials = o.start;
        let solution = o.target;
        let desk = [2.96, -2.8, -23.48];
        stand(&mut r, desk);
        assert_eq!(r.action(1,change(0,start)).unwrap_err(),"out_of_reach");
        stand(&mut r, [-0.91,5.23,-38.77]);
        assert!(r.action(1,change(0,target)).is_err());
        r.action(1,change(0,start)).unwrap();
        assert!(r.action(1,change(start,start+1)).is_err());
        r.join(2, "stargazer".into()).unwrap();
        stand(&mut r, desk);
        assert!(r.action(1,change(start,start+1)).is_err());
        r.activities.valves = [Some(1), Some(1)];
        assert!(r.action(1,change(start,target)).is_err());
        let mut seq = 1;
        stand(&mut r, [4.44,-2.8,-21.78]);
        let (_, closed) = walk(&mut r, &mut seq, [4.44,-19.], 110, false);
        assert!(closed.z < -20.91 && closed.z > -21.4, "{closed:?}");
        stand(&mut r, desk);
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.map.point([3.11,-2.8,-24.54]), true);
        for dial in [2,0,1] {
            while dials[dial] != solution[dial] {
                let old = Orrery::code(dials);
                dials[dial] = (dials[dial]+1)%8;
                let next = Orrery::code(dials);
                r.action(if dial==2 {2} else {1},change(old,next)).unwrap();
                assert!(r.action(1,change(old,next)).is_err());
            }
        }
        assert_eq!(r.activities.star_open, Some(r.tick));
        assert!(r.action(1,change(target,target+1)).is_err());
        for _ in 0..135 {r.step();}
        let mut r = Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(r.snapshot()["properties"]["StarlightCabaret.orrery"],target);
        r.join(1,"returning".into()).unwrap();
        stand(&mut r, [4.44,-2.8,-21.78]);
        let (_, inside) = walk(&mut r,&mut seq,[4.44,-18.81],158,false);
        assert!(inside.z > -19.12 && (inside.y+2.8).abs() < 0.15,"{inside:?}");
        let (_, back) = walk(&mut r,&mut seq,[4.44,-22.08],165,false);
        assert!(back.z < -21.76 && (back.y+2.8).abs() < 0.15,"{back:?}");
    }

    #[test]
    fn moon_line_waits_for_the_points_stops_at_the_platform_and_keeps_the_exit_open() {
        let mut r = room();
        let change = |key: &str, old: i32, new: i32| Action::Property {
            key: format!("StarlightCabaret.{key}"), expected: json!(old), value: json!(new),
        };
        let lever = || change("moonPoints", 0, 1);
        let ring = || change("miniRun", 0, 1);
        let desk = [3.65,-2.8,-18.99];
        stand(&mut r, desk);
        assert!(r.action(1, lever()).is_err());
        r.activities.valves = [Some(1); 2];
        r.activities.chart = Orrery::code(r.map.orrery().unwrap().target);
        r.activities.star_open = Some(r.tick);
        for _ in 0..130 {r.step();}
        stand(&mut r, [4.44,-2.8,-22.14]);
        assert!(r.action(1,lever()).is_err());
        stand(&mut r, desk);
        r.join(2,"conductor".into()).unwrap();
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.map.point([5.21,-2.8,-18.99]),true);
        assert!(r.action(2,ring()).is_err());
        r.action(1,lever()).unwrap();
        assert!(r.action(1,lever()).is_err());
        assert!(r.action(2,change("firstRun",0,1)).is_err());
        assert!(r.action(2,change("miniRun",0,777)).is_err());
        r.action(2,ring()).unwrap();
        let crossing = r.activities.mini_run.unwrap();
        assert_eq!(crossing, r.activities.star_open.unwrap()+crate::ticks(9.));
        assert!(r.action(2,ring()).is_err());
        assert!(r.action(1,change("moonPoints",1,0)).is_err());
        // Restoring before departure must preserve a reserved path and a solid wall.
        let mut r = Room::restore(r.saved(),r.map.clone(),2).unwrap();
        r.join(1,"visitor".into()).unwrap();
        assert_eq!(r.snapshot()["properties"]["StarlightCabaret.miniRun"], crate::activities::Activities::clock(crossing));
        let mut seq = 1;
        stand(&mut r, [2.09,-2.8,-16.52]);
        let (_, before) = walk(&mut r,&mut seq,[-1.38,-16.52],94,false);
        assert!(before.x>1.39 && before.x<1.85,"{before:?}");
        let wall = r.station_door.unwrap();
        while r.tick<crossing+crate::ticks(4.8) {r.step();}
        let height = |r:&Room| r.physics.bodies[wall].translation().y-r.map.origin[1];
        assert!((height(&r)+2.38).abs()<0.04);
        for _ in 0..100 {r.step();}
        assert!(height(&r) < -5.);
        let (_, inside) = walk(&mut r,&mut seq,[-2.27,-16.52],213,false);
        assert!(inside.x < -1.88 && (inside.y+2.8).abs()<0.15,"{inside:?}");
        let (_, back) = walk(&mut r,&mut seq,[2.07,-16.52],201,false);
        assert!(back.x>1.78 && (back.y+2.8).abs()<0.15,"{back:?}");
        while r.tick<crossing+crate::ticks(15.) {r.step();}
        stand(&mut r, [5.21,-2.8,-18.99]);
        r.action(1,change("miniRun",crate::activities::Activities::clock(crossing),1)).unwrap();
        assert_eq!(r.activities.mini_run,Some(crossing+crate::ticks(18.)));
        let r = Room::restore(r.saved(),r.map.clone(),3).unwrap();
        assert_eq!(r.activities.first_run,Some(crossing));
        assert!(height(&r) < -5.);
    }

    #[test]
    fn midnight_special_punches_both_tickets_and_carries_two_real_bodies_home() {
        let mut r = room();
        let change = |key:&str, old:i32, next:i32| Action::Property {
            key: format!("StarlightCabaret.nightRide.{key}"), expected: json!(old), value: json!(next),
        };
        let punch = |i| change("step",i,i+1);
        let board = || change("left",0,1);
        let leave = || change("left",1,0);
        let desk = [-1.89,-2.8,-16.39];
        let lip = [-1.85,-2.8,-14.58];
        stand(&mut r,desk);
        assert!(r.action(1,punch(0)).is_err());
        r.activities.valves = [Some(1);2];
        r.activities.chart = Orrery::code(r.map.orrery().unwrap().target);
        r.activities.star_open = Some(1);
        r.activities.first_run = Some(451);
        r.activities.mini_run = Some(451);
        r.tick = 820;
        stand(&mut r,[-5.3,-2.8,-23.46]);
        assert!(r.action(1,punch(0)).is_err());
        stand(&mut r,desk);
        assert!(r.action(1,change("step",0,5)).is_err());
        assert!(r.action(1,board()).is_err());
        r.action(1,punch(0)).unwrap();
        assert!(r.action(1,punch(0)).is_err());
        let mut r = Room::restore(r.saved(),r.map.clone(),2).unwrap();
        r.join(1,"conductor".into()).unwrap();
        stand(&mut r,desk);
        for i in 1..5 { r.action(1,punch(i)).unwrap(); }
        assert_eq!(r.activities.night.called,Some(r.tick));
        assert!(r.action(1,change("call",0,1)).is_err());
        stand(&mut r,lip);
        assert!(r.action(1,board()).is_err());
        for _ in 0..250 {r.step();}
        r.action(1,board()).unwrap();
        r.action(1,leave()).unwrap();
        assert!(r.activities.night.trip.is_none());
        r.action(1,board()).unwrap();
        assert!(r.action(1,change("right",0,1)).is_err());
        r.join(2,"passenger".into()).unwrap();
        let second=r.players[&2].body;
        r.physics.bodies[second].set_translation(r.map.point([-0.73,-2.8,-14.55]),true);
        assert!(r.action(2,change("left",1,0)).is_err());
        r.action(2,change("right",0,2)).unwrap();
        let start = feet(&r);
        assert!(r.snapshot()["players"].as_array().unwrap().iter().all(|p| p["riding"]==true));
        let mut last=start;
        let mut length=0.;
        for i in 1..1500 {
            r.step();
            let here=feet(&r);
            let distance=here.distance(last);
            assert!(distance<0.102,"jump at {i}: {distance}");
            length+=distance;
            last=here;
            let other=r.physics.bodies[second].translation()-Vector::from_array(r.map.origin);
            assert!((other.distance(here)-1.22).abs()<0.01,"two independent seats");
            if i==300 {assert!(r.action(1,leave()).is_err());}
            if i<300 {assert!(here.distance(start)<0.001);}
            if i==900 {assert!((here.z-start.z-18.).abs()<0.02);}
        }
        assert!((length-96.55).abs()<0.5,"{length} m");
        r.step();
        assert_eq!(r.activities.night.seats,[0,0]);
        for id in [1,2] {
            let rb=&r.physics.bodies[r.players[&id].body];
            assert!(!rb.is_kinematic());
            assert!(rb.translation().distance(r.map.point([-1.3,-2.8,-14.52]))<1.7);
        }
        r.action(1,board()).unwrap();
        let restored=Room::restore(r.saved(),r.map.clone(),3).unwrap();
        assert_eq!(restored.activities.night.step,5);
        assert!(restored.activities.night.trip.is_none());
        assert_eq!(restored.activities.night.seats,[0,0]);
        r.leave(1).unwrap();
        assert_eq!(r.activities.night.seats,[0,0]);
        assert!(r.activities.night.trip.is_none());
        r.action(2,change("right",0,2)).unwrap();
        for _ in 0..301 { r.step(); }
        r.join(3,"stationmaster".into()).unwrap();
        r.leave(2).unwrap();
        assert!(r.activities.night.trip.is_some());
        for _ in 0..1200 { r.step(); }
        assert!(r.activities.night.trip.is_none());
        let last = r.players[&3].body;
        r.physics.bodies[last].set_translation(r.map.point(lip),true);
        r.action(3,change("left",0,3)).unwrap();
        for _ in 0..301 { r.step(); }
        r.leave(3).unwrap(); // empty rooms do not advance their clocks
        assert!(r.activities.night.trip.is_none());
    }

    #[test]
    fn owl_post_checks_stamps_range_shared_progress_and_delivery_time() {
        let mut r = room();
        let action = |field:&str, old:i32, next:i32| Action::Property {
            key: format!("StarlightCabaret.owl.{field}"), expected: json!(old), value: json!(next),
        };
        let send = || action("sent",0,1);
        let reply = || action("reply",0,1);
        let pin = |old, star| action("trace",old,star);
        let wind = || action("wind",0,1);
        let note = |count, id| action("notes",count,id);
        let replay = |time| action("carousel",time,1);
        let stop = |count, rider| action("deer",count,rider);
        let sleigh = |time| action("sleigh",time,1);
        let sky = |field:&str, old:i32, next:i32| Action::Property {
            key: format!("StarlightCabaret.skyRide.{field}"), expected: json!(old), value: json!(next),
        };
        assert!(r.action(1,sky("pilot",0,1)).is_err());
        stand(&mut r,[-9.9,5.4,-31.4]);
        assert!(r.action(1,note(0,0)).is_err());
        let deck = [-0.944,5.24,-38.584];
        stand(&mut r,deck);
        assert!(r.action(1,pin(0,1)).is_err());
        assert!(r.action(1,action("sorted",0,20)).is_err());
        stand(&mut r,[39.82,5.91,-20.35]);
        assert!(r.action(1,send()).is_err());
        assert!(r.action(1,action("sorted",0,10)).is_err());
        r.action(1,action("sorted",0,20)).unwrap();
        assert!(r.action(1,action("sorted",0,12)).is_err());
        assert!(r.action(1,action("sorted",1,20)).is_err());
        let copied=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(copied.activities.owl_sorted,1);
        r.join(2,"second".into()).unwrap();
        let second = r.players[&2].body;
        r.physics.bodies[second].set_translation(r.map.point([40.12,5.91,-20.41]),true);
        r.action(2,action("sorted",1,12)).unwrap();
        r.action(1,action("sorted",5,31)).unwrap();
        r.action(1,send()).unwrap();
        let sent=r.tick;
        assert_eq!(r.activities.owl_sent,Some(sent));
        assert!(r.action(1,send()).is_err());
        assert!(r.action(1,reply()).is_err());
        r.activities.valves=[Some(1);2];
        r.activities.chart=Orrery::code(r.map.orrery().unwrap().target);
        r.activities.star_open=Some(1);
        r.activities.mini_run=Some(crate::ticks(10.));
        r.activities.first_run=r.activities.mini_run;
        r.activities.night.step=5;
        r.activities.night.called=Some(crate::ticks(12.));
        stand(&mut r,[1.42,-2.8,3.24]);
        r.tick=sent+crate::ticks(15.)-1;
        assert!(r.action(1,reply()).is_err());
        r.tick+=1;
        r.action(1,reply()).unwrap();
        let stamp=r.activities.owl_reply.unwrap();
        assert_eq!(stamp,r.tick);
        let old=crate::activities::Activities::clock(stamp);
        assert!(r.action(1,action("reply",old,1)).is_err());
        let copy=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(copy.activities.owl_reply,Some(stamp));
        assert_eq!(copy.activities.owl_sent,Some(sent));
        r.tick+=crate::ticks(9.);
        r.action(1,action("reply",old,1)).unwrap();
        assert_eq!(r.activities.night.birds,0);

        // The postbox is too far from the eyepiece. Only the next star can advance the room.
        assert!(r.action(1,pin(0,1)).is_err());
        stand(&mut r,deck);
        assert!(r.action(1,wind()).is_err());
        assert!(r.action(1,pin(0,2)).is_err());
        r.action(1,pin(0,1)).unwrap();
        assert!(r.action(1,pin(1,3)).is_err());
        r.physics.bodies[second].set_translation(r.map.point(deck),true);
        assert!(r.action(2,pin(0,1)).is_err());
        r.action(2,pin(1,2)).unwrap();
        let partial=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(partial.activities.owl_trace,2);
        for star in 3..=8 { r.action(1,pin(star-1,star)).unwrap(); }
        assert!(r.action(1,wind()).is_err());
        r.action(1,pin(8,1)).unwrap();
        assert!(r.action(1,pin(9,2)).is_err());
        stand(&mut r,[1.42,-2.8,3.24]);
        assert!(r.action(1,wind()).is_err());
        stand(&mut r,[0.05,5.24,-38.56]);
        r.action(1,wind()).unwrap();
        let wound=crate::activities::Activities::clock(r.tick);
        assert!(r.action(1,action("wind",wound,1)).is_err());
        let saved=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(saved.activities.owl_trace,9);
        assert_eq!(saved.activities.owl_wind,Some(r.tick));
        r.tick+=crate::ticks(10.);
        r.action(1,action("wind",wound,1)).unwrap();
        assert!(r.action(1,note(0,0)).is_err()); // distant
        stand(&mut r,[-9.9,5.4,-31.4]);
        assert!(r.action(1,note(0,4)).is_err());
        r.action(1,note(0,0)).unwrap();
        assert!(r.action(1,note(0,0)).is_err());
        r.physics.bodies[second].set_translation(r.map.point([1.4,6.28,-31.6]),true);
        r.action(2,note(1,1)).unwrap();
        let partial=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(partial.activities.owl_notes,2);
        r.tick+=crate::ticks(240.);
        stand(&mut r,[20.44,0.92,-21.53]);
        assert!(r.action(1,replay(0)).is_err());
        assert!(r.action(1,stop(0,2)).is_err());
        assert!(r.action(1,sleigh(0)).is_err());
        r.action(1,note(2,2)).unwrap();
        assert!(r.action(1,note(3,2)).is_err());
        stand(&mut r,[39.87,5.99,-22.94]);
        r.action(1,note(3,3)).unwrap();
        stand(&mut r,[36.91,0.97,-30.77]);
        r.action(1,note(4,4)).unwrap();
        stand(&mut r,[20.44,0.92,-21.53]);
        r.action(1,note(5,2)).unwrap();
        assert!(r.action(1,note(6,2)).is_err());
        let started=crate::activities::Activities::clock(r.tick);
        assert!(r.action(1,replay(started)).is_err());
        let saved=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(saved.activities.owl_carousel,Some(r.tick));
        r.tick+=crate::ticks(15.);
        assert!(r.action(2,replay(started)).is_err());
        r.action(1,replay(started)).unwrap();
        assert_eq!(r.activities.owl_carousel,Some(r.tick));
        let show=r.tick;
        let time=crate::activities::Activities::clock;
        assert!(r.action(1,stop(0,2)).is_err());
        r.tick=show+crate::ticks(1.5);
        assert!(r.action(1,stop(0,0)).is_err()); // wrong symbol
        assert!(r.action(1,stop(0,2)).is_err()); // Moon still at the back
        r.tick=show+crate::ticks(3.56);
        assert!(r.action(2,stop(0,2)).is_err()); // away from the shop
        r.action(1,stop(0,2)).unwrap();
        assert!(r.action(1,stop(0,2)).is_err()); // duplicate
        let moon=time(r.tick);
        let partial=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(partial.activities.owl_deer,1);
        assert_eq!(partial.activities.owl_sleigh,Some(r.tick));
        r.tick=show+crate::ticks(16.);
        assert!(r.action(1,stop(1,0)).is_err());
        assert!(r.action(1,sleigh(moon)).is_err());
        r.action(1,replay(time(show))).unwrap();
        let again=r.tick;
        r.physics.bodies[second].set_translation(r.map.point([21.09,0.87,-21.91]),true);
        r.tick=again+crate::ticks(1.88);
        r.action(2,stop(1,0)).unwrap();
        r.tick=again+crate::ticks(6.96);
        assert!(r.action(1,stop(2,1)).is_err()); // between two poles
        r.tick=again+crate::ticks(12.74); // network grace
        r.action(1,stop(2,1)).unwrap();
        let flight=time(r.tick);
        assert!(r.action(1,stop(3,2)).is_err());
        r.tick+=crate::ticks(7.);
        assert!(r.action(1,replay(time(again))).is_err());
        assert!(r.action(2,sleigh(flight)).is_err());
        let complete=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(complete.activities.owl_deer,3);
        r.tick+=crate::ticks(11.);
        r.action(2,sleigh(flight)).unwrap();
        assert!(r.action(1,sleigh(flight)).is_err());
        r.tick+=crate::ticks(18.);
        r.action(1,replay(time(again))).unwrap();
        let mut invalid=r.saved();
        invalid.activities.owl_deer=4;
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
        let mut invalid=r.saved();
        invalid.activities.owl_sleigh=None;
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
        let mut invalid=r.saved();
        invalid.activities.owl_sleigh=Some(r.tick+1);
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());

        let mut invalid=r.saved();
        invalid.activities.owl_parcels=8;
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
        stand(&mut r,[36.91,0.97,-30.77]);
        assert!(r.action(1,sky("pilot",0,1)).is_err());
        stand(&mut r,[21.16,0.92,-21.75]);
        r.action(1,sky("pilot",0,1)).unwrap();
        assert!(r.activities.riding(&1));
        assert!(r.action(2,sky("pilot",0,2)).is_err());
        assert!(r.action(1,sky("gifts",0,0)).is_err());
        let start=r.tick;
        let body=r.players[&1].body;
        for _ in 0..crate::ticks(4.) { r.step(); }
        assert!(r.physics.bodies[body].translation().distance(r.map.point([-7.27,42.81,-2.36]))<0.08);
        assert!(r.action(2,sky("gifts",0,0)).is_err());
        assert!(r.action(1,sky("gifts",0,1)).is_err());
        r.action(1,sky("gifts",0,0)).unwrap();
        assert!(r.action(1,sky("gifts",0,0)).is_err());
        let partial=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(partial.activities.owl_parcels,1);
        assert!(partial.activities.sky.is_none());
        assert!(r.action(2,sky("pilot",1,0)).is_err());
        r.action(1,sky("pilot",1,0)).unwrap();
        assert!(!r.activities.riding(&1));
        assert!(r.physics.bodies[body].translation().y < r.map.origin[1]+2.);
        stand(&mut r,[21.16,0.92,-21.75]);
        r.action(1,sky("pilot",0,1)).unwrap();
        r.tick+=crate::ticks(64.);
        r.step();
        assert!(r.activities.sky.is_none());
        stand(&mut r,[21.16,0.92,-21.75]);
        r.action(1,sky("pilot",0,1)).unwrap();
        let route=r.tick;
        assert!(route>start);
        r.tick=route+crate::ticks(12.);
        r.action(1,sky("gifts",1,1)).unwrap();
        r.tick=route+crate::ticks(20.);
        r.action(1,sky("gifts",3,2)).unwrap();
        assert_eq!(r.activities.owl_parcels,7);
        assert_eq!(r.activities.sky.unwrap().finish,Some(r.tick));
        r.tick+=crate::ticks(16.);
        r.step();
        assert!(r.activities.riding(&1));
        r.tick+=crate::ticks(1.);
        r.step();
        assert!(!r.activities.riding(&1));
        assert_eq!(Room::restore(r.saved(),r.map.clone(),2).unwrap().activities.owl_parcels,7);
        stand(&mut r,[21.16,0.92,-21.75]);
        r.action(1,sky("pilot",0,1)).unwrap();
        r.leave(1).unwrap();
        assert!(r.activities.sky.is_none());
        let mut invalid=r.saved();
        invalid.activities.owl_notes=5;
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
        let mut invalid=r.saved();
        invalid.activities.owl_carousel=Some(r.tick+1);
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
        let mut invalid=r.saved();
        invalid.activities.owl_reply=None;
        assert!(Room::restore(invalid,r.map.clone(),2).is_err());
    }

    #[test]
    fn request_stop_walk_inside_three_houses_play_the_box_and_ride_home() {
        let mut r = room();
        let change = |key:&str, old:i32, next:i32| Action::Property {
            key: format!("StarlightCabaret.nightRide.{key}"), expected: json!(old), value: json!(next),
        };
        let bell = || change("route",0,1);
        let board = || change("left",0,1);
        let music = || change("music",0,1);
        r.activities.valves = [Some(1);2];
        r.activities.chart = Orrery::code(r.map.orrery().unwrap().target);
        r.activities.star_open = Some(1);
        r.activities.first_run = Some(451);
        r.activities.mini_run = Some(451);
        r.activities.night.step = 5;
        r.activities.night.called = Some(900);
        r.tick = 1300;
        stand(&mut r,[-1.84,-2.8,-14.48]);
        assert!(r.action(1,bell()).is_err());
        assert!(r.action(1,change("route",0,3)).is_err());
        assert!(r.action(1,change("birds",0,1)).is_err());
        r.action(1,board()).unwrap();
        assert!(r.action(1,bell()).is_err());
        r.join(2,"guest".into()).unwrap();
        let second = r.players[&2].body;
        r.physics.bodies[second].set_translation(r.map.point([-0.74,-2.8,-14.52]),true);
        for _ in 0..330 {r.step();}
        assert!(r.action(2,bell()).is_err());
        let before = feet(&r);
        r.action(1,bell()).unwrap();
        assert!(r.action(1,bell()).is_err());
        r.step();
        assert!(feet(&r).distance(before)<0.1);
        for _ in 331..975 {r.step();}
        assert!(r.activities.night.trip.is_none());
        assert_eq!(r.activities.night.route,NightRoute::Return);
        assert!(feet(&r).distance(Vector::new(-1.3,-2.8,3.47))<1.);
        // A guest at the other platform can recall the train without trapping this one.
        assert!(r.action(2,change("right",0,2)).is_err());
        r.action(2,change("route",2,4)).unwrap();
        assert!(r.action(1,board()).is_err());
        for _ in 0..675 {r.step();}
        assert_eq!(r.activities.night.route,NightRoute::Loop);
        let mut seq=1;
        let mut visit=|r:&mut Room,x:f32,z:f32| {
            let (_,at)=walk(r,&mut seq,[x,z],380,false);
            assert!((at.x-x).hypot(at.z-z)<0.38 && (at.y+2.8).abs()<0.15,"walking to {x},{z} ended at {at:?}");
        };
        visit(&mut r,-1.3,0.14);
        assert!(r.action(1,music()).is_err());
        visit(&mut r,-1.3,1.35);
        visit(&mut r,-7.27,1.35);
        visit(&mut r,-7.27,-2.58);
        assert!(r.action(1,change("birds",0,3)).is_err());
        assert!(r.action(1,change("birds",0,4)).is_err());
        r.action(1,change("birds",0,1)).unwrap();
        assert!(r.action(1,change("birds",1,0)).is_err());
        visit(&mut r,-7.27,1.35);
        visit(&mut r,4.67,1.35);
        visit(&mut r,4.67,-2.58);
        r.action(1,change("birds",1,5)).unwrap();
        visit(&mut r,4.67,1.35);
        visit(&mut r,0.81,1.35);
        visit(&mut r,0.81,-3.72);
        visit(&mut r,-1.30,-3.72);
        visit(&mut r,-1.30,-6.84);
        r.action(1,change("birds",5,7)).unwrap();
        assert!(r.activities.night.music.is_none());
        assert!(r.action(1,music()).is_err());
        let copy=Room::restore(r.saved(),r.map.clone(),2).unwrap();
        assert_eq!(copy.activities.night.birds,7);
        assert_eq!(copy.activities.night.route,NightRoute::Loop);
        visit(&mut r,-1.30,-3.72);
        visit(&mut r,-1.30,-3.00);
        r.action(1,music()).unwrap();
        assert_eq!(r.activities.night.music,Some(r.tick));
        assert!(r.action(1,music()).is_err());
        visit(&mut r,0.81,-3.47);
        visit(&mut r,0.81,1.25);
        visit(&mut r,-1.30,3.38);
        r.action(1,change("route",0,3)).unwrap();
        assert!(r.action(1,board()).is_err());
        for _ in 0..675 {r.step();}
        r.action(1,board()).unwrap();
        r.action(1,change("left",1,0)).unwrap();
        assert!(feet(&r).z>2.);
        r.action(1,board()).unwrap();
        for _ in 0..975 {r.step();}
        assert!(feet(&r).distance(Vector::new(-1.3,-2.8,-14.52))<1.55);
        assert!(r.activities.night.trip.is_none());
        r.action(1,board()).unwrap();
        for _ in 0..840 {r.step();}
        assert!(r.action(1,bell()).is_err(),"no sudden stop after the braking point");
    }

    fn follow_route(start: [f32; 3], points: &[[f32; 3]]) {
        let mut r = room();
        let mut seq = 1;
        stand(&mut r, start);
        for &[x, y, z] in points {
            let (_, at) = walk(&mut r, &mut seq, [x, z], 510, false);
            assert!((at.x - x).hypot(at.z - z) < 0.4 && (at.y - y).abs() < 0.29,
                "walking to {x}, {y}, {z} ended at {at:?}");
        }
    }

    #[test]
    fn boiler_passage_connects_both_entrances_under_the_station() {
        let west = [-24.7, 0.56, -24.3];
        let bend = [-5.76, -2.8, -24.3];
        let south = [-5.76, 0.56, -43.55];
        follow_route(west, &[
            [-15., -2.8, -24.3], bend, [-5.76, -2.8, -33.8], south,
            [-5.76, -2.8, -33.8], bend, [-15., -2.8, -24.3], west,
        ]);
    }

    #[test]
    fn rooftops_clock_chimney_and_lookout_can_be_walked_without_jumping() {
        let start = [9.6, 0.56, -45.7];
        let ridge = [9.6, 5.39, -31.5];
        let crossing = [1.83, 6.37, -31.5];
        let lookout = [1.83, 5.23, -38.9];
        follow_route(start, &[
            ridge, crossing, [-9.8, 5.45, -31.5], crossing, lookout,
            [-0.75, 5.23, -38.9], lookout, crossing, ridge, start,
        ]);
    }

    #[test]
    fn treehouse_can_be_visited_and_left_on_foot() {
        // The winding path has two turns and an open landing. Heights are for the middle of
        // the standing body, including the dip in the hanging bridge.
        let mut r = room();
        let mut seq = 1;
        stand(&mut r, [37., 0.58, -31.2]);
        let route = [
            (37., -31.2, 0.54), (37., -40.2, 3.36), (40.5, -40.2, 4.02),
            (40.5, -33.42, 5.90), (38.85, -33.42, 5.90), (38.85, -27.98, 5.155),
            (38.85, -22.94, 5.90), (38.85, -20.34, 5.90),
        ];
        for &(x, z, y) in route.iter().skip(1).chain(route.iter().rev().skip(1)) {
            let (_, at) = walk(&mut r, &mut seq, [x, z], 345, false);
            assert!((at.x - x).abs() < 0.39 && (at.z - z).abs() < 0.39 && (at.y - y).abs() < 0.18,
                    "missed treehouse waypoint {x}, {z} at {at:?}");
        }
    }

    #[test]
    fn skybridge_keeps_guests_on_the_boards_and_the_clearing_open_below() {
        let mut r = room();
        let mut seq = 1;
        stand(&mut r, [38.85, 5.2, -28.85]);
        let (_, rail) = walk(&mut r, &mut seq, [42., -28.85], 100, false);
        assert!(rail.x > 39.2 && rail.x < 39.8 && rail.y > 5., "rail {rail:?}");
        stand(&mut r, [36., 0.58, -28.85]);
        let (_, below) = walk(&mut r, &mut seq, [41.5, -28.85], 205, false);
        assert!(below.x > 41.1 && below.y < 0.9, "below {below:?}");
    }

    const GROTTO: [f32; 2] = [-39.5, -63.6];
    const GROTTO_FACING: f32 = 42.0;

    #[test]
    fn one_walks_into_the_ice_grotto_by_its_mouth_and_out_again() {
        let mut r = room();
        let out = polar(GROTTO, GROTTO_FACING, 5.6);
        stand(&mut r, [out[0], 0.6, out[1]]);
        let mut seq = 1;
        let (highest, end) = walk(&mut r, &mut seq, [GROTTO[0] + 0.3, GROTTO[1] + 0.3], 50 * 6, false);
        let inside = ((end.x - GROTTO[0]).powi(2) + (end.z - GROTTO[1]).powi(2)).sqrt();
        assert!(inside < 1.0, "did not get into the chamber: {inside:.2} m from its middle, at {end:?}");
        assert!(highest < 0.9, "climbed onto something on the way in: body up to {highest}");
        let (_, back) = walk(&mut r, &mut seq, out, 50 * 6, false);
        let d = ((back.x - out[0]).powi(2) + (back.z - out[1]).powi(2)).sqrt();
        assert!(d < 0.6, "stuck on the way out: {back:?}");
    }

    #[test]
    fn the_grotto_low_passage_is_too_low_to_walk_or_crouch_through() {
        // Its far side's passage is 0.8 m high: for crawling (2.25's crawl), not for the stock walk or crouch.
        let back = GROTTO_FACING + 146.25;
        for crouch in [false, true] {
            let mut r = room();
            stand(&mut r, [GROTTO[0], 0.6, GROTTO[1]]);
            let mut seq = 1;
            let (_, end) = walk(&mut r, &mut seq, polar(GROTTO, back, 6.0), 50 * 6, crouch);
            let d = ((end.x - GROTTO[0]).powi(2) + (end.z - GROTTO[1]).powi(2)).sqrt();
            assert!(d < 3.0, "got out through the low passage (crouch {crouch}): {end:?}");
        }
    }

    #[test]
    fn one_walks_into_the_orangery_by_its_door_to_the_lemon_tree() {
        let mut r = room();
        stand(&mut r, [-14.6, 0.6, 3.5]);
        let mut seq = 1;
        let (highest, end) = walk(&mut r, &mut seq, [-19.3, 3.5], 50 * 6, false);
        assert!(end.x < -18.8 && (end.z - 3.5).abs() < 0.5, "did not get in to the tub: {end:?}");
        assert!(highest < 0.9, "climbed onto something: body up to {highest}");
    }

    fn bell(r: &Room) -> usize {
        r.map.props.iter().position(|p| p.kind == "bell").expect("the belfry's bell")
    }
    fn bell_angle(r: &Room, i: usize) -> f32 {
        let h = r.map.hinges.iter().find(|h| h.prop == i).unwrap();
        let body = &r.physics.bodies[r.props[i].body];
        twist_angle(*body.rotation() * r.props[i].home.rotation.inverse(), Vector::from_array(h.axis).normalize()).to_degrees()
    }

    #[test]
    fn one_walks_up_the_knoll_into_the_bell_and_it_swings_on_its_pin_and_settles() {
        let mut r = room();
        let i = bell(&r);
        let h = r.map.hinges.iter().find(|h| h.prop == i).unwrap().clone();
        stand(&mut r, [-24.0, 0.6, -67.0]);
        let mut seq = 1;
        let mut widest: f32 = 0.;
        let mut highest: f32 = -9.;
        for _ in 0..4 {
            let (hi, _) = walk(&mut r, &mut seq, [-24.0, -62.4], 50 * 2, false);
            highest = highest.max(hi);
            let (hi, _) = walk(&mut r, &mut seq, [-24.0, -64.6], 50, false);
            highest = highest.max(hi);
            widest = widest.max(bell_angle(&r, i).abs());
        }
        for _ in 0..50 * 2 {
            r.step();
            widest = widest.max(bell_angle(&r, i).abs());
        }
        assert!(highest > 1.3, "did not get up the knoll: body at most {highest}");
        assert!(widest > 4., "walking into the bell swung it only {widest} degrees");
        assert!(widest <= 70.5, "past its range: {widest}");
        let pin = r.map.point(h.anchor);
        let arm = r.physics.bodies[r.props[i].body].translation() - pin;
        assert!((arm.length() - 0.4).abs() < 0.02, "off its pin: {}", arm.length());
    }

    #[test]
    fn a_knock_swings_the_bell_within_its_range_and_it_comes_to_rest() {
        let mut r = room();
        let i = bell(&r);
        let at = r.physics.bodies[r.props[i].body].translation();
        // A hard ball's worth, side-on (a 0.25 kg lump at 14 m/s), then a shove ten times that.
        for push in [3.5f32, 35.] {
            let h = r.map.hinges.iter().find(|h| h.prop == i).unwrap();
            let across = Vector::from_array(h.axis).normalize().cross(Vector::Y);
            r.physics.bodies[r.props[i].body].apply_impulse_at_point(across * push, at - Vector::Y * 0.2, true);
            let mut widest: f32 = 0.;
            for _ in 0..50 * 3 {
                r.step();
                let a = bell_angle(&r, i);
                widest = widest.max(a.abs());
                assert!(a.abs() <= 70.5, "past its range: {a}");
            }
            assert!(widest > if push < 10. { 1.5 } else { 20. }, "a knock of {push} swung it {widest} degrees");
        }
        for _ in 0..50 * 40 {
            r.step();
        }
        let a = bell_angle(&r, i);
        assert!(a.abs() < 3., "still swinging {a} degrees after 40 s");
    }
}
