// (2.35) The high road (Mod/HighRoad*.cs draws it): a way up from the belfry's knoll, over the estate, to a hall on a
// cloud. Like the far side of the ice it uses the moon door's flag on the player's row and only the place tells it
// apart, but its floors have a collision group of their own: nobody on the ground, no snowball and no older client
// ever meets them.
//
// Up: a client that has the road built says so ("ready"), and from then on the foot of the road is a threshold like
// the moon door's: the flag turns on the step that crosses it, in the world and in the client's foresight alike.
// Down: anywhere. Whoever leaves the road glides (never faster than GLIDE), is steered to the nearest open ground and
// put back among everybody a couple of metres over it. All of it is worked out from data/sky_road.json on both sides.
const ROAD_WEAVE: &str = "StarlightCabaret.high.weave";
const ROAD_SPENT: &str = "StarlightCabaret.high.spent";
const ROAD_KEY: &str = "StarlightCabaret.high";
const ROAD_FIGURE: &str = "StarlightCabaret.high.figure";
const ROAD_READY: &str = "StarlightCabaret.high.ready";
/// Fastest fall, in m/s: a landing is a step down from a kerb.
const GLIDE: f32 = 4.;
/// Over a roof, a railway or a wood nobody comes lower than this over the estate's floor.
const GLIDE_HOLD: f32 = 9.5;
const GLIDE_PULL: f32 = 4.;
/// Open ground keeps a metre from whatever stands beside it: this near to the middle of its last cell counts as over it.
const GLIDE_NEAR: f32 = 0.95;
/// This far over open ground a guest is on the estate again.
const GLIDE_DOWN: f32 = 2.2;
/// From here outwards to the edge the legs are asked less and less.
const ROAD_EASE: f32 = 0.55;
/// How far an end of the road hangs down.
const ROAD_HANG: f32 = 1.2;
/// The bell counts as struck when it swings through its rest this fast (rad/s).
const BELL_STRUCK: f32 = 0.7;
/// One push of the bell is one strike, however long it goes on swinging.
const BELL_RESTS: u64 = crate::ticks(6.);
/// The aurora flares for this long, once in every such while; a strike then brings the road down.
const FLARE_EVERY: u64 = crate::ticks(210.);
const FLARE: u64 = crate::ticks(50.);
const ROAD_WAITS: u64 = crate::ticks(70.);
const LINK_PAIR: u64 = crate::ticks(1.6);
const LINK_ALONE: u64 = crate::ticks(5.);
const LINKS: usize = 7;
const ROAD_FINALE: u64 = crate::ticks(80.);
/// A figure stays in the sky for the evening it was made on.
const FIGURE_HOURS: u64 = 20;

