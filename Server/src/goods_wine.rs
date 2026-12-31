// The bottle of sparkling wine (RED, 30 Dec 2026): one shakes it, the cork flies, and one pours for one's friends: into any cup one
// looks at, over a friend's lips, or, looking up, into one's own mouth. It is a thing of its guest like all the stall's goods, never a
// prop. Mod/GoodsWine.cs draws it and pours by the same rules, so that the stream is there at once; how full a cup is, is said here.

/// Thirds of a flute in a full bottle: eight glasses.
const WINE_THIRDS: u8 = 24;
const WINE_CORKED: u8 = 0;
const WINE_OPEN: u8 = 1;
const WINE_EMPTY: u8 = 2;
/// The drink it holds, among the six (drinks.rs CUP_KINDS), and how much of it runs in a second (m³): a flute in two and a quarter.
const WINE_DRINK: usize = 4;
const WINE_RUNS: f32 = 95e-6;
/// Held, a corked one is shaken as hard as it goes in so many seconds; it calms down with this time constant.
const WINE_SHAKEN: f32 = 2.5;
const WINE_CALMS: f32 = 40.;
/// A cork from a well shaken one takes so many thirds along as foam.
const WINE_FOAM: f32 = 5.;
const WINE_POP: f64 = 0.9;
/// How far one pours, and how near one must look to a cup's opening or a friend's lips.
const WINE_REACH: f32 = 2.3;
const WINE_NEAR: f32 = 0.24;
/// Looking up so far one drinks oneself (CabaretDrinks.LooksUp).
const WINE_UP: f32 = -14.;
const CUE_CORK: u32 = 1;
/// An empty one set down stands about for a minute.
const WINE_STANDS: f64 = 60.;

#[derive(Clone, Copy, Debug, PartialEq)]
enum WineGoes { Own, Lips(i32), Cup(usize), Down }

