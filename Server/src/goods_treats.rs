// The five treats: a mandarin, a fortune cookie, a rooster lollipop, a string of sushki, hot chestnuts (goods.rs is the frame).

/// The peel comes off in one spiral.
const PEEL_SECONDS: f64 = 2.8;
const SEGMENT_SECONDS: f64 = 1.1;
const PEEL_WHOLE: u8 = 0;
const PEEL_COMING: u8 = 1;
const PEEL_OFF: u8 = 2;

/// Broken, crumbs, and the slip unrolls.
const CRACK_SECONDS: f64 = 2.4;
const HALF_SECONDS: f64 = 1.3;
const COOKIE_WHOLE: u8 = 0;
const COOKIE_OPENS: u8 = 1;
const COOKIE_READ: u8 = 2;
/// Both halves eaten: the slip alone.
const COOKIE_SLIP: u8 = 3;
/// As many as Mod/GoodsFortunes.cs has.
const FORTUNES: u8 = 64;
const CUE_SLIP: u32 = 1;

const LICK_SECONDS: f64 = 0.9;
const SUSHKA_SECONDS: f64 = 1.2;
const CHESTNUT_SECONDS: f64 = 2.2;

impl Room {
    fn mandarin_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let owner = if let GoodsAct::Ask { of, .. } = k { *of } else { actor };
        self.goods_idle(owner, MANDARIN)?;
        let tick = self.tick;
        let h = self.goods.thing(owner, MANDARIN).ok_or("no_item")?;
        match (k, h.ware.phase) {
            (GoodsAct::Use, PEEL_WHOLE) => {
                h.ware.phase = PEEL_COMING;
                h.since = tick;
                h.busy = tick + crate::ticks(PEEL_SECONDS);
            }
            (GoodsAct::Use, PEEL_OFF) => self.goods_bite(actor, actor, MANDARIN, SEGMENT_SECONDS),
            (GoodsAct::Give { to }, PEEL_OFF) => self.goods_bite(actor, *to, MANDARIN, SEGMENT_SECONDS),
            (GoodsAct::Give { to }, PEEL_WHOLE) => self.goods_pass(actor, *to)?,
            (GoodsAct::Ask { of, .. }, PEEL_OFF) => self.goods_bite(*of, actor, MANDARIN, SEGMENT_SECONDS),
            (GoodsAct::Throw { strength, aim }, PEEL_WHOLE | PEEL_OFF) => self.goods_throw(actor, *strength, *aim)?,
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    fn mandarin_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.hand_mut(actor).filter(|h| h.ware.kind == MANDARIN && h.ware.phase == PEEL_COMING) else { return };
        if tick < h.busy { return; }
        h.ware.phase = PEEL_OFF;
        h.since = tick;
        self.revision += 1;
    }

