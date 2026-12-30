#[cfg(test)]
mod prison_work_tests {
    use super::*;

    const CENTRE: [f32; 3] = PRISON_AT;

    fn cell() -> Room {
        let mut r = prison_tests::evening(1);
        prison_tests::jail(&mut r, 1, 600).unwrap();
        let body = r.players[&1].body;
        let at = spot(&r, 0., 1., 0.);
        r.physics.bodies[body].set_translation(at, true);
        run(&mut r, 1.);
        r
    }
    fn run(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn spot(r: &Room, x: f32, y: f32, z: f32) -> Vector {
        r.map.point([CENTRE[0] + x, CENTRE[1] + y, CENTRE[2] + z])
    }
    fn lies(r: &Room, lump: usize) -> Vector {
        r.physics.bodies[r.props[r.snow.lumps[lump].prop].body].translation()
    }

    #[test]
    fn coal_dropped_on_the_mine_floor_stays_whole_and_the_same_size() {
        let mut r = cell();
        let at = spot(&r, 3., 1.6, 2.);
        let lump = r.coal_take(0.18, at, Vector::ZERO).unwrap();
        run(&mut r, 3.);
        let l = &r.snow.lumps[lump];
        assert!(l.state == LumpState::Coal && l.r == 0.18, "state {:?} r {}", l.state, l.r);
        let at = lies(&r, lump);
        assert!((at.y - spot(&r, 0., 0.18, 0.).y).abs() < 0.03, "on the floor: {at:?}");
    }
    #[test]
    fn coal_thrown_hard_at_the_wall_bounces_and_stays_inside() {
        let mut r = cell();
        let at = spot(&r, 2., 1.5, 0.);
        let lump = r.coal_take(0.18, at, Vector::new(14., 2., 1.)).unwrap();
        run(&mut r, 4.);
        let at = lies(&r, lump) - spot(&r, 0., 0., 0.);
        assert!(r.snow.lumps[lump].state == LumpState::Coal);
        assert!(at.x.abs() < 8. && at.z.abs() < 7. && at.y > 0. && at.y < 1., "{at:?}");
    }
    #[test]
    fn coal_lies_ninety_seconds_without_melting_or_being_taken_for_snow() {
        let mut r = cell();
        let at = spot(&r, -3., 0.3, 2.);
        let lump = r.coal_take(0.18, at, Vector::ZERO).unwrap();
        run(&mut r, 90.);
        assert!(r.snow.lumps[lump].state == LumpState::Coal && !r.snow_lain(lump));
    }
    #[test]
    fn a_prisoner_picks_coal_up_and_throws_it() {
        let mut r = cell();
        let at = spot(&r, 0., 0.3, 1.3);
        let lump = r.coal_take(0.18, at, Vector::ZERO).unwrap();
        run(&mut r, 1.);
        let prop = r.snow.lumps[lump].prop;
        let mut seq = 0;
        let mut hold = |r: &mut Room, seconds: f64, pitch: f32| for _ in 0..crate::ticks(seconds) {
            seq += 1;
            r.input(1, Input { seq, yaw: 0., pitch, ..Default::default() }).unwrap();
            r.step();
        };
        hold(&mut r, 0.2, 40.);
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        hold(&mut r, 1.5, -10.);
        let up = lies(&r, lump).y - spot(&r, 0., 0., 0.).y;
        assert!(up > 0.6, "carried at {up}");
        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
        hold(&mut r, 3., 0.);
        let at = lies(&r, lump) - spot(&r, 0., 0., 0.);
        assert!(at.z > 2.5 && r.snow.lumps[lump].state == LumpState::Coal, "{at:?} {:?}", r.snow.lumps[lump].state);
    }
    #[test]
    fn eight_lumps_can_be_lent_and_all_come_back_to_the_snow() {
        let mut r = cell();
        let stock = |r: &Room| r.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count();
        let before = stock(&r);
        assert!(before >= 8 + 2, "spare lumps: {before}");
        let lent: Vec<usize> = (0..8).map(|i| {
            let at = spot(&r, i as f32 - 4., 1., 3.);
            r.coal_take(0.14, at, Vector::ZERO).unwrap()
        }).collect();
        run(&mut r, 2.);
        assert_eq!(stock(&r), before - 8);
        for l in lent { r.snow_stock(l); }
        run(&mut r, 1.);
        assert_eq!(stock(&r), before);
    }

    fn work(r: &mut Room, actor: i32, k: JailWork) -> Result<()> {
        r.quest_command(actor, QuestCommand::JailWork { k })
    }
    fn stand(r: &mut Room, actor: i32, x: f32, z: f32) {
        let (body, at) = (r.players[&actor].body, spot(r, x, 0.9, z));
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }
    /// With a pick in hand before the digging place.
    fn digger(r: &mut Room, actor: i32, face: usize) {
        let [x, _, z] = prison_plan().rack;
        stand(r, actor, x + 0.8, z);
        work(r, actor, JailWork::Pick { on: true }).unwrap();
        let [x, _, z] = prison_plan().faces[face].at;
        stand(r, actor, x, z - 1.2);
    }
    fn blow(face: usize, full: bool) -> JailWork {
        JailWork::Strike { face: Some(face), full, clean: false, glint: false, at: [0., 0.] }
    }
    fn strike(r: &mut Room, actor: i32, face: usize, full: bool) -> Result<()> {
        run(r, 1.);
        work(r, actor, blow(face, full))
    }
    /// The mine as if nobody had touched the coal yet.
    fn whole(r: &mut Room) {
        r.jail.work.faces = [0; 8];
        // The cart out of the way, at the left end.
        r.jail.work.cart = Cart { s: 0., ..Default::default() };
    }
    fn coal(r: &Room) -> Vec<usize> {
        (0..r.snow.lumps.len()).filter(|i| r.snow.lumps[*i].state == LumpState::Coal).collect()
    }
    fn fill(r: &mut Room, lumps: usize) {
        for _ in 0..lumps {
            let at = spot(r, 2.7, 1.6, -3.25);
            r.coal_take(0.15, at, Vector::ZERO).unwrap();
            run(r, 1.2);
        }
    }
    fn kinds(r: &Room) -> Vec<String> {
        r.snapshot()["jail"]["events"].as_array().unwrap().iter().map(|e| e[2].as_str().unwrap().to_string()).collect()
    }
    fn ends(r: &Room, actor: i32) -> f64 {
        (r.jail.inside[&actor].until - r.tick) as f64 / crate::ticks(1.) as f64
    }
    fn refused(what: Result<()>) -> String {
        what.expect_err("should have been refused").to_string()
    }
    fn two() -> Room {
        let mut r = prison_tests::evening(2);
        for actor in [1, 2] {
            prison_tests::jail(&mut r, actor, 600).unwrap();
        }
        run(&mut r, 0.5);
        r.jail.work.nut_odds = 0;
        whole(&mut r);
        r
    }

    #[test]
    fn fourteen_points_bring_a_piece_down_and_two_people_share_a_place() {
        let mut r = two();
        digger(&mut r, 1, 3);
        digger(&mut r, 2, 3);
        for i in 0..6 {
            strike(&mut r, 1 + i % 2, 3, true).unwrap();
        }
        strike(&mut r, 1, 3, false).unwrap();
        assert_eq!((r.jail.work.faces[3], r.jail.work.cuts[3].len(), coal(&r).len()), (13, 7, 0));
        strike(&mut r, 2, 3, false).unwrap();
        assert_eq!((r.jail.work.faces[3], r.jail.work.cuts[3].len(), coal(&r).len()), (0, 0, 0), "on its way down");
        run(&mut r, PIECE_FALLS + 0.1);
        assert_eq!(coal(&r).len(), 1);
        run(&mut r, 2.);
        let at = lies(&r, coal(&r)[0]) - spot(&r, 0., 0., 0.);
        assert!(in_cell(at) && at.y < 0.3, "it lies before the coal: {at:?}");
    }
    /// The glint is hit again and again: the row grows and each blow is worth more; a miss ends it and costs nothing.
    #[test]
    fn glints_in_a_row_are_worth_more_and_a_miss_only_ends_the_row() {
        let mut r = two();
        digger(&mut r, 1, 3);
        let mut hit = |r: &mut Room, face: usize, clean: bool, glint: bool| {
            run(r, 1.);
            r.jail.work.faces = [0; 8];
            work(r, 1, JailWork::Strike { face: Some(face), full: true, clean, glint, at: [0.3, -0.2] }).unwrap();
            (r.jail.work.faces[face], r.jail.work.events.back().unwrap().5)
        };
        assert_eq!(hit(&mut r, 3, false, true), (2, 0), "no blow before it, so no glint");
        assert_eq!(hit(&mut r, 3, false, true), (4, 1));
        assert_eq!(hit(&mut r, 3, true, true), (5, 2));
        assert_eq!(hit(&mut r, 3, false, true), (4, 3));
        assert_eq!(hit(&mut r, 3, true, true), (6, 4));
        assert_eq!(hit(&mut r, 3, true, false), (3, 0), "missed: a blow like any other");
        assert_eq!(hit(&mut r, 3, false, true), (4, 1));
        run(&mut r, GLINT_LASTS);
        assert_eq!(hit(&mut r, 3, false, true), (2, 0), "it had gone out");
        assert_eq!(r.jail.work.events.back().unwrap().2, "blow");
    }
    /// Two on one place at the same moment: worth more, and what comes down after two such blows is two lumps.
    #[test]
    fn two_who_strike_as_one_bring_down_a_bigger_piece() {
        for apart in [0.1, 0.5] {
            let mut r = two();
            digger(&mut r, 1, 3);
            digger(&mut r, 2, 3);
            for _ in 0..2 {
                run(&mut r, 1.);
                work(&mut r, 1, blow(3, true)).unwrap();
                run(&mut r, apart);
                work(&mut r, 2, blow(3, true)).unwrap();
            }
            let joined = kinds(&r).iter().filter(|k| *k == "together").count();
            assert_eq!((joined > 0, r.jail.work.faces[3]), (apart < 0.2, if apart < 0.2 { 12 } else { 8 }), "{apart} s apart");
            r.jail.work.faces[3] = FACE_POINTS - 1;
            strike(&mut r, 1, 3, false).unwrap();
            run(&mut r, 1.);
            assert_eq!(coal(&r).len(), if apart < 0.2 { 2 } else { 1 }, "{apart} s apart");
        }
    }
    #[test]
    fn a_blow_is_told_and_kept_where_it_went_in() {
        let mut r = two();
        digger(&mut r, 1, 3);
        run(&mut r, 1.);
        work(&mut r, 1, JailWork::Strike { face: Some(3), full: true, clean: true, glint: false, at: [0.31, -0.42] }).unwrap();
        assert_eq!(r.snapshot()["jail"]["cuts"][3], json!([[31, -42]]));
        let (_, _, kind, at, _, _) = *r.jail.work.events.back().unwrap();
        assert_eq!(kind, "clean");
        assert!((at - Vector::new(-0.95 + 0.31, 1.25 - 0.42, 6.4)).length() < 1e-4, "{at:?}");
        run(&mut r, 1.);
        let off = JailWork::Strike { face: Some(3), full: true, clean: false, glint: false, at: [1.4, 0.] };
        assert_eq!(refused(work(&mut r, 1, off)), "invalid_place");
        for _ in 0..12 {
            strike(&mut r, 1, 3, false).unwrap();
            assert!(r.jail.work.cuts[3].len() <= CUTS_MOST);
        }
    }
    /// Quick taps are allowed and dig, but slower than a calm full swing.
    #[test]
    fn fast_clicking_never_beats_a_calm_swing() {
        let dug = |gap: f64, full: bool| {
            let mut r = two();
            digger(&mut r, 1, 3);
            run(&mut r, 2.);
            let (mut points, mut from) = (0, 0);
            for _ in 0..(12. / gap) as usize {
                run(&mut r, gap);
                work(&mut r, 1, blow(3, full)).unwrap();
                let now = r.jail.work.faces[3];
                points += if now >= from { now - from } else { FACE_POINTS - from };
                from = now;
            }
            points
        };
        let (taps, calm, held) = (dug(0.62, false), dug(0.96, true), dug(1.2, true));
        assert!(taps < held && held < calm, "{taps} {held} {calm}");
    }
    #[test]
    fn whoever_comes_in_has_a_pick_and_the_wall_is_already_cracked() {
        let mut r = prison_tests::evening(1);
        prison_tests::jail(&mut r, 1, 60).unwrap();
        run(&mut r, 0.1);
        assert!(r.jail.work.picks.contains(&1));
        assert!(r.jail.work.faces.iter().all(|f| *f < 6) && r.jail.work.faces.iter().any(|f| *f > 0));
    }
    #[test]
    fn a_swing_too_soon_too_far_or_without_a_pick_counts_nothing() {
        let mut r = two();
        work(&mut r, 2, JailWork::Pick { on: false }).unwrap();
        assert_eq!(refused(strike(&mut r, 2, 3, true)), "no_pick");
        assert_eq!(refused(work(&mut r, 2, JailWork::Pick { on: true })), "out_of_reach");
        digger(&mut r, 1, 3);
        strike(&mut r, 1, 3, true).unwrap();
        run(&mut r, 0.4);
        assert_eq!(refused(work(&mut r, 1, blow(3, false))), "too_soon");
        run(&mut r, 0.2);
        work(&mut r, 1, blow(3, true)).unwrap();
        assert_eq!(r.jail.work.faces[3], 3, "no time to raise it fully: a short swing");
        assert_eq!(refused(strike(&mut r, 1, 6, true)), "out_of_reach");
        assert_eq!(refused(strike(&mut r, 1, 8, true)), "invalid_face");
        assert_eq!(r.jail.work.faces, [0, 0, 0, 3, 0, 0, 0, 0]);
        strike(&mut r, 1, 3, false).unwrap();
        run(&mut r, 1.);
        work(&mut r, 1, JailWork::Strike { face: None, full: true, clean: false, glint: false, at: [0., 0.] }).unwrap();
        assert!(kinds(&r).contains(&"ring".to_string()));
    }
    #[test]
    fn with_eight_lumps_out_the_oldest_makes_room_for_the_next() {
        let mut r = two();
        digger(&mut r, 1, 3);
        let mut lay = |r: &mut Room, i: usize| {
            let at = spot(r, -5. + i as f32, 0.3, 0.);
            let lump = r.coal_take(0.15, at, Vector::ZERO).unwrap();
            let tick = r.tick;
            r.jail.work.of.insert(lump, (1, tick));
            run(r, 0.1);
            lump
        };
        let lumps: Vec<usize> = (0..8).map(|i| lay(&mut r, i)).collect();
        for n in 0..8 {
            r.jail.work.faces[3] = FACE_POINTS - 1;
            strike(&mut r, 1, 3, false).unwrap();
            assert_eq!(r.jail.work.faces[3], 0, "piece {n}");
            run(&mut r, 1.);
            assert!(coal(&r).len() <= 8);
        }
        // Six of the old ones lie in the cart, then it is full and the last two are dust.
        assert_eq!(r.jail.work.cart.load, vec![1; 6]);
        assert!(lumps.iter().filter(|l| r.jail.work.of.get(l).is_some_and(|o| o.0 == 1)).count() == 0);
        // The nut and a find never make room.
        let left = coal(&r);
        r.jail.work.nut = Some(left[0]);
        for l in &left[1..] {
            r.jail.finds.out.insert(*l, (1, String::new(), u64::MAX / 2));
        }
        assert!(!r.coal_tidied());
    }
    #[test]
    fn six_lumps_and_the_lever_empty_the_hopper_and_take_fifteen_seconds_off() {
        let mut r = two();
        stand(&mut r, 1, 3.9, -2.2);
        fill(&mut r, 5);
        assert_eq!((r.jail.work.hopper, coal(&r).len()), (5, 0));
        assert_eq!(refused(work(&mut r, 1, JailWork::Lever)), "hopper_not_full");
        fill(&mut r, 1);
        let before = [ends(&r, 1), ends(&r, 2)];
        assert_eq!(refused(work(&mut r, 2, JailWork::Lever)), "out_of_reach");
        work(&mut r, 1, JailWork::Lever).unwrap();
        assert_eq!(r.jail.work.hopper, 0);
        assert!((before[0] - ends(&r, 1) - 15.).abs() < 0.1 && (before[1] - ends(&r, 2) - 15.).abs() < 0.1);
    }
    /// Picks a lump up at one's feet, before the hopper, and looks at its mouth.
    fn carry_to_the_hopper(r: &mut Room, lump: usize, x: f32, z: f32, down: f32) {
        stand(r, 1, x, z);
        let prop = r.snow.lumps[lump].prop;
        let mut seq = 1000;
        let mut look = |r: &mut Room, seconds: f64, pitch: f32| for _ in 0..crate::ticks(seconds) {
            seq += 1;
            r.input(1, Input { seq, yaw: 180., pitch, ..Default::default() }).unwrap();
            r.step();
        };
        look(r, 0.2, 60.);
        r.action(1, Action::PropGrab { prop, point: None }).unwrap();
        look(r, 0.4, 60.);
        look(r, 1.5, down);
        r.action(1, Action::PropRelease).unwrap();
        run(r, 1.);
    }
    #[test]
    fn a_lump_held_against_the_hopper_climbs_over_its_rim() {
        for (x, z, down) in [(2.2, -1.7, 8.), (3.1, -1.7, 8.), (2.7, -1.7, 0.), (2.7, -1.7, 25.), (3.1, -1.8, 8.), (3.1, -1.9, 8.), (3.1, -2.05, 8.)] {
            let mut r = cell();
            let at = spot(&r, x - 0.1, 0.2, z - 0.35);
            let lump = r.coal_take(0.15, at, Vector::ZERO).unwrap();
            run(&mut r, 0.5);
            carry_to_the_hopper(&mut r, lump, x, z, down);
            assert_eq!(r.jail.work.hopper, 1, "from {x} {z}, looking {down} down: lies at {:?}", lies(&r, lump) - spot(&r, 0., 0., 0.));
        }
    }
    #[test]
    fn a_full_hopper_and_the_nut_spring_back_out() {
        let mut r = two();
        fill(&mut r, 6);
        fill(&mut r, 1);
        let left = coal(&r);
        assert_eq!((r.jail.work.hopper, left.len()), (6, 1));
        let at = lies(&r, left[0]) - spot(&r, 0., 0., 0.);
        assert!(at.z > -2.5 && in_cell(at), "back in the mine: {at:?}");
        r.jail.work.nut = Some(left[0]);
        r.jail.work.hopper = 2;
        let to = spot(&r, 2.7, 1.6, -3.25);
        let body = r.snow_body(left[0]);
        r.physics.bodies[body].set_translation(to, true);
        run(&mut r, 1.5);
        assert_eq!((r.jail.work.hopper, r.jail.work.nut), (2, Some(left[0])));
    }
    #[test]
    fn a_lump_thrown_hard_breaks_in_two_but_never_into_a_ninth() {
        let mut r = cell();
        r.jail.work.nut_odds = 0;
        let at = spot(&r, 0., 1.5, 2.);
        let lump = r.coal_take(0.19, at, Vector::new(0., 1., 11.)).unwrap();
        run(&mut r, 1.5);
        assert_eq!(coal(&r).len(), 2, "two pieces");
        assert!(coal(&r).iter().all(|l| r.snow.lumps[*l].r < 0.19));
        assert!(kinds(&r).contains(&"break".to_string()));
        for l in coal(&r) { r.snow_stock(l); }
        for i in 0..7 {
            let at = spot(&r, -6. + i as f32, 0.3, -1.);
            r.coal_take(0.19, at, Vector::ZERO).unwrap();
        }
        r.coal_take(0.19, at, Vector::new(0., 1., 11.)).unwrap();
        run(&mut r, 1.5);
        assert_eq!(coal(&r).len(), 8);
        let _ = lump;
    }
    #[test]
    fn a_lump_dropped_from_the_hands_stays_whole() {
        let mut r = cell();
        let at = spot(&r, 0., 1.5, 2.);
        r.coal_take(0.19, at, Vector::new(1., 0., 1.)).unwrap();
        run(&mut r, 2.);
        assert_eq!(coal(&r).len(), 1);
    }
    fn hear(r: &mut Room) -> Vec<u8> {
        for _ in 0..crate::ticks(60.) {
            if r.jail.work.tune.from != 0 && r.tick >= r.jail.work.tune.over() {
                return r.jail.work.tune.notes.clone();
            }
            r.step();
        }
        panic!("no tune in a minute");
    }
    fn knock(r: &mut Room, note: u8) {
        run(r, 0.4);
        work(r, 1, JailWork::Pipe { pipe: note as usize }).unwrap();
    }
    #[test]
    fn a_tune_repeated_takes_time_off_and_grows_to_six() {
        let mut r = two();
        stand(&mut r, 1, 4.2, 2.6);
        for length in [3, 4, 5, 6, 3] {
            let notes = hear(&mut r);
            assert_eq!(notes.len(), length);
            let before = ends(&r, 2);
            let from = r.tick;
            for n in &notes { knock(&mut r, *n); }
            let spent = (r.tick - from) as f64 / crate::ticks(1.) as f64;
            assert!((before - ends(&r, 2) - spent - 15.).abs() < 0.1, "{length}: {} -> {}", before, ends(&r, 2));
        }
    }
    #[test]
    fn a_wrong_knock_starts_the_same_tune_over() {
        let mut r = two();
        stand(&mut r, 1, 4.2, 2.6);
        let notes = hear(&mut r);
        knock(&mut r, notes[0]);
        assert_eq!(r.jail.work.tune.got, 1);
        let before = ends(&r, 1);
        knock(&mut r, (notes[1] + 1) % 3);
        assert_eq!(r.jail.work.tune.got, 0);
        assert!(before - ends(&r, 1) < 1.);
        run(&mut r, 2.);
        assert_eq!(hear(&mut r), notes);
        assert_eq!(refused(work(&mut r, 1, JailWork::Pipe { pipe: 3 })), "invalid_pipe");
        assert_eq!(refused(work(&mut r, 2, JailWork::Pipe { pipe: 0 })), "out_of_reach");
    }
    #[test]
    fn one_lump_in_ten_is_the_nut_and_never_two_at_once() {
        let mut r = two();
        r.jail.work.nut_odds = 10;
        digger(&mut r, 1, 3);
        let (mut lumps, mut nuts) = (0, 0);
        for _ in 0..600 {
            r.jail.work.faces[3] = FACE_POINTS - 1;
            r.jail.work.struck.clear();
            work(&mut r, 1, blow(3, false)).unwrap();
            lumps += 1;
            nuts += (r.jail.work.falling.pop().unwrap().what == Dug::Nut) as i32;
        }
        assert_eq!(lumps, 600);
        assert!((36..=88).contains(&nuts), "{nuts} of 600");
        r.jail.work.nut_odds = 1;
        for _ in 0..3 {
            r.jail.work.faces[3] = FACE_POINTS - 1;
            r.jail.work.struck.clear();
            work(&mut r, 1, blow(3, false)).unwrap();
        }
        run(&mut r, 1.);
        assert_eq!(coal(&r).len(), 3);
        assert_eq!(r.jail.work.nut, Some(coal(&r)[0]), "the first one only");
    }
    #[test]
    fn the_nut_handed_through_the_hatch_is_cracked_and_takes_thirty_seconds_off() {
        let mut r = two();
        let [x, y, z] = prison_plan().hatch;
        let at = spot(&r, x, y, z + 0.35);
        let nut = r.coal_take(0.12, at, Vector::ZERO).unwrap();
        let plain = r.coal_take(0.15, at + Vector::X * 0.4, Vector::ZERO).unwrap();
        r.jail.work.nut = Some(nut);
        let (before, from) = (ends(&r, 1), r.tick);
        r.step();
        assert!(r.jail.work.nut.is_none() && r.snow.lumps[nut].state == LumpState::Stock && r.snow.lumps[plain].state == LumpState::Coal);
        assert_eq!(r.snapshot()["jail"]["shelf"], json!(true));
        while !kinds(&r).contains(&"crack".to_string()) {
            r.step();
            assert!(r.tick - from < crate::ticks(12.) as u64, "he comes and cracks it");
        }
        let spent = (r.tick - from) as f64 / crate::ticks(1.) as f64;
        assert!((before - ends(&r, 1) - spent - 30.).abs() < 0.1);
        assert_eq!(r.snapshot()["jail"]["shelf"], json!(false));
    }
    #[test]
    fn the_last_one_out_sends_every_lump_home() {
        let mut r = two();
        let before = r.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count();
        digger(&mut r, 1, 3);
        for i in 0..6 {
            let at = spot(&r, -4. + i as f32, 0.3, 0.);
            r.coal_take(0.15, at, Vector::ZERO).unwrap();
        }
        stand(&mut r, 1, 0., 0.);
        let flying = coal(&r)[0];
        let body = r.snow_body(flying);
        r.physics.bodies[body].set_linvel(Vector::new(2., 4., 1.), true);
        let held = r.snow.lumps[coal(&r)[4]].prop;
        r.input(1, Input { seq: 1, pitch: 60., ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop: held, point: None }).unwrap();
        r.jail.work.hopper = 4;
        r.jail.work.faces[2] = 3;
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        r.step();
        assert_eq!(coal(&r).len(), 6, "somebody is still inside");
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 0.1);
        assert!(coal(&r).is_empty() && r.players[&1].grab.is_none());
        assert_eq!(r.snow.lumps.iter().filter(|l| l.state == LumpState::Stock).count(), before);
        assert!(r.jail.work.picks.is_empty() && r.jail.work.hopper == 0 && r.jail.work.faces == [0; 8]);
    }
    #[test]
    fn the_guard_goes_on_with_his_round_while_a_host_still_looks_in() {
        let mut r = cell();
        r.quest_command(prison_tests::HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        run(&mut r, 5.);
        r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        let mut seen = std::collections::BTreeSet::new();
        for _ in 0..30 {
            run(&mut r, 1.);
            assert!(r.players[&prison_tests::HOST].mine);
            let at = r.jail.work.guard_at(r.tick);
            assert!(at[1] < -4.2, "on his side of the bars: {at:?}");
            seen.insert(r.jail.work.guard.from);
        }
        assert!(seen.len() > 3, "he does something else now and then: {seen:?}");
        assert!(r.coal_lumps().is_empty() && r.jail.work.picks.is_empty());
    }
    #[test]
    fn a_host_who_looks_into_an_empty_mine_finds_the_guard_at_his_post() {
        let mut r = prison_tests::evening(1);
        r.quest_command(prison_tests::HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        for _ in 0..12 {
            run(&mut r, 1.);
            assert!(r.jail.work.guard_at(r.tick)[1] < -4.2);
        }
    }
    #[test]
    fn time_up_in_the_middle_of_a_swing_empties_the_hands() {
        let mut r = two();
        digger(&mut r, 1, 3);
        strike(&mut r, 1, 3, true).unwrap();
        r.jail.inside.get_mut(&1).unwrap().until = r.tick + 1;
        run(&mut r, 0.1);
        assert!(!r.jail.work.picks.contains(&1) && !r.players[&1].mine);
        assert_eq!(refused(work(&mut r, 1, blow(3, true))), "not_jailed");
        assert_eq!(r.jail.work.faces[3], 2, "the other one goes on where they were");
    }
    #[test]
    fn a_lump_that_got_out_of_the_mine_goes_home() {
        let mut r = cell();
        let at = spot(&r, 0., 1., -6.);
        let lump = r.coal_take(0.15, at, Vector::ZERO).unwrap();
        run(&mut r, 0.1);
        assert_eq!(r.snow.lumps[lump].state, LumpState::Stock);
    }
    #[test]
    fn the_guard_raps_when_nobody_works_for_forty_seconds() {
        let raps = |digging: bool| {
            let mut r = two();
            digger(&mut r, 1, 3);
            let mut raps = 0;
            for second in 0..100 {
                let last = r.jail.work.guard.state;
                run(&mut r, 1.);
                raps += (r.jail.work.guard.state == Guard::Rap && last != Guard::Rap) as i32;
                if digging && second % 20 == 0 {
                    work(&mut r, 1, blow(3, false)).unwrap();
                }
            }
            raps
        };
        assert!((1..=2).contains(&raps(false)), "{}", raps(false));
        assert_eq!(raps(true), 0);
    }
    #[test]
    fn the_guard_answers_the_mug_a_visiting_host_and_the_door() {
        let seen = |r: &mut Room, what: Guard| (0..crate::ticks(12.)).any(|_| { r.step(); r.jail.work.guard.state == what });
        let mut r = two();
        run(&mut r, 8.);
        stand(&mut r, 1, 0., -3.4);
        work(&mut r, 1, JailWork::Rattle).unwrap();
        assert!(seen(&mut r, Guard::Stamp));
        r.quest_command(prison_tests::HOST, QuestCommand::Visit { room: "prison".into() }).unwrap();
        assert!(seen(&mut r, Guard::Salute));
        assert_eq!(r.jail.work.guard.target, prison_tests::HOST);
        run(&mut r, 8.);
        r.jail.inside.get_mut(&2).unwrap().until = r.tick + crate::ticks(6.) as u64;
        assert!(seen(&mut r, Guard::Door));
        assert!(kinds(&r).contains(&"bell".to_string()));
    }
    #[test]
    fn both_characters_do_the_same_on_the_same_evening() {
        let watch = || {
            let mut r = two();
            let mut seen = Vec::new();
            for _ in 0..120 {
                run(&mut r, 1.);
                let s = r.snapshot();
                seen.push(format!("{} {} {}", s["jail"]["guard"], s["jail"]["mouse"], s["jail"]["tune"]));
            }
            seen
        };
        let (a, b) = (watch(), watch());
        assert_eq!(a, b);
        let mut distinct = a.clone();
        distinct.dedup();
        assert!(distinct.len() > 15, "they are busy: {}", distinct.len());
    }
    #[test]
    fn the_mouse_king_talks_points_claps_and_hides() {
        let mut r = two();
        stand(&mut r, 1, 4.4, 1.2);
        let mut lines = std::collections::BTreeSet::new();
        for _ in 0..30 {
            run(&mut r, 1.);
            // On a world that has the king alive five questions in a quarter of a minute offend him, and he answers nobody who
            // offends him (prison_king_tests.rs); older mods see him silent for that long. Here it is his answers that count.
            r.jail.king.pesters.clear();
            work(&mut r, 1, JailWork::Talk).unwrap();
            assert_eq!(r.jail.work.mouse.state, Mouse::Talk);
            assert!(lines.insert(r.jail.work.mouse.arg) || lines.len() > 3);
        }
        assert!(lines.len() >= 8 && lines.iter().all(|l| (0..MOUSE_LINES).contains(l)), "{lines:?}");
        r.jail.work.tune.again = u64::MAX;
        run(&mut r, 6.);
        digger(&mut r, 1, 5);
        for _ in 0..6 {
            strike(&mut r, 1, 5, true).unwrap();
        }
        assert_eq!((r.jail.work.mouse.state, r.jail.work.mouse.arg), (Mouse::Point, 5));
        strike(&mut r, 1, 5, true).unwrap();
        assert_eq!(r.jail.work.mouse.state, Mouse::Clap);
        r.jail.work.hopper = 6;
        stand(&mut r, 1, 3.9, -2.2);
        work(&mut r, 1, JailWork::Lever).unwrap();
        assert_eq!(r.jail.work.mouse.state, Mouse::Hide);
    }
    #[test]
    fn small_things_are_within_reach_and_marks_stay_for_the_evening() {
        let mut r = two();
        stand(&mut r, 1, 0., 2.);
        for k in [JailWork::Rattle, JailWork::Shake, JailWork::Tally { at: [0., 0.] }, JailWork::Talk, JailWork::Lever] {
            assert_eq!(refused(work(&mut r, 1, k.clone())), "out_of_reach", "{k:?}");
        }
        stand(&mut r, 1, -7.2, 0.4);
        for i in 0..70 {
            run(&mut r, 0.5);
            work(&mut r, 1, JailWork::Tally { at: [i as f32 / 100., 0.2] }).unwrap();
        }
        assert_eq!(refused(work(&mut r, 1, JailWork::Tally { at: [0., 0.] })), "too_soon");
        run(&mut r, 0.5);
        for at in [[1.2, 0.], [0., -1.2], [f32::NAN, 0.]] {
            assert_eq!(refused(work(&mut r, 1, JailWork::Tally { at })), "invalid_mark");
        }
        assert_eq!(r.jail.work.tally.len(), 60);
        for actor in [1, 2] {
            r.quest_command(prison_tests::HOST, QuestCommand::JailFree { actor }).unwrap();
        }
        run(&mut r, 1.);
        assert_eq!(r.jail.work.tally.len(), 60);
        r.quest_command(prison_tests::HOST, QuestCommand::Reset).unwrap();
        assert!(r.jail.work.tally.is_empty());
    }
    #[test]
    fn the_commands_read_as_the_mod_sends_them() {
        for (text, want) in [
            (r#"{"action":"quest","command":{"do":"jail_work","k":{"op":"strike","face":3,"full":true}}}"#, JailWork::Strike { face: Some(3), full: true, clean: false, glint: false, at: [0., 0.] }),
            (r#"{"action":"quest","command":{"do":"jail_work","k":{"op":"strike","full":false}}}"#, JailWork::Strike { face: None, full: false, clean: false, glint: false, at: [0., 0.] }),
            (r#"{"action":"quest","command":{"do":"jail_work","k":{"op":"strike","face":2,"full":true,"clean":true,"glint":true,"at":[0.25,-0.5]}}}"#, JailWork::Strike { face: Some(2), full: true, clean: true, glint: true, at: [0.25, -0.5] }),
            (r#"{"action":"quest","command":{"do":"jail_work","k":{"op":"pick","on":true}}}"#, JailWork::Pick { on: true }),
            (r#"{"action":"quest","command":{"do":"jail_work","k":{"op":"tally","at":[0.5,0.1]}}}"#, JailWork::Tally { at: [0.5, 0.1] }),
        ] {
            let Action::Quest { command: QuestCommand::JailWork { k } } = serde_json::from_str(text).unwrap() else { panic!("{text}") };
            assert_eq!(k, want);
        }
    }
}
