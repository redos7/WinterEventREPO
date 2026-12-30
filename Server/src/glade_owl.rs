// (2.35) The Owl Post's owl over the glade (Mod/GladeOwl.cs draws it). It is shy: it comes only to those who have sat
// quietly by the glade's fire for a while, and not often then. The world decides, so that everybody there sees the same
// owl at the same moment; all that goes out is when it set off.
//
// Quiet is: somebody on the logs round the fire; no more than four on the glade; nobody running, knocked down, holding a
// lit sparkler or a ball of snow; no cracker lit or gone off near; nothing thrown flying about; no game of hide and seek
// or tag. Every whole minute of it is one chance in three. After a visit it stays away for twenty-five minutes.
const GLADE_FIRE: [f32; 3] = [-9., 0., 26.];
const GLADE_LOGS: f32 = 3.2;
const GLADE_REACH: f32 = 22.;
const GLADE_COMPANY: usize = 4;
const GLADE_CRACKERS: f32 = 34.;
const OWL_QUIET: u64 = crate::ticks(60.);
const OWL_ODDS: u64 = 3;
const OWL_AWAY: u64 = crate::ticks(25. * 60.);
/// As long as the client needs to show the whole outing, and a little.
const OWL_OUT: u64 = crate::ticks(110.);
pub const OWL_KEY: &str = "StarlightCabaret.moon.owl";

#[derive(Default)]
pub(crate) struct GladeOwl {
    quiet_since: u64,
    minutes: u64,
    set_off: u64,
    dice: u64,
}
/// (quiet, one chance in, away), in ticks: as above, unless a stand asks for a quicker owl with RED_OWL_TEST="6,1,120"
/// (seconds, odds, seconds). No server sets it.
fn owl_rule() -> (u64, u64, u64) {
    static RULE: std::sync::OnceLock<(u64, u64, u64)> = std::sync::OnceLock::new();
    *RULE.get_or_init(|| {
        std::env::var("RED_OWL_TEST")
            .ok()
            .and_then(|v| {
                let n: Vec<f64> = v.split(',').filter_map(|x| x.trim().parse().ok()).filter(|x| (1. ..=3600.).contains(x)).collect();
                (n.len() == 3).then(|| (crate::ticks(n[0]), n[1] as u64, crate::ticks(n[2])))
            })
            .unwrap_or((OWL_QUIET, OWL_ODDS, OWL_AWAY))
    })
}
impl GladeOwl {
    /// True when there is something new to tell.
    fn step(&mut self, tick: u64, quiet: bool, (minute, odds, away): (u64, u64, u64)) -> bool {
        if self.set_off != 0 && tick == self.set_off + OWL_OUT.next_multiple_of(crate::ticks(0.2)) {
            return true; // back home: told no more
        }
        if !quiet {
            self.quiet_since = 0;
            return false;
        }
        if self.quiet_since == 0 {
            self.quiet_since = tick.max(1);
            self.minutes = 0;
        }
        let minutes = (tick - self.quiet_since) / minute;
        if minutes == self.minutes {
            return false;
        }
        self.minutes = minutes;
        if self.set_off != 0 && tick < self.set_off + away.max(OWL_OUT) {
            return false;
        }
        // xorshift: nothing hangs on it but an owl.
        self.dice = if self.dice == 0 { 0x9e37_79b9_7f4a_7c15 ^ tick } else { self.dice };
        self.dice ^= self.dice << 13;
        self.dice ^= self.dice >> 7;
        self.dice ^= self.dice << 17;
        if (self.dice >> 20) % odds != 0 {
            return false;
        }
        self.set_off = tick;
        true
    }
    fn told(&self, tick: u64) -> i32 {
        if self.set_off == 0 || tick >= self.set_off + OWL_OUT { 0 } else { crate::activities::Activities::clock(self.set_off) }
    }
}
impl Room {
    fn owl_tick(&mut self) {
        if self.library_door.is_none() || self.tick % crate::ticks(0.2) != 0 {
            return;
        }
        let quiet = self.glade_quiet();
        if self.owl.step(self.tick, quiet, owl_rule()) {
            self.revision += 1;
        }
    }
    fn glade_quiet(&self) -> bool {
        let fire = self.map.point(GLADE_FIRE);
        let near = |at: Vector, reach: f32| (at.x - fire.x).hypot(at.z - fire.z) < reach;
        let by_the_fire = self.players.values().any(|p| {
            !p.removed && p.seat.is_some_and(|s| near(self.map.point(self.map.seats[s].position), GLADE_LOGS))
        });
        if !by_the_fire || self.quest.party.running() {
            return false;
        }
        let mut company = 0;
        for (actor, p) in &self.players {
            let body = &self.physics.bodies[p.body];
            if p.removed || p.in_doorway() || p.wing.is_some() || p.role.flying || !near(body.translation(), GLADE_REACH) {
                continue;
            }
            company += 1;
            let v = body.linvel();
            if company > GLADE_COMPANY
                || p.tumble.is_some()
                || (p.seat.is_none() && v.x.hypot(v.z) > 3.3)
                || self.festive.sparklers_burning(*actor, self.tick) > 0
                || p.grab.as_ref().is_some_and(|g| self.snow_extent(g.prop).is_some())
            {
                return false;
            }
        }
        let petards = &self.festive.petards;
        if petards.lit.iter().any(|l| self.props.get(l.prop).is_some_and(|p| near(self.physics.bodies[p.body].translation(), GLADE_CRACKERS)))
            || petards.bangs.iter().any(|b| self.tick < b.tick + crate::ticks(10.) && near(self.map.point(b.at), GLADE_CRACKERS))
        {
            return false;
        }
        !self.props.iter().any(|prop| {
            let body = &self.physics.bodies[prop.body];
            body.is_dynamic() && !body.is_sleeping() && near(body.translation(), GLADE_REACH) && body.linvel().length() > 2.5
        })
    }
}

