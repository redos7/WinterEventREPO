// (2.35) The town behind the glass in the keeper's room (Mod/WinterGlass*.cs draws it).
//
// It lies far from everything else, at the same scale as its guests, in the space the moon door's library already has:
// the same flag on the player's row and the same collision group. Only the place tells the two apart, so nothing was
// added to what goes over the wire. An older client never asks to come in and an older world never lets anybody in.
//
// In: whoever winds the globe and stays by the glass until its last flake asks to come in (the client does, unprompted).
// Out: the low door at the back of the house, always open. Any other move (a room, a game, the host, a new evening) is a
// warp like all others and takes them out as well.
// The key: turned at the top of the clock while somebody winds the globe outside, or, with nobody there, answered by the
// clockwork itself after a while. Everybody inside then has a snowman by the house for later evenings.
const GLASS_AT: [f32; 3] = [-230., -60., 0.];
const GLASS_WEST: f32 = -150.;
const GLASS_REACH: f32 = 21.;
/// The pedestal of the globe on the estate, on the floor.
const GLASS_GLOBE: [f32; 3] = [0., 0., -38.99];
const GLASS_NEAR: f32 = 3.;
/// How long after winding the last flake falls, and how late a client may say so.
const GLASS_FLAKE: std::ops::Range<f32> = 9.5..15.;
const GLASS_TOGETHER: u64 = crate::ticks(12.);
const GLASS_ALONE: u64 = crate::ticks(20.);
const GLASS_FINALE: u64 = crate::ticks(60.);
const GLASS_KEY_REACH: f32 = 2.2;
pub const GLASS_KEY: &str = "StarlightCabaret.glass";
pub const GLASS_MEN: &str = "StarlightCabaret.glass.men";
pub const GLASS_ENTER: &str = "StarlightCabaret.glass.enter";
pub const GLASS_RIDE: &str = "StarlightCabaret.glass.ride";
pub const GLASS_TURN: &str = "StarlightCabaret.glass.turn";

#[derive(serde::Deserialize)]
struct GlassPlan {
    solids: Vec<[f32; 8]>,
    points: Vec<[f32; 3]>,
    faces: Vec<[u32; 3]>,
    /// x, y, z of the sill, width, height.
    door: [f32; 5],
    key: [f32; 3],
}
fn glass_plan() -> &'static GlassPlan {
    static PLAN: std::sync::OnceLock<GlassPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/winter_glass.json")).expect("invalid winter glass"))
}

#[derive(Default)]
pub(crate) struct WinterGlass {
    centre: Option<Vector>,
    /// When the key was last turned inside, and when the globe was wound outside after that.
    turned: u64,
    answered: u64,
    finale: u64,
    /// 2: two worlds together, 1: the clockwork by itself.
    kind: i32,
    wound: i32,
}

fn install_glass(physics: &mut PhysicsWorld, map: &Map) -> Result<Option<Vector>> {
    if !map.colliders.iter().any(|c| c.name == "Snowglobe pedestal") {
        return Ok(None);
    }
    let centre = map.point(GLASS_AT);
    let plan = glass_plan();
    for &[x, y, z, w, h, d, yaw, pitch] in &plan.solids {
        let turn = Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians());
        physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .position(Pose::from_parts(centre + Vector::new(x, y, z), turn))
                .collision_groups(door_groups(true))
                .friction(0.7)
                .build(),
        );
    }
    physics.colliders.insert(
        ColliderBuilder::trimesh(plan.points.iter().map(|p| centre + Vector::from_array(*p)).collect(), plan.faces.clone())
            .map_err(|e| format!("winter_glass: {e}"))?
            .collision_groups(door_groups(true))
            .friction(0.7)
            .build(),
    );
    Ok(Some(centre))
}

/// Whether a body that has the flag stands in the town, and not in the library.
fn behind_glass(door: Vector, at: Vector) -> bool {
    far_west(door, at) && !in_film(door, at)
}
/// Neither the library nor anything of the estate: the glass, or the film (silent_film.rs).
fn far_west(door: Vector, at: Vector) -> bool {
    at.x - door.x < GLASS_WEST + 42.25
}

