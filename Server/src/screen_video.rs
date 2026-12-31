// The stage screen (2.19): streamed video on the hall's screen for everybody. The world keeps what is on the screen
// and one playhead for the whole room (a position at a tick), so every client and everybody who comes in later
// computes the same moment of the video. One thing at a time has the screen: the host's video (YouTube or VK Video
// (2.30), from the host's queue), the host's Plex film (another source on the same layer), or the operator's camera; whoever
// put it on takes it off, and the others are refused with a reason.
//
// The pictures and the sound are made outside the world by the screen fetcher (tools/screen/screen_fetcher.py): it
// fetches a video and encodes it into short segments as it goes, so a video starts within seconds and the rest is
// made while it plays. The world lists what it needs in <state>/screen/requests.json (the ids, and for the one on the
// screen where it is) and reads what has been made in <state>/screen/status.json: for each video its facts and which
// segments exist. Both files are handled on a thread of their own (ScreenLink): the tick never waits on a disk, a
// download or an encoder, and a fetcher that is missing, slow or dead only leaves the screen waiting for it.
//
// The world accepts an eleven-character YouTube id, a VK Video id it rebuilds itself (vk<owner>_<video>, digits only), or
// a host-selected id from the trusted Plex catalog; no player-provided URL or filesystem path is handed to a process.
// It waits for everybody (`waiting`) when the playhead would pass what has been made, and starts again once enough
// is ready ahead: all the clients stop and start together instead of each running dry on its own.
//
// (2.34.78) Before a video starts it also waits a little for the players: each client that can (`able`) says how much of the
// first seconds it has (`load`), and the start comes when all of them have it, after SCREEN_WAIT at the latest, or at once
// when the host says so (`force`, or `wait` off for the evening). Only a karaoke singer is waited for without an end: a
// song cannot begin without them. Who comes later joins at the room's moment. What the fetcher is doing (`screen_work`)
// and who still has no picture (`screen_net`) are keys that never touch `revision`: they ride the once-a-second state.

/// The most videos a queue holds.
pub const SCREEN_QUEUE: usize = 20;
/// The playhead starts this long after the segments are there (1.5 s), so that every client has fetched its first ones.
const SCREEN_LEAD_TICKS: u64 = crate::ticks(1.5);
/// After a seek or a stall, inside what is already made (0.5 s).
const SCREEN_SEEK_LEAD_TICKS: u64 = crate::ticks(0.5);
/// Before a video starts, the most the room waits for players who are still loading it.
pub const SCREEN_WAIT_TICKS: u64 = crate::ticks(8.);
/// The start's lead when everybody has said they have the first seconds.
const SCREEN_ALL_LEAD_TICKS: u64 = crate::ticks(0.75);
/// A player without the picture this long is news for the hosts.
const SCREEN_STUCK_TICKS: u64 = crate::ticks(10.);
/// After «try again» the fetcher's old refusal is not believed for this long.
const SCREEN_AGAIN_TICKS: u64 = crate::ticks(3.);
/// Why a client has no picture, in its own word; anything else reads "loading".
const SCREEN_WHY: [&str; 6] = ["loading", "slow", "no_server", "busy", "picture", "off"];
/// How much must be made ahead of the playhead before it runs (or runs again after a stall), seconds.
const SCREEN_AHEAD: f64 = 6.;
/// The longest jump of one seek, seconds.
const SCREEN_SEEK_LIMIT: f32 = 600.;
/// The fetcher writes its status at least this often; older than this it counts as gone.
const SCREEN_FETCHER_STALE: f64 = 20.;
const SCREEN_DEFAULT_VOLUME: u8 = 80;
/// Segment lengths the world accepts from the fetcher, seconds.
const SCREEN_SEGMENT: std::ops::RangeInclusive<f64> = 0.5..=10.;

