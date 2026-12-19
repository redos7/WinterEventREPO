//! Movement by the tick (2.24). A client that the world says takes them (`implemented: "tick_input"`) sends,
//! besides its usual latest sample, what it asked of every one of its own 20 ms ticks, numbered. The world runs
//! exactly one of them per step, in order, so the step it reports with a number is the very step the client
//! simulated under that number: the client can put its prediction on the world's answer without guessing how
//! much of its input the world has had time to use. (With the latest sample alone, a jump arrived one or two
//! frames after the client had already shown it, and every answer during the jump pulled the picture back by
//! that much: up to 60 cm at 20 frames a second.)
//!
//! Late commands are guessed, then confirmed or replayed. Spare idle ticks can be dropped and equal walking
//! ticks can be merged on clear ground. If a queue stays deep while turning or on a moving surface, skip
//! superseded steering samples without advancing physics. The owner reconciles to the new command number.
use serde::{Deserialize, Serialize};
use std::collections::VecDeque;

/// Jump, crouch, sprint, and the express's body the view is relative to (bits 3 and up: none, or one of its
/// `TRAIN_CARS + 1` bodies).
pub const MAX_FLAGS: f32 = (7 + 8 * (crate::activities::TRAIN_CARS + 1)) as f32;
/// Runs of identical commands from `first` on: `[direction x, direction z, yaw, vertical, flags, count]`, flags
/// 1 jump (pressed for this tick), 2 crouch, 4 sprint.
#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct Commands {
    pub first: u32,
    pub runs: Vec<[f32; 6]>,
}

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct Command {
    pub direction: [f32; 2],
    pub yaw: f32,
    pub vertical: f32,
    pub jump: bool,
    pub crouch: bool,
    pub sprint: bool,
    /// 0: the view and keys are the world's; d + 1: relative to the express's body d (`Room::deck_yaws`), flag bits
    /// 3 and up (2.25; a client sends it only to a world that says "deck").
    pub deck: u8,
}
impl Command {
    fn idle(&self) -> bool {
        self.direction == [0., 0.] && self.vertical == 0. && !self.jump && !self.sprint
    }
    /// Preserve a press, a change of locomotion or a switch of train reference frame.
    fn continuous_after(&self, previous: &Self) -> bool {
        // Movement is already rotated into world/deck coordinates. Permit smooth turns, but
        // keep starts, stops and sudden changes such as a one-tick sidestep.
        let [x, z] = self.direction;
        let [px, pz] = previous.direction;
        !self.jump && self.deck == previous.deck && self.crouch == previous.crouch
            && self.sprint == previous.sprint && self.vertical == previous.vertical
            && (self.direction == [0., 0.]) == (previous.direction == [0., 0.])
            && (x - px).powi(2) + (z - pz).powi(2) <= 0.25
    }
}

/// No more than this many commands in one packet (a quarter-second frame is 13 ticks; a few lost packets more).
pub const MAX_COMMANDS: u32 = 64;
/// More than this waiting (a hitch, a burst after a stall): all but `KEEP` are dropped at once.
const FLOOD: usize = 16;
const KEEP: usize = 3;
/// Allow brief bursts and late landings to play out in full. After 600 ms with at least three ticks
/// left over on every step, recover one tick per step until at most two remain.
const RECOVER_AFTER: u32 = crate::ticks(0.6) as u32;
/// The queue is shrunk by one when it never held fewer than `SPARE` for this many steps (a lost packet or a
/// late one is then still in time). (2.24 int: three seconds and at a standstill only kept a walking player up to
/// 100 ms further behind than before for everyone who watched; one second while walking too keeps one to spare.)
const WINDOW: u32 = 50;
/// What the queue keeps at its lowest over a window: the tick to run and none to spare (a late one is guessed, below).
const SPARE: usize = 1;
/// A late tick is run on a guess for at most this many steps in a row (then the step runs no tick, as before).
const GUESSES: usize = 15;

