// Small, server-owned consumables. No client-supplied price, position or lifetime.
const FESTIVE_PRICES: [u32; 3] = [1, 2, 1];
#[derive(Default)]
struct FestiveShop {
    bags: BTreeMap<i32, [u8; 3]>,
    cooldown: BTreeMap<i32, u64>,
    events: Vec<FestiveEvent>,
    serial: u64,
}
#[derive(serde::Serialize)]
struct FestiveEvent { id: u64, actor: i32, kind: usize, at: [f32; 3], start: u64, until: u64 }
impl Room {
    fn festive_buy(&mut self, actor: i32, kind: usize) -> Result<()> {
        let price = *FESTIVE_PRICES.get(kind).ok_or("invalid_festive")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let stall = self.map.stall.as_ref().ok_or("no_stall")?;
        if p.seat.is_some() || p.tumble.is_some() || self.physics.bodies[p.body].translation().distance(self.map.point(stall.counter)) > STALL_REACH { return Err("out_of_reach".into()); }
        if self.festive.bags.get(&actor).map_or(0, |b| b.iter().map(|n| *n as u32).sum::<u32>()) >= 6 { return Err("bag_full".into()); }
        if self.tokens(actor) < price { return Err("no_tokens".into()); }
        for _ in 0..price { self.token_spend(actor)?; }
        self.festive.bags.entry(actor).or_default()[kind] += 1;
        self.revision += 1;
        Ok(())
    }
    fn festive_use(&mut self, actor: i32, kind: usize) -> Result<()> {
        if kind >= 3 { return Err("invalid_festive".into()); }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.tumble.is_some() || p.role.flying { return Err("cannot_use".into()); }
        if self.festive.cooldown.get(&actor).is_some_and(|until| *until > self.tick) { return Err("festive_cooldown".into()); }
        if self.festive.events.len() >= 24 { return Err("festive_busy".into()); }
        let bag = self.festive.bags.get_mut(&actor).ok_or("no_item")?;
        if bag[kind] == 0 { return Err("no_item".into()); }
        bag[kind] -= 1;
        self.festive.serial += 1;
        let until = self.tick + crate::ticks(if kind == 1 { 12. } else { 2.5 });
        self.festive.events.push(FestiveEvent { id: self.festive.serial, actor, kind, at: (self.physics.bodies[p.body].translation() + Vector::Y * 0.7).to_array(), start: self.tick, until });
        self.festive.cooldown.insert(actor, until);
        self.revision += 1;
        Ok(())
    }
    fn festive_leave(&mut self, actor: i32) {
        // Unused goods are refunded before the existing persistent purse is saved.
        if let Some(bag) = self.festive.bags.remove(&actor) {
            let refund: u32 = bag.iter().zip(FESTIVE_PRICES).map(|(n,p)| *n as u32 * p).sum();
            if let Some(score) = self.quest.scores.get_mut(&actor) { score.spent = score.spent.saturating_sub(refund); }
        }
        self.festive.cooldown.remove(&actor);
        self.festive.events.retain(|e| e.actor != actor);
    }
    fn festive_snapshot(&self) -> Value {
        json!({"bags":self.festive.bags.iter().map(|(a,b)| json!({"actor":a,"counts":b})).collect::<Vec<_>>(),"events":self.festive.events,"prices":FESTIVE_PRICES})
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
    #[test] fn prices_inventory_and_atomic_failure() {
        let mut r=room(); assert_eq!(r.tokens(1),3);
        r.action(1,Action::FestiveBuy{kind:1}).unwrap(); assert_eq!(r.tokens(1),1);
        assert_eq!(r.action(1,Action::FestiveBuy{kind:1}).unwrap_err(),"no_tokens");
        assert_eq!(r.festive.bags[&1],[0,1,0]); assert_eq!(r.tokens(1),1);
        assert!(r.action(1,Action::FestiveBuy{kind:99}).is_err()); assert_eq!(r.tokens(1),1);
    }
    #[test] fn use_is_consumed_once_and_rate_limited() {
        let mut r=room(); r.action(1,Action::FestiveBuy{kind:0}).unwrap(); r.action(1,Action::FestiveBuy{kind:0}).unwrap();
        r.action(1,Action::FestiveUse{kind:0}).unwrap(); assert!(r.action(1,Action::FestiveUse{kind:0}).is_err());
        assert_eq!(r.festive.bags[&1],[1,0,0]); assert_eq!(r.festive.events.len(),1);
        r.tick+=crate::ticks(3.); r.action(1,Action::FestiveUse{kind:0}).unwrap();
        r.tick+=crate::ticks(3.); assert_eq!(r.action(1,Action::FestiveUse{kind:0}).unwrap_err(),"no_item");
    }
    #[test] fn distance_and_refund() {
        let mut r=room(); r.action(1,Action::FestiveBuy{kind:1}).unwrap();
        let b=r.players[&1].body; r.physics.bodies[b].set_translation(Vector::ZERO,true);
        assert_eq!(r.action(1,Action::FestiveBuy{kind:0}).unwrap_err(),"out_of_reach");
        r.festive_leave(1); assert_eq!(r.tokens(1),3); assert!(r.festive.bags.is_empty());
    }
    #[test] fn bag_limit_and_unused_refund_survive_reconnect() {
        let mut r=room(); r.quest.scores.entry(1).or_insert(Score { name:"Buyer".into(),..Default::default() }).coins=20;
        for _ in 0..6 {r.action(1,Action::FestiveBuy{kind:2}).unwrap();}
        let balance=r.tokens(1);assert_eq!(r.action(1,Action::FestiveBuy{kind:0}).unwrap_err(),"bag_full");assert_eq!(r.tokens(1),balance);
        r.action(1,Action::FestiveUse{kind:2}).unwrap();r.leave(1).unwrap();r.join(2,"Buyer".into()).unwrap();
        assert_eq!(r.tokens(2),22,"only the consumed item remains paid after reconnect");assert!(r.festive.events.is_empty());
    }
    #[test] fn global_effect_budget_and_expiry() {
        let mut r=room();r.action(1,Action::FestiveBuy{kind:0}).unwrap();
        for id in 0..24 { r.festive.events.push(FestiveEvent{id,actor:99,kind:0,at:[0.;3],start:0,until:1}); }
        assert_eq!(r.action(1,Action::FestiveUse{kind:0}).unwrap_err(),"festive_busy");assert_eq!(r.festive.bags[&1][0],1);
        r.step();assert!(r.festive.events.is_empty());r.action(1,Action::FestiveUse{kind:0}).unwrap();
    }

}
