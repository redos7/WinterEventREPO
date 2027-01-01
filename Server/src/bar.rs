// The bar «Полярная звезда»: the bartender, what he mixes, who ordered what, what stands on the counter, the tip jar, the tower of glasses.
//
// A cocktail is one of the goods (goods.rs) with a kind of its own: it lives with its guest, takes no prop, and nobody is refused one because
// others hold theirs. Only it is neither sold nor given by the host: the one way to a new one is through the hands of whoever mixes it.
//
// The hands are the mod's (how far a bottle is tipped, how the shaker goes). The world keeps the order of the steps, the shortest time each
// can take, and what comes of it. The commands ride `quest` ({"do":"bar","k":{"op":...}}), as the goods' do: the adapter knows that name.

/// Saved by these numbers, never to be changed; 60 to 79 are kept for what is poured here.
const COCKTAIL: u8 = 60;
const SNOW_FIRE: u8 = 63;
const MOON_MILK: u8 = 68;
const SURPRISE: u8 = 69;
const FIVE_MINUTES: u8 = 70;
const PLEASANT: u8 = 71;
const LAST_COCKTAIL: u8 = PLEASANT;
fn poured(kind: u8) -> bool { (COCKTAIL..80).contains(&kind) }
fn cocktail(kind: u8) -> bool { (COCKTAIL..=LAST_COCKTAIL).contains(&kind) }
/// Gulps in a glass, and how long one takes.
const COCKTAIL_GULPS: u8 = 6;
const GULP_SECONDS: f64 = 1.3;

/// What the hands do in a step, and the least time (s) it takes them. The number between says which tool or bottle (the mod's list).
const GLASS: u8 = 0;
const ICE: u8 = 1;
const POUR: u8 = 2;
const SHAKE: u8 = 3;
const STIR: u8 = 4;
const STRAIN: u8 = 5;
const GARNISH: u8 = 6;
const TOUCH: u8 = 7;
type Step = (u8, u8, f32);
/// Mod/BarRecipes.cs has the same list (a test reads it).
const RECIPES: [&[Step]; 12] = [
    // Полярная звезда: clear and cold, stirred; its star of ice; a breath of frost.
    &[(GLASS, 0, 0.5), (POUR, 0, 1.2), (POUR, 1, 1.0), (STIR, 0, 1.6), (GARNISH, 0, 0.8), (TOUCH, 0, 0.8)],
    // Северное сияние: violet below, green over the back of a spoon, a slice of starfruit.
    &[(GLASS, 1, 0.5), (ICE, 0, 0.7), (POUR, 2, 1.2), (POUR, 3, 1.4), (GARNISH, 1, 0.8), (TOUCH, 1, 0.7)],
    // Золотая полночь: midnight blue, sparkling wine on top, gold leaf, the clock hand.
    &[(GLASS, 2, 0.5), (POUR, 4, 1.0), (POUR, 5, 1.4), (TOUCH, 2, 0.8), (GARNISH, 2, 0.7)],
    // Огненный снег: shaken to a white foam, then lit.
    &[(GLASS, 3, 0.5), (POUR, 6, 1.0), (ICE, 0, 0.7), (SHAKE, 0, 2.2), (STRAIN, 0, 1.0), (TOUCH, 3, 0.9)],
    // Снежная королева: shaken with much ice into a frozen glass.
    &[(GLASS, 4, 0.5), (POUR, 0, 1.0), (POUR, 7, 1.0), (ICE, 0, 0.7), (SHAKE, 0, 2.2), (STRAIN, 0, 1.0), (TOUCH, 0, 0.8)],
    // Жар-птица: gold, then red that sinks through it, a sparkler.
    &[(GLASS, 5, 0.5), (ICE, 0, 0.7), (POUR, 8, 1.2), (POUR, 9, 1.0), (GARNISH, 3, 0.8), (TOUCH, 3, 0.8)],
    // Туман над прудом: green as a pond, a lily, dry ice.
    &[(GLASS, 6, 0.5), (POUR, 3, 1.2), (POUR, 4, 0.8), (STIR, 0, 1.4), (GARNISH, 4, 0.8), (TOUCH, 4, 0.8)],
    // Мандариновый джаз: crushed ice, mandarin, a twist of peel.
    &[(GLASS, 7, 0.5), (ICE, 1, 0.9), (POUR, 10, 1.2), (POUR, 5, 1.0), (GARNISH, 5, 0.9)],
    // Лунное молоко: shaken white, a picture into the foam.
    &[(GLASS, 8, 0.5), (POUR, 11, 1.2), (POUR, 7, 0.8), (SHAKE, 0, 2.0), (STRAIN, 0, 1.0), (TOUCH, 5, 1.0)],
    // Сюрприз бармена: whatever stands nearest.
    &[(GLASS, 9, 0.5), (POUR, 12, 1.0), (POUR, 13, 1.0), (SHAKE, 0, 2.0), (STRAIN, 0, 1.0), (GARNISH, 6, 0.8)],
    // 5 минуточек: honey, warm lavender milk stirred to a foam, a marshmallow for a pillow, an alarm clock that is stopped with a tap.
    &[(GLASS, 10, 0.5), (POUR, 14, 1.0), (POUR, 15, 1.4), (STIR, 0, 1.4), (GARNISH, 7, 0.8), (TOUCH, 6, 0.9)],
    // Приятная эротика: cherry, raspberry on top of it, a rose petal, a rim of pink neon.
    &[(GLASS, 11, 0.5), (POUR, 16, 1.3), (POUR, 12, 1.3), (GARNISH, 8, 0.8), (TOUCH, 7, 0.9)],
];
/// A step told a little early (the wire is not even) still counts.
const STEP_EARLY: f32 = 0.85;
/// Hands that have rested so long over a drink have left it.
const MIX_IDLE: f64 = 120.;

