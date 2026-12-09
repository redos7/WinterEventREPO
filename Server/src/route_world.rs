// A passenger's snowball (2.25, route.rs): out of the snow lying on the coach's canopy, thrown the way one looks, from a
// seat or from the deck. It leaves the hand with the train's own speed added and bursts on what it hits as any thrown
// in earnest (snow.rs): on a bell board beside the line that rings the bell. A seated passenger cannot hold things
// (props.rs), so the throw is one action, not a grab and a throw.
const ROUTE_THROW_SPEED: f32 = 12.5;
const ROUTE_THROW_TICKS: u64 = crate::ticks(1.2);
impl Room {
    fn route_snowball(&mut self, actor: i32) -> Result<()> {
        let origin = Vector::from_array(self.map.origin);
        let p = self.players.get(&actor).ok_or("not_joined")?;
        if p.tumble.is_some() || p.grab.is_some() || p.role.flying || p.wing.is_some() {
            return Err("busy".into());
        }
        let at = self.physics.bodies[p.body].translation();
        crate::route::aboard(&self.activities, &self.map, actor, at - origin).ok_or("not_aboard")?;
        if self.snow.made.get(&actor).is_some_and(|t| self.tick.saturating_sub(*t) < ROUTE_THROW_TICKS) {
            return Err("snow_cooldown".into());
        }
        let (yaw, pitch) = p.input.as_ref().map_or((0., 0.), |i| (i.yaw.to_radians(), i.pitch.to_radians()));
        let way = Vector::new(yaw.sin() * pitch.cos(), -pitch.sin(), yaw.cos() * pitch.cos());
        let eye = self.eye(p);
        let track = crate::activities::Track::new(&self.map);
        let car = crate::route::aboard(&self.activities, &self.map, actor, at - origin).unwrap_or(0);
        let s = crate::activities::Activities::car_at(self.activities.progress, car);
        let heading = (track.at(s + 0.55) - track.at(s - 0.55)).normalize();
        let train = heading * self.activities.speed;
        let lump = self.snow_take().ok_or("no_snow_left")?;
        self.snow_size(lump, SNOW_MIN);
        let body = self.snow_body(lump);
        self.physics.bodies[body].set_position(Pose::from_translation(eye + way * 0.75), true);
        self.physics.bodies[body].set_angvel(Vector::ZERO, true);
        self.snow_loose(lump, train + way * ROUTE_THROW_SPEED);
        self.snow.made.insert(actor, self.tick);
        self.activities.route.balls += 1;
        eprintln!("route: snowball thrown by {actor} from the train at {:.1} m, yaw {:.0} pitch {:.0}, from {:.1?}", s, yaw.to_degrees(), pitch.to_degrees(), (eye - origin).to_array());
        self.revision += 1;
        Ok(())
    }
}
