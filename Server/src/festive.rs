// Coin purchases and their hand state live with the authoritative room. Counts include
// the selected unit: putting it away cannot add a second copy or evade the six-item cap.
// The fifth, firecrackers (petards.rs), are sold as a packet of three, at a sparkler's price. Physical only.
include!("bonfire.rs");
const FESTIVE_PRICES: [u32; 5] = [1, 2, 1, 1, 2];
const CAT_TREAT: usize = 7;
const CAT_TREAT_PRICE: u32 = 1;
const SPARKLER: usize = 1;
const CONFETTI: usize = 2;
const MARSHMALLOW: usize = 3;
const FIRE_REACH: f32 = 2.22;
const ROAST_SECONDS: f64 = 3.0;
/// How many poppers / confetti bursts may play in the room at once.
const FESTIVE_SHORT_CAP: usize = 24;
/// A hand sparkler (one without a prop) lights when the server's guess of its tip is this much beyond a flame's reach.
const HAND_LIGHT_MARGIN: f32 = 0.45;

#[derive(Clone, Copy, Debug, Deserialize)]
#[serde(rename_all = "snake_case")]
// Enable/Disable (kind 4): the host's switch for firecrackers (petards.rs). It rides festive_use because the transport
// forwards only known action names (a new action would need a new adapter).
pub enum FestiveMode { Equip, EquipCooked, Stow, Use, Store, Take, Activate, Enable, Disable, Pet, CatPlay }

#[derive(Default)]
struct FestiveBag {
    kits: u8,
    treats: u8,
    counts: [u8; FESTIVE_PRICES.len()],
    held: Option<usize>,
    // Cooked units are included in counts[MARSHMALLOW]; toasted describes only the one in hand.
    cooked: u8,
    toasted: bool,
    roast_start: Option<u64>,
    // Units of counts that the host gave (festive_gifts.rs): never refunded as coins, kept by name.
    gifted: [u8; FESTIVE_PRICES.len()],
}
impl FestiveBag {
    fn units(&self) -> u8 {
        self.kits + self.treats + self.counts.iter().sum::<u8>()
    }
    fn select(&mut self, kind: Option<usize>, toasted: bool) {
        self.held = kind;
        self.toasted = toasted;
        self.roast_start = None;
    }
}

#[derive(Default)]
struct FestiveShop {
    bonfires: Vec<Bonfire>,
    bags: BTreeMap<i32, FestiveBag>,
    cooldown: BTreeMap<i32, u64>,
    events: Vec<FestiveEvent>,
    serial: u64,
    ticket_at: i32, // Last accepted booking in room milliseconds, independent of the Winterglass puzzle.
    items: BTreeMap<usize, FestiveItem>,
    gift: GiftDesk,
    petards: Petards,
    cat: StallCat,
}
impl FestiveShop {
    /// One sparkler burning per guest (2.34.28, RED): whichever kind, a hand one or a physical one they lit. The next
    /// lights once theirs burns down or is put out; nothing else (poppers, confetti) waits for it.
    fn sparkler_burning(&self, actor: i32, tick: u64) -> bool {
        actor != 0 && self.events.iter().any(|e| e.actor == actor && e.kind == SPARKLER && e.until > tick)
    }
    fn hand_sparkler(&self, actor: i32, tick: u64) -> Option<usize> {
        self.events.iter().position(|e| e.actor == actor && e.kind == SPARKLER && e.prop.is_none() && e.until > tick)
    }
    // A lit hand sparkler is carried in the other hand (2.34.28): it no longer keeps the hand from a prop or a popper.
    fn hand_busy(&self, actor: i32, _tick: u64) -> bool {
        self.bags.get(&actor).is_some_and(|b| b.held.is_some())
    }
    /// The room-wide cap (FESTIVE_SHORT_CAP) counts the short paper bursts only. Sparklers have none (2.34.28, RED):
    /// at most one burns per guest.
    fn short_events(&self) -> usize {
        self.events.iter().filter(|e| e.kind != SPARKLER).count()
    }
}
#[derive(serde::Serialize)]
struct FestiveEvent { id: u64, actor: i32, kind: usize, at: [f32; 3],
    #[serde(skip_serializing_if = "Option::is_none")] prop: Option<usize>,
    #[serde(skip_serializing_if = "Option::is_none")] up: Option<[f32; 3]>,
    start: u64, until: u64 }

