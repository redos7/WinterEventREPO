// A nickname, actor number and Photon guest id are all replaceable. Verify a
// fresh proof of profile possession before looking up any saved belongings.
const WARDROBE_KEY: &str = "StarlightCabaret.wardrobe";

fn wardrobe_challenge() -> Result<String> {
    use ring::rand::{SecureRandom, SystemRandom};
    let mut bytes = [0u8; 32];
    SystemRandom::new().fill(&mut bytes).map_err(|_| "wardrobe_unavailable")?;
    Ok(bytes.iter().map(|b| format!("{b:02x}")).collect())
}

fn wardrobe_owner(room: &str, modulus: &[u8]) -> u64 {
    // Same identity format as the estate. Only the host's offline migration
    // tool may associate an older name-only record with a verified profile.
    use ring::digest::{Context, SHA256, digest};
    let mut hash = Context::new(&SHA256);
    hash.update(b"StarlightCabaret/owner/v1\0");
    hash.update(room.as_bytes());
    hash.update(b"\0");
    hash.update(digest(&SHA256, modulus).as_ref());
    u64::from_be_bytes(hash.finish().as_ref()[..8].try_into().unwrap())
}

fn wardrobe_bytes(text: &str) -> Option<[u8; 256]> {
    if text.len() != 512 || !text.is_ascii() {
        return None;
    }
    let mut bytes = [0u8; 256];
    for (i, b) in bytes.iter_mut().enumerate() {
        *b = u8::from_str_radix(&text[i*2..i*2+2], 16).ok()?;
    }
    Some(bytes)
}

impl Room {
    fn verified_profile(&self, key: &str, proof: &str, message: &str) -> Option<u64> {
        use ring::signature::{RSA_PKCS1_2048_8192_SHA256, RsaPublicKeyComponents};
        let modulus = wardrobe_bytes(key)?;
        let signature = wardrobe_bytes(proof)?;
        let public = RsaPublicKeyComponents { n: &modulus[..], e: &[1,0,1][..] };
        public.verify(&RSA_PKCS1_2048_8192_SHA256, message.as_bytes(), &signature).ok()?;
        Some(wardrobe_owner(&self.room, &modulus))
    }

    // The adapter supplies its own invitation. Admission identifies a profile
    // before spawn. The player's separate wardrobe challenge still gates gear.
    pub(crate) fn admission_profile(&self, invitation: &str, proof: &str) -> Result<u64> {
        if invitation.len() != 32 || !invitation.bytes().all(|b| b.is_ascii_alphanumeric())
            || proof.len() != 1024 || !proof.bytes().all(|b| matches!(b, b'0'..=b'9' | b'a'..=b'f'))
        {
            return Err("invalid_admission".into());
        }
        let (key, signature) = proof.split_at(512);
        let message = format!("StarlightCabaret/admission/v1\n{}\n{invitation}", self.room);
        self.verified_profile(key, signature, &message).ok_or_else(|| "invalid_admission".into())
    }

    // The private bridge can ask to check transport liveness on a conflict.
    // No client-supplied field can select another actor to disconnect.
    pub(crate) fn bridge_action(&mut self, actor: i32, action: Action, reconnect: bool) -> Result<Option<i32>> {
        if reconnect && let Action::Property { key, value, .. } = &action && key == WARDROBE_KEY {
            return self.wardrobe_answer(actor, value, true);
        }
        self.action(actor, action)?;
        Ok(None)
    }

    fn wardrobe_answer(&mut self, actor: i32, value: &Value, reconnect: bool) -> Result<Option<i32>> {
        let invalid = "invalid_wardrobe";
        let challenge = self.players.get(&actor).filter(|p| !p.removed)
            .and_then(|p| p.wardrobe_challenge.as_ref()).ok_or(invalid)?;
        let key = value["key"].as_str().ok_or(invalid)?;
        let proof = value["proof"].as_str().ok_or(invalid)?;
        let message = format!("StarlightCabaret/wardrobe/v1\n{challenge}");
        let who = self.verified_profile(key, proof, &message).ok_or(invalid)?;
        self.wardrobe_attach(actor, who, reconnect)
    }

