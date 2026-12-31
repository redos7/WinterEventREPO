// The fireworks a guest lights (kinds 40 to 48): eight that are set into the snow, and the Roman candle that is aimed from the
// hand. The world says what stands where, which way it looks and since when it burns, and for the candle where each ball leaves
// and how long it flies; everything seen and heard follows from that and the room's clock (Mod/Salute*.cs). They ask for the open
// sky, push nobody, and a candle never shoots flat: a ball passes over the heads.

const CANDLE: u8 = 40;
const BLOOM: u8 = 41;
const WILLOW: u8 = 42;
const FLAKE: u8 = 43;
const BIRD: u8 = 44;
const VEIL: u8 = 45;
const GALAXY: u8 = 46;
const BATTERY: u8 = 47;
const VOLLEY: u8 = 48;

/// Seconds from the match until nothing is left of it, as SaluteLook.Seconds in the mod.
fn salute_burns(kind: u8) -> f64 {
    match kind { BLOOM => 17.4, WILLOW => 21.6, FLAKE => 24.4, BIRD => 28.7, VEIL => 65.4, GALAXY => 27.8, BATTERY => 48.4, VOLLEY => 13.8, _ => FOUNTAIN_BURNS }
}
/// Its fuse: until then it can still go back into the bag.
const SALUTE_FUSE: f64 = 2.4;
/// How long it matters to a neighbour's fuse that this one burns on the ground.
fn salute_ground_fire(kind: u8) -> f64 { match kind { GALAXY => 1.8, BATTERY => 40., FOUNTAIN => FOUNTAIN_FUSE + FOUNTAIN_JET - SALUTE_FUSE, _ => 1.2 } }
/// What stands about by itself and waits for a match.
fn stands(kind: u8) -> bool { kind == FOUNTAIN || (BLOOM..=VOLLEY).contains(&kind) }
/// What the host's switch means: everything of the guests' that burns with powder.
fn powder(kind: u8) -> bool { kind == CANDLE || stands(kind) }

const CANDLE_BALLS: u8 = 8;
const CANDLE_BURNING: u8 = 1;
/// From the match to the first ball, and from one to the next.
const CANDLE_FUSE: f64 = 1.5;
const CANDLE_PACE: f64 = 1.15;
/// As BallLook in the mod: speed, drag, fall, seconds it burns, and how long its small flower lasts after that.
const BALL_SPEED: f32 = 17.;
const BALL_DRAG: f32 = 0.32;
const BALL_PULL: f32 = 4.2;
const BALL_BURNS: f32 = 1.32;
/// (Not longer than five: it is told in the list of the short things, `goods_told`.)
const BALL_SEEN: f64 = 5.;
/// Never lower than this over the horizon, degrees.
const CANDLE_LOWEST: f32 = 20.;

