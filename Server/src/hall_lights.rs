// The main hall's lighting (2.19): the host picks a scene for the hall, and the world keeps it, so every client and
// everybody who arrives later light the hall the same way; it is saved with the room and so survives a restart.
// The world only keeps the choice. Each client draws it (Mod/HallLightScenes.cs): what a scene does to the hall's lamps,
// the fade between scenes, and whether a film on the stage screen takes the hall to "cinema" for its length (when
// `screen_auto` is on, the client reads the world's own screen state: nothing here has to know about the screen).
// A 2.18 client ignores the key; a 2.19 client on a 2.18 world finds no key and keeps the evening's light.

/// A lighting scene of the hall, in the order the host's page lists them.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HallScene {
    /// The hall as it always was.
    #[default]
    Evening,
    Concert,
    Cinema,
    Dance,
    SlowDance,
    FullLight,
    /// 2.30.2: four more scenes. A client before 2.30.2 knows only the six above, so the world shows them each as the nearest
    /// of the six in `scene` and the scene itself in `look` (HallLights::snapshot), and saves the nearest of the six (a save
    /// the installed world can read; a restart brings the hall back in that scene). Only a world listing
    /// `hall_scenes_more` takes them.
    Disco,
    Club,
    Romance,
    Show,
}
impl HallScene {
    /// What a client that does not know this scene is told it is (and what is saved): the nearest of the first six.
    pub fn classic(self) -> HallScene {
        match self {
            HallScene::Disco | HallScene::Club => HallScene::Dance,
            HallScene::Romance => HallScene::SlowDance,
            HallScene::Show => HallScene::Concert,
            s => s,
        }
    }
}
/// The hall's light as the host has set it.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct HallLights {
    #[serde(default)]
    pub scene: HallScene,
    /// A film on the stage screen dims the hall to "cinema" while it plays.
    #[serde(default)]
    pub screen_auto: bool,
    /// The hall's own lamps, in percent of the scene's (HALL_BRIGHTNESS_MIN to 100).
    #[serde(default = "HallLights::full")]
    pub brightness: u8,
}
impl Default for HallLights {
    fn default() -> Self { Self { scene: HallScene::Evening, screen_auto: false, brightness: 100 } }
}
impl HallLights {
    fn full() -> u8 { 100 }
    /// Left out of a save when nothing was changed, so the save still loads on a world that has no hall lights.
    pub fn is_default(&self) -> bool { *self == Self::default() }
    /// As saved and as a client before 2.30.2 reads it: the scene as the nearest of the first six.
    pub fn classic(&self) -> HallLights { HallLights { scene: self.scene.classic(), ..*self } }
    /// The world's state key: `scene` one of the first six (what every client knows), `look` the 2.30.2 scene when it is one
    /// of the new ones (a 2.30.2 client draws that; an older one ignores the key).
    pub fn snapshot(&self) -> Value {
        let mut v = serde_json::to_value(self.classic()).unwrap_or(Value::Null);
        if self.scene.classic() != self.scene {
            v["look"] = serde_json::to_value(self.scene).unwrap_or(Value::Null);
        }
        v
    }
}
pub const HALL_BRIGHTNESS_MIN: u8 = 20;
/// Who may choose the hall's scene and how its lights follow the music (2.30: the DJ too, owner's decision of 17 Dec).
/// The screen switch and the brightness stay the host's.
pub const HALL_SCENE_ROLES: [StageRole; 2] = [StageRole::Host, StageRole::Dj];
/// How the hall's lights follow the music (2.30). Kept by the world for everybody, not saved: a restart is calm again,
/// so a save still loads on a world that has no such thing.
#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HallMusic {
    #[default]
    Calm,
    Lively,
    Off,
}
/// One change a second (the client keeps a host's quicker presses and sends the last of them when the second is up).
const HALL_LIGHTS_EVERY: u64 = crate::TICK_HZ as u64;
/// The hall's light in a room, and the tick of its last change (for the rate limit; not kept over a restart).
#[derive(Clone, Copy, Debug, Default)]
pub struct HallLightState {
    pub now: HallLights,
    changed: Option<u64>,
    pub music: HallMusic,
    music_changed: Option<u64>,
}
impl Room {
    /// The host, or the DJ for the scene alone (HALL_SCENE_ROLES). Any of the three may be given; what is not given stays
    /// as it is.
    fn hall_lights(&mut self, actor: i32, scene: Option<HallScene>, screen_auto: Option<bool>, brightness: Option<u8>) -> Result<()> {
        let role = self.players.get(&actor).ok_or("not_joined")?.role.kind;
        let host_only = screen_auto.is_some() || brightness.is_some();
        if if host_only { role != StageRole::Host } else { !HALL_SCENE_ROLES.contains(&role) } {
            return Err("host_required".into());
        }
        if scene.is_none() && screen_auto.is_none() && brightness.is_none() {
            return Err("invalid_hall_lights".into());
        }
        if brightness.is_some_and(|b| !(HALL_BRIGHTNESS_MIN..=100).contains(&b)) {
            return Err("invalid_brightness".into());
        }
        let mut next = self.hall.now;
        if let Some(s) = scene { next.scene = s; }
        if let Some(a) = screen_auto { next.screen_auto = a; }
        if let Some(b) = brightness { next.brightness = b; }
        if next == self.hall.now {
            return Ok(());
        }
        if self.hall.changed.is_some_and(|t| self.tick < t + HALL_LIGHTS_EVERY) {
            return Err("hall_lights_too_fast".into());
        }
        self.hall.now = next;
        self.hall.changed = Some(self.tick);
        self.revision += 1;
        Ok(())
    }
    /// The host or the DJ: how the hall's lights follow the music. One change a second.
    fn hall_music(&mut self, actor: i32, mode: HallMusic) -> Result<()> {
        if !HALL_SCENE_ROLES.contains(&self.players.get(&actor).ok_or("not_joined")?.role.kind) {
            return Err("host_required".into());
        }
        if mode == self.hall.music {
            return Ok(());
        }
        if self.hall.music_changed.is_some_and(|t| self.tick < t + HALL_LIGHTS_EVERY) {
            return Err("hall_lights_too_fast".into());
        }
        self.hall.music = mode;
        self.hall.music_changed = Some(self.tick);
        self.revision += 1;
        Ok(())
    }
    fn hall_music_snapshot(&self) -> Value {
        serde_json::to_value(self.hall.music).unwrap_or(Value::Null)
    }
    fn hall_lights_snapshot(&self) -> Value {
        self.hall.now.snapshot()
    }
}
impl Room {
    fn hall_lights_restore(&mut self, saved: HallLights) -> Result<()> {
        if !(HALL_BRIGHTNESS_MIN..=100).contains(&saved.brightness) {
            return Err("invalid_saved_hall_lights".into());
        }
        self.hall = HallLightState { now: saved.classic(), ..HallLightState::default() };
        Ok(())
    }
}
