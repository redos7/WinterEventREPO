// (2.35) The far side of the pond's ice (Mod/StillWater*.cs draws it).
//
// It lies right under the ice and is the estate turned over about it: whoever is there walks with their soles against the
// soles of whoever skates above. Like the town behind the glass (winter_glass.rs) it is in the space of the moon door's
// library: the same flag on the player's row, the same collision group, and only the place tells them apart. An older
// client never asks to come in, an older world never lets anybody in.
//
// In: a guest who crouches on the dark circle in the middle (the client asks once its own dive has gone dark). It is a
// warp and not a walk through a hole: nothing has to be foreseen across the turn, whatever the delay.
// Out: the same circle, on either side of it always open. Any other move is a warp like all others and takes them out.
// Seven lanterns float in a ring. One is lit by two standing at it sole to sole, or, more slowly, by one alone.
const WATER_AT: [f32; 3] = [2., -0.42, -49.8];
/// The library ends at x -24; the glass lies far west of both.
const WATER_WEST: f32 = -22.;
const WATER_REACH: f32 = 17.;
const WATER_DEEP: f32 = 1.05;
const WATER_CIRCLE: f32 = 1.7;
const WATER_SINK: u64 = crate::ticks(0.6);
const WATER_TOUCH: f32 = 1.05;
const WATER_PAIR: u64 = crate::ticks(1.4);
const WATER_ALONE: u64 = crate::ticks(9.);
const WATER_ECHO: &str = "StarlightCabaret.water.echo";
/// At the lantern, the two ripples meet once every four beats (StillWaterEcho.cs).
/// The cue runs from 1.6 to 2.1 s. Give a little slack for the water tick and the guest's ping.
fn water_echo_window(age: u64) -> bool {
    let first = crate::ticks(1.5);
    age >= first && (age - first) % crate::ticks(2.5) <= crate::ticks(1.)
}

/// Unlit again this long after the last one was lit, if the ring was not finished.
const WATER_FADE: u64 = crate::ticks(300.);
const WATER_FINALE: u64 = crate::ticks(75.);
pub const WATER_KEY: &str = "StarlightCabaret.water";
pub const WATER_FLOWERS: &str = "StarlightCabaret.water.flowers";
pub const WATER_ENTER: &str = "StarlightCabaret.water.enter";
/// As many flowers as there are places for in the ice (Mod/StillWaterIce.cs).
pub const WATER_MOST: usize = 120;

#[derive(serde::Deserialize)]
struct WaterPlan {
    solids: Vec<[f32; 8]>,
    points: Vec<[f32; 3]>,
    faces: Vec<[u32; 3]>,
    lanterns: [[f32; 2]; 7],
}
fn water_plan() -> &'static WaterPlan {
    static PLAN: std::sync::OnceLock<WaterPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/still_water.json")).expect("invalid still water"))
}

#[derive(Default)]
pub(crate) struct StillWater {
    centre: Option<Vector>,
    /// When each lantern was lit, and since when somebody has stood at it alone or in a pair.
    lit: [u64; 7],
    alone: [u64; 7],
    pair: [u64; 7],
    /// Guests standing upright at an unpaired wick on the preceding sample.
    upright: std::collections::BTreeMap<i32, usize>,
    /// Which lanterns answered a crouch. Their lit stamps date the return waves.
    echoes: u8,
    finale: u64,
    /// Whether the ring was finished with somebody on the ice.
    kind: i32,
    together: bool,
    /// Since when somebody has been in the deep: the picture goes dark before they are taken home.
    deep: std::collections::BTreeMap<i32, u64>,
}

/// Own upright metres to the world's: turned over about the x axis.
fn water_out(centre: Vector, own: Vector) -> Vector {
    centre + Vector::new(own.x, -own.y, -own.z)
}
fn water_turn() -> Rotation {
    Rotation::from_xyzw(1., 0., 0., 0.)
}

