// The route's bell boards in the world (2.25, route.rs): solid, and a snowball thrown at one rings it.
#[cfg(test)]
mod route_regression {
    use super::*;
    use crate::activities::Track;
    use crate::route::{TARGETS, beside};
    #[test]
    fn a_snowball_thrown_at_a_bell_board_bursts_on_it_and_rings_it() {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        let plain = Map::read(&serde_json::to_vec(&map).unwrap()).unwrap();
        let track = Track::new(&plain);
        let (s, side, up) = TARGETS[0];
        let board = beside(&track, s, side, up);
        // The thrower stands on the ground three metres out from the board, away from the line.
        let stand = beside(&track, s, side - 3., 0.);
        map["arrivals"][0] = json!([stand.x, stand.y + 0.6, stand.z]);
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut r = Room::new("route".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "thrower".into()).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let lump = r.physics.bodies[r.props[r.snow.lumps[ball].prop].body].translation();
        let to = lump - r.eye(&r.players[&1]);
        r.input(1, Input { seq: 1, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop: r.snow.lumps[ball].prop, point: None }).unwrap();
        let target = r.map.point(board.to_array());
        for seq in 2..40 {
            let to = target - r.eye(&r.players[&1]);
            r.input(1, Input { seq, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees() - 4., ..Default::default() }).unwrap();
            r.step();
        }
        let before = r.activities.route.hits;
        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
        for _ in 0..(3 * TICK_HZ) {
            r.step();
        }
        assert_eq!(r.activities.route.hits, before + 1, "the board was rung once (thrower eye {:?}, board at {:?})", r.eye(&r.players[&1]), target);
        assert!(r.activities.route.rings[0] != 0);
        let props = r.activities.properties(r.tick);
        assert_eq!(props["StarlightCabaret.route.hits"], json!(before + 1));
        assert_eq!(r.activities.route.coins, 0, "rung from the ground: no coin");
    }
    /// A room with player 1 seated in berth 1 (the first coach, the right-hand bench, toward the rear crate) and player 2
    /// standing about, the train put at `progress`, standing.
    fn seated(progress: f32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let held = map.clone();
        let track = Track::new(&held);
        let mut r = Room::new("route".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "rider".into()).unwrap();
        r.join(2, "walker".into()).unwrap();
        r.activities.progress = progress;
        r.activities.speed = 0.;
        r.activities.direction = 0;
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let car = r.map.point((track.at(r.activities.progress - 5.30) + Vector::Y * 1.3).to_array());
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(car + Vector::new(0., 0.2, 0.), true);
        r.action(1, Action::Board { berth: 1 }).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        r
    }
    fn look(r: &mut Room, actor: i32, seq: u32, at: Vector) {
        let to = at - r.eye(&r.players[&actor]);
        if !to.is_finite() || to.length() < 1e-3 {
            return;
        }
        r.input(actor, Input { seq, yaw: to.x.atan2(to.z).to_degrees(), pitch: (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
    }
    fn prop_at(r: &Room, prop: usize) -> Vector {
        r.physics.bodies[r.props[prop].body].translation()
    }
    /// Packs a ball out of the crate (use key) and takes it in hand (stock grab): the ball's prop.
    fn pack_and_take(r: &mut Room, seq: &mut u32) -> usize {
        r.action(1, Action::SnowMake).unwrap();
        let (lump, car, _, _) = *r.activities.route.crated.last().expect("a ball lies on the crate");
        assert_eq!(car, 0, "on the rider's own coach");
        let prop = r.snow.lumps[lump].prop;
        assert!(r.physics.bodies[r.props[prop].body].is_kinematic(), "it lies on the crate, riding with the coach");
        for _ in 0..3 {
            *seq += 1;
            let at = prop_at(r, prop);
            look(r, 1, *seq, at);
            r.step();
        }
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        r.step();
        assert!(r.activities.route.crated.iter().all(|c| c.0 != lump) && r.physics.bodies[r.props[prop].body].is_dynamic(), "taken from the crate");
        prop
    }
    #[test]
    fn a_seated_passenger_packs_snow_from_the_crate_takes_it_and_rings_a_bell_from_the_moving_train_for_a_coin() {
        let (s, side, up) = TARGETS[1];
        let mut r = seated(s + 5.30 - 16.);
        let held = r.map.clone();
        let track = Track::new(&held);
        let mut seq = 1;
        // On foot away from the train there is no crate: the ground's own rule (no snow on the platform).
        assert!(r.action(2, Action::SnowMake).is_err_and(|e| e != "busy"));
        r.activities.speed = 4.6;
        r.activities.direction = 1;
        r.step();
        let ball = pack_and_take(&mut r, &mut seq);
        // Held, it goes with the train.
        for _ in 0..crate::ticks(0.4) {
            seq += 1;
            let at = prop_at(&r, ball) + Vector::Y * 0.3;
            look(&mut r, 1, seq, at);
            r.step();
        }
        let v = r.physics.bodies[r.props[ball].body].linvel();
        assert!(v.length() > 3., "carried along at the train's pace: {v:?}");
        let before = r.activities.route.hits;
        let mut thrown = false;
        let pace = throw_pace(r.physics.bodies[r.props[ball].body].mass(), 1.);
        for _ in 0..crate::ticks(6.) {
            let board = r.map.point(beside(&track, s, side, up).to_array());
            let from = prop_at(&r, ball);
            let to = board - from;
            let heading = (track.at(r.activities.progress - 5.30 + 0.55) - track.at(r.activities.progress - 5.30 - 0.55)).normalize();
            let mut time = to.length() / pace;
            let mut aim = to;
            for _ in 0..20 {
                aim = to / time - heading * r.activities.speed + Vector::Y * (9.81 * time / 2.);
                time *= aim.length() / pace;
            }
            seq += 1;
            let eye = r.eye(&r.players[&1]);
            look(&mut r, 1, seq, eye + aim);
            if !thrown && to.length() < 7.5 {
                r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
                thrown = true;
            }
            r.step();
        }
        assert!(thrown);
        assert!(r.activities.route.hits > before, "a board was rung from the train");
        assert_eq!((r.activities.route.coins, r.activities.route.coin_by, r.activities.route.balls), (1, 1, 1), "and the thrower has a coin for it");
        assert_eq!(r.quest.scores.get(&1).map_or(0, |s| s.coins), 1, "paid as the estate's coins are");
        // The crate gives no more than three at once, and lets a ball lie only so long.
        let mut made = 0;
        for _ in 0..5 {
            for _ in 0..(SNOW_MAKE_TICKS + 1) {
                r.step();
            }
            if r.action(1, Action::SnowMake).is_ok() {
                made += 1;
            }
        }
        assert_eq!(made, 3, "three balls on a crate at most");
        for _ in 0..crate::ticks((crate::route::CRATE_KEEP + 1.) as f64) {
            r.step();
        }
        assert!(r.activities.route.crated.is_empty(), "untaken, they fall back into the snow");
    }
    #[test]
    fn a_seated_passenger_draws_the_cord_by_its_handle_and_the_whistle_blows() {
        let mut r = seated(60.);
        r.activities.speed = 4.6;
        r.activities.direction = 1;
        r.step();
        let cord = r.map.props.iter().position(|p| p.kind == "route_cord").unwrap();
        let rest = prop_at(&r, cord);
        let mut seq = 1;
        for _ in 0..3 {
            seq += 1;
            let at = prop_at(&r, cord);
            look(&mut r, 1, seq, at);
            r.step();
        }
        r.action(1, Action::PropGrab { prop: cord, point: None }).unwrap();
        assert_eq!(r.activities.route.whistle, 0);
        // The hand drawn down and toward oneself.
        for _ in 0..crate::ticks(0.8) {
            seq += 1;
            let handle = prop_at(&r, cord);
            look(&mut r, 1, seq, handle - Vector::Y * 0.6);
            r.step();
        }
        assert!(r.activities.route.whistle != 0 && r.activities.route.whistled_by == 1, "the whistle blew");
        let drawn = r.activities.route.cord[0];
        assert!(Vector::from_array(drawn).length() <= crate::route::CORD_GIVE + 1e-3, "the cord gives only so far: {drawn:?}");
        r.action(1, Action::PropRelease).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let back = Vector::from_array(r.activities.route.cord[0]).length();
        assert!(back < 0.02, "let go, it swings back ({back:.3} m; rest was {rest:?})");
    }
    #[test]
    fn the_mail_bag_is_taken_off_its_hook_by_hand_from_a_passing_coach_and_hung_again_later() {
        let (s, _, _) = crate::route::MAIL;
        let mut r = seated(s + 5.30 - 3.);
        r.activities.speed = 1.5;
        r.activities.direction = 1;
        let bag = r.map.props.iter().position(|p| p.kind == "route_mail").unwrap();
        let mut seq = 1;
        let mut taken = false;
        let held = r.map.clone();
        let track = Track::new(&held);
        for _ in 0..crate::ticks(4.) {
            seq += 1;
            // Reached for, then drawn into the coach.
            let at = if taken { r.map.point((track.at(r.activities.progress - 5.30) + Vector::Y * 1.9).to_array()) } else { prop_at(&r, bag) };
            look(&mut r, 1, seq, at);
            if !taken && r.action(1, Action::PropGrab { prop: bag, point: None }).is_ok() {
                taken = true;
            }
            r.step();
        }
        assert!(taken, "within reach as the coach passes");
        assert_eq!((r.activities.route.mail_by, r.activities.route.mails), (1, 1));
        assert!(r.physics.bodies[r.props[bag].body].is_dynamic());
        let eye = r.eye(&r.players[&1]);
        assert!(prop_at(&r, bag).distance(eye) < 3., "in the passenger's hands, going with the coach");
        r.action(1, Action::PropRelease).unwrap();
        for _ in 0..crate::ticks((crate::route::MAIL_REHANG + 1.5) as f64) {
            r.step();
        }
        assert_eq!(r.activities.route.mail, 0, "hung again");
        let held = r.map.clone();
        let track = Track::new(&held);
        let (s, side, up) = crate::route::MAIL;
        assert!(prop_at(&r, bag).distance(r.map.point(beside(&track, s, side, up).to_array())) < 0.05);
    }
}

// 2.25 route pass 3: how hard a bell is to ring from the moving train — the exact lead (gravity, the ball's own drag,
// the hand's place, the coach's pace) and people who lead it roughly. A measurement (ignored) and a short check.
#[cfg(test)]
mod route_aim {
    use super::*;
    use crate::activities::Track;
    use crate::route::{TARGETS, beside};

    pub(crate) struct Rng(pub u64);
    impl Rng {
        pub fn u(&mut self) -> f32 {
            self.0 = self.0.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
            ((self.0 >> 40) as f32 + 0.5) / (1u64 << 24) as f32
        }
        pub fn n(&mut self) -> f32 {
            let (a, b) = (self.u(), self.u());
            (-2. * a.ln()).sqrt() * (std::f32::consts::TAU * b).cos()
        }
    }
    /// A ball's flight as the world steps it (gravity, then the round body's free damping 0.2): the point nearest `board`.
    pub(crate) fn nearest(from: Vector, v0: Vector, board: Vector) -> (f32, Vector, f32) {
        let dt = 1. / TICK_HZ as f32;
        let (mut p, mut v) = (from, v0);
        let mut best = (f32::INFINITY, from, 0.);
        for i in 1..250 {
            v += Vector::Y * (-9.81 * dt);
            v *= 1. / (1. + 0.2 * dt);
            p += v * dt;
            let d = p.distance(board);
            if d < best.0 {
                best = (d, p, i as f32 * dt);
            } else if d > best.0 + 2. {
                break;
            }
        }
        best
    }
    /// The way to throw from `from` (the ball in hand) at `pace`, carried at `carry`, to meet `board`.
    pub(crate) fn lead(from: Vector, carry: Vector, pace: f32, board: Vector) -> Vector {
        let mut aim = board;
        for _ in 0..40 {
            let way = (aim - from).normalize();
            let (_, at, _) = nearest(from, way * pace + carry, board);
            aim += board - at;
        }
        (aim - from).normalize()
    }
    fn rider(berth: usize, progress: f32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let held = map.clone();
        let track = Track::new(&held);
        let mut r = Room::new("route".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "rider".into()).unwrap();
        r.activities.progress = progress;
        r.activities.speed = 0.;
        r.activities.direction = 0;
        r.step();
        let car = r.map.point((track.at(r.activities.progress - 5.30) + Vector::Y * 1.3).to_array());
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(car + Vector::new(0., 0.2, 0.), true);
        r.action(1, Action::Board { berth }).unwrap();
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
        r.activities.speed = 4.6;
        r.activities.direction = 1;
        r
    }
    fn look(r: &mut Room, seq: u32, way: Vector) {
        r.input(1, Input { seq, yaw: way.x.atan2(way.z).to_degrees(), pitch: (-way.y).atan2((way.x * way.x + way.z * way.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
    }
    /// How a person misjudges: the lead (and drop) he gives as a share of the true one, his hand's scatter (degrees),
    /// and how many ticks after he aimed the world throws (his ping).
    #[derive(Clone, Copy)]
    pub(crate) struct Hand { pub lead: f32, pub scatter: f32, pub late: u32 }
    /// One throw from berth `berth` at board `target`, let go when the board is `release` m from the eye.
    /// Returns (rang, the flight's nearest pass to the board's centre as the world would have it).
    pub(crate) fn one(berth: usize, target: usize, release: f32, hand: Hand, rng: &mut Rng) -> (bool, f32) {
        let (s, side, up) = TARGETS[target];
        let mut r = rider(berth, s + 5.30 - 20.);
        let held = r.map.clone();
        let track = Track::new(&held);
        let board = r.map.point(beside(&track, s, side, up).to_array());
        let mut seq = 1;
        r.action(1, Action::SnowMake).unwrap();
        let (lump, _, _, _) = *r.activities.route.crated.last().expect("a ball lies on the crate");
        let ball = r.snow.lumps[lump].prop;
        for _ in 0..3 {
            seq += 1;
            let to = r.physics.bodies[r.props[ball].body].translation() - r.eye(&r.players[&1]);
            look(&mut r, seq, to.normalize());
            r.step();
        }
        r.action(1, Action::PropGrab { prop: ball, point: None }).unwrap();
        let pace = throw_pace(r.physics.bodies[r.props[ball].body].mass(), 1.);
        let before = r.activities.route.hits;
        let (mut aimed, mut thrown, mut miss) = (None::<(Vector, u32)>, false, f32::NAN);
        // A person turns from the crate to the line at a quick mouse's 300 degrees a second (the ball swings round with
        // the hold, as the stock grabber's does), not in one tick.
        let mut facing = (r.physics.bodies[r.props[ball].body].translation() - r.eye(&r.players[&1])).normalize();
        let mut turn = |r: &mut Room, seq: u32, want: Vector| {
            let step = 6f32.to_radians();
            let angle = facing.angle_between(want);
            facing = if angle <= step { want } else { facing.lerp(want, step / angle).normalize() };
            look(r, seq, facing);
        };
        for t in 0..crate::ticks(9.) as u32 {
            seq += 1;
            let eye = r.eye(&r.players[&1]);
            let from = r.physics.bodies[r.props[ball].body].translation();
            let cs = r.activities.progress - 5.30;
            let heading = (track.at(cs + 0.55) - track.at(cs - 0.55)).normalize();
            let carry = heading * r.activities.speed;
            if aimed.is_none() && (board - eye).length() < release && (board - eye).dot(heading) > 0. {
                // Thrown from behind the eye, the world lets it go from the hand in front (route_world.rs route_thrown).
                let mut start = from;
                let mut way = lead(start, carry, pace, board);
                for _ in 0..4 {
                    if (from - eye).dot(way) < 0.35 {
                        start = eye + way * crate::route::HAND_REACH - Vector::Y * 0.12;
                        way = lead(start, carry, pace, board);
                    }
                }
                let from = start;
                let naive = (board - from).normalize();
                let mut way_h = (naive + (way - naive) * hand.lead).normalize();
                let (dy, dp) = (rng.n() * hand.scatter, rng.n() * hand.scatter);
                way_h = Rotation::from_rotation_y(dy.to_radians()) * way_h;
                let flat = Vector::new(way_h.x, 0., way_h.z).length();
                let pitch = way_h.y.atan2(flat) + dp.to_radians();
                way_h = Vector::new(way_h.x / flat * pitch.cos(), pitch.sin(), way_h.z / flat * pitch.cos());
                aimed = Some((way_h, t));
                if std::env::var("RED_AIM_GEO").is_ok() {
                    // The board's face across the line, seen from the eye: its width foreshortened, and the lead.
                    let normal = crate::route::board_normal(&track, target);
                    let to = board - eye;
                    let across = (to.normalize().dot(normal)).abs();
                    let wide = 2. * (crate::route::BOARD[0] * across.max(0.05)).atan2(to.length()).to_degrees();
                    let high = 2. * crate::route::BOARD[1].atan2(to.length()).to_degrees();
                    eprintln!("GEO board {target} berth {berth} release {release}: {:.1} m, face {wide:.1}x{high:.1} deg, lead {:.1} deg, flight {:.2} s",
                        to.length(), way.angle_between(naive).to_degrees(), nearest(from, way * pace + carry, board).2);
                }
            }
            match aimed {
                Some((way, at)) if !thrown => {
                    look(&mut r, seq, way);
                    if t >= at + hand.late {
                        let mut from = r.physics.bodies[r.props[ball].body].translation();
                        let eye = r.eye(&r.players[&1]);
                        if (from - eye).dot(way) < 0.35 {
                            from = eye + way * crate::route::HAND_REACH - Vector::Y * 0.12;
                        }
                        miss = nearest(from, way * pace + carry, board).0;
                        if std::env::var("RED_AIM_LOCAL").is_ok() {
                            let cs = r.activities.progress - 5.30;
                            let q = track.frame(cs).inverse();
                            let o = r.map.point(track.at(cs).to_array());
                            eprintln!("THROW t {t} ball coach-local {:.2?} eye {:.2?} way {:.2?}", (q * (from - o)).to_array(), (q * (r.eye(&r.players[&1]) - o)).to_array(), (q * way).to_array());
                        }
                        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
                        thrown = true;
                    }
                }
                None => turn(&mut r, seq, (board - eye).normalize()),
                _ => {}
            }
            r.step();
            if thrown && std::env::var("RED_AIM_GEO").is_ok() {
                let at = r.physics.bodies[r.props[ball].body].translation();
                let v = r.physics.bodies[r.props[ball].body].linvel();
                if std::env::var("RED_AIM_LOCAL").is_ok() {
                    let cs = r.activities.progress - 5.30;
                    let local = track.frame(cs).inverse() * (at - r.map.point(track.at(cs).to_array()));
                    eprintln!("LOCAL t {t} coach-local {:.2?} speed {:.1}", local.to_array(), v.length());
                }
                if at.distance(board) < 1.5 {
                    eprintln!("FLY t {t} at {:.2} m from the board, rel {:.2?} v {:.1?}", at.distance(board), (at - board).to_array(), v.to_array());
                }
            }
            if thrown && r.activities.route.hits > before {
                break;
            }
        }
        if std::env::var("RED_AIM_GEO").is_ok() && r.activities.route.hits == before {
            eprintln!("MISS board {target} berth {berth} release {release}: nearest pass {miss:.2} m");
        }
        (r.activities.route.hits > before, miss)
    }
    /// Things put down on the floor of a moving coach (the mail bag, a snowball, a cord handle's kind of box) stay where
    /// they lie in it through 30 s at cruise, curves and the speeding up included: how far each drifts in the coach.
    pub(crate) fn drift_in_the_coach(start: f32, seconds: f32) -> Vec<(String, f32, f32)> {
        let mut r = rider(0, start);
        let held = r.map.clone();
        let track = Track::new(&held);
        r.activities.speed = 0.;
        let first = r.map.props.iter().position(|p| p.kind == "route_mail").unwrap();
        let now = crate::activities::Activities::clock(r.tick);
        (r.activities.route.mail, r.activities.route.mail_held) = (now, now);
        r.physics.bodies[r.props[first].body].set_body_type(RigidBodyType::Dynamic, true);
        // A ball packed out of the crate and let go on the floor.
        r.action(1, Action::SnowMake).unwrap();
        let (lump, _, _, _) = *r.activities.route.crated.last().unwrap();
        let ball = r.snow.lumps[lump].prop;
        r.activities.route.crated.clear();
        r.physics.bodies[r.props[ball].body].set_body_type(RigidBodyType::Dynamic, true);
        let floor = 0.94 + 0.15;
        let things = [("mail bag", first, [-0.1, floor + 0.27, 0.9]), ("snowball", ball, [0.15, floor + 0.12, -0.6])];
        let frame = |r: &Room| {
            let cs = r.activities.progress - 5.30;
            (r.map.point(track.at(cs).to_array()), track.frame(cs))
        };
        let (o, q) = frame(&r);
        for (_, prop, local) in things {
            let b = &mut r.physics.bodies[r.props[prop].body];
            b.set_position(Pose::from_parts(o + q * Vector::from_array(local), q), true);
            b.set_linvel(Vector::ZERO, true);
        }
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let local_of = |r: &Room, prop: usize| {
            let (o, q) = frame(r);
            q.inverse() * (r.physics.bodies[r.props[prop].body].translation() - o)
        };
        let rest: Vec<Vector> = things.iter().map(|(_, p, _)| local_of(&r, *p)).collect();
        r.activities.speed = 0.;
        r.activities.direction = 1;
        let mut worst = vec![0f32; things.len()];
        for _ in 0..crate::ticks(seconds as f64) {
            r.activities.route.mail_held = crate::activities::Activities::clock(r.tick);
            r.step();
            for (k, (_, p, _)) in things.iter().enumerate() {
                worst[k] = worst[k].max((local_of(&r, *p) - rest[k]).length());
            }
            if std::env::var("RED_DRIFT_TRACE").is_ok() && r.tick % 25 == 0 {
                let b = &r.physics.bodies[r.props[ball].body];
                eprintln!("DT tick {} speed {:.2} ball local {:.2?} type {:?} lump {:?} bag local {:.2?}", r.tick, r.activities.speed, local_of(&r, ball).to_array(), b.body_type(), r.snow.lumps[lump].state, local_of(&r, first).to_array());
            }
        }
        things.iter().enumerate().map(|(k, (n, p, _))| (n.to_string(), worst[k], (local_of(&r, *p) - rest[k]).length())).collect()
    }
    #[test]
    fn a_bag_and_a_snowball_put_down_in_the_moving_coach_stay_where_they_lie() {
        for (name, worst, _) in drift_in_the_coach(150., 30.) {
            assert!(worst < 0.03, "{name} moved {worst:.3} m in the coach in 30 s (speeding up, curves)");
        }
    }
    #[test]
    #[ignore]
    fn measure_things_lying_in_the_moving_coach() {
        for start in [20., 90., 160., 200.] {
            for (name, worst, end) in drift_in_the_coach(start, 30.) {
                eprintln!("DRIFT from s {start}: {name} moved up to {:.3} m in the coach, {:.3} m at the end", worst, end);
            }
        }
    }
    /// A correctly led throw from any seat of the coach rings any board; a throw at the board itself (no lead) never does.
    #[test]
    fn a_led_throw_from_any_seat_rings_each_board_and_an_unled_one_does_not() {
        let mut rng = Rng(11);
        let (mut led, mut plain) = (0, 0);
        for target in 0..4 {
            for berth in 0..4 {
                led += one(berth, target, 10., Hand { lead: 1., scatter: 0., late: 0 }, &mut rng).0 as i32;
            }
            plain += one(target % 4, target, 10., Hand { lead: 0., scatter: 0., late: 0 }, &mut rng).0 as i32;
        }
        assert!(led >= 15, "led throws rang {led} of 16");
        assert_eq!(plain, 0, "a ball thrown straight at a board from the moving train passes behind it");
    }
    /// The bells from the four berths of the first coach at each board, for the hands below; prints the rates.
    #[test]
    #[ignore]
    fn measure_bell_rates_for_exact_and_human_hands() {
        let hands = [
            ("exact", Hand { lead: 1., scatter: 0., late: 0 }),
            ("exact, 60 ms late", Hand { lead: 1., scatter: 0., late: 3 }),
            ("practised", Hand { lead: 1., scatter: 0.8, late: 3 }),
            ("practised, lead off 15 %", Hand { lead: 0.85, scatter: 0.8, late: 3 }),
            ("first time, lead off 30 %", Hand { lead: 0.7, scatter: 1.6, late: 3 }),
            ("first time, lead over 30 %", Hand { lead: 1.3, scatter: 1.6, late: 3 }),
            ("no lead", Hand { lead: 0., scatter: 0.8, late: 3 }),
        ];
        let filter = std::env::var("RED_AIM").unwrap_or_default();
        for (name, hand) in hands {
            if !filter.is_empty() && !name.starts_with(&filter) {
                continue;
            }
            let mut rng = Rng(7);
            let (mut hits, mut n, mut misses) = (0, 0, Vec::new());
            for target in 0..4 {
                for berth in 0..4 {
                    for release in [7., 10., 13.] {
                        if let Ok(one_case) = std::env::var("RED_AIM_ONE") {
                            if one_case != format!("{target},{berth},{release}") {
                                continue;
                            }
                        }
                        let (rang, miss) = one(berth, target, release, hand, &mut rng);
                        n += 1;
                        hits += rang as i32;
                        misses.push(miss);
                    }
                }
            }
            misses.sort_by(f32::total_cmp);
            eprintln!("AIM {name}: {hits}/{n} rang; predicted nearest pass median {:.2} m p90 {:.2} m", misses[n / 2], misses[n * 9 / 10]);
        }
    }
}
