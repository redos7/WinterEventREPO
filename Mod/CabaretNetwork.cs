using System;
using System.Linq;
using Photon.Pun;
using Photon.Realtime;

namespace StarlightCabaret
{
    // Native transport is separate from PUN's normal client-hosted session. This
    // facade never grants world authority to a viewing client.
    internal static class CabaretNetwork
    {
        internal static bool Online => NativeCabaretClient.Active || PhotonNetwork.InRoom && !PhotonNetwork.OfflineMode;
        internal static Room Room => NativeCabaretClient.Active ? NativeCabaretClient.Client.CurrentRoom : PhotonNetwork.CurrentRoom;
        internal static int Actor => NativeCabaretClient.Active ? NativeCabaretClient.Client.LocalPlayer.ActorNumber : PhotonNetwork.LocalPlayer.ActorNumber;
        internal static int Timestamp => NativeCabaretClient.Active ? NativeCabaretClient.Timestamp : PhotonNetwork.ServerTimestamp;
        internal static Player[] Players => NativeCabaretClient.Active ? ClientPlayers() : PhotonNetwork.PlayerList;
        static Player[] ClientPlayers() => NativeCabaretClient.Client.CurrentRoom?.Players.Values.ToArray() ?? Array.Empty<Player>();
    }
}
