// Tumbling into somebody (the stock game's PlayerTumble and the hurt collider it carries): a body thrown down that
// runs into a player on their feet at speed knocks them down. Both are held where they are for a moment, then the
// one knocked goes off away from the other and the other is thrown back a little; the same body knocks nobody
// again for half a second. Clients are told of each impact (`tumble_hits`) and play the stock one.

/// The stock hurt collider is on while the body goes faster than 4 m/s. The stock body thrown down at a sprint
/// starts at 4.0 m/s, right at that line, and keeps above 3 for half a second (measured in the stock game); here
/// (PhysX, the 2 kg body) it goes 2.8 m/s after its first step and 1.6 a third of a second on, and at 4 nobody would
/// ever be knocked over on flat ground. The line is put between a walk and a sprint instead: a body thrown down at a
/// sprint knocks over whoever it reaches in its first metre or so, one thrown down at a walk (1.2 m/s at most) never
/// does (motion.rs, `measure_how_fast_a_body_thrown_down_goes`).
pub(crate) const TUMBLE_HURT_SPEED: f32 = 2.0;
/// The stock hurt collider is a box 0.3 m across from the middle of the body 0.5 m forward, pointed the way the
/// body goes; here the line from the middle forward (and on as far as the body goes in the tick) with 0.15 m round it.
const TUMBLE_HURT_AHEAD: f32 = 0.5;
const TUMBLE_HURT_HALF: f32 = 0.15;
/// After an impact it is off for half a second (PlayerTumble.hurtColliderPauseTimer).
const TUMBLE_HURT_PAUSE: f32 = 0.5;
/// Both bodies are held still for 0.15 s (PhysGrabObject.FreezeForces): this many ticks after the one it begins in.
const TUMBLE_IMPACT_HOLD: u32 = crate::ticks(0.15) as u32 - 1;
/// Then each gets its speed back and a push of 5 on its 2 kg: the one knocked away from the other, the other back.
const TUMBLE_IMPACT_PUSH: f32 = 2.5;
/// What the hurt collider does to the one it knocks down (its player settings): they lie at least 2 s before a key
/// gets them up (playerTumbleTime), go down with 10 on their 2 kg toward their eyes but no more than 20° off the way
/// the body that hit them goes (playerTumbleForce, hitSpread), and are turned with 20 about the axis across that
/// way and their down (playerTumbleTorque, on the body's unit inertia). The stock body turns no faster than 20.
const TUMBLE_KNOCK_DOWN: f32 = 2.0;
const TUMBLE_KNOCK_SPEED: f32 = 5.0;
const TUMBLE_KNOCK_SPREAD: f32 = 20.;
const TUMBLE_KNOCK_TURN: f32 = 20.;
/// The eyes of somebody on their feet above the middle of their body (half that crouched).
const TUMBLE_EYES: f32 = 0.65;
/// How many impacts the snapshot keeps (a client plays each it has not seen yet).
const TUMBLE_HITS_KEPT: usize = 4;

