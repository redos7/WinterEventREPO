// (2.35) What guests can do on the islands at the bottom (Mod/StarThreads.cs draws it).
//
// Threads. Each of the eight islands has a seal on its floor and another on the ceiling above it. Standing on an island for
// a moment lights the seal underfoot; with both of an island's lit, a thread joins them. Two guests, one on each side, do it
// as they walk; one alone goes round below and then round above before the first seals go out. All eight at once: the
// finale, then everything rests. Nobody presses anything, so there is no command: the world knows where everybody stands.
// Who plays hide and seek or tag at the time lights nothing (it would give a hider away), nor does a flying operator.
//
// The tree. A guest beside the tree on the ceiling may touch it, once: a light in the colour of their robot stays on it,
// for later evenings too (EstateSave.tree). The room stores the verified wardrobe owner, never a display name.
//
// Only the state goes out, as two properties of whole numbers, which an older client keeps and never looks at.
const MOON_ISLES: [[f32; 2]; 8] =
    [[0., -11.6], [11.3, -11.6], [11.3, 0.], [11.3, 11.6], [0., 11.6], [-11.3, 11.6], [-11.3, 0.], [-11.3, -11.6]];
const MOON_ISLE_HALF: f32 = 3.2;
/// A standing body's centre over the well's lip: below on the deck, above hanging from the ceiling, a jump included.
const MOON_FLOOR: std::ops::Range<f32> = -45.0..-42.3;
const MOON_CEILING: std::ops::Range<f32> = -40.1..-37.2;
const MOON_STAND: u64 = crate::ticks(1.);
const MOON_SEAL_KEEP: u64 = crate::ticks(240.);
const MOON_THREAD_KEEP: u64 = crate::ticks(300.);
const MOON_FINALE: u64 = crate::ticks(50.);
const MOON_REST: u64 = crate::ticks(25.);
const MOON_TREE: [f32; 2] = [0., -11.05];
const MOON_TREE_REACH: f32 = 3.1;
pub const MOON_KEY: &str = "StarlightCabaret.moon.threads";
pub const MOON_LIGHTS_KEY: &str = "StarlightCabaret.moon.lights";
pub const MOON_TOUCH_KEY: &str = "StarlightCabaret.moon.touch";

#[derive(Default)]
pub(crate) struct MoonThreads {
    /// Where each guest stands (side, island) and since when.
    stood: BTreeMap<i32, (usize, usize, u64)>,
    /// When each seal was last lit: below, above. 0: dark.
    seals: [[u64; 8]; 2],
    threads: [u64; 8],
    finale: u64,
}
impl MoonThreads {
    fn properties(&self) -> Value {
        let clock = |t: &u64| if *t == 0 { 0 } else { crate::activities::Activities::clock(*t) };
        json!(self.seals.iter().flatten().chain(&self.threads).chain([&self.finale]).map(clock).collect::<Vec<i32>>())
    }
    /// Which seal a body at `q` (from the well's lip) stands over: 0 below or 1 above, and the island.
    fn seal(q: Vector) -> Option<(usize, usize)> {
        let side = if MOON_FLOOR.contains(&q.y) { 0 } else if MOON_CEILING.contains(&q.y) { 1 } else { return None };
        let isle = MOON_ISLES.iter().position(|[x, z]| (q.x - x).abs() < MOON_ISLE_HALF && (q.z - z).abs() < MOON_ISLE_HALF)?;
        Some((side, isle))
    }
    /// True when there is something new to tell.
    fn step(&mut self, tick: u64, standing: impl Iterator<Item = (i32, (usize, usize))>) -> bool {
        let tick = tick.max(1);
        if self.finale != 0 {
            if tick < self.finale + MOON_FINALE + MOON_REST {
                // Dark again when it is over; the rest is so that nobody still standing there lights it anew at once.
                let over = tick >= self.finale + MOON_FINALE && self.threads != [0; 8];
                if over {
                    (self.seals, self.threads) = Default::default();
                }
                return over;
            }
            *self = Self::default();
            return true;
        }
        let before = std::mem::take(&mut self.stood);
        let mut news = false;
        for (actor, (side, isle)) in standing {
            let since = before.get(&actor).filter(|s| (s.0, s.1) == (side, isle)).map_or(tick, |s| s.2);
            self.stood.insert(actor, (side, isle, since));
            let seal = &mut self.seals[side][isle];
            // Kept alight while somebody stays, told again only now and then.
            if tick - since >= MOON_STAND && (*seal == 0 || tick - *seal > MOON_SEAL_KEEP / 4) {
                *seal = tick;
                news = true;
            }
        }
        for isle in 0..8 {
            let thread = &mut self.threads[isle];
            if *thread != 0 && tick - *thread > MOON_THREAD_KEEP {
                *thread = 0;
                self.seals[0][isle] = 0;
                self.seals[1][isle] = 0;
                news = true;
            }
            if *thread != 0 {
                continue;
            }
            for side in 0..2 {
                let seal = &mut self.seals[side][isle];
                if *seal != 0 && tick - *seal > MOON_SEAL_KEEP {
                    *seal = 0;
                    news = true;
                }
            }
            if self.seals[0][isle] != 0 && self.seals[1][isle] != 0 {
                *thread = tick;
                news = true;
            }
        }
        if !self.threads.contains(&0) {
            self.finale = tick;
            news = true;
        }
        news
    }
}

