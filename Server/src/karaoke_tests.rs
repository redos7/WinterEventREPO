//! (2.31) The karaoke evening (karaoke.rs): the note file, the queue and who may do what, the singer on a locked stage and
//! the hall turned down, the vote, the singer's pitch reports, the result into the score, and what older clients get.
use super::*;

const YT: &str = "https://www.youtube.com/watch?v=dQw4w9WgXcQ";
const YT_ID: &str = "dQw4w9WgXcQ";
const VK: &str = "https://vk.com/video-77521_162222515";
const VK_ID: &str = "vk-77521_162222515";

/// A small song of our own (written for these tests; no song file is copied): two lines, a golden note, a freestyle
/// note, BPM with a comma, a GAP.
pub(crate) const TEST_SONG: &str = "#TITLE:Test Tune\n#ARTIST:Starlight\n#BPM:150,0\n#GAP:2000\n: 0 4 0 La\n: 4 4 2  la\n* 8 8 4 LAA\n- 18\n: 20 4 7 Do\nF 24 4 5 ~\n: 28 8 0 re\nE\nignored after E\n";

fn now() -> f64 { std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_secs_f64() }

struct K { r: Room }
impl K {
    fn new() -> Self {
        let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
        let mut r = Room::new("karaoke".into(), map, 1).unwrap();
        r.open = true;
        r.join(1, "host".into()).unwrap();
        r.set_role(1, StageRole::Host).unwrap();
        for a in 2..=5 { r.join(a, format!("p{a}")).unwrap(); }
        let mut k = Self { r };
        k.fetcher(&[]);
        k
    }
    /// The screen fetcher's word: alive, takes VK, and these videos ready with this length.
    fn fetcher(&mut self, ready: &[(&str, f64)]) {
        let videos = ready.iter().map(|(id, d)| (id.to_string(), FetchVideo { state: "ready".into(), title: format!("Video {id}"), duration: *d, error: String::new(), key: format!("{id}-v1"), seg: 2., have: vec![[0, (*d / 2.).ceil() as u32]] })).collect();
        let s = FetchStatus { films: Default::default(), base: "https://event.srv.test/screen/".into(), alive: now(), videos, sources: vec!["youtube".into(), "vk".into()] };
        self.r.screen_status(&s, now());
    }
    fn k(&mut self, actor: i32, k: Value) -> Result<()> {
        let action: Action = serde_json::from_value(json!({"action": "quest", "command": {"do": "karaoke", "k": k}})).unwrap();
        self.r.action(actor, action)
    }
    fn err(&mut self, actor: i32, k: Value) -> String { self.k(actor, k).unwrap_err().to_string() }
    fn ticks(&mut self, n: u64) { for _ in 0..n { self.r.step(); } }
    fn snap(&self) -> Value { self.r.snapshot() }
    fn put(&mut self, actor: i32, x: f32, y: f32, z: f32) {
        let pos = self.r.map.point([x, y, z]);
        let body = &mut self.r.physics.bodies[self.r.players[&actor].body];
        body.set_translation(pos, true);
        body.set_linvel(Vector::ZERO, true);
    }
    fn at(&self, actor: i32) -> Vector { self.r.physics.bodies[self.r.players[&actor].body].translation() - Vector::from_array(self.r.map.origin) }
    /// The host lists the YouTube song (with the notes) and the VK one; p2 asks, is let on and called; the song starts and plays.
    fn singing(&mut self) -> u32 {
        self.k(1, json!({"op": "song_add", "link": YT, "title": "Song one", "offset_ms": 120})).unwrap();
        self.k(1, json!({"op": "song_add", "link": VK})).unwrap();
        self.notes(1, TEST_SONG);
        self.fetcher(&[(YT_ID, 30.), (VK_ID, 40.)]);
        self.k(2, json!({"op": "ask", "song": 1})).unwrap();
        self.k(1, json!({"op": "admit", "actor": 2, "yes": true})).unwrap();
        self.k(1, json!({"op": "call"})).unwrap();
        self.k(1, json!({"op": "start"})).unwrap();
        self.ticks(3);
        self.fetcher(&[(YT_ID, 30.), (VK_ID, 40.)]);
        self.ticks(crate::ticks(2.));
        assert!(self.r.karaoke_singing());
        self.r.karaoke.run.as_ref().unwrap().n
    }
    /// The host sends a note file in parts of 50 characters.
    fn notes(&mut self, song: u32, text: &str) {
        let chars: Vec<char> = text.chars().collect();
        let parts: Vec<String> = chars.chunks(50).map(|c| c.iter().collect()).collect();
        for (i, p) in parts.iter().enumerate() {
            self.k(1, json!({"op": "song_notes", "song": song, "part": i, "parts": parts.len(), "text": p})).unwrap();
        }
    }
}

