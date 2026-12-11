//! PhysX 4.1.2 (vendored physx-sys, Server/vendor) in the words the world speaks. Unsafe inside, plain values outside.
//!
//! One SDK per process (PhysX allows one foundation), one scene per room, stepped on the room's own thread with no
//! worker threads: a room is replayed bit for bit. Cooked meshes and materials are shared by every room. Every value
//! handed to PhysX is checked first (a NaN fed to the solver spreads to every body it touches), every body is checked
//! after each step, and PhysX's own complaints go to the log (`physx_error`) and are counted (`errors`).
use super::STEP;
use physx_sys::*;
use std::{
    cell::Cell,
    collections::HashMap,
    ffi::{CStr, c_void},
    ops::{Index, IndexMut},
    ptr::null_mut,
    sync::{
        Mutex, OnceLock,
        atomic::{AtomicU64, Ordering},
    },
};

pub use glamx::{Pose3 as Pose, Quat as Rotation, Vec3 as Vector};
pub type Real = f32;
pub type AngVector = Vector;
pub const ENGINE: &str = "physx-4.1.2";

/// The game's own physics settings (REPO_Data/globalgamemanagers, PhysicsManager and TimeManager, read back at run time
/// by the probe `--outdoor-check physics`): PGS with 6 position and 1 velocity iterations, patch friction, PCM contacts,
/// contact offset 0.01, bounce threshold 2 m/s, sleep threshold 0.005, angular speed capped at 20 rad/s, depenetration
/// at 10 m/s, sweep and prune, no enhanced determinism.
#[derive(Clone, Copy, Debug)]
pub struct Settings {
    pub position_iterations: u32,
    pub velocity_iterations: u32,
    pub contact_offset: f32,
    pub bounce_threshold: f32,
    pub sleep_threshold: f32,
    pub max_angular_speed: f32,
    pub max_depenetration: f32,
}
pub const UNITY: Settings = Settings {
    position_iterations: 6,
    velocity_iterations: 1,
    contact_offset: 0.01,
    bounce_threshold: 2.,
    sleep_threshold: 0.005,
    max_angular_speed: 20.,
    max_depenetration: 10.,
};
const VERSION: u32 = version(4, 1, 2);

// ---------------------------------------------------------------- the SDK, one per process
struct Ptr<T>(*mut T);
unsafe impl<T> Send for Ptr<T> {}
unsafe impl<T> Sync for Ptr<T> {}
#[derive(Clone, Copy, PartialEq, Debug)]
struct MaterialKey {
    friction: [f32; 2],
    restitution: f32,
    combine: [CoefficientCombineRule; 2],
}
struct Sdk {
    physics: Ptr<PxPhysics>,
    cooking: Ptr<PxCooking>,
    materials: Mutex<Vec<(MaterialKey, Ptr<PxMaterial>)>>,
    meshes: Mutex<HashMap<u64, Ptr<PxTriangleMesh>>>,
    hulls: Mutex<HashMap<u64, Ptr<PxConvexMesh>>>,
}
static ERRORS: AtomicU64 = AtomicU64::new(0);
thread_local! {
    /// PhysX reports on the thread that called it; a room's thread sees its own room's complaints here.
    static THREAD_ERRORS: Cell<u64> = const { Cell::new(0) };
}
/// Every complaint PhysX has made in this process.
pub fn errors() -> u64 {
    ERRORS.load(Ordering::Relaxed)
}
/// The complaints PhysX made on this thread (a test's own room).
pub fn thread_errors() -> u64 {
    THREAD_ERRORS.with(Cell::get)
}
unsafe extern "C" fn report(code: PxErrorCode::Enum, message: *const i8, file: *const i8, line: u32, _: *const c_void) {
    // (Information is not a complaint.)
    if code == PxErrorCode::eDEBUG_INFO {
        return;
    }
    let n = ERRORS.fetch_add(1, Ordering::Relaxed) + 1;
    THREAD_ERRORS.with(|c| c.set(c.get() + 1));
    // The first fifty in full, then every power of two: a fault repeated every step must not fill the disk.
    if n <= 50 || n.is_power_of_two() {
        let text = |p: *const i8| if p.is_null() { "".into() } else { unsafe { CStr::from_ptr(p) }.to_string_lossy() };
        eprintln!("physx_error: code {code} {} ({}:{line}); {n} so far", text(message), text(file));
    }
}
fn sdk() -> &'static Sdk {
    static SDK: OnceLock<Sdk> = OnceLock::new();
    SDK.get_or_init(|| unsafe {
        let errors = create_error_callback(report, null_mut());
        let foundation = phys_PxCreateFoundation(VERSION, get_default_allocator() as *mut PxAllocatorCallback, errors);
        assert!(!foundation.is_null(), "PhysX foundation");
        let physics = physx_create_physics(foundation);
        assert!(!physics.is_null(), "PhysX physics");
        let mut params = PxCookingParams_new(PxPhysics_getTolerancesScale(physics));
        // Unity cooks mesh colliders welded and cleaned, with the default midphase.
        params.meshWeldTolerance = 0.001;
        params.meshPreprocessParams.mBits |= PxMeshPreprocessingFlag::eWELD_VERTICES as u32;
        let cooking = phys_PxCreateCooking(VERSION, foundation, &params);
        assert!(!cooking.is_null(), "PhysX cooking");
        Sdk {
            physics: Ptr(physics),
            cooking: Ptr(cooking),
            materials: Mutex::new(Vec::new()),
            meshes: Mutex::new(HashMap::new()),
            hulls: Mutex::new(HashMap::new()),
        }
    })
}
fn combine(c: CoefficientCombineRule) -> PxCombineMode::Enum {
    match c {
        CoefficientCombineRule::Average => PxCombineMode::eAVERAGE,
        CoefficientCombineRule::Min => PxCombineMode::eMIN,
        CoefficientCombineRule::Multiply => PxCombineMode::eMULTIPLY,
        CoefficientCombineRule::Max => PxCombineMode::eMAX,
    }
}
/// Materials are shared by every room and never changed once made: a body that changes its material is given another.
fn material(key: MaterialKey) -> *mut PxMaterial {
    let s = sdk();
    let mut all = s.materials.lock().unwrap();
    if let Some((_, m)) = all.iter().find(|(k, _)| *k == key) {
        return m.0;
    }
    unsafe {
        let m = PxPhysics_createMaterial_mut(s.physics.0, key.friction[0], key.friction[1], key.restitution);
        assert!(!m.is_null(), "PhysX material");
        PxMaterial_setFrictionCombineMode_mut(m, combine(key.combine[0]));
        PxMaterial_setRestitutionCombineMode_mut(m, combine(key.combine[1]));
        all.push((key, Ptr(m)));
        m
    }
}
fn fnv(h: &mut u64, bytes: &[u8]) {
    for b in bytes {
        *h = (*h ^ *b as u64).wrapping_mul(0x100000001b3);
    }
}
fn cook_mesh(vertices: &[Vector], triangles: &[[u32; 3]]) -> *mut PxTriangleMesh {
    let mut key = 0xcbf29ce484222325;
    for v in vertices {
        fnv(&mut key, bytemuck(v));
    }
    for t in triangles {
        for i in t {
            fnv(&mut key, &i.to_le_bytes());
        }
    }
    let s = sdk();
    let mut all = s.meshes.lock().unwrap();
    if let Some(m) = all.get(&key) {
        return m.0;
    }
    unsafe {
        let mut desc = PxTriangleMeshDesc_new();
        desc.points.count = vertices.len() as u32;
        desc.points.stride = 12;
        desc.points.data = vertices.as_ptr() as *const _;
        desc.triangles.count = triangles.len() as u32;
        desc.triangles.stride = 12;
        desc.triangles.data = triangles.as_ptr() as *const _;
        let mut result = PxTriangleMeshCookingResult::eSUCCESS;
        let mesh = PxCooking_createTriangleMesh(s.cooking.0, &desc, PxPhysics_getPhysicsInsertionCallback_mut(s.physics.0), &mut result);
        assert!(!mesh.is_null(), "PhysX triangle mesh cooking");
        all.insert(key, Ptr(mesh));
        mesh
    }
}
fn cook_hull(points: &[Vector]) -> *mut PxConvexMesh {
    let mut key = 0xcbf29ce484222325;
    for v in points {
        fnv(&mut key, bytemuck(v));
    }
    let s = sdk();
    let mut all = s.hulls.lock().unwrap();
    if let Some(m) = all.get(&key) {
        return m.0;
    }
    unsafe {
        let mut desc = PxConvexMeshDesc_new();
        desc.points.count = points.len() as u32;
        desc.points.stride = 12;
        desc.points.data = points.as_ptr() as *const _;
        desc.flags = PxConvexFlags { mBits: PxConvexFlag::eCOMPUTE_CONVEX as u16 };
        let mut result = PxConvexMeshCookingResult::eSUCCESS;
        let mesh = PxCooking_createConvexMesh(s.cooking.0, &desc, PxPhysics_getPhysicsInsertionCallback_mut(s.physics.0), &mut result);
        assert!(!mesh.is_null(), "PhysX convex cooking");
        all.insert(key, Ptr(mesh));
        mesh
    }
}
fn bytemuck(v: &Vector) -> &[u8] {
    unsafe { std::slice::from_raw_parts(v as *const Vector as *const u8, 12) }
}

// ---------------------------------------------------------------- conversions and checks
fn v3(v: Vector) -> PxVec3 {
    PxVec3 { x: v.x, y: v.y, z: v.z }
}
fn vec(v: PxVec3) -> Vector {
    Vector::new(v.x, v.y, v.z)
}
fn tf(p: &Pose) -> PxTransform {
    PxTransform { q: PxQuat { x: p.rotation.x, y: p.rotation.y, z: p.rotation.z, w: p.rotation.w }, p: v3(p.translation) }
}
fn pose(t: PxTransform) -> Pose {
    Pose::from_parts(vec(t.p), Rotation::from_xyzw(t.q.x, t.q.y, t.q.z, t.q.w))
}
static REJECTED: AtomicU64 = AtomicU64::new(0);
/// A value that would poison the solver is not handed to it.
fn sane(ok: bool, what: &str) -> bool {
    if !ok {
        let n = REJECTED.fetch_add(1, Ordering::Relaxed) + 1;
        if n <= 20 || n.is_power_of_two() {
            eprintln!("physx_rejected: a non-finite {what}; {n} so far");
        }
    }
    ok
}
fn pose_ok(p: &Pose) -> bool {
    p.translation.is_finite() && p.rotation.is_finite() && (p.rotation.length_squared() - 1.).abs() < 0.01
}