    fn wardrobe_attach(&mut self, actor: i32, who: u64, reconnect: bool) -> Result<Option<i32>> {
        let incumbent = self.players.iter().find_map(|(&id, p)| (p.finery_identity == Some(who)).then_some(id));
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        p.wardrobe_challenge.take().ok_or("invalid_wardrobe")?;
        self.revision += 1;
        if let Some(old) = incumbent {
            if reconnect {
                p.wardrobe_pending = Some((old, who));
                return Ok(Some(old));
            }
            return Ok(None);
        }
        self.wardrobe_restore(actor, who)?;
        Ok(None)
    }

    // Only the adapter can resolve a pending proof. A live duplicate is
    // denied for this visit, even if the original leaves later.
    pub(crate) fn resolve_wardrobe(&mut self, actor: i32, previous: i32, retired: bool) -> Result<Option<i32>> {
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        let Some((old, who)) = p.wardrobe_pending else { return Err("no_pending_wardrobe".into()) };
        if old != previous || p.removed { return Err("invalid_wardrobe".into()) }
        p.wardrobe_pending = None;
        self.revision += 1;
        if !retired || self.players.contains_key(&old) {
            return Ok(None);
        }
        // A second loss can occur while two requests are waiting on the
        // same old connection. Check the new incumbent before resolving it.
        if let Some(next) = self.players.iter().find_map(|(&id, p)| (p.finery_identity == Some(who)).then_some(id)) {
            self.players.get_mut(&actor).unwrap().wardrobe_pending = Some((next, who));
            return Ok(Some(next));
        }
        self.wardrobe_restore(actor, who)?;
        Ok(None)
    }

    fn wardrobe_restore(&mut self, actor: i32, who: u64) -> Result<()> {
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        p.finery_identity = Some(who);
        p.brass_gear = self.activities.gears.contains(&who);
        let mine = Self::finery_mask(&self.activities.finery, who);
        p.finery_own = mine;
        p.finery_told = mine;
        // Restore requests and the proof can arrive in either order.
        let knows = p.finery_knows;
        for kind in 0..FINERIES {
            if mine >> kind & 1 != 0 && knows & (1 << (kind > 0) as u8) != 0 {
                self.finery_do(actor, kind, 2)?;
            }
        }
        Ok(())
    }

    // Puzzle tests use labels as stand-ins for distinct verified profiles.
    #[cfg(test)]
    fn join_fixture(&mut self, actor: i32, label: String) -> Result<()> {
        let who = wardrobe_owner(&self.room, label.trim().as_bytes());
        self.join(actor, label)?;
        self.wardrobe_attach(actor, who, false).map(|_| ())
    }
}

#[cfg(test)]
mod wardrobe_tests {
    use super::*;
    use crate::activities::{Finery, keep_gear};

