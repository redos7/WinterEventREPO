//! The stock game's walking, as its own controller does it (v0.5.4, measured): intent in fixed 20 ms
//! steps whatever the tick, two smoothings in the player's own frame, an impulse on a body of mass 2.
//!
//! The first two stages are the controller's `VelocityRelativeNew` and `VelocityRelative`. They live
//! in the frame of the player's view, so they turn with the mouse at once; only the last stage, the
//! body's real velocity, has inertia in the world (it closes half the gap every step). A motor that
//! smooths everything in the world's frame turns a fifth of a second late, like skating.
//!
//! Sprinting ramps from 2 to 5 m/s over five steps. Crouching within half a second of a sprint is a
//! slide: the sprint's velocity is carried on for half a second, fading, on top of the crawl.
pub const STEP: f32 = 0.02;
/// On ice the body's velocity closes this much of the gap to what the legs ask for every step, not half
/// of it: getting going and turning take a good half-second. (A thing of our own; the stock game has no ice.)
pub const ICE_GAIN: f32 = 0.035;
/// And with nothing asked of it, the body keeps this much of its speed every step: it glides on for a
/// couple of metres from a walk and half a dozen from a run.
pub const ICE_GLIDE: f32 = 0.985;
pub const STATE: usize = 18;
#[derive(Clone, Debug)]
pub struct Motor {
    /// 0,1 intent and 2,3 filtered (the view's frame: x right, z forward); 4,5 velocity (world);
    /// 6 sprint ramp; 7 phase within a step; 8 idle; 9,10 slide as it began and 11,12 as it fades
    /// (view's frame); 13 slide time left; 14 time since sprinting left; 15 can slide; 16 sprinting;
    /// 17 time before a body that stopped being driven stops being "moving".
    pub state: [f32; STATE],
}
impl Default for Motor {
    fn default() -> Self {
        let mut state = [0.; STATE];
        state[8] = 1.;
        Self { state }
    }
}
/// What a step is given: the keys in the view's frame, where the view points, and how the body stands.
#[derive(Clone, Copy, Debug, Default)]
pub struct Drive {
    pub keys: [f32; 2],
    /// Degrees, clockwise from +z seen from above (Unity's yaw).
    pub yaw: f32,
    pub crouch: bool,
    pub sprint: bool,
    pub grounded: bool,
    /// Standing on ice.
    pub ice: bool,
}
impl Motor {
    /// Nothing asked of the legs (the stock VelocityIdle): the body is let alone and its Idle material holds it.
    pub fn idle(&self) -> bool {
        self.state[8] > 0.
    }
    pub fn sliding(&self) -> bool {
        self.state[13] > 0.
    }
    pub fn sprinting(&self) -> bool {
        self.state[16] > 0.
    }
    /// Advances by `dt` and returns how far the body is carried over the ground (world x, z).
    pub fn advance(&mut self, drive: Drive, mut dt: f32) -> [f32; 2] {
        let mut displacement = [0.; 2];
        let (sin, cos) = drive.yaw.to_radians().sin_cos();
        let s = &mut self.state;
        while dt > 0.000001 {
            let h = dt.min(STEP - s[7]);
            for k in 0..2 {
                displacement[k] += s[4 + k] * h;
            }
            s[7] += h;
            dt -= h;
            if s[7] < STEP - 0.000001 {
                continue;
            }
            s[7] = 0.;
            let keys = drive.keys;
            let pressed = keys[0] * keys[0] + keys[1] * keys[1] > 0.01;
            let speed = (s[4] * s[4] + s[5] * s[5]).sqrt();
            // Sprinting begins only once the body is moving, and goes on while the key is held.
            if drive.sprint && !drive.crouch {
                if speed > 0.01 {
                    s[16] = 1.;
                    s[14] = 0.5;
                }
            } else {
                if s[14] > 0. {
                    s[14] -= STEP;
                    if s[14] <= 0. {
                        s[14] = 0.;
                        s[15] = 0.;
                    }
                }
                s[6] = 0.;
                s[16] = 0.;
            }
            if drive.crouch {
                s[16] = 0.;
            }
            if !pressed {
                s[6] = 0.;
            }
            let mut want = [0.; 2];
            if s[16] > 0. {
                let pace = 2. + 3. * s[6];
                s[6] = (s[6] + 10. * STEP).min(1.);
                for k in 0..2 {
                    want[k] = keys[k] * pace;
                    s[9 + k] = want[k];
                    s[11 + k] = want[k];
                }
                s[15] = 1.;
                s[13] = 0.;
            } else if drive.crouch {
                if s[15] > 0. {
                    s[15] = 0.;
                    s[13] = 0.5;
                }
                if s[13] > 0. {
                    for k in 0..2 {
                        want[k] += s[11 + k];
                        s[11 + k] -= s[9 + k] * STEP;
                    }
                    s[13] = (s[13] - STEP).max(0.);
                }
                for k in 0..2 {
                    want[k] += keys[k];
                }
            } else {
                for k in 0..2 {
                    want[k] = keys[k] * 2.;
                }
                s[13] = 0.;
            }
            for k in 0..2 {
                s[k] = if s[8] > 0. { want[k] } else { s[k] + (want[k] - s[k]) * 0.2 };
            }
            if s[0] * s[0] + s[1] * s[1] > 0.01 {
                s[8] = 0.;
                for k in 0..2 {
                    s[2 + k] += (s[k] - s[2 + k]) * 0.2;
                }
                // Out of the view's frame into the world, and half of the way there.
                let world = [s[2] * cos + s[3] * sin, -s[2] * sin + s[3] * cos];
                let gain = if drive.ice && drive.grounded { ICE_GAIN } else { 0.5 };
                for k in 0..2 {
                    s[4 + k] += (world[k] - s[4 + k]) * gain;
                }
                s[17] = 0.1;
            } else {
                s[8] = 1.;
                s[2] = 0.;
                s[3] = 0.;
                // Nothing drives the body now. On the ground its own friction stops it within a step;
                // in the air it keeps what little it had.
                if drive.grounded && drive.ice {
                    // On ice nothing stops it at once.
                    s[4] *= ICE_GLIDE;
                    s[5] *= ICE_GLIDE;
                    if s[4] * s[4] + s[5] * s[5] < 0.0025 {
                        s[4] = 0.;
                        s[5] = 0.;
                    }
                } else if drive.grounded {
                    s[4] = 0.;
                    s[5] = 0.;
                }
                if s[17] > 0. {
                    s[17] -= STEP;
                    if s[17] <= 0. {
                        s[17] = 0.;
                        s[16] = 0.;
                    }
                }
            }
        }
        displacement
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    fn keys(x: f32, z: f32, sprint: bool) -> Drive {
        Drive { keys: [x, z], sprint, grounded: true, ..Default::default() }
    }
    #[test]
    fn stock_curve_and_partition() {
        // The same keys cut into ticks of a thirtieth and of a hundred-and-twentieth go the same way.
        let (mut a, mut b) = (Motor::default(), Motor::default());
        let (mut xa, mut xb) = (0., 0.);
        for i in 0..300 {
            let d = if i < 90 { 1. } else if i < 180 { -1. } else { 0. };
            xa += a.advance(keys(d, 0., i < 60), 1. / 30.)[0];
            for _ in 0..4 {
                xb += b.advance(keys(d, 0., i < 60), 1. / 120.)[0];
            }
            assert!((xa - xb).abs() < 0.001);
            assert!((a.state[4] - b.state[4]).abs() < 0.001);
        }
        assert!(a.state[4].abs() < 0.001);
    }
    #[test]
    fn ice_is_slow_to_start_and_slow_to_stop() {
        let on = |x: f32, sprint: bool| Drive { keys: [x, 0.], sprint, grounded: true, ice: true, ..Default::default() };
        let (mut m, mut dry) = (Motor::default(), Motor::default());
        // Half a second of walking: the dry body is at its pace, the one on ice is little more than half-way.
        for _ in 0..25 {
            m.advance(on(1., false), STEP);
            dry.advance(keys(1., 0., false), STEP);
        }
        assert!(dry.state[4] > 1.9 && m.state[4] > 0.5 && m.state[4] < 1.3, "{} {}", dry.state[4], m.state[4]);
        // Given time it walks as fast as anywhere.
        for _ in 0..250 {
            m.advance(on(1., false), STEP);
        }
        assert!((m.state[4] - 2.).abs() < 0.02, "{}", m.state[4]);
        // Keys let go: it glides between two and three metres and stops for good.
        let mut far = 0.;
        for _ in 0..500 {
            far += m.advance(on(0., false), STEP)[0];
        }
        assert!(far > 2. && far < 3. && m.state[4] == 0., "glided {far}, speed {}", m.state[4]);
        // From a run, half a dozen metres; and whatever the tick, the same way.
        let (mut a, mut b) = (Motor::default(), Motor::default());
        let (mut xa, mut xb) = (0., 0.);
        for i in 0..600 {
            let d = if i < 240 { on(1., true) } else { on(0., false) };
            xa += a.advance(d, 1. / 30.)[0];
            for _ in 0..4 {
                xb += b.advance(d, 1. / 120.)[0];
            }
            if i == 239 {
                assert!(a.state[4] > 4.8, "ran at {}", a.state[4]);
                far = xa;
            }
        }
        assert!((xa - xb).abs() < 0.002 && xa - far > 5.5 && xa - far < 7.5, "glided {} ({} against {})", xa - far, xa, xb);
        // Turning on ice: a second after the keys ask for the other way, it is still going the first.
        let mut t = Motor::default();
        for _ in 0..300 {
            t.advance(on(1., true), STEP);
        }
        for _ in 0..25 {
            t.advance(on(-1., true), STEP);
        }
        assert!(t.state[4] > 0.5, "turned in half a second: {}", t.state[4]);
    }
    #[test]
    fn measured_walk_and_sprint_speed() {
        let mut m = Motor::default();
        for _ in 0..150 {
            m.advance(keys(0., 1., false), 1. / 30.);
        }
        assert!((m.state[5] - 2.).abs() < 0.001);
        for _ in 0..60 {
            m.advance(keys(0., 1., true), 1. / 30.);
        }
        assert!((m.state[5] - 5.).abs() < 0.001);
    }
    #[test]
    fn the_stock_start_and_stop_curves() {
        // From the game's own controller, step by step (its 50 a second): walking off from rest
        // 0.200, 0.460, 0.730, 0.999 ... is not this motor (that is the sprint, below); a walk is at
        // 0.95, 1.64, 1.88, 1.96 m/s after four, nine, fourteen and nineteen steps, and at rest 0.3 s
        // after the key is let go.
        let mut m = Motor::default();
        let mut seen = vec![];
        for step in 1..=19 {
            m.advance(keys(0., 1., false), STEP);
            if step % 5 == 4 {
                seen.push(m.state[5]);
            }
        }
        for (got, want) in seen.iter().zip([0.95, 1.64, 1.88, 1.96]) {
            assert!((got - want).abs() < 0.01, "walk start {seen:?}");
        }
        // Sprinting off from rest, the first twelve steps of the game's own trace.
        let mut m = Motor::default();
        for want in [0.200, 0.460, 0.730, 0.999, 1.269, 1.549, 1.844, 2.149, 2.453, 2.746, 3.023, 3.279] {
            m.advance(keys(0., 1., true), STEP);
            assert!((m.state[5] - want).abs() < 0.006, "sprint start: {} for {want}", m.state[5]);
        }
        for _ in 0..100 {
            m.advance(keys(0., 1., false), STEP);
        }
        let mut stopped = 0;
        for step in 1..=30 {
            m.advance(keys(0., 0., false), STEP);
            if m.state[5] == 0. && stopped == 0 {
                stopped = step;
            }
        }
        assert!((13..=16).contains(&stopped), "a walk stops in about 0.3 s, took {stopped} steps");
    }
    #[test]
    fn the_view_turns_the_run_at_once() {
        // Running north at full speed, the view swings to the east. The stock body is going east at
        // better than nine tenths of its speed three steps later; smoothed in the world's frame it
        // would still be going mostly north.
        let mut m = Motor::default();
        for _ in 0..100 {
            m.advance(Drive { keys: [0., 1.], sprint: true, grounded: true, ..Default::default() }, STEP);
        }
        assert!((m.state[5] - 5.).abs() < 0.01 && m.state[4].abs() < 0.01);
        for _ in 0..3 {
            m.advance(Drive { keys: [0., 1.], yaw: 90., sprint: true, grounded: true, ..Default::default() }, STEP);
        }
        assert!(m.state[4] > 4.3 && m.state[5] < 0.7, "after 60 ms: east {} north {}", m.state[4], m.state[5]);
    }
    #[test]
    fn crouching_out_of_a_sprint_is_a_slide() {
        let mut m = Motor::default();
        for _ in 0..100 {
            m.advance(keys(0., 1., true), STEP);
        }
        // The game's own trace: the body gains a little (5.37 m/s at 0.2 s), is still above 4.4 m/s
        // when the slide ends at half a second, and is crawling at 1 m/s a second after it began.
        let crouched = Drive { keys: [0., 1.], crouch: true, grounded: true, ..Default::default() };
        let mut peak: f32 = 0.;
        let mut travelled = 0.;
        for step in 1..=25 {
            travelled += m.advance(crouched, STEP)[1];
            peak = peak.max(m.state[5]);
            assert!(m.sliding() == (step < 25), "the slide lasts half a second (step {step})");
        }
        assert!((5.25..5.5).contains(&peak), "peak of the slide {peak}");
        assert!((4.3..4.75).contains(&m.state[5]), "speed as the slide ends {}", m.state[5]);
        for _ in 0..25 {
            travelled += m.advance(crouched, STEP)[1];
        }
        assert!((m.state[5] - 1.).abs() < 0.15, "a second after: {}", m.state[5]);
        assert!((3.2..4.0).contains(&travelled), "ground covered in that second {travelled}");
        // Crouching a second after the sprint ended is only a crouch.
        let mut m = Motor::default();
        for _ in 0..100 {
            m.advance(keys(0., 1., true), STEP);
        }
        for _ in 0..50 {
            m.advance(keys(0., 1., false), STEP);
        }
        m.advance(crouched, STEP);
        assert!(!m.sliding());
    }
}