/// One impact: where it was, whose body and who was knocked down.
#[derive(Clone, Copy, Debug, Serialize)]
pub(crate) struct TumbleHit {
    serial: u32,
    at: [f32; 3],
    by: i32,
    hit: i32,
}
/// The stock impact's hold (see TUMBLE_IMPACT_HOLD): where the body is held and what it is given when let go.
#[derive(Clone, Copy, Debug)]
pub(crate) struct Freeze {
    ticks: u32,
    at: Vector,
    turn: Rotation,
    linvel: Vector,
    angvel: Vector,
    push: Vector,
}
/// The shortest way between two segments (Ericson, Real-Time Collision Detection 5.1.9).
fn segments_apart(p1: Vector, q1: Vector, p2: Vector, q2: Vector) -> f32 {
    let (d1, d2, r) = (q1 - p1, q2 - p2, p1 - p2);
    let (a, e, f) = (d1.dot(d1), d2.dot(d2), d2.dot(r));
    let (s, t) = if a < 1e-9 && e < 1e-9 {
        (0., 0.)
    } else if a < 1e-9 {
        (0., (f / e).clamp(0., 1.))
    } else {
        let c = d1.dot(r);
        if e < 1e-9 {
            ((-c / a).clamp(0., 1.), 0.)
        } else {
            let b = d1.dot(d2);
            let denom = a * e - b * b;
            let mut s = if denom > 1e-9 { ((b * f - c * e) / denom).clamp(0., 1.) } else { 0. };
            let mut t = (b * s + f) / e;
            if t < 0. {
                t = 0.;
                s = (-c / a).clamp(0., 1.);
            } else if t > 1. {
                t = 1.;
                s = ((b - c) / a).clamp(0., 1.);
            }
            (s, t)
        }
    };
    ((p1 + d1 * s) - (p2 + d2 * t)).length()
}
/// `way` turned toward `to` by no more than `degrees` (SemiFunc.ClampDirection).
fn clamp_direction(way: Vector, to: Vector, degrees: f32) -> Vector {
    let (way, to) = (way.normalize_or_zero(), to.normalize_or_zero());
    let angle = way.dot(to).clamp(-1., 1.).acos();
    let axis = way.cross(to);
    if angle <= degrees.to_radians() || axis.length() < 1e-6 {
        return if angle <= degrees.to_radians() { to } else { way };
    }
    Rotation::from_axis_angle(axis.normalize(), degrees.to_radians()) * way
}

