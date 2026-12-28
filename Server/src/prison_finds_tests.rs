#[cfg(test)]
mod prison_finds_tests {
    use super::*;

    fn mine(guests: i32) -> Room {
        let mut r = prison_tests::evening(guests);
        for actor in 1..=guests {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        run(&mut r, 0.3);
        r.jail.work.nut_odds = 0;
        r.jail.work.faces = [0; 8];
        r.jail.work.cart = Cart { s: 0., ..Default::default() };
        r
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn put(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }
    fn news(r: &Room, kind: &str) -> usize {
        r.jail.work.events.iter().filter(|e| e.2 == kind).count()
    }
    /// Brings the piece at a place down with one short blow.
    fn down(r: &mut Room, face: usize) {
        let [x, _, z] = prison_plan().faces[face].at;
        put(r, 1, x, z - 1.75);
        r.jail.work.faces[face] = FACE_POINTS - 1;
        r.jail.work.struck.clear();
        r.jail_work(1, JailWork::Strike { face: Some(face), full: false, clean: false, glint: false, at: [0., 0.] }).unwrap();
    }
    fn carry(r: &mut Room, lump: usize) {
        let at = r.map.point(PRISON_AT) + Vector::from_array(prison_plan().shelf) + Vector::new(0.5, 1.2, 0.);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }

    #[test]
    fn whoever_comes_in_finds_something_in_the_first_half_minute() {
        let mut r = mine(1);
        down(&mut r, 3);
        assert!(r.jail.finds.hearts.iter().all(|h| h.is_none()), "not in the very first piece");
        run(&mut r, FIND_FIRST);
        down(&mut r, 3);
        let kind = r.jail.finds.hearts[3].expect("the first piece after nine seconds hides one");
        // Nothing of it is told until its light comes through the cracks.
        r.jail.work.faces[3] = GLEAMS - 1;
        assert_eq!(r.snapshot()["jail"]["hearts"], json!([-1, -1, -1, -1, -1, -1, -1, -1]));
        r.jail.work.faces[3] = GLEAMS;
        assert_eq!(r.snapshot()["jail"]["hearts"][3], json!(kind));
        run(&mut r, 1.);
        down(&mut r, 3);
        assert_eq!(news(&r, "find"), 1);
        run(&mut r, 1.6);
        // An arm's length before the eyes, to the side, and then down on this side of the rails.
        let (lump, body) = r.jail.finds.out.keys().next().map(|l| (*l, r.snow_body(*l))).unwrap();
        let (at, eye) = (r.physics.bodies[body].translation() - r.map.point(PRISON_AT), r.eye(&r.players[&1]) - r.map.point(PRISON_AT));
        assert!(r.physics.bodies[body].linvel().length() < 0.15 && at.z < 5.8, "{lump} hangs at {at:?}");
        assert!((0.9..1.4).contains(&(at - eye).length()) && (at.x - eye.x).abs() > 0.3, "{at:?} from the eye {eye:?}");
        run(&mut r, 2.);
        assert!(r.jail.finds.out.len() == 1 && r.coal_lumps().contains(&lump), "the find itself, whatever the cart took meanwhile");
        let (lump, (k, who, _)) = r.jail.finds.out.iter().next().map(|(l, o)| (*l, o.clone())).unwrap();
        assert_eq!((k, who.as_str()), (kind, "guest1"));
        assert_eq!(r.snapshot()["jail"]["kinds"][lump.to_string()], json!(WONDER + kind));
        let body = r.snow_body(lump);
        let at = r.physics.bodies[body].translation() - r.map.point(PRISON_AT);
        assert!(in_cell(at) && at.z < 5. && at.y < 0.5, "it comes to the digger's feet: {at:?}");
        // By the shelf it takes its place there.
        carry(&mut r, lump);
        assert_eq!(r.jail.finds.shelf.get(&kind).map(String::as_str), Some("guest1"));
        assert!(!r.coal_lumps().contains(&lump) && r.jail.finds.out.is_empty());
        assert_eq!(r.snapshot()["jail"]["shelf_of"][kind.to_string()], json!("guest1"));
    }
    #[test]
    fn a_find_never_goes_into_the_cart_or_the_hopper() {
        let mut r = mine(1);
        put(&mut r, 1, 0., 0.);
        let ([x, z], _) = rail_at(r.jail.work.cart.at(r.tick).0);
        for (at, name) in [([x, 1.5, z], "cart"), ([2.7, 1.7, -3.25], "hopper")] {
            let at = r.map.point(PRISON_AT) + Vector::from_array(at);
            let lump = r.coal_take(FIND_SIZE, at, Vector::ZERO).unwrap();
            let tick = r.tick;
            r.jail.finds.out.insert(lump, (2, "guest1".into(), tick));
            run(&mut r, 3.);
            assert!(r.coal_lumps().contains(&lump) || r.jail.finds.shelf.contains_key(&2), "{name}");
            assert_eq!((r.jail.work.hopper, r.jail.work.cart.load.len()), (0, 0), "{name}");
            r.jail.finds.out.clear();
            r.coal_home(lump);
        }
    }
    #[test]
    fn what_nobody_carries_to_the_shelf_gets_there_all_the_same() {
        let mut r = mine(1);
        let lay = |r: &mut Room, kind: u8, x: f32| {
            let at = r.map.point(PRISON_AT) + Vector::new(x, 0.3, 1.);
            let lump = r.coal_take(FIND_SIZE, at, Vector::ZERO).unwrap();
            let tick = r.tick;
            r.jail.finds.out.insert(lump, (kind, "guest1".into(), tick));
            lump
        };
        lay(&mut r, 4, 0.);
        run(&mut r, FIND_KEPT - 1.);
        assert!(r.jail.finds.shelf.is_empty());
        run(&mut r, 2.);
        assert!(r.jail.finds.shelf.contains_key(&4), "left lying");
        lay(&mut r, 5, 1.);
        assert!(r.mine_saved().shelf.iter().any(|s| s.0 == 5), "a server stopped now keeps it too");
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.2);
        assert!(r.jail.finds.shelf.contains_key(&5), "the last one went out");
    }
    #[test]
    fn every_find_comes_once_and_the_six_crowns_are_honoured_once() {
        let mut r = mine(1);
        let mut seen = std::collections::BTreeSet::new();
        for _ in 0..WONDERS {
            r.jail.finds.due = 0;
            r.heart_next(2);
            let kind = r.jail.finds.hearts[2].take().unwrap();
            assert!(seen.insert(kind), "{kind} twice");
            r.shelve(kind, "guest1".into(), 1);
        }
        r.jail.finds.due = 0;
        r.heart_next(2);
        assert!(r.jail.finds.hearts[2].is_none(), "nothing is left to find");
        assert_eq!(news(&r, "crowned"), 1);
        assert!(r.jail.finds.crowned && r.jail.work.mouse.state == Mouse::Talk);
        let saved = r.mine_saved();
        let mut again = mine(1);
        again.mine_restore(Some(saved.clone()));
        assert_eq!(again.mine_saved(), saved);
        again.shelve(THINGS, "guest1".into(), 1);
        assert_eq!(news(&again, "crowned"), 0, "never a second time");
    }
    #[test]
    fn every_load_takes_the_wall_a_step_down_and_a_new_evening_begins_at_the_coal() {
        let mut r = mine(1);
        let mut pour = |r: &mut Room| {
            r.jail.work.hopper = HOPPER_FULL;
            put(r, 1, 3.9, -2.2);
            work(r, JailWork::Lever);
        };
        for depth in 1..=3 {
            pour(&mut r);
            assert_eq!(r.jail.finds.walls, [depth; 8]);
        }
        r.jail.finds.walls = [2; 8];
        down(&mut r, 6);
        run(&mut r, 1.);
        let lump = r.coal_lumps()[0];
        assert_eq!(r.snapshot()["jail"]["kinds"][lump.to_string()], json!(2), "ice off the ice");
        r.jail.finds.shelf.insert(3, "guest1".into());
        let saved = r.mine_saved();
        assert_eq!((saved.steps, saved.walls.len()), (3, 8));
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert_eq!((r.jail.finds.steps, r.jail.finds.walls), (0, [0; 8]));
        assert!(r.jail.finds.shelf.contains_key(&3), "the shelf stays");
    }
    fn work(r: &mut Room, k: JailWork) {
        r.quest_command(1, QuestCommand::JailWork { k }).unwrap();
    }
    #[test]
    fn with_many_inside_the_wall_goes_down_slower() {
        let mut r = mine(12);
        for _ in 0..2 {
            r.hopper_opens(1);
        }
        assert_eq!(r.jail.finds.steps, 0);
        r.hopper_opens(1);
        assert_eq!(r.jail.finds.steps, 1);
    }
    /// The side file as 2.34.91 wrote it is read, and what is written now that version reads (it ignores what it does not know).
    #[test]
    fn the_shelf_is_saved_beside_the_ledger_and_older_files_still_load() {
        let old: LedgerFile = serde_json::from_str(r#"{"schema":1,"rooms":{"RED":{"seq":4,"entries":[],"titles":[],"evening":{"serial":3}}}}"#).unwrap();
        assert!(old.rooms["RED"].mine.is_none());
        let mut r = mine(1);
        r.shelve(17, "Кирилл".into(), 1);
        let mut ledger = r.ledger.checkpoint();
        ledger.mine = Some(r.mine_saved());
        let text = serde_json::to_string(&ledger.saved()).unwrap();
        let read: SavedLedger = serde_json::from_str(&text).unwrap();
        assert_eq!(read.mine.unwrap().shelf, vec![(17, "Кирилл".to_string())]);
        // The room's own save has no word of it: an older world refuses a save with a field it does not know.
        assert!(!serde_json::to_string(&r.saved()).unwrap().contains("shelf"));
        let odd = SavedMine { shelf: vec![(200, "x".into()), (3, "y".into())], walls: vec![9; 20], ..Default::default() };
        r.mine_restore(Some(odd));
        assert_eq!((r.jail.finds.shelf.len(), r.jail.finds.walls), (1, [3; 8]));
    }
}
