// The quest evening: teams, sealed rooms reached only by teleport, puzzles the
// server judges, and the commands the host runs it with.
//
// The wing is authored far outside the estate. Nothing connects the two: a
// player is in one region or the other, is clamped to that region's bounds,
// and changes region only through `warp`. Rooms are closed boxes, so there are
// no doors to open; a team is placed inside and taken out again.
//
// Authority: every quest command comes from a player whose role is Host (the
// role itself is assigned from the trusted admin panel). Players only press
// buttons in the room their team is running. Puzzle answers are random per
// run and are part of the public snapshot: the audience watches on the
// projector anyway, and a copied method is not a copied answer.

pub const MAX_TEAMS: usize = 8;
const QUEST_GOAL: u8 = 12;
const BUTTON_REACH: f32 = 2.2;
/// How hard the evening is. The host sets it between rooms; a room keeps the level it was started at.
/// Normal is the rooms as authored. Each puzzle scales its own parameters (see `quest_start` and
/// QUEST.md): easy gives more time, an earlier hint, shorter codes and forgives a slip (a mistake is
/// counted but what was done stays done); hard gives less time, no hint unless the host gives one,
/// longer codes and tighter tolerances, and every mistake takes `FINE` seconds off the clock.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum Difficulty {
    Easy,
    #[default]
    Normal,
    Hard,
}
impl Difficulty {
    fn is_normal(&self) -> bool {
        *self == Difficulty::Normal
    }
    fn name(self) -> &'static str {
        match self {
            Difficulty::Easy => "easy",
            Difficulty::Normal => "normal",
            Difficulty::Hard => "hard",
        }
    }
    /// The room's time at this level: half as long again, as authored, or three quarters.
    fn limit(self, authored: u32) -> u32 {
        match self {
            Difficulty::Easy => (authored * 3 / 2 + 5) / 10 * 10,
            Difficulty::Normal => authored,
            Difficulty::Hard => ((authored * 3 / 4 + 2) / 5 * 5).max(30),
        }
    }
    /// When the hint shows by itself: at half the authored time, as authored, or never (the host can still give it).
    fn hint_after(self, authored: u32) -> Option<u32> {
        match self {
            Difficulty::Easy => Some(authored / 2),
            Difficulty::Normal => Some(authored),
            Difficulty::Hard => None,
        }
    }
    /// What an all-hands prop weighs for each member of the team. One holder accelerates a prop by about
    /// 28.8/mass, so 2.6 kg a member is liftable by the whole team and by nobody fewer. Easy: lighter in the
    /// hands (still too much for one fewer, up to four); hard: barely off the floor.
    fn each_carries(self) -> f32 {
        match self {
            Difficulty::Easy => 2.3,
            Difficulty::Normal => 2.6,
            Difficulty::Hard => 2.75,
        }
    }
}
/// Seconds a mistake costs on hard.
const FINE: u32 = 10;
const LEVELS: [Difficulty; 3] = [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard];
/// A memory drawer that is not in play at this level.
const LOCKED: u8 = u8::MAX;

#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Zone {
    pub min: [f32; 3],
    pub max: [f32; 3],
}
impl Zone {
    fn valid(&self) -> bool {
        self.min.iter().chain(self.max.iter()).all(|x| x.is_finite())
            && (0..3).all(|k| self.min[k] < self.max[k])
    }
    fn contains(&self, map: &Map, world: Vector) -> bool {
        let p = world - Vector::from_array(map.origin);
        (0..3).all(|k| p[k] >= self.min[k] && p[k] <= self.max[k])
    }
}
// THE ROOM REGISTRY is this enum: a room in cabaret.json names its puzzle `type`, and a new type adds
//   1. a variant here and its arm in `QuestDef::valid`;  2. a `PuzzleState` variant;
//   3. arms in `quest_start` (draw), `quest_press` (buttons, if any), `quest_step` (judge: set `solved`,
//      `over` or `stranded`, never end the run, warp or score yourself), `quest_defs` and `quest_snapshot`.
// Each match has a `// ROOMS:` marker where the arm goes; keep the arm one call into the room's own file,
// `include!`d like quest_photo.rs. Ending, points, records, the payoff beat and midnight all follow from
// `quest_finish` for every type alike.
#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "type", rename_all = "snake_case", deny_unknown_fields)]
pub enum PuzzleDef {
    /// Every member wears one of the drawn costumes (as a set) and all hold
    /// the drawn expression together. With `photo` (2.18.3) they are shown on a
    /// torn photograph whose hidden half has to be found and put up first
    /// (quest_photo.rs).
    Wardrobe {
        #[serde(default)]
        photo: Option<PhotoDef>,
    },
    /// Press the buttons in the drawn order. A wrong press starts over.
    Sequence { buttons: Vec<[f32; 3]>, length: usize },
    /// Put weights of exactly the drawn total on the platform.
    Scale { zone: Zone, kind: String, picks: usize },
    /// Bring every prop of `kind` into the zone. With `all_hands` the props are
    /// made heavy enough that every member of the team has to carry.
    Deliver {
        zone: Zone,
        kind: String,
        #[serde(default)]
        all_hands: bool,
    },
    /// Each bin wants one prop kind; which bin wants which is drawn per run.
    /// With `secret` the client shows which bin wants what only on the room's
    /// board (put where part of the team cannot read it), not over the bins.
    Sort {
        bins: Vec<Zone>,
        kinds: Vec<String>,
        #[serde(default)]
        secret: bool,
    },
    /// Press a button that cannot be reached from the floor.
    Reach { button: [f32; 3] },
    /// A grid of tiles with one drawn safe path. Stepping (or jumping) over an
    /// unsafe tile sends the player back. Members in even spawn slots walk and
    /// must all reach the goal; the others guide them from where they stand.
    /// Walkers sent home or dropped no longer count; with none left the run ends.
    Floor { origin: [f32; 3], cols: usize, rows: usize, tile: f32, goal: Zone },
    /// Every gauge climbs at its own drawn rate and a press on its valve lets
    /// pressure off. Keep all of them in the band together.
    Boiler { valves: Vec<[f32; 3]> },
    /// Pairs: open two drawers; equal symbols stay open.
    Memory { drawers: Vec<[f32; 3]> },
    /// A beam passes each mirror only at its drawn angle. Turning one mirror
    /// also turns the next, and the plates must be stood on while it shines.
    Mirrors { mirrors: Vec<[f32; 3]>, plates: Vec<Zone>, source: [f32; 3], receiver: [f32; 3] },
    /// Everybody reaches the goal. Whoever (or whatever prop) drops below
    /// `fall_below` is put back where it started.
    Gather { goal: Zone, fall_below: f32 },
    /// A wall of pipe pieces, row-major from the bottom left. A press turns
    /// one a quarter. Water enters on the left of a drawn row and has to leave
    /// on the right of another.
    Pipes { tiles: Vec<[f32; 3]>, cols: usize, rows: usize },
    /// A recipe: put the drawn kinds into the zone in the drawn order. A wrong
    /// one spoils the dish and everything goes back to its shelf.
    Order { zone: Zone, kinds: Vec<String>, length: usize },
    /// Stand on the plates in the drawn numbers while one member pulls the lever.
    Plates { plates: Vec<Zone>, lever: [f32; 3] },
    /// Land a ball in the drawn targets in order. Nobody steps onto the field;
    /// a ball that stops on it comes back.
    Toss { targets: Vec<Zone>, kind: String, length: usize, field: Zone },
    /// One symbol is called at a time and changes every `window` seconds:
    /// press the frame that carries it, `length` times running.
    Relay { buttons: Vec<[f32; 3]>, length: usize, window: u32 },
    /// Marks that a client shows only by lantern light: press them in the drawn order.
    Cellar { buttons: Vec<[f32; 3]>, length: usize },
    /// The bells play a tune that is `first` notes long and grows by one each
    /// round; ring it back after every playing.
    Simon { bells: Vec<[f32; 3]>, rounds: usize, first: usize },
    /// Played on the train, not in the wing. The team rides one round trip;
    /// each sign along the line (fractions of the lap) carries a symbol, and
    /// the symbols in the order they pass open the lock before the train is back.
    Voyage { signs: Vec<f32>, symbols: usize },
    /// 2.25 (quest_safe.rs): one member at the safe in the vault, the rest with the manual behind a wall.
    Safe { buttons: Vec<[f32; 3]>, vault: Zone, pages: Vec<[f32; 4]>, gauge: [f32; 4] },
    /// 2.25 (quest_snowman.rs): build the blueprint's snowman of the yard's snow in the ring, dress it, turn it.
    Snowman { build: Zone, yard: Zone, accessories: Vec<String>, faces: Vec<[f32; 3]>, gallery: f32 },
    /// 2.25 (quest_curling.rs): stones slid down the wing's ice to the house; alone for a score, or two teams.
    /// `x` and the lines are map-local: the sheet's middle, and how far along it (z) each line lies.
    Curling { sheet: Zone, x: f32, hog_near: f32, hog_far: f32, tee: f32, back: f32, rings: Vec<f32> },
    /// 2.25, «Почтовая суматоха» (quest_mailrush.rs): parcels come down `chute` onto the `belt`; tags are read under
    /// the `lamp`; four district `boxes` on the `gallery` and the `wagon`; a parcel that runs off the belt into
    /// `overflow` comes down again; the desk's `pad` weighs and its `buttons` set the stamp's hour and stamp.
    /// `clock` and `notice` (`[x, y, z, yaw]`) are for clients. Props: the mail, by kind (PARCEL_KINDS).
    Mailrush { chute: [f32; 3], belt: Zone, lamp: Zone, overflow: Zone, boxes: Vec<Zone>, wagon: Zone, pad: Zone, buttons: Vec<[f32; 3]>, gallery: Zone, clock: [f32; 4], notice: [f32; 4] },
    /// 2.25, «Живые весы» (quest_scales.rs): two pans (top centres at level, `size` square) under a beam on `pivot`;
    /// the needle (`gauge`, `[x, y, z, yaw]`) faces the `gallery`. Props: the two pans first, then the weights, each
    /// weighing what `weights` says (kg).
    Scales { pans: Vec<[f32; 3]>, size: f32, gallery: Zone, gauge: [f32; 4], pivot: [f32; 3], weights: Vec<u32> },
    /// Aurora Loom. Each shuttle belongs to the guest who started opposite it.
    Loom { buttons: [[f32; 3]; 4] },
    // ROOMS: new puzzle types add their variant above this line (the registry, above the enum).
}
/// A bell of the tune every nine tenths of a second.
const SIMON_NOTE: u64 = crate::ticks(0.9);
const PIPE_OPEN: [u8; 3] = [0b0101, 0b0011, 0b0111];
/// Openings of a pipe piece as bits east, north, west, south.
fn pipe_open(shape: u8, turn: u8) -> u8 {
    let (o, t) = (PIPE_OPEN[shape as usize % 3], turn % 4);
    ((o << t) | (o >> (4 - t))) & 0b1111
}
/// Which pieces the water reaches when it enters the left side of row `enter`.
fn pipe_flow(shape: &[u8], turn: &[u8], cols: usize, rows: usize, enter: usize) -> Vec<bool> {
    let mut wet = vec![false; cols * rows];
    let start = enter * cols;
    if pipe_open(shape[start], turn[start]) & 4 == 0 {
        return wet;
    }
    wet[start] = true;
    let mut stack = vec![start];
    while let Some(i) = stack.pop() {
        let open = pipe_open(shape[i], turn[i]);
        for (bit, dc, dr, back) in [(1u8, 1isize, 0isize, 4u8), (2, 0, 1, 8), (4, -1, 0, 1), (8, 0, -1, 2)] {
            let (c, r) = ((i % cols) as isize + dc, (i / cols) as isize + dr);
            if open & bit == 0 || c < 0 || r < 0 || c >= cols as isize || r >= rows as isize {
                continue;
            }
            let j = r as usize * cols + c as usize;
            if !wet[j] && pipe_open(shape[j], turn[j]) & back != 0 {
                wet[j] = true;
                stack.push(j);
            }
        }
    }
    wet
}
/// Shape and turn of the piece whose two openings are `mask`.
fn pipe_piece(shape: &mut [u8], turn: &mut [u8], i: usize, mask: u8) {
    let (s, t) = match mask {
        5 => (0, 0),
        10 => (0, 1),
        3 => (1, 0),
        6 => (1, 1),
        12 => (1, 2),
        9 => (1, 3),
        _ => (2, 0),
    };
    shape[i] = s;
    turn[i] = t;
}
fn pipe_done(shape: &[u8], turn: &[u8], wet: &[bool], cols: usize, leave: usize) -> bool {
    let last = leave * cols + cols - 1;
    wet[last] && pipe_open(shape[last], turn[last]) & 1 != 0
}
fn one() -> usize {
    1
}
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct QuestRoomDef {
    pub id: String,
    pub title: String,
    /// Interior centre (floor level) and size, and where the room's display
    /// board hangs (`[x, y, z, yaw]`). The server only passes these on.
    pub center: [f32; 3],
    pub size: [f32; 3],
    pub board: [f32; 4],
    pub spawns: Vec<[f32; 3]>,
    /// Fewest players the puzzle can be solved with (two roles, or more
    /// stations than one pair of hands); the most is the number of spawns.
    #[serde(default = "one")]
    pub min: usize,
    /// Seconds before the room ends unsolved, and before the hint appears.
    pub limit: u32,
    pub hint_after: u32,
    pub hint: String,
    /// Indices into `Map::props` that belong to this room and are put back
    /// when a run starts.
    #[serde(default)]
    pub props: Vec<usize>,
    pub puzzle: PuzzleDef,
}
impl QuestRoomDef {
    // These rooms alternate sides in spawn order. The glass rooms put
    // controls on the right, the library puts books downstairs.
    fn control_slot(&self) -> Option<usize> {
        match self.puzzle {
            PuzzleDef::Sequence { .. } | PuzzleDef::Relay { .. } => Some(1),
            PuzzleDef::Sort { secret: true, .. } => Some(0),
            _ => None,
        }
    }
}
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct QuestDef {
    /// Wing region, map-local `[x0, z0, x1, z1]`; must not overlap the estate.
    pub bounds: [f32; 4],
    pub colliders: Vec<BoxDef>,
    pub rooms: Vec<QuestRoomDef>,
    /// Places in the estate where the host's hunt may hide something.
    #[serde(default)]
    pub hunt: Vec<HuntSpot>,
    /// 2.25: ground in the wing that is snow (the snowman's yard) or ice (the curling sheet), added to the map's own.
    #[serde(default)]
    pub snow: Vec<SnowGround>,
    #[serde(default)]
    pub ice: Vec<IceDef>,
}
/// Somewhere a hidden thing can lie: a point about chest height over the floor (or the table) it will rest on.
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct HuntSpot {
    pub at: [f32; 3],
    /// What the place is called, for the hint.
    pub area: String,
}
/// How many different things the hunt can be for; clients name and draw them.
const HUNT_KINDS: usize = 6;
const HUNT_LIMIT: u32 = 300;
/// A hidden thing is told to clients only once somebody has come this close to it.
const HUNT_REVEAL: f32 = 7.;
const HUNT_REACH: f32 = 1.9;
/// A find pays half of what the plainest solved room does (2.25: 10 before).
const HUNT_POINTS: i32 = 5;
impl QuestDef {
    pub(crate) fn valid(&self, map: &Map) -> bool {
        let b = self.bounds;
        let inside = |p: &[f32; 3]| p.iter().all(|x| x.is_finite()) && p[0] > b[0] && p[0] < b[2] && p[2] > b[1] && p[2] < b[3];
        let zone = |z: &Zone| z.valid() && inside(&z.min) && inside(&z.max);
        let kind = |k: &String, room: &QuestRoomDef| room.props.iter().any(|i| &map.props[*i].kind == k);
        b.iter().all(|x| x.is_finite())
            && b[0] < b[2]
            && b[1] < b[3]
            // Disjoint from the estate, so a place is never ambiguous.
            && (b[0] > map.bounds[2] || b[2] < map.bounds[0] || b[1] > map.bounds[3] || b[3] < map.bounds[1])
            && self.colliders.len() <= 2048
            && self.colliders.iter().all(|c| c.center.iter().chain(c.size.iter()).all(|x| x.is_finite()) && c.yaw.is_finite() && c.size.iter().all(|s| *s > 0.))
            && !self.rooms.is_empty()
            && self.rooms.len() <= 32
            && self.hunt.len() <= 64
            && self.hunt.iter().all(|h| h.at.iter().all(|x| x.is_finite()) && !h.area.is_empty() && h.area.chars().count() <= 40)
            && self.rooms.iter().all(|r| {
                !r.id.is_empty()
                    && r.id.len() <= 32
                    && r.id.chars().all(|c| c.is_ascii_lowercase() || c.is_ascii_digit() || c == '_')
                    && !r.title.is_empty()
                    && r.title.chars().count() <= 48
                    && r.hint.chars().count() <= 200
                    && !r.title.chars().chain(r.hint.chars()).any(char::is_control)
                    && r.center.iter().chain(r.size.iter()).chain(r.board.iter()).all(|x| x.is_finite())
                    && r.size.iter().all(|x| *x > 1.)
                    // A room played on the train has no place of its own in the wing.
                    && (matches!(r.puzzle, PuzzleDef::Voyage { .. }) || (inside(&r.center) && r.spawns.iter().all(inside)))
                    && r.spawns.len() >= 4
                    && r.spawns.len() <= 8
                    && (1..=r.spawns.len()).contains(&r.min)
                    && (30..=3600).contains(&r.limit)
                    && r.hint_after <= r.limit
                    && r.props.iter().all(|i| *i < map.props.len() && inside(&map.props[*i].position))
                    && match &r.puzzle {
                        PuzzleDef::Wardrobe { photo } => photo.as_ref().is_none_or(|p| p.valid(&inside) && kind(&PHOTO_KIND.to_string(), r)),
                        PuzzleDef::Sequence { buttons, length } => (2..=12).contains(&buttons.len()) && (2..=12).contains(length) && buttons.iter().all(inside),
                        PuzzleDef::Scale { zone: z, kind: k, picks } => zone(z) && kind(k, r) && *picks >= 1 && *picks <= r.props.iter().filter(|i| &map.props[**i].kind == k).count(),
                        PuzzleDef::Deliver { zone: z, kind: k, .. } => zone(z) && kind(k, r),
                        PuzzleDef::Sort { bins, kinds, .. } => (2..=8).contains(&bins.len()) && bins.len() == kinds.len() && bins.iter().all(zone) && kinds.iter().all(|k| kind(k, r)),
                        PuzzleDef::Reach { button } => inside(button),
                        PuzzleDef::Floor { origin, cols, rows, tile, goal } => inside(origin) && (2..=9).contains(cols) && (2..=12).contains(rows) && (0.6..=3.).contains(tile) && zone(goal),
                        PuzzleDef::Boiler { valves } => (2..=6).contains(&valves.len()) && valves.iter().all(inside),
                        PuzzleDef::Memory { drawers } => (4..=24).contains(&drawers.len()) && drawers.len() % 2 == 0 && drawers.iter().all(inside),
                        PuzzleDef::Mirrors { mirrors, plates, source, receiver } => (3..=8).contains(&mirrors.len()) && plates.len() <= 4 && mirrors.iter().all(inside) && plates.iter().all(zone) && inside(source) && inside(receiver),
                        PuzzleDef::Gather { goal, fall_below } => zone(goal) && fall_below.is_finite(),
                        PuzzleDef::Pipes { tiles, cols, rows } => (3..=8).contains(cols) && (2..=6).contains(rows) && tiles.len() == cols * rows && tiles.iter().all(inside),
                        PuzzleDef::Order { zone: z, kinds, length } => zone(z) && (2..=8).contains(&kinds.len()) && (2..=kinds.len()).contains(length) && kinds.iter().all(|k| kind(k, r)),
                        PuzzleDef::Plates { plates, lever } => (2..=4).contains(&plates.len()) && plates.iter().all(zone) && inside(lever),
                        PuzzleDef::Toss { targets, kind: k, length, field } => (2..=8).contains(&targets.len()) && (2..=8).contains(length) && targets.iter().all(zone) && zone(field) && kind(k, r),
                        PuzzleDef::Relay { buttons, length, window } => (3..=12).contains(&buttons.len()) && (2..=12).contains(length) && (3..=30).contains(window) && buttons.iter().all(inside),
                        PuzzleDef::Cellar { buttons, length } => (3..=12).contains(&buttons.len()) && (2..=buttons.len()).contains(length) && buttons.iter().all(inside) && kind(&"lantern".to_string(), r),
                        PuzzleDef::Simon { bells, rounds, first } => (3..=8).contains(&bells.len()) && (1..=8).contains(rounds) && (2..=6).contains(first) && bells.iter().all(inside),
                        PuzzleDef::Voyage { signs, symbols } => (2..=8).contains(&signs.len()) && (3..=8).contains(symbols) && signs.iter().all(|f| *f > 0.02 && *f < 0.98) && signs.windows(2).all(|w| w[0] < w[1]),
                        PuzzleDef::Safe { buttons, vault, pages, gauge } => r.min >= 2 && safe_valid(buttons, vault, pages, gauge, &inside),
                        PuzzleDef::Curling { sheet, x, hog_near, hog_far, tee, back, rings } => {
                            zone(sheet)
                                && x.is_finite()
                                && hog_near < hog_far
                                && hog_far < tee
                                && tee < back
                                && (1..=4).contains(&rings.len())
                                && rings.iter().all(|r| *r > 0.1 && *r < 4.)
                                && rings.windows(2).all(|w| w[0] < w[1])
                                && kind(&"curling_red".to_string(), r)
                                && kind(&"curling_blue".to_string(), r)
                                && r.spawns.len() % 2 == 0
                        }
                        PuzzleDef::Snowman { build, yard, accessories, faces, gallery } => zone(build) && zone(yard) && (2..=8).contains(&accessories.len()) && accessories.iter().all(|k| kind(k, r)) && faces.len() <= 8 && faces.iter().all(inside) && gallery.is_finite(),
                        PuzzleDef::Mailrush { chute, belt, lamp, overflow, boxes, wagon, pad, buttons, gallery, clock, notice } => {
                            r.min >= 2
                                && inside(chute) && zone(belt) && zone(lamp) && zone(overflow) && boxes.len() == 4 && boxes.iter().all(zone) && zone(wagon) && zone(pad) && zone(gallery)
                                && buttons.len() == 3 && buttons.iter().all(inside) && clock.iter().chain(notice.iter()).all(|x| x.is_finite())
                                && PARCEL_KINDS.iter().all(|k| kind(&k.to_string(), r))
                                && r.props.iter().all(|i| PARCEL_KINDS.contains(&map.props[*i].kind.as_str()))
                        }
                        PuzzleDef::Scales { pans, size, gallery, gauge, pivot, weights } => {
                            r.min >= 2
                                && pans.len() == 2 && pans.iter().all(inside) && (1. ..=4.).contains(size) && zone(gallery) && gauge.iter().all(|x| x.is_finite()) && inside(pivot)
                                && r.props.len() == 2 + weights.len() && (1..=12).contains(&weights.len()) && weights.iter().all(|w| (1..=200).contains(w))
                                && r.props.iter().enumerate().all(|(k, i)| map.props[*i].kind == if k < 2 { SCALE_PAN } else { SCALE_WEIGHT })
                        }
                        PuzzleDef::Loom { buttons } => {
                            r.min == 1 && r.spawns.len() == buttons.len() && r.props.is_empty()
                                && buttons.iter().zip(&r.spawns).all(|(b, s)| inside(b) && map.point(*b).distance(map.point(*s)) <= BUTTON_REACH)
                        }
                        // ROOMS: new puzzle types add their arm above this line.
                    }
            })
            && {
                let mut ids: Vec<_> = self.rooms.iter().map(|r| &r.id).collect();
                ids.sort();
                ids.dedup();
                ids.len() == self.rooms.len()
            }
            && {
                // A prop belongs to at most one room.
                let mut all: Vec<_> = self.rooms.iter().flat_map(|r| r.props.iter()).collect();
                let n = all.len();
                all.sort();
                all.dedup();
                all.len() == n
            }
    }
}

// A launch from an older desk has no seconds field.
fn default_fireworks_seconds() -> u8 { 16 }