#[derive(serde::Deserialize)]
struct RoadPlan {
    road: Vec<[f32; 4]>,
    pads: Vec<[f32; 4]>,
    stars: Vec<[f32; 2]>,
    corner: [i32; 2],
    land: Vec<String>,
    ground: Vec<String>,
}
fn road_plan() -> &'static RoadPlan {
    // (One with the bar, one without: bar_on.)
    static PLANS: [std::sync::OnceLock<RoadPlan>; 2] = [const { std::sync::OnceLock::new() }; 2];
    PLANS[usize::from(bar_on())].get_or_init(|| {
        let mut plan: RoadPlan = serde_json::from_str(include_str!("../data/sky_road.json")).expect("invalid sky road");
        // (Where the bar stands nobody is put down: bar_place.rs. The mod has the same rows, HighRoad.cs.)
        for (row, land, ground) in bar_plan().land.iter().filter(|_| bar_on()) {
            (plan.land[*row], plan.ground[*row]) = (land.clone(), ground.clone());
        }
        plan
    })
}
impl HighRoad {
    fn joined(&self, a: u8, b: u8) -> bool {
        self.links.iter().any(|l| (l[0], l[1]) == (a.min(b), a.max(b)))
    }
}
impl RoadPlan {
    /// How much floor there is to the nearest side under feet at `q` (the map's metres; negative: beside it), the way
    /// out to that side, and the floor's height. The widest of what is there counts, so a floor and the road that
    /// comes onto it are one.
    fn room(&self, q: [f32; 3]) -> Option<(f32, [f32; 2], f32)> {
        let mut best: Option<(f32, [f32; 2], f32)> = None;
        let mut take = |room: f32, out: [f32; 2], y: f32| {
            if (-0.6..4.).contains(&(q[1] - y)) && best.is_none_or(|b| room > b.0) {
                best = Some((room, out, y));
            }
        };
        for &[x, y, z, r] in &self.pads {
            let (dx, dz) = (q[0] - x, q[2] - z);
            let far = (dx * dx + dz * dz).sqrt().max(0.001);
            take(r - far, [dx / far, dz / far], y);
        }
        for w in self.road.windows(2) {
            let (a, b) = (w[0], w[1]);
            if a[3] == 0. || b[3] == 0. {
                continue;
            }
            let (ex, ez) = (b[0] - a[0], b[2] - a[2]);
            let long = ex * ex + ez * ez;
            let t = ((q[0] - a[0]) * ex + (q[2] - a[2]) * ez) / long;
            if !(-0.02..=1.02).contains(&t) {
                continue;
            }
            let l = long.sqrt();
            let side = ((q[0] - a[0]) * ez - (q[2] - a[2]) * ex) / l;
            let s = if side < 0. { -1. } else { 1. };
            take(a[3] - side.abs(), [s * ez / l, -s * ex / l], a[1] + (b[1] - a[1]) * t);
        }
        best
    }
    /// In the air with a floor of the road over the feet and none under them: it lets such a body by. The sheet has no
    /// thickness, and whoever comes down past its side should not be caught on it.
    fn passes(&self, q: [f32; 3]) -> bool {
        let (mut over, mut under) = (false, false);
        let mut take = |room: f32, y: f32| {
            let up = q[1] - y;
            over |= room > -0.35 && up > -2. && up < -0.06;
            under |= room > 0. && (-0.06..4.).contains(&up);
        };
        for &[x, y, z, r] in &self.pads {
            take(r - ((q[0] - x) * (q[0] - x) + (q[2] - z) * (q[2] - z)).sqrt(), y);
        }
        for w in self.road.windows(2) {
            let (a, b) = (w[0], w[1]);
            if a[3] == 0. || b[3] == 0. {
                continue;
            }
            let (ex, ez) = (b[0] - a[0], b[2] - a[2]);
            let long = ex * ex + ez * ez;
            let t = ((q[0] - a[0]) * ex + (q[2] - a[2]) * ez) / long;
            if (-0.02..=1.02).contains(&t) {
                let side = ((q[0] - a[0]) * ez - (q[2] - a[2]) * ex) / long.sqrt();
                take(a[3] - side.abs(), a[1] + (b[1] - a[1]) * t);
            }
        }
        over && !under
    }
    /// The way to the nearest open ground, how high that is and how far; [0, 0]: right below.
    fn open(&self, x: f32, z: f32) -> ([f32; 2], f32, f32) {
        let (rows, columns) = (self.land.len() as i32, self.ground[0].len() as i32);
        let c = ((x.floor() as i32) - self.corner[0]).clamp(0, columns - 1);
        let r = ((z.floor() as i32) - self.corner[1]).clamp(0, rows - 1);
        let letter = |s: &str, i: usize| if s.as_bytes()[i] == b'~' { b'\\' } else { s.as_bytes()[i] } as f32;
        let row = &self.land[r as usize];
        let to = [letter(row, 2 * c as usize) - 80., letter(row, 2 * c as usize + 1) - 80.];
        let inside = (x.floor() as i32) - self.corner[0] == c && (z.floor() as i32) - self.corner[1] == r;
        let ground = (letter(&self.ground[r as usize], c as usize) - 48.) / 10. - 0.4;
        if to == [0., 0.] && inside {
            return ([0., 0.], ground, 0.);
        }
        let (tx, tz) = ((self.corner[0] + c) as f32 + 0.5 + to[0] - x, (self.corner[1] + r) as f32 + 0.5 + to[1] - z);
        let far = (tx * tx + tz * tz).sqrt().max(0.001);
        ([tx / far, tz / far], ground, far)
    }
    /// Metres past the foot of the road, for feet on it.
    fn past_foot(&self, q: [f32; 3]) -> Option<f32> {
        let (a, b) = (self.road[0], self.road[2]);
        let (ex, ez) = (b[0] - a[0], b[2] - a[2]);
        let l = (ex * ex + ez * ez).sqrt();
        let along = ((q[0] - a[0]) * ex + (q[2] - a[2]) * ez) / l;
        let side = ((q[0] - a[0]) * ez - (q[2] - a[2]) * ex) / l;
        let y = a[1] + (b[1] - a[1]) * along / l;
        (along > -1.6 && along < 2.6 && side.abs() < a[3] && (q[1] - y).abs() < 0.5).then_some(along)
    }
    /// What becomes of a body's velocity up here in one step: held gently off the sides on foot, gliding off them.
    fn ease(&self, q: [f32; 3], grounded: bool, solid: bool, v: &mut [f32; 3]) {
        let on = if solid { self.room(q) } else { None };
        if grounded && let Some((room, out, _)) = on {
            let outward = v[0] * out[0] + v[2] * out[1];
            let most = ((room - 0.12) / ROAD_EASE).clamp(0., 1.) * 5.5;
            if outward > most {
                v[0] -= out[0] * (outward - most);
                v[2] -= out[1] * (outward - most);
            }
        }
        if grounded {
            return;
        }
        let over = on.is_some_and(|(room, ..)| room > 0.);
        let (to, _, far) = self.open(q[0], q[2]);
        let astray = !over && to != [0., 0.] && q[1] < GLIDE_HOLD + 6.;
        if astray {
            let pull = ((GLIDE_HOLD + 6. - q[1]) / 6.).clamp(0., 1.) * (far / 2.5).max((GLIDE_HOLD + 2. - q[1]) / 2.).clamp(0.2, 1.);
            // Against the way there the legs have no say, or the two would hold each other still.
            let against = (v[0] * to[0] + v[2] * to[1]).min(0.) * pull;
            for (k, d) in [(0, to[0]), (2, to[1])] {
                v[k] -= d * against;
                v[k] += (d * GLIDE_PULL - v[k]) * 0.2 * pull;
            }
        }
        let cap = if astray && far > GLIDE_NEAR { GLIDE * ((q[1] - GLIDE_HOLD) / 3.).clamp(0., 1.) } else { GLIDE };
        v[1] = v[1].max(-cap);
    }
}

#[derive(Default)]
pub(crate) struct HighRoad {
    here: bool,
    ready: std::collections::BTreeSet<i32>,
    /// Which way the bell last swung, when it was last struck, and until when the foot is down.
    swing: f32,
    begun: Option<u64>,
    struck: u64,
    until: u64,
    /// Closed (a game has begun): since when.
    shut: u64,
    /// The star each guest up there stands on and since when; the star one alone came from.
    on: std::collections::BTreeMap<i32, (u8, u64)>,
    last: std::collections::BTreeMap<i32, u8>,
    links: Vec<[u8; 3]>,
    linked: u64,
    finale: u64,
    kind: i32,
}
/// The evening's figure: which stars are joined, in whose colour, and the hour it was made. No names.
#[derive(Clone, Default, Serialize, Deserialize, Debug, PartialEq)]
pub struct Figure {
    pub links: Vec<[u8; 3]>,
    pub hour: u64,
}
/// The last two metres: slow sideways too, or a run would carry a guest off the open ground they came to.
fn touch_down(v: &mut [f32; 3]) {
    v[1] = v[1].max(-GLIDE);
    let k = (2.4 / (v[0] * v[0] + v[2] * v[2]).sqrt().max(0.001)).min(1.);
    v[0] *= k;
    v[2] *= k;
}
fn hour_now() -> u64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs() / 3600)
}

