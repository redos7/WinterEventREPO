// The prison: a host sends a player to a coal mine for a set time.
//
// A place of its own beside the quest rooms, entered only by a warp. Whoever is shut in may do only what `jail_refuses`
// lets through, and the end of every step puts back whoever is not where a prisoner should be, so a way of moving
// players added later is not a way out.

const PRISON_AT: [f32; 3] = [278., 0., 12.];
const PRISON_HALF: [f32; 2] = [8., 7.];
/// What `visit` calls it.
const PRISON_ROOM: &str = "prison";
const PRISON_SECONDS: [u32; 6] = [60, 180, 300, 600, 1200, 1800];
const PRISON_MOST: usize = 12;
const PRISON_NEWS: usize = 8;
/// Between two visits of one's own accord, seconds.
const OWN_GAP: f64 = 15.;

#[derive(Deserialize)]
struct PrisonPlan {
    solids: Vec<[f32; 6]>,
    spawns: Vec<[f32; 3]>,
    /// Where a visiting host is set down, in the guard's passage.
    look: Vec<[f32; 3]>,
    faces: Vec<PrisonFace>,
    rack: [f32; 3],
    pipes: Vec<[f32; 3]>,
    hopper: PrisonHopper,
    lever: [f32; 3],
    /// The cart's line, one leg after the other.
    rail: Vec<RailLeg>,
    /// The foot of the shelf for what is found.
    shelf: [f32; 3],
    /// What came after 2.34.93 (prison_life.rs, prison_dice.rs).
    life: PrisonLife,
    hatch: [f32; 3],
    tally: [f32; 3],
    door: [f32; 3],
    guard: PrisonPost,
    mouse: [f32; 3],
    lantern: [f32; 3],
}
#[derive(Deserialize)]
struct PrisonFace {
    at: [f32; 3],
}
#[derive(Deserialize)]
struct PrisonHopper {
    at: [f32; 3],
    size: [f32; 3],
}
/// The guard's places, [x, z].
#[derive(Deserialize)]
struct PrisonPost {
    route: [[f32; 2]; 2],
    stove: [f32; 2],
    hatch: [f32; 2],
    door: [f32; 2],
}
fn longest_sentence() -> u64 {
    span(*PRISON_SECONDS.iter().max().unwrap() as f64)
}
fn prison_plan() -> &'static PrisonPlan {
    static PLAN: std::sync::OnceLock<PrisonPlan> = std::sync::OnceLock::new();
    PLAN.get_or_init(|| serde_json::from_str(include_str!("../data/prison.json")).expect("invalid prison"))
}

#[derive(Clone, Copy, Debug, Serialize, Deserialize)]
struct Sentence {
    until: u64,
    /// As the host set it, and how much work has taken off (at most half).
    total: u64,
    cut: u64,
    rung: bool,
    /// (2.37) They went in of their own accord, and may leave when they like.
    #[serde(default, skip_serializing_if = "is_false")]
    own: bool,
}

/// `new` came in under the name of a prisoner whose old connection is still here.
struct Back { old: i32, new: i32, since: u64 }

