// The Mouse King's own life in his cell: his bench, the bars, whom he knows, whom he has knighted.
//
// What he does for the mine (prison_work.rs `mouse`: the sign, the tune, dice, the stolen lump, the crowns) comes first and
// stays as it is, for older mods too. Beside it stands what he does for himself, told as `king`:
// [act, from, until, place he comes from, place he goes to, whom he means, line, title]. Written when an act begins, never
// while it lasts; how it looks is every player's own game (Mod/PrisonKing.cs, PrisonKingMotion.cs), and both reckon the
// steps of a walk alike (`king_steps`).
//
// He knows people by the name the kicks and the sentences go by (`kick_key`): how often they sat, how the last dice fell,
// whether they gave him something, whether they left without him. Kept between evenings in the ledger's side file (`king`),
// at most KING_KNOWS of them; an older world ignores the field and drops it.

/// x, z and heading: on the bench (as he sits down), before it (as he has risen), at the bars, there with his back turned, at the
/// wall he draws on, where he angles from, halfway, along the grate, and before the gap between two straight bars. The mod has the same.
const KING_PLACES: [[f32; 3]; 9] = [[6.41, 0.95, -90.], [6.47, 0.95, -90.], [5.46, 0.10, -90.], [5.46, 0.10, 90.], [7.51, -0.15, 90.], [5.50, -0.85, -140.], [6.25, 0.05, -90.], [5.52, 1.05, -90.], [5.46, 0.964, -90.]];
const BENCH: usize = 0;
const RISEN: usize = 1;
const BARS: usize = 2;
const TURNED: usize = 3;
const WALL: usize = 4;
const ANGLING: usize = 5;
const HALFWAY: usize = 6;
const ALONG: usize = 7;
const GAP: usize = 8;
const KING_RISES: f64 = 80. / 30.;
const KING_SITS: f64 = 112. / 30.;
/// One step of his walk and of the Nutcracker's as he does it: metres, seconds.
const KING_WALKS: (f32, f64) = (0.105, 1. / 3.);
const KING_MARCHES: (f32, f64) = (0.085, 14. / 30.);
const KING_KNIGHTS: f64 = 4.6;
/// So near his grate somebody has come to see him; so long after the last one he goes back to his bench.
const KING_NEAR: f32 = 2.4;
const KING_WAITS: f64 = 8.;
/// He is quiet more often than he talks: between two lines nobody has asked for (a remark on what happens in the mine is one of
/// them, however much happens); after a line before a greeting or a farewell; and before he says the same again.
const KING_QUIET: f64 = 25.;
const KING_BREATH: f64 = 9.;
const KING_AGAIN: f64 = 600.;
/// A remark later than this is no remark any more.
const KING_FRESH: f64 = 3.5;
const KING_KNOWS: usize = 200;
const KING_TITLES: u8 = 20;
/// Down on one's knees before him so long.
const KNEELS: f64 = 1.;
const KNEEL_REACH: f32 = 1.7;
/// Asked so often within so long he is offended, and stays so.
const PESTERS: u8 = 5;
const PESTERED: f64 = 15.;
const KING_SULKS: f64 = 40.;
/// Somebody stands before him and does nothing.
const KING_STARED: f64 = 22.;
/// High five; the same with the paw pulled away; how long an ear may be scratched, and how long at least, or he asks for more;
/// a round of stone, scissors, paper: three beats, the hands, and what he makes of it.
const KING_PAW: f64 = 54. / 30.;
const KING_TRICK: f64 = 84. / 30.;
const EAR_MOST: f64 = 14.;
const EAR_LEAST: f64 = 2.2;
const EAR_ENDS: f64 = 1.3;
const EAR_MORE: f64 = 60. / 30.;
const KING_HANDS: f64 = 126. / 30.;
const HANDS_SHOWN: f64 = 48. / 30.;
/// Nobody has him to himself for longer: then state business calls.
const KING_PLAYS: f64 = 20.;
const KING_BUSINESS: f64 = 25.;
/// Bows: his nod to one; so many in time and he dances, on the beat of whoever bows.
const KING_BOWS: f64 = 50. / 30.;
const BOWS_DANCE: usize = 3;
/// (Down is down for half a second at least and up as long, world.rs: of quick taps only every second one is seen, so what is slow
/// here may be a quick beat on the key. He takes slow ones double time.)
const BOW_BEAT: [f64; 2] = [0.35, 1.75];
const BOW_SLOW: f64 = 0.95;
/// His answer to a face.
const KING_FACE: f64 = 66. / 30.;
/// They dig in time: he conducts, a few bars and a grand end, and not again for a while. (Round: 72 frames, four beats of .6 s.)
const KING_CONDUCTS: f64 = (168. + 72. * 3.) / 30.;
const KING_ORCHESTRA: f64 = 240.;
/// Shouted at he holds his ears as long as it lasts and so much longer; spoken to very softly he leans over and listens.
const KING_LOUD: f64 = 128. / 30.;
const LOUD_ENDS: f64 = 68. / 30.;
const KING_HARKS: f64 = 112. / 30.;
const HARK_ENDS: f64 = 36. / 30.;
const KING_EARS: f64 = 9.;
/// In the dark he makes himself small.
const KING_PEEPS: f64 = 150. / 30. + 97. / 30.;
const KING_WAVES: f64 = 132. / 30.;
/// A lump of coal thrown at his grate (it is half as big as he is and stays outside): he is down so long before it strikes. The
/// second one from the same hand within this time he takes amiss.
const KING_DODGES: f64 = 74. / 30.;
const DODGE_LEAD: f32 = 0.24;
const THROWN_AGAIN: f64 = 60.;
/// The operator's camera is on him so long, with the picture on the stage's screen: he poses, two rounds of it, and then not for
/// a while.
const KING_FILMED: f64 = 0.7;
const KING_POSES: f64 = (168. + 120.) / 30.;
const KING_VAIN: f64 = 60.;
/// Busy no longer than this with his tune he still takes a paw or a hand, afterwards.
const KING_HEARS: f64 = 4.;
/// So many different things he does before one of them comes again.
const KING_VARIES: usize = 6;
/// Between two pranks on the Nutcracker.
const KING_PRANK: f64 = 260.;
/// Of the angling: when the lantern leaves the other's hand, when it is his, and when he lets it go again (Authoring/prison/king/clips).
const LAMP_BITES: f64 = 154. / 30.;
const LAMP_LANDS: f64 = 288. / 30.;
const ANGLES: f64 = 330. / 30.;
const LAMP_GOES: f64 = 62. / 30.;
const GIVES_BACK: f64 = 104. / 30.;
const LAMP_FLIES: f64 = 1.6;

// The lines, by the numbers of their files (dpw-033-notes/mouse-king/lines.md, lines2.md).
const SAYS_HELLO: [i32; 8] = [1, 2, 3, 4, 5, 6, 89, 141];
const SAYS_ROBE: [i32; 3] = [85, 86, 87];
const SAYS_CROWD: [i32; 2] = [88, 90];
const SAYS_DIGGING: [i32; 9] = [8, 9, 10, 11, 12, 13, 14, 15, 16];
const SAYS_ALONE: [i32; 11] = [58, 59, 101, 102, 103, 104, 105, 106, 107, 108, 142];
/// Asked he has an answer from everywhere; what belongs to an occasion is not among them.
const SAYS_ASKED: [i32; 38] = [1, 2, 3, 4, 5, 8, 9, 10, 11, 12, 13, 14, 15, 16, 38, 40, 58, 59, 60, 61, 62, 70, 73, 82, 97, 101, 102, 103, 104, 105, 106, 107, 108, 109, 110, 111, 113, 142];
const SAYS_NODDING: [i32; 4] = [39, 45, 112, 113];
const SAYS_GUARD: [i32; 6] = [38, 40, 109, 110, 111, 114];
const SAYS_STARED: [i32; 4] = [97, 98, 99, 100];
const SAYS_DICE: [i32; 1] = [17];
/// When a round is over: he has won, he has lost. (The one on a tie, 22, falls in the middle of it: the mod reads it off the dice.)
const SAYS_MINE: [i32; 2] = [18, 19];
const SAYS_CROOKED: [i32; 2] = [20, 21];
/// So long after the dice lie he still has a word on it: not when he has just paid with a secret.
const DICE_FRESH: f64 = 5.5;
const SAYS_DOZING: [i32; 3] = [55, 56, 57];
const SAYS_EATING: [i32; 2] = [79, 104];
const SAYS_SHINING: i32 = 60;
const SAYS_PLAN: [i32; 2] = [61, 102];
const SAYS_MARCH: i32 = 41;
const SAYS_WHAT_LAMP: i32 = 42;
const SAYS_HAVE_IT: i32 = 43;
const SAYS_HE_BEGAN: i32 = 44;
const SAYS_KNEEL: i32 = 23;
/// The titles as whole sentences: this and the title's number.
const SAYS_RISE: i32 = 300;
const SAYS_NOBLE: [i32; 2] = [25, 26];
const SAYS_OFFENDED: [i32; 2] = [27, 29];
const SAYS_TITLE_BACK: i32 = 28;
const SAYS_FORGIVEN: i32 = 30;
const SAYS_YOU_AGAIN: i32 = 31;
const SAYS_TWO: i32 = 140;
const SAYS_BYE: [i32; 5] = [62, 122, 123, 124, 125];
const SAYS_FINE: i32 = 143;
/// The fifteen that were there before him, as `mouse` numbers them: crowns, the lump, secrets.
const SAYS_CROWNS: i32 = 201;
const SAYS_OF_OLD: [i32; 12] = [1, 2, 8, 38, 9, 10, 58, 11, 12, 39, 59, 62];

