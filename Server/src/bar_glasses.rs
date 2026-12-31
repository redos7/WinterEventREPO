// The bar's cocktails as things of the world (2.38; RED: «так же все коктейли надо чтобы можно было хватать просто рукой с физикой»): a glass is taken with the game's
// grabber like a cup of the hall (drinks.rs), carried, tilted till it pours (pour.rs, glass_vessels.rs), set down, thrown, drunk from.
//
// The world has a number of blank ones, props of one kind, fixed under the stall: any of them becomes any cocktail as it comes out, with that glass's own cylinder (as a
// lump of snow has its size). What it is, is the ware it was in the bag or the hand (goods.rs), and it goes back as that. A blank is only borrowed: with all of them out the oldest
// empty one is taken back, then the one that has lain about the longest (what is in it goes home to whoever had it last), and if there is none of those either, a
// cocktail is held as it was until 2.37. Nobody is refused a drink.
//
// What stands on the counter is the bar's (bar.rs, `top`): for whom, how long kept, how long there. Its glass is a body here as well, so that a hand can take it.

/// How many glasses may be things of the world at once.
pub(crate) const GLASS_BLANKS: usize = 48;
pub(crate) const GLASS_KIND: &str = "cocktail";
const GLASS_MASS: f32 = 0.3;
/// A gulp, as a part of a full glass.
const GLASS_GULP: f32 = 1. / COCKTAIL_GULPS as f32;
/// What stands no farther than this from a place of the counter stands on it (half the way to the next).
const GLASS_ON_PLACE: f32 = 0.13;
/// Pushed so far from where it was set it has been knocked off its place.
const GLASS_KNOCKED: f32 = 0.085;
/// So long after a hand let go of it a jolt still slops it over, as in the hand (the mod's Steady).
const GLASS_STEADY: u64 = crate::ticks(1.5);
/// One that was let alone for less than this is not taken back for somebody else.
const GLASS_LEFT: u32 = 5 * TICK_HZ;

/// What a drink is made up of: kinds 0 to 5 the six cups' (CUP_KINDS), 60 to 71 the bar's; the shares are one together.
type Blend = Vec<(u8, f32)>;
/// `part` of `of` comes to `have` of `own`.
fn blend_into(own: &mut Blend, have: f32, of: &[(u8, f32)], part: f32) {
    let whole = have + part;
    if whole <= 0. || own.is_empty() && of.is_empty() { return; }
    for o in own.iter_mut() { o.1 *= have / whole; }
    for &(kind, share) in of {
        match own.iter_mut().find(|o| o.0 == kind) {
            Some(o) => o.1 += share * part / whole,
            None => own.push((kind, share * part / whole)),
        }
    }
    own.retain(|o| o.1 > 1e-4);
}
/// What a mixture does: what the cocktail does that there is most of. `v`: the look and nature of the glass's own kind (a surprise's; elsewhere it does the first one's).
fn blend_does(blend: &[(u8, f32)], own: u8, v: u32) -> Option<u8> {
    let (kind, _) = blend.iter().filter(|b| cocktail(b.0)).max_by(|a, b| a.1.total_cmp(&b.1))?;
    Some(cocktail_does(*kind, if *kind == own { v } else { 0 }))
}
fn blend_told(blend: &[(u8, f32)]) -> Value { blend.iter().map(|(k, p)| json!([k, (p * 100.).round() as u32])).collect() }
fn blend_sane(blend: &[(u8, f32)]) -> Blend {
    let right = blend.len() <= 18 && blend.iter().all(|b| (usize::from(b.0) < CUP_KINDS.len() || cocktail(b.0)) && b.1.is_finite() && b.1 >= 0.) && (blend.iter().map(|b| b.1).sum::<f32>() - 1.).abs() < 0.05;
    if right { blend.to_vec() } else { vec![] }
}

