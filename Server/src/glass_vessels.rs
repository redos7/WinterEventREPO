// The bar's twelve glasses as vessels that pour (pour.rs): the inner wall and the level as the mod draws them (Mod/CocktailShapes.cs, GlassShape.All;
// a test reads it), a quarter larger than their outlines, as they are drawn. And the cylinder each is for the solver.

/// So much larger than its outline a glass is.
const GLASS_DRAWN: f32 = 1.25;
/// Out of the outline's millimetres.
const fn glass_wall<const N: usize>(mm: [(f32, f32); N]) -> [(f32, f32); N] {
    let mut out = mm;
    let mut i = 0;
    while i < N {
        out[i] = (mm[i].0 * 0.001 * GLASS_DRAWN, mm[i].1 * 0.001 * GLASS_DRAWN);
        i += 1;
    }
    out
}

/// Coupe.
static GLASS_WALL_0: [(f32, f32); 7] = glass_wall([(100., 0.), (101., 10.5), (105., 20.5), (112., 32.5), (121.5, 42.5), (134., 47.4), (148.8, 48.9)]);
/// Highball.
static GLASS_WALL_1: [(f32, f32); 6] = glass_wall([(12., 0.), (12.3, 23.5), (14.5, 27.5), (20., 29.), (60., 30.2), (151.8, 32.2)]);
/// Flute.
static GLASS_WALL_2: [(f32, f32); 7] = glass_wall([(92., 0.), (93.5, 5.), (100., 10.5), (125., 19.6), (160., 23.5), (200., 23.2), (225.8, 22.1)]);
/// Punch cup.
static GLASS_WALL_3: [(f32, f32); 6] = glass_wall([(8.5, 0.), (9., 14.), (13., 24.5), (25., 38.5), (45., 43.), (72.8, 44.)]);
/// Nick and nora.
static GLASS_WALL_4: [(f32, f32); 7] = glass_wall([(86., 0.), (87., 7.), (91., 13.5), (98., 20.5), (112., 28.4), (130., 30.8), (155.8, 30.4)]);
/// Hurricane.
static GLASS_WALL_5: [(f32, f32); 9] = glass_wall([(26., 0.), (27., 8.), (34., 18.5), (51., 31.2), (75., 35.3), (105., 30.4), (135., 25.4), (165., 28.), (205.8, 34.8)]);
/// Tumbler.
static GLASS_WALL_6: [(f32, f32); 6] = glass_wall([(13.5, 0.), (13.8, 28.5), (16.5, 34.), (23., 36.6), (50., 38.5), (88.8, 40.9)]);
/// Copper mug.
static GLASS_WALL_7: [(f32, f32); 5] = glass_wall([(4., 0.), (4.5, 30.), (10., 36.5), (45., 39.7), (85.8, 38.8)]);
/// Glass boot.
static GLASS_WALL_8: [(f32, f32); 7] = glass_wall([(8., 0.), (8.5, 20.), (14., 25.), (40., 25.), (62., 23.6), (95., 26.), (138.8, 30.8)]);
/// Tiki of ice.
static GLASS_WALL_9: [(f32, f32); 5] = glass_wall([(16., 0.), (16.5, 24.), (22., 28.5), (70., 30.5), (125.8, 29.)]);
/// Round mug.
static GLASS_WALL_10: [(f32, f32); 8] = glass_wall([(5.5, 0.), (6., 16.), (10., 26.), (18., 35.), (32., 40.2), (48., 39.8), (62., 37.2), (76.8, 36.6)]);
/// Sling.
static GLASS_WALL_11: [(f32, f32); 7] = glass_wall([(21., 0.), (22., 7.5), (29., 16.5), (47., 21.8), (90., 24.5), (140., 26.5), (186.8, 28.8)]);
pub(crate) static GLASS_VESSELS: [Vessel; 12] = [
    Vessel { level: 0.1385 * GLASS_DRAWN, lip: 148.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_0 },
    Vessel { level: 0.1290 * GLASS_DRAWN, lip: 151.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_1 },
    Vessel { level: 0.1980 * GLASS_DRAWN, lip: 225.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_2 },
    Vessel { level: 0.0500 * GLASS_DRAWN, lip: 72.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_3 },
    Vessel { level: 0.1400 * GLASS_DRAWN, lip: 155.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_4 },
    Vessel { level: 0.1740 * GLASS_DRAWN, lip: 205.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_5 },
    Vessel { level: 0.0640 * GLASS_DRAWN, lip: 88.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_6 },
    Vessel { level: 0.0760 * GLASS_DRAWN, lip: 85.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_7 },
    Vessel { level: 0.1220 * GLASS_DRAWN, lip: 138.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_8 },
    Vessel { level: 0.1060 * GLASS_DRAWN, lip: 125.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_9 },
    Vessel { level: 0.0600 * GLASS_DRAWN, lip: 76.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_10 },
    Vessel { level: 0.1600 * GLASS_DRAWN, lip: 186.8 * 0.001 * GLASS_DRAWN, wall: &GLASS_WALL_11 },
];
/// Its height and its widest radius outside (mm of the outline).
const GLASS_OUTLINE: [(f32, f32); 12] = [(148., 50.2), (151., 33.7), (225., 34.5), (72., 46.2), (155., 35.), (205., 37.5), (88., 43.), (85., 41.5), (138., 32.5), (125., 40.5), (76., 43.), (186., 30.5)];
/// Half the height and the radius of the cylinder it is for the solver.
pub(crate) fn glass_shape(cocktail: usize) -> (f32, f32) {
    let (height, radius) = GLASS_OUTLINE[cocktail];
    (height * 0.001 * GLASS_DRAWN / 2., radius * 0.001 * GLASS_DRAWN)
}
pub(crate) static GLASS_POURS: std::sync::LazyLock<[Pours; 12]> = std::sync::LazyLock::new(|| std::array::from_fn(|k| GLASS_VESSELS[k].pours()));