fn road_group() -> InteractionGroups {
    let mut groups = InteractionGroups::all();
    groups.memberships = Group::GROUP_4;
    groups.filter = Group::GROUP_4;
    groups
}

fn install_road(physics: &mut PhysicsWorld, map: &Map) -> Result<bool> {
    if !map.colliders.iter().any(|b| b.name == "Places belfry post") {
        return Ok(false);
    }
    let plan = road_plan();
    let (mut points, mut faces) = (Vec::new(), Vec::new());
    for part in plan.road.split(|r| r[3] == 0.) {
        let first = points.len() as u32;
        for (i, r) in part.iter().enumerate() {
            let (a, b) = (part[i.saturating_sub(1)], part[(i + 1).min(part.len() - 1)]);
            let l = (b[0] - a[0]).hypot(b[2] - a[2]);
            let (sx, sz) = ((b[2] - a[2]) / l * r[3], -(b[0] - a[0]) / l * r[3]);
            points.push(map.point([r[0] - sx, r[1], r[2] - sz]));
            points.push(map.point([r[0] + sx, r[1], r[2] + sz]));
            if i > 0 {
                let k = first + 2 * i as u32;
                faces.push([k - 2, k, k - 1]);
                faces.push([k - 1, k, k + 1]);
            }
        }
        // An end hangs down a little: nobody on the cloud below it steps under the road. (Not at the knoll or on a floor.)
        for (r, near) in [(part[0], part[1]), (part[part.len() - 1], part[part.len() - 2])] {
            if plan.pads.iter().any(|p| (p[0] - r[0]).hypot(p[2] - r[2]) < p[3] - 0.05 && (p[1] - r[1]).abs() < 0.3) || r[1] < 5. {
                continue;
            }
            let l = (r[0] - near[0]).hypot(r[2] - near[2]);
            let (sx, sz) = ((r[2] - near[2]) / l * r[3], -(r[0] - near[0]) / l * r[3]);
            let k = points.len() as u32;
            for hang in [0., ROAD_HANG] {
                points.push(map.point([r[0] - sx, r[1] - hang, r[2] - sz]));
                points.push(map.point([r[0] + sx, r[1] - hang, r[2] + sz]));
            }
            faces.extend([[k, k + 1, k + 2], [k + 1, k + 3, k + 2], [k, k + 2, k + 1], [k + 1, k + 2, k + 3]]);
        }
    }
    for &[x, y, z, r] in &plan.pads {
        let first = points.len() as u32;
        points.push(map.point([x, y, z]));
        for i in 0..40 {
            let a = i as f32 * std::f32::consts::TAU / 40.;
            points.push(map.point([x + r * a.sin(), y, z + r * a.cos()]));
            faces.push([first, first + 1 + i, first + 1 + (i + 1) % 40]);
        }
    }
    physics.colliders.insert(
        ColliderBuilder::trimesh(points, faces)
            .map_err(|e| format!("sky_road: {e}"))?
            .collision_groups(road_group())
            .friction(0.7)
            .build(),
    );
    Ok(true)
}

/// Whether a body that has the flag is on the high road or in the air about it (the library lies under the west wood).
fn aloft(door: Vector, at: Vector) -> bool {
    let (x, y, z) = (at.x - door.x - 42.25, at.y - door.y - 0.31, at.z - door.z + 24.35);
    y > 0.25 && (x > -23. || z < 0. || y > 9.)
}
impl Player {
    fn aloft(&self, door: Option<Vector>, at: Vector) -> bool {
        self.high && self.in_doorway() && door.is_some_and(|d| aloft(d, at))
    }
}

