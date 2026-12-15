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

/// (For the checks of the drifts.) The drifts as the client draws them and the server's map has them: let down to the plain
/// under the places off the paths (Mod/Places/places.json "flat"; Server/export_map.py, Mod/Places.cs Places.Flatten).
#[cfg(test)]
pub(crate) fn places_flat(v: [f32; 3]) -> [f32; 3] {
    static FLAT: std::sync::OnceLock<Value> = std::sync::OnceLock::new();
    let flat = FLAT.get_or_init(|| serde_json::from_slice::<Value>(include_bytes!("../../Mod/Places/places.json")).unwrap()["flat"].clone());
    let mut out = v;
    for f in flat.as_array().into_iter().flatten() {
        let g = f["ground"].as_f64().unwrap() as f32;
        if out[1] <= g {
            continue;
        }
        let a = (f["facing"].as_f64().unwrap() as f32).to_radians();
        let (c, s) = (a.cos(), a.sin());
        let (cx, cz) = (f["centre"][0].as_f64().unwrap() as f32, f["centre"][1].as_f64().unwrap() as f32);
        let (hx, hz, band) = (f["half"][0].as_f64().unwrap() as f32, f["half"][1].as_f64().unwrap() as f32, f["band"].as_f64().unwrap() as f32);
        let lx = (out[0] - cx) * c + (out[2] - cz) * s;
        let lz = -(out[0] - cx) * s + (out[2] - cz) * c;
        let d = (lx.abs() - hx).max(lz.abs() - hz).max(0.);
        if d >= band {
            continue;
        }
        let k = d / band;
        let k = k * k * (3. - 2. * k);
        out[1] = g + (out[1] - g) * k;
    }
    out
}

#[cfg(test)]
mod hinge_tests {
    use super::*;

    fn door_room(hinge: Hinge, position: [f32; 3], size: [f32; 3], mass: f32) -> (Room, usize) {
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        map.quest = None;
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
