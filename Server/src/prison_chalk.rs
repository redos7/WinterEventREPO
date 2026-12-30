// The slate in the prison mine: what people draw on it with chalk, and wipe off with a wet rag.
//
// Drawings are not part of the room's state, which everybody gets: there stands only how often the slate has changed
// (`chalk`, no `revision` for it). Whoever has it before their eyes asks for what is new (JailWork::Slate). The transport hands
// one player alone nothing but the reason of a refusal, so that is what the answer is: "slate:...". Nothing new is no answer.
//
// Places are counted in units of 2 mm from the lower left corner as one looks at it. Nothing old ever goes to make room: a line
// too many is refused.

const SLATE_UNIT: f32 = 0.002;
/// Points of one line; a longer stroke goes on in the next. A line that grows is told whole each time.
const LINE_POINTS: usize = 64;
const SLATE_POINTS: usize = 8000;
const SLATE_LINES: usize = 600;
const CHALK_EACH: usize = 3000;
const CHALK_PACE: f32 = 120.;
const CHALK_BURST: f32 = 300.;
const CHALK_COLOURS: u8 = 3;
/// What a wiping hand is told as, beside the colours.
const RAG: u8 = 3;
/// With a line's colour: it was there before (the rag has left it, or a save), nobody is just drawing it.
const PIECE: u8 = 128;
const RAG_REACH: f32 = 28.;
const SLATE_REACH: f32 = 2.6;
/// Lines that are gone and by whom is missed: so many are remembered, older askers get everything anew.
const SLATE_GONE: usize = 900;
/// Somebody is drawing until so long after their last stroke.
const CHALK_BUSY: f64 = 1.2;
/// Everything anew at most so often for one player.
const SLATE_WHOLE: f64 = 1.5;
/// The side file is written so long after the last stroke, and at the latest so long after the first.
const SLATE_SETTLES: f64 = 4.;
const SLATE_SAVED: f64 = 20.;

#[derive(Deserialize)]
struct DuoPlan {
    slate: SlatePlan,
    /// Where the five big things stand or hang (prison_wedge.rs).
    big: [[f32; 3]; BIGS as usize],
}
/// It stands on the floor at `at` (x, z); whoever looks at it straight looks along `yaw`. The writing surface is so far ahead.
#[derive(Deserialize)]
struct SlatePlan {
    at: [f32; 2],
    yaw: f32,
    ahead: f32,
    wide: f32,
    low: f32,
    high: f32,
    solid: [f32; 3],
}
fn duo_plan() -> &'static DuoPlan {
    static PLAN: std::sync::OnceLock<DuoPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/prison_duo.json")).expect("invalid prison duo"))
}
impl SlatePlan {
    fn size(&self) -> [i16; 2] {
        [(self.wide / SLATE_UNIT).round() as i16, ((self.high - self.low) / SLATE_UNIT).round() as i16]
    }
    /// The slate as a box in the mine.
    fn solid(&self, centre: Vector) -> Collider {
        let [w, h, d] = self.solid;
        ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
            .position(Pose::from_parts(centre + Vector::new(self.at[0], h * 0.5, self.at[1]), Rotation::from_rotation_y(self.yaw.to_radians())))
            .collision_groups(door_groups(false))
            .friction(0.7)
            .build()
    }
}

