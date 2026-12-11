//! Native authoritative Starlight Cabaret state. No Unity, Wine, PUN client or
//! game DLL is loaded by this process. Photon transport stays in Luxon.
pub const PROTOCOL: u16 = 1;
/// The most players one room takes. Sixty: the compact motion datagram carries eighty to a packet and
/// state goes out as patches, so the old thirty of one uncompressed datagram no longer binds. The
/// capacity bench can be compiled with RED_HUMAN_LIMIT set to try other sizes.
pub const HUMAN_LIMIT: usize = match option_env!("RED_HUMAN_LIMIT") {
    Some(text) => parse_limit(text),
    None => 60,
};
/// Chairs at the tables, drinks on them and arrival anchors in the hall: what the map is built with.
/// Guests beyond these arrive in the courtyard and stand.
pub const MAP_SEATS: usize = 30;
/// The hall's chairs and the benches and logs out of doors together: a seat is one byte on the wire, and
/// 255 is "none".
pub const MAX_SEATS: usize = 120;
const fn parse_limit(text: &str) -> usize {
    let bytes = text.as_bytes();
    let (mut i, mut n) = (0, 0);
    while i < bytes.len() {
        assert!(bytes[i].is_ascii_digit(), "RED_HUMAN_LIMIT must be a number");
        n = n * 10 + (bytes[i] - b'0') as usize;
        i += 1;
    }
    assert!(n >= 1 && n <= 250, "RED_HUMAN_LIMIT out of range");
    n
}
/// The world's rate: Unity's own (physics::STEP), so a body moves on the server step for step as for a host of the
/// stock game. State goes out at the same rate.
pub const TICK_HZ: u32 = 50;
/// A span of the world's time in ticks. Timers are kept in ticks; written in seconds they keep their length whatever
/// the rate (2.18 and before ticked 30 times a second).
pub const fn ticks(seconds: f64) -> u64 {
    (seconds * TICK_HZ as f64 + 0.5) as u64
}
pub mod engine;
pub mod physics;
pub mod world;

pub mod activities;
pub mod route;

pub mod motor;
pub mod commands;
