// 2.25 «Кёрлинг» (included into quest.rs): stones slid down a sheet of the wing's ice (map ice, so people slide on it as on
// the pond) to the house at the far end. A stone is taken from the rack, pushed off from the dry boards and let go before
// the near hog line; it slows on the ice by itself (the stones' own friction is the ice's; their slowing is this
// module's), less while somebody of its team runs just ahead of it (sweeping); it has to pass the far hog line and stay
// short of the back line to stay in play. Stones knock each other about as props do.
//
// The stones go in a drawn order, one at a time; the one whose turn it is shows. One thrown out of turn, or still held
// past the near hog line, is burned: back to the rack, and a mistake.
//
// Alone, a team plays for a target score: each stone in the house scores by its ring (button 3, middle 2, outer 1). Two
// teams play each other when the host starts a second team into the room during the first's warm-up: red against
// blue, stones alternating, and an end goes to whoever lies nearest the button, a point for each of their stones nearer
// than the other side's best. The side that did not score throws last in the next end (the hammer).
//
// Alone, four stones an end. Easy: one end for 3 points. Normal: one end for 5 with a guard stone parked in front of
// the house. Hard: two ends for 8, two guards, and only the button and middle ring count. Versus: three stones a side,
// one end (easy) or two.

/// Enable stone telemetry explicitly for trajectory measurements.
fn curling_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var_os("RED_CURLING_TRACE").is_some())
}

const CURLING_LOBBY: u64 = 15 * TICK_HZ as u64;
/// What a stone sliding on the ice loses of its pace every second, alone and swept.
const CURLING_SLOW: f32 = 0.12;
const CURLING_SWEPT: f32 = 0.07;
/// A stone slower than this has come to rest.
const CURLING_REST: f32 = 0.06;
const CURLING_SHOW_END: u64 = 4 * TICK_HZ as u64;
const STONE_R: f32 = 0.2;
/// A side with nobody left in the room (sent home, or out of the game) passes its stone up after this long.
const CURLING_ABSENT: u32 = 8 * TICK_HZ;

