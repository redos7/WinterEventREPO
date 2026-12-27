// (2.31) The karaoke evening (owner, 17 Dec: «делай караоке», variant C «SingStar»). The host keeps a song list (karaoke
// videos from YouTube or VK, each a link that goes into the screen's queue, optionally with an UltraStar note file the host
// loads from their own disk and a time offset), guests ask to sing a song, the host lets them on or not and calls one to
// the stage. For the song the singer is the hall's voice (the clients amplify them like the host at the microphone), may
// pass a locked stage, and the hall is turned down (host_hall.rs: the effective hush). The video is the backing track:
// the singer hears it as it plays, everybody else plays the screen `delay_ms` later (the singer's voice path), so voice
// and music meet at the listeners. At the end the listeners give 1 to 5 stars (one vote each, never the singer), and for
// a song with notes the singer's client reports what it scored line by line (pitch against the notes); the world keeps
// the sum (each line capped at what that line can give), combines it with the stars by the host's weight and adds the
// result to the singer's points (quest scores, the existing score path).
//
// Commands travel as quest commands ({"do":"karaoke","k":{"op":...}}): the installed adapter forwards only action names it
// knows. Nothing here is checkpointed: a world restart forgets the list and the queue (the save format is unchanged).
// Older clients ignore `karaoke` and `karaoke_notes`: they see the video (undelayed) and hear the singer as a voice nearby.

/// How many songs the host's list holds (each is also an item of the screen's queue, SCREEN_QUEUE).
pub(crate) const KARAOKE_SONGS: usize = 16;
pub(crate) const KARAOKE_ASKS: usize = 40;
/// The listeners' vote after a song, and how long the result stays up.
pub(crate) const KARAOKE_VOTE_TICKS: u64 = crate::ticks(20.);
pub(crate) const KARAOKE_RESULT_TICKS: u64 = crate::ticks(12.);
/// How much longer it stays up when the jury's marks are shown one by one first.
pub(crate) const KARAOKE_REVEAL_TICKS: u64 = crate::ticks(5.);
/// How long the points stay out of the snapshots: until the client has shown the last mark (KReveal in Mod/KaraokeCore.cs).
fn karaoke_hold_ticks(marks: usize) -> u64 {
    if marks == 0 { 0 } else { crate::ticks(1. + (0.9 * (marks - 1) as f64).min(3.2)) }
}
/// The vote does not close early this soon after a mark: a gamepad steps to it, and a keyboard's 10 may start with a 1.
const KARAOKE_MARK_GRACE_TICKS: u64 = crate::ticks(2.);
/// Pitch lines may arrive a little after the video ends (the last line's report).
const KARAOKE_PITCH_GRACE_TICKS: u64 = crate::ticks(4.);
/// One reaction a person per this long; the last few seconds of reactions are sent.
const KARAOKE_REACT_GAP_TICKS: u64 = crate::ticks(0.4);
const KARAOKE_REACT_KEEP_TICKS: u64 = crate::ticks(3.);
const KARAOKE_REACT_KEEP: usize = 24;
pub(crate) const KARAOKE_DELAY_MAX_MS: u16 = 1000;
/// How late the listeners play the screen by default. Measured on the stand (2.31, 3 runs, 9 bursts, localhost): the singer's
/// microphone block reaches the listener's played audio in 213-234 ms (median 223; the voice's 200 ms jitter buffer is most of
/// it); with each client's screen sound offset (singer -31..-41 ms, listener -4..-16 ms) the music and the voice meet at 249 ms.
/// A real microphone adds its queue (30-80 ms, DjMic) and a real server the singer's and listener's one-way network times,
/// so the default is 300; the host's slider moves it.
pub(crate) const KARAOKE_DEFAULT_DELAY_MS: u16 = 300;
pub(crate) const KARAOKE_DEFAULT_HUSH: u8 = 25;
/// The pitch's share of the result, percent (the rest is the stars).
pub(crate) const KARAOKE_DEFAULT_WEIGHT: u8 = 50;
/// The most a song scores (as in SingStar): 9000 for the notes, 1000 line bonus.
pub(crate) const KARAOKE_MAX_SCORE: u32 = 10000;
const KARAOKE_NOTE_SHARE: u32 = 9000;
/// A result of 10000 adds this many points to the singer's score.
pub(crate) const KARAOKE_POINTS_AT_MAX: u32 = 100;
/// A note file as the host sends it: in parts (an action carries at most 4 kB), at most this long altogether.
const KARAOKE_NOTES_PART: usize = 1600;
const KARAOKE_NOTES_PARTS: u16 = 40;
pub(crate) const KARAOKE_NOTES_MAX: usize = 40000;
const KARAOKE_NOTES_LINES: usize = 400;
const KARAOKE_NOTES_NOTES: usize = 3000;
const KARAOKE_TITLE: usize = 80;
const KARAOKE_RESULTS: usize = 20;