/// What the mine says has happened (`Work::events`) -> what he may remark on it. The words of the slate and the block are
/// H's, those of the ways out G's: whoever tells one of these is heard, nothing else is needed.
fn king_remarks(kind: &str, row: u32) -> &'static [i32] {
    match kind {
        "collapse" => &[63, 64],
        "together" => &[64],
        "charged" => &[13],
        "lever" => &[65],
        "tip" => &[67, 68, 69],
        "stop" => &[66],
        "found" => &[70, 71],
        "shelf" if row % 2 == 0 => &[72, 73],
        "shelf" => &[72, 74],
        "heart" => &[75, 76],
        "dark" => &[77, 78],
        "visit" => &[80, 82, 7],
        "through" => &[81],
        "leave" => &[83, 84],
        "chalk" | "drawn" => &[91, 92],
        "wiped" => &[93],
        "wedgeset" | "block" => &[94, 96],
        "dzing" => &[95],
        "blockfall" => &[64, 96],
        "daylight" => &[115],
        _ => &[],
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize)]
#[serde(rename_all = "snake_case")]
enum KingAct { #[default] Seat, Rise, Walk, Stand, Talk, Knight, Sit, Eat, Nap, Polish, Draw, Sulk, Angle, Innocent, Giveback, March, Bow, Dance, Face, Paw, Trick, Ear, Earmore, Hands, Yawn, Hindfoot, Sneeze, Days, Wave, Box, Squeeze, Ball, Conduct, Loud, Hark, Peep, Bye, Dodge, Pose }
impl KingAct {
    /// How long its end takes when somebody comes in the middle of it (0: it is brought to its end).
    fn ends(self) -> f64 {
        match self {
            KingAct::Eat => 64. / 30.,
            KingAct::Nap => 44. / 30.,
            KingAct::Polish => 146. / 30.,
            KingAct::Draw => 1.,
            KingAct::Conduct => 2.,
            // What somebody plays with him goes on while they are there.
            _ => 0.,
        }
    }
}

/// What he knows of somebody.
#[derive(Serialize, Deserialize, Clone, Debug, Default, PartialEq)]
#[serde(default)]
pub struct KingKnows {
    pub who: String,
    pub times: u16,
    /// The day (since 1970) they were here last.
    pub day: u32,
    /// At dice: how often they beat him and he them; and in a row, above 0 they, below 0 he.
    pub won: u16,
    pub lost: u16,
    pub row: i8,
    pub dug: u32,
    pub finds: u16,
    pub crowns: u8,
    pub hearts: u8,
    pub gave: u8,
    pub drew: bool,
    pub snow: bool,
    pub bowed: bool,
    pub noble: bool,
    /// Their sentence goes on, be they here or away with a lost connection; and which title of his they have for as long as it does.
    pub here: bool,
    pub title: u8,
    pub escapes: u8,
    /// Of the last escape: they took him along, or left without him.
    pub took: bool,
    pub left: bool,
    /// What is new since he last greeted them (the numbers of the lines, at most KING_NEWS), and which he said then.
    pub news: Vec<i32>,
    pub last: i32,
    /// Who was seen last goes last when it gets too many.
    pub seen: u64,
}
const KING_NEWS: usize = 6;
impl KingKnows {
    fn learn(&mut self, line: i32) {
        self.news.retain(|l| *l != line);
        self.news.push(line);
        if self.news.len() > KING_NEWS {
            self.news.remove(0);
        }
    }
    /// All that is true of them, the rarest first. `best`: nobody has dug more. `gone`: days since the last time.
    fn truths(&self, best: bool, gone: u32) -> Vec<i32> {
        [
            (131, self.hearts > 0), (132, self.crowns > 0), (130, self.took), (35, self.left), (133, self.snow), (128, gone >= 14 && self.times > 1),
            (127, self.times == 5), (138, best && self.dug >= 40), (135, self.row <= -3), (139, self.noble), (134, self.drew), (129, self.escapes > 0),
            (36, self.times == 3), (136, self.won == 0 && self.lost >= 3), (34, self.gave > 0), (126, self.times == 2), (137, self.times >= 3 && !self.bowed),
            (37, self.noble), (33, self.row > 0), (32, self.row < 0), (142, self.lost > 0), (31, self.times > 1),
        ].into_iter().filter(|t| t.1).map(|t| t.0).collect()
    }
}
#[derive(Clone, Copy, Debug)]
struct KingStep { act: KingAct, to: usize, whom: i32, line: i32, title: u8, seconds: f64 }
fn king_step(act: KingAct, to: usize, seconds: f64) -> KingStep {
    KingStep { act, to, whom: -1, line: 0, title: 0, seconds }
}

#[derive(Default)]
struct King {
    act: KingAct,
    from: u64,
    /// 0: until something else happens.
    until: u64,
    came: usize,
    at: usize,
    whom: i32,
    line: i32,
    title: u8,
    next: std::collections::VecDeque<KingStep>,
    knows: BTreeMap<String, KingKnows>,
    seen: u64,
    titles: BTreeMap<i32, u8>,
    said: BTreeMap<i32, u64>,
    quiet: u64,
    /// When he last had finished saying something (0: he has not spoken yet).
    spoke: u64,
    /// Up to which of the mine's events he has heard, and what he would like to say to one of them, to whom, since when.
    heard: u32,
    remark: Option<(Vec<i32>, i32, u64)>,
    /// A round of dice is over: whether he lost it, against whom, since when.
    diced: Option<(bool, i32, u64)>,
    /// Whom he has greeted since they came in.
    met: std::collections::BTreeSet<i32>,
    near: u64,
    /// Who stands there, where, since when.
    stares: BTreeMap<i32, ([f32; 2], u64)>,
    kneels: BTreeMap<i32, u64>,
    pesters: BTreeMap<i32, (u64, u8)>,
    sulks: Option<(i32, u64)>,
    prank: u64,
    /// What has happened calls for more than a word: this, because of whom, since when. When he may conduct again, and when
    /// somebody's voice may move him again.
    calls: Option<(KingAct, i32, u64)>,
    orchestra: u64,
    ears: u64,
    /// Who has thrown at him, when last; and till when he looks at no other lump.
    thrown: BTreeMap<i32, u64>,
    ducked: u64,
    /// Since when the camera has been on him, and till when he does not care.
    filmed: Option<u64>,
    vain: u64,
    /// Till when he just sits there and reigns.
    rests: u64,
    /// What he did last when he was alone: not that again so soon.
    lately: std::collections::VecDeque<KingAct>,
    /// Who plays with him, since when; and till when he has no time for them.
    plays: Option<(i32, u64)>,
    business: BTreeMap<i32, u64>,
    /// Who has gone down before him, when; whether they are down now; and which face each last had.
    bows: BTreeMap<i32, (Vec<u64>, bool)>,
    faces: BTreeMap<i32, u8>,
    faced: u64,
    /// Of stone, scissors, paper: theirs, his, and whether he changes it when he has seen theirs.
    hands: [u8; 3],
    /// The Nutcracker's lantern: 0 in his hand, 1 on its way to the king, 2 with him, 3 on its way back; since when.
    lamp: (u8, u64),
}
impl King {
    fn begin(&mut self, tick: u64, s: KingStep) {
        self.came = self.at;
        self.at = s.to;
        (self.act, self.from, self.whom, self.line, self.title) = (s.act, tick, s.whom, s.line, s.title);
        self.until = if s.seconds > 0. { tick + span(s.seconds) } else { 0 };
        if s.line != 0 {
            self.said.insert(s.line, tick);
            self.spoke = self.until.max(tick);
            self.quiet = self.spoke + span(KING_QUIET);
        }
    }
    /// The way there from where the last thing on his list leaves him.
    fn go(&mut self, to: usize) {
        let from = self.next.back().map_or(self.at, |s| s.to);
        if from == to || (from == RISEN && to == BENCH && self.act == KingAct::Seat) {
            return;
        }
        let mut at = from;
        if at == BENCH {
            self.next.push_back(king_step(KingAct::Rise, RISEN, KING_RISES));
            at = RISEN;
        }
        // The bench stands between it and the wall.
        if at == WALL && to == BENCH {
            self.next.push_back(king_step(KingAct::Walk, HALFWAY, king_walks(WALL, HALFWAY)));
            at = HALFWAY;
        }
        self.next.push_back(king_step(KingAct::Walk, to, king_walks(at, to)));
        if to == BENCH {
            self.next.push_back(king_step(KingAct::Sit, BENCH, KING_SITS));
        }
    }
    fn knows(&mut self, name: &str) -> &mut KingKnows {
        self.seen += 1;
        let (seen, key) = (self.seen, kick_key(name));
        if !self.knows.contains_key(&key) && self.knows.len() >= KING_KNOWS {
            if let Some(oldest) = self.knows.iter().min_by_key(|(_, k)| k.seen).map(|(w, _)| w.clone()) {
                self.knows.remove(&oldest);
            }
        }
        let k = self.knows.entry(key.clone()).or_insert_with(|| KingKnows { who: key, ..Default::default() });
        k.seen = seen;
        k
    }
    /// So long (seconds) after his last word.
    fn silent(&self, tick: u64, seconds: f64) -> bool {
        self.spoke == 0 || tick >= self.spoke + span(seconds)
    }
    /// One of these he has not said for ten minutes.
    fn unsaid(&self, tick: u64, lines: &[i32], pick: usize) -> Option<i32> {
        let free: Vec<i32> = lines.iter().copied().filter(|l| self.said.get(l).is_none_or(|t| tick >= t + span(KING_AGAIN))).collect();
        (!free.is_empty()).then(|| free[pick % free.len()])
    }
    /// The next thing he does is to say this, where he is.
    fn say(&mut self, line: i32, whom: i32) {
        self.next.push_front(KingStep { act: KingAct::Talk, to: self.at, whom, line, title: 0, seconds: king_says(line) });
    }
}

/// What he fancies when he is alone, out of a throw of 0 to 99: the longer ones more often, nothing of what he did lately, and
/// now and then nothing at all.
fn king_fancies(throw: usize, lately: &std::collections::VecDeque<KingAct>) -> Option<KingAct> {
    if throw > 94 {
        return None;
    }
    // Seven steps at a time one comes past every one of the 95.
    (0..95).map(|i| match (throw + 7 * i) % 95 {
        0..=5 => KingAct::Yawn,
        6..=11 => KingAct::Hindfoot,
        12..=15 => KingAct::Sneeze,
        16..=20 => KingAct::Days,
        21..=25 => KingAct::Wave,
        26..=30 => KingAct::Ball,
        31..=35 => KingAct::Squeeze,
        36..=39 => KingAct::Box,
        40..=52 => KingAct::Eat,
        53..=65 => KingAct::Polish,
        66..=80 => KingAct::Draw,
        _ => KingAct::Nap,
    }).find(|a| !lately.contains(a))
}

/// How long a line is at most, in either language, and a breath after it.
fn king_says(line: i32) -> f64 {
    static LONG: std::sync::OnceLock<BTreeMap<String, f64>> = std::sync::OnceLock::new();
    let long = LONG.get_or_init(|| serde_json::from_str(include_str!("../data/king_lines.json")).expect("invalid king_lines"));
    long.get(&line.to_string()).copied().unwrap_or(4.) + 0.5
}
fn king_today() -> u32 {
    std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| (d.as_secs() / 86_400) as u32)
}

