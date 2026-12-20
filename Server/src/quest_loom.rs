// Aurora Loom. A sweep is a schedule, not a stream of sampled needle positions.
// The client can draw the same path on every frame. Only the tick the server
// receives QuestPress on counts. A small one-way delay is allowed at the far edge.
const LOOM_GRACE: u64 = crate::ticks(0.12);
const LOOM_PERFECT: u64 = crate::ticks(0.14);
const LOOM_RETRY: u64 = crate::ticks(1.10);
const LOOM_CENTERS: [u64; 8] = [30, 45, 65, 55, 35, 50, 70, 55];

#[derive(Clone)]
struct LoomRun {
    // Slots are physical positions, so leaving the room vacates a station
    // without changing which controls the other guests can reach.
    owners: [i32; 4],
    lead: usize,
    hits: [u8; 4],
    round: u32,
    rounds: u32,
    attempt: u32,
    start: u64,
    duration: u64,
    window: u64,
    pattern: usize,
    combo: u32,
    perfects: u32,
    last: &'static str,
    by: i32,
    at: u64,
}
impl LoomRun {
    fn new(level: Difficulty, members: &[i32], tick: u64, pattern: usize) -> Self {
        let (rounds, duration, window) = match level {
            Difficulty::Easy => (6, 3.6, 0.50),
            Difficulty::Normal => (8, 3.2, 0.40),
            Difficulty::Hard => (12, 2.8, 0.30),
        };
        let mut owners = [0; 4];
        owners[..members.len()].copy_from_slice(members);
        Self {
            owners,
            lead: 0,
            hits: [0; 4],
            round: 0,
            rounds,
            attempt: 1,
            start: tick + crate::ticks(2.4),
            duration: crate::ticks(duration),
            window: crate::ticks(window),
            pattern,
            combo: 0,
            perfects: 0,
            last: "none",
            by: -1,
            at: tick,
        }
    }
    fn solved(&self) -> bool {
        self.round == self.rounds
    }
    fn next(&self) -> usize {
        (1..=4)
            .map(|offset| (self.lead + offset) % 4)
            .find(|&i| self.owners[i] != 0)
            .unwrap_or(self.lead)
    }
    fn active(&self) -> impl Iterator<Item = usize> {
        let partner = self.next();
        // Keep both final marks lit during the room's payoff.
        std::iter::once(self.lead).chain((self.round + 1 >= self.rounds && partner != self.lead).then_some(partner))
    }
    fn center(&self) -> u64 {
        LOOM_CENTERS[self.pattern % LOOM_CENTERS.len()]
    }
    fn reverse(&self) -> bool {
        self.pattern & 1 != 0
    }
    fn target(&self) -> u64 {
        let percent = if self.reverse() { 100 - self.center() } else { self.center() };
        self.start + (self.duration * percent + 50) / 100
    }
    fn restart(&mut self, tick: u64, delay: u64) {
        self.start = tick + delay;
        self.attempt += 1;
        self.hits = [0; 4];
        // Run the pattern forwards or backwards, reversing the needle every sweep.
        let half = LOOM_CENTERS.len();
        let direction = if self.pattern < half { 1 } else { half - 1 };
        self.pattern = self.pattern / half * half + (self.pattern + direction) % half;
    }
    fn miss(&mut self, tick: u64, button: usize, event: &'static str) {
        self.last = event;
        self.by = button as i32;
        self.at = tick;
        self.combo = 0;
        self.restart(tick, LOOM_RETRY);
    }
    fn press(&mut self, actor: i32, button: usize, tick: u64) -> Result<u32> {
        if self.owners[button] != actor || !self.active().any(|i| i == button) {
            return Err("not_yours".into());
        }
        // One try per operator per sweep. Extra packets, including repeats
        // in the same server tick, can neither earn progress nor add fines.
        if self.solved() || tick < self.start || self.hits[button] != 0 {
            return Err("signal_not_ready".into());
        }
        let target = self.target();
        if tick + self.window < target || tick > target + self.window + LOOM_GRACE {
            self.miss(tick, button, "miss");
            return Ok(1);
        }
        let perfect = tick.abs_diff(target) <= LOOM_PERFECT;
        self.hits[button] = if perfect { 2 } else { 1 };
        self.last = if perfect { "perfect" } else { "good" };
        self.by = button as i32;
        self.at = tick;
        if self.active().all(|i| self.hits[i] != 0) {
            self.combo += 1;
            let flawless = self.active().all(|i| self.hits[i] == 2);
            self.perfects += u32::from(flawless);
            self.round += 1;
            if !self.solved() {
                self.lead = self.next();
                self.restart(tick, crate::ticks(0.72));
            }
        }
        Ok(0)
    }
    // Ordinary ticks don't change state or force a new snapshot. Re-arm a
    // broken pair before charging a timeout, even on the last available tick.
    fn step(&self, tick: u64, here: &[(i32, Vector)]) -> Option<(Self, bool)> {
        if self.solved() {
            return None;
        }
        let owners = self.owners.map(|a| if here.iter().any(|(who, _)| *who == a) { a } else { 0 });
        let expired = tick > self.target() + self.window + LOOM_GRACE;
        if owners == self.owners && !expired {
            return None;
        }
        let mut next = self.clone();
        next.owners = owners;
        if self.active().any(|i| owners[i] == 0) {
            if owners[self.lead] == 0 {
                next.lead = next.next();
            }
            next.last = "remap";
            next.by = -1;
            next.at = tick;
            next.restart(tick, LOOM_RETRY);
        } else if expired {
            let missing = self.active().find(|&i| self.hits[i] == 0).unwrap_or(self.lead);
            next.miss(tick, missing, "late");
            return Some((next, true));
        }
        Some((next, false))
    }
    fn public(&self) -> Value {
        json!({
            "owners":self.owners,"active":self.active().collect::<Vec<_>>(),
            "hits":self.hits,"caught":self.active().filter(|&i| self.hits[i]!=0).collect::<Vec<_>>(),
            "round":self.round,"rounds":self.rounds,"steps":self.round,"attempt":self.attempt,
            "start":self.start,"duration":self.duration,"window":self.window,"center":self.center() as f64 / 100.,
            "reverse":self.reverse(),"perfect":LOOM_PERFECT,"grace":LOOM_GRACE,
            "combo":self.combo,"perfects":self.perfects,"last":self.last,"by":self.by,"at":self.at,
        })
    }
}
