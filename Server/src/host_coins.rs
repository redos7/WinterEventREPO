// (2.34, owner: «добавь возможность ведущим давать монеты людям») Coins by the host's hand: the host desk's «Люди»
// gives (or takes back) coins of the wallet, to the player picked or to everybody in the hall. The wallet is
// `Room::tokens` (three at the door + finds, rooms and coins − spent); a gift adds to `coins`, a take-back takes from
// `coins` first and books the rest as `spent`, so the checkpoint keeps its old fields (SavedPerson denies unknown
// ones: an installed older world still reads a save written here) and the wallet is kept by name across a dropped
// connection and a restart like coins picked up off the grounds.
//
// The command rides the quest command (`{"action":"quest","command":{"do":"coins",...}}`): the installed Luxon adapter
// forwards only the actions it knows. Only the host; a world without it refuses the unknown command, and clients show
// the buttons only when the snapshot's `implemented` has "host_coins". Every change books a ledger line (kind "coins",
// delta = coins, total = the wallet after, by = the host's name); the recipients see a note (`quest.coin_gifts`).

/// The most coins one press moves for one player, and for each of everybody at once.
pub(crate) const COINS_MOST: i32 = 100;
pub(crate) const COINS_ALL_MOST: i32 = 10;
/// Nobody's wallet grows past this by the host's hand.
pub(crate) const COINS_WALLET_MOST: u32 = 999;
/// A host's presses: at most COINS_PRESSES in COINS_WINDOW seconds, and a press to everybody at most every COINS_ALL_EVERY.
const COINS_PRESSES: usize = 12;
const COINS_WINDOW: f64 = 10.0;
const COINS_ALL_EVERY: f64 = 3.0;
/// How long the room shows a note.
const COINS_NOTE: f64 = 8.0;

#[derive(Serialize, Clone, Debug)]
struct CoinNote {
    id: u64,
    by: i32,
    /// The host's name, for the recipients' words.
    from: String,
    /// What was pressed (+5, -1), and whether to everybody.
    delta: i32,
    all: bool,
    /// [actor, coins actually moved] for everybody it changed (a take-back takes no more than one has).
    given: Vec<[i32; 2]>,
    tick: u64,
    until: u64,
}

#[derive(Default)]
pub(crate) struct HostCoins {
    notes: Vec<CoinNote>,
    serial: u64,
    presses: std::collections::VecDeque<(i32, u32)>,
    /// Each host's recent presses (ticks), and their last press to everybody.
    recent: BTreeMap<i32, std::collections::VecDeque<u64>>,
    last_all: BTreeMap<i32, u64>,
}

impl Room {
    /// `{"do":"coins","delta":±n,"to":"player"|"all","actor":a,"press":p}` from the host.
    pub(crate) fn host_coins(&mut self, actor: i32, delta: i32, to: GiftTo, target: i32, press: u32) -> Result<()> {
        if self.players.get(&actor).ok_or("not_joined")?.role.kind != StageRole::Host {
            return Err("host_required".into());
        }
        let most = if to == GiftTo::All { COINS_ALL_MOST } else { COINS_MOST };
        if delta == 0 || delta.abs() > most {
            return Err("invalid_coins".into());
        }
        // A double click, or the transport repeating a command: the press has been served.
        if self.host_coins.presses.contains(&(actor, press)) {
            return Ok(());
        }
        let now = self.tick;
        let window = crate::ticks(COINS_WINDOW);
        let recent = self.host_coins.recent.entry(actor).or_default();
        while recent.front().is_some_and(|t| now >= t + window) {
            recent.pop_front();
        }
        if recent.len() >= COINS_PRESSES {
            return Err("coins_too_fast".into());
        }
        if to == GiftTo::All && self.host_coins.last_all.get(&actor).is_some_and(|t| now < t + crate::ticks(COINS_ALL_EVERY)) {
            return Err("coins_too_fast".into());
        }
        let whom: Vec<i32> = match to {
            // Everybody in the hall but the host who presses.
            GiftTo::All => self.players.keys().copied().filter(|a| *a != actor).collect(),
            GiftTo::Player => {
                if !self.players.contains_key(&target) {
                    return Err("target_not_joined".into());
                }
                vec![target]
            }
            GiftTo::Team => return Err("invalid_coins".into()),
        };
        if whom.is_empty() {
            return Err("nobody_to_gift".into());
        }
        let from = self.host_name(actor);
        let detail = if to == GiftTo::All { format!("{delta:+} all") } else { format!("{delta:+}") };
        let mut given = Vec::new();
        for who in whom {
            let moved = self.coins_move(who, delta);
            if moved == 0 {
                continue;
            }
            let (name, team, total) = (self.host_name(who), self.quest.teams.get(&who).copied().unwrap_or(0), self.tokens(who));
            self.ledger_push(who, name, team, moved, total as i32, PointSource::new("coins", detail.clone(), from.clone()));
            given.push([who, moved]);
        }
        // Nothing changed: taking from an empty wallet, or giving to a full one.
        if given.is_empty() {
            return Err(if delta < 0 { "coins_none" } else { "coins_wallet_full" }.into());
        }
        let desk = &mut self.host_coins;
        desk.recent.entry(actor).or_default().push_back(now);
        if to == GiftTo::All {
            desk.last_all.insert(actor, now);
        }
        desk.presses.push_back((actor, press));
        if desk.presses.len() > 64 {
            desk.presses.pop_front();
        }
        desk.serial += 1;
        desk.notes.retain(|n| n.until > now);
        if desk.notes.len() >= 8 {
            desk.notes.remove(0);
        }
        desk.notes.push(CoinNote { id: desk.serial, by: actor, from, delta, all: to == GiftTo::All, given, tick: now, until: now + crate::ticks(COINS_NOTE) });
        eprintln!("coins: host {actor} {delta:+} to {to:?} {target} (note {})", desk.serial);
        self.revision += 1;
        Ok(())
    }
    /// Move up to `delta` coins into (or out of) one wallet; returns what moved. Never below 0, never past
    /// COINS_WALLET_MOST by a gift.
    fn coins_move(&mut self, who: i32, delta: i32) -> i32 {
        let Some(name) = self.players.get(&who).map(|p| p.name.clone()) else { return 0 };
        let have = self.tokens(who);
        let entry = self.quest.scores.entry(who).or_insert(Score { name, ..Default::default() });
        if delta > 0 {
            let n = (delta as u32).min(COINS_WALLET_MOST.saturating_sub(have));
            entry.coins += n;
            n as i32
        } else {
            let n = delta.unsigned_abs().min(have);
            let from_coins = n.min(entry.coins);
            entry.coins -= from_coins;
            entry.spent += n - from_coins;
            -(n as i32)
        }
    }
    /// `quest.coin_gifts` in the snapshot: the notes still showing.
    pub(crate) fn host_coins_snapshot(&self) -> Value {
        json!(self.host_coins.notes.iter().filter(|n| n.until > self.tick).collect::<Vec<_>>())
    }
}