#[derive(Clone, Debug, Deserialize)]
#[serde(tag = "do", rename_all = "snake_case", deny_unknown_fields)]
pub enum ScreenCommand {
    /// Host: queue a YouTube link (youtube.com/watch?v=, youtu.be/, youtube.com/shorts/, m.youtube.com) or a VK Video
    /// link (vk.com, vk.ru, vkvideo.ru: /video<owner>_<id>, /clip.., ?z=video.., video_ext.php?oid=&id=).
    Add { link: String },
    Film { id: String },
    /// Host: put a queued video on the screen, from its beginning (it starts as soon as its first segments exist).
    Show { item: u32 },
    Pause,
    Resume,
    /// This many seconds forward (negative: back) from where the video is now.
    Seek { seconds: f32 },
    /// Absolute position, bound to the item the host was looking at.
    SeekTo { at: f64, item: u32 },
    /// The next playable video in the queue after the one on the screen (the first one when the screen is free).
    Next,
    /// Take a video out of the queue (off the screen too, if it is there).
    Remove { item: u32 },
    /// (2.34.91) Host: empty the queue, but for the video on the screen and those of the karaoke's songs.
    Clear,
    /// Take the video off the screen; it stays in the queue.
    Stop,
    /// How loud the hall's loudspeakers play the video, 0 to 100.
    Volume { percent: u8 },
    /// Anybody: this client plays the item on the screen in step (ok), or cannot (!ok).
    Ready { item: u32, ok: bool },
    /// (2.34.78) Anybody: this client reports how it loads (`load`), so it may be waited for.
    Able,
    /// Anybody: `pct` of the seconds ahead are here; ok: enough to play (or playing in step); why: one of SCREEN_WHY.
    Load { item: u32, pct: u8, ok: bool, #[serde(default)] why: String },
    /// Host: start now, for those who have it; the others come in when they do.
    Force,
    /// Host: whether a start waits for the players at all.
    Wait { on: bool },
    /// Host: have the fetcher try a refused video again.
    Again { item: u32 },
    /// (2.37, screen_wishes.rs) Anybody: suggest a video by its link; take one's own suggestion back.
    Wish { link: String },
    WishBack { n: u32 },
    /// Host: a suggestion into the queue, onto the screen, or not tonight; all of them away; whether any are taken.
    WishQueue { n: u32 },
    WishShow { n: u32 },
    WishNo { n: u32 },
    WishClear,
    Wishes { on: bool },
}

/// What the fetcher says (status.json). Everything in it is checked before it reaches a client.
#[derive(Clone, Debug, Default, Deserialize)]
pub struct FetchStatus {
    #[serde(default)]
    pub films: BTreeMap<String, String>,
    /// Where clients fetch segments: <base><key>/v<n>.webm and <base><key>/a<n>.opk.
    #[serde(default)]
    pub base: String,
    /// Unix seconds of the fetcher's last word.
    #[serde(default)]
    pub alive: f64,
    #[serde(default)]
    pub videos: BTreeMap<String, FetchVideo>,
    /// The link sources this fetcher handles (2.30: "vk"); an older fetcher says nothing and takes YouTube only.
    #[serde(default)]
    pub sources: Vec<String>,
    /// (2.34.78) Every address clients may fetch from, in the order to try; `base` is the one older clients use.
    #[serde(default)]
    pub bases: Vec<String>,
    /// The paid spare way is used up: a calm word for the hosts, nothing else changes.
    #[serde(default)]
    pub spare_used: bool,
    /// (2.37) Title and picture of every id asked for, before anything of the video.
    #[serde(default)]
    pub cards: BTreeMap<String, FetchCard>,
}
#[derive(Clone, Debug, Default, Deserialize)]
pub struct FetchVideo {
    /// resolving, ready (facts known, segments being made or made), error.
    #[serde(default)]
    pub state: String,
    #[serde(default)]
    pub title: String,
    #[serde(default)]
    pub duration: f64,
    #[serde(default)]
    pub error: String,
    /// The folder of this video's segments under the base: <id>-<profile>.
    #[serde(default)]
    pub key: String,
    /// Seconds a segment.
    #[serde(default)]
    pub seg: f64,
    /// The segments that exist, as [first, end) runs of indices.
    #[serde(default)]
    pub have: Vec<[u32; 2]>,
    /// (2.34.78) What it is doing: lookup, download, convert, wait (between two tries), queued, ready, error.
    #[serde(default)]
    pub phase: String,
    /// Percent of the source downloaded, where its size is known.
    #[serde(default)]
    pub pct: Option<u8>,
    /// Tries without success so far, why the last one failed (a word of SCREEN_ERRORS), seconds to the next.
    #[serde(default)]
    pub tries: u32,
    #[serde(default)]
    pub last: String,
    #[serde(default)]
    pub next: Option<u32>,
    /// The way it comes: "spare" or "usual".
    #[serde(default)]
    pub via: String,
    /// A small picture (l<n>.webm) is beside every big one.
    #[serde(default)]
    pub small: bool,
}
const SCREEN_PHASES: [&str; 7] = ["lookup", "download", "convert", "wait", "queued", "ready", "error"];
/// Why a video cannot be played, as the fetcher says it; anything else reads "failed".
/// (2.30: login_required — VK shows it only to a signed-in account; unreachable — the server cannot reach the site.)
const SCREEN_ERRORS: [&str; 21] = ["live", "upcoming", "age_restricted", "private", "members_only", "unavailable", "too_long", "download_failed", "convert_failed", "no_space", "timeout", "failed", "no_formats", "geo_blocked", "plex_unavailable", "plex_unsupported", "login_required", "unreachable", "site_refused", "stalled", "bot_check"];
/// The sources this world takes, in the screen's snapshot: a client offers VK links only where "vk" is listed, and
/// the world lists (and takes) it only once its fetcher has said it handles VK: a 2.29 fetcher would drop VK ids and
/// leave them «preparing» for ever.
const SCREEN_SOURCES: [&str; 3] = ["youtube", "vk", "plex"];

#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum ScreenState { Preparing, Ready, Error }
/// Where a video comes from; who may run it follows from it (YouTube, VK: the host; a film: the host).
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum ScreenSource { Youtube, Vk, Plex }
impl ScreenSource {
    fn role(self) -> StageRole { StageRole::Host }
    fn refusal(self) -> &'static str { "host_required" }
    /// The end of a video goes on within one lane: links (YouTube and VK together) or films.
    fn film(self) -> bool { self == ScreenSource::Plex }
}
#[derive(Clone, Debug)]
struct ScreenItem {
    item: u32,
    source: ScreenSource,
    id: String,
    title: String,
    duration: f64,
    state: ScreenState,
    error: String,
    key: String,
    seg: f64,
    have: Vec<[u32; 2]>,
    /// Who plays it in step (ready) or cannot (failed), while it is on the screen.
    ready: std::collections::BTreeSet<i32>,
    failed: std::collections::BTreeSet<i32>,
    /// What the fetcher is doing with it, for the hosts (screen_work); its small picture; the host's tries again.
    work: Value,
    small: bool,
    again: u32,
    again_at: Option<u64>,
    /// It came in with a karaoke song, and goes with it.
    karaoke: bool,
    /// <base><id>-card/poster.jpg is there.
    poster: bool,
}
impl ScreenItem {
    fn new(item: u32, source: ScreenSource, id: String) -> Self {
        Self { item, source, id, title: String::new(), duration: 0., state: ScreenState::Preparing, error: String::new(), key: String::new(), seg: 0., have: Vec::new(), ready: Default::default(), failed: Default::default(), work: Value::Null, small: false, again: 0, again_at: None, karaoke: false, poster: false }
    }
    fn segments(&self) -> u32 { if self.seg > 0. && self.duration > 0. { (self.duration / self.seg).ceil() as u32 } else { 0 } }
    fn complete(&self) -> bool { let n = self.segments(); n > 0 && self.have.iter().any(|r| r[0] == 0 && r[1] >= n) }
    /// How far from `at` (seconds) the segments are there without a gap: the end of that stretch, or None.
    fn made_to(&self, at: f64) -> Option<f64> {
        if self.seg <= 0. || self.duration <= 0. { return None; }
        let k = (at.max(0.) / self.seg).floor() as u32;
        self.have.iter().find(|r| r[0] <= k && k < r[1]).map(|r| (r[1] as f64 * self.seg).min(self.duration))
    }
    /// Percent of the video made.
    fn made(&self) -> u8 {
        let n = self.segments();
        if n == 0 { return 0; }
        let have: u32 = self.have.iter().map(|r| r[1].min(n).saturating_sub(r[0])).sum();
        (have as f64 * 100. / n as f64).floor().min(100.) as u8
    }
}
#[derive(Clone, Copy, Debug, PartialEq)]
struct ScreenPlay {
    item: u32,
    /// The host means it to run (not paused).
    playing: bool,
    /// Held for everybody until enough is made ahead of `at`.
    waiting: bool,
    /// The position `at` (seconds) holds at this tick; while running it goes on from there with the ticks.
    tick: u64,
    at: f64,
    /// Its first start: enough is made since this tick, and the players are waited for.
    gate: Option<u64>,
    /// The host does not want to wait for them.
    forced: bool,
}
impl ScreenPlay {
    fn running(&self) -> bool { self.playing && !self.waiting }
    fn position(&self, tick: u64) -> f64 {
        if self.running() { self.at + tick.saturating_sub(self.tick) as f64 / TICK_HZ as f64 } else { self.at }
    }
}
#[derive(Debug)]
pub(crate) struct Screen {
    queue: Vec<ScreenItem>,
    films: BTreeMap<String, String>,
    serial: u32,
    current: Option<ScreenPlay>,
    volume: u8,
    base: String,
    fetcher_seen: bool,
    /// The fetcher has said it handles VK (kept while it is quiet for a moment).
    vk: bool,
    bases: Vec<String>,
    spare_used: bool,
    /// A start waits for the players (the host's setting).
    wait: bool,
    /// Who reports how they load; what they said of the video on the screen; since when they are without it.
    able: std::collections::BTreeSet<i32>,
    loads: BTreeMap<i32, ScreenLoad>,
    without: BTreeMap<i32, u64>,
    /// What the guests suggest (screen_wishes.rs).
    wishes: Wishes,
}
#[derive(Clone, Debug)]
struct ScreenLoad { item: u32, pct: u8, ok: bool, why: &'static str }
impl Default for Screen {
    fn default() -> Self {
        Self { queue: Vec::new(), films: BTreeMap::new(), serial: 0, current: None, volume: SCREEN_DEFAULT_VOLUME, base: String::new(), fetcher_seen: false, vk: false, bases: Vec::new(), spare_used: false, wait: true, able: Default::default(), loads: BTreeMap::new(), without: BTreeMap::new(), wishes: Wishes::default() }
    }
}

/// The video's id in a YouTube link, or None. Only youtube.com (www., m.) and youtu.be, over http(s) or without a
/// scheme; the id is exactly eleven of A-Z a-z 0-9 _ - and ends the path or meets ? & # /.
pub fn youtube_id(link: &str) -> Option<String> {
    let link = link.trim();
    if link.is_empty() || link.len() > 300 || !link.bytes().all(|b| b.is_ascii_graphic()) {
        return None;
    }
    let rest = link.strip_prefix("https://").or_else(|| link.strip_prefix("http://")).unwrap_or(link);
    let host_end = rest.find(['/', '?', '#']).unwrap_or(rest.len());
    let host = rest[..host_end].to_ascii_lowercase();
    let path_and_query = &rest[host_end..];
    let (path, query) = match path_and_query.find('?') {
        Some(q) => (&path_and_query[..q], path_and_query[q + 1..].split('#').next().unwrap_or("")),
        None => (path_and_query.split('#').next().unwrap_or(""), ""),
    };
    fn take(candidate: &str) -> Option<String> {
        let end = candidate.find(['?', '&', '#', '/']).unwrap_or(candidate.len());
        let id = &candidate[..end];
        (id.len() == 11 && id.bytes().all(|b| b.is_ascii_alphanumeric() || b == b'_' || b == b'-')).then(|| id.to_string())
    }
    match host.as_str() {
        "youtu.be" | "www.youtu.be" => take(path.strip_prefix('/')?),
        "youtube.com" | "www.youtube.com" | "m.youtube.com" => {
            if path == "/watch" || path == "/watch/" {
                query.split('&').find_map(|pair| pair.strip_prefix("v=")).and_then(take)
            } else {
                take(path.strip_prefix("/shorts/")?)
            }
        }
        _ => None,
    }
}
/// The VK Video in a link as "vk<owner>_<video>" (owner negative for a community), or None. Only vk.com, vk.ru and
/// vkvideo.ru (www., m., new., vksport.vkvideo.ru), over http(s) or without a scheme, and only these shapes:
/// /video<owner>_<id> and /clip<owner>_<id> as the last part of the path (also /playlist/../video..), ?z=video<owner>_<id>
/// or ?z=clip.. on any page, and video_ext.php?oid=<owner>&id=<id>. Both numbers are digits only (1-15, not zero) and
/// come back without leading zeros: the fetcher rebuilds the address from them, nothing else of the link is used
/// (a list= or hash= is dropped: only videos anybody may watch play).
pub fn vk_id(link: &str) -> Option<String> {
    let link = link.trim();
    if link.is_empty() || link.len() > 300 || !link.bytes().all(|b| b.is_ascii_graphic()) {
        return None;
    }
    let rest = link.strip_prefix("https://").or_else(|| link.strip_prefix("http://")).unwrap_or(link);
    let host_end = rest.find(['/', '?', '#']).unwrap_or(rest.len());
    let host = rest[..host_end].to_ascii_lowercase();
    if !matches!(host.as_str(), "vk.com" | "www.vk.com" | "m.vk.com" | "new.vk.com" | "vk.ru" | "www.vk.ru" | "m.vk.ru"
        | "vkvideo.ru" | "www.vkvideo.ru" | "m.vkvideo.ru" | "vksport.vkvideo.ru") {
        return None;
    }
    let path_and_query = &rest[host_end..];
    let (path, query) = match path_and_query.find('?') {
        Some(q) => (&path_and_query[..q], path_and_query[q + 1..].split('#').next().unwrap_or("")),
        None => (path_and_query.split('#').next().unwrap_or(""), ""),
    };
    fn number(digits: &str) -> Option<u64> {
        (!digits.is_empty() && digits.len() <= 15 && digits.bytes().all(|b| b.is_ascii_digit())).then(|| digits.parse().ok()).flatten().filter(|n| *n > 0)
    }
    fn make(owner: &str, id: &str) -> Option<String> {
        let (minus, digits) = match owner.strip_prefix('-') { Some(d) => ("-", d), None => ("", owner) };
        Some(format!("vk{minus}{}_{}", number(digits)?, number(id)?))
    }
    /// video<owner>_<id> or clip<owner>_<id>, all of `part`.
    fn pair(part: &str) -> Option<String> {
        let rest = part.strip_prefix("video").or_else(|| part.strip_prefix("clip"))?;
        let (owner, id) = rest.split_once('_')?;
        make(owner, id)
    }
    let param = |name: &str| query.split('&').find_map(|kv| kv.strip_prefix(name)?.strip_prefix('='));
    if path == "/video_ext.php" {
        return make(param("oid")?, param("id")?);
    }
    let parts: Vec<&str> = path.split('/').filter(|p| !p.is_empty()).collect();
    if !path.is_empty() && !path.starts_with('/') || path.contains("//") || parts.len() > 4
        || !parts.iter().all(|p| p.bytes().all(|b| b.is_ascii_alphanumeric() || matches!(b, b'_' | b'-' | b'@' | b'.'))) {
        return None;
    }
    if let Some(found) = parts.last().and_then(|last| pair(last)) {
        return Some(found);
    }
    // ?z=video-77521_162222515%2Fclub77521: the video up to its first / (or %2F).
    let z = param("z")?;
    let end = z.find(['/', '%']).unwrap_or(z.len());
    pair(&z[..end])
}
fn screen_title(title: &str) -> String {
    let clean: String = title.chars().map(|c| if c.is_control() { ' ' } else { c }).collect::<String>().split_whitespace().collect::<Vec<_>>().join(" ");
    clean.chars().take(100).collect()
}
fn screen_base_ok(base: &str) -> bool {
    base.len() <= 200 && (base.starts_with("https://") || base.starts_with("http://")) && base.ends_with('/')
        && base.bytes().all(|b| b.is_ascii_graphic() && !matches!(b, b'"' | b'\'' | b'<' | b'>' | b'\\' | b'?' | b'#' | b'%'))
}
/// <id>-<profile>: the id, a dash, 1-16 of a-z 0-9.
fn screen_key_ok(key: &str, id: &str) -> bool {
    key.len() > id.len()+1 && key.len() <= id.len()+17 && key.starts_with(id) && key.as_bytes()[id.len()] == b'-'
        && key[id.len()+1..].bytes().all(|b| b.is_ascii_lowercase() || b.is_ascii_digit())
}
/// The runs of segments, checked: in order, apart, within the video, at most 64 of them.
fn screen_have(have: &[[u32; 2]], segments: u32) -> Vec<[u32; 2]> {
    let mut out: Vec<[u32; 2]> = Vec::new();
    for r in have.iter().take(64) {
        let (a, b) = (r[0], r[1].min(segments));
        if a >= b || out.last().is_some_and(|l| a <= l[1]) { continue; }
        out.push([a, b]);
    }
    out
}

impl Room {
    fn screen_item(&self, item: u32) -> Result<usize> {
        self.screen.queue.iter().position(|i| i.item == item).ok_or_else(|| "unknown_item".into())
    }
    /// The video on the screen and where it is now, in seconds.
    pub fn screen_position(&self) -> Option<(u32, f64)> {
        self.screen.current.map(|c| (c.item, c.position(self.tick)))
    }
    /// Somebody's video has the screen (the operator's camera then stays off it).
    pub fn screen_busy(&self) -> bool {
        self.screen.current.is_some()
    }
    fn screen_put(&mut self, index: usize) -> Result<()> {
        if self.broadcast != 0 { return Err("screen_operator".into()); }
        let entry = &mut self.screen.queue[index];
        if entry.state == ScreenState::Error { return Err("video_error".into()); }
        entry.ready.clear();
        entry.failed.clear();
        self.screen.current = Some(ScreenPlay { item: entry.item, playing: true, waiting: true, tick: self.tick, at: 0., gate: None, forced: false });
        self.screen.loads.clear();
        self.screen.without.clear();
        self.screen_flow();
        Ok(())
    }
    pub fn screen_command(&mut self, actor: i32, command: ScreenCommand) -> Result<()> {
        let kind = self.players.get(&actor).ok_or("not_joined")?.role.kind;
        if let ScreenCommand::Ready { item, ok } = command {
            if self.screen.current.is_none_or(|c| c.item != item) { return Err("not_on_screen".into()); }
            let index = self.screen_item(item)?;
            let entry = &mut self.screen.queue[index];
            let changed = if ok { entry.failed.remove(&actor) | entry.ready.insert(actor) } else { entry.ready.remove(&actor) | entry.failed.insert(actor) };
            if changed { self.revision += 1; }
            return Ok(());
        }
        match &command {
            ScreenCommand::Wish { .. } | ScreenCommand::WishBack { .. } | ScreenCommand::WishQueue { .. } | ScreenCommand::WishShow { .. } | ScreenCommand::WishNo { .. } | ScreenCommand::WishClear | ScreenCommand::Wishes { .. } => return self.wish_command(actor, command),
            ScreenCommand::Able => { self.screen.able.insert(actor); return Ok(()); }
            ScreenCommand::Load { item, pct, ok, why } => {
                // (No `revision` here: sixty clients report every second.)
                if self.screen.current.is_none_or(|c| c.item != *item) { return Err("not_on_screen".into()); }
                let index = self.screen_item(*item)?;
                let why = SCREEN_WHY.iter().find(|w| *w == why).copied().unwrap_or("loading");
                self.screen.able.insert(actor);
                self.screen.loads.insert(actor, ScreenLoad { item: *item, pct: (*pct).min(100), ok: *ok, why });
                let entry = &mut self.screen.queue[index];
                if *ok { entry.failed.remove(&actor); entry.ready.insert(actor); self.screen.without.remove(&actor); } else { entry.ready.remove(&actor); }
                return Ok(());
            }
            ScreenCommand::Force | ScreenCommand::Wait { .. } | ScreenCommand::Again { .. } => {
                if kind != StageRole::Host { return Err("host_required".into()); }
                match command {
                    ScreenCommand::Force => { self.screen.current.as_mut().ok_or("no_video")?.forced = true; self.screen_flow(); }
                    ScreenCommand::Wait { on } => { self.screen.wait = on; self.screen_flow(); }
                    ScreenCommand::Again { item } => {
                        let (index, now) = (self.screen_item(item)?, self.tick);
                        let entry = &mut self.screen.queue[index];
                        if entry.state != ScreenState::Error { return Err("not_failed".into()); }
                        (entry.state, entry.again, entry.again_at, entry.work) = (ScreenState::Preparing, entry.again + 1, Some(now), Value::Null);
                        entry.error.clear();
                    }
                    _ => unreachable!(),
                }
                self.revision += 1;
                return Ok(());
            }
            _ => {}
        }
        // Each queue item and the active screen are controlled by their source's role.
        let source = match &command {
            ScreenCommand::Film { .. } => ScreenSource::Plex,
            // (Youtube here stands for both link sources: same role, same lane; the link decides which below.)
            ScreenCommand::Add { .. } => ScreenSource::Youtube,
            ScreenCommand::Show { item } | ScreenCommand::Remove { item } => self.screen.queue[self.screen_item(*item)?].source,
            _ => self.screen.current.and_then(|c| self.screen.queue.iter().find(|i| i.item == c.item)).map(|i| i.source).unwrap_or(if kind == StageRole::Operator { ScreenSource::Plex } else { ScreenSource::Youtube }),
        };
        if let ScreenCommand::Show { .. } = command {
            if let Some(current) = self.screen.current.and_then(|c| self.screen.queue.iter().find(|i| i.item == c.item)) {
                if current.source.role() != kind { return Err(current.source.refusal().into()); }
            }
        }
        if kind != source.role() { return Err(source.refusal().into()); }
        let now = self.tick;
        match command {
            ScreenCommand::Ready { .. } | ScreenCommand::Able | ScreenCommand::Load { .. } | ScreenCommand::Force | ScreenCommand::Wait { .. } | ScreenCommand::Again { .. } => unreachable!(),
            ScreenCommand::Wish { .. } | ScreenCommand::WishBack { .. } | ScreenCommand::WishQueue { .. } | ScreenCommand::WishShow { .. } | ScreenCommand::WishNo { .. } | ScreenCommand::WishClear | ScreenCommand::Wishes { .. } => unreachable!(),
            ScreenCommand::Add { link } | ScreenCommand::Film { id: link } => {
                let (source, id) = if source == ScreenSource::Plex {
                    if !self.screen.films.contains_key(&link) { return Err("unknown_film".into()); } (source, link)
                } else if let Some(id) = youtube_id(&link) { (ScreenSource::Youtube, id) } else if self.screen.vk { (ScreenSource::Vk, vk_id(&link).ok_or("invalid_link")?) } else { return Err("invalid_link".into()) };
                if self.screen.queue.iter().any(|i| i.id == id) { return Err("already_queued".into()); }
                if self.screen.queue.len() >= SCREEN_QUEUE { return Err("queue_full".into()); }
                self.screen.serial += 1;
                self.wish_queued(&id, self.screen.serial);
                self.screen.queue.push(ScreenItem::new(self.screen.serial, source, id));
            }
            ScreenCommand::Show { item } => {
                let index = self.screen_item(item)?;
                self.screen_put(index)?;
            }
            ScreenCommand::Pause => {
                let c = self.screen.current.as_mut().ok_or("no_video")?;
                if c.playing { *c = ScreenPlay { playing: false, tick: now, at: c.position(now), ..*c }; }
            }
            ScreenCommand::Resume => {
                let c = self.screen.current.as_mut().ok_or("no_video")?;
                if !c.playing { *c = ScreenPlay { playing: true, waiting: true, tick: now, ..*c }; }
                self.screen_flow();
            }
            ScreenCommand::Seek { seconds } => {
                if !seconds.is_finite() || seconds.abs() > SCREEN_SEEK_LIMIT { return Err("invalid_seek".into()); }
                let c = self.screen.current.ok_or("no_video")?;
                let duration = self.screen.queue.iter().find(|i| i.item == c.item).map_or(0., |i| i.duration);
                // Not past the last second: a seek is never the end of the video by itself.
                let at = (c.position(now) + seconds as f64).clamp(0., (duration - 1.).max(0.));
                self.screen.current = Some(ScreenPlay { tick: now, at, waiting: c.playing, ..c });
                self.screen_flow();
            }
            ScreenCommand::SeekTo { at, item } => {
                if !at.is_finite() || at < 0. { return Err("invalid_seek".into()); }
                let c = self.screen.current.ok_or("no_video")?;
                if c.item != item { return Err("unknown_item".into()); }
                let duration = self.screen.queue.iter().find(|i| i.item == c.item).map_or(0., |i| i.duration);
                let at = at.min((duration - 1.).max(0.));
                self.screen.current = Some(ScreenPlay { tick: now, at, waiting: c.playing, ..c });
                self.screen_flow();
            }
            ScreenCommand::Next => {
                let from = self.screen.current.and_then(|c| self.screen.queue.iter().position(|i| i.item == c.item));
                // (2.34.30) The next row of the queue, a link or a film, of those this role may show: one role runs both
                // now, and keeping to links on a free screen refused a queue of films only.
                let next = self.screen.queue.iter().enumerate().skip(from.map_or(0, |f| f + 1)).find(|(_, i)| i.state != ScreenState::Error && i.source.role() == kind).map(|(n, _)| n);
                match next {
                    Some(n) => self.screen_put(n)?,
                    None => return Err("no_next_video".into()),
                }
            }
            ScreenCommand::Remove { item } => {
                let index = self.screen_item(item)?;
                self.screen.queue.remove(index);
                if self.screen.current.is_some_and(|c| c.item == item) { self.screen.current = None; }
            }
            ScreenCommand::Clear => {
                let before = self.screen.queue.len();
                let songs = &self.karaoke.songs;
                let on = self.screen.current.map(|c| c.item);
                self.screen.queue.retain(|i| Some(i.item) == on || songs.iter().any(|s| s.screen_item == i.item));
                if self.screen.queue.len() == before { return Ok(()); }
            }
            ScreenCommand::Stop => {
                self.screen.current.take().ok_or("no_video")?;
            }
            ScreenCommand::Volume { percent } => {
                if percent > 100 { return Err("invalid_volume".into()); }
                self.screen.volume = percent;
            }
        }
        self.revision += 1;
        Ok(())
    }
    /// The oldest video that came in with a karaoke song no longer listed, and is not on the screen: nobody asked for it.
    fn screen_leftover(&self) -> Option<u32> {
        let on = self.screen.current.map(|c| c.item);
        self.screen.queue.iter().find(|i| i.karaoke && Some(i.item) != on && !self.karaoke.songs.iter().any(|s| s.screen_item == i.item)).map(|i| i.item)
    }
    /// Hold everybody when the playhead would pass what is made; go on when enough is made ahead. Changes `revision`
    /// only when it changes something.
    fn screen_flow(&mut self) {
        let Some(c) = self.screen.current else { return };
        if !c.playing { return; }
        let Some(entry) = self.screen.queue.iter().find(|i| i.item == c.item) else { return };
        let at = c.position(self.tick);
        let made = entry.made_to(at);
        let end = entry.duration;
        if c.waiting {
            // Ready from here: enough ahead, or everything up to the end.
            let enough = made.is_some_and(|m| m >= (at + SCREEN_AHEAD).min(end) - 1e-6);
            // (A video refused halfway still plays what is made of it.)
            if (entry.state == ScreenState::Ready || entry.state == ScreenState::Error && at > 0.01) && enough {
                // From the very beginning the clients have nothing yet; inside a video they mostly have it.
                let lead = if at < 0.01 {
                    let pending = self.screen_pending(c.item);
                    let singer = self.screen_singer(c.item).filter(|a| pending.contains(a));
                    let Some(since) = c.gate else {
                        // The first moment it could start: from here the players are waited for.
                        if !pending.is_empty() && !c.forced && (self.screen.wait || singer.is_some()) {
                            self.screen.current = Some(ScreenPlay { gate: Some(self.tick), ..c });
                            self.revision += 1;
                            return;
                        }
                        return self.screen_start(c, at, SCREEN_LEAD_TICKS);
                    };
                    if !pending.is_empty() && !c.forced && (singer.is_some() || self.screen.wait && self.tick < since + SCREEN_WAIT_TICKS) { return; }
                    if pending.is_empty() && self.players.keys().all(|a| self.screen.able.contains(a)) { SCREEN_ALL_LEAD_TICKS } else { SCREEN_LEAD_TICKS }
                } else { SCREEN_SEEK_LEAD_TICKS };
                self.screen_start(c, at, lead);
            }
        } else if made.is_none_or(|m| m < end && at >= m - 0.25) {
            // Ran into what is not made yet: everybody holds here.
            self.screen.current = Some(ScreenPlay { waiting: true, tick: self.tick, at: made.map_or(at, |m| at.min(m)), ..c });
            self.revision += 1;
        }
    }
    fn screen_start(&mut self, c: ScreenPlay, at: f64, lead: u64) {
        self.screen.current = Some(ScreenPlay { waiting: false, tick: self.tick + lead, at, gate: None, ..c });
        self.revision += 1;
    }
    /// Who reports how they load and does not have the video on the screen yet.
    fn screen_pending(&self, item: u32) -> Vec<i32> {
        self.screen.able.iter().filter(|a| self.players.contains_key(a) && !self.screen.loads.get(a).is_some_and(|l| l.item == item && l.ok)).copied().collect()
    }
    /// The one singing to this video, who has to have it.
    fn screen_singer(&self, item: u32) -> Option<i32> {
        self.karaoke_singing_to(item).filter(|a| self.screen.able.contains(a) && self.players.contains_key(a))
    }
    /// Once in half a second: since when each player is without the video though it could be had.
    fn screen_watch(&mut self) {
        if self.tick % crate::ticks(0.5) != 0 { return; }
        let Some(c) = self.screen.current else { self.screen.without.clear(); return };
        // While the server itself is still making it, nobody is behind.
        if !c.playing || c.waiting && c.gate.is_none() { self.screen.without.clear(); return; }
        let pending = self.screen_pending(c.item);
        self.screen.without.retain(|a, _| pending.contains(a));
        let now = self.tick;
        for a in pending { self.screen.without.entry(a).or_insert(now); }
        if let Some(entry) = self.screen.queue.iter_mut().find(|i| i.item == c.item) {
            // The count older hosts read: «не грузится у».
            for (a, since) in &self.screen.without { if now >= since + SCREEN_STUCK_TICKS { entry.failed.insert(*a); } }
        }
    }
    /// Every tick: hold or go on (screen_flow), and a video that has played to its end gives the screen to the next
    /// playable one in the queue, or leaves it free.
    fn screen_step(&mut self) {
        self.screen_watch();
        self.wishes_step();
        let Some(c) = self.screen.current else { return };
        let Some(index) = self.screen.queue.iter().position(|i| i.item == c.item) else { self.screen.current = None; self.revision += 1; return };
        let duration = self.screen.queue[index].duration;
        if c.running() && duration > 0. && c.position(self.tick) >= duration {
            self.screen.current = None;
            if let Some(next) = self.screen.queue.iter().enumerate().skip(index + 1).find(|(_, i)| i.state != ScreenState::Error && i.source.film() == self.screen.queue[index].source.film()).map(|(n, _)| n) {
                let _ = self.screen_put(next);
            }
            self.revision += 1;
            return;
        }
        self.screen_flow();
    }
    fn screen_leave(&mut self, actor: i32) {
        for item in &mut self.screen.queue { item.ready.remove(&actor); item.failed.remove(&actor); }
        self.screen.able.remove(&actor);
        self.screen.loads.remove(&actor);
        self.screen.without.remove(&actor);
    }
    /// What this room needs from the fetcher: every queued id, and for the one on the screen the segment it is at.
    pub fn screen_wanted(&self) -> Vec<ScreenWant> {
        self.screen.queue.iter().enumerate().filter(|(_, i)| i.state != ScreenState::Error || self.screen.current.is_some_and(|c| c.item == i.item)).map(|(place, i)| {
            let on = self.screen.current.filter(|c| c.item == i.item);
            let from = on.map(|c| if i.seg > 0. { (c.position(self.tick) / i.seg).floor() as u32 } else { 0 });
            ScreenWant { id: i.id.clone(), screen: on.is_some(), from, place: place as u32, again: i.again }
        }).collect()
    }
    /// What the fetcher has made of the queue; `now` in Unix seconds.
    pub fn screen_status(&mut self, status: &FetchStatus, now: f64) {
        let films: BTreeMap<String,String> = status.films.iter().filter(|(id,_)| id.len()==14 && id.starts_with("plex") && id[4..].bytes().all(|b| b.is_ascii_digit())).take(2000).map(|(id,title)| (id.clone(),screen_title(title))).collect();
        let mut changed = films != self.screen.films;
        self.screen.films = films;
        let alive = status.alive.is_finite() && now - status.alive < SCREEN_FETCHER_STALE;
        let base = if screen_base_ok(&status.base) { status.base.clone() } else { String::new() };
        if base != self.screen.base { self.screen.base = base; changed = true; }
        if status.spare_used != self.screen.spare_used { self.screen.spare_used = status.spare_used; changed = true; }
        let mut bases: Vec<String> = Vec::new();
        for b in status.bases.iter().filter(|b| screen_base_ok(b)) { if bases.len() < 6 && !bases.contains(b) { bases.push(b.clone()); } }
        if bases != self.screen.bases { self.screen.bases = bases; changed = true; }
        if alive != self.screen.fetcher_seen { self.screen.fetcher_seen = alive; changed = true; }
        let vk = status.sources.iter().any(|s| s == "vk");
        if alive && vk != self.screen.vk { self.screen.vk = vk; changed = true; }
        changed |= self.screen_cards_read(&status.cards);
        let (tick, on_screen) = (self.tick, self.screen.current.map(|c| c.item));
        for entry in &mut self.screen.queue {
            let Some(v) = status.videos.get(&entry.id) else { continue };
            if v.state == "error" && entry.again_at.is_some_and(|t| tick < t + SCREEN_AGAIN_TICKS) { continue; }
            // (No `revision`: it moves every second while a video downloads.)
            let word = |w: &str, known: &[&str]| known.iter().find(|k| **k == w).map_or("", |k| *k).to_string();
            entry.work = json!({"item": entry.item, "phase": word(&v.phase, &SCREEN_PHASES), "pct": v.pct.map(|p| p.min(100)), "tries": v.tries.min(999), "last": word(&v.last, &SCREEN_ERRORS), "next": v.next.map(|n| n.min(999)), "via": word(&v.via, &["spare", "usual"])});
            entry.small = v.small;
            let title = screen_title(&v.title);
            let duration = if v.duration.is_finite() && v.duration > 0. && v.duration < 6. * 3600. { (v.duration * 1000.).round() / 1000. } else { 0. };
            let seg = if v.seg.is_finite() && SCREEN_SEGMENT.contains(&v.seg) { v.seg } else { 0. };
            let (state, error, key, seg, have) = match v.state.as_str() {
                "ready" if duration > 0. && seg > 0. && screen_key_ok(&v.key, &entry.id) => {
                    let n = (duration / seg).ceil() as u32;
                    (ScreenState::Ready, String::new(), v.key.clone(), seg, screen_have(&v.have, n))
                }
                "ready" => (ScreenState::Error, "failed".to_string(), String::new(), 0., Vec::new()),
                "error" => (ScreenState::Error, if SCREEN_ERRORS.contains(&v.error.as_str()) { v.error.clone() } else { "failed".into() }, String::new(), 0., Vec::new()),
                _ => (ScreenState::Preparing, String::new(), String::new(), 0., Vec::new()),
            };
            // The video on the screen keeps its facts if the fetcher forgets them for a moment (a restart): its
            // segments that exist stay where they are.
            if entry.state == ScreenState::Ready && state == ScreenState::Preparing && self.screen.current.is_some_and(|c| c.item == entry.item) { continue; }
            // Refused while it plays: what is made of it stays.
            let (key, seg, have) = if state == ScreenState::Error && on_screen == Some(entry.item) { (entry.key.clone(), entry.seg, entry.have.clone()) } else { (key, seg, have) };
            // (Not said again is not forgotten: only a new title or length is a change.)
            let title = if title.is_empty() { entry.title.clone() } else { title };
            let duration = if duration > 0. { duration } else { entry.duration };
            let before = (entry.state, &entry.error, &entry.title, entry.duration, &entry.key, entry.seg, &entry.have);
            if before != (state, &error, &title, duration, &key, seg, &have) { changed = true; }
            (entry.title, entry.duration) = (title, duration);
            (entry.state, entry.error, entry.key, entry.seg, entry.have) = (state, error, key, seg, have);
        }
        if changed { self.revision += 1; }
        self.screen_flow();
    }
    /// The queue (changes rarely: a key of its own).
    fn screen_snapshot(&self) -> Value {
        let s = &self.screen;
        let s_vk = s.vk;
        json!({
            "poster_base": s.base, "films": s.films, "fetcher": s.fetcher_seen, "volume": s.volume, "wait": s.wait, "spare_used": s.spare_used, "sources": SCREEN_SOURCES.iter().filter(|s| **s != "vk" || s_vk).collect::<Vec<_>>(),
            "bases": s.bases, "queue": s.queue.iter().map(|i| json!({"item": i.item, "source": i.source, "id": i.id, "title": i.title, "duration": i.duration, "state": i.state, "error": i.error, "made": i.made(), "poster": i.poster})).collect::<Vec<_>>(),
        })
    }
    /// What is on the screen and where (changes on every command, and as segments are made: a key of its own).
    fn screen_play_snapshot(&self) -> Value {
        let s = &self.screen;
        let Some(c) = s.current else { return Value::Null };
        let Some(i) = s.queue.iter().find(|i| i.item == c.item) else { return Value::Null };
        json!({
            "item": c.item, "source": i.source, "owner": i.source.role(), "id": i.id, "poster": i.poster, "title": i.title, "duration": i.duration,
            "playing": c.playing, "waiting": c.waiting, "tick": c.tick, "at": (c.at * 1000.).round() / 1000.,
            "gate": c.gate.map(|t| t + SCREEN_WAIT_TICKS), "bases": s.bases, "small": i.small,
            "base": s.base, "key": i.key, "seg": i.seg, "have": i.have, "volume": s.volume,
        })
    }
    /// What the fetcher does with every queued video that is not whole yet.
    fn screen_work_snapshot(&self) -> Value {
        self.screen.queue.iter().filter(|i| !i.work.is_null() && !(i.state == ScreenState::Ready && i.complete())).map(|i| i.work.clone()).collect::<Vec<_>>().into()
    }
    /// Who does not have the video on the screen: [actor, percent, why, seconds without it (by fives)], and who has a mod
    /// that does not say. `wait`: how many the start waits for; `singer`: the one it cannot do without.
    fn screen_net_snapshot(&self) -> Value {
        let Some(c) = self.screen.current else { return Value::Null };
        let pending = self.screen_pending(c.item);
        let behind = pending.iter().map(|a| {
            let l = self.screen.loads.get(a).filter(|l| l.item == c.item);
            let secs = self.screen.without.get(a).map_or(0, |t| self.tick.saturating_sub(*t) / crate::ticks(5.) * 5).min(995);
            json!([a, l.map_or(0, |l| l.pct), l.map_or("busy", |l| l.why), secs])
        }).collect::<Vec<_>>();
        json!({"item": c.item, "behind": behind, "old": self.players.keys().filter(|a| !self.screen.able.contains(a)).collect::<Vec<_>>(),
            "wait": if c.gate.is_some() { pending.len() } else { 0 }, "singer": self.screen_singer(c.item).filter(|a| pending.contains(a))})
    }
    /// How many of the players here now play the video on the screen in step: a key of its own, so that a client's
    /// word changes only it.
    fn screen_ready_snapshot(&self) -> Value {
        let Some(c) = self.screen.current else { return Value::Null };
        let Some(i) = self.screen.queue.iter().find(|i| i.item == c.item) else { return Value::Null };
        json!({"item": i.item, "ready": i.ready.iter().filter(|a| self.players.contains_key(a)).count(), "failed": i.failed.iter().filter(|a| self.players.contains_key(a)).count(), "players": self.players.len()})
    }
}

/// One video a room needs: queued (resolve it, have its start ready) or on the screen from segment `from`.
#[derive(Clone, Debug, PartialEq, Eq, PartialOrd, Ord, Serialize)]
pub struct ScreenWant {
    pub id: String,
    pub screen: bool,
    pub from: Option<u32>,
    /// Its place in the queue (what is next is made ready first) and how often the host has asked to try it again.
    pub place: u32,
    pub again: u32,
}

/// The videos wanted, and the ids of which only the card is (screen_wishes.rs).
type ScreenAsk = (Vec<ScreenWant>, Vec<String>);

/// The world's side of the fetcher's two files, on a thread of its own. `want` and `latest` never block.
pub struct ScreenLink {
    wanted: std::sync::mpsc::Sender<ScreenAsk>,
    status: std::sync::mpsc::Receiver<FetchStatus>,
    told: Option<ScreenAsk>,
    last: Option<FetchStatus>,
}
impl ScreenLink {
    pub fn start(dir: std::path::PathBuf) -> std::io::Result<Self> {
        use std::os::unix::fs::PermissionsExt;
        if std::fs::symlink_metadata(&dir).is_ok_and(|m| m.file_type().is_symlink()) {
            return Err(std::io::Error::other("screen_dir_symlink"));
        }
        std::fs::create_dir_all(&dir)?;
        std::fs::set_permissions(&dir, std::fs::Permissions::from_mode(0o700))?;
        let (want_tx, want_rx) = std::sync::mpsc::channel::<ScreenAsk>();
        let (status_tx, status_rx) = std::sync::mpsc::channel::<FetchStatus>();
        std::thread::Builder::new().name("screen-link".into()).spawn(move || Self::run(dir, want_rx, status_tx))?;
        Ok(Self { wanted: want_tx, status: status_rx, told: None, last: None })
    }
    fn run(dir: std::path::PathBuf, wanted: std::sync::mpsc::Receiver<ScreenAsk>, status: std::sync::mpsc::Sender<FetchStatus>) {
        use std::sync::mpsc::RecvTimeoutError;
        let (requests, state) = (dir.join("requests.json"), dir.join("status.json"));
        let mut seen: Option<(std::time::SystemTime, u64)> = None;
        let mut warned = false;
        loop {
            let mut latest = match wanted.recv_timeout(std::time::Duration::from_millis(250)) {
                Ok(w) => Some(w),
                Err(RecvTimeoutError::Timeout) => None,
                Err(RecvTimeoutError::Disconnected) => return,
            };
            while let Ok(w) = wanted.try_recv() { latest = Some(w); }
            if let Some((videos, cards)) = latest {
                let mut body = json!({"schema": 2, "videos": videos});
                if !cards.is_empty() { body["cards"] = json!(cards); }
                let body = body.to_string();
                let temp = dir.join(format!("requests.{}.tmp", std::process::id()));
                let written = std::fs::write(&temp, body).and_then(|_| std::fs::rename(&temp, &requests));
                if let Err(e) = written { if !warned { eprintln!("screen_link: requests.json: {e}"); warned = true; } }
            }
            let Ok(meta) = std::fs::symlink_metadata(&state) else { continue };
            if !meta.file_type().is_file() || meta.len() > 1 << 20 { continue; }
            let mark = (meta.modified().unwrap_or(std::time::UNIX_EPOCH), meta.len());
            if seen == Some(mark) { continue; }
            let Ok(data) = std::fs::read(&state) else { continue };
            // Caught mid-write by a fetcher that does not rename: read again next time.
            if let Ok(parsed) = serde_json::from_slice::<FetchStatus>(&data) {
                seen = Some(mark);
                if status.send(parsed).is_err() { return; }
            }
        }
    }
    /// What the rooms need; written only when it changes.
    pub fn want(&mut self, mut videos: Vec<ScreenWant>, mut cards: Vec<String>) {
        // Group each id with its active playheads first. A queued copy is redundant,
        // but two rooms may need the same film at entirely different positions.
        videos.sort_unstable_by(|a, b| b.cmp(a));
        videos.dedup_by(|a, b| a.id == b.id && (!a.screen || a.from == b.from));
        // The fetcher reads at most 200 entries. Keep active screens ahead of prefetches.
        videos.sort_unstable_by(|a, b| b.screen.cmp(&a.screen).then_with(|| a.cmp(b)));
        cards.sort_unstable();
        cards.dedup();
        cards.retain(|id| !videos.iter().any(|v| v.id == *id));
        let ask = (videos, cards);
        if self.told.as_ref() != Some(&ask) {
            self.told = Some(ask.clone());
            let _ = self.wanted.send(ask);
        }
    }
    /// The newest status the fetcher has written (kept: a fetcher that has gone quiet is judged by its `alive`).
    pub fn latest(&mut self) -> Option<&FetchStatus> {
        while let Ok(s) = self.status.try_recv() { self.last = Some(s); }
        self.last.as_ref()
    }
}

#[cfg(test)]
#[test]
fn screen_link_preserves_distinct_playheads_before_prefetches() {
    let (wanted, requests) = std::sync::mpsc::channel();
    let (_, status) = std::sync::mpsc::channel();
    let mut link = ScreenLink { wanted, status, told: None, last: None };
    let item = |id: &str, from: Option<u32>| ScreenWant { id: id.into(), screen: from.is_some(), from, place: 0, again: 0 };
    let mut rooms = vec![item("a", None), item("z", Some(88)), item("z", None), item("z", Some(2)), item("z", Some(2))];
    link.want(rooms.clone(), Vec::new());
    assert_eq!(requests.try_recv().unwrap().0, vec![item("z", Some(2)), item("z", Some(88)), item("a", None)]);
    rooms.reverse();
    link.want(rooms, Vec::new());
    assert!(requests.try_recv().is_err());
}
