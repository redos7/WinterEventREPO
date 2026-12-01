using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using Platforms;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Properties = ExitGames.Client.Photon.Hashtable;

namespace StarlightCabaret
{
    [HarmonyPatch]
    internal sealed class CabaretServerJoin : MonoBehaviourPunCallbacks
    {
        const string Host = "repo.redos7.uk";
        const int Port = 27000;
        const string ButtonText = "Join Event Server";
        const float TimeoutSeconds = 12f;
        const float DisconnectGraceSeconds = 1f;

        static readonly Dictionary<LoadBalancingClient, (string Host, Func<string, ServerConnection, string> Rewrite)>
            RedirectedClients = new Dictionary<LoadBalancingClient, (string, Func<string, ServerConnection, string>)>();
        static bool checkingServer;
        static bool requested;
        static bool returningToMenu;
        internal static bool InEventRoom => requested && !returningToMenu && PhotonNetwork.InRoom;
        static AuthenticationValues previousAuth;
        static bool restoreAuth;
        static CabaretServerJoin attempt;

        readonly Queue<string> rooms = new Queue<string>();
        bool requestedList;
        bool awaitingList;
        bool connecting;
        bool finished;

        [HarmonyPatch(typeof(MenuPageMain), "Start"), HarmonyPostfix]
        static void AddMenuButton(MenuPageMain __instance)
        {
            ResetRedirect();
            if(NativeCabaretClient.Enabled)return;
            var template = __instance.tutorialButton.gameObject;
            var staging = new GameObject("Event button setup");
            staging.SetActive(false);
            var copy = Object.Instantiate(template, staging.transform, false);
            copy.SetActive(false);
            copy.name = ButtonText;
            foreach (var localizer in copy.GetComponentsInChildren<LocalizationChangedEvent>(true))
                Object.DestroyImmediate(localizer);

            var rect = (RectTransform)copy.transform;
            rect.SetParent(template.transform.parent, false);
            rect.SetAsLastSibling();
            var templateRect = (RectTransform)template.transform;
            if (!rect.parent.GetComponent<LayoutGroup>())
            {
                float bottom = rect.parent.GetComponentsInChildren<MenuButton>(false)
                    .Where(button => button.transform.parent == rect.parent)
                    .Select(button => ((RectTransform)button.transform).localPosition.y)
                    .DefaultIfEmpty(templateRect.localPosition.y).Min();
                rect.localPosition = new Vector3(templateRect.localPosition.x,
                    bottom - templateRect.rect.height - 4f, templateRect.localPosition.z);
            }

            copy.GetComponent<MenuButton>().buttonTextString = ButtonText;
            var buttonUI = copy.GetComponent<Button>();
            buttonUI.onClick = new Button.ButtonClickedEvent();
            buttonUI.onClick.AddListener(() => Begin(__instance, buttonUI));
            copy.SetActive(true);
            Object.Destroy(staging);
        }

        static void ResetRedirect()
        {
            requested = false;
            returningToMenu = false;
            attempt = null;
            foreach (var entry in RedirectedClients)
            {
                entry.Key.NameServerHost = entry.Value.Host;
                entry.Key.AddressRewriter = entry.Value.Rewrite;
            }
            RedirectedClients.Clear();
            if (restoreAuth)
            {
                PhotonNetwork.AuthValues = previousAuth;
                previousAuth = null;
                restoreAuth = false;
            }
        }

        static void Begin(MenuPageMain menu, Button button)
        {
            if (checkingServer || requested || !SemiFunc.IsMainMenu())
                return;

            CabaretPlugin.Active.StartCoroutine(CheckServer(menu, button));
        }

