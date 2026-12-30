// (2.35) The film on the stage screen (Mod/SilentFilm*.cs draws it).
//
// Like the town behind the glass it lies far from everything in the space of the moon door's library: the same flag on the
// player's row, the same collision group, and only the place tells them apart.
const FILM_AT: [f32; 3] = [-230., -60., 100.];
const FILM_SOUTH: f32 = 50.;
/// Half the set's width and depth.
const FILM_HALF: [f32; 2] = [17., 10.];

/// A piece of the film lies in each of the four other places. Whoever comes upon one has found it for everybody, for good.
/// From the moon door, from the middle behind the glass, from the ice (its own upright metres), from the middle of the hall.
const FILM_PIECES: [[f32; 3]; 4] = [[-2.6, 0., 6.4], [-5.2, -5.2, -5.6], [-6.6, 0.4, -5.2], [-4.4, 0., 4.4]];
const FILM_PIECE_REACH: f32 = 1.1;
/// Where the beam comes down: on the stage, or before it while the stage is locked, for then nobody could get to it.
const FILM_STAGE: [f32; 3] = [1.75, 0.42, 4.95];
const FILM_FLOOR: [f32; 3] = [0., 0., 1.6];
const FILM_BEAM: f32 = 1.3;
/// The screen has been nobody's for this long: not between two videos.
const FILM_WAITS: u64 = crate::ticks(12.);
const FILM_ROUND: u64 = crate::ticks(40.);
/// One still frame per round. Only the projector stops, never the guests or the repair counters.
const FILM_STILL: u64 = crate::ticks(4.);
/// What goes wrong, from when to when in the round: the hat, the lamp, the points, the rose. Then they meet, or do not.
const FILM_WRONG: [[f32; 2]; 4] = [[8., 14.], [15., 21.], [22., 28.], [29., 35.]];
const FILM_MEET: u64 = crate::ticks(36.);
/// Put right, it stays right for the three rounds after this one: whoever is alone can mend one a round.
const FILM_HOLDS: u64 = 3;
const FILM_LAMP: [f32; 2] = [0., 2.2];
const FILM_LEVER: [f32; 2] = [4.9, 0.7];
const FILM_ROSE: [f32; 2] = [-3.9, 0.8];
const FILM_AT_IT: u32 = 8;
const FILM_FINALE: u64 = crate::ticks(34.);
/// When in the finale the names come: who is there on their own feet by then has seen the film to its end.
const FILM_CREDITS: u64 = crate::ticks(11.);
/// In colour for a while after it, and then spoiled again.
const FILM_COLOURED: u64 = crate::ticks(240.);
pub const FILM_KEY: &str = "StarlightCabaret.film";
pub const FILM_CAST: &str = "StarlightCabaret.film.cast";
pub const FILM_ENTER: &str = "StarlightCabaret.film.enter";
pub const FILM_HOLD: &str = "StarlightCabaret.film.hold";

#[derive(serde::Deserialize)]
struct FilmPlan {
    solids: Vec<[f32; 8]>,
}
fn film_plan() -> &'static FilmPlan {
    static PLAN: std::sync::OnceLock<FilmPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/silent_film.json")).expect("invalid silent film"))
}
/// The hat on the wind, seconds after it is blown off (Mod/SilentFilm*.cs has the same).
fn film_hat(t: f32) -> Vector {
    let k = (t / 6.).clamp(0., 1.);
    Vector::new(5.5 - 14.5 * k, 1.75 + 0.45 * (t * 2.3).sin(), 0.6 - 5. * k + 0.8 * (t * 1.1).sin())
}

#[derive(Default)]
pub(crate) struct SilentFilm {
    centre: Option<Vector>,
    /// Since when nobody has wanted the screen; when the way was opened (0: shut).
    free: Option<u64>,
    open: u64,
    /// When the film began, for whoever came in first (0: nobody is there).
    began: u64,
    /// Start of the current stop and the last round that spent its stop.
    paused: u64,
    spent: u64,
    /// In which round each was put right, counted from 1; for how long somebody has been at the lamp or the lever.
    right: [u64; 4],
    held: [u32; 4],
    finale: u64,
    /// When the last finale let everybody out.
    over: u64,
    cast: Vec<i32>,
}