impl Room {
    fn moon_tick(&mut self) {
        let Some(door) = self.library_door else { return };
        if self.tick % crate::ticks(0.2) != 0 {
            return;
        }
        let well = well_origin(door);
        let standing: Vec<_> = self
            .players
            .iter()
            .filter(|(actor, p)| p.in_doorway() && !p.removed && !p.role.flying && p.tumble.is_none() && !self.quest.party.active(**actor))
            .filter_map(|(actor, p)| Some((*actor, MoonThreads::seal(self.physics.bodies[p.body].translation() - well)?)))
            .collect();
        if self.moon.step(self.tick, standing.into_iter()) {
            self.revision += 1;
        }
    }
    fn moon_put(&self, state: &mut Value) {
        if self.library_door.is_none() {
            return;
        }
        state["implemented"].as_array_mut().unwrap().push(json!("moon_threads"));
        state["implemented"].as_array_mut().unwrap().push(json!("glade_owl"));
        state["properties"][OWL_KEY] = json!(self.owl.told(self.tick));
        state["properties"][MOON_KEY] = self.moon.properties();
        state["properties"][MOON_LIGHTS_KEY] =
            json!(self.activities.tree.iter().map(|l| (l.spot as i32) << 8 | l.colour as i32).collect::<Vec<_>>());
    }
    /// Down there, which light on the tree is this guest's: they are told it, to know it among the others.
    fn moon_light_of(&self, p: &Player) -> Option<u16> {
        if !p.in_doorway() || self.activities.tree.is_empty() {
            return None;
        }
        let who = p.finery_identity?;
        self.activities.tree.iter().find(|l| l.who == who).map(|l| l.spot)
    }
    /// The guest's own light: one a person, whatever they are connected as.
    fn moon_touch(&mut self, actor: i32) -> Result<()> {
        let door = self.library_door.ok_or("unsupported_property")?;
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let q = self.physics.bodies[p.body].translation() - well_origin(door);
        if !p.in_doorway() || p.tumble.is_some() || !MOON_CEILING.contains(&q.y)
            || (q.x - MOON_TREE[0]).hypot(q.z - MOON_TREE[1]) > MOON_TREE_REACH
        {
            return Err("out_of_reach".into());
        }
        let who = p.finery_identity.ok_or("out_of_reach")?;
        let colour = p.colors.get(..2).and_then(|c| u8::from_str_radix(c, 16).ok()).unwrap_or(0);
        if crate::activities::TreeLight::add(&mut self.activities.tree, who, colour) {
            self.revision += 1;
        }
        Ok(())
    }
}

#[cfg(test)]
mod moon_tests {
    use super::*;
    use crate::activities::TreeLight;

    fn room(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("moon".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join_fixture(a, format!("guest-{a}")).unwrap();
        }
        r
    }
    fn put(r: &mut Room, actor: i32, side: usize, isle: usize) {
        // The far corner of the island: clear of what stands on the ceiling.
        let [x, z] = MOON_ISLES[isle];
        let (x, z) = (x + 2.5 * if x == 0. { 1. } else { x.signum() }, z + 2.5 * if z == 0. { 1. } else { z.signum() });
        let at = well_origin(r.library_door.unwrap()) + Vector::new(x, if side == 0 { -44.15 } else { -38.224 }, z);
        r.warp(actor, at, None);
        r.players.get_mut(&actor).unwrap().set_doorway(&mut r.physics, true);
    }
    fn wait(r: &mut Room, seconds: f64) {
        for _ in 0..crate::ticks(seconds) {
            r.step();
        }
    }
    fn lit(r: &Room) -> usize {
        r.moon.threads.iter().filter(|t| **t != 0).count()
    }

