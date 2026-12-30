// The New Year's clock. The hand is a moving scoring line, not a rigid body:
// missing a jump never pushes another guest off the plaza.
const MIDNIGHT_AT: [f32; 3] = [-230., -60., 210.];
const MIDNIGHT_ENTRY: [f32; 3] = [3.65, 0.47, 6.3];
const MIDNIGHT_EXIT: [f32; 3] = [-4.4, 0., -9.55];
const MIDNIGHT_STAND: [f32; 3] = [4.4, 0., -9.55];
const MIDNIGHT_RIM: f32 = 11.8;
const MIDNIGHT_PRESENT: u64 = crate::ticks(4.);
const MIDNIGHT_FIREWORKS: u64 = crate::ticks(24.);
const MIDNIGHT_EMPTY: u64 = crate::ticks(45.);
pub const MIDNIGHT_KEY: &str = "StarlightCabaret.midnight";
pub const MIDNIGHT_USE: &str = "StarlightCabaret.midnight.use";

fn install_midnight(physics: &mut PhysicsWorld, map: &Map) -> Option<Vector> {
    map.colliders.iter().find(|c| c.name == "Fixture moon door lintel")?;
    let centre = map.point(MIDNIGHT_AT);
    physics.colliders.insert(
        ColliderBuilder::cylinder(0.25, 12.)
            .translation(centre - Vector::Y * 0.25)
            .collision_groups(door_groups(true))
            .friction(0.7)
            .build(),
    );
    let step = std::f32::consts::TAU / 48.;
    for i in 0..48 {
        let yaw = i as f32 * step;
        let radial = Vector::new(yaw.sin(), 0., yaw.cos());
        physics.colliders.insert(
            ColliderBuilder::cuboid(0.82, 2., 0.1)
                .position(Pose::from_parts(centre + radial * (MIDNIGHT_RIM + 0.1) + Vector::Y * 2., Rotation::from_rotation_y(yaw)))
                .collision_groups(door_groups(true))
                .friction(0.)
                .build(),
        );
    }
    Some(centre)
}

fn in_midnight(door: Vector, at: Vector) -> bool {
    far_west(door, at) && at.z - door.z > 155. - 24.35
}

impl Player {
    fn in_midnight(&self, door: Option<Vector>, at: Vector) -> bool {
        self.in_doorway() && door.is_some_and(|d| in_midnight(d, at))
    }
}

#[derive(Default)]
struct Midnight {
    centre: Option<Vector>,
    started: u64,
    score: u8,
    last_hit: u64,
    last_actor: i32,
    finale: u64,
    empty_since: Option<u64>,
    // Only a successful motor impulse arms a jump. One crossing consumes it.
    jumping: std::collections::BTreeSet<i32>,
    // A reconnect keeps personal marks but never an airborne jump.
    marks: BTreeMap<u64, u8>,
    qualified: Vec<u64>,
}

impl Midnight {
    // Two turns at four seconds, four at 3.2 seconds, then 2.6 seconds.
    // Reduce in integer ticks so even a clock left spinning for days stays precise.
    fn turn(elapsed: u64) -> f32 {
        let slow = crate::ticks(4.);
        let medium = crate::ticks(3.2);
        let fast = crate::ticks(2.6);
        let (t, period) = if elapsed < 2 * slow {
            (elapsed, slow)
        } else if elapsed < 2 * slow + 4 * medium {
            (elapsed - 2 * slow, medium)
        } else {
            (elapsed - 2 * slow - 4 * medium, fast)
        };
        (t % period) as f32 / period as f32
    }

    fn crosses(feet: Vector, elapsed: u64) -> bool {
        if feet.y <= 0.14 || !(2.4..=9.6).contains(&feet.x.hypot(feet.z)) {
            return false;
        }
        // Clockwise from +Z. Sweep both sides of the network tolerance,
        // including the seam at twelve and the two changes in speed.
        let slack = crate::ticks(0.12);
        let before = Self::turn(elapsed.saturating_sub(slack));
        let after = Self::turn(elapsed + slack);
        let bearing = feet.x.atan2(feet.z) / std::f32::consts::TAU;
        let arc = (after - before).rem_euclid(1.);
        let offset = (bearing - before).rem_euclid(1.);
        offset <= arc + 1e-6 || offset >= 1. - 1e-6
    }
}

