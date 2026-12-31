use crate::{
    HUMAN_LIMIT, MAP_SEATS, MAX_SEATS, PROTOCOL, TICK_HZ,
    activities::{Activities, Track, photobooth},
};
use crate::physics::*;
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{collections::BTreeMap, sync::Arc};

// ID 0 is the native appearance sent by older clients. IDs 11–28 require a staff role.
const GRINCH_PRESET: u8 = 61;
// Дед Мороз and Снегурочка (Mod/HostFrost.cs): any guest may have them on.
const MOROZ_PRESET: u8 = 62;
const MAIDEN_PRESET: u8 = 63;
/// The bartender's two: black waistcoat, wine red waistcoat (bar.rs).
const BARTENDER_BLACK: u8 = 64;
const BARTENDER_WINE: u8 = 65;
const MAX_COSTUME_PRESET: u8 = BARTENDER_WINE;
/// The avatar's colour parts (the game's SemiFunc.CosmeticType has 33); room to grow.
const MAX_COLOR_PARTS: usize = 48;

type Result<T> = std::result::Result<T, String>;
#[derive(Clone, Debug, Deserialize)]
pub struct BoxDef {
    /// What it is in the authoring (a table, the stall's counter: tidy.rs knows what one sets a cup down on).
    #[serde(default)]
    pub name: String,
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
/// A sheet of ice, in the map's own measure: its outline seen from above (x, z), at a height.
#[derive(Clone, Debug, Deserialize)]
pub struct IceDef {
    pub outline: Vec<[f32; 2]>,
    /// Feet between these two heights are on it.
    pub level: [f32; 2],
}
#[derive(Clone, Deserialize)]
pub struct MeshDef {
    pub name: String,
    pub vertices: Vec<[f32; 3]>,
    pub triangles: Vec<[u32; 3]>,
    /// Snow one packs a snowball on and a lump grows on (the drifts and the embankment of
    /// Authoring/snow_grounds.py, whatever height they stand at; see snow.rs).
    #[serde(default)]
    pub snow: bool,
}
#[derive(Clone, Deserialize)]
pub struct MoonLine {
    #[serde(default)]
    pub ride: Option<MidnightTrack>,
    pub lever: [f32; 3],
    pub bell: [f32; 3],
    pub wall: [f32; 3],
    pub size: [f32; 3],
    pub travel: f32,
}
#[derive(Clone, Deserialize)]
pub struct Orrery {
    #[serde(default)]
    pub line: Option<MoonLine>,
    pub lens: [f32; 3],
    pub centre: [f32; 3],
    pub start: [u8; 3],
    pub target: [u8; 3],
    pub wall: [f32; 3],
    pub size: [f32; 3],
    pub travel: f32,
}

impl Orrery {
    /// Three clockwise eight-stop dials in one compare-and-set property.
    /// Zero is reserved for a room that hasn't recorded the sky yet.
    pub fn code(stops: [u8; 3]) -> u16 {
        1 + stops[0] as u16 + 8 * stops[1] as u16 + 64 * stops[2] as u16
    }
}

#[derive(Clone, Deserialize)]
pub struct Boiler {
    #[serde(default)]
    pub stars: Option<Orrery>,
    pub valves: [[f32; 3]; 2],
    pub wall: [f32; 3],
    pub size: [f32; 3],
    pub travel: f32,
}
#[derive(Clone, Deserialize)]
pub struct Map {
    #[serde(default)]
    pub boiler: Option<Boiler>,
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
    /// Cooking points in map space, exported from the visible fires.
    #[serde(default)]
    pub fires: Vec<[f32; 3]>,
    /// Fire sources (2.25, fire.rs): heat that melts, roasts and lights. Absent: a campfire at every cooking point.
    #[serde(default)]
    pub fire_sources: Vec<FireDef>,
    /// Props that turn on a pin (hinge.rs): the lodge's door, hung lanterns.
    #[serde(default)]
    pub hinges: Vec<Hinge>,
    pub post_clues: Vec<[f32; 3]>,
    pub festival_stations: Vec<[f32; 3]>,
    pub rail_stations: Vec<[f32; 3]>,
    pub tables: Vec<[f32; 3]>,
    #[serde(default)]
    pub drinks: Vec<[f32; 3]>,
    /// The cups before the hall's third chairs, one for each table that has one (2.34.46, drinks.rs).
    #[serde(default)]
    pub third_drinks: Vec<[f32; 3]>,
    /// Where those cups are among the props.
    #[serde(skip)]
    pub third_cups: Vec<usize>,
    /// Where the cups begin among the props (see drinks.rs): they are laid after the authored ones.
    #[serde(skip)]
    pub first_cup: usize,
    /// Where the bar's blank glasses begin (bar_glasses.rs): after everything else.
    #[serde(skip)]
    pub first_glass: usize,
    /// Server-simulated physics props (see props.rs). Absent in maps without them.
    #[serde(default)]
    pub props: Vec<PropDef>,
    /// The quest wing and its rooms (see quest.rs). Absent in maps without it.
    #[serde(default)]
    pub quest: Option<QuestDef>,
    pub gifts: Vec<[f32; 3]>,
    /// The estate's own snowmen and the ground that is snow (see snow.rs). Absent in maps without snow.
    #[serde(default)]
    pub snowmen: Vec<SnowmanDef>,
    #[serde(default)]
    pub snow: Vec<SnowGround>,
    /// The tops of the meshes that are snow, seen from above (laid by lay_drifts in snow.rs).
    #[serde(skip)]
    pub drifts: SnowGrid,
    /// The ground as the fox sees it, made when she first looks round (fox_ways.rs).
    #[serde(skip)]
    pub fox: std::sync::OnceLock<FoxGround>,
    /// (2.41) Snow under a roof, where none falls (Server/data/snow_roofs.json, shared with the client; snow.rs).
    #[serde(skip)]
    pub roofs: SnowRoofs,
    /// The host's gift pool among the props (festive_gifts.rs).
    #[serde(skip)]
    pub gift_pool: GiftPool,
    /// Where the snow lumps begin among the props: after the cups.
    #[serde(skip)]
    pub first_lump: usize,
    /// The market stall (see drinks.rs). Absent in maps without one.
    #[serde(default)]
    pub stall: Option<StallDef>,
    /// Where the ground is ice (see motor.rs: slow to start, slow to stop). Absent in maps without any.
    #[serde(default)]
    pub ice: Vec<IceDef>,
    pub express_path: Vec<[f32; 3]>,
    pub express_south_index: usize,
}
impl Map {
    pub fn orrery(&self) -> Option<&Orrery> {
        self.boiler.as_ref()?.stars.as_ref()
    }
    pub fn midnight_track(&self) -> Option<&MidnightTrack> {
        self.moon_line()?.ride.as_ref()
    }
    pub fn moon_line(&self) -> Option<&MoonLine> {
        self.orrery()?.line.as_ref()
    }
    /// Whether feet at this place in the world stand on ice.
    pub fn icy(&self, x: f32, feet: f32, z: f32) -> bool {
        let (x, y, z) = (x - self.origin[0], feet - self.origin[1], z - self.origin[2]);
        self.ice.iter().any(|i| {
            // Even-odd: how many edges a ray from the point toward +x crosses.
            let n = i.outline.len();
            y >= i.level[0] && y <= i.level[1] && (0..n).filter(|&k| {
                let (a, b) = (i.outline[k], i.outline[(k + 1) % n]);
                (a[1] > z) != (b[1] > z) && x < a[0] + (z - a[1]) / (b[1] - a[1]) * (b[0] - a[0])
            }).count() % 2 == 1
        })
    }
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
        // 2.25: the quest wing's own snow and ice (the snowman's yard, the curling sheet) are ground like the estate's.
        if let Some((snow, ice)) = m.quest.as_ref().map(|q| (q.snow.clone(), q.ice.clone())) {
            m.snow.extend(snow);
            m.ice.extend(ice);
        }
        m.lay_bar()?; // (first, with the great tree: what follows reads the ground, the boxes and the snowmen as they are then)
        m.lay_great_tree()?;
        m.lay_cups();
        m.lay_snow();
        m.lay_festive();
        m.lay_gift_pool();
        m.lay_route();
        // The booking window uses the remaining ids after the firewood and firecrackers.
        if m.fire_sources.is_empty() { m.fire_sources = m.fire_defs(); }
        m.lay_firewood();
        m.lay_drifts();
        m.lay_roofs();
        m.lay_petards();
        m.lay_train_tickets();
        m.lay_third_cups();
        m.lay_glasses();
        if m.schema != 1
            || m.arrivals.len() != MAP_SEATS
            || m.seats.len() < MAP_SEATS
            || m.seats.len() > MAX_SEATS
            || m.post_clues.len() != 3
            || m.festival_stations.len() != 3
            || m.rail_stations.len() != 6
            || m.tables.len() != 12
            || (!m.drinks.is_empty() && m.drinks.len() != MAP_SEATS)
            || m.third_drinks.len() > 6
            || m.props.iter().any(|p| p.kind == VACANT)
            || m.gifts.len() != 4
            || m.ice.len() > 16
            || m.ice.iter().any(|i| i.outline.len() < 3 || i.outline.len() > 128 || !i.outline.iter().flatten().chain(&i.level).all(|x| x.is_finite()) || i.level[0] >= i.level[1])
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
        // The stage, the archive's ramp and the road deck from the GLB; then what the client builds about the
        // grounds (Mod/Grounds/terrain.json: the drifts, the embankment, the gallery's deck).
        if m.meshes.len() < 3 || m.meshes.len() > 16 {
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
        if m.midnight_track().is_some_and(|t| !t.valid()) {
            return Err("invalid_midnight_track".into());
        }
        if let Some(line) = m.moon_line() {
            if !line.wall.iter().chain(&line.lever).chain(&line.bell).all(|v| v.is_finite())
                || !line.size.iter().all(|v| v.is_finite() && *v > 0.)
                || !line.travel.is_finite() || line.travel < line.size[1]
            {
                return Err("invalid_station_geometry".into());
            }
        }
        if let Some(stars) = m.orrery() {
            if !stars.wall.iter().chain(&stars.lens).chain(&stars.centre).all(|v| v.is_finite())
                || !stars.size.iter().all(|v| v.is_finite() && *v > 0.)
                || !stars.travel.is_finite() || stars.travel < stars.size[1]
                || stars.start.iter().chain(&stars.target).any(|&v| v >= 8)
                || stars.start == stars.target
            {
                return Err("invalid_orrery_geometry".into());
            }
        }
        if let Some(b) = &m.boiler {
            if !b.wall.iter().chain(b.valves.iter().flatten()).all(|v| v.is_finite())
                || !b.size.iter().all(|s| s.is_finite() && *s > 0.)
                || !b.travel.is_finite() || b.travel < b.size[2]
            {
                return Err("invalid_boiler_geometry".into());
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
            .chain(m.fires.iter())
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
    /// The tumble key (Q in the stock game). Like `jump`, only its rising edge counts.
    #[serde(default)]
    pub tumble: bool,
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
    /// What each of the client's own ticks asked for (crate::commands), from a client the world told it takes them.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub cmds: Option<crate::commands::Commands>,
    /// (2.25) A client that foresees itself in the express's frame (motion.rs `deck_row`): its own row's motor carries
    /// the eight numbers of the deck after the tick's two (the transport hands compact clients a set list of fields, and
    /// the motor whole).
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub deck: bool,
    /// (2.25) A client that crouches into the stock crouched body (0.425 m, `LOW_HALF`) and foresees it; sent only to a
    /// world that says "crawl". Without it a crouch is the 2.24 body of 1 m.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub crawl: bool,
    /// (2.36) A client that foresees a gentler way down (passives.rs): its own row's motor ends with two more numbers.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    pub light: bool,
}
/// The look and the item observed when the use key was released. The server still computes
/// speed, checks the current hold, and rejects a stale or future observation.
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct ThrowAim {
    pub prop: usize,
    pub tick: u64,
    pub yaw: f32,
    pub pitch: f32,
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
    /// A sip, or with the key held one gulp of many.
    DrinkSip { drink: usize, #[serde(default)] gulp: bool },
    /// Throw what is in the cup one holds the way one looks.
    DrinkSplash { drink: usize },
    /// A cup of this kind from the market stall, for a token.
    DrinkBuy { kind: usize },
    FestiveBuy { kind: usize, #[serde(default)] physical: bool },
    FestiveUse { kind: usize, #[serde(default)] mode: Option<FestiveMode>, #[serde(default)] prop: Option<usize>, #[serde(default)] slot: Option<usize> },
    /// A snowball out of the snow at one's feet.
    SnowMake,
    PropGrab {
        prop: usize,
        /// Where the player's crosshair met the prop, in world space.
        #[serde(default)]
        point: Option<[f32; 3]>,
    },
    PropRelease,
    /// Let go of what one holds by throwing it the way one looks, as hard as `strength` (0 to 1: how long
    /// the use key was held).
    PropThrow { strength: f32, #[serde(default)] aim: Option<ThrowAim> },
    PropDistance { distance: f32 },
    /// Host only: run the quest evening.
    Quest { command: QuestCommand },
    /// The Loom and the Wardrobe identify the displayed run and current interaction.
    QuestPress {
        button: usize,
        #[serde(default)]
        begun: Option<u64>,
        #[serde(default)]
        attempt: Option<u32>,
    },
    /// Operator only: fly to a player, or keep station behind one (0 stops).
    RoleGoto { actor: i32 },
    RoleFollow { actor: i32 },
    /// The stage screen's video (screen_video.rs): the host's commands, and anybody's word that the files are ready.
    Screen { command: ScreenCommand },
    Expression { weights: [u8; 32] },
    Costume {
        preset: u8,
    },
    /// The avatar's colours in the game's own palette, so the others draw the player in them: an index in
    /// the palette as two hex digits for each colour part (SemiFunc.CosmeticType order), or two digits for
    /// the whole avatar. The server keeps them and passes them on; it does not read them.
    Colors {
        colors: String,
    },
    /// DJ at the desk only: what the hall is hearing, for everybody to see (the booth's display). An empty title
    /// says the music has stopped. `decks`: bit 0 deck A plays, bit 1 deck B; `fader`: the crossfader, 0 all A,
    /// 100 all B. Bounded and rate-limited by the server (stage_roles.rs).
    DjTrack {
        title: String,
        #[serde(default)]
        decks: u8,
        #[serde(default)]
        fader: u8,
    },
    /// The host (the DJ too for the scene, 2.30): the main hall's lighting (hall_lights.rs).
    HallLights {
        #[serde(default)]
        scene: Option<HallScene>,
        #[serde(default)]
        screen_auto: Option<bool>,
        #[serde(default)]
        brightness: Option<u8>,
        /// 2.30, the host or the DJ: how the lights follow the music. In this action because the adapter passes only the
        /// actions it knows; a client sends it only to a world that lists `hall_lights_dj`.
        #[serde(default)]
        music: Option<HallMusic>,
    },
    /// Host only (2.25): how hard snowballs knock people down, 0 off, 1 mild, 2 normal, 3 wild (snow.rs SNOW_FELL_FIGHT).
    SnowFight { level: u8 },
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
    /// The hall's lighting (hall_lights.rs); absent while it is the evening's own.
    #[serde(default, skip_serializing_if = "HallLights::is_default")]
    pub hall_lights: HallLights,
    /// The host's unused stall gifts by guest name (festive_gifts.rs); absent when there are none.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub gifts: BTreeMap<String, [u8; 4]>,
    /// The host's gifts in the stock inventory slots 1-3, by guest name (festive_gifts.rs); absent when none.
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")]
    pub gift_slots: BTreeMap<String, GiftSlots>,
}
pub(crate) struct Player {
    name: String,
    costume: u8,
    /// The avatar's colours as the player's game has them (see Action::Colors); empty until said.
    colors: String,
    role: StageRoleState,
    expressions: [u8; 32],
    body: RigidBodyHandle,
    collider: ColliderHandle,
    last_seq: u32,
    applied_seq: u32,
    crouched: bool,
    // (2.25) Crouches into the stock body (its client said `crawl`), and, crouched so, has no room to stand (the stock
    // Crawling: the key is let go in vain and the camera goes lower still).
    low: bool,
    crawling: bool,
    // Last accepted jump under cover. Even a gap too low for lift gets a reaction.
    crawl_impulse: u64,
    motor: crate::motor::Motor,
    input: Option<Input>,
    // Numbered movement can replay older yaw values between the reliable camera sample
    // and a catch. Keep the newest accepted heading paired with the pitch in input.
    camera_yaw: f32,
    // (2.34.19) Vertical aim as others see it: whole degrees (LOOK_STEP), refreshed five times a second and
    // carried by the adapter's once-a-second state (never a revision of its own).
    // Camera pitch is a moving key the transport leaves out of state patches, so it reached other players only
    // with the rare whole state and stayed wherever it last was (heads "always looking down").
    look: i32,
    input_tick: u64,
    spill_cadence: SpillCadence,
    // A press is latched until the next step: inputs are unreliable and more
    // than one can arrive per tick, so the latest sample alone may not carry it.
    jump_pending: bool,
    jump_held: bool,
    // Its client's ticks, one per step (crate::commands), when it sends them.
    commands: crate::commands::Queue,
    // Each step run on a guessed tick: its number and the player as the step began, so that a wrong guess can be
    // undone once the tick comes (`undo_guess`).
    guess_log: std::collections::VecDeque<(u32, Undo)>,
    tumble_pending: bool,
    tumble_held: bool,
    // The stock controller's footing and jump (see `Room::step`): whether something is underfoot (it
    // stays true for a tenth of a second after the ground is gone, and is switched off for a tenth
    // after a jump), the quarter-second for which a press and a ledge are each remembered, the
    // tenth between jumps, and the gravity the last step applied.
    grounded: bool,
    // Whether what is underfoot is something to jump from.
    launch: bool,
    ground_hold: f32,
    ground_off: f32,
    coyote: f32,
    jump_buffer: f32,
    jump_cooldown: f32,
    gravity: f32,
    // Half a second down once crouched, half a second up once risen.
    crouch_hold: f32,
    crouch_rest: f32,
    tumble: Option<Tumble>,
    // Knocked down by something heavy (snow.rs) or by a tumbling body (tumble.rs): the speed it gives, taken up
    // at the next step; for a tumbling body also how long they stay down at least and how long they are held
    // still first.
    knocked: Option<Vector>,
    knock_spin: Vector,
    knock_down: f32,
    knock_hold: u32,
    // A tumbling body held still by an impact (tumble.rs), and the half second after one in which it knocks nobody.
    freeze: Option<Freeze>,
    hurt_pause: f32,
    // A second after falling over or getting up before the key does anything again.
    tumble_lock: f32,
    grab: Option<Grab>,
    // Keep the last hand's body on the owner motion frame while its released flight is predicted.
    // The tick belongs to this room. Nothing here survives a departure or world reset.
    hand_prop: Option<(usize, u64)>,
    // The tick of the last throw (props.rs): one a half second.
    thrown: Option<u64>,
    // Wing room the player is in; None is the estate. Changed only by `warp`.
    wing: Option<usize>,
    /// In the prison mine: shut in, or a host or a camera looking in (prison.rs).
    mine: bool,
    // Bumped on every teleport so a client knows not to smooth across it.
    warp: u32,
    // The freestanding door changes space without ever changing the warp counter.
    doorway_at_warp: Option<u32>,
    /// Come by the high road's foot; with its floors under them; or gliding down from it (high_road.rs).
    high: bool,
    aloft_now: bool,
    gliding: bool,
    /// (2.35, hour_wheel.rs) The workshop's gate is open for them; they have a gear from it.
    hour_open: bool,
    brass_gear: bool,
    /// (2.35, finery.rs)
    // Only the first live connection for a saved guest can contribute or claim.
    wardrobe_challenge: Option<String>,
    // A verified claimant waiting for the adapter to check the old connection.
    // Private to this visit. Never checkpointed or sent to clients.
    wardrobe_pending: Option<(i32, u64)>,
    finery_identity: Option<u64>,
    finery_own: u8,
    finery_on: u8,
    finery_told: u8,
    /// Their client has spoken of it, so it can also take it off.
    finery_knows: u8,
    /// (2.36, host_suits.rs)
    host_suit: u8,
    host_suit_told: bool,
    /// (evening.rs) Its client has the device; it is up.
    evening: bool,
    tab: bool,
    /// (2.36, passives.rs) What it does just now; whether their client foresees the light step, and how long it still lasts.
    passive: u8,
    light: bool,
    wings: f32,
    seat: Option<usize>,
    arrival: usize,
    // Movement envelope (see `Room::step`): where the body was before this step's physics, the
    // height of the feet the last time something held them up, and the teleport count it was taken at.
    stride: Option<(Vector, u32)>,
    footing: Option<(f32, u32)>,
    // The express's body underfoot (motion.rs), kept through a jump off it and for up to DECK_AIR in the air: the
    // stock controller's platform, whose pace the legs go at as the ground's.
    deck: Option<(RigidBodyHandle, f32)>,
    // The floor's pace at the feet the step before (in the air the body keeps its pace over the floor: it is given what
    // the floor's pace changed by, as one in a carriage that turns or slows is).
    deck_carry: Vector,
    /// How fast the body goes into the step's solver, all told (its velocity and what its legs give it).
    brought: f32,
    // (2.25 b) The tick just taken sent its keys and view relative to the express's body `deck_view - 1` (0: the world's).
    // They are turned into the world's terms once this step's targets are set: with the body where the step leaves it,
    // the frame the client foresaw the tick in.
    deck_view: u8,
    envelope_logged: u64,
    // Set by the host (see QuestCommand::Gain and ::Remove): how loud everybody hears this player, and
    // whether the adapter is to close their connection.
    gain: u8,
    /// The secret this player's game was given (come_back.rs). Never in a snapshot.
    back: String,
    removed: bool,
    /// (2.30, players_kick.rs) The host's reason, said to the one removed; the smoothed ping they report and when.
    removed_reason: String,
    ping: Option<f32>,
    loss_permille: Option<u16>,
    ping_at: u64,
}
/// A player who has thrown themselves down (the stock game's tumble): a loose body that rolls where
/// it was going until they get up.
#[derive(Clone, Copy, Debug)]
struct Tumble {
    // The motor is reset as the body goes down. Remember a voluntary sprint dive
    // through the initial tumble even if the collision brings the body to a stop.
    sprint_dive: bool,
    // How long the body has lain within half a metre of `rest`.
    still: f32,
    rest: Vector,
    // Still on its foot, about to trip over it; once over, it slides on its side.
    upright: bool,
    // How far it has eased into turning the way its player looks (see the lying branch of `Room::step`).
    look: f32,
}
/// A new shape for a player's body is a new collider. The engine keeps the points of a resting
/// contact from step to step in the collider's own frame; handed only a new shape it goes on
/// pressing with the old one's points, and a player who crouched from where they had been standing
/// since they arrived was pushed back up out of the crouch.
/// RED_PLAYER_TRACE=1: every player's place and speed each tick, each input as it comes and each state the
/// transport asks for, stamped with the wall clock, for measuring how far behind the world a client draws the
/// others (the probe stamps what it draws with the same clock). Off unless asked for.
pub(crate) fn player_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_PLAYER_TRACE").is_some())
}
/// RED_PHYS_TRACE=1: see Room::phys_trace.
pub(crate) fn phys_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_PHYS_TRACE").is_some())
}
pub(crate) fn wall_ms() -> f64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0., |d| d.as_secs_f64() * 1e3)
}
pub(crate) fn reshape(p: &mut Player, physics: &mut PhysicsWorld, shape: SharedShape) {
    let Some(mut collider) = physics.remove_collider(p.collider) else { return };
    collider.set_shape(shape);
    collider.set_collision_groups(p.walk_groups());
    p.collider = physics.insert_collider(collider, Some(p.body));
}
/// To so many parts of one (a body lying still sends the same numbers, and a patch carries no change of it).
fn rounded<const N: usize>(v: [f32; N], parts: f32) -> [f32; N] {
    v.map(|x| (x * parts).round() / parts)
}
/// Back on their feet as far as the body goes: upright, not spinning, the stuff of a walker. The
/// caller gives it its shape and its place.
fn untumble(p: &mut Player, physics: &mut PhysicsWorld) {
    p.tumble = None;
    p.freeze = None;
    let rb = &mut physics.bodies[p.body];
    rb.lock_rotations(true, true);
    rb.set_rotation(Rotation::IDENTITY, true);
    rb.set_angvel(Vector::ZERO, true);
    rb.set_angular_damping(0.);
    rb.set_linear_damping(0.);
    rb.set_gravity_scale(1., true);
    let c = &mut physics.colliders[p.collider];
    c.set_friction(0.);
    c.set_friction_combine_rule(CoefficientCombineRule::Min);
    c.set_restitution(0.);
}
impl Player {
    /// What the player's own client needs to go on from exactly here: the motor, then the footing and
    /// the jump (grounded, its hold, its switch-off, the ledge and the press remembered, the pause
    /// between jumps, the gravity last applied), the crouch's two half-seconds and the tumble's lock.
    fn wire(&self) -> Vec<f32> {
        let mut state = self.motor.state.to_vec();
        state.extend([
            f32::from(u8::from(self.grounded)),
            self.ground_hold,
            self.ground_off,
            self.coyote,
            self.jump_buffer,
            self.jump_cooldown,
            self.gravity,
            self.crouch_hold,
            self.crouch_rest,
            self.tumble_lock,
        ]);
        // (Only to a client that sends its ticks: older ones know the wire by its length.)
        if self.commands.active {
            state.extend(self.commands.wire());
        }
        state
    }
    /// From the middle of the body down to the feet.
    pub(crate) fn half(&self) -> f32 {
        if self.tumble.is_some() { 0.30 } else if self.crouched { if self.low { LOW_HALF } else { 0.50 } } else { 0.85 }
    }
    /// From the body's middle up to where a 2.24 world has it (0.50 over the feet crouched): what every client is told and
    /// what the eyes and hands are measured from. Nothing but for the stock crouched body.
    pub(crate) fn lift(&self) -> f32 {
        if self.crouched && self.low && self.tumble.is_none() && self.seat.is_none() { LOW_LIFT } else { 0. }
    }
    /// The eyes over the 2.24 crouched middle: crawling, the stock camera goes 0.45 m lower than crouched.
    pub(crate) fn eye_lift(&self) -> f32 {
        self.lift() - if self.crawling { 0.45 } else { 0. }
    }
}
/// The stock jump is an impulse of 17 on a body of mass 2. Off the ground the controller adds 30 a
/// second of its own to the engine's gravity (15 m/s² for that mass): 24.81 m/s² in all, which is
/// why a jump there is over in seven tenths of a second.
const JUMP_IMPULSE: f32 = 17.;
pub(crate) const BODY_MASS: f32 = 2.;
/// The rail gate shut across the snowglobe room's doorway (map-local centre and half extents): it slides
/// 3.05 m aside once the rail signals are solved (`kinematic_targets`) and until then nobody gets in.
pub(crate) const GATE_SHUT: [f32; 3] = [0., 1.39, -35.49];
pub(crate) const GATE_HALF: [f32; 3] = [1.38, 1.39, 0.355];
const GRAVITY: f32 = 9.81;
const CLOCK_GRAVITY: f32 = 4.25;
const CLOCK_LAUNCH: f32 = 3.65;
const CUSTOM_GRAVITY: f32 = 30.;
const AIR_GRAVITY: f32 = GRAVITY + CUSTOM_GRAVITY / BODY_MASS;
/// The stock player's body (the PlayerController's Collision): a capsule 1.7 m tall of radius 0.2, standing on its
/// feet 0.85 m under its middle (0.5 crouched, 1 m tall then).
pub(crate) const PLAYER_RADIUS: f32 = 0.2;
pub(crate) fn standing() -> SharedShape {
    SharedShape::capsule_y(0.85 - PLAYER_RADIUS, PLAYER_RADIUS)
}
pub(crate) fn crouching() -> SharedShape {
    SharedShape::capsule_y(0.50 - PLAYER_RADIUS, PLAYER_RADIUS)
}
/// (2.25) The stock crouched body: the standing capsule scaled to a quarter of its height (the prefab's "Collision
/// Crouch", localScale y 0.25, radius kept): 0.425 m tall, its middle 0.2125 over the feet. A gap of more than 0.425 m
/// lets a crouched player through, as in the stock game.
pub(crate) const LOW_HALF: f32 = 0.2125;
pub(crate) const LOW_LIFT: f32 = 0.50 - LOW_HALF;
pub(crate) fn low_crouching() -> SharedShape {
    SharedShape::capsule_y(LOW_HALF - PLAYER_RADIUS, PLAYER_RADIUS)
}
// A normal 8.3 m/s takeoff could cross a thin tabletop in one step. At 50 Hz
// the two low takeoffs peak at 16.4 and 3.7 cm. Check the full space above
// the current capsule first, leaving margin for the contact solver.
fn crawl_takeoff(physics: &PhysicsWorld, at: Vector, own: ColliderHandle, turn: Rotation) -> f32 {
    let shape = physics.colliders[own].shape();
    for (lift, speed) in [(0.18, 2.8), (0.055, 1.3)] {
        if physics.intersect_shape(
            Pose::from_parts(at + turn * Vector::Y * lift, turn),
            shape,
            player_query(physics, own),
        ).next().is_none() {
            return speed;
        }
    }
    0.
}
/// The stock stand-up check (PlayerCollisionStand.CheckBlocked): a capsule of radius 0.19 from 0.10 to 1.80 m over the
/// feet (Offset 0.1, height 1.7); anything solid in it keeps the player down. Sensors are not solid.
pub(crate) const HEADROOM_RADIUS: f32 = 0.19;
pub(crate) const HEADROOM_FROM: f32 = 0.10;
pub(crate) const HEADROOM_TO: f32 = 1.80;
fn headroom_blocked(physics: &PhysicsWorld, feet: Vector, own: ColliderHandle, turn: Rotation) -> bool {
    let half = (HEADROOM_TO - HEADROOM_FROM) / 2.;
    physics
        .intersect_shape(
            Pose::from_parts(feet + turn * Vector::Y * (HEADROOM_FROM + half), turn),
            &SharedShape::capsule_y(half - HEADROOM_RADIUS, HEADROOM_RADIUS),
            player_query(physics, own),
        )
        .next()
        .is_some()
}
/// The stock PlayerIdle material (friction 5, averaged): a body nobody drives stops within a step. PlayerMove has
/// none at all (0, the lesser of the two).
const IDLE_FRICTION: f32 = 5.;
/// How long one is still carried along by the express's floor in the air after leaving it (a jump in a carriage lands
/// in it; a jump off it lands beside the line with the pace it had).
const DECK_AIR: f32 = 2.;
/// A tumbling body gets a force of 10 on the same mass.
const TUMBLE_GRAVITY: f32 = GRAVITY + 10. / BODY_MASS;
/// It goes down with seven tenths of the pace the walker had (measured: 1.34 of 2 m/s, 3.64 of 5).
const TUMBLE_CARRY: f32 = 0.72;
/// On its foot the body grips the ground and trips over it; on its side it slides.
const TUMBLE_GRIP: f32 = 0.45;
const TUMBLE_FRICTION: f32 = 0.26;
/// What a fallen body or a thing of the world rubs with on ice.
pub(crate) const ICE_FRICTION: f32 = 0.03;
/// The stock tumble: a pill 0.6 m long and 0.4 m thick with a box 0.27 m square and 0.4 m tall in its
/// lower end, which gives it a flat foot. Standing still it stays standing; thrown, it goes end over
/// end on its corners and soon lies still.
fn tumble_shape() -> SharedShape {
    SharedShape::compound(vec![
        (Pose::IDENTITY, SharedShape::capsule_y(0.0975, 0.20)),
        (Pose::from_translation(Vector::new(0., -0.097, 0.)), SharedShape::cuboid(0.135, 0.2005, 0.135)),
    ])
}
/// How far below its middle the tumble shape reaches, turned so.
fn tumble_lowest(turn: Rotation) -> f32 {
    let up = turn * Vector::Y;
    let pill = -0.0975 * up.y.abs() - 0.20;
    let foot = -0.097 * up.y
        + [-1., 1.]
            .iter()
            .flat_map(|x| [-1., 1.].map(move |y| (*x, y)))
            .flat_map(|(x, y)| [-1., 1.].map(move |z| (turn * Vector::new(x * 0.135, y * 0.2005, z * 0.135)).y))
            .fold(f32::MAX, f32::min);
    pill.min(foot)
}
/// An input this many ticks old (three tenths of a second) is still what the player is doing; an older one is not.
pub(crate) const INPUT_FRESH: u64 = crate::ticks(0.3);
/// Nobody on foot covers ground faster than this, whatever pushed them: a sprint is 5 m/s and
/// the express, the fastest thing that can shove a player, runs at 4.6.
const ENVELOPE_SPEED: f32 = 10.;
/// Nobody on foot gets their feet further above where they last stood than this. The stock jump
/// takes them 1.47 m, and at the top of it a body pressed against a ledge rolls onto it over the
/// rounded end of its capsule (0.3 m). Running up a ramp into the jump adds the ramp's own rise to
/// the impulse, as it does in the stock game: 2.1 m from a steep one. A jump that brushes the top of
/// something on its way up (a snowman, the back of a bench) and is pressed again there builds on the
/// first in the same way; two such brushes in a row have been seen to take a guest 2.5 m.
const ENVELOPE_RISE: f32 = 3.0;
/// (2.30.4) The legs' own pace: a sprint is 5 m/s and crouching out of one is a slide that peaks at 5.4
/// for a moment. A body on foot that touched only the still world in a step covers no more ground than
/// this, or than its own velocity carries it (going into the step or coming out of it).
pub(crate) const FOOT_SPEED: f32 = 5.5;
/// How near a thing that moves is to the body it pushes, after the step (metres).
const FOOT_TOUCH: f32 = 0.1;
/// The ground one step on foot covers when nothing that moves touched the body (see FOOT_SPEED). The solver
/// also moves a body without giving it any velocity, to push it out of what it has gone into: a capsule
/// coming down on the 10 cm edge of a chair back was put 13 cm sideways in one step (6.4 m/s) on x86_64,
/// and where exactly a body meets an edge goes by the last bits of the platform's sin/cos and SIMD. That
/// correction is spread over the next steps instead (it is asked again each step until the body is out).
pub fn foot_stride(before: Vector, after: Vector, carried: f32) -> (Vector, bool) {
    let flat = Vector::new(after.x - before.x, 0., after.z - before.z);
    let limit = FOOT_SPEED.max(carried) / TICK_HZ as f32;
    if flat.length() <= limit || !flat.is_finite() || !carried.is_finite() {
        return (after, false);
    }
    let kept = flat * (limit / flat.length());
    (Vector::new(before.x + kept.x, after.y, before.z + kept.z), true)
}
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
#[path = "photo_archive.rs"]
pub(crate) mod photo_archive;

pub struct Room {
    pub room: String,
    pub open: bool,
    pub tick: u64,
    pub revision: u64,
    pub epoch: u64,
    pub map: Arc<Map>,
    physics: PhysicsWorld,
    snow_surfaces: Vec<ColliderHandle>,
    /// How many times the movement envelope had to hold a player back since the room was made:
    /// a step longer than ENVELOPE_SPEED allows, and feet higher than ENVELOPE_RISE above their footing.
    pub envelope_trips: [u64; 2],
    /// How many steps on foot the solver's push out of the still world was spread over (foot_stride).
    pub foot_clamps: u64,
    #[cfg(test)]
    envelope_shove: Option<Vector>,
    players: BTreeMap<i32, Player>,
    /// Who sits where: the hall's thirty chairs first, then whatever else the map has to sit on.
    seats: Vec<i32>,
    drinks: Vec<Drink>,
    snow: Snow,
    festive: FestiveShop,
    goods: Goods,
    bar: Bar,
    glasses: Vec<BarGlass>,
    great_tree: GreatTree,
    new_year: NewYear,
    presents: Presents,
    fox: Fox,
    fires: Fires,
    /// The last few impacts of a tumbling body on a player (tumble.rs).
    tumble_hits: Vec<TumbleHit>,
    props: Vec<Prop>,
    quest: Quest,
    broadcast: i32,
    microphone_owner: i32,
    // A live stage cue only. A new world or a restored save starts with a quiet sky.
    fireworks_until: u64,
    fireworks_seconds: u8,
    /// (2.30) The host's hall hush and stage lock (host_hall.rs); not checkpointed.
    host_hall: HostHall,
    /// (2.30, players_kick.rs) Names the host removed, and the tick until which they may not come back; not checkpointed.
    kicked: BTreeMap<String, u64>,
    /// Those whose connection was lost, under the secret of their game (come_back.rs); kept in the estate's side file.
    lost: Vec<Lost>,
    /// (2.31) The karaoke evening (karaoke.rs); not checkpointed.
    karaoke: Karaoke,
    /// (2.31) Every change of points and where it came from (score_ledger.rs); kept in a side file next to the checkpoint.
    pub(crate) ledger: Ledger,
    /// (2.34) The host's coins: notes and rate limits (host_coins.rs); not checkpointed (the coins are, in the scores).
    host_coins: HostCoins,
    /// The host's titles for players (player_titles.rs); kept in the ledger's side file.
    titles: Titles,
    /// Poll, stars and calls (evening.rs); kept in the ledger's side file.
    evening: Evening,
    /// Who is in the prison mine and for how long (prison.rs); not checkpointed.
    jail: Jail,
    cart_body: Option<CartBodies>,
    dj_track: Option<DjTrack>,
    /// The tick of the last title or crossfader the hall was shown (the rate limit outlives a stop).
    dj_track_at: Option<u64>,
    hall: HallLightState,
    screen: Screen,
    pub(crate) photos: photo_archive::Archive,
    stamp: u8,
    activities: Activities,
    gate_body: RigidBodyHandle,
    boiler_wall: Option<RigidBodyHandle>,
    library_door: Option<Vector>,
    moon: MoonThreads,
    hour: HourWheel,
    finery_bell: u64,
    finery_here: BTreeMap<i32, FineryGuest>,
    finery_quests: FineryQuests,
    glass: WinterGlass,
    water: StillWater,
    road: HighRoad,
    film: SilentFilm,
    dawn: DawnGarden,
    midnight: Midnight,
    owl: GladeOwl,
    star_door: Option<RigidBodyHandle>,
    station_door: Option<RigidBodyHandle>,
    engine_body: RigidBodyHandle,
    coach_body: RigidBodyHandle,
    // The trailing carriages (see activities::TRAIN_CARS).
    car_bodies: Vec<RigidBodyHandle>,
    /// The train's timetable: ticks of standing before it sets off by itself (0: never).
    pub train_every: u64,
}
impl Room {
    pub fn new(room: String, map: Arc<Map>, epoch: u64) -> Result<Self> {
        if room.is_empty() || room.len() > 80 || room.chars().any(char::is_control) {
            return Err("invalid_room".into());
        }
        let mut physics = PhysicsWorld::new();
        // Unity's own step (physics::STEP), not a round fiftieth: what the game's bodies do, step for step.
        physics.integration_parameters.dt = crate::physics::STEP;
        for b in &map.colliders {
            let library_frame = b.name.starts_with("Fixture moon door ");
            physics.colliders.insert(
                ColliderBuilder::cuboid(b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.)
                    .translation(map.point(b.center))
                    .rotation(Vector::new(0., b.yaw.to_radians(), 0.))
                    .collision_groups(if library_frame { InteractionGroups::all() } else { ground_groups() })
                    .friction(0.7)
                    .build(),
            );
        }
        // Fixtures built at runtime on both sides of the connection.
        for b in crate::route::colliders(&map).into_iter()
            .chain(crate::activities::parlour::colliders())
            .chain(photobooth::colliders())
        {
            physics.colliders.insert(
                ColliderBuilder::cuboid(b.size[0] / 2., b.size[1] / 2., b.size[2] / 2.)
                    .translation(map.point(b.center))
                    .rotation(Vector::new(0., b.yaw.to_radians(), 0.))
                    .friction(0.7)
                    .build(),
            );
        }
        let mut snow_surfaces = Vec::new();
        for mesh in &map.meshes {
            let handle = physics.colliders.insert(
                ColliderBuilder::trimesh(
                    mesh.vertices.iter().map(|p| map.point(*p)).collect(),
                    mesh.triangles.clone(),
                )
                .map_err(|e| format!("collision_mesh: {e}"))?
                .collision_groups(ground_groups())
                .friction(0.7)
                .build(),
            );
            if mesh.snow {
                snow_surfaces.push(handle);
            }
        }
        let gate_body = physics.bodies.insert(
            RigidBodyBuilder::kinematic_position_based()
                .translation(map.point(GATE_SHUT))
                .build(),
        );
        physics.colliders.insert_with_parent(
            ColliderBuilder::cuboid(GATE_HALF[0], GATE_HALF[1], GATE_HALF[2]).build(),
            gate_body,
            &mut physics.bodies,
        );
        let mut panel = |at, size: [f32; 3]| {
            let wall = physics.bodies.insert(
                RigidBodyBuilder::kinematic_position_based().translation(map.point(at)).build(),
            );
            let [x, y, z] = size.map(|side| side * 0.5);
            physics.colliders.insert_with_parent(
                ColliderBuilder::cuboid(x, y, z).build(), wall, &mut physics.bodies,
            );
            wall
        };
        let boiler_wall = map.boiler.as_ref().map(|b| panel(b.wall, b.size));
        let station_door = map.moon_line().map(|b| panel(b.wall, b.size));
        let star_door = map.orrery().map(|b| panel(b.wall, b.size));
        let engine_body = physics
            .bodies
            .insert(RigidBodyBuilder::kinematic_position_based().build());
        let coach_body = physics
            .bodies
            .insert(RigidBodyBuilder::kinematic_position_based().build());
        // (2.25: with the carriage's benches and end boards, as the client has had them all along: a walker in the
        // carriage was stopped by them in the own client's foresight and not in the world.)
        let carriage = |body| [
            (body, [0., 0.94, 0.], [1.62, 0.30, 4.42]),
            (body, [-0.59, 1.23, 0.], [0.36, 0.29, 3.64]),
            (body, [0.59, 1.23, 0.], [0.36, 0.29, 3.64]),
            (body, [0., 1.25, -2.14], [1.62, 0.42, 0.095]),
            (body, [0., 1.25, 2.14], [1.62, 0.42, 0.095]),
            // (2.25 crawl) The running gear under the floor (0.08-0.78 m, inside the floor's outline): a crouched body of
            // 0.425 m went in under the 0.79 m floor and the wheels went through it as the express left.
            (body, [0., 0.43, 0.], [1.30, 0.70, 4.0]),
        ];
        for (body, c, size) in [
            (engine_body, [0., 1.08, -0.24], [1.40, 1.68, 4.97]),
            (engine_body, [0., 2.12, 1.59], [1.43, 1.03, 1.50]),
        ]
        .into_iter()
        .chain(carriage(coach_body))
        {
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
                for (_, c, size) in carriage(body) {
                    physics.colliders.insert_with_parent(
                        ColliderBuilder::cuboid(size[0] / 2., size[1] / 2., size[2] / 2.).translation(Vector::from_array(c)).build(),
                        body,
                        &mut physics.bodies,
                    );
                }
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
        let drinks = Self::drinks_new(&map);
        let glasses = Self::bar_glasses_new(&map);
        let snow = Self::snow_new(&map);
        let fires = Self::fires_new(&map);
        let seats = vec![0; map.seats.len()];
        let stone = install_prison(&mut physics, &map);
        let cart_body = install_cart(&mut physics, &map);
        let mut made = Self {
            room,
            open: false,
            tick: 0,
            revision: 1,
            epoch,
            library_door: install_library(&mut physics, &map),
            moon: MoonThreads::default(),
            hour: HourWheel::default(),
            finery_bell: 0,
            finery_here: BTreeMap::new(),
            finery_quests: FineryQuests::default(),
            glass: WinterGlass { centre: install_glass(&mut physics, &map)?, ..Default::default() },
            water: StillWater { centre: install_water(&mut physics, &map)?, ..Default::default() },
            road: HighRoad { here: install_road(&mut physics, &map)?, ..Default::default() },
            film: SilentFilm { centre: install_film(&mut physics, &map), ..Default::default() },
            dawn: DawnGarden { centre: install_dawn(&mut physics, &map), ..Default::default() },
            midnight: Midnight { centre: install_midnight(&mut physics, &map), ..Default::default() },
            owl: GladeOwl::default(),
            map,
            physics,
            snow_surfaces,
            envelope_trips: [0; 2],
            foot_clamps: 0,
            #[cfg(test)]
            envelope_shove: None,
            players: BTreeMap::new(),
            seats,
            drinks,
            snow,
            festive: FestiveShop::default(),
            goods: Goods::default(),
            bar: Bar::default(),
            glasses,
            great_tree: GreatTree::default(),
            new_year: NewYear::default(),
            presents: Presents::default(),
            fox: Fox::default(),
            fires,
            tumble_hits: Vec::new(),
            props,
            quest,
            broadcast: 0,
            microphone_owner: 0,
            fireworks_until: 0,
            fireworks_seconds: default_fireworks_seconds(),
            host_hall: HostHall::default(),
            kicked: BTreeMap::new(),
            lost: Vec::new(),
            karaoke: Karaoke::default(),
            ledger: Ledger::default(),
            host_coins: HostCoins::default(),
            titles: Titles::default(),
            evening: Evening::default(),
            jail: Jail { escape: Escape::new(stone, None), ..Default::default() },
            cart_body,
            dj_track: None,
            dj_track_at: None,
            hall: HallLightState::default(),
            screen: Screen::default(),
            photos: photo_archive::Archive::default(),
            stamp: 0,
            activities: Activities::default(),
            train_every: crate::activities::timetable_every(),
            gate_body,
            boiler_wall,
            star_door,
            station_door,
            engine_body,
            coach_body,
            car_bodies,
        };
        made.stall_stock();
        made.bar_glasses_home();
        made.festive_stock();
        made.snow_reset();
        made.kinematic_targets(true);
        Ok(made)
    }
    pub fn restore(s: SavedRoom, map: Arc<Map>, epoch: u64) -> Result<Self> {
        if s.stamp > 3 {
            return Err("invalid_saved_stamp".into());
        }
        let mut r = Self::new(s.room, map, epoch)?;
        r.open = s.open;
        r.stamp = s.stamp;
        s.activities.validate(&r.map)?;
        if s.activities.valves.iter().flatten().any(|&at| at > s.tick) {
            return Err("invalid_valve_time".into());
        }
        if s.activities.star_open.is_some_and(|tick| tick > s.tick) {
            return Err("invalid_star_time".into());
        }
        if s.activities.mini_run.is_some_and(|d| d > s.tick.saturating_add(crate::ticks(12.8))) {
            return Err("invalid_miniature_time".into());
        }
        if [s.activities.owl_sent, s.activities.owl_reply, s.activities.owl_wind, s.activities.owl_carousel, s.activities.owl_sleigh].into_iter().flatten().any(|d| d > s.tick) {
            return Err("invalid_saved_owl".into());
        }
        if s.activities.night.called.is_some_and(|d| d > s.tick) {
            return Err("invalid_midnight_time".into());
        }
        r.activities = s.activities;
        r.activities.restore();
        r.activities.post[3] = r.stamp as i32;
        r.tick = s.tick;
        r.kinematic_targets(true);
        if let Some(evening) = s.evening {
            r.evening_restore(evening)?;
        }
        r.hall_lights_restore(s.hall_lights)?;
        r.older_load(s.gifts, s.gift_slots);
        Ok(r)
    }
    pub fn estate(&self) -> crate::activities::EstateSave {
        self.activities.estate()
    }
    pub fn saved(&self) -> SavedRoom {
        let (gifts, gift_slots, _) = self.older_saved();
        SavedRoom {
            room: self.room.clone(),
            open: self.open,
            stamp: self.stamp,
            tick: self.tick,
            activities: self.activities.clone(),
            evening: self.evening_saved(),
            hall_lights: self.hall.now.classic(),
            gifts,
            gift_slots,
        }
    }
    /// Changes when the evening's checkpoint would: the engine saves on it (solving a room or finding a
    /// thing is nobody's command, and must still reach the disk).
    pub fn evening_mark(&self) -> u64 {
        use std::hash::{Hash, Hasher};
        let mut hasher = std::collections::hash_map::DefaultHasher::new();
        serde_json::to_vec(&self.evening_saved()).unwrap_or_default().hash(&mut hasher);
        serde_json::to_vec(&self.goods_saved()).unwrap_or_default().hash(&mut hasher);
        serde_json::to_vec(&self.bar_saved()).unwrap_or_default().hash(&mut hasher);
        hasher.finish()
    }
    pub fn len(&self) -> usize {
        self.players.len()
    }
    /// Diagnostics only. Depths are sampled after stepping. Counters cover currently joined players.
    pub fn input_metrics(&self) -> Value {
        let mut active = 0;
        let (mut queued, mut deepest, mut peak) = (0, 0, 0);
        let (mut drops, mut rollbacks, mut guesses, mut stalls, mut merges) = (0u64, 0u64, 0u64, 0u64, 0u64);
        for p in self.players.values() {
            let q = &p.commands;
            if !q.active { continue; }
            active += 1;
            queued += q.depth;
            deepest = deepest.max(q.depth);
            peak = peak.max(q.peak_depth);
            drops += u64::from(q.drops);
            rollbacks += u64::from(q.rollbacks);
            guesses += u64::from(q.guesses);
            stalls += u64::from(q.stalls);
            merges += u64::from(q.merges);
        }
        json!({
            "active_players":active, "queued_ticks":queued, "max_depth_ticks":deepest,
            "peak_depth_ticks":peak, "max_backlog_ms":deepest * 1000 / TICK_HZ as usize,
            "drops":drops, "rollbacks":rollbacks, "guesses":guesses, "stalls":stalls, "merges":merges
        })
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
        self.kick_blocked(&name)?;
        let challenge = wardrobe_challenge()?;
        if self.players.len() >= HUMAN_LIMIT {
            // Who is taking the room when somebody is turned away (rare; a full house is worth one line).
            let mut held: Vec<(i32, &str)> = self.players.iter().map(|(a, p)| (*a, p.name.as_str())).collect();
            held.sort();
            eprintln!("room_full: actor {actor} ({name}) turned away; {} in: {held:?}", held.len());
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
            // As the stock body: rotations frozen, swept (ContinuousDynamic), the default angular damping.
            RigidBodyBuilder::dynamic()
                .translation(pos)
                .lock_rotations()
                .angular_damping(0.05)
                .ccd_enabled(true),
            ColliderBuilder::new(standing()).mass(BODY_MASS).friction(IDLE_FRICTION).collision_groups(door_groups(false)),
        );
        self.players.insert(
            actor,
            Player {
                name,
                costume: 0,
                colors: String::new(),
                role: StageRoleState::default(),
                expressions: [0; 32],
                body,
                collider,
                last_seq: 0,
                applied_seq: 0,
                crouched: false,
                low: false,
                crawling: false,
                crawl_impulse: 0,
                motor: Default::default(),
                input: None,
                camera_yaw: 0.,
                look: 0,
                input_tick: self.tick,
                spill_cadence: SpillCadence::default(),
                jump_pending: false,
                jump_held: false,
                commands: Default::default(),
                guess_log: Default::default(),
                tumble_pending: false,
                tumble_held: false,
                grounded: false,
                launch: false,
                ground_hold: 0.,
                ground_off: 0.,
                coyote: 0.,
                jump_buffer: 0.,
                jump_cooldown: 0.,
                gravity: GRAVITY,
                crouch_hold: 0.,
                crouch_rest: 0.,
                tumble: None,
                knocked: None,
                knock_spin: Vector::ZERO,
                knock_down: 0.,
                knock_hold: 0,
                freeze: None,
                hurt_pause: 0.,
                tumble_lock: 0.,
                stride: None,
                footing: None,
                deck: None,
                deck_carry: Vector::ZERO,
                brought: f32::INFINITY,
                deck_view: 0,
                envelope_logged: 0,
                gain: 100,
                back: String::new(),
                removed: false,
                removed_reason: String::new(),
                ping: None,
                loss_permille: None,
                ping_at: 0,
                grab: None,
                hand_prop: None,
                thrown: None,
                wing: None,
                mine: false,
                warp: 0,
                doorway_at_warp: None,
                high: false,
                aloft_now: false,
                gliding: false,
                hour_open: false,
                brass_gear: false,
                wardrobe_challenge: Some(challenge),
                wardrobe_pending: None,
                finery_identity: None,
                finery_own: 0,
                finery_on: 0,
                finery_told: 0,
                finery_knows: 0,
                host_suit: 0,
                host_suit_told: false,
                evening: false,
                tab: false,
                passive: 0,
                light: false,
                wings: 0.,
                seat: None,
                arrival: slot,
            },
        );
        self.evening_rejoin(actor);
        self.title_rejoin(actor);
        self.evening_rejoin_stars(actor);
        self.wishes_join(actor);
        self.goods_rejoin(actor);
        self.present_rejoin(actor);
        self.jail_rejoin(actor);
        self.revision += 1;
        Ok(())
    }
    /// A transport timeout is not a request to step off a moving train.
    /// Return only the current owner to safe ground, keeping the session alive.
    pub(crate) fn release_silent_rider(&mut self, actor: i32) -> bool {
        if actor <= 0 || !self.activities.berths.contains(&actor) || !self.players.contains_key(&actor) {
            return false;
        }
        self.quest_to_hall(actor);
        true
    }
    pub fn leave(&mut self, actor: i32) -> Result<()> {
        self.festive_leave(actor);
        self.fox_leave(actor); // (What she took goes back into the bag first.)
        self.goods_leave(actor);
        self.bar_leave(actor);
        let p = self.players.remove(&actor).ok_or("not_joined")?;
        self.quest.party.leave(actor);
        // A new guest can take this number before the next world tick.
        self.road.ready.remove(&actor);
        self.road.on.remove(&actor);
        self.road.last.remove(&actor);
        self.glass.watches.remove(&actor);
        self.water.deep.remove(&actor);
        self.water.upright.remove(&actor);
        self.finery_here.remove(&actor);
        self.hour.walks.remove(&actor);
        self.moon.stood.remove(&actor);
        self.film.cast.retain(|a| *a != actor);
        self.dawn.leaps.remove(&actor);
        self.dawn.temporary.remove(&actor);
        self.midnight.jumping.remove(&actor);
        self.party_check_host();
        if self.broadcast == actor { self.broadcast = 0; }
        if self.microphone_owner == actor { self.microphone_owner = 0; }
        if self.dj_track.as_ref().is_some_and(|t| t.actor == actor) { self.dj_track = None; }
        if let Some(s) = p.seat {
            self.seats[s] = 0;
        }
        self.activities.detach(actor);
        // (An empty room stands still: a test run of New Year would hang in it.)
        if self.players.is_empty() { self.year_test_end(); }
        // Cancel an empty boarding countdown. An empty train already in motion
        // completes its circuit for the people watching from the platform.
        let night = &mut self.activities.night;
        if self.players.is_empty() {
            self.quest.party.stop();
            night.trip = None;
            night.route = NightRoute::Loop;
        } else if !night.route.empty() && night.seats == [0; 2] && night.trip.zip(self.map.midnight_track()).is_some_and(|(start, track)| {
            self.tick < start + crate::ticks(track.boarding as f64)
        }) {
            night.trip = None;
        }
        self.quest_leave(actor, &p.name);
        self.jail_leave(actor, &p.name, p.removed);
        self.title_leave(actor, &p.name);
        self.evening_leave(actor);
        self.screen_leave(actor);
        self.wishes_leave(actor, p.removed);
        self.photos.leave(actor);
        self.karaoke_leave(actor);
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
        // (2.30) Removed by the host: the adapter is closing the connection; nothing they send moves them meanwhile.
        if p.removed {
            return Ok(());
        }
        if (input.seq.wrapping_sub(p.last_seq) as i32) <= 0 {
            return Err("stale_input".into());
        }
        let mut input = input;
        let ticked = input.cmds.take();
        if let Some(commands) = &ticked {
            // The press rides the tick it was made in (taken at that step, below), not the packet.
            p.commands.receive(commands)?;
            if let Some(index) = p.commands.undo.take() {
                let inside = p.in_doorway();
                undo_guess(p, &mut self.physics, index);
                if inside != p.in_doorway() {
                    self.revision += 1;
                }
            }
        }
        p.spill_cadence.observe(self.tick);
        p.last_seq = input.seq;
        // Clients may repeat the flag in consecutive packets to survive loss;
        // only its rising edge is a new press.
        if ticked.is_none() && input.jump && !p.jump_held {
            p.jump_pending = true;
            // The stock controller remembers a press for a quarter of a second: pressed a moment
            // before landing, it jumps on landing.
            p.jump_buffer = 0.25;
        }
        p.jump_held = input.jump;
        if input.tumble && !p.tumble_held {
            p.tumble_pending = true;
        }
        p.tumble_held = input.tumble;
        if player_trace() {
            eprintln!("PLAYERTRACE I {:.1} {} {actor} {}", wall_ms(), self.tick, input.seq);
        }
        if !p.crouched {
            p.low = input.crawl;
        }
        p.light = input.light;
        p.camera_yaw = input.yaw;
        p.input = Some(input);
        p.input_tick = self.tick;
        // Camera pitch/FOV ride the periodic snapshot and the transport's small
        // pose event. They are not a world revision: bumping it here made the
        // transport resend the whole state to everyone at its maximum rate.
        Ok(())
    }
    pub fn action(&mut self, actor: i32, action: Action) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.removed {
            return Err("removed".into());
        }
        if let Action::Property { key, value, .. } = &action
            && key == WARDROBE_KEY
        {
            return self.wardrobe_answer(actor, value, false).map(|_| ());
        }
        if self.jail_refuses(actor, &action) {
            return Err("jailed".into());
        }
        if let Action::Property { key, expected, value } = &action
            && key == photo_archive::KEY
        {
            return self.upload_photo(actor, expected, value);
        }
        let position = self.physics.bodies[p.body].translation();
        if p.role.flying && !matches!(action,Action::FestiveUse { mode: Some(FestiveMode::Stow), .. }|Action::RolePrimary|Action::RoleFlight|Action::RoleBroadcast|Action::RoleGoto{..}|Action::RoleFollow{..}|Action::Quest{..}|Action::Screen{..}|Action::Expression{..}|Action::Costume{..}|Action::Colors{..}) {return Err("land_before_interaction".into());}
        if (matches!(&action, Action::FestiveUse { kind, .. } if *kind != BONFIRE) && !matches!(action, Action::FestiveUse { mode: Some(FestiveMode::Stow), .. })
            || matches!(action, Action::SnowMake | Action::PropThrow { .. }))
            && (p.under_ice(self.library_door, position) || p.aloft(self.library_door, position))
        {
            return Err("out_of_reach".into());
        }
        if self.visit_refuses(actor, &action) {
            return Err("visiting".into());
        }
        self.goods_make_way(actor, &action);
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if self.quest.party.active(actor) && (matches!(action, Action::Board { .. } | Action::Sit { .. })
            || matches!(&action, Action::Property { key, .. } if key.starts_with("StarlightCabaret.skyRide.") || key.starts_with("StarlightCabaret.nightRide."))) {
            return Err("party_ineligible".into());
        }
        if let Action::Property {key,expected,value} = &action {
            if key == MOON_TOUCH_KEY {
                return self.moon_touch(actor);
            }
            if key == HOUR_GEAR_KEY {
                return self.hour_gear(actor);
            }
            if key == FINERY_KEY {
                return self.finery_ask(actor, value.as_i64().unwrap_or(-1));
            }
            if key == FINERIES_KEY {
                return self.fineries_ask(actor, value.as_i64().unwrap_or(-1));
            }
            if key == ROAD_READY {
                return self.road_ready(actor);
            }
            if key == ROAD_WEAVE {
                return self.road_weave(actor, value.as_i64().unwrap_or(-1));
            }
            if key == DAWN_USE {
                return self.dawn_use(actor, value.as_i64().unwrap_or(-1));
            }
            if key == MIDNIGHT_USE {
                return self.midnight_use(actor, value.as_i64().unwrap_or(-1));
            }
            if key == FILM_ENTER {
                return self.film_enter(actor);
            }
            if key == FILM_HOLD {
                return self.film_hold(actor, value);
            }
            if key == WATER_ENTER {
                return self.water_enter(actor);
            }
            if key == GLASS_ENTER {
                return self.glass_enter(actor);
            }
            if key == GLASS_RIDE {
                return self.glass_ride(actor, value.as_i64() == Some(1));
            }
            if key == GLASS_TIME {
                return self.glass_time(actor, value.as_i64().unwrap_or(-1));
            }
            if key == GLASS_TURN {
                return self.glass_turn(actor);
            }
            if let Some(k) = key.strip_prefix("StarlightCabaret.skyRide.") {
                self.sky_intent(actor, k, expected, value)?;
                self.revision += 1;
                return Ok(());
            }
            if let Some(k) = key.strip_prefix("StarlightCabaret.nightRide.") {
                self.night_intent(actor,k,expected,value)?;
                self.revision += 1;
                return Ok(());
            }
        }
        match action {
            Action::RolePrimary => return self.role_primary(actor),
            Action::RoleFlight => return self.role_flight(actor),
            Action::RoleBroadcast => return self.role_broadcast(actor),
            Action::DjTrack { title, decks, fader } => return self.dj_track(actor, title, decks, fader),
            Action::RoleGoto { actor: target } => return self.role_goto(actor, target),
            Action::RoleFollow { actor: target } => return self.role_follow(actor, target),
            Action::HallLights { scene, screen_auto, brightness, music: None } => return self.hall_lights(actor, scene, screen_auto, brightness),
            Action::HallLights { scene: None, screen_auto: None, brightness: None, music: Some(mode) } => return self.hall_music(actor, mode),
            Action::HallLights { .. } => return Err("invalid_hall_lights".into()),
            Action::SnowFight { level } => return self.snow_fight(actor, level),
            Action::Quest { command } => return self.quest_command(actor, command),
            Action::Screen { command } => return self.screen_command(actor, command),
            Action::QuestPress { button, begun, attempt } => self.quest_press(actor, button, begun, attempt)?,
            Action::DrinkSip { drink, gulp } => self.drink_sip(actor, drink, gulp)?,
            Action::DrinkSplash { drink } => self.drink_splash(actor, drink)?,
            Action::DrinkBuy { kind } => self.drink_buy(actor, kind)?,
            Action::FestiveBuy { kind, .. } => return self.festive_buy(actor, kind),
            Action::FestiveUse { kind: 0, mode: Some(mode @ (FestiveMode::Pet | FestiveMode::CatPlay)), prop: None, slot: None } =>
                return self.visit_cat(actor, if matches!(mode, FestiveMode::CatPlay) { CatVisit::Play } else { CatVisit::Pet }),
            Action::FestiveUse { kind: 4, mode: Some(mode @ (FestiveMode::Enable | FestiveMode::Disable)), .. } =>
                return self.petards_allow(actor, matches!(mode, FestiveMode::Enable)),
            Action::FestiveUse { kind, mode: Some(mode @ (FestiveMode::Store | FestiveMode::Take | FestiveMode::Activate)), prop, .. } =>
                return match prop {
                    Some(prop) => self.festive_item_action(actor, kind, mode, prop),
                    None if matches!(mode, FestiveMode::Take) => self.goods_command(actor, GoodsAct::Take { kind }),
                    None => Err("invalid_prop".into()),
                },
            Action::FestiveUse { kind, mode, .. } => return self.festive_action(actor, kind, mode),
            Action::SnowMake => self.snow_make(actor)?,
            Action::PropGrab { prop, point } => self.prop_grab(actor, prop, point)?,
            Action::PropRelease => self.prop_release(actor)?,
            Action::PropThrow { strength, aim } => self.prop_throw(actor, strength, aim)?,
            // Hold distance is not replicated state, so it is not a revision.
            Action::PropDistance { distance } => return self.prop_distance(actor, distance),
            Action::Expression { weights } => {
                if weights[0] != 0 || weights.iter().any(|w| *w > 100) { return Err("invalid_expression".into()); }
                if p.expressions == weights { return Ok(()); }
                self.players.get_mut(&actor).unwrap().expressions = weights;
            }
            Action::Costume { preset } => {
                if let Some(kind) = finery_of(preset) {
                    return self.finery_wear(actor, kind, true);
                }
                if let Some(suit) = host_suit_of(preset) {
                    return self.host_suit_wear(actor, suit);
                }
                // The prison robe is applied by the world and cannot be chosen.
                if preset == 58 || preset > MAX_COSTUME_PRESET {
                    return Err("invalid_costume".into());
                }
                if !costume_allowed(preset, p.role.kind) { return Err("costume_role_required".into()); }
                if p.costume == preset && p.host_suit == 0 || p.finery_on != 0 {
                    return Ok(());
                }
                let p = self.players.get_mut(&actor).unwrap();
                (p.costume, p.host_suit) = (preset, 0);
            }
            Action::Colors { colors } => {
                if colors.is_empty() || colors.len() > 2 * MAX_COLOR_PARTS || colors.len() % 2 != 0 || !colors.bytes().all(|b| b.is_ascii_hexdigit()) {
                    return Err("invalid_colors".into());
                }
                let colors = colors.to_ascii_lowercase();
                if p.colors == colors {
                    return Ok(());
                }
                self.players.get_mut(&actor).unwrap().colors = colors;
            }
            Action::Sit { .. } if p.tumble.is_some() => return Err("tumbling".into()),
            Action::Sit { seat } => {
                if seat >= self.seats.len() {
                    return Err("invalid_seat".into());
                }
                if p.seat.is_some() || self.activities.riding(&actor) {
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
                // Guests at the log fire can keep holding the skewer while seated, and anyone a cup.
                let keep = p.grab.as_ref().is_some_and(|g| self.seat_holdable(g.prop));
                let p = self.players.get_mut(&actor).unwrap();
                p.seat = Some(seat);
                if !keep { p.grab = None; }
                self.physics.bodies[p.body]
                    .set_body_type(RigidBodyType::KinematicPositionBased, true);
                self.physics.bodies[p.body].set_translation(target + Vector::Y * 1.4, true);
                self.physics.bodies[p.body].set_linvel(Vector::ZERO, true);
            }
            Action::Stand => {
                let seat = p.seat.ok_or("not_seated")?;
                // (A seat's mark is half a metre under what one sits on.)
                let target = self.clear_stand(actor, position, self.map.point(self.map.seats[seat].position).y + 0.4)?;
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
                if key == photobooth::KEY && (p.seat.is_some() || p.tumble.is_some()) {
                    return Err("invalid_photobooth_action".into());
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
                if p.tumble.is_some() {
                    return Err("tumbling".into());
                }
                if p.seat.is_some() {
                    return Err("already_seated".into());
                }
                self.activities.board(
                    &self.map,
                    actor,
                    position - Vector::from_array(self.map.origin),
                    berth,
                )?;
                self.activities.boarded_at = self.tick;
                let p = self.players.get_mut(&actor).unwrap();
                p.grab = None;
                // A berth uses a standing capsule centre, even when boarded from a crawl.
                if p.crouched {
                    reshape(p, &mut self.physics, standing());
                    p.crouched = false;
                    p.crawling = false;
                }
                p.deck = None;
                p.jump_buffer = 0.;
                self.physics.bodies[p.body]
                    .set_body_type(RigidBodyType::KinematicPositionBased, true);
                // Put on the berth at once (see Room::kinematic_targets).
                let (on, _) = self.activities.rider(&self.map, berth);
                self.physics.bodies[p.body].set_translation(on + Vector::from_array(self.map.origin), true);
            }
            Action::Disembark => {
                let berth = self.activities.exit_berth(actor)?;
                let target = self.train_exit(actor, berth)?;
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
    /// The train's own departures (activities::timetable): none is due while the night run has the
    /// train or a waiting team sits in it; a due one waits for somebody getting in.
    fn train_timetable(&mut self) {
        let held = self.quest_voyage() || self.quest_team_aboard();
        let due = self.activities.depart_at;
        let boarding = due != 0 && self.tick >= due && self.boarding();
        if !self.activities.timetable(&self.map, self.tick, self.train_every, held, boarding) {
            return;
        }
        self.revision += 1;
        let now = self.activities.depart_at;
        if due == 0 && now != 0 {
            eprintln!("train: sets off by itself in {} s (tick {})", (now - self.tick) / TICK_HZ as u64, self.tick);
        } else if due != 0 && now == 0 && self.tick >= due && self.activities.direction == -2 {
            eprintln!("train: sets off by the timetable on the Frost Line round (tick {}, {} s late for boarding)", self.tick, (self.tick - due) / TICK_HZ as u64);
        }
    }
    /// Somebody is getting into the train: a place taken a moment ago and still settling, or somebody
    /// without a place standing in a carriage.
    fn boarding(&self) -> bool {
        let a = &self.activities;
        if a.boarded_at != 0 && self.tick.saturating_sub(a.boarded_at) < crate::activities::BOARDING_SETTLE {
            return true;
        }
        let track = Track::new(&self.map);
        let origin = Vector::from_array(self.map.origin);
        let cars: Vec<_> = (0..crate::activities::TRAIN_CARS)
            .map(|car| {
                let (center, turn) = track.coach(Activities::car_at(a.progress, car));
                (center + origin, turn)
            })
            .collect();
        self.players.iter().any(|(actor, p)| {
            if p.wing.is_some() || p.role.flying || p.seat.is_some() || a.riding(actor) {
                return false;
            }
            let at = self.physics.bodies[p.body].translation();
            cars.iter().any(|(centre, frame)| {
                let local = frame.inverse() * (at - *centre);
                local.x.abs() < 1.0 && local.z.abs() < 2.4 && (-0.2..2.6).contains(&local.y)
            })
        })
    }
    /// Somewhere free to stand near `position`, with the feet no higher than `below`: one gets up from a seat
    /// onto the floor, not onto the bench one sat on, the next chair or a table.
    fn clear_stand(&self, actor: i32, position: Vector, below: f32) -> Result<Vector> {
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
                if target.y - 0.90 > below {
                    continue;
                }
                let local = target - Vector::from_array(self.map.origin);
                // Not between a log and its fire: a sitter gets up away from the flames.
                if self.map.fire_sources.iter().any(|f| {
                    matches!(f.kind, FireKind::Campfire | FireKind::Brazier)
                        && (local.y - f.at[1]).abs() < 1.5
                        && (local.x - f.at[0]).hypot(local.z - f.at[2]) < f.radius + 1.1
                }) {
                    continue;
                }
                if local.x < self.map.bounds[0] + 0.4
                    || local.x > self.map.bounds[2] - 0.4
                    || local.z < self.map.bounds[1] + 0.4
                    || local.z > self.map.bounds[3] - 0.4
                {
                    continue;
                }
                // Nor through a wall of the bar, or over its counter.
                let from = position - Vector::from_array(self.map.origin);
                if in_bar(from) && (!in_bar(local - Vector::Y * 0.9) || behind_bar(local - Vector::Y * 0.9) != behind_bar(from - Vector::Y * 1.4)) {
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
        if self.photos.poll(self.tick) {
            self.revision += 1;
        }
        if self.activities.photobooth.expire(self.tick) {
            self.photos.exposure = None;
            self.revision += 1;
        }
        self.midnight_arrival();
        self.sky_arrival();
        self.passives_tick();
        // A client that sends its ticks: this step is the next of them (crate::commands), whatever its latest
        // packet said.
        let dt = 1. / TICK_HZ as f32;
        for (actor, p) in self.players.iter_mut() {
            // A warp or an undone command can change the feet between steps.
            if p.tumble.is_none() {
                let body = &mut self.physics.bodies[p.body];
                let turn = p.walk_frame(self.library_door, body.translation()).rotation;
                if *body.rotation() != turn {
                    body.set_rotation(turn, true);
                }
            }
            // (Standing still on its feet with nothing asked: a step more or less of it changes nothing.)
            let at_rest = p.grounded && p.motor.idle() && !p.jump_pending && self.physics.bodies[p.body].linvel().length() < 0.05;
            // Walking on open level ground at the speed the legs ask for: a tick of it is the body carried on by its
            // velocity for 20 ms, which the world can do itself (commands.rs: the queue then gives a tick back
            // while walking). Not in the air, sliding, on ice, seated, riding, flying, down, about to jump, or
            // brushing anything (a wall, a step, another player).
            let stride = p.commands.merge_candidate().and_then(|m| {
                if self.quest.party.blocked(*actor) || self.jail.holds(*actor, p) || self.jail.stows(*actor) { return None; }
                let body = &self.physics.bodies[p.body];
                let (v, at) = (body.linvel(), body.translation());
                // The stair and threshold require a contact step on every tick.
                if self.library_door.is_some_and(|door| near_library_wall(at - door, p.in_doorway())) {
                    return None;
                }
                let flat = Vector::new(v.x, 0., v.z);
                if !(p.grounded
                    && p.tumble.is_none()
                    && p.knocked.is_none()
                    && p.seat.is_none()
                    && p.deck.is_none()
                    && m.deck == 0
                    && !p.role.flying
                    && !self.activities.riding(actor)
                    && !p.jump_pending
                    && p.jump_buffer <= 0.
                    && !p.tumble_pending
                    && v.y.abs() < 0.05
                    && !p.motor.idle()
                    && !p.motor.sliding()
                    && flat.length() > 0.2
                    && (Vector::new(p.motor.state[4], 0., p.motor.state[5]) - flat).length() < 0.05
                    && !self.map.icy(at.x, at.y - p.half(), at.z)) {
                    return None;
                }
                // A normal step applies the motor impulse BEFORE moving. Its advance() return
                // value integrates the incoming velocity, which loses acceleration at a merge.
                let mut motor = p.motor.clone();
                let (sin, cos) = m.yaw.to_radians().sin_cos();
                let keys = [m.direction[0] * cos - m.direction[1] * sin, m.direction[0] * sin + m.direction[1] * cos];
                let pace = if self.quest.party.boost(*actor) { 1.08 } else { self.jail.pace(*actor, self.tick) };
                let keys = keys.map(|v| v * pace * if p.mine { self.jail.squeeze(at - self.map.point(PRISON_AT)) } else { 1. });
                motor.state[4] = v.x;
                motor.state[5] = v.z;
                motor.advance(crate::motor::Drive { keys, yaw: m.yaw, crouch: p.crouched, sprint: m.sprint, grounded: true, ice: false }, dt);
                let pace = Vector::new(motor.state[4], 0., motor.state[5]);
                let carry = pace * dt;
                if motor.idle() || motor.sliding() || carry.length() >= 0.15 || self.map.icy(at.x + carry.x, at.y - p.half(), at.z + carry.z) {
                    return None;
                }
                let shape = self.physics.colliders[p.collider].shape();
                let filter = player_query(&self.physics, p.collider);
                let lift = Vector::Y * 0.1;
                let clear = self.physics.intersect_shape(Pose::from_translation(at + lift), shape, filter).next().is_none()
                    && self.physics.intersect_shape(Pose::from_translation(at + lift + carry), shape, filter).next().is_none();
                clear.then_some((motor, pace, carry))
            });
            let guesses = p.commands.guesses;
            let taken = p.commands.take(at_rest, stride.is_some());
            if p.commands.guesses != guesses {
                let rb = &self.physics.bodies[p.body];
                let undo = Undo { at: rb.translation(), v: rb.linvel(), motor: p.motor.clone(), grounded: p.grounded, launch: p.launch, ground_hold: p.ground_hold, ground_off: p.ground_off, coyote: p.coyote, jump_buffer: p.jump_buffer, jump_cooldown: p.jump_cooldown, jump_pending: p.jump_pending, gravity: p.gravity, crouched: p.crouched, crouch_hold: p.crouch_hold, crouch_rest: p.crouch_rest, tumble_lock: p.tumble_lock, footing: p.footing, warp: p.warp, doorway: p.in_doorway(), high: p.high, aloft: p.aloft_now, gliding: p.gliding, wings: p.wings };
                p.guess_log.push_back((p.commands.executed, undo));
                if p.guess_log.len() > 16 {
                    p.guess_log.pop_front();
                }
            }
            if let (Some(_), Some((motor, pace, carry))) = (p.commands.merged, stride) {
                // The next tick starts with both the position and the speed left by the first.
                let rb = &mut self.physics.bodies[p.body];
                p.motor = motor;
                rb.set_translation(rb.translation() + carry, true);
                rb.set_linvel(Vector::new(pace.x, rb.linvel().y, pace.z), true);
                p.jump_cooldown = (p.jump_cooldown - dt).max(0.);
                p.tumble_lock = (p.tumble_lock - dt).max(0.);
                p.crouch_hold = (p.crouch_hold - dt).max(0.);
                p.crouch_rest = (p.crouch_rest - dt).max(0.);
            }
            if player_trace() && p.commands.active {
                eprintln!("PLAYERTRACE C {:.1} {} {} {} {} {} {} {} {} {:?} {} {}", wall_ms(), self.tick, p.commands.executed, p.commands.real, at_rest, p.commands.depth, u8::from(p.commands.merged.is_some()), p.commands.guesses, p.commands.rollbacks, taken.map(|c| (c.direction, c.yaw, c.jump, c.crouch)), p.grounded, p.crouched);
            }
            if let Some(command) = taken {
                if let Some(input) = p.input.as_mut() {
                    input.direction = command.direction;
                    input.yaw = command.yaw;
                    input.vertical = command.vertical;
                    input.crouch = command.crouch;
                    input.sprint = command.sprint;
                }
                p.deck_view = if p.input.is_some() { command.deck } else { 0 };
                if command.jump {
                    p.jump_pending = true;
                    p.jump_buffer = 0.25;
                }
                // Asked nothing for long enough, the body stops as it does when packets stop.
                if p.commands.real {
                    p.input_tick = self.tick;
                }
            }
            // Keep consuming numbered commands, including yaw, while frozen. Never queue a jump for the thaw.
            if self.quest.party.blocked(*actor) || self.jail.holds(*actor, p) {
                if let Some(input) = p.input.as_mut() {
                    input.direction = [0.; 2];
                    input.sprint = false;
                    input.crouch = p.crouched;
                }
                p.motor = Default::default();
                p.jump_pending = false;
                p.jump_buffer = 0.;
                p.tumble_pending = false;
                p.knocked = None;
                let body = &mut self.physics.bodies[p.body];
                body.set_linvel(Vector::Y * body.linvel().y.min(0.), true);
            }
        }
        // Sample before actions inside the step can drop a hold (timeout, tumble, seat or warp).
        for p in self.players.values_mut() {
            if let Some(grab) = &p.grab {
                p.hand_prop = Some((grab.prop, self.tick));
            }
        }
        self.karaoke_step();
        self.evening_step();
        self.ledger_step();
        self.screen_step();
        self.activities.step(&self.map, self.tick);
        self.train_timetable();
        self.kinematic_targets(false);
        let carries = self.deck_carries();
        // Keys relative to one of the express's bodies, in the world's terms (Room::deck_yaws, the targets just set).
        let deck_yaws = self.deck_yaws();
        for p in self.players.values_mut() {
            let view = std::mem::take(&mut p.deck_view);
            if let (Some(input), Some(deck_yaw)) = (p.input.as_mut(), deck_yaws.get((view as usize).wrapping_sub(1))) {
                (input.direction, input.yaw) = from_deck(input.direction, input.yaw, *deck_yaw);
            }
        }
        // Change the authoritative capsule without moving the player's feet.
        // Expanding under a ceiling is forbidden; client posture cannot override this.
        let posture: Vec<_> = self
            .players
            .iter()
            .map(|(actor, p)| {
                (
                    *actor,
                    // As the stock controller has it: one crouches standing on something, not in the air.
                    p.input.as_ref().is_some_and(|i| i.crouch) && p.grounded,
                    p.crouched,
                    p.body,
                    p.collider,
                    p.role.flying || p.seat.is_some() || p.tumble.is_some() || self.activities.riding(actor) || self.jail.stows(*actor),
                )
            })
            .collect();
        for (_actor, wanted, current, body, collider, seated) in posture {
            let low = {
                let p = self.players.get_mut(&_actor).unwrap();
                p.crouch_hold = (p.crouch_hold - 1. / TICK_HZ as f32).max(0.);
                p.crouch_rest = (p.crouch_rest - 1. / TICK_HZ as f32).max(0.);
                p.low
            };
            let at = self.physics.bodies[body].translation();
            let turn = *self.physics.bodies[body].rotation();
            let up = turn * Vector::Y;
            // (2.25) The stock body: crouched with no room to stand is crawling, and stays down whatever the key says.
            let feet = at - up * if current { if low { LOW_HALF } else { 0.50 } } else { 0.85 };
            let crawling = low && current && !seated && headroom_blocked(&self.physics, feet, collider, turn);
            {
                let p = self.players.get_mut(&_actor).unwrap();
                if p.crawling != crawling {
                    p.crawling = crawling;
                    self.revision += 1;
                }
                // Once down, half a second down; once up, half a second up.
                if seated || wanted == current || if wanted { p.crouch_rest > 0. } else { p.crouch_hold > 0. } {
                    continue;
                }
            }
            let down = 0.85 - if low { LOW_HALF } else { 0.50 };
            let target = at + up * if wanted { -down } else { down };
            // Only the newly occupied head/upper-body volume is tested (0.7 to 1.7 m over the feet).
            // The full standing capsule would report its existing floor contact.
            let head = crouching();
            if !wanted
                && (crawling
                    || !low
                        && self
                            .physics
                            .intersect_shape(Pose::from_parts(feet + up * 1.20, turn), head.as_ref(), player_query(&self.physics, collider))
                            .next()
                            .is_some())
            {
                continue;
            }
            let p = self.players.get_mut(&_actor).unwrap();
            self.physics.bodies[body].set_translation(target, true);
            p.crouched = wanted;
            reshape(p, &mut self.physics, if !p.crouched { standing() } else if p.low { low_crouching() } else { crouching() });
            p.crawling = false;
            if wanted { p.crouch_hold = 0.5 } else { p.crouch_rest = 0.5 }
            self.revision += 1;
        }
        // Where everybody is, for operators keeping station behind a player.
        let stations: Vec<(i32, Vector, f32, Option<usize>, u32)> = self
            .players
            .iter()
            .map(|(actor, p)| (*actor, self.physics.bodies[p.body].translation(), p.input.as_ref().map_or(0., |i| i.yaw), p.zone(), p.warp))
            .collect();
        for (actor, p) in self.players.iter_mut() {
            // Consumed every step, so a press made while seated, riding or
            // flying cannot fire later.
            let jump = std::mem::take(&mut p.jump_pending);
            p.stride = None;
            if p.role.flying || p.seat.is_some() || self.activities.riding(actor) || self.jail.stows(*actor) {
                p.jump_buffer = 0.;
                p.tumble_pending = false;
            }
            if p.role.flying && p.role.follow != 0 {
                // The camera goes where the followed player walks, rides or is set back to their spot in the
                // room they are playing. When the server puts them somewhere else (their room starts or ends,
                // the host sends them to the hall or the train) it lets go and stays where it is: the operator
                // is nobody's team-mate, and was carried out of every room a team left.
                let kept = stations.iter().find(|s| s.0 == p.role.follow).filter(|s| s.3 == p.zone() && (s.4 == p.role.follow_warp || s.3.is_some()));
                if let Some((_, at, yaw, _, warp)) = kept {
                    p.role.follow_warp = *warp;
                    // Two metres behind and a little above the followed player's heading.
                    let behind = Rotation::from_rotation_y(yaw.to_radians()) * Vector::new(0., 0., -2.);
                    self.physics.bodies[p.body].set_next_kinematic_translation(*at + behind + Vector::Y * 0.9);
                    p.motor = Default::default();
                    continue;
                }
                p.role.follow = 0;
                self.revision += 1;
            }
            if p.role.flying {
                let rb = &mut self.physics.bodies[p.body];
                let v = if self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH { p.input.as_ref().map(|i| Vector::new(i.direction[0],i.vertical,i.direction[1]).clamp_length_max(1.) * 6.).unwrap_or(Vector::ZERO) } else { Vector::ZERO };
                let mut pos = rb.translation() + v / TICK_HZ as f32;
                pos.y = pos.y.clamp(self.map.origin[1]+0.9,self.map.origin[1]+65.);
                rb.set_next_kinematic_translation(pos);
                p.motor = Default::default();
                continue;
            }
            if let Some(at) = self.jail.carried(*actor, self.tick) {
                p.motor = Default::default();
                self.physics.bodies[p.body].set_next_kinematic_translation(Vector::from_array(self.map.origin) + at);
                continue;
            }
            if let Some(sky) = self.activities.sky.filter(|s| s.actor == *actor) {
                p.motor = Default::default();
                let local = sky.seat(self.tick, self.activities.owl_parcels);
                self.physics.bodies[p.body].set_next_kinematic_translation(self.map.point(local));
                continue;
            }
            if let Some(slot) = self.activities.night.seats.iter().position(|a| a == actor) {
                p.motor = Default::default();
                let elapsed = (self.tick - self.activities.night.trip.unwrap()) as f32 / TICK_HZ as f32;
                let local = self.map.midnight_track().unwrap().passenger(elapsed,slot,self.activities.night.route);
                self.physics.bodies[p.body].set_next_kinematic_translation(self.map.point(local.to_array()));
                continue;
            }
            if let Some(berth) = self.activities.berths.iter().position(|a| a == actor) {
                p.motor=Default::default();
                let (pos, _) = self.activities.rider(&self.map, berth);
                self.physics.bodies[p.body]
                    .set_next_kinematic_translation(pos + Vector::from_array(self.map.origin));
                continue;
            }
            if self.activities.hoisted == *actor {
                p.motor = Default::default();
                self.physics.bodies[p.body].set_next_kinematic_translation(self.map.point(self.great_tree.hoist.seat()));
                continue;
            }
            if let Some(seat) = self.activities.glass_riders.get(actor) {
                p.motor = Default::default();
                let at = glass_seat(self.tick, *seat);
                self.physics.bodies[p.body].set_next_kinematic_translation(self.map.point(GLASS_AT) + at);
                continue;
            }
            if p.seat.is_some() {
                p.motor=Default::default();
                self.physics.bodies[p.body].set_linvel(Vector::ZERO, true);
                continue;
            }
            let fresh = self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH;
            let dt = 1. / TICK_HZ as f32;
            let tumble_key = std::mem::take(&mut p.tumble_pending);
            let knocked = p.knocked.take().filter(|_| p.tumble.is_none());
            p.tumble_lock = (p.tumble_lock - dt).max(0.);
            p.stride = Some((self.physics.bodies[p.body].translation(), p.warp));
            p.brought = f32::INFINITY;
            let frame = p.walk_frame(self.library_door, self.physics.bodies[p.body].translation());
            let up = frame.up();
            // ---- lying where they fell
            if let Some(mut fallen) = p.tumble {
                let aloft = p.aloft(self.library_door, self.physics.bodies[p.body].translation());
                Self::road_fallen(&self.road, self.map.origin, p, aloft, &mut self.physics);
                // Held by an impact: nothing else happens to the body until it is let go.
                if Self::tumble_hold(p, &mut self.physics) {
                    p.jump_buffer = 0.;
                    continue;
                }
                let keys = fresh && p.input.as_ref().is_some_and(|i| i.direction[0].abs() + i.direction[1].abs() > 0.);
                let at = self.physics.bodies[p.body].translation();
                if at.distance(fallen.rest) <= 0.5 {
                    fallen.still += dt;
                    // A dive can slide for several seconds on the ice. Once the
                    // player settles, lying against another ball is not a hit.
                    if fallen.still > 0.5 && self.physics.bodies[p.body].linvel().length() < 0.5 {
                        fallen.sprint_dive = false;
                    }
                } else {
                    fallen.still = 0.;
                    fallen.rest = at;
                }
                p.tumble = Some(fallen);
                p.jump_buffer = 0.;
                // Up again on the jump key or the tumble key, or on any walking key once the body has
                // lain still for half a second; never within a second of going down.
                if fresh && p.tumble_lock <= 0. && (jump || tumble_key || (keys && fallen.still > 0.5)) {
                    let feet = at - up * 0.30;
                    // (2.25) The stock body gets up crawling where there is no room to stand (the stock check).
                    let roof = if p.low {
                        headroom_blocked(&self.physics, feet, p.collider, frame.rotation)
                    } else {
                        self.physics
                            .intersect_shape(
                                Pose::from_parts(feet + up * 1.40, frame.rotation),
                                &crouching(),
                                player_query(&self.physics, p.collider),
                            )
                            .next()
                            .is_some()
                    };
                    untumble(p, &mut self.physics);
                    p.crouched = roof;
                    p.crawling = roof && p.low;
                    if roof { p.crouch_hold = 0.5 }
                    reshape(p, &mut self.physics, if !p.crouched { standing() } else if p.low { low_crouching() } else { crouching() });
                    let rb = &mut self.physics.bodies[p.body];
                    rb.set_position(Pose::from_parts(feet + up * p.half(), frame.rotation), true);
                    rb.set_linvel(Vector::ZERO, true);
                    p.tumble_lock = 1.;
                    p.grounded = false;
                    p.ground_hold = 0.;
                    p.gravity = GRAVITY;
                    self.revision += 1;
                } else {
                    // The stock body spins no faster than twenty radians a second, and once it is barely
                    // moving it comes to rest instead of creeping on like a barrel.
                    let rb = &mut self.physics.bodies[p.body];
                    let spin = rb.angvel();
                    if spin.length() > 20. {
                        rb.set_angvel(spin.normalize() * 20., true);
                    }
                    if fallen.upright && (rb.rotation() * Vector::Y).dot(up) < 0.7 {
                        fallen.upright = false;
                        p.tumble = Some(fallen);
                        self.physics.colliders[p.collider].set_friction(TUMBLE_FRICTION);
                    }
                    // On ice a fallen body rubs on next to nothing and slides until it runs out of ice.
                    let icy = self.map.icy(at.x, at.y - 0.30, at.z);
                    let grip = if icy { ICE_FRICTION } else if fallen.upright { TUMBLE_GRIP } else { TUMBLE_FRICTION };
                    if (self.physics.colliders[p.collider].friction() - grip).abs() > 0.0001 {
                        self.physics.colliders[p.collider].set_friction(grip);
                    }
                    let rb = &mut self.physics.bodies[p.body];
                    let slow = rb.linvel().length() < 0.5;
                    rb.set_linear_damping(if slow && !icy { 4. } else if slow { 0.8 } else { 0. });
                    rb.set_angular_damping(if slow { 6. } else { 1. });
                    // Lain still for two seconds, the stock body turns to look the way its player looks, eased in over
                    // two more (PlayerTumble.FixedUpdate: PhysFollowRotation toward the camera, at most 5 on its unit
                    // inertia, at three a second); it ends up sitting the way the player faces, on its flat foot. The
                    // stock body is 2 kg on that unit inertia and the torque lifts it onto its foot; this one is 2 kg on
                    // its two shapes' own inertia, so it is turned as the stock one comes out instead: toward the look
                    // at three a second, at most 5 rad/s, and the ground lifts it as it turns.
                    if fallen.still > 2. {
                        // Turned by hand meanwhile: the ground does not turn it back between two turns.
                        if fallen.look == 0. {
                            rb.lock_rotations(true, true);
                        }
                        fallen.look = (fallen.look + 0.5 * dt).min(1.);
                        let (yaw, pitch) = p.input.as_ref().map_or((0., 0.), |i| (i.yaw, i.pitch));
                        let target = frame.rotation * Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians());
                        let turn = *rb.rotation();
                        let mut delta = target * turn.inverse();
                        if delta.w < 0. {
                            delta = -delta;
                        }
                        let (axis, angle) = delta.to_axis_angle();
                        let w = (axis * angle * 3.).clamp_length_max(5.) * fallen.look;
                        if angle > 0.001 && w.is_finite() {
                            // Turned about its middle its foot would go into the ground and the ground would shove it
                            // aside (half a metre over the turn, and it toppled back); it is lifted by what the turn
                            // lowers its lowest point instead, as a body rocking up onto its foot rises.
                            let next = (Rotation::from_scaled_axis(w * dt) * turn).normalize();
                            let local = frame.rotation.inverse();
                            let lift = (tumble_lowest(local * turn) - tumble_lowest(local * next)).max(0.);
                            rb.set_rotation(next, true);
                            rb.set_translation(at + up * lift, true);
                        }
                        rb.set_angvel(Vector::ZERO, true);
                    } else {
                        if fallen.look > 0. {
                            rb.lock_rotations(false, true);
                        }
                        fallen.look = 0.;
                    }
                    p.tumble = Some(fallen);
                }
                if frame.rotation != Rotation::IDENTITY {
                    let gravity = if p.tumble.is_some() { TUMBLE_GRAVITY } else { GRAVITY };
                    self.physics.bodies[p.body].apply_impulse(frame.gravity_impulse(gravity), true);
                }
                continue;
            }
            // ---- going down
            // (2.25) Crouched into the stock body under something lower than the body going down (0.6 m upright), it
            // would be wedged or shoved through the ceiling: it stays down crawling instead.
            let cramped = p.crouched && p.low && {
                let feet = self.physics.bodies[p.body].translation() - up * LOW_HALF;
                self.physics
                    .intersect_shape(Pose::from_parts(feet + up * 0.31, frame.rotation), &tumble_shape(), player_query(&self.physics, p.collider))
                    .next()
                    .is_some()
            };
            if ((fresh && tumble_key && p.tumble_lock <= 0.) || knocked.is_some()) && !cramped {
                p.grab = None;
                let rb = &mut self.physics.bodies[p.body];
                let at = rb.translation();
                let feet = at - up * p.half();
                // It goes on at the pace it had, and turns over that way: twice the pace, about the
                // axis across it. From a standstill it topples some way of its own. Knocked down by a tumbling
                // body it is turned as that body's hurt collider turns it, on top of its own pace (tumble.rs).
                let spin = std::mem::take(&mut p.knock_spin);
                let own = frame.rotation * Vector::new(p.motor.state[4], rb.linvel().dot(up), p.motor.state[5]) * TUMBLE_CARRY;
                let pace = own + knocked.unwrap_or(Vector::ZERO);
                let mut over = up.cross(if spin == Vector::ZERO { pace } else { own });
                if over.length() < 0.001 && spin == Vector::ZERO {
                    let turn = (self.tick as f32 * 0.7 + actor.unsigned_abs() as f32 * 2.1) % std::f32::consts::TAU;
                    over = frame.rotation * Vector::new(turn.cos(), 0., turn.sin());
                }
                let facing = p.input.as_ref().map_or(0., |i| i.yaw);
                rb.lock_rotations(false, true);
                rb.set_rotation(frame.rotation * Rotation::from_rotation_y(facing.to_radians()), true);
                rb.set_translation(feet + up * 0.30, true);
                let turning = (over * 2. + spin).clamp_length_max(20.);
                rb.set_linvel(pace, true);
                rb.set_angvel(turning, true);
                rb.set_angular_damping(1.);
                rb.set_gravity_scale(TUMBLE_GRAVITY / GRAVITY, true);
                reshape(p, &mut self.physics, tumble_shape());
                let c = &mut self.physics.colliders[p.collider];
                c.set_friction(TUMBLE_GRIP);
                c.set_friction_combine_rule(CoefficientCombineRule::Min);
                c.set_restitution(0.30);
                p.tumble = Some(Tumble {
                    sprint_dive: knocked.is_none() && p.motor.sprinting(),
                    still: 0., rest: at, upright: true, look: 0.,
                });
                // Knocked down by a tumbling body: down for the stock time at least, and held still first with the
                // body that hit them (the speed and the turn it goes down with are given when the hold is over).
                p.tumble_lock = std::mem::take(&mut p.knock_down).max(1.);
                let hold = std::mem::take(&mut p.knock_hold);
                if hold > 0 {
                    let rb = &mut self.physics.bodies[p.body];
                    p.freeze = Some(Freeze { ticks: hold, at: rb.translation(), turn: *rb.rotation(), linvel: pace, angvel: turning, push: Vector::ZERO });
                    rb.set_linvel(Vector::ZERO, true);
                    rb.set_angvel(Vector::ZERO, true);
                }
                p.crouched = false;
                p.crawling = false;
                p.motor = Default::default();
                p.jump_buffer = 0.;
                p.grounded = false;
                if frame.rotation != Rotation::IDENTITY {
                    self.physics.bodies[p.body].apply_impulse(frame.gravity_impulse(TUMBLE_GRAVITY), true);
                }
                self.revision += 1;
                continue;
            }
            // ---- on foot: the stock PlayerController's own law (its FixedUpdate, step for step). The motor turns the
            // keys into the velocity the legs ask for (in the view's frame, smoothed twice); the body, a 2 kg capsule,
            // is given an impulse that closes half the gap between that and how the body really goes, which is what
            // anything that hit it (another player, a crate) left it with. With nothing asked of it, it is given nothing
            // and its Idle material stops it; moving, its Move material has no friction at all. In the air the
            // controller adds 30 of its own pull a second (an impulse of 30 dt a step) to the engine's gravity; a jump
            // is an impulse that closes half the gap to 17. (Ice is ours: there the motor eases the body into a walk
            // and lets it glide to a stop, on no friction.)
            let (direction, yaw) = if fresh {
                p.input.as_ref().map(|i| (i.direction, i.yaw)).unwrap_or(([0., 0.], 0.))
            } else {
                ([0., 0.], 0.)
            };
            // The client sends where it wants to go in the world; the motor wants the keys.
            let (sin, cos) = yaw.to_radians().sin_cos();
            let keys = [direction[0] * cos - direction[1] * sin, direction[0] * sin + direction[1] * cos];
            let pace = if self.quest.party.boost(*actor) { 1.08 } else { self.jail.pace(*actor, self.tick) };
            let pace = pace * if p.mine { self.jail.squeeze(self.physics.bodies[p.body].translation() - self.map.point(PRISON_AT)) } else { 1. };
            let keys = keys.map(|v| v * pace);
            let velocity = frame.local(self.physics.bodies[p.body].linvel());
            // Preserve a normal jump's ascent across a slow strip boundary
            // if changing gravity now would carry it through the axle.
            let clock = frame.clock && (velocity.y <= 0. || self.library_door.is_some_and(|door| {
                let lift = frame.level - p.half() - (well_origin(door).y - 27.);
                lift + velocity.y * velocity.y / (2. * CLOCK_GRAVITY) <= 1.85
            }));
            let at = self.physics.bodies[p.body].translation();
            let ice = p.grounded && self.map.icy(at.x, at.y - p.half(), at.z);
            // On the express the legs go over its floor (the stock PlayerController's platformVelocity): what they
            // are asked is the pace over the floor, and the floor's own pace at the feet is added to it.
            let (carry, turn) = carries.get(actor).copied().unwrap_or((Vector::ZERO, crate::physics::Rotation::IDENTITY));
            // The pace over the floor is what the body goes beyond the floor's pace it was given last step (in a curve
            // this step's is turned a little from it, and that difference is not the legs'); it turns with the
            // carriage (Room::deck_carries), `turned` being what that adds.
            let given = if p.deck_carry != Vector::ZERO { p.deck_carry } else { carry };
            let over = Vector::new(velocity.x - given.x, 0., velocity.z - given.z);
            let turned = turn * over - over;
            p.motor.state[4] = over.x + turned.x;
            p.motor.state[5] = over.z + turned.z;
            p.motor.advance(
                crate::motor::Drive { keys, yaw, crouch: p.crouched, sprint: fresh && p.input.as_ref().is_some_and(|i| i.sprint), grounded: p.grounded, ice },
                dt,
            );
            let moving = !p.motor.idle();
            let mut impulse = Vector::ZERO;
            if moving || ice {
                impulse.x = (p.motor.state[4] + carry.x - velocity.x) * BODY_MASS;
                impulse.z = (p.motor.state[5] + carry.z - velocity.z) * BODY_MASS;
            } else if carry != Vector::ZERO && p.grounded {
                // Asked nothing, standing on it: given the floor's pace (the stock PlatformCarryIdle).
                impulse.x = (carry.x - velocity.x) * BODY_MASS;
                impulse.z = (carry.z - velocity.z) * BODY_MASS;
            } else if carry != Vector::ZERO && p.deck_carry != Vector::ZERO {
                impulse.x = (carry.x - p.deck_carry.x + turned.x) * BODY_MASS;
                impulse.z = (carry.z - p.deck_carry.z + turned.z) * BODY_MASS;
            }
            p.deck_carry = carry;
            p.jump_cooldown = (p.jump_cooldown - dt).max(0.);
            p.coyote = if p.grounded && p.launch { 0.25 } else if p.grounded { 0. } else { (p.coyote - dt).max(0.) };
            let mut spring = false;
            if fresh && p.jump_buffer > 0. && p.coyote > 0. && p.jump_cooldown <= 0. {
                let origin = self.physics.bodies[p.body].translation();
                // The impulse builds on whatever the body is already rising at: running up a ramp
                // into a jump goes higher, as in the stock game. Brushing the lip of a ledge half-way
                // up a jump counts as footing there too, and a second press would build on most of the
                // first; no more is carried over than a steep ramp gives. A jump pressed as the body comes
                // down is taken once the footing ball (0.15 m round the feet) meets the ground, and the
                // fall eats into it: the stock controller's own hop.
                let rise = p.sunk(velocity.y).min(2.5);
                let takeoff = if p.crawling {
                    p.crawl_impulse = self.tick;
                    self.revision += 1;
                    crawl_takeoff(&self.physics, origin, p.collider, frame.rotation)
                } else {
                    let speed = rise + (JUMP_IMPULSE - rise) / BODY_MASS;
                    // A full hop would reach the axis of the smaller bend.
                    if frame.study { speed.min(5.5) } else if clock { speed.min(CLOCK_LAUNCH) } else { speed }
                };
                p.jump_buffer = 0.;
                p.jump_cooldown = if p.crawling { 0.3 } else { 0.1 };
                if !p.crawling || takeoff > 0. {
                    if p.in_doorway() {
                        spring = p.grounded && !p.crawling;
                        if spring && self.midnight.finale == 0 && p.in_midnight(self.library_door, origin) {
                            self.midnight.jumping.insert(*actor);
                        }
                        self.dawn.launch(*actor, origin - Vector::Y * p.half(), self.tick);
                    }
                    impulse.y = (takeoff - velocity.y) * BODY_MASS;
                    p.coyote = 0.;
                    p.grounded = false;
                    p.ground_hold = 0.;
                    p.ground_off = 0.1;
                    p.wings = if !p.crawling && p.winged() { SINK_SPAN } else { 0. };
                    // Whatever a jump is taken from is footing (the top of a rail is under the
                    // feet for one step only, too briefly for the probe after the solver to see it).
                    p.footing = Some((frame.level - p.half(), p.warp));
                } else if !p.grounded && !clock {
                    impulse.y = -CUSTOM_GRAVITY * crate::physics::STEP;
                }
            } else if !p.grounded && !clock {
                impulse.y = -CUSTOM_GRAVITY * crate::physics::STEP;
            }
            let falls = velocity.y + impulse.y / BODY_MASS;
            let sinks = p.sink(velocity.y, falls, dt);
            if sinks != falls {
                impulse.y = (sinks - velocity.y) * BODY_MASS;
            }
            let _ = jump;
            p.jump_buffer = (p.jump_buffer - dt).max(0.);
            p.gravity = if p.grounded { GRAVITY } else { AIR_GRAVITY };
            if clock && !p.grounded {
                // PhysX still applies world gravity to every dynamic body.
                impulse.y += (GRAVITY - CLOCK_GRAVITY) * BODY_MASS * crate::physics::STEP;
                p.gravity = CLOCK_GRAVITY;
            }
            if frame.rotation != Rotation::IDENTITY {
                impulse = frame.rotation * impulse + frame.gravity_impulse(GRAVITY);
            }
            Self::road_legs(&self.road, self.map.origin, p, p.aloft(self.library_door, at), at, velocity, &mut impulse);
            if !p.grounded && p.in_dawn(self.library_door, at) {
                let marks = self.dawn.marks(&self.finery_quests, p, *actor).unwrap_or(0);
                if let Some(wind) = self.dawn.wind(at - Vector::Y * p.half(), velocity, marks, spring) {
                    // The current supports the feet and gives the pace this step.
                    // Leave both the stride and the rise checks in force.
                    p.footing = Some((frame.level - p.half(), p.warp));
                    (p.motor.state[4], p.motor.state[5]) = (wind.x, wind.z);
                    impulse = (wind + Vector::Y * (GRAVITY * crate::physics::STEP) - velocity) * BODY_MASS;
                }
            }
            p.brought = (self.physics.bodies[p.body].linvel() + impulse / BODY_MASS).length() + GRAVITY * crate::physics::STEP;
            // (Nothing given, nothing woken: a body at rest is let go to sleep.)
            if impulse != Vector::ZERO {
                self.physics.bodies[p.body].apply_impulse(impulse, true);
            }
            let c = &mut self.physics.colliders[p.collider];
            if moving || ice {
                c.set_friction(0.);
                c.set_friction_combine_rule(CoefficientCombineRule::Min);
            } else {
                c.set_friction(IDLE_FRICTION);
                c.set_friction_combine_rule(CoefficientCombineRule::Average);
            }
        }
        self.tumble_impacts();
        self.route_tick();
        self.moon_tick();
        self.hour_tick();
        self.finery_tick();
        self.glass_tick();
        self.water_tick();
        self.film_tick();
        self.dawn_tick();
        self.midnight_tick();
        self.road_tick();
        self.owl_tick();
        self.props_hold();
        #[cfg(test)]
        if let Some(v) = self.envelope_shove.take() {
            for p in self.players.values() {
                self.physics.bodies[p.body].set_linvel(v, true);
            }
        }
        // The pace each body on foot goes into the step with: its velocity, or the legs' when their impulse is still to
        // be added (foot_stride).
        let paces: Vec<(i32, f32)> = self
            .players
            .iter_mut()
            .map(|(actor, p)| {
                let rb = &self.physics.bodies[p.body];
                p.brought = p.brought.max(rb.linvel().length());
                let v = p.walk_frame(self.library_door, rb.translation()).local(rb.linvel());
                let legs = Vector::new(p.motor.state[4], 0., p.motor.state[5]).length();
                (*actor, Vector::new(v.x, 0., v.z).length().max(legs))
            })
            .collect();
        self.physics.step();
        self.props_hinge();
        // A body that is down: how it is turned and how fast it turns go out five times a second (state goes out when
        // the revision changes, at most that often), not only when something else happens to change; and once more
        // when it has come to rest, or clients go on turning it with the last turning they had.
        if self.tick % crate::ticks(0.2) == 0 && self.players.values().any(|p| p.tumble.is_some()) {
            self.revision += 1;
        }
        // Where each player looks up or down, for the others' heads and eyes: refreshed on the row five times a second
        // in 3-degree steps. NOT a revision: the adapter answers every revision with the whole room to clients of the
        // first protocol (~28 kB, five a second while the broadcast operator pans the camera, which counts as a look).
        // "look" is not one of the adapter's moving keys, so its once-a-second state carries it as a few-byte patch
        // delta to patch clients (whole to the others, who get that state anyway): heads catch up within a second.
        if self.tick % crate::ticks(0.2) == 0 {
            for p in self.players.values_mut() {
                p.look = look_of(p.input.as_ref().map_or(0., |i| i.pitch));
            }
        }
        self.props_settle();
        self.drinks_step();
        self.bar_glasses_step();
        self.snow_step();
        self.quest_step();
        self.props_tidy();
        // Only current holds count: a tumble, timeout or recovery may have released one this step.
        // A falling prop can touch the feet but cannot renew a jump or reset the rise limit.
        // Use the snow contact threshold to allow small vertical speeds in settled stacks.
        let mut airy: Vec<ColliderHandle> = self.players.values().filter(|p| p.role.flying).map(|p| p.collider).collect();
        airy.extend(self.players.values().filter_map(|p| p.grab.as_ref().map(|g| self.props[g.prop].collider)));
        airy.extend(self.props.iter().filter_map(|prop| {
            let body = &self.physics.bodies[prop.body];
            (body.is_dynamic() && !body.is_sleeping() && body.linvel().y < -1.).then_some(prop.collider)
        }));
        let tick = self.tick;
        let everyone: Vec<(i32, Vector)> = self.players.iter().map(|(a, p)| (*a, self.physics.bodies[p.body].translation())).collect();
        let decks = self.deck_bodies();
        let library_door = self.library_door;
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
                Some((_, warp)) if warp != p.warp => {
                    p.footing = None;
                    p.deck = None;
                }
                Some((before, _)) => {
                    let after = self.physics.bodies[p.body].translation();
                    let old = p.walk_frame(self.library_door, before);
                    let tilted = old.rotation != Rotation::IDENTITY;
                    // Apply the same speed and stride bounds in the walking plane.
                    let flat_after = if tilted { before + old.local(after - before) } else { after };
                    let (mut kept, fast) = envelope_stride(before, flat_after);
                    if fast {
                        tripped = Some("speed");
                    }
                    let half = p.half();
                    // On foot, not thrown down, not on the express: the legs' pace (foot_stride), and beside something
                    // that moves the legs' pace on top of its own.
                    let mut clamped = self.quest.party.blocked(*actor) || self.jail.holds(*actor, p);
                    if clamped {
                        kept.x = before.x;
                        kept.z = before.z;
                    }
                    let library = library_door.is_some() && p.in_doorway() && !p.aloft(library_door, before);
                    if !clamped && p.tumble.is_none() && p.deck.is_none() && p.deck_carry == Vector::ZERO {
                        let v = old.local(self.physics.bodies[p.body].linvel());
                        let pace = paces.iter().find(|(a, _)| a == actor).map_or(0., |(_, pace)| *pace);
                        let along = Vector::new(v.x, 0., v.z).length();
                        // (2.35) Coming down on a stair's slope at a run, the solver turns the fall into a shove down it: up to
                        // twice the legs' pace for a step or two. In the library, which is stairs from top to bottom, a landing
                        // keeps the pace it was made with, as the client foresees it there (NativeMotionPrediction.FloorContact).
                        let shoved = library && along > pace.max(FOOT_SPEED);
                        // (After 2.34.91) Coming down on a chair, a body now and then (one landing in 40 000) leaves the solver at twice the
                        // speed it came down with. A still thing gives back no more than it was brought.
                        let thrown = !shoved && along > p.brought.max(pace).max(FOOT_SPEED);
                        let own = if shoved { pace } else if thrown { p.brought.max(pace) } else { along.max(pace) };
                        if shoved || thrown || foot_stride(before, kept, own).1 {
                            // (2.34.91) What touches the body and moves (a player, a prop, a carriage, the gate) takes it
                            // along at its own speed. Only that: a bottle standing on the table a metre away used to lift
                            // the limit altogether, and every table has bottles.
                            let turn = *self.physics.bodies[p.body].rotation();
                            let skin = SharedShape::capsule_y((half - PLAYER_RADIUS).max(0.), PLAYER_RADIUS + FOOT_TOUCH);
                            let filter = player_query(&self.physics, p.collider);
                            let touched: Vec<RigidBodyHandle> = [before, after]
                                .into_iter()
                                .flat_map(|at| self.physics.intersect_shape(Pose::from_parts(at, turn), &skin, filter))
                                .filter_map(|(_, c)| c.parent())
                                .filter(|b| !self.physics.bodies[*b].is_fixed())
                                .collect();
                            // (Struck by something that is not still, the speed it has now is its own.)
                            let (thrown, own) = if thrown && !touched.is_empty() { (false, along) } else { (thrown, own) };
                            let push = touched
                                .iter()
                                .map(|b| {
                                    let v = old.local(self.physics.bodies[*b].velocity_at_point(after));
                                    Vector::new(v.x, 0., v.z).length()
                                })
                                .fold(0f32, f32::max);
                            let most = own.max(FOOT_SPEED + push);
                            // (`kept` has been through the envelope: a body with a pace of its own beyond that stays its
                            // business. A push is ours at any length: it was let through at the envelope's 10 m/s up to 2.34.91.)
                            let (foot, over) = foot_stride(before, kept, most);
                            let slowed = (shoved || thrown) && along > most;
                            if over || slowed {
                                kept = foot;
                                clamped = true;
                                self.foot_clamps += 1;
                                if fast {
                                    tripped = None; // dealt with here: nothing for the envelope to stop
                                }
                                if slowed {
                                    let rb = &mut self.physics.bodies[p.body];
                                    rb.set_linvel(rb.linvel() * (most / along), true);
                                }
                            }
                        }
                    }
                    if tilted {
                        kept = if fast || clamped { before + old.rotation * (kept - before) } else { after };
                    }
                    let mut frame = p.walk_frame(self.library_door, kept);
                    let up = frame.up();
                    if p.tumble.is_none() && (old.rotation != frame.rotation || frame.bend_floor.is_some()) {
                        // Rotate the solver's response into the next tangent plane.
                        let rb = &mut self.physics.bodies[p.body];
                        let mut v = old.local(rb.linvel());
                        // Only the tiny normal component at seams of the chord
                        // plates needs correction. A jump releases this constraint.
                        if let Some(floor) = frame.bend_floor.or(old.bend_floor)
                            && p.grounded && p.launch && v.y.abs() < 2.
                        {
                            let lift = floor + half + 0.003 - frame.level;
                            if lift.abs() < 0.035 {
                                kept += up * lift;
                                frame.level += lift;
                                v.y = 0.;
                                clamped = true;
                            }
                        }
                        rb.set_rotation(frame.rotation, true);
                        rb.set_linvel(frame.rotation * v, true);
                    }
                    let feet = frame.level - half;
                    // The stock footing (PlayerCollisionGrounded): a ball of 0.15 round the feet.
                    let probe = SharedShape::ball(0.15);
                    // What is under the feet: anything at all (`stood`), and anything that holds a body
                    // up in its own right (`held_up`: not a prop in somebody's hands, not a flying
                    // operator).
                    let (mut stood, mut held_up, mut deck) = (false, false, None);
                    for (collider, _) in self.physics.intersect_shape(
                        Pose::from_translation(kept - up * half),
                        probe.as_ref(),
                        player_query(&self.physics, p.collider),
                    ) {
                        stood = true;
                        held_up |= !airy.contains(&collider);
                        deck = deck.or(self.physics.colliders[collider].parent().filter(|b| decks.contains(b)));
                    }
                    p.deck = match (stood, deck, p.deck) {
                        (true, Some(body), _) => Some((body, 0.)),
                        (false, _, Some((body, air))) if p.tumble.is_none() && air + 1. / (TICK_HZ as f32) < DECK_AIR => Some((body, air + 1. / TICK_HZ as f32)),
                        _ => None,
                    };
                    // The stock controller's footing: true while something is under the feet and for a
                    // tenth of a second after; not for a tenth of a second after a jump.
                    // (2.25 motion) ...and none on the way up from a jump: brushing a ledge's lip while still rising made
                    // the body stand there for a few steps at the ground's gravity (0.3 m higher), and whether the
                    // 0.15 m ball reaches a fence's top corner went by millimetres (the stand: the world missed it by
                    // 4.5 mm, the client's foresight touched it, 50 cm of correction). Until the jump stops rising
                    // (its ceiling, its apex) the half step left keeps the footing off; old clients read it as before.
                    let rising = self.physics.bodies[p.body].linvel().dot(up) > 0.;
                    let off = p.ground_off - 1. / TICK_HZ as f32;
                    p.ground_off = if p.ground_off > 0. && rising { off.max(0.5 / TICK_HZ as f32) } else { off.max(0.) };
                    p.ground_hold -= 1. / TICK_HZ as f32;
                    if p.ground_off <= 0. && stood {
                        p.ground_hold = 0.1;
                        p.grounded = true;
                        // A jump is taken from real footing only: a plank in a friend's hands can be
                        // flown up under the feet faster than the jumper comes down.
                        p.launch = held_up;
                    }
                    if p.ground_hold < 0. {
                        p.grounded = false;
                    }
                    match p.footing {
                        Some((_, warp)) if warp == p.warp && !held_up => {
                            let floor = p.footing.unwrap().0;
                            if feet > floor + ENVELOPE_RISE {
                                kept -= up * (feet - floor - ENVELOPE_RISE);
                                let rb = &mut self.physics.bodies[p.body];
                                let v = rb.linvel();
                                if v.dot(up) > 0. {
                                    rb.set_linvel(v - up * v.dot(up), true);
                                }
                                tripped = Some("rise");
                            }
                        }
                        // Standing on something, just teleported, or first step on foot: this is the new footing.
                        _ => p.footing = Some((feet, p.warp)),
                    }
                    if tripped.is_some() || clamped {
                        self.physics.bodies[p.body].set_translation(kept, true);
                    }
                    if let Some(door) = self.library_door
                        && !p.behind_glass(library_door, self.physics.bodies[p.body].translation())
                        && !p.in_film(library_door, self.physics.bodies[p.body].translation())
                        && !p.in_dawn(library_door, self.physics.bodies[p.body].translation())
                        && !p.in_midnight(library_door, self.physics.bodies[p.body].translation())
                        && !p.under_ice(library_door, self.physics.bodies[p.body].translation())
                        && !p.aloft(library_door, self.physics.bodies[p.body].translation())
                        && p.walk_doorway(&mut self.physics, door, before)
                    {
                        self.revision += 1;
                    }
                }
                // Seated, riding or flying: wherever they get off is where they stand.
                None => {
                    p.footing = None;
                    p.deck = None;
                }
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
            let mut pos = self.physics.bodies[p.body].translation();
            let origin = self.map.origin;
            let wing = p.wing.and_then(|room| self.map.quest.as_ref().map(|q| (q, room)));
            let mut library = self.library_door.filter(|_| p.in_doorway());
            let town = p.behind_glass(library, pos);
            let film = p.in_film(library, pos);
            let dawn = p.in_dawn(library, pos);
            let midnight = p.in_midnight(library, pos);
            let water = p.under_ice(library, pos);
            if p.aloft(library, pos) {
                // Over the estate and nowhere else; what is under it is the estate's own.
                library = None;
                if Self::road_cross(&self.road, origin, !self.quest.party.running() && !p.role.flying && p.tumble.is_none(), tick, &mut self.physics, p, *actor, self.library_door) {
                    self.revision += 1;
                }
            } else if library.is_none() && wing.is_none() && Self::road_cross(&self.road, origin, !self.quest.party.running() && !p.role.flying && p.tumble.is_none() && p.seat.is_none(), tick, &mut self.physics, p, *actor, self.library_door) {
                self.revision += 1;
            }
            let recovery_y = if water { self.map.origin[1] - 20. } else if town || film || dawn || midnight { self.map.origin[1] + GLASS_AT[1] - 12. } else { library.map_or(origin[1] - 15., |door| door.y + LIBRARY_RECOVERY_Y) };
            if !pos.is_finite() || pos.y < recovery_y {
                if library.take().is_some() {
                    p.set_doorway(&mut self.physics, false);
                    if p.tumble.is_none() {
                        self.physics.bodies[p.body].set_rotation(Rotation::IDENTITY, true);
                    }
                    self.revision += 1;
                }
                pos = match wing {
                    Some((quest, room)) => self.map.point(quest.rooms[room].spawns[0]),
                    None if p.mine => self.map.point(PRISON_AT) + Vector::Y,
                    None => self.map.point(self.map.arrivals[p.arrival]) + Vector::Y * 0.4,
                };
                self.physics.bodies[p.body].set_linvel(Vector::ZERO, true);
                p.footing = None;
            }
            // The deep galleries extend beyond the estate fence.
            if water && library.is_some() {
                let centre = self.map.point(WATER_AT);
                pos.x = pos.x.clamp(centre.x - WATER_REACH, centre.x + WATER_REACH);
                pos.z = pos.z.clamp(centre.z - WATER_REACH, centre.z + WATER_REACH);
            } else if midnight && library.is_some() {
                let centre = self.map.point(MIDNIGHT_AT);
                let d = Vector::new(pos.x - centre.x, 0., pos.z - centre.z);
                if d.length_squared() > MIDNIGHT_RIM * MIDNIGHT_RIM {
                    pos -= d - d.normalize() * (MIDNIGHT_RIM - PLAYER_RADIUS);
                }
            } else if dawn && library.is_some() {
                let centre = self.map.point(DAWN_AT);
                pos.x = pos.x.clamp(centre.x - DAWN_REACH, centre.x + DAWN_REACH);
                pos.z = pos.z.clamp(centre.z - DAWN_REACH, centre.z + DAWN_REACH);
            } else if film && library.is_some() {
                let centre = self.map.point(FILM_AT);
                pos.x = pos.x.clamp(centre.x - FILM_HALF[0] - 1., centre.x + FILM_HALF[0] + 1.);
                pos.z = pos.z.clamp(centre.z - FILM_HALF[1] - 1., centre.z + FILM_HALF[1] + 1.);
            } else if town && library.is_some() {
                let centre = self.map.point(GLASS_AT);
                pos.x = pos.x.clamp(centre.x - GLASS_REACH, centre.x + GLASS_REACH);
                pos.z = pos.z.clamp(centre.z - GLASS_REACH, centre.z + GLASS_REACH);
            } else if let Some(door) = library {
                let centre = well_origin(door);
                let local = pos - centre;
                let south = if (-46. ..=-36.).contains(&local.y) && local.x.abs() < 1.45 { 19.5 } else { ABYSS_LIMIT };
                pos.x = pos.x.clamp(centre.x - ABYSS_LIMIT, centre.x + ABYSS_LIMIT);
                let north = if in_hour_wheel(local) || in_workshop(local) { 99. } else { ABYSS_LIMIT };
                pos.z = pos.z.clamp(centre.z - south, centre.z + north);
            } else if self.jail.stows(*actor) {
                // (In the cart, or under the hill: prison_ways.rs says where.)
            } else if p.mine {
                let centre = self.map.point(PRISON_AT);
                pos.x = pos.x.clamp(centre.x - self.jail.west(self.tick) + 0.3, centre.x + PRISON_HALF[0] - 0.3);
                pos.z = pos.z.clamp(centre.z - PRISON_HALF[1] + 0.3, centre.z + PRISON_HALF[1] - 0.3);
            } else {
                let bounds = wing.map_or(self.map.bounds, |(quest, _)| quest.bounds);
                pos.x = pos.x.clamp(origin[0] + bounds[0] + 0.3, origin[0] + bounds[2] - 0.3);
                pos.z = pos.z.clamp(origin[2] + bounds[1] + 0.3, origin[2] + bounds[3] - 0.3);
            }
            let rb = &mut self.physics.bodies[p.body];
            if self.quest.party.pond() && self.quest.party.active(*actor) && wing.is_none() {
                let [left, near, right, far] = POND_BOUNDS;
                let x = pos.x.clamp(origin[0] + left, origin[0] + right);
                let z = pos.z.clamp(origin[2] + near, origin[2] + far);
                if x != pos.x || z != pos.z {
                    let mut v = rb.linvel();
                    if x != pos.x { v.x = 0.; }
                    if z != pos.z { v.z = 0.; }
                    rb.set_linvel(v, true);
                    pos.x = x;
                    pos.z = z;
                }
            }
            if let Some(seat) = p.seat {
                pos = self.map.point(self.map.seats[seat].position) + Vector::Y * 1.4;
            }
            rb.set_translation(pos, true);
            if player_trace() {
                let v = rb.linvel();
                eprintln!("PLAYERTRACE T {:.1} {tick} {actor} {:.4} {:.4} {:.4} {:.3} {:.3} {:.3} {}", wall_ms(), pos.x, pos.y, pos.z, v.x, v.y, v.z, p.applied_seq);
            }
        }
        self.jail_step();
        self.stage_fence_step();
        self.party_step();
        self.step_stall_cat();
        self.goods_step();
        self.bar_step();
        self.tree_step();
        self.presents_step();
        self.step_fox();
        self.festive_step(); // Check the final corrected positions, including seated bodies.
        self.fire_step();
        if let Some(stamp) = self.activities.photobooth.shutter(self.tick) {
            self.record_portrait(stamp);
        }
        if phys_trace() {
            self.phys_trace();
        }
    }
    /// RED_PHYS_TRACE=1: the wall clock of every step whose physical results differ from the step before (a puff of
    /// snow, a lump's state or snowman, a cup, a festive item or event, a knock-down), for the stand's latency checks.
    fn phys_trace(&self) {
        use std::collections::HashMap;
        use std::sync::Mutex;
        static LAST: std::sync::OnceLock<Mutex<HashMap<(String, &'static str), String>>> = std::sync::OnceLock::new();
        let snow = serde_json::to_value(&self.snow).unwrap_or_default();
        let lumps: Vec<String> = snow["lumps"].as_array().map_or(vec![], |l| l.iter().map(|x| format!("{}/{}", x[1], x[2])).collect());
        let festive = self.festive_snapshot();
        let keys: [(&'static str, String); 6] = [
            ("puff", snow["serial"].to_string()),
            ("lumps", lumps.join(",")),
            ("men", snow["men"].to_string()),
            ("drinks", serde_json::to_string(&self.drinks).unwrap_or_default()),
            ("festive", format!("{}{}", festive["items"], festive["events"])),
            ("tumble_hits", serde_json::to_string(&self.tumble_hits).unwrap_or_default()),
        ];
        let mut last = LAST.get_or_init(Default::default).lock().unwrap();
        for (key, value) in keys {
            let slot = last.entry((self.room.clone(), key)).or_default();
            if *slot != value {
                if !slot.is_empty() {
                    eprintln!("PHYSTRACE {:.1} {} {key}", wall_ms(), self.tick);
                }
                *slot = value;
            }
        }
    }
    pub fn snapshot(&self) -> Value {
        let props = self.props_snapshot();
        let players = self.players.iter().map(|(actor,p)| {
            let mut row = json!({"actor":actor,"name":p.name,"costume":p.costume,"colors":p.colors,"role":p.role,"pitch":p.input.as_ref().map_or(0.,|i|i.pitch),"look":p.look,"fov":p.input.as_ref().map_or(75.,|i|if i.fov==0.{75.}else{i.fov}),"expressions":p.expressions,"position":(self.physics.bodies[p.body].translation() + self.physics.bodies[p.body].rotation() * Vector::Y * p.lift()).to_array(),"velocity":self.physics.bodies[p.body].linvel().to_array(),"yaw":p.input.as_ref().map_or(0.,|i|i.yaw),"ack":p.applied_seq,"motor":p.wire(),"crouched":p.crouched,"tumbling":p.tumble.is_some(),"spin":p.tumble.map(|_|rounded(self.physics.bodies[p.body].rotation().to_array(),1e4)),"whirl":p.tumble.map(|_|rounded(self.physics.bodies[p.body].angvel().to_array(),100.)),"riding":self.activities.riding(actor) || self.jail.stows(*actor),"grab":p.grab.as_ref().map(|g|g.prop),"wing":if p.mine {self.map.quest.as_ref().map(|q|q.rooms.len())} else {p.wing},"warp":p.warp,"gain":p.gain,"removed":p.removed,"tokens":self.tokens(*actor),"seat":p.seat});
            Self::host_suit_row(p, &mut row);
            self.robe_row(*actor, p, &mut row);
            if let Some(clock) = self.floor_clock(*actor, p) {
                row["role"]["floor_clock"] = clock;
            }
            // Only maps with an installed library can accept a crossing. For those
            // maps send an explicit false as well so reliable patches clear on exit.
            if self.library_door.is_some() {
                row["doorway"] = json!(p.in_doorway());
                if let Some(spot) = self.moon_light_of(p) {
                    row["moon_light"] = json!(spot);
                }
                self.hour_row(*actor, p, &mut row);
                self.finery_row(*actor, p, &mut row);
            }
            // A local contact is constant throughout a hold. Send it once per change,
            // including an explicit null on release for incremental player patches.
            self.evening_row(p, &mut row);
            row["goods"] = self.goods_row(*actor);
            self.bar_row(*actor, p, &mut row);
            row["present"] = self.present_row(&p.name);
            row["grip"] = json!(p.grab.as_ref().map(|g| rounded(g.surface.to_array(), 1e3)));
            // The adapter includes this player's row with its tick and applied input in event 186.
            // Absent on idle rows and on older worlds. The shared NP01 prop layout does not change.
            if let Some(hand) = self.hand_prop_sample(p, &props) {
                row["hand_prop"] = hand;
            }
            // (2.30, players_kick.rs) The ping each player reports (null until the first report), and the host's reason.
            row["ping"] = p.ping.map_or(Value::Null, |ms| json!(ms.round() as u32));
            // A stale or absent measurement is unknown. Send null explicitly so a
            // state patch clears the previous reading even when other fields stay put.
            if p.ping.is_some() {
                row["loss"] = json!(p.loss_permille.filter(|_| self.tick.saturating_sub(p.ping_at) < crate::ticks(10.)));
            }
            if p.removed {
                row["removed_reason"] = json!(p.removed_reason);
            }
            // Ground contact alone does not imply a jump surface. Keep the existing motor layout.
            if p.grounded && !p.launch {
                row["launch"] = json!(false);
            }
            // Remote players keep the legacy visual centre. Their collision capsule can be
            // shorter, even mid-crouch before the next full snapshot.
            row["crawl_impulse"] = json!(p.crawl_impulse);
            row["crawling"] = json!(p.crawling);
            if p.low {
                row["low"] = json!(true);
            }
            // While the hall is turned down every row says how loud it is heard (100: not covered). The adapter's patches
            // never remove a key, so a row that stopped being hushed must say 100 rather than drop it; back at 100 for
            // everybody the key is left out and clients go by host_hall.hush (100: nobody hushed).
            if self.effective_hush() < 100 {
                row["hushed"] = json!(self.hushed(*actor).unwrap_or(100));
            }
            // On the express: where in it (motion.rs). Absent elsewhere and on older worlds.
            let deck = self.deck_row(p);
            if p.commands.active && p.input.as_ref().is_some_and(|i| i.deck) {
                let tail = deck.clone().unwrap_or(json!([-1, 0, 0, 0, 0, 0, 0, 0]));
                if let (Some(motor), Some(tail)) = (row["motor"].as_array_mut(), tail.as_array()) {
                    motor.extend(tail.iter().cloned());
                }
            }
            if p.commands.active && p.light {
                if let Some(motor) = row["motor"].as_array_mut() {
                    motor.extend([json!(p.winged() as u8), json!(p.wings)]);
                }
            }
            if let Some(deck) = deck {
                row["deck"] = deck;
            }
            row
        }).collect();
        let mut state = json!({"protocol":PROTOCOL,"authority":"native_server","room":self.room,"epoch":self.epoch,"tick":self.tick,"revision":self.revision,"open":self.open,"capacity":HUMAN_LIMIT,"paused_empty":self.players.is_empty(),"map":{"name":self.map.name,"sha256":self.map.glb_sha256,"source_commit":self.map.source_commit,"origin":self.map.origin,"bounds":self.map.bounds},"players":[],"stage_roles":{"broadcast":self.broadcast,"microphone":self.microphone_owner,"fireworks_until":self.fireworks_until,"fireworks_seconds":self.fireworks_seconds,"dj_position":self.map.point(DJ_POSITION).to_array(),"dj_track":self.dj_track},"hall_lights":self.hall_lights_snapshot(),"hall_music":self.hall_music_snapshot(),"festive":self.festive_snapshot(),"drinks":&self.drinks,"snow":&self.snow,"tumble_hits":&self.tumble_hits,"props":[],"quest":self.quest_snapshot(),"screen":self.screen_snapshot(),"screen_play":self.screen_play_snapshot(),"screen_ready":self.screen_ready_snapshot(),"seats":&self.seats[..],"stamp":self.stamp,"properties":self.activities.properties(self.tick),"implemented":["native_capsule_physics","movement","seats","post_stamp","gifts","festival","midnight_post","encore","winterglass_line","train","train_round","train_ticket","ice","outdoor_seats","third_chairs","court_logs","stall","festive","festive_props","hand_sparklers","festive_petards","stall_gifts","gift_slots","snow","snow_shatter","snow_impact","throw","throw_aim","colors","screen","tick_input","deck","crawl","ping","packet_loss","kick","hall_lights_dj","hall_scenes_more","ledger","host_coins","role_set"],"unsupported":["base_repo_campaign","ragdoll","enemies","item_grabbing"]});
        // (Beside the macro: it is at its nesting limit.)
        state["screen_work"] = self.screen_work_snapshot();
        state["screen_net"] = self.screen_net_snapshot();
        state["sparks"] = Value::Array(self.festive.sparks());
        state["fox"] = self.fox_snapshot();
        state["goods"] = self.goods_told(false);
        state["goods_out"] = self.goods_told(true);
        state["tree"] = self.tree_shown();
        state["new_year"] = self.year_told();
        state["ornaments"] = self.ornaments_told();
        state["presents"] = self.presents_told();
        state["present_shakes"] = self.present_shakes_told();
        state["hoist"] = self.hoist_told();
        state["goods_prices"] = self.goods_prices();
        self.bar_put(&mut state);
        state["postcards"] = json!(!self.goods.cards_off);
        state["salutes"] = json!(!self.goods.salutes_off);
        state["cups"] = Value::Array(self.cup_rows());
        state["mod"] = json!(WORLD_MOD.as_str());
        state["mod_old"] = json!({"ru": old_mod()["ru"], "en": old_mod()["en"]});
        state["implemented"].as_array_mut().unwrap().extend([json!("quest_time"), json!("free_sparklers"), json!("free_gift_sparklers"), json!("goods"), json!("one_bag"), json!("great_tree"), json!("presents"), json!("teams_board"), json!("fox"), json!("host_suits"), json!("screen_clear"), json!("grinch"), json!("snow_tunnel"), json!("frost_pair")]);
        if bar_on() { state["implemented"].as_array_mut().unwrap().push(json!("bar")); }
        if bar_on() && !self.glasses.is_empty() {
            state["implemented"].as_array_mut().unwrap().push(json!("glasses"));
            state["glasses"] = self.bar_glass_rows();
        }
        if self.library_door.is_some() {
            state["implemented"].as_array_mut().unwrap().extend([json!("clock_gravity"), json!("clock_tunnel")]);
        }
        self.titles_put(&mut state);
        self.evening_put(&mut state);
        self.wishes_put(&mut state);
        self.moon_put(&mut state);
        self.hour_put(&mut state);
        self.finery_put(&mut state);
        self.glass_put(&mut state);
        self.water_put(&mut state);
        self.road_put(&mut state);
        self.film_put(&mut state);
        self.dawn_put(&mut state);
        self.midnight_put(&mut state);
        self.jail_put(&mut state);
        state["players"] = Value::Array(players);
        if let Some(archive) = self.photos.snapshot() {
            state["photo_archive"] = archive;
        }
        state["host_hall"] = self.host_hall_snapshot();
        // 2.31: the karaoke evening (karaoke.rs); older worlds leave both out (the client then hides karaoke).
        state["karaoke"] = self.karaoke_snapshot();
        state["karaoke_notes"] = self.karaoke_notes_snapshot();
        // 2.31: the score ledger's newest lines and a requested page (score_ledger.rs); older worlds leave it out.
        state["ledger"] = self.ledger_snapshot();
        state["props"] = Value::Array(props);
        // 2.30: the host may look in on a quest room («Туда», host_visit.rs); older worlds leave this out.
        state["host_visit"] = json!(true);
        state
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
            // The estate's own: the snow behind the glass (winter_glass.rs) is in the other space.
            .filter(|(_, c)| c.shape().as_trimesh().is_some() && c.collision_groups() == ground_groups())
            .collect();
        assert!(surfaces.len() >= 3);
        assert_eq!(surfaces.len(), map.meshes.len());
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
mod snow_ground {
    //! The drifts, the embankment and the gallery's deck are what the client draws (Mod/Grounds/terrain.json,
    //! Authoring/snow_grounds.py) and collides with; the server must stand people and things on the very same shapes.
    use super::*;
    fn terrain() -> Value {
        serde_json::from_slice(include_bytes!("../../Mod/Grounds/terrain.json")).unwrap()
    }
    fn vertex(part: &Value, k: &Value) -> [f32; 3] {
        let p = &part["vertices"][k.as_u64().unwrap() as usize];
        [0, 1, 2].map(|i| p[i].as_f64().unwrap() as f32)
    }
    #[test]
    fn what_is_drawn_is_what_is_stood_on() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut room = Room::new("drifts".into(), map.clone(), 1).unwrap();
        // (the broad phase that rays are cast against is laid by the first step, and a room steps with somebody in it)
        room.open = true;
        room.join(1, "looker".into()).unwrap();
        room.step();
        let looker = room.players[&1].collider;
        let terrain = terrain();
        let parts: Vec<&Value> = terrain["parts"].as_array().unwrap().iter().filter(|p| p["collide"] == true).collect();
        assert!(parts.len() >= 3, "drifts, embankment and the gallery's deck");
        for part in parts {
            let name = part["name"].as_str().unwrap();
            let mesh = map.meshes.iter().find(|m| m.name == name).unwrap_or_else(|| panic!("{name} is not in the server's map: run Server/export_map.py"));
            // (On the great tree's square both cut the same triangles out and lay the same new ones: Server/data/great_tree.json, GreatTree.Clear in the mod.)
            let cut = tree_plan().cut.iter().find(|c| c.part == name);
            assert_eq!(mesh.vertices.len(), part["vertices"].as_array().unwrap().len() + cut.map_or(0, |c| c.vertices.len()), "{name}: the server's is not the one drawn");
            assert_eq!(mesh.triangles.len(), part["triangles"].as_array().unwrap().len() + cut.map_or(0, |c| c.triangles.len()) - cut.map_or(0, |c| c.gone.len()), "{name}: the server's is not the one drawn");
            assert_eq!(mesh.snow, part["snow"] == true, "{name}");
            let triangles = part["triangles"].as_array().unwrap();
            assert!(
                room.physics.colliders.iter().any(|(_, c)| c.shape().as_trimesh().is_some_and(|t| t.vertices().len() == mesh.vertices.len() && t.vertices()[0] == map.point(mesh.vertices[0]))),
                "{name}: the server does not collide with it"
            );
            // (The gallery's timber, solid since 2.28.3, is the frame under its deck: every face of it that looks up lies
            // under the deck, the line's road deck or more timber, so there is nothing of it to measure from above. That it
            // is the one drawn and that the server collides with it is checked above. 2.28.3 test fix.)
            if part["snow"] != true {
                continue;
            }
            let (mut checked, mut covered, mut moraine) = (0, 0, 0);
            for (_, t) in triangles.iter().enumerate().step_by(triangles.len() / 60 + 1).filter(|(k, _)| cut.is_none_or(|c| !c.gone.contains(k))) {
                let [a, b, c] = [0, 1, 2].map(|k| vertex(part, &t[k]));
                let middle = [(a[0] + b[0] + c[0]) / 3., (a[1] + b[1] + c[1]) / 3., (a[2] + b[2] + c[2]) / 3.];
                // (where it lies under the plain, the plain is what is stood on)
                if middle[1] < -0.28 {
                    continue;
                }
                // (Under and before the bar it is pressed down, here and in the mod by one rule: bar_place.rs.)
                if bar_plan().level.iter().any(|l| l.holds(middle[0], middle[2], 0.35)) {
                    continue;
                }
                let from = map.point([middle[0], middle[1] + 2., middle[2]]);
                let (_, fall) = room.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 4., true, QueryFilter::default().exclude_sensors().exclude_collider(looker)).unwrap_or_else(|| panic!("{name}: nothing under {middle:?}"));
                // (a trunk or a prop standing in the snow, or the bank of the line a little further on inside a
                // curve, is met first: the snow lies round it or under it, it is not missing)
                if fall < 1.97 {
                    // (2.28.3: the estate model's own moraine, drawn from the GLB all along and solid on the server since, rises
                    // over the south end of the embankment: there the moraine is the ground drawn and stood on, not something
                    // standing in the snow, and it does not count against the share below. 2.28.3 test fix.)
                    let (hit, _) = room.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 4., true, QueryFilter::default().exclude_sensors().exclude_collider(looker)).unwrap();
                    let over = room.physics.colliders[hit].shape().as_trimesh().map(|t| t.vertices().len());
                    if over.is_some() && map.meshes.iter().any(|m| m.name == "Glasswater creek and moraine" && Some(m.vertices.len()) == over) {
                        moraine += 1;
                    } else {
                        covered += 1;
                    }
                    continue;
                }
                assert!((fall - 2.).abs() < 0.03, "{name}: at {middle:?} the ground is {:.3} m from where it is drawn", 2. - fall);
                if mesh.snow {
                    let foot = map.point(middle);
                    // (or it lies under a roof: the long tunnel's portal stands over the end of the embankment)
                    assert!(map.snowy(foot.x, foot.y, foot.z) || map.roofed(foot.x, foot.y, foot.z), "{name}: {middle:?} is snow one packs a snowball on");
                }
                checked += 1;
            }
            assert!(checked > 10 && covered * 4 < checked, "{name}: only {checked} points above the plain ({covered} under something else, {moraine} under the moraine)");
        }
    }
    #[test]
    fn one_stands_on_top_of_a_drift_and_of_the_embankment() {
        let terrain = terrain();
        for name in ["Grounds drifts", "Grounds embankment"] {
            let part = terrain["parts"].as_array().unwrap().iter().find(|p| p["name"] == name).unwrap();
            // The highest point that is not too steep to stand on: the top of a drift, the embankment's shoulder.
            let top = part["vertices"].as_array().unwrap().iter().map(|v| [0, 1, 2].map(|i| v[i].as_f64().unwrap() as f32)).filter(|v| v[1] < 3.5 && v[0].abs() < 44. && v[2] > -66. && v[2] < 30.).max_by(|a, b| a[1].total_cmp(&b[1])).unwrap();
            let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
            map["arrivals"][0] = json!([top[0], top[1] + 0.6, top[2]]);
            let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
            let mut r = Room::new("drift".into(), map.clone(), 1).unwrap();
            r.open = true;
            r.join(1, "walker".into()).unwrap();
            for _ in 0..crate::ticks(3.) {
                r.step();
            }
            let feet = r.physics.bodies[r.players[&1].body].translation().y - r.players[&1].half();
            let drawn = map.point(top).y;
            assert!((feet - drawn).abs() < 0.12, "{name}: feet {feet:.2}, the snow drawn at {drawn:.2} ({top:?})");
            assert!(map.snowy(map.point(top).x, feet, map.point(top).z), "{name}: one packs snow up there");
        }
    }
}

/// The player as a step began (its own body and legs): what a step run on a wrong guess is undone to.
#[derive(Clone, Debug)]
struct Undo {
    at: Vector,
    v: Vector,
    motor: crate::motor::Motor,
    grounded: bool,
    launch: bool,
    ground_hold: f32,
    ground_off: f32,
    coyote: f32,
    jump_buffer: f32,
    jump_cooldown: f32,
    jump_pending: bool,
    gravity: f32,
    crouched: bool,
    crouch_hold: f32,
    crouch_rest: f32,
    tumble_lock: f32,
    footing: Option<(f32, u32)>,
    warp: u32,
    doorway: bool,
    high: bool,
    aloft: bool,
    gliding: bool,
    wings: f32,
}

/// (2.24 int) A step was run on a guessed tick that came otherwise (a press, a turn, keys let go): the player is put
/// back as it was before that step (the guessed steps are the newest), so the ticks run again exactly as its client ran them (a press at a landing
/// otherwise came a step late or after a step too many, and the hop was another: 35 cm in the stand at no delay).
/// Others see the body go back by those steps. Not across a seat, a fall, a warp, a change of posture or a ride in the train.
fn undo_guess(p: &mut Player, physics: &mut PhysicsWorld, index: u32) {
    let Some(at) = p.guess_log.iter().position(|g| g.0 == index) else { return };
    let (_, u) = p.guess_log.drain(at..).next().unwrap();
    // (2.28 reg-b) Nor on a moving carriage: the step's world position is behind the carriage by the time the tick comes
    // (4.6 m/s: ~9 cm a tick), so putting it back threw the rider along the carriage and, at its end boards, off it.
    if u.warp != p.warp || u.crouched != p.crouched || p.tumble.is_some() || p.seat.is_some() || p.deck.is_some() || p.role.flying {
        return;
    }
    if u.doorway != p.in_doorway() {
        p.set_doorway(physics, u.doorway);
        p.high = u.high;
        if u.aloft {
            p.aloft_now = true;
            physics.colliders[p.collider].set_collision_groups(p.walk_groups());
        }
    }
    (p.gliding, p.wings) = (u.gliding, u.wings);
    let rb = &mut physics.bodies[p.body];
    rb.set_translation(u.at, true);
    rb.set_linvel(u.v, true);
    (p.motor, p.grounded, p.launch, p.ground_hold, p.ground_off, p.coyote) = (u.motor, u.grounded, u.launch, u.ground_hold, u.ground_off, u.coyote);
    (p.jump_buffer, p.jump_cooldown, p.jump_pending, p.gravity) = (u.jump_buffer, u.jump_cooldown, u.jump_pending, u.gravity);
    (p.crouch_hold, p.crouch_rest, p.tumble_lock, p.footing) = (u.crouch_hold, u.crouch_rest, u.tumble_lock, u.footing);
    if player_trace() {
        eprintln!("PLAYERTRACE U {:.1} undid the step guessed for tick {index}", wall_ms());
    }
}

#[cfg(test)]
mod stock_feel {
    //! The walker against the game's own controller (v0.5.4, measured step by step in the venue):
    //! what a jump is, when it may be taken, and the tumble.
    use super::*;
    fn room(x: f32) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        // The platform at x=27.2 has a level, unobstructed northbound lane for
        // stride comparisons. Drifts now cover the old lane west of the shop.
        map["arrivals"][0] = json!([x, 0.55, -51.0]);
        let mut r = Room::new("feel".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        r.join(1, "walker".into()).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    struct Walker { r: Room, seq: u32 }
    impl Walker {
        fn new() -> Self { Self { r: room(16.), seq: 0 } }
        fn platform() -> Self { Self { r: room(27.2), seq: 0 } }
        fn tick(&mut self, input: Input) {
            self.seq += 1;
            self.r.input(1, Input { seq: self.seq, ..input }).unwrap();
            self.r.step();
        }
        fn at(&self) -> Vector { self.r.physics.bodies[self.r.players[&1].body].translation() }
        fn feet(&self) -> f32 { self.at().y - self.r.players[&1].half() }
        fn p(&self) -> &Player { &self.r.players[&1] }
    }
    const FORWARD: [f32; 2] = [0., 1.];
    #[test]
    fn the_snowy_shop_approach_can_be_crossed_on_foot_without_jumping() {
        let mut w = Walker { r: room(14.45), seq: 0 };
        let start = w.at();
        assert!(w.p().grounded && w.r.map.snowy(start.x, w.feet(), start.z));
        // Walk the gap between the yard fence and the photo booth, then
        // turn towards the shop. Keep both feet on the ground throughout.
        for goal in [[14.45, 0., -28.5], [17.35, 0., -25.]] {
            let target = w.r.map.point(goal);
            for _ in 0..crate::ticks(15.) {
                let delta = target - w.at();
                let d = delta.x.hypot(delta.z);
                if d < 0.15 { break; }
                w.tick(Input { direction: [delta.x/d, delta.z/d], ..Default::default() });
            }
            let at = w.at();
            assert!((target.x-at.x).hypot(target.z-at.z) < 0.15 && w.p().grounded && w.r.map.snowy(at.x, w.feet(), at.z), "{goal:?} reached {at:?}");
        }
        w.r.action(1, Action::SnowMake).expect("pack snow outside the shop");
        assert_eq!(w.r.envelope_trips, [0; 2]);
    }
    #[test]
    fn the_stock_jump() {
        let mut w = Walker::new();
        let floor = w.feet();
        let (mut apex, mut air, mut landed) = (0f32, 0, false);
        for tick in 0..crate::ticks(40. / 30.) {
            w.tick(Input { jump: tick < crate::ticks(0.1), ..Default::default() });
            apex = apex.max(w.feet() - floor);
            if w.feet() - floor > 0.02 && !landed { air += 1 } else if tick > crate::ticks(0.2) { landed = true }
        }
        assert!((apex - 1.474).abs() < 0.02, "1.474 m in the stock game; here {apex:.3}");
        assert!((crate::ticks(0.63)..=crate::ticks(0.73)).contains(&air), "0.68 s in the air in the stock game; here {} ticks", air);
    }
    #[test]
    fn a_rejected_command_does_not_acknowledge_an_unapplied_input() {
        let mut w = Walker::new();
        let cmds = crate::commands::Commands { first: 1, runs: vec![[0., 0., 0., 0., 0., 65.]] };
        assert!(w.r.input(1, Input { seq: 1, cmds: Some(cmds), ..Default::default() }).is_err());
        w.r.step();
        assert_eq!(w.p().applied_seq, 0);
        w.tick(Input { direction: FORWARD, ..Default::default() });
        assert_eq!(w.p().applied_seq, 1);
    }
    #[test]
    fn ticks_sent_ahead_are_run_one_a_step_and_jump_on_their_own_tick() {
        // The same run (a sprint, a jump on the 30th tick) as the latest sample each step, and as numbered ticks
        // that come two ahead of the world, each packet repeating the ones before: the world runs them one a
        // step, so the two bodies go exactly alike.
        let (mut a, mut b) = (Walker::new(), Walker::new());
        let command = |i: u32| [0., 1., 0., 0., if i == 29 { 5. } else { 4. }, 1.];
        for tick in 0..60u32 {
            a.tick(Input { direction: FORWARD, sprint: true, jump: tick == 29, ..Default::default() });
            b.seq += 1;
            let runs = (tick.saturating_sub(2)..tick + 3).map(command).collect();
            b.r.input(1, Input { seq: b.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + tick.saturating_sub(2), runs }), ..Default::default() }).unwrap();
            b.r.step();
            assert!((a.at() - b.at()).length() < 1e-4, "tick {tick}: {:?} vs {:?}", a.at(), b.at());
            let wire = b.p().wire();
            assert_eq!(wire.len(), a.p().wire().len() + 2, "only a client that sends ticks gets their number");
            assert_eq!(wire[wire.len() - 2], (100 + tick) as f32);
        }
        assert!(b.p().commands.stalls == 0 && b.p().commands.drops == 0);
        // Past the last tick sent: the world goes on with what was asked last, and says it had no tick to run.
        for _ in 0..3 {
            b.r.step();
        }
        let wire = b.p().wire();
        assert_eq!(wire[wire.len() - 1], 0.);
    }
    #[test]
    fn a_deep_queue_drains_while_walking_without_moving_the_walker() {
        // Sprinting straight with five ticks waiting (a client that once came late): the world runs two equal ticks
        // in one step now and then until one is to spare, and the body is where the same ticks run one a step put it.
        let (mut a, mut b) = (Walker::platform(), Walker::platform());
        let mut path = vec![a.at()];
        for _ in 0..260 {
            a.tick(Input { direction: FORWARD, sprint: true, ..Default::default() });
            path.push(a.at());
        }
        for tick in 0..240u32 {
            b.seq += 1;
            let runs = vec![[0., 1., 0., 0., 4., 6.]];
            b.r.input(1, Input { seq: b.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + tick, runs }), ..Default::default() }).unwrap();
            b.r.step();
            let ran = b.p().commands.executed - 100;
            assert!((path[ran as usize + 1] - b.at()).length() < 0.01, "tick {tick} (ran {ran}): {:?} vs {:?}", path[ran as usize + 1], b.at());
        }
        let q = &b.p().commands;
        assert!(q.merges >= 3 && q.executed - 100 >= 239 - 1, "merges {} executed {}", q.merges, q.executed - 100);
    }
    #[test]
    fn turning_through_a_packet_gap_recovers_without_extra_distance() {
        // A 140 ms gap followed by 50 Hz packets containing the ten most recent commands.
        let mut w = Walker::new();
        let command = |i: u32| [0., 1., (2 * i) as f32, 0., 4., 1.];
        for i in 1..=180u32 {
            if !(80..87).contains(&i) {
                let first = i.saturating_sub(9).max(1);
                let cmds = crate::commands::Commands { first, runs: (first..=i).map(command).collect() };
                w.r.input(1, Input { seq: i, direction: FORWARD, cmds: Some(cmds), ..Default::default() }).unwrap();
            }
            let before = w.at();
            w.r.step();
            let moved = w.at() - before;
            assert!(Vector::new(moved.x, 0., moved.z).length() <= 0.101, "{i} moved {moved:?}");
            if i >= 87 + crate::TICK_HZ {
                let wire = w.p().wire();
                assert!(wire[wire.len() - 2] >= (i - 2) as f32 && wire[wire.len() - 1] == 1.);
            }
        }
        let metrics = w.r.input_metrics();
        assert!(metrics["peak_depth_ticks"].as_u64().unwrap() >= 7);
        assert!(metrics["max_backlog_ms"].as_u64().unwrap() <= 40);
        assert!(w.p().commands.rollbacks > 0 && w.p().commands.drops > 0);
        assert_eq!(w.p().commands.merges, 0);
        assert_eq!(w.r.envelope_trips, [0; 2]);
    }
    #[test]
    fn draining_a_queue_through_sprint_acceleration_preserves_the_stride() {
        let (mut single, mut queued) = (Walker::platform(), Walker::platform());
        let mut path = vec![single.at()];
        for i in 0..90 {
            single.tick(Input { direction: FORWARD, sprint: i >= 44, ..Default::default() });
            path.push(single.at());
        }
        for tick in 0..80u32 {
            let runs = (tick..tick + 6).map(|i| [0., 1., 0., 0., if i >= 44 { 4. } else { 0. }, 1.]).collect();
            queued.tick(Input { direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + tick, runs }), ..Default::default() });
            let ran = (queued.p().commands.executed - 99) as usize;
            assert!((path[ran] - queued.at()).length() < 0.001, "tick {tick} (ran {ran}): {:?} vs {:?}", path[ran], queued.at());
        }
        assert!(queued.p().commands.merges >= 3);
    }
    #[test]
    fn a_late_release_in_the_air_is_put_right() {
        // Sprinting, a jump, and the keys let go in the air just as six ticks are held up on the way (a path that
        // stalls): the world runs them on a guess (still sprinting), and when they come it puts the player back to the
        // first wrong guess and runs them as asked. Against the same ticks in time, tick for tick, a centimetre at most.
        let (mut a, mut b) = (Walker::new(), Walker::new());
        let command = |i: u32| if i < 30 { [0., 1., 0., 0., if i == 20 { 5. } else { 4. }, 1.] } else { [0., 0., 0., 0., 0., 1.] };
        let send = |w: &mut Walker, from: u32, to: u32| {
            w.seq += 1;
            let runs = (from..to).map(command).collect();
            w.r.input(1, Input { seq: w.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + from, runs }), ..Default::default() }).unwrap();
        };
        let mut path = std::collections::HashMap::new();
        for tick in 0..60u32 {
            send(&mut a, tick.saturating_sub(1), tick + 1);
            a.r.step();
            path.insert(a.p().commands.executed, a.at());
            // b: nothing reaches the world for ticks 29..35, then they all come at once.
            if !(29..35).contains(&tick) {
                send(&mut b, tick.saturating_sub(7), tick + 1);
            }
            b.r.step();
        }
        let (pa, pb) = (path[&b.p().commands.executed], b.at());
        assert!(b.p().commands.guesses >= 5 && b.p().commands.rollbacks >= 1, "guessed {}", b.p().commands.guesses);
        assert!((pa - pb).length() < 0.01, "in time {pa:?}, held up {pb:?}");
    }
    #[test]
    fn hops_pressed_at_landing_in_ticks_that_come_just_late_go_as_in_time() {
        // Sprinting until the queue is down to the tick it runs, then now and then a tick reaches the world just after
        // the step it was due in (frames a little longer than steps): the world runs it on a guess and confirms or
        // undoes it. A jump and two hops pressed at landing go, tick for tick, where the same ticks in time take them.
        let presses = [90u32, 122, 154];
        let command = |i: u32| [0., 1., 0., 0., if presses.contains(&i) { 5. } else { 4. }, 1.];
        let mut a = Walker::new();
        let mut path = vec![];
        for tick in 0..220u32 {
            a.seq += 1;
            a.r.input(1, Input { seq: a.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + tick.saturating_sub(1), runs: (tick.saturating_sub(1)..tick + 2).map(command).collect() }), ..Default::default() }).unwrap();
            a.r.step();
            path.push((a.p().commands.executed, a.at()));
        }
        let mut b = Walker::new();
        let (mut checked, mut worst) = (0, 0f32);
        for tick in 0..220u32 {
            // From tick 80 on, every third packet is a step late (it comes with the next).
            let late = tick >= 80 && tick % 3 == 0;
            if !late {
                b.seq += 1;
                b.r.input(1, Input { seq: b.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: 100 + tick.saturating_sub(5), runs: (tick.saturating_sub(5)..tick + 1).map(command).collect() }), ..Default::default() }).unwrap();
            }
            b.r.step();
            let wire = b.p().wire();
            if wire[wire.len() - 1] == 1. {
                let done = wire[wire.len() - 2] as u32;
                if let Some((_, at)) = path.iter().find(|(e, _)| *e == done) {
                    worst = worst.max((*at - b.at()).length());
                    checked += 1;
                }
            }
        }
        let q = &b.p().commands;
        assert!(checked > 100 && worst < 0.01 && q.guesses >= 3 && q.rollbacks >= 1, "checked {checked}, worst {worst:.3} m; guesses {} undone {} merges {}", q.guesses, q.rollbacks, q.merges);
    }
    #[test]
    fn ticks_that_come_just_after_each_step_still_walk() {
        // As on the stand at no delay: each tick reaches the world just after the step it belongs to.
        let mut w = Walker::new();
        let from = w.at();
        let mut acked = 0u32;
        for i in 1..=150u32 {
            w.r.step();
            let wire = w.p().wire();
            if wire.len() > 28 { acked = wire[28] as u32; }
            let flags = 0.;
            let keys = if i > 20 { 1. } else { 0. };
            let first = acked + 1;
            let runs = vec![[0., keys, 0., 0., flags, (i + 1 - first.min(i + 1)) as f32]];
            let runs = if runs[0][5] < 1. { vec![[0., keys, 0., 0., flags, 1.]] } else { runs };
            w.seq += 1;
            w.r.input(1, Input { seq: w.seq, direction: [0., keys], cmds: Some(crate::commands::Commands { first: first.min(i), runs }), ..Default::default() }).unwrap();
        }
        let p = w.p();
        eprintln!("WALKDBG moved {:?} stalls {} drops {} executed {}", w.at() - from, p.commands.stalls, p.commands.drops, p.commands.executed);
        assert!((w.at() - from).z > 3., "walked {:?}", w.at() - from);
    }
    #[test]
    fn a_client_that_stood_still_for_two_seconds_walks_on() {
        let mut w = Walker::new();
        let mut index = 0u32;
        let send = |w: &mut Walker, from: u32, to: u32| {
            w.seq += 1;
            let runs = vec![[0., 1., 0., 0., 0., (to - from) as f32]];
            w.r.input(1, Input { seq: w.seq, direction: FORWARD, cmds: Some(crate::commands::Commands { first: from, runs }), ..Default::default() }).unwrap();
        };
        for _ in 0..30 {
            send(&mut w, index, index + 1);
            index += 1;
            w.r.step();
        }
        // The game stands still for two seconds, then makes the hundred ticks it owes at once and sends the newest
        // 48 of them (all a packet takes).
        for _ in 0..100 {
            w.r.step();
        }
        send(&mut w, index + 52, index + 100);
        index += 100;
        let at = w.at();
        for _ in 0..60 {
            send(&mut w, index, index + 1);
            index += 1;
            w.r.step();
        }
        let wire = w.p().wire();
        assert!(w.p().commands.real && wire[28] as u32 + 4 >= index, "the world runs the client's ticks again: {} of {index}", wire[28]);
        assert!((w.at() - at).z > 1., "and walks on: {:?}", w.at() - at);
    }
    #[test]
    fn a_running_jump_carries_as_far_as_the_stock_one() {
        let mut w = Walker::new();
        for _ in 0..crate::ticks(1.5) {
            w.tick(Input { direction: FORWARD, sprint: true, ..Default::default() });
        }
        let (from, floor) = (w.at().z, w.feet());
        let mut far = 0.;
        for tick in 0..crate::ticks(1.) {
            w.tick(Input { direction: FORWARD, sprint: true, jump: tick < crate::ticks(0.1), ..Default::default() });
            if w.feet() - floor > 0.02 { far = w.at().z - from }
        }
        // 3.26 m between leaving the ground and touching it again.
        assert!((3.1..3.6).contains(&far), "a running jump covers {far:.2} m");
    }
    #[test]
    fn a_ledge_is_remembered_for_a_quarter_of_a_second() {
        let mut w = Walker::new();
        // As if the ground had just gone from under the feet: nothing under them now.
        let lift = |w: &mut Walker| {
            let body = w.r.players[&1].body;
            let at = w.r.physics.bodies[body].translation();
            w.r.physics.bodies[body].set_translation(at + Vector::Y * 3., true);
            w.r.players.get_mut(&1).unwrap().footing = None;
        };
        lift(&mut w);
        for _ in 0..crate::ticks(2. / 10.) {
            w.tick(Input::default());
        }
        assert!(!w.p().grounded && w.p().coyote > 0., "0.2 s off the ledge the footing is still remembered: {}", w.p().coyote);
        let before = w.r.physics.bodies[w.p().body].linvel().y;
        w.tick(Input { jump: true, ..Default::default() });
        let after = w.r.physics.bodies[w.p().body].linvel().y;
        assert!(after > before + 6., "a jump within the quarter-second is taken in the air: {before:.2} -> {after:.2}");
        // A third of a second after that there is nothing left to jump from.
        let mut w = Walker::new();
        lift(&mut w);
        for _ in 0..crate::ticks(14. / 30.) {
            w.tick(Input::default());
        }
        let before = w.r.physics.bodies[w.p().body].linvel().y;
        w.tick(Input { jump: true, ..Default::default() });
        assert!(w.r.physics.bodies[w.p().body].linvel().y < before, "no jump out of thin air");
    }
    #[test]
    fn a_tumble_goes_down_rolls_and_gets_up() {
        let mut w = Walker::new();
        for _ in 0..crate::ticks(1.5) {
            w.tick(Input { direction: FORWARD, sprint: true, ..Default::default() });
        }
        let from = w.at();
        w.tick(Input { direction: FORWARD, sprint: true, tumble: true, ..Default::default() });
        assert!(w.p().tumble.is_some() && w.r.snapshot()["players"][0]["tumbling"] == true, "the key throws the runner down");
        assert_eq!(w.r.action(1, Action::Sit { seat: 0 }).unwrap_err(), "tumbling");
        // The jump key and the tumble key do nothing for a second.
        for tick in 0..crate::ticks(28. / 30.) {
            w.tick(Input { jump: tick % 4 == 1, tumble: tick % 4 == 3, ..Default::default() });
            assert!(w.p().tumble.is_some(), "up again after {} ticks", tick + 1);
        }
        for _ in 0..crate::ticks(80. / 30.) {
            w.tick(Input::default());
        }
        let rolled = (w.at() - from).length();
        // The stock body thrown down at a sprint lies still 2.6 m on, give or take a tumble.
        assert!((1.0..4.5).contains(&rolled), "rolled {rolled:.2} m");
        assert!(w.r.physics.bodies[w.p().body].linvel().length() < 0.05, "and lies still");
        assert!(w.r.envelope_trips == [0; 2], "a tumble is not a breach of the envelope");
        // Lying still, any walking key gets them up; so does the jump key.
        w.tick(Input { direction: FORWARD, ..Default::default() });
        assert!(w.p().tumble.is_none() && !w.p().crouched, "a walking key gets the body up");
        let c = &w.r.physics.colliders[w.p().collider];
        assert_eq!(c.shape().as_capsule().map(|c| (c.half_height(), c.radius)), standing().as_capsule().map(|c| (c.half_height(), c.radius)), "upright again");
        assert!((w.r.physics.bodies[w.p().body].rotation() * Vector::Y).y > 0.999);
        for _ in 0..crate::ticks(20. / 30.) {
            w.tick(Input::default());
        }
        assert!(w.feet().abs() - 0.31 < 0.05 && w.p().grounded, "standing on the snow: feet at {:.2}", w.feet());
        // And the key does nothing again for a second after getting up.
        let mut w2 = Walker::new();
        w2.tick(Input { tumble: true, ..Default::default() });
        for _ in 0..crate::ticks(40. / 30.) {
            w2.tick(Input::default());
        }
        w2.tick(Input { jump: true, ..Default::default() });
        assert!(w2.p().tumble.is_none());
        w2.tick(Input::default());
        w2.tick(Input { tumble: true, ..Default::default() });
        assert!(w2.p().tumble.is_none(), "down again within a second of getting up");
    }
    #[test]
    fn a_tumble_from_a_stand_stays_where_it_is() {
        let mut w = Walker::new();
        let from = w.at();
        w.tick(Input { tumble: true, ..Default::default() });
        for _ in 0..crate::ticks(3.) {
            w.tick(Input::default());
        }
        assert!(w.p().tumble.is_some());
        assert!((w.at() - from).length() < 0.75, "moved {:.2} m", (w.at() - from).length());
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
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        r
    }
    #[test]
    fn a_crouch_keeps_the_feet_where_they_are_however_it_is_taken() {
        // From a walk, and the moment the walker has come to a stand (awake, not yet asleep): the
        // body must go down by its own height and stay there, not be pushed back up.
        for pause in [0, 6, 12, 20] {
            let mut r = room();
            let mut seq = 0;
            let mut send = |r: &mut Room, direction: [f32; 2], crouch: bool| {
                seq += 1;
                r.input(1, Input { seq, direction, crouch, ..Default::default() }).unwrap();
                r.step();
            };
            for _ in 0..20 {
                send(&mut r, [0., 1.], false);
            }
            for _ in 0..pause {
                send(&mut r, [0., 0.], false);
            }
            let stood = r.physics.bodies[r.players[&1].body].translation().y - 0.85;
            for step in 0..12 {
                send(&mut r, [0., 0.], true);
                let feet = r.physics.bodies[r.players[&1].body].translation().y - 0.50;
                assert!(r.players[&1].crouched && (feet - stood).abs() < 0.02, "pause {pause}, step {step}: feet at {feet}, stood at {stood}");
            }
        }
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
        assert!((feet - before).abs() < 0.08, "feet {feet} were {before}");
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
        // Once down, half a second down (the stock controller's rule), then up.
        assert_eq!(r.snapshot()["players"][0]["crouched"], true);
        for _ in 0..crate::ticks(0.5) {
            r.step();
        }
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
        let second = crate::ticks(1.) as u32;
        for seq in 2..2 + second {r.input(1,Input{seq,direction:[1.,0.],sprint:true,..Default::default()}).unwrap();r.step();}
        let cruising=r.snapshot()["players"][0]["velocity"][0].as_f64().unwrap();
        assert!(cruising>4.5&&cruising<=5.01,"server sprint reaches bounded5m/s: {cruising}");
        r.input(
            1,
            Input {
                seq: 2 + second,
                direction: [1., 0.],
                crouch: true,
                sprint: true,
                ..Default::default()
            },
        )
        .unwrap();
        r.step();
        for seq in 3 + second..3 + 2 * second {r.input(1,Input{seq,direction:[1.,0.],crouch:true,..Default::default()}).unwrap();r.step();}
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
        for _ in 0..crate::ticks(6.) {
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
        for _ in 0..crate::ticks(1.5) {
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
        for _ in 0..crate::ticks(4.) {
            r.step();
            highest = highest.max(feet(&r));
        }
        assert!(highest - floor > 1.0, "the fixture must actually be thrown: {:.2}", highest - floor);
        assert!(highest - floor <= ENVELOPE_RISE + 0.01, "rose {:.2} m", highest - floor);
        assert!(r.envelope_trips[1] > 0);
        assert!((feet(&r) - floor).abs() < 0.05, "and comes back down: {:.2}", feet(&r) - floor);
        // Thrown again and again it still goes nowhere, and afterwards an honest jump is untouched.
        for _ in 0..crate::ticks(10. / 30.) {
            r.physics.bodies[body].set_linvel(Vector::new(0., 40., 0.), true);
            for _ in 0..3 {
                r.step();
                assert!(feet(&r) - floor <= ENVELOPE_RISE + 0.01);
            }
        }
        for _ in 0..crate::ticks(3.) {
            r.step();
        }
        let trips = r.envelope_trips;
        let mut apex = floor;
        for seq in 1..=60 {
            r.input(1, Input { seq, jump: seq < 3, ..Default::default() }).unwrap();
            r.step();
            apex = apex.max(feet(&r));
        }
        // The stock controller at its fifty steps a second: 1.474 m.
        assert!(apex - floor > 1.43 && apex - floor < 1.50, "an ordinary jump is {:.3} m", apex - floor);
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
            for step in 0..crate::ticks(600.) as u32 {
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
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        for actor in 1..=3 {
            floors.push(r.physics.bodies[r.players[&actor].body].translation());
        }
        r.activities.direction = -2;
        let (mut fastest, mut highest, mut moved) = (0f32, 0f32, 0f32);
        for tick in 0..crate::ticks(200.) {
            let before: Vec<Vector> = (1..=3).map(|a| r.physics.bodies[r.players[&a].body].translation()).collect();
            r.step();
            for actor in 1..=3usize {
                let now = r.physics.bodies[r.players[&(actor as i32)].body].translation();
                let step = Vector::new(now.x - before[actor - 1].x, 0., now.z - before[actor - 1].z).length() * TICK_HZ as f32;
                fastest = fastest.max(step);
                highest = highest.max(now.y - floors[actor - 1].y);
                moved = moved.max((now - floors[actor - 1]).length());
            }
            if tick > crate::ticks(20.) && r.activities.speed == 0. && r.activities.direction == 1 {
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
        let up = crate::ticks(3.) as u32;
        for seq in 1..=up {
            r.input(1, Input { seq, vertical: 1., direction: [1., 0.], ..Default::default() }).unwrap();
            r.step();
        }
        assert!(feet(&r) - floor > 10., "the operator must have flown up: {:.1}", feet(&r) - floor);
        r.action(1, Action::RoleFlight).unwrap();
        for _ in 0..crate::ticks(3.) {
            r.step();
        }
        assert!((feet(&r) - floor).abs() < 0.3, "landed where the flight began: {:.2}", feet(&r) - floor);
        // Losing the role in the air does not leave a walking body up there either.
        r.action(1, Action::RoleFlight).unwrap();
        for seq in up + 1..=up + crate::ticks(2.) as u32 {
            r.input(1, Input { seq, vertical: 1., ..Default::default() }).unwrap();
            r.step();
        }
        r.set_role(1, StageRole::Guest).unwrap();
        for _ in 0..crate::ticks(4.) {
            r.step();
        }
        assert!((feet(&r) - floor).abs() < 0.3, "a revoked operator is on the ground: {:.2}", feet(&r) - floor);
        assert_eq!(r.envelope_trips, [0; 2]);
    }
}

include!("stage_roles.rs");
include!("doorway.rs");
include!("library_gravity.rs");
include!("moon_threads.rs");
include!("hour_wheel.rs");
include!("hour_wheel_tests.rs");
include!("wardrobe.rs");
include!("finery.rs");
include!("host_suits.rs");
include!("passives.rs");
include!("passives_tests.rs");
include!("winter_glass.rs");
include!("high_road.rs");
include!("still_water.rs");
include!("silent_film.rs");
include!("dawn.rs");
include!("midnight.rs");
include!("glade_owl.rs");
include!("hall_lights.rs");
include!("host_hall.rs");
include!("players_kick.rs");
include!("come_back.rs");
include!("come_back_tests.rs");
include!("mod_version.rs");
include!("props.rs");
include!("hinge.rs");
include!("night_ride.rs");
include!("sky_ride.rs");
include!("drinks.rs");
include!("glass_vessels.rs");
include!("festive.rs");
include!("goods.rs");
include!("bar.rs");
include!("bar_glasses.rs");
include!("bar_place.rs");
include!("great_tree.rs");
include!("new_year.rs");
include!("new_year_tests.rs");
include!("presents.rs");
#[cfg(test)]
#[path = "presents_tests.rs"]
mod presents_tests;
include!("stall_cat.rs");
include!("fox.rs");
include!("festive_props.rs");
include!("train_ticket.rs");
include!("train_ticket_tests.rs");
include!("festive_gifts.rs");
include!("petards.rs");
include!("fire.rs");
include!("snow.rs");
include!("prison.rs");
include!("prison_tests.rs");
include!("prison_work.rs");
include!("prison_cart.rs");
include!("prison_finds.rs");
include!("prison_finds_tests.rs");
include!("prison_events.rs");
include!("prison_events_tests.rs");
include!("prison_collapse.rs");
include!("prison_collapse_tests.rs");
include!("prison_heart.rs");
include!("prison_heart_tests.rs");
include!("prison_charms.rs");
include!("prison_charms_tests.rs");
include!("prison_growth.rs");
include!("prison_growth_tests.rs");
include!("prison_cart_tests.rs");
include!("prison_life.rs");
include!("prison_life_tests.rs");
include!("prison_dice.rs");
include!("prison_dice_tests.rs");
include!("prison_work_tests.rs");
include!("prison_escape.rs");
include!("prison_escape_tests.rs");
include!("prison_chalk.rs");
include!("prison_chalk_tests.rs");
include!("prison_wedge.rs");
include!("prison_wedge_tests.rs");
include!("prison_king.rs");
include!("prison_king_tests.rs");
include!("prison_ways.rs");
include!("prison_ways_tests.rs");
include!("snow_dive_tests.rs");
include!("route_tests.rs");
include!("route_world.rs");
include!("tumble.rs");
include!("motion.rs");
// (The game's own cases are PhysX's: on the Rapier way back they are not expected to hold.)
#[cfg(all(test, not(feature = "rapier")))]
include!("parity.rs");
include!("tidy.rs");
include!("quest.rs");
include!("party_world.rs");
include!("screen_video.rs");
include!("screen_wishes.rs");
include!("host_visit.rs");
include!("karaoke.rs");
include!("score_ledger.rs");
include!("host_coins.rs");
include!("player_titles.rs");
include!("evening.rs");

#[cfg(test)]
mod grounds_survey {
    use super::*;

    // A ray on either side of a ledge can find a valid floor even when a
    // walking capsule stops short. Cross each open yard edge and both trails.
    #[test]
    fn yard_pond_and_campfire_approaches_need_no_jump() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut room = Room::new("approaches".into(), map.clone(), 1).unwrap();
        room.open = true;
        room.join(1, "walker".into()).unwrap();
        let body = room.players[&1].body;
        let mut seq = 0;
        for (start, direction, ticks, distance) in [
            ([25., -0.24, -12.4], [0., -1.], 100, 2.),
            ([35.1, -0.31, -15.], [-1., 0.], 100, 2.),
            ([35.1, -0.31, -50.], [-1., 0.], 100, 2.),
            ([25., 0.15, -54.6], [0., 1.], 100, 2.),
            ([2., -0.31, -42.6], [0., -1.], 62, 2.2),
            ([-3.5, 2.3, 15.], [-0.39546, 0.91848], 201, 7.),
        ] {
            let player = room.players.get_mut(&1).unwrap();
            player.footing = None;
            player.motor = Default::default();
            let from = map.point(start);
            room.physics.bodies[body].set_translation(from + Vector::Y, true);
            room.physics.bodies[body].set_linvel(Vector::ZERO, true);
            for t in -50..ticks {
                seq += 1;
                let direction = if t < 0 { [0., 0.] } else { direction };
                room.input(1, Input { seq, direction, ..Default::default() }).unwrap();
                room.step();
            }
            let delta = room.physics.bodies[body].translation() - from;
            let along = delta.x * direction[0] + delta.z * direction[1];
            assert!(along >= distance, "walk from {start:?} stopped after {along} m");
        }
    }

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
                let best = room.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 30., true, QueryFilter::default()).map_or(f32::MAX, |(_, t)| t);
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

#[cfg(test)]
mod train_timetable {
    use super::*;
    use crate::activities::{BOARDING_SETTLE, BOARDING_WAIT, NOTICE_TICKS};
    fn room(every_s: u64, guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("timetable".into(), map, 1).unwrap();
        r.open = true;
        r.train_every = every_s * TICK_HZ as u64;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        for _ in 0..45 {
            r.step();
        }
        r
    }
    fn announced(r: &Room) -> i64 {
        r.activities.properties(r.tick)["StarlightCabaret.loop.departure"].as_i64().unwrap()
    }
    fn put(r: &mut Room, actor: i32, at: Vector) {
        let body = r.players[&actor].body;
        r.physics.bodies[body].set_translation(at, true);
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
    }
    fn by_carriage(r: &Room, car: usize) -> Vector {
        let track = Track::new(&r.map);
        let (center, turn) = track.coach(Activities::car_at(r.activities.progress, car));
        center + Vector::from_array(r.map.origin) + turn * Vector::new(-2.6, 1.2, 0.)
    }
    fn home(r: &Room) -> bool {
        r.activities.speed == 0. && r.activities.idle(&r.map) && Track::new(&r.map).delta(r.activities.progress, 0.).abs() < 0.06
    }
    #[test]
    fn the_train_sets_off_by_itself_makes_a_whole_lap_with_its_riders_and_comes_home() {
        let mut r = room(40, 1);
        assert!(home(&r), "the train stands at the cabaret's platform");
        let due = r.activities.depart_at;
        assert_eq!(due, 1 + 40 * TICK_HZ as u64, "standing idle from the first tick, it is due {} s on", 40);
        assert_eq!(announced(&r), Activities::clock(due) as i64, "the clients are told when");
        let at = by_carriage(&r, 0);
        put(&mut r, 1, at);
        r.step();
        r.action(1, Action::Board { berth: 0 }).unwrap();
        let mut left_at = 0;
        while r.tick < due + 60 {
            r.step();
            if r.activities.direction == -2 && left_at == 0 {
                left_at = r.tick;
            }
        }
        assert_eq!(left_at, due, "it sets off on the tick it is due, not before");
        assert_eq!(announced(&r), 0, "nothing more is due while it runs");
        let map = r.map.clone();
        let track = Track::new(&map);
        // Counted from the platform: it has run for two seconds already.
        let (mut travelled, mut slowest, mut last) = (track.ahead(0., r.activities.progress), f32::MAX, r.activities.progress);
        let mut furthest_from_berth = 0f32;
        for _ in 0..200 * TICK_HZ {
            r.step();
            travelled += track.ahead(last, r.activities.progress).min(1.);
            last = r.activities.progress;
            if (15.0..track.length - 15.).contains(&last) {
                slowest = slowest.min(r.activities.speed);
            }
            assert!(r.activities.berths[0] == 1, "the rider rides the whole way");
            let (seat, _) = r.activities.rider(&r.map, 0);
            let at = r.physics.bodies[r.players[&1].body].translation() - Vector::from_array(r.map.origin);
            furthest_from_berth = furthest_from_berth.max((at - seat).length());
            if home(&r) && r.activities.direction == 1 {
                break;
            }
        }
        assert!(home(&r), "back at the cabaret's platform after {travelled:.1} m");
        assert!(slowest > 2.5, "it makes the round without a stop, and slows only for the bends: {slowest:.2} m/s");
        assert!((travelled - track.length).abs() < 1., "a whole lap: {travelled:.1} of {:.1} m", track.length);
        assert!(furthest_from_berth < 0.5, "the rider stays in the berth: {furthest_from_berth:.2} m");
        r.step();
        let next = r.activities.depart_at;
        assert!(next + 5 >= r.tick + 40 * TICK_HZ as u64 && next <= r.tick + 40 * TICK_HZ as u64, "home again, the next one is due a period on: {next} at tick {}", r.tick);
        eprintln!("timetable lap: {travelled:.1} m in {} s", (r.tick - due) / TICK_HZ as u64);
    }
    #[test]
    fn nothing_is_due_while_the_night_run_has_the_train_or_a_waiting_team_sits_in_it() {
        let mut r = room(1, 2);
        r.join(9, "host".into()).unwrap();
        r.set_role(9, StageRole::Host).unwrap();
        for actor in 1..=2 {
            r.quest_command(9, QuestCommand::Assign { actor, team: 1 }).unwrap();
        }
        r.quest_command(9, QuestCommand::Send { team: 1, place: "train".into() }).unwrap();
        for _ in 0..(NOTICE_TICKS + 300) {
            r.step();
            assert_eq!((r.activities.depart_at, r.activities.direction), (0, 0), "a waiting team in the train: nothing due");
        }
        r.quest_command(9, QuestCommand::Start { team: 1, room: "voyage".into() }).unwrap();
        let (mut moved, mut ran) = (0f32, 0);
        while r.quest_voyage() && ran < 300 * TICK_HZ {
            assert_eq!(r.activities.depart_at, 0, "the night run has the train: nothing due");
            assert_eq!(announced(&r), 0);
            r.step();
            moved = moved.max(r.activities.speed);
            ran += 1;
        }
        assert!(moved > 3., "the night run drove the train");
        eprintln!("night run held the timetable for {} s", ran / TICK_HZ);
        if r.quest_voyage() {
            r.quest_command(9, QuestCommand::Skip { room: "voyage".into() }).unwrap();
        }
        let _ = r.quest_command(9, QuestCommand::Send { team: 1, place: "hall".into() });
        for _ in 0..(200 * TICK_HZ) {
            r.step();
            if r.activities.depart_at != 0 {
                break;
            }
        }
        assert!(r.activities.depart_at != 0, "the train the timetable's again once it stands idle");
    }
    #[test]
    fn a_departure_waits_for_somebody_getting_in_and_one_on_the_line_is_shoved_not_run_over() {
        let mut r = room(1, 3);
        let due = r.activities.depart_at;
        let map = r.map.clone();
        let track = Track::new(&map);
        let origin = Vector::from_array(r.map.origin);
        // Somebody stands on the line ahead, on the first straight.
        put(&mut r, 3, track.at(15.) + origin + Vector::Y * 1.2);
        while r.tick + 1 < due {
            r.step();
        }
        // One takes a place on the very tick before it is due: it waits for the place to settle.
        let at = by_carriage(&r, 0);
        put(&mut r, 1, at);
        r.action(1, Action::Board { berth: 1 }).unwrap();
        let boarded = r.tick;
        while r.activities.direction != -2 && r.tick < due + 200 {
            r.step();
        }
        assert_eq!(r.tick, boarded + BOARDING_SETTLE, "it waits for the boarding to settle, then goes");
        // Home again (the shoved one aside), somebody stands in a carriage without a place.
        let (mut fastest, mut highest) = (0f32, 0f32);
        let floor = r.physics.bodies[r.players[&3].body].translation().y;
        for _ in 0..(200 * TICK_HZ) {
            let before = r.physics.bodies[r.players[&3].body].translation();
            r.step();
            let now = r.physics.bodies[r.players[&3].body].translation();
            fastest = fastest.max(Vector::new(now.x - before.x, 0., now.z - before.z).length() * TICK_HZ as f32);
            highest = highest.max(now.y - floor);
            if home(&r) && r.activities.direction == 1 {
                break;
            }
        }
        assert!(home(&r), "the lap was made");
        assert!(fastest <= ENVELOPE_SPEED + 0.01 && highest < 4.5, "the one on the line was shoved ({fastest:.2} m/s, {highest:.2} m up), not run over");
        r.action(1, Action::Disembark).unwrap();
        let (center, turn) = track.coach(Activities::car_at(r.activities.progress, 0));
        let deck = center + origin + turn * Vector::new(0., 1.95, 1.6);
        let due = r.activities.depart_at;
        assert!(due != 0);
        while r.tick + 1 < due {
            r.step();
        }
        assert!(!r.boarding(), "the rider who got off is clear of the carriage");
        // The timetable checks for boarders on the due tick itself.
        put(&mut r, 2, deck);
        r.step();
        let mut waited = 0;
        while r.activities.direction != -2 && waited < BOARDING_WAIT + crate::ticks(1.) {
            put(&mut r, 2, deck);
            r.step();
            waited += 1;
        }
        assert_eq!(waited, BOARDING_WAIT, "one standing in a carriage holds it for at most {} s", BOARDING_WAIT / TICK_HZ as u64);
    }
}

#[cfg(test)]
#[path = "crawl_tests.rs"]
mod crawl_tests;
#[cfg(test)]
#[path = "fence_tests.rs"]
mod fence_tests;
#[cfg(test)]
#[path = "host_hall_tests.rs"]
mod host_hall_tests;
#[cfg(test)]
#[path = "players_kick_tests.rs"]
mod players_kick_tests;
#[cfg(test)]
#[path = "chairs_tests.rs"]
mod chairs_tests;
#[cfg(test)]
#[path = "bar_place_tests.rs"]
mod bar_place_tests;
#[cfg(test)]
#[path = "courtyard_tests.rs"]
mod courtyard_tests;
#[cfg(test)]
#[path = "tunnel_tests.rs"]
mod tunnel_tests;
#[path = "karaoke_tests.rs"]
mod karaoke_tests;
#[cfg(test)]
#[path = "score_ledger_tests.rs"]
mod score_ledger_tests;
#[cfg(test)]
#[path = "host_coins_tests.rs"]
mod host_coins_tests;
#[cfg(test)]
#[path = "evening_tests.rs"]
mod evening_tests;
#[cfg(test)]
#[path = "player_titles_tests.rs"]
mod player_titles_tests;
#[cfg(test)]
#[path = "quest_time_tests.rs"]
mod quest_time_tests;
#[cfg(test)]
#[path = "estate_save_tests.rs"]
mod estate_save_tests;

/// Degrees of vertical aim per published step. Not a revision, so a fine step costs only a few bytes in the adapter's
/// once-a-second patch; at one degree a head at rest sits where the stock game puts it (2.34.24 believes it over the
/// 6-degree pitch an adapter packs into motion frames while the two agree).
pub(crate) const LOOK_STEP: f32 = 1.;
/// A camera pitch (degrees, + looks down, as Unity has it) as the whole degrees others are told.
pub(crate) fn look_of(pitch: f32) -> i32 {
    if !pitch.is_finite() {
        return 0;
    }
    ((pitch.clamp(-90., 90.) / LOOK_STEP).round() * LOOK_STEP) as i32
}

#[cfg(test)]
mod look_published {
    use super::*;
    #[test]
    fn where_a_player_looks_up_or_down_reaches_the_others_and_a_still_look_costs_nothing() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("look".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=2 { r.join(actor, format!("guest {actor}")).unwrap(); }
        for _ in 0..crate::ticks(1.) { r.step(); }
        let look = |r: &Room, actor: i32| r.snapshot()["players"].as_array().unwrap().iter()
            .find(|p| p["actor"] == actor).unwrap()["look"].as_i64().unwrap();
        assert_eq!(look(&r, 1), 0, "level before any input");
        let mut seq = 0;
        let mut aim = |r: &mut Room, pitch: f32| { seq += 1; r.input(1, Input { seq, pitch, ..Default::default() }).unwrap(); };
        for (pitch, want) in [(44.2, 44), (-45., -45), (0.4, 0), (89.9, 90), (-90., -90), (1.4, 1), (1.6, 2)] {
            aim(&mut r, pitch);
            let revision = r.revision;
            for _ in 0..crate::ticks(0.2) { r.step(); }
            assert_eq!(look(&r, 1), want, "pitch {pitch} is on the row within a fifth of a second");
            // The adapter sends the whole room on every revision; a look rides its once-a-second state instead.
            assert_eq!(r.revision, revision, "a new look is not a revision ({pitch})");
        }
        assert_eq!(look(&r, 2), 0, "the other player, who never looked, stays level");
        assert_eq!(look_of(f32::NAN), 0);
    }
}
