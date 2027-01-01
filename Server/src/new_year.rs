// New Year comes by itself: one moment for the whole room, midnight in Moscow, taken from the world's own real clock. Sixteen seconds before it the great
// tree grows dark, ten seconds before it counts, and on the stroke its finale begins (great_tree.rs), with nobody's hands on the lever.
//
// Every step is taken when the clock says so, never by adding up ticks: a world that lost some of them is not late. What everybody is told is that moment as a
// tick of the room (`new_year`), so timers, digits and glasses everywhere turn at the same second, whatever a guest's own computer thinks the time is.

/// Moscow is three hours before UTC, summer and winter.
const MOSCOW_AHEAD: f64 = 3. * 3600.;
/// The yard goes dark so long before the moment; nobody lights the tree by hand any more from so long before it.
const YEAR_HUSH: f64 = HUSH_FOR + COUNT_FOR;
const YEAR_HANDS_OFF: f64 = 120.;
/// A world that starts, or whose first guest comes, so soon after the moment still plays the finale, from its beginning.
const YEAR_LATE: f64 = 60.;
/// The evening's own midnight, struck from two minutes before until so long after, does not play the finale a second time.
const YEAR_STRIKE: f64 = 75.;
/// Half a day later the next one is meant.
const YEAR_AFTER: f64 = 12. * 3600.;
/// The year that is shown everywhere (the tree, the sky, glasses, cards, a ball) is the coming one so long before the moment: from 1 December in Moscow.
const YEAR_AHEAD: f64 = 31. * 86_400.;

/// A test run from the web panel: its moment is so long after the button, and it is over so long after its moment.
const YEAR_TEST_LEAD: f64 = 90.;
const YEAR_TEST_TAIL: f64 = 75.;
/// None is begun so soon before the real one or so soon after it (a stand that sets its own moment waits only as long as the two must stand apart).
const YEAR_TEST_CLEAR: (f64, f64) = (20. * 60., 5. * 60.);
const YEAR_TEST_CLEAR_STAND: (f64, f64) = (YEAR_TEST_LEAD + YEAR_TEST_TAIL + YEAR_TEST_YIELDS + 5., YEAR_TEST_TAIL + 5.);
/// And whatever else has gone wrong: so long before the real one a test that still runs is over.
const YEAR_TEST_YIELDS: f64 = 60.;