/// Two at the most wear the waistcoat; four may stand at the tools at once.
const BARTENDERS: usize = 2;
const MIXERS: usize = 4;
/// Places on the counter; how long one is kept for whom it was made, and how long one stands there at all.
const COUNTER: usize = 24;
const KEPT_FOR: f64 = 60.;
const STANDS_FOR: f64 = 300.;
const BAR_REACH: f32 = 2.6;
const JAR_MOST: u32 = 999;
/// The tower: a glass for each of so many guests, full so long after it was begun, there for so long.
const TOWER_GLASSES: u8 = 30;
const TOWER_FILLS: f64 = 14.;
const TOWER_STANDS: f64 = 300.;
/// How long a drink shows on whoever drank of it.
const GLOW_SECONDS: f64 = 20.;
const MOON_SECONDS: f64 = 10.;

/// Where things are, in the map's own measure: the room's own file (Authoring/Bar/plan.py writes it, the mod reads the same one).
#[derive(Deserialize)]
struct BarSpots { counter: PlanCounter, tables: Vec<PlanTable> }
#[derive(Deserialize)]
struct PlanCounter { /// x, height, z, and which way a glass there looks.
    places: Vec<[f32; 4]>, behind: PlanArea }
#[derive(Deserialize)]
struct PlanArea { x: [f32; 2], z: [f32; 2] }
#[derive(Deserialize)]
struct PlanTable { x: f32, z: f32 }
static BAR_SPOTS: std::sync::LazyLock<BarSpots> = std::sync::LazyLock::new(|| serde_json::from_slice(include_bytes!("../data/bar.json")).expect("data/bar.json"));
/// The tower stands on the round table in the middle.
fn tower_at() -> [f32; 3] { let t = &BAR_SPOTS.tables[1]; [t.x, 0.80, t.z] }

