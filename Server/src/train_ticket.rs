// A ticket shares the physical shop inventory, but has no entry in the stall
// catalogue, shortcut bag or host gift menu. Its price is one map coin.
const TRAIN_TICKET: usize = 5;
const TICKET_SIZE: [f32; 3] = [0.32, 0.05, 0.16];

impl Map {
    fn lay_train_tickets(&mut self) {
        let Some(stall) = &self.stall else { return };
        // Stock is parked below the other goods. Never shift the existing ids.
        let count = ESTATE_PROPS.saturating_sub(self.props.len() + self.third_cups_to_come()).min(FESTIVE_PER_KIND);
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
    /// Tickets are sold at the booking window only.
    fn ticket_window(&self, actor: i32) -> Result<()> {
        let p = self.players.get(&actor).ok_or("not_joined")?;
        let at = self.physics.bodies[p.body].translation();
        let clerk = self.map.point(self.map.rail_stations[0]) - Vector::X * 0.74;
        if p.seat.is_some() || p.tumble.is_some() || p.wing.is_some() || self.activities.riding(&actor)
            || at.z <= clerk.z - 0.15 || at.distance(clerk) > 1.85
        {
            return Err("out_of_reach".into());
        }
        Ok(())
    }
}