// ---------------------------------------------------------------- shapes
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub enum CoefficientCombineRule {
    #[default]
    Average,
    Min,
    Multiply,
    Max,
}
#[derive(Clone, Debug)]
pub struct TriMesh {
    vertices: Vec<Vector>,
    indices: Vec<[u32; 3]>,
}
impl TriMesh {
    pub fn vertices(&self) -> &[Vector] {
        &self.vertices
    }
    pub fn indices(&self) -> &[[u32; 3]] {
        &self.indices
    }
}
#[derive(Clone, Copy, Debug)]
pub struct Capsule {
    pub radius: f32,
    half: f32,
}
impl Capsule {
    pub fn half_height(&self) -> f32 {
        self.half
    }
}
#[derive(Debug)]
pub struct TriMeshBuilderError;
impl std::fmt::Display for TriMeshBuilderError {
    fn fmt(&self, f: &mut std::fmt::Formatter) -> std::fmt::Result {
        f.write_str("an empty or ill-indexed triangle mesh")
    }
}
/// Sides of the hull a cylinder becomes: PhysX 4 has no cylinder (nor has Unity, whose cups and kegs are mesh
/// colliders); its flats lie a hair inside the radius (cos 7.5° = 0.991).
pub const CYLINDER_SIDES: u32 = 24;
#[derive(Clone, Debug)]
pub enum SharedShape {
    Ball(f32),
    Cuboid(Vector),
    /// Upright, as Rapier's capsule_y: the straight part's half height, and the radius.
    Capsule(Capsule),
    Cylinder { half_height: f32, radius: f32 },
    ConvexHull(Vec<Vector>),
    TriMesh(std::sync::Arc<TriMesh>),
    Compound(Vec<(Pose, SharedShape)>),
}
impl AsRef<SharedShape> for SharedShape {
    fn as_ref(&self) -> &SharedShape {
        self
    }
}
impl SharedShape {
    pub fn ball(radius: f32) -> Self {
        Self::Ball(radius)
    }
    pub fn cuboid(hx: f32, hy: f32, hz: f32) -> Self {
        Self::Cuboid(Vector::new(hx, hy, hz))
    }
    pub fn capsule_y(half_height: f32, radius: f32) -> Self {
        Self::Capsule(Capsule { radius, half: half_height })
    }
    pub fn cylinder(half_height: f32, radius: f32) -> Self {
        Self::Cylinder { half_height, radius }
    }
    pub fn convex_hull(points: &[Vector]) -> Option<Self> {
        (points.len() >= 4 && points.iter().all(|p| p.is_finite())).then(|| Self::ConvexHull(points.to_vec()))
    }
    pub fn trimesh(vertices: Vec<Vector>, indices: Vec<[u32; 3]>) -> Result<Self, TriMeshBuilderError> {
        if vertices.is_empty() || indices.is_empty() || indices.iter().flatten().any(|i| *i as usize >= vertices.len()) {
            return Err(TriMeshBuilderError);
        }
        Ok(Self::TriMesh(std::sync::Arc::new(TriMesh { vertices, indices })))
    }
    pub fn compound(parts: Vec<(Pose, SharedShape)>) -> Self {
        Self::Compound(parts)
    }
    pub fn as_capsule(&self) -> Option<&Capsule> {
        if let Self::Capsule(c) = self { Some(c) } else { None }
    }
    pub fn as_trimesh(&self) -> Option<&TriMesh> {
        if let Self::TriMesh(t) = self { Some(t) } else { None }
    }
    pub fn as_ball(&self) -> Option<f32> {
        if let Self::Ball(r) = self { Some(*r) } else { None }
    }
    /// Where a ray first meets this shape put so, in lengths of `ray.dir`.
    pub fn cast_ray(&self, at: &Pose, ray: &Ray, max_toi: f32, _solid: bool) -> Option<f32> {
        let length = ray.dir.length();
        if length < 1e-9 || !ray.origin.is_finite() {
            return None;
        }
        let dir = ray.dir / length;
        let mut parts = Vec::new();
        self.geometries(*at, &mut parts);
        let mut best: Option<f32> = None;
        for (g, p, _) in parts {
            let mut hit = unsafe { PxRaycastHit_new() };
            let flags = PxHitFlags { mBits: PxHitFlag::eDEFAULT as u16 };
            let n = unsafe { PxGeometryQuery_raycast_mut(&v3(ray.origin), &v3(dir), g.ptr(), &tf(&p), max_toi * length, flags, 1, &mut hit) };
            if n > 0 && best.is_none_or(|b| hit.distance < b) {
                best = Some(hit.distance);
            }
        }
        best.map(|d| d / length)
    }
    fn volume(&self) -> f32 {
        use std::f32::consts::PI;
        match self {
            Self::Ball(r) => 4. / 3. * PI * r * r * r,
            Self::Cuboid(h) => 8. * h.x * h.y * h.z,
            Self::Capsule(c) => PI * c.radius * c.radius * (2. * c.half + 4. / 3. * c.radius),
            Self::Cylinder { half_height, radius } => PI * radius * radius * 2. * half_height,
            // (Bodies are given masses; a hull's is never worked out from its volume in this world.)
            Self::ConvexHull(p) => {
                let (lo, hi) = p.iter().fold((Vector::splat(f32::MAX), Vector::splat(f32::MIN)), |(a, b), v| (a.min(*v), b.max(*v)));
                (hi - lo).element_product() * 0.5
            }
            Self::TriMesh(_) => 0.,
            Self::Compound(parts) => parts.iter().map(|(_, s)| s.volume()).sum(),
        }
    }
    fn cylinder_points(half_height: f32, radius: f32) -> Vec<Vector> {
        let mut points = Vec::new();
        for i in 0..CYLINDER_SIDES {
            let a = i as f32 / CYLINDER_SIDES as f32 * std::f32::consts::TAU;
            for y in [-half_height, half_height] {
                points.push(Vector::new(radius * a.cos(), y, radius * a.sin()));
            }
        }
        points
    }
    /// The PhysX geometries of this shape, each with its pose in the shape's own frame. A capsule is turned a quarter
    /// about z: PhysX's lies along x.
    fn geometries(&self, at: Pose, out: &mut Vec<(Geometry, Pose, f32)>) {
        let volume = self.volume();
        match self {
            Self::Ball(r) => out.push((Geometry::Sphere(unsafe { PxSphereGeometry_new_1(*r) }), at, volume)),
            Self::Cuboid(h) => out.push((Geometry::Box(unsafe { PxBoxGeometry_new_1(h.x, h.y, h.z) }), at, volume)),
            Self::Capsule(c) => {
                let quarter = Rotation::from_rotation_z(std::f32::consts::FRAC_PI_2);
                out.push((Geometry::Capsule(unsafe { PxCapsuleGeometry_new_1(c.radius, c.half) }), at * Pose::from_parts(Vector::ZERO, quarter), volume))
            }
            Self::Cylinder { half_height, radius } => {
                let mesh = cook_hull(&Self::cylinder_points(*half_height, *radius));
                out.push((Geometry::convex(mesh), at, volume))
            }
            Self::ConvexHull(points) => out.push((Geometry::convex(cook_hull(points)), at, volume)),
            Self::TriMesh(t) => {
                let mesh = cook_mesh(&t.vertices, &t.indices);
                let mut g = unsafe { PxTriangleMeshGeometry_new() };
                g.triangleMesh = mesh;
                g.scale = unsafe { PxMeshScale_new() };
                out.push((Geometry::Mesh(g), at, 0.))
            }
            Self::Compound(parts) => {
                for (p, s) in parts {
                    s.geometries(at * *p, out);
                }
            }
        }
    }
}
enum Geometry {
    Sphere(PxSphereGeometry),
    Box(PxBoxGeometry),
    Capsule(PxCapsuleGeometry),
    Convex(PxConvexMeshGeometry),
    Mesh(PxTriangleMeshGeometry),
}
impl Geometry {
    fn convex(mesh: *mut PxConvexMesh) -> Self {
        let mut g = unsafe { PxConvexMeshGeometry_new() };
        g.convexMesh = mesh;
        g.scale = unsafe { PxMeshScale_new() };
        Self::Convex(g)
    }
    fn ptr(&self) -> *const PxGeometry {
        match self {
            Self::Sphere(g) => g as *const _ as *const PxGeometry,
            Self::Box(g) => g as *const _ as *const PxGeometry,
            Self::Capsule(g) => g as *const _ as *const PxGeometry,
            Self::Convex(g) => g as *const _ as *const PxGeometry,
            Self::Mesh(g) => g as *const _ as *const PxGeometry,
        }
    }
}