        static IEnumerator CheckServer(MenuPageMain menu, Button button)
        {
            checkingServer = true;
            button.interactable = false;
            var label = button.GetComponentInChildren<TextMeshProUGUI>();
            label.text = "Checking Event Server...";
            var probe = new LobbyProbe();
            string error = "The server took too long to respond.";
            try
            {
                float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                while (menu && menu.isActiveAndEnabled && SemiFunc.IsMainMenu() &&
                    Time.realtimeSinceStartup < deadline)
                {
                    if (probe.Check(out error))
                        break;

                    error = "The server took too long to respond.";
                    yield return null;
                }
            }
            finally
            {
                try
                {
                    probe.Close();
                }
                finally
                {
                    checkingServer = false;
                    if (button)
                        button.interactable = true;
                    if (label)
                        label.text = ButtonText;
                }
            }

            if (!menu || !menu.isActiveAndEnabled || !SemiFunc.IsMainMenu())
                yield break;

            if (error != null)
            {
                ShowError(error, schedule: false);
                yield break;
            }

            requested = true;
            // Start the deadline before asking the game to transition into LobbyJoin.
            CabaretPlugin.Active.StartCoroutine(WatchJoinTransition());
            RunManager.instance.ResetProgress();
            GameManager.instance.SetConnectRandom(true);
            GameManager.instance.SetLobbyType(GameManager.LobbyTypes.Public);
            GameManager.instance.localTest = false;
            var run = Traverse.Create(RunManager.instance);
            run.Field("waitToChangeScene").SetValue(true);
            run.Field("lobbyJoin").SetValue(true);
            RunManager.instance.ChangeLevel(true, false, RunManager.ChangeLevelType.LobbyMenu);
        }

