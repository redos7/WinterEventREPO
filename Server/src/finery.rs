// (2.35) The things there is one of each. Mod/Finery.cs and Mod/FineryKin.cs draw them.
//
// The world decides whose each is, once, and keeps that for good beside the tree's lights: a hash of the person, never a
// name. Nobody is given a second one: whoever has any of them already passes by, and it goes on waiting for the next guest.
// Only the owner's own row speaks of it (`finery` for the first: 1 theirs, 2 on; `fineries` for the later ones). Asked for by
// anybody else it is a costume that does not exist. Older clients see the wearer in the cover.
pub const FINERY_KEY: &str = "StarlightCabaret.finery";
/// The later ones, together: how each stands (0 nobody's, 1 somebody's and still standing, 2 gone). Asked with ten times
/// which of them, and what: 0 off, 1 take it, 2 on again if it was on, 3 on.
pub const FINERIES_KEY: &str = "StarlightCabaret.fineries";
pub(crate) const FINERIES: usize = 7;
pub(crate) const FINERY_PRESET: u8 = 44;
const FINERY_PRESETS: [u8; FINERIES] = [FINERY_PRESET, 50, 51, 52, 53, 59, 60];
const FINERY_COVERS: [u8; FINERIES] = [5, 9, 8, 7, 5, 5, 5];
/// Where each stands: from the well's lip, from the middle behind the glass, from the ice (its own upright metres), from
/// the middle of the high hall, from the middle of the film.
/// The garden reads its stand from the same plan as the client.
const FINERY_AT: [Vector; 5] = [Vector::new(15.7, -26., 53.), Vector::new(3.6, -4.4, 5.7), Vector::new(3.1, 1.35, -7.35), Vector::new(5.45, 0.95, -4.65), Vector::new(-9.2, 0.95, 3.6)];
const FINERY_REACH: f32 = 2.6;
/// What makes it an arrival in the later places: metres on their own feet since they came in, and a moment there.
const FINERY_WALK: f32 = 3.;
const FINERY_STOOD: u32 = 10;

/// Round-local deeds, keyed by the same guest as the saved wardrobe. A reconnect
/// can change the actor number without transferring work to its next occupant.
/// Only the winning suit is saved. Puzzle resets discard unfinished work.
#[derive(Default)]
struct FineryQuests {
    glass: Option<u64>,
    water: BTreeMap<u64, u8>,
    high: BTreeMap<u64, u8>,
    film: [Option<u64>; 4],
    dawn: BTreeMap<u64, u8>,
}

/// Somebody in one of the later places.
#[derive(Clone, Copy)]
struct FineryGuest {
    kind: usize,
    since: u64,
    last: Vector,
    walked: f32,
    stood: u32,
    done: bool,
}

/// Which of them a costume number means.
pub(crate) fn finery_of(preset: u8) -> Option<usize> {
    FINERY_PRESETS.iter().position(|p| *p == preset)
}

impl Player {
    fn finery_worn(&self) -> Option<usize> {
        (self.finery_on as usize).checked_sub(1)
    }
}

