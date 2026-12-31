// The bar «Полярная звезда» beside the hall (Authoring/Bar/plan.py writes data/bar.json; the mod embeds the same file).
//
// The map's file stays byte for byte what it was, and with it its hash, which saves and guests compare at the door. What the bar needs of it is done here in memory,
// and by the mod in the same way (Mod/Bar.cs): a doorway in the hall's eastern glass, five things and a snowman that move aside, snow pressed down under the floor.

/// The safety net of an evening: with RED_BAR=off in its environment the world is as it was before the bar. No doorway and no walls, the prison's cellar doors and the
/// map of the High Road as they were, no word for it among what the world can do, no role, no commands. The mod goes by that word alone and does the same.
pub(crate) fn bar_on() -> bool {
    #[cfg(test)]
    if let Some(on) = BAR_IN_TESTS.with(|b| b.get()) { return on; }
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| !std::env::var("RED_BAR").is_ok_and(|v| v == "off"))
}
#[cfg(test)]
thread_local! { static BAR_IN_TESTS: std::cell::Cell<Option<bool>> = const { std::cell::Cell::new(None) }; }

#[derive(Clone, Deserialize)]
struct BarRect { x: [f32; 2], z: [f32; 2], #[serde(default)] y: f32 }
#[derive(Clone, Deserialize)]
struct BarBox { x: [f32; 2], y: [f32; 2], z: [f32; 2] }
#[derive(Clone, Deserialize)]
#[allow(dead_code)] // (the mixing and the tests read the rest)
struct BarSeat { on: String, position: [f32; 3], face: f32 }
#[derive(Clone, Deserialize)]
#[allow(dead_code)] // (the mixing and the tests read the rest)
struct BarCounter { high: f32, places: Vec<[f32; 4]>, behind: BarRect }
#[derive(Clone, Deserialize)]
struct BarPlan {
    schema: u16,
    room: BarRect,
    porch: BarRect2,
    opening: BarBox,
    passage: BarRect,
    counter: BarCounter,
    seats: Vec<BarSeat>,
    /// name of its box, from x, z, to x, z, turned by
    moved: Vec<(String, f32, f32, f32, f32, f32)>,
    /// from x, z, to x, z, which way it looks
    snowman: [f32; 5],
    level: Vec<BarRect>,
    /// How far the doors of the prison's cellar way went (prison_ways.rs): they stood where the bar's wall is.
    cellar: BarShift,
    /// Rows of the High Road's map of open ground (number, way, height) as they are with the bar standing there (high_road.rs).
    land: Vec<(usize, String, String)>,
    colliders: Vec<BoxDef>,
}
#[derive(Clone, Deserialize)]
struct BarShift { by: [f32; 3] }
#[derive(Clone, Deserialize)]
struct BarRect2 { x: [f32; 2], z: [f32; 2] }
impl BarRect {
    fn holds(&self, x: f32, z: f32, by: f32) -> bool { x >= self.x[0] - by && x <= self.x[1] + by && z >= self.z[0] - by && z <= self.z[1] + by }
}
static BAR_PLAN: std::sync::LazyLock<Result<BarPlan>> = std::sync::LazyLock::new(|| serde_json::from_str(include_str!("../data/bar.json")).map_err(|e| format!("bar.json: {e}")));
/// (Map::lay_bar refuses to start with a plan that cannot be read.)
fn bar_plan() -> &'static BarPlan { BAR_PLAN.as_ref().unwrap_or_else(|e| panic!("{e}")) }
/// The seats of the map itself: whoever comes after them sits in the bar. A world before the bar knows no more than these.
pub(crate) const SEATS_BEFORE_BAR: usize = 51;

/// Whether somebody who stands at `p` (the estate's metres) is in the bar, its passage or on its porch.
pub(crate) fn in_bar(p: Vector) -> bool { bar_on() && bar_ground(p) }
/// The same place, whether the bar stands there or not.
pub(crate) fn bar_ground(p: Vector) -> bool {
    let b = bar_plan();
    (-0.6..=3.7).contains(&p.y) && (b.room.holds(p.x, p.z, 0.) || b.passage.holds(p.x, p.z, 0.) || (p.x >= b.porch.x[0] && p.x <= b.porch.x[1] && p.z >= b.porch.z[0] && p.z <= b.porch.z[1]))
}
/// Behind the counter, where the bartender works.
pub(crate) fn behind_bar(p: Vector) -> bool { bar_on() && (-0.3..=2.5).contains(&p.y) && bar_plan().counter.behind.holds(p.x, p.z, 0.) }

impl Map {
    /// Before anything reads the ground or the boxes.
    fn lay_bar(&mut self) -> Result<()> {
        if !bar_on() { return Ok(()); }
        let plan = BAR_PLAN.as_ref().map_err(String::clone)?;
        if plan.schema != 1 { return Err("bar_plan".into()); }
        // (Maps made by hand in tests have no hall; the estate's has its glass wall there.)
        let Some(glass) = self.colliders.iter().position(|b| b.name == "Side glass" && b.center[0] > 7.) else { return Ok(()); };
        // (A map from before the bar's time, with fewer seats, gets none. That today's has just so many is a test's to say.)
        if self.seats.len() != SEATS_BEFORE_BAR { return Ok(()); }
        // The doorway: the one long pane becomes what is north of it, what is south of it, and what is over it.
        let (wall, open) = (self.colliders.remove(glass), &plan.opening);
        let (low, high) = (wall.center[1] - wall.size[1] / 2., wall.center[1] + wall.size[1] / 2.);
        let (south, north) = (wall.center[2] - wall.size[2] / 2., wall.center[2] + wall.size[2] / 2.);
        for (y, z) in [([low, high], [south, open.z[0]]), ([low, high], [open.z[1], north]), ([open.y[1], high], open.z)] {
            let mut b = wall.clone();
            (b.center[1], b.size[1], b.center[2], b.size[2]) = ((y[0] + y[1]) / 2., y[1] - y[0], (z[0] + z[1]) / 2., z[1] - z[0]);
            self.colliders.push(b);
        }
        let near = |c: &[f32; 3], x: f32, z: f32| (c[0] - x).hypot(c[2] - z);
        for (name, x, z, u, v, turn) in &plan.moved {
            let b = self.colliders.iter_mut().find(|b| b.name == *name && near(&b.center, *x, *z) < 0.06).ok_or("bar_plot")?;
            // Turned round where it stood (degrees from north to east), then carried over.
            let (s, c) = turn.to_radians().sin_cos();
            let carried = |p: &mut [f32; 3]| { let (a, b) = (p[0] - x, p[2] - z); (p[0], p[2]) = (u + a * c + b * s, v - a * s + b * c); };
            carried(&mut b.center);
            b.yaw += turn;
            if name == "Grounds Bench" {
                let (hs, hc) = (turn.to_radians() * 0.5).sin_cos();
                for seat in self.seats.iter_mut().filter(|s| near(&s.position, *x, *z) < 0.75) {
                    carried(&mut seat.position);
                    let q = seat.rotation;
                    seat.rotation = [q[0] * hc + q[2] * hs, q[1] * hc + q[3] * hs, q[2] * hc - q[0] * hs, q[3] * hc - q[1] * hs];
                }
            }
        }
        let [x, z, u, v, face] = plan.snowman;
        // (An older map has the snowman as one box, a newer one as lumps of snow: whichever is there.)
        for m in self.snowmen.iter_mut().filter(|m| near(&m.at, x, z) < 0.06) { (m.at[0], m.at[2], m.face) = (u, v, face); }
        for b in self.colliders.iter_mut().filter(|b| b.name == "Grounds SnowmanSmall" && near(&b.center, x, z) < 0.06) { (b.center[0], b.center[2]) = (u, v); }
        // Snow under the floor is pressed down: every corner of a drift that lies there and stands higher.
        for mesh in self.meshes.iter_mut().filter(|m| m.snow) {
            for p in mesh.vertices.iter_mut() {
                if let Some(l) = plan.level.iter().find(|l| l.holds(p[0], p[2], 0.) && p[1] > l.y) { p[1] = l.y; }
            }
        }
        self.colliders.extend(plan.colliders.iter().cloned());
        for s in &plan.seats {
            // A seat looks the way its back does (as the hall's chairs): the sitter faces the other way.
            let (y, w) = ((s.face + 180.).to_radians() * 0.5).sin_cos();
            self.seats.push(Seat { index: self.seats.len(), position: s.position, rotation: [0., y, 0., w] });
        }
        Ok(())
    }
}
