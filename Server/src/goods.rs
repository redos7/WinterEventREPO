// The newer goods of the New Year stall: a list that grows (frame.md in the notes says how to add one).
//
// They are no props. A prop's number is one byte on the wire and 255 serve the whole estate, so every pool of props runs dry
// in a full hall (that was the sparkler bug of 30 Dec). One of these lives with its guest: in the hand, worn, or in the bag,
// and is told on the guest's own row, of which the adapter sends only what changed. Whoever buys one has one, however many
// others do. The host's gifts follow the rule of his other gifts (RED, 30 Dec): everybody gets theirs into the bag, and three of a
// kind are out of the bags at once in the whole room (`gifts_full`); who has a bought one as well takes that out meanwhile. Only the
// glasses are free of it (RED, 30 Dec): they are worn all evening, and three guests would have kept everybody else's in the bag.
//
// The commands ride `quest` ({"do":"goods","k":{"op":...}}): the adapter passes on only the names of actions it knows.
// What a thing does stands in its own file, as one row of GOODS and the functions in it.

/// Saved by these numbers, never to be changed: 0 to 13 what the stall always sold (goods_classics.rs), from here on the newer ones.
#[cfg(test)]
const GOODS_FIRST: usize = 20;
const MANDARIN: u8 = 20;
const COOKIE: u8 = 21;
const LOLLIPOP: u8 = 22;
const SUSHKI: u8 = 23;
const CHESTNUTS: u8 = 24;
const LANTERN: u8 = 25;
const FOUNTAIN: u8 = 26;
const GLASSES: u8 = 27;
const POSTCARD: u8 = 28;
/// The bottle of sparkling wine (goods_wine.rs).
const WINE: u8 = 29;
const BUBBLES: u8 = 30;
const BAUBLE: u8 = 31;
// 40 to 48: the fireworks (goods_salute.rs).
/// Out of the baskets under the great tree, free (great_tree.rs).
const ORNAMENT: u8 = 32;