#[test]
fn karaoke_parses_an_ultrastar_file() {
    let n = karaoke_parse(TEST_SONG).unwrap();
    assert_eq!((n.title.as_str(), n.artist.as_str(), n.bpm, n.gap), ("Test Tune", "Starlight", 150., 2000.));
    assert_eq!(n.lines.len(), 2);
    assert_eq!(n.lines[0].notes.len(), 3);
    assert_eq!(n.lines[0].notes[1], KNote { kind: 0, start: 4, len: 4, pitch: 2, text: " la".into() }, "the text keeps its leading space");
    assert_eq!((n.lines[0].notes[2].kind, n.lines[0].start, n.lines[0].end), (1, 0, 18));
    assert_eq!(n.lines[1].notes[1].kind, 2);
    assert_eq!((n.lines[1].start, n.lines[1].end), (20, 36));
    // 9000 by weight (line 1: 4+4+16 = 24, line 2: 4+0+8 = 12) and 500 bonus each.
    assert_eq!(n.line_max, vec![6500, 3500]);
    assert_eq!(n.line_max.iter().sum::<u32>(), KARAOKE_MAX_SCORE);
}

#[test]
fn karaoke_parser_relative_duets_and_errors() {
    // Relative: the second number of a line break moves the beats on.
    let rel = karaoke_parse("#BPM:200\n#RELATIVE:yes\n: 0 2 0 a\n: 2 2 0 b\n- 6 10\n: 0 2 3 c\nE").unwrap();
    assert_eq!(rel.lines[1].notes[0].start, 10);
    // A duet: P2 is left out.
    let duet = karaoke_parse("#BPM:200\nP1\n: 0 2 0 a\nP2\n: 0 2 5 b\n: 4 2 5 b\nP1\n: 4 2 1 c\nE").unwrap();
    assert_eq!(duet.lines.iter().map(|l| l.notes.len()).sum::<usize>(), 2);
    // A BOM, CRLF, lower-case keys, blank lines.
    let crlf = karaoke_parse("\u{feff}#bpm:300\r\n\r\n#Gap:0\r\n: 0 1 -3 x\r\nE\r\n").unwrap();
    assert_eq!((crlf.bpm, crlf.lines[0].notes[0].pitch), (300., -3));
    assert_eq!(karaoke_parse("#GAP:1\n: 0 1 0 a\nE").unwrap_err(), "bad_bpm");
    assert_eq!(karaoke_parse("#BPM:200\nE").unwrap_err(), "no_notes");
    assert_eq!(karaoke_parse("#BPM:200\n: x 1 0 a\n").unwrap_err(), "bad_note");
    assert_eq!(karaoke_parse("#BPM:200\n: 0 -1 0 a\n").unwrap_err(), "bad_note");
    // Freestyle only: nothing to score, every line's most is 0.
    assert_eq!(karaoke_parse("#BPM:200\nF 0 2 0 a\n").unwrap().line_max, vec![0]);
}