#[derive(Clone, Debug, Deserialize, PartialEq)]
#[serde(tag = "op", rename_all = "snake_case", deny_unknown_fields)]
pub enum BarAct {
    /// Begin one. What was begun before it is poured away.
    Mix { kind: u8 },
    /// Step `n` is done, `q` (0 to 100) how well.
    Step { n: u8, q: u8 },
    Drop,
    /// What is in the hand onto the counter; `slide`: from the near end along it.
    Serve { place: u8, #[serde(default)] slide: bool },
    Take { place: u8 },
    /// A gulp of the glass one holds with the grabber (bar_glasses.rs).
    Sip,
    /// A guest's slip on the rail: a new one takes the place of his old one.
    Order { kind: u8 },
    Unorder,
    Tip,
    /// The show piece, and a glass of it.
    Tower,
    TowerTake,
    /// The host: anybody may mix.
    Open { on: bool },
}

/// As it was poured: all of it, and nothing else in it.
fn bar_whole(ware: &Ware) -> bool { ware.uses == COCKTAIL_GULPS && ware.glass.as_ref().is_none_or(|k| k.mix.is_empty() && k.amount > 0.9) }
struct Mixing { kind: u8, step: u8, since: u64, marks: u32 }
struct Order { id: u32, actor: i32, kind: u8, since: u64 }
struct Served {
    ware: Ware,
    born: u64,
    id: u64,
    since: u64,
    /// For whom it was made (0: for anybody), and whose it is if the evening ends before it is drunk.
    whom: i32,
    name: String,
    slid: bool,
    /// Its body in the world (bar_glasses.rs), which then says what is in it. None: they were all out, and it is only drawn, as until 2.37.
    glass: Option<usize>,
}
struct Glow { kind: u8, since: u64, until: u64 }
struct Tower { since: u64, left: u8, had: std::collections::BTreeSet<i32> }
#[derive(Default)]
struct Bar {
    self_service: bool,
    mixing: BTreeMap<i32, Mixing>,
    orders: Vec<Order>,
    serial: u32,
    top: [Option<Served>; COUNTER],
    glows: BTreeMap<i32, Glow>,
    /// Who has hopped once: their row goes on saying `passive` (a patch never takes a key away).
    hopped: std::collections::BTreeSet<i32>,
    jar: u32,
    /// The last coin into the jar: a number of its own, and whose.
    rang: (u32, i32),
    tower: Option<Tower>,
    tower_done: bool,
}
/// The side file's part (engine.rs, EstateFile). An older world passes over it.
#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct SavedBar {
    #[serde(default, skip_serializing_if = "is_false")] self_service: bool,
    #[serde(default, skip_serializing_if = "is_zero_u32")] jar: u32,
    #[serde(default, skip_serializing_if = "is_false")] tower_done: bool,
}
impl SavedBar { pub(crate) fn is_empty(&self) -> bool { *self == SavedBar::default() } }

/// How a glass turned out, all in the one number a ware has: bits 0 to 7 its own look (a surprise's colour, the picture in the foam), 8 and 9 the
/// stars, 10 to 13 which of the others a surprise does (counted from the first; its own number is passed over).
fn cocktail_made(mix: u64, stars: u32) -> u32 {
    let does = ((mix >> 8) % u64::from(LAST_COCKTAIL - COCKTAIL)) as u32;
    (mix & 0xff) as u32 | stars.min(3) << 8 | (does + u32::from(does >= u32::from(SURPRISE - COCKTAIL))) << 10
}
/// Which cocktail's effect it has.
fn cocktail_does(kind: u8, v: u32) -> u8 {
    if kind != SURPRISE { return kind; }
    let does = COCKTAIL + (v >> 10 & 15) as u8;
    if cocktail(does) && does != SURPRISE { does } else { COCKTAIL }
}