/// The small train goes by the room's clock alone, the same for everybody: a slow lap, then a stand before the house
/// (Mod/WinterGlassTrain.cs has the same numbers).
const GLASS_LAP_MS: i64 = 66_000;
const GLASS_STAND_MS: i64 = 18_000;
const GLASS_TRACK: f32 = 0.852 * 18.;
const GLASS_COACH_DEG: f32 = 17.4;
pub const GLASS_SEATS: usize = 24;
/// Degrees the engine has gone since its stand before the house.
fn glass_train(tick: u64) -> (f32, bool) {
    let t = (crate::activities::Activities::clock(tick) as i64).rem_euclid(GLASS_LAP_MS);
    if t < GLASS_STAND_MS {
        return (0., true);
    }
    let u = (t - GLASS_STAND_MS) as f32 / (GLASS_LAP_MS - GLASS_STAND_MS) as f32;
    (360. * u * u * (3. - 2. * u), false)
}
/// A passenger's middle: three coaches behind the engine, four to a side.
fn glass_seat(tick: u64, seat: usize) -> Vector {
    let (gone, _) = glass_train(tick);
    let (coach, place) = (seat / 8, seat % 8);
    let along = -1.26 + 0.84 * (place % 4) as f32;
    let across = if place < 4 { 0.27 } else { -0.27 };
    let a = (gone + 6. - GLASS_COACH_DEG * (coach + 1) as f32).to_radians();
    let out = Vector::new(a.sin(), 0., a.cos());
    let on = Vector::new(a.cos(), 0., -a.sin());
    out * (GLASS_TRACK + across) + on * along + Vector::Y * -3.5
}

impl Player {
    fn behind_glass(&self, door: Option<Vector>, at: Vector) -> bool {
        self.in_doorway() && door.is_some_and(|d| behind_glass(d, at))
    }
}

