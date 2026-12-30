/// The collapse: a whole scale of glints charges the pick, and the next full blow brings down the block and both its neighbours.
///
/// The charge is never lost by a miss; it goes when it is used, or when its owner leaves the mine. The coal of it is told by count
/// (into the cart, or on a heap at the foot of the wall that falls in when the cart comes): no more bodies than ever.
const CHARGED_BY: u32 = 8;
const COLLAPSE_LUMPS: usize = 6;
/// From the blow to the first of it reaching the cart, and between one lump and the next.
const COLLAPSE_FALLS: f64 = 0.86;
const COLLAPSE_POURS: f64 = 0.07;
const HEAP_MOST: usize = 12;

#[derive(Default)]
struct Slides {
    charged: std::collections::BTreeSet<i32>,
    /// Coal on its way down: when, at which place, of which depth, by whom.
    coming: Vec<(u64, usize, u8, i32)>,
    /// What lies at the foot of each place, waiting for the cart.
    heaps: [Vec<u8>; 8],
    next: u64,
}

impl Room {
    /// The block a charged pick struck and those beside it come down at once, with whatever they hid.
    fn collapse(&mut self, face: usize, place: Vector, actor: i32) {
        let tick = self.tick;
        self.jail.work.slides.charged.remove(&actor);
        self.jail.work.rows.remove(&actor);
        self.jail.work.tell_row(tick, "collapse", place, actor, face as u32);
        let sides = [Some(face), face.checked_sub(1), (face < 7).then_some(face + 1)];
        for (n, side) in sides.into_iter().flatten().enumerate() {
            if let Some(kind) = self.jail.finds.hearts[side].take() {
                let at = tick + span(0.5 + 0.12 * n as f64);
                self.jail.work.falling.push(Falls { at, face: side, r: Self::find_size(kind), what: Dug::Find(kind), by: actor });
                let out = Vector::from_array(prison_plan().faces[side].at);
                self.jail.work.tell_row(tick, "found", out, actor, kind as u32);
            }
            let w = &mut self.jail.work;
            w.faces[side] = w.random(4) as u8;
            w.cuts[side].clear();
            w.joint[side] = 0;
            self.nest_opens(side, actor);
            self.heart_next(side);
        }
        let depth = self.jail.finds.walls[face];
        for n in 0..COLLAPSE_LUMPS {
            self.jail.work.slides.coming.push((tick + span(COLLAPSE_FALLS + COLLAPSE_POURS * n as f64), face, depth, actor));
        }
        self.charms_collapsed(actor);
        self.growth_fell(actor, place);
        let w = &mut self.jail.work;
        w.noise(tick);
        w.mouse_do(tick, Mouse::Hide, 0, 2.5);
    }
    fn slides_step(&mut self) {
        let tick = self.tick;
        while let Some(i) = self.jail.work.slides.coming.iter().position(|c| tick >= c.0) {
            let (_, face, depth, by) = self.jail.work.slides.coming.remove(i);
            if self.cart_catches(face) && self.jail.work.cart.load.len() < self.cart_holds() {
                self.cart_takes(depth, by);
            } else if self.magnet_takes(face, depth, by) {
            } else if self.jail.work.slides.heaps[face].len() < HEAP_MOST {
                self.jail.work.slides.heaps[face].push(depth);
                self.revision += 1;
            }
        }
        // The cart stands by a heap: it slides in.
        if tick < self.jail.work.slides.next || self.jail.work.cart.load.len() >= self.cart_holds() || self.jail.work.cart.at(tick).1.abs() > 0.7 {
            return;
        }
        let Some(face) = (0..8).find(|f| !self.jail.work.slides.heaps[*f].is_empty() && self.cart_catches(*f)) else { return };
        let depth = self.jail.work.slides.heaps[face].pop().unwrap();
        self.jail.work.slides.next = tick + span(0.09);
        self.cart_takes(depth, 0);
    }
    fn slides_put(&self, block: &mut Value) {
        let s = &self.jail.work.slides;
        block["charged"] = json!(s.charged);
        block["heaps"] = json!(s.heaps);
    }
}