#[cfg(test)]
mod glass_vessel_tests {
    use super::*;
    /// The mod's own table: one glass, one shape.
    #[test]
    fn the_glasses_are_the_ones_the_mod_draws() {
        let source = include_str!("../../Mod/CocktailShapes.cs");
        assert!(source.contains("internal const float Drawn = 1.25f;"), "as large as the mod draws them");
        let numbers = |s: &str| -> Vec<f32> { s.split(',').map(|n| n.trim().trim_end_matches('f').parse().unwrap()).collect() };
        let rows: Vec<&str> = source.split("new GlassShape(\"").skip(1).collect();
        assert_eq!(rows.len(), 12);
        for (k, row) in rows.iter().enumerate() {
            let level: f32 = row.split(',').nth(1).unwrap().trim().trim_end_matches('f').parse().unwrap();
            let mut lists = row.split("new float[] {").skip(1).map(|l| numbers(l.split('}').next().unwrap()));
            let (outline, inside) = (lists.next().unwrap(), lists.next().unwrap());
            let v = &GLASS_VESSELS[k];
            let near = |a: f32, b: f32| (a - b).abs() < 1e-6;
            assert!(near(v.level, level * GLASS_DRAWN), "glass {k}: level");
            assert_eq!(v.wall.len() * 2, inside.len(), "glass {k}");
            for (w, mm) in v.wall.iter().zip(inside.chunks(2)) {
                assert!(near(w.0, mm[0] * 0.001 * GLASS_DRAWN) && near(w.1, mm[1] * 0.001 * GLASS_DRAWN), "glass {k}: {w:?} is not {mm:?}");
            }
            assert!(near(v.lip, v.wall.last().unwrap().0), "glass {k}: the lip is the top of the wall");
            let (half, radius) = glass_shape(k);
            let widest = outline.chunks(2).map(|p| p[1]).fold(0., f32::max);
            assert!(near(half * 2., outline[outline.len() - 2] * 0.001 * GLASS_DRAWN) && near(radius, widest * 0.001 * GLASS_DRAWN), "glass {k}: its cylinder");
            // (PropDef::valid: nothing thinner than five centimetres.)
            assert!(half * 2. >= 0.05 && radius * 2. >= 0.05, "glass {k} is big enough for a prop");
        }
    }
    #[test]
    fn a_served_glass_stands_full_and_pours_to_what_its_lean_keeps() {
        for (k, p) in GLASS_POURS.iter().enumerate() {
            assert!(p.holds(0.) > 1. && p.holds(std::f32::consts::PI) < 0.001, "glass {k}: {} {}", p.holds(0.), p.holds(std::f32::consts::PI));
            assert_eq!(p.flow(1., 0.), 0., "glass {k} stands and runs");
            let first = (0..720).map(|a| a as f32 / 4.).find(|a| p.flow(1., a.to_radians()) > 0.).unwrap();
            // (A walk leans a held one by a few degrees.)
            assert!(first > 5., "glass {k} runs over at {first} degrees");
            eprintln!("GLASS {k}: {:.0} ml, runs from {first} deg, keeps at 20/40/60/80: {:.2} {:.2} {:.2} {:.2}", p.full * 1e6, p.holds(20f32.to_radians()), p.holds(40f32.to_radians()), p.holds(60f32.to_radians()), p.holds(80f32.to_radians()));
            for lean in [30f32, 50., 70., 95., 170.] {
                let lean = lean.to_radians();
                let (mut amount, mut lost) = (1f32, 0f32);
                for _ in 0..(12 * TICK_HZ) {
                    let out = p.runs(amount, lean, 1. / TICK_HZ as f32);
                    amount -= out;
                    lost += out;
                }
                assert!((amount + lost - 1.).abs() < 1e-4 && amount >= p.holds(lean).min(1.) - 1e-4, "glass {k} at {:.0}: {amount}", lean.to_degrees());
                assert!(amount <= p.holds(lean) + POUR_CLING * p.mouth / p.full + 0.03, "glass {k} at {:.0} keeps {amount}, should {}", lean.to_degrees(), p.holds(lean));
            }
        }
    }
}
