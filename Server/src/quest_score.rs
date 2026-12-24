// What a room pays, the room records, and the beat a room plays out before its team goes back to the hall
// (2.25). Included into quest.rs: every puzzle type is scored, recorded and ended the same way, through
// `quest_finish`; a room's own code never awards, warps or ends anything.
//
// POINTS for a solved room, to every member of the team:
//     points = round(level × (ROOM_BASE + speed + clean))
//     speed  = +2 when at least two thirds of the run's time is left at the solve, +1 at a third (the time
//              left is the run's own limit at its level, less the seconds taken and hard's fines)
//     clean  = +2 for a run without a mistake
//     level  = easy ×0.6, normal ×1, hard ×1.5 (rounded half up)
// so finishing is most of it (6 of at most 10 at normal), a fast clean run is worth two thirds more, and
// nothing is ever taken away: easy 4–6, normal 6–10, hard 9–15. A room out of time or skipped pays nothing.
// A find in the hunt pays HUNT_POINTS (5): a room is worth more than a walk.
//
// RECORDS: per room id, the best solve of the evening and of all time. Better = at a harder level, then
// faster, then with fewer mistakes. The evening's go with a reset; the all-time ones stay with the room's
// saved progress.

/// What finishing a room pays at normal before the bonuses.
const ROOM_BASE: i32 = 6;
/// The bonus for time left: (share of the time left at least, points).
const SPEED_BONUS: [(u32, i32); 2] = [(2, 2), (1, 1)];
/// The bonus for a run without a mistake.
const CLEAN_BONUS: i32 = 2;
/// Seconds a team stays in its room after the end, seeing the room's payoff (solved) or the fail (otherwise).
const PAYOFF_SOLVED: f64 = 3.5;
const PAYOFF_FAILED: f64 = 2.;
/// The midnight goal the host may set (solved rooms in all), and the default (as before 2.25).
const GOAL_RANGE: std::ops::RangeInclusive<u8> = 1..=60;

