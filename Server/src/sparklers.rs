// Sparklers without limits (RED, 24 Dec 2026): any number a guest, lit by the use key wherever they stand, one after another
// without a wait, never out of stock and never too many for the bag. The coins are the price, and each burns its twelve
// seconds. One burns in each hand; the third sends the oldest into the snow at one's feet (or down on the floor), where
// it burns on. Lighting one at a fire, a candle or a friend's still works.

/// Not a rule of the evening: only a client gone mad lights five a second for twelve seconds. Nobody meets it.
const SPARKLER_FLOOD: usize = 64;
/// What a bag can count.
const SPARKLER_PURSE: u8 = 250;
/// From where a planted one enters the snow (or its handle lies) to its burning end, on average.
const PLANTED_TIP: f32 = 0.17;
const PLANT_REACH: f32 = 2.4;
const IN_LEFT: u8 = 1;
const IN_RIGHT: u8 = 2;

impl FestiveShop {
    fn sparklers_burning(&self, actor: i32, tick: u64) -> usize {
        self.events.iter().filter(|e| e.actor == actor && e.kind == SPARKLER && e.until > tick).count()
    }
    /// The burning ones in this guest's hands, the oldest first.
    fn hand_sparklers(&self, actor: i32, tick: u64) -> Vec<usize> {
        let mut all: Vec<_> = self.events.iter().enumerate()
            .filter(|(_, e)| e.actor == actor && e.kind == SPARKLER && e.hand != 0 && e.until > tick).map(|(k, _)| k).collect();
        all.sort_by_key(|&k| self.events[k].id);
        all
    }
    /// What mods before 2.35 are told: everything but the bagged sparklers beyond the newest of each guest, for they know
    /// of one a guest. The rest is in `sparks`.
    fn told_events(&self) -> Vec<&FestiveEvent> {
        self.events.iter().filter(|e| e.kind != SPARKLER || e.prop.is_some() ||
            !self.events.iter().any(|f| f.actor == e.actor && f.kind == SPARKLER && f.prop.is_none() && f.id > e.id)).collect()
    }
    /// Every bagged sparkler that burns, short, for hundreds may: [id, guest, start, ticks, hand], and for a planted one
    /// (hand 0) where it stands in centimetres and which way it leans in hundredths.
    fn sparks(&self) -> Vec<Value> {
        self.events.iter().filter(|e| e.kind == SPARKLER && e.prop.is_none()).map(|e| {
            let len = e.until - e.start;
            if e.hand != 0 { return json!([e.id, e.actor, e.start, len, e.hand]); }
            let c = |v: f32| (v * 100.).round() as i32;
            let up = e.up.unwrap_or([0., 1., 0.]);
            json!([e.id, e.actor, e.start, len, 0, c(e.at[0]), c(e.at[1]), c(e.at[2]), c(up[0]), c(up[1]), c(up[2])])
        }).collect()
    }
}

