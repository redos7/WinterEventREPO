// Dice with the Mouse King, on the box under his grate. One lump is the stake: the one in the hands, or one out of the cart.
// Two dice each, more pips win, equal is thrown again. All the throws are drawn as the round begins, fairly, and told at once,
// so that every game rolls the same dice to the same faces; nothing is lost or won before the last of them lies still.
//
// He keeps a lump he wins. When he loses he pays with something that is worth nothing outside.

/// The lump is laid down; then for each throw of both: the player shakes and throws, the dice lie, he does the same.
const DICE_LAID: f64 = 0.35;
const DICE_THROW: f64 = 3.3;
/// Of a throw: when he begins to shake.
const DICE_HIS: f64 = 1.65;
/// What comes of it. Beaten, he first hides his face, and pays when he looks up again.
const DICE_AFTER: f64 = 2.7;
const DICE_SULKS: f64 = 1.1;
/// Equal at most so many times running.
const DICE_AGAIN: usize = 2;
const DICE_REACH: f32 = 2.1;
/// Where on the box the stake lies, from the middle of its top.
const STAKE_AT: [f32; 2] = [0., 0.27];
/// After the lines he has for everybody, for the crowns and for a stolen lump: what he tells only whoever has beaten him.
const SECRETS_FROM: i32 = MOUSE_LINES + CROWNS_HOME + 3;
const SECRETS: i32 = 6;
/// He knocks something of his own on the pipes; he shakes and throws.
const KNOCK_FLOURISH: i32 = 1;
const KNOCK_DICE: i32 = 2;

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq)]
enum Pays { #[default] Nothing, Spoon, Flourish, Secret }
#[derive(Clone, Debug)]
struct Dice {
    n: u32,
    by: i32,
    from: u64,
    /// The prisoner's two and his two; all but the last are equal.
    rolls: Vec<[u8; 4]>,
    /// The stake, of the snow's lumps, and whether it came out of the cart.
    lump: usize,
    carted: bool,
    pays: Pays,
    /// How far it has come: his next throw, and whether the end has been told.
    shaken: usize,
    over: bool,
    paid: bool,
}
impl Dice {
    fn won(&self) -> bool {
        self.rolls.last().is_some_and(|r| r[0] + r[1] > r[2] + r[3])
    }
    fn ends(&self) -> u64 {
        self.known() + span(DICE_AFTER + if self.won() { DICE_SULKS } else { 0. })
    }
    fn known(&self) -> u64 {
        self.from + span(DICE_LAID + DICE_THROW * self.rolls.len() as f64)
    }
}

impl Room {
    /// The lump somebody would play for: in their hands, or none and there is one in the cart.
    fn dice_stake(&self, actor: i32) -> Option<Option<usize>> {
        if let Some(held) = self.players.get(&actor)?.grab.as_ref().map(|g| g.prop) {
            let lump = self.coal_lumps().into_iter().find(|l| self.snow.lumps[*l].prop == held)?;
            let w = &self.jail.work;
            return (w.nut != Some(lump) && !self.jail.finds.out.contains_key(&lump) && self.prop_holders(held).count() == 1).then_some(Some(lump));
        }
        let cart = &self.jail.work.cart;
        (!cart.load.is_empty() && !cart.up()).then_some(None)
    }
    fn dice_begin(&mut self, actor: i32) -> Result<()> {
        let tick = self.tick;
        let (centre, p) = (self.map.point(PRISON_AT), &self.players[&actor]);
        let table = Vector::from_array(prison_plan().life.dice);
        let off = self.eye(p) - centre - table;
        if off.x.hypot(off.z) > DICE_REACH {
            return Err("out_of_reach".into());
        }
        if self.jail.work.dice.is_some() || matches!(self.jail.work.event.what, Happening::Thief(_)) {
            return Err("mouse_busy".into());
        }
        let stake = self.dice_stake(actor).ok_or("no_stake")?;
        let carted = stake.is_none();
        let lump = match stake {
            Some(lump) => lump,
            None => {
                let r = COAL_SIZES[0];
                let lump = self.coal_take(r, centre + table + Vector::Y, Vector::ZERO).ok_or("no_stake")?;
                let depth = self.jail.work.cart.load.pop().unwrap_or(0);
                self.jail.work.of.insert(lump, (depth, tick));
                lump
            }
        };
        let prop = self.snow.lumps[lump].prop;
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) { p.grab = None; }
            if p.hand_prop.is_some_and(|(h, _)| h == prop) { p.hand_prop = None; }
        }
        let lies = table + Vector::new(STAKE_AT[0], self.snow.lumps[lump].radius, STAKE_AT[1]);
        self.thing_put(prop, centre + lies, false);
        let w = &mut self.jail.work;
        let mut rolls: Vec<[u8; 4]> = Vec::new();
        loop {
            let r = std::array::from_fn(|_| 1 + w.random(6) as u8);
            let equal = r[0] + r[1] == r[2] + r[3];
            // (Test stands only: dice=1 is always won, 2 lost, 3 first equal and then won.)
            let said = mine_check("dice");
            if said.is_some_and(|d| equal != (d == 3 && rolls.is_empty()) || !equal && (d != 2) != (r[0] + r[1] > r[2] + r[3])) {
                continue;
            }
            if !equal || rolls.len() < DICE_AGAIN {
                rolls.push(r);
            }
            if !equal {
                break;
            }
        }
        // Not the same twice running.
        let ways = [Pays::Spoon, Pays::Flourish, Pays::Secret];
        let mut pays = ways[w.random(ways.len())];
        if pays == w.paid {
            pays = ways[(ways.iter().position(|p| *p == pays).unwrap() + 1 + w.random(2)) % 3];
        }
        w.thrown += 1;
        let dice = Dice { n: w.thrown, by: actor, from: tick, rolls, lump, carted, pays, shaken: 0, over: false, paid: false };
        if dice.won() {
            w.paid = pays;
        }
        // He leaves off whatever he is at. A tune he was in the middle of he begins again afterwards.
        w.mouse = MouseNow { state: Mouse::Sit, from: tick, until: tick + span(DICE_LAID + DICE_HIS), arg: 0 };
        w.shows = 0;
        if w.tune.from > 0 && tick < w.tune.over() {
            (w.tune.from, w.tune.got) = (0, 0);
        }
        w.worked = tick;
        w.did.insert(actor, tick);
        w.tell(tick, "stake", lies, actor);
        w.dice = Some(dice);
        self.revision += 1;
        Ok(())
    }
    fn dice_step(&mut self) {
        let tick = self.tick;
        let Some(d) = self.jail.work.dice.clone() else { return };
        let w = &mut self.jail.work;
        w.tune.again = w.tune.again.max(tick + span(2.));
        w.worked = w.worked.max(tick.saturating_sub(span(5.)));
        if d.shaken < d.rolls.len() && tick >= d.from + span(DICE_LAID + DICE_THROW * d.shaken as f64 + DICE_HIS) {
            w.mouse_do(tick, Mouse::Knock, KNOCK_DICE, 1.);
            w.dice.as_mut().unwrap().shaken += 1;
            self.revision += 1;
            return;
        }
        if !d.over && tick >= d.known() {
            w.dice.as_mut().unwrap().over = true;
            self.revision += 1;
            self.dice_over(&d);
            return;
        }
        if d.over && !d.paid && d.won() && tick >= d.known() + span(DICE_SULKS) {
            self.jail.work.dice.as_mut().unwrap().paid = true;
            self.revision += 1;
            self.dice_pays(&d);
        }
        if tick >= d.ends() {
            self.jail.work.dice = None;
            self.revision += 1;
        }
    }
    fn dice_over(&mut self, d: &Dice) {
        self.king_diced(d.by, d.won());
        let (tick, table) = (self.tick, Vector::from_array(prison_plan().life.dice));
        let lies = table + Vector::new(STAKE_AT[0], self.snow.lumps[d.lump].radius, STAKE_AT[1]);
        if !d.won() {
            self.coal_home(d.lump);
            let w = &mut self.jail.work;
            w.tell(tick, "lost", lies, d.by);
            w.mouse_do(tick, Mouse::Tease, 0, DICE_AFTER);
            return;
        }
        // The stake is the player's again: it slides over the cloth and off the box to their feet.
        let body = self.snow_body(d.lump);
        self.physics.bodies[body].set_body_type(RigidBodyType::Dynamic, true);
        self.physics.bodies[body].set_linvel(Vector::new(-2.3, 0.5, 0.), true);
        self.jail.work.tell(tick, "won", lies, d.by);
        self.jail.work.mouse_do(tick, Mouse::Hide, 0, DICE_SULKS);
    }
    fn dice_pays(&mut self, d: &Dice) {
        let tick = self.tick;
        let mouse = Vector::from_array(prison_plan().mouse);
        let mut pays = d.pays;
        if pays == Pays::Spoon {
            // Where most has been struck already, so that it is plainly his doing and nobody's work is lost.
            let w = &self.jail.work;
            let face = (0..8).filter(|f| !w.falling.iter().any(|x| x.face == *f) && self.jail.finds.hearts[*f].is_none()).max_by_key(|f| w.faces[*f]);
            match face {
                Some(face) if self.coal_lumps().len() + self.jail.work.falling.len() + 1 < COAL_MOST => {
                    let at = Vector::from_array(prison_plan().faces[face].at);
                    self.jail.work.faces[face] = FACE_POINTS;
                    self.jail.work.tell_row(tick, "spoon", at, d.by, face as u32);
                    self.work_dug(face, at, 0);
                    self.jail.work.mouse_do(tick, Mouse::Point, face as i32, 2.2);
                }
                _ => pays = Pays::Flourish,
            }
        }
        let w = &mut self.jail.work;
        match pays {
            Pays::Flourish => {
                w.tell(tick, "flourish", mouse, d.by);
                w.mouse_do(tick, Mouse::Knock, KNOCK_FLOURISH, 2.2);
            }
            Pays::Secret => {
                let line = SECRETS_FROM + w.random(SECRETS as usize) as i32;
                w.mouse_do(tick, Mouse::Talk, line, 4.);
                w.tell_row(tick, "secret", mouse, d.by, line as u32);
            }
            _ => {}
        }
    }
    /// The stake on the box is nobody's to take while the dice roll.
    fn staked(&self, prop: usize) -> bool {
        self.jail.work.dice.as_ref().is_some_and(|d| !d.over && self.snow.lumps[d.lump].prop == prop)
    }
    fn dice_put(&self, block: &mut Value) {
        block["dice"] = self.jail.work.dice.as_ref().map_or(Value::Null, |d| json!([d.n, d.by, d.from, d.lump, d.carted, d.rolls]));
    }
}