impl Difficulty {
    /// Tenths: the level multiplies what a room pays.
    fn tenths(self) -> i32 {
        match self {
            Difficulty::Easy => 6,
            Difficulty::Normal => 10,
            Difficulty::Hard => 15,
        }
    }
    /// For records: a harder level beats any time at an easier one.
    fn rank(self) -> u8 {
        match self {
            Difficulty::Easy => 0,
            Difficulty::Normal => 1,
            Difficulty::Hard => 2,
        }
    }
}
/// What a solved room pays each member: (points, speed bonus, clean bonus), the bonuses before the level.
/// `limit` is the run's time at its level, `used` the seconds taken plus hard's fines.
pub(crate) fn room_points(level: Difficulty, limit: u32, used: u32, mistakes: u32) -> (i32, i32, i32) {
    let left = limit.saturating_sub(used);
    let speed = SPEED_BONUS.iter().find(|(thirds, _)| left * 3 >= limit * thirds).map_or(0, |(_, p)| *p);
    let clean = if mistakes == 0 { CLEAN_BONUS } else { 0 };
    let raw = ROOM_BASE + speed + clean;
    ((raw * level.tenths() + 5) / 10, speed, clean)
}
/// The midnight goal suggested for this many teams: four solved rooms a team, at least six.
pub(crate) fn goal_suggested(teams: usize) -> u8 {
    (teams * 4).clamp(6, *GOAL_RANGE.end() as usize) as u8
}
/// A room's best solve.
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
#[serde(deny_unknown_fields)]
pub(crate) struct RoomRecord {
    room: String,
    team: u8,
    /// The team's name when it set the record (empty: it had none; clients say «Команда N»).
    name: String,
    seconds: u32,
    mistakes: u32,
    #[serde(default, skip_serializing_if = "Difficulty::is_normal")]
    level: Difficulty,
}
impl RoomRecord {
    fn beats(&self, other: &RoomRecord) -> bool {
        (std::cmp::Reverse(self.level.rank()), self.seconds, self.mistakes) < (std::cmp::Reverse(other.level.rank()), other.seconds, other.mistakes)
    }
    fn public(&self) -> Value {
        json!({"team":self.team,"name":self.name,"seconds":self.seconds,"mistakes":self.mistakes,"level":self.level.name()})
    }
    fn valid(&self) -> bool {
        self.room.len() <= 32 && self.name.chars().count() <= 24 && (self.team as usize) <= MAX_TEAMS
    }
}
/// How a run ended, while its team still stands in the room for the beat.
#[derive(Clone, Copy)]
struct Ended {
    team: u8,
    outcome: Outcome,
    /// The tick it ended at (the clock stops there) and the tick the team goes back.
    at: u64,
    until: u64,
    points: i32,
    speed: i32,
    clean: i32,
    /// The run set the room's record of the evening (and `alltime`: of all time).
    record: bool,
    alltime: bool,
}
impl Room {
    /// The one way a run ends. The result and the points are booked at once; the team stays in the room for
    /// the beat (solved: the payoff; out of time or stranded: the fail) unless the host skipped it.
    fn quest_finish(&mut self, index: usize, outcome: Outcome) {
        let tick = self.tick;
        let Some(run) = self.quest.runs[index].as_ref() else { return };
        if run.ended.is_some() {
            // Already in its beat: the host's skip, a reset or an empty team cut it short.
            if outcome == Outcome::Skipped {
                self.quest_release(index);
            }
            return;
        }
        let Some(def) = self.map.quest.as_ref().map(|q| &q.rooms[index]) else { return };
        let room = def.id.clone();
        let title = def.title.clone();
        // `limit` is the level's own: time the host added earns nothing (quest_time.rs).
        let (team, level, mistakes, limit, penalty, started, added) = (run.team, run.level, run.mistakes, run.limit, run.penalty, run.started, run.added);
        let seconds = (tick.saturating_sub(started) / TICK_HZ as u64) as u32;
        let (team, outcome) = self.curling_book_rival(index, team, outcome);
        self.quest.results.push(QuestResult { team, room: index, outcome, seconds, mistakes, level, points: 0, added });
        if self.quest.results.len() > 128 {
            let expired = self.quest.results.len() - 128;
            self.quest.result_offset += expired;
            self.quest.results.drain(..expired);
        }
        let mut ended = Ended { team, outcome, at: tick, until: tick, points: 0, speed: 0, clean: 0, record: false, alltime: false };
        if outcome == Outcome::Solved {
            let (points, speed, clean) = room_points(level, limit, seconds + penalty, mistakes);
            (ended.points, ended.speed, ended.clean) = (points, speed, clean);
            if let Some(last) = self.quest.results.last_mut() {
                last.points = points;
            }
            let by = self.team_name(team);
            for who in self.quest.members(team) {
                self.quest_award(who, points, false, PointSource::new("quest", title.clone(), by.clone()));
            }
            let record = RoomRecord { room: room.clone(), team, name: self.quest.names[team as usize - 1].clone(), seconds, mistakes, level };
            ended.record = self.quest.records.get(&room).is_none_or(|r| record.beats(r));
            ended.alltime = self.quest.alltime.get(&room).is_none_or(|r| record.beats(r));
            if ended.record {
                self.quest.records.insert(room.clone(), record.clone());
            }
            if ended.alltime {
                self.quest.alltime.insert(room, record);
            }
            self.quest.solved = (self.quest.solved + 1).min(9999);
            if self.quest.solved >= self.quest.goal as u32 && self.quest.struck == 0 {
                self.quest_strike();
            }
        }
        let beat = match outcome {
            Outcome::Solved => PAYOFF_SOLVED,
            Outcome::Timeout => PAYOFF_FAILED,
            Outcome::Skipped => 0.,
        };
        ended.until = tick + crate::ticks(beat);
        self.revision += 1;
        if beat == 0. {
            self.quest_release(index);
        } else if let Some(run) = self.quest.runs[index].as_mut() {
            run.ended = Some(ended);
        }
    }
    /// The beat is over (or there is none): the room is free and the team is back in the hall.
    fn quest_release(&mut self, index: usize) {
        let Some(run) = self.quest.runs[index].take() else { return };
        let aboard = self.map.quest.as_ref().is_some_and(|q| matches!(q.rooms[index].puzzle, PuzzleDef::Voyage { .. }));
        // (2.25: both sides of a curling match.)
        let rival = match &run.state { PuzzleState::Curling(c) => c.rival, _ => 0 };
        for who in self.quest.members(run.team).into_iter().chain(if rival != 0 { self.quest.members(rival) } else { Vec::new() }) {
            if self.players.get(&who).is_some_and(|p| p.wing == Some(index)) || (aboard && self.activities.berths.contains(&who)) {
                self.quest_to_hall(who);
            }
        }
        self.revision += 1;
    }
    /// The clock on the old clients' face: twelve at midnight, the share of the goal before it.
    fn quest_clock(&self) -> u8 {
        if self.quest.struck != 0 {
            QUEST_GOAL
        } else {
            ((self.quest.solved as u64 * QUEST_GOAL as u64) / self.quest.goal.max(1) as u64).min(QUEST_GOAL as u64 - 1) as u8
        }
    }
    /// The host sets how many solved rooms strike midnight. Set at or under what is already solved, it strikes now.
    fn quest_goal(&mut self, rooms: u8) -> Result<()> {
        if !GOAL_RANGE.contains(&rooms) {
            return Err("invalid_goal".into());
        }
        self.quest.goal = rooms;
        if self.quest.solved >= rooms as u32 && self.quest.struck == 0 {
            self.quest_strike();
        }
        Ok(())
    }
}
/// The beat as clients see it, on the room it plays in.
fn ended_public(e: &Ended, tick: u64, seconds: u32, mistakes: u32) -> Value {
    json!({
        "team": e.team, "outcome": match e.outcome { Outcome::Solved => "solved", Outcome::Timeout => "timeout", Outcome::Skipped => "skipped" },
        "points": e.points, "speed": e.speed, "clean": e.clean, "seconds": seconds, "mistakes": mistakes,
        "record": e.record, "alltime": e.alltime, "left": e.until.saturating_sub(tick), "length": e.until - e.at,
    })
}
#[cfg(test)]
mod score_regression {
    use super::*;
    #[test]
    fn the_formula_and_the_owners_three_examples() {
        // The bridge at normal in 1:30 of 7:00, no mistake: 6 + 2 + 2.
        assert_eq!(room_points(Difficulty::Normal, 420, 90, 0), (10, 2, 2));
        // The chest on hard (4:30) in 3:10 with one mistake (+10 s fine): 70 s left is under a third: 6 × 1.5.
        assert_eq!(room_points(Difficulty::Hard, 270, 200, 1), (9, 0, 0));
        // The telegraph on easy (7:30) in 2:00 with two mistakes: (6 + 2) × 0.6 = 4.8.
        assert_eq!(room_points(Difficulty::Easy, 450, 120, 2), (5, 2, 0));
        // Bounds: never under the level's base, never over its most, out of time is zero left.
        for (level, least, most) in [(Difficulty::Easy, 4, 6), (Difficulty::Normal, 6, 10), (Difficulty::Hard, 9, 15)] {
            assert_eq!(room_points(level, 300, 400, 9).0, least);
            assert_eq!(room_points(level, 300, 0, 0).0, most);
        }
        // The thresholds: exactly two thirds left is +2, exactly one third +1.
        assert_eq!(room_points(Difficulty::Normal, 300, 100, 1).1, 2);
        assert_eq!(room_points(Difficulty::Normal, 300, 101, 1).1, 1);
        assert_eq!(room_points(Difficulty::Normal, 300, 200, 1).1, 1);
        assert_eq!(room_points(Difficulty::Normal, 300, 201, 1).1, 0);
    }
    #[test]
    fn a_harder_level_beats_a_faster_easier_one() {
        let r = |level, seconds, mistakes| RoomRecord { room: "x".into(), team: 1, name: String::new(), seconds, mistakes, level };
        assert!(r(Difficulty::Hard, 300, 3).beats(&r(Difficulty::Normal, 20, 0)));
        assert!(r(Difficulty::Normal, 20, 0).beats(&r(Difficulty::Normal, 21, 0)));
        assert!(r(Difficulty::Normal, 20, 0).beats(&r(Difficulty::Normal, 20, 1)));
        assert!(!r(Difficulty::Normal, 20, 1).beats(&r(Difficulty::Normal, 20, 1)), "a tie keeps the first");
        assert_eq!((goal_suggested(0), goal_suggested(3), goal_suggested(8)), (6, 12, 32));
    }
}