    fn cookie_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let owner = if let GoodsAct::Ask { of, .. } = k { *of } else { actor };
        self.goods_idle(owner, COOKIE)?;
        let phase = self.goods.thing(owner, COOKIE).ok_or("no_item")?.ware.phase;
        match (k, phase) {
            (GoodsAct::Use, COOKIE_WHOLE) => {
                let fortune = self.fortune(actor);
                let tick = self.tick;
                let h = self.goods.thing(actor, COOKIE).ok_or("no_item")?;
                (h.ware.phase, h.ware.v, h.since, h.busy) = (COOKIE_OPENS, fortune, tick, tick + crate::ticks(CRACK_SECONDS));
            }
            (GoodsAct::Use, COOKIE_READ) => self.cookie_half(actor, actor),
            (GoodsAct::Give { to }, COOKIE_READ) => self.cookie_half(actor, *to),
            (GoodsAct::Ask { of, .. }, COOKIE_READ) => self.cookie_half(*of, actor),
            (GoodsAct::Give { to }, COOKIE_WHOLE) => self.goods_pass(actor, *to)?,
            // The slip is let go and flutters down.
            (GoodsAct::Use, COOKIE_SLIP) => {
                let v = self.goods.thing(actor, COOKIE).map_or(0, |h| h.ware.v);
                self.goods.finish(actor, COOKIE);
                self.goods.tell(DID_CUE, COOKIE, actor, 0, self.tick, 4., CUE_SLIP | v << 8, Vector::ZERO, Vector::ZERO);
            }
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
    fn cookie_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.hand_mut(actor).filter(|h| h.ware.kind == COOKIE && h.ware.phase == COOKIE_OPENS) else { return };
        if tick < h.busy { return; }
        h.ware.phase = COOKIE_READ;
        h.since = tick;
        self.revision += 1;
    }
    /// A half is eaten; the slip stays when both are.
    fn cookie_half(&mut self, owner: i32, eater: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.thing(owner, COOKIE) else { return };
        let last = h.ware.uses == 1;
        if last { h.ware.uses = 2; }
        self.goods_bite(owner, eater, COOKIE, HALF_SECONDS);
        if !last { return; }
        if let Some(h) = self.goods.thing(owner, COOKIE) { (h.ware.phase, h.since) = (COOKIE_SLIP, tick); }
        if let Some(e) = self.goods.events.last_mut() { e.v = 1 | e.v & !0xff; }
    }
    /// None twice an evening for one guest, until all have been read.
    fn fortune(&mut self, actor: i32) -> u32 {
        let name = self.players[&actor].name.clone();
        let roll = goods_mix(self.goods.serial + 1, self.tick ^ actor as u64);
        if !self.goods.fortunes.contains_key(&name) && self.goods.fortunes.len() >= GOODS_NAMES { return (roll % u64::from(FORTUNES)) as u32; }
        let had = self.goods.fortunes.entry(name).or_default();
        if had.len() >= usize::from(FORTUNES) {
            // The last one read is not the first of the next round.
            let last = had.last().copied();
            had.clear();
            had.extend(last);
        }
        let left: Vec<u8> = (0..FORTUNES).filter(|f| !had.contains(f)).collect();
        let pick = left[(roll % left.len() as u64) as usize];
        had.push(pick);
        pick.into()
    }

    fn lollipop_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let tick = self.tick;
        if let GoodsAct::Hold { on } = k {
            // Whistling on it. (Letting go is never refused.)
            let h = self.goods.hand_mut(actor).ok_or("no_item")?;
            if *on && tick < h.busy { return Err("goods_busy".into()); }
            h.hold = if *on { tick } else { 0 };
            return Ok(());
        }
        // One does not lick another's.
        if matches!(k, GoodsAct::Ask { .. }) { return Err("cannot_use".into()); }
        self.goods_idle(actor, LOLLIPOP)?;
        let h = self.goods.hand_mut(actor).ok_or("no_item")?;
        match k {
            GoodsAct::Use => { h.hold = 0; self.goods_bite(actor, actor, LOLLIPOP, LICK_SECONDS); }
            GoodsAct::Give { to } if h.ware.phase == 0 && h.ware.uses == 16 => self.goods_pass(actor, *to)?,
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }

    fn sushki_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let owner = if let GoodsAct::Ask { of, .. } = k { *of } else { actor };
        self.goods_idle(owner, SUSHKI)?;
        let whole = self.goods.thing(owner, SUSHKI).ok_or("no_item")?.ware.uses == 9;
        match k {
            GoodsAct::Use | GoodsAct::Ask { .. } => self.goods_bite(owner, actor, SUSHKI, SUSHKA_SECONDS),
            GoodsAct::Hold { on: true } => self.goods_wear(actor)?,
            GoodsAct::Give { to } if whole => self.goods_pass(actor, *to)?,
            GoodsAct::Give { to } => self.goods_bite(actor, *to, SUSHKI, SUSHKA_SECONDS),
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }

    fn chestnuts_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let owner = if let GoodsAct::Ask { of, .. } = k { *of } else { actor };
        self.goods_idle(owner, CHESTNUTS)?;
        match k {
            GoodsAct::Use | GoodsAct::Ask { .. } => self.goods_bite(owner, actor, CHESTNUTS, CHESTNUT_SECONDS),
            GoodsAct::Give { to } => self.goods_bite(actor, *to, CHESTNUTS, CHESTNUT_SECONDS),
            _ => return Err("cannot_use".into()),
        }
        Ok(())
    }
}
