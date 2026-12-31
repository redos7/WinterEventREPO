// The evening on the device in the hand (hold Tab): a poll of the host's, one star a guest, a call to come over.
//
// `{"do":"evening","e":{"op":…}}` inside the quest command (the installed adapter forwards only the actions it knows).
//
// What everybody is told: `evening` = {able, poll, calls, stars}. The poll's totals, never whose they are; how many stars
// were given, never to whom, until the host announces. A guest's own answer and star are known to their own client alone
// (it sent them). Votes and stars are no `revision`: the adapter's once-a-second state carries the numbers.
//
// Whose vote and whose star it is goes as with the titles: by connection while somebody is in the room, by name while they
// are away. Stars and the open poll are kept in the ledger's side file (`evening`), which an older world ignores and drops.
//
// Nobody learns from an answer what they may not know: a call to an operator out of sight, or from one, is answered as any
// other and goes nowhere, and one to somebody in a secret place comes back as any other. The caller's OWN place is no secret to
// them: from where no friend could be led to, a call is refused with the reason (`call_from:…`), nobody hears of it and no
// wait begins. So the place a call comes from is always public: one of a few words, else "outside".

const ASK_TEXT: usize = 120;
const ASK_ANSWER: usize = 32;
const ASK_SECONDS: std::ops::RangeInclusive<u32> = 15..=600;
/// How long the result of a poll stays on the device.
const ASK_KEPT: f64 = 600.;
const CALL_EVERY: f64 = 20.;
const CALL_ALL_EVERY: f64 = 120.;
const CALL_PAIR: f64 = 60.;
const CALL_HEARD: usize = 4;
const CALL_KEPT: f64 = 60.;
const MUTES: usize = 64;

#[derive(Deserialize, Clone, Debug)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum EveningCommand {
    /// My client has the device: it can answer, call and give a star.
    Hello,
    /// The device is up (or down): the others see it in the hand.
    Tab { on: bool },
    /// Host: ask everybody.
    Ask { text: String, answers: Vec<String>, seconds: u32 },
    /// Host: no more answers.
    AskEnd { n: u32 },
    Vote { n: u32, answer: usize },
    /// To one guest; the host also to everybody (0).
    Call { #[serde(default)] actor: i32 },
    /// I do not want to hear this one call.
    Mute { actor: i32, on: bool },
    /// My one star of the evening; 0 takes it back.
    Star { actor: i32 },
    /// Host: who has the most stars. After it nobody moves theirs, until the evening is reset.
    StarAnnounce,
}

/// Somebody, here (their connection) or away (0, waiting under the name).
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct EveningWho {
    #[serde(skip)]
    actor: i32,
    pub name: String,
}
impl EveningWho {
    fn leave(&mut self, actor: i32) {
        if self.actor == actor { self.actor = 0; }
    }
}
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct EveningStar {
    pub from: EveningWho,
    pub to: EveningWho,
}
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct EveningPoll {
    pub n: u32,
    pub text: String,
    pub answers: Vec<String>,
    /// Ticks left; in the room `until` counts.
    pub left: u64,
    pub over: bool,
    pub votes: Vec<(EveningWho, usize)>,
    #[serde(skip)]
    by: i32,
    #[serde(skip)]
    until: u64,
}
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct EveningResult {
    pub n: u32,
    pub names: Vec<String>,
    pub stars: usize,
    #[serde(skip)]
    tick: u64,
}
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
pub struct SavedTab {
    #[serde(default)]
    pub serial: u32,
    #[serde(default)]
    pub stars: Vec<EveningStar>,
    #[serde(default)]
    pub poll: Option<EveningPoll>,
    #[serde(default)]
    pub result: Option<EveningResult>,
}
#[derive(Clone, Debug)]
struct EveningCall {
    n: u32,
    by: i32,
    to: i32,
    place: &'static str,
    tick: u64,
    /// Told to the others at all (not from or to somebody out of sight, not to one who has muted the caller).
    told: bool,
}
#[derive(Default)]
pub(crate) struct Evening {
    serial: u32,
    stars: Vec<EveningStar>,
    poll: Option<EveningPoll>,
    result: Option<EveningResult>,
    calls: Vec<EveningCall>,
    /// When somebody last called (one guest or all; all), by name: leaving does not shorten the wait.
    called: BTreeMap<String, (u64, u64)>,
    edits: u64,
    /// Whom somebody does not want to hear, by name: it holds when either comes back.
    mutes: Vec<(String, String)>,
}