impl Map {
    fn near_fire(&self, at: Vector) -> bool {
        self.fires.iter().any(|f| at.distance(self.point(*f)) <= FIRE_REACH)
    }
}

impl Room {
    /// Where the server takes a hand sparkler's tip to be: half a metre out along the guest's aim from the eye, a little
    /// low, as the client draws it held out in front.
    fn hand_sparkler_tip(&self, actor: i32) -> Option<Vector> {
        let p = self.players.get(&actor)?;
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        Some(self.eye(p) + aim(yaw, pitch.clamp(-70., 70.)) * 0.5 - Vector::Y * 0.05)
    }
    fn festive_buy(&mut self, actor: i32, kind: usize) -> Result<()> {
        let price = match kind {
            BONFIRE => BONFIRE_PRICE,
            CAT_TREAT => CAT_TREAT_PRICE,
            _ => *FESTIVE_PRICES.get(kind).filter(|_| kind != PETARD).ok_or("invalid_festive")?,
        };
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let stall = self.map.stall.as_ref().ok_or("no_stall")?;
        if p.seat.is_some() || p.tumble.is_some() || self.physics.bodies[p.body].translation().distance(self.map.point(stall.counter)) > STALL_REACH { return Err("out_of_reach".into()); }
        if self.festive.bags.get(&actor).is_some_and(|b| b.units() >= 6) { return Err("bag_full".into()); }
        if self.tokens(actor) < price { return Err("no_tokens".into()); }
        for _ in 0..price { self.token_spend(actor)?; }
        let bag = self.festive.bags.entry(actor).or_default();
        match kind {
            BONFIRE => bag.kits += 1,
            CAT_TREAT => bag.treats += 1,
            _ => bag.counts[kind] += 1,
        }
        self.revision += 1;
        Ok(())
    }

