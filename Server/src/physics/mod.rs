//! The world's physics engine, behind the words the world speaks: bodies, colliders and their materials, kinematic
//! bodies, collision groups, rays and overlaps. The words are Rapier's (the engine of 2.18 and before), so the world
//! reads the same over either engine.
//!
//! By default the engine is PhysX 4.1.2, the one Unity 6000.3 ships and REPO runs, set up the way Unity sets up its own
//! from the game's physics settings (see `physx::Settings`): what a body does on the server is what it does for a host
//! of the stock game. `cargo build --release --features rapier` builds the Rapier world instead; it stays for one
//! release as the way back, and runs at the same rate under the same laws.
#[cfg(not(feature = "rapier"))]
mod physx;
#[cfg(not(feature = "rapier"))]
pub use physx::*;
#[cfg(feature = "rapier")]
mod rapier;
#[cfg(feature = "rapier")]
pub use rapier::*;

/// Unity's fixed step, which REPO keeps at its default: a rational of 2822399 / 141120000 s that Unity hands PhysX as
/// this float. Stepped at a round 0.02 instead, the recorded stock scenarios came out a step off the game's own.
pub const STEP: f32 = 0.019_999_992;
