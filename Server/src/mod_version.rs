// A mod older than this world does not stay in (owner, 25 Dec 2026): it would not know half of what it is shown.
//
// From which mod on it lets in is a word of its own (OLDEST_MOD, since 2.38.1: a mod-only or a harmless release must not turn out an evening's
// guests). It is published as `mod` in the state; a
// client that knows the word compares it with its own before it goes in and says so itself. Every client since 2.30
// reports its ping every three seconds; one that knows the word adds its version there. A report without a version is an
// older mod's: that player's row is marked `removed` with the reason, which those mods show on the way back to the menu.
// The words are the server's, all of them: `old_mod.json` beside its save says what a player reads and where the mod is to
// be had (`ru`/`en`: {title, text}, shown by mods that know `mod_old`; `older`: one line for those that do not). {server}
// and {yours} stand for the versions. Without the file there are plain words and no address. Read once, at the start.
//
// Not a kick: no block, whoever has updated comes straight in. A newer mod than the world is welcome: many releases
// change the mod only.

/// The oldest mod this world lets in; {server} in the words. RAISE IT whenever an older mod would show or do something wrong in this world
/// (new state it does not know, new commands): 2.38.0 brought the bar's glasses as things of the world, 2.38.1 changes nothing an older one sees.
const OLDEST_MOD: &str = "2.38.0";
static WORLD_MOD: std::sync::LazyLock<String> = std::sync::LazyLock::new(|| OLDEST_MOD.to_string());
/// The mod this world was built with (Mod/manifest.json).
fn built_with() -> String {
    let manifest: Value = serde_json::from_str(include_str!("../../Mod/manifest.json")).expect("the mod's manifest");
    manifest["version_number"].as_str().expect("the mod's version").to_string()
}

/// The longest line sent to a mod that shows it as the reason of a kick.
const OLDER_MAX: usize = 200;

static OLD_MOD: std::sync::OnceLock<Value> = std::sync::OnceLock::new();

/// The file's words over the plain ones; whatever is not a text in it is passed over.
fn old_mod_words(file: Option<Value>) -> Value {
    let mut words = json!({
        "ru": {"title": "Обновите мод", "text": "На сервере версия {server}, а у вас {yours}. Обновите мод и заходите снова."},
        "en": {"title": "Update the mod", "text": "The server runs version {server}, you have {yours}. Update the mod and come back."},
        "older": "старый мод, нужен {server} / outdated mod, {server} needed",
    });
    if let Some(file) = file {
        for (at, key) in [("ru", "title"), ("ru", "text"), ("en", "title"), ("en", "text")] {
            if let Some(s) = file[at][key].as_str() { words[at][key] = json!(s.chars().take(600).collect::<String>()); }
        }
        if let Some(s) = file["older"].as_str() { words["older"] = json!(s.chars().take(OLDER_MAX).collect::<String>()); }
    }
    fn fill(v: &mut Value) {
        match v {
            Value::String(s) => *s = s.replace("{server}", &WORLD_MOD),
            Value::Object(m) => m.values_mut().for_each(fill),
            _ => {}
        }
    }
    fill(&mut words);
    words
}

/// At the start: the words beside the save.
pub fn old_mod_read(dir: &std::path::Path) {
    let path = dir.join("old_mod.json");
    let file = std::fs::read(&path).ok().and_then(|b| serde_json::from_slice(&b).map_err(|e| eprintln!("old_mod.json is not read: {e}")).ok());
    eprintln!("old mods: the world is {}, it lets in from {} on, words {}", built_with(), *WORLD_MOD, if file.is_some() { "from old_mod.json" } else { "plain" });
    let _ = OLD_MOD.set(old_mod_words(file));
}
fn old_mod() -> &'static Value { OLD_MOD.get_or_init(|| old_mod_words(None)) }

/// "2.34.89" as numbers; None for anything else.
fn mod_number(version: &str) -> Option<[u32; 3]> {
    let mut parts = version.trim().split('.').map(|p| p.parse::<u32>().ok());
    let number = [parts.next()??, parts.next()??, parts.next()??];
    parts.next().is_none().then_some(number)
}

impl Room {
    /// What a client says of its version with its ping. False: too old, and shown the door.
    fn mod_heard(&mut self, actor: i32, version: Option<&str>) -> bool {
        let good = version.and_then(mod_number).is_some_and(|theirs| Some(theirs) >= mod_number(&WORLD_MOD));
        let (tick, room) = (self.tick, self.room.clone());
        let Some(p) = self.players.get_mut(&actor) else { return true };
        if good || p.removed { return true; }
        let said: String = version.unwrap_or("-").chars().filter(|c| !c.is_control()).take(16).collect();
        eprintln!("OLD MOD tick={tick} room={room:?} actor={actor} {:?} has {said:?}, the world is {}", p.name, *WORLD_MOD);
        p.removed = true;
        p.removed_reason = old_mod()["older"].as_str().unwrap_or_default().to_string();
        p.input = None;
        self.revision += 1;
        false
    }
}