    fn festive_action(&mut self, actor: i32, kind: usize, mode: Option<FestiveMode>) -> Result<()> {
        if kind == BONFIRE && matches!(mode, Some(FestiveMode::Use)) { return self.place_bonfire(actor); }
        if kind >= FESTIVE_PRICES.len() || kind == PETARD { return Err("invalid_festive".into()); }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let short = self.festive.short_events();
        let b = self.festive.bags.get_mut(&actor).ok_or("no_item")?;
        if !matches!(mode, Some(FestiveMode::Stow)) {
            if b.counts[kind] == 0 { return Err("no_item".into()); }
            if p.tumble.is_some() || p.role.flying || p.grab.is_some() { return Err("cannot_use".into()); }
        }
        match mode {
            Some(FestiveMode::Store | FestiveMode::Take | FestiveMode::Activate | FestiveMode::Enable | FestiveMode::Disable | FestiveMode::Pet | FestiveMode::CatPlay) => return Err("invalid_festive".into()),
            Some(FestiveMode::Stow) if kind == SPARKLER && b.held != Some(kind) => {
                // 2.34.28: the stow key puts out the hand sparkler burning (what is left of it is gone, as with a real one).
                let k = self.festive.hand_sparkler(actor, self.tick).ok_or("not_holding_item")?;
                let tip = self.hand_sparkler_tip(actor).unwrap_or(Vector::from_array(self.festive.events[k].at));
                self.festive.events.remove(k);
                self.fire_event("fizzle", tip, 0.1, None);
            }
            Some(FestiveMode::Stow) => {
                if b.held != Some(kind) { return Err("not_holding_item".into()); }
                b.select(None, false);
            }
            Some(FestiveMode::Equip | FestiveMode::EquipCooked) => {
                if kind == CONFETTI { return Err("invalid_festive".into()); }
                let want_cooked = matches!(mode, Some(FestiveMode::EquipCooked));
                if want_cooked && (kind != MARSHMALLOW || b.cooked == 0) { return Err("no_item".into()); }
                let toasted = kind == MARSHMALLOW && (want_cooked || b.cooked == b.counts[kind]);
                if b.held == Some(kind) && b.toasted == toasted { return Ok(()); }
                b.select(Some(kind), toasted);
            }
            Some(FestiveMode::Use) | None => {
                // 2.20 sends popper/sparkler use directly from the bag. An empty hand can still
                // honour that shortcut. Updated clients send mode=use for the selected unit.
                let shortcut = kind != MARSHMALLOW && b.held.is_none() && (kind == CONFETTI || mode.is_none());
                if b.held != Some(kind) && !shortcut { return Err("not_holding_item".into()); }
                let at = self.physics.bodies[p.body].translation();
                if kind == MARSHMALLOW && b.toasted {
                    b.cooked -= 1;
                    b.counts[kind] -= 1;
                    b.spend_gift(kind);
                    b.select(None, false);
                } else if kind == MARSHMALLOW {
                    if !self.map.near_fire(at) && !FestiveShop::near_bonfire(&self.festive.bonfires, at, self.tick) { return Err("out_of_reach".into()); }
                    if b.roast_start.is_some() { return Ok(()); }
                    b.roast_start = Some(self.tick);
                } else {
                    if kind == SPARKLER {
                        // 2.34.28: one burning per guest, lit at a flame (a fire, a candle, another sparkler's tip) like a
                        // physical one; it neither waits for nor starts the paper goods' cooldown.
                        if self.festive.sparkler_burning(actor, self.tick) { return Err("sparkler_lit".into()); }
                        let tip = self.hand_sparkler_tip(actor).ok_or("not_joined")?;
                        if self.fire_flame_at(tip, HAND_LIGHT_MARGIN, None).is_none() { return Err("needs_flame".into()); }
                    } else {
                        if self.festive.cooldown.get(&actor).is_some_and(|until| *until > self.tick) { return Err("festive_cooldown".into()); }
                        if short >= FESTIVE_SHORT_CAP { return Err("festive_busy".into()); }
                    }
                    let b = self.festive.bags.get_mut(&actor).unwrap();
                    b.counts[kind] -= 1;
                    b.spend_gift(kind);
                    b.select(None, false);
                    self.festive.serial += 1;
                    let until = self.tick + crate::ticks(if kind == SPARKLER { SPARKLER_SECONDS as f64 } else { 2.5 });
                    self.festive.events.push(FestiveEvent {
                        id: self.festive.serial, actor, kind, prop: None, up: None, at: (at + Vector::Y * 0.7).to_array(), start: self.tick, until,
                    });
                    if kind == SPARKLER { let tip = self.hand_sparkler_tip(actor).unwrap_or(at); self.fire_event("light", tip, 0.1, None); }
                    else { self.festive.cooldown.insert(actor, until); }
                }
            }
        }
        self.revision += 1;
        Ok(())
    }

    fn festive_step(&mut self) {
        let count = self.festive.bonfires.len();
        self.festive.bonfires.retain(|f| self.tick < f.until);
        if self.festive.bonfires.len() != count { self.revision += 1; }
        self.festive_props_step();
        self.petard_step();
        self.festive.events.retain(|e| e.until > self.tick);
        for (actor, bag) in &mut self.festive.bags {
            let Some(start) = bag.roast_start else { continue };
            let near = self.players.get(actor).is_some_and(|p| {
                let at = self.physics.bodies[p.body].translation();
                !p.role.flying && p.tumble.is_none() && p.grab.is_none() &&
                    (self.map.near_fire(at) || FestiveShop::near_bonfire(&self.festive.bonfires, at, self.tick))
            });
            if !near {
                bag.roast_start = None;
            } else if self.tick.saturating_sub(start) >= crate::ticks(ROAST_SECONDS) {
                bag.cooked += 1;
                bag.toasted = true;
                bag.roast_start = None;
            } else { continue; }
            self.revision += 1;
        }
    }