fn install_water(physics: &mut PhysicsWorld, map: &Map) -> Result<Option<Vector>> {
    let centre = map.point(WATER_AT);
    if !map.icy(centre.x, centre.y + 0.05, centre.z) {
        return Ok(None);
    }
    let plan = water_plan();
    for &[x, y, z, w, h, d, yaw, pitch] in &plan.solids {
        let turn = Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians());
        physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .position(Pose::from_parts(water_out(centre, Vector::new(x, y, z)), water_turn() * turn))
                .collision_groups(door_groups(true))
                .friction(0.7)
                .build(),
        );
    }
    physics.colliders.insert(
        ColliderBuilder::trimesh(plan.points.iter().map(|p| water_out(centre, Vector::from_array(*p))).collect(), plan.faces.clone())
            .map_err(|e| format!("still_water: {e}"))?
            .collision_groups(door_groups(true))
            .friction(0.7)
            .build(),
    );
    Ok(Some(centre))
}

/// Whether a body that has the flag is on the far side of the ice, and not in the library or behind the glass.
fn under_ice(door: Vector, at: Vector) -> bool {
    at.x - door.x > WATER_WEST + 42.25
}
impl WalkFrame {
    fn water(at: Vector) -> Self {
        let mut frame = Self::upright(at);
        frame.rotation = water_turn();
        frame.level = -at.y; // only ever compared with itself
        frame
    }
}
impl Player {
    fn under_ice(&self, door: Option<Vector>, at: Vector) -> bool {
        self.in_doorway() && !self.aloft(door, at) && door.is_some_and(|d| under_ice(d, at))
    }
}