#[test]
fn karaoke_total_formula() {
    // 5 stars = 10000; weight 50 = half each.
    assert_eq!(karaoke_total(500, 3, Some(6000), 50), 8000);
    assert_eq!(karaoke_total(300, 2, Some(6000), 0), 6000);
    assert_eq!(karaoke_total(300, 2, Some(9000), 100), 9000);
    assert_eq!(karaoke_total(250, 4, None, 50), 5000, "no notes: the stars alone");
    assert_eq!(karaoke_total(0, 0, Some(4321), 50), 4321, "no votes: the notes alone");
    assert_eq!(karaoke_total(0, 0, None, 50), 0);
}

#[test]
fn karaoke_list_queue_and_permissions() {
    let mut k = K::new();
    // Guests do not touch the list.
    assert_eq!(k.err(2, json!({"op": "song_add", "link": YT})), "host_required");
    k.k(1, json!({"op": "song_add", "link": YT, "title": "  Song one  "})).unwrap();
    assert_eq!(k.err(1, json!({"op": "song_add", "link": YT})), "already_listed");
    assert_eq!(k.err(1, json!({"op": "song_add", "link": "https://example.com/x"})), "invalid_link");
    k.k(1, json!({"op": "song_add", "link": VK})).unwrap();
    let s = k.snap();
    assert_eq!(s["karaoke"]["songs"].as_array().unwrap().len(), 2);
    assert_eq!(s["karaoke"]["songs"][0]["title"], "Song one");
    assert_eq!(s["karaoke"]["songs"][1]["source"], "vk");
    assert_eq!(s["screen"]["queue"].as_array().map(|q| q.len()), Some(2), "both are in the screen's queue (the fetcher starts on them)");
    // Asking: once each, a second ask changes the song; unknown songs refused.
    assert_eq!(k.err(2, json!({"op": "ask", "song": 9})), "unknown_song");
    k.k(2, json!({"op": "ask", "song": 1})).unwrap();
    k.k(3, json!({"op": "ask", "song": 2})).unwrap();
    k.k(2, json!({"op": "ask", "song": 2})).unwrap();
    assert_eq!(k.r.karaoke.asks.len(), 2);
    assert_eq!(k.r.karaoke.asks[0].song, 2);
    assert_eq!(k.snap()["karaoke"]["delay_ms"], 300, "the measured default (2.31)");
    // Only the host lets on, moves and calls; nobody let on yet.
    assert_eq!(k.err(3, json!({"op": "admit", "actor": 3, "yes": true})), "host_required");
    assert_eq!(k.err(2, json!({"op": "call"})), "host_required");
    assert_eq!(k.err(1, json!({"op": "call"})), "nobody_admitted");
    assert_eq!(k.err(1, json!({"op": "call", "actor": 2})), "not_admitted");
    k.k(1, json!({"op": "admit", "actor": 3, "yes": true})).unwrap();
    k.k(1, json!({"op": "move", "actor": 3, "to": 0})).unwrap();
    assert_eq!(k.r.karaoke.asks[0].actor, 3);
    // Turned down: out of the queue.
    k.k(1, json!({"op": "admit", "actor": 2, "yes": false})).unwrap();
    assert_eq!(k.r.karaoke.asks.len(), 1);
    k.k(4, json!({"op": "ask", "song": 1})).unwrap();
    k.k(4, json!({"op": "withdraw"})).unwrap();
    assert_eq!(k.err(4, json!({"op": "withdraw"})), "not_asked");
    // Called: the first let-on ask goes on, out of the queue.
    k.k(1, json!({"op": "call"})).unwrap();
    let s = k.snap();
    assert_eq!((s["karaoke"]["run"]["actor"].as_i64(), s["karaoke"]["run"]["phase"].as_str()), (Some(3), Some("called")));
    assert!(k.r.karaoke.asks.is_empty());
    // A guest cannot start the song or change the settings.
    assert_eq!(k.err(3, json!({"op": "start"})), "host_required");
    assert_eq!(k.err(2, json!({"op": "settings", "delay_ms": 0})), "host_required");
    assert_eq!(k.err(1, json!({"op": "settings", "delay_ms": 1001})), "invalid_setting");
    k.k(1, json!({"op": "settings", "delay_ms": 300, "weight": 70, "hush": 50, "vote": true})).unwrap();
    assert_eq!((k.snap()["karaoke"]["delay_ms"].as_u64(), k.r.karaoke.weight, k.r.karaoke.hush), (Some(300), 70, 50));
    // Calling another let-on singer before the song starts puts the first back at the head of the queue.
    k.k(5, json!({"op": "ask", "song": 1})).unwrap();
    k.k(1, json!({"op": "admit", "actor": 5, "yes": true})).unwrap();
    k.k(1, json!({"op": "call", "actor": 5})).unwrap();
    assert_eq!((k.r.karaoke.run.as_ref().unwrap().actor, k.r.karaoke.asks[0].actor, k.r.karaoke.asks[0].admitted), (5, 3, true));
    // Unknown ops and fields are refused by the parser (as every quest command).
    assert!(serde_json::from_value::<Action>(json!({"action": "quest", "command": {"do": "karaoke", "k": {"op": "steal"}}})).is_err());
    assert!(serde_json::from_value::<Action>(json!({"action": "quest", "command": {"do": "karaoke", "k": {"op": "vote", "run": 1, "stars": 5, "x": 1}}})).is_err());
}

