/// The mine cart: one line from the left end of the coal to the hopper. It is pushed by walking into it, rolls on a little,
/// takes what is dug beside it and tips at the end by itself. It never moves into anybody: what stands in its way stops it.
///
/// Where it is follows from when it was last pushed or let go, so the clients work it out for themselves (Mod/PrisonRail.cs
/// has the same sums) and nothing is sent while it rolls.
const CART_HALF: [f32; 3] = [0.58, 0.43, 0.37];
const CART_HOLDS: usize = 6;
/// Faster under a push, slower when it is left alone.
const CART_GAINS: f32 = 2.6;
const CART_SLOWS: f32 = 0.8;
/// At the pace of whoever walks or runs behind it.
const CART_WALKED: f32 = 2.;
const CART_RUN: f32 = 3.4;
const CART_COASTS: f64 = 0.25;
/// With greased wheels (prison_growth.rs): so long it rolls on after a shove, and one pushes it like two.
const CART_GREASED: f64 = 1.25;
/// Pieces fall into it from a place no further than this along the wall.
const CART_CATCHES: f32 = 0.95;
/// So far before the end the hoist's chain takes a loaded cart and draws it in by itself: whoever pushed it stays behind and sees
/// it go up and pour. The place it left stays shut until it is down again.
const CART_CAUGHT: f32 = 0.7;
const CAUGHT_LASTS: f64 = 0.6;
/// From the hoist taking it up: when the coal is out of it, when it is back on the rails and rolls home.
const TIP_POURS: f64 = 1.25;
const TIP_DONE: f64 = 2.8;
const CART_HOME_PACE: f32 = 2.4;
const CART_FORGOTTEN: f64 = 6.;

#[derive(Deserialize)]
#[serde(rename_all = "snake_case")]
enum RailLeg {
    /// x, z of both ends.
    Line([f32; 4]),
    /// Middle x, z, radius, and the angles it runs between, degrees from x towards z.
    Arc([f32; 5]),
}
impl RailLeg {
    fn length(&self) -> f32 {
        match self {
            RailLeg::Line([a, b, c, d]) => (c - a).hypot(d - b),
            RailLeg::Arc([_, _, r, a, b]) => r * (b - a).to_radians().abs(),
        }
    }
    /// The place and the way it runs there, `s` metres in.
    fn at(&self, s: f32) -> ([f32; 2], [f32; 2]) {
        match self {
            RailLeg::Line([a, b, c, d]) => {
                let l = self.length();
                let t = [(c - a) / l, (d - b) / l];
                ([a + t[0] * s, b + t[1] * s], t)
            }
            RailLeg::Arc([x, z, r, a, b]) => {
                let turn = (b - a).signum();
                let (sin, cos) = (a.to_radians() + turn * s / r).sin_cos();
                ([x + r * cos, z + r * sin], [-sin * turn, cos * turn])
            }
        }
    }
}
fn rail_length() -> f32 {
    prison_plan().rail.iter().map(RailLeg::length).sum()
}
fn rail_at(s: f32) -> ([f32; 2], [f32; 2]) {
    let mut left = s.max(0.);
    let legs = &prison_plan().rail;
    for (i, leg) in legs.iter().enumerate() {
        let l = leg.length();
        if left <= l || i + 1 == legs.len() {
            return leg.at(left.min(l));
        }
        left -= l;
    }
    unreachable!("the rail has legs")
}

