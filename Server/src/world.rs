use crate::{
    HUMAN_LIMIT, MAP_SEATS, PROTOCOL, TICK_HZ,
    activities::{Activities, Track},
};
use rapier3d::prelude::*;
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{collections::BTreeMap, sync::Arc};

// ID 0 is the native appearance sent by older clients. The chooser uses IDs 1 through 10.
const MAX_COSTUME_PRESET: u8 = 10;

type Result<T> = std::result::Result<T, String>;
#[derive(Clone, Debug, Deserialize)]
pub struct BoxDef {
    pub center: [f32; 3],
    pub size: [f32; 3],
    pub yaw: f32,
}
#[derive(Clone, Deserialize)]
pub struct Seat {
    pub index: usize,
    pub position: [f32; 3],
    pub rotation: [f32; 4],
}
#[derive(Clone, Deserialize)]
pub struct MeshDef {
    pub name: String,
    pub vertices: Vec<[f32; 3]>,
    pub triangles: Vec<[u32; 3]>,
}
#[derive(Clone, Deserialize)]
pub struct Map {
    pub schema: u16,
    pub name: String,
    pub source_commit: String,
    pub glb_sha256: String,
    pub origin: [f32; 3],
    pub colliders: Vec<BoxDef>,
    pub meshes: Vec<MeshDef>,
    pub arrivals: Vec<[f32; 3]>,
    pub bounds: [f32; 4],
    pub seats: Vec<Seat>,
    pub seal_buttons: Vec<[f32; 3]>,
    pub microphone: [f32; 3],
    pub telescope: [f32; 3],
    pub post_clues: Vec<[f32; 3]>,
    pub festival_stations: Vec<[f32; 3]>,
    pub rail_stations: Vec<[f32; 3]>,
    pub tables: Vec<[f32; 3]>,
    #[serde(default)]
    pub drinks: Vec<[f32; 3]>,
    /// Server-simulated physics props (see props.rs). Absent in maps without them.
    #[serde(default)]
    pub props: Vec<PropDef>,
    /// The quest wing and its rooms (see quest.rs). Absent in maps without it.
    #[serde(default)]
    pub quest: Option<QuestDef>,
    pub gifts: Vec<[f32; 3]>,
    pub express_path: Vec<[f32; 3]>,
    pub express_south_index: usize,
}
impl Map {
    /// Places to arrive for the guests the hall's own anchors cannot take: rows across the courtyard
    /// before the doors, each clear of everything that stands there (whichever way a box is turned).
    fn overflow(&mut self) {
        let mut spots = Vec::new();
        for row in 0..12 {
            for i in 0..14 {
                let (x, z) = (-7.8 + 1.2 * i as f32, -16.6 - 1.3 * row as f32);
                let clear = self.colliders.iter().all(|c| {
                    if c.center[1] - c.size[1] / 2. > 2.2 || c.center[1] + c.size[1] / 2. < 0.05 {
                        return true;
                    }
                    let (s, k) = c.yaw.to_radians().sin_cos();
                    let (dx, dz) = (x - c.center[0], z - c.center[2]);
                    [(dx * k + dz * s, -dx * s + dz * k), (dx * k - dz * s, dx * s + dz * k)]
                        .iter()
                        .all(|(a, b)| a.abs() > c.size[0] / 2. + 0.5 || b.abs() > c.size[2] / 2. + 0.5)
                });
                // Nobody arrives within arm's reach of a prop either.
                let apart = self.props.iter().all(|p| (p.position[0] - x).powi(2) + (p.position[2] - z).powi(2) > 3.2 * 3.2);
                if clear && apart {
                    spots.push([x, 0.55, z]);
                }
            }
        }
        let wanted = HUMAN_LIMIT.saturating_sub(self.arrivals.len());
        self.arrivals.extend(spots.into_iter().take(wanted));
    }
    pub fn read(bytes: &[u8]) -> Result<Self> {
        if bytes.len() > 16 * 1024 * 1024 {
            return Err("map_too_large".into());
        }
        let mut m: Self = serde_json::from_slice(bytes).map_err(|e| e.to_string())?;
        if m.schema != 1
            || m.arrivals.len() != MAP_SEATS
            || m.seats.len() != MAP_SEATS
            || m.post_clues.len() != 3
            || m.festival_stations.len() != 3
            || m.rail_stations.len() != 6
            || m.tables.len() != 12
            || (!m.drinks.is_empty() && m.drinks.len() != MAP_SEATS)
            || m.gifts.len() != 4
            || m.express_path.len() < 4
            || m.express_path.len() > 4096
            || m.express_south_index >= m.express_path.len()
            || m.colliders.is_empty()
            || m.colliders.len() > 4096
            || m.glb_sha256.len() != 64
        {
            return Err("unsupported_map".into());
        }
        if !m
            .origin
            .iter()
            .chain(m.bounds.iter())
            .all(|x| x.is_finite())
            || m.bounds[0] >= m.bounds[2]
            || m.bounds[1] >= m.bounds[3]
        {
            return Err("invalid_map_bounds".into());
        }
        if m.meshes.len() != 3 {
            return Err("missing_collision_mesh".into());
        }
        for mesh in &m.meshes {
            if mesh.vertices.len() > 100000
                || mesh.vertices.is_empty()
                || mesh.triangles.len() > 200000
                || mesh.triangles.is_empty()
                || !mesh.vertices.iter().flatten().all(|x| x.is_finite())
                || mesh
                    .triangles
                    .iter()
                    .flatten()
                    .any(|i| *i as usize >= mesh.vertices.len())
            {
                return Err("invalid_collision_mesh".into());
            }
        }
        for c in &m.colliders {
            if !c.center.iter().chain(c.size.iter()).all(|x| x.is_finite())
                || !c.yaw.is_finite()
                || c.size.iter().any(|s| *s <= 0.)
            {
                return Err("invalid_map_collider".into());
            }
        }
        if !m
            .arrivals
            .iter()
            .chain(m.seal_buttons.iter())
            .flatten()
            .all(|x| x.is_finite())
            || m.seal_buttons.len() != 3
        {
            return Err("invalid_map_points".into());
        }
        if !m
            .post_clues
            .iter()
            .chain(m.festival_stations.iter())
            .chain(m.rail_stations.iter())
            .chain(m.tables.iter())
            .chain(m.drinks.iter())
            .chain(m.gifts.iter())
            .chain(m.express_path.iter())
            .flatten()
            .chain(m.microphone.iter())
            .chain(m.telescope.iter())
            .all(|x| x.is_finite())
            || m.express_path.iter().enumerate().any(|(i, p)| {
                Vector::from_array(*p).distance(Vector::from_array(
                    m.express_path[(i + 1) % m.express_path.len()],
                )) < 0.001
            })
        {
            return Err("invalid_activity_map".into());
        }
        // A prop authored outside the playable volume would be "recovered" to the
        // same place on every step.
        if m.props.len() > MAX_PROPS
            || !m.props.iter().all(|p| {
                let within = |b: [f32; 4]| p.position[0] >= b[0] && p.position[0] <= b[2] && p.position[2] >= b[1] && p.position[2] <= b[3];
                p.valid() && (within(m.bounds) || m.quest.as_ref().is_some_and(|q| within(q.bounds))) && (-10. ..=70.).contains(&p.position[1])
            })
        {
            return Err("invalid_map_props".into());
        }
        if m.quest.as_ref().is_some_and(|q| !q.valid(&m)) {
            return Err("invalid_map_quest".into());
        }
        for (i, s) in m.seats.iter().enumerate() {
            if s.index != i
                || !s
                    .position
                    .iter()
                    .chain(s.rotation.iter())
                    .all(|x| x.is_finite())
            {
                return Err("invalid_map_seats".into());
            }
        }
        m.overflow();
        Ok(m)
    }
    fn point(&self, p: [f32; 3]) -> Vector {
        Vector::from_array(p) + Vector::from_array(self.origin)
    }
}
#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Input {
    pub seq: u32,
    pub direction: [f32; 2],
    pub yaw: f32,
    #[serde(default)]
    pub jump: bool,
    #[serde(default)]
    pub crouch: bool,
    #[serde(default)]
    pub sprint: bool,
    #[serde(default)]
    pub vertical: f32,
    #[serde(default)]
    pub pitch: f32,
    #[serde(default)]
    pub fov: f32,
    /// While holding a prop: the stock grabber's pull point and target
    /// orientation in world space. Bounded by the server (see props.rs).
    #[serde(default)]
    pub pull: Option<[f32; 3]>,
    #[serde(default)]
    pub turn: Option<[f32; 4]>,
}
#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "action", rename_all = "snake_case", deny_unknown_fields)]
pub enum Action {
    Sit {
        seat: usize,
    },
    Stand,
    RolePrimary,
    RoleFlight,
    RoleBroadcast,
    Stamp {
        button: usize,
    },
    Property {
        key: String,
        expected: Value,
        value: Value,
    },
    Board {
        berth: usize,
    },
    Disembark,
    DrinkTake { drink: usize },
    DrinkSip { drink: usize },
    DrinkReturn { drink: usize },
    PropGrab {
        prop: usize,
        /// Where the player's crosshair met the prop, in world space.
        #[serde(default)]
        point: Option<[f32; 3]>,
    },
    PropRelease,
    PropDistance { distance: f32 },
    /// Host only: run the quest evening.
    Quest { command: QuestCommand },
    /// Press a button in the room the player's team is running.
    QuestPress { button: usize },
    /// Operator only: fly to a player, or keep station behind one (0 stops).
    RoleGoto { actor: i32 },
    RoleFollow { actor: i32 },
    Expression { weights: [u8; 32] },
    Costume {
        preset: u8,
    },
}
#[derive(Serialize, Deserialize, Clone, Debug)]
#[serde(deny_unknown_fields)]
pub struct SavedRoom {
    pub room: String,
    pub open: bool,
    pub stamp: u8,
    pub tick: u64,
    #[serde(default)]
    pub activities: Activities,
    /// The quest evening (clock, teams, results, scores); absent when there is nothing to keep.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub evening: Option<SavedEvening>,
}
#[derive(Clone, Copy, Serialize)]
struct Drink { owner: i32, sips: u8, sip_tick: u64, serial: u64 }
impl Default for Drink { fn default() -> Self { Self { owner:0, sips:3, sip_tick:0, serial:0 } } }
struct Player {
    name: String,
    costume: u8,
    role: StageRoleState,
    expressions: [u8; 32],
    body: RigidBodyHandle,
    collider: ColliderHandle,
    last_seq: u32,
    applied_seq: u32,
    crouched: bool,
    motor: crate::motor::Motor,
    input: Option<Input>,
    input_tick: u64,
    // A press is latched until the next step: inputs are unreliable and more
    // than one can arrive per tick, so the latest sample alone may not carry it.
    jump_pending: bool,
    jump_held: bool,
    grab: Option<Grab>,
    // Wing room the player is in; None is the estate. Changed only by `warp`.
    wing: Option<usize>,
    // Bumped on every teleport so a client knows not to smooth across it.
    warp: u32,
    seat: Option<usize>,
    arrival: usize,
    // Movement envelope (see `Room::step`): where the body was before this step's physics, the
    // height of the feet the last time something held them up, and the teleport count it was taken at.
    stride: Option<(Vector, u32)>,
    footing: Option<(f32, u32)>,
    envelope_logged: u64,
    // Set by the host (see QuestCommand::Gain and ::Remove): how loud everybody hears this player, and
    // whether the adapter is to close their connection.
    gain: u8,
    removed: bool,
}
/// Nobody on foot covers ground faster than this, whatever pushed them: a sprint is 5 m/s and
/// the express, the fastest thing that can shove a player, runs at 4.6.
const ENVELOPE_SPEED: f32 = 10.;
/// Nobody on foot gets their feet further above where they last stood than this. A jump takes
/// them 1.27 m, and at the top of it a body pressed against a ledge rolls onto it over the
/// rounded end of its capsule (0.3 m): 1.57 m is the highest thing an honest player mounts.
const ENVELOPE_RISE: f32 = 1.75;
/// The part of one step's movement the envelope lets through.
pub fn envelope_stride(before: Vector, after: Vector) -> (Vector, bool) {
    let limit = ENVELOPE_SPEED / TICK_HZ as f32;
    let flat = Vector::new(after.x - before.x, 0., after.z - before.z);
    if flat.length() <= limit || !flat.is_finite() {
        return (after, false);
    }
    let kept = flat * (limit / flat.length());
    (Vector::new(before.x + kept.x, after.y, before.z + kept.z), true)
}
pub struct Room {
    pub room: String,
    pub open: bool,
    pub tick: u64,
    pub revision: u64,
    pub epoch: u64,
    pub map: Arc<Map>,
    physics: PhysicsWorld,
    /// How many times the movement envelope had to hold a player back since the room was made:
    /// a step longer than ENVELOPE_SPEED allows, and feet higher than ENVELOPE_RISE above their footing.
    pub envelope_trips: [u64; 2],
    #[cfg(test)]
    envelope_shove: Option<Vector>,
    players: BTreeMap<i32, Player>,
    seats: [i32; MAP_SEATS],
    drinks: [Drink; MAP_SEATS],
    props: Vec<Prop>,
    quest: Quest,
    broadcast: i32,
    microphone_owner: i32,
    stamp: u8,
    activities: Activities,
    gate_body: RigidBodyHandle,
    engine_body: RigidBodyHandle,
    coach_body: RigidBodyHandle,
    // The trailing carriages (see activities::TRAIN_CARS).
    car_bodies: Vec<RigidBodyHandle>,
}
impl Room {
    pub fn new(room: String, map: Arc<Map>, epoch: u64) -> Result<Self> {
        if room.is_empty() || room.len() > 80 || room.chars().any(char::is_control) {
            return Err("invalid_room".into());
        }
        let mut physics = PhysicsWorld::new();
        physics.integration_parameters.dt = 1. / TICK_HZ as f32;
        for b in &map.colliders {
            physics.colliders.insert(
                ColliderBuilder::cuboid(b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.)
                    .translation(map.point(b.center))
                    .rotation(Vector::new(0., b.yaw.to_radians(), 0.))
                    .friction(0.7)
                    .build(),
            );
        }
        for mesh in &map.meshes {
            physics.colliders.insert(
                ColliderBuilder::trimesh(
                    mesh.vertices.iter().map(|p| map.point(*p)).collect(),
                    mesh.triangles.clone(),
                )
                .map_err(|e| format!("collision_mesh: {e}"))?
                .friction(0.7)
                .build(),
            );
        }
        let gate_body = physics.bodies.insert(
            RigidBodyBuilder::kinematic_position_based()
                .translation(map.point([0., 1.39, -35.49]))
                .build(),
        );
        physics.colliders.insert_with_parent(
            ColliderBuilder::cuboid(1.38, 1.39, 0.355).build(),
            gate_body,
            &mut physics.bodies,
        );
        let engine_body = physics
            .bodies
            .insert(RigidBodyBuilder::kinematic_position_based().build());
        let coach_body = physics
            .bodies
            .insert(RigidBodyBuilder::kinematic_position_based().build());
        for (body, c, size) in [
            (engine_body, [0., 1.08, -0.24], [1.40, 1.68, 4.97]),
            (engine_body, [0., 2.12, 1.59], [1.43, 1.03, 1.50]),
            (coach_body, [0., 0.94, 0.], [1.62, 0.30, 4.42]),
        ] {
            physics.colliders.insert_with_parent(
                ColliderBuilder::cuboid(size[0] / 2., size[1] / 2., size[2] / 2.)
                    .translation(Vector::from_array(c))
                    .build(),
                body,
                &mut physics.bodies,
            );
        }
        let car_bodies: Vec<RigidBodyHandle> = (1..crate::activities::TRAIN_CARS)
            .map(|_| {
                let body = physics.bodies.insert(RigidBodyBuilder::kinematic_position_based().build());
                physics.colliders.insert_with_parent(
                    ColliderBuilder::cuboid(1.62 / 2., 0.30 / 2., 4.42 / 2.).translation(Vector::new(0., 0.94, 0.)).build(),
                    body,
                    &mut physics.bodies,
                );
                body
            })
            .collect();
        let props = Self::props_insert(&mut physics, &map);
        let wing = map.quest.as_ref();
        for b in wing.iter().flat_map(|q| q.colliders.iter()) {
            physics.colliders.insert(
                ColliderBuilder::cuboid(b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.)
                    .translation(map.point(b.center))
                    .rotation(Vector::new(0., b.yaw.to_radians(), 0.))
                    .friction(0.7)
                    .build(),
            );
        }
        let quest = Quest::new(wing.map_or(0, |q| q.rooms.len()), epoch ^ 0x9E3779B97F4A7C15);
        Ok(Self {
            room,
            open: false,
            tick: 0,
            revision: 1,
            epoch,
            map,
            physics,
            envelope_trips: [0; 2],
            #[cfg(test)]
            envelope_shove: None,
            players: BTreeMap::new(),
            seats: [0; MAP_SEATS],
            drinks: [Drink::default(); MAP_SEATS],
            props,
            quest,
            broadcast: 0,
            microphone_owner: 0,
            stamp: 0,
            activities: Activities::default(),
            gate_body,
            engine_body,
            coach_body,
            car_bodies,
        })
    }
    pub fn restore(s: SavedRoom, map: Arc<Map>, epoch: u64) -> Result<Self> {
        if s.stamp > 3 {
            return Err("invalid_saved_stamp".into());
        }
        let mut r = Self::new(s.room, map, epoch)?;
        r.open = s.open;
        r.stamp = s.stamp;
        s.activities.validate(&r.map)?;
        r.activities = s.activities;
        r.activities.restore();
        r.activities.post[3] = r.stamp as i32;
        r.tick = s.tick;
        if let Some(evening) = s.evening {
            r.evening_restore(evening)?;
        }
        Ok(r)
    }
    pub fn saved(&self) -> SavedRoom {
        SavedRoom {
            room: self.room.clone(),
            open: self.open,
            stamp: self.stamp,
            tick: self.tick,
            activities: self.activities.clone(),
            evening: self.evening_saved(),
        }
    }
    /// Changes when the evening's checkpoint would: the engine saves on it (solving a room or finding a
    /// thing is nobody's command, and must still reach the disk).
    pub fn evening_mark(&self) -> u64 {
        use std::hash::{Hash, Hasher};
        let mut hasher = std::collections::hash_map::DefaultHasher::new();
        serde_json::to_vec(&self.evening_saved()).unwrap_or_default().hash(&mut hasher);
        hasher.finish()
    }
    pub fn len(&self) -> usize {
        self.players.len()
    }
    pub fn join(&mut self, actor: i32, name: String) -> Result<()> {
        if !self.open {
            return Err("room_closed".into());
        }
        if actor <= 0 {
            return Err("invalid_actor".into());
        }
        if self.players.contains_key(&actor) {
            return Err("actor_already_joined".into());
        }
        if self.players.len() >= HUMAN_LIMIT {
            return Err("room_full".into());
        }
        if name.len() > 192 || name.chars().count() > 64 || name.chars().any(char::is_control) {
            return Err("invalid_name".into());
        }
        // An arrival reservation is not occupancy: guests may walk onto any anchor.
        // Keep the entire vertical drop clear of other player capsules (2 * 0.3m
        // radius plus 0.1m clearance), including crouched/seated players. Joining
        // must never resolve an overlap by pushing an existing player away.
        let clear = |slot: usize| {
            let pos = self.map.point(self.map.arrivals[slot]);
            self.players.values().all(|p| {
                let delta = self.physics.bodies[p.body].translation() - pos;
                delta.x * delta.x + delta.z * delta.z >= 0.7 * 0.7
            })
        };
        let anchors = self.map.arrivals.len();
        let slot = (0..anchors)
            .find(|i| self.players.values().all(|p| p.arrival != *i) && clear(*i))
            // A previously assigned anchor is usable once its guest has moved.
            .or_else(|| (0..anchors).find(|i| clear(*i)))
            .ok_or("no_spawn")?;
        let pos = self.map.point(self.map.arrivals[slot]) + Vector::Y * 0.4;
        let (body, collider) = self.physics.insert(
            RigidBodyBuilder::dynamic()
                .translation(pos)
                .lock_rotations()
                .ccd_enabled(true)
                .linear_damping(0.05),
            ColliderBuilder::capsule_y(0.55, 0.3).mass(60.).friction(0.),
        );
        self.players.insert(
            actor,
            Player {
                name,
                costume: 0,
                role: StageRoleState::default(),
                expressions: [0; 32],
                body,
                collider,
                last_seq: 0,
                applied_seq: 0,
                crouched: false,
                motor: Default::default(),
                input: None,
                input_tick: self.tick,
                jump_pending: false,
                jump_held: false,
                stride: None,
                footing: None,
                envelope_logged: 0,
                gain: 100,
                removed: false,
                grab: None,
                wing: None,
                warp: 0,
                seat: None,
                arrival: slot,
            },
        );
        self.evening_rejoin(actor);
        self.revision += 1;
        Ok(())
    }
    pub fn leave(&mut self, actor: i32) -> Result<()> {
        let p = self.players.remove(&actor).ok_or("not_joined")?;
        if self.broadcast == actor { self.broadcast = 0; }
        if self.microphone_owner == actor { self.microphone_owner = 0; }
        if let Some(s) = p.seat {
            self.seats[s] = 0;
        }
        self.activities.detach(actor);
        self.quest_leave(actor, &p.name);
        for d in &mut self.drinks { if d.owner == actor { *d = Drink::default(); } }
        self.physics.remove_body(p.body);
        self.revision += 1;
        Ok(())
    }
    pub fn input(&mut self, actor: i32, input: Input) -> Result<()> {
        if !input.direction.iter().all(|x| x.is_finite())
            || !input.yaw.is_finite()
            || !input.vertical.is_finite() || input.vertical.abs() > 1.0
            || !input.fov.is_finite() || (input.fov!=0. && !(30. ..=140.).contains(&input.fov))
            || !input.pitch.is_finite() || input.pitch.abs() > 90.0
            || input.direction.iter().map(|x| x * x).sum::<f32>() > 1.001
            || input.pull.is_some_and(|p| !p.iter().all(|x| x.is_finite()))
            || input.turn.is_some_and(|q| {
                !q.iter().all(|x| x.is_finite())
                    || !(0.9..=1.1).contains(&q.iter().map(|x| x * x).sum::<f32>())
            })
        {
            return Err("invalid_input".into());
        }
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        if (input.seq.wrapping_sub(p.last_seq) as i32) <= 0 {
            return Err("stale_input".into());
        }
        p.last_seq = input.seq;
        // Clients may repeat the flag in consecutive packets to survive loss;
        // only its rising edge is a new press.
        if input.jump && !p.jump_held {
            p.jump_pending = true;
        }
        p.jump_held = input.jump;
        p.input = Some(input);
        p.input_tick = self.tick;
        // Camera pitch/FOV ride the periodic snapshot and the transport's small
        // pose event. They are not a world revision: bumping it here made the
        // transport resend the whole state to everyone at its maximum rate.
        Ok(())
    }
    pub fn action(&mut self, actor: i32, action: Action) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let position = self.physics.bodies[p.body].translation();
        if p.role.flying && !matches!(action,Action::RolePrimary|Action::RoleFlight|Action::RoleBroadcast|Action::RoleGoto{..}|Action::RoleFollow{..}|Action::Quest{..}|Action::Expression{..}|Action::Costume{..}) {return Err("land_before_interaction".into());}
        match action {
            Action::RolePrimary => return self.role_primary(actor),
            Action::RoleFlight => return self.role_flight(actor),
            Action::RoleBroadcast => return self.role_broadcast(actor),
            Action::RoleGoto { actor: target } => return self.role_goto(actor, target),
            Action::RoleFollow { actor: target } => return self.role_follow(actor, target),
            Action::Quest { command } => return self.quest_command(actor, command),
            Action::QuestPress { button } => self.quest_press(actor, button)?,
            Action::DrinkTake { drink } => {
                let home = self.map.drinks.get(drink).ok_or("invalid_drink")?;
                if position.distance(self.map.point(*home)) > 2.8 { return Err("out_of_reach".into()); }
                if self.drinks[drink].owner != 0 { return Err("drink_occupied".into()); }
                if self.drinks.iter().any(|d| d.owner == actor) { return Err("already_carrying_drink".into()); }
                self.drinks[drink].owner = actor;
            }
            Action::DrinkSip { drink } => {
                if drink >= self.map.drinks.len() { return Err("invalid_drink".into()); }
                let d = &mut self.drinks[drink];
                if d.owner != actor { return Err("not_drink_owner".into()); }
                if d.sips == 0 { return Err("drink_empty".into()); }
                if d.serial > 0 && self.tick.saturating_sub(d.sip_tick) < TICK_HZ as u64 * 2 { return Err("drink_cooldown".into()); }
                d.sips -= 1; d.sip_tick = self.tick; d.serial += 1;
            }
            Action::DrinkReturn { drink } => {
                let home = self.map.drinks.get(drink).ok_or("invalid_drink")?;
                if self.drinks[drink].owner != actor { return Err("not_drink_owner".into()); }
                if position.distance(self.map.point(*home)) > 2.8 { return Err("out_of_reach".into()); }
                self.drinks[drink] = Drink::default();
            }
            Action::PropGrab { prop, point } => self.prop_grab(actor, prop, point)?,
            Action::PropRelease => self.prop_release(actor)?,
            // Hold distance is not replicated state, so it is not a revision.
            Action::PropDistance { distance } => return self.prop_distance(actor, distance),
            Action::Expression { weights } => {
                if weights[0] != 0 || weights.iter().any(|w| *w > 100) { return Err("invalid_expression".into()); }
                if p.expressions == weights { return Ok(()); }
                self.players.get_mut(&actor).unwrap().expressions = weights;
            }
            Action::Costume { preset } => {
                if preset > MAX_COSTUME_PRESET {
                    return Err("invalid_costume".into());
                }
                if p.costume == preset {
                    return Ok(());
                }
                self.players.get_mut(&actor).unwrap().costume = preset;
            }
            Action::Sit { seat } => {
                if seat >= MAP_SEATS {
                    return Err("invalid_seat".into());
                }
                if p.seat.is_some() || self.activities.berths.contains(&actor) {
                    return Err("already_seated".into());
                }
                if self.seats[seat] != 0 {
                    return Err("seat_occupied".into());
                }
                let target = self.map.point(self.map.seats[seat].position);
                if position.distance(target) > 2.8 {
                    return Err("out_of_reach".into());
                }
                self.seats[seat] = actor;
                let p = self.players.get_mut(&actor).unwrap();
                p.seat = Some(seat);
                p.grab = None;
                self.physics.bodies[p.body]
                    .set_body_type(RigidBodyType::KinematicPositionBased, true);
                self.physics.bodies[p.body].set_translation(target + Vector::Y * 1.4, true);
                self.physics.bodies[p.body].set_linvel(Vector::ZERO, true);
            }
            Action::Stand => {
                let seat = p.seat.ok_or("not_seated")?;
                let target = self.clear_stand(actor, position)?;
                let p = self.players.get_mut(&actor).unwrap();
                p.seat = None;
                self.seats[seat] = 0;
                self.physics.bodies[p.body].set_body_type(RigidBodyType::Dynamic, true);
                self.physics.bodies[p.body].set_translation(target, true);
            }
            Action::Stamp { button } => {
                if button >= 3 {
                    return Err("invalid_button".into());
                }
                if position.distance(self.map.point(self.map.seal_buttons[button])) > 2.8 {
                    return Err("out_of_reach".into());
                }
                if self.activities.post[..3] != [1, 1, 1] {
                    return Err("missing_clues".into());
                }
                if self.stamp < 3 {
                    let correct = [1, 0, 2][self.stamp as usize];
                    self.stamp = if button == correct { self.stamp + 1 } else { 0 };
                }
            }
            Action::Property {
                key,
                expected,
                value,
            } => {
                if key == "StarlightCabaret.loop.direction" && self.quest_voyage() {
                    return Err("voyage_running".into());
                }
                self.activities.intent(
                    &self.map,
                    actor,
                    position - Vector::from_array(self.map.origin),
                    self.tick,
                    &key,
                    &expected,
                    &value,
                )?;
                self.stamp = self.activities.post[3] as u8;
            }
            Action::Board { berth } => {
                if p.seat.is_some() {
                    return Err("already_seated".into());
                }
                self.activities.board(
                    &self.map,
                    actor,
                    position - Vector::from_array(self.map.origin),
                    berth,
                )?;
                let p = self.players.get_mut(&actor).unwrap();
                p.grab = None;
                self.physics.bodies[p.body]
                    .set_body_type(RigidBodyType::KinematicPositionBased, true);
            }
            Action::Disembark => {
                if !self.activities.berths.contains(&actor) {
                    return Err("not_aboard".into());
                }
                let target = self.clear_stand(actor, position)?;
                self.activities.release(actor)?;
                let p = &self.players[&actor];
                self.physics.bodies[p.body].set_body_type(RigidBodyType::Dynamic, true);
                self.physics.bodies[p.body].set_translation(target, true);
            }
        }
        self.activities.post[3] = self.stamp as i32;
        self.revision += 1;
        Ok(())
    }
    fn clear_stand(&self, actor: i32, position: Vector) -> Result<Vector> {
        let p = &self.players[&actor];
        let shape = self.physics.colliders[p.collider].shape();
        for ring in 0..4 {
            for step in 0..16 {
                let a = step as f32 * std::f32::consts::TAU / 16.;
                let r = 1.1 + ring as f32 * 0.4;
                let base = position + Vector::new(a.cos() * r, 2., a.sin() * r);
                let Some((_, distance)) = self.physics.cast_ray(
                    &Ray::new(base, Vector::NEG_Y),
                    5.,
                    true,
                    QueryFilter::default().exclude_collider(p.collider),
                ) else {
                    continue;
                };
                let target = base - Vector::Y * distance + Vector::Y * 0.90;
                let local = target - Vector::from_array(self.map.origin);
                if local.x < self.map.bounds[0] + 0.4
                    || local.x > self.map.bounds[2] - 0.4
                    || local.z < self.map.bounds[1] + 0.4
                    || local.z > self.map.bounds[3] - 0.4
                {
                    continue;
                }
                if self
                    .physics
                    .intersect_shape(
                        Pose::from_translation(target),
                        shape,
                        QueryFilter::default().exclude_collider(p.collider),
                    )
                    .next()
                    .is_none()
                {
                    return Ok(target);
                }
            }
        }
        Err("aisle_occupied".into())
    }
    pub fn step(&mut self) {
        if self.players.is_empty() {
            return;
        }
        self.tick += 1;
        self.activities.step(&self.map, self.tick);
        let age = if self.activities.rail[5] == 0 {
            0.
        } else {
            Activities::clock(self.tick).wrapping_sub(self.activities.rail[5]) as f32 / 1000.
        };
        let t = ((age - 4.5) / 1.4).clamp(0., 1.);
        let shift = 3.05 * t * t * (3. - 2. * t);
        self.physics.bodies[self.gate_body]
            .set_next_kinematic_translation(self.map.point([shift, 1.39, -35.49]));
        let track = Track::new(&self.map);
        let cars = self.car_bodies.iter().enumerate().map(|(i, body)| (*body, Activities::car_at(self.activities.progress, i + 1)));
        for (handle, s) in [(self.engine_body, self.activities.progress), (self.coach_body, self.activities.progress - 5.30)].into_iter().chain(cars) {
            self.physics.bodies[handle].set_next_kinematic_position(Pose::from_parts(
                track.at(s) + Vector::from_array(self.map.origin),
                track.frame(s),
            ));
        }
        // Change the authoritative capsule without moving the player's feet.
        // Expanding under a ceiling is forbidden; client posture cannot override this.
        let posture: Vec<_> = self
            .players
            .iter()
            .map(|(actor, p)| {
                (
                    *actor,
                    p.input.as_ref().is_some_and(|i| i.crouch),
                    p.crouched,
                    p.body,
                    p.collider,
                    p.role.flying || p.seat.is_some() || self.activities.berths.contains(actor),
                )
            })
            .collect();
        for (_actor, wanted, current, body, collider, seated) in posture {
            if seated || wanted == current {
                continue;
            }
            let target = self.physics.bodies[body].translation()
                + Vector::Y * if wanted { -0.35 } else { 0.35 };
            let shape = SharedShape::capsule_y(if wanted { 0.20 } else { 0.55 }, 0.30);
            // Only the newly occupied head/upper-body volume is tested.
            // The full standing capsule would report its existing floor contact.
            let head = SharedShape::capsule_y(0.20, 0.30);
            if !wanted
                && self
                    .physics
                    .intersect_shape(
                        Pose::from_translation(
                            self.physics.bodies[body].translation() + Vector::Y * 0.70,
                        ),
                        head.as_ref(),
                        QueryFilter::default().exclude_collider(collider),
                    )
                    .next()
                    .is_some()
            {
                continue;
            }
            self.physics.colliders[collider].set_shape(shape);
            self.physics.bodies[body].set_translation(target, true);
            self.players.get_mut(&_actor).unwrap().crouched = wanted;
            self.revision += 1;
        }
        let mut held_props = [false; MAX_PROPS];
        for p in self.players.values() {
            if let Some(grab) = &p.grab {
                held_props[grab.prop] = true;
            }
        }
        // Where everybody is, for operators keeping station behind a player.
        let stations: Vec<(i32, Vector, f32, Option<usize>)> = self
            .players
            .iter()
            .map(|(actor, p)| (*actor, self.physics.bodies[p.body].translation(), p.input.as_ref().map_or(0., |i| i.yaw), p.wing))
            .collect();
        for (actor, p) in self.players.iter_mut() {
            // Consumed every step, so a press made while seated, riding or
            // flying cannot fire later.
            let jump = std::mem::take(&mut p.jump_pending);
            p.stride = None;
            if p.role.flying && p.role.follow != 0 {
                if let Some((_, at, yaw, wing)) = stations.iter().find(|s| s.0 == p.role.follow) {
                    // Two metres behind and a little above the followed player's heading.
                    let behind = Rotation::from_rotation_y(yaw.to_radians()) * Vector::new(0., 0., -2.);
                    if p.wing != *wing {
                        p.wing = *wing;
                        p.warp = p.warp.wrapping_add(1);
                    }
                    self.physics.bodies[p.body].set_next_kinematic_translation(*at + behind + Vector::Y * 0.9);
                    p.motor = Default::default();
                    continue;
                }
                p.role.follow = 0;
            }
            if p.role.flying {
                let rb = &mut self.physics.bodies[p.body];
                let v = if self.tick.saturating_sub(p.input_tick) <= 9 { p.input.as_ref().map(|i| Vector::new(i.direction[0],i.vertical,i.direction[1]).clamp_length_max(1.) * 6.).unwrap_or(Vector::ZERO) } else { Vector::ZERO };
                let mut pos = rb.translation() + v / TICK_HZ as f32;
                pos.y = pos.y.clamp(self.map.origin[1]+0.9,self.map.origin[1]+65.);
                rb.set_next_kinematic_translation(pos);
                p.motor = Default::default();
                continue;
            }
            if let Some(berth) = self.activities.berths.iter().position(|a| a == actor) {
                p.motor=Default::default();
                let (pos, _) = self.activities.rider(&self.map, berth);
                self.physics.bodies[p.body]
                    .set_next_kinematic_translation(pos + Vector::from_array(self.map.origin));
                continue;
            }
            if p.seat.is_some() {
                p.motor=Default::default();
                self.physics.bodies[p.body].set_linvel(Vector::ZERO, true);
                continue;
            }
            let fresh = self.tick.saturating_sub(p.input_tick) <= 9;
            let direction = if fresh {
                p.input.as_ref().map(|i| i.direction).unwrap_or([0., 0.])
            } else {
                [0., 0.]
            };
            let mut velocity = self.physics.bodies[p.body].linvel();
            p.stride = Some((self.physics.bodies[p.body].translation(), p.warp));
            let delta=p.motor.advance(direction,p.crouched,fresh&&p.input.as_ref().is_some_and(|i|i.sprint),1./TICK_HZ as f32);
            velocity.x=delta[0]*TICK_HZ as f32;
            velocity.z=delta[1]*TICK_HZ as f32;
            if fresh && jump {
                let origin = self.physics.bodies[p.body].translation();
                let ground = self.physics.cast_ray(
                    &Ray::new(origin, Vector::NEG_Y),
                    if p.crouched { 0.60 } else { 0.95 },
                    true,
                    QueryFilter::default().exclude_collider(p.collider),
                );
                // A prop is ground only while nobody holds it and it is not
                // itself falling. A held one can be flown up under the feet
                // faster than the player drops, which made every press an
                // air jump.
                if ground.is_some_and(|(collider, _)| {
                    self.props.iter().position(|prop| prop.collider == collider).is_none_or(|index| {
                        !held_props[index]
                            && self.physics.bodies[self.props[index].body].linvel().y.abs() < 1.
                    })
                }) {
                    velocity.y = 5.;
                    // Whatever a jump is taken from is footing (the top of a rail is under the
                    // feet for one step only, too briefly for the probe after the solver to see it).
                    p.footing = Some((origin.y - if p.crouched { 0.50 } else { 0.85 }, p.warp));
                }
            }
            self.physics.bodies[p.body].set_linvel(velocity, true);
        }
        self.props_hold();
        #[cfg(test)]
        if let Some(v) = self.envelope_shove.take() {
            for p in self.players.values() {
                self.physics.bodies[p.body].set_linvel(v, true);
            }
        }
        self.physics.step();
        self.props_settle();
        self.quest_step();
        // Things that hold nobody up for the purposes of the envelope: a prop in somebody's hands
        // and a flying camera operator.
        let mut airy: Vec<ColliderHandle> = self.players.values().filter(|p| p.role.flying).map(|p| p.collider).collect();
        airy.extend(self.props.iter().enumerate().filter(|(i, _)| held_props[*i]).map(|(_, prop)| prop.collider));
        let tick = self.tick;
        let everyone: Vec<(i32, Vector)> = self.players.iter().map(|(a, p)| (*a, self.physics.bodies[p.body].translation())).collect();
        for (actor, p) in self.players.iter_mut() {
            p.applied_seq = p.last_seq;
            // The movement envelope. Positions are the server's own (a client sends where it wants to
            // go, never where it is), so this is not a check of client claims: it is the rule that
            // holds whatever the solver, a prop or a moving body did to a player this step. On foot,
            // one step covers no more ground than ENVELOPE_SPEED allows, and the feet never get more
            // than ENVELOPE_RISE above the last place something held them up.
            let mut tripped = None;
            match p.stride.take() {
                // Put somewhere else by the server during this step (a room starting or ending, a wrong
                // tile, a ball field): that is not movement, and wherever it was is the new footing.
                Some((_, warp)) if warp != p.warp => p.footing = None,
                Some((before, _)) => {
                    let after = self.physics.bodies[p.body].translation();
                    let (mut kept, fast) = envelope_stride(before, after);
                    if fast {
                        tripped = Some("speed");
                    }
                    let half = if p.crouched { 0.50 } else { 0.85 };
                    let feet = kept.y - half;
                    let probe = SharedShape::ball(0.27);
                    let held_up = self
                        .physics
                        .intersect_shape(
                            Pose::from_translation(Vector::new(kept.x, feet + 0.27 - 0.08, kept.z)),
                            probe.as_ref(),
                            QueryFilter::default().exclude_collider(p.collider).exclude_sensors(),
                        )
                        .any(|(collider, _)| !airy.contains(&collider));
                    match p.footing {
                        Some((_, warp)) if warp == p.warp && !held_up => {
                            let floor = p.footing.unwrap().0;
                            if feet > floor + ENVELOPE_RISE {
                                kept.y = floor + ENVELOPE_RISE + half;
                                let rb = &mut self.physics.bodies[p.body];
                                let v = rb.linvel();
                                if v.y > 0. {
                                    rb.set_linvel(Vector::new(v.x, 0., v.z), true);
                                }
                                tripped = Some("rise");
                            }
                        }
                        // Standing on something, just teleported, or first step on foot: this is the new footing.
                        _ => p.footing = Some((feet, p.warp)),
                    }
                    if tripped.is_some() {
                        self.physics.bodies[p.body].set_translation(kept, true);
                    }
                }
                // Seated, riding or flying: wherever they get off is where they stand.
                None => p.footing = None,
            }
            if let Some(kind) = tripped {
                self.envelope_trips[usize::from(kind == "rise")] += 1;
                if tick >= p.envelope_logged + 5 * TICK_HZ as u64 || p.envelope_logged == 0 {
                    p.envelope_logged = tick.max(1);
                    let at = self.physics.bodies[p.body].translation();
                    let near = everyone.iter().filter(|(a, _)| a != actor).map(|(a, q)| (*a, (*q - at).length(), q.y - at.y)).min_by(|a, b| a.1.total_cmp(&b.1));
                    eprintln!("movement_envelope: room {} actor {actor} {kind} at tick {tick} position {:.2} {:.2} {:.2} footing {:?} nearest {:?}", self.room, at.x, at.y, at.z, p.footing.map(|f| f.0), near);
                }
            }
            let rb = &mut self.physics.bodies[p.body];
            let mut pos = rb.translation();
            let origin = self.map.origin;
            // A player is in the estate or in the wing, never between them.
            let wing = p.wing.and_then(|room| self.map.quest.as_ref().map(|q| (q, room)));
            if !pos.is_finite() || pos.y < origin[1] - 15. {
                pos = match wing {
                    Some((quest, room)) => self.map.point(quest.rooms[room].spawns[0]),
                    None => self.map.point(self.map.arrivals[p.arrival]) + Vector::Y * 0.4,
                };
                rb.set_linvel(Vector::ZERO, true);
                p.footing = None;
            }
            let bounds = wing.map_or(self.map.bounds, |(quest, _)| quest.bounds);
            pos.x = pos.x.clamp(origin[0] + bounds[0] + 0.3, origin[0] + bounds[2] - 0.3);
            pos.z = pos.z.clamp(origin[2] + bounds[1] + 0.3, origin[2] + bounds[3] - 0.3);
            if let Some(seat) = p.seat {
                pos = self.map.point(self.map.seats[seat].position) + Vector::Y * 1.4;
            }
            rb.set_translation(pos, true);
        }
    }
    pub fn snapshot(&self) -> Value {
        json!({"protocol":PROTOCOL,"authority":"native_server","room":self.room,"epoch":self.epoch,"tick":self.tick,"revision":self.revision,"open":self.open,"capacity":HUMAN_LIMIT,"paused_empty":self.players.is_empty(),"map":{"name":self.map.name,"sha256":self.map.glb_sha256,"source_commit":self.map.source_commit,"origin":self.map.origin,"bounds":self.map.bounds},"players":self.players.iter().map(|(actor,p)|json!({"actor":actor,"name":p.name,"costume":p.costume,"role":p.role,"pitch":p.input.as_ref().map_or(0.,|i|i.pitch),"fov":p.input.as_ref().map_or(75.,|i|if i.fov==0.{75.}else{i.fov}),"expressions":p.expressions,"position":self.physics.bodies[p.body].translation().to_array(),"velocity":self.physics.bodies[p.body].linvel().to_array(),"yaw":p.input.as_ref().map_or(0.,|i|i.yaw),"ack":p.applied_seq,"motor":p.motor.state,"crouched":p.crouched,"riding":self.activities.berths.contains(actor),"grab":p.grab.as_ref().map(|g|g.prop),"wing":p.wing,"warp":p.warp,"gain":p.gain,"removed":p.removed,"seat":p.seat})).collect::<Vec<_>>(),"stage_roles":{"broadcast":self.broadcast,"microphone":self.microphone_owner,"dj_position":self.map.point(DJ_POSITION).to_array()},"drinks":&self.drinks[..self.map.drinks.len()],"props":self.props_snapshot(),"quest":self.quest_snapshot(),"seats":&self.seats[..],"stamp":self.stamp,"properties":self.activities.properties(self.tick),"implemented":["native_capsule_physics","movement","seats","post_stamp","gifts","festival","midnight_post","encore","winterglass_line","train"],"unsupported":["base_repo_campaign","ragdoll","enemies","item_grabbing"]})
    }
}