#[test]
fn karaoke_song_plays_votes_and_scores() {
    let mut k = K::new();
    let n = k.singing();
    let s = k.snap();
    assert_eq!(s["karaoke"]["run"]["phase"], "singing");
    assert_eq!(s["screen_play"]["item"].as_u64(), Some(1), "the song's video is on the screen");
    assert_eq!(s["karaoke_notes"]["lines"].as_array().unwrap().len(), 2, "every client gets the notes for the lyrics");
    assert_eq!(s["karaoke_notes"]["offset_ms"], 120);
    // The singer reports lines: capped at the line's most, once each, nobody else.
    assert_eq!(k.err(3, json!({"op": "pitch", "run": n, "line": 0, "points": 10})), "not_singing");
    assert_eq!(k.err(2, json!({"op": "pitch", "run": n, "line": 0, "points": 6501})), "too_many_points");
    assert_eq!(k.err(2, json!({"op": "pitch", "run": n, "line": 2, "points": 1})), "invalid_line");
    k.k(2, json!({"op": "pitch", "run": n, "line": 0, "points": 5000})).unwrap();
    assert_eq!(k.err(2, json!({"op": "pitch", "run": n, "line": 0, "points": 5000})), "line_reported");
    assert_eq!(k.snap()["karaoke"]["run"]["last_line"], json!([0, 5000, 6500]));
    // Votes only once the song is over.
    assert_eq!(k.err(3, json!({"op": "vote", "run": n, "stars": 5})), "vote_closed");
    // Reactions while somebody is on, at most every 0.4 s each.
    k.k(3, json!({"op": "react", "kind": 1})).unwrap();
    assert_eq!(k.err(3, json!({"op": "react", "kind": 2})), "too_fast");
    k.k(4, json!({"op": "react", "kind": 2})).unwrap();
    assert_eq!(k.snap()["karaoke"]["reactions"].as_array().unwrap().len(), 2);
    k.ticks(crate::ticks(3.5));
    assert_eq!(k.snap()["karaoke"]["reactions"].as_array().unwrap().len(), 0, "old reactions go");
    // The video plays to its end: the vote, and the screen does NOT go on to the next video in the queue.
    for _ in 0..crate::ticks(40.) { if k.r.karaoke.run.as_ref().unwrap().phase != KaraokePhase::Singing { break; } k.r.step(); }
    let s = k.snap();
    assert_eq!(s["karaoke"]["run"]["phase"], "voting");
    assert!(s["screen_play"].is_null() || s["screen_play"]["item"].as_u64() != Some(2), "not the next song: {}", s["screen_play"]);
    assert!(k.r.screen.current.is_none());
    // The last line may arrive just after the end.
    k.k(2, json!({"op": "pitch", "run": n, "line": 1, "points": 3000})).unwrap();
    // Votes: never one's own song, 1..5, one per listener (a second vote replaces the first).
    assert_eq!(k.err(2, json!({"op": "vote", "run": n, "stars": 5})), "own_song");
    assert_eq!(k.err(3, json!({"op": "vote", "run": n, "stars": 6})), "invalid_stars");
    assert_eq!(k.err(3, json!({"op": "vote", "run": n + 1, "stars": 4})), "vote_closed");
    k.k(3, json!({"op": "vote", "run": n, "stars": 1})).unwrap();
    k.k(3, json!({"op": "vote", "run": n, "stars": 4})).unwrap();
    k.k(4, json!({"op": "vote", "run": n, "stars": 5})).unwrap();
    k.k(1, json!({"op": "vote", "run": n, "stars": 3})).unwrap();
    assert_eq!(k.snap()["karaoke"]["run"]["votes"], 3);
    // The vote window closes (p5 never votes): stars 4.00, pitch 8000, weight 50: 0.5*8000 + 0.5*8000 = 8000 -> 80 points.
    k.ticks(KARAOKE_VOTE_TICKS + 2);
    let s = k.snap();
    let res = &s["karaoke"]["run"]["result"];
    assert_eq!((res["stars"].as_u64(), res["votes"].as_u64(), res["pitch"].as_u64(), res["total"].as_u64(), res["points"].as_u64()), (Some(400), Some(3), Some(8000), Some(8000), Some(80)), "{res}");
    assert_eq!(res["title"], "Song one");
    assert_eq!(s["karaoke"]["results"][0]["name"], "p2");
    let line = s["quest"]["scores"].as_array().unwrap().iter().find(|l| l["actor"] == 2).unwrap().clone();
    assert_eq!(line["points"], 80, "into the singer's points");
    // The result stays up, then the stage is free again.
    k.ticks(KARAOKE_RESULT_TICKS + 2);
    assert!(k.snap()["karaoke"]["run"].is_null());
    assert!(k.snap()["karaoke_notes"].is_null());
}

