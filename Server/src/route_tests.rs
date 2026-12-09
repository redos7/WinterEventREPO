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
}
