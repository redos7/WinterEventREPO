//! Server-owned Cabaret mechanisms. Clients submit bounded CAS intentions;
//! proximity, transitions, ownership and clocks are decided here, never by PUN.
#[path = "parlour.rs"]
pub(crate) mod parlour;
#[path = "photobooth.rs"]
pub(crate) mod photobooth;
use crate::world::Map;
use crate::physics::*;
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::collections::BTreeMap;
type Result<T> = std::result::Result<T, String>;
// Wire values are mirrored by MidnightSpecial.cs. Only the three birds persist.
#[derive(Clone, Copy, Default, Debug, PartialEq, Eq)]
#[repr(u8)]
pub enum NightRoute {
    #[default]
    Loop = 0,
    Stop = 1,
    Return = 2,
    FetchVillage = 3,
    FetchHall = 4,
}

#[derive(Clone, Default, Serialize, Deserialize, Debug)]
pub struct NightRide {
    pub step: u8,
    pub called: Option<u64>,
    #[serde(default)]
    pub birds: u8,
    #[serde(skip)]
    pub route: NightRoute,
    #[serde(skip)]
    pub music: Option<u64>,
    // Guests detach on save/restore like express riders. A solved train stays at the platform.
    #[serde(skip)]
    pub seats: [i32; 2],
    #[serde(skip)]
    pub trip: Option<u64>,
}

