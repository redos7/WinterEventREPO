// Tidying up (2.17). What the guests made and left lying (a cup bought at the stall, a snowball, a lump of
// snow that is not part of a snowman) is gone a minute after anybody last touched it, in a puff of snow where
// it lay. What the map put there (the gifts, the crates, the tables' cups, the quest rooms' things) is never
// taken away: left a minute away from its place, it goes back there, with the same puff where it was.
// Touched is held, or set moving by anything at all (pushed, knocked, rolled, sliding on the ice): each touch
// starts the minute again. Lumps in a snowman stand fast and are not litter.
//
// A bought cup with drink in it, stood upright on a table or on a counter (the stall's, where it is served),
// has been set down, not dropped: it waits for whoever bought it as long as it always did (CUP_TIDY_TICKS).
// An emptied cup goes back as it always did, CUP_REFILL_TICKS out of the hand.

/// A minute untouched.
pub const LITTER_TICKS: u32 = 60 * TICK_HZ;
/// The market stall's own things (2.25: the hand bell, the mugs and the cocoa tin on its counter, the logs by its
/// woodpile, kinds `stall_*`) go back sooner, half a minute after they were last touched away from their places:
/// they are there to be picked up and rung, shaken and thrown, and the counter is not to stand bare for long.
pub const STALL_TIDY_TICKS: u32 = 30 * TICK_HZ;
fn tidy_after(kind: &str) -> u32 {
    if kind.starts_with("stall_") { STALL_TIDY_TICKS } else { LITTER_TICKS }
}
/// Slower than this (m/s, rad/s) is lying still: a body at rest on the solver trembles a little. (On PhysX every
/// prop of the map dropped 0.3 m is under 0.025 m/s and 0.05 rad/s within 0.3 s and asleep, at 0, by 0.8 s.)
const STILL_PACE: f32 = 0.08;
const STILL_SPIN: f32 = 0.5;
/// An authored prop farther than this from its place, or (a box or a cylinder: a ball has no up) tipped more
/// than about thirty degrees from how it stood there, is away from home.
const AWAY: f32 = 0.5;
const AWAY_TIP_COS: f32 = 0.87;
/// A cup is away from its table (the cups' own measure, as drinks.rs always had it).
const CUP_AWAY: f32 = 0.6;
/// The full state (which carries the puff) goes out at most five times a second, and a client shows the last
/// puff of each: puffs nearer together than this would show as one.
const PUFF_GAP: u64 = (TICK_HZ / 3) as u64;

impl Map {
    /// Whether a point lies on the top of a table or of a counter: what a cup is set down on.
    fn on_shelf(&self, at: Vector) -> bool {
        self.colliders.iter().filter(|b| b.name.starts_with("Table") || b.name.ends_with("counter") || b.name == "Bar table" || b.name.starts_with("Bar counter") || b.name == "Bar back bar").any(|b| {
            let local = Rotation::from_rotation_y(b.yaw.to_radians()).inverse() * (at - self.point(b.center));
            local.x.abs() <= b.size[0] / 2. && local.z.abs() <= b.size[2] / 2. && (local.y - b.size[1] / 2.).abs() < 0.04
        })
    }
}

