//! The market booth shares one shutter clock and one rug for posing and saving.
use super::{Activities, Result, Vector};

pub(crate) const KEY: &str = "StarlightCabaret.photobooth.market";
pub(crate) const CENTRE: Vector = Vector::new(17.2, 0., -31.6);
const SHUTTER: u64 = crate::ticks(3.);
const DURATION: u64 = crate::ticks(9.);

pub(crate) fn on_rug(pos: Vector) -> bool {
    let p = pos - CENTRE;
    p.x.abs() <= 1.58 && (0.1..=2.35).contains(&p.y) && (-1.06..=0.85).contains(&p.z)
}

/// Anyone the booth's lens can see: the whole room between its side walls,
/// from the back wall to the near plane, not only the embroidered rug. Body
/// centres, as for `on_rug`; Mod/PhotoBooth.cs `Inside` is the client's twin.
pub(crate) fn in_frame(pos: Vector) -> bool {
    let p = pos - CENTRE;
    p.x.abs() <= 1.94 && (-0.45..=2.78).contains(&p.y) && (-1.35..=1.39).contains(&p.z)
}

/// The portrait lens (Mod/PhotoBooth.cs Bind): orthographic, half-height
/// 1.334 m over 600 px, at (0, 1.405, 2.04) from the booth, turned to look
/// along -Z and pitched 5 degrees down. Returns print pixels, y from the top.
pub(crate) fn project(pos: Vector) -> [f32; 2] {
    const SCALE: f32 = 600. / 1.334;
    let p = pos - CENTRE - Vector::new(0., 1.405, 2.04);
    let (sin, cos) = 5f32.to_radians().sin_cos();
    [
        800. - p.x * SCALE,
        600. - (p.y * cos - p.z * sin) * SCALE,
    ]
}

#[derive(Clone, Debug, Default)]
pub struct PhotoBooth(Option<u64>);

impl PhotoBooth {
    pub(super) fn start(&mut self, pos: Vector, tick: u64) -> Result<()> {
        if !on_rug(pos) {
            return Err("out_of_reach".into());
        }
        // Activities::intent already compared the published stamp with zero.
        self.0 = Some(tick);
        Ok(())
    }

    pub(super) fn stamp(&self, tick: u64) -> i32 {
        self.0
            .filter(|&at| tick.saturating_sub(at) < DURATION)
            .map_or(0, Activities::clock)
    }

    pub(crate) fn shutter(&self, tick: u64) -> Option<i32> {
        self.0
            .filter(|&at| tick.saturating_sub(at) == SHUTTER)
            .map(Activities::clock)
    }

    pub(crate) fn can_save(&self, tick: u64, stamp: i32) -> bool {
        self.0.is_some_and(|at| {
            Activities::clock(at) == stamp && (SHUTTER..DURATION).contains(&tick.saturating_sub(at))
        })
    }

    // Notify the transport once when the booth becomes available again.
    pub(crate) fn expire(&mut self, tick: u64) -> bool {
        self.0
            .take_if(|at| tick.saturating_sub(*at) >= DURATION)
            .is_some()
    }
}