type Spot = [i16; 2];
#[derive(Clone, Debug, PartialEq)]
struct ChalkLine {
    id: u32,
    /// Whose, of `Slate::names`; which stroke of theirs since they came in.
    by: u8,
    stroke: u32,
    colour: u8,
    /// The slate's count when it last changed.
    changed: u32,
    points: Vec<Spot>,
}
#[derive(Clone, Copy, Debug)]
struct Drawing { tool: u8, at: Spot, tick: u64, stroke: u32, taken: u32 }
#[derive(Default)]
struct Slate {
    lines: Vec<ChalkLine>,
    names: Vec<String>,
    /// How often it has changed; every line that changes gets a number of its own.
    count: u32,
    ids: u32,
    gone: std::collections::VecDeque<(u32, u32)>,
    /// Whoever last asked before this count has missed something that is forgotten.
    floor: u32,
    drawing: BTreeMap<i32, Drawing>,
    ink: BTreeMap<i32, (f32, u64)>,
    whole: BTreeMap<i32, u64>,
    /// For the side file: what is in it, since when it is behind, and when somebody last drew.
    saved: u32,
    behind: u64,
    last: u64,
    edits: u64,
}
/// Kept in the ledger's side file with the mine: who drew, and the lines as they travel.
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedSlate {
    #[serde(default)]
    pub names: Vec<String>,
    #[serde(default)]
    pub lines: String,
}

fn text64(data: &[u8]) -> String {
    const ABC: &[u8] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut out = String::with_capacity(data.len().div_ceil(3) * 4);
    for s in data.chunks(3) {
        let n = u32::from_be_bytes([0, s[0], *s.get(1).unwrap_or(&0), *s.get(2).unwrap_or(&0)]);
        for i in 0..4 {
            out.push(if i > s.len() { '=' } else { ABC[((n >> (18 - 6 * i)) & 63) as usize] as char });
        }
    }
    out
}
/// The first point whole (twelve bits each way), the others as steps from the one before.
fn spots_put(points: &[Spot], out: &mut Vec<u8>) {
    let Some(first) = points.first() else { return };
    let whole = (first[0] as u32) << 12 | first[1] as u32;
    out.extend_from_slice(&whole.to_be_bytes()[1..]);
    for p in points.windows(2) {
        out.extend([(p[1][0] - p[0][0]) as i8 as u8, (p[1][1] - p[0][1]) as i8 as u8]);
    }
}
fn spots_get(data: &[u8], count: usize) -> Option<Vec<Spot>> {
    if count == 0 || data.len() != 1 + 2 * count {
        return None;
    }
    let [wide, high] = duo_plan().slate.size();
    let whole = u32::from_be_bytes([0, data[0], data[1], data[2]]);
    let mut at = [(whole >> 12) as i16, (whole & 4095) as i16];
    let mut out = Vec::with_capacity(count);
    let on = |p: Spot| (0..=wide).contains(&p[0]) && (0..=high).contains(&p[1]);
    out.push(at);
    for step in data[3..].chunks(2) {
        at = [at[0] + step[0] as i8 as i16, at[1] + step[1] as i8 as i16];
        out.push(at);
    }
    out.iter().all(|p| on(*p)).then_some(out)
}
/// What somebody's game sends: points in text.
fn spots_told(text: &str) -> Option<Vec<Spot>> {
    if text.is_empty() || text.len() > 4 * (1 + 2 * LINE_POINTS).div_ceil(3) || text.len() % 4 != 0 {
        return None;
    }
    let data = photo_archive::decode(text.as_bytes())?;
    spots_get(&data, (data.len().max(1) - 1) / 2)
}
impl ChalkLine {
    /// Nine bytes and two for every further point.
    fn put(&self, was_there: bool, out: &mut Vec<u8>) {
        out.extend_from_slice(&self.id.to_be_bytes()[1..]);
        out.extend([self.by, self.colour | if was_there || self.stroke == 0 { PIECE } else { 0 }, self.points.len() as u8]);
        spots_put(&self.points, out);
    }
}