/// What a host may ask for. Sent as `{"action":"quest","command":{...}}`.
#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum QuestCommand {
    PartyOpen { mode: String, seconds: u32 },
    PartyJoin { join: bool },
    /// The newer goods of the stall (goods.rs).
    Goods { k: crate::world::GoodsAct },
    /// The bar (bar.rs).
    Bar { k: crate::world::BarAct },
    /// The fox of the estate: food, a stroke, digging up what she took (fox.rs).
    Fox { k: crate::world::FoxOp },
    /// The host's switch for the postcards of the stall.
    Postcards { allow: bool },
    /// And for the guests' own fireworks.
    Salutes { allow: bool },
    /// The great tree outdoors (great_tree.rs).
    Tree { k: crate::world::TreeAct },
    /// The presents under it (presents.rs).
    Present { k: crate::world::PresentAct },
    PartyStart { actors: Vec<i32> },
    PartyCatch { target: i32 },
    /// The sender can see the opening of this crossing. The wire field
    /// `swap` carries its provisional start tick, including on initial entry.
    FloorReady { begun: u64, swap: u64 },
    PartyStop,
    /// Put a player in a team (1..=8) or take them out (0).
    Assign { actor: i32, team: u8 },
    /// (2.30) The host walks into a quest room to look in on it, and back (host_visit.rs). A quest command rather
    /// than an action of its own: the installed adapter passes on only the actions it knows.
    Visit { room: String },
    Back,
    /// Split everybody without a stage role into teams of `size`, in join order. (2.37) Nobody is moved: each stays where they are.
    Deal { size: u8 },
    /// (2.37) Every team that is not in a room takes its seats in the train, whole teams only, in the teams' order as long as there
    /// are seats. Clients send it only when the snapshot's `implemented` has "teams_board".
    Aboard,
    Rename { team: u8, name: String },
    /// Move a whole team: "hall" or "train".
    Send { team: u8, place: String },
    Start { team: u8, room: String },
    Hint { room: String },
    /// The host gives a running room more time (quest_time.rs): `seconds` 30, 60 or 180. `press` as for gifts; `begun`: the
    /// run it is meant for. Clients send it only when the snapshot's `implemented` has "quest_time".
    Time { room: String, seconds: u32, press: u32, #[serde(default)] begun: Option<u64> },
    /// End a running room without a solve.
    Skip { room: String },
    /// Forget teams, results and the clock; everybody goes back to the hall.
    Reset,
    /// Stall goods, free, into the carried bags of everybody / one team / one player (festive_gifts.rs). It rides
    /// the quest command because the transport forwards only the actions it knows. `press` names the host's
    /// press: the same press sent twice gives once.
    Gift { kind: usize, #[serde(default = "gift_one")] count: u8, to: GiftTo, #[serde(default)] team: u8, #[serde(default)] actor: i32, press: u32 },
    /// (2.34, host_coins.rs) Coins of the wallet by the host's hand: `delta` ±1..=100 to one player (`to:"player"`,
    /// `actor`), ±1..=10 each to everybody in the hall (`to:"all"`); never below 0. `press` as for gifts.
    Coins { delta: i32, to: GiftTo, #[serde(default)] actor: i32, press: u32 },
    /// (player_titles.rs) The host writes a player's title; an empty text takes it away. `press` as for gifts.
    Title { actor: i32, text: String, #[serde(default)] colour: u8, press: u32 },
    /// A shared show behind the stage, independent of the midnight finale.
    Fireworks { #[serde(default = "default_fireworks_seconds")] seconds: u8 },
    /// Strike midnight now, whatever the clock says.
    Finale,
    /// How many solved rooms strike midnight (1..=60; 12 until set). At or under what is already solved, it
    /// strikes at once.
    Goal { rooms: u8 },
    /// Hide `count` things around the estate for everybody to look for.
    Hunt { count: u8 },
    HuntStop,
    /// Discard the hunt and its hints without touching earned points, finds or the evening.
    HuntClear { round: u32 },
    /// Tell everybody which parts of the estate still hide something.
    HuntHint,
    /// Give or take points by hand (never below 0).
    Score { actor: i32, delta: i32 },
    /// Set one player's points by hand (0..=9999).
    ScoreSet { actor: i32, points: i32 },
    /// Clear everybody's points (finds, rooms, coins too); with `records` the rooms' records of the evening and of
    /// all time as well. Nothing else ever clears them (2.25, owner): they are kept across restarts and a reset.
    ScoresReset {
        #[serde(default)]
        records: bool,
    },
    /// «Сбросить только рекорды за всё время» (2.25, owner): clears the rooms' all-time records only; everybody's points
    /// and the evening's records stay. (A world without it refuses the unknown command, so an old world clears nothing.)
    AlltimeReset,
    /// Put the scores on the stage screen, or take them off.
    Board { show: bool },
    /// How loud everybody hears a player, 0 (muted) to 100 (as they are). Clients turn the voice down by
    /// it; a mute is also enforced where voices are relayed.
    Gain { actor: i32, gain: u8 },
    /// Send one player back to the hall, wherever they are.
    Home { actor: i32 },
    /// Call in everybody who has wandered off: every guest on foot outside the hall and not playing a room
    /// (nor riding for one) is brought back to the hall. Stage roles stay where they are.
    Gather,
    /// The prison (prison.rs): 60, 180, 300 or 600 `seconds` in the mine; `press` as for gifts.
    Jail { actor: i32, seconds: u32, press: u32 },
    JailFree { actor: i32 },
    /// (2.37) A guest for himself: in for `seconds` (60, 180, 300, 600), and out again when he likes. With "jail_self" in `implemented`.
    JailMe { seconds: u32 },
    JailOut,
    /// Whether there is a way out of it this evening (prison_escape.rs).
    JailEscape { on: bool },
    /// Everything off the slate in the mine (prison_chalk.rs).
    JailWipe,
    /// A prisoner's own: what they do in the mine (prison_work.rs).
    JailWork { k: JailWork },
    /// Anybody's: to the bars before a prisoner, and back with 0 (prison_life.rs).
    JailVisit { actor: i32 },
    /// Have a player's connection closed. They may come back; this is for the one who will not stop.
    Remove {
        actor: i32,
        /// (2.30) Said to the one removed (a world that announces "kick").
        #[serde(default)]
        reason: String,
    },
    /// (2.30, players_kick.rs) Any player's own round trip in ms; not a host command (checked before the host test).
    Ping { ms: u32, #[serde(default)] loss: Option<u16>, /** The client's version (mod_version.rs). */ #[serde(default)] r#mod: Option<String> },
    /// (2.31, score_ledger.rs) Ask for older lines of the score ledger, newest first, before seq `before` (0: from the
    /// newest), of the player named `name` (empty: everybody; a guest gets only their own). Not a host command. A world
    /// without it refuses the unknown command; clients send it only when the snapshot has `ledger`.
    Ledger {
        #[serde(default)]
        before: u64,
        #[serde(default)]
        name: String,
    },
    /// How hard the rooms started from now on are (a running room keeps its own).
    Difficulty { level: Difficulty },
    /// The snow fight (2.25), 0 off .. 3 wild, as `Action::SnowFight`; here too because the Luxon adapter forwards
    /// only the action names it knows, and `quest` is one of them.
    SnowFight { level: u8 },
    /// (2.30) How loud the main hall's voices are heard, percent (host_hall.rs): 100 as they are, 0 silent.
    HallHush { level: u8 },
    /// (2.30) Only the host and the DJ on the stage (host_hall.rs STAGE_ALLOWED) while on.
    StageLock { on: bool },
    /// (2.34.29) A guest's pass to the locked stage (host_hall.rs): `actor` in the room, or `name` (taking back the pass
    /// of somebody who has left). A world without it refuses the unknown command; clients send it only when
    /// `host_hall.stage_passes` is in the snapshot.
    StagePass {
        #[serde(default)]
        actor: Option<i32>,
        #[serde(default)]
        name: Option<String>,
        on: bool,
    },
    /// (2.34.30, stage_roles.rs) A stage role's own switch set to a state, where the actions `role_primary`,
    /// `role_flight` and `role_broadcast` flip it: pressed twice it stays as asked. Not a host command (each switch
    /// checks its role). Clients send it only when the snapshot's `implemented` has "role_set".
    RoleSet { what: RoleSwitch, on: bool },
    /// (2.31) The karaoke evening (karaoke.rs): `{"do":"karaoke","k":{"op":...}}`, from anybody (each op checks its own role).
    Karaoke { k: KaraokeCommand },
    /// (evening.rs) Hold Tab: the poll, the stars, the calls; every guest's, with permissions of its own.
    Evening { e: EveningCommand },
}
/// The evening as it is checkpointed (see `Room::saved`): the clock, team names, results, and people by
/// name with their team and score. Actor numbers do not survive a restart, or even a reconnect; a name
/// does, and whoever comes in under it takes the place back.
#[derive(Serialize, Deserialize, Clone, Debug, Default)]
#[serde(deny_unknown_fields)]
pub struct SavedEvening {
    /// The clock face as a pre-2.25 server reads it (twelve at midnight); `solved` and `goal` are the truth.
    minutes: u8,
    /// Rooms solved toward midnight, and how many strike it (absent: an older checkpoint, `minutes` of 12).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    solved: Option<u32>,
    #[serde(default, skip_serializing_if = "Option::is_none")]
    goal: Option<u8>,
    #[serde(default, skip_serializing_if = "std::ops::Not::not")]
    struck: bool,
    /// The rooms' best solves of the evening and of all time (quest_score.rs).
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    records: Vec<RoomRecord>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    alltime: Vec<RoomRecord>,
    board: bool,
    team_names: Vec<String>,
    results: Vec<SavedResult>,
    people: Vec<SavedPerson>,
    /// Left out at normal, so a checkpoint of an ordinary evening still loads on a server that has no levels.
    #[serde(default, skip_serializing_if = "Difficulty::is_normal")]
    difficulty: Difficulty,
    /// The host's snow fight (2.25), 0 off .. 3 wild; left out at normal (2) like the difficulty.
    #[serde(default = "snow_fight_normal", skip_serializing_if = "snow_fight_is_normal")]
    snow_fight: u8,
}
fn snow_fight_normal() -> u8 {
    2
}
fn snow_fight_is_normal(level: &u8) -> bool {
    *level == 2
}
#[derive(Serialize, Deserialize, Clone, Debug)]
#[serde(deny_unknown_fields)]
struct SavedResult {
    team: u8,
    room: String,
    /// 0 solved, 1 out of time, 2 skipped.
    outcome: u8,
    seconds: u32,
    mistakes: u32,
    #[serde(default, skip_serializing_if = "Difficulty::is_normal")]
    level: Difficulty,
    /// What it paid each member (2.25; 0 in older checkpoints).
    #[serde(default, skip_serializing_if = "is_zero")]
    points: i32,
}
fn is_zero(v: &i32) -> bool {
    *v == 0
}
#[derive(Serialize, Deserialize, Clone, Debug)]
#[serde(deny_unknown_fields)]
struct SavedPerson {
    name: String,
    team: u8,
    points: i32,
    finds: u32,
    rooms: u32,
    /// Tokens spent at the stall (see `Room::tokens`).
    #[serde(default)]
    spent: u32,
    /// Coins picked up off the grounds.
    #[serde(default)]
    coins: u32,
}
#[derive(Clone, Default)]
struct Score {
    name: String,
    points: i32,
    finds: u32,
    rooms: u32,
    spent: u32,
    coins: u32,
}
/// A coin lying on the grounds for the first comer.
struct MapCoin {
    at: Vector,
    round: u32,
}
/// A coin comes out on the grounds every five to ten minutes while anybody is in, one at a time.
const COIN_EVERY: [u64; 2] = [5 * 60 * TICK_HZ as u64, 10 * 60 * TICK_HZ as u64];
/// Walking this close picks it up (the capsule's middle to the coin).
const COIN_REACH: f32 = 1.25;
/// For the in-game check only: RED_COIN_TEST=seconds,x,z (the map's own measure) brings a coin out every that
/// many seconds at the coin ground nearest that place. Unset on the real server.
fn coin_test() -> Option<(u64, [f32; 2])> {
    static TEST: std::sync::OnceLock<Option<(u64, [f32; 2])>> = std::sync::OnceLock::new();
    *TEST.get_or_init(|| {
        let text = std::env::var("RED_COIN_TEST").ok()?;
        let v: Vec<f32> = text.split(',').filter_map(|s| s.trim().parse().ok()).collect();
        (v.len() == 3 && v[0] > 0.).then(|| ((v[0] * TICK_HZ as f32) as u64, [v[1], v[2]]))
    })
}
/// For the in-game check only: RED_QUEST_SKIP_SOLVES=team makes the host's skip of that team's room a solve.
fn skip_solves() -> Option<u8> {
    static TEAM: std::sync::OnceLock<Option<u8>> = std::sync::OnceLock::new();
    *TEAM.get_or_init(|| std::env::var("RED_QUEST_SKIP_SOLVES").ok()?.trim().parse().ok())
}
/// The grid the coins' ground is surveyed on, and the most one steps up or down between two cells of it.
const COIN_CELL: f32 = 0.5;
const COIN_STEP: f32 = 0.3;
/// Everybody has this many tokens for the stall to begin with; a find in the hunt earns two more and a
/// room solved one. Spending them takes nothing off the board.
const TOKENS_AT_THE_DOOR: u32 = 3;
struct HuntItem {
    spot: usize,
    at: Vector,
    /// Who picked it up (0: still hidden).
    found: i32,
    /// Somebody has been near enough for clients to be told where it is.
    seen: bool,
}
struct Hunt {
    kind: usize,
    items: Vec<HuntItem>,
    started: u64,
    hint: bool,
    /// Tick it ended at (0 while it runs).
    over: u64,
}
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
enum Outcome {
    Solved,
    Timeout,
    Skipped,
}
struct QuestResult {
    team: u8,
    room: usize,
    outcome: Outcome,
    seconds: u32,
    mistakes: u32,
    level: Difficulty,
    /// Paid to each member (solved only).
    points: i32,
    /// Seconds the host added (told to clients; not in the checkpoint, whose format older worlds read).
    added: u32,
}
// What a run drew, and the parameters its level gave it where they differ from the room's definition.
enum PuzzleState {
    // `hold`: ticks the costumes and the face must be held together. `photo`: the torn photograph (quest_photo.rs).
    Wardrobe { costumes: Vec<u8>, face: usize, held: u32, hold: u32, photo: Option<Photo> },
    Sequence { code: Vec<usize>, entered: usize },
    Scale { target: f32, current: f32, held: u32 },
    Deliver { placed: usize, total: usize },
    // `strict`: a prop set down in the wrong bin is a mistake and goes back to its place.
    Sort { wants: Vec<usize>, placed: usize, total: usize, strict: bool },
    Reach { pressed: bool },
    // `fell`: the latest wrong step, [panel (-1 beside the grid), falls so far, actor], for the boards to give way.
    // `half` (2.25): 0 while the even slots walk and the odd ones guide, 1 once they have crossed and swapped.
    Floor { safe: Vec<bool>, arrived: usize, fell: [i32; 3], half: u8, lamp: FloorLamp },
    // `band`, `hold` (seconds): what the gauges must stay in, and for how long.
    Boiler { pressure: Vec<f32>, draws: Vec<usize>, steady: u32 },
    // `peek`: ticks a mismatched pair stays open. A drawer out of play is `LOCKED` and counts as matched.
    Memory { symbols: Vec<u8>, matched: Vec<bool>, open: Vec<usize>, close_at: u64, peek: u64,
             streak: u8, glimpse: Option<(usize, u64)> },
    Mirrors { angle: Vec<u8>, target: Vec<u8>, lit: usize, held: u32 },
    Gather { inside: usize },
    Pipes { shape: Vec<u8>, turn: Vec<u8>, wet: Vec<bool>, enter: usize, leave: usize, held: u32 },
    Order { recipe: Vec<usize>, done: usize, used: Vec<usize> },
    // `round` of `rounds`: each round draws new counts and wants the lever again.
    Plates { need: Vec<u8>, stand: Vec<u8>, pulled: bool, round: u8, rounds: u8 },
    // 2.25, everybody throws: `held` the last holder of each room prop (by its place in the room's `props`), `by`
    // who threw each hit that counted, `refused` how many hits did not count for the thrower. With two or more in
    // the room a hit counts only from another player than the last one (hard: nobody twice until all have hit).
    Toss { order: Vec<usize>, hit: usize, held: Vec<i32>, by: Vec<i32>, refused: u32 },
    Relay { symbols: Vec<u8>, show: u8, until: u64, streak: usize, pressed: bool, length: usize, window: u32 },
    // `shuffle`: the marks change places after a wrong one (hard), done on the next step.
    Cellar { symbols: Vec<u8>, code: Vec<u8>, entered: usize, shuffle: bool },
    // `play_from` is the tick the tune starts sounding (0 while the team answers).
    Simon { tune: Vec<usize>, round: usize, entered: usize, play_from: u64, cue: i32, beat: u32, rung: u32, last: usize, rounds: usize, first: usize },
    // `passed`: signs the train has gone by. `in_time`: each sign has to be in the lock before the train passes the next.
    // `near`: signs whose symbol can be read now (passed, or the train within `SIGN_REVEAL` of it); 2.25.
    Voyage { code: Vec<u8>, entered: usize, departed: bool, passed: usize, in_time: bool, near: usize },
    Safe(Box<SafeRun>),
    Snowman(Box<SnowmanRun>),
    Curling(Box<CurlingRun>),
    // 2.25: the mail rush and the living scales keep their runs in their own files.
    Mailrush(Box<MailRun>),
    Scales(Box<ScalesRun>),
    Loom(LoomRun),
    // ROOMS: new puzzle types add their state above this line.
}
const BOILER_BAND: std::ops::RangeInclusive<f32> = 35. ..=65.;
/// Keep the lamp on the route's clock. Redrawing the floor starts a fresh sweep without resetting the room timer.
#[derive(Clone, PartialEq, Eq)]
struct FloorLamp {
    // During the handoff this is the latest possible start. All clients can
    // display the entrance using the usual saturating clock calculation.
    started: u64,
    first: i32,
    count: usize,
    waiting: Vec<i32>,
}
impl FloorLamp {
    const WIDTH: usize = 2;

    fn start(level: Difficulty, tick: u64) -> Self {
        if level == Difficulty::Hard {
            Self { started: tick, first: 0, count: Self::WIDTH, waiting: Vec::new() }
        } else {
            // Preserve the original full-path snapshot on Easy and Normal.
            Self { started: tick, first: -1, count: 3, waiting: Vec::new() }
        }
    }

    // At entry and after the swap, the route and the players' positions can
    // arrive at different times. Keep the entrance lit until the team is
    // ready. Older clients cannot confirm, so the room clock bounds the wait.
    fn opening(level: Difficulty, tick: u64, half: u8, players: impl Iterator<Item = i32>) -> Self {
        let mut lamp = Self::start(level, tick);
        if level == Difficulty::Hard {
            // Only the first crossing needs to load the room and its assets.
            let timeout = if half == 0 { 15 } else { 6 };
            lamp.started += timeout * TICK_HZ as u64;
            lamp.waiting = players.collect();
        }
        lamp
    }

    fn advance(mut self, tick: u64, rows: usize, half: u8, here: &[(i32, Vector)]) -> Self {
        if tick < self.started {
            self.waiting.retain(|a| here.iter().any(|(who, _)| who == a));
            if !self.waiting.is_empty() {
                return self;
            }
            // Give everyone the full opening interval from the last acknowledgement.
            self.started = tick;
        }
        self.waiting.clear();
        let span = rows.saturating_sub(Self::WIDTH) as u64;
        if self.first < 0 || span == 0 {
            return self;
        }
        // Quarter seconds keep the 0.75 s cadence exact at 50 Hz (alternating 38 and 37 ticks).
        const STEP: u64 = 3;
        const BLACKOUT: u64 = 8;
        let quarters = tick.saturating_sub(self.started) * 4 / TICK_HZ as u64;
        // Show the starting window once. Each sweep then moves one row at a time through the opposite end.
        if quarters < STEP {
            return self;
        }
        let lit = span * STEP;
        let sweep = lit + if half == 1 { BLACKOUT } else { 0 };
        let elapsed = quarters - STEP;
        let phase = elapsed % sweep;
        let offset = (phase / STEP + 1).min(span);
        let first = if elapsed / sweep % 2 == 0 { offset } else { span - offset };
        // A negative first row would reveal the whole path. Keep the endpoint and hide all rows instead.
        Self { first: first as i32, count: if phase < lit { Self::WIDTH } else { 0 }, ..self }
    }
}
/// Where the member in spawn slot `slot` stands: as dealt, or once the creaking floor's walkers and guides have
/// swapped (the odd slots walk from the floor's spawns 0, 2, ..., the even ones guide from 1, 3, ...).
fn floor_spot(slot: usize, swapped: bool) -> usize {
    match (swapped, slot % 2) {
        (false, _) => slot,
        (true, 1) => slot - 1,
        (true, _) => slot + 1,
    }
}
/// Metres of line before a sign from which its symbol can be read (2.25: before, all five from the platform, and
/// the whole code went into the lock seconds after the train left). The signs are some 45 m apart.
const SIGN_REVEAL: f32 = 25.;
const BOILER_HOLD: u32 = 15;
/// Hard: of the 14 a press lets off, this much goes into the next boiler along.
const BOILER_COUPLED: f32 = 5.;
const BOILER_VENT: f32 = 14.;
struct BoilerRules {
    paired: bool,
    band: [f32; 2],
    hold: u32,
    rates: &'static [f32],
}
impl BoilerRules {
    // Two stokers each patrol a side, 5.2 m between their wheels. Allow a
    // walking round trip plus time to read and aim. Hard also has to absorb
    // five from the previous valve. Even on easy, waiting runs out of green
    // before the hold completes (20 points of headroom, at least 21 gained).
    fn new(level: Difficulty, people: usize, valves: usize) -> Self {
        let paired = people <= 2 && valves == 4;
        let (band, hold, rates): (_, _, &[f32]) = match (level, paired) {
            (Difficulty::Easy, true) => ([30., 70.], 10, &[2.1, 2.2, 2.3]),
            (Difficulty::Normal, true) => ([35., 65.], BOILER_HOLD, &[2.2, 2.3, 2.4]),
            (Difficulty::Hard, true) => ([36., 64.], 20, &[1.2, 1.3, 1.4]),
            (Difficulty::Easy, false) => ([30., 70.], 10, &[2., 3., 4., 5.]),
            (Difficulty::Normal, false) => ([*BOILER_BAND.start(), *BOILER_BAND.end()], BOILER_HOLD, &[3., 4., 5., 6., 7.]),
            (Difficulty::Hard, false) => ([40., 60.], 20, &[3., 4., 5., 6., 7., 8.]),
        };
        Self { paired, band, hold, rates }
    }
    fn rate(&self, draw: usize) -> f32 {
        self.rates[draw % self.rates.len()]
    }
}
// A reading just outside the target band must never indicate that a hold is counting.
fn gauge_reading(p: f32, band: [f32; 2]) -> i32 {
    if p < band[0] { p.floor() as i32 } else if p > band[1] { p.ceil() as i32 } else { p.round() as i32 }
}
struct Run {
    team: u8,
    // Members in spawn-slot order, as they were when the room began.
    slots: Vec<i32>,
    started: u64,
    hint: bool,
    mistakes: u32,
    state: PuzzleState,
    level: Difficulty,
    /// Seconds this run has, and after which the hint shows by itself (never: None).
    limit: u32,
    /// Seconds the host has added to it (quest_time.rs).
    added: u32,
    hint_after: Option<u32>,
    /// Seconds taken off the clock by mistakes (hard).
    penalty: u32,
    /// Over, and the team is seeing the payoff (or the fail) before it goes back (quest_score.rs).
    ended: Option<Ended>,
}
impl Run {
    /// A mistake: counted, and on hard it costs time.
    fn miss(&mut self) {
        self.mistakes += 1;
        if self.level == Difficulty::Hard {
            self.penalty += FINE;
        }
    }
    /// A slip is forgiven on easy: the mistake is counted, what was done stays done.
    fn forgiving(&self) -> bool {
        self.level == Difficulty::Easy
    }
}
#[derive(Default)]
pub(crate) struct Quest {
    /// Team of each player, 1..=MAX_TEAMS.
    teams: BTreeMap<i32, u8>,
    names: [String; MAX_TEAMS],
    runs: Vec<Option<Run>>,
    results: Vec<QuestResult>,
    // Number evicted from this session’s rolling result list.
    result_offset: usize,
    /// Rooms solved toward midnight, and how many strike it (the host's, `QUEST_GOAL` until set).
    solved: u32,
    goal: u8,
    struck: u64,
    /// Best solve of each room (by id) this evening, and of all time (kept through a reset).
    records: BTreeMap<String, RoomRecord>,
    alltime: BTreeMap<String, RoomRecord>,
    seed: u64,
    scores: BTreeMap<i32, Score>,
    // Matches are live only. The points they earn survive a restart with the evening.
    party: party::Party,
    hunt: Option<Hunt>,
    hunt_round: u32,
    board: bool,
    coin: Option<MapCoin>,
    /// Tick the next coin comes out at (0: not yet drawn).
    coin_next: u64,
    coin_round: u32,
    /// The last coin picked up: (round, by whom).
    coin_taken: (u32, i32),
    /// Where coins may come out (see `coin_survey`), measured the first time one is wanted.
    coin_ground: Option<Vec<Vector>>,
    /// The coins draw from their own sequence: when and where one comes out changes nothing the rooms draw.
    coin_seed: u64,
    /// People who had a team or a score and are not here now: after a restart, or gone for a moment.
    returning: Vec<SavedPerson>,
    /// The level rooms are started at (a setting of the evening: a reset keeps it).
    difficulty: Difficulty,
    /// The host's last presses for more time, by (actor, press): each is served once.
    time_presses: std::collections::VecDeque<(i32, u32)>,
}
impl Quest {
    pub(crate) fn new(rooms: usize, seed: u64) -> Self {
        Self { runs: (0..rooms).map(|_| None).collect(), seed: seed | 1, goal: QUEST_GOAL, coin_seed: seed.rotate_left(29) ^ 0x9E37_79B9_7F4A_7C15 | 1, ..Default::default() }
    }
    fn random(&mut self, below: usize) -> usize {
        xorshift(&mut self.seed, below)
    }
    fn floor_path(&mut self, cols: usize, rows: usize, level: Difficulty, half: u8) -> Vec<bool> {
        self.floor_redraw(cols, rows, level, half, &[])
    }
    fn coin_random(&mut self, below: usize) -> usize {
        xorshift(&mut self.coin_seed, below)
    }
    /// The numbers 0..n in a drawn order.
    fn shuffle(&mut self, n: usize) -> Vec<u8> {
        let mut pool: Vec<u8> = (0..n as u8).collect();
        let mut out = Vec::new();
        while !pool.is_empty() {
            let pick = self.random(pool.len());
            out.push(pool.swap_remove(pick));
        }
        out
    }
    fn members(&self, team: u8) -> Vec<i32> {
        self.teams.iter().filter(|(_, t)| **t == team).map(|(a, _)| *a).collect()
    }
    // Team numbers are reused on every deal. An absent guest keeps their wallet
    // and score, but never inherits a place in the newly dealt team.
    fn forget_absent_teams(&mut self) {
        self.returning.iter_mut().for_each(|p| p.team = 0);
        self.returning.retain(|p| (p.points, p.finds, p.rooms, p.spent, p.coins) != (0, 0, 0, 0, 0));
    }
    fn running(&self, team: u8) -> Option<usize> {
        self.runs.iter().position(|r| r.as_ref().is_some_and(|r| r.team == team || matches!(&r.state, PuzzleState::Curling(c) if c.rival == team)))
    }
}
impl Room {
    // The owner motion channel carries role data even when a reliable room
    // patch is waiting for retransmission. Repeat the released clock, never
    // the path. A fall changes the route without changing the crossing.
    fn floor_clock(&self, actor: i32, player: &Player) -> Option<Value> {
        let run = self.quest.runs.get(player.wing?)?.as_ref()?;
        let PuzzleState::Floor { half, fell, lamp, .. } = &run.state else { return None };
        if run.level != Difficulty::Hard || run.ended.is_some() || self.tick < lamp.started
            || player.role.visit.is_some() || !run.slots.contains(&actor) {
            return None;
        }
        Some(json!([run.started, half, fell[1], lamp.started]))
    }

    /// In a room, waiting at its door or on the way to it with their team, or out on the host's hunt (which is everybody's).
    fn quest_playing(&self, actor: i32) -> bool {
        self.quest.teams.get(&actor).is_some_and(|t| self.quest.running(*t).is_some())
            || self.quest.runs.iter().flatten().any(|r| r.slots.contains(&actor))
            || self.quest.hunt.as_ref().is_some_and(|h| h.over == 0)
    }

    /// A team is riding for its room: the train's direction is not anybody's to change.
    pub(crate) fn quest_voyage(&self) -> bool {
        self.map.quest.as_ref().is_some_and(|q| q.rooms.iter().zip(&self.quest.runs).any(|(def, run)| run.is_some() && matches!(def.puzzle, PuzzleDef::Voyage { .. })))
    }
    /// Somebody of a quest team sits in the train (the host seats the teams that wait their turn there).
    pub(crate) fn quest_team_aboard(&self) -> bool {
        self.activities.berths.iter().any(|b| *b != 0 && self.quest.teams.contains_key(b))
    }
    fn quest_def(&self) -> Result<&QuestDef> {
        self.map.quest.as_ref().ok_or("quest_unavailable".into())
    }
    /// "A job for everyone" (2.25): station `station` of a room (a valve, a bell) belongs to one member, dealt
    /// round the members in the room in spawn-slot order (alone, all are yours; one leaves, theirs are dealt again).
    fn quest_owner(&self, index: usize, run: &Run, station: usize) -> i32 {
        let present: Vec<i32> = run.slots.iter().copied().filter(|a| self.players.get(a).is_some_and(|p| p.wing == Some(index) && p.role.visit.is_none())).collect();
        if present.is_empty() { 0 } else { present[station % present.len()] }
    }
    fn quest_owners(&self, index: usize, run: &Run, stations: usize) -> Vec<i32> {
        (0..stations).map(|k| self.quest_owner(index, run, k)).collect()
    }
    fn quest_room(&self, id: &str) -> Result<usize> {
        self.quest_def()?.rooms.iter().position(|r| r.id == id).ok_or("unknown_room".into())
    }
    /// The only way a player changes place. `room` is the wing room they are
    /// now in, or None for the estate.
    fn warp(&mut self, actor: i32, pos: Vector, room: Option<usize>) {
        let Some(p) = self.players.get_mut(&actor) else { return };
        if let Some(s) = p.seat.take() {
            self.seats[s] = 0;
        }
        self.activities.detach(actor);
        p.grab = None;
        p.motor = Default::default();
        p.input = None;
        p.jump_pending = false;
        p.jump_held = false;
        p.jump_buffer = 0.;
        p.tumble_pending = false;
        if p.tumble.is_some() {
            crate::world::untumble(p, &mut self.physics);
        }
        p.crouched = false;
        p.crawling = false;
        p.wing = room;
        p.mine = false;
        // A host's visit (host_visit.rs) ends with any other move; role_visit sets it again after its own.
        if p.role.visit.take().is_some() {
            p.role.return_position = None;
        }
        p.warp = p.warp.wrapping_add(1);
        (p.high, p.aloft_now, p.gliding) = (false, false, false);
        p.role.follow = 0;
        let flying = p.role.flying;
        let body = &mut self.physics.bodies[p.body];
        body.set_body_type(if flying { RigidBodyType::KinematicPositionBased } else { RigidBodyType::Dynamic }, true);
        body.set_rotation(Rotation::IDENTITY, true);
        body.set_translation(pos, true);
        body.set_linvel(Vector::ZERO, true);
        crate::world::reshape(p, &mut self.physics, crate::world::standing());
        self.revision += 1;
    }
    /// A clear arrival anchor in the hall, or any anchor if all are taken.
    fn hall_point(&self, actor: i32) -> Vector {
        let spot = |i: usize| self.map.point(self.map.arrivals[i]) + Vector::Y * 0.4;
        (0..self.map.arrivals.len())
            .map(spot)
            .find(|pos| self.role_clear(actor, *pos))
            .unwrap_or_else(|| spot(actor.unsigned_abs() as usize % self.map.arrivals.len()))
    }
    fn quest_to_hall(&mut self, actor: i32) {
        let pos = self.hall_point(actor);
        self.warp(actor, pos, None);
    }
    fn quest_to_train(&mut self, actor: i32) -> Result<()> {
        // Teams wait in the trailing carriages; the first one stays free for anyone boarding from the platform.
        let berth = (4..crate::activities::BERTH_COUNT).chain(0..4).find(|b| self.activities.berths[*b] == 0).ok_or("train_full")?;
        let (pos, _) = self.activities.rider(&self.map, berth);
        self.warp(actor, pos + Vector::from_array(self.map.origin), None);
        self.activities.berths[berth] = actor;
        let p = &self.players[&actor];
        self.physics.bodies[p.body].set_body_type(RigidBodyType::KinematicPositionBased, true);
        Ok(())
    }
    /// What of the evening is worth keeping across a restart, if anything.
    pub(crate) fn evening_saved(&self) -> Option<SavedEvening> {
        let quest = self.map.quest.as_ref()?;
        let mut people = Vec::new();
        for (actor, p) in &self.players {
            let team = self.quest.teams.get(actor).copied().unwrap_or(0);
            let score = self.quest.scores.get(actor);
            if team != 0 || score.is_some() {
                people.push(SavedPerson { name: p.name.clone(), team, points: score.map_or(0, |s| s.points), finds: score.map_or(0, |s| s.finds), rooms: score.map_or(0, |s| s.rooms), spent: score.map_or(0, |s| s.spent), coins: score.map_or(0, |s| s.coins) });
            }
        }
        // A team reservation records only the team at disconnect. Merge its
        // owner's current scoreboard line into the same checkpoint entry.
        let present = people.len();
        people.extend_from_slice(&self.quest.returning);
        for (actor, s) in &self.quest.scores {
            if self.players.contains_key(actor) {
                continue;
            }
            if let Some(p) = people[present..].iter_mut().find(|p| p.name == s.name) {
                (p.points, p.finds, p.rooms, p.spent, p.coins) = (s.points, s.finds, s.rooms, s.spent, s.coins);
            } else {
                people.push(SavedPerson { name: s.name.clone(), team: 0, points: s.points, finds: s.finds, rooms: s.rooms, spent: s.spent, coins: s.coins });
            }
        }
        let evening = SavedEvening {
            minutes: self.quest_clock(),
            solved: (self.quest.solved > 0).then_some(self.quest.solved),
            goal: (self.quest.goal != QUEST_GOAL).then_some(self.quest.goal),
            struck: self.quest.struck != 0,
            records: self.quest.records.values().cloned().collect(),
            alltime: self.quest.alltime.values().cloned().collect(),
            board: self.quest.board,
            team_names: self.quest.names.to_vec(),
            results: self
                .quest
                .results
                .iter()
                .map(|r| SavedResult { team: r.team, room: quest.rooms[r.room].id.clone(), outcome: r.outcome as u8, seconds: r.seconds, mistakes: r.mistakes, level: r.level, points: r.points })
                .collect(),
            people,
            difficulty: self.quest.difficulty,
            snow_fight: self.snow.fight,
        };
        (evening.minutes > 0 || evening.solved.is_some() || evening.goal.is_some() || !evening.alltime.is_empty() || evening.board || !evening.results.is_empty() || !evening.people.is_empty() || evening.team_names.iter().any(|n| !n.is_empty()) || !evening.difficulty.is_normal() || !snow_fight_is_normal(&evening.snow_fight)).then_some(evening)
    }
    pub(crate) fn evening_restore(&mut self, evening: SavedEvening) -> Result<()> {
        if evening.minutes > QUEST_GOAL
            || evening.goal.is_some_and(|g| !GOAL_RANGE.contains(&g))
            || evening.solved.is_some_and(|s| s > 9999)
            || evening.records.len() > 64
            || evening.alltime.len() > 64
            || !evening.records.iter().chain(&evening.alltime).all(RoomRecord::valid)
            || evening.team_names.len() > MAX_TEAMS
            || evening.team_names.iter().any(|n| n.chars().count() > 24)
            || evening.results.len() > 128
            || evening.people.len() > 1024
            || evening.people.iter().any(|p| p.team as usize > MAX_TEAMS || p.name.chars().count() > 64 || !(-9999..=9999).contains(&p.points))
            || evening.snow_fight > 3
        {
            return Err("invalid_saved_evening".into());
        }
        self.snow.fight = evening.snow_fight;
        let Some(quest) = self.map.quest.as_ref() else { return Ok(()) };
        // A checkpoint from before 2.25 knows only the clock face: twelve solved rooms to midnight, then.
        self.quest.solved = evening.solved.unwrap_or(evening.minutes as u32);
        self.quest.goal = evening.goal.unwrap_or(QUEST_GOAL);
        // Midnight struck before the restart is not struck again (the estate's stamps are its own).
        self.quest.struck = u64::from(evening.struck || (evening.solved.is_none() && evening.minutes >= QUEST_GOAL));
        // (2.25: records of a room that is no longer in the map go with it, as its results do below.)
        let here = |r: &RoomRecord| quest.rooms.iter().any(|d| d.id == r.room);
        self.quest.records = evening.records.into_iter().filter(here).map(|r| (r.room.clone(), r)).collect();
        self.quest.alltime = evening.alltime.into_iter().filter(here).map(|r| (r.room.clone(), r)).collect();
        self.quest.board = evening.board;
        self.quest.difficulty = evening.difficulty;
        for (slot, name) in evening.team_names.into_iter().enumerate() {
            self.quest.names[slot] = name;
        }
        // A room that is no longer in the map takes its results with it.
        self.quest.results = evening
            .results
            .into_iter()
            .filter_map(|r| {
                let room = quest.rooms.iter().position(|d| d.id == r.room)?;
                let outcome = match r.outcome {
                    0 => Outcome::Solved,
                    1 => Outcome::Timeout,
                    _ => Outcome::Skipped,
                };
                Some(QuestResult { team: r.team, room, outcome, seconds: r.seconds, mistakes: r.mistakes, level: r.level, points: r.points, added: 0 })
            })
            .collect();
        self.quest.returning = evening.people;
        Ok(())
    }
    /// Somebody has come in: if the evening knows the name, they have their team and their points back.
    pub(crate) fn evening_rejoin(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        // Connections can reuse a positive actor number. Keep a displaced
        // guest on the board under a free negative key until they return.
        let move_score = |quest: &mut Quest, from: i32, to: i32| {
            if let Some(score) = quest.scores.remove(&from) {
                quest.scores.insert(to, score);
                if let Some(hunt) = &mut quest.hunt {
                    for item in &mut hunt.items {
                        if item.found == from {
                            item.found = to;
                        }
                    }
                }
            }
        };
        if self.quest.scores.get(&actor).is_some_and(|s| s.name != name) {
            let away = self.quest.scores.keys().next().copied().unwrap_or(0).min(0) - 1;
            move_score(&mut self.quest, actor, away);
        }
        // A score left on the board by this name, from before they dropped out.
        if let Some(old) = self.quest.scores.iter().find(|(a, s)| !self.players.contains_key(a) && s.name == name).map(|(a, _)| *a) {
            move_score(&mut self.quest, old, actor);
        }
        let Some(at) = self.quest.returning.iter().position(|p| p.name == name) else { return };
        let person = self.quest.returning.swap_remove(at);
        if (1..=MAX_TEAMS as u8).contains(&person.team) {
            self.quest.teams.insert(actor, person.team);
        }
        if (person.points, person.finds, person.rooms, person.spent, person.coins) != (0, 0, 0, 0, 0) && !self.quest.scores.contains_key(&actor) {
            self.quest.scores.insert(actor, Score { name, points: person.points, finds: person.finds, rooms: person.rooms, spent: person.spent, coins: person.coins });
        }
    }
    /// What somebody has left to spend at the stall.
    pub(crate) fn tokens(&self, actor: i32) -> u32 {
        let score = self.quest.scores.get(&actor);
        (TOKENS_AT_THE_DOOR + score.map_or(0, |s| 2 * s.finds + s.rooms + s.coins)).saturating_sub(score.map_or(0, |s| s.spent))
    }
    /// One more coin in somebody's purse (an old find of the fox's).
    pub(crate) fn coin_given(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        self.quest.scores.entry(actor).or_insert(Score { name, ..Default::default() }).coins += 1;
    }
    pub(crate) fn token_spend(&mut self, actor: i32) -> Result<()> {
        if self.tokens(actor) == 0 {
            return Err("no_tokens".into());
        }
        let name = self.players.get(&actor).ok_or("not_joined")?.name.clone();
        self.quest.scores.entry(actor).or_insert(Score { name, ..Default::default() }).spent += 1;
        Ok(())
    }
    pub(crate) fn quest_leave(&mut self, actor: i32, name: &str) {
        // Their place in the team waits for them (the score stays on the board by itself).
        if let Some(team) = self.quest.teams.get(&actor).copied() {
            self.quest.returning.retain(|p| p.name != name);
            if self.quest.returning.len() < 1024 {
                self.quest.returning.push(SavedPerson { name: name.to_owned(), team, points: 0, finds: 0, rooms: 0, spent: 0, coins: 0 });
            }
        }
        self.quest.teams.remove(&actor);
        for p in self.players.values_mut() {
            if p.role.follow == actor {
                p.role.follow = 0;
            }
        }
    }
    pub fn quest_command(&mut self, actor: i32, command: QuestCommand) -> Result<()> {
        match command {
            QuestCommand::PartyJoin { join } => return self.party_join(actor, join),
            QuestCommand::Goods { k } => return self.goods_command(actor, k),
            QuestCommand::Bar { k } => return self.bar_command(actor, k),
            QuestCommand::Fox { k } => return self.fox_command(actor, k),
            QuestCommand::Postcards { allow } => return self.postcards_allow(actor, allow),
            QuestCommand::Salutes { allow } => return self.salutes_allow(actor, allow),
            QuestCommand::Tree { k } => return self.tree_act(actor, k),
            QuestCommand::Present { k } => return self.present_act(actor, k),
            QuestCommand::PartyCatch { target } => return self.party_catch(actor, target),
            QuestCommand::RoleSet { what, on } => return self.role_set(actor, what, on),
            QuestCommand::FloorReady { begun, swap: deadline } => {
                // Only the sender can confirm their own place in this opening.
                // Ignore late arrivals after a redraw, timeout or return to the hall.
                let player = self.players.get(&actor).ok_or("not_joined")?;
                let Some(index) = player.wing else { return Ok(()) };
                let Some(run) = self.quest.runs[index].as_mut() else { return Ok(()) };
                if player.role.visit.is_none() && run.started == begun && run.ended.is_none() {
                    if let PuzzleState::Floor { lamp, .. } = &mut run.state {
                        if lamp.started == deadline && lamp.waiting.contains(&actor) {
                            lamp.waiting.retain(|who| *who != actor);
                            self.revision += 1;
                        }
                    }
                }
                return Ok(());
            }
            _ => {}
        }
        if let QuestCommand::JailWork { k } = command {
            return self.jail_work(actor, k);
        }
        if let QuestCommand::JailMe { seconds } = command {
            return self.jail_self(actor, seconds);
        }
        if matches!(command, QuestCommand::JailOut) {
            return self.jail_self_out(actor);
        }
        if let QuestCommand::JailVisit { actor: whom } = command {
            return self.jail_call(actor, whom);
        }
        if let QuestCommand::Ping { ms, loss, r#mod } = command {
            if !self.mod_heard(actor, r#mod.as_deref()) { return Ok(()); }
            return self.ping_report(actor, ms, loss);
        }
        // (2.31) The score ledger's older lines: the host anybody's, a guest only their own (score_ledger.rs).
        if let QuestCommand::Ledger { before, name } = command {
            return self.ledger_request(actor, before, name);
        }
        // (2.31) Karaoke: guests ask, vote and react too; its own permissions (karaoke.rs).
        let command = match command { QuestCommand::Karaoke { k } => return self.karaoke_command(actor, k), QuestCommand::Evening { e } => return self.evening_command(actor, e), c => c };
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        let team_ok = |t: u8| (1..=MAX_TEAMS as u8).contains(&t);
        if self.quest.party.running() {
            let conflict = match &command {
                QuestCommand::Hunt { .. } => true,
                QuestCommand::Deal { .. } | QuestCommand::Gather => self.quest.party.phase() != "signup",
                QuestCommand::Home { actor } => self.quest.party.active(*actor),
                QuestCommand::Start { team, .. } | QuestCommand::Send { team, .. } =>
                    self.quest.members(*team).iter().any(|a| self.quest.party.active(*a)),
                _ => false,
            };
            if conflict { return Err("party_running".into()); }
        }
        match command {
            QuestCommand::Goods { .. } | QuestCommand::Bar { .. } | QuestCommand::Fox { .. } | QuestCommand::Postcards { .. } | QuestCommand::Tree { .. } | QuestCommand::Present { .. } | QuestCommand::Salutes { .. } | QuestCommand::PartyJoin { .. } | QuestCommand::PartyCatch { .. } | QuestCommand::FloorReady { .. } | QuestCommand::RoleSet { .. } => unreachable!("handled above"),
            QuestCommand::PartyOpen { mode, seconds } => {
                self.quest_def()?;
                if self.quest.hunt.as_ref().is_some_and(|h| h.over == 0) {
                    return Err("hunt_running".into());
                }
                self.quest.party.open(&mode, seconds, self.tick)?;
            }
            QuestCommand::PartyStart { actors } => self.party_start(actors)?,
            QuestCommand::PartyStop => self.quest.party.stop(),
            QuestCommand::Visit { room } => return self.role_visit(actor, &room),
            QuestCommand::Back => return self.role_back(actor),
            QuestCommand::Assign { actor: who, team } => {
                if !self.players.contains_key(&who) {
                    return Err("not_joined".into());
                }
                if team != 0 && !team_ok(team) {
                    return Err("invalid_team".into());
                }
                if self.quest.teams.get(&who).is_some_and(|t| self.quest.running(*t).is_some()) {
                    return Err("team_is_playing".into());
                }
                if team != 0 && self.quest.running(team).is_some() {
                    return Err("team_is_playing".into());
                }
                if team == 0 {
                    self.quest.teams.remove(&who);
                } else {
                    self.quest.teams.insert(who, team);
                }
            }
            QuestCommand::Deal { size } => {
                if !(1..=8).contains(&size) {
                    return Err("invalid_size".into());
                }
                if self.quest.runs.iter().any(Option::is_some) {
                    return Err("team_is_playing".into());
                }
                let guests: Vec<i32> = self.players.iter().filter(|(a, p)| p.role.kind.plays() && !self.is_jailed(**a)).map(|(a, _)| *a).collect();
                if guests.len().div_ceil(size as usize) > MAX_TEAMS {
                    return Err("too_many_teams".into());
                }
                let jail = &self.jail.inside;
                self.quest.teams.retain(|a, _| jail.contains_key(a));
                self.quest.forget_absent_teams();
                let kept = std::mem::take(&mut self.quest.teams);
                for (i, who) in guests.into_iter().enumerate() {
                    self.quest.teams.insert(who, (i / size as usize) as u8 + 1);
                }
                // A prisoner's team stays theirs while there is room in it.
                for (who, team) in kept {
                    if self.quest.members(team).len() < size as usize {
                        self.quest.teams.insert(who, team);
                    }
                }
            }
            QuestCommand::Aboard => {
                let (mut teams, mut seated) = (0, 0);
                for team in 1..=MAX_TEAMS as u8 {
                    let members = self.free_members(team);
                    if members.is_empty() || self.quest.running(team).is_some() || members.iter().any(|a| self.quest.party.active(*a)) {
                        continue;
                    }
                    teams += 1;
                    // A team that does not fit as a whole stays where it is.
                    if self.activities.berths.iter().filter(|b| **b == 0 || members.contains(b)).count() < members.len() {
                        continue;
                    }
                    for who in members {
                        if !self.activities.berths.contains(&who) {
                            self.quest_to_train(who)?;
                        }
                    }
                    seated += 1;
                }
                if teams == 0 { return Err("no_free_team".into()); }
                if seated == 0 { return Err("train_full".into()); }
            }
            QuestCommand::Rename { team, name } => {
                if !team_ok(team) || name.chars().count() > 24 || name.chars().any(char::is_control) {
                    return Err("invalid_team".into());
                }
                self.quest.names[team as usize - 1] = name;
            }
            QuestCommand::Send { team, place } => {
                if !team_ok(team) {
                    return Err("invalid_team".into());
                }
                if self.quest.running(team).is_some() {
                    return Err("team_is_playing".into());
                }
                let members = self.free_members(team);
                match place.as_str() {
                    "hall" => members.into_iter().for_each(|who| self.quest_to_hall(who)),
                    "train" => {
                        if self.activities.berths.iter().filter(|b| **b == 0 || members.contains(b)).count() < members.len() {
                            return Err("train_full".into());
                        }
                        for who in members {
                            if !self.activities.berths.contains(&who) {
                                self.quest_to_train(who)?;
                            }
                        }
                    }
                    _ => return Err("unknown_place".into()),
                }
            }
            QuestCommand::Start { team, room } => {
                let index = self.quest_room(&room)?;
                if !team_ok(team) {
                    return Err("invalid_team".into());
                }
                let members = self.free_members(team);
                let map = self.map.clone();
                let def = &map.quest.as_ref().unwrap().rooms[index];
                if members.is_empty() {
                    return Err("empty_team".into());
                }
                if members.len() > def.spawns.len() {
                    return Err("team_too_large".into());
                }
                if members.len() < def.min {
                    return Err("team_too_small".into());
                }
                if self.quest.runs[index].is_some() {
                    // 2.25: a second team started into a curling room that is warming up plays the first.
                    if matches!(def.puzzle, PuzzleDef::Curling { .. }) && self.quest.running(team).is_none() && self.curling_join(index, team, &members)? {
                        return Ok(());
                    }
                    return Err("room_busy".into());
                }
                if self.quest.running(team).is_some() {
                    return Err("team_is_playing".into());
                }
                if matches!(def.puzzle, PuzzleDef::Voyage { .. }) {
                    // The ride starts from the home platform, with a place for everyone.
                    let track = crate::activities::Track::new(&self.map);
                    if self.activities.speed > 0.05 || track.delta(self.activities.progress, 0.).abs() > 0.3 {
                        return Err("train_away".into());
                    }
                    if self.activities.berths.iter().filter(|b| **b == 0 || members.contains(b)).count() < members.len() {
                        return Err("train_full".into());
                    }
                }
                self.quest_start(team, index, &members);
            }
            QuestCommand::Hint { room } => {
                let index = self.quest_room(&room)?;
                self.quest.runs[index].as_mut().ok_or("room_idle")?.hint = true;
            }
            QuestCommand::Time { room, seconds, press, begun } => return self.quest_add_time(actor, &room, seconds, press, begun),
            QuestCommand::Skip { room } => {
                let index = self.quest_room(&room)?;
                let Some(run) = self.quest.runs[index].as_ref() else { return Err("room_idle".into()) };
                // (In-game check only: the team named by RED_QUEST_SKIP_SOLVES has its skip count as a solve, so every
                // room's payoff can be filmed. Unset on the real server.)
                let solve = run.ended.is_none() && skip_solves() == Some(run.team);
                self.quest_finish(index, if solve { Outcome::Solved } else { Outcome::Skipped });
            }
            QuestCommand::Gift { kind, count, to, team, actor: target, press } => return self.festive_gift(actor, kind, count, to, team, target, press),
            QuestCommand::Coins { delta, to, actor: target, press } => return self.host_coins(actor, delta, to, target, press),
            QuestCommand::Title { actor: target, text, colour, press } => return self.title_set(actor, target, &text, colour, press),
            QuestCommand::Reset => {
                self.quest_def()?;
                self.evening_clear();
                self.wishes_clear();
                self.hour.forget_laps();
                self.jail_release_all();
                for index in 0..self.quest.runs.len() {
                    if self.quest.runs[index].is_some() {
                        self.quest_finish(index, Outcome::Skipped);
                    }
                }
                let stray: Vec<i32> = self.players.iter().filter(|(_, p)| (p.wing.is_some() || p.mine) && !p.role.flying).map(|(a, _)| *a).collect();
                stray.into_iter().for_each(|who| self.quest_to_hall(who));
                let (seed, difficulty, goal) = (self.quest.seed, self.quest.difficulty, self.quest.goal);
                let hunt_round = self.quest.hunt_round;
                let (alltime, records, scores) = (std::mem::take(&mut self.quest.alltime), std::mem::take(&mut self.quest.records), std::mem::take(&mut self.quest.scores));
                // People away keep their points, not their team.
                self.quest.forget_absent_teams();
                let returning = std::mem::take(&mut self.quest.returning);
                self.quest = Quest::new(self.quest.runs.len(), seed);
                self.quest.hunt_round = hunt_round;
                // A reset starts the rooms, teams, results and clock again. The settings of the evening, the points and
                // the records outlive it (2.25, owner: only «Сбросить очки» clears those).
                (self.quest.difficulty, self.quest.goal, self.quest.alltime, self.quest.records, self.quest.scores, self.quest.returning) = (difficulty, goal, alltime, records, scores, returning);
                // (2.34.29) The evening's stage passes go with it (the lock itself stays, as the hush does).
                if !self.host_hall.passes.is_empty() {
                    self.host_hall.passes.clear();
                    self.stage_fence_step();
                }
            }
            QuestCommand::Fireworks { seconds } => {
                if !(8..=60).contains(&seconds) {
                    return Err("fireworks_duration".into());
                }
                if self.tick < self.fireworks_until {
                    return Err("fireworks_running".into());
                }
                // Includes the lead-in and the last falling embers (Mod/HallFireworks.cs).
                self.fireworks_seconds = seconds;
                self.fireworks_until = self.tick + crate::ticks(f64::from(seconds));
            }
            QuestCommand::Finale => {
                self.quest_def()?;
                self.quest_strike();
            }
            QuestCommand::Goal { rooms } => {
                self.quest_def()?;
                self.quest_goal(rooms)?;
            }
            QuestCommand::Hunt { count } => {
                let spots = self.quest_def()?.hunt.clone();
                if self.quest.hunt.as_ref().is_some_and(|h| h.over == 0) {
                    return Err("hunt_running".into());
                }
                if !(1..=8).contains(&count) {
                    return Err("invalid_count".into());
                }
                // Where something can really lie right now: free air at the spot, a surface under it,
                // and nobody close enough to be handed the find.
                let people: Vec<Vector> = self.players.values().filter(|p| p.wing.is_none() && !p.role.flying).map(|p| self.physics.bodies[p.body].translation()).collect();
                let mut open: Vec<(usize, Vector, bool)> = Vec::new();
                for index in 0..spots.len() {
                    let Some(at) = self.hunt_place(index) else { continue };
                    open.push((index, at, people.iter().all(|p| p.distance(at) > HUNT_REVEAL + 3.)));
                }
                let mut items = Vec::new();
                for far in [true, false] {
                    let mut pool: Vec<_> = open.iter().filter(|o| o.2 == far && !items.iter().any(|i: &HuntItem| i.spot == o.0)).cloned().collect();
                    while items.len() < count as usize && !pool.is_empty() {
                        let pick = self.quest.random(pool.len());
                        let (spot, at, _) = pool.swap_remove(pick);
                        items.push(HuntItem { spot, at, found: 0, seen: false });
                    }
                }
                if items.is_empty() {
                    return Err("no_hiding_places".into());
                }
                self.quest.hunt_round += 1;
                let kind = self.quest.random(HUNT_KINDS);
                self.quest.hunt = Some(Hunt { kind, items, started: self.tick, hint: false, over: 0 });
            }
            QuestCommand::HuntStop => {
                let tick = self.tick.max(1);
                let hunt = self.quest.hunt.as_mut().filter(|h| h.over == 0).ok_or("hunt_idle")?;
                hunt.over = tick;
            }
            QuestCommand::HuntClear { round } => {
                // A delayed confirmation from another host must never clear the next round.
                if self.quest.hunt_round != round || self.quest.hunt.is_none() {
                    return Err("hunt_changed".into());
                }
                self.quest.hunt = None;
            }
            QuestCommand::HuntHint => {
                self.quest.hunt.as_mut().filter(|h| h.over == 0).ok_or("hunt_idle")?.hint = true;
            }
            QuestCommand::Score { actor: who, delta } => {
                let by = self.host_name(actor);
                self.quest_score(who, |was| was + delta, (-9999..=9999).contains(&delta), PointSource::new("host", format!("{delta:+}"), by))?
            }
            QuestCommand::ScoreSet { actor: who, points } => {
                let by = self.host_name(actor);
                self.quest_score(who, |_| points, (0..=9999).contains(&points), PointSource::new("host", format!("={points}"), by))?
            }
            QuestCommand::ScoresReset { records } => {
                let by = self.host_name(actor);
                self.ledger_reset(if records { "scores_records" } else { "scores" }, by);
                self.quest.scores.clear();
                // And the points of people who are away (they would bring them back on return).
                // Spent tokens too, as for people here (their whole line goes), so nobody comes back owing the stall.
                self.quest.returning.iter_mut().for_each(|p| (p.points, p.finds, p.rooms, p.spent, p.coins) = (0, 0, 0, 0, 0));
                if records {
                    self.quest.records.clear();
                    self.quest.alltime.clear();
                }
            }
            QuestCommand::AlltimeReset => self.quest.alltime.clear(),
            QuestCommand::Board { show } => {
                self.quest_def()?;
                self.quest.board = show;
            }
            QuestCommand::Gain { actor: who, gain } => {
                if gain > 100 {
                    return Err("invalid_gain".into());
                }
                self.players.get_mut(&who).ok_or("not_joined")?.gain = gain;
            }
            QuestCommand::Home { actor: who } => {
                if !self.players.contains_key(&who) {
                    return Err("not_joined".into());
                }
                if self.is_jailed(who) {
                    self.jail_release(who, "freed");
                } else {
                    self.quest_to_hall(who);
                }
            }
            QuestCommand::Gather => {
                let hall = self.map.point([0., 0., 0.]);
                let stray: Vec<i32> = self
                    .players
                    .iter()
                    .filter(|(who, p)| {
                        let at = self.physics.bodies[p.body].translation() - hall;
                        // Guests only: the host, the DJ and the operator are where their part of the evening has
                        // them, landed or not; one of them is sent with `Home` when that is meant.
                        p.role.kind.plays() && p.wing.is_none() && !p.mine && !self.is_jailed(**who) && !p.role.flying && !self.activities.riding(who) && (at.x.abs() > 7.5 || at.z.abs() > 7.5)
                    })
                    .map(|(who, _)| *who)
                    .collect();
                for who in stray {
                    self.quest_to_hall(who);
                }
            }
            QuestCommand::Jail { actor: who, seconds, press } => return self.jail(actor, who, seconds, press),
            QuestCommand::JailFree { actor: who } => return self.jail_free(actor, who),
            QuestCommand::JailEscape { on } => return self.escape_allow(actor, on),
            QuestCommand::JailWipe => return self.slate_wipe(actor),
            QuestCommand::Remove { actor: who, reason } => self.kick(actor, who, &reason)?,
            QuestCommand::JailWork { k } => return self.jail_work(actor, k),
            QuestCommand::JailMe { seconds } => return self.jail_self(actor, seconds),
            QuestCommand::JailOut => return self.jail_self_out(actor),
            QuestCommand::JailVisit { actor: who } => return self.jail_call(actor, who),
            QuestCommand::Ping { ms, loss, .. } => return self.ping_report(actor, ms, loss),
            QuestCommand::Ledger { before, name } => return self.ledger_request(actor, before, name),
            QuestCommand::Difficulty { level } => {
                self.quest_def()?;
                self.quest.difficulty = level;
            }
            QuestCommand::SnowFight { level } => return self.snow_fight(actor, level),
            QuestCommand::HallHush { level } => return self.hall_hush(actor, level),
            QuestCommand::StageLock { on } => return self.stage_lock(actor, on),
            QuestCommand::StagePass { actor: who, name, on } => return self.stage_pass(actor, who, name, on),
            QuestCommand::Karaoke { .. } | QuestCommand::Evening { .. } => unreachable!("handled above"),
        }
        self.revision += 1;
        Ok(())
    }
    fn quest_start(&mut self, team: u8, index: usize, members: &[i32]) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        // The room is put back exactly as authored for every team.
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| def.props.contains(&g.prop)) {
                p.grab = None;
            }
        }
        for prop in &def.props {
            let prop = &self.props[*prop];
            let body = &mut self.physics.bodies[prop.body];
            body.set_position(prop.home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
        }
        let level = self.quest.difficulty;
        // A count at this level: as authored at normal, `easy` and `hard` otherwise. Every value stays
        // within what `QuestDef::valid` accepts for the room.
        let at = |normal: usize, easy: usize, hard: usize| match level {
            Difficulty::Easy => easy,
            Difficulty::Normal => normal,
            Difficulty::Hard => hard,
        };
        let state = match &def.puzzle {
            PuzzleDef::Wardrobe { photo } => {
                // As many distinct costumes as there are members, and one of the six stock faces.
                // A puzzle must remain solvable by guests, including after staff roles change.
                let mut pool: Vec<u8> = (1..=MAX_COSTUME_PRESET).filter(|preset| costume_allowed(*preset, StageRole::Guest)).collect();
                let mut costumes = Vec::new();
                for _ in 0..members.len().min(pool.len()) {
                    let pick = self.quest.random(pool.len());
                    costumes.push(pool.swap_remove(pick));
                }
                costumes.sort();
                // Hard: the face is held for four seconds together, not one.
                let face = 1 + self.quest.random(6);
                let photo = photo.as_ref().map(|p| self.photo_draw(p, &costumes, level));
                PuzzleState::Wardrobe { costumes, face, held: 0, hold: at(1, 1, 4) as u32 * TICK_HZ, photo }
            }
            PuzzleDef::Sequence { buttons, length } => {
                let length = &at(*length, length.saturating_sub(2).max(2), (length + 3).min(12));
                let mut code = Vec::new();
                while code.len() < *length {
                    let next = self.quest.random(buttons.len());
                    // No immediate repeats: a double press would be ambiguous to call out.
                    if code.last() != Some(&next) {
                        code.push(next);
                    }
                }
                PuzzleState::Sequence { code, entered: 0 }
            }
            PuzzleDef::Scale { kind, picks, .. } => {
                let mut pool: Vec<f32> = def.props.iter().filter(|i| &map.props[**i].kind == kind).map(|i| map.props[*i].mass).collect();
                let picks = at(*picks, picks.saturating_sub(1).max(1), (picks + 1).min(pool.len()));
                let mut target = 0.;
                for _ in 0..picks {
                    let pick = self.quest.random(pool.len());
                    target += pool.swap_remove(pick);
                }
                PuzzleState::Scale { target, current: 0., held: 0 }
            }
            PuzzleDef::Deliver { kind, all_hands, .. } => {
                let carried: Vec<usize> = def.props.iter().copied().filter(|i| &map.props[*i].kind == kind).collect();
                if *all_hands {
                    for i in &carried {
                        self.physics.colliders[self.props[*i].collider].set_mass(level.each_carries() * members.len() as f32);
                    }
                }
                PuzzleState::Deliver { placed: 0, total: carried.len() }
            }
            PuzzleDef::Sort { kinds, .. } => {
                let mut pool: Vec<usize> = (0..kinds.len()).collect();
                let mut wants = Vec::new();
                while !pool.is_empty() {
                    let pick = self.quest.random(pool.len());
                    wants.push(pool.swap_remove(pick));
                }
                PuzzleState::Sort { wants, placed: 0, total: def.props.iter().filter(|i| kinds.contains(&map.props[**i].kind)).count(), strict: level == Difficulty::Hard }
            }
            PuzzleDef::Reach { .. } => PuzzleState::Reach { pressed: false },
            PuzzleDef::Floor { cols, rows, .. } => {
                let safe = self.quest.floor_path(*cols, *rows, level, 0);
                let lamp = FloorLamp::opening(level, self.tick, 0, members.iter().copied());
                PuzzleState::Floor { safe, arrived: 0, fell: [-1, 0, 0], half: 0, lamp }
            }
            PuzzleDef::Boiler { valves } => {
                // Draw once. 60 is a multiple of every rate table length, so
                // changing crew size never needs a reroll or a pressure reset.
                let draws = (0..valves.len()).map(|_| self.quest.random(60)).collect();
                PuzzleState::Boiler { pressure: vec![50.; valves.len()], draws, steady: 0 }
            }
            PuzzleDef::Memory { drawers } => {
                // Easy: two pairs fewer, the last drawers stay shut. A mismatched pair shows for
                // three seconds on easy, one and a half at normal, three quarters of one on hard.
                let pairs = at(drawers.len() / 2, (drawers.len() / 2).saturating_sub(2).max(2), drawers.len() / 2);
                let mut pool: Vec<u8> = (0..(pairs * 2) as u8).map(|i| i / 2).collect();
                let mut symbols = Vec::new();
                while !pool.is_empty() {
                    let pick = self.quest.random(pool.len());
                    symbols.push(pool.swap_remove(pick));
                }
                symbols.resize(drawers.len(), LOCKED);
                let peek = match level {
                    Difficulty::Easy => TICK_HZ as u64 * 3,
                    Difficulty::Normal => TICK_HZ as u64 * 3 / 2,
                    Difficulty::Hard => TICK_HZ as u64 * 3 / 4,
                };
                PuzzleState::Memory { matched: symbols.iter().map(|s| *s == LOCKED).collect(), symbols, open: Vec::new(), close_at: 0, peek, streak: 0, glimpse: None }
            }
            PuzzleDef::Mirrors { mirrors, .. } => {
                // Start from the answer and turn mirrors as a player would, so
                // the drawn position can always be undone.
                let n = mirrors.len();
                let target: Vec<u8> = (0..n).map(|_| self.quest.random(4) as u8).collect();
                let mut angle = target.clone();
                // Fixing the mirrors one after another from the first leaves the last one two
                // quarters off exactly when the last was turned an odd number of times here (n odd),
                // and that takes a trick to undo. Easy never asks for it, hard always does.
                while angle == target {
                    for i in 0..n {
                        let turns = match level {
                            Difficulty::Easy if i + 1 == n => 0,
                            Difficulty::Hard if i + 1 == n => 1 + 2 * self.quest.random(2),
                            _ => self.quest.random(4),
                        };
                        for _ in 0..turns {
                            angle[i] = (angle[i] + 1) % 4;
                            angle[(i + 1) % n] = (angle[(i + 1) % n] + 1) % 4;
                        }
                    }
                }
                PuzzleState::Mirrors { angle, target, lit: 0, held: 0 }
            }
            PuzzleDef::Gather { .. } => PuzzleState::Gather { inside: 0 },
            PuzzleDef::Pipes { cols, rows, .. } => {
                let (cols, rows) = (*cols, *rows);
                let mut shape: Vec<u8> = (0..cols * rows).map(|_| self.quest.random(3) as u8).collect();
                let mut turn = vec![0u8; cols * rows];
                // Lay one way through first, so there is always an answer; the other pieces are whatever was drawn.
                // Easy: straight along one row; hard: up or down in every column.
                let enter = self.quest.random(rows);
                let (mut row, mut from) = (enter, 4u8);
                for col in 0..cols {
                    let target = match level {
                        Difficulty::Easy => row,
                        Difficulty::Normal => self.quest.random(rows),
                        Difficulty::Hard => (row + 1 + self.quest.random(rows - 1)) % rows,
                    };
                    while row != target {
                        let up = target > row;
                        pipe_piece(&mut shape, &mut turn, row * cols + col, from | if up { 2 } else { 8 });
                        row = if up { row + 1 } else { row - 1 };
                        from = if up { 8 } else { 2 };
                    }
                    pipe_piece(&mut shape, &mut turn, row * cols + col, from | 1);
                    from = 4;
                }
                let leave = row;
                // Then turn every piece at random, again if the water still happens to arrive.
                for _ in 0..40 {
                    for t in turn.iter_mut() {
                        *t = self.quest.random(4) as u8;
                    }
                    if !pipe_done(&shape, &turn, &pipe_flow(&shape, &turn, cols, rows, enter), cols, leave) {
                        break;
                    }
                }
                let wet = pipe_flow(&shape, &turn, cols, rows, enter);
                PuzzleState::Pipes { shape, turn, wet, enter, leave, held: 0 }
            }
            PuzzleDef::Order { kinds, length, .. } => {
                let length = at(*length, length.saturating_sub(1).max(2), (length + 1).min(kinds.len()));
                let recipe = self.quest.shuffle(kinds.len()).into_iter().take(length).map(usize::from).collect();
                PuzzleState::Order { recipe, done: 0, used: Vec::new() }
            }
            PuzzleDef::Plates { plates, .. } => {
                // Hard: a second load is drawn once the first is right.
                let need = self.plates_need(plates.len(), members.len(), None);
                PuzzleState::Plates { stand: vec![0; plates.len()], need, pulled: false, round: 0, rounds: at(1, 1, 2) as u8 }
            }
            PuzzleDef::Toss { targets, length, .. } => {
                let length = &at(*length, length.saturating_sub(1).max(2), (length + 1).min(8));
                let mut order: Vec<usize> = Vec::new();
                while order.len() < *length {
                    let pick = self.quest.random(targets.len());
                    if order.last() != Some(&pick) {
                        order.push(pick);
                    }
                }
                PuzzleState::Toss { order, hit: 0, held: vec![0; def.props.len()], by: Vec::new(), refused: 0 }
            }
            PuzzleDef::Relay { buttons, length, window } => {
                // Easy: a shorter run and two seconds more a sign; hard: longer, two seconds less.
                let length = at(*length, length.saturating_sub(1).max(2), (length + 1).min(12));
                let window = at(*window as usize, (*window as usize + 2).min(30), (*window as usize).saturating_sub(2).max(3)) as u32;
                PuzzleState::Relay {
                    symbols: self.quest.shuffle(buttons.len()),
                    show: self.quest.random(buttons.len()) as u8,
                    until: self.tick + (window as u64 + 2) * TICK_HZ as u64,
                    streak: 0,
                    pressed: false,
                    length,
                    window,
                }
            }
            // Hard keeps the authored length (a 2.17 client draws that many signs on the board) and moves
            // the marks about after a wrong one instead.
            PuzzleDef::Cellar { buttons, length } => PuzzleState::Cellar {
                symbols: self.quest.shuffle(buttons.len()),
                code: self.quest.shuffle(buttons.len()).into_iter().take(at(*length, length.saturating_sub(1).max(2), *length)).collect(),
                entered: 0,
                shuffle: false,
            },
            PuzzleDef::Simon { bells, rounds, first } => {
                // Easy: a round fewer, from a shorter tune; hard: a round more.
                let (rounds, first) = (at(*rounds, rounds.saturating_sub(1).max(1), (rounds + 1).min(8)), at(*first, first.saturating_sub(1).max(2), *first));
                let mut tune: Vec<usize> = Vec::new();
                while tune.len() < first + rounds - 1 {
                    let pick = self.quest.random(bells.len());
                    if tune.last() != Some(&pick) {
                        tune.push(pick);
                    }
                }
                PuzzleState::Simon { tune, round: 0, entered: 0, play_from: self.tick + crate::ticks(2.), cue: -1, beat: 0, rung: 0, last: 0, rounds, first }
            }
            // Easy: the first signs only. Hard: every sign has to be in the lock before the train passes the next one.
            PuzzleDef::Voyage { signs, symbols } => PuzzleState::Voyage {
                code: (0..at(signs.len(), signs.len().saturating_sub(2).max(2), signs.len())).map(|_| self.quest.random(*symbols) as u8).collect(),
                entered: 0,
                departed: false,
                passed: 0,
                in_time: level == Difficulty::Hard,
                near: 0,
            },
            PuzzleDef::Safe { .. } => PuzzleState::Safe(Box::new(self.quest.safe_draw(level, members[0], self.tick))),
            PuzzleDef::Curling { .. } => PuzzleState::Curling(Box::new(self.quest.curling_draw(level, def.props.len(), self.tick))),
            PuzzleDef::Snowman { accessories, faces, .. } => {
                self.snowman_clear(index);
                PuzzleState::Snowman(Box::new(self.quest.snowman_draw(level, accessories.len(), faces.len(), self.tick)))
            }
            PuzzleDef::Mailrush { .. } => self.mail_start(index, level, members.len()),
            PuzzleDef::Scales { .. } => self.scales_start(index, level),
            PuzzleDef::Loom { .. } => PuzzleState::Loom(LoomRun::new(level, members, self.tick, self.quest.random(16))),
            // ROOMS: new puzzle types add their arm above this line.
        };
        if matches!(def.puzzle, PuzzleDef::Voyage { .. }) {
            // Seats instead of a room, and the round trip begins.
            for who in members {
                if !self.activities.berths.contains(who) {
                    let _ = self.quest_to_train(*who);
                }
            }
            self.activities.direction = -2;
            self.activities.dwell_ticks = 0;
        } else {
            for (slot, who) in members.iter().enumerate() {
                let p = def.spawns[slot];
                self.warp(*who, map.point(p), Some(index));
            }
        }
        // The night run's end is the train's own return, at every level.
        // (2.25: the mail rush and the scales have one constant per level in their own files; the safe, the snowman and curling new_room_limit.)
        let limit = match def.puzzle {
            PuzzleDef::Voyage { .. } => def.limit,
            PuzzleDef::Mailrush { .. } => mail_limit(level),
            PuzzleDef::Scales { .. } => scales_limit(level),
            _ => new_room_limit(&def.puzzle, level, def.limit).unwrap_or_else(|| level.limit(def.limit)),
        };
        self.quest.runs[index] = Some(Run { team, slots: members.to_vec(), started: self.tick, hint: false, mistakes: 0, state, level, limit, added: 0, hint_after: level.hint_after(def.hint_after), penalty: 0, ended: None });
    }
    /// Everybody but the one at the lever has a plate to stand on: how many on each. A load drawn again
    /// (hard's second round) is not the one just done, if the team can stand any other way.
    fn plates_need(&mut self, plates: usize, members: usize, before: Option<&[u8]>) -> Vec<u8> {
        let mut need = Vec::new();
        for _ in 0..8 {
            need = vec![0u8; plates];
            for _ in 0..members.saturating_sub(1).max(1) {
                need[self.quest.random(plates)] += 1;
            }
            if before != Some(need.as_slice()) {
                break;
            }
        }
        need
    }
    /// The host's hand on one player's points (here, or away with points on the board): never under 0.
    /// (2.31) Booked in the score ledger with the host's name (score_ledger.rs).
    fn quest_score(&mut self, who: i32, to: impl Fn(i32) -> i32, valid: bool, source: PointSource) -> Result<()> {
        if !valid {
            return Err("invalid_score".into());
        }
        self.points_book(who, |was| to(was).clamp(0, 9999), source).map(|_| ())
    }
    fn quest_award(&mut self, actor: i32, points: i32, find: bool, source: PointSource) {
        if !self.players.contains_key(&actor) {
            return;
        }
        let _ = self.points_book(actor, |was| (was + points).clamp(-9999, 9999), source);
        let entry = self.quest.scores.entry(actor).or_default();
        if find {
            entry.finds += 1;
        } else {
            entry.rooms += 1;
        }
    }
    /// Where the thing hidden at a spot comes to lie: on whatever is under the spot, if the spot itself is in free air.
    fn hunt_place(&self, index: usize) -> Option<Vector> {
        let from = self.map.point(self.map.quest.as_ref()?.hunt.get(index)?.at);
        let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
        let (_, fall) = self.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 3.5, true, QueryFilter::default().exclude_sensors().predicate(&|handle, _| !people.contains(&handle)))?;
        (fall >= 0.3).then(|| from - Vector::Y * (fall - 0.3))
    }
    /// For the tests: where each authored hiding place would put its thing, and a way to set a guest down
    /// in the estate as the server itself does. Neither is reachable from a request.
    #[doc(hidden)]
    pub fn hunt_places(&self) -> Vec<Option<[f32; 3]>> {
        (0..self.map.quest.as_ref().map_or(0, |q| q.hunt.len())).map(|i| self.hunt_place(i).map(|v| v.to_array())).collect()
    }
    #[doc(hidden)]
    pub fn set_down(&mut self, actor: i32, at: [f32; 3]) {
        self.warp(actor, Vector::from_array(at), None);
    }
    /// Pick up what the hunt hid, if the player stands by one of its things.
    fn hunt_take(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if matches!(p.role.kind, StageRole::Host | StageRole::Operator) {
            return Err("staff_do_not_hunt".into());
        }
        let position = self.physics.bodies[p.body].translation();
        let tick = self.tick.max(1);
        let hunt = self.quest.hunt.as_mut().filter(|h| h.over == 0).ok_or("not_in_room")?;
        let item = hunt
            .items
            .iter_mut()
            .filter(|i| i.found == 0 && i.at.distance(position) <= HUNT_REACH)
            .min_by(|a, b| a.at.distance(position).total_cmp(&b.at.distance(position)))
            .ok_or("out_of_reach")?;
        item.found = actor;
        item.seen = true;
        if hunt.items.iter().all(|i| i.found != 0) {
            hunt.over = tick;
        }
        self.quest_award(actor, HUNT_POINTS, true, PointSource::new("hunt", "", ""));
        Ok(())
    }
    /// Coins on the grounds: one at a time, every five to ten minutes, to whoever walks over it first.
    fn coin_step(&mut self) {
        if self.players.is_empty() {
            return;
        }
        let tick = self.tick.max(1);
        if self.quest.coin_next == 0 {
            let span = (COIN_EVERY[1] - COIN_EVERY[0]) as usize;
            self.quest.coin_next = match coin_test() {
                Some((every, _)) => tick + every,
                None => tick + COIN_EVERY[0] + self.quest.coin_random(span) as u64,
            };
        }
        if let Some((at, round)) = self.quest.coin.as_ref().map(|c| (c.at, c.round)) {
            let taker = self
                .players
                .iter()
                // Walked into: not reached from a chair or the train going by.
                .filter(|(actor, p)| p.wing.is_none() && !p.role.flying && p.seat.is_none() && !self.activities.riding(actor) && !matches!(p.role.kind, StageRole::Host | StageRole::Operator))
                .map(|(actor, p)| (*actor, self.physics.bodies[p.body].translation().distance(at)))
                .filter(|(_, d)| *d <= COIN_REACH)
                .min_by(|a, b| a.1.total_cmp(&b.1))
                .map(|(actor, _)| actor);
            if let Some(actor) = taker {
                let name = self.players.get(&actor).map(|p| p.name.clone()).unwrap_or_default();
                self.quest.scores.entry(actor).or_insert(Score { name, ..Default::default() }).coins += 1;
                self.quest.coin = None;
                self.quest.coin_taken = (round, actor);
                self.quest.coin_next = 0;
                self.revision += 1;
            }
            return;
        }
        if tick < self.quest.coin_next {
            return;
        }
        if let Some(at) = self.coin_place() {
            self.quest.coin_round += 1;
            self.quest.coin = Some(MapCoin { at, round: self.quest.coin_round });
            self.revision += 1;
        } else {
            // Nowhere open this time (the draws fell on roofs, ice or the wing): again in a few seconds.
            self.quest.coin_next = tick + 5 * TICK_HZ as u64;
        }
    }
    /// A random spot of the coins' ground with nothing standing on it now (a prop, a snowman, somebody's
    /// dropped cup), the coin a hand's breadth over the ground.
    fn coin_place(&mut self) -> Option<Vector> {
        if self.quest.coin_ground.is_none() {
            self.quest.coin_ground = Some(self.coin_survey());
        }
        let count = self.quest.coin_ground.as_ref().map_or(0, Vec::len);
        if count == 0 {
            return None;
        }
        let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
        let not_people = |handle: ColliderHandle, _: &Collider| !people.contains(&handle);
        let near: Vec<Vector> = coin_test().map_or(Vec::new(), |(_, [x, z])| {
            let mut all = self.quest.coin_ground.clone().unwrap_or_default();
            let to = self.map.point([x, 0., z]);
            all.sort_by(|a, b| a.with_y(0.).distance(to.with_y(0.)).total_cmp(&b.with_y(0.).distance(to.with_y(0.))));
            all.truncate(24);
            all
        });
        for k in 0..24 {
            let at = match near.get(k) {
                Some(at) => *at,
                None => {
                    let pick = self.quest.coin_random(count);
                    self.quest.coin_ground.as_ref().unwrap()[pick]
                }
            };
            let filter = QueryFilter::default().exclude_sensors().predicate(&not_people);
            let lift = at + Vector::Y * 0.45;
            if [Vector::X, Vector::NEG_X, Vector::Z, Vector::NEG_Z].iter().any(|dir| self.physics.cast_ray(&Ray::new(lift, *dir), 0.7, true, filter).is_some()) {
                continue;
            }
            // Something lying flat on the spot (under the side rays) shows up as ground risen above the survey's.
            let filter = QueryFilter::default().exclude_sensors().predicate(&not_people);
            let Some((_, fall)) = self.physics.cast_ray(&Ray::new(at + Vector::Y * 1.5, Vector::NEG_Y), 2.5, true, filter) else { continue };
            if (1.5 - fall).abs() > 0.08 {
                continue;
            }
            return Some(at + Vector::Y * 0.12);
        }
        None
    }
    /// The ground coins come out on: what one walks to from the hall (`walk_survey`), off the ice and out of
    /// the wing.
    fn coin_survey(&self) -> Vec<Vector> {
        let wing = self.map.quest.as_ref().map(|q| q.bounds);
        let origin = Vector::from_array(self.map.origin);
        self.walk_survey()
            .into_iter()
            .filter(|v| {
                let local = *v - origin;
                let in_wing = wing.is_some_and(|b| local.x >= b[0] - 2. && local.x <= b[2] + 2. && local.z >= b[1] - 2. && local.z <= b[3] + 2.);
                !in_wing && !self.map.ice.iter().any(|ice| inside(&ice.outline, local.x, local.z))
            })
            .collect()
    }
    /// Wherever somebody on foot gets to from the hall, indoors or out: a flood over half-metre cells from
    /// the arrival anchors, a stair's height up or down at a time and through no wall or fence, into cells
    /// with room for a body all round and a head's height clear over them. Only what stands for good is
    /// measured (props and the train come and go) — and the rail gate counts as shut: behind it is the snowglobe
    /// room, which nobody enters before the rail signals are solved, and a coin drawn in there stayed out of
    /// everyone's reach and held the hunt up (2.28.3 coin regression; the room was in the survey all along).
    /// World points on the ground.
    fn walk_survey(&self) -> Vec<Vector> {
        let [x0, z0, x1, z1] = self.map.bounds;
        let (w, h) = (((x1 - x0) / COIN_CELL) as usize + 1, ((z1 - z0) / COIN_CELL) as usize + 1);
        let cell = |k: usize| (x0 + (k % w) as f32 * COIN_CELL, z0 + (k / w) as f32 * COIN_CELL);
        let fixed = || QueryFilter::only_fixed().exclude_sensors();
        // From head height down: NaN where there is nothing to stand on, the ray starts inside something, or
        // the ground is higher than one stands upright under that height.
        const HEAD: f32 = 2.6;
        let ground: Vec<f32> = (0..w * h)
            .map(|k| {
                let (x, z) = cell(k);
                match self.physics.cast_ray(&Ray::new(self.map.point([x, HEAD, z]), Vector::NEG_Y), 6., true, fixed()) {
                    Some((_, t)) if t >= 1.8 => HEAD - t,
                    _ => f32::NAN,
                }
            })
            .collect();
        let neighbour = |k: usize, di: i32, dj: i32| -> Option<usize> {
            let (i, j) = ((k % w) as i32 + di, (k / w) as i32 + dj);
            (i >= 0 && j >= 0 && (i as usize) < w && (j as usize) < h).then(|| j as usize * w + i as usize)
        };
        // Room for a body: every cell around is ground within a step of this one, and a body a little wider
        // than a guest's stands there touching nothing from a step's height up (a thin rail or the end of one
        // falls between the vertical rays).
        let body = SharedShape::capsule_y(0.36, 0.36);
        let gate_shut = |x: f32, z: f32| {
            (x - GATE_SHUT[0]).abs() < GATE_HALF[0] + 0.36 && (z - GATE_SHUT[2]).abs() < GATE_HALF[2] + 0.36
        };
        let roomy = |k: usize| {
            if ground[k].is_nan() || gate_shut(cell(k).0, cell(k).1) || !(-1..=1).all(|dj| (-1..=1).all(|di| neighbour(k, di, dj).is_some_and(|n| (ground[n] - ground[k]).abs() <= COIN_STEP))) {
                return false;
            }
            let (x, z) = cell(k);
            let centre = self.map.point([x, ground[k] + COIN_STEP + 0.02 + 0.72, z]);
            self.physics.intersect_shape(Pose::from_translation(centre), body.as_ref(), fixed()).next().is_none()
        };
        // Nothing between two cells at knee height (a fence the vertical rays fell either side of).
        let open = |a: usize, b: usize| {
            let ((xa, za), (xb, zb)) = (cell(a), cell(b));
            let from = self.map.point([xa, ground[a].max(ground[b]) + 0.4, za]);
            let toward = Vector::new(xb - xa, 0., zb - za) / COIN_CELL;
            self.physics.cast_ray(&Ray::new(from, toward), COIN_CELL, true, fixed()).is_none()
        };
        let mut seen = vec![false; w * h];
        let mut queue = std::collections::VecDeque::new();
        for a in &self.map.arrivals {
            let i = ((a[0] - x0) / COIN_CELL).round().clamp(0., (w - 1) as f32) as usize;
            let j = ((a[2] - z0) / COIN_CELL).round().clamp(0., (h - 1) as f32) as usize;
            let k = j * w + i;
            if !seen[k] && roomy(k) {
                seen[k] = true;
                queue.push_back(k);
            }
        }
        let mut out = Vec::new();
        while let Some(k) = queue.pop_front() {
            let (x, z) = cell(k);
            out.push(self.map.point([x, ground[k], z]));
            for (di, dj) in [(1, 0), (-1, 0), (0, 1), (0, -1)] {
                let Some(n) = neighbour(k, di, dj) else { continue };
                if !seen[n] && roomy(n) && open(k, n) {
                    seen[n] = true;
                    queue.push_back(n);
                }
            }
        }
        out
    }
    /// Midnight: the estate's own finale effects are driven by these stamps.
    fn quest_strike(&mut self) {
        let now = Activities::clock(self.tick);
        self.quest.struck = self.tick.max(1);
        self.activities.post[6] = now;
        self.activities.encore[3] = now;
        self.revision += 1;
    }
    /// A player presses button `button` of the room their team is running.
    fn quest_press(&mut self, actor: i32, button: usize, begun: Option<u64>, attempt: Option<u32>) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        // Reliable presses can arrive after a retry, a restart or a return to the hall.
        // Validate before even the hunt fallback. The receive tick still scores the hit.
        let sweep = p.wing.and_then(|i| self.quest.runs[i].as_ref()).and_then(|run| match &run.state {
            PuzzleState::Loom(loom) => Some((run.started, loom.attempt)),
            PuzzleState::Wardrobe { photo: Some(photo), .. } => Some((run.started, photo.attempt)),
            _ => None,
        });
        match (sweep, begun, attempt) {
            (None, None, None) => {}
            (Some(expected), Some(start), Some(number)) if expected == (start, number) => {}
            _ => return Err("stale_sweep".into()),
        }
        let team = self.quest.teams.get(&actor).copied();
        let map = self.map.clone();
        // In a room of the wing, or riding with a team whose room is the train; anywhere else in the
        // estate the same key picks up what the hunt has hidden.
        let index = match p.wing {
            Some(index) => index,
            None => match team.and_then(|t| self.quest.running(t)).filter(|i| matches!(map.quest.as_ref().unwrap().rooms[*i].puzzle, PuzzleDef::Voyage { .. })) {
                Some(index) => index,
                None => return self.hunt_take(actor),
            },
        };
        let team = team.ok_or("no_team")?;
        let position = self.physics.bodies[p.body].translation();
        let (tick, riding) = (self.tick, self.activities.berths.contains(&actor));
        let def = &map.quest.as_ref().unwrap().rooms[index];
        // A number drawn before the run is borrowed, for a press that redraws something (the safe).
        let roll = if matches!(def.puzzle, PuzzleDef::Safe { .. }) { self.quest.random(1 << 16) } else { 0 };
        // Whose station this button is (valves and bells have owners; see `quest_owner`).
        let owner = self.quest.runs[index].as_ref().map_or(0, |r| self.quest_owner(index, r, button));
        let run = self.quest.runs[index].as_mut().filter(|r| r.team == team).ok_or("room_idle")?;
        if run.ended.is_some() {
            return Err("room_done".into());
        }
        // Inputs from several hands can arrive between two physics steps. Once the
        // last symbol lands, only quest_step may advance the run into its finale.
        match &run.state {
            PuzzleState::Sequence { code, entered } if *entered >= code.len() => return Ok(()),
            PuzzleState::Cellar { code, entered, .. }
            | PuzzleState::Voyage { code, entered, .. } if *entered >= code.len() => return Ok(()),
            PuzzleState::Simon { round, rounds, .. } if round >= rounds => return Ok(()),
            _ => {}
        }
        let mut knock = false;
        let near = |point: [f32; 3]| position.distance(map.point(point)) <= BUTTON_REACH;
        // Mistakes made by this press (counted, and fined on hard, after the match).
        let mut missed = 0;
        // Where the photograph's hidden half comes to light (the wardrobe's right place searched).
        let mut reveal = None;
        let (forgiving, hard) = (run.forgiving(), run.level == Difficulty::Hard);
        match (&def.puzzle, &mut run.state) {
            (PuzzleDef::Wardrobe { photo: Some(photo) }, PuzzleState::Wardrobe { photo: Some(drawn), .. }) => {
                let at = if let Some(spot) = photo.spots.get(button) {
                    spot.at
                } else {
                    *photo.keys().get(button - photo.spots.len()).ok_or("invalid_button")?
                };
                if !near(at) {
                    return Err("out_of_reach".into());
                }
                if !drawn.found {
                    missed += drawn.press(button, run.level);
                    if drawn.found {
                        reveal = Some(photo.spots[drawn.spot].reveal.clone());
                    }
                }
            }
            (PuzzleDef::Sequence { buttons, .. }, PuzzleState::Sequence { code, entered }) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                if code[*entered] == button {
                    *entered += 1;
                } else {
                    // A normal dispatch is acknowledged in groups of three. A bad
                    // transmission spoils only the current group. Hard starts over.
                    if !forgiving {
                        let base = if hard { 0 } else { *entered / 3 * 3 };
                        *entered = base + usize::from(code[base] == button);
                    }
                    missed += 1;
                }
            }
            (PuzzleDef::Reach { button: point }, PuzzleState::Reach { pressed }) => {
                if button != 0 {
                    return Err("invalid_button".into());
                }
                if !near(*point) {
                    return Err("out_of_reach".into());
                }
                *pressed = true;
            }
            (PuzzleDef::Boiler { valves }, PuzzleState::Boiler { pressure, .. }) => {
                if !near(*valves.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                // Every valve has its stoker (2.25): nobody tends the whole boiler alone while others watch.
                if owner != actor {
                    return Err("not_yours".into());
                }
                pressure[button] = (pressure[button] - BOILER_VENT).max(0.);
                // Hard (2.25): the steam let off goes partly into the next boiler along, so the stokers have to
                // agree on an order, not just press when theirs is high.
                if hard {
                    let next = (button + 1) % pressure.len();
                    pressure[next] = (pressure[next] + BOILER_COUPLED).min(99.);
                }
            }
            (PuzzleDef::Memory { drawers }, PuzzleState::Memory { symbols, matched, open, close_at, peek, streak, glimpse }) => {
                if !near(*drawers.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                if matched[button] || (open.len() < 2 && open.contains(&button)) {
                    return Ok(());
                }
                if open.len() == 2 {
                    // A third drawer shuts the mismatched pair at once.
                    open.clear();
                }
                // The bonus is a look only. A real press always starts the next pair.
                *glimpse = None;
                open.push(button);
                if open.len() == 2 {
                    if symbols[open[0]] == symbols[open[1]] {
                        matched[open[0]] = true;
                        matched[open[1]] = true;
                        open.clear();
                        *streak += 1;
                        if *streak % 2 == 0 {
                            // Each two consecutive pairs briefly illuminate another drawer.
                            // Skip locked and matched faces. Keep each room's draw independent.
                            *glimpse = (1..=matched.len()).map(|n| (button + n) % matched.len())
                                .find(|i| !matched[*i]).map(|i| (i, self.tick + *peek));
                        }
                    } else {
                        // Counted, never fined: opening drawers that differ is how the pairs are learnt.
                        *streak = 0;
                        *close_at = self.tick + *peek;
                        run.mistakes += 1;
                    }
                }
            }
            (PuzzleDef::Mirrors { mirrors, .. }, PuzzleState::Mirrors { angle, .. }) => {
                if !near(*mirrors.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                let next = (button + 1) % angle.len();
                angle[button] = (angle[button] + 1) % 4;
                angle[next] = (angle[next] + 1) % 4;
            }
            (PuzzleDef::Pipes { tiles, cols, rows }, PuzzleState::Pipes { shape, turn, wet, enter, .. }) => {
                if !near(*tiles.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                turn[button] = (turn[button] + 1) % 4;
                *wet = pipe_flow(shape, turn, *cols, *rows, *enter);
            }
            (PuzzleDef::Plates { lever, .. }, PuzzleState::Plates { need, stand, pulled, .. }) => {
                if button != 0 {
                    return Err("invalid_button".into());
                }
                if !near(*lever) {
                    return Err("out_of_reach".into());
                }
                if need == stand {
                    // (A next round, if any, is drawn by `quest_step`.)
                    *pulled = true;
                } else {
                    missed += 1;
                }
            }
            (PuzzleDef::Relay { buttons, .. }, PuzzleState::Relay { symbols, show, streak, pressed, .. }) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                // A correct frame latches until the sign changes. A teammate
                // who is one packet behind cannot erase a completed call.
                if *pressed {
                    return Ok(());
                }
                if symbols[button] != *show {
                    if !forgiving {
                        *streak = 0;
                    }
                    missed += 1;
                } else {
                    *pressed = true;
                    *streak += 1;
                }
            }
            (PuzzleDef::Cellar { buttons, .. }, PuzzleState::Cellar { symbols, code, entered, shuffle }) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                if *entered < code.len() && symbols[button] == code[*entered] {
                    *entered += 1;
                } else {
                    if !forgiving {
                        *entered = usize::from(symbols[button] == code[0]);
                    }
                    // Hard: in the dark the marks are not where they were a moment ago.
                    *shuffle = hard;
                    missed += 1;
                }
            }
            (PuzzleDef::Simon { bells, .. }, PuzzleState::Simon { tune, round, entered, play_from, rung, last, rounds, first, .. }) => {
                if !near(*bells.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                // While the bells are playing the tune nobody rings.
                if *play_from != 0 {
                    return Err("listen".into());
                }
                // A hand-bell choir (2.25): each ringer has their own bells, so the tune is rung back together.
                if owner != actor {
                    return Err("not_yours".into());
                }
                *rung += 1;
                *last = button;
                if *round < *rounds && tune[*entered] == button {
                    *entered += 1;
                    if *entered == *first + *round {
                        *round += 1;
                        *entered = 0;
                        if *round < *rounds {
                            *play_from = tick + crate::ticks(4. / 3.);
                        }
                    }
                } else {
                    *entered = 0;
                    missed += 1;
                    *play_from = tick + crate::ticks(4. / 3.);
                }
            }
            (PuzzleDef::Voyage { symbols, .. }, PuzzleState::Voyage { code, entered, passed, .. }) => {
                if button >= *symbols {
                    return Err("invalid_button".into());
                }
                if !riding {
                    return Err("not_aboard".into());
                }
                // A sign goes into the lock only once the train has passed it: the puzzle lasts the lap. Pressed
                // early it is refused, not counted (nobody can know yet whether it would be right).
                if *entered >= *passed && *entered < code.len() {
                    return Err("sign_ahead".into());
                }
                if *entered < code.len() && code[*entered] as usize == button {
                    *entered += 1;
                } else {
                    if !forgiving {
                        *entered = usize::from(code[0] as usize == button);
                    }
                    missed += 1;
                }
            }
            (PuzzleDef::Safe { buttons, vault, .. }, PuzzleState::Safe(safe)) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                if !vault.contains(&map, position) {
                    return Err("not_at_the_safe".into());
                }
                let done = safe.press(button, tick, &mut |n| roll % n.max(1))?;
                missed += done.missed;
                knock = done.bang;
                // Every level pays for a slip on the safe; hard's own fine is part of it.
                run.penalty += done.missed * safe.fine.saturating_sub(if hard { FINE } else { 0 });
            }
            (PuzzleDef::Mailrush { buttons, .. }, PuzzleState::Mailrush(mail)) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                let wrong = mail.press(button, tick)?;
                missed += wrong;
                if !hard {
                    run.penalty += wrong * MAIL_FINE;
                }
            }
            (PuzzleDef::Loom { buttons }, PuzzleState::Loom(loom)) => {
                if !near(*buttons.get(button).ok_or("invalid_button")?) {
                    return Err("out_of_reach".into());
                }
                missed += loom.press(actor, button, tick)?;
            }
            // ROOMS: new puzzle types add their arm above this line.
            _ => return Err("no_buttons_here".into()),
        }
        for _ in 0..missed {
            run.miss();
        }
        if knock {
            // The bang of a wrong wire throws the one at the safe back from it.
            if let Some(p) = self.players.get_mut(&actor) {
                p.knocked = Some(Vector::new(3.0, 1.2, 0.0));
            }
        }
        if let Some(at) = reveal {
            let _ = self.photo_reveal(&at);
        }
        Ok(())
    }
    // Both hands can let go between physics steps. Attribute the throw to
    // the hand that actually released the ball, even on the grab tick.
    fn quest_ball_released(&mut self, actor: i32, prop: usize) {
        let Some(index) = self.players.get(&actor).and_then(|p| p.wing) else { return };
        let Some(run) = self.quest.runs[index].as_mut() else { return };
        let PuzzleState::Toss { held, .. } = &mut run.state else { return };
        let def = &self.map.quest.as_ref().unwrap().rooms[index];
        if let Some(k) = def.props.iter().position(|i| *i == prop) {
            held[k] = actor;
        }
    }
    fn quest_fill_side(&mut self, index: usize, def: &QuestRoomDef, here: &[(i32, Vector)]) {
        let Some(control) = def.control_slot() else { return };
        let run = self.quest.runs[index].as_mut().unwrap();
        if here.len() == run.slots.len() { return; }
        let present = |actor: &i32| here.iter().any(|(a, _)| a == actor);
        let covered = |slot| run.slots.iter().skip(slot).step_by(2).any(present);
        let to = if !covered(control) {
            control
        } else if here.len() > 1 && !covered(1 - control) {
            1 - control
        } else {
            return;
        };
        // Keep both roles filled if possible. A lone survivor takes the
        // controls and can read the missing partner's clue on their side.
        let Some(from) = run.slots.iter().rposition(present) else { return };
        let actor = run.slots[from];
        run.slots.swap(from, to);
        self.warp(actor, self.map.point(def.spawns[to]), Some(index));
    }
    /// Judge every running room. Runs after the physics step.
    fn quest_step(&mut self) {
        if self.map.quest.is_none() {
            return;
        }
        self.coin_step();
        let map = self.map.clone();
        let quest = map.quest.as_ref().unwrap();
        if self.quest.hunt.as_ref().is_some_and(|h| h.over == 0) {
            let people: Vec<Vector> = self.players.values().filter(|p| p.wing.is_none() && !p.role.flying).map(|p| self.physics.bodies[p.body].translation()).collect();
            let tick = self.tick;
            let hunt = self.quest.hunt.as_mut().unwrap();
            let mut changed = false;
            for item in hunt.items.iter_mut().filter(|i| !i.seen) {
                if people.iter().any(|p| p.distance(item.at) <= HUNT_REVEAL) {
                    item.seen = true;
                    changed = true;
                }
            }
            if tick.saturating_sub(hunt.started) >= HUNT_LIMIT as u64 * TICK_HZ as u64 {
                hunt.over = tick;
                changed = true;
            }
            if changed {
                self.revision += 1;
            }
        }
        for index in 0..quest.rooms.len() {
            let Some(run) = self.quest.runs[index].as_ref() else { continue };
            let def = &quest.rooms[index];
            let elapsed = (self.tick.saturating_sub(run.started) / TICK_HZ as u64) as u32;
            // Home and reconnect keep team membership, but neither leaves a player
            // in the room. The original slots already include both curling teams.
            let here: Vec<(i32, Vector)> = run.slots.iter().filter_map(|a| {
                let p = self.players.get(a)?;
                (p.wing == Some(index) && p.role.visit.is_none()).then(|| (*a, self.physics.bodies[p.body].translation()))
            }).collect();
            let empty = if matches!(def.puzzle, PuzzleDef::Voyage { .. }) {
                !self.activities.berths.iter().any(|a| self.quest.teams.get(a) == Some(&run.team))
            } else {
                here.is_empty()
            };
            // Over: nothing is judged while the team sees the payoff, then they go back.
            if let Some(ended) = &run.ended {
                if self.tick >= ended.until || empty {
                    self.quest_release(index);
                }
                continue;
            }
            // Everybody left: nothing to wait for, but for those whose connection was lost a moment ago.
            if empty && self.lost_awaited(index) {
                continue;
            }
            if empty {
                self.quest_finish(index, Outcome::Skipped);
                continue;
            }
            // Where each room prop of a kind is, counting only props at rest in nobody's hands.
            let settled = |kind: &str, zone: &Zone| -> Vec<f32> {
                def.props
                    .iter()
                    .filter(|i| map.props[**i].kind == kind)
                    .filter(|i| {
                        let body = &self.physics.bodies[self.props[**i].body];
                        zone.contains(&map, body.translation()) && body.linvel().length() < 0.5 && self.prop_holders(**i).next().is_none()
                    })
                    .map(|i| map.props[*i].mass)
                    .collect()
            };
            let mut changed = false;
            let mut solved = false;
            let mut over = false;
            // Nobody left in the room who can finish it (the floor's walkers all gone): ends as skipped.
            let mut stranded = false;
            let mut next = None;
            // Players sent back to their own spawn this tick, and room props put back.
            let mut back: Vec<i32> = Vec::new();
            let mut floor_reset = None;
            let mut restore: Vec<usize> = Vec::new();
            // All-hands props whose weight is to follow the team (prop, mass).
            let mut reweigh: Vec<(usize, f32)> = Vec::new();
            // Draws a run asks for that wait until it is free to change: a load of the plates (plate
            // count, the load it replaces, whether it is hard's second round or the same round for another
            // number of people), the cellar's marks moved about (how many).
            let mut new_load: Option<(usize, Vec<u8>, bool)> = None;
            let mut new_marks: Option<usize> = None;
            let forgiving = run.forgiving();
            // The safe: who is at it, and (hard) the wheel creeping back. The snowman: judged after the match (it moves things).
            let mut safe_opened = None;
            let mut snowman = None;
            let mut curling = None;
            // 2.25: the mail rush and the scales move things, so they are stepped after the match (their own files);
            // `fine`: seconds a mistake costs on easy and normal there.
            let mut mail = None;
            let mut scales = None;
            let mut fine = 0;
            match (&def.puzzle, &run.state) {
                (PuzzleDef::Safe { .. }, PuzzleState::Safe(safe)) => {
                    // The manual and the combination dial are in sealed rooms.
                    stranded = here.len() < 2;
                    let mut moved = (**safe).clone();
                    if moved.creep(self.tick) {
                        changed = true;
                        next = Some(PuzzleState::Safe(Box::new(moved)));
                    }
                    solved = safe.solved();
                    safe_opened = Some(safe.opened());
                }
                (PuzzleDef::Snowman { .. }, PuzzleState::Snowman(s)) => {
                    let mut plan = (**s).clone();
                    if here.len() == 1 && plan.secret {
                        plan.secret = false;
                        changed = true;
                    }
                    snowman = Some(plan);
                }
                (PuzzleDef::Curling { .. }, PuzzleState::Curling(c)) => curling = Some(((**c).clone(), run.team)),
                (PuzzleDef::Mailrush { .. }, PuzzleState::Mailrush(m)) => {
                    if here.len() == 1 {
                        let mass = run.level.each_carries();
                        for sack in m.parcels.iter().filter(|p| p.kind == KIND_SACK) {
                            if (self.physics.colliders[self.props[sack.prop].collider].mass() - mass).abs() > 0.01 {
                                reweigh.push((sack.prop, mass));
                            }
                        }
                    }
                    mail = Some((**m).clone());
                }
                (PuzzleDef::Scales { .. }, PuzzleState::Scales(b)) => scales = Some(((**b).clone(), self.quest_owner(index, run, b.stage))),
                (PuzzleDef::Loom { .. }, PuzzleState::Loom(loom)) => {
                    solved = loom.solved();
                    if let Some((updated, missed)) = loom.step(self.tick, &here) {
                        next = Some(PuzzleState::Loom(updated));
                        changed = true;
                        if missed {
                            back.push(0);
                        }
                    }
                }
                (PuzzleDef::Wardrobe { photo: framed }, PuzzleState::Wardrobe { costumes, face, held, hold, photo }) => {
                    // Everyone in the room wears a different one of the drawn costumes (as many were drawn as
                    // there were members: the whole set while all are there) and shows the face. One sent home
                    // or dropped takes theirs along; counted over the team, the rest could never match the set.
                    let mut worn: Vec<u8> = here.iter().filter_map(|(a, _)| self.players.get(a)).map(|p| if p.finery_on != 0 { 0 } else { p.costume }).collect();
                    worn.sort();
                    worn.dedup();
                    let faces = here.iter().filter_map(|(a, _)| self.players.get(a)).all(|p| p.expressions[*face] >= 50);
                    // The photograph's half found and brought near the frame goes up in it; until the picture is whole
                    // nothing counts (quest_photo.rs).
                    let mut drawn = photo.clone();
                    if let (Some(framed), Some(d)) = (framed, drawn.as_mut()) {
                        if d.found && !d.placed && self.photo_at_frame(&def.props, framed) {
                            d.placed = true;
                            changed = true;
                        }
                    }
                    let whole = drawn.as_ref().is_none_or(|d| d.placed);
                    let now = if whole && !here.is_empty() && worn.len() == here.len() && worn.iter().all(|c| costumes.contains(c)) && faces { held + 1 } else { 0 };
                    solved = now >= *hold;
                    if now != *held || drawn != *photo {
                        next = Some(PuzzleState::Wardrobe { costumes: costumes.clone(), face: *face, held: now, hold: *hold, photo: drawn });
                    }
                }
                (PuzzleDef::Sequence { .. }, PuzzleState::Sequence { code, entered }) => solved = *entered >= code.len(),
                (PuzzleDef::Scale { zone, kind, .. }, PuzzleState::Scale { target, current, held }) => {
                    let total: f32 = settled(kind, zone).iter().sum();
                    let now = if (total - target).abs() < 0.01 { held + 1 } else { 0 };
                    solved = now >= TICK_HZ * 2;
                    if (total - current).abs() > 0.001 || now != *held {
                        changed = (total - current).abs() > 0.001;
                        next = Some(PuzzleState::Scale { target: *target, current: total, held: now });
                    }
                }
                (PuzzleDef::Deliver { zone, kind, all_hands }, PuzzleState::Deliver { placed, total }) => {
                    // The weight follows the members in the room: one sent home (still in the team) or dropped
                    // takes their share along (set once at the start, the rest could never lift it again).
                    if *all_hands {
                        let mass = run.level.each_carries() * here.len().max(1) as f32;
                        let colliders = &self.physics.colliders;
                        reweigh.extend(
                            def.props
                                .iter()
                                .copied()
                                .filter(|i| &map.props[*i].kind == kind && (colliders[self.props[*i].collider].mass() - mass).abs() > 0.01)
                                .map(|i| (i, mass)),
                        );
                    }
                    let now = settled(kind, zone).len();
                    solved = now == *total;
                    if now != *placed {
                        changed = true;
                        next = Some(PuzzleState::Deliver { placed: now, total: *total });
                    }
                }
                (PuzzleDef::Sort { bins, kinds, .. }, PuzzleState::Sort { wants, placed, total, strict }) => {
                    let now: usize = bins.iter().zip(wants).map(|(bin, want)| settled(&kinds[*want], bin).len()).sum();
                    if *strict {
                        // Hard: set down where another kind belongs, it is a mistake and goes back to its place.
                        for (bin, want) in bins.iter().zip(wants) {
                            for i in def.props.iter().copied().filter(|i| kinds.contains(&map.props[*i].kind) && map.props[*i].kind != kinds[*want]) {
                                let body = &self.physics.bodies[self.props[i].body];
                                if bin.contains(&map, body.translation()) && body.linvel().length() < 0.5 && self.prop_holders(i).next().is_none() {
                                    restore.push(i);
                                    back.push(0);
                                }
                            }
                        }
                    }
                    solved = now == *total;
                    if now != *placed {
                        changed = true;
                        next = Some(PuzzleState::Sort { wants: wants.clone(), placed: now, total: *total, strict: *strict });
                    }
                }
                (PuzzleDef::Reach { .. }, PuzzleState::Reach { pressed }) => solved = *pressed,
                (PuzzleDef::Floor { origin, cols, rows, tile, goal }, PuzzleState::Floor { safe, arrived, fell, half, lamp }) => {
                    let corner = map.point(*origin);
                    let mut dropped = None;
                    for (who, at) in &here {
                        // Height does not matter: a jump over a wrong tile is a step on it.
                        let (c, r) = (((at.x - corner.x) / tile).floor(), ((at.z - corner.z) / tile).floor());
                        let (in_rows, in_cols) = (r >= 0. && (r as usize) < *rows, c >= 0. && (c as usize) < *cols);
                        // Beside the grid, along a wall, is off the path too: going round the grid is not crossing it.
                        if at.y < corner.y + 2.2 && in_rows && (!in_cols || !safe[r as usize * cols + c as usize]) {
                            back.push(*who);
                            dropped = Some([if in_cols { (r as usize * cols + c as usize) as i32 } else { -1 }, fell[1] + 1, *who]);
                        }
                    }
                    // The walkers still in the room: one sent home or dropped is not waited for. With none left
                    // the guides, behind the gallery's glass, cannot finish it.
                    // (2.25: the walkers are the even slots, then, once across, the odd ones: everybody walks and guides.)
                    let walkers: Vec<i32> = run.slots.iter().skip(*half as usize).step_by(2).copied().filter(|a| here.iter().any(|(who, _)| who == a)).collect();
                    let guides = run.slots.iter().skip(1).step_by(2).filter(|a| here.iter().any(|(who, _)| who == *a)).count();
                    let now = walkers.iter().filter(|a| here.iter().any(|(who, at)| who == *a && goal.contains(&map, *at))).count();
                    let across = !walkers.is_empty() && now == walkers.len();
                    // Across in the first half with somebody up on the gallery: the two swap places and a new path is drawn.
                    let swap = across && *half == 0 && guides > 0;
                    solved = across && !swap;
                    stranded = walkers.is_empty();
                    let next_half = *half + u8::from(swap);
                    let redraw = dropped.is_some() || swap;
                    let lit = if redraw {
                        // A new route resets all walkers together, without charging innocent players.
                        floor_reset = Some((*cols, *rows, if swap { run.slots.clone() } else { walkers }));
                        solved = false;
                        if swap {
                            FloorLamp::opening(run.level, self.tick, next_half, here.iter().map(|(who, _)| *who))
                        } else {
                            // A mistake redraws the path without changing roles.
                            FloorLamp::start(run.level, self.tick)
                        }
                    } else {
                        lamp.clone().advance(self.tick, *rows, *half, &here)
                    };
                    if now != *arrived || redraw || lit != *lamp {
                        changed = true;
                        next = Some(PuzzleState::Floor { safe: safe.clone(), arrived: if redraw { 0 } else { now }, fell: dropped.unwrap_or(*fell), half: next_half, lamp: lit });
                    }
                }
                (PuzzleDef::Boiler { .. }, PuzzleState::Boiler { pressure, draws, steady }) => {
                    let rules = BoilerRules::new(run.level, here.len(), pressure.len());
                    let mut pressure = pressure.clone();
                    let mut blown = false;
                    for (p, &draw) in pressure.iter_mut().zip(draws) {
                        *p += rules.rate(draw) / TICK_HZ as f32;
                        if *p >= 100. {
                            *p = 50.;
                            blown = true;
                        }
                    }
                    let now = if !blown && pressure.iter().all(|p| (rules.band[0]..=rules.band[1]).contains(p)) { steady + 1 } else { 0 };
                    solved = now >= rules.hold * TICK_HZ;
                    // Gauges move every tick; publish them three times a second.
                    changed = blown || self.tick % crate::ticks(1. / 3.) == 0;
                    if blown {
                        back.push(0);
                    }
                    next = Some(PuzzleState::Boiler { pressure, draws: draws.clone(), steady: now });
                }
                (PuzzleDef::Memory { .. }, PuzzleState::Memory { symbols, matched, open, close_at, peek, streak, glimpse }) => {
                    solved = matched.iter().all(|m| *m);
                    if (open.len() == 2 && self.tick >= *close_at) || glimpse.is_some_and(|(_, until)| self.tick >= until) {
                        changed = true;
                        next = Some(PuzzleState::Memory { symbols: symbols.clone(), matched: matched.clone(), open: Vec::new(),
                                                         close_at: 0, peek: *peek, streak: *streak, glimpse: None });
                    }
                }
                (PuzzleDef::Mirrors { plates, .. }, PuzzleState::Mirrors { angle, target, lit, held }) => {
                    let shining = angle.iter().zip(target).take_while(|(a, t)| a == t).count();
                    let stood = plates.iter().filter(|plate| here.iter().any(|(_, at)| plate.contains(&map, *at))).count();
                    // As many plates stood on as there are people in the room, up to all of them.
                    let now = if shining == angle.len() && stood >= plates.len().min(here.len().max(1)) { held + 1 } else { 0 };
                    solved = now >= TICK_HZ;
                    if shining != *lit || now != *held {
                        changed = shining != *lit || now == 0 || now == 1 || now % (TICK_HZ / 5) == 0;
                        next = Some(PuzzleState::Mirrors { angle: angle.clone(), target: target.clone(), lit: shining, held: now });
                    }
                }
                (PuzzleDef::Gather { goal, fall_below }, PuzzleState::Gather { inside }) => {
                    let floor = map.origin[1] + fall_below;
                    back.extend(here.iter().filter(|(_, at)| at.y < floor).map(|(who, _)| *who));
                    restore.extend(def.props.iter().copied().filter(|i| self.physics.bodies[self.props[*i].body].translation().y < floor));
                    // Everyone in the room: one sent home or dropped is not waited for.
                    let now = here.iter().filter(|(_, at)| goal.contains(&map, *at)).count();
                    solved = !here.is_empty() && now == here.len();
                    if now != *inside {
                        changed = true;
                        next = Some(PuzzleState::Gather { inside: now });
                    }
                }
                (PuzzleDef::Pipes { cols, .. }, PuzzleState::Pipes { shape, turn, wet, enter, leave, held }) => {
                    let now = if pipe_done(shape, turn, wet, *cols, *leave) { held + 1 } else { 0 };
                    solved = now >= TICK_HZ;
                    if now != *held {
                        next = Some(PuzzleState::Pipes { shape: shape.clone(), turn: turn.clone(), wet: wet.clone(), enter: *enter, leave: *leave, held: now });
                    }
                }
                (PuzzleDef::Order { zone, kinds, .. }, PuzzleState::Order { recipe, done, used }) => {
                    let (mut now, mut taken, mut spoiled) = (*done, used.clone(), false);
                    for i in def.props.iter().copied().filter(|i| !used.contains(i)) {
                        let body = &self.physics.bodies[self.props[i].body];
                        if !zone.contains(&map, body.translation()) || body.linvel().length() >= 0.5 || self.prop_holders(i).next().is_some() {
                            continue;
                        }
                        if now < recipe.len() && map.props[i].kind == kinds[recipe[now]] {
                            taken.push(i);
                            now += 1;
                        } else if forgiving {
                            // Easy: only the wrong thing goes back to its shelf; the dish stays as it was.
                            restore.push(i);
                            back.push(0);
                        } else {
                            spoiled = true;
                        }
                    }
                    if spoiled {
                        back.push(0);
                        restore.extend(def.props.iter().copied());
                        now = 0;
                        taken.clear();
                    }
                    solved = now == recipe.len();
                    if now != *done || spoiled {
                        changed = true;
                        next = Some(PuzzleState::Order { recipe: recipe.clone(), done: now, used: taken });
                    }
                }
                (PuzzleDef::Plates { plates, .. }, PuzzleState::Plates { need, stand, pulled, round, rounds }) => {
                    let now: Vec<u8> = plates.iter().map(|plate| here.iter().filter(|(_, at)| plate.contains(&map, *at)).count() as u8).collect();
                    if *pulled && round + 1 < *rounds {
                        // This load is right and there is another to come: drawn below.
                        new_load = Some((plates.len(), need.clone(), true));
                    } else {
                        solved = *pulled;
                        // The load is for the people in the room, one left free for the lever: one sent home or
                        // dropped takes their place along (drawn once for the team, the rest could never stand
                        // it and pull). Drawn again, same round, below.
                        if !solved && need.iter().map(|n| *n as usize).sum::<usize>() != here.len().saturating_sub(1).max(1) {
                            new_load = Some((plates.len(), need.clone(), false));
                        }
                    }
                    if &now != stand {
                        changed = true;
                        next = Some(PuzzleState::Plates { need: need.clone(), stand: now, pulled: *pulled, round: *round, rounds: *rounds });
                    }
                }
                (PuzzleDef::Toss { targets, kind, field, .. }, PuzzleState::Toss { order, hit, held, by, refused }) => {
                    let mut now = *hit;
                    let (mut held_now, mut by_now, mut refused_now) = (held.clone(), by.clone(), *refused);
                    let throwers = here.len();
                    for (k, i) in def.props.iter().copied().enumerate().filter(|(_, i)| &map.props[*i].kind == kind) {
                        // Two balls can settle on the same tick. Preserve the last
                        // correct hit until the finale, just as for digital inputs.
                        if now == order.len() {
                            break;
                        }
                        let body = &self.physics.bodies[self.props[i].body];
                        let at = body.translation();
                        if let Some(holder) = self.prop_holders(i).next() {
                            held_now[k] = holder;
                            continue;
                        }
                        if body.linvel().length() >= 0.5 {
                            continue;
                        }
                        if let Some(target) = targets.iter().position(|t| t.contains(&map, at)) {
                            let thrower = held_now[k];
                            // Whose turn it is not: the last hitter (hard: anyone who has hit since all last had).
                            let round = if run.level == Difficulty::Hard && throwers > 0 { by_now.len() / throwers * throwers } else { by_now.len().saturating_sub(1) };
                            let allowed = throwers < 2 || (thrower != 0 && !by_now[round.min(by_now.len())..].contains(&thrower));
                            if order[now] == target && !allowed {
                                // The right tub by the wrong hand: not counted, not a mistake; the ball comes back.
                                refused_now += 1;
                            } else if order[now] == target {
                                now += 1;
                                by_now.push(thrower);
                            } else {
                                // (Easy: the tubs already hit stay hit.)
                                if !forgiving {
                                    now = 0;
                                    by_now.clear();
                                }
                                back.push(0);
                            }
                            held_now[k] = 0;
                            restore.push(i);
                        } else if field.contains(&map, at) {
                            // A miss that stopped on the field comes back to be thrown again.
                            held_now[k] = 0;
                            restore.push(i);
                        }
                    }
                    back.extend(here.iter().filter(|(_, at)| field.contains(&map, *at)).map(|(who, _)| *who));
                    solved = now == order.len();
                    if now != *hit || refused_now != *refused || by_now != *by || held_now != *held {
                        changed = now != *hit || refused_now != *refused;
                        next = Some(PuzzleState::Toss { order: order.clone(), hit: now, held: held_now, by: by_now, refused: refused_now });
                    }
                }
                (PuzzleDef::Relay { buttons, .. }, PuzzleState::Relay { symbols, show, until, streak, pressed, length, window }) => {
                    solved = *streak >= *length;
                    if self.tick >= *until && !solved {
                        let n = buttons.len();
                        // Any other symbol; which one follows from the clock, not from a stored sequence.
                        let step = 1 + ((self.tick / 7).wrapping_mul(2654435761) >> 9) as usize % (n - 1);
                        let missed = !*pressed && *streak > 0;
                        if missed {
                            back.push(0);
                        }
                        changed = true;
                        next = Some(PuzzleState::Relay { symbols: symbols.clone(), show: ((*show as usize + step) % n) as u8, until: self.tick + *window as u64 * TICK_HZ as u64, streak: if missed { 0 } else { *streak }, pressed: false, length: *length, window: *window });
                    }
                }
                (PuzzleDef::Cellar { .. }, PuzzleState::Cellar { symbols, code, entered, shuffle }) => {
                    solved = *entered >= code.len();
                    if *shuffle && !solved {
                        new_marks = Some(symbols.len());
                    }
                }
                (PuzzleDef::Simon { .. }, PuzzleState::Simon { tune, round, entered, play_from, cue, beat, rung, last, rounds, first }) => {
                    solved = *round >= *rounds;
                    if *play_from != 0 && !solved {
                        let length = (first + *round) as u64;
                        let note = self.tick.checked_sub(*play_from).map(|t| t / SIMON_NOTE);
                        let (now, from) = match note {
                            None => (-1, *play_from),
                            Some(n) if n < length => (tune[n as usize] as i32, *play_from),
                            Some(_) => (-1, 0),
                        };
                        let starts = now >= 0 && (self.tick - *play_from) % SIMON_NOTE == 0;
                        if starts || now != *cue || from != *play_from {
                            changed = true;
                            next = Some(PuzzleState::Simon { tune: tune.clone(), round: *round, entered: *entered, play_from: from, cue: now, beat: *beat + u32::from(starts), rung: *rung, last: *last, rounds: *rounds, first: *first });
                        }
                    }
                }
                (PuzzleDef::Voyage { signs, .. }, PuzzleState::Voyage { code, entered, departed, passed, in_time, near }) => {
                    solved = *entered >= code.len();
                    let track = crate::activities::Track::new(&map);
                    let home = self.activities.speed < 0.05 && track.delta(self.activities.progress, 0.).abs() < 0.3;
                    // The train only runs forward: a sign is behind it once its nose is a little way past the sign's place.
                    let mut gone = *passed;
                    while *departed && gone < signs.len() && track.ahead(signs[gone] * track.length, self.activities.progress) < 8. {
                        gone += 1;
                    }
                    // Readable: the ones gone by and the next while the train is close to it.
                    let seen = if *departed { gone + usize::from(gone < signs.len() && track.ahead(self.activities.progress, signs[gone] * track.length) < SIGN_REVEAL) } else { 0 };
                    let mut typed = *entered;
                    if *in_time && !solved {
                        // Hard: passing sign k with an earlier sign not yet in the lock clears the lock.
                        for k in (*passed).max(1)..gone.min(code.len()) {
                            if typed < k {
                                typed = 0;
                                back.push(0);
                            }
                        }
                    }
                    if !*departed && !home {
                        changed = true;
                        next = Some(PuzzleState::Voyage { code: code.clone(), entered: typed, departed: true, passed: gone, in_time: *in_time, near: seen });
                    } else if *departed && home && run.added == 0 {
                        // Back at the platform: the lock had to be open by now. (With time added by the host the train
                        // stands there with the lock open until the clock runs out: quest_time.rs.)
                        over = true;
                    } else if gone != *passed || typed != *entered || seen != *near {
                        changed = true;
                        next = Some(PuzzleState::Voyage { code: code.clone(), entered: typed, departed: *departed, passed: gone, in_time: *in_time, near: seen });
                    }
                }
                // ROOMS: new puzzle types add their arm above this line.
                _ => {}
            }
            for (i, mass) in reweigh {
                self.physics.colliders[self.props[i].collider].set_mass(mass);
            }
            for i in restore {
                for p in self.players.values_mut() {
                    if p.grab.as_ref().is_some_and(|g| g.prop == i) {
                        p.grab = None;
                    }
                }
                let prop = &self.props[i];
                let body = &mut self.physics.bodies[prop.body];
                body.set_position(prop.home, true);
                body.set_linvel(Vector::ZERO, true);
                body.set_angvel(Vector::ZERO, true);
                changed = true;
            }
            let slots = run.slots.clone();
            // The creaking floor's walkers and guides once they have swapped (after this tick's swap, if any).
            let swapped = matches!(next.as_ref().unwrap_or(&run.state), PuzzleState::Floor { half: 1, .. });
            let level = run.level;
            if let Some((c, team)) = curling {
                let (c, told, done, burned) = self.curling_step(index, &c, team);
                // Alone, the match ends solved at the target and out of stones short of it; two sides end it either way.
                solved |= done && (c.rival != 0 || c.solved());
                over |= done && !solved;
                next = Some(PuzzleState::Curling(Box::new(c)));
                changed |= told;
                if burned {
                    back.push(0);
                }
            }
            if let Some(s) = snowman {
                let (s, told, done, slip) = self.snowman_step(index, &s);
                next = Some(PuzzleState::Snowman(Box::new(s)));
                changed |= told;
                solved |= done;
                if slip {
                    back.push(0);
                }
            }
            if let Some(m) = mail {
                let (m, told, wrong) = self.mail_step(index, &m);
                solved |= m.solved();
                changed |= told;
                back.extend(std::iter::repeat_n(0, wrong as usize));
                if level != Difficulty::Hard {
                    fine += wrong * MAIL_FINE;
                }
                next = Some(PuzzleState::Mailrush(Box::new(m)));
            }
            if let Some((b, reader)) = scales {
                let (b, told, slams) = self.scales_step(index, &b, reader, &here);
                solved |= b.solved();
                changed |= told;
                back.extend(std::iter::repeat_n(0, slams as usize));
                next = Some(PuzzleState::Scales(Box::new(b)));
            }
            let mistakes = back.len() as u32;
            for who in back {
                // Actor 0 marks a mistake that sends nobody anywhere (a blown gauge).
                if let Some(slot) = slots.iter().position(|a| *a == who) {
                    self.warp(who, map.point(def.spawns[floor_spot(slot, swapped).min(def.spawns.len() - 1)]), Some(index));
                }
                changed = true;
            }
            if let (Some((cols, rows, walkers)), Some(PuzzleState::Floor { safe, half, .. })) = (floor_reset, &mut next) {
                *safe = self.quest.floor_redraw(cols, rows, level, *half, safe);
                for who in walkers {
                    if let Some(slot) = slots.iter().position(|a| *a == who) {
                        if self.players.get(&who).is_some_and(|p| p.wing == Some(index)) {
                            self.warp(who, map.point(def.spawns[floor_spot(slot, swapped).min(def.spawns.len() - 1)]), Some(index));
                        }
                    }
                }
            }
            let people = here.len();
            let load = new_load.map(|(plates, done, round)| (self.plates_need(plates, people, Some(&done)), round));
            let marks = new_marks.map(|n| self.quest.shuffle(n));
            let run = self.quest.runs[index].as_mut().unwrap();
            for _ in 0..mistakes {
                run.miss();
            }
            run.penalty += fine;
            if let Some(state) = next {
                run.state = state;
            }
            if let (Some((load, next_round)), PuzzleState::Plates { need, pulled, round, .. }) = (load, &mut run.state) {
                *need = load;
                *pulled = false;
                if next_round {
                    *round += 1;
                }
                changed = true;
            }
            if let (Some(marks), PuzzleState::Cellar { symbols, shuffle, .. }) = (marks, &mut run.state) {
                *symbols = marks;
                *shuffle = false;
                changed = true;
            }
            if !run.hint && run.hint_after.is_some_and(|after| elapsed >= after) {
                run.hint = true;
                changed = true;
            }
            let out_of_time = elapsed + run.penalty >= run.allowed();
            if changed {
                self.revision += 1;
            }
            if safe_opened.is_some() && !solved && !out_of_time {
                self.safe_keep(index);
            }
            if solved {
                self.quest_finish(index, Outcome::Solved);
            } else if stranded && !self.lost_awaited(index) {
                self.quest_finish(index, Outcome::Skipped);
            } else if over || out_of_time {
                self.quest_finish(index, Outcome::Timeout);
            } else {
                self.quest_fill_side(index, def, &here);
            }
        }
        self.photo_keep();
    }
    /// Static description for clients, published once with the room.
    pub fn quest_defs(&self) -> Value {
        let Some(quest) = &self.map.quest else { return Value::Null };
        let origin = Vector::from_array(self.map.origin);
        let point = |p: &[f32; 3]| (Vector::from_array(*p) + origin).to_array().map(|x| round(x, 1e3));
        // The complete wing travels in one room property. Omit redundant
        // decimal places on whole metres, retaining fractional coordinates.
        let metres = |m: f64| if m.fract() == 0. && m.abs() <= i32::MAX as f64 { json!(m as i32) } else { json!(m) };
        let zone = |z: &Zone| json!({"min":point(&z.min),"max":point(&z.max)});
        json!({
            "goal": QUEST_GOAL,
            "party": true,
            "hunt": {"clear": true, "spots": quest.hunt.len(), "kinds": HUNT_KINDS, "points": HUNT_POINTS, "room_points": ROOM_BASE, "reach": HUNT_REACH},
            // What a solved room pays each member at each level, and what a mistake costs on hard.
            // `room_points`: the least a solved room pays at each level (quest_score.rs has the bonuses).
            "levels": {"room_points": LEVELS.map(|l| room_points(l, 1, 1, 1).0), "fine": FINE},
            "scoring": {"base": ROOM_BASE, "speed": SPEED_BONUS.map(|(thirds, p)| json!([thirds, p])), "clean": CLEAN_BONUS, "tenths": LEVELS.map(Difficulty::tenths), "payoff": [PAYOFF_SOLVED, PAYOFF_FAILED]},
            "bounds": [quest.bounds[0] + origin.x, quest.bounds[1] + origin.z, quest.bounds[2] + origin.x, quest.bounds[3] + origin.z],
            "rooms": quest.rooms.iter().map(|r| json!({
                "id": r.id, "title": r.title, "limit": r.limit, "props": r.props, "min": r.min, "max": r.spawns.len(),
                "center": point(&r.center).map(metres), "size": r.size.map(|m| metres(m.into())), "board": [round(r.board[0] + origin.x, 1e3), round(r.board[1] + origin.y, 1e3), round(r.board[2] + origin.z, 1e3), round(r.board[3], 1e2)],
                "puzzle": match &r.puzzle {
                    PuzzleDef::Wardrobe { photo } => json!({"type":"wardrobe","photo":photo.as_ref().map(|p| p.public(&point))}),
                    PuzzleDef::Sequence { buttons, length } => json!({"type":"sequence","buttons":buttons.iter().map(point).collect::<Vec<_>>(),"length":length}),
                    PuzzleDef::Scale { zone: z, kind, .. } => json!({"type":"scale","zone":zone(z),"kind":kind}),
                    PuzzleDef::Deliver { zone: z, kind, all_hands } => json!({"type":"deliver","zone":zone(z),"kind":kind,"all_hands":all_hands}),
                    PuzzleDef::Sort { bins, kinds, secret } => json!({"type":"sort","bins":bins.iter().map(zone).collect::<Vec<_>>(),"kinds":kinds,"secret":secret}),
                    PuzzleDef::Reach { button } => json!({"type":"reach","button":point(button)}),
                    PuzzleDef::Floor { origin, cols, rows, tile, goal } => json!({"type":"floor","origin":point(origin),"cols":cols,"rows":rows,"tile":tile,"goal":zone(goal)}),
                    PuzzleDef::Boiler { valves } => json!({"type":"boiler","valves":valves.iter().map(point).collect::<Vec<_>>(),"band":[BOILER_BAND.start(), BOILER_BAND.end()],"hold":BOILER_HOLD}),
                    PuzzleDef::Memory { drawers } => json!({"type":"memory","drawers":drawers.iter().map(point).collect::<Vec<_>>()}),
                    PuzzleDef::Mirrors { mirrors, plates, source, receiver } => json!({"type":"mirrors","mirrors":mirrors.iter().map(point).collect::<Vec<_>>(),"plates":plates.iter().map(zone).collect::<Vec<_>>(),"source":point(source),"receiver":point(receiver)}),
                    PuzzleDef::Gather { goal, fall_below } => json!({"type":"gather","goal":zone(goal),"fall_below":fall_below}),
                    PuzzleDef::Pipes { tiles, cols, rows } => json!({"type":"pipes","tiles":tiles.iter().map(point).collect::<Vec<_>>(),"cols":cols,"rows":rows}),
                    PuzzleDef::Order { zone: z, kinds, length } => json!({"type":"order","zone":zone(z),"kinds":kinds,"length":length}),
                    PuzzleDef::Plates { plates, lever } => json!({"type":"plates","plates":plates.iter().map(zone).collect::<Vec<_>>(),"lever":point(lever)}),
                    PuzzleDef::Toss { targets, kind, length, field } => json!({"type":"toss","targets":targets.iter().map(zone).collect::<Vec<_>>(),"kind":kind,"length":length,"field":zone(field)}),
                    PuzzleDef::Relay { buttons, length, window } => json!({"type":"relay","buttons":buttons.iter().map(point).collect::<Vec<_>>(),"length":length,"window":window}),
                    PuzzleDef::Cellar { buttons, length } => json!({"type":"cellar","buttons":buttons.iter().map(point).collect::<Vec<_>>(),"length":length}),
                    PuzzleDef::Simon { bells, rounds, first } => json!({"type":"simon","bells":bells.iter().map(point).collect::<Vec<_>>(),"rounds":rounds,"first":first}),
                    PuzzleDef::Voyage { signs, symbols } => {
                        // Where each sign hangs over the line, for clients to draw it.
                        let track = crate::activities::Track::new(&self.map);
                        let hung: Vec<_> = signs.iter().map(|f| (track.at(f * track.length) + origin + Vector::Y * 4.4).to_array().map(|x| round(x, 1e3))).collect();
                        json!({"type":"voyage","signs":hung,"symbols":symbols})
                    }
                    PuzzleDef::Safe { buttons, vault, pages, gauge } => json!({"type":"safe","buttons":buttons.iter().map(point).collect::<Vec<_>>(),"vault":zone(vault),
                        "pages":pages.iter().map(|p| [round(p[0] + origin.x, 1e3), round(p[1] + origin.y, 1e3), round(p[2] + origin.z, 1e3), p[3] as f64]).collect::<Vec<_>>(),
                        "gauge":[round(gauge[0] + origin.x, 1e3), round(gauge[1] + origin.y, 1e3), round(gauge[2] + origin.z, 1e3), gauge[3] as f64]}),
                    PuzzleDef::Curling { sheet, x, hog_near, hog_far, tee, back, rings } => json!({"type":"curling","sheet":zone(sheet),"x":round(x + origin.x, 1e3),
                        "hog_near":round(hog_near + origin.z, 1e3),"hog_far":round(hog_far + origin.z, 1e3),"tee":round(tee + origin.z, 1e3),"back":round(back + origin.z, 1e3),"rings":rings,"floor":round(origin.y, 1e3)}),
                    PuzzleDef::Snowman { build, yard, accessories, faces, gallery } => json!({"type":"snowman","build":zone(build),"yard":zone(yard),"accessories":accessories,"faces":faces.iter().map(point).collect::<Vec<_>>(),"gallery":round(*gallery + origin.y, 1e3)}),
                    PuzzleDef::Mailrush { chute, belt, lamp, overflow, boxes, wagon, pad, buttons, gallery, clock, notice } => json!({"type":"mailrush","chute":point(chute),"belt":zone(belt),
                        "lamp":zone(lamp),"overflow":zone(overflow),"boxes":boxes.iter().map(zone).collect::<Vec<_>>(),"wagon":zone(wagon),"pad":zone(pad),"buttons":buttons.iter().map(point).collect::<Vec<_>>(),
                        "gallery":zone(gallery),"clock":[round(clock[0] + origin.x, 1e3), round(clock[1] + origin.y, 1e3), round(clock[2] + origin.z, 1e3), clock[3] as f64],
                        "notice":[round(notice[0] + origin.x, 1e3), round(notice[1] + origin.y, 1e3), round(notice[2] + origin.z, 1e3), notice[3] as f64],"kinds":PARCEL_KINDS,"limits":LEVELS.map(mail_limit),"fine":MAIL_FINE}),
                    PuzzleDef::Scales { pans, size, gallery, gauge, pivot, weights } => json!({"type":"scales","pans":pans.iter().map(point).collect::<Vec<_>>(),"size":size,"gallery":zone(gallery),
                        "gauge":[round(gauge[0] + origin.x, 1e3), round(gauge[1] + origin.y, 1e3), round(gauge[2] + origin.z, 1e3), gauge[3] as f64],"pivot":point(pivot),"weights":weights,
                        "robot":ROBOT_KG,"stroke":SCALE_STROKE,"full":SCALE_FULL,"limits":LEVELS.map(scales_limit)}),
                    PuzzleDef::Loom { buttons } => json!({"type":"loom","buttons":buttons.iter().map(point).collect::<Vec<_>>()}),
                    // ROOMS: new puzzle types add their arm above this line.
                },
            })).collect::<Vec<_>>(),
        })
    }
    fn quest_snapshot(&self) -> Value {
        let Some(quest) = &self.map.quest else { return Value::Null };
        let teams: Vec<Value> = (1..=MAX_TEAMS as u8)
            .filter_map(|team| {
                let members = self.quest.members(team);
                (!members.is_empty()).then(|| {
                    let place = match self.quest.running(team) {
                        Some(room) => quest.rooms[room].id.clone(),
                        None if members.iter().all(|a| self.activities.berths.contains(a)) => "train".into(),
                        None => "hall".into(),
                    };
                    json!({"id":team,"name":self.quest.names[team as usize - 1],"members":members,"place":place})
                })
            })
            .collect();
        let rooms: Vec<Value> = quest
            .rooms
            .iter()
            .zip(&self.quest.runs)
            .enumerate()
            .map(|(index, (def, run))| match run {
                None => json!({"id":def.id,"team":0}),
                Some(run) => {
                    // The clock stops at the end, for the beat.
                    let now = run.ended.map_or(self.tick, |e| e.at);
                    let elapsed = (now.saturating_sub(run.started) / TICK_HZ as u64) as u32;
                    // Old clients read the parameters a level changes from the room's definition; what
                    // the level drew is added here (`hold`, `band`, `pairs`, `length`, `rounds`, ...).
                    // Match the judge's roster. Disconnected guests and team members
                    // sent home no longer count towards the live targets.
                    let present = |a: &&i32| self.players.get(*a).is_some_and(|p| p.wing == Some(index) && p.role.visit.is_none());
                    let participants = || run.slots.iter().filter(present).count();
                    let mut state = match &run.state {
                        PuzzleState::Wardrobe { costumes, face, hold, photo, held } => {
                            let picture = match (&def.puzzle, photo) {
                                (PuzzleDef::Wardrobe { photo: Some(frame) }, Some(p)) => p.public(frame, run.hint || run.level == Difficulty::Easy),
                                _ => Value::Null,
                            };
                            json!({"costumes":costumes,"face":face,"hold":hold / TICK_HZ,"held":held / TICK_HZ,"photo":picture})
                        }
                        PuzzleState::Sequence { code, entered } => {
                            // Change the call signs at each tape boundary, in sync on both sides.
                            // The physical button indices stay stable for legacy clients.
                            let width = match &def.puzzle { PuzzleDef::Sequence { buttons, .. } => buttons.len(), _ => 0 };
                            let group = (*entered).min(code.len().saturating_sub(1)) / 3;
                            let shift = (run.started as usize % 6 + 5 * group) % 6;
                            let coded = width == 6 && run.level != Difficulty::Easy;
                            json!({"code":code, "entered":entered, "shift":coded.then_some(shift)})
                        },
                        PuzzleState::Scale { target, current, .. } => json!({"target":round(*target, 1e2),"current":round(*current, 1e2)}),
                        PuzzleState::Deliver { placed, total } => {
                            let hands = def.props.iter().map(|i| self.prop_holders(*i).count()).max().unwrap_or(0);
                            json!({"placed":placed,"total":total,"hands":hands,"carriers":participants()})
                        },
                        PuzzleState::Sort { wants, placed, total, strict } => json!({"wants":wants,"placed":placed,"total":total,"strict":strict}),
                        PuzzleState::Reach { pressed } => json!({"pressed":pressed}),
                        // On Hard, lamp_rows is zero during the second crossing's blackouts.
                        PuzzleState::Floor { safe, arrived, fell, half, lamp } => {
                            let walkers = run.slots.iter().skip(*half as usize).step_by(2).filter(present).count();
                            // Send the original order with the route on every difficulty. Movement can
                            // arrive before the path, and a departure must not renumber the other slots.
                            let mut floor = json!({"safe":safe.iter().map(|s| *s as u8).collect::<Vec<_>>(),"arrived":arrived,"walkers":walkers,
                                "slots":run.slots,"fell":fell,"half":half,"lamp":lamp.first,"lamp_rows":lamp.count});
                            if run.level == Difficulty::Hard {
                                floor["lamp_started"] = Value::from(lamp.started);
                                if !lamp.waiting.is_empty() {
                                    floor["lamp_waiting"] = json!(lamp.waiting);
                                }
                            }
                            floor
                        },
                        // `owners`: whose each valve is (2.25); `coupled`: hard sends part of a let-off into the next one.
                        PuzzleState::Boiler { pressure, steady, draws } => {
                            let rules = BoilerRules::new(run.level, participants(), pressure.len());
                            let rate: Vec<_> = draws.iter().map(|&draw| rules.rate(draw)).collect();
                            json!({"pressure":pressure.iter().map(|p| gauge_reading(*p, rules.band)).collect::<Vec<_>>(),"rate":rate,"vent":BOILER_VENT,
                                "steady":steady / TICK_HZ,"band":rules.band,"hold":rules.hold,"paired":rules.paired,
                                "owners":self.quest_owners(index, run, pressure.len()),"coupled":if run.level == Difficulty::Hard { BOILER_COUPLED } else { 0. }})
                        },
                        // A closed drawer does not say what is inside; one out of play (easy) is -2.
                        PuzzleState::Memory { symbols, matched, open, streak, glimpse, .. } => json!({
                            "streak":streak, "glimpse":glimpse.map(|(i,_)| [i, symbols[i] as usize]),
                            "drawers":symbols.iter().enumerate().map(|(i, s)| if *s == LOCKED { -2 } else if matched[i] || open.contains(&i) { *s as i32 } else { -1 }).collect::<Vec<_>>(),
                            "matched":matched.iter().zip(symbols).filter(|(m, s)| **m && **s != LOCKED).count(),
                            "pairs":symbols.iter().filter(|s| **s != LOCKED).count() / 2,
                        }),
                        PuzzleState::Mirrors { angle, target, lit, held } => {
                            let plates = match &def.puzzle {
                                PuzzleDef::Mirrors { plates, .. } => plates.as_slice(),
                                _ => &[],
                            };
                            let occupied: Vec<bool> = plates.iter().map(|plate| run.slots.iter().filter(present).any(|a| {
                                plate.contains(&self.map, self.physics.bodies[self.players[a].body].translation())
                            })).collect();
                            // The sight marks show the optical axes, never a sequence of moves.
                            json!({"angle":angle,"axis":target,"lit":lit,"plates_needed":plates.len().min(participants().max(1)),
                                   "occupied":occupied,"hold_pct":held.saturating_mul(100)/TICK_HZ})
                        },
                        PuzzleState::Gather { inside } => json!({"inside":inside,"total":participants()}),
                        PuzzleState::Pipes { shape, turn, wet, enter, leave, held } => json!({"shape":shape,"turn":turn,"wet":wet.iter().map(|w| *w as u8).collect::<Vec<_>>(),"enter":enter,"leave":leave,"flowing":*held>0}),
                        PuzzleState::Order { recipe, done, .. } => json!({"recipe":recipe,"done":done}),
                        PuzzleState::Plates { need, stand, round, rounds, .. } => json!({"need":need,"stand":stand,"round":round,"rounds":rounds}),
                        PuzzleState::Toss { order, hit, by, refused, .. } => json!({"order":order,"hit":hit,"by":by,"refused":refused,"throwers":participants()}),
                        PuzzleState::Relay { symbols, show, streak, length, window, until, pressed } => json!({
                            "symbols":symbols,"show":show,"streak":streak,"length":length,"window":window,
                            "until":until,"accepted":pressed
                        }),
                        PuzzleState::Cellar { symbols, code, entered, .. } => json!({"symbols":symbols,"code":code,"entered":entered}),
                        // The tune itself is not told: only the bell that sounds now.
                        // `owners` (2.25): whose each bell is. `by_ear` (hard): a 2.25 client lets the tune be heard, not seen.
                        PuzzleState::Simon { round, entered, play_from, cue, beat, rung, last, rounds, first, .. } => json!({"round":round,"entered":entered,"listening":*play_from == 0,"cue":cue,"beat":beat,"rung":rung,"last":last,"rounds":rounds,"first":first,
                            // One-based beat within this phrase, even for a late joiner. No future notes.
                            "position":if *cue >= 0 { 1 + self.tick.saturating_sub(*play_from) / SIMON_NOTE } else { 0 },
                            "owners":self.quest_owners(index, run, match &def.puzzle { PuzzleDef::Simon { bells, .. } => bells.len(), _ => 0 }),"by_ear":run.level == Difficulty::Hard}),
                        // `code` stays whole for 2.24 clients (they draw every sign); a 2.25 client shows a sign's symbol
                        // only for the first `near`, which is the same moment for everybody.
                        PuzzleState::Voyage { code, entered, departed, passed, in_time, near } => json!({"code":code,"entered":entered,"departed":departed,"passed":passed,"in_time":in_time,"near":near}),
                        PuzzleState::Safe(safe) => safe.public(),
                        PuzzleState::Snowman(s) => s.public(),
                        PuzzleState::Curling(c) => c.public(&def.props.iter().map(|i| self.map.props[*i].kind.clone()).collect::<Vec<_>>()),
                        PuzzleState::Mailrush(m) => m.public(self.tick),
                        PuzzleState::Scales(b) => b.public(self.tick, self.quest_owner(index, run, b.stage)),
                        PuzzleState::Loom(loom) => loom.public(),
                        // ROOMS: new puzzle types add their arm above this line.
                    };
                    let needs_clue = match &run.state {
                        PuzzleState::Floor { half, .. } => run.slots.iter().skip(1 - *half as usize).step_by(2).filter(present).next().is_none(),
                        _ => def.control_slot().is_some() && participants() == 1,
                    };
                    if needs_clue {
                        state["solo"] = Value::Bool(true);
                    }
                    // `started` lets clients count down between snapshots: `limit - (tick - started) / TICK_HZ` with the
                    // room's authored limit is what is left. A level's other limit and the time mistakes cost (hard)
                    // move it, so that a client that knows nothing of levels counts down right as well (on easy it
                    // shows the authored limit until less than that is left). Never before tick 0, so a room
                    // begun in a backend's first minute is told by `begun` (the real start), `limit` and `penalty`.
                    let shift = (run.allowed() as i64 - def.limit as i64 - run.penalty as i64) * TICK_HZ as i64;
                    let started = (run.started as i64 + shift).max(0);
                    let remaining = run.allowed().saturating_sub(elapsed + run.penalty);
                    json!({"id":def.id,"team":run.team,"started":started,"remaining":remaining,"mistakes":run.mistakes,"hint":if run.hint { Value::from(def.hint.clone()) } else { Value::Null },"state":state,
                        "level":run.level.name(),"begun":run.started,"limit":run.allowed(),"penalty":run.penalty,"added":run.added,
                        "finale":run.ended.as_ref().map_or(Value::Null, |e| ended_public(e, self.tick, elapsed, run.mistakes))})
                }
            })
            .collect();
        let results: Vec<Value> = self
            .quest
            .results
            .iter()
            .map(|r| json!({"team":r.team,"room":quest.rooms[r.room].id,"outcome":match r.outcome { Outcome::Solved => "solved", Outcome::Timeout => "timeout", Outcome::Skipped => "skipped" },"seconds":r.seconds,"mistakes":r.mistakes,"level":r.level.name(),"points":r.points,"added":r.added}))
            .collect();
        // Everybody who is here, and everybody who earned something and left.
        let mut scores: Vec<(i32, Score, bool)> = self.quest.scores.iter().map(|(a, s)| (*a, s.clone(), self.players.contains_key(a))).collect();
        for (actor, p) in &self.players {
            if !self.quest.scores.contains_key(actor) && p.role.kind.plays() {
                scores.push((*actor, Score { name: p.name.clone(), ..Default::default() }, true));
            }
        }
        if let Some((who, points, _)) = self.karaoke_held_points() {
            if let Some((_, s, _)) = scores.iter_mut().find(|s| s.0 == who) { s.points = (s.points - points).max(0); }
        }
        scores.sort_by(|a, b| b.1.points.cmp(&a.1.points).then(a.0.cmp(&b.0)));
        let scores: Vec<Value> = scores.into_iter().map(|(actor, s, here)| json!({"actor":actor,"name":s.name,"points":s.points,"finds":s.finds,"rooms":s.rooms,"coins":s.coins,"here":here})).collect();
        let hunt = match &self.quest.hunt {
            None => Value::Null,
            Some(h) => {
                let running = h.over == 0;
                let end = if running { self.tick } else { h.over };
                let mut areas: Vec<&str> = h.items.iter().filter(|i| i.found == 0).map(|i| quest.hunt[i.spot].area.as_str()).collect();
                areas.sort();
                areas.dedup();
                json!({
                    "round": self.quest.hunt_round,
                    "kind": h.kind,
                    "count": h.items.len(),
                    "running": running,
                    "remaining": if running { HUNT_LIMIT.saturating_sub((end.saturating_sub(h.started) / TICK_HZ as u64) as u32) } else { 0 },
                    // Only what somebody has already come close to: a client is never told where the rest lie.
                    "items": h.items.iter().filter(|i| i.seen && i.found == 0 && running).map(|i| i.at.to_array().map(|x| round(x, 1e3))).collect::<Vec<_>>(),
                    "found": h.items.iter().filter(|i| i.found != 0).map(|i| json!({"actor":i.found,"name":self.quest.scores.get(&i.found).map(|s| s.name.clone()).unwrap_or_default()})).collect::<Vec<_>>(),
                    "hint": if h.hint && running { Value::from(areas) } else { Value::Null },
                })
            }
        };
        let records = |all: &BTreeMap<String, RoomRecord>| all.iter().map(|(room, r)| (room.clone(), r.public())).collect::<serde_json::Map<_, _>>();
        // `minutes` is the clock face older clients draw; `solved` of `goal` is the evening's real count.
        json!({"minutes":self.quest_clock(),"solved":self.quest.solved,"goal":self.quest.goal,"goal_suggested":goal_suggested((1..=MAX_TEAMS as u8).filter(|t| !self.quest.members(*t).is_empty()).count()),
        "party": self.quest.party.snapshot(),
        "records":records(&self.quest.records),"alltime":records(&self.quest.alltime),"struck":self.quest.struck,"difficulty":self.quest.difficulty.name(),"teams":teams,"rooms":rooms,"results":results,"result_offset":self.quest.result_offset,"scores":scores,"hunt":hunt,"board":self.quest.board,"coin":self.quest.coin.as_ref().map_or(Value::Null,|c|json!({"round":c.round,"at":c.at.to_array().map(|x|round(x,1e3))})),"coin_taken":{"round":self.quest.coin_taken.0,"actor":self.quest.coin_taken.1},"coin_gifts":self.host_coins_snapshot()})
    }
}
include!("quest_floor_path.rs");
include!("quest_photo.rs");
include!("quest_safe.rs");
include!("quest_snowman.rs");
include!("quest_curling.rs");
/// The new rooms set their own time at each level (their levels change what is asked, not only the clock). Easy asks the
/// least and still gets the most time, then normal, then hard, as in the older rooms (until 2.34 it was the other way
/// round, and real teams ran out on easy). Hard is what a team that knows the room needs and about a third over.
fn new_room_limit(puzzle: &PuzzleDef, level: Difficulty, authored: u32) -> Option<u32> {
    let (easy, hard) = match puzzle {
        PuzzleDef::Safe { .. } => (270, 220),
        PuzzleDef::Snowman { .. } => (190, 155),
        PuzzleDef::Curling { .. } => (320, 280),
        _ => return None,
    };
    Some(match level { Difficulty::Easy => easy, Difficulty::Normal => authored, Difficulty::Hard => hard })
}
include!("quest_time.rs");
include!("quest_score.rs");
include!("quest_mailrush.rs");
include!("quest_scales.rs");
include!("quest_loom.rs");
#[cfg(test)]
include!("quest_replace_tests.rs");
/// xorshift64*: unpredictable enough for puzzle answers, no dependency.
fn xorshift(seed: &mut u64, below: usize) -> usize {
    *seed ^= *seed >> 12;
    *seed ^= *seed << 25;
    *seed ^= *seed >> 27;
    ((seed.wrapping_mul(0x2545F4914F6CDD1D) >> 33) as usize) % below.max(1)
}
/// Whether (x, z) is inside the polygon (even-odd rule).
fn inside(outline: &[[f32; 2]], x: f32, z: f32) -> bool {
    let mut odd = false;
    let mut j = outline.len().wrapping_sub(1);
    for i in 0..outline.len() {
        let (a, b) = (outline[i], outline[j]);
        if (a[1] > z) != (b[1] > z) && x < (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]) + a[0] {
            odd = !odd;
        }
        j = i;
    }
    odd
}

#[cfg(test)]
mod level_regression {
    use super::*;
    /// The shipped map, `guests` guests in team 1, a host (actor 9), the evening at `level`; the index of room `id`.
    fn room(level: Difficulty, guests: i32, id: &str) -> (Room, usize) {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("levels".into(), map, 11).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        r.join(9, "host".into()).unwrap();
        r.set_role(9, StageRole::Host).unwrap();
        r.quest_command(9, QuestCommand::Difficulty { level }).unwrap();
        for actor in 1..=guests {
            r.quest_command(9, QuestCommand::Assign { actor, team: 1 }).unwrap();
        }
        let index = r.quest_room(id).unwrap();
        (r, index)
    }

    fn state(r: &Room, index: usize) -> Value {
        r.quest_snapshot()["rooms"][index]["state"].clone()
    }

    #[test]
    fn two_pairs_give_a_timed_glimpse_without_opening_a_drawer() {
        for (level, duration) in [(Difficulty::Easy, 3 * TICK_HZ), (Difficulty::Normal, 3 * TICK_HZ / 2), (Difficulty::Hard, 3 * TICK_HZ / 4)] {
            let (mut r, index) = room(level, 1, "memory");
            r.quest_command(9, QuestCommand::Start { team: 1, room: "memory".into() }).unwrap();
            let map = r.map.clone();
            let PuzzleDef::Memory { drawers } = &map.quest.as_ref().unwrap().rooms[index].puzzle else { unreachable!() };
            let PuzzleState::Memory { symbols, .. } = &r.quest.runs[index].as_ref().unwrap().state else { unreachable!() };
            let symbols = symbols.clone();
            let press = |r: &mut Room, d: usize| {
                r.physics.bodies[r.players[&1].body].set_translation(map.point(drawers[d]) - Vector::Z, true);
                r.quest_press(1, d, None, None).unwrap();
            };
            for face in 0..4 {
                for d in (0..symbols.len()).filter(|&d| symbols[d] == face) {
                    press(&mut r, d);
                }
                let shown = state(&r, index);
                assert_eq!(shown["streak"], face + 1);
                if face % 2 == 0 {
                    assert!(shown["glimpse"].is_null());
                    continue;
                }
                let d = shown["glimpse"][0].as_u64().unwrap() as usize;
                assert_eq!(shown["glimpse"][1], symbols[d]);
                assert_eq!(shown["drawers"][d], -1, "only an unmatched, unlocked face may be previewed");
                assert_eq!(shown["matched"], (face + 1) * 2);
                if face == 1 {
                    for _ in 1..duration { r.step(); }
                    assert_eq!(state(&r, index), shown, "{level:?}");
                    r.step();
                    let expired = state(&r, index);
                    assert!(expired["glimpse"].is_null());
                    assert_eq!(expired["drawers"], shown["drawers"]);
                } else {
                    // Pressing its twin during the preview must start a new pair, not finish one.
                    let twin = (0..symbols.len()).find(|&i| i != d && symbols[i] == symbols[d]).unwrap();
                    press(&mut r, twin);
                    let first = state(&r, index);
                    assert!(first["glimpse"].is_null());
                    assert_eq!(first["drawers"][twin], symbols[d]);
                    assert_eq!(first["drawers"][d], -1);
                    assert_eq!(first["matched"], 8);
                    press(&mut r, d);
                    assert_eq!(state(&r, index)["matched"], 10);
                }
            }
        }
    }

    #[test]
    fn telegraph_rotates_call_signs_and_rolls_back_to_the_right_group() {
        for (level, progress, kept) in [(Difficulty::Easy, 3, 3), (Difficulty::Normal, 4, 3), (Difficulty::Hard, 4, 0)] {
            let (mut r, index) = room(level, 2, "telegraph");
            for _ in 0..4 { r.step(); }
            r.quest_command(9, QuestCommand::Start { team: 1, room: "telegraph".into() }).unwrap();
            let map = r.map.clone();
            let PuzzleDef::Sequence { buttons, .. } = &map.quest.as_ref().unwrap().rooms[index].puzzle else { unreachable!() };
            let press = |r: &mut Room, b: usize| {
                r.physics.bodies[r.players[&2].body].set_translation(map.point(buttons[b]) - Vector::X, true);
                r.quest_press(2, b, None, None).unwrap();
            };
            let initial = state(&r, index);
            let code: Vec<usize> = serde_json::from_value(initial["code"].clone()).unwrap();
            let shift = |n: usize| json!((level != Difficulty::Easy).then_some(n));
            assert_eq!(initial["shift"], shift(4));
            for (i, &b) in code[..progress].iter().enumerate() {
                press(&mut r, b);
                assert_eq!(state(&r, index)["shift"], shift(if i < 2 { 4 } else { 3 }));
            }
            let wrong = (0..buttons.len()).find(|b| ![code[0], code[3], code[progress]].contains(b)).unwrap();
            press(&mut r, wrong);
            let retry = &r.quest_snapshot()["rooms"][index];
            assert_eq!(retry["mistakes"], 1);
            assert_eq!(retry["penalty"], if level == Difficulty::Hard { FINE } else { 0 });
            assert_eq!(retry["state"]["entered"], kept, "{level:?}");
            assert_eq!(retry["state"]["shift"], shift(if kept == 0 { 4 } else { 3 }));
            assert_eq!(retry["state"]["code"], initial["code"], "the physical buttons stay put");
            for &b in &code[kept..] { press(&mut r, b); }
            let complete = state(&r, index);
            assert_eq!(complete["entered"], code.len());
            assert_eq!(complete["shift"], shift(if level == Difficulty::Hard { 2 } else { 3 }), "no phantom group after the last hit");
        }
    }

    #[test]
    fn boiler_needles_never_round_an_outside_pressure_into_the_safe_band() {
        for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
            let (mut r, index) = room(level, 2, "boiler");
            r.quest_command(9, QuestCommand::Start { team: 1, room: "boiler".into() }).unwrap();
            let [low, high]: [f32; 2] = serde_json::from_value(state(&r, index)["band"].clone()).unwrap();
            let PuzzleState::Boiler { pressure, .. } = &mut r.quest.runs[index].as_mut().unwrap().state else { unreachable!() };
            pressure.copy_from_slice(&[low - 0.01, low, high, high + 0.01]);
            let (a, b) = (low as i32, high as i32);
            assert_eq!(state(&r, index)["pressure"], json!([a - 1, a, b, b + 1]));
        }
    }

    #[test]
    fn mirror_plate_lamps_and_hold_use_the_same_roster_as_the_judge() {
        let (mut r, index) = room(Difficulty::Normal, 2, "mirrors");
        r.quest_command(9, QuestCommand::Start { team: 1, room: "mirrors".into() }).unwrap();
        r.quest_command(9, QuestCommand::Visit { room: "mirrors".into() }).unwrap();
        let map = r.map.clone();
        let PuzzleDef::Mirrors { plates, .. } = &map.quest.as_ref().unwrap().rooms[index].puzzle else { unreachable!() };
        let centre = |p: &Zone| (map.point(p.min) + map.point(p.max)) * 0.5;
        let PuzzleState::Mirrors { angle, target, .. } = &mut r.quest.runs[index].as_mut().unwrap().state else { unreachable!() };
        angle.clone_from(target);
        r.physics.bodies[r.players[&1].body].set_translation(centre(&plates[0]), true);
        r.physics.bodies[r.players[&9].body].set_translation(centre(&plates[1]), true);
        r.step();
        let waiting = state(&r, index);
        assert_eq!(waiting["occupied"], json!([true, false]), "a visiting host cannot stand in");
        assert_eq!(waiting["plates_needed"], 2);
        assert_eq!(waiting["hold_pct"], 0);
        r.quest_command(9, QuestCommand::Back).unwrap();
        r.physics.bodies[r.players[&2].body].set_translation(centre(&plates[1]), true);
        for _ in 0..TICK_HZ / 2 { r.step(); }
        let holding = state(&r, index);
        assert_eq!(holding["occupied"], json!([true, true]));
        assert_eq!(holding["hold_pct"], 50);
        r.leave(2).unwrap();
        let alone = state(&r, index);
        assert_eq!(alone["occupied"], json!([true, false]));
        assert_eq!(alone["plates_needed"], 1);
    }

    #[test]
    fn the_mirrors_ask_for_the_trick_never_on_easy_and_always_on_hard() {
        for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
            let (mut r, index) = room(level, 1, "mirrors");
            // How far the last mirror is off once the others are put right one after another from the first.
            let mut off = [0; 4];
            for _ in 0..40 {
                r.quest_command(9, QuestCommand::Start { team: 1, room: "mirrors".into() }).unwrap();
                let PuzzleState::Mirrors { angle, target, .. } = &r.quest.runs[index].as_ref().unwrap().state else { panic!("not the mirrors") };
                let (mut a, n) = (angle.clone(), angle.len());
                for i in 0..n - 1 {
                    while a[i] != target[i] {
                        a[i] = (a[i] + 1) % 4;
                        a[i + 1] = (a[i + 1] + 1) % 4;
                    }
                }
                off[((target[n - 1] + 4 - a[n - 1]) % 4) as usize] += 1;
                r.quest_command(9, QuestCommand::Skip { room: "mirrors".into() }).unwrap();
            }
            match level {
                Difficulty::Easy => assert_eq!(off, [40, 0, 0, 0], "easy: the sweep alone does it"),
                Difficulty::Normal => assert!(off[0] > 5 && off[2] > 5 && off[1] + off[3] == 0, "normal: sometimes two quarters off, never one: {off:?}"),
                Difficulty::Hard => assert_eq!(off, [0, 0, 40, 0], "hard: always two quarters off"),
            }
        }
    }

    #[test]
    fn a_mismatched_pair_shows_three_seconds_on_easy_and_under_one_on_hard() {
        for (level, ticks) in [(Difficulty::Easy, crate::ticks(3.)), (Difficulty::Normal, crate::ticks(1.5)), (Difficulty::Hard, crate::ticks(0.75) - 1)] {
            let (mut r, index) = room(level, 1, "memory");
            r.quest_command(9, QuestCommand::Start { team: 1, room: "memory".into() }).unwrap();
            let map = r.map.clone();
            let PuzzleDef::Memory { drawers } = &map.quest.as_ref().unwrap().rooms[index].puzzle else { panic!("not the pantry") };
            let PuzzleState::Memory { symbols, .. } = &r.quest.runs[index].as_ref().unwrap().state else { panic!("not the pantry") };
            let other = (1..symbols.len()).find(|d| symbols[*d] != symbols[0] && symbols[*d] != LOCKED).unwrap();
            for d in [0, other] {
                // A step in front of the drawer.
                let body = r.players[&1].body;
                r.physics.bodies[body].set_translation(map.point(drawers[d]) - Vector::Z, true);
                r.quest_press(1, d, None, None).unwrap();
            }
            let opened = r.tick;
            let shut = (0..200).find_map(|_| {
                r.step();
                matches!(&r.quest.runs[index].as_ref().unwrap().state, PuzzleState::Memory { open, .. } if open.is_empty()).then_some(r.tick - opened)
            });
            assert_eq!(shut, Some(ticks), "{level:?}");
            assert_eq!(r.quest.runs[index].as_ref().unwrap().penalty, 0, "opening drawers that differ is never fined");
        }
    }
}

