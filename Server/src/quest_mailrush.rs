// «Почтовая суматоха» (2.25; replaces the mail sorting room and the clock workshop). Included in quest.rs.
//
// The estate's night mail must be out before the express leaves. Parcels come down a chute onto a belt that runs
// under the only bright lamp in the hall: an address tag (a district, 1 to 4, or transit) can be read there and
// nowhere else, so somebody stands at the belt and calls them. The districts' pigeonholes are on a gallery across
// the hall and the mail wagon's door is in the north wall with its sill at a metre: letters fly up there when
// thrown, a box only goes up from close by or hand to hand, a glass parcel breaks if it lands hard, a ball rolls,
// and a sack takes two to lift. A registered parcel is stamped first at the desk, with the hour the station clock
// shows; the clock faces the gallery, the desk sees its back. Partway through, an order is pinned up behind the
// desk (only readable there) that sends one district to the wagon tonight; on hard two orders at once, the
// pigeonholes' labels change round, smudged tags have to be weighed at the desk and the clock runs fast.
// A parcel in the wrong place is a mistake: it comes back down the chute and the run loses time.

/// Seconds the room has at each level: easy the most, as in the older rooms (normal is also the room's authored limit).
const MAIL_LIMIT_EASY: u32 = 240;
const MAIL_LIMIT_NORMAL: u32 = 220;
const MAIL_LIMIT_HARD: u32 = 200;
/// Seconds a wrong place costs on easy and normal (hard's own `FINE` is ten).
const MAIL_FINE: u32 = 5;
/// The belt's pace (m/s) along +x.
const MAIL_BELT: f32 = 0.42;
/// A parcel lies in a place this long (not held) before it counts there.
const MAIL_SETTLE: u32 = crate::ticks(0.3) as u32;
/// A glass parcel that loses this much speed at once (m/s) after it has been in somebody's hands breaks.
const MAIL_BREAK: f32 = 4.2;
/// The hard clock: an hour every this many seconds.
const MAIL_FAST_HOUR: u64 = 45;
/// Kinds of mail, in the order of `PARCEL_KINDS`.
const PARCEL_KINDS: [&str; 5] = ["mail_letters", "mail_box", "mail_fragile", "mail_round", "mail_sack"];
const KIND_SACK: u8 = 4;
const KIND_GLASS: u8 = 2;
/// The address of a transit parcel (it goes to the wagon, whatever the orders say).
const TRANSIT: u8 = 4;
/// What happened, for clients' sounds and lights: dropped down the chute, delivered, put in the wrong place, broken,
/// stamped, stamped with the wrong hour, an order pinned up, ran off the belt (back to the chute), weighed.
const EV_DROP: u8 = 1;
const EV_DONE: u8 = 2;
const EV_WRONG: u8 = 3;
const EV_BROKEN: u8 = 4;
const EV_STAMP: u8 = 5;
const EV_BADSTAMP: u8 = 6;
const EV_ORDER: u8 = 7;
const EV_OVERFLOW: u8 = 8;
const EV_WEIGHED: u8 = 9;

fn mail_limit(level: Difficulty) -> u32 {
    match level {
        Difficulty::Easy => MAIL_LIMIT_EASY,
        Difficulty::Normal => MAIL_LIMIT_NORMAL,
        Difficulty::Hard => MAIL_LIMIT_HARD,
    }
}

#[derive(Clone, Debug, PartialEq)]
struct Parcel {
    /// Index into `Map::props`.
    prop: usize,
    kind: u8,
    /// District 0..=3, or `TRANSIT`.
    to: u8,
    registered: bool,
    stamped: bool,
    smudged: bool,
    /// A smudged tag read off the desk's scale.
    weighed: bool,
    /// 0 waiting in the chute, 1 out in the hall, 2 gone out with the mail.
    status: u8,
    /// In somebody's hands since it came down.
    handled: bool,
    /// Ticks it has lain in the place it lies in now (`place`: 0..=3 a pigeonhole, 4 the wagon, 255 none).
    dwell: u32,
    place: u8,
    speed: f32,
}