impl Room {
    fn bartender(&self, actor: i32) -> bool { self.players.get(&actor).is_some_and(|p| !p.removed && p.role.kind == StageRole::Bartender) }
    fn bartenders(&self) -> usize { self.players.values().filter(|p| !p.removed && p.role.kind == StageRole::Bartender).count() }
    fn may_mix(&self, actor: i32) -> bool { bar_on() && (self.bar.self_service || self.bartender(actor)) }
    fn bar_free(&self, actor: i32) -> bool {
        self.players.get(&actor).is_some_and(|p| !p.removed && !p.role.flying && p.role.visit.is_none() && p.tumble.is_none() && p.wing.is_none() && !p.in_doorway()) && !self.is_jailed(actor)
    }
    /// Behind the counter, on its floor.
    fn behind_bar(&self, actor: i32) -> bool {
        let Some(p) = self.players.get(&actor) else { return false };
        let at = self.physics.bodies[p.body].translation() - Vector::from_array(self.map.origin);
        let b = &BAR_SPOTS.counter.behind;
        (b.x[0]..=b.x[1]).contains(&at.x) && (b.z[0]..=b.z[1]).contains(&at.z) && (0.2..2.2).contains(&at.y)
    }
    fn counter_place(&self, place: usize) -> Vector { let p = BAR_SPOTS.counter.places[place]; self.map.point([p[0], p[1], p[2]]) }
    fn bar_near(&self, actor: i32, at: Vector, reach: f32) -> bool {
        self.players.get(&actor).is_some_and(|p| { let d = self.physics.bodies[p.body].translation() - at; d.x * d.x + d.z * d.z < reach * reach && d.y.abs() < 2. })
    }
    /// Anywhere at the counter: before it or behind it.
    fn at_bar(&self, actor: i32) -> bool { (0..COUNTER).any(|k| self.bar_near(actor, self.counter_place(k), BAR_REACH)) }