#[test]
fn karaoke_without_notes_or_votes() {
    let mut k = K::new();
    k.k(1, json!({"op": "song_add", "link": VK})).unwrap();
    k.fetcher(&[(VK_ID, 10.)]);
    k.k(3, json!({"op": "ask", "song": 1})).unwrap();
    k.k(1, json!({"op": "admit", "actor": 3, "yes": true})).unwrap();
    k.k(1, json!({"op": "call", "actor": 3})).unwrap();
    k.k(1, json!({"op": "start"})).unwrap();
    k.ticks(crate::ticks(2.));
    let n = k.r.karaoke.run.as_ref().unwrap().n;
    assert_eq!(k.err(3, json!({"op": "pitch", "run": n, "line": 0, "points": 1})), "no_notes");
    assert!(k.snap()["karaoke_notes"].is_null());
    // The host ends it early; nobody votes: 0, nothing added.
    k.k(1, json!({"op": "finish"})).unwrap();
    assert!(k.r.screen.current.is_none(), "the video goes off the screen");
    k.ticks(KARAOKE_VOTE_TICKS + 2);
    let res = k.snap()["karaoke"]["run"]["result"].clone();
    assert_eq!((res["total"].as_u64(), res["pitch"].is_null()), (Some(0), true));
    // Again: the same singer, called once more.
    k.k(1, json!({"op": "again"})).unwrap();
    assert_eq!((k.r.karaoke.run.as_ref().unwrap().actor, k.r.karaoke.run.as_ref().unwrap().phase), (3, KaraokePhase::Called));
    // With voting off the result comes at once.
    k.k(1, json!({"op": "settings", "vote": false})).unwrap();
    k.k(1, json!({"op": "start"})).unwrap();
    k.ticks(crate::ticks(2.));
    k.k(1, json!({"op": "finish"})).unwrap();
    assert_eq!(k.r.karaoke.run.as_ref().unwrap().phase, KaraokePhase::Result);
}

