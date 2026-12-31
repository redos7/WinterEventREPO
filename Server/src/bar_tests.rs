use super::*;

pub(super) fn room(guests: i32) -> Room {
    let map = Arc::new(Map::read(include_bytes!("../data/cabaret.json")).unwrap());
    let mut r = Room::new("bar".into(), map, 1).unwrap();
    r.open = true;
    for a in 1..=guests { r.join(a, format!("guest {a}")).unwrap(); r.players.get_mut(&a).unwrap().back = format!("{a:032x}"); }
    r
}
/// Guest 1 keeps the bar and stands behind it; the others stand before it.
pub(super) fn evening(guests: i32) -> Room {
    let mut r = room(guests);
    r.set_role(1, StageRole::Bartender).unwrap();
    stand(&mut r, 1, 12.5, 2.4);
    for a in 2..=guests { stand(&mut r, a, 10. + (a % 24) as f32 * 0.23, 0.5); }
    r
}
pub(super) fn stand(r: &mut Room, a: i32, x: f32, z: f32) {
    let at = r.map.point([x, 0.85, z]);
    let b = r.players[&a].body;
    r.physics.bodies[b].set_translation(at, true);
}
pub(super) fn command(r: &mut Room, a: i32, of: &str, k: Value) -> Result<()> {
    // As it comes over the wire.
    r.action(a, serde_json::from_value(json!({"action":"quest","command":{"do":of,"k":k}})).unwrap())
}
pub(super) fn bar(r: &mut Room, a: i32, k: Value) -> Result<()> { command(r, a, "bar", k) }
pub(super) fn goods(r: &mut Room, a: i32, k: Value) -> Result<()> { command(r, a, "goods", k) }
/// Only the clock and what hangs on it: nobody falls or walks.
pub(super) fn wait(r: &mut Room, seconds: f64) { r.tick += crate::ticks(seconds); r.goods_step(); r.bar_step(); }
/// The whole recipe, each step in its own time.
pub(super) fn mix(r: &mut Room, a: i32, kind: u8, q: u8) {
    bar(r, a, json!({"op":"mix","kind":kind})).unwrap();
    for (n, step) in RECIPES[usize::from(kind - COCKTAIL)].iter().enumerate() {
        wait(r, f64::from(step.2));
        bar(r, a, json!({"op":"step","n":n,"q":q})).unwrap();
    }
    wait(r, 0.4);
}
pub(super) fn held(r: &Room, a: i32) -> Option<(u8, u8)> { r.goods.hand(a).map(|h| (h.ware.kind, h.ware.uses)) }
pub(super) fn row(r: &Room, a: i32) -> Value { r.snapshot()["players"].as_array().unwrap().iter().find(|p| p["actor"] == a).unwrap().clone() }

#[test]
fn the_room_has_a_place_for_all_that_the_bar_counts_on() {
    let p = &*BAR_SPOTS;
    assert_eq!(p.counter.places.len(), COUNTER);
    assert!(p.tables.len() > 1 && p.counter.behind.x[1] - p.counter.behind.x[0] > 3. && p.counter.behind.z[1] - p.counter.behind.z[0] > 1.);
}

#[test]
fn a_cocktail_is_neither_sold_nor_given_by_the_host() {
    let mut r = room(2);
    r.set_role(2, StageRole::Host).unwrap();
    let c = r.map.stall.as_ref().unwrap().counter;
    stand(&mut r, 1, c[0] - 0.65, c[2]);
    r.quest.scores.insert(1, Score { name: "guest 1".into(), coins: 90, ..Default::default() });
    let had = r.tokens(1);
    for kind in COCKTAIL..=LAST_COCKTAIL {
        assert_eq!(goods(&mut r, 1, json!({"op":"buy","kind":kind})).unwrap_err(), "not_for_sale");
        let gift = json!({"action":"quest","command":{"do":"gift","kind":kind,"count":1,"to":"all","press":kind}});
        assert_eq!(r.action(2, serde_json::from_value(gift).unwrap()).unwrap_err(), "not_for_sale");
        assert!(!r.goods_land(1, kind.into()));
    }
    assert_eq!((r.tokens(1), r.goods_row(1)), (had, json!(0)));
    assert!(r.goods_prices().as_array().unwrap().iter().all(|p| p[0].as_u64().unwrap() < u64::from(COCKTAIL)));
}

