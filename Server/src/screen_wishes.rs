// What the guests suggest for the stage screen (2.37, "screen_wishes"): a YouTube or VK link becomes a row of a list of its own,
// beside the host's queue and never in it by itself. The host puts a row into the queue or onto the screen, or says no.
//
// Of a link only the id is kept (youtube_id, vk_id). Title, length and a small picture come from the fetcher as a card
// (status.json `cards`), asked for in requests.json `cards`: an older fetcher reads neither and downloads nothing of it.
//
// `screen_wishes` = {on, list}: the clients show a row to the host and to whoever suggested it, to nobody else. It changes
// seldom (a suggestion, a decision, a card), so it goes with `revision`. Like the queue it is not saved, and the host's reset of the
// evening empties it. Set RED_SCREEN_WISHES=off for the world to be without all of it: no capability, no key, no command.

/// All that the list holds, the decided ones included (those go first when room is needed).
const WISHES: usize = 30;
/// Undecided ones a guest may have; how long between two (a voice for somebody else's counts as one).
const WISHES_EACH: usize = 3;
const WISH_EVERY: f64 = 15.;
/// Names told of a row (all who want it are counted).
const WISH_NAMES: usize = 6;

#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum WishState {
    Waiting,
    /// In the queue as this item; what the item does is read there.
    Taken(u32),
    Declined,
    /// It cannot be shown (`error`).
    Refused,
}
#[derive(Clone, Debug)]
struct Wish {
    n: u32,
    source: ScreenSource,
    id: String,
    title: String,
    author: String,
    duration: f64,
    poster: bool,
    error: String,
    /// Who wants it, the first one suggested it.
    by: Vec<EveningWho>,
    state: WishState,
    /// It has been on the screen.
    shown: bool,
}
#[derive(Debug)]
struct Wishes {
    off: bool,
    open: bool,
    serial: u32,
    list: Vec<Wish>,
    /// When somebody last suggested, by name: leaving does not shorten the wait.
    last: BTreeMap<String, u64>,
}
impl Default for Wishes {
    fn default() -> Self {
        static OFF: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
        Self { off: *OFF.get_or_init(|| std::env::var("RED_SCREEN_WISHES").is_ok_and(|v| v == "off")), open: true, serial: 0, list: Vec::new(), last: BTreeMap::new() }
    }
}

/// What the fetcher tells of an id before any of the video: a title, perhaps who made it and how long it is, whether
/// <base><id>-card/poster.jpg is there, or why it can never be shown.
#[derive(Clone, Debug, Default, Deserialize)]
pub struct FetchCard {
    #[serde(default)]
    pub title: String,
    #[serde(default)]
    pub author: String,
    #[serde(default)]
    pub duration: f64,
    #[serde(default)]
    pub poster: bool,
    #[serde(default)]
    pub error: String,
}
impl FetchCard {
    fn length(&self) -> f64 {
        if self.duration.is_finite() && self.duration > 0. && self.duration < 6. * 3600. { (self.duration * 1000.).round() / 1000. } else { 0. }
    }
}