/// How many steps he takes from one place to another: as KingWalk in the mod.
fn king_steps(a: [f32; 3], b: [f32; 3], step: f32) -> u32 {
    let off = |from: f32, to: f32| { let d = (to - from) % 360.; if d > 180. { d - 360. } else if d < -180. { d + 360. } else { d } };
    let (dx, dz) = (b[0] - a[0], b[1] - a[1]);
    let (straight, far) = (dx.atan2(dz).to_degrees(), dx.hypot(dz));
    let goes = far > 0.05;
    let along0 = if goes { straight + off(straight, a[2]).clamp(-48., 48.) } else { a[2] };
    let along1 = if goes { straight + off(straight, b[2]).clamp(-48., 48.) } else { along0 };
    let turns = |from: f32, to: f32| (off(from, to).abs() / 38. - 0.05).ceil().max(0.) as u32;
    if !goes {
        return turns(a[2], along0) + turns(along0, b[2]);
    }
    let pull = far * 0.42;
    let (d0, d1) = ([along0.to_radians().sin(), along0.to_radians().cos()], [along1.to_radians().sin(), along1.to_radians().cos()]);
    let bow = |t: f32| {
        let r = 1. - t;
        std::array::from_fn::<f32, 2, _>(|i| a[i] * r * r * r + (a[i] + d0[i] * pull) * 3. * r * r * t + (b[i] - d1[i] * pull) * 3. * r * t * t + b[i] * t * t * t)
    };
    let length: f32 = (1..=64).map(|i| { let (p, q) = (bow((i - 1) as f32 / 64.), bow(i as f32 / 64.)); (q[0] - p[0]).hypot(q[1] - p[1]) }).sum();
    turns(a[2], along0) + ((length / step + 0.9).round() as u32).max(2) + turns(along1, b[2])
}
fn king_walks(from: usize, to: usize) -> f64 {
    king_steps(KING_PLACES[from], KING_PLACES[to], KING_WALKS.0) as f64 * KING_WALKS.1
}
fn king_marches(from: usize, to: usize) -> f64 {
    king_steps(KING_PLACES[from], KING_PLACES[to], KING_MARCHES.0) as f64 * KING_MARCHES.1
}