    // Public test vectors from disposable 2048-bit RSA keys. Each proof is
    // OpenSSL dgst -sha256 -sign over the v1 prefix, LF, and 64 '0' or '1' bytes.
    const KEY_A: &str = concat!(
        "f2dc95c90a64528a43279f081fd872f5e3d7d8937796fdc01cd59541fa328dc4754544d3c30590333fde87cec9eb075f",
        "f5b9142c7a7c0e0c270a8ad06ebc79bc11ed0396e189f9d6c167d033028e6ad9803c19670e919497c7aa27ad253af418",
        "d50032fa833f6f7b46af0f8d4dcb676325293627cc1f0010d93071cf8704e02ce04fffbd1c942e8c1753cd94e718a17c",
        "2cee296f2d5fd340b4463e399d60b92cf13058761bcad7a73b13d2c0b7de5655949bc05dc5da2db4725cee4f0e4d94f1",
        "f5e2e4bac78954eb86317334cc8fa91ed6268034499bfdaacaa93545d5279d216b41c8c3cada17170147ca0d6e4b560c",
        "2e55944e95b6a47bd911601d429e13a7",
    );
    const A_ZERO: &str = concat!(
        "75f6e0241f0709c51d0325656747446821a2d2937e5654c3cb0d77802928835d2d8d1a45ae89a30e6bba0765281de331",
        "12f0d8d45180060acec9cb54a9fa29c3be926d4edde8b62e9525f2437edf21de7d5c6da8868f3dfec3a4361e64928527",
        "67c89ba53c2d7baabe76993b28d7fd211ad383cdfbe12d2a6277027bfe1e046dd4d7717f5a5428c2094a25551aa959b6",
        "9db0dd4ab643a029ee8c1190bc5b07bdd0806b34ad66e5b50c7e2d3be8fd0a77555564d843a099697eef724ffa7e5e1d",
        "e5fb8b54830b2028844107f5a918b4391e3f09676de0fcefdb734b5dc14b36e2ddf5c23853a7399f505fde9583c4e469",
        "deb660ed8f9b0bd577e3d2c1dbdaafda",
    );
    const A_ONE: &str = concat!(
        "e3c6e2ad40624f0225ce92151bb19c4ce343ebf6b110e68da5fa870d237ba18f552537af233befe699feae532576d898",
        "722778f8574fccf348ceccbae6f53ce1b51ffb71bc6af158d94138d9614be739338a5f16c11f59f60092eb11bfb71915",
        "90f70ca60b152ff89a5ee8dc07e22a271da27e995638712c6565d25d603419cb4a29075b3d54570a6476f6ac5f8ed98f",
        "d7c650fd45cb0ef10677bdf139d7444c9efb9373254fcbdbc31170142b3cfac4578280ecb683ae1abad94091d6fd04af",
        "dd05667b47326a5bcee17754d0d4d15e31960211a007af4f52d638e43a550ae5ce6937d9e60755da81b316d2f983792d",
        "863be585dd93eb285b6315e6a0ff5ba3",
    );
    const KEY_B: &str = concat!(
        "ac54c182074a90acd5ed66f3acc30fa2378d6effdbd5907cd39362b7ed936d0985cdc753180d8b99c0a6db8ad4a0193e",
        "2fd2a35f6ddfc1420ba82b1bbf1cba8be297edc9adb78e541c0c44b2b7dcca35dd24cb923a36eb3374d1aa3d5cd673e9",
        "33b9091a10db65bf3a56caeaa59116881bd080a387d7ab2fb358e9fa678ebe13a5759f833249f10d9d34a229b6f986f0",
        "a96352fdbf4373eadeaffd3ce81030c5af29dd310d2275fa7b00f7413ac8dcda432570442d72be9a0c4ba8576f958ef5",
        "97b0cc1ca95e585adc3ac11c051a2ac640e6e5df719ac698ad0be649205f7347c1ee66845a420459d3723a71a4741b4c",
        "d4bb692e524a75d4321e5e854476d805",
    );
    const B_ONE: &str = concat!(
        "873c70935d10b6d4374ffd748514986b50ad4c28d2104b37ea97b1ec55279dbde2db797f304726edd3caf3e579dc0335",
        "0b8f74e59201aa3534af7037f1805e5e851aa5522e137b7d6151320154769d5331bead507dd342c42c2f9c59176b76de",
        "93488400b5a45dc0e09e3a7302fb5c357782dc32b04402931e79371c71cfc386f21583f4ffa1bd09e3b18617da67c6b5",
        "cbf9ccaded7eb867bcaccb29953fc3d0038c687310b2e097f4a8fad28e2ca2f4e060318340f246b72e3a2bcd0b01d542",
        "2ebc8c1fe206df29cb7bac2014d4748fecf9c31372f349bee5369baac8fe8007a8b615cf92a6e85b9fd1995d78be1113",
        "6792a18125944874ff8e9d80f56dc7c3",
    );