impl Room {
    /// On foot, after the legs have said where to go and before the engine's step.
    fn road_legs(road: &HighRoad, origin: [f32; 3], p: &Player, aloft: bool, at: Vector, velocity: Vector, impulse: &mut Vector) {
        if !aloft && !p.gliding {
            return;
        }
        let q = [at.x - origin[0], at.y - p.half() - origin[1], at.z - origin[2]];
        let fall = GRAVITY * crate::physics::STEP;
        let mut v = (velocity + *impulse / BODY_MASS - Vector::Y * fall).to_array();
        if aloft {
            road_plan().ease(q, p.grounded, road.shut == 0, &mut v);
        } else if !p.grounded {
            touch_down(&mut v);
        }
        *impulse = (Vector::from_array(v) + Vector::Y * fall - velocity) * BODY_MASS;
    }
    /// Thrown down up here: the same slow way to the same open ground.
    fn road_fallen(road: &HighRoad, origin: [f32; 3], p: &Player, aloft: bool, physics: &mut PhysicsWorld) {
        if !aloft && !p.gliding {
            return;
        }
        let rb = &mut physics.bodies[p.body];
        let (at, was) = (rb.translation(), rb.linvel());
        let mut v = was.to_array();
        if aloft {
            road_plan().ease([at.x - origin[0], at.y - p.half() - origin[1], at.z - origin[2]], false, road.shut == 0, &mut v);
        } else {
            touch_down(&mut v);
        }
        if v != was.to_array() {
            rb.set_linvel(Vector::from_array(v), true);
        }
    }
    /// After the step: over the threshold at the foot, or low enough over open ground.
    fn road_cross(road: &HighRoad, origin: [f32; 3], open: bool, tick: u64, physics: &mut PhysicsWorld, p: &mut Player, actor: i32, door: Option<Vector>) -> bool {
        if !road.here {
            return false;
        }
        let at = physics.bodies[p.body].translation();
        let q = [at.x - origin[0], at.y - p.half() - origin[1], at.z - origin[2]];
        let plan = road_plan();
        if p.aloft(door, at) {
            p.gliding = !p.grounded;
            let back = plan.past_foot(q).is_some_and(|s| s < 0.);
            let (_, ground, far) = plan.open(q[0], q[2]);
            let landed = far < GLIDE_NEAR && q[1] < ground + GLIDE_DOWN && !(road.shut == 0 && plan.room(q).is_some_and(|r| r.0 > 0.));
            if back || landed {
                p.set_doorway(physics, false);
                return true;
            }
        } else {
            p.gliding &= !p.grounded && !p.in_doorway();
            if open && tick < road.until && !p.in_doorway() && p.grounded && road.ready.contains(&actor)
                && plan.past_foot(q).is_some_and(|s| s > 0.35)
            {
                p.set_doorway(physics, true);
                (p.high, p.aloft_now) = (true, true);
                physics.colliders[p.collider].set_collision_groups(p.walk_groups());
                return true;
            }
        }
        let aloft = p.aloft(door, at) && road.shut == 0 && (p.grounded || !plan.passes(q));
        if p.aloft_now != aloft {
            p.aloft_now = aloft;
            if p.in_doorway() {
                physics.colliders[p.collider].set_collision_groups(p.walk_groups());
            }
        }
        false
    }
    fn road_ready(&mut self, actor: i32) -> Result<()> {
        if !self.road.here {
            return Err("unsupported_property".into());
        }
        self.road.ready.insert(actor);
        Ok(())
    }
}

impl Room {
    fn road_put(&self, state: &mut Value) {
        if !self.road.here {
            return;
        }
        state["implemented"].as_array_mut().unwrap().extend([json!("high_road2"), json!("star_weave")]);
        let clock = |t: u64| if t == 0 { 0 } else { crate::activities::Activities::clock(t) };
        let r = &self.road;
        let flare = self.tick / FLARE_EVERY * FLARE_EVERY;
        let stood = r.on.values().fold(0, |m, (k, _)| m | 1 << k);
        let pack = |l: &[u8; 3]| (l[0] as i32) << 16 | (l[1] as i32) << 8 | l[2] as i32;
        let mut row = vec![clock(r.struck), clock(r.until), clock(flare.max(1)), clock(r.shut), clock(r.linked), clock(r.finale), r.kind, stood];
        row.extend(r.links.iter().map(pack));
        state["properties"][ROAD_KEY] = json!(row);
        // An aimed line uses only the sender's turn, even if the target
        // is occupied. The two endpoints alone cannot tell a client this.
        state["properties"][ROAD_SPENT] = json!(r.on.iter().filter_map(|(a, (_, t))| (*t == u64::MAX).then_some(*a)).collect::<Vec<_>>());
        state["properties"][ROAD_FIGURE] = json!(self.activities.figure.links.iter().map(pack).collect::<Vec<_>>());
    }
    fn road_star(&self, p: &Player) -> Option<u8> {
        if p.removed || !p.aloft_now || !p.grounded || p.tumble.is_some() {
            return None;
        }
        let plan = road_plan();
        let [x, y, z, _] = plan.pads[1];
        let q = self.physics.bodies[p.body].translation() - self.map.point([x, y, z]);
        if (q.y - p.half()).abs() > 0.4 {
            return None;
        }
        plan.stars.iter().position(|s| (s[0] - q.x).hypot(s[1] - q.z) < 0.8).map(|k| k as u8)
    }

