//! Private, opt-in photo booth saves. Only the last successful shutter stamp
//! per guest goes into a snapshot. No image bytes enter the checkpoint.
use super::{Result, Room, photobooth};
use serde::{Deserialize, Serialize};
use serde_json::{Value, json};
use std::{
    collections::BTreeMap,
    fs::{self, DirBuilder, OpenOptions},
    io::{self, Write},
    os::unix::fs::{DirBuilderExt, MetadataExt, OpenOptionsExt},
    path::{Path, PathBuf},
    sync::{
        Arc,
        mpsc::{self, Receiver, SyncSender},
    },
    thread::{self, JoinHandle},
    time::{SystemTime, UNIX_EPOCH},
};

pub(super) const KEY: &str = "StarlightCabaret.photo.upload";
const CHUNK: usize = 2700;
const MAX_BYTES: usize = 512 * 1024;
const MAX_FILES: usize = 2048;
const MAX_PENDING: usize = 16; // per room, 8 MiB total
const TTL: u64 = crate::ticks(65.);

#[derive(Serialize)]
struct Caption {
    names: Vec<String>,
    heads: Vec<[i32; 2]>,
    taken_at: u64,
}

pub(super) struct Exposure {
    stamp: i32,
    guests: Vec<Guest>,
    taken_at: u64,
}

struct Guest {
    actor: i32,
    name: String,
    /// Body centre relative to the map origin, as `photobooth::on_rug` takes it.
    pos: super::Vector,
    pose: Pose,
    left: bool,
}

#[derive(Clone, Copy, PartialEq, Debug)]
pub(super) enum Pose {
    Standing,
    Crouched,
    Tumbling,
}

/// Hint [0,0,0]: the client listed every guest it can see in the print, and
/// a guest without a hint of their own is not in the picture. Photon actors
/// start at 1, and older worlds ignore a hint for an unknown actor.
const ROSTER: [i32; 3] = [0, 0, 0];

impl Guest {
    fn new(actor: i32, name: &str, pos: super::Vector, pose: Pose) -> Self {
        Self {
            actor,
            name: display_name(name),
            pos,
            pose,
            left: false,
        }
    }

    /// The stock body stands 0.85 m over its feet (0.5 m crouched); a bare
    /// robot's crown is 1.7 m up standing, ~1.2 m crouched (stand, 2.34.24). The
    /// server knows the pose but not the costume, so it assumes a bare
    /// head; the far edge of the head projects highest under the pitch.
    fn estimate(&self) -> [i32; 2] {
        let top = match self.pose {
            Pose::Standing => 0.85,
            Pose::Crouched => 0.7,
            Pose::Tumbling => 0.5,
        };
        let [x, y] = photobooth::project(self.pos + super::Vector::new(0., top, -0.12));
        [
            x.round().clamp(0., 1599.) as i32,
            y.round().clamp(0., 1199.) as i32,
        ]
    }

    // The client projects the drawn costume (hats, hair, crouches) through
    // the same lens. Take that point when it plausibly belongs to this body:
    // inside the picture, within a broad arm's reach left or right of it and
    // above its feet. A client draws others slightly behind their bodies.
    fn position(&self, hints: &[[i32; 3]]) -> [i32; 2] {
        let mut found = hints.iter().filter(|h| h[0] == self.actor);
        if let Some(&[_, x, y]) = found.next()
            && found.next().is_none()
            && (0..1600).contains(&x)
            && (0..1200).contains(&y)
        {
            let feet = self.pos
                - super::Vector::Y
                    * match self.pose {
                        Pose::Standing => 0.85,
                        _ => 0.5,
                    };
            let [px, ground] = photobooth::project(feet);
            if (x as f32 - px).abs() <= 360. && (y as f32) <= ground + 40. {
                return [x, y];
            }
        }
        self.estimate()
    }
}

impl Exposure {
    fn caption(&self, hints: &[Value]) -> Arc<Caption> {
        let hints: Vec<_> = hints
            .iter()
            .filter_map(|h| <[i32; 3]>::deserialize(h).ok())
            .collect();
        let roster = hints.contains(&ROSTER);
        let (names, heads) = self
            .guests
            .iter()
            .filter(|g| !roster || hints.iter().any(|h| h[0] == g.actor))
            .map(|g| (g.name.clone(), g.position(&hints)))
            .unzip();
        Arc::new(Caption {
            names,
            heads,
            taken_at: self.taken_at,
        })
    }
}

struct Job {
    caption: Arc<Caption>,
    bytes: Vec<u8>,
    done: SyncSender<bool>,
}

/// One disk worker shared by all rooms. The private state directory already
/// has an exclusive process lock. Drain accepted jobs on an orderly shutdown.
pub(crate) struct Writer {
    tx: Option<SyncSender<Job>>,
    thread: Option<JoinHandle<()>>,
}

