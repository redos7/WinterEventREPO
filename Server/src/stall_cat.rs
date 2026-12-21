// Shared travel and interactions use ticks with the accepted pauses removed.
include!("stall_cat_motion.rs");

#[derive(Default, Serialize)]
struct StallCat {
    actor: i32,
    until: u64,
    delay: u64,
    playing: bool,
    feeding: bool,
    familiar: bool,
    house: i64,
    roam: Option<CatPath>,
    #[serde(skip)]
    memory: CatMemory,
}

#[derive(Deserialize)]
struct CatStop {
    at: [f32; 3],
    hold: f64,
    travel: f64,
}

fn cat_stops() -> &'static [CatStop] {
    static ROUTE: std::sync::OnceLock<Vec<CatStop>> = std::sync::OnceLock::new();
    ROUTE.get_or_init(|| serde_json::from_slice(include_bytes!("../../Mod/Grounds/StallCat.json")).unwrap())
}
fn cat_period() -> u64 {
    cat_stops().iter().map(|s| crate::ticks(s.hold + s.travel)).sum()
}

impl StallCat {
    const PET: u64 = crate::ticks(2.4);

    const PLAY: u64 = crate::ticks(4.2);

    // Match StallCatRoute.Sample. A hop and the shopkeeper's aisle are out of reach.
    fn reachable(&self, tick: u64, play: bool) -> Option<Vector> {
        let time = tick.max(self.until) - self.delay;
        if let Some(path) = self.roam {
            if play && !path.playable(time) {
                return None;
            }
            return Some(path.sample(time).0 + Vector::Y * 0.016);
        }
        let mut phase = (time as i64 - self.house) as u64 % cat_period();
        let stops = cat_stops();
        for (i, stop) in stops.iter().enumerate() {
            let hold = crate::ticks(stop.hold);
            let travel = crate::ticks(stop.travel);
            if phase >= hold + travel {
                phase -= hold + travel;
                continue;
            }
            let at = Vector::from_array(stop.at);
            if at.z > 0.0 {
                return None;
            }
            // Keep the lure out of the displays and leave room for the cat to land and turn.
            if play && (phase < crate::ticks(1.) || phase + crate::ticks(1.) > hold || (at.y > 0.7 && at.x != 0.)) {
                return None;
            }
            if phase < hold {
                return Some(at);
            }
            let next = Vector::from_array(stops[(i + 1) % stops.len()].at);
            if at.y != next.y {
                return None;
            }
            let u = (phase - hold) as f32 / travel as f32;
            let ramp = u.min(1.0 - u);
            let d = if ramp < 0.15 { ramp * ramp / 0.30 } else { ramp - 0.075 } / 0.85;
            return Some(at.lerp(next, if u < 0.5 { d } else { 1.0 - d }));
        }
        None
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
        for t in [0.4, 9.9, 10.2, 13., 30., 46.] {
            assert!(cat.reachable(crate::ticks(t), true).is_none());
        }
        for t in [2., 17., 24., 40.] {
            assert!(cat.reachable(crate::ticks(t), true).is_some());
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
        assert!(r.festive.cat.reachable(crate::ticks(32.), false).is_none());
        r.tick = crate::ticks(15.4); // walking in front of the stall
        let stop = r.festive.cat.reachable(r.tick, false);
        assert!(stop.is_some_and(|p| (p.x + 1.64).abs() < 0.02));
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
                assert_eq!(r.festive.cat.house, 0);
            } else {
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
        let guest = CatVisitor { id: 1, at: at - Vector::Z * 1.8, velocity: Vector::Z * 3., right: Vector::X };
        let block = CatObstacle { at: at + Vector::X * 0.86, radius: 0.46 };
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
        r.tick = crate::ticks(26.56);
        let before = r.festive.cat.reachable(r.tick, false).unwrap();
        r.step_stall_cat();
        assert_eq!(r.festive.cat.reachable(r.tick, false), Some(before));
        assert_eq!(r.tick as i64 - r.festive.cat.house, crate::ticks(39.22) as i64);
        r.tick += crate::ticks(1.);
        assert_eq!(r.festive.cat.reachable(r.tick, true), Some(before));
        assert_eq!(r.festive_snapshot()["cat"]["house"], r.festive.cat.house);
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
            let boot = |sign| CatObstacle { at: cat_point(0., -3.25 - sign * 0.5), radius: 0.465 };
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
        for tick in 1..crate::ticks(70.) {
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
        let boot = [CatObstacle { at: cat_point(-0.41, -2.20), radius: 0.465 }];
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
        let leg = CatObstacle { at: cat_point(-0.04, -3.07), radius: 0.465 };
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
        assert!(r.cat_visitor(&frame, at, 1, false).is_none());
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
