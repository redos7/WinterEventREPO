// «Туда» (2.30): the host walks into a quest room to look in on it from the host desk's «Комнаты», and back.
//
// Sent as the quest command {"do":"visit","room":id} / {"do":"back"} (the adapter forwards `quest`).
// The visit reuses the operator's jump (stage_roles.rs role_goto: a server warp, the point to come back to remembered
// in `role.return_position`) but the host arrives ON FOOT and visible, so that the team sees who came in. A visitor is
// not a member of the room's run: the quest counts only the run's own slots (quest_owner, the members present, the
// presses of the room's team), so a visit cannot start, fail, block or score anything and takes no place of the room
// (rooms have no head count: a team fits by its own size). What a pair of hands could still change is refused while
// visiting: pressing the room's buttons, taking hold of its props, throwing, making snow (`visit_refuses`).
// The host stands by the room's arrival spots (where a team comes in), clear of the spots themselves, of the board
// and the room's props, of people and of furniture (rays against the room's colliders), facing the board.
// The night run is the train, not a room: refused (`visit_voyage`).

/// Who may visit (one place to change it).
pub(crate) const VISIT_ROLE: StageRole = StageRole::Host;
/// How close to a spot a team arrives at, to the board (the puzzle's working wall), to a prop of the room and to
/// another body the host may be set down (metres, across the floor).
const VISIT_SPAWN_GAP: f32 = 1.4;
const VISIT_BOARD_GAP: f32 = 2.0;
const VISIT_PROP_GAP: f32 = 1.2;
const VISIT_BODY_GAP: f32 = 1.2;
/// A standing body's centre above the floor (the authored spawns stand at 0.9).
const VISIT_STAND: f32 = 0.9;
impl Room {
    /// The actions a visitor's hands may not do in the room they look in on.
    pub(crate) fn visit_refuses(&self, actor: i32, action: &Action) -> bool {
        // At the prison's bars a mug may be held and handed in (prison_life.rs).
        if self.at_the_bars(actor) {
            return self.bars_refuse(actor, action);
        }
        self.players.get(&actor).is_some_and(|p| p.role.visit.is_some())
            && matches!(action, Action::QuestPress { .. } | Action::PropGrab { .. } | Action::PropThrow { .. } | Action::SnowMake { .. })
    }
    /// Where in room `index` the host is set down, and the yaw (degrees) that faces its board; None: nowhere free.
    pub(crate) fn visit_spot(&self, actor: i32, index: usize) -> Option<(Vector, f32)> {
        let def = self.map.quest.as_ref()?.rooms.get(index)?;
        let centre = self.map.point(def.center);
        let board = self.map.point([def.board[0], def.board[1], def.board[2]]);
        let spawns: Vec<Vector> = def.spawns.iter().map(|s| self.map.point(*s)).collect();
        let entrance = if spawns.is_empty() { centre } else { spawns.iter().fold(Vector::ZERO, |a, s| a + *s) / spawns.len() as f32 };
        let props: Vec<Vector> = def.props.iter().filter_map(|i| self.props.get(*i)).map(|p| self.physics.bodies[p.body].translation()).collect();
        let bodies: Vec<Vector> = self.players.iter().filter(|(a, _)| **a != actor).map(|(_, p)| self.physics.bodies[p.body].translation()).collect();
        let people: Vec<ColliderHandle> = self.players.values().map(|p| p.collider).collect();
        let not_people = |handle: ColliderHandle, _: &Collider| !people.contains(&handle);
        let filter = QueryFilter::default().exclude_sensors().predicate(&not_people);
        let across = |a: Vector, b: Vector| (a.x - b.x).hypot(a.z - b.z);
        let (hx, hz) = (def.size[0] / 2. - 0.6, def.size[2] / 2. - 0.6);
        let floor = centre.y;
        let mut best: Option<(f32, Vector)> = None;
        let steps = |h: f32| ((h * 2.) / 0.5).floor().max(0.) as i32;
        for i in 0..=steps(hx) {
            for k in 0..=steps(hz) {
                let at = Vector::new(centre.x - hx + i as f32 * 0.5, floor, centre.z - hz + k as f32 * 0.5);
                if spawns.iter().any(|s| across(*s, at) < VISIT_SPAWN_GAP) || across(board, at) < VISIT_BOARD_GAP
                    || props.iter().any(|p| across(*p, at) < VISIT_PROP_GAP) || bodies.iter().any(|b| across(*b, at) < VISIT_BODY_GAP && (b.y - floor).abs() < 3.)
                {
                    continue;
                }
                // The floor itself under the spot (no table, chest or rail there), and nothing within reach around the chest.
                let top = floor + 2.2;
                let Some((_, fall)) = self.physics.cast_ray(&Ray::new(Vector::new(at.x, top, at.z), Vector::NEG_Y), 3., true, filter) else { continue };
                let ground = top - fall;
                if (ground - floor).abs() > 0.2 {
                    continue;
                }
                let chest = Vector::new(at.x, ground + 1.0, at.z);
                let blocked = (0..8).any(|d| {
                    let a = d as f32 * std::f32::consts::FRAC_PI_4;
                    self.physics.cast_ray(&Ray::new(chest, Vector::new(a.cos(), 0., a.sin())), 0.5, true, filter).is_some()
                });
                if blocked {
                    continue;
                }
                // Nearest to where a team comes in; of two as near, the one further from the board.
                let score = across(entrance, at) - 0.1 * across(board, at);
                if best.is_none_or(|(s, _)| score < s) {
                    best = Some((score, Vector::new(at.x, ground + VISIT_STAND, at.z)));
                }
            }
        }
        let (_, pos) = best?;
        let yaw = (board.x - pos.x).atan2(board.z - pos.z).to_degrees();
        Some((pos, yaw))
    }
    /// The host into room `room` (its id), on foot.
    pub(crate) fn role_visit(&mut self, actor: i32, room: &str) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.role.kind != VISIT_ROLE {
            return Err("host_required".into());
        }
        if room == PRISON_ROOM && (p.wing.is_none() || p.role.visit.is_some()) {
            return self.jail_visit(actor);
        }
        let index = self.quest_room(room)?;
        if matches!(self.quest_def()?.rooms[index].puzzle, PuzzleDef::Voyage { .. }) {
            return Err("visit_voyage".into());
        }
        // In a room as a member of a running team: not a visit (the host's own team plays it).
        if p.wing.is_some() && p.role.visit.is_none() {
            return Err("team_is_playing".into());
        }
        if p.role.visit == Some(index) {
            return Ok(());
        }
        let (pos, _) = self.visit_spot(actor, index).ok_or("visit_no_room")?;
        let back = self.role_anchor(actor);
        self.warp(actor, pos, Some(index));
        let p = self.players.get_mut(&actor).unwrap();
        p.role.visit = Some(index);
        p.role.return_position = back;
        Ok(())
    }
    /// The host back from a visit: to where they stood, or to a free arrival in the hall if that spot is taken now.
    pub(crate) fn role_back(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.role.visit.is_none() {
            return Err("not_visiting".into());
        }
        if self.at_the_bars(actor) {
            self.guest_home(actor);
            return Ok(());
        }
        let pos = self.role_return_point(actor).unwrap_or_else(|_| self.hall_point(actor));
        self.warp(actor, pos, None);
        let p = self.players.get_mut(&actor).unwrap();
        p.role.return_position = None;
        Ok(())
    }
}

