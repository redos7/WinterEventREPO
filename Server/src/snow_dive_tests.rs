#[cfg(test)]
mod snow_dive_tests {
    use super::*;

    // Run north on the open snow west of the trestle. Only the initial placement
    // is synthetic. The motor, Q edge, tumble body and snow all run in Room::step.
    fn approach(radius: f32, sprint: bool, tumble: bool) {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!([-40., 0.6, -48.]);
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut room = Room::new("snow dive".into(), map, 1).unwrap();
        room.open = true;
        room.join(1, "runner".into()).unwrap();
        let ball = room.snow_take().unwrap();
        room.snow_size(ball, radius);
        room.snow_loose(ball, Vector::ZERO);
        let body = room.snow_body(ball);
        let spot = room.map.point([-40., -0.31 + radius + 0.01, -43.]);
        room.physics.bodies[body].set_translation(spot, true);
        for _ in 0..crate::ticks(2.) {
            room.step();
        }
        let at = room.physics.bodies[body].translation();
        let runner = room.players[&1].body;
        let serial = room.snow.serial;
        let mut seq = 0;
        let mut step = |room: &mut Room, q| {
            seq += 1;
            room.input(1, Input { seq, direction: [0., 1.], sprint, tumble: q, ..Default::default() }).unwrap();
            room.step();
        };
        let gap = |room: &Room| at.z - radius - room.physics.bodies[runner].translation().z;
        // A walking tumble has less momentum. Start it closer so it actually
        // touches the heaviest lump before it rolls to a stop.
        let from = if sprint { 0.75 } else { 0.38 };
        for _ in 0..crate::ticks(4.) {
            if gap(&room) < from {
                break;
            }
            step(&mut room, false);
        }
        assert!((from - 0.12..from).contains(&gap(&room)), "runner reached the approach");
        assert_eq!(room.players[&1].motor.sprinting(), sprint);
        assert_eq!(room.snow.lumps[ball].state, LumpState::Loose);
        assert!(room.physics.bodies[body].linvel().length() < 0.05);
        step(&mut room, tumble);
        assert_eq!(room.players[&1].tumble.is_some(), tumble);
        assert_eq!(room.snow.serial, serial, "Q alone cannot break a distant lump");
        let mut touched = false;
        for _ in 0..crate::ticks(0.65) {
            step(&mut room, false);
            if room.snow.serial != serial {
                break;
            }
            let center = room.physics.bodies[body].translation();
            touched |= center.distance(at) > 0.01 || room.physics.intersect_shape(
                Pose::from_translation(center),
                &SharedShape::ball(room.snow.lumps[ball].shaped + 0.021),
                QueryFilter::default(),
            ).any(|(h, _)| h == room.players[&1].collider);
        }
        if sprint && tumble {
            assert_eq!(room.snow.serial, serial + 1, "{radius} m must burst on impact, touched={touched}");
            let burst = room.snow.puffs.last().unwrap();
            assert!(burst.kind > 0 && (burst.size - radius).abs() < 0.01);
            assert_eq!(burst.pieces, 0, "only powder and particles");
            assert!(room.snow.lumps.iter().all(|l| l.state != LumpState::Loose));
            assert!(Vector::from_array(burst.at).distance(at) < 0.15, "first impact, before rolling away");
            assert_eq!(room.snow.lumps[ball].state, LumpState::Stock);
        } else {
            assert!(touched, "{radius} m control must make contact, sprint={sprint}");
            assert_eq!(room.snow.serial, serial);
            assert_eq!(room.snow.lumps[ball].state, LumpState::Loose);
        }
    }

    #[test]
    fn sprinting_into_a_tumble_breaks_a_resting_snowball() {
        approach(SNOW_MIN, true, true);
    }

    #[test]
    fn sprinting_into_a_tumble_breaks_a_resting_full_size_lump() {
        approach(SNOW_MAX, true, true);
    }

    #[test]
    fn running_without_a_tumble_and_tumbling_at_a_walk_leave_snow_whole() {
        for radius in [SNOW_MIN, SNOW_MAX] {
            approach(radius, true, false);
            approach(radius, false, true);
        }
    }
}
