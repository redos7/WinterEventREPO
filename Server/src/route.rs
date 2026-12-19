//! What passengers can do along the Frost Line (2.25). The places are given along the express's own line (metres from
//! the cabaret's platform, and metres to the side, + to the right of the way the train runs), so the client's sights
//! (Mod/RouteSights.cs, the same numbers) stand where the world has them. Nothing here is saved: a restarted world
//! starts with the bag on its crane and the bells still. Everything is done with the game's own verbs (the owner, 10 Dec):
//! - Snow: each coach carries a crate of snow on each end wall. The use key (as on snowy ground) packs a snowball there
//!   for whoever is aboard by it, seated or standing; the ball lies on the crate, riding with the coach, to be taken with
//!   the stock grabber and thrown (route_world.rs). It leaves the hand with the train's speed.
//! - The whistle cord: a handle on a cord under each coach's canopy, a prop held with the stock grabber; drawn far enough
//!   it blows the whistle (everybody hears it). Drawn while the engine passes the village below the western bank, the
//!   village answers with fireworks.
//! - The mail bag hangs from a crane beside the line, a prop: taken off the hook by hand from a passing coach, it is one's
//!   to carry, set down or throw. Lying untouched a while, it is hung again.
//! - Bell boards stand beside the line: a snowball that bursts on one rings it, for everybody, and is counted. Thrown from
//!   the moving train it pays the thrower a coin (a few a ride, each board once a ride).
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
/// The bell boards: along the line, to the side, the board's height over the rail.
pub const TARGETS: [(f32, f32, f32); 4] = [(221., -5.2, 1.6), (229., 5.4, 1.9), (237., -5.6, 1.7), (245., 5.0, 1.8)];
/// A board's half size (wide, high, thick) and how near a burst must be to ring it.
pub const BOARD: [f32; 3] = [0.42, 0.42, 0.06];
const RING_REACH: f32 = 1.0;
/// How far each board is turned from facing straight across the line toward the coaches coming at it (degrees): seen
/// from a seat as the ball is let go (7-13 m before it), a board square to the line is nearly edge-on (2-3 degrees wide)
/// and a ball meets it glancing and skims off it unbroken.
pub const BOARD_TURN: f32 = 35.;
/// A thrown ball that is turned this hard (m/s) within this reach of a board's centre has struck it: the bell rings even
/// if the ball, glancing, skims on unbroken.
pub const GLANCE_BLOW: f32 = 2.0;
pub const GLANCE_REACH: f32 = 0.8;
/// A loose thing in a carriage slower than this over its floor (m/s) lies still in it (route_world.rs route_carry).
pub const ABOARD_REST: f32 = 0.12;
/// How fast (1/s) a roll over a carriage's floor dies away (about the stock ball's angular drag of 1.5 on a rough floor).
pub const ABOARD_ROLL: f32 = 1.5;
/// Faster than this over the floor (m/s), a thing is flying through the carriage, not riding in it.
pub const ABOARD_FLYING: f32 = 4.;
/// Where a ball thrown aboard from behind its thrower's eye is let go from instead: this far along the throw.
pub const HAND_REACH: f32 = 0.55;
const WHISTLE_EVERY: f32 = 4.;
const SHOW_EVERY: f32 = 25.;
/// Seconds a caught bag lies untouched before it is hung on its crane again.
pub const MAIL_REHANG: f32 = 40.;
/// The snow crates on a coach's end walls, in the coach's frame (x to the left of travel, up over the rail, z backward):
/// where a packed ball lies on each.
pub const CRATES: [[f32; 3]; 2] = [[0.58, 1.70, -2.02], [-0.58, 1.70, 2.02]];
/// How far (across the floor) from a crate one may be to pack a ball out of it: from every place in the coach.
pub const CRATE_REACH: f32 = 3.3;
/// Balls lying on one crate at most, and how long one lies there untaken before it falls back into the snow.
pub const CRATE_BALLS: usize = 3;
pub const CRATE_KEEP: f32 = 25.;
/// The whistle cord's handle at rest (coach frame: over the right-hand bench backs, mid-coach, within a short reach of
/// every place in it and out of the aisle), how far it gives, and how far it is drawn to blow the whistle.
pub const CORD: [f32; 3] = [0.75, 2.6, 0.0];
pub const CORD_GIVE: f32 = 0.42;
pub const CORD_PULL: f32 = 0.24;
/// Coins for bells rung from the moving train: at most so many to one thrower a ride, each board once a ride for him
/// and not again within a minute; thrown from the ground or a standing train a bell pays nothing.
pub const COINS_A_RIDE: u32 = 3;
pub const COIN_BOARD_EVERY: f32 = 60.;
pub const COIN_TRAIN_SPEED: f32 = 1.0;
/// A throw is the thrower's for so long (a ball lying about and pushed into a board later is nobody's).
pub const THROW_OWNED: f32 = 4.;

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
    /// Snowballs thrown from the train.
    pub balls: i32,
    /// Rides begun (the train moving off), for the coins' cap.
    pub run: i32,
    moving: bool,
    /// The last coin paid: when, to whom, for which board; and how many have been paid.
    pub coin: i32,
    pub coin_by: i32,
    pub coin_board: i32,
    pub coins: i32,
    paid: BTreeMap<i32, (i32, u32)>,
    paid_board: BTreeMap<(i32, usize), (i32, i32)>,
    /// Who threw a prop, from the moving train or not, and when (route_world.rs).
    pub thrown: BTreeMap<usize, (i32, bool, i32)>,
    /// The thrown balls' pace a tick ago, to tell a glancing blow on a board (route_world.rs).
    pub flying: BTreeMap<usize, Vector>,
    /// Loose things lying or rolling in a carriage: which deck body (motion.rs deck_bodies) and the floor's pace under
    /// them last step (route_world.rs route_carry).
    pub aboard: BTreeMap<usize, (usize, Vector)>,
    /// Balls lying on the crates: lump, coach, crate, when packed (clock).
    pub crated: Vec<(usize, usize, usize, i32)>,
    /// The prop whose burst snow.rs is telling of this moment.
    pub bursting: Option<usize>,
    /// Each coach's cord handle: where it is from its rest (coach frame), whether it has blown since it was let back.
    pub cord: [[f32; 3]; TRAIN_CARS],
    pub cord_blown: [bool; TRAIN_CARS],
    /// When the caught bag was last in a hand (clock).
    pub mail_held: i32,
    /// The first of the route's props (cords, then the bag), found once.
    pub first: Option<usize>,
}

