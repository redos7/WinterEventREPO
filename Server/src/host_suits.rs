// (2.36) Four more costumes of the host's (Mod/HostSuits.cs draws them). Whoever is the host may have any of them on.
//
// `costume` stays an ordinary costume of the host's, the cover, for clients that know nothing of these; `host_suit` on the
// same row says which of the four it stands for. It counts only while the cover is on: with the role the cover goes, and
// anything else that is put on takes the place of both.
const HOST_SUIT_FIRST: u8 = 54; // 53 is kept for a costume that comes from elsewhere
const HOST_SUIT_COVERS: [u8; 4] = [19, 18, 25, 28];

fn host_suit_of(preset: u8) -> Option<u8> {
    preset.checked_sub(HOST_SUIT_FIRST).filter(|k| (*k as usize) < HOST_SUIT_COVERS.len()).map(|k| k + 1)
}

impl Player {
    /// 0 none, 1 the angel, 2 the demon, 3 the king, 4 the lady.
    fn host_suit_on(&self) -> u8 {
        let k = self.host_suit;
        if k > 0 && self.finery_on == 0 && self.role.kind == StageRole::Host && self.costume == HOST_SUIT_COVERS[k as usize - 1] { k } else { 0 }
    }
}

impl Room {
    fn host_suit_wear(&mut self, actor: i32, suit: u8) -> Result<()> {
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        let cover = HOST_SUIT_COVERS[suit as usize - 1];
        if !costume_allowed(cover, p.role.kind) {
            return Err("costume_role_required".into());
        }
        if p.finery_on == 0 && p.host_suit_on() != suit {
            (p.costume, p.host_suit, p.host_suit_told) = (cover, suit, true);
            self.revision += 1;
        }
        Ok(())
    }
    /// Said of whoever has ever had one on: a patch does not take a key away.
    fn host_suit_row(p: &Player, row: &mut Value) {
        if p.host_suit_told {
            row["host_suit"] = json!(p.host_suit_on());
        }
    }
}

#[cfg(test)]
mod host_suit_tests {
    use super::*;

    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("suits".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=3 {
            r.join(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn row(r: &Room, actor: i32) -> Value {
        r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).unwrap().clone()
    }
    fn wear(r: &mut Room, actor: i32, preset: u8) -> Result<()> {
        r.action(actor, Action::Costume { preset })
    }
    fn seen(r: &Room, actor: i32) -> (i64, i64) {
        let q = row(r, actor);
        (q["costume"].as_i64().unwrap(), q["host_suit"].as_i64().unwrap_or(-1))
    }

    #[test]
    fn only_the_host_wears_them_and_older_clients_see_the_cover() {
        let mut r = room();
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("host_suits")));
        for role in [StageRole::Guest, StageRole::Jury, StageRole::Dj, StageRole::Operator] {
            r.set_role(1, role).unwrap();
            for k in 0..4 {
                assert_eq!(wear(&mut r, 1, HOST_SUIT_FIRST + k).unwrap_err(), "costume_role_required");
            }
        }
        assert!(row(&r, 1).get("host_suit").is_none());
        // Two hosts at once, all four in turn.
        for a in [1, 2] {
            r.set_role(a, StageRole::Host).unwrap();
        }
        for k in 0..4u8 {
            wear(&mut r, 1, HOST_SUIT_FIRST + k).unwrap();
            assert_eq!(seen(&r, 1), (HOST_SUIT_COVERS[k as usize] as i64, k as i64 + 1));
            assert!(costume_allowed(HOST_SUIT_COVERS[k as usize], StageRole::Host) && !costume_allowed(HOST_SUIT_COVERS[k as usize], StageRole::Guest));
        }
        wear(&mut r, 2, HOST_SUIT_FIRST).unwrap();
        assert_eq!((seen(&r, 1).1, seen(&r, 2).1), (4, 1));
        // Said again every second by the client: nothing changes and nothing is sent.
        let now = r.revision;
        wear(&mut r, 2, HOST_SUIT_FIRST).unwrap();
        assert_eq!(r.revision, now);
        // The cover itself, put on for its own sake.
        wear(&mut r, 2, HOST_SUIT_COVERS[0]).unwrap();
        assert_eq!(seen(&r, 2), (HOST_SUIT_COVERS[0] as i64, 0));
        assert!(row(&r, 3).get("host_suit").is_none());
    }

    #[test]
    fn it_goes_with_the_role_and_does_not_come_back_by_itself() {
        let mut r = room();
        r.set_role(1, StageRole::Host).unwrap();
        wear(&mut r, 1, HOST_SUIT_FIRST + 1).unwrap();
        r.set_role(1, StageRole::Guest).unwrap();
        assert_eq!(seen(&r, 1), (1, 0));
        assert_eq!(wear(&mut r, 1, HOST_SUIT_FIRST + 1).unwrap_err(), "costume_role_required");
        r.set_role(1, StageRole::Host).unwrap();
        assert_eq!(seen(&r, 1), (1, 0));
        // An ordinary costume of the host's that happens to be the same one's cover is not the suit.
        wear(&mut r, 1, HOST_SUIT_COVERS[1]).unwrap();
        assert_eq!(seen(&r, 1), (HOST_SUIT_COVERS[1] as i64, 0));
    }

    #[test]
    fn switching_to_grinch_clears_the_host_suit() {
        let mut r = room();
        r.set_role(1, StageRole::Host).unwrap();
        wear(&mut r, 1, HOST_SUIT_FIRST + 3).unwrap();
        wear(&mut r, 1, GRINCH_PRESET).unwrap();
        assert_eq!(seen(&r, 1), (i64::from(GRINCH_PRESET), 0));
    }

    #[test]
    fn the_winter_pair_is_for_every_guest_and_takes_the_place_of_a_host_suit() {
        let mut r = room();
        assert!(r.snapshot()["implemented"].as_array().unwrap().contains(&json!("frost_pair")));
        for (actor, preset) in [(1, MOROZ_PRESET), (2, MAIDEN_PRESET), (3, MOROZ_PRESET)] {
            wear(&mut r, actor, preset).unwrap();
        }
        // Two of the same are no trouble, and nothing but the costume is said of them.
        assert_eq!((seen(&r, 1), seen(&r, 2), seen(&r, 3)), ((62, -1), (63, -1), (62, -1)));
        let now = r.revision;
        wear(&mut r, 1, MOROZ_PRESET).unwrap();
        assert_eq!(r.revision, now);
        r.set_role(1, StageRole::Host).unwrap();
        wear(&mut r, 1, HOST_SUIT_FIRST).unwrap();
        wear(&mut r, 1, MAIDEN_PRESET).unwrap();
        assert_eq!(seen(&r, 1), (i64::from(MAIDEN_PRESET), 0));
        // It needs no role, so it does not go with one.
        r.set_role(1, StageRole::Guest).unwrap();
        assert_eq!(seen(&r, 1), (i64::from(MAIDEN_PRESET), 0));
    }

    #[test]
    fn unknown_numbers_stay_unknown() {
        let mut r = room();
        r.set_role(1, StageRole::Host).unwrap();
        for preset in [53, 58, MAX_COSTUME_PRESET + 1, 255] {
            assert_eq!(wear(&mut r, 1, preset).unwrap_err(), "invalid_costume");
        }
    }
}