impl Room {
    fn finery_person(&self, actor: i32) -> Option<u64> {
        self.players.get(&actor)?.finery_identity
    }
    /// Counts, not identities, are sent to the client. The server alone decides
    /// which actions count, and masks a stale film repair as soon as it expires.
    fn finery_progress(&self, p: &Player) -> [u8; FINERIES] {
        let Some(who) = p.finery_identity else { return [0; FINERIES] };
        let quest = &self.finery_quests;
        let count = |marks: &BTreeMap<u64, u8>| marks.get(&who).map_or(0, |m| m.count_ones().min(2) as u8);
        let light = self.activities.tree.iter().any(|l| l.who == who);
        let fixed = quest.film.iter().enumerate().any(|(k, a)| *a == Some(who) && (self.film.finale != 0 || self.film_right(k)));
        [light as u8 | ((p.brass_gear as u8) << 1), (quest.glass == Some(who)) as u8, count(&quest.water), count(&quest.high),
            fixed as u8, count(&quest.dawn), self.midnight.marks.get(&who).copied().unwrap_or(0)]
    }
    fn finery_quest_ready(&self, actor: i32, kind: usize) -> bool {
        let Some(p) = self.players.get(&actor) else { return false };
        if p.removed || p.role.flying || p.tumble.is_some() || self.quest.party.active(actor) {
            return false;
        }
        let progress = self.finery_progress(p);
        match kind {
            0 => p.hour_open && progress[0] == 3,
            1 => self.glass.finale != 0 && progress[1] != 0,
            2 => self.water.finale != 0 && progress[2] == 2,
            3 => self.road.finale != 0 && progress[3] == 2,
            4 => self.film_ended() && self.film.cast.contains(&actor) && progress[4] != 0,
            5 => self.dawn.finale != 0 && self.tick >= self.dawn.finale + DAWN_FLIGHT && progress[5] == 2,
            _ => false,
        }
    }
    /// The first qualifying guest who has no other unique suit keeps this one.
    fn finery_arrived(&mut self, actor: i32, kind: usize) {
        if self.activities.finery[kind].is_some() {
            return;
        }
        let Some(who) = self.finery_person(actor) else { return };
        if self.activities.finery.iter().flatten().any(|f| f.who == who) {
            return;
        }
        let at = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        self.activities.finery[kind] = Some(crate::activities::Finery { who, at, taken: false, on: false });
        eprintln!("finery: claimed");
        self.finery_known();
        self.revision += 1;
    }
    fn finery_mask(stands: &[Option<crate::activities::Finery>; FINERIES], who: u64) -> u8 {
        stands.iter().enumerate().fold(0, |mask, (kind, item)| {
            mask | ((item.as_ref().is_some_and(|f| f.who == who) as u8) << kind)
        })
    }
    /// Whose they are, looked up again: names come and go, and one can be let go from the server's own machine.
    fn finery_known(&mut self) {
        for p in self.players.values_mut() {
            let mine = p.finery_identity.map_or(0, |id| Self::finery_mask(&self.activities.finery, id));
            if mine != p.finery_own {
                (p.finery_own, p.finery_told) = (mine, p.finery_told | mine);
                if p.finery_worn().is_some_and(|k| mine >> k & 1 == 0) {
                    p.finery_on = 0;
                }
                self.revision += 1;
            }
        }
    }
    /// Where a guest is in one of the later places, from the point its stand is given from.
    fn finery_place(&self, actor: i32) -> Option<(usize, Vector)> {
        let p = self.players.get(&actor)?;
        let (at, door) = (self.physics.bodies[p.body].translation(), self.library_door);
        if p.behind_glass(door, at) {
            return Some((1, at - self.glass.centre?));
        }
        if p.under_ice(door, at) {
            return Some((2, water_out(Vector::ZERO, at - self.water.centre?)));
        }
        if p.in_dawn(door, at) {
            return Some((5, at - self.dawn.centre?));
        }
        if p.in_midnight(door, at) {
            return Some((6, at - self.midnight.centre?));
        }
        if p.in_film(door, at) {
            return Some((4, at - self.film.centre?));
        }
        let hall = road_plan().pads[1];
        p.aloft(door, at).then(|| (3, at - self.map.point([hall[0], hall[1], hall[2]])))
    }
    /// The clock tower and yard, the summer side of the pond, the film set, and High Hall.
    fn finery_there(kind: usize, feet: Vector) -> bool {
        let r = feet.x.hypot(feet.z);
        match kind {
            1 => r < 13.4 && feet.y > -6.2,
            2 => r < WATER_REACH && (-0.2..1.2).contains(&feet.y),
            4 => feet.y.abs() < 0.6,
            5 => dawn_near(feet, dawn_plan().summit, 5.25, 0.5),
            6 => false, // The chimes award the suit at the fourth second, including while airborne.
            _ => r < road_plan().pads[1][3] - 1.2 && feet.y.abs() < 0.4,
        }
    }
    /// The later places, ten times a second. All of them are entered by their own way only (a warp drops the flag they go
    /// by), and being set down inside is not enough: they walk there themselves, and stop to look for a second.
    fn finery_walks(&mut self) {
        let mut here = std::mem::take(&mut self.finery_here);
        let mut arrived = vec![];
        let actors: Vec<i32> = self.players.keys().copied().collect();
        here.retain(|a, _| self.players.contains_key(a));
        for actor in actors {
            let Some((kind, q)) = self.finery_place(actor) else {
                here.remove(&actor);
                continue;
            };
            let p = &self.players[&actor];
            let guest = here.entry(actor).or_insert(FineryGuest { kind, since: self.tick, last: q, walked: 0., stood: 0, done: false });
            if guest.kind != kind {
                *guest = FineryGuest { kind, since: self.tick, last: q, walked: 0., stood: 0, done: false };
            }
            let step = (q.x - guest.last.x).hypot(q.z - guest.last.z);
            guest.last = q;
            let counts = p.grounded && p.tumble.is_none() && p.seat.is_none() && !p.role.flying && !p.removed && !self.activities.riding(&actor)
                && !self.activities.glass_riders.contains_key(&actor) && !self.quest.party.active(actor);
            if !counts {
                guest.stood = 0;
                continue;
            }
            // Nobody walks a metre and a half in a tenth of a second.
            if step < 1.5 {
                guest.walked += step;
            }
            guest.stood = if Self::finery_there(kind, q - Vector::Y * p.half()) { guest.stood + 1 } else { 0 };
            if !guest.done && guest.walked >= FINERY_WALK && guest.stood >= FINERY_STOOD
                && self.activities.finery[kind].is_none() && self.finery_quest_ready(actor, kind)
            {
                guest.done = true;
                arrived.push((guest.since, -guest.walked, actor, kind));
            }
        }
        self.finery_here = here;
        // Of several at once the one who came in first, then the one who has walked further.
        arrived.sort_by(|a, b| a.0.cmp(&b.0).then(a.1.total_cmp(&b.1)).then(a.2.cmp(&b.2)));
        for (_, _, actor, kind) in arrived {
            self.finery_arrived(actor, kind);
        }
    }
    fn finery_tick(&mut self) {
        if self.library_door.is_none() {
            return;
        }
        if self.tick % crate::ticks(0.1) == 0 {
            self.finery_walks();
        }
        if self.tick % crate::ticks(1.) != 0 {
            return;
        }
        self.finery_known();
        // Left standing when the hour ran out or they went away, or the line was lost: it goes with them all the same.
        for kind in 0..FINERIES {
            if self.activities.finery[kind].as_ref().is_none_or(|f| f.taken) {
                continue;
            }
            let gone = |a: i32, p: &Player| if kind == 0 { !p.hour_open } else { self.finery_place(a).is_none_or(|h| h.0 != kind) };
            let left = self.players.iter().find(|(a, p)| p.finery_own >> kind & 1 == 1 && gone(**a, p)).map(|(a, _)| *a);
            if let Some(actor) = left {
                self.finery_take(actor, kind);
            }
        }
    }
    fn finery_take(&mut self, actor: i32, kind: usize) {
        if let Some(f) = self.activities.finery[kind].as_mut() {
            (f.taken, f.on) = (true, true);
        }
        // An older client could not take it off again: it waits for them until they come with a newer one.
        if let Some(p) = self.players.get_mut(&actor).filter(|p| p.finery_knows >> (kind > 0) as u8 & 1 == 1) {
            (p.finery_on, p.costume) = (kind as u8 + 1, FINERY_COVERS[kind]);
        }
        if kind == 0 {
            self.finery_bell = self.tick.max(1);
        }
        self.revision += 1;
    }
    /// In front of it, where it stands.
    fn finery_near(&self, actor: i32, kind: usize) -> bool {
        let Some(p) = self.players.get(&actor).filter(|p| p.tumble.is_none()) else { return false };
        if kind == 0 {
            let Some(door) = self.library_door else { return false };
            let q = self.physics.bodies[p.body].translation() - well_origin(door);
            return p.in_doorway() && p.hour_open && in_workshop(q) && q.distance(FINERY_AT[0]) <= FINERY_REACH;
        }
        let stand = match kind {
            5 => Vector::from_array(dawn_plan().stand) + 0.95 * Vector::Y,
            6 => Vector::from_array(MIDNIGHT_STAND) + 0.95 * Vector::Y,
            _ => FINERY_AT[kind],
        };
        self.finery_place(actor).is_some_and(|(k, q)| k == kind && q.distance(stand) <= FINERY_REACH)
    }
    /// 1 take it from its stand, 2 on again if it was on when they left, 0 off.
    fn finery_ask(&mut self, actor: i32, what: i64) -> Result<()> {
        self.library_door.ok_or("unsupported_property")?;
        self.players.get_mut(&actor).ok_or("not_joined")?.finery_knows |= 1;
        self.finery_do(actor, 0, what)
    }
    fn fineries_ask(&mut self, actor: i32, what: i64) -> Result<()> {
        self.library_door.ok_or("unsupported_property")?;
        self.players.get_mut(&actor).ok_or("not_joined")?.finery_knows |= 2;
        if what == 2 {
            return (1..FINERIES).try_for_each(|kind| self.finery_do(actor, kind, 2));
        }
        match usize::try_from(what / 10) {
            Ok(kind) if (1..FINERIES).contains(&kind) => self.finery_do(actor, kind, what % 10),
            _ => Err("out_of_reach".into()),
        }
    }
    fn finery_do(&mut self, actor: i32, kind: usize, what: i64) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let (own, on) = (p.finery_own >> kind & 1 == 1, p.finery_worn() == Some(kind));
        let kept = self.activities.finery[kind].as_ref().map(|f| (f.taken, f.on));
        match (what, kept) {
            (1, Some((false, _))) if own => {
                if !self.finery_near(actor, kind) {
                    return Err("out_of_reach".into());
                }
                self.finery_take(actor, kind);
                Ok(())
            }
            (2, Some((true, true))) if own => self.finery_wear(actor, kind, true),
            (2, _) => Ok(()),
            (0, _) if on => self.finery_wear(actor, kind, false),
            (0, _) => Ok(()),
            (3, _) if kind > 0 => self.finery_wear(actor, kind, true),
            _ => Err("out_of_reach".into()),
        }
    }
    fn finery_wear(&mut self, actor: i32, kind: usize, on: bool) -> Result<()> {
        let taken = self.activities.finery[kind].as_ref().is_some_and(|f| f.taken);
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        if p.finery_own >> kind & 1 == 0 || !taken {
            return Err("invalid_costume".into());
        }
        if (p.finery_worn() == Some(kind)) != on {
            p.finery_on = if on { kind as u8 + 1 } else { 0 };
            if on {
                p.costume = FINERY_COVERS[kind];
            }
            let own = p.finery_own;
            for (k, f) in self.activities.finery.iter_mut().enumerate().filter(|(k, _)| own >> k & 1 == 1) {
                if let Some(f) = f {
                    f.on = on && k == kind;
                }
            }
            self.revision += 1;
        }
        Ok(())
    }
    fn finery_put(&self, state: &mut Value) {
        if self.library_door.is_none() {
            return;
        }
        let stands = |k: usize| match &self.activities.finery[k] {
            None => 0,
            Some(f) if !f.taken => 1,
            _ => 2,
        };
        let bell = if self.finery_bell == 0 { 0 } else { crate::activities::Activities::clock(self.finery_bell) };
        let known = state["implemented"].as_array_mut().unwrap();
        known.push(json!("finery"));
        known.push(json!("fineries"));
        known.push(json!("finery_quests"));
        known.push(json!("passives"));
        state["properties"][FINERY_KEY] = json!([stands(0), bell]);
        state["properties"][FINERIES_KEY] = json!((1..FINERIES).map(stands).collect::<Vec<_>>());
    }
    fn finery_row(&self, actor: i32, p: &Player, row: &mut Value) {
        // Sparse player updates only replace present fields. Clear the challenge
        // explicitly after proof, even when the guest has no items to restore.
        row["wardrobe_challenge"] = json!(p.wardrobe_challenge);
        if p.wardrobe_challenge.is_none() && p.wardrobe_pending.is_none() && p.finery_identity.is_none() {
            row["finery_duplicate"] = json!(true);
        }
        row["finery_progress"] = json!(self.finery_progress(p));
        // Reset the mask explicitly on the next visit. A missing field
        // alone leaves its old value in a sparse player update.
        let buds = self.dawn.marks(&self.finery_quests, p, actor);
        if buds.is_some() || p.in_dawn(self.library_door, self.physics.bodies[p.body].translation()) {
            row["dawn_buds"] = json!(buds.unwrap_or(0));
        }
        if p.finery_told > 0 {
            row["passive"] = json!(if matches!(p.passive, PASSIVE_FILM | PASSIVE_FIREBIRD) { 0 } else { p.passive });
            if p.passive == PASSIVE_FILM {
                row["reel"] = json!(1);
            }
            if p.finery_told & (1 << 5) != 0 {
                row["plume"] = json!((p.passive == PASSIVE_FIREBIRD) as u8);
            }
        }
        if p.finery_told & 1 == 1 {
            row["finery"] = json!((p.finery_own & 1) + (p.finery_on == 1) as u8);
        }
        // Bits 0..3 belong to the original four stands, 4..6 to the suit worn,
        // 7 to the Firebird and 8 to the Midnight Sentinel. Keep the wire value
        // wide enough for all seven even though the internal mask fits one byte.
        if p.finery_told > 1 {
            let mask = u16::from(p.finery_own);
            let own = (mask >> 1 & 15) | ((mask & 0b110_0000) << 2);
            row["fineries"] = json!(own | u16::from(p.finery_on.saturating_sub(1)) << 4);
        }
    }
    /// For the movement check (examples/audit_bridge.rs): on, as if it had been found. No request reaches this.
    #[doc(hidden)]
    pub fn finery_dress(&mut self, actor: i32, kind: usize) {
        if let Some(who) = self.finery_person(actor) {
            self.activities.finery[kind] = Some(crate::activities::Finery { who, at: 1, taken: true, on: true });
            self.finery_known();
            let _ = self.finery_wear(actor, kind, true);
        }
    }
    /// From the server's own machine only (engine.rs, main.rs). True when there was something to let go.
    pub fn finery_release(&mut self, kind: usize) -> bool {
        let had = self.activities.finery.get_mut(kind).is_some_and(|f| f.take().is_some());
        if kind == 0 {
            self.finery_bell = 0;
        }
        self.finery_known();
        self.revision += had as u64;
        had
    }
    /// They outlive a whole reset too.
    pub fn finery_carry(&mut self, old: &Room) {
        self.activities.finery = old.activities.finery.clone();
    }
    pub fn finery_status(&self) -> Value {
        let one = |f: Option<&crate::activities::Finery>| json!({"claimed": f.is_some(), "at": f.map(|f| f.at), "taken": f.is_some_and(|f| f.taken)});
        let mut all = one(self.activities.finery[0].as_ref());
        all["others"] = json!(self.activities.finery[1..].iter().map(|f| one(f.as_ref())).collect::<Vec<_>>());
        all
    }
}

