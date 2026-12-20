#[cfg(test)]
mod train_ticket_tests {
    use super::*;
    use FestiveMode::{Activate, Store, Take};

    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("tickets".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "Buyer".into()).unwrap();
        r.join(2, "Guest".into()).unwrap();
        let [x, _, z] = r.map.rail_stations[0];
        let at = r.map.point([x - 0.74, 1., z + 0.8]);
        r.physics.bodies[r.players[&1].body].set_translation(at, true);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        r
    }

    fn buy(r: &mut Room) -> Result<usize> {
        let order = json!({"action":"festive_buy","physical":true,"kind":5});
        r.action(1, serde_json::from_value(order).unwrap())?;
        Ok(r.festive.items.values().find(|i| i.kind == TRAIN_TICKET).unwrap().prop)
    }

    fn ticket(prop: usize, mode: FestiveMode, slot: usize) -> Action {
        Action::FestiveUse { kind: TRAIN_TICKET, mode: Some(mode), prop: Some(prop), slot: Some(slot) }
    }

    fn grab(r: &mut Room, actor: i32, prop: usize) {
        // Let the new dynamic body enter the scene query before aiming at it.
        r.step();
        r.step();
        let p = &r.players[&actor];
        let d = r.physics.bodies[r.props[prop].body].translation() - r.eye(p);
        r.input(actor, Input {
            seq: p.last_seq + 1, yaw: d.x.atan2(d.z).to_degrees(),
            pitch: (-d.y).atan2(d.x.hypot(d.z)).to_degrees(), ..Default::default()
        }).unwrap();
        r.action(actor, Action::PropGrab { prop, point: None }).unwrap();
    }

    #[test]
    fn only_the_ticket_window_accepts_one_coin_for_a_physical_ticket() {
        let mut r = room();
        let station = r.map.point(r.map.rail_stations[0]);
        let stall = r.map.point(r.map.stall.as_ref().unwrap().counter);
        for at in [station - Vector::Z * 0.8, stall] {
            r.physics.bodies[r.players[&2].body].set_translation(at, true);
            for physical in [true, false] {
                assert!(r.action(2, Action::FestiveBuy { kind: TRAIN_TICKET, physical }).is_err());
            }
        }
        assert!(r.action(1, Action::FestiveBuy { kind: 0, physical: true }).is_err());
        assert!(r.action(1, Action::FestiveBuy { kind: TRAIN_TICKET, physical: false }).is_err());
        let shortcut = json!({"action":"festive_use","kind":5,"mode":"use"});
        assert!(r.action(1, serde_json::from_value(shortcut).unwrap()).is_err());
        assert_eq!((r.tokens(1), r.tokens(2)), (3, 3));
        assert!(r.festive.items.is_empty() && r.festive.bags.is_empty());
        r.token_spend(1).unwrap();
        r.token_spend(1).unwrap();
        let prop = buy(&mut r).unwrap();
        assert_eq!(r.tokens(1), 0);
        assert_eq!(buy(&mut r).unwrap_err(), "no_tokens");
        assert_eq!(r.festive.items.len(), 1);
        assert_eq!(r.map.festive_kind(prop), Some(TRAIN_TICKET));
        let body = &r.physics.bodies[r.props[prop].body];
        assert_eq!(body.body_type(), RigidBodyType::Dynamic);
        assert!(body.translation().distance(station) < 2.);
    }

    #[test]
    fn only_the_holder_can_store_and_only_the_owner_can_retrieve_a_ticket() {
        let mut r = room();
        // A host gift numbered 5 is a drink. It shares slot capacity with the ticket.
        r.set_role(2, StageRole::Host).unwrap();
        let gift = json!({"action":"quest","command":{"do":"gift","kind":5,"to":"player","actor":1,"press":1}});
        r.action(2, serde_json::from_value(gift).unwrap()).unwrap();
        let prop = buy(&mut r).unwrap();
        assert_eq!(r.action(1, ticket(prop, Activate, 0)).unwrap_err(), "not_holding_item");
        grab(&mut r, 1, prop);
        let fake = json!({"action":"festive_use","kind":0,"prop":prop,"mode":"activate"});
        assert_eq!(r.action(1, serde_json::from_value(fake).unwrap()).unwrap_err(), "invalid_festive");
        assert_eq!(r.action(2, ticket(prop, Activate, 0)).unwrap_err(), "not_holding_item");
        assert_eq!(r.action(1, ticket(prop, Store, 0)).unwrap_err(), "slot_full");
        r.action(1, ticket(prop, Store, 1)).unwrap();
        let item = &r.festive.items[&prop];
        assert_eq!((item.owner, item.slot), (1, 1));
        assert!(r.players[&1].grab.is_none() && r.physics.bodies[r.props[prop].body].is_fixed());
        assert_eq!(r.action(2, Action::PropGrab { prop, point: None }).unwrap_err(), "no_item");
        assert_eq!(r.action(2, ticket(prop, Take, 1)).unwrap_err(), "slot_changed");
        assert_eq!(r.action(1, ticket(prop, Take, 0)).unwrap_err(), "slot_changed");
        assert!(r.action(1, ticket(prop, Activate, 1)).is_err());
        let seq = r.players[&1].last_seq + 1;
        r.input(1, Input { seq, ..Default::default() }).unwrap();
        r.action(1, ticket(prop, Take, 1)).unwrap();
        assert_eq!(r.action(1, ticket(prop, Take, 1)).unwrap_err(), "slot_changed");
        grab(&mut r, 1, prop);
        r.players.get_mut(&1).unwrap().wing = Some(0);
        assert_eq!(r.action(1, ticket(prop, Activate, 0)).unwrap_err(), "ticket_in_quest");
        assert_eq!(r.players[&1].grab.as_ref().unwrap().prop, prop);
        assert!(!r.activities.riding(&1));
        r.players.get_mut(&1).unwrap().wing = None;
        let old_warp = r.players[&1].warp;
        r.action(1, ticket(prop, Activate, 0)).unwrap();
        assert_eq!(r.players[&1].warp, old_warp.wrapping_add(1));
        assert!(r.activities.berths.contains(&1));
        assert!(r.players[&1].grab.is_none() && !r.festive.items.contains_key(&prop));
        assert_eq!(r.gift_in_slot(1, 0).unwrap().kind, 5);
        assert_eq!(r.tokens(1), 2);
    }

    #[test]
    fn simultaneous_orders_need_separate_spaces_and_shared_hands_cannot_redeem() {
        let mut r = room();
        let next = r.physics.bodies[r.players[&1].body].translation() + Vector::X * 0.75;
        r.physics.bodies[r.players[&2].body].set_translation(next, true);
        let order = || Action::FestiveBuy { kind: TRAIN_TICKET, physical: true };
        let prop = buy(&mut r).unwrap();
        r.action(1, order()).unwrap();
        r.action(1, order()).unwrap();
        assert_eq!(r.action(2, order()).unwrap_err(), "counter_full");
        assert_eq!((r.tokens(1), r.tokens(2)), (0, 3));
        let spots: Vec<_> = r.festive.items.keys().map(|&i| r.physics.bodies[r.props[i].body].translation()).collect();
        assert_eq!(spots.len(), 3);
        for (i, at) in spots.iter().enumerate() {
            assert!(spots[..i].iter().all(|other| at.distance(*other) >= TICKET_SIZE[0]));
        }
        for _ in 0..crate::ticks(0.5) { r.step(); }
        let y = r.physics.bodies[r.props[prop].body].translation().y - r.map.origin[1];
        assert!((y - 1.265).abs() < 0.02, "resting height {y}");
        grab(&mut r, 1, prop);
        grab(&mut r, 2, prop);
        assert_eq!(r.action(1, ticket(prop, Activate, 0)).unwrap_err(), "shared_item");
        assert_eq!(r.action(2, ticket(prop, Store, 0)).unwrap_err(), "shared_item");
        assert_eq!(r.prop_holders(prop).count(), 2);
    }

    #[test]
    fn a_full_express_preserves_the_ticket_until_a_berth_opens() {
        let mut r = room();
        for berth in 0..r.activities.berths.len() {
            let actor = berth as i32 + 2;
            if actor > 2 { r.join(actor, format!("rider {actor}")).unwrap(); }
            let at = r.map.point(r.activities.rider(&r.map, berth).0.to_array());
            r.physics.bodies[r.players[&actor].body].set_translation(at, true);
            r.action(actor, Action::Board { berth }).unwrap();
        }
        r.action(2, Action::Property {
            key: "StarlightCabaret.loop.direction".into(), expected: json!(0), value: json!(-2)
        }).unwrap();
        let prop = buy(&mut r).unwrap();
        for _ in 0..crate::ticks(1.) { r.step(); }
        assert!(r.activities.speed > 0.12);
        grab(&mut r, 1, prop);
        let mut riders = r.activities.berths;
        assert_eq!(r.action(1, ticket(prop, Activate, 0)).unwrap_err(), "train_full");
        assert_eq!(r.activities.berths, riders);
        assert_eq!(r.players[&1].grab.as_ref().unwrap().prop, prop);
        assert!(r.festive.items.contains_key(&prop));
        let berth = 7;
        r.leave(riders[berth]).unwrap();
        assert_eq!(r.action(1, Action::Board { berth }).unwrap_err(), "train_moving");
        let redeem = || serde_json::from_value(json!({"action":"festive_use","kind":5,"mode":"activate","prop":prop})).unwrap();
        r.action(1, redeem()).unwrap();
        riders[berth] = 1;
        assert_eq!(r.activities.berths, riders);
        assert_eq!(r.activities.boarded_at, r.tick);
        assert!(r.players[&1].grab.is_none() && r.players[&1].hand_prop.is_none());
        assert!(r.physics.bodies[r.props[prop].body].is_fixed() && !r.festive.items.contains_key(&prop));
        assert!(r.action(1, redeem()).is_err());
        assert_eq!(r.tokens(1), 2);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        let at = r.map.point(r.activities.rider(&r.map, berth).0.to_array());
        let body = &r.physics.bodies[r.players[&1].body];
        assert!(body.is_kinematic() && body.translation().distance(at) < 0.5);
    }
}
