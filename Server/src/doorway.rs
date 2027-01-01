// The library and the snow behind the frame occupy the same coordinates.
// The frame belongs to both spaces. Each space has its own floor.
const DOOR_HALF: f32 = 0.95;
const DOOR_HEIGHT: f32 = 2.6;
const LIBRARY_X: f32 = 3.75 - 0.2 - PLAYER_RADIUS; // Bookcase faces
const LIBRARY_Z: f32 = 7.90 - PLAYER_RADIUS;
// The archive is 6.48 m down and its second stair descends another 45 m.
// Leave a two-metre margin under the final floor for the fall safeguard.
const LIBRARY_RECOVERY_Y: f32 = -6.48 - 45. - 2.;
const ABYSS_AXIS_Z: f32 = 6.92;
const ABYSS_LIMIT: f32 = 18.;

// Local furniture footprints shared with the client's walk prediction.
// Expand once so all contacts are measured at the centre of the walker.
fn library_furniture() -> &'static [[f32; 4]] {
    static BOXES: std::sync::OnceLock<Vec<[f32; 4]>> = std::sync::OnceLock::new();
    BOXES.get_or_init(|| {
        let mut boxes: Vec<[f32; 4]> =
            serde_json::from_str(include_str!("../data/library.json")).expect("invalid library footprints");
        for [left, front, right, back] in &mut boxes {
            *left -= PLAYER_RADIUS;
            *front -= PLAYER_RADIUS;
            *right += PLAYER_RADIUS;
            *back += PLAYER_RADIUS;
        }
        boxes
    })
}

fn clip_library_step(before: f32, target: f32, low: f32, high: f32) -> f32 {
    if before <= low {
        target.min(low)
    } else if before >= high {
        target.max(high)
    } else {
        target
    }
}

fn install_library(physics: &mut PhysicsWorld, map: &Map) -> Option<Vector> {
    let lintel = map.colliders.iter().find(|b| b.name == "Fixture moon door lintel")?;
    let door = map.point(lintel.center) - Vector::Y * (lintel.size[1] / 2. + DOOR_HEIGHT);
    // The client uses the very same boxes. Each ramp slopes down along its
    // own +Z before turning about world Y to follow the curve of the stair.
    static SOLIDS: std::sync::OnceLock<Vec<[f32; 8]>> = std::sync::OnceLock::new();
    let solids = SOLIDS.get_or_init(|| {
        let mut stairs: Vec<[f32; 8]> = serde_json::from_str(include_str!("../data/library_stairs.json"))
            .expect("invalid library stairs");
        // Replace the old clock stop with the two shoulders of the entrance.
        stairs.retain(|r| r[..3] != [4.5, -32.32, 23.42]);
        let wheel: Vec<[f32; 8]> = serde_json::from_str(include_str!("../data/clock_tunnel.json"))
            .expect("invalid clock tunnel");
        stairs.extend(wheel.into_iter().map(|mut row| {
            row[1] -= 6.48;
            row[2] += ABYSS_AXIS_Z;
            row
        }));
        stairs
    });
    for &[x, y, z, w, h, d, yaw, pitch] in solids {
        let turn = Rotation::from_rotation_y(yaw.to_radians()) * Rotation::from_rotation_x(pitch.to_radians());
        physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .position(Pose::from_parts(door + Vector::new(x, y, z), turn))
                .collision_groups(door_groups(true))
                .friction(0.7)
                .build(),
        );
    }
    install_workshop(physics, door);
    Some(door)
}

fn near_library_wall(local: Vector, inside: bool) -> bool {
    // A merged tick carries strictly less than 0.15 m but bypasses the
    // solver. Keep full contacts at the threshold and on every tread.
    inside || (local.z.abs() < 0.15 && local.x.abs() < DOOR_HALF + 0.15)
}

fn within_door_width(door: Vector, x: f32) -> bool {
    // Compare the rounded world coordinates on both sides of the threshold.
    // Subtracting the grove's X from either edge gives ±0.95000076 m.
    (door.x - DOOR_HALF..=door.x + DOOR_HALF).contains(&x)
}

fn crosses_door(door: Vector, before: Vector, at: Vector) -> bool {
    if !(before.z < door.z && at.z >= door.z) {
        return false;
    }
    // An oblique stride can begin or end beside the opening. Only the
    // centre of the walker where it intersects the plane decides entry.
    let t = (door.z - before.z) / (at.z - before.z);
    let x = before.x + t * (at.x - before.x);
    within_door_width(door, x)
}