impl Room {
    fn wine_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let tick = self.tick;
        // (Letting go of the key is never refused.)
        if let GoodsAct::Hold { on } = k {
            let h = self.goods.hand_mut(actor).ok_or("no_item")?;
            if *on && (tick < h.busy || h.ware.phase == WINE_EMPTY) { return Err("cannot_use".into()); }
            if h.ware.phase == WINE_CORKED { (h.ware.v, h.since) = (wine_shaken(h, tick), tick); }
            h.hold = if *on { tick.max(1) } else { 0 };
            return Ok(());
        }
        if matches!(k, GoodsAct::Ask { .. }) { return Err("cannot_use".into()); }
        self.goods_idle(actor, WINE)?;
        let phase = self.goods.hand_mut(actor).ok_or("no_item")?.ware.phase;
        match (k, phase) {
            (GoodsAct::Use, WINE_CORKED) => {
                let p = &self.players[&actor];
                let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
                let at = self.eye(p) + aim(yaw, 0.) * 0.45 - Vector::Y * 0.1;
                let way = (aim(yaw, pitch.min(20.)) + Vector::Y * 0.9).normalize();
                let h = self.goods.hand_mut(actor).ok_or("no_item")?;
                let shaken = wine_shaken(h, tick);
                (h.ware.phase, h.ware.v, h.since, h.busy, h.hold) = (WINE_OPEN, 0, tick, tick + crate::ticks(WINE_POP), 0);
                h.ware.uses -= (shaken as f32 / 100. * WINE_FOAM).round() as u8;
                self.goods.tell(DID_CUE, WINE, actor, 0, tick, 5., CUE_CORK | shaken << 8, at, way * (5. + 5. * shaken as f32 / 100.));
                self.revision += 1;
            }
            // It is put down at one's feet and stands there for a while.
            (GoodsAct::Use, WINE_EMPTY) => {
                let p = &self.players[&actor];
                let yaw = p.input.as_ref().map_or(p.camera_yaw, |i| i.yaw);
                let feet = self.physics.bodies[p.body].translation() + aim(yaw, 0.) * 0.55;
                let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
                let floor = |c: ColliderHandle, _: &Collider| !people.contains(&c);
                let Some((_, down)) = self.physics.cast_ray(&Ray::new(feet, Vector::NEG_Y), 2., true, QueryFilter::default().exclude_sensors().predicate(&floor)) else { return Err("cannot_use".into()) };
                self.goods.finish(actor, WINE);
                self.goods.tell(DID_OUT, WINE, actor, 0, tick, WINE_STANDS, 0, feet - Vector::Y * down, Vector::Y);
                self.revision += 1;
            }
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    fn wine_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.hand_mut(actor).filter(|h| h.ware.kind == WINE && h.ware.phase == WINE_OPEN && h.hold > 0 && tick >= h.busy) else { return };
        // `v` is what has gone of the third now running, in hundred-thousandths: it is kept when the key is let go.
        let part = WINE_RUNS / TICK_HZ as f32;
        h.ware.v += (part / (POURS[WINE_DRINK].full / 3.) * 1e5).round() as u32;
        if h.ware.v >= 100_000 {
            h.ware.v -= 100_000;
            h.ware.uses = h.ware.uses.saturating_sub(1);
            if h.ware.uses == 0 {
                // (An empty bottle is still a bottle.)
                (h.ware.uses, h.ware.phase, h.ware.v, h.hold, h.since) = (1, WINE_EMPTY, 0, 0, tick);
                self.revision += 1;
            }
        }
        if let WineGoes::Cup(j) = self.wine_goes(actor) {
            let kind = j % CUP_KINDS.len();
            let d = &mut self.drinks[j];
            d.measure();
            let sips = d.sips;
            d.take_in(kind, part / POURS[kind].full, std::array::from_fn(|k| if k == WINE_DRINK { 1. } else { 0. }));
            if d.sips != sips { self.revision += 1; }
        }
    }
    /// Where it runs: by what its holder looks at.
    fn wine_goes(&self, actor: i32) -> WineGoes {
        let p = &self.players[&actor];
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        if pitch < WINE_UP { return WineGoes::Own; }
        let (eye, way) = (self.eye(p), aim(yaw, pitch));
        let off = |at: Vector| {
            let along = (at - eye).dot(way);
            (0.35..WINE_REACH).contains(&along).then(|| (at - eye - way * along).length()).filter(|d| *d < WINE_NEAR)
        };
        let cups = (0..self.drinks.len()).filter_map(|j| {
            let body = &self.physics.bodies[self.props[self.drinks[j].prop].body];
            let up = *body.rotation() * Vector::Y;
            if up.y < 0.8 || body.is_fixed() { return None; }
            let kind = j % CUP_KINDS.len();
            off(body.translation() + up * (CUP_LIP[kind].0 - CUP_SHAPE[kind].0)).map(|d| (d, WineGoes::Cup(j)))
        });
        let lips = self.players.iter().filter(|(who, q)| **who != actor && !q.role.flying && !q.removed && q.tumble.is_none())
            .filter_map(|(who, q)| off(self.mouth(q).0).map(|d| (d, WineGoes::Lips(*who))));
        cups.chain(lips).min_by(|a, b| a.0.total_cmp(&b.0)).map_or(WineGoes::Down, |g| g.1)
    }
}
/// How shaken a corked one is by now, 0 to 100.
fn wine_shaken(h: &Held, tick: u64) -> u32 {
    let seconds = |from: u64| tick.saturating_sub(from) as f32 / TICK_HZ as f32;
    let calm = h.ware.v as f32 * (-seconds(h.since) / WINE_CALMS).exp();
    (calm + if h.hold > 0 { seconds(h.hold) / WINE_SHAKEN * 100. } else { 0. }).round().min(100.) as u32
}

#[cfg(test)]
#[path = "goods_wine_tests.rs"]
mod goods_wine_tests;