// ---------------------------------------------------------------- handles
macro_rules! handle {
    ($name:ident) => {
        #[derive(Clone, Copy, Debug, PartialEq, Eq, Hash, PartialOrd, Ord)]
        pub struct $name {
            index: u32,
            generation: u32,
        }
        impl $name {
            pub fn invalid() -> Self {
                Self { index: u32::MAX, generation: u32::MAX }
            }
            fn user(self) -> *mut c_void {
                ((self.index as u64) | ((self.generation as u64) << 32)) as usize as *mut c_void
            }
            #[allow(dead_code)]
            fn from_user(p: *mut c_void) -> Self {
                let v = p as usize as u64;
                Self { index: v as u32, generation: (v >> 32) as u32 }
            }
        }
    };
}
handle!(RigidBodyHandle);
handle!(ColliderHandle);
struct Arena<T> {
    slots: Vec<(u32, Option<T>)>,
    free: Vec<u32>,
}
impl<T> Default for Arena<T> {
    fn default() -> Self {
        Self { slots: Vec::new(), free: Vec::new() }
    }
}
impl<T> Arena<T> {
    fn insert(&mut self, value: T) -> (u32, u32) {
        if let Some(i) = self.free.pop() {
            let slot = &mut self.slots[i as usize];
            slot.0 = slot.0.wrapping_add(1);
            slot.1 = Some(value);
            (i, slot.0)
        } else {
            self.slots.push((0, Some(value)));
            (self.slots.len() as u32 - 1, 0)
        }
    }
    fn get(&self, index: u32, generation: u32) -> Option<&T> {
        self.slots.get(index as usize).filter(|s| s.0 == generation).and_then(|s| s.1.as_ref())
    }
    fn get_mut(&mut self, index: u32, generation: u32) -> Option<&mut T> {
        self.slots.get_mut(index as usize).filter(|s| s.0 == generation).and_then(|s| s.1.as_mut())
    }
    fn remove(&mut self, index: u32, generation: u32) -> Option<T> {
        let slot = self.slots.get_mut(index as usize).filter(|s| s.0 == generation)?;
        let value = slot.1.take()?;
        self.free.push(index);
        Some(value)
    }
    fn iter(&self) -> impl Iterator<Item = (u32, u32, &T)> {
        self.slots.iter().enumerate().filter_map(|(i, s)| s.1.as_ref().map(|v| (i as u32, s.0, v)))
    }
}