#[derive(Clone, Copy, Debug, PartialEq)]
enum Ride {
    /// At `v` when it began, on its way to the speed `to`.
    Roll { v: f32, to: f32 },
    /// Home from the arms by itself, softly off and softly in.
    Glide { to: f32, until: u64 },
    /// In the arms.
    Tip,
    /// Lifted with somebody under the coal (prison_ways.rs): it hangs there until it tips on at `over` (0: not yet).
    Hoist { over: u64 },
}
#[derive(Clone, Debug)]
struct Cart {
    from: u64,
    s: f32,
    ride: Ride,
    /// What lies in it: of which depth each lump is.
    load: Vec<u8>,
    pushed: u64,
    poured: bool,
    /// Emptied and not home yet: it goes on by itself as soon as nobody is in its way.
    homing: bool,
    /// Since when somebody has been pushing it without a break (0: nobody is).
    leaned: u64,
    /// The chain has it (while it glides in).
    caught: bool,
}
impl Default for Cart {
    fn default() -> Self {
        // Before the fourth place, where whoever comes in walks up to the coal.
        Cart { from: 0, s: 5.9, ride: Ride::Roll { v: 0., to: 0. }, load: Vec::new(), pushed: 0, poured: false, homing: false, leaned: 0, caught: false }
    }
}
impl Cart {
    /// Where it is and how fast it goes at a tick.
    fn at(&self, tick: u64) -> (f32, f32) {
        let t = tick.saturating_sub(self.from) as f32 / crate::TICK_HZ as f32;
        match self.ride {
            Ride::Roll { v, to } => {
                let a = (to - v).signum() * if to.abs() > v.abs() || to * v < 0. { CART_GAINS } else { CART_SLOWS };
                let reach = if to == v { 0. } else { (to - v) / a };
                let u = t.min(reach);
                (self.s + v * u + 0.5 * a * u * u + to * (t - u), if t < reach { v + a * t } else { to })
            }
            Ride::Glide { to, until } => {
                let whole = until.saturating_sub(self.from).max(1) as f32 / crate::TICK_HZ as f32;
                let k = (t / whole).min(1.);
                (self.s + (to - self.s) * k * k * (3. - 2. * k), (to - self.s) * 6. * k * (1. - k) / whole)
            }
            Ride::Tip | Ride::Hoist { .. } => (self.s, 0.),
        }
    }
    fn set(&mut self, tick: u64, s: f32, ride: Ride) {
        self.caught = false;
        (self.from, self.s, self.ride) = (tick, s, ride);
    }
}

/// The cart's own body, and the block that keeps its place behind it while the hoist has it.
#[derive(Clone, Copy)]
struct CartBodies { cart: RigidBodyHandle, heel: ColliderHandle }
fn install_cart(physics: &mut PhysicsWorld, map: &Map) -> Option<CartBodies> {
    map.quest.as_ref()?;
    let ([x, z], _) = rail_at(Cart::default().s);
    let body = physics.bodies.insert(
        RigidBodyBuilder::kinematic_position_based().translation(map.point(PRISON_AT) + Vector::new(x, CART_HALF[1], z)).build(),
    );
    physics.colliders.insert_with_parent(
        ColliderBuilder::cuboid(CART_HALF[0], CART_HALF[1], CART_HALF[2]).collision_groups(door_groups(false)).friction(0.3).build(),
        body,
        &mut physics.bodies,
    );
    let ([x, z], _) = rail_at(rail_length() - CART_HALF[0] - CART_CAUGHT / 2.);
    let heel = physics.colliders.insert(
        ColliderBuilder::cuboid(CART_HALF[2], CART_HALF[1], CART_CAUGHT / 2.).translation(map.point(PRISON_AT) + Vector::new(x, CART_HALF[1], z))
            .collision_groups(door_groups(false)).friction(0.3).enabled(false).build(),
    );
    Some(CartBodies { cart: body, heel })
}

