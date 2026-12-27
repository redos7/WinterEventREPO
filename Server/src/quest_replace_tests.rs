// 2.25: «Почтовая суматоха» and «Живые весы» played on the shipped map (included from quest.rs under cfg(test)).
//
// Two kinds of check. The verbs the rooms are built on are played with real bodies and real physics: a letter thrown
// from the hall lands in a pigeonhole on the gallery and goes out; a sack does not come off the floor for one pair of
// hands and does for two; a glass parcel thrown hard breaks; the belt carries what is not taken into the return bin
// and down the chute again; robots standing on a pan ride it down as the beam swings; three dropped onto one pan at
// once are thrown off the other. Then whole runs, level by level and for two, three and four players, by a team that
// plays well: the server runs its real rules (the chute's pace, the belt, the orders, the stamp and the clock, the
// beam's swing and its holds) and the team's hands are modelled by how long each job takes a person (the durations
// are stated with the team, below). A team that does not read the tags, and one that piles onto the pans, fail.
mod replace_regression {
    use super::*;
    const HOST: i32 = 9;

    fn steps(r: &mut Room, secs: f32) {
        for _ in 0..crate::ticks(secs as f64) {
            r.step();
        }
    }
    fn room_at(guests: i32, level: Difficulty, id: &str) -> (Room, usize) {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("replace".into(), map, 11).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join(a, format!("guest{a}")).unwrap();
        }
        r.join(HOST, "host".into()).unwrap();
        r.set_role(HOST, StageRole::Host).unwrap();
        steps(&mut r, 1.);
        r.action(HOST, Action::Quest { command: QuestCommand::Difficulty { level } }).unwrap();
        for a in 1..=guests {
            r.action(HOST, Action::Quest { command: QuestCommand::Assign { actor: a, team: 1 } }).unwrap();
        }
        r.action(HOST, Action::Quest { command: QuestCommand::Start { team: 1, room: id.into() } }).unwrap();
        steps(&mut r, 0.2);
        let i = r.quest_room(id).unwrap();
        (r, i)
    }
    fn def(r: &Room, i: usize) -> QuestRoomDef {
        r.map.quest.as_ref().unwrap().rooms[i].clone()
    }
    fn result(r: &Room, i: usize) -> Option<(Outcome, u32, u32)> {
        r.quest.results.iter().rev().find(|x| x.room == i).map(|x| (x.outcome, x.seconds, x.mistakes))
    }
    fn put(r: &mut Room, prop: usize, at: Vector) {
        let b = &mut r.physics.bodies[r.props[prop].body];
        b.set_translation(at, true);
        b.set_linvel(Vector::ZERO, true);
        b.set_angvel(Vector::ZERO, true);
    }
    fn stand_at(r: &mut Room, actor: i32, at: Vector) {
        let body = r.players[&actor].body;
        let b = &mut r.physics.bodies[body];
        b.set_translation(at, true);
        b.set_linvel(Vector::ZERO, true);
    }
    fn mid(z: &Zone, map: &Map) -> Vector {
        map.point([(z.min[0] + z.max[0]) / 2., z.min[1], (z.min[2] + z.max[2]) / 2.])
    }
    /// One tick in which each of `actors` sends `input` (its own sequence number).
    fn drive(r: &mut Room, seq: &mut u32, inputs: &[(i32, Input)]) {
        *seq += 1;
        for (actor, input) in inputs {
            r.input(*actor, Input { seq: *seq, ..input.clone() }).unwrap();
        }
        r.step();
    }


    /// Walk toward map point (x, z) by input; true when within 0.25 m.
    fn walk(r: &mut Room, seq: &mut u32, actor: i32, x: f32, z: f32, jump: bool) -> bool {
        let goal = r.map.point([x, 0., z]);
        for t in 0..crate::ticks(20.) {
            let at = r.physics.bodies[r.players[&actor].body].translation();
            let (dx, dz) = (goal.x - at.x, goal.z - at.z);
            let far = (dx * dx + dz * dz).sqrt();
            if far < 0.25 {
                return true;
            }
            let k = far.max(1.);
            drive(r, seq, &[(actor, Input { direction: [dx / k, dz / k], yaw: dx.atan2(dz).to_degrees(), jump: jump && t % 25 == 0, ..Default::default() })]);
        }
        let at = r.physics.bodies[r.players[&actor].body].translation() - Vector::from_array(r.map.origin);
        eprintln!("walk to ({x}, {z}) stopped at {at:?}");
        false
    }

    #[test]
    fn the_galleries_are_reached_by_their_stairs_and_the_pans_by_a_step_or_a_hop() {
        let (mut r, i) = room_at(2, Difficulty::Normal, "mailrush");
        let mut seq = 5000;
        let PuzzleDef::Mailrush { gallery, .. } = def(&r, i).puzzle else { unreachable!() };
        { let at = r.map.point([190.5, 0.95, -8.3]); stand_at(&mut r, 1, at); }
        steps(&mut r, 0.5);
        assert!(walk(&mut r, &mut seq, 1, 199.7, -8.3, false), "up the mail hall's stairs");
        assert!(walk(&mut r, &mut seq, 1, 200.5, -3.2, false), "along the gallery");
        let at = r.physics.bodies[r.players[&1].body].translation();
        assert!(gallery.contains(&r.map, at), "on the mail gallery: {at:?}");
        let (mut r, i) = room_at(2, Difficulty::Normal, "scales");
        let PuzzleDef::Scales { gallery, pans, .. } = def(&r, i).puzzle else { unreachable!() };
        { let at = r.map.point([190.7, 0.95, -33.5]); stand_at(&mut r, 1, at); }
        steps(&mut r, 0.5);
        assert!(walk(&mut r, &mut seq, 1, 190.7, -44.8, false), "up the scales hall's stairs");
        assert!(walk(&mut r, &mut seq, 1, 199.5, -45.5, false), "along the gallery to the gauge");
        let at = r.physics.bodies[r.players[&1].body].translation();
        assert!(gallery.contains(&r.map, at), "on the scales gallery: {at:?}");
        // The raised pan (the right one, the sack is on the left) is climbed with a hop.
        steps(&mut r, 4.);
        { let at = r.map.point([pans[1][0], 0.95, pans[1][2] + 2.6]); stand_at(&mut r, 2, at); }
        steps(&mut r, 0.5);
        walk(&mut r, &mut seq, 2, pans[1][0], pans[1][2], true);
        steps(&mut r, 1.);
        assert_eq!(scales(&r, i).robots, [0, 1], "on the right pan");
    }

    #[test]
    fn a_shared_range_ball_belongs_to_the_last_hand_even_on_a_single_tick() {
        for release in [Action::PropRelease, Action::PropThrow { strength: 0.5, aim: None }] {
            let (mut r, i) = room_at(2, Difficulty::Hard, "range");
            let d = def(&r, i);
            let ball = d.props[0];
            let PuzzleDef::Toss { targets, .. } = d.puzzle else { unreachable!() };
            let mut seq = 5000;
            drive(&mut r, &mut seq, &[(1, Input { yaw: 40., pitch: 40., ..Default::default() }),
                (2, Input { yaw: -20., pitch: 40., ..Default::default() })]);
            for actor in [1, 2] {
                r.action(actor, Action::PropGrab { prop: ball, point: None }).unwrap();
            }
            r.step();
            r.action(1, Action::PropRelease).unwrap();
            r.action(2, release).unwrap();
            let PuzzleState::Toss { order, .. } = &r.quest.runs[i].as_ref().unwrap().state else { unreachable!() };
            let target = mid(&targets[order[0]], &r.map) + Vector::Y * 0.2;
            put(&mut r, ball, target);
            r.step();
            let PuzzleState::Toss { by, .. } = &r.quest.runs[i].as_ref().unwrap().state else { unreachable!() };
            assert_eq!(by, &[2]);
        }
    }

    // ------------------------------------------------------------------------------------------- the mail rush
    fn mail(r: &Room, i: usize) -> MailRun {
        match &r.quest.runs[i].as_ref().unwrap().state {
            PuzzleState::Mailrush(m) => (**m).clone(),
            _ => panic!("not the mail rush"),
        }
    }
    fn mail_parts(r: &Room, i: usize) -> ([f32; 3], Zone, Zone, Vec<Zone>, Zone, Zone, Vec<[f32; 3]>) {
        let PuzzleDef::Mailrush { chute, belt, overflow, boxes, wagon, pad, buttons, .. } = def(r, i).puzzle else { unreachable!() };
        (chute, belt, overflow, boxes, wagon, pad, buttons)
    }

    #[test]
    fn mail_is_for_two_or_more_and_draws_what_its_level_says() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("solo".into(), map, 3).unwrap();
        r.open = true;
        r.join(1, "one".into()).unwrap();
        r.join(HOST, "host".into()).unwrap();
        r.set_role(HOST, StageRole::Host).unwrap();
        r.action(HOST, Action::Quest { command: QuestCommand::Assign { actor: 1, team: 1 } }).unwrap();
        assert_eq!(r.action(HOST, Action::Quest { command: QuestCommand::Start { team: 1, room: "mailrush".into() } }).unwrap_err(), "team_too_small");
        assert_eq!(r.action(HOST, Action::Quest { command: QuestCommand::Start { team: 1, room: "scales".into() } }).unwrap_err(), "team_too_small");
        for (level, total, reg, smudged, limit) in [(Difficulty::Easy, 8, 1, 0, MAIL_LIMIT_EASY), (Difficulty::Normal, 10, 2, 1, MAIL_LIMIT_NORMAL), (Difficulty::Hard, 11, 3, 2, MAIL_LIMIT_HARD)] {
            let (r, i) = room_at(2, level, "mailrush");
            let m = mail(&r, i);
            assert_eq!(m.parcels.len(), total, "{level:?}");
            assert_eq!(m.parcels.iter().filter(|p| p.registered).count(), reg, "{level:?}: registered");
            assert_eq!(m.parcels.iter().filter(|p| p.smudged).count(), smudged, "{level:?}: smudged");
            assert!((0..4).all(|d| m.parcels.iter().any(|p| p.to == d)), "{level:?}: every district has mail");
            assert_eq!(m.parcels.iter().filter(|p| p.kind == KIND_SACK).count(), 1, "{level:?}: a sack");
            assert_eq!(r.quest.runs[i].as_ref().unwrap().limit, limit);
            assert_eq!(m.orders.redirect.is_some(), level == Difficulty::Hard, "two orders on hard");
            assert_eq!(m.clock_fast, level == Difficulty::Hard);
        }
        // A third and a fourth player get a letter and a box more each.
        let (r, i) = room_at(4, Difficulty::Normal, "mailrush");
        assert_eq!(mail(&r, i).parcels.len(), 14);
    }

    #[test]
    fn mail_comes_down_the_chute_rides_the_belt_and_comes_back_when_nobody_takes_it() {
        let (mut r, i) = room_at(2, Difficulty::Normal, "mailrush");
        let map = r.map.clone();
        let (_, belt, overflow, ..) = mail_parts(&r, i);
        steps(&mut r, 4.);
        let m = mail(&r, i);
        let first = m.parcels.iter().position(|p| p.status == 1).expect("one came down");
        let prop = m.parcels[first].prop;
        let at = r.physics.bodies[r.props[prop].body].translation();
        assert!(belt.contains(&map, at), "it lies on the belt: {at:?}");
        // Along the belt, off its end into the return bin, and back in the queue.
        let mut back = false;
        for _ in 0..crate::ticks(25.) {
            r.step();
            if mail(&r, i).parcels[first].status == 0 {
                back = true;
                break;
            }
        }
        assert!(back, "nobody took it: it came back to the chute");
        assert!(mail(&r, i).events.iter().any(|e| e.1 == EV_OVERFLOW));
        let _ = overflow;
        assert_eq!(r.quest.runs[i].as_ref().unwrap().mistakes, 0, "running off the belt is no mistake");
    }

    #[test]
    fn whatever_stops_at_the_belts_end_can_still_be_read_and_taken() {
        // Left alone, a letter does not tip into the return bin: it lies across the belt's end. It is not lost there:
        // its tag is in the lamp's light and a hand reaches it (what comes behind it waits on the belt meanwhile).
        for kind in 0..PARCEL_KINDS.len() as u8 {
            let (mut r, i) = room_at(3, Difficulty::Normal, "mailrush");
            let map = r.map.clone();
            let PuzzleDef::Mailrush { chute, lamp, .. } = def(&r, i).puzzle else { unreachable!() };
            let mut m = mail(&r, i);
            let n = m.parcels.iter().position(|p| p.kind == kind).unwrap();
            m.queue.retain(|q| *q != n);
            m.queue.push_front(n);
            m.next_drop = r.tick;
            let prop = m.parcels[n].prop;
            r.quest.runs[i].as_mut().unwrap().state = PuzzleState::Mailrush(Box::new(m));
            steps(&mut r, 0.1);
            let mut back = false;
            for _ in 0..crate::ticks(25.) {
                r.step();
                back = mail(&r, i).parcels[n].status == 0;
                if back {
                    break;
                }
            }
            if back {
                continue;
            }
            let at = r.physics.bodies[r.props[prop].body].translation();
            assert!(lamp.contains(&map, at), "{} lies at {at:?}, out of the light", PARCEL_KINDS[kind as usize]);
            let place = map.point([chute[0] + 4.5, 0.9, chute[2] + 1.2]);
            stand_at(&mut r, 2, place);
            let (dx, dy, dz) = (at.x - place.x, at.y - place.y - 0.7, at.z - place.z);
            let (yaw, pitch) = (dx.atan2(dz).to_degrees(), -dy.atan2(dx.hypot(dz)).to_degrees());
            let mut seq = 1000;
            for _ in 0..crate::ticks(0.3) {
                drive(&mut r, &mut seq, &[(2, Input { yaw, pitch, ..Default::default() })]);
            }
            r.action(2, Action::PropGrab { prop, point: None }).unwrap_or_else(|e| panic!("{} cannot be taken: {e}", PARCEL_KINDS[kind as usize]));
        }
    }

    #[test]
    fn the_last_postal_worker_can_lift_the_sack_without_their_missing_partner() {
        for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
            let (mut r, i) = room_at(2, level, "mailrush");
            let sack = mail(&r, i).parcels.iter().find(|p| p.kind == KIND_SACK).unwrap().prop;
            let mass = |r: &Room| r.physics.colliders[r.props[sack].collider].mass();
            assert!((mass(&r) - 2. * level.each_carries()).abs() < 0.01);
            r.quest_command(HOST, QuestCommand::Home { actor: 1 }).unwrap();
            let spot = r.map.point([190., 0.3, 1.]);
            put(&mut r, sack, spot);
            stand_at(&mut r, 2, spot + Vector::new(-1.1, 0.7, 0.));
            steps(&mut r, 0.6);
            assert!((mass(&r) - level.each_carries()).abs() < 0.01);
            let mut seq = 1000;
            drive(&mut r, &mut seq, &[(2, Input { yaw: 90., pitch: 35., ..Default::default() })]);
            r.action(2, Action::PropGrab { prop: sack, point: None }).unwrap();
            let pull = Some((spot + Vector::Y * 1.1).to_array());
            for _ in 0..crate::ticks(2.) {
                drive(&mut r, &mut seq, &[(2, Input { yaw: 90., pitch: 20., pull, turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
            }
            assert!(r.physics.bodies[r.props[sack].body].translation().y > spot.y + 0.4, "{level:?}");
        }
    }

    #[test]
    fn a_sack_takes_two_and_a_thrown_letter_reaches_the_gallery() {
        let (mut r, i) = room_at(3, Difficulty::Normal, "mailrush");
        let map = r.map.clone();
        let (_, _, _, boxes, _, _, _) = mail_parts(&r, i);
        let sack = def(&r, i).props.iter().copied().find(|p| map.props[*p].kind == "mail_sack").unwrap();
        // The sack on the floor in the open, two players either side of it.
        let spot = map.point([190., 0.3, 1.]);
        put(&mut r, sack, spot);
        stand_at(&mut r, 2, spot + Vector::new(-1.1, 0.7, 0.));
        stand_at(&mut r, 3, spot + Vector::new(1.1, 0.7, 0.));
        steps(&mut r, 0.6);
        let mut seq = 1000;
        let face = |dx: f32| if dx > 0. { 90. } else { -90. };
        drive(&mut r, &mut seq, &[(2, Input { yaw: face(1.), pitch: 35., ..Default::default() }), (3, Input { yaw: face(-1.), pitch: 35., ..Default::default() })]);
        r.action(2, Action::PropGrab { prop: sack, point: None }).unwrap();
        let lift = spot + Vector::new(0., 1.1, 0.);
        let pull = Some(lift.to_array());
        for _ in 0..crate::ticks(2.) {
            drive(&mut r, &mut seq, &[(2, Input { yaw: 90., pitch: 20., pull, turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
        }
        let alone = r.physics.bodies[r.props[sack].body].translation().y - spot.y;
        drive(&mut r, &mut seq, &[(2, Input { yaw: 90., pitch: 20., pull, turn: Some([0., 0., 0., 1.]), ..Default::default() }), (3, Input { yaw: -90., pitch: 35., ..Default::default() })]);
        r.action(3, Action::PropGrab { prop: sack, point: None }).unwrap();
        for _ in 0..crate::ticks(2.) {
            drive(&mut r, &mut seq, &[(2, Input { yaw: 90., pitch: 20., pull, turn: Some([0., 0., 0., 1.]), ..Default::default() }), (3, Input { yaw: -90., pitch: 20., pull, turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
        }
        let both = r.physics.bodies[r.props[sack].body].translation().y - spot.y;
        eprintln!("sack lifted {alone:.2} m by one, {both:.2} m by two");
        assert!(alone < 0.25, "one pair of hands does not lift a sack ({alone:.2} m)");
        assert!(both > 0.4, "two do ({both:.2} m)");
        let _ = r.action(2, Action::PropRelease);
        let _ = r.action(3, Action::PropRelease);

        // A letter thrown from the hall floor: some stance and swing sends it into a pigeonhole, where it goes out.
        let letters: Vec<usize> = def(&r, i).props.iter().copied().filter(|p| map.props[*p].kind == "mail_letters").collect();
        let target = mid(&boxes[1], &map);
        let mut landed = None;
        'search: for back in [3.0f32, 4.0, 5.0] {
            for pitch in [-30f32, -38., -46.] {
                for strength in [0.55f32, 0.7, 0.85, 1.0] {
                    let letter = letters[0];
                    let feet = target + Vector::new(-back - 0.5, 0., 0.);
                    stand_at(&mut r, 1, Vector::new(feet.x, map.point([0., 0.9, 0.]).y, feet.z));
                    steps(&mut r, 0.3);
                    let eye = r.eye(&r.players[&1]);
                    put(&mut r, letter, eye + Vector::new(0.9, -0.2, 0.));
                    drive(&mut r, &mut seq, &[(1, Input { yaw: 90., pitch, ..Default::default() })]);
                    if r.action(1, Action::PropGrab { prop: letter, point: None }).is_err() {
                        continue;
                    }
                    let hold = eye + Vector::new(1.0, 0.1, 0.);
                    for _ in 0..crate::ticks(0.5) {
                        drive(&mut r, &mut seq, &[(1, Input { yaw: 90., pitch, pull: Some(hold.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
                    }
                    if r.action(1, Action::PropThrow { strength, aim: None }).is_err() {
                        let _ = r.action(1, Action::PropRelease);
                        continue;
                    }
                    let before = mail(&r, i).delivered;
                    // (Only a letter the run has out counts: make it one of the run's if it is not.)
                    for _ in 0..crate::ticks(2.5) {
                        r.step();
                        if boxes.iter().any(|b| b.contains(&map, r.physics.bodies[r.props[letter].body].translation())) {
                            landed = Some((back, pitch, strength));
                            break 'search;
                        }
                    }
                    let _ = before;
                }
            }
        }
        eprintln!("a letter thrown from the floor lands in a pigeonhole: {landed:?} (metres back from the rail, pitch, strength)");
        assert!(landed.is_some(), "no throw from the hall floor reached the gallery's pigeonholes");
    }

    #[test]
    fn glass_thrown_hard_breaks_and_a_wrong_hole_or_stamp_is_a_mistake() {
        let (mut r, i) = room_at(2, Difficulty::Normal, "mailrush");
        let map = r.map.clone();
        let (_, _, _, boxes, wagon, pad, buttons) = mail_parts(&r, i);
        // Wait for every parcel to have come down at least once is slow: take them straight from the run.
        let m = mail(&r, i);
        let glass = m.parcels.iter().position(|p| p.kind == KIND_GLASS).unwrap();
        let wrong = m.parcels.iter().position(|p| p.kind == 0 && !p.registered && !p.smudged).unwrap();
        // Out in the hall, as if they had come down.
        for (k, n) in [glass, wrong].into_iter().enumerate() {
            let prop = m.parcels[n].prop;
            let mut mm = mail(&r, i);
            mm.queue.retain(|q| *q != n);
            mm.parcels[n].status = 1;
            mm.parcels[n].handled = true;
            r.quest.runs[i].as_mut().unwrap().state = PuzzleState::Mailrush(Box::new(mm));
            put(&mut r, prop, map.point([186. + k as f32, 1.2, 3.6]));
        }
        // The glass thrown at the wall a metre off at 7 m/s (a full throw sends a 0.7 kg parcel at 7.4).
        let gp = m.parcels[glass].prop;
        r.step();
        r.physics.bodies[r.props[gp].body].set_linvel(Vector::new(0., 0., 7.), true);
        steps(&mut r, 1.0);
        assert!(mail(&r, i).events.iter().any(|e| e.1 == EV_BROKEN), "the glass broke");
        assert_eq!(mail(&r, i).parcels[glass].status, 0, "and comes down the chute again");
        // The letter in a pigeonhole that is not its district's.
        let dest = mail(&r, i).destination(&mail(&r, i).parcels[wrong]);
        let other = if dest == 4 { 0 } else { (dest as usize + 1) % 4 };
        put(&mut r, m.parcels[wrong].prop, mid(&boxes[other], &map) + Vector::Y * 0.3);
        steps(&mut r, 1.0);
        let run = r.quest.runs[i].as_ref().unwrap();
        assert_eq!(run.mistakes, 2, "the glass and the wrong pigeonhole");
        assert_eq!(run.penalty, 2 * MAIL_FINE, "each a fine on normal");
        let _ = wagon;
        // The stamp: a registered parcel on the pad, the hour wrong, then right.
        let reg = m.parcels.iter().position(|p| p.registered).unwrap();
        let mut mm = mail(&r, i);
        mm.queue.retain(|q| *q != reg);
        mm.parcels[reg].status = 1;
        r.quest.runs[i].as_mut().unwrap().state = PuzzleState::Mailrush(Box::new(mm));
        put(&mut r, m.parcels[reg].prop, mid(&pad, &map) + Vector::Y * 0.2);
        stand_at(&mut r, 1, map.point([buttons[2][0], 0.9, buttons[2][2] + 0.8]));
        steps(&mut r, 0.6);
        assert_eq!(mail(&r, i).on_pad, Some(reg), "on the pad");
        let hour = mail(&r, i).clock(r.tick).0;
        while mail(&r, i).dial != (hour + 1) % 12 {
            r.action(1, Action::QuestPress { button: 1, begun: None, attempt: None }).unwrap();
        }
        r.action(1, Action::QuestPress { button: 2, begun: None, attempt: None }).unwrap();
        assert!(!mail(&r, i).parcels[reg].stamped);
        assert_eq!(r.quest.runs[i].as_ref().unwrap().mistakes, 3, "the wrong hour");
        r.action(1, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap();
        r.action(1, Action::QuestPress { button: 2, begun: None, attempt: None }).unwrap();
        assert!(mail(&r, i).parcels[reg].stamped, "stamped with the clock's hour");
        stand_at(&mut r, 1, map.point([181., 0.9, -6.]));
        steps(&mut r, 0.2);
        assert_eq!(r.action(1, Action::QuestPress { button: 2, begun: None, attempt: None }).unwrap_err(), "out_of_reach");
    }

    /// How long a person takes over each job (seconds), from what the hall asks: a letter is caught off the belt
    /// and thrown up (a third of throws miss and are thrown again), a box is carried to under the gallery and
    /// tossed up or handed up, a ball chased, glass carried up the stairs, a sack carried by two to the wagon's sill;
    /// a registered one goes by the desk first (the gallery calls the clock), a smudged one onto the scale; reading
    /// the orders is a walk to the desk. The reader calls a tag in a second and a half.
    const JOB: [f32; 5] = [8., 12., 14., 16., 25.];
    const STAMP: f32 = 15.;
    const WEIGH: f32 = 8.;
    const ORDERS: f32 = 8.;
    const CALL: f32 = 1.5;
    /// Arriving: reading the board and the signs, finding the lamp, the stairs and the desk (both rooms).
    const LEARN: f32 = 20.;

    /// A whole run by a team that plays it well (`read`) or one that throws everything at a pigeonhole unread.
    fn play_mail(level: Difficulty, players: i32, read: bool) -> (Outcome, u32, u32, u32) {
        let (mut r, i) = room_at(players, level, "mailrush");
        let map = r.map.clone();
        let (_, _, _, boxes, wagon, pad, buttons) = mail_parts(&r, i);
        let PuzzleDef::Mailrush { lamp, .. } = def(&r, i).puzzle else { unreachable!() };
        let limit = r.quest.runs[i].as_ref().unwrap().limit;
        let hz = TICK_HZ as u64;
        // Actor 1 reads at the belt; the others carry; the reader lends a hand with a sack.
        let mut free: BTreeMap<i32, u64> = (1..=players).map(|a| (a, 0)).collect();
        let mut jobs: Vec<(usize, Vec<i32>, u64)> = Vec::new();
        let mut taken: Vec<usize> = Vec::new();
        let mut orders_read = false;
        let mut seen_mistakes = 0;
        let mut rng = 7u64;
        // Nobody is anywhere useful for the first seconds.
        for a in 1..=players {
            free.insert(a, (LEARN * hz as f32) as u64 + r.tick);
        }
        for _ in 0..(limit as u64 + 30) * hz {
            r.step();
            if result(&r, i).is_some() {
                break;
            }
            let tick = r.tick;
            let m = mail(&r, i);
            // A parcel back in the chute is taken again later.
            taken.retain(|n| m.parcels[*n].status == 1);
            if m.shown && !orders_read && read {
                if let Some((a, _)) = free.iter().find(|(a, t)| **a != 1 && **t <= tick).map(|(a, t)| (*a, *t)) {
                    free.insert(a, tick + (ORDERS * hz as f32) as u64);
                    orders_read = true;
                }
            }
            // Jobs done: the parcel goes where it has to (or, unread, into any pigeonhole).
            let mut k = 0;
            while k < jobs.len() {
                if jobs[k].2 > tick {
                    k += 1;
                    continue;
                }
                let (n, who, _) = jobs.remove(k);
                let p = m.parcels[n].clone();
                if p.status != 1 {
                    continue;
                }
                if read && p.registered && !p.stamped {
                    // At the desk: on the pad, the hour set from the clock, stamped.
                    put(&mut r, p.prop, mid(&pad, &map) + Vector::Y * 0.2);
                    stand_at(&mut r, who[0], map.point([buttons[2][0], 0.9, buttons[2][2] + 0.8]));
                    for _ in 0..crate::ticks(0.4) {
                        r.step();
                    }
                    let hour = mail(&r, i).clock(r.tick).0;
                    for _ in 0..12 {
                        if mail(&r, i).dial == hour {
                            break;
                        }
                        r.action(who[0], Action::QuestPress { button: 1, begun: None, attempt: None }).unwrap();
                    }
                    r.action(who[0], Action::QuestPress { button: 2, begun: None, attempt: None }).unwrap();
                }
                let m = mail(&r, i);
                let place = if read {
                    m.destination(&m.parcels[n])
                } else {
                    rng = rng.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
                    ((rng >> 33) % 5) as u8
                };
                let at = if place == 4 { mid(&wagon, &map) } else { mid(&boxes[place as usize], &map) } + Vector::Y * 0.3;
                put(&mut r, p.prop, at);
            }
            // The reader takes the next tag under the lamp and calls it; whoever is free goes for it. (All that lies in its
            // light, as a tag is read there: a letter that has run to the belt's end stops a hand's breadth past it, a
            // sack now and then too, and looking at the belt alone left it there for good: one draw in fifteen.)
            let reader_free = free[&1] <= tick;
            if reader_free {
                if let Some(n) = (0..m.parcels.len()).find(|n| {
                    let p = &m.parcels[*n];
                    p.status == 1 && !taken.contains(n) && lamp.contains(&map, r.physics.bodies[r.props[p.prop].body].translation())
                }) {
                    let p = &m.parcels[n];
                    let hands = if p.kind == KIND_SACK { 2 } else { 1 };
                    let mut who: Vec<i32> = free.iter().filter(|(a, t)| **a != 1 && **t <= tick).map(|(a, _)| *a).take(hands).collect();
                    if who.len() < hands && free[&1] <= tick {
                        who.push(1);
                    }
                    if who.len() == hands {
                        let mut secs = JOB[p.kind as usize];
                        if read && p.registered {
                            secs += STAMP;
                        }
                        if read && p.smudged && !p.weighed {
                            secs += WEIGH;
                        }
                        let done = tick + (secs * hz as f32) as u64;
                        for a in &who {
                            free.insert(*a, done);
                        }
                        free.insert(1, free[&1].max(tick + (CALL * hz as f32) as u64));
                        // Off the belt: it is in somebody's hands now (laid aside on the floor, out of every zone).
                        put(&mut r, p.prop, map.point([186. + 1.3 * (n % 6) as f32, 0.4, 3.6]));
                        if read && p.smudged {
                            // Weighed on the way.
                            let mut mm = mail(&r, i);
                            mm.parcels[n].weighed = true;
                            r.quest.runs[i].as_mut().unwrap().state = PuzzleState::Mailrush(Box::new(mm));
                        }
                        taken.push(n);
                        jobs.push((n, who, done));
                    }
                }
            }
            seen_mistakes = r.quest.runs[i].as_ref().map_or(seen_mistakes, |x| x.mistakes);
        }
        let (outcome, seconds, mistakes) = result(&r, i).unwrap_or((Outcome::Timeout, limit, seen_mistakes));
        (outcome, seconds, mistakes, limit)
    }

    #[test]
    fn mail_rush_is_solved_by_a_reading_team_with_time_to_spare_and_not_by_one_that_does_not_read() {
        let mut bad = Vec::new();
        for level in LEVELS {
            for players in 2..=4 {
                let (outcome, seconds, mistakes, limit) = play_mail(level, players, true);
                let left = 1. - seconds as f32 / limit as f32;
                eprintln!("mail rush {level:?} with {players}: {outcome:?} in {seconds} s of {limit} ({:.0}% left), {mistakes} mistakes", left * 100.);
                bad.extend((outcome != Outcome::Solved || left < 0.18 || level == Difficulty::Hard && left > 0.42).then(|| format!("{level:?} with {players}: {outcome:?}, {:.0}% left", left * 100.)));
            }
            let (outcome, _, mistakes, _) = play_mail(level, 3, false);
            eprintln!("mail rush {level:?}, unread: {outcome:?}, {mistakes} mistakes");
            assert!(outcome != Outcome::Solved && mistakes >= 3, "{level:?}: throwing unread mail about solved it");
        }
        assert!(bad.is_empty(), "a good team should finish with a fifth of the time left, and on hard with no more than two fifths: {bad:?}");
    }

    // ------------------------------------------------------------------------------------------- the living scales
    fn scales(r: &Room, i: usize) -> ScalesRun {
        match &r.quest.runs[i].as_ref().unwrap().state {
            PuzzleState::Scales(b) => (**b).clone(),
            _ => panic!("not the scales"),
        }
    }
    fn scale_parts(r: &Room, i: usize) -> (Vec<[f32; 3]>, f32, Zone) {
        let PuzzleDef::Scales { pans, size, gallery, .. } = def(r, i).puzzle else { unreachable!() };
        (pans, size, gallery)
    }
    /// Somewhere on pan `k` for the `n`th thing put there (a 3 by 3 grid on the deck).
    fn on_pan(r: &Room, i: usize, k: usize, n: usize, high: f32) -> Vector {
        let (pans, size, _) = scale_parts(r, i);
        let c = r.map.point(pans[k]);
        let s = scales(r, i);
        let lift = if k == 0 { s.s } else { -s.s };
        let step = size / 3.;
        c + Vector::new(((n % 3) as f32 - 1.) * step, lift + high, ((n / 3 % 3) as f32 - 1.) * step)
    }

    #[test]
    fn with_the_reader_gone_the_last_player_can_balance_the_first_load() {
        for level in [Difficulty::Normal, Difficulty::Hard] {
            let (mut r, i) = room_at(2, level, "scales");
            assert!(scales(&r, i).reader);
            r.leave(1).unwrap();
            steps(&mut r, 1.);
            let s = scales(&r, i);
            assert_eq!(s.public(r.tick, 2)["open"], true);
            assert_eq!(s.public(r.tick, 2)["reader"], 0);
            let stand = on_pan(&r, i, 1, 8, 1.);
            stand_at(&mut r, 2, stand);
            let rest = s.stages[0].cargo - ROBOT_KG;
            let mask = (0..1 << s.values.len()).find(|m| {
                s.values.iter().enumerate().filter(|(k, _)| m & (1 << k) != 0).map(|(_, w)| *w).sum::<i32>() == rest
            }).unwrap();
            for (k, prop) in def(&r, i).props.iter().skip(2).enumerate() {
                if mask & (1 << k) != 0 {
                    let at = on_pan(&r, i, 1, k, 0.35);
                    put(&mut r, *prop, at);
                }
            }
            // Allow the beam to damp out before the hold countdown starts.
            steps(&mut r, 14.);
            assert!(scales(&r, i).stage >= 1, "{level:?}: {:?}", scales(&r, i));
        }
    }

    #[test]
    fn robots_ride_the_pans_and_three_dropped_on_at_once_throw_the_other_side_off() {
        let (mut r, i) = room_at(4, Difficulty::Normal, "scales");
        steps(&mut r, 6.);
        let pan = def(&r, i).props[1];
        let before = r.physics.bodies[r.props[pan].body].translation().y;
        // Two robots onto the right pan: it goes down, and they with it.
        for (n, a) in [2, 3].into_iter().enumerate() {
            let at = on_pan(&r, i, 1, n * 2, 1.0);
            stand_at(&mut r, a, at);
        }
        steps(&mut r, 0.3);
        let feet = r.physics.bodies[r.players[&2].body].translation().y;
        steps(&mut r, 6.);
        let after = r.physics.bodies[r.props[pan].body].translation().y;
        let rode = r.physics.bodies[r.players[&2].body].translation().y;
        let s = scales(&r, i);
        eprintln!("right pan {before:.2} -> {after:.2}, robot {feet:.2} -> {rode:.2}, loads L {} R {}", s.left, s.right);
        assert_eq!(s.robots, [0, 2]);
        assert!((rode - feet) - (after - before) < 0.06 && (rode - feet) - (after - before) > -0.06, "the robots rode the pan");
        // One robot on the left pan with the sack; three robots and every weight dumped on the right at once: the
        // beam flies over, the left pan hits its stop and throws the one standing on it.
        for a in [1, 2, 3, 4] {
            { let at = r.map.point([196. + a as f32, 0.9, -31.]); stand_at(&mut r, a, at); }
        }
        { let at = on_pan(&r, i, 0, 4, 1.0); stand_at(&mut r, 1, at); }
        steps(&mut r, 8.);
        let mistakes = r.quest.runs[i].as_ref().unwrap().mistakes;
        for (n, a) in [2, 3, 4].into_iter().enumerate() {
            let at = on_pan(&r, i, 1, n * 3, 1.0);
            stand_at(&mut r, a, at);
        }
        for (n, w) in def(&r, i).props[2..].to_vec().into_iter().enumerate() {
            let at = on_pan(&r, i, 1, 1 + (n % 2) * 3 + n / 2 * 0, 0.3 + 0.35 * (n / 2) as f32);
            put(&mut r, w, at);
        }
        steps(&mut r, 4.);
        let s = scales(&r, i);
        let thrown = r.players[&1].tumble.is_some();
        eprintln!("after the drop: events {:?}, mistakes {}, the one on the right thrown: {thrown}", s.events, r.quest.runs[i].as_ref().unwrap().mistakes);
        assert!(s.events.iter().any(|e| e.1 == SEV_SLAM), "the beam slammed");
        assert!(r.quest.runs[i].as_ref().unwrap().mistakes > mistakes, "a slam that throws somebody is a mistake");
    }

    /// The team's hands: carrying a weight to a pan or off it, and a robot stepping on or off.
    const WEIGHT_MOVE: f32 = 6.;
    const STEP_ON: f32 = 2.5;
    const READ: f32 = 2.;
    /// The stage's reader goes up the stairs to the needle (and the last one down).
    const CLIMB: f32 = 8.;

    /// A run by a team that plays well: the stage's reader goes up to the gallery, the others weigh what they do not
    /// know against a robot, then put on exactly what is wanted and hold still. `pile`: everybody jumps on the right
    /// pan and waits instead.
    fn play_scales(level: Difficulty, players: i32, pile: bool) -> (Outcome, u32, u32, u32) {
        let (mut r, i) = room_at(players, level, "scales");
        let map = r.map.clone();
        let (_, _, gallery) = scale_parts(&r, i);
        let limit = r.quest.runs[i].as_ref().unwrap().limit;
        let weights: Vec<usize> = def(&r, i).props[2..].to_vec();
        let floor = map.point([200., 0.9, -31.5]);
        let mut known: Vec<Option<i32>> = scales(&r, i).values.iter().map(|v| if level == Difficulty::Hard { None } else { Some(*v) }).collect();
        let wait = |r: &mut Room, secs: f32| -> bool {
            for _ in 0..crate::ticks(secs as f64) {
                r.step();
                if result(r, i).is_some() {
                    return true;
                }
            }
            false
        };
        let settle = |r: &mut Room| -> bool {
            for _ in 0..crate::ticks(8.) {
                r.step();
                if result(r, i).is_some() {
                    return true;
                }
                if scales(r, i).v.abs() < 0.01 {
                    break;
                }
            }
            false
        };
        'run: while result(&r, i).is_none() && r.quest.runs[i].is_some() {
            let s = scales(&r, i);
            let stage = s.stage;
            if stage >= s.stages.len() {
                if wait(&mut r, 1.) {
                    break;
                }
                continue;
            }
            let reader = r.quest_owner(i, r.quest.runs[i].as_ref().unwrap(), stage);
            if std::env::var_os("SCALES_TRACE").is_some() { eprintln!("  {level:?}/{players}: stage {stage} at {} s, left {} right {} target {}", (r.tick - r.quest.runs[i].as_ref().unwrap().started) / TICK_HZ as u64, s.left, s.right, s.target(r.tick)); }
            let hands: Vec<i32> = (1..=players).filter(|a| *a != reader || level == Difficulty::Easy).collect();
            if pile {
                for (n, a) in (1..=players).enumerate() {
                    let at = on_pan(&r, i, 1, n, 1.0);
                    stand_at(&mut r, a, at);
                }
                if wait(&mut r, 30.) {
                    break;
                }
                continue;
            }
            // Everybody off, weights to the floor; the reader up to the gallery.
            for a in 1..=players {
                stand_at(&mut r, a, floor + Vector::new(a as f32 * 0.9 - 2., 0., 0.));
            }
            for (k, w) in weights.iter().enumerate() {
                put(&mut r, *w, map.point([195. + k as f32 * 2., 0.2, -30.6]));
            }
            if level != Difficulty::Easy {
                stand_at(&mut r, reader, mid(&gallery, &map) + Vector::Y * 0.95);
            }
            if wait(&mut r, if stage == 0 { LEARN } else { 0. } + if level != Difficulty::Easy { CLIMB } else { STEP_ON }) {
                break;
            }
            // What the left weighs now, against one robot on the right (the reader reads the difference).
            let robot = hands[0];
            { let at = on_pan(&r, i, 1, 4, 1.0); stand_at(&mut r, robot, at); }
            if settle(&mut r) || wait(&mut r, READ) {
                break;
            }
            let s = scales(&r, i);
            let left_now = ROBOT_KG - (s.right - s.left);
            // Hard: weigh each weight not yet known beside the robot.
            for k in 0..weights.len() {
                if known[k].is_some() {
                    continue;
                }
                let before = scales(&r, i).right - scales(&r, i).left;
                { let at = on_pan(&r, i, 1, 0, 0.25); put(&mut r, weights[k], at); }
                if wait(&mut r, WEIGHT_MOVE) || settle(&mut r) || wait(&mut r, READ) {
                    break 'run;
                }
                let after = scales(&r, i).right - scales(&r, i).left;
                let _ = before;
                known[k] = Some(after - (ROBOT_KG - left_now));
                put(&mut r, weights[k], map.point([195. + k as f32 * 2., 0.2, -30.6]));
            }
            let s = scales(&r, i);
            let st = s.stages[stage].clone();
            // What the left will weigh: the sack, and (ice) what is left of the ice when everything is on.
            let melt_on = |secs: f32| if st.kind == STAGE_ICE { st.melt * secs } else { 0. };
            let robots_max = hands.len() as i32;
            let values: Vec<i32> = known.iter().map(|v| v.unwrap_or(0)).collect();
            let mut best: Option<(f32, i32, u32)> = None;
            for robots in 0..=robots_max {
                for mask in 0u32..(1 << values.len()) {
                    let w: i32 = (0..values.len()).filter(|k| mask >> k & 1 == 1).map(|k| values[k]).sum();
                    let moves = mask.count_ones() as f32;
                    let setup = (moves / hands.len() as f32).ceil() * WEIGHT_MOVE + STEP_ON;
                    // (The ice is caught as it passes: when the beam has stopped swinging and half the hold is done.)
                    let left_then = left_now as f32 - melt_on(setup + 1.5 + 6. + st.hold as f32 / TICK_HZ as f32 / 2.);
                    let want = left_then + scales(&r, i).target(r.tick) as f32;
                    let off = (robots * ROBOT_KG + w) as f32 - want;
                    // (Ice: the right may be lighter now, as long as the ice melts down to it in a few seconds.)
                    let ok = off.abs() <= st.tol as f32 - 1.;
                    if ok && (robots >= 1 || st.kind == STAGE_ICE) && best.is_none_or(|b| setup < b.0) {
                        best = Some((setup, robots, mask));
                    }
                }
            }
            let Some((setup, robots, mask)) = best else { panic!("{level:?}: no load for stage {stage} ({st:?}, left {left_now})") };
            // Off the pan, then everything on at once after the time it takes.
            stand_at(&mut r, robot, floor);
            if wait(&mut r, setup) {
                break;
            }
            let mut n = 0;
            for k in 0..weights.len() {
                if mask >> k & 1 == 1 {
                    { let at = on_pan(&r, i, 1, n, 0.25); put(&mut r, weights[k], at); }
                    n += 1;
                }
            }
            for a in hands.iter().take(robots as usize) {
                { let at = on_pan(&r, i, 1, n, 1.0); stand_at(&mut r, *a, at); }
                n += 1;
            }
            // Hold still until the stage is done (or it is plainly not going to be).
            let now = scales(&r, i).stage;
            for _ in 0..crate::ticks(25.) {
                r.step();
                if result(&r, i).is_some() || scales(&r, i).stage != now {
                    break;
                }
            }
        }
        let (outcome, seconds, mistakes) = result(&r, i).unwrap_or((Outcome::Timeout, limit, 0));
        (outcome, seconds, mistakes, limit)
    }

    #[test]
    fn living_scales_are_solved_by_a_team_that_reads_the_needle_and_not_by_one_that_piles_on() {
        let mut bad = Vec::new();
        for level in LEVELS {
            for players in 2..=4 {
                let (outcome, seconds, mistakes, limit) = play_scales(level, players, false);
                let left = 1. - seconds as f32 / limit as f32;
                eprintln!("scales {level:?} with {players}: {outcome:?} in {seconds} s of {limit} ({:.0}% left), {mistakes} mistakes", left * 100.);
                bad.extend((outcome != Outcome::Solved || left < 0.18 || level == Difficulty::Hard && left > 0.42).then(|| format!("{level:?} with {players}: {outcome:?}, {:.0}% left", left * 100.)));
            }
            let (outcome, ..) = play_scales(level, 3, true);
            eprintln!("scales {level:?}, piled on: {outcome:?}");
            assert!(outcome != Outcome::Solved, "{level:?}: piling on solved it");
        }
        assert!(bad.is_empty(), "a good team should finish with a fifth of the time left, and on hard with no more than two fifths: {bad:?}");
    }

    #[test]
    fn an_evening_saved_with_the_old_rooms_loads_and_keeps_its_points() {
        let (mut r, _) = room_at(2, Difficulty::Normal, "mailrush");
        let saved: SavedEvening = serde_json::from_value(json!({
            "minutes": 3, "solved": 3, "board": false, "team_names": ["Лисы"],
            "records": [{"room":"mail","team":1,"name":"Лисы","seconds":80,"mistakes":0}, {"room":"kitchen","team":1,"name":"Лисы","seconds":90,"mistakes":0}],
            "alltime": [{"room":"plates","team":1,"name":"Лисы","level":"hard","seconds":40,"mistakes":0}],
            "results": [{"team":1,"room":"scale","outcome":0,"seconds":50,"mistakes":0,"points":8},{"team":1,"room":"kitchen","outcome":0,"seconds":90,"mistakes":0,"points":10}],
            "people": [{"name":"guest1","team":1,"points":18,"finds":0,"rooms":2}]
        }))
        .unwrap_or_else(|e| panic!("a 2.25 checkpoint of the old rooms reads: {e}"));
        r.evening_restore(saved).expect("restored");
        assert_eq!(r.quest.solved, 3, "rooms solved toward midnight stay counted");
        assert_eq!(r.quest.results.len(), 1, "the removed room's row is dropped, the kitchen's kept");
        assert!(!r.quest.records.contains_key("mail") && r.quest.records.contains_key("kitchen"), "records of removed rooms are dropped");
        assert!(!r.quest.alltime.contains_key("plates"));
        let again = r.evening_saved().unwrap();
        let text = serde_json::to_string(&again).unwrap();
        assert!(!text.contains("\"mail\"") && !text.contains("\"plates\"") && !text.contains("\"scale\""), "saved again without them");
    }

    /// (2.28.1) One player, by the stock grabber's pull alone (no teleport of the weight), takes the weight of `kg` off the
    /// floor beside the pan that rides high and sets it on that pan: from the floor side (`side` false) or along the pan's
    /// edge (`side` true). Returns (seconds until its centre cleared the rim with 5 cm to spare, highest centre over the
    /// floor, seconds until let go on the pan, kg the scale added for it).
    fn lift_onto_raised_pan(kg: i32, side: bool) -> (f32, f32, f32, i32) {
        let (mut r, i) = room_at(2, Difficulty::Easy, "scales");
        { let away = r.map.point([200., 0.9, -40.]); stand_at(&mut r, 2, away); }
        steps(&mut r, 6.);
        let d = def(&r, i);
        let pans = [d.props[0], d.props[1]];
        let top = |r: &Room, k: usize| r.physics.bodies[r.props[pans[k]].body].translation().y + 0.45;
        let high = if top(&r, 0) > top(&r, 1) { 0 } else { 1 };
        let c = r.physics.bodies[r.props[pans[high]].body].translation();
        let rim = top(&r, high);
        let k = scales(&r, i).values.iter().position(|v| *v == kg).expect("a weight of that kg");
        let w = d.props[2 + k];
        let ground = r.map.point([0., 0., 0.]).y;
        // Out from the pan's middle toward where the player comes from.
        let out = if side { Vector::new(0., 0., 1.) } else { Vector::new(if c.x > r.map.point([200., 0., 0.]).x { -1. } else { 1. }, 0., 0.) };
        let flat = |v: Vector| Vector::new(v.x, 0., v.z);
        let start = flat(c) + out * 1.8 + Vector::Y * (ground + 0.16);
        put(&mut r, w, start);
        let feet = flat(c) + out * 2.75 + Vector::Y * (ground + 0.9);
        stand_at(&mut r, 1, feet);
        let before = { let s = scales(&r, i); [s.left, s.right] };
        steps(&mut r, 0.5);
        let mut seq = 5000;
        let toward = -out;
        let yaw = toward.x.atan2(toward.z).to_degrees();
        drive(&mut r, &mut seq, &[(1, Input { yaw, pitch: 40., ..Default::default() })]);
        r.action(1, Action::PropGrab { prop: w, point: None }).expect("the weight can be taken");
        let pos = |r: &Room| r.physics.bodies[r.props[w].body].translation();
        let (mut cleared, mut highest, mut down) = (f32::NAN, 0f32, f32::NAN);
        let target = flat(c) + out * 0.6;
        let mut phase = 0;
        let t0 = r.tick;
        for _ in 0..crate::ticks(15.) {
            let at = pos(&r);
            let t = (r.tick - t0) as f32 / crate::TICK_HZ as f32;
            highest = highest.max(at.y - ground);
            if cleared.is_nan() && at.y - 0.15 > rim + 0.05 {
                cleared = t;
            }
            // Up first, a little toward the pan; over the pan once clear of the rim; then down onto it and let go.
            let puller = match phase {
                0 => flat(at) + toward * 0.15 + Vector::Y * (ground + 1.55),
                1 => target + Vector::Y * (rim + 0.75),
                _ => target + Vector::Y * (rim + 0.3),
            };
            if phase == 0 && at.y - 0.15 > rim + 0.2 {
                phase = 1;
            } else if phase == 1 && flat(at).distance(target) < 0.3 {
                phase = 2;
            } else if phase == 2 && at.y - 0.15 < rim + 0.12 && r.physics.bodies[r.props[w].body].linvel().length() < 0.4 {
                down = t;
                break;
            }
            if std::env::var_os("LIFT_TRACE").is_some() && (r.tick - t0) % 25 == 0 {
                let eye = r.eye(&r.players[&1]);
                eprintln!("  t {t:.2} at {at:.2?} held {} phase {phase} puller {puller:.2?} eye {eye:.2?}", r.players[&1].grab.is_some());
            }
            drive(&mut r, &mut seq, &[(1, Input { yaw, pitch: 20., pull: Some(puller.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
        }
        let _ = r.action(1, Action::PropRelease);
        // The player steps back off the pan's column so only the weight is weighed.
        stand_at(&mut r, 1, flat(c) + out * 3.5 + Vector::Y * (ground + 0.9));
        steps(&mut r, 3.);
        let s = scales(&r, i);
        let added = [s.left, s.right][high] - before[high];
        eprintln!("lift {kg} kg {}: clear of the rim at {cleared:.2} s, highest centre {highest:.2} m, let go on the pan at {down:.2} s, scale +{added} kg (rim {:.2})", if side { "from the side" } else { "from the floor" }, rim - ground);
        (cleared, highest, down, added)
    }

    #[test]
    fn one_player_lifts_the_heavy_weights_onto_the_pan_that_rides_high() {
        for (kg, side) in [(50, false), (50, true), (30, true), (30, false)] {
            let (cleared, highest, down, added) = lift_onto_raised_pan(kg, side);
            assert!(cleared < 3., "{kg} kg (side {side}): clear of the raised pan's rim within 3 s, was {cleared}");
            assert!(highest > 1.0, "{kg} kg (side {side}): lifted to over a metre, was {highest:.2}");
            assert!(down < 8., "{kg} kg (side {side}): set on the pan within 8 s, was {down}");
            assert_eq!(added, kg, "{kg} kg (side {side}): the scale weighs it at what it weighs");
        }
    }

    #[test]
    fn a_held_scale_weight_is_still_heavy_and_other_heavy_things_carry_as_before() {
        // The lift helps a weight up only; across, a heavier one is still slower (its mass is unchanged), and let go it
        // falls at g. A sack is not a weight: it still takes two (a_sack_takes_two...).
        let (mut r, i) = room_at(2, Difficulty::Easy, "scales");
        { let away = r.map.point([200., 0.9, -40.]); stand_at(&mut r, 2, away); }
        steps(&mut r, 6.);
        let d = def(&r, i);
        let values = scales(&r, i).values;
        let ground = r.map.point([0., 0., 0.]).y;
        let mut across = Vec::new();
        for kg in [10, 50] {
            let w = d.props[2 + values.iter().position(|v| *v == kg).unwrap()];
            assert!((r.physics.bodies[r.props[w].body].mass() - (0.5 + kg as f32 * 0.04)).abs() < 1e-3, "{kg} kg keeps its mass");
            let spot = Vector::new(r.map.point([200., 0., -33.]).x, ground + 0.16, r.map.point([200., 0., -33.]).z);
            put(&mut r, w, spot);
            stand_at(&mut r, 1, spot + Vector::new(-1.6, 0.74, 0.));
            steps(&mut r, 0.5);
            let mut seq = 7000 + kg as u32 * 100;
            drive(&mut r, &mut seq, &[(1, Input { yaw: 90., pitch: 40., ..Default::default() })]);
            r.action(1, Action::PropGrab { prop: w, point: None }).unwrap();
            let up = spot + Vector::new(0., 1.2, 0.);
            for _ in 0..crate::ticks(2.5) {
                drive(&mut r, &mut seq, &[(1, Input { yaw: 90., pitch: 10., pull: Some(up.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
            }
            let from = r.physics.bodies[r.props[w].body].translation();
            let aside = from + Vector::new(0., 0., 1.5);
            for _ in 0..crate::ticks(0.5) {
                drive(&mut r, &mut seq, &[(1, Input { yaw: 90., pitch: 10., pull: Some(aside.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() })]);
            }
            let moved = r.physics.bodies[r.props[w].body].translation().z - from.z;
            r.action(1, Action::PropRelease).unwrap();
            steps(&mut r, 0.02);
            let v1 = r.physics.bodies[r.props[w].body].linvel().y;
            steps(&mut r, 0.1);
            let fall = (r.physics.bodies[r.props[w].body].linvel().y - v1) / 0.1;
            eprintln!("{kg} kg: held at {:.2} m, moved {moved:.2} m across in 0.5 s, let go it gains {fall:.2} m/s² downward", from.y - ground);
            assert!(fall < -8.5, "{kg} kg let go falls at g (no lift left once out of the hand): {fall:.2}");
            across.push(moved);
            stand_at(&mut r, 1, spot + Vector::new(-6., 0.74, 0.));
            steps(&mut r, 2.);
        }
        assert!(across[1] < across[0] * 0.85, "the 50 kg weight is slower to carry across than the 10 kg one: {across:?}");
    }
}
