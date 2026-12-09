//! What passengers can do along the Frost Line (2.25). The places are given along the express's own line (metres from
//! the cabaret's platform, and metres to the side, + to the right of the way the train runs), so the client's sights
//! (Mod/RouteSights.cs, the same numbers) stand where the world has them. Nothing here is saved: a restarted world
//! starts with the bag on its crane and the bells still.
//! - The whistle cord: anybody aboard (seated, or standing in a carriage) pulls it; everybody hears the engine. Pulled
//!   while the engine passes the village below the western bank, the village answers with fireworks.
//! - The mail bag hangs from a crane beside the line; a passenger reaches for it as the carriage goes by, and if the
//!   carriage is at the crane the bag is caught (who caught it, and how many have been). It is hung again later.
//! - Bell boards stand beside the line: a snowball that bursts on one rings it, for everybody, and is counted.
use crate::activities::{Activities, Track, TRAIN_CARS};
use crate::physics::*;
use crate::world::{BoxDef, Map};
use serde_json::{Value, json};
use std::collections::BTreeMap;
type Result<T> = std::result::Result<T, String>;

/// Where the engine is while the village is in sight below the bank: the whistle there starts its fireworks.
pub const VILLAGE: (f32, f32) = (104., 160.);
/// The mail crane: along the line, to the side (+ right of the way of travel), the bag's height over the rail.
pub const MAIL: (f32, f32, f32) = (204., -1.35, 1.95);
/// How far along the line from the crane a carriage's middle may be for a hand reaching out of it to get the bag.
pub const MAIL_REACH: f32 = 2.6;
/// The bell boards: along the line, to the side, the board's height over the rail.
pub const TARGETS: [(f32, f32, f32); 4] = [(221., -5.2, 1.6), (229., 5.4, 1.9), (237., -5.6, 1.7), (245., 5.0, 1.8)];
/// A board's half size (wide, high, thick) and how near a burst must be to ring it.
const BOARD: [f32; 3] = [0.42, 0.42, 0.06];
const RING_REACH: f32 = 0.85;
const WHISTLE_EVERY: f32 = 4.;
const SHOW_EVERY: f32 = 25.;
const MAIL_REHANG: f32 = 40.;

#[derive(Clone, Default, Debug)]
pub struct Route {
    pub whistle: i32,
    pub whistled_by: i32,
    pub show: i32,
    pub mail: i32,
    pub mail_by: i32,
    pub mails: i32,
    pub rings: [i32; TARGETS.len()],
    pub hits: i32,
    /// Snowballs thrown from the train (route_world.rs).
    pub balls: i32,
}

/// A point beside the line, in the map's own measure: `s` along it, `side` metres to the right of travel, `up` over it.
pub fn beside(track: &Track, s: f32, side: f32, up: f32) -> Vector {
    let q = track.frame(s);
    // The frame looks down -heading (as the client's ScenicTrack.Frame): its +x is the left of the way of travel.
    track.at(s) + q * Vector::new(-side, up, 0.)
}

/// The boards and the crane's post, solid, as the client draws them.
pub fn colliders(map: &Map) -> Vec<BoxDef> {
    let track = Track::new(map);
    let mut out = Vec::new();
    let yaw = |s: f32| {
        let h = (track.at(s + 0.55) - track.at(s - 0.55)).normalize();
        (-h.x).atan2(-h.z).to_degrees()
    };
    for (s, side, up) in TARGETS {
        let c = beside(&track, s, side, up);
        // Thin across the line: the board faces the passengers going by.
        out.push(BoxDef { name: "Route bell board".into(), center: c.to_array(), size: [BOARD[2] * 2., BOARD[1] * 2., BOARD[0] * 2.], yaw: yaw(s) });
        let foot = beside(&track, s, side, -2.4);
        let mid = (c + foot) * 0.5 - Vector::Y * 0.21;
        out.push(BoxDef { name: "Route bell post".into(), center: mid.to_array(), size: [0.12, (c.y - foot.y - 0.42).max(0.2), 0.12], yaw: yaw(s) });
    }
    let (s, side, up) = MAIL;
    let post = beside(&track, s, side - 0.75, 0.);
    out.push(BoxDef { name: "Route mail crane".into(), center: (post + Vector::Y * (up * 0.5 - 0.6)).to_array(), size: [0.16, up + 1.4, 0.16], yaw: yaw(s) });
    out
}

fn age(now: i32, stamp: i32) -> f32 {
    if stamp == 0 { f32::INFINITY } else { now.wrapping_sub(stamp) as f32 / 1000. }
}