#[test]
fn only_a_bartender_mixes_until_the_host_opens_the_bar_to_all() {
    let mut r = evening(3);
    r.set_role(3, StageRole::Host).unwrap();
    stand(&mut r, 2, 11., 2.4);
    assert_eq!(bar(&mut r, 2, json!({"op":"mix","kind":60})).unwrap_err(), "bartender_required");
    assert_eq!(bar(&mut r, 2, json!({"op":"open","on":true})).unwrap_err(), "host_required");
    mix(&mut r, 1, 60, 95);
    assert_eq!(held(&r, 1), Some((60, COCKTAIL_GULPS)));
    bar(&mut r, 3, json!({"op":"open","on":true})).unwrap();
    assert_eq!(r.snapshot()["bar"]["self"], true);
    bar(&mut r, 2, json!({"op":"mix","kind":61})).unwrap();
    // The switch goes back: what a guest had begun is over; the bartender's goes on.
    bar(&mut r, 1, json!({"op":"mix","kind":62})).unwrap();
    bar(&mut r, 3, json!({"op":"open","on":false})).unwrap();
    wait(&mut r, 0.1);
    assert_eq!(r.bar.mixing.keys().copied().collect::<Vec<_>>(), [1]);
    // Before the counter nobody mixes, nor without the role.
    stand(&mut r, 1, 12.5, 0.5);
    wait(&mut r, 0.1);
    assert!(r.bar.mixing.is_empty());
    assert_eq!(bar(&mut r, 1, json!({"op":"mix","kind":60})).unwrap_err(), "behind_the_bar");
    stand(&mut r, 1, 12.5, 2.4);
    bar(&mut r, 1, json!({"op":"mix","kind":60})).unwrap();
    r.set_role(1, StageRole::Guest).unwrap();
    wait(&mut r, 0.1);
    assert!(r.bar.mixing.is_empty());
    assert_eq!(bar(&mut r, 1, json!({"op":"mix","kind":LAST_COCKTAIL + 1})).unwrap_err(), "invalid_cocktail");
}

#[test]
fn the_steps_come_in_their_order_and_no_faster_than_hands_are() {
    let mut r = evening(1);
    for (k, steps) in RECIPES.iter().enumerate() {
        let least: f32 = steps.iter().map(|s| s.2).sum();
        assert!((4.2..9.).contains(&least) && steps[0].0 == GLASS && steps.len() <= 7, "recipe {k}: {least} s at the least");
    }
    assert_eq!(bar(&mut r, 1, json!({"op":"step","n":0,"q":50})).unwrap_err(), "not_mixing");
    bar(&mut r, 1, json!({"op":"mix","kind":66})).unwrap();
    assert_eq!(bar(&mut r, 1, json!({"op":"step","n":0,"q":50})).unwrap_err(), "too_soon");
    wait(&mut r, 5.);
    assert_eq!(bar(&mut r, 1, json!({"op":"step","n":2,"q":50})).unwrap_err(), "wrong_step");
    bar(&mut r, 1, json!({"op":"step","n":0,"q":50})).unwrap();
    // Told twice by the transport: no mistake, and not two steps.
    bar(&mut r, 1, json!({"op":"step","n":0,"q":50})).unwrap();
    assert_eq!(r.bar.mixing[&1].step, 1);
    assert_eq!(bar(&mut r, 1, json!({"op":"step","n":1,"q":50})).unwrap_err(), "too_soon");
    bar(&mut r, 1, json!({"op":"drop"})).unwrap();
    assert!(held(&r, 1).is_none() && r.bar.mixing.is_empty());
    // How well it was done is in the glass, and a bad hand still makes a whole drink.
    for (q, stars) in [(100, 3), (80, 2), (50, 1), (0, 0)] {
        mix(&mut r, 1, 66, q);
        let ware = &r.goods.hand(1).unwrap().ware;
        assert_eq!((ware.v >> 8 & 3, ware.uses), (stars, COCKTAIL_GULPS));
    }
    // Hands that rest for two minutes have left it.
    bar(&mut r, 1, json!({"op":"mix","kind":66})).unwrap();
    wait(&mut r, MIX_IDLE + 1.);
    assert!(r.bar.mixing.is_empty());
}

