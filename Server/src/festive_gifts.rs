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
    /// First-pass bag gifts of people who have left, by name.
    kept: BTreeMap<String, [u8; 4]>,
    /// Gifts in the slots of those here, and waiting for those who left, by name.
    slots: BTreeMap<i32, GiftSlots>,
    kept_slots: BTreeMap<String, GiftSlots>,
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

/// How many of these take a place in the bag.
fn gifts_with_room(gifts: &[u8; 4]) -> u32 { gifts.iter().enumerate().filter(|(k, _)| *k != SPARKLER).map(|(_, n)| u32::from(*n)).sum() }

impl FestiveBag {
    // A gift goes first: a guest holding a bought and a gifted unit keeps the refundable one.
    fn spend_gift(&mut self, kind: usize) { self.gifted[kind] = self.gifted[kind].saturating_sub(1); }
    // Toasted marshmallows count as used, gifted ones first.
    fn cooked_gifts(&self) -> u8 { self.cooked.min(self.gifted[MARSHMALLOW]) }
    fn refund(&self) -> u32 {
        let cost: u32 = self.counts.iter().zip(self.gifted).zip(FESTIVE_PRICES).map(|((n, g), p)| u32::from(n.saturating_sub(g)) * p).sum();
        u32::from(self.kits) * BONFIRE_PRICE + u32::from(self.treats) * CAT_TREAT_PRICE
            + cost.saturating_sub(u32::from(self.cooked - self.cooked_gifts()) * FESTIVE_PRICES[MARSHMALLOW])
    }
    fn unused_gifts(&self) -> [u8; 4] {
        // (2.25 int: the bag has a 5th kind since red/225-petards; firecrackers are never gifted, and the saved gifts
        // keep their 4 goods, so checkpoints of either branch load.)
        let mut g = [0u8; 4];
        g.copy_from_slice(&self.gifted[..4]);
        g[MARSHMALLOW] -= self.cooked_gifts();
        g
    }
}