#[cfg(test)]
mod coin_regression {
    use super::*;
    /// The shipped map, `guests` guests in from the hall, settled.
    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("coins".into(), map, 3).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        for _ in 0..crate::ticks(1.5) {
            r.step();
        }
        r
    }
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation()
    }
    /// One tick of `actor` walking toward (x, z); everybody else stands.
    fn stride(r: &mut Room, actor: i32, x: f32, z: f32, seq: &mut u32) -> f32 {
        stride_jumping(r, actor, x, z, seq, false)
    }
    /// The same, pressing jump this tick (a person held at a ledge jumps; the stock jump clears 1.4 m).
    fn stride_jumping(r: &mut Room, actor: i32, x: f32, z: f32, seq: &mut u32, jump: bool) -> f32 {
        let here = at(r, actor);
        let (dx, dz) = (x - here.x, z - here.z);
        let far = (dx * dx + dz * dz).sqrt();
        *seq += 1;
        let scale = far.max(1.);
        r.input(actor, Input { seq: *seq, direction: [dx / scale, dz / scale], yaw: dx.atan2(dz).to_degrees(), jump, ..Default::default() }).unwrap();
        r.step();
        far
    }
    /// Sets a coin down by hand at a world point on the ground, as `coin_step` would.
    fn lay(r: &mut Room, at: Vector) -> u32 {
        r.quest.coin_round += 1;
        r.quest.coin = Some(MapCoin { at, round: r.quest.coin_round });
        r.quest.coin_next = u64::MAX;
        r.quest.coin_round
    }
    fn coins_of(r: &Room, actor: i32) -> u32 {
        r.quest.scores.get(&actor).map_or(0, |s| s.coins)
    }
    /// Ground under a world (x, z), from head height.
    fn ground(r: &Room, x: f32, z: f32) -> Vector {
        let from = Vector::new(x, r.map.origin[1] + 2.6, z);
        let (_, t) = r.physics.cast_ray(&Ray::new(from, Vector::NEG_Y), 6., true, QueryFilter::only_fixed().exclude_sensors()).unwrap();
        from - Vector::Y * t
    }
    /// A route on foot over the coins' own grid between two of its cells (breadth first, four ways), as
    /// world points: what the test walks, so a coin the survey calls reachable is walked to for real.
    fn route(r: &Room, cells: &[Vector], from: Vector, to: Vector) -> Option<Vec<Vector>> {
        let key = |v: Vector| (((v.x - r.map.origin[0]) / COIN_CELL).round() as i32, ((v.z - r.map.origin[2]) / COIN_CELL).round() as i32);
        // Around the props where they stand now (the survey leaves them out: they are pushed about).
        let people: Vec<ColliderHandle> = r.players.values().map(|p| p.collider).collect();
        let not_people = |handle: ColliderHandle, _: &Collider| !people.contains(&handle);
        let free = |v: &Vector| {
            // At the knee and at the chest: a carriage standing at the platform has its floor at 0.8 m, over a knee.
            let filter = QueryFilter::default().exclude_sensors().predicate(&not_people);
            [0.4, 1.0].iter().all(|up| [Vector::X, Vector::NEG_X, Vector::Z, Vector::NEG_Z].iter().all(|dir| r.physics.cast_ray(&Ray::new(*v + Vector::Y * *up, *dir), 0.45, true, filter).is_none()))
                && r.physics.cast_ray(&Ray::new(*v + Vector::Y * 1.8, Vector::NEG_Y), 1.75, true, filter).is_none()
        };
        let known: std::collections::HashMap<(i32, i32), Vector> = cells.iter().filter(|v| free(v) || v.distance(to) < 0.1).map(|v| (key(*v), *v)).collect();
        let start = key(*known.values().min_by(|a, b| a.distance(from).total_cmp(&b.distance(from)))?);
        let goal = key(to);
        let mut came: std::collections::HashMap<(i32, i32), (i32, i32)> = std::collections::HashMap::new();
        let mut queue = std::collections::VecDeque::from([start]);
        came.insert(start, start);
        while let Some(c) = queue.pop_front() {
            if c == goal {
                let mut path = vec![known[&c]];
                let mut k = c;
                while came[&k] != k {
                    k = came[&k];
                    if let Some(v) = known.get(&k) {
                        path.push(*v);
                    }
                }
                path.reverse();
                return Some(path);
            }
            for d in [(1, 0), (-1, 0), (0, 1), (0, -1)] {
                let n = (c.0 + d.0, c.1 + d.1);
                if known.contains_key(&n) && !came.contains_key(&n) {
                    came.insert(n, c);
                    queue.push_back(n);
                }
            }
        }
        None
    }

    /// The express yard's apron ("Wing floor", top 0.0) stands 0.31 m over the snowfield; along its south edge the drifts
    /// either ramp up to it or leave a gully in front of it (x ≈ 26). Nobody is kept there: walking north into it, one jump
    /// puts one on the apron everywhere, and from the apron one walks down south and away (2.25 int, places-c's coin stop).
    #[test]
    fn the_wing_floors_south_edge_keeps_nobody() {
        let o = Vector::new(0., 0., -68.);
        for x in [14.5f32, 20., 26., 30., 32.5, 33.2] {
            let mut r = room(1);
            let b = r.players[&1].body;
            r.physics.bodies[b].set_translation(Vector::new(x + o.x, 0.5, -54.7 + o.z), true);
            for _ in 0..crate::ticks(0.5) { r.step(); }
            let (mut seq, mut jumped) = (0u32, false);
            for _ in 0..crate::ticks(4.) {
                let z = at(&r, 1).z - o.z;
                let jump = !jumped && z > -53.6;
                jumped |= jump;
                seq += 1;
                r.input(1, Input { seq, direction: [0., 1.], yaw: 0., jump, ..Default::default() }).unwrap();
                r.step();
            }
            let end = at(&r, 1) - o;
            assert!(end.z > -50. && end.y > 0.8, "x {x}: one jump up onto the apron ({end:?})");
            for _ in 0..crate::ticks(3.5) { stride(&mut r, 1, x + o.x, -56. + o.z, &mut seq); }
            for _ in 0..crate::ticks(3.) { stride(&mut r, 1, x + o.x, -58. + o.z, &mut seq); }
            let away = at(&r, 1) - o;
            assert!(away.z < -56.5, "x {x}: down off the apron and away south ({away:?})");
        }
    }

    #[test]
    fn coins_come_out_on_ground_one_walks_to_indoors_and_out() {
        let mut r = room(1);
        let clock = std::time::Instant::now();
        let cells = r.coin_survey();
        println!("surveyed in {:?}", clock.elapsed());
        assert!(cells.len() > 4000, "a good part of the estate is coin ground ({} cells)", cells.len());
        let roofed = |r: &Room, v: Vector| r.physics.cast_ray(&Ray::new(v + Vector::Y * 2.2, Vector::Y), 30., true, QueryFilter::only_fixed().exclude_sensors()).is_some();
        let indoors = cells.iter().filter(|v| roofed(&r, **v)).count();
        println!("coin ground: {} cells, {} of them under a roof", cells.len(), indoors);
        assert!(indoors > 100 && indoors < cells.len() - 1000, "indoors and out ({indoors} of {} under a roof)", cells.len());
        let wing = r.map.quest.as_ref().unwrap().bounds;
        for v in &cells {
            let local = *v - Vector::from_array(r.map.origin);
            assert!(!r.map.icy(v.x, v.y, v.z), "no coin on the ice at {local:?}");
            assert!(local.x < wing[0] || local.x > wing[2] || local.z < wing[1] || local.z > wing[3], "no coin in the wing");
            assert!((ground(&r, v.x, v.z).y - v.y).abs() < 0.01, "on the ground at {local:?}");
            // The snowglobe room behind the rail gate (Wing floor x -4..4, z -41.5..-35.5): shut until the signals are solved.
            assert!(!(local.x > -4. && local.x < 4. && local.z > -41.5 && local.z < -35.5), "no coin behind the shut rail gate at {local:?}");
        }
        // Coins as they are drawn: each on that ground, nothing standing there, a hand's breadth up.
        for _ in 0..300 {
            let coin = r.coin_place().expect("a place is found");
            let below = ground(&r, coin.x, coin.z);
            assert!((coin.y - below.y - 0.12).abs() < 0.02, "a coin lies just over the ground: {coin:?} over {below:?}");
            assert!(cells.iter().any(|g| g.distance(coin - Vector::Y * 0.12) < 0.01));
        }
    }

    #[test]
    fn a_coin_is_walked_to_from_the_hall_wherever_it_comes_out() {
        let mut r = room(1);
        // A route across the estate, not the train: its own timetable (2.18.3) would set off during the long walk.
        r.train_every = 0;
        let walkable = r.walk_survey();
        let mut seq = 0;
        let mut taken = 0;
        for n in 0..25 {
            let coin = loop {
                let c = r.coin_place().unwrap();
                // Far enough to be a walk across the estate, not a step.
                if c.distance(at(&r, 1)) > 12. {
                    break c;
                }
            };
            let round = lay(&mut r, coin);
            let me = at(&r, 1);
            let path = route(&r, &walkable, me, coin - Vector::Y * 0.12).unwrap_or_else(|| panic!("coin {n} at {coin:?} has a route"));
            'walk: for (k, point) in path.iter().enumerate() {
                // (2.25 int: held at a ledge the walker jumps, as a person does — the grid joins cells across the 0.31 m
                // edge of the wing floor's apron where a drift leaves a gully in front of it; wing_floor_edge test.)
                let (mut best, mut held) = (f32::MAX, 0);
                for _ in 0..90 {
                    if r.quest.coin.is_none() {
                        break 'walk;
                    }
                    let far = stride_jumping(&mut r, 1, point.x, point.z, &mut seq, held >= crate::ticks(0.6) as i32);
                    if far < if k + 1 == path.len() { 0.2 } else { 0.45 } {
                        continue 'walk;
                    }
                    if far < best - 0.05 { best = far; held = 0; } else { held += 1; }
                    if held > crate::ticks(0.6) as i32 { held = 0; }
                }
                panic!("coin {n}: stuck at {:?} on the way to {point:?} (coin at {coin:?})", at(&r, 1));
            }
            for _ in 0..crate::ticks(1.) {
                if r.quest.coin.is_none() {
                    break;
                }
                r.step();
            }
            assert!(r.quest.coin.is_none(), "coin {n} at {coin:?} was taken by walking onto it (stood at {:?})", at(&r, 1));
            assert_eq!(r.quest.coin_taken, (round, 1));
            taken += 1;
            assert_eq!(coins_of(&r, 1), taken);
        }
        assert_eq!(r.tokens(1), TOKENS_AT_THE_DOOR + 25, "a token a coin");
    }

    #[test]
    fn a_coin_comes_out_every_five_to_ten_minutes_one_at_a_time() {
        let mut r = room(1);
        let start = r.tick;
        while r.quest.coin.is_none() {
            r.step();
            assert!(r.tick - start <= COIN_EVERY[1] + 30, "a coin came out within ten minutes");
        }
        let first = r.tick - start;
        assert!(first >= COIN_EVERY[0] - 1, "not before five minutes ({first} ticks)");
        assert_eq!(r.snapshot()["quest"]["coin"]["round"], 1);
        // Nobody walks over it: it stays, and no second one comes.
        let lying = r.quest.coin.as_ref().unwrap().at;
        for _ in 0..COIN_EVERY[1] + 60 {
            r.step();
        }
        assert_eq!(r.quest.coin.as_ref().map(|c| (c.at, c.round)), Some((lying, 1)), "one coin at a time");
        // Taken: the next one is drawn five to ten minutes on.
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(lying + Vector::Y * 0.8, true);
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
        r.step();
        assert!(r.quest.coin.is_none());
        r.step();
        let wait = r.quest.coin_next - r.tick;
        assert!((COIN_EVERY[0] - 1..=COIN_EVERY[1]).contains(&wait), "next in {wait} ticks");
        // Nobody in: the clock stands (the room does not step), and nothing comes out for an empty room.
        r.leave(1).unwrap();
        let tick = r.tick;
        for _ in 0..COIN_EVERY[1] {
            r.step();
        }
        assert_eq!((r.tick, r.quest.coin.is_none()), (tick, true));
    }

    #[test]
    fn walking_into_a_coin_takes_it_once_for_one_guest_only() {
        let mut r = room(3);
        let mut seq = 0;
        // An open place in the courtyard, on the ground there.
        let spot = r.coin_place().unwrap();
        let round = lay(&mut r, spot);
        let s = r.snapshot();
        assert_eq!(s["quest"]["coin"]["round"], round);
        let shown: Vec<f32> = (0..3).map(|k| s["quest"]["coin"]["at"][k].as_f64().unwrap() as f32).collect();
        assert!(Vector::new(shown[0], shown[1], shown[2]).distance(spot) < 0.002, "clients are told where it is");
        assert_eq!(s["players"].as_array().unwrap().iter().map(|p| p["tokens"].as_u64().unwrap()).collect::<Vec<_>>(), vec![3, 3, 3]);
        // Guests 1 and 2 both arrive at it, 1 a stride ahead: 1 takes it, and only once.
        for guest in [1, 2] {
            let b = r.players[&guest].body;
            let off = if guest == 1 { 1.6 } else { 2.4 };
            r.physics.bodies[b].set_translation(spot + Vector::new(off, 0.8, 0.), true);
            r.physics.bodies[b].set_linvel(Vector::ZERO, true);
        }
        let mut ticks = 0;
        while r.quest.coin.is_some() {
            stride(&mut r, 1, spot.x, spot.z, &mut seq);
            ticks += 1;
            assert!(ticks < 60, "walking into it takes it");
        }
        assert!(at(&r, 1).distance(spot) <= COIN_REACH + 0.01);
        assert_eq!((coins_of(&r, 1), coins_of(&r, 2), coins_of(&r, 3)), (1, 0, 0));
        assert_eq!(r.quest.coin_taken, (round, 1));
        // Both walk over the spot for a while: nothing more is paid to anybody.
        for _ in 0..90 {
            stride(&mut r, 2, spot.x, spot.z, &mut seq);
        }
        assert_eq!((coins_of(&r, 1), coins_of(&r, 2)), (1, 0));
        let s = r.snapshot();
        assert!(s["quest"]["coin"].is_null(), "gone for everybody");
        assert_eq!(s["quest"]["coin_taken"], json!({"round": round, "actor": 1}));
        let tokens: Vec<u64> = s["players"].as_array().unwrap().iter().map(|p| p["tokens"].as_u64().unwrap()).collect();
        assert_eq!(tokens, vec![4, 3, 3], "a token for the coin");
        let line = s["quest"]["scores"].as_array().unwrap().iter().find(|l| l["actor"] == 1).unwrap().clone();
        assert_eq!((line["coins"].as_u64(), line["points"].as_i64()), (Some(1), Some(0)), "on the board as a coin, not points");
        // Two at the same coin in the same tick: the nearer one has it. (Guest 1 is taken off the spot first: a body
        // of the stock 2 kg standing on its Idle material is not shoved off it by one walking over it.)
        let b = r.players[&1].body;
        r.physics.bodies[b].set_translation(spot + Vector::new(-4., 0.9, 0.), true);
        let round = lay(&mut r, spot);
        for (guest, off) in [(2, 0.5), (3, 0.9)] {
            let b = r.players[&guest].body;
            r.physics.bodies[b].set_translation(spot + Vector::new(off, 0.8, 0.), true);
            r.physics.bodies[b].set_linvel(Vector::ZERO, true);
        }
        r.step();
        assert_eq!((coins_of(&r, 2), coins_of(&r, 3), r.quest.coin_taken), (1, 0, (round, 2)));
    }

    #[test]
    fn the_host_the_seated_and_the_wing_do_not_pick_up_coins() {
        let mut r = room(2);
        let spot = r.coin_place().unwrap();
        lay(&mut r, spot);
        r.set_role(1, StageRole::Host).unwrap();
        let b = r.players[&1].body;
        r.physics.bodies[b].set_translation(spot + Vector::Y * 0.8, true);
        for _ in 0..crate::ticks(10. / 30.) {
            r.step();
        }
        assert!(r.quest.coin.is_some() && coins_of(&r, 1) == 0, "the host runs the evening, not the coins");
        // A guest set into the wing over the coin's place (as a warp would) does not take it either.
        r.players.get_mut(&2).unwrap().wing = Some(0);
        let b = r.players[&2].body;
        r.physics.bodies[b].set_translation(spot + Vector::Y * 0.8, true);
        r.coin_step();
        assert!(r.quest.coin.is_some() && coins_of(&r, 2) == 0);
        r.players.get_mut(&2).unwrap().wing = None;
        r.coin_step();
        assert_eq!(coins_of(&r, 2), 1);
    }

    #[test]
    fn coins_are_kept_by_name_across_a_dropped_connection_and_a_restart() {
        let mut r = room(2);
        for _ in 0..2 {
            let spot = r.coin_place().unwrap();
            lay(&mut r, spot);
            let b = r.players[&1].body;
            r.physics.bodies[b].set_translation(spot + Vector::Y * 0.8, true);
            r.coin_step();
        }
        r.token_spend(1).unwrap();
        assert_eq!((coins_of(&r, 1), r.tokens(1)), (2, 4));
        let mark = r.evening_mark();
        // Dropped and back under another actor number.
        r.leave(1).unwrap();
        r.join(11, "guest1".into()).unwrap();
        assert_eq!((coins_of(&r, 11), r.tokens(11)), (2, 4));
        assert_ne!(r.evening_mark(), 0);
        let _ = mark;
        // A restart: the checkpoint as written to disk, into a new room, people back in another order.
        let saved: SavedRoom = serde_json::from_slice(&serde_json::to_vec(&r.saved()).unwrap()).unwrap();
        let disk = serde_json::to_value(&saved).unwrap();
        assert!(disk["evening"]["people"].as_array().unwrap().iter().any(|p| p["name"] == "guest1" && p["coins"] == 2 && p["spent"] == 1));
        let mut again = Room::restore(saved, r.map.clone(), 9).unwrap();
        again.open = true;
        again.join(5, "guest2".into()).unwrap();
        again.join(6, "guest1".into()).unwrap();
        assert_eq!((coins_of(&again, 6), again.tokens(6), again.tokens(5)), (2, 4, 3));
        let s = again.snapshot();
        assert_eq!(s["quest"]["scores"].as_array().unwrap().iter().find(|l| l["name"] == "guest1").unwrap()["coins"], 2);
        // A checkpoint from before coins existed still loads, as no coins.
        let mut old = serde_json::to_value(r.saved()).unwrap();
        for p in old["evening"]["people"].as_array_mut().unwrap() {
            p.as_object_mut().unwrap().remove("coins");
        }
        let mut before = Room::restore(serde_json::from_value(old).unwrap(), r.map.clone(), 10).unwrap();
        before.open = true;
        before.join(1, "guest1".into()).unwrap();
        assert_eq!(coins_of(&before, 1), 0);
    }

    #[test]
    fn a_coin_found_nowhere_open_is_tried_again_shortly() {
        let mut r = room(1);
        r.quest.coin_ground = Some(Vec::new());
        r.quest.coin_next = r.tick + 1;
        r.step();
        r.step();
        assert!(r.quest.coin.is_none());
        assert_eq!(r.quest.coin_next, r.tick - 1 + 5 * TICK_HZ as u64);
    }
}
