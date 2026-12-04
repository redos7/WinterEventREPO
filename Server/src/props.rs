// Server-simulated physics props. The clients' own physics engine is never an
// authority here: there is no player host, PhysX and Rapier do not agree, and
// a puzzle such as "the crate rests on the plate" must be decided by the
// server. Clients render these bodies and may predict only their own hold.
//
// The hold model follows the stock grabber (spring 0.9, damping 0.5, force
// constant 4, force limit 4, reach 4 m, hold distance 1-2.5 m): acceleration is
// bounded by 32/mass, so one player cannot lift anything much heavier than
// about 3 kg, several holders add up, and a player cannot raise the prop they
// are standing on.

pub const MAX_PROPS: usize = 160;
const PROP_MAX_HOLDERS: usize = 4;
const GRAB_RANGE: f32 = 4.;
const GRAB_RELEASE_DISTANCE: f32 = 10.;
const HOLD_MIN: f32 = 1.;
const HOLD_MAX: f32 = 2.5;
/// Ticks without input after which a hold is let go.
const HOLD_SILENCE: u64 = TICK_HZ as u64;
/// Below this mass (kg) a prop is held by its centre, not by the point the crosshair met.
const LIGHT_PROP: f32 = 1.;
const GRAB_SPRING: f32 = 0.9;
const GRAB_DAMPING: f32 = 0.5;
const GRAB_FORCE_CONSTANT: f32 = 4.;
const GRAB_FORCE_MAX: f32 = 4.;
const PROP_MAX_SPEED: f32 = 40.;
const PROP_MAX_SPIN: f32 = 30.;
// A non-pushable prop outranks player capsules in the solver: walking into it
// stops the player instead of shoving it at walking speed.
const PROP_DOMINANCE: i8 = 10;