impl Writer {
    pub(crate) fn start(dir: PathBuf) -> io::Result<Arc<Self>> {
        match DirBuilder::new().mode(0o700).create(&dir) {
            Err(e) if e.kind() != io::ErrorKind::AlreadyExists => return Err(e),
            _ => {}
        }
        let meta = fs::symlink_metadata(&dir)?;
        if !meta.is_dir() || meta.uid() != unsafe { libc::geteuid() } || meta.mode() & 0o077 != 0 {
            return Err(io::Error::other("unsafe photo directory"));
        }
        // One slot per image and its matching caption. Count any interrupted
        // write too, and bound the initial directory scan.
        let mut slots = MAX_FILES;
        for (n, entry) in fs::read_dir(&dir)?.enumerate() {
            if entry?.path().extension().is_none_or(|e| e != "json") {
                slots -= 1;
            }
            if slots == 0 || n + 1 >= MAX_FILES * 2 {
                return Err(io::Error::other("photo directory full"));
            }
        }
        let (tx, rx) = mpsc::sync_channel::<Job>(32);
        let thread = thread::Builder::new()
            .name("photo-archive".into())
            .spawn(move || {
                for job in rx {
                    let mut saved = false;
                    if slots > 0 && jpeg::valid(&job.bytes) {
                        match write_photo(&dir, slots, &job) {
                            Ok(()) => {
                                saved = true;
                                slots -= 1;
                                if slots == 0 {
                                    eprintln!("photo_archive_full");
                                }
                            }
                            Err(e) => eprintln!("photo_archive_write: {e}"),
                        }
                    }
                    let _ = job.done.send(saved);
                }
            })?;
        Ok(Arc::new(Self {
            tx: Some(tx),
            thread: Some(thread),
        }))
    }
}

impl Drop for Writer {
    fn drop(&mut self) {
        self.tx.take();
        if let Some(worker) = self.thread.take() {
            let _ = worker.join();
        }
    }
}

fn write_photo(dir: &Path, slot: usize, job: &Job) -> io::Result<()> {
    let now = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .unwrap_or_default()
        .as_nanos();
    let stem = format!("portrait-{now}-{slot}");
    let photo = dir.join(format!("{stem}.jpg"));
    let caption = dir.join(format!("{stem}.json"));
    let json = serde_json::to_vec(&*job.caption)?;
    // The gallery uses the caption as its publication marker. Make it
    // visible last, after a complete image. Never overwrite either file.
    publish(&photo, &job.bytes)?;
    if let Err(e) = publish(&caption, &json) {
        fs::remove_file(photo)?;
        return Err(e);
    }
    fs::File::open(dir)?.sync_all()
}

fn publish(path: &Path, bytes: &[u8]) -> io::Result<()> {
    let tmp = path.with_extension("tmp");
    let mut file = OpenOptions::new()
        .write(true)
        .create_new(true)
        .mode(0o600)
        .open(&tmp)?;
    let result = file
        .write_all(bytes)
        .and_then(|_| file.sync_all())
        .and_then(|_| fs::hard_link(&tmp, path));
    let cleanup = fs::remove_file(tmp);
    result.and(cleanup)
}

#[derive(Default)]
pub(crate) struct Archive {
    pub(crate) writer: Option<Arc<Writer>>,
    pub(super) exposure: Option<Exposure>,
    pending: BTreeMap<(i32, i32), Upload>,
    started: BTreeMap<i32, i32>,
    saved: BTreeMap<i32, i32>,
}

struct Upload {
    caption: Arc<Caption>,
    expires: u64,
    next: usize,
    parts: usize,
    bytes: Vec<u8>,
    writing: Option<Receiver<bool>>,
}

#[derive(Clone, Copy)]
struct Packet<'a> {
    part: usize,
    parts: usize,
    data: &'a str,
    heads: &'a [Value],
}

impl<'a> Packet<'a> {
    fn parse(value: &'a Value) -> Option<Self> {
        let fields = value.as_object()?;
        let part = usize::deserialize(fields.get("part")?).ok()?;
        let heads = fields.get("heads");
        if fields.len() != 3 + usize::from(heads.is_some()) || (part != 0 && heads.is_some()) {
            return None;
        }
        Some(Self {
            part,
            parts: usize::deserialize(fields.get("parts")?).ok()?,
            data: fields.get("data")?.as_str()?,
            heads: heads
                .and_then(Value::as_array)
                .filter(|a| a.len() <= 12)
                .map_or(&[], Vec::as_slice),
        })
    }
}