#[derive(Clone, Default, Serialize, Deserialize, Debug)]
#[serde(deny_unknown_fields)]
pub struct Activities {
    #[serde(skip)]
    pub parlours: parlour::Parlours,
    #[serde(skip)]
    pub photobooth: photobooth::PhotoBooth,
    #[serde(default, skip_serializing)]
    pub night: NightRide,
    /// Each address can be sealed once. Flights are timed by the room, including on restore.
    #[serde(default, skip_serializing)]
    pub owl_sorted: u8,
    #[serde(default, skip_serializing)]
    pub owl_sent: Option<u64>,
    #[serde(default, skip_serializing)]
    pub owl_reply: Option<u64>,
    /// Pins 1–8 run clockwise from the tail. Pin 1 closes the outline.
    #[serde(default, skip_serializing)]
    pub owl_trace: u8,
    #[serde(default, skip_serializing)]
    pub owl_wind: Option<u64>,
    /// Shared prefix of the six ringing actions. The final ring starts the carousel.
    #[serde(default, skip_serializing)]
    pub owl_notes: u8,
    #[serde(default, skip_serializing)]
    pub owl_carousel: Option<u64>,
    /// Length of the stopped team and tick of the last stop or sleigh encore.
    #[serde(default, skip_serializing)]
    pub owl_deer: u8,
    #[serde(default, skip_serializing)]
    pub owl_sleigh: Option<u64>,
    /// Delivered chimneys persist. A live pilot and their flight clock never do.
    #[serde(default, skip_serializing)]
    pub owl_parcels: u8,
    #[serde(skip)]
    pub sky: Option<SkyFlight>,
    pub dim: bool,
    pub gifts: [i32; 4],
    pub festival: u8,
    pub post: [i32; 7],
    pub encore: [i32; 4],
    pub rail: [i32; 7],
    /// Latching, independent switches. A restored room retains even a partial solve.
    #[serde(default, skip_serializing)]
    pub valves: [Option<u64>; 2],
    #[serde(default, skip_serializing)]
    pub chart: u16,
    #[serde(default, skip_serializing)]
    pub star_open: Option<u64>,
    #[serde(default, skip_serializing)]
    pub moon_points: bool,
    /// Scheduled front axle crossing, plus the first trip that unlocks the wall.
    /// Retain both so running another service never shuts the station again.
    #[serde(default, skip_serializing)]
    pub mini_run: Option<u64>,
    #[serde(default, skip_serializing)]
    pub first_run: Option<u64>,
    pub direction: i8,
    pub progress: f32,
    pub speed: f32,
    pub dwell_ticks: u16,
    #[serde(skip)]
    pub berths: [i32; BERTH_COUNT],
    /// The tick the train sets off by itself on its timetable (0: none due, it is running or held).
    #[serde(skip)]
    pub depart_at: u64,
    /// The tick somebody last took a place aboard: a boarding still settling holds a departure.
    #[serde(skip)]
    pub boarded_at: u64,
    /// What passengers did along the line (2.25, route.rs): not saved.
    #[serde(skip)]
    pub route: crate::route::Route,
    /// (2.35) The guests' lights on the tree (moon_threads.rs): saved beside the checkpoint, never in it.
    #[serde(skip)]
    pub tree: Vec<TreeLight>,
    /// (2.35) Who has a gear from the workshop (hour_wheel.rs), as hashes: saved like the tree's lights.
    #[serde(skip)]
    pub gears: Vec<u64>,
    #[serde(skip)]
    pub finery: [Option<Finery>; crate::world::FINERIES],
    /// (2.35) Snowmen by the house behind the glass (winter_glass.rs), kept in the same way.
    #[serde(skip)]
    pub glass: Vec<TreeLight>,
    /// (2.35) Flowers in the pond's ice (still_water.rs), kept in the same way.
    #[serde(skip)]
    pub flowers: Vec<TreeLight>,
    /// (2.35) The evening's figure in the sky (high_road.rs), kept in the same way.
    #[serde(skip)]
    pub figure: crate::world::Figure,
    /// (2.35) Which pieces of the film have been found (silent_film.rs), a bit each: kept in the same way.
    #[serde(skip)]
    pub film: u8,
    /// Who sits in the small train there, and where: not saved.
    #[serde(skip)]
    pub glass_riders: std::collections::BTreeMap<i32, usize>,
}
/// Everybody keeps theirs; only past any number that ever came would the oldest be forgotten.
/// (2.35, finery.rs) Whose one of the single things is, as a hash, and since when.
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub struct Finery {
    pub who: u64,
    pub at: u64,
    #[serde(default)]
    pub taken: bool,
    #[serde(default)]
    pub on: bool,
}
pub fn keep_gear(gears: &mut Vec<u64>, who: u64) {
    if !gears.contains(&who) {
        if gears.len() >= 2048 {
            gears.remove(0);
        }
        gears.push(who);
    }
}
/// One guest's light. `who` is a hash: enough to know the same person again, nothing to read a name from.
#[derive(Clone, Copy, Serialize, Deserialize, Debug, PartialEq)]
pub struct TreeLight {
    pub who: u64,
    pub colour: u8,
    pub spot: u16,
}
impl TreeLight {
    /// As many as the tree has places for (Mod/StarThreads.cs). A full tree lets its oldest light go for a new one.
    pub const MOST: usize = 240;
    pub fn person(room: &str, name: &str) -> u64 {
        // FNV-1a, written out: it has to stay the same from one build to the next.
        let mut h = 0xcbf2_9ce4_8422_2325u64;
        for b in room.bytes().chain([0]).chain(name.trim().bytes()) {
            h = (h ^ b as u64).wrapping_mul(0x0100_0000_01b3);
        }
        h ^ (h >> 29)
    }
    /// False when this person already has one.
    pub fn add(tree: &mut Vec<TreeLight>, who: u64, colour: u8) -> bool {
        Self::add_to(tree, Self::MOST, who, colour)
    }
    pub fn add_to(tree: &mut Vec<TreeLight>, most: usize, who: u64, colour: u8) -> bool {
        if tree.iter().any(|l| l.who == who) {
            return false;
        }
        let spot = if tree.len() >= most {
            tree.remove(0).spot
        } else {
            // The free place furthest along a stride through all of them, so that a few lights are spread over the tree.
            (0..most).map(|i| (i * 89 % most) as u16).find(|s| tree.iter().all(|l| l.spot != *s)).unwrap_or(0)
        };
        tree.push(TreeLight { who, colour, spot });
        true
    }
    fn kept(mut saved: Vec<TreeLight>) -> Vec<TreeLight> {
        let mut seen = std::collections::BTreeSet::new();
        saved.retain(|l| (l.spot as usize) < Self::MOST && seen.insert(l.spot));
        saved
    }
}
/// (2.32) The estate's hidden-route progress: kept beside the checkpoint (`<state>.estate.json`, engine.rs), never in
/// it, so a 2.31 world (which rejects unknown Activities fields) still reads the main save and a rollback stays simple.
/// The same fields in Activities are read when present (a save written by 081ebce) but never written there.
#[derive(Clone, Default, Serialize, Deserialize, Debug)]
pub struct EstateSave {
    #[serde(default)]
    pub night: NightRide,
    #[serde(default)]
    pub owl_sorted: u8,
    #[serde(default)]
    pub owl_sent: Option<u64>,
    #[serde(default)]
    pub owl_reply: Option<u64>,
    #[serde(default)]
    pub owl_trace: u8,
    #[serde(default)]
    pub owl_wind: Option<u64>,
    #[serde(default)]
    pub owl_notes: u8,
    #[serde(default)]
    pub owl_carousel: Option<u64>,
    #[serde(default)]
    pub owl_deer: u8,
    #[serde(default)]
    pub owl_sleigh: Option<u64>,
    #[serde(default)]
    pub owl_parcels: u8,
    #[serde(default)]
    pub valves: [Option<u64>; 2],
    #[serde(default)]
    pub chart: u16,
    #[serde(default)]
    pub star_open: Option<u64>,
    #[serde(default)]
    pub moon_points: bool,
    #[serde(default)]
    pub mini_run: Option<u64>,
    #[serde(default)]
    pub first_run: Option<u64>,
    /// (2.35) Left out while empty; an older world skips it.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub tree: Vec<TreeLight>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub gears: Vec<u64>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub finery: Option<Finery>,
    /// The later ones, in their order; a world from before them reads only the first.
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub fineries: Vec<Option<Finery>>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub glass: Vec<TreeLight>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    pub flowers: Vec<TreeLight>,
    /// The figure in the sky (high_road.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub figure: Option<crate::world::Figure>,
    /// The pieces of the film that have been found (silent_film.rs).
    #[serde(default, skip_serializing_if = "nothing")]
    pub film: u8,
}
fn nothing(n: &u8) -> bool {
    *n == 0
}
impl Activities {
    /// When the globe in the keeper's room was last wound.
    #[cfg(test)]
    pub(crate) fn wind_for_test(&mut self, tick: u64) {
        self.rail[6] = Self::clock(tick);
    }
    pub fn globe_wound(&self) -> i32 {
        self.rail[6]
    }
    pub fn estate(&self) -> EstateSave {
        EstateSave { film: self.film, figure: (!self.figure.links.is_empty()).then(|| self.figure.clone()), finery: self.finery[0].clone(), fineries: if self.finery[1..].iter().any(|f| f.is_some()) { self.finery[1..].to_vec() } else { vec![] }, night: self.night.clone(), owl_sorted: self.owl_sorted.clone(), owl_sent: self.owl_sent.clone(), owl_reply: self.owl_reply.clone(), owl_trace: self.owl_trace.clone(), owl_wind: self.owl_wind.clone(), owl_notes: self.owl_notes.clone(), owl_carousel: self.owl_carousel.clone(), owl_deer: self.owl_deer.clone(), owl_sleigh: self.owl_sleigh.clone(), owl_parcels: self.owl_parcels.clone(), valves: self.valves.clone(), chart: self.chart.clone(), star_open: self.star_open.clone(), moon_points: self.moon_points.clone(), mini_run: self.mini_run.clone(), first_run: self.first_run.clone(), tree: self.tree.clone(), gears: self.gears.clone(), glass: self.glass.clone(), flowers: self.flowers.clone() }
    }
    pub fn set_estate(&mut self, e: EstateSave) {
        self.tree = TreeLight::kept(e.tree);
        self.film = e.film & 15;
        self.gears = e.gears;
        let mut kept = std::iter::once(e.finery).chain(e.fineries);
        self.finery = std::array::from_fn(|_| kept.next().flatten());
        self.glass = TreeLight::kept(e.glass);
        self.flowers = TreeLight::kept(e.flowers);
        self.figure = e.figure.filter(|f| f.links.len() <= 16 && f.links.iter().all(|l| l[0] < 12 && l[1] < 12)).unwrap_or_default();
        self.night = e.night; self.owl_sorted = e.owl_sorted; self.owl_sent = e.owl_sent; self.owl_reply = e.owl_reply; self.owl_trace = e.owl_trace; self.owl_wind = e.owl_wind; self.owl_notes = e.owl_notes; self.owl_carousel = e.owl_carousel; self.owl_deer = e.owl_deer; self.owl_sleigh = e.owl_sleigh; self.owl_parcels = e.owl_parcels; self.valves = e.valves; self.chart = e.chart; self.star_open = e.star_open; self.moon_points = e.moon_points; self.mini_run = e.mini_run; self.first_run = e.first_run; 
    }
}
/// The train's own timetable (2.18.3). Standing idle (braked, or arrived where it was sent) it sets
/// off by itself on the Frost Line round: a whole lap from the cabaret's platform back to it, the
/// only stop there is (until 2.34.42 there was a halt 25 m down the line). It goes every `RED_TRAIN_EVERY` seconds of
/// standing (600 unless set; 0 switches the timetable off) and is told `NOTICE_TICKS` before.
pub const NOTICE_TICKS: u64 = crate::ticks(30.);
/// A boarding settles in this long (the client puts the body into the berth a moment after the seat).
pub const BOARDING_SETTLE: u64 = crate::ticks(3.);
/// How long past its time a departure waits for somebody still getting in; then it goes (a body
/// left on the line is shoved aside by the train, as ever).
pub const BOARDING_WAIT: u64 = crate::ticks(30.);
/// The order for a round (clients send it, and so does the timetable). 0 is the brake, 1 the way home.
pub const ROUND: i8 = -2;
/// How far from its place at the platform, in metres, the train is on its way.
const CLEAR_OF_PLATFORM: f32 = 2.;
pub fn timetable_every() -> u64 {
    static EVERY: std::sync::OnceLock<u64> = std::sync::OnceLock::new();
    *EVERY.get_or_init(|| {
        std::env::var("RED_TRAIN_EVERY")
            .ok()
            .and_then(|v| v.trim().parse::<f32>().ok())
            .filter(|s| s.is_finite() && *s >= 0.)
            .map(|s| crate::ticks(s as f64))
            .unwrap_or(crate::ticks(600.))
    })
}
/// The train is the engine and five open carriages of four places each. The
/// first carriage is boarded from the platform; the rest are where a host
/// seats the teams that wait their turn.
pub const TRAIN_CARS: usize = 5;
pub const BERTH_COUNT: usize = TRAIN_CARS * 4;
/// Leave room for a player between the inside deck corners, even on the sharp bend south of the yard.
pub const CAR_SPACING: f32 = 5.65;
pub(crate) const BERTHS: [[f32; 3]; 4] = [
    [-0.48, 1.25, -1.03],
    [-0.48, 1.25, 1.03],
    [0.48, 1.30, -1.03],
    [0.48, 1.30, 1.03],
];
// Same order as the casts in Authoring/aurora_bells.py. Tea, clock, shop,
// Owl Post porch, arch, then the shop again.
const BELL_CENTERS: [[f32; 3]; 5] = [
    [-9.896, 6.007, -30.325],
    [1.56, 6.329, -30.19],
    [20.25, 1.678, -23.02],
    [41.008, 6.806, -22.62],
    [36.154, 1.536, -31.73],
];
const BELL_SONG: [usize; 6] = [0, 1, 2, 3, 4, 2];
const CAROUSEL: [f32; 3] = [21.16, 0.82, -23.20];
// Rider IDs are the three poles at 0, 120 and 240 degrees. The crest
// reads Moon, Star, Sun. The wheel passes Star, Moon, Sun twice.
const TEAM: [i32; 3] = [2, 0, 1];

