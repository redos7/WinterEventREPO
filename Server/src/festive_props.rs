// Paid, physical goods. Prop indices are stable across the motion stream, full snapshots,
// and inventory transitions. Only state in this map represents a purchased unit.
// Firecrackers and booking-window tickets have their own pools at the end of the stream.
const FESTIVE_KINDS: [&str; 6] = ["festive_popper", "festive_sparkler", "festive_confetti", "festive_marshmallow", "festive_firecracker", "festive_train_ticket"];
const FESTIVE_STOCKED: usize = 4;
const FESTIVE_SLOTS: usize = 3;
const FESTIVE_PER_KIND: usize = 6;
// Model bounds measured in metres from the shipped GLBs. The wire's minimum diameter
// is 5 cm, which also makes the thin sparkler practical to pick up with the grabber.
const FESTIVE_EXTENTS: [[f32; 2]; 5] = [[0.116, 0.055], [0.181, 0.025], [0.076, 0.051], [0.201, 0.052], PETARD_EXTENT];
// Nozzle, burning tip, open packet, and sugar relative to each model's bounds centre.
const FESTIVE_OUTLET: [f32; 5] = [0.116, 0.179, 0.069, 0.141, PETARD_FUSE_TIP];

#[derive(Serialize)]
struct FestiveItem {
    prop: usize,
    kind: usize,
    owner: i32, // nonzero only in inventory; the prop stream carries the grabber's identity
    slot: i32,
    world_tick: u64, // wait for a physics sample at least this recent before showing the prop
    toasted: bool,
    roast_start: Option<u64>,
    #[serde(skip)] cook: i32,
}

impl Map {
    fn lay_festive(&mut self) {
        let Some(stall) = &self.stall else { return };
        // Append after the snow to keep all previous ids stable, even for older clients.
        let sets = (FESTIVE_PROPS_CAP.saturating_sub(self.props.len()) / FESTIVE_STOCKED).min(FESTIVE_PER_KIND);
        for n in 0..sets {
            for (kind, &name) in FESTIVE_KINDS.iter().enumerate().take(FESTIVE_STOCKED) {
                let [h, r] = FESTIVE_EXTENTS[kind];
                let shape = if kind == CONFETTI { PropShape::Box { size: [0.102, 2.*h, 0.070] } }
                    else { PropShape::Cylinder { half_height: h, radius: r } };
                self.props.push(PropDef {
                    kind: name.into(), shape, mass: 0.3,
                    position: [stall.stock[0] + (n as f32 - 2.5)*0.28, stall.stock[1]-0.8, stall.stock[2] + kind as f32*0.28],
                    rotation: prop_identity(), pushable: true, friction: 0.8, restitution: 0.05,
                });
            }
        }
    }
    fn festive_kind(&self, prop: usize) -> Option<usize> {
        let name = &self.props.get(prop)?.kind;
        FESTIVE_KINDS.iter().position(|&k| k == name)
    }
}