impl Room {
    /// Under the ice or behind the glass: nowhere to be set down on foot without the flag.
    fn beyond(&self, at: Vector) -> bool {
        let q = water_out(Vector::ZERO, at - self.map.point(WATER_AT));
        // (Nor in the air over the estate: high_road.rs.)
        at.x - self.map.origin[0] < GLASS_WEST || at.y - self.map.origin[1] > 13. || self.water.centre.is_some() && q.y > 0. && q.y < 14. && q.x.hypot(q.z) < WATER_REACH + 1.
    }
    fn water_put(&self, state: &mut Value) {
        if self.water.centre.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("still_water"));
        let clock = |t: u64| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let w = &self.water;
        // Lit, then begun (by a pair: with a minus), then the finale.
        let mut row: Vec<i32> = w.lit.iter().map(|t| clock(*t)).collect();
        row.extend((0..7).map(|k| if w.pair[k] != 0 { -clock(w.pair[k]).abs().max(1) } else { clock(w.alone[k]).abs() }));
        row.push(clock(w.finale));
        row.push(w.kind);
        state["properties"][WATER_KEY] = json!(row);
        // Keep the 16 existing fields unchanged. Zero also tells a new client the trick is available.
        state["properties"][WATER_ECHO] = json!(w.echoes);
        state["properties"][WATER_FLOWERS] =
            json!(self.activities.flowers.iter().map(|l| (l.spot as i32) << 8 | l.colour as i32).collect::<Vec<_>>());
    }
    fn water_inside(&self) -> Vec<i32> {
        self.players
            .iter()
            .filter(|(_, p)| !p.removed && p.under_ice(self.library_door, self.physics.bodies[p.body].translation()))
            .map(|(a, _)| *a)
            .collect()
    }
    fn water_enter(&mut self, actor: i32) -> Result<()> {
        let centre = self.water.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation() - centre;
        if p.in_doorway() || p.wing.is_some() || p.seat.is_some() || p.role.flying || p.role.visit.is_some() || p.tumble.is_some()
            || self.quest.party.active(actor) || self.activities.riding(&actor)
        {
            return Err("mechanism_busy".into());
        }
        if at.x.hypot(at.z) > WATER_CIRCLE || !(0. ..1.5).contains(&at.y) || !p.crouched {
            return Err("out_of_reach".into());
        }
        // Up through the shallows between the deep and the station, facing it.
        let mut spots = Vec::new();
        for row in 0..5 {
            for i in 0..11 {
                let x = 0.8 * if i % 2 == 0 { -(i / 2) as f32 } else { (i / 2 + 1) as f32 };
                let z = -2.05 - 0.75 * row as f32;
                let lantern = water_plan().lanterns.iter().any(|l| (l[0] - x).hypot(l[1] - z) < 0.7);
                if !lantern && (x - 1.5).hypot(z + 5.9) > 0.7 && x.hypot(z * 1.7) < 9.2 {
                    spots.push(water_out(centre, Vector::new(x, 0.95 + if z < -4.2 { 0.4 } else { 0. }, z)));
                }
            }
        }
        let to = self.glass_spot(actor, true, spots);
        self.warp(actor, to, None);
        self.water.upright.remove(&actor);
        let p = self.players.get_mut(&actor).unwrap();
        p.set_doorway(&mut self.physics, true);
        self.physics.bodies[p.body].set_rotation(water_turn(), true);
        self.revision += 1;
        Ok(())
    }
    fn water_leave(&mut self, actor: i32) {
        let Some(centre) = self.water.centre else { return };
        // On the ice round the circle.
        let spots = (0..24)
            .map(|i| {
                let a = i as f32 * std::f32::consts::TAU / 12.;
                let r = 2.2 + 0.8 * (i / 12) as f32;
                centre + Vector::new(r * a.sin(), 1.0, r * a.cos())
            })
            .collect();
        let to = self.glass_spot(actor, false, spots);
        self.warp(actor, to, None);
    }
    fn water_tick(&mut self) {
        let Some(centre) = self.water.centre else { return };
        if self.tick % crate::ticks(0.1) != 0 {
            return;
        }
        let mut below = Vec::new();
        for actor in self.water_inside() {
            let q = water_out(Vector::ZERO, self.physics.bodies[self.players[&actor].body].translation() - centre);
            let half = self.players[&actor].half();
            let gone = !q.is_finite() || q.y < -2. || q.y > 14. || q.x.hypot(q.z) > WATER_REACH + 3.;
            let sinking = q.x.hypot(q.z) < WATER_DEEP && q.y - half < 0.2;
            if !sinking {
                self.water.deep.remove(&actor);
            }
            let since = if sinking { *self.water.deep.entry(actor).or_insert(self.tick) } else { self.tick };
            if gone || self.tick - since >= WATER_SINK {
                self.water.deep.remove(&actor);
                self.water_leave(actor);
            } else {
                below.push((actor, q, half));
            }
        }
        if self.water.finale != 0 {
            if self.tick > self.water.finale + WATER_FINALE {
                let centre = self.water.centre;
                let deep = std::mem::take(&mut self.water.deep);
                self.water = StillWater { centre, deep, ..Default::default() };
                self.finery_quests.water.clear();
                self.revision += 1;
            }
            return;
        }
        let near = |q: &Vector, l: &[f32; 2], half: f32| (q.x - l[0]).hypot(q.z - l[1]) < WATER_TOUCH && q.y - half < 0.35;
        let above: Vec<(Vector, f32)> = self
            .players
            .values()
            .filter(|p| !p.removed && !p.in_doorway() && p.wing.is_none() && !p.role.flying && p.tumble.is_none() && p.seat.is_none())
            .map(|p| {
                let q = self.physics.bodies[p.body].translation() - centre;
                (Vector::new(q.x, q.y, -q.z), p.half())
            })
            .filter(|(q, _)| q.x.hypot(q.z) < 9.)
            .collect();
        let (tick, w) = (self.tick, &mut self.water);
        let was = (w.lit, w.alone.map(|t| t != 0), w.pair.map(|t| t != 0));
        let mut changed = false;
        let mut upright = std::collections::BTreeMap::new();
        for (k, l) in water_plan().lanterns.iter().enumerate() {
            if w.lit[k] != 0 {
                continue;
            }
            let here = below.iter().any(|(_, q, half)| near(q, l, *half));
            let mate = here && above.iter().any(|(q, half)| near(q, l, *half));
            w.alone[k] = if !here { 0 } else if w.alone[k] == 0 { tick.max(1) } else { w.alone[k] };
            w.pair[k] = if !mate { 0 } else if w.pair[k] == 0 { tick.max(1) } else { w.pair[k] };
            let paired = mate && tick - w.pair[k] >= WATER_PAIR;
            // Only an upright-to-crouched transition at this very wick counts. A held
            // dive, walking in low, or a crouch that missed the beat cannot fire later.
            let mut caught = false;
            if here && !mate {
                for (actor, q, half) in &below {
                    let p = &self.players[actor];
                    if !near(q, l, *half) || !p.grounded || p.role.flying || p.tumble.is_some() || self.quest.party.active(*actor) {
                        continue;
                    }
                    if !p.crouched {
                        upright.insert(*actor, k);
                    } else if w.upright.get(actor) == Some(&k) && water_echo_window(tick - w.alone[k]) {
                        caught = true;
                    }
                }
            }
            if caught || paired || here && tick - w.alone[k] >= WATER_ALONE {
                // Only the divers actually at this lantern when it lights earn its bit.
                for (actor, q, half) in &below {
                    let p = &self.players[actor];
                    if near(q, l, *half) && !p.role.flying && p.tumble.is_none() && !self.quest.party.active(*actor) {
                        if let Some(who) = p.finery_identity {
                            *self.finery_quests.water.entry(who).or_default() |= 1 << k;
                        }
                    }
                }
                if caught {
                    w.echoes |= 1 << k;
                }
                w.together |= paired;
                (w.lit[k], w.alone[k], w.pair[k]) = (tick.max(1), 0, 0);
            }
        }
        w.upright = upright;
        changed |= was != (w.lit, w.alone.map(|t| t != 0), w.pair.map(|t| t != 0));
        let last = *w.lit.iter().max().unwrap();
        if last != 0 && w.lit.contains(&0) && tick > last + WATER_FADE {
            w.lit = [0; 7];
            w.echoes = 0;
            self.finery_quests.water.clear();
            w.together = false;
            changed = true;
        }
        if !w.lit.contains(&0) && tick > last + crate::ticks(1.5) {
            w.finale = tick;
            w.kind = if w.together { 2 } else { 1 };
            changed = true;
            for (actor, ..) in below {
                let p = &self.players[&actor];
                let Some(who) = p.finery_identity else { continue };
                let colour = p.colors.get(..2).and_then(|c| u8::from_str_radix(c, 16).ok()).unwrap_or(0);
                crate::activities::TreeLight::add_to(&mut self.activities.flowers, WATER_MOST, who, colour);
            }
        }
        if changed {
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod water_tests {
    use super::*;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("water".into(), map, 1).unwrap();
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
    /// Own upright metres of the far side.
    fn at(r: &Room, actor: i32) -> Vector {
        water_out(Vector::ZERO, r.physics.bodies[r.players[&actor].body].translation() - r.map.point(WATER_AT))
    }
    fn on_ice(r: &mut Room, actor: i32, x: f32, z: f32) {
        let to = water_out(r.map.point(WATER_AT), Vector::new(x, -1.0, z));
        r.warp(actor, to, None);
    }
    fn press(r: &mut Room, actor: i32, direction: [f32; 2], crouch: bool, jump: bool) {
        r.input(actor, Input { seq: r.tick as u32 + 1, direction, crouch, jump, ..Default::default() }).unwrap();
    }
    fn ask(r: &mut Room, actor: i32) -> Result<()> {
        r.action(actor, Action::Property { key: WATER_ENTER.into(), expected: Value::Null, value: json!(1) })
    }
    fn dive(r: &mut Room, actor: i32) {
        on_ice(r, actor, 0.3, 0.2);
        for _ in 0..crate::ticks(1.) {
            press(r, actor, [0., 0.], true, false);
            r.step();
        }
        ask(r, actor).unwrap();
        press(r, actor, [0., 0.], false, false);
        wait(r, 1.);
        assert!(r.water_inside().contains(&actor), "{:?}", at(r, actor));
    }
    /// The world's direction for one of its own: z is turned over.
    fn go(r: &mut Room, actor: i32, way: &[[f32; 2]]) {
        for to in way {
            let mut left = crate::ticks(14.);
            loop {
                let q = at(r, actor);
                let d = [to[0] - q.x, to[1] - q.z];
                let far = d[0].hypot(d[1]);
                if far < 0.2 || !r.players[&actor].in_doorway() {
                    break;
                }
                left -= 1;
                assert!(left > 0, "stuck on the way to {to:?} at {q:?}");
                let k = 1. / far.max(1.);
                press(r, actor, [d[0] * k, d[1] * k], false, false);
                r.step();
            }
        }
    }

    #[test]
    fn the_dive_comes_out_standing_on_the_shore_and_the_deep_leads_home() {
        let mut r = room(1);
        dive(&mut r, 1);
        let q = at(&r, 1);
        assert!((q.y - 0.85).abs() < 0.05 && r.players[&1].grounded, "{q:?}");
        for to in [[0.4, -6.9], [7., -7.4], [12.6, 0.], [8., 9.], [0., 9.6]] {
            go(&mut r, 1, &[to]);
            println!("to {to:?} is {:?}", at(&r, 1));
        }
        let q = at(&r, 1);
        assert!((0.95..1.5).contains(&q.y), "ashore {q:?}");
        // The hedge holds.
        for _ in 0..crate::ticks(4.) {
            press(&mut r, 1, [0., 1.], false, false);
            r.step();
        }
        assert!(at(&r, 1).z < 14.8 && at(&r, 1).y < 2.);
        go(&mut r, 1, &[[0., 9.], [0., 2.2]]);
        assert!((at(&r, 1).y - 0.85 - 0.33).abs() < 0.06, "on the jetty {:?}", at(&r, 1));
        go(&mut r, 1, &[[0., 0.2]]);
        wait(&mut r, 1.4);
        assert!(!r.players[&1].in_doorway());
        let q = at(&r, 1);
        assert!(q.x.hypot(q.z) > WATER_CIRCLE && q.y < -0.7 && r.players[&1].grounded, "{q:?}");
        assert_eq!(r.physics.bodies[r.players[&1].body].rotation() * Vector::Y, Vector::Y);
        assert_eq!(r.envelope_trips, [0, 0]);
    }

    #[test]
    fn two_divers_surface_independently_when_one_disconnects() {
        let mut r = room(2);
        for actor in [1, 2] {
            dive(&mut r, actor);
        }
        for (actor, x) in [(1, -0.5), (2, 0.5)] {
            let body = r.players[&actor].body;
            let to = water_out(r.water.centre.unwrap(), Vector::new(x, 0.85, 0.));
            r.physics.bodies[body].set_translation(to, true);
        }
        wait(&mut r, 0.2);
        assert_eq!(r.water.deep.len(), 2);
        r.leave(1).unwrap();
        r.join_fixture(1, "new arrival".into()).unwrap();
        assert!(!r.water.deep.contains_key(&1));
        assert!(r.water.deep.contains_key(&2));
        wait(&mut r, 0.6);
        assert!(r.water.deep.is_empty() && r.water_inside().is_empty());
        assert!(at(&r, 2).y < -0.7 && r.players[&2].grounded);
    }

    #[test]
    fn nothing_of_it_reaches_through_the_ice() {
        let plan = water_plan();
        assert!(plan.solids.iter().all(|s| s[1] - s[4] / 2. > -0.1));
        assert!(plan.points.iter().all(|p| p[1] > -0.1));
        let mut r = room(1);
        // Along the shore and over the middle a guest's feet are where they always were.
        for (x, z) in [(0., 0.), (6., 1.), (-6.5, 0.), (0., -4.2), (3., 3.2)] {
            on_ice(&mut r, 1, x, z);
            wait(&mut r, 1.);
            let feet = -at(&r, 1).y - 0.85;
            assert!((0.09..0.15).contains(&feet), "{x} {z}: {feet}");
        }
    }

    #[test]
    fn a_jump_there_falls_back_to_the_grass() {
        let mut r = room(1);
        dive(&mut r, 1);
        go(&mut r, 1, &[[0.4, -6.9]]);
        let from = at(&r, 1).y;
        let mut top = from;
        for i in 0..crate::ticks(2.) {
            press(&mut r, 1, [0., 0.], false, i == 0);
            r.step();
            top = top.max(at(&r, 1).y);
        }
        assert!((at(&r, 1).y - from).abs() < 0.03 && r.players[&1].grounded);
        r.quest_to_hall(1);
        wait(&mut r, 1.);
        let floor = at(&r, 1).y;
        let mut hall = floor;
        for i in 0..crate::ticks(1.) {
            press(&mut r, 1, [0., 0.], false, i == 0);
            r.step();
            hall = hall.min(at(&r, 1).y);
        }
        assert!((top - from - (floor - hall)).abs() < 0.03, "{} there, {} at home", top - from, floor - hall);
    }

    #[test]
    fn four_guests_relight_a_broken_pair_and_only_present_divers_get_flowers() {
        let mut r = room(3);
        r.set_role(3, StageRole::Host).unwrap();
        dive(&mut r, 1);
        let [x, z] = water_plan().lanterns[0];
        let body = r.players[&1].body;
        let to = water_out(r.water.centre.unwrap(), Vector::new(x, 0.85, z));
        r.physics.bodies[body].set_translation(to, true);
        on_ice(&mut r, 2, x, z);
        wait(&mut r, 1.);
        assert_ne!(r.water.pair[0], 0);
        r.join_fixture(4, "late".into()).unwrap();
        r.leave(2).unwrap();
        wait(&mut r, 0.3);
        assert_eq!(r.water.pair[0], 0);
        r.join_fixture(8, "guest-2".into()).unwrap();
        on_ice(&mut r, 8, x, z);
        wait(&mut r, 0.9);
        assert_eq!(r.water.lit[0], 0);
        wait(&mut r, 1.);
        assert_ne!(r.water.lit[0], 0);
        dive(&mut r, 4);
        r.water.lit[1..].fill(r.tick);
        wait(&mut r, 1.3);
        r.kick(3, 4, "test").unwrap();
        wait(&mut r, 0.5);
        assert_eq!(r.water.kind, 2);
        assert_eq!(r.activities.flowers.len(), 1);
        assert_eq!(r.activities.flowers[0].who, r.finery_person(1).unwrap());
    }

    #[test]
    fn two_stand_sole_to_sole_and_light_the_ring_together() {
        let mut r = room(2);
        dive(&mut r, 1);
        let lanterns = water_plan().lanterns;
        for l in lanterns {
            on_ice(&mut r, 2, l[0], l[1]);
            // Round the deep, never through it.
            let q = at(&r, 1);
            let mid = [(q.x + l[0]) / 2., (q.z + l[1]) / 2.];
            let k = 4. / f32::hypot(mid[0], mid[1]).max(0.1);
            go(&mut r, 1, &[[mid[0] * k, mid[1] * k * 0.75], [l[0] * 1.08, l[1] * 1.08]]);
            wait(&mut r, 2.);
            assert!(r.water.lit.iter().any(|t| *t != 0), "{l:?}");
            let (a, b) = (r.physics.bodies[r.players[&1].body].translation(), r.physics.bodies[r.players[&2].body].translation());
            let gap = (b.y - 0.85) - (a.y + 0.85);
            assert!((0. ..0.17).contains(&gap), "soles {gap}");
        }
        wait(&mut r, 2.);
        assert_eq!(r.finery_progress(&r.players[&1])[2], 2);
        assert_eq!(r.finery_progress(&r.players[&2])[2], 0);
        assert_eq!(r.activities.finery[2].as_ref().map(|s| s.who), r.finery_person(1));
        assert_eq!((r.water.finale != 0, r.water.kind, r.activities.flowers.len()), (true, 2, 1));
        let told = r.snapshot();
        assert_eq!(told["properties"][WATER_KEY].as_array().unwrap().len(), 16);
        let kept = serde_json::to_string(&r.activities.estate()).unwrap();
        assert!(!kept.contains("guest-1"));
        let mut later = room(1);
        later.activities.set_estate(serde_json::from_str(&kept).unwrap());
        assert_eq!(later.activities.flowers.len(), 1);
        assert!(!serde_json::to_string(&room(1).activities.estate()).unwrap().contains("flowers"));
        go(&mut r, 1, &[[-4., -5.]]);
        wait(&mut r, 76.);
        assert!(r.finery_quests.water.is_empty(), "a new ring starts without credit");
        assert_eq!((r.water.finale, r.water.lit), (0, [0; 7]));
    }

    fn crouch_for(r: &mut Room, actor: i32, seconds: f64, down: bool) {
        for _ in 0..crate::ticks(seconds) {
            press(r, actor, [0., 0.], down, false);
            r.step();
        }
    }

    #[test]
    fn a_fresh_crouch_catches_the_echo_once_and_credits_only_the_diver_at_the_wick() {
        let mut r = room(2);
        dive(&mut r, 1);
        go(&mut r, 1, &[[1.3, -3.2]]);
        wait(&mut r, 0.2);
        let k = 3;
        let start = r.water.alone[k];
        assert_ne!(start, 0);
        while r.tick < start + crate::ticks(1.85) {
            r.step();
        }
        crouch_for(&mut r, 1, 0.2, true);
        let lit = r.water.lit[k];
        assert!(lit > start && lit - start < crate::ticks(2.2));
        assert_eq!(r.snapshot()["properties"][WATER_ECHO], 1 << k);
        assert_eq!(r.finery_progress(&r.players[&1])[2], 1);
        assert_eq!(r.finery_progress(&r.players[&2])[2], 0);
        assert!(!r.water.together);
        crouch_for(&mut r, 1, 3., true);
        assert_eq!(r.water.lit[k], lit);
        assert_eq!(r.water.echoes, 1 << k);
        // An unfinished ring can expire. No old return wave should play on the next lighting.
        r.tick += WATER_FADE;
        wait(&mut r, 0.2);
        assert_eq!(r.water.lit, [0; 7]);
        assert_eq!(r.snapshot()["properties"][WATER_ECHO], 0);
    }

    #[test]
    fn another_diver_cannot_inherit_a_departing_guests_ready_crouch() {
        let mut r = room(1);
        dive(&mut r, 1);
        go(&mut r, 1, &[[1.3, -3.2]]);
        wait(&mut r, 0.2);
        assert_eq!(r.water.upright.get(&1), Some(&3));
        r.leave(1).unwrap();
        r.join_fixture(1, "new arrival".into()).unwrap();
        assert!(!r.water.upright.contains_key(&1));
    }

    #[test]
    fn holding_an_early_crouch_misses_the_wave_but_the_next_one_can_be_caught() {
        let mut r = room(1);
        dive(&mut r, 1);
        go(&mut r, 1, &[[1.3, -3.2]]);
        crouch_for(&mut r, 1, 2.7, true);
        assert_eq!(r.water.lit, [0; 7]);
        assert_eq!(r.water.echoes, 0);
        crouch_for(&mut r, 1, 1., false);
        let start = r.water.alone[3];
        assert_ne!(start, 0);
        while r.tick < start + crate::ticks(4.35) {
            r.step();
        }
        crouch_for(&mut r, 1, 0.2, true);
        assert_eq!(r.water.echoes, 1 << 3);
        assert_ne!(r.water.lit[3], 0);
    }

    #[test]
    fn a_skater_has_priority_over_the_echo() {
        let mut r = room(2);
        dive(&mut r, 1);
        go(&mut r, 1, &[[1.3, -3.2]]);
        wait(&mut r, 1.);
        let [x, z] = water_plan().lanterns[3];
        on_ice(&mut r, 2, x, z);
        wait(&mut r, 0.65);
        assert_ne!(r.water.pair[3], 0);
        crouch_for(&mut r, 1, 0.2, true);
        assert_eq!(r.water.lit[3], 0);
        wait(&mut r, 1.);
        assert!(r.water.together);
        assert_ne!(r.water.lit[3], 0);
        assert_eq!(r.water.echoes, 0);
    }

    #[test]
    fn one_alone_lights_a_lantern_more_slowly() {
        let mut r = room(1);
        dive(&mut r, 1);
        go(&mut r, 1, &[[1.3, -3.2]]);
        wait(&mut r, 6.);
        assert_eq!(r.water.lit, [0; 7]);
        wait(&mut r, 4.);
        assert_eq!(r.water.lit.iter().filter(|t| **t != 0).count(), 1);
        assert_eq!(r.water.finale, 0);
    }

    #[test]
    fn only_a_guest_crouching_on_the_circle_comes_in() {
        let mut r = room(2);
        on_ice(&mut r, 1, 0., 0.);
        wait(&mut r, 0.5);
        assert!(ask(&mut r, 1).is_err(), "standing");
        on_ice(&mut r, 2, 3., 0.);
        for _ in 0..crate::ticks(0.6) {
            press(&mut r, 2, [0., 0.], true, false);
            r.step();
        }
        assert_eq!(ask(&mut r, 2).unwrap_err(), "out_of_reach");
        dive(&mut r, 1);
        assert!(ask(&mut r, 1).is_err(), "already there");
    }

    #[test]
    fn a_call_a_fall_a_party_and_leaving_all_end_it() {
        let mut r = room(4);
        for a in 1..=4 {
            dive(&mut r, a);
        }
        r.quest_to_hall(1);
        wait(&mut r, 0.3);
        assert!(!r.players[&1].in_doorway() && r.physics.colliders[r.players[&1].collider].collision_groups() == door_groups(false));
        assert_eq!(r.physics.bodies[r.players[&1].body].rotation() * Vector::Y, Vector::Y);
        let body = r.players[&2].body;
        r.physics.bodies[body].set_translation(r.map.point(WATER_AT) + Vector::new(0., 6., 0.), true);
        wait(&mut r, 0.4);
        assert!(!r.players[&2].in_doorway());
        press(&mut r, 3, [0., 0.], false, false);
        r.input(3, Input { seq: r.tick as u32 + 2, tumble: true, ..Default::default() }).unwrap();
        wait(&mut r, 1.);
        assert!(r.players[&3].tumble.is_some() && at(&r, 3).y > -0.1, "{:?}", at(&r, 3));
        // What is lit or thrown would fall into the sky there.
        let dark = r.action(4, Action::FestiveUse { kind: 0, mode: None, prop: None, slot: None });
        assert_eq!(dark.unwrap_err(), "out_of_reach");
        assert!(r.beyond(r.physics.bodies[r.players[&4].body].translation()) && !r.beyond(r.map.point([2., 0.6, -49.8])));
        r.leave(4).unwrap();
        r.join_fixture(5, "guest-4".into()).unwrap();
        assert!(!r.players[&5].in_doorway(), "a guest who comes back arrives as everybody does");
    }

    #[test]
    fn sixty_come_in_one_after_another() {
        let mut r = room(60);
        for a in 1..=60 {
            on_ice(&mut r, a, 0.2, 0.);
            for _ in 0..crate::ticks(0.4) {
                press(&mut r, a, [0., 0.], true, false);
                r.step();
            }
            r.envelope_trips = [0, 0];
            let _ = ask(&mut r, a);
            press(&mut r, a, [0., -1.], false, false);
            wait(&mut r, 0.4);
        }
        assert!(r.water_inside().len() > 55, "{}", r.water_inside().len());
    }
}