// ---------------------------------------------------------------- collision groups (Unity's layers)
/// A collider is in some groups and meets the colliders in others; two touch only when each is in a group the other
/// meets (Unity's layer collision matrix, Rapier's InteractionGroups). Everything meets everything unless told.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub struct Group(u32);
impl Group {
    pub const ALL: Group = Group(u32::MAX);
    pub const NONE: Group = Group(0);
    pub const GROUP_1: Group = Group(1);
    pub const GROUP_2: Group = Group(2);
    pub const GROUP_3: Group = Group(4);
    pub const GROUP_4: Group = Group(8);
    pub const GROUP_5: Group = Group(16);
    pub fn from_bits_truncate(bits: u32) -> Self {
        Group(bits)
    }
    pub fn bits(self) -> u32 {
        self.0
    }
}
impl std::ops::BitOr for Group {
    type Output = Group;
    fn bitor(self, o: Group) -> Group {
        Group(self.0 | o.0)
    }
}
impl std::ops::Not for Group {
    type Output = Group;
    fn not(self) -> Group {
        Group(!self.0)
    }
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub struct InteractionGroups {
    pub memberships: Group,
    pub filter: Group,
}
impl InteractionGroups {
    pub const fn new(memberships: Group, filter: Group) -> Self {
        Self { memberships, filter }
    }
    pub const fn all() -> Self {
        Self { memberships: Group::ALL, filter: Group::ALL }
    }
    fn data(self) -> PxFilterData {
        PxFilterData { word0: self.memberships.0, word1: self.filter.0, word2: 0, word3: 0 }
    }
}
impl Default for InteractionGroups {
    fn default() -> Self {
        Self::all()
    }
}
/// Unity's pairs: two colliders whose layers meet are solved, and found by sweeping too when either body asks for it.
/// (PhysX's default shader is not asked first: it takes `word0` for a group index into a table of 32.)
unsafe extern "C" fn pair_filter(info: *mut FilterShaderCallbackInfo) -> u16 {
    unsafe {
        let info = &mut *info;
        let (a, b) = (info.filterData0, info.filterData1);
        if a.word0 & b.word1 == 0 || b.word0 & a.word1 == 0 {
            return PxFilterFlag::eSUPPRESS as u16;
        }
        (*info.pairFlags).mBits = (PxPairFlag::eSOLVE_CONTACT | PxPairFlag::eDETECT_DISCRETE_CONTACT | PxPairFlag::eDETECT_CCD_CONTACT) as u16;
    }
    0
}

// ---------------------------------------------------------------- bodies
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum RigidBodyType {
    Dynamic,
    /// Never moved by the solver; set where it is (a cup kept in stock, a snowman's packed ball). A kinematic actor
    /// in PhysX, which a teleport moves without a sweep.
    Fixed,
    KinematicPositionBased,
    KinematicVelocityBased,
}
impl RigidBodyType {
    pub fn is_dynamic(self) -> bool {
        self == Self::Dynamic
    }
    pub fn is_fixed(self) -> bool {
        self == Self::Fixed
    }
    pub fn is_kinematic(self) -> bool {
        matches!(self, Self::KinematicPositionBased | Self::KinematicVelocityBased)
    }
}
/// A Rapier dominance as a PhysX dominance group. PhysX's default table lets an actor of a lower group push one of a
/// higher group and not the other way round, the reverse of Rapier's; 0 (every body's) is the middle group.
fn dominance(d: i8) -> u8 {
    (15 - d as i32).clamp(0, 31) as u8
}
#[derive(Clone, Debug)]
pub struct RigidBodyBuilder {
    kind: RigidBodyType,
    pose: Pose,
    linvel: Vector,
    angvel: Vector,
    linear_damping: f32,
    angular_damping: f32,
    locked: bool,
    ccd: bool,
    gravity_scale: f32,
    dominance: i8,
    can_sleep: bool,
}
impl RigidBodyBuilder {
    pub fn new(kind: RigidBodyType) -> Self {
        Self { kind, pose: Pose::IDENTITY, linvel: Vector::ZERO, angvel: Vector::ZERO, linear_damping: 0., angular_damping: 0., locked: false, ccd: false, gravity_scale: 1., dominance: 0, can_sleep: true }
    }
    pub fn dynamic() -> Self {
        Self::new(RigidBodyType::Dynamic)
    }
    pub fn fixed() -> Self {
        Self::new(RigidBodyType::Fixed)
    }
    pub fn kinematic_position_based() -> Self {
        Self::new(RigidBodyType::KinematicPositionBased)
    }
    pub fn kinematic_velocity_based() -> Self {
        Self::new(RigidBodyType::KinematicVelocityBased)
    }
    pub fn translation(mut self, v: Vector) -> Self {
        self.pose.translation = v;
        self
    }
    /// A turn given as its axis scaled by its angle.
    pub fn rotation(mut self, axis_angle: Vector) -> Self {
        self.pose.rotation = Rotation::from_scaled_axis(axis_angle);
        self
    }
    pub fn pose(mut self, p: Pose) -> Self {
        self.pose = p;
        self
    }
    pub fn position(self, p: Pose) -> Self {
        self.pose(p)
    }
    pub fn linvel(mut self, v: Vector) -> Self {
        self.linvel = v;
        self
    }
    pub fn angvel(mut self, v: Vector) -> Self {
        self.angvel = v;
        self
    }
    pub fn linear_damping(mut self, d: f32) -> Self {
        self.linear_damping = d;
        self
    }
    pub fn angular_damping(mut self, d: f32) -> Self {
        self.angular_damping = d;
        self
    }
    pub fn lock_rotations(mut self) -> Self {
        self.locked = true;
        self
    }
    pub fn ccd_enabled(mut self, on: bool) -> Self {
        self.ccd = on;
        self
    }
    pub fn gravity_scale(mut self, s: f32) -> Self {
        self.gravity_scale = s;
        self
    }
    pub fn dominance_group(mut self, d: i8) -> Self {
        self.dominance = d;
        self
    }
    pub fn can_sleep(mut self, b: bool) -> Self {
        self.can_sleep = b;
        self
    }
    pub fn build(self) -> RigidBody {
        RigidBody { desc: self, actor: null_mut(), pose: Pose::IDENTITY, colliders: Vec::new(), inertia: Vector::ONE, mass_dirty: false }
    }
}
impl From<RigidBodyBuilder> for RigidBody {
    fn from(b: RigidBodyBuilder) -> Self {
        b.build()
    }
}
/// A body: a PxRigidDynamic (a fixed one is kinematic), its pose as of the last step or teleport, and what Rapier keeps
/// on a body that PhysX does not (gravity scale, locked rotations as an infinite inertia, dominance).
pub struct RigidBody {
    desc: RigidBodyBuilder,
    actor: *mut PxRigidDynamic,
    pose: Pose,
    colliders: Vec<ColliderHandle>,
    /// The inertia the shapes give it, kept while rotations are locked.
    inertia: Vector,
    mass_dirty: bool,
}
impl RigidBody {
    fn rb(&self) -> *mut PxRigidBody {
        self.actor as *mut PxRigidBody
    }
    fn live(&self) -> bool {
        !self.actor.is_null()
    }
    fn moving(&self) -> bool {
        self.live() && self.desc.kind == RigidBodyType::Dynamic
    }
    pub fn body_type(&self) -> RigidBodyType {
        self.desc.kind
    }
    pub fn is_dynamic(&self) -> bool {
        self.desc.kind.is_dynamic()
    }
    pub fn is_fixed(&self) -> bool {
        self.desc.kind.is_fixed()
    }
    pub fn is_kinematic(&self) -> bool {
        self.desc.kind.is_kinematic()
    }
    pub fn set_body_type(&mut self, kind: RigidBodyType, wake_up: bool) {
        if kind == self.desc.kind {
            return;
        }
        let was = self.desc.kind;
        self.desc.kind = kind;
        if !self.live() {
            return;
        }
        unsafe {
            let rb = self.rb();
            if kind == RigidBodyType::Dynamic {
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eKINEMATIC, false);
                if self.desc.ccd {
                    PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eENABLE_CCD, true);
                }
                PxRigidBody_setLinearVelocity_mut(rb, &v3(Vector::ZERO), false);
                PxRigidBody_setAngularVelocity_mut(rb, &v3(Vector::ZERO), false);
                if wake_up {
                    PxRigidDynamic_wakeUp_mut(self.actor);
                }
            } else if was == RigidBodyType::Dynamic {
                // (PhysX sweeps no kinematic body.)
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eENABLE_CCD, false);
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eKINEMATIC, true);
            }
        }
    }
    pub fn translation(&self) -> Vector {
        self.pose.translation
    }
    pub fn rotation(&self) -> &Rotation {
        &self.pose.rotation
    }
    pub fn position(&self) -> &Pose {
        &self.pose
    }
    pub fn set_position(&mut self, p: Pose, wake_up: bool) {
        if !sane(pose_ok(&p), "pose") {
            return;
        }
        let p = Pose::from_parts(p.translation, p.rotation.normalize());
        self.pose = p;
        self.desc.pose = p;
        if self.live() {
            unsafe { PxRigidActor_setGlobalPose_mut(self.actor as *mut PxRigidActor, &tf(&p), wake_up && self.moving()) }
        }
    }
    pub fn set_translation(&mut self, v: Vector, wake_up: bool) {
        self.set_position(Pose::from_parts(v, self.pose.rotation), wake_up);
    }
    pub fn set_rotation(&mut self, q: Rotation, wake_up: bool) {
        self.set_position(Pose::from_parts(self.pose.translation, q), wake_up);
    }
    pub fn set_next_kinematic_position(&mut self, p: Pose) {
        if !sane(pose_ok(&p), "kinematic target") || !self.live() {
            return;
        }
        if self.is_kinematic() {
            unsafe { PxRigidDynamic_setKinematicTarget_mut(self.actor, &tf(&Pose::from_parts(p.translation, p.rotation.normalize()))) }
        }
    }
    pub fn set_next_kinematic_translation(&mut self, v: Vector) {
        self.set_next_kinematic_position(Pose::from_parts(v, self.pose.rotation));
    }
    pub fn linvel(&self) -> Vector {
        if !self.live() || self.is_fixed() {
            return if self.live() { Vector::ZERO } else { self.desc.linvel };
        }
        unsafe { vec(PxRigidBody_getLinearVelocity(self.rb())) }
    }
    pub fn angvel(&self) -> Vector {
        if !self.live() || self.is_fixed() {
            return if self.live() { Vector::ZERO } else { self.desc.angvel };
        }
        unsafe { vec(PxRigidBody_getAngularVelocity(self.rb())) }
    }
    /// (A kinematic or fixed body has the velocity its moves give it, not one of its own.)
    pub fn set_linvel(&mut self, v: Vector, wake_up: bool) {
        if !sane(v.is_finite(), "velocity") {
            return;
        }
        if !self.live() {
            self.desc.linvel = v;
        } else if self.moving() {
            unsafe { PxRigidBody_setLinearVelocity_mut(self.rb(), &v3(v), wake_up) }
        }
    }
    pub fn set_angvel(&mut self, w: Vector, wake_up: bool) {
        if !sane(w.is_finite(), "angular velocity") {
            return;
        }
        if !self.live() {
            self.desc.angvel = w;
        } else if self.moving() {
            unsafe { PxRigidBody_setAngularVelocity_mut(self.rb(), &v3(w), wake_up) }
        }
    }
    /// An impulse, as Unity's ForceMode.Impulse: PhysX adds it in the coming step (it is not in `linvel` until then).
    pub fn apply_impulse(&mut self, impulse: Vector, wake_up: bool) {
        if sane(impulse.is_finite(), "impulse") && self.moving() {
            unsafe { PxRigidBody_addForce_mut(self.rb(), &v3(impulse), PxForceMode::eIMPULSE, wake_up) }
        }
    }
    pub fn apply_impulse_at_point(&mut self, impulse: Vector, point: Vector, wake_up: bool) {
        if sane(impulse.is_finite() && point.is_finite(), "impulse") && self.moving() {
            unsafe { PxRigidBodyExt_addForceAtPos_mut(self.rb(), &v3(impulse), &v3(point), PxForceMode::eIMPULSE, wake_up) }
        }
    }
    pub fn apply_torque_impulse(&mut self, torque: Vector, wake_up: bool) {
        if sane(torque.is_finite(), "torque") && self.moving() {
            unsafe { PxRigidBody_addTorque_mut(self.rb(), &v3(torque), PxForceMode::eIMPULSE, wake_up) }
        }
    }
    /// Unity's AddTorque(t, ForceMode.Acceleration): an angular acceleration for the coming step, whatever the inertia.
    pub fn apply_angular_acceleration(&mut self, acceleration: Vector, wake_up: bool) {
        if sane(acceleration.is_finite(), "angular acceleration") && self.moving() {
            unsafe { PxRigidBody_addTorque_mut(self.rb(), &v3(acceleration), PxForceMode::eACCELERATION, wake_up) }
        }
    }
    pub fn mass(&self) -> f32 {
        if !self.live() {
            return 0.;
        }
        unsafe { PxRigidBody_getMass(self.rb()) }
    }
    /// The inertia about the body's own axes (its inertia tensor rotation is the shapes', identity for one box),
    /// as Unity's Rigidbody.inertiaTensor: what the shapes give it, kept while its rotations are locked.
    pub fn principal_inertia(&self) -> Vector {
        self.inertia
    }
    /// How the axes of that inertia are turned in the body (Unity's Rigidbody.inertiaTensorRotation).
    pub fn inertia_rotation(&self) -> Rotation {
        if !self.live() {
            return Rotation::IDENTITY;
        }
        let q = unsafe { PxRigidBody_getCMassLocalPose(self.rb()) }.q;
        Rotation::from_xyzw(q.x, q.y, q.z, q.w)
    }
    pub fn center_of_mass(&self) -> Vector {
        if !self.live() {
            return self.pose.translation;
        }
        let local = unsafe { PxRigidBody_getCMassLocalPose(self.rb()) };
        self.pose.transform_point(vec(local.p))
    }
    pub fn velocity_at_point(&self, point: Vector) -> Vector {
        if !self.live() || self.is_fixed() {
            return Vector::ZERO;
        }
        unsafe { vec(PxRigidBodyExt_getVelocityAtPos_mut(self.rb(), &v3(point))) }
    }
    pub fn is_sleeping(&self) -> bool {
        self.live() && unsafe { PxRigidDynamic_isSleeping(self.actor) }
    }
    pub fn wake_up(&mut self, _strong: bool) {
        if self.moving() {
            unsafe { PxRigidDynamic_wakeUp_mut(self.actor) }
        }
    }
    /// Unity's FreezeRotation: an infinite inertia, not PhysX's lock flags. With the flags the friction at a walker's
    /// foot (0.85 m under its centre) is spent partly on a turn the solver then takes back, and a walker let go on its
    /// Idle material eases to a stop over five steps where the game's stops in one.
    pub fn lock_rotations(&mut self, locked: bool, wake_up: bool) {
        self.desc.locked = locked;
        if self.live() {
            unsafe {
                let tensor = if locked { Vector::ZERO } else { self.inertia };
                PxRigidBody_setMassSpaceInertiaTensor_mut(self.rb(), &v3(tensor));
                if locked && self.moving() {
                    PxRigidBody_setAngularVelocity_mut(self.rb(), &v3(Vector::ZERO), wake_up);
                }
            }
        }
    }
    pub fn is_rotation_locked(&self) -> bool {
        self.desc.locked
    }
    /// PhysX has no gravity scale: a body whose scale is not one has its gravity switched off and is given its own
    /// (scaled) as an acceleration every step.
    pub fn set_gravity_scale(&mut self, scale: f32, _wake_up: bool) {
        if sane(scale.is_finite(), "gravity scale") {
            self.desc.gravity_scale = scale;
            if self.live() {
                unsafe { PxActor_setActorFlag_mut(self.actor as *mut PxActor, PxActorFlag::eDISABLE_GRAVITY, scale != 1.) }
            }
        }
    }
    pub fn gravity_scale(&self) -> f32 {
        self.desc.gravity_scale
    }
    pub fn linear_damping(&self) -> f32 {
        self.desc.linear_damping
    }
    pub fn angular_damping(&self) -> f32 {
        self.desc.angular_damping
    }
    pub fn set_linear_damping(&mut self, d: f32) {
        if sane(d.is_finite() && d >= 0., "damping") && d != self.desc.linear_damping {
            self.desc.linear_damping = d;
            if self.live() {
                unsafe { PxRigidBody_setLinearDamping_mut(self.rb(), d) }
            }
        }
    }
    pub fn set_angular_damping(&mut self, d: f32) {
        if sane(d.is_finite() && d >= 0., "damping") && d != self.desc.angular_damping {
            self.desc.angular_damping = d;
            if self.live() {
                unsafe { PxRigidBody_setAngularDamping_mut(self.rb(), d) }
            }
        }
    }
    /// Swept (continuous collision) or not. Unity's ContinuousDynamic; the stock game sweeps a valuable only while it
    /// goes faster than 5 m/s.
    pub fn enable_ccd(&mut self, on: bool) {
        if on == self.desc.ccd {
            return;
        }
        self.desc.ccd = on;
        if self.moving() {
            unsafe { PxRigidBody_setRigidBodyFlag_mut(self.rb(), PxRigidBodyFlag::eENABLE_CCD, on) }
        }
    }
    pub fn is_ccd_enabled(&self) -> bool {
        self.desc.ccd
    }
    /// Rapier's dominance: a body of a higher group is not pushed by one of a lower group through a contact (a prop
    /// nobody may shove is a wall to a walking player, not a thing of its own mass). PhysX's dominance groups, the other
    /// way round (see `dominance`).
    pub fn set_dominance_group(&mut self, d: i8) {
        self.desc.dominance = d;
        if self.live() {
            unsafe { PxActor_setDominanceGroup_mut(self.actor as *mut PxActor, dominance(d)) }
        }
    }
    pub fn dominance_group(&self) -> i8 {
        self.desc.dominance
    }
    pub fn colliders(&self) -> &[ColliderHandle] {
        &self.colliders
    }
}

