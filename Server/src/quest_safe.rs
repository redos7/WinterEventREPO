// 2.25 «Сейф»: a "keep talking" room (included into quest.rs). One member stands at the safe in the vault, the rest
// in the archive behind a solid wall; the archive has the manual on its walls and the gauge, the vault has the safe.
// Nobody sees both: the vault describes, the archive reads the rules out. Every run draws three or four of the five
// modules, the safe's serial number and the manual itself (rules, tables, columns), so knowing last run's answer, or
// even last run's rules, does not open this one.
//
// Modules (panel order on the safe's door; buttons in brackets):
//   wires [0-4]    3 to 5 coloured wires; the manual's rules, read in order, say which one to cut.
//   lamps [5-8]    four coloured lamps flash a sequence; the manual's table says which colour to press for each flash.
//   symbols [9-12] four keys with signs; exactly one column of the manual holds all four: press them in its order.
//   levers [13-16] three levers and a lamp; the manual's table gives the lamp colour's pattern; then the handle [16].
//   tumbler [17-19] a wheel turned by feel (right, left) and its bolt; the gauge in the archive shows where it is,
//                  the manual turns the serial's first letter into the number to stop at.
// A mistake costs time at every level (5 / 10 / 15 s) and the clean run; a wrong wire goes off with a bang that
// knocks the one at the safe down. Easy: three modules, only their pages, the target marked on the gauge, a slip
// keeps what was done. Normal: four modules, all five pages (find the right one), a slip starts the module over.
// Hard: as normal, and the lamps and levers have a second row decided by the serial, the wheel creeps back a notch
// every four seconds, and after every module opened the next member takes the safe (the one there has to learn the
// manual, and the new one the safe).

/// The five kinds of module, in the order of their panels.
const SAFE_KINDS: [&str; 5] = ["wires", "lamps", "symbols", "levers", "tumbler"];
/// Letters a serial is drawn from (А and Е are the vowels); the tumbler's table names six of them.
const SAFE_LETTERS: [char; 12] = ['А', 'Б', 'В', 'Г', 'Д', 'Е', 'К', 'М', 'Н', 'Р', 'С', 'Т'];
const SAFE_NOTCHES: i32 = 20;
/// Hard: the wheel creeps back by one notch this often.
const SAFE_CREEP: u64 = 4 * TICK_HZ as u64;
const SAFE_BUTTONS: usize = 20;

