// The drinks on the tables are things of the world like any other (props.rs): one takes a cup with the
// stock grabber, carries it, sets it down, knocks it over, throws it. What is in it is the server's to
// know: three sips, gone at once if the cup is tipped past lying on its side or its holder throws the
// drink out of it (a splash, and whoever stands in the way of it is told so). An empty cup left alone
// goes back to its table full, and so in time does a full one left lying about.

/// The client's models, in the order the tables are laid: `Map::drinks[i]` is of kind `i % 6`.
pub const CUP_KINDS: [&str; 6] = ["drink_cocoa", "drink_latte", "drink_tea", "drink_mulled", "drink_sparkling", "drink_berry"];
/// Half the height and the radius of each vessel as a cylinder.
const CUP_SHAPE: [(f32, f32); 6] = [(0.08, 0.064), (0.075, 0.10), (0.0725, 0.085), (0.09, 0.052), (0.13, 0.038), (0.105, 0.058)];
const CUP_SIPS: u8 = 3;
/// A splash carries this far, and this wide of where its thrower looks.
const SPLASH_REACH: f32 = 3.;
const SPLASH_HALF_ANGLE_COS: f32 = 0.906;
/// An empty cup is back on its table, full, this long after it was let alone; a full one that is not
/// where it belongs, after this long.
const CUP_REFILL_TICKS: u32 = 20 * TICK_HZ;
const CUP_TIDY_TICKS: u32 = 120 * TICK_HZ;