/// The hands in the mod know the same steps, in the same order, with the same least times.
#[test]
fn the_mod_has_the_same_recipes() {
    let text = include_str!("../../Mod/BarRecipes.cs");
    let list = &text[text.find("internal static readonly Step[][] All").unwrap()..text.find("internal static Step[] Of(").unwrap()];
    let rows: Vec<Vec<Step>> = list.lines().filter(|l| l.contains("new[] { S(")).map(|l| l.split("S(").skip(1).map(|s| {
        let n: Vec<&str> = s.split(')').next().unwrap().split(',').map(str::trim).collect();
        (n[0].parse().unwrap(), n[1].parse().unwrap(), n[2].trim_end_matches('f').parse().unwrap())
    }).collect()).collect();
    assert_eq!(rows.len(), RECIPES.len());
    for (k, (theirs, ours)) in rows.iter().zip(RECIPES).enumerate() { assert_eq!(theirs.as_slice(), ours, "recipe {k}"); }
}

#[test]
fn an_order_is_made_set_down_and_kept_for_its_guest() {
    let mut r = evening(4);
    bar(&mut r, 2, json!({"op":"order","kind":61})).unwrap();
    bar(&mut r, 3, json!({"op":"order","kind":60})).unwrap();
    // One slip a guest: he thinks better of it.
    bar(&mut r, 2, json!({"op":"order","kind":60})).unwrap();
    assert_eq!(r.bar.orders.iter().map(|o| (o.actor, o.kind)).collect::<Vec<_>>(), [(2, 60), (3, 60)]);
    mix(&mut r, 1, 60, 90);
    stand(&mut r, 1, 10.4, 2.4);
    assert_eq!(bar(&mut r, 1, json!({"op":"serve","place":24})).unwrap_err(), "invalid_place");
    assert_eq!(bar(&mut r, 1, json!({"op":"serve","place":23})).unwrap_err(), "out_of_reach");
    // Slid along the counter it reaches the far end.
    bar(&mut r, 1, json!({"op":"serve","place":23,"slide":true})).unwrap();
    assert_eq!((r.bar.top[23].as_ref().unwrap().whom, r.bar.orders.len(), held(&r, 1)), (2, 1, None));
    for a in [2, 4] { stand(&mut r, a, 15.2, 0.5); }
    assert_eq!(bar(&mut r, 4, json!({"op":"take","place":23})).unwrap_err(), "kept_for_guest");
    bar(&mut r, 2, json!({"op":"take","place":23})).unwrap();
    assert_eq!(held(&r, 2), Some((60, COCKTAIL_GULPS)));
    // The next one goes from hand to hand; the slip comes off as well.
    mix(&mut r, 1, 60, 90);
    stand(&mut r, 3, 10.4, 1.0);
    goods(&mut r, 1, json!({"op":"give","to":3})).unwrap();
    assert!(r.bar.orders.is_empty());
    assert_eq!(held(&r, 3), Some((60, COCKTAIL_GULPS)));
    // Not fetched for a minute: anybody's. Not for five: cleared away.
    bar(&mut r, 2, json!({"op":"order","kind":65})).unwrap();
    mix(&mut r, 1, 65, 90);
    bar(&mut r, 1, json!({"op":"serve","place":2})).unwrap();
    assert_eq!(bar(&mut r, 1, json!({"op":"serve","place":2})).unwrap_err(), "not_holding_item");
    stand(&mut r, 4, 10.4, 0.5);
    assert_eq!(bar(&mut r, 4, json!({"op":"take","place":2})).unwrap_err(), "kept_for_guest");
    wait(&mut r, KEPT_FOR + 1.);
    bar(&mut r, 4, json!({"op":"take","place":2})).unwrap();
    wait(&mut r, 0.4);
    bar(&mut r, 4, json!({"op":"serve","place":2})).unwrap();
    wait(&mut r, STANDS_FOR + 1.);
    assert!(r.bar.top.iter().all(Option::is_none));
}