#[derive(Clone, Debug, PartialEq)]
pub(crate) struct WireRule {
    /// 0: there is no wire of colour `c`; 1: the last wire is `c`; 2: more than one is `c`; 3: exactly one is `c`;
    /// 4: the serial's last digit is odd.
    when: u8,
    c: u8,
    /// 0..=4 that wire (by place), 10 the last one, 11 the last of colour `c`, 12 the first of colour `c`.
    cut: u8,
}
#[derive(Clone, Debug, PartialEq)]
pub(crate) enum SafeModule {
    Wires { colors: Vec<u8>, cut: Vec<bool>, answer: usize },
    Lamps { lamps: [u8; 4], seq: Vec<u8>, entered: usize },
    Symbols { keys: [u8; 4], order: Vec<usize>, entered: usize },
    Levers { up: [bool; 3], lamp: u8 },
    Tumbler { pos: i32, creep_at: u64 },
}
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct SafeRun {
    serial: [u8; 4],
    modules: Vec<(SafeModule, bool)>,
    /// The kind on each page of the manual (-1: a blank page).
    pages: Vec<i8>,
    /// Who is at the safe now.
    vault: i32,
    rotate: bool,
    forgiving: bool,
    fine: u32,
    /// Every correct thing done (a cut, a right lamp, key or lock), for the client's step cue.
    steps: u32,
    /// The latest bang (a wrong wire): tick, for the client's flash and sound.
    bang: u64,
    /// A module was opened since the turn at the safe was last looked at (hard changes hands then).
    due: bool,
    // The manual.
    wire_rules: Vec<WireRule>,
    wire_else: u8,
    lamp_rows: Vec<[u8; 4]>,
    columns: Vec<[u8; 6]>,
    lever_rows: Vec<[bool; 3]>,
    lever_flip: bool,
    dial: Vec<(u8, i32)>,
    dial_marked: bool,
}
impl SafeRun {
    fn digit(&self, k: usize) -> u8 {
        self.serial[2 + k]
    }
    fn vowel(&self) -> bool {
        self.serial[..2].iter().any(|l| *l == 0 || *l == 5)
    }
    /// The row of the lamps' (and levers') table that applies: the second on hard when the serial says so.
    fn lamp_row(&self) -> &[u8; 4] {
        &self.lamp_rows[if self.lamp_rows.len() > 1 && self.vowel() { 1 } else { 0 }]
    }
    fn lever_want(&self, lamp: u8) -> [bool; 3] {
        let row = self.lever_rows[lamp as usize % self.lever_rows.len()];
        if self.lever_flip && self.digit(1) % 2 == 0 { row.map(|b| !b) } else { row }
    }
    fn dial_target(&self) -> i32 {
        self.dial.iter().find(|(l, _)| *l == self.serial[0]).map_or(0, |(_, t)| *t)
    }
    pub(crate) fn opened(&self) -> usize {
        self.modules.iter().filter(|(_, done)| *done).count()
    }
    pub(crate) fn solved(&self) -> bool {
        self.modules.iter().all(|(_, done)| *done)
    }
    fn serial_text(&self) -> String {
        format!("{}{}-{}{}", SAFE_LETTERS[self.serial[0] as usize], SAFE_LETTERS[self.serial[1] as usize], self.serial[2], self.serial[3])
    }
}
/// Which wire the rules say to cut: the first rule that holds, else the fallback.
pub(crate) fn safe_wire_answer(colors: &[u8], rules: &[WireRule], fallback: u8, odd: bool) -> usize {
    let n = colors.len();
    let count = |c: u8| colors.iter().filter(|x| **x == c).count();
    for rule in rules {
        let holds = match rule.when {
            0 => count(rule.c) == 0,
            1 => colors.last() == Some(&rule.c),
            2 => count(rule.c) > 1,
            3 => count(rule.c) == 1,
            _ => odd,
        };
        if holds {
            return match rule.cut {
                10 => n - 1,
                11 => colors.iter().rposition(|x| *x == rule.c).unwrap_or(n - 1),
                12 => colors.iter().position(|x| *x == rule.c).unwrap_or(0),
                k => (k as usize).min(n - 1),
            };
        }
    }
    (fallback as usize).min(n - 1)
}
impl Quest {
    /// Draws a run of the safe: modules, serial and the manual.
    pub(crate) fn safe_draw(&mut self, level: Difficulty, vault: i32, tick: u64) -> SafeRun {
        let (count, hard) = match level {
            Difficulty::Easy => (3, false),
            Difficulty::Normal => (4, false),
            Difficulty::Hard => (4, true),
        };
        let mut kinds: Vec<u8> = self.shuffle(5).into_iter().take(count).collect();
        kinds.sort();
        // The serial: two letters (the first is always in the dial's table), two digits.
        let mut letters = self.shuffle(SAFE_LETTERS.len());
        letters.truncate(6);
        let serial = [letters[self.random(6)], self.random(SAFE_LETTERS.len()) as u8, self.random(10) as u8, self.random(10) as u8];
        let odd = serial[3] % 2 == 1;
        // Wires: three, four or five; two, three or four rules, each a different test, and a fallback.
        let n = match level { Difficulty::Easy => 3, Difficulty::Normal => 4, Difficulty::Hard => 5 };
        let rule_count = match level { Difficulty::Easy => 2, Difficulty::Normal => 3, Difficulty::Hard => 4 };
        let tests = self.shuffle(5);
        let mut wire_rules = Vec::new();
        for when in tests.into_iter().take(rule_count) {
            let c = self.random(5) as u8;
            let cut = match when {
                1 => 10,
                2 => 11,
                3 => 12,
                _ => self.random(n) as u8,
            };
            wire_rules.push(WireRule { when, c, cut });
        }
        let wire_else = self.random(n) as u8;
        let colors: Vec<u8> = (0..n).map(|_| self.random(5) as u8).collect();
        let answer = safe_wire_answer(&colors, &wire_rules, wire_else, odd);
        // Lamps: which colour sits where, the flashes, and a table with no colour answering itself (hard: two rows).
        let lamps: [u8; 4] = {
            let s = self.shuffle(4);
            [s[0], s[1], s[2], s[3]]
        };
        let derange = |q: &mut Quest| loop {
            let s = q.shuffle(4);
            if (0..4).all(|i| s[i] != i as u8) {
                break [s[0], s[1], s[2], s[3]];
            }
        };
        let mut lamp_rows = vec![derange(self)];
        if hard {
            loop {
                let row = derange(self);
                if row != lamp_rows[0] {
                    lamp_rows.push(row);
                    break;
                }
            }
        }
        let flashes = match level { Difficulty::Easy => 3, Difficulty::Normal => 4, Difficulty::Hard => 5 };
        let mut seq: Vec<u8> = Vec::new();
        while seq.len() < flashes {
            let c = self.random(4) as u8;
            if seq.last() != Some(&c) {
                seq.push(c);
            }
        }
        // Symbols: columns of six of the eight signs; exactly one holds all four keys.
        let ncols = match level { Difficulty::Easy => 2, Difficulty::Normal => 3, Difficulty::Hard => 4 };
        let (columns, keys, order) = loop {
            let columns: Vec<[u8; 6]> = (0..ncols).map(|_| {
                let s = self.shuffle(8);
                [s[0], s[1], s[2], s[3], s[4], s[5]]
            }).collect();
            let t = self.random(ncols);
            let picks: Vec<u8> = self.shuffle(6).into_iter().take(4).map(|i| columns[t][i as usize]).collect();
            let holds = |col: &[u8; 6]| picks.iter().all(|p| col.contains(p));
            if columns.iter().filter(|c| holds(c)).count() == 1 {
                let keys = [picks[0], picks[1], picks[2], picks[3]];
                let mut order: Vec<usize> = (0..4).collect();
                order.sort_by_key(|k| columns[t].iter().position(|s| *s == keys[*k]).unwrap());
                break (columns, keys, order);
            }
        };
        // Levers: a pattern for each lamp colour, all four different; the lamp lit, and the levers not already right.
        let lever_rows: Vec<[bool; 3]> = self.shuffle(8).into_iter().take(4).map(|b| [b & 1 != 0, b & 2 != 0, b & 4 != 0]).collect();
        let lamp = self.random(4) as u8;
        let mut run = SafeRun {
            serial,
            modules: Vec::new(),
            pages: Vec::new(),
            vault,
            rotate: hard,
            forgiving: level == Difficulty::Easy,
            fine: match level { Difficulty::Easy => 5, Difficulty::Normal => 10, Difficulty::Hard => 15 },
            steps: 0,
            bang: 0,
            due: false,
            wire_rules,
            wire_else,
            lamp_rows,
            columns,
            lever_rows,
            lever_flip: hard,
            dial: Vec::new(),
            dial_marked: level == Difficulty::Easy,
        };
        let want = run.lever_want(lamp);
        let up = loop {
            let b = self.random(8);
            let up = [b & 1 != 0, b & 2 != 0, b & 4 != 0];
            if up != want {
                break up;
            }
        };
        // The dial's table: six letters (the serial's first among them), each a number of the twenty notches.
        let targets = self.shuffle(SAFE_NOTCHES as usize);
        run.dial = letters.iter().zip(targets).map(|(l, t)| (*l, t as i32)).collect();
        let target = run.dial_target();
        let pos = (target + 5 + self.random(11) as i32) % SAFE_NOTCHES;
        for kind in kinds {
            let module = match kind {
                0 => SafeModule::Wires { cut: vec![false; colors.len()], colors: colors.clone(), answer },
                1 => SafeModule::Lamps { lamps, seq: seq.clone(), entered: 0 },
                2 => SafeModule::Symbols { keys, order: order.clone(), entered: 0 },
                3 => SafeModule::Levers { up, lamp },
                _ => SafeModule::Tumbler { pos, creep_at: tick + SAFE_CREEP },
            };
            run.modules.push((module, false));
        }
        // The manual: easy has the pages of the modules in play only; otherwise all five, in a drawn order.
        let order = self.shuffle(5);
        run.pages = order.into_iter().map(|k| if level == Difficulty::Easy && !run.modules.iter().any(|(m, _)| safe_kind(m) == k) { -1 } else { k as i8 }).collect();
        run
    }
}
fn safe_kind(m: &SafeModule) -> u8 {
    match m {
        SafeModule::Wires { .. } => 0,
        SafeModule::Lamps { .. } => 1,
        SafeModule::Symbols { .. } => 2,
        SafeModule::Levers { .. } => 3,
        SafeModule::Tumbler { .. } => 4,
    }
}
/// What a press on the safe did.
#[derive(Default)]
pub(crate) struct SafePress {
    pub missed: u32,
    pub bang: bool,
}
impl SafeRun {
    /// A press of `button` (by whoever is at the safe). Errors leave everything as it was.
    pub(crate) fn press(&mut self, button: usize, tick: u64, redraw: &mut impl FnMut(usize) -> usize) -> Result<SafePress> {
        let kind = match button {
            0..=4 => 0,
            5..=8 => 1,
            9..=12 => 2,
            13..=16 => 3,
            17..=19 => 4,
            _ => return Err("invalid_button".into()),
        };
        let forgiving = self.forgiving;
        let row = *self.lamp_row();
        let target = self.dial_target();
        let want_for = |s: &SafeRun, lamp: u8| s.lever_want(lamp);
        let snapshot = self.clone();
        let before = self.opened();
        let Some((module, done)) = self.modules.iter_mut().find(|(m, _)| safe_kind(m) == kind) else { return Err("module_closed".into()) };
        if *done {
            return Ok(SafePress::default());
        }
        let mut out = SafePress::default();
        let mut step = false;
        match module {
            SafeModule::Wires { colors, cut, answer } => {
                let i = button;
                if i >= colors.len() || cut[i] {
                    return Ok(out);
                }
                cut[i] = true;
                if i == *answer {
                    *done = true;
                    step = true;
                } else {
                    out.missed = 1;
                    out.bang = true;
                }
            }
            SafeModule::Lamps { lamps, seq, entered } => {
                let pressed = lamps[button - 5];
                if row[seq[*entered] as usize] == pressed {
                    *entered += 1;
                    step = true;
                    if *entered == seq.len() {
                        *done = true;
                    }
                } else {
                    out.missed = 1;
                    if !forgiving {
                        *entered = 0;
                    }
                }
            }
            SafeModule::Symbols { order, entered, .. } => {
                let key = button - 9;
                if order[..*entered].contains(&key) {
                    return Ok(out);
                }
                if order[*entered] == key {
                    *entered += 1;
                    step = true;
                    if *entered == order.len() {
                        *done = true;
                    }
                } else {
                    out.missed = 1;
                    if !forgiving {
                        *entered = 0;
                    }
                }
            }
            SafeModule::Levers { up, lamp } => {
                if button < 16 {
                    up[button - 13] = !up[button - 13];
                } else if *up == want_for(&snapshot, *lamp) {
                    *done = true;
                    step = true;
                } else {
                    out.missed = 1;
                    // Hard: the lamp changes colour after a wrong pull (the pattern has to be looked up again).
                    if snapshot.rotate {
                        *lamp = ((*lamp as usize + 1 + redraw(3)) % 4) as u8;
                    }
                }
            }
            SafeModule::Tumbler { pos, creep_at } => match button {
                17 => *pos = (*pos + 1) % SAFE_NOTCHES,
                18 => *pos = (*pos + SAFE_NOTCHES - 1) % SAFE_NOTCHES,
                _ => {
                    if *pos == target {
                        *done = true;
                        step = true;
                    } else {
                        out.missed = 1;
                        if !forgiving {
                            *pos = (target + 5 + redraw(11) as i32) % SAFE_NOTCHES;
                        }
                        *creep_at = tick + SAFE_CREEP;
                    }
                }
            },
        }
        if step {
            self.steps += 1;
        }
        if self.opened() > before {
            self.due = true;
        }
        if out.bang {
            self.bang = tick;
        }
        Ok(out)
    }
    /// Hard: the wheel creeps back a notch every few seconds until its bolt is home. Says whether it moved.
    pub(crate) fn creep(&mut self, tick: u64) -> bool {
        if !self.rotate {
            return false;
        }
        let mut moved = false;
        for (m, done) in &mut self.modules {
            if let (SafeModule::Tumbler { pos, creep_at }, false) = (m, *done) {
                if tick >= *creep_at {
                    *pos = (*pos + SAFE_NOTCHES - 1) % SAFE_NOTCHES;
                    *creep_at = tick + SAFE_CREEP;
                    moved = true;
                }
            }
        }
        moved
    }
    /// For clients: everything is public (the projector shows it anyway); the client shows the safe's side only in the
    /// vault and the manual and the gauge only in the archive.
    pub(crate) fn public(&self) -> Value {
        let modules: Vec<Value> = self
            .modules
            .iter()
            .map(|(m, done)| match m {
                SafeModule::Wires { colors, cut, .. } => json!({"kind":"wires","done":done,"colors":colors,"cut":cut.iter().map(|c| *c as u8).collect::<Vec<_>>()}),
                SafeModule::Lamps { lamps, seq, entered } => json!({"kind":"lamps","done":done,"lamps":lamps,"seq":seq,"entered":entered}),
                SafeModule::Symbols { keys, order, entered } => json!({"kind":"symbols","done":done,"keys":keys,"pressed":order[..*entered]}),
                SafeModule::Levers { up, lamp } => json!({"kind":"levers","done":done,"up":up.map(|u| u as u8),"lamp":lamp}),
                SafeModule::Tumbler { pos, .. } => json!({"kind":"tumbler","done":done,"pos":pos}),
            })
            .collect();
        json!({
            "serial": self.serial_text(),
            "vault": self.vault,
            "modules": modules,
            "opened": self.opened(),
            "total": self.modules.len(),
            "steps": self.steps,
            "bang": self.bang,
            "fine": self.fine,
            "rotate": self.rotate,
            "manual": {
                "pages": self.pages.iter().map(|k| if *k < 0 { Value::Null } else { Value::from(SAFE_KINDS[*k as usize]) }).collect::<Vec<_>>(),
                "wires": {"rules": self.wire_rules.iter().map(|r| json!([r.when, r.c, r.cut])).collect::<Vec<_>>(), "else": self.wire_else},
                "lamps": self.lamp_rows,
                "symbols": self.columns,
                "levers": {"rows": self.lever_rows.iter().map(|r| r.map(|u| u as u8)).collect::<Vec<_>>(), "flip": self.lever_flip},
                "tumbler": {"rows": self.dial.iter().map(|(l, t)| json!([SAFE_LETTERS[*l as usize].to_string(), t])).collect::<Vec<_>>(), "marked": if self.dial_marked { Value::from(self.dial_target()) } else { Value::Null }},
            },
        })
    }
}
fn safe_valid(buttons: &[[f32; 3]], vault: &Zone, pages: &[[f32; 4]], gauge: &[f32; 4], inside: &impl Fn(&[f32; 3]) -> bool) -> bool {
    buttons.len() == SAFE_BUTTONS
        && buttons.iter().all(inside)
        && vault.valid()
        && inside(&vault.min)
        && inside(&vault.max)
        && (1..=8).contains(&pages.len())
        && pages.iter().chain(std::iter::once(gauge)).all(|p| p.iter().all(|x| x.is_finite()) && inside(&[p[0], p[1], p[2]]))
}
impl Room {
    /// The safe's keeper of the turn: whoever is in the vault, or (nobody there: they left, dropped out, or the team
    /// changed hands on hard) the next member in the room is put there, and on hard the one who just opened a module
    /// changes places with the next. `opened`: a module was opened this tick.
    fn safe_keep(&mut self, index: usize) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Safe { vault, .. } = &def.puzzle else { return };
        let Some(run) = self.quest.runs[index].as_mut() else { return };
        let PuzzleState::Safe(safe) = &mut run.state else { return };
        let (keeper, opened, rotate) = (safe.vault, safe.due, safe.rotate);
        safe.due = false;
        let slots = run.slots.clone();
        let team = run.team;
        let members = self.quest.members(team);
        let here: Vec<i32> = slots.iter().copied().filter(|a| members.contains(a) && self.players.get(a).is_some_and(|p| p.wing == Some(index))).collect();
        if here.is_empty() {
            return;
        }
        let inside = |r: &Room, a: i32| r.players.get(&a).is_some_and(|p| vault.contains(&map, r.physics.bodies[p.body].translation()));
        let present = here.contains(&keeper) && inside(self, keeper);
        let next = |after: i32| {
            let at = here.iter().position(|a| *a == after);
            here[at.map_or(0, |i| (i + 1) % here.len())]
        };
        let (from, to) = if !present {
            (None, here.iter().copied().find(|a| inside(self, *a)).unwrap_or_else(|| next(keeper)))
        } else if opened && rotate && here.len() > 1 {
            (Some(keeper), next(keeper))
        } else {
            return;
        };
        // The newcomer goes to the safe; the one leaving takes the newcomer's place in the archive.
        let slot_of = |a: i32| slots.iter().position(|x| *x == a).unwrap_or(1).min(def.spawns.len() - 1);
        let swap = if slot_of(to) == 0 { 1 } else { slot_of(to) };
        if !inside(self, to) {
            self.warp(to, map.point(def.spawns[0]), Some(index));
        }
        if let Some(from) = from {
            self.warp(from, map.point(def.spawns[swap]), Some(index));
        }
        if let Some(PuzzleState::Safe(safe)) = self.quest.runs[index].as_mut().map(|r| &mut r.state) {
            safe.vault = to;
        }
        self.revision += 1;
    }
}