#[test]
fn karaoke_singer_on_a_locked_stage_and_the_hall_hushed() {
    let mut k = K::new();
    k.r.quest_command(1, serde_json::from_value(json!({"do":"stage_lock","on":true})).unwrap()).unwrap();
    // A guest at the microphone is set down in front of a locked stage.
    k.put(2, 0., 1.2, 4.9);
    k.ticks(2);
    assert!(!on_stage([k.at(2).x, k.at(2).z]), "kept off before the song");
    // Called: p2 may be on the stage.
    k.singing();
    k.put(2, 0., 1.2, 4.9);
    k.put(3, -3., 0.9, -2.);
    k.ticks(5);
    assert!(on_stage([k.at(2).x, k.at(2).z]), "the singer stays at the microphone");
    // The hall is at the karaoke's 25 % (the host's own 100 % untouched), the singer on the stage is not.
    let s = k.snap();
    assert_eq!((s["host_hall"]["hush"].as_u64(), s["host_hall"]["host_hush"].as_u64()), (Some(25), Some(100)));
    let row = |s: &Value, a: i64| s["players"].as_array().unwrap().iter().find(|p| p["actor"] == a).unwrap().clone();
    assert_eq!(row(&s, 3)["hushed"], 25);
    assert_eq!(row(&s, 2)["hushed"], 100);
    // The host's own lower setting wins.
    k.r.quest_command(1, serde_json::from_value(json!({"do":"hall_hush","level":0})).unwrap()).unwrap();
    assert_eq!(k.r.effective_hush(), 0);
    k.r.quest_command(1, serde_json::from_value(json!({"do":"hall_hush","level":100})).unwrap()).unwrap();
    // The song ends: back to 100, and the singer is walked off the locked stage.
    k.k(1, json!({"op": "finish"})).unwrap();
    k.ticks(3);
    assert_eq!(k.r.effective_hush(), 100);
    assert!(!on_stage([k.at(2).x, k.at(2).z]), "off the locked stage after the song");
}

#[test]
fn karaoke_keeps_the_live_score_sheet_stable_while_the_host_prepares_another_song() {
    let mut k = K::new();
    k.singing();
    for phase in [KaraokePhase::Singing, KaraokePhase::Voting] {
        assert_eq!(k.r.karaoke.run.as_ref().unwrap().phase, phase);
        assert_eq!(k.err(1, json!({"op":"song_notes","song":1,"part":0,"parts":1,"text":TEST_SONG})), "song_on");
        assert_eq!(k.err(1, json!({"op":"song_notes_clear","song":1})), "song_on");
        assert_eq!(k.err(1, json!({"op":"song_set","song":1,"offset_ms":0})), "song_on");
        assert_eq!(k.r.karaoke.songs[0].offset_ms, 120);
        k.notes(2, TEST_SONG);
        assert!(k.r.karaoke.songs[1].notes.is_some());
        if phase == KaraokePhase::Singing { k.k(1, json!({"op":"finish"})).unwrap(); }
    }
}