impl Route {
    pub fn properties(&self, put: &mut dyn FnMut(&str, Value)) {
        put("route.whistle", json!(self.whistle));
        put("route.whistledBy", json!(self.whistled_by));
        put("route.show", json!(self.show));
        put("route.mail", json!(self.mail));
        put("route.mailBy", json!(self.mail_by));
        put("route.mails", json!(self.mails));
        for (i, r) in self.rings.iter().enumerate() {
            put(&format!("route.ring{i}"), json!(r));
        }
        put("route.hits", json!(self.hits));
        put("route.balls", json!(self.balls));
    }
    /// The bag goes back on its crane a while after it was caught (whether the state changed).
    pub fn step(&mut self, now: i32) -> bool {
        if self.mail != 0 && age(now, self.mail) > MAIL_REHANG {
            self.mail = 0;
            return true;
        }
        false
    }
    /// A snowball burst at `at` (the map's own measure): the board it rang, if any.
    pub fn burst(&mut self, map: &Map, at: Vector, now: i32) -> Option<usize> {
        let track = Track::new(map);
        let i = TARGETS.iter().position(|(s, side, up)| beside(&track, *s, *side, *up).distance(at) < RING_REACH)?;
        self.rings[i] = now;
        self.hits += 1;
        Some(i)
    }
}

/// How far a point is from the nearest bell board (for the log).
pub fn near_board(map: &Map, at: Vector) -> f32 {
    let track = Track::new(map);
    TARGETS.iter().map(|(s, side, up)| beside(&track, *s, *side, *up).distance(at)).fold(f32::INFINITY, f32::min)
}

/// Which carriage of the train `pos` is in (seated in a berth of it, or standing on its deck), if any.
pub fn aboard(a: &Activities, map: &Map, actor: i32, pos: Vector) -> Option<usize> {
    if let Some(b) = a.berths.iter().position(|b| *b == actor) {
        return Some(b / 4);
    }
    let track = Track::new(map);
    (0..TRAIN_CARS).find(|car| {
        let c = track.at(Activities::car_at(a.progress, *car));
        let d = pos - c;
        Vector::new(d.x, 0., d.z).length() < 2.6 && d.y > -0.6 && d.y < 3.2
    })
}

/// A passenger's intent on one of the route's properties (`name` after "StarlightCabaret.route.").
pub fn intent(a: &mut Activities, map: &Map, actor: i32, pos: Vector, now: i32, name: &str, value: Option<i32>) -> Result<()> {
    let result = intent_inner(a, map, actor, pos, now, name, value);
    eprintln!("route: {name} by {actor} at {:.1} m, {:.1} m/s: {result:?} (show {}, bags {})", a.progress, a.speed, a.route.show, a.route.mails);
    result
}
fn intent_inner(a: &mut Activities, map: &Map, actor: i32, pos: Vector, now: i32, name: &str, value: Option<i32>) -> Result<()> {
    let car = aboard(a, map, actor, pos).ok_or("not_aboard")?;
    let track = Track::new(map);
    match name {
        "whistle" => {
            if value != Some(1) {
                return Err("invalid_value".into());
            }
            if age(now, a.route.whistle) < WHISTLE_EVERY {
                return Err("mechanism_busy".into());
            }
            a.route.whistle = now;
            a.route.whistled_by = actor;
            let s = a.progress;
            if a.speed > 0.4 && s >= VILLAGE.0 && s <= VILLAGE.1 && age(now, a.route.show) > SHOW_EVERY {
                a.route.show = now;
            }
            Ok(())
        }
        "mail" => {
            if value != Some(actor) {
                return Err("invalid_value".into());
            }
            if a.route.mail != 0 {
                return Err("mail_gone".into());
            }
            let at = Activities::car_at(a.progress, car);
            if track.delta(at, MAIL.0).abs() > MAIL_REACH {
                return Err("out_of_reach".into());
            }
            a.route.mail = now;
            a.route.mail_by = actor;
            a.route.mails += 1;
            Ok(())
        }
        _ => Err("server_clock_only".into()),
    }
}

/// The properties a client may not set by itself.
pub fn put_all(route: &Route, p: &mut BTreeMap<String, Value>) {
    route.properties(&mut |k, v| {
        p.insert(format!("StarlightCabaret.{k}"), v);
    });
}