    fn festive_leave(&mut self, actor: i32) {
        if let Some(bag) = self.festive.bags.remove(&actor) {
            // The old purse refunds unused goods. Toasted food has already been used. Gifts were never paid for:
            // they wait under the guest's name instead (festive_gifts.rs).
            let refund = bag.refund();
            self.festive_gifts_keep(actor, &bag);
            if let Some(score) = self.quest.scores.get_mut(&actor) { score.spent = score.spent.saturating_sub(refund); }
        }
        self.gift_slots_keep(actor);
        self.festive_drop_slots(actor);
        self.festive.cooldown.remove(&actor);
        self.festive.events.retain(|e| e.actor != actor || e.prop.is_some());
    }
    fn festive_snapshot(&self) -> Value {
        let bags: Vec<_> = self.festive.bags.iter().map(|(a,b)| json!({
            "actor":a, "kits":b.kits, "treats":b.treats, "counts":b.counts, "held":b.held.map_or(-1,|k| k as i32),
            "roast_start":b.roast_start, "toasted":b.toasted, "cooked":b.cooked
        })).collect();
        let fires: Vec<_> = self.map.fires.iter().map(|f| self.map.point(*f).to_array()).collect();
        json!({"cat_treat_price":CAT_TREAT_PRICE,"bonfire_price":BONFIRE_PRICE,"bonfires":&self.festive.bonfires,"cat":&self.festive.cat,"ticket_at":self.festive.ticket_at,"items":self.festive.items.values().collect::<Vec<_>>(),"bags":bags,"events":self.festive.events,"prices":FESTIVE_PRICES,"fires":fires,"gifts":self.festive_gift_notes(),"gift_slots":self.gift_slots_snapshot(),"handed":self.gift_handed(),"petards":self.petard_snapshot(),"heat":self.fire_snapshot()})
    }
}

