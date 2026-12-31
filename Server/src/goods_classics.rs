// What the stall sold before there were newer goods, in the same one bag (goods.rs is the frame; RED, 30 Dec: «сделай унифицированный
// вариант»): poppers, sparklers, confetti, marshmallows, drinks, firecrackers, train tickets, bonfire kits, treats for the cat.
//
// In the hand none of them is a prop. One is made when a thing is thrown, set down or goes off, from the few there are of its kind;
// when all of them lie about, the one that has lain the longest goes home to whoever had it last, and so does what nobody picks
// up. A drink is the exception: it is spilled, poured and drunk by the cup's own body, so a cup that is out is a prop, and in the
// bag it is only a record of what was left in it.

const BAG_DRINK: u8 = 4; // 4 to 9: as the host's gifts always had them
const BAG_CRACKER: u8 = 10;
const BAG_TICKET: u8 = 11;
const BAG_KIT: u8 = 12;
const BAG_TREAT: u8 = 13;
/// A marshmallow's phase: roasted by so many twentieths, and whether it burns.
const ROAST_BURNS: u8 = 64;
const ROAST_STEPS: f32 = 20.;
const MARSH_BITE: f64 = 1.2;
/// The skewer is held out where there is a fire to hold it to.
const SKEWER: f32 = 0.55;
const SKEWER_OUT: f32 = 0.95;
/// A cup fetched from a table is one nobody stands beside.
const CUP_ALONE: f32 = 2.5;

fn is_drink(kind: u8) -> bool { (BAG_DRINK..BAG_DRINK + CUP_KINDS.len() as u8).contains(&kind) }
/// The bag's number of what the shop's props and the older commands call by theirs.
fn bag_kind(festive: usize) -> Option<u8> {
    Some(match festive { 0..=3 => festive as u8, PETARD => BAG_CRACKER, TRAIN_TICKET => BAG_TICKET, BONFIRE => BAG_KIT, CAT_TREAT => BAG_TREAT, _ => return None })
}
fn prop_kind(bag: u8) -> Option<usize> { match bag { 0..=3 => Some(bag.into()), BAG_CRACKER => Some(PETARD), BAG_TICKET => Some(TRAIN_TICKET), _ => None } }
/// How many one buys at once: firecrackers come in threes.
fn goods_pack(kind: u8) -> u16 { if kind == BAG_CRACKER { PETARD_PACK.into() } else { 1 } }

/// A prop of the world that came out of a bag, and whose it is while nobody else has picked it up.
#[derive(Clone, Debug)]
struct OutOfBag { who: String, actor: i32, ware: Ware }

impl SavedBag {
    fn put(&mut self, ware: Ware) {
        if !ware.fresh() { self.open.push(ware); return; }
        let n = if ware.gift { &mut self.gifts } else { &mut self.sealed }.entry(ware.kind).or_default();
        *n = n.saturating_add(1).min(GOODS_PURSE);
    }
}

