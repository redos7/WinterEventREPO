// A ticket shares the physical shop inventory, but has no entry in the stall
// catalogue, shortcut bag or host gift menu. Its price is one map coin.
const TRAIN_TICKET: usize = 5;
const TICKET_SIZE: [f32; 3] = [0.32, 0.05, 0.16];

impl Map {
    fn lay_train_tickets(&mut self) {
        let Some(stall) = &self.stall else { return };
        // Stock is parked below the other goods. Never shift the existing ids.
        let count = MAX_PROPS.saturating_sub(self.props.len() + self.third_cups_to_come()).min(FESTIVE_PER_KIND);
        for index in 0..count {
            let dx = (index as f32 - (count as f32 - 1.) * 0.5) * 0.36;
            self.props.push(PropDef {
                kind: FESTIVE_KINDS[TRAIN_TICKET].into(),
                shape: PropShape::Box { size: TICKET_SIZE },
                position: [stall.stock[0] + dx, stall.stock[1] - 1.1, stall.stock[2]],
                rotation: prop_identity(), mass: 0.25, pushable: true, friction: 0.8, restitution: 0.02,
            });
        }
    }
}

impl Room {
    fn train_ticket_order(&mut self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        let press = self.map.point(self.map.rail_stations[0]);
        let clerk = press - Vector::X * 0.74;
        if p.seat.is_some() || p.tumble.is_some() || p.wing.is_some() || self.activities.riding(&actor)
            || at.z <= clerk.z - 0.15 || at.distance(clerk) > 1.85
        {
            return Err("out_of_reach".into());
        }
        if self.tokens(actor) == 0 { return Err("no_tokens".into()); }
        let prop = (0..self.props.len()).find(|&i| {
            self.map.festive_kind(i) == Some(TRAIN_TICKET) && !self.festive.items.contains_key(&i)
        }).ok_or("festive_sold_out")?;

        // The front lip of the oak counter is clear of the brass punch, papers and ink pad.
        // Check the complete space down to the counter, including tickets sold on this same tick.
        let size = Vector::from_array(TICKET_SIZE) * 0.5;
        let space = SharedShape::cuboid(size.x + 0.01, size.y + 0.005, size.z + 0.01);
        let spot = [-0.50, -0.87, 0.82].into_iter()
            .map(|dx| press + Vector::new(dx, -0.172, -0.23))
            .find(|&pos| {
                self.physics.intersect_shape(Pose::from_translation(pos), space.as_ref(), QueryFilter::default().exclude_sensors()).next().is_none()
            }).ok_or("counter_full")?;

        self.token_spend(actor)?;
        // The customer faces -Z. Print the card upright from their side of the desk.
        self.festive_place(prop, Pose::from_parts(spot, Rotation::from_rotation_y(std::f32::consts::PI)), true);
        self.festive.items.insert(prop, FestiveItem {
            prop, kind: TRAIN_TICKET, owner: 0, slot: -1, world_tick: self.tick,
            toasted: false, roast_start: None, cook: 0,
        });
        self.festive.ticket_at = Activities::clock(self.tick);
        self.revision += 1;
        Ok(())
    }
}