/// A point beside the line, in the map's own measure: `s` along it, `side` metres to the right of travel, `up` over it.
pub fn beside(track: &Track, s: f32, side: f32, up: f32) -> Vector {
    let q = track.frame(s);
    // The frame looks down -heading (as the client's ScenicTrack.Frame): its +x is the left of the way of travel.
    track.at(s) + q * Vector::new(-side, up, 0.)
}
/// A point of a coach (its own frame), in the map's own measure.
pub fn in_coach(track: &Track, progress: f32, car: usize, local: [f32; 3]) -> Vector {
    let (center, turn) = track.coach(Activities::car_at(progress, car));
    center + turn * Vector::from_array(local)
}


/// The boards and the crane's post, solid, as the client draws them.
pub fn colliders(map: &Map) -> Vec<BoxDef> {
    let track = Track::new(map);
    let mut out = Vec::new();
    let yaw = |s: f32| {
        let h = (track.at(s + 0.55) - track.at(s - 0.55)).normalize();
        (-h.x).atan2(-h.z).to_degrees()
    };
    for (i, (s, side, up)) in TARGETS.into_iter().enumerate() {
        let c = beside(&track, s, side, up);
        // Thin across the line, turned toward the coaches coming at it: the board faces the passengers coming by.
        out.push(BoxDef { name: "Route bell board".into(), center: c.to_array(), size: [BOARD[2] * 2., BOARD[1] * 2., BOARD[0] * 2.], yaw: board_yaw(&track, i) });
        let foot = beside(&track, s, side, -2.4);
        let mid = (c + foot) * 0.5 - Vector::Y * 0.21;
        out.push(BoxDef { name: "Route bell post".into(), center: mid.to_array(), size: [0.12, (c.y - foot.y - 0.42).max(0.2), 0.12], yaw: yaw(s) });
    }
    let (s, side, up) = MAIL;
    let post = beside(&track, s, side - 0.75, 0.);
    out.push(BoxDef { name: "Route mail crane".into(), center: (post + Vector::Y * (up * 0.5 - 0.6)).to_array(), size: [0.16, up + 1.4, 0.16], yaw: yaw(s) });
    out
}

