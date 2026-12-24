// «+30 с», «+1 мин», «+3 мин» (owner: «ведущий должен иметь возможность добавлять время в квест-комнатах»). Included
// into quest.rs. The host adds time to a room that is being played: `{"do":"time","room":id,"seconds":30|60|180,
// "press":n,"begun":tick}`.
//
// CLOCK: the run keeps its level's own `limit` and counts what was added beside it (`Run::added`); the room ends when
// elapsed + penalty >= limit + added. The snapshot's `limit` is the two together and `started` is moved by it, so every
// older client counts down right too; `added` says how much of it the host gave (a client's notice comes from its growth).
// The hint that shows by itself, the relay's window, the ice on the scales, the safe's wheel, the mail's station clock and
// orders run from the room's own start or stage and do not move: the team gets more time, not another puzzle. The night
// run ends with the train's return; with added time the train stands at the platform with the lock open until the
// clock runs out (quest.rs, the voyage's judge).
//
// POINTS: the speed bonus is reckoned from the level's own limit (quest_score.rs gets `limit`, never `added`): the points
// for a solve at a given moment are what they would have been without the added time, and past the level's limit there
// is no speed bonus. RECORDS keep the seconds really played.
//
// A press names itself (`press`, as for coins): sent twice it adds once. It also names the run it was meant for
// (`begun`): one that arrives late never lengthens the next team's run.

/// What one press may add, in seconds.
pub(crate) const TIME_STEPS: [u32; 3] = [30, 60, 180];
/// The most the host may add to one run, in seconds.
pub(crate) const TIME_MOST: u32 = 600;

impl Run {
    /// All the seconds this run has: its level's and the host's.
    fn allowed(&self) -> u32 {
        self.limit + self.added
    }
}
impl Room {
    /// The host adds time to a running room (the caller has checked the role).
    fn quest_add_time(&mut self, actor: i32, room: &str, seconds: u32, press: u32, begun: Option<u64>) -> Result<()> {
        let index = self.quest_room(room)?;
        // A double click's second half, or the transport repeating a command: served already, whatever came since.
        if self.quest.time_presses.contains(&(actor, press)) {
            return Ok(());
        }
        if !TIME_STEPS.contains(&seconds) {
            return Err("invalid_time".into());
        }
        let tick = self.tick;
        let run = self.quest.runs[index].as_mut().ok_or("room_idle")?;
        if run.ended.is_some() || begun.is_some_and(|b| b != run.started) {
            return Err("room_ended".into());
        }
        if run.added + seconds > TIME_MOST {
            return Err("time_most".into());
        }
        // Accepted means saved. Fines not yet judged can have taken more than this press gives: then the room is over.
        let used = (tick.saturating_sub(run.started) / TICK_HZ as u64) as u32 + run.penalty;
        if used + 1 >= run.allowed() + seconds {
            return Err("room_ended".into());
        }
        run.added += seconds;
        eprintln!("quest time: host {actor} +{seconds} s to {room} ({} added, {} left)", run.added, run.allowed().saturating_sub(used));
        self.quest.time_presses.push_back((actor, press));
        if self.quest.time_presses.len() > 64 {
            self.quest.time_presses.pop_front();
        }
        self.revision += 1;
        Ok(())
    }
}