// Guest names are plain text, never markup or file names. Strip direction
// controls and invisible formatting that could misrepresent another guest.
fn display_name(name: &str) -> String {
    let text: String = name
        .chars()
        .filter(|c| {
            !c.is_control()
                && !matches!(*c,
        '\u{061c}' | '\u{200b}' | '\u{200e}'..='\u{200f}' | '\u{2028}'..='\u{202e}' |
        '\u{2060}'..='\u{206f}' | '\u{feff}')
        })
        .map(|c| match c {
            '<' => '‹',
            '>' => '›',
            super::TITLE_MARK => '✧',
            _ => c,
        })
        .take(64)
        .collect();
    match text.trim() {
        "" => "Guest".to_owned(),
        name => name.to_owned(),
    }
}

/// The name as the caption keeps it, with the title it had that evening behind a mark no name has. One string, within
/// the 64 characters a caption's name may have: the gallery checks the file's shape strictly, and an older page shows it
/// as it is. The title gives way to a long name.
fn titled(name: String, title: Option<&str>) -> String {
    let Some(title) = title else { return name };
    let room = 64usize.saturating_sub(name.chars().count() + 3);
    if room < 4 {
        return name;
    }
    let mut text: String = title.chars().take(room).collect();
    if title.chars().count() > room {
        text.pop();
        text = format!("{}…", text.trim_end());
    }
    format!("{name} {} {text}", super::TITLE_MARK)
}

impl Room {
    pub(super) fn portrait_position(&self, p: &super::Player) -> Option<super::Vector> {
        self.in_portrait(p).filter(|&pos| photobooth::on_rug(pos))
    }

    // Everyone the lens sees, wherever they stand in the booth: the rug
    // only decides who may press the shutter and save.
    fn in_portrait(&self, p: &super::Player) -> Option<super::Vector> {
        if p.removed || p.role.hidden || p.role.flying || p.wing.is_some() {
            return None;
        }
        let pos = self.physics.bodies[p.body].translation()
            - super::Vector::from_array(self.map.origin);
        photobooth::in_frame(pos).then_some(pos)
    }

    // Sample after physics on the shutter tick, not when a save request
    // arrives. Every copy of a shared portrait gets the same cast and time.
    pub(super) fn record_portrait(&mut self, stamp: i32) {
        if self.photos.writer.is_none() {
            return;
        }
        let mut guests = Vec::new();
        for (&id, p) in &self.players {
            if let Some(pos) = self.in_portrait(p) {
                let pose = if p.tumble.is_some() {
                    Pose::Tumbling
                } else if p.crouched {
                    Pose::Crouched
                } else {
                    Pose::Standing
                };
                let mut guest = Guest::new(id, &p.name, pos, pose);
                guest.name = titled(guest.name, self.title_of(id).map(|t| t.text.as_str()));
                guests.push((pos.x, guest));
            }
        }
        guests.sort_by(|a, b| b.0.total_cmp(&a.0));
        let guests = guests.into_iter().map(|(_, guest)| guest).collect();
        let taken_at = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .unwrap_or_default()
            .as_secs();
        self.photos.exposure = Some(Exposure {
            stamp,
            guests,
            taken_at,
        });
    }

    pub(super) fn upload_photo(
        &mut self,
        actor: i32,
        expected: &Value,
        value: &Value,
    ) -> Result<()> {
        let stamp = i32::deserialize(expected).map_err(|_| "invalid_photo_stamp")?;
        let packet = Packet::parse(value).ok_or("invalid_photo_packet")?;
        // Only the first packet opens a new upload. A guest may walk away or
        // pose for another picture while the accepted file finishes sending.
        if packet.part == 0 {
            let p = self.players.get(&actor).ok_or("not_joined")?;
            let pos = self.physics.bodies[p.body].translation()
                - super::Vector::from_array(self.map.origin);
            if p.removed
                || p.role.hidden
                || p.role.flying
                || p.role.visit.is_some()
                || p.seat.is_some()
                || p.tumble.is_some()
                || self.activities.riding(&actor)
                || !photobooth::on_rug(pos)
                || !self.activities.photobooth.can_save(self.tick, stamp)
            {
                return Err("photo_unavailable".into());
            }
        }
        self.photos.receive(actor, stamp, self.tick, packet)
    }
}

impl Archive {
    pub(super) fn snapshot(&self) -> Option<Value> {
        self.writer.as_ref().map(|_| json!(&self.saved))
    }

    pub(super) fn leave(&mut self, actor: i32) {
        self.pending.retain(|&(id, _), _| id != actor);
        if let Some(exposure) = &mut self.exposure
            && let Some(guest) = exposure.guests.iter_mut().find(|g| g.actor == actor)
        {
            // Keep their name and position for guests who have yet to save.
            guest.left = true;
        }
        self.started.remove(&actor);
        self.saved.remove(&actor);
    }

    pub(super) fn poll(&mut self, tick: u64) -> bool {
        let mut changed = false;
        self.pending.retain(|&(actor, stamp), upload| {
            let Some(rx) = &upload.writing else {
                return tick < upload.expires;
            };
            match rx.try_recv() {
                Ok(true) => {
                    self.saved.insert(actor, stamp);
                    changed = true;
                    false
                }
                Err(mpsc::TryRecvError::Empty) => true,
                _ => false,
            }
        });
        changed
    }

