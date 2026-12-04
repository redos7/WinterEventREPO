//! The way back for one release (`--features rapier`): the world on Rapier 0.36, the engine of 2.18, at the same rate
//! and under the same laws as on PhysX. Rapier's own words are the world's words; what the world has learnt to say since
//! (a static and a dynamic friction, the stock grabber's inertia frame and angular acceleration) is said here in Rapier.
pub use rapier3d::prelude::*;

pub const ENGINE: &str = "rapier-0.36";
/// Rapier reports nothing of its own: the world's NaN guards are all there is.
pub fn errors() -> u64 {
    0
}

/// What the world says to a collider builder that Rapier says otherwise.
pub trait ColliderWords {
    /// Rapier has one friction: the dynamic one.
    fn frictions(self, r#static: f32, dynamic: f32) -> Self;
}
impl ColliderWords for ColliderBuilder {
    fn frictions(self, _static: f32, dynamic: f32) -> Self {
        self.friction(dynamic)
    }
}
/// What the world says to a body that Rapier says otherwise.
pub trait BodyWords {
    /// How the axes of the body's principal inertia are turned in it (Unity's Rigidbody.inertiaTensorRotation).
    fn inertia_rotation(&self) -> Rotation;
    /// The inertia about those axes.
    fn principal_inertia(&self) -> Vector;
    /// Unity's AddTorque(ForceMode.Acceleration) for a step: the spin changes by it whatever the inertia.
    fn apply_angular_acceleration(&mut self, acceleration: Vector, wake_up: bool);
}
impl BodyWords for RigidBody {
    fn inertia_rotation(&self) -> Rotation {
        self.mass_properties().local_mprops.principal_inertia_local_frame
    }
    fn principal_inertia(&self) -> Vector {
        self.mass_properties().local_mprops.principal_inertia()
    }
    fn apply_angular_acceleration(&mut self, acceleration: Vector, wake_up: bool) {
        let w = self.angvel() + acceleration * super::STEP;
        self.set_angvel(w, wake_up);
    }
}
