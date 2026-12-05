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
/// One buys at the stall from this near its counter.
const STALL_REACH: f32 = 3.5;
/// A cup thrown full (props.rs) splashes where it comes down: the first tick its pace changes by more than this
/// beyond what falling does, or at the latest this long after it left the hand. Whoever stands this near
/// where it came down is in the splash. (On PhysX at 50 Hz a cup in the air changes pace beyond falling by 0.04 a
/// tick at most, its air damping, and 0.48 on the tick it leaves the hand; coming down on the snow, by 9.1.)
const CUP_LANDING_JOLT: f32 = 1.5;
const CUP_FLIGHT_TICKS: u32 = 4 * TICK_HZ;
const SPLASH_LANDED_REACH: f32 = 1.1;

/// The market stall: one cup of each kind in stock (out of sight under its floor, and fixed there), handed
/// over the counter for a token. In the map's own measure.
#[derive(Clone, Deserialize)]
pub struct StallDef {
    /// The middle of the counter's front edge: where one stands to buy.
    pub counter: [f32; 3],
    /// Where a cup can be set down on the counter (the top of it: a cup stands on these points).
    pub serve: Vec<[f32; 3]>,
    /// Where the stock is kept.
    pub stock: [f32; 3],
}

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
    /// Who bought it last (the stall's cups only).
    bought: i32,
    #[serde(skip)]
    idle: u32,
    // For how many ticks it has been tipped far enough to run out.
    #[serde(skip)]
    tipped: u32,
    // Thrown full and not come down yet.
    #[serde(skip)]
    flight: Option<Flight>,
}
#[derive(Clone)]
struct Flight {
    thrower: i32,
    ticks: u32,
    // Where it was and how it went at the end of the last tick.
    at: Vector,
    pace: Vector,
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
        // The stall's stock follows the tables' cups: one of each kind.
        if let Some(stall) = self.stall.as_ref().filter(|_| self.drinks.len() % 6 == 0) {
            for kind in 0..6 {
                let (half_height, radius) = CUP_SHAPE[kind];
                self.props.push(PropDef {
                    kind: CUP_KINDS[kind].into(),
                    shape: PropShape::Cylinder { half_height, radius },
                    mass: 0.3,
                    position: [stall.stock[0] + (kind as f32 - 2.5) * 0.3, stall.stock[1], stall.stock[2]],
                    rotation: prop_identity(),
                    pushable: true,
                    friction: 0.8,
                    restitution: 0.05,
                });
            }
        }
    }
    /// How many cups there are: the tables' and the stall's.
    pub(crate) fn cups(&self) -> usize {
        self.drinks.len() + if self.stall.is_some() && self.drinks.len() % 6 == 0 { 6 } else { 0 }
    }
}
impl Room {
    fn drinks_new(map: &Map) -> Vec<Drink> {
        // A map whose props were put together by hand (a test's) has no cups laid.
        if !(0..map.cups()).all(|i| map.props.get(map.first_cup + i).is_some_and(|p| p.kind == CUP_KINDS[i % 6])) {
            return vec![];
        }
        (0..map.cups())
            .map(|i| Drink { prop: map.first_cup + i, owner: 0, sips: CUP_SIPS, sip_tick: 0, serial: 0, spilt: 0, spill: [0.; 6], thrown: false, hit: vec![], bought: 0, idle: 0, tipped: 0, flight: None })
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
    /// The stall's stock stays put under its floor until it is bought.
    pub(crate) fn stall_stock(&mut self) {
        for drink in self.map.drinks.len()..self.drinks.len() {
            let prop = &self.props[self.drinks[drink].prop];
            let body = &mut self.physics.bodies[prop.body];
            body.set_position(prop.home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
            body.set_body_type(RigidBodyType::Fixed, true);
        }
    }
    /// A token for a cup of one's choice, set on the counter where the buyer stands.
    fn drink_buy(&mut self, actor: i32, kind: usize) -> Result<()> {
        let stall = self.map.stall.clone().ok_or("no_stall")?;
        let drink = self.map.drinks.len() + kind;
        if kind >= 6 || drink >= self.drinks.len() {
            return Err("invalid_drink".into());
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        if p.seat.is_some() || p.tumble.is_some() || at.distance(self.map.point(stall.counter)) > STALL_REACH {
            return Err("out_of_reach".into());
        }
        let index = self.drinks[drink].prop;
        // The one cup of this kind may be in somebody's hand still; left anywhere else, it is fetched back.
        if self.prop_holders(index).next().is_some() {
            return Err("drink_out".into());
        }
        // On the counter where the buyer stands, or the nearest place to it that is free.
        let cups: Vec<Vector> = self.drinks.iter().map(|d| self.physics.bodies[self.props[d.prop].body].translation()).collect();
        let spot = stall
            .serve
            .iter()
            .map(|s| self.map.point(*s))
            .filter(|s| cups.iter().enumerate().all(|(i, c)| i == drink || c.distance(*s) > 0.22))
            .min_by(|a, b| a.distance(at).total_cmp(&b.distance(at)))
            .ok_or("counter_full")?;
        self.token_spend(actor)?;
        let body = &mut self.physics.bodies[self.props[index].body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_position(Pose::from_translation(spot + Vector::Y * (CUP_SHAPE[kind].0 + 0.01)), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let d = &mut self.drinks[drink];
        d.sips = CUP_SIPS;
        // (One fetched out of the air is on the counter now, not coming down: its stop is no landing to spill it.)
        d.flight = None;
        d.idle = 0;
        d.tipped = 0;
        d.bought = actor;
        d.serial += 1;
        self.revision += 1;
        Ok(())
    }
    /// The holder throws what is in the cup the way they look.
    fn drink_splash(&mut self, actor: i32, drink: usize) -> Result<()> {
        let prop = self.drink_held(actor, drink)?;
        if self.drinks[drink].sips == 0 {
            return Err("drink_empty".into());
        }
        let p = &self.players[&actor];
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH) else {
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
    /// A cup has just been thrown (props.rs): if there is anything in it, it goes where the cup comes down.
    fn drink_thrown(&mut self, prop: usize, actor: i32, pace: Vector) {
        let at = self.physics.bodies[self.props[prop].body].translation();
        if let Some(d) = self.drinks.iter_mut().find(|d| d.prop == prop && d.sips > 0) {
            d.flight = Some(Flight { thrower: actor, ticks: 0, at, pace });
        }
    }
    /// After the physics step: who holds each cup, what a tipped cup has lost, and the tidying.
    fn drinks_step(&mut self) {
        let mut changed = false;
        let dt = 1. / TICK_HZ as f32;
        for i in 0..self.drinks.len() {
            let index = self.drinks[i].prop;
            let owner = self.prop_holders(index).min().unwrap_or(0);
            let prop = &self.props[index];
            let body = &self.physics.bodies[prop.body];
            let up = *body.rotation() * Vector::Y;
            let at = body.translation();
            let pace = body.linvel();
            // A cup in flight: caught, it keeps its drink; come down (its pace jolted by whatever it met), the drink
            // goes on the way it flew, splashing up from there. Put back by the server (it flew off the grounds), it is
            // simply put back.
            let mut landed: Option<(Flight, Vector)> = None;
            if let Some(f) = self.drinks[i].flight.as_mut() {
                let expected = f.pace + self.physics.gravity * dt;
                f.ticks += 1;
                if owner != 0 || at.distance(f.at + expected * dt) > 1. {
                    self.drinks[i].flight = None;
                } else if (pace - expected).length() > CUP_LANDING_JOLT || f.ticks > CUP_FLIGHT_TICKS {
                    landed = Some((f.clone(), at));
                    self.drinks[i].flight = None;
                } else {
                    f.at = at;
                    f.pace = pace;
                }
            }
            if let Some((f, at)) = landed.filter(|_| self.drinks[i].sips > 0) {
                let ahead = Vector::new(f.pace.x, 0., f.pace.z).try_normalize().unwrap_or(Vector::ZERO);
                let way = (ahead * 0.8 + Vector::Y * 0.45).normalize();
                let mut hit: Vec<i32> = self
                    .players
                    .iter()
                    .filter(|(other, q)| {
                        let body = self.physics.bodies[q.body].translation();
                        let half = q.half();
                        **other != f.thrower
                            && !q.role.flying
                            && Vector::new(body.x - at.x, 0., body.z - at.z).length() < SPLASH_LANDED_REACH
                            && at.y > body.y - half - 0.4
                            && at.y < body.y + half + 0.4
                    })
                    .map(|(other, _)| *other)
                    .collect();
                hit.sort_unstable();
                let d = &mut self.drinks[i];
                d.sips = 0;
                d.spilt += 1;
                d.spill = [at.x, at.y, at.z, way.x, way.y, way.z];
                d.thrown = true;
                d.hit = hit;
                changed = true;
            }
            let d = &mut self.drinks[i];
            if d.owner != owner {
                d.owner = owner;
                changed = true;
            }
            // Lying on its side for a third of a second, the drink runs out the way the mouth points. In
            // the hand a cup swings about on the end of an arm and keeps its drink; turned right over
            // there, it is poured out. (Tumbling through the air it is thrown, not poured.)
            d.tipped = if d.flight.is_none() && up.y < if owner != 0 { -0.2 } else { 0.25 } { d.tipped + 1 } else { 0 };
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
            // (When it goes back, and how: tidy.rs.)
            d.idle = if owner != 0 { 0 } else { d.idle + 1 };
        }
        if changed {
            self.revision += 1;
        }
    }
    /// A cup back where it is kept, full: on its table, or the stall's into stock (fixed there, and out of sight).
    fn cup_back(&mut self, drink: usize) {
        let prop = &self.props[self.drinks[drink].prop];
        let body = &mut self.physics.bodies[prop.body];
        body.set_position(prop.home, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        if drink >= self.map.drinks.len() {
            body.set_body_type(RigidBodyType::Fixed, true);
        }
        let d = &mut self.drinks[drink];
        d.sips = CUP_SIPS;
        d.flight = None;
        d.idle = 0;
        d.tipped = 0;
        self.revision += 1;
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
        for _ in 0..crate::ticks(2.) {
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
        for _ in 0..crate::ticks(1.) {
            *seq += 1;
            look(r, actor, *seq, at + Vector::Y * 0.5);
            r.step();
        }
    }
    /// A room with its guests standing at a place of the map's own (x, z), on the open ground.
    fn outdoors(guests: i32, at: [f64; 2]) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([at[0] - i as f64 * 0.8, 0.6, at[1]]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut r = Room::new("outdoors".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    #[test]
    fn every_market_serving_position_can_be_used() {
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.unwrap();
        assert_eq!(stall.serve.len(), CUP_KINDS.len());
        for (kind, spot) in stall.serve.iter().enumerate() {
            let mut room = outdoors(1, [stall.counter[0] as f64, spot[2] as f64]);
            let drink = room.map.drinks.len() + kind;
            room.action(1, Action::DrinkBuy { kind }).unwrap();
            for _ in 0..crate::ticks(1.5) {
                room.step();
            }
            let cup = room.drinks[drink].prop;
            let at = room.physics.bodies[room.props[cup].body].translation();
            assert!(at.distance(room.map.point(*spot)) < 0.2, "wrong serving position for {} at {at:?}", CUP_KINDS[kind]);
            let mut seq = 0;
            take(&mut room, 1, &mut seq, cup);
            room.action(1, Action::DrinkSip { drink }).unwrap();
            assert_eq!(room.drinks[drink].sips, 2);
        }
    }
    #[test]
    fn a_token_buys_a_cup_over_the_counter() {
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.clone().expect("the map has a stall");
        let mut r = outdoors(2, [stall.counter[0] as f64, stall.counter[2] as f64]);
        let tables = r.map.drinks.len();
        // In stock: under the floor, fixed, and nobody's.
        for d in &r.drinks[tables..] {
            let body = &r.physics.bodies[r.props[d.prop].body];
            assert!(body.body_type() == RigidBodyType::Fixed && body.translation().y < r.map.point(stall.counter).y - 1.5, "stock is out of sight");
        }
        assert_eq!(r.snapshot()["players"][0]["tokens"], 3);
        assert_eq!(r.action(1, Action::DrinkBuy { kind: 6 }).unwrap_err(), "invalid_drink");
        r.action(1, Action::DrinkBuy { kind: 3 }).unwrap();
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        let cup = r.drinks[tables + 3].prop;
        let body = &r.physics.bodies[r.props[cup].body];
        let at = body.translation();
        let nearest = stall.serve.iter().map(|s| r.map.point(*s).distance(at)).fold(f32::MAX, f32::min);
        assert!(body.body_type() == RigidBodyType::Dynamic && (*body.rotation() * Vector::Y).y > 0.99 && nearest < 0.2, "the cup stands on the counter: {nearest} from a place, at {at:?}");
        let s = r.snapshot();
        assert_eq!((s["players"][0]["tokens"].as_u64(), s["players"][1]["tokens"].as_u64()), (Some(2), Some(3)));
        assert_eq!((s["drinks"][tables + 3]["bought"].as_i64(), s["drinks"][tables + 3]["sips"].as_u64()), (Some(1), Some(3)));
        // It is a cup like any other: taken with the grab and drunk from.
        let mut seq = 0;
        take(&mut r, 1, &mut seq, cup);
        r.action(1, Action::DrinkSip { drink: tables + 3 }).unwrap();
        // While it is in somebody's hand there is no other of its kind to sell.
        assert_eq!(r.action(2, Action::DrinkBuy { kind: 3 }).unwrap_err(), "drink_out");
        assert_eq!(r.snapshot()["players"][1]["tokens"], 3, "nothing is taken for a cup that could not be sold");
        // Another kind is, on another place of the counter.
        r.action(2, Action::DrinkBuy { kind: 0 }).unwrap();
        r.action(2, Action::DrinkBuy { kind: 1 }).unwrap();
        r.action(2, Action::DrinkBuy { kind: 2 }).unwrap();
        assert_eq!(r.action(2, Action::DrinkBuy { kind: 4 }).unwrap_err(), "no_tokens");
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        let stood: Vec<Vector> = (0..3).map(|k| r.physics.bodies[r.props[r.drinks[tables + k].prop].body].translation()).collect();
        assert!(stood[0].distance(stood[1]) > 0.2 && stood[1].distance(stood[2]) > 0.2 && stood[0].distance(stood[2]) > 0.2, "three cups, three places: {stood:?}");
        // Let alone, a bought cup is back in stock within a couple of minutes, fixed again.
        for _ in 0..(CUP_TIDY_TICKS + 30) {
            r.step();
        }
        let body = &r.physics.bodies[r.props[r.drinks[tables].prop].body];
        assert!(body.body_type() == RigidBodyType::Fixed && body.translation().distance(r.props[r.drinks[tables].prop].home.translation) < 0.01, "back in stock");
        // Too far from the counter, nothing is sold.
        let far = r.physics.bodies[r.players[&1].body].translation() + Vector::new(-8., 0., 0.);
        r.physics.bodies[r.players[&1].body].set_translation(far, true);
        assert_eq!(r.action(1, Action::DrinkBuy { kind: 5 }).unwrap_err(), "out_of_reach");
    }
    #[test]
    fn one_sits_on_the_benches_and_the_logs() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        assert!(map.seats.len() > crate::MAP_SEATS, "seats out of doors follow the chairs");
        let bench = map.seats[crate::MAP_SEATS].position;
        let mut r = outdoors(2, [bench[0] as f64, bench[2] as f64 - 1.2]);
        let seat = crate::MAP_SEATS;
        assert_eq!(r.action(1, Action::Sit { seat: map.seats.len() }).unwrap_err(), "invalid_seat");
        r.action(1, Action::Sit { seat }).unwrap();
        assert_eq!(r.action(2, Action::Sit { seat }).unwrap_err(), "seat_occupied");
        r.action(2, Action::Sit { seat: seat + 1 }).unwrap();
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let s = r.snapshot();
        assert_eq!((s["players"][0]["seat"].as_u64(), s["seats"][seat].as_i64(), s["seats"][seat + 1].as_i64(), s["seats"].as_array().unwrap().len()), (Some(seat as u64), Some(1), Some(2), map.seats.len()));
        let sat = r.physics.bodies[r.players[&1].body].translation();
        assert!((sat - r.map.point(bench)).length() < 1.5, "sat at the bench: {sat:?}");
        // Both get up onto the ground: from neither place does one find oneself standing on the bench.
        for actor in [1, 2] {
            r.action(actor, Action::Stand).unwrap();
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let p = &r.players[&actor];
            let stood = r.physics.bodies[p.body].translation();
            assert!(p.seat.is_none() && r.seats[seat + actor as usize - 1] == 0 && p.grounded && (stood.y - 0.85 - r.map.point([0., -0.31, 0.]).y).abs() < 0.1, "guest {actor} stood up on the ground: {stood:?}");
        }
        // And from every seat out of doors, whoever sits there alone.
        for seat in crate::MAP_SEATS..map.seats.len() {
            let at = map.seats[seat].position;
            let mut r = outdoors(1, [at[0] as f64 + 0.9, at[2] as f64 + 0.9]);
            r.action(1, Action::Sit { seat }).unwrap_or_else(|e| panic!("seat {seat}: {e}"));
            r.step();
            r.action(1, Action::Stand).unwrap_or_else(|e| panic!("standing up from seat {seat}: {e}"));
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            let stood = r.physics.bodies[r.players[&1].body].translation();
            assert!((stood.y - 0.85 - r.map.point([0., -0.31, 0.]).y).abs() < 0.1, "from seat {seat} one stood up at {stood:?}");
        }
    }
    #[test]
    fn the_pond_is_ice_and_the_snow_is_not() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let sheet = &map.ice[0];
        let n = sheet.outline.len() as f32;
        let middle = [sheet.outline.iter().map(|p| p[0]).sum::<f32>() / n, sheet.outline.iter().map(|p| p[1]).sum::<f32>() / n];
        // Walk a second and a half east, let go, and see how far the body goes on.
        let glide = |at: [f32; 2]| {
            let mut r = outdoors(1, [at[0] as f64, at[1] as f64]);
            let mut seq = 0;
            for _ in 0..crate::ticks(1.5) {
                seq += 1;
                r.input(1, Input { seq, direction: [1., 0.], yaw: 90., ..Default::default() }).unwrap();
                r.step();
            }
            let let_go = r.physics.bodies[r.players[&1].body].translation();
            let pace = r.physics.bodies[r.players[&1].body].linvel().x;
            for _ in 0..crate::ticks(5.) {
                seq += 1;
                r.input(1, Input { seq, yaw: 90., ..Default::default() }).unwrap();
                r.step();
            }
            (pace, r.physics.bodies[r.players[&1].body].translation().x - let_go.x, r.envelope_trips)
        };
        let (pace, on_ice, trips) = glide([middle[0] - 3., middle[1]]);
        assert!(pace > 1.2 && pace < 2.01 && on_ice > 1.5 && on_ice < 3.5 && trips == [0; 2], "on the pond: let go at {pace} m/s, glided {on_ice} m, trips {trips:?}");
        let (pace, on_snow, _) = glide([middle[0] - 3., middle[1] + 12.]);
        // (The stock walk takes a third of a metre to stop anywhere.)
        assert!(pace > 1.95 && on_snow < 0.45 && on_ice > 4. * on_snow, "on the snow: let go at {pace} m/s, went on {on_snow} m (on the ice {on_ice} m)");
        // A crate on the ice rubs on next to nothing.
        let r = outdoors(1, [middle[0] as f64, middle[1] as f64]);
        assert!(r.map.icy(r.map.point([middle[0], 0., middle[1]]).x, r.map.point([0., -0.31, 0.]).y + 0.02, r.map.point([0., 0., middle[1]]).z) && !r.map.icy(r.map.point([middle[0], 0., 0.]).x, r.map.point([0., 2.0, 0.]).y, r.map.point([0., 0., middle[1]]).z), "ice is at the ground, not above it");
    }
    #[test]
    fn the_cups_are_things_of_the_world() {
        let (r, first) = room(1);
        assert_eq!(r.props.len() - r.map.lumps(), first + 36, "thirty cups on the tables and six in the stall after the authored props (and the snow after them)");
        let defs = r.prop_defs();
        assert_eq!(defs[first]["kind"], "drink_cocoa");
        assert_eq!(defs[first + 4]["kind"], "drink_sparkling");
        let s = r.snapshot();
        assert_eq!(s["drinks"].as_array().unwrap().len(), 36);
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
        assert_eq!(r.action(1, Action::DrinkSip { drink: 36 }).unwrap_err(), "invalid_drink");
        take(&mut r, 1, &mut seq, first);
        assert_eq!(r.snapshot()["drinks"][0]["owner"], 1);
        assert_eq!(r.action(2, Action::DrinkSip { drink: 0 }).unwrap_err(), "not_holding_drink");
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        assert_eq!(r.action(1, Action::DrinkSip { drink: 0 }).unwrap_err(), "drink_cooldown");
        r.tick += crate::ticks(2.);
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        r.tick += crate::ticks(2.);
        r.action(1, Action::DrinkSip { drink: 0 }).unwrap();
        r.tick += crate::ticks(2.);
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
    fn a_full_cup_thrown_splashes_where_it_comes_down_and_one_caught_keeps_its_drink() {
        // Out of doors on the open snow: guest 1 with three of the tables' cups at their feet, guest 2 four
        // metres to the west.
        let mut r = outdoors(2, [-30., -30.]);
        let me = r.physics.bodies[r.players[&1].body].translation();
        r.warp(2, me + Vector::new(-4., 0., 0.), None);
        let ground = r.map.point([0., -0.31, 0.]).y;
        for k in 0..3 {
            let body = r.props[r.drinks[k].prop].body;
            let b = &mut r.physics.bodies[body];
            b.set_position(Pose::from_translation(Vector::new(me.x - 1.0, ground + 0.15, me.z - 0.5 + k as f32 * 0.5)), true);
            b.set_linvel(Vector::ZERO, true);
        }
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
        let mut seq = 0;
        let aim_at = |r: &mut Room, seq: &mut u32, at: Vector| {
            *seq += 1;
            look(r, 1, *seq, at);
            r.step();
        };
        // Thrown at guest 2 half as hard as one can: it flies and splashes where it comes down, on guest 2.
        let cup = r.drinks[0].prop;
        take(&mut r, 1, &mut seq, cup);
        let two = r.physics.bodies[r.players[&2].body].translation();
        for _ in 0..30 {
            aim_at(&mut r, &mut seq, two);
        }
        r.action(1, Action::PropThrow { strength: 0.5 }).unwrap();
        assert_eq!(r.snapshot()["drinks"][0]["sips"], 3, "in the air it is full still");
        for _ in 0..crate::ticks(2.) {
            r.step();
            if r.drinks[0].spilt > 0 {
                break;
            }
        }
        let d = r.snapshot()["drinks"][0].clone();
        let at = Vector::new(d["spill"][0].as_f64().unwrap() as f32, d["spill"][1].as_f64().unwrap() as f32, d["spill"][2].as_f64().unwrap() as f32);
        let flat = |p: Vector, q: Vector| Vector::new(p.x - q.x, 0., p.z - q.z).length();
        assert!(d["sips"] == 0 && d["spilt"] == 1 && d["thrown"] == true && d["hit"] == json!([2]), "it splashed on guest 2: {d}");
        assert!(flat(at, two) < 1.5 && flat(at, me) > 2.5, "where it came down: {:.1} m from guest 2, {:.1} m from the thrower", flat(at, two), flat(at, me));
        // Tossed and caught again before it comes down, it keeps its drink.
        for _ in 0..THROW_EVERY {
            r.step();
        }
        let cup = r.drinks[1].prop;
        take(&mut r, 1, &mut seq, cup);
        r.action(1, Action::PropThrow { strength: 0. }).unwrap();
        let cup = r.physics.bodies[r.props[r.drinks[1].prop].body].translation();
        aim_at(&mut r, &mut seq, cup);
        r.action(1, Action::PropGrab { prop: r.drinks[1].prop, point: None }).expect("caught");
        for _ in 0..crate::ticks(2.) {
            seq += 1;
            look(&mut r, 1, seq, me + Vector::new(-1.5, 0.6, 0.));
            r.step();
        }
        assert!(r.drinks[1].sips == 3 && r.drinks[1].spilt == 0, "caught, it is full: {} sips, spilt {}", r.drinks[1].sips, r.drinks[1].spilt);
        r.action(1, Action::PropRelease).unwrap();
        // An empty cup thrown is a cup thrown.
        for _ in 0..THROW_EVERY {
            r.step();
        }
        r.drinks[2].sips = 0;
        let cup = r.drinks[2].prop;
        take(&mut r, 1, &mut seq, cup);
        for _ in 0..30 {
            aim_at(&mut r, &mut seq, two);
        }
        r.action(1, Action::PropThrow { strength: 1. }).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        assert_eq!(r.drinks[2].spilt, 0, "nothing in it, nothing splashes");
        // The old splash out of a held cup is still taken from clients that send it.
        assert_eq!(r.action(1, Action::DrinkSplash { drink: 2 }).unwrap_err(), "not_holding_drink");
    }
    #[test]
    fn a_cup_fetched_out_of_the_air_is_not_spilt_by_it() {
        // A full cup in the air that the server sets down somewhere close to where it was going (bought again over
        // the counter it was tossed at; put back on its table by the host's reset as it came down by it) has not come
        // down: it stays full. (The stop used to be taken for the landing and the drink splashed out.)
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.clone().expect("the map has a stall");
        let mut r = outdoors(2, [stall.counter[0] as f64, stall.counter[2] as f64]);
        let tables = r.map.drinks.len();
        let gone = |r: &Room, f: &Flight, prop: usize| {
            let now = r.physics.bodies[r.props[prop].body].translation();
            now.distance(f.at + (f.pace + r.physics.gravity / TICK_HZ as f32) / TICK_HZ as f32)
        };
        // Bought, taken, held over the counter and tossed at it; guest 2 buys that kind the tick after.
        r.action(1, Action::DrinkBuy { kind: 3 }).unwrap();
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        let (drink, mut seq) = (tables + 3, 0);
        let cup = r.drinks[drink].prop;
        take(&mut r, 1, &mut seq, cup);
        let counter = r.map.point(stall.counter);
        for _ in 0..crate::ticks(20. / 30.) {
            seq += 1;
            look(&mut r, 1, seq, counter);
            r.step();
        }
        r.action(1, Action::PropThrow { strength: 0. }).unwrap();
        r.step();
        let f = r.drinks[drink].flight.clone().expect("tossed full, it is in the air");
        r.action(2, Action::DrinkBuy { kind: 3 }).unwrap();
        let off = gone(&r, &f, cup);
        assert!(off < 1., "set up: fetched {off:.2} m from where it was going (it must be close enough to be taken for a landing)");
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let d = &r.drinks[drink];
        assert!(d.sips == CUP_SIPS && d.spilt == 0, "bought out of the air: {} sips, spilt {}", d.sips, d.spilt);
        // A table's cup coming down by its own place when the host puts the props back.
        let cup = r.drinks[0].prop;
        let home = r.props[cup].home.translation;
        let at = home + Vector::new(0.3, 0.4, 0.);
        let b = r.props[cup].body;
        r.physics.bodies[b].set_position(Pose::from_translation(at), true);
        r.physics.bodies[b].set_linvel(Vector::new(-2., -1., 0.), true);
        let f = Flight { thrower: 1, ticks: 1, at, pace: Vector::new(-2., -1., 0.) };
        r.drinks[0].flight = Some(f.clone());
        r.props_reset();
        let off = gone(&r, &f, cup);
        assert!(off < 1., "set up: put back {off:.2} m from where it was going");
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let d = &r.drinks[0];
        assert!(d.sips == CUP_SIPS && d.spilt == 0, "put back out of the air: {} sips, spilt {}", d.sips, d.spilt);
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
        for _ in 0..crate::ticks(1.) {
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