#[derive(Debug, Default)]
pub struct Queue {
    pending: VecDeque<(u32, Command)>,
    next: Option<u32>,
    last: Command,
    /// The number of the last command a step ran, and whether the last step ran one (not a stall).
    pub executed: u32,
    pub real: bool,
    /// Steps in a row without a command.
    pub starved: u32,
    shallowest: usize,
    window: u32,
    backed_up: u32,
    carry_jump: bool,
    // The last command really run, and presses taken from commands that came too late (each once: they are
    // sent again until acknowledged).
    executed_real: u32,
    seen_press: Vec<u32>,
    // How many ticks the queue may give back (at a standstill, or by running two equal ones in a step).
    shrink: usize,
    // Ticks run on a guess (the last command, no press) because they were late, oldest first: when they come and
    // are what was guessed, they count as run there and the queue does not grow by them.
    guessed: VecDeque<(u32, Command)>,
    pub guesses: u32,
    /// A guessed tick came otherwise: the world puts the player back as it was before that step (world.rs
    /// `undo_guess`), and the ticks run again from it.
    pub undo: Option<u32>,
    pub rollbacks: u32,
    pub active: bool,
    /// Stalls and drops so far (for the trace and the tests).
    pub stalls: u32,
    pub drops: u32,
    /// A tick run together with the next in this step (see `take`), and how many so far.
    pub merged: Option<Command>,
    pub merges: u32,
    /// Waiting after this step's take (for the trace).
    pub depth: usize,
    pub peak_depth: usize,
}

/// Two ticks the body does the same in: same keys, posture and look (within half a degree), no press.
fn same(a: &Command, b: &Command) -> bool {
    a.deck == b.deck && a.direction == b.direction && a.vertical == b.vertical && a.crouch == b.crouch && a.sprint == b.sprint && !a.jump && !b.jump && ((a.yaw - b.yaw + 540.).rem_euclid(360.) - 180.).abs() <= 0.5
}

fn before(a: u32, b: u32) -> bool {
    (a.wrapping_sub(b) as i32) < 0
}