#[test]
fn six_gulps_a_glass_and_the_effect_ends_by_itself() {
    let mut r = evening(1);
    mix(&mut r, 1, 61, 90);
    assert_eq!(row(&r, 1)["glow"], 0);
    goods(&mut r, 1, json!({"op":"use"})).unwrap();
    assert_eq!(goods(&mut r, 1, json!({"op":"use"})).unwrap_err(), "goods_busy");
    let glow = row(&r, 1)["glow"].clone();
    assert_eq!(glow[0], 61);
    // Gulp after gulp with the key held; the same effect is not begun anew by it.
    goods(&mut r, 1, json!({"op":"hold","on":true})).unwrap();
    for left in [4, 3] { wait(&mut r, GULP_SECONDS); assert_eq!(held(&r, 1), Some((61, left))); }
    goods(&mut r, 1, json!({"op":"hold","on":false})).unwrap();
    wait(&mut r, GULP_SECONDS * 2.);
    assert_eq!((held(&r, 1), row(&r, 1)["glow"].clone()), (Some((61, 3)), glow));
    for _ in 0..3 { goods(&mut r, 1, json!({"op":"use"})).unwrap(); wait(&mut r, GULP_SECONDS); }
    assert_eq!(held(&r, 1), None);
    wait(&mut r, GLOW_SECONDS);
    assert_eq!(row(&r, 1)["glow"], 0, "the key stays, a patch never takes one away");
    // A surprise does what one of the eleven others does, never its own; and each of them comes.
    let mut seen = std::collections::BTreeSet::new();
    for mix in 0..4000u64 { seen.insert(cocktail_does(SURPRISE, cocktail_made(goods_mix(mix, 7), 3))); }
    assert_eq!(seen.into_iter().collect::<Vec<_>>(), (COCKTAIL..=LAST_COCKTAIL).filter(|k| *k != SURPRISE).collect::<Vec<_>>());
    // What is written in glasses that were saved when there were ten: the same as then.
    for does in 0..9u32 { assert_eq!(cocktail_does(SURPRISE, does << 10 | 3 << 8), COCKTAIL + does as u8); }
}

#[test]
fn the_two_newest_are_mixed_drunk_shown_and_saved_like_the_others() {
    let mut r = evening(2);
    for (k, kind) in [(0, FIVE_MINUTES), (1, PLEASANT)] {
        mix(&mut r, 1, kind, 95);
        let v = r.goods.hand(1).unwrap().ware.v;
        goods(&mut r, 1, json!({"op":"use"})).unwrap();
        assert_eq!((held(&r, 1), row(&r, 1)["glow"][0].clone()), (Some((kind, COCKTAIL_GULPS - 1)), json!(kind)));
        let kept = serde_json::to_value(r.goods_saved()).unwrap();
        let mut next = room(0);
        next.goods_load(serde_json::from_value(kept).unwrap());
        next.join(1, "guest 1".into()).unwrap();
        let ware = &next.goods.bags[&1].open.iter().find(|(w, _)| w.kind == kind).unwrap().0;
        assert_eq!((ware.uses, ware.v), (COCKTAIL_GULPS - 1, v), "of the two the {k}th");
        wait(&mut r, GLOW_SECONDS + 1.);
        assert_eq!(row(&r, 1)["glow"], 0);
    }
    assert_eq!(bar(&mut r, 1, json!({"op":"mix","kind":LAST_COCKTAIL + 1})).unwrap_err(), "invalid_cocktail");
}

#[test]
fn the_milk_of_the_moon_makes_light_feet_for_ten_seconds() {
    let mut r = evening(2);
    mix(&mut r, 1, MOON_MILK, 90);
    assert!(row(&r, 1).get("passive").is_none());
    goods(&mut r, 1, json!({"op":"use"})).unwrap();
    wait(&mut r, 1.);
    r.passives_tick();
    assert_eq!(row(&r, 1)["passive"], PASSIVE_LIGHTS_DIM);
    assert_eq!(r.passive(2), 0);
    // A sentence, a room or a game: it rests there.
    assert!(!r.players[&1].winged(), "only for a client that foresees it");
    r.players.get_mut(&1).unwrap().light = true;
    assert!(r.players[&1].winged());
    wait(&mut r, MOON_SECONDS);
    r.passives_tick();
    assert_eq!((row(&r, 1)["passive"].clone(), r.players[&1].winged()), (json!(0), false));
}