fn install_film(physics: &mut PhysicsWorld, map: &Map) -> Option<Vector> {
    map.colliders.iter().find(|c| c.name == "Fixture moon door lintel")?;
    let centre = map.point(FILM_AT);
    for &[x, y, z, w, h, d, yaw, pitch] in &film_plan().solids {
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

/// Whether a body that has the flag is in the film.
fn in_film(door: Vector, at: Vector) -> bool {
    far_west(door, at) && at.z - door.z > FILM_SOUTH - 24.35 // (the door stands at 24.35 of the map)
}
impl Player {
    fn in_film(&self, door: Option<Vector>, at: Vector) -> bool {
        self.in_doorway() && door.is_some_and(|d| in_film(d, at))
    }
}

impl Room {
    fn film_put(&self, state: &mut Value) {
        if self.film.centre.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("silent_film"));
        state["implemented"].as_array_mut().unwrap().push(json!("film_hold"));
        let clock = |t: u64| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let f = &self.film;
        let mut row = vec![self.activities.film as i32, clock(f.open), self.host_hall.locked as i32, clock(f.began)];
        row.extend(f.right.iter().map(|r| *r as i32));
        row.extend([clock(f.finale), clock(f.over)]);
        row.extend([clock(f.paused), f.spent as i32, (FILM_STILL * 1000 / crate::TICK_HZ as u64) as i32]);
        state["properties"][FILM_KEY] = json!(row);
        // An operator can go out of sight or return while the names are on screen.
        // Keep the original cast so a returning guest still gets their credit.
        state["properties"][FILM_CAST] = Value::Array(f.cast.iter().copied()
            .filter(|actor| self.players.get(actor).is_some_and(|p| !p.removed && !p.role.hidden && !p.role.flying))
            .map(Value::from).collect());
    }
    fn film_inside(&self) -> Vec<i32> {
        self.players
            .iter()
            .filter(|(_, p)| !p.removed && p.in_film(self.library_door, self.physics.bodies[p.body].translation()))
            .map(|(a, _)| *a)
            .collect()
    }
    /// No video, no operator's picture, no scores, nobody called up to sing, no game.
    fn film_free(&self) -> bool {
        !self.screen_busy() && self.broadcast == 0 && !self.quest.board && self.karaoke.run.is_none() && !self.quest.party.running()
    }
    fn film_foot(&self) -> [f32; 3] {
        if self.host_hall.locked { FILM_FLOOR } else { FILM_STAGE }
    }
    fn film_enter(&mut self, actor: i32) -> Result<()> {
        let centre = self.film.centre.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if self.film.open == 0 || self.film.finale != 0 {
            return Err("mechanism_busy".into());
        }
        let (at, foot) = (self.physics.bodies[p.body].translation(), self.map.point(self.film_foot()));
        if (at.x - foot.x).hypot(at.z - foot.z) > FILM_BEAM || !(0. ..2.2).contains(&(at.y - foot.y)) {
            return Err("out_of_reach".into());
        }
        if self.is_jailed(actor) || p.mine || p.in_doorway() || p.wing.is_some() || p.seat.is_some() || p.role.flying || p.role.visit.is_some() || p.tumble.is_some()
            || self.quest.party.active(actor) || self.activities.riding(&actor)
        {
            return Err("mechanism_busy".into());
        }
        let spots = (0..75)
            .map(|i| {
                let (row, k) = (i / 15, i % 15);
                let x = 0.9 * if k % 2 == 0 { -(k / 2) as f32 } else { (k / 2 + 1) as f32 };
                centre + Vector::new(x, 0.95, -4.1 - 0.8 * row as f32)
            })
            .collect();
        let to = self.glass_spot(actor, true, spots);
        self.warp(actor, to, None);
        self.players.get_mut(&actor).unwrap().set_doorway(&mut self.physics, true);
        self.revision += 1;
        Ok(())
    }
    /// Out by the beam: on the stage round it, or on the floor before the stage while somebody else has it.
    fn film_leave(&mut self, actor: i32) {
        let shut = self.film.open == 0 || self.players.get(&actor).is_some_and(|p| self.kept_off_stage(p));
        let foot = self.map.point(FILM_STAGE);
        let to = if shut {
            self.stage_spot(actor, self.map.point(self.film_foot()))
        } else {
            let spots: Vec<Vector> = (0..24)
                .map(|i| {
                    let a = i as f32 * std::f32::consts::TAU / 12.;
                    let r = 1.65 + 0.7 * (i / 12) as f32;
                    foot + Vector::new(r * a.sin(), 0.95, r * a.cos())
                })
                .filter(|q| {
                    let m = *q - self.map.point([0.; 3]);
                    on_stage([m.x, m.z]) && m.z < 6.3 && m.x < 3.3
                        && self.physics.intersect_shape(Pose::from_translation(*q), &standing(), QueryFilter::default().groups(door_groups(false)).predicate(&|_, c| c.parent().is_none())).next().is_none()
                })
                .collect();
            let clear = |q: &Vector| self.players.iter().all(|(a, p)| *a == actor || p.in_doorway() || self.physics.bodies[p.body].translation().distance(*q) > 0.6);
            match spots.into_iter().find(clear) {
                Some(q) => q,
                None => self.stage_spot(actor, foot),
            }
        };
        self.warp(actor, to, None);
    }
    /// A guest on foot in one of the four places who has come upon the piece that lies there.
    fn film_pieces(&mut self) {
        if self.activities.film == 15 {
            return;
        }
        let Some(door) = self.library_door else { return };
        for p in self.players.values() {
            if p.removed || !p.in_doorway() || p.mine || p.tumble.is_some() || p.role.flying {
                continue;
            }
            let at = self.physics.bodies[p.body].translation();
            let hall = road_plan().pads[1];
            let (k, q) = if p.aloft(self.library_door, at) {
                (3, at - self.map.point([hall[0], hall[1], hall[2]]))
            } else if p.under_ice(self.library_door, at) {
                let Some(centre) = self.water.centre else { continue };
                (2, water_out(Vector::ZERO, at - centre))
            } else if p.behind_glass(self.library_door, at) {
                let Some(centre) = self.glass.centre else { continue };
                (1, at - centre)
            } else if !far_west(door, at) {
                (0, at - door)
            } else {
                continue;
            };
            let [x, y, z] = FILM_PIECES[k];
            if self.activities.film >> k & 1 == 0 && (q.x - x).hypot(q.z - z) < FILM_PIECE_REACH && (-0.2..2.).contains(&(q.y - y)) {
                self.activities.film |= 1 << k;
                self.revision += 1;
            }
        }
    }
    /// The names have come: whoever stands here now has seen it to the end.
    fn film_ended(&self) -> bool {
        self.film.finale != 0 && self.tick >= self.film.finale + FILM_CREDITS
    }
    /// The round it is, counted from 1, and how many seconds of it have gone.
    fn film_now(&self) -> (u64, f32) {
        let t = self.tick.saturating_sub(self.film.began + self.film_stopped());
        (t / FILM_ROUND + 1, (t % FILM_ROUND) as f32 / crate::TICK_HZ as f32)
    }
    fn film_stopped(&self) -> u64 {
        if self.film.paused == 0 { 0 } else { self.tick.saturating_sub(self.film.paused).min(FILM_STILL) }
    }
    /// A button press is for one particular shot. A late packet must not stop
    /// the next scene or use up the next round's chance.
    fn film_hold(&mut self, actor: i32, value: &Value) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        if !p.in_film(self.library_door, at) || !at.is_finite() || self.film.centre.is_none() {
            return Err("out_of_reach".into());
        }
        let (round, t) = self.film_now();
        if p.removed || p.mine || p.tumble.is_some() || p.role.flying || self.quest.party.active(actor)
            || self.film.began == 0 || self.film.finale != 0 || self.film.over != 0
            || self.film.paused != 0 || self.film.spent == round
        {
            return Err("mechanism_busy".into());
        }
        // Wait until a fault can actually be repaired, including the falling rose.
        let Some(k) = FILM_WRONG.iter().position(|&[from, to]| t >= from + 1. && t < to) else {
            return Err("mechanism_busy".into());
        };
        let offset = (round - 1) * FILM_ROUND * 1000 / crate::TICK_HZ as u64 + FILM_WRONG[k][0] as u64 * 1000;
        let shot = crate::activities::Activities::clock(self.film.began).wrapping_add(offset as i32);
        if self.film_right(k) || value.as_i64() != Some(shot as i64) {
            return Err("mechanism_busy".into());
        }
        self.film.paused = self.tick;
        self.film.spent = round;
        self.revision += 1;
        Ok(())
    }
    fn film_right(&self, k: usize) -> bool {
        self.film.right[k] != 0 && self.film_now().0 <= self.film.right[k] + FILM_HOLDS
    }
    fn film_tick(&mut self) {
        let Some(centre) = self.film.centre else { return };
        if self.tick % crate::ticks(0.1) != 0 {
            return;
        }
        self.film_pieces();
        self.film.free = if self.film_free() { self.film.free.or(Some(self.tick)) } else { None };
        let open = self.activities.film == 15 && self.film.free.is_some_and(|t| self.tick - t >= FILM_WAITS);
        if open != (self.film.open != 0) {
            self.film.open = if open { self.tick.max(1) } else { 0 };
            self.revision += 1;
        }
        let mut inside = self.film_inside();
        inside.retain(|actor| {
            let q = self.physics.bodies[self.players[actor].body].translation() - centre;
            // The way back is the white picture behind them.
            let out = q.z < -9.1 && q.x.abs() < 2.4 && self.film.finale == 0;
            if out || !q.is_finite() || q.y < -3. {
                self.film_leave(*actor);
                return false;
            }
            true
        });
        if self.film.finale != 0 {
            if self.tick >= self.film.finale + FILM_FINALE || inside.is_empty() {
                let done = !inside.is_empty();
                for actor in inside {
                    self.film_leave(actor);
                }
                self.film.over = if done { self.tick } else { 0 };
                (self.film.finale, self.film.began, self.film.right, self.film.held) = Default::default();
                (self.film.paused, self.film.spent) = (0, 0);
                self.film.cast.clear();
                self.finery_quests.film = [None; 4];
                self.revision += 1;
            }
            return;
        }
        if self.film.over != 0 {
            if self.tick < self.film.over + FILM_COLOURED {
                return;
            }
            self.film.over = 0;
            self.revision += 1;
        }
        if inside.is_empty() {
            if self.film.began != 0 {
                (self.film.began, self.film.right, self.film.held) = Default::default();
                (self.film.paused, self.film.spent) = (0, 0);
                self.finery_quests.film = [None; 4];
                self.revision += 1;
            }
            return;
        }
        if self.film.began == 0 {
            self.film.began = self.tick.max(1);
            self.revision += 1;
        }
        let (round, t) = self.film_now();
        let mut repaired = false;
        for k in 0..4 {
            let [from, to] = FILM_WRONG[k];
            if self.film_right(k) || !(from..to).contains(&t) {
                self.film.held[k] = 0;
                continue;
            }
            let helper = inside.iter().copied().find(|a| {
                let p = &self.players[a];
                let q = self.physics.bodies[p.body].translation() - centre;
                let by = |at: [f32; 2], far: f32| (q.x - at[0]).hypot(q.z - at[1]) < far && q.y < 2.;
                p.tumble.is_none() && !p.role.flying
                    && match k {
                        0 => q.distance(film_hat(t - from)) < 1.15,
                        1 => by(FILM_LAMP, 1.15),
                        2 => by(FILM_LEVER, 1.1),
                        _ => t > from + 0.8 && by(FILM_ROSE, 0.85),
                    }
            });
            self.film.held[k] = if helper.is_some() { self.film.held[k] + 1 } else { 0 };
            // The hat and the rose are had at a touch; the lamp and the lever take a moment.
            if self.film.held[k] >= if k == 0 || k == 3 { 1 } else { FILM_AT_IT } {
                self.finery_quests.film[k] = helper.and_then(|a| self.finery_person(a));
                self.film.right[k] = round;
                self.film.held[k] = 0;
                repaired = true;
                self.revision += 1;
            }
        }
        // Advance the origin once on release, instead of broadcasting a moving
        // timestamp throughout the pause. Both clocks agree for late arrivals.
        if self.film.paused != 0 && (repaired || self.film_stopped() == FILM_STILL) {
            self.film.began += self.film_stopped();
            self.film.paused = 0;
            self.revision += 1;
        }
        if (self.tick - self.film.began) % FILM_ROUND >= FILM_MEET && (0..4).all(|k| self.film_right(k)) {
            self.film.finale = self.tick;
            self.film.cast = inside;
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod film_tests {
    use super::*;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("film".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn put(r: &mut Room, actor: i32, at: [f32; 3], q: Vector) {
        r.warp(actor, r.map.point(at) + q, None);
        r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
    }

    /// Whether somebody can stand there.
    fn room_at(r: &Room, x: f32, z: f32) -> bool {
        let at = Pose::from_translation(r.film.centre.unwrap() + Vector::new(x, 0.95, z));
        r.physics.intersect_shape(at, &standing(), QueryFilter::default().groups(door_groups(true))).next().is_none()
    }

    #[test]
    fn nothing_on_the_square_shuts_anybody_in_or_stands_in_the_way() {
        let r = room(0);
        const STEP: f32 = 0.2;
        let (cols, rows) = (168, 78);
        let at = |i: i32, k: i32| (-16.7 + STEP * i as f32, -9.6 + STEP * k as f32);
        let mut free = std::collections::BTreeSet::new();
        for i in 0..cols {
            for k in 0..rows {
                let (x, z) = at(i, k);
                if room_at(&r, x, z) {
                    free.insert((i, k));
                }
            }
        }
        // From where they come in, on foot, everywhere there is room.
        let first = *free.iter().find(|(i, k)| { let (x, z) = at(*i, *k); x.abs() < 0.11 && (z + 4.1).abs() < 0.11 }).unwrap();
        let (mut seen, mut next) = (std::collections::BTreeSet::from([first]), vec![first]);
        while let Some((i, k)) = next.pop() {
            for q in [(i + 1, k), (i - 1, k), (i, k + 1), (i, k - 1)] {
                if free.contains(&q) && seen.insert(q) {
                    next.push(q);
                }
            }
        }
        let shut: Vec<_> = free.difference(&seen).map(|(i, k)| at(*i, *k)).collect();
        assert!(shut.is_empty(), "{} places nobody gets out of: {:?}", shut.len(), &shut[..shut.len().min(8)]);
        for i in 0..75 {
            let x = 0.9 * if i % 15 % 2 == 0 { -((i % 15) / 2) as f32 } else { ((i % 15) / 2 + 1) as f32 };
            assert!(room_at(&r, x, -4.1 - 0.8 * (i / 15) as f32), "arrival {i}");
        }
        for t in 0..60 {
            let h = film_hat(t as f32 * 0.1);
            assert!(room_at(&r, h.x, h.z), "under the hat at {h:?}");
        }
        for (x, z) in [(FILM_LAMP[0] + 0.7, FILM_LAMP[1] - 0.6), (FILM_LEVER[0], FILM_LEVER[1] - 0.5), (FILM_ROSE[0], FILM_ROSE[1]), (0., -9.3), (-9.2, 2.4)] {
            assert!(room_at(&r, x, z), "{x} {z}");
        }
    }

    /// Everything that goes wrong is before the eyes of whoever has just come in, wherever they were set down.
    #[test]
    fn all_four_are_in_sight_of_the_first_arrival() {
        let (x, z) = (0., -4.1);
        for at in [FILM_LAMP, FILM_LEVER, FILM_ROSE, [film_hat(1.5).x, film_hat(1.5).z]] {
            let off = (at[0] - x).atan2(at[1] - z).to_degrees();
            assert!(off.abs() < 47., "{at:?} at {off} degrees"); // half of what one sees at once is 51
        }
    }

    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn ask(r: &mut Room, actor: i32) -> Result<()> {
        r.action(actor, Action::Property { key: FILM_ENTER.into(), expected: Value::Null, value: json!(1) })
    }
    fn beam(r: &mut Room, actor: i32) {
        let to = r.map.point(r.film_foot()) + Vector::Y * 0.95;
        r.warp(actor, to, None);
    }
    fn open(guests: i32) -> Room {
        let mut r = room(guests);
        r.activities.film = 15;
        wait(&mut r, 12.5);
        assert!(r.film.open != 0);
        r
    }
    fn go_in(r: &mut Room, actor: i32) {
        beam(r, actor);
        ask(r, actor).unwrap();
        wait(r, 0.3);
        assert!(r.film_inside().contains(&actor));
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let b = r.players[&actor].body;
        let y = r.physics.bodies[b].translation().y;
        let c = r.film.centre.unwrap();
        r.physics.bodies[b].set_translation(Vector::new(c.x + x, y, c.z + z), true);
    }
    /// Until this second of a round (of this one, if it is still to come).
    fn until(r: &mut Room, second: f32) {
        while r.film_now().1 >= second {
            r.step();
        }
        while r.film_now().1 < second {
            r.step();
        }
    }
    fn mend(r: &mut Room, actor: i32, k: usize) {
        match k {
            0 => {
                until(r, 10.);
                let h = film_hat(r.film_now().1 - 8.);
                stand(r, actor, h.x, h.z);
            }
            1 => { until(r, 16.); stand(r, actor, FILM_LAMP[0] + 0.8, FILM_LAMP[1] - 0.5) }
            2 => { until(r, 23.); stand(r, actor, FILM_LEVER[0] - 0.7, FILM_LEVER[1] - 0.4) }
            _ => { until(r, 31.); stand(r, actor, FILM_ROSE[0], FILM_ROSE[1] - 0.4) }
        }
        wait(r, 1.2);
        assert!(r.film_right(k), "{k} at {:?} held {:?}", r.film_now(), r.film.held);
        stand(r, actor, -12., -6.);
    }

    fn freeze(r: &mut Room, actor: i32, shot: i32) -> Result<()> {
        r.action(actor, Action::Property { key: FILM_HOLD.into(), expected: Value::Null, value: json!(shot) })
    }

    #[test]
    fn a_late_arrival_can_catch_the_stopped_hat_and_only_the_catcher_gets_credit() {
        let mut r = open(2);
        go_in(&mut r, 1);
        let began = r.film.began;
        let stamp = crate::activities::Activities::clock(began);
        until(&mut r, 10.);
        assert!(freeze(&mut r, 2, stamp + 8000).is_err(), "outside the film");
        assert!(freeze(&mut r, 1, stamp + 15000).is_err(), "not this shot");
        freeze(&mut r, 1, stamp + 8000).unwrap();
        let now = r.film_now();
        let paused = r.tick;
        go_in(&mut r, 2);
        wait(&mut r, 1.);
        assert_eq!(r.film_now(), now);
        assert!(freeze(&mut r, 2, stamp + 8000).is_err());
        let row = r.snapshot()["properties"][FILM_KEY].clone();
        assert_eq!(row[10], crate::activities::Activities::clock(paused));
        assert_eq!((row[11].as_i64(), row[12].as_i64()), (Some(1), Some(4000)));
        let hat = film_hat(now.1 - 8.);
        stand(&mut r, 2, hat.x, hat.z);
        wait(&mut r, 0.3);
        assert!(r.film_right(0) && r.film.paused == 0 && r.film_now().1 > now.1);
        assert_eq!(r.finery_progress(&r.players[&1])[4], 0);
        assert_eq!(r.finery_progress(&r.players[&2])[4], 1);
        until(&mut r, 16.);
        let next = crate::activities::Activities::clock(r.film.began) + 15000;
        assert!(freeze(&mut r, 2, next).is_err(), "one stop for the entire audience");
    }

    #[test]
    fn film_stop_expires_once_and_a_stale_press_cannot_reach_the_next_round() {
        let mut r = open(2);
        go_in(&mut r, 1);
        let began = r.film.began;
        let stamp = crate::activities::Activities::clock(began);
        assert!(freeze(&mut r, 1, stamp + 8000).is_err(), "opening titles");
        until(&mut r, 27.7);
        freeze(&mut r, 1, stamp + 22000).unwrap();
        for _ in 0..42 {
            wait(&mut r, 0.1);
            assert!(freeze(&mut r, 1, stamp + 22000).is_err());
        }
        assert_eq!(r.film.began, began + FILM_STILL);
        assert_eq!(r.film.paused, 0);
        assert!((r.film_now().1 - 27.9).abs() < 0.05);
        until(&mut r, 23.);
        assert!(freeze(&mut r, 1, stamp + 22000).is_err());
        freeze(&mut r, 1, stamp + 4000 + 40000 + 22000).unwrap();
        r.leave(1).unwrap();
        wait(&mut r, 0.3);
        assert_eq!((r.film.began, r.film.paused, r.film.spent), (0, 0, 0));
        go_in(&mut r, 2);
        assert_eq!(r.film_now().0, 1);
    }

    #[test]
    fn the_projector_waits_for_the_repair_but_the_finale_never_stops() {
        let mut r = open(1);
        go_in(&mut r, 1);
        r.film.right = [1, 0, 1, 1];
        let stamp = crate::activities::Activities::clock(r.film.began);
        until(&mut r, 10.);
        assert!(freeze(&mut r, 1, stamp + 8000).is_err(), "already repaired");
        until(&mut r, 20.5);
        stand(&mut r, 1, 0.8, 1.7);
        wait(&mut r, 0.2);
        assert_ne!(r.film.held[1], 0);
        freeze(&mut r, 1, stamp + 15000).unwrap();
        wait(&mut r, 0.7);
        assert_eq!(r.film.right, [1; 4]);
        assert_eq!(r.film.paused, 0);
        until(&mut r, 36.2);
        assert_ne!(r.film.finale, 0);
        let finale = r.film.finale;
        assert!(freeze(&mut r, 1, stamp + 15000).is_err());
        wait(&mut r, 11.);
        assert!(r.film_ended() && r.film.cast == [1] && r.film.finale == finale);
    }

    #[test]
    fn every_piece_can_be_stood_at_and_counts_for_everybody_and_is_kept() {
        let mut r = room(2);
        let door = r.library_door.unwrap();
        let hall = road_plan().pads[1];
        for k in 0..4 {
            let q = Vector::from_array(FILM_PIECES[k]) + Vector::Y * 0.95;
            let to = match k {
                0 => door + q,
                1 => r.glass.centre.unwrap() + q,
                2 => water_out(r.water.centre.unwrap(), q),
                _ => r.map.point([hall[0], hall[1], hall[2]]) + q,
            };
            assert_eq!(r.activities.film, (1 << k) - 1);
            r.warp(1, to, None);
            let p = r.players.get_mut(&1).unwrap();
            p.set_doorway(&mut r.physics, true);
            if k == 2 {
                r.physics.bodies[p.body].set_rotation(water_turn(), true);
            }
            if k == 3 {
                (p.high, p.aloft_now) = (true, true);
                r.physics.colliders[p.collider].set_collision_groups(p.walk_groups());
            }
            wait(&mut r, 1.5);
            let p = &r.players[&1];
            assert!(p.grounded && p.in_doorway(), "{k} stands: {:?} from {to:?}", r.physics.bodies[p.body].translation());
            assert_eq!(r.activities.film, (2 << k) - 1, "{k}");
        }
        let kept = serde_json::to_string(&r.activities.estate()).unwrap();
        assert!(kept.contains("\"film\":15") && !kept.contains("guest-1"));
        let mut later = room(1);
        later.activities.set_estate(serde_json::from_str(&kept).unwrap());
        wait(&mut later, 12.5);
        assert!(later.activities.film == 15 && later.film.open != 0 && later.film.began == 0);
        assert!(!serde_json::to_string(&room(1).activities.estate()).unwrap().contains("film"), "nothing of it in a save without it");
    }

    #[test]
    fn the_way_is_there_only_with_all_four_and_a_free_screen() {
        let mut r = room(2);
        r.activities.film = 7;
        wait(&mut r, 14.);
        beam(&mut r, 1);
        assert!(r.film.open == 0 && ask(&mut r, 1).is_err());
        r.activities.film = 15;
        wait(&mut r, 0.3);
        assert!(r.film.open != 0);
        assert_eq!(ask(&mut r, 2).unwrap_err(), "out_of_reach");
        r.quest.board = true;
        wait(&mut r, 0.3);
        assert!(r.film.open == 0 && ask(&mut r, 1).is_err(), "the scores have the screen");
        r.quest.board = false;
        wait(&mut r, 5.);
        assert!(r.film.open == 0, "not at once: there may be another video");
        wait(&mut r, 8.);
        assert!(r.film.open != 0);
        r.quest.party.open("hide", 300, r.tick).unwrap();
        wait(&mut r, 0.3);
        assert!(r.film.open == 0, "a game");
    }

    #[test]
    fn a_locked_stage_shuts_nobody_out_and_a_wanted_screen_throws_nobody_out() {
        let mut r = open(3);
        r.host_hall.locked = true;
        wait(&mut r, 0.3);
        assert_eq!(r.film_foot(), FILM_FLOOR);
        go_in(&mut r, 1);
        r.host_hall.locked = false;
        go_in(&mut r, 2);
        r.quest.board = true;
        wait(&mut r, 3.);
        assert_eq!(r.film_inside(), [1, 2]);
        for a in 1..=2 {
            stand(&mut r, a, 0., -9.4);
            wait(&mut r, 0.6);
            let q = r.physics.bodies[r.players[&a].body].translation() - r.map.point([0.; 3]);
            assert!(!r.players[&a].in_doorway() && !on_stage([q.x, q.z]) && q.x.abs() < 7.5 && q.z.abs() < 7.5, "beside the stage: {q:?}");
        }
        r.quest.board = false;
        wait(&mut r, 13.);
        go_in(&mut r, 3);
        stand(&mut r, 3, 0., -9.4);
        wait(&mut r, 0.6);
        let q = r.physics.bodies[r.players[&3].body].translation() - r.map.point([0.; 3]);
        assert!(on_stage([q.x, q.z]) && r.players[&3].grounded, "on the stage: {q:?}");
    }

    #[test]
    fn the_locked_stage_returns_guests_clear_of_the_floor_beam() {
        let mut r = open(4);
        r.host_hall.locked = true;
        // Two leave by the white picture. Keep them there while the other two see the ending.
        for actor in 1..=2 {
            go_in(&mut r, actor);
        }
        stand(&mut r, 1, -0.6, -9.4);
        stand(&mut r, 2, 0.6, -9.4);
        wait(&mut r, 4.);
        assert!(r.film_inside().is_empty());
        for actor in 3..=4 {
            go_in(&mut r, actor);
        }
        end(&mut r);
        wait(&mut r, 38.);
        assert!(r.film.over != 0 && r.film.open != 0 && r.film_inside().is_empty());
        for actor in 1..=4 {
            let p = &r.players[&actor];
            let q = r.physics.bodies[p.body].translation() - r.map.point(FILM_FLOOR);
            assert!(!p.in_doorway() && p.grounded && q.x.hypot(q.z) > FILM_BEAM, "guest {actor} landed at {q:?}");
            assert_eq!(ask(&mut r, actor).unwrap_err().to_string(), "out_of_reach");
        }
    }

    #[test]
    fn both_beams_are_walked_into_from_the_hall() {
        for locked in [false, true] {
            let mut r = open(1);
            r.host_hall.locked = locked;
            wait(&mut r, 0.3);
            let foot = r.map.point(r.film_foot());
            r.warp(1, r.map.point([0., 0.95, -4.]), None);
            // Up the aisle first, then across to it.
            let way = [r.map.point([0., 0., 1.2]), if locked { foot } else { r.map.point([0.6, 0., 4.2]) }, foot];
            for to in way {
                for n in 0..crate::ticks(9.) {
                    let q = r.physics.bodies[r.players[&1].body].translation();
                    let d = [to.x - q.x, to.z - q.z];
                    let far = d[0].hypot(d[1]);
                    if far < 0.3 {
                        break;
                    }
                    assert!(n + 1 < crate::ticks(9.), "stuck, locked {locked}, at {:?}", q - r.map.point([0.; 3]));
                    r.input(1, Input { seq: r.tick as u32 + 1, direction: [d[0] / far.max(1.), d[1] / far.max(1.)], ..Default::default() }).unwrap();
                    r.step();
                }
            }
            ask(&mut r, 1).unwrap();
        }
    }

    #[test]
    fn alone_one_a_round_is_enough_and_the_film_is_spoiled_again_later() {
        let mut r = open(2);
        go_in(&mut r, 1);
        for k in 0..4 {
            mend(&mut r, 1, k);
            if k < 3 {
                until(&mut r, 39.);
                assert_eq!(r.film.finale, 0);
                until(&mut r, 1.);
            }
        }
        until(&mut r, 36.2);
        assert!(r.film.finale != 0 && r.film.cast == [1]);
        beam(&mut r, 2);
        assert!(ask(&mut r, 2).is_err(), "not into the credits");
        wait(&mut r, 34.5);
        assert!(r.film_inside().is_empty() && r.film.over != 0);
        let q = r.physics.bodies[r.players[&1].body].translation() - r.map.point([0.; 3]);
        assert!(on_stage([q.x, q.z]), "{q:?}");
        go_in(&mut r, 2);
        wait(&mut r, 100.);
        assert!(r.film.finale == 0 && r.film.over != 0, "still in colour, nothing to mend");
        wait(&mut r, 145.);
        assert!(r.film.over == 0 && r.film.began != 0 && r.film.right == [0; 4], "spoiled again");
    }

    #[test]
    fn a_repair_wears_out_and_together_it_takes_one_round() {
        let mut r = open(4);
        go_in(&mut r, 1);
        mend(&mut r, 1, 0);
        for _ in 0..3 {
            until(&mut r, 39.);
            assert!(r.film_right(0));
            until(&mut r, 1.);
        }
        until(&mut r, 39.);
        until(&mut r, 1.);
        assert!(!r.film_right(0), "round {:?}", r.film_now());
        for a in 2..=4 {
            go_in(&mut r, a);
        }
        for k in 0..4 {
            mend(&mut r, k as i32 + 1, k);
        }
        until(&mut r, 36.2);
        assert!(r.film.finale != 0 && r.film.cast == [1, 2, 3, 4]);
    }

    #[test]
    fn four_guests_keep_repairs_when_the_cast_changes_mid_scene() {
        let mut r = open(3);
        for actor in 1..=3 {
            go_in(&mut r, actor);
        }
        mend(&mut r, 1, 0);
        let began = r.film.began;
        r.join_fixture(4, "late".into()).unwrap();
        assert_eq!(r.snapshot()["properties"][FILM_KEY][4], 1);
        r.leave(1).unwrap();
        r.join_fixture(8, "guest-1".into()).unwrap();
        go_in(&mut r, 4);
        go_in(&mut r, 8);
        assert_eq!(r.finery_progress(&r.players[&8])[4], 1);
        assert_eq!(r.finery_progress(&r.players[&4])[4], 0);
        assert_eq!((r.film.began, r.film.right), (began, [1, 0, 0, 0]));
        mend(&mut r, 2, 1);
        stand(&mut r, 2, -2., -3.);
        walk(&mut r, 2);
        mend(&mut r, 4, 2);
        mend(&mut r, 8, 3);
        until(&mut r, 36.2);
        assert_eq!(r.film.cast, [2, 3, 4, 8]);
        r.leave(8).unwrap();
        r.join_fixture(8, "replacement".into()).unwrap();
        assert_eq!(r.snapshot()["properties"][FILM_CAST], json!([2, 3, 4]));
        wait(&mut r, 35.);
        assert!(r.film.over != 0 && r.film_inside().is_empty());
        assert_eq!(owner(&r), Some(2), "the first eligible guest still there at the credits");
        assert_eq!(r.players[&8].finery_own, 0);
    }

    #[test]
    fn a_removed_guest_cannot_find_a_strip_or_finish_a_repair() {
        let mut r = room(4);
        r.set_role(4, StageRole::Host).unwrap();
        let strip = r.library_door.unwrap() + Vector::from_array(FILM_PIECES[0]) + Vector::Y * 0.95;
        r.warp(1, strip, None);
        r.players.get_mut(&1).unwrap().set_doorway(&mut r.physics, true);
        r.kick(4, 1, "test").unwrap();
        wait(&mut r, 0.3);
        assert_eq!(r.activities.film, 0);
        r.activities.film = 15;
        wait(&mut r, 12.5);
        for actor in [2, 3] {
            go_in(&mut r, actor);
        }
        until(&mut r, 16.);
        stand(&mut r, 2, 0.8, 1.7);
        wait(&mut r, 0.5);
        assert_ne!(r.film.held[1], 0);
        r.kick(4, 2, "test").unwrap();
        wait(&mut r, 0.5);
        assert_eq!((r.film.held[1], r.film.right[1]), (0, 0));
        stand(&mut r, 3, -0.8, 1.7);
        wait(&mut r, 1.);
        assert!(r.film_right(1));
    }

    #[test]
    fn a_call_a_goodbye_and_an_empty_film_all_leave_it_whole() {
        let mut r = open(3);
        for a in 1..=2 {
            go_in(&mut r, a);
        }
        mend(&mut r, 1, 1);
        r.quest_to_hall(1);
        r.leave(2).unwrap();
        wait(&mut r, 0.5);
        assert!(r.film_inside().is_empty() && r.film.began == 0 && r.film.right == [0; 4]);
        assert!(!r.players[&1].in_doorway());
        go_in(&mut r, 3);
        for k in 0..4 {
            r.film.right[k] = 1;
        }
        until(&mut r, 36.2);
        assert!(r.film.finale != 0);
        r.leave(3).unwrap();
        wait(&mut r, 0.3);
        assert!(r.film.finale == 0 && r.film.over == 0, "nobody saw it");
    }

    fn end(r: &mut Room) {
        r.film.right = [r.film_now().0; 4];
        until(r, 36.2);
        assert!(r.film.finale != 0);
    }
    fn walk(r: &mut Room, actor: i32) {
        for _ in 0..crate::ticks(3.) {
            r.input(actor, Input { seq: r.tick as u32 + 1, direction: [1., 0.], ..Default::default() }).unwrap();
            r.step();
        }
    }
    fn owner(r: &Room) -> Option<i32> {
        r.players.iter().find(|(_, p)| p.finery_own >> 4 & 1 == 1).map(|(a, _)| *a)
    }

    #[test]
    fn credits_follow_an_operators_visibility_during_the_finale() {
        let mut r = open(2);
        r.set_role(2, StageRole::Operator).unwrap();
        r.role_set(2, RoleSwitch::Primary, true).unwrap();
        go_in(&mut r, 1);
        go_in(&mut r, 2);
        end(&mut r);
        wait(&mut r, 12.);
        assert_eq!(r.snapshot()["properties"][FILM_CAST], json!([1]));
        r.role_set(2, RoleSwitch::Primary, false).unwrap();
        assert_eq!(r.snapshot()["properties"][FILM_CAST], json!([1, 2]));
        r.role_set(2, RoleSwitch::Primary, true).unwrap();
        assert_eq!(r.snapshot()["properties"][FILM_CAST], json!([1]));
        assert_eq!(r.film_inside(), [1, 2]);
        wait(&mut r, 23.);
        assert!(r.film_inside().is_empty() && r.film.over != 0);
    }

    #[test]
    fn reusing_a_cast_members_number_does_not_put_a_stranger_in_the_credits() {
        let mut r = open(2);
        go_in(&mut r, 1);
        go_in(&mut r, 2);
        end(&mut r);
        assert_eq!(r.film.cast, [1, 2]);
        r.leave(1).unwrap();
        r.join_fixture(1, "new arrival".into()).unwrap();
        beam(&mut r, 1);
        assert!(ask(&mut r, 1).is_err());
        assert_eq!(r.snapshot()["properties"][FILM_CAST], json!([2]));
        assert_eq!(r.film_inside(), [2]);
        wait(&mut r, 35.);
        assert!(r.film_inside().is_empty() && r.film.over != 0);
    }

    #[test]
    fn the_first_repairer_without_a_suit_gets_the_coat_at_the_credits() {
        let mut r = open(4);
        for a in [3, 1, 2] {
            go_in(&mut r, a);
            walk(&mut r, a);
        }
        // The first in has one already.
        r.activities.finery[1] = Some(crate::activities::Finery { who: r.finery_person(3).unwrap(), at: 1, taken: true, on: false });
        r.finery_known();
        // All three helped. Keep the first guest in the race so that their
        // existing suit, and not missing credit for a repair, passes them by.
        for (k, actor) in [3, 1, 2, 3].into_iter().enumerate() {
            mend(&mut r, actor, k);
            assert_eq!(r.finery_quests.film[k], r.finery_person(actor));
            // Leave each repairer on open pavement, clear of the other bodies.
            stand(&mut r, actor, 2. * actor as f32 - 4., -3.);
        }
        until(&mut r, 34.);
        assert_eq!(owner(&r), None, "not before the end");
        until(&mut r, 36.2);
        assert_ne!(r.film.finale, 0);
        wait(&mut r, 9.);
        assert_eq!(owner(&r), None, "the names have not come yet");
        wait(&mut r, 3.);
        for a in 1..=3 {
            assert!(r.finery_quest_ready(a, 4), "repairer {a} at credits");
            let guest = &r.finery_here[&a];
            assert!(guest.walked >= FINERY_WALK && guest.stood >= FINERY_STOOD,
                "guest {a} walked {}, stood {} ticks", guest.walked, guest.stood);
        }
        assert_eq!(owner(&r), Some(1), "of those who have none, the one who came in first");
        assert_eq!(r.snapshot()["properties"][FINERIES_KEY], json!([2, 0, 0, 1, 0]));
        r.fineries_ask(1, 2).unwrap();
        wait(&mut r, 24.);
        let p = &r.players[&1];
        assert!(!p.in_doorway() && p.finery_on == 5, "it goes out with them");
        let row = |r: &Room| r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == 1).unwrap().clone();
        assert_eq!((row(&r)["passive"].as_i64(), row(&r)["reel"].as_i64()), (Some(0), Some(1)));
        assert_eq!(r.action(2, Action::Costume { preset: 53 }).unwrap_err(), "invalid_costume");
        assert!(!r.players[&1].winged());
        r.quest.party.open("hide", 300, r.tick).unwrap();
        r.quest.party.start(vec![1, 2, 3, 4], r.tick, 7).unwrap();
        wait(&mut r, 0.2);
        assert!(row(&r).get("reel").is_none(), "nothing of it in a game");
        let kept = serde_json::to_string(&r.activities.estate()).unwrap();
        let mut later = room(1);
        later.activities.set_estate(serde_json::from_str(&kept).unwrap());
        wait(&mut later, 1.2);
        assert_eq!(owner(&later), Some(1));
    }

    #[test]
    fn the_prison_takes_a_guest_out_of_it_and_lets_none_in() {
        let mut r = open(4);
        r.players.get_mut(&4).unwrap().role.kind = StageRole::Host;
        for a in 1..=3 {
            go_in(&mut r, a);
            walk(&mut r, a);
        }
        mend(&mut r, 2, 1);
        r.jail(4, 1, 60, 1).unwrap();
        wait(&mut r, 0.5);
        assert!(r.is_jailed(1) && r.players[&1].mine && !r.players[&1].in_doorway());
        assert!(r.film_inside() == [2, 3] && r.film_right(1), "it goes on for the others");
        // Nothing draws a prisoner in, whatever their client asks.
        assert!(ask(&mut r, 1).is_err() && r.film_enter(1).is_err());
        // At the end the first of those who are there has the coat, not the one who was led away.
        end(&mut r);
        r.jail(4, 3, 60, 2).unwrap();
        wait(&mut r, 12.);
        assert_eq!(owner(&r), Some(2));
        wait(&mut r, 24.);
        assert!(r.film_inside().is_empty() && r.film.over != 0 && r.players[&3].mine && r.players[&1].mine);
        // Its owner in the mine: nothing of what it does.
        r.players.get_mut(&2).unwrap().finery_knows = 3;
        r.fineries_ask(2, 43).unwrap();
        wait(&mut r, 0.2);
        assert_eq!(r.passive(2), PASSIVE_FILM);
        r.jail(4, 2, 60, 3).unwrap();
        wait(&mut r, 0.2);
        assert_eq!(r.passive(2), 0);
        r.jail_free(4, 2).unwrap();
        wait(&mut r, 0.2);
        assert!(!r.players[&2].mine && r.passive(2) == PASSIVE_FILM);
    }

    #[test]
    fn a_restart_in_the_middle_keeps_the_way_and_begins_the_film_anew() {
        let mut r = open(2);
        go_in(&mut r, 1);
        mend(&mut r, 1, 0);
        mend(&mut r, 1, 1);
        // As the world writes and reads it (estate_save_tests.rs has the file itself).
        let kept: crate::activities::EstateSave = serde_json::from_value(serde_json::to_value(r.activities.estate()).unwrap()).unwrap();
        let mut later = room(0);
        later.activities.set_estate(kept);
        later.join_fixture(1, "guest-1".into()).unwrap();
        wait(&mut later, 0.5);
        assert!(!later.players[&1].in_doorway() && later.film_inside().is_empty(), "back as everybody comes back");
        assert!(later.activities.film == 15 && later.film.open == 0 && later.film.right == [0; 4]);
        wait(&mut later, 12.5);
        assert!(later.film.open != 0, "the way is there again by itself");
        go_in(&mut later, 1);
        assert!(later.film.began != 0 && later.film_now().0 == 1);
        // And in the middle of the names: nobody has the coat of it twice, nothing is left half done.
        end(&mut r);
        wait(&mut r, 5.);
        let kept: crate::activities::EstateSave = serde_json::from_value(serde_json::to_value(r.activities.estate()).unwrap()).unwrap();
        let mut last = room(1);
        last.activities.set_estate(kept);
        wait(&mut last, 13.);
        assert!(last.film.open != 0 && last.film.finale == 0 && last.film.over == 0 && last.activities.finery[4].is_none());
    }

    #[test]
    fn a_walking_spectator_and_a_carried_repairer_both_leave_the_coat_unclaimed() {
        let mut r = open(2);
        go_in(&mut r, 1);
        walk(&mut r, 1);
        go_in(&mut r, 2);
        // The second guest is set down at each repair; none of those jumps
        // should count towards the distance they must walk themselves.
        for k in 0..4 {
            mend(&mut r, 2, k);
        }
        until(&mut r, 36.2);
        wait(&mut r, 20.);
        assert!(r.film_ended());
        assert_eq!(r.film.cast, [1, 2]);
        assert!(r.finery_here[&1].walked >= FINERY_WALK && !r.finery_quest_ready(1, 4));
        assert!(r.finery_here[&2].walked < FINERY_WALK && r.finery_quest_ready(2, 4));
        assert_eq!(owner(&r), None);
        assert!(r.activities.finery[4].is_none());
    }

    #[test]
    fn sixty_go_in_and_all_come_out_somewhere() {
        let mut r = open(60);
        for a in 1..=60 {
            beam(&mut r, a);
            ask(&mut r, a).unwrap();
        }
        wait(&mut r, 2.);
        assert_eq!(r.film_inside().len(), 60);
        r.film.right = [1; 4];
        until(&mut r, 36.2);
        wait(&mut r, 36.);
        assert!(r.film_inside().is_empty());
        for p in r.players.values() {
            let q = r.physics.bodies[p.body].translation() - r.map.point([0.; 3]);
            assert!(q.x.abs() < 7.5 && q.z.abs() < 7.6 && q.y > 0.5 && q.y < 3., "{q:?}");
        }
    }

    #[test]
    fn the_film_and_the_town_behind_the_glass_are_told_apart_and_nobody_is_thrown_out() {
        let mut r = room(60);
        for a in 1..=59 {
            put(&mut r, a, FILM_AT, Vector::new(-14. + 0.47 * a as f32, 1., -3. + (a % 3) as f32));
        }
        put(&mut r, 60, GLASS_AT, Vector::new(0., -4., 12.4));
        for _ in 0..crate::ticks(3.) {
            r.step();
        }
        for a in 1..=60 {
            let p = &r.players[&a];
            let at = r.physics.bodies[p.body].translation();
            assert_eq!((p.in_film(r.library_door, at), p.behind_glass(r.library_door, at)), (a < 60, a == 60), "{a} {at:?}");
            if a < 60 {
                assert!((at.y - r.map.point(FILM_AT).y - p.half()).abs() < 0.1, "stands on the floor: {at:?}");
            }
        }
    }
}