impl Room {
    fn glass_put(&self, state: &mut Value) {
        if self.glass.centre.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("winter_glass"));
        let clock = |t: u64| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let g = &self.glass;
        state["properties"][GLASS_KEY] = json!([clock(g.turned), clock(g.answered), clock(g.finale), g.kind]);
        state["properties"][GLASS_MEN] =
            json!(self.activities.glass.iter().map(|l| (l.spot as i32) << 8 | l.colour as i32).collect::<Vec<_>>());
    }
    fn glass_inside(&self) -> Vec<i32> {
        self.players
            .iter()
            .filter(|(_, p)| !p.removed && p.behind_glass(self.library_door, self.physics.bodies[p.body].translation()))
            .map(|(a, _)| *a)
            .collect()
    }
    /// The first of `spots` nobody stands on, or one of them anyway: there is always room for one more.
    fn glass_spot(&self, actor: i32, inside: bool, spots: Vec<Vector>) -> Vector {
        let clear = |at: &Vector| {
            self.players.iter().all(|(a, p)| {
                let q = self.physics.bodies[p.body].translation();
                *a == actor || p.in_doorway() != inside || (q.x - at.x).hypot(q.z - at.z) > 0.75 || (q.y - at.y).abs() > 1.8
            })
        };
        spots.iter().copied().find(clear).unwrap_or_else(|| spots[actor.unsigned_abs() as usize % spots.len()])
    }
    fn glass_enter(&mut self, actor: i32) -> Result<()> {
        let centre = self.glass.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        let globe = self.map.point(GLASS_GLOBE);
        if (at.x - globe.x).hypot(at.z - globe.z) > GLASS_NEAR || (at.y - globe.y).abs() > 2.5 {
            return Err("out_of_reach".into());
        }
        if p.in_doorway() || p.wing.is_some() || p.seat.is_some() || p.role.flying || p.role.visit.is_some() || p.tumble.is_some()
            || self.quest.party.active(actor) || self.activities.riding(&actor)
        {
            return Err("mechanism_busy".into());
        }
        let age = crate::activities::Activities::age(crate::activities::Activities::clock(self.tick), self.activities.globe_wound());
        if self.activities.globe_wound() == 0 || !GLASS_FLAKE.contains(&age) {
            return Err("mechanism_busy".into());
        }
        // On the path before the house, facing it as they faced the globe.
        let mut spots = Vec::new();
        for row in 0..7 {
            let z = 12.4 - 0.9 * row as f32;
            let wide = (3. + (12.4 - z) * 1.3).min(6.4);
            for i in 0..15 {
                let x = -0.9 + 0.9 * if i % 2 == 0 { -(i / 2) as f32 } else { (i / 2 + 1) as f32 };
                let lamp = [-4.32f32, 0.97].iter().any(|l| (x - l).hypot(z - 8.66) < 0.7);
                let host = [[-6.35f32, 8.6], [4.84, 7.87]].iter().any(|[a, b]| (x - a).hypot(z - b) < 2.1);
                if x.abs() < wide && !lamp && !host {
                    spots.push(centre + Vector::new(x, -4.0, z));
                }
            }
        }
        let to = self.glass_spot(actor, true, spots);
        self.warp(actor, to, None);
        self.players.get_mut(&actor).unwrap().set_doorway(&mut self.physics, true);
        self.revision += 1;
        Ok(())
    }
    fn glass_leave(&mut self, actor: i32) {
        // Beside the pedestal, on the side of the door.
        let spots = (0..14)
            .map(|i| {
                let a = [0., 0.5, -0.5, 1., -1., 1.5, -1.5][i % 7];
                let r = 1.75 + 0.8 * (i / 7) as f32;
                self.map.point(GLASS_GLOBE) + Vector::new(r * f32::sin(a), 0.95, r * f32::cos(a))
            })
            .collect();
        let to = self.glass_spot(actor, false, spots);
        self.warp(actor, to, None);
    }
    fn glass_turn(&mut self, actor: i32) -> Result<()> {
        let centre = self.glass.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        if !p.behind_glass(self.library_door, at) || p.tumble.is_some()
            || at.distance(centre + Vector::from_array(glass_plan().key) + Vector::Y) > GLASS_KEY_REACH
        {
            return Err("out_of_reach".into());
        }
        if self.glass.finale != 0 || self.glass.turned != 0 {
            return Err("mechanism_busy".into());
        }
        if p.removed { return Err("mechanism_busy".into()); }
        self.finery_quests.glass = self.finery_person(actor);
        self.glass.turned = self.tick.max(1);
        self.revision += 1;
        Ok(())
    }
    fn glass_ride(&mut self, actor: i32, on: bool) -> Result<()> {
        let centre = self.glass.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation() - centre;
        if !on {
            if !self.activities.glass_riders.contains_key(&actor) {
                return Err("not_aboard".into());
            }
            // Opposite benches face the same patch of snow. Try either side along the inner rail too.
            let angle = at.x.atan2(at.z);
            // Allow for every coach emptying on the same tick, starting with the nearest patch.
            let spots = (0..=2 * GLASS_SEATS as i32)
                .map(|i| {
                    let step = if i % 2 == 0 { -(i / 2) } else { (i + 1) / 2 };
                    let a = angle + step as f32 * (0.85 / 13.4);
                    centre + Vector::new(13.4 * a.sin(), -3.9, 13.4 * a.cos())
                })
                .collect();
            let to = self.glass_spot(actor, true, spots);
            self.warp(actor, to, None);
            self.players.get_mut(&actor).unwrap().set_doorway(&mut self.physics, true);
            return Ok(());
        }
        if !p.behind_glass(self.library_door, at + centre) || p.tumble.is_some() || self.activities.riding(&actor) {
            return Err("mechanism_busy".into());
        }
        if !glass_train(self.tick).1 {
            return Err("train_moving".into());
        }
        let taken: Vec<usize> = self.activities.glass_riders.values().copied().collect();
        let near = |s: &usize| glass_seat(self.tick, *s).distance(at);
        let seat = (0..GLASS_SEATS)
            .filter(|s| !taken.contains(s))
            .min_by(|a, b| near(a).total_cmp(&near(b)))
            .ok_or("train_full")?;
        if near(&seat) > 4. {
            return Err("out_of_reach".into());
        }
        let to = centre + glass_seat(self.tick, seat);
        self.warp(actor, to, None);
        let p = self.players.get_mut(&actor).unwrap();
        p.set_doorway(&mut self.physics, true);
        self.physics.bodies[p.body].set_body_type(RigidBodyType::KinematicPositionBased, true);
        self.activities.glass_riders.insert(actor, seat);
        self.revision += 1;
        Ok(())
    }
    fn glass_tick(&mut self) {
        let Some(centre) = self.glass.centre else { return };
        if self.tick % crate::ticks(0.1) != 0 {
            return;
        }
        let mut inside = self.glass_inside();
        let [x, y, z, width, height] = glass_plan().door;
        inside.retain(|&actor| {
            let p = &self.players[&actor];
            let q = self.physics.bodies[p.body].translation() - centre;
            let out = (q.x - x).abs() < width * 0.5 && q.y > y - 0.3 && q.y < y + height && (-0.45..0.1).contains(&(q.z - z));
            // Nobody can be lost in there: whatever threw them off the snow puts them back on the estate.
            if out || !q.is_finite() || q.y < -9.5 || q.length() > GLASS_REACH + 2. {
                self.glass_leave(actor);
                return false;
            }
            true
        });
        let wound = self.activities.globe_wound();
        let fresh = wound != self.glass.wound && wound != 0;
        self.glass.wound = wound;
        let g = &mut self.glass;
        if g.finale != 0 {
            if self.tick > g.finale + GLASS_FINALE {
                (g.turned, g.answered, g.finale, g.kind) = Default::default();
                self.finery_quests.glass = None;
                self.revision += 1;
            }
            return;
        }
        if g.turned == 0 {
            return;
        }
        if inside.is_empty() {
            g.turned = 0;
            self.finery_quests.glass = None;
            self.revision += 1;
            return;
        }
        let since = self.tick.saturating_sub(g.turned);
        let kind = if fresh && since <= GLASS_ALONE { 2 } else if since > GLASS_ALONE { 1 } else { 0 };
        if kind == 0 {
            return;
        }
        (g.answered, g.finale, g.kind) = (self.tick, self.tick, kind);
        self.revision += 1;
        for actor in inside {
            let p = &self.players[&actor];
            let Some(who) = p.finery_identity else { continue };
            let colour = p.colors.get(..2).and_then(|c| u8::from_str_radix(c, 16).ok()).unwrap_or(0);
            crate::activities::TreeLight::add_to(&mut self.activities.glass, GLASS_MEN_MOST, who, colour);
        }
    }
}
/// As many snowmen as there are places for round the house (Mod/WinterGlassTown.cs).
pub const GLASS_MEN_MOST: usize = 96;

