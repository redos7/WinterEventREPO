// (2.34.x, owner: «Add a player's title that is shown everywhere; the host writes it») A title: a few words of the host's
// under a player's name, in one of six calm colours.
//
// `{"do":"title","actor":N,"text":"…","colour":0..5,"press":p}` inside the quest command (the installed adapter forwards
// only the actions it knows); an empty text clears it. Only the host, for anybody in the room, themself included. The
// world cleans the text (title_clean) and refuses what is longer than TITLE_MOST; clients draw it as plain text.
//
// Whose it is goes as with the coins (quest.rs evening_rejoin): while somebody is in the room the title is theirs by
// connection; when they leave it waits under their name, and the first to come in under that name takes it. So two people
// of one name each have their own while both are in, and whoever of them comes back first takes the one kept first.
// Neither a reset of the evening nor of the room touches it: only a host clears a title.
//
// Kept in the score ledger's side file (`titles` in worlds.ledger.json), which every backup and every evening already
// carries and whose unknown fields an older world ignores. An older world drops the field when it saves, but keeps the
// ledger's lines, so every change is also a line (kind "title", no points) and the titles are read back from those.
//
// Clients: `stage_roles.titles` = [[actor, name, title, colour], …], everybody in the room who has one, and (actor 0)
// those who have left but still stand on a board; `title_notes` for the notice. `implemented` has "player_titles". The
// adapter hands `stage_roles` to the panel's summary as it is, so the web page needs nothing new from it.

/// The longest title, in characters.
pub(crate) const TITLE_MOST: usize = 24;
pub(crate) const TITLE_COLOURS: u8 = 6;
/// More than this is no typing slip, and is refused unread.
const TITLE_RAW_MOST: usize = 256;
const TITLES_KEPT: usize = 1024;
/// A host's changes: at most TITLE_PRESSES in TITLE_WINDOW seconds.
const TITLE_PRESSES: usize = 8;
const TITLE_WINDOW: f64 = 10.0;
const TITLE_NOTE: f64 = 8.0;
/// Between a name and its title in a portrait's caption (photo_archive.rs); neither may have it inside.
pub(crate) const TITLE_MARK: char = '✦';

#[derive(Serialize, Deserialize, Clone, Debug, PartialEq)]
pub struct SavedTitle {
    pub name: String,
    pub title: String,
    #[serde(default)]
    pub colour: u8,
}
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct Title {
    pub text: String,
    pub colour: u8,
}
#[derive(Serialize, Clone, Debug)]
struct TitleNote {
    id: u64,
    by: i32,
    from: String,
    actor: i32,
    /// Empty: taken away.
    title: String,
    colour: u8,
    tick: u64,
    until: u64,
}
#[derive(Default)]
pub(crate) struct Titles {
    here: BTreeMap<i32, Title>,
    /// Of those who are away, the oldest first.
    away: Vec<SavedTitle>,
    notes: Vec<TitleNote>,
    serial: u64,
    presses: std::collections::VecDeque<(i32, u32)>,
    recent: BTreeMap<i32, std::collections::VecDeque<u64>>,
}