/// One row a thing.
struct Good {
    kind: u8,
    price: u32,
    /// Pieces, bites or licks of a fresh one.
    uses: u8,
    /// On sale and to be given away. False: the row is only a place kept.
    ready: bool,
    /// What the keys do with it. `actor` pressed; for `Ask` the thing is somebody else's.
    act: fn(&mut Room, i32, &GoodsAct) -> Result<()>,
    /// Every tick while it is in a hand or worn, for what goes on by itself.
    step: Option<fn(&mut Room, i32)>,
}
/// (No length: whoever adds a thing adds a line, and nobody's merge is about a number.)
const GOODS: &[Good] = &[
    Good { kind: 0, price: FESTIVE_PRICES[0], uses: 1, ready: true, act: Room::popper_act, step: None },
    Good { kind: SPARKLER as u8, price: FESTIVE_PRICES[1], uses: 1, ready: true, act: Room::sparkler_act, step: None },
    Good { kind: CONFETTI as u8, price: FESTIVE_PRICES[2], uses: 1, ready: true, act: Room::popper_act, step: None },
    Good { kind: MARSHMALLOW as u8, price: FESTIVE_PRICES[3], uses: 1, ready: true, act: Room::marshmallow_act, step: None },
    Good { kind: BAG_DRINK, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_DRINK + 1, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_DRINK + 2, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_DRINK + 3, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_DRINK + 4, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_DRINK + 5, price: 1, uses: CUP_SIPS, ready: true, act: Room::drink_act, step: None },
    Good { kind: BAG_CRACKER, price: FESTIVE_PRICES[PETARD], uses: 1, ready: true, act: Room::cracker_act, step: Some(Room::cracker_step) },
    Good { kind: BAG_TICKET, price: 1, uses: 1, ready: true, act: Room::ticket_act, step: None },
    Good { kind: BAG_KIT, price: BONFIRE_PRICE, uses: 1, ready: true, act: Room::kit_act, step: None },
    Good { kind: BAG_TREAT, price: CAT_TREAT_PRICE, uses: 1, ready: true, act: Room::treat_act, step: None },
    Good { kind: MANDARIN, price: 1, uses: 8, ready: true, act: Room::mandarin_act, step: Some(Room::mandarin_step) },
    Good { kind: COOKIE, price: 1, uses: 2, ready: true, act: Room::cookie_act, step: Some(Room::cookie_step) },
    Good { kind: LOLLIPOP, price: 1, uses: 16, ready: true, act: Room::lollipop_act, step: None },
    Good { kind: SUSHKI, price: 1, uses: 9, ready: true, act: Room::sushki_act, step: None },
    Good { kind: CHESTNUTS, price: 2, uses: 6, ready: true, act: Room::chestnuts_act, step: None },
    Good { kind: LANTERN, price: 2, uses: 1, ready: true, act: Room::lantern_act, step: None },
    Good { kind: FOUNTAIN, price: 2, uses: 1, ready: true, act: Room::fountain_act, step: None },
    Good { kind: GLASSES, price: 2, uses: 1, ready: true, act: Room::glasses_act, step: None },
    Good { kind: POSTCARD, price: 1, uses: 1, ready: true, act: Room::postcard_act, step: None },
    Good { kind: WINE, price: 4, uses: WINE_THIRDS, ready: true, act: Room::wine_act, step: Some(Room::wine_step) },
    Good { kind: BUBBLES, price: 1, uses: 30, ready: true, act: Room::bubbles_act, step: Some(Room::bubbles_step) },
    Good { kind: BAUBLE, price: 2, uses: 1, ready: true, act: Room::bauble_act, step: None },
    Good { kind: CANDLE, price: 2, uses: CANDLE_BALLS, ready: true, act: Room::candle_act, step: Some(Room::candle_step) },
    Good { kind: BLOOM, price: 3, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: WILLOW, price: 3, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: FLAKE, price: 4, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: BIRD, price: 5, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: VEIL, price: 5, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: GALAXY, price: 5, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: BATTERY, price: 6, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: VOLLEY, price: 6, uses: 1, ready: true, act: Room::salute_act, step: None },
    Good { kind: ORNAMENT, price: 0, uses: 1, ready: true, act: Room::ornament_act, step: None },
    // What the bar pours (bar.rs): never sold, never the host's to give.
    Good { kind: COCKTAIL, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 1, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 2, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: SNOW_FIRE, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 4, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 5, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 6, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: COCKTAIL + 7, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: MOON_MILK, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: SURPRISE, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: FIVE_MINUTES, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
    Good { kind: PLEASANT, price: 0, uses: COCKTAIL_GULPS, ready: true, act: Room::cocktail_act, step: Some(Room::cocktail_step) },
];
fn good(kind: usize) -> Option<&'static Good> { GOODS.iter().find(|g| usize::from(g.kind) == kind && g.ready) }

/// How near a friend must stand to be given something, eye to eye.
const GOODS_REACH: f32 = 2.8;
/// Only what a number can hold: nobody meets it.
const GOODS_PURSE: u16 = 999;
const GOODS_NAMES: usize = 1024;

#[derive(Clone, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum GoodsAct {
    Buy { kind: usize },
    /// Out of the bag into the hand, or off the neck or the face into the hand. What was in the hand goes into the bag.
    Take { kind: usize },
    Stow,
    /// The use key, tapped.
    Use,
    /// The use key, held (`on`) and let go: whistling, putting on, filling.
    Hold { on: bool },
    /// `strength` 0 to 1; `aim`: yaw and pitch at the moment of letting go.
    Throw { strength: f32, #[serde(default)] aim: Option<[f32; 2]> },
    /// To a friend: a piece of it, or the whole when it is not begun.
    Give { to: i32 },
    /// From a friend's: a piece. Of one's own when it is worn.
    Ask { of: i32, kind: usize },
    /// Whatever else a thing wants to be told (a picture chosen, a few words).
    Set { #[serde(default)] n: u32, #[serde(default)] text: String },
    /// A match to the nearest thing that stands about unlit (goods_show.rs).
    Light,
    /// What is held with the grabber goes into the bag.
    Keep,
    /// A cocktail: the good in the hand becomes a glass of the world in the grabber (`real`), or the other way (bar_glasses.rs).
    Glass { real: bool },
    /// The burning sparkler last lit, into the snow or down where one looks.
    Plant,
    /// A finger into bubble `n` of the string or the big one told with the number `id` (goods_glass.rs).
    Pop { id: u32, n: u8 },
    /// The bauble or ornament in the hand onto this place of the great tree; one's own down again; a finger to anybody's.
    Hang { seat: u16 },
    Unhang { seat: u16 },
    Touch { seat: u16 },
}

/// One of them, wherever it is.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct Ware {
    kind: u8,
    /// Pieces left.
    uses: u8,
    /// How far it is: each thing's own.
    #[serde(default, skip_serializing_if = "is_zero_u8")] phase: u8,
    /// Which one it is (a colour, a fortune, a picture).
    #[serde(default, skip_serializing_if = "is_zero_u32")] v: u32,
    /// Ticks since it was first in a hand (what is hot grows cold), counted while it is out or in the bag.
    #[serde(default, skip_serializing_if = "is_zero_u32")] age: u32,
    #[serde(default, skip_serializing_if = "String::is_empty")] text: String,
    /// The host gave it.
    #[serde(default, skip_serializing_if = "is_false")] gift: bool,
    /// A cup that is not as it was served: exactly what is in it (pour.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")] cup: Option<CupKept>,
    /// The same of a glass of the bar (bar_glasses.rs).
    #[serde(default, skip_serializing_if = "Option::is_none")] glass: Option<GlassKept>,
}
fn is_zero_u32(v: &u32) -> bool { *v == 0 }
impl Ware {
    fn new(g: &Good) -> Ware { Ware { kind: g.kind, uses: g.uses, ..Default::default() } }
    fn fresh(&self) -> bool { good(self.kind.into()).is_some_and(|g| { *self == Ware { gift: self.gift, ..Ware::new(g) } }) }
}
/// One in a hand or worn.
#[derive(Clone, Debug)]
struct Held {
    ware: Ware,
    /// A new one for every time it comes to a hand, so that everybody sees it come.
    id: u64,
    /// Since when it is in this phase, and until when a movement lasts.
    since: u64,
    busy: u64,
    /// When it was new (`age`).
    born: u64,
    /// The use key is held down since.
    hold: u64,
    /// Where it came from: 0 the bag, -1 the counter, else the friend.
    from: i32,
}
#[derive(Clone, Debug, Default)]
struct GoodsBag {
    /// Not begun: bought ones, and the host's gifts.
    sealed: BTreeMap<u8, u16>,
    gifts: BTreeMap<u8, u16>,
    /// Begun ones, put away.
    open: Vec<(Ware, u64)>,
    hand: Option<Held>,
    worn: Vec<Held>,
    /// The card put away last was a blank one: the digit brings a written one next (Room::goods_take).
    blank_last: bool,
}
/// What everybody near sees happen.
#[derive(Clone, Debug)]
struct GoodsEvent { id: u64, what: u8, kind: u8, actor: i32, other: i32, start: u64, until: u64, v: u32, at: Vector, way: Vector }
/// A piece is eaten: `actor`'s thing, `other` eats, `v` the piece's number.
const DID_BITE: u8 = 1;
/// The whole of it goes from hand to hand.
const DID_PASS: u8 = 2;
/// It flies: from `at` with the speed `way`.
const DID_FLY: u8 = 3;
/// It ends its flight at `at`, `way` is the surface's; `other` the guest it hit, `v` the flight's number.
const DID_BURST: u8 = 4;
/// It stands or rises in the world by itself (`way`: up, or its drift), to the end of the event.
const DID_OUT: u8 = 5;
/// Anything of its own, `v` says what.
const DID_CUE: u8 = 6;

struct GoodsFlight { event: u64, kind: u8, actor: i32, at: Vector, way: Vector, until: u64, v: u32 }
#[derive(Default)]
struct Goods {
    bags: BTreeMap<i32, GoodsBag>,
    events: Vec<GoodsEvent>,
    flights: Vec<GoodsFlight>,
    serial: u64,
    /// What those who left had, by name; and which fortunes each name has had.
    kept: BTreeMap<String, SavedBag>,
    fortunes: BTreeMap<String, Vec<u8>>,
    /// The host has switched the postcards off.
    cards_off: bool,
    /// Props of the world that came out of a bag (goods_classics.rs), and the marshmallows held to a fire.
    out: BTreeMap<usize, OutOfBag>,
    roasting: BTreeMap<i32, HandRoast>,
    /// And the guests' fireworks.
    salutes_off: bool,
}
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
struct SavedBag {
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")] sealed: BTreeMap<u8, u16>,
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")] gifts: BTreeMap<u8, u16>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")] open: Vec<Ware>,
    #[serde(default, skip_serializing_if = "Vec::is_empty")] worn: Vec<Ware>,
}
impl SavedBag { fn is_empty(&self) -> bool { self.sealed.is_empty() && self.gifts.is_empty() && self.open.is_empty() && self.worn.is_empty() } }
/// The side file's part (engine.rs, EstateFile). An older world passes over it.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct SavedGoods {
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")] bags: BTreeMap<String, SavedBag>,
    #[serde(default, skip_serializing_if = "BTreeMap::is_empty")] fortunes: BTreeMap<String, Vec<u8>>,
    #[serde(default, skip_serializing_if = "std::ops::Not::not")] cards_off: bool,
    #[serde(default, skip_serializing_if = "std::ops::Not::not")] salutes_off: bool,
    /// Everything is in here: what the save itself says in the slots and bags of 2.36.1 is only a copy for that world.
    #[serde(default, skip_serializing_if = "std::ops::Not::not")] whole: bool,
}
impl SavedGoods { pub(crate) fn is_empty(&self) -> bool { self.bags.is_empty() && self.fortunes.is_empty() && !self.cards_off && !self.salutes_off && !self.whole } }

