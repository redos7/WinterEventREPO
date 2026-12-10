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