#[derive(Clone, Serialize)]
struct Drink {
    /// Which prop is the cup.
    prop: usize,
    /// Who holds it (the first of them), or 0.
    owner: i32,
    sips: u8,
    sip_tick: u64,
    serial: u64,
    /// How many times it has been emptied on the floor, and the last of them: where (world), which
    /// way, whether it was thrown, and who was in the way.
    spilt: u32,
    spill: [f32; 6],
    thrown: bool,
    hit: Vec<i32>,
    #[serde(skip)]
    idle: u32,
    // For how many ticks it has been tipped far enough to run out.
    #[serde(skip)]
    tipped: u32,
}
impl Map {
    /// The cups as props, after the authored ones (whose indices the quest rooms know by heart).
    fn lay_cups(&mut self) {
        self.first_cup = self.props.len();
        for (i, at) in self.drinks.iter().enumerate() {
            let (half_height, radius) = CUP_SHAPE[i % 6];
            self.props.push(PropDef {
                kind: CUP_KINDS[i % 6].into(),
                shape: PropShape::Cylinder { half_height, radius },
                mass: 0.3,
                // The place is marked a finger's breadth above the cloth.
                position: [at[0], at[1] - 0.006 + half_height, at[2]],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.8,
                restitution: 0.05,
            });
        }
    }
}
impl Room {
    fn drinks_new(map: &Map) -> Vec<Drink> {
        // A map whose props were put together by hand (a test's) has no cups laid.
        if !(0..map.drinks.len()).all(|i| map.props.get(map.first_cup + i).is_some_and(|p| p.kind == CUP_KINDS[i % 6])) {
            return vec![];
        }
        (0..map.drinks.len())
            .map(|i| Drink { prop: map.first_cup + i, owner: 0, sips: CUP_SIPS, sip_tick: 0, serial: 0, spilt: 0, spill: [0.; 6], thrown: false, hit: vec![], idle: 0, tipped: 0 })
            .collect()
    }
    fn drink_held(&self, actor: i32, drink: usize) -> Result<usize> {
        let d = self.drinks.get(drink).ok_or("invalid_drink")?;
        let holds = self.players.get(&actor).ok_or("not_joined")?.grab.as_ref().is_some_and(|g| g.prop == d.prop);
        if holds { Ok(d.prop) } else { Err("not_holding_drink".into()) }
    }
    fn drink_sip(&mut self, actor: i32, drink: usize) -> Result<()> {
        self.drink_held(actor, drink)?;
        let tick = self.tick;
        let d = &mut self.drinks[drink];
        if d.sips == 0 {
            return Err("drink_empty".into());
        }
        if d.serial > 0 && tick.saturating_sub(d.sip_tick) < TICK_HZ as u64 * 2 {
            return Err("drink_cooldown".into());
        }
        d.sips -= 1;
        d.sip_tick = tick;
        d.serial += 1;
        Ok(())
    }
    /// The holder throws what is in the cup the way they look.
    fn drink_splash(&mut self, actor: i32, drink: usize) -> Result<()> {
        let prop = self.drink_held(actor, drink)?;
        if self.drinks[drink].sips == 0 {
            return Err("drink_empty".into());
        }
        let p = &self.players[&actor];
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= 9) else {
            return Err("no_aim".into());
        };
        let way = aim(input.yaw, input.pitch);
        let from = self.physics.bodies[self.props[prop].body].translation();
        let eye = self.eye(p);
        let mut hit: Vec<i32> = self
            .players
            .iter()
            .filter(|(other, q)| {
                let to = self.physics.bodies[q.body].translation() - eye;
                **other != actor && !q.role.flying && to.length() <= SPLASH_REACH && to.length() > 0.01 && to.normalize().dot(way) >= SPLASH_HALF_ANGLE_COS
            })
            .map(|(other, _)| *other)
            .collect();
        hit.sort_unstable();
        let d = &mut self.drinks[drink];
        d.sips = 0;
        d.spilt += 1;
        d.spill = [from.x, from.y, from.z, way.x, way.y, way.z];
        d.thrown = true;
        d.hit = hit;
        Ok(())
    }
    /// After the physics step: who holds each cup, what a tipped cup has lost, and the tidying.
    fn drinks_step(&mut self) {
        let mut changed = false;
        for i in 0..self.drinks.len() {
            let index = self.drinks[i].prop;
            let owner = self.prop_holders(index).min().unwrap_or(0);
            let prop = &self.props[index];
            let body = &mut self.physics.bodies[prop.body];
            let up = *body.rotation() * Vector::Y;
            let at = body.translation();
            let d = &mut self.drinks[i];
            if d.owner != owner {
                d.owner = owner;
                changed = true;
            }
            // Lying on its side for a third of a second, the drink runs out the way the mouth points. In
            // the hand a cup swings about on the end of an arm and keeps its drink; turned right over
            // there, it is poured out.
            d.tipped = if up.y < if owner != 0 { -0.2 } else { 0.25 } { d.tipped + 1 } else { 0 };
            if d.sips > 0 && d.tipped >= TICK_HZ / 3 {
                let mouth = at + up * CUP_SHAPE[i % 6].0;
                let way = Vector::new(up.x, 0., up.z).try_normalize().unwrap_or(Vector::ZERO);
                d.sips = 0;
                d.spilt += 1;
                d.spill = [mouth.x, mouth.y, mouth.z, way.x, -0.4, way.z];
                d.thrown = false;
                d.hit.clear();
                changed = true;
            }
            if owner != 0 {
                d.idle = 0;
                continue;
            }
            d.idle += 1;
            let astray = at.distance(prop.home.translation) > 0.6 || up.y < 0.9;
            if (d.sips == 0 && d.idle > CUP_REFILL_TICKS) || (astray && d.idle > CUP_TIDY_TICKS) {
                body.set_position(prop.home, true);
                body.set_linvel(Vector::ZERO, true);
                body.set_angvel(Vector::ZERO, true);
                d.sips = CUP_SIPS;
                d.idle = 0;
                changed = true;
            }
        }
        if changed {
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod drinks_regression {
    use super::*;
    /// A room with player 1 standing by the first table, looking at its first cup.
    fn room(guests: i32) -> (Room, usize) {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        let cup = map["drinks"][0].clone();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([cup[0].as_f64().unwrap() + 0.9 + i as f64 * 0.7, 0.55, cup[2].as_f64().unwrap() + 0.9]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let first = map.first_cup;
        let mut r = Room::new("drinks".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..60 {
            r.step();
        }
        (r, first)
    }
    fn look(r: &mut Room, actor: i32, seq: u32, at: Vector) {
        let p = &r.players[&actor];
        let to = at - r.eye(p);
        let (yaw, pitch) = (to.x.atan2(to.z).to_degrees(), (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees());
        r.input(actor, Input { seq, yaw, pitch, ..Default::default() }).unwrap();
    }
    fn take(r: &mut Room, actor: i32, seq: &mut u32, prop: usize) {
        let at = r.physics.bodies[r.props[prop].body].translation();
        *seq += 1;
        look(r, actor, *seq, at);
        r.step();
        r.action(actor, Action::PropGrab { prop, point: None }).unwrap_or_else(|e| panic!("taking the cup: {e}"));
        for _ in 0..30 {
            *seq += 1;
            look(r, actor, *seq, at + Vector::Y * 0.5);
            r.step();
        }
    }
    #[test]
    fn the_cups_are_things_of_the_world() {
        let (r, first) = room(1);
        assert_eq!(r.props.len(), first + 30, "thirty cups after the authored props");
        let defs = r.prop_defs();
        assert_eq!(defs[first]["kind"], "drink_cocoa");
        assert_eq!(defs[first + 4]["kind"], "drink_sparkling");
        let s = r.snapshot();
        assert_eq!(s["drinks"].as_array().unwrap().len(), 30);
        assert_eq!(s["drinks"][0]["prop"], first);
        assert_eq!(s["drinks"][0]["sips"], 3);
        // They stand on their tables, upright and at rest.
        for d in &r.drinks {
            let body = &r.physics.bodies[r.props[d.prop].body];
            assert!((*body.rotation() * Vector::Y).y > 0.99 && body.translation().distance(r.props[d.prop].home.translation) < 0.03, "cup {} has not stayed on its table", d.prop);
        }
    }
    #[test]
    fn a_cup_is_drunk_from_only_in_the_hand() {
        let (mut r, first) = room(2);
        let mut seq = 0;
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0 }).unwrap_err(), "not_holding_drink");
        assert_eq!(r.action(1, Action::DrinkSip { drink: 30 }).unwrap_err(), "invalid_drink");
        take(&mut r, 1, &mut seq, first);
        assert_eq!(r.snapshot()["drinks"][0]["owner"], 1);
        assert_eq!(r.action(2, Action::DrinkSip { drink: 0 }).unwrap_err(), "not_holding_drink");
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0 }).unwrap_err(), "drink_cooldown");
        r.tick += 60;
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        r.tick += 60;
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        r.tick += 60;
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0 }).unwrap_err(), "drink_empty");
        assert_eq!(r.snapshot()["drinks"][0]["sips"], 0);
        assert_eq!(r.snapshot()["drinks"][0]["serial"], 3);
    }
    #[test]
    fn a_drink_thrown_wets_whoever_stands_in_the_way() {
        let (mut r, first) = room(3);
        let mut seq = 0;
        take(&mut r, 1, &mut seq, first);
        // Look at guest 2 and throw; guest 3 stands behind the thrower's shoulder.
        let two = r.physics.bodies[r.players[&2].body].translation();
        seq += 1;
        look(&mut r, 1, seq, two);
        r.step();
        r.action(1, Action::DrinkSplash { drink: 0 }).unwrap();
        let s = r.snapshot();
        let d = &s["drinks"][0];
        assert_eq!(d["sips"], 0);
        assert_eq!(d["spilt"], 1);
        assert_eq!(d["thrown"], true);
        assert_eq!(d["hit"], json!([2]), "the one looked at, and nobody else");
        assert_eq!(r.action(1, Action::DrinkSplash { drink: 0 }).unwrap_err(), "drink_empty");
        assert_eq!(r.action(2, Action::DrinkSplash { drink: 1 }).unwrap_err(), "not_holding_drink");
    }
    #[test]
    fn a_cup_is_carried_by_its_rim_without_flying_off() {
        // As the game's grabber does it: held by the point the crosshair met (the rim, off the
        // centre of a body of 300 g) and pulled to a point that swings about in front of the eye.
        let (mut r, first) = room(1);
        let mut seq = 0;
        let body = r.props[first].body;
        let at = r.physics.bodies[body].translation();
        seq += 1;
        look(&mut r, 1, seq, at);
        r.step();
        let rim = at + Vector::new(0.07, 0.06, 0.);
        r.action(1, Action::PropGrab { prop: first, point: Some(rim.to_array()) }).unwrap_or_else(|e| panic!("taking the cup: {e}"));
        let (mut worst, mut fastest, mut lowest) = (0f32, 0f32, 1f32);
        for step in 0..(8 * TICK_HZ) {
            let t = step as f32 / TICK_HZ as f32;
            let eye = r.eye(&r.players[&1]);
            let pull = eye + Vector::new((t * 2.3).sin() * 0.9, 0.1 + (t * 1.7).sin() * 0.35, 1.3 + (t * 1.1).cos() * 0.5);
            seq += 1;
            r.input(1, Input { seq, yaw: (t * 40.).sin() * 30., pull: Some(pull.to_array()), turn: Some([0., 0., 0., 1.]), ..Default::default() }).unwrap();
            r.step();
            let b = &r.physics.bodies[body];
            assert!(r.players[&1].grab.is_some(), "the cup left the hand at {t:.2} s, {:.1} m away", b.translation().distance(eye));
            if step > TICK_HZ {
                worst = worst.max(b.translation().distance(pull));
                fastest = fastest.max(b.linvel().length());
                lowest = lowest.min((*b.rotation() * Vector::Y).y);
            }
        }
        assert!(worst < 0.6, "the cup strayed {worst:.2} m from the hand");
        assert!(fastest < 6., "the cup went at {fastest:.1} m/s in the hand");
        assert!(lowest > 0.7, "carried upright, the cup leaned to {lowest:.2}");
        assert_eq!(r.snapshot()["drinks"][0]["sips"], 3, "carried, it has not spilt");
    }
    #[test]
    fn a_cup_waved_about_anyhow_stays_in_the_room() {
        // Whatever the hand does with it (through the table, into the wall, by a corner of the cup,
        // turned every which way), a cup stays a cup: in reach while held, inside the hall always.
        for kind in 0..6usize {
            let (mut r, first) = room(1);
            let mut seq = 0;
            let prop = first + kind;
            let body = r.props[prop].body;
            let home = r.physics.bodies[body].translation();
            let (hh, rad) = CUP_SHAPE[kind];
            let mut rng = 0x9e3779b9u32.wrapping_mul(kind as u32 + 1);
            let mut next = move || {
                rng ^= rng << 13;
                rng ^= rng >> 17;
                rng ^= rng << 5;
                rng as f32 / u32::MAX as f32 * 2. - 1.
            };
            let (mut fastest, mut furthest) = (0f32, 0f32);
            let mut pull = home;
            let mut turn = [0., 0., 0., 1.];
            for step in 0..(20 * TICK_HZ) {
                let eye = r.eye(&r.players[&1]);
                let at = r.physics.bodies[body].translation();
                if r.players[&1].grab.is_none() {
                    seq += 1;
                    look(&mut r, 1, seq, at);
                    r.step();
                    let _ = r.action(1, Action::PropGrab { prop, point: Some((at + Vector::new(rad * next(), hh * next(), rad * next())).to_array()) });
                }
                if step % 7 == 0 {
                    pull = eye + Vector::new(next() * 3.5, next() * 2., next() * 3.5);
                    let q = Rotation::from_rotation_x(next() * 3.) * Rotation::from_rotation_y(next() * 3.) * Rotation::from_rotation_z(next() * 3.);
                    turn = [q.x, q.y, q.z, q.w];
                }
                seq += 1;
                r.input(1, Input { seq, yaw: next() * 180., pitch: next() * 60., pull: Some(pull.to_array()), turn: Some(turn), ..Default::default() }).unwrap();
                r.step();
                let b = &r.physics.bodies[body];
                fastest = fastest.max(b.linvel().length());
                furthest = furthest.max(b.translation().distance(home));
            }
            eprintln!("cup {kind}: fastest {fastest:.1} m/s, furthest {furthest:.1} m from its table");
            assert!(fastest <= 12., "cup {kind} went at {fastest:.1} m/s");
            assert!(furthest < 9., "cup {kind} got {furthest:.1} m from its table");
        }
    }
    #[test]
    fn a_cup_knocked_over_is_empty_and_comes_back_full() {
        let (mut r, first) = room(1);
        // Laid on its side by whatever knocked it.
        let body = r.props[first].body;
        let at = r.physics.bodies[body].translation();
        r.physics.bodies[body].set_position(Pose::from_parts(at + Vector::Y * 0.1, Rotation::from_rotation_z(1.6)), true);
        for _ in 0..30 {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!(s["drinks"][0]["sips"], 0, "tipped over, it has run out");
        assert_eq!(s["drinks"][0]["spilt"], 1);
        assert_eq!(s["drinks"][0]["thrown"], false);
        assert_eq!(s["drinks"][1]["sips"], 3, "its neighbour has not");
        // Twenty seconds on it stands on its table again, full.
        for _ in 0..(21 * TICK_HZ) {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!(s["drinks"][0]["sips"], 3);
        let b = &r.physics.bodies[body];
        assert!((*b.rotation() * Vector::Y).y > 0.99 && b.translation().distance(r.props[first].home.translation) < 0.05);
    }
}