    #[test]
    fn two_guests_join_the_islands_and_the_finale_ends_dark() {
        let mut r = room(2);
        for isle in 0..8 {
            put(&mut r, 1, 0, isle);
            put(&mut r, 2, 1, isle);
            assert!(r.players[&2].in_doorway());
            wait(&mut r, 1.6);
            assert_eq!(lit(&r), isle + 1, "island {isle}: {:?}", r.moon.seals);
        }
        assert!(r.moon.finale != 0);
        // A late guest is told all of it.
        r.join_fixture(3, "late".into()).unwrap();
        let told = r.snapshot()["properties"][MOON_KEY].as_array().unwrap().clone();
        assert!(told.len() == 25 && told.iter().all(|v| v.as_i64().unwrap() != 0));
        wait(&mut r, 51.);
        assert_eq!((lit(&r), r.moon.seals), (0, [[0; 8]; 2]));
        wait(&mut r, 26.);
        assert_eq!(r.moon.finale, 0);
        wait(&mut r, 1.5);
        assert!(r.moon.seals[0][7] != 0, "it can all be done again");
    }

    #[test]
    fn one_alone_goes_round_twice() {
        let mut r = room(1);
        for side in 0..2 {
            for isle in 0..8 {
                put(&mut r, 1, side, isle);
                wait(&mut r, 6.);
                assert_eq!(lit(&r), if side == 0 { 0 } else { isle + 1 });
            }
        }
        assert!(r.moon.finale != 0);
    }

    #[test]
    fn seals_and_threads_go_out_and_passing_by_lights_nothing() {
        let mut r = room(2);
        put(&mut r, 1, 0, 1);
        wait(&mut r, 0.6);
        assert_eq!(r.moon.seals, [[0; 8]; 2]);
        wait(&mut r, 1.);
        assert!(r.moon.seals[0][1] != 0);
        put(&mut r, 2, 1, 1);
        wait(&mut r, 1.6);
        assert_eq!(lit(&r), 1);
        for a in 1..=2 {
            r.quest_to_hall(a);
        }
        let at = r.moon.threads[1];
        r.tick = at + MOON_THREAD_KEEP;
        wait(&mut r, 0.5);
        assert_eq!((lit(&r), r.moon.seals), (0, [[0; 8]; 2]));
    }

    #[test]
    fn four_guests_resume_the_threads_without_inheriting_standing_time() {
        let mut r = room(3);
        put(&mut r, 1, 0, 0);
        put(&mut r, 2, 1, 0);
        put(&mut r, 3, 0, 1);
        wait(&mut r, 1.5);
        assert_eq!(lit(&r), 1);
        r.join_fixture(4, "late".into()).unwrap();
        assert_ne!(r.snapshot()["properties"][MOON_KEY][16], 0);
        put(&mut r, 4, 1, 1);
        wait(&mut r, 0.7);
        r.leave(4).unwrap();
        r.join_fixture(7, "late".into()).unwrap();
        put(&mut r, 7, 1, 1);
        wait(&mut r, 0.6);
        assert_eq!(lit(&r), 1);
        wait(&mut r, 0.7);
        assert_eq!(lit(&r), 2);
        for isle in [2, 4, 6] {
            for (actor, side, offset) in [(1, 0, 0), (2, 1, 0), (3, 0, 1), (7, 1, 1)] {
                put(&mut r, actor, side, isle + offset);
            }
            wait(&mut r, 1.5);
        }
        assert_ne!(r.moon.finale, 0);
        assert_eq!(lit(&r), 8);
    }

    #[test]
    fn a_departing_guest_cannot_finish_a_seal_or_lend_a_head_start() {
        let mut r = room(3);
        r.set_role(3, StageRole::Host).unwrap();
        put(&mut r, 1, 0, 1);
        put(&mut r, 2, 1, 1);
        wait(&mut r, 0.8);
        r.kick(3, 2, "test").unwrap();
        wait(&mut r, 0.6); // Still connected while the adapter closes.
        assert_ne!(r.moon.seals[0][1], 0);
        assert_eq!(lit(&r), 0);
        assert!(!r.moon.stood.contains_key(&2));

        put(&mut r, 1, 0, 4);
        wait(&mut r, 0.8);
        r.leave(1).unwrap();
        r.join_fixture(1, "newcomer".into()).unwrap();
        put(&mut r, 1, 0, 4);
        wait(&mut r, 0.6);
        assert_eq!(r.moon.seals[0][4], 0);
        wait(&mut r, 0.8);
        assert_ne!(r.moon.seals[0][4], 0);
    }