impl Room {
    /// The burning end of one, wherever it is.
    fn spark_tip(&self, e: &FestiveEvent) -> Option<Vector> {
        match e.prop {
            Some(p) => Some(self.sparkler_tip(p)),
            None if e.hand != 0 => self.hand_sparkler_tip(e.actor),
            None => Some(Vector::from_array(e.at) + Vector::from_array(e.up.unwrap_or([0., 1., 0.])) * PLANTED_TIP),
        }
    }
    /// Whether a guest stands where a thing put down stays put: not in a carriage, nor in the places with a down of their own.
    fn sparkler_ground(&self, actor: i32) -> bool {
        self.players.get(&actor).is_some_and(|p| p.deck.is_none() && !p.in_doorway() && !p.role.flying && p.tumble.is_none())
    }
    /// Where one goes: into what they look at, if it is in reach and lies flat enough, else at their feet.
    fn sparkler_spot(&self, actor: i32, looked: bool, serial: u64) -> Option<(Vector, Vector)> {
        let p = self.players.get(&actor)?;
        let filter = QueryFilter::default().exclude_collider(p.collider).exclude_sensors();
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        let eye = self.eye(p);
        // Never onto a guest, nor onto a thing that will be carried off.
        let find = |from: Vector, way: Vector, far: f32| self.physics.cast_ray_and_get_normal(&Ray::new(from, way), far, true, filter)
            .filter(|(c, hit)| hit.normal.y > 0.6 && !self.players.values().any(|q| q.collider == *c) &&
                self.physics.colliders[*c].parent().is_none_or(|b| !self.physics.bodies[b].is_dynamic()))
            .map(|(_, hit)| from + way * hit.time_of_impact);
        let mut spot = if looked { find(eye, aim(yaw, pitch), PLANT_REACH) } else { None };
        // Beside the feet, each a little further round than the last.
        for step in 0..6 {
            if spot.is_some() { break; }
            let round = yaw + ((serial + step) % 7) as f32 * 24. - 72.;
            let ahead = aim(round, 0.) * (0.62 + 0.09 * ((serial + step) % 3) as f32);
            // (Not through a wall.)
            if self.physics.cast_ray(&Ray::new(eye, ahead.normalize()), ahead.length() + 0.05, true, filter).is_some() { continue; }
            spot = find(eye + ahead, Vector::NEG_Y, 3.2);
        }
        let at = spot?;
        let turn = (serial as f32 * 2.399).sin_cos();
        // In snow it stands, leaning a little; on a floor or a table it lies, its burning end just clear of it.
        let up = if self.map.snowy(at.x, at.y, at.z) { Vector::new(turn.0 * 0.16, 1., turn.1 * 0.16) } else { Vector::new(turn.0, 0.10, turn.1) };
        Some((at, up.normalize()))
    }
    fn sparkler_put(&mut self, k: usize, looked: bool) -> bool {
        let (actor, id) = (self.festive.events[k].actor, self.festive.events[k].id);
        if !self.sparkler_ground(actor) { return false; }
        let Some((at, up)) = self.sparkler_spot(actor, looked, id) else { return false };
        let e = &mut self.festive.events[k];
        e.hand = 0;
        e.at = at.to_array();
        e.up = Some(up.to_array());
        true
    }
    /// Both hands are wanted: the oldest burning one is put down. (Where nothing can be put, a hand holds two.)
    fn sparkler_make_room(&mut self, actor: i32, hands: usize) {
        loop {
            let held = self.festive.hand_sparklers(actor, self.tick);
            if held.len() < hands || !self.sparkler_put(held[0], false) { return; }
        }
    }
    /// The use key with a sparkler out of the bag.
    fn sparkler_use(&mut self, actor: i32) -> Result<()> {
        if self.festive.sparklers_burning(actor, self.tick) >= SPARKLER_FLOOD { return Err("cannot_use".into()); }
        let tip = self.hand_sparkler_tip(actor).ok_or("not_joined")?;
        self.sparkler_make_room(actor, 2);
        let held = self.festive.hand_sparklers(actor, self.tick);
        let left = held.iter().any(|&k| self.festive.events[k].hand == IN_LEFT);
        let b = self.festive.bags.get_mut(&actor).ok_or("no_item")?;
        b.counts[SPARKLER] -= 1;
        b.spend_gift(SPARKLER);
        // The first goes over to the other hand, and the next is in this one already.
        let more = b.counts[SPARKLER] > 0 && !left;
        b.select(more.then_some(SPARKLER), false);
        self.festive.serial += 1;
        let until = self.tick + crate::ticks(self.sparkler_seconds(actor) as f64);
        self.festive.events.push(FestiveEvent {
            id: self.festive.serial, actor, kind: SPARKLER, prop: None, up: None, at: tip.to_array(), start: self.tick, until,
            hand: if left { IN_RIGHT } else { IN_LEFT },
        });
        self.fire_event("light", tip, 0.1, None);
        Ok(())
    }
    /// One out of a slot straight into the hand, as out of the bag: a gifted one always (a full hall takes them out all at once),
    /// a bought one when a prop has no room before the eyes. With something else in the hand it goes into the bag.
    fn sparkler_to_hand(&mut self, actor: i32, gifted: bool) -> Result<()> {
        if !self.sparkler_to_bag(actor, gifted) { return Err("bag_full".into()); }
        if self.festive.hand_busy(actor, self.tick) { return Ok(()); }
        self.festive.bags.get_mut(&actor).unwrap().select(Some(SPARKLER), false);
        self.sparkler_make_room(actor, 2);
        Ok(())
    }
    /// False only beyond what a bag can count.
    fn sparkler_to_bag(&mut self, actor: i32, gifted: bool) -> bool {
        let b = self.festive.bags.entry(actor).or_default();
        if b.counts[SPARKLER] >= SPARKLER_PURSE { return false; }
        b.counts[SPARKLER] += 1;
        b.gifted[SPARKLER] += u8::from(gifted);
        true
    }
    /// The burning one last lit, into the snow or down where they look. It burns on.
    fn sparkler_plant(&mut self, actor: i32) -> Result<()> {
        let k = *self.festive.hand_sparklers(actor, self.tick).last().ok_or("not_holding_item")?;
        if self.sparkler_put(k, true) { Ok(()) } else { Err("out_of_reach".into()) }
    }
}

#[cfg(test)]
#[path = "sparklers_tests.rs"]
mod sparklers_tests;
#[cfg(test)]
#[path = "sparklers_crowd_tests.rs"]
mod sparklers_crowd_tests;