#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum KaraokeCommand {
    /// Host: a song for the list. The link goes into the screen's queue (YouTube or VK); `offset_ms` moves the notes
    /// against the video (positive: the notes later).
    SongAdd { link: String, #[serde(default)] title: String, #[serde(default)] offset_ms: i32 },
    SongSet { song: u32, #[serde(default)] title: Option<String>, #[serde(default)] offset_ms: Option<i32> },
    SongRemove { song: u32 },
    /// Host: one part of the song's UltraStar note file (text); parts 0..parts-1, the last one completes it.
    SongNotes { song: u32, part: u16, parts: u16, text: String },
    SongNotesClear { song: u32 },
    /// Anybody: I would like to sing this song (once; asking again changes the song). Withdraw takes it back.
    Ask { song: u32 },
    Withdraw,
    /// Host: let somebody's ask on (yes) or turn it down (no: it goes from the queue).
    Admit { actor: i32, yes: bool },
    /// Host: move an ask to a place in the queue (0 the first).
    Move { actor: i32, to: usize },
    /// Host: to the stage (a let-on ask; the first one when actor is 0). The singer may now pass a locked stage.
    Call { #[serde(default)] actor: i32 },
    /// Host: the called singer's song starts on the screen.
    Start,
    /// Host: end the song now (the vote follows), or drop it without a vote.
    Finish,
    Cancel,
    /// Host: the same singer and song once more.
    Again,
    /// Host: the evening's settings.
    Settings { #[serde(default)] delay_ms: Option<u16>, #[serde(default)] hush: Option<u8>, #[serde(default)] weight: Option<u8>, #[serde(default)] vote: Option<bool> },
    /// Anybody but the singer, while the vote is open: 1 to 5 stars (a second vote replaces the first).
    Vote { run: u32, stars: u8 },
    /// A juror, while the vote is open: 1 to 10 (a second mark replaces the first).
    Judge { run: u32, mark: u8 },
    /// Anybody: applause (1) or a cheer (2), while somebody is on.
    React { kind: u8 },
    /// The singer's client: what one line of the notes scored (0 to that line's most).
    Pitch { run: u32, line: u16, points: u32 },
}

/// One note of an UltraStar file.
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct KNote {
    /// 0 normal, 1 golden, 2 freestyle (not scored), 3 rap, 4 golden rap.
    pub kind: u8,
    pub start: i32,
    pub len: i32,
    /// 0 is C4 (MIDI 60).
    pub pitch: i32,
    pub text: String,
}
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct KLine {
    pub start: i32,
    pub end: i32,
    pub notes: Vec<KNote>,
}
#[derive(Clone, Debug)]
pub(crate) struct KNotes {
    pub title: String,
    pub artist: String,
    /// UltraStar BPM: a beat lasts 60 / (bpm * 4) s.
    pub bpm: f64,
    /// Where beat 0 is in the song, ms.
    pub gap: f64,
    pub lines: Vec<KLine>,
    /// What each line may score at most (sums to KARAOKE_MAX_SCORE over the lines with scored notes).
    pub line_max: Vec<u32>,
}

fn karaoke_note_weight(n: &KNote) -> u32 {
    match n.kind { 1 | 4 => 2 * n.len.max(0) as u32, 2 => 0, _ => n.len.max(0) as u32 }
}

/// What each line may score: the notes' 9000 shared by length (golden twice), the line bonus 1000 shared evenly over the
/// lines that have scored notes. Integer shares; the rounding goes to the last scored line, so the sum is exactly 10000.
pub(crate) fn karaoke_line_max(lines: &[KLine]) -> Vec<u32> {
    let weights: Vec<u64> = lines.iter().map(|l| l.notes.iter().map(|n| karaoke_note_weight(n) as u64).sum()).collect();
    let total: u64 = weights.iter().sum();
    let scored = weights.iter().filter(|w| **w > 0).count() as u64;
    if total == 0 || scored == 0 { return vec![0; lines.len()]; }
    let mut out: Vec<u32> = weights.iter().map(|w| if *w == 0 { 0 } else { (KARAOKE_NOTE_SHARE as u64 * w / total + (KARAOKE_MAX_SCORE - KARAOKE_NOTE_SHARE) as u64 / scored) as u32 }).collect();
    let sum: u32 = out.iter().sum();
    if let Some(last) = weights.iter().rposition(|w| *w > 0) { out[last] += KARAOKE_MAX_SCORE - sum; }
    out
}

/// Our own reading of an UltraStar text file (the format: github.com/UltraStar-Deluxe/format, MIT; no code taken from
/// any song program). Headers #TITLE #ARTIST #BPM (a comma may be the decimal point) #GAP (ms) #RELATIVE; notes
/// `: start length pitch text` (`*` golden, `F` freestyle, `R` rap, `G` golden rap), `- start [end]` ends a line
/// (in relative files the second number moves the beats on), `E` ends the file. A duet's second voice (P2) is left out.
pub(crate) fn karaoke_parse(text: &str) -> std::result::Result<KNotes, String> {
    let (mut title, mut artist, mut bpm, mut gap, mut relative) = (String::new(), String::new(), 0f64, 0f64, false);
    let mut lines: Vec<KLine> = Vec::new();
    let mut line = KLine { start: 0, end: 0, notes: Vec::new() };
    let (mut offset, mut voice, mut notes) = (0i32, 1u8, 0usize);
    let num = |s: &str| s.trim().replace(',', ".").parse::<f64>().ok().filter(|v| v.is_finite());
    let text = text.strip_prefix('\u{feff}').unwrap_or(text);
    for raw in text.lines() {
        let row = raw.trim_end_matches(['\r', '\n']);
        if row.trim().is_empty() { continue; }
        if let Some(head) = row.strip_prefix('#') {
            let Some((key, value)) = head.split_once(':') else { continue };
            let value = value.trim();
            match key.trim().to_ascii_uppercase().as_str() {
                "TITLE" => title = value.chars().take(KARAOKE_TITLE).collect(),
                "ARTIST" => artist = value.chars().take(KARAOKE_TITLE).collect(),
                "BPM" => bpm = num(value).ok_or("bad_bpm")?,
                "GAP" => gap = num(value).ok_or("bad_gap")?,
                "RELATIVE" => relative = value.eq_ignore_ascii_case("yes"),
                _ => {}
            }
            continue;
        }
        let row = row.trim_start();
        let tag = row.chars().next().unwrap();
        match tag {
            'E' => break,
            'P' => { voice = row[1..].trim().parse().unwrap_or(1); continue; }
            _ if voice != 1 => continue,
            '-' => {
                let mut parts = row[1..].split_whitespace().map(|p| p.parse::<i32>());
                let at = parts.next().ok_or("bad_line_break")?.map_err(|_| "bad_line_break")? + offset;
                if !line.notes.is_empty() {
                    line.end = at.max(line.notes.last().map_or(at, |n| n.start + n.len));
                    lines.push(std::mem::replace(&mut line, KLine { start: 0, end: 0, notes: Vec::new() }));
                }
                if relative { offset += parts.next().and_then(|p| p.ok()).unwrap_or(at - offset); }
                if lines.len() > KARAOKE_NOTES_LINES { return Err("too_many_lines".into()); }
            }
            ':' | '*' | 'F' | 'R' | 'G' => {
                // `: 12 4 5 text`: the text is everything after the third number and one space (it may start with a space).
                let rest = &row[1..];
                let mut fields = Vec::with_capacity(3);
                let mut cursor = rest;
                for _ in 0..3 {
                    let t = cursor.trim_start();
                    let end = t.find(char::is_whitespace).unwrap_or(t.len());
                    fields.push(t[..end].parse::<i32>().map_err(|_| "bad_note")?);
                    cursor = &t[end..];
                }
                let text: String = cursor.strip_prefix(' ').unwrap_or(cursor).chars().take(40).collect();
                let kind = match tag { '*' => 1, 'F' => 2, 'R' => 3, 'G' => 4, _ => 0 };
                let (start, len, pitch) = (fields[0] + offset, fields[1], fields[2]);
                if len < 0 || !(-60..=72).contains(&pitch) { return Err("bad_note".into()); }
                if line.notes.is_empty() { line.start = start; }
                line.notes.push(KNote { kind, start, len, pitch, text });
                notes += 1;
                if notes > KARAOKE_NOTES_NOTES { return Err("too_many_notes".into()); }
            }
            _ => {}
        }
    }
    if !line.notes.is_empty() {
        line.end = line.notes.last().map_or(0, |n| n.start + n.len);
        lines.push(line);
    }
    if !(1.0..=2000.0).contains(&bpm) { return Err("bad_bpm".into()); }
    if lines.is_empty() { return Err("no_notes".into()); }
    let line_max = karaoke_line_max(&lines);
    Ok(KNotes { title, artist, bpm, gap, lines, line_max })
}

#[derive(Clone, Debug)]
pub(crate) struct KaraokeSong {
    pub id: u32,
    pub title: String,
    pub screen_item: u32,
    pub offset_ms: i32,
    pub notes: Option<Arc<KNotes>>,
    /// A note file on its way: how many parts, and those come so far.
    upload: Option<(u16, Vec<Option<String>>)>,
    pub notes_error: String,
}
#[derive(Clone, Debug)]
pub(crate) struct KaraokeAsk {
    pub actor: i32,
    pub name: String,
    pub song: u32,
    pub admitted: bool,
}
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(crate) enum KaraokePhase { Called, Singing, Voting, Result }
impl KaraokePhase {
    fn name(self) -> &'static str {
        match self { Self::Called => "called", Self::Singing => "singing", Self::Voting => "voting", Self::Result => "result" }
    }
}
#[derive(Clone, Debug)]
pub(crate) struct KaraokeRun {
    pub n: u32,
    pub actor: i32,
    pub name: String,
    pub song: u32,
    pub phase: KaraokePhase,
    pub since: u64,
    pub sung_until: u64,
    pub votes: BTreeMap<i32, u8>,
    pub marks: BTreeMap<i32, u8>,
    pub marked_at: u64,
    pub lines: BTreeMap<u16, u32>,
    pub last_line: Option<(u16, u32, u32)>,
    pub result: Option<KaraokeResult>,
    /// The result's line in the ledger: its seq and how many points it gave.
    pub booked: Option<(u64, i32)>,
}
#[derive(Clone, Debug, Serialize)]
pub(crate) struct JuryMark {
    pub actor: i32,
    pub name: String,
    pub mark: u8,
}
#[derive(Clone, Debug, Serialize)]
pub(crate) struct KaraokeResult {
    pub n: u32,
    pub actor: i32,
    pub name: String,
    pub title: String,
    /// Average stars times 100 (0 with no votes).
    pub stars: u32,
    pub votes: u32,
    /// The jury's marks and their average times 100, which then counts instead of the stars.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    pub jury: Vec<JuryMark>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub mark: Option<u32>,
    /// The notes' score, 0 to 10000; None without notes.
    pub pitch: Option<u32>,
    pub total: u32,
    pub points: u32,
}
#[derive(Clone, Debug)]
pub(crate) struct Karaoke {
    pub songs: Vec<KaraokeSong>,
    song_serial: u32,
    pub asks: Vec<KaraokeAsk>,
    pub run: Option<KaraokeRun>,
    run_serial: u32,
    pub delay_ms: u16,
    pub hush: u8,
    pub weight: u8,
    pub vote: bool,
    pub results: Vec<KaraokeResult>,
    reactions: std::collections::VecDeque<(i32, u8, u64)>,
    last_react: std::collections::HashMap<i32, u64>,
}
impl Default for Karaoke {
    fn default() -> Self {
        Self { songs: Vec::new(), song_serial: 0, asks: Vec::new(), run: None, run_serial: 0, delay_ms: KARAOKE_DEFAULT_DELAY_MS, hush: KARAOKE_DEFAULT_HUSH, weight: KARAOKE_DEFAULT_WEIGHT, vote: true, results: Vec::new(), reactions: Default::default(), last_react: Default::default() }
    }
}

/// The result of a song: the stars scaled to 0..10000 (5 stars = 10000), the notes' score, mixed by the host's weight
/// (the notes' share in percent). Without notes the stars alone; without votes the notes alone; with neither 0.
pub(crate) fn karaoke_total(stars_x100: u32, votes: u32, pitch: Option<u32>, weight: u8) -> u32 {
    karaoke_mix((votes > 0).then(|| (stars_x100 as u64 * KARAOKE_MAX_SCORE as u64 / 500) as u32), pitch, weight)
}
/// What people gave (the stars or the jury's marks, 0 to 10000) and the notes' score, by the host's weight.
fn karaoke_mix(people: Option<u32>, pitch: Option<u32>, weight: u8) -> u32 {
    match (pitch.map(|p| p.min(KARAOKE_MAX_SCORE)), people) {
        (Some(p), Some(s)) => ((p as u64 * weight as u64 + s as u64 * (100 - weight as u64) + 50) / 100) as u32,
        (p, s) => p.or(s).unwrap_or(0),
    }
}
fn karaoke_average(votes: &BTreeMap<i32, u8>) -> Option<u32> {
    let n = votes.len() as u32;
    (n > 0).then(|| (votes.values().map(|v| *v as u32).sum::<u32>() * 100 + n / 2) / n)
}

impl Room {
    fn karaoke_is_host(&self, actor: i32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        Ok(())
    }
    fn karaoke_song(&self, song: u32) -> Result<usize> {
        self.karaoke.songs.iter().position(|s| s.id == song).ok_or_else(|| "unknown_song".into())
    }
    /// Somebody is singing now (the hall is turned down, the screen runs late for the listeners).
    pub(crate) fn karaoke_singing(&self) -> bool {
        self.karaoke.run.as_ref().is_some_and(|r| r.phase == KaraokePhase::Singing)
    }
    /// The called or singing singer: they may pass a locked stage.
    pub(crate) fn karaoke_on_stage(&self, actor: i32) -> bool {
        self.karaoke.run.as_ref().is_some_and(|r| r.actor == actor && matches!(r.phase, KaraokePhase::Called | KaraokePhase::Singing))
    }
    /// How loud the hall's voices are heard: the host's own setting, and lower while somebody sings.
    pub(crate) fn effective_hush(&self) -> u8 {
        if self.karaoke_singing() { self.host_hall.hush.min(self.karaoke.hush) } else { self.host_hall.hush }
    }
    pub fn karaoke_command(&mut self, actor: i32, command: KaraokeCommand) -> Result<()> {
        let now = self.tick;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let (name, juror) = (p.name.clone(), p.role.kind == StageRole::Jury);
        match command {
            KaraokeCommand::Ask { song } => {
                self.karaoke_song(song)?;
                if let Some(a) = self.karaoke.asks.iter_mut().find(|a| a.actor == actor) {
                    if a.song == song { return Ok(()); }
                    a.song = song;
                } else {
                    if self.karaoke.asks.len() >= KARAOKE_ASKS { return Err("queue_full".into()); }
                    self.karaoke.asks.push(KaraokeAsk { actor, name, song, admitted: false });
                }
            }
            KaraokeCommand::Withdraw => {
                let before = self.karaoke.asks.len();
                self.karaoke.asks.retain(|a| a.actor != actor);
                if before == self.karaoke.asks.len() { return Err("not_asked".into()); }
            }
            KaraokeCommand::Vote { run, stars } => {
                if !(1..=5).contains(&stars) { return Err("invalid_stars".into()); }
                let r = self.karaoke.run.as_mut().ok_or("no_song")?;
                if r.n != run || r.phase != KaraokePhase::Voting { return Err("vote_closed".into()); }
                if r.actor == actor { return Err("own_song".into()); }
                if juror { return Err("jury_marks".into()); }
                if r.votes.insert(actor, stars) == Some(stars) { return Ok(()); }
            }
            KaraokeCommand::Judge { run, mark } => {
                if !(1..=10).contains(&mark) { return Err("invalid_mark".into()); }
                if !juror { return Err("jury_required".into()); }
                let r = self.karaoke.run.as_mut().ok_or("no_song")?;
                if r.n != run || r.phase != KaraokePhase::Voting { return Err("vote_closed".into()); }
                if r.actor == actor { return Err("own_song".into()); }
                if r.marks.insert(actor, mark) == Some(mark) { return Ok(()); }
                r.marked_at = self.tick;
            }
            KaraokeCommand::React { kind } => {
                if !(1..=2).contains(&kind) { return Err("invalid_reaction".into()); }
                if self.karaoke.run.is_none() { return Err("no_song".into()); }
                if self.karaoke.last_react.get(&actor).is_some_and(|t| now < t + KARAOKE_REACT_GAP_TICKS) { return Err("too_fast".into()); }
                self.karaoke.last_react.insert(actor, now);
                self.karaoke.reactions.push_back((actor, kind, now));
                while self.karaoke.reactions.len() > KARAOKE_REACT_KEEP { self.karaoke.reactions.pop_front(); }
            }
            KaraokeCommand::Pitch { run, line, points } => {
                let r = self.karaoke.run.as_ref().ok_or("no_song")?;
                if r.n != run || r.actor != actor { return Err("not_singing".into()); }
                let late = r.phase == KaraokePhase::Voting && now <= r.sung_until + KARAOKE_PITCH_GRACE_TICKS;
                if r.phase != KaraokePhase::Singing && !late { return Err("not_singing".into()); }
                let notes = self.karaoke.songs.iter().find(|s| s.id == r.song).and_then(|s| s.notes.clone()).ok_or("no_notes")?;
                let most = *notes.line_max.get(line as usize).ok_or("invalid_line")?;
                if points > most { return Err("too_many_points".into()); }
                let r = self.karaoke.run.as_mut().unwrap();
                if r.lines.contains_key(&line) { return Err("line_reported".into()); }
                r.lines.insert(line, points);
                r.last_line = Some((line, points, most));
            }
            other => return self.karaoke_host(actor, other),
        }
        self.revision += 1;
        Ok(())
    }
    fn karaoke_host(&mut self, actor: i32, command: KaraokeCommand) -> Result<()> {
        self.karaoke_is_host(actor)?;
        let now = self.tick;
        match command {
            KaraokeCommand::SongAdd { link, title, offset_ms } => {
                if self.karaoke.songs.len() >= KARAOKE_SONGS { return Err("list_full".into()); }
                let id = youtube_id(&link).or_else(|| if self.screen.vk { vk_id(&link) } else { None }).ok_or("invalid_link")?;
                let item = match self.screen.queue.iter().find(|i| i.id == id) {
                    Some(i) => i.item,
                    None => {
                        // The screen is full: the video of a song long gone makes room.
                        if self.screen.queue.len() >= SCREEN_QUEUE {
                            let old = self.screen_leftover().ok_or("screen_full")?;
                            self.screen.queue.retain(|i| i.item != old);
                        }
                        self.screen_command(actor, ScreenCommand::Add { link })?;
                        self.screen.queue.last_mut().ok_or("unknown_item")?.karaoke = true;
                        self.screen.serial
                    }
                };
                if self.karaoke.songs.iter().any(|s| s.screen_item == item) { return Err("already_listed".into()); }
                self.karaoke.song_serial += 1;
                let title = title.trim().chars().take(KARAOKE_TITLE).collect();
                self.karaoke.songs.push(KaraokeSong { id: self.karaoke.song_serial, title, screen_item: item, offset_ms: offset_ms.clamp(-60000, 60000), notes: None, upload: None, notes_error: String::new() });
            }
            KaraokeCommand::SongSet { song, title, offset_ms } => {
                let i = self.karaoke_song(song)?;
                if self.karaoke.run.as_ref().is_some_and(|r| r.song == song && matches!(r.phase, KaraokePhase::Singing | KaraokePhase::Voting)) { return Err("song_on".into()); }
                let s = &mut self.karaoke.songs[i];
                if let Some(t) = title { s.title = t.trim().chars().take(KARAOKE_TITLE).collect(); }
                if let Some(o) = offset_ms { s.offset_ms = o.clamp(-60000, 60000); }
            }
            KaraokeCommand::SongRemove { song } => {
                let i = self.karaoke_song(song)?;
                if self.karaoke.run.as_ref().is_some_and(|r| r.song == song && r.phase != KaraokePhase::Result) { return Err("song_on".into()); }
                let item = self.karaoke.songs.remove(i).screen_item;
                self.karaoke.asks.retain(|a| a.song != song);
                // Its video goes too, if it came in with the song: not one the host had queued, nor the one on the screen.
                let on = self.screen.current.is_some_and(|c| c.item == item) || self.karaoke.songs.iter().any(|s| s.screen_item == item);
                self.screen.queue.retain(|i| i.item != item || !i.karaoke || on);
            }
            KaraokeCommand::SongNotes { song, part, parts, text } => {
                let i = self.karaoke_song(song)?;
                if self.karaoke.run.as_ref().is_some_and(|r| r.song == song && matches!(r.phase, KaraokePhase::Singing | KaraokePhase::Voting)) { return Err("song_on".into()); }
                if parts == 0 || parts > KARAOKE_NOTES_PARTS || part >= parts || text.len() > KARAOKE_NOTES_PART * 4 || text.chars().count() > KARAOKE_NOTES_PART { return Err("invalid_notes".into()); }
                let s = &mut self.karaoke.songs[i];
                if part == 0 || s.upload.as_ref().is_none_or(|u| u.0 != parts) { s.upload = Some((parts, vec![None; parts as usize])); }
                let (_, got) = s.upload.as_mut().unwrap();
                got[part as usize] = Some(text);
                if got.iter().all(Option::is_some) {
                    let whole: String = got.iter().map(|p| p.as_deref().unwrap()).collect();
                    s.upload = None;
                    if whole.len() > KARAOKE_NOTES_MAX { s.notes_error = "too_long".into(); }
                    else {
                        match karaoke_parse(&whole) {
                            Ok(n) => { s.notes = Some(Arc::new(n)); s.notes_error.clear(); }
                            Err(e) => { s.notes_error = e; }
                        }
                    }
                } else {
                    return Ok(());
                }
            }
            KaraokeCommand::SongNotesClear { song } => {
                let i = self.karaoke_song(song)?;
                if self.karaoke.run.as_ref().is_some_and(|r| r.song == song && matches!(r.phase, KaraokePhase::Singing | KaraokePhase::Voting)) { return Err("song_on".into()); }
                let s = &mut self.karaoke.songs[i];
                s.notes = None; s.upload = None; s.notes_error.clear();
            }
            KaraokeCommand::Admit { actor: who, yes } => {
                let i = self.karaoke.asks.iter().position(|a| a.actor == who).ok_or("not_asked")?;
                if yes { self.karaoke.asks[i].admitted = true; } else { self.karaoke.asks.remove(i); }
            }
            KaraokeCommand::Move { actor: who, to } => {
                let i = self.karaoke.asks.iter().position(|a| a.actor == who).ok_or("not_asked")?;
                let a = self.karaoke.asks.remove(i);
                let to = to.min(self.karaoke.asks.len());
                self.karaoke.asks.insert(to, a);
            }
            KaraokeCommand::Call { actor: who } => {
                if self.karaoke.run.as_ref().is_some_and(|r| matches!(r.phase, KaraokePhase::Singing | KaraokePhase::Voting)) { return Err("song_on".into()); }
                let i = if who == 0 { self.karaoke.asks.iter().position(|a| a.admitted).ok_or("nobody_admitted")? } else { self.karaoke.asks.iter().position(|a| a.actor == who).ok_or("not_asked")? };
                if !self.karaoke.asks[i].admitted { return Err("not_admitted".into()); }
                if !self.players.contains_key(&self.karaoke.asks[i].actor) { return Err("not_joined".into()); }
                let a = self.karaoke.asks.remove(i);
                self.karaoke_song(a.song)?;
                // A song somebody had been called for and never sung goes back to the head of the queue.
                if let Some(r) = self.karaoke.run.take().filter(|r| r.phase == KaraokePhase::Called) {
                    self.karaoke.asks.insert(0, KaraokeAsk { actor: r.actor, name: r.name, song: r.song, admitted: true });
                }
                self.karaoke.run_serial += 1;
                self.karaoke.run = Some(KaraokeRun { n: self.karaoke.run_serial, actor: a.actor, name: a.name, song: a.song, phase: KaraokePhase::Called, since: now, sung_until: 0, votes: BTreeMap::new(), marks: BTreeMap::new(), marked_at: 0, lines: BTreeMap::new(), last_line: None, result: None, booked: None });
            }
            KaraokeCommand::Start => {
                let r = self.karaoke.run.as_ref().ok_or("nobody_called")?;
                if r.phase != KaraokePhase::Called { return Err("song_on".into()); }
                let item = self.karaoke.songs[self.karaoke_song(r.song)?].screen_item;
                self.screen_command(actor, ScreenCommand::Show { item })?;
                let r = self.karaoke.run.as_mut().unwrap();
                r.phase = KaraokePhase::Singing;
                r.since = now;
            }
            KaraokeCommand::Finish => {
                let r = self.karaoke.run.as_ref().ok_or("no_song")?;
                if r.phase != KaraokePhase::Singing { return Err("not_singing".into()); }
                let item = self.karaoke.songs.iter().find(|s| s.id == r.song).map(|s| s.screen_item);
                if self.screen.current.is_some_and(|c| Some(c.item) == item) { self.screen.current = None; }
                self.karaoke_sung();
            }
            KaraokeCommand::Cancel => {
                let r = self.karaoke.run.take().ok_or("no_song")?;
                let item = self.karaoke.songs.iter().find(|s| s.id == r.song).map(|s| s.screen_item);
                if r.phase == KaraokePhase::Singing && self.screen.current.is_some_and(|c| Some(c.item) == item) { self.screen.current = None; }
            }
            KaraokeCommand::Again => {
                let r = self.karaoke.run.as_ref().ok_or("no_song")?;
                if matches!(r.phase, KaraokePhase::Singing | KaraokePhase::Voting) { return Err("song_on".into()); }
                if !self.players.contains_key(&r.actor) { return Err("not_joined".into()); }
                let (who, name, song) = (r.actor, r.name.clone(), r.song);
                self.karaoke_song(song)?;
                self.karaoke.run_serial += 1;
                self.karaoke.run = Some(KaraokeRun { n: self.karaoke.run_serial, actor: who, name, song, phase: KaraokePhase::Called, since: now, sung_until: 0, votes: BTreeMap::new(), marks: BTreeMap::new(), marked_at: 0, lines: BTreeMap::new(), last_line: None, result: None, booked: None });
            }
            KaraokeCommand::Settings { delay_ms, hush, weight, vote } => {
                if delay_ms.is_some_and(|d| d > KARAOKE_DELAY_MAX_MS) || hush.is_some_and(|h| h > 100) || weight.is_some_and(|w| w > 100) { return Err("invalid_setting".into()); }
                if let Some(d) = delay_ms { self.karaoke.delay_ms = d; }
                if let Some(h) = hush { self.karaoke.hush = h; }
                if let Some(w) = weight { self.karaoke.weight = w; }
                if let Some(v) = vote { self.karaoke.vote = v; }
            }
            _ => unreachable!(),
        }
        self.revision += 1;
        Ok(())
    }
    /// The song is over (its video ended, or the host ended it): the vote, or the result at once with voting off.
    fn karaoke_sung(&mut self) {
        let now = self.tick;
        let vote = self.karaoke.vote;
        let Some(r) = self.karaoke.run.as_mut() else { return };
        r.sung_until = now;
        r.since = now;
        r.phase = KaraokePhase::Voting;
        if !vote { self.karaoke_close(); }
        self.revision += 1;
    }
    /// The vote is over: the result, into the singer's points.
    fn karaoke_close(&mut self) {
        let now = self.tick;
        let weight = self.karaoke.weight;
        let Some(r) = self.karaoke.run.as_mut() else { return };
        let song = self.karaoke.songs.iter().find(|s| s.id == r.song);
        let has_notes = song.is_some_and(|s| s.notes.is_some());
        let title = song.map(|s| self.screen.queue.iter().find(|i| i.item == s.screen_item).map_or_else(|| s.title.clone(), |i| if s.title.is_empty() { i.title.clone() } else { s.title.clone() })).unwrap_or_default();
        let votes = r.votes.len() as u32;
        let stars = karaoke_average(&r.votes).unwrap_or(0);
        let mark = karaoke_average(&r.marks);
        let decided = if r.marks.is_empty() { r.votes.len() } else { r.marks.len() };
        let jury = r.marks.iter().map(|(a, m)| JuryMark { actor: *a, name: self.players.get(a).map(|p| p.name.clone()).unwrap_or_default(), mark: *m }).collect();
        let pitch = has_notes.then(|| r.lines.values().sum::<u32>().min(KARAOKE_MAX_SCORE));
        let total = match mark {
            Some(m) => karaoke_mix(Some(m * KARAOKE_MAX_SCORE / 1000), pitch, weight),
            None => karaoke_total(stars, votes, pitch, weight),
        };
        let points = (total * KARAOKE_POINTS_AT_MAX + KARAOKE_MAX_SCORE / 2) / KARAOKE_MAX_SCORE;
        let result = KaraokeResult { n: r.n, actor: r.actor, name: r.name.clone(), title, stars, votes, jury, mark, pitch, total, points };
        r.phase = KaraokePhase::Result;
        r.since = now;
        r.result = Some(result.clone());
        let (who, add) = (r.actor, points as i32);
        // TODO(2.30 players): when red/230-players is merged, its per-player score list shows these points as they are
        // (quest.scores keyed by actor is the same path); nothing to switch here unless it adds a karaoke column.
        // (2.31 score ledger) The ONE call where karaoke points are added (merge note: keep it the only one).
        let seq = self.ledger.seq();
        if add > 0 { let _ = self.points_book(who, |was| (was + add).clamp(0, 9999), PointSource::new("karaoke", result.title.clone(), decided.to_string())); }
        let booked = self.ledger.entries().last().filter(|e| e.seq > seq).map(|e| (e.seq, e.delta));
        if let Some(r) = self.karaoke.run.as_mut() { r.booked = booked; }
        self.karaoke.results.insert(0, result);
        self.karaoke.results.truncate(KARAOKE_RESULTS);
        self.revision += 1;
    }
    /// Every tick (before the screen's own step, so a karaoke video ends the song rather than giving the screen to the
    /// next video in the queue).
    pub(crate) fn karaoke_step(&mut self) {
        let now = self.tick;
        if self.karaoke.reactions.front().is_some_and(|r| now > r.2 + KARAOKE_REACT_KEEP_TICKS) {
            while self.karaoke.reactions.front().is_some_and(|r| now > r.2 + KARAOKE_REACT_KEEP_TICKS) { self.karaoke.reactions.pop_front(); }
            self.revision += 1;
        }
        let Some(r) = self.karaoke.run.as_ref() else { return };
        match r.phase {
            KaraokePhase::Called => {}
            KaraokePhase::Singing => {
                let item = self.karaoke.songs.iter().find(|s| s.id == r.song).map(|s| s.screen_item);
                let on = self.screen.current.filter(|c| Some(c.item) == item);
                match on {
                    // Played to its end: off the screen (not on to the next video), and the vote.
                    Some(c) => {
                        let duration = self.screen.queue.iter().find(|i| i.item == c.item).map_or(0., |i| i.duration);
                        if c.running() && duration > 0. && c.position(now) >= duration - 0.02 {
                            self.screen.current = None;
                            self.karaoke_sung();
                        }
                    }
                    // Somebody took it off or put another video on.
                    None => if now > r.since + crate::ticks(1.) { self.karaoke_sung(); },
                }
            }
            KaraokePhase::Voting => {
                let eligible = self.players.keys().filter(|a| **a != r.actor).count();
                let everybody = eligible > 0 && r.votes.len() + r.marks.len() >= eligible && now >= r.sung_until + KARAOKE_PITCH_GRACE_TICKS
                    && (r.marks.is_empty() || now >= r.marked_at + KARAOKE_MARK_GRACE_TICKS);
                if now >= r.since + KARAOKE_VOTE_TICKS || everybody { self.karaoke_close(); }
            }
            KaraokePhase::Result => {
                if now == r.since + karaoke_hold_ticks(r.marks.len()) { self.revision += 1; }
                let reveal = if r.marks.is_empty() { 0 } else { KARAOKE_REVEAL_TICKS };
                if now >= r.since + KARAOKE_RESULT_TICKS + reveal { self.karaoke.run = None; self.revision += 1; }
            }
        }
    }
    /// While the vote is open, this player's say is taken back (they left, joined the jury or left it).
    pub(crate) fn karaoke_drop_vote(&mut self, actor: i32) {
        if let Some(r) = self.karaoke.run.as_mut().filter(|r| r.phase == KaraokePhase::Voting) {
            r.votes.remove(&actor);
            r.marks.remove(&actor);
        }
    }
    /// Who sings (or is called to sing: the song's start puts it on before the phase changes) to this item of the screen's queue, if it is a song's video.
    pub(crate) fn karaoke_singing_to(&self, item: u32) -> Option<i32> {
        let r = self.karaoke.run.as_ref().filter(|r| matches!(r.phase, KaraokePhase::Called | KaraokePhase::Singing))?;
        self.karaoke.songs.iter().any(|s| s.id == r.song && s.screen_item == item).then_some(r.actor)
    }
    pub(crate) fn karaoke_leave(&mut self, actor: i32) {
        self.karaoke_drop_vote(actor);
        self.karaoke.asks.retain(|a| a.actor != actor);
        self.karaoke.last_react.remove(&actor);
        if let Some(r) = self.karaoke.run.as_mut() {
            if r.actor == actor {
                match r.phase {
                    KaraokePhase::Called => self.karaoke.run = None,
                    KaraokePhase::Singing => {
                        let item = self.karaoke.songs.iter().find(|s| s.id == r.song).map(|s| s.screen_item);
                        if self.screen.current.is_some_and(|c| Some(c.item) == item) { self.screen.current = None; }
                        self.karaoke_sung();
                    }
                    _ => {}
                }
            }
        }
    }
    /// The run whose marks are being shown. Its points are booked already, but no snapshot tells of them yet.
    fn karaoke_held(&self) -> Option<&KaraokeRun> {
        self.karaoke.run.as_ref().filter(|r| r.phase == KaraokePhase::Result && self.tick < r.since + karaoke_hold_ticks(r.marks.len()))
    }
    /// The points not to be told yet: whose, how many and the seq of their ledger line.
    pub(crate) fn karaoke_held_points(&self) -> Option<(i32, i32, u64)> {
        self.karaoke_held().and_then(|r| r.booked.map(|(seq, points)| (r.actor, points, seq)))
    }
    pub(crate) fn karaoke_snapshot(&self) -> Value {
        let k = &self.karaoke;
        let held = self.karaoke_held().map(|r| r.n);
        let results: Vec<&KaraokeResult> = k.results.iter().filter(|r| Some(r.n) != held).collect();
        let songs: Vec<Value> = k.songs.iter().map(|s| {
            let item = self.screen.queue.iter().find(|i| i.item == s.screen_item);
            let state = item.map_or("gone", |i| match i.state { ScreenState::Preparing => "preparing", ScreenState::Ready => "ready", ScreenState::Error => "error" });
            json!({"id": s.id, "title": s.title, "item": s.screen_item, "video": item.map_or("", |i| i.title.as_str()), "duration": item.map_or(0., |i| i.duration),
                "source": item.map_or("youtube", |i| if i.source == ScreenSource::Vk { "vk" } else { "youtube" }), "state": state,
                "offset_ms": s.offset_ms, "notes": s.notes.as_ref().map(|n| json!({"lines": n.lines.len(), "title": n.title, "artist": n.artist})),
                "notes_error": s.notes_error, "uploading": s.upload.as_ref().map(|u| u.1.iter().filter(|p| p.is_some()).count())})
        }).collect();
        let asks: Vec<Value> = k.asks.iter().map(|a| json!({"actor": a.actor, "name": a.name, "song": a.song, "ok": a.admitted})).collect();
        let run = k.run.as_ref().map(|r| {
            let pitch: u32 = r.lines.values().sum();
            let mut v = json!({"n": r.n, "actor": r.actor, "name": r.name, "song": r.song, "phase": r.phase.name(), "since": r.since,
                "votes": r.votes.len(), "marked": r.marks.keys().collect::<Vec<_>>(), "pitch": pitch, "lines": r.lines.len()});
            if r.phase == KaraokePhase::Voting { v["vote_until"] = json!(r.since + KARAOKE_VOTE_TICKS); }
            if let Some((line, points, most)) = r.last_line { v["last_line"] = json!([line, points, most]); }
            if let Some(res) = &r.result { v["result"] = json!(res); }
            v
        });
        let reactions: Vec<Value> = k.reactions.iter().map(|(a, kind, t)| json!([a, kind, t])).collect();
        json!({"v": 1, "songs": songs, "asks": asks, "run": run, "delay_ms": k.delay_ms, "hush": k.hush, "weight": k.weight, "vote": k.vote,
            "results": results, "reactions": reactions, "max": KARAOKE_MAX_SCORE, "points_at_max": KARAOKE_POINTS_AT_MAX})
    }
    /// The notes of the song on (called or singing) for every client to draw its lyrics; null otherwise. A key of its own:
    /// the adapter patches the state key by key, so the notes travel once a song and not with every vote.
    pub(crate) fn karaoke_notes_snapshot(&self) -> Value {
        let Some(r) = self.karaoke.run.as_ref() else { return Value::Null };
        let Some(s) = self.karaoke.songs.iter().find(|s| s.id == r.song) else { return Value::Null };
        let Some(n) = s.notes.as_ref() else { return Value::Null };
        let lines: Vec<Value> = n.lines.iter().zip(&n.line_max).map(|(l, most)| json!([l.start, l.end, most, l.notes.iter().map(|x| json!([x.kind, x.start, x.len, x.pitch, x.text])).collect::<Vec<_>>()])).collect();
        json!({"song": s.id, "n": r.n, "bpm": n.bpm, "gap": n.gap, "offset_ms": s.offset_ms, "lines": lines})
    }
}