#[derive(Clone, Copy, Debug)]
pub struct SkyFlight {
    pub actor: i32,
    pub start: u64,
    pub finish: Option<u64>,
}

impl Activities {
    pub fn validate(&self, map: &Map) -> Result<()> {
        if self.owl_trace > 9 || (self.owl_trace > 0 && (self.owl_reply.is_none() || map.orrery().is_none()))
            || (self.owl_wind.is_some() && self.owl_trace != 9)
            || self.owl_notes > 6 || (self.owl_notes > 0 && self.owl_wind.is_none())
            || (self.owl_notes == 6) != self.owl_carousel.is_some()
            || self.owl_deer > 3 || (self.owl_deer > 0) != self.owl_sleigh.is_some()
            || (self.owl_deer > 0 && self.owl_carousel.is_none())
            || self.owl_parcels > 7 || (self.owl_parcels > 0 && self.owl_deer != 3)
            || self.owl_sorted > 7 || (self.owl_sent.is_some() && self.owl_sorted != 7)
            || (self.owl_sorted != 0 && map.midnight_track().is_none())
            || self.owl_reply.is_some_and(|at| self.night.step != 5 || self.owl_sent.is_none_or(
                |start| at < start.saturating_add(crate::ticks(15.))))
        {
            return Err("invalid_saved_owl".into());
        }
        if self.night.birds > 7 || (self.night.birds > 0 && self.night.step != 5)
            || self.night.step > 5 || (self.night.step == 5) != self.night.called.is_some()
            || (self.night.step != 0 && (map.midnight_track().is_none() || self.first_run.is_none()))
        {
            return Err("invalid_saved_midnight".into());
        }
        if (self.moon_points || self.mini_run.is_some()) && (self.star_open.is_none() || map.moon_line().is_none())
            || self.mini_run.is_some() != self.first_run.is_some()
            || self.first_run.zip(self.mini_run).is_some_and(|(first, last)| {
                first > last || first < self.star_open.unwrap_or(0).saturating_add(crate::ticks(9.))
            })
        {
            return Err("invalid_saved_miniature".into());
        }
        if self.chart > 512
            || (self.chart != 0 && map.orrery().is_none())
            || self.star_open.is_some() != map.orrery().is_some_and(|o| self.chart == crate::world::Orrery::code(o.target))
            || (self.star_open.is_some() && self.valves.contains(&None))
        {
            return Err("invalid_saved_alignment".into());
        }
        if self.festival > 5
            || self.post[..3].iter().any(|v| ![0, 1].contains(v))
            || !(0..=3).contains(&self.post[3])
            || !(0..=2).contains(&self.post[5])
            || self.rail[..4].iter().any(|v| ![0, 1].contains(v))
            || self.gifts.iter().any(|v| *v > 12)
            || ![-2, -1, 0, 1].contains(&self.direction)
            || !self.progress.is_finite()
            || !self.speed.is_finite()
            || self.progress < 0.
            || self.progress >= Track::new(map).length
            || !(0. ..=4.61).contains(&self.speed)
        {
            return Err("invalid_saved_activities".into());
        }
        Ok(())
    }
    pub fn riding(&self, actor: &i32) -> bool {
        self.berths.contains(actor) || self.night.seats.contains(actor)
            || self.sky.is_some_and(|s| s.actor == *actor)
            || self.glass_riders.contains_key(actor)
    }
    pub fn detach(&mut self, actor: i32) {
        self.glass_riders.remove(&actor);
        if self.sky.is_some_and(|s| s.actor == actor) { self.sky = None; }
        for owner in &mut self.night.seats {
            if *owner == actor { *owner = 0; }
        }
        for g in &mut self.gifts {
            if *g == -actor {
                *g = 0;
            }
        }
        for b in &mut self.berths {
            if *b == actor {
                *b = 0;
            }
        }
    }
    pub fn restore(&mut self) {
        self.parlours = Default::default();
        self.photobooth = Default::default();
        self.sky = None;
        for g in &mut self.gifts {
            if *g < 0 {
                *g = 0;
            }
        }
        self.berths = [0; BERTH_COUNT];
        self.night.route = NightRoute::Loop;
        self.night.music = None;
        self.night.seats = [0;2];
        self.night.trip = None;
    }
    pub fn clock(tick: u64) -> i32 {
        {
            let n = (tick as u128 * 1000 / crate::TICK_HZ as u128) as u32 as i32;
            if n == 0 { 1 } else { n }
        }
    }
    pub(crate) fn age(now: i32, stamp: i32) -> f32 {
        if stamp == 0 {
            f32::INFINITY
        } else {
            now.wrapping_sub(stamp) as f32 / 1000.
        }
    }
    pub fn properties(&self, tick: u64) -> BTreeMap<String, Value> {
        let mut p = BTreeMap::new();
        let mut put = |k: &str, v: Value| {
            p.insert(format!("StarlightCabaret.{k}"), v);
        };
        put("skyRide.pilot", json!(self.sky.map_or(0, |s| s.actor)));
        put("skyRide.start", json!(self.sky.map_or(0, |s| Self::clock(s.start))));
        put("skyRide.finish", json!(self.sky.and_then(|s| s.finish).map(Self::clock).unwrap_or(0)));
        put("skyRide.gifts", json!(self.owl_parcels));
        put("owl.trace", json!(self.owl_trace));
        put("owl.notes", json!(self.owl_notes));
        put("owl.deer", json!(self.owl_deer));
        put("owl.sleigh", json!(self.owl_sleigh.map(Self::clock).unwrap_or(0)));
        put("owl.carousel", json!(self.owl_carousel.map(Self::clock).unwrap_or(0)));
        put("owl.wind", json!(self.owl_wind.map(Self::clock).unwrap_or(0)));
        put("owl.sorted", json!(self.owl_sorted));
        put("owl.sent", json!(self.owl_sent.map(Self::clock).unwrap_or(0)));
        put("owl.reply", json!(self.owl_reply.map(Self::clock).unwrap_or(0)));
        put("nightRide.route", json!(self.night.route as u8));
        put("nightRide.birds", json!(self.night.birds));
        put("nightRide.music", json!(self.night.music.map(Self::clock).unwrap_or(0)));
        put("nightRide.step", json!(self.night.step));
        put("nightRide.call", json!(self.night.called.map(Self::clock).unwrap_or(0)));
        put("nightRide.start", json!(self.night.trip.map(Self::clock).unwrap_or(0)));
        put("nightRide.left", json!(self.night.seats[0]));
        put("nightRide.right", json!(self.night.seats[1]));
        put("moonPoints", json!(i32::from(self.moon_points)));
        put("miniRun", json!(self.mini_run.map(Self::clock).unwrap_or(0)));
        put("firstRun", json!(self.first_run.map(Self::clock).unwrap_or(0)));
        put("orrery", json!(self.chart));
        put("starOpen", json!(self.star_open.map(Self::clock).unwrap_or(0)));
        put("v1.light", json!(!self.dim));
        for (name, at) in ["left", "right"].iter().zip(self.valves) {
            put(&format!("boiler.{name}"), json!(at.map(Self::clock).unwrap_or(0)));
        }
        put("v1.festival", json!(self.festival));
        for (i, g) in self.gifts.iter().enumerate() {
            put(&format!("v1.gift{i}"), json!(g));
        }
        for (key, v) in ["letter", "tag", "atlas", "lock", "music", "bearing", "sky"]
            .iter()
            .zip(self.post)
        {
            put(&format!("post.{key}"), json!(v));
        }
        for (key, v) in ["front", "middle", "back", "show"].iter().zip(self.encore) {
            put(&format!("encore.{key}"), json!(v));
        }
        for (key, v) in [
            "ticket",
            "west",
            "north",
            "east",
            "trip",
            "firstArrival",
            "globe",
        ]
        .iter()
        .zip(self.rail)
        {
            put(&format!("rail.{key}"), json!(v));
        }
        self.parlours.properties(&mut put);
        put("loop.direction", json!(self.direction));
        // When the train sets off by itself, on the same clock as the motion sample (0: not due).
        put(
            "loop.departure",
            json!(if self.depart_at == 0 { 0 } else { Self::clock(self.depart_at) }),
        );
        put(
            "loop.motion",
            json!([
                Self::clock(tick),
                (self.progress * 1000.).round() as i32,
                (self.speed * 1000.).round() as i32,
                1
            ]),
        );
        for (i, b) in self.berths.iter().enumerate() {
            put(&format!("loop.seat{i}"), json!(b));
        }
        p.insert(photobooth::KEY.into(), json!(self.photobooth.stamp(tick)));
        crate::route::put_all(&self.route, &mut p);
        p
    }
    fn near(pos: Vector, target: [f32; 3], range: f32) -> Result<()> {
        if pos.distance(Vector::from_array(target)) > range {
            Err("out_of_reach".into())
        } else {
            Ok(())
        }
    }
    fn near_any(pos: Vector, points: &[[f32; 3]], range: f32) -> Result<usize> {
        points
            .iter()
            .enumerate()
            .map(|(i, p)| (i, pos.distance(Vector::from_array(*p))))
            .filter(|(_, d)| *d <= range)
            .min_by(|a, b| a.1.total_cmp(&b.1))
            .map(|(i, _)| i)
            .ok_or("out_of_reach".into())
    }
    pub fn intent(
        &mut self,
        map: &Map,
        actor: i32,
        pos: Vector,
        tick: u64,
        key: &str,
        expected: &Value,
        value: &Value,
    ) -> Result<()> {
        let now = Self::clock(tick);
        let props = self.properties(tick);
        let current = props.get(key).ok_or("unsupported_property")?;
        if !expected.is_null() && expected != current {
            return Err("state_changed".into());
        }
        let i = value.as_i64().and_then(|x| i32::try_from(x).ok());
        if key == photobooth::KEY {
            if expected.as_i64() != Some(0) || i != Some(1) || self.riding(&actor) {
                return Err("invalid_photobooth_action".into());
            }
            return self.photobooth.start(pos, tick);
        }
        if let Some(id) = key.strip_prefix("StarlightCabaret.parlour.") {
            if expected.is_null() || self.riding(&actor) { return Err("invalid_toy_action".into()); }
            return self.parlours.press(id, actor, pos, tick, i);
        }
        if let Some(field) = key.strip_prefix("StarlightCabaret.owl.") {
            let track = map.midnight_track().ok_or("unsupported_property")?;
            if expected.is_null() || self.riding(&actor) || self.night.seats.contains(&actor) {
                return Err("invalid_owl_action".into());
            }
            if field == "trace" {
                Self::near(pos, map.orrery().ok_or("unsupported_property")?.lens, 2.1)?;
                let pin = 1 + i32::from(self.owl_trace % 8);
                if self.owl_reply.is_none() || self.owl_trace >= 9 || i != Some(pin) {
                    return Err("wrong_owl_star".into());
                }
                self.owl_trace += 1;
            } else if field == "wind" {
                Self::near(pos, [0.045, 5.44, -39.64], 1.95)?;
                if self.owl_trace != 9 || i != Some(1)
                    || self.owl_wind.is_some_and(|at| tick < at.saturating_add(crate::ticks(10.)))
                {
                    return Err("owl_case_locked".into());
                }
                self.owl_wind = Some(tick);
            } else if field == "notes" {
                // Request a physical bell ID, never a new count or playback time.
                let bell = *BELL_SONG.get(self.owl_notes as usize).ok_or("song_complete")?;
                if self.owl_wind.is_none() || i != Some(bell as i32) {
                    return Err("wrong_owl_bell".into());
                }
                Self::near(pos, BELL_CENTERS[bell], 2.1)?;
                self.owl_notes += 1;
                if self.owl_notes == 6 {
                    self.owl_carousel = Some(tick);
                }
            } else if matches!(field, "carousel" | "deer" | "sleigh") {
                Self::near(pos, CAROUSEL, 2.1)?;
                let start = self.owl_carousel.ok_or("carousel_locked")?;
                let elapsed = tick.saturating_sub(start);
                if pos.z < -23.37 || self.owl_notes != 6 || (self.owl_deer == 3 &&
                    self.owl_sleigh.is_some_and(|t| tick < t.saturating_add(crate::ticks(18.)))) {
                    return Err("carousel_locked".into());
                }
                if field == "deer" {
                    // Each two-second turn has a 1.46 s stop. Allow 300 ms of
                    // delivery latency in the transition, never the next pole.
                    let phase = elapsed.checked_sub(crate::ticks(1.12)).ok_or("wheel_turning")?;
                    let slot = phase / crate::ticks(2.);
                    let rider = *TEAM.get(self.owl_deer as usize).ok_or("team_complete")?;
                    if slot >= 6 || phase % crate::ticks(2.) >= crate::ticks(1.76)
                        || i != Some(rider) || rider != [0,2,1][slot as usize % 3] {
                        return Err("wrong_reindeer".into());
                    }
                    self.owl_deer += 1;
                    self.owl_sleigh = Some(tick);
                } else if elapsed < crate::ticks(15.) || i != Some(1) {
                    return Err("carousel_locked".into());
                } else if field == "carousel" {
                    self.owl_carousel = Some(tick);
                } else if self.owl_deer == 3 {
                    self.owl_sleigh = Some(tick);
                } else {
                    return Err("sleigh_locked".into());
                }
            } else if field == "reply" {
                let sent = self.owl_sent.ok_or("mail_not_sent")?;
                let gate = track.village.platform;
                Self::near(pos, [gate[0]+2.735, -2.463, gate[2]+0.725], 1.95)?;
                if pos.z > 4.48 || self.night.step != 5 || i != Some(1)
                    || tick < sent.saturating_add(crate::ticks(15.))
                    || self.owl_reply.is_some_and(|last| tick < last.saturating_add(crate::ticks(9.)))
                {
                    return Err("reply_locked".into());
                }
                self.owl_reply = Some(tick);
            } else {
                // Only the visitor side of the cabin counter is playable.
                if !(36.76..=40.94).contains(&pos.x) || pos.z > -19.47 || pos.y < 5.05 {
                    return Err("out_of_reach".into());
                }
                if field == "sorted" {
                    // Tens identify the tray, units the slot. An envelope cannot be filed
                    // under the wrong sign, removed by a stale edit or credited twice.
                    let slot = match i {
                        Some(12) => 2, Some(20) => 0, Some(31) => 1,
                        _ => return Err("wrong_pigeonhole".into()),
                    };
                    Self::near(pos, [39.498+slot as f32*0.46, 6.624, -19.087], 2.32)?;
                    if self.owl_sorted & (1<<slot) != 0 {
                        return Err("letter_already_sorted".into());
                    }
                    self.owl_sorted |= 1<<slot;
                } else if field == "sent" {
                    Self::near(pos, [39.013,6.579,-19.482], 2.32)?;
                    if i != Some(1) || self.owl_sorted != 7 || self.owl_sent.is_some() {
                        return Err("dispatch_locked".into());
                    }
                    self.owl_sent = Some(tick);
                } else {
                    return Err("unsupported_property".into());
                }
            }
            return Ok(());
        }
        if key == "StarlightCabaret.moonPoints" || key == "StarlightCabaret.miniRun" {
            let line = map.moon_line().ok_or("unsupported_property")?;
            let opened = self.star_open.ok_or("observatory_locked")?;
            let points = key == "StarlightCabaret.moonPoints";
            let at = if points { line.lever } else { line.bell };
            Self::near(pos, at, 1.85)?;
            if pos.z > at[2] + 0.42 || tick < opened + crate::ticks(2.45) {
                return Err("out_of_reach".into());
            }
            if expected.is_null() || self.mini_run.is_some_and(|d| tick < d + crate::ticks(15.)) {
                return Err("turnout_locked".into());
            }
            if points {
                if i != Some(i32::from(!self.moon_points)) {
                    return Err("invalid_switch".into());
                }
                self.moon_points = !self.moon_points;
            } else {
                if !self.moon_points || i != Some(1) {
                    return Err("invalid_dispatch".into());
                }
                // Only the server schedules crossings. A regular lap takes
                // 12 seconds, the siding adds six including the platform stop.
                let base = self.mini_run.map_or(opened + crate::ticks(9.), |d| d + crate::ticks(18.));
                let lap = crate::ticks(12.);
                let wait = (tick + crate::ticks(0.8)).saturating_sub(base);
                let departure = base + wait.div_ceil(lap) * lap;
                self.mini_run = Some(departure);
                self.first_run.get_or_insert(departure);
            }
            return Ok(());
        }
        if key == "StarlightCabaret.orrery" {
            use crate::world::Orrery;
            let o = map.orrery().ok_or("unsupported_property")?;
            let proposed = i.and_then(|v| u16::try_from(v).ok()).ok_or("invalid_alignment")?;
            if expected.is_null() || self.star_open.is_some() {
                return Err("invalid_alignment".into());
            }
            if self.chart == 0 {
                Self::near(pos, o.lens, 2.1)?;
                if proposed != Orrery::code(o.start) {
                    return Err("invalid_observation".into());
                }
            } else {
                Self::near(pos, o.centre, 2.42)?;
                if self.valves.contains(&None) || pos.z >= o.wall[2] {
                    return Err("observatory_locked".into());
                }
                let stops = self.chart - 1;
                let single_step = [1, 8, 64].iter().any(|&unit| {
                    let next = if stops / unit % 8 == 7 { stops - 7 * unit } else { stops + unit };
                    proposed == next + 1
                });
                if !single_step { return Err("invalid_alignment".into()); }
                if proposed == Orrery::code(o.target) { self.star_open = Some(tick); }
            }
            self.chart = proposed;
            return Ok(());
        }
        if let Some(side) = key.strip_prefix("StarlightCabaret.boiler.") {
            let boiler = map.boiler.as_ref().ok_or("unsupported_property")?;
            let id = match side {
                "left" => 0,
                "right" => 1,
                _ => return Err("unsupported_property".into()),
            };
            Self::near(pos, boiler.valves[id], 2.05)?;
            if pos.z > boiler.valves[id][2] + 0.1 || self.valves[id].is_some()
                || expected.as_i64() != Some(0) || !matches!(i, Some(v) if v != 0)
            {
                return Err("invalid_valve_turn".into());
            }
            // A client requests a turn. Only the room can choose the time or move the wall.
            self.valves[id] = Some(tick);
            return Ok(());
        }
        if key == "StarlightCabaret.v1.light" {
            Self::near(pos, map.microphone, 2.6)?;
            if value.as_bool() != Some(self.dim) {
                return Err("invalid_transition".into());
            }
            self.dim = !self.dim;
            return Ok(());
        }
        if let Some(n) = key.strip_prefix("StarlightCabaret.v1.gift") {
            let g = n.parse::<usize>().map_err(|_| "invalid_gift")?;
            if g >= 4 {
                return Err("invalid_gift".into());
            }
            let old = self.gifts[g];
            let next = i.ok_or("invalid_value")?;
            if old >= 0 && next == -actor {
                if self.gifts.contains(&-actor) {
                    return Err("already_carrying".into());
                }
                let target = if old == 0 {
                    Vector::from_array(map.gifts[g]) + Vector::Y * 0.22
                } else {
                    let t = Vector::from_array(map.tables[old as usize - 1]);
                    let a = g as f32 * std::f32::consts::FRAC_PI_2;
                    t + Vector::new(0.31 * a.cos(), 1.01, 0.31 * a.sin())
                };
                Self::near(pos, target.to_array(), 2.2)?;
            } else if old == -actor && (0..=12).contains(&next) {
                if next > 0 {
                    Self::near(
                        pos,
                        (Vector::from_array(map.tables[next as usize - 1]) + Vector::Y * 0.7)
                            .to_array(),
                        2.2,
                    )?;
                }
            } else {
                return Err("invalid_gift_transition".into());
            }
            self.gifts[g] = next;
            return Ok(());
        }
        if key == "StarlightCabaret.v1.festival" {
            let old = self.festival;
            let mut strike = None;
            let next = if matches!(old, 0 | 5) && i != Some(old as i32) {
                Self::near(pos, map.festival_stations[0], 2.7)?;
                if old == 0 { 1 } else { 0 }
            } else if old == 4 && i != Some(4) {
                Self::near(pos, map.festival_stations[2], 3.)?;
                5
            } else {
                let center = Vector::from_array(map.festival_stations[1]);
                let points = [
                    (center - Vector::X * 0.92).to_array(),
                    center.to_array(),
                    (center + Vector::X * 0.92).to_array(),
                ];
                let bell = Self::near_any(pos, &points, 2.2)?;
                strike = Some(bell);
                if !(1..=3).contains(&old) {
                    old // free play before and after the melody
                } else if bell == [0, 2, 1][old as usize - 1] {
                    old + 1
                } else {
                    1
                }
            };
            if i != Some(next as i32) {
                return Err("invalid_transition".into());
            }
            if let Some(bell) = strike {
                self.parlours.bells[bell] = now;
            } else if next == 1 {
                self.parlours.workshop = now;
            }
            self.festival = next;
            return Ok(());
        }
        if let Some(name) = key.strip_prefix("StarlightCabaret.post.") {
            let id = ["letter", "tag", "atlas", "lock", "music", "bearing", "sky"]
                .iter()
                .position(|s| *s == name)
                .ok_or("unsupported_property")?;
            match id {
                0..=2 => {
                    let target = if id == 0 && pos.distance(Vector::new(-24.44, 1.81, -12.80)) < 2.2
                    {
                        [-24.44, 1.81, -12.80]
                    } else {
                        map.post_clues[id]
                    };
                    Self::near(pos, target, 2.3)?;
                    if (id != 0 && self.post[id] != 0) || i != Some(1) {
                        return Err("invalid_transition".into());
                    }
                    if id == 0 {
                        self.parlours.letter = now;
                    }
                    self.post[id] = 1;
                }
                3 => {
                    if self.post[..3] != [1, 1, 1] || self.post[3] >= 3 {
                        return Err("missing_clues".into());
                    }
                    let button = Self::near_any(pos, &map.seal_buttons, 2.2)?;
                    let old = self.post[3];
                    let next = if button == [1, 0, 2][old as usize] {
                        old + 1
                    } else {
                        0
                    };
                    if i != Some(next) {
                        return Err("invalid_transition".into());
                    }
                    self.parlours.seals[button] = now;
                    self.post[3] = next;
                    if next == 3 {
                        self.post[4] = now;
                    }
                }
                4 => {
                    Self::near_any(pos, &map.seal_buttons, 2.2)?;
                    if self.post[3] != 3 || Self::age(now, self.post[4]) < 7. {
                        return Err("mechanism_busy".into());
                    }
                    self.post[4] = now;
                }
                5 => {
                    Self::near(pos, map.telescope, 2.6)?;
                    if Self::age(now, self.post[6]) < 8.2 {
                        return Err("mechanism_busy".into());
                    }
                    let next = (self.post[5] + 1) % 3;
                    if i != Some(next) {
                        return Err("invalid_transition".into());
                    }
                    self.parlours.scope = now;
                    self.post[5] = next;
                    if next == 2 {
                        self.post[6] = now;
                    }
                }
                _ => return Err("server_clock_only".into()),
            }
            return Ok(());
        }
        if let Some(name) = key.strip_prefix("StarlightCabaret.encore.") {
            let id = ["front", "middle", "back", "show"]
                .iter()
                .position(|s| *s == name)
                .ok_or("unsupported_property")?;
            if id < 3 {
                let tables: Vec<_> = map.tables[id * 4..id * 4 + 4]
                    .iter()
                    .map(|p| (Vector::from_array(*p) + Vector::Y * 0.75).to_array())
                    .collect();
                Self::near_any(pos, &tables, 2.2)?;
                if Self::age(now, self.encore[3]) < 9. {
                    return Err("mechanism_busy".into());
                }
                self.encore[id] = now;
            }
            self.encore_step(now);
            return Ok(());
        }
        if let Some(name) = key.strip_prefix("StarlightCabaret.rail.") {
            let id = [
                "ticket",
                "west",
                "north",
                "east",
                "trip",
                "firstArrival",
                "globe",
                "tap",
            ]
            .iter()
            .position(|s| *s == name)
            .ok_or("unsupported_property")?;
            if id == 5 {
                return Err("server_clock_only".into());
            }
            Self::near(pos, map.rail_stations[id.min(5)], 2.6)?;
            match id {
                0 => {
                    if i != Some(1) {
                        return Err("invalid_transition".into());
                    }
                    self.parlours.rail[0] = now;
                    self.rail[0] = 1;
                }
                1..=3 => {
                    if self.rail[0] != 1 || self.rail[5] != 0 || i != Some(1 - self.rail[id]) {
                        return Err("signal_locked".into());
                    }
                    self.parlours.rail[id] = now;
                    self.rail[id] = 1 - self.rail[id];
                }
                4 => {
                    if (self.rail[5] == 0 && self.rail[..4] != [1, 1, 1, 1])
                        || Self::age(now, self.rail[4]) < 12.3
                    {
                        return Err("signal_not_ready".into());
                    }
                    self.rail[4] = now;
                    if self.rail[5] == 0 {
                        self.rail[5] = now;
                    }
                }
                6 => {
                    if self.rail[5] == 0 || Self::age(now, self.rail[6]) < 12. {
                        return Err("mechanism_busy".into());
                    }
                    self.rail[6] = now;
                    self.parlours.globe_tap = 0;
                }
                7 => {
                    // Compare the previous tap and the winding it belongs to.
                    // The server alone dates the splash, leaving the tune running.
                    if expected.is_null() || i != Some(self.rail[6]) || self.riding(&actor) {
                        return Err("invalid_globe_tap".into());
                    }
                    if self.rail[5] == 0
                        || !(0.0..10.3).contains(&Self::age(now, self.rail[6]))
                        || Self::age(now, self.parlours.globe_tap) < 0.65
                    {
                        return Err("mechanism_busy".into());
                    }
                    self.parlours.globe_tap = now;
                }
                _ => unreachable!(),
            }
            return Ok(());
        }
        if let Some(name) = key.strip_prefix("StarlightCabaret.route.") {
            return crate::route::intent(self, map, actor, pos, now, name, i);
        }
        if key == "StarlightCabaret.loop.direction" {
            let direction = i.ok_or("invalid_direction")?;
            if ![-2, -1, 0, 1].contains(&direction) {
                return Err("invalid_direction".into());
            }
            if !self.berths.contains(&actor) {
                let track = Track::new(map);
                // The handle sits behind the cab, off the centre line (express_yard.py).
                let handle = track.at(self.progress) + track.frame(self.progress) * Vector::new(-0.82, 1.29, 2.54);
                let platform = |s| track.at(Self::car_at(s, 0)) + Vector::new(-3.23, 1.14, 0.);
                // Allow for the client's feet vs the server's capsule centre and motion in transit.
                if pos.distance(handle) > 2.3 && pos.distance(platform(0.)) > 3. {
                    return Err("out_of_reach".into());
                }
            }
            // Older clients still have an order for the old halt (-1): it is the round, like -2.
            self.direction = if direction < 0 { ROUND } else { direction as i8 };
            self.dwell_ticks = 0;
            return Ok(());
        }
        Err("unsupported_property".into())
    }
    fn encore_step(&mut self, now: i32) {
        let show = self.encore[3];
        if self.encore[..3]
            .iter()
            .all(|s| *s != 0 && (show == 0 || s.wrapping_sub(show) > 0) && Self::age(now, *s) < 25.)
        {
            self.encore[3] = now;
        }
    }
    pub fn step(&mut self, map: &Map, tick: u64) {
        self.encore_step(Self::clock(tick));
        self.route.step(self.speed);
        let track = Track::new(map);
        // Once clear of the platform a round is simply the way home. Told so at once, no client foresees a stop at the old
        // halt: one from before 2.34.42 brakes there for an order below zero, and only for that. (A train an older save left
        // on its way to the halt, or standing at it with the order still in force, goes home by the same rule.)
        if self.direction < 0 && track.delta(0., self.progress).abs() > CLEAR_OF_PLATFORM {
            self.direction = 1;
        }
        self.dwell_ticks = 0;
        let left = if track.delta(self.progress, 0.).abs() < 0.055 {
            if self.direction < 0 { track.length } else { 0. }
        } else {
            track.ahead(self.progress, 0.)
        };
        let desired = if self.direction == 0 {
            0.
        } else {
            // Brake along a curve gentler than the 2.35 m/s² the next line allows. On the limit
            // itself a tick's lag carried the train past the platform, and with the whole lap
            // "ahead" again it never stopped at a station at all.
            track.target_speed(self.progress, left)
        };
        let change = (desired - self.speed).clamp(-2.35 / crate::TICK_HZ as f32, 1.25 / crate::TICK_HZ as f32);
        self.speed = (self.speed + change).max(0.);
        self.progress = (self.progress + self.speed / crate::TICK_HZ as f32).rem_euclid(track.length);
    }
    /// Standing with nowhere to go: braked, or home. Not a train just ordered off (it goes on by itself).
    pub fn idle(&self, map: &Map) -> bool {
        if self.speed >= 0.05 {
            return false;
        }
        let track = Track::new(map);
        match self.direction {
            0 => true,
            1 => track.delta(self.progress, 0.).abs() < 0.055,
            _ => false,
        }
    }
    /// The timetable, once a tick (see `NOTICE_TICKS`). `held`: the train is not the timetable's now
    /// (the night run has it, or waiting teams sit in it): nothing is due. `boarding`: somebody is
    /// getting in, and a departure that is due waits for them up to `BOARDING_WAIT`. Whether what the
    /// clients are told changed.
    pub fn timetable(&mut self, map: &Map, tick: u64, every: u64, held: bool, boarding: bool) -> bool {
        if every == 0 || held || !self.idle(map) {
            let was = self.depart_at != 0;
            self.depart_at = 0;
            return was;
        }
        if self.depart_at == 0 {
            self.depart_at = tick + every.max(NOTICE_TICKS);
            return true;
        }
        if tick < self.depart_at || (boarding && tick < self.depart_at + BOARDING_WAIT) {
            return false;
        }
        self.direction = ROUND;
        self.dwell_ticks = 0;
        self.depart_at = 0;
        true
    }
    /// Track position of carriage `car` (0 is the one behind the engine).
    pub fn car_at(progress: f32, car: usize) -> f32 {
        progress - 5.30 - car as f32 * CAR_SPACING
    }
    pub fn rider(&self, map: &Map, berth: usize) -> (Vector, Rotation) {
        let track = Track::new(map);
        let s = Self::car_at(self.progress, berth / 4);
        let (center, q) = track.coach(s);
        (
            center + q * Vector::from_array(BERTHS[berth % 4]) + Vector::Y * 0.85,
            q,
        )
    }
    pub fn board(&mut self, map: &Map, actor: i32, pos: Vector, berth: usize) -> Result<()> {
        if berth >= BERTH_COUNT || self.berths[berth] != 0 || self.riding(&actor) {
            return Err("berth_unavailable".into());
        }
        if self.speed > 0.12 {
            return Err("train_moving".into());
        }
        let track = Track::new(map);
        let (center, _) = track.coach(Self::car_at(self.progress, berth / 4));
        if pos.distance(center + Vector::Y * 1.3) > 3.6 {
            return Err("out_of_reach".into());
        }
        self.berths[berth] = actor;
        Ok(())
    }
    pub(crate) fn exit_berth(&self, actor: i32) -> Result<usize> {
        let berth = self
            .berths
            .iter()
            .position(|b| *b == actor)
            .ok_or("not_aboard")?;
        if self.speed > 0.12 {
            return Err("train_moving".into());
        }
        Ok(berth)
    }
    pub fn release(&mut self, actor: i32) -> Result<()> {
        let berth = self.exit_berth(actor)?;
        self.berths[berth] = 0;
        Ok(())
    }
}
pub struct Track<'a> {
    pub map: &'a Map,
    pub distances: Vec<f32>,
    pub length: f32,
    /// Where the straight ends and the sharp bend begins.
    pub south: f32,
}
impl<'a> Track<'a> {
    pub fn new(map: &'a Map) -> Self {
        let points = &map.express_path;
        let mut d = vec![0.];
        for i in 0..points.len() {
            d.push(
                d.last().unwrap()
                    + Vector::from_array(points[i])
                        .distance(Vector::from_array(points[(i + 1) % points.len()])),
            );
        }
        Self {
            map,
            length: *d.last().unwrap(),
            south: d[map.express_south_index],
            distances: d,
        }
    }
    pub fn at(&self, s: f32) -> Vector {
        let s = s.rem_euclid(self.length);
        let i = self
            .distances
            .partition_point(|x| *x <= s)
            .saturating_sub(1)
            .min(self.map.express_path.len() - 1);
        let t = (s - self.distances[i]) / (self.distances[i + 1] - self.distances[i]);
        Vector::from_array(self.map.express_path[i]).lerp(
            Vector::from_array(self.map.express_path[(i + 1) % self.map.express_path.len()]),
            t,
        )
    }
    pub fn ahead(&self, s: f32, t: f32) -> f32 {
        (t - s).rem_euclid(self.length)
    }
    /// The tight turn south of the yard (it begins at `south`) and the reverse curves on the way into Cabaret.
    /// Match TrainMotion.TargetSpeed. Hold the first limit until the last coach
    /// clears the bend, and use the station approach deceleration for both.
    fn target_speed(&self, s: f32, to_stop: f32) -> f32 {
        let squared = |start: f32, speed: f32| speed * speed + 2. * 1.5 * (start - s).max(0.);
        let mut limit = (4.6_f32 * 4.6).min(2. * 1.5 * to_stop);
        if Activities::car_at(s, TRAIN_CARS - 1) < self.south + 7. {
            limit = limit.min(squared(self.south + 4., 2.65));
        }
        limit.min(squared(self.length - 25., 3.1)).sqrt()
    }
    pub fn delta(&self, s: f32, t: f32) -> f32 {
        (t - s + self.length * 0.5).rem_euclid(self.length) - self.length * 0.5
    }
    /// Follow the chord between the coach's two axles. The deck stays level at the
    /// centreline height, while the running gear follows the grade on the client.
    pub fn coach(&self, s: f32) -> (Vector, Rotation) {
        const HALF_BASE: f32 = 1.52;
        let front = self.at(s + HALF_BASE);
        let rear = self.at(s - HALF_BASE);
        let mut center = (front + rear) * 0.5;
        center.y = self.at(s).y;
        let back = rear - front;
        (center, Rotation::from_rotation_y(back.x.atan2(back.z)))
    }
    pub fn frame(&self, s: f32) -> Rotation {
        let heading = (self.at(s + 0.55) - self.at(s - 0.55)).normalize();
        Rotation::from_rotation_y((-heading.x).atan2(-heading.z))
    }
}