#[derive(Clone, Debug, PartialEq, Default)]
struct MailOrders {
    /// This district goes to the wagon tonight.
    wagon: Option<u8>,
    /// This district's pigeonhole is shut: its mail goes into that one's.
    redirect: Option<(u8, u8)>,
}

#[derive(Clone, Debug, PartialEq)]
pub(crate) struct MailRun {
    parcels: Vec<Parcel>,
    queue: std::collections::VecDeque<usize>,
    next_drop: u64,
    every: u64,
    delivered: usize,
    /// The station clock at the start (minutes after midnight, 0..720) and how fast it runs (1 real, hard faster).
    clock0: u32,
    clock_fast: bool,
    started: u64,
    /// The stamp's hour, 0..=11 (0 is twelve).
    dial: u8,
    /// The night's orders: drawn at the start, pinned up once `order_after` parcels are out or `order_time` has passed.
    orders: MailOrders,
    order_after: usize,
    order_time: u64,
    shown: bool,
    /// Which district each pigeonhole is labelled with now (hard: changed round when the orders go up).
    labels: [u8; 4],
    relabel: [u8; 4],
    /// The parcel lying on the desk's pad (by its place in `parcels`).
    on_pad: Option<usize>,
    level: Difficulty,
    /// What happened lately: (serial, what, parcel).
    events: Vec<(u32, u8, usize)>,
    serial: u32,
}

impl MailRun {
    fn event(&mut self, what: u8, parcel: usize) {
        self.serial = self.serial.wrapping_add(1);
        self.events.push((self.serial, what, parcel));
        if self.events.len() > 8 {
            self.events.remove(0);
        }
    }
    /// The hour (0..=11) and minute the station clock shows at `tick`.
    fn clock(&self, tick: u64) -> (u8, u8) {
        let secs = tick.saturating_sub(self.started) / TICK_HZ as u64;
        let minutes = if self.clock_fast { secs * 60 / MAIL_FAST_HOUR } else { secs / 60 };
        let now = (self.clock0 as u64 + minutes) % 720;
        ((now / 60) as u8, (now % 60) as u8)
    }
    /// Where a parcel has to go now: 0..=3 a pigeonhole (by its place on the gallery), 4 the wagon.
    fn destination(&self, p: &Parcel) -> u8 {
        if p.to == TRANSIT || p.kind == KIND_SACK {
            return 4;
        }
        let mut district = p.to;
        if self.shown {
            if self.orders.wagon == Some(district) {
                return 4;
            }
            if let Some((from, into)) = self.orders.redirect {
                if from == district {
                    district = into;
                }
            }
        }
        self.labels.iter().position(|d| *d == district).unwrap_or(0) as u8
    }
    pub(crate) fn solved(&self) -> bool {
        self.delivered == self.parcels.len()
    }
    /// The stamp desk: 0 the hour back, 1 the hour on, 2 the stamp. Returns the mistakes it made.
    fn press(&mut self, button: usize, tick: u64) -> Result<u32> {
        match button {
            0 => self.dial = (self.dial + 11) % 12,
            1 => self.dial = (self.dial + 1) % 12,
            2 => {
                let i = self.on_pad.ok_or("nothing_on_the_pad")?;
                let p = &self.parcels[i];
                if !p.registered {
                    return Err("not_registered".into());
                }
                if p.stamped {
                    return Err("already_stamped".into());
                }
                if self.dial == self.clock(tick).0 {
                    self.parcels[i].stamped = true;
                    self.event(EV_STAMP, i);
                } else {
                    self.event(EV_BADSTAMP, i);
                    return Ok(1);
                }
            }
            _ => return Err("invalid_button".into()),
        }
        Ok(0)
    }
    fn public(&self, tick: u64) -> Value {
        let (hour, minute) = self.clock(tick);
        let mut orders = Vec::new();
        if self.shown {
            if let Some(d) = self.orders.wagon {
                orders.push(json!({"wagon": d}));
            }
            if let Some((from, into)) = self.orders.redirect {
                orders.push(json!({"from": from, "into": into}));
            }
        }
        json!({
            // `to` 0..=3 a district, 4 transit; `st` 0 in the chute, 1 in the hall, 2 gone out; `go` where it has to go
            // now (0..=3 a pigeonhole by its place, 4 the wagon) — clients show it only where a tag can be read.
            "parcels": self.parcels.iter().map(|p| json!({"prop":p.prop,"kind":p.kind,"to":p.to,"go":self.destination(p),"reg":p.registered,"stamp":p.stamped,
                "smudge":p.smudged,"weighed":p.weighed,"st":p.status})).collect::<Vec<_>>(),
            "delivered": self.delivered, "total": self.parcels.len(), "queue": self.queue.len(),
            "dial": self.dial, "clock": [hour, minute], "fast": self.clock_fast,
            "orders": orders, "labels": self.labels, "pad": self.on_pad.map_or(-1, |i| i as i64),
            // Easy: the orders are on the room's board too, and the desk has a clock of its own.
            "open": self.level == Difficulty::Easy,
            "events": self.events.iter().map(|(s, w, p)| json!([s, w, p])).collect::<Vec<_>>(),
            "steps": self.delivered,
        })
    }
}