    // Claim the same turn as a walking line or a pair. Never accept an
    // old view of a source star once the player has moved or used it.
    fn road_weave(&mut self, actor: i32, request: i64) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let r = &self.road;
        let (a, b) = ((request / 12) as u8, (request % 12) as u8);
        if !r.here || !(0..144).contains(&request) || a == b || r.shut != 0 || r.finale != 0 || r.links.len() >= LINKS
            || self.quest.party.running() || p.role.flying || r.joined(a, b) || self.road_star(p) != Some(a)
            || !r.on.get(&actor).is_some_and(|&(k, since)| k == a && self.tick >= since.saturating_add(crate::ticks(0.25)))
        {
            return Err("star_unavailable".into());
        }
        self.road_link(actor, a, b, None);
        Ok(())
    }

    fn road_link(&mut self, actor: i32, a: u8, b: u8, mate: Option<i32>) {
        let r = &mut self.road;
        let colour = self.players[&actor].colors.get(..2).and_then(|c| u8::from_str_radix(c, 16).ok()).unwrap_or(0);
        r.links.push([a.min(b), a.max(b), colour]);
        r.linked = self.tick;
        r.kind = r.kind.max(if mate.is_some() { 2 } else { 1 });
        for who in std::iter::once(actor).chain(mate) {
            let p = &self.players[&who];
            if !p.role.flying && !self.quest.party.active(who) {
                if let Some(person) = p.finery_identity {
                    *self.finery_quests.high.entry(person).or_default() |= 1 << (r.links.len() - 1);
                }
            }
            let star = r.on.get_mut(&who).unwrap();
            star.1 = u64::MAX;
            r.last.insert(who, star.0);
        }
        self.revision += 1;
    }

    fn road_tick(&mut self) {
        if !self.road.here {
            return;
        }
        // The bell: struck as it swings through its rest, hard enough to meet its tongue.
        if let Some(bell) = self.map.props.iter().position(|p| p.kind == "bell").and_then(|i| self.props.get(i)) {
            let swing = self.physics.bodies[bell.body].angvel().length();
            let struck = swing >= BELL_STRUCK && self.road.swing < BELL_STRUCK && (self.road.struck == 0 || self.tick > self.road.struck + BELL_RESTS);
            self.road.swing = swing;
            // (Hung anew with the world, it swings a little before it is still.)
            let begun = *self.road.begun.get_or_insert(self.tick);
            let struck = struck && self.tick > begun + crate::ticks(10.);
            if struck && self.road.shut == 0 {
                self.road.struck = self.tick.max(1);
                if self.tick % FLARE_EVERY < FLARE {
                    self.road.until = self.tick + ROAD_WAITS;
                }
                self.revision += 1;
            }
        }
        if self.tick % crate::ticks(0.1) != 0 {
            return;
        }
        // From above one would see where everybody hides.
        let shut = self.quest.party.running();
        if shut != (self.road.shut != 0) {
            self.road.shut = if shut { self.tick.max(1) } else { 0 };
            self.road.until = 0;
            self.revision += 1;
        }
        let hour = hour_now();
        if !self.activities.figure.links.is_empty() && hour > self.activities.figure.hour + FIGURE_HOURS {
            self.activities.figure = Figure::default();
            self.revision += 1;
        }
        let on = self.players.iter().filter_map(|(actor, p)| {
            let k = self.road_star(p)?;
            let since = self.road.on.get(actor).filter(|(was, _)| *was == k).map_or(self.tick, |(_, t)| *t);
            Some((*actor, (k, since)))
        }).collect();
        let (tick, r) = (self.tick, &mut self.road);
        let mut changed = r.on != on;
        r.on = on;
        r.last.retain(|a, _| self.players.contains_key(a));
        if r.finale != 0 {
            if tick > r.finale + ROAD_FINALE {
                (r.finale, r.kind, r.linked) = (0, 0, 0);
                r.links.clear();
                self.finery_quests.high.clear();
                r.last.clear();
                changed = true;
            }
        } else if r.links.len() < LINKS {
            // A star gives each guest one line: for the next one they go to another star (u64::MAX: given).
            let free: Vec<(i32, u8, u64)> = r.on.iter().filter(|(_, (_, t))| *t != u64::MAX).map(|(a, (k, t))| (*a, *k, *t)).collect();
            let mut line = None;
            'pairs: for (i, a) in free.iter().enumerate() {
                for b in &free[i + 1..] {
                    if a.1 != b.1 && tick >= a.2.max(b.2) + LINK_PAIR && !r.joined(a.1, b.1) {
                        line = Some((a.0, a.1, b.1, Some(b.0)));
                        break 'pairs;
                    }
                }
            }
            if line.is_none() {
                for (a, k, since) in &free {
                    match r.last.get(a) {
                        Some(from) if from != k && tick >= since + LINK_ALONE && !r.joined(*from, *k) => {
                            line = Some((*a, *from, *k, None));
                            break;
                        }
                        None if tick >= since + LINK_PAIR => {
                            r.last.insert(*a, *k);
                        }
                        _ => {}
                    }
                }
            }
            if let Some((actor, a, b, mate)) = line {
                self.road_link(actor, a, b, mate);
                changed = true;
            } else if !r.links.is_empty() && r.on.is_empty() && tick > r.linked + crate::ticks(300.) {
                r.links.clear();
                self.finery_quests.high.clear();
                (r.kind, r.linked) = (0, 0);
                r.last.clear();
                changed = true;
            }
        } else if tick > r.linked + crate::ticks(1.5) {
            r.finale = tick;
            self.activities.figure = Figure { links: r.links.clone(), hour };
            changed = true;
        }
        if changed {
            self.revision += 1;
        }
    }
}