#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "type", rename_all = "snake_case", deny_unknown_fields)]
pub enum PropShape {
    Box { size: [f32; 3] },
    Sphere { radius: f32 },
    Capsule { half_height: f32, radius: f32 },
    Cylinder { half_height: f32, radius: f32 },
}
impl PropShape {
    fn dimensions(&self) -> Vec<f32> {
        match self {
            PropShape::Box { size } => size.to_vec(),
            PropShape::Sphere { radius } => vec![*radius * 2.],
            PropShape::Capsule { half_height, radius }
            | PropShape::Cylinder { half_height, radius } => vec![*half_height * 2., *radius * 2.],
        }
    }
    fn rolls(&self) -> bool {
        !matches!(self, PropShape::Box { .. })
    }
    fn half_extent(&self) -> Vector {
        match *self {
            PropShape::Box { size } => Vector::from_array(size) / 2.,
            PropShape::Sphere { radius } => Vector::splat(radius),
            PropShape::Capsule { half_height, radius } => Vector::new(radius, half_height + radius, radius),
            PropShape::Cylinder { half_height, radius } => Vector::new(radius, half_height, radius),
        }
    }
    fn collider(&self) -> ColliderBuilder {
        match *self {
            PropShape::Box { size } => ColliderBuilder::cuboid(size[0] / 2., size[1] / 2., size[2] / 2.),
            PropShape::Sphere { radius } => ColliderBuilder::ball(radius),
            PropShape::Capsule { half_height, radius } => ColliderBuilder::capsule_y(half_height, radius),
            PropShape::Cylinder { half_height, radius } => ColliderBuilder::cylinder(half_height, radius),
        }
    }
}
fn prop_identity() -> [f32; 4] {
    [0., 0., 0., 1.]
}
fn prop_true() -> bool {
    true
}
fn prop_friction() -> f32 {
    0.6
}
fn prop_restitution() -> f32 {
    0.1
}
/// One authored prop. `kind` names the client model; the index in `Map::props`
/// is the prop's identity on the wire.
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct PropDef {
    pub kind: String,
    pub shape: PropShape,
    pub mass: f32,
    pub position: [f32; 3],
    #[serde(default = "prop_identity")]
    pub rotation: [f32; 4],
    #[serde(default = "prop_true")]
    pub pushable: bool,
    #[serde(default = "prop_friction")]
    pub friction: f32,
    #[serde(default = "prop_restitution")]
    pub restitution: f32,
}
impl PropDef {
    fn valid(&self) -> bool {
        let norm = self.rotation.iter().map(|x| x * x).sum::<f32>();
        !self.kind.is_empty()
            && self.kind.len() <= 48
            && !self.kind.chars().any(char::is_control)
            && self.position.iter().chain(self.rotation.iter()).all(|x| x.is_finite())
            && (0.98..=1.02).contains(&norm)
            // Lighter bodies make the 30 Hz hold spring too stiff to integrate.
            && (0.25..=500.).contains(&self.mass)
            // A fixed prop outranks players in the solver. It must be too heavy
            // to drag by hand (four holders give 128 N against 0.6*m*g of
            // friction), or it would be a bulldozer.
            && (self.pushable || self.mass >= 50.)
            && self.shape.dimensions().iter().all(|d| (0.05..=4.).contains(d))
            && (0. ..=2.).contains(&self.friction)
            && (0. ..=1.).contains(&self.restitution)
    }
    fn pose(&self, map: &Map) -> Pose {
        Pose::from_parts(
            map.point(self.position),
            Rotation::from_xyzw(self.rotation[0], self.rotation[1], self.rotation[2], self.rotation[3])
                .normalize(),
        )
    }
}
struct Prop {
    body: RigidBodyHandle,
    collider: ColliderHandle,
    home: Pose,
    /// For how many ticks nobody has touched it (held it, or set it moving): tidy.rs.
    still: u32,
}
struct Grab {
    prop: usize,
    // Grab point in the prop's own frame, so it follows the body as it turns.
    local_point: Vector,
    distance: f32,
    // Prop orientation is held relative to the holder's heading at grab time.
    yaw: f32,
    rotation: Rotation,
    force: Vector,
    // Where it was last pulled to, from the holder's eye. The stock grabber stops saying where it pulls the
    // moment it lets go, a frame before the release itself arrives: the throw of a release is measured from
    // this, not from a point along the aim at the distance the thing was first taken at (which kicked a
    // thing held nearer or farther than that off the place it was being set down on).
    pulled: Option<Vector>,
}
fn clamp_length(v: Vector, max: f32) -> Vector {
    let length = v.length();
    if length > max && length > 0. { v * (max / length) } else { v }
}
/// Unity camera forward for a yaw/pitch in degrees (positive pitch looks down).
fn aim(yaw: f32, pitch: f32) -> Vector {
    Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians()) * Vector::Z
}
fn round(value: f32, scale: f64) -> f64 {
    (value as f64 * scale).round() / scale
}
/// RED_PROP_TRACE=1: every moving prop's pose each tick, stamped with the wall clock, for measuring how far
/// behind the server a client draws it (the probe stamps what it draws with the same clock).
fn prop_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_PROP_TRACE").is_some())
}
impl Room {
    fn props_insert(physics: &mut PhysicsWorld, map: &Map) -> Vec<Prop> {
        map.props
            .iter()
            .map(|def| {
                let home = def.pose(map);
                let (body, collider) = physics.insert(
                    RigidBodyBuilder::dynamic()
                        .pose(home)
                        .ccd_enabled(true)
                        // Round bodies have no rolling resistance in the solver: without
                        // extra damping a nudged ball crosses the hall and never sleeps.
                        .linear_damping(if def.shape.rolls() { 0.2 } else { 0.05 })
                        .angular_damping(if def.shape.rolls() { 1.5 } else { 0.05 })
                        .dominance_group(if def.pushable { 0 } else { PROP_DOMINANCE }),
                    def.shape
                        .collider()
                        .mass(def.mass)
                        .friction(def.friction)
                        .restitution(def.restitution),
                );
                Prop { body, collider, home, still: 0 }
            })
            .collect()
    }
    fn eye(&self, p: &Player) -> Vector {
        self.physics.bodies[p.body].translation() + Vector::Y * if p.crouched { 0.35 } else { 0.65 }
    }
    fn prop_holders(&self, prop: usize) -> impl Iterator<Item = i32> + '_ {
        self.players
            .iter()
            .filter(move |(_, p)| p.grab.as_ref().is_some_and(|g| g.prop == prop))
            .map(|(actor, _)| *actor)
    }
    fn prop_grab(&mut self, actor: i32, prop: usize, point: Option<[f32; 3]>) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let target = self.props.get(prop).ok_or("invalid_prop")?;
        if p.seat.is_some() || self.activities.berths.contains(&actor) {
            return Err("already_seated".into());
        }
        if p.grab.is_some() {
            return Err("already_holding".into());
        }
        if self.prop_holders(prop).count() >= PROP_MAX_HOLDERS {
            return Err("prop_busy".into());
        }
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= 9) else {
            return Err("no_aim".into());
        };
        // Reach and line of sight are measured by the server from the player's
        // eye. A client may say where its crosshair met the prop (the stock
        // grabber holds a prop by that point); the claim is only a hint: it is
        // pulled inside the prop's own extent before the server aims at it.
        let eye = self.eye(p);
        let body = &self.physics.bodies[target.body];
        if point.is_some_and(|p| !p.iter().all(|x| x.is_finite())) {
            return Err("invalid_point".into());
        }
        // (A lump of snow is as big as it has grown, not as it is described: snow.rs.)
        let extent = self.snow_extent(prop).unwrap_or_else(|| self.map.props[prop].shape.half_extent());
        let aimed = point.map_or(body.center_of_mass(), |p| {
            let local = body.rotation().inverse() * (Vector::from_array(p) - body.translation());
            body.translation() + *body.rotation() * local.clamp(-extent, extent)
        });
        let toward = aimed - eye;
        let direction = toward.try_normalize().unwrap_or(Vector::Z);
        // As with the stock grabber, other players' bodies do not block the
        // line; walls, furniture and other props do.
        let bodies: Vec<ColliderHandle> = self.players.values().map(|other| other.collider).collect();
        let not_a_player = |handle: ColliderHandle, _: &Collider| !bodies.contains(&handle);
        let hit = self.physics.cast_ray(
            &Ray::new(eye, direction),
            toward.length() + 0.05,
            true,
            QueryFilter::default().predicate(&not_a_player),
        );
        let Some((collider, distance)) = hit else {
            return Err("out_of_reach".into());
        };
        if collider != target.collider {
            return Err("prop_obstructed".into());
        }
        if distance > GRAB_RANGE {
            return Err("out_of_reach".into());
        }
        let point = eye + direction * distance;
        let is_snow = self.snow_extent(prop).is_some();
        let grab = Grab {
            prop,
            // A light thing is held by its middle. Pulled by a point on its rim, a body of a few hundred
            // grams with next to no inertia swings under that point like a pendulum and ends upside
            // down: a cup would pour itself out on being picked up. Heavier props keep the point (a
            // plank lifted by its end lifts that end).
            // (So is a lump of snow, whatever it weighs: a ball held by its skin rolls under the hand, and one
            // could not set it on another.)
            local_point: if body.mass() < LIGHT_PROP || is_snow { Vector::ZERO } else { body.rotation().inverse() * (point - body.translation()) },
            distance: distance.clamp(HOLD_MIN, HOLD_MAX),
            yaw: input.yaw,
            rotation: *body.rotation(),
            force: Vector::ZERO,
            pulled: None,
        };
        self.players.get_mut(&actor).unwrap().grab = Some(grab);
        // (A lump taken off a snowman comes off it.)
        self.snow_grabbed(prop);
        Ok(())
    }
    /// Stock release: the remaining pull becomes a small throw.
    fn prop_release(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let grab = p.grab.as_ref().ok_or("not_holding")?;
        let prop = &self.props[grab.prop];
        let eye = self.eye(p);
        let throw = p.input.as_ref().map(|input| {
            let body = &self.physics.bodies[prop.body];
            let point = body.translation() + *body.rotation() * grab.local_point;
            let puller = match (input.pull, grab.pulled) {
                (Some(p), _) => eye + clamp_length(Vector::from_array(p) - eye, HOLD_MAX + 1.),
                (None, Some(last)) => eye + last,
                (None, None) => eye + aim(input.yaw, input.pitch) * grab.distance,
            };
            clamp_length(puller - point, GRAB_FORCE_MAX) * (body.mass() * 1.5).max(1.) * 0.5
        });
        let body = prop.body;
        self.players.get_mut(&actor).unwrap().grab = None;
        if let Some(impulse) = throw {
            self.physics.bodies[body].apply_impulse(impulse, true);
        }
        Ok(())
    }
    fn prop_distance(&mut self, actor: i32, distance: f32) -> Result<()> {
        if !distance.is_finite() {
            return Err("invalid_distance".into());
        }
        let grab = self.players.get_mut(&actor).ok_or("not_joined")?.grab.as_mut().ok_or("not_holding")?;
        grab.distance = distance.clamp(HOLD_MIN, HOLD_MAX);
        Ok(())
    }
    /// Pull every held prop toward its holders. Runs before the physics step.
    fn props_hold(&mut self) {
        if self.props.is_empty() {
            return;
        }
        let dt = 1. / TICK_HZ as f32;
        let mut dropped = false;
        let mut counts = [0u8; MAX_PROPS];
        for p in self.players.values() {
            if let Some(g) = &p.grab {
                counts[g.prop] += 1;
            }
        }
        let mut held = [false; MAX_PROPS];
        let mut turn: Vec<(usize, Rotation)> = Vec::new();
        for (actor, p) in self.players.iter_mut() {
            let Some(grab) = p.grab.as_mut() else { continue };
            let prop = &self.props[grab.prop];
            // A client that has gone silent cannot keep a hold, but a hitch is not silence: a frame
            // that takes half a second (a loading stutter, a screenshot) used to drop whatever was in
            // the hand, and a cup dropped is a drink spilt. A second without a word lets go.
            let stale = self.tick.saturating_sub(p.input_tick) > HOLD_SILENCE;
            let input = p.input.as_ref();
            let eye = self.physics.bodies[p.body].translation()
                + Vector::Y * if p.crouched { 0.35 } else { 0.65 };
            let body = &self.physics.bodies[prop.body];
            let point = body.translation() + *body.rotation() * grab.local_point;
            if stale
                || input.is_none()
                || p.role.flying
                || p.seat.is_some()
                || self.activities.berths.contains(actor)
                || point.distance(eye) > GRAB_RELEASE_DISTANCE
            {
                p.grab = None;
                dropped = true;
                continue;
            }
            let input = input.unwrap();
            // The stock grabber's own pull point, kept within arm's length of
            // the server's eye; otherwise the point along the aim.
            let puller = match input.pull {
                Some(p) => {
                    let from_eye = clamp_length(Vector::from_array(p) - eye, HOLD_MAX + 1.);
                    grab.pulled = Some(from_eye);
                    eye + from_eye
                }
                // (A hold whose puller has gone quiet for a tick stays where it was.)
                None => eye + grab.pulled.unwrap_or_else(|| aim(input.yaw, input.pitch) * grab.distance),
            };
            let mass = body.mass();
            let offset = puller - point;
            let pull = clamp_length(clamp_length(offset, GRAB_FORCE_MAX) * 10., GRAB_FORCE_MAX);
            let mut acceleration = clamp_length(
                pull * GRAB_SPRING - body.velocity_at_point(point) * GRAB_DAMPING,
                GRAB_FORCE_MAX,
            ) * 2. / mass
                * GRAB_FORCE_CONSTANT;
            let near = (offset.length() * 10.).min(1.);
            acceleration *= near;
            // Discrete-time stability bound, as in the stock grabber.
            let gain = 2. * GRAB_FORCE_CONSTANT * near / mass
                * counts[grab.prop] as f32
                * (GRAB_DAMPING * dt + GRAB_SPRING * 20. * dt * dt);
            acceleration /= gain.max(1.);
            // A corrupt body state must not be fed back into the solver.
            if !acceleration.is_finite() {
                grab.force = Vector::ZERO;
                continue;
            }
            let mut applied = grab.force.lerp(acceleration, 0.8);
            grab.force = acceleration;
            // Nobody lifts the thing they stand on.
            if applied.y > 0. {
                let feet = self.physics.bodies[p.body].translation();
                let under = self.physics.cast_ray(
                    &Ray::new(feet, Vector::NEG_Y),
                    if p.crouched { 0.70 } else { 1.05 },
                    true,
                    QueryFilter::default().exclude_collider(p.collider),
                );
                if under.is_some_and(|(collider, _)| collider == prop.collider) {
                    applied.y = 0.;
                }
            }
            self.physics.bodies[prop.body].apply_impulse_at_point(applied * mass * dt, point, true);
            if !held[grab.prop] {
                held[grab.prop] = true;
                turn.push((
                    grab.prop,
                    match input.turn {
                        Some(q) => Rotation::from_xyzw(q[0], q[1], q[2], q[3]).normalize(),
                        None => Rotation::from_rotation_y((input.yaw - grab.yaw).to_radians()) * grab.rotation,
                    },
                ));
            }
        }
        // Held props lose a little speed and turn toward the first holder's heading.
        for (index, target) in turn {
            let body = &mut self.physics.bodies[self.props[index].body];
            let mass = body.mass();
            body.set_linvel(body.linvel() * 0.967, true);
            let (axis, mut angle) = (target * body.rotation().inverse()).to_axis_angle();
            if angle > std::f32::consts::PI {
                angle -= std::f32::consts::TAU;
            }
            let desired = clamp_length(axis * angle * 8., 10.);
            let spin = body.angvel() * 0.7;
            body.set_angvel(spin + clamp_length(desired - spin, 60. / (1. + mass) * dt), true);
        }
        if dropped {
            self.revision += 1;
        }
    }
    /// Speed limits and recovery of props that left the playable volume.
    fn props_settle(&mut self) {
        let origin = self.map.origin;
        let bounds = self.map.bounds;
        for index in 0..self.props.len() {
            let prop = &self.props[index];
            let body = &mut self.physics.bodies[prop.body];
            if body.is_sleeping() || body.is_fixed() {
                continue;
            }
            let pos = body.translation();
            if prop_trace() {
                let ms = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0., |d| d.as_secs_f64() * 1e3);
                let holders = self.players.values().filter(|p| p.grab.as_ref().is_some_and(|g| g.prop == index)).count();
                eprintln!("PROPTRACE {ms:.1} {} {index} {:.4} {:.4} {:.4} {holders}", self.tick, pos.x, pos.y, pos.z);
            }
            let outside = |b: [f32; 4]| pos.x < origin[0] + b[0] - 2. || pos.x > origin[0] + b[2] + 2. || pos.z < origin[2] + b[1] - 2. || pos.z > origin[2] + b[3] + 2.;
            let lost = !pos.is_finite()
                || !body.rotation().is_finite()
                || pos.y < origin[1] - 15.
                || pos.y > origin[1] + 80.
                || (outside(bounds) && self.map.quest.as_ref().is_none_or(|q| outside(q.bounds)));
            if lost {
                body.set_position(prop.home, true);
                body.set_linvel(Vector::ZERO, true);
                body.set_angvel(Vector::ZERO, true);
                let mut released = false;
                for p in self.players.values_mut() {
                    if p.grab.as_ref().is_some_and(|g| g.prop == index) {
                        p.grab = None;
                        released = true;
                    }
                }
                if released {
                    self.revision += 1;
                }
                continue;
            }
            let linear = body.linvel();
            if !linear.is_finite() || linear.length() > PROP_MAX_SPEED {
                body.set_linvel(if linear.is_finite() { clamp_length(linear, PROP_MAX_SPEED) } else { Vector::ZERO }, true);
            }
            let angular = body.angvel();
            if !angular.is_finite() || angular.length() > PROP_MAX_SPIN {
                body.set_angvel(if angular.is_finite() { clamp_length(angular, PROP_MAX_SPIN) } else { Vector::ZERO }, true);
            }
            // A thing on the ice rubs on next to nothing: a cup or a crate pushed across the pond slides on.
            let icy = self.map.icy(pos.x, pos.y - 0.1, pos.z);
            let want = if icy { ICE_FRICTION } else { self.map.props[index].friction };
            let collider = &mut self.physics.colliders[prop.collider];
            if (collider.friction() - want).abs() > 0.0001 {
                collider.set_friction(want);
                collider.set_friction_combine_rule(if icy { CoefficientCombineRule::Min } else { CoefficientCombineRule::Average });
            }
        }
    }
    /// Admin/host recovery: every prop back to its authored place.
    pub fn props_reset(&mut self) {
        for p in self.players.values_mut() {
            p.grab = None;
        }
        for prop in &self.props {
            let body = &mut self.physics.bodies[prop.body];
            body.set_position(prop.home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
        }
        for d in &mut self.drinks {
            d.sips = 3;
            d.idle = 0;
        }
        self.stall_stock();
        self.snow_reset();
        self.revision += 1;
    }
    /// Static description for clients: what to draw and how heavy it is.
    pub fn prop_defs(&self) -> Value {
        Value::Array(
            self.map
                .props
                .iter()
                .map(|def| {
                    // Rounded: an f32 widened to f64 prints as 0.4000000059604645.
                    let n = |x: f32| round(x, 1e4);
                    let shape = match def.shape {
                        PropShape::Box { size } => json!({"type":"box","size":[n(size[0]), n(size[1]), n(size[2])]}),
                        PropShape::Sphere { radius } => json!({"type":"sphere","radius":n(radius)}),
                        PropShape::Capsule { half_height, radius } => json!({"type":"capsule","half_height":n(half_height),"radius":n(radius)}),
                        PropShape::Cylinder { half_height, radius } => json!({"type":"cylinder","half_height":n(half_height),"radius":n(radius)}),
                    };
                    json!({"kind":def.kind,"shape":shape,"mass":n(def.mass),"pushable":def.pushable})
                })
                .collect(),
        )
    }
    /// `[x,y,z, qx,qy,qz,qw, holder, flags]` per prop, in map order.
    /// flags: bit0 asleep, bits1.. number of holders.
    fn props_snapshot(&self) -> Vec<Value> {
        self.props
            .iter()
            .enumerate()
            .map(|(index, prop)| {
                let body = &self.physics.bodies[prop.body];
                let pos = body.translation();
                let rot = body.rotation();
                let mut holders = self.prop_holders(index);
                let first = holders.next().unwrap_or(0);
                let count = if first == 0 { 0 } else { 1 + holders.count() as u32 };
                json!([
                    round(pos.x, 1e3), round(pos.y, 1e3), round(pos.z, 1e3),
                    round(rot.x, 1e4), round(rot.y, 1e4), round(rot.z, 1e4), round(rot.w, 1e4),
                    first,
                    // (The stall's stock is fixed where it is kept: at rest, as far as anybody is concerned.)
                    (body.is_sleeping() || body.is_fixed()) as u32 | count << 1
                ])
            })
            .collect()
    }
}