#[cfg(test)]
mod mod_version_tests {
    use super::*;

    fn room() -> Room {
        let mut r = Room::new("evening".into(), Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap()), 7).unwrap();
        r.open = true;
        for a in 1..=2 { r.join(a, format!("guest{a}")).unwrap(); }
        r
    }
    fn ping(r: &mut Room, actor: i32, version: Option<&str>) {
        let mut c = json!({"do":"ping","ms":40});
        if let Some(v) = version { c["mod"] = json!(v); }
        r.quest_command(actor, serde_json::from_value(c).unwrap()).unwrap();
    }
    fn row(r: &Room, actor: i32) -> Value { r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == actor).cloned().unwrap() }

    #[test]
    fn versions_are_numbers_not_words() {
        assert!(mod_number("2.34.100") > mod_number("2.34.89") && mod_number("2.35.0") > mod_number("2.34.999"));
        for bad in ["", "2.34", "2.34.x", "2.34.8.1", "-1.0.0"] { assert_eq!(mod_number(bad), None, "{bad}"); }
        assert!(mod_number(&WORLD_MOD).is_some());
    }

    #[test]
    fn whom_the_world_lets_in_is_decided_anew_for_every_new_series() {
        let (oldest, built) = (mod_number(OLDEST_MOD).unwrap(), mod_number(&built_with()).unwrap());
        assert!(oldest <= built, "nobody could come in: {OLDEST_MOD} asked for, built with {}", built_with());
        assert_eq!(oldest[..2], built[..2], "a new x.y ({}): may an older mod really play on this world? Then say so in OLDEST_MOD", built_with());
        // The released one before stays in, the one before that does not.
        let mut r = room();
        ping(&mut r, 1, Some("2.38.0"));
        ping(&mut r, 2, Some("2.37.1"));
        assert_ne!(row(&r, 1)["removed"], json!(true));
        assert_eq!(row(&r, 2)["removed"], json!(true));
    }

    #[test]
    fn an_older_mod_is_shown_out_with_the_reason_and_comes_back_updated_at_once() {
        let mut r = room();
        assert_eq!(r.snapshot()["mod"], json!(*WORLD_MOD));
        let [a, b, c] = mod_number(&WORLD_MOD).unwrap();
        ping(&mut r, 1, Some(&WORLD_MOD));
        ping(&mut r, 2, Some(&format!("{a}.{}.0", b + 1)));
        assert!((1..=2).all(|a| row(&r, a)["removed"] != json!(true)), "the same and a newer one stay");
        ping(&mut r, 1, Some(&format!("{a}.{}.{c}", b - 1)));
        ping(&mut r, 2, None);
        for actor in 1..=2 {
            let p = row(&r, actor);
            assert_eq!(p["removed"], json!(true));
            let why = p["removed_reason"].as_str().unwrap();
            assert!(why.contains(WORLD_MOD.as_str()) && !why.contains('{'), "{why}");
        }
        r.leave(2).unwrap();
        r.join(3, "guest2".into()).unwrap();
        ping(&mut r, 3, Some(&WORLD_MOD));
        assert_ne!(row(&r, 3)["removed"], json!(true));
    }

    #[test]
    fn the_words_are_the_files_and_plain_without_it() {
        let plain = old_mod_words(None);
        assert_eq!(room().snapshot()["mod_old"]["ru"], plain["ru"]);
        assert!(plain["en"]["text"].as_str().unwrap().contains("{yours}"), "the reader's own version is put in by the mod");
        let w = old_mod_words(Some(json!({"ru": {"text": "нужен {server}: https://example.org/"}, "en": 5, "older": "x".repeat(900)})));
        assert_eq!(w["ru"]["text"], json!(format!("нужен {}: https://example.org/", *WORLD_MOD)));
        assert_eq!((&w["ru"]["title"], &w["en"]), (&plain["ru"]["title"], &plain["en"]));
        assert_eq!(w["older"].as_str().unwrap().len(), OLDER_MAX);
    }

    #[test]
    fn a_client_that_reports_no_ping_is_left_alone() {
        // The tools that join as guests have no mod at all.
        let mut r = room();
        for _ in 0..crate::ticks(20.) { r.step(); }
        assert_ne!(row(&r, 1)["removed"], json!(true));
    }
}