/// What is in a glass that is not as so many gulps would leave it (goods.rs, Ware): how much, and of what (nothing said: its own cocktail).
#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
pub(crate) struct GlassKept {
    amount: f32,
    #[serde(default, skip_serializing_if = "Vec::is_empty")]
    mix: Blend,
}
/// Begun gulps.
fn gulps_of(amount: f32) -> u8 { if amount < DREGS { 0 } else { ((amount * COCKTAIL_GULPS as f32 - 0.02).ceil() as u8).clamp(1, COCKTAIL_GULPS) } }
impl Ware {
    /// How full its glass is. (In the hand as a good it is drunk by whole gulps: so many fewer than when it was put there.)
    fn glass_amount(&self) -> f32 {
        let by_gulps = f32::from(self.uses) * GLASS_GULP;
        match &self.glass {
            Some(k) if k.amount.is_finite() => (k.amount.clamp(0., 1.2) - f32::from(gulps_of(k.amount.clamp(0., 1.2)).saturating_sub(self.uses)) * GLASS_GULP).max(DREGS),
            _ => by_gulps,
        }
    }
    fn glass_mix(&self) -> Blend { self.glass.as_ref().map_or(vec![], |k| blend_sane(&k.mix)) }
    /// Whose effect a gulp of it has; none, if it is only what came out of the hall's cups.
    fn glass_does(&self) -> Option<u8> { let mix = self.glass_mix(); if mix.is_empty() { Some(cocktail_does(self.kind, self.v)) } else { blend_does(&mix, self.kind, self.v) } }
}

struct BarGlass {
    prop: usize,
    /// Which cocktail's cylinder its body has.
    shaped: usize,
    out: Option<GlassOut>,
}
struct GlassOut {
    /// What it is: its kind and look. (How much is in it, and of what, stands below.)
    ware: Ware,
    /// When it was made; its number; since when it is out (its pose is this glass's from then on).
    born: u64,
    id: u64,
    since: u64,
    amount: f32,
    mix: Blend,
    /// Whose it is when it goes home, and who had it last; for whom it was made, until that guest or somebody else has it.
    who: String,
    last: i32,
    whom: i32,
    served: u64,
    /// Which place of the counter it stands on, and where exactly.
    place: Option<usize>,
    stood: Vector,
    /// On its way along the counter: since when, to which place.
    slide: Option<u64>,
    slid: bool,
    /// Set down, and looked at whether that was on the counter.
    looked: bool,
    holder: i32,
    let_go: u64,
    sip: u64,
    idle: u32,
    /// So near its holder that the two would touch (drinks.rs).
    close: bool,
    /// How its drink goes, through two filters of 30 ms.
    rough: Vector,
    smooth: Vector,
    begun: bool,
    /// What runs into a mouth: whose, how much since the last whole gulp, when last.
    drunk: Option<(i32, f32, u64)>,
}
impl GlassOut {
    fn cocktail(&self) -> usize { usize::from(self.ware.kind - COCKTAIL) }
    fn blend(&self) -> Blend { if self.mix.is_empty() { vec![(self.ware.kind, 1.)] } else { self.mix.clone() } }
    fn does(&self) -> Option<u8> { if self.mix.is_empty() { Some(cocktail_does(self.ware.kind, self.ware.v)) } else { blend_does(&self.mix, self.ware.kind, self.ware.v) } }
    /// As a ware again; an empty one leaves nothing.
    fn pack(&self) -> Option<Ware> {
        let uses = gulps_of(self.amount);
        if uses == 0 { return None; }
        let plain = self.mix.is_empty() && (self.amount - f32::from(uses) * GLASS_GULP).abs() < 0.004;
        Some(Ware { uses, glass: (!plain).then(|| GlassKept { amount: self.amount.min(1.2), mix: self.mix.clone() }), ..self.ware.clone() })
    }
    fn lose(&mut self, part: f32) { self.amount -= part; if self.amount < DREGS { self.amount = 0.; } }
    /// How hard its drink is pushed (m/s²).
    fn pushed(&mut self, pace: Vector, dt: f32) -> Vector {
        if !std::mem::replace(&mut self.begun, true) || !self.smooth.is_finite() || !self.rough.is_finite() { (self.rough, self.smooth) = (pace, pace); return Vector::ZERO; }
        let span = dt / 0.03;
        let keep = (-span).exp();
        let before = self.smooth;
        self.smooth = pace + (self.smooth - pace + (self.rough - pace) * span) * keep;
        self.rough = pace + (self.rough - pace) * keep;
        (self.smooth - before) / dt
    }
}
struct GlassStream { glass: usize, holder: i32, from: Vector, way: Vector, out: f32 }

/// The way back of an evening: with RED_GLASSES=off in its environment the world lays no blank ones and has no word for them among what it can do. Cocktails are then what they
/// were until 2.37, here and in the mod, which goes by that word, and the prop stream is that of 255 props.
fn glasses_on() -> bool {
    #[cfg(test)]
    if let Some(on) = GLASSES_IN_TESTS.with(|b| b.get()) { return on; }
    static ON: std::sync::OnceLock<bool> = std::sync::OnceLock::new();
    *ON.get_or_init(|| !std::env::var("RED_GLASSES").is_ok_and(|v| v == "off"))
}
#[cfg(test)]
thread_local! { static GLASSES_IN_TESTS: std::cell::Cell<Option<bool>> = const { std::cell::Cell::new(None) }; }