    fn bar_command(&mut self, actor: i32, k: BarAct) -> Result<()> {
        if !bar_on() { return Err("bar_closed".into()); }
        if !self.players.contains_key(&actor) { return Err("not_joined".into()); }
        if let BarAct::Open { on } = k {
            if self.players[&actor].role.kind != StageRole::Host { return Err("host_required".into()); }
            if self.bar.self_service != on { self.bar.self_service = on; self.revision += 1; }
            return Ok(());
        }
        // (Wherever one has carried it, one drinks from it, like from a cup.)
        if k == BarAct::Sip { self.bar_glass_sip(actor)?; self.revision += 1; return Ok(()); }
        if !self.bar_free(actor) { return Err("cannot_use".into()); }
        let tick = self.tick;
        match k {
            BarAct::Mix { kind } => {
                if !cocktail(kind) { return Err("invalid_cocktail".into()); }
                self.bar_hands(actor)?;
                if !p_hand_free(&self.players[&actor]) { return Err("already_holding".into()); }
                if !self.bar.mixing.contains_key(&actor) && self.bar.mixing.len() >= MIXERS { return Err("bar_crowded".into()); }
                self.goods_stow(actor);
                self.bar.mixing.insert(actor, Mixing { kind, step: 0, since: tick, marks: 0 });
            }
            BarAct::Step { n, q } => {
                self.bar_hands(actor)?;
                let m = self.bar.mixing.get_mut(&actor).ok_or("not_mixing")?;
                let steps = RECIPES[usize::from(m.kind - COCKTAIL)];
                // (The transport may repeat a command: a step that is done already is no mistake.)
                if n < m.step { return Ok(()); }
                if n > m.step { return Err("wrong_step".into()); }
                if tick < m.since + crate::ticks(f64::from(steps[usize::from(n)].2 * STEP_EARLY)) { return Err("too_soon".into()); }
                m.marks += u32::from(q.min(100));
                m.step += 1;
                m.since = tick;
                if usize::from(m.step) == steps.len() {
                    let (kind, mean) = (m.kind, m.marks / steps.len() as u32);
                    self.bar.mixing.remove(&actor);
                    let v = cocktail_made(goods_mix(self.goods.next(), tick), match mean { 90.. => 3, 70.. => 2, 40.. => 1, _ => 0 });
                    self.goods_to_hand(actor, Ware { v, ..Ware::new(good(kind.into()).ok_or("invalid_cocktail")?) }, tick, 0);
                }
            }
            BarAct::Drop => if self.bar.mixing.remove(&actor).is_none() { return Err("not_mixing".into()); },
            BarAct::Serve { place, slide } => self.bar_serve(actor, place.into(), slide)?,
            BarAct::Take { place } => self.bar_take(actor, place.into())?,
            BarAct::Order { kind } => {
                if !cocktail(kind) { return Err("invalid_cocktail".into()); }
                if !self.at_bar(actor) { return Err("out_of_reach".into()); }
                // (With nobody to read it a slip helps nobody.)
                if self.bartenders() == 0 { return Err("no_bartender".into()); }
                if let Some(o) = self.bar.orders.iter_mut().find(|o| o.actor == actor) {
                    if o.kind == kind { return Ok(()); }
                    o.kind = kind;
                } else {
                    self.bar.serial += 1;
                    self.bar.orders.push(Order { id: self.bar.serial, actor, kind, since: tick });
                }
            }
            BarAct::Unorder => { let before = self.bar.orders.len(); self.bar.orders.retain(|o| o.actor != actor); if before == self.bar.orders.len() { return Ok(()); } }
            BarAct::Tip => {
                if !self.at_bar(actor) { return Err("out_of_reach".into()); }
                if self.bartender(actor) { return Err("own_jar".into()); }
                if self.bar.jar >= JAR_MOST { return Err("jar_full".into()); }
                self.token_spend(actor)?;
                self.bar.jar += 1;
                self.bar.rang = (self.bar.rang.0.wrapping_add(1), actor);
                self.jar_out();
            }
            BarAct::Tower => {
                let host = self.players[&actor].role.kind == StageRole::Host;
                if !host && !self.bartender(actor) { return Err("bartender_required".into()); }
                if self.bar.tower.is_some() { return Err("tower_stands".into()); }
                if !host && self.bar.tower_done { return Err("tower_once".into()); }
                if !self.bar_near(actor, self.map.point(tower_at()), 4.) && !self.at_bar(actor) { return Err("out_of_reach".into()); }
                self.bar.tower = Some(Tower { since: tick, left: TOWER_GLASSES, had: Default::default() });
                self.bar.tower_done = true;
            }
            BarAct::TowerTake => {
                if !self.bar_near(actor, self.map.point(tower_at()), BAR_REACH) { return Err("out_of_reach".into()); }
                if !p_hand_free(&self.players[&actor]) { return Err("already_holding".into()); }
                let t = self.bar.tower.as_mut().ok_or("no_tower")?;
                if tick < t.since + crate::ticks(TOWER_FILLS) { return Err("tower_fills".into()); }
                if t.had.contains(&actor) { return Err("tower_had".into()); }
                t.had.insert(actor);
                t.left -= 1;
                if t.left == 0 { self.bar.tower = None; }
                self.goods_stow(actor);
                let v = cocktail_made(goods_mix(self.goods.next(), tick), 2);
                self.goods_to_hand(actor, Ware { v, ..Ware::new(good(COCKTAIL.into()).ok_or("invalid_cocktail")?) }, tick, -1);
            }
            BarAct::Open { .. } | BarAct::Sip => unreachable!("handled above"),
        }
        self.revision += 1;
        Ok(())
    }
    /// Whether these hands may touch the tools here and now.
    fn bar_hands(&self, actor: i32) -> Result<()> {
        if !self.may_mix(actor) { return Err("bartender_required".into()); }
        if !self.behind_bar(actor) { return Err("behind_the_bar".into()); }
        Ok(())
    }
    fn bar_serve(&mut self, actor: i32, place: usize, slid: bool) -> Result<()> {
        if place >= COUNTER { return Err("invalid_place".into()); }
        // (As a glass of the world, or as a good in the hand.)
        let held = self.bar_glass_held(actor);
        if held.is_none() {
            let kind = self.goods.hand(actor).filter(|h| cocktail(h.ware.kind)).ok_or("not_holding_item")?.ware.kind;
            self.goods_idle(actor, kind)?;
        }
        // (Sliding, it goes along the counter: one must stand at it, not at its end.)
        if !self.bar_near(actor, self.counter_place(place), BAR_REACH) && !(slid && self.at_bar(actor)) { return Err("out_of_reach".into()); }
        if self.bar.top[place].is_some() || self.bar_place_blocked(place) { return Err("place_taken".into()); }
        let (ware, born, id, glass) = match held {
            Some(i) => {
                if self.prop_holders(self.glasses[i].prop).any(|other| other != actor) { return Err("shared_item".into()); }
                let o = self.glasses[i].out.as_ref().ok_or("not_holding_item")?;
                (o.pack().ok_or("drink_empty")?, o.born, o.id, Some(i))
            }
            None => {
                let h = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?;
                let pose = self.bar_glass_stands(usize::from(h.ware.kind - COCKTAIL), place, 1.);
                let glass = self.bar_glass_out(&h.ware, h.born, pose, actor);
                (h.ware, h.born, h.id, glass)
            }
        };
        let whom = self.bar_made_for(&ware, actor);
        let name = self.players[if whom == 0 { &actor } else { &whom }].name.clone();
        if let Some(i) = glass {
            self.bar_glass_set(i, place, slid);
            self.bar_glass_placed(i, place, whom, slid);
        }
        self.bar.top[place] = Some(Served { ware, born, id, since: self.tick, whom, name, slid, glass });
        Ok(())
    }
    /// Whose slip comes off the rail with this glass, set down by `by` (0: nobody's): full and unmixed, out of the hands of whoever mixes.
    fn bar_made_for(&mut self, ware: &Ware, by: i32) -> i32 {
        if bar_whole(ware) && self.may_mix(by) { self.order_done(ware.kind, None, by) } else { 0 }
    }
    /// Made for somebody else who is here, not long ago: it waits for him, and only a bartender may move it.
    fn bar_kept(&self, actor: i32, whom: i32, since: u64) -> bool {
        whom != 0 && whom != actor && self.players.contains_key(&whom) && self.tick < since + crate::ticks(KEPT_FOR) && !self.bartender(actor)
    }
    fn bar_take(&mut self, actor: i32, place: usize) -> Result<()> {
        if place >= COUNTER { return Err("invalid_place".into()); }
        if !self.bar_near(actor, self.counter_place(place), BAR_REACH) { return Err("out_of_reach".into()); }
        if !p_hand_free(&self.players[&actor]) { return Err("already_holding".into()); }
        let s = self.bar.top[place].as_ref().ok_or("no_item")?;
        if self.bar_kept(actor, s.whom, s.since) { return Err("kept_for_guest".into()); }
        let s = self.bar.top[place].take().unwrap();
        // (By the key it comes to the hand as it always did; with the grabber one takes the glass itself.)
        let ware = match s.glass { Some(i) => self.bar_glass_stock(i).and_then(|o| o.pack()), None => Some(s.ware) };
        self.goods_stow(actor);
        self.goods_to_hand(actor, ware.ok_or("no_item")?, s.born, -1);
        Ok(())
    }
    /// The oldest slip for this cocktail (or the one of `of`) comes off the rail. Whose it was; 0: there was none.
    fn order_done(&mut self, kind: u8, of: Option<i32>, by: i32) -> i32 {
        let at = self.bar.orders.iter().position(|o| o.kind == kind && o.actor != by && of.is_none_or(|a| a == o.actor));
        at.map_or(0, |k| self.bar.orders.remove(k).actor)
    }
    /// What is in the jar goes to whoever is at work: behind the counter first, else to a bartender in the hall.
    fn jar_out(&mut self) {
        if self.bar.jar == 0 { return; }
        let all: Vec<i32> = self.players.keys().copied().filter(|a| self.bartender(*a)).collect();
        let Some(&who) = all.iter().find(|a| self.behind_bar(**a)).or(all.first()) else { return };
        let name = self.players[&who].name.clone();
        self.quest.scores.entry(who).or_insert(Score { name, ..Default::default() }).coins += std::mem::take(&mut self.bar.jar);
        self.revision += 1;
    }