impl Room {
    /// Before the physics step: every tumbling body going fast enough whose hurt collider reaches a player on their
    /// feet within this step (swept: at 3.6 m/s a body covers 12 cm a tick, and the solver would have them collide
    /// first) knocks that player down.
    fn tumble_impacts(&mut self) {
        let dt = 1. / TICK_HZ as f32;
        for p in self.players.values_mut() {
            p.hurt_pause = (p.hurt_pause - dt).max(0.);
        }
        // Who can be knocked down: on their feet, not seated, riding or flying (the capsule's middle and half its
        // straight part), and the bodies that can knock them.
        let standing: Vec<_> = self
            .players
            .iter()
            .filter(|(actor, p)| p.tumble.is_none() && p.seat.is_none() && !p.role.flying && !self.activities.riding(actor))
            .map(|(actor, p)| {
                let body = &self.physics.bodies[p.body];
                (*actor, body.translation(), p.eye_lift() + if p.crouched { 0.20 } else { 0.55 }, body.rotation() * Vector::Y)
            })
            .collect();
        let fast: Vec<(i32, Vector, Vector)> = self
            .players
            .iter()
            // (A fugitive who has just been caught goes down before the catcher and takes nobody with him, prison_escape.rs.)
            .filter(|(a, p)| p.tumble.is_some() && p.freeze.is_none() && p.hurt_pause <= 0. && !self.jail.caught(**a))
            .map(|(actor, p)| (*actor, self.physics.bodies[p.body].translation(), self.physics.bodies[p.body].linvel()))
            .filter(|(_, _, v)| v.length() > TUMBLE_HURT_SPEED)
            .collect();
        for (by, at, velocity) in fast {
            let ahead = velocity.normalize();
            let reach = at + ahead * (TUMBLE_HURT_AHEAD + velocity.length() * dt);
            let hit: Vec<_> = standing
                .iter()
                .filter(|(actor, middle, half, up)| *actor != by
                    && self.players[actor].in_doorway() == self.players[&by].in_doorway()
                    && segments_apart(at, reach, *middle - *up * *half, *middle + *up * *half) < TUMBLE_HURT_HALF + 0.30)
                .copied()
                .collect();
            if hit.is_empty() {
                continue;
            }
            // Away from the body that hit them, along the ground (TumbleImpactRPC pushes them apart along the line
            // between the two).
            let up = self.players[&by].walk_frame(self.library_door, at).up();
            let away = |to: Vector| {
                let flatten = |v: Vector| v - up * v.dot(up);
                flatten(to - at).try_normalize().unwrap_or_else(|| flatten(velocity).normalize_or_zero())
            };
            // The body that hit is held, then thrown back from the nearest of them.
            let nearest = hit.iter().map(|h| h.1).min_by(|a, b| a.distance(at).total_cmp(&b.distance(at))).unwrap();
            let rb = &mut self.physics.bodies[self.players[&by].body];
            let freeze = Freeze { ticks: TUMBLE_IMPACT_HOLD, at, turn: *rb.rotation(), linvel: rb.linvel(), angvel: rb.angvel(), push: -away(nearest) * TUMBLE_IMPACT_PUSH };
            rb.set_linvel(Vector::ZERO, true);
            rb.set_angvel(Vector::ZERO, true);
            let p = self.players.get_mut(&by).unwrap();
            p.freeze = Some(freeze);
            p.hurt_pause = TUMBLE_HURT_PAUSE;
            for (actor, middle, half, up) in hit {
                // The stock hurt collider's push and turn, measured from the middle of its box to their eyes.
                let (box_middle, eyes) = (at + ahead * (TUMBLE_HURT_AHEAD * 0.5), middle + up * TUMBLE_EYES * if half < 0.5 { 0.5 } else { 1. });
                let toward = clamp_direction(ahead, eyes - box_middle, TUMBLE_KNOCK_SPREAD);
                let turn = ((eyes - box_middle).normalize_or_zero().cross(-up) * TUMBLE_KNOCK_TURN).clamp_length_max(20.);
                let q = self.players.get_mut(&actor).unwrap();
                q.knocked = Some(toward * TUMBLE_KNOCK_SPEED + away(middle) * TUMBLE_IMPACT_PUSH);
                q.knock_spin = turn;
                q.knock_down = TUMBLE_KNOCK_DOWN;
                q.knock_hold = TUMBLE_IMPACT_HOLD;
                q.grab = None;
                // Where the stock impact is played: half a metre from the body toward their feet.
                let feet = middle - up * (half + 0.30);
                let point = at + (feet - at).normalize_or_zero() * 0.5;
                let serial = self.tumble_hits.last().map_or(1, |h| h.serial.wrapping_add(1));
                self.tumble_hits.push(TumbleHit { serial, at: point.to_array(), by, hit: actor });
                if self.tumble_hits.len() > TUMBLE_HITS_KEPT {
                    self.tumble_hits.remove(0);
                }
            }
            self.revision += 1;
        }
    }
    /// While a body lies held by an impact: kept where it was. When the hold is over it gets its speed back with its
    /// push. Says whether it is still held.
    fn tumble_hold(p: &mut Player, physics: &mut PhysicsWorld) -> bool {
        let Some(mut f) = p.freeze else { return false };
        let rb = &mut physics.bodies[p.body];
        if f.ticks > 0 {
            f.ticks -= 1;
            p.freeze = Some(f);
            rb.set_translation(f.at, true);
            rb.set_rotation(f.turn, true);
            rb.set_linvel(Vector::ZERO, true);
            rb.set_angvel(Vector::ZERO, true);
            return true;
        }
        p.freeze = None;
        rb.set_linvel(f.linvel + f.push, true);
        rb.set_angvel(f.angvel, true);
        false
    }
}