#[cfg(test)]
mod festive_tests {
    use super::*;
    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("shop".into(), map, 1).unwrap(); r.open=true; r.join(1,"Buyer".into()).unwrap();
        let at = r.map.point(r.map.stall.as_ref().unwrap().counter);
        let b = r.players[&1].body; r.physics.bodies[b].set_translation(at, true); r
    }
    #[test]
    fn cat_treat_costs_one_and_only_an_accepted_visit_consumes_it() {
        let mut r = room();
        let buy = || Action::FestiveBuy { kind: CAT_TREAT, physical: false };
        assert_eq!(r.festive_snapshot()["cat_treat_price"], 1);
        for balance in [2, 1, 0] {
            r.action(1, buy()).unwrap();
            assert_eq!(r.tokens(1), balance);
        }
        assert_eq!(r.action(1, buy()).unwrap_err(), "no_tokens");
        assert!(act(&mut r, CAT_TREAT, "equip").is_err());
        r.tick = crate::ticks(2.);
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(Vector::ZERO, true);
        assert_eq!(act(&mut r, CAT_TREAT, "use").unwrap_err(), "out_of_reach");
        r.physics.bodies[body].set_translation(r.map.point([19., 0.8, -23.1]), true);
        r.festive.bags.get_mut(&1).unwrap().held = Some(0);
        assert_eq!(act(&mut r, CAT_TREAT, "use").unwrap_err(), "cannot_use");
        r.festive.bags.get_mut(&1).unwrap().held = None;
        assert_eq!(r.festive.bags[&1].treats, 3);
        act(&mut r, CAT_TREAT, "use").unwrap();
        let snapshot = r.festive_snapshot();
        assert_eq!(snapshot["bags"][0]["treats"], 2);
        assert_eq!(snapshot["cat"]["feeding"], true);
        assert_eq!(snapshot["cat"]["actor"], 1);
        act(&mut r, CAT_TREAT, "use").unwrap();
        assert_eq!(r.festive_snapshot(), snapshot);
        r.festive_leave(1);
        assert_eq!(r.tokens(1), 2);
        r.tick += StallCat::PET + crate::ticks(1.1);
        assert_eq!(act(&mut r, CAT_TREAT, "use").unwrap_err(), "no_item");
        act(&mut r, 0, "pet").unwrap();
        assert!(!r.festive.cat.feeding);
    }
    #[test] fn bonfire_kit_respects_capacity_and_refund() {
        let mut r = room();
        r.quest.scores.entry(1).or_insert(Score{name:"Buyer".into(),..Default::default()}).coins = 12;
        r.festive_buy(1, BONFIRE).unwrap();
        r.festive_buy(1, CAT_TREAT).unwrap();
        for _ in 0..4 { r.festive_buy(1, 0).unwrap(); }
        assert_eq!(r.festive_buy(1, CAT_TREAT).unwrap_err(), "bag_full");
        assert_eq!(r.festive_buy(1, BONFIRE).unwrap_err(), "bag_full");
        assert_eq!(r.festive_buy(1, 0).unwrap_err(), "bag_full");
        assert!(act(&mut r, BONFIRE, "equip").is_err());
        assert_eq!(r.festive_snapshot()["bags"][0]["kits"], 1);
        assert_eq!(r.tokens(1), 5);
        r.festive_leave(1);
        assert_eq!(r.tokens(1), 15);
    }
    #[test] fn bonfire_rejects_interiors_and_keeps_the_kit() {
        let mut r = room();
        r.festive.bags.entry(1).or_default().kits = 1;
        r.players.get_mut(&1).unwrap().grounded = true;
        let body = r.players[&1].body;
        let revision = r.revision;
        for feet in [
            [0., 0., 0.], [0., 0., -13.8], [17., 0., -10.75], [-23., 0.92, -12.8],
            [-9., 0., -31.5], [17.2, 0., -31.6], [26.88, 0., -17.1],
            [-18.5, -0.31, 3.5], [-39.3, -0.31, 18.6], [38.85, 5.05, -20.4],
        ] {
            r.physics.bodies[body].set_translation(r.map.point(feet) + Vector::Y * 0.85, true);
            assert_eq!(act(&mut r, BONFIRE, "use").unwrap_err(), "bonfire_outdoors_only", "{feet:?}");
        }
        let outside = r.map.point([17., 0.85, -25.]);
        r.physics.bodies[body].set_translation(outside, true);
        r.players.get_mut(&1).unwrap().wing = Some(0);
        assert_eq!(act(&mut r, BONFIRE, "use").unwrap_err(), "bonfire_outdoors_only");
        r.players.get_mut(&1).unwrap().wing = None;
        r.players.get_mut(&1).unwrap().set_doorway(&mut r.physics, true);
        assert_eq!(act(&mut r, BONFIRE, "use").unwrap_err(), "bonfire_outdoors_only");
        assert_eq!(r.revision, revision);
        assert_eq!(r.festive.bags[&1].kits, 1);
        assert!(r.festive.bonfires.is_empty());
    }

    #[test] fn bonfire_entire_hall_and_wing_floors_are_covered() {
        let r = room();
        for floor in &r.map.colliders {
            // The express yard's open apron shares the wing floors' name.
            if !matches!(floor.name.as_str(), "Floor" | "Wing floor") || floor.center[0] > 21. { continue; }
            let [cx, _, cz] = floor.center;
            for x in -5..=5 {
                for z in -5..=5 {
                    let at = r.map.point([cx + x as f32 * (floor.size[0] - 1.) / 10., 0.,
                                          cz + z as f32 * (floor.size[2] - 1.) / 10.]);
                    assert!(r.bonfire_covered(at, PIT_RADIUS), "gap at {at:?}");
                }
            }
        }
    }

    #[test] fn bonfire_never_extends_through_a_doorway() {
        let mut r = room();
        r.festive.bags.entry(1).or_default().kits = 1;
        let p = r.players.get_mut(&1).unwrap();
        p.grounded = true;
        p.camera_yaw = 0.;
        let feet = r.map.point([0., 0., -15.1]);
        r.physics.bodies[p.body].set_translation(feet + Vector::Y * 0.85, true);
        // Facing through the doorway, with room to place the pit outside instead.
        assert!(r.bonfire_covered(feet + Vector::Z * 1.45, PIT_RADIUS));
        let edge = r.map.point([0., 0., -14.4]);
        assert!(r.bonfire_covered(edge, PIT_RADIUS));
        act(&mut r, BONFIRE, "use").unwrap();
        let pit = Vector::from_array(r.festive.bonfires[0].at);
        assert!(pit.z + PIT_RADIUS < r.map.origin[2] - 14.);
        assert!(!r.bonfire_covered(pit, PIT_RADIUS));
    }

    #[test] fn portable_bonfire() {
        let mut r = room();
        let buy = |r: &mut Room| r.action(1, Action::FestiveBuy { kind: BONFIRE, physical: false });
        assert_eq!(buy(&mut r).unwrap_err(), "no_tokens");
        r.quest.scores.entry(1).or_insert(Score{name:"Buyer".into(),..Default::default()}).coins = 2;
        buy(&mut r).unwrap();
        assert_eq!(r.tokens(1), 0);
        assert_eq!(r.festive.bags[&1].refund(), 5);
        assert!(r.festive.bonfires.is_empty());
        let b = r.players[&1].body;
        r.players.get_mut(&1).unwrap().grounded = true;
        let open = r.map.point([17., 0.85, -25.]);
        r.physics.bodies[b].set_translation(open + Vector::Y * 100., true);
        assert!(act(&mut r, BONFIRE, "use").is_err());
        assert_eq!(r.festive.bags[&1].kits, 1);
        r.physics.bodies[b].set_translation(open, true);
        act(&mut r, BONFIRE, "use").unwrap();
        assert!(act(&mut r, BONFIRE, "use").is_err());
        assert_eq!(r.festive.bags[&1].refund(), 0);
        let core = r.festive.bonfires[0].core();
        assert!(core.distance(open) < 2.);
        r.festive_leave(1);
        r.tick += crate::ticks(300.) - 1;
        r.festive_step();
        assert_eq!(r.festive_snapshot()["bonfires"][0]["until"], r.tick + 1);
        assert!(r.fire_heat_at(core).1);
        assert!(r.fire_flame_at(core, 0., None).is_some());
        r.tick += 1;
        r.festive_step();
        assert!(r.festive.bonfires.is_empty());
        assert!(!r.fire_heat_at(core).1);
        assert!(r.fire_flame_at(core, 0., None).is_none());
    }
    #[test] fn prices_inventory_and_atomic_failure() {
        let mut r=room(); assert_eq!(r.tokens(1),3);
        r.action(1,Action::FestiveBuy{kind:1,physical:false}).unwrap(); assert_eq!(r.tokens(1),1);
        assert_eq!(r.action(1,Action::FestiveBuy{kind:1,physical:false}).unwrap_err(),"no_tokens");
        assert_eq!(r.festive.bags[&1].counts,[0,1,0,0,0]); assert_eq!(r.tokens(1),1);
        assert!(r.action(1,Action::FestiveBuy{kind:99,physical:false}).is_err()); assert_eq!(r.tokens(1),1);
    }
    #[test] fn use_is_consumed_once_and_rate_limited() {
        let mut r=room(); r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap(); r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap();
        r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap(); assert!(r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).is_err());
        assert_eq!(r.festive.bags[&1].counts,[1,0,0,0,0]); assert_eq!(r.festive.events.len(),1);
        r.tick+=crate::ticks(3.); r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap();
        r.tick+=crate::ticks(3.); assert_eq!(r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap_err(),"no_item");
    }
    #[test] fn distance_and_refund() {
        let mut r=room(); r.action(1,Action::FestiveBuy{kind:1,physical:false}).unwrap();
        let b=r.players[&1].body; r.physics.bodies[b].set_translation(Vector::ZERO,true);
        assert_eq!(r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap_err(),"out_of_reach");
        r.festive_leave(1); assert_eq!(r.tokens(1),3); assert!(r.festive.bags.is_empty());
    }
    #[test] fn bag_limit_and_unused_refund_survive_reconnect() {
        let mut r=room(); r.quest.scores.entry(1).or_insert(Score { name:"Buyer".into(),..Default::default() }).coins=20;
        for _ in 0..6 {r.action(1,Action::FestiveBuy{kind:2,physical:false}).unwrap();}
        let balance=r.tokens(1);assert_eq!(r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap_err(),"bag_full");assert_eq!(r.tokens(1),balance);
        r.action(1,Action::FestiveUse{kind:2,mode:None,prop:None,slot:None}).unwrap();r.leave(1).unwrap();r.join(2,"Buyer".into()).unwrap();
        assert_eq!(r.tokens(2),22,"only the consumed item remains paid after reconnect");assert!(r.festive.events.is_empty());
    }
    #[test] fn global_effect_budget_and_expiry() {
        let mut r=room();r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap();
        for id in 0..24 { r.festive.events.push(FestiveEvent{id,actor:99,kind:0,at:[0.;3],prop:None,up:None,start:0,until:1}); }
        assert_eq!(r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap_err(),"festive_busy");assert_eq!(r.festive.bags[&1].counts[0],1);
        r.step();assert!(r.festive.events.is_empty());r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap();
    }

    fn act(r: &mut Room, kind: usize, mode: &str) -> Result<()> {
        let msg = json!({"action":"festive_use","kind":kind,"mode":mode});
        r.action(1, serde_json::from_value(msg).unwrap())
    }
    fn move_to_fire(r: &mut Room, i: usize) {
        let at = r.map.point(r.map.fires[i]);
        r.physics.bodies[r.players[&1].body].set_translation(at + Vector::X, true);
    }
    #[test]
    fn unlit_items_can_be_switched_and_stowed_without_spending() {
        let mut r = room();
        r.action(1, Action::FestiveBuy { kind: 0,physical:false }).unwrap();
        r.action(1, Action::FestiveBuy { kind: 1,physical:false }).unwrap();
        assert!(act(&mut r, 0, "use").is_err()); // new controls require an equipped item
        act(&mut r, 0, "equip").unwrap();
        assert_eq!(r.action(1, Action::PropGrab {prop:0, point:None}).unwrap_err(), "already_holding");
        assert!(act(&mut r, 1, "stow").is_err()); // stale command cannot stow a different selection
        act(&mut r, 1, "equip").unwrap();
        act(&mut r, 1, "stow").unwrap();
        assert_eq!(r.festive_snapshot()["bags"][0], json!({
            "actor":1,"kits":0,"treats":0,"counts":[1,1,0,0,0],"held":-1,"cooked":0,"toasted":false,"roast_start":null
        }));
        act(&mut r, 1, "equip").unwrap();
        // 2.34.28: lit at a flame, as a physical one.
        assert_eq!(act(&mut r, 1, "use").unwrap_err(), "needs_flame");
        let (foot, core) = (r.fire_foot(2), r.fire_core(2));
        let b = r.players[&1].body; r.physics.bodies[b].set_translation(foot + Vector::X * 0.95 + Vector::Y * 0.9, true);
        let d = core - r.eye(&r.players[&1]); let seq = r.players[&1].last_seq + 1;
        r.input(1, Input { seq, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2((d.x*d.x + d.z*d.z).sqrt()).to_degrees(), ..Default::default() }).unwrap();
        act(&mut r, 1, "use").unwrap();
        // A lit sparkler burns in the other hand for its lifetime: the next item comes out of the bag.
        act(&mut r, 0, "equip").unwrap();
        assert_eq!(r.festive.events.len(),1);
        act(&mut r, 0, "use").unwrap();
        assert!(act(&mut r, 0, "stow").is_err());
        // The stow key puts the burning one out.
        act(&mut r, 1, "stow").unwrap();
        assert!(r.festive.events.iter().all(|e| e.kind != SPARKLER));
        assert!(act(&mut r, 1, "stow").is_err());
        assert_eq!(r.festive.bags[&1].counts, [0;5]);
    }

    #[test]
    fn roasting_requires_ownership_and_continuous_proximity_to_a_real_fire() {
        let mut r = room();
        assert!(act(&mut r, 3, "equip").is_err());
        r.action(1, Action::FestiveBuy{kind:3,physical:false}).unwrap();
        assert_eq!(r.tokens(1),2);
        assert!(act(&mut r, 3, "use").is_err());
        act(&mut r, 3, "equip").unwrap();
        assert_eq!(act(&mut r, 3, "use").unwrap_err(),"out_of_reach");
        // The hearth, the courtyard brazier, the north glade fire and the one on the lineman's lodge floor (2.25).
        assert_eq!(r.festive_snapshot()["fires"].as_array().unwrap().len(),4);
        for i in 0..r.map.fires.len() {
            move_to_fire(&mut r,i);
            act(&mut r, 3, "use").unwrap();
            let start=r.tick;
            r.tick += crate::ticks(ROAST_SECONDS)-1;
            act(&mut r, 3, "use").unwrap();
            assert_eq!(r.festive_snapshot()["bags"][0]["roast_start"],start);
            assert_eq!(r.festive_snapshot()["bags"][0]["toasted"],false);
            // Leaving even on the completion tick cannot cook remotely.
            r.physics.bodies[r.players[&1].body].set_translation(Vector::ZERO, true);
            r.tick += 1; r.festive_step();
            assert_eq!(r.festive.bags[&1].roast_start,None);
            assert_eq!(r.festive.bags[&1].cooked,0);
            assert_eq!(r.festive.bags[&1].counts[3],1);
        }
        move_to_fire(&mut r,0); act(&mut r,3,"use").unwrap();
        act(&mut r,3,"stow").unwrap();
        r.tick += crate::ticks(ROAST_SECONDS); r.festive_step();
        assert_eq!(r.festive.bags[&1].cooked,0);
        assert_eq!(r.festive.bags[&1].held,None);
    }

    #[test]
    fn a_finished_marshmallow_keeps_its_colour_in_the_bag_and_is_eaten_once() {
        let mut r=room();
        for _ in 0..2 { r.action(1,Action::FestiveBuy{kind:3,physical:false}).unwrap(); }
        act(&mut r,3,"equip").unwrap(); move_to_fire(&mut r,0); act(&mut r,3,"use").unwrap();
        r.tick += crate::ticks(ROAST_SECONDS); r.festive_step();
        assert_eq!(r.festive_snapshot()["bags"][0]["toasted"],true);
        assert_eq!(r.festive.bags[&1].cooked,1); assert_eq!(r.festive.bags[&1].counts[3],2);
        act(&mut r,3,"stow").unwrap();
        r.physics.bodies[r.players[&1].body].set_translation(Vector::ZERO, true);
        act(&mut r,3,"equip_cooked").unwrap(); assert!(r.festive.bags[&1].toasted);
        act(&mut r,3,"use").unwrap(); assert!(act(&mut r,3,"use").is_err());
        assert_eq!(r.festive.bags[&1].cooked,0); assert_eq!(r.festive.bags[&1].counts[3],1);
        act(&mut r,3,"equip").unwrap();
        assert!(!r.festive.bags[&1].toasted);
        assert_eq!(act(&mut r,3,"use").unwrap_err(),"out_of_reach");
    }
    #[test]
    fn leaving_refunds_only_unused_units_even_if_cooked_item_is_stowed() {
        let mut r=room();
        for _ in 0..2 { r.action(1,Action::FestiveBuy{kind:3,physical:false}).unwrap(); }
        act(&mut r,3,"equip").unwrap(); move_to_fire(&mut r,1); act(&mut r,3,"use").unwrap();
        r.tick+=crate::ticks(ROAST_SECONDS); r.festive_step(); act(&mut r,3,"stow").unwrap();
        r.leave(1).unwrap(); r.join(2,"Buyer".into()).unwrap();
        assert_eq!(r.tokens(2),2);
        assert!(r.festive.bags.is_empty());
    }

    #[test]
    fn two_marshmallows_can_be_roasted_from_the_log_seats_before_either_is_eaten() {
        let mut r = room();
        let fire = r.map.point(r.map.fires[2]);
        let logs: Vec<_> = r.map.seats.iter().filter(|s| r.map.point(s.position).distance(fire) < 3.).map(|s| s.index).collect();
        assert_eq!(logs.len(), 3);
        for _ in 0..2 { r.action(1, Action::FestiveBuy {kind:3,physical:false}).unwrap(); }
        assert!(act(&mut r,3,"equip_cooked").is_err());
        // These are the real seated capsule positions, including the 1.4m body offset.
        for (i, seat) in logs.into_iter().enumerate() {
            let target = r.map.point(r.map.seats[seat].position);
            let body = r.players[&1].body;
            r.physics.bodies[body].set_translation(target, true);
            r.action(1, Action::Sit {seat}).unwrap();
            act(&mut r,3,"equip").unwrap();
            if i < 2 {
                assert!(!r.festive.bags[&1].toasted);
                act(&mut r,3,"use").unwrap();
                for _ in 0..crate::ticks(ROAST_SECONDS) { r.step(); }
                assert_eq!(r.festive.bags[&1].cooked, (i + 1) as u8);
                act(&mut r,3,"stow").unwrap();
            } else {
                // Only cooked ones remain: the ordinary shortcut serves one.
                assert!(r.festive.bags[&1].toasted);
                act(&mut r,3,"use").unwrap();
                act(&mut r,3,"equip_cooked").unwrap();
                act(&mut r,3,"use").unwrap();
                assert_eq!(r.festive.bags[&1].counts[3],0);
                assert_eq!(r.festive.bags[&1].cooked,0);
            }
            r.action(1,Action::Stand).unwrap();
        }
    }
}
