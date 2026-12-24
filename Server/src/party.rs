//! Host-led games on the estate. Actor numbers, roles and the clock live only
//! in this session. The room takes the awards once, into its evening ledger.
use crate::{physics::Vector, ticks};
use serde_json::{Value, json};
use std::collections::BTreeMap;

const HIDE_SECONDS: u32 = 30;
const TAG_ROUNDS: u8 = 3;
const TOUCH: f32 = 1.1;
const IMMUNITY: u64 = ticks(3.);

pub(crate) struct Player {
    pub actor: i32,
    pub pos: Vector,
}

#[derive(Default, PartialEq, Eq)]
enum Mode {
    #[default]
    Hide,
    Tag,
    Freeze,
}

#[derive(Default, PartialEq, Eq)]
enum Phase {
    #[default]
    Idle,
    Signup,
    Hiding,
    Break,
    Play,
    Over,
}

#[derive(Default)]
pub(crate) struct Party {
    mode: Mode,
    phase: Phase,
    seconds: u32,
    round: u8,
    until: u64,
    players: Vec<i32>,
    chasers: Vec<i32>,
    // Only the original seekers earn points for a sweep. In classic tag
    // this is the list of players who have already opened a round.
    starters: Vec<i32>,
    frozen: BTreeMap<i32, u64>, // earliest rescue tick
    immune: BTreeMap<i32, u64>, // first vulnerable tick
    losses: Vec<i32>,
    winners: Vec<i32>,
    awards: Vec<(i32, i32)>,
    seed: u64,
    event: u64,
    target: i32,
}

