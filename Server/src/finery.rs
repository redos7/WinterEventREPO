// (2.35) A thing there is one of. Mod/Finery.cs draws it.
//
// The world decides whose it is, once, and keeps that for good beside the tree's lights: a hash of the person, never a name.
// Only that person's own row speaks of it (`finery`: 1 theirs, 2 on). Asked for by anybody else it is a costume that does not
// exist. Older clients see the wearer in COVER.
pub const FINERY_KEY: &str = "StarlightCabaret.finery";
pub(crate) const FINERY_PRESET: u8 = 44;
const FINERY_COVER: u8 = 5;
/// Where it stands, from the well's lip.
const FINERY_AT: Vector = Vector::new(15.7, -26., 53.);
const FINERY_REACH: f32 = 2.6;

impl Room {
    /// Somebody has come in on their own feet. The first of all to do so has it from now on.
    fn finery_arrived(&mut self, actor: i32) {
        if self.activities.finery.is_some() {
            return;
        }
        let Some(p) = self.players.get(&actor) else { return };
        let at = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        self.activities.finery = Some(crate::activities::Finery { who: crate::activities::TreeLight::person(&self.room, &p.name), at, taken: false, on: false });
        eprintln!("finery: claimed");
        self.finery_known();
        self.revision += 1;
    }
    /// Whose it is, looked up again: names come and go, and it can be let go from the server's own machine.
    fn finery_known(&mut self) {
        let owner = self.activities.finery.as_ref().map(|f| f.who);
        for p in self.players.values_mut() {
            let mine = owner.is_some_and(|who| who == crate::activities::TreeLight::person(&self.room, &p.name));
            if mine != p.finery_own {
                (p.finery_own, p.finery_told) = (mine, p.finery_told || mine);
                p.finery_on &= mine;
                self.revision += 1;
            }
        }
    }
    fn finery_tick(&mut self) {
        if self.tick % crate::ticks(1.) != 0 || self.library_door.is_none() {
            return;
        }
        self.finery_known();
        // Left standing when the hour ran out, or the line was lost: it goes with them all the same.
        if self.activities.finery.as_ref().is_some_and(|f| !f.taken) {
            let left = self.players.iter().find(|(_, p)| p.finery_own && !p.hour_open).map(|(a, _)| *a);
            if let Some(actor) = left {
                self.finery_take(actor);
            }
        }
    }
    fn finery_take(&mut self, actor: i32) {
        let knows = self.players.get(&actor).is_some_and(|p| p.finery_knows);
        if let Some(f) = self.activities.finery.as_mut() {
            (f.taken, f.on) = (true, true);
        }
        // An older client could not take it off again: it waits for them until they come with a newer one.
        if let Some(p) = self.players.get_mut(&actor).filter(|_| knows) {
            (p.finery_on, p.costume) = (true, FINERY_COVER);
        }
        self.finery_bell = self.tick.max(1);
        self.revision += 1;
    }
    /// 1 take it from its stand, 2 on again if it was on when they left, 0 off.
    fn finery_ask(&mut self, actor: i32, what: i64) -> Result<()> {
        let door = self.library_door.ok_or("unsupported_property")?;
        self.players.get_mut(&actor).ok_or("not_joined")?.finery_knows = true;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let kept = self.activities.finery.as_ref().map(|f| (f.taken, f.on));
        match (what, kept) {
            (1, Some((false, _))) if p.finery_own => {
                let q = self.physics.bodies[p.body].translation() - well_origin(door);
                if !p.in_doorway() || !p.hour_open || p.tumble.is_some() || !in_workshop(q) || q.distance(FINERY_AT) > FINERY_REACH {
                    return Err("out_of_reach".into());
                }
                self.finery_take(actor);
                Ok(())
            }
            (2, Some((true, true))) if p.finery_own => self.finery_wear(actor, true),
            (2, _) => Ok(()),
            (0, _) if p.finery_on => self.finery_wear(actor, false),
            (0, _) => Ok(()),
            _ => Err("out_of_reach".into()),
        }
    }
    fn finery_wear(&mut self, actor: i32, on: bool) -> Result<()> {
        let taken = self.activities.finery.as_ref().is_some_and(|f| f.taken);
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        if !p.finery_own || !taken {
            return Err("invalid_costume".into());
        }
        if p.finery_on != on {
            p.finery_on = on;
            if on {
                p.costume = FINERY_COVER;
            }
            if let Some(f) = self.activities.finery.as_mut() {
                f.on = on;
            }
            self.revision += 1;
        }
        Ok(())
    }
    fn finery_put(&self, state: &mut Value) {
        if self.library_door.is_none() {
            return;
        }
        let stands = match &self.activities.finery {
            None => 0,
            Some(f) if !f.taken => 1,
            _ => 2,
        };
        let bell = if self.finery_bell == 0 { 0 } else { crate::activities::Activities::clock(self.finery_bell) };
        state["implemented"].as_array_mut().unwrap().push(json!("finery"));
        state["properties"][FINERY_KEY] = json!([stands, bell]);
    }
    fn finery_row(&self, p: &Player, row: &mut Value) {
        if p.finery_told {
            row["finery"] = json!(p.finery_own as u8 + p.finery_on as u8);
        }
    }
    /// From the server's own machine only (engine.rs, main.rs). True when there was something to let go.
    pub fn finery_release(&mut self) -> bool {
        let had = self.activities.finery.take().is_some();
        self.finery_bell = 0;
        self.finery_known();
        self.revision += had as u64;
        had
    }
    /// It outlives a whole reset too.
    pub fn finery_carry(&mut self, old: &Room) {
        self.activities.finery = old.activities.finery.clone();
    }
    pub fn finery_status(&self) -> Value {
        let f = self.activities.finery.as_ref();
        json!({"claimed": f.is_some(), "at": f.map(|f| f.at), "taken": f.is_some_and(|f| f.taken)})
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
            r.join(a, format!("guest-{a}")).unwrap();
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
            r.hour.walks.insert(actor, HourWalk { struck: now, laps: 3, lead, told: true, ..Default::default() });
        }
        seconds(r, 13.7);
    }

    #[test]
    fn the_first_to_arrive_has_it_and_nobody_else_ever() {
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
        assert_eq!((now["finery"].as_i64(), now["costume"].as_i64()), (Some(2), Some(FINERY_COVER as i64)));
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
        r.join(9, "guest-2".into()).unwrap();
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
        assert!(later.finery_release() && !later.finery_release());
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
        r.join(2, "guest-1".into()).unwrap();
        seconds(&mut r, 1.1);
        ask(&mut r, 2, 2).unwrap();
        assert_eq!(row(&r, 2)["finery"], 2);
    }
}