    fn receive(&mut self, actor: i32, stamp: i32, tick: u64, packet: Packet) -> Result<()> {
        let writer = self.writer.as_ref().ok_or("photo_archive_disabled")?;
        let Packet {
            part,
            parts,
            data,
            heads,
        } = packet;
        if part >= parts
            || parts > MAX_BYTES.div_ceil(CHUNK)
            || data.is_empty()
            || data.len() > CHUNK * 4 / 3
            || data.len() % 4 != 0
        {
            return Err("invalid_photo_packet".into());
        }
        let chunk = decode(data.as_bytes()).ok_or("invalid_photo_base64")?;
        if (part + 1 < parts && chunk.len() != CHUNK) || part * CHUNK + chunk.len() > MAX_BYTES {
            return Err("invalid_photo_size".into());
        }
        let key = (actor, stamp);
        if part == 0 {
            if self.started.get(&actor) == Some(&stamp) || self.pending.contains_key(&key) {
                return Err("photo_already_started".into());
            }
            if self.pending.len() >= MAX_PENDING
                || self.pending.keys().filter(|(id, _)| *id == actor).count() >= 3
            {
                return Err("photo_archive_busy".into());
            }
            if !chunk.starts_with(&[0xff, 0xd8]) {
                return Err("invalid_photo_format".into());
            }
            let exposure = self
                .exposure
                .as_ref()
                .filter(|e| {
                    e.stamp == stamp && e.guests.iter().any(|g| g.actor == actor && !g.left)
                })
                .ok_or("photo_unavailable")?;
            self.started.insert(actor, stamp);
            self.pending.insert(
                key,
                Upload {
                    caption: exposure.caption(heads),
                    expires: tick + TTL,
                    next: 0,
                    parts,
                    bytes: Vec::with_capacity((parts * CHUNK).min(MAX_BYTES)),
                    writing: None,
                },
            );
        }
        let upload = self.pending.get_mut(&key).ok_or("photo_not_started")?;
        if tick >= upload.expires || upload.next != part || upload.parts != parts {
            return Err("invalid_photo_sequence".into());
        }
        upload.bytes.extend_from_slice(&chunk);
        upload.next += 1;
        if upload.next == parts {
            let (done, rx) = mpsc::sync_channel(1);
            let job = Job {
                caption: upload.caption.clone(),
                bytes: std::mem::take(&mut upload.bytes),
                done,
            };
            upload.writing = Some(rx);
            writer
                .tx
                .as_ref()
                .unwrap()
                .try_send(job)
                .map_err(|_| "photo_archive_busy")?;
        }
        Ok(())
    }
}

// RFC 4648 standard alphabet, canonical padding only on the last quartet.
pub(crate) fn decode(data: &[u8]) -> Option<Vec<u8>> {
    fn val(b: u8) -> Option<u8> {
        Some(match b {
            b'A'..=b'Z' => b - b'A',
            b'a'..=b'z' => b - b'a' + 26,
            b'0'..=b'9' => b - b'0' + 52,
            b'+' => 62,
            b'/' => 63,
            _ => return None,
        })
    }
    let mut bytes = Vec::with_capacity(data.len() / 4 * 3);
    let mut groups = data.chunks_exact(4);
    while let Some(q) = groups.next() {
        let a = val(q[0])?;
        let b = val(q[1])?;
        bytes.push(a << 2 | b >> 4);
        if q[2] == b'=' {
            if groups.len() != 0 || q[3] != b'=' || b & 15 != 0 {
                return None;
            }
            break;
        }
        let c = val(q[2])?;
        bytes.push(b << 4 | c >> 2);
        if q[3] == b'=' {
            if groups.len() != 0 || c & 3 != 0 {
                return None;
            }
            break;
        }
        bytes.push(c << 6 | val(q[3])?);
    }
    groups.remainder().is_empty().then_some(bytes)
}

