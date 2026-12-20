// 2.25 «Снеговик» (included into quest.rs): build the snowman on the blueprint out of the yard's snow. The snow is the
// estate's own (snow.rs): a snowball packed on the yard's floor, rolled to grow, a lump let go on a bigger one sticks
// and two or three standing so are a snowman. The room only judges: the snowman standing in the ring, its lumps the
// blueprint's sizes from the ground up, the blueprint's dressing on it (each piece is put on by holding it to its place
// and letting go: the hat on the head, the carrot in front of it, the scarf at the neck, the coal on the middle, the
// broom at its side), and facing what the blueprint says (the way the carrot points). It has to stand so two seconds.
// A dressed or half-built snowman that comes apart is a mistake (they do: run into, knocked, a lump taken off).
//
// Easy: wide tolerances, a hat and a carrot, any way round. Normal: four pieces of dressing and a way to face.
// Hard: all five, tight sizes, the blueprint read only from the gallery (the yard has to be told), and gusts of wind
// that blow loose lumps across the yard every few seconds.

const SNOWMAN_HOLD: u32 = 2 * TICK_HZ;
const SNOWMAN_GUST: u64 = 9 * TICK_HZ as u64;

#[derive(Clone, Debug, PartialEq)]
pub(crate) struct SnowmanRun {
    /// The blueprint: radii from the ground up, how far each may be off, the dressing (indices into the room's kinds),
    /// which of the room's marks it looks toward, and whether only the gallery reads it.
    sizes: Vec<f32>,
    tol: f32,
    wants: Vec<u8>,
    face: Option<u8>,
    secret: bool,
    wind: bool,
    gust_at: u64,
    gust: u8,
    gusts: u32,
    /// Dressing on the snowman: (kind index, prop, the way it was put on).
    worn: Vec<(u8, usize, [f32; 2])>,
    /// The snowman in the ring as it stands: radii from the ground up and where its foot is.
    man: Vec<f32>,
    base: [f32; 3],
    facing: Option<f32>,
    held: u32,
    steps: u32,
    progress: u32,
}
impl SnowmanRun {
    pub(crate) fn solved(&self) -> bool {
        self.held >= SNOWMAN_HOLD
    }
    fn sizes_right(&self) -> usize {
        // Judge the same whole centimetres as the blueprint. The physics radius can be
        // several millimetres past the limit while the displayed ball is still green.
        let cm = |r: f32| (f64::from(r) * 100.).round() as i32;
        let tolerance = cm(self.tol);
        self.sizes.iter().zip(&self.man)
            .take_while(|(want, have)| (cm(**want) - cm(**have)).abs() <= tolerance)
            .count()
    }
    pub(crate) fn public(&self) -> Value {
        json!({
            "sizes": self.sizes.iter().map(|r| round(*r, 1e2)).collect::<Vec<_>>(),
            "tol": round(self.tol, 1e2),
            "wants": self.wants,
            "face": self.face,
            "secret": self.secret,
            "wind": self.wind,
            "gust": self.gust,
            "gusts": self.gusts,
            "worn": self.worn.iter().map(|(k, _, _)| *k).collect::<Vec<_>>(),
            "man": self.man.iter().map(|r| round(*r, 1e2)).collect::<Vec<_>>(),
            "right": self.sizes_right(),
            "facing": self.facing.map(|f| f.round()),
            "held": self.held / TICK_HZ,
            "steps": self.steps,
        })
    }
}
impl Quest {
    pub(crate) fn snowman_draw(&mut self, level: Difficulty, kinds: usize, faces: usize, tick: u64) -> SnowmanRun {
        // Sizes in centimetres: a big bottom, a middle a good deal smaller, a head smaller again (each a lump one can
        // roll to in the yard: a snowball starts at 10 cm and gains 3 cm a metre rolled).
        let bottom = 38 + self.random(11) as i32;
        let middle = bottom - 10 - self.random(5) as i32;
        let head = middle - 9 - self.random(4) as i32;
        let sizes = [bottom, middle, head].map(|c| c as f32 / 100.).to_vec();
        let (tol, count, facing) = match level {
            Difficulty::Easy => (0.06, 2, false),
            Difficulty::Normal => (0.04, 4, true),
            Difficulty::Hard => (0.03, 5, true),
        };
        // Easy: the hat and the carrot. Otherwise the carrot (it gives the face) and others drawn.
        let mut wants: Vec<u8> = vec![1];
        let mut rest: Vec<u8> = self.shuffle(kinds).into_iter().filter(|k| *k != 1).collect();
        if level == Difficulty::Easy {
            wants.push(0);
        } else {
            wants.extend(rest.drain(..).take(count - 1));
        }
        wants.truncate(count.min(kinds));
        wants.sort();
        let hard = level == Difficulty::Hard;
        SnowmanRun {
            sizes,
            tol,
            wants,
            face: (facing && faces > 0).then(|| self.random(faces) as u8),
            secret: hard,
            wind: hard,
            gust_at: tick + SNOWMAN_GUST,
            gust: self.random(4) as u8,
            gusts: 0,
            worn: Vec::new(),
            man: Vec::new(),
            base: [0.; 3],
            facing: None,
            held: 0,
            steps: 0,
            progress: 0,
        }
    }
}
impl Room {
    /// Whether the wing room `wing` has snow to pack (the snowman's yard).
    pub(crate) fn quest_snow_room(&self, wing: usize) -> bool {
        self.map.quest.as_ref().and_then(|q| q.rooms.get(wing)).is_some_and(|r| matches!(r.puzzle, PuzzleDef::Snowman { .. }))
    }
    /// A run begins (or one ends): the yard's snow and the dressing back as they were.
    fn snowman_clear(&mut self, index: usize) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Snowman { yard, .. } = &def.puzzle else { return };
        for prop in &def.props {
            let body = &mut self.physics.bodies[self.props[*prop].body];
            if body.body_type() != RigidBodyType::Dynamic {
                body.set_body_type(RigidBodyType::Dynamic, true);
            }
        }
        let inside = |r: &Room, lump: usize| yard.contains(&map, r.physics.bodies[r.snow_body(lump)].translation()) || {
            // A little over the yard's edge as well (a lump rolled up against a wall, or onto the gallery's steps).
            let p = r.physics.bodies[r.snow_body(lump)].translation() - Vector::from_array(map.origin);
            p.x > def.center[0] - def.size[0] / 2. - 0.5 && p.x < def.center[0] + def.size[0] / 2. + 0.5 && p.z > def.center[2] - def.size[2] / 2. - 0.5 && p.z < def.center[2] + def.size[2] / 2. + 0.5 && p.y > -1. && p.y < def.size[1] + 1.
        };
        for m in 0..self.snow.men.len() {
            if self.snow.men[m].as_ref().is_some_and(|man| man.lumps.iter().any(|l| inside(self, *l))) {
                self.snow.men[m] = None;
            }
        }
        for lump in 0..self.snow.lumps.len() {
            if self.snow.lumps[lump].state != LumpState::Stock && inside(self, lump) {
                self.snow_stock(lump);
            }
        }
        self.revision += 1;
    }
    /// One tick of the snowman: the snowman in the ring, the wind (hard), the dressing put on or taken off. Returns the
    /// new state, whether clients should hear of it, whether it is done, and a mistake (a snowman come apart).
    fn snowman_step(&mut self, index: usize, run: &SnowmanRun) -> (SnowmanRun, bool, bool, bool) {
        let map = self.map.clone();
        let def = &map.quest.as_ref().unwrap().rooms[index];
        let PuzzleDef::Snowman { build, yard, accessories, faces, .. } = &def.puzzle else { return (run.clone(), false, false, false) };
        let mut s = run.clone();
        // The snowman standing in the ring: the tallest whose foot is in it.
        let mut best: Option<Vec<usize>> = None;
        for man in self.snow.men.iter().flatten() {
            let foot = self.physics.bodies[self.snow_body(man.lumps[0])].translation();
            if build.contains(&map, foot) && best.as_ref().is_none_or(|b| man.lumps.len() > b.len()) {
                best = Some(man.lumps.clone());
            }
        }
        // A lone lump in the ring is the start of one too.
        if best.is_none() {
            best = (0..self.snow.lumps.len())
                // (Lying there, not held over it on the way to somewhere else.)
                .filter(|l| self.snow.lumps[*l].state == LumpState::Loose && self.prop_holders(self.snow.lumps[*l].prop).next().is_none() && build.contains(&map, self.physics.bodies[self.snow_body(*l)].translation()))
                .max_by(|a, b| self.snow.lumps[*a].r.total_cmp(&self.snow.lumps[*b].r))
                .map(|l| vec![l]);
        }
        let lumps = best.unwrap_or_default();
        let at: Vec<Vector> = lumps.iter().map(|l| self.physics.bodies[self.snow_body(*l)].translation()).collect();
        let radii: Vec<f32> = lumps.iter().map(|l| self.snow.lumps[*l].r).collect();
        let mistake = s.man.len() >= 2 && radii.len() < s.man.len() && (radii.len() < 2 || !s.worn.is_empty() || s.man.len() >= 3);
        s.man = radii.clone();
        s.base = at.first().map_or([0.; 3], |p| p.to_array());
        // The wind (hard): every few seconds loose lumps in the yard are blown one way.
        if s.wind && self.tick >= s.gust_at {
            s.gust_at = self.tick + SNOWMAN_GUST;
            s.gusts += 1;
            let way = [Vector::X, Vector::Z, Vector::NEG_X, Vector::NEG_Z][s.gust as usize % 4];
            for l in 0..self.snow.lumps.len() {
                let prop = self.snow.lumps[l].prop;
                if self.snow.lumps[l].state == LumpState::Loose && self.prop_holders(prop).next().is_none() {
                    let body = &mut self.physics.bodies[self.props[prop].body];
                    if yard.contains(&map, body.translation()) {
                        let v = body.linvel();
                        body.set_linvel(v + way * 1.6, true);
                    }
                }
            }
            s.gust = (s.gust + 1 + self.quest.random(3) as u8) % 4;
        }
        // The dressing. On a whole snowman (as many lumps as the blueprint) a piece let go by its place goes on and stays.
        let whole = lumps.len() >= s.sizes.len() && lumps.len() >= 3;
        let (head, rh, mid, rm) = if whole { (at[2], radii[2], at[1], radii[1]) } else { (Vector::ZERO, 0., Vector::ZERO, 0.) };
        let place = |kind: u8, dir: Vector| -> Vector {
            match kind {
                0 => head + Vector::Y * (rh + 0.1),
                1 => head + dir * (rh + 0.09),
                2 => head - Vector::Y * (rh * 0.85) + dir * (rh * 0.55),
                3 => mid + dir * (rm + 0.03) + Vector::Y * 0.06,
                _ => mid + dir * (rm + 0.3),
            }
        };
        let mut worn = Vec::new();
        for (kind, prop, dir) in &s.worn {
            let held = self.prop_holders(*prop).next().is_some();
            if whole && !held {
                worn.push((*kind, *prop, *dir));
            } else {
                let body = &mut self.physics.bodies[self.props[*prop].body];
                body.set_body_type(RigidBodyType::Dynamic, true);
            }
        }
        if whole {
            for prop in def.props.iter().copied() {
                let Some(kind) = accessories.iter().position(|k| *k == map.props[prop].kind) else { continue };
                let kind = kind as u8;
                if worn.iter().any(|(_, p, _)| *p == prop) || worn.iter().any(|(k, _, _)| *k == kind) || self.prop_holders(prop).next().is_some() {
                    continue;
                }
                let body = &self.physics.bodies[self.props[prop].body];
                let p = body.translation();
                if body.linvel().length() > 2.0 {
                    continue;
                }
                let (centre, reach) = match kind {
                    0 => (head + Vector::Y * (rh + 0.1), 0.5),
                    1 | 2 => (head, rh + 0.4),
                    _ => (mid, rm + 0.5),
                };
                if p.distance(centre) > reach {
                    continue;
                }
                let flat = Vector::new(p.x - head.x, 0., p.z - head.z);
                let dir = if flat.length() > 0.05 { flat.normalize() } else { Vector::X };
                let dir = if kind == 4 { Vector::new(p.x - mid.x, 0., p.z - mid.z).try_normalize().unwrap_or(Vector::X) } else { dir };
                worn.push((kind, prop, [dir.x, dir.z]));
            }
        }
        // Pin what is worn where it belongs (it follows the snowman if that is nudged).
        for (kind, prop, dir) in &worn {
            let d = Vector::new(dir[0], 0., dir[1]);
            let to = place(*kind, d);
            let turn = match kind {
                1 => Rotation::from_rotation_arc(Vector::Y, d),
                4 | 2 => Rotation::from_rotation_arc(Vector::X, Vector::new(-d.z, 0., d.x)),
                _ => Rotation::IDENTITY,
            };
            // Fixed, as the snowman's own lumps are: what is on it does not count as something thrown at it.
            let body = &mut self.physics.bodies[self.props[*prop].body];
            let pose = Pose::from_parts(to, turn);
            if body.body_type() != RigidBodyType::Fixed {
                body.set_linvel(Vector::ZERO, true);
                body.set_angvel(Vector::ZERO, true);
                body.set_body_type(RigidBodyType::Fixed, true);
                body.set_position(pose, true);
            } else if body.translation().distance(to) > 0.005 {
                body.set_position(pose, true);
            }
        }
        s.worn = worn;
        // Which way it looks: the carrot, or else the coal.
        s.facing = s.worn.iter().find(|w| w.0 == 1).or_else(|| s.worn.iter().find(|w| w.0 == 3)).map(|w| w.2[0].atan2(w.2[1]).to_degrees());
        let faces_right = match s.face {
            None => true,
            Some(f) => s.facing.is_some_and(|yaw| {
                let mark = map.point(faces[f as usize % faces.len()]);
                let want = (mark.x - s.base[0]).atan2(mark.z - s.base[2]).to_degrees();
                let off = (yaw - want + 540.).rem_euclid(360.) - 180.;
                off.abs() <= 45.
            }),
        };
        let complete = s.man.len() == s.sizes.len() && s.sizes_right() == s.sizes.len() && s.wants.iter().all(|k| s.worn.iter().any(|w| w.0 == *k)) && faces_right;
        s.held = if complete { s.held + 1 } else { 0 };
        let progress = (s.sizes_right() + s.wants.iter().filter(|k| s.worn.iter().any(|w| w.0 == **k)).count() + usize::from(faces_right && s.face.is_some() && s.facing.is_some())) as u32;
        if progress > s.progress {
            s.steps += progress - s.progress;
        }
        s.progress = progress;
        let changed = s.man != run.man || s.worn.iter().map(|w| w.0).ne(run.worn.iter().map(|w| w.0)) || s.facing.map(|f| f.round()) != run.facing.map(|f| f.round()) || s.gusts != run.gusts || s.held / TICK_HZ != run.held / TICK_HZ || (s.held > 0) != (run.held > 0);
        let solved = s.solved();
        (s, changed, solved, mistake)
    }
}

#[test]
fn snowman_judges_the_same_centimetres_as_the_blueprint() {
    for level in [Difficulty::Easy, Difficulty::Normal, Difficulty::Hard] {
        let mut run = Quest::new(1, 42).snowman_draw(level, 5, 4, 0);
        run.sizes = vec![0.40, 0.28, 0.18];
        for sign in [-1., 1.] {
            run.man = run.sizes.iter().map(|r| r + sign * (run.tol + 0.004)).collect();
            let state = run.public();
            assert_eq!(state["right"], 3, "{level:?} {state}");
            // Another two millimetres changes the displayed middle ball by one centimetre.
            run.man[1] += sign * 0.002;
            assert_eq!(run.sizes_right(), 1);
            run.man.truncate(1);
            assert_eq!(run.sizes_right(), 1);
        }
    }
}