#[cfg(test)]
mod props_recovery {
    use super::*;
    fn room() -> Room {
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        map.props = vec![PropDef {
            kind: "crate".into(),
            shape: PropShape::Box { size: [0.4, 0.4, 0.4] },
            mass: 1.,
            position: [0., 0.2, -5.24],
            rotation: prop_identity(),
            pushable: true,
            friction: 0.6,
            restitution: 0.1,
        }];
        map.quest = None;
        let mut r = Room::new("recovery".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        for _ in 0..90 {
            r.step();
        }
        r
    }
    fn held(r: &mut Room) {
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop: 0, point: None }).unwrap();
    }
    #[test]
    fn lost_or_corrupt_prop_returns_home_and_is_let_go() {
        for wreck in 0..4 {
            let mut r = room();
            held(&mut r);
            let home = r.props[0].home;
            let body = &mut r.physics.bodies[r.props[0].body];
            match wreck {
                0 => body.set_translation(home.translation - Vector::Y * 40., true),
                1 => body.set_translation(home.translation + Vector::X * 500., true),
                2 => body.set_linvel(Vector::new(f32::NAN, 0., 0.), true),
                _ => body.set_translation(home.translation + Vector::Y * 200., true),
            }
            let revision = r.revision;
            for seq in 2..=4 {
                r.input(1, Input { seq, ..Default::default() }).unwrap();
                r.step();
            }
            let body = &r.physics.bodies[r.props[0].body];
            assert!(body.translation().distance(home.translation) < 0.3, "wreck {wreck}: {:?}", body.translation());
            assert!(body.linvel().is_finite() && body.linvel().length() < 3.);
            // A prop that left the playable volume is taken out of every hand;
            // a corrupt velocity alone is cleaned in place.
            if wreck != 2 {
                assert!(r.players[&1].grab.is_none(), "wreck {wreck} kept its holder");
                assert!(r.revision > revision);
            }
        }
    }
    #[test]
    fn speed_is_bounded_and_reset_restores_everything() {
        let mut r = room();
        held(&mut r);
        let body = r.props[0].body;
        r.physics.bodies[body].set_linvel(Vector::new(0., 900., 0.), true);
        r.physics.bodies[body].set_angvel(Vector::new(0., 900., 0.), true);
        r.input(1, Input { seq: 2, ..Default::default() }).unwrap();
        r.step();
        assert!(r.physics.bodies[body].linvel().length() <= PROP_MAX_SPEED + 0.01);
        assert!(r.physics.bodies[body].angvel().length() <= PROP_MAX_SPIN + 0.01);
        r.props_reset();
        assert!(r.players[&1].grab.is_none());
        assert_eq!(r.physics.bodies[body].translation(), r.props[0].home.translation);
        assert_eq!(r.physics.bodies[body].linvel(), Vector::ZERO);
    }
    #[test]
    fn fixed_props_must_be_too_heavy_to_drag() {
        let mut def = room().map.props[0].clone();
        def.pushable = false;
        assert!(!def.valid());
        def.mass = 50.;
        assert!(def.valid());
    }
}