// Unity's EncodeToJPG emits JFIF 1.01 with 8-bit quantizers, a single
// baseline 4:2:0 scan and no comments, thumbnails or other metadata.
// Walk the coefficients without allocating a decoded bitmap. A matching
// header alone is insufficient: all 7,500 MCUs and only those must be here.
mod jpeg {
    struct Huffman<'a> {
        counts: &'a [u8],
        symbols: &'a [u8],
    }

    impl<'a> Huffman<'a> {
        fn read(data: &mut &'a [u8], id: u8) -> Option<Self> {
            let table = segment(data, 0xc4)?;
            if *table.first()? != id {
                return None;
            }
            let counts = table.get(1..17)?;
            let symbols = &table[17..];
            let mut slots = 1;
            for &n in counts {
                slots = slots * 2 - n as i32;
                if slots <= 0 {
                    return None;
                }
            }
            let mut seen = [false; 256];
            if counts.iter().map(|&n| n as usize).sum::<usize>() != symbols.len()
                || symbols.is_empty()
            {
                return None;
            }
            for &s in symbols {
                if seen[s as usize]
                    || if id < 16 {
                        s > 11
                    } else {
                        s != 0 && s != 0xf0 && !(1..=10).contains(&(s & 15))
                    }
                {
                    return None;
                }
                seen[s as usize] = true;
            }
            Some(Self { counts, symbols })
        }

        fn symbol(&self, stream: &mut Scan) -> Option<u8> {
            let (mut code, mut base) = (0usize, 0);
            for &count in self.counts {
                code = code * 2 + stream.bit()? as usize;
                let count = count as usize;
                if code < count {
                    return self.symbols.get(base + code).copied();
                }
                code -= count;
                base += count;
            }
            None
        }
    }

    struct Scan<'a> {
        data: &'a [u8],
        byte: u8,
        left: u8,
    }

    impl Scan<'_> {
        fn bit(&mut self) -> Option<u8> {
            if self.left == 0 {
                let (&b, rest) = self.data.split_first()?;
                self.byte = b;
                self.data = rest;
                if self.byte == 0xff {
                    self.data = self.data.strip_prefix(&[0])?;
                }
                self.left = 8;
            }
            self.left -= 1;
            Some((self.byte >> self.left) & 1)
        }
        fn block(&mut self, dc: &Huffman, ac: &Huffman) -> Option<()> {
            for _ in 0..dc.symbol(self)? {
                self.bit()?;
            }
            let mut k = 1;
            while k < 64 {
                let run = ac.symbol(self)?;
                if run == 0 {
                    break;
                }
                k += 1 + (run >> 4);
                if k > 64 {
                    return None;
                }
                for _ in 0..run & 15 {
                    self.bit()?;
                }
            }
            Some(())
        }
    }

    fn segment<'a>(data: &mut &'a [u8], marker: u8) -> Option<&'a [u8]> {
        let rest = data.strip_prefix(&[0xff, marker])?;
        let len = u16::from_be_bytes(rest.get(..2)?.try_into().ok()?) as usize;
        let payload = rest.get(2..len)?;
        *data = &rest[len..];
        Some(payload)
    }

    fn check(mut data: &[u8]) -> Option<()> {
        data = data.strip_prefix(&[0xff, 0xd8])?;
        if segment(&mut data, 0xe0)? != b"JFIF\0\x01\x01\0\0\x01\0\x01\0\0" {
            return None;
        }
        for id in 0..2 {
            let q = segment(&mut data, 0xdb)?;
            if q.len() != 65 || q[0] != id || q[1..].contains(&0) {
                return None;
            }
        }
        if segment(&mut data, 0xc0)? != [8, 4, 176, 6, 64, 3, 1, 0x22, 0, 2, 0x11, 1, 3, 0x11, 1] {
            return None;
        }
        let ydc = Huffman::read(&mut data, 0)?;
        let yac = Huffman::read(&mut data, 16)?;
        let cdc = Huffman::read(&mut data, 1)?;
        let cac = Huffman::read(&mut data, 17)?;
        if segment(&mut data, 0xda)? != [3, 1, 0, 2, 0x11, 3, 0x11, 0, 63, 0] {
            return None;
        }
        let mut scan = Scan {
            data,
            byte: 0,
            left: 0,
        };
        for _ in 0..(1600 / 16) * (1200 / 16) {
            for _ in 0..4 {
                scan.block(&ydc, &yac)?;
            }
            for _ in 0..2 {
                scan.block(&cdc, &cac)?;
            }
        }
        while scan.left > 0 {
            if scan.bit()? != 1 {
                return None;
            }
        }
        (scan.data == [0xff, 0xd9]).then_some(())
    }
    pub(super) fn valid(data: &[u8]) -> bool {
        check(data).is_some()
    }
}

#[cfg(test)]
mod tests {
    #[test]
    fn a_caption_keeps_name_and_title_within_what_the_gallery_reads() {
        assert_eq!(super::titled("Анна".into(), None), "Анна");
        assert_eq!(super::titled("Анна".into(), Some("Королева льда")), "Анна ✦ Королева льда");
        let long = super::titled("н".repeat(45), Some("Хранитель зимнего фонаря"));
        assert!(long.chars().count() <= 64 && long.starts_with(&"н".repeat(45)) && long.ends_with('…'), "{long}");
        assert_eq!(super::titled("н".repeat(64), Some("Гость")), "н".repeat(64));
        assert_eq!(super::display_name("a ✦ b"), "a ✧ b");
    }
    use super::*;
    use crate::activities::photobooth::CENTRE;
    use crate::physics::Vector;
    use crate::world::{Action, Map};
    use std::time::Duration;