impl GoodsBag {
    fn put(&mut self, mut ware: Ware, born: u64) {
        Room::lantern_fold(&mut ware);
        // (Its flame is blown out on the way.)
        if usize::from(ware.kind) == MARSHMALLOW { ware.phase &= ROAST_BURNS - 1; }
        if ware.kind == BAG_CRACKER { ware.phase = 0; }
        Room::candle_snuff(&mut ware);
        if ware.fresh() {
            let n = if ware.gift { &mut self.gifts } else { &mut self.sealed }.entry(ware.kind).or_default();
            *n = n.saturating_add(1).min(GOODS_PURSE);
        } else { self.open.push((ware, born)); }
    }
    /// A begun one first, then a gift, then a bought one. `gifts`: whether another gift of this kind may come out now;
    /// `new`: one not begun first (a white marshmallow beside a fire). Cards come round one after another: each can be looked at.
    fn draw(&mut self, kind: u8, tick: u64, gifts: bool, new: bool) -> Result<(Ware, u64)> {
        let whole = new && (self.sealed.contains_key(&kind) || gifts && self.gifts.contains_key(&kind));
        if let Some(k) = if whole { None } else { let fits = |(w, _): &(Ware, u64)| w.kind == kind && (gifts || !w.gift); if kind == POSTCARD { self.open.iter().position(fits) } else { self.open.iter().rposition(fits) } } { return Ok(self.open.remove(k)); }
        let given = self.gifts.contains_key(&kind);
        let gift = given && gifts;
        let from = if gift { &mut self.gifts } else { &mut self.sealed };
        let Some(n) = from.get_mut(&kind) else {
            return Err(if given || self.open.iter().any(|(w, _)| w.kind == kind) { "gift_pool_busy" } else { "no_item" }.into());
        };
        *n -= 1;
        if *n == 0 { from.remove(&kind); }
        Ok((Ware { gift, ..Ware::new(good(kind.into()).ok_or("invalid_festive")?) }, tick))
    }
    fn saved(&self, tick: u64) -> SavedBag {
        let old = |w: &Ware, born: u64| Ware { age: if w.fresh() { 0 } else { tick.saturating_sub(born).min(u32::MAX.into()) as u32 }, ..w.clone() };
        let mut all = GoodsBag { sealed: self.sealed.clone(), gifts: self.gifts.clone(), ..Default::default() };
        for (w, born) in self.open.iter().map(|(w, b)| (w, *b)).chain(self.hand.iter().map(|h| (&h.ware, h.born))) { all.put(old(w, born), born); }
        SavedBag { sealed: all.sealed, gifts: all.gifts, open: all.open.into_iter().map(|(w, _)| w).collect(), worn: self.worn.iter().map(|h| old(&h.ware, h.born)).collect() }
    }
}
impl Goods {
    fn next(&mut self) -> u64 { self.serial += 1; self.serial }
    fn tell(&mut self, what: u8, kind: u8, actor: i32, other: i32, start: u64, seconds: f64, v: u32, at: Vector, way: Vector) -> u64 {
        let id = self.next();
        self.events.push(GoodsEvent { id, what, kind, actor, other, start, until: start + crate::ticks(seconds), v, at, way });
        id
    }
    fn hand(&self, actor: i32) -> Option<&Held> { self.bags.get(&actor)?.hand.as_ref() }
    fn hand_mut(&mut self, actor: i32) -> Option<&mut Held> { self.bags.get_mut(&actor)?.hand.as_mut() }
    /// The one in the hand, or the one worn.
    fn thing(&mut self, actor: i32, kind: u8) -> Option<&mut Held> {
        let bag = self.bags.get_mut(&actor)?;
        if bag.hand.as_ref().is_some_and(|h| h.ware.kind == kind) { return bag.hand.as_mut(); }
        bag.worn.iter_mut().find(|h| h.ware.kind == kind)
    }
    /// Gifts of this kind out of the bags now, in hands and worn, in the whole room.
    fn gifts_out(&self, kind: u8) -> usize {
        self.bags.values().flat_map(|b| b.hand.iter().chain(&b.worn)).filter(|h| h.ware.kind == kind && h.ware.gift).count()
            + self.out.values().filter(|o| o.ware.kind == kind && o.ware.gift).count()
    }
    /// No further gift of this kind comes out for now (RED: three goods and two drinks of a kind in the whole room). Never so for
    /// sparklers and for the glasses, however many hold or wear theirs.
    fn gifts_full(&self, kind: u8) -> bool {
        kind != GLASSES && usize::from(kind) != SPARKLER && self.gifts_out(kind) >= if is_drink(kind) { GIFT_POOL_CUPS } else { GIFT_POOL_GOODS }
    }
    /// One piece less; with the last the thing is gone (the event shows the end of it).
    fn spend(&mut self, actor: i32, kind: u8) -> u8 {
        let Some(h) = self.thing(actor, kind) else { return 0 };
        h.ware.uses = h.ware.uses.saturating_sub(1);
        let left = h.ware.uses;
        if left == 0 { self.finish(actor, kind); }
        left
    }
    fn finish(&mut self, actor: i32, kind: u8) {
        let Some(bag) = self.bags.get_mut(&actor) else { return };
        if bag.hand.as_ref().is_some_and(|h| h.ware.kind == kind) { bag.hand = None; } else { bag.worn.retain(|h| h.ware.kind != kind); }
    }
}
fn goods_mix(a: u64, b: u64) -> u64 {
    let mut x = a.wrapping_mul(0x9E37_79B9_7F4A_7C15) ^ b.wrapping_mul(0xC2B2_AE3D_27D4_EB4F);
    x ^= x >> 29; x = x.wrapping_mul(0xBF58_476D_1CE4_E5B9); x ^ (x >> 32)
}

