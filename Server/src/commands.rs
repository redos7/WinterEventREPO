//! Movement by the tick (2.24). A client that the world says takes them (`implemented: "tick_input"`) sends,
//! besides its usual latest sample, what it asked of every one of its own 20 ms ticks, numbered. The world runs
//! exactly one of them per step, in order, so the step it reports with a number is the very step the client
//! simulated under that number: the client can put its prediction on the world's answer without guessing how
//! much of its input the world has had time to use. (With the latest sample alone, a jump arrived one or two
//! frames after the client had already shown it, and every answer during the jump pulled the picture back by
//! that much: up to 60 cm at 20 frames a second.)
//!
//! The commands wait in a short queue (a jitter buffer): when the next one is late the step runs once more with
//! what was asked last (a stall: the queue grows by a tick), and when for two whole seconds there has never been
//! less than two waiting, one is dropped (the queue shrinks by a tick). A press in a dropped command is kept for
//! the next one.
use serde::{Deserialize, Serialize};
use std::collections::VecDeque;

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
}
impl Command {
    fn idle(&self) -> bool {
        self.direction == [0., 0.] && self.vertical == 0. && !self.jump && !self.sprint
    }
}

/// No more than this many commands in one packet (a quarter-second frame is 13 ticks; a few lost packets more).
pub const MAX_COMMANDS: u32 = 64;
/// More than this waiting (a hitch, a burst after a stall): all but `KEEP` are dropped at once.
const FLOOD: usize = 16;
const KEEP: usize = 3;
/// The queue is shrunk by one when it never held fewer than `SPARE` for this many steps (a lost packet or a
/// late one is then still in time).
const WINDOW: u32 = 150;
const SPARE: usize = 3;
const RESYNC: u32 = 50;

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
    carry_jump: bool,
    // The last command really run, and presses taken from commands that came too late (each once: they are
    // sent again until acknowledged).
    executed_real: u32,
    seen_press: Vec<u32>,
    newest_late: Option<u32>,
    // A tick owed to the queue (it ran short while the body moved) and one it may give back.
    grow: bool,
    shrink: bool,
    pub grown: u32,
    pub active: bool,
    /// Stalls and drops so far (for the trace and the tests).
    pub stalls: u32,
    pub drops: u32,
    pub resyncs: u32,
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
            if count < 1. || count.fract() != 0. || flags < 0. || flags > 7. || flags.fract() != 0. || x * x + z * z > 1.001 || vertical.abs() > 1. {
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
            let command = Command { direction: [run[0], run[1]], yaw: run[2], vertical: run[3], jump: flags & 1 != 0, crouch: flags & 2 != 0, sprint: flags & 4 != 0 };
            for _ in 0..run[5] as u32 {
                self.insert(index, command);
                index = index.wrapping_add(1);
            }
        }
        Ok(())
    }
    fn insert(&mut self, index: u32, command: Command) {
        if self.next.is_some_and(|next| before(index, next)) {
            // Stood in for already (or run): only a press in it is still news.
            self.newest_late = Some(self.newest_late.map_or(index, |n| if before(n, index) { index } else { n }));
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
            self.pending.pop_front();
        }
    }
    fn drop_front(&mut self) {
        if let Some((index, command)) = self.pending.pop_front() {
            self.carry_jump |= command.jump;
            self.next = Some(index.wrapping_add(1));
            self.drops += 1;
        }
    }
    /// What this step is to do (None: the client sends no commands). `at_rest`: the body stands still on its
    /// feet with nothing asked of it, so a step more or less of standing changes nothing: only then does the
    /// queue grow or shrink (moving, a step more would put the body a step further than the client has it).
    pub fn take(&mut self, at_rest: bool) -> Option<Command> {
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
        }
        if self.window == 0 {
            self.shallowest = usize::MAX;
        }
        self.shallowest = self.shallowest.min(self.pending.len());
        self.window += 1;
        if self.window >= WINDOW {
            self.shrink = self.shallowest >= SPARE;
            self.window = 0;
        }
        let crouched = self.last.crouch;
        if at_rest && self.shrink && self.pending.front().is_some_and(|(_, c)| c.idle() && c.crouch == crouched) {
            self.shrink = false;
            self.drop_front();
        }
        if at_rest && self.grow {
            self.grow = false;
            self.real = false;
            self.grown += 1;
            return Some(Command { jump: false, ..self.last });
        }
        match self.pending.front().copied() {
            Some((index, command)) => {
                // (A gap means every packet that had the missing ones was lost: on from the next there is.)
                self.pending.pop_front();
                self.next = Some(index.wrapping_add(1));
                self.executed = index;
                self.executed_real = index;
                self.newest_late = None;
                self.real = true;
                self.starved = 0;
                let mut command = command;
                command.jump |= std::mem::take(&mut self.carry_jump);
                self.last = command;
                Some(command)
            }
            None => {
                // Late. Standing, the step simply waits for it (the queue is a tick longer from now on). Moving, or a
                // second step and more in a row (a hitch, packets lost), it stands in for the late one with what was
                // asked last, so the world stays tick for tick with the client (the late one is let go when it comes,
                // all but a press); the tick the queue wanted is added at the next standstill.
                self.real = false;
                self.starved += 1;
                self.stalls += 1;
                if self.starved == 1 && at_rest {
                    self.grown += 1;
                } else if let Some(next) = self.next {
                    self.executed = next;
                    self.next = Some(next.wrapping_add(1));
                    self.grow |= self.starved == 1;
                }
                // A whole second of nothing but late ones: the client's count has fallen behind the world's (a game
                // that stood still longer than it counts). The world goes back to the client's count.
                if self.starved >= RESYNC {
                    if let Some(late) = self.newest_late.take() {
                        self.next = Some(late.wrapping_add(1));
                        self.starved = 1;
                        self.resyncs += 1;
                    }
                }
                Some(Command { jump: false, ..self.last })
            }
        }
    }
    /// For the player's own client: the number of the last command run (low 20 bits, exact as a float) and
    /// whether this step ran it.
    pub fn wire(&self) -> [f32; 2] {
        [(self.executed & 0xF_FFFF) as f32, f32::from(u8::from(self.real))]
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
        assert!(q.take(true).is_none(), "no commands, no queue");
        q.receive(&run(10, 3, 0)).unwrap();
        q.receive(&run(10, 3, 0)).unwrap(); // a repeat changes nothing
        for i in 10..13 {
            let c = q.take(true).unwrap();
            assert!(q.real && q.executed == i && !c.jump);
        }
        // Late: the step runs what was asked last, and says it ran no command.
        let c = q.take(true).unwrap();
        assert!(!q.real && q.executed == 12 && c.direction == [0., 1.]);
        // The late one comes and is run next, not skipped: the queue is a tick longer now.
        q.receive(&Commands { first: 11, runs: vec![[0., 1., 0., 0., 0., 2.], [1., 0., 0., 0., 1., 1.]] }).unwrap();
        let c = q.take(true).unwrap();
        assert!(q.real && q.executed == 13 && c.jump && c.direction == [1., 0.]);
        assert_eq!(q.stalls, 1);
    }
    #[test]
    fn a_hitch_keeps_tick_for_tick_and_the_press() {
        let mut q = Queue::default();
        q.receive(&run(0, 3, 0)).unwrap();
        for _ in 0..3 {
            q.take(false);
        }
        // Nothing for four steps while moving: all four stand in for 3, 4, 5 and 6 (and a tick is owed to the queue).
        for _ in 0..4 {
            q.take(false);
        }
        assert!(!q.real && q.executed == 6 && q.grow, "executed {}", q.executed);
        // They come at last, the press in one of those stood in for.
        q.receive(&Commands { first: 3, runs: vec![[0., 1., 0., 0., 0., 1.], [0., 1., 0., 0., 1., 1.], [0., 1., 0., 0., 0., 3.]] }).unwrap();
        q.receive(&Commands { first: 3, runs: vec![[0., 1., 0., 0., 0., 1.], [0., 1., 0., 0., 1., 1.], [0., 1., 0., 0., 0., 3.]] }).unwrap();
        let c = q.take(false).unwrap();
        assert!(q.real && q.executed == 7 && c.jump, "the late press is taken at once, once");
        assert!(!q.take(false).unwrap().jump && q.executed == 8, "(and stands in for 8)");
        // Standing still at last, the owed tick is added: a step that runs no command.
        q.receive(&run(9, 2, 0)).unwrap();
        q.take(true);
        assert!(!q.real && q.executed == 8 && q.grown == 1);
        q.take(true);
        assert!(q.real && q.executed == 9);
    }
    #[test]
    fn a_client_whose_count_fell_behind_is_taken_back() {
        let mut q = Queue::default();
        q.receive(&run(1000, 2, 0)).unwrap();
        q.take(false);
        q.take(false);
        // The client's count is now 200 behind the world's: everything it sends is late, for a whole second.
        for step in 0..60u32 {
            q.receive(&run(800 + step, 1, 0)).unwrap();
            q.take(false);
        }
        q.receive(&run(860, 1, 0)).unwrap();
        q.take(false);
        assert!(q.real && q.executed == 860 && q.resyncs == 1, "executed {} resyncs {}", q.executed, q.resyncs);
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
            jumped += u32::from(q.take(true).unwrap().jump);
        }
        assert!(q.drops >= 2 && q.pending.len() <= 2, "drops {} left {}", q.drops, q.pending.len());
        assert_eq!(jumped, 1, "a press is run exactly once, dropped or not");
        // A flood (a hitch) is cut to two at once.
        q.receive(&run(next, 20, 0)).unwrap();
        q.take(true);
        assert!(q.pending.len() <= KEEP, "left {}", q.pending.len());
    }
    #[test]
    fn refuses_nonsense() {
        let mut q = Queue::default();
        for bad in [[f32::NAN, 0., 0., 0., 0., 1.], [1., 1., 0., 0., 0., 1.], [0., 0., 0., 0., 9., 1.], [0., 0., 0., 0., 0., 0.], [0., 0., 0., 0., 0., 65.], [0., 0., 0., 2., 0., 1.]] {
            assert!(q.receive(&Commands { first: 0, runs: vec![bad] }).is_err(), "{bad:?}");
        }
        assert!(!q.active);
    }
}