impl Room {
    fn midnight_put(&self, state: &mut Value) {
        if self.midnight.centre.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("midnight"));
        let stamp = |t| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let m = &self.midnight;
        state["properties"][MIDNIGHT_KEY] = json!([stamp(m.started), m.score, stamp(m.last_hit), m.last_actor, stamp(m.finale)]);
    }

    fn midnight_use(&mut self, actor: i32, action: i64) -> Result<()> {
        let centre = self.midnight.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.removed || self.is_jailed(actor) || p.mine || p.wing.is_some() || p.seat.is_some()
            || p.role.flying || p.role.visit.is_some() || p.tumble.is_some()
            || self.quest.party.active(actor) || self.activities.riding(&actor)
        {
            return Err("mechanism_busy".into());
        }
        let position = self.physics.bodies[p.body].translation();
        let feet = position - Vector::Y * p.half();
        let entry = self.map.point(MIDNIGHT_ENTRY);
        let inside = p.in_midnight(self.library_door, position);
        if action == 0 && !p.in_doorway() && dawn_near(feet - entry, [0.; 3], 0.97, 0.4) {
            if !p.grounded || !p.crouched {
                return Err("mechanism_busy".into());
            }
            // Fan out along the safe rim. The first visitor faces the centre from -Z.
            let spots = (0..64).map(|i| {
                let a = (i + 1) as i32 / 2 * if i % 2 == 0 { -1 } else { 1 };
                let yaw = a as f32 * std::f32::consts::TAU / 64.;
                centre + Vector::new(10.55 * yaw.sin(), 0.95, -10.55 * yaw.cos())
            }).collect();
            let to = self.glass_spot(actor, true, spots);
            self.warp(actor, to, None);
            self.players.get_mut(&actor).unwrap().set_doorway(&mut self.physics, true);
            if self.midnight.started == 0 {
                self.midnight.started = self.tick.max(1);
            }
            self.midnight.empty_since = None;
        } else if action == 1 && inside && dawn_near(feet - centre, MIDNIGHT_EXIT, 1.65, 0.7) {
            let spots = (0..5).map(|i| entry + Vector::new(-0.9 * i as f32, 0.95, 0.)).collect();
            let to = self.glass_spot(actor, false, spots);
            self.warp(actor, to, None);
        } else {
            return Err("out_of_reach".into());
        }
        self.midnight.jumping.remove(&actor);
        Ok(())
    }

    fn midnight_award(&mut self) {
        // First to two marks who is still here at the fireworks. The safe rim
        // and centre count too, so it is safe to approach the stand immediately.
        for i in 0..self.midnight.qualified.len() {
            let who = self.midnight.qualified[i];
            if self.activities.finery.iter().flatten().any(|f| f.who == who) {
                continue;
            }
            let guest = self.players.iter().find(|(a, p)| {
                p.finery_identity == Some(who) && !p.removed && !p.role.flying && p.role.visit.is_none()
                    && !self.quest.party.active(**a)
                    && p.in_midnight(self.library_door, self.physics.bodies[p.body].translation())
            });
            if let Some((&actor, _)) = guest {
                self.finery_arrived(actor, 6);
                break;
            }
        }
    }

    fn midnight_tick(&mut self) {
        if self.midnight.started == 0 {
            return;
        }
        let Some(centre) = self.midnight.centre else { return };
        let now = self.tick;
        let m = &mut self.midnight;
        let mut occupied = false;
        for (&actor, p) in &self.players {
            let at = self.physics.bodies[p.body].translation();
            if p.removed || !p.in_midnight(self.library_door, at) {
                m.jumping.remove(&actor);
                continue;
            }
            occupied = true;
            if m.finale != 0 || p.grounded || p.tumble.is_some() || p.role.flying || p.role.visit.is_some() || self.quest.party.active(actor) {
                m.jumping.remove(&actor);
                continue;
            }
            if !m.jumping.contains(&actor) || !Midnight::crosses(at - centre - Vector::Y * p.half(), now.saturating_sub(m.started)) {
                continue;
            }
            m.jumping.remove(&actor);
            m.score += 1;
            m.last_hit = now;
            m.last_actor = actor;
            if let Some(who) = p.finery_identity {
                let count = m.marks.entry(who).or_default();
                if *count < 2 {
                    *count += 1;
                    if *count == 2 {
                        m.qualified.push(who);
                    }
                }
            }
            if m.score == 12 {
                m.finale = now;
                m.jumping.clear();
            }
            self.revision += 1;
        }
        if occupied {
            m.empty_since = None;
        }
        let abandoned = !occupied && now >= *m.empty_since.get_or_insert(now) + MIDNIGHT_EMPTY;
        if abandoned || m.finale != 0 && now >= m.finale + MIDNIGHT_FIREWORKS {
            self.midnight = Midnight { centre: Some(centre), started: if occupied { now } else { 0 }, ..Default::default() };
            self.revision += 1;
        } else if m.finale != 0 && now == m.finale + MIDNIGHT_PRESENT && self.activities.finery[6].is_none() {
            self.midnight_award();
        }
    }
}