/// How far a point is from a stretch.
fn off_stretch(p: [f32; 2], a: Spot, b: Spot) -> f32 {
    let (ax, ay, bx, by) = (a[0] as f32, a[1] as f32, b[0] as f32, b[1] as f32);
    let (dx, dy) = (bx - ax, by - ay);
    let long = dx * dx + dy * dy;
    let k = if long > 0. { (((p[0] - ax) * dx + (p[1] - ay) * dy) / long).clamp(0., 1.) } else { 0. };
    (p[0] - ax - dx * k).hypot(p[1] - ay - dy * k)
}
/// What is left of a line after the rag has gone along `way`; none if it was not touched.
fn wiped(line: &[Spot], way: &[Spot]) -> Option<Vec<Vec<Spot>>> {
    let near = |p: [f32; 2]| match way {
        [only] => off_stretch(p, *only, *only) < RAG_REACH,
        _ => way.windows(2).any(|w| off_stretch(p, w[0], w[1]) < RAG_REACH),
    };
    let edges = |s: &[Spot], k: usize| (s.iter().map(|p| p[k]).min().unwrap_or(0) as f32, s.iter().map(|p| p[k]).max().unwrap_or(0) as f32);
    for k in 0..2 {
        let (a, b) = (edges(line, k), edges(way, k));
        if a.1 < b.0 - RAG_REACH || a.0 > b.1 + RAG_REACH {
            return None;
        }
    }
    // Points between the points, so that a long straight stretch is cut where the rag crosses it.
    let mut fine: Vec<(Spot, bool)> = vec![(line[0], true)];
    for w in line.windows(2) {
        let (dx, dy) = ((w[1][0] - w[0][0]) as f32, (w[1][1] - w[0][1]) as f32);
        let steps = (dx.hypot(dy) / 8.).ceil().max(1.) as i32;
        for i in 1..=steps {
            let k = i as f32 / steps as f32;
            fine.push(([w[0][0] + (dx * k).round() as i16, w[0][1] + (dy * k).round() as i16], i == steps));
        }
    }
    let keep: Vec<bool> = fine.iter().map(|(p, _)| !near([p[0] as f32, p[1] as f32])).collect();
    if keep.iter().all(|k| *k) {
        return None;
    }
    let mut left: Vec<Vec<Spot>> = Vec::new();
    for (i, (p, own)) in fine.iter().enumerate() {
        if !keep[i] {
            continue;
        }
        let begins = i == 0 || !keep[i - 1];
        let ends = i + 1 == fine.len() || !keep[i + 1];
        if begins {
            left.push(vec![*p]);
        } else if *own || ends {
            left.last_mut().unwrap().push(*p);
        }
    }
    // A crumb of a line is no line.
    left.retain(|l| l.len() > 1);
    Some(left)
}