impl Map {
    /// After everything else, so that nothing changes its number.
    fn lay_glasses(&mut self) {
        self.first_glass = self.props.len();
        let Some(stall) = self.stall.as_ref().filter(|_| bar_on() && glasses_on()) else { return };
        for n in 0..GLASS_BLANKS {
            self.props.push(PropDef {
                kind: GLASS_KIND.into(),
                shape: PropShape::Cylinder { half_height: 0.1, radius: 0.05 },
                mass: GLASS_MASS,
                position: [stall.stock[0] + ((n % 8) as f32 - 3.5) * 0.3, stall.stock[1] - 3.2 - (n / 24) as f32 * 0.4, stall.stock[2] + (n / 8 % 3) as f32 * 0.3],
                rotation: prop_identity(),
                pushable: true,
                friction: 0.8,
                restitution: 0.05,
            });
        }
    }
}

impl Room {
    fn bar_glasses_new(map: &Map) -> Vec<BarGlass> {
        map.props.iter().enumerate().skip(map.first_glass).filter(|(_, p)| p.kind == GLASS_KIND).map(|(prop, _)| BarGlass { prop, shaped: usize::MAX, out: None }).collect()
    }
    fn bar_glass_at(&self, prop: usize) -> Option<usize> { prop.checked_sub(self.map.first_glass).filter(|i| self.glasses.get(*i).is_some_and(|g| g.prop == prop)) }
    fn bar_glass_extent(&self, prop: usize) -> Option<Vector> {
        let (half, radius) = glass_shape(self.glasses[self.bar_glass_at(prop)?].out.as_ref()?.cocktail());
        Some(Vector::new(radius, half, radius))
    }
    /// The glass this guest holds with the grabber.
    fn bar_glass_held(&self, actor: i32) -> Option<usize> { self.bar_glass_at(self.players.get(&actor)?.grab.as_ref()?.prop).filter(|i| self.glasses[*i].out.is_some()) }