        static IEnumerator WatchJoinTransition()
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (requested && !returningToMenu && (!attempt || !attempt.finished))
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    FailJoin(attempt ? "The server took too long to respond." :
                        "The lobby loading screen took too long.");
                    yield break;
                }
                yield return null;
            }
        }

        sealed class LobbyProbe : ILobbyCallbacks
        {
            readonly LoadBalancingClient client = new LoadBalancingClient(ConnectionProtocol.Udp);
            bool started;
            bool requestedLobby;
            bool? hasRoom;

            internal bool Check(out string error)
            {
                error = null;
                try
                {
                    if (!started)
                    {
                        client.AddCallbackTarget(this);
                        client.AuthValues = CreateAuth();
                        client.AddressRewriter = RewriteAddress;
                        var settings = EventSettings(PhotonNetwork.PhotonServerSettings.AppSettings);
                        settings.AppVersion = DataDirector.instance.PhotonVersionGet();
                        if (!client.ConnectUsingSettings(settings))
                        {
                            error = "Could not start the connection.";
                            return true;
                        }
                        started = true;
                    }

                    client.Service();
                    if (client.State == ClientState.Disconnected)
                    {
                        error = "Could not connect to the server. " + client.DisconnectedCause;
                        return true;
                    }
                    if (!requestedLobby && client.State == ClientState.ConnectedToMasterServer)
                    {
                        requestedLobby = true;
                        if (!client.OpJoinLobby(TypedLobby.Default))
                        {
                            error = "Could not request the lobby list.";
                            return true;
                        }
                    }
                    if (hasRoom == false)
                        error = "No available lobbies were found.";
                    return hasRoom.HasValue;
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    error = "Could not check the server.";
                    return true;
                }
            }

            internal void Close()
            {
                if (!started || client.State == ClientState.Disconnected)
                    return;

                try
                {
                    client.Disconnect();
                    client.Service();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
                finally
                {
                    if (client.State != ClientState.Disconnected)
                        client.LoadBalancingPeer.StopThread();
                }
            }

            public void OnRoomListUpdate(List<RoomInfo> rooms)
            {
                if (!hasRoom.HasValue)
                    hasRoom = rooms.Any(IsAvailable);
            }

            public void OnJoinedLobby() { }
            public void OnLeftLobby() { }
            public void OnLobbyStatisticsUpdate(List<TypedLobbyInfo> lobbies) { }
        }

        [HarmonyPatch(typeof(NetworkConnect), "Start"), HarmonyPrefix]
        static bool StartEventConnection(NetworkConnect __instance)
        {
            if (!requested)
                return true;
            if (returningToMenu)
                return false;

            attempt = __instance.gameObject.AddComponent<CabaretServerJoin>();
            Debug.Log("[Starlight Cabaret] Starting lobby connection to " + Host + ":" + Port);
            try
            {
                var platform = PlatformManager.instance;
                PhotonNetwork.NickName = platform && platform.IsInitialised()
                    ? platform.GetUsername()
                    : Environment.MachineName;
                PhotonNetwork.AutomaticallySyncScene = false;
                DataDirector.instance.PhotonSetVersion();
                DataDirector.instance.PhotonSetAppId();
                Object.Instantiate(__instance.punVoiceClient, Vector3.zero, Quaternion.identity);
                PhotonNetwork.IsMessageQueueRunning = true;
                PhotonNetwork.Disconnect();
                __instance.StartCoroutine(attempt.Join());
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                attempt.Fail("Could not initialize the lobby connection.");
            }
            return false;
        }

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnConnectedToMaster)), HarmonyPrefix]
        static bool UseCustomMatchmaking() => !requested;

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnJoinRoomFailed)), HarmonyPrefix]
        static bool HandleJoinFailure() => !requested;

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnDisconnected)), HarmonyPrefix]
        static bool HandleDisconnect() => !requested || !attempt ||
            (attempt.finished && !returningToMenu);

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnJoinedRoom)), HarmonyPrefix]
        static bool IgnoreLateJoin() => !returningToMenu;

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.ConnectUsingSettings)), HarmonyPrefix]
        static void RedirectConnection(LoadBalancingClient __instance, ref AppSettings __0)
        {
            if (!requested || returningToMenu || __instance.ClientType != ClientAppType.Voice)
                return;

            ConfigureAddressRewriter(__instance);
            __0 = EventSettings(__0 ?? PhotonNetwork.PhotonServerSettings.AppSettings);
        }

        static void ConfigureAddressRewriter(LoadBalancingClient client)
        {
            if (!RedirectedClients.ContainsKey(client))
                RedirectedClients.Add(client, (client.NameServerHost, client.AddressRewriter));
            client.AddressRewriter = RewriteAddress;
        }

        static string RewriteAddress(string address, ServerConnection server)
        {
            int separator = address?.LastIndexOf(':') ?? -1;
            return server != ServerConnection.NameServer && separator >= 0
                ? Host + address.Substring(separator)
                : address;
        }

        static AppSettings EventSettings(AppSettings source)
        {
            var settings = source.CopyTo(new AppSettings());
            settings.Server = Host;
            settings.Port = Port;
            settings.UseNameServer = true;
            settings.FixedRegion = "europe";
            settings.Protocol = ConnectionProtocol.Udp;
            settings.ProxyServer = null;
            settings.AuthMode = AuthModeOption.Auth;
            settings.EnableProtocolFallback = false;
            return settings;
        }

        static AuthenticationValues CreateAuth()
        {
            var platform = PlatformManager.instance;
            return new AuthenticationValues(
                platform && platform.IsInitialised() ? platform.GetPlatformUserId() : null);
        }

        IEnumerator Join()
        {
            while (!finished && !IsDisconnected())
                yield return null;

            if (!finished)
                StartConnection();
        }

        static bool IsDisconnected() => PhotonNetwork.NetworkClientState == ClientState.Disconnected ||
            PhotonNetwork.NetworkClientState == ClientState.PeerCreated;

        void StartConnection()
        {
            try
            {
                previousAuth = PhotonNetwork.AuthValues;
                restoreAuth = true;
                PhotonNetwork.AuthValues = CreateAuth();
                ConfigureAddressRewriter(PhotonNetwork.NetworkingClient);
                var settings = EventSettings(PhotonNetwork.PhotonServerSettings.AppSettings);
                connecting = true;
                if (PhotonNetwork.ConnectUsingSettings(settings))
                    return;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }

            Fail("Could not start the connection.");
        }

        public override void OnConnectedToMaster()
        {
            if (!connecting || finished || requestedList)
                return;

            PhotonNetwork.LocalPlayer.SetCustomProperties(new Properties { { "PUNPersistentObjects", 1 } });
            requestedList = true;
            awaitingList = true;
            if (!PhotonNetwork.JoinLobby(TypedLobby.Default))
                Fail("Could not request the lobby list.");
        }

        public override void OnRoomListUpdate(List<RoomInfo> roomList)
        {
            if (!awaitingList || finished)
                return;

            awaitingList = false;
            foreach (var room in roomList)
            {
                if (IsAvailable(room))
                    rooms.Enqueue(room.Name);
            }
            JoinNext();
        }

        static bool IsAvailable(RoomInfo room) => !room.RemovedFromList && room.IsVisible &&
            room.IsOpen && (room.MaxPlayers == 0 || room.PlayerCount < room.MaxPlayers);

        void JoinNext()
        {
            if (rooms.Count == 0)
                Fail("No available lobbies were found.");
            else if (!PhotonNetwork.JoinRoom(rooms.Dequeue()))
                Fail("Could not join the lobby.");
        }

        public override void OnJoinRoomFailed(short returnCode, string message)
        {
            if (finished)
                return;

            if (returnCode == ErrorCode.GameDoesNotExist || returnCode == ErrorCode.GameClosed ||
                returnCode == ErrorCode.GameFull)
                JoinNext();
            else
                Fail("Could not join the lobby. " + message);
        }

        public override void OnJoinedRoom()
        {
            if (!returningToMenu)
                finished = true;
        }

        public override void OnDisconnected(DisconnectCause cause)
        {
            if (connecting && !finished)
                Fail("Could not connect to the server. " + cause);
        }

        void Fail(string message)
        {
            if (!finished)
                FailJoin(message);
        }

        static void FailJoin(string message)
        {
            if (returningToMenu)
                return;

            returningToMenu = true;
            if (attempt)
                attempt.finished = true;
            var run = RunManager.instance;
            CabaretPlugin.Active.StartCoroutine(ReturnToMenu(run, message));
        }

        static void ShowError(string message, bool schedule)
        {
            string detail = Host + ":" + Port + "\n" + message;
            Debug.LogWarning("[Starlight Cabaret] " + detail);
            if (schedule)
                MenuManager.instance.PagePopUpScheduled("Event Server", Color.red, detail, "OK", false);
            else
                MenuManager.instance.PagePopUp("Event Server", Color.red, detail, "OK", false);
        }

        static IEnumerator ReturnToMenu(RunManager run, string message)
        {
            // Leave the Photon callback before disconnecting or changing scenes.
            yield return null;
            try
            {
                PhotonNetwork.AutomaticallySyncScene = false;
                PhotonNetwork.SceneLoadScopeCancelPending();
                PhotonNetwork.IsMessageQueueRunning = true;
                PhotonNetwork.Disconnect();

                float deadline = Time.realtimeSinceStartup + DisconnectGraceSeconds;
                while (!IsDisconnected() && Time.realtimeSinceStartup < deadline)
                    yield return null;

                if (!IsDisconnected())
                    PhotonNetwork.NetworkingClient.LoadBalancingPeer.StopThread();
            }
            finally
            {
                ResetRedirect();
                GameManager.instance.SetConnectRandom(false);
                GameManager.instance.SetGameMode(0);
                var state = Traverse.Create(run);
                state.Field("waitToChangeScene").SetValue(false);
                state.Field("lobbyJoin").SetValue(false);
                run.levelCurrent = run.levelMainMenu;
                ShowError(message, schedule: true);
                SceneManager.LoadSceneAsync("Reload");
            }
        }
    }
}