impl Queue {
    pub fn receive(&mut self, commands: &Commands) -> Result<(), &'static str> {
        let mut total = 0u32;
        for run in &commands.runs {
            if !run.iter().all(|x| x.is_finite()) {
                return Err("invalid_commands");
            }
            let [x, z, _, vertical, flags, count] = *run;
            if count < 1. || count > MAX_COMMANDS as f32 || count.fract() != 0. || flags < 0. || flags > MAX_FLAGS || flags.fract() != 0. || x * x + z * z > 1.001 || vertical.abs() > 1. {
                return Err("invalid_commands");
            }
            total += count as u32;
            if total > MAX_COMMANDS {
                return Err("invalid_commands");
            }
        }
        self.active = true;
        let mut index = commands.first;
        for run in &commands.runs {
            let flags = run[4] as u32;
            let command = Command { direction: [run[0], run[1]], yaw: run[2], vertical: run[3], jump: flags & 1 != 0, crouch: flags & 2 != 0, sprint: flags & 4 != 0, deck: (flags >> 3) as u8 };
            for _ in 0..run[5] as u32 {
                self.insert(index, command);
                index = index.wrapping_add(1);
            }
        }
        Ok(())
    }
    fn insert(&mut self, index: u32, command: Command) {
        // Past every guess: the guessed ticks that never came (lost, or the client never sent them) stand as run.
        if self.guessed.back().is_some_and(|&(last, _)| before(last, index)) {
            self.guessed.clear();
        }
        if let Some(at) = self.guessed.iter().position(|&(i, _)| i == index) {
            let guess = self.guessed[at].1;
            if same(&guess, &command) {
                // Guessed right: run there. (Ticks come in order, so the ones before it came too, or never will.)
                self.guessed.drain(..=at);
                return;
            }
            // Guessed wrong (a press, a turn, keys let go): the steps from that one on ran no tick of this client's
            // after all. The world puts the player back as it was before it (`undo`), and the ticks run from this
            // one, each on its own step, as the client ran them (the queue is longer by them, as it always was by a
            // late tick before 2.24 int).
            self.guessed.clear();
            self.rollbacks += 1;
            self.undo = Some(index);
            self.next = Some(index);
            self.executed = index.wrapping_sub(1);
            self.pending.push_front((index, command));
            return;
        }
        if self.next.is_some_and(|next| before(index, next)) {
            // Run already (or dropped from a flood): only a press in it is still news.
            if command.jump && before(self.executed_real, index) && !self.seen_press.contains(&index) {
                self.carry_jump = true;
                self.seen_press.push(index);
                if self.seen_press.len() > 8 {
                    self.seen_press.remove(0);
                }
            }
            return;
        }
        match self.pending.back() {
            None => self.pending.push_back((index, command)),
            Some(&(last, _)) if before(last, index) => self.pending.push_back((index, command)),
            _ => {
                if let Some(at) = self.pending.iter().position(|&(i, _)| !before(i, index)) {
                    if self.pending[at].0 != index {
                        self.pending.insert(at, (index, command));
                    }
                }
            }
        }
        while self.pending.len() > 2 * MAX_COMMANDS as usize {
            self.drop_front();
        }
    }
    fn drop_front(&mut self) {
        if let Some((index, command)) = self.pending.pop_front() {
            self.carry_jump |= command.jump;
            self.next = Some(index.wrapping_add(1));
            self.drops += 1;
        }
    }
    fn equal_pair(&self) -> bool {
        !self.carry_jump && !self.last.jump && self.pending.len() >= 2
            && self.last == self.pending[0].1 && self.last == self.pending[1].1
    }
    /// Preview only genuine merge candidates. A turn can skip the motor and both collision queries.
    pub fn merge_candidate(&self) -> Option<Command> {
        if (self.shrink == 0 && self.window + 1 < WINDOW && self.backed_up + 1 < RECOVER_AFTER)
            || self.pending.len() > FLOOD || !self.equal_pair() {
            return None;
        }
        self.pending.front().map(|&(_, c)| c)
    }
    /// What this step is to do (None: the client sends no commands). `at_rest`: the body stands still on its
    /// feet with nothing asked of it, so a tick less of standing changes nothing. `steady`: it walks on flat open
    /// ground at the speed its legs ask for, so the world can carry it a tick further itself (`merged`).
    pub fn take(&mut self, at_rest: bool, steady: bool) -> Option<Command> {
        self.merged = None;
        if !self.active {
            return None;
        }
        // (The first runs once there is one to spare.)
        if self.next.is_none() && self.pending.len() < 2 {
            self.real = false;
            return Some(Command { jump: false, ..self.last });
        }
        if self.pending.len() > FLOOD {
            while self.pending.len() > KEEP {
                self.drop_front();
            }
            self.window = 0;
            self.shrink = 0;
        }
        self.backed_up = if self.pending.len() > KEEP { (self.backed_up + 1).min(RECOVER_AFTER) } else { 0 };
        if self.window == 0 {
            self.shallowest = usize::MAX;
        }
        self.shallowest = self.shallowest.min(self.pending.len());
        self.window += 1;
        if self.window >= WINDOW {
            // (Guesses ran with nothing waiting: shallowest 0, nothing to give back.)
            self.shrink = self.shallowest.saturating_sub(SPARE);
            self.window = 0;
        }
        let recover = self.backed_up >= RECOVER_AFTER;
        if steady && self.equal_pair() {
            // A backlog must never buy an extra stride. Equal walks keep the normal merge budget.
            if self.shrink > 0 {
                self.shrink -= 1;
                let (index, command) = self.pending.pop_front().unwrap();
                self.next = Some(index.wrapping_add(1));
                self.merged = Some(command);
                self.merges += 1;
            }
        } else if (recover || (at_rest && self.shrink > 0)) && self.pending.len() >= 2 && !self.carry_jump {
            let first = self.pending[0].1;
            let steering = recover && self.pending[1].1.continuous_after(&first);
            if first.continuous_after(&self.last) && (steering || (at_rest && self.shrink > 0 && first.idle())) {
                // Unlike a stride merge, dropping a steering sample runs only the newer input through
                // the normal motor and collision checks. Repeated packets cannot replay the skipped tick.
                self.drop_front();
                self.shrink = self.shrink.saturating_sub(1);
            }
        }
        match self.pending.front().copied() {
            Some((index, command)) => {
                // (A gap means every packet that had the missing ones was lost: on from the next there is.)
                self.pending.pop_front();
                self.next = Some(index.wrapping_add(1));
                self.executed = index;
                self.executed_real = index;
                self.real = true;
                self.starved = 0;
                let mut command = command;
                command.jump |= std::mem::take(&mut self.carry_jump);
                self.last = command;
                self.depth = self.pending.len();
                self.peak_depth = self.peak_depth.max(self.depth);
                Some(command)
            }
            None => {
                // Late (or every packet with it lost so far): the step goes on with what was asked last and runs no
                // tick, so the world never counts a tick the client has not sent (counted ahead, it would take every
                // later one for one already run). The queue is a tick longer from now on; the client's answer says
                // no tick was run, and it is given back at the next standstill.
                self.real = false;
                self.starved += 1;
                self.stalls += 1;
                self.depth = 0;
                let guess = Command { jump: false, ..self.last };
                // (2.24 int) Late, but its number is known: the step runs it on a guess, the last command again
                // without a press (what a player walking, running or in the air almost always asked). If it comes
                // as guessed, it was run here and the queue has not grown; if not, see `insert`.
                if let Some(index) = self.next.filter(|_| self.guessed.len() < GUESSES) {
                    self.guessed.push_back((index, guess));
                    self.next = Some(index.wrapping_add(1));
                    self.executed = index;
                    self.guesses += 1;
                }
                Some(guess)
            }
        }
    }
    /// For the player's own client: the number of the last command run (low 20 bits, exact as a float) and
    /// whether this step ran it.
    /// (2.24 int) A tick run on a guess is not answered until it has come as guessed: the number is the newest tick
    /// run with none unconfirmed before it, and the flag says whether this step's state is that tick's own (the
    /// client puts its prediction on the answer only then; on a guess it would take the guess for what it asked).
    pub fn wire(&self) -> [f32; 2] {
        let confirmed = self.guessed.front().map_or(self.executed, |&(first, _)| first.wrapping_sub(1));
        [(confirmed & 0xF_FFFF) as f32, f32::from(u8::from(self.real && self.guessed.is_empty()))]
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn run(first: u32, count: u32, flags: u32) -> Commands {
        Commands { first, runs: vec![[0., 1., 0., 0., flags as f32, count as f32]] }
    }
    #[test]
    fn one_command_per_step_in_order() {
        let mut q = Queue::default();
        assert!(q.take(true, false).is_none(), "no commands, no queue");
        q.receive(&run(10, 3, 0)).unwrap();
        q.receive(&run(10, 3, 0)).unwrap(); // a repeat changes nothing
        for i in 10..13 {
            let c = q.take(true, false).unwrap();
            assert!(q.real && q.executed == i && !c.jump);
        }
        // Late: the step runs what was asked last on a guess for the next tick (not a received one).
        let c = q.take(true, false).unwrap();
        assert!(!q.real && q.executed == 13 && c.direction == [0., 1.]);
        // The late one comes, a turn and a press, not what was guessed: that step ran no tick after all, and it is run
        // next, not skipped: the queue is a tick longer now.
        q.receive(&Commands { first: 11, runs: vec![[0., 1., 0., 0., 0., 2.], [1., 0., 0., 0., 1., 1.]] }).unwrap();
        assert_eq!((q.executed, q.rollbacks), (12, 1));
        let c = q.take(true, false).unwrap();
        assert!(q.real && q.executed == 13 && c.jump && c.direction == [1., 0.]);
        assert_eq!(q.stalls, 1);
    }
    #[test]
    fn a_hitch_is_guessed_briefly_then_waits() {
        let mut q = Queue::default();
        q.receive(&run(0, 3, 0)).unwrap();
        for _ in 0..3 {
            q.take(false, false);
        }
        // Nothing for forty steps (a path that stalls, or the client's game stood still): the first GUESSES steps
        // run the next ticks on a guess (the last command, no press), then the world counts nothing it was not sent.
        for _ in 0..40 {
            q.take(false, false);
        }
        assert!(!q.real && q.executed == 2 + GUESSES as u32 && q.stalls == 40 && q.guesses == GUESSES as u32);
        // The client then sends what it made meanwhile, as it does: its newest ticks (10 of them, the press in the
        // eighth). The guessed ones it never sent stand; from the first sent one on, all run in order, the press once.
        q.receive(&Commands { first: 33, runs: vec![[0., 1., 0., 0., 0., 7.], [0., 1., 0., 0., 1., 1.], [0., 1., 0., 0., 0., 2.]] }).unwrap();
        let mut jumped = 0;
        for k in 0..10 {
            let c = q.take(false, false).unwrap();
            jumped += u32::from(c.jump);
            assert!(q.real && q.executed == 33 + k, "step {k}: executed {}", q.executed);
        }
        assert_eq!(jumped, 1);
        assert!(q.guessed.is_empty());
    }
    #[test]
    fn late_ticks_guessed_right_do_not_grow_the_queue_and_a_wrong_last_guess_is_undone() {
        let walk = |first: u32, count: u32, flags: u32| Commands { first, runs: vec![[0., 1., 30., 0., flags as f32, count as f32]] };
        let mut q = Queue::default();
        q.receive(&walk(0, 2, 0)).unwrap();
        q.take(false, false);
        q.take(false, false);
        // Three ticks late (a path that held them): guessed, then they come as guessed.
        for _ in 0..3 {
            q.take(false, false);
        }
        assert_eq!(q.executed, 4);
        q.receive(&walk(2, 4, 0)).unwrap();
        let c = q.take(false, false).unwrap();
        assert!(q.real && q.executed == 5 && !c.jump && q.pending.is_empty(), "the queue did not grow: {}", q.pending.len());
        // One late tick that turns out to be a press: the guessed step ran no tick after all, the press runs next.
        q.take(false, false);
        assert_eq!(q.executed, 6);
        q.receive(&walk(6, 1, 1)).unwrap();
        assert_eq!((q.rollbacks, q.executed), (1, 5));
        let c = q.take(false, false).unwrap();
        assert!(c.jump && q.executed == 6 && q.real);
    }
    #[test]
    fn deep_queue_shrinks_and_keeps_presses() {
        let run = |first: u32, count: u32, flags: u32| Commands { first, runs: vec![[0., 0., 0., 0., flags as f32, count as f32]] };
        let mut q = Queue::default();
        q.receive(&run(0, 4, 0)).unwrap();
        let mut next = 4;
        let mut jumped = 0;
        for step in 0..400 {
            if step == 150 {
                q.receive(&Commands { first: next, runs: vec![[0., 1., 0., 0., 1., 1.]] }).unwrap();
            } else {
                q.receive(&run(next, 1, 0)).unwrap();
            }
            next += 1;
            jumped += u32::from(q.take(true, false).unwrap().jump);
        }
        assert!(q.drops >= 2 && q.pending.len() <= 2, "drops {} left {}", q.drops, q.pending.len());
        assert_eq!(jumped, 1, "a press is run exactly once, dropped or not");
        // A flood (a hitch) is cut to two at once.
        q.receive(&run(next, 20, 0)).unwrap();
        q.take(true, false);
        assert!(q.pending.len() <= KEEP, "left {}", q.pending.len());
    }
    #[test]
    fn walking_queue_drains_by_merging_equal_ticks_only() {
        // Walking straight with four waiting (a burst after a late packet): within a few seconds it is down to one to
        // spare, every merged tick was an equal one, no tick is lost and a press is never merged.
        let walk = |first: u32, count: u32, flags: u32| Commands { first, runs: vec![[0., 1., 30., 0., flags as f32, count as f32]] };
        let mut q = Queue::default();
        q.receive(&walk(0, 5, 0)).unwrap();
        let (mut next, mut ran, mut jumped) = (5u32, 0u32, 0u32);
        for step in 0..300 {
            q.receive(&walk(next, 1, u32::from(step % 60 == 30))).unwrap();
            next += 1;
            let c = q.take(false, true).unwrap();
            jumped += u32::from(c.jump);
            ran += 1 + u32::from(q.merged.is_some());
            assert!(q.merged.map_or(true, |m| !m.jump && !c.jump), "a press is never merged");
        }
        assert!(q.merges >= 2 && q.pending.len() <= 1, "merges {} left {}", q.merges, q.pending.len());
        assert_eq!(ran + q.pending.len() as u32, next - q.drops, "every tick is run once (merged ones too)");
        assert_eq!(jumped, 5, "every press runs");
        // Not steady (in the air, on a slope, turning hard): nothing is merged, whatever waits.
        let mut q = Queue::default();
        q.receive(&walk(0, 6, 0)).unwrap();
        for step in 0..200u32 {
            q.receive(&walk(6 + step, 1, 0)).unwrap();
            q.take(false, false);
        }
        assert_eq!(q.merges, 0);
    }
    #[test]
    fn a_late_switch_to_carriage_coordinates_is_not_the_same_walk() {
        let mut q = Queue::default();
        q.receive(&run(1, 2, 0)).unwrap();
        for _ in 0..3 { q.take(false, false); }
        q.receive(&run(3, 1, 16)).unwrap();
        assert_eq!(q.undo, Some(3));
        assert_eq!(q.take(false, false).unwrap().deck, 2);
    }
    #[test]
    fn persistent_turns_recover_after_loss_without_losing_presses_or_reference_changes() {
        for missed in [3u32, 7, 15] {
            let mut q = Queue::default();
            let resume = 75 + missed;
            // The late packets change heading and force a rollback. Press jump, crouch, change
            // reference frame and start sprinting while old steering samples are being trimmed.
            let change = resume + 29 - missed.min(9);
            let command = |i: u32| {
                let flags = u8::from(i == change)
                    + 2 * u8::from(i == change + 1)
                    + 16 * u8::from(i == change + 2)
                    + 4 * u8::from(i == change + 3);
                let sidestep = i == change + 6;
                let stop = i == change + 8;
                let x = if sidestep { 1. } else { 0. };
                let z = if sidestep || stop { 0. } else { 1. };
                [x, z, (2 * i) as f32, 0., f32::from(flags), 1.]
            };
            let mut edges = vec![];
            let mut key_changes = vec![];
            for i in 1..=resume + 100 {
                if !(75..resume).contains(&i) {
                    let first = i.saturating_sub(9).max(1);
                    q.receive(&Commands { first, runs: (first..=i).map(command).collect() }).unwrap();
                }
                let c = q.take(false, false).unwrap();
                if c.jump || c.crouch || c.deck != 0 || c.sprint {
                    assert!(q.real);
                    edges.push((q.executed, c.jump, c.crouch, c.deck, c.sprint));
                }
                if q.real && c.direction != [0., 1.] {
                    key_changes.push((q.executed, c.direction));
                }
                if i >= resume + crate::TICK_HZ {
                    assert!(q.real && q.depth <= 2 && i - q.executed <= 2, "{missed} lost: {q:?}");
                    assert_eq!(q.wire(), [q.executed as f32, 1.]);
                }
            }
            assert_eq!(edges, [
                (change, true, false, 0, false),
                (change + 1, false, true, 0, false),
                (change + 2, false, false, 2, false),
                (change + 3, false, false, 0, true),
            ]);
            assert_eq!(key_changes, [(change + 6, [1., 0.]), (change + 8, [0., 0.])]);
            assert!(q.peak_depth >= missed.min(9) as usize && q.drops > 0 && q.rollbacks > 0);
            assert_eq!(q.merges, 0);
        }
    }
    #[test]
    fn falling_or_riding_does_not_need_a_stride_to_catch_up() {
        for flags in [0, 16] {
            let mut q = Queue::default();
            q.receive(&run(1, 15, flags)).unwrap();
            for i in 16..66 {
                q.receive(&run(i, 1, flags)).unwrap();
                let c = q.take(false, false).unwrap();
                assert_eq!(c.deck as u32, flags >> 3);
                assert!(q.merged.is_none());
            }
            assert_eq!(q.depth, 2);
            assert_eq!(q.drops, 13);
        }
    }
    #[test]
    fn refuses_nonsense() {
        let mut q = Queue::default();
        let overflow = Commands { first: 1, runs: vec![[0., 0., 0., 0., 0., 1.], [0., 0., 0., 0., 0., f32::MAX]] };
        assert!(q.receive(&overflow).is_err());
        for bad in [[f32::NAN, 0., 0., 0., 0., 1.], [1., 1., 0., 0., 0., 1.], [0., 0., 0., 0., MAX_FLAGS + 1., 1.], [0., 0., 0., 0., 2.5, 1.], [0., 0., 0., 0., 0., 0.], [0., 0., 0., 0., 0., 65.], [0., 0., 0., 2., 0., 1.]] {
            assert!(q.receive(&Commands { first: 0, runs: vec![bad] }).is_err(), "{bad:?}");
        }
        assert!(!q.active);
        // (2.25) bits 3 and up: the express's body the view is relative to (here the first carriage, body 1).
        q.receive(&Commands { first: 0, runs: vec![[0., 1., 10., 0., 1. + 8. * 2., 1.]] }).unwrap();
        let c = q.pending.back().expect("kept").1;
        assert!(c.jump && c.deck == 2 && c.yaw == 10.);
    }
}