impl Slate {
    fn points(&self) -> usize {
        self.lines.iter().map(|l| l.points.len()).sum()
    }
    fn used(&self, by: u8) -> usize {
        self.lines.iter().filter(|l| l.by == by).map(|l| l.points.len()).sum()
    }
    fn of(&self, name: &str) -> Option<u8> {
        let key = kick_key(name);
        self.names.iter().position(|n| kick_key(n) == key).map(|i| i as u8)
    }
    /// How many more points this one has chalk for.
    fn left(&self, name: &str) -> usize {
        let own = self.of(name).map_or(0, |by| self.used(by));
        CHALK_EACH.saturating_sub(own).min(SLATE_POINTS.saturating_sub(self.points()))
    }
    fn next(&mut self) -> u32 {
        self.count += 1;
        self.count
    }
    fn line_gone(&mut self, id: u32) {
        let count = self.next();
        self.gone.push_back((count, id));
        if self.gone.len() > SLATE_GONE {
            self.floor = self.gone.pop_front().unwrap().0;
        }
    }
    fn line_new(&mut self, by: u8, stroke: u32, colour: u8, points: Vec<Spot>) {
        self.ids += 1;
        let (id, changed) = (self.ids, self.next());
        self.lines.push(ChalkLine { id, by, stroke, colour, changed, points });
    }
    /// The points go on where that stroke ended, or begin one.
    fn draw(&mut self, name: &str, stroke: u32, colour: u8, points: &[Spot]) -> Result<()> {
        if self.left(name) < points.len() {
            return Err("chalk_used_up".into());
        }
        let by = match self.of(name) {
            Some(by) => by,
            None => {
                self.names_pruned();
                if self.names.len() > 200 {
                    return Err("chalk_used_up".into());
                }
                self.names.push(name.chars().take(64).collect());
                self.names.len() as u8 - 1
            }
        };
        let last = self.lines.iter().rposition(|l| l.by == by && l.stroke == stroke && l.colour == colour);
        // Its first point is the last one of what came before.
        let goes_on = last.filter(|i| stroke > 0 && self.lines[*i].points.last() == points.first());
        let begins = goes_on.is_none_or(|i| self.lines[i].points.len() + points.len() - 1 > LINE_POINTS);
        if begins && self.lines.len() >= SLATE_LINES {
            return Err("chalk_used_up".into());
        }
        let Some(i) = goes_on else {
            self.line_new(by, stroke, colour, points.to_vec());
            return Ok(());
        };
        let room = LINE_POINTS - self.lines[i].points.len();
        let rest = &points[1..];
        let (here, beyond) = rest.split_at(room.min(rest.len()));
        if !here.is_empty() {
            let changed = self.next();
            let line = &mut self.lines[i];
            line.points.extend_from_slice(here);
            line.changed = changed;
        }
        if !beyond.is_empty() {
            let mut next = vec![*self.lines[i].points.last().unwrap()];
            next.extend_from_slice(beyond);
            self.line_new(by, stroke, colour, next);
        }
        Ok(())
    }
    fn wipe(&mut self, way: &[Spot]) -> usize {
        let mut touched = 0;
        for i in (0..self.lines.len()).rev() {
            let Some(left) = wiped(&self.lines[i].points, way) else { continue };
            touched += 1;
            let old = self.lines.remove(i);
            self.line_gone(old.id);
            // (Stroke 0: nobody draws on at the end of a piece.)
            for piece in left {
                for part in 0..piece.len().div_ceil(LINE_POINTS - 1) {
                    let from = part * (LINE_POINTS - 1);
                    let points = piece[from..(from + LINE_POINTS).min(piece.len())].to_vec();
                    if points.len() > 1 && self.lines.len() < SLATE_LINES {
                        self.line_new(old.by, 0, old.colour, points);
                    }
                }
            }
        }
        touched
    }
    fn clean(&mut self) {
        self.lines.clear();
        self.names.clear();
        self.gone.clear();
        self.floor = self.next();
    }
    /// A name stays only while something of theirs is there.
    fn names_pruned(&mut self) {
        let used: std::collections::BTreeSet<u8> = self.lines.iter().map(|l| l.by).collect();
        if used.len() == self.names.len() {
            return;
        }
        let kept: Vec<u8> = (0..self.names.len() as u8).filter(|i| used.contains(i)).collect();
        self.names = kept.iter().map(|i| self.names[*i as usize].clone()).collect();
        for line in &mut self.lines {
            line.by = kept.iter().position(|k| *k == line.by).unwrap() as u8;
        }
    }
    fn who(&self) -> Vec<&str> {
        self.names.iter().enumerate().filter(|(i, _)| self.lines.iter().any(|l| l.by as usize == *i)).map(|(_, n)| n.as_str()).collect()
    }
    /// What is new since `have`: "count:whole:left:whose:stroke:taken:hands:gone:lines", the last three in base 64. `whose` is
    /// the asker's own number among those who drew, `taken` how many points of their last stroke have arrived.
    fn answer(&self, have: u32, tick: u64, asker: i32, name: &str) -> (String, bool) {
        let whole = have == 0 || have < self.floor || have > self.count;
        let mut lines = Vec::new();
        for l in self.lines.iter().filter(|l| whole || l.changed > have) {
            l.put(whole, &mut lines);
        }
        let mut gone = Vec::new();
        for (_, id) in self.gone.iter().filter(|g| !whole && g.0 > have) {
            gone.extend_from_slice(&id.to_be_bytes()[1..]);
        }
        let mut hands = Vec::new();
        for (actor, d) in self.drawing.iter().filter(|(a, d)| **a != asker && tick < d.tick + span(CHALK_BUSY)) {
            hands.extend_from_slice(&(*actor as u32).to_be_bytes());
            hands.push(d.tool);
            hands.extend_from_slice(&((d.at[0] as u32) << 12 | d.at[1] as u32).to_be_bytes()[1..]);
        }
        let own = self.drawing.get(&asker).map_or((0, 0), |d| (d.stroke, d.taken));
        let whose = self.of(name).map_or(-1, |by| by as i32);
        let text = format!("slate:{}:{}:{}:{whose}:{}:{}:{}:{}:{}", self.count, whole as u8, self.left(name), own.0, own.1, text64(&hands), text64(&gone), text64(&lines));
        (text, whole)
    }
    fn saved(&self) -> Option<SavedSlate> {
        if self.lines.is_empty() {
            return None;
        }
        let mut lines = Vec::new();
        self.lines.iter().for_each(|l| l.put(true, &mut lines));
        Some(SavedSlate { names: self.names.clone(), lines: text64(&lines) })
    }
    /// Whatever of a save is not sound is left out.
    fn restore(&mut self, saved: SavedSlate) {
        *self = Slate { names: saved.names.into_iter().take(201).map(|n| n.chars().take(64).collect()).collect(), ..Default::default() };
        let data = photo_archive::decode(saved.lines.as_bytes()).unwrap_or_default();
        let (mut i, mut points) = (0, 0);
        while i + 9 <= data.len() && self.lines.len() < SLATE_LINES {
            let (by, colour, count) = (data[i + 3], data[i + 4] & !PIECE, data[i + 5] as usize);
            let end = i + 7 + 2 * count;
            if count == 0 || count > LINE_POINTS || end > data.len() {
                break;
            }
            points += count;
            if let Some(spots) = spots_get(&data[i + 6..end], count).filter(|_| (by as usize) < self.names.len() && colour < CHALK_COLOURS && points <= SLATE_POINTS) {
                self.line_new(by, 0, colour, spots);
            }
            i = end;
        }
        self.saved = self.count;
    }
}