#[test]
fn a_coin_in_the_jar_rings_and_goes_to_whoever_keeps_the_bar() {
    let mut r = evening(2);
    let (mine, theirs) = (r.tokens(2), r.tokens(1));
    assert_eq!(bar(&mut r, 1, json!({"op":"tip"})).unwrap_err(), "own_jar");
    bar(&mut r, 2, json!({"op":"tip"})).unwrap();
    assert_eq!((r.tokens(2), r.tokens(1), r.bar.jar), (mine - 1, theirs + 1, 0));
    assert_eq!(r.snapshot()["bar"]["rang"], json!([1, 2]));
    // With nobody at work it waits for the next one.
    r.set_role(1, StageRole::Guest).unwrap();
    bar(&mut r, 2, json!({"op":"tip"})).unwrap();
    assert_eq!((r.tokens(1), r.bar.jar), (theirs + 1, 1));
    r.set_role(1, StageRole::Bartender).unwrap();
    for _ in 0..crate::ticks(1.) { r.tick += 1; r.bar_step(); }
    assert_eq!((r.tokens(1), r.bar.jar), (theirs + 2, 0));
    // Nobody tips what he has not got, nor from the street.
    while r.tokens(2) > 0 { bar(&mut r, 2, json!({"op":"tip"})).unwrap(); }
    assert_eq!(bar(&mut r, 2, json!({"op":"tip"})).unwrap_err(), "no_tokens");
    stand(&mut r, 2, 0., 0.);
    assert_eq!(bar(&mut r, 2, json!({"op":"tip"})).unwrap_err(), "out_of_reach");
}

#[test]
fn a_bartender_plays_like_a_guest_and_two_are_enough() {
    let mut r = evening(4);
    r.set_role(4, StageRole::Host).unwrap();
    assert!(StageRole::Bartender.plays());
    r.quest_command(4, QuestCommand::Deal { size: 2 }).unwrap();
    assert!(r.quest.teams.contains_key(&1), "dealt into a team like any guest");
    r.set_role(2, StageRole::Bartender).unwrap();
    assert_eq!(r.set_role(3, StageRole::Bartender).unwrap_err(), "bartenders_full");
    // His own again is no third one.
    r.set_role(2, StageRole::Bartender).unwrap();
    assert_eq!(row(&r, 1)["role"]["kind"], "bartender");
    assert!(r.role_primary(1).is_err());
    // The waistcoats are his alone and stay behind with the role.
    for preset in [BARTENDER_BLACK, BARTENDER_WINE] {
        assert_eq!(r.action(3, Action::Costume { preset }).unwrap_err(), "costume_role_required");
        r.action(1, Action::Costume { preset }).unwrap();
        assert_eq!(r.players[&1].costume, preset);
    }
    r.set_role(1, StageRole::Guest).unwrap();
    assert_eq!(r.players[&1].costume, 1);
    r.set_role(3, StageRole::Bartender).unwrap();
}

/// What a world from before the bar reads of a lost guest: the word for the role is one it must know.
#[derive(Deserialize)]
struct OldLost { role: OldRole, costume: u8, name: String }
#[derive(Deserialize, Debug, PartialEq)]
#[serde(rename_all = "snake_case")]
enum OldRole { Guest, Dj, Operator, Host, Jury }

#[test]
fn an_older_world_reads_the_save_and_this_one_knows_its_bartender_again() {
    let mut r = evening(4);
    r.set_role(3, StageRole::Jury).unwrap();
    r.action(1, Action::Costume { preset: BARTENDER_WINE }).unwrap();
    let saved = serde_json::to_string(&r.lost_saved()).unwrap();
    let old: Vec<OldLost> = serde_json::from_str(&saved).expect("an older world would refuse the whole side file");
    let of = |name: &str| old.iter().find(|l| l.name == name).unwrap();
    assert_eq!((&of("guest 1").role, of("guest 1").costume, &of("guest 3").role), (&OldRole::Guest, BARTENDER_WINE, &OldRole::Jury));
    // The server goes down and comes up.
    let mut next = room(0);
    next.lost_load(serde_json::from_str(&saved).unwrap());
    next.join_back(11, "guest 1".into(), Some("b".repeat(32)), Some(format!("{:032x}", 1))).unwrap();
    assert_eq!((next.players[&11].role.kind, next.players[&11].costume), (StageRole::Bartender, BARTENDER_WINE));
    // Two others keep the bar meanwhile: then he is a guest, in a guest's clothes.
    let mut full = room(0);
    for a in 21..=22 { full.join(a, format!("keeper {a}")).unwrap(); full.set_role(a, StageRole::Bartender).unwrap(); }
    full.lost_load(serde_json::from_str(&saved).unwrap());
    assert!(full.join_back(11, "guest 1".into(), Some("b".repeat(32)), Some(format!("{:032x}", 1))).unwrap(), "he is known again");
    assert_eq!(full.players[&11].role.kind, StageRole::Guest);
    assert_ne!(full.players[&11].costume, BARTENDER_WINE);
}