#[derive(Default)]
pub(crate) struct Jail {
    inside: BTreeMap<i32, Sentence>,
    /// Of those who left the game while shut in, by name: `until` is the time still to serve.
    away: BTreeMap<String, Sentence>,
    back: Vec<Back>,
    /// Everybody sentenced since they came in: an old connection has nothing more to hand over to them.
    had: std::collections::BTreeSet<i32>,
    presses: std::collections::VecDeque<(i32, u32)>,
    serial: u32,
    news: std::collections::VecDeque<(u32, &'static str, String, u32, i32)>,
    /// When somebody went in of their own accord the last time.
    own_at: BTreeMap<i32, u64>,
    work: Work,
    finds: Finds,
    escape: Escape,
    life: Life,
    slate: Slate,
    king: King,
}

/// The mine's boxes; what is told is what shuts the ways out behind the stone and the shelf (prison_escape.rs, prison_ways.rs).
fn install_prison(physics: &mut PhysicsWorld, map: &Map) -> Option<[ColliderHandle; 2]> {
    map.quest.as_ref()?;
    let centre = map.point(PRISON_AT);
    let (plan, way) = (prison_plan(), escape_plan());
    let [hole, cleft] = escape_plugs();
    let walls = plan.solids.iter().chain(&plan.life.solids).flat_map(|s| escape_cut(*s, hole)).flat_map(|s| escape_cut(s, cleft));
    physics.colliders.insert(bench_plan().solid(centre));
    physics.colliders.insert(duo_plan().slate.solid(centre));
    let mut last = Vec::new();
    for [x, y, z, w, h, d] in walls.chain(way.solids.iter().chain(&way.shelf.solids).copied()).chain([hole, cleft]) {
        last.push(physics.colliders.insert(
            ColliderBuilder::cuboid(w * 0.5, h * 0.5, d * 0.5)
                .translation(centre + Vector::new(x, y, z))
                .collision_groups(door_groups(false))
                .friction(0.7)
                .build(),
        ));
    }
    last.last_chunk().copied()
}
/// Within the part of the mine a prisoner may stand in (`at` from its centre).
fn in_cell(at: Vector) -> bool {
    at.x.abs() < 8. && (-0.5..5.).contains(&at.y) && at.z > -4.2 && at.z < 6.4 && !(at.x > 5.25 && at.z < 3.4)
}

impl Player {
    /// Which sealed place they are in, if any.
    fn zone(&self) -> Option<usize> {
        if self.mine { Some(usize::MAX) } else { self.wing }
    }
}

impl Room {
    fn is_jailed(&self, actor: i32) -> bool {
        self.jail.inside.contains_key(&actor)
    }
    fn free_members(&self, team: u8) -> Vec<i32> {
        self.quest.members(team).into_iter().filter(|a| !self.is_jailed(*a)).collect()
    }
    fn jail(&mut self, by: i32, who: i32, seconds: u32, press: u32) -> Result<()> {
        if self.players.get(&by).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        self.quest_def()?;
        if !PRISON_SECONDS.contains(&seconds) {
            return Err("invalid_seconds".into());
        }
        if self.jail.presses.contains(&(by, press)) {
            return Ok(());
        }
        let p = self.players.get(&who).filter(|p| !p.removed).ok_or("not_joined")?;
        if p.role.kind == StageRole::Host {
            return Err("cannot_jail_host".into());
        }
        let name = p.name.clone();
        if !self.is_jailed(who) {
            let left_behind = |old: &&i32| self.jail.back.iter().any(|b| b.old == **old && self.jail.had.contains(&b.new));
            if self.jail.inside.keys().filter(|a| !left_behind(a)).count() >= PRISON_MOST {
                return Err("jail_full".into());
            }
        }
        self.jail.presses.push_back((by, press));
        if self.jail.presses.len() > 64 {
            self.jail.presses.pop_front();
        }
        self.escape_return(who);
        let total = crate::ticks(seconds as f64) as u64;
        let s = Sentence { until: self.tick + total, total, cut: 0, rung: false, own: false };
        if !self.is_jailed(who) {
            self.king_done(who);
        }
        self.jail_serve(who, s);
        for new in self.jail.back.iter().filter(|b| b.old == who && self.jail.had.contains(&b.new)).map(|b| b.new).collect::<Vec<_>>() {
            self.jail_serve(new, s);
        }
        self.jail_news("in", name, seconds, who);
        Ok(())
    }
    /// (2.37) A guest goes in of their own accord, for a while, and comes out when they like. Two places stay free for the host's.
    fn jail_self(&mut self, who: i32, seconds: u32) -> Result<()> {
        self.quest_def()?;
        if !PRISON_SECONDS[..4].contains(&seconds) {
            return Err("invalid_seconds".into());
        }
        let p = self.players.get(&who).filter(|p| !p.removed).ok_or("not_joined")?;
        if p.role.kind == StageRole::Host {
            return Err("cannot_jail_host".into());
        }
        if self.is_jailed(who) {
            return Err("already_jailed".into());
        }
        if p.wing.is_some() {
            return Err("in_a_room".into());
        }
        if self.quest.party.active(who) {
            return Err("party_running".into());
        }
        if self.jail.own_at.get(&who).is_some_and(|at| self.tick < at + span(OWN_GAP)) {
            return Err("too_soon".into());
        }
        if self.jail.inside.len() + 2 >= PRISON_MOST {
            return Err("jail_full".into());
        }
        let (name, total) = (p.name.clone(), crate::ticks(seconds as f64) as u64);
        self.jail.own_at.insert(who, self.tick);
        self.escape_return(who);
        self.king_done(who);
        self.jail_serve(who, Sentence { until: self.tick + total, total, cut: 0, rung: false, own: true });
        self.jail_news("in", name, seconds, who);
        Ok(())
    }
    /// Out again, by the door: only who came of their own accord, and not out of the middle of an escape.
    fn jail_self_out(&mut self, who: i32) -> Result<()> {
        if !self.jail.inside.get(&who).ok_or("not_jailed")?.own {
            return Err("not_of_own_accord".into());
        }
        if self.jail.escape.runs(who) || self.escape_crawls(who) || self.jail.stows(who) {
            return Err("not_now".into());
        }
        self.jail_release(who, "left");
        Ok(())
    }
    fn jail_free(&mut self, by: i32, who: i32) -> Result<()> {
        if self.players.get(&by).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        if !self.is_jailed(who) {
            return Err("not_jailed".into());
        }
        self.jail_release(who, "freed");
        Ok(())
    }
    fn jail_release(&mut self, who: i32, how: &'static str) {
        if self.jail.inside.remove(&who).is_none() {
            return;
        }
        self.work_leave(who);
        self.king_done(who);
        if let Some(name) = self.players.get(&who).map(|p| p.name.clone()) {
            self.quest_to_hall(who);
            self.jail_news(how, name, 0, who);
        }
    }
    fn jail_release_all(&mut self) {
        self.jail.away.clear();
        self.jail.work.tally.clear();
        self.escape_forget();
        // A new evening begins at the coal again; what is on the shelf stays.
        let f = &mut self.jail.finds;
        (f.steps, f.loads, f.walls, f.rounds, f.opened) = (0, 0, [0; 8], 0, None);
        f.blocks.clear();
        f.charms.clear();
        self.growth_reset();
        let f = &mut self.jail.finds;
        f.edits += 1;
        for who in self.jail.inside.keys().copied().collect::<Vec<_>>() {
            self.jail_release(who, "freed");
        }
    }
    fn jail_news(&mut self, how: &'static str, name: String, seconds: u32, who: i32) {
        self.jail.serial += 1;
        self.jail.news.push_back((self.jail.serial, how, name, seconds, who));
        if self.jail.news.len() > PRISON_NEWS {
            self.jail.news.pop_front();
        }
        self.revision += 1;
    }
    /// Everything they were part of lets go of them, as when they leave the game, and they stand in the mine.
    fn jail_place(&mut self, who: i32) {
        self.quest.party.leave(who);
        self.road.ready.remove(&who);
        self.karaoke_leave(who);
        if self.broadcast == who { self.broadcast = 0; }
        if self.microphone_owner == who { self.microphone_owner = 0; }
        if self.dj_track.as_ref().is_some_and(|t| t.actor == who) { self.dj_track = None; }
        let spots: Vec<Vector> = prison_plan().spawns.iter().map(|s| self.map.point(PRISON_AT) + Vector::from_array(*s) + Vector::Y * 0.9).collect();
        let at = spots.iter().copied().find(|at| self.role_clear(who, *at)).unwrap_or(spots[who.unsigned_abs() as usize % spots.len()]);
        let p = self.players.get_mut(&who).unwrap();
        p.role = StageRoleState { kind: p.role.kind, ..Default::default() };
        p.knocked = None;
        let collider = p.collider;
        self.physics.colliders[collider].set_enabled(true);
        self.warp(who, at, None);
        self.players.get_mut(&who).unwrap().mine = true;
    }
    /// `sent`: a host has sent them away.
    fn jail_leave(&mut self, actor: i32, name: &str, sent: bool) {
        self.jail.had.remove(&actor);
        let new = self.jail.back.iter().filter(|b| b.old == actor && self.jail_heir(b.new)).map(|b| b.new).next_back();
        self.jail.back.retain(|b| b.old != actor && b.new != actor);
        // In the minute outside: as if he had been caught, or it would be the cheaper way.
        if self.escape_ends(actor) && !sent {
            self.jail_adds(actor, CAUGHT_YARD);
        }
        let Some(mut s) = self.jail.inside.remove(&actor) else { return };
        self.work_leave(actor);
        self.king_left(name);
        match new {
            Some(new) if self.jail.had.contains(&new) => {}
            Some(new) => self.jail_serve(new, s),
            None if self.jail.away.len() < 64 => {
                s.until = s.until.saturating_sub(self.tick);
                self.jail.away.insert(kick_key(name), s);
            }
            None => {}
        }
    }
    fn jail_heir(&self, new: i32) -> bool {
        self.players.get(&new).is_some_and(|p| p.role.kind != StageRole::Host)
    }
    fn jail_rejoin(&mut self, actor: i32) {
        let key = kick_key(&self.players[&actor].name);
        for old in self.jail.inside.keys().copied().filter(|a| kick_key(&self.players[a].name) == key).collect::<Vec<_>>() {
            self.jail.back.push(Back { old, new: actor, since: self.tick });
        }
        if let Some(mut s) = self.jail.away.remove(&key) {
            s.until += self.tick;
            self.jail_serve(actor, s);
        }
    }
    fn jail_serve(&mut self, who: i32, s: Sentence) {
        if !self.is_jailed(who) {
            self.jail_place(who);
            self.work_welcome(who);
            self.king_meets(who);
        }
        self.jail.inside.insert(who, s);
        self.jail.had.insert(who);
        self.revision += 1;
    }
    /// After a crash the old connection is kept for half a minute. If nothing more comes over it, the newcomer of that name
    /// is the prisoner and serves on; if it does, they only share a name. The old one stays shut in either way.
    fn jail_back(&mut self) {
        let mut back = std::mem::take(&mut self.jail.back);
        back.retain(|b| self.is_jailed(b.old) && self.jail_heir(b.new) && self.players.get(&b.old).is_some_and(|p| p.input_tick <= b.since + span(0.5)));
        for b in &back {
            if self.tick >= b.since + span(3.) && !self.jail.had.contains(&b.new) {
                self.escape_return(b.old);
                self.jail_serve(b.new, self.jail.inside[&b.old]);
            }
        }
        self.jail.back = back;
    }
    /// Work done takes time off for everybody inside, down to half of what the host set.
    fn jail_cut(&mut self, seconds: u32) {
        let outside = self.escape_runners();
        for (_, s) in self.jail.inside.iter_mut().filter(|(who, _)| !outside.contains(who)) {
            let off = (crate::ticks(seconds as f64) as u64).min((s.total / 2).saturating_sub(s.cut));
            s.cut += off;
            s.until = s.until.saturating_sub(off);
        }
        self.revision += 1;
    }
    /// Caught in the act he has so much more to serve; but what is left never goes over the longest sentence there is.
    fn jail_adds(&mut self, who: i32, seconds: f64) {
        let tick = self.tick;
        let Some(s) = self.jail.inside.get_mut(&who) else { return };
        let until = (s.until.max(tick) + span(seconds)).min((tick + longest_sentence()).max(s.until));
        if until != s.until {
            s.until = until;
            s.rung = false;
            self.revision += 1;
        }
    }
    fn jail_step(&mut self) {
        self.jail_back();
        self.escape_step();
        self.slate_step();
        let centre = self.map.point(PRISON_AT);
        for (who, s) in self.jail.inside.clone() {
            if self.jail.escape.runs(who) {
                continue;
            }
            if self.tick >= s.until && !self.escape_crawls(who) {
                self.jail_release(who, "out");
                continue;
            }
            if !s.rung && s.until.saturating_sub(self.tick) <= span(4.) {
                self.jail.inside.get_mut(&who).unwrap().rung = true;
                self.work_bell(who);
            }
            let Some(p) = self.players.get(&who) else { continue };
            let at = self.physics.bodies[p.body].translation() - centre;
            if !p.mine || p.wing.is_some() || p.seat.is_some() || p.role.flying || p.in_doorway() || self.activities.riding(&who) || !(in_cell(at) || self.jail.stows(who) || self.jail.escape.passes(self.tick, at)) {
                self.jail_place(who);
            }
        }
        if self.jail.inside.is_empty() {
            self.work_empty();
        }
        self.life_step();
        if self.players.values().any(|p| p.mine) {
            self.work_step();
        }
    }
    /// What a prisoner may not do: everything that is not named here.
    fn jail_refuses(&self, actor: i32, action: &Action) -> bool {
        // (Lying in the cart one has no hands.)
        self.is_jailed(actor) && self.jail.stows(actor) && matches!(action, Action::PropGrab { .. }) || self.is_jailed(actor)
            && !matches!(action, Action::PropGrab { .. } | Action::PropRelease | Action::PropThrow { .. } | Action::PropDistance { .. }
                | Action::FestiveUse { .. } | Action::DrinkSip { .. } | Action::DrinkSplash { .. } | Action::Expression { .. } | Action::Costume { .. }
                | Action::Colors { .. } | Action::Screen { .. }
                | Action::Quest { command: QuestCommand::Ping { .. } | QuestCommand::Ledger { .. } | QuestCommand::JailWork { .. } | QuestCommand::JailOut
                    // The poll and the star are theirs too; calls are refused in evening.rs.
                    | QuestCommand::Evening { .. } })
    }
    /// A host looks in, from the guard's side of the bars.
    fn jail_visit(&mut self, actor: i32) -> Result<()> {
        let index = self.quest_def()?.rooms.len();
        let p = &self.players[&actor];
        if p.role.visit == Some(index) {
            return Ok(());
        }
        self.bars_place(actor)?;
        self.jail.work.guard_job(self.tick, Guard::Salute, actor, None);
        Ok(())
    }
    fn jail_put(&self, state: &mut Value) {
        if self.map.quest.is_none() {
            return;
        }
        let known = state["implemented"].as_array_mut().unwrap();
        known.push(json!("jail"));
        // Twenty and thirty minutes.
        known.push(json!("jail_long"));
        // Of one's own accord.
        known.push(json!("jail_self"));
        // The mine of 2.34.92: glints, clean blows, cracks where one struck.
        known.push(json!("mine2"));
        known.push(json!("escape"));
        // Two more ways out of it (prison_ways.rs).
        known.push(json!("ways"));
        // The robe, friends at the bars, parcels, dice (prison_life.rs, prison_dice.rs).
        known.push(json!("jail_life"));
        // The piece for two and what is behind it (prison_wedge.rs).
        known.push(json!("jail_pair"));
        // The Mouse King alive (prison_king.rs).
        known.push(json!("king"));
        // Charms for the pick and the bench (prison_charms.rs).
        known.push(json!("charms"));
        // Lamps, firecrackers, the pick of the heart, the cart that grows, the canary, the slate of the day (prison_growth.rs).
        known.push(json!("growth"));
        let inside: serde_json::Map<String, Value> = self.jail.inside.iter().map(|(a, s)| (a.to_string(), if s.own { json!([s.until, s.total, true]) } else { json!([s.until, s.total]) })).collect();
        let mut block = json!({"inside": inside, "news": self.jail.news});
        self.work_put(&mut block);
        self.finds_put(&mut block);
        self.event_put(&mut block);
        self.slides_put(&mut block);
        self.heart_put(&mut block);
        self.charms_put(&mut block);
        self.growth_put(&mut block);
        self.escape_put(&mut block);
        self.life_put(&mut block);
        self.dice_put(&mut block);
        self.pair_put(&mut block);
        self.king_put(&mut block);
        state["jail"] = block;
        self.slate_put(state);
    }
}