impl Quest {
    /// A run of the mail rush: which parcels come down (from the room's props, by kind), with what addresses.
    fn mail_draw(&mut self, level: Difficulty, members: usize, props: &[usize], kinds: &[String], tick: u64) -> MailRun {
        // How many of each kind: letters, boxes, glass, balls, sacks; a letter and a box more for a third and a fourth player.
        let more = members.saturating_sub(2).min(2);
        let mut counts: [usize; 5] = match level {
            Difficulty::Easy => [3, 2, 1, 1, 1],
            Difficulty::Normal => [4, 3, 1, 1, 1],
            Difficulty::Hard => [4, 3, 2, 1, 1],
        };
        counts[0] += more;
        counts[1] += more;
        let (registered, smudged, transit) = match level {
            Difficulty::Easy => (1, 0, 0),
            Difficulty::Normal => (2, 1, 1),
            Difficulty::Hard => (3, 2, 1),
        };
        let mut parcels = Vec::new();
        for (k, name) in PARCEL_KINDS.iter().enumerate() {
            let pool: Vec<usize> = props.iter().zip(kinds).filter(|(_, kind)| kind.as_str() == *name).map(|(p, _)| *p).collect();
            for prop in pool.into_iter().take(counts[k]) {
                parcels.push(Parcel { prop, kind: k as u8, to: TRANSIT, registered: false, stamped: false, smudged: false, weighed: false, status: 0, handled: false, dwell: 0, place: 255, speed: 0. });
            }
        }
        // Addresses: every district at least once among what is not a sack, the rest drawn.
        let mut open: Vec<usize> = (0..parcels.len()).filter(|i| parcels[*i].kind != KIND_SACK).collect();
        let order = self.shuffle(open.len());
        open = order.iter().map(|o| open[*o as usize]).collect();
        for (n, i) in open.iter().enumerate() {
            parcels[*i].to = if n < 4 { n as u8 } else { self.random(4) as u8 };
        }
        // A box or two goes on as transit (to the wagon), registered and smudged ones are among the letters and boxes.
        let mut plain: Vec<usize> = open.iter().copied().skip(4).filter(|i| parcels[*i].kind <= 1).collect();
        for _ in 0..transit {
            if !plain.is_empty() {
                let i = plain.swap_remove(self.random(plain.len()));
                parcels[i].to = TRANSIT;
            }
        }
        let mut light: Vec<usize> = open.iter().copied().filter(|i| parcels[*i].kind <= 1 && parcels[*i].to != TRANSIT).collect();
        for _ in 0..registered {
            if !light.is_empty() {
                let i = light.swap_remove(self.random(light.len()));
                parcels[i].registered = true;
            }
        }
        for _ in 0..smudged {
            if !light.is_empty() {
                let i = light.swap_remove(self.random(light.len()));
                parcels[i].smudged = true;
            }
        }
        // The order they come down in: drawn, but no sack first and no two glass parcels together.
        let mut queue: Vec<usize> = self.shuffle(parcels.len()).into_iter().map(usize::from).collect();
        if parcels[queue[0]].kind == KIND_SACK {
            let mid = queue.len() / 2;
            queue.swap(0, mid);
        }
        // The orders: one district to the wagon; hard also shuts one pigeonhole and changes the labels round.
        let wagon = self.random(4) as u8;
        let redirect = (level == Difficulty::Hard).then(|| {
            let from = (wagon + 1 + self.random(3) as u8) % 4;
            let mut into = self.random(4) as u8;
            while into == from || into == wagon {
                into = (into + 1) % 4;
            }
            (from, into)
        });
        let relabel = if level == Difficulty::Hard {
            let mut l = [0u8; 4];
            loop {
                let s = self.shuffle(4);
                l.copy_from_slice(&s);
                if l.iter().enumerate().all(|(i, d)| *d as usize != i) {
                    break l;
                }
            }
        } else {
            [0, 1, 2, 3]
        };
        let total = parcels.len();
        MailRun {
            parcels,
            queue: queue.into(),
            next_drop: tick + crate::ticks(3.),
            every: crate::ticks(match level {
                Difficulty::Easy => 8.,
                Difficulty::Normal => 6.,
                Difficulty::Hard => 5.,
            }),
            delivered: 0,
            clock0: (self.random(12) * 60 + self.random(8) * 5) as u32,
            clock_fast: level == Difficulty::Hard,
            started: tick,
            dial: self.random(12) as u8,
            orders: MailOrders { wagon: Some(wagon), redirect },
            order_after: total / 3,
            order_time: tick + crate::ticks(75.),
            shown: false,
            labels: [0, 1, 2, 3],
            relabel,
            on_pad: None,
            level,
            events: Vec::new(),
            serial: 0,
        }
    }
}

