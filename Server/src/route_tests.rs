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
    }
    #[test]
    fn a_passenger_throws_a_snowball_from_the_moving_train_and_rings_a_board() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let track = Track::new(&map);
        let mut r = Room::new("route".into(), map.clone(), 1).unwrap();
        r.open = true;
        r.join(1, "rider".into()).unwrap();
        r.join(2, "walker".into()).unwrap();
        // Seated in the first coach (berth 1, the right-hand bench), the train running at cruise toward the boards.
        let (s, side, up) = TARGETS[1];
        r.activities.progress = s + 5.30 - 14.;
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
        r.activities.speed = 4.6;
        r.activities.direction = 1;
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
        let before = r.activities.route.hits;
        let mut thrown = 0;
        let mut seq = 1;
        // Throws when the board is about 7 m ahead and to the side, aiming at where it will be (the train's speed is added).
        for _ in 0..crate::ticks(6.) {
            let board = r.map.point(beside(&track, s, side, up).to_array());
            let eye = r.eye(&r.players[&1]);
            let to = board - eye;
            let ahead = to.length();
            seq += 1;
            let lead = Vector::new(to.x, 0., to.z).normalize();
            let heading = (track.at(r.activities.progress + 0.55) - track.at(r.activities.progress - 0.55)).normalize();
            // Aim off by the train's own motion over the flight time.
            // The throw that meets the board: w = to/T - train + g T/2 up, with |w| the throw's speed.
            let mut time = ahead / 12.5;
            let mut aim = to;
            for _ in 0..20 {
                aim = to / time - heading * r.activities.speed + Vector::Y * (9.81 * time / 2.);
                time *= aim.length() / 12.5;
            }
            let _ = lead;
            let pitch = (-aim.y).atan2((aim.x * aim.x + aim.z * aim.z).sqrt()).to_degrees();
            if !aim.is_finite() || pitch.abs() > 80. {
                r.step();
                continue;
            }
            r.input(1, Input { seq, yaw: aim.x.atan2(aim.z).to_degrees(), pitch: (-aim.y).atan2((aim.x * aim.x + aim.z * aim.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
            if thrown < 3 && ahead < 7.5 && r.activities.route.hits == before {
                match r.action(1, Action::Property { key: "StarlightCabaret.route.balls".into(), expected: Value::Null, value: json!(1) }) {
                    Ok(()) => thrown += 1,
                    Err(e) => eprintln!("throw refused at {ahead:.1} m: {e}"),
                }
            }
            r.step();
        }
        eprintln!("eye {:?} progress {}", r.eye(&r.players[&1]), r.activities.progress);
        assert!(thrown >= 1, "a seated passenger may throw");
        assert!(r.activities.route.hits > before, "a board was rung from the train ({thrown} thrown)");
        assert_eq!(
            r.action(2, Action::Property { key: "StarlightCabaret.route.balls".into(), expected: Value::Null, value: json!(1) }),
            Err("not_aboard".into()),
            "one on foot packs snow from the ground as ever"
        );
    }
}
