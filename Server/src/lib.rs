//! Native authoritative Starlight Cabaret state. No Unity, Wine, PUN client or
//! game DLL is loaded by this process. Photon transport stays in Luxon.
pub const PROTOCOL: u16 = 1;
pub const HUMAN_LIMIT: usize = 30;
pub const TICK_HZ: u32 = 30;
pub mod engine;
pub mod world;

pub mod activities;

pub mod motor;