impl Room {
    fn mail_start(&mut self, index: usize, level: Difficulty, members: usize) -> PuzzleState {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let kinds: Vec<String> = def.props.iter().map(|i| map.props[*i].kind.clone()).collect();
        // A sack is as heavy as two of the team can lift and one cannot (Deliver's all-hands measure).
        for i in def.props.iter().filter(|i| map.props[**i].kind == "mail_sack") {
            self.physics.colliders[self.props[*i].collider].set_mass(level.each_carries() * 2.);
        }
        PuzzleState::Mailrush(Box::new(self.quest.mail_draw(level, members, &def.props, &kinds, self.tick)))
    }
    /// Back where it waits (on the roof), still.
    fn mail_park(&mut self, prop: usize) {
        for p in self.players.values_mut() {
            if p.grab.as_ref().is_some_and(|g| g.prop == prop) {
                p.grab = None;
            }
        }
        let home = self.props[prop].home;
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_position(home, true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
    }
    /// One tick of the mail rush. Returns the run as it is now, whether clients are to hear of it, and the mistakes.
    fn mail_step(&mut self, index: usize, run: &MailRun) -> (MailRun, bool, u32) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Mailrush { chute, belt, overflow, boxes, wagon, pad, .. } = &def.puzzle else { return (run.clone(), false, 0) };
        let mut m = run.clone();
        let tick = self.tick;
        let mut changed = false;
        let mut mistakes = 0;
        // The orders go up.
        if !m.shown && (m.delivered >= m.order_after.max(1) || tick >= m.order_time) {
            m.shown = true;
            m.labels = m.relabel;
            m.event(EV_ORDER, 0);
            changed = true;
        }
        let roof = map.point(*chute).y + 2.5;
        let mut on_pad = None;
        let mut requeue: Vec<usize> = Vec::new();
        let mut gone: Vec<usize> = Vec::new();
        let mut belt_count = 0;
        for i in 0..m.parcels.len() {
            if m.parcels[i].status != 1 {
                continue;
            }
            let prop = m.parcels[i].prop;
            let held = self.prop_holders(prop).next().is_some();
            let body = &self.physics.bodies[self.props[prop].body];
            let (at, vel) = (body.translation(), body.linvel());
            let speed = vel.length();
            let p = &mut m.parcels[i];
            if held {
                p.handled = true;
                p.dwell = 0;
                p.place = 255;
                p.speed = speed;
                continue;
            }
            // Tidied home (a minute untouched on the floor): it comes down the chute again.
            if at.y > roof {
                requeue.push(i);
                continue;
            }
            // A glass parcel that has been handled breaks when it stops hard.
            if p.kind == KIND_GLASS && p.handled && p.speed - speed > MAIL_BREAK {
                p.speed = speed;
                mistakes += 1;
                m.event(EV_BROKEN, i);
                requeue.push(i);
                continue;
            }
            p.speed = speed;
            if belt.contains(&map, at) {
                belt_count += 1;
                // The belt carries it along; it keeps to the middle of the belt.
                let body = &mut self.physics.bodies[self.props[prop].body];
                let mid = map.point([0., 0., (belt.min[2] + belt.max[2]) / 2.]).z;
                body.set_linvel(Vector::new(MAIL_BELT, vel.y.min(0.), (mid - at.z) * 2.), true);
            }
            if overflow.contains(&map, at) {
                m.event(EV_OVERFLOW, i);
                requeue.push(i);
                continue;
            }
            if pad.contains(&map, at) && speed < 0.3 {
                on_pad = Some(i);
                if p.smudged && !p.weighed {
                    p.weighed = true;
                    m.event(EV_WEIGHED, i);
                    changed = true;
                }
            }
            let place = boxes.iter().position(|b| b.contains(&map, at)).map(|b| b as u8).or_else(|| wagon.contains(&map, at).then_some(4)).unwrap_or(255);
            let p = &mut m.parcels[i];
            if place != p.place {
                p.place = place;
                p.dwell = 0;
            } else if place != 255 {
                p.dwell += 1;
            }
            if place != 255 && p.dwell >= MAIL_SETTLE {
                let right = place == m.destination(&m.parcels[i]) && (!m.parcels[i].registered || m.parcels[i].stamped);
                if right {
                    gone.push(i);
                    m.event(EV_DONE, i);
                } else {
                    mistakes += 1;
                    m.event(EV_WRONG, i);
                    requeue.push(i);
                }
            }
        }
        if on_pad != m.on_pad {
            m.on_pad = on_pad;
            changed = true;
        }
        for i in gone {
            m.parcels[i].status = 2;
            m.delivered += 1;
            self.mail_park(m.parcels[i].prop);
            changed = true;
        }
        for i in requeue {
            m.parcels[i].status = 0;
            m.parcels[i].handled = false;
            m.parcels[i].place = 255;
            m.parcels[i].dwell = 0;
            m.queue.push_back(i);
            self.mail_park(m.parcels[i].prop);
            changed = true;
        }
        // The chute lets the next one down while the belt is not crowded.
        if tick >= m.next_drop && belt_count < 2 {
            if let Some(i) = m.queue.pop_front() {
                let prop = m.parcels[i].prop;
                for p in self.players.values_mut() {
                    if p.grab.as_ref().is_some_and(|g| g.prop == prop) {
                        p.grab = None;
                    }
                }
                let body = &mut self.physics.bodies[self.props[prop].body];
                body.set_translation(map.point(*chute), true);
                body.set_linvel(Vector::new(0.2, -1.0, 0.), true);
                body.set_angvel(Vector::ZERO, true);
                let p = &mut m.parcels[i];
                p.status = 1;
                p.handled = false;
                p.place = 255;
                p.dwell = 0;
                p.speed = 1.0;
                m.next_drop = tick + m.every;
                m.event(EV_DROP, i);
                changed = true;
            }
        }
        // The clock's minute moves the board along (its hand is drawn by clients from `clock`).
        if m.clock(tick) != run.clock(tick.saturating_sub(1)) {
            changed = true;
        }
        (m, changed, mistakes)
    }
}