impl Room {
    /// After everything else in the step.
    fn props_tidy(&mut self) {
        let mut held = vec![false; self.props.len()];
        for p in self.players.values() {
            if let Some(g) = &p.grab {
                held[g.prop] = true;
            }
        }
        for (i, prop) in self.props.iter_mut().enumerate() {
            let body = &self.physics.bodies[prop.body];
            let moving = !body.is_sleeping() && (body.linvel().length() > STILL_PACE || body.angvel().length() > STILL_SPIN);
            prop.still = if held[i] || moving || body.is_fixed() { 0 } else { prop.still.saturating_add(1) };
        }
        // One puff at a time; what is due waits its turn (a few ticks on a minute).
        let mut puffed = self.tick < self.snow.puffed + PUFF_GAP;
        // The cups.
        let tables = self.map.drinks.len();
        for i in 0..self.drinks.len() {
            let prop = self.drinks[i].prop;
            let body = &self.physics.bodies[self.props[prop].body];
            if held[prop] || body.is_fixed() {
                continue;
            }
            let (at, up) = (body.translation(), *body.rotation() * Vector::Y);
            let home = self.props[prop].home.translation;
            let (sips, idle, still) = (self.drinks[i].sips, self.drinks[i].idle, self.props[prop].still);
            let due = if sips == 0 {
                idle > CUP_REFILL_TICKS
            } else if i >= tables {
                // (Where it stands is looked at only once it might be due.)
                let litter = still > LITTER_TICKS;
                (litter || idle > CUP_TIDY_TICKS) && if up.y > 0.95 && self.map.on_shelf(at - up * CUP_SHAPE[i % 6].0) { idle > CUP_TIDY_TICKS } else { litter }
            } else {
                (at.distance(home) > CUP_AWAY || up.y < 0.9) && still > LITTER_TICKS
            };
            if !due {
                continue;
            }
            // (One emptied at its own place is filled there, without a puff.)
            if at.distance(home) > 0.3 {
                if puffed {
                    continue;
                }
                self.snow_puff(at, 0.12, vec![]);
                puffed = true;
            }
            self.cup_back(i);
        }
        self.bar_glasses_tidy(&held, &mut puffed);
        // The snow.
        for i in 0..self.snow.lumps.len() {
            let l = &self.snow.lumps[i];
            if l.state != LumpState::Loose || held[l.prop] || self.props[l.prop].still <= LITTER_TICKS {
                continue;
            }
            if puffed {
                break;
            }
            let (at, size) = (self.physics.bodies[self.props[l.prop].body].translation(), l.radius);
            self.snow_stock(i);
            self.snow_puff(at, size, vec![]);
            puffed = true;
        }
        // The map's own things. A quest room's are the room's while a team is in it (it puts them back itself
        // when the next team comes in).
        let mut busy = vec![false; self.map.first_cup];
        if let Some(quest) = self.map.quest.as_ref() {
            for (index, room) in quest.rooms.iter().enumerate() {
                if self.quest.runs.get(index).is_some_and(Option::is_some) {
                    for prop in &room.props {
                        if let Some(b) = busy.get_mut(*prop) {
                            *b = true;
                        }
                    }
                }
            }
        }
        for i in 0..self.map.first_cup.min(self.props.len()) {
            if puffed {
                break;
            }
            // (A cup among the authored things is the drinks' to put back, full.)
            if held[i] || busy[i] || self.map.third_cups.contains(&i) || self.props[i].still <= tidy_after(&self.map.props[i].kind) {
                continue;
            }
            let def = &self.map.props[i];
            // A hinged prop (hinge.rs) cannot leave its pin: open or shut, it is where it belongs.
            if self.map.hinged(i).is_some() {
                continue;
            }
            let prop = &self.props[i];
            let body = &self.physics.bodies[prop.body];
            let at = body.translation();
            let tipped = !matches!(def.shape, PropShape::Sphere { .. }) && (*body.rotation() * Vector::Y).dot(prop.home.rotation * Vector::Y) < AWAY_TIP_COS;
            if at.distance(prop.home.translation) <= AWAY && !tipped {
                continue;
            }
            // Not into somebody standing there, nor into whatever has been left in its place.
            let shrunk = match def.shape {
                PropShape::Box { size } => SharedShape::cuboid(size[0] * 0.45, size[1] * 0.45, size[2] * 0.45),
                PropShape::Sphere { radius } => SharedShape::ball(radius * 0.9),
                PropShape::Capsule { half_height, radius } => SharedShape::capsule_y(half_height * 0.9, radius * 0.9),
                PropShape::Cylinder { half_height, radius } => SharedShape::cylinder(half_height * 0.9, radius * 0.9),
            };
            let filter = QueryFilter::exclude_fixed().exclude_sensors().exclude_collider(prop.collider);
            if self.physics.intersect_shape(prop.home, shrunk.as_ref(), filter).next().is_some() {
                continue;
            }
            let size = def.shape.half_extent().max_element().clamp(0.1, 0.4);
            let (handle, home) = (prop.body, prop.home);
            let body = &mut self.physics.bodies[handle];
            body.set_position(home, true);
            body.set_linvel(Vector::ZERO, true);
            body.set_angvel(Vector::ZERO, true);
            self.props[i].still = 0;
            self.snow_puff(at, size, vec![]);
            puffed = true;
        }
    }
}