/// One of the public words for a place (the client's EveningPlaces.Of has the same ones).
fn evening_place(p: Vector) -> &'static str {
    if !(-1.1..=3.4).contains(&p.y) { return "outside"; }
    if p.x.abs() <= 7.5 && p.z.abs() <= 7.5 { return "hall"; }
    if in_bar(p - Vector::Y * 0.85) { return "bar"; }
    if (-9. ..=13.).contains(&p.x) && (-57. ..=-42.6).contains(&p.z) { return "pond"; }
    let near = |x: f32, z: f32, reach: f32| (p.x - x).hypot(p.z - z) < reach;
    if near(17.2, -30.15, 4.) { "booth" } else if (p.x - 20.5).hypot(p.z + 25.) < 9. && (p.x - 20.5).hypot(p.z + 25.) <= (p.x - 26.88).hypot(p.z + 17.1) { "market" } else if near(26.88, -17.1, 9.) { "station" } else { "outside" }
}

/// The places one finds by oneself, on open ground: nobody is led there, nobody calls from there (the client's EveningPlaces.Found).
const FOUND: [[f32; 2]; 5] = [[-42.25, 24.35], [36.8, -59.2], [-39.4, -63.5], [-24., -63.2], [39.1, -28.2]];
/// The estate's open ground and the hall (the client's EveningPlaces.Open).
fn evening_open(p: Vector) -> bool {
    (-46. ..=49.).contains(&p.x) && (-70. ..=33.).contains(&p.z) && (-1.1..=3.4).contains(&p.y) && FOUND.iter().all(|s| (p.x - s[0]).hypot(p.z - s[1]) >= 3.6)
}