    // A solid grey baseline JPEG with two single-symbol Huffman pairs.
    // Every one of the 45,000 blocks encodes just DC=0 and end-of-block.
    fn photograph() -> Vec<u8> {
        let mut v = b"\xff\xd8\xff\xe0\0\x10JFIF\0\x01\x01\0\0\x01\0\x01\0\0".to_vec();
        for id in 0..2 {
            v.extend([255, 219, 0, 67, id]);
            v.extend([1; 64]);
        }
        v.extend([
            255, 192, 0, 17, 8, 4, 176, 6, 64, 3, 1, 34, 0, 2, 17, 1, 3, 17, 1,
        ]);
        for id in [0, 16, 1, 17] {
            v.extend([255, 196, 0, 20, id, 1]);
            v.extend([0; 16]);
        }
        v.extend([255, 218, 0, 12, 3, 1, 0, 2, 17, 3, 17, 0, 63, 0]);
        v.extend([0; 11250]);
        v.extend([255, 217]);
        v
    }

    fn encode(data: &[u8]) -> String {
        const ABC: &[u8] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
        let mut result = String::new();
        for s in data.chunks(3) {
            let n = u32::from_be_bytes([0, s[0], *s.get(1).unwrap_or(&0), *s.get(2).unwrap_or(&0)]);
            for i in 0..4 {
                result.push(if i > s.len() {
                    '='
                } else {
                    ABC[((n >> (18 - 6 * i)) & 63) as usize] as char
                });
            }
        }
        result
    }

    fn directory() -> PathBuf {
        let dir = std::env::temp_dir().join(format!(
            "booth-{}-{}",
            std::process::id(),
            SystemTime::now()
                .duration_since(UNIX_EPOCH)
                .unwrap()
                .as_nanos()
        ));
        DirBuilder::new().mode(0o700).create(&dir).unwrap();
        dir
    }

    #[test]
    fn refuses_truncated_images_extra_data_and_bad_base64() {
        let image = photograph();
        assert!(jpeg::valid(&image));
        assert_eq!(decode(encode(&image).as_bytes()), Some(image.clone()));
        for wrong in [
            "====", "a", "Aa==", "TWF=", "A*AA", "AA==AA==", "AA=A", "AA==\n",
        ] {
            assert!(decode(wrong.as_bytes()).is_none(), "{wrong}");
        }
        for i in [1, 3, 6, 20, 21, 22, 24, 164, 178, 182, 279, image.len() - 1] {
            let mut bytes = image.clone();
            bytes[i] ^= 255;
            assert!(!jpeg::valid(&bytes), "byte {i}");
        }
        let mut bytes = image.clone();
        bytes.remove(1000);
        assert!(!jpeg::valid(&bytes));
        bytes = image;
        bytes.push(0);
        assert!(!jpeg::valid(&bytes));
    }

    #[test]
    fn head_hints_only_refine_known_guests_in_the_first_packet() {
        let exposure = Exposure {
            stamp: 1,
            guests: vec![
                Guest::new(5, "standing", CENTRE + Vector::new(1., 0.85, 0.), Pose::Standing),
                Guest::new(2, "crouching", CENTRE + Vector::new(-1., 0.5, 0.), Pose::Crouched),
            ],
            taken_at: 1,
        };
        let mut value = json!({"part":0,"parts":2,"data":"AAAA",
            "heads":[[2,1212,701],[9,330,210],[5,396,270]]});
        let caption = |v: &Value| exposure.caption(Packet::parse(v).unwrap().heads);
        let saved = caption(&value);
        assert_eq!(saved.names, ["standing", "crouching"]);
        assert_eq!(saved.heads, [[396, 270], [1212, 701]]);
        let fallback = [exposure.guests[0].estimate(), exposure.guests[1].estimate()];
        // Bodies project to x 350 and 1250 with feet near y 1145. A bare head
        // sits well above the feet; a crouch puts it lower.
        assert!((330..370).contains(&fallback[0][0]) && (1230..1270).contains(&fallback[1][0]));
        assert!(fallback[0][1] < fallback[1][1] && fallback[1][1] < 1000, "{fallback:?}");
        for invalid in [
            json!([[2, 1250, 1199], [5, 799, 211]]),
            json!([[2, 1250, -1], [5, 350, 1200]]),
            json!([[2, 1212, 501], [2, 1180, 502], [5, 342, 210, "forged"]]),
            json!([[2, 1212, 600.0], [5, "350", 242]]),
            json!([[2, -2147483648, 440], [5, 350, 2147483647]]),
            json!({"standing":[333,244]}),
            json!(vec![[5, 333, 244]; 13]),
        ] {
            value["heads"] = invalid;
            assert_eq!(caption(&value).heads, fallback);
        }
        // A tall hat or a costume far above the stock head is believed.
        value["heads"] = json!([[5, 352, 3], [2, 1290, 980]]);
        assert_eq!(caption(&value).heads, [[352, 3], [1290, 980]]);
        // With the roster mark, a guest the client did not see is not named.
        value["heads"] = json!([[0, 0, 0], [2, 1212, 701]]);
        let seen = caption(&value);
        assert_eq!((seen.names.as_slice(), seen.heads.as_slice()), (&["crouching".to_owned()][..], &[[1212, 701]][..]));
        value["heads"] = json!([[0, 0, 0], [2, 1212, 701], [5, 1500, 100]]);
        assert_eq!(caption(&value).heads, [fallback[0], [1212, 701]]);
        value["part"] = json!(1);
        assert!(Packet::parse(&value).is_none());
        value.as_object_mut().unwrap().remove("heads");
        assert_eq!(caption(&value).heads, fallback);
        value["part"] = json!(0);
        value["names"] = json!(["forged"]);
        assert!(Packet::parse(&value).is_none());
    }