impl Room {
    fn festive_place(&mut self, prop: usize, pose: Pose, in_world: bool) {
        let p = &mut self.props[prop];
        p.still = 0;
        let b = &mut self.physics.bodies[p.body];
        b.set_body_type(if in_world { RigidBodyType::Dynamic } else { RigidBodyType::Fixed }, true);
        b.set_position(pose, true);
        b.set_linvel(Vector::ZERO, true);
        b.set_angvel(Vector::ZERO, true);
    }
    fn festive_park(&mut self, prop: usize) {
        // Clear both the grab and the 3s prediction sample: the parked body's underground
        // pose must not be interpreted as the trajectory of a dropped or consumed item.
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) { p.grab = None; }
            if p.hand_prop.is_some_and(|(h,_)| h == prop) { p.hand_prop = None; }
        }
        self.festive_place(prop, self.props[prop].home, false);
    }
    fn festive_stock(&mut self) {
        for i in 0..self.props.len() {
            if self.map.festive_kind(i).is_some() { self.festive_park(i); }
        }
    }
    fn festive_reset_props(&mut self) {
        // Admin reset touches the world only. A slotted purchase keeps its owner and state.
        self.festive.items.retain(|_, item| item.owner != 0);
        self.festive.events.retain(|e| e.prop.is_none());
        self.festive_stock();
    }
    fn festive_drop_slots(&mut self, actor: i32) {
        let Some(p) = self.players.get(&actor) else { return };
        let at = self.physics.bodies[p.body].translation();
        let owned: Vec<_> = self.festive.items.values().filter(|i| i.owner == actor).map(|i| (i.prop, i.slot)).collect();
        for (prop, slot) in owned {
            let i = self.festive.items.get_mut(&prop).unwrap();
            i.owner = 0; i.slot = -1; i.world_tick = self.tick;
            // Drop inside the space the departing capsule has just vacated.
            self.festive_place(prop, Pose::from_translation(at + Vector::X * ((slot-1) as f32 * 0.14)), true);
        }
    }
    fn festive_order(&mut self, actor: i32, kind: usize) -> Result<()> {
        if kind == TRAIN_TICKET { return self.train_ticket_order(actor); }
        let price = *FESTIVE_PRICES.get(kind).ok_or("invalid_festive")?;
        let stall = self.map.stall.as_ref().ok_or("no_stall")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        if p.seat.is_some() || p.tumble.is_some() || at.distance(self.map.point(stall.counter)) > STALL_REACH {
            return Err("out_of_reach".into());
        }
        // The host's gift pool (festive_gifts.rs) is not for sale.
        let free = (0..self.props.len()).find(|&i| self.map.festive_kind(i) == Some(kind) && !self.festive.items.contains_key(&i) && !self.map.gift_pool.goods.contains(&i));
        // 2.34.28 (RED: a sparkler for everyone in a full room): the physical sparklers are few (prop ids are one byte on
        // the wire), so once they are all out the stall sells hand sparklers at the same price: a unit in the bag,
        // without a prop, lit at a flame and burnt in the hand (festive.rs). There is no end to those.
        if free.is_none() && kind == SPARKLER { return self.festive_buy(actor, kind); }
        let prop = free.ok_or("festive_sold_out")?;
        if kind == PETARD { self.petard_can_sell()?; }
        let spot = self.stall_serving_spot(at, None).ok_or("counter_full")?;
        if self.tokens(actor) < price { return Err("no_tokens".into()); }
        for _ in 0..price { self.token_spend(actor)?; }
        self.festive_place(prop, Pose::from_translation(spot + Vector::Y*(FESTIVE_EXTENTS[kind][0]+0.01)), true);
        self.festive.items.insert(prop, FestiveItem { prop, kind, owner:0, slot:-1, world_tick:self.tick, toasted:false, roast_start:None, cook:0 });
        if kind == PETARD { self.festive.petards.packs.insert(prop, PETARD_PACK); }
        self.revision += 1;
        Ok(())
    }
    fn festive_item_action(&mut self, actor:i32, kind:usize, mode:FestiveMode, prop:usize, slot:Option<usize>) -> Result<()> {
        let item = self.festive.items.get(&prop).ok_or("no_item")?;
        if item.kind != kind { return Err("invalid_festive".into()); }
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.tumble.is_some() || p.role.flying || self.activities.riding(&actor) { return Err("cannot_use".into()); }
        let holding = p.grab.as_ref().is_some_and(|g| g.prop == prop);
        if !matches!(mode, FestiveMode::Take) && (!holding || item.owner != 0) { return Err("not_holding_item".into()); }
        // Storing or consuming a shared unit would take it out of the other hands.
        if holding && self.prop_holders(prop).any(|other| other != actor) { return Err("shared_item".into()); }
        if self.festive.events.iter().any(|e| e.kind == SPARKLER && e.prop == Some(prop) && self.tick < e.until) || self.petard_lit_prop(prop) {
            return Err("item_lit".into());
        }
        match mode {
            FestiveMode::Store => {
                let slot = slot.filter(|s| *s < FESTIVE_SLOTS).ok_or("invalid_slot")? as i32;
                if self.festive.items.values().any(|i| i.owner == actor && i.slot == slot) || self.gift_in_slot(actor, slot as usize).is_some() { return Err("slot_full".into()); }
                // A gift taken out goes back as a gift: its prop returns to the pool.
                if self.map.gift_pool.goods.contains(&prop) { return self.gift_store_back(actor, prop, slot as usize); }
                let i = self.festive.items.get_mut(&prop).unwrap();
                i.owner = actor; i.slot = slot; i.roast_start = None;
                self.festive_park(prop);
            }
            FestiveMode::Take => {
                let slot = slot.filter(|s| *s < FESTIVE_SLOTS).ok_or("invalid_slot")? as i32;
                if item.owner != actor || item.slot != slot { return Err("slot_changed".into()); }
                if p.grab.is_some() || self.festive.hand_busy(actor, self.tick) { return Err("already_holding".into()); }
                let pose = self.take_pose(actor, prop)?;
                let i = self.festive.items.get_mut(&prop).unwrap(); i.owner = 0; i.slot = -1; i.world_tick = self.tick;
                self.festive_place(prop, pose, true);
            }
            FestiveMode::Activate if kind == TRAIN_TICKET => {
                // No way out of a sealed quest via a ticket brought in from outside.
                if p.wing.is_some() { return Err("ticket_in_quest".into()); }
                // The same atomic seat allocation and warp as a host sending a guest to the train.
                // A full train fails before either the held ticket or the player changes.
                self.quest_to_train(actor)?;
                self.activities.boarded_at = self.tick;
                self.players.get_mut(&actor).unwrap().deck = None;
                self.festive.items.remove(&prop);
                self.festive_park(prop);
            }
            FestiveMode::Activate if kind == PETARD => return self.petard_activate(actor, prop),
            FestiveMode::Activate => {
                let body = &self.physics.bodies[self.props[prop].body];
                let up = *body.rotation()*Vector::Y;
                let center = body.translation();
                if kind == MARSHMALLOW && !item.toasted {
                    if !self.map.near_fire(center) { return Err("out_of_reach".into()); }
                    if item.roast_start.is_some() { return Ok(()); }
                    let i = self.festive.items.get_mut(&prop).unwrap(); i.roast_start = Some(self.tick); i.cook = actor;
                } else if kind == SPARKLER {
                    // 2.25: a sparkler is lit at a flame (fire.rs), and also by itself when its tip touches one.
                    // 2.34.28: one burning per guest (the next once it has burnt down or been put out); no cooldown after
                    // it and no room cap.
                    if self.festive.sparkler_burning(actor, self.tick) { return Err("sparkler_lit".into()); }
                    self.fire_try_light(prop, actor)?;
                } else {
                    if kind != MARSHMALLOW && self.festive.cooldown.get(&actor).is_some_and(|until| *until > self.tick) { return Err("festive_cooldown".into()); }
                    if self.festive.short_events() >= FESTIVE_SHORT_CAP { return Err("festive_busy".into()); }
                    if kind == MARSHMALLOW {
                        // How well it was roasted goes with it (a golden one gets the nicer show; what it gives is the same).
                        let level = self.fires.roast.get(&prop).map_or(ROAST_GOLDEN, |r| r.level);
                        self.fire_event("eat", center + up*FESTIVE_OUTLET[kind], level, None);
                    }
                    let until = self.tick + crate::ticks(if kind == SPARKLER {12.} else {2.5});
                    self.festive.serial += 1;
                    self.festive.events.push(FestiveEvent {
                        id:self.festive.serial, actor, kind, prop:Some(prop), at:(center + up*FESTIVE_OUTLET[kind]).to_array(), up:Some(up.to_array()), start:self.tick, until
                    });
                    if kind != MARSHMALLOW { self.festive.cooldown.insert(actor, until); }
                    if kind != SPARKLER { self.festive.items.remove(&prop); self.festive_park(prop); }
                }
            }
            _ => return Err("invalid_festive".into()),
        }
        self.revision += 1;
        Ok(())
    }
    /// Where an item taken out of a slot appears: in front of the eyes, clear of everything.
    fn take_pose(&self, actor: i32, prop: usize) -> Result<Pose> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let input = p.input.as_ref().filter(|_| self.tick.saturating_sub(p.input_tick) <= INPUT_FRESH).ok_or("no_aim")?;
        let eye = self.eye(p);
        let way = aim(input.yaw, input.pitch);
        let filter = QueryFilter::default().exclude_collider(p.collider).exclude_sensors();
        let shape = self.map.props[prop].shape.half_extent();
        let reach = self.physics.cast_ray(&Ray::new(eye, way), 1.15, true, filter).map_or(1.15, |(_, d)| d - shape.y - 0.04);
        if reach < 0.5 { return Err("drop_blocked".into()); }
        let pose = Pose::from_translation(eye + way*reach);
        if self.physics.intersect_shape(pose, SharedShape::cuboid(shape.x,shape.y,shape.z).as_ref(), filter).next().is_some() {
            return Err("drop_blocked".into());
        }
        Ok(pose)
    }
    fn festive_props_step(&mut self) {
        let expired: Vec<_> = self.festive.events.iter().filter(|e| e.kind==SPARKLER && e.until<=self.tick).filter_map(|e| e.prop).collect();
        for prop in expired { self.festive.items.remove(&prop); self.festive_park(prop); self.revision += 1; }
        let mut abandoned = Vec::new();
        for item in self.festive.items.values_mut() {
            let body = &self.physics.bodies[self.props[item.prop].body];
            // Bounds recovery puts a lost prop back in underground stock. Release the paid
            // unit there too, so a lost item or litter cannot permanently exhaust a kind.
            if item.owner == 0 && (body.translation().distance(self.props[item.prop].home.translation) < 0.05 ||
                self.props[item.prop].still > CUP_TIDY_TICKS) {
                abandoned.push(item.prop);
                continue;
            }
            let Some(start) = item.roast_start else { continue; };
            let holding = self.players.get(&item.cook).is_some_and(|p| !p.role.flying && p.tumble.is_none() && p.grab.as_ref().is_some_and(|g| g.prop == item.prop));
            if !holding || !self.map.near_fire(body.translation()) { item.roast_start = None; }
            else if self.tick.saturating_sub(start) >= crate::ticks(ROAST_SECONDS) { item.toasted = true; item.roast_start = None; }
            else { continue; }
            self.revision += 1;
        }
        for prop in abandoned {
            self.festive.items.remove(&prop);
            self.festive.events.retain(|e| e.prop != Some(prop) || e.kind != SPARKLER);
            self.festive_park(prop);
            self.revision += 1;
        }
    }
    // Cups and festive purchases share one counter. A skewer stands higher than a cup,
    // so test horizontal clearance and height separately.
    fn stall_serving_spot(&self, buyer:Vector, ignore:Option<usize>) -> Option<Vector> {
        self.map.stall.as_ref()?.serve.iter().map(|p| self.map.point(*p)).filter(|s| {
            self.drinks.iter().map(|d| d.prop).chain(self.festive.items.values().filter(|i| i.owner==0).map(|i| i.prop)).all(|i| {
                let d = self.physics.bodies[self.props[i].body].translation()-*s;
                Some(i)==ignore || d.y.abs()>0.4 || d.x*d.x+d.z*d.z>0.22*0.22
            })
        }).min_by(|a,b| a.distance(buyer).total_cmp(&b.distance(buyer)))
    }
}

