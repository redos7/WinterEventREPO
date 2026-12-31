// The host hands stall goods and drinks out for free. Since 2.25 a gift lands in the recipient's own stock
// inventory (slots 1-3, the game's keys 1-2-3) as a stored item, the way a bought item is stored there
// (festive_props.rs), but without a prop: a gift to sixty guests puts no rigid body anywhere. Only taking
// it out of the slot brings a real prop into the world, from the host's small gift pool (three of each good,
// two cups of each drink, parked under the stall like its stock): that pool caps how many gifts are out at
// once, and the stall's own shelf and its six cups stay for buyers. A good from the pool stored again goes
// back into the slot as a gift and its prop back to the pool; a cup comes home to the pool when tidied, as
// the stall's cups do. Gifts in slots are kept under a guest's name when they leave and in the world's
// checkpoint. Late joiners get nothing given before they came.
// Sparklers know no limits (sparklers.rs), 2.36.1: a gifted one comes out of its slot straight into the hand, as out of the
// bag, never as a prop: the pool had three for the whole room, and in a crowd one fell down before it was caught. Past the three
// slots a gift of them goes into the bag, where they take no room.
// The 2.25 first pass put gifts into the carried bag (festive.rs, six units, keys 6-9): those still load
// from a checkpoint ("gifts") and go back into the bag, and nothing new is added there.
const GIFT_MOST: u8 = 3; // a press gives 1, or as many as fit up to the three slots
const GIFT_SPACING: f64 = 1.0; // seconds between two different presses of one host
const GIFT_NOTE: f64 = 10.0; // how long the room shows a gift (a recipient's notice, the host's summary)
const GIFT_NAMES: usize = 1024;
/// Gift kinds: 0-3 the stall's goods (festive.rs), 4-9 its six drinks (drinks.rs CUP_KINDS).
pub(crate) const GIFT_DRINK: usize = 4;
const GIFT_KINDS: usize = GIFT_DRINK + 6;
/// The gift pool: how many of each are out in the world at most.
const GIFT_POOL_GOODS: usize = 3;
const GIFT_POOL_CUPS: usize = 2;
const GIFT_HANDED: f64 = 3.0;

fn gift_one() -> u8 { 1 }
fn is_false(v: &bool) -> bool { !*v }

#[derive(Clone, Copy, Debug, Deserialize, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
pub enum GiftTo { All, Team, Player }

