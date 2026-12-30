// (2.31, owner: «история любых начислений баллов игроков и откуда они») The score ledger: every change to a player's
// points, with where it came from. `points_book` is THE one place points change (rooms, the hunt, karaoke, the host's
// hand); resets and restores book their lines through `ledger_push`. Entries are append-only and bounded (LEDGER_CAP a
// room); they are kept in a side file next to the checkpoint (`<state>.ledger.json`, Engine::save/load), never in the
// checkpoint itself: SavedRoom denies unknown fields, so an installed older world would refuse a save that had them.
// Clients get the newest LEDGER_TAIL lines in the snapshot (`ledger.tail`, by seq: they keep what they have and add
// what is new) and older ones a page at a time on request (`{"do":"ledger"}`: the host any player's, a guest only
// their own). People are keyed by name, as the evening keeps them (an actor number lasts one connection).

/// Lines kept a room (the oldest go first).
pub(crate) const LEDGER_CAP: usize = 5000;
/// The newest lines every snapshot carries.
pub(crate) const LEDGER_TAIL: usize = 24;
/// Lines in one requested page, and how long the page stays in the snapshot.
pub(crate) const LEDGER_PAGE: usize = 60;
const LEDGER_PAGE_TICKS: u64 = 8 * TICK_HZ as u64;

