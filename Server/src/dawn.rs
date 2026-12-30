// The lemon tree's other side. As in the film the doorway flag selects the
// collision group. Stay within the compact motion packet's signed centimetres.
const DAWN_AT: [f32; 3] = [-230., -60., -110.];
const DAWN_REACH: f32 = 45.;
const DAWN_FLIGHT: u64 = crate::ticks(12.);
const DAWN_EMPTY: u64 = crate::ticks(90.);
pub const DAWN_KEY: &str = "StarlightCabaret.dawn";
pub const DAWN_USE: &str = "StarlightCabaret.dawn.use";

#[derive(serde::Deserialize)]
struct DawnPlan {
    solids: Vec<[f32; 8]>,
    // Points at ground level. Only 'entry' is in the estate frame.
    entry: [f32; 3],
    spawn: [f32; 3],
    buds: [[f32; 3]; 5],
    summit: [f32; 3],
    stand: [f32; 3],
    exit: [f32; 3],
    walk: Vec<[f32; 3]>,
}

fn dawn_plan() -> &'static DawnPlan {
    static PLAN: std::sync::OnceLock<DawnPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/dawn.json")).expect("invalid dawn garden"))
}

fn install_dawn(physics: &mut PhysicsWorld, map: &Map) -> Option<Vector> {
    map.colliders.iter().find(|c| c.name == "Fixture moon door lintel")?;
    let centre = map.point(DAWN_AT);
    for &[x, y, z, w, h, d, yaw, pitch] in &dawn_plan().solids {
        let turn = Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians());
        physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .position(Pose::from_parts(centre + Vector::new(x, y, z), turn))
                .collision_groups(door_groups(true))
                .friction(0.7)
                .build(),
        );
    }
    Some(centre)
}

fn in_dawn(door: Vector, at: Vector) -> bool {
    far_west(door, at) && at.z - door.z < -55. - 24.35
}

impl Player {
    fn in_dawn(&self, door: Option<Vector>, at: Vector) -> bool {
        self.in_doorway() && door.is_some_and(|d| in_dawn(d, at))
    }
}

// Use and jump travel on separate channels. Either may arrive first. Both
// must happen at this same bud and the motor must actually launch the guest.
#[derive(Default)]
struct DawnLeap {
    used_until: u64,
    jumped_until: u64,
}

#[derive(Default)]
struct DawnGarden {
    centre: Option<Vector>,
    buds: [u64; 5],
    finale: u64,
    empty_since: Option<u64>,
    leaps: BTreeMap<i32, DawnLeap>,
    // Guests without a wardrobe can still ride the wind. These marks
    // expire with the connection and never grant a costume.
    temporary: BTreeMap<i32, u8>,
}

impl DawnGarden {
    fn marks(&self, quests: &FineryQuests, p: &Player, actor: i32) -> Option<u8> {
        match p.finery_identity {
            Some(id) => quests.dawn.get(&id),
            None => self.temporary.get(&actor),
        }.copied()
    }

    // A jump from a flower rides its thermal over the arch. The arc is a
    // function of distance, so prediction can resume from any snapshot.
    // A collision that stops the forward motion breaks the ride.
    fn wind(&self, feet: Vector, velocity: Vector, marks: u8, launch: bool) -> Option<Vector> {
        const SPEED: f32 = 9.;
        let dt = crate::physics::STEP;
        let local = feet - self.centre?;
        let plan = dawn_plan();
        for (i, bud) in plan.buds.iter().enumerate() {
            if marks & (1 << i) == 0 {
                continue;
            }
            let from = Vector::from_array(*bud);
            let q = local - from;
            let delta = Vector::from_array(plan.walk[i + 2]) - from;
            let length = delta.x.hypot(delta.z);
            let axis = Vector::new(delta.x, 0., delta.z) / length;
            let along = q.dot(axis);
            let side = Vector::new(q.x, 0., q.z) - axis * along;
            if launch {
                if q.x.hypot(q.z) > 1.15 || q.y.abs() > 0.4 {
                    continue;
                }
            } else if velocity.dot(axis) < 7.5 || !(-1.2..length).contains(&along)
                || side.length_squared() > 2. || !(-0.5..13.).contains(&q.y)
            {
                continue;
            }
            if length - along <= 0.85 {
                return Some(Vector::Y * -4.);
            }
            let u = ((along + 1.2 + SPEED * dt) / (length + 1.2)).clamp(0., 1.);
            let height = delta.y * u + 6.25 * (std::f32::consts::PI * u).sin();
            return Some(axis * SPEED - side * 3. + Vector::Y * ((height - q.y) / dt).clamp(-14., 19.));
        }
        None
    }