// Rear wall, sides and canopy in estate metres. The entry faces +Z.
pub(crate) fn colliders() -> impl Iterator<Item = crate::world::BoxDef> {
    [
        ([0., 1.39, -1.45], [4.28, 2.78, 0.2]),
        ([-2.04, 1.39, 0.05], [0.2, 2.78, 2.8]),
        ([2.04, 1.39, 0.05], [0.2, 2.78, 2.8]),
        ([0., 2.97, 0.], [4.65, 0.38, 3.26]),
    ]
    .into_iter()
    .map(|(center, size)| crate::world::BoxDef {
        name: "Photo booth".into(),
        center: (CENTRE + Vector::from_array(center)).to_array(),
        size,
        yaw: 0.,
    })
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::world::{Action, Input, Map, Room};
    use serde_json::{Value, json};
    use std::sync::Arc;

    #[test]
    fn shutter_requires_an_idle_booth_and_an_inside_guest() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let mut house = Activities::default();
        let saved = serde_json::to_value(&house).unwrap();
        let inside = CENTRE + Vector::Y * 0.85;
        let press = |a: &mut Activities, pos, tick, old, value| {
            a.intent(&map, 2, pos, tick, KEY, &old, &value)
        };
        let start = crate::ticks(3.);
        assert_eq!(house.properties(start)[KEY], 0);
        assert_eq!(KEY, "StarlightCabaret.photobooth.market");
        for old in [
            "StarlightCabaret.photobooth",
            "StarlightCabaret.photobooth.pond",
        ] {
            assert!(!house.properties(start).contains_key(old));
            assert_eq!(
                house
                    .intent(&map, 2, inside, start, old, &json!(0), &json!(1))
                    .unwrap_err(),
                "unsupported_property"
            );
        }
        assert!(!house.photobooth.can_save(start, 0));
        for pos in [
            inside - Vector::X * 1.59,
            inside + Vector::X * 1.59,
            CENTRE + Vector::Y * 0.09,
            CENTRE + Vector::Y * 2.36,
            inside - Vector::Z * 1.07,
            inside + Vector::Z * 0.86,
            Vector::from_array(map.stall.as_ref().unwrap().counter),
            Vector::new(12.8, 0.54, -55.8), // Former pond rug
        ] {
            assert_eq!(
                press(&mut house, pos, start, json!(0), json!(1)).unwrap_err(),
                "out_of_reach"
            );
        }
        for value in [
            json!(0),
            json!(3000),
            json!(1.0),
            json!("1"),
            json!({"image":1}),
        ] {
            assert!(press(&mut house, inside, start, json!(0), value).is_err());
        }
        assert!(press(&mut house, inside, start, Value::Null, json!(1)).is_err());
        house.berths[0] = 2;
        assert!(press(&mut house, inside, start, json!(0), json!(1)).is_err());
        house.detach(2);
        press(&mut house, inside, start, json!(0), json!(1)).unwrap();
        assert_eq!(
            house
                .intent(&map, 3, inside, start, KEY, &json!(0), &json!(1))
                .unwrap_err(),
            "state_changed"
        );
        assert_eq!(serde_json::to_value(&house).unwrap(), saved);
        let end = start + crate::ticks(9.);
        let snap = start + crate::ticks(3.);
        assert!(!house.photobooth.can_save(snap - 1, 3000));
        assert!(!house.photobooth.can_save(snap, 3001));
        assert!(house.photobooth.can_save(snap, 3000));
        assert!(house.photobooth.can_save(end - 1, 3000));
        assert!(!house.photobooth.can_save(end, 3000));
        assert_eq!(house.properties(end - 1)[KEY], 3000);
        for expected in [0, 3000] {
            assert!(press(&mut house, inside, end - 1, json!(expected), json!(1)).is_err());
        }
        assert_eq!(house.properties(end)[KEY], 0);
        press(&mut house, inside, end, json!(0), json!(1)).unwrap();
        assert_eq!(house.properties(end)[KEY], 12000);
        house.restore();
        assert_eq!(house.properties(end)[KEY], 0);
        for x in [-1.57, 1.57] {
            let edge = CENTRE + Vector::new(x, 0.9, -1.05);
            press(&mut house, edge, 0, json!(0), json!(1)).unwrap();
            assert_eq!(house.properties(0)[KEY], 1);
            house.restore();
        }
    }

    #[test]
    fn walk_from_the_market_to_the_back_wall_and_back_to_the_stall() {
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let counter = Vector::from_array(map.stall.as_ref().unwrap().counter);
        map.arrivals[0] = [CENTRE.x, CENTRE.y + 0.55, counter.z];
        let mut room = Room::new("photobooth".into(), Arc::new(map), 1).unwrap();
        room.open = true;
        room.join(1, "guest".into()).unwrap();
        let press = || Action::Property {
            key: KEY.into(),
            expected: json!(0),
            value: json!(1),
        };
        assert!(room.action(1, press()).is_err());
        let position = |room: &Room| {
            let p = &room.snapshot()["players"][0]["position"];
            Vector::from_array(serde_json::from_value(p.clone()).unwrap())
                - Vector::from_array(room.map.origin)
        };
        let walk = |room: &mut Room, seq, direction: f32| {
            room.input(
                1,
                Input {
                    seq,
                    direction: [0., direction],
                    yaw: if direction < 0. { 180. } else { 0. },
                    ..Default::default()
                },
            )
            .unwrap();
            room.step();
        };
        let mut start = None;
        for seq in 1..=350 {
            walk(&mut room, seq, -1.);
            if start.is_none() && seq % 5 == 0 {
                let p = position(&room);
                if p.z <= CENTRE.z + 0.3 {
                    assert!(on_rug(p), "guest at {p:?}");
                    assert!((p.y - 0.85 - CENTRE.y).abs() < 0.04, "standing at {p:?}");
                    assert_eq!(
                        room.action(1, Action::DrinkBuy { kind: 0 }).unwrap_err(),
                        "out_of_reach"
                    );
                    room.action(1, press()).unwrap();
                    start = Some(room.tick);
                }
            }
        }
        let z = position(&room).z - CENTRE.z;
        assert!((-1.35..-1.05).contains(&z), "rear wall at z={z}");
        let start = start.expect("walked onto the rug");
        let stamp = Activities::clock(start);
        assert_eq!(room.snapshot()["properties"][KEY], stamp);
        while room.tick < start + DURATION - 1 {
            room.step();
        }
        assert_eq!(room.snapshot()["properties"][KEY], stamp);
        let revision = room.revision;
        room.step();
        assert!(room.revision > revision);
        assert_eq!(room.snapshot()["properties"][KEY], 0);
        for seq in 351..=700 {
            walk(&mut room, seq, 1.);
            if seq % 5 == 0 && position(&room).z >= counter.z - 0.2 {
                break;
            }
        }
        let back = position(&room);
        assert!(
            back.distance(counter) < 1.6,
            "return to the market at {back:?}"
        );
        assert!(
            (back.y - 0.85 - CENTRE.y).abs() < 0.04,
            "market floor at {back:?}"
        );
        assert_eq!(room.action(1, press()).unwrap_err(), "out_of_reach");
        room.action(1, Action::DrinkBuy { kind: 0 }).unwrap();
    }
}
