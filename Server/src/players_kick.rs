// (2.30) The players' list (owner, 17 Dec): every player's ping, and the host's «Выгнать» with a reason and a short block.
//
// Ping: each client measures its own Photon round trip to the adapter (LoadBalancingPeer.RoundTripTime, the transport's
// own smoothed RTT of reliable commands: client <-> adapter, not the adapter's local socket to this world) and reports it
// with `{"do":"ping","ms":N}` inside the `quest` action (the installed adapter forwards only the action names it knows).
// Any player may send it; the world takes at most one report per PING_EVERY, smooths it and publishes `ping` on the row.
// It is not a revision: the adapter's once-a-second full patch carries it.
//
// Kick: `Remove` (host only, KICK_ALLOWED) marks the row `removed` (+ `removed_reason`); the installed adapter sees the
// flag, tells the client and closes its connection 1.5 s later. The world refuses a host as the target and the host
// themself, ignores a removed player's input and actions while the adapter is still closing, logs every kick, and keeps
// the name out for KICK_BLOCK (not checkpointed: a world restart forgets it). The block is by name, the only identity
// the adapter passes to the world (`join` carries actor + nickname).

/// Who may show somebody the door. One line to change.
pub(crate) const KICK_ALLOWED: [StageRole; 1] = [StageRole::Host];
/// How long a kicked name may not come back (5 minutes of world time).
pub(crate) const KICK_BLOCK_SECONDS: f64 = 300.;
/// The longest reason kept (characters).
pub(crate) const KICK_REASON_MAX: usize = 80;
/// At most one ping report per player this often.
pub(crate) const PING_EVERY_SECONDS: f64 = 2.;

impl Room {
    pub(crate) fn kick(&mut self, actor: i32, who: i32, reason: &str) -> Result<()> {
        let by = self.players.get(&actor).ok_or("not_joined")?;
        if !KICK_ALLOWED.contains(&by.role.kind) {
            return Err("host_required".into());
        }
        if who == actor {
            return Err("invalid_target".into());
        }
        let target = self.players.get(&who).ok_or("not_joined")?;
        if KICK_ALLOWED.contains(&target.role.kind) {
            return Err("cannot_remove_host".into());
        }
        let reason: String = reason.chars().filter(|c| !c.is_control()).take(KICK_REASON_MAX).collect::<String>().trim().to_string();
        let until = self.tick + crate::ticks(KICK_BLOCK_SECONDS);
        let (by_name, name) = (by.name.clone(), target.name.clone());
        let unix = std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).map_or(0, |d| d.as_secs());
        eprintln!("KICK unix={unix} tick={} room={:?} by={actor} {by_name:?} removed={who} {name:?} reason={reason:?} blocked_until_tick={until}", self.tick, self.room);
        let p = self.players.get_mut(&who).unwrap();
        p.removed = true;
        p.removed_reason = reason;
        p.input = None;
        self.kicked.retain(|_, t| *t > self.tick);
        self.kicked.insert(kick_key(&name), until);
        // (2.34.29) Shown the door, the pass to the stage goes too.
        self.stage_pass_drop(&name);
        Ok(())
    }
    /// A kicked name coming back inside the block: `removed_recently:<minutes left>`.
    pub(crate) fn kick_blocked(&self, name: &str) -> Result<()> {
        match self.kicked.get(&kick_key(name)) {
            Some(&until) if until > self.tick => {
                let left = (until - self.tick) as f64 / crate::ticks(60.) as f64;
                eprintln!("KICK refused join {name:?}: blocked for {left:.1} more min");
                Err(format!("removed_recently:{}", left.ceil().max(1.) as u32).into())
            }
            _ => Ok(()),
        }
    }
    pub(crate) fn ping_report(&mut self, actor: i32, ms: u32, loss: Option<u16>) -> Result<()> {
        let tick = self.tick;
        let p = self.players.get_mut(&actor).ok_or("not_joined")?;
        if p.ping_at != 0 && tick < p.ping_at + crate::ticks(PING_EVERY_SECONDS) {
            return Ok(()); // too soon: dropped quietly (no refusal goes back to the client)
        }
        let ms = ms.min(9999) as f32;
        p.ping = Some(match p.ping {
            None => ms,
            // A third of the way to each report: one bad second does not paint the row red.
            Some(was) => was + (ms - was) / 3.,
        });
        // Missing downstream owner frames per thousand, already windowed by the client.
        p.loss_permille = loss.filter(|n| *n <= 1000);
        p.ping_at = tick.max(1);
        Ok(())
    }
}
fn kick_key(name: &str) -> String {
    name.trim().to_lowercase()
}