#[test]
fn a_restart_keeps_the_glasses_the_jar_and_the_switch() {
    let mut r = evening(3);
    r.set_role(3, StageRole::Host).unwrap();
    bar(&mut r, 3, json!({"op":"open","on":true})).unwrap();
    bar(&mut r, 2, json!({"op":"order","kind":60})).unwrap();
    mix(&mut r, 1, 60, 95);
    let v = r.goods.hand(1).unwrap().ware.v;
    bar(&mut r, 1, json!({"op":"serve","place":11})).unwrap();
    mix(&mut r, 1, 64, 95);
    goods(&mut r, 1, json!({"op":"use"})).unwrap();
    r.bar.jar = 4;
    let (kept, bars) = (serde_json::to_value(r.goods_saved()).unwrap(), serde_json::to_value(r.bar_saved()).unwrap());
    let mut next = room(0);
    next.goods_load(serde_json::from_value(kept.clone()).unwrap());
    next.bar_load(serde_json::from_value(bars).unwrap());
    assert_eq!((next.bar.self_service, next.bar.jar), (true, 4));
    for a in [1, 2] { next.join(a, format!("guest {a}")).unwrap(); }
    // The one on the counter is in the bag of whom it was made for, the begun one in the bag of who drank of it.
    let begun = |r: &Room, a: i32| r.goods.bags[&a].open.iter().map(|(w, _)| (w.kind, w.uses, w.v)).collect::<Vec<_>>();
    assert_eq!(begun(&next, 2), [(60, COCKTAIL_GULPS, v)]);
    assert_eq!((begun(&next, 1)[0].0, begun(&next, 1)[0].1), (64, COCKTAIL_GULPS - 1));
    // A world that has the goods but not the bar drops the unknown kind and keeps the rest: every ware says its kind by itself.
    assert!(kept["bags"]["guest 2"]["open"][0]["kind"] == 60);
    // And one without a word of the bar in its file starts with the bar closed.
    assert!(!serde_json::from_value::<SavedBar>(json!({})).unwrap().self_service);
}

#[test]
fn the_tower_is_built_once_and_has_a_glass_for_thirty() {
    let mut r = evening(40);
    r.set_role(40, StageRole::Host).unwrap();
    assert_eq!(bar(&mut r, 2, json!({"op":"tower"})).unwrap_err(), "bartender_required");
    bar(&mut r, 1, json!({"op":"tower"})).unwrap();
    assert_eq!(bar(&mut r, 1, json!({"op":"tower"})).unwrap_err(), "tower_stands");
    for a in 2..40 { let t = tower_at(); stand(&mut r, a, t[0] + (a % 5) as f32 * 0.4 - 0.8, t[2] + 1.); }
    assert_eq!(bar(&mut r, 2, json!({"op":"tower_take"})).unwrap_err(), "tower_fills");
    wait(&mut r, TOWER_FILLS);
    bar(&mut r, 2, json!({"op":"tower_take"})).unwrap();
    assert_eq!(bar(&mut r, 2, json!({"op":"tower_take"})).unwrap_err(), "tower_had");
    for a in 3..=31 { bar(&mut r, a, json!({"op":"tower_take"})).unwrap(); }
    assert_eq!(bar(&mut r, 32, json!({"op":"tower_take"})).unwrap_err(), "no_tower");
    assert_eq!(bar(&mut r, 1, json!({"op":"tower"})).unwrap_err(), "tower_once");
    // The host's word builds another.
    stand(&mut r, 40, 12.5, 0.5);
    bar(&mut r, 40, json!({"op":"tower"})).unwrap();
}