impl Party {
    pub(crate) fn mode(&self) -> &'static str {
        match self.mode {
            Mode::Hide => "hide",
            Mode::Tag => "tag",
            Mode::Freeze => "freeze",
        }
    }

    pub(crate) fn phase(&self) -> &'static str {
        match self.phase {
            Phase::Idle => "idle",
            Phase::Signup => "signup",
            Phase::Hiding => "hiding",
            Phase::Break => "break",
            Phase::Play => "play",
            Phase::Over => "over",
        }
    }

    pub(crate) fn players(&self) -> &[i32] {
        &self.players
    }

    pub(crate) fn running(&self) -> bool {
        !matches!(self.phase, Phase::Idle | Phase::Over)
    }

    pub(crate) fn active(&self, actor: i32) -> bool {
        self.running() && self.phase != Phase::Signup && self.players.contains(&actor)
    }

    pub(crate) fn pond(&self) -> bool {
        self.mode != Mode::Hide && self.running()
    }

    /// People hide from one another just now.
    pub(crate) fn hiding(&self) -> bool {
        self.mode == Mode::Hide && self.running() && self.phase != Phase::Signup
    }

    pub(crate) fn blocked(&self, actor: i32) -> bool {
        match self.phase {
            Phase::Hiding => self.chasers.contains(&actor),
            Phase::Break => self.players.contains(&actor),
            Phase::Play => self.frozen.contains_key(&actor),
            _ => false,
        }
    }

    pub(crate) fn boost(&self, actor: i32) -> bool {
        self.phase == Phase::Play && self.pond() && self.chasers.contains(&actor)
    }

    pub(crate) fn snapshot(&self) -> Value {
        if self.phase == Phase::Idle {
            return Value::Null;
        }
        json!({
            "mode":self.mode(), "phase":self.phase(), "seconds":self.seconds,
            "round":self.round, "until":self.until, "players":self.players,
            "chasers":self.chasers, "frozen":self.frozen.keys().collect::<Vec<_>>(),
            "immune":self.immune.keys().collect::<Vec<_>>(), "winners":self.winners,
            "loser":self.losses.last().copied().unwrap_or(0), "event":self.event, "target":self.target
        })
    }

    pub(crate) fn awards(&mut self) -> Vec<(i32, i32)> {
        std::mem::take(&mut self.awards)
    }

    #[cfg(test)]
    pub(crate) fn force_for_test(&mut self, actors: &[i32]) {
        (self.phase, self.players) = (Phase::Play, actors.to_vec());
    }

    pub(crate) fn stop(&mut self) {
        *self = Self::default();
    }

    pub(crate) fn open(&mut self, mode: &str, seconds: u32, _tick: u64) -> Result<(), String> {
        if self.running() {
            return Err("party_running".into());
        }
        let (mode, default, range) = match mode {
            "hide" => (Mode::Hide, 240, 120..=360),
            "tag" => (Mode::Tag, 60, 30..=120),
            "freeze" => (Mode::Freeze, 120, 60..=240),
            _ => return Err("party_mode".into()),
        };
        let seconds = if seconds == 0 { default } else { seconds };
        if !range.contains(&seconds) {
            return Err("party_seconds".into());
        }
        *self = Self { mode, phase: Phase::Signup, seconds, ..Self::default() };
        Ok(())
    }

    fn limit(&self) -> usize {
        if self.mode == Mode::Tag { 16 } else { 30 }
    }

    pub(crate) fn join(&mut self, actor: i32, join: bool) -> Result<(), String> {
        if self.phase != Phase::Signup {
            return Err("party_signup".into());
        }
        if !join {
            self.players.retain(|&a| a != actor);
        } else if !self.players.contains(&actor) {
            if actor <= 0 || self.players.len() >= self.limit() {
                return Err("party_players".into());
            }
            self.players.push(actor);
        }
        Ok(())
    }

    // The host can edit the signup list before starting. The caller checks
    // that every selected guest is still eligible in the room.
    pub(crate) fn start(&mut self, actors: Vec<i32>, tick: u64, seed: u64) -> Result<(), String> {
        if self.phase != Phase::Signup {
            return Err("party_signup".into());
        }
        if !(3..=self.limit()).contains(&actors.len())
            || actors.iter().enumerate().any(|(i, &a)| a <= 0 || actors[..i].contains(&a))
        {
            return Err("party_players".into());
        }
        self.players = actors;
        self.seed = seed.max(1);
        self.round = 1;
        if self.mode == Mode::Hide {
            self.phase = Phase::Hiding;
            self.until = tick + ticks(HIDE_SECONDS.into());
        } else {
            self.phase = Phase::Break;
            self.until = tick + ticks(3.);
        }
        self.draw();
        Ok(())
    }

    fn draw(&mut self) {
        // Rotate the opening star across distinct players, even in a tie.
        let mut pool: Vec<_> = self.players.iter().copied().filter(|a| !self.starters.contains(a)).collect();
        if pool.is_empty() {
            pool.clone_from(&self.players);
            self.starters.clear();
        }
        let n = if self.mode == Mode::Tag { 1 } else { self.players.len().div_ceil(8) };
        self.chasers.clear();
        for _ in 0..n {
            let actor = pool.swap_remove(super::xorshift(&mut self.seed, pool.len()));
            self.chasers.push(actor);
            self.starters.push(actor);
        }
    }

    // The room checks reach, view direction and sight line from the server's
    // player poses. A converted seeker can help but never counts as a starter.
    pub(crate) fn catch(&mut self, actor: i32, target: i32, tick: u64) -> Result<(), String> {
        if self.mode != Mode::Hide
            || self.phase != Phase::Play
            || tick >= self.until
            || !self.chasers.contains(&actor)
            || !self.players.contains(&target)
            || self.chasers.contains(&target)
        {
            return Err("party_catch".into());
        }
        self.chasers.push(target);
        self.event = tick;
        self.target = target;
        if self.players.len() == self.chasers.len() {
            self.finish(tick, true);
        }
        Ok(())
    }

    fn finish(&mut self, tick: u64, sweep: bool) {
        self.immune.clear();
        self.winners = if sweep {
            self.starters.clone()
        } else {
            // A single free runner saves their entire team in freeze tag.
            self.players.iter().copied().filter(|a| !self.chasers.contains(a)).collect()
        };
        let points = if self.mode == Mode::Tag { 2 } else { 5 };
        self.awards.extend(self.winners.iter().map(|&a| (a, points)));
        if self.mode == Mode::Tag {
            self.losses.push(self.chasers[0]);
            if self.round < TAG_ROUNDS {
                self.phase = Phase::Break;
                self.round += 1;
                self.until = tick + ticks(5.);
                self.event = 0;
                self.target = 0;
                self.draw();
                return;
            }
            // The stage gets the per-round points. The end card shows the
            // joint match winners, which can include the last round's loser.
            let losses = |actor: &i32| self.losses.iter().filter(|&a| a == actor).count();
            let fewest = self.players.iter().map(losses).min().unwrap_or(0);
            self.winners = self.players.iter().copied().filter(|a| losses(a) == fewest).collect();
        }
        self.phase = Phase::Over;
        self.until = tick;
    }

    // A departure cannot win a sweep. Continue short-handed if both sides
    // are viable. If the last chaser left, draw a new one among free runners.
    pub(crate) fn leave(&mut self, actor: i32) {
        // A new connection can reuse an actor number before the next movement tick.
        if self.phase != Phase::Idle {
            self.prune(|a| a != actor);
        }
    }

    fn prune(&mut self, present: impl Fn(i32) -> bool) -> bool {
        let before = self.players.len();
        self.players.retain(|&a| present(a));
        if self.players.len() == before {
            return false;
        }
        if self.phase == Phase::Signup {
            return true;
        }
        let here = |a: &i32| self.players.contains(a);
        self.chasers.retain(here);
        self.starters.retain(here);
        self.winners.retain(here);
        // Intermission and final cards resolve names from the current connections.
        // Keep the last round in its slot, even when the loser has disconnected.
        if let Some(loser) = self.losses.last_mut().filter(|id| !here(id)) {
            *loser = 0;
        }
        self.frozen.retain(|a, _| here(a));
        self.immune.retain(|a, _| here(a));
        if !here(&self.target) {
            self.target = 0;
            self.event = 0;
        }
        if self.phase == Phase::Over {
            if self.players.is_empty() {
                self.stop();
            }
            return true;
        }
        let free: Vec<_> = self
            .players
            .iter()
            .copied()
            .filter(|a| !self.chasers.contains(a) && !self.frozen.contains_key(a))
            .collect();
        if free.is_empty() || (self.chasers.is_empty() && free.len() == 1) {
            self.stop();
        } else if self.chasers.is_empty() {
            let actor = free[super::xorshift(&mut self.seed, free.len())];
            self.immune.remove(&actor);
            self.chasers.push(actor);
            self.starters.push(actor);
        }
        true
    }

    /// Returns true on a public state change. Players' positions and clocks
    /// already replicate separately, so walking alone never dirties the game.
    pub(crate) fn tick(&mut self, tick: u64, players: &[Player], mut visible: impl FnMut(i32, i32) -> bool) -> bool {
        if !self.running() {
            return false;
        }
        let mut changed = self.prune(|a| players.iter().any(|p| p.actor == a));
        if !self.running() || self.phase == Phase::Signup {
            return changed;
        }
        if self.phase != Phase::Play {
            if tick < self.until {
                return changed;
            }
            let hiding = if self.phase == Phase::Hiding { HIDE_SECONDS } else { 0 };
            self.phase = Phase::Play;
            self.until += ticks((self.seconds - hiding).into());
            self.winners.clear();
            changed = true;
        }
        // Do not accept a last instant tag after the bell.
        if tick >= self.until {
            self.finish(tick, false);
            return true;
        }
        if self.mode == Mode::Hide {
            return changed;
        }
        let before = self.immune.len();
        self.immune.retain(|_, expires| tick < *expires);
        changed |= self.immune.len() != before;
        for i in 0..self.chasers.len() {
            let from = self.chasers[i];
            let Some(to) = nearest(
                players,
                from,
                |a| {
                    self.players.contains(&a)
                        && !self.chasers.contains(&a)
                        && !self.frozen.contains_key(&a)
                        && !self.immune.contains_key(&a)
                },
                &mut visible,
            ) else {
                continue;
            };
            self.target = to;
            self.event = tick;
            if self.mode == Mode::Tag {
                self.chasers[i] = to;
                self.immune.insert(from, tick + IMMUNITY);
                return true;
            }
            // Someone already standing next to the runner must not undo
            // the freeze in the very step that awarded it.
            self.frozen.insert(to, tick + ticks(1.));
            if self.frozen.len() + self.chasers.len() == self.players.len() {
                self.finish(tick, true);
                return true;
            }
            changed = true;
        }
        if !self.frozen.is_empty() {
            for &from in &self.players {
                if self.chasers.contains(&from) || self.frozen.contains_key(&from) {
                    continue;
                }
                if let Some(to) =
                    nearest(players, from, |a| self.frozen.get(&a).is_some_and(|&at| tick >= at), &mut visible)
                {
                    self.target = to;
                    self.event = tick;
                    self.frozen.remove(&to);
                    self.immune.insert(to, tick + IMMUNITY);
                    changed = true;
                }
            }
        }
        changed
    }
}