    // ---- out of the bag, the hand or the bartender's fingers into the world, and home again
    /// A blank one for somebody. None: all of them are in use.
    fn bar_glass_free(&mut self) -> Option<usize> {
        if let Some(i) = self.glasses.iter().position(|g| g.out.is_none()) { return Some(i); }
        let left = |g: &BarGlass, empty: bool| {
            let o = g.out.as_ref()?;
            (self.prop_holders(g.prop).next().is_none() && o.place.is_none() && o.slide.is_none() && (o.amount <= 0.) == empty && (empty || o.idle > GLASS_LEFT)).then_some(o.idle)
        };
        let oldest = |empty: bool| self.glasses.iter().enumerate().filter_map(|(i, g)| Some((i, left(g, empty)?))).max_by_key(|(_, idle)| *idle).map(|(i, _)| i);
        let i = oldest(true).or_else(|| oldest(false))?;
        self.bar_glass_home(i);
        Some(i)
    }
    /// This ware becomes a glass of the world, there. None: there is no blank one, and nothing has happened.
    fn bar_glass_out(&mut self, ware: &Ware, born: u64, pose: Pose, last: i32) -> Option<usize> {
        if !cocktail(ware.kind) { return None; }
        let i = self.bar_glass_free()?;
        let (prop, n) = (self.glasses[i].prop, usize::from(ware.kind - COCKTAIL));
        if self.glasses[i].shaped != n {
            let body = self.props[prop].body;
            if let Some(mut collider) = self.physics.remove_collider(self.props[prop].collider) {
                let (half, radius) = glass_shape(n);
                collider.set_shape(SharedShape::cylinder(half, radius));
                collider.set_mass(GLASS_MASS);
                self.props[prop].collider = self.physics.insert_collider(collider, Some(body));
            }
            self.glasses[i].shaped = n;
        }
        self.physics.colliders[self.props[prop].collider].set_collision_groups(door_groups(false));
        self.props[prop].still = 0;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_position(pose, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let (id, tick) = (self.goods.next(), self.tick);
        self.glasses[i].out = Some(GlassOut {
            amount: ware.glass_amount(), mix: ware.glass_mix(), ware: Ware { glass: None, ..ware.clone() }, born, id, since: tick,
            who: self.players.get(&last).map_or(String::new(), |p| p.name.clone()), last, whom: 0, served: 0, place: None, stood: pose.translation, slide: None, slid: false, looked: false,
            holder: 0, let_go: tick, sip: 0, idle: 0, close: false, rough: Vector::ZERO, smooth: Vector::ZERO, begun: false, drunk: None,
        });
        self.revision += 1;
        Some(i)
    }
    /// Blank again and under the stall; what it was is whoever's asked for it.
    fn bar_glass_stock(&mut self, i: usize) -> Option<GlassOut> {
        let prop = self.glasses[i].prop;
        self.cup_let_go(prop);
        self.physics.colliders[self.props[prop].collider].set_collision_groups(door_groups(false));
        self.props[prop].still = 0;
        let home = self.props[prop].home;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(RigidBodyType::Fixed, true);
        body.set_position(home, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        let out = self.glasses[i].out.take();
        self.revision += u64::from(out.is_some());
        // (The place it stood on is free.)
        if let Some(place) = out.as_ref().and_then(|o| o.place) { self.bar.top[place] = None; }
        out
    }
    /// It goes back into the bag of whose it is, here or not, with what is left in it.
    fn bar_glass_home(&mut self, i: usize) {
        let Some(o) = self.bar_glass_stock(i) else { return };
        if let Some(ware) = o.pack() { self.goods_to_name(&o.who, ware, o.born); }
    }
    /// All of them blank and fixed under the stall, at the start and when the host puts everything back: what is out goes home.
    fn bar_glasses_home(&mut self) { for i in 0..self.glasses.len() { if self.glasses[i].out.is_some() { self.bar_glass_home(i); } else { self.bar_glass_stock(i); } } }
    /// Into the bag of whoever goes by this name.
    fn goods_to_name(&mut self, who: &str, ware: Ware, born: u64) {
        if let Some(a) = self.players.iter().find(|(_, p)| p.name == who).map(|(a, _)| *a) { self.goods.bags.entry(a).or_default().put(ware, born); return; }
        if who.is_empty() || !self.goods.kept.contains_key(who) && self.goods.kept.len() >= GOODS_NAMES { return; }
        let age = if ware.fresh() { 0 } else { self.tick.saturating_sub(born).min(u32::MAX.into()) as u32 };
        self.goods.kept.entry(who.to_owned()).or_default().put(Ware { age, ..ware });
    }

    // ---- in a hand
    /// Straight into the grabber, as a cup out of the bag (goods_classics.rs, cup_take). An error: it has not moved.
    fn bar_glass_to_hand(&mut self, actor: i32, ware: &Ware, born: u64) -> Result<()> {
        if self.players[&actor].grab.is_some() { return Err("already_holding".into()); }
        if self.activities.riding(&actor) { return Err("cannot_use".into()); }
        let (half, radius) = glass_shape(usize::from(ware.kind - COCKTAIL));
        let pose = self.take_pose_of(actor, Vector::new(radius, half, radius))?;
        let i = self.bar_glass_out(ware, born, pose, actor).ok_or("glasses_out")?;
        let (prop, tick) = (self.glasses[i].prop, self.tick);
        self.glasses[i].out.as_mut().unwrap().holder = actor;
        let far = pose.translation.distance(self.eye(&self.players[&actor])).clamp(HOLD_MIN, HOLD_MAX);
        let p = self.players.get_mut(&actor).unwrap();
        let yaw = p.input.as_ref().map_or(p.camera_yaw, |i| i.yaw);
        p.grab = Some(Grab { prop, local_point: Vector::ZERO, surface: Vector::ZERO, distance: far, yaw, rotation: pose.rotation, force: Vector::ZERO, torque: Vector::ZERO, pulled: None });
        p.hand_prop = Some((prop, tick));
        let handed = &mut self.festive.gift.handed;
        handed.push_back((actor, prop, tick));
        if handed.len() > 64 { handed.pop_front(); }
        Ok(())
    }
    /// Out of the bag: a glass of the world if there is one to be had and room for it, else in the hand as it was until 2.37.
    fn cocktail_take(&mut self, actor: i32, kind: u8) -> Result<()> {
        let tick = self.tick;
        let (ware, born) = self.goods.bags.get_mut(&actor).ok_or("no_item")?.draw(kind, tick, true, false)?;
        self.goods_stow(actor);
        if self.bar_glass_to_hand(actor, &ware, born).is_err() { self.goods_to_hand(actor, ware, born, 0); }
        Ok(())
    }
    /// The key of its cell: the cocktail in the hand becomes a glass of the world (`real`), or the other way. Told twice it changes nothing.
    fn bar_glass_switch(&mut self, actor: i32, real: bool) -> Result<()> {
        let held = self.bar_glass_held(actor);
        let good = self.goods.hand(actor).filter(|h| cocktail(h.ware.kind)).map(|h| h.ware.kind);
        if real {
            if held.is_some() { return Ok(()); }
            self.goods_idle(actor, good.ok_or("not_holding_item")?)?;
            let h = self.goods.bags.get_mut(&actor).and_then(|b| b.hand.take()).ok_or("not_holding_item")?;
            let done = self.bar_glass_to_hand(actor, &h.ware, h.born);
            if done.is_err() { self.goods.bags.entry(actor).or_default().hand = Some(h); }
            return done;
        }
        let Some(i) = held else { return if good.is_some() { Ok(()) } else { Err("not_holding_item".into()) } };
        if self.prop_holders(self.glasses[i].prop).any(|other| other != actor) { return Err("shared_item".into()); }
        let Some(o) = self.bar_glass_stock(i) else { return Ok(()) };
        // (An empty one is put away and gone.)
        if let Some(ware) = o.pack() { self.goods_stow(actor); self.goods_to_hand(actor, ware, o.born, 0); }
        Ok(())
    }
    /// What one holds goes into the bag and stays there. False: it is no glass of the bar's.
    fn bar_glass_keep(&mut self, actor: i32) -> Result<bool> {
        let Some(i) = self.bar_glass_held(actor) else { return Ok(false) };
        if self.prop_holders(self.glasses[i].prop).any(|other| other != actor) { return Err("shared_item".into()); }
        if let Some(o) = self.bar_glass_stock(i) { if let Some(ware) = o.pack() { self.goods.bags.entry(actor).or_default().put(ware, o.born); } }
        Ok(true)
    }
    /// Whether this guest may take hold of it: a blank one is nobody's to take, and one that was made for somebody waits for him a while.
    fn bar_glass_may(&self, actor: i32, prop: usize) -> Result<()> {
        let o = self.bar_glass_at(prop).and_then(|i| self.glasses[i].out.as_ref()).ok_or("no_item")?;
        if self.bar_kept(actor, o.whom, o.served) { return Err("kept_for_guest".into()); }
        Ok(())
    }
    /// Somebody has it in the hand: it is his, and no longer the counter's.
    fn bar_glass_grabbed(&mut self, prop: usize, actor: i32) {
        let Some(i) = self.bar_glass_at(prop) else { return };
        let Some(name) = self.players.get(&actor).map(|p| p.name.clone()) else { return };
        let Some(o) = self.glasses[i].out.as_ref() else { return };
        // (Out of the hand of whoever mixed it into the hand of whoever asked for it: his slip comes off the rail, as when it is given.)
        let (by, ware) = (o.last, o.pack());
        if by != actor && self.may_mix(by) { if let Some(ware) = ware.filter(bar_whole) { self.order_done(ware.kind, Some(actor), by); } }
        let Some(o) = self.glasses[i].out.as_mut() else { return };
        (o.who, o.last, o.whom, o.looked, o.idle) = (name, actor, 0, false, 0);
        if o.slide.take().is_some() {
            let body = &mut self.physics.bodies[self.props[prop].body];
            body.set_body_type(RigidBodyType::Dynamic, true);
            self.physics.colliders[self.props[prop].collider].set_collision_groups(door_groups(false));
        }
        if let Some(place) = o.place.take() { self.bar.top[place] = None; }
        self.revision += 1;
    }
    /// A gulp of the glass in the hand.
    fn bar_glass_sip(&mut self, actor: i32) -> Result<()> {
        let i = self.bar_glass_held(actor).ok_or("not_holding_drink")?;
        let tick = self.tick;
        let o = self.glasses[i].out.as_mut().unwrap();
        if o.amount <= 0. { return Err("drink_empty".into()); }
        // (The wire is not even: a gulp that comes a little early still counts.)
        if o.sip > 0 && tick < o.sip + crate::ticks(GULP_SECONDS * 0.85) { return Err("drink_cooldown".into()); }
        o.sip = tick.max(1);
        o.lose(GLASS_GULP);
        if let Some(does) = o.does() { self.cocktail_glow(actor, does); }
        Ok(())
    }

    // ---- on the counter
    /// How a glass of this kind stands on a place; on its way there along the counter at `t` (0 to 1), quick, then slowing on the wood (Mod/BarWorld.cs had it so).
    fn bar_glass_stands(&self, cocktail: usize, place: usize, t: f32) -> Pose {
        let run = (1. - (1. - t) * (1. - t)) * place as f32;
        let k = (run as usize).min(COUNTER - 2);
        let at = if t >= 1. { self.counter_place(place) } else { self.counter_place(k).lerp(self.counter_place(k + 1), run - k as f32) };
        Pose::from_parts(at + Vector::Y * (glass_shape(cocktail).0 + 0.003), Rotation::from_rotation_y(BAR_SPOTS.counter.places[place][3].to_radians()))
    }
    fn bar_slide_ticks(place: usize) -> u64 { crate::ticks(0.5 + place as f64 / 23.) }
    /// The free place of the counter on which something with its foot here stands.
    fn bar_place_under(&self, foot: Vector) -> Option<usize> {
        (0..COUNTER).filter_map(|k| { let d = foot - self.counter_place(k); (d.y.abs() < 0.05).then_some((k, d.x.hypot(d.z))) }).filter(|(_, far)| *far <= GLASS_ON_PLACE)
            .min_by(|a, b| a.1.total_cmp(&b.1)).map(|(k, _)| k).filter(|k| self.bar.top[*k].is_none())
    }
    /// Whether a glass stands about there that the bar does not count (one drunk up, one just let go). Not one in a hand: whoever sets his down holds it over that very place.
    fn bar_place_blocked(&self, place: usize) -> bool {
        let at = self.counter_place(place);
        self.glasses.iter().filter(|g| g.out.as_ref().is_some_and(|o| o.place.is_none()) && self.prop_holders(g.prop).next().is_none()).any(|g| { let d = self.physics.bodies[self.props[g.prop].body].translation() - at; d.x.hypot(d.z) < GLASS_ON_PLACE && (-0.05..0.4).contains(&d.y) })
    }
    /// It stands on this place now, for `whom` (0: for anybody).
    fn bar_glass_placed(&mut self, i: usize, place: usize, whom: i32, slid: bool) {
        let tick = self.tick;
        let name = self.players.get(&whom).map(|p| p.name.clone());
        let prop = self.glasses[i].prop;
        let stood = self.physics.bodies[self.props[prop].body].translation();
        let Some(o) = self.glasses[i].out.as_mut() else { return };
        if let Some(name) = name { o.who = name; }
        (o.whom, o.served, o.place, o.stood, o.looked, o.idle, o.holder) = (whom, tick, Some(place), stood, true, 0, 0);
        (o.slide, o.slid) = (slid.then_some(tick), slid);
        self.revision += 1;
    }
    /// A glass goes onto a place by the bar's own word (bar.rs, bar_serve): it is put there, or sent along the counter.
    fn bar_glass_set(&mut self, i: usize, place: usize, slid: bool) {
        let (prop, n) = (self.glasses[i].prop, self.glasses[i].out.as_ref().map_or(0, GlassOut::cocktail));
        self.cup_let_go(prop);
        let pose = self.bar_glass_stands(n, place, if slid { 0. } else { 1. });
        // (On its way it goes past what stands there, as it always was drawn.)
        self.physics.colliders[self.props[prop].collider].set_collision_groups(if slid { cup_close_groups() } else { door_groups(false) });
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(if slid { RigidBodyType::KinematicPositionBased } else { RigidBodyType::Dynamic }, true);
        body.set_position(pose, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        self.props[prop].still = 0;
    }

    // ---- after the physics step
    fn bar_glasses_step(&mut self) {
        if self.glasses.iter().all(|g| g.out.is_none()) { return; }
        let (tick, dt, first) = (self.tick, 1. / TICK_HZ as f32, self.map.first_glass);
        let mut holders = vec![0i32; self.glasses.len()];
        for (&a, p) in &self.players {
            if let Some(h) = p.grab.as_ref().and_then(|g| g.prop.checked_sub(first)).and_then(|i| holders.get_mut(i)) { if *h == 0 { *h = a; } }
        }
        let mut changed = false;
        let mut streams = vec![];
        for (i, &holder) in holders.iter().enumerate() {
            let prop = self.glasses[i].prop;
            if self.glasses[i].out.is_none() { continue; }
            let body = &self.physics.bodies[self.props[prop].body];
            let (at, rotation, pace, turning, still) = (body.translation(), *body.rotation(), body.linvel(), body.angvel(), body.is_sleeping() || body.is_fixed());
            // (Out of the world, and put back under the stall: props_settle.)
            if at.distance(self.props[prop].home.translation) < 0.05 { self.bar_glass_home(i); continue; }
            let mut o = self.glasses[i].out.take().unwrap();
            let (n, up) = (o.cocktail(), rotation * Vector::Y);
            let half = glass_shape(n).0;
            if o.holder != holder { o.holder = holder; changed = true; }
            if holder != 0 { (o.let_go, o.idle) = (tick, 0); } else { o.idle += 1; }
            if let (Some(begun), Some(place)) = (o.slide, o.place) {
                let t = (tick.saturating_sub(begun) as f32 / Self::bar_slide_ticks(place) as f32).min(1.);
                let to = self.bar_glass_stands(n, place, t);
                let body = &mut self.physics.bodies[self.props[prop].body];
                if t < 1. { body.set_next_kinematic_position(to); } else {
                    body.set_body_type(RigidBodyType::Dynamic, true);
                    body.set_position(to, true);
                    body.set_linvel(Vector::ZERO, true);
                    body.set_angvel(Vector::ZERO, true);
                    self.physics.colliders[self.props[prop].collider].set_collision_groups(door_groups(false));
                    (o.slide, o.stood, o.begun) = (None, to.translation, false);
                    changed = true;
                }
                self.glasses[i].out = Some(o);
                continue;
            }
            // Against its holder's own body it does not press (drinks.rs).
            let near = self.players.get(&if holder != 0 { holder } else { o.last }).map_or(f32::MAX, |p| { let b = self.physics.bodies[p.body].translation(); (at.x - b.x).hypot(at.z - b.z) });
            let close = holder != 0 && near < CUP_CLOSE || o.close && near < CUP_CLEAR;
            if o.close != close {
                o.close = close;
                self.physics.colliders[self.props[prop].collider].set_collision_groups(if close { cup_close_groups() } else { door_groups(false) });
            }
            // Knocked off its place it is no longer the counter's; it still waits for whom it was made for.
            if let Some(place) = o.place { if up.y < 0.9 || (at.x - o.stood.x).hypot(at.z - o.stood.z) > GLASS_KNOCKED {
                o.place = None;
                self.bar.top[place] = None;
                changed = true;
            } }
            // What stands over the lowest point of its lip runs off; and in a hand, or just out of it, a jolt slops it over.
            let middle = up * (GLASS_VESSELS[n].level - half);
            let push = o.pushed(pace + turning.cross(middle), dt);
            if o.amount > 0. && !(still && up.y > 0.9999) {
                let lean = up.y.clamp(-1., 1.).acos();
                let mut out = GLASS_POURS[n].runs(o.amount, lean, dt);
                let slops = out <= 0. && tick < o.let_go + GLASS_STEADY;
                if slops { out = (GLASS_POURS[n].slops(o.amount, push.length()) * dt).min(o.amount); }
                if out > 0. {
                    let side = (up * up.y - Vector::Y).try_normalize().unwrap_or_else(|| rotation * Vector::X);
                    let from = at + up * (GLASS_VESSELS[n].lip - half) + side * GLASS_POURS[n].lip;
                    let over = (GLASS_POURS[n].flow(o.amount, lean) * POUR_QUICKEST).sqrt();
                    let way = pace + if slops { up * 0.9 + side * 0.7 } else { (Vector::NEG_Y + side * 0.9).normalize() * SPILL_POUR_SPEED * (0.25 + 0.75 * over) };
                    streams.push(GlassStream { glass: i, holder, from, way, out });
                    let had = gulps_of(o.amount);
                    o.lose(out);
                    changed |= had != gulps_of(o.amount);
                }
            }
            // Set down on the counter by hand it is served, like one that was set there by the key.
            if holder == 0 && !o.looked && self.props[prop].still > crate::ticks(0.3) as u32 {
                o.looked = true;
                if let Some(place) = self.bar_place_under(at - up * half).filter(|_| up.y > 0.98) { if let Some(ware) = o.pack() {
                    let whom = self.bar_made_for(&ware, o.last);
                    let name = self.players.get(&whom).or(self.players.get(&o.last)).map_or(o.who.clone(), |p| p.name.clone());
                    self.bar.top[place] = Some(Served { ware, born: o.born, id: o.id, since: tick, whom, name, slid: false, glass: Some(i) });
                    self.glasses[i].out = Some(o);
                    self.bar_glass_placed(i, place, whom, false);
                    continue;
                } }
            }
            self.glasses[i].out = Some(o);
        }
        for s in &streams { changed |= self.bar_stream_lands(s); }
        if changed { self.revision += 1; }
    }
    /// Into a mouth, a cup or another glass, or onto whatever is there. Says whether a measure changed.
    fn bar_stream_lands(&mut self, s: &GlassStream) -> bool {
        self.fires.poured.push((s.from, s.way, s.out));
        let prop = self.glasses[s.glass].prop;
        let Some(o) = self.glasses[s.glass].out.as_ref() else { return false };
        let (volume, of) = (s.out * GLASS_POURS[o.cocktail()].full, o.blend());
        if let Some(mouth) = self.drink_mouthful(Some(prop), s.holder, s.from, s.way, 1, 0.04) {
            let tick = self.tick;
            let o = self.glasses[s.glass].out.as_mut().unwrap();
            let so_far = o.drunk.filter(|d| d.0 == mouth.actor && tick.saturating_sub(d.2) < crate::ticks(3.)).map_or(0., |d| d.1) + s.out;
            // What it does begins with a whole gulp of it, however that came down.
            let whole = so_far >= GLASS_GULP;
            o.drunk = Some((mouth.actor, if whole { so_far - GLASS_GULP } else { so_far }, tick));
            if let Some(does) = o.does().filter(|_| whole) { self.cocktail_glow(mouth.actor, does); }
            return whole;
        }
        match self.stream_finds(prop, s.from, s.way) {
            None => false,
            Some(Below::Glass(j)) => self.bar_glass_fills(j, volume, &of),
            Some(Below::Cup(j)) => {
                let kind = j % CUP_KINDS.len();
                let six = std::array::from_fn(|k| of.iter().find(|b| usize::from(b.0) == k).map_or(0., |b| b.1));
                let bar: Blend = of.iter().copied().filter(|b| cocktail(b.0)).collect();
                let d = &mut self.drinks[j];
                d.measure();
                let sips = d.sips;
                d.take_in_with(kind, volume / POURS[kind].full, six, &bar);
                d.sips != sips
            }
        }
    }
    /// So much (m³) of `of` runs into this glass.
    fn bar_glass_fills(&mut self, i: usize, volume: f32, of: &[(u8, f32)]) -> bool {
        let Some(o) = self.glasses[i].out.as_mut() else { return false };
        let (part, had) = (volume / GLASS_POURS[o.cocktail()].full, gulps_of(o.amount));
        let own = o.ware.kind;
        let mut mix = o.blend();
        blend_into(&mut mix, o.amount, of, part);
        // (Its own cocktail and nothing else is no mixture.)
        o.mix = if mix.iter().all(|m| m.0 == own) { vec![] } else { mix };
        o.amount += part;
        had != gulps_of(o.amount)
    }

    /// After the cups' (tidy.rs), one puff at a time. An empty one goes after a while; one with something in it goes home to whoever had it last.
    fn bar_glasses_tidy(&mut self, held: &[bool], puffed: &mut bool) {
        for i in 0..self.glasses.len() {
            let g = &self.glasses[i];
            let Some(o) = g.out.as_ref().filter(|o| o.place.is_none() && o.slide.is_none() && !held[g.prop]) else { continue };
            let body = &self.physics.bodies[self.props[g.prop].body];
            let (at, up) = (body.translation(), *body.rotation() * Vector::Y);
            let due = if o.amount <= 0. { o.idle > CUP_REFILL_TICKS } else {
                let litter = self.props[g.prop].still > LITTER_TICKS;
                (litter || o.idle > CUP_TIDY_TICKS) && if up.y > 0.95 && self.map.on_shelf(at - up * glass_shape(o.cocktail()).0) { o.idle > CUP_TIDY_TICKS } else { litter }
            };
            if !due || *puffed { continue; }
            self.snow_puff(at, 0.12, vec![]);
            *puffed = true;
            self.bar_glass_home(i);
        }
    }

    // ---- told and saved
    /// Those that are out: [prop, kind, which one, thousandths of a full glass, number, for whom or 0, out since, made at, 1: slid along the counter, what it is mixed of
    /// ([kind, hundredths]...) or 0].
    fn bar_glass_rows(&self) -> Value {
        self.glasses.iter().filter_map(|g| {
            let o = g.out.as_ref()?;
            let mix = if o.mix.is_empty() { json!(0) } else { blend_told(&o.mix) };
            Some(json!([g.prop, o.ware.kind, o.ware.v, (o.amount * 200.).round() as u32 * 5, o.id, o.whom, o.since, o.born, u8::from(o.slid), mix]))
        }).collect()
    }
    /// What stands or lies about when the evening is saved: whose, what, since when.
    fn bar_glasses_saved(&self) -> Vec<(String, Ware, u64)> {
        self.glasses.iter().filter_map(|g| g.out.as_ref()).filter(|o| o.place.is_none()).filter_map(|o| Some((o.who.clone(), o.pack()?, o.born))).collect()
    }
}
#[cfg(test)]
#[path = "bar_glasses_tests.rs"]
mod bar_glasses_tests;