#[cfg(test)]
mod midnight_tests {
    use super::*;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("chimes".into(), map, 7).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }

    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }

    fn ask(r: &mut Room, actor: i32, key: &str, value: i64) -> Result<()> {
        r.action(actor, Action::Property { key: key.into(), expected: Value::Null, value: json!(value) })
    }

    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }

    fn feet(r: &Room, actor: i32) -> Vector {
        let p = &r.players[&actor];
        let centre = if p.in_doorway() { r.midnight.centre.unwrap() } else { r.map.point([0.; 3]) };
        r.physics.bodies[p.body].translation() - centre - Vector::Y * p.half()
    }

    fn step(r: &mut Room, actor: i32, direction: [f32; 2], crouch: bool, jump: bool) {
        r.input(actor, Input { seq: r.tick as u32 + 1, direction, crouch, jump, ..Default::default() }).unwrap();
        r.step();
    }

    fn walk(r: &mut Room, actor: i32, x: f32, z: f32) {
        for _ in 0..crate::ticks(10.) {
            let q = feet(r, actor);
            let (dx, dz) = (x - q.x, z - q.z);
            let distance = dx.hypot(dz);
            if distance < 0.26 {
                step(r, actor, [0.; 2], false, false);
                wait(r, 0.22);
                return;
            }
            let scale = distance.max(0.8);
            step(r, actor, [dx / scale, dz / scale], false, false);
        }
        panic!("blocked walking to {x} {z} at {:?}", feet(r, actor));
    }

    fn enter(r: &mut Room, actor: i32) {
        assert!(ask(r, actor, MIDNIGHT_USE, 0).is_err(), "standing");
        for _ in 0..crate::ticks(0.4) {
            step(r, actor, [0.; 2], true, false);
        }
        ask(r, actor, MIDNIGHT_USE, 0).unwrap_or_else(|e| panic!("entry {e} at {:?}; crouched {}, grounded {}", feet(r, actor), r.players[&actor].crouched, r.players[&actor].grounded));
        wait(r, 0.42);
        assert_eq!(r.finery_place(actor).map(|q| q.0), Some(6));
        let p = &r.players[&actor];
        let at = r.physics.bodies[p.body].translation();
        assert!(p.grounded && !p.in_film(r.library_door, at) && !p.in_dawn(r.library_door, at));
        assert!(!p.behind_glass(r.library_door, at) && !p.under_ice(r.library_door, at) && !p.aloft(r.library_door, at));
    }

    #[test]
    fn approach_from_the_hall_walk_out_and_keep_the_layer_separate() {
        let mut r = room(1);
        wait(&mut r, 0.7);
        assert_eq!(r.snapshot()["properties"][MIDNIGHT_KEY], json!([0, 0, 0, 0, 0]));
        assert!(ask(&mut r, 1, MIDNIGHT_USE, 0).is_err());
        assert!(ask(&mut r, 1, MIDNIGHT_KEY, 12).is_err());
        walk(&mut r, 1, 0., 4.7);
        walk(&mut r, 1, 3.25, 5.7);
        walk(&mut r, 1, MIDNIGHT_ENTRY[0], MIDNIGHT_ENTRY[2]);
        enter(&mut r, 1);
        assert!((feet(&r, 1) - Vector::new(0., 0., -10.55)).length() < 0.1);
        assert!(ask(&mut r, 1, MIDNIGHT_USE, 0).is_err());
        assert!(ask(&mut r, 1, MIDNIGHT_USE, 1).is_err());
        assert!(ask(&mut r, 1, MIDNIGHT_USE, 12).is_err());
        for _ in 0..crate::ticks(0.9) {
            step(&mut r, 1, [0., -1.], false, false);
        }
        assert!((-11.8..-11.35).contains(&feet(&r, 1).z));
        walk(&mut r, 1, MIDNIGHT_EXIT[0], MIDNIGHT_EXIT[2]);
        ask(&mut r, 1, MIDNIGHT_USE, 1).unwrap();
        wait(&mut r, 0.6);
        let p = &r.players[&1];
        assert!(!p.in_doorway() && p.grounded);
        assert_eq!(r.physics.colliders[p.collider].collision_groups(), door_groups(false));
        assert!((feet(&r, 1) - Vector::from_array(MIDNIGHT_ENTRY)).length() < 0.2);
    }

    #[test]
    fn hand_sweeps_exactly_across_both_tempo_changes() {
        for (elapsed, fraction) in [(0., 0.), (1., 0.25), (6., 0.5), (8., 0.), (10.4, 0.75), (20.8, 0.), (22.1, 0.5)] {
            assert_eq!(Midnight::turn(crate::ticks(elapsed)), fraction);
        }
        for crossing in [1., 4., 8., 9.6, 20.8, 22.1, 3600.] {
            let t = crate::ticks(crossing);
            let yaw = Midnight::turn(t) * std::f32::consts::TAU;
            let feet = Vector::new(yaw.sin() * 6., 0.16, yaw.cos() * 6.);
            for skew in -8..=8 {
                assert_eq!(Midnight::crosses(feet, (t as i64 + skew) as u64), skew.abs() <= 6, "{crossing} s, {skew} ticks");
            }
            assert!(!Midnight::crosses(feet - Vector::Y * 0.02, t));
        }
        for radius in [0., 2.39, 9.61, 11.] {
            assert!(!Midnight::crosses(Vector::new(0., 1., radius), crate::ticks(4.)));
        }
    }

    fn at_present(r: &mut Room, actor: i32) {
        r.warp(actor, r.map.point(MIDNIGHT_ENTRY) + Vector::Y * 0.95, None);
        wait(r, 0.38);
        enter(r, actor);
    }

    fn advance(r: &mut Room, tick: u64) {
        while r.tick < tick {
            r.step();
        }
    }

    fn south_jump(r: &mut Room, actors: &[i32], seconds: f64) {
        let t = r.midnight.started + crate::ticks(seconds);
        assert!(r.tick <= t - crate::ticks(0.3), "target {seconds}, elapsed {}", (r.tick - r.midnight.started) as f32 * 0.02);
        advance(r, t - crate::ticks(0.3));
        for &actor in actors {
            assert!(r.players[&actor].grounded);
            r.input(actor, Input { seq: r.tick as u32 + 1, jump: true, ..Default::default() }).unwrap();
        }
        r.step();
        for &actor in actors {
            r.input(actor, Input { seq: r.tick as u32 + 1, ..Default::default() }).unwrap();
        }
        advance(r, t + crate::ticks(0.55));
    }

    #[test]
    fn twelve_real_solo_jumps_award_the_sentinel_then_the_clock_starts_again() {
        let mut r = room(1);
        at_present(&mut r, 1);
        assert!(ask(&mut r, 1, FINERIES_KEY, 61).is_err());
        assert!(r.action(1, Action::Costume { preset: 60 }).is_err());
        walk(&mut r, 1, 0., -8.);
        for (i, t) in [6., 9.6, 12.8, 16., 19.2, 22.1, 24.7, 27.3, 29.9, 32.5, 35.1, 37.7].into_iter().enumerate() {
            south_jump(&mut r, &[1], t);
            assert_eq!(r.midnight.score, i as u8 + 1, "at {t}, feet {:?}", feet(&r, 1));
            assert_eq!(r.finery_progress(&r.players[&1])[6], (i as u8 + 1).min(2));
            assert_eq!(r.midnight.finale != 0, i == 11);
        }
        let finale = r.midnight.finale;
        let public = r.snapshot()["properties"][MIDNIGHT_KEY].clone();
        assert_eq!(public[1], 12);
        assert_eq!(public[3], 1);
        assert_eq!(public[2], public[4]);
        assert_eq!(row(&r, 1)["finery_progress"][6], 2);
        walk(&mut r, 1, MIDNIGHT_STAND[0], MIDNIGHT_STAND[2]);
        advance(&mut r, finale + MIDNIGHT_PRESENT - 1);
        assert!(r.activities.finery[6].is_none());
        r.step();
        assert_eq!(row(&r, 1)["fineries"], 256);
        assert_eq!(r.snapshot()["properties"][FINERIES_KEY], json!([0, 0, 0, 0, 0, 1]));
        ask(&mut r, 1, FINERIES_KEY, 61).unwrap();
        wait(&mut r, 0.2);
        assert_eq!(row(&r, 1)["fineries"], 256 | 6 << 4);
        assert_eq!(row(&r, 1)["costume"], 5);
        assert_eq!(row(&r, 1)["passive"], 0);
        assert!(row(&r, 1).get("plume").is_none());
        ask(&mut r, 1, FINERIES_KEY, 60).unwrap();
        assert_eq!(row(&r, 1)["fineries"], 256);
        r.action(1, Action::Costume { preset: 60 }).unwrap();
        advance(&mut r, finale + MIDNIGHT_FIREWORKS);
        assert_eq!(r.midnight.started, r.tick);
        assert_eq!((r.midnight.score, r.midnight.finale), (0, 0));
        assert_eq!(row(&r, 1)["finery_progress"][6], 0);
        walk(&mut r, 1, 0., -7.);
        south_jump(&mut r, &[1], 6.);
        assert_eq!(r.midnight.score, 1);
        let mut saved = room(0);
        saved.activities.set_estate(serde_json::from_value(serde_json::to_value(r.estate()).unwrap()).unwrap());
        saved.join_fixture(7, "guest-1".into()).unwrap();
        ask(&mut saved, 7, FINERIES_KEY, 2).unwrap();
        assert_eq!(row(&saved, 7)["fineries"], 256 | 6 << 4);
        assert_eq!(row(&saved, 7)["finery_progress"][6], 0);
        assert!(saved.finery_release(6));
        assert_eq!(row(&saved, 7)["fineries"], 0);
    }

    #[test]
    fn two_guests_share_the_stroke_but_keep_distinct_deeds() {
        let mut r = room(2);
        at_present(&mut r, 2);
        walk(&mut r, 2, 0., -5.);
        at_present(&mut r, 1);
        walk(&mut r, 1, 0., -8.);
        assert_eq!(r.midnight.score, 0, "walking across the hand scores nothing");
        south_jump(&mut r, &[2], 9.6);
        assert_eq!((r.midnight.score, r.midnight.last_actor), (1, 2));
        assert_eq!(r.finery_progress(&r.players[&1])[6], 0);
        assert_eq!(r.finery_progress(&r.players[&2])[6], 1);
        south_jump(&mut r, &[1, 2], 12.8);
        assert_eq!(r.midnight.score, 3);
        assert_eq!(r.finery_progress(&r.players[&1])[6], 1);
        assert_eq!(r.finery_progress(&r.players[&2])[6], 2);
        r.midnight.score = 11;
        south_jump(&mut r, &[1, 2], 16.);
        assert_eq!(r.midnight.score, 12);
        assert_eq!(r.finery_progress(&r.players[&1])[6], 2);
        wait(&mut r, 4.);
        assert_eq!(r.activities.finery[6].as_ref().map(|f| f.who), r.finery_person(2), "the first to two qualifies first");
        assert!(ask(&mut r, 2, FINERIES_KEY, 61).is_err(), "must reach the stand");
        assert!(r.action(1, Action::Costume { preset: 60 }).is_err());
        walk(&mut r, 2, MIDNIGHT_EXIT[0], MIDNIGHT_EXIT[2]);
        ask(&mut r, 2, MIDNIGHT_USE, 1).unwrap();
        wait(&mut r, 1.1);
        assert_eq!(row(&r, 2)["fineries"], 256 | 6 << 4, "the costume follows its owner");
    }

    #[test]
    fn empty_clock_expires_and_a_reused_number_cannot_inherit_a_jump() {
        let mut r = room(2);
        at_present(&mut r, 1);
        walk(&mut r, 1, 0., -6.);
        south_jump(&mut r, &[1], 6.);
        let started = r.midnight.started;
        assert_eq!(r.finery_progress(&r.players[&1])[6], 1);
        step(&mut r, 1, [0.; 2], false, true);
        assert!(r.midnight.jumping.contains(&1));
        r.leave(1).unwrap();
        assert!(r.midnight.jumping.is_empty());
        r.join_fixture(1, "somebody else".into()).unwrap();
        r.join_fixture(3, "guest-1".into()).unwrap();
        assert_eq!(row(&r, 1)["finery_progress"][6], 0);
        assert_eq!(row(&r, 3)["finery_progress"][6], 1);
        r.step();
        let empty = r.midnight.empty_since.unwrap();
        r.tick = empty + MIDNIGHT_EMPTY - 1;
        r.midnight_tick();
        assert_eq!((r.midnight.started, r.midnight.score), (started, 1));
        r.tick += 1;
        r.midnight_tick();
        assert_eq!(r.snapshot()["properties"][MIDNIGHT_KEY], json!([0, 0, 0, 0, 0]));
        assert_eq!(row(&r, 3)["finery_progress"][6], 0);
    }

    #[test]
    fn only_a_motor_jump_over_the_hand_scores_and_anonymous_guests_can_help() {
        let mut r = room(1);
        r.players.get_mut(&1).unwrap().finery_identity = None;
        at_present(&mut r, 1);
        south_jump(&mut r, &[1], 2.); // safe outer ring
        walk(&mut r, 1, 0., -7.);
        wait(&mut r, 3.); // let the hand pass on foot
        assert_eq!(r.midnight.score, 0);
        step(&mut r, 1, [0.; 2], false, true); // too early for 9.6
        step(&mut r, 1, [0.; 2], false, false);
        wait(&mut r, 1.);
        assert_eq!(r.midnight.score, 0);
        south_jump(&mut r, &[1], 9.6);
        assert_eq!(r.midnight.score, 1);
        south_jump(&mut r, &[1], 12.8);
        assert_eq!(r.midnight.score, 2);
        assert!(r.midnight.qualified.is_empty() && r.midnight.marks.is_empty());
        assert_eq!(row(&r, 1)["finery_progress"][6], 0);
    }

    #[test]
    fn award_skips_other_owners_and_people_who_left_before_the_fireworks() {
        let mut r = room(4);
        for a in [1, 2, 3, 4] {
            at_present(&mut r, a);
        }
        r.finery_arrived(1, 0);
        for a in [1, 2, 3] {
            let who = r.finery_person(a).unwrap();
            r.midnight.marks.insert(who, 2);
            r.midnight.qualified.push(who);
        }
        r.warp(2, r.map.point(MIDNIGHT_ENTRY) + Vector::Y, None);
        r.midnight.score = 12;
        r.midnight.finale = r.tick;
        wait(&mut r, 4.);
        assert_eq!(r.activities.finery[6].as_ref().map(|f| f.who), r.finery_person(3));
        assert_eq!(r.players[&4].finery_own, 0);
        assert!(r.finery_release(6));
        wait(&mut r, 0.5);
        assert!(r.activities.finery[6].is_none(), "a single award even if released immediately");
    }

    #[test]
    fn six_legacy_suits_and_the_new_one_round_trip_without_moving_a_bit() {
        let mut r = room(7);
        for a in 1..=7 {
            r.finery_arrived(a, a as usize - 1);
            r.finery_take(a, a as usize - 1);
        }
        let full = serde_json::to_value(r.estate()).unwrap();
        for count in [5, 6, 7] {
            let mut save = full.clone();
            save["fineries"].as_array_mut().unwrap().truncate(count - 1);
            let mut restored = room(0);
            restored.activities.set_estate(serde_json::from_value(save).unwrap());
            for a in 1..=7 {
                restored.join_fixture(a, format!("guest-{a}")).unwrap();
                ask(&mut restored, a, FINERY_KEY, 2).unwrap();
                ask(&mut restored, a, FINERIES_KEY, 2).unwrap();
                let info = row(&restored, a);
                if a as usize > count {
                    assert!(info.get("fineries").is_none());
                    assert_eq!(restored.players[&a].finery_own, 0);
                } else if a == 1 {
                    assert_eq!(info["finery"], 2);
                } else {
                    let expected = [0, 1, 2, 4, 8, 128, 256][a as usize - 1] | (a - 1) << 4;
                    assert_eq!(info["fineries"], expected);
                    restored.action(a, Action::Costume { preset: FINERY_PRESETS[a as usize - 1] }).unwrap();
                }
            }
            assert_eq!(restored.activities.finery[..count], r.activities.finery[..count]);
            assert!(restored.activities.finery[count..].iter().all(Option::is_none));
        }
    }
}