impl Room {
    /// The first one shut in: he sits on his bench as on a throne.
    fn king_wakes(&mut self) {
        let (tick, serial, k) = (self.tick, self.jail.work.serial, &mut self.jail.king);
        *k = King { knows: std::mem::take(&mut k.knows), seen: k.seen, said: std::mem::take(&mut k.said), from: tick, whom: -1, quiet: tick + span(12.), prank: tick + span(90.), orchestra: tick + span(60.), heard: serial, lamp: (0, 0), ..Default::default() };
    }
    /// The mine has a use for him: a sign, the pipes, dice, the lump he stole, applause. What he teases or dozes for no reason but
    /// his own is none: that gives way to whoever wants something of him.
    fn king_busy(&self) -> bool {
        let w = &self.jail.work;
        w.dice.is_some() || w.mouse.state != Mouse::Sit && self.tick < w.mouse.until && !(w.mouse.from == w.whim && matches!(w.mouse.state, Mouse::Tease | Mouse::Sleep))
    }
    /// Nothing goes on that a prank would spoil: no dice, nothing that happens in the mine, and no escape (there the guard's nods are
    /// a matter of its own, and the king has his sign to give).
    fn king_idle(&self) -> bool {
        self.jail.work.dice.is_none() && self.jail.work.event.what == Happening::Nothing && !self.jail.escape.allowed
    }
    /// An escape is allowed: he stays at his bars, where he can be asked for the way and is seen to show it.
    fn king_watches(&self) -> bool {
        self.jail.escape.allowed && !self.jail.escape.used
    }
    /// He stands at his bars and can show something: sitting on his bench or on his way he would point past it.
    fn king_shows(&self) -> bool {
        let k = &self.jail.king;
        k.at == BARS && !matches!(k.act, KingAct::Walk | KingAct::Rise | KingAct::Sit | KingAct::March)
    }
    /// He is due for a prank and has nothing better to do: if only the Nutcracker sat by his stove and nodded. (work_guard: he goes
    /// there now and then anyway.)
    fn king_schemes(&self) -> bool {
        let (tick, k) = (self.tick, &self.jail.king);
        tick >= k.prank && k.lamp.0 == 0 && k.next.is_empty() && matches!(k.act, KingAct::Seat | KingAct::Stand) && k.sulks.is_none() && self.king_idle() && tick + span(35.) < self.jail.work.tune.again
    }
    /// The last one is out: he leaves off what he was at, where he is (a host may still be looking in), and the lantern is home.
    fn king_alone(&mut self) {
        let (tick, k) = (self.tick, &mut self.jail.king);
        (k.lamp, k.calls, k.remark, k.diced, k.whom) = ((0, tick), None, None, None, -1);
        k.next.clear();
        let (rest, to) = (if k.at == BENCH { KingAct::Seat } else { KingAct::Stand }, k.at);
        if k.act != rest {
            k.begin(tick, king_step(rest, to, 0.));
            k.came = to;
        }
    }
    /// He learns something about somebody who is here.
    fn king_learns(&mut self, who: i32, learn: impl FnOnce(&mut KingKnows)) {
        if let Some(name) = self.players.get(&who).map(|p| p.name.clone()) {
            learn(self.jail.king.knows(&name));
        }
    }
    fn king_meets(&mut self, who: i32) {
        self.jail.king.met.remove(&who);
        let mut goes_on = None;
        self.king_learns(who, |k| if k.here { goes_on = Some(k.title); } else { (k.here, k.title, k.times) = (true, 0, k.times.saturating_add(1)); });
        // Back after a lost connection, a restart, or a try at the stone: that is no second time, nobody is greeted anew, and who was
        // a baron is one again.
        if let Some(title) = goes_on {
            self.jail.king.met.insert(who);
            if title > 0 { self.jail.king.titles.insert(who, title); }
            self.revision += 1;
        }
    }
    /// A sentence has come to its end, or a host begins a new one: the next time is another time, and the title was for this one.
    fn king_done(&mut self, who: i32) {
        self.king_learns(who, |k| (k.here, k.title) = (false, 0));
    }
    /// Gone from the room altogether (nobody has their number any more, only the name is known): since today.
    fn king_left(&mut self, name: &str) {
        self.jail.king.knows(name).day = king_today();
    }
    /// They are out, or gone: a title of his is worth something only in here.
    fn king_forgets(&mut self, who: i32) {
        self.king_learns(who, |k| k.day = king_today());
        let k = &mut self.jail.king;
        k.titles.remove(&who);
        k.met.remove(&who);
        k.kneels.remove(&who);
        k.pesters.remove(&who);
        k.stares.remove(&who);
        k.thrown.remove(&who);
        k.business.remove(&who);
        k.plays = k.plays.filter(|p| p.0 != who);
        if k.sulks.is_some_and(|s| s.0 == who) {
            k.sulks = None;
        }
    }
    fn king_diced(&mut self, who: i32, won: bool) {
        self.jail.king.diced = Some((won, who, self.tick));
        self.king_learns(who, |k| {
            if won { k.won = k.won.saturating_add(1); k.row = k.row.max(0).saturating_add(1); } else { k.lost = k.lost.saturating_add(1); k.row = k.row.min(0).saturating_sub(1); }
            k.learn(if won { 33 } else if k.row <= -3 { 135 } else { 32 });
        });
    }
    /// Out by one of the ways, and away. `along`: they had him with them.
    fn king_escaped(&mut self, who: i32, along: bool) {
        self.king_learns(who, |k| {
            (k.escapes, k.took, k.left) = (k.escapes.saturating_add(1), along, !along);
            k.learn(if along { 130 } else { 35 });
        });
    }
    /// Something to eat held out to him while one speaks to him: he takes it, and will know it. It buys nothing.
    fn king_given(&mut self, who: i32) -> bool {
        let Some(p) = self.players.get(&who) else { return false };
        let Some(lump) = p.grab.as_ref().and_then(|g| self.treat_of(g.prop)) else { return false };
        self.coal_home(lump);
        self.king_learns(who, |k| { k.gave = k.gave.saturating_add(1); k.learn(34); });
        self.jail.work.tell(self.tick, "fed", Vector::from_array(prison_plan().mouse), who);
        true
    }
    /// The key for talking to him. True: that was all (he took what was held out to him, or he does not answer).
    fn king_heard(&mut self, who: i32) -> Result<bool> {
        let (centre, home, p) = (self.map.point(PRISON_AT), prison_plan().mouse, self.players.get(&who).ok_or("not_joined")?);
        let eye = self.eye(p) - centre;
        if (home[0] - eye.x).hypot(home[2] - eye.z) > 2.6 || self.jail.work.did.get(&who).is_some_and(|t| self.tick < t + span(0.8)) || matches!(self.jail.work.event.what, Happening::Thief(_)) {
            return Ok(false);
        }
        if self.king_given(who) || !self.king_asked(who) {
            self.jail.work.did.insert(who, self.tick);
            self.revision += 1;
            return Ok(true);
        }
        // Older mods get one of the twelve they know (`mouse`), as before; whoever sees him alive hears this.
        let busy = self.king_busy();
        if !busy && self.jail.king.next.is_empty() && matches!(self.jail.king.act, KingAct::Seat | KingAct::Stand) {
            if let Some(line) = self.king_answer(who) {
                let (tick, k) = (self.tick, &mut self.jail.king);
                k.met.insert(who);
                k.begin(tick, KingStep { act: KingAct::Talk, to: k.at, whom: who, line, title: 0, seconds: king_says(line) });
            }
        }
        Ok(false)
    }
    /// To a question: now and then what he knows of them, else something he has not said for long, and if there is nothing the
    /// oldest of it once more.
    fn king_answer(&mut self, who: i32) -> Option<i32> {
        if self.jail.work.random(100) < 35 {
            if let Some(line) = self.king_greeting(who, false) {
                return Some(line);
            }
        }
        let pick = self.jail.work.random(97);
        let k = &self.jail.king;
        k.unsaid(self.tick, &SAYS_ASKED, pick).or_else(|| SAYS_ASKED.iter().copied().min_by_key(|l| k.said.get(l).copied().unwrap_or(0)))
    }
    /// Spoken to. False: he does not answer (he is offended, or has just become so).
    fn king_asked(&mut self, who: i32) -> bool {
        let pick = self.jail.work.random(97);
        let (tick, k) = (self.tick, &mut self.jail.king);
        if k.sulks.is_some_and(|s| s.0 == who && tick < s.1) {
            return false;
        }
        let (since, times) = k.pesters.entry(who).or_insert((tick, 0));
        if tick > *since + span(PESTERED) {
            (*since, *times) = (tick, 0);
        }
        *times += 1;
        if *times < PESTERS {
            return true;
        }
        k.pesters.remove(&who);
        if k.at == BARS && matches!(k.act, KingAct::Stand | KingAct::Talk) {
            k.until = tick.max(1);
        }
        self.king_offended(who, pick);
        false
    }
    /// He turns his back on them, and a title is gone. What he is at just now comes to its end first.
    fn king_offended(&mut self, who: i32, pick: usize) {
        let (tick, k) = (self.tick, &mut self.jail.king);
        k.sulks = Some((who, tick + span(KING_SULKS)));
        let had = k.titles.remove(&who).is_some();
        let line = if had { SAYS_TITLE_BACK } else { SAYS_OFFENDED[pick % 2] };
        if k.at == BARS && matches!(k.act, KingAct::Stand | KingAct::Talk | KingAct::Dodge) {
            k.next.clear();
            k.say(line, who);
            k.next.push_back(king_step(KingAct::Walk, TURNED, king_walks(BARS, TURNED)));
            k.next.push_back(king_step(KingAct::Sulk, TURNED, KING_SULKS - 8.));
            k.next.push_back(king_step(KingAct::Walk, BARS, king_walks(TURNED, BARS)));
        }
        if had { self.king_learns(who, |k| k.title = 0); }
        self.revision += 1;
    }
    /// Whether the picture on the stage's screen is of him just now.
    fn king_in_view(&self) -> bool {
        let Some(p) = self.players.get(&self.broadcast) else { return false };
        let ([x, z, _], centre) = (KING_PLACES[self.jail.king.at], self.map.point(PRISON_AT));
        let to = Vector::new(x, prison_plan().mouse[1] + 0.4, z) - (self.eye(p) - centre);
        let yaw = p.input.as_ref().map_or(0., |i| i.yaw).to_radians();
        let flat = to.x.hypot(to.z);
        (0.8..6.5).contains(&flat) && to.y.abs() < flat && yaw.sin() * to.x + yaw.cos() * to.z > 0.95 * flat
    }
    /// A lump on its way to his grate, there within the next moment: down he goes, whatever he is saying.
    fn king_ducks(&mut self) {
        let (tick, k) = (self.tick, &self.jail.king);
        if tick < k.ducked || k.at != BARS || !matches!(k.act, KingAct::Stand | KingAct::Talk) {
            return;
        }
        let (centre, z) = (self.map.point(PRISON_AT), KING_PLACES[BARS][1]);
        let who = self.jail.work.flew.iter().find_map(|(lump, v)| {
            let (l, at) = (&self.snow.lumps[*lump], self.physics.bodies[self.snow_body(*lump)].translation() - centre);
            let t = (5.2 - l.radius - at.x) / v.x.max(0.01);
            let (y, side) = (at.y + v.y * t - 4.9 * t * t, at.z + v.z * t - z);
            (v.x > 2.2 && (0. ..=DODGE_LEAD).contains(&t) && (0.6..1.75).contains(&y) && side.abs() < 0.5).then_some(l.holder)
        });
        let Some(who) = who else { return };
        let pick = self.jail.work.random(97);
        let k = &mut self.jail.king;
        k.ducked = tick + span(KING_DODGES + 1.);
        k.next.clear();
        k.begin(tick, KingStep { whom: who.max(0), ..king_step(KingAct::Dodge, BARS, KING_DODGES) });
        self.revision += 1;
        if who > 0 && self.jail.king.thrown.insert(who, tick).is_some_and(|t| tick < t + span(THROWN_AGAIN)) {
            self.king_offended(who, pick);
        }
    }
    /// Something to do with him, through the bars. Everybody sees it; one at a time, and nobody for ever.
    fn king_plays(&mut self, who: i32, what: JailWork) -> Result<()> {
        if let JailWork::Voice { loud } = what {
            return self.king_hears(who, loud);
        }
        let tick = self.tick;
        let near = self.king_company().iter().any(|n| n.0 == who);
        let busy = self.king_busy();
        let (luck, his) = (self.jail.work.random(100), self.jail.work.random(3) as u8);
        // Knocking his tune he has heard it: the paw, or the hand, comes when he is through (an ear nobody holds by then does not).
        let m = &self.jail.work.mouse;
        let after = busy && self.jail.work.dice.is_none() && m.state == Mouse::Knock && m.until <= tick + span(KING_HEARS) && matches!(what, JailWork::Paw | JailWork::Hand { .. });
        let k = &mut self.jail.king;
        if let JailWork::Ear { on: false } = what {
            if k.act == KingAct::Ear && k.whom == who && k.title == 0 {
                let held = (tick - k.from) as f64 / span(1.) as f64;
                (k.title, k.until) = (1, tick + span(EAR_ENDS));
                if held < EAR_LEAST {
                    k.until = tick.max(1);
                    k.next.push_front(KingStep { whom: who, ..king_step(KingAct::Earmore, BARS, EAR_MORE) });
                }
                self.revision += 1;
            }
            return Ok(());
        }
        if !near {
            return Err("out_of_reach".into());
        }
        if busy && !after || k.at != BARS || !matches!(k.act, KingAct::Stand | KingAct::Talk | KingAct::Earmore) || !k.next.is_empty() || k.sulks.is_some_and(|s| s.0 == who) {
            return Err("mouse_busy".into());
        }
        if k.business.get(&who).is_some_and(|t| tick < *t) || k.plays.is_some_and(|p| p.0 != who && tick < p.1 + span(3.)) {
            return Err("mouse_busy".into());
        }
        if k.plays.is_none_or(|p| p.0 != who) {
            k.plays = Some((who, tick));
        }
        if k.plays.is_some_and(|p| tick > p.1 + span(KING_PLAYS)) {
            k.plays = None;
            k.business.insert(who, tick + span(KING_BUSINESS));
        }
        k.met.insert(who);
        let step = match what {
            JailWork::Paw if luck < 17 => king_step(KingAct::Trick, BARS, KING_TRICK),
            JailWork::Paw => king_step(KingAct::Paw, BARS, KING_PAW),
            JailWork::Ear { .. } => king_step(KingAct::Ear, BARS, EAR_MOST),
            JailWork::Hand { hand } if hand < 3 => {
                // About one round in eight he looks first, where everybody can see it.
                let cheats = luck < 12;
                k.hands = [hand, his, if cheats && (3 + his - hand) % 3 != 2 { (hand + 2) % 3 } else { his }];
                king_step(KingAct::Hands, BARS, KING_HANDS)
            }
            _ => return Err("invalid_hand".into()),
        };
        if after {
            k.next.push_back(KingStep { whom: who, ..step });
        } else {
            k.begin(tick, KingStep { whom: who, ..step });
        }
        self.revision += 1;
        Ok(())
    }
    /// Somebody at his bars shouts, or speaks very softly: how loud it was is reckoned in their own game, and only that is told.
    fn king_hears(&mut self, who: i32, loud: bool) -> Result<()> {
        let tick = self.tick;
        let near = self.king_company().iter().any(|n| n.0 == who);
        let busy = self.king_busy();
        let k = &mut self.jail.king;
        let (act, whole, ends) = if loud { (KingAct::Loud, KING_LOUD, LOUD_ENDS) } else { (KingAct::Hark, KING_HARKS, HARK_ENDS) };
        if !near || busy || k.at != BARS || k.sulks.is_some_and(|s| s.0 == who) {
            return Ok(());
        }
        if k.act == act && k.until > 0 {
            // It goes on; and once he has let go it does not begin anew.
            let till = tick + span(ends + 0.6);
            if k.until > tick + span(ends) && k.until < till && tick < k.from + span(12.) {
                k.until = till;
                self.revision += 1;
            }
            return Ok(());
        }
        // A shout breaks into what he is saying; a whisper waits until he is still.
        if tick < k.ears || !k.next.is_empty() || !(k.act == KingAct::Stand || loud && k.act == KingAct::Talk) {
            return Ok(());
        }
        k.ears = tick + span(whole + KING_EARS);
        k.begin(tick, KingStep { whom: who, ..king_step(act, BARS, whole) });
        self.revision += 1;
        Ok(())
    }
    /// Who bows is nodded to, who bows in time is danced with; and a face is answered with a face.
    fn king_mirrors(&mut self, near: &[(i32, [f32; 2])]) {
        let tick = self.tick;
        let seen: Vec<(i32, bool, u8)> = near.iter().filter_map(|(a, _)| self.players.get(a).map(|p| (*a, p.crouched, king_face(p.expressions)))).collect();
        let k = &mut self.jail.king;
        k.bows.retain(|a, _| near.iter().any(|n| n.0 == *a));
        k.faces.retain(|a, _| near.iter().any(|n| n.0 == *a));
        let free = k.at == BARS && k.next.is_empty() && matches!(k.act, KingAct::Stand) && k.sulks.is_none();
        for (who, down, face) in seen {
            let b = k.bows.entry(who).or_default();
            if down && !b.1 {
                let in_time = b.0.last().is_none_or(|t| (span(BOW_BEAT[0])..=span(BOW_BEAT[1])).contains(&(tick - t)));
                if !in_time { b.0.clear(); }
                b.0.push(tick);
                if b.0.len() > 8 { b.0.remove(0); }
            }
            // Up again after a short bow: he has seen it.
            let rose = !down && b.1 && b.0.last().is_some_and(|t| tick < t + span(BOW_BEAT[1]));
            b.1 = down;
            let (count, beat) = (b.0.len(), if b.0.len() > 1 { (b.0[b.0.len() - 1] - b.0[0]) as f64 / (b.0.len() - 1) as f64 / span(1.) as f64 } else { 0. });
            if k.act == KingAct::Dance && k.whom == who {
                // As long as they go on he goes on, on their beat.
                if down && k.until < tick + span(2.2 * beat) { k.until = tick + span(2.2 * beat); self.revision += 1; }
                continue;
            }
            let had = k.faces.insert(who, face).unwrap_or(0);
            if !free { continue; }
            if rose && count >= BOWS_DANCE {
                // `line` carries the beat, in hundredths of a second.
                k.begin(tick, KingStep { act: KingAct::Dance, to: BARS, whom: who, line: 0, title: (if beat > BOW_SLOW { beat / 2. } else { beat } * 100.).round().clamp(35., 130.) as u8, seconds: 2.4 * beat });
                self.revision += 1;
                return;
            }
            if rose && count == 1 {
                k.begin(tick, KingStep { whom: who, ..king_step(KingAct::Bow, BARS, KING_BOWS) });
                self.king_learns(who, |k| k.bowed = true);
                self.revision += 1;
                return;
            }
            if face != 0 && face != had && tick >= k.faced {
                k.faced = tick + span(6.);
                k.begin(tick, KingStep { whom: who, title: face, ..king_step(KingAct::Face, BARS, KING_FACE) });
                self.revision += 1;
                return;
            }
        }
    }
    /// Who stands at his bars, the nearest first.
    fn king_company(&self) -> Vec<(i32, [f32; 2])> {
        let centre = self.map.point(PRISON_AT);
        let mut near: Vec<(f32, i32, [f32; 2])> = self.jail.inside.keys().filter_map(|a| {
            let at = self.physics.bodies[self.players.get(a)?.body].translation() - centre;
            let far = (at.x - 5.2).hypot(at.z - KING_PLACES[BARS][1]);
            (far < KING_NEAR && at.x < 5.4).then_some((far, *a, [at.x, at.z]))
        }).collect();
        near.sort_by(|a, b| a.0.total_cmp(&b.0));
        near.into_iter().map(|n| (n.1, n.2)).collect()
    }
    fn king_kneeling(&self, who: i32) -> bool {
        let Some(p) = self.players.get(&who) else { return false };
        let at = self.physics.bodies[p.body].translation() - self.map.point(PRISON_AT);
        let yaw = p.input.as_ref().map_or(0., |i| i.yaw).to_radians();
        let to = [5.4 - at.x, KING_PLACES[BARS][1] - at.z];
        p.crouched && (at.x - 5.2).hypot(at.z - KING_PLACES[BARS][1]) < KNEEL_REACH && yaw.sin() * to[0] + yaw.cos() * to[1] > 0.8 * to[0].hypot(to[1])
    }
    /// What he says to somebody he has not greeted yet. What is new he tells most likely, what is old seldom, or it would be no
    /// surprise; and never twice running the same kind.
    fn king_greeting(&mut self, who: i32, others: bool) -> Option<i32> {
        let (tick, name) = (self.tick, self.players.get(&who)?.name.clone());
        let (pick, luck) = (self.jail.work.random(97), self.jail.work.random(100));
        let k = &mut self.jail.king;
        let most = k.knows.values().map(|m| m.dug).max().unwrap_or(0);
        let m = k.knows(&name).clone();
        let truths = m.truths(m.dug == most, if m.day == 0 { 0 } else { king_today().saturating_sub(m.day) });
        let may = |l: &i32| *l != m.last && k.unsaid(tick, &[*l], 0).is_some();
        let news = truths.iter().copied().find(|l| m.news.contains(l) && may(l));
        let known = if luck < 75 && news.is_some() { news } else if luck % 10 < 4 { truths.iter().copied().find(may) } else { None };
        let line = known
            .or_else(|| (others && m.times > 1 && luck % 7 == 0).then_some(SAYS_TWO).filter(may))
            .or_else(|| if m.times == 1 && luck % 2 == 0 { k.unsaid(tick, &SAYS_ROBE, pick) } else { None })
            .or_else(|| k.unsaid(tick, if m.times == 1 { &SAYS_HELLO } else { &SAYS_HELLO[..6] }, pick));
        let k = k.knows(&name);
        if let Some(line) = line {
            k.last = line;
            k.news.retain(|l| *l != line);
        }
        line
    }
    /// He hears what goes on in the mine: some of it he will remember, on some of it he has a word to say.
    fn king_listens(&mut self) {
        let (tick, heard) = (self.tick, self.jail.king.heard);
        let fresh: Vec<(u32, &'static str, i32, u32)> = self.jail.work.events.iter().filter(|e| e.0 > heard).map(|e| (e.0, e.2, e.4, e.5)).collect();
        for (serial, kind, who, row) in fresh {
            self.jail.king.heard = serial;
            match kind {
                "lump" | "nut" | "find" => self.king_learns(who, |k| { k.dug += 1; if k.dug == 40 { k.learn(138); } }),
                "found" => self.king_learns(who, |k| k.finds = k.finds.saturating_add(1)),
                "shelf" if row >= THINGS as u32 => self.king_learns(who, |k| { k.crowns = k.crowns.saturating_add(1); k.learn(132); }),
                "heart" => for a in self.jail.inside.keys().copied().collect::<Vec<_>>() {
                    self.king_learns(a, |k| { k.hearts = k.hearts.saturating_add(1); k.learn(131); });
                },
                "drawn" => self.king_learns(who, |k| { k.drew = true; k.learn(134); }),
                "snowball" => self.king_learns(who, |k| { k.snow = true; k.learn(133); }),
                _ => {}
            }
            // The dark, somebody who goes, many picks in one time: he does not only talk about it.
            let does = match kind {
                "dark" => Some(KingAct::Peep),
                "bell" | "leave" => Some(KingAct::Bye),
                "together" if tick >= self.jail.king.orchestra => Some(KingAct::Conduct),
                _ => None,
            };
            if let Some(act) = does {
                self.jail.king.calls = Some((act, who, tick));
            }
            let lines: Vec<i32> = match kind {
                "bell" => if self.jail.work.random(3) == 0 { vec![SAYS_FINE] } else { SAYS_BYE.to_vec() },
                "in" if self.jail.inside.len() >= 5 => SAYS_CROWD.to_vec(),
                _ => king_remarks(kind, row).to_vec(),
            };
            // The latest thing counts, but nothing pushes a farewell aside.
            if !lines.is_empty() && !(self.jail.king.remark.as_ref().is_some_and(|r| r.0.contains(&SAYS_BYE[0])) && kind != "bell") {
                self.jail.king.remark = Some((lines, who, tick));
            }
        }
    }
    /// His pranks need the Nutcracker, who only does what he always does: his nod is made to last, then he wakes, looks, stamps.
    fn king_pranks(&mut self) {
        let tick = self.tick;
        let (k, w) = (&mut self.jail.king, &mut self.jail.work);
        let into = (tick - k.from.min(tick)) as f64 / span(1.) as f64;
        let was = k.lamp.0;
        match k.act {
            KingAct::Angle => {
                if k.lamp.0 < 2 && w.guard.state == Guard::Nod {
                    w.guard.until = w.guard.until.max(tick + span(1.));
                }
                if k.lamp.0 == 0 && into >= LAMP_BITES { k.lamp = (1, tick); }
                if k.lamp.0 == 1 && into >= LAMP_LANDS { k.lamp = (2, tick); }
            }
            KingAct::Innocent if k.lamp.0 == 2 => {
                // He wakes, looks at his empty hand and over here, and stamps.
                if w.guard.state == Guard::Nod && into > 0.8 { w.guard_do(tick, Guard::Wake, 0); w.guard.next = None; }
                else if w.guard.state != Guard::Wake && w.guard.state != Guard::Stamp && w.guard.state != Guard::Nod && into > 1.5 && tick >= w.guard.until.min(tick) && k.title == 0 { w.guard_do(tick, Guard::Stamp, 0); k.title = 1; }
            }
            KingAct::Giveback if k.lamp.0 == 2 && into >= LAMP_GOES => k.lamp = (3, tick),
            _ => {}
        }
        if k.lamp.0 == 3 && tick >= k.lamp.1 + span(LAMP_FLIES) { k.lamp = (0, tick); }
        if was != k.lamp.0 { self.revision += 1; }
    }
    fn king_live(&mut self) {
        let tick = self.tick;
        // At something of his own, or with somebody: the whim is over, for every mod's eyes.
        let (k, w) = (&self.jail.king, &mut self.jail.work);
        if !matches!(k.act, KingAct::Seat | KingAct::Stand) && w.mouse.from == w.whim && matches!(w.mouse.state, Mouse::Tease | Mouse::Sleep) && tick < w.mouse.until {
            w.mouse = MouseNow { state: Mouse::Sit, from: tick, until: tick + span(3.), arg: 0 };
            self.revision += 1;
        }
        self.king_listens();
        self.king_pranks();
        self.king_ducks();
        let seen = self.king_in_view();
        self.jail.king.filmed = seen.then(|| self.jail.king.filmed.unwrap_or(tick));
        let near = self.king_company();
        let company: Vec<i32> = near.iter().map(|n| n.0).collect();
        let (busy, watches) = (self.king_busy(), self.king_watches());
        let kneeling: Vec<i32> = company.iter().copied().filter(|a| self.king_kneeling(*a)).collect();
        let k = &mut self.jail.king;
        if !company.is_empty() {
            k.near = tick;
        }
        k.kneels.retain(|a, _| kneeling.contains(a));
        for a in &kneeling {
            k.kneels.entry(*a).or_insert(tick);
        }
        k.stares.retain(|a, _| company.contains(a));
        for (a, at) in &near {
            let s = k.stares.entry(*a).or_insert((*at, tick));
            if (s.0[0] - at[0]).hypot(s.0[1] - at[1]) > 0.35 {
                *s = (*at, tick);
            }
        }
        if !busy {
            self.king_mirrors(&near);
        }
        let k = &mut self.jail.king;
        // A knight is one from the touch of the spoon on.
        if k.act == KingAct::Knight && k.title > 0 && tick >= k.from + span(KING_KNIGHTS * 0.5) && k.whom > 0 && self.jail.inside.contains_key(&k.whom) && !k.titles.contains_key(&k.whom) {
            let (who, title) = (k.whom, k.title);
            k.titles.insert(who, title);
            self.king_learns(who, |k| (k.noble, k.bowed, k.title) = (true, true, title));
            self.revision += 1;
            return;
        }
        // Somebody has come, or the mine wants him soon: what he is at he ends, but he ends it.
        let ends = k.act.ends();
        let soon = tick + span(15.) >= self.jail.work.tune.again || watches;
        if ends > 0. && (soon || !company.is_empty() && k.act != KingAct::Conduct) && k.until > tick + span(ends + 0.2) && tick > k.from + span(1.) {
            k.until = tick + span(ends);
            k.next.clear();
            self.revision += 1;
        }
        // Offended he sees over his shoulder that somebody is on their knees.
        if k.act == KingAct::Sulk && k.sulks.is_some_and(|s| k.kneels.get(&s.0).is_some_and(|t| tick >= t + span(KNEELS))) {
            k.until = tick;
        }
        if k.until > 0 && tick < k.until {
            return;
        }
        // On his way to amuse himself, or back from it: whoever stands at his bars does not wait until he has sat down again.
        if (soon || !company.is_empty()) && k.at != BENCH && k.next.front().is_some_and(|s| s.act == KingAct::Walk) && k.next.back().is_some_and(|s| s.act == KingAct::Sit) {
            k.next.clear();
        }
        // Somebody bows to him in time: he does not begin to talk in the middle of it, or he would miss his dance.
        let bowing = self.jail.king.bows.values().any(|b| b.0.len() >= 2 && b.0.last().is_some_and(|t| tick < t + span(BOW_BEAT[1])));
        if self.jail.king.next.is_empty() && !busy && !bowing {
            self.king_decides(&company, &kneeling);
        }
        let k = &mut self.jail.king;
        // Words wait until what the mine needs of him is done; his feet do not.
        let step = if k.next.front().is_some_and(|s| busy && !matches!(s.act, KingAct::Rise | KingAct::Walk | KingAct::Sit)) { None } else { k.next.pop_front() };
        let rest = if k.at == BENCH { KingAct::Seat } else { KingAct::Stand };
        match step {
            Some(s) => k.begin(tick, s),
            None if k.act != rest => {
                let (to, whom) = (k.at, if company.is_empty() { -1 } else { 0 });
                k.begin(tick, KingStep { whom, ..king_step(rest, to, 0.) });
                k.came = to;
            }
            None if (k.whom < 0) != company.is_empty() => k.whom = if company.is_empty() { -1 } else { 0 },
            None => return,
        }
        self.revision += 1;
    }
    /// He has nothing to do: what next?
    fn king_decides(&mut self, company: &[i32], kneeling: &[i32]) {
        let tick = self.tick;
        let (pick, luck) = (self.jail.work.random(97), self.jail.work.random(100));
        let soon = tick + span(15.) >= self.jail.work.tune.again || self.king_watches();
        let (guard, leaves) = (self.jail.work.guard.state, self.jail.work.guard.to[0] < self.jail.work.guard.at[0] - 2.);
        let idle = self.king_idle();
        let k = &mut self.jail.king;
        // They have just played: an answer to them, so it does not wait like his remarks.
        if let Some((won, who, since)) = k.diced.take() {
            if tick <= since + span(DICE_FRESH) && k.at == BARS {
                if let Some(line) = k.unsaid(tick, if won { &SAYS_CROOKED } else { &SAYS_MINE }, pick) {
                    return k.say(line, who);
                }
            }
        }
        // Something has happened that moves him: done from the bars, where everybody sees it.
        if let Some((act, who, since)) = k.calls {
            if tick > since + span(KING_FRESH) || !matches!(k.at, BARS | GAP) && act != KingAct::Conduct {
                k.calls = None;
            } else {
                k.calls = None;
                match act {
                    KingAct::Conduct if soon => {}
                    KingAct::Conduct => {
                        k.orchestra = tick + span(KING_ORCHESTRA);
                        k.go(BARS);
                        k.next.push_back(king_step(KingAct::Conduct, BARS, KING_CONDUCTS));
                        return;
                    }
                    KingAct::Bye => {
                        // Waved after with a word, if he has one left.
                        let line = k.remark.take().filter(|_| k.silent(tick, KING_BREATH)).and_then(|(lines, ..)| k.unsaid(tick, &lines, pick)).unwrap_or(0);
                        let seconds = if line == 0 { KING_WAVES } else { KING_WAVES.max(0.8 + king_says(line)) };
                        k.next.push_back(KingStep { whom: who.max(0), line, ..king_step(KingAct::Bye, k.at, seconds) });
                        return;
                    }
                    _ => {
                        k.next.push_back(king_step(act, k.at, KING_PEEPS));
                        return;
                    }
                }
            }
        }
        // Something has happened: a word on it, wherever he is, if it is still fresh and he has not just spoken.
        if let Some((lines, who, since)) = k.remark.clone() {
            if tick > since + span(KING_FRESH) {
                k.remark = None;
            } else if k.silent(tick, KING_QUIET) {
                k.remark = None;
                if let Some(line) = k.unsaid(tick, &lines, pick) {
                    return k.say(line, if who > 0 { who } else { 0 });
                }
            }
        }
        // A camera! The better side first.
        if !soon && tick >= k.vain && k.sulks.is_none() && k.filmed.is_some_and(|t| tick >= t + span(KING_FILMED)) {
            k.vain = tick + span(KING_VAIN);
            k.go(BARS);
            k.next.push_back(king_step(KingAct::Pose, BARS, KING_POSES));
            return;
        }
        // The pipes are knocked from the bars; and nobody has to wait there for him.
        if k.at != BARS && (!company.is_empty() || soon) {
            return k.go(BARS);
        }
        if k.at == BARS {
            for a in kneeling {
                if tick < k.kneels[a] + span(KNEELS) {
                    continue;
                }
                if k.sulks.is_some_and(|s| s.0 == *a) {
                    k.sulks = None;
                    k.say(SAYS_FORGIVEN, *a);
                    return self.king_learns(*a, |k| k.bowed = true);
                }
                if !k.titles.contains_key(a) {
                    // One that nobody here has, nor anybody who may come back to it; if there is none left, any.
                    let mut free: Vec<u8> = (1..=KING_TITLES).filter(|t| !k.titles.values().any(|had| had == t) && !k.knows.values().any(|m| m.here && m.title == *t)).collect();
                    if free.is_empty() { free = (1..=KING_TITLES).collect(); }
                    let title = free[pick % free.len()];
                    k.met.insert(*a);
                    if luck < 40 && k.unsaid(tick, &[SAYS_KNEEL], 0).is_some() {
                        k.say(SAYS_KNEEL, *a);
                    }
                    k.next.push_back(KingStep { act: KingAct::Knight, to: BARS, whom: *a, line: SAYS_RISE + title as i32, title, seconds: KING_KNIGHTS });
                    if luck % 3 == 0 {
                        if let Some(line) = k.unsaid(tick, &SAYS_NOBLE, pick) {
                            k.next.push_back(KingStep { act: KingAct::Talk, to: BARS, whom: *a, line, title: 0, seconds: king_says(line) });
                        }
                    }
                    return;
                }
            }
            if let Some(a) = company.iter().copied().find(|a| k.silent(tick, KING_BREATH) && !k.met.contains(a) && k.sulks.is_none_or(|s| s.0 != *a)) {
                k.met.insert(a);
                if let Some(line) = self.king_greeting(a, company.len() > 1) {
                    self.jail.king.say(line, a);
                }
                return;
            }
            if company.is_empty() && !soon && tick >= k.near + span(KING_WAITS) && tick >= k.from + span(KING_WAITS) {
                return k.go(BENCH);
            }
        }
        // A prank on the Nutcracker, in the middle of the mine and for everybody to see.
        if idle && !soon && tick >= k.prank && k.lamp.0 == 0 {
            if guard == Guard::Nod {
                k.prank = tick + span(KING_PRANK);
                k.go(ANGLING);
                k.next.push_back(king_step(KingAct::Angle, ANGLING, ANGLES));
                k.next.push_back(KingStep { line: SAYS_WHAT_LAMP, ..king_step(KingAct::Innocent, ANGLING, 9.) });
                k.next.push_back(KingStep { line: SAYS_HAVE_IT, ..king_step(KingAct::Giveback, ANGLING, GIVES_BACK) });
                if luck < 50 {
                    k.next.push_back(KingStep { line: SAYS_HE_BEGAN, ..king_step(KingAct::Talk, ANGLING, king_says(SAYS_HE_BEGAN)) });
                }
                return;
            }
            if guard == Guard::Walk && leaves && k.at == BARS {
                k.prank = tick + span(KING_PRANK);
                k.next.push_back(KingStep { line: SAYS_MARCH, ..king_step(KingAct::March, ALONG, king_marches(BARS, ALONG)) });
                k.next.push_back(king_step(KingAct::March, BARS, king_marches(ALONG, BARS)));
                return;
            }
        }
        // Alone on his bench he lives: now this, now that, and between them he reigns.
        if k.at == BENCH && k.act == KingAct::Seat && k.rests <= k.from {
            k.rests = k.from + span(8. + pick as f64 / 8.);
        }
        if k.at == BENCH && company.is_empty() && !soon && tick >= k.rests && k.act == KingAct::Seat {
            let speaks = tick >= k.quiet && luck % 3 == 0;
            let line = |k: &King, of: &[i32]| if speaks { k.unsaid(tick, of, pick).unwrap_or(0) } else { 0 };
            let Some(does) = king_fancies(luck, &k.lately) else {
                k.rests = tick + span(8.);
                return;
            };
            k.lately.push_back(does);
            if k.lately.len() > KING_VARIES {
                k.lately.pop_front();
            }
            match does {
                KingAct::Yawn => k.next.push_back(king_step(KingAct::Yawn, BENCH, 142. / 30.)),
                KingAct::Hindfoot => k.next.push_back(king_step(KingAct::Hindfoot, BENCH, 188. / 30.)),
                KingAct::Sneeze => k.next.push_back(king_step(KingAct::Sneeze, BENCH, 5.)),
                KingAct::Days | KingAct::Wave | KingAct::Ball | KingAct::Squeeze | KingAct::Box => {
                    // On his feet, at the grate, for whoever may be looking.
                    let (to, seconds) = match does {
                        KingAct::Days => (BARS, 7.2),
                        KingAct::Wave => (BARS, 206. / 30.),
                        KingAct::Ball => (BARS, 214. / 30.),
                        KingAct::Squeeze => (GAP, 236. / 30.),
                        _ => (ANGLING, 170. / 30.),
                    };
                    k.go(to);
                    k.next.push_back(king_step(does, to, seconds));
                    k.go(BENCH);
                }
                KingAct::Eat => { let line = line(k, &SAYS_EATING); k.next.push_back(KingStep { line, ..king_step(KingAct::Eat, BENCH, 11. + pick as f64 / 12.) }); }
                KingAct::Polish => { let line = line(k, &[SAYS_SHINING]); k.next.push_back(KingStep { line, ..king_step(KingAct::Polish, BENCH, 11.) }); }
                KingAct::Draw => {
                    let line = line(k, &SAYS_PLAN);
                    k.go(WALL);
                    k.next.push_back(KingStep { line, ..king_step(KingAct::Draw, WALL, 14.4) });
                    k.go(BENCH);
                }
                _ => { let line = line(k, &SAYS_DOZING); k.next.push_back(KingStep { line, ..king_step(KingAct::Nap, BENCH, 25. + pick as f64 / 3.) }); }
            }
            return;
        }
        if tick < k.quiet {
            return;
        }
        k.quiet = tick + span(KING_QUIET * 0.4);
        if luck < 45 {
            return;
        }
        let stares = company.first().filter(|a| k.stares.get(a).is_some_and(|s| tick > s.1 + span(KING_STARED))).copied();
        let lines: &[i32] = if stares.is_some() { &SAYS_STARED } else if guard == Guard::Nod { &SAYS_NODDING } else if !company.is_empty() && luck % 5 == 0 { &SAYS_DICE } else if !company.is_empty() { &SAYS_DIGGING } else if pick % 3 == 0 { &SAYS_GUARD } else { &SAYS_ALONE };
        if let Some(line) = k.unsaid(tick, lines, pick) {
            k.say(line, stares.or(company.first().copied()).unwrap_or(-1));
        }
    }
    fn king_put(&self, block: &mut Value) {
        let k = &self.jail.king;
        block["king"] = json!([k.act, k.from, k.until, k.came, k.at, k.whom, k.line, k.title, k.lamp.0, k.lamp.1, k.hands]);
        block["titled"] = json!(k.titles);
    }
    pub(crate) fn king_edits(&self) -> u64 {
        self.jail.king.seen
    }
    pub(crate) fn king_saved(&self) -> Vec<KingKnows> {
        let mut known: Vec<KingKnows> = self.jail.king.knows.values().cloned().collect();
        known.sort_by_key(|k| k.seen);
        known
    }
    pub(crate) fn king_restore(&mut self, saved: Option<Vec<KingKnows>>) {
        let k = &mut self.jail.king;
        k.knows.clear();
        let mut saved = saved.unwrap_or_default();
        saved.sort_by_key(|m| m.seen);
        let over = saved.len().saturating_sub(KING_KNOWS);
        for (i, mut m) in saved.into_iter().skip(over).filter(|m| !m.who.is_empty() && m.who.chars().count() <= 64).enumerate() {
            m.seen = i as u64 + 1;
            m.news.truncate(KING_NEWS);
            k.knows.insert(m.who.clone(), m);
        }
        k.seen = k.knows.len() as u64 + 1;
    }
}

/// Which of the game's six faces somebody makes (0: none): anger, grief, suspicion, eyes shut, madness, joy.
fn king_face(weights: [u8; 32]) -> u8 {
    (1..=6).filter(|i| weights[*i] >= 50).max_by_key(|i| weights[*i]).unwrap_or(0) as u8
}
