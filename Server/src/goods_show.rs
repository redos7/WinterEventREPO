// The four that are a show: a sky lantern, a golden fountain, the glasses of the new year, a postcard (goods.rs is the frame).

const LANTERN_FOLDED: u8 = 0;
/// Open in the hands, its wick alight, filling with warm air.
const LANTERN_FILLS: u8 = 1;
/// As Mod/SkyLanternLook.cs has them: full after so long, strong enough to be let go a little before that, and seen for so long.
const LANTERN_PULLS: f64 = 6.0;
const LANTERN_ALOFT: f64 = 101.;
/// Head room for whoever lets one go: the free sky.
const LANTERN_WIDE: f32 = 0.3;

/// As Mod/FountainLook.cs: fuse, jet, the black shell, ash.
const FOUNTAIN_BURNS: f64 = 85.1;
const FOUNTAIN_FUSE: f64 = 2.6;
const FOUNTAIN_JET: f64 = 30.;
/// One that nobody lights goes back to whom it belongs.
const FOUNTAIN_WAITS: f64 = 600.;
const FOUNTAIN_TALL: f32 = 3.6;
/// How near one must be to light one that stands, and how near a burning one lights its neighbour.
const FOUNTAIN_LIGHT: f32 = 2.2;
const FOUNTAIN_CATCH: f32 = 0.9;
const FOUNTAIN_LIT: u32 = 1;
/// It was a gift of the host's, and goes home as one.
const FOUNTAIN_GIFT: u32 = 2;

const CARD_BLANK: u8 = 0;
const CARD_CLOSED: u8 = 1;
const CARD_OPEN: u8 = 2;
const CARD_PICTURES: u32 = 6;
/// Letters on a card, and how much may be sent for them before it is cleaned.
const CARD_WORDS: usize = 140;
const CARD_RAW: usize = 600;
/// Between who wrote it and what: neither can hold it (title_clean).
const CARD_FROM: char = '\n';