impl Room {
    fn wish_command(&mut self, actor: i32, command: ScreenCommand) -> Result<()> {
        if self.screen.wishes.off { return Err("wishes_off".into()); }
        let host = self.players.get(&actor).ok_or("not_joined")?.role.kind == StageRole::Host;
        match command {
            ScreenCommand::Wish { link } => self.wish_add(actor, &link)?,
            ScreenCommand::WishBack { n } => self.wish_back(actor, n)?,
            _ if !host => return Err("host_required".into()),
            ScreenCommand::WishQueue { n } => self.wish_take(n, false)?,
            ScreenCommand::WishShow { n } => self.wish_take(n, true)?,
            ScreenCommand::WishNo { n } => { let i = self.wish_open(n)?; self.screen.wishes.list[i].state = WishState::Declined; }
            ScreenCommand::WishClear => self.screen.wishes.list.iter_mut().filter(|w| w.state == WishState::Waiting).for_each(|w| w.state = WishState::Declined),
            ScreenCommand::Wishes { on } => self.screen.wishes.open = on,
            _ => unreachable!(),
        }
        self.revision += 1;
        Ok(())
    }
    fn wish_add(&mut self, actor: i32, link: &str) -> Result<()> {
        if !self.screen.wishes.open { return Err("wishes_closed".into()); }
        let (source, id) = match youtube_id(link) {
            Some(id) => (ScreenSource::Youtube, id),
            None => (ScreenSource::Vk, if self.screen.vk { vk_id(link) } else { None }.ok_or("invalid_link")?),
        };
        if self.screen.queue.iter().any(|i| i.id == id) { return Err("already_queued".into()); }
        let (now, name) = (self.tick, self.players[&actor].name.clone());
        let w = &mut self.screen.wishes;
        let same = w.list.iter().position(|w| w.id == id);
        match same.map(|i| w.list[i].state) {
            Some(WishState::Declined) => return Err("wish_declined".into()),
            Some(WishState::Refused) => return Err("wish_refused".into()),
            Some(WishState::Waiting) if w.list[same.unwrap()].by.iter().any(|b| b.actor == actor) => return Err("wish_yours".into()),
            _ => {}
        }
        let every = crate::ticks(WISH_EVERY);
        w.last.retain(|_, t| now < *t + every);
        if let Some(t) = w.last.get(&name) { return Err(format!("wish_wait:{}", (*t + every - now).div_ceil(crate::ticks(1.)))); }
        let who = EveningWho { actor, name: name.clone() };
        if let Some(i) = same.filter(|i| w.list[*i].state == WishState::Waiting) {
            w.list[i].by.push(who);
        } else {
            if w.list.iter().filter(|w| w.state == WishState::Waiting && w.by[0].actor == actor).count() >= WISHES_EACH { return Err("wish_most".into()); }
            // (What was shown or taken out of the queue may be suggested anew.)
            if let Some(i) = same { w.list.remove(i); }
            if w.list.len() >= WISHES {
                let old = w.list.iter().position(|w| w.state != WishState::Waiting).ok_or("wishes_full")?;
                w.list.remove(old);
            }
            w.serial += 1;
            w.list.push(Wish { n: w.serial, source, id, title: String::new(), author: String::new(), duration: 0., poster: false, error: String::new(), by: vec![who], state: WishState::Waiting, shown: false });
        }
        w.last.insert(name, now);
        Ok(())
    }
    /// The undecided row `n`.
    fn wish_open(&self, n: u32) -> Result<usize> {
        let i = self.screen.wishes.list.iter().position(|w| w.n == n).ok_or("unknown_wish")?;
        if self.screen.wishes.list[i].state != WishState::Waiting { return Err("wish_decided".into()); }
        Ok(i)
    }
    fn wish_back(&mut self, actor: i32, n: u32) -> Result<()> {
        let list = &self.screen.wishes.list;
        let of = list.iter().find(|w| w.n == n).ok_or("unknown_wish")?;
        let mine = of.by.iter().position(|b| b.actor == actor).ok_or("not_yours")?;
        let i = self.wish_open(n)?;
        let list = &mut self.screen.wishes.list;
        list[i].by.remove(mine);
        if list[i].by.is_empty() { list.remove(i); }
        Ok(())
    }
    /// The host takes it: to the end of the queue, or onto the screen (behind what is there now, so that the rest follows it).
    fn wish_take(&mut self, n: u32, show: bool) -> Result<()> {
        let i = self.wish_open(n)?;
        // (All that can refuse comes first: a press changes everything or nothing.)
        if show && self.broadcast != 0 { return Err("screen_operator".into()); }
        if self.screen.queue.len() >= SCREEN_QUEUE { return Err("queue_full".into()); }
        let s = &mut self.screen;
        let w = &s.wishes.list[i];
        s.serial += 1;
        let mut item = ScreenItem::new(s.serial, w.source, w.id.clone());
        (item.title, item.duration, item.poster) = (w.title.clone(), w.duration, w.poster);
        let on = s.current.and_then(|c| s.queue.iter().position(|q| q.item == c.item));
        let at = if show { on.map_or(0, |p| p + 1) } else { s.queue.len() };
        s.wishes.list[i].state = WishState::Taken(item.item);
        s.queue.insert(at, item);
        if show { self.screen_put(at)?; }
        Ok(())
    }
    /// The host has queued a video by its link that a guest had suggested.
    fn wish_queued(&mut self, id: &str, item: u32) {
        if let Some(w) = self.screen.wishes.list.iter_mut().find(|w| w.id == id && w.state == WishState::Waiting) { w.state = WishState::Taken(item); }
    }
    /// With every step of the screen: what is on it now has been shown.
    fn wishes_step(&mut self) {
        let Some(on) = self.screen.current.map(|c| c.item) else { return };
        self.screen.wishes.list.iter_mut().filter(|w| w.state == WishState::Taken(on)).for_each(|w| w.shown = true);
    }
    fn wishes_join(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        self.screen.wishes.list.iter_mut().flat_map(|w| &mut w.by).filter(|b| b.actor == 0 && b.name == name).for_each(|b| b.actor = actor);
    }
    /// Theirs stay when they leave; when the host has put them out, what nobody else wants goes with them.
    fn wishes_leave(&mut self, actor: i32, removed: bool) {
        let list = &mut self.screen.wishes.list;
        if removed {
            list.iter_mut().filter(|w| w.state == WishState::Waiting).for_each(|w| w.by.retain(|b| b.actor != actor));
            list.retain(|w| !w.by.is_empty());
        }
        list.iter_mut().flat_map(|w| &mut w.by).for_each(|b| b.leave(actor));
    }
    /// The evening is over.
    fn wishes_clear(&mut self) {
        self.screen.wishes.list.clear();
        self.screen.wishes.last.clear();
    }
    /// The ids whose cards are wanted beside the queue's own: nothing of these videos is downloaded.
    pub fn screen_cards(&self) -> Vec<String> {
        self.screen.wishes.list.iter().filter(|w| w.state == WishState::Waiting).map(|w| w.id.clone()).collect()
    }
    /// The fetcher's cards, for the suggestions and for the queue until the facts are there. True: something is new.
    fn screen_cards_read(&mut self, cards: &BTreeMap<String, FetchCard>) -> bool {
        let mut changed = false;
        for e in &mut self.screen.queue {
            let Some(c) = cards.get(&e.id) else { continue };
            if c.poster != e.poster { e.poster = c.poster; changed = true; }
            if e.state != ScreenState::Preparing { continue; }
            let title = screen_title(&c.title);
            if e.title.is_empty() && !title.is_empty() { e.title = title; changed = true; }
            if e.duration <= 0. && c.length() > 0. { e.duration = c.length(); changed = true; }
        }
        for w in self.screen.wishes.list.iter_mut().filter(|w| w.state == WishState::Waiting) {
            let Some(c) = cards.get(&w.id) else { continue };
            if !c.error.is_empty() {
                w.state = WishState::Refused;
                w.error = if SCREEN_ERRORS.contains(&c.error.as_str()) { c.error.clone() } else { "failed".into() };
                changed = true;
            }
            let (title, author) = (screen_title(&c.title), screen_title(&c.author));
            // (Not said again is not forgotten.)
            if !title.is_empty() && title != w.title { w.title = title; changed = true; }
            if !author.is_empty() && author != w.author { w.author = author; changed = true; }
            if c.length() > 0. && c.length() != w.duration { w.duration = c.length(); changed = true; }
            if c.poster != w.poster { w.poster = c.poster; changed = true; }
        }
        changed
    }
    fn wishes_put(&self, state: &mut Value) {
        let w = &self.screen.wishes;
        if w.off { return; }
        state["implemented"].as_array_mut().unwrap().push(json!("screen_wishes"));
        let on = self.screen.current.map(|c| c.item);
        let list = w.list.iter().map(|w| {
            let (now, error) = match w.state {
                WishState::Waiting => ("waiting", ""),
                WishState::Declined => ("declined", ""),
                WishState::Refused => ("refused", w.error.as_str()),
                WishState::Taken(item) => match self.screen.queue.iter().find(|q| q.item == item) {
                    _ if on == Some(item) => ("screen", ""),
                    Some(q) if q.state == ScreenState::Error => ("refused", q.error.as_str()),
                    Some(_) if !w.shown => ("queued", ""),
                    _ => ("done", ""),
                },
            };
            json!({"n": w.n, "source": w.source, "id": w.id, "title": w.title, "author": w.author, "duration": w.duration, "poster": w.poster, "state": now, "error": error,
                "by": w.by.iter().map(|b| b.actor).collect::<Vec<_>>(), "who": w.by.iter().take(WISH_NAMES).map(|b| &b.name).collect::<Vec<_>>()})
        }).collect::<Vec<_>>();
        state["screen_wishes"] = json!({"on": w.open, "list": list});
    }
}