#[test]
fn karaoke_notes_upload_and_leaving() {
    let mut k = K::new();
    k.k(1, json!({"op": "song_add", "link": YT})).unwrap();
    // Part 0 begins a file, the rest may come in any order; a bad file says why; clearing takes it away.
    k.k(1, json!({"op": "song_notes", "song": 1, "part": 0, "parts": 3, "text": "#BPM:300\n"})).unwrap();
    k.k(1, json!({"op": "song_notes", "song": 1, "part": 2, "parts": 3, "text": "E"})).unwrap();
    assert!(k.r.karaoke.songs[0].notes.is_none());
    k.k(1, json!({"op": "song_notes", "song": 1, "part": 1, "parts": 3, "text": ": 0 4 0 a\n"})).unwrap();
    assert!(k.r.karaoke.songs[0].notes.is_some());
    k.notes(1, "#BPM:nope\n: 0 1 0 a\n");
    assert_eq!(k.snap()["karaoke"]["songs"][0]["notes_error"], "bad_bpm");
    assert!(k.r.karaoke.songs[0].notes.is_some(), "a bad file keeps the good one");
    k.k(1, json!({"op": "song_notes_clear", "song": 1})).unwrap();
    assert!(k.r.karaoke.songs[0].notes.is_none());
    assert_eq!(k.err(1, json!({"op": "song_notes", "song": 1, "part": 0, "parts": 41, "text": "x"})), "invalid_notes");
    assert_eq!(k.err(2, json!({"op": "song_notes", "song": 1, "part": 0, "parts": 1, "text": "x"})), "host_required");
    // Leaving: out of the queue; a singer who leaves mid-song ends it (the vote still runs without them).
    k.k(4, json!({"op": "ask", "song": 1})).unwrap();
    k.r.leave(4).unwrap();
    assert!(k.r.karaoke.asks.is_empty());
    let mut k = K::new();
    k.singing();
    k.r.leave(2).unwrap();
    assert_eq!(k.r.karaoke.run.as_ref().unwrap().phase, KaraokePhase::Voting);
    assert!(k.r.screen.current.is_none());
}

#[test]
fn karaoke_state_older_clients_can_ignore() {
    let mut k = K::new();
    k.singing();
    let s = k.snap();
    // New top-level keys only; the rows and the screen keep their shapes (a 2.29/2.30 client reads them as before).
    for key in ["karaoke", "karaoke_notes", "screen_play", "host_hall", "stage_roles"] { assert!(s.get(key).is_some(), "{key}"); }
    assert_eq!(s["stage_roles"]["microphone"], 0, "the host's microphone is not handed to the singer (older clients would amplify nobody new)");
    // Without karaoke the notes key is null, not absent (the adapter's patches never drop a key).
    let k2 = K::new();
    assert!(k2.snap()["karaoke_notes"].is_null() && k2.snap().as_object().unwrap().contains_key("karaoke_notes"));
    // The notes stay small for the state: under 3 kB for this song.
    assert!(s["karaoke_notes"].to_string().len() < 3000);
}

#[test]
fn karaoke_singer_called_up_needs_no_pass_and_one_with_a_pass_stays_after_the_song() {
    // (2.34.29) The called singer's own temporary pass (karaoke_on_stage) as in 2.31; a host's stage pass on top of it
    // keeps them up there once the song is over.
    let mut k = K::new();
    k.r.quest_command(1, serde_json::from_value(json!({"do":"stage_lock","on":true})).unwrap()).unwrap();
    k.singing();
    k.put(2, 0., 1.2, 4.9);
    k.ticks(5);
    assert!(on_stage([k.at(2).x, k.at(2).z]), "the singer at the microphone without a pass");
    k.r.quest_command(1, serde_json::from_value(json!({"do":"stage_pass","actor":2,"on":true})).unwrap()).unwrap();
    k.k(1, json!({"op": "finish"})).unwrap();
    k.ticks(3);
    assert!(on_stage([k.at(2).x, k.at(2).z]), "with a pass the singer stays after the song");
    k.r.quest_command(1, serde_json::from_value(json!({"do":"stage_pass","actor":2,"on":false})).unwrap()).unwrap();
    assert!(!on_stage([k.at(2).x, k.at(2).z]), "the pass taken back: off");
}