#[cfg(test)]
mod road_tests {
    use super::*;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("road".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn at(r: &Room, a: i32) -> Vector {
        r.physics.bodies[r.players[&a].body].translation() - Vector::from_array(r.map.origin)
    }
    fn speed(r: &Room, a: i32) -> Vector {
        r.physics.bodies[r.players[&a].body].linvel()
    }
    fn press(r: &mut Room, a: i32, direction: [f32; 2], sprint: bool, jump: bool) {
        r.input(a, Input { seq: r.tick as u32 + 1, direction, sprint, jump, ..Default::default() }).unwrap();
    }
    /// Put up there: feet at a place of the map, with the floors under them.
    fn put(r: &mut Room, a: i32, feet: [f32; 3]) {
        let to = r.map.point(feet) + Vector::Y * 0.87;
        r.warp(a, to, None);
        let p = r.players.get_mut(&a).unwrap();
        p.set_doorway(&mut r.physics, true);
        (p.high, p.aloft_now) = (true, true);
        r.physics.colliders[p.collider].set_collision_groups(p.walk_groups());
    }
    fn go(r: &mut Room, a: i32, to: [f32; 2], sprint: bool, near: f32) -> f32 {
        let mut worst = 0f32;
        for _ in 0..crate::ticks(20.) {
            let q = at(r, a);
            let d = [to[0] - q.x, to[1] - q.z];
            let far = d[0].hypot(d[1]);
            if far < near {
                return worst;
            }
            press(r, a, [d[0] / far, d[1] / far], sprint, false);
            r.step();
            if r.players[&a].ground_hold > 0.09 { worst = worst.max((at(r, a) - q).with_y(0.).length()); }
        }
        panic!("stuck on the way to {to:?} at {:?}", at(r, a));
    }
    fn foot(r: &mut Room, a: i32) {
        let [x, y, z, _] = road_plan().road[0];
        let to = r.map.point([x - 0.1, y + 1.1, z + 0.5]);
        r.warp(a, to, None);
        for _ in 0..crate::ticks(1.) {
            r.step();
        }
    }
    /// Lets a guest come down with these keys: how fast, how long, and where they end.
    fn down(r: &mut Room, a: i32, keys: [f32; 2]) -> (f32, f32, Vector) {
        let (mut fast, mut n) = (0f32, 0);
        // (Back onto the road itself is an end too.)
        while !r.players[&a].grounded || r.players[&a].in_doorway() && r.road.shut != 0 {
            press(r, a, keys, keys != [0., 0.], false);
            r.step();
            fast = fast.max(-speed(r, a).y);
            n += 1;
            assert!(n < crate::ticks(40.), "still in the air at {:?} flag {} speed {:?} hold {} off {} open {:?}", at(r, a), r.players[&a].in_doorway(), speed(r, a), r.players[&a].ground_hold, r.players[&a].ground_off, road_plan().open(at(r, a).x, at(r, a).z));
            let (door, q) = (r.library_door.unwrap(), r.physics.bodies[r.players[&a].body].translation());
            assert!(!r.players[&a].in_doorway() || aloft(door, q), "into the library at {:?} {:?}", at(r, a), speed(r, a));
        }
        (fast, n as f32 / TICK_HZ as f32, at(r, a))
    }

    #[test]
    fn the_whole_road_is_walked_from_the_knoll_to_the_hall_and_back_to_the_ground() {
        for sprint in [false, true] {
            let mut r = room(1);
            r.road_ready(1).unwrap();
            r.road.until = ROAD_WAITS;
            foot(&mut r, 1);
            assert!(!r.players[&1].in_doorway());
            let plan = road_plan();
            let (mut worst, mut crossed) = (0f32, false);
            for part in plan.road.split(|q| q[3] == 0.) {
                for q in part.iter().step_by(3).chain(part.last()) {
                    worst = worst.max(go(&mut r, 1, [q[0], q[2]], sprint, 0.35));
                    crossed |= r.players[&1].in_doorway();
                    let feet = at(&r, 1).y - 0.85;
                    if q[1] > 1.5 {
                        assert!((feet - q[1]).abs() < 0.45, "feet {feet} at {q:?}");
                    }
                }
                if part.last() == plan.road.split(|q| q[3] == 0.).next().unwrap().last() {
                    // Under the gap is a small cloud: down, and up again with a jump.
                    let next = plan.road.split(|q| q[3] == 0.).nth(1).unwrap()[2];
                    for i in 0..crate::ticks(6.) {
                        let q = at(&r, 1);
                        let d = [next[0] - q.x, next[2] - q.z];
                        let far = d[0].hypot(d[1]).max(0.01);
                        if far < 0.4 && r.players[&1].grounded {
                            break;
                        }
                        press(&mut r, 1, [d[0] / far, d[1] / far], sprint, i % 40 == 20);
                        r.step();
                    }
                }
            }
            assert!(crossed && r.players[&1].in_doorway());
            assert!(worst < 0.14, "a step of {worst}");
            assert_eq!(r.envelope_trips, [0, 0]);
            let hall = plan.pads[1];
            go(&mut r, 1, [hall[0], hall[2]], sprint, 0.4);
            assert!((at(&r, 1).y - 0.85 - hall[1]).abs() < 0.05, "{:?}", at(&r, 1));
            println!("sprint {sprint}: longest step {worst}");
        }
    }

    #[test]
    fn a_fall_from_anywhere_ends_softly_on_open_ground() {
        let plan = road_plan();
        let (mut fastest, mut longest) = (0f32, 0f32);
        let mut starts: Vec<[f32; 3]> = plan.road.iter().filter(|q| q[3] > 0.).step_by(9).map(|q| [q[0], q[1], q[2]]).collect();
        starts.extend(plan.pads.iter().map(|q| [q[0], q[1], q[2]]));
        for (i, s) in starts.iter().enumerate() {
            for keys in [[0., 0.], [1., 0.], [-0.7, 0.7], [0., -1.]] {
                let mut r = room(1);
                // Beside the road, as after a jump off it.
                put(&mut r, 1, *s);
                let (x, z) = if i % 2 == 0 { (3., 1.) } else { (-3., -1.) };
                let k = if plan.pads.iter().any(|p| (p[0] - s[0]).hypot(p[2] - s[2]) < 0.1) { 3.2 } else { 1. };
                let to = r.map.point([s[0] + x * k, s[1] + 1.2, s[2] + z * k]);
                r.physics.bodies[r.players[&1].body].set_translation(to, true);
                let (fast, long, end) = down(&mut r, 1, keys);
                fastest = fastest.max(fast);
                longest = longest.max(long);
                if r.players[&1].in_doorway() || end.y > 25. { continue; }
                let feet = end.y - r.players[&1].half();
                assert!((-0.5..2.4).contains(&feet), "from {s:?} with {keys:?} onto {end:?}");
                assert!(end.x > -44. && end.x < 47. && end.z > -68.5 && end.z < 31., "at the edge: {end:?}");
                let rail = r.map.express_path.iter().map(|p| (p[0] - end.x).hypot(p[2] - end.z)).fold(99f32, f32::min);
                assert!(rail > 1.6, "on the rails: {end:?} from {s:?} with {keys:?}");
            }
        }
        println!("fastest {fastest} longest {longest} falls {}", starts.len() * 4);
        assert!(fastest <= GLIDE + 0.45, "{fastest}");
    }

    #[test]
    fn nobody_walks_off_the_side_but_a_jump_goes_over_it() {
        let mut r = room(1);
        let q = road_plan().road[60];
        let next = road_plan().road[61];
        put(&mut r, 1, [q[0], q[1], q[2]]);
        let l = (next[0] - q[0]).hypot(next[2] - q[2]);
        let out = [(next[2] - q[2]) / l, -(next[0] - q[0]) / l];
        for _ in 0..crate::ticks(3.) {
            press(&mut r, 1, out, true, false);
            r.step();
        }
        assert!(r.players[&1].grounded && at(&r, 1).y > 4., "{:?}", at(&r, 1));
        let mut over = false;
        for i in 0..crate::ticks(1.5) {
            press(&mut r, 1, out, true, i == 0);
            r.step();
            let q = at(&r, 1);
            over |= r.players[&1].gliding && road_plan().room([q.x, q.y - 0.85, q.z]).is_none_or(|b| b.0 < 0.);
        }
        assert!(over);
    }

    #[test]
    fn a_strike_in_the_flare_opens_it_and_only_for_who_can_see_it() {
        let mut r = room(2);
        r.road_ready(1).unwrap();
        foot(&mut r, 1);
        let q = road_plan().road[12];
        go(&mut r, 1, [q[0], q[2]], false, 0.5);
        assert!(!r.players[&1].in_doorway() && at(&r, 1).y < 2.2, "closed: {:?}", at(&r, 1));
        let bell = r.map.props.iter().position(|p| p.kind == "bell").unwrap();
        let mut strike = |r: &mut Room, flare: bool| {
            while (r.tick % FLARE_EVERY < FLARE) != flare || r.tick % FLARE_EVERY > FLARE_EVERY - 200 {
                r.step();
            }
            for _ in 0..350 { r.step(); }
            let was = r.road.struck;
            let axis = Rotation::from_array(r.map.props[bell].rotation) * Vector::X;
            for _ in 0..25 {
                r.physics.bodies[r.props[bell].body].set_angvel(axis * 2., true);
                r.step();
            }
            assert!(r.road.struck > was, "not struck");
        };
        strike(&mut r, false);
        assert_eq!(r.road.until, 0);
        strike(&mut r, true);
        assert!(r.road.until > r.tick);
        for a in 1..=2 {
            foot(&mut r, a);
            for i in [3, 8, 14] {
                let q = road_plan().road[i];
                if a == 1 { go(&mut r, a, [q[0], q[2]], false, 0.5); }
            }
        }
        assert!(r.players[&1].in_doorway() && !r.players[&2].in_doorway(), "{:?} {:?} {} {}", at(&r, 1), at(&r, 2), r.players[&1].in_doorway(), r.road.shut);
        // And back down the way they came.
        let q = road_plan().road[0];
        go(&mut r, 1, [q[0] - 0.1, q[2] + 0.7], false, 0.3);
        assert!(!r.players[&1].in_doorway() && r.players[&1].grounded);
    }

    #[test]
    fn a_game_brings_everybody_down() {
        let mut r = room(3);
        let hall = road_plan().pads[1];
        put(&mut r, 1, [hall[0], hall[1], hall[2]]);
        r.road_ready(3).unwrap();
        r.leave(3).unwrap();
        assert!(!r.road.ready.contains(&3), "whoever comes next under this number has to ask again");
        r.quest.party.open("hide", 300, r.tick).unwrap();
        r.step();
        for _ in 0..10 { r.step(); }
        assert!(r.road.shut != 0);
        let (fast, long, end) = down(&mut r, 1, [0., 0.]);
        println!("down in {long} s at {fast} m/s to {end:?}");
        assert!(end.y < 3. && !r.players[&1].in_doorway() && fast < 4.5);
    }

    fn stand(r: &mut Room, a: i32, star: usize, seconds: f64) {
        let (hall, s) = (road_plan().pads[1], road_plan().stars[star]);
        put(r, a, [hall[0] + s[0], hall[1], hall[2] + s[1]]);
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }

    #[test]
    fn aiming_at_another_guest_does_not_spend_their_turn() {
        let mut r = room(2);
        stand(&mut r, 1, 0, 0.7);
        stand(&mut r, 2, 1, 0.7);
        r.road_weave(1, 1).unwrap();
        assert_eq!(r.snapshot()["properties"][ROAD_SPENT], json!([1]));
        r.road_weave(2, 14).unwrap();
        assert_eq!(r.snapshot()["properties"][ROAD_SPENT], json!([1, 2]));
        stand(&mut r, 1, 3, 0.7);
        assert_eq!(r.snapshot()["properties"][ROAD_SPENT], json!([2]));
    }

    #[test]
    fn aiming_picks_a_partner_star_once_per_step_and_raises_the_figure() {
        let mut r = room(2);
        let weave = |r: &mut Room, actor, n| r.action(actor, Action::Property { key: ROAD_WEAVE.into(), expected: Value::Null, value: json!(n) });
        stand(&mut r, 1, 0, 0.15);
        assert!(weave(&mut r, 1, 1).is_err());
        stand(&mut r, 1, 0, 0.7);
        for n in [-1, 0, 15, 144] {
            assert!(weave(&mut r, 1, n).is_err());
        }
        assert!(weave(&mut r, 2, 1).is_err());
        weave(&mut r, 1, 1).unwrap();
        assert!(weave(&mut r, 1, 2).is_err());
        for i in 1..7 {
            stand(&mut r, 1, i, 0.7);
            assert!(weave(&mut r, 1, (i * 13 - 1) as i32).is_err());
            weave(&mut r, 1, (i * 13 + 1) as i32).unwrap();
        }
        let person = r.players[&1].finery_identity.unwrap();
        assert_eq!(r.finery_quests.high[&person], 127);
        stand(&mut r, 1, 7, 2.);
        assert!(weave(&mut r, 1, 92).is_err());
        assert_eq!(r.activities.figure.links.len(), 7);
    }

    #[test]
    fn a_reused_number_does_not_join_a_strangers_stars() {
        let mut r = room(2);
        stand(&mut r, 1, 0, 2.);
        assert_eq!(r.road.last.get(&1), Some(&0));
        r.leave(1).unwrap();
        r.join_fixture(1, "new arrival".into()).unwrap();
        assert_eq!(r.snapshot()["properties"][ROAD_KEY][7], 0, "the vacated star is dark");
        stand(&mut r, 1, 1, 5.5);
        assert!(r.road.links.is_empty(), "the new arrival has stood on only one star");
        stand(&mut r, 2, 2, 2.);
        assert_eq!(r.road.links.len(), 1);
        assert_eq!(r.road.links[0][..2], [1, 2]);
    }

    #[test]
    fn four_guests_keep_completed_links_but_not_a_departing_guests_star() {
        let mut r = room(3);
        r.set_role(3, StageRole::Host).unwrap();
        stand(&mut r, 1, 0, 0.1);
        stand(&mut r, 2, 1, 2.);
        assert_eq!(r.road.links.len(), 1);
        r.join_fixture(4, "late".into()).unwrap();
        stand(&mut r, 4, 2, 0.1);
        stand(&mut r, 1, 3, 1.2);
        r.kick(3, 1, "test").unwrap();
        stand(&mut r, 3, 4, 0.7);
        assert_eq!(r.road.links.len(), 1, "no line to a guest being removed");
        r.leave(1).unwrap();
        r.join_fixture(1, "new arrival".into()).unwrap();
        stand(&mut r, 1, 3, 0.6);
        assert_eq!(r.road.links.len(), 1, "the new arrival starts their own wait");
        stand(&mut r, 2, 5, 0.8);
        assert_eq!(r.road.links[1][..2], [2, 4]);
        r.leave(4).unwrap();
        r.join_fixture(9, "late".into()).unwrap();
        assert_eq!(r.finery_progress(&r.players[&9])[3], 1, "same name keeps a completed link");
        assert_eq!(r.finery_progress(&r.players[&1])[3], 0, "reused actor inherits nothing");
        assert!(!r.road.last.contains_key(&9));
        assert_eq!(r.road.links.len(), 2);
        assert_eq!(r.snapshot()["properties"][ROAD_KEY][7], (1 << 3) | (1 << 4) | (1 << 5));
    }

    #[test]
    fn a_figure_is_made_by_two_or_more_slowly_by_one_and_kept_without_names() {
        let mut r = room(2);
        for k in 0..LINKS {
            stand(&mut r, 2, k + 1, 0.1);
            stand(&mut r, 1, k, 2.2);
            assert_eq!(r.road.links.len(), k + 1, "{:?}", r.road.links);
        }
        for _ in 0..crate::ticks(2.) { r.step(); }
        for actor in 1..=2 {
            assert!(r.finery_quest_ready(actor, 3));
            assert_eq!(r.finery_progress(&r.players[&actor])[3], 2);
        }
        assert!(r.road.finale != 0 && r.road.kind == 2 && r.activities.figure.links.len() == LINKS);
        let kept = serde_json::to_string(&r.activities.estate()).unwrap();
        assert!(kept.contains("figure") && !kept.contains("guest-"));
        let mut later = room(1);
        later.activities.set_estate(serde_json::from_str(&kept).unwrap());
        assert_eq!(later.activities.figure, r.activities.figure);
        later.activities.figure.hour -= FIGURE_HOURS + 1;
        for _ in 0..10 { later.step(); }
        assert!(later.activities.figure.links.is_empty());
        assert!(!serde_json::to_string(&room(1).activities.estate()).unwrap().contains("figure"));

        let mut r = room(1);
        stand(&mut r, 1, 0, 2.);
        for k in 1..=LINKS {
            stand(&mut r, 1, k, 3.);
            assert_eq!(r.road.links.len(), k - 1);
            for _ in 0..crate::ticks(2.5) { r.step(); }
            assert_eq!(r.road.links.len(), k);
        }
        for _ in 0..crate::ticks(2.) { r.step(); }
        assert!(r.road.finale != 0 && r.road.kind == 1);
    }

    #[test]
    fn the_estate_and_everything_under_it_stay_as_they_were() {
        let mut r = room(2);
        // Nobody without the flag meets the road, and the wire has room for the highest place on it.
        let q = road_plan().road[80];
        r.warp(1, r.map.point([q[0], q[1] + 2., q[2]]), None);
        for _ in 0..crate::ticks(3.) { r.step(); }
        assert!(at(&r, 1).y < 4.);
        assert!(road_plan().road.iter().all(|q| q.iter().all(|v| v.abs() < 250.)));
        put(&mut r, 2, [q[0], q[1], q[2]]);
        for _ in 0..20 { r.step(); }
        let door = r.library_door.unwrap();
        let body = r.physics.bodies[r.players[&2].body].translation();
        assert!(r.players[&2].aloft(Some(door), body) && !r.players[&2].under_ice(Some(door), body) && r.beyond(body));
        let thrown = r.action(2, Action::FestiveUse { kind: 0, mode: None, prop: None, slot: None });
        assert_eq!(thrown.unwrap_err(), "out_of_reach");
        // Gone in the middle of the air: they come back as everybody arrives, and nothing of them is left up there.
        r.join_fixture(3, "guest-3".into()).unwrap();
        put(&mut r, 3, [q[0], q[1] + 6., q[2] + 5.]);
        for _ in 0..10 { r.step(); }
        r.leave(3).unwrap();
        r.join_fixture(3, "guest-3".into()).unwrap();
        for _ in 0..10 { r.step(); }
        assert!(!r.players[&3].in_doorway() && !r.players[&3].gliding && at(&r, 3).y < 3.);
        r.quest_to_hall(2);
        for _ in 0..20 { r.step(); }
        let p = &r.players[&2];
        assert!(!p.in_doorway() && !p.aloft_now && !p.gliding && r.physics.colliders[p.collider].collision_groups() == door_groups(false));
    }
}
