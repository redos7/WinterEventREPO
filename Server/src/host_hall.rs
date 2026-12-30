// (2.30) The host's two hall switches (owner, 17 Dec): «делать тише всех, кто в главном зале» and «режим, когда никто
// кроме ведущего и диджея не может зайти на сцену». Neither is checkpointed: a world restart opens the stage and brings
// the hall back to full voice; an evening reset keeps both (the evening's settings outlive a reset, 2.25).
//
// Hall hush: the world decides who is in the main hall and puts `hushed: <percent>` on their row; every client scales
// those voices by it (Mod/HostHall.cs, at the same place as the host's per-player gain). The host and the DJ are never
// hushed, nor is anybody standing on the stage, in a quest room, outdoors or riding.
//
// Stage lock: while on, only STAGE_ALLOWED may be on the stage. The world keeps everybody else's body out of the
// stage's footprint (plus a body's margin) at the end of every step, whatever moved it (legs, a jump, a fall, a throw,
// a ride, flight); the client predicts the same fence (Mod/HostHall.cs Fence, called from NativeMotionPrediction), so
// a guest pushing against it is not pulled back. Somebody standing on the stage when it locks (or who loses the role
// there) is set down at the nearest free place in front of it.
//
// (2.34.29) Stage passes (owner, 21 Dec: «let hosts specify who may be on the stage while it is closed»): the host gives
// a guest a pass (`{"do":"stage_pass","actor":N,"on":true}` inside the `quest` action, which the installed adapter
// relays) and while the stage is locked that guest may walk on as the host and the DJ do. Kept by name, the only
// identity the adapter gives the world (as the kick block and the coins), so a dropped connection keeps it; a reset of
// the evening, a kick or a world restart forgets it (not checkpointed, like the lock itself). Taking a pass back from
// somebody standing on a locked stage sets them down in front of it, as for a host who loses the role there. The
// karaoke singer the host calls up keeps the singer's own temporary pass (karaoke_on_stage), as in 2.31. The snapshot
// lists the passes (`host_hall.stage_passes`: name and actor of whoever is in under it) for the desk and the guest.

/// Who may be on a locked stage. One line to change (the operator, for instance, is kept out: owner, literally).
pub(crate) const STAGE_ALLOWED: [StageRole; 2] = [StageRole::Host, StageRole::Dj];
/// The stage's footprint in map coordinates (x, z): the outer edge of its lowest step (the «06 | Cabaret stage» mesh,
/// y 0.01), from the end glass down the audience's left side, along the curved front and up the right side. Convex;
/// the side along the end glass (z 7.33) is open: nobody is ever pushed into the glass.
pub(crate) const STAGE_OUTLINE: [[f32; 2]; 21] = [
    [-3.92, 7.33], [-3.92, 4.02], [-3.86, 3.838], [-3.68, 3.661], [-3.39, 3.495], [-3.0, 3.345], [-2.52, 3.216],
    [-1.96, 3.111], [-1.34, 3.033], [-0.68, 2.986], [0.0, 2.97], [0.68, 2.986], [1.34, 3.033], [1.96, 3.111],
    [2.52, 3.216], [3.0, 3.345], [3.39, 3.495], [3.68, 3.661], [3.86, 3.838], [3.92, 4.02], [3.92, 7.33],
];
/// How far a kept-out body's centre stays from the outline: its radius (0.2) and a little air.
pub(crate) const STAGE_MARGIN: f32 = 0.3;
/// The end glass: the stage ends there.
const STAGE_BACK: f32 = 7.33;
/// The main hall (the conservatory, 15 x 15 m round the map's origin), and how high a body's centre may be in it.
const HALL_HALF: f32 = 7.5;
const HALL_TOP: f32 = 8.0;

/// The most passes kept at once (a full house is 60; the desk shows a handful).
pub(crate) const STAGE_PASSES_MAX: usize = 24;

#[derive(Clone, Debug)]
pub(crate) struct HostHall {
    /// How loud the hall's voices are heard, percent (100: as they are).
    pub hush: u8,
    pub locked: bool,
    /// Who else may be on a locked stage, by name, in the order given.
    pub passes: Vec<String>,
}
impl Default for HostHall {
    fn default() -> Self {
        Self { hush: 100, locked: false, passes: Vec::new() }
    }
}

