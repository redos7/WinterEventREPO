// The wardrobe's torn photograph (2.18.3). What the team is to put on and which face to make is no longer written
// on the board: a group portrait of the drawn costumes making the drawn face hangs there, torn in two. One half is
// in the frame. The team follows clues to numbered tailor's tags and plays their symbols on the frame's lock.
// Only then can the last clue lead to the photo_half prop. Carry it to the frame before dressing up counts.
//
// Everything is the server's: who stands on which half, which half was hidden, where, what has been searched,
// found and put up. Clients paint the picture from the order of costumes, the face and the halves.

/// The prop that is the hidden half.
const PHOTO_KIND: &str = "photo_half";
/// How near the frame's middle the carried half must come to snap into place.
const PHOTO_SNAP: f32 = 1.1;
/// Nobody stands nearer than this (across) to where a half is put down.
const PHOTO_CLEAR: f32 = 0.9;
const PHOTO_KEYS: usize = 4;

#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct PhotoDef {
    /// The middle of the frame and which way it faces (degrees, as a board's yaw).
    pub frame: [f32; 3],
    pub yaw: f32,
    pub spots: Vec<PhotoSpot>,
}
/// A place the half may be hidden in.
#[derive(Clone, Debug, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct PhotoSpot {
    /// What is searched (pressed within reach, as a button), and where the half is put down once found there: the
    /// first of these places that nobody stands on (all of them clear of the room's furniture).
    pub at: [f32; 3],
    pub reveal: Vec<[f32; 3]>,
    /// What the place is called on the prompt («Обыскать: сундук»).
    pub name: String,
    /// The line shown while this is the current search. Older maps fall back to the place's name.
    #[serde(default)]
    pub riddle: String,
    /// 0: a place one thinks of first (easy), 1: any other (normal), 2: behind or on top of something (hard).
    pub level: u8,
}
impl PhotoDef {
    /// The four keys under the frame, from the viewer's left to right.
    fn keys(&self) -> [[f32; 3]; PHOTO_KEYS] {
        let (sin, cos) = self.yaw.to_radians().sin_cos();
        let [x, y, z] = self.frame;
        std::array::from_fn(|i| {
            let across = (i as f32 - 1.5) * 0.32;
            [x - cos * across + sin * 0.12, y - 0.83, z + sin * across + cos * 0.12]
        })
    }
    fn valid(&self, inside: &dyn Fn(&[f32; 3]) -> bool) -> bool {
        inside(&self.frame)
            && self.yaw.is_finite()
            && self.keys().iter().all(inside)
            && (3..=16).contains(&self.spots.len())
            && self.spots.iter().all(|s| s.riddle.chars().count() <= 60 && !s.riddle.chars().any(char::is_control))
            && self.spots.iter().all(|s| inside(&s.at) && (1..=3).contains(&s.reveal.len()) && s.reveal.iter().all(|r| inside(r)) && s.level <= 2 && !s.name.is_empty() && s.name.chars().count() <= 32 && !s.name.chars().any(char::is_control))
            // Every level has somewhere to hide it.
            && (0..=2).all(|level| self.spots.iter().any(|s| s.level == level))
    }
    fn public(&self, point: &dyn Fn(&[f32; 3]) -> [f64; 3]) -> Value {
        json!({
            "frame": point(&self.frame),
            "yaw": self.yaw,
            "keys": self.keys().iter().map(point).collect::<Vec<_>>(),
            "spots": self.spots.iter().map(|s| json!({"at": point(&s.at), "reveal": s.reveal.iter().map(|r| point(r)).collect::<Vec<_>>(), "name": s.name})).collect::<Vec<_>>(),
        })
    }
}
#[derive(Clone, Debug, PartialEq, Serialize)]
struct TailorTag {
    spot: usize,
    sign: u8,
}
/// What a run drew for the photograph, and how far the team has got with it.
#[derive(Clone, Debug, PartialEq)]
pub(crate) struct Photo {
    /// The drawn costumes as they stand in the picture, left to right; how many of them are on its left half.
    order: Vec<u8>,
    left: u8,
    /// The half torn off and hidden: 0 the left, 1 the right. The other hangs in the frame.
    hidden: u8,
    /// Where it is hidden (one of the room's spots); found there; up in the frame.
    spot: usize,
    found: bool,
    placed: bool,
    /// Exclude collected tags and misses for the current clue. A later clue can reuse a previous miss.
    searched: Vec<bool>,
    tags: Vec<TailorTag>,
    collected: usize,
    entered: usize,
    attempt: u32,
}
impl Photo {
    fn target(&self) -> Option<usize> {
        if self.found {
            None
        } else if let Some(tag) = self.tags.get(self.collected) {
            Some(tag.spot)
        } else {
            (self.entered == self.tags.len()).then_some(self.spot)
        }
    }
    /// Called only after checking the run, attempt and reach. Returns the number of mistakes.
    fn press(&mut self, button: usize, level: Difficulty) -> u32 {
        if let Some(target) = self.target() {
            if self.searched.get(button) != Some(&false) {
                return 0;
            }
            self.attempt += 1;
            if button != target {
                self.searched[button] = true;
                return 1;
            }
            if self.collected == self.tags.len() {
                self.found = true;
            } else {
                self.collected += 1;
                self.searched.fill(false);
                for tag in &self.tags[..self.collected] {
                    self.searched[tag.spot] = true;
                }
            }
        } else if !self.found && button >= self.searched.len() {
            self.attempt += 1;
            let next = if level == Difficulty::Hard { self.tags.len() - 1 - self.entered } else { self.entered };
            if button - self.searched.len() != self.tags[next].sign as usize {
                if level != Difficulty::Easy {
                    self.entered = 0;
                }
                return 1;
            }
            self.entered += 1;
        }
        0
    }
    fn public(&self, def: &PhotoDef, hint: bool) -> Value {
        let target = self.target();
        let riddle = target.map(|i| {
            let s = &def.spots[i];
            if s.riddle.is_empty() { &s.name } else { &s.riddle }
        });
        json!({
            "order": self.order, "left": self.left, "hidden": self.hidden, "found": self.found, "placed": self.placed,
            "searched": self.searched.iter().map(|s| *s as u8).collect::<Vec<_>>(),
            "trail": &self.tags[..self.collected], "need": self.tags.len(), "entered": self.entered,
            "attempt": self.attempt, "riddle": riddle, "clue": target.filter(|_| hint),
        })
    }
}
impl Room {
    fn photo_prop(&self, props: &[usize]) -> Option<usize> {
        props.iter().copied().find(|i| self.map.props[*i].kind == PHOTO_KIND)
    }
    /// Who stands where in the picture, which half is hidden and where. One alone stands on the half that is
    /// hidden; two or more are split as evenly as they go, the odd one on a drawn side (no half is crowded, and
    /// each has somebody on it). Easy hides it in a place one thinks of first, hard behind or on top of something,
    /// normal anywhere but there.
    fn photo_draw(&mut self, def: &PhotoDef, costumes: &[u8], level: Difficulty) -> Photo {
        let order: Vec<u8> = self.quest.shuffle(costumes.len()).into_iter().map(|i| costumes[i as usize]).collect();
        let n = order.len();
        let hidden = self.quest.random(2) as u8;
        let left = if n <= 1 { if hidden == 0 { n } else { 0 } } else { n / 2 + if n % 2 == 1 { self.quest.random(2) } else { 0 } } as u8;
        let pool: Vec<usize> = (0..def.spots.len())
            .filter(|i| match level {
                Difficulty::Easy => def.spots[*i].level == 0,
                Difficulty::Normal => def.spots[*i].level <= 1,
                Difficulty::Hard => def.spots[*i].level == 2,
            })
            .collect();
        let spot = pool[self.quest.random(pool.len())];
        // Draw without replacement. Even the smallest custom room has two distinct tags and a hiding place.
        let need = match level {
            Difficulty::Easy => 2,
            Difficulty::Normal => 3,
            Difficulty::Hard => 4,
        };
        let mut places: Vec<_> = self.quest.shuffle(def.spots.len()).into_iter().map(usize::from).filter(|&i| i != spot).collect();
        if level != Difficulty::Hard {
            places.sort_by_key(|&i| def.spots[i].level == 2);
        }
        let tags = places.into_iter().zip(self.quest.shuffle(PHOTO_KEYS)).take(need).map(|(spot, sign)| TailorTag { spot, sign }).collect();
        Photo { order, left, hidden, spot, found: false, placed: false, searched: vec![false; def.spots.len()], tags, collected: 0, entered: 0, attempt: 0 }
    }
    /// Found: the half is put down at the first of the place's spots that nobody stands on (or the one furthest from
    /// anybody; with somebody right on that, from over their head). Made inside a body, or pushed out of one into the
    /// furniture, the light card was flung across the room.
    fn photo_reveal(&mut self, spots: &[[f32; 3]]) -> Option<()> {
        let room = self.map.quest.as_ref()?.rooms.iter().find(|r| matches!(r.puzzle, PuzzleDef::Wardrobe { photo: Some(_) }))?;
        let prop = self.photo_prop(&room.props)?;
        let bodies: Vec<Vector> = self.players.values().map(|p| self.physics.bodies[p.body].translation()).collect();
        let clear = |p: Vector| bodies.iter().filter(|b| (b.y - p.y).abs() < 1.2).map(|b| (b.x - p.x).hypot(b.z - p.z)).fold(f32::MAX, f32::min);
        let points: Vec<Vector> = spots.iter().map(|s| self.map.point(*s)).collect();
        let mut point = *points.iter().find(|p| clear(**p) >= PHOTO_CLEAR).or_else(|| points.iter().max_by(|a, b| clear(**a).total_cmp(&clear(**b))))?;
        if clear(point) < 0.6 {
            point.y += 1.6;
        }
        let body = &mut self.physics.bodies[self.props[prop].body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_position(Pose::from_translation(point), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        self.revision += 1;
        Some(())
    }
    /// The half is carried near enough the frame to go up in it. (Only carried: knocked about by somebody walking into
    /// it, a light card flew metres, and one flung past the frame is not brought to it.)
    fn photo_at_frame(&self, props: &[usize], def: &PhotoDef) -> bool {
        self.photo_prop(props).is_some_and(|prop| {
            self.prop_holders(prop).next().is_some() && self.physics.bodies[self.props[prop].body].translation().distance(self.map.point(def.frame)) <= PHOTO_SNAP
        })
    }
    /// After the rooms are judged: a half is out in its room only between being found and going up in the frame.
    /// Otherwise it is held fast out of sight at its place under the floor (as the stall keeps its stock), out of
    /// anybody's hands. One gone astray while out (fallen out of the room, or put back by anything) lies where it
    /// was found again.
    fn photo_keep(&mut self) {
        let map = self.map.clone();
        let Some(quest) = map.quest.as_ref() else { return };
        for (index, def) in quest.rooms.iter().enumerate() {
            let PuzzleDef::Wardrobe { photo: Some(photo) } = &def.puzzle else { continue };
            let Some(prop) = self.photo_prop(&def.props) else { continue };
            let out = match self.quest.runs[index].as_ref().map(|r| &r.state) {
                Some(PuzzleState::Wardrobe { photo: Some(p), .. }) if p.found && !p.placed => Some(p.spot),
                _ => None,
            };
            let (handle, home) = (self.props[prop].body, self.props[prop].home);
            let body = &self.physics.bodies[handle];
            if let Some(spot) = out {
                let at = body.translation();
                if at.distance(home.translation) < 0.05 || at.y < map.point(photo.frame).y - 6. {
                    let _ = self.photo_reveal(&photo.spots[spot].reveal);
                }
                continue;
            }
            if body.body_type() == RigidBodyType::Fixed && body.translation().distance(home.translation) < 0.01 {
                continue;
            }
            for p in self.players.values_mut() {
                if p.grab.as_ref().is_some_and(|g| g.prop == prop) {
                    p.grab = None;
                }
            }
            let body = &mut self.physics.bodies[handle];
            body.set_position(home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
            body.set_body_type(RigidBodyType::Fixed, true);
            self.revision += 1;
        }
    }
}
