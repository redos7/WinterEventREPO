// 5 is the train ticket. Kits travel in the purse, never on the shop counter.
const BONFIRE: usize = 6;
const BONFIRE_PRICE: u32 = 5;
const PIT_RADIUS: f32 = 0.51;

#[derive(serde::Serialize)]
struct Bonfire {
    id: u64,
    at: [f32; 3],
    start: u64,
    until: u64,
}
impl Bonfire {
    fn core(&self) -> Vector {
        Vector::from_array(self.at) + Vector::Y * 0.5
    }
}
impl FestiveShop {
    fn near_bonfire(fires: &[Bonfire], at: Vector, tick: u64) -> bool {
        fires
            .iter()
            .any(|f| tick < f.until && at.distance(f.core()) <= FIRE_REACH)
    }
}

impl Room {
    // Test a column over the whole stone ring. A single ray can miss an eave or
    // pass through a one-sided roof mesh from below. Ignore props and other guests.
    fn bonfire_covered(&self, at: Vector, radius: f32) -> bool {
        let local = at - Vector::from_array(self.map.origin);
        if self.map.roofed(at.x, at.y, at.z) {
            return true;
        }
        if local.y < 3.4 {
            // The archive ceiling and observatory dome are visual meshes only.
            // Use the actual south wing slabs, excluding the open express yard.
            if self.map.colliders.iter().any(|b| {
                b.name == "Wing floor"
                    && b.center[2] > -14.
                    && (local.x - b.center[0]).abs() <= b.size[0] * 0.5 + radius
                    && (local.z - b.center[2]).abs() <= b.size[2] * 0.5 + radius
            }) {
                return true;
            }

            // Authoring/places.py: the greenhouse has broken panes and the
            // lodge has a collapsed roof. Both interiors extend into open sky.
            if (local.x + 18.5).abs() <= 2.3 + radius && (local.z - 3.5).abs() <= 1.5 + radius {
                return true;
            }
            let lodge = Rotation::from_rotation_y(16f32.to_radians())
                * (local - Vector::new(-40.6, 0., 17.2));
            if lodge.x.abs() <= 2.5 + radius && lodge.z.abs() <= 2. + radius {
                return true;
            }
        }
        // Match the 30 m overhead check used by the estate's roof survey.
        let column = SharedShape::cuboid(radius, 15., radius);
        self.physics
            .intersect_shape(
                Pose::from_translation(at + Vector::Y * 15.6),
                &column,
                QueryFilter::only_fixed()
                    .exclude_sensors()
                    .groups(door_groups(false)),
            )
            .next()
            .is_some()
    }

    fn place_bonfire(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if !self.festive.bags.get(&actor).is_some_and(|b| b.kits > 0) {
            return Err("no_item".into());
        }
        if !p.grounded
            || p.role.flying
            || p.seat.is_some()
            || p.grab.is_some()
            || p.tumble.is_some()
            || self.activities.riding(&actor)
            || self.festive.hand_busy(actor, self.tick)
        {
            return Err("cannot_use".into());
        }
        let feet = self.physics.bodies[p.body].translation() - Vector::Y * p.half();
        // A guest just inside a doorway must not spend a kit on a fallback
        // outside. The library shares world coordinates with an outdoor field.
        if p.wing.is_some() || p.in_doorway() || self.bonfire_covered(feet, 0.02) {
            return Err("bonfire_outdoors_only".into());
        }
        let fixed = QueryFilter::only_fixed()
            .exclude_sensors()
            .groups(door_groups(false));
        let space = SharedShape::cuboid(PIT_RADIUS, 0.62, PIT_RADIUS);
        // Reject a ledge even if the centre of the pit would be supported.
        let ground = |at: Vector| {
            let start = at + Vector::Y * 0.42;
            let (_, d) =
                self.physics
                    .cast_ray(&Ray::new(start, Vector::NEG_Y), 0.78, true, fixed)?;
            Some(start - Vector::Y * d)
        };
        for angle in [0., 45., -45., 90., -90., 135., -135., 180.] {
            let (s, c) = (p.camera_yaw + angle).to_radians().sin_cos();
            let dir = Vector::new(s, 0., c);
            let Some(at) = ground(feet + dir * 1.45) else {
                continue;
            };
            if (at.y - feet.y).abs() > 0.32
                || self
                    .physics
                    .cast_ray(&Ray::new(feet + Vector::Y * 0.45, dir), 1.45, true, fixed)
                    .is_some()
                || self.bonfire_covered(at, PIT_RADIUS)
                || self
                    .festive
                    .bonfires
                    .iter()
                    .any(|f| at.distance(Vector::from_array(f.at)) < 1.15)
                || self
                    .physics
                    .intersect_shape(
                        Pose::from_translation(at + Vector::Y * 0.73),
                        &space,
                        QueryFilter::default().exclude_sensors(),
                    )
                    .next()
                    .is_some()
                || [Vector::X, -Vector::X, Vector::Z, -Vector::Z]
                    .iter()
                    .any(|v| !ground(at + *v * 0.4).is_some_and(|rim| (rim.y - at.y).abs() < 0.08))
            {
                continue;
            }
            self.festive.bags.get_mut(&actor).unwrap().kits -= 1;
            self.festive.serial += 1;
            self.festive.bonfires.push(Bonfire {
                id: self.festive.serial,
                at: at.to_array(),
                start: self.tick,
                until: self.tick + crate::ticks(300.),
            });
            self.revision += 1;
            return Ok(());
        }
        Err("no_clear_ground".into())
    }
}
