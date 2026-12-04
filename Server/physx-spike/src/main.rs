//! 2.19 physics spike: the native world's physics in PhysX 4.1 (Unity's engine, set up as Unity sets it up from
//! the game's settings) beside the Rapier world the server runs now. Not part of the world binary.
//!
//!   red-physx-spike cases <out dir> [facts.json]   the comparison scenarios, CSV per body per engine, and a
//!                                                  bit-for-bit replay check of the PhysX run
//!   red-physx-spike estate <cabaret.json>          the estate's static colliders in both engines: cooking time, a
//!                                                  crate dropped on the hall floor and one slid across the pond
//!   red-physx-spike bench <cabaret.json> [players] [props]   step cost of a full room in both engines
mod cases;
mod estate;
mod px;

fn main() {
    let args: Vec<String> = std::env::args().collect();
    match args.get(1).map(String::as_str) {
        Some("cases") => {
            let out = args.get(2).map(String::as_str).unwrap_or("/tmp/physx-spike/cases");
            let facts = args.get(3).map(String::as_str).unwrap_or("/tmp/physx-spike/stock/facts.json");
            let stock = cases::Stock::from_facts(facts);
            eprintln!("stock: {stock:?}");
            let (r, rs) = cases::rapier();
            cases::write(out, "rapier", &r);
            let settings = px::Settings::unity();
            let (p, ps) = cases::physx(&stock, settings);
            cases::write(out, "physx", &p);
            // The same scene built again from nothing must replay to the last bit.
            let (p2, _) = cases::physx(&stock, settings);
            let (r2, _) = cases::rapier();
            println!(
                "cases: rapier {} bodies {:.1} ms; physx {} bodies {:.1} ms; replay physx {} ({:016x} / {:016x}), rapier {}",
                r.len(),
                rs * 1e3,
                p.len(),
                ps * 1e3,
                if cases::digest(&p) == cases::digest(&p2) { "identical" } else { "DIFFERS" },
                cases::digest(&p),
                cases::digest(&p2),
                if cases::digest(&r) == cases::digest(&r2) { "identical" } else { "DIFFERS" },
            );
        }
        Some("estate") => estate::estate(&args[2]),
        Some("bench") => estate::bench(
            &args[2],
            args.get(3).and_then(|s| s.parse().ok()).unwrap_or(60),
            args.get(4).and_then(|s| s.parse().ok()).unwrap_or(160),
        ),
        _ => eprintln!("usage: red-physx-spike cases <out> [facts.json] | estate <cabaret.json> | bench <cabaret.json> [players] [props]"),
    }
}