impl Room {
    /// Whether a piece off that place falls into the cart now.
    fn cart_catches(&self, face: usize) -> bool {
        let cart = &self.jail.work.cart;
        let ([x, _], way) = rail_at(cart.at(self.tick).0);
        !cart.up() && way[1] == 0. && (x - prison_plan().faces[face].at[0]).abs() <= CART_CATCHES
    }
    fn cart_takes(&mut self, depth: u8, by: i32) {
        let (tick, s) = (self.tick, self.jail.work.cart.at(self.tick).0);
        let ([x, z], _) = rail_at(s);
        let w = &mut self.jail.work;
        w.cart.load.push(depth);
        w.worked = tick;
        w.tell(tick, "load", Vector::new(x, 0.6, z), by);
        self.revision += 1;
    }
    fn work_cart(&mut self) {
        let (tick, end) = (self.tick, rail_length());
        let centre = self.map.point(PRISON_AT);
        let cart = self.jail.work.cart.clone();
        let (mut s, v) = cart.at(tick);
        let (at, way) = rail_at(s);
        // Who pushes, who is in the way, who stands on it.
        let (mut push, mut hands, mut run, mut on) = (0i32, 0, false, false);
        let mut near: Vec<(i32, f32)> = Vec::new();
        let mut pushing = Vec::new();
        for (actor, p) in &self.players {
            if !p.mine || self.jail.stows(*actor) {
                continue;
            }
            let off = self.physics.bodies[p.body].translation() - centre;
            let (dx, dz) = (off.x - at[0], off.z - at[1]);
            let (along, side) = (dx * way[0] + dz * way[1], (dz * way[0] - dx * way[1]).abs());
            if side > CART_HALF[2] + PLAYER_RADIUS + 0.06 {
                continue;
            }
            let gap = along.abs() - CART_HALF[0] - PLAYER_RADIUS;
            if gap < -0.12 {
                on |= off.y > 2. * CART_HALF[1] - 0.2;
                continue;
            }
            let i = p.input.as_ref().filter(|_| tick.saturating_sub(p.input_tick) <= INPUT_FRESH);
            let keys = i.map_or([0., 0.], |i| i.direction);
            let to = -along.signum();
            if gap < 0.35 && (keys[0] * way[0] + keys[1] * way[1]) * to > 0.35 && self.is_jailed(*actor) {
                push += to as i32;
                pushing.push(*actor);
                hands += 1;
                run |= i.is_some_and(|i| i.sprint);
            } else {
                near.push((*actor, along));
            }
        }
        let w = &mut self.jail.work;
        if push != 0 {
            w.cart.pushed = tick;
            if !cart.load.is_empty() {
                w.things.pushers.extend(pushing);
            }
        }
        // With somebody in it, it goes up as if it were full, and once he is through it waits there for the next.
        let laden = !w.cart.load.is_empty() || self.jail.escape.ways.lies.is_some();
        let waits = self.jail.escape.line_open();
        // Drawn in by the chain or up in the hoist.
        let (mut held, mut tipped) = (cart.up(), false);
        let greased = cart_step(self.jail.finds.growth.carts) >= 2;
        match cart.ride {
            Ride::Hoist { .. } => {}
            Ride::Tip => {
                let age = tick - cart.from;
                if age >= span(TIP_POURS) && !cart.poured {
                    let load = std::mem::take(&mut w.cart.load);
                    w.cart.poured = true;
                    tipped = true;
                    w.hopper += load.len() as u8;
                    w.worked = tick;
                    w.tell(tick, "tipped", Vector::from_array(prison_plan().hopper.at), 0);
                    if w.hopper >= hopper_full() {
                        // The heap is seen for a moment before the floor goes from under it.
                        w.opens = tick + span(1.5);
                    }
                    self.revision += 1;
                } else if age >= span(TIP_DONE) {
                    w.cart.homing = !waits;
                    w.cart.set(tick, s, Ride::Roll { v: 0., to: 0. });
                    self.revision += 1;
                }
            }
            _ => {
                let gliding = matches!(cart.ride, Ride::Glide { .. });
                let was = match cart.ride { Ride::Roll { to, .. } => to, _ => v };
                let pace = (if run { CART_RUN } else { CART_WALKED }) + (if hands > 1 || greased { 0.4 } else { 0. });
                let mut to = match push.signum() {
                    0 if gliding => was,
                    0 if tick < cart.pushed + span(if greased { CART_GREASED } else { CART_COASTS }) => was,
                    0 => 0.,
                    d => pace * d as f32,
                };
                // Room to stop, and a little more: nobody is ever touched by it.
                let caught = cart.caught && gliding;
                held = caught;
                if caught {
                    push = 0;
                }
                let ahead = if v != 0. { v.signum() } else { to.signum() };
                let reach = CART_HALF[0] + PLAYER_RADIUS + 0.12 + 0.12 * v.abs();
                let met = ahead != 0. && near.iter().any(|(_, along)| along * ahead > 0. && along * ahead < reach);
                let stops = s <= 0. && ahead < 0. || s >= end && ahead > 0.;
                if met || stops {
                    to = 0.;
                }
                if (met || stops) && v != 0. {
                    s = s.clamp(0., end);
                    w.cart.set(tick, s, Ride::Roll { v: 0., to: 0. });
                    if stops {
                        w.tell(tick, "stop", Vector::new(at[0], 0.4, at[1]), 0);
                    }
                    self.revision += 1;
                } else if !gliding && to != was || gliding && (push != 0 || tick >= cart.until()) {
                    let to = if gliding && push == 0 { 0. } else { to };
                    w.cart.set(tick, s.clamp(0., end), Ride::Roll { v: if gliding && push == 0 { 0. } else { v }, to });
                    self.revision += 1;
                }
                let home = w.home;
                let back = (home - s).signum();
                // Bumping into it on the way does not count: only pushed on purpose, for a second and away from where it was
                // going, is it somebody's own.
                if push == 0 && tick > cart.pushed + span(0.4) {
                    w.cart.leaned = 0;
                } else if push != 0 && w.cart.leaned == 0 {
                    w.cart.leaned = tick;
                }
                if push != 0 && push as f32 * back < 0. && tick >= w.cart.leaned + span(1.) && s < end - 2.5 {
                    w.cart.homing = false;
                }
                // Empty and forgotten it comes by itself to whoever digs.
                if !w.cart.homing && !laden && !waits && push == 0 && v == 0. && (home - s).abs() > CART_CATCHES
                    && tick >= cart.pushed + span(CART_FORGOTTEN) && tick <= w.worked + span(3.)
                {
                    w.cart.homing = true;
                }
                if !gliding && !on && !met && push > 0 && v > 0. && s >= end - CART_CAUGHT && s < end && laden {
                    w.cart.set(tick, s, Ride::Glide { to: end, until: tick + span(CAUGHT_LASTS) });
                    w.cart.caught = true;
                    w.tell(tick, "caught", Vector::new(at[0], 0.4, at[1]), 0);
                    self.revision += 1;
                }
                if w.cart.homing && push == 0 && !on && v == 0. && matches!(w.cart.ride, Ride::Roll { .. }) && tick >= w.cart.from + span(0.4)
                    && !near.iter().any(|(_, along)| along * back > 0. && along * back < CART_HALF[0] + PLAYER_RADIUS + 0.6)
                {
                    w.cart.homing = (home - s).abs() > 0.05;
                    if w.cart.homing {
                        w.cart.set(tick, s, Ride::Glide { to: home, until: tick + span(((s - home).abs() / CART_HOME_PACE * 1.25) as f64).max(1) });
                        self.revision += 1;
                    }
                }
                let lone = waits && self.jail.escape.ways.lies.is_some();
                if s >= end && !on && laden && !lone {
                    w.cart.set(tick, end, if self.jail.escape.ways.lies.is_some() { Ride::Hoist { over: 0 } } else { Ride::Tip });
                    w.cart.poured = false;
                    w.cart.caught = false;
                    w.tell(tick, "tip", Vector::new(at[0], 0.8, at[1]), 0);
                    w.noise(tick);
                    self.toy_sounds(HORN, 0);
                    self.revision += 1;
                }
            }
        }
        if tipped {
            self.growth_tipped();
        }
        if self.jail.work.opens != 0 && tick >= self.jail.work.opens {
            self.jail.work.opens = 0;
            self.hopper_opens(0);
            // Out of the higher cart there may be two loads at once.
            if self.jail.work.hopper >= hopper_full() {
                self.jail.work.opens = tick + span(1.5);
            }
        }
        // Where it is to be at the end of the next step.
        let (s, _) = self.jail.work.cart.at(tick + 1);
        let ([x, z], [tx, tz]) = rail_at(s);
        if let Some(CartBodies { cart: body, heel }) = self.cart_body {
            if self.physics.colliders[heel].is_enabled() != held {
                self.physics.colliders[heel].set_enabled(held);
            }
            let pose = Pose::from_parts(centre + Vector::new(x, CART_HALF[1], z), Rotation::from_rotation_y((-tz).atan2(tx)));
            let rb = &mut self.physics.bodies[body];
            if (rb.translation() - pose.translation).length() > 0.001 {
                rb.set_next_kinematic_position(pose);
            }
        }
    }
    /// Loose coal under the rim goes in; a full cart shoves what lies on the rails aside.
    fn cart_scoops(&mut self, lump: usize, at: Vector, held: bool) -> bool {
        let cart = &self.jail.work.cart;
        if cart.up() {
            return false;
        }
        let (s, v) = cart.at(self.tick);
        let (c, way) = rail_at(s);
        let (dx, dz) = (at.x - c[0], at.z - c[1]);
        let (along, side) = (dx * way[0] + dz * way[1], dz * way[0] - dx * way[1]);
        let r = self.snow.lumps[lump].radius;
        let over = along.abs() < CART_HALF[0] - 0.04 && side.abs() < CART_HALF[2] - 0.04 && at.y > 0.5 && at.y < 2. * CART_HALF[1] + r + 0.05;
        let before = v.abs() > 0.2 && along * v > 0. && along.abs() < CART_HALF[0] + r + 0.16 && side.abs() < CART_HALF[2] + r && at.y < 0.5;
        if held || !over && !before {
            return false;
        }
        if self.jail.work.nut == Some(lump) || self.jail.finds.out.contains_key(&lump) || cart.load.len() >= self.cart_holds() {
            let out = if side == 0. { 1. } else { side.signum() };
            let body = self.snow_body(lump);
            let up = if over { 2.6 } else { 0.8 };
            self.physics.bodies[body].set_linvel(Vector::new(-way[1] * out * 1.8, up, way[0] * out * 1.8), true);
            return false;
        }
        let by = self.snow.lumps[lump].holder;
        let depth = self.jail.work.of.get(&lump).map_or(0, |o| o.0);
        self.coal_home(lump);
        self.cart_takes(depth, by);
        true
    }
    /// Six lumps go down the chute: time off, and the wall a step deeper.
    fn hopper_opens(&mut self, by: i32) {
        let tick = self.tick;
        let w = &mut self.jail.work;
        w.hopper = w.hopper.saturating_sub(hopper_full());
        w.worked = tick;
        w.tell(tick, "lever", Vector::from_array(prison_plan().hopper.at), by);
        w.noise(tick);
        w.mouse_do(tick, Mouse::Hide, 0, 4.);
        self.jail_cut(15);
        self.mine_deeper();
    }
    fn cart_put(&self, block: &mut Value) {
        let c = &self.jail.work.cart;
        let (v, to, until, kind) = match c.ride {
            Ride::Roll { v, to } => (v, to, 0, 0),
            Ride::Glide { to, until } => (0., to, until, if c.caught { 3 } else { 1 }),
            Ride::Tip => (0., 0., 0, 2),
            Ride::Hoist { over } => (0., 0., over, 4),
        };
        block["cart"] = json!([kind, c.from, c.s, v, to, until, c.load]);
    }
}
impl Cart {
    fn up(&self) -> bool {
        matches!(self.ride, Ride::Tip | Ride::Hoist { .. })
    }
    fn until(&self) -> u64 {
        if let Ride::Glide { until, .. } = self.ride { until } else { 0 }
    }
}