    /// The keys with a cocktail in the hand: a gulp, gulp after gulp, the glass to a friend.
    fn cocktail_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let kind = self.goods.hand(actor).filter(|h| cocktail(h.ware.kind)).ok_or("cannot_use")?.ware.kind;
        match k {
            GoodsAct::Use => { self.goods_idle(actor, kind)?; self.gulp(actor, kind); }
            GoodsAct::Hold { on } => { let tick = self.tick; self.goods.hand_mut(actor).ok_or("no_item")?.hold = if *on { tick.max(1) } else { 0 }; }
            GoodsAct::Give { to } => { self.goods_idle(actor, kind)?; self.goods_pass(actor, *to)?; self.order_done(kind, Some(*to), actor); }
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    fn gulp(&mut self, actor: i32, kind: u8) {
        let Some(does) = self.goods.hand(actor).map(|h| h.ware.glass_does()) else { return };
        self.goods_bite(actor, actor, kind, GULP_SECONDS);
        if let Some(does) = does { self.cocktail_glow(actor, does); }
    }
    /// A gulp of a cocktail that does this has gone down.
    fn cocktail_glow(&mut self, actor: i32, does: u8) {
        // (A second gulp of the same does not begin it anew.)
        if self.bar.glows.get(&actor).is_some_and(|g| g.kind == does && g.until > self.tick) { return; }
        let since = self.tick + crate::ticks(0.6);
        self.bar.glows.insert(actor, Glow { kind: does, since, until: since + crate::ticks(if does == MOON_MILK { MOON_SECONDS } else { GLOW_SECONDS }) });
    }
    fn cocktail_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(kind) = self.goods.hand(actor).filter(|h| cocktail(h.ware.kind) && h.hold > 0 && tick >= h.busy).map(|h| h.ware.kind) else { return };
        self.gulp(actor, kind);
        self.revision += 1;
    }
    /// Light on the feet by the milk of the moon: the gentle jump that the motor has for one of the fineries, without its glow. Only for a
    /// guest without a finery of his own at work.
    fn moon_hops(&self, actor: i32, p: &Player) -> bool {
        p.finery_on == 0 && self.bar.glows.get(&actor).is_some_and(|g| g.kind == MOON_MILK && (g.since..g.until).contains(&self.tick))
            && p.wing.is_none() && !p.role.flying && !p.removed && !self.quest.party.active(actor) && !self.quest_playing(actor) && !self.robed(actor) && !self.karaoke_on_stage(actor)
    }

