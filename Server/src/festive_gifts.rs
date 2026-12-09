// The host hands stall goods out for free. A gift is a unit in the same carried bag a coin purchase
// fills (festive.rs: six units a guest, keys 6–9), never a physical prop: the stall's shelf of real
// props (festive_props.rs, six of a kind for the whole room) stays for buyers, and a gift to sixty
// guests puts no rigid body anywhere. Gifted units are remembered apart from bought ones: leaving
// refunds what was paid for and keeps the gifts under the guest's name for their return, and the
// world's checkpoint carries them across a restart. Late joiners get nothing given before they came.
const GIFT_MOST: u8 = 5;
const GIFT_SPACING: f64 = 1.0; // seconds between two different presses of one host
const GIFT_NOTE: f64 = 10.0; // how long the room shows a gift (a recipient's notice, the host's summary)
const GIFT_NAMES: usize = 1024;

fn gift_one() -> u8 { 1 }

#[derive(Clone, Copy, Debug, Deserialize, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
pub enum GiftTo { All, Team, Player }

#[derive(Serialize)]
struct GiftNote {
    id: u64,
    by: i32,
    kind: usize,
    count: u8,
    to: GiftTo,
    #[serde(skip_serializing_if = "is_zero_u8")] team: u8,
    /// Who got it (all `count` units, or fewer when the bag had less room: `short`).
    given: Vec<i32>,
    /// Who had a full bag (six units) and got nothing.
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
    /// Unused gifts of people who have left, by name.
    kept: BTreeMap<String, [u8; 4]>,
}

impl FestiveBag {
    // A gift goes first: a guest holding a bought and a gifted unit keeps the refundable one.
    fn spend_gift(&mut self, kind: usize) { self.gifted[kind] = self.gifted[kind].saturating_sub(1); }
    // Toasted marshmallows count as used, gifted ones first.
    fn cooked_gifts(&self) -> u8 { self.cooked.min(self.gifted[MARSHMALLOW]) }
    fn refund(&self) -> u32 {
        let cost: u32 = self.counts.iter().zip(self.gifted).zip(FESTIVE_PRICES).map(|((n, g), p)| u32::from(n.saturating_sub(g)) * p).sum();
        cost.saturating_sub(u32::from(self.cooked - self.cooked_gifts()) * FESTIVE_PRICES[MARSHMALLOW])
    }
    fn unused_gifts(&self) -> [u8; 4] {
        let mut g = self.gifted;
        g[MARSHMALLOW] -= self.cooked_gifts();
        g
    }
}