#[derive(Clone, Copy, Debug, PartialEq)]
pub(crate) enum StoneAt {
    Rack,
    Moving,
    InPlay,
    Out,
}
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct CurlingRun {
    pub rival: u8,
    lobby_until: u64,
    ends: u8,
    end: u8,
    target: u32,
    /// Only the button and the middle ring count (hard, alone).
    tight: bool,
    /// Stones of the room in the order they go this end (indices into the room's stones), and which is up.
    order: Vec<usize>,
    next: usize,
    stones: Vec<StoneAt>,
    /// Guards parked in front of the house (indices into the room's stones), alone at normal and hard.
    guards: Vec<usize>,
    /// Points: red and blue (alone: the team's, in the first).
    score: [u32; 2],
    /// What each end gave: (red, blue).
    ends_scored: Vec<[u32; 2]>,
    hammer: u8,
    /// The end just counted is being shown until then (0: playing).
    showing: u64,
    swept: bool,
    steps: u32,
    burned: u32,
    over: bool,
    /// When the stone up was let go (for the client's cue of a delivery).
    delivered: u32,
    /// How long the side up has had nobody in the room, and the sides that left the match (they lose it).
    absent: u32,
    gone: [bool; 2],
}
impl CurlingRun {
    pub(crate) fn solved(&self) -> bool {
        self.over && (self.rival != 0 || self.score[0] >= self.target)
    }
    /// The team (0 red, 1 blue) a stone of the room belongs to; guards are nobody's.
    fn side(kinds: &[String], stone: usize) -> Option<usize> {
        match kinds.get(stone).map(String::as_str) {
            Some("curling_red") => Some(0),
            Some("curling_blue") => Some(1),
            _ => None,
        }
    }
    pub(crate) fn public(&self, kinds: &[String]) -> Value {
        json!({
            "rival": self.rival,
            "lobby": self.lobby_until,
            "ends": self.ends,
            "end": self.end,
            "target": self.target,
            "tight": self.tight,
            "order": self.order,
            "next": self.next,
            "up": self.order.get(self.next),
            "up_side": self.order.get(self.next).and_then(|s| CurlingRun::side(kinds, *s)),
            "stones": self.stones.iter().map(|s| match s { StoneAt::Rack => 0, StoneAt::Moving => 1, StoneAt::InPlay => 2, StoneAt::Out => 3 }).collect::<Vec<_>>(),
            "guards": self.guards,
            "score": self.score,
            "ends_scored": self.ends_scored,
            "hammer": self.hammer,
            "showing": self.showing > 0,
            "swept": self.swept,
            "steps": self.steps,
            "burned": self.burned,
            "delivered": self.delivered,
            "over": self.over,
            "gone": self.gone,
        })
    }
}
impl Quest {
    pub(crate) fn curling_draw(&mut self, level: Difficulty, stones: usize, tick: u64) -> CurlingRun {
        let (ends, target, guards, tight) = match level {
            Difficulty::Easy => (1, 3, 0, false),
            Difficulty::Normal => (1, 5, 1, false),
            Difficulty::Hard => (2, 8, 2, true),
        };
        CurlingRun {
            rival: 0,
            lobby_until: tick + CURLING_LOBBY,
            ends,
            end: 0,
            target,
            tight,
            order: Vec::new(),
            next: 0,
            stones: vec![StoneAt::Rack; stones],
            guards: (0..guards).collect(),
            score: [0, 0],
            ends_scored: Vec::new(),
            hammer: 1,
            showing: 0,
            swept: false,
            steps: 0,
            burned: 0,
            over: false,
            delivered: 0,
            absent: 0,
            gone: [false; 2],
        }
    }
}
impl Room {
    /// The host starts a second team into a curling room that is still warming up: it becomes the other side.
    /// Says whether it did (otherwise the start goes on as any other).
    fn curling_join(&mut self, index: usize, team: u8, members: &[i32]) -> Result<bool> {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let Some(run) = self.quest.runs[index].as_mut() else { return Ok(false) };
        let PuzzleState::Curling(c) = &mut run.state else { return Ok(false) };
        if run.team == team || c.rival != 0 || self.tick >= c.lobby_until || c.delivered > 0 {
            return Err("room_busy".into());
        }
        let first = run.slots.len();
        if first + members.len() > def.spawns.len() || members.len() > def.spawns.len() / 2 {
            return Err("team_too_large".into());
        }
        c.rival = team;
        // Two ends of three a side (one on easy), and the clock for it.
        if c.ends < 2 && run.level != Difficulty::Easy {
            c.ends = 2;
        }
        c.guards.clear();
        // Set up again for two sides (by the step that follows).
        c.order.clear();
        run.limit = run.limit.max(40 + c.ends as u32 * 110 + (self.tick.saturating_sub(run.started) / TICK_HZ as u64) as u32);
        run.slots.extend_from_slice(members);
        let half = def.spawns.len() / 2;
        for (k, who) in members.iter().enumerate() {
            self.warp(*who, map.point(def.spawns[half + k]), Some(index));
        }
        self.revision += 1;
        Ok(true)
    }
    /// Stones back to their racks for a new end, guards where they stand (alone) or parked, and the order of play.
    fn curling_end_setup(&mut self, index: usize, c: &mut CurlingRun) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Curling { x, tee, .. } = &def.puzzle else { return };
        let kinds: Vec<String> = def.props.iter().map(|i| map.props[*i].kind.clone()).collect();
        for (k, prop) in def.props.iter().enumerate() {
            for p in self.players.values_mut() {
                if p.grab.as_ref().is_some_and(|g| g.prop == *prop) {
                    p.grab = None;
                }
            }
            let mut pose = self.props[*prop].home;
            if kinds[k] == "curling_guard" {
                if let Some(g) = c.guards.iter().position(|g| *g == kinds.iter().take(k).filter(|n| *n == "curling_guard").count()) {
                    // In front of the house, a little off the middle (one each side on hard).
                    let off = if g == 0 { -0.25 } else { 0.45 };
                    pose.translation = map.point([x + off, 0.11, tee - 3.2 - g as f32 * 1.1]);
                }
            }
            let body = &mut self.physics.bodies[self.props[*prop].body];
            body.set_position(pose, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
        }
        c.stones = vec![StoneAt::Rack; kinds.len()];
        for (k, kind) in kinds.iter().enumerate() {
            if kind == "curling_guard" {
                c.stones[k] = StoneAt::Out;
            }
        }
        let reds: Vec<usize> = (0..kinds.len()).filter(|k| kinds[*k] == "curling_red").collect();
        let blues: Vec<usize> = (0..kinds.len()).filter(|k| kinds[*k] == "curling_blue").collect();
        c.order.clear();
        if c.rival == 0 {
            // Alone: four stones an end, red and blue in turn.
            for i in 0..2.min(reds.len().max(blues.len())) {
                c.order.extend(reds.get(i));
                c.order.extend(blues.get(i));
            }
        } else {
            // The side without the hammer goes first, so the hammer side throws last.
            let (first, second) = if c.hammer == 1 { (&reds, &blues) } else { (&blues, &reds) };
            for i in 0..first.len().max(second.len()) {
                c.order.extend(first.get(i));
                c.order.extend(second.get(i));
            }
        }
        c.next = 0;
    }
    /// One tick of the sheet. Returns the new state, whether clients should hear of it, whether the match is over, and
    /// whether a stone was burned.
    fn curling_step(&mut self, index: usize, run: &CurlingRun, team: u8) -> (CurlingRun, bool, bool, bool) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Curling { sheet, x, hog_near, hog_far, tee, back, rings } = &def.puzzle else { return (run.clone(), false, false, false) };
        let kinds: Vec<String> = def.props.iter().map(|i| map.props[*i].kind.clone()).collect();
        let mut c = run.clone();
        let mut told = false;
        let mut burned = false;
        let dt = 1. / TICK_HZ as f32;
        // Alone the team plays at once; a second team can still be started in until the first stone is let go.
        if c.order.is_empty() {
            self.curling_end_setup(index, &mut c);
            return (c, true, false, false);
        }
        if c.over {
            return (c, false, true, false);
        }
        let local = |p: Vector| p - Vector::from_array(map.origin);
        let held = |r: &Room, k: usize| r.prop_holders(def.props[k]).next().is_some();
        // Who runs ahead of a stone (sweeping): somebody of the stone's side moving the way it goes, just in front of it.
        let members_of = |r: &Room, side: Option<usize>| -> Vec<i32> {
            let t = match (side, c.rival) {
                (_, 0) => team,
                (Some(0), _) => team,
                (Some(_), rival) => rival,
                (None, _) => team,
            };
            r.quest.members(t)
        };
        let mut any_moving = false;
        let mut swept_now = false;
        for k in 0..kinds.len() {
            let prop = def.props[k];
            let body = {
                let b = &self.physics.bodies[self.props[prop].body];
                (b.translation(), b.linvel())
            };
            let (p, v) = (local(body.0), body.1);
            let on_sheet = sheet.contains(&map, body.0);
            let flat = Vector::new(v.x, 0., v.z);
            let speed = flat.length();
            // (The stand's trace: the stone up while it is carried onto the ice and let go, a line every fifth of a second.)
            if self.tick % 10 == 0 && curling_trace() && c.stones[k] == StoneAt::Rack && c.order.get(c.next) == Some(&k) && on_sheet {
                eprintln!("CURLTRACE tick {} up stone {k} held {} z {:.2} speed {:.2} vz {:.2}", self.tick, held(self, k), p.z, speed, v.z);
            }
            // Delivered: the stone up let go on the ice going toward the house.
            if c.stones[k] == StoneAt::Rack && on_sheet && !held(self, k) && speed > 0.3 && v.z > 0. {
                if c.order.get(c.next) == Some(&k) && p.z < *hog_near + 0.5 {
                    // One line a stone (the stand compares where it stops with the slowing here): let go at, how fast,
                    // and where it would stop unswept.
                    if curling_trace() {
                        eprintln!("CURLTRACE tick {} deliver stone {k} z {:.2} x {:.2} speed {:.2} unswept_stop_z {:.2} tee {:.2}", self.tick, p.z, p.x, speed, p.z + speed * speed / (2. * CURLING_SLOW), tee);
                    }
                    c.stones[k] = StoneAt::Moving;
                    c.delivered += 1;
                    told = true;
                } else if c.order.get(c.next) != Some(&k) {
                    c.stones[k] = StoneAt::Out;
                    burned = true;
                    told = true;
                }
            }
            // Still in hand past the near hog line: burned.
            if (c.stones[k] == StoneAt::Rack || c.stones[k] == StoneAt::Moving) && held(self, k) && p.z > *hog_near && on_sheet {
                c.stones[k] = StoneAt::Out;
                burned = true;
                told = true;
            }
            // Sliding: it slows, less when swept.
            if on_sheet && !held(self, k) && speed > 0. && matches!(c.stones[k], StoneAt::Moving | StoneAt::InPlay) || (kinds[k] == "curling_guard" && on_sheet && speed > 0.) {
                let side = CurlingRun::side(&kinds, k);
                let dir = flat.try_normalize().unwrap_or(Vector::Z);
                let sweepers = members_of(self, side);
                let swept = speed > 0.3 && sweepers.iter().any(|a| {
                    let Some(q) = self.players.get(a) else { return false };
                    let b = &self.physics.bodies[q.body];
                    let rel = b.translation() - body.0;
                    let along = rel.dot(dir);
                    let across = (rel - dir * along).length();
                    // In front of it in its lane, going its way (or crouched down there, sliding along).
                    (0.2..3.0).contains(&along) && across < 1.0 && (b.linvel().dot(dir) > 0.3 || q.crouched)
                });
                swept_now |= swept && c.order.get(c.next) == Some(&k);
                let slow = if swept { CURLING_SWEPT } else { CURLING_SLOW };
                let new = (speed - slow * dt).max(0.);
                let rb = &mut self.physics.bodies[self.props[prop].body];
                if new < CURLING_REST {
                    rb.set_linvel(Vector::new(0., v.y.min(0.), 0.), true);
                    rb.set_angvel(Vector::ZERO, true);
                } else {
                    rb.set_linvel(Vector::new(v.x / speed * new, v.y, v.z / speed * new), true);
                }
                if new >= CURLING_REST {
                    any_moving = true;
                }
            }
            // Out of play: past the back line, off the sheet once delivered, or come to rest short of the far hog line.
            if matches!(c.stones[k], StoneAt::Moving | StoneAt::InPlay) {
                let past_back = p.z - STONE_R > *back;
                let off = !on_sheet && !held(self, k);
                let short = speed < CURLING_REST && p.z < *hog_far;
                if past_back || off || short {
                    if c.stones[k] == StoneAt::Moving && curling_trace() {
                        eprintln!("CURLTRACE tick {} out stone {k} z {:.2} x {:.2} past_back {past_back} off {off} short {short}", self.tick, p.z, p.x);
                    }
                    c.stones[k] = StoneAt::Out;
                    told = true;
                    if c.order.get(c.next) == Some(&k) || speed < CURLING_REST {
                        let home = self.props[prop].home;
                        let rb = &mut self.physics.bodies[self.props[prop].body];
                        rb.set_position(home, true);
                        rb.set_linvel(Vector::ZERO, true);
                    }
                } else if speed < CURLING_REST && c.stones[k] == StoneAt::Moving {
                    if curling_trace() {
                        eprintln!("CURLTRACE tick {} rest stone {k} z {:.2} x {:.2} from_button {:.2}", self.tick, p.z, p.x, Vector::new(p.x - x, 0., p.z - tee).length());
                    }
                    c.stones[k] = StoneAt::InPlay;
                    told = true;
                }
            }
        }
        // The side up has left the room (all of it): after a while its stone is passed, and it has left the match.
        if let Some(up) = c.order.get(c.next).copied() {
            let side = CurlingRun::side(&kinds, up);
            let here = members_of(self, side).iter().any(|a| self.players.get(a).is_some_and(|p| p.wing == Some(index)));
            if c.stones[up] == StoneAt::Rack && c.showing == 0 && !here {
                c.absent += 1;
                if c.absent >= CURLING_ABSENT {
                    c.stones[up] = StoneAt::Out;
                    c.absent = 0;
                    // (Two sides: the one that stayed wins the match there and then.)
                    if let (Some(s), true) = (side, c.rival != 0) {
                        c.gone[s] = true;
                        c.over = true;
                    }
                    told = true;
                }
            } else {
                c.absent = 0;
            }
        }
        if swept_now != c.swept {
            c.swept = swept_now;
            told = true;
        }
        // The stone up has been played (in play, or out): the next one.
        if let Some(up) = c.order.get(c.next).copied() {
            if matches!(c.stones[up], StoneAt::InPlay | StoneAt::Out) && !any_moving {
                c.next += 1;
                c.steps += 1;
                told = true;
            }
        }
        // The end is played out: count it, show it, then the next end or the end of the match.
        if c.next >= c.order.len() && !any_moving && c.showing == 0 {
            let in_house = |k: usize| -> Option<f32> {
                let p = local(self.physics.bodies[self.props[def.props[k]].body].translation());
                let d = Vector::new(p.x - x, 0., p.z - tee).length();
                (c.stones[k] == StoneAt::InPlay && d - STONE_R <= rings[rings.len() - 1]).then_some(d)
            };
            let mut points = [0u32; 2];
            if c.rival == 0 {
                for k in 0..kinds.len() {
                    if CurlingRun::side(&kinds, k).is_none() {
                        continue;
                    }
                    if let Some(d) = in_house(k) {
                        let ring = rings.iter().position(|r| d - STONE_R <= *r).unwrap_or(rings.len());
                        let pts = (rings.len() - ring) as u32;
                        points[0] += if c.tight && ring >= rings.len() - 1 { 0 } else { pts };
                    }
                }
            } else {
                let best = |side: usize| (0..kinds.len()).filter(|k| CurlingRun::side(&kinds, *k) == Some(side)).filter_map(in_house).fold(f32::MAX, f32::min);
                let (red, blue) = (best(0), best(1));
                let (winner, theirs) = if red < blue { (0, blue) } else { (1, red) };
                if red.min(blue) < f32::MAX {
                    points[winner] = (0..kinds.len()).filter(|k| CurlingRun::side(&kinds, *k) == Some(winner)).filter_map(in_house).filter(|d| *d < theirs).count() as u32;
                    c.hammer = 1 - winner as u8;
                }
            }
            c.score[0] += points[0];
            c.score[1] += points[1];
            c.ends_scored.push(points);
            c.showing = self.tick + CURLING_SHOW_END;
            told = true;
        }
        if c.showing > 0 && self.tick >= c.showing {
            c.showing = 0;
            c.end += 1;
            if c.end >= c.ends || (c.rival == 0 && c.score[0] >= c.target) {
                c.over = true;
            } else {
                self.curling_end_setup(index, &mut c);
            }
            told = true;
        }
        let over = c.over;
        (c, told, over, burned)
    }
    /// Book the other side first. The winner goes through quest_finish for the room record,
    /// shared finale and clock. A scoring draw pays both sides and advances the clock once.
    fn curling_book_rival(&mut self, index: usize, team: u8, outcome: Outcome) -> (u8, Outcome) {
        let Some(run) = self.quest.runs[index].as_ref() else { return (team, outcome) };
        let PuzzleState::Curling(c) = &run.state else { return (team, outcome) };
        if c.rival == 0 || outcome == Outcome::Skipped {
            return (team, outcome);
        }
        // A side that left the match loses it, whatever the score.
        // A level match is won by both only once played out with points on the board: level at 0:0, or level when
        // the clock ran out, nobody has won.
        let level_won = c.over && c.score[0] > 0;
        let side = |me: usize| if !c.gone[me] && (c.gone[1 - me] || c.score[me] > c.score[1 - me] || (c.score[me] == c.score[1 - me] && level_won)) { Outcome::Solved } else { Outcome::Timeout };
        let (red, blue) = (side(0), side(1));
        let (main, other) = if blue == Outcome::Solved && red != Outcome::Solved {
            ((c.rival, blue), (team, red))
        } else {
            ((team, red), (c.rival, blue))
        };
        let (other_team, other_outcome) = other;
        let (level, mistakes, limit, penalty, added) = (run.level, run.mistakes, run.limit, run.penalty, run.added);
        let seconds = (self.tick.saturating_sub(run.started) / TICK_HZ as u64) as u32;
        let points = if other_outcome == Outcome::Solved { room_points(level, limit, seconds + penalty, mistakes).0 } else { 0 };
        self.quest.results.push(QuestResult { team: other_team, room: index, outcome: other_outcome, seconds, mistakes, level, points, added });
        if other_outcome == Outcome::Solved {
            let title = self.map.quest.as_ref().map_or_else(String::new, |q| q.rooms[index].title.clone());
            let by = self.team_name(other_team);
            for who in self.quest.members(other_team) {
                self.quest_award(who, points, false, PointSource::new("quest", title.clone(), by.clone()));
            }
        }
        main
    }
}