    #[test]
    fn the_lens_sees_the_whole_booth_and_projects_like_the_client() {
        // Lens centre and frame corners (Mod/PhotoBooth.cs: 1.334 m half-height).
        let at = |x: f32, y: f32, z: f32| photobooth::project(CENTRE + Vector::new(x, y, z));
        let (sin, cos) = 5f32.to_radians().sin_cos();
        let [x, y] = at(0., 1.405 - sin, 2.04 - cos);
        assert!((x - 800.).abs() < 0.01 && (y - 600.).abs() < 0.01, "{x} {y}");
        assert!((at(-1.778, 1.405 - sin + 1.334 * cos, 2.04 - cos - 1.334 * sin)[0] - 1600.).abs() < 1.);
        assert!(at(-1.778, 1.405 - sin + 1.334 * cos, 2.04 - cos - 1.334 * sin)[1].abs() < 1.);
        // Farther from the lens projects higher under the downward pitch.
        assert!(at(0., 1., -1.)[1] < at(0., 1., 1.)[1]);
        for (pos, seen) in [
            (Vector::new(1.8, 0.85, 0.), true),
            (Vector::new(0., 0.85, 1.2), true),
            (Vector::new(-1.7, 0.5, -1.3), true),
            (Vector::new(2.1, 0.85, 0.), false),
            (Vector::new(0., 0.85, 1.6), false),
            (Vector::new(0., 0.85, -1.6), false),
        ] {
            assert_eq!(photobooth::in_frame(CENTRE + pos), seen, "{pos:?}");
            assert!(!photobooth::on_rug(CENTRE + pos) || seen);
        }
    }

    #[test]
    fn bounds_pending_uploads_and_forgets_partial_data() {
        let dir = directory();
        let mut archive = Archive {
            writer: Some(Writer::start(dir.clone()).unwrap()),
            ..Default::default()
        };
        let exposure = |stamp| {
            Some(Exposure {
                stamp,
                guests: (1..=15)
                    .map(|id| Guest::new(id, "guest", CENTRE + Vector::Y * 0.85, Pose::Standing))
                    .collect(),
                taken_at: 1,
            })
        };
        let first = encode(&photograph()[..CHUNK]);
        let start = Packet {
            part: 0,
            parts: 2,
            data: &first,
            heads: &[],
        };
        let fresh = || Packet { ..start };
        assert!(
            archive
                .receive(
                    1,
                    1,
                    0,
                    Packet {
                        parts: 196,
                        ..start
                    }
                )
                .is_err()
        );
        assert!(
            archive
                .receive(
                    1,
                    1,
                    0,
                    Packet {
                        data: "AA==",
                        ..start
                    }
                )
                .is_err()
        );
        for stamp in 1..=3 {
            archive.exposure = exposure(stamp);
            archive.receive(1, stamp, 0, fresh()).unwrap();
        }
        assert!(archive.receive(1, 4, 0, fresh()).is_err());
        archive.exposure = exposure(1);
        for actor in 2..=14 {
            archive.receive(actor, 1, 0, fresh()).unwrap();
        }
        assert!(archive.receive(15, 1, 0, fresh()).is_err());
        archive.poll(TTL);
        assert!(archive.pending.is_empty());
        assert!(
            archive
                .receive(1, 1, TTL, Packet { part: 1, ..start })
                .is_err()
        );
        assert_eq!(fs::read_dir(&dir).unwrap().count(), 0);
        drop(archive);
        fs::remove_dir(dir).unwrap();
    }

