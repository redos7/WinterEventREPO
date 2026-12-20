//! The nine estate toys run on room time. Only a button number goes up.
//! A spectator joining halfway through a performance gets its phase and start.
use super::{Activities, Result, Vector};
use serde_json::{Value, json};

#[derive(Clone, Default, Debug)]
pub struct Parlours {
    toys: [(u8, Option<u64>); 9],
    dial: (u8, Option<u64>),
    fox: (u8, Option<u64>, i32),
    // Presentation clocks are transient. Only successful activity transitions
    // may change them, even where several buttons lead to the same result.
    pub(super) workshop: i32,
    pub(super) bells: [i32; 3],
    pub(super) letter: i32,
    pub(super) seals: [i32; 3],
    pub(super) scope: i32,
    pub(super) rail: [i32; 4],
    pub(super) globe_tap: i32,
}

// Contact centres in estate metres. A wall-mounted toy can only be used
// from the room side. See EstateParlours.cs and Authoring/verify_parlours.py.
const CONTACTS: [[f32; 3]; 9] = [
    [3.52, 1.21, -12.80],
    [-12.12, 1.13, -9.56],
    [11.76, 1.04, -9.13],
    [-13.39, 1.38, -12.99],
    [20.51, 1.13, -10.75],
    [-5.39, 1.16, -34.02],
    [-3.12, 1.14, -35.04],
    [9., 1.08, -35.04],
    [3.56, 1.13, -38.55],
];
const MODES: [u8; 9] = [2, 3, 4, 3, 3, 3, 2, 5, 3];

// Keep static shapes out of the authored quest layout. The matching client
// cases stay in the world even when their animated meshes are culled.
pub(crate) fn colliders() -> impl Iterator<Item = crate::world::BoxDef> {
    [
        ([3.52, 1.34, -13.52], [0.77, 2.68, 0.79]),
        ([3.52, 1.22, -13.14], [0.56, 0.32, 0.58]),
        ([-3.52, 1.34, -13.52], [0.77, 2.68, 0.79]),
        ([-3.52, 1.22, -13.14], [0.56, 0.32, 0.58]),
        ([-12.12, 1.15, -9.26], [0.67, 0.94, 0.53]),
        ([-13.24, 1.05, -12.99], [0.32, 1.91, 1.32]),
        ([20.78, 1.35, -10.75], [0.48, 2.7, 2.52]),
        ([-5.25, 1.45, -34.02], [0.36, 2.52, 1.79]),
        ([-3.12, 1.54, -35.28], [1.71, 2.68, 0.44]),
        ([9.0, 0.84, -35.20], [2.87, 0.89, 0.24]),
        ([7.31, 1.24, -34.87], [0.76, 2.23, 0.39]),
        ([6.62, 0.95, -35.11], [0.69, 1.65, 0.4]),
        ([10.69, 1.24, -34.87], [0.76, 2.23, 0.39]),
        ([11.38, 0.95, -35.11], [0.69, 1.65, 0.4]),
        ([3.79, 1.54, -38.55], [0.25, 2.69, 5.1]),
        ([3.53, 1.77, -38.55], [0.38, 2.17, 2.09]),
    ]
    .into_iter()
    .map(|(center, size)| crate::world::BoxDef {
        name: "Parlour case".into(),
        center,
        size,
        yaw: 0.,
    })
}

impl Parlours {
    pub(super) fn properties(&self, mut put: impl FnMut(&str, Value)) {
        let (route, start) = self.dial;
        put("parlour.dial", json!([route, start.map(Activities::clock).unwrap_or(0)]));
        let (mode, start, actor) = self.fox;
        put("parlour.fox", json!([mode, start.map(Activities::clock).unwrap_or(0)]));
        put("parlour.fox.actor", json!(actor));
        put("cue.workshop", json!(self.workshop));
        put("cue.letter", json!(self.letter));
        put("cue.scope", json!(self.scope));
        put("rail.tap", json!(self.globe_tap));
        for i in 0..3 {
            put(&format!("cue.bell{i}"), json!(self.bells[i]));
            put(&format!("cue.seal{i}"), json!(self.seals[i]));
        }
        for (i, stamp) in self.rail.iter().enumerate() {
            put(&format!("cue.rail{i}"), json!(stamp));
        }
        for (id, &(mode, at)) in self.toys.iter().enumerate() {
            put(
                &format!("parlour.{id}"),
                json!([mode, at.map(Activities::clock).unwrap_or(0)]),
            );
        }
    }