    fn bar_step(&mut self) {
        let tick = self.tick;
        let mut changed = false;
        let gone: Vec<i32> = self.bar.mixing.iter().filter(|(a, m)| tick > m.since + crate::ticks(MIX_IDLE) || !self.bar_free(**a) || self.bar_hands(**a).is_err() || !p_hand_free(&self.players[*a])).map(|(a, _)| *a).collect();
        for a in gone { self.bar.mixing.remove(&a); changed = true; }
        for place in 0..COUNTER {
            if self.bar.top[place].as_ref().is_none_or(|s| tick <= s.since + crate::ticks(STANDS_FOR)) { continue; }
            let Some(s) = self.bar.top[place].take() else { continue };
            let ware = match s.glass { Some(i) => self.bar_glass_stock(i).and_then(|o| o.pack()), None => Some(s.ware) };
            // Back to whose it is, if he is here and has room for it; else it is cleared away. (Which cells are free only his game knows: room is what the presents call room.)
            let whose = self.players.iter().find(|(_, p)| p.name == s.name).map(|(a, _)| *a);
            if let (Some(ware), Some(a)) = (ware, whose) {
                let bag = self.goods.bags.entry(a).or_default();
                if bag.open.len() < PRESENT_BAG { bag.put(ware, s.born); }
            }
            changed = true;
        }
        let before = self.bar.glows.len();
        self.bar.glows.retain(|_, g| g.until > tick);
        changed |= before != self.bar.glows.len();
        if self.bar.tower.as_ref().is_some_and(|t| tick > t.since + crate::ticks(TOWER_FILLS + TOWER_STANDS)) { self.bar.tower = None; changed = true; }
        if changed { self.revision += 1; }
        if self.bar.jar > 0 && tick % crate::ticks(1.) == 0 { self.jar_out(); }
    }
    fn bar_leave(&mut self, actor: i32) {
        self.bar.mixing.remove(&actor);
        self.bar.orders.retain(|o| o.actor != actor);
        self.bar.glows.remove(&actor);
        self.bar.hopped.remove(&actor);
    }
    /// What stands on the counter when the evening is saved belongs to whom it was made for.
    /// (What stands or lies about elsewhere, to whoever had it last.)
    fn bar_wares(&self) -> Vec<(String, Ware, u64)> {
        let there = |s: &Served| match s.glass.and_then(|i| self.glasses[i].out.as_ref()) { Some(o) => o.pack(), None => Some(s.ware.clone()) };
        self.bar.top.iter().flatten().filter_map(|s| Some((s.name.clone(), there(s)?, s.born))).chain(self.bar_glasses_saved()).collect()
    }
    pub(crate) fn bar_saved(&self) -> SavedBar { SavedBar { self_service: self.bar.self_service, jar: self.bar.jar, tower_done: self.bar.tower_done } }
    pub(crate) fn bar_load(&mut self, saved: SavedBar) {
        self.bar.self_service = saved.self_service;
        self.bar.jar = saved.jar.min(JAR_MOST);
        self.bar.tower_done = saved.tower_done;
    }

