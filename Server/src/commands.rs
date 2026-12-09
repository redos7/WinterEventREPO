//! Movement by the tick (2.24). A client that the world says takes them (`implemented: "tick_input"`) sends,
//! besides its usual latest sample, what it asked of every one of its own 20 ms ticks, numbered. The world runs
//! exactly one of them per step, in order, so the step it reports with a number is the very step the client
//! simulated under that number: the client can put its prediction on the world's answer without guessing how
//! much of its input the world has had time to use. (With the latest sample alone, a jump arrived one or two
//! frames after the client had already shown it, and every answer during the jump pulled the picture back by
//! that much: up to 60 cm at 20 frames a second.)
//!
//! The commands wait in a short queue (a jitter buffer): when the next one is late the step runs once more with
//! what was asked last and no tick (a stall: the queue grows by a tick); when for three seconds there have always
//! been three waiting, one is dropped at the next standstill (the queue shrinks by a tick). A press in a dropped
//! command is kept for the next one.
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
    // One tick the queue may give back at the next standstill.
    shrink: bool,
    pub active: bool,
    /// Stalls and drops so far (for the trace and the tests).
    pub stalls: u32,
    pub drops: u32,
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
            if count < 1. || count.fract() != 0. || flags < 0. || flags > MAX_FLAGS || flags.fract() != 0. || x * x + z * z > 1.001 || vertical.abs() > 1. {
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
    /// feet with nothing asked of it, so a tick less of standing changes nothing: only then does the queue shrink.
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
    fn a_hitch_waits_and_never_counts_ahead_of_the_client() {
        let mut q = Queue::default();
        q.receive(&run(0, 3, 0)).unwrap();
        for _ in 0..3 {
            q.take(false);
        }
        // Nothing for forty steps (the client's game stood still): the world counts nothing it was not sent.
        for _ in 0..40 {
            q.take(false);
        }
        assert!(!q.real && q.executed == 2 && q.stalls == 40);
        // They come at last, a press among them: run in order from the next one, the press once.
        q.receive(&Commands { first: 3, runs: vec![[0., 1., 0., 0., 0., 1.], [0., 1., 0., 0., 1., 1.], [0., 1., 0., 0., 0., 3.]] }).unwrap();
        q.receive(&Commands { first: 3, runs: vec![[0., 1., 0., 0., 0., 1.], [0., 1., 0., 0., 1., 1.], [0., 1., 0., 0., 0., 3.]] }).unwrap();
        assert!(q.take(false).is_some_and(|c| !c.jump) && q.real && q.executed == 3);
        assert!(q.take(false).is_some_and(|c| c.jump) && q.executed == 4);
        assert!(!q.take(false).unwrap().jump && q.executed == 5);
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
