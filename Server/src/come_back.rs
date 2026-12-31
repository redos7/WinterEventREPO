// Coming back after a lost connection (the mod's NativeComeback.cs, the adapter's welcome_back).
//
// For half a minute the player still stands here on the dead connection: then the adapter only puts the new connection under
// them, and nothing of this file runs. After that, or after a restart of the server, they are gone from the room, and this is
// what brings the same person back: a record made when the adapter says that they were LOST (not when they go themselves, and
// not when a host sends them away), kept under the secret their game was given at joining. The name alone opens nothing here;
// what a name brings back by itself (team, points, coins, title, stars, gifts, a sentence) it brings back as ever.

/// How long the place is theirs, how long the role; and how long a quest room waits for the last of its team.
const LOST_PLACE: f64 = 180.;
const LOST_KEPT: f64 = 600.;
const LOST_QUEST: f64 = 75.;

/// Sentences outlast a restart of the server for so many seconds of real time.
const JAIL_KEPT: u64 = 2 * 3600;
#[derive(Serialize, Deserialize, Clone, Debug, Default)]
pub struct SavedJail {
    /// When it was written, in seconds of the world outside; `until` is the time still to serve.
    at: u64,
    who: BTreeMap<String, Sentence>,
    /// How strict the guard has become this evening (prison_escape.rs, Escape::alarm).
    #[serde(default)]
    alarm: u8,
}
impl SavedJail {
    pub(crate) fn is_empty(&self) -> bool {
        self.who.is_empty() && self.alarm == 0
    }
}
fn unix_now() -> u64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs())
}

#[derive(Serialize, Deserialize, Clone, Debug, Default)]
pub struct Lost {
    back: String,
    name: String,
    /// Ticks since they were lost, in a save; in the room `at` counts.
    #[serde(default)]
    ago: u64,
    #[serde(skip)]
    at: u64,
    #[serde(default)]
    role: StageRole,
    /// A bartender. Never said in `role`: a world from before the bar does not know that word and would refuse the whole side file, bags,
    /// sentences and progress with it. It takes him for a guest.
    #[serde(default, skip_serializing_if = "is_false")]
    bartender: bool,
    #[serde(default)]
    costume: u8,
    #[serde(default)]
    colors: String,
    /// On ordinary ground of the estate, from the map's origin; none: the arrivals.
    #[serde(default)]
    place: Option<[f32; 3]>,
    #[serde(default)]
    seat: Option<usize>,
    /// A seat of the bar, by itself: a world from before it drops the whole record of whoever sat on a seat it does not know,
    /// and passes over this.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    bar_seat: Option<usize>,
    /// The role's switches: operator unseen or flying, DJ at the desk, the operator's picture on the screen.
    #[serde(default)]
    hidden: bool,
    #[serde(default)]
    flying: bool,
    #[serde(default)]
    desk: bool,
    #[serde(default)]
    shown: bool,
    // What a restart ends anyway: the quest room (and which run of it), the song asked for.
    #[serde(skip)]
    actor: i32,
    #[serde(skip)]
    run: Option<(usize, u64)>,
    #[serde(skip)]
    song: Option<(u32, bool)>,
}

