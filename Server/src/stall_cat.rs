// Shared travel and interactions use ticks with the accepted pauses removed.
include!("stall_cat_motion.rs");
include!("stall_cat_mood.rs");

#[derive(Default, Serialize)]
struct StallCat {
    actor: i32,
    until: u64,
    delay: u64,
    playing: bool,
    feeding: bool,
    familiar: bool,
    house: i64,
    stay: CatStay,
    roam: Option<CatPath>,
    temper: [i8; 4],
    #[serde(skip)]
    memory: CatMemory,
}

#[derive(Deserialize)]
struct CatStop {
    at: [f32; 3],
    yaw: f32,
    hold: f64,
    travel: f64,
}

fn cat_stops() -> &'static [CatStop] {
    static ROUTE: std::sync::OnceLock<Vec<CatStop>> = std::sync::OnceLock::new();
    ROUTE.get_or_init(|| serde_json::from_slice(include_bytes!("../../Mod/Grounds/StallCat.json")).unwrap())
}
impl StallCat {
    const PET: u64 = crate::ticks(2.4);

    const PLAY: u64 = crate::ticks(4.2);

    // Match StallCatRoute.Sample. A hop and the shopkeeper's aisle are out of reach.
    fn reachable(&self, tick: u64, play: bool) -> Option<Vector> {
        let time = self.now(tick);
        if let Some(path) = self.roam {
            if play && !path.playable(time) || path.act == CatAct::Hop && time < path.end() {
                return None;
            }
            return Some(path.sample(time).0 + Vector::Y * 0.016);
        }
        let stay = self.stay;
        let age = time.saturating_sub(stay.start);
        let at = Vector::from_array(cat_stops()[stay.at].at);
        if at.z > 0.0 {
            return None;
        }
        // Keep the lure out of the displays and leave room for the cat to land and turn.
        if play && (age < crate::ticks(1.) || age + crate::ticks(1.) > stay.hold || (at.y > 0.7 && at.x != 0.)) {
            return None;
        }
        if age < stay.hold {
            return Some(at);
        }
        let next = Vector::from_array(cat_stops()[stay.next].at);
        if at.y != next.y {
            return None;
        }
        let u = ((age - stay.hold) as f32 / stay.travel as f32).min(1.);
        let ramp = u.min(1.0 - u);
        let d = if ramp < 0.15 { ramp * ramp / 0.30 } else { ramp - 0.075 } / 0.85;
        Some(at.lerp(next, if u < 0.5 { d } else { 1.0 - d }))
    }
}

enum CatVisit { Pet, Play, Feed }

impl Room {
    fn visit_cat(&mut self, actor: i32, visit: CatVisit) -> Result<()> {
        let play = matches!(visit, CatVisit::Play);
        let feeding = matches!(visit, CatVisit::Feed);
        let stall = self.map.stall.as_ref().ok_or("no_stall")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.role.flying || p.seat.is_some() || p.tumble.is_some() || p.grab.is_some() || self.festive.hand_busy(actor, self.tick) {
            return Err("cannot_use".into());
        }
        let cat = &mut self.festive.cat;
        // A simultaneous stroke is a no-op. Always let the walk advance between pauses.
        if cat.until != 0 && self.tick < cat.until + crate::ticks(1.) {
            return Ok(());
        }
        let at = cat.reachable(self.tick, play).ok_or("out_of_reach")?;
        let counter = self.map.point(stall.counter);
        let mut centre = self.map.point(stall.stock);
        centre.y = counter.y;
        let front = (counter - centre).normalize_or_zero();
        let target = centre + front.cross(Vector::Y) * at.x - front * at.z + Vector::Y * (at.y - 0.68);
        if self.physics.bodies[p.body].translation().distance(target) > 1.85 {
            return Err("out_of_reach".into());
        }
        if feeding {
            let bag = self.festive.bags.get_mut(&actor).ok_or("no_item")?;
            bag.treats = bag.treats.checked_sub(1).ok_or("no_item")?;
        }
        cat.memory.bat_at = None;
        let mood = &mut cat.memory.mood;
        let fondness = match visit {
            CatVisit::Pet => {
                mood.warm(0.12);
                0.15
            }
            CatVisit::Play => {
                mood.warm(0.1);
                mood.play *= 0.55;
                mood.energy = (mood.energy - 0.08).max(0.);
                0.15
            }
            CatVisit::Feed => {
                mood.warm(0.3);
                mood.energy = (mood.energy + 0.05).min(1.);
                0.45
            }
        };
        cat.memory.befriend(actor, fondness);
        cat.temper = cat.memory.mood.temper();
        let duration = if play { StallCat::PLAY } else { StallCat::PET };
        cat.familiar = feeding || cat.actor == actor && cat.until > 0 && self.tick < cat.until + crate::ticks(120.);
        cat.memory.friend = actor;
        cat.memory.bored = self.tick - cat.delay + crate::ticks(10.);
        // A guest just invited us to play. Leave a few real steps after
        // the interaction before turning back towards the counter.
        if cat.roam.is_some_and(|p| p.mode != CatIntent::Home) {
            let stay = crate::ticks(if play { 9. } else { 5. });
            cat.memory.home = cat.memory.home.max(self.tick - cat.delay + stay);
        }
        cat.actor = actor;
        cat.playing = play;
        cat.feeding = feeding;
        cat.until = self.tick + duration;
        cat.delay += duration;
        self.revision += 1;
        Ok(())
    }
}

#[cfg(test)]
mod stall_cat_tests {
    use super::*;