/// What a title may be made of: Latin and Cyrillic letters, digits, ordinary punctuation and a few symbols. Everything
/// else goes: controls, direction marks, joiners, combining marks, markup brackets, pictures no font here has.
fn title_char(c: char) -> bool {
    matches!(c, ' '..='~' if !matches!(c, '<' | '>' | '\\'))
        || matches!(c, '\u{c0}'..='\u{17f}' if !matches!(c, '×' | '÷'))
        || matches!(c, '\u{400}'..='\u{45f}' | '\u{490}'..='\u{491}')
        || matches!(c, '«' | '»' | '„' | '“' | '”' | '‘' | '’' | '–' | '—' | '…' | '№' | '·' | '•' | '°' | '×' | '★' | '☆' | '♥' | '♪')
}
/// One clean line: what is allowed, single spaces, no more. (Letters typed with a separate accent, as a Mac pastes them,
/// are joined first.)
pub(crate) fn title_clean(raw: &str) -> String {
    let mut text = String::new();
    for c in raw.chars() {
        let joined = match (text.chars().last(), c) {
            (Some('и'), '\u{306}') => Some('й'),
            (Some('И'), '\u{306}') => Some('Й'),
            (Some('е'), '\u{308}') => Some('ё'),
            (Some('Е'), '\u{308}') => Some('Ё'),
            (Some('і'), '\u{308}') => Some('ї'),
            (Some('І'), '\u{308}') => Some('Ї'),
            _ => None,
        };
        if let Some(whole) = joined {
            text.pop();
            text.push(whole);
        } else if c.is_whitespace() {
            if !text.is_empty() && !text.ends_with(' ') {
                text.push(' ');
            }
        } else if title_char(c) {
            text.push(c);
        }
    }
    text.trim_end().to_owned()
}
/// The ledger line's words, and back: the title, with its colour behind it unless that is gold.
fn title_detail(t: &Title) -> String {
    let marked = t.text.rsplit_once(" #").is_some_and(|(_, n)| n.parse::<u8>().is_ok());
    if t.colour == 0 && !marked { t.text.clone() } else { format!("{} #{}", t.text, t.colour) }
}
fn title_told(detail: &str) -> Option<Title> {
    let (text, colour) = match detail.rsplit_once(" #") {
        Some((text, n)) if n.parse::<u8>().is_ok_and(|n| n < TITLE_COLOURS) => (text, n.parse().unwrap()),
        _ => (detail, 0),
    };
    let text = title_clean(text);
    (!text.is_empty()).then_some(Title { text, colour })
}