#[derive(Clone, Debug)]
struct NewYear {
    /// The host's switch.
    on: bool,
    /// The moment that is meant, in seconds since 1970, and the year that begins with it.
    at: f64,
    year: i64,
    /// The same moment as a tick of this room.
    tick: u64,
    /// It has been: played, or gone by with nobody there.
    past: bool,
    /// The tree follows the clock now.
    leads: bool,
    /// A test run goes on: `at`, `year`, `tick`, `past` and `leads` are its own, and it goes the very way of the real one. Never saved: a world started anew knows only the real clock.
    test: Option<YearTest>,
    /// The evening's own midnight that was struck beside a test: the tree does not play for it afterwards either.
    quiet: u64,
    #[cfg(test)]
    wall: f64,
}
/// What a test run puts back when it is over.
#[derive(Clone, Debug)]
struct YearTest {
    began: f64,
    /// The real moment as it stood: when, which year, as what tick, whether it has been.
    real: (f64, i64, u64, bool),
    /// The tree as it was when the test took it (none: it has not come to that yet).
    tree: Option<TreeBefore>,
}
#[derive(Clone, Debug)]
struct TreeBefore { is: (u8, u8), since: u64, place: usize, began: u64, done: bool, programme: bool }
impl Default for NewYear {
    fn default() -> Self {
        // (Tests stand on a summer's day, or an evening in December would change what they see.)
        NewYear { on: true, at: 0., year: 0, tick: 0, past: false, leads: false, test: None, quiet: 0, #[cfg(test)] wall: 1_783_000_000. }
    }
}

/// The first second of a year, UTC.
fn year_begins(year: i64) -> f64 {
    let leap = |y: i64| y / 4 - y / 100 + y / 400;
    ((year - 1970) * 365 + leap(year - 1) - leap(1969)) as f64 * 86_400.
}
/// Which midnight is meant at this time, and the year it brings; `set` is a stand's own.
fn year_meant(wall: f64, set: Option<(f64, Option<i64>)>) -> (f64, i64) {
    let nearest = |t: f64| (t / 86_400. / 365.2425 + 1970.).round() as i64;
    if let Some((at, year)) = set { return (at, year.unwrap_or(nearest(at))); }
    let mut year = nearest(wall) - 1;
    while wall >= year_begins(year) - MOSCOW_AHEAD + YEAR_AFTER { year += 1; }
    (year_begins(year) - MOSCOW_AHEAD, year)
}
/// The year that runs in Moscow at this time.
fn year_runs(wall: f64) -> i64 {
    let wall = wall + MOSCOW_AHEAD;
    let mut year = (wall / 86_400. / 365.2425 + 1970.).floor() as i64 - 1;
    while wall >= year_begins(year + 1) { year += 1; }
    year
}
/// A moment of the clock as a tick of the room.
fn year_tick(left: f64, tick: u64) -> u64 { (tick as f64 + left * crate::TICK_HZ as f64).round().max(0.) as u64 }
/// STARLIGHT_NEW_YEAR=<seconds since 1970>[,<the year it brings>], for a stand; read once. (Without the year it is the one that is near.)
fn year_set() -> Option<(f64, Option<i64>)> {
    static SET: std::sync::OnceLock<Option<(f64, Option<i64>)>> = std::sync::OnceLock::new();
    *SET.get_or_init(|| year_set_read(&std::env::var("STARLIGHT_NEW_YEAR").ok()?))
}
fn year_set_read(said: &str) -> Option<(f64, Option<i64>)> {
    let (at, year) = said.split_once(',').map_or((said, None), |(at, year)| (at, year.trim().parse().ok()));
    at.trim().parse().ok().filter(|t: &f64| t.is_finite() && *t > 0.).map(|at| (at, year))
}

impl Room {
    fn year_clock(&self) -> f64 {
        #[cfg(test)]
        return self.new_year.wall;
        #[cfg(not(test))]
        return wall_ms() / 1e3;
    }
    /// Seconds to the moment that is meant (less than nothing: since it).
    fn year_left(&self) -> f64 { self.new_year.at - self.year_clock() }
    /// So near that the tree is no longer anybody's to light.
    fn year_near(&self) -> bool { let y = &self.new_year; y.on && !y.past && y.at > 0. && self.year_left() <= YEAR_HANDS_OFF }
    /// Which moment is meant now.
    fn year_aim(&mut self) {
        let wall = self.year_clock();
        let y = &mut self.new_year;
        if y.test.is_some() || y.at != 0. && wall < y.at + YEAR_AFTER { return; }
        let (at, year) = year_meant(wall, if cfg!(test) { None } else { year_set() });
        if at != y.at { (y.at, y.year, y.tick, y.past, y.leads) = (at, year, 0, false, false); }
    }
    fn year_step(&mut self) {
        // (The real one takes over again within this very tick.)
        if self.year_test_over() { self.year_test_end(); }
        self.year_aim();
        let (wall, tick) = (self.year_clock(), self.tick);
        let (y, t) = (&mut self.new_year, &mut self.great_tree);
        if y.past { return; }
        let left = y.at - wall;
        // (Told anew only when the room has fallen behind the clock or stood still: two ticks are nothing.)
        let told = year_tick(left, tick);
        if told.abs_diff(y.tick) > 2 { y.tick = told; }
        if left <= -YEAR_LATE || left <= 0. && !y.on {
            // Too late for it. The tree counts as lit, unless it was left to hands.
            if y.leads { (t.phase, t.phase_at) = (LIT, tick); }
            (y.past, y.leads) = (true, false);
            t.done |= y.on;
            self.revision += 1;
            return;
        }
        if !y.on || left > YEAR_HUSH { return; }
        let (phase, since) = if left > COUNT_FOR { (HUSH, YEAR_HUSH - left) } else if left > 0. { (COUNT, COUNT_FOR - left) }
            // Straight after the count the tick is made up for; whoever comes later sees all of it.
            else { (CLIMB, if y.leads && t.phase == COUNT && left > -1. { -left } else { 0. }) };
        if y.leads && t.phase == phase { return; }
        if let Some(test) = &mut y.test { test.tree.get_or_insert(TreeBefore { is: t.is, since: t.since[1], place: t.place, began: t.began, done: t.done, programme: t.programme }); }
        // Whatever was going on at the tree gives way.
        (t.phase, t.phase_at, y.leads) = (phase, tick.saturating_sub(crate::ticks(since)), true);
        t.pushed = if phase == COUNT { 1. } else { 0. };
        t.pushers.clear();
        if phase == CLIMB {
            t.pushed = 1.;
            t.rise(tick);
            (y.past, y.leads, y.tick) = (true, false, t.phase_at);
        }
        self.revision += 1;
        eprintln!("new_year{}: {} at tick {tick}, {left:+.3} s to go", if y.test.is_some() { " (test run)" } else { "" }, ["lit", "hush", "lever", "count", "finale"][phase as usize]);
    }
    /// The host's switch: off, the tree is lit by hand only.
    fn year_switch(&mut self, on: bool) {
        // (Switched off, there is nothing to test.)
        if !on { self.year_test_end(); }
        let (y, t) = (&mut self.new_year, &mut self.great_tree);
        if !on && y.leads { (t.phase, t.phase_at, y.leads) = (LIT, self.tick, false); }
        y.on = on;
        self.revision += 1;
    }
    /// The evening's own midnight, as far as the tree has a finale for it: not beside the real one.
    fn year_struck(&self) -> u64 {
        let (y, struck) = (&self.new_year, self.quest.struck);
        let near = y.on && y.tick > 0 && struck + crate::ticks(YEAR_HANDS_OFF) >= y.tick && struck <= y.tick + crate::ticks(YEAR_STRIKE);
        if near || struck == y.quiet { 0 } else { struck }
    }
    /// Why there can be no test run just now. (The panel is told the same word before anybody presses.)
    fn year_test_refused(&self) -> Option<&'static str> {
        let y = &self.new_year;
        if y.test.is_some() { return Some("new_year_test_runs"); }
        // (An empty room stands still, and its clock with it.)
        if self.players.is_empty() { return Some("new_year_nobody"); }
        if !y.on { return Some("new_year_off"); }
        let set = if cfg!(test) { None } else { year_set() };
        let (before, after) = if set.is_some() { YEAR_TEST_CLEAR_STAND } else { YEAR_TEST_CLEAR };
        let left = if y.at == 0. { year_meant(self.year_clock(), set).0 } else { y.at } - self.year_clock();
        (left < before && left > -after).then_some("new_year_near")
    }
    /// The panel's test run: midnight a minute and a half after the button, all of it as in the night itself, for whoever is in the room. Nothing of it is kept, given or counted.
    pub(crate) fn year_test(&mut self, on: bool) -> Result<()> {
        // (To stop what has stopped already is no mistake.)
        if !on { self.year_test_end(); return Ok(()); }
        if let Some(why) = self.year_test_refused() { return Err(why.into()); }
        self.year_aim();
        let (wall, tick, left) = (self.year_clock(), self.tick, self.year_left());
        let y = &mut self.new_year;
        y.test = Some(YearTest { began: wall, real: (y.at, y.year, y.tick, y.past), tree: None });
        (y.at, y.tick, y.past, y.leads) = (wall + YEAR_TEST_LEAD, year_tick(YEAR_TEST_LEAD, tick), false, false);
        self.revision += 1;
        eprintln!("new_year (test run): begun at tick {tick}, the real one is {left:+.0} s away");
        Ok(())
    }
    /// Its time is up; or the room stood still over its moment (nobody plays a test late); or the real one comes near; or the clock was set back.
    fn year_test_over(&self) -> bool {
        let (y, wall) = (&self.new_year, self.year_clock());
        y.test.as_ref().is_some_and(|t| wall >= y.at + YEAR_TEST_TAIL || !y.past && wall > y.at + 10. || !t.real.3 && t.real.0 - wall <= YEAR_TEST_YIELDS || wall < t.began - 1.)
    }
    /// The real moment as it stood before, and the tree too, at whatever step the test was.
    fn year_test_end(&mut self) {
        let (wall, tick, struck) = (self.year_clock(), self.tick, self.quest.struck);
        let beside = struck > 0 && self.year_struck() == 0;
        let (y, t) = (&mut self.new_year, &mut self.great_tree);
        let Some(test) = y.test.take() else { return };
        if beside { y.quiet = struck; }
        let own = y.leads || t.phase == CLIMB && t.phase_at == y.tick;
        if own {
            (t.phase, t.phase_at, t.pushed) = (LIT, tick, 0.);
            t.pushers.clear();
        }
        // (If somebody has begun to light it by hand since its finale was over, it is theirs. And a pattern the host has chosen meanwhile stays.)
        if let Some(b) = test.tree.filter(|_| t.phase == LIT) {
            if t.programme && b.programme {
                if t.is != b.is { (t.was, t.since[0], t.is, t.since[1]) = (t.is, t.since[1], b.is, b.since); }
                (t.turned, t.place) = (tick, b.place);
            }
            (t.began, t.done) = (b.began, b.done);
        }
        let (at, year, at_tick, past) = test.real;
        (y.at, y.year, y.past, y.leads) = (at, year, past, false);
        y.tick = if past { at_tick } else { year_tick(at - wall, tick) };
        self.revision += 1;
        eprintln!("new_year (test run): over at tick {tick}, the real one is {:+.0} s away", at - wall);
    }
    /// The one year that everything with a year on it shows: from 1 December in Moscow the coming one, else the one that runs. Round the moment it is the very year the
    /// greeting says, and in a test run that of the test's greeting: nowhere are there two different numbers.
    fn year_shown(&self) -> i64 { if self.new_year.test.is_some() { self.new_year.year } else { self.year_kept() } }
    /// The same by the real clock alone: for what outlives a test run (the word on the ball of a guest without a name; the mod draws an older one as the year that is shown).
    pub(crate) fn year_kept(&self) -> i64 {
        let y = &self.new_year;
        let wall = self.year_clock();
        let (at, year) = y.test.as_ref().map_or((y.at, y.year), |t| (t.real.0, t.real.1));
        let (at, year) = if at == 0. { year_meant(wall, if cfg!(test) { None } else { year_set() }) } else { (at, year) };
        if wall >= at - YEAR_AHEAD && wall < at + YEAR_AFTER { year } else { year_runs(wall) }
    }
    /// [the tick of the moment (0: not known yet), the year it brings, by itself, the evening's own midnight the tree plays its finale for (0: none), a test run, for the panel: the moment in seconds since 1970, why there can be no test run just now; and the year that is shown].
    fn year_told(&self) -> Value { let y = &self.new_year; json!([y.tick, y.year, y.on, self.year_struck(), y.test.is_some(), y.at, self.year_test_refused().unwrap_or(""), self.year_shown()]) }
}