impl Room {
    #[allow(clippy::too_many_arguments)]
    fn festive_gift(&mut self, actor: i32, kind: usize, count: u8, to: GiftTo, team: u8, target: i32, press: u32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if kind >= GIFT_KINDS || (kind >= GIFT_DRINK && self.map.gift_pool.cups.is_empty()) || self.map.gift_pool.goods.is_empty() { return Err("invalid_festive".into()); }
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
        if given.is_empty() { return Err("gift_slots_full".into()); }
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
    /// Somebody leaves: what they were given and have not used waits under their name.
    fn festive_gifts_keep(&mut self, actor: i32, bag: &FestiveBag) {
        let left = bag.unused_gifts();
        if left == [0; 4] { return; }
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let kept = &mut self.festive.gift.kept;
        if !kept.contains_key(&name) && kept.len() >= GIFT_NAMES { return; }
        let slot = kept.entry(name).or_default();
        for k in 0..4 { slot[k] = slot[k].saturating_add(left[k]); }
        slot[SPARKLER] = slot[SPARKLER].min(SPARKLER_PURSE);
        // Never more than a bag holds (sparklers take no room in it).
        while gifts_with_room(slot) > 6 { if let Some(k) = (0..4).rev().find(|&k| k != SPARKLER && slot[k] > 0) { slot[k] -= 1; } }
    }
    /// Somebody comes in: gifts kept under their name are back in their bag.
    fn festive_gifts_rejoin(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        if let Some(slots) = self.festive.gift.kept_slots.remove(&name) {
            for unit in slots.into_iter().flatten() { self.gift_land(actor, unit); }
        }
        let Some(kept) = self.festive.gift.kept.remove(&name) else { return };
        let bag = self.festive.bags.entry(actor).or_default();
        for k in 0..4 {
            let room = if k == SPARKLER { SPARKLER_PURSE.saturating_sub(bag.counts[k]) } else { 6u8.saturating_sub(bag.units()) };
            let n = kept[k].min(room);
            bag.counts[k] += n;
            bag.gifted[k] += n;
        }
    }
    /// The checkpoint: gifts waiting for people who left, and the unused gifts in the bags of those here. The save
    /// itself holds six a name (an older world drops an entry of more); the sparklers beyond that go into the side file.
    fn festive_gifts_saved(&self) -> (BTreeMap<String, [u8; 4]>, BTreeMap<String, u8>) {
        let mut all = self.festive.gift.kept.clone();
        for (actor, bag) in &self.festive.bags {
            let left = bag.unused_gifts();
            let Some(p) = self.players.get(actor) else { continue };
            if left == [0; 4] { continue; }
            let slot = all.entry(p.name.clone()).or_default();
            for k in 0..4 { slot[k] = slot[k].saturating_add(left[k]); }
        }
        let mut more = BTreeMap::new();
        for (name, slot) in &mut all {
            while gifts_with_room(slot) > 6 { if let Some(k) = (0..4).rev().find(|&k| k != SPARKLER && slot[k] > 0) { slot[k] -= 1; } }
            let beyond = slot[SPARKLER].saturating_sub(6 - gifts_with_room(slot) as u8);
            slot[SPARKLER] -= beyond;
            if beyond > 0 { more.insert(name.clone(), beyond); }
        }
        (all, more)
    }
    fn festive_gifts_restore(&mut self, gifts: BTreeMap<String, [u8; 4]>) {
        // A damaged entry is dropped, not the room.
        self.festive.gift.kept = gifts.into_iter()
            .filter(|(name, g)| name.chars().count() <= 64 && g.iter().map(|n| u32::from(*n)).sum::<u32>() <= 6)
            .take(GIFT_NAMES).collect();
    }
    /// The side file's part (engine.rs, EstateFile): an older world passes over it.
    pub(crate) fn gift_sparklers_saved(&self) -> BTreeMap<String, u8> { self.festive_gifts_saved().1 }
    pub(crate) fn gift_sparklers_load(&mut self, sparklers: BTreeMap<String, u8>) {
        for (name, n) in sparklers.into_iter().filter(|(name, _)| name.chars().count() <= 64).take(GIFT_NAMES) {
            let slot = &mut self.festive.gift.kept.entry(name).or_default()[SPARKLER];
            *slot = slot.saturating_add(n).min(SPARKLER_PURSE);
        }
    }

    // ---- 2.25: gifts in the stock inventory slots
    /// THE place that decides where a gift lands: the recipient's first free stock slot (1-3, the game's own
    /// inventory). A slot holds either a stored item (a purchase, festive_props.rs) or a gift. To give into
    /// the carried bag instead (the owner's option Б), change only this function.
    fn gift_land(&mut self, who: i32, unit: GiftUnit) -> bool {
        let Some(slot) = (0..FESTIVE_SLOTS).find(|&s| self.gift_in_slot(who, s).is_none() &&
            !self.festive.items.values().any(|i| i.owner == who && i.slot == s as i32)) else {
            // Three in the slots already: sparklers go on into the bag.
            let more = usize::from(unit.kind) == SPARKLER && self.sparkler_to_bag(who, true);
            if more { self.revision += 1; }
            return more;
        };
        self.festive.gift.slots.entry(who).or_default()[slot] = Some(unit);
        self.revision += 1;
        true
    }
    fn gift_in_slot(&self, who: i32, slot: usize) -> Option<GiftUnit> {
        self.festive.gift.slots.get(&who).and_then(|s| s.get(slot).copied().flatten())
    }
    fn gift_clear(&mut self, who: i32, slot: usize) {
        if let Some(s) = self.festive.gift.slots.get_mut(&who) {
            s[slot] = None;
            if s.iter().all(Option::is_none) { self.festive.gift.slots.remove(&who); }
        }
    }
    /// Out of the slot into the hand: a prop from the pool, put where a stored purchase would be taken out.
    fn gift_take(&mut self, actor: i32, kind: usize, slot: Option<usize>) -> Result<()> {
        let slot = slot.filter(|s| *s < FESTIVE_SLOTS).ok_or("invalid_slot")?;
        let unit = self.gift_in_slot(actor, slot).filter(|u| usize::from(u.kind) == kind).ok_or("slot_changed")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let spark = kind == SPARKLER; // (On the train too, and with one in the hand: the next goes into the bag behind it.)
        if p.tumble.is_some() || p.role.flying || self.activities.riding(&actor) && !spark { return Err("cannot_use".into()); }
        if p.grab.is_some() || self.festive.hand_busy(actor, self.tick) && !spark { return Err("already_holding".into()); }
        if spark {
            self.sparkler_to_hand(actor, true)?;
            self.gift_clear(actor, slot);
            self.revision += 1;
            return Ok(());
        }
        let prop = if kind < GIFT_DRINK {
            self.map.gift_pool.goods.iter().skip(kind * GIFT_POOL_GOODS).take(GIFT_POOL_GOODS).copied()
                .find(|i| !self.festive.items.contains_key(i))
        } else {
            let first = self.map.cups();
            (0..self.map.gift_pool.cups.len()).filter(|j| j % CUP_KINDS.len() == kind - GIFT_DRINK).map(|j| first + j)
                .find(|&d| self.drinks.get(d).is_some_and(|c| self.physics.bodies[self.props[c.prop].body].is_fixed() && self.prop_holders(c.prop).next().is_none()))
                .map(|d| self.drinks[d].prop)
        }.ok_or("gift_pool_busy")?;
        let pose = self.take_pose(actor, prop)?;
        if kind < GIFT_DRINK {
            self.festive.items.insert(prop, FestiveItem { prop, kind, owner: 0, slot: -1, world_tick: self.tick, toasted: unit.toasted, roast_start: None, cook: 0 });
            self.festive_place(prop, pose, true);
        } else {
            let d = self.drinks.iter().position(|c| c.prop == prop).unwrap();
            self.props[prop].still = 0;
            let body = &mut self.physics.bodies[self.props[prop].body];
            body.set_body_type(RigidBodyType::Dynamic, true);
            body.set_position(pose, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
            let c = &mut self.drinks[d];
            c.sips = CUP_SIPS; c.spilled_empty = false; c.flight = None; c.idle = 0; c.bought = actor; c.serial += 1;
        }
        self.gift_clear(actor, slot);
        let handed = &mut self.festive.gift.handed;
        handed.push_back((actor, prop, self.tick));
        // (As many as the pool has, taken out in one moment: whoever is not told of theirs does not catch it.)
        if handed.len() > GIFT_POOL_GOODS * GIFT_DRINK + GIFT_POOL_CUPS * CUP_KINDS.len() { handed.pop_front(); }
        self.revision += 1;
        Ok(())
    }
    /// A good from the pool stored again: a gift in the slot once more, its prop back in the pool.
    fn gift_store_back(&mut self, actor: i32, prop: usize, slot: usize) -> Result<()> {
        let item = self.festive.items.remove(&prop).ok_or("no_item")?;
        self.festive_park(prop);
        self.festive.gift.slots.entry(actor).or_default()[slot] = Some(GiftUnit { kind: item.kind as u8, toasted: item.toasted });
        self.revision += 1;
        Ok(())
    }
    /// Somebody leaves: the gifts in their slots wait under their name.
    fn gift_slots_keep(&mut self, actor: i32) {
        let Some(slots) = self.festive.gift.slots.remove(&actor) else { return };
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let kept = &mut self.festive.gift.kept_slots;
        if !kept.contains_key(&name) && kept.len() >= GIFT_NAMES { return; }
        let mine = kept.entry(name).or_default();
        for unit in slots.into_iter().flatten() {
            if let Some(free) = mine.iter_mut().find(|s| s.is_none()) { *free = Some(unit); }
        }
    }
    fn gift_slots_saved(&self) -> BTreeMap<String, GiftSlots> {
        let mut all = self.festive.gift.kept_slots.clone();
        for (actor, slots) in &self.festive.gift.slots {
            let Some(p) = self.players.get(actor) else { continue };
            let mine = all.entry(p.name.clone()).or_default();
            for unit in slots.iter().flatten() {
                if let Some(free) = mine.iter_mut().find(|s| s.is_none()) { *free = Some(*unit); }
            }
        }
        all
    }
    fn gift_slots_restore(&mut self, slots: BTreeMap<String, GiftSlots>) {
        self.festive.gift.kept_slots = slots.into_iter()
            .filter(|(name, s)| name.chars().count() <= 64 && s.iter().flatten().all(|u| usize::from(u.kind) < GIFT_KINDS))
            .take(GIFT_NAMES).collect();
    }
    /// [actor, slot, kind, toasted] for each gift in a slot of somebody here.
    fn gift_slots_snapshot(&self) -> Vec<[i64; 4]> {
        self.festive.gift.slots.iter().flat_map(|(a, s)| s.iter().enumerate()
            .filter_map(move |(i, u)| u.map(|u| [i64::from(*a), i as i64, i64::from(u.kind), i64::from(u.toasted)]))).collect()
    }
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
    fn slots(r: &Room, a: i32) -> [i32; 3] { [0, 1, 2].map(|s| r.gift_in_slot(a, s).map_or(-1, |u| i32::from(u.kind))) }
    fn bag(r: &Room, a: i32) -> [u8; 4] { r.festive.bags.get(&a).map_or([0; 4], |b| { let mut c = [0; 4]; c.copy_from_slice(&b.counts[..4]); c }) }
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
    fn take(r: &mut Room, a: i32, kind: usize, slot: usize) -> Result<usize> {
        r.action(a, serde_json::from_value(json!({"action":"festive_use","mode":"take","kind":kind,"slot":slot})).unwrap())?;
        Ok(r.festive.gift.handed.back().unwrap().1)
    }
    fn grab(r: &mut Room, a: i32, prop: usize) {
        let at = r.physics.bodies[r.props[prop].body].translation(); look(r, a, at); r.step();
        r.action(a, Action::PropGrab { prop, point: None }).unwrap();
    }
    // Out of the way, so the next one taken out has room.
    fn away(r: &mut Room, prop: usize) { let b = r.props[prop].body; let at = r.physics.bodies[b].translation(); r.physics.bodies[b].set_translation(at + Vector::Y * 4., true); }

    #[test]
    fn host_only_and_validated() {
        let mut r = room(2);
        let msg = json!({"action":"quest","command":{"do":"gift","kind":0,"to":"all","press":1}});
        assert_eq!(r.action(2, serde_json::from_value(msg).unwrap()).unwrap_err(), "host_required");
        assert_eq!(gift(&mut r, GIFT_KINDS, 1, "all", json!({}), 2).unwrap_err(), "invalid_festive");
        assert_eq!(gift(&mut r, 0, 0, "all", json!({}), 3).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 4, "all", json!({}), 4).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 1, "player", json!({"actor":77}), 5).unwrap_err(), "target_not_joined");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":9}), 6).unwrap_err(), "invalid_team");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":3}), 7).unwrap_err(), "nobody_to_gift");
        assert!(r.festive.gift.slots.is_empty(), "a refusal gives nothing");
        assert!(serde_json::from_value::<Action>(json!({"action":"quest","command":{"do":"gift","kind":0,"to":"everyone","press":1}})).is_err());
    }
    #[test]
    fn everybody_here_gets_it_in_the_stock_slots_free_with_no_body_in_the_world() {
        let mut r = room(42);
        assert_eq!((r.map.gift_pool.goods.len(), r.map.gift_pool.cups.len()), (12, 12));
        assert!(r.props.len() <= MAX_PROPS && r.props.len() < 256, "the prop stream names a prop with one byte");
        let coins: Vec<u32> = (1..=43).map(|a| r.tokens(a)).collect();
        gift(&mut r, 2, 3, "all", json!({}), 10).unwrap();
        for a in 1..=43 { assert_eq!(slots(&r, a), [2, 2, 2]); assert_eq!(bag(&r, a), [0; 4]); }
        assert_eq!((1..=43).map(|a| r.tokens(a)).collect::<Vec<_>>(), coins, "no coins taken");
        assert!(r.festive.items.is_empty() && parked(&r), "no prop in the world, none from the shelf");
        let snap = r.festive_snapshot();
        assert_eq!(snap["gift_slots"].as_array().unwrap().len(), 129);
        assert_eq!(snap["gift_slots"][0], json!([1, 0, 2, 0]));
        let note = &snap["gifts"][0];
        assert_eq!((note["given"].as_array().unwrap().len(), note["full"].as_array().unwrap().len(), note["kind"].as_u64()), (43, 0, Some(2)));
        wait(&mut r);
        assert_eq!(gift(&mut r, 0, 1, "all", json!({}), 11).unwrap_err(), "gift_slots_full");
    }
    #[test]
    fn the_first_free_slot_and_nobody_without_one() {
        let mut r = room(3);
        // Guest 2 has a bought popper stored in slot 1, guest 3 three gifts already.
        let bought = (0..r.props.len()).find(|&i| r.map.festive_kind(i) == Some(0) && !r.map.gift_pool.goods.contains(&i)).unwrap();
        r.festive.items.insert(bought, FestiveItem { prop: bought, kind: 0, owner: 2, slot: 0, world_tick: 0, toasted: false, roast_start: None, cook: 0 });
        gift(&mut r, 1, 3, "player", json!({"actor":3}), 1).unwrap();
        wait(&mut r);
        gift(&mut r, 3, 3, "all", json!({}), 2).unwrap();
        assert_eq!((slots(&r, 2), slots(&r, 3), slots(&r, 4)), ([-1, 3, 3], [1, 1, 1], [3, 3, 3]));
        let note = &r.festive_snapshot()["gifts"][1];
        assert_eq!((note["full"].clone(), note["short"].clone(), note["given"].as_array().unwrap().len()), (json!([3]), json!(1), 3));
        // A purchase cannot be stored where a gift is.
        ready(&mut r, 4); let (b, s) = (bought, 0);
        r.festive.items.get_mut(&b).unwrap().owner = 0; r.festive.items.get_mut(&b).unwrap().slot = -1;
        r.festive_place(b, Pose::from_translation(r.eye(&r.players[&4]) - Vector::X * 0.7), true);
        grab(&mut r, 4, b);
        assert_eq!(r.action(4, serde_json::from_value(json!({"action":"festive_use","mode":"store","kind":0,"prop":b,"slot":s})).unwrap()).unwrap_err(), "slot_full");
    }
    #[test]
    fn the_same_press_gives_once_and_presses_are_spaced() {
        let mut r = room(3);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(slots(&r, 2), [0, -1, -1]);
        assert_eq!(gift(&mut r, 0, 1, "all", json!({}), 43).unwrap_err(), "gift_too_soon");
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 43).unwrap();
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(slots(&r, 2), [0, 0, -1], "an old press repeated late is still the same press");
    }
    #[test]
    fn one_player_or_one_team_only() {
        let mut r = room(4);
        for (a, t) in [(2, 1), (3, 1), (4, 2)] { r.quest_command(1, QuestCommand::Assign { actor: a, team: t }).unwrap(); }
        gift(&mut r, 1, 1, "team", json!({"team":1}), 1).unwrap();
        assert_eq!([slots(&r, 2)[0], slots(&r, 3)[0], slots(&r, 4)[0], slots(&r, 5)[0]], [1, 1, -1, -1]);
        wait(&mut r);
        gift(&mut r, GIFT_DRINK + 2, 1, "player", json!({"actor":5}), 2).unwrap();
        assert_eq!([slots(&r, 1)[0], slots(&r, 4)[0], slots(&r, 5)[0]], [-1, -1, 6]);
        assert_eq!(r.festive_snapshot()["gifts"][1]["to"], "player");
    }
    #[test]
    fn a_good_taken_out_comes_from_the_pool_which_caps_how_many_are_out() {
        let mut r = room(4);
        gift(&mut r, 0, 3, "all", json!({}), 1).unwrap();
        ready(&mut r, 2);
        assert_eq!(take(&mut r, 2, 1, 0).unwrap_err(), "slot_changed", "the kind must be the slot's");
        let mut out = vec![];
        for s in 0..3 { let p = take(&mut r, 2, 0, s).unwrap(); out.push(p); away(&mut r, p); }
        assert!(out.iter().all(|p| r.map.gift_pool.goods[..3].contains(p)));
        assert_eq!(r.festive.items[&out[0]].owner, 0);
        assert_eq!(r.festive_snapshot()["handed"].as_array().unwrap().len(), 3);
        assert_eq!(slots(&r, 2), [-1, -1, -1]);
        ready(&mut r, 3);
        assert_eq!(take(&mut r, 3, 0, 0).unwrap_err(), "gift_pool_busy");
        assert_eq!(slots(&r, 3), [0, 0, 0], "refused: the gift stays in the slot");
        // One popped: its prop is back in the pool, and the next one can come out.
        let p = out[0]; let front = r.eye(&r.players[&2]) - Vector::X * 0.7; let b = r.props[p].body; r.physics.bodies[b].set_translation(front, true);
        ready(&mut r, 2); grab(&mut r, 2, p);
        r.action(2, serde_json::from_value(json!({"action":"festive_use","mode":"activate","kind":0,"prop":p})).unwrap()).unwrap();
        assert!(r.physics.bodies[r.props[p].body].is_fixed());
        ready(&mut r, 3);
        assert_eq!(take(&mut r, 3, 0, 0).unwrap(), p);
        // The stall's own six poppers are still all for sale.
        let shelf = (0..r.props.len()).filter(|&i| r.map.festive_kind(i) == Some(0) && !r.map.gift_pool.goods.contains(&i) && !r.festive.items.contains_key(&i)).count();
        assert_eq!(shelf, FESTIVE_PER_KIND);
    }
    #[test]
    fn a_gift_stored_again_is_a_gift_and_keeps_its_roast() {
        let mut r = room(1);
        gift(&mut r, MARSHMALLOW, 1, "all", json!({}), 1).unwrap();
        ready(&mut r, 2);
        let p = take(&mut r, 2, MARSHMALLOW, 0).unwrap();
        r.festive.items.get_mut(&p).unwrap().toasted = true;
        grab(&mut r, 2, p);
        r.action(2, serde_json::from_value(json!({"action":"festive_use","mode":"store","kind":MARSHMALLOW,"prop":p,"slot":2})).unwrap()).unwrap();
        assert_eq!(r.gift_in_slot(2, 2), Some(GiftUnit { kind: 3, toasted: true }));
        assert!(!r.festive.items.contains_key(&p) && parked(&r) && r.players[&2].grab.is_none());
        let q = take(&mut r, 2, MARSHMALLOW, 2).unwrap();
        assert!(r.festive.items[&q].toasted);
    }
    #[test]
    fn a_gifted_drink_is_a_full_cup_from_the_pool_and_the_stall_keeps_its_six() {
        let mut r = room(3);
        let kind = 3;
        gift(&mut r, GIFT_DRINK + kind, 1, "all", json!({}), 1).unwrap();
        let stall_cup = r.map.drinks.len() + kind;
        ready(&mut r, 2);
        let p = take(&mut r, 2, GIFT_DRINK + kind, 0).unwrap();
        let d = r.drinks.iter().position(|c| c.prop == p).unwrap();
        assert!(d >= r.map.cups() && d % 6 == kind, "a pool cup of that drink");
        assert_eq!((r.drinks[d].sips, r.drinks[d].bought), (CUP_SIPS, 2));
        assert!(r.physics.bodies[r.props[r.drinks[stall_cup].prop].body].is_fixed(), "the stall's cup is not touched");
        grab(&mut r, 2, p);
        r.tick += crate::ticks(2.); // (the sip spacing counts from the world's start)
        r.action(2, Action::DrinkSip { drink: d }).unwrap();
        assert_eq!(r.drinks[d].sips, CUP_SIPS - 1);
        ready(&mut r, 3); let p3 = take(&mut r, 3, GIFT_DRINK + kind, 0).unwrap(); away(&mut r, p3);
        ready(&mut r, 4);
        assert_eq!(take(&mut r, 4, GIFT_DRINK + kind, 0).unwrap_err(), "gift_pool_busy", "two cups of a kind out at most");
        // Drunk up and put down: tidied home like the stall's cups, and the pool has it again.
        if r.players[&2].grab.is_some() { r.action(2, Action::PropRelease).unwrap(); }
        assert!(r.prop_holders(p).next().is_none());
        r.drinks[d].sips = 0; r.drinks[d].idle = CUP_REFILL_TICKS + 1;
        r.props_tidy();
        assert!(r.physics.bodies[r.props[p].body].is_fixed() && r.drinks[d].sips == CUP_SIPS);
        ready(&mut r, 4);
        assert_eq!(take(&mut r, 4, GIFT_DRINK + kind, 0).unwrap(), p);
        // The stall still sells its cup of that kind.
        let b = r.players[&3].body; let c = r.map.point(r.map.stall.as_ref().unwrap().counter); r.physics.bodies[b].set_translation(c, true);
        r.action(3, Action::DrinkBuy { kind }).unwrap();
    }
    #[test]
    fn gifts_wait_for_those_who_leave_and_survive_a_world_restart() {
        let mut r = room(2);
        let unmarked = r.evening_mark();
        gift(&mut r, 1, 2, "all", json!({}), 1).unwrap();
        assert_ne!(unmarked, r.evening_mark(), "a gift makes the checkpoint due");
        r.leave(3).unwrap();
        assert!(!r.festive.gift.slots.contains_key(&3));
        let saved = serde_json::to_value(r.saved()).unwrap();
        let two = json!([{"kind":1},{"kind":1},null]);
        assert_eq!(saved["gift_slots"], json!({"Host":two,"guest 2":two,"guest 3":two}));
        let mut back = Room::restore(serde_json::from_value(saved).unwrap(), r.map.clone(), 2).unwrap();
        back.join(5, "guest 3".into()).unwrap();
        assert_eq!(slots(&back, 5), [1, 1, -1]);
        back.join(6, "late".into()).unwrap();
        assert_eq!(slots(&back, 6), [-1; 3], "late joiners get nothing");
        // A world without gifts writes the checkpoint 2.24 reads.
        let plain = serde_json::to_value(room(1).saved()).unwrap();
        assert!(plain.get("gifts").is_none() && plain.get("gift_slots").is_none());
        // A damaged entry is dropped, not the room.
        let mut bad = plain.clone();
        bad["gift_slots"] = json!({"x":[{"kind":99},null,null]});
        assert!(Room::restore(serde_json::from_value(bad).unwrap(), r.map.clone(), 3).unwrap().festive.gift.kept_slots.is_empty());
    }
    #[test]
    fn first_pass_bag_gifts_still_load_into_the_bag() {
        let mut old = serde_json::to_value(room(1).saved()).unwrap();
        old["gifts"] = json!({"guest 4":[1,0,2,0]});
        let mut r = Room::restore(serde_json::from_value(old).unwrap(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 2).unwrap();
        r.join(4, "guest 4".into()).unwrap();
        assert_eq!(bag(&r, 4), [1, 0, 2, 0]);
        assert_eq!(slots(&r, 4), [-1; 3]);
        // Leaving refunds no coin for them and keeps them by name, as in the first pass.
        let coins = r.tokens(4);
        r.leave(4).unwrap();
        assert_eq!(r.festive.gift.kept["guest 4"], [1, 0, 2, 0]);
        r.join(9, "guest 4".into()).unwrap();
        assert_eq!((bag(&r, 9), r.tokens(9)), ([1, 0, 2, 0], coins));
    }
    #[test]
    fn past_the_three_slots_sparklers_go_into_the_bag_and_nothing_else_does() {
        let mut r = room(2);
        gift(&mut r, 0, 3, "all", json!({}), 1).unwrap();
        wait(&mut r);
        gift(&mut r, SPARKLER, 3, "all", json!({}), 2).unwrap();
        for a in 1..=3 { assert_eq!((slots(&r, a), bag(&r, a)), ([0, 0, 0], [0, 3, 0, 0])); }
        let note = &r.festive_snapshot()["gifts"][1];
        assert_eq!((note["given"].as_array().unwrap().len(), note["full"].as_array().unwrap().len(), note["short"].clone()), (3, 0, json!(0)));
        wait(&mut r);
        assert_eq!(gift(&mut r, 2, 1, "all", json!({}), 3).unwrap_err(), "gift_slots_full");
        // They were never paid for: leaving brings no coins, and they wait by name.
        let coins = r.tokens(2);
        r.leave(2).unwrap();
        r.join(9, "guest 2".into()).unwrap();
        assert_eq!((slots(&r, 9), bag(&r, 9), r.tokens(9)), ([0, 0, 0], [0, 3, 0, 0], coins));
    }
    #[test]
    fn a_gifted_sparkler_comes_out_of_its_slot_into_the_hand() {
        let mut r = room(5);
        gift(&mut r, SPARKLER, 3, "all", json!({}), 1).unwrap();
        let msg = |s: usize| serde_json::from_value::<Action>(json!({"action":"festive_use","mode":"take","kind":SPARKLER,"slot":s})).unwrap();
        // Out of the slot into the hand, and the next one into the bag behind it. No prop of the pool moves.
        r.action(3, msg(0)).unwrap();
        assert_eq!((slots(&r, 3), bag(&r, 3), r.festive.bags[&3].held), ([-1, 1, 1], [0, 1, 0, 0], Some(SPARKLER)));
        r.action(3, msg(1)).unwrap();
        assert_eq!((slots(&r, 3), bag(&r, 3), r.festive.bags[&3].held), ([-1, -1, 1], [0, 2, 0, 0], Some(SPARKLER)));
        assert_eq!(r.action(3, msg(1)).unwrap_err(), "slot_changed", "a second press takes nothing twice");
        for _ in 0..2 { r.action(3, serde_json::from_value(json!({"action":"festive_use","mode":"use","kind":SPARKLER})).unwrap()).unwrap(); }
        assert_eq!((bag(&r, 3), r.festive.sparklers_burning(3, r.tick)), ([0; 4], 2));
        // With a prop in the hand there is no hand: said as before, and nothing is lost.
        let cup = r.drinks[0].prop;
        r.players.get_mut(&4).unwrap().grab = Some(Grab { prop: cup, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw: 0., rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        assert_eq!(r.action(4, msg(0)).unwrap_err(), "already_holding");
        assert_eq!(slots(&r, 4), [1, 1, 1]);
        assert!(parked(&r) && r.festive.items.is_empty());
    }
    #[test]
    fn everything_the_pool_has_taken_out_at_once_is_told_to_everybody() {
        let mut r = room(20);
        let kinds: Vec<usize> = [0, CONFETTI, MARSHMALLOW].into_iter().flat_map(|k| [k; GIFT_POOL_GOODS]).chain((0..6).flat_map(|k| [GIFT_DRINK + k; GIFT_POOL_CUPS])).collect();
        assert_eq!(kinds.len(), 21);
        for (a, &k) in (1..).zip(&kinds) {
            assert!(r.gift_land(a, GiftUnit { kind: k as u8, toasted: false }));
            let at = r.map.point([(a % 4) as f32 * 2.8 - 3.6, 0.85, -2.2 - (a / 4) as f32 * 1.1]);
            r.physics.bodies[r.players[&a].body].set_translation(at, true);
        }
        r.step();
        for a in 1..=21 { let at = r.eye(&r.players[&a]) - Vector::X; look(&mut r, a, at); }
        for (a, &k) in (1..).zip(&kinds) { r.action(a, serde_json::from_value(json!({"action":"festive_use","mode":"take","kind":k,"slot":0})).unwrap()).unwrap(); }
        assert_eq!(r.festive_snapshot()["handed"].as_array().unwrap().len(), 21);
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