impl Room {
    pub(crate) fn title_set(&mut self, actor: i32, target: i32, raw: &str, colour: u8, press: u32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        if colour >= TITLE_COLOURS || raw.chars().count() > TITLE_RAW_MOST {
            return Err("invalid_title".into());
        }
        let text = title_clean(raw);
        if text.is_empty() && !raw.trim().is_empty() {
            return Err("invalid_title".into());
        }
        if text.chars().count() > TITLE_MOST {
            return Err("title_too_long".into());
        }
        // A double click, or the transport repeating a command: the press has been served.
        if self.titles.presses.contains(&(actor, press)) {
            return Ok(());
        }
        if !self.players.get(&target).is_some_and(|p| !p.removed) {
            return Err("target_not_joined".into());
        }
        let new = (!text.is_empty()).then_some(Title { text, colour });
        if self.titles.here.get(&target) == new.as_ref() {
            return Ok(());
        }
        let now = self.tick;
        let window = crate::ticks(TITLE_WINDOW);
        let recent = self.titles.recent.entry(actor).or_default();
        while recent.front().is_some_and(|t| now >= t + window) {
            recent.pop_front();
        }
        if recent.len() >= TITLE_PRESSES {
            return Err("title_too_fast".into());
        }
        recent.push_back(now);
        self.titles.presses.push_back((actor, press));
        if self.titles.presses.len() > 64 {
            self.titles.presses.pop_front();
        }
        let (from, name) = (self.host_name(actor), self.host_name(target));
        let team = self.quest.teams.get(&target).copied().unwrap_or(0);
        // The points stand as they are: an older world checks each person's last line against them.
        let points = self.quest.scores.get(&target).map_or(0, |s| s.points);
        let detail = new.as_ref().map_or_else(String::new, title_detail);
        self.ledger_push(target, name, team, 0, points, PointSource::new("title", detail, from.clone()));
        let (title, colour) = new.as_ref().map_or((String::new(), 0), |t| (t.text.clone(), t.colour));
        eprintln!("title: host {actor} -> {target} {title:?} colour {colour}");
        match new {
            Some(t) => self.titles.here.insert(target, t),
            None => self.titles.here.remove(&target),
        };
        let desk = &mut self.titles;
        desk.serial += 1;
        desk.notes.retain(|n| n.until > now);
        if desk.notes.len() >= 8 {
            desk.notes.remove(0);
        }
        desk.notes.push(TitleNote { id: desk.serial, by: actor, from, actor: target, title, colour, tick: now, until: now + crate::ticks(TITLE_NOTE) });
        self.revision += 1;
        Ok(())
    }
    pub(crate) fn title_of(&self, actor: i32) -> Option<&Title> {
        self.titles.here.get(&actor)
    }
    /// Somebody has come in: the title waiting under their name is theirs again.
    pub(crate) fn title_rejoin(&mut self, actor: i32) {
        let Some(p) = self.players.get(&actor) else { return };
        self.titles.here.remove(&actor);
        if let Some(at) = self.titles.away.iter().position(|t| t.name == p.name) {
            let t = self.titles.away.remove(at);
            self.titles.here.insert(actor, Title { text: t.title, colour: t.colour });
        }
    }
    pub(crate) fn title_leave(&mut self, actor: i32, name: &str) {
        self.titles.recent.remove(&actor);
        if let Some(t) = self.titles.here.remove(&actor) {
            if self.titles.away.len() >= TITLES_KEPT {
                self.titles.away.remove(0);
            }
            self.titles.away.push(SavedTitle { name: name.to_owned(), title: t.text, colour: t.colour });
        }
    }
    pub(crate) fn titles_saved(&self) -> Vec<SavedTitle> {
        let here = self.titles.here.iter().filter_map(|(a, t)| Some(SavedTitle { name: self.players.get(a)?.name.clone(), title: t.text.clone(), colour: t.colour }));
        self.titles.away.iter().cloned().chain(here).collect()
    }
    /// After the ledger is back: the titles as saved, or (an older world saved last) as its lines tell them.
    pub(crate) fn titles_restore(&mut self, saved: Option<Vec<SavedTitle>>) {
        let told = saved.unwrap_or_else(|| {
            let mut told: Vec<SavedTitle> = Vec::new();
            for e in self.ledger.entries().filter(|e| e.kind == "title") {
                told.retain(|t| t.name != e.name);
                if let Some(t) = title_told(&e.detail) {
                    told.push(SavedTitle { name: e.name.clone(), title: t.text, colour: t.colour });
                }
            }
            told
        });
        self.titles.away = told
            .into_iter()
            .filter_map(|t| {
                let title: String = title_clean(&t.title).chars().take(TITLE_MOST).collect::<String>().trim_end().to_owned();
                (!title.is_empty() && !t.name.is_empty()).then_some(SavedTitle { name: t.name, title, colour: if t.colour < TITLE_COLOURS { t.colour } else { 0 } })
            })
            .take(TITLES_KEPT)
            .collect();
    }
    /// A whole room reset: everybody will come in anew, and finds their title.
    pub(crate) fn titles_carry(&mut self, old: &Room) {
        self.titles.away = old.titles_saved();
        self.titles.serial = old.titles.serial;
    }
    fn titles_snapshot(&self) -> Value {
        let mut rows: Vec<Value> = self.titles.here.iter().filter_map(|(a, t)| Some(json!([a, self.players.get(a)?.name, t.text, t.colour]))).collect();
        for t in &self.titles.away {
            let shown = self.quest.scores.iter().any(|(a, s)| s.name == t.name && !self.players.contains_key(a)) || self.karaoke.results.iter().any(|r| r.name == t.name && !self.players.contains_key(&r.actor));
            if shown && rows.len() < 128 {
                rows.push(json!([0, t.name, t.title, t.colour]));
            }
        }
        json!(rows)
    }
    pub(crate) fn titles_put(&self, state: &mut Value) {
        state["implemented"].as_array_mut().unwrap().push(json!("player_titles"));
        state["stage_roles"]["titles"] = self.titles_snapshot();
        state["title_notes"] = json!(self.titles.notes.iter().filter(|n| n.until > self.tick).collect::<Vec<_>>());
    }
}