// ---------------------------------------------------------------- colliders
#[derive(Clone, Debug)]
pub struct ColliderBuilder {
    shape: SharedShape,
    pose: Pose,
    friction: [f32; 2],
    restitution: f32,
    combine: [CoefficientCombineRule; 2],
    mass: Option<f32>,
    density: f32,
    enabled: bool,
    groups: InteractionGroups,
}
impl ColliderBuilder {
    /// Rapier's defaults: friction 0.5, no bounce, averaged; a density of one.
    pub fn new(shape: SharedShape) -> Self {
        Self { shape, pose: Pose::IDENTITY, friction: [0.5; 2], restitution: 0., combine: [CoefficientCombineRule::Average; 2], mass: None, density: 1., enabled: true, groups: InteractionGroups::all() }
    }
    pub fn cuboid(hx: f32, hy: f32, hz: f32) -> Self {
        Self::new(SharedShape::cuboid(hx, hy, hz))
    }
    pub fn ball(r: f32) -> Self {
        Self::new(SharedShape::ball(r))
    }
    pub fn capsule_y(half_height: f32, radius: f32) -> Self {
        Self::new(SharedShape::capsule_y(half_height, radius))
    }
    pub fn cylinder(half_height: f32, radius: f32) -> Self {
        Self::new(SharedShape::cylinder(half_height, radius))
    }
    pub fn convex_hull(points: &[Vector]) -> Option<Self> {
        SharedShape::convex_hull(points).map(Self::new)
    }
    pub fn trimesh(vertices: Vec<Vector>, indices: Vec<[u32; 3]>) -> Result<Self, TriMeshBuilderError> {
        SharedShape::trimesh(vertices, indices).map(Self::new)
    }
    pub fn compound(parts: Vec<(Pose, SharedShape)>) -> Self {
        Self::new(SharedShape::compound(parts))
    }
    pub fn translation(mut self, v: Vector) -> Self {
        self.pose.translation = v;
        self
    }
    pub fn rotation(mut self, axis_angle: Vector) -> Self {
        self.pose.rotation = Rotation::from_scaled_axis(axis_angle);
        self
    }
    pub fn position(mut self, p: Pose) -> Self {
        self.pose = p;
        self
    }
    /// The same friction at rest and sliding (the world's own materials have one number).
    pub fn friction(mut self, f: f32) -> Self {
        self.friction = [f, f];
        self
    }
    /// Unity's split: static and dynamic friction (the stock materials, for the parity checks).
    pub fn frictions(mut self, r#static: f32, dynamic: f32) -> Self {
        self.friction = [r#static, dynamic];
        self
    }
    pub fn restitution(mut self, r: f32) -> Self {
        self.restitution = r;
        self
    }
    pub fn friction_combine_rule(mut self, rule: CoefficientCombineRule) -> Self {
        self.combine[0] = rule;
        self
    }
    pub fn restitution_combine_rule(mut self, rule: CoefficientCombineRule) -> Self {
        self.combine[1] = rule;
        self
    }
    pub fn mass(mut self, m: f32) -> Self {
        self.mass = Some(m);
        self
    }
    pub fn density(mut self, d: f32) -> Self {
        self.density = d;
        self.mass = None;
        self
    }
    pub fn enabled(mut self, on: bool) -> Self {
        self.enabled = on;
        self
    }
    pub fn collision_groups(mut self, g: InteractionGroups) -> Self {
        self.groups = g;
        self
    }
    pub fn build(self) -> Collider {
        Collider { desc: self, shapes: Vec::new(), actor: null_mut(), owns_actor: false, parent: None, handle: ColliderHandle::invalid(), world: Pose::IDENTITY, mass_dirty: false }
    }
}
impl From<ColliderBuilder> for Collider {
    fn from(b: ColliderBuilder) -> Self {
        b.build()
    }
}
/// A collider: one PxShape (a compound has several) on its body's actor, or on a static actor of its own.
pub struct Collider {
    desc: ColliderBuilder,
    shapes: Vec<(*mut PxShape, f32)>,
    actor: *mut PxRigidActor,
    owns_actor: bool,
    parent: Option<RigidBodyHandle>,
    handle: ColliderHandle,
    /// Where a collider without a body is.
    world: Pose,
    mass_dirty: bool,
}
impl Collider {
    fn key(&self) -> MaterialKey {
        MaterialKey { friction: self.desc.friction, restitution: self.desc.restitution, combine: self.desc.combine }
    }
    fn refresh_material(&mut self) {
        let mut m = material(self.key());
        for (s, _) in &self.shapes {
            unsafe {
                let mut current: *mut PxMaterial = null_mut();
                PxShape_getMaterials(*s, &mut current, 1, 0);
                if current != m {
                    PxShape_setMaterials_mut(*s, &mut m as *mut *mut PxMaterial as *const *mut PxMaterial, 1);
                }
            }
        }
    }
    fn refresh_flags(&mut self) {
        let bits = if self.desc.enabled { (PxShapeFlag::eSIMULATION_SHAPE | PxShapeFlag::eSCENE_QUERY_SHAPE) as u8 } else { 0 };
        for (s, _) in &self.shapes {
            unsafe { PxShape_setFlags_mut(*s, PxShapeFlags { mBits: bits }) }
        }
    }
    pub fn friction(&self) -> f32 {
        self.desc.friction[1]
    }
    pub fn static_friction(&self) -> f32 {
        self.desc.friction[0]
    }
    pub fn set_friction(&mut self, f: f32) {
        if sane(f.is_finite() && f >= 0., "friction") && self.desc.friction != [f, f] {
            self.desc.friction = [f, f];
            self.refresh_material();
        }
    }
    pub fn set_frictions(&mut self, r#static: f32, dynamic: f32) {
        if sane(r#static.is_finite() && dynamic.is_finite(), "friction") && self.desc.friction != [r#static, dynamic] {
            self.desc.friction = [r#static, dynamic];
            self.refresh_material();
        }
    }
    pub fn restitution(&self) -> f32 {
        self.desc.restitution
    }
    pub fn set_restitution(&mut self, r: f32) {
        if sane(r.is_finite(), "restitution") && self.desc.restitution != r {
            self.desc.restitution = r;
            self.refresh_material();
        }
    }
    pub fn friction_combine_rule(&self) -> CoefficientCombineRule {
        self.desc.combine[0]
    }
    pub fn set_friction_combine_rule(&mut self, rule: CoefficientCombineRule) {
        if self.desc.combine[0] != rule {
            self.desc.combine[0] = rule;
            self.refresh_material();
        }
    }
    pub fn set_restitution_combine_rule(&mut self, rule: CoefficientCombineRule) {
        if self.desc.combine[1] != rule {
            self.desc.combine[1] = rule;
            self.refresh_material();
        }
    }
    /// Taken up by the body at the next step, as in Rapier.
    pub fn set_mass(&mut self, m: f32) {
        if sane(m.is_finite() && m > 0., "mass") {
            self.desc.mass = Some(m);
            self.reshare();
            self.mass_dirty = true;
        }
    }
    /// The collider's mass shared out again among its shapes as they share its volume (what the body is given at
    /// the next step comes from these shares).
    fn reshare(&mut self) {
        let (mass, total, n) = (self.mass(), self.shapes.iter().map(|s| s.1).sum::<f32>(), self.shapes.len() as f32);
        for s in &mut self.shapes {
            s.1 = if total > 0. { mass * s.1 / total } else { mass / n };
        }
    }
    pub fn mass(&self) -> f32 {
        self.desc.mass.unwrap_or_else(|| self.desc.density * self.desc.shape.volume())
    }
    pub fn is_enabled(&self) -> bool {
        self.desc.enabled
    }
    pub fn set_enabled(&mut self, on: bool) {
        if self.desc.enabled != on {
            self.desc.enabled = on;
            self.refresh_flags();
        }
    }
    pub fn collision_groups(&self) -> InteractionGroups {
        self.desc.groups
    }
    /// (PhysX keeps a pair it filtered out until told the filter changed: the world's step resets the body's pairs.)
    pub fn set_collision_groups(&mut self, g: InteractionGroups) {
        if self.desc.groups != g {
            self.desc.groups = g;
            for (s, _) in &self.shapes {
                unsafe {
                    PxShape_setSimulationFilterData_mut(*s, &g.data());
                    PxShape_setQueryFilterData_mut(*s, &g.data());
                }
            }
            self.mass_dirty = true;
        }
    }
    pub fn shape(&self) -> &SharedShape {
        &self.desc.shape
    }
    /// A new shape is a new PxShape on the same actor (PhysX changes a shape's geometry only within its kind).
    pub fn set_shape(&mut self, shape: SharedShape) {
        self.desc.shape = shape;
        if !self.actor.is_null() {
            let actor = self.actor;
            self.detach();
            self.attach(actor);
            self.mass_dirty = true;
        }
    }
    pub fn parent(&self) -> Option<RigidBodyHandle> {
        self.parent
    }
    /// Where a collider without a body is; for one on a body, where it is on that body.
    pub fn position(&self) -> &Pose {
        if self.parent.is_some() { &self.desc.pose } else { &self.world }
    }
    pub fn position_wrt_parent(&self) -> Option<&Pose> {
        self.parent.map(|_| &self.desc.pose)
    }
    fn attach(&mut self, actor: *mut PxRigidActor) {
        let s = sdk();
        let m = material(self.key());
        let flags = PxShapeFlags { mBits: if self.desc.enabled { (PxShapeFlag::eSIMULATION_SHAPE | PxShapeFlag::eSCENE_QUERY_SHAPE) as u8 } else { 0 } };
        let local = if self.owns_actor { Pose::IDENTITY } else { self.desc.pose };
        let mut parts = Vec::new();
        self.desc.shape.geometries(local, &mut parts);
        let volume: f32 = parts.iter().map(|p| p.2).sum();
        let mass = self.mass();
        let data = self.desc.groups.data();
        for (g, at, v) in parts {
            unsafe {
                let shape = PxPhysics_createShape_mut(s.physics.0, g.ptr(), m, true, flags);
                assert!(!shape.is_null(), "PhysX shape");
                PxShape_setLocalPose_mut(shape, &tf(&at));
                PxShape_setContactOffset_mut(shape, UNITY.contact_offset);
                PxShape_setRestOffset_mut(shape, 0.);
                PxShape_setSimulationFilterData_mut(shape, &data);
                PxShape_setQueryFilterData_mut(shape, &data);
                (*shape).userData = self.handle.user();
                PxRigidActor_attachShape_mut(actor, shape);
                // The actor holds it now.
                PxShape_release_mut(shape);
                let share = if volume > 0. { mass * v / volume } else { mass };
                self.shapes.push((shape, share));
            }
        }
        self.actor = actor;
    }
    fn detach(&mut self) {
        for (s, _) in self.shapes.drain(..) {
            unsafe { PxRigidActor_detachShape_mut(self.actor, s, true) }
        }
        self.actor = null_mut();
    }
}

// ---------------------------------------------------------------- sets
pub struct RigidBodySet {
    scene: *mut PxScene,
    arena: Arena<RigidBody>,
}
impl RigidBodySet {
    pub fn insert(&mut self, body: impl Into<RigidBody>) -> RigidBodyHandle {
        let mut b = body.into();
        let d = &b.desc;
        let p = if pose_ok(&d.pose) { d.pose } else { Pose::IDENTITY };
        unsafe {
            let actor = PxPhysics_createRigidDynamic_mut(sdk().physics.0, &tf(&p));
            assert!(!actor.is_null(), "PhysX body");
            let rb = actor as *mut PxRigidBody;
            // As Unity makes every Rigidbody: the scene's iterations, sleep threshold, angular cap and depenetration.
            PxRigidBody_setMaxAngularVelocity_mut(rb, UNITY.max_angular_speed);
            PxRigidBody_setMaxDepenetrationVelocity_mut(rb, UNITY.max_depenetration);
            PxRigidDynamic_setSolverIterationCounts_mut(actor, UNITY.position_iterations, UNITY.velocity_iterations);
            PxRigidDynamic_setSleepThreshold_mut(actor, UNITY.sleep_threshold);
            PxRigidBody_setLinearDamping_mut(rb, d.linear_damping);
            PxRigidBody_setAngularDamping_mut(rb, d.angular_damping);
            if d.kind != RigidBodyType::Dynamic {
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eKINEMATIC, true);
            } else if d.ccd {
                PxRigidBody_setRigidBodyFlag_mut(rb, PxRigidBodyFlag::eENABLE_CCD, true);
            }
            if d.gravity_scale != 1. {
                PxActor_setActorFlag_mut(actor as *mut PxActor, PxActorFlag::eDISABLE_GRAVITY, true);
            }
            PxActor_setDominanceGroup_mut(actor as *mut PxActor, dominance(d.dominance));
            PxScene_addActor_mut(self.scene, actor as *mut PxActor, std::ptr::null());
            b.actor = actor;
            b.pose = p;
            if d.kind == RigidBodyType::Dynamic {
                if d.linvel != Vector::ZERO {
                    PxRigidBody_setLinearVelocity_mut(rb, &v3(d.linvel), true);
                }
                if d.angvel != Vector::ZERO {
                    PxRigidBody_setAngularVelocity_mut(rb, &v3(d.angvel), true);
                }
            }
        }
        let (index, generation) = self.arena.insert(b);
        let h = RigidBodyHandle { index, generation };
        unsafe { (*(self.arena.get(index, generation).unwrap().actor as *mut PxActor)).userData = h.user() };
        h
    }
    pub fn get(&self, h: RigidBodyHandle) -> Option<&RigidBody> {
        self.arena.get(h.index, h.generation)
    }
    pub fn get_mut(&mut self, h: RigidBodyHandle) -> Option<&mut RigidBody> {
        self.arena.get_mut(h.index, h.generation)
    }
    pub fn contains(&self, h: RigidBodyHandle) -> bool {
        self.get(h).is_some()
    }
    pub fn iter(&self) -> impl Iterator<Item = (RigidBodyHandle, &RigidBody)> {
        self.arena.iter().map(|(index, generation, b)| (RigidBodyHandle { index, generation }, b))
    }
    pub fn len(&self) -> usize {
        self.arena.iter().count()
    }
    pub fn is_empty(&self) -> bool {
        self.len() == 0
    }
    /// The masses and inertias of the shapes on it, as Unity gives a Rigidbody its collider's: each shape its share.
    fn refresh_mass(&mut self, h: RigidBodyHandle, colliders: &ColliderSet) {
        let Some(b) = self.arena.get_mut(h.index, h.generation) else { return };
        b.mass_dirty = false;
        let masses: Vec<f32> = b.colliders.iter().filter_map(|c| colliders.get(*c)).flat_map(|c| c.shapes.iter().map(|s| s.1)).collect();
        if masses.is_empty() || masses.iter().sum::<f32>() <= 0. {
            return;
        }
        unsafe {
            PxRigidBodyExt_setMassAndUpdateInertia_mut(b.rb(), masses.as_ptr(), masses.len() as u32, std::ptr::null(), false);
            b.inertia = vec(PxRigidBody_getMassSpaceInertiaTensor(b.rb()));
            if b.desc.locked {
                PxRigidBody_setMassSpaceInertiaTensor_mut(b.rb(), &v3(Vector::ZERO));
            }
        }
    }
}
impl Index<RigidBodyHandle> for RigidBodySet {
    type Output = RigidBody;
    fn index(&self, h: RigidBodyHandle) -> &RigidBody {
        self.get(h).expect("no such body")
    }
}
impl IndexMut<RigidBodyHandle> for RigidBodySet {
    fn index_mut(&mut self, h: RigidBodyHandle) -> &mut RigidBody {
        self.get_mut(h).expect("no such body")
    }
}
pub struct ColliderSet {
    scene: *mut PxScene,
    arena: Arena<Collider>,
}
impl ColliderSet {
    /// A collider of its own, standing where it is told (a static actor).
    pub fn insert(&mut self, collider: impl Into<Collider>) -> ColliderHandle {
        let mut c = collider.into();
        let p = if pose_ok(&c.desc.pose) { c.desc.pose } else { Pose::IDENTITY };
        let (index, generation) = self.arena.insert_placeholder();
        let h = ColliderHandle { index, generation };
        c.handle = h;
        c.owns_actor = true;
        c.parent = None;
        c.world = p;
        unsafe {
            let actor = PxPhysics_createRigidStatic_mut(sdk().physics.0, &tf(&p)) as *mut PxRigidActor;
            assert!(!actor.is_null(), "PhysX static");
            (*(actor as *mut PxActor)).userData = null_mut();
            c.attach(actor);
            PxScene_addActor_mut(self.scene, actor as *mut PxActor, std::ptr::null());
        }
        self.arena.fill(index, c);
        h
    }
    pub fn insert_with_parent(&mut self, collider: impl Into<Collider>, parent: RigidBodyHandle, bodies: &mut RigidBodySet) -> ColliderHandle {
        let mut c = collider.into();
        let (index, generation) = self.arena.insert_placeholder();
        let h = ColliderHandle { index, generation };
        c.handle = h;
        c.owns_actor = false;
        c.parent = Some(parent);
        let body = &mut bodies[parent];
        c.attach(body.actor as *mut PxRigidActor);
        body.colliders.push(h);
        self.arena.fill(index, c);
        bodies.refresh_mass(parent, self);
        h
    }
    pub fn get(&self, h: ColliderHandle) -> Option<&Collider> {
        self.arena.get(h.index, h.generation)
    }
    pub fn get_mut(&mut self, h: ColliderHandle) -> Option<&mut Collider> {
        self.arena.get_mut(h.index, h.generation)
    }
    pub fn iter(&self) -> impl Iterator<Item = (ColliderHandle, &Collider)> {
        self.arena.iter().map(|(index, generation, c)| (ColliderHandle { index, generation }, c))
    }
    pub fn len(&self) -> usize {
        self.arena.iter().count()
    }
    pub fn is_empty(&self) -> bool {
        self.len() == 0
    }
}
impl Index<ColliderHandle> for ColliderSet {
    type Output = Collider;
    fn index(&self, h: ColliderHandle) -> &Collider {
        self.get(h).expect("no such collider")
    }
}
impl IndexMut<ColliderHandle> for ColliderSet {
    fn index_mut(&mut self, h: ColliderHandle) -> &mut Collider {
        self.get_mut(h).expect("no such collider")
    }
}
impl Arena<Collider> {
    /// A slot whose handle a collider needs before it exists (its shapes carry it).
    fn insert_placeholder(&mut self) -> (u32, u32) {
        if let Some(i) = self.free.pop() {
            let slot = &mut self.slots[i as usize];
            slot.0 = slot.0.wrapping_add(1);
            (i, slot.0)
        } else {
            self.slots.push((0, None));
            (self.slots.len() as u32 - 1, 0)
        }
    }
    fn fill(&mut self, index: u32, c: Collider) {
        self.slots[index as usize].1 = Some(c);
    }
}

// ---------------------------------------------------------------- queries
#[derive(Clone, Copy, Debug, PartialEq, Eq, Default)]
pub struct QueryFilterFlags(u32);
impl QueryFilterFlags {
    pub const EXCLUDE_FIXED: Self = Self(1);
    pub const EXCLUDE_KINEMATIC: Self = Self(2);
    pub const EXCLUDE_DYNAMIC: Self = Self(4);
    pub const EXCLUDE_SENSORS: Self = Self(8);
    pub fn contains(self, o: Self) -> bool {
        self.0 & o.0 == o.0
    }
}
/// Which colliders a ray or an overlap may meet (Rapier's semantics: "fixed" is a collider without a body or on a
/// fixed one; a disabled collider is met by nothing).
#[derive(Clone, Copy, Default)]
pub struct QueryFilter<'a> {
    pub flags: QueryFilterFlags,
    pub groups: Option<InteractionGroups>,
    pub exclude_collider: Option<ColliderHandle>,
    pub exclude_rigid_body: Option<RigidBodyHandle>,
    #[allow(clippy::type_complexity)]
    pub predicate: Option<&'a dyn Fn(ColliderHandle, &Collider) -> bool>,
}
impl<'a> QueryFilter<'a> {
    pub fn new() -> Self {
        Self::default()
    }
    fn with(flags: u32) -> Self {
        Self { flags: QueryFilterFlags(flags), ..Self::default() }
    }
    pub fn exclude_fixed() -> Self {
        Self::with(1)
    }
    pub fn exclude_kinematic() -> Self {
        Self::with(2)
    }
    pub fn exclude_dynamic() -> Self {
        Self::with(4)
    }
    pub fn only_dynamic() -> Self {
        Self::with(1 | 2)
    }
    pub fn only_kinematic() -> Self {
        Self::with(4 | 1)
    }
    pub fn only_fixed() -> Self {
        Self::with(4 | 2)
    }
    /// (The world has no sensors.)
    pub fn exclude_sensors(mut self) -> Self {
        self.flags.0 |= 8;
        self
    }
    pub fn groups(mut self, g: InteractionGroups) -> Self {
        self.groups = Some(g);
        self
    }
    pub fn exclude_collider(mut self, h: ColliderHandle) -> Self {
        self.exclude_collider = Some(h);
        self
    }
    pub fn exclude_rigid_body(mut self, h: RigidBodyHandle) -> Self {
        self.exclude_rigid_body = Some(h);
        self
    }
    pub fn predicate(mut self, f: &'a impl Fn(ColliderHandle, &Collider) -> bool) -> Self {
        self.predicate = Some(f);
        self
    }
    fn test(&self, bodies: &RigidBodySet, h: ColliderHandle, c: &Collider) -> bool {
        if !c.desc.enabled || self.exclude_collider == Some(h) || (self.exclude_rigid_body.is_some() && self.exclude_rigid_body == c.parent) {
            return false;
        }
        let f = self.flags;
        let kind = c.parent.and_then(|p| bodies.get(p)).map(|b| b.body_type());
        let fixed = kind.is_none_or(|k| k.is_fixed());
        if (f.contains(QueryFilterFlags::EXCLUDE_FIXED) && fixed)
            || (f.contains(QueryFilterFlags::EXCLUDE_KINEMATIC) && kind.is_some_and(|k| k.is_kinematic()))
            || (f.contains(QueryFilterFlags::EXCLUDE_DYNAMIC) && kind.is_some_and(|k| k.is_dynamic()))
        {
            return false;
        }
        if let Some(g) = self.groups {
            let o = c.desc.groups;
            if g.memberships.0 & o.filter.0 == 0 || o.memberships.0 & g.filter.0 == 0 {
                return false;
            }
        }
        self.predicate.is_none_or(|p| p(h, c))
    }
}
#[derive(Clone, Copy, Debug)]
pub struct Ray {
    pub origin: Vector,
    pub dir: Vector,
}
impl Ray {
    pub fn new(origin: Vector, dir: Vector) -> Self {
        Self { origin, dir }
    }
    pub fn point_at(&self, t: f32) -> Vector {
        self.origin + self.dir * t
    }
}
#[derive(Clone, Copy, Debug)]
pub struct RayIntersection {
    pub time_of_impact: f32,
    pub normal: Vector,
}
struct Query<'q, 'a> {
    bodies: &'q RigidBodySet,
    colliders: &'q ColliderSet,
    filter: &'q QueryFilter<'a>,
    rays: Vec<PxRaycastHit>,
    overlaps: Vec<ColliderHandle>,
}
unsafe extern "C" fn prefilter(_: *const PxRigidActor, _: *const PxFilterData, shape: *const PxShape, _: u32, user: *const c_void) -> u32 {
    unsafe {
        let q = &*(user as *const Query);
        let h = ColliderHandle::from_user((*shape).userData);
        // A shape on nothing of this world's (none) is not met; everything met is a touch, the nearest picked here.
        match q.colliders.get(h) {
            Some(c) if q.filter.test(q.bodies, h, c) => PxQueryHitType::eTOUCH,
            _ => PxQueryHitType::eNONE,
        }
    }
}
unsafe extern "C" fn ray_touches(hits: *const PxRaycastHit, n: u32, user: *mut c_void) -> bool {
    unsafe {
        let q = &mut *(user as *mut Query);
        q.rays.extend_from_slice(std::slice::from_raw_parts(hits, n as usize));
    }
    true
}
unsafe extern "C" fn overlap_touches(hits: *const PxOverlapHit, n: u32, user: *mut c_void) -> bool {
    unsafe {
        let q = &mut *(user as *mut Query);
        for h in std::slice::from_raw_parts(hits, n as usize) {
            let c = ColliderHandle::from_user((*h.shape).userData);
            if !q.overlaps.contains(&c) {
                q.overlaps.push(c);
            }
        }
    }
    true
}
unsafe extern "C" fn finalize(_: *mut c_void) {}