impl Room {
    fn lantern_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, LANTERN)?;
        let tick = self.tick;
        let (phase, since, id) = self.goods.hand(actor).map(|h| (h.ware.phase, h.since, h.id)).ok_or("no_item")?;
        match (k, phase) {
            (GoodsAct::Use, LANTERN_FOLDED) => {
                self.lantern_sky(actor)?;
                let h = self.goods.hand_mut(actor).ok_or("no_item")?;
                (h.ware.phase, h.since, h.busy) = (LANTERN_FILLS, tick, tick + crate::ticks(1.));
            }
            (GoodsAct::Use, LANTERN_FILLS) => {
                if tick < since + crate::ticks(LANTERN_PULLS) { return Err("goods_busy".into()); }
                let from = self.lantern_sky(actor)?;
                self.goods.finish(actor, LANTERN);
                // Everybody works out the way it takes from these few numbers: which one it is (its paper and its flutter are the ones it had in the hand), how long it had been filling.
                let filled = (tick - since).min(crate::ticks(20.)) as u32;
                let v = (id as u32 & 0xffff) << 16 | filled & 0xffff;
                self.goods.tell(DID_OUT, LANTERN, actor, 0, tick, LANTERN_ALOFT, v, from, self.lantern_wind());
            }
            (GoodsAct::Give { to }, LANTERN_FOLDED) => self.goods_pass(actor, *to)?,
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    /// Where this guest holds it; only under the open sky, or it would hang under the ceiling.
    fn lantern_sky(&self, actor: i32) -> Result<Vector> {
        let p = &self.players[&actor];
        let at = self.physics.bodies[p.body].translation();
        let feet = at - Vector::Y * p.half();
        if p.wing.is_some() || p.in_doorway() || self.activities.riding(&actor) || self.bonfire_covered(feet + Vector::Y * 1.2, LANTERN_WIDE) { return Err("lantern_needs_sky".into()); }
        let (s, c) = p.camera_yaw.to_radians().sin_cos();
        Ok(feet + Vector::Y * 0.66 + Vector::new(s, 0., c) * 0.50)
    }
    /// The estate's wind (Mod/EstateWind.cs, Prevailing) above the roofs, metres a second.
    fn lantern_wind(&self) -> Vector { Vector::new(0.8, 0., -0.6) * 0.72 }
    /// Folded again, its wick out, wherever it goes that is not the sky.
    fn lantern_fold(ware: &mut Ware) { if ware.kind == LANTERN { ware.phase = LANTERN_FOLDED; } }

    fn fountain_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, FOUNTAIN)?;
        match k {
            // Tapped: set down and lit. Held: only set down, for a row of them; whoever passes may light it.
            GoodsAct::Use => self.fountain_place(actor, true),
            GoodsAct::Hold { on: true } => self.fountain_place(actor, false),
            GoodsAct::Give { to } => self.goods_pass(actor, *to),
            _ => Err("cannot_use".into()),
        }
    }
    fn fountain_place(&mut self, actor: i32, lit: bool) -> Result<()> {
        if self.goods.salutes_off { return Err("salutes_off".into()); }
        let p = &self.players[&actor];
        if !p.grounded || p.wing.is_some() || p.in_doorway() || self.activities.riding(&actor) { return Err("fountain_no_room".into()); }
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
        let mut found = None;
        'far: for far in [1.35, 1.0, 1.7] {
            for turn in [0f32, 25., -25., 50., -50., 90., -90.] {
                let (s, c) = (p.camera_yaw + turn).to_radians().sin_cos();
                let dir = Vector::new(s, 0., c);
                let start = feet + dir * far + Vector::Y * 0.7;
                let Some((_, down)) = self.physics.cast_ray_and_get_normal(&Ray::new(start, Vector::NEG_Y), 1.3, true, fixed) else { continue };
                let at = start - Vector::Y * down.time_of_impact;
                if down.normal.y < 0.8 || (at.y - feet.y).abs() > 0.55 { continue; }
                // Nothing between, free air over it, and no other one on the same spot.
                if self.physics.cast_ray(&Ray::new(feet + Vector::Y * 0.6, dir), far + 0.1, true, fixed).is_some() { continue; }
                if self.map.roofed(at.x, at.y, at.z) && self.physics.cast_ray(&Ray::new(at + Vector::Y * 0.1, Vector::Y), FOUNTAIN_TALL, true, fixed).is_some() { continue; }
                if self.goods.events.iter().any(|e| e.what == DID_OUT && stands(e.kind) && self.stands_there(e) && e.at.distance(at) < 0.34) { continue; }
                found = Some((at, down.normal));
                break 'far;
            }
        }
        let (at, up) = found.ok_or("fountain_no_room")?;
        let gift = self.goods.hand(actor).is_some_and(|h| h.ware.gift);
        self.goods.finish(actor, FOUNTAIN);
        let tick = self.tick;
        self.goods.tell(DID_OUT, FOUNTAIN, actor, 0, tick, if lit { FOUNTAIN_BURNS } else { FOUNTAIN_WAITS }, u32::from(lit) | if gift { FOUNTAIN_GIFT } else { 0 }, at, up);
        Ok(())
    }
    /// Not yet a heap of ash.
    fn fountain_stands(&self, e: &GoodsEvent) -> bool { e.v & FOUNTAIN_LIT == 0 || self.tick < e.start + crate::ticks(FOUNTAIN_FUSE + FOUNTAIN_JET + 6.) }
    /// A match to the nearest one that stands unlit. The world finds it: nobody has to aim at a fuse.
    fn fountain_match(&mut self, actor: i32) -> Result<()> {
        let p = &self.players[&actor];
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        if self.goods.salutes_off { return Err("salutes_off".into()); }
        let k = self.goods.events.iter().enumerate().filter(|(_, e)| e.what == DID_OUT && stands(e.kind) && e.v & FOUNTAIN_LIT == 0)
            .map(|(k, e)| (k, e.at.distance(feet))).filter(|(_, d)| *d < FOUNTAIN_LIGHT).min_by(|a, b| a.1.total_cmp(&b.1)).map(|(k, _)| k).ok_or("out_of_reach")?;
        self.fountain_kindle(k);
        Ok(())
    }
    /// It stays where it is and is told anew, burning: a new number, so that everybody begins its fuse with the world.
    fn fountain_kindle(&mut self, k: usize) {
        let e = self.goods.events.remove(k);
        self.goods.tell(DID_OUT, e.kind, e.actor, 0, self.tick, salute_burns(e.kind), e.v | FOUNTAIN_LIT, e.at, e.way);
        self.revision += 1;
    }
    /// Sparks light a neighbour's fuse; one that nobody lit goes home.
    fn fountains_step(&mut self) {
        let tick = self.tick;
        if tick % crate::ticks(0.25).max(1) != 0 { return; }
        let burning: Vec<Vector> = self.goods.events.iter().filter(|e| e.what == DID_OUT && stands(e.kind) && e.v & FOUNTAIN_LIT != 0)
            .filter(|e| (e.start + crate::ticks(SALUTE_FUSE + 0.3)..e.start + crate::ticks(SALUTE_FUSE + salute_ground_fire(e.kind))).contains(&tick)).map(|e| e.at).collect();
        if let Some(k) = self.goods.events.iter().position(|e| e.what == DID_OUT && stands(e.kind) && e.v & FOUNTAIN_LIT == 0 && burning.iter().any(|b| b.distance(e.at) < FOUNTAIN_CATCH)) { self.fountain_kindle(k); }
        let late: Vec<(u64, i32, u8, bool)> = self.goods.events.iter().filter(|e| e.what == DID_OUT && stands(e.kind) && e.v & FOUNTAIN_LIT == 0 && tick + crate::ticks(1.) >= e.until).map(|e| (e.id, e.actor, e.kind, e.v & FOUNTAIN_GIFT != 0)).collect();
        for (id, owner, kind, gift) in late {
            self.goods.events.retain(|e| e.id != id);
            if self.players.contains_key(&owner) { self.fountain_home(owner, kind, gift); }
            self.revision += 1;
        }
    }

    /// Whoever goes takes along what stands unlit: it is nobody else's, and the save of those who left knows no snow.
    fn fountains_home(&mut self, actor: i32) {
        let mine = |e: &GoodsEvent| e.what == DID_OUT && stands(e.kind) && e.actor == actor && e.v & FOUNTAIN_LIT == 0;
        let home: Vec<(u8, bool)> = self.goods.events.iter().filter(|e| mine(e)).map(|e| (e.kind, e.v & FOUNTAIN_GIFT != 0)).collect();
        self.goods.events.retain(|e| !mine(e));
        for (kind, gift) in home { self.fountain_home(actor, kind, gift); }
    }
    fn fountain_home(&mut self, who: i32, kind: u8, gift: bool) {
        let Some(g) = good(kind.into()) else { return };
        let tick = self.tick;
        self.goods.bags.entry(who).or_default().put(Ware { gift, ..Ware::new(g) }, tick);
        self.revision += 1;
    }

    fn glasses_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, GLASSES)?;
        // (`Use` with them on the face, not in the hand, does not come here: the bag's key takes them off.)
        match k {
            GoodsAct::Use | GoodsAct::Hold { on: true } => self.goods_wear(actor),
            GoodsAct::Give { to } => self.goods_pass(actor, *to),
            _ => Err("cannot_use".into()),
        }
    }

    fn postcard_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        if self.goods.cards_off { return Err("postcards_off".into()); }
        self.goods_idle(actor, POSTCARD)?;
        let tick = self.tick;
        let own = self.players[&actor].name.clone();
        let h = self.goods.hand_mut(actor).ok_or("no_item")?;
        match (k, h.ware.phase) {
            (GoodsAct::Set { n, text }, phase) => {
                // A card is written by one: until it is given it may be written over, after that by nobody.
                let from = h.ware.text.split(CARD_FROM).next().unwrap_or("");
                if *n >= CARD_PICTURES || text.chars().count() > CARD_RAW || phase != CARD_BLANK && from != title_clean(&own) { return Err("cannot_use".into()); }
                let words = title_clean(text);
                if words.is_empty() { return Err("postcard_empty".into()); }
                if words.chars().count() > CARD_WORDS { return Err("postcard_too_long".into()); }
                (h.ware.v, h.ware.text) = (*n, format!("{}{CARD_FROM}{words}", title_clean(&own)));
                (h.ware.phase, h.since, h.busy) = (CARD_CLOSED, tick, tick + crate::ticks(0.6));
            }
            (GoodsAct::Use, CARD_CLOSED) => (h.ware.phase, h.since, h.busy) = (CARD_OPEN, tick, tick + crate::ticks(0.5)),
            (GoodsAct::Use, CARD_OPEN) => (h.ware.phase, h.since, h.busy) = (CARD_CLOSED, tick, tick + crate::ticks(0.5)),
            (GoodsAct::Give { to }, _) => {
                // It is handed over closed, and the friend opens it.
                if h.ware.phase == CARD_OPEN { h.ware.phase = CARD_CLOSED; }
                self.goods_pass(actor, *to)?;
            }
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    /// The host's switch: no card is sold, written or read while it is off; what one has stays in the bag.
    fn postcards_allow(&mut self, actor: i32, allow: bool) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if self.goods.cards_off == !allow { return Ok(()); }
        self.goods.cards_off = !allow;
        if !allow {
            let holders: Vec<i32> = self.goods.bags.iter().filter(|(_, b)| b.hand.as_ref().is_some_and(|h| h.ware.kind == POSTCARD)).map(|(a, _)| *a).collect();
            for a in holders { self.goods_stow(a); }
        }
        self.revision += 1;
        Ok(())
    }
}
