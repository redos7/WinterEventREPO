#[cfg(test)]
mod prison_dice_tests {
    use super::prison_tests::{evening, jail, run, HOST};
    use super::*;

    fn table(guests: i32) -> Room {
        let mut r = evening(guests);
        for a in 1..=guests {
            jail(&mut r, a, 600).unwrap();
            stand(&mut r, a);
        }
        run(&mut r, 0.2);
        r
    }
    fn stand(r: &mut Room, actor: i32) {
        let [x, _, z] = prison_plan().life.dice;
        let (body, at) = (r.players[&actor].body, r.map.point(PRISON_AT) + Vector::new(x - 1., 0.9, z + (actor - 1) as f32 * 0.7));
        r.physics.bodies[body].set_translation(at, true);
        r.step();
    }
    fn throw(r: &mut Room, actor: i32) -> Result<()> {
        stand(r, actor);
        r.quest_command(actor, QuestCommand::JailWork { k: JailWork::Dice })
    }
    fn why(what: Result<()>) -> String {
        what.expect_err("should have been refused").to_string()
    }

    #[test]
    fn a_lump_out_of_the_cart_is_lost_or_comes_back() {
        let mut r = table(1);
        assert_eq!(why(throw(&mut r, 1)), "no_stake");
        let (mut won, mut lost) = (0, 0);
        for _ in 0..24 {
            r.jail.work.event = Event { due: u64::MAX, ..Default::default() };
            for lump in r.coal_lumps() { r.coal_home(lump); }
            r.jail.work.falling.clear();
            r.jail.work.cart.load = vec![0, 1];
            throw(&mut r, 1).unwrap();
            assert_eq!(r.jail.work.cart.load, [0], "one of them is the stake");
            let d = r.jail.work.dice.clone().unwrap();
            assert_eq!(why(throw(&mut r, 1)), "mouse_busy");
            let last = *d.rolls.last().unwrap();
            assert!(d.rolls.iter().flatten().all(|n| (1..=6).contains(n)) && d.rolls.len() <= DICE_AGAIN + 1);
            assert!(d.rolls[..d.rolls.len() - 1].iter().all(|q| q[0] + q[1] == q[2] + q[3]) && last[0] + last[1] != last[2] + last[3]);
            // Nothing before the last die lies still.
            run(&mut r, DICE_LAID + DICE_THROW * d.rolls.len() as f64 - 0.2);
            assert!(r.coal_lumps().contains(&d.lump) && r.physics.bodies[r.snow_body(d.lump)].is_fixed());
            run(&mut r, 0.4);
            if d.won() {
                won += 1;
                assert!(r.snow.lumps[d.lump].state == LumpState::Coal && !r.physics.bodies[r.snow_body(d.lump)].is_fixed());
                assert!(r.jail.work.mouse.state == Mouse::Hide, "beaten, he hides his face: {:?}", r.jail.work.mouse.state);
            } else {
                lost += 1;
                assert!(r.snow.lumps[d.lump].state == LumpState::Stock && r.jail.work.mouse.state == Mouse::Tease, "{:?}", r.jail.work.mouse.state);
            }
            run(&mut r, DICE_AFTER + DICE_SULKS);
            assert!(r.jail.work.dice.is_none());
        }
        assert!(won > 4 && lost > 4, "{won} won, {lost} lost");
    }
    #[test]
    fn the_odds_are_even() {
        let mut r = table(1);
        let (mut won, mut again) = (0, 0);
        for _ in 0..4000 {
            r.jail.work.event = Event { due: u64::MAX, ..Default::default() };
            r.jail.work.cart.load = vec![0];
            r.jail.work.dice = None;
            for lump in r.coal_lumps() { r.coal_home(lump); }
            r.dice_begin(1).unwrap();
            let d = r.jail.work.dice.as_ref().unwrap();
            won += d.won() as u32;
            again += (d.rolls.len() > 1) as u32;
        }
        assert!((1880..2120).contains(&won), "{won} of 4000");
        assert!((360..540).contains(&again), "about one in nine is thrown again: {again}");
    }
    #[test]
    fn the_lump_in_the_hands_is_the_stake_and_nobody_takes_it_off_the_box() {
        let mut r = table(2);
        r.jail.work.cart.load = vec![2; 3];
        let lump = r.coal_take(0.17, r.map.point(PRISON_AT) + Vector::new(3.8, 0.9, 0.9), Vector::ZERO).unwrap();
        let prop = r.snow.lumps[lump].prop;
        stand(&mut r, 1);
        let seq = r.players[&1].last_seq + 1;
        r.input(1, Input { seq, ..Default::default() }).unwrap();
        let input = r.players[&1].input.clone().unwrap();
        r.players.get_mut(&1).unwrap().grab = Some(Grab { prop, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw: input.yaw, rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        r.quest_command(1, QuestCommand::JailWork { k: JailWork::Dice }).unwrap();
        assert!(r.players[&1].grab.is_none() && r.jail.work.cart.load.len() == 3 && r.jail.work.dice.as_ref().unwrap().lump == lump);
        run(&mut r, 1.);
        let seq = r.players[&2].last_seq + 1;
        r.input(2, Input { seq, ..Default::default() }).unwrap();
        assert_eq!(r.action(2, Action::PropGrab { prop, point: None }).unwrap_err(), "fixed_prop");
    }
    #[test]
    fn a_nut_or_a_find_is_no_stake() {
        let mut r = table(1);
        let lump = r.coal_take(0.11, r.map.point(PRISON_AT) + Vector::new(3.8, 0.9, 0.9), Vector::ZERO).unwrap();
        r.jail.work.nut = Some(lump);
        let prop = r.snow.lumps[lump].prop;
        r.players.get_mut(&1).unwrap().grab = Some(Grab { prop, local_point: Vector::ZERO, surface: Vector::ZERO, distance: 1., yaw: 0., rotation: Rotation::IDENTITY, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        r.jail.work.cart.load = vec![0];
        assert_eq!(why(r.quest_command(1, QuestCommand::JailWork { k: JailWork::Dice })), "no_stake");
    }
    #[test]
    fn whoever_wins_is_paid_in_nothing_that_counts() {
        let mut r = table(1);
        for pays in [Pays::Spoon, Pays::Flourish, Pays::Secret] {
            r.jail.work.event = Event { due: u64::MAX, ..Default::default() };
            r.jail.work.cart.load = vec![0];
            for lump in r.coal_lumps() { r.coal_home(lump); }
            throw(&mut r, 1).unwrap();
            let left = r.jail.inside[&1].until;
            let blocks = r.jail.finds.blocks.clone();
            let d = r.jail.work.dice.as_mut().unwrap();
            (d.rolls, d.pays) = (vec![[6, 5, 1, 1]], pays);
            run(&mut r, DICE_LAID + DICE_THROW + DICE_SULKS + 0.1);
            let told: Vec<&str> = r.jail.work.events.iter().map(|e| e.2).collect();
            match pays {
                Pays::Spoon => assert!(told.contains(&"spoon") && r.jail.work.falling.len() == 1, "{told:?}"),
                Pays::Flourish => assert!(told.contains(&"flourish") && r.jail.work.mouse.state == Mouse::Knock && r.jail.work.mouse.arg == KNOCK_FLOURISH),
                _ => assert!(told.contains(&"secret") && r.jail.work.mouse.state == Mouse::Talk && r.jail.work.mouse.arg >= SECRETS_FROM),
            }
            assert_eq!(r.jail.inside[&1].until, left);
            assert_eq!(r.jail.finds.blocks, blocks, "nobody's pick grows for it");
            run(&mut r, 4.5);
        }
    }
    #[test]
    fn a_round_goes_on_without_the_one_who_began_it_and_ends_with_the_mine() {
        let mut r = table(2);
        r.jail.work.cart.load = vec![0, 0];
        throw(&mut r, 1).unwrap();
        r.quest_command(HOST, QuestCommand::JailFree { actor: 1 }).unwrap();
        run(&mut r, 13.);
        assert!(r.jail.work.dice.is_none());
        r.jail.work.event = Event { due: u64::MAX, ..Default::default() };
        r.jail.work.cart.load = vec![0];
        throw(&mut r, 2).unwrap();
        r.quest_command(HOST, QuestCommand::JailFree { actor: 2 }).unwrap();
        run(&mut r, 0.2);
        assert!(r.jail.work.dice.is_none() && r.snow.lumps.iter().all(|l| l.state != LumpState::Coal));
    }
    #[test]
    fn a_tune_he_was_knocking_waits_for_the_dice() {
        let mut r = table(1);
        r.jail.work.cart.load = vec![0];
        r.jail.work.tune.from = r.tick;
        throw(&mut r, 1).unwrap();
        let rolls = r.jail.work.dice.as_ref().unwrap().rolls.len() as f64;
        for _ in 0..crate::ticks(DICE_LAID + DICE_THROW * rolls) {
            r.step();
            assert_eq!(r.jail.work.tune.from, 0);
        }
        run(&mut r, 8.);
        assert!(r.jail.work.tune.from > 0, "and comes afterwards");
    }
}