impl Room {
    fn goods_command(&mut self, actor: i32, k: GoodsAct) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        if p.removed || p.role.flying || p.role.visit.is_some() || p.tumble.is_some() || self.is_jailed(actor) { return Err("cannot_use".into()); }
        // (A bonfire says itself that it wants the open: bonfire.rs.)
        let kit = k == GoodsAct::Use && self.goods.hand(actor).is_some_and(|h| h.ware.kind == BAG_KIT);
        if !kit && (p.under_ice(self.library_door, at) || p.aloft(self.library_door, at)) { return Err("out_of_reach".into()); }
        match k {
            GoodsAct::Buy { kind } => self.goods_buy(actor, kind)?,
            GoodsAct::Take { kind } => self.goods_take(actor, kind)?,
            GoodsAct::Stow => if !self.goods_stow(actor) { return Err("not_holding_item".into()); },
            GoodsAct::Light => self.fountain_match(actor)?,
            GoodsAct::Keep => self.goods_keep(actor)?,
            GoodsAct::Glass { real } => self.bar_glass_switch(actor, real)?,
            GoodsAct::Plant => self.sparkler_plant(actor)?,
            GoodsAct::Pop { id, n } => self.bubble_pop(actor, id, n)?,
            GoodsAct::Unhang { seat } => self.ornament_down(actor, seat)?,
            GoodsAct::Touch { seat } => self.ornament_touch(actor, seat)?,
            GoodsAct::Ask { of, kind } => {
                let g = good(kind).ok_or("invalid_festive")?;
                if of != actor { self.goods_reach(actor, of)?; }
                if self.goods.thing(of, g.kind).is_none() { return Err("no_item".into()); }
                (g.act)(self, actor, &k)?;
            }
            _ => {
                let kind = self.goods.hand(actor).ok_or("not_holding_item")?.ware.kind;
                if let GoodsAct::Give { to } = k { if to == actor { return Err("cannot_use".into()); } self.goods_reach(actor, to)?; }
                (good(kind.into()).ok_or("invalid_festive")?.act)(self, actor, &k)?;
            }
        }
        self.revision += 1;
        Ok(())
    }
    fn goods_buy(&mut self, actor: i32, kind: usize) -> Result<()> {
        // (What the bar pours has words of its own; what else has no price is simply not on sale.)
        if poured(kind.min(255) as u8) { return Err("not_for_sale".into()); }
        let g = good(kind).filter(|g| g.price > 0).ok_or("invalid_festive")?;
        if g.kind == POSTCARD && self.goods.cards_off { return Err("postcards_off".into()); }
        if self.goods.salutes_off && powder(g.kind) { return Err("salutes_off".into()); }
        if g.kind == BAG_CRACKER && self.festive.petards.off { return Err("petards_off".into()); }
        if g.kind == BAG_TICKET { self.ticket_window(actor)?; }
        else {
            let stall = self.map.stall.as_ref().ok_or("no_stall")?;
            let p = &self.players[&actor];
            if p.seat.is_some() || self.physics.bodies[p.body].translation().distance(self.map.point(stall.counter)) > STALL_REACH { return Err("out_of_reach".into()); }
        }
        if self.tokens(actor) < g.price { return Err("no_tokens".into()); }
        for _ in 0..g.price { self.token_spend(actor)?; }
        if g.kind == BAG_TICKET { self.festive.ticket_at = Activities::clock(self.tick); }
        // Over the counter into the hand; with something in it already, into the bag.
        let free = p_hand_free(&self.players[&actor]) && self.goods.hand(actor).is_none();
        let tick = self.tick;
        for _ in 1..goods_pack(g.kind) { self.goods.bags.entry(actor).or_default().put(Ware::new(g), tick); }
        if is_drink(g.kind) {
            // (No cup or no room for one just now: it waits in the bag.)
            self.goods.bags.entry(actor).or_default().put(Ware::new(g), tick);
            if free { let _ = self.cup_take(actor, g.kind); }
        }
        else if free { self.goods_to_hand(actor, Ware::new(g), self.tick, -1); }
        else { self.goods.bags.entry(actor).or_default().put(Ware::new(g), self.tick); }
        Ok(())
    }
    /// (What is in it already goes into the bag, never away: a bartender may have been given something while he mixed.)
    fn goods_to_hand(&mut self, actor: i32, ware: Ware, born: u64, from: i32) {
        self.goods_stow(actor);
        self.goods_in_hand(actor, ware, born, from);
        self.sparkler_make_room(actor, 2);
    }
    fn goods_in_hand(&mut self, actor: i32, mut ware: Ware, born: u64, from: i32) {
        let id = self.goods.next();
        let tick = self.tick;
        // Red or amber: seen when it first comes out, and it stays so in the bag and in a friend's hand.
        if ware.kind == LOLLIPOP && ware.v == 0 { ware.v = 1 + (goods_mix(id, tick) & 1) as u32; }
        self.goods.bags.entry(actor).or_default().hand = Some(Held { ware, id, since: tick, busy: tick + crate::ticks(0.35), born, hold: 0, from });
    }
    fn goods_take(&mut self, actor: i32, kind: usize) -> Result<()> {
        let g = good(kind).ok_or("invalid_festive")?;
        if g.kind == POSTCARD && self.goods.cards_off { return Err("postcards_off".into()); }
        if self.goods.salutes_off && powder(g.kind) { return Err("salutes_off".into()); }
        if is_drink(g.kind) { return self.cup_take(actor, g.kind); }
        if !p_hand_free(&self.players[&actor]) { return Err("already_holding".into()); }
        if self.goods.hand(actor).is_some_and(|h| h.ware.kind == g.kind) { return Ok(()); }
        if cocktail(g.kind) && !self.glasses.is_empty() { return self.cocktail_take(actor, g.kind); }
        let gifts = self.gift_may_come(g.kind);
        // Beside a fire one wants a marshmallow to roast, elsewhere the roasted one.
        let at = self.physics.bodies[self.players[&actor].body].translation();
        let new = usize::from(g.kind) == MARSHMALLOW && (self.map.near_fire(at) || FestiveShop::near_bonfire(&self.festive.bonfires, at, self.tick));
        let bag = self.goods.bags.get_mut(&actor).ok_or("no_item")?;
        // Whoever has been given a card must still find the blank one to answer with: a blank one, then a written one, turn about.
        let new = new || g.kind == POSTCARD && !bag.blank_last;
        let worn = bag.worn.iter().position(|h| h.ware.kind == g.kind);
        let (ware, born) = match worn {
            Some(k) => { let h = bag.worn.remove(k); (h.ware, h.born) }
            None => bag.draw(g.kind, self.tick, gifts, new)?,
        };
        self.goods_stow(actor);
        self.goods_to_hand(actor, ware, born, 0);
        Ok(())
    }
    /// What is in the hand goes into the bag, as it is. (A movement that was going on is over with that.)
    fn goods_stow(&mut self, actor: i32) -> bool {
        // (One whose fuse burns is not put into a pocket: it drops.)
        if self.goods.hand(actor).is_some_and(|h| h.ware.kind == BAG_CRACKER && h.ware.phase != 0) && self.goods_let_fly(actor, 0., None).is_ok() { return true; }
        let Some(bag) = self.goods.bags.get_mut(&actor) else { return false };
        let Some(h) = bag.hand.take() else { return false };
        if h.ware.kind == POSTCARD { bag.blank_last = h.ware.fresh(); }
        bag.put(h.ware, h.born);
        true
    }
    /// From the hand onto the neck or the face. One of a kind is worn; another goes into the bag.
    fn goods_wear(&mut self, actor: i32) -> Result<()> {
        let tick = self.tick;
        let bag = self.goods.bags.get_mut(&actor).ok_or("no_item")?;
        let mut h = bag.hand.take().ok_or("not_holding_item")?;
        if let Some(k) = bag.worn.iter().position(|w| w.ware.kind == h.ware.kind) { let old = bag.worn.remove(k); bag.put(old.ware, old.born); }
        (h.since, h.busy, h.hold, h.from) = (tick, tick + crate::ticks(0.7), 0, 0);
        bag.worn.push(h);
        Ok(())
    }
    /// Near enough for hand to hand, and no wall between.
    fn goods_reach(&self, a: i32, b: i32) -> Result<()> {
        let (p, q) = (self.players.get(&a).ok_or("not_joined")?, self.players.get(&b).ok_or("target_not_joined")?);
        if q.removed || q.role.flying || q.role.hidden || q.role.visit.is_some() || q.tumble.is_some() || self.is_jailed(b) { return Err("out_of_reach".into()); }
        let (from, to) = (self.eye(p), self.eye(q));
        let far = from.distance(to);
        if far > GOODS_REACH { return Err("out_of_reach".into()); }
        let filter = QueryFilter::default().exclude_sensors();
        if far > 0.1 && self.physics.cast_ray(&Ray::new(from, (to - from) / far), far, true, filter.exclude_collider(p.collider)).is_some_and(|(c, _)|
            self.physics.colliders[c].parent().is_none_or(|b| self.physics.bodies[b].is_fixed())) { return Err("out_of_reach".into()); }
        Ok(())
    }
    /// A movement is still going on. (The client knows it and does not ask; no words for it.)
    fn goods_idle(&mut self, actor: i32, kind: u8) -> Result<()> {
        let tick = self.tick;
        let h = self.goods.thing(actor, kind).ok_or("no_item")?;
        if tick < h.busy { return Err("goods_busy".into()); }
        Ok(())
    }
    /// One piece of `owner`'s thing into `eater`'s mouth.
    fn goods_bite(&mut self, owner: i32, eater: i32, kind: u8, seconds: f64) {
        let tick = self.tick;
        let Some(h) = self.goods.thing(owner, kind) else { return };
        // (A friend's bite does not keep the owner's hands for as long: five may want one.)
        h.busy = tick + crate::ticks(if owner == eater { seconds } else { 0.45 });
        let v = u32::from(h.ware.uses) | h.ware.v << 8;
        self.goods.tell(DID_BITE, kind, owner, eater, tick, seconds + 0.4, v, Vector::ZERO, Vector::ZERO);
        self.goods.spend(owner, kind);
    }
    /// The whole of it to a friend: into the hand, or into the bag when the hand is taken.
    fn goods_pass(&mut self, actor: i32, to: i32) -> Result<()> {
        let h = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?;
        let free = p_hand_free(&self.players[&to]) && self.goods.hand(to).is_none();
        self.goods.tell(DID_PASS, h.ware.kind, actor, to, self.tick, 1.2, u32::from(free), Vector::ZERO, Vector::ZERO);
        if free { self.goods_to_hand(to, h.ware, h.born, actor); }
        else { self.goods.bags.entry(to).or_default().put(h.ware, h.born); }
        Ok(())
    }
    /// What is in the hand flies where its guest looks.
    fn goods_throw(&mut self, actor: i32, strength: f32, way: Option<[f32; 2]>) -> Result<()> {
        let (from, look) = self.goods_aim(actor, strength, way)?;
        let p = &self.players[&actor];
        let speed = look * (6.5 + 9.5 * strength.clamp(0., 1.)) + self.physics.bodies[p.body].linvel() * 0.6;
        let h = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?;
        let v = u32::from(h.ware.phase) | u32::from(h.ware.uses) << 8 | (h.ware.v & 0xffff) << 16;
        let event = self.goods.tell(DID_FLY, h.ware.kind, actor, 0, self.tick, 5., v, from, speed);
        self.goods.flights.push(GoodsFlight { event, kind: h.ware.kind, actor, at: from, way: speed, until: self.tick + crate::ticks(5.), v });
        Ok(())
    }
    /// A crowded hand is no reason to refuse anything: whatever wants the hand sends the snack into the bag.
    fn goods_make_way(&mut self, actor: i32, action: &Action) {
        let wants = matches!(action, Action::PropGrab { .. } | Action::SnowMake | Action::RoleFlight | Action::FestiveUse { mode: Some(FestiveMode::Equip | FestiveMode::EquipCooked | FestiveMode::Take), .. });
        if wants && self.goods_stow(actor) { self.revision += 1; }
    }
    fn goods_step(&mut self) {
        let tick = self.tick;
        let said = self.goods.events.len();
        self.goods.events.retain(|e| e.until > tick);
        if said != self.goods.events.len() { self.revision += 1; }
        self.goods_fly();
        self.fountains_step();
        self.goods_out_step();
        let holders: Vec<i32> = self.goods.bags.iter().filter(|(_, b)| b.hand.is_some() || !b.worn.is_empty()).map(|(a, _)| *a).collect();
        for actor in holders {
            let Some(p) = self.players.get(&actor) else { continue };
            let at = self.physics.bodies[p.body].translation();
            // One who tumbles, flies, sits in the prison or carries something has no hand for it.
            if (p.tumble.is_some() || p.role.flying || p.grab.is_some() || p.under_ice(self.library_door, at) || p.aloft(self.library_door, at) || self.is_jailed(actor)) && self.goods_stow(actor) { self.revision += 1; }
            let Some(bag) = self.goods.bags.get(&actor) else { continue };
            let kinds: Vec<u8> = bag.hand.iter().chain(&bag.worn).map(|h| h.ware.kind).collect();
            for kind in kinds { if let Some(step) = good(kind.into()).and_then(|g| g.step) { step(self, actor); } }
        }
    }
    fn goods_fly(&mut self) {
        let dt = 1. / crate::ticks(1.) as f32;
        let mut k = 0;
        while k < self.goods.flights.len() {
            let f = &self.goods.flights[k];
            let (at, way) = (f.at, f.way + self.physics.gravity * dt);
            let step = way * dt;
            let far = step.length();
            let thrower = self.players.get(&f.actor).map(|p| p.collider);
            let mut filter = QueryFilter::default().exclude_sensors();
            if let Some(c) = thrower { filter = filter.exclude_collider(c); }
            let hit = (far > 1e-5).then(|| self.physics.cast_ray_and_get_normal(&Ray::new(at, step / far), far + 0.03, true, filter)).flatten();
            let (event, kind, actor, v) = (f.event, f.kind, f.actor, f.v);
            if let Some((c, hit)) = hit {
                let end = at + step / far * hit.time_of_impact;
                let whom = self.players.iter().find(|(_, q)| q.collider == c).map_or(0, |(a, _)| *a);
                self.goods.flights.remove(k);
                self.goods.events.retain(|e| e.id != event);
                self.goods.tell(DID_BURST, kind, actor, whom, self.tick, 14., event as u32, end, hit.normal);
                let _ = v;
                self.revision += 1;
            } else if self.tick >= f.until || !(at + step).is_finite() {
                self.goods.flights.remove(k);
                self.goods.events.retain(|e| e.id != event);
                self.revision += 1;
            } else {
                let f = &mut self.goods.flights[k];
                (f.at, f.way) = (at + step, way);
                k += 1;
            }
        }
    }
    fn goods_leave(&mut self, actor: i32) {
        self.fountains_home(actor);
        let Some(bag) = self.goods.bags.remove(&actor) else { return };
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let mine = bag.saved(self.tick);
        if mine.is_empty() || !self.goods.kept.contains_key(&name) && self.goods.kept.len() >= GOODS_NAMES { return; }
        self.goods.kept.insert(name, mine);
    }
    fn goods_rejoin(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let Some(mine) = self.goods.kept.remove(&name) else { return };
        let tick = self.tick;
        let born = |w: &Ware| tick.saturating_sub(w.age.into());
        let bag = self.goods.bags.entry(actor).or_default();
        for (from, to) in [(mine.sealed, &mut bag.sealed), (mine.gifts, &mut bag.gifts)] {
            for (k, n) in from { let have = to.entry(k).or_default(); *have = have.saturating_add(n).min(GOODS_PURSE); }
        }
        for w in mine.open { let b = born(&w); bag.open.push((w, b)); }
        for w in mine.worn {
            self.goods.serial += 1;
            let b = born(&w);
            // (While they were away three others may have put on theirs.)
            let full = w.gift && self.goods.gifts_full(w.kind);
            let bag = self.goods.bags.entry(actor).or_default();
            if full { bag.put(w, b); continue; }
            bag.worn.push(Held { id: self.goods.serial, since: tick.saturating_sub(crate::ticks(5.)), busy: 0, born: b, hold: 0, from: 0, ware: w });
        }
    }
    pub(crate) fn goods_saved(&self) -> SavedGoods {
        let mut bags = self.goods.kept.clone();
        for (actor, bag) in &self.goods.bags {
            let mine = bag.saved(self.tick);
            if let Some(p) = self.players.get(actor).filter(|_| !mine.is_empty()) { bags.insert(p.name.clone(), mine); }
        }
        for (name, ware, born) in self.bar_wares().into_iter().filter(|w| !w.0.is_empty()) { bags.entry(name).or_default().open.push(Ware { age: self.tick.saturating_sub(born).min(u32::MAX.into()) as u32, ..ware }); }
        // What the fox has in her mouth or in the snow is its owner's.
        for (name, ware, born) in self.fox_owes() {
            let mut one = GoodsBag::default();
            one.put(ware, born);
            let more = one.saved(self.tick);
            let bag = bags.entry(name).or_default();
            for (k, n) in more.sealed { let have = bag.sealed.entry(k).or_default(); *have = have.saturating_add(n).min(GOODS_PURSE); }
            for (k, n) in more.gifts { let have = bag.gifts.entry(k).or_default(); *have = have.saturating_add(n).min(GOODS_PURSE); }
            bag.open.extend(more.open);
        }
        // What lies about belongs to whoever had it last, and what stands unlit in the snow to whoever put it there.
        for (prop, out) in &self.goods.out { if let Some(ware) = self.goods_of_prop(*prop) { bags.entry(out.who.clone()).or_default().put(ware); } }
        for e in self.goods.events.iter().filter(|e| e.what == DID_OUT && stands(e.kind) && e.v & FOUNTAIN_LIT == 0) {
            if let Some(p) = self.players.get(&e.actor) { let bag = bags.entry(p.name.clone()).or_default(); let n = if e.v & FOUNTAIN_GIFT != 0 { &mut bag.gifts } else { &mut bag.sealed }.entry(e.kind).or_default(); *n = n.saturating_add(1).min(GOODS_PURSE); }
        }
        SavedGoods { bags, fortunes: self.goods.fortunes.clone(), cards_off: self.goods.cards_off, salutes_off: self.goods.salutes_off, whole: true }
    }
    /// A damaged or unknown thing is dropped, never the room.
    pub(crate) fn goods_load(&mut self, saved: SavedGoods) {
        let right = |w: &Ware| good(w.kind.into()).is_some_and(|g| (1..=g.uses).contains(&w.uses)) && w.text.chars().count() <= 400;
        // (Without that word it is a save of 2.36.1, or none: what was read from its slots and bags stays.)
        let older = if saved.whole { BTreeMap::new() } else { std::mem::take(&mut self.goods.kept) };
        self.goods.kept = saved.bags.into_iter().filter(|(name, _)| name.chars().count() <= 64).take(GOODS_NAMES).map(|(name, mut b)| {
            for some in [&mut b.sealed, &mut b.gifts] { some.retain(|k, n| good(usize::from(*k)).is_some() && *n > 0); }
            b.open.retain(right); b.open.truncate(64);
            b.worn.retain(right); b.worn.truncate(GOODS.len());
            (name, b)
        }).filter(|(_, b)| !b.is_empty()).collect();
        for (name, b) in older { let mine = self.goods.kept.entry(name).or_default(); for (from, to) in [(b.sealed, &mut mine.sealed), (b.gifts, &mut mine.gifts)] { for (k, n) in from { *to.entry(k).or_default() += n; } } mine.open.extend(b.open); }
        self.goods.cards_off = saved.cards_off;
        self.goods.salutes_off = saved.salutes_off;
        self.goods.fortunes = saved.fortunes.into_iter().filter(|(name, _)| name.chars().count() <= 64).take(GOODS_NAMES).collect();
    }
    /// A gift of the host's: into the bag, whoever they are and however many get one.
    fn goods_land(&mut self, who: i32, kind: usize) -> bool {
        let Some(g) = good(kind).filter(|g| !poured(g.kind)) else { return false };
        let tick = self.tick;
        self.goods.bags.entry(who).or_default().put(Ware { gift: true, ..Ware::new(g) }, tick);
        self.revision += 1;
        true
    }
    /// On the guest's own row, always there (a patch never takes a key away): 0, or [in the hand, [worn], [[kind, how many, how
    /// many of them begun]]]. One in the hand or worn: [kind, id, pieces left, phase, since, born, which one, key held since, from, words].
    fn goods_row(&self, actor: i32) -> Value {
        let Some(bag) = self.goods.bags.get(&actor) else { return json!(0) };
        if bag.hand.is_none() && bag.worn.is_empty() && bag.sealed.is_empty() && bag.gifts.is_empty() && bag.open.is_empty() { return json!(0); }
        let one = |h: &Held| {
            let mut row = json!([h.ware.kind, h.id, h.ware.uses, h.ware.phase, h.since, h.born, h.ware.v, h.hold, h.from]);
            if !h.ware.text.is_empty() { row.as_array_mut().unwrap().push(json!(h.ware.text)); }
            row
        };
        let mut counts: BTreeMap<u8, (u32, u32)> = bag.sealed.iter().map(|(k, n)| (*k, (u32::from(*n), 0))).collect();
        for (k, n) in &bag.gifts { counts.entry(*k).or_default().0 += u32::from(*n); }
        for (w, _) in &bag.open { let c = counts.entry(w.kind).or_default(); c.0 += 1; c.1 += 1; }
        json!([bag.hand.as_ref().map_or(json!(0), one), bag.worn.iter().map(one).collect::<Vec<_>>(), counts.iter().map(|(k, (n, o))| json!([k, n, o])).collect::<Vec<_>>()])
    }
    /// What happens with them: [id, what, kind, whose, other, start, ticks, v] and, where there is a place, it in centimetres and
    /// the way in hundredths.
    /// `long`: what stands or rises for more than a few seconds, in a list of its own. (The adapter sends a changed list whole:
    /// a hall blowing bubbles would else repeat every lantern in the sky with each breath.)
    fn goods_told(&self, long: bool) -> Value {
        let c = |v: f32| (v * 100.).round() as i32;
        self.goods.events.iter().filter(|e| (e.what == DID_OUT && e.until - e.start > crate::ticks(5.)) == long).map(|e| {
            let mut row = vec![json!(e.id), json!(e.what), json!(e.kind), json!(e.actor), json!(e.other), json!(e.start), json!(e.until - e.start), json!(e.v)];
            if e.at != Vector::ZERO { row.extend([e.at.x, e.at.y, e.at.z, e.way.x, e.way.y, e.way.z].map(|v| json!(c(v)))); }
            Value::Array(row)
        }).collect()
    }
    /// The price list: [kind, coins, pieces].
    fn goods_prices(&self) -> Value { GOODS.iter().filter(|g| g.ready && g.price > 0 && !(g.kind == POSTCARD && self.goods.cards_off || g.kind == BAG_CRACKER && self.festive.petards.off || powder(g.kind) && self.goods.salutes_off)).map(|g| json!([g.kind, g.price, g.uses])).collect() }
}
fn p_hand_free(p: &Player) -> bool { p.grab.is_none() }

include!("goods_classics.rs");
include!("goods_treats.rs");
include!("goods_show.rs");
include!("goods_glass.rs");
include!("goods_wine.rs");
include!("goods_salute.rs");
#[cfg(test)]
#[path = "goods_tests.rs"]
mod goods_tests;
#[cfg(test)]
#[path = "goods_classics_tests.rs"]
mod goods_classics_tests;
#[cfg(test)]
#[path = "goods_show_tests.rs"]
mod goods_show_tests;
#[cfg(test)]
#[path = "goods_glass_tests.rs"]
mod goods_glass_tests;
#[cfg(test)]
#[path = "goods_salute_tests.rs"]
mod goods_salute_tests;
