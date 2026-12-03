//! One line a step for the client's port of the motor to be held against (the private prediction
//! probe replays the same keys): mixed ticks, turns of the view, sprints, crouches, slides and air.
use red_native_world::motor::{Drive, Motor};
fn main() {
    let mut m = Motor::default();
    for i in 0..2400 {
        let dt = match i % 4 { 0 => 1. / 30., 1 => 1. / 60., 2 => 1. / 144., _ => 1. / 240. };
        let phase = i / 100;
        let keys = match phase % 5 { 0 => [1., 0.], 1 => [0., 1.], 2 => [-0.6, 0.8], 3 => [0., 1.], _ => [0., 0.] };
        let drive = Drive {
            keys,
            yaw: (phase * 37 % 360) as f32 + if phase % 3 == 0 { (i % 100) as f32 * 1.5 } else { 0. },
            crouch: phase % 7 == 3 || phase % 7 == 4,
            sprint: phase % 7 == 2 || phase % 7 == 3 || phase % 11 == 5,
            grounded: phase % 13 != 6,
            ice: false,
        };
        let d = m.advance(drive, dt);
        println!("{}", serde_json::json!({"d":d,"s":m.state}));
    }
}
