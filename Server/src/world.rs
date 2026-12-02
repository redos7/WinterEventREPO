use crate::{
    HUMAN_LIMIT, PROTOCOL, TICK_HZ,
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
    pub fn read(bytes: &[u8]) -> Result<Self> {
        if bytes.len() > 16 * 1024 * 1024 {
            return Err("map_too_large".into());
        }
        let m: Self = serde_json::from_slice(bytes).map_err(|e| e.to_string())?;
        if m.schema != 1
            || m.arrivals.len() != HUMAN_LIMIT
            || m.seats.len() != HUMAN_LIMIT
            || m.post_clues.len() != 3
            || m.festival_stations.len() != 3
            || m.rail_stations.len() != 6
            || m.tables.len() != 12
            || (!m.drinks.is_empty() && m.drinks.len() != HUMAN_LIMIT)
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
}
pub struct Room {
    pub room: String,
    pub open: bool,
    pub tick: u64,
    pub revision: u64,
    pub epoch: u64,
    pub map: Arc<Map>,
    physics: PhysicsWorld,
    players: BTreeMap<i32, Player>,
    seats: [i32; HUMAN_LIMIT],
    drinks: [Drink; HUMAN_LIMIT],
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
            players: BTreeMap::new(),
            seats: [0; HUMAN_LIMIT],
            drinks: [Drink::default(); HUMAN_LIMIT],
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
        Ok(r)
    }
    pub fn saved(&self) -> SavedRoom {
        SavedRoom {
            room: self.room.clone(),
            open: self.open,
            stamp: self.stamp,
            tick: self.tick,
            activities: self.activities.clone(),
        }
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
        let slot = (0..HUMAN_LIMIT)
            .find(|i| self.players.values().all(|p| p.arrival != *i) && clear(*i))
            // A previously assigned anchor is usable once its guest has moved.
            .or_else(|| (0..HUMAN_LIMIT).find(|i| clear(*i)))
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
                grab: None,
                wing: None,
                warp: 0,
                seat: None,
                arrival: slot,
            },
        );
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
        self.quest_leave(actor);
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
                if seat >= HUMAN_LIMIT {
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
                }
            }
            self.physics.bodies[p.body].set_linvel(velocity, true);
        }
        self.props_hold();
        self.physics.step();
        self.props_settle();
        self.quest_step();
        for p in self.players.values_mut() {
            p.applied_seq = p.last_seq;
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
        json!({"protocol":PROTOCOL,"authority":"native_server","room":self.room,"epoch":self.epoch,"tick":self.tick,"revision":self.revision,"open":self.open,"capacity":HUMAN_LIMIT,"paused_empty":self.players.is_empty(),"map":{"name":self.map.name,"sha256":self.map.glb_sha256,"source_commit":self.map.source_commit,"origin":self.map.origin,"bounds":self.map.bounds},"players":self.players.iter().map(|(actor,p)|json!({"actor":actor,"name":p.name,"costume":p.costume,"role":p.role,"pitch":p.input.as_ref().map_or(0.,|i|i.pitch),"fov":p.input.as_ref().map_or(75.,|i|if i.fov==0.{75.}else{i.fov}),"expressions":p.expressions,"position":self.physics.bodies[p.body].translation().to_array(),"velocity":self.physics.bodies[p.body].linvel().to_array(),"yaw":p.input.as_ref().map_or(0.,|i|i.yaw),"ack":p.applied_seq,"motor":p.motor.state,"crouched":p.crouched,"riding":self.activities.berths.contains(actor),"grab":p.grab.as_ref().map(|g|g.prop),"wing":p.wing,"warp":p.warp,"seat":p.seat})).collect::<Vec<_>>(),"stage_roles":{"broadcast":self.broadcast,"microphone":self.microphone_owner,"dj_position":self.map.point(DJ_POSITION).to_array()},"drinks":&self.drinks[..self.map.drinks.len()],"props":self.props_snapshot(),"quest":self.quest_snapshot(),"seats":self.seats,"stamp":self.stamp,"properties":self.activities.properties(self.tick),"implemented":["native_capsule_physics","movement","seats","post_stamp","gifts","festival","midnight_post","encore","winterglass_line","train"],"unsupported":["base_repo_campaign","ragdoll","enemies","item_grabbing"]})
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

include!("stage_roles.rs");
include!("props.rs");
include!("quest.rs");