/// Where a change of points came from: `kind` quest | hunt | karaoke | host | reset | restore; and (2.34) `coins`, a
/// change of the wallet by the host's hand (delta and total in coins, never part of anybody's points).
#[derive(Clone, Debug)]
pub(crate) struct PointSource {
    pub kind: &'static str,
    /// The room's title, the song's title, the host's command ("+", "=", "reset", ...).
    pub detail: String,
    /// Who caused it: the team for a room, the host's name for the host's hand, the singer's audience for karaoke.
    pub by: String,
}
impl PointSource {
    pub(crate) fn new(kind: &'static str, detail: impl Into<String>, by: impl Into<String>) -> Self {
        Self { kind, detail: detail.into(), by: by.into() }
    }
}
#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct LedgerEntry {
    pub seq: u64,
    /// Wall clock, unix seconds.
    pub at: u64,
    /// The room's tick, and the evening's clock (rooms solved toward midnight) when it happened.
    #[serde(default)]
    pub tick: u64,
    #[serde(default)]
    pub solved: u32,
    /// The player (0: away at the time, known by name only) and their team then (0: none).
    pub actor: i32,
    pub name: String,
    #[serde(default)]
    pub team: u8,
    pub delta: i32,
    pub total: i32,
    pub kind: String,
    #[serde(default)]
    pub detail: String,
    #[serde(default)]
    pub by: String,
}
impl LedgerEntry {
    /// The compact row the snapshot carries: [seq, at, tick, actor, name, team, delta, total, kind, detail, by, solved].
    fn row(&self) -> Value {
        json!([self.seq, self.at, self.tick, self.actor, self.name, self.team, self.delta, self.total, self.kind, self.detail, self.by, self.solved])
    }
}
/// One room's ledger as the side file keeps it (unknown fields are ignored: a later world may add some).
#[derive(Serialize, Deserialize, Clone, Debug, Default)]
pub struct SavedLedger {
    #[serde(default)]
    pub seq: u64,
    #[serde(default)]
    pub entries: Vec<LedgerEntry>,
    /// The players' titles (player_titles.rs); absent when an older world saved last.
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub titles: Option<Vec<SavedTitle>>,
    /// Stars and the poll of the evening (evening.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub evening: Option<SavedTab>,
    /// The prison mine's shelf and depth (prison_finds.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub mine: Option<SavedMine>,
    /// Whom the Mouse King knows (prison_king.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")]
    pub king: Option<Vec<KingKnows>>,
}
/// The side file: one ledger a room.
#[derive(Serialize, Deserialize, Clone, Debug, Default)]
pub struct LedgerFile {
    pub schema: u16,
    #[serde(default)]
    pub rooms: BTreeMap<String, SavedLedger>,
}
#[derive(Clone, Debug)]
struct LedgerPage {
    viewer: i32,
    name: String,
    before: u64,
    rows: Vec<Value>,
    more: bool,
    until: u64,
}
#[derive(Clone, Debug, Default)]
pub struct Ledger {
    seq: u64,
    // Immutable once booked. A pending checkpoint can hold references while the room
    // keeps playing, without copying thousands of names and descriptions on the tick.
    entries: std::collections::VecDeque<Arc<LedgerEntry>>,
    page: Option<LedgerPage>,
    /// Only in a checkpoint's copy.
    pub(crate) titles: Option<Vec<SavedTitle>>,
    pub(crate) evening: Option<SavedTab>,
    pub(crate) mine: Option<SavedMine>,
    pub(crate) king: Option<Vec<KingKnows>>,
}
impl Ledger {
    pub fn seq(&self) -> u64 {
        self.seq
    }
    pub fn len(&self) -> usize {
        self.entries.len()
    }
    pub fn entries(&self) -> impl Iterator<Item = &LedgerEntry> {
        self.entries.iter().map(Arc::as_ref)
    }
    pub(crate) fn checkpoint(&self) -> Self {
        Self { seq: self.seq, entries: self.entries.clone(), page: None, titles: None, evening: None, mine: None, king: None }
    }
    fn last_total(&self, name: &str) -> Option<i32> {
        // (2.34) A coin line's total is the wallet, not points (host_coins.rs).
        self.entries.iter().rev().find(|e| e.name == name && !matches!(e.kind.as_str(), "coins" | "title")).map(|e| e.total)
    }
    pub fn saved(&self) -> SavedLedger {
        SavedLedger { seq: self.seq, entries: self.entries().cloned().collect(), titles: self.titles.clone(), evening: self.evening.clone(), mine: self.mine.clone(), king: self.king.clone() }
    }
}
/// RED_LEDGER_TRACE=1: every booked line in the world's log (stand checks read it).
fn ledger_trace() -> bool {
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| std::env::var("RED_LEDGER_TRACE").is_ok_and(|v| v == "1"))
}
fn wall_seconds() -> u64 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs())
}
impl Room {
    /// THE one place a player's points change (2.31 ledger): `to` gives the new value from the old one (each caller
    /// clamps as before); the line is booked when it differs. A player away with points on the board is changed too;
    /// one never seen this evening is `not_joined`. Returns the new total.
    pub(crate) fn points_book(&mut self, who: i32, to: impl FnOnce(i32) -> i32, source: PointSource) -> Result<i32> {
        let here = self.players.get(&who).map(|p| p.name.clone());
        let entry = match (self.quest.scores.get_mut(&who), here) {
            (Some(entry), here) => {
                if let Some(name) = here {
                    entry.name = name;
                }
                entry
            }
            (None, Some(name)) => self.quest.scores.entry(who).or_insert(Score { name, ..Default::default() }),
            (None, None) => return Err("not_joined".into()),
        };
        let before = entry.points;
        entry.points = to(before);
        let (after, name) = (entry.points, entry.name.clone());
        if after != before {
            let team = self.quest.teams.get(&who).copied().unwrap_or(0);
            self.ledger_push(who, name, team, after - before, after, source);
        }
        Ok(after)
    }
    /// Append one line (the oldest goes past LEDGER_CAP). Every change of points comes through here.
    pub(crate) fn ledger_push(&mut self, actor: i32, name: String, team: u8, delta: i32, total: i32, source: PointSource) {
        let l = &mut self.ledger;
        l.seq += 1;
        let entry = LedgerEntry {
            seq: l.seq,
            at: wall_seconds(),
            tick: self.tick,
            solved: self.quest.solved,
            actor,
            name,
            team,
            delta,
            total,
            kind: source.kind.to_owned(),
            detail: source.detail.chars().take(80).collect(),
            by: source.by.chars().take(64).collect(),
        };
        if ledger_trace() {
            eprintln!("LEDGER {} {} {:?} {:+} = {} | {} | {}", entry.seq, entry.kind, entry.name, entry.delta, entry.total, entry.detail, entry.by);
        }
        l.entries.push_back(Arc::new(entry));
        while l.entries.len() > LEDGER_CAP {
            l.entries.pop_front();
        }
        self.revision += 1;
    }
    pub(crate) fn host_name(&self, actor: i32) -> String {
        self.players.get(&actor).map_or_else(|| format!("#{actor}"), |p| p.name.clone())
    }
    pub(crate) fn team_name(&self, team: u8) -> String {
        let name = (team as usize).checked_sub(1).and_then(|i| self.quest.names.get(i)).cloned().unwrap_or_default();
        if name.trim().is_empty() { format!("#{team}") } else { name }
    }
    /// Everybody's points to 0 (the host's «Сбросить очки», or a whole room reset): one line for each who had any,
    /// here or away. Called before the points are cleared.
    pub(crate) fn ledger_reset(&mut self, detail: &str, by: String) {
        let mut lines: Vec<(i32, String, u8, i32)> = self
            .quest
            .scores
            .iter()
            .filter(|(_, s)| s.points != 0)
            .map(|(a, s)| (*a, s.name.clone(), self.quest.teams.get(a).copied().unwrap_or(0), s.points))
            .collect();
        let here: Vec<String> = lines.iter().map(|l| l.1.clone()).collect();
        lines.extend(self.quest.returning.iter().filter(|p| p.points != 0 && !here.contains(&p.name)).map(|p| (0, p.name.clone(), p.team, p.points)));
        for (actor, name, team, points) in lines {
            self.ledger_push(actor, name, team, -points, 0, PointSource::new("reset", detail, by.clone()));
        }
    }
    /// The points everybody has now, by name (here or away).
    fn ledger_points_now(&self) -> BTreeMap<String, i32> {
        let mut now: BTreeMap<String, i32> = self.quest.returning.iter().map(|p| (p.name.clone(), p.points)).collect();
        for s in self.quest.scores.values() {
            now.insert(s.name.clone(), s.points);
        }
        now
    }
    /// After a restore: take the side file's lines, then book a `restore` line for anybody whose points the
    /// checkpoint has otherwise (a checkpoint an older world wrote, without a ledger or after it), so each person's
    /// last line always says their points.
    pub(crate) fn ledger_restore(&mut self, saved: Option<SavedLedger>) {
        let mut titles = None;
        let mut evening = None;
        let mut mine = None;
        let mut king = None;
        if let Some(saved) = saved {
            titles = saved.titles;
            evening = saved.evening;
            mine = saved.mine;
            king = saved.king;
            let mut entries: Vec<LedgerEntry> = saved.entries;
            entries.sort_by_key(|e| e.seq);
            entries.dedup_by_key(|e| e.seq);
            let start = entries.len().saturating_sub(LEDGER_CAP);
            self.ledger.seq = saved.seq.max(entries.last().map_or(0, |e| e.seq));
            self.ledger.entries = entries.into_iter().skip(start).map(Arc::new).collect();
        }
        self.titles_restore(titles);
        self.tab_restore(evening);
        self.mine_restore(mine);
        self.king_restore(king);
        let now = self.ledger_points_now();
        let mut names: Vec<String> = now.keys().cloned().collect();
        for e in &self.ledger.entries {
            if !matches!(e.kind.as_str(), "coins" | "title") && !names.contains(&e.name) {
                names.push(e.name.clone());
            }
        }
        for name in names {
            let have = now.get(&name).copied().unwrap_or(0);
            let told = self.ledger.last_total(&name).unwrap_or(0);
            if have != told {
                let team = self.quest.returning.iter().find(|p| p.name == name).map_or(0, |p| p.team);
                self.ledger_push(0, name, team, have - told, have, PointSource::new("restore", "checkpoint", ""));
            }
        }
    }
    /// A whole room reset (Engine's `reset`): the new room keeps the old one's ledger and books everybody's points to 0.
    pub(crate) fn ledger_carry(&mut self, old: &mut Room) {
        old.ledger_reset("room_reset", "server".into());
        self.ledger.seq = old.ledger.seq;
        self.ledger.entries = std::mem::take(&mut old.ledger.entries);
    }
    /// `{"do":"ledger"}`: older lines, newest first, before `before` (0: from the newest). The host may ask for anybody
    /// (`name` empty: everybody); a guest only for themself.
    pub(crate) fn ledger_request(&mut self, viewer: i32, before: u64, name: String) -> Result<()> {
        let p = self.players.get(&viewer).ok_or("not_joined")?;
        let staff = p.role.kind == StageRole::Host;
        let own = p.name.clone();
        let name = if staff { name } else if name.is_empty() || name == own { own } else { return Err("ledger_own_only".into()) };
        let before = if before == 0 { u64::MAX } else { before };
        let mut rows = Vec::new();
        let mut more = false;
        let hidden = self.ledger_hidden();
        for e in self.ledger.entries.iter().rev().filter(|e| e.seq < before && e.seq < hidden && (name.is_empty() || e.name == name)) {
            if rows.len() == LEDGER_PAGE {
                more = true;
                break;
            }
            rows.push(e.row());
        }
        self.ledger.page = Some(LedgerPage { viewer, name, before, rows, more, until: self.tick + LEDGER_PAGE_TICKS });
        self.revision += 1;
        Ok(())
    }
    pub(crate) fn ledger_step(&mut self) {
        if self.ledger.page.as_ref().is_some_and(|p| self.tick >= p.until) {
            self.ledger.page = None;
            self.revision += 1;
        }
    }
    /// Lines from this seq on wait for the karaoke jury's marks to be shown. All of them, not just the singer's: a client
    /// told a smaller seq than it knows forgets its whole ledger.
    fn ledger_hidden(&self) -> u64 {
        self.karaoke_held_points().map_or(u64::MAX, |(_, _, seq)| seq)
    }
    /// `ledger` in the snapshot: the last seq, the oldest kept, the newest LEDGER_TAIL lines (oldest first) and the
    /// page asked for, if any (null otherwise: patches never remove a key).
    pub(crate) fn ledger_snapshot(&self) -> Value {
        let l = &self.ledger;
        let hidden = self.ledger_hidden();
        let told = l.entries.partition_point(|e| e.seq < hidden);
        let tail: Vec<Value> = l.entries.iter().take(told).skip(told.saturating_sub(LEDGER_TAIL)).map(|e| e.row()).collect();
        let page = l.page.as_ref().map_or(Value::Null, |p| json!({"for":p.viewer,"name":p.name,"before":if p.before == u64::MAX { 0 } else { p.before },"rows":p.rows,"more":p.more}));
        json!({"seq":l.seq.min(hidden - 1),"first":l.entries.front().map_or(0, |e| e.seq),"tail":tail,"page":page})
    }

    /// Consume the page in the same serial request that authorized it. No later
    /// player can overwrite it or pick it up in a room-wide snapshot.
    pub(crate) fn take_private_ledger(&mut self) -> Value {
        let response = self.ledger_snapshot();
        self.ledger.page = None;
        response
    }
}