    #[test]
    fn play_requires_space_and_free_hands_and_shares_one_clock_with_pet() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("play".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "Guest".into()).unwrap();
        r.join(2, "Other".into()).unwrap();
        let action = |mode| serde_json::from_value(json!({"action":"festive_use","kind":0,"mode":mode})).unwrap();
        r.tick = crate::ticks(2.);
        assert_eq!(r.action(1, action("cat_play")).unwrap_err(), "out_of_reach");
        let near = r.map.point([19., 0.8, -23.1]);
        for actor in [1, 2] {
            let body = r.players[&actor].body;
            r.physics.bodies[body].set_translation(near, true);
        }
        let cat = &r.festive.cat;
        for t in [0.4, 9.9, 10.2] {
            assert!(cat.reachable(crate::ticks(t), true).is_none());
        }
        assert!(cat.reachable(crate::ticks(2.), true).is_some());
        for (at, next, open) in [
            (CAT_COUNTER, CAT_ROOM, true), (CAT_COUNTER_BACK, CAT_GATE, true), (CAT_GATE, CAT_APRON, true),
            (CAT_ROOM, CAT_TILL, false), (CAT_TILL, CAT_ROOM, false), (CAT_SHELF, CAT_BELL, false), (CAT_BELL, CAT_BLANKET, false),
        ] {
            let stay = CatStay { at, next, hold: crate::ticks(5.), travel: cat_leg(at, next).unwrap(), ..Default::default() };
            let cat = StallCat { stay, ..Default::default() };
            assert_eq!(cat.reachable(crate::ticks(2.), true).is_some(), open, "{stay:?}");
        }
        r.festive.bags.entry(1).or_default().held = Some(0);
        assert_eq!(r.action(1, action("cat_play")).unwrap_err(), "cannot_use");
        r.festive.bags.remove(&1);
        r.action(1, action("cat_play")).unwrap();
        let state = r.festive_snapshot();
        assert_eq!(state["cat"]["playing"], true);
        assert_eq!(state["cat"]["familiar"], false);
        assert_eq!(state["cat"]["until"], crate::ticks(6.2));
        assert_eq!(state["cat"]["delay"], StallCat::PLAY);
        r.action(2, action("pet")).unwrap();
        assert_eq!(state, r.festive_snapshot());
        r.tick = crate::ticks(7.3);
        r.action(1, action("pet")).unwrap();
        assert!(!r.festive.cat.playing && r.festive.cat.familiar);
        r.tick = crate::ticks(11.);
        r.action(2, action("pet")).unwrap();
        assert!(!r.festive.cat.familiar);
    }

    #[test]
    fn strokes_pause_the_room_clock_once_and_leave_stock_and_tokens_alone() {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("cat".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "Guest".into()).unwrap();
        r.join(2, "Guest2".into()).unwrap();
        let pet = || serde_json::from_value(json!({"action":"festive_use","kind":0,"mode":"pet"})).unwrap();
        assert_eq!(r.action(1, pet()).unwrap_err(), "out_of_reach");
        let near = r.map.point([19., 0.8, -23.1]);
        for actor in [1, 2] {
            let body = r.players[&actor].body;
            r.physics.bodies[body].set_translation(near, true);
        }
        r.tick = crate::ticks(2.);
        let before = r.festive_snapshot();
        let revision = r.revision;
        r.action(1, pet()).unwrap();
        r.action(2, pet()).unwrap();
        let mut after = r.festive_snapshot();
        assert_eq!(after["cat"]["actor"], 1);
        assert_eq!(after["cat"]["until"], crate::ticks(4.4));
        assert_eq!(r.revision, revision + 1);
        assert_eq!(r.tokens(1), 3);
        after["cat"] = before["cat"].clone();
        assert_eq!(after, before);
        r.tick = crate::ticks(12.6); // 10.2 s on the route, mid-hop
        assert_eq!(r.action(1, pet()).unwrap_err(), "out_of_reach");
        r.festive.cat.stay = CatStay {
            at: CAT_COUNTER, next: CAT_SHELF, start: crate::ticks(9.), hold: crate::ticks(3.),
            travel: cat_leg(CAT_COUNTER, CAT_SHELF).unwrap(), ..Default::default()
        };
        r.tick = crate::ticks(15.45); // walking along the counter
        let stop = r.festive.cat.reachable(r.tick, false);
        assert!(stop.is_some_and(|p| (p.x + 0.65).abs() < 0.02), "{stop:?}");
        r.action(2, pet()).unwrap();
        assert_eq!(r.festive.cat.reachable(r.tick + 50, false), stop);
        assert_eq!(r.festive.cat.reachable(r.tick + StallCat::PET, false), stop);
        assert_ne!(r.festive.cat.reachable(r.tick + StallCat::PET + 10, false), stop);
        assert_eq!(r.festive_snapshot()["cat"]["actor"], 2);
    }
}

#[cfg(test)]
mod stall_cat_tests_motion {
    use super::*;
    use CatIntent::*;

