// What the stall always sold: what it does once it is out. Where it is kept, in the hand and in the bag, is goods.rs.
// The fifth, firecrackers (petards.rs), are sold three at a time, at a sparkler's price.
include!("bonfire.rs");
include!("sparklers.rs");
const FESTIVE_PRICES: [u32; 5] = [1, 2, 1, 1, 2];
const CAT_TREAT: usize = 7;
const CAT_TREAT_PRICE: u32 = 1;
const SPARKLER: usize = 1;
const CONFETTI: usize = 2;
const MARSHMALLOW: usize = 3;
const FIRE_REACH: f32 = 2.22;
const ROAST_SECONDS: f64 = 3.0;
/// How many poppers / confetti bursts may play in the room at once.
const FESTIVE_SHORT_CAP: usize = 72; // a full hall at once

#[derive(Clone, Copy, Debug, Deserialize)]
#[serde(rename_all = "snake_case")]
// Enable/Disable (kind 4): the host's switch for firecrackers (petards.rs). It rides festive_use because the transport
// forwards only known action names (a new action would need a new adapter).
pub enum FestiveMode { Equip, EquipCooked, Stow, Use, Store, Take, Activate, Enable, Disable, Pet, CatPlay, Plant }

#[derive(Default)]
struct FestiveShop {
    bonfires: Vec<Bonfire>,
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
    /// The room-wide cap (FESTIVE_SHORT_CAP) counts the short paper bursts only. Sparklers have none.
    fn short_events(&self) -> usize {
        self.events.iter().filter(|e| e.kind != SPARKLER).count()
    }
}
#[derive(serde::Serialize)]
struct FestiveEvent { id: u64, actor: i32, kind: usize, at: [f32; 3],
    #[serde(skip_serializing_if = "Option::is_none")] prop: Option<usize>,
    #[serde(skip_serializing_if = "Option::is_none")] up: Option<[f32; 3]>,
    start: u64, until: u64,
    /// A bagged sparkler: the hand it burns in, 0 once planted (`at` is then its foot and `up` its way). Told in `sparks`.
    #[serde(skip)] hand: u8 }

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
    /// The commands of before the one bag, for whatever still speaks them: the same goods by their old numbers.
    fn festive_buy(&mut self, actor: i32, kind: usize) -> Result<()> { self.goods_command(actor, GoodsAct::Buy { kind: bag_kind(kind).ok_or("invalid_festive")?.into() }) }
    fn festive_action(&mut self, actor: i32, kind: usize, mode: Option<FestiveMode>) -> Result<()> {
        let bag = bag_kind(kind).ok_or("invalid_festive")?;
        let held = self.goods.hand(actor).is_some_and(|h| h.ware.kind == bag);
        match mode {
            Some(FestiveMode::Plant) if kind == SPARKLER => self.goods_command(actor, GoodsAct::Plant),
            Some(FestiveMode::Stow) if kind == SPARKLER && !held => {
                // (The stow key puts out the burning one: what is left of it is gone, as with a real one.)
                let k = *self.festive.hand_sparklers(actor, self.tick).last().ok_or("not_holding_item")?;
                let tip = self.hand_sparkler_tip(actor).unwrap_or(Vector::from_array(self.festive.events[k].at));
                self.festive.events.remove(k);
                self.fire_event("fizzle", tip, 0.1, None);
                self.revision += 1;
                Ok(())
            }
            Some(FestiveMode::Stow) => if held { self.goods_command(actor, GoodsAct::Stow) } else { Err("not_holding_item".into()) },
            Some(FestiveMode::Equip | FestiveMode::EquipCooked) => self.goods_command(actor, GoodsAct::Take { kind: bag.into() }),
            Some(FestiveMode::Use) | None => {
                if !held { self.goods_command(actor, GoodsAct::Take { kind: bag.into() })?; }
                self.goods_command(actor, GoodsAct::Use)
            }
            _ => Err("invalid_festive".into()),
        }
    }

    fn festive_step(&mut self) {
        let count = self.festive.bonfires.len();
        self.festive.bonfires.retain(|f| self.tick < f.until);
        if self.festive.bonfires.len() != count { self.revision += 1; }
        self.festive_props_step();
        self.petard_step();
        self.festive.events.retain(|e| e.until > self.tick);
    }