    /// `glow` on every row (a patch never takes a key away): 0, or [whose effect, from, to].
    fn bar_row(&self, actor: i32, p: &Player, row: &mut Value) {
        row["glow"] = self.bar.glows.get(&actor).filter(|_| !self.quest.party.hiding()).map_or(json!(0), |g| json!([g.kind, g.since, g.until]));
        if p.finery_told == 0 && self.bar.hopped.contains(&actor) { row["passive"] = json!(p.passive); }
    }
    /// Two keys of their own, small: the adapter sends a changed one whole. (A glass on the counter that is a thing of the world is told with those: `glasses`.)
    fn bar_put(&self, state: &mut Value) {
        if !bar_on() { return; }
        let top: Vec<Value> = self.bar.top.iter().enumerate().filter_map(|(k, s)| s.as_ref().filter(|s| s.glass.is_none()).map(|s| json!([k, s.ware.kind, s.ware.v, s.ware.uses, s.id, s.whom, s.since, u8::from(s.slid)]))).collect();
        let mix: Vec<Value> = self.bar.mixing.iter().map(|(a, m)| json!([a, m.kind, m.step, m.since])).collect();
        state["bar"] = json!({"self": self.bar.self_service, "top": top, "mix": mix, "jar": self.bar.jar, "rang": [self.bar.rang.0, self.bar.rang.1],
            "tower": self.bar.tower.as_ref().map_or(json!(0), |t| json!([t.since, t.left]))});
        state["bar_orders"] = self.bar.orders.iter().map(|o| json!([o.id, o.actor, o.kind, o.since])).collect();
    }
}
#[cfg(test)]
#[path = "bar_tests.rs"]
mod bar_tests;
