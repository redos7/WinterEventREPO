/// Now and then something happens in the mine, never while the last thing is still going on and never in anybody's way: a place
/// turns rich for a while, the lantern goes out, the Mouse King helps himself to a lump out of the cart.
const EVENT_FIRST: f64 = 50.;
const EVENT_EVERY: [f64; 2] = [90., 150.];
const VEIN_LASTS: f64 = 20.;
const DARK_LASTS: f64 = 16.;
const THIEF_LASTS: f64 = 40.;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
enum Happening {
    #[default]
    Nothing,
    /// Blows on this place count twice and a piece of it is two lumps.
    Vein(usize),
    Dark,
    /// He has a lump of this depth and gives it back when he is spoken to.
    Thief(u8),
    /// A block stands out of this place, for two (prison_wedge.rs).
    Block(usize),
}
#[derive(Clone, Copy, Debug, Default)]
struct Event { what: Happening, from: u64, until: u64, due: u64, last: u8 }

/// (Test stands only: RED_MINE_CHECK="full=1,event=2" makes one lump a full hopper and has that one thing happen soon and again
/// and again, "depth=3" begins at that wall, "shelf=1" with everything found ("shelf=2": but for one crown), "grow=1" with a new pick for every block, "coal=6" with so much in the cart, "big=5" with so many of the big things, "hooks=014" with the bell, the magnet and the spark on the bench, "lamp=1", "heart=1", "carts=22" with those already earned, "dice=1" for dice that are won (2: lost, 3: equal first). It is read only by a world whose own directory holds a file
/// TEST_STAND, which the stand's harness puts into its throwaway one: left in the environment of a real server it does nothing.)
pub(crate) static TEST_STAND: std::sync::atomic::AtomicBool = std::sync::atomic::AtomicBool::new(false);
/// Called by main alone, and only when it found that file.
pub fn allow_mine_checks() {
    TEST_STAND.store(true, std::sync::atomic::Ordering::Relaxed);
}
fn mine_check(what: &str) -> Option<u8> {
    static SAID: std::sync::OnceLock<String> = std::sync::OnceLock::new();
    let said = SAID.get_or_init(|| std::env::var("RED_MINE_CHECK").unwrap_or_default());
    mine_said(TEST_STAND.load(std::sync::atomic::Ordering::Relaxed), said, what)
}
fn mine_said(stand: bool, said: &str, what: &str) -> Option<u8> {
    if !stand {
        return None;
    }
    said.split(',').find_map(|p| p.split_once('=').filter(|(k, _)| k.trim() == what)?.1.trim().parse().ok())
}
fn hopper_full() -> u8 {
    mine_check("full").unwrap_or(HOPPER_FULL)
}

impl Room {
    fn event_step(&mut self) {
        let tick = self.tick;
        let e = self.jail.work.event;
        if e.what != Happening::Nothing {
            if tick >= e.until {
                self.event_over();
            }
            return;
        }
        // Only where people are at work.
        if tick < e.due || tick > self.jail.work.worked + span(12.) || self.jail.inside.is_empty() {
            return;
        }
        let taken = self.jail.work.cart.load.last().copied().filter(|_| !self.jail.work.cart.up());
        let w = &mut self.jail.work;
        // Never the same twice running.
        let mut pick = 1 + w.random(3) as u8;
        if pick == e.last || pick == 3 && taken.is_none() {
            pick = if e.last == 1 { 2 } else { 1 };
        }
        // The lantern only goes out where something in the wall shines by itself.
        if pick == 2 && self.jail.finds.walls.iter().filter(|w| **w > 0).count() < 4 {
            // With nothing in the cart to steal either, a rich place comes once more.
            pick = if e.last == 1 && taken.is_some() { 3 } else { 1 };
        }
        if let Some(only) = mine_check("event") {
            pick = if only == 3 && taken.is_none() { return } else { only };
        }
        let block = self.block_place();
        let forced = mine_check("event");
        let w = &mut self.jail.work;
        // For two there is one of its own now and then: the first of an evening sooner than the next.
        let wanted = forced == Some(4) || forced.is_none() && block.is_some() && w.random(if w.pair_due == 0 { 2 } else { 3 }) == 0;
        if let Some(face) = block.filter(|_| wanted) {
            w.event = Event { what: Happening::Block(face), from: tick, until: tick + span(BLOCK_WAITS), due: 0, last: 4 };
            self.block_begins(face);
            self.revision += 1;
            return;
        }
        if forced == Some(4) {
            return;
        }
        // Where somebody has just been digging, or right beside it.
        let near = w.rows.values().max_by_key(|r| r.1).map_or(3, |r| r.0);
        let side = if w.random(2) == 0 { 1 } else { 7 };
        let (what, lasts) = match pick {
            1 => (Happening::Vein(if near == 0 { 1 } else if near == 7 { 6 } else { (near + side) % 8 }), VEIN_LASTS),
            2 => (Happening::Dark, DARK_LASTS),
            _ => (Happening::Thief(taken.unwrap_or(0)), THIEF_LASTS),
        };
        w.event = Event { what, from: tick, until: tick + span(lasts), due: 0, last: pick };
        let at = Vector::from_array(prison_plan().mouse);
        match what {
            Happening::Vein(face) => w.tell(tick, "vein", Vector::from_array(prison_plan().faces[face].at), 0),
            Happening::Dark => w.tell(tick, "dark", Vector::from_array(prison_plan().lantern), 0),
            _ => {
                w.cart.load.pop();
                w.tell(tick, "stolen", at, 0);
                w.mouse_do(tick, Mouse::Talk, MOUSE_LINES + CROWNS_HOME + 1, 5.);
            }
        }
        self.revision += 1;
    }
    fn event_over(&mut self) {
        let tick = self.tick;
        let e = self.jail.work.event;
        if let Happening::Thief(depth) = e.what {
            self.thief_gives(depth, 0);
        }
        if let Happening::Block(face) = e.what {
            self.block_over(face);
        }
        let w = &mut self.jail.work;
        let wait = EVENT_EVERY[0] + (EVENT_EVERY[1] - EVENT_EVERY[0]) * w.random(100) as f64 / 99.;
        let wait = if mine_check("event").is_some() { 12. } else { wait };
        w.event = Event { due: tick + span(wait), last: e.last, ..Default::default() };
        self.revision += 1;
    }
    /// Asked nicely (or bored of it) he throws it out through his grate.
    fn thief_gives(&mut self, depth: u8, by: i32) {
        let tick = self.tick;
        let mouse = Vector::from_array(prison_plan().mouse);
        let from = self.map.point(PRISON_AT) + Vector::new(4.85, mouse.y + 0.5, mouse.z);
        if let Some(lump) = self.coal_take(0.16, from, Vector::new(-3.4, 1.6, 1.2)) {
            self.jail.work.of.insert(lump, (depth, tick));
        }
        self.jail.work.tell(tick, "returned", mouse, by);
    }
    fn vein_at(&self, face: usize) -> bool {
        self.jail.work.event.what == Happening::Vein(face)
    }
    fn event_put(&self, block: &mut Value) {
        let e = &self.jail.work.event;
        let (kind, arg) = match e.what {
            Happening::Nothing => (0, 0),
            Happening::Vein(face) => (1, face),
            Happening::Dark => (2, 0),
            Happening::Thief(depth) => (3, depth as usize),
            Happening::Block(face) => (4, face),
        };
        block["event"] = json!([kind, e.from, e.until, arg]);
    }
}
