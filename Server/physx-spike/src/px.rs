//! A thin layer over physx-sys (PhysX 4.1): a scene set up the way Unity sets up its own from the game's
//! physics settings, and the few calls the native world needs. Unsafe inside, plain values outside.
use physx_sys::*;
use std::ptr::null_mut;

/// PX_PHYSICS_VERSION of the headers physx-sys 0.8.2 builds (4.1.1); Unity's player checks for 0x04010200.
pub const PHYSX_VERSION: u32 = (4 << 24) + (1 << 16) + (1 << 8);

/// The game's own physics settings (REPO_Data/globalgamemanagers, PhysicsManager and TimeManager; confirmed at
/// run time by the probe): 50 Hz, PGS with 6 position and 1 velocity iterations, patch friction, PCM contacts,
/// contact offset 0.01, bounce threshold 2 m/s, sleep threshold 0.005, angular speed capped at 20 rad/s,
/// depenetration at 10 m/s, no enhanced determinism.
#[derive(Clone, Copy, Debug)]
pub struct Settings {
    pub dt: f32,
    pub gravity: [f32; 3],
    pub position_iterations: u32,
    pub velocity_iterations: u32,
    pub contact_offset: f32,
    pub bounce_threshold: f32,
    pub sleep_threshold: f32,
    pub max_angular_speed: f32,
    pub max_depenetration: f32,
    pub enhanced_determinism: bool,
}
impl Settings {
    pub fn unity() -> Self {
        Self {
            // Unity keeps the step as a rational (2822399 / 141120000 s) and steps PhysX with its float.
            dt: 0.019_999_992,
            gravity: [0., -9.81, 0.],
            position_iterations: 6,
            velocity_iterations: 1,
            contact_offset: 0.01,
            bounce_threshold: 2.,
            sleep_threshold: 0.005,
            max_angular_speed: 20.,
            max_depenetration: 10.,
            enhanced_determinism: false,
        }
    }
}
#[derive(Clone, Copy, Debug, PartialEq)]
pub enum Combine {
    Average,
    Min,
    Multiply,
    Max,
}
#[derive(Clone, Copy, Debug)]
pub struct Material {
    pub dynamic: f32,
    pub r#static: f32,
    pub bounce: f32,
    pub friction_combine: Combine,
    pub bounce_combine: Combine,
}
impl Material {
    pub const fn new(dynamic: f32, r#static: f32, bounce: f32, friction_combine: Combine, bounce_combine: Combine) -> Self {
        Self { dynamic, r#static, bounce, friction_combine, bounce_combine }
    }
}
#[derive(Clone, Debug)]
pub enum Shape {
    Box([f32; 3]),
    Sphere(f32),
    /// Upright (Unity's direction 1): radius, the half height of the straight part, and its centre's height
    /// over the body's origin (the player's capsule stands on its origin: centre 0.85).
    Capsule(f32, f32, f32),
    /// A cylinder has no primitive in PhysX 4 (nor in Unity): a convex hull of this many sides.
    Cylinder { half_height: f32, radius: f32, sides: u32 },
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct Body(pub usize);
pub struct Dynamic {
    actor: *mut PxRigidDynamic,
    shape: *mut PxShape,
}
pub struct Px {
    foundation: *mut PxFoundation,
    physics: *mut PxPhysics,
    cooking: *mut PxCooking,
    dispatcher: *mut PxDefaultCpuDispatcher,
    scene: *mut PxScene,
    pub settings: Settings,
    bodies: Vec<Dynamic>,
    materials: Vec<(Material, *mut PxMaterial)>,
    /// Seconds spent cooking meshes.
    pub cooking_seconds: f64,
}
fn v3(v: [f32; 3]) -> PxVec3 {
    PxVec3 { x: v[0], y: v[1], z: v[2] }
}
fn q4(q: [f32; 4]) -> PxQuat {
    PxQuat { x: q[0], y: q[1], z: q[2], w: q[3] }
}
fn combine(c: Combine) -> PxCombineMode::Enum {
    match c {
        Combine::Average => PxCombineMode::eAVERAGE,
        Combine::Min => PxCombineMode::eMIN,
        Combine::Multiply => PxCombineMode::eMULTIPLY,
        Combine::Max => PxCombineMode::eMAX,
    }
}
/// Unity's pairs: every pair that touches is solved, and found by sweeping too when either body asks for it.
unsafe extern "C" fn filter(info: *mut FilterShaderCallbackInfo) -> u16 {
    unsafe {
        let flags = &mut *(*info).pairFlags;
        flags.mBits |= (PxPairFlag::eSOLVE_CONTACT | PxPairFlag::eDETECT_DISCRETE_CONTACT | PxPairFlag::eDETECT_CCD_CONTACT) as u16;
    }
    0
}
impl Px {
    pub fn new(settings: Settings) -> Self {
        unsafe {
            let foundation = physx_create_foundation();
            let physics = physx_create_physics(foundation);
            let scale = PxPhysics_getTolerancesScale(physics);
            let mut params = PxCookingParams_new(scale);
            // Unity cooks mesh colliders welded and cleaned, with the default BVH midphase.
            params.meshWeldTolerance = 0.001;
            params.meshPreprocessParams.mBits |= PxMeshPreprocessingFlag::eWELD_VERTICES as u32;
            let cooking = phys_PxCreateCooking(PHYSX_VERSION, foundation, &params);
            let mut desc = PxSceneDesc_new(scale);
            desc.gravity = v3(settings.gravity);
            // Zero worker threads: the room's thread steps it, as the world steps each room now.
            let dispatcher = phys_PxDefaultCpuDispatcherCreate(0, null_mut());
            desc.cpuDispatcher = dispatcher as *mut PxCpuDispatcher;
            enable_custom_filter_shader(&mut desc, filter, 1);
            desc.frictionType = PxFrictionType::ePATCH;
            desc.solverType = PxSolverType::ePGS;
            desc.bounceThresholdVelocity = settings.bounce_threshold;
            desc.broadPhaseType = PxBroadPhaseType::eSAP;
            let mut flags = PxSceneFlag::eENABLE_PCM | PxSceneFlag::eENABLE_CCD | PxSceneFlag::eENABLE_ACTIVE_ACTORS;
            if settings.enhanced_determinism {
                flags |= PxSceneFlag::eENABLE_ENHANCED_DETERMINISM;
            }
            desc.flags = PxSceneFlags { mBits: flags };
            let scene = PxPhysics_createScene_mut(physics, &desc);
            assert!(!scene.is_null(), "PhysX scene");
            Self { foundation, physics, cooking, dispatcher, scene, settings, bodies: Vec::new(), materials: Vec::new(), cooking_seconds: 0. }
        }
    }
    fn material(&mut self, m: Material) -> *mut PxMaterial {
        if let Some((_, p)) = self.materials.iter().find(|(k, _)| {
            k.dynamic == m.dynamic && k.r#static == m.r#static && k.bounce == m.bounce && k.friction_combine == m.friction_combine && k.bounce_combine == m.bounce_combine
        }) {
            return *p;
        }
        unsafe {
            let p = PxPhysics_createMaterial_mut(self.physics, m.r#static, m.dynamic, m.bounce);
            PxMaterial_setFrictionCombineMode_mut(p, combine(m.friction_combine));
            PxMaterial_setRestitutionCombineMode_mut(p, combine(m.bounce_combine));
            self.materials.push((m, p));
            p
        }
    }
    fn shape(&mut self, shape: &Shape, m: Material) -> *mut PxShape {
        let mat = self.material(m);
        let flags = PxShapeFlags { mBits: (PxShapeFlag::eSIMULATION_SHAPE | PxShapeFlag::eSCENE_QUERY_SHAPE) as u8 };
        unsafe {
            let s = match *shape {
                Shape::Box(h) => {
                    let g = PxBoxGeometry_new_1(h[0], h[1], h[2]);
                    PxPhysics_createShape_mut(self.physics, &g as *const _ as *const PxGeometry, mat, true, flags)
                }
                Shape::Sphere(r) => {
                    let g = PxSphereGeometry_new_1(r);
                    PxPhysics_createShape_mut(self.physics, &g as *const _ as *const PxGeometry, mat, true, flags)
                }
                Shape::Capsule(r, half, centre) => {
                    let g = PxCapsuleGeometry_new_1(r, half);
                    let s = PxPhysics_createShape_mut(self.physics, &g as *const _ as *const PxGeometry, mat, true, flags);
                    // PhysX's capsule lies along x; Unity's upright one is turned a quarter about z.
                    let h = std::f32::consts::FRAC_1_SQRT_2;
                    let pose = PxTransform { q: PxQuat { x: 0., y: 0., z: h, w: h }, p: v3([0., centre, 0.]) };
                    PxShape_setLocalPose_mut(s, &pose);
                    s
                }
                Shape::Cylinder { half_height, radius, sides } => {
                    let mut points = Vec::new();
                    for i in 0..sides {
                        let a = i as f32 / sides as f32 * std::f32::consts::TAU;
                        for y in [-half_height, half_height] {
                            points.push(v3([radius * a.cos(), y, radius * a.sin()]));
                        }
                    }
                    let mut desc = PxConvexMeshDesc_new();
                    desc.points.count = points.len() as u32;
                    desc.points.stride = std::mem::size_of::<PxVec3>() as u32;
                    desc.points.data = points.as_ptr() as *const _;
                    desc.flags = PxConvexFlags { mBits: PxConvexFlag::eCOMPUTE_CONVEX as u16 };
                    let started = std::time::Instant::now();
                    let mut result = PxConvexMeshCookingResult::eSUCCESS;
                    let mesh = PxCooking_createConvexMesh(self.cooking, &desc, PxPhysics_getPhysicsInsertionCallback_mut(self.physics), &mut result);
                    self.cooking_seconds += started.elapsed().as_secs_f64();
                    assert!(!mesh.is_null(), "convex cooking");
                    let mut g = PxConvexMeshGeometry_new();
                    g.convexMesh = mesh;
                    g.scale = PxMeshScale_new();
                    PxPhysics_createShape_mut(self.physics, &g as *const _ as *const PxGeometry, mat, true, flags)
                }
            };
            PxShape_setContactOffset_mut(s, self.settings.contact_offset);
            PxShape_setRestOffset_mut(s, 0.);
            s
        }
    }
    pub fn add_static_box(&mut self, center: [f32; 3], half: [f32; 3], rotation: [f32; 4], m: Material) {
        let s = self.shape(&Shape::Box(half), m);
        unsafe {
            let pose = PxTransform { q: q4(rotation), p: v3(center) };
            let actor = PxPhysics_createRigidStatic_mut(self.physics, &pose);
            PxRigidActor_attachShape_mut(actor as *mut PxRigidActor, s);
            PxScene_addActor_mut(self.scene, actor as *mut PxActor, std::ptr::null());
        }
    }
    /// A static triangle mesh (a MeshCollider that is not convex), cooked here.
    pub fn add_static_mesh(&mut self, vertices: &[[f32; 3]], triangles: &[[u32; 3]], m: Material) {
        let mat = self.material(m);
        unsafe {
            let mut desc = PxTriangleMeshDesc_new();
            desc.points.count = vertices.len() as u32;
            desc.points.stride = 12;
            desc.points.data = vertices.as_ptr() as *const _;
            desc.triangles.count = triangles.len() as u32;
            desc.triangles.stride = 12;
            desc.triangles.data = triangles.as_ptr() as *const _;
            let started = std::time::Instant::now();
            let mut result = PxTriangleMeshCookingResult::eSUCCESS;
            let mesh = PxCooking_createTriangleMesh(self.cooking, &desc, PxPhysics_getPhysicsInsertionCallback_mut(self.physics), &mut result);
            self.cooking_seconds += started.elapsed().as_secs_f64();
            assert!(!mesh.is_null(), "triangle mesh cooking");
            let mut g = PxTriangleMeshGeometry_new();
            g.triangleMesh = mesh;
            g.scale = PxMeshScale_new();
            let flags = PxShapeFlags { mBits: (PxShapeFlag::eSIMULATION_SHAPE | PxShapeFlag::eSCENE_QUERY_SHAPE) as u8 };
            let s = PxPhysics_createShape_mut(self.physics, &g as *const _ as *const PxGeometry, mat, true, flags);
            PxShape_setContactOffset_mut(s, self.settings.contact_offset);
            PxShape_setRestOffset_mut(s, 0.);
            let pose = PxTransform { q: q4([0., 0., 0., 1.]), p: v3([0.; 3]) };
            let actor = PxPhysics_createRigidStatic_mut(self.physics, &pose);
            PxRigidActor_attachShape_mut(actor as *mut PxRigidActor, s);
            PxScene_addActor_mut(self.scene, actor as *mut PxActor, std::ptr::null());
        }
    }
    /// A Rigidbody as Unity makes one: mass with the inertia of its collider, the scene's iterations, sleep
    /// threshold, angular cap and depenetration speed on every body.
    #[allow(clippy::too_many_arguments)]
    pub fn add_dynamic(&mut self, shape: &Shape, m: Material, position: [f32; 3], rotation: [f32; 4], mass: f32, linear_damping: f32, angular_damping: f32, ccd: bool) -> Body {
        let s = self.shape(shape, m);
        let st = self.settings;
        unsafe {
            let pose = PxTransform { q: q4(rotation), p: v3(position) };
            let actor = PxPhysics_createRigidDynamic_mut(self.physics, &pose);
            PxRigidActor_attachShape_mut(actor as *mut PxRigidActor, s);
            let rb = actor as *mut PxRigidBody;
            PxRigidBodyExt_setMassAndUpdateInertia_mut_1(rb, mass, std::ptr::null(), false);
            PxRigidBody_setLinearDamping_mut(rb, linear_damping);
            PxRigidBody_setAngularDamping_mut(rb, angular_damping);
            PxRigidBody_setMaxAngularVelocity_mut(rb, st.max_angular_speed);
            PxRigidBody_setMaxDepenetrationVelocity_mut(rb, st.max_depenetration);
            PxRigidDynamic_setSolverIterationCounts_mut(actor, st.position_iterations, st.velocity_iterations);
            PxRigidDynamic_setSleepThreshold_mut(actor, st.sleep_threshold);
            if ccd {
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eENABLE_CCD, true);
            }
            PxScene_addActor_mut(self.scene, actor as *mut PxActor, std::ptr::null());
            self.bodies.push(Dynamic { actor, shape: s });
            Body(self.bodies.len() - 1)
        }
    }
    fn rb(&self, b: Body) -> *mut PxRigidBody {
        self.bodies[b.0].actor as *mut PxRigidBody
    }
    /// RigidbodyConstraints.FreezeRotation as Unity does it: an infinite inertia, not PhysX's lock flags. With the lock
    /// flags the friction at a walker's foot (0.85 m under its centre) is spent partly on a turn the solver then takes
    /// back, and a walker let go on the Idle material eased to a stop over five steps where the game's stops in one.
    /// SPIKE_LOCK_FLAGS=1 brings the lock flags back, to see that difference.
    pub fn lock_rotation(&mut self, b: Body) {
        if std::env::var_os("SPIKE_LOCK_FLAGS").is_some() {
            let bits = PxRigidDynamicLockFlag::eLOCK_ANGULAR_X | PxRigidDynamicLockFlag::eLOCK_ANGULAR_Y | PxRigidDynamicLockFlag::eLOCK_ANGULAR_Z;
            unsafe { PxRigidDynamic_setRigidDynamicLockFlags_mut(self.bodies[b.0].actor, PxRigidDynamicLockFlags { mBits: bits as u8 }) }
        } else {
            unsafe { PxRigidBody_setMassSpaceInertiaTensor_mut(self.rb(b), &v3([0.; 3])) }
        }
    }
    /// Collider.sharedMaterial = m (the walker's Move and Idle, a prop on and off the ice).
    pub fn set_material(&mut self, b: Body, m: Material) {
        let mut mat = self.material(m);
        let shape = self.bodies[b.0].shape;
        unsafe {
            let mut current: *mut PxMaterial = null_mut();
            PxShape_getMaterials(shape, &mut current, 1, 0);
            if current == mat {
                return;
            }
            PxShape_setMaterials_mut(shape, &mut mat as *mut *mut PxMaterial as *const *mut PxMaterial, 1);
        }
    }
    pub fn set_damping(&mut self, b: Body, linear: f32, angular: f32) {
        unsafe {
            PxRigidBody_setLinearDamping_mut(self.rb(b), linear);
            PxRigidBody_setAngularDamping_mut(self.rb(b), angular);
        }
    }
    pub fn set_velocity(&mut self, b: Body, v: [f32; 3]) {
        unsafe { PxRigidBody_setLinearVelocity_mut(self.rb(b), &v3(v), true) }
    }
    /// Unity's AddForce in its four modes (force, acceleration, impulse, velocity change).
    pub fn add_force(&mut self, b: Body, f: [f32; 3], mode: PxForceMode::Enum) {
        unsafe { PxRigidBody_addForce_mut(self.rb(b), &v3(f), mode, true) }
    }
    pub fn add_force_at(&mut self, b: Body, f: [f32; 3], at: [f32; 3], mode: PxForceMode::Enum) {
        unsafe { PxRigidBodyExt_addForceAtPos_mut(self.rb(b), &v3(f), &v3(at), mode, true) }
    }
    pub fn velocity_at(&self, b: Body, at: [f32; 3]) -> [f32; 3] {
        let v = unsafe { PxRigidBodyExt_getVelocityAtPos_mut(self.rb(b), &v3(at)) };
        [v.x, v.y, v.z]
    }
    pub fn mass(&self, b: Body) -> f32 {
        unsafe { PxRigidBody_getMass(self.rb(b)) }
    }
    /// The centre of mass in the world.
    pub fn center(&self, b: Body) -> [f32; 3] {
        unsafe {
            let pose = PxRigidActor_getGlobalPose(self.rb(b) as *const PxRigidActor);
            let local = PxRigidBody_getCMassLocalPose(self.rb(b));
            let p = PxTransform_transform(&pose, &local.p);
            [p.x, p.y, p.z]
        }
    }
    /// Position, linear and angular velocity, rotation (x, y, z, w), asleep.
    pub fn state(&self, b: Body) -> [f32; 14] {
        unsafe {
            let rb = self.rb(b);
            let pose = PxRigidActor_getGlobalPose(rb as *const PxRigidActor);
            let v = PxRigidBody_getLinearVelocity(rb);
            let w = PxRigidBody_getAngularVelocity(rb);
            let sleeping = PxRigidDynamic_isSleeping(self.bodies[b.0].actor);
            [pose.p.x, pose.p.y, pose.p.z, v.x, v.y, v.z, w.x, w.y, w.z, pose.q.x, pose.q.y, pose.q.z, pose.q.w, if sleeping { 1. } else { 0. }]
        }
    }
    pub fn step(&mut self) {
        unsafe {
            PxScene_simulate_mut(self.scene, self.settings.dt, null_mut(), null_mut(), 0, true);
            let mut error = 0u32;
            PxScene_fetchResults_mut(self.scene, true, &mut error);
        }
    }
    pub fn body_count(&self) -> usize {
        self.bodies.len()
    }
}
impl Drop for Px {
    fn drop(&mut self) {
        unsafe {
            PxScene_release_mut(self.scene);
            PxDefaultCpuDispatcher_release_mut(self.dispatcher);
            PxCooking_release_mut(self.cooking);
            PxPhysics_release_mut(self.physics);
            PxFoundation_release_mut(self.foundation);
        }
    }
}