#[cfg(test)]
mod tidy_regression {
    use super::*;
    /// A room with its guests standing at a place of the map's own (x, z).
    fn at(guests: i32, x: f32, z: f32) -> Room {
        let mut map: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
        for i in 0..guests as usize {
            map["arrivals"][i] = json!([x - i as f32 * 0.8, 0.6, z]);
        }
        let map = Arc::new(Map::read(&serde_json::to_vec(&map).unwrap()).unwrap());
        let mut r = Room::new("tidy".into(), map, 1).unwrap();
        r.open = true;
        for actor in 1..=guests {
            r.join(actor, format!("guest {actor}")).unwrap();
        }
        for _ in 0..crate::ticks(2.) {
            r.step();
        }
        r
    }
    fn steps(r: &mut Room, n: u32) {
        for _ in 0..n {
            r.step();
        }
    }
    fn place(r: &Room, prop: usize) -> Vector {
        r.physics.bodies[r.props[prop].body].translation()
    }
    /// Puts a prop down at a place (as if carried there and let go) and lets it come to rest.
    fn drop_at(r: &mut Room, prop: usize, to: Vector) {
        let body = &mut r.physics.bodies[r.props[prop].body];
        body.set_body_type(RigidBodyType::Dynamic, true);
        body.set_position(Pose::from_translation(to), true);
        body.set_linvel(Vector::ZERO, true);
        body.set_angvel(Vector::ZERO, true);
        steps(r, 60);
    }
    fn stall_room() -> (Room, StallDef) {
        let stall = Map::read(include_bytes!("../data/cabaret.json")).unwrap().stall.clone().expect("the map has a stall");
        (at(1, stall.counter[0], stall.counter[2]), stall)
    }
    #[test]
    fn a_bought_cup_left_on_the_ground_is_gone_a_minute_after_in_a_puff() {
        let (mut r, _) = stall_room();
        let tables = r.map.drinks.len();
        r.serve_cup(1, 2);
        steps(&mut r, 30);
        let cup = r.drinks[tables + 2].prop;
        // Taken off the counter and dropped on the snow a couple of metres away.
        let me = r.physics.bodies[r.players[&1].body].translation();
        drop_at(&mut r, cup, me + Vector::new(-2., -0.3, 0.));
        let lay = place(&r, cup);
        assert!(lay.y < me.y - 0.4 && !r.map.on_shelf(lay - Vector::Y * 0.0725), "it lies on the ground: {lay:?}");
        let serial = r.snow.serial;
        steps(&mut r, LITTER_TICKS - 90);
        assert!(r.physics.bodies[r.props[cup].body].is_dynamic() && place(&r, cup).distance(lay) < 0.05 && r.snow.serial == serial, "not yet: a minute is a minute");
        steps(&mut r, 60);
        let body = &r.physics.bodies[r.props[cup].body];
        assert!(body.is_fixed() && body.translation().distance(r.props[cup].home.translation) < 0.01, "back in stock, out of sight");
        assert_eq!(r.snow.serial, serial + 1, "in a puff");
        assert!(Vector::new(r.snow.puff[0], r.snow.puff[1], r.snow.puff[2]).distance(lay) < 0.05 && r.snow.hit.is_empty(), "where it lay, in nobody's face");
        assert_eq!(r.snapshot()["drinks"][tables + 2]["sips"], 3, "and full, to be sold again");
    }
    #[test]
    fn a_bought_cup_on_the_counter_or_a_table_waits_for_its_buyer() {
        let (mut r, _) = stall_room();
        let tables = r.map.drinks.len();
        r.serve_cup(1, 4);
        steps(&mut r, 30);
        let cup = r.drinks[tables + 4].prop;
        let served = place(&r, cup);
        let serial = r.snow.serial;
        steps(&mut r, LITTER_TICKS + 60);
        assert!(r.physics.bodies[r.props[cup].body].is_dynamic() && place(&r, cup).distance(served) < 0.02 && r.snow.serial == serial, "on the counter after a minute and more");
        steps(&mut r, CUP_TIDY_TICKS - LITTER_TICKS - 60);
        assert!(r.physics.bodies[r.props[cup].body].is_fixed() && r.snow.serial == serial + 1, "two minutes on, it is taken back");
        // Carried into the hall and stood on a table: the same.
        r.serve_cup(1, 4);
        steps(&mut r, 2);
        // (Beside the table's own cups, on its cloth.)
        let table = r.map.point([r.map.tables[0][0] - 0.3, r.map.drinks[0][1], r.map.tables[0][2] + 0.3]);
        drop_at(&mut r, cup, table + Vector::Y * 0.09);
        assert!(r.map.on_shelf(place(&r, cup) - Vector::Y * CUP_SHAPE[4].0), "it stands on the table: {:?}", place(&r, cup));
        steps(&mut r, LITTER_TICKS + 30);
        assert!(r.physics.bodies[r.props[cup].body].is_dynamic(), "on a table after a minute");
        // Knocked off it onto the floor, it is litter.
        drop_at(&mut r, cup, table + Vector::new(1.2, -0.6, 0.));
        steps(&mut r, LITTER_TICKS);
        assert!(r.physics.bodies[r.props[cup].body].is_fixed(), "a minute on the floor");
    }
    #[test]
    fn every_touch_starts_the_minute_again() {
        let (mut r, _) = stall_room();
        let tables = r.map.drinks.len();
        r.serve_cup(1, 0);
        steps(&mut r, 30);
        let cup = r.drinks[tables].prop;
        let me = r.physics.bodies[r.players[&1].body].translation();
        drop_at(&mut r, cup, me + Vector::new(-2., -0.3, 0.));
        steps(&mut r, LITTER_TICKS - 300);
        // Nudged along the ground.
        let body = r.props[cup].body;
        r.physics.bodies[body].set_linvel(Vector::new(0., 0., 0.8), true);
        steps(&mut r, LITTER_TICKS - 100);
        assert!(r.physics.bodies[body].is_dynamic(), "a minute from the nudge has not passed");
        steps(&mut r, 200);
        assert!(r.physics.bodies[body].is_fixed(), "now it has");
    }
    // An open place on the snow, away from everything that stands on the grounds (snow.rs's).
    const OPEN: [f32; 2] = [-30., -30.];
    fn lump(r: &mut Room, radius: f32, to: Vector) -> usize {
        let lump = r.snow_take().unwrap();
        r.snow_size(lump, radius);
        r.snow_loose(lump, Vector::ZERO);
        let body = r.snow_body(lump);
        r.physics.bodies[body].set_translation(to, true);
        lump
    }
    #[test]
    fn a_snowball_left_lying_melts_in_a_minute_with_people_by_and_a_snowman_stands() {
        let mut r = at(1, OPEN[0], OPEN[1]);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let me = r.physics.bodies[r.players[&1].body].translation();
        // A snowman of two, built where its builder stands by.
        let base = lump(&mut r, 0.42, Vector::new(me.x + 2.5, ground + 0.43, me.z));
        steps(&mut r, 60);
        let top = place(&r, r.snow.lumps[base].prop);
        let head = lump(&mut r, 0.25, top + Vector::new(0.02, 0.42 + 0.26, 0.));
        steps(&mut r, 60);
        assert!(r.snow.lumps[head].state == LumpState::Packed, "a snowman");
        // A snowball made and dropped at one's feet.
        r.action(1, Action::SnowMake).unwrap();
        let ball = r.snow.lumps.iter().position(|l| l.state == LumpState::Loose).unwrap();
        steps(&mut r, 45);
        let lay = place(&r, r.snow.lumps[ball].prop);
        let serial = r.snow.serial;
        steps(&mut r, LITTER_TICKS - 120);
        assert!(r.snow.lumps[ball].state == LumpState::Loose && r.snow.serial == serial, "not yet");
        steps(&mut r, 150);
        assert!(r.snow.lumps[ball].state == LumpState::Stock && r.snow.serial == serial + 1, "melted, in a puff");
        assert!(Vector::new(r.snow.puff[0], r.snow.puff[1], r.snow.puff[2]).distance(lay) < 0.1 && (r.snow.puff[3] - SNOW_MIN).abs() < 0.01, "where it lay, as big as it was");
        // The snowman is not litter.
        steps(&mut r, 3 * LITTER_TICKS);
        assert!(r.snow.lumps[base].state == LumpState::Packed && r.snow.lumps[head].state == LumpState::Packed && r.snow.serial == serial + 1, "the snowman stands");
    }
    #[test]
    fn what_is_in_the_hand_is_never_litter() {
        let mut r = at(1, OPEN[0], OPEN[1]);
        let me = r.physics.bodies[r.players[&1].body].translation();
        let ball = lump(&mut r, 0.12, me + Vector::new(0., 0.2, 0.9));
        steps(&mut r, 30);
        let prop = r.snow.lumps[ball].prop;
        r.input(1, Input { seq: 1, ..Default::default() }).unwrap();
        r.step();
        r.action(1, Action::PropGrab { prop, point: None }).expect("within reach");
        let held = me + Vector::new(0.4, 0.5, 1.5);
        for tick in 0..(2 * LITTER_TICKS) {
            r.input(1, Input { seq: 2 + tick, pull: Some(held.to_array()), ..Default::default() }).unwrap();
            r.step();
        }
        assert!(r.players[&1].grab.is_some() && r.snow.lumps[ball].state == LumpState::Loose, "held two minutes, it is still there");
    }
    #[test]
    fn puffs_come_one_at_a_time_so_that_each_is_seen() {
        let mut r = at(1, OPEN[0], OPEN[1]);
        let ground = r.map.point([0., -0.31, 0.]).y;
        let me = r.physics.bodies[r.players[&1].body].translation();
        let balls: Vec<usize> = (0..3).map(|k| lump(&mut r, 0.15, Vector::new(me.x + 2. + k as f32, ground + 0.16, me.z + 2.))).collect();
        let serial = r.snow.serial;
        let mut seen = vec![];
        for _ in 0..(LITTER_TICKS + 200) {
            r.step();
            if r.snow.serial != serial + seen.len() as u32 {
                seen.push(r.tick);
            }
        }
        assert!(balls.iter().all(|b| r.snow.lumps[*b].state == LumpState::Stock), "all three melted");
        assert_eq!(seen.len(), 3, "three puffs");
        assert!(seen.windows(2).all(|w| w[1] - w[0] >= PUFF_GAP), "a third of a second apart at least: {seen:?}");
    }
    #[test]
    fn a_thing_of_the_map_left_away_goes_home_in_a_minute_and_is_never_taken_away() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let gift = map.props.iter().position(|p| p.kind == "gift").unwrap();
        let at_gift = map.props[gift].position;
        let mut r = at(1, at_gift[0] + 3., at_gift[2] + 3.);
        let props = r.props.len();
        let home = r.props[gift].home.translation;
        let others: Vec<Vector> = (0..r.map.first_cup).map(|i| place(&r, i)).collect();
        drop_at(&mut r, gift, home + Vector::new(-1.5, 0.3, 1.0));
        let lay = place(&r, gift);
        let serial = r.snow.serial;
        steps(&mut r, LITTER_TICKS - 90);
        assert!(place(&r, gift).distance(lay) < 0.05 && r.snow.serial == serial, "not yet");
        steps(&mut r, 60);
        assert!(place(&r, gift).distance(home) < 0.05 && r.props.len() == props, "home again, and still a thing of the map");
        assert!(r.snow.serial == serial + 1 && Vector::new(r.snow.puff[0], r.snow.puff[1], r.snow.puff[2]).distance(lay) < 0.05, "with a puff where it lay");
        // What stays where the map put it is left alone.
        steps(&mut r, 2 * LITTER_TICKS);
        assert_eq!(r.snow.serial, serial + 1, "no puff for what is at home");
        for (i, was) in others.iter().enumerate().filter(|(i, _)| *i != gift) {
            assert!(place(&r, i).distance(*was) < 0.05, "prop {i} has not moved");
        }
        // Knocked over where it stands, a box is away from home too.
        let trunk = r.map.props.iter().position(|p| p.kind == "trunk").unwrap();
        let home = r.props[trunk].home;
        r.physics.bodies[r.props[trunk].body].set_position(Pose::from_parts(home.translation + Vector::Y * 0.1, Rotation::from_rotation_z(1.57)), true);
        steps(&mut r, LITTER_TICKS + 60);
        let body = &r.physics.bodies[r.props[trunk].body];
        assert!(body.translation().distance(home.translation) < 0.05 && (*body.rotation() * Vector::Y).y > 0.99, "set on its feet at home");
    }
    #[test]
    fn a_thing_of_the_map_waits_while_somebody_stands_in_its_place() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let gift = map.props.iter().position(|p| p.kind == "gift").unwrap();
        let at_gift = map.props[gift].position;
        let mut r = at(1, at_gift[0] + 3., at_gift[2] + 3.);
        let home = r.props[gift].home.translation;
        drop_at(&mut r, gift, home + Vector::new(-1.5, 0.3, 1.0));
        let lay = place(&r, gift);
        // Somebody stands where it belongs.
        let stand = Vector::new(home.x, r.physics.bodies[r.players[&1].body].translation().y, home.z);
        r.warp(1, stand, None);
        steps(&mut r, LITTER_TICKS + 60);
        assert!(place(&r, gift).distance(lay) < 0.05, "it does not come back into somebody");
        r.warp(1, stand + Vector::new(3., 0., 3.), None);
        steps(&mut r, 10);
        assert!(place(&r, gift).distance(home) < 0.05, "it does once they step off");
    }
    #[test]
    fn a_quest_rooms_things_are_the_rooms_while_a_team_is_in_it() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let rooms = &map.quest.as_ref().unwrap().rooms;
        let index = rooms.iter().position(|q| q.id == "chest").unwrap();
        let chest = rooms[index].props[0];
        let mut r = at(1, 0., 0.);
        r.quest.teams.insert(1, 1);
        r.quest_start(1, index, &[1]);
        steps(&mut r, 30);
        let home = r.props[chest].home.translation;
        drop_at(&mut r, chest, home + Vector::new(0.8, 0.2, 0.));
        let lay = place(&r, chest);
        steps(&mut r, LITTER_TICKS + 60);
        assert!(r.quest.runs[index].is_some(), "the team is still at it");
        assert!(place(&r, chest).distance(lay) < 0.05, "and the chest is where they left it");
        r.quest_finish(index, Outcome::Skipped);
        steps(&mut r, 10);
        assert!(place(&r, chest).distance(home) < 0.05, "the run over, it goes home");
    }
    #[test]
    fn the_stalls_things_go_back_half_a_minute_after_they_were_left_and_a_gift_still_waits_its_minute() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let stall: Vec<usize> = map.props.iter().enumerate().filter(|(_, p)| p.kind.starts_with("stall_")).map(|(i, _)| i).collect();
        assert_eq!(stall.len(), 6, "the bell, the cocoa tin, two mugs, two logs");
        let bell = map.props.iter().position(|p| p.kind == "stall_bell").unwrap();
        let gift = map.props.iter().position(|p| p.kind == "gift").unwrap();
        let counter = map.stall.as_ref().unwrap().counter;
        let mut r = at(1, counter[0] - 1.5, counter[2] + 1.5);
        // Everything stands still where it was put (on the counter, by the woodpile) and nothing is due.
        for &i in &stall {
            assert!(place(&r, i).distance(r.props[i].home.translation) < 0.02, "{} stands where it was authored: {:?}", map.props[i].kind, place(&r, i));
        }
        let home = r.props[bell].home.translation;
        let me = r.physics.bodies[r.players[&1].body].translation();
        // Rung, carried off and dropped on the snow; a gift likewise, at the same moment.
        drop_at(&mut r, bell, me + Vector::new(-2.5, -0.4, 0.5));
        let gift_home = r.props[gift].home.translation;
        drop_at(&mut r, gift, gift_home + Vector::new(1.5, 0.3, 0.));
        let lay = place(&r, bell);
        assert!(lay.distance(home) > 1.5, "it lies away from the counter: {lay:?}");
        steps(&mut r, STALL_TIDY_TICKS - 120);
        assert!(place(&r, bell).distance(lay) < 0.05, "not yet: half a minute is half a minute");
        steps(&mut r, 120);
        let body = &r.physics.bodies[r.props[bell].body];
        assert!(body.translation().distance(home) < 0.05 && body.is_dynamic(), "back on the counter, still a thing to pick up");
        assert!(place(&r, gift).distance(gift_home) > 0.5, "the gift keeps its minute");
        steps(&mut r, LITTER_TICKS);
        assert!(place(&r, gift).distance(gift_home) < 0.05, "and then goes home too");
    }
    #[test]
    fn a_tables_cup_left_on_the_floor_goes_back_to_its_table_in_a_minute() {
        let map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        let cup = map.drinks[0];
        let mut r = at(1, cup[0] + 0.9, cup[2] + 0.9);
        let prop = r.drinks[0].prop;
        let home = r.props[prop].home.translation;
        drop_at(&mut r, prop, home + Vector::new(1.0, -0.6, 0.));
        let serial = r.snow.serial;
        steps(&mut r, LITTER_TICKS - 90);
        assert!(place(&r, prop).distance(home) > 0.5, "not yet");
        steps(&mut r, 60);
        assert!(place(&r, prop).distance(home) < 0.05 && r.physics.bodies[r.props[prop].body].is_dynamic() && r.snow.serial == serial + 1, "back on its table, in a puff");
    }
}