    fn festive_leave(&mut self, actor: i32) {
        self.festive.cooldown.remove(&actor);
        self.festive.events.retain(|e| e.actor != actor || e.prop.is_some() || e.kind == SPARKLER && e.hand == 0);
    }
    fn festive_snapshot(&self) -> Value {
        let fires: Vec<_> = self.map.fires.iter().map(|f| self.map.point(*f).to_array()).collect();
        json!({"cat_treat_price":CAT_TREAT_PRICE,"bonfire_price":BONFIRE_PRICE,"bonfires":&self.festive.bonfires,"cat":&self.festive.cat,"ticket_at":self.festive.ticket_at,"items":self.festive.items.values().collect::<Vec<_>>(),"events":self.festive.told_events(),"prices":FESTIVE_PRICES,"fires":fires,"gifts":self.festive_gift_notes(),"handed":self.gift_handed(),"petards":self.petard_snapshot(),"heat":self.fire_snapshot()})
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
    fn buy(r: &mut Room, kind: usize) -> Result<()> { r.action(1, Action::FestiveBuy { kind, physical: false }) }
    fn rich(r: &mut Room, coins: u32) { r.quest.scores.entry(1).or_insert(Score { name: "Buyer".into(), ..Default::default() }).coins = coins; }
    #[test]
    fn cat_treat_costs_one_and_only_an_accepted_visit_consumes_it() {
        let mut r = room();
        assert_eq!(r.festive_snapshot()["cat_treat_price"], 1);
        for balance in [2, 1, 0] {
            buy(&mut r, CAT_TREAT).unwrap();
            assert_eq!(r.tokens(1), balance);
        }
        assert_eq!(buy(&mut r, CAT_TREAT).unwrap_err(), "no_tokens");
        assert_eq!((r.has(1, BAG_TREAT), r.held(1)), (3, Some(BAG_TREAT)));
        r.tick = crate::ticks(2.);
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(Vector::ZERO, true);
        assert_eq!(act(&mut r, CAT_TREAT, "use").unwrap_err(), "out_of_reach");
        r.physics.bodies[body].set_translation(r.map.point([19., 0.8, -23.1]), true);
        // With something else in the hand it is not fed; the visit itself takes the treat into it.
        r.goods_stow(1);
        assert_eq!(r.visit_cat(1, CatVisit::Feed).unwrap_err(), "no_item");
        assert_eq!(r.has(1, BAG_TREAT), 3);
        act(&mut r, CAT_TREAT, "use").unwrap();
        let snapshot = r.festive_snapshot();
        assert_eq!(r.has(1, BAG_TREAT), 2);
        assert_eq!(snapshot["cat"]["feeding"], true);
        assert_eq!(snapshot["cat"]["actor"], 1);
        act(&mut r, CAT_TREAT, "use").unwrap();
        assert_eq!((r.festive_snapshot(), r.has(1, BAG_TREAT)), (snapshot, 2), "it still eats the first");
        r.tick += StallCat::PET + crate::ticks(1.1);
        act(&mut r, 0, "pet").unwrap();
        assert!(!r.festive.cat.feeding);
    }
    /// RED, 30 Dec: goods are counted, not laid in slots. (Until 2.36.1: six in the bag, and the coins back on leaving.)
    #[test] fn nothing_is_full_and_what_was_bought_waits_for_its_guest() {
        let mut r = room();
        rich(&mut r, 60);
        for _ in 0..3 { buy(&mut r, BONFIRE).unwrap(); }
        for _ in 0..9 { buy(&mut r, 0).unwrap(); }
        buy(&mut r, CAT_TREAT).unwrap();
        assert_eq!((r.has(1, BAG_KIT), r.has(1, 0), r.has(1, BAG_TREAT)), (3, 9, 1));
        let left = r.tokens(1);
        assert_eq!(left, 63 - 15 - 9 - 1);
        r.leave(1).unwrap();
        r.join(2, "Buyer".into()).unwrap();
        assert_eq!(r.tokens(2), left, "the coins stay spent");
        assert_eq!((r.has(2, BAG_KIT), r.has(2, 0), r.has(2, BAG_TREAT)), (3, 9, 1));
    }
    #[test] fn bonfire_rejects_interiors_and_keeps_the_kit() {
        let mut r = room();
        r.stock_up(1, BAG_KIT, 1);
        r.goods_take(1, BAG_KIT.into()).unwrap();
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
        assert_eq!(r.held(1), Some(BAG_KIT));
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
        r.stock_up(1, BAG_KIT, 1);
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
        assert_eq!(buy(&mut r, BONFIRE).unwrap_err(), "no_tokens");
        rich(&mut r, 2);
        buy(&mut r, BONFIRE).unwrap();
        assert_eq!(r.tokens(1), 0);
        assert!(r.festive.bonfires.is_empty());
        let b = r.players[&1].body;
        r.players.get_mut(&1).unwrap().grounded = true;
        let open = r.map.point([17., 0.85, -25.]);
        r.physics.bodies[b].set_translation(open + Vector::Y * 100., true);
        assert!(act(&mut r, BONFIRE, "use").is_err());
        assert_eq!(r.has(1, BAG_KIT), 1);
        r.physics.bodies[b].set_translation(open, true);
        act(&mut r, BONFIRE, "use").unwrap();
        assert!(act(&mut r, BONFIRE, "use").is_err());
        assert_eq!(r.has(1, BAG_KIT), 0);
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
    #[test] fn prices_and_atomic_failure() {
        let mut r=room(); assert_eq!(r.tokens(1),3);
        buy(&mut r, 1).unwrap(); assert_eq!(r.tokens(1),1);
        assert_eq!(buy(&mut r, 1).unwrap_err(),"no_tokens");
        assert_eq!((r.has(1, 1), r.tokens(1)),(1,1));
        assert!(buy(&mut r, 99).is_err()); assert_eq!(r.tokens(1),1);
    }
    #[test] fn use_is_consumed_once_and_rate_limited() {
        let mut r=room(); buy(&mut r, 0).unwrap(); buy(&mut r, 0).unwrap();
        let pull = |r: &mut Room| r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None});
        pull(&mut r).unwrap(); assert_eq!(pull(&mut r).unwrap_err(), "festive_cooldown");
        assert_eq!((r.has(1, 0), r.held(1), r.festive.events.len()),(1, Some(0), 1), "the next is in the hand");
        r.tick+=crate::ticks(3.); pull(&mut r).unwrap();
        r.tick+=crate::ticks(3.); assert_eq!(pull(&mut r).unwrap_err(),"no_item");
    }
    #[test] fn bought_only_at_the_counter() {
        let mut r=room(); buy(&mut r, 1).unwrap();
        let b=r.players[&1].body; r.physics.bodies[b].set_translation(Vector::ZERO,true);
        assert_eq!(buy(&mut r, 0).unwrap_err(),"out_of_reach");
        assert_eq!(r.tokens(1),1);
    }
    #[test] fn global_effect_budget_and_expiry() {
        let mut r=room();buy(&mut r, 0).unwrap();
        for id in 0..FESTIVE_SHORT_CAP as u64 { r.festive.events.push(FestiveEvent{id,actor:99,kind:0,at:[0.;3],prop:None,up:None,start:0,until:1,hand:0}); }
        assert_eq!(r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap_err(),"festive_busy");assert_eq!(r.has(1, 0),1);
        r.step();assert!(r.festive.events.is_empty());r.action(1,Action::FestiveUse{kind:0,mode:None,prop:None,slot:None}).unwrap();
    }

    fn act(r: &mut Room, kind: usize, mode: &str) -> Result<()> {
        let msg = json!({"action":"festive_use","kind":kind,"mode":mode});
        r.action(1, serde_json::from_value(msg).unwrap())
    }
    /// A step before the fire's core, looking into it: the skewer held out is where it roasts best, not in the flame.
    fn at_fire(r: &mut Room, i: usize) {
        let core = r.fire_core(i);
        let body = r.players[&1].body;
        let far = SKEWER_OUT + ROAST_CORE + 0.35;
        r.physics.bodies[body].set_translation(core + Vector::new(far, -0.6, 0.), true);
        let eye = r.eye(&r.players[&1]);
        let d = core - eye;
        let seq = r.players[&1].last_seq + 1;
        r.input(1, Input { seq, yaw: d.x.atan2(d.z).to_degrees(), pitch: (-d.y).atan2(d.x.hypot(d.z)).to_degrees(), ..Default::default() }).unwrap();
    }
    fn roast(r: &mut Room, seconds: f64) { for _ in 0..crate::ticks(seconds) { r.tick += 1; r.roast_hands(1. / TICK_HZ as f32); } }
    fn level(r: &Room) -> f32 { r.goods.hand(1).map_or(-1., |h| f32::from(h.ware.phase & (ROAST_BURNS - 1)) / ROAST_STEPS) }
    #[test]
    fn unlit_items_can_be_switched_and_stowed_without_spending() {
        let mut r = room();
        buy(&mut r, 0).unwrap();
        buy(&mut r, 1).unwrap();
        act(&mut r, 0, "equip").unwrap();
        assert!(act(&mut r, 1, "stow").is_err()); // stale command cannot stow a different selection
        act(&mut r, 1, "equip").unwrap();
        assert_eq!((r.held(1), r.has(1, 0), r.has(1, 1)), (Some(1), 1, 1));
        act(&mut r, 1, "stow").unwrap();
        assert_eq!((r.held(1), r.has(1, 0), r.has(1, 1)), (None, 1, 1));
        act(&mut r, 1, "equip").unwrap();
        // By the key, wherever one stands.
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
        assert_eq!((r.has(1, 0), r.has(1, 1)), (0, 0));
    }

    /// (Until 2.36.1 the bag's marshmallow roasted by a press and three seconds near a fire; now it is held to it, as the others.)
    #[test]
    fn a_marshmallow_in_the_hand_roasts_by_how_it_is_held_to_a_real_fire() {
        let mut r = room();
        assert!(act(&mut r, 3, "equip").is_err());
        buy(&mut r, 3).unwrap();
        r.tick += crate::ticks(0.5);
        assert_eq!(act(&mut r, 3, "use").unwrap_err(), "needs_fire", "white it is not eaten");
        roast(&mut r, 5.);
        assert_eq!(level(&r), 0., "far from any fire nothing happens");
        for i in [0, 2] {
            r.goods.bags.clear();
            r.stock_up(1, 3, 1);
            r.goods_take(1, 3).unwrap();
            at_fire(&mut r, i);
            roast(&mut r, 1.5);
            let some = level(&r);
            assert!(some > 0. && some < ROAST_GOLDEN, "fire {i}: {some}");
            assert!(r.goods.hand(1).unwrap().hold > 0, "held out to it");
            // Away from it nothing goes on, and nothing is lost.
            let body = r.players[&1].body;
            r.physics.bodies[body].set_translation(Vector::ZERO, true);
            roast(&mut r, 3.);
            assert_eq!((level(&r), r.goods.hand(1).unwrap().hold), (some, 0));
            at_fire(&mut r, i);
            roast(&mut r, 2.6);
            assert!(level(&r) >= ROAST_GOLDEN && level(&r) < 1., "golden: {}", level(&r));
            act(&mut r, 3, "use").unwrap();
            assert!(r.goods.hand(1).is_none() && r.goods.events.iter().any(|e| e.what == DID_BITE && e.kind == 3));
        }
    }
    #[test]
    fn a_roasted_marshmallow_keeps_its_colour_in_the_bag_when_its_guest_leaves_and_is_eaten_once() {
        let mut r=room();
        for _ in 0..2 { buy(&mut r, 3).unwrap(); }
        at_fire(&mut r, 0); roast(&mut r, 4.);
        let golden = level(&r);
        assert!(golden >= ROAST_GOLDEN);
        act(&mut r,3,"stow").unwrap();
        // Beside the fire the white one comes out to be roasted, elsewhere the golden one to be eaten.
        act(&mut r,3,"equip").unwrap(); assert_eq!(level(&r), 0.);
        act(&mut r,3,"stow").unwrap();
        r.physics.bodies[r.players[&1].body].set_translation(Vector::ZERO, true);
        act(&mut r,3,"equip").unwrap(); assert_eq!(level(&r), golden);
        r.leave(1).unwrap(); r.join(1,"Buyer".into()).unwrap();
        assert_eq!((r.has(1, 3), r.goods.bags[&1].open.len()), (2, 1));
        r.physics.bodies[r.players[&1].body].set_translation(Vector::ZERO, true);
        act(&mut r,3,"equip").unwrap(); r.tick += crate::ticks(1.);
        act(&mut r,3,"use").unwrap();
        assert_eq!(r.has(1, 3), 1);
        act(&mut r,3,"equip").unwrap(); r.tick += crate::ticks(1.);
        assert_eq!(act(&mut r,3,"use").unwrap_err(), "needs_fire", "the other one is white still");
    }
}