impl Room {
    #[allow(clippy::too_many_arguments)]
    fn festive_gift(&mut self, actor: i32, kind: usize, count: u8, to: GiftTo, team: u8, target: i32, press: u32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if kind >= FESTIVE_PRICES.len() { return Err("invalid_festive".into()); }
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
            let bag = self.festive.bags.entry(who).or_default();
            let room = 6u8.saturating_sub(bag.counts.iter().sum::<u8>());
            let n = count.min(room);
            if n == 0 { full.push(who); continue; }
            bag.counts[kind] += n;
            bag.gifted[kind] += n;
            if n < count { short += 1; }
            given.push(who);
        }
        if given.is_empty() { return Err("gift_bags_full".into()); }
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
        // Never more than a bag holds.
        while slot.iter().sum::<u8>() > 6 { if let Some(k) = (0..4).rev().find(|&k| slot[k] > 0) { slot[k] -= 1; } }
    }
    /// Somebody comes in: gifts kept under their name are back in their bag.
    fn festive_gifts_rejoin(&mut self, actor: i32) {
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let Some(kept) = self.festive.gift.kept.remove(&name) else { return };
        let bag = self.festive.bags.entry(actor).or_default();
        for k in 0..4 {
            let room = 6u8.saturating_sub(bag.counts.iter().sum::<u8>());
            let n = kept[k].min(room);
            bag.counts[k] += n;
            bag.gifted[k] += n;
        }
    }
    /// The checkpoint: gifts waiting for people who left, and the unused gifts in the bags of those here.
    fn festive_gifts_saved(&self) -> BTreeMap<String, [u8; 4]> {
        let mut all = self.festive.gift.kept.clone();
        for (actor, bag) in &self.festive.bags {
            let left = bag.unused_gifts();
            let Some(p) = self.players.get(actor) else { continue };
            if left == [0; 4] { continue; }
            let slot = all.entry(p.name.clone()).or_default();
            for k in 0..4 { slot[k] = slot[k].saturating_add(left[k]).min(6); }
        }
        all
    }
    fn festive_gifts_restore(&mut self, gifts: BTreeMap<String, [u8; 4]>) {
        // A damaged entry is dropped, not the room.
        self.festive.gift.kept = gifts.into_iter()
            .filter(|(name, g)| name.chars().count() <= 64 && g.iter().map(|n| u32::from(*n)).sum::<u32>() <= 6)
            .take(GIFT_NAMES).collect();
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
    fn counts(r: &Room, a: i32) -> [u8; 4] { r.festive.bags.get(&a).map_or([0; 4], |b| b.counts) }

    #[test]
    fn host_only_and_validated() {
        let mut r = room(2);
        let msg = json!({"action":"quest","command":{"do":"gift","kind":0,"to":"all","press":1}});
        assert_eq!(r.action(2, serde_json::from_value(msg).unwrap()).unwrap_err(), "host_required");
        assert_eq!(gift(&mut r, 9, 1, "all", json!({}), 2).unwrap_err(), "invalid_festive");
        assert_eq!(gift(&mut r, 0, 0, "all", json!({}), 3).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 6, "all", json!({}), 4).unwrap_err(), "invalid_count");
        assert_eq!(gift(&mut r, 0, 1, "player", json!({"actor":77}), 5).unwrap_err(), "target_not_joined");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":9}), 6).unwrap_err(), "invalid_team");
        assert_eq!(gift(&mut r, 0, 1, "team", json!({"team":3}), 7).unwrap_err(), "nobody_to_gift");
        assert!(r.festive.bags.is_empty(), "a refusal gives nothing");
        assert!(serde_json::from_value::<Action>(json!({"action":"quest","command":{"do":"gift","kind":0,"to":"everyone","press":1}})).is_err());
    }
    #[test]
    fn everybody_here_including_staff_gets_it_free_and_the_stock_is_untouched() {
        let mut r = room(42);
        let coins: Vec<u32> = (1..=43).map(|a| r.tokens(a)).collect();
        gift(&mut r, 2, 3, "all", json!({}), 10).unwrap();
        for a in 1..=43 { assert_eq!(counts(&r, a), [0, 0, 3, 0]); }
        assert_eq!((1..=43).map(|a| r.tokens(a)).collect::<Vec<_>>(), coins, "no coins taken");
        assert!(r.festive.items.is_empty(), "no physical prop was taken from the shelf");
        let note = &r.festive_snapshot()["gifts"][0];
        assert_eq!((note["given"].as_array().unwrap().len(), note["full"].as_array().unwrap().len(), note["kind"].as_u64()), (43, 0, Some(2)));
        // A gifted unit is used like a bought one.
        r.action(2, Action::FestiveUse { kind: 2, mode: None, prop: None, slot: None }).unwrap();
        assert_eq!(counts(&r, 2), [0, 0, 2, 0]);
    }
    #[test]
    fn the_same_press_gives_once_and_presses_are_spaced() {
        let mut r = room(3);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(counts(&r, 2), [1, 0, 0, 0]);
        assert_eq!(gift(&mut r, 0, 1, "all", json!({}), 43).unwrap_err(), "gift_too_soon");
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 43).unwrap();
        wait(&mut r);
        gift(&mut r, 0, 1, "all", json!({}), 42).unwrap();
        assert_eq!(counts(&r, 2), [2, 0, 0, 0], "an old press repeated late is still the same press");
    }
    #[test]
    fn full_bags_are_skipped_and_counted_and_partial_room_is_filled() {
        let mut r = room(3);
        r.festive.bags.entry(2).or_default().counts = [6, 0, 0, 0];
        r.festive.bags.entry(3).or_default().counts = [4, 0, 0, 0];
        gift(&mut r, 3, 3, "all", json!({}), 1).unwrap();
        assert_eq!((counts(&r, 2), counts(&r, 3), counts(&r, 4)), ([6, 0, 0, 0], [4, 0, 0, 2], [0, 0, 0, 3]));
        let note = &r.festive_snapshot()["gifts"][0];
        assert_eq!(note["full"], json!([2]));
        assert_eq!(note["short"], 1);
        for a in 1..=4 { r.festive.bags.entry(a).or_default().counts = [6, 0, 0, 0]; }
        wait(&mut r);
        assert_eq!(gift(&mut r, 0, 1, "all", json!({}), 2).unwrap_err(), "gift_bags_full");
    }
    #[test]
    fn one_player_or_one_team_only() {
        let mut r = room(4);
        for (a, t) in [(2, 1), (3, 1), (4, 2)] { r.quest_command(1, QuestCommand::Assign { actor: a, team: t }).unwrap(); }
        gift(&mut r, 1, 1, "team", json!({"team":1}), 1).unwrap();
        assert_eq!([counts(&r, 2)[1], counts(&r, 3)[1], counts(&r, 4)[1], counts(&r, 5)[1]], [1, 1, 0, 0]);
        wait(&mut r);
        gift(&mut r, 1, 1, "player", json!({"actor":5}), 2).unwrap();
        assert_eq!([counts(&r, 1)[1], counts(&r, 4)[1], counts(&r, 5)[1]], [0, 0, 1]);
        assert_eq!(r.festive_snapshot()["gifts"][1]["to"], "player");
    }
    #[test]
    fn leaving_refunds_only_paid_units_and_the_gift_comes_back_with_the_guest() {
        let mut r = room(1);
        let stall = r.map.point(r.map.stall.as_ref().unwrap().counter);
        let b = r.players[&2].body; r.physics.bodies[b].set_translation(stall, true);
        r.action(2, Action::FestiveBuy { kind: 0, physical: false }).unwrap();
        let paid = r.tokens(2);
        gift(&mut r, 0, 3, "all", json!({}), 1).unwrap();
        // Used: a gift goes first, the bought one stays refundable.
        r.action(2, Action::FestiveUse { kind: 0, mode: None, prop: None, slot: None }).unwrap();
        assert_eq!(counts(&r, 2), [3, 0, 0, 0]);
        r.leave(2).unwrap();
        assert_eq!(r.festive.gift.kept["guest 2"], [2, 0, 0, 0]);
        r.join(7, "guest 2".into()).unwrap();
        assert_eq!(r.tokens(7), paid + 1, "the bought popper is refunded, not the gifts");
        assert_eq!(counts(&r, 7), [2, 0, 0, 0], "the two unused gifts are back");
        assert!(r.festive.gift.kept.is_empty());
        // Somebody who came after the gift has nothing.
        r.join(8, "late".into()).unwrap();
        assert_eq!(counts(&r, 8), [0; 4]);
    }
    #[test]
    fn cooked_gifted_marshmallows_count_as_used() {
        let mut r = room(1);
        gift(&mut r, 3, 2, "player", json!({"actor":2}), 1).unwrap();
        r.festive.bags.get_mut(&2).unwrap().cooked = 1;
        let before = r.tokens(2);
        r.leave(2).unwrap();
        assert_eq!(r.festive.gift.kept["guest 2"], [0, 0, 0, 1]);
        r.join(3, "guest 2".into()).unwrap();
        assert_eq!(r.tokens(3), before);
    }
    #[test]
    fn gifts_survive_a_world_restart_for_those_present_and_those_away() {
        let mut r = room(2);
        let unmarked = r.evening_mark();
        gift(&mut r, 1, 2, "all", json!({}), 1).unwrap();
        assert_ne!(unmarked, r.evening_mark(), "a gift makes the checkpoint due");
        r.leave(3).unwrap();
        let saved = serde_json::to_value(r.saved()).unwrap();
        assert_eq!(saved["gifts"], json!({"Host":[0,2,0,0],"guest 2":[0,2,0,0],"guest 3":[0,2,0,0]}));
        let mut back = Room::restore(serde_json::from_value(saved).unwrap(), r.map.clone(), 2).unwrap();
        back.join(5, "guest 3".into()).unwrap();
        assert_eq!(counts(&back, 5), [0, 2, 0, 0]);
        // A world without gifts writes the checkpoint 2.24 reads.
        assert!(serde_json::to_value(room(1).saved()).unwrap().get("gifts").is_none());
        // A damaged entry is dropped, not the room.
        let mut bad = serde_json::to_value(room(1).saved()).unwrap();
        bad["gifts"] = json!({"x":[6,6,0,0]});
        assert!(Room::restore(serde_json::from_value(bad).unwrap(), r.map.clone(), 3).unwrap().festive.gift.kept.is_empty());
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