/// The outline's edges (skipping the doubled middle point) with their outward normals.
fn stage_edges() -> impl Iterator<Item = ([f32; 2], [f32; 2], [f32; 2])> {
    STAGE_OUTLINE.windows(2).filter_map(|w| {
        let (a, b) = (w[0], w[1]);
        let (dx, dz) = (b[0] - a[0], b[1] - a[1]);
        let len = (dx * dx + dz * dz).sqrt();
        (len > 1e-4).then(|| (a, b, [dz / len, -dx / len]))
    })
}
/// On the stage's footprint (map x, z): within the outline, short of the end glass.
pub(crate) fn on_stage(at: [f32; 2]) -> bool {
    at[1] < STAGE_BACK && stage_edges().all(|(a, _, n)| (at[0] - a[0]) * n[0] + (at[1] - a[1]) * n[1] <= 0.)
}
/// The fence: where a kept-out body at `at` (map x, z) moving at `v` is put instead, or None when it is clear of the
/// stage. Inside, it goes out the nearest edge but the glass; within the margin, out to the margin; the part of the
/// velocity that went towards the stage is taken away. Mod/HostHall.cs Fence is the same, line for line.
pub(crate) fn stage_fence(at: [f32; 2], v: [f32; 2]) -> Option<([f32; 2], [f32; 2])> {
    let mut p = at;
    let mut normal: Option<[f32; 2]> = None;
    if on_stage(p) {
        let (a, _, n) = stage_edges()
            .max_by(|x, y| {
                let sx = (p[0] - x.0[0]) * x.2[0] + (p[1] - x.0[1]) * x.2[1];
                let sy = (p[0] - y.0[0]) * y.2[0] + (p[1] - y.0[1]) * y.2[1];
                sx.total_cmp(&sy)
            })
            .unwrap();
        let s = (p[0] - a[0]) * n[0] + (p[1] - a[1]) * n[1];
        p = [p[0] + n[0] * (STAGE_MARGIN - s), p[1] + n[1] * (STAGE_MARGIN - s)];
        normal = Some(n);
    }
    // The nearest point of the outline (the glass side excluded).
    let mut best = (f32::MAX, [0f32; 2]);
    for (a, b, _) in stage_edges() {
        let (dx, dz) = (b[0] - a[0], b[1] - a[1]);
        let t = (((p[0] - a[0]) * dx + (p[1] - a[1]) * dz) / (dx * dx + dz * dz)).clamp(0., 1.);
        let c = [a[0] + dx * t, a[1] + dz * t];
        let d = ((p[0] - c[0]).powi(2) + (p[1] - c[1]).powi(2)).sqrt();
        if d < best.0 {
            best = (d, c);
        }
    }
    let (d, c) = best;
    if d < STAGE_MARGIN - 1e-4 && d > 1e-6 {
        let n = [(p[0] - c[0]) / d, (p[1] - c[1]) / d];
        p = [c[0] + n[0] * STAGE_MARGIN, c[1] + n[1] * STAGE_MARGIN];
        normal = Some(n);
    }
    let n = normal?;
    let inward = v[0] * n[0] + v[1] * n[1];
    let v = if inward < 0. { [v[0] - n[0] * inward, v[1] - n[1] * inward] } else { v };
    Some((p, v))
}