#[cfg(test)]
mod terrain_regression {
    use super::*;
    #[test]
    fn authored_stage_ramp_and_road_are_real_collision_surfaces() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let room = Room::new("geometry".into(), map.clone(), 1).unwrap();
        let surfaces: Vec<_> = room
            .physics
            .colliders
            .iter()
            .filter(|(_, c)| c.shape().as_trimesh().is_some())
            .collect();
        assert_eq!(surfaces.len(), 3);
        for ((_, collider), mesh) in surfaces.iter().zip(&map.meshes) {
            let indices = *mesh
                .triangles
                .iter()
                .find(|t| {
                    let a = Vector::from_array(mesh.vertices[t[0] as usize]);
                    let b = Vector::from_array(mesh.vertices[t[1] as usize]);
                    let c = Vector::from_array(mesh.vertices[t[2] as usize]);
                    let n = (b - a).cross(c - a);
                    n.length() > 0.01 && n.y / n.length() > 0.7
                })
                .expect("walkable upward-facing triangle");
            let mut center = Vector::ZERO;
            for i in indices {
                center += map.point(mesh.vertices[i as usize]) / 3.;
            }
            let distance = collider
                .shape()
                .cast_ray(
                    collider.position(),
                    &Ray::new(center + Vector::Y * 2., Vector::NEG_Y),
                    4.,
                    true,
                )
                .expect(&mesh.name);
            assert!(
                (0. ..=2.02).contains(&distance),
                "{} contact at {distance}",
                mesh.name
            );
        }
    }
}

