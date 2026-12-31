use super::*;
fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("mouths".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); }
    r
}
fn stand(r: &mut Room, a: i32, at: Vector, yaw: f32, pitch: f32) {
    let p = &r.players[&a];
    r.physics.bodies[p.body].set_translation(at, true);
    let seq = p.last_seq + 1;
    r.input(a, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
}
fn hall(r: &Room) -> Vector { r.map.point([0., 0.85, -5.]) }
/// In whose hand a cup is, for a step that only looks.
fn holder(r: &mut Room, a: i32, drink: usize) {
    let prop = r.drinks[drink].prop;
    let body = &r.physics.bodies[r.props[prop].body];
    let rotation = *body.rotation();
    let at = body.translation();
    for p in r.players.values_mut() { p.grab = None; }
    let eye = r.eye(&r.players[&a]);
    // Held where it is reached from: taken by the ordinary action, close by.
    r.physics.bodies[r.props[prop].body].set_translation(eye + aim(0., 0.) * 1.0, true);
    let seq = r.players[&a].last_seq + 1;
    let keep = r.players[&a].input.clone().unwrap();
    r.input(a, Input { seq, yaw: 0., pitch: 0., ..Default::default() }).unwrap();
    r.step();
    r.step();
    r.action(a, Action::PropGrab { prop, point: None }).unwrap();
    r.input(a, Input { seq: seq + 1, yaw: keep.yaw, pitch: keep.pitch, crouch: keep.crouch, ..Default::default() }).unwrap();
    let body = &mut r.physics.bodies[r.props[prop].body];
    body.set_translation(at, true);
    body.set_rotation(rotation, true);
}
/// Tips a cup with its lip here, running out the way it leans, and holds it so until it is empty.
fn pour(r: &mut Room, drink: usize, lip: Vector, lean: Vector, pace: Vector) {
    let kind = drink % 6;
    let (h, w) = CUP_LIP[kind];
    let axis = Vector::Y.cross(lean).normalize();
    let turn = Rotation::from_axis_angle(axis, 1.75);
    let up = turn * Vector::Y;
    let radial = (up * up.y - Vector::Y).normalize();
    for _ in 0..crate::ticks(4.) {
        let body = &mut r.physics.bodies[r.props[r.drinks[drink].prop].body];
        body.set_rotation(turn, true);
        body.set_translation(lip - up * (h - CUP_SHAPE[kind].0) - radial * w, true);
        body.set_linvel(pace, true);
        body.set_angvel(Vector::ZERO, true);
        r.drinks_step();
        if r.drinks[drink].sips == 0 { return; }
    }
    panic!("drink {drink} has not run out: {}", r.drinks[drink].amount);
}
fn mouth(r: &Room, a: i32) -> Vector { r.mouth(&r.players[&a]).0 }

#[test]
fn all_six_are_drunk_from_over_ones_own_open_mouth() {
    for drink in 0..6 {
        let mut r = room(1);
        let at = hall(&r);
        stand(&mut r, 1, at, 0., -60.);
        holder(&mut r, 1, drink);
        let lip = r.eye(&r.players[&1]) + aim(0., -60.) * 0.95;
        pour(&mut r, drink, lip, Vector::NEG_Z, Vector::ZERO);
        let d = &r.drinks[drink];
        let g = d.gulp.unwrap_or_else(|| panic!("drink {drink} missed"));
        assert_eq!((g.actor, g.of, d.sips, d.spilt), (1, 3, 0, 0));
        assert!(g.sips >= 2, "most of it: {g:?}");
        // Once: what is drunk is not there to sip.
        assert_eq!(r.drink_sip(1, drink, false).unwrap_err(), "drink_empty");
        assert_eq!(r.drinks[drink].serial, 0, "it is no sip");
        assert_eq!(r.tokens(1), 3);
    }
}
#[test]
fn a_miss_to_the_side_and_the_back_of_the_head_are_spills_as_before() {
    let mut r = room(1);
    let at = hall(&r);
    stand(&mut r, 1, at, 0., -30.);
    holder(&mut r, 1, 0);
    let lip = mouth(&r, 1) + Vector::new(0.75, 0.4, 0.);
    pour(&mut r, 0, lip, Vector::X, Vector::ZERO);
    assert_eq!((r.drinks[0].gulp, r.drinks[0].spilt, r.drinks[0].sips), (None, 0, 0));
    // From behind, over the crown, and level with it.
    for (up, back) in [(0.35, 0.45), (0.05, 0.6)] {
        let mut r = room(1);
        stand(&mut r, 1, at, 0., 0.);
        holder(&mut r, 1, 0);
        let head = r.mouth(&r.players[&1]).2;
        pour(&mut r, 0, head + Vector::new(0., up, -back), Vector::Z, Vector::Z * 1.5);
        assert_eq!((r.drinks[0].gulp, r.drinks[0].spilt), (None, 0), "{up} {back}");
    }
}
#[test]
fn looking_down_the_mouth_is_closed_to_what_falls_and_a_little_left_is_a_little_drunk() {
    let mut r = room(1);
    let at = hall(&r);
    stand(&mut r, 1, at, 0., 60.);
    holder(&mut r, 1, 0);
    let head = r.mouth(&r.players[&1]).2;
    pour(&mut r, 0, head + Vector::Y * 0.5, Vector::NEG_Z, Vector::ZERO);
    assert_eq!(r.drinks[0].gulp, None);
    // One sip left, and the stream half beside the mouth.
    let mut r = room(1);
    stand(&mut r, 1, at, 0., -50.);
    holder(&mut r, 1, 0);
    r.drinks[0].sips = 1;
    let lip = mouth(&r, 1) + Vector::new(0., 0.4, 0.05);
    pour(&mut r, 0, lip, Vector::NEG_Z, Vector::ZERO);
    let g = r.drinks[0].gulp.unwrap();
    assert_eq!((g.sips, g.of), (1, 1));
    let mut r = room(2);
    let mut shares = vec![];
    for x in 0..12 {
        stand(&mut r, 1, at, 0., 0.);
        let lip = mouth(&r, 1) + Vector::new(x as f32 * 0.03, 0.4, 0.05);
        shares.push(r.drink_mouthful(None, 2, lip, Vector::NEG_Y * 1.1, 3, 0.12).map_or(0, |g| g.sips));
    }
    eprintln!("MOUTH shares by 3 cm: {shares:?}");
    assert!(shares.contains(&3) && shares.iter().any(|s| (1..3).contains(s)) && shares[11] == 0);
}
#[test]
fn crouched_or_seated_the_mouth_is_where_the_head_is() {
    let mut r = room(1);
    let at = hall(&r);
    stand(&mut r, 1, at, 0., -50.);
    let high = mouth(&r, 1);
    let seq = r.players[&1].last_seq + 1;
    r.input(1, Input { seq, yaw: 0., pitch: -50., crouch: true, ..Default::default() }).unwrap();
    for _ in 0..30 { let s = r.players[&1].last_seq + 1; r.input(1, Input { seq: s, yaw: 0., pitch: -50., crouch: true, ..Default::default() }).unwrap(); r.step(); }
    let low = mouth(&r, 1);
    assert!(high.y - low.y > 0.4, "{high:?} {low:?}");
    assert!(r.drink_mouthful(None, 1, low + Vector::new(0., 0.45, 0.1), Vector::NEG_Y * 1.1, 3, 0.12).is_some());
    let mut r = room(1);
    let seat = r.map.seats.iter().find(|s| r.map.point(s.position).distance(r.map.point([0., 0.9, -5.])) < 9.).unwrap().index;
    let to = r.map.point(r.map.seats[seat].position);
    r.physics.bodies[r.players[&1].body].set_translation(to, true);
    r.action(1, Action::Sit { seat }).unwrap();
    let s = r.players[&1].last_seq + 1;
    r.input(1, Input { seq: s, yaw: 0., pitch: -50., ..Default::default() }).unwrap();
    r.step();
    let m = mouth(&r, 1);
    let g = r.drink_mouthful(None, 1, m + Vector::new(0., 0.45, 0.1), Vector::NEG_Y * 1.1, 3, 0.12).unwrap();
    assert_eq!((g.actor, g.sips), (1, 3));
}
#[test]
fn a_friend_is_given_to_drink_poured_flung_or_thrown() {
    let at = hall(&room(1));
    // Poured from above in front of them.
    let mut r = room(2);
    stand(&mut r, 1, at, 0., 0.);
    stand(&mut r, 2, at + Vector::Z * 1.3, 180., -30.);
    holder(&mut r, 1, 2);
    let lip = mouth(&r, 2) + Vector::new(0., 0.35, -0.06);
    pour(&mut r, 2, lip, Vector::Z, Vector::ZERO);
    assert_eq!(r.drinks[2].gulp.map(|g| (g.actor, g.of)), Some((2, 3)));
    // Flung at their face with the key; and at the back of their head.
    for (facing, drinks) in [(180., true), (0., false)] {
        let mut r = room(2);
        stand(&mut r, 1, at, 0., 0.);
        holder(&mut r, 1, 0);
        stand(&mut r, 2, at + Vector::Z * 2.0, facing, 0.);
        let eye = r.eye(&r.players[&1]);
        r.physics.bodies[r.props[r.drinks[0].prop].body].set_translation(eye + Vector::new(0., 0.05, 0.9), true);
        r.drink_splash(1, 0).unwrap();
        assert_eq!(r.drinks[0].hit, vec![2]);
        assert_eq!(r.drinks[0].gulp.map(|g| g.actor), drinks.then_some(2), "{facing}");
    }
    // A thrown cup loses it on the way to them.
    let mut r = room(2);
    stand(&mut r, 1, at, 0., 0.);
    stand(&mut r, 2, at + Vector::Z * 2.4, 180., 0.);
    let prop = r.drinks[0].prop;
    let from = mouth(&r, 2) + Vector::new(0., 0.12, -1.2);
    r.physics.bodies[r.props[prop].body].set_translation(from, true);
    r.drink_thrown(prop, 1, Vector::Z * 8.);
    pour(&mut r, 0, from, Vector::Z, Vector::Z * 8.);
    assert_eq!(r.drinks[0].gulp.map(|g| g.actor), Some(2));
    // Behind a wall nobody is given anything, and a full cup forgets the last mouthful.
    r.cup_back(0);
    assert_eq!(r.drinks[0].gulp, None);
}
#[test]
fn a_wall_between_keeps_the_drink_and_the_cup_itself_does_not() {
    let mut r = room(1);
    let at = hall(&r);
    stand(&mut r, 1, at, 0., -50.);
    let lip = mouth(&r, 1) + Vector::new(0., 0.4, 0.05);
    let body = r.props[r.drinks[0].prop].body;
    r.physics.bodies[body].set_body_type(RigidBodyType::Fixed, true);
    pour(&mut r, 0, lip, Vector::NEG_Z, Vector::ZERO);
    r.step();
    r.drinks[0].sips = 3;
    pour(&mut r, 0, lip, Vector::NEG_Z, Vector::ZERO);
    assert!(r.drinks[0].gulp.is_some(), "a cup that stands fast is no wall");
    // Another cup that stands fast between the two is one.
    let other = r.props[r.drinks[6].prop].body;
    r.physics.bodies[other].set_body_type(RigidBodyType::Fixed, true);
    let between = (lip + mouth(&r, 1)) * 0.5;
    r.physics.bodies[other].set_translation(between, true);
    r.step();
    r.drinks[0].sips = 3;
    pour(&mut r, 0, lip, Vector::NEG_Z, Vector::ZERO);
    assert_eq!(r.drinks[0].gulp, None);
}
