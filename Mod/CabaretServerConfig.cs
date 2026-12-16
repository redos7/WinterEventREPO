using System;
using System.IO;
using BepInEx.Configuration;
using ExitGames.Client.Photon;
using Newtonsoft.Json.Linq;
using Photon.Realtime;
using UnityEngine;

namespace StarlightCabaret
{
    // (2.29 rc, Thunderstore) Which event server the menu button joins. No deployment is built into the mod: the address
    // comes from the player's cfg, or from a sidecar file a server operator ships next to the DLL in their own download.
    // Precedence: [Native server] Host in the cfg (the player's own choice, or the value 2.28 and older wrote there) >
    // StarlightCabaret.server.json > nothing. With nothing the button explains where to set it and never connects.
    // Both are read again on every press, so an edit applies on the next attempt without a restart.
    internal static class CabaretServerConfig
    {
        internal const string Section = "Native server";
        internal const string SidecarName = "StarlightCabaret.server.json";
        internal const string CfgName = "BepInEx/config/winterevent.starlightcabaret.cfg";
        internal const int DefaultPort = 27000;

        internal sealed class Server
        {
            internal string Host, Room, Name, Source;
            internal int Port;
            internal string Address => Host + ":" + Port;
        }

        static ConfigFile file;
        internal static ConfigEntry<bool> Enabled;
        static ConfigEntry<string> host, room, name;
        static ConfigEntry<int> port;

        internal static void Bind(ConfigFile config)
        {
            file = config;
            Enabled = config.Bind(Section, "Enabled", true,
                "Show the event server button in the main menu (server-authoritative play). Off: the older client-hosted lobby join.");
            host = config.Bind(Section, "Host", "",
                "Event server host name or IP address, e.g. events.example.com or 203.0.113.7 (no port, no http://). " +
                "Empty: use " + SidecarName + " next to the mod's DLL if your server operator ships one; otherwise no server is set " +
                "and the mod connects nowhere. Read again each time you press the button: no restart needed.");
            // No AcceptableValueRange: BepInEx would clamp a wrong port silently; the button reports it instead.
            port = config.Bind(Section, "Port", DefaultPort,
                "Event server base UDP port (its name server), 1-65533. The server announces its other ports itself; voice uses Port+1. " +
                "Used only together with Host above.");
            room = config.Bind(Section, "Room", "",
                "Optional: the room to enter straight away while it is open. Empty: pick one from the server's room list.");
            name = config.Bind(Section, "Display name", "",
                "Optional: the server's name shown while connecting and in messages. Empty: the sidecar's name, else the host.");
        }

        internal static bool Russian => Application.systemLanguage == SystemLanguage.Russian;
        internal static string T(string en, string ru) => Russian ? ru : en;

        /// The server to join now, or null: with problem == null nothing is configured, otherwise the setting is wrong.
        internal static Server Resolve(out string problem)
        {
            problem = null;
            try { file?.Reload(); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] could not re-read the config: " + e.Message); }
            Server chosen;
            string fromCfg = (host?.Value ?? string.Empty).Trim();
            if (fromCfg.Length > 0)
                chosen = new Server { Host = fromCfg, Port = port.Value, Source = "cfg" };
            else
            {
                chosen = ReadSidecar(out problem);
                if (chosen == null) return null;
            }
            string ownRoom = (room?.Value ?? string.Empty).Trim(), ownName = (name?.Value ?? string.Empty).Trim();
            if (ownRoom.Length > 0) chosen.Room = ownRoom;
            if (ownName.Length > 0) chosen.Name = ownName;
            if (string.IsNullOrWhiteSpace(chosen.Name)) chosen.Name = chosen.Host;
            problem = Check(chosen);
            if (problem != null) return null;
            Debug.Log("[Starlight Cabaret] event server " + chosen.Address + " (from " + chosen.Source + ")");
            return chosen;
        }

        static string SidecarPath()
        {
            string dir = Path.GetDirectoryName(typeof(CabaretServerConfig).Assembly.Location);
            return string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, SidecarName);
        }

