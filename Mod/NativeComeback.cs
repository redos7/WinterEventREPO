using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Realtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace StarlightCabaret
{
    // Coming back by oneself after the connection was lost (a home uplink, Wi-Fi, a server that restarts).
    //
    // The hall stays: a second connection is made beside the dead one, and when it stands it takes the other's place. The world
    // knows whose it is by the secret it gave this game at joining (event 192). For half a minute the player still stands in the
    // hall there, and only the connection under them is changed (the adapter's welcome_back); later the world gives place, role
    // and room back from its record (Server/src/come_back.rs). A server without secrets lets us in as if joining anew.

    /// The connection of the game itself. A loss nobody wanted leaves its picture as it was, the room, the players and one's own
    /// number: Photon wipes them at once, and the whole hall reads them.
    internal sealed class EveningClient : LoadBalancingClient
    {
        internal StatusCode? Lost;
        internal bool Letting;
        internal EveningClient() : base(ConnectionProtocol.Udp) { }
        public override void OnStatusChanged(StatusCode code)
        {
            bool ends = code != StatusCode.Connect && code != StatusCode.EncryptionEstablished;
            if (!Letting && ends && (Lost.HasValue || InRoom && Server == ServerConnection.GameServer)) { Lost ??= code; return; }
            base.OnStatusChanged(code);
        }
    }

    internal sealed partial class NativeCabaretClient
    {
        /// So long the old connection may be silent before another is tried beside it; so long it is tried in all.
        const float ComebackQuiet = 8, ComebackLimit = 120, ComebackAttempt = 9;
        /// Three losses, each within so many seconds of having come in: this line does not hold, and trying on is no help.
        const float ComebackHeld = 60;
        /// Between two tries. Short, for a try itself listens for nine seconds: once the network is back, so is the player.
        static readonly float[] ComebackWaits = { 1, 2, 2, 3 };
        string backSecret, roomPassword;
        EveningClient spare; ConnectionHandler spareKeep; ComebackDoor spareDoor;
        float lastLook, lookFrom, lostAt = -1, spareBy, nextTry, heldSince = -1, nextWords, wholeBy = -1;
        int tries, shortLosses; string lostWhy;

        internal static bool ComingBack => Instance && Instance.lostAt >= 0;
        EveningClient Evening => client as EveningClient;

        void ComebackReset()
        {
            SpareDrop(); lostAt = wholeBy = heldSince = -1; tries = shortLosses = 0; backSecret = null; roomPassword = null; lostWhy = null;
        }
        /// Event 192: the secret for the next time. Kept in memory only, never written anywhere.
        void ComebackSecret(string json)
        {
            try { var s = (string)Newtonsoft.Json.Linq.JObject.Parse(json)["back"]; if (s != null && s.Length >= 32 && s.Length <= 64) backSecret = s; } catch (Exception) { }
        }
        /// Once a frame while in the room; true while the world is out of reach (the caller has nothing more to do then).
        bool ComebackTick()
        {
            float now = Time.unscaledTime, quiet = now - received; var old = Evening; bool gone = old?.Lost != null;
            if (heldSince < 0) heldSince = now;
            // The game itself stood still: what has come meanwhile is taken in first.
            if (now - lastLook > 1) lookFrom = now + 3; lastLook = now;
            if (lostAt < 0)
            {
                // Early only if the path is silent too. A world that hitches while the server still answers would send a whole evening
                // of sixty to the door at once, and a second connection to the same server helps nobody.
                var path = client.LoadBalancingPeer; bool dead = path.ConnectionTime - path.TimestampOfLastSocketReceive > (ComebackQuiet - 2) * 1000;
                if (!gone && (now < lookFrom || quiet <= (backSecret != null && dead ? ComebackQuiet : QuietGiveUp))) return false;
                if (gone && PlayerList.KickMessage(false) is string kicked) { Fail(kicked); return true; }
                lostWhy = gone ? old.Lost.ToString() : "silent"; lostAt = gone ? now : received; tries = 0; nextTry = gone ? now + ComebackWaits[0] : now; nextWords = 0;
                shortLosses = lostAt - heldSince < ComebackHeld ? shortLosses + 1 : 1;
                Debug.LogWarning("[Native Cabaret] connection lost (" + lostWhy + ") after " + (lostAt - heldSince).ToString("F0") + " s in the room, " + Where() + ", short losses " + shortLosses + "; coming back");
            }
            if (wholeBy > 0)
            {
                // The new connection stands; the world's whole state is on its way (ComebackDone).
                if (Evening?.Lost == null && now < wholeBy) { ComebackWords(now); return true; }
                wholeBy = -1; TryLater(now, "no answer from the world");
            }
            // The old one was only slow. (Not once the new one is at the door: the server has let go of the old one by then.)
            if (!gone && quiet < 1 && (spare == null || spare.Server != ServerConnection.GameServer))
            {
                Debug.Log("[Native Cabaret] the old connection is back by itself after " + (now - lostAt).ToString("F1") + " s, " + tries + " tries");
                SpareDrop(); lostAt = -1; if (shortLosses > 0) shortLosses--; return false;
            }
            // The third time shortly after coming in: no further try. (A silent path may still only be slow, as long as the server waits too.)
            if (shortLosses >= 3)
            {
                if (gone || quiet > 32) Fail(L.T("Связь с сервером снова и снова рвётся сразу после входа. Похоже, её обрывает сеть или провайдер: попробуйте другую сеть и зайдите ещё раз."));
                else ComebackWords(now);
                return true;
            }
            if (spare != null)
            {
                while (spare != null && spareDoor.Closed == null && !spare.InRoom && spare.LoadBalancingPeer.DispatchIncomingCommands()) { }
                if (spare.InRoom) { SpareIn(); return true; }
                if (spareDoor.Closed is (string why, string words))
                {
                    if (words != null) { Fail(words); return true; }
                    TryLater(now, why);
                }
                else if (now > spareBy) TryLater(now, "no answer, " + spare.State);
                else while (spare.LoadBalancingPeer.SendOutgoingCommands()) { }
            }
            else if (now >= nextTry)
            {
                if (now - lostAt > ComebackLimit)
                {
                    Debug.LogWarning("[Native Cabaret] gave up coming back after " + (now - lostAt).ToString("F0") + " s, " + tries + " tries");
                    Fail(L.T("Связь с сервером пропала, вернуться не получилось. Проверьте интернет и зайдите ещё раз.")); return true;
                }
                tries++; spareBy = now + ComebackAttempt; spareDoor = new ComebackDoor(this, client.CurrentRoom.Name);
                spare = Dial(spareDoor, out spareKeep, client.NickName);
                if (spare == null) TryLater(now, "could not start");
            }
            ComebackWords(now); return true;
        }
        static string Where() => !LevelGenerator.Instance || !LevelGenerator.Instance.Generated || HallStaging.Loading ? "loading" : "playing";
        void TryLater(float now, string why)
        {
            Debug.Log("[Native Cabaret] try " + tries + " failed: " + why); SpareDrop();
            nextTry = now + ComebackWaits[Math.Min(tries, ComebackWaits.Length - 1)];
        }
        void SpareDrop()
        {
            if (spareKeep) { spareKeep.StopFallbackSendAckThread(); Object.Destroy(spareKeep); }
            var s = spare; spare = null; spareKeep = null; spareDoor = null;
            if (s == null) return;
            ClearJoinProperties(s);
            s.Letting = true; try { s.Disconnect(); s.LoadBalancingPeer.StopThread(); } catch (Exception) { }
        }
        void ComebackWords(float now)
        {
            if (now < nextWords) return; nextWords = now + 1;
            try { SemiFunc.UIFocusText(L.T("Связь прервалась. Возвращаемся… (") + Mathf.FloorToInt(now - lostAt) + L.T(" с)"), Color.white, new Color(1f, .72f, .3f), 1.2f); } catch (Exception) { }
        }
        /// The new connection is in the room: it takes the old one's place, and says hello as at any joining.
        void SpareIn()
        {
            var old = Evening; var oldKeep = keepAlive; var mine = spare;
            ClearJoinProperties(mine);
            mine.RemoveCallbackTarget(spareDoor); mine.AddCallbackTarget(this);
            client = mine; keepAlive = spareKeep; spare = null; spareKeep = null; spareDoor = null; wholeBy = Time.unscaledTime + ComebackAttempt;
            if (oldKeep) { oldKeep.StopFallbackSendAckThread(); Object.Destroy(oldKeep); }
            if (old != null)
            {
                old.RemoveCallbackTarget(this); old.Letting = true;
                // (Not a word of farewell: to the server that would be the player leaving.)
                try { old.LoadBalancingPeer.StopThread(); } catch (Exception) { }
            }
            Debug.Log("[Native Cabaret] a new connection stands after " + (Time.unscaledTime - lostAt).ToString("F1") + " s, own number " + client.LocalPlayer.ActorNumber);
            OnJoinedRoom();
        }
        /// The world's whole state has come over the new connection. how: "same" (nobody had missed us), "restored", "new"; none from an older server.
        void ComebackDone(string how)
        {
            float now = Time.unscaledTime;
            Debug.Log("[Native Cabaret] back after " + (now - lostAt).ToString("F1") + " s (" + lostWhy + "), " + tries + " tries, " + Where() + ", as " + (how ?? "a newcomer"));
            lostAt = wholeBy = -1; heldSince = now; quietSince = -1; received = now;
            if (how == "same") return;
            // Somebody new to the world: the foresight begins afresh where it has put them.
            prediction.Reset(); doorHistory = default; ownWarpKnown = false; predictionFrozen = false; nextColours = 0;
            if (tumbleShown) ShowTumble(false);
        }
    }

    /// What the second connection does until it stands in the room.
    internal sealed class ComebackDoor : IConnectionCallbacks, IMatchmakingCallbacks
    {
        /// Beside the password in JoinGame, once; the adapter takes it out there.
        internal const string Key = "native_back";
        readonly NativeCabaretClient evening; readonly string room;
        /// Why it is shut, and the words for the player if there is no use in trying again.
        internal (string why, string words)? Closed;
        internal ComebackDoor(NativeCabaretClient evening, string room) { this.evening = evening; this.room = room; }
        public void OnConnected() { }
        public async void OnConnectedToMaster()
        {
            if (Closed != null) return;
            try
            {
                if (!await evening.SpareEnter(this, room)) Closed ??= ("could not ask for the room", null);
            }
            catch (System.Security.Cryptography.CryptographicException)
            {
                Closed ??= ("profile unavailable", L.T("Не удалось подтвердить профиль. Проверьте свой профиль игры и повторите попытку."));
            }
            catch (Exception e) { Closed ??= (e.GetType().Name, null); }
        }
        public void OnDisconnected(DisconnectCause cause) => Closed ??= (cause.ToString(), null);
        public void OnRegionListReceived(RegionHandler handler) { }
        public void OnCustomAuthenticationResponse(Dictionary<string, object> data) { }
        public void OnCustomAuthenticationFailed(string error) => Closed ??= (error, null);
        public void OnFriendListUpdate(List<FriendInfo> friends) { }
        public void OnCreatedRoom() { }
        public void OnCreateRoomFailed(short code, string error) => Closed ??= (error, null);
        public void OnJoinedRoom() { }
        public void OnJoinRandomFailed(short code, string error) => Closed ??= (error, null);
        public void OnLeftRoom() { }
        public void OnJoinRoomFailed(short code, string error) => Closed ??= (code + " " + error, evening.SpareRefused(code));
    }

    internal sealed partial class NativeCabaretClient
    {
        internal async System.Threading.Tasks.Task<bool> SpareEnter(ComebackDoor door, string room)
        {
            // The invitation belongs to this spare only. A late signature
            // must never join a replacement after the original has recovered.
            var connection = spare;
            bool Current() => this && !returning && connection != null && spare == connection &&
                spareDoor == door && door.Closed == null && Time.unscaledTime <= spareBy;
            if (!await RequestRoom(connection, room, roomPassword, Current, backSecret)) return false;
            if (Current()) connection.LoadBalancingPeer.SendOutgoingCommands();
            return true;
        }
        /// The words, when trying again is no use. A server that is just starting refuses too, in other ways: that passes.
        internal string SpareRefused(short code)
        {
            if (RoomPasswords.IsRefusal(code) && code != RoomPasswords.Throttled) return L.T("Пароль комнаты сменили, пока связи не было. Зайдите ещё раз из меню.");
            // (One's own body may be what fills the room, as long as the server has not given the old connection up.)
            if (code == ErrorCode.GameFull && Time.unscaledTime - lostAt > 40) return L.T("Пока связи не было, все места в зале заняли.");
            if (code == ErrorCode.GameClosed) return L.T("Пока связи не было, ведущий закрыл вход в зал.");
            return null;
        }
    }
}
