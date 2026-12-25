// A drink poured over somebody who has their mouth under it is drunk (RED, 24 Dec 2026). When a cup is confirmed as spilt or
// splashed, a handful of drops are followed from its lip on; those that come to a mouth from above or from the front go
// down it, the rest go where a spill always went. The holder's own mouth comes first, then anybody's in the way.

/// Drops followed, and for how long (s).
const DROPS: usize = 12;
const DROP_FLIGHT: f32 = 1.1;
/// The turn of the head is somewhat over the eyes' height less this; the mouth is this far out from it.
const HEAD_UNDER_EYE: f32 = 0.10;
const MOUTH_OUT: f32 = 0.19;
/// How near a drop must come: a friend's mouth; and one's own, wider the further one looks up, for a hand cannot bring
/// a cup nearer than a metre here.
const MOUTH_WIDE: f32 = 0.19;
const OWN_WIDER: f32 = 0.27;
/// How fast a drink flung out of the cup leaves it (m/s).
const SPLASH_PACE: f32 = 5.;

/// Who drank of a spill and how many of the sips that were left; the rest of them is on the floor.
#[derive(Clone, Copy, Debug, PartialEq, Serialize)]
struct Gulp { actor: i32, sips: u8, of: u8 }

impl Room {
    /// Where a guest's mouth is, which way it opens, and the head's own middle.
    fn mouth(&self, p: &Player) -> (Vector, Vector, Vector) {
        let (yaw, pitch) = p.input.as_ref().map_or((p.camera_yaw, 0.), |i| (i.yaw, i.pitch));
        let head = self.eye(p) - Vector::Y * HEAD_UNDER_EYE;
        // The robot's head goes along with the eyes, not quite as far.
        let open = aim(yaw, (pitch * 0.8).clamp(-75., 60.));
        (head + open * MOUTH_OUT, open, head)
    }
    fn drink_mouthful(&self, cup: Option<usize>, holder: i32, from: Vector, way: Vector, sips: u8, wide: f32) -> Option<Gulp> {
        if sips == 0 { return None; }
        let cup = cup.map(|prop| self.props[prop].body);
        let party = |actor: i32| self.quest.party.active(actor);
        let mut best: Option<(bool, usize, i32)> = None;
        for (&actor, p) in &self.players {
            if p.role.flying || p.removed || p.tumble.is_some() || actor != holder && party(actor) { continue; }
            if self.physics.bodies[p.body].translation().distance(from) > 6. { continue; }
            let own = actor == holder;
            let (mouth, open, head) = self.mouth(p);
            let up = (-p.input.as_ref().map_or(0., |i| i.pitch) / 50.).clamp(0., 1.);
            let reach = if own { MOUTH_WIDE + OWN_WIDER * up } else { MOUTH_WIDE };
            let mut into = 0;
            for k in 0..DROPS {
                // One after another over the lip, a little faster and slower and to the sides.
                let (s, c) = (k as f32 * 2.399).sin_cos();
                let ring = ((k as f32 + 0.5) / DROPS as f32).sqrt() * wide;
                let side = way.cross(Vector::Y).try_normalize().unwrap_or(Vector::X);
                let over = side.cross(way).try_normalize().unwrap_or(Vector::Z);
                let mut v = way + (side * s + over * c) * ring * way.length();
                let mut at = from;
                const STEP: f32 = 0.015;
                for _ in 0..(DROP_FLIGHT / STEP) as usize {
                    v += self.physics.gravity * STEP;
                    let to = at + v * STEP;
                    // The nearest it comes to the mouth in this step.
                    let run = to - at;
                    let near = at + run * ((mouth - at).dot(run) / run.length_squared().max(1e-6)).clamp(0., 1.);
                    if near.distance(mouth) < reach {
                        let pace = v.normalize();
                        // From the front or from above, and not over or through the back of the head.
                        if pace.dot(open) < 0.25 && (from - head).normalize_or_zero().dot(open) > -0.1 { into += 1; }
                        break;
                    }
                    if near.distance(head) < 0.13 || to.y < head.y - 2.5 { break; }
                    at = to;
                }
            }
            if into * 6 < DROPS { continue; }
            let mut filter = QueryFilter::default().exclude_sensors();
            if let Some(b) = cup { filter = filter.exclude_rigid_body(b); }
            let line = mouth - from;
            // Not through a wall or a table (the cup itself is in nobody's way).
            if line.length() > 0.05 && self.physics.cast_ray(&Ray::new(from, line.normalize()), line.length(), true, filter).is_some_and(|(c, _)|
                self.physics.colliders[c].parent().is_none_or(|b| self.physics.bodies[b].is_fixed())) { continue; }
            let found = (own, into, actor);
            if best.is_none_or(|b| (found.0, found.1) > (b.0, b.1)) { best = Some(found); }
        }
        let (_, into, actor) = best?;
        let share = (into as f32 / DROPS as f32 * 1.25).min(1.);
        Some(Gulp { actor, sips: ((sips as f32 * share).round() as u8).clamp(1, sips), of: sips })
    }
}