/// One gift in one stock slot.
#[derive(Clone, Copy, Debug, Default, Deserialize, PartialEq, Eq, Serialize)]
pub struct GiftUnit { pub kind: u8, #[serde(default, skip_serializing_if = "is_false")] pub toasted: bool }
pub type GiftSlots = [Option<GiftUnit>; FESTIVE_SLOTS];

/// The props the gifts are taken out as: `goods[k * GIFT_POOL_GOODS + n]` is of good `k`, `cups[j]` of drink `j % 6`.
#[derive(Clone, Default)]
pub struct GiftPool { pub goods: Vec<usize>, pub cups: Vec<usize> }

#[derive(Serialize)]
struct GiftNote {
    id: u64,
    by: i32,
    kind: usize,
    count: u8,
    to: GiftTo,
    #[serde(skip_serializing_if = "is_zero_u8")] team: u8,
    /// Who got it (all `count` units, or fewer when fewer slots were free: `short`).
    given: Vec<i32>,
    /// Who had no free slot and got nothing.
    full: Vec<i32>,
    short: u32,
    tick: u64,
    until: u64,
}
fn is_zero_u8(v: &u8) -> bool { *v == 0 }

#[derive(Default)]
struct GiftDesk {
    notes: Vec<GiftNote>,
    serial: u64,
    presses: std::collections::VecDeque<(i32, u32)>,
    last: BTreeMap<i32, u64>,
    /// Recent take-outs: who, which prop, when (the client grabs it).
    handed: std::collections::VecDeque<(i32, usize, u64)>,
}

impl Map {
    /// The gift pool, after the stall's stock: parked under it, out of sight.
    fn lay_gift_pool(&mut self) {
        let Some(stall) = self.stall.clone() else { return };
        if !(0..self.props.len()).any(|i| self.festive_kind(i).is_some()) || self.drinks.len() % 6 != 0 { return; }
        let mut pool = GiftPool::default();
        // (2.25 int: the four giftable goods only; red/225-petards' 5th kind is not a gift.)
        for (kind, &name) in FESTIVE_KINDS.iter().enumerate().take(GIFT_DRINK) {
            let [h, r] = FESTIVE_EXTENTS[kind];
            for n in 0..GIFT_POOL_GOODS {
                let shape = if kind == CONFETTI { PropShape::Box { size: [0.102, 2.*h, 0.070] } } else { PropShape::Cylinder { half_height: h, radius: r } };
                pool.goods.push(self.props.len());
                self.props.push(PropDef {
                    kind: name.into(), shape, mass: 0.3,
                    position: [stall.stock[0] + (n as f32 - 1.)*0.28, stall.stock[1]-1.5, stall.stock[2] + kind as f32*0.28],
                    rotation: prop_identity(), pushable: true, friction: 0.8, restitution: 0.05,
                });
            }
        }
        for n in 0..GIFT_POOL_CUPS * CUP_KINDS.len() {
            let kind = n % CUP_KINDS.len();
            let (half_height, radius) = CUP_SHAPE[kind];
            pool.cups.push(self.props.len());
            self.props.push(PropDef {
                kind: CUP_KINDS[kind].into(), shape: PropShape::Cylinder { half_height, radius }, mass: 0.3,
                position: [stall.stock[0] + (kind as f32 - 2.5)*0.3, stall.stock[1]-2.2 - (n / CUP_KINDS.len()) as f32*0.4, stall.stock[2]],
                rotation: prop_identity(), pushable: true, friction: 0.8, restitution: 0.05,
            });
        }
        self.gift_pool = pool;
    }
}

impl Room {
    #[allow(clippy::too_many_arguments)]
    fn festive_gift(&mut self, actor: i32, kind: usize, count: u8, to: GiftTo, team: u8, target: i32, press: u32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if good(kind).is_some_and(|g| poured(g.kind)) { return Err("not_for_sale".into()); }
        // (What has no price lies in the baskets under the great tree for everybody and is nobody's gift.)
        if good(kind).is_none_or(|g| g.price == 0) || self.map.gift_pool.goods.is_empty() { return Err("invalid_festive".into()); }
        if !(1..=GIFT_MOST).contains(&count) { return Err("invalid_count".into()); }
        // A double click, or the transport repeating a command: the press has been served.
        if self.festive.gift.presses.contains(&(actor, press)) { return Ok(()); }
        if self.festive.gift.last.get(&actor).is_some_and(|t| self.tick < t + crate::ticks(GIFT_SPACING)) { return Err("gift_too_soon".into()); }
        let to_whom: Vec<i32> = match to {
            GiftTo::All => self.players.keys().copied().collect(),
            GiftTo::Team => {
                if !(1..=MAX_TEAMS as u8).contains(&team) { return Err("invalid_team".into()); }
                self.quest.teams.iter().filter(|(a, t)| **t == team && self.players.contains_key(a)).map(|(a, _)| *a).collect()
            }
            GiftTo::Player => {
                if !self.players.contains_key(&target) { return Err("target_not_joined".into()); }
                vec![target]
            }
        };
        if to_whom.is_empty() { return Err("nobody_to_gift".into()); }
        let (mut given, mut full, mut short) = (Vec::new(), Vec::new(), 0);
        for who in to_whom {
            let mut n = 0;
            while n < count && self.gift_land(who, GiftUnit { kind: kind as u8, toasted: false }) { n += 1; }
            if n == 0 { full.push(who); continue; }
            if n < count { short += 1; }
            given.push(who);
        }
        let desk = &mut self.festive.gift;
        desk.serial += 1;
        desk.notes.retain(|n| n.until > self.tick);
        if desk.notes.len() >= 8 { desk.notes.remove(0); }
        desk.notes.push(GiftNote { id: desk.serial, by: actor, kind, count, to, team: if to == GiftTo::Team { team } else { 0 },
            given, full, short, tick: self.tick, until: self.tick + crate::ticks(GIFT_NOTE) });
        desk.presses.push_back((actor, press));
        if desk.presses.len() > 64 { desk.presses.pop_front(); }
        desk.last.insert(actor, self.tick);
        self.revision += 1;
        Ok(())
    }
    fn festive_gift_notes(&self) -> Vec<&GiftNote> {
        self.festive.gift.notes.iter().filter(|n| n.until > self.tick).collect()
    }
    /// A gift lands in the one bag (goods.rs), whoever they are and however many get one.
    fn gift_land(&mut self, who: i32, unit: GiftUnit) -> bool { self.goods_land(who, unit.kind.into()) }
    /// [actor, prop, tick] of the last few take-outs.
    fn gift_handed(&self) -> Vec<[i64; 3]> {
        self.festive.gift.handed.iter().filter(|h| self.tick < h.2 + crate::ticks(GIFT_HANDED))
            .map(|&(a, p, t)| [i64::from(a), p as i64, t as i64]).collect()
    }
}

#[cfg(test)]
mod festive_gift_tests {
    use super::*;
    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("gifts".into(), map, 1).unwrap(); r.open = true;
        r.join(1, "Host".into()).unwrap(); r.set_role(1, StageRole::Host).unwrap();
        for a in 2..2 + guests { r.join(a, format!("guest {a}")).unwrap(); }
        r
    }
    fn gift(r: &mut Room, kind: usize, count: u8, to: &str, extra: Value, press: u32) -> Result<()> {
        let mut msg = json!({"do":"gift","kind":kind,"count":count,"to":to,"press":press});
        for (k, v) in extra.as_object().unwrap() { msg[k] = v.clone(); }
        r.action(1, serde_json::from_value(json!({"action":"quest","command":msg})).unwrap())
    }
    fn wait(r: &mut Room) { r.tick += crate::ticks(GIFT_SPACING); }
    /// [popper, sparkler, confetti, marshmallow] of this guest.
    fn bag(r: &Room, a: i32) -> [usize; 4] { [0, 1, 2, 3].map(|k| r.has(a, k)) }
    fn parked(r: &Room) -> bool {
        r.map.gift_pool.goods.iter().chain(&r.map.gift_pool.cups).all(|&p| r.physics.bodies[r.props[p].body].is_fixed())
    }
    // Stand at the stall, look level, so there is room in front of the eyes.
    fn ready(r: &mut Room, a: i32) {
        let c = r.map.stall.as_ref().unwrap().counter;
        let at = r.map.point([c[0] - 0.65, 1., c[2]]);
        let b = r.players[&a].body; r.physics.bodies[b].set_translation(at, true);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        look(r, a, r.eye(&r.players[&a]) - Vector::X);
    }
    fn look(r: &mut Room, a: i32, at: Vector) {
        let p = &r.players[&a]; let d = at - r.eye(p);
        r.input(a, Input { seq: p.last_seq + 1, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2((d.x*d.x + d.z*d.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
    }
    fn go(r: &mut Room, a: i32, k: Value) -> Result<()> { r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":"goods","k":k}})).unwrap()) }
    fn take(r: &mut Room, a: i32, kind: usize) -> Result<()> { go(r, a, json!({"op":"take","kind":kind})) }
    /// A drink out of the bag: which cup it came in.
    fn cup(r: &mut Room, a: i32, kind: usize) -> Result<usize> { take(r, a, kind)?; Ok(r.festive.gift.handed.back().unwrap().1) }
    fn grab(r: &mut Room, a: i32, prop: usize) {
        let at = r.physics.bodies[r.props[prop].body].translation(); look(r, a, at); r.step();
        r.action(a, Action::PropGrab { prop, point: None }).unwrap();
    }
    // Out of the way, so the next one taken out has room.
    fn away(r: &mut Room, prop: usize) { r.cup_let_go(prop); let b = r.props[prop].body; let at = r.physics.bodies[b].translation(); r.physics.bodies[b].set_translation(at + Vector::Y * 4., true); }

    #[test]
    fn host_only_and_validated() {
        let mut r = room(2);
        let msg = json!({"action":"quest","command":{"do":"gift","kind":0,"to":"all","press":1}});
        assert_eq!(r.action(2, serde_json::from_value(msg).unwrap()).unwrap_err(), "host_required");
        assert_eq!(gift(&mut r, 14, 1, "all", json!({}), 2).unwrap_err(), "invalid_festive");
        assert_eq!(gift(&mut r, 0, 0, "all", json!({}), 3).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 4, "all", json!({}), 4).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 1, "player", json!({"actor":77}), 5).unwrap_err(), "target_not_joined");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":9}), 6).unwrap_err(), "invalid_team");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":3}), 7).unwrap_err(), "nobody_to_gift");
        assert!(r.goods.bags.is_empty(), "a refusal gives nothing");
        assert!(serde_json::from_value::<Action>(json!({"action":"quest","command":{"do":"gift","kind":0,"to":"everyone","press":1}})).is_err());
    }
    #[test]
    fn everybody_here_gets_it_free_with_no_body_in_the_world_and_no_end_to_it() {
        let mut r = room(42);
        assert_eq!((r.map.gift_pool.goods.len(), r.map.gift_pool.cups.len()), (12, 12));
        assert!(r.props.len() <= MAX_PROPS && r.map.first_glass <= ESTATE_PROPS, "a byte names all but the bar's glasses");
        let coins: Vec<u32> = (1..=43).map(|a| r.tokens(a)).collect();
        gift(&mut r, 2, 3, "all", json!({}), 10).unwrap();
        for a in 1..=43 { assert_eq!(bag(&r, a), [0, 0, 3, 0]); }
        assert_eq!((1..=43).map(|a| r.tokens(a)).collect::<Vec<_>>(), coins, "no coins taken");
        assert!(r.festive.items.is_empty() && parked(&r), "no prop in the world, none from the shelf");
        let note = &r.festive_snapshot()["gifts"][0];
        assert_eq!((note["given"].as_array().unwrap().len(), note["full"].as_array().unwrap().len(), note["kind"].as_u64()), (43, 0, Some(2)));
        // (Until 2.36.1 three slots were the end of it.)
        for (n, k) in [0, 3, 6, 0].into_iter().enumerate() { wait(&mut r); gift(&mut r, k, 3, "all", json!({}), 11 + n as u32).unwrap(); }
        for a in 1..=43 { assert_eq!((bag(&r, a), r.has(a, 6)), ([6, 0, 3, 3], 3)); }
        assert!(r.festive.gift.notes.iter().all(|n| n.full.is_empty() && n.short == 0));
    }
    #[test]
    fn the_same_press_gives_once_and_presses_are_spaced() {
        let mut r = room(3);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(r.has(2, 0), 1);
        assert_eq!(gift(&mut r, 0, 1, "all", json!({}), 43).unwrap_err(), "gift_too_soon");
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 43).unwrap();
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(r.has(2, 0), 2, "an old press repeated late is still the same press");
    }
    #[test]
    fn one_player_or_one_team_only() {
        let mut r = room(4);
        for (a, t) in [(2, 1), (3, 1), (4, 2)] { r.quest_command(1, QuestCommand::Assign { actor: a, team: t }).unwrap(); }
        gift(&mut r, 1, 1, "team", json!({"team":1}), 1).unwrap();
        assert_eq!([2, 3, 4, 5].map(|a| r.has(a, 1)), [1, 1, 0, 0]);
        wait(&mut r);
        gift(&mut r, GIFT_DRINK + 2, 1, "player", json!({"actor":5}), 2).unwrap();
        assert_eq!([1, 4, 5].map(|a| r.has(a, 6)), [0, 0, 1]);
        assert_eq!(r.festive_snapshot()["gifts"][1]["to"], "player");
    }
    /// RED's rule: three gifts of a kind out at once in the whole room, in hands or lying about; who has bought one takes that out.
    #[test]
    fn three_gifts_of_a_kind_are_out_at_once_and_the_fourth_waits() {
        let mut r = room(5);
        gift(&mut r, 0, 3, "all", json!({}), 1).unwrap();
        for a in [2, 3, 4] { ready(&mut r, a); take(&mut r, a, 0).unwrap(); }
        assert_eq!(take(&mut r, 5, 0).unwrap_err(), "gift_pool_busy");
        assert_eq!(r.has(5, 0), 3, "refused: the gift stays in the bag");
        // Thrown it is still out; stowed it is not.
        go(&mut r, 2, json!({"op":"throw","strength":0.})).unwrap();
        assert_eq!((r.goods.gifts_out(0), take(&mut r, 5, 0).unwrap_err().as_str()), (3, "gift_pool_busy"));
        go(&mut r, 3, json!({"op":"stow"})).unwrap();
        take(&mut r, 5, 0).unwrap();
        // One of one's own comes out always.
        r.stock_up(6, 0, 1);
        take(&mut r, 6, 0).unwrap();
        assert!(!r.goods.hand(6).unwrap().ware.gift);
        // Popped, it is gone, and the next gift waits for its turn like everybody's.
        go(&mut r, 5, json!({"op":"use"})).unwrap();
        assert_eq!((r.has(5, 0), r.goods.gifts_out(0)), (2, 3), "the next one of the same guest took its place");
    }
    #[test]
    fn a_gift_picked_up_and_put_away_again_is_a_gift_and_keeps_its_roast() {
        let mut r = room(1);
        gift(&mut r, MARSHMALLOW, 1, "all", json!({}), 1).unwrap();
        ready(&mut r, 2);
        let p = r.put_out(2, MARSHMALLOW as u8);
        for _ in 0..2 { r.step(); }
        r.fires.roast.insert(p, Roast { level: 0.5, ..Default::default() });
        r.festive.items.get_mut(&p).unwrap().toasted = true;
        let front = r.eye(&r.players[&2]) - Vector::X * 0.7; let b = r.props[p].body; r.physics.bodies[b].set_translation(front, true);
        grab(&mut r, 2, p);
        go(&mut r, 2, json!({"op":"keep"})).unwrap();
        assert!(!r.festive.items.contains_key(&p) && parked(&r) && r.players[&2].grab.is_none());
        take(&mut r, 2, MARSHMALLOW).unwrap();
        let w = &r.goods.hand(2).unwrap().ware;
        assert_eq!((w.gift, w.phase), (true, 10));
        assert!(r.goods.out.is_empty());
    }
    #[test]
    fn a_gifted_drink_is_a_full_cup_from_the_pool_and_two_of_a_kind_are_out() {
        let mut r = room(3);
        let kind = 3;
        gift(&mut r, GIFT_DRINK + kind, 1, "all", json!({}), 1).unwrap();
        ready(&mut r, 2);
        let p = cup(&mut r, 2, GIFT_DRINK + kind).unwrap();
        let d = r.drinks.iter().position(|c| c.prop == p).unwrap();
        assert!(!r.map.table_drink(d) && d % 6 == kind, "a cup in stock of that drink");
        assert_eq!((r.drinks[d].sips, r.drinks[d].bought, r.has(2, 7)), (CUP_SIPS, 2, 0));
        assert_eq!(r.players[&2].grab.as_ref().map(|g| g.prop), Some(p), "in the hand from the first moment, not falling before it");
        for _ in 0..crate::ticks(0.6) { r.step(); }
        assert_eq!((r.players[&2].grab.as_ref().map(|g| g.prop), r.drinks[d].sips), (Some(p), CUP_SIPS), "and nothing is spilled by it");
        r.action(2, Action::PropGrab { prop: p, point: None }).unwrap(); // (its guest's own grabber gets there later)
        r.tick += crate::ticks(2.); // (the sip spacing counts from the world's start)
        r.action(2, Action::DrinkSip { drink: d, gulp: false }).unwrap();
        // Put away as it is, and out again as it was.
        go(&mut r, 2, json!({"op":"keep"})).unwrap();
        assert!(r.players[&2].grab.is_none() && r.physics.bodies[r.props[p].body].is_fixed());
        assert_eq!((r.goods.bags[&2].open[0].0.uses, r.drinks[d].sips), (CUP_SIPS - 1, CUP_SIPS), "the cup itself went home full");
        ready(&mut r, 2);
        let p = cup(&mut r, 2, GIFT_DRINK + kind).unwrap(); let d = r.drinks.iter().position(|c| c.prop == p).unwrap();
        assert_eq!(r.drinks[d].sips, CUP_SIPS - 1);
        away(&mut r, p);
        ready(&mut r, 3); let p3 = cup(&mut r, 3, GIFT_DRINK + kind).unwrap(); away(&mut r, p3);
        ready(&mut r, 4);
        assert_eq!(cup(&mut r, 4, GIFT_DRINK + kind).unwrap_err(), "gift_pool_busy", "two cups of a kind out at most");
        assert_eq!(r.has(4, 7), 1);
        // Drunk up and put down: tidied home, and the next gift can come out.
        r.drinks[d].sips = 0; r.drinks[d].idle = CUP_REFILL_TICKS + 1;
        r.props_tidy(); r.goods_out_step();
        assert!(r.physics.bodies[r.props[p].body].is_fixed() && r.drinks[d].sips == CUP_SIPS);
        ready(&mut r, 4);
        cup(&mut r, 4, GIFT_DRINK + kind).unwrap();
        // Nobody who buys one waits for a cup of others: at the worst it stays in the bag.
        let c = r.map.point(r.map.stall.as_ref().unwrap().counter);
        for a in [1, 3] { let b = r.players[&a].body; r.physics.bodies[b].set_translation(c, true); }
        for a in [1, 3] { let (t, n) = (r.tokens(a), r.has(a, 7)); r.action(a, Action::DrinkBuy { kind }).unwrap(); assert_eq!(r.tokens(a), t - 1); assert!(r.has(a, 7) > n || r.festive.gift.handed.back().unwrap().0 == a); }
    }
    #[test]
    fn gifts_wait_for_those_who_leave_and_an_older_world_reads_them() {
        let mut r = room(2);
        let unmarked = r.evening_mark();
        gift(&mut r, 1, 2, "all", json!({}), 1).unwrap();
        assert_ne!(unmarked, r.evening_mark(), "a gift makes the checkpoint due");
        r.leave(3).unwrap();
        assert!(!r.goods.bags.contains_key(&3));
        // In the save itself stands what 2.36.1 understands of it.
        let saved = serde_json::to_value(r.saved()).unwrap();
        let two = json!([{"kind":1},{"kind":1},null]);
        assert_eq!(saved["gift_slots"], json!({"Host":two,"guest 2":two,"guest 3":two}));
        // Read without the side file (as from 2.36.1): everybody has theirs.
        let mut back = Room::restore(serde_json::from_value(saved.clone()).unwrap(), r.map.clone(), 2).unwrap();
        back.goods_load(SavedGoods::default());
        back.join(5, "guest 3".into()).unwrap();
        assert_eq!(bag(&back, 5), [0, 2, 0, 0]);
        back.join(6, "late".into()).unwrap();
        assert_eq!(bag(&back, 6), [0; 4], "late joiners get nothing");
        // Read with it: the side file is the whole of it, and nothing comes twice.
        let mut back = Room::restore(serde_json::from_value(saved).unwrap(), r.map.clone(), 2).unwrap();
        back.gift_sparklers_load(r.gift_sparklers_saved());
        back.goods_load(serde_json::from_value(serde_json::to_value(r.goods_saved()).unwrap()).unwrap());
        back.join(5, "guest 3".into()).unwrap();
        assert_eq!(bag(&back, 5), [0, 2, 0, 0]);
        // A world without gifts writes the checkpoint 2.24 reads.
        let plain = serde_json::to_value(room(1).saved()).unwrap();
        assert!(plain.get("gifts").is_none() && plain.get("gift_slots").is_none());
        // A damaged entry is dropped, not the room.
        let mut bad = plain.clone();
        bad["gift_slots"] = json!({"x":[{"kind":99},null,null]});
        assert!(Room::restore(serde_json::from_value(bad).unwrap(), r.map.clone(), 3).unwrap().goods.kept.is_empty());
    }
    #[test]
    fn slots_and_bag_of_an_older_save_are_all_in_the_one_bag() {
        let mut old = serde_json::to_value(room(1).saved()).unwrap();
        old["gifts"] = json!({"guest 4":[1,3,2,0]});
        old["gift_slots"] = json!({"guest 4":[{"kind":3,"toasted":true},{"kind":7},{"kind":1}]});
        let mut r = Room::restore(serde_json::from_value(old).unwrap(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 2).unwrap();
        r.gift_sparklers_load(BTreeMap::from([("guest 4".to_string(), 20)]));
        r.goods_load(SavedGoods::default());
        r.join(4, "guest 4".into()).unwrap();
        assert_eq!((bag(&r, 4), r.has(4, 7)), ([1, 24, 2, 1], 1));
        assert!(f32::from(r.goods.bags[&4].open[0].0.phase) / ROAST_STEPS >= ROAST_GOLDEN, "the toasted one is toasted");
        let coins = r.tokens(4);
        r.leave(4).unwrap();
        r.join(9, "guest 4".into()).unwrap();
        assert_eq!((bag(&r, 9), r.has(9, 7), r.tokens(9)), ([1, 24, 2, 1], 1, coins));
    }
    #[test]
    fn a_gifted_sparkler_comes_into_the_hand_and_the_next_behind_it() {
        let mut r = room(5);
        gift(&mut r, SPARKLER, 3, "all", json!({}), 1).unwrap();
        take(&mut r, 3, SPARKLER).unwrap();
        assert_eq!((bag(&r, 3), r.held(3)), ([0, 3, 0, 0], Some(SPARKLER as u8)));
        for _ in 0..2 { go(&mut r, 3, json!({"op":"use"})).unwrap(); }
        assert_eq!((bag(&r, 3), r.festive.sparklers_burning(3, r.tick)), ([0, 1, 0, 0], 2));
        // Everybody at once: no rule of three for these.
        for a in [1, 2, 4, 5, 6] { take(&mut r, a, SPARKLER).unwrap(); }
        assert!(parked(&r) && r.festive.items.is_empty());
        // With a prop in the hand there is no hand: said as before, and nothing is lost.
        go(&mut r, 4, json!({"op":"stow"})).unwrap();
        let cup = r.drinks[0].prop;
        r.players.get_mut(&4).unwrap().grab = Some(Grab { prop: cup, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw: 0., rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        assert_eq!(take(&mut r, 4, SPARKLER).unwrap_err(), "already_holding");
        assert_eq!(bag(&r, 4), [0, 3, 0, 0]);
    }
    #[test]
    fn every_cup_taken_out_at_once_is_told_to_everybody() {
        let mut r = room(20);
        let kinds: Vec<usize> = (0..6).flat_map(|k| [GIFT_DRINK + k; GIFT_POOL_CUPS]).collect();
        for (a, &k) in (1..).zip(&kinds) {
            assert!(r.gift_land(a, GiftUnit { kind: k as u8, toasted: false }));
            // (Rows of the hall with nothing before anybody's eyes.)
            let b = a + 9;
            let at = r.map.point([(b % 4) as f32 * 2.8 - 3.6, 0.85, -2.2 - (b / 4) as f32 * 1.1]);
            r.physics.bodies[r.players[&a].body].set_translation(at, true);
        }
        for a in 13..=21 { let at = r.map.point([20., 0.85, -20. - a as f32]); r.physics.bodies[r.players[&a].body].set_translation(at, true); }
        r.step();
        for a in 1..=12 { let at = r.eye(&r.players[&a]) - Vector::X; look(&mut r, a, at); }
        for (a, &k) in (1..).zip(&kinds) { take(&mut r, a, k).unwrap(); }
        assert_eq!(r.festive_snapshot()["handed"].as_array().unwrap().len(), 12);
    }
    #[test]
    fn the_note_expires() {
        let mut r = room(1);
        gift(&mut r, 0, 1, "all", json!({}), 1).unwrap();
        assert_eq!(r.festive_snapshot()["gifts"].as_array().unwrap().len(), 1);
        r.tick += crate::ticks(GIFT_NOTE);
        assert!(r.festive_snapshot()["gifts"].as_array().unwrap().is_empty());
    }
}
