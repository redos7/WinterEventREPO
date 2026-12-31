// Server-simulated physics props. The clients' own physics engine is never an
// authority here: there is no player host, PhysX and Rapier do not agree, and
// a puzzle such as "the crate rests on the plate" must be decided by the
// server. Clients render these bodies and may predict only their own hold.
//
// The hold is the stock grabber's (PhysGrabObject.PhysicsGrabbingManipulation, step for step at the game's own
// 50 Hz): a spring of 0.9 with damping 0.5, force constant 4, force limit 4, reach 4 m, hold distance 1-2.5 m,
// scaled down by how hard the grab point is to move (its inertia and the step), and the stock turn toward the
// grabber's orientation with its stabiliser; a held thing has the stock 0.5 of damping and loses a fiftieth of its
// speed and a fifth of its spin a step. Acceleration is bounded by 32/mass, so one player cannot lift anything much
// heavier than about 3 kg, several holders add up, and a player cannot raise the prop they are standing on.

/// The estate's own things: all 255 that a byte can name are in use; the last two are cups before the hall's third chairs, whose four others stand
/// in vacated places (drinks.rs).
pub const ESTATE_PROPS: usize = u8::MAX as usize;
/// And after them the bar's blank glasses (2.38, bar_glasses.rs). Past 255 the prop stream says the upper bits of a number in the spare bits of the flags
/// (the adapter's props(), Mod/NativeProps.cs Observe; up to 1023): a world with glasses needs an adapter that knows it.
pub const MAX_PROPS: usize = ESTATE_PROPS + GLASS_BLANKS;
/// The festive goods fill the room left once the props laid AFTER them are set aside: the host's gift pool (24),
/// the firecrackers (12), the firewood (4) and the route's props (6). So the 2.24 stock stays six of each kind.
pub const FESTIVE_PROPS_CAP: usize = ESTATE_PROPS - 24 - 12 - 4 - 6;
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
/// (2.28.1) A scale weight held up in the hand (its holder not standing on it) pulls down as if it weighed at most this (kg,
/// the 20 kg weight's heft; the 10 and 20 kg ones are unchanged):
/// one player lifts even the 50 kg one (2.5 kg in the hand, more than the stock grabber's pull holds against gravity) over a
/// pan that rides high. Its mass is kept, so a heavier one is still slower to move and to stop, and hangs lower; what the
/// scale weighs is the drawn value, not this. Let go, it falls as anything does. Mod/NativeProps.cs predicts it the same way.
pub(crate) const SCALE_HAND_KG: f32 = 1.3;
/// The upward acceleration that lift gives a held scale weight of `mass` (0 for anything else and for one of up to SCALE_HAND_KG).
pub(crate) fn scale_weight_lift(kind: &str, mass: f32) -> f32 {
    if kind == "scale_weight" && mass > SCALE_HAND_KG { 9.81 * (1. - SCALE_HAND_KG / mass) } else { 0. }
}
/// A held thing's damping (the stock grabbed object's drag and angular drag).
const HELD_DAMPING: f32 = 0.5;
/// The stock game sweeps a valuable (continuous collision) only while it goes faster than this.
const PROP_CCD_SPEED: f32 = 5.;
// A non-pushable prop outranks player capsules in the solver: walking into it
// stops the player instead of shoving it at walking speed.
const PROP_DOMINANCE: i8 = 10;
// A throw (the use key held and let go with something in the hand): the holder lets go and it leaves the way
// they look. How hard is the client's to say (for how long the key was held, 0 to 1); what that is worth is the
// server's. The lightest things leave at THROW_FAST; an arm sends a heavier one at (THROW_LIGHT/m)^0.75 of that
// (a kilogram parcel 5.7 m/s, a 2 kg crate 3.4, a 5 kg trunk 1.7, a keg next to nothing), and a tap of the key
// is a toss at a quarter of it. The thrower's own way and pace come on top, no more than a run's.
const THROW_FAST: f32 = 14.;
const THROW_LIGHT: f32 = 0.3;
const THROW_TOSS: f32 = 0.25;
const THROW_CARRY: f32 = 5.;
/// One throw a half second: a client cannot fire off whatever comes to hand.
const THROW_EVERY: u64 = TICK_HZ as u64 / 2;
/// The pace a throw of this strength sends a thing of this mass at.
fn throw_pace(mass: f32, strength: f32) -> f32 {
    THROW_FAST * (THROW_LIGHT / mass.max(THROW_LIGHT)).powf(0.75) * (THROW_TOSS + (1. - THROW_TOSS) * strength.clamp(0., 1.))
}
/// What a throw sends a thing off at: its pace the way the thrower looks, and the thrower's own way and pace on top,
/// at most a run's and never more than an arm could send that thing at (a crate nobody can push, thrown on the run,
/// must not go rolling into people at a run's pace). Mod/PropThrow.cs draws the thrower's own picture by the same rule.
fn throw_velocity(way: Vector, mass: f32, strength: f32, runner: Vector) -> Vector {
    way * throw_pace(mass, strength) + clamp_length(runner, THROW_CARRY.min(throw_pace(mass, 1.)))
}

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
    /// The free damping (linear, angular) of a thing nobody holds. Round bodies have no rolling resistance in the
    /// solver: without more of it a nudged ball crosses the hall and never sleeps.
    fn damping(&self) -> (f32, f32) {
        if self.rolls() { (0.2, 1.5) } else { (0.05, 0.05) }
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
            // Retain the authored minimum mass across the 50 Hz migration; changing it
            // also changes grab acceleration and requires separate stock-parity validation.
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
    // Keep the actual surface contact even when a light prop is pulled by its centre.
    surface: Vector,
    distance: f32,
    // Prop orientation is held relative to the holder's heading at grab time.
    yaw: f32,
    rotation: Rotation,
    force: Vector,
    // The stock grabber's last turning (currentTorqueForce), eased into the next.
    torque: Vector,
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
/// The angle in degrees between two directions (the stock grabber's GrabAngleGet).
fn grab_angle(a: Vector, b: Vector) -> f32 {
    a.cross(b).length().atan2(a.dot(b)).to_degrees()
}
/// How much of its pull a grab point gets (PhysGrabObject.GrabForceScaleGet): less the harder that point is to move
/// (off the middle of a body it turns it as well) and the stiffer the spring is for the step, so that it never
/// overshoots within a step.
fn grab_force_scale(body: &RigidBody, point: Vector, gain: f32, grabbers: f32, dt: f32) -> f32 {
    let frame = *body.rotation() * body.inertia_rotation();
    let r = frame.inverse() * (point - body.center_of_mass());
    let (i, m) = (body.principal_inertia(), body.mass());
    let k = Vector::new(if i.x > 0. { m / i.x } else { 0. }, if i.y > 0. { m / i.y } else { 0. }, if i.z > 0. { m / i.z } else { 0. });
    let a = r.y * r.y * k.z + r.z * r.z * k.y;
    let b = r.x * r.x * k.z + r.z * r.z * k.x;
    let c = r.x * r.x * k.y + r.y * r.y * k.x;
    let (d, e, f) = (r.x * r.y * k.z, r.x * r.z * k.y, r.y * r.z * k.x);
    let sum = a + b + c;
    let squares = a * a + b * b + c * c + 2. * (d * d + e * e + f * f);
    let stiff = 1. + 0.5 * (sum + (2. * squares - sum * sum).max(0.).sqrt());
    1. / (gain * stiff * grabbers * (GRAB_DAMPING * dt + GRAB_SPRING * 20. * dt * dt)).max(1.)
}
fn grab_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_GRAB_TRACE").is_some())
}
/// The stock grabber's pull on a grab point toward where its holder pulls it to (PhysGrabObject.
/// PhysicsGrabbingManipulation for a holder of grab strength 1): a spring with damping on that point, bounded by the
/// force limit, eased off within the last ten centimetres and scaled down by `grab_force_scale`. An acceleration, before
/// it is eased into the last one. Not lifted (stood on), it does not pull upwards.
fn grab_pull(body: &RigidBody, point: Vector, puller: Vector, grabbers: f32, lifted: bool, hinged: bool, dt: f32) -> Vector {
    let mass = body.mass();
    // The host doubles both the pull and its stability gain for an intact hinge.
    let gain = if hinged { 2. * GRAB_FORCE_CONSTANT } else { GRAB_FORCE_CONSTANT };
    let offset = puller - point;
    let pull = clamp_length(clamp_length(offset, GRAB_FORCE_MAX) * 10., GRAB_FORCE_MAX);
    let mut acceleration =
        clamp_length(pull * GRAB_SPRING - body.velocity_at_point(point) * GRAB_DAMPING, GRAB_FORCE_MAX) * 2. / mass * gain;
    if acceleration.y > 0. && !lifted {
        acceleration.y = 0.;
    }
    let near = (offset.length() * 10.).min(1.);
    acceleration *= near;
    acceleration * grab_force_scale(body, point, 2. * gain * near / mass, grabbers, dt)
}
/// The stock turn toward the grabber's orientation (PhysGrabObject.GrabTorqueGet, grab strength 1, not turning it by
/// hand): about the axes that take its forward and its up onto the target's, by as much as they are off, eased in
/// over the last 30 degrees, weaker the heavier and the bigger it is. An angular acceleration.
fn grab_torque(rotation: Rotation, mass: f32, target: Rotation, size: Vector, dt: f32) -> Vector {
    let (forward, up) = (rotation * Vector::Z, rotation * Vector::Y);
    let (want_forward, want_up) = (target * Vector::Z, target * Vector::Y);
    let mut torque = Vector::ZERO;
    let across = forward.cross(want_forward);
    if across.length_squared() > 0. {
        torque += across.normalize() * grab_angle(forward, want_forward).min(60.);
    }
    let across = up.cross(want_up);
    if across.length_squared() > 0. {
        torque += across.normalize() * grab_angle(up, want_up).min(60.);
    }
    let torque = clamp_length(torque, 60.).normalize_or_zero();
    let heft = mass.clamp(0., 1.) * if mass > 1. { 0.9 } else { 1. };
    let off = grab_angle(forward, want_forward) / 180. + grab_angle(up, want_up) / 180.;
    let torque = torque * off * 15. * heft * dt * heft;
    let mut rest = target * rotation.inverse();
    if rest.w < 0. {
        rest = -rest;
    }
    let left = (2. * Vector::new(rest.x, rest.y, rest.z).length().atan2(rest.w.abs())).to_degrees() / 30.;
    let strength = 1.;
    let mut result = torque * (strength + 10.) * left.min(1.);
    let weight = (mass * 30.).max(1.) / 7. * mass * 6. / (1. + strength);
    let mut height = size.y * size.y;
    if height > 10. {
        height *= 2.5;
    }
    result /= (1. + (height + size.x * size.x + size.z * size.z) * 4.) / (1. + strength);
    result * (6500. / weight)
}
/// The stock stabiliser of that turn (PhysGrabObject.GrabTorqueStableGet): what the body's own spin and the pulls'
/// twist will do over the step is taken off, so that it settles on the target instead of swinging past it.
fn grab_torque_stable(body: &RigidBody, torque: Vector, error: Vector, twist: Vector, dt: f32) -> Vector {
    let keep = (1. - body.angular_damping() * dt).clamp(0., 1.);
    let magnitude = torque.length();
    if keep <= 0.0001 || magnitude <= 0.0001 {
        return torque;
    }
    let along = error.dot(torque / magnitude).max(0.);
    let frame = *body.rotation() * body.inertia_rotation();
    let local = frame.inverse() * twist;
    let i = body.principal_inertia();
    let spin_up = frame * Vector::new(if i.x > 0. { local.x / i.x } else { 0. }, if i.y > 0. { local.y / i.y } else { 0. }, if i.z > 0. { local.z / i.z } else { 0. });
    let stiffness = 2. * magnitude / along.max(0.0001);
    let damped = stiffness * dt * dt * keep;
    let coming = (body.angvel() * 0.8 + spin_up * dt) * keep;
    let correction = body.rotation().inverse() * (coming * (stiffness * dt));
    (torque - *body.rotation() * correction) / (1. + damped)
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
            .enumerate()
            .map(|(index, def)| {
                let home = def.pose(map);
                // (2.25: a balance pan of «Живые весы» is moved by its room, quest_scales.rs, never by the solver.)
                let builder = if def.kind == SCALE_PAN { RigidBodyBuilder::kinematic_position_based() } else { RigidBodyBuilder::dynamic() };
                let (body, collider) = physics.insert(
                    builder
                        .pose(home)
                        // A hinged prop's gravity is the torque about its pin (hinge.rs).
                        .gravity_scale(if map.hinged(index).is_some() { 0. } else { 1. })
                        .linear_damping(def.shape.damping().0)
                        .angular_damping(def.shape.damping().1)
                        .dominance_group(if def.pushable { 0 } else { PROP_DOMINANCE }),
                    def.shape
                        .collider()
                        .collision_groups(door_groups(false))
                        .mass(def.mass)
                        .friction(def.friction)
                        .restitution(def.restitution),
                );
                Prop { body, collider, home, still: 0 }
            })
            .collect()
    }
    /// What a guest in a chair, on a bench or on a log may hold: a festive item (the skewer at the log fire) and a cup,
    /// which one takes from the table in front of the chair, turns, drinks from and puts back (server after 2.34.28: before, the hold
    /// was refused or ended the moment one sat, so a cup could not be had seated at all). Reach and sight are the
    /// same as standing (`prop_grab`), from the seated eye.
    pub(crate) fn seat_holdable(&self, prop: usize) -> bool {
        self.festive.items.contains_key(&prop) || self.drinks.iter().any(|d| d.prop == prop) || self.map.props.get(prop).is_some_and(|p| p.kind == GLASS_KIND)
    }
    fn eye(&self, p: &Player) -> Vector {
        self.physics.bodies[p.body].translation() + Vector::Y * (p.eye_lift() + if p.crouched { 0.35 } else { 0.65 })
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
        // (2.25: a balance pan is moved by its room; nobody takes hold of it.)
        if self.map.props[prop].kind == SCALE_PAN || self.staked(prop) {
            return Err("fixed_prop".into());
        }
        let festive = self.festive.items.get(&prop);
        if self.map.festive_kind(prop).is_some() {
            if festive.is_none() { return Err("no_item".into()); }
        }
        if self.map.props[prop].kind == GLASS_KIND { self.bar_glass_may(actor, prop)?; }
        // (Seated in the train one may take a ball of snow, the whistle cord or the mail bag: route_world.rs.)
        if (p.seat.is_some() && !self.seat_holdable(prop)) || (self.activities.riding(&actor) && !self.route_holdable(prop)) {
            return Err("already_seated".into());
        }
        // (A cup out of the bag is in the hand already when its guest's own grabber gets there: goods_classics.rs.)
        if p.grab.as_ref().is_some_and(|g| g.prop == prop) { return Ok(()); }
        if p.grab.is_some() {
            return Err("already_holding".into());
        }
        let holders = self.prop_holders(prop).count();
        if holders >= PROP_MAX_HOLDERS {
            return Err("prop_busy".into());
        }
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH) else {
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
        let extent = self.snow_extent(prop).or_else(|| self.bar_glass_extent(prop)).unwrap_or_else(|| self.map.props[prop].shape.half_extent());
        let aimed = point.map_or(body.center_of_mass(), |p| {
            let local = body.rotation().inverse() * (Vector::from_array(p) - body.translation());
            body.translation() + *body.rotation() * local.clamp(-extent, extent)
        });
        // As with the stock grabber, other players' bodies do not block the
        // line; walls, furniture and other props do.
        let bodies: Vec<ColliderHandle> = self.players.values().map(|other| other.collider).collect();
        let not_a_player = |handle: ColliderHandle, _: &Collider| !bodies.contains(&handle);
        let contact = |at: Vector| -> Result<(Vector, f32)> {
            let toward = at - eye;
            let direction = toward.try_normalize().unwrap_or(Vector::Z);
            let (collider, distance) = self.physics.cast_ray(
                &Ray::new(eye, direction),
                toward.length() + 0.05,
                true,
                QueryFilter::default().groups(door_groups(p.in_doorway())).predicate(&not_a_player),
            ).ok_or("out_of_reach")?;
            if collider != target.collider { return Err("prop_obstructed".into()); }
            if distance > GRAB_RANGE { return Err("out_of_reach".into()); }
            Ok((eye + direction * distance, distance))
        };
        // A partner can move a narrow prop past the original hit point during a round trip.
        // Retry against its current centre, with the same visibility and reach checks.
        let (point, distance) = match contact(aimed) {
            Err(_) if holders > 0 && point.is_some() => contact(body.center_of_mass())?,
            result => result?,
        };
        let surface = body.rotation().inverse() * (point - body.translation());
        let is_snow = self.snow_extent(prop).is_some();
        let grab = Grab {
            prop,
            // A light thing is held by its middle. Pulled by a point on its rim, a body of a few hundred
            // grams with next to no inertia swings under that point like a pendulum and ends upside
            // down: a cup would pour itself out on being picked up. Heavier props keep the point (a
            // plank lifted by its end lifts that end).
            // (So is a lump of snow, whatever it weighs: a ball held by its skin rolls under the hand, and one
            // could not set it on another.)
            local_point: if body.mass() < LIGHT_PROP || is_snow { Vector::ZERO } else { surface },
            surface,
            distance: distance.clamp(HOLD_MIN, HOLD_MAX),
            yaw: input.yaw,
            rotation: *body.rotation(),
            force: Vector::ZERO,
            torque: Vector::ZERO,
            pulled: None,
        };
        let player = self.players.get_mut(&actor).unwrap();
        // Record even a grab and release arriving between the same two physics steps.
        player.hand_prop = Some((grab.prop, self.tick));
        player.grab = Some(grab);
        // Even a release and re-grab between two physics steps interrupts a roast.
        if let Some(item) = self.festive.items.get_mut(&prop) { item.roast_start = None; }
        // (A lump taken off a snowman comes off it.)
        self.snow_grabbed(prop);
        self.bar_glass_grabbed(prop, actor);
        Ok(())
    }
    /// Stock release: the remaining pull becomes a small throw.
    fn prop_release(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let grab = p.grab.as_ref().ok_or("not_holding")?;
        if self.prop_holders(grab.prop).any(|other| other != actor) {
            self.players.get_mut(&actor).unwrap().grab = None;
            return Ok(());
        }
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
        let (body, held) = (prop.body, grab.prop);
        self.players.get_mut(&actor).unwrap().grab = None;
        if let Some(impulse) = throw {
            self.physics.bodies[body].apply_impulse(impulse, true);
        }
        self.snow_thrown(held, None);
        self.quest_ball_released(actor, held);
        Ok(())
    }
    /// The use key let go after holding it: what is in the hand is thrown the way its holder looks.
    fn prop_throw(&mut self, actor: i32, strength: f32, bound: Option<ThrowAim>) -> Result<()> {
        let aimed = bound.is_some();
        if !strength.is_finite() {
            return Err("invalid_strength".into());
        }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let prop = p.grab.as_ref().ok_or("not_holding")?.prop;
        if p.thrown.is_some_and(|t| self.tick.saturating_sub(t) < THROW_EVERY) {
            return Err("throw_cooldown".into());
        }
        let Some(input) = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH) else {
            return Err("no_aim".into());
        };
        let way = if let Some(sample) = bound {
            if sample.prop != prop { return Err("throw_prop_changed".into()); }
            if sample.tick > self.tick || self.tick - sample.tick > HOLD_SILENCE { return Err("stale_throw_aim".into()); }
            if !sample.yaw.is_finite() || sample.yaw.abs() > 360. || !sample.pitch.is_finite() || sample.pitch.abs() > 90. {
                return Err("invalid_throw_aim".into());
            }
            aim(sample.yaw, sample.pitch)
        } else { aim(input.yaw, input.pitch) };
        // A late throw request must not launch an object out of a partner's hand.
        if self.prop_holders(prop).any(|other| other != actor) {
            self.players.get_mut(&actor).unwrap().grab = None;
            return Ok(());
        }
        let runner = self.route_runner(actor, self.physics.bodies[p.body].linvel());
        let p = self.players.get_mut(&actor).unwrap();
        p.grab = None;
        p.thrown = Some(self.tick);
        let body = &mut self.physics.bodies[self.props[prop].body];
        // The throw is what it leaves with, whatever the hold was giving it (a client cannot wave a thing about
        // to have it thrown faster); the spin of the hold goes with the hand.
        let velocity = throw_velocity(way, body.mass(), strength, runner);
        if snow_trace() {
            // (RED_SNOW_TRACE=1, 2.25: what a throw asked for and what it leaves with.)
            eprintln!("snow_trace tick {} throw by {actor} prop {prop} strength {strength:.2} mass {:.2} leaves {:.2} m/s aim {}", self.tick, body.mass(), velocity.length(), aimed);
        }
        if body.is_dynamic() {
            body.set_linvel(velocity, true);
            body.set_angvel(body.angvel() * 0.3, true);
        }
        // Keep throw attribution if a drink spills in flight.
        self.drink_thrown(prop, actor, velocity);
        self.snow_thrown(prop, Some(actor));
        self.route_thrown(actor, prop);
        self.quest_ball_released(actor, prop);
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
    /// How big a prop is as the stock grabber measures it (the bounds it was made with): a lump of snow is as big as
    /// it has grown.
    fn prop_size(&self, prop: usize) -> Vector {
        if let Some(e) = self.bar_glass_extent(prop) { return e * 2.; }
        self.snow_extent(prop).map_or_else(|| self.map.props[prop].shape.half_extent(), |e| e / 0.55) * 2.
    }
    /// The stock grabber's pull and turn on every held prop, including the pull-only branch for hinges.
    fn props_hold(&mut self) {
        if self.props.is_empty() {
            return;
        }
        let dt = crate::physics::STEP;
        // Expire holds before sharing forces between hands or applying held damping and lift.
        // A hitch is not silence: allow a second without input before dropping a cup.
        let mut dropped = Vec::new();
        let mut counts = [0u8; MAX_PROPS];
        let mut holders = Vec::new();
        for (&actor, p) in &self.players {
            let Some(g) = &p.grab else { continue };
            let body = &self.physics.bodies[self.props[g.prop].body];
            let point = body.translation() + *body.rotation() * g.local_point;
            let eye = self.eye(p);
            // (What came out of the guest's own bag hangs there somewhat longer: one long frame must not spill it.)
            let silence = if self.goods.out.contains_key(&g.prop) { HOLD_SILENCE * 5 / 2 } else { HOLD_SILENCE };
            if self.tick.saturating_sub(p.input_tick) > silence
                || p.input.is_none()
                || p.role.flying
                || (p.seat.is_some() && !self.seat_holdable(g.prop))
                || (self.activities.riding(&actor) && !self.route_holdable(g.prop))
                || point.distance(eye) > GRAB_RELEASE_DISTANCE
            {
                dropped.push(actor);
                continue;
            }
            counts[g.prop] += 1;
            holders.push((actor, eye, point, self.prop_size(g.prop)));
        }
        if !dropped.is_empty() {
            for actor in dropped {
                self.players.get_mut(&actor).unwrap().grab = None;
            }
            self.revision += 1;
        }
        // What the holders add up to on each prop: the turning, the turn still to make, the twist the pulls give it,
        // and the pull.
        #[derive(Clone, Copy, Default)]
        struct Sum {
            torque: Vector,
            error: Vector,
            twist: Vector,
            pull: Vector,
        }
        let mut sums = [Sum::default(); MAX_PROPS];
        // Nobody lifts a thing somebody stands on (the stock grabber spares only the holder's own footing; a player
        // weighs 2 kg there, and four pairs of hands would carry a friend up on a plank).
        let mut stood_on = [false; MAX_PROPS];
        if !holders.is_empty() {
            // (Whatever the round end of the body rests on, an edge included: a ball as big as that end round it. But
            // only what reaches down under it, to within 12 cm of the soles: a thing carried low against the shins
            // touches that ball too, and is not stood on.)
            let round_end = SharedShape::ball(PLAYER_RADIUS + 0.02);
            let sole = SharedShape::cuboid(PLAYER_RADIUS + 0.02, 0.085, PLAYER_RADIUS + 0.02);
            for p in self.players.values() {
                let at = self.physics.bodies[p.body].translation();
                let filter = player_query(&self.physics, p.collider);
                let under: Vec<ColliderHandle> = self
                    .physics
                    .intersect_shape(Pose::from_translation(at - Vector::Y * (p.half() - 0.035)), sole.as_ref(), filter)
                    .map(|(c, _)| c)
                    .collect();
                let end = at - Vector::Y * (p.half() - PLAYER_RADIUS);
                for (c, _) in self.physics.intersect_shape(Pose::from_translation(end), round_end.as_ref(), filter).filter(|(c, _)| under.contains(c)) {
                    if let Some(i) = self.props.iter().position(|prop| prop.collider == c) {
                        stood_on[i] = true;
                    }
                }
            }
        }
        for (actor, eye, point, size) in holders {
            let p = self.players.get_mut(&actor).unwrap();
            let grab = p.grab.as_mut().unwrap();
            let prop = &self.props[grab.prop];
            let body = &self.physics.bodies[prop.body];
            let input = p.input.as_ref().unwrap();
            let count = counts[grab.prop] as f32;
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
            let hinged = self.map.hinged(grab.prop).is_some();
            let acceleration = grab_pull(body, point, puller, count, !stood_on[grab.prop], hinged, dt);
            // A corrupt body state must not be fed back into the solver.
            if !acceleration.is_finite() {
                grab.force = Vector::ZERO;
                continue;
            }
            let applied = grab.force.lerp(acceleration, 0.8);
            grab.force = acceleration;
            // RED_GRAB_TRACE=1: every holder's pull, five times a second (why a thing does or does not come up).
            if grab_trace() && self.tick % crate::ticks(0.2) == 0 {
                eprintln!(
                    "GRAB tick {} actor {actor} prop {} mass {mass:.2} holders {count} point {point:.2?} puller {puller:.2?} pull {acceleration:.2?} stood_on {} v {:.2?}",
                    self.tick, grab.prop, stood_on[grab.prop], body.linvel()
                );
            }
            let sum = &mut sums[grab.prop];
            sum.twist += (point - body.center_of_mass()).cross(applied * mass);
            sum.pull += acceleration;
            let rotation = *body.rotation();
            self.physics.bodies[prop.body].apply_impulse_at_point(applied * mass * dt, point, true);
            // On a hinge only pulling at the grab point turns the prop. The camera cannot steer it.
            if hinged {
                continue;
            }
            // The orientation it is turned toward: the stock grabber's own (the client sends it), or as it was taken,
            // turned with its holder.
            let target = match input.turn {
                Some(q) => Rotation::from_xyzw(q[0], q[1], q[2], q[3]).normalize(),
                None => Rotation::from_rotation_y((input.yaw - grab.yaw).to_radians()) * grab.rotation,
            };
            let mut error = target * rotation.inverse();
            if error.w < 0. {
                error = -error;
            }
            let (axis, angle) = error.to_axis_angle();
            if angle.is_finite() && axis.is_finite() {
                sum.error += axis * angle / count;
            }
            let torque = grab_torque(rotation, mass, target, size, dt);
            if torque.is_finite() {
                sum.torque += grab.torque.lerp(torque, 0.9);
                grab.torque = torque;
            }
        }
        for (index, sum) in sums.iter().enumerate().take(self.props.len()) {
            let body = &mut self.physics.bodies[self.props[index].body];
            // A throw can change velocity between steps. Sweep the first step of flight, too.
            body.enable_ccd(body.is_dynamic() && body.linvel().length_squared() > PROP_CCD_SPEED * PROP_CCD_SPEED);
            if counts[index] > 0 {
                body.set_linear_damping(HELD_DAMPING);
                body.set_angular_damping(HELD_DAMPING);
            } else {
                let (linear, angular) = self.map.props[index].shape.damping();
                // (Nor is a curling stone's slide damped: quest_curling.rs slows it.)
                let linear = if self.map.props[index].kind.starts_with("curling_") { 0. } else { linear };
                body.set_linear_damping(linear);
                body.set_angular_damping(angular);
                continue;
            }
            if sum.torque.length() > 0. {
                let torque = grab_torque_stable(body, sum.torque, sum.error, sum.twist, dt);
                if torque.is_finite() {
                    body.apply_angular_acceleration(torque, true);
                }
                body.set_angvel(body.angvel() * 0.8, true);
            }
            if sum.pull.length() > 0. {
                body.set_linvel(body.linvel() * 0.98, true);
            }
            // (2.28.1) Held up, a scale weight is helped against gravity, once whoever and however many hold it.
            let lift = if stood_on[index] { 0. } else { scale_weight_lift(&self.map.props[index].kind, body.mass()) };
            if lift > 0. {
                let mass = body.mass();
                body.apply_impulse(Vector::Y * lift * mass * dt, true);
            }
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
            // (A curling stone's slowing on the ice is the curling room's own, swept or not: quest_curling.rs.)
            let want = if icy { if self.map.props[index].kind.starts_with("curling_") { 0. } else { ICE_FRICTION } } else { self.map.props[index].friction };
            let collider = &mut self.physics.colliders[prop.collider];
            let combine = if icy { CoefficientCombineRule::Min } else { CoefficientCombineRule::Average };
            if (collider.friction() - want).abs() > 0.0001 || collider.friction_combine_rule() != combine {
                collider.set_friction(want);
                collider.set_friction_combine_rule(combine);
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
            d.fill();
        }
        self.bar_glasses_home();
        self.stall_stock();
        self.festive_reset_props();
        self.snow_reset();
        self.revision += 1;
    }
    /// Static description for clients: what to draw and how heavy it is. The bar's blank glasses, one like the other, are said once, with how many `times`:
    /// the whole of it goes to every guest as one string, which may have 32767 bytes and no more, or nobody comes in.
    pub fn prop_defs(&self) -> Value {
        Value::Array(
            self.map
                .props
                .iter()
                .enumerate()
                .filter(|(index, def)| def.kind != GLASS_KIND || *index == self.map.first_glass)
                .map(|(index, def)| {
                    // Rounded: an f32 widened to f64 prints as 0.4000000059604645.
                    let n = |x: f32| round(x, 1e4);
                    let shape = match def.shape {
                        PropShape::Box { size } => json!({"type":"box","size":[n(size[0]), n(size[1]), n(size[2])]}),
                        PropShape::Sphere { radius } => json!({"type":"sphere","radius":n(radius)}),
                        PropShape::Capsule { half_height, radius } => json!({"type":"capsule","half_height":n(half_height),"radius":n(radius)}),
                        PropShape::Cylinder { half_height, radius } => json!({"type":"cylinder","half_height":n(half_height),"radius":n(radius)}),
                    };
                    let mut out = json!({"kind":def.kind,"shape":shape,"mass":n(def.mass)});
                    // Clients already default to pushable. Omit that default to leave room for
                    // material data within the 64 KiB room-open reply on older bridges.
                    if !def.pushable {
                        out["pushable"] = json!(false);
                    }
                    if def.friction != prop_friction() || def.restitution != prop_restitution() {
                        out["mat"] = json!([n(def.friction), n(def.restitution)]);
                    }
                    if def.kind == GLASS_KIND { out["times"] = json!(self.map.props.iter().filter(|p| p.kind == GLASS_KIND).count()); }
                    // A pin it turns on (hinge.rs), for the holder's prediction; older clients ignore it.
                    if let Some(h) = self.map.hinged(index) {
                        out["hinge"] = json!({"anchor":h.anchor.map(n),"axis":h.axis.map(n),"min":n(h.min),"max":n(h.max),"drag":n(h.drag),"bounce":n(h.bounce),"home":def.position.map(n),"home_rotation":def.rotation.map(n)});
                    }
                    out
                })
                .collect(),
        )
    }
    /// Owner's hand at the same tick as its input ACK: index, position, rotation, linear velocity
    /// (m/s), angular velocity (rad/s), first holder and NP01 flags. Reuse the pose and ownership
    /// already gathered for the prop stream. Only the two velocity vectors need a second read.
    fn hand_prop_sample(&self, player: &Player, props: &[Value]) -> Option<Value> {
        let (index, last_held) = player.hand_prop?;
        // The client predicts at most three seconds of loose flight. A new grab replaces this one.
        if self.tick.saturating_sub(last_held) > crate::ticks(3.) {
            return None;
        }
        let pose = props.get(index)?.as_array()?;
        let body = &self.physics.bodies[self.props[index].body];
        let mut sample = Vec::with_capacity(16);
        sample.push(Value::from(index));
        sample.extend_from_slice(&pose[..7]);
        for velocity in [body.linvel(), body.angvel()] {
            sample.extend(velocity.to_array().map(|v| Value::from(round(v, 1e3))));
        }
        sample.extend_from_slice(&pose[7..9]);
        Some(Value::Array(sample))
    }
    /// `[x,y,z, qx,qy,qz,qw, holder, flags]` per prop, in map order.
    /// flags: bit0 asleep, bits1.. number of holders.
    fn props_snapshot(&self) -> Vec<Value> {
        // Keep room opening (all poses plus static definitions) within 64 KiB on
        // older bridges. Most props start upright. [0,0,0,1] has the same precision
        // as [0.0,0.0,0.0,1.0] and saves eight bytes per identity rotation.
        fn component(value: f32, scale: f64) -> Value {
            let v = round(value, scale);
            if v == v as i32 as f64 { Value::from(v as i32) } else { Value::from(v) }
        }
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
                    component(pos.x, 1e3), component(pos.y, 1e3), component(pos.z, 1e3),
                    component(rot.x, 1e4), component(rot.y, 1e4), component(rot.z, 1e4), component(rot.w, 1e4),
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
        for _ in 0..crate::ticks(3.) {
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

#[cfg(test)]
mod throw_regression {
    use super::*;
    // An open stretch of the grounds south of the hall (map measure): level ground at 0, nothing standing on it
    // for 24 m west.
    const RANGE: [f32; 2] = [20., -50.];
    const GROUND: f32 = 0.;
    const WEST: f32 = -90.;
    fn crate_of(mass: f32, size: f32, ahead: f32) -> PropDef {
        PropDef {
            kind: "crate".into(),
            shape: PropShape::Box { size: [size; 3] },
            mass,
            position: [RANGE[0] - ahead, GROUND + size / 2. + 0.01, RANGE[1]],
            rotation: prop_identity(),
            pushable: true,
            friction: 0.6,
            restitution: 0.1,
        }
    }
    /// Guest 1 at the range looking west over it, the others a metre apart behind.
    fn range(props: Vec<PropDef>, guests: i32) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([RANGE[0], 0.6, RANGE[1] + i as f32]);
        }
        let mut map = Map::read(&serde_json::to_vec(&map).unwrap()).unwrap();
        map.props = props;
        map.quest = None;
        let mut r = Room::new("throw".into(), Arc::new(map), 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        let feet = r.physics.bodies[r.players[&1].body].translation().y - r.players[&1].half();
        assert!((feet - r.map.point([0., GROUND, 0.]).y).abs() < 0.1, "the range is level ground: feet at {feet}");
        r
    }
    fn look(r: &mut Room, seq: &mut u32, at: Vector) {
        let to = at - r.eye(&r.players[&1]);
        let (yaw, pitch) = (to.x.atan2(to.z).to_degrees(), (-to.y).atan2((to.x * to.x + to.z * to.z).sqrt()).to_degrees());
        *seq += 1;
        r.input(1, Input { seq: *seq, yaw, pitch, ..Default::default() }).unwrap();
    }
    /// Takes the prop and holds it out a second, looking `yaw` and `pitch`.
    fn take(r: &mut Room, seq: &mut u32, prop: usize, yaw: f32, pitch: f32) {
        let at = r.physics.bodies[r.props[prop].body].translation();
        look(r, seq, at);
        r.step();
        r.action(1, Action::PropGrab { prop, point: None }).unwrap_or_else(|e| panic!("taking prop {prop}: {e}"));
        for _ in 0..crate::ticks(1.) {
            *seq += 1;
            r.input(1, Input { seq: *seq, yaw, pitch, ..Default::default() }).unwrap();
            r.step();
        }
    }
    #[test]
    fn a_fast_throw_hits_a_thin_wall_on_its_first_step() {
        let mut r = range(vec![crate_of(0.3, 0.10, 1.5)], 1);
        take(&mut r, &mut 0, 0, WEST, 0.);
        let body = r.props[0].body;
        let from = r.physics.bodies[body].translation();
        // 28 cm of travel. The whole box would clear this 2 cm wall between samples.
        let wall = from - Vector::X * 0.14;
        r.physics.colliders.insert(ColliderBuilder::cuboid(0.01, 1., 1.).translation(wall));
        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
        r.step();
        let at = r.physics.bodies[body].translation();
        assert!(at.x > wall.x && at.x < from.x, "threw from {from:?} through {wall:?} to {at:?}");
    }

    #[test]
    fn an_expired_hold_loses_lift_and_drag_on_the_release_step() {
        let mut weight = crate_of(2.5, 0.3, 1.5);
        weight.kind = "scale_weight".into();
        let mut r = range(vec![weight], 1);
        take(&mut r, &mut 0, 0, WEST, 0.);
        let body = r.props[0].body;
        r.players.get_mut(&1).unwrap().input_tick = r.tick - HOLD_SILENCE;
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
        r.step();
        let b = &r.physics.bodies[body];
        assert!(r.players[&1].grab.is_none());
        assert_eq!(b.linear_damping(), 0.05);
        assert!((b.linvel().y + GRAVITY * crate::physics::STEP).abs() < 0.001, "still lifted: {:?}", b.linvel());
    }

    #[test]
    fn a_falling_crate_is_not_a_jump_platform() {
        let mut r = range(vec![crate_of(1., 0.4, 1.5)], 1);
        let (player, prop) = (r.players[&1].body, r.props[0].body);
        let at = r.physics.bodies[prop].translation() + Vector::Y * 2.;
        for (handle, pos) in [(prop, at), (player, at + Vector::Y * 1.06)] {
            r.physics.bodies[handle].set_translation(pos, true);
            r.physics.bodies[handle].set_linvel(-Vector::Y * 3., true);
        }
        r.step();
        assert!(!r.players[&1].launch);
        assert_eq!(r.snapshot()["players"][0]["launch"], false);
        r.input(1, Input { seq: 1, jump: true, ..Default::default() }).unwrap();
        r.step();
        assert!(r.physics.bodies[player].linvel().y < 0.);
    }

    /// Throws what guest 1 holds and follows it to where it first comes down: the pace it left with and how far
    /// from where it was let go it came down (a thing that only slides: where it stopped).
    fn throw(r: &mut Room, prop: usize, strength: f32) -> (f32, f32) {
        let body = r.props[prop].body;
        let from = r.physics.bodies[body].translation();
        r.action(1, Action::PropThrow { strength, aim: None }).unwrap();
        assert!(r.players[&1].grab.is_none(), "a throw lets go");
        let mut pace = r.physics.bodies[body].linvel();
        let speed = pace.length();
        for _ in 0..(3 * TICK_HZ) {
            r.step();
            let v = r.physics.bodies[body].linvel();
            if (v - (pace + r.physics.gravity / TICK_HZ as f32)).length() > 1.5 {
                break;
            }
            pace = v;
        }
        let to = r.physics.bodies[body].translation();
        (speed, Vector::new(to.x - from.x, 0., to.z - from.z).length())
    }
    #[test]
    fn a_running_throw_of_something_heavy_is_no_faster_than_an_arm_sends_it() {
        let (way, run) = (Vector::Z, Vector::new(5., 0., 0.));
        let crate_ = throw_velocity(way, 120., 1., run);
        assert!(crate_.length() <= 2. * throw_pace(120., 1.) + 1e-4, "a 120 kg crate thrown on the run leaves at {:.2} m/s", crate_.length());
        assert!((throw_velocity(way, 0.3, 1., run) - (way * THROW_FAST + run)).length() < 1e-4, "a snowball takes the whole run");
        assert!((throw_velocity(way, 1., 0., run) - (way * throw_pace(1., 0.) + run)).length() < 1e-4, "a parcel tossed on the run takes the whole run");
        assert!((throw_velocity(way, 0.3, 1., run * 3.) - (way * THROW_FAST + run)).length() < 1e-4, "no more than a run's");
    }
    #[test]
    fn light_things_fly_far_heavy_ones_barely_and_the_key_held_longer_throws_further() {
        let mut flights = vec![];
        for (mass, size) in [(0.3f32, 0.2f32), (1., 0.3), (2., 0.4), (5., 0.5)] {
            let mut r = range(vec![crate_of(mass, size, 1.4)], 1);
            let mut seq = 0;
            take(&mut r, &mut seq, 0, WEST, -15.);
            let (speed, far) = throw(&mut r, 0, 1.);
            assert!((speed - throw_pace(mass, 1.)).abs() < 0.3, "{mass} kg left at {speed:.2} m/s, not {:.2}", throw_pace(mass, 1.));
            eprintln!("{mass} kg thrown with the key held all the way: {speed:.1} m/s, came down {far:.1} m on");
            flights.push((mass, speed, far));
        }
        assert!(flights.windows(2).all(|w| w[0].1 > w[1].1 && w[0].2 > w[1].2), "the heavier, the slower and the shorter: {flights:?}");
        assert!(flights[0].1 > 13.5 && flights[0].1 < 14.5 && flights[0].2 > 12., "a snowball's weight flies: {:?}", flights[0]);
        assert!(flights[3].1 < 2. && flights[3].2 < 1.5, "a 5 kg trunk barely: {:?}", flights[3]);
        // A tap is a toss, held half a second a throw, held a second all one has.
        let mut reach = vec![];
        for strength in [0f32, 0.5, 1.] {
            let mut r = range(vec![crate_of(0.3, 0.2, 1.4)], 1);
            let mut seq = 0;
            take(&mut r, &mut seq, 0, WEST, -10.);
            let (speed, far) = throw(&mut r, 0, strength);
            eprintln!("0.3 kg thrown at strength {strength}: {speed:.1} m/s, {far:.1} m");
            reach.push(far);
        }
        assert!(reach[0] < 3. && reach[0] * 2. < reach[1] && reach[1] * 1.5 < reach[2], "short and long charges: {reach:?}");
    }
    #[test]
    fn throw_aim_matches_the_release_even_if_the_last_input_is_late_or_lost() {
        for delivery in 0..3 {
            let mut r = range(vec![crate_of(0.3, 0.2, 1.4)], 1);
            let mut seq = 0;
            take(&mut r, &mut seq, 0, WEST, 0.);
            let release = ThrowAim { prop: 0, tick: r.tick, yaw: 0., pitch: -10. };
            let last = Input { seq: seq+1, yaw: 0., pitch: -10., ..Default::default() };
            if delivery == 0 { r.input(1,last.clone()).unwrap(); }
            r.action(1, Action::PropThrow { strength: 1., aim: Some(release) }).unwrap();
            if delivery == 1 { r.input(1,last).unwrap(); }
            let v = r.physics.bodies[r.props[0].body].linvel();
            assert!(v.z > 13. && v.x.abs() < 0.05, "delivery {delivery}: {v:?}");
        }
    }

    #[test]
    fn late_throw_of_released_prop_cannot_throw_the_next_one_grabbed() {
        let mut second=crate_of(0.3,0.2,1.4);second.position[2]+=0.6;
        let mut r=range(vec![crate_of(0.3,0.2,1.4),second],1);let mut seq=0;
        take(&mut r,&mut seq,0,WEST,0.);
        let first=ThrowAim{prop:0,tick:r.tick,yaw:0.,pitch:0.};
        r.action(1,Action::PropRelease).unwrap();
        let at=r.physics.bodies[r.props[1].body].translation();look(&mut r,&mut seq,at);r.step();
        r.action(1,Action::PropGrab{prop:1,point:None}).unwrap();
        assert_eq!(r.action(1,Action::PropThrow{strength:1.,aim:Some(first)}).unwrap_err(),"throw_prop_changed");
        assert_eq!(r.players[&1].grab.as_ref().map(|g|g.prop),Some(1));
    }

    #[test]
    fn invalid_bound_throw_preserves_the_current_hold() {
        let mut r = range(vec![crate_of(0.3, 0.2, 1.4)], 1);let mut seq=0;
        take(&mut r,&mut seq,0,WEST,0.);
        let valid=ThrowAim {prop:0,tick:r.tick,yaw:10.,pitch:5.};
        for (sample,err) in [
            (ThrowAim{prop:1,..valid.clone()},"throw_prop_changed"),
            (ThrowAim{tick:r.tick+1,..valid.clone()},"stale_throw_aim"),
            (ThrowAim{tick:r.tick-HOLD_SILENCE-1,..valid.clone()},"stale_throw_aim"),
            (ThrowAim{yaw:f32::NAN,..valid.clone()},"invalid_throw_aim"),
            (ThrowAim{pitch:-91.,..valid.clone()},"invalid_throw_aim"),
        ] {
            assert_eq!(r.action(1,Action::PropThrow{strength:1.,aim:Some(sample)}).unwrap_err(),err);
            assert_eq!(r.players[&1].grab.as_ref().map(|g|g.prop),Some(0));
        }
        // A current-looking release cannot impersonate a live input stream.
        for _ in 0..=INPUT_FRESH {r.step();}
        let fresh=ThrowAim{tick:r.tick,..valid};
        assert_eq!(r.action(1,Action::PropThrow{strength:1.,aim:Some(fresh)}).unwrap_err(),"no_aim");
    }
    #[test]
    fn a_throw_needs_a_hold_is_bounded_and_spaced() {
        let mut r = range(vec![crate_of(0.3, 0.2, 1.4), { let mut c = crate_of(0.3, 0.2, 1.4); c.position[2] += 0.6; c }], 2);
        let mut seq = 0;
        assert_eq!(r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap_err(), "not_holding");
        assert_eq!(r.action(1, Action::PropThrow { strength: f32::NAN, aim: None }).unwrap_err(), "invalid_strength");
        // Held, waved about as fast as the hold lets a hand wave it, and thrown running the way it goes: no
        // faster than the throw and a run's pace.
        take(&mut r, &mut seq, 0, WEST, 0.);
        let eye = r.eye(&r.players[&1]);
        let mut fastest = 0f32;
        for tick in 0..crate::ticks(1.) {
            seq += 1;
            let pull = eye + if tick % 4 < 2 { Vector::new(-3., 1., -2.) } else { Vector::new(-3., -1., 2.) };
            r.input(1, Input { seq, yaw: WEST, direction: [0., 1.], sprint: true, pull: Some(pull.to_array()), ..Default::default() }).unwrap();
            r.step();
            fastest = fastest.max(r.physics.bodies[r.props[0].body].linvel().length());
        }
        // (Strength is a fraction: whatever a client says, it is taken as between none and all.)
        r.action(1, Action::PropThrow { strength: 9., aim: None }).unwrap();
        let left = r.physics.bodies[r.props[0].body].linvel();
        let runner = r.physics.bodies[r.players[&1].body].linvel();
        assert!(left.length() <= THROW_FAST + THROW_CARRY + 0.01, "waved at up to {fastest:.1} m/s and thrown at {:.1}", left.length());
        assert!(((left - clamp_length(runner, THROW_CARRY)).length() - THROW_FAST).abs() < 0.01, "the throw is 14 m/s on the runner's own {:.1}", runner.length());
        assert_eq!(r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap_err(), "not_holding", "thrown, it is out of the hand");
        // The next within half a second is refused, and the hold kept.
        for _ in 0..3 {
            seq += 1;
            r.input(1, Input { seq, yaw: WEST, ..Default::default() }).unwrap();
            r.step();
        }
        let second = r.physics.bodies[r.props[1].body].translation();
        look(&mut r, &mut seq, second);
        r.step();
        r.action(1, Action::PropGrab { prop: 1, point: None }).unwrap();
        assert_eq!(r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap_err(), "throw_cooldown");
        assert_eq!(r.players[&1].grab.as_ref().map(|g| g.prop), Some(1));
        for _ in 0..THROW_EVERY {
            seq += 1;
            r.input(1, Input { seq, yaw: WEST, ..Default::default() }).unwrap();
            r.step();
        }
        r.action(1, Action::PropThrow { strength: -4., aim: None }).unwrap();
        let toss = r.physics.bodies[r.props[1].body].linvel().length();
        assert!((toss - throw_pace(0.3, 0.)).abs() < 0.3, "a strength below none is a toss: {toss:.2} m/s");
        // Nobody else's hold is anybody's to throw.
        assert_eq!(r.action(2, Action::PropThrow { strength: 1., aim: None }).unwrap_err(), "not_holding");
        // Old clients send only strength. Neither format accepts a client-supplied velocity.
        assert!(serde_json::from_value::<Action>(json!({"action":"prop_throw","strength":0.5})).is_ok());
        assert!(serde_json::from_value::<Action>(json!({"action":"prop_throw","strength":1,"aim":{"prop":0,"tick":55,"yaw":90,"pitch":-10}})).is_ok());
        assert!(serde_json::from_value::<Action>(json!({"action":"prop_throw","strength":1,"aim":{"prop":0,"tick":55,"yaw":90,"pitch":-10,"speed":90}})).is_err());
        assert!(serde_json::from_value::<Action>(json!({"action":"prop_throw"})).is_err());
        assert!(serde_json::from_value::<Action>(json!({"action":"prop_throw","strength":0.5,"speed":40})).is_err());
        let mut e = crate::engine::Engine::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut call = |command: Value| -> Value {
            let line = serde_json::to_vec(&json!({"v":1,"id":7,"command":command})).unwrap();
            serde_json::from_slice(&e.reply(&line, 524288)).unwrap()
        };
        call(json!({"op":"create","room":"r"}));
        call(json!({"op":"open","room":"r","open":true}));
        let joined = call(json!({"op":"join","room":"r","actor":1,"name":"a"}));
        assert!(joined["data"]["implemented"].as_array().unwrap().contains(&json!("throw")), "the server says it takes throws");
        assert_eq!(call(json!({"op":"action","room":"r","actor":1,"action":{"action":"prop_throw","strength":1}}))["error"], "not_holding");
    }
}