    fn owner(key: &str) -> u64 {
        wardrobe_owner("WinterCheck", &wardrobe_bytes(key).unwrap())
    }

    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut room = Room::new("WinterCheck".into(), map, 1).unwrap();
        room.open = true;
        for (kind, key) in [(0, KEY_A), (1, KEY_B)] {
            room.activities.finery[kind] = Some(Finery { who: owner(key), at: 1, taken: true, on: true });
        }
        keep_gear(&mut room.activities.gears, owner(KEY_A));
        room
    }

    fn join(r: &mut Room, actor: i32, name: &str, digit: &str) {
        r.join(actor, name.into()).unwrap();
        let p = r.players.get_mut(&actor).unwrap();
        assert_eq!(p.wardrobe_challenge.as_ref().unwrap().len(), 64);
        assert!(p.finery_identity.is_none() && !p.brass_gear && p.finery_own == 0);
        p.wardrobe_challenge = Some(digit.repeat(64));
    }

    fn property(r: &mut Room, actor: i32, key: &str, value: Value) -> Result<()> {
        r.action(actor, Action::Property { key: key.into(), expected: Value::Null, value })
    }

    fn answer(r: &mut Room, actor: i32, key: &str, proof: &str) -> Result<()> {
        property(r, actor, WARDROBE_KEY, json!({"key":key, "proof":proof}))
    }

    #[test]
    fn wardrobe_proof_cannot_authorize_admission() {
        let r = room();
        let proof = format!("{KEY_A}{A_ZERO}");
        assert_eq!(r.admission_profile(&"0".repeat(32), &proof).unwrap_err(), "invalid_admission");
    }

    #[test]
    fn owner_matches_offline_migration_and_is_room_specific() {
        let modulus: [u8; 256] = std::array::from_fn(|i| i as u8);
        assert_eq!(wardrobe_owner("雪ée", &modulus), 14909332566194407068);
        assert_ne!(wardrobe_owner("雪ée", &modulus), wardrobe_owner("雪ee", &modulus));
    }

    #[test]
    fn sparse_updates_explicitly_clear_a_verified_challenge_even_with_no_skin() {
        let mut r = room();
        r.activities.finery = Default::default();
        join(&mut r, 1, "Snowdrop", "1");
        assert!(r.snapshot()["players"][0]["wardrobe_challenge"].is_string());
        answer(&mut r, 1, KEY_B, B_ONE).unwrap();
        let state = r.snapshot();
        let row = &state["players"][0];
        assert_eq!(row.get("wardrobe_challenge"), Some(&Value::Null));
        assert!(row.get("finery_duplicate").is_none());
        assert_eq!(r.players[&1].finery_own, 0);
    }

    #[test]
    fn fresh_join_challenges_change_even_when_name_and_actor_are_reused() {
        let mut r = room();
        r.join(1, "Mira".into()).unwrap();
        let first = r.players[&1].wardrobe_challenge.clone().unwrap();
        r.leave(1).unwrap();
        r.join(1, "Mira".into()).unwrap();
        assert_ne!(r.players[&1].wardrobe_challenge.as_ref().unwrap(), &first);
    }

    #[test]
    fn automatic_return_restores_the_visit_but_still_requires_the_wardrobe_proof() {
        let mut r = room();
        let ticket = "a".repeat(32);
        assert!(!r.join_back(1, "Mira".into(), Some(ticket.clone()), None).unwrap());
        r.players.get_mut(&1).unwrap().wardrobe_challenge = Some("0".repeat(64));
        answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
        property(&mut r, 1, FINERY_KEY, json!(2)).unwrap();
        assert_eq!(r.players[&1].finery_worn(), Some(0));
        r.leave_lost(1).unwrap();
        assert!(r.join_back(1, "Mira".into(), Some("b".repeat(32)), Some(ticket)).unwrap());
        let p = &r.players[&1];
        assert!(p.wardrobe_challenge.is_some() && p.finery_identity.is_none());
        assert!(p.finery_worn().is_none() && !p.brass_gear && p.finery_own == 0);
        r.players.get_mut(&1).unwrap().wardrobe_challenge = Some("1".repeat(64));
        property(&mut r, 1, FINERY_KEY, json!(2)).unwrap();
        assert!(answer(&mut r, 1, KEY_A, A_ZERO).is_err());
        answer(&mut r, 1, KEY_A, A_ONE).unwrap();
        assert_eq!(r.players[&1].finery_worn(), Some(0));
        assert!(r.players[&1].brass_gear);
    }

    #[test]
    fn wrong_key_wrong_challenge_and_replayed_answers_never_transfer_a_suit() {
        let mut r = room();
        join(&mut r, 1, "Mira", "0");
        answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
        assert!(answer(&mut r, 1, KEY_A, A_ZERO).is_err());
        r.leave(1).unwrap();
        join(&mut r, 2, "Mira", "1");
        assert!(answer(&mut r, 2, KEY_A, A_ZERO).is_err());
        assert!(answer(&mut r, 2, KEY_A, B_ONE).is_err());
        assert!(answer(&mut r, 2, "bad", "").is_err());
        assert_eq!(r.finery_person(2), None);
        assert_eq!(r.players[&2].finery_own, 0);
        assert!(!r.players[&2].brass_gear);
        answer(&mut r, 2, KEY_B, B_ONE).unwrap();
        assert!(answer(&mut r, 2, KEY_A, A_ONE).is_err());
        assert_eq!(r.finery_person(2), Some(owner(KEY_B)));
    }

    #[test]
    fn two_profiles_can_share_a_name_and_restore_in_either_message_order() {
        let mut r = room();
        join(&mut r, 8, "Mira", "1");
        property(&mut r, 8, FINERIES_KEY, json!(2)).unwrap();
        answer(&mut r, 8, KEY_B, B_ONE).unwrap();
        join(&mut r, 3, "Mira", "0");
        answer(&mut r, 3, KEY_A, A_ZERO).unwrap();
        property(&mut r, 3, FINERY_KEY, json!(2)).unwrap();
        assert_eq!(r.players[&8].finery_worn(), Some(1));
        assert_eq!(r.players[&3].finery_worn(), Some(0));
        assert!(!r.players[&8].brass_gear && r.players[&3].brass_gear);
    }

    #[test]
    fn renamed_owner_keeps_gear_and_skin_when_another_profile_joins_first() {
        let mut r = room();
        join(&mut r, 1, "Mira", "0");
        answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
        r.leave(1).unwrap();
        let estate = serde_json::to_vec(&r.estate()).unwrap();
        let mut next = Room::new("WinterCheck".into(), r.map.clone(), 2).unwrap();
        next.open = true;
        next.activities.set_estate(serde_json::from_slice(&estate).unwrap());
        join(&mut next, 1, "Mira", "1");
        answer(&mut next, 1, KEY_B, B_ONE).unwrap();
        assert!(next.action(1, Action::Costume { preset: FINERY_PRESET }).is_err());
        assert!(property(&mut next, 1, FINERY_KEY, json!(1)).is_err());
        assert_eq!(next.players[&1].finery_own, 2);
        assert!(!next.players[&1].brass_gear);
        join(&mut next, 9, "Snowdrop", "1");
        property(&mut next, 9, FINERY_KEY, json!(2)).unwrap();
        answer(&mut next, 9, KEY_A, A_ONE).unwrap();
        assert_eq!(next.players[&9].finery_worn(), Some(0));
        assert!(next.players[&9].brass_gear);
        assert_eq!(serde_json::to_vec(&next.estate()).unwrap(), estate);
    }

    #[test]
    fn concurrent_profile_copy_stays_unbound_when_the_first_connection_leaves() {
        let mut r = room();
        join(&mut r, 1, "Mira", "0");
        answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
        join(&mut r, 2, "Snowdrop", "1");
        answer(&mut r, 2, KEY_A, A_ONE).unwrap();
        assert_eq!(r.finery_person(2), None);
        assert!(r.players[&2].wardrobe_challenge.is_none());
        r.leave(1).unwrap();
        assert!(answer(&mut r, 2, KEY_A, A_ONE).is_err());
        property(&mut r, 2, FINERY_KEY, json!(2)).unwrap();
        assert!(r.action(2, Action::Costume { preset: FINERY_PRESET }).is_err());
        assert_eq!(r.players[&2].finery_own, 0);
        assert!(!r.players[&2].brass_gear);
    }

    fn reconnect(r: &mut Room, actor: i32, key: &str, proof: &str) -> Result<Option<i32>> {
        r.bridge_action(actor, Action::Property {
            key: WARDROBE_KEY.into(), expected: Value::Null, value: json!({"key":key,"proof":proof}),
        }, true)
    }

    #[test]
    fn verified_reconnect_waits_for_leave_then_restores_early_equip_and_gear() {
        let mut r = room();
        join(&mut r, 1, "Snow", "0");
        answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
        join(&mut r, 2, "Mira", "1");
        answer(&mut r, 2, KEY_B, B_ONE).unwrap();
        join(&mut r, 3, "Mira", "1");
        let estate = serde_json::to_vec(&r.estate()).unwrap();
        assert!(reconnect(&mut r, 3, KEY_A, A_ZERO).is_err());
        assert_eq!(reconnect(&mut r, 3, KEY_A, A_ONE).unwrap(), Some(1));
        assert!(reconnect(&mut r, 3, KEY_A, A_ONE).is_err());
        assert!(r.resolve_wardrobe(3, 2, true).is_err());
        assert_eq!(r.finery_person(3), None);
        assert!(!r.players[&3].brass_gear);
        let snapshot = r.snapshot();
        let row = snapshot["players"].as_array().unwrap().iter().find(|v| v["actor"] == 3).unwrap();
        assert!(row["wardrobe_challenge"].is_null() && row.get("finery_duplicate").is_none());
        property(&mut r, 3, FINERY_KEY, json!(2)).unwrap();
        r.leave(1).unwrap();
        assert_eq!(r.resolve_wardrobe(3, 1, true).unwrap(), None);
        assert_eq!(r.finery_person(3), Some(owner(KEY_A)));
        assert_eq!(r.players[&3].finery_worn(), Some(0));
        assert!(r.players[&3].brass_gear);
        assert_eq!(r.finery_person(2), Some(owner(KEY_B)));
        assert_eq!(serde_json::to_vec(&r.estate()).unwrap(), estate);
        assert!(r.resolve_wardrobe(3, 1, true).is_err());
    }

    #[test]
    fn responsive_original_or_premature_retirement_never_transfers_ownership() {
        for retired in [false, true] {
            let mut r = room();
            join(&mut r, 1, "Snow", "0");
            answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
            join(&mut r, 2, "Snow", "1");
            assert_eq!(reconnect(&mut r, 2, KEY_A, A_ONE).unwrap(), Some(1));
            assert_eq!(r.resolve_wardrobe(2, 1, retired).unwrap(), None);
            assert_eq!(r.finery_person(1), Some(owner(KEY_A)));
            r.leave(1).unwrap();
            assert!(r.resolve_wardrobe(2, 1, true).is_err());
            assert_eq!(r.finery_person(2), None);
            assert_eq!(r.players[&2].finery_own, 0);
        }
    }

    #[test]
    fn rapid_repeat_loss_rechecks_the_intermediate_connection_and_ignores_recycled_actor() {
        for silent in [true, false] {
            let mut r = room();
            join(&mut r, 1, "Snow", "0");
            answer(&mut r, 1, KEY_A, A_ZERO).unwrap();
            for actor in 2..=4 {
                join(&mut r, actor, "Snow", "1");
                assert_eq!(reconnect(&mut r, actor, KEY_A, A_ONE).unwrap(), Some(1));
            }
            r.leave(2).unwrap();
            join(&mut r, 2, "Snow", "1");
            r.leave(1).unwrap();
            assert!(r.resolve_wardrobe(2, 1, true).is_err());
            assert_eq!(r.resolve_wardrobe(3, 1, true).unwrap(), None);
            assert_eq!(r.resolve_wardrobe(4, 1, true).unwrap(), Some(3));
            assert_eq!(r.finery_person(3), Some(owner(KEY_A)));
            assert_eq!(r.finery_person(4), None);
            if silent { r.leave(3).unwrap(); }
            assert_eq!(r.resolve_wardrobe(4, 3, silent).unwrap(), None);
            assert_eq!(r.finery_person(4), silent.then(|| owner(KEY_A)));
            assert_eq!(r.finery_person(2), None);
            let winner = if silent { 4 } else { 3 };
            property(&mut r, winner, FINERY_KEY, json!(2)).unwrap();
            assert_eq!(r.players[&winner].finery_worn(), Some(0));
        }
    }
}