impl Room {
    /// Any of the eight: tapped, set down and lit; held, set down and left for whoever comes with a match.
    fn salute_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        let kind = self.goods.hand(actor).ok_or("no_item")?.ware.kind;
        self.goods_idle(actor, kind)?;
        match k {
            GoodsAct::Use => self.salute_place(actor, kind, true),
            GoodsAct::Hold { on: true } => self.salute_place(actor, kind, false),
            GoodsAct::Give { to } => self.goods_pass(actor, *to),
            _ => Err("cannot_use".into()),
        }
    }
    /// The free sky over this guest.
    fn salute_sky(&self, actor: i32) -> Result<Vector> {
        if self.goods.salutes_off { return Err("salutes_off".into()); }
        let p = &self.players[&actor];
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        if p.wing.is_some() || p.in_doorway() || self.activities.riding(&actor) || self.bonfire_covered(feet + Vector::Y * 1.2, 0.3) { return Err("salute_needs_sky".into()); }
        Ok(feet)
    }
    fn salute_place(&mut self, actor: i32, kind: u8, lit: bool) -> Result<()> {
        let feet = self.salute_sky(actor)?;
        let p = &self.players[&actor];
        if !p.grounded { return Err("salute_no_room".into()); }
        let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
        // What stands on the ground and throws sparks wants a step more between it and its guest than a rocket on its stick.
        let steps = if matches!(kind, GALAXY | BATTERY | VOLLEY) { [1.7, 1.35, 2.1] } else { [1.35, 1.0, 1.7] };
        let (mut found, mut roof) = (None, false);
        'far: for far in steps {
            for turn in [0f32, 25., -25., 50., -50., 90., -90.] {
                let (s, c) = (p.camera_yaw + turn).to_radians().sin_cos();
                let dir = Vector::new(s, 0., c);
                let start = feet + dir * far + Vector::Y * 0.7;
                let Some((_, down)) = self.physics.cast_ray_and_get_normal(&Ray::new(start, Vector::NEG_Y), 1.3, true, fixed) else { continue };
                let at = start - Vector::Y * down.time_of_impact;
                if down.normal.y < 0.8 || (at.y - feet.y).abs() > 0.55 { continue; }
                if self.physics.cast_ray(&Ray::new(feet + Vector::Y * 0.6, dir), far + 0.1, true, fixed).is_some() { continue; }
                if self.bonfire_covered(at + Vector::Y * 1.2, 0.2) || self.physics.cast_ray(&Ray::new(at + Vector::Y * 0.1, Vector::Y), 30., true, fixed).is_some() { roof = true; continue; }
                if self.goods.events.iter().any(|e| e.what == DID_OUT && stands(e.kind) && self.stands_there(e) && e.at.distance(at) < 0.45) { continue; }
                found = Some(at);
                break 'far;
            }
        }
        let at = found.ok_or(if roof { "salute_needs_sky" } else { "salute_no_room" })?;
        let gift = self.goods.hand(actor).is_some_and(|h| h.ware.gift);
        self.goods.finish(actor, kind);
        // Its face to whoever set it down.
        let yaw = ((p_yaw(&self.players[&actor]) + 180.).rem_euclid(360.) / 360. * 256.) as u32 & 0xff;
        let v = u32::from(lit) | if gift { FOUNTAIN_GIFT } else { 0 } | yaw << 8;
        self.goods.tell(DID_OUT, kind, actor, 0, self.tick, if lit { salute_burns(kind) } else { FOUNTAIN_WAITS }, v, at, Vector::Y);
        Ok(())
    }
    /// Whether it still takes up its place: a rocket is gone once it has flown.
    fn stands_there(&self, e: &GoodsEvent) -> bool {
        if e.kind == FOUNTAIN { return self.fountain_stands(e); }
        e.v & FOUNTAIN_LIT == 0 || matches!(e.kind, GALAXY | BATTERY | VOLLEY) || self.tick < e.start + crate::ticks(SALUTE_FUSE)
    }

    fn candle_act(&mut self, actor: i32, k: &GoodsAct) -> Result<()> {
        self.goods_idle(actor, CANDLE)?;
        let tick = self.tick;
        let phase = self.goods.hand(actor).ok_or("no_item")?.ware.phase;
        match (k, phase) {
            (GoodsAct::Use, 0) => {
                self.salute_sky(actor)?;
                let h = self.goods.hand_mut(actor).ok_or("no_item")?;
                (h.ware.phase, h.since, h.busy) = (CANDLE_BURNING, tick, tick + crate::ticks(CANDLE_FUSE));
                Ok(())
            }
            (GoodsAct::Give { to }, 0) => self.goods_pass(actor, *to),
            _ => Err("cannot_use".into()),
        }
    }
    /// It burns by itself: a ball every so often, where its guest is looking. Carried under a roof it goes out and keeps the rest.
    fn candle_step(&mut self, actor: i32) {
        let tick = self.tick;
        let Some(h) = self.goods.hand(actor).filter(|h| h.ware.kind == CANDLE && h.ware.phase == CANDLE_BURNING) else { return };
        if tick < h.busy { return; }
        if self.salute_sky(actor).is_err() {
            if let Some(h) = self.goods.hand_mut(actor) { (h.ware.phase, h.since, h.busy) = (0, tick, tick + crate::ticks(0.4)); }
            self.revision += 1;
            return;
        }
        let which = u32::from(CANDLE_BALLS.saturating_sub(h.ware.uses));
        let (from, way) = self.candle_aim(actor);
        let ends = self.ball_ends(from, way);
        self.goods.tell(DID_OUT, CANDLE, actor, 0, tick, BALL_SEEN, which | ((ends * 1000.) as u32) << 8, from, way);
        if let Some(h) = self.goods.hand_mut(actor) { h.busy = tick + crate::ticks(CANDLE_PACE); }
        self.goods.spend(actor, CANDLE);
        self.revision += 1;
    }
    /// Where its mouth is and which way it points: as its guest looks, but over the horizon and over whoever stands there.
    fn candle_aim(&self, actor: i32) -> (Vector, Vector) {
        let p = &self.players[&actor];
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        let eye = self.eye(p);
        let mut up = (-pitch).clamp(CANDLE_LOWEST, 85.);
        loop {
            let way = aim(yaw, -up);
            let (s, c) = yaw.to_radians().sin_cos();
            let from = eye + Vector::new(c, 0., -s) * 0.17 - Vector::Y * 0.12 + way * 0.62;
            let near = self.players.iter().any(|(a, q)| {
                if *a == actor || q.removed || q.role.hidden { return false; }
                let to = self.eye(q) - from;
                let along = to.dot(way).clamp(0., 9.);
                (to - way * along).length() < 0.75
            });
            if !near || up >= 80. { return (from, way); }
            up += 10.;
        }
    }
    /// Seconds until a ball meets a wall, a roof, a tree or the ground; at most until it burns out.
    fn ball_ends(&self, from: Vector, way: Vector) -> f32 {
        let fixed = QueryFilter::only_fixed().exclude_sensors().groups(door_groups(false));
        let (v, w) = (way * BALL_SPEED, BALL_PULL / BALL_DRAG);
        let at = |t: f32| { let e = (1. - (-BALL_DRAG * t).exp()) / BALL_DRAG; from + Vector::new(v.x * e, (v.y + w) * e - w * t, v.z * e) };
        let (mut last, mut t) = (from, 0f32);
        while t < BALL_BURNS {
            let next = (t + 0.06).min(BALL_BURNS);
            let to = at(next);
            let far = last.distance(to);
            if far > 1e-4 && let Some((_, d)) = self.physics.cast_ray(&Ray::new(last, (to - last) / far), far, true, fixed) { return (t + (next - t) * d / far - 0.01).max(0.05); }
            (last, t) = (to, next);
        }
        BALL_BURNS
    }
    /// Put away while it burns: it is snuffed, and the balls that are left stay in it.
    fn candle_snuff(ware: &mut Ware) { if ware.kind == CANDLE { ware.phase = 0; } }

    /// The host's one switch for everything of the guests' that burns with powder. What stands or hisses goes back into the bag of
    /// whoever set it down; what is in the air has two seconds to fade (the mod dims it).
    fn salutes_allow(&mut self, actor: i32, allow: bool) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host { return Err("host_required".into()); }
        if self.goods.salutes_off == !allow { return Ok(()); }
        self.goods.salutes_off = !allow;
        if !allow {
            let tick = self.tick;
            let home: Vec<(i32, u8, bool)> = self.goods.events.iter().filter(|e| self.salute_unspent(e)).map(|e| (e.actor, e.kind, e.v & FOUNTAIN_GIFT != 0)).collect();
            let gone: Vec<u64> = self.goods.events.iter().filter(|e| self.salute_unspent(e)).map(|e| e.id).collect();
            self.goods.events.retain(|e| !gone.contains(&e.id));
            for (owner, kind, gift) in home { if self.players.contains_key(&owner) { self.fountain_home(owner, kind, gift); } }
            for e in self.goods.events.iter_mut().filter(|e| e.what == DID_OUT && powder(e.kind)) { e.until = e.until.min(tick + crate::ticks(2.)); }
            let holders: Vec<i32> = self.goods.bags.iter().filter(|(_, b)| b.hand.as_ref().is_some_and(|h| powder(h.ware.kind))).map(|(a, _)| *a).collect();
            for a in holders { self.goods_stow(a); }
        }
        self.revision += 1;
        Ok(())
    }
    /// Stands unlit, or its fuse has not reached the powder.
    fn salute_unspent(&self, e: &GoodsEvent) -> bool { e.what == DID_OUT && stands(e.kind) && (e.v & FOUNTAIN_LIT == 0 || self.tick < e.start + crate::ticks(SALUTE_FUSE)) }
}
fn p_yaw(p: &Player) -> f32 { p.camera_yaw }