impl Room {
    /// In front of the slate, near enough to reach it.
    fn slate_near(&self, actor: i32) -> bool {
        let (Some(p), s) = (self.players.get(&actor), &duo_plan().slate) else { return false };
        let eye = self.eye(p) - self.map.point(PRISON_AT);
        let (sin, cos) = s.yaw.to_radians().sin_cos();
        let off = [eye.x - s.at[0], eye.z - s.at[1]];
        let (before, side) = (-(off[0] * sin + off[1] * cos) - s.ahead, off[0] * cos - off[1] * sin);
        p.mine && before > 0. && before < SLATE_REACH && side.abs() < s.wide * 0.5 + 1.2
    }
    /// Whoever may see the drawings: everybody in the mine or at its bars, hosts, and all while the operator's camera is there.
    fn slate_shown(&self, actor: i32) -> bool {
        self.players.get(&actor).is_some_and(|p| p.mine || p.role.kind == StageRole::Host) || self.players.get(&self.broadcast).is_some_and(|p| p.mine)
    }
    fn slate_work(&mut self, actor: i32, k: JailWork) -> Result<()> {
        let tick = self.tick;
        let name = self.players.get(&actor).ok_or("not_joined")?.name.clone();
        match k {
            JailWork::Slate { have, who } => {
                if !self.slate_shown(actor) {
                    return Err("out_of_reach".into());
                }
                let slate = &mut self.jail.slate;
                if who {
                    if self.players[&actor].role.kind != StageRole::Host {
                        return Err("host_required".into());
                    }
                    return Err(format!("slatewho:{}:{}", slate.count, json!(slate.who())));
                }
                if have == slate.count {
                    return Ok(());
                }
                if (have == 0 || have < slate.floor || have > slate.count) && slate.whole.get(&actor).is_some_and(|t| tick < t + span(SLATE_WHOLE)) {
                    return Err("too_soon".into());
                }
                let (text, whole) = slate.answer(have, tick, actor, &name);
                if whole {
                    slate.whole.insert(actor, tick);
                }
                Err(text)
            }
            JailWork::Chalk { stroke, colour, at } => {
                let points = self.slate_hand(actor, &at)?;
                if colour >= CHALK_COLOURS {
                    return Err("invalid_mark".into());
                }
                self.slate_paid(actor, points.len())?;
                let slate = &mut self.jail.slate;
                slate.draw(&name, stroke, colour, &points)?;
                let before = slate.drawing.get(&actor).filter(|d| d.stroke == stroke).map_or(0, |d| d.taken);
                let taken = before + points.len() as u32 - (before > 0) as u32;
                slate.drawing.insert(actor, Drawing { tool: colour, at: *points.last().unwrap(), tick, stroke, taken });
                self.slate_changed();
                Ok(())
            }
            JailWork::Rag { at } => {
                let way = self.slate_hand(actor, &at)?;
                self.slate_paid(actor, way.len())?;
                let slate = &mut self.jail.slate;
                slate.wipe(&way);
                slate.next();
                let own = slate.drawing.get(&actor).map_or((0, 0), |d| (d.stroke, d.taken));
                slate.drawing.insert(actor, Drawing { tool: RAG, at: *way.last().unwrap(), tick, stroke: own.0, taken: own.1 });
                self.slate_changed();
                Ok(())
            }
            _ => Err("invalid_mark".into()),
        }
    }
    fn slate_hand(&self, actor: i32, at: &str) -> Result<Vec<Spot>> {
        if !self.is_jailed(actor) {
            return Err("not_jailed".into());
        }
        if !self.slate_near(actor) {
            return Err("out_of_reach".into());
        }
        if self.players[&actor].grab.is_some() {
            return Err("hands_full".into());
        }
        spots_told(at).ok_or("invalid_mark".into())
    }
    fn slate_paid(&mut self, actor: i32, points: usize) -> Result<()> {
        let tick = self.tick;
        let ink = self.jail.slate.ink.entry(actor).or_insert((CHALK_BURST, tick));
        ink.0 = (ink.0 + (tick - ink.1) as f32 * CHALK_PACE / crate::ticks(1.) as f32).min(CHALK_BURST);
        ink.1 = tick;
        if ink.0 < points as f32 {
            return Err("too_soon".into());
        }
        ink.0 -= points as f32;
        Ok(())
    }
    fn slate_changed(&mut self) {
        let tick = self.tick;
        let slate = &mut self.jail.slate;
        if slate.behind == 0 {
            slate.behind = tick;
        }
        slate.last = tick;
        self.jail.work.worked = tick;
    }
    /// The host takes it all off.
    fn slate_wipe(&mut self, by: i32) -> Result<()> {
        if self.players.get(&by).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        self.jail.slate.clean();
        self.slate_changed();
        Ok(())
    }
    fn slate_step(&mut self) {
        let tick = self.tick;
        let slate = &mut self.jail.slate;
        if slate.behind > 0 && (tick > slate.last + span(SLATE_SETTLES) || tick > slate.behind + span(SLATE_SAVED)) {
            slate.behind = 0;
            if slate.saved != slate.count {
                slate.saved = slate.count;
                slate.edits += 1;
            }
        }
        if !slate.drawing.is_empty() {
            let players = &self.players;
            slate.drawing.retain(|a, _| players.contains_key(a));
            slate.ink.retain(|a, _| players.contains_key(a));
            slate.whole.retain(|a, _| players.contains_key(a));
        }
    }
    fn slate_put(&self, state: &mut Value) {
        state["implemented"].as_array_mut().unwrap().push(json!("jail_chalk"));
        state["chalk"] = json!(self.jail.slate.count);
    }
}