// Only a plausible touch needs a physics query. A crowd transfers a single
// star to the nearest visible runner, never through a wall or to a bystander.
fn nearest(
    players: &[Player],
    from: i32,
    eligible: impl Fn(i32) -> bool,
    visible: &mut impl FnMut(i32, i32) -> bool,
) -> Option<i32> {
    let pos = players.iter().find(|p| p.actor == from)?.pos;
    players
        .iter()
        .filter_map(|p| {
            let d = pos.distance_squared(p.pos);
            (d <= TOUCH * TOUCH && eligible(p.actor) && visible(from, p.actor)).then_some((p.actor, d))
        })
        .min_by(|a, b| a.1.total_cmp(&b.1))
        .map(|(a, _)| a)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn guest(actor: i32, x: f32) -> Player {
        Player { actor, pos: Vector::X * x }
    }

    fn game(mode: &str, count: i32) -> (Party, Vec<Player>) {
        let mut g = Party::default();
        g.open(mode, 0, 0).unwrap();
        g.start((1..=count).collect(), 0, 4711).unwrap();
        let players = (1..=count).map(|a| guest(a, a as f32 * 4.)).collect();
        (g, players)
    }

    fn trio(mode: &str) -> (Party, [i32; 3]) {
        let (mut g, players) = game(mode, 3);
        assert!(g.tick(g.until, &players, |_, _| true));
        let mut order = g.players.clone();
        order.sort_by_key(|a| !g.chasers.contains(a));
        (g, order.try_into().unwrap())
    }

    #[test]
    fn signup_validation_is_atomic_and_the_host_can_edit_the_list() {
        let mut g = Party::default();
        assert!(g.open("x", 120, 0).is_err());
        assert!(g.open("tag", 121, 0).is_err());
        assert!(g.open("freeze", 59, 0).is_err());
        assert!(g.open("hide", 119, 0).is_err());
        assert_eq!(g.snapshot(), Value::Null);
        g.open("tag", 30, 0).unwrap();
        assert!(g.open("hide", 240, 0).is_err());
        for a in 1..=16 {
            g.join(a, true).unwrap();
        }
        assert!(g.join(17, true).is_err());
        g.join(1, true).unwrap();
        g.join(1, false).unwrap();
        assert!(!g.active(2));
        assert!(g.tick(1, &[guest(2, 0.)], |_, _| true));
        for invalid in [vec![1, 2], vec![1, 2, 2], vec![-1, 2, 3], (1..=17).collect()] {
            assert!(g.start(invalid, 1, 1).is_err());
            assert_eq!(g.players(), &[2]);
        }
        g.start(vec![1, 2, 3], 1, 1).unwrap();
        assert!(g.join(4, true).is_err());
        assert!(g.active(1) && g.blocked(1) && !g.blocked(4));
        g.stop();
        assert!(g.snapshot().is_null() && !g.blocked(1) && !g.active(1));
    }

    #[test]
    fn hiding_time_is_part_of_the_limit_and_the_last_hider_wins_at_the_bell() {
        let (mut g, players) = game("hide", 3);
        let seeker = g.chasers[0];
        let hiders: Vec<_> = g.players.iter().copied().filter(|&a| a != seeker).collect();
        let (a, b) = (hiders[0], hiders[1]);
        assert_eq!(g.until, ticks(30.));
        assert!(g.blocked(seeker) && !g.blocked(a) && !g.pond());
        assert!(g.catch(seeker, a, 1).is_err());
        assert!(g.tick(ticks(30.), &players, |_, _| true));
        assert_eq!(g.until, ticks(240.));
        assert!(!g.blocked(seeker) && !g.boost(seeker));
        assert!(g.catch(a, b, ticks(31.)).is_err());
        assert!(g.catch(seeker, 42, ticks(31.)).is_err());
        g.catch(seeker, a, ticks(31.)).unwrap();
        assert!(g.catch(seeker, a, ticks(32.)).is_err());
        assert!(g.catch(a, b, g.until).is_err());
        assert!(g.tick(g.until, &players, |_, _| true));
        assert_eq!(g.phase(), "over");
        assert_eq!(g.awards(), vec![(b, 5)]);
        assert!(!g.tick(g.until + 1, &players, |_, _| true));
        assert!(g.awards().is_empty());
        g.open("freeze", 60, g.until).unwrap();
        assert!(g.players().is_empty() && g.chasers.is_empty());
    }

    #[test]
    fn converted_helpers_can_finish_a_sweep_but_only_original_seekers_score() {
        let (mut g, players) = game("hide", 9);
        let original = g.chasers.clone();
        assert_eq!(original.len(), 2);
        g.tick(g.until, &players, |_, _| true);
        let mut seeker = original[0];
        for actor in (1..=9).filter(|a| !original.contains(a)) {
            g.catch(seeker, actor, ticks(40.) + actor as u64).unwrap();
            seeker = actor;
        }
        assert_eq!(g.phase(), "over");
        assert_eq!(g.winners, original);
        assert_eq!(g.awards(), vec![(original[0], 5), (original[1], 5)]);
    }

    #[test]
    fn classic_tag_checks_sight_distance_membership_and_three_second_immunity() {
        let (mut g, [it, a, b]) = trio("tag");
        let near = [guest(it, 0.), guest(a, 0.9), guest(b, 1.2), guest(99, 0.3)];
        assert!(g.boost(it) && !g.boost(a));
        assert!(!g.tick(200, &near, |_, _| false));
        assert!(g.tick(201, &near, |_, _| true));
        assert_eq!(g.snapshot()["immune"], json!([it]));
        assert_eq!(g.target, a);
        assert!(g.boost(a) && !g.boost(it));
        let pair = [guest(it, 0.), guest(a, 0.9), guest(b, 4.)];
        assert!(!g.tick(201 + IMMUNITY - 1, &pair, |_, _| true));
        assert!(g.tick(201 + IMMUNITY, &pair, |_, _| true));
        assert_eq!(g.chasers, vec![it]);
        assert!(g.tick(201 + 2 * IMMUNITY, &pair, |_, _| false));
        assert!(g.immune.is_empty());
    }

    #[test]
    fn classic_rounds_award_each_survivor_and_rank_tied_match_winners() {
        let (mut g, players) = game("tag", 4);
        let mut totals = [0; 5];
        for round in 1..=3 {
            assert_eq!(g.round, round);
            assert_eq!(g.phase(), "break");
            let it = g.chasers[0];
            assert!(!g.losses.contains(&it));
            let start = g.until;
            g.tick(start, &players, |_, _| true);
            assert_eq!(g.until, start + ticks(60.));
            // Even point-blank contact on the deadline doesn't transfer the star.
            let crowd: Vec<_> = (1..=4).map(|a| guest(a, 0.)).collect();
            g.tick(g.until, &crowd, |_, _| true);
            assert_eq!(g.snapshot()["loser"], it);
            for (actor, points) in g.awards() {
                assert_ne!(actor, it);
                totals[actor as usize] += points;
            }
        }
        assert_eq!(g.phase(), "over");
        assert_eq!(g.winners.len(), 1);
        assert_eq!(totals[g.winners[0] as usize], 6);
        totals.sort();
        assert_eq!(totals, [0, 4, 4, 4, 6]);

        // Three distinct losers with three players tie for first.
        let (mut g, players) = game("tag", 3);
        for _ in 0..3 {
            g.tick(g.until, &players, |_, _| true);
            g.tick(g.until, &players, |_, _| true);
        }
        assert_eq!(g.winners, vec![1, 2, 3]);
    }

    #[test]
    fn freeze_rescue_needs_touch_and_sight_then_protects_the_runner() {
        let (mut g, [it, a, b]) = trio("freeze");
        let line = [guest(it, 0.), guest(a, 1.), guest(b, 2.)];
        assert!(g.tick(200, &line, |_, _| true) && g.blocked(a));
        assert!(!g.tick(249, &line, |_, _| true));
        assert!(!g.tick(250, &line, |from, _| from != b));
        assert!(g.tick(251, &line, |_, _| true) && !g.blocked(a));
        assert!(!g.tick(251 + IMMUNITY - 1, &line, |_, _| true));
        assert!(g.tick(251 + IMMUNITY, &line, |_, _| true) && g.blocked(a));
        g.tick(g.until, &line, |_, _| true);
        assert!(!g.blocked(a) && !g.boost(it));
        assert_eq!(g.winners, vec![a, b]);
        assert_eq!(g.awards(), vec![(a, 5), (b, 5)]);
    }

    #[test]
    fn freeze_sweep_releases_everyone_immediately() {
        let (mut g, [it, a, b]) = trio("freeze");
        let crowd = [guest(it, 0.), guest(a, 0.5), guest(b, -0.9)];
        g.tick(200, &crowd, |_, _| true);
        assert!(g.blocked(a));
        g.tick(201, &crowd, |_, _| true);
        assert!(!g.running() && !g.blocked(a) && !g.blocked(b));
        assert_eq!(g.awards(), vec![(it, 5)]);
    }

    #[test]
    fn large_freeze_game_assigns_four_distinct_chasers_and_respects_walls() {
        let (mut g, mut players) = game("freeze", 30);
        let mut chasers = g.chasers.clone();
        chasers.sort();
        chasers.dedup();
        assert_eq!(chasers.len(), 4);
        let runners: Vec<_> = g.players.iter().copied().filter(|a| !chasers.contains(a)).take(4).collect();
        for (&it, &runner) in chasers.iter().zip(&runners) {
            players[runner as usize - 1].pos = players[it as usize - 1].pos + Vector::X;
        }
        g.tick(g.until, &players, |_, to| to != runners[0]);
        assert!(!g.blocked(runners[0]));
        assert_eq!(g.frozen.len(), 3);
        assert!(g.tick(ticks(4.), &players, |_, _| true));
        assert_eq!(g.frozen.len(), 4);
        g.stop();
        assert!(runners.into_iter().all(|a| !g.blocked(a)));
    }

    #[test]
    fn departures_replace_a_missing_chaser_and_never_award_a_walkover() {
        let (mut g, [_, a, b]) = trio("tag");
        assert!(g.tick(200, &[guest(a, 0.), guest(b, 5.)], |_, _| true));
        assert!(g.boost(a) ^ g.boost(b));
        g.tick(201, &[guest(a, 0.)], |_, _| true);
        assert!(!g.running() && g.awards().is_empty());
        let (mut g, [it, a, b]) = trio("freeze");
        g.tick(200, &[guest(it, 0.), guest(a, 1.), guest(b, 5.)], |_, _| true);
        assert!(g.blocked(a));
        g.tick(201, &[guest(it, 0.), guest(a, 1.)], |_, _| true);
        assert!(!g.running() && !g.blocked(a) && g.awards().is_empty());
    }
}
