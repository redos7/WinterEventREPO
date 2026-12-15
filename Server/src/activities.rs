//! Server-owned Cabaret mechanisms. Clients submit bounded CAS intentions;
//! proximity, transitions, ownership and clocks are decided here, never by PUN.
use crate::world::Map;
use crate::physics::*;
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::collections::BTreeMap;
type Result<T> = std::result::Result<T, String>;
#[derive(Clone, Default, Serialize, Deserialize, Debug)]
#[serde(deny_unknown_fields)]
pub struct Activities {
    pub dim: bool,
    pub gifts: [i32; 4],
    pub festival: u8,
    pub post: [i32; 7],
    pub encore: [i32; 4],
    pub rail: [i32; 7],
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
}
/// The train's own timetable (2.18.3). Standing idle (braked, or arrived where it was sent) it sets
/// off by itself on the Frost Line round: to the Frost Halt, a stop there, and on round to the
/// cabaret, a whole lap from the cabaret's platform. It goes every `RED_TRAIN_EVERY` seconds of
/// standing (600 unless set; 0 switches the timetable off) and is told `NOTICE_TICKS` before.
pub const NOTICE_TICKS: u64 = crate::ticks(30.);
/// A boarding settles in this long (the client puts the body into the berth a moment after the seat).
pub const BOARDING_SETTLE: u64 = crate::ticks(3.);
/// How long past its time a departure waits for somebody still getting in; then it goes (a body
/// left on the line is shoved aside by the train, as ever).
pub const BOARDING_WAIT: u64 = crate::ticks(30.);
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
/// Distance along the track from one carriage centre to the next.
pub const CAR_SPACING: f32 = 4.9;
pub(crate) const BERTHS: [[f32; 3]; 4] = [
    [-0.48, 1.25, -1.03],
    [-0.48, 1.25, 1.03],
    [0.48, 1.30, -1.03],
    [0.48, 1.30, 1.03],
];
impl Activities {
    pub fn validate(&self, map: &Map) -> Result<()> {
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
    pub fn detach(&mut self, actor: i32) {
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
        for g in &mut self.gifts {
            if *g < 0 {
                *g = 0;
            }
        }
        self.berths = [0; BERTH_COUNT];
    }
    pub fn clock(tick: u64) -> i32 {
        {
            let n = (tick as u128 * 1000 / crate::TICK_HZ as u128) as u32 as i32;
            if n == 0 { 1 } else { n }
        }
    }
    fn age(now: i32, stamp: i32) -> f32 {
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
        put("v1.light", json!(!self.dim));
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
            let next = if old == 0 || old == 5 {
                Self::near(pos, map.festival_stations[0], 2.7)?;
                if old == 0 { 1 } else { 0 }
            } else if old == 4 {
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
                if bell == [0, 2, 1][old as usize - 1] {
                    old + 1
                } else {
                    1
                }
            };
            if i != Some(next as i32) {
                return Err("invalid_transition".into());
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
                    if self.post[id] != 0 || i != Some(1) {
                        return Err("invalid_transition".into());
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
            ]
            .iter()
            .position(|s| *s == name)
            .ok_or("unsupported_property")?;
            if id == 5 {
                return Err("server_clock_only".into());
            }
            Self::near(pos, map.rail_stations[if id == 6 { 5 } else { id }], 2.6)?;
            match id {
                0 => {
                    if self.rail[0] != 0 || i != Some(1) {
                        return Err("invalid_transition".into());
                    }
                    self.rail[0] = 1;
                }
                1..=3 => {
                    if self.rail[0] != 1 || self.rail[5] != 0 || i != Some(1 - self.rail[id]) {
                        return Err("signal_locked".into());
                    }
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
                if pos.distance(handle) > 2.3 && pos.distance(platform(0.)) > 3. && pos.distance(platform(track.south)) > 3. {
                    return Err("out_of_reach".into());
                }
            }
            self.direction = direction as i8;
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
        let target = if self.direction < 0 { track.south } else { 0. };
        let left = track.ahead(self.progress, target);
        let left = if track.delta(self.progress, target).abs() < 0.055 {
            0.
        } else {
            left
        };
        if self.direction == -2 && left == 0. && self.speed < 0.05 {
            self.dwell_ticks += 1;
            if self.dwell_ticks as u64 >= crate::ticks(4.) {
                self.direction = 1;
                self.dwell_ticks = 0;
            }
        } else {
            self.dwell_ticks = 0;
        }
        let desired = if self.direction == 0 {
            0.
        } else {
            // Brake along a curve gentler than the 2.35 m/s² the next line allows. On the limit
            // itself a tick's lag carried the train past the platform, and with the whole lap
            // "ahead" again it never stopped at a station at all.
            4.6_f32.min((2. * 1.5 * left).sqrt())
        };
        let change = (desired - self.speed).clamp(-2.35 / crate::TICK_HZ as f32, 1.25 / crate::TICK_HZ as f32);
        self.speed = (self.speed + change).max(0.);
        self.progress = (self.progress + self.speed / crate::TICK_HZ as f32).rem_euclid(track.length);
    }
    /// Standing with nowhere to go: braked, or arrived where it was sent. Not the stop at the Frost
    /// Halt on the round, nor a train just ordered off (it goes on by itself).
    pub fn idle(&self, map: &Map) -> bool {
        if self.speed >= 0.05 {
            return false;
        }
        let track = Track::new(map);
        let arrived = |target: f32| track.delta(self.progress, target).abs() < 0.055;
        match self.direction {
            0 => true,
            1 => arrived(0.),
            -1 => arrived(track.south),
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
        self.direction = -2;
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
        let q = track.frame(s);
        (
            track.at(s) + q * Vector::from_array(BERTHS[berth % 4]) + Vector::Y * 0.85,
            q,
        )
    }
    pub fn board(&mut self, map: &Map, actor: i32, pos: Vector, berth: usize) -> Result<()> {
        if berth >= BERTH_COUNT || self.berths[berth] != 0 || self.berths.contains(&actor) {
            return Err("berth_unavailable".into());
        }
        if self.speed > 0.12 {
            return Err("train_moving".into());
        }
        let track = Track::new(map);
        if pos.distance(track.at(Self::car_at(self.progress, berth / 4)) + Vector::Y * 1.3) > 3.6 {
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
    pub fn delta(&self, s: f32, t: f32) -> f32 {
        (t - s + self.length * 0.5).rem_euclid(self.length) - self.length * 0.5
    }
    pub fn frame(&self, s: f32) -> Rotation {
        let heading = (self.at(s + 0.55) - self.at(s - 0.55)).normalize();
        Rotation::from_rotation_y((-heading.x).atan2(-heading.z))
    }
}