#[cfg(test)]
mod posture_regression {
    use super::*;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("posture".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        for _ in 0..45 {
            r.step();
        }
        r
    }
    #[test]
    fn crouch_preserves_feet_and_stand_is_possible() {
        let mut r = room();
        let before = r.physics.bodies[r.players[&1].body].translation().y - 0.85;
        r.input(
            1,
            Input {
                seq: 1,
                crouch: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        assert_eq!(r.snapshot()["players"][0]["crouched"], true);
        let feet = r.physics.bodies[r.players[&1].body].translation().y - 0.50;
        assert!((feet - before).abs() < 0.08);
        r.input(
            1,
            Input {
                seq: 2,
                crouch: false,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        assert_eq!(r.snapshot()["players"][0]["crouched"], false);
    }
    #[test]
    fn cannot_expand_capsule_through_low_ceiling() {
        let mut r = room();
        r.input(
            1,
            Input {
                seq: 1,
                crouch: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        let pos = r.physics.bodies[r.players[&1].body].translation();
        r.physics.colliders.insert(
            ColliderBuilder::cuboid(2., 0.1, 2.)
                .translation(pos + Vector::Y * 0.9)
                .build(),
        );
        r.step(); // Publish the inserted ceiling into Rapier broad phase.
        r.input(
            1,
            Input {
                seq: 2,
                crouch: false,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        assert_eq!(r.snapshot()["players"][0]["crouched"], true);
    }
    #[test]
    fn ack_refers_to_applied_input_and_sprint_is_server_bounded() {
        let mut r = room();
        r.input(
            1,
            Input {
                seq: 1,
                direction: [1., 0.],
                sprint: true,
                ..Default::default()
            },
        )
        .unwrap();
        assert_eq!(r.snapshot()["players"][0]["ack"], 0);
        r.step();
        assert_eq!(r.snapshot()["players"][0]["ack"], 1);
        let speed = r.snapshot()["players"][0]["velocity"][0].as_f64().unwrap();
        assert!(speed >= 0.0 && speed < 1.0, "sprint must accelerate, not jump to5m/s: {speed}");
        for seq in 2..32 {r.input(1,Input{seq,direction:[1.,0.],sprint:true,..Default::default()}).unwrap();r.step();}
        let cruising=r.snapshot()["players"][0]["velocity"][0].as_f64().unwrap();
        assert!(cruising>4.5&&cruising<=5.01,"server sprint reaches bounded5m/s: {cruising}");
        r.input(
            1,
            Input {
                seq: 32,
                direction: [1., 0.],
                crouch: true,
                sprint: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        for seq in 33..63 {r.input(1,Input{seq,direction:[1.,0.],crouch:true,..Default::default()}).unwrap();r.step();}
        assert!(r.snapshot()["players"][0]["velocity"][0].as_f64().unwrap() <= 1.01);
    }
}

#[cfg(test)]
mod late_join_regression {
    use super::*;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("late-join".into(), map, 1).unwrap();
        r.open = true;
        r
    }
    fn move_to_arrival(r: &mut Room, actor: i32, slot: usize) {
        let pos = r.map.point(r.map.arrivals[slot]) + Vector::Y * 0.3;
        let body = &mut r.physics.bodies[r.players[&actor].body];
        body.set_translation(pos, true);
        body.set_linvel(Vector::ZERO, true);
    }
    #[test]
    fn late_join_does_not_push_incumbent_at_unused_arrival() {
        let mut r = room();
        r.join(1, "incumbent".into()).unwrap();
        move_to_arrival(&mut r, 1, 1);
        for _ in 0..90 { r.step(); }
        let before = r.physics.bodies[r.players[&1].body].translation();
        r.join(2, "late".into()).unwrap();
        for _ in 0..180 {
            r.step();
            let delta = r.physics.bodies[r.players[&1].body].translation() - before;
            assert!(delta.length() < 0.02, "late join displaced incumbent by {delta:?}");
        }
    }
    #[test]
    fn can_reuse_clear_reserved_arrival_when_unused_anchor_is_occupied() {
        let mut r = room();
        for actor in 1..HUMAN_LIMIT as i32 { r.join(actor, "human".into()).unwrap(); }
        move_to_arrival(&mut r, 1, HUMAN_LIMIT - 1);
        r.join(HUMAN_LIMIT as i32, "late".into()).unwrap();
        assert_eq!(r.players[&(HUMAN_LIMIT as i32)].arrival, 0);
    }
    #[test]
    fn no_clear_arrival_rejects_join_without_moving_existing_players() {
        let mut r = room();
        r.join(1, "incumbent".into()).unwrap();
        // Collapse the fixture's spawn anchors to model every anchor being blocked.
        let anchor = r.map.arrivals[0];
        Arc::make_mut(&mut r.map).arrivals.fill(anchor);
        let before = r.physics.bodies[r.players[&1].body].translation();
        assert!(r.join(2, "late".into()).is_err());
        assert_eq!(r.len(), 1);
        assert_eq!(r.physics.bodies[r.players[&1].body].translation(), before);
    }
}

#[cfg(test)]
mod envelope_regression {
    use super::*;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("envelope".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "human".into()).unwrap();
        for _ in 0..45 {
            r.step();
        }
        r
    }
    fn feet(r: &Room) -> f32 {
        let p = &r.players[&1];
        r.physics.bodies[p.body].translation().y - if p.crouched { 0.5 } else { 0.85 }
    }
    #[test]
    fn a_body_thrown_upward_by_anything_is_held_within_a_jump_of_its_footing() {
        // Not something a client can ask for: the solver, a prop or a bug gives a walking body
        // forty metres a second straight up. Unchecked that is an eighty-metre flight.
        let mut r = room();
        let floor = feet(&r);
        let body = r.players[&1].body;
        r.physics.bodies[body].set_linvel(Vector::new(0., 40., 0.), true);
        let mut highest = floor;
        for _ in 0..120 {
            r.step();
            highest = highest.max(feet(&r));
        }
        assert!(highest - floor > 1.0, "the fixture must actually be thrown: {:.2}", highest - floor);
        assert!(highest - floor <= ENVELOPE_RISE + 0.01, "rose {:.2} m", highest - floor);
        assert!(r.envelope_trips[1] > 0);
        assert!((feet(&r) - floor).abs() < 0.05, "and comes back down: {:.2}", feet(&r) - floor);
        // Thrown again and again it still goes nowhere, and afterwards an honest jump is untouched.
        for _ in 0..10 {
            r.physics.bodies[body].set_linvel(Vector::new(0., 40., 0.), true);
            for _ in 0..3 {
                r.step();
                assert!(feet(&r) - floor <= ENVELOPE_RISE + 0.01);
            }
        }
        for _ in 0..90 {
            r.step();
        }
        let trips = r.envelope_trips;
        let mut apex = floor;
        for seq in 1..=60 {
            r.input(1, Input { seq, jump: seq < 3, ..Default::default() }).unwrap();
            r.step();
            apex = apex.max(feet(&r));
        }
        assert!(apex - floor > 1.2 && apex - floor < 1.32, "an ordinary jump is {:.2} m", apex - floor);
        assert_eq!(r.envelope_trips, trips, "an ordinary jump must not reach the envelope");
    }
    #[test]
    fn a_body_displaced_sideways_in_one_step_keeps_only_a_stride_of_it() {
        // The same from the side: something moves a walking body four metres within one step.
        let mut r = room();
        let body = r.players[&1].body;
        let before = r.physics.bodies[body].translation();
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        // Between the motor and the solver, as a collision response would.
        r.envelope_shove = Some(Vector::new(120., 0., 0.));
        r.step();
        let after = r.physics.bodies[body].translation();
        assert!((after.x - before.x - ENVELOPE_SPEED / TICK_HZ as f32).abs() < 0.02, "moved {:.2} m in one step", after.x - before.x);
        assert!(r.envelope_trips[0] > 0);
    }
    #[test]
    fn restless_guests_dropped_all_over_the_estate_never_reach_the_envelope() {
        // The other half of the rule: it must never touch honest play. Twelve guests run, jump
        // and crouch toward random places for ten minutes, and every twenty seconds each is set
        // down somewhere new anywhere inside the estate's bounds (roofs, the stage, stairs, snow
        // slopes, the platforms and the line included), three times over with different dice.
        for seed in [2026u64, 7, 99] {
            let mut r = room();
            for actor in 2..=12 {
                r.join(actor, format!("guest{actor}")).unwrap();
            }
            let mut dice = seed;
            let mut next = move || {
                dice = dice.wrapping_mul(6364136223846793005).wrapping_add(1442695040888963407);
                ((dice >> 40) as f32) / (1u64 << 24) as f32
            };
            let (origin, bounds) = (r.map.origin, r.map.bounds);
            let mut goals = vec![[0f32; 2]; 13];
            let mut cells = std::collections::BTreeSet::new();
            for step in 0..18000u32 {
                for actor in 1..=12i32 {
                    let mut spot = || [origin[0] + bounds[0] + 1. + next() * (bounds[2] - bounds[0] - 2.), origin[2] + bounds[1] + 1. + next() * (bounds[3] - bounds[1] - 2.)];
                    if step % 600 == (actor as u32 * 47) % 600 {
                        let [x, z] = spot();
                        r.warp(actor, Vector::new(x, origin[1] + 9., z), None);
                    }
                    if step % 150 == (actor as u32 * 13) % 150 {
                        goals[actor as usize] = spot();
                    }
                    let me = r.physics.bodies[r.players[&actor].body].translation();
                    let to = Vector::new(goals[actor as usize][0] - me.x, 0., goals[actor as usize][1] - me.z);
                    let heading = if to.length() > 0.3 { to.normalize() } else { Vector::ZERO };
                    cells.insert(((me.x / 8.).floor() as i32, (me.z / 8.).floor() as i32));
                    r.input(actor, Input { seq: step + 1, direction: [heading.x, heading.z], sprint: next() < 0.7, jump: next() < 0.15, crouch: next() < 0.05, ..Default::default() }).unwrap();
                }
                r.step();
            }
            assert!(cells.len() >= 100, "the guests must really have been all over the estate: {} eight-metre cells", cells.len());
            // Being set down from the sky can leave a body inside a roof for a step, and the solver
            // throwing it out sideways is exactly what the stride limit is for. Rising is never that.
            assert_eq!(r.envelope_trips[1], 0, "honest play reached the rise limit (dice {seed})");
            assert!(r.envelope_trips[0] <= 3, "the stride limit held somebody {} times (dice {seed})", r.envelope_trips[0]);
        }
    }
    #[test]
    fn standing_in_front_of_the_express_is_a_shove_not_a_flight() {
        // The fastest thing that can push a walking body. Somebody stands on the line, three
        // places along it, while the train makes its round trip.
        let mut r = room();
        r.join(2, "second".into()).unwrap();
        r.join(3, "third".into()).unwrap();
        let track = Track::new(&r.map);
        let origin = Vector::from_array(r.map.origin);
        let mut floors = Vec::new();
        for (actor, s) in [(1, 25.), (2, 90.), (3, track.south + 40.)] {
            let body = r.players[&actor].body;
            r.physics.bodies[body].set_translation(track.at(s) + origin + Vector::Y * 1.2, true);
        }
        for _ in 0..60 {
            r.step();
        }
        for actor in 1..=3 {
            floors.push(r.physics.bodies[r.players[&actor].body].translation());
        }
        r.activities.direction = -2;
        let (mut fastest, mut highest, mut moved) = (0f32, 0f32, 0f32);
        for tick in 0..6000 {
            let before: Vec<Vector> = (1..=3).map(|a| r.physics.bodies[r.players[&a].body].translation()).collect();
            r.step();
            for actor in 1..=3usize {
                let now = r.physics.bodies[r.players[&(actor as i32)].body].translation();
                let step = Vector::new(now.x - before[actor - 1].x, 0., now.z - before[actor - 1].z).length() * TICK_HZ as f32;
                fastest = fastest.max(step);
                highest = highest.max(now.y - floors[actor - 1].y);
                moved = moved.max((now - floors[actor - 1]).length());
            }
            if tick > 600 && r.activities.speed == 0. && r.activities.direction == 1 {
                break;
            }
        }
        assert!(moved > 0.5, "the train must really have met somebody: {moved:.2} m");
        assert!(fastest <= ENVELOPE_SPEED + 0.01, "shoved at {fastest:.2} m/s");
        assert!(highest < 4.5, "carried {highest:.2} m up");
        assert_eq!(r.envelope_trips[1], 0, "a shove is not a rise");
        eprintln!("express shove: fastest {fastest:.2} m/s, highest {highest:.2} m, furthest {moved:.2} m, envelope trips {:?}", r.envelope_trips);
    }
    #[test]
    fn an_operator_coming_down_from_the_sky_is_not_a_violation() {
        let mut r = room();
        let floor = feet(&r);
        r.set_role(1, StageRole::Operator).unwrap();
        r.action(1, Action::RoleFlight).unwrap();
        for seq in 1..=90 {
            r.input(1, Input { seq, vertical: 1., direction: [1., 0.], ..Default::default() }).unwrap();
            r.step();
        }
        assert!(feet(&r) - floor > 10., "the operator must have flown up: {:.1}", feet(&r) - floor);
        r.action(1, Action::RoleFlight).unwrap();
        for _ in 0..90 {
            r.step();
        }
        assert!((feet(&r) - floor).abs() < 0.3, "landed where the flight began: {:.2}", feet(&r) - floor);
        // Losing the role in the air does not leave a walking body up there either.
        r.action(1, Action::RoleFlight).unwrap();
        for seq in 91..=150 {
            r.input(1, Input { seq, vertical: 1., ..Default::default() }).unwrap();
            r.step();
        }
        r.set_role(1, StageRole::Guest).unwrap();
        for _ in 0..120 {
            r.step();
        }
        assert!((feet(&r) - floor).abs() < 0.3, "a revoked operator is on the ground: {:.2}", feet(&r) - floor);
        assert_eq!(r.envelope_trips, [0; 2]);
    }
}

include!("stage_roles.rs");
include!("props.rs");
include!("quest.rs");

#[cfg(test)]
mod grounds_survey {
    use super::*;
    /// Wherever somebody on foot can get to from the hall, there is something to stand on. (Before the
    /// inner snowfield was added to the map there were 864 places to step off into nothing: the gardens
    /// beside the hall, west of the courtyard and south of the station.) Run with --nocapture for the plan.
    /// Cells are a quarter of a metre; a cell can be walked if a ray from head height finds something
    /// to stand on no higher than a step.
    #[test]
    fn nobody_can_walk_off_the_ground() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let room = Room::new("survey".into(), map.clone(), 1).unwrap();
        let b = map.bounds;
        const CELL: f32 = 0.25;
        let (w, h) = (((b[2] - b[0]) / CELL) as usize + 1, ((b[3] - b[1]) / CELL) as usize + 1);
        // 0 hole, 1 walkable, 2 blocked
        let mut kind = vec![0u8; w * h];
        for j in 0..h {
            for i in 0..w {
                let (x, z) = (b[0] + i as f32 * CELL, b[1] + j as f32 * CELL);
                let from = map.point([x, 1.9, z]);
                let mut best = f32::MAX;
                for (_, collider) in room.physics.colliders.iter() {
                    if let Some(t) = collider.shape().cast_ray(collider.position(), &Ray::new(from, Vector::NEG_Y), 30., true) {
                        best = best.min(t);
                    }
                }
                kind[j * w + i] = if best == f32::MAX { 0 } else if 1.9 - best > 0.45 { 2 } else { 1 };
            }
        }
        // Flood from the first arrival anchor, through walkable cells; a body is 0.3 m wide, so a cell
        // next to a blocked one is not entered.
        let start = map.arrivals[0];
        let at = |x: f32, z: f32| (((x - b[0]) / CELL).round() as usize, ((z - b[1]) / CELL).round() as usize);
        let mut seen = vec![false; w * h];
        let mut queue = std::collections::VecDeque::new();
        let (si, sj) = at(start[0], start[2]);
        seen[sj * w + si] = true;
        queue.push_back((si, sj));
        let near_block = |i: usize, j: usize| {
            for dj in -1i32..=1 {
                for di in -1i32..=1 {
                    let (ni, nj) = (i as i32 + di, j as i32 + dj);
                    if ni >= 0 && nj >= 0 && (ni as usize) < w && (nj as usize) < h && kind[nj as usize * w + ni as usize] == 2 {
                        return true;
                    }
                }
            }
            false
        };
        let mut edges: Vec<(usize, usize)> = Vec::new();
        while let Some((i, j)) = queue.pop_front() {
            for (di, dj) in [(1i32, 0i32), (-1, 0), (0, 1), (0, -1)] {
                let (ni, nj) = (i as i32 + di, j as i32 + dj);
                if ni < 0 || nj < 0 || ni as usize >= w || nj as usize >= h {
                    continue;
                }
                let (ni, nj) = (ni as usize, nj as usize);
                if seen[nj * w + ni] {
                    continue;
                }
                match kind[nj * w + ni] {
                    1 if !near_block(ni, nj) => {
                        seen[nj * w + ni] = true;
                        queue.push_back((ni, nj));
                    }
                    0 => {
                        seen[nj * w + ni] = true;
                        edges.push((ni, nj));
                    }
                    _ => {}
                }
            }
        }
        // One character a metre: R reachable ground, ! a hole one can step into, . ground one cannot reach, # blocked, space hole out of reach.
        println!("x from {} to {}", b[0], b[2]);
        let mut j = h as i32 - 1;
        while j >= 0 {
            let mut line = String::new();
            let mut i = 0;
            while i < w {
                let mut c = ' ';
                for dj in 0..4 {
                    for di in 0..4 {
                        let (ci, cj) = (i + di, (j - dj).max(0) as usize);
                        if ci >= w {
                            continue;
                        }
                        let k = kind[cj * w + ci];
                        let s = seen[cj * w + ci];
                        let here = if k == 0 && s { '!' } else if k == 1 && s { 'R' } else if k == 2 { '#' } else if k == 1 { '.' } else { ' ' };
                        let rank = |c: char| match c { '!' => 5, 'R' => 4, '#' => 3, '.' => 2, _ => 1 };
                        if rank(here) > rank(c) {
                            c = here;
                        }
                    }
                }
                line.push(c);
                i += 4;
            }
            println!("{:>5.0} {line}", b[1] + j as f32 * CELL);
            j -= 4;
        }
        println!("{} places where a walker steps off the ground", edges.len());
        assert!(edges.is_empty(), "{} places inside the walkable bounds have no ground, the first at cell {:?}", edges.len(), edges.first());
    }
}