    fn room() -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("kitten".into(), map, 17).unwrap();
        r.open = true;
        r.join(1, "Guest".into()).unwrap();
        r
    }

    #[test]
    fn quiet_visitors_can_watch_a_nap_but_a_rush_wakes_the_cat() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let body = r.players[&1].body;
        let bed = frame.centre - frame.right * 1.9 - frame.forward * 0.88;
        r.physics.bodies[body].set_translation(bed - frame.forward * 1.5 + Vector::Y * 0.8, true);
        for speed in [0., -2., 0.6, 2.] {
            r.tick += crate::ticks(1.6);
            r.physics.bodies[body].set_linvel(frame.forward * speed, true);
            r.step_stall_cat();
            if speed < 1.6 {
                assert_eq!(r.festive.cat.stay.hold, crate::ticks(10.));
            } else {
                assert_eq!(r.festive.cat.stay.hold - r.tick, crate::ticks(1.88));
                assert_eq!(r.tick as i64 - r.festive.cat.house, crate::ticks(8.12) as i64);
            }
        }
    }

    #[test]
    fn a_runner_gets_room_but_a_passerby_does_not_interrupt() {
        let at = cat_point(0., -3.2);
        let mut cat = StallCat::default();
        cat.roam = Some(CatPath::new(Rest, 0, at, 0., at, 0., false, &[]));
        cat.memory.home = crate::ticks(60.);
        let guest = CatVisitor { id: 1, at: at - Vector::Z * 1.8, velocity: Vector::Z * 3., right: Vector::X, treats: false, idle: false };
        let block = CatObstacle { at: at + Vector::X * 0.86, radius: 0.46, velocity: Vector::ZERO };
        let path = cat.decide(1, Some(guest), None, &[block]).unwrap();
        assert_eq!(path.mode, Explore);
        assert!(path.to[0] < -0.75 && cat_clear(at, cat_flat(path.to)));
        cat.roam = Some(path);
        assert!(cat.decide(2, Some(guest), None, &[]).is_none());
        cat.memory.startled_until = 0;
        let cross = CatVisitor { velocity: Vector::X * 3., ..guest };
        assert!(!cat.decide(3, Some(cross), None, &[]).is_some_and(|p| p.mode == Explore));
    }

    #[test]
    fn waiting_at_the_counter_keeps_the_cat_in_reach() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let actor = r.players[&1].body;
        let front = frame.centre - frame.forward * 1.88 + Vector::Y * 0.8;
        r.physics.bodies[actor].set_translation(front, true);
        let hold = crate::ticks(6.);
        r.festive.cat.stay = CatStay {
            prev: 2, at: CAT_COUNTER, next: CAT_ROOM, act: CatAct::Wash, hold,
            travel: cat_leg(CAT_COUNTER, CAT_ROOM).unwrap(), ..Default::default()
        };
        r.tick = crate::ticks(4.);
        let before = r.festive.cat.reachable(r.tick, false).unwrap();
        r.step_stall_cat();
        let stay = r.festive.cat.stay;
        assert!(stay.hold > hold + crate::ticks(3.) && stay.act == CatAct::Greet);
        assert_eq!((stay.start, stay.made), (0, r.tick));
        r.tick += crate::ticks(2.5);
        assert_eq!(r.festive.cat.reachable(r.tick, true), Some(before));
        // Nobody can hold it there all night.
        for _ in 0..crate::ticks(60.) {
            r.tick += 1;
            r.step_stall_cat();
        }
        assert_ne!(r.festive.cat.stay.start, 0);
    }

    #[test]
    fn turning_to_watch_a_cat_does_not_restart_its_approach() {
        let start = cat_point(-1.93, -1.97);
        let mut cat = StallCat::default();
        cat.roam = Some(CatPath::new(Sniff, 0, start, 125., start, 0., false, &[]));
        cat.memory.home = crate::ticks(60.);
        for i in 1..=16 {
            let guest = CatVisitor {
                id: 1,
                at: cat_point(-1.93, -2.47),
                velocity: Vector::ZERO,
                right: cat_point(0.9925, if i % 2 == 0 { 0.122 } else { -0.122 }),
                treats: false,
                idle: false,
            };
            if let Some(plan) = cat.decide(i * crate::ticks(0.38), Some(guest), None, &[]) {
                if plan.mode == Rub {
                    return;
                }
                cat.roam = Some(plan);
            }
        }
        panic!("pass never reached the player's boot");
    }

    #[test]
    fn scent_walk_keeps_its_tangent_and_respects_both_sides_of_the_path() {
        let a = cat_point(-1., -3.25);
        let b = cat_point(1., -3.25);
        for side in [-1f32, 1.] {
            let yaw = 90. + (side * 0.6).atan().to_degrees();
            let walk = |obstacles: &[CatObstacle]| CatPath::new(Explore, 0, a, yaw, b, 2. / 3., false, obstacles);
            let mut path = walk(&[]);
            assert_eq!(path.turn, 0);
            path.scent = 0.5;
            path.span += crate::ticks(0.56);
            assert_eq!(path.end(), crate::ticks(4.));
            let (mid, heading) = path.sample(crate::ticks(2.));
            assert!(mid.distance(cat_point(0., -3.25 - side * 0.3)) < 0.0001);
            assert!((heading - 90.).abs() < 0.01);
            assert!(path.sample(path.end()).0.distance(b) < 0.0001);
            for tick in 1..path.end() {
                let delta = path.sample(tick + 1).0 - path.sample(tick - 1).0;
                assert!(delta.x > 0.);
                assert!((delta.x.atan2(delta.z).to_degrees() - path.sample(tick).1).abs() < 0.1);
                if tick == crate::ticks(2.) {
                    assert!((0.25..0.28).contains(&(delta.length() * TICK_HZ as f32 * 0.5)));
                }
            }
            // The chord clears both boots, but the curve would clip one.
            let boot = |sign| CatObstacle { at: cat_point(0., -3.25 - sign * 0.5), radius: 0.465, velocity: Vector::ZERO };
            assert!(walk(&[boot(side)]).bend * side < 0.);
            assert_eq!(walk(&[boot(side), boot(-side)]).bend, 0.);
        }
    }

    #[test]
    fn open_ground_can_extend_a_stroll_without_braking_or_pivoting() {
        let mut cat = StallCat::default();
        let first = CatPath::new(Explore, 0, cat_point(-2., -3.45), 90., cat_point(0., -3.45), 0.7, false, &[]);
        cat.memory.home = crate::ticks(50.);
        cat.memory.destination = Some(first.to);
        cat.roam = Some(first);
        let time = first.end() - crate::ticks(0.32);
        let next = cat.decide(time, None, None, &[]).unwrap();
        assert!(next.rolling && next.turn == 0 && next.bend.abs() > 0.3);
        let (at, yaw) = first.sample(time);
        assert_eq!(next.sample(time).0, at);
        assert!((next.sample(time + 1).1 - yaw).abs() < 1.);
        let incoming = at - first.sample(time - 1).0;
        let outgoing = next.sample(time + 1).0 - at;
        assert!(incoming.distance(outgoing) < 0.0005);
        cat.roam = Some(next);
        assert!(cat.decide(next.end() - crate::ticks(0.32), None, None, &[]).is_none());
    }

    #[test]
    fn clear_corner_steers_into_the_next_leg_without_a_stop() {
        let mut cat = StallCat::default();
        let first = CatPath::new(Explore, 0, cat_point(0.23, -3.35), 154., cat_point(3., -2.47), 0.76, false, &[]);
        cat.memory.home = crate::ticks(50.);
        cat.memory.destination = Some([3.3, 0.59]);
        cat.roam = Some(first);
        let time = first.end() - crate::ticks(0.32);
        let next = cat.decide(time, None, None, &[]).unwrap();
        assert!(next.rolling && next.turn == 0);
        assert_eq!(Some(next.to), cat.memory.destination);
        for tick in time..=next.end() {
            assert!(cat_safe(next.sample(tick).0));
        }
    }

    #[test]
    fn cat_poses_with_guests_until_the_last_one_leaves() {
        let mut r = room();
        r.join(2, "Friend".into()).unwrap();
        let frame = CatFrame::for_room(&r).unwrap();
        let centre = r.map.point(photobooth::CENTRE.to_array());
        let rug = frame.ground(centre);
        let first = r.players[&1].body;
        let second = r.players[&2].body;
        let guest = centre + Vector::Y * 0.85;
        let away = guest + Vector::Z * 8.;
        r.physics.bodies[first].set_translation(guest, true);
        r.physics.bodies[second].set_translation(away, true);
        let trace = std::env::var_os("CABARET_CAT_TRACE").is_some();
        let mut last = None;
        let mut pose = None;
        let mut returned = false;
        for tick in 1..crate::ticks(110.) {
            r.tick = tick;
            if tick == crate::ticks(16.) {
                r.physics.bodies[second].set_translation(guest - Vector::X * 0.91, true);
            }
            if tick == crate::ticks(19.) {
                r.physics.bodies[first].set_translation(away, true);
            }
            if tick == crate::ticks(23.) {
                r.physics.bodies[second].set_translation(away, true);
            }
            r.step_stall_cat();
            let Some(path) = r.festive.cat.roam else {
                if last.is_some() {
                    returned = true;
                    break;
                }
                continue;
            };
            if trace && path.start == tick {
                println!("portrait {}", serde_json::to_string(&path).unwrap());
            }
            let (at, yaw) = path.sample(tick);
            if let Some(previous) = last {
                assert!(at.distance(previous) < 0.04, "jump on tick {tick}");
            }
            last = Some(at);
            assert!(cat_safe(at) || (at.x <= rug.x && (at.z - rug.z).abs() <= 1.3));
            if (crate::ticks(14.)..crate::ticks(23.)).contains(&tick) {
                assert_eq!(path.mode, Rest);
                assert_eq!(path.start, *pose.get_or_insert(path.start));
                let world = frame.centre + frame.right * at.x + frame.forward * at.z;
                assert!(photobooth::on_rug(world - Vector::from_array(r.map.origin) + Vector::Y * 0.22));
                assert!(cat_angle(yaw + 90.).abs() < 0.01);
            }
            if tick >= crate::ticks(27.) {
                assert!(cat_safe(at));
            }
        }
        assert!(pose.is_some() && returned);
    }

    #[test]
    fn booth_ignores_hidden_visitors_and_keeps_a_clear_path_to_the_rug() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let centre = r.map.point(photobooth::CENTRE.to_array());
        let rug = frame.ground(centre);
        let body = r.players[&1].body;
        let guest = centre + Vector::new(0.91, 0.85, 0.62);
        r.physics.bodies[body].set_translation(guest, true);
        r.players.get_mut(&1).unwrap().role.hidden = true;
        for tick in 1..crate::ticks(30.) {
            if tick == crate::ticks(13.) {
                r.players.get_mut(&1).unwrap().role.hidden = false;
            }
            if tick == crate::ticks(23.) {
                // Walk onto the cat's place, then make the original spot
                // available again. The cat should settle at the new one.
                r.physics.bodies[body].set_translation(guest - Vector::X * 1.82, true);
            }
            if tick == crate::ticks(27.) {
                r.physics.bodies[body].set_translation(centre + Vector::Y * 0.85, true);
            }
            r.tick = tick;
            r.step_stall_cat();
            if tick >= crate::ticks(22.) {
                assert!(r.festive.cat.roam.is_some());
            }
            if let Some(path) = r.festive.cat.roam {
                let (at, _) = path.sample(tick);
                if tick < crate::ticks(13.) {
                    assert!(cat_safe(at) && cat_safe(cat_flat(path.to)));
                }
                if tick < crate::ticks(23.) {
                    assert!(at.distance(frame.ground(guest)) >= 0.464);
                }
                if (crate::ticks(22.)..crate::ticks(23.)).contains(&tick) {
                    assert_eq!(path.mode, Rest);
                    assert!(at.x > rug.x - 0.85 && at.z < rug.z);
                }
                if tick >= crate::ticks(26.) {
                    assert_eq!(path.mode, Rest);
                    assert!(at.x > rug.x - 0.85 && at.z > rug.z);
                }
            }
        }
    }

    #[test]
    fn roaming_uses_clear_sides_and_returns_to_the_shop() {
        let trace = std::env::var_os("CABARET_CAT_TRACE").is_some();
        let mut r = room();
        let mut entries = 0;
        let mut outside = false;
        let mut regions = 0;
        for tick in 1..crate::ticks(400.) {
            r.tick = tick;
            r.step_stall_cat();
            if let Some(path) = r.festive.cat.roam {
                if trace && path.start == tick {
                    println!("walk {}", serde_json::to_string(&path).unwrap());
                }
                let (at, _) = path.sample(tick);
                assert!(cat_safe(at), "{path:?} crossed a stall fixture");
                assert!(cat_clear(cat_flat(path.from), cat_flat(path.to)));
                if !outside {
                    entries += 1;
                }
                outside = true;
                if at.z > 2.2 {
                    regions |= 1;
                }
                if at.x.abs() > 2.8 {
                    regions |= 2;
                }
                if at.z < -3. {
                    regions |= 4;
                }
            } else {
                outside = false;
            }
        }
        assert!(entries >= 3);
        assert_eq!(regions, 7);
    }

    #[test]
    fn occupied_counter_approach_waits_then_resumes_without_spinning() {
        let from = cat_point(0.219, -2.196);
        let gate = cat_point(-0.04, -2.28);
        let boot = [CatObstacle { at: cat_point(-0.41, -2.20), radius: 0.465, velocity: Vector::ZERO }];
        let mut cat = StallCat::default();
        cat.roam = Some(CatPath::new(Home, 0, from, 90., from, 0., false, &[]));
        for t in 2..12 {
            assert!(cat.decide(crate::ticks(t as f64), None, None, &boot).is_none());
            assert!(cat.roam.is_some());
        }
        let home = cat.decide(crate::ticks(12.), None, None, &[]).unwrap();
        assert_eq!(home.mode, Home);
        assert_eq!(home.to, cat_pair(gate));
        cat.roam = Some(home);
        assert!(cat.decide(home.end(), None, None, &[]).is_none());
        assert!(cat.roam.is_none());
    }

    #[test]
    fn a_chase_goes_around_a_guest_between_the_cat_and_the_ball() {
        let start = cat_point(-0.51, -2.95);
        let destination = cat_point(1.33, -3.62);
        let leg = CatObstacle { at: cat_point(-0.04, -3.07), radius: 0.465, velocity: Vector::ZERO };
        let obstacles = [leg];
        let mut cat = start;
        for _ in 0..6 {
            let next = cat_around(cat, destination, &obstacles);
            assert!(cat_clear(cat, next));
            assert!(cat_gap(cat, next, obstacles[0].at) >= 0.464);
            cat = next;
            if cat == destination {
                break;
            }
        }
        assert_eq!(cat, destination);
        // A guest who steps onto the path cannot trap the cat inside the exclusion radius.
        assert_eq!(cat_around(cat_point(-0.16, -3.07), start, &obstacles), start);
    }

    #[test]
    fn follow_rub_then_intercept_a_loose_ball_and_let_it_go() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let world = |at: Vector| frame.centre + frame.right * at.x + frame.forward * at.z + Vector::Y * at.y;
        let actor = r.players[&1].body;
        let index = r.snow.lumps[0].prop;
        let body = r.props[index].body;
        r.physics.bodies[body].set_body_type(RigidBodyType::Dynamic, true);
        r.festive.cat.stay = CatStay {
            prev: 0, at: CAT_APRON, next: CAT_GATE, act: CatAct::Sniff, start: crate::ticks(10.56),
            hold: crate::ticks(2.4), ..Default::default()
        };
        let mut seen = 0;
        let mut previous = None;
        let trace = std::env::var_os("CABARET_CAT_TRACE").is_some();
        for i in 0..880 {
            let t = i as f32 / TICK_HZ as f32;
            r.tick = crate::ticks(11.54) + i;
            let guest = Vector::new(-1.34 + (t - 4.8).clamp(0., 2.7) * 0.89, 0.8, -3.07);
            let velocity = if (4.8..7.5).contains(&t) { 0.89 } else { 0. };
            r.physics.bodies[actor].set_translation(world(guest), true);
            r.physics.bodies[actor].set_linvel(frame.right * velocity, true);
            let ball = Vector::new(1.58 - (t - 9.7).clamp(0., 3.) * 1.29, 0.1, -4.11);
            r.snow.lumps[0].state = if (9.7..15.7).contains(&t) { LumpState::Loose } else { LumpState::Stock };
            r.snow.lumps[0].radius = 0.1;
            r.physics.bodies[body].set_translation(world(ball), true);
            r.physics.bodies[body].set_linvel(frame.right * if t < 12.7 { -1.29 } else { 0. }, true);
            r.step_stall_cat();
            let path = r.festive.cat.roam.unwrap();
            let (at, _) = path.sample(r.tick);
            if let Some(last) = previous {
                assert!(at.distance(last) < 0.041, "teleport on tick {i}");
            }
            previous = Some(at);
            if path.mode == Follow && velocity > 0. {
                seen |= 1;
            }
            if path.mode == Rub && (0.396..0.406).contains(&at.distance(cat_point(guest.x, guest.z))) {
                seen |= 2;
            }
            if path.mode == Chase {
                seen |= 4;
                assert!(t >= 9.7);
                assert!(cat_gap(cat_flat(path.from), cat_flat(path.to), cat_point(guest.x, guest.z)) > 0.4);
            }
            if path.mode == Pounce {
                seen |= 8;
                assert!(t >= 12.7, "the ball is still rolling");
                assert!((0.35..0.43).contains(&at.distance(cat_point(ball.x, ball.z))));
            }
            if trace {
                eprintln!(
                    "CAT_TRACE {}",
                    json!({"tick":r.tick,"cat":&r.festive.cat,"guest":cat_pair(guest),"ball":cat_pair(ball),"show":(9.7..15.7).contains(&t)})
                );
            }
        }
        assert_eq!(seen, 15);
        assert_eq!(r.tokens(1), 3);
    }

    #[test]
    fn running_after_a_guest_slows_down_before_it_stops() {
        for halt in 0..24 {
            let mut r = room();
            let frame = CatFrame::for_room(&r).unwrap();
            let actor = r.players[&1].body;
            let at = cat_point(-3., -4.);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(60.);
            r.festive.cat.memory.rub_after = u64::MAX;
            r.festive.cat.memory.seed = halt;
            r.festive.cat.roam = Some(CatPath::new(Explore, r.tick - 60, at, 90., at, 0., false, &[]));
            let begun = r.tick;
            let (mut before, mut last, mut fastest) = (0., at, 0f32);
            for _ in 0..crate::ticks(6.) {
                r.tick += 1;
                let t = (r.tick - begun) as f32 / TICK_HZ as f32;
                let walked = 1.7 * t.min(1.2 + 0.06 * halt as f32);
                let guest = cat_point(-1.7 + walked, -4.2);
                r.physics.bodies[actor].set_translation(frame.centre + frame.right * guest.x + frame.forward * guest.z + Vector::Y * 0.8, true);
                let pace = if t < 1.2 + 0.06 * halt as f32 { 1.7 } else { 0. };
                r.physics.bodies[actor].set_linvel(frame.right * pace, true);
                r.step_stall_cat();
                let path = r.festive.cat.roam.unwrap();
                let (now, _) = path.sample(r.tick);
                let speed = now.distance(last) * TICK_HZ as f32;
                assert!(speed > 0.05 || before < 0.3, "from {before} to {speed} m/s in one tick, {t} s after a halt at {halt}: {path:?}");
                (before, last, fastest) = (speed, now, fastest.max(speed));
            }
            assert!(fastest > 1.2, "never ran, {fastest} m/s");
            assert!(matches!(r.festive.cat.roam.unwrap().mode, Rest | Sniff | Explore), "{:?}", r.festive.cat.roam);
        }
    }

    #[test]
    fn a_running_cat_does_not_freeze_to_turn_or_stop() {
        let (mut plans, mut frozen, mut worst) = (0, 0, 0f32);
        for take in 0..12u32 {
            let mut r = room();
            let frame = CatFrame::for_room(&r).unwrap();
            let actor = r.players[&1].body;
            let mut seed = 7919 * (take + 1);
            let mut pick = || {
                seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
                (seed >> 8) as f32 / 16777216.
            };
            let mut spot = cat_point(2., -4.);
            let (mut goal, mut pace) = (spot, 0.);
            let (mut old, mut before): (Option<CatPath>, f32) = (None, 0.);
            for tick in 1..crate::ticks(180.) {
                r.tick = tick;
                if spot.distance(goal) < 0.05 && pick() < 0.01 {
                    goal = cat_point(pick() * 7. - 3.5, -2.9 - 2.5 * pick());
                    pace = [0.8, 1.7, 1.7, 2.6][(pick() * 4.) as usize];
                }
                let velocity = if spot.distance(goal) > 0.05 { (goal - spot).normalize() * pace } else { Vector::ZERO };
                spot += velocity / TICK_HZ as f32;
                let world = |v: Vector| frame.right * v.x + frame.forward * v.z;
                r.physics.bodies[actor].set_translation(frame.centre + world(spot) + Vector::Y * 0.8, true);
                r.physics.bodies[actor].set_linvel(world(velocity), true);
                r.step_stall_cat();
                let path = r.festive.cat.roam;
                if let Some((_, p)) = old.zip(path).filter(|(o, p)| o.start != p.start) {
                    plans += 1;
                    // Stopping short of a boot, or bolting, may be sudden.
                    if before > 0.3 && (p.turn > 0 || p.from == p.to) && r.festive.cat.memory.startled_until <= tick
                        && cat_flat(p.from).distance(spot) > 0.55
                    {
                        frozen += 1;
                        worst = worst.max(before);
                    }
                }
                before = path.map_or(0., |p| p.sample(tick).0.distance(p.sample(tick - 1).0) * TICK_HZ as f32);
                old = path;
            }
        }
        assert!(plans > 1500 && frozen == 0, "{frozen} of {plans} plans froze the cat, from up to {worst} m/s");
    }

    // Moves the first guest at `velocity`, in stall coordinates, for one tick.
    fn stride(r: &mut Room, spot: &mut Vector, velocity: Vector) {
        let frame = CatFrame::for_room(r).unwrap();
        let world = |v: Vector| frame.right * v.x + frame.forward * v.z;
        *spot += velocity / TICK_HZ as f32;
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(frame.centre + world(*spot) + Vector::Y * 0.8, true);
        r.physics.bodies[body].set_linvel(world(velocity), true);
        r.tick += 1;
        r.step_stall_cat();
    }

    #[test]
    fn a_cat_moves_over_for_somebody_walking_at_it() {
        use CatAct::*;
        let habits = [
            Look, Greet, Wash, Loaf, Scratch, Stretch, Shake, Flick, Swat, Sniff, Dig, Stalk, Watch, Doze, Sneeze, Groom, Roll, Spin, Rise, Offer,
        ];
        for case in 0..16 * habits.len() as u64 {
            let (act, case) = (habits[case as usize / 16], case % 16);
            let mut r = room();
            let at = cat_point(0.4, -3.9);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(60.);
            r.festive.cat.memory.seed = case;
            r.festive.cat.roam = Some(CatPath::stop(act, r.tick, at, case as f32 * 45., 1., 0.5, 1.));
            let fear = r.festive.cat.memory.mood.fear;
            let (x, z) = ((case / 2) as f32 * 0.36 - 1.25 + if case % 2 == 0 { 0. } else { std::f32::consts::PI }).sin_cos();
            let dir = cat_point(z, x);
            let mut spot = at - dir * 3.;
            let mut gap = 9f32;
            for _ in 0..crate::ticks(3.) {
                stride(&mut r, &mut spot, dir * 2.);
                gap = gap.min(r.festive.cat.roam.unwrap().sample(r.tick).0.distance(spot));
            }
            assert!(gap > 0.3, "{act:?} {case}: walked through the cat, {gap} m from its middle");
            assert!(r.festive.cat.memory.mood.fear <= fear + 0.01, "a walk is nothing to fear");
        }
    }

    #[test]
    fn a_cat_springs_aside_from_boots_it_did_not_see_coming() {
        let (mut hops, mut looks, mut twice) = (0, 0, 0);
        for case in 0..24u64 {
            let mut r = room();
            let at = cat_point(0.4, -3.9);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(60.);
            r.festive.cat.memory.seed = case;
            r.festive.cat.roam = Some(CatPath::stop(CatAct::Look, r.tick, at, case as f32 * 15., 1., 0.5, 1.));
            let dir = cat_point(if case % 2 == 0 { 1. } else { -1. }, 0.);
            let mut spot = at - dir * 0.95;
            let mut before = at;
            let mut last = r.festive.cat.roam.unwrap();
            let mut looking = false;
            for _ in 0..crate::ticks(2.) {
                stride(&mut r, &mut spot, dir * 1.9);
                let path = r.festive.cat.roam.unwrap();
                if path.start != last.start && last.act == CatAct::Hop && path.act == CatAct::Hop {
                    twice += 1;
                } else if path.start != last.start && last.act == CatAct::Hop {
                    let (x, z) = path.heading.to_radians().sin_cos();
                    assert_eq!((path.mode, path.act), (Rest, CatAct::Look));
                    assert!((spot - cat_flat(path.from)).normalize().dot(cat_point(x, z)) > 0.98, "looked past the boots");
                    looks += 1;
                    looking = true;
                } else if path.start != last.start && looking {
                    assert!(path.start >= last.start + last.turn + crate::ticks(0.8), "{case}: a mere glance, then {path:?}");
                    looking = false;
                }
                last = path;
                let (now, yaw) = path.sample(r.tick);
                assert!(now.distance(before) * TICK_HZ as f32 <= 2.08, "{case}: {path:?}");
                before = now;
                if path.act == CatAct::Hop {
                    hops += (path.start == r.tick) as u32;
                    assert_eq!((path.turn, path.bend), (0, 0.));
                    assert!(cat_angle(yaw - path.yaw).abs() < 0.01, "turned in the air");
                    if r.tick < path.end() {
                        assert_eq!(r.visit_cat(1, CatVisit::Pet).unwrap_err(), "out_of_reach");
                        let ahead = CatObstacle { at: cat_flat(path.to) + cat_point(0., 0.9), radius: 0.465, velocity: cat_point(0., -2.) };
                        assert!(r.festive.cat.make_way(r.tick, None, &[ahead]).is_none(), "swerved in the air");
                    }
                }
            }
        }
        assert!(hops >= 12 && looks + twice == hops && twice * 4 < hops, "{hops} hops, {twice} of them again, {looks} looks");
    }

    #[test]
    fn a_friend_is_brought_the_yarn() {
        let (mut offers, mut stays) = (0, 0);
        for seed in 0..12 {
            let mut r = room();
            r.festive.cat.memory.seed = 977 * seed + 1;
            // The last two stand where the hut or the edge of the yard is in the way.
            let mut spot = [cat_point(0.9, -3.4), cat_point(-1.4, -4.4), cat_point(3.4, -0.4), cat_point(0.3, -2.1)][seed as usize % 4];
            let mut last: Option<CatPath> = None;
            let mut brought = 0;
            for _ in 0..crate::ticks(240.) {
                let memory = &mut r.festive.cat.memory;
                (memory.mood.play, memory.mood.energy) = (0.8, 0.8);
                memory.befriend(1, 1.);
                stride(&mut r, &mut spot, Vector::ZERO);
                let Some(path) = r.festive.cat.roam.filter(|p| last.is_none_or(|l| l.start != p.start)) else { continue };
                let from = last.map(|l| l.act);
                if path.act == CatAct::Fetch {
                    assert!(matches!(from, Some(CatAct::Dig | CatAct::Fetch)), "yarn out of thin air after {from:?}");
                }
                if path.act == CatAct::Offer {
                    assert_eq!(from, Some(CatAct::Fetch), "not carried over");
                    let at = cat_flat(path.from);
                    let (x, z) = path.heading.to_radians().sin_cos();
                    assert!(at.distance(spot) < 1. && (spot - at).normalize().dot(cat_point(x, z)) > 0.98, "{path:?}");
                    assert_eq!(path.mode, Rest);
                    brought += 1;
                }
                last = Some(path);
            }
            offers += brought;
            stays += (brought > 0) as u32;
        }
        assert!(stays >= 9 && offers <= 36, "{offers} in {stays} stays");
    }

    #[test]
    fn a_friend_who_just_stands_there_does_not_keep_calling_the_cat_back() {
        let mut walks = 0;
        for seed in 0..12 {
            let mut r = room();
            r.festive.cat.memory.seed = 977 * seed + 1;
            let mut spot = cat_point(0.9, -3.4);
            let mut last = 0;
            for _ in 0..crate::ticks(180.) {
                r.festive.cat.memory.befriend(1, 1.);
                let bored = r.festive.cat.memory.bored;
                stride(&mut r, &mut spot, Vector::ZERO);
                let bored = bored.max(r.festive.cat.memory.bored);
                let Some(path) = r.festive.cat.roam.filter(|p| p.start != last) else { continue };
                last = path.start;
                walks += (path.mode == Explore) as u32;
                assert!(path.mode != Follow || path.act == CatAct::Fetch || r.tick <= bored, "{path:?}");
            }
        }
        assert!(walks > 60, "{walks}");
    }

    #[test]
    fn there_is_open_snow_beside_a_friend_wherever_they_stand() {
        for (x, z) in [(0.3, -2.1), (-2.7, 0.), (3.4, -0.4), (3.4, -5.4), (-3.4, 3.4), (0., -3.5)] {
            let friend = cat_point(x, z);
            for at in [cat_point(0., 2.7), cat_point(-3., -4.8), cat_point(3.2, 0.)] {
                let spot = cat_doorstep(at, friend, &[]).unwrap();
                assert!(cat_safe(spot) && (spot.distance(friend) - 0.68).abs() < 0.001, "{spot} for {friend}");
            }
        }
        let crowd = CatObstacle { at: cat_point(0., -3.5), radius: 2., velocity: Vector::ZERO };
        assert!(cat_doorstep(cat_point(0., -5.), cat_point(0., -3.5), &[crowd]).is_none());
    }

    #[test]
    fn the_yarn_is_for_one_friend_only() {
        let mut r = room();
        r.tick = crate::ticks(20.);
        r.festive.cat.memory.home = r.tick + crate::ticks(60.);
        let mut path = CatPath::new(Follow, r.tick, cat_point(-1., -4.), 90., cat_point(1., -4.), 0.86, false, &[]);
        (path.act, path.actor) = (CatAct::Fetch, 7);
        r.festive.cat.roam = Some(path);
        let mut spot = cat_point(1.6, -4.);
        stride(&mut r, &mut spot, Vector::ZERO);
        let path = r.festive.cat.roam.unwrap();
        assert_eq!((path.act, path.actor), (CatAct::Offer, 0));
        while r.tick + 1 < path.end() {
            stride(&mut r, &mut spot, Vector::ZERO);
            assert_eq!(r.festive.cat.roam.unwrap().start, path.start, "called away from its game");
        }
    }

    #[test]
    fn a_dropped_friend_leaves_the_cat_to_play_alone() {
        let mut r = room();
        r.tick = crate::ticks(20.);
        r.festive.cat.memory.home = r.tick + crate::ticks(60.);
        let (from, to) = (cat_point(-1., -4.), cat_point(1., -4.));
        let mut path = CatPath::new(Follow, r.tick, from, 90., to, 0.86, false, &[]);
        path.act = CatAct::Fetch;
        r.festive.cat.roam = Some(path);
        let mut spot = cat_point(0., 40.);
        stride(&mut r, &mut spot, Vector::ZERO);
        assert_eq!(r.festive.cat.roam.unwrap().act, CatAct::Offer);
    }

    #[test]
    fn a_strangers_boots_are_sniffed_once() {
        let mut r = room();
        let mut spot = cat_point(0.9, -3.4);
        let (mut starts, mut last) = (0, 0);
        for _ in 0..crate::ticks(180.) {
            stride(&mut r, &mut spot, Vector::ZERO);
            let Some(path) = r.festive.cat.roam.filter(|p| p.start != last) else { continue };
            last = path.start;
            starts += (path.act == CatAct::Sniff && path.mode == Sniff && path.actor == 1) as u32;
        }
        assert_eq!(starts, 1);
        assert!(r.festive.cat.memory.bond(1) > 0.03);
    }

    #[test]
    fn a_friend_who_leaves_is_watched_out_of_sight() {
        let mut watched = 0;
        for seed in 0..12u32 {
            let mut r = room();
            let mut spot = cat_point(0.9, -3.4);
            let memory = &mut r.festive.cat.memory;
            memory.seed = 31 * seed as u64 + 5;
            memory.befriend(1, 0.8);
            r.tick = crate::ticks(20.);
            memory.home = r.tick + crate::ticks(90.);
            r.festive.cat.roam = Some(CatPath::stop(CatAct::Greet, r.tick, cat_point(0.3, -3.6), 90., 1., 0.5, 1.));
            for _ in 0..crate::ticks(3.) {
                stride(&mut r, &mut spot, Vector::ZERO);
            }
            for _ in 0..crate::ticks(6.) {
                stride(&mut r, &mut spot, cat_point(0., -3.));
                let path = r.festive.cat.roam.unwrap();
                let at = cat_flat(path.from);
                let (x, z) = path.heading.to_radians().sin_cos();
                if path.mode == Rest && path.actor == 0 && matches!(path.act, CatAct::Greet | CatAct::Look) && path.start == r.tick && (spot - at).normalize().dot(cat_point(x, z)) > 0.9 {
                    watched += 1;
                    break;
                }
            }
        }
        assert!(watched >= 8, "{watched} of 12");
    }

    #[test]
    fn a_running_cat_swerves_around_somebody_coming_the_other_way() {
        for case in 0..60 {
            let mut r = room();
            let at = cat_point(-3.12 + 0.12 * (case % 6) as f32, -3.98);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(60.);
            let run = CatPath::new(Follow, r.tick, at, 98., at + cat_point(3.61, -0.37), 1.52, true, &[]);
            r.festive.cat.roam = Some(run);
            let walk = cat_point(-1.81, 0.57);
            let mut spot = at + cat_point(2.7 + 0.1 * (case / 6) as f32, -0.81);
            let (mut gap, mut last) = (9f32, run);
            for _ in 0..crate::ticks(2.4) {
                stride(&mut r, &mut spot, walk);
                let path = r.festive.cat.roam.unwrap();
                gap = gap.min(path.sample(r.tick).0.distance(spot));
                let speed = last.sample(r.tick).0.distance(last.sample(r.tick - 1).0) * TICK_HZ as f32;
                assert!(path.start == last.start || path.turn == 0 || speed < 0.3, "case {case} froze at {speed} m/s, {gap} m away: {path:?}");
                last = path;
            }
            assert!(gap > 0.3, "case {case}: walked through the cat, {gap} m from its middle");
        }
    }

    #[test]
    fn a_cat_follows_around_corners_without_stopping_to_turn() {
        for case in 0..24 {
            let mut r = room();
            let side = if case % 2 == 0 { 1. } else { -1. };
            let corner = (55. + 10. * (case / 2 % 4) as f32).to_radians();
            let at = cat_point(-2.6 * side, -3.);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(60.);
            r.festive.cat.memory.rub_after = u64::MAX;
            r.festive.cat.memory.seed = case;
            r.festive.cat.roam = Some(CatPath::new(Rest, r.tick - 100, at, 90. * side, at, 0., false, &[]));
            let mut spot = cat_point(-1.8 * side, -3.);
            let (straight, slow) = (0.85 + 0.12 * (case / 8) as f64, 1.6);
            let begun = r.tick;
            let mut last = r.festive.cat.roam.unwrap();
            let mut followed = 0;
            while r.tick < begun + crate::ticks(straight + 1.3) {
                let t = (r.tick - begun) as f64 / TICK_HZ as f64;
                let heading = if t < straight { 0. } else { corner };
                stride(&mut r, &mut spot, cat_point(side * heading.cos(), -heading.sin()) * slow);
                let path = r.festive.cat.roam.unwrap();
                if path.start != last.start && t > 0.6 {
                    followed += (path.mode == Follow) as u32;
                    assert!(path.turn < crate::ticks(0.2) && path.from != path.to, "case {case} at {t:.2} s stopped to turn: {path:?}");
                }
                last = path;
            }
            assert!(followed >= 2, "case {case} did not follow");
        }
    }

    #[test]
    fn a_gently_offered_ball_rolls_on_the_market_snow_after_the_pounce() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let i = r.snow.lumps.iter().position(|l| l.state == LumpState::Stock).unwrap();
        let body = r.snow_body(i);
        let spot = frame.centre - frame.forward * 3. + Vector::Y * 0.14;
        r.snow_size(i, 0.1);
        r.snow_loose(i, Vector::ZERO);
        r.snow.lumps[i].holder = 1;
        r.physics.bodies[body].set_translation(spot, true);
        let at = cat_point(-1.5, -3.);
        r.tick = crate::ticks(20.);
        r.festive.cat.memory.home = r.tick + crate::ticks(25.);
        r.festive.cat.roam = Some(CatPath::new(Sniff, r.tick, at, 90., at, 0., false, &[]));
        let mut chased = false;
        let mut pounced = false;
        for _ in 0..crate::ticks(4.) {
            r.step();
            let mode = r.festive.cat.roam.unwrap().mode;
            chased |= mode == Chase;
            pounced |= mode == Pounce;
            if (r.physics.bodies[body].translation() - spot).dot(frame.right) > 0.45 {
                assert!(chased && pounced);
                assert!(r.snow.lumps[i].state == LumpState::Loose);
                assert_eq!(r.snow.lumps[i].holder, 0);
                return;
            }
        }
        panic!("chased={chased}, pounced={pounced}, displacement {:?}", r.physics.bodies[body].translation() - spot);
    }

    #[test]
    fn offered_snowball_is_batted_once_at_contact_unless_it_moves_or_is_packed() {
        for case in ["roll", "moved", "packed", "held", "oversized", "raised", "fast", "interrupted"] {
            let mut r = room();
            let frame = CatFrame::for_room(&r).unwrap();
            let i = r.snow.lumps.iter().position(|l| l.state == LumpState::Stock).unwrap();
            let body = r.snow_body(i);
            let spot = frame.centre - frame.forward * 3. + Vector::Y * 0.1;
            r.snow_size(i, 0.1);
            r.snow_loose(i, Vector::ZERO);
            r.snow.lumps[i].holder = 1;
            r.physics.bodies[body].set_translation(spot, true);
            let at = cat_point(0., -3.377);
            r.tick = crate::ticks(20.);
            r.festive.cat.memory.home = r.tick + crate::ticks(25.);
            r.festive.cat.roam = Some(CatPath::new(Sniff, r.tick, at, 60., at, 0., false, &[]));
            r.step_stall_cat();
            let p = r.festive.cat.roam.unwrap();
            assert_eq!(p.mode, Pounce);
            let touch = p.start + p.turn + crate::ticks(0.56);
            while r.tick + 1 < touch {
                r.tick += 1;
                r.step_stall_cat();
                assert_eq!(r.physics.bodies[body].linvel(), Vector::ZERO);
            }
            match case {
                "moved" => r.physics.bodies[body].set_translation(spot + frame.right, true),
                "raised" => r.physics.bodies[body].set_translation(spot + Vector::Y * 0.4, true),
                "fast" => r.physics.bodies[body].set_linvel(frame.right, true),
                "packed" => r.snow.lumps[i].state = LumpState::Packed,
                "oversized" => r.snow_size(i, 0.32),
                "held" => r.players.get_mut(&1).unwrap().grab = Some(Grab {
                    prop: r.snow.lumps[i].prop, local_point: Vector::ZERO, surface: Vector::ZERO,
                    distance: 1., yaw: 0., rotation: *r.physics.bodies[body].rotation(),
                    force: Vector::ZERO, torque: Vector::ZERO, pulled: None,
                }),
                "interrupted" => {
                    r.physics.bodies[r.players[&1].body].set_translation(spot + Vector::Y * 0.7, true);
                    r.visit_cat(1, CatVisit::Pet).unwrap();
                    r.tick += StallCat::PET;
                }
                _ => {}
            }
            let before = r.physics.bodies[body].linvel();
            r.tick += 1;
            r.step_stall_cat();
            if case == "roll" {
                assert!(r.physics.bodies[body].linvel().dot(frame.forward) > 1.);
                assert!(r.physics.bodies[body].angvel().length() > 5.);
                assert!(!r.snow.lumps[i].flung && !r.snow.lumps[i].released);
                assert_eq!(r.snow.lumps[i].holder, 0);
            } else {
                assert_eq!(r.physics.bodies[body].linvel(), before, "{case}");
            }
            r.physics.bodies[body].set_linvel(Vector::ZERO, true);
            r.tick += crate::ticks(0.15);
            r.step_stall_cat();
            assert_eq!(r.physics.bodies[body].linvel(), Vector::ZERO, "{case}");
        }
    }

    #[test]
    fn ignores_snowmen_dormant_balls_and_unreachable_visitors() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let index = r.snow.lumps[0].prop;
        let body = r.props[index].body;
        r.physics.bodies[body].set_body_type(RigidBodyType::Dynamic, true);
        r.physics.bodies[body].set_translation(frame.centre - frame.forward * 3.4 + Vector::Y * 0.1, true);
        r.physics.bodies[body].set_linvel(frame.right * 0.8, true);
        let at = cat_point(-1., -3.);
        // The first pool entry starts as the base of a snowman. Give it
        // the same radius as a freshly packed handheld ball for this probe.
        r.snow.lumps[0].radius = 0.1;
        r.snow.lumps[0].state = LumpState::Packed;
        assert!(r.cat_ball(&frame, at, -1).is_none());
        r.snow.lumps[0].state = LumpState::Loose;
        assert!(r.cat_ball(&frame, at, -1).is_some_and(|b| b.index == index as i32));
        r.physics.bodies[body].set_linvel(Vector::ZERO, true);
        assert!(r.cat_ball(&frame, at, -1).is_none());
        let player = r.players[&1].body;
        r.physics.bodies[player].set_translation(frame.centre - frame.forward * 3. + Vector::Y * 4., true);
        assert!(r.cat_visitor(&frame, at, 1, false, None).is_none());
    }

    #[test]
    fn freeze_a_free_walk_at_the_actual_contact_point() {
        let mut r = room();
        let frame = CatFrame::for_room(&r).unwrap();
        let body = r.players[&1].body;
        r.physics.bodies[body].set_translation(frame.centre + frame.right * 2.4 - frame.forward * 4. + Vector::Y * 0.8, true);
        let start = cat_point(2., -4.1);
        r.tick = crate::ticks(21.);
        r.festive.cat.roam = Some(CatPath::new(Explore, r.tick - 10, start, 75., start + Vector::X, 0.7, false, &[]));
        let accepted = r.festive.cat.reachable(r.tick, false).unwrap();
        assert_eq!(r.visit_cat(1, CatVisit::Play).unwrap_err(), "out_of_reach");
        r.visit_cat(1, CatVisit::Pet).unwrap();
        for _ in 0..StallCat::PET {
            r.tick += 1;
            r.step_stall_cat();
            assert_eq!(r.festive.cat.reachable(r.tick, false).unwrap(), accepted);
        }
    }
}