// ---------------------------------------------------------------- the world
pub struct IntegrationParameters {
    pub dt: f32,
}
pub struct PhysicsWorld {
    scene: *mut PxScene,
    dispatcher: *mut PxDefaultCpuDispatcher,
    pub bodies: RigidBodySet,
    pub colliders: ColliderSet,
    pub gravity: Vector,
    applied_gravity: Vector,
    pub integration_parameters: IntegrationParameters,
    /// Bodies the step found with a pose or a speed that is not a number, put back where they last were.
    pub recovered: u64,
}
// A scene is used by one thread at a time (the room's); the SDK objects it shares are created under PhysX's own locks.
unsafe impl Send for PhysicsWorld {}
impl Default for PhysicsWorld {
    fn default() -> Self {
        Self::new()
    }
}
impl PhysicsWorld {
    pub fn new() -> Self {
        let s = sdk();
        unsafe {
            let mut desc = PxSceneDesc_new(PxPhysics_getTolerancesScale(s.physics.0));
            let gravity = Vector::new(0., -9.81, 0.);
            desc.gravity = v3(gravity);
            // No worker threads: the room's own thread steps it, every step the same.
            let dispatcher = phys_PxDefaultCpuDispatcherCreate(0, null_mut());
            desc.cpuDispatcher = dispatcher as *mut PxCpuDispatcher;
            enable_custom_filter_shader(&mut desc, pair_filter, 0);
            desc.frictionType = PxFrictionType::ePATCH;
            desc.solverType = PxSolverType::ePGS;
            desc.bounceThresholdVelocity = UNITY.bounce_threshold;
            desc.broadPhaseType = PxBroadPhaseType::eSAP;
            // Scene queries over moving actors scan them all (a few hundred bounds): PhysX 4.1's incremental dynamic
            // AABB tree loses an actor moved while a rebuild is under way, depending on how many there are (2.25: with
            // 24 more props, a popper just set on the counter could not be grabbed for half a second).
            desc.dynamicStructure = PxPruningStructureType::eNONE;
            desc.flags = PxSceneFlags { mBits: PxSceneFlag::eENABLE_PCM | PxSceneFlag::eENABLE_CCD | PxSceneFlag::eENABLE_ACTIVE_ACTORS };
            let scene = PxPhysics_createScene_mut(s.physics.0, &desc);
            assert!(!scene.is_null(), "PhysX scene");
            Self {
                scene,
                dispatcher,
                bodies: RigidBodySet { scene, arena: Arena::default() },
                colliders: ColliderSet { scene, arena: Arena::default() },
                gravity,
                applied_gravity: gravity,
                integration_parameters: IntegrationParameters { dt: STEP },
                recovered: 0,
            }
        }
    }
    pub fn insert(&mut self, body: impl Into<RigidBody>, collider: impl Into<Collider>) -> (RigidBodyHandle, ColliderHandle) {
        let b = self.bodies.insert(body);
        let c = self.colliders.insert_with_parent(collider, b, &mut self.bodies);
        (b, c)
    }
    pub fn insert_collider(&mut self, collider: impl Into<Collider>, parent: Option<RigidBodyHandle>) -> ColliderHandle {
        match parent {
            Some(p) => self.colliders.insert_with_parent(collider, p, &mut self.bodies),
            None => self.colliders.insert(collider),
        }
    }
    /// The collider, off its body (whose mass is the rest's now), as a description to be put back.
    pub fn remove_collider(&mut self, h: ColliderHandle) -> Option<Collider> {
        let mut c = self.colliders.arena.remove(h.index, h.generation)?;
        let actor = c.actor;
        c.detach();
        if c.owns_actor {
            unsafe { PxActor_release_mut(actor as *mut PxActor) }
        }
        if let Some(p) = c.parent.take() {
            if let Some(b) = self.bodies.get_mut(p) {
                b.colliders.retain(|x| *x != h);
            }
            self.bodies.refresh_mass(p, &self.colliders);
        }
        c.owns_actor = false;
        c.handle = ColliderHandle::invalid();
        Some(c)
    }
    pub fn remove_body(&mut self, h: RigidBodyHandle) -> Option<RigidBody> {
        let attached = self.bodies.get(h)?.colliders.clone();
        for c in attached {
            if let Some(mut c) = self.colliders.arena.remove(c.index, c.generation) {
                c.detach();
            }
        }
        let mut b = self.bodies.arena.remove(h.index, h.generation)?;
        unsafe { PxActor_release_mut(b.actor as *mut PxActor) }
        b.actor = null_mut();
        b.colliders.clear();
        Some(b)
    }
    pub fn step(&mut self) {
        let dt = self.integration_parameters.dt;
        unsafe {
            if self.gravity != self.applied_gravity && sane(self.gravity.is_finite(), "gravity") {
                PxScene_setGravity_mut(self.scene, &v3(self.gravity));
                self.applied_gravity = self.gravity;
            }
            let dirty: Vec<RigidBodyHandle> = self
                .bodies
                .iter()
                .filter(|(_, b)| b.mass_dirty || b.colliders.iter().any(|c| self.colliders.get(*c).is_some_and(|c| c.mass_dirty)))
                .map(|(h, _)| h)
                .collect();
            for h in dirty {
                let attached = self.bodies[h].colliders.clone();
                for c in &attached {
                    if let Some(c) = self.colliders.get_mut(*c) {
                        c.mass_dirty = false;
                        // A collider whose groups changed: PhysX forgets the pairs it had filtered for it.
                        let shapes: Vec<*mut PxShape> = c.shapes.iter().map(|s| s.0).collect();
                        PxScene_resetFiltering_mut_1(self.scene, c.actor, shapes.as_ptr(), shapes.len() as u32);
                    }
                }
                self.bodies.refresh_mass(h, &self.colliders);
            }
            // Gravity scaled: the body's own, as an acceleration for this step.
            for (_, _, b) in self.bodies.arena.iter() {
                if b.desc.gravity_scale != 1. && b.moving() && !b.is_sleeping() {
                    PxRigidBody_addForce_mut(b.rb(), &v3(self.gravity * b.desc.gravity_scale), PxForceMode::eACCELERATION, false);
                }
            }
            PxScene_simulate_mut(self.scene, dt, null_mut(), null_mut(), 0, true);
            let mut error = 0u32;
            PxScene_fetchResults_mut(self.scene, true, &mut error);
            // Queries see every body where this step left it. PhysX rebuilds its tree of moving shapes a little each
            // step and swaps it in when done; a body moved by hand just before (a prop set on the counter, put away or
            // taken out) could be missing from the swapped-in tree for that step: a grab's ray went through it. 2.25:
            // twelve more props made it happen in festive_prop_tests. A full rebuild of the moving shapes' tree costs
            // ~2 us a step with 40 players (bench: 0.116 -> 0.118 ms a step).
            PxScene_forceDynamicTreeRebuild_mut(self.scene, false, true);
            for slot in self.bodies.arena.slots.iter_mut() {
                let Some(b) = slot.1.as_mut() else { continue };
                let now = pose(PxRigidActor_getGlobalPose(b.actor as *const PxRigidActor));
                let moving = b.desc.kind == RigidBodyType::Dynamic;
                let (v, w) = if moving { (vec(PxRigidBody_getLinearVelocity(b.rb())), vec(PxRigidBody_getAngularVelocity(b.rb()))) } else { (Vector::ZERO, Vector::ZERO) };
                if pose_ok(&now) && v.is_finite() && w.is_finite() {
                    b.pose = Pose::from_parts(now.translation, now.rotation);
                    continue;
                }
                // Not a number: back where it was before this step, at rest.
                self.recovered += 1;
                if self.recovered <= 20 || self.recovered.is_power_of_two() {
                    eprintln!("physx_recovered: a body with a pose or speed that is not a number, back at {:?}; {} so far", b.pose.translation, self.recovered);
                }
                PxRigidActor_setGlobalPose_mut(b.actor as *mut PxRigidActor, &tf(&b.pose), true);
                if moving {
                    PxRigidBody_setLinearVelocity_mut(b.rb(), &v3(Vector::ZERO), true);
                    PxRigidBody_setAngularVelocity_mut(b.rb(), &v3(Vector::ZERO), true);
                }
            }
        }
    }
    fn ray(&self, ray: &Ray, max_toi: f32, filter: &QueryFilter) -> Option<(ColliderHandle, PxRaycastHit, f32)> {
        let length = ray.dir.length();
        if !sane(ray.origin.is_finite() && ray.dir.is_finite() && max_toi.is_finite(), "ray") || length < 1e-9 || max_toi < 0. {
            return None;
        }
        let dir = ray.dir / length;
        let mut q = Query { bodies: &self.bodies, colliders: &self.colliders, filter, rays: Vec::new(), overlaps: Vec::new() };
        let mut buffer = [unsafe { PxRaycastHit_new() }; 32];
        unsafe {
            let user = &mut q as *mut Query as *mut c_void;
            let call = create_raycast_callback(ray_touches, finalize, buffer.as_mut_ptr(), buffer.len() as u32, user);
            let filter_call = create_raycast_filter_callback_func(prefilter, user);
            let data = PxQueryFilterData_new_2(PxQueryFlags { mBits: (PxQueryFlag::eSTATIC | PxQueryFlag::eDYNAMIC | PxQueryFlag::ePREFILTER) as u16 });
            let flags = PxHitFlags { mBits: (PxHitFlag::eDEFAULT) as u16 };
            PxScene_raycast(self.scene, &v3(ray.origin), &v3(dir), max_toi * length, call, flags, &data, filter_call, std::ptr::null());
            delete_raycast_callback(call);
            PxQueryFilterCallback_delete(filter_call);
        }
        q.rays
            .iter()
            .filter(|h| h.distance.is_finite())
            .min_by(|a, b| a.distance.total_cmp(&b.distance))
            .map(|h| (ColliderHandle::from_user(unsafe { (*h.shape).userData }), *h, h.distance / length))
    }
    /// The first collider along the ray within `max_toi` (in lengths of `ray.dir`), and how far along. A ray that
    /// starts inside a solid meets it at once.
    pub fn cast_ray(&self, ray: &Ray, max_toi: f32, _solid: bool, filter: QueryFilter) -> Option<(ColliderHandle, f32)> {
        self.ray(ray, max_toi, &filter).map(|(h, _, t)| (h, t))
    }
    pub fn cast_ray_and_get_normal(&self, ray: &Ray, max_toi: f32, _solid: bool, filter: QueryFilter) -> Option<(ColliderHandle, RayIntersection)> {
        self.ray(ray, max_toi, &filter).map(|(h, hit, t)| {
            // (From inside, PhysX gives the ray's own way back.)
            let normal = if t <= 0. { -ray.dir.normalize_or_zero() } else { vec(hit.normal) };
            (h, RayIntersection { time_of_impact: t, normal })
        })
    }
    /// Every collider the shape, put so, overlaps.
    pub fn intersect_shape<'s>(&'s self, at: Pose, shape: &SharedShape, filter: QueryFilter) -> std::vec::IntoIter<(ColliderHandle, &'s Collider)> {
        let mut found: Vec<ColliderHandle> = Vec::new();
        if sane(pose_ok(&at), "query pose") {
            let mut parts = Vec::new();
            shape.geometries(Pose::IDENTITY, &mut parts);
            let mut q = Query { bodies: &self.bodies, colliders: &self.colliders, filter: &filter, rays: Vec::new(), overlaps: Vec::new() };
            let mut buffer = [PxOverlapHit { actor: null_mut(), shape: null_mut(), faceIndex: 0, padTo16Bytes: 0 }; 64];
            for (g, local, _) in parts {
                if matches!(g, Geometry::Mesh(_)) {
                    continue;
                }
                let p = at * local;
                unsafe {
                    let user = &mut q as *mut Query as *mut c_void;
                    let call = create_overlap_callback(overlap_touches, finalize, buffer.as_mut_ptr(), buffer.len() as u32, user);
                    let filter_call = create_raycast_filter_callback_func(prefilter, user);
                    let data = PxQueryFilterData_new_2(PxQueryFlags { mBits: (PxQueryFlag::eSTATIC | PxQueryFlag::eDYNAMIC | PxQueryFlag::ePREFILTER) as u16 });
                    PxScene_overlap(self.scene, g.ptr(), &tf(&p), call, &data, filter_call);
                    delete_overlap_callback(call);
                    PxQueryFilterCallback_delete(filter_call);
                }
            }
            for h in q.overlaps {
                if !found.contains(&h) {
                    found.push(h);
                }
            }
        }
        found.into_iter().filter_map(|h| self.colliders.get(h).map(|c| (h, c))).collect::<Vec<_>>().into_iter()
    }
}
impl Drop for PhysicsWorld {
    fn drop(&mut self) {
        unsafe {
            for slot in self.colliders.arena.slots.iter_mut() {
                if let Some(c) = slot.1.as_mut() {
                    if c.owns_actor && !c.actor.is_null() {
                        PxActor_release_mut(c.actor as *mut PxActor);
                    }
                    c.shapes.clear();
                    c.actor = null_mut();
                }
            }
            for slot in self.bodies.arena.slots.iter_mut() {
                if let Some(b) = slot.1.as_mut() {
                    if !b.actor.is_null() {
                        PxActor_release_mut(b.actor as *mut PxActor);
                        b.actor = null_mut();
                    }
                }
            }
            PxScene_release_mut(self.scene);
            PxDefaultCpuDispatcher_release_mut(self.dispatcher);
        }
    }
}