impl Room {
    fn lost_record(&self, actor: i32) -> Option<Lost> {
        let p = self.players.get(&actor)?;
        if p.back.is_empty() || p.removed {
            return None;
        }
        let run = p.wing.filter(|_| p.role.visit.is_none()).and_then(|i| self.quest.runs.get(i)?.as_ref().map(|r| (i, r.started)));
        let away = p.role.flying || p.role.at_desk || p.role.visit.is_some();
        let at = if away { p.role.return_position } else { Some(self.physics.bodies[p.body].translation()) };
        // Not a carriage, the mine, the library and the places like it, the air: from there one comes back to the hall.
        let ground = !p.mine && !p.in_doorway() && !p.high && !p.gliding && !self.activities.riding(&actor) && (away || p.wing.is_none() || run.is_some());
        let place = at.filter(|at| ground && at.is_finite() && (run.is_some() || !self.beyond(*at)));
        Some(Lost {
            back: p.back.clone(),
            name: p.name.clone(),
            at: self.tick,
            role: if p.role.kind == StageRole::Bartender { StageRole::Guest } else { p.role.kind },
            bartender: p.role.kind == StageRole::Bartender,
            costume: p.costume,
            colors: p.colors.clone(),
            place: place.map(|at| (at - Vector::from_array(self.map.origin)).to_array()),
            seat: p.seat.filter(|s| *s < SEATS_BEFORE_BAR),
            bar_seat: p.seat.filter(|s| *s >= SEATS_BEFORE_BAR),
            hidden: p.role.hidden,
            flying: p.role.flying,
            desk: p.role.at_desk,
            shown: self.broadcast == actor,
            actor,
            run,
            song: self.karaoke.asks.iter().find(|a| a.actor == actor).map(|a| (a.song, a.admitted)),
            ..Default::default()
        })
    }
    /// Their connection is gone, and they did not say goodbye.
    pub fn leave_lost(&mut self, actor: i32) -> Result<()> {
        let record = self.lost_record(actor);
        // In the minute of an escape he is caught, but nobody sits longer for a bad line: unless somebody had him already.
        let touched = self.jail.caught(actor);
        if self.escape_ends(actor) && touched {
            self.jail_adds(actor, CAUGHT_YARD);
        }
        self.leave(actor)?;
        self.lost.retain(|l| self.tick < l.at + crate::ticks(LOST_KEPT) as u64);
        if let Some(record) = record {
            self.lost.retain(|l| l.back != record.back);
            // (The room holds sixty: many more than that in ten minutes is somebody's faulty line.)
            if self.lost.len() >= 256 {
                self.lost.remove(0);
            }
            self.lost.push(record);
        }
        Ok(())
    }
    /// A quest room whose people were all lost a moment ago waits for them; its clock does not.
    fn lost_awaited(&self, index: usize) -> bool {
        let Some(run) = self.quest.runs[index].as_ref() else { return false };
        self.lost.iter().any(|l| l.run == Some((index, run.started)) && self.tick < l.at + crate::ticks(LOST_QUEST) as u64)
    }
    /// `back`: the secret for this connection, new each time. `was`: the one its game was given before it was lost.
    /// True if they are who they were again.
    pub fn join_back(&mut self, actor: i32, name: String, back: Option<String>, was: Option<String>) -> Result<bool> {
        let was = was.filter(|w| w.len() >= 32);
        // (The adapter swaps connections under a player who is still here. Should one be here all the same: never two of them.)
        if let Some(old) = was.as_ref().and_then(|w| self.players.iter().find(|(a, p)| **a != actor && p.back == *w).map(|(a, _)| *a)) {
            self.leave_lost(old)?;
        }
        self.join(actor, name)?;
        let p = self.players.get_mut(&actor).unwrap();
        p.back = back.filter(|b| b.len() >= 32).unwrap_or_default();
        let name = p.name.clone();
        let Some(at) = was.and_then(|w| self.lost.iter().position(|l| l.back == w && l.name == name)) else { return Ok(false) };
        let record = self.lost.remove(at);
        if self.tick >= record.at + crate::ticks(LOST_KEPT) as u64 {
            return Ok(false);
        }
        self.lost_restore(actor, record);
        Ok(true)
    }
    /// Nobody stands in it. (Bodies are 0.4 m across: a friend beside them is no reason to send them to the arrivals.)
    fn lost_clear(&self, actor: i32, at: Vector) -> bool {
        self.players.iter().all(|(id, p)| {
            let d = self.physics.bodies[p.body].translation() - at;
            *id == actor || d.x * d.x + d.z * d.z >= 0.44 * 0.44 || d.y.abs() > 2.
        })
    }
    fn lost_restore(&mut self, actor: i32, mut l: Lost) {
        // (Two others may have taken over the bar meanwhile.)
        if l.bartender && l.role == StageRole::Guest && bar_on() && self.bartenders() < BARTENDERS { l.role = StageRole::Bartender; }
        let p = self.players.get_mut(&actor).unwrap();
        p.role = StageRoleState { kind: l.role, hidden: l.hidden && l.role == StageRole::Operator, ..Default::default() };
        if costume_allowed(l.costume, l.role) {
            p.costume = l.costume;
        }
        p.colors = l.colors;
        self.revision += 1;
        if let Some((song, admitted)) = l.song {
            if self.karaoke_song(song).is_ok() && self.karaoke.asks.len() < KARAOKE_ASKS && self.karaoke.asks.iter().all(|a| a.actor != actor) {
                self.karaoke.asks.push(KaraokeAsk { actor, name: l.name.clone(), song, admitted });
            }
        }
        // A sentence goes before every place (join has given it back, by the name).
        if self.is_jailed(actor) || self.tick >= l.at + crate::ticks(LOST_PLACE) as u64 {
            return;
        }
        let place = l.place.map(|at| Vector::from_array(at) + Vector::from_array(self.map.origin));
        // Back among their team, if the same run is still going. (The same number as before, as a rule: the adapter asks for it.)
        if let Some((index, started)) = l.run {
            let (free, spawn) = (!self.players.contains_key(&l.actor) || l.actor == actor, place.unwrap_or_default());
            if let Some(run) = self.quest.runs[index].as_mut().filter(|r| r.started == started && r.ended.is_none()) {
                if free && !run.slots.contains(&actor) {
                    run.slots.iter_mut().filter(|s| **s == l.actor).for_each(|s| *s = actor);
                }
                if run.slots.contains(&actor) && place.is_some() {
                    self.warp(actor, spawn, Some(index));
                }
            }
            return;
        }
        let Some(place) = place.filter(|at| self.lost_clear(actor, *at) && !self.beyond(*at)) else { return };
        self.warp(actor, place + Vector::Y * 0.02, None);
        if let Some(seat) = l.seat.or(l.bar_seat) {
            let _ = self.action(actor, Action::Sit { seat });
        }
        // What the role was doing goes on, where nobody else does it by now.
        if l.desk && l.role == StageRole::Dj || l.flying && l.role == StageRole::Operator {
            let _ = if l.desk { self.role_primary(actor) } else { self.role_flight(actor) };
        }
        if l.shown && l.role == StageRole::Operator && self.broadcast == 0 {
            let _ = self.role_broadcast(actor);
        }
    }
    /// For the save: everybody here and everybody lost, as if the server went down now.
    pub(crate) fn lost_saved(&self) -> Vec<Lost> {
        let mut all: Vec<Lost> = self.players.keys().filter_map(|a| self.lost_record(*a)).collect();
        all.extend(self.lost.iter().cloned());
        all.retain(|l| self.tick < l.at + crate::ticks(LOST_KEPT) as u64);
        all.iter_mut().for_each(|l| l.ago = (self.tick - l.at).max(1));
        all
    }
    /// Whoever is in prison, here or away, for the case that the server goes down now: under the name, as the prison itself keeps those
    /// who have left, however long they are away and whichever way they come back in.
    pub(crate) fn jail_saved(&self) -> SavedJail {
        let mut who = self.jail.away.clone();
        for (actor, s) in &self.jail.inside {
            let Some(p) = self.players.get(actor) else { continue };
            // (Outside, in the minute of an escape, it stands still: what is left of it is with the escape.)
            let until = self.jail.escape.run.as_ref().and_then(|r| r.who.get(actor)).map_or(s.until.saturating_sub(self.tick), |r| r.left);
            let left = Sentence { until, ..*s };
            let longest = who.entry(kick_key(&p.name)).or_insert(left);
            if longest.until < left.until {
                *longest = left;
            }
        }
        SavedJail { at: unix_now(), who, alarm: self.jail.escape.alarm }
    }
    pub(crate) fn jail_load(&mut self, saved: SavedJail) {
        // An evening's save opens the next evening too: nobody comes to prison for last week's sentence.
        if saved.at.abs_diff(unix_now()) > JAIL_KEPT {
            return;
        }
        self.jail.escape.alarm = saved.alarm.min(40);
        let most = longest_sentence();
        self.jail.away = saved.who.into_iter().filter(|(name, s)| name.len() <= 192 && s.until > 0 && s.until <= most && s.total <= most && s.cut <= s.total).take(64).collect();
    }
    pub(crate) fn lost_load(&mut self, saved: Vec<Lost>) {
        let seats = self.seats.len();
        // (Whoever sat or stood in the bar when it was there comes back without that seat and place if it is switched off now, and is otherwise who they were.)
        let known = |mut l: Lost| { if !bar_on() { l.bar_seat = None; l.place = l.place.filter(|p| !bar_ground(Vector::new(p[0], p[1] - 0.85, p[2]))); } l };
        self.lost = saved.into_iter().take(512).map(known).filter(|l| l.back.len() >= 32 && l.back.len() <= 64 && l.name.len() <= 192 && l.colors.len() <= 64
            && l.ago < crate::ticks(LOST_KEPT) as u64 && l.place.is_none_or(|p| p.iter().all(|v| v.is_finite())) && l.seat.or(l.bar_seat).is_none_or(|s| s < seats)).collect();
        // A record may be older than the room: the count runs on from what it had.
        for l in &mut self.lost {
            l.at = self.tick.saturating_sub(l.ago);
        }
    }
}