        static Server ReadSidecar(out string problem)
        {
            problem = null;
            string path = SidecarPath();
            if (path == null || !File.Exists(path)) return null;
            try
            {
                var doc = JObject.Parse(File.ReadAllText(path));
                string h = ((string)doc["host"] ?? string.Empty).Trim();
                if (h.Length == 0) { problem = SidecarName + ": " + T("\"host\" is empty.", "пустой \"host\"."); return null; }
                return new Server
                {
                    Host = h, Port = (int?)doc["port"] ?? DefaultPort, Room = ((string)doc["room"] ?? string.Empty).Trim(),
                    Name = ((string)doc["name"] ?? string.Empty).Trim(), Source = SidecarName
                };
            }
            catch (Exception e)
            {
                problem = SidecarName + ": " + T("cannot read it (", "не читается (") + e.GetType().Name + ").";
                return null;
            }
        }

        static string Check(Server s)
        {
            string where = s.Source == "cfg" ? "[" + Section + "] Host" : s.Source;
            if (s.Host.Contains("://") || s.Host.Contains("/"))
                return T(where + ": write only the server's name or IP, without http:// or a path.", where + ": укажите только имя или IP сервера, без http:// и пути.");
            var kind = Uri.CheckHostName(s.Host);
            if (kind == UriHostNameType.IPv6)
                return T(where + ": IPv6 addresses are not supported; use a host name or IPv4.", where + ": IPv6 не поддерживается; укажите имя или IPv4.");
            if (kind == UriHostNameType.Unknown || kind == UriHostNameType.Basic)
                return T(where + ": \"" + s.Host + "\" is not a host name or IP address (the port goes in Port).",
                    where + ": «" + s.Host + "» — не имя сервера и не IP-адрес (порт пишется в Port).");
            if (s.Port < 1 || s.Port > 65533)
                return T("Port " + s.Port + " is out of range (1-65533).", "Порт " + s.Port + " вне диапазона (1-65533).");
            return null;
        }

        /// Pressing the button with nothing or a wrong value set: say what to do; nothing has touched the network.
        internal static void Explain(string problem)
        {
            string title = T("Event server", "Сервер событий");
            string body = problem == null
                ? T("No server is set yet. Starlight Cabaret is played on a dedicated event server.\n" +
                    "Set its address in " + CfgName + ":\n[" + Section + "] Host = your.server.address\n" +
                    "or put the " + SidecarName + " from your server's host next to the mod's DLL.\nNo restart needed.",
                    "Сервер ещё не задан. Starlight Cabaret играется на отдельном сервере событий.\n" +
                    "Укажите его адрес в " + CfgName + ":\n[" + Section + "] Host = адрес.сервера\n" +
                    "или положите " + SidecarName + " от владельца сервера рядом с DLL мода.\nПерезапуск не нужен.")
                : problem + "\n" + T("Fix it in " + CfgName + " and press again.", "Исправьте в " + CfgName + " и нажмите снова.");
            Debug.Log("[Starlight Cabaret] event server not used: " + (problem ?? "no server configured"));
            try { MenuManager.instance.PagePopUp(title, problem == null ? Color.white : new Color(1f, .55f, .35f), body, "OK", false); }
            catch (Exception e) { Debug.LogWarning("[Starlight Cabaret] " + body.Replace('\n', ' ') + " (" + e.GetType().Name + ")"); }
        }

        /// A readable reason for a transport that never got in; null: keep the technical one.
        internal static string Unreachable(DisconnectCause cause, Server s)
        {
            if (s == null) return null;
            switch (cause)
            {
                case DisconnectCause.DnsExceptionOnConnect:
                    return T("Server \"" + s.Host + "\" was not found (DNS). Check Host in " + CfgName + ".",
                        "Сервер «" + s.Host + "» не найден (DNS). Проверьте Host в " + CfgName + ".");
                case DisconnectCause.ExceptionOnConnect:
                // A closed UDP port on a reachable machine (ICMP «port unreachable») surfaces as a plain Exception before entry.
                case DisconnectCause.Exception:
                case DisconnectCause.ServerAddressInvalid:
                case DisconnectCause.ClientTimeout:
                case DisconnectCause.ServerTimeout:
                    return NoAnswer(s);
                default: return null;
            }
        }

        internal static string NoAnswer(Server s) => s == null ? "Native handshake timed out" :
            T("No answer from " + s.Address + ". Is the server up, and are Host/Port right?",
              "Нет ответа от " + s.Address + ". Сервер запущен? Верны ли Host/Port?");
    }
}