fn door_groups(inside: bool) -> InteractionGroups {
    let layer = if inside { Group::GROUP_2 } else { Group::GROUP_1 };
    let mut groups = InteractionGroups::all();
    groups.memberships = layer;
    groups.filter = layer;
    groups
}

/// What the estate, the bar and the prison are built of. It stops also what somebody holds close to his body (drinks.rs, cup_close_groups: of a group of its own, so that it touches neither him nor other guests).
fn ground_groups() -> InteractionGroups {
    let mut groups = door_groups(false);
    groups.filter = Group::GROUP_1 | Group::GROUP_5;
    groups
}

fn player_query(physics: &PhysicsWorld, own: ColliderHandle) -> QueryFilter<'static> {
    QueryFilter::default()
        .groups(physics.colliders[own].collision_groups())
        .exclude_collider(own)
        .exclude_sensors()
}

impl Player {
    fn in_doorway(&self) -> bool {
        self.doorway_at_warp == Some(self.warp)
    }

    // What stops this walker: the estate or the library, and in there the workshop's gate unless it is open for them.
    fn walk_groups(&self) -> InteractionGroups {
        if self.aloft_now {
            return road_group();
        }
        let mut groups = door_groups(self.in_doorway());
        if self.in_doorway() && !self.hour_open {
            groups.memberships = Group::GROUP_2 | Group::GROUP_3;
            groups.filter = groups.memberships;
        }
        groups
    }

    fn set_doorway(&mut self, physics: &mut PhysicsWorld, inside: bool) {
        self.doorway_at_warp = inside.then_some(self.warp);
        (self.high, self.aloft_now) = (false, false);
        physics.colliders[self.collider].set_collision_groups(self.walk_groups());
    }

    // Called on the server's resolved step only. Crossing the open threshold
    // changes the contacts for the next tick, never the pose or momentum.
    fn walk_doorway(&mut self, physics: &mut PhysicsWorld, door: Vector, before: Vector) -> bool {
        let at = physics.bodies[self.body].translation();
        let inside = self.in_doorway();
        if !inside && !crosses_door(door, before, at) {
            return false;
        }
        let feet = at.y - self.half() - door.y;
        // The lower stacks extend beyond the study on every side. The
        // upstairs door and furniture have no footprint on that floor.
        if !at.is_finite() || feet < -0.25 {
            return false;
        }
        let opening = (!inside || within_door_width(door, at.x)) && feet <= DOOR_HEIGHT - self.half() * 2.;
        if opening && (!inside || at.z < door.z) {
            self.set_doorway(physics, !inside);
            return true;
        }
        if inside {
            let mut x = at.x.clamp(door.x - LIBRARY_X, door.x + LIBRARY_X);
            let mut z =
                at.z.clamp(door.z + if opening { 0. } else { PLAYER_RADIUS }, door.z + LIBRARY_Z);
            // Resolve X at the previous Z, then Z at the resolved X. Keep
            // equality free on the other axis so visitors slide past corners.
            for &[left, front, right, back] in library_furniture() {
                if before.z > door.z + front && before.z < door.z + back {
                    x = clip_library_step(before.x, x, door.x + left, door.x + right);
                }
            }
            for &[left, front, right, back] in library_furniture() {
                if x > door.x + left && x < door.x + right {
                    z = clip_library_step(before.z, z, door.z + front, door.z + back);
                }
            }
            if x != at.x || z != at.z {
                let body = &mut physics.bodies[self.body];
                let mut speed = body.linvel();
                if x != at.x {
                    speed.x = 0.;
                }
                if z != at.z {
                    speed.z = 0.;
                }
                body.set_translation(Vector::new(x, at.y, z), true);
                body.set_linvel(speed, true);
            }
        }
        false
    }
}

#[test]
fn a_map_without_the_library_does_not_advertise_the_doorway() {
    let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
    map.colliders.retain(|b| !b.name.starts_with("Fixture moon door "));
    let mut room = Room::new("no-library".into(), Arc::new(map), 1).unwrap();
    room.open = true;
    room.join(1, "reader".into()).unwrap();
    assert!(room.library_door.is_none());
    let state = room.snapshot();
    assert_eq!(state["players"][0]["actor"], 1);
    assert!(state["players"][0].get("doorway").is_none());
}

#[test]
fn full_width_crossing_uses_the_intersection_with_the_plane() {
    let door = Vector::new(-42.25, -0.31, -43.65);
    for side in [-1., 1.] {
        let p = |x: f32, z: f32| door + Vector::new(x * side, 0.85, z);
        assert!(crosses_door(door, p(0.95, -0.01), p(0.95, 0.)));
        assert!(!crosses_door(door, p(0.951, -0.01), p(0.951, 0.)));
        assert!(crosses_door(door, p(0.94, -0.005), p(0.97, 0.025)));
        assert!(!crosses_door(door, p(0.97, -0.005), p(0.94, 0.025)));
        assert!(!crosses_door(door, p(0., 0.), p(0., 0.025)));
        assert!(!crosses_door(door, p(0., 0.01), p(0., -0.01)));
    }
}