/// A board's yaw (degrees, as BoxDef has it): square to the line, then turned BOARD_TURN toward where the train comes from.
pub fn board_yaw(track: &Track, i: usize) -> f32 {
    let (s, side, up) = TARGETS[i];
    let h = (track.at(s + 0.55) - track.at(s - 0.55)).normalize();
    let square = (-h.x).atan2(-h.z).to_degrees();
    let c = beside(track, s, side, up);
    let coming = (beside(track, s - 10., 0., up) - c).normalize();
    // The face is the box's local x (either side); of the two turns, the one whose face looks more at the coming train.
    let face = |yaw: f32| (glam_rot(yaw) * Vector::X).dot(coming).abs();
    if face(square + BOARD_TURN) >= face(square - BOARD_TURN) { square + BOARD_TURN } else { square - BOARD_TURN }
}
/// The face's normal (toward the line) of board `i`, in the map's own measure.
pub fn board_normal(track: &Track, i: usize) -> Vector {
    let (s, side, up) = TARGETS[i];
    let n = glam_rot(board_yaw(track, i)) * Vector::X;
    if n.dot(track.at(s) - beside(track, s, side, up)) >= 0. { n } else { -n }
}
fn glam_rot(yaw: f32) -> crate::physics::Rotation {
    crate::physics::Rotation::from_rotation_y(yaw.to_radians())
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
        put("route.coin", json!(self.coin));
        put("route.coinBy", json!(self.coin_by));
        put("route.coinBoard", json!(self.coin_board));
        put("route.coins", json!(self.coins));
    }
    /// Counts the rides: one begins when the train moves off.
    pub fn step(&mut self, speed: f32) {
        if !self.moving && speed.abs() > 0.5 {
            self.moving = true;
            self.run += 1;
        } else if self.moving && speed.abs() < 0.05 {
            self.moving = false;
        }
    }
    /// The whistle blown by `actor` (the cord drawn): whether it blew (not again within four seconds).
    pub fn blow(&mut self, actor: i32, progress: f32, speed: f32, now: i32) -> bool {
        if age(now, self.whistle) < WHISTLE_EVERY {
            return false;
        }
        self.whistle = now;
        self.whistled_by = actor;
        if speed > 0.4 && progress >= VILLAGE.0 && progress <= VILLAGE.1 && age(now, self.show) > SHOW_EVERY {
            self.show = now;
        }
        true
    }
    /// A snowball burst at `at` (the map's own measure): the board it rang, if any.
    pub fn burst(&mut self, map: &Map, at: Vector, now: i32) -> Option<usize> {
        let track = Track::new(map);
        let i = TARGETS.iter().position(|(s, side, up)| beside(&track, *s, *side, *up).distance(at) < RING_REACH)?;
        self.rings[i] = now;
        self.hits += 1;
        Some(i)
    }
    /// A thrown ball turned hard at `at` (the map's own measure): the board it struck glancing, if any (rung).
    pub fn glance(&mut self, map: &Map, at: Vector, now: i32) -> Option<usize> {
        let track = Track::new(map);
        let i = TARGETS.iter().position(|(s, side, up)| beside(&track, *s, *side, *up).distance(at) < GLANCE_REACH)?;
        self.rings[i] = now;
        self.hits += 1;
        Some(i)
    }
    /// Whether a bell rung by `actor` on `board` pays him a coin (and it is counted paid): only thrown from the moving
    /// train, COINS_A_RIDE a ride, each board once a ride and not twice within COIN_BOARD_EVERY.
    pub fn reward(&mut self, actor: i32, board: usize, from_train: bool, now: i32) -> bool {
        if !from_train || actor == 0 {
            return false;
        }
        let run = self.run;
        let ride = self.paid.get(&actor).filter(|(r, _)| *r == run).map_or(0, |(_, n)| *n);
        if ride >= COINS_A_RIDE {
            return false;
        }
        if let Some((r, at)) = self.paid_board.get(&(actor, board)) {
            if *r == run || age(now, *at) < COIN_BOARD_EVERY {
                return false;
            }
        }
        self.paid.insert(actor, (run, ride + 1));
        self.paid_board.insert((actor, board), (run, now));
        self.coin = now;
        self.coin_by = actor;
        self.coin_board = board as i32;
        self.coins += 1;
        true
    }
}