    #[test]
    fn only_the_visitor_can_save_and_only_written_files_are_acknowledged() {
        let dir = directory();
        let mut map = Map::read(include_bytes!("../data/cabaret.json")).unwrap();
        for (slot, x) in [(0, 0.), (2, 0.9), (3, -0.9)] {
            map.arrivals[slot] = (CENTRE + Vector::new(x, 0.55, 0.)).to_array();
        }
        let mut room = Room::new("archive".into(), Arc::new(map), 1).unwrap();
        room.open = true;
        room.join(1, "guest".into()).unwrap();
        room.join(2, "elsewhere".into()).unwrap();
        room.join(4, "  Снег <b>\u{202e}".into()).unwrap();
        room.join(5, "hidden".into()).unwrap();
        // A title from the host before the shutter; what it becomes later is another evening's.
        room.join(6, "host".into()).unwrap();
        room.set_role(6, super::super::StageRole::Host).unwrap();
        room.title_set(6, 4, "Друг фонарщика", 2, 1).unwrap();
        room.leave(6).unwrap();
        room.players.get_mut(&5).unwrap().role.hidden = true;
        assert!(room.snapshot().get("photo_archive").is_none());
        room.photos.writer = Some(Writer::start(dir.clone()).unwrap());
        let image = photograph();
        let packets: Vec<_> = image.chunks(CHUNK).map(encode).collect();
        let send = |part: usize, stamp: i32| {
            let mut value = json!({"part":part,"parts":packets.len(),"data":packets[part]});
            if part == 0 {
                value["heads"] = json!([[1, 819, 235], [5, 1200, 211], [4, 409, 278]]);
            }
            Action::Property {
                key: KEY.into(),
                expected: json!(stamp),
                value,
            }
        };
        room.tick = 108_000_000; // Signed stamp after wrap.
        room.action(
            1,
            Action::Property {
                key: photobooth::KEY.into(),
                expected: json!(0),
                value: json!(1),
            },
        )
        .unwrap();
        let stamp = super::super::Activities::clock(room.tick);
        assert!(stamp < 0);
        assert!(room.action(1, send(0, stamp)).is_err());
        room.tick += crate::ticks(3.) - 1;
        room.step();
        let at = room.photos.exposure.as_ref().unwrap().taken_at;
        assert!(at > 0);
        room.leave(4).unwrap(); // The guest in the photo has already gone.
        room.players.get_mut(&5).unwrap().role.hidden = false;
        assert!(room.action(5, send(0, stamp)).is_err());
        assert!(room.action(1, send(0, stamp + 1)).is_err());
        assert!(room.action(2, send(0, stamp)).is_err());
        assert!(room.action(3, send(0, stamp)).is_err());
        room.players.get_mut(&1).unwrap().role.hidden = true;
        assert!(room.action(1, send(0, stamp)).is_err());
        room.players.get_mut(&1).unwrap().role.hidden = false;
        let state = room.snapshot();
        room.action(1, send(0, stamp)).unwrap();
        assert_eq!(state, room.snapshot());
        assert!(room.action(1, send(0, stamp)).is_err());
        assert!(room.action(1, send(2, stamp)).is_err());
        assert!(room.action(2, send(1, stamp)).is_err());
        room.tick += crate::ticks(10.) - 1;
        room.step();
        assert!(room.photos.exposure.is_none());
        // Expiry changes the shared clock. Sending the remaining packets must
        // leave that new revision alone until the disk worker confirms the save.
        let revision = room.revision;
        let pos = room.map.point(room.map.stall.as_ref().unwrap().counter);
        room.physics.bodies[room.players[&1].body].set_translation(pos, true);
        for i in 1..packets.len() {
            room.action(1, send(i, stamp)).unwrap();
        }
        assert_eq!(room.revision, revision);
        assert_eq!(room.snapshot()["photo_archive"], json!({}));
        for _ in 0..200 {
            room.step();
            if !room.photos.saved.is_empty() {
                break;
            }
            thread::sleep(Duration::from_millis(5));
        }
        assert_eq!(room.snapshot()["photo_archive"], json!({"1":stamp}));
        let files: Vec<_> = fs::read_dir(&dir)
            .unwrap()
            .map(|e| e.unwrap().path())
            .collect();
        assert_eq!(files.len(), 2);
        let jpg = files[0].with_extension("jpg");
        let sidecar = jpg.with_extension("json");
        assert_eq!(fs::metadata(&jpg).unwrap().mode() & 0o777, 0o600);
        assert_eq!(fs::metadata(&sidecar).unwrap().mode() & 0o777, 0o600);
        assert_eq!(fs::read(&jpg).unwrap(), image);
        let caption: Value = serde_json::from_slice(&fs::read(&sidecar).unwrap()).unwrap();
        assert_eq!(
            caption,
            json!({"names":["Снег ‹b› ✦ Друг фонарщика","guest"],"heads":[[409,278],[819,235]],"taken_at":at})
        );
        room.leave(1).unwrap();
        assert_eq!(room.snapshot()["photo_archive"], json!({}));
        drop(room);
        fs::remove_file(jpg).unwrap();
        fs::remove_file(sidecar).unwrap();
        fs::remove_dir(dir).unwrap();
    }
}