impl Room {
    /// Why nobody can be called from where they stand, in a word; None: they can. Near a place one finds by oneself it is "away",
    /// as on a roof: a passer-by must not learn from it that there is something to find.
    fn evening_shut(&self, actor: i32) -> Option<&'static str> {
        let p = &self.players[&actor];
        // Out of sight: answered as any other, told to nobody (evening_call).
        if p.role.hidden || p.role.flying { return None; }
        if self.is_jailed(actor) || p.mine { return Some("prison"); }
        if self.activities.riding(&actor) || self.jail.stows(actor) { return Some("train"); }
        if p.wing.is_some() { return Some("room"); }
        if p.in_doorway() { return Some("secret"); }
        (!evening_open(self.physics.bodies[p.body].translation() - self.map.point([0.; 3]))).then_some("away")
    }
    pub(crate) fn evening_command(&mut self, actor: i32, command: EveningCommand) -> Result<()> {
        let kind = self.players.get(&actor).filter(|p| !p.removed).ok_or("not_joined")?.role.kind;
        // What is kept is written soon after (engine/checkpoint.rs marks).
        if !matches!(command, EveningCommand::Hello | EveningCommand::Tab { .. } | EveningCommand::Call { .. } | EveningCommand::Mute { .. }) { self.evening.edits += 1; }
        let host = || if kind == StageRole::Host { Ok(()) } else { Err("host_required") };
        match command {
            EveningCommand::Hello => self.players.get_mut(&actor).unwrap().evening = true,
            EveningCommand::Tab { on } => {
                let p = self.players.get_mut(&actor).unwrap();
                (p.evening, p.tab) = (true, on);
            }
            EveningCommand::Ask { text, answers, seconds } => {
                host()?;
                self.evening_ask(actor, &text, &answers, seconds)?;
            }
            EveningCommand::AskEnd { n } => {
                host()?;
                if self.evening.poll.as_ref().is_some_and(|p| p.n == n && !p.over) { self.evening_ask_over(); }
            }
            EveningCommand::Vote { n, answer } => {
                if kind == StageRole::Host { return Err("host_votes_not".into()); }
                let name = self.players[&actor].name.clone();
                let poll = self.evening.poll.as_mut().filter(|p| p.n == n && !p.over).ok_or("ask_closed")?;
                if answer >= poll.answers.len() { return Err("invalid_answer".into()); }
                match poll.votes.iter_mut().find(|v| v.0.actor == actor) {
                    Some(v) => v.1 = answer,
                    None => poll.votes.push((EveningWho { actor, name }, answer)),
                }
            }
            EveningCommand::Call { actor: to } => {
                // A guest calls one friend; everybody at once is the host's to call.
                if to == 0 { host()?; }
                self.evening_call(actor, to)?
            }
            EveningCommand::Mute { actor: whom, on } => {
                let pair = (self.players[&actor].name.clone(), self.players.get(&whom).ok_or("target_not_joined")?.name.clone());
                let had = self.evening.mutes.iter().position(|m| *m == pair);
                match (had, on) {
                    (None, true) => {
                        if self.evening.mutes.iter().filter(|m| m.0 == pair.0).count() >= MUTES { return Err("mutes_full".into()); }
                        self.evening.mutes.push(pair);
                    }
                    (Some(at), false) => { self.evening.mutes.remove(at); }
                    _ => {}
                }
            }
            EveningCommand::Star { actor: to } => {
                if self.evening.result.is_some() { return Err("stars_announced".into()); }
                if to == actor { return Err("star_to_self".into()); }
                let from = EveningWho { actor, name: self.players[&actor].name.clone() };
                let to = if to == 0 { None } else { Some(EveningWho { actor: to, name: self.players.get(&to).filter(|p| !p.removed).ok_or("target_not_joined")?.name.clone() }) };
                self.evening.stars.retain(|s| s.from.actor != actor);
                if let Some(to) = to { self.evening.stars.push(EveningStar { from, to }); }
            }
            EveningCommand::StarAnnounce => {
                host()?;
                if self.evening.result.is_none() {
                    // By who it is, not by the name alone: two of one name are two.
                    let mut count: Vec<(&EveningWho, usize)> = Vec::new();
                    for s in &self.evening.stars {
                        match count.iter_mut().find(|c| *c.0 == s.to) { Some(c) => c.1 += 1, None => count.push((&s.to, 1)) }
                    }
                    let most = count.iter().map(|c| c.1).max().ok_or("no_stars")?;
                    let mut names: Vec<String> = count.iter().filter(|c| c.1 == most).map(|c| c.0.name.clone()).collect();
                    names.sort();
                    self.evening.serial += 1;
                    self.evening.result = Some(EveningResult { n: self.evening.serial, names, stars: most, tick: self.tick });
                    self.revision += 1;
                }
            }
        }
        Ok(())
    }
    fn evening_ask(&mut self, actor: i32, text: &str, answers: &[String], seconds: u32) -> Result<()> {
        if self.evening.poll.as_ref().is_some_and(|p| !p.over) { return Err("ask_open".into()); }
        if !(2..=4).contains(&answers.len()) || !ASK_SECONDS.contains(&seconds) || text.len() > 2048 || answers.iter().any(|a| a.len() > 1024) {
            return Err("invalid_ask".into());
        }
        let text = title_clean(text);
        let answers: Vec<String> = answers.iter().map(|a| title_clean(a)).collect();
        if text.is_empty() || text.chars().count() > ASK_TEXT || answers.iter().any(|a| a.is_empty() || a.chars().count() > ASK_ANSWER) {
            return Err("invalid_ask".into());
        }
        self.evening.serial += 1;
        self.evening.poll = Some(EveningPoll { n: self.evening.serial, text, answers, left: 0, over: false, votes: Vec::new(), by: actor, until: self.tick + crate::ticks(seconds as f64) });
        self.revision += 1;
        Ok(())
    }
    fn evening_ask_over(&mut self) {
        if let Some(p) = &mut self.evening.poll {
            (p.over, p.until) = (true, self.tick);
            self.revision += 1;
            self.evening.edits += 1;
        }
    }
    /// Hide-and-seek or tag is being played (not merely signed up for).
    fn evening_quiet(&self) -> bool {
        matches!(self.quest.party.phase(), "hiding" | "break" | "play")
    }
    fn evening_call(&mut self, actor: i32, to: i32) -> Result<()> {
        if self.evening_quiet() { return Err("party_running".into()); }
        if to == actor { return Err("call_self".into()); }
        if to != 0 && !self.players.get(&to).is_some_and(|p| !p.removed) { return Err("target_not_joined".into()); }
        // Their own place first: it depends on nobody else, so it says nothing of the one who is called.
        if let Some(why) = self.evening_shut(actor) { return Err(format!("call_from:{why}")); }
        // The mine is known to all, and nobody comes or goes.
        if self.is_jailed(to) { return Err("call_unreachable".into()); }
        let now = self.tick;
        let since = |s: f64, at: u64| now < at + crate::ticks(s);
        let left = |s: f64, at: u64| ((at + crate::ticks(s) - now) as f32 / crate::TICK_HZ as f32).ceil() as u32;
        self.evening.calls.retain(|c| since(CALL_KEPT, c.tick));
        let name = self.players[&actor].name.clone();
        // (Ticks from one: zero is never.)
        let (last, last_all) = self.evening.called.get(&name).copied().unwrap_or_default();
        if last > 0 && since(CALL_EVERY, last) { return Err(format!("call_wait:{}", left(CALL_EVERY, last))); }
        if to == 0 {
            if last_all > 0 && since(CALL_ALL_EVERY, last_all) { return Err(format!("call_wait:{}", left(CALL_ALL_EVERY, last_all))); }
        } else {
            if let Some(at) = self.evening.calls.iter().filter(|c| c.by == actor && c.to == to).map(|c| c.tick).max().filter(|t| since(CALL_PAIR, *t)) {
                return Err(format!("call_wait:{}", left(CALL_PAIR, at)));
            }
            if self.evening.calls.iter().filter(|c| c.to == to).count() >= CALL_HEARD { return Err("call_busy".into()); }
        }
        // Everything above counts for everybody alike; only from here on is it known who hears it.
        let unseen = |a: i32| self.players.get(&a).is_some_and(|p| p.role.hidden || p.role.flying);
        let muted = to != 0 && self.evening.mutes.iter().any(|(who, whom)| *who == self.players[&to].name && *whom == self.players[&actor].name);
        let told = !unseen(actor) && (to == 0 || !unseen(to)) && !muted;
        let place = {
            let p = &self.players[&actor];
            if p.zone().is_some() || p.in_doorway() || self.activities.riding(&actor) { "outside" } else { evening_place(self.physics.bodies[p.body].translation() - self.map.point([0.; 3])) }
        };
        self.evening.called.insert(name, (now.max(1), if to == 0 { now.max(1) } else { last_all }));
        self.evening.serial += 1;
        self.evening.calls.push(EveningCall { n: self.evening.serial, by: actor, to, place, tick: now, told });
        if told { self.revision += 1; }
        Ok(())
    }
    pub(crate) fn evening_step(&mut self) {
        match &self.evening.poll {
            Some(p) if !p.over && self.tick >= p.until => self.evening_ask_over(),
            Some(p) if p.over && self.tick >= p.until + crate::ticks(ASK_KEPT) => self.evening.poll = None,
            _ => {}
        }
        if self.tick % crate::ticks(1.) == 0 {
            let (now, quiet) = (self.tick, self.evening_quiet());
            self.evening.calls.retain(|c| now < c.tick + crate::ticks(CALL_KEPT));
            self.evening.called.retain(|_, t| now < t.0 + crate::ticks(CALL_ALL_EVERY));
            let shut: Vec<i32> = self.jail.inside.keys().copied().collect();
            self.evening.calls.retain(|c| !shut.contains(&c.by) && !shut.contains(&c.to));
            if quiet { self.evening.calls.iter_mut().for_each(|c| c.told = false); }
        }
    }
    pub(crate) fn evening_rejoin_stars(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let e = &mut self.evening;
        let mine = |w: &EveningWho| w.actor == 0 && w.name == name;
        if let Some(s) = e.stars.iter_mut().find(|s| mine(&s.from)) { s.from.actor = actor; }
        // All the stars given to the one who left go back to them.
        e.stars.iter_mut().filter(|s| mine(&s.to)).for_each(|s| s.to.actor = actor);
        if let Some(v) = e.poll.as_mut().and_then(|p| p.votes.iter_mut().find(|v| mine(&v.0))) { v.0.actor = actor; }
    }
    pub(crate) fn evening_leave(&mut self, actor: i32) {
        let e = &mut self.evening;
        for s in &mut e.stars { s.from.leave(actor); s.to.leave(actor); }
        if let Some(p) = &mut e.poll { p.votes.iter_mut().for_each(|v| v.0.leave(actor)); }
        e.calls.retain(|c| c.by != actor && c.to != actor);
    }
    /// The host's reset of the evening: stars, their announcement and the poll belong to the evening that is over.
    pub(crate) fn evening_clear(&mut self) {
        let e = &mut self.evening;
        (e.stars, e.poll, e.result) = (Vec::new(), None, None);
        e.edits += 1;
    }
    pub(crate) fn evening_edits(&self) -> u64 {
        self.evening.edits
    }
    pub(crate) fn tab_saved(&self) -> SavedTab {
        let e = &self.evening;
        let mut poll = e.poll.clone();
        if let Some(p) = &mut poll { p.left = p.until.saturating_sub(self.tick); }
        SavedTab { serial: e.serial, stars: e.stars.clone(), poll, result: e.result.clone() }
    }
    pub(crate) fn tab_restore(&mut self, saved: Option<SavedTab>) {
        let Some(mut s) = saved else { return };
        if let Some(p) = &mut s.poll {
            let sound = (2..=4).contains(&p.answers.len()) && p.votes.iter().all(|v| v.1 < p.answers.len());
            p.until = if p.over { self.tick } else { self.tick + p.left.min(crate::ticks(*ASK_SECONDS.end() as f64)) };
            if !sound { s.poll = None; }
        }
        // An announcement read back is no news.
        self.evening.serial = s.serial;
        (self.evening.stars, self.evening.poll, self.evening.result) = (s.stars, s.poll, s.result);
    }
    pub(crate) fn evening_row(&self, p: &Player, row: &mut Value) {
        row["tab"] = json!(p.tab && !p.role.hidden && !p.role.flying);
    }
    pub(crate) fn evening_put(&self, state: &mut Value) {
        state["implemented"].as_array_mut().unwrap().push(json!("evening_tab"));
        let e = &self.evening;
        let poll = e.poll.as_ref().map(|p| {
            let mut votes = vec![0u32; p.answers.len()];
            p.votes.iter().for_each(|v| votes[v.1] += 1);
            json!({"n": p.n, "text": p.text, "answers": p.answers, "votes": votes, "until": p.until, "over": p.over, "by": p.by})
        });
        let calls: Vec<Value> = e.calls.iter().filter(|c| c.told).map(|c| json!({"n": c.n, "by": c.by, "to": c.to, "place": c.place, "tick": c.tick})).collect();
        let result = e.result.as_ref().map(|r| json!({"n": r.n, "names": r.names, "stars": r.stars, "tick": r.tick}));
        // Guests whose client can answer, and all there are (the desk says both).
        let guests = self.players.values().filter(|p| !p.removed && p.role.kind != StageRole::Host);
        let (able, all) = guests.fold((0, 0), |(a, n), p| (a + p.evening as u32, n + 1));
        state["evening"] = json!({"able": able, "guests": all, "poll": poll, "calls": calls, "stars": e.stars.len(), "result": result});
    }
}