pub(crate) fn age(now: i32, stamp: i32) -> f32 {
    if stamp == 0 { f32::INFINITY } else { now.wrapping_sub(stamp) as f32 / 1000. }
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
        let (c, _) = track.coach(Activities::car_at(a.progress, *car));
        let d = pos - c;
        Vector::new(d.x, 0., d.z).length() < 2.6 && d.y > -0.6 && d.y < 3.2
    })
}

/// The properties a client may not set by itself.
pub fn put_all(route: &Route, p: &mut BTreeMap<String, Value>) {
    route.properties(&mut |k, v| {
        p.insert(format!("StarlightCabaret.{k}"), v);
    });
}


/// A client's word on one of the route's properties (`name` after "StarlightCabaret.route."): none is a client's to set;
/// passengers do everything with the game's own verbs (route_world.rs).
pub fn intent(_a: &mut Activities, _map: &Map, _actor: i32, _pos: Vector, _now: i32, _name: &str, _value: Option<i32>) -> Result<()> {
    Err("server_clock_only".into())
}

#[cfg(test)]
mod tests {
    use super::*;
    fn map() -> Map {
        Map::read(include_bytes!("../data/cabaret.json")).unwrap()
    }
    #[test]
    fn the_whistle_blows_once_in_four_seconds_and_over_the_village_brings_the_fireworks() {
        let mut r = Route::default();
        assert!(r.blow(7, 50., 4.6, 1000));
        assert_eq!((r.whistle, r.whistled_by, r.show), (1000, 7, 0), "away from the village it only whistles");
        assert!(!r.blow(9, 50., 4.6, 3000), "not twice within four seconds");
        assert!(r.blow(9, 50., 4.6, 6000) && r.whistled_by == 9);
        assert!(r.blow(7, 130., 0.2, 11000) && r.show == 0, "a standing train does not start them");
        assert!(r.blow(7, 130., 4.6, 16000) && r.show == 16000, "over the village the whistle starts the fireworks");
        assert!(r.blow(7, 130., 4.6, 21000) && r.show == 16000, "and not again until they are over");
        let mut p = BTreeMap::new();
        put_all(&r, &mut p);
        assert_eq!(p["StarlightCabaret.route.show"], json!(16000));
        let mut a = Activities::default();
        assert_eq!(intent(&mut a, &map(), 7, Vector::ZERO, 1, "whistle", Some(1)), Err("server_clock_only".into()), "no key of its own");
    }
    #[test]
    fn bells_pay_a_coin_only_from_the_moving_train_a_few_a_ride_each_board_once() {
        let mut r = Route::default();
        r.step(0.);
        assert!(!r.reward(7, 0, false, 1000), "rung from the ground: nothing");
        r.step(4.6);
        assert_eq!(r.run, 1, "a ride begins when the train moves off");
        assert!(r.reward(7, 0, true, 1000));
        assert_eq!((r.coin, r.coin_by, r.coin_board, r.coins), (1000, 7, 0, 1));
        assert!(!r.reward(7, 0, true, 3000), "the same board twice in a ride: nothing");
        assert!(r.reward(8, 0, true, 3000), "another passenger has his own");
        assert!(r.reward(7, 1, true, 4000) && r.reward(7, 2, true, 5000));
        assert!(!r.reward(7, 3, true, 6000), "three a ride at most");
        // The train stops and goes again: a new ride, but a board paid a moment ago still pays nothing.
        r.step(0.);
        r.step(4.6);
        assert_eq!(r.run, 2);
        assert!(!r.reward(7, 2, true, 30_000), "within a minute of the last coin for that board");
        assert!(r.reward(7, 3, true, 30_000), "a board not paid yet");
        assert!(r.reward(7, 0, true, 70_000), "a minute on, in a new ride");
        assert!(!r.reward(0, 1, true, 70_000));
        assert_eq!(r.coins, 6);
        // Back and forth past the boards in one ride pays no more than COINS_A_RIDE.
        let mut s = Route::default();
        s.step(4.6);
        let paid = (0..40).filter(|i| s.reward(5, *i as usize % TARGETS.len(), true, 1000 + i * 1000)).count();
        assert_eq!(paid as u32, COINS_A_RIDE);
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