    pub(super) fn press(
        &mut self,
        id: &str,
        actor: i32,
        pos: Vector,
        tick: u64,
        button: Option<i32>,
    ) -> Result<()> {
        if id == "fox" {
            let Some(mode @ 1..=2) = button else {
                return Err("invalid_button".into());
            };
            Activities::near(pos, [6.66, 0.63, -19.12], 1.7_f32.sqrt())?;
            // A second stroke may overlap its predecessor. A toss needs
            // both paws free until the return bounce has finished.
            let busy = if self.fox.0 == 2 { 3.2 } else { 0.48 };
            if self.fox.1.is_some_and(|s| tick.saturating_sub(s) < crate::ticks(busy)) {
                return Err("toy_busy".into());
            }
            self.fox = (mode as u8, Some(tick), actor);
            return Ok(());
        }
        if id == "dial" {
            if button != Some(1) || pos.z >= -7.5 {
                return Err("invalid_button".into());
            }
            Activities::near(pos, [-2.03, 1.53, -7.93], 1.88)?;
            let (route, start) = self.dial;
            if start.is_some_and(|s| tick.saturating_sub(s) < crate::ticks(0.24)) {
                return Err("toy_busy".into());
            }
            self.dial = (route % 3 + 1, Some(tick));
            return Ok(());
        }
        let id: usize = id.parse().map_err(|_| "invalid_toy")?;
        let &(mode, last) = self.toys.get(id).ok_or("invalid_toy")?;
        let button = button.ok_or("missing_button")?;
        let count = match id {
            0 => 2,
            7 => 5,
            _ => 1,
        };
        if !(1..=count).contains(&button) {
            return Err("invalid_button".into());
        }
        let mut at = Vector::from_array(CONTACTS[id]);
        if id == 0 && button == 2 {
            at.x = -at.x;
        }
        if id == 7 {
            at.x += (button - 3) as f32 * 0.58;
        }
        let front = match id {
            1 | 2 => at.z - pos.z,
            3..=5 | 8 => at.x - pos.x,
            _ => pos.z - at.z,
        };
        let inside = match id {
            0 | 6 => pos.x.abs() < 5.,
            1 => pos.x > -13.,
            2 => pos.x < 13.,
            3 => pos.z > -14.,
            5 => pos.z > -35.5,
            8 => pos.x < 4.,
            _ => true,
        };
        if !inside || front < 0. || pos.y < 0.1 || pos.y > 2.6 {
            return Err("out_of_reach".into());
        }
        Activities::near(pos, at.to_array(), 2.48)?;
        let age = last.map_or(u64::MAX, |start| tick.saturating_sub(start));
        if age < crate::ticks(0.24) {
            return Err("toy_busy".into());
        }
        let next = match id {
            0 | 7 => button as u8,
            // Wind the mantel clock, then tap again to select the current chime.
            2 if mode == 1 && age < crate::ticks(5.) => {
                if age < crate::ticks(1.8) {
                    2
                } else if age < crate::ticks(3.2) {
                    3
                } else {
                    4
                }
            }
            2 => 1,
            _ => mode % MODES[id] + 1,
        };
        self.toys[id] = (next, Some(tick));
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::world::{Action, Map, Room};
    use std::sync::Arc;

    #[test]
    fn courtyard_fox_shares_pet_time_and_rejects_stale_or_distant_pets() {
        const FOX: &str = "StarlightCabaret.parlour.fox";
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        map.arrivals[0] = [6.0, 0.55, -19.12];
        map.arrivals[1] = [7.3, 0.55, -19.12];
        map.arrivals[2] = [4.0, 0.55, -19.12];
        let mut room = Room::new("fox".into(), Arc::new(map), 1).unwrap();
        room.open = true;
        room.tick = 100;
        let pet = |expected: Value, button: i32| -> Action {
            serde_json::from_value(json!({
                "action":"property", "key":FOX, "expected":expected, "value":button
            })).unwrap()
        };
        room.join(1, "first".into()).unwrap();
        let idle = json!([0, 0]);
        assert!(room.action(1, pet(Value::Null, 1)).is_err());
        assert!(room.action(1, pet(idle.clone(), 3)).is_err());
        room.action(1, pet(idle.clone(), 1)).unwrap();
        let start = json!([1, Activities::clock(room.tick)]);
        room.tick += crate::ticks(0.48) - 1;
        room.join(2, "late".into()).unwrap();
        room.join(3, "far".into()).unwrap();
        assert_eq!(room.snapshot()["properties"][FOX], start);
        assert_eq!(room.action(2, pet(idle, 1)).unwrap_err(), "state_changed");
        assert_eq!(room.action(2, pet(start.clone(), 1)).unwrap_err(), "toy_busy");
        room.tick += 1;
        assert_eq!(room.action(3, pet(start.clone(), 1)).unwrap_err(), "out_of_reach");
        room.action(2, pet(start, 1)).unwrap();
        let stroke = json!([1, Activities::clock(room.tick)]);
        let who = "StarlightCabaret.parlour.fox.actor";
        assert_eq!(room.snapshot()["properties"][FOX], stroke);
        assert_eq!(room.snapshot()["properties"][who], 2);
        room.tick += crate::ticks(0.48);
        assert_eq!(room.action(3, pet(stroke.clone(), 2)).unwrap_err(), "out_of_reach");
        room.action(1, pet(stroke.clone(), 2)).unwrap();
        let game = json!([2, Activities::clock(room.tick)]);
        room.tick += crate::ticks(3.2) - 1;
        assert_eq!(room.snapshot()["properties"][FOX], game);
        assert_eq!(room.snapshot()["properties"][who], 1);
        assert_eq!(room.action(2, pet(stroke, 2)).unwrap_err(), "state_changed");
        for button in [1, 2] {
            assert_eq!(room.action(2, pet(game.clone(), button)).unwrap_err(), "toy_busy");
        }
        room.tick += 1;
        room.action(2, pet(game, 1)).unwrap();
        assert_eq!(room.snapshot()["properties"][who], 2);
    }

    #[test]
    fn native_globe_taps_share_one_cooldown_and_keep_the_winding() {
        const WIND: &str = "StarlightCabaret.rail.globe";
        const TAP: &str = "StarlightCabaret.rail.tap";
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let [x, y, z] = map.rail_stations[5];
        map.arrivals[0] = [x - 1.5, y - 0.4, z];
        map.arrivals[1] = [x + 1.5, y - 0.4, z];
        map.arrivals[2] = [x, y - 0.4, z + 3.5];
        let map = Arc::new(map);
        let mut save = Room::new("globe".into(), map.clone(), 1).unwrap().saved();
        save.open = true;
        save.tick = 1000;
        save.activities.rail = [1, 1, 1, 1, 1000, 1000, 0];
        let mut room = Room::restore(save, map, 2).unwrap();
        room.join(1, "keeper".into()).unwrap();
        // Decode exactly what the native property adapter receives.
        let property = |key: &str, expected: Value, value: i32| -> Action {
            serde_json::from_value(json!({
                "action":"property", "key":key, "expected":expected, "value":value
            })).unwrap()
        };
        assert!(room.action(1, property(TAP, json!(0), 0)).is_err());
        room.action(1, property(WIND, json!(0), 123)).unwrap();
        let winding = Activities::clock(room.tick);
        room.tick += 10;
        let tap = |expected| property(TAP, expected, winding);
        assert!(room.action(1, tap(Value::Null)).is_err());
        assert!(room.action(1, property(TAP, json!(0), 123)).is_err());
        let revision = room.revision;
        room.action(1, tap(json!(0))).unwrap();
        assert!(room.revision > revision);
        let stamp = Activities::clock(room.tick);
        room.join(2, "visitor".into()).unwrap();
        room.join(3, "distant".into()).unwrap();
        let joined = room.snapshot();
        assert_eq!(joined["properties"][WIND], winding);
        assert_eq!(joined["properties"][TAP], stamp);
        assert_eq!(room.action(2, tap(json!(0))).unwrap_err(), "state_changed");
        room.tick += crate::ticks(0.65) - 1;
        assert_eq!(room.action(2, tap(json!(stamp))).unwrap_err(), "mechanism_busy");
        room.tick += 1;
        assert_eq!(room.action(3, tap(json!(stamp))).unwrap_err(), "out_of_reach");
        room.action(2, tap(json!(stamp))).unwrap();
        let next = Activities::clock(room.tick);
        assert_eq!(room.snapshot()["properties"][TAP], next);
        room.tick = 1000 + crate::ticks(10.3);
        assert!(room.action(1, tap(json!(next))).is_err());
        room.tick = 1000 + crate::ticks(12.);
        room.action(1, property(WIND, json!(winding), 1)).unwrap();
        assert_eq!(room.snapshot()["properties"][TAP], 0);
        assert!(room.action(2, tap(json!(0))).is_err());
    }

    #[test]
    fn nine_toys_check_reach_replay_and_leave_saves_alone() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let mut house = Activities::default();
        let original = serde_json::to_value(&house).unwrap();
        for (id, &point) in CONTACTS.iter().enumerate() {
            let key = format!("StarlightCabaret.parlour.{id}");
            let at = Vector::from_array(point);
            let dir = match id {
                1 | 2 => -Vector::Z,
                3..=5 | 8 => -Vector::X,
                _ => Vector::Z,
            };
            let press = |house: &mut Activities, pos, tick, old: Value, button| {
                house.intent(&map, 2, pos, tick, &key, &old, &json!(button))
            };
            for pos in [at - dir, at + dir * 3.] {
                assert!(press(&mut house, pos, 100, json!([0, 0]), 1).is_err());
            }
            let pos = at + dir;
            assert!(press(&mut house, pos, 100, Value::Null, 1).is_err());
            assert!(press(&mut house, pos, 100, json!([0, 0]), 99).is_err());
            press(&mut house, pos, 100, json!([0, 0]), 1).unwrap();
            let state = house.properties(100)[&key].clone();
            assert_eq!(state, json!([1, 2000]));
            assert!(press(&mut house, pos, 101, state.clone(), 1).is_err());
            assert!(press(&mut house, pos, 200, json!([0, 0]), 1).is_err());
            if id == 0 {
                assert!(press(&mut house, pos, 200, state.clone(), 2).is_err());
                press(&mut house, Vector::new(-pos.x, pos.y, pos.z), 200, state, 2).unwrap();
            } else {
                press(&mut house, pos, 200, state, if id == 7 { 5 } else { 1 }).unwrap();
            }
            assert_eq!(
                house.properties(200)[&key],
                json!([
                    match id {
                        2 => 3,
                        7 => 5,
                        _ => 2,
                    },
                    4000
                ])
            );
        }
        assert_eq!(serde_json::to_value(&house).unwrap(), original);
        house.restore();
        assert_eq!(
            house.properties(201)["StarlightCabaret.parlour.2"],
            json!([0, 0])
        );
        let restored: Activities = serde_json::from_value(original).unwrap();
        assert_eq!(
            restored.properties(201)["StarlightCabaret.parlour.2"],
            json!([0, 0])
        );
    }
}