impl Room {
    fn gift_may_come(&self, kind: u8) -> bool { !self.goods.gifts_full(kind) }
    /// One is used up, and the next of the same cell is in the hand.
    fn goods_next(&mut self, actor: i32, kind: u8) {
        self.goods.finish(actor, kind);
        let (tick, gifts) = (self.tick, self.gift_may_come(kind));
        let Some(Ok((ware, born))) = self.goods.bags.get_mut(&actor).map(|b| b.draw(kind, tick, gifts, false)) else { return };
        self.goods_in_hand(actor, ware, born, 0); // (a burning one stays in the other hand)
    }
    /// What the key held does with all of them: to the friend, or thrown.
    fn classic_rest(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        match k {
            GoodsAct::Give { to } => self.goods_pass(actor, *to),
            GoodsAct::Throw { strength, aim } => self.goods_let_fly(actor, *strength, *aim),
            _ => Err("cannot_use".into()),
        }
    }
    fn popper_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        if *k != GoodsAct::Use { return self.classic_rest(actor, k); }
        let kind = self.goods.hand(actor).ok_or("no_item")?.ware.kind;
        if self.festive.cooldown.get(&actor).is_some_and(|until| *until > self.tick) { return Err("festive_cooldown".into()); }
        if self.festive.short_events() >= FESTIVE_SHORT_CAP { return Err("festive_busy".into()); }
        let at = self.physics.bodies[self.players[&actor].body].translation() + Vector::Y * 0.7;
        let until = self.tick + crate::ticks(2.5);
        self.festive.serial += 1;
        self.festive.events.push(FestiveEvent { id: self.festive.serial, actor, kind: kind.into(), prop: None, up: None, at: at.to_array(), start: self.tick, until, hand: 0 });
        self.festive.cooldown.insert(actor, until);
        self.goods_next(actor, kind);
        Ok(())
    }
    fn sparkler_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        match k {
            GoodsAct::Use => self.sparkler_use(actor),
            _ => self.classic_rest(actor, k),
        }
    }
    fn marshmallow_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        if *k != GoodsAct::Use { return self.classic_rest(actor, k); }
        let kind = MARSHMALLOW as u8;
        self.goods_idle(actor, kind)?;
        let phase = self.goods.hand(actor).ok_or("no_item")?.ware.phase;
        let level = f32::from(phase & (ROAST_BURNS - 1)) / ROAST_STEPS;
        if phase & ROAST_BURNS != 0 || level < ROAST_GOLDEN { return Err("needs_fire".into()); }
        if let Some(tip) = self.skewer_tip(actor, SKEWER) { self.fire_event("eat", tip, level, None); }
        self.goods_bite(actor, actor, kind, MARSH_BITE);
        Ok(())
    }
    fn drink_act(&mut self, _: i32, _: &GoodsAct) -> Result<()> { Err("cannot_use".into()) }
    fn cracker_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let lit = self.goods.hand(actor).ok_or("no_item")?.ware.phase != 0;
        match k {
            // A burning one leaves the hand by any press.
            GoodsAct::Use if lit => self.goods_let_fly(actor, 0.6, None),
            GoodsAct::Give { .. } if lit => Err("item_lit".into()),
            GoodsAct::Use => {
                let at = self.physics.bodies[self.players[&actor].body].translation();
                self.petard_rules(actor, at)?;
                if self.goods.lit_in_hands() + self.festive.petards.lit.len() >= PETARD_LIT_ROOM { return Err("festive_busy".into()); }
                let tip = self.hand_sparkler_tip(actor).ok_or("not_joined")?;
                if !self.petard_flame_at(tip, PETARD_ASK_MARGIN, None) { return Err("needs_flame".into()); }
                let tick = self.tick;
                let h = self.goods.hand_mut(actor).ok_or("no_item")?;
                (h.ware.phase, h.since) = (1, tick);
                self.festive.petards.cooldown.insert(actor, tick + crate::ticks(PETARD_COOLDOWN));
                Ok(())
            }
            _ => self.classic_rest(actor, k),
        }
    }
    /// The fuse of the one in the hand has burnt down: it goes off there.
    fn cracker_step(&mut self, actor: i32) {
        let Some(h) = self.goods.hand(actor).filter(|h| h.ware.kind == BAG_CRACKER && h.ware.phase != 0) else { return };
        if self.tick < h.since + crate::ticks(PETARD_FUSE) { return; }
        let at = self.hand_sparkler_tip(actor).unwrap_or(Vector::ZERO);
        let Some(prop) = self.goods_prop(PETARD) else { self.goods.finish(actor, BAG_CRACKER); return };
        self.goods.finish(actor, BAG_CRACKER);
        self.festive.items.insert(prop, FestiveItem { prop, kind: PETARD, world_tick: self.tick, toasted: false, roast_start: None, cook: 0 });
        self.festive_place(prop, Pose::from_translation(at), true);
        self.festive.petards.serial += 1;
        let n = self.festive.petards.serial;
        let l = PetardLit { n, prop, actor, start: self.tick, until: self.tick, dud: petard_hash(n) % PETARD_DUD_ONE_IN == 0, muffle: None };
        self.petard_bang_in(l, None, actor);
    }
    fn ticket_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        if *k != GoodsAct::Use { return self.classic_rest(actor, k); }
        // No way out of a sealed quest via a ticket brought in from outside.
        if self.players[&actor].wing.is_some() || self.players[&actor].mine { return Err("ticket_in_quest".into()); }
        // The same seat and warp as a host sending a guest to the train. A full one fails before the ticket or the guest changes.
        self.quest_to_train(actor)?;
        self.activities.boarded_at = self.tick;
        self.players.get_mut(&actor).unwrap().deck = None;
        self.goods.finish(actor, BAG_TICKET);
        Ok(())
    }
    fn kit_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        match k { GoodsAct::Use => self.place_bonfire(actor), GoodsAct::Give { to } => self.goods_pass(actor, *to), _ => Err("cannot_use".into()) }
    }
    fn treat_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        match k { GoodsAct::Use => self.visit_cat(actor, CatVisit::Feed), GoodsAct::Give { to } => self.goods_pass(actor, *to), _ => Err("cannot_use".into()) }
    }

    // ---- roasting on the skewer in the hand (a thrown one roasts as a prop: fire.rs)
    fn skewer_tip(&self, actor: i32, out: f32) -> Option<Vector> {
        let p = self.players.get(&actor)?;
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        Some(self.eye(p) + aim(yaw, pitch.clamp(-70., 70.)) * out - Vector::Y * 0.05)
    }
    fn roast_hands(&mut self, dt: f32) {
        let kind = MARSHMALLOW as u8;
        let who: Vec<i32> = self.goods.bags.iter().filter(|(_, b)| b.hand.as_ref().is_some_and(|h| h.ware.kind == kind)).map(|(a, _)| *a).collect();
        self.goods.roasting.retain(|a, _| who.contains(a));
        for actor in who {
            let (Some(near), Some(far)) = (self.skewer_tip(actor, SKEWER), self.skewer_tip(actor, SKEWER_OUT)) else { continue };
            let (heat, core) = self.fire_heat_at(far);
            let tip = if heat > 0. { far } else { near };
            let snowed = self.snow.lumps.iter().any(|l| l.state != LumpState::Stock &&
                self.physics.bodies[self.props[l.prop].body].translation().distance(tip) < l.radius + 0.08);
            let Some(h) = self.goods.hand(actor) else { continue };
            let (id, phase) = (h.id, h.ware.phase);
            let mut r = self.goods.roasting.get(&actor).copied().filter(|r| r.id == id).unwrap_or(HandRoast { id, last: tip, level: f32::from(phase & (ROAST_BURNS - 1)) / ROAST_STEPS, flame: 0., burning: false });
            let pace = tip.distance(r.last) / dt.max(1e-4);
            r.last = tip;
            let (mut caught, mut put_out) = (false, false);
            if r.burning {
                r.level += BURN_RATE * dt;
                if pace > SHAKE_OUT || snowed || r.level >= BURNT_OUT { r.burning = false; put_out = r.level < BURNT_OUT; }
            } else {
                r.level += ROAST_RATE * heat * dt;
                r.flame = if core { r.flame + dt } else { 0. };
                if r.flame >= CATCH_SECONDS && r.level < BURNT_OUT { (r.burning, r.flame, caught) = (true, 0., true); }
            }
            r.level = r.level.min(BURNT_OUT);
            self.goods.roasting.insert(actor, r);
            let now = (r.level * ROAST_STEPS + 1e-3).floor() as u8 | if r.burning { ROAST_BURNS } else { 0 };
            let tick = self.tick;
            let h = self.goods.hand_mut(actor).unwrap();
            let out = if heat > 0. { if h.hold == 0 { tick } else { h.hold } } else { 0 };
            if h.ware.phase != now || h.hold != out { (h.ware.phase, h.hold) = (now, out); self.revision += 1; }
            if caught { self.fire_event("catch", tip, 0.3, None); }
            if put_out { self.fire_event(if snowed { "hiss" } else { "snuff" }, tip, 0.15, None); }
        }
    }

    // ---- out into the world, and home again
    /// A prop of this kind to let out: one in stock, or the one that has lain the longest (it goes home first).
    fn goods_prop(&mut self, festive: usize) -> Option<usize> {
        if let Some(free) = (0..self.props.len()).find(|&i| self.map.festive_kind(i) == Some(festive) && !self.festive.items.contains_key(&i)) { return Some(free); }
        let old = self.festive.items.values().filter(|i| i.kind == festive && self.prop_holders(i.prop).next().is_none() && !self.festive_burns(i.prop))
            .max_by_key(|i| self.props[i.prop].still).map(|i| i.prop)?;
        self.goods_home(old);
        Some(old)
    }
    fn festive_burns(&self, prop: usize) -> bool {
        self.petard_lit_prop(prop) || self.festive.events.iter().any(|e| e.kind == SPARKLER && e.prop == Some(prop) && self.tick < e.until)
    }
    /// What this prop is, as a thing of the bag.
    fn goods_of_prop(&self, prop: usize) -> Option<Ware> {
        let gift = self.goods.out.get(&prop).is_some_and(|o| o.ware.gift);
        if let Some(item) = self.festive.items.get(&prop) {
            let mut ware = Ware { gift, ..Ware::new(good(bag_kind(item.kind)?.into())?) };
            if item.kind == MARSHMALLOW {
                let level = self.fires.roast.get(&prop).map_or(0., |r| r.level).max(if item.toasted { ROAST_GOLDEN } else { 0. });
                ware.phase = (level * ROAST_STEPS + 1e-3).floor() as u8;
            }
            return Some(ware);
        }
        let d = self.drinks.iter().position(|d| d.prop == prop)?;
        // (R's record: what is in it to the drop, what it is mixed of, what floats in it. One as it was served is a new one.)
        let mut drink = self.drinks[d].clone();
        let kept = drink.pack(d % CUP_KINDS.len());
        let full = kept.amount > 0.995 && kept.mix.is_none() && kept.toppings == 0xff && kept.extras.is_empty();
        (kept.amount > 0.02).then(|| Ware { gift, uses: if full { CUP_SIPS } else { drink.sips.clamp(1, CUP_SIPS) }, cup: (!full).then_some(kept), ..Ware::new(good(usize::from(BAG_DRINK) + d % CUP_KINDS.len()).unwrap()) })
    }
    fn goods_out(&mut self, prop: usize, actor: i32, ware: Ware) {
        let who = self.players[&actor].name.clone();
        self.goods.out.insert(prop, OutOfBag { who, actor, ware });
    }
    /// A thing that lies about goes back into the bag of whoever had it last, here or not.
    fn goods_home(&mut self, prop: usize) {
        let ware = self.goods_of_prop(prop);
        let out = self.goods.out.remove(&prop);
        self.festive.items.remove(&prop);
        self.festive.events.retain(|e| e.prop != Some(prop) || e.kind != SPARKLER);
        self.festive_park(prop);
        self.revision += 1;
        let (Some(ware), Some(out)) = (ware, out) else { return };
        let tick = self.tick;
        if let Some(a) = self.players.iter().find(|(_, p)| p.name == out.who).map(|(a, _)| *a) { self.goods.bags.entry(a).or_default().put(ware, tick); return; }
        if !self.goods.kept.contains_key(&out.who) && self.goods.kept.len() >= GOODS_NAMES { return; }
        self.goods.kept.entry(out.who).or_default().put(ware);
    }
    /// Whoever takes a thing up has it; what is gone from the world is nobody's any more.
    fn goods_out_step(&mut self) {
        let props: Vec<usize> = self.goods.out.keys().copied().collect();
        for prop in props {
            let cup = self.drinks.iter().any(|d| d.prop == prop);
            let there = if cup { !self.physics.bodies[self.props[prop].body].is_fixed() } else { self.festive.items.contains_key(&prop) };
            if !there { self.goods.out.remove(&prop); continue; }
            let Some(holder) = self.prop_holders(prop).next() else { continue };
            if self.goods.out[&prop].actor == holder { continue; }
            let who = self.players[&holder].name.clone();
            let o = self.goods.out.get_mut(&prop).unwrap();
            (o.actor, o.who) = (holder, who);
        }
    }
    /// From where, and which way, this guest throws what is in the hand.
    fn goods_aim(&self, actor: i32, strength: f32, way: Option<[f32; 2]>) -> Result<(Vector, Vector)> {
        if !strength.is_finite() || way.is_some_and(|w| w.iter().any(|a| !a.is_finite())) { return Err("invalid_throw".into()); }
        let p = &self.players[&actor];
        let own = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        // (Where it was let go, unless that is not where this guest can have looked.)
        let (yaw, pitch) = way.map(|w| (w[0], w[1])).filter(|w| ((w.0 - own.0 + 540.).rem_euclid(360.) - 180.).abs() < 60.).unwrap_or(own);
        let look = aim(yaw, pitch.clamp(-85., 85.));
        let eye = self.eye(p);
        let filter = QueryFilter::default().exclude_sensors().exclude_collider(p.collider);
        let out = self.physics.cast_ray(&Ray::new(eye, look), 0.45, true, filter).map_or(0.45, |(_, d)| (d - 0.05).max(0.));
        Ok((eye + look * out - Vector::Y * 0.06, look))
    }
    /// One of the old goods thrown: a prop of the world from here on.
    fn goods_let_fly(&mut self, actor: i32, strength: f32, way: Option<[f32; 2]>) -> Result<()> { self.goods_let_out(actor, strength, way).map(|_| ()) }
    /// Which prop it is now.
    fn goods_let_out(&mut self, actor: i32, strength: f32, way: Option<[f32; 2]>) -> Result<usize> {
        let (from, look) = self.goods_aim(actor, strength, way)?;
        let ware = self.goods.hand(actor).ok_or("not_holding_item")?.ware.clone();
        let festive = prop_kind(ware.kind).ok_or("cannot_use")?;
        if self.players[&actor].thrown.is_some_and(|t| self.tick.saturating_sub(t) < THROW_EVERY) { return Err("throw_cooldown".into()); }
        let prop = self.goods_prop(festive).ok_or("festive_sold_out")?;
        let h = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?;
        let level = f32::from(ware.phase & (ROAST_BURNS - 1)) / ROAST_STEPS;
        self.festive.items.insert(prop, FestiveItem { prop, kind: festive, world_tick: self.tick, toasted: festive == MARSHMALLOW && level >= ROAST_GOLDEN, roast_start: None, cook: 0 });
        self.festive_place(prop, Pose::from_translation(from), true);
        if festive == MARSHMALLOW { self.fires.roast.insert(prop, Roast { level, flame: 0., burning: ware.phase & ROAST_BURNS != 0, shown: -1 }); }
        let runner = self.route_runner(actor, self.physics.bodies[self.players[&actor].body].linvel());
        let body = &mut self.physics.bodies[self.props[prop].body];
        let pace = throw_velocity(look, body.mass(), strength.clamp(0., 1.), runner);
        body.set_linvel(pace, true);
        body.set_angvel(look.cross(Vector::Y) * -4. * strength.clamp(0., 1.), true);
        self.players.get_mut(&actor).unwrap().thrown = Some(self.tick);
        if ware.kind == BAG_CRACKER && ware.phase != 0 {
            let left = (h.since + crate::ticks(PETARD_FUSE)).saturating_sub(self.tick).max(1);
            self.petard_light(prop, actor, left as f64 / f64::from(TICK_HZ));
        }
        self.goods_out(prop, actor, ware);
        Ok(prop)
    }
    /// What one holds with the grabber goes into the bag: a thing of the stall's, or a cup with what is left in it.
    fn goods_keep(&mut self, actor: i32) -> Result<()> {
        if self.bar_glass_keep(actor)? { return Ok(()); }
        let prop = self.players[&actor].grab.as_ref().ok_or("not_holding_item")?.prop;
        let cup = self.drinks.iter().position(|d| d.prop == prop);
        if cup.is_none() && !self.festive.items.contains_key(&prop) { return Err("not_holding_item".into()); }
        if self.prop_holders(prop).any(|other| other != actor) { return Err("shared_item".into()); }
        if self.festive_burns(prop) { return Err("item_lit".into()); }
        let ware = self.goods_of_prop(prop);
        self.goods.out.remove(&prop);
        self.festive.items.remove(&prop);
        match cup {
            // (The cup itself goes home, full; an empty one leaves nothing in the bag.)
            Some(d) => { self.cup_let_go(prop); self.cup_back(d); }
            None => self.festive_park(prop),
        }
        let tick = self.tick;
        if let Some(ware) = ware { self.goods.bags.entry(actor).or_default().put(ware, tick); }
        Ok(())
    }
    fn cup_let_go(&mut self, prop: usize) {
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) { p.grab = None; }
            if p.hand_prop.is_some_and(|(h, _)| h == prop) { p.hand_prop = None; }
        }
    }
    /// A cup for a drink out of a bag: one in stock under the stall, else one from a table where nobody stands.
    fn cup_free(&self, kind: usize) -> Option<usize> {
        let mine = |d: &usize| d % CUP_KINDS.len() == kind && self.prop_holders(self.drinks[*d].prop).next().is_none();
        let stock = (0..self.drinks.len()).filter(mine).find(|&d| !self.map.table_drink(d) && self.physics.bodies[self.props[self.drinks[d].prop].body].is_fixed());
        stock.or_else(|| {
            (0..self.drinks.len()).filter(mine).filter(|&d| self.map.table_drink(d) && self.drinks[d].sips == CUP_SIPS && !self.goods.out.contains_key(&self.drinks[d].prop)).filter_map(|d| {
                let prop = &self.props[self.drinks[d].prop];
                let at = self.physics.bodies[prop.body].translation();
                if at.distance(prop.home.translation) > CUP_AWAY { return None; }
                let near = self.players.values().map(|p| self.physics.bodies[p.body].translation().distance(at)).fold(f32::MAX, f32::min);
                (near > CUP_ALONE).then_some((d, near))
            }).max_by(|a, b| a.1.total_cmp(&b.1)).map(|(d, _)| d)
        })
    }
    /// A drink out of the bag: a cup before the eyes, with what was left in it, and the client takes hold of it.
    fn cup_take(&mut self, actor: i32, kind: u8) -> Result<()> {
        let p = &self.players[&actor];
        if p.grab.is_some() { return Err("already_holding".into()); }
        if self.activities.riding(&actor) { return Err("cannot_use".into()); }
        if !self.goods.bags.get(&actor).is_some_and(|b| b.has(kind)) { return Err("no_item".into()); }
        let d = self.cup_free(usize::from(kind - BAG_DRINK)).ok_or("drink_out")?;
        let prop = self.drinks[d].prop;
        let pose = self.take_pose(actor, prop)?;
        let (tick, gifts) = (self.tick, self.gift_may_come(kind));
        let (ware, _) = self.goods.bags.get_mut(&actor).unwrap().draw(kind, tick, gifts, false)?;
        self.goods_stow(actor);
        self.props[prop].still = 0;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_position(pose, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let c = &mut self.drinks[d];
        match &ware.cup { Some(kept) => c.unpack(kept), None => c.fill() }
        c.bought = actor;
        c.serial += 1;
        // Straight into the hand, held by its middle as every light thing is: it does not fall while the question goes to and fro.
        let far = pose.translation.distance(self.eye(&self.players[&actor])).clamp(HOLD_MIN, HOLD_MAX);
        let p = self.players.get_mut(&actor).unwrap();
        let yaw = p.input.as_ref().map_or(p.camera_yaw, |i| i.yaw);
        p.grab = Some(Grab { prop, local_point: Vector::ZERO, surface: Vector::ZERO, distance: far, yaw, rotation: pose.rotation, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        p.hand_prop = Some((prop, tick));
        self.goods_out(prop, actor, ware);
        let handed = &mut self.festive.gift.handed;
        handed.push_back((actor, prop, tick));
        if handed.len() > 64 { handed.pop_front(); }
        Ok(())
    }

    // ---- what 2.36.1 knows of it: its three slots and its bag of six, out of the same goods
    fn older_saved(&self) -> (BTreeMap<String, [u8; 4]>, BTreeMap<String, GiftSlots>, BTreeMap<String, u8>) {
        let (mut bags, mut slots, mut more) = (BTreeMap::new(), BTreeMap::new(), BTreeMap::new());
        for (name, bag) in self.goods_saved().bags {
            let mut units: Vec<GiftUnit> = Vec::new();
            for (k, n) in bag.sealed.iter().chain(&bag.gifts).filter(|(k, _)| usize::from(**k) < GIFT_KINDS) {
                units.extend(std::iter::repeat_n(GiftUnit { kind: *k, toasted: false }, usize::from(*n).min(SPARKLER_PURSE.into())));
            }
            for w in bag.open.iter().filter(|w| usize::from(w.kind) < GIFT_KINDS) { units.push(GiftUnit { kind: w.kind, toasted: usize::from(w.kind) == MARSHMALLOW && f32::from(w.phase) / ROAST_STEPS >= ROAST_GOLDEN }); }
            // Drinks have only the slots; sparklers find a place anywhere.
            units.sort_by_key(|u| (!is_drink(u.kind), !u.toasted, usize::from(u.kind) == SPARKLER, u.kind));
            let mut mine = GiftSlots::default();
            let mut rest = [0u8; 4];
            let mut sparks = 0u8;
            for (n, u) in units.into_iter().enumerate() {
                if let Some(slot) = mine.get_mut(n) { *slot = Some(u); continue; }
                let k = usize::from(u.kind);
                if k < 4 && rest.iter().sum::<u8>() < 6 { rest[k] += 1; } else if k == SPARKLER { sparks = sparks.saturating_add(1).min(SPARKLER_PURSE - 6); }
            }
            if mine.iter().any(Option::is_some) && slots.len() < GIFT_NAMES { slots.insert(name.clone(), mine); }
            if rest != [0; 4] && bags.len() < GIFT_NAMES { bags.insert(name.clone(), rest); }
            if sparks > 0 { more.insert(name, sparks); }
        }
        (bags, slots, more)
    }
    /// A save of 2.36.1: what was in slots and bags goes into the one bag, as gifts (they were).
    fn older_load(&mut self, bags: BTreeMap<String, [u8; 4]>, slots: BTreeMap<String, GiftSlots>) {
        // A damaged entry is dropped, not the room.
        let gift = |k: u8, toasted: bool| good(k.into()).map(|g| Ware { gift: true, phase: if toasted && usize::from(k) == MARSHMALLOW { (ROAST_GOLDEN * ROAST_STEPS + 1e-3).ceil() as u8 } else { 0 }, ..Ware::new(g) });
        for (name, g) in bags.into_iter().filter(|(name, g)| name.chars().count() <= 64 && g.iter().map(|n| u32::from(*n)).sum::<u32>() <= 6).take(GOODS_NAMES) {
            let mine = self.goods.kept.entry(name).or_default();
            for (k, n) in g.into_iter().enumerate() { for _ in 0..n { if let Some(w) = gift(k as u8, false) { mine.put(w); } } }
        }
        for (name, s) in slots.into_iter().filter(|(name, s)| name.chars().count() <= 64 && s.iter().flatten().all(|u| usize::from(u.kind) < GIFT_KINDS)).take(GOODS_NAMES) {
            let mine = self.goods.kept.entry(name).or_default();
            for u in s.into_iter().flatten() { if let Some(w) = gift(u.kind, u.toasted) { mine.put(w); } }
        }
    }
    /// The side file's sparklers beyond the six (engine.rs, EstateFile).
    pub(crate) fn gift_sparklers_saved(&self) -> BTreeMap<String, u8> { self.older_saved().2 }
    pub(crate) fn gift_sparklers_load(&mut self, sparklers: BTreeMap<String, u8>) {
        for (name, n) in sparklers.into_iter().filter(|(name, _)| name.chars().count() <= 64).take(GOODS_NAMES) {
            let mine = self.goods.kept.entry(name).or_default().gifts.entry(SPARKLER as u8).or_default();
            *mine = mine.saturating_add(n.into()).min(GOODS_PURSE);
        }
    }
}

/// How the marshmallow in a hand is doing, finer than it is told.
#[derive(Clone, Copy)]
struct HandRoast { id: u64, last: Vector, level: f32, flame: f32, burning: bool }

impl Goods {
    /// Firecrackers whose fuse burns in a hand.
    fn lit_in_hands(&self) -> usize { self.bags.values().filter(|b| b.hand.as_ref().is_some_and(|h| h.ware.kind == BAG_CRACKER && h.ware.phase != 0)).count() }
}
impl GoodsBag {
    fn has(&self, kind: u8) -> bool { self.sealed.contains_key(&kind) || self.gifts.contains_key(&kind) || self.open.iter().any(|(w, _)| w.kind == kind) }
    /// All of a kind, wherever it is: for the tests and the checks.
    #[cfg(test)]
    fn count(&self, kind: u8) -> usize {
        usize::from(self.sealed.get(&kind).copied().unwrap_or(0) + self.gifts.get(&kind).copied().unwrap_or(0)) + self.open.iter().filter(|(w, _)| w.kind == kind).count()
            + self.hand.iter().chain(&self.worn).filter(|h| h.ware.kind == kind).count()
    }
}

#[cfg(test)]
impl Room {
    /// How many of a kind this guest has, wherever they are.
    fn has(&self, a: i32, kind: u8) -> usize { self.goods.bags.get(&a).map_or(0, |b| b.count(kind)) }
    fn held(&self, a: i32) -> Option<u8> { self.goods.hand(a).map(|h| h.ware.kind) }
    /// Bought ones, straight into the bag.
    fn stock_up(&mut self, a: i32, kind: u8, n: usize) {
        let tick = self.tick;
        for _ in 0..n { self.goods.bags.entry(a).or_default().put(Ware::new(good(kind.into()).unwrap()), tick); }
    }
    /// The stall's cup of a kind stood on the counter, full (how a drink was sold until 2.36.1): for what the rules of cups say.
    fn serve_cup(&mut self, a: i32, kind: usize) -> usize {
        let d = self.map.drinks.len() + kind;
        let prop = self.drinks[d].prop;
        let at = self.physics.bodies[self.players[&a].body].translation();
        let spot = self.stall_serving_spot(at, Some(prop)).unwrap();
        self.festive_place(prop, Pose::from_translation(spot + Vector::Y * (CUP_SHAPE[kind].0 + 0.01)), true);
        let c = &mut self.drinks[d];
        c.fill();
        c.bought = a;
        c.serial += 1;
        d
    }
    /// One of them set down before the guest: a prop of the world.
    fn put_out(&mut self, a: i32, kind: u8) -> usize {
        if self.has(a, kind) == 0 { self.stock_up(a, kind, 1); }
        if self.held(a) != Some(kind) { self.goods_take(a, kind.into()).unwrap(); }
        self.players.get_mut(&a).unwrap().thrown = None;
        let prop = self.goods_let_out(a, 0., None).unwrap();
        self.players.get_mut(&a).unwrap().thrown = None;
        prop
    }
}