#[cfg(test)]
mod finery_tests {
    use super::*;
    use crate::activities::Finery;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("hour".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn stand(r: &mut Room, actor: i32, q: Vector) {
        let at = well_origin(r.library_door.unwrap()) + q;
        r.warp(actor, at, None);
        r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
    }
    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn ask(r: &mut Room, actor: i32, v: i64) -> Result<()> {
        r.action(actor, Action::Property { key: FINERY_KEY.into(), expected: json!(0), value: json!(v) })
    }
    fn wear(r: &mut Room, actor: i32) -> Result<()> {
        r.action(actor, Action::Costume { preset: FINERY_PRESET })
    }
    fn seconds(r: &mut Room, s: f64) {
        for _ in 0..crate::ticks(s) {
            r.step();
        }
    }
    fn hour(r: &mut Room, struck: &[(i32, f32)]) {
        let now = r.tick.max(1);
        for &(actor, lead) in struck {
            // These wardrobe cases revisit the workshop with both keepsakes.
            let who = r.finery_person(actor).unwrap();
            assert!(crate::activities::TreeLight::add(&mut r.activities.tree, who, 0));
            crate::activities::keep_gear(&mut r.activities.gears, who);
            r.hour.walks.insert(actor, HourWalk { struck: now, laps: 3, lead, told: true, ..Default::default() });
        }
        seconds(r, 13.7);
        for &(actor, _) in struck {
            assert!(r.finery_quest_ready(actor, 0));
        }
    }

    #[test]
    fn simultaneous_names_do_not_pool_marks_or_copy_the_winners_suit() {
        let mut r = room(1);
        let who = r.finery_person(1).unwrap();
        r.finery_quests.water.insert(who, 0b010);
        r.join_fixture(2, format!("  {} ", r.players[&1].name)).unwrap();
        assert_eq!(r.finery_person(2), None);
        assert_eq!(row(&r, 2)["finery_duplicate"], true);
        assert_eq!(row(&r, 2)["finery_progress"][2], 0);
        r.finery_arrived(2, 0);
        assert!(r.activities.finery[0].is_none());
        r.finery_arrived(1, 0);
        assert_eq!(r.players[&2].finery_own, 0);
        let name = r.players[&1].name.clone();
        r.leave(1).unwrap();
        seconds(&mut r, 1.1);
        assert_eq!(r.players[&2].finery_own, 0);
        r.join_fixture(3, name).unwrap();
        assert_eq!(r.players[&3].finery_own, 1);
        assert_eq!(row(&r, 3)["finery_progress"][2], 1);
    }

    const BY_TREE: Vector = Vector::new(2.17, -38.224, -11.6);
    fn keepsake(r: &mut Room, actor: i32, key: &str) -> Result<()> {
        match key {
            MOON_TOUCH_KEY => stand(r, actor, BY_TREE),
            HOUR_GEAR_KEY => {
                stand(r, actor, HOUR_GEAR);
                r.players.get_mut(&actor).unwrap().hour_open = true;
            }
            _ => unreachable!(),
        }
        r.action(actor, Action::Property { key: key.into(), expected: json!(0), value: json!(1) })
    }

    #[test]
    fn duplicate_profile_does_not_restore_the_owners_gear_on_join() {
        let mut r = room(1);
        keepsake(&mut r, 1, HOUR_GEAR_KEY).unwrap();
        r.leave(1).unwrap();
        r.join_fixture(2, "guest-1".into()).unwrap();
        r.join_fixture(3, "  guest-1 ".into()).unwrap();
        assert_eq!(row(&r, 2)["brass_gear"], true);
        assert!(row(&r, 3).get("brass_gear").is_none());
    }

    #[test]
    fn duplicate_profile_does_not_receive_gear_on_refresh() {
        let mut r = room(1);
        r.join_fixture(2, " guest-1 ".into()).unwrap();
        keepsake(&mut r, 1, HOUR_GEAR_KEY).unwrap();
        r.tick = crate::ticks(1.);
        r.hour_tick();
        assert_eq!(row(&r, 1)["brass_gear"], true);
        assert!(row(&r, 2).get("brass_gear").is_none());
    }

    #[test]
    fn duplicate_profile_has_no_personal_light_even_when_the_owner_leaves() {
        let mut r = room(1);
        keepsake(&mut r, 1, MOON_TOUCH_KEY).unwrap();
        let spot = r.activities.tree[0].spot;
        r.join_fixture(2, "guest-1 ".into()).unwrap();
        r.leave(1).unwrap();
        stand(&mut r, 2, BY_TREE);
        assert!(row(&r, 2).get("moon_light").is_none());
        r.join_fixture(3, "guest-1".into()).unwrap();
        stand(&mut r, 3, BY_TREE);
        assert_eq!(row(&r, 3)["moon_light"], spot);
    }

    #[test]
    fn duplicate_profile_cannot_supply_the_owners_light() {
        let mut r = room(1);
        r.join_fixture(2, "guest-1".into()).unwrap();
        let touch = keepsake(&mut r, 2, MOON_TOUCH_KEY);
        assert!(r.activities.tree.is_empty());
        assert!(touch.is_err());
        assert_eq!(row(&r, 1)["finery_progress"][0], 0);
        keepsake(&mut r, 1, MOON_TOUCH_KEY).unwrap();
        assert_eq!(row(&r, 1)["finery_progress"][0], 1);
    }

    #[test]
    fn duplicate_profile_cannot_supply_the_owners_gear() {
        let mut r = room(1);
        keepsake(&mut r, 1, MOON_TOUCH_KEY).unwrap();
        r.join_fixture(2, "guest-1".into()).unwrap();
        let take = keepsake(&mut r, 2, HOUR_GEAR_KEY);
        assert!(r.activities.gears.is_empty());
        assert!(take.is_err());
        assert!(!r.players[&2].brass_gear);
        assert_eq!(row(&r, 1)["finery_progress"][0], 1);
        keepsake(&mut r, 1, HOUR_GEAR_KEY).unwrap();
        assert_eq!(row(&r, 1)["finery_progress"][0], 3);
        assert_eq!(r.players[&1].finery_own, 1);
        assert_eq!(r.players[&2].finery_own, 0);
    }

    #[test]
    fn a_returning_gear_owner_can_get_up_inside_the_workshop() {
        let mut r = room(1);
        stand(&mut r, 1, Vector::new(4.5, -26.15, 49.));
        hour(&mut r, &[(1, 361.)]);
        stand(&mut r, 1, Vector::new(11.5, -26.15, 55.5));
        r.players.get_mut(&1).unwrap().tumble = Some(Tumble {
            sprint_dive: false, still: 0., rest: Vector::ZERO, upright: true, look: 0.,
        });
        r.tick += HOUR_EVERY - r.tick % HOUR_EVERY;
        r.hour_tick();
        assert_ne!(r.hour.walks[&1].entered, 0);
        assert_eq!(r.hour.arrivals, 0);
        assert!(r.activities.finery[0].is_none());
        r.players.get_mut(&1).unwrap().tumble = None;
        seconds(&mut r, 0.3);
        assert_eq!(r.hour.arrivals, 1);
        assert_eq!(row(&r, 1)["finery"], 1);
    }

    #[test]
    fn the_first_qualified_workshop_guest_keeps_the_suit() {
        let mut r = room(3);
        assert_eq!(wear(&mut r, 1).unwrap_err(), "invalid_costume");
        assert!(row(&r, 1).get("finery").is_none());
        for a in 1..=3 {
            stand(&mut r, a, Vector::new(4.5, -26.15, 48. + a as f32));
        }
        // Both on the same tick: the one whose third lap ended first, though the other stands further in.
        hour(&mut r, &[(1, 361.), (2, 413.)]);
        stand(&mut r, 1, Vector::new(14.2, -26.15, 55.5));
        stand(&mut r, 2, Vector::new(11.5, -26.15, 55.5));
        seconds(&mut r, 0.3);
        assert_eq!(row(&r, 2)["finery"], 1);
        assert!(row(&r, 1).get("finery").is_none() && row(&r, 3).get("finery").is_none());
        assert_eq!(r.snapshot()["properties"][FINERY_KEY][0], 1);
        // Not from across the room, not by somebody else.
        assert_eq!(ask(&mut r, 2, 1).unwrap_err(), "out_of_reach");
        stand(&mut r, 1, Vector::new(15., -26.15, 54.2));
        assert_eq!(ask(&mut r, 1, 1).unwrap_err(), "out_of_reach");
        assert_eq!(wear(&mut r, 2).unwrap_err(), "invalid_costume");
        stand(&mut r, 1, Vector::new(12., -26.15, 57.));
        stand(&mut r, 2, Vector::new(15., -26.15, 54.2));
        ask(&mut r, 2, 1).unwrap();
        let now = row(&r, 2);
        assert_eq!((now["finery"].as_i64(), now["costume"].as_i64()), (Some(2), Some(FINERY_COVERS[0] as i64)));
        assert_eq!(r.snapshot()["properties"][FINERY_KEY][0], 2);
        assert_ne!(r.snapshot()["properties"][FINERY_KEY][1], 0);
        for a in [1, 3] {
            assert_eq!(wear(&mut r, a).unwrap_err(), "invalid_costume");
            ask(&mut r, a, 2).unwrap();
            assert!(row(&r, a).get("finery").is_none());
        }
        // Off, on, and the ordinary costume a client says every second does not take it off.
        r.action(2, Action::Costume { preset: 7 }).unwrap();
        assert_eq!(row(&r, 2)["finery"], 2);
        ask(&mut r, 2, 0).unwrap();
        r.action(2, Action::Costume { preset: 7 }).unwrap();
        assert_eq!((row(&r, 2)["finery"].as_i64(), row(&r, 2)["costume"].as_i64()), (Some(1), Some(7)));
        wear(&mut r, 2).unwrap();
        // A lost line, then a restart: still theirs, and on again when their client asks.
        r.leave(2).unwrap();
        r.join_fixture(9, "guest-2".into()).unwrap();
        seconds(&mut r, 1.1);
        assert_eq!(row(&r, 9)["finery"], 1);
        ask(&mut r, 9, 2).unwrap();
        assert_eq!(row(&r, 9)["finery"], 2);
        let kept: crate::activities::EstateSave = serde_json::from_value(serde_json::to_value(r.estate()).unwrap()).unwrap();
        let mut later = room(4);
        later.activities.set_estate(kept);
        seconds(&mut later, 1.1);
        assert_eq!(row(&later, 2)["finery"], 1);
        assert_eq!(wear(&mut later, 4).unwrap_err(), "invalid_costume");
        // Let go by hand: free for the next.
        assert!(later.finery_release(0) && !later.finery_release(0));
        assert_eq!(row(&later, 2)["finery"], 0);
        assert_eq!(wear(&mut later, 2).unwrap_err(), "invalid_costume");
        assert_eq!(later.finery_status()["claimed"], false);
    }

    #[test]
    fn left_standing_it_goes_with_its_owner_and_an_unclaimed_one_is_not_saved() {
        let mut r = room(1);
        assert!(serde_json::to_value(r.estate()).unwrap().get("finery").is_none());
        stand(&mut r, 1, Vector::new(4.5, -26.15, 50.));
        ask(&mut r, 1, 2).unwrap();
        hour(&mut r, &[(1, 413.)]);
        stand(&mut r, 1, Vector::new(11.5, -26.15, 55.5));
        seconds(&mut r, 0.3);
        assert_eq!(r.finery_status()["taken"], false);
        seconds(&mut r, 141.);
        assert_eq!(r.finery_status()["taken"], true);
        assert_eq!(row(&r, 1)["finery"], 2);
        let f: Finery = serde_json::from_value(json!({"who":1,"at":2})).unwrap();
        assert!(!f.taken && !f.on);
    }

    #[test]
    fn a_finder_with_an_older_client_is_not_shut_into_it() {
        let mut r = room(1);
        stand(&mut r, 1, Vector::new(4.5, -26.15, 50.));
        hour(&mut r, &[(1, 413.)]);
        stand(&mut r, 1, Vector::new(11.5, -26.15, 55.5));
        seconds(&mut r, 141.);
        assert_eq!((r.finery_status()["taken"].as_bool(), row(&r, 1)["finery"].as_i64()), (Some(true), Some(1)));
        r.action(1, Action::Costume { preset: 9 }).unwrap();
        assert_eq!(row(&r, 1)["costume"], 9);
        // The same person with a newer one: on at once.
        r.leave(1).unwrap();
        r.join_fixture(2, "guest-1".into()).unwrap();
        seconds(&mut r, 1.1);
        ask(&mut r, 2, 2).unwrap();
        assert_eq!(row(&r, 2)["finery"], 2);
    }
}

#[cfg(test)]
mod fineries_tests {
    use super::*;
    use crate::activities::{EstateSave, Finery};

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("kin".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn stands(r: &Room) -> Value {
        r.snapshot()["properties"][FINERIES_KEY].clone()
    }
    fn ask(r: &mut Room, actor: i32, v: i64) -> Result<()> {
        r.action(actor, Action::Property { key: FINERIES_KEY.into(), expected: Value::Null, value: json!(v) })
    }
    fn press(r: &mut Room, actor: i32, direction: [f32; 2], crouch: bool) {
        let input = |r: &Room| Input { seq: r.tick as u32 + 1, direction, crouch, ..Default::default() };
        let now = input(r);
        if r.input(actor, now).is_err() {
            r.step(); // one word a tick
            let now = input(r);
            r.input(actor, now).unwrap();
        }
    }
    /// In by the place's own way, everybody on the same tick.
    fn come(r: &mut Room, kind: usize, who: &[i32]) {
        match kind {
            1 => {
                for (i, a) in who.iter().enumerate() {
                    let t = 0.7 * i as f32;
                    let to = r.map.point(GLASS_GLOBE) + Vector::new(1.8 * t.sin(), 0.95, 1.8 * t.cos());
                    r.warp(*a, to, None);
                }
                r.activities.wind_for_test(r.tick);
                wait(r, 11.);
                for a in who {
                    r.action(*a, Action::Property { key: GLASS_ENTER.into(), expected: Value::Null, value: json!(1) }).unwrap();
                }
            }
            2 => {
                for (i, a) in who.iter().enumerate() {
                    let to = water_out(r.map.point(WATER_AT), Vector::new(0.8 * i as f32 - 0.4, -1.0, 0.2));
                    r.warp(*a, to, None);
                }
                for _ in 0..crate::ticks(1.) {
                    for a in who {
                        press(r, *a, [0., 0.], true);
                    }
                    r.step();
                }
                for a in who {
                    r.action(*a, Action::Property { key: WATER_ENTER.into(), expected: Value::Null, value: json!(1) }).unwrap();
                    press(r, *a, [0., 0.], false);
                }
            }
            _ => {
                // The last of the road before the hall (road_tests walk the whole of it).
                let road = &road_plan().road;
                for (i, a) in who.iter().enumerate() {
                    let [x, y, z, _] = road[road.len() - 14 - 8 * i];
                    let to = r.map.point([x, y, z]) + Vector::Y * 0.9;
                    r.warp(*a, to, None);
                    let p = r.players.get_mut(a).unwrap();
                    p.set_doorway(&mut r.physics, true);
                    (p.high, p.aloft_now) = (true, true);
                    r.physics.colliders[p.collider].set_collision_groups(p.walk_groups());
                }
            }
        }
        wait(r, 0.5);
        for a in who {
            assert_eq!(r.finery_place(*a).map(|p| p.0), Some(kind));
        }
    }
    fn go(r: &mut Room, actor: i32, to: [f32; 2]) {
        for _ in 0..crate::ticks(16.) {
            let Some((_, q)) = r.finery_place(actor) else { panic!("out") };
            let d = [to[0] - q.x, to[1] - q.z];
            let far = d[0].hypot(d[1]);
            if far < 0.45 {
                press(r, actor, [0., 0.], false);
                return;
            }
            press(r, actor, [d[0] / far.max(1.), d[1] / far.max(1.)], false);
            r.step();
        }
        panic!("stuck on the way to {to:?} at {:?}", r.finery_place(actor));
    }
    /// Before the stand, by the way there is.
    fn way(kind: usize) -> [[f32; 2]; 2] {
        [[[0.; 2]; 2], [[2.2, 7.6], [3.4, 6.9]], [[3.0, -5.0], [3.1, -6.6]], [[0., 0.], [4.4, -3.7]]][kind]
    }
    fn walk_to_stand(r: &mut Room, kind: usize, actor: i32) {
        come(r, kind, &[actor]);
        if kind == 1 {
            go(r, actor, [2., 11.]);
        }
        for to in way(kind) {
            go(r, actor, to);
        }
        wait(r, 1.3);
    }
    // Supply the puzzle result, not the costume. The walker, room tick,
    // competition for the stand and wardrobe actions all run normally.
    fn finish_for(r: &mut Room, kind: usize, actor: i32) {
        let who = r.finery_person(actor).unwrap();
        let now = r.tick.max(1);
        match kind {
            1 => {
                r.finery_quests.glass = Some(who);
                r.glass.finale = now;
            }
            2 => {
                r.finery_quests.water.insert(who, 0b101);
                r.water.finale = now;
            }
            3 => {
                r.finery_quests.high.insert(who, 0b110);
                r.road.finale = now;
            }
            _ => panic!("unexpected stand {kind}"),
        }
    }
    fn visit(r: &mut Room, kind: usize, actor: i32) {
        walk_to_stand(r, kind, actor);
        finish_for(r, kind, actor);
        wait(r, 0.3);
    }
    fn again(r: &Room, guests: i32) -> Room {
        let kept: EstateSave = serde_json::from_value(serde_json::to_value(r.estate()).unwrap()).unwrap();
        let mut later = room(guests);
        later.activities.set_estate(kept);
        wait(&mut later, 1.1);
        later
    }

    #[test]
    fn each_stand_belongs_to_the_first_qualified_walker() {
        // (The film gives its own only at its end: silent_film.rs.)
        for kind in 1..4 {
            let mut r = room(3);
            let op = 10 * kind as i64;
            assert_eq!(stands(&r), json!([0, 0, 0, 0, 0, 0]));
            come(&mut r, kind, &[1]);
            finish_for(&mut r, kind, 1);
            wait(&mut r, 3.);
            // Even a contributor cannot win by waiting at the entrance.
            assert!(r.finery_quest_ready(1, kind));
            assert!(r.finery_here[&1].walked < FINERY_WALK);
            assert_eq!(stands(&r)[kind - 1], 0, "{kind}");
            visit(&mut r, kind, 1);
            assert_eq!(stands(&r)[kind - 1], 1, "{kind} {:?}", r.finery_place(1));
            assert_eq!(row(&r, 1)["fineries"], 1 << (kind - 1));
            assert!(row(&r, 1).get("finery").is_none() && row(&r, 2).get("fineries").is_none());
            visit(&mut r, kind, 2);
            assert_eq!(ask(&mut r, 2, op + 1).unwrap_err(), "out_of_reach");
            assert_eq!(ask(&mut r, 2, op + 3).unwrap_err(), "invalid_costume");
            assert_eq!(ask(&mut r, 1, op + 3).unwrap_err(), "invalid_costume"); // it still stands
            assert!(r.finery_near(1, kind), "{kind} {:?}", r.finery_place(1));
            ask(&mut r, 1, op + 1).unwrap();
            assert_eq!((stands(&r)[kind - 1].as_i64(), row(&r, 1)["fineries"].as_i64()), (Some(2), Some(1 << (kind - 1) | (kind as i64) << 4)));
            assert_eq!(row(&r, 1)["costume"], FINERY_COVERS[kind]);
            assert_eq!(r.action(2, Action::Costume { preset: FINERY_PRESETS[kind] }).unwrap_err(), "invalid_costume");
            // What a client says of its ordinary costume every second does not take it off; asking does.
            r.action(1, Action::Costume { preset: 7 }).unwrap();
            assert_eq!(row(&r, 1)["costume"], FINERY_COVERS[kind]);
            ask(&mut r, 1, op).unwrap();
            r.action(1, Action::Costume { preset: 9 }).unwrap();
            assert_eq!((row(&r, 1)["fineries"].as_i64(), row(&r, 1)["costume"].as_i64()), (Some(1 << (kind - 1)), Some(9)));
            r.action(1, Action::Costume { preset: FINERY_PRESETS[kind] }).unwrap();
            // A lost line and a restart: still theirs, on again when their client asks.
            r.leave(1).unwrap();
            r.join_fixture(9, "guest-1".into()).unwrap();
            wait(&mut r, 1.1);
            assert_eq!(row(&r, 9)["fineries"], 1 << (kind - 1));
            ask(&mut r, 9, 2).unwrap();
            assert_eq!(row(&r, 9)["fineries"], 1 << (kind - 1) | kind << 4);
            let mut later = again(&r, 2);
            assert_eq!((row(&later, 1)["fineries"].as_i64(), stands(&later)[kind - 1].as_i64()), (Some(1 << (kind - 1)), Some(2)));
            ask(&mut later, 1, 2).unwrap();
            assert_eq!(row(&later, 1)["fineries"], 1 << (kind - 1) | kind << 4);
            // A whole reset keeps it too.
            let mut fresh = room(2);
            fresh.finery_carry(&later);
            wait(&mut fresh, 1.1);
            assert_eq!(row(&fresh, 1)["fineries"], 1 << (kind - 1));
            assert!(fresh.finery_release(kind) && !fresh.finery_release(kind));
            assert_eq!((stands(&fresh)[kind - 1].as_i64(), row(&fresh, 1)["fineries"].as_i64()), (Some(0), Some(0)));
        }
    }

    #[test]
    fn walking_and_waiting_during_anothers_finale_is_not_a_contribution() {
        for kind in 1..=3 {
            let mut r = room(2);
            walk_to_stand(&mut r, kind, 1);
            let visitor = r.finery_here[&1];
            assert!(visitor.walked >= FINERY_WALK && visitor.stood >= FINERY_STOOD, "stand {kind}");
            assert_eq!(stands(&r)[kind - 1], 0);
            finish_for(&mut r, kind, 2);
            wait(&mut r, 1.3);
            assert_eq!(stands(&r)[kind - 1], 0, "a spectator at stand {kind}");
            assert!(!r.finery_quest_ready(1, kind));
            if kind != 1 {
                let who = r.finery_person(1).unwrap();
                let marks = if kind == 2 { &mut r.finery_quests.water } else { &mut r.finery_quests.high };
                marks.insert(who, 0b10);
                wait(&mut r, 1.3);
                assert_eq!(stands(&r)[kind - 1], 0, "only one mark at stand {kind}");
                assert!(!r.finery_quest_ready(1, kind));
            }
            assert!(row(&r, 1).get("fineries").is_none());
            assert_eq!(ask(&mut r, 1, 10 * kind as i64 + 1).unwrap_err(), "out_of_reach");
        }
    }

    #[test]
    fn a_contributor_in_the_shallows_need_not_return_to_the_bank() {
        let mut r = room(1);
        come(&mut r, 2, &[1]);
        go(&mut r, 1, way(2)[0]);
        wait(&mut r, 1.3);
        let q = r.finery_place(1).unwrap().1;
        assert!(q.x.hypot(q.z) < 6.4 && r.finery_here[&1].walked >= FINERY_WALK);
        assert_eq!(stands(&r)[1], 0);
        finish_for(&mut r, 2, 1);
        wait(&mut r, 0.3);
        assert_eq!(stands(&r)[1], 1);
        assert_eq!(r.players[&1].finery_own, 1 << 2);
    }

    #[test]
    fn nobody_gets_a_second_one_and_it_waits_for_the_next() {
        let mut r = room(3);
        visit(&mut r, 1, 1);
        assert_eq!(stands(&r), json!([1, 0, 0, 0, 0, 0]));
        // Straight on to the other places: the first goes with them, nothing else is claimed.
        for kind in [2, 3] {
            visit(&mut r, kind, 1);
            assert_eq!(stands(&r), json!([2, 0, 0, 0, 0, 0]));
        }
        r.finery_arrived(1, 0);
        assert!(r.activities.finery[0].is_none());
        assert_eq!(row(&r, 1)["fineries"].as_i64().unwrap() & 15, 1);
        // Somebody with none, while the other still stands there.
        visit(&mut r, 2, 2);
        assert_eq!(stands(&r), json!([2, 1, 0, 0, 0, 0]));
        // An owner of the oldest one is passed by in the same way.
        r.finery_arrived(3, 0);
        assert!(r.activities.finery[0].is_some());
        visit(&mut r, 3, 3);
        assert_eq!(stands(&r)[2], 0);
        assert_eq!(row(&r, 3)["finery"], 1);
        // After a restart as well.
        let mut later = again(&r, 4);
        visit(&mut later, 3, 1);
        assert_eq!(stands(&later)[2], 0);
        visit(&mut later, 3, 4);
        assert_eq!(stands(&later)[2], 1);
    }

    #[test]
    fn four_simultaneous_visits_keep_the_three_contributors_and_the_film_guest_separate() {
        let mut r = room(5);
        r.activities.film = 15;
        for kind in 1..=3 {
            come(&mut r, kind, &[kind as i32]);
        }
        r.warp(4, r.map.point(r.film_foot()) + Vector::Y * 0.95, None);
        r.action(4, Action::Property { key: FILM_ENTER.into(), expected: Value::Null, value: json!(1) }).unwrap();
        wait(&mut r, 0.5);
        assert_eq!(r.glass_inside(), [1]);
        assert_eq!(r.water_inside(), [2]);
        assert_eq!(r.film_inside(), [4]);
        for a in 1..=4 {
            assert_eq!(r.finery_here[&a].kind, a as usize);
            assert!(r.players[&a].in_doorway());
        }
        assert!(!r.finery_here.contains_key(&5));
        go(&mut r, 1, [2., 11.]);
        for kind in 1..=3 {
            for to in way(kind) {
                go(&mut r, kind as i32, to);
            }
        }
        assert_eq!(stands(&r), json!([0, 0, 0, 0, 0, 0]));
        for kind in 1..=3 {
            finish_for(&mut r, kind, kind as i32);
        }
        wait(&mut r, 1.3);
        assert_eq!(stands(&r), json!([1, 1, 1, 0, 0, 0]));
        for a in 1..=3 {
            assert_eq!(r.players[&a].finery_own, 1 << a);
            let other = (a % 3 + 1) as i64;
            assert!(ask(&mut r, a, other * 10 + 1).is_err());
        }
        r.leave(2).unwrap();
        r.join_fixture(2, "new arrival".into()).unwrap();
        assert!(!r.finery_here.contains_key(&2));
        assert_eq!(r.players[&2].finery_own, 0);
        assert_eq!(r.finery_here.len(), 3);
        assert_eq!(r.film_inside(), [4]);
    }

    #[test]
    fn two_on_the_same_tick_and_the_one_who_has_one_steps_aside() {
        // Walking side by side: one of them, the same each time.
        for owner in [false, true] {
            let mut r = room(2);
            if owner {
                r.finery_arrived(1, 0);
            }
            come(&mut r, 3, &[1, 2]);
            let ready = |k: u64| FineryGuest { kind: 3, since: k, last: Vector::ZERO, walked: 9., stood: 99, done: false };
            for (a, to) in [(1, [1.5, 0.]), (2, [-1.5, 0.])] {
                go(&mut r, a, to);
            }
            assert!(r.activities.finery[3].is_none());
            for actor in [1, 2] {
                finish_for(&mut r, 3, actor);
            }
            (r.finery_here.insert(1, ready(5)), r.finery_here.insert(2, ready(5))).0.unwrap();
            for a in [1, 2] {
                r.finery_here.get_mut(&a).unwrap().last = r.finery_place(a).unwrap().1;
            }
            r.finery_walks();
            let winner = if owner { 2 } else { 1 };
            assert_eq!(r.activities.finery[3].as_ref().map(|f| f.who), r.finery_person(winner));
            // Who came in first goes before who has walked further.
            if !owner {
                r.finery_release(3);
                (r.finery_here.insert(1, ready(7)), r.finery_here.insert(2, ready(6))).0.unwrap();
                for a in [1, 2] {
                    r.finery_here.get_mut(&a).unwrap().last = r.finery_place(a).unwrap().1;
                }
                r.finery_walks();
                assert_eq!(r.activities.finery[3].as_ref().map(|f| f.who), r.finery_person(2));
            }
        }
    }

    #[test]
    fn carried_thrown_or_in_a_game_is_no_arrival() {
        let mut r = room(2);
        // Round and round on the small train, set down by nobody.
        come(&mut r, 1, &[1]);
        r.finery_here.get_mut(&1).unwrap().walked = 9.;
        finish_for(&mut r, 1, 1);
        r.activities.glass_riders.insert(1, 0);
        wait(&mut r, 5.);
        assert_eq!(stands(&r)[0], 0);
        r.activities.glass_riders.clear();
        // Moved off by the host in the middle of it: what was walked is forgotten.
        let to = r.map.point([0., 1., 8.]);
        r.warp(1, to, None);
        wait(&mut r, 0.3);
        assert!(r.finery_here.is_empty());
        // Put on the bank or in the hall without the place's own way in there is no flag, so no place either.
        let to = r.map.point([33.2, 39., -53.4]);
        r.warp(2, to, None);
        wait(&mut r, 0.2);
        assert!(r.finery_place(2).is_none());
        // The jetty, shallows and bank all count once underneath the ice.
        assert!(Room::finery_there(2, Vector::new(0., 0.33, 7.)) && Room::finery_there(2, Vector::new(3., 0., -4.)));
        assert!(Room::finery_there(2, Vector::new(3.1, 0.38, -6.8)) && Room::finery_there(2, Vector::new(2., 0.3, 8.)));
    }

    #[test]
    fn left_on_its_stand_it_goes_with_them_and_waits_for_a_newer_client() {
        let mut r = room(1);
        visit(&mut r, 2, 1);
        assert_eq!(stands(&r)[1], 1);
        r.leave(1).unwrap();
        wait(&mut r, 1.2);
        assert_eq!(stands(&r)[1], 1);
        r.join_fixture(2, "guest-1".into()).unwrap();
        wait(&mut r, 1.2);
        // Their client has never spoken of it: theirs, but not on.
        assert_eq!((stands(&r)[1].as_i64(), row(&r, 2)["fineries"].as_i64()), (Some(2), Some(2)));
        r.action(2, Action::Costume { preset: 9 }).unwrap();
        assert_eq!(row(&r, 2)["costume"], 9);
        // (Speaking of the first one says nothing about the later ones.)
        r.action(2, Action::Property { key: FINERY_KEY.into(), expected: Value::Null, value: json!(2) }).unwrap();
        assert_eq!(row(&r, 2)["fineries"], 2);
        ask(&mut r, 2, 2).unwrap();
        assert_eq!(row(&r, 2)["fineries"], 2 | 2 << 4);
    }

    #[test]
    fn four_guests_restore_only_their_own_outfit_on_the_first_request() {
        let mut r = room(4);
        for (kind, actor) in [(0, 1), (2, 2), (4, 3)] {
            r.finery_arrived(actor, kind);
            r.finery_take(actor, kind);
        }
        ask(&mut r, 3, 2).unwrap();
        ask(&mut r, 3, 40).unwrap(); // Off when they left.
        for actor in 1..=3 {
            r.leave(actor).unwrap();
        }
        // Both generations of clients ask once per visit, often before the next server tick.
        for (actor, name) in [(2, "guest-1"), (3, "guest-2"), (1, "guest-3")] {
            r.join_fixture(actor, name.into()).unwrap();
            r.finery_ask(actor, 2).unwrap();
            ask(&mut r, actor, 2).unwrap();
        }
        assert_eq!(row(&r, 2)["finery"], 2);
        assert_eq!(row(&r, 3)["fineries"], 2 | 2 << 4);
        assert_eq!(row(&r, 1)["fineries"], 8);
        assert!(row(&r, 4).get("fineries").is_none());
        wait(&mut r, 1.2);
        assert_eq!(r.players[&3].finery_worn(), Some(2));
        assert!(ask(&mut r, 1, 23).is_err());
    }

    #[test]
    fn old_worlds_and_several_for_one_person_are_kept_as_they_are() {
        // A world from before them: its owner stays, the others are free, and nothing new is written until there is something.
        let who = |r: &Room, a: i32| r.finery_person(a).unwrap();
        let r = room(2);
        let mut old = serde_json::to_value(r.estate()).unwrap();
        assert!(old.get("finery").is_none() && old.get("fineries").is_none());
        old["finery"] = json!({"who": who(&r, 1), "at": 5, "taken": true, "on": true});
        let mut r = room(2);
        r.activities.set_estate(serde_json::from_value(old.clone()).unwrap());
        wait(&mut r, 1.1);
        assert_eq!((row(&r, 1)["finery"].as_i64(), stands(&r)), (Some(1), json!([0, 0, 0, 0, 0, 0])));
        let same = serde_json::to_value(r.estate()).unwrap();
        assert_eq!((&same["finery"], same.get("fineries")), (&old["finery"], None));
        // Three with one person, by some accident: all stay theirs, one at a time is on.
        let f = |a: i32| Some(Finery { who: who(&r, a), at: 1, taken: true, on: false });
        let several = [f(1), None, f(1), f(1), None, None, None];
        r.activities.finery = several.clone();
        let mut r = again(&r, 2);
        assert_eq!(r.activities.finery, several);
        assert_eq!((row(&r, 1)["finery"].as_i64(), row(&r, 1)["fineries"].as_i64()), (Some(1), Some(0b110)));
        ask(&mut r, 1, 23).unwrap();
        r.action(1, Action::Costume { preset: FINERY_PRESET }).unwrap();
        assert_eq!((row(&r, 1)["finery"].as_i64(), row(&r, 1)["fineries"].as_i64()), (Some(2), Some(0b110)));
        ask(&mut r, 1, 33).unwrap();
        assert_eq!((row(&r, 1)["finery"].as_i64(), row(&r, 1)["fineries"].as_i64()), (Some(1), Some(0b110 | 3 << 4)));
        assert_eq!(r.activities.finery.iter().flatten().filter(|f| f.on).count(), 1);
        // Nonsense is refused.
        for v in [-1, 1, 3, 11, 41, 99, 1 << 40] {
            assert!(ask(&mut r, 1, v).is_err(), "{v}");
        }
    }
}