#[cfg(test)]
mod tests {
    use super::*;
    fn map() -> Map {
        Map::read(include_bytes!("../data/cabaret.json")).unwrap()
    }
    fn riding(map: &Map, progress: f32, speed: f32) -> Activities {
        let mut a = Activities::default();
        a.progress = progress;
        a.speed = speed;
        a.berths[1] = 7;
        let _ = map;
        a
    }
    #[test]
    fn the_cord_is_for_passengers_and_over_the_village_it_brings_the_fireworks() {
        let map = map();
        let mut a = riding(&map, 50., 4.6);
        let far = Vector::new(0., 0., 0.);
        assert_eq!(intent(&mut a, &map, 9, far, 1000, "whistle", Some(1)), Err("not_aboard".into()), "one on the platform has no cord");
        intent(&mut a, &map, 7, far, 1000, "whistle", Some(1)).unwrap();
        assert_eq!((a.route.whistle, a.route.whistled_by, a.route.show), (1000, 7, 0), "away from the village it only whistles");
        assert!(intent(&mut a, &map, 7, far, 3000, "whistle", Some(1)).is_err(), "not twice within four seconds");
        // Standing on the deck of the third coach (no berth) counts as aboard.
        let track = Track::new(&map);
        let deck = track.at(Activities::car_at(a.progress, 2)) + Vector::Y * 1.1;
        intent(&mut a, &map, 9, deck, 6000, "whistle", Some(1)).unwrap();
        assert_eq!(a.route.whistled_by, 9);
        a.progress = 130.;
        intent(&mut a, &map, 7, far, 11000, "whistle", Some(1)).unwrap();
        assert_eq!(a.route.show, 11000, "over the village the whistle starts the fireworks");
        intent(&mut a, &map, 7, far, 16000, "whistle", Some(1)).unwrap();
        assert_eq!(a.route.show, 11000, "and not again until they are over");
        let mut p = BTreeMap::new();
        put_all(&a.route, &mut p);
        assert_eq!(p["StarlightCabaret.route.show"], json!(11000));
    }
    #[test]
    fn the_mail_bag_is_caught_only_from_the_coach_at_the_crane_and_hangs_again_later() {
        let map = map();
        // Berth 1 is in the first coach, 5.30 m behind the engine.
        let mut a = riding(&map, MAIL.0 + 5.30 - 6., 4.6);
        let far = Vector::ZERO;
        assert_eq!(intent(&mut a, &map, 7, far, 1000, "mail", Some(7)), Err("out_of_reach".into()), "six metres short of the crane");
        assert!(intent(&mut a, &map, 7, far, 1000, "mail", Some(8)).is_err(), "only for oneself");
        a.progress = MAIL.0 + 5.30 + 1.5;
        intent(&mut a, &map, 7, far, 1000, "mail", Some(7)).unwrap();
        assert_eq!((a.route.mail, a.route.mail_by, a.route.mails), (1000, 7, 1));
        assert_eq!(intent(&mut a, &map, 7, far, 1100, "mail", Some(7)), Err("mail_gone".into()));
        assert!(!a.route.step(30_000) && a.route.mail == 1000, "still gone half a minute on");
        assert!(a.route.step(42_000) && a.route.mail == 0, "hung again after forty seconds");
        a.progress = MAIL.0 + 5.30 + 4.9 * 2.;
        a.berths[1] = 0;
        a.berths[9] = 7;
        intent(&mut a, &map, 7, far, 50_000, "mail", Some(7)).unwrap();
        assert_eq!(a.route.mails, 2, "from the third coach as it passes");
        assert_eq!(intent(&mut a, &map, 7, far, 50_000, "show", Some(1)), Err("server_clock_only".into()));
    }
    #[test]
    fn a_burst_on_a_board_rings_its_bell_and_nowhere_else() {
        let map = map();
        let track = Track::new(&map);
        let mut r = Route::default();
        let (s, side, up) = TARGETS[2];
        let face = beside(&track, s, side, up) + (beside(&track, s, 0., up) - beside(&track, s, side, up)).normalize() * 0.08;
        assert_eq!(r.burst(&map, face, 500), Some(2));
        assert_eq!((r.rings[2], r.hits), (500, 1));
        assert_eq!(r.burst(&map, beside(&track, s, side, up + 2.), 600), None);
        assert_eq!(colliders(&map).len(), TARGETS.len() * 2 + 1);
        for b in colliders(&map) {
            assert!(b.size.iter().all(|x| *x > 0.05 && x.is_finite()) && b.center.iter().all(|x| x.is_finite()), "{b:?}");
        }
    }
}