    #[test]
    fn those_in_a_game_and_those_on_the_estate_light_nothing() {
        let mut r = room(4);
        put(&mut r, 1, 0, 2);
        r.players.get_mut(&1).unwrap().set_doorway(&mut r.physics, false);
        wait(&mut r, 0.4);
        assert!(r.moon.stood.is_empty(), "the snow over the same place");
        put(&mut r, 2, 0, 3);
        wait(&mut r, 0.4);
        assert!(r.moon.stood.contains_key(&2));
        r.quest_to_hall(2);
        wait(&mut r, 0.4);
        assert!(r.moon.stood.is_empty(), "taken to the hall in the middle of it");
        // Hide and seek: hiding on an island must not light it.
        r.set_role(4, StageRole::Host).unwrap();
        r.quest_command(4, QuestCommand::PartyOpen { mode: "hide".into(), seconds: 0 }).unwrap();
        r.quest_command(4, QuestCommand::PartyStart { actors: vec![1, 2, 3] }).unwrap();
        for actor in 1..=3 {
            assert!(r.quest.party.active(actor));
            put(&mut r, actor, 0, 5);
        }
        wait(&mut r, 1.6);
        assert_eq!(r.moon.seals, [[0; 8]; 2]);
        r.quest_command(4, QuestCommand::PartyStop).unwrap();
        for actor in 1..=2 {
            put(&mut r, actor, actor as usize - 1, 5);
        }
        wait(&mut r, 1.6);
        assert_eq!(lit(&r), 1, "and afterwards all is as before");
    }

    #[test]
    fn a_light_a_person_and_it_is_there_the_next_evening() {
        let mut r = room(2);
        let touch = |r: &mut Room, a| r.action(a, Action::Property { key: MOON_TOUCH_KEY.into(), expected: json!(0), value: json!(1) });
        let by_the_tree = |r: &mut Room, a| {
            let at = well_origin(r.library_door.unwrap()) + Vector::new(2.17, -38.224, -11.6);
            r.warp(a, at, None);
            r.players.get_mut(&a).unwrap().set_doorway(&mut r.physics, true);
        };
        assert_eq!(touch(&mut r, 1), Err("out_of_reach".into()));
        by_the_tree(&mut r, 1);
        r.action(1, Action::Colors { colors: "07".into() }).unwrap();
        touch(&mut r, 1).unwrap();
        r.action(1, Action::Colors { colors: "09".into() }).unwrap();
        touch(&mut r, 1).unwrap();
        assert_eq!(r.activities.tree.len(), 1);
        assert_eq!(r.activities.tree[0].colour, 7);
        // Gone and back as another connection.
        r.leave(1).unwrap();
        r.join_fixture(5, "guest-1".into()).unwrap();
        by_the_tree(&mut r, 5);
        touch(&mut r, 5).unwrap();
        assert_eq!(r.activities.tree.len(), 1);
        let text = serde_json::to_string(&r.estate()).unwrap();
        assert!(!text.contains("guest"));
        let saved: crate::activities::EstateSave = serde_json::from_str(&text).unwrap();
        let mut next = room(0);
        next.activities.set_estate(saved);
        assert_eq!(next.snapshot()["properties"][MOON_LIGHTS_KEY], r.snapshot()["properties"][MOON_LIGHTS_KEY]);
    }

    #[test]
    fn a_full_tree_lets_its_oldest_light_go_and_an_untouched_one_saves_nothing() {
        let mut tree = vec![];
        for i in 0..TreeLight::MOST as u64 + 3 {
            assert!(TreeLight::add(&mut tree, i + 1, 1));
        }
        assert_eq!(tree.len(), TreeLight::MOST);
        assert_eq!(tree[0].who, 4);
        let mut spots: Vec<_> = tree.iter().map(|l| l.spot).collect();
        spots.sort();
        spots.dedup();
        assert_eq!(spots.len(), TreeLight::MOST);
        let empty = serde_json::to_string(&crate::activities::EstateSave::default()).unwrap();
        assert!(!empty.contains("tree"), "a save without lights reads as before");
        let old: crate::activities::EstateSave = serde_json::from_str("{}").unwrap();
        assert!(old.tree.is_empty());
    }
}