#[cfg(test)]
mod wrapper {
    use super::*;
    #[test]
    fn a_box_falls_onto_a_floor_and_rests() {
        let mut w = PhysicsWorld::new();
        w.colliders.insert(ColliderBuilder::cuboid(5., 0.5, 5.).translation(Vector::new(0., -0.5, 0.)));
        let (b, _) = w.insert(RigidBodyBuilder::dynamic().translation(Vector::new(0., 1.5, 0.)), ColliderBuilder::cuboid(0.3, 0.3, 0.3).mass(2.));
        for _ in 0..200 {
            w.step();
        }
        let y = w.bodies[b].translation().y;
        assert!((y - 0.3).abs() < 0.01, "rests on the floor: {y}");
        assert!((w.bodies[b].mass() - 2.).abs() < 1e-4);
    }
    #[test]
    fn a_collider_given_a_new_mass_gives_it_to_its_body() {
        // (A quest room weighs its chest by the team that has to lift it.)
        let mut w = PhysicsWorld::new();
        let (b, c) = w.insert(RigidBodyBuilder::dynamic().translation(Vector::new(0., 3., 0.)), ColliderBuilder::cuboid(0.3, 0.3, 0.3).mass(7.));
        w.step();
        assert!((w.bodies[b].mass() - 7.).abs() < 1e-4);
        w.colliders[c].set_mass(2.6);
        w.step();
        assert!((w.bodies[b].mass() - 2.6).abs() < 1e-4, "{}", w.bodies[b].mass());
        let (b, c) = w.insert(RigidBodyBuilder::dynamic(), ColliderBuilder::compound(vec![(Pose::IDENTITY, SharedShape::ball(0.2)), (Pose::from_translation(Vector::Y), SharedShape::ball(0.2))]).mass(4.));
        w.colliders[c].set_mass(1.);
        w.step();
        assert!((w.bodies[b].mass() - 1.).abs() < 1e-4, "{}", w.bodies[b].mass());
    }
}