#[test]
fn exact_grove_edges_allow_both_entry_and_exit() {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut room = Room::new("grove-edges".into(), map, 1).unwrap();
    room.open = true;
    room.join(1, "reader".into()).unwrap();
    let door = room.library_door.unwrap();
    let p = room.players.get_mut(&1).unwrap();
    // Exercise the crossing decision directly. During normal movement the
    // jambs stop an upright capsule before its centre can reach either edge.
    for side in [-1., 1.] {
        for (x, allowed) in [(0.95, true), (0.951, false)] {
            let at = |z| door + Vector::new(x * side, p.half(), z);
            let (snow, library) = (at(-0.01), at(0.01));
            for (inside, before, after) in [(false, snow, library), (true, library, snow)] {
                p.set_doorway(&mut room.physics, inside);
                room.physics.bodies[p.body].set_translation(after, true);
                assert_eq!(
                    p.walk_doorway(&mut room.physics, door, before),
                    allowed,
                    "inside={inside}, x={}",
                    x * side
                );
                assert_eq!(p.in_doorway(), inside != allowed);
                if allowed {
                    assert_eq!(room.physics.bodies[p.body].translation(), after);
                }
            }
        }
    }
}

#[test]
fn two_full_size_readers_can_walk_shoulder_to_shoulder_through_the_frame() {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut room = Room::new("grove".into(), map, 1).unwrap();
    room.open = true;
    let door = room.library_door.unwrap();
    let readers = [(1, 1.), (2, -1.)];
    for (id, side) in readers {
        room.join(id, format!("reader {id}")).unwrap();
        let body = room.players[&id].body;
        room.physics.bodies[body].set_translation(door + Vector::new(-0.45 * side, 0.85, -0.12), true);
    }
    for (lateral, forward) in [(1., 0.), (0., 1.), (0., -1.)] {
        for _ in 0..crate::ticks(0.6) {
            for (id, side) in readers {
                room.input(
                    id,
                    Input {
                        seq: room.tick as u32 + 1,
                        direction: [lateral * side, forward],
                        ..Default::default()
                    },
                )
                .unwrap();
            }
            room.step();
            for p in room.players.values() {
                let at = room.physics.bodies[p.body].translation() - door;
                assert_eq!(p.in_doorway(), at.z >= 0.);
                assert_eq!(p.warp, 0);
                assert!((at.y - 0.85).abs() < 0.01);
            }
        }
        let [a, b] = readers.map(|(id, _)| room.physics.bodies[room.players[&id].body].translation() - door);
        assert!((a.distance(b) - PLAYER_RADIUS * 2.).abs() < 0.025, "{a:?} {b:?}");
        assert_eq!(room.players[&1].in_doorway(), forward > 0.);
    }
}

#[test]
fn only_a_library_visitor_can_stay_below_the_estate_recovery_limit() {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut room = Room::new("library-limits".into(), map, 1).unwrap();
    room.open = true;
    room.join(1, "reader".into()).unwrap();
    let door = room.library_door.unwrap();
    let player = room.players.get_mut(&1).unwrap();
    let (body, collider) = (player.body, player.collider);
    let home = room.physics.bodies[body].translation();
    // Inject a fall beyond the galleries to exercise the last-resort
    // bounds independently of the real walk test and the solid walls.
    player.set_doorway(&mut room.physics, true);
    let edge = door + Vector::new(-19., -53., ABYSS_AXIS_Z + 19.);
    room.physics.bodies[body].set_translation(edge, true);
    room.step();
    let at = room.physics.bodies[body].translation() - door;
    assert!((at.x + 18.).abs() < 0.001 && (at.z - 24.92).abs() < 0.001);
    assert!(at.y <= -53. && room.players[&1].in_doorway());

    room.physics.bodies[body].set_translation(edge - Vector::Y, true);
    room.step();
    assert_eq!(room.physics.bodies[body].translation(), home);
    assert!(!room.players[&1].in_doorway());
    assert_eq!(room.physics.colliders[collider].collision_groups(), door_groups(false));
    room.physics.bodies[body].set_translation(door - Vector::Y * 16., true);
    room.step();
    assert_eq!(room.physics.bodies[body].translation(), home);
}