#[cfg(test)]
mod glass_tests {
    use super::*;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("glass".into(), map, 1).unwrap();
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
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation() - r.map.point(GLASS_AT)
    }
    fn beside(r: &mut Room, actor: i32, angle: f32) {
        let to = r.map.point(GLASS_GLOBE) + Vector::new(1.8 * angle.sin(), 0.95, 1.8 * angle.cos());
        r.warp(actor, to, None);
    }
    fn wind(r: &mut Room) {
        r.activities.wind_for_test(r.tick);
    }
    fn ask(r: &mut Room, actor: i32, key: &str) -> Result<()> {
        r.action(actor, Action::Property { key: key.into(), expected: Value::Null, value: json!(1) })
    }
    fn go_in(r: &mut Room, actor: i32) {
        beside(r, actor, 0.3 * actor as f32);
        wind(r);
        wait(r, 11.);
        ask(r, actor, GLASS_ENTER).unwrap();
        wait(r, 1.);
        assert!(r.glass_inside().contains(&actor), "{:?}", at(r, actor));
    }
    fn go(r: &mut Room, actor: i32, way: &[[f32; 2]]) {
        for (i, to) in way.iter().enumerate() {
            let mut left = crate::ticks(9.);
            loop {
                let q = at(r, actor);
                let d = [to[0] - q.x, to[1] - q.z];
                let far = d[0].hypot(d[1]);
                if far < 0.18 || !r.players[&actor].in_doorway() {
                    break;
                }
                left -= 1;
                assert!(left > 0, "stuck on the way to {i} {to:?} at {q:?}");
                let k = 1. / far.max(1.);
                r.input(actor, Input { seq: r.tick as u32 + 1, direction: [d[0] * k, d[1] * k], ..Default::default() }).unwrap();
                r.step();
            }
        }
    }
    const HOUSE: [[f32; 2]; 3] = [[-2., 8.], [-2.03, 5.2], [-2.03, 3.2]];
    fn stairs() -> Vec<[f32; 2]> {
        let mut way = vec![[-1., -0.29], [1.3, -0.29], [1.55, 1.4]];
        let (x, z, a, b) = (2.952, -0.216, 1.404, 1.62);
        for i in 0..11 {
            way.push([[x - a, z + b], [x + a, z + b], [x + a, z - b], [x - a, z - b]][i % 4]);
        }
        way.push([x - 0.2, z - 1.5]);
        way
    }

    #[test]
    fn the_whole_way_is_walked_and_the_low_door_leads_out() {
        let mut r = room(1);
        go_in(&mut r, 1);
        go(&mut r, 1, &HOUSE);
        assert!((at(&r, 1).y - 0.85 + 5.13).abs() < 0.1, "indoors {:?}", at(&r, 1));
        go(&mut r, 1, &stairs());
        let top = at(&r, 1);
        assert!((top.y - 0.85 - 5.31).abs() < 0.1, "in the clock {top:?}");
        assert_eq!(r.envelope_trips, [0, 0]);
        ask(&mut r, 1, GLASS_TURN).unwrap();
        wait(&mut r, 15.);
        assert_eq!(r.glass.finale, 0);
        wait(&mut r, 6.);
        assert_eq!((r.glass.kind, r.activities.glass.len()), (1, 1), "alone the clockwork answers");
        let mut down = stairs();
        down.reverse();
        go(&mut r, 1, &down);
        go(&mut r, 1, &[[-3.6, -1.5], [-3.6, -4.6]]);
        wait(&mut r, 0.5);
        assert!(!r.players[&1].in_doorway() && r.glass_inside().is_empty());
        let q = r.physics.bodies[r.players[&1].body].translation() - r.map.point(GLASS_GLOBE);
        assert!(q.x.hypot(q.z) < 3. && q.y.abs() < 1.5, "{q:?}");
        wait(&mut r, 60.);
        assert_eq!((r.glass.finale, r.glass.turned), (0, 0));
    }

    #[test]
    fn two_worlds_turn_it_together_and_the_snowmen_are_kept() {
        let mut r = room(2);
        go_in(&mut r, 1);
        beside(&mut r, 2, 0.);
        r.warp(1, r.map.point(GLASS_AT) + Vector::from_array(glass_plan().key) + Vector::new(1., 1., 0.), None);
        r.players.get_mut(&1).unwrap().set_doorway(&mut r.physics, true);
        wait(&mut r, 13.);
        assert_eq!(ask(&mut r, 2, GLASS_TURN).unwrap_err(), "out_of_reach");
        ask(&mut r, 1, GLASS_TURN).unwrap();
        wait(&mut r, 3.);
        wind(&mut r);
        wait(&mut r, 0.3);
        assert!(r.finery_quest_ready(1, 1), "key turner during the finale");
        assert!(!r.finery_quest_ready(2, 1), "the outside wheel is only half the puzzle");
        assert_eq!((r.glass.kind, r.activities.glass.len()), (2, 1));
        let told = r.snapshot();
        assert_eq!(told["properties"][GLASS_MEN].as_array().unwrap().len(), 1);
        assert!(told["properties"][GLASS_KEY][2].as_i64().unwrap() != 0);
        let kept = serde_json::to_string(&r.activities.estate()).unwrap();
        assert!(!kept.contains("guest-1"));
        let mut later = room(1);
        later.activities.set_estate(serde_json::from_str(&kept).unwrap());
        assert_eq!(later.activities.glass.len(), 1);
        assert!(!serde_json::to_string(&room(1).activities.estate()).unwrap().contains("glass"));
    }

    #[test]
    fn four_guests_keep_the_turn_but_award_only_present_visitors() {
        let mut r = room(3);
        for actor in 1..=3 {
            beside(&mut r, actor, actor as f32 - 2.);
        }
        wind(&mut r);
        wait(&mut r, 11.);
        for actor in 1..=3 {
            ask(&mut r, actor, GLASS_ENTER).unwrap();
        }
        let centre = r.glass.centre.unwrap();
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(centre + Vector::from_array(glass_plan().key) + Vector::Y, true);
        ask(&mut r, 1, GLASS_TURN).unwrap();
        r.join_fixture(4, "late".into()).unwrap();
        r.set_role(4, StageRole::Host).unwrap();
        assert_ne!(r.snapshot()["properties"][GLASS_KEY][0], 0);
        r.leave(1).unwrap();
        r.join_fixture(7, "guest-1".into()).unwrap();
        wait(&mut r, 1.);
        r.kick(4, 2, "test").unwrap();
        wind(&mut r);
        wait(&mut r, 0.3);
        assert_eq!(r.glass.kind, 2);
        assert_eq!(r.activities.glass.len(), 1);
        assert_eq!(r.activities.glass[0].who, r.finery_person(3).unwrap());
        assert_eq!(r.finery_progress(&r.players[&7])[1], 1, "the turner's progress follows their name");
        assert_eq!(r.finery_progress(&r.players[&3])[1], 0);
        assert!(r.activities.finery[1].is_none(), "the turner is still outside");
        assert!(!r.players[&7].in_doorway());
    }

    #[test]
    fn the_answer_counts_only_guests_still_in_the_cottage() {
        let mut r = room(3);
        for a in 1..=3 {
            beside(&mut r, a, a as f32 - 2.);
        }
        wind(&mut r);
        wait(&mut r, 11.);
        for a in [1, 2] {
            ask(&mut r, a, GLASS_ENTER).unwrap();
        }
        let centre = r.glass.centre.unwrap();
        let [x, y, z, ..] = glass_plan().door;
        let (keeper, leaving) = (r.players[&1].body, r.players[&2].body);
        r.physics.bodies[keeper].set_translation(centre + Vector::from_array(glass_plan().key) + Vector::Y, true);
        ask(&mut r, 1, GLASS_TURN).unwrap();
        r.physics.bodies[leaving].set_translation(centre + Vector::new(x, y + 0.9, z), true);
        wind(&mut r);
        r.glass_tick();
        assert_eq!(r.glass_inside(), [1]);
        assert_eq!(r.glass.kind, 2);
        assert_eq!(r.activities.glass.len(), 1, "the guest through the low door missed the answer");
        assert_eq!(r.activities.glass[0].who, r.finery_person(1).unwrap());
    }

    #[test]
    fn passengers_on_opposite_benches_step_down_together_into_separate_places() {
        let mut r = room(3);
        for (actor, seat) in [(1, 1), (2, 5), (3, 2)] {
            let to = r.glass.centre.unwrap() + glass_seat(r.tick, seat);
            r.warp(actor, to, None);
            r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
            ask(&mut r, actor, GLASS_RIDE).unwrap();
            assert_eq!(r.activities.glass_riders[&actor], seat);
        }
        wait(&mut r, 25.);
        assert!(!glass_train(r.tick).1);
        for actor in [1, 2] {
            r.action(actor, Action::Property { key: GLASS_RIDE.into(), expected: Value::Null, value: json!(0) }).unwrap();
        }
        assert!(at(&r, 1).distance(at(&r, 2)) > 0.75, "both seats face the same patch of snow");
        wait(&mut r, 1.);
        assert!(r.players[&1].grounded && r.players[&2].grounded);
        assert_eq!(r.glass_inside(), [1, 2, 3]);
        assert_eq!(r.activities.glass_riders.len(), 1);
        assert!(r.activities.riding(&3));
    }

    #[test]
    fn a_full_train_can_empty_in_one_tick_without_overlapping() {
        let mut r = room(GLASS_SEATS as i32);
        for seat in 0..GLASS_SEATS {
            let actor = seat as i32 + 1;
            let to = r.glass.centre.unwrap() + glass_seat(r.tick, seat);
            r.warp(actor, to, None);
            r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
            ask(&mut r, actor, GLASS_RIDE).unwrap();
        }
        wait(&mut r, 25.);
        for actor in 1..=GLASS_SEATS as i32 {
            r.action(actor, Action::Property { key: GLASS_RIDE.into(), expected: Value::Null, value: json!(0) }).unwrap();
            let q = at(&r, actor);
            assert!((q.x.hypot(q.z) - 13.4).abs() < 0.01);
            for earlier in 1..actor {
                assert!(q.distance(at(&r, earlier)) > 0.75, "passengers {earlier} and {actor} landed together");
            }
        }
        assert!(r.activities.glass_riders.is_empty());
        wait(&mut r, 2.);
        assert_eq!(r.glass_inside().len(), GLASS_SEATS);
        assert!(r.players.values().all(|p| p.grounded));
    }

    #[test]
    fn the_train_carries_a_guest_round_and_anybody_can_step_down() {
        let mut r = room(2);
        go_in(&mut r, 1);
        while !glass_train(r.tick).1 {
            r.step();
        }
        r.warp(1, r.map.point(GLASS_AT) + Vector::new(-3., -4., 13.4), None);
        r.players.get_mut(&1).unwrap().set_doorway(&mut r.physics, true);
        wait(&mut r, 0.4);
        ask(&mut r, 1, GLASS_RIDE).unwrap();
        assert!(r.activities.riding(&1) && r.players[&1].in_doorway());
        let mut quarters = [false; 4];
        for _ in 0..crate::ticks(66.) {
            r.step();
            let q = at(&r, 1);
            assert!((q.x.hypot(q.z) - GLASS_TRACK).abs() < 0.8 && r.players[&1].in_doorway(), "{q:?}");
            quarters[(q.x > 0.) as usize * 2 + (q.z > 0.) as usize] = true;
        }
        assert_eq!(quarters, [true; 4]);
        r.action(1, Action::Property { key: GLASS_RIDE.into(), expected: Value::Null, value: json!(0) }).unwrap();
        wait(&mut r, 1.);
        assert!(!r.activities.riding(&1) && r.glass_inside() == [1] && at(&r, 1).y > -5.6, "{:?}", at(&r, 1));
        assert!(ask(&mut r, 2, GLASS_RIDE).is_err(), "from the estate");
        r.leave(1).unwrap();
        assert!(r.activities.glass_riders.is_empty());
    }

    #[test]
    fn only_a_guest_who_stayed_to_the_last_flake_comes_in() {
        let mut r = room(3);
        beside(&mut r, 1, 0.);
        assert!(ask(&mut r, 1, GLASS_ENTER).is_err(), "never wound");
        wind(&mut r);
        wait(&mut r, 5.);
        assert!(ask(&mut r, 1, GLASS_ENTER).is_err(), "still snowing");
        wait(&mut r, 6.);
        assert_eq!(ask(&mut r, 2, GLASS_ENTER).unwrap_err(), "out_of_reach");
        ask(&mut r, 1, GLASS_ENTER).unwrap();
        assert!(ask(&mut r, 1, GLASS_ENTER).is_err(), "already inside");
        beside(&mut r, 3, 1.);
        wait(&mut r, 6.);
        assert!(ask(&mut r, 3, GLASS_ENTER).is_err(), "long over");
    }

    #[test]
    fn a_call_away_a_fall_and_leaving_the_server_all_end_it() {
        let mut r = room(3);
        for a in 1..=3 {
            go_in(&mut r, a);
        }
        r.quest_to_hall(1);
        wait(&mut r, 0.3);
        assert!(!r.players[&1].in_doorway() && r.physics.colliders[r.players[&1].collider].collision_groups() == door_groups(false));
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.map.point(GLASS_AT) + Vector::new(0., -11., 0.), true);
        wait(&mut r, 0.4);
        assert!(!r.players[&2].in_doorway());
        r.leave(3).unwrap();
        wait(&mut r, 0.3);
        assert!(r.glass_inside().is_empty());
        r.join_fixture(4, "guest-3".into()).unwrap();
        assert!(!r.players[&4].in_doorway(), "a guest who comes back arrives as everybody does");
    }

    #[test]
    fn sixty_guests_fit_and_nobody_is_moved_out() {
        let mut r = room(60);
        for a in 1..=60 {
            beside(&mut r, a, 0.1 * a as f32);
        }
        wind(&mut r);
        for _ in 0..crate::ticks(11.) {
            r.step();
        }
        r.envelope_trips = [0, 0]; // the crush round the globe is not what this is about
        for a in 1..=60 {
            beside(&mut r, a, 0.);
            ask(&mut r, a, GLASS_ENTER).unwrap();
        }
        wait(&mut r, 3.);
        assert_eq!(r.glass_inside().len(), 60);
        assert_eq!(r.envelope_trips[0], 0);
    }
}
