// Soap bubbles that freeze in the frost, and the guests' own glass baubles (goods.rs is the frame; they hang on the great tree outdoors, great_tree.rs).

/// As Mod/BubbleLook.cs: from the key to the breath, and how long a breath may be before what it blows bursts.
const BUBBLE_LEAD: f64 = 0.34;
const BUBBLE_GREEDY: f64 = 2.9;
const BUBBLE_STRING: f64 = 1.6;
/// Told for so long only; whoever has heard of them knows their whole way.
const BUBBLE_TOLD: f64 = 1.5;
const BUBBLE_COLD: u32 = 1;
const BUBBLE_BIG: u32 = 2;
const CUE_GREEDY: u32 = 1;
const CUE_POP: u32 = 2;
const CUE_TING: u32 = 3;

const BAUBLE_PLAIN: u8 = 0;
const BAUBLE_CHOSEN: u8 = 1;

impl Room {
    // ---- bubbles
    /// From the mouth, where this guest looks; whether the frost gets them.
    fn bubble_breath(&self, actor: i32) -> (Vector, Vector, bool) {
        let p = &self.players[&actor];
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        let look = aim(yaw, pitch.clamp(-70., 70.));
        let cold = p.wing.is_none() && !p.in_doorway() && !self.bonfire_covered(feet + Vector::Y * 1.2, 0.3);
        (self.eye(p) + look * 0.30 - Vector::Y * 0.08, look, cold)
    }
    fn bubbles_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let tick = self.tick;
        let (hold, busy) = self.goods.hand(actor).map(|h| (h.hold, h.busy)).ok_or("no_item")?;
        match k {
            // (Letting go is never refused.)
            GoodsAct::Hold { on: false } => {
                if hold == 0 { return Ok(()); }
                let held = (tick - hold) as f64 / crate::ticks(1.) as f64;
                let h = self.goods.hand_mut(actor).ok_or("no_item")?;
                (h.hold, h.busy) = (0, tick + crate::ticks(0.5));
                if held < BUBBLE_LEAD + 0.25 { return Ok(()); }
                let size = (((held - BUBBLE_LEAD) / (BUBBLE_GREEDY - BUBBLE_LEAD)).clamp(0., 1.) * 255.) as u32;
                self.bubble_blown(actor, BUBBLE_BIG | size << 8);
            }
            _ if tick < busy || hold > 0 => return Err("goods_busy".into()),
            GoodsAct::Use => {
                self.goods.hand_mut(actor).ok_or("no_item")?.busy = tick + crate::ticks(BUBBLE_STRING);
                self.bubble_blown(actor, 0);
            }
            GoodsAct::Hold { on: true } => self.goods.hand_mut(actor).ok_or("no_item")?.hold = tick,
            GoodsAct::Give { to } => self.goods_pass(actor, *to)?,
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    fn bubble_blown(&mut self, actor: i32, what: u32) {
        let (at, way, cold) = self.bubble_breath(actor);
        let chance = goods_mix(self.goods.serial + 1, self.tick ^ actor as u64) as u32 & 0xffff;
        self.goods.tell(DID_OUT, BUBBLES, actor, 0, self.tick, BUBBLE_TOLD, what | u32::from(cold) * BUBBLE_COLD | chance << 16, at, way);
        self.goods.spend(actor, BUBBLES);
    }
    /// Whoever cannot stop blowing.
    fn bubbles_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.hand_mut(actor).filter(|h| h.ware.kind == BUBBLES && h.hold > 0 && tick > h.hold + crate::ticks(BUBBLE_GREEDY)) else { return };
        (h.hold, h.busy) = (0, tick + crate::ticks(0.6));
        let (at, way, _) = self.bubble_breath(actor);
        self.goods.tell(DID_CUE, BUBBLES, actor, 0, tick, 1.5, CUE_GREEDY, at, way);
        self.goods.spend(actor, BUBBLES);
        self.revision += 1;
    }
    /// The bubble is where the finger's own game drew it: the world passes it on, no more. (Its number, not its place, is what
    /// everybody agrees on.)
    fn bubble_pop(&mut self, actor: i32, id: u32, n: u8) -> Result<()> {
        if id > 0xff_ffff || n > 15 || u64::from(id) > self.goods.serial & 0xff_ffff { return Err("cannot_use".into()); }
        self.goods.tell(DID_CUE, BUBBLES, actor, 0, self.tick, 1.5, CUE_POP | u32::from(n) << 4 | id << 8, Vector::ZERO, Vector::ZERO);
        Ok(())
    }

    // ---- the bauble; where it hangs is great_tree.rs
    fn bauble_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, BAUBLE)?;
        let tick = self.tick;
        let own = title_clean(&self.players[&actor].name);
        let year = self.year_kept();
        let h = self.goods.hand_mut(actor).ok_or("no_item")?;
        match (k, h.ware.phase) {
            // Form, painting and colour; with that it bears its owner's name. One's own may be chosen anew.
            (GoodsAct::Set { n, .. }, phase) => {
                if *n > 0xff || phase != BAUBLE_PLAIN && h.ware.text != own { return Err("cannot_use".into()); }
                (h.ware.v, h.ware.phase, h.since, h.busy) = (*n, BAUBLE_CHOSEN, tick, tick + crate::ticks(0.5));
                h.ware.text = if own.is_empty() { year.to_string() } else { own };
            }
            (GoodsAct::Hang { seat }, BAUBLE_CHOSEN) => self.ornament_hang(actor, *seat)?,
            (GoodsAct::Give { to }, _) => self.goods_pass(actor, *to)?,
            (GoodsAct::Throw { strength, aim }, BAUBLE_CHOSEN) => self.goods_throw(actor, *strength, *aim)?,
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
}