#[cfg(test)]
mod visit_tests {
    use super::*;
    /// The shipped map; guests 1..=guests, the host 9, the DJ 8, an operator 7.
    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("visit".into(), map, 7).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest{actor}")).unwrap();
        }
        for (actor, role) in [(9, StageRole::Host), (8, StageRole::Dj), (7, StageRole::Operator)] {
            r.join(actor, format!("staff{actor}")).unwrap();
            r.set_role(actor, role).unwrap();
        }
        for _ in 0..10 {
            r.step();
        }
        r
    }
    fn at(r: &Room, actor: i32) -> Vector {
        r.physics.bodies[r.players[&actor].body].translation()
    }
    fn rooms(r: &Room) -> Vec<(usize, String, bool)> {
        r.map.quest.as_ref().unwrap().rooms.iter().enumerate().map(|(i, d)| (i, d.id.clone(), matches!(d.puzzle, PuzzleDef::Voyage { .. }))).collect()
    }
    /// Team 1 = guests 1..=n, started into `id`.
    fn start(r: &mut Room, n: i32, id: &str) -> usize {
        for actor in 1..=n {
            r.quest_command(9, QuestCommand::Assign { actor, team: 1 }).unwrap();
        }
        r.quest_command(9, QuestCommand::Start { team: 1, room: id.into() }).unwrap();
        r.quest_room(id).unwrap()
    }
    #[test]
    fn staff_leaving_the_moon_library_return_to_an_estate_floor() {
        let mut r = room(1);
        let well = well_origin(r.library_door.unwrap());
        let archive = well + Vector::new(-1.03, 0.85, -3.12);
        let workshop = well + Vector::new(13., -26.15, 55.8);
        let arrive = |r: &mut Room, actor, at| {
            r.warp(actor, at, None);
            r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
        };
        let check = |r: &mut Room, actor| {
            let p = &r.players[&actor];
            assert!(!p.in_doorway() && !p.role.flying && p.wing.is_none());
            let landed = at(r, actor);
            assert!(r.map.arrivals.iter().any(|a| landed.distance(r.map.point(*a)) < 0.5),
                "staff {actor} returned without the hidden floor at {landed:?}");
            for _ in 0..crate::ticks(0.8) { r.step(); }
            assert!(r.players[&actor].grounded && at(r, actor).distance(landed) < 0.6);
        };
        for room in ["wardrobe", PRISON_ROOM] {
            arrive(&mut r, 9, archive);
            r.quest_command(9, QuestCommand::Visit { room: room.into() }).unwrap();
            r.quest_command(9, QuestCommand::Back).unwrap();
            check(&mut r, 9);
        }
        arrive(&mut r, 8, archive);
        r.action(8, Action::RolePrimary).unwrap();
        r.action(8, Action::RolePrimary).unwrap();
        check(&mut r, 8);
        arrive(&mut r, 7, archive);
        r.action(7, Action::RoleFlight).unwrap();
        r.action(7, Action::RoleFlight).unwrap();
        check(&mut r, 7);
        arrive(&mut r, 7, workshop);
        r.action(7, Action::RoleGoto { actor: 1 }).unwrap();
        r.action(7, Action::RoleFollow { actor: 9 }).unwrap();
        r.set_role(7, StageRole::Guest).unwrap();
        check(&mut r, 7);
    }

    #[test]
    fn only_the_host_may_visit() {
        let mut r = room(1);
        for actor in [1, 8, 7] {
            assert_eq!(r.quest_command(actor, QuestCommand::Visit { room: "wardrobe".into() }).unwrap_err().to_string(), "host_required", "actor {actor}");
        }
        r.quest_command(9, QuestCommand::Visit { room: "wardrobe".into() }).unwrap();
        assert_eq!(r.players[&9].wing, Some(r.quest_room("wardrobe").unwrap()));
        assert_eq!(r.players[&9].role.visit, r.players[&9].wing);
        assert_eq!(r.quest_command(1, QuestCommand::Back).unwrap_err().to_string(), "host_required");
        r.quest_command(9, QuestCommand::Back).unwrap();
        assert_eq!(r.quest_command(9, QuestCommand::Back).unwrap_err().to_string(), "not_visiting");
        assert_eq!(r.quest_command(9, QuestCommand::Visit { room: "nowhere".into() }).unwrap_err().to_string(), "unknown_room");
    }
    #[test]
    fn every_room_has_a_spot_by_its_entrance_and_the_night_run_is_refused() {
        let mut r = room(0);
        for (index, id, voyage) in rooms(&r) {
            if voyage {
                assert_eq!(r.quest_command(9, QuestCommand::Visit { room: id.clone() }).unwrap_err().to_string(), "visit_voyage");
                continue;
            }
            r.quest_command(9, QuestCommand::Visit { room: id.clone() }).unwrap_or_else(|e| panic!("{id}: {e}"));
            for _ in 0..crate::ticks(1.) {
                r.step();
            }
            let def = &r.map.quest.as_ref().unwrap().rooms[index];
            let (c, me) = (r.map.point(def.center), at(&r, 9));
            assert!((me.x - c.x).abs() < def.size[0] / 2. && (me.z - c.z).abs() < def.size[2] / 2., "{id}: the host stands inside the room: {me:?}");
            assert!((me.y - c.y - VISIT_STAND).abs() < 0.35, "{id}: on the floor after a second, not falling or stuck: {:.2}", me.y - c.y);
            let board = r.map.point([def.board[0], def.board[1], def.board[2]]);
            assert!((me.x - board.x).hypot(me.z - board.z) >= VISIT_BOARD_GAP - 0.3, "{id}: clear of the board");
            assert_eq!(r.players[&9].wing, Some(index), "{id}");
            eprintln!("visit {id}: {:.1},{:.1} (room centre {:.1},{:.1})", me.x - c.x, me.z - c.z, 0., 0.);
        }
    }
    #[test]
    fn a_visit_to_a_full_running_room_changes_nothing_of_its_run() {
        // The same evening twice (same seed): the host looks in on one of them.
        let id = "wardrobe";
        let make = || {
            let mut r = room(4);
            let index = start(&mut r, 4, id);
            for _ in 0..crate::ticks(2.) {
                r.step();
            }
            (r, index)
        };
        let (mut seen, index) = make();
        let (mut alone, _) = make();
        let most = seen.map.quest.as_ref().unwrap().rooms[index].spawns.len();
        assert_eq!(seen.quest.runs[index].as_ref().unwrap().slots.len(), most, "the room is full");
        seen.quest_command(9, QuestCommand::Visit { room: id.into() }).unwrap();
        let me = at(&seen, 9);
        for a in 1..=4 {
            let b = at(&seen, a);
            assert!((b.x - me.x).hypot(b.z - me.z) >= VISIT_BODY_GAP - 0.05, "not on top of guest {a}");
        }
        // The visitor's hands do nothing there.
        assert_eq!(seen.action(9, Action::QuestPress { button: 0, begun: None, attempt: None }).unwrap_err().to_string(), "visiting");
        let prop = seen.map.quest.as_ref().unwrap().rooms[index].props.first().copied().unwrap_or(0);
        assert_eq!(seen.action(9, Action::PropGrab { prop, point: None }).unwrap_err().to_string(), "visiting");
        for _ in 0..crate::ticks(5.) {
            seen.step();
            alone.step();
        }
        let (a, b) = (seen.quest_snapshot(), alone.quest_snapshot());
        assert_eq!(a["rooms"][index], b["rooms"][index], "the run is the same with and without the visit");
        assert_eq!(a["teams"], b["teams"], "the host joined no team");
        assert!(!seen.quest.runs[index].as_ref().unwrap().slots.contains(&9));
        assert_eq!(seen.quest_owner(index, seen.quest.runs[index].as_ref().unwrap(), 0), alone.quest_owner(index, alone.quest.runs[index].as_ref().unwrap(), 0));
        // A visit to an idle room starts nothing either; a team can still be started into a room the host stands in.
        let idle = seen.quest_room("kitchen").unwrap();
        seen.quest_command(9, QuestCommand::Visit { room: "kitchen".into() }).unwrap();
        for _ in 0..crate::ticks(2.) {
            seen.step();
        }
        assert!(seen.quest.runs[idle].is_none(), "looking in starts nothing");
    }
    #[test]
    fn back_to_where_the_host_stood_or_to_the_hall_when_that_is_taken() {
        let mut r = room(1);
        let before = at(&r, 9);
        r.quest_command(9, QuestCommand::Visit { room: "boiler".into() }).unwrap();
        r.quest_command(9, QuestCommand::Visit { room: "library".into() }).unwrap();
        assert_eq!(r.players[&9].role.visit, Some(r.quest_room("library").unwrap()), "room to room");
        r.quest_command(9, QuestCommand::Back).unwrap();
        let back = at(&r, 9);
        assert!((back - before).length() < 0.05, "back where the host stood: {back:?} vs {before:?}");
        assert!(r.players[&9].wing.is_none() && r.players[&9].role.visit.is_none());
        // Somebody stands on the spot meanwhile: the host comes back to a free arrival of the hall.
        r.quest_command(9, QuestCommand::Visit { room: "boiler".into() }).unwrap();
        let guest = r.players[&1].body;
        r.physics.bodies[guest].set_translation(before, true);
        r.quest_command(9, QuestCommand::Back).unwrap();
        let back = at(&r, 9);
        assert!((back.x - before.x).hypot(back.z - before.z) >= 0.7, "not into the guest");
        assert!(r.players[&9].wing.is_none());
    }
    #[test]
    fn a_reset_or_losing_the_role_ends_the_visit_in_the_hall() {
        let mut r = room(0);
        r.quest_command(9, QuestCommand::Visit { room: "boiler".into() }).unwrap();
        r.quest_command(9, QuestCommand::Reset).unwrap();
        assert!(r.players[&9].wing.is_none() && r.players[&9].role.visit.is_none(), "a reset brings everybody back");
        r.quest_command(9, QuestCommand::Visit { room: "boiler".into() }).unwrap();
        r.set_role(9, StageRole::Guest).unwrap();
        assert!(r.players[&9].wing.is_none() && r.players[&9].role.visit.is_none(), "a former host is not left in a room");
        assert!(r.quest_snapshot()["rooms"].as_array().unwrap().iter().all(|x| x["team"].as_u64().unwrap_or(0) == 0));
    }
}