    fn launch(&mut self, actor: i32, feet: Vector, tick: u64) {
        if self.buds[1] != 0 && self.centre.is_some_and(|centre| dawn_near(feet - centre, dawn_plan().buds[2], 1.65, 0.7)) {
            self.leaps.entry(actor).or_default().jumped_until = tick + crate::ticks(0.95);
        }
    }
}

fn dawn_near(feet: Vector, at: [f32; 3], reach: f32, height: f32) -> bool {
    let q = feet - Vector::from_array(at);
    q.x.hypot(q.z) <= reach && (-0.5..=height).contains(&q.y)
}

impl Room {
    fn dawn_put(&self, state: &mut Value) {
        if self.dawn.centre.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("dawn"));
        state["implemented"].as_array_mut().unwrap().push(json!("dawn_wind"));
        let stamp = |t| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let mut times = self.dawn.buds.map(stamp).to_vec();
        times.push(stamp(self.dawn.finale));
        state["properties"][DAWN_KEY] = json!(times);
    }

    fn dawn_arrive(&mut self, actor: i32, centre: Vector) {
        let foot = centre + Vector::from_array(dawn_plan().spawn);
        let mut spots = vec![foot + Vector::Y * 0.95];
        for (count, radius) in [(6, 0.9), (12, 1.8)] {
            for i in 0..count {
                let angle = std::f32::consts::TAU * i as f32 / count as f32;
                spots.push(foot + Vector::new(angle.sin() * radius, 0.95, angle.cos() * radius));
            }
        }
        let to = self.glass_spot(actor, true, spots);
        self.warp(actor, to, None);
        self.players.get_mut(&actor).unwrap().set_doorway(&mut self.physics, true);
        self.dawn.leaps.remove(&actor);
        self.dawn.empty_since = None;
    }

    fn dawn_leave(&mut self, actor: i32) {
        // Centre aisle, clear of the movable pots, then outside the east door.
        let entry = self.map.point(dawn_plan().entry);
        let spots = [1.25, 2.1, 0.4, 3.85, 4.75, 5.65].into_iter()
            .map(|x| entry + Vector::new(x, 0.95, 0.)).collect();
        let to = self.glass_spot(actor, false, spots);
        self.warp(actor, to, None);
        self.dawn.leaps.remove(&actor);
    }

    fn dawn_open(&mut self, actor: i32, k: usize) {
        // A second visitor may answer a flower again without rewinding the
        // shared animation or claiming the same flower twice.
        let first = self.dawn.buds[k] == 0;
        if first {
            self.dawn.buds[k] = self.tick.max(1);
        }
        let mask = if let Some(who) = self.finery_person(actor) {
            self.finery_quests.dawn.entry(who).or_default()
        } else {
            self.dawn.temporary.entry(actor).or_default()
        };
        let earned = *mask & (1 << k) == 0;
        *mask |= 1 << k;
        if first || earned {
            self.revision += 1;
        }
    }

    fn dawn_use(&mut self, actor: i32, action: i64) -> Result<()> {
        let centre = self.dawn.centre.ok_or("unsupported_property")?;
        let plan = dawn_plan();
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.removed || self.is_jailed(actor) || p.mine || p.wing.is_some() || p.seat.is_some()
            || p.role.flying || p.role.visit.is_some() || p.tumble.is_some()
            || self.quest.party.active(actor) || self.activities.riding(&actor)
        {
            return Err("mechanism_busy".into());
        }
        let at = self.physics.bodies[p.body].translation();
        let feet = at - Vector::Y * p.half();
        if action == 0 {
            if p.in_doorway() || !dawn_near(feet - self.map.point(plan.entry), [0.; 3], 0.95, 0.4) {
                return Err("out_of_reach".into());
            }
            if !p.crouched || !p.grounded {
                return Err("mechanism_busy".into());
            }
            self.dawn_arrive(actor, centre);
            return Ok(());
        }
        if !p.in_dawn(self.library_door, at) {
            return Err("out_of_reach".into());
        }
        let feet = feet - centre;
        let near = |point| dawn_near(feet, point, 1.65, 0.7);
        match action {
            1..=5 => {
                let k = action as usize - 1;
                if !dawn_near(feet, plan.buds[k], 1.65, if k == 2 { 2.15 } else { 0.7 }) {
                    return Err("out_of_reach".into());
                }
                if k > 0 && self.dawn.buds[k - 1] == 0 {
                    return Err("mechanism_busy".into());
                }
                if k == 2 {
                    let leap = self.dawn.leaps.entry(actor).or_default();
                    if leap.jumped_until < self.tick.max(1) {
                        leap.used_until = self.tick + crate::ticks(0.25);
                        return Ok(());
                    }
                } else if !p.grounded || (k == 1 || k == 3) && !p.crouched {
                    return Err("mechanism_busy".into());
                }
                self.dawn_open(actor, k);
            }
            6 if near(plan.summit) => {
                if !p.grounded || self.dawn.buds[4] == 0 || self.dawn.finale != 0 {
                    return Err("mechanism_busy".into());
                }
                self.dawn.finale = self.tick.max(1);
                self.revision += 1;
            }
            7 if near(plan.spawn) || near(plan.exit) => self.dawn_leave(actor),
            _ => return Err("out_of_reach".into()),
        }
        Ok(())
    }

    fn dawn_tick(&mut self) {
        let Some(centre) = self.dawn.centre else { return };
        let now = self.tick;
        let mut occupied = false;
        let mut fallen = Vec::new();
        let mut answered = Vec::new();
        for (&actor, p) in &self.players {
            if p.removed || !p.in_doorway() {
                continue;
            }
            let at = self.physics.bodies[p.body].translation();
            if !p.in_dawn(self.library_door, at) {
                continue;
            }
            occupied = true;
            let feet = at - centre - Vector::Y * p.half();
            if feet.y < -4. {
                fallen.push(actor);
                continue;
            }
            if self.dawn.buds[1] == 0 || p.tumble.is_some() || p.role.flying || self.quest.party.active(actor)
                || !dawn_near(feet, dawn_plan().buds[2], 1.65, 2.15)
            {
                self.dawn.leaps.remove(&actor);
                continue;
            }
            if let Some(leap) = self.dawn.leaps.get_mut(&actor)
                && leap.jumped_until >= now && leap.used_until >= now
            {
                leap.used_until = 0;
                answered.push(actor);
            }
        }
        for actor in fallen {
            self.dawn_arrive(actor, centre);
        }
        for actor in answered {
            self.dawn_open(actor, 2);
        }
        if occupied {
            self.dawn.empty_since = None;
        } else if self.dawn.buds[0] != 0 && now >= *self.dawn.empty_since.get_or_insert(now) + DAWN_EMPTY {
            self.dawn = DawnGarden { centre: Some(centre), ..Default::default() };
            self.finery_quests.dawn.clear();
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod dawn_tests {
    use super::*;

    fn room(n: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("garden".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=n {
            r.join_fixture(actor, format!("guest-{actor}")).unwrap();
        }
        r
    }
    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn ask(r: &mut Room, actor: i32, key: &str, value: i64) -> Result<()> {
        r.action(actor, Action::Property { key: key.into(), expected: Value::Null, value: json!(value) })
    }
    fn use_at(r: &mut Room, actor: i32, action: i64) -> Result<()> {
        ask(r, actor, DAWN_USE, action)
    }
    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn feet(r: &Room, actor: i32) -> Vector {
        let p = &r.players[&actor];
        r.physics.bodies[p.body].translation() - r.dawn.centre.unwrap() - Vector::Y * p.half()
    }
    fn step(r: &mut Room, actor: i32, direction: [f32; 2], crouch: bool, jump: bool) {
        r.input(actor, Input { seq: r.tick as u32 + 1, direction, crouch, jump, ..Default::default() }).unwrap();
        r.step();
    }
    fn crouch(r: &mut Room, actor: i32) {
        for _ in 0..crate::ticks(0.65) {
            step(r, actor, [0.; 2], true, false);
        }
        assert!(r.players[&actor].crouched);
    }
    fn enter(r: &mut Room, actor: i32) {
        r.warp(actor, r.map.point(dawn_plan().entry) + Vector::Y * 0.95, None);
        wait(r, 0.45);
        assert!(use_at(r, actor, 0).is_err(), "requires crouch");
        crouch(r, actor);
        use_at(r, actor, 0).unwrap();
        wait(r, 0.4);
        assert_eq!(r.finery_place(actor).map(|p| p.0), Some(5));
        assert!(r.players[&actor].grounded && r.glass_inside().is_empty() && r.film_inside().is_empty());
    }
    fn walk(r: &mut Room, actor: i32, to: [f32; 3]) {
        for _ in 0..crate::ticks(15.) {
            let q = feet(r, actor);
            let (dx, dz) = (to[0] - q.x, to[2] - q.z);
            let d = dx.hypot(dz);
            if d < 0.35 && (q.y - to[1]).abs() < 0.35 {
                step(r, actor, [0.; 2], false, false);
                wait(r, 0.3);
                return;
            }
            step(r, actor, [dx / d.max(1.), dz / d.max(1.)], false, false);
        }
        panic!("blocked walking to {to:?} at {:?}", feet(r, actor));
    }

    #[test]
    fn guests_without_a_wardrobe_can_ride_but_never_lend_their_marks() {
        let mut r = room(1);
        r.players.get_mut(&1).unwrap().finery_identity = None;
        enter(&mut r, 1);
        walk(&mut r, 1, dawn_plan().buds[0]);
        use_at(&mut r, 1, 1).unwrap();
        assert_eq!(row(&r, 1)["dawn_buds"], 1);
        step(&mut r, 1, [0.; 2], false, true);
        wait(&mut r, 2.4);
        assert!(dawn_near(feet(&r, 1), dawn_plan().buds[1], 1.1, 0.3));
        assert!(r.finery_quests.dawn.is_empty());
        r.leave(1).unwrap();
        assert!(r.dawn.temporary.is_empty());
    }

    #[test]
    fn the_wind_carries_five_jumps_only_from_your_own_open_flowers() {
        let mut r = room(2);
        enter(&mut r, 1);
        let plan = dawn_plan();
        walk(&mut r, 1, plan.buds[0]);
        r.dawn_open(2, 0);
        step(&mut r, 1, [0.; 2], false, true);
        // Release the key after the ordinary jump so the next press is a new edge.
        let mut ordinary = 0.0f32;
        for _ in 0..crate::ticks(1.) {
            step(&mut r, 1, [0.; 2], false, false);
            ordinary = ordinary.max(feet(&r, 1).y - plan.buds[0][1]);
        }
        assert!((0.5..3.).contains(&ordinary), "ordinary jump: {ordinary}");
        assert!(r.players[&1].grounded && dawn_near(feet(&r, 1), plan.buds[0], 1., 0.3));
        let trips = r.envelope_trips;
        for i in 0..5 {
            r.dawn_open(1, i);
            step(&mut r, 1, [0.; 2], false, true);
            let mut peak = 0.0f32;
            for _ in 0..crate::ticks(2.4) {
                step(&mut r, 1, [0.; 2], false, false);
                peak = peak.max(feet(&r, 1).y - plan.buds[i][1]);
            }
            assert!(peak > 7., "flight {i}: {peak}, {:?}", feet(&r, 1));
            assert_eq!(r.envelope_trips, trips, "flight {i} was clamped by the walking limits");
            assert!(r.players[&1].grounded && dawn_near(feet(&r, 1), plan.walk[i + 2], 1.1, 0.3), "landing {i}: {:?}", feet(&r, 1));
        }
    }

    #[test]
    fn from_the_lemon_tree_to_the_sun_and_back_on_foot() {
        let mut r = room(2);
        let plan = dawn_plan();
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("dawn")));
        assert_eq!(r.snapshot()["properties"][DAWN_KEY], json!([0, 0, 0, 0, 0, 0]));
        assert!(use_at(&mut r, 1, 0).is_err());
        assert!(use_at(&mut r, 1, 6).is_err());
        assert!(ask(&mut r, 1, FINERIES_KEY, 51).is_err());
        ask(&mut r, 1, FINERIES_KEY, 2).unwrap();
        enter(&mut r, 1);
        assert!(use_at(&mut r, 1, 1).is_err());
        assert!(use_at(&mut r, 1, 0).is_err());
        assert!(use_at(&mut r, 1, 8).is_err());
        for &to in plan.walk.iter().skip(1) {
            walk(&mut r, 1, to);
            let Some(k) = plan.buds.iter().position(|&b| b == to) else { continue };
            match k {
                1 | 3 => {
                    assert!(use_at(&mut r, 1, k as i64 + 1).is_err());
                    crouch(&mut r, 1);
                }
                2 => {
                    use_at(&mut r, 1, 3).unwrap();
                    wait(&mut r, 0.3);
                    assert_eq!(r.dawn.buds[k], 0, "use alone does not count");
                    step(&mut r, 1, [0.; 2], false, true);
                    wait(&mut r, 0.4);
                    assert!(feet(&r, 1).y > to[1] + 0.5);
                }
                _ => {}
            }
            use_at(&mut r, 1, k as i64 + 1).unwrap();
            assert_ne!(r.dawn.buds[k], 0);
            assert_eq!(row(&r, 1)["dawn_buds"], (1 << (k + 1)) - 1);
            wait(&mut r, 0.55);
        }
        use_at(&mut r, 1, 6).unwrap();
        assert!(use_at(&mut r, 1, 6).is_err());
        assert!(r.snapshot()["properties"][DAWN_KEY].as_array().unwrap().iter().all(|v| v != 0));
        wait(&mut r, 11.8);
        assert!(r.activities.finery[5].is_none(), "bird still in flight");
        wait(&mut r, 0.4);
        assert_eq!(row(&r, 1)["fineries"], 128);
        assert_eq!(r.snapshot()["properties"][FINERIES_KEY], json!([0, 0, 0, 0, 1, 0]));
        assert!(ask(&mut r, 1, FINERIES_KEY, 51).is_err(), "must approach stand");
        walk(&mut r, 1, plan.stand);
        ask(&mut r, 1, FINERIES_KEY, 51).unwrap();
        wait(&mut r, 0.2);
        assert_eq!(row(&r, 1)["fineries"], 128 | 5 << 4);
        assert_eq!(row(&r, 1)["passive"], 0);
        assert_eq!(row(&r, 1)["plume"], 1);
        assert!(row(&r, 1).get("reel").is_none());
        assert!(r.action(2, Action::Costume { preset: 59 }).is_err());
        ask(&mut r, 1, FINERIES_KEY, 50).unwrap();
        assert_eq!(row(&r, 1)["fineries"], 128);
        r.action(1, Action::Costume { preset: 59 }).unwrap();
        walk(&mut r, 1, plan.exit);
        use_at(&mut r, 1, 7).unwrap();
        wait(&mut r, 0.7);
        assert!(r.players[&1].grounded && !r.players[&1].in_doorway());
        assert_eq!(r.physics.colliders[r.players[&1].collider].collision_groups(), door_groups(false));
        let mut later = room(0);
        later.activities.set_estate(serde_json::from_value(serde_json::to_value(r.estate()).unwrap()).unwrap());
        later.join_fixture(9, "guest-1".into()).unwrap();
        ask(&mut later, 9, FINERIES_KEY, 2).unwrap();
        assert_eq!(row(&later, 9)["fineries"], 128 | 5 << 4);
        assert_eq!(row(&later, 9)["costume"], 5);
        assert!(later.finery_release(5));
        assert_eq!(row(&later, 9)["fineries"], 0);
    }

    #[test]
    fn two_guests_share_the_bloom_but_not_their_progress() {
        let mut r = room(2);
        let plan = dawn_plan();
        enter(&mut r, 1);
        enter(&mut r, 2);
        assert!(feet(&r, 1).distance(feet(&r, 2)) > 0.7, "separate arrivals");
        walk(&mut r, 1, plan.buds[0]);
        use_at(&mut r, 1, 1).unwrap();
        let first = r.dawn.buds[0];
        walk(&mut r, 1, plan.buds[1]);
        crouch(&mut r, 1);
        use_at(&mut r, 1, 2).unwrap();
        walk(&mut r, 2, plan.buds[0]);
        use_at(&mut r, 2, 1).unwrap();
        use_at(&mut r, 2, 1).unwrap();
        assert_eq!(r.dawn.buds[0], first);
        assert_eq!(row(&r, 2)["finery_progress"][5], 1);
        assert_eq!(row(&r, 1)["finery_progress"][5], 2);

        walk(&mut r, 1, plan.buds[2]);
        // A reliable request precedes the tick input by 200 ms.
        use_at(&mut r, 1, 3).unwrap();
        wait(&mut r, 0.2);
        assert_eq!(r.dawn.buds[2], 0);
        step(&mut r, 1, [0.; 2], false, true);
        wait(&mut r, 0.65);
        assert_ne!(r.dawn.buds[2], 0);
        r.leave(1).unwrap();
        r.join_fixture(1, "new-guest".into()).unwrap();
        r.join_fixture(3, "guest-1".into()).unwrap();
        assert_eq!(row(&r, 1)["finery_progress"][5], 0);
        assert_eq!(row(&r, 3)["dawn_buds"], 7);
        assert_eq!(row(&r, 2)["dawn_buds"], 1);
        // A fall returns us to the first platform. The first buds stay open.
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.dawn.centre.unwrap() - 5. * Vector::Y, true);
        wait(&mut r, 0.65);
        assert!(feet(&r, 2).distance(Vector::from_array(plan.spawn)) < 0.3);
        use_at(&mut r, 2, 7).unwrap();
        wait(&mut r, 0.55);
        assert!(r.players[&2].grounded && !r.players[&2].in_doorway());
        let empty = r.dawn.empty_since.unwrap();
        r.tick = empty + DAWN_EMPTY - 2;
        r.step();
        assert_eq!(r.dawn.buds[0], first);
        r.step();
        assert_eq!(r.dawn.buds, [0; 5]);
        assert_eq!(row(&r, 3)["finery_progress"][5], 0);
    }

    #[test]
    fn skipping_a_bud_or_spectating_does_not_award_the_suit() {
        let mut r = room(1);
        let plan = dawn_plan();
        enter(&mut r, 1);
        walk(&mut r, 1, plan.buds[0]);
        walk(&mut r, 1, plan.buds[1]);
        crouch(&mut r, 1);
        assert!(use_at(&mut r, 1, 2).is_err());
        assert_eq!(r.dawn.buds, [0; 5]);
        for &to in plan.walk.iter().skip(3) {
            walk(&mut r, 1, to);
        }
        assert!(use_at(&mut r, 1, 6).is_err());
        assert!(use_at(&mut r, 1, 7).is_err());
        r.dawn.buds = [r.tick; 5];
        use_at(&mut r, 1, 6).unwrap();
        wait(&mut r, 12.5);
        assert!(r.activities.finery[5].is_none());
        assert!(ask(&mut r, 1, FINERIES_KEY, 51).is_err());
        assert!(r.action(1, Action::Costume { preset: 59 }).is_err());
    }
}