/// Sixty at the bar in the same minute: nobody is refused a drink because others have one, and what it costs on the wire.
#[test]
fn sixty_guests_hold_one_each_and_a_step_costs_little() {
    let mut r = evening(60);
    r.set_role(60, StageRole::Host).unwrap();
    bar(&mut r, 60, json!({"op":"open","on":true})).unwrap();
    for a in 2..=59 { bar(&mut r, a, json!({"op":"order","kind":60 + a % 12})).unwrap(); }
    let orders = r.snapshot()["bar_orders"].to_string().len();
    for a in 1..=60 { stand(&mut r, a, 10. + (a % 12) as f32 * 0.4, 2.4); mix(&mut r, a, COCKTAIL + (a % 12) as u8, 80); stand(&mut r, a, 10. + (a % 24) as f32 * 0.23, 0.5); }
    assert!((1..=60).all(|a| held(&r, a) == Some((COCKTAIL + (a % 12) as u8, COCKTAIL_GULPS))));
    for a in 1..=24 { let [x, _, z, _] = BAR_SPOTS.counter.places[a as usize - 1]; stand(&mut r, a, x, z - 0.8); bar(&mut r, a, json!({"op":"serve","place":a - 1})).unwrap(); }
    for a in 1..=4 { stand(&mut r, a, 10. + a as f32, 2.4); bar(&mut r, a, json!({"op":"mix","kind":60})).unwrap(); }
    stand(&mut r, 5, 11., 2.4);
    assert_eq!(bar(&mut r, 5, json!({"op":"mix","kind":60})).unwrap_err(), "bar_crowded");
    let full = r.snapshot()["bar"].to_string().len();
    r.bar.top = Default::default();
    let step = r.snapshot()["bar"].to_string().len();
    eprintln!("the bar on the wire: {full} bytes with 24 glasses and four who mix, {step} with four who mix alone, {orders} for 58 slips");
    assert!(full < 1400 && step < 260 && orders < 58 * 26, "{full} {step} {orders}");
}

/// RED_BAR=off: the world as it was before the bar, for a mod that goes by the word alone.
#[test]
fn switched_off_there_is_no_doorway_no_role_and_no_word_of_it() {
    // A save from an evening with the bar: its keeper, and a guest on one of its stools.
    let mut with = evening(3);
    let stool = SEATS_BEFORE_BAR + 1;
    let at = with.map.seats[stool].position;
    stand(&mut with, 2, at[0], at[2]);
    with.action(2, Action::Sit { seat: stool }).unwrap();
    with.bar.jar = 3;
    let (lost, bars) = (serde_json::to_string(&with.lost_saved()).unwrap(), serde_json::to_value(with.bar_saved()).unwrap());
    let word = |r: &Room| r.snapshot()["implemented"].as_array().unwrap().contains(&json!("bar"));
    assert!(word(&with));
    let (door, road) = (escape_plan().shelf.door, road_plan().land.clone());

    BAR_IN_TESTS.with(|b| b.set(Some(false)));
    let mut r = room(3);
    let raw: Value = serde_json::from_slice(include_bytes!("../data/cabaret.json")).unwrap();
    assert_eq!(r.map.seats.len(), raw["seats"].as_array().unwrap().len());
    assert!(r.map.colliders.iter().any(|b| b.name == "Side glass" && b.center[0] > 7.) && !r.map.colliders.iter().any(|b| b.name.starts_with("Bar ")));
    assert!(!word(&r) && r.snapshot().get("bar").is_none() && r.snapshot().get("bar_orders").is_none());
    assert_eq!(r.set_role(1, StageRole::Bartender).unwrap_err(), "bar_closed");
    assert_eq!(bar(&mut r, 1, json!({"op":"order","kind":60})).unwrap_err(), "bar_closed");
    assert!(!in_bar(Vector::new(12.5, 0., 0.)) && bar_ground(Vector::new(12.5, 0., 0.)));
    // What had made way for it is back.
    assert_ne!(escape_plan().shelf.door, door);
    assert_ne!(road_plan().land, road);
    // The save of that evening opens all the same: both come back, one as a guest, one without the stool; the jar is kept for the next time.
    r.lost_load(serde_json::from_str(&lost).unwrap());
    r.bar_load(serde_json::from_value(bars).unwrap());
    r.leave(1).unwrap();
    r.leave(2).unwrap();
    for (a, n) in [(11, 1), (12, 2)] { assert!(r.join_back(a, format!("guest {n}"), Some("b".repeat(32)), Some(format!("{n:032x}"))).unwrap(), "guest {n} is known again"); }
    assert_eq!((r.players[&11].role.kind, r.players[&12].seat, r.bar_saved().jar), (StageRole::Guest, None, 3));
    for _ in 0..20 { r.step(); }
    BAR_IN_TESTS.with(|b| b.set(None));
}