impl Room {
    /// The body's centre in map coordinates, if it is in the main hall's room (not in the wing).
    fn hall_local(&self, p: &Player) -> Option<Vector> {
        if p.wing.is_some() {
            return None;
        }
        let at = self.physics.bodies[p.body].translation() - Vector::from_array(self.map.origin);
        (at.x.abs() < HALL_HALF && at.z.abs() < HALL_HALF && (-1.0..HALL_TOP).contains(&at.y)).then_some(at)
    }
    /// How loud this player is heard while the host has the hall turned down, or None when it does not cover them:
    /// in the hall's room, on foot (or seated), not on the stage, not the host or the DJ.
    pub(crate) fn hushed(&self, actor: i32) -> Option<u8> {
        let hush = self.effective_hush();
        if hush >= 100 {
            return None;
        }
        let p = self.players.get(&actor)?;
        if matches!(p.role.kind, StageRole::Host | StageRole::Dj) || self.activities.riding(&actor) {
            return None;
        }
        let at = self.hall_local(p)?;
        (!on_stage([at.x, at.z])).then_some(hush)
    }
    fn kept_off_stage(&self, p: &Player) -> bool {
        self.host_hall.locked && !STAGE_ALLOWED.contains(&p.role.kind) && !self.stage_passed(&p.name)
    }
    /// This name has the host's pass to a locked stage.
    pub(crate) fn stage_passed(&self, name: &str) -> bool {
        self.host_hall.passes.iter().any(|n| n == name)
    }
    /// The host gives a pass (or takes it back): `actor` somebody in the room, or `name` a pass of somebody who has
    /// left (to take it back). Taken back on a locked stage, they are set down in front of it at once.
    pub(crate) fn stage_pass(&mut self, actor: i32, who: Option<i32>, name: Option<String>, on: bool) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        let name = match (who, name) {
            (Some(who), _) => {
                let p = self.players.get(&who).ok_or("not_joined")?;
                if on && STAGE_ALLOWED.contains(&p.role.kind) {
                    return Err("already_allowed".into());
                }
                p.name.clone()
            }
            (None, Some(name)) if !on => name,
            _ => return Err("invalid_target".into()),
        };
        let had = self.stage_passed(&name);
        if on && !had {
            if self.host_hall.passes.len() >= STAGE_PASSES_MAX {
                return Err("too_many_passes".into());
            }
            self.host_hall.passes.push(name);
            self.revision += 1;
        } else if !on && had {
            self.host_hall.passes.retain(|n| *n != name);
            self.revision += 1;
            self.stage_fence_step();
        }
        Ok(())
    }
    /// A name's pass goes (a kick).
    pub(crate) fn stage_pass_drop(&mut self, name: &str) {
        if self.stage_passed(name) {
            self.host_hall.passes.retain(|n| n != name);
            self.revision += 1;
        }
    }
    /// The host turns the hall's voices down (or back up): percent, 100 as they are.
    pub(crate) fn hall_hush(&mut self, actor: i32, level: u8) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        if level > 100 {
            return Err("invalid_hush".into());
        }
        if self.host_hall.hush != level {
            self.host_hall.hush = level;
            self.revision += 1;
        }
        Ok(())
    }
    /// The host locks the stage (or opens it). Whoever may not be on it is set down in front of it at once.
    pub(crate) fn stage_lock(&mut self, actor: i32, on: bool) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        if self.host_hall.locked != on {
            self.host_hall.locked = on;
            self.revision += 1;
            self.stage_fence_step();
        }
        Ok(())
    }
    /// Every step, after the bodies have moved: nobody but STAGE_ALLOWED on a locked stage.
    pub(crate) fn stage_fence_step(&mut self) {
        if !self.host_hall.locked {
            return;
        }
        let origin = Vector::from_array(self.map.origin);
        let (mut evict, mut fenced) = (Vec::new(), Vec::new());
        for (actor, p) in &self.players {
            if !self.kept_off_stage(p) || self.karaoke_on_stage(*actor) || p.seat.is_some() || self.activities.riding(actor) {
                continue;
            }
            let Some(at) = self.hall_local(p) else { continue };
            if on_stage([at.x, at.z]) && !p.role.flying {
                evict.push(*actor);
                continue;
            }
            let v = self.physics.bodies[p.body].linvel();
            if let Some((to, w)) = stage_fence([at.x, at.z], [v.x, v.z]) {
                fenced.push((p.body, Vector::new(to[0], at.y, to[1]) + origin, Vector::new(w[0], v.y, w[1])));
            }
        }
        for (body, to, v) in fenced {
            let rb = &mut self.physics.bodies[body];
            rb.set_translation(to, true);
            rb.set_linvel(v, true);
        }
        for actor in evict {
            let from = self.physics.bodies[self.players[&actor].body].translation();
            let to = self.stage_spot(actor, from);
            self.warp(actor, to, None);
        }
    }
    /// The nearest free place on the hall's floor in front of the stage: clear of everybody (role_clear), of the
    /// stage's margin, of tables and chairs, with the floor under it. Row after row back through the hall for a full
    /// house; an arrival point if the hall is solid with people.
    pub(crate) fn stage_spot(&self, actor: i32, from: Vector) -> Vector {
        let origin = Vector::from_array(self.map.origin);
        let local = from - origin;
        let mut spots: Vec<[f32; 2]> = Vec::new();
        for row in 0..13 {
            for col in 0..18 {
                spots.push([-6.6 + col as f32 * 0.776, 2.55 - row as f32 * 0.75]);
            }
        }
        // A guest set down in the beam would walk straight back into the film without moving.
        let p = &self.players[&actor];
        let floor_beam = self.host_hall.locked && (self.film.open != 0 || p.in_film(self.library_door, self.physics.bodies[p.body].translation()));
        spots.retain(|s| stage_fence(*s, [0., 0.]).is_none()
            && (!floor_beam || (s[0] - FILM_FLOOR[0]).hypot(s[1] - FILM_FLOOR[2]) > FILM_BEAM));
        spots.sort_by(|a, b| {
            let da = (a[0] - local.x).powi(2) + (a[1] - local.z).powi(2);
            let db = (b[0] - local.x).powi(2) + (b[1] - local.z).powi(2);
            da.total_cmp(&db)
        });
        let shape = crate::world::standing();
        for s in spots {
            let base = origin + Vector::new(s[0], 2.0, s[1]);
            let Some((_, distance)) = self.physics.cast_ray(&Ray::new(base, Vector::NEG_Y), 3., true, QueryFilter::default().exclude_collider(p.collider)) else {
                continue;
            };
            // The hall's floor, not a table, a chair or somebody's head.
            if distance < 1.75 {
                continue;
            }
            let target = base - Vector::Y * distance + Vector::Y * 0.90;
            if !self.role_clear(actor, target) {
                continue;
            }
            if self.physics.intersect_shape(Pose::from_translation(target), &shape, QueryFilter::default().exclude_collider(p.collider)).next().is_none() {
                return target;
            }
        }
        self.hall_point(actor)
    }
    /// For clients: the two switches (their presence says this world has them) and the stage's allowed roles.
    fn host_hall_snapshot(&self) -> Value {
        let passes: Vec<Value> = self
            .host_hall
            .passes
            .iter()
            .map(|n| {
                let actor = self.players.iter().find(|(_, p)| p.name == *n).map(|(a, _)| *a);
                json!({"name": n, "actor": actor})
            })
            .collect();
        json!({"hush": self.effective_hush(), "host_hush": self.host_hall.hush, "stage_locked": self.host_hall.locked, "stage_roles": STAGE_ALLOWED, "stage_passes": passes})
    }
}