#[cfg(test)]
mod festive_prop_tests {
    use super::*;
    fn room() -> Room {
        let map=Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r=Room::new("festive props".into(),map,1).unwrap(); r.open=true;
        for actor in 1..=2 { r.join(actor,format!("guest {actor}")).unwrap(); }
        let counter=r.map.stall.as_ref().unwrap().counter;
        let at=r.map.point([counter[0]-0.65,1.,counter[2]]);
        let body=r.players[&1].body; r.physics.bodies[body].set_translation(at,true);
        for _ in 0..crate::ticks(1.) {r.step();}
        r
    }
    fn order(r:&mut Room, kind:usize) -> Result<usize> {
        let before:Vec<_>=r.festive.items.keys().copied().collect();
        r.action(1, serde_json::from_value(json!({"action":"festive_buy","physical":true,"kind":kind})).unwrap())?;
        Ok(*r.festive.items.keys().find(|k| !before.contains(k)).unwrap())
    }
    fn act(r:&mut Room, actor:i32, kind:usize, prop:usize, mode:&str, slot:usize) -> Result<()> {
        r.action(actor,serde_json::from_value(json!({"action":"festive_use","kind":kind,"prop":prop,"slot":slot,"mode":mode})).unwrap())
    }
    fn aim_at(r:&mut Room, actor:i32, at:Vector) {
        let p=&r.players[&actor];
        let d=at-r.eye(p);
        r.input(actor,Input {
            seq:p.last_seq+1, yaw:d.x.atan2(d.z).to_degrees(),pitch:(-d.y).atan2((d.x*d.x+d.z*d.z).sqrt()).to_degrees(),..Default::default()
        }).unwrap();
    }
    fn grab(r:&mut Room, actor:i32, prop:usize) {
        let at=r.physics.bodies[r.props[prop].body].translation();
        aim_at(r,actor,at);
        // (Two ticks, as a hand needs anyway: in the 2.25 merged world (train's carriage colliders + the route's props)
        // PhysX's scene query met an item served onto the counter only from the second tick on; measured, 1 tick late.)
        r.step(); r.step();
        r.action(actor,Action::PropGrab{prop,point:None}).unwrap();
    }
    fn take(r:&mut Room, kind:usize, prop:usize, slot:usize) -> Result<()> {
        let eye=r.eye(&r.players[&1]); aim_at(r,1,eye-Vector::X);
        act(r,1,kind,prop,"take",slot)
    }
    #[test]
    fn each_purchase_is_shared_physics_and_round_trips_through_one_real_slot() {
        for kind in 0..4 {
            let mut r=room(); let prop=order(&mut r,kind).unwrap();
            assert_eq!(r.tokens(1),3-FESTIVE_PRICES[kind]);
            assert!(r.festive.bags.is_empty());
            assert_eq!(r.prop_defs()[prop]["kind"],FESTIVE_KINDS[kind]);
            let body=r.props[prop].body;assert_eq!(r.physics.bodies[body].body_type(),RigidBodyType::Dynamic);
            for _ in 0..crate::ticks(0.5) {r.step();}
            grab(&mut r,1,prop);
            assert_eq!(act(&mut r,2,kind,prop,"store",1).unwrap_err(),"not_holding_item");
            // A helper needs a fresh aim and the same reach check as the first player.
            assert_eq!(r.action(2,Action::PropGrab{prop,point:None}).unwrap_err(),"no_aim");
            assert_eq!(act(&mut r,1,kind,prop,"store",3).unwrap_err(),"invalid_slot");
            act(&mut r,1,kind,prop,"store",1).unwrap();
            assert!(r.players[&1].grab.is_none() && r.players[&1].hand_prop.is_none());
            let item=r.festive_snapshot()["items"][0].clone();assert_eq!((item["owner"].as_i64(),item["slot"].as_i64()),(Some(1),Some(1)));
            assert!(r.physics.bodies[body].is_fixed());
            assert_eq!(r.action(2,Action::PropGrab{prop,point:None}).unwrap_err(),"no_item");
            assert_eq!(act(&mut r,2,kind,prop,"take",1).unwrap_err(),"slot_changed");
            assert_eq!(take(&mut r,kind,prop,2).unwrap_err(),"slot_changed");
            take(&mut r,kind,prop,1).unwrap();
            assert_eq!(take(&mut r,kind,prop,1).unwrap_err(),"slot_changed");
            grab(&mut r,1,prop);
            r.action(1, Action::PropThrow{strength:1.,aim:None}).unwrap();
            assert!(r.physics.bodies[body].linvel().length()>10.);
            assert!(r.players[&1].grab.is_none());
            assert_eq!(r.festive.items.len(),1);
            assert_eq!(r.festive.items[&prop].owner,0);
            assert_eq!(act(&mut r,1,kind,prop,"activate",0).unwrap_err(),"not_holding_item");
        }
    }
    #[test]
    fn purchased_items_can_be_carried_together_but_cannot_be_stolen_from_shared_hands() {
        let mut r = room();
        let prop = order(&mut r, 0).unwrap();
        let body = r.props[prop].body;
        let other = r.players[&2].body;
        let here = r.physics.bodies[r.players[&1].body].translation();
        r.physics.bodies[other].set_translation(here + Vector::Z * 0.75, true);
        for _ in 0..crate::ticks(0.5) { r.step(); }
        grab(&mut r, 1, prop);
        grab(&mut r, 2, prop);
        assert_eq!(r.prop_holders(prop).count(), 2);
        assert_eq!(act(&mut r, 1, 0, prop, "store", 0).unwrap_err(), "shared_item");
        assert_eq!(act(&mut r, 2, 0, prop, "activate", 0).unwrap_err(), "shared_item");
        let v = r.physics.bodies[body].linvel();
        r.action(1, Action::PropThrow { strength: 1., aim: None }).unwrap();
        assert_eq!(r.physics.bodies[body].linvel(), v);
        assert_eq!(r.prop_holders(prop).collect::<Vec<_>>(), vec![2]);
        act(&mut r, 2, 0, prop, "store", 1).unwrap();
        assert_eq!(r.festive.items[&prop].owner, 2);
        assert_eq!(r.prop_holders(prop).count(), 0);
    }
    #[test]
    fn stores_are_atomic_and_departing_guest_leaves_a_single_recoverable_prop() {
        let mut r=room();let prop=order(&mut r,0).unwrap();let second=order(&mut r,2).unwrap();
        grab(&mut r,1,prop);act(&mut r,1,0,prop,"store",0).unwrap();
        grab(&mut r,1,second);
        assert_eq!(act(&mut r,1,2,second,"store",0).unwrap_err(),"slot_full");
        assert_eq!(r.players[&1].grab.as_ref().unwrap().prop,second);
        r.leave(1).unwrap();
        for i in [prop,second] {
            assert_eq!(r.festive.items[&i].owner,0);assert_eq!(r.festive.items[&i].slot,-1);
            assert_eq!(r.physics.bodies[r.props[i].body].body_type(),RigidBodyType::Dynamic);
        }
    }
    #[test]
    fn sparks_follow_a_thrown_prop_until_server_expiry_and_paper_is_consumed_once() {
        for kind in 0..3 {
            let mut r=room();let prop=order(&mut r,kind).unwrap();grab(&mut r,1,prop);
            if kind==SPARKLER {
                // 2.25: a sparkler is lit at a flame (fire.rs); away from one it is not.
                assert_eq!(act(&mut r,1,kind,prop,"activate",0).unwrap_err(),"out_of_reach");
                let body=r.props[prop].body;let core=r.fire_core(2);let up=*r.physics.bodies[body].rotation()*Vector::Y;
                r.physics.bodies[body].set_translation(core-up*FESTIVE_OUTLET[kind]+Vector::X*0.3,true);
            }
            let b=&r.physics.bodies[r.props[prop].body];let up=*b.rotation()*Vector::Y;
            let tip=b.translation()+up*FESTIVE_OUTLET[kind];
            act(&mut r,1,kind,prop,"activate",0).unwrap();
            let ev=&r.festive.events[0];assert_eq!(ev.prop,Some(prop));assert_eq!(ev.up,Some(up.to_array()));
            assert!(Vector::from_array(ev.at).distance(tip)<0.001);
            if kind==SPARKLER {
                assert_eq!(act(&mut r,1,kind,prop,"store",0).unwrap_err(),"item_lit");
                r.action(1,Action::PropThrow{strength:1.,aim:None}).unwrap();
                assert!(r.festive.items.contains_key(&prop));
                r.leave(1).unwrap();assert_eq!(r.festive.events.len(),1);
                r.tick+=crate::ticks(12.);r.festive_step();assert!(r.festive.events.is_empty());
            } else {assert!(act(&mut r,1,kind,prop,"activate",0).is_err());assert_eq!(r.festive.events.len(),1);}
            assert!(r.festive.items.is_empty());assert!(r.physics.bodies[r.props[prop].body].is_fixed());
        }
    }
    /// Stand `actor` a metre from fire 2's foot (at `angle`) looking at its core: the hand sparkler's tip is at the flame.
    fn at_fire(r:&mut Room, actor:i32, angle:f32) {
        let foot=r.fire_foot(2); let core=r.fire_core(2);
        let body=r.players[&actor].body;
        r.physics.bodies[body].set_translation(foot+Vector::new(angle.cos(),0.,angle.sin())*0.95+Vector::Y*0.9,true);
        aim_at(r,actor,core);
    }
    fn bag(r:&mut Room, actor:i32, kind:usize, mode:&str) -> Result<()> {
        r.action(actor,serde_json::from_value(json!({"action":"festive_use","kind":kind,"mode":mode})).unwrap())
    }
    fn burning(r:&Room) -> usize { r.festive.events.iter().filter(|e| e.kind==SPARKLER && e.until>r.tick).count() }
    #[test]
    fn one_sparkler_burns_per_guest_whatever_kind_and_the_next_lights_once_it_is_out() {
        // 2.34.28 (RED): one lit at a time per guest — a hand one or a physical one; no cooldown after it, and a popper
        // or confetti is never held back by it.
        let mut r=room(); r.quest.scores.entry(1).or_insert(Score { name:"guest 1".into(),..Default::default() }).coins=30;
        for _ in 0..2 { r.action(1,Action::FestiveBuy{kind:SPARKLER,physical:false}).unwrap(); }
        r.action(1,Action::FestiveBuy{kind:0,physical:false}).unwrap();
        r.action(1,Action::FestiveBuy{kind:CONFETTI,physical:false}).unwrap();
        let prop=order(&mut r,SPARKLER).unwrap();
        // A hand sparkler lights only at a flame.
        bag(&mut r,1,SPARKLER,"equip").unwrap();
        assert_eq!(bag(&mut r,1,SPARKLER,"use").unwrap_err(),"needs_flame");
        at_fire(&mut r,1,0.); bag(&mut r,1,SPARKLER,"use").unwrap();
        assert_eq!(burning(&r),1);
        // The second from the bag is in the hand but does not light, at the fire or from its own tip.
        bag(&mut r,1,SPARKLER,"equip").unwrap();
        assert_eq!(bag(&mut r,1,SPARKLER,"use").unwrap_err(),"sparkler_lit");
        bag(&mut r,1,SPARKLER,"stow").unwrap();
        assert_eq!(burning(&r),1,"stowing the unlit one leaves the lit one burning");
        // Poppers and confetti are not held back by a burning sparkler (no cooldown, the lit one is in the other hand).
        bag(&mut r,1,0,"equip").unwrap(); bag(&mut r,1,0,"use").unwrap();
        r.tick+=crate::ticks(3.); bag(&mut r,1,CONFETTI,"use").unwrap();
        // A physical one at the flame does not light either while the hand one burns, by the key or by touching.
        let counter=r.map.stall.as_ref().unwrap().counter;
        let body=r.players[&1].body; r.physics.bodies[body].set_translation(r.map.point([counter[0]-0.65,1.,counter[2]]),true);
        for _ in 0..crate::ticks(0.2) {r.step();}
        grab(&mut r,1,prop);
        let pb=r.props[prop].body;let core=r.fire_core(2);let up=*r.physics.bodies[pb].rotation()*Vector::Y;
        r.physics.bodies[pb].set_translation(core-up*FESTIVE_OUTLET[SPARKLER]+Vector::X*0.3,true);
        assert_eq!(act(&mut r,1,SPARKLER,prop,"activate",0).unwrap_err(),"sparkler_lit");
        r.fire_sparklers(); assert!(!r.sparkler_lit_prop(prop),"the holder's second one does not catch by touch");
        // The stow key puts the hand one out: now the physical one lights.
        bag(&mut r,1,SPARKLER,"stow").unwrap(); assert_eq!(burning(&r),0);
        r.physics.bodies[pb].set_translation(core-up*FESTIVE_OUTLET[SPARKLER]+Vector::X*0.3,true);
        act(&mut r,1,SPARKLER,prop,"activate",0).unwrap();
        assert_eq!(burning(&r),1);
        assert_eq!(r.festive.events.iter().find(|e| e.prop==Some(prop)).unwrap().until-r.tick,crate::ticks(12.));
        // Released and burning on its own it still counts as theirs until it burns down.
        r.action(1,Action::PropRelease).unwrap();
        r.festive.bags.get_mut(&1).unwrap().counts[SPARKLER]=1;
        at_fire(&mut r,1,0.5); bag(&mut r,1,SPARKLER,"equip").unwrap();
        assert_eq!(bag(&mut r,1,SPARKLER,"use").unwrap_err(),"sparkler_lit");
        // Twelve seconds later it is gone and the next one lights at once: no cooldown after it.
        r.tick+=crate::ticks(12.); r.festive_step();
        assert_eq!(burning(&r),0);
        at_fire(&mut r,1,0.5); bag(&mut r,1,SPARKLER,"use").unwrap();
        assert_eq!(burning(&r),1);
    }
    #[test]
    fn a_hand_sparkler_lights_from_a_friends_tip_far_from_any_fire() {
        let mut r=room();
        for a in 1..=2 { r.festive.bags.entry(a).or_default().counts[SPARKLER]=1; bag(&mut r,a,SPARKLER,"equip").unwrap(); }
        at_fire(&mut r,1,0.); bag(&mut r,1,SPARKLER,"use").unwrap();
        // Both walk off into the hall; the friend holds theirs to the burning tip.
        let far=r.map.point([0.,0.9,-5.]);
        for a in 1..=2 { let b=r.players[&a].body; r.physics.bodies[b].set_translation(far,true); aim_at(&mut r,a,far+Vector::X*3.); }
        bag(&mut r,2,SPARKLER,"use").unwrap();
        assert_eq!(burning(&r),2);
        // Far from both, a third guest's does not light.
        r.join(3,"guest 3".into()).unwrap(); r.festive.bags.entry(3).or_default().counts[SPARKLER]=1; bag(&mut r,3,SPARKLER,"equip").unwrap();
        let b=r.players[&3].body; r.physics.bodies[b].set_translation(far+Vector::Z*4.,true); aim_at(&mut r,3,far+Vector::Z*4.+Vector::X*3.);
        assert_eq!(bag(&mut r,3,SPARKLER,"use").unwrap_err(),"needs_flame");
    }
    #[test]
    fn a_full_room_of_thirty_each_holds_a_lit_sparkler_at_once() {
        // 2.34.28 (RED): the stall has six physical sparklers; then it sells hand ones at the same price, without end.
        let mut r=room();
        for a in 3..=30 { r.join(a,format!("guest {a}")).unwrap(); }
        let counter=r.map.stall.as_ref().unwrap().counter; let stall=r.map.point([counter[0]-0.65,1.,counter[2]]);
        let mut physical=Vec::new();
        for a in 1..=30 {
            r.quest.scores.entry(a).or_insert(Score { name:format!("guest {a}"),..Default::default() }).coins=4;
            let before=r.tokens(a);
            let b=r.players[&a].body; r.physics.bodies[b].set_translation(stall,true);
            let items:Vec<_>=r.festive.items.keys().copied().collect();
            r.action(a,serde_json::from_value(json!({"action":"festive_buy","physical":true,"kind":SPARKLER})).unwrap()).unwrap();
            assert_eq!(r.tokens(a),before-2,"the same price either way");
            if let Some(&p)=r.festive.items.keys().find(|k| !items.contains(k)) {
                // Taken off the counter, so the next buyer has room.
                physical.push((a,p)); let pb=r.props[p].body; r.physics.bodies[pb].set_body_type(RigidBodyType::Fixed,true);
                r.physics.bodies[pb].set_translation(r.map.point([0.,30.,0.])+Vector::X*physical.len() as f32,true);
            } else { assert_eq!(r.festive.bags[&a].counts[SPARKLER],1); }
        }
        assert_eq!(physical.len(),6); assert_eq!(r.festive.bags.values().filter(|b| b.counts[SPARKLER]==1).count(),24);
        // The six physical ones lit by their buyers; the others light their hand ones at the fire.
        let core=r.fire_core(2);
        for (n,&(a,p)) in physical.iter().enumerate() {
            let pb=r.props[p].body; let up=*r.physics.bodies[pb].rotation()*Vector::Y;
            r.physics.bodies[pb].set_translation(core-up*FESTIVE_OUTLET[SPARKLER]+Vector::new(0.3,0.,n as f32*0.03),true);
            assert!(r.sparkler_light(p,a));
        }
        for a in 1..=30 {
            if physical.iter().any(|&(b,_)| b==a) { continue; }
            at_fire(&mut r,a,a as f32*0.21);
            bag(&mut r,a,SPARKLER,"equip").unwrap(); bag(&mut r,a,SPARKLER,"use").unwrap();
        }
        assert_eq!(burning(&r),30);
        let mut owners:Vec<_>=r.festive.events.iter().filter(|e| e.kind==SPARKLER).map(|e| e.actor).collect(); owners.sort(); owners.dedup();
        assert_eq!(owners.len(),30,"one each");
        // What the room snapshot spends on them.
        let bytes=serde_json::to_string(&r.festive_snapshot()["events"]).unwrap().len();
        eprintln!("thirty sparklers: {bytes} bytes of festive events");
        assert!(bytes<6000);
        // A popper still goes off among them (the paper cap counts paper only).
        r.festive.bags.entry(1).or_default().counts[0]=1;
        bag(&mut r,1,0,"equip").unwrap(); bag(&mut r,1,0,"use").unwrap();
        // All burn their full twelve seconds; then the physical ones are back on sale.
        r.tick+=crate::ticks(11.9); r.festive_step(); assert_eq!(burning(&r),30);
        r.tick+=crate::ticks(0.2); r.festive_step(); assert_eq!(burning(&r),0);
        assert!(physical.iter().all(|&(_,p)| !r.festive.items.contains_key(&p)));
    }
    #[test]
    fn physical_marshmallow_needs_continuous_heat_and_keeps_its_roast_through_storage() {
        let mut r=room();let k=MARSHMALLOW;let prop=order(&mut r,k).unwrap();grab(&mut r,1,prop);
        assert_eq!(act(&mut r,1,k,prop,"activate",0).unwrap_err(),"out_of_reach");
        let body=r.props[prop].body;let fire=r.map.point(r.map.fires[0]);
        r.physics.bodies[body].set_translation(fire+Vector::Y*0.3,true);
        act(&mut r,1,k,prop,"activate",0).unwrap();
        r.action(1,Action::PropRelease).unwrap();r.tick+=crate::ticks(3.);r.festive_step();
        assert!(r.festive.items[&prop].roast_start.is_none() && !r.festive.items[&prop].toasted);
        // Bring the skewer back for a second cook, using the actual grab again.
        let eye=r.eye(&r.players[&1]);r.physics.bodies[body].set_translation(eye-Vector::X,true);grab(&mut r,1,prop);
        r.physics.bodies[body].set_translation(fire+Vector::Y*0.3,true);act(&mut r,1,k,prop,"activate",0).unwrap();
        r.tick+=crate::ticks(3.);r.festive_step();assert!(r.festive.items[&prop].toasted);
        act(&mut r,1,k,prop,"store",2).unwrap();r.props_reset();
        assert!(r.festive.items[&prop].toasted);take(&mut r,k,prop,2).unwrap();grab(&mut r,1,prop);
        act(&mut r,1,k,prop,"activate",0).unwrap();
        assert_eq!(r.festive.events[0].kind,3);assert_eq!(r.festive.events[0].prop,Some(prop));
        assert!(r.festive.items.is_empty());assert!(act(&mut r,1,k,prop,"activate",0).is_err());
    }
}