#[cfg(test)]
mod owl_tests {
    use super::*;
    const RULE: (u64, u64, u64) = (OWL_QUIET, OWL_ODDS, OWL_AWAY);

    fn glade(guests: i32) -> Room {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("owl".into(), map, 1).unwrap();
        r.open = true;
        for a in 1..=guests {
            r.join(a, format!("guest-{a}")).unwrap();
            let at = r.map.point([-14. - a as f32, 0.9, 26.]);
            r.warp(a, at, None);
        }
        let log = (0..r.map.seats.len()).find(|s| {
            let p = r.map.seats[*s].position;
            (p[0] - GLADE_FIRE[0]).hypot(p[2] - GLADE_FIRE[2]) < GLADE_LOGS
        }).expect("the glade's fire has logs to sit on");
        let at = r.map.point(r.map.seats[log].position) + Vector::Y * 1.2;
        r.warp(1, at, None);
        r.action(1, Action::Sit { seat: log }).unwrap();
        for _ in 0..crate::ticks(3.) {
            r.step();
        }
        r
    }

    #[test]
    fn quiet_by_the_fire_is_told_from_noise() {
        let mut r = glade(4);
        assert!(r.players[&1].seat.is_some());
        assert!(r.glade_quiet(), "four friends, one of them on a log");
        r.action(1, Action::Stand).unwrap();
        r.step();
        assert!(!r.glade_quiet(), "nobody sits");
        let mut r = glade(5);
        assert!(!r.glade_quiet(), "a crowd");
        r.quest_to_hall(5);
        assert!(r.glade_quiet(), "the fifth went to the hall");
        r.players.get_mut(&2).unwrap().role.flying = true;
        r.festive.petards.bangs.push(PetardBang { n: 1, lit: 1, at: [-20., 0., 20.], tick: r.tick, kind: "bang", actor: 3, hand: 0, shoved: vec![], downed: vec![] });
        assert!(!r.glade_quiet(), "a cracker went off");
        r.festive.petards.bangs.clear();
        assert!(r.glade_quiet());
        let body = r.players[&3].body;
        r.physics.bodies[body].set_linvel(Vector::new(5., 0., 0.), true);
        assert!(!r.glade_quiet(), "somebody runs about");
    }

    #[test]
    fn the_glade_does_not_count_guests_awaiting_disconnect() {
        let mut r = glade(5);
        r.set_role(2, StageRole::Host).unwrap();
        assert!(!r.glade_quiet(), "a crowd");
        r.kick(2, 5, "test").unwrap();
        assert!(r.glade_quiet(), "four left");
        r.kick(2, 1, "test").unwrap();
        assert!(!r.glade_quiet(), "the only seated guest has gone");
    }

    #[test]
    fn a_game_keeps_it_away() {
        let mut r = glade(3);
        assert!(r.glade_quiet());
        r.join(9, "host".into()).unwrap();
        r.set_role(9, StageRole::Host).unwrap();
        r.quest_command(9, QuestCommand::PartyOpen { mode: "hide".into(), seconds: 0 }).unwrap();
        assert!(!r.glade_quiet());
    }

    #[test]
    fn it_is_rare_and_never_twice_in_twenty_five_minutes() {
        // Two hundred evenings of three hours, all of them quiet.
        let (mut visits, mut chances, mut first) = (0u64, 0u64, Vec::new());
        for evening in 1..=200u64 {
            let mut owl = GladeOwl { dice: evening * 7919, ..Default::default() };
            let (mut last, mut came) = (0, false);
            for k in 0..(3 * 3600 * 5) {
                let tick = 100 + k * crate::ticks(0.2);
                let was = owl.set_off;
                owl.step(tick, true, RULE);
                if owl.set_off != was {
                    assert!(last == 0 || tick - last >= OWL_AWAY);
                    assert!((tick - 100) % OWL_QUIET == 0 && tick - 100 >= OWL_QUIET);
                    last = tick;
                    visits += 1;
                    if !came { first.push((tick - 100) / OWL_QUIET); came = true; }
                }
            }
            chances += 1;
        }
        let wait = first.iter().sum::<u64>() as f64 / first.len() as f64;
        assert!((2.4..3.7).contains(&wait), "the first after {wait} quiet minutes on average");
        assert!((5.0..7.0).contains(&(visits as f64 / chances as f64)));
    }

    #[test]
    fn a_minute_broken_off_begins_again_and_a_flight_is_told_once() {
        let mut owl = GladeOwl::default();
        let rule = (OWL_QUIET, 1, OWL_AWAY);
        let beat = crate::ticks(0.2);
        let mut tick = beat * 50;
        let mut go = |owl: &mut GladeOwl, seconds: f64, quiet: bool| {
            let mut news = 0;
            for _ in 0..crate::ticks(seconds) / beat { tick += beat; news += u32::from(owl.step(tick, quiet, rule)); }
            (news, tick)
        };
        assert_eq!(go(&mut owl, 59., true).0, 0);
        go(&mut owl, 1., false);
        assert_eq!(go(&mut owl, 59., true).0, 0, "not the sum of two halves");
        let (news, at) = go(&mut owl, 2., true);
        assert_eq!(news, 1);
        assert!(owl.told(at) != 0);
        let (news, at) = go(&mut owl, 120., false);
        assert_eq!((news, owl.told(at)), (1, 0), "noise does not call it back; afterwards it is told no more");
        assert_eq!(go(&mut owl, 20. * 60., true).0, 0);
        assert_eq!(go(&mut owl, 6. * 60., true).0, 2, "off again after its rest, and home");
    }
}