#[cfg(test)]
mod tumble_regression {
    //! A body thrown down at a sprint that runs into somebody on their feet knocks them down, as in the stock game;
    //! at a walk it does not.
    use super::*;
    /// Two players on the bare plain west of the trestle (the stock_feel walker's ground), `gap` metres apart along z.
    fn room(gap: f32) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        map["arrivals"][0] = json!([-40.0, 0.24, -48.0]);
        map["arrivals"][1] = json!([-40.0, 0.24, -48.0 + gap]);
        map["arrivals"][2] = json!([-38.0, 0.24, -48.0 + gap]);
        let mut r = Room::new("tumble".into(), Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap()), 1).unwrap();
        r.open = true;
        r.join(1, "runner".into()).unwrap();
        r.join(2, "stander".into()).unwrap();
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    fn tick(r: &mut Room, seq: &mut u32, inputs: &[(i32, Input)]) {
        *seq += 1;
        for (actor, input) in inputs {
            r.input(*actor, Input { seq: *seq, ..input.clone() }).unwrap();
        }
        r.step();
    }
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation()
    }
    fn apart(r: &Room) -> f32 {
        let d = at(r, 2) - at(r, 1);
        Vector::new(d.x, 0., d.z).length()
    }
    const FORWARD: [f32; 2] = [0., 1.];
    /// Runner 1 runs at stander 2 (`sprint` or a walk) and throws themselves down `from` metres short of them.
    fn run_at(r: &mut Room, sprint: bool, from: f32) -> u32 {
        let mut seq = 0;
        for _ in 0..crate::ticks(5.) {
            if at(r, 2).z - at(r, 1).z <= from {
                break;
            }
            tick(r, &mut seq, &[(1, Input { direction: FORWARD, sprint, ..Default::default() }), (2, Input::default())]);
        }
        tick(r, &mut seq, &[(1, Input { direction: FORWARD, sprint, tumble: true, ..Default::default() }), (2, Input::default())]);
        assert!(r.players[&1].tumble.is_some(), "the runner is down");
        seq
    }
    #[test]
    fn a_sprinting_tumble_knocks_a_standing_player_down_and_they_get_up_later() {
        let mut r = room(8.);
        let mut seq = run_at(&mut r, true, 1.3);
        let serial = r.tumble_hits.last().map_or(0, |h| h.serial);
        let before = at(&r, 2);
        let mut knocked_at = None;
        for t in 0..crate::ticks(1.) {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            if r.players[&2].tumble.is_some() {
                knocked_at = Some(t);
                break;
            }
        }
        let knocked_at = knocked_at.expect("the stander was knocked down");
        let down_since = r.tick;
        let hit = *r.tumble_hits.last().unwrap();
        assert!(hit.serial == serial + 1 && hit.by == 1 && hit.hit == 2, "the impact is told: {hit:?}");
        assert!(r.snapshot()["players"][1]["tumbling"] == true && r.snapshot()["tumble_hits"][0]["hit"] == 2);
        // Both are held where they are for the stock 0.15 s, then go apart: the one knocked down away from the other.
        let (held1, held2) = (at(&r, 1), at(&r, 2));
        for _ in 0..TUMBLE_IMPACT_HOLD - 1 {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            assert!(at(&r, 1).distance(held1) < 0.03 && at(&r, 2).distance(held2) < 0.03, "held: {:.3} {:.3}", at(&r, 1).distance(held1), at(&r, 2).distance(held2));
        }
        for _ in 0..2 {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
        }
        let (fly, back) = (r.physics.bodies[r.players[&2].body].linvel(), r.physics.bodies[r.players[&1].body].linvel());
        for _ in 0..crate::ticks(1. / 3.) {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
        }
        // Let go: the one knocked down at the stock hurt collider's 5 m/s and the impact's 2.5 on top, along the way the
        // runner went and a little up; the runner with what it had less the impact's 2.5.
        println!("knocked: {fly:?} ({:.2} m/s), runner {back:?}, {:.2} m off after 0.4 s", fly.length(), at(&r, 2).z - before.z);
        assert!(fly.z > 5. && fly.z < 8.5 && fly.y > 0., "the one knocked down flies off away from the runner: {fly:?}");
        assert!(back.z < 2. && back.z > -2.5, "the runner is thrown back: {back:?}");
        assert!(at(&r, 2).z - before.z > 1., "the one knocked down goes off away from the runner: {:.2} m", at(&r, 2).z - before.z);
        assert!(knocked_at < crate::ticks(0.5), "within half a second of the press: {knocked_at} ticks");
        // Down for a while; a walking key gets them up once the stock time is over and the body has lain still.
        let mut up = None;
        for t in 0..crate::ticks(200. / 30.) {
            let keys = Input { direction: FORWARD, ..Default::default() };
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, keys)]);
            if r.players[&2].tumble.is_none() {
                up = Some(t);
                break;
            }
        }
        up.expect("the knocked one gets up again");
        let lay = (r.tick - down_since) as f32 / TICK_HZ as f32;
        assert!(lay >= TUMBLE_KNOCK_DOWN && lay < TUMBLE_KNOCK_DOWN + 2.5, "down for the stock time and then up: {lay:.2} s");
        assert!((r.physics.bodies[r.players[&2].body].rotation() * Vector::Y).y > 0.999, "upright again");
        assert!(r.envelope_trips == [0; 2], "an impact is not a breach of the envelope");
    }
    #[test]
    fn a_tumble_at_a_walk_does_not_knock_anybody_down() {
        let mut r = room(5.);
        let mut seq = run_at(&mut r, false, 0.9);
        let mut closest = f32::MAX;
        for _ in 0..crate::ticks(2.) {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            closest = closest.min(apart(&r));
            assert!(r.players[&2].tumble.is_none(), "knocked down by a body at a walk");
        }
        assert!(closest < 0.6, "the body did reach the stander: {closest:.2} m between their middles");
        assert!(r.tumble_hits.is_empty());
    }
    #[test]
    fn a_body_knocks_nobody_for_half_a_second_after_an_impact_and_never_its_own_player() {
        let mut r = room(8.);
        r.join(3, "third".into()).unwrap();
        let mut seq = run_at(&mut r, true, 1.3);
        for _ in 0..30 {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default()), (3, Input::default())]);
            if r.players[&2].tumble.is_some() {
                break;
            }
        }
        assert!(r.players[&2].tumble.is_some() && r.players[&1].hurt_pause > 0.);
        // Thrown at the third player within the half second: nothing; once it is over, they are knocked down.
        let shove = |r: &mut Room| {
            let target = at(r, 3);
            let rb = &mut r.physics.bodies[r.players[&1].body];
            rb.set_translation(target - Vector::new(0., 0.5, 0.6), true);
            rb.set_linvel(Vector::new(0., 0., 4.), true);
            r.players.get_mut(&1).unwrap().freeze = None;
        };
        while r.players[&1].hurt_pause > 2. / TICK_HZ as f32 {
            shove(&mut r);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default()), (3, Input::default())]);
            assert!(r.players[&3].tumble.is_none(), "knocked down within the pause");
        }
        for _ in 0..8 {
            shove(&mut r);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default()), (3, Input::default())]);
        }
        assert!(r.players[&3].tumble.is_some(), "knocked down once the pause is over");
        assert!(r.tumble_hits.iter().all(|h| h.by != h.hit) && r.players[&1].knocked.is_none(), "never by oneself");
    }
    #[test]
    fn a_seated_riding_or_flying_player_is_not_knocked_down() {
        let mut r = room(8.);
        let mut seq = 0;
        // Player 2 on the first outdoor seat; the body thrown at it at a sprint's speed.
        let seat = MAP_SEATS;
        let spot = r.map.point(r.map.seats[seat].position);
        let body2 = r.players[&2].body;
        r.physics.bodies[body2].set_translation(spot + Vector::Y * 1.0, true);
        r.action(2, Action::Sit { seat }).unwrap();
        tick(&mut r, &mut seq, &[(1, Input { tumble: true, ..Default::default() }), (2, Input::default())]);
        assert!(r.players[&1].tumble.is_some() && r.players[&2].seat == Some(seat));
        for _ in 0..20 {
            let target = at(&r, 2);
            let rb = &mut r.physics.bodies[r.players[&1].body];
            rb.set_translation(target - Vector::new(0., 0.9, 0.6), true);
            rb.set_linvel(Vector::new(0., 0., 4.), true);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            assert!(r.players[&2].tumble.is_none() && r.players[&2].seat == Some(seat), "a seated player knocked off the seat");
        }
        assert!(r.tumble_hits.is_empty());
        // Nor is one flying the camera.
        r.action(2, Action::Stand).unwrap();
        r.players.get_mut(&2).unwrap().role.flying = true;
        for _ in 0..10 {
            let target = at(&r, 2);
            let rb = &mut r.physics.bodies[r.players[&1].body];
            rb.set_translation(target - Vector::new(0., 0.5, 0.6), true);
            rb.set_linvel(Vector::new(0., 0., 4.), true);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            assert!(r.players[&2].tumble.is_none(), "a flying operator knocked down");
        }
        assert!(r.tumble_hits.is_empty());
        // Nor is one riding the express (in a berth).
        r.players.get_mut(&2).unwrap().role.flying = false;
        r.activities.berths[0] = 2;
        for _ in 0..10 {
            let target = at(&r, 2);
            let rb = &mut r.physics.bodies[r.players[&1].body];
            rb.set_translation(target - Vector::new(0., 0.5, 0.6), true);
            rb.set_linvel(Vector::new(0., 0., 4.), true);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            assert!(r.players[&2].tumble.is_none(), "a rider knocked down");
        }
        assert!(r.tumble_hits.is_empty());
        // On their feet again, the same body knocks them down: the cases above were spared, not missed.
        r.activities.berths[0] = 0;
        for _ in 0..10 {
            let target = at(&r, 2);
            let rb = &mut r.physics.bodies[r.players[&1].body];
            rb.set_translation(target - Vector::new(0., 0.5, 0.6), true);
            rb.set_linvel(Vector::new(0., 0., 4.), true);
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
        }
        assert!(!r.tumble_hits.is_empty(), "the body thrown at a standing player knocks them");
    }
    #[test]
    fn a_body_lying_still_turns_to_look_the_way_its_player_looks() {
        let mut r = room(30.);
        let mut seq = run_at(&mut r, true, 20.);
        // A quarter turn to the right, looking a little down.
        let look = Input { yaw: 90., pitch: 10., ..Default::default() };
        for _ in 0..(8 * TICK_HZ) {
            tick(&mut r, &mut seq, &[(1, look.clone()), (2, Input::default())]);
        }
        let turn = *r.physics.bodies[r.players[&1].body].rotation();
        let (up, forward) = (turn * Vector::Y, turn * Vector::Z);
        assert!(r.players[&1].tumble.is_some(), "still down");
        assert!(up.y > 0.9 && forward.x > 0.9, "after lying still it faces the way its player looks: up {up:?}, forward {forward:?}");
    }
    #[test]
    fn how_a_body_that_is_down_is_turned_goes_out_five_times_a_second() {
        let mut r = room(30.);
        let mut seq = run_at(&mut r, true, 20.);
        let (revision, tick0) = (r.revision, r.tick);
        let mut turns = Vec::new();
        for _ in 0..crate::ticks(0.5) {
            tick(&mut r, &mut seq, &[(1, Input::default()), (2, Input::default())]);
            let s = r.snapshot();
            let me = &s["players"][0];
            assert!(me["spin"].as_array().is_some_and(|q| q.len() == 4) && me["whirl"].as_array().is_some_and(|w| w.len() == 3), "spin and whirl while down: {me}");
            turns.push(me["spin"].clone());
        }
        assert!(turns.windows(2).filter(|w| w[0] != w[1]).count() > 10, "the body turns as it rolls");
        assert!(r.revision - revision >= (r.tick - tick0) / crate::ticks(0.2), "a new revision at least five times a second while it rolls: {} in {} ticks", r.revision - revision, r.tick - tick0);
        assert!(r.snapshot()["players"][1]["spin"].is_null() && r.snapshot()["players"][1]["whirl"].is_null(), "nothing for one on their feet");
    }
}
