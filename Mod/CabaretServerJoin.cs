using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ExitGames.Client.Photon;
using HarmonyLib;
using Photon.Pun;
using Photon.Realtime;
using Platforms;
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
        static bool requested;
        static AuthenticationValues previousAuth;
        static bool restoreAuth;
        static CabaretServerJoin attempt;

        readonly Queue<string> rooms = new Queue<string>();
        bool requestedList;
        bool awaitingList;
        bool connecting;
        bool finished;
        bool returningToMenu;

        [HarmonyPatch(typeof(MenuPageMain), "Start"), HarmonyPostfix]
        static void AddMenuButton(MenuPageMain __instance)
        {
            ResetRedirect();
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
            buttonUI.onClick.AddListener(Begin);
            copy.SetActive(true);
            Object.Destroy(staging);
        }

        static void ResetRedirect()
        {
            requested = false;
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

        static void Begin()
        {
            if (requested || !SemiFunc.IsMainMenu())
                return;

            requested = true;
            RunManager.instance.ResetProgress();
            GameManager.instance.SetConnectRandom(true);
            GameManager.instance.SetLobbyType(GameManager.LobbyTypes.Public);
            GameManager.instance.localTest = false;
            var run = Traverse.Create(RunManager.instance);
            run.Field("waitToChangeScene").SetValue(true);
            run.Field("lobbyJoin").SetValue(true);
            MenuManager.instance.PageCloseAll();
            RunManager.instance.ChangeLevel(true, false, RunManager.ChangeLevelType.LobbyMenu);
        }

        [HarmonyPatch(typeof(NetworkConnect), "CreateLobby"), HarmonyPostfix]
        static void ReplaceLobbyCoroutine(NetworkConnect __instance, ref IEnumerator __result)
        {
            if (!requested)
                return;

            attempt = __instance.gameObject.AddComponent<CabaretServerJoin>();
            __result = attempt.Join();
        }

        // The original coroutine marks its own connect attempt. Our callback handles matchmaking instead.
        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnConnectedToMaster)), HarmonyPrefix]
        static bool UseCustomMatchmaking() => !requested;

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnJoinRoomFailed)), HarmonyPrefix]
        static bool HandleJoinFailure() => !requested;

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnDisconnected)), HarmonyPrefix]
        static bool HandleDisconnect() => !requested || !attempt ||
            (attempt.finished && !attempt.returningToMenu);

        [HarmonyPatch(typeof(NetworkConnect), nameof(NetworkConnect.OnJoinedRoom)), HarmonyPrefix]
        static bool IgnoreLateJoin() => !attempt || !attempt.returningToMenu;

        [HarmonyPatch(typeof(LoadBalancingClient), nameof(LoadBalancingClient.ConnectUsingSettings)), HarmonyPrefix]
        static void RedirectConnection(LoadBalancingClient __instance, ref AppSettings __0)
        {
            if (!requested || (!ReferenceEquals(__instance, PhotonNetwork.NetworkingClient)
                && __instance.ClientType != ClientAppType.Voice))
                return;

            if (!RedirectedClients.ContainsKey(__instance))
                RedirectedClients.Add(__instance, (__instance.NameServerHost, __instance.AddressRewriter));

            // Voice uses the same endpoint as gameplay. Keep the ports Luxon advertises.
            __instance.AddressRewriter = (address, server) =>
            {
                int separator = address?.LastIndexOf(':') ?? -1;
                return server != ServerConnection.NameServer && separator >= 0
                    ? Host + address.Substring(separator)
                    : address;
            };
            __0 = (__0 ?? PhotonNetwork.PhotonServerSettings.AppSettings).CopyTo(new AppSettings());
            __0.Server = Host;
            __0.Port = Port;
            __0.UseNameServer = true;
            __0.FixedRegion = "europe";
            __0.Protocol = ConnectionProtocol.Udp;
            __0.ProxyServer = null;
            __0.AuthMode = AuthModeOption.Auth;
            __0.EnableProtocolFallback = false;
        }

        IEnumerator Join()
        {
            float deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            while (!IsDisconnected())
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Fail("Timed out waiting for the previous connection to close.");
                    yield break;
                }
                yield return null;
            }

            StartConnection();
            while (!finished && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (!finished)
                Fail("The server took too long to respond.");
        }

        static bool IsDisconnected() => PhotonNetwork.NetworkClientState == ClientState.Disconnected ||
            PhotonNetwork.NetworkClientState == ClientState.PeerCreated;

        void StartConnection()
        {
            try
            {
                previousAuth = PhotonNetwork.AuthValues;
                restoreAuth = true;
                var platform = PlatformManager.instance;
                PhotonNetwork.AuthValues = new AuthenticationValues(
                    platform && platform.IsInitialised() ? platform.GetPlatformUserId() : null);
                connecting = true;
                if (PhotonNetwork.ConnectUsingSettings(PhotonNetwork.PhotonServerSettings.AppSettings))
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
                if (!room.RemovedFromList && room.IsVisible && room.IsOpen &&
                    (room.MaxPlayers == 0 || room.PlayerCount < room.MaxPlayers))
                    rooms.Enqueue(room.Name);
            }
            JoinNext();
        }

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
            if (finished)
                return;

            finished = true;
            returningToMenu = true;
            var run = RunManager.instance;
            run.StartCoroutine(ReturnToMenu(run, message));
        }

        IEnumerator ReturnToMenu(RunManager run, string message)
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
                Traverse.Create(run).Field("waitToChangeScene").SetValue(false);
                run.levelCurrent = run.levelMainMenu;
                MenuManager.instance.PagePopUpScheduled("Event Server", Color.red,
                    Host + ":" + Port + "\n" + message, "OK", false);
                SceneManager.LoadSceneAsync("Reload");
            }
        }
    }
}
