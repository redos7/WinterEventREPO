using System;

namespace StarlightCabaret
{
    // Share one retry budget across all sockets until the world is active.
    internal sealed class HandshakeRetry
    {
        internal enum Stage { None, Name, Master, Game, Authentication, MasterAuthentication, GameAuthentication, Lobby, RoomRequest, Join, FirstSnapshot }
        const int MaximumRetries = 4;
        Stage current, lastFailure;
        double since, entered;
        long received, atEntry;
        int retries, consecutive;
        int lastRoundTrip;
        double measuredAt;
        int previousRoundTrip, earlierRoundTrip;
        double previousAt, earlierAt;
        bool measuredApproval;
        string authenticatedMaster;

        // Discovery supplied the port even if the first transport reply
        // never arrived. Retry the endpoint once on the configured host.
        // A stalled direct connection must fall back to discovery.
        internal static int RetryMasterPort(Stage stage, string host, string address, bool fromDiscovery = false)
        {
            bool freshRoute = fromDiscovery && (stage == Stage.Master || stage == Stage.MasterAuthentication);
            if (!freshRoute && stage != Stage.RoomRequest && stage != Stage.Game && stage != Stage.GameAuthentication &&
                stage != Stage.Join && stage != Stage.FirstSnapshot) return 0;
            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(address) ||
                !address.StartsWith(host + ":", StringComparison.OrdinalIgnoreCase)) return 0;
            return ushort.TryParse(address.Substring(host.Length + 1),
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture,
                out ushort port) ? port : 0;
        }

        // A replacement socket can lose its very first reply after the
        // previous one reached the room. Give that exact endpoint one
        // transport retry within the shared budget. A second silence or
        // a stalled direct login must go back through discovery.
        internal int NextMasterPort(Stage stage, string host, string address, bool fromDiscovery)
        {
            bool retryOpening = !fromDiscovery && stage == Stage.Master && since == entered &&
                authenticatedMaster != null && string.Equals(authenticatedMaster, address, StringComparison.OrdinalIgnoreCase);
            int port = RetryMasterPort(stage, host, address, fromDiscovery || retryOpening);
            authenticatedMaster = port != 0 && stage != Stage.Master && stage != Stage.MasterAuthentication ? address : null;
            return port;
        }

        // This instance belongs to one visit. All three UDP ports use the
        // configured host. Carry timing across socket changes, never tickets.
        internal int RecentRoundTrip(double now) => now - measuredAt <= 3 ? lastRoundTrip : 0;

        // A single late ACK should not set the initial resend interval for
        // every command on the next socket. Use the slower of two recent
        // short trips for that probe only. Keep the actual last sample for
        // reopening the socket, including when the connection slows down.
        internal int ProbeInterval(int configuredMs, double now)
        {
            int sample = RecentRoundTrip(now);
            int prior = Math.Max(previousRoundTrip, earlierRoundTrip);
            if (earlierRoundTrip > 0 && now - earlierAt <= 1 && prior < 80 && sample > 2 * prior)
                sample = prior;
            return ResendLimit(configuredMs, sample);
        }

        internal static int ResendLimit(int configuredMs, int roundTripMs)
        {
            int sample = Math.Max(0, Math.Min(configuredMs, roundTripMs));
            // Short hops need less slack for jitter. Retain the larger
            // margin for longer round trips.
            int margin = sample < 80 ? Math.Max(10, sample / 4) : sample / 2;
            return Math.Min(configuredMs, Math.Max(45, sample + margin));
        }

        internal bool Due(Stage stage, double now, long bytesIn, int roundTripMs = 0)
        {
            if (roundTripMs > 0 && (bytesIn != received || lastRoundTrip == 0 || current != stage))
            {
                if (bytesIn != received)
                {
                    earlierRoundTrip = previousRoundTrip;
                    earlierAt = previousAt;
                    previousRoundTrip = lastRoundTrip;
                    previousAt = measuredAt;
                }
                lastRoundTrip = roundTripMs;
                measuredAt = now;
            }
            if (stage != current)
            {
                measuredApproval = stage == Stage.FirstSnapshot && current == Stage.Join &&
                    bytesIn > received && roundTripMs > 0 && roundTripMs <= 50 &&
                    previousRoundTrip > 0 && previousRoundTrip <= 50 &&
                    previousAt >= entered && now - previousAt <= 1;
                current = stage;
                entered = since = now;
                atEntry = bytesIn;
            }
            if (roundTripMs <= 0) roundTripMs = RecentRoundTrip(now);
            if (bytesIn != received) since = now;
            received = bytesIn;
            if (stage == Stage.None || retries >= MaximumRetries)
                return false;

            // Allow several packet retransmissions before reopening. Back off
            // for a repeatedly unreachable hop, not for every earlier failure.
            // Only shorten silent exchanges. A first world can span many
            // datagrams, and an incomplete reply needs time for gap repair.
            bool progress = since > entered;
            // A small datagram queued alongside the join response can be
            // dispatched one frame later. Count it for idle time, but reserve
            // the longer fragment window for later or larger arrivals.
            if (stage == Stage.FirstSnapshot && since - entered <= .04 &&
                bytesIn >= atEntry && bytesIn - atEntry <= 64)
                progress = false;
            // Two quick responses on the Game connection allow an earlier
            // retry only if absolutely nothing followed the approval.
            double roomWait = measuredApproval && bytesIn == atEntry ? .18 : .24;
            double floor = roundTripMs <= 0 ? .625 : progress ? .375 :
                stage == Stage.FirstSnapshot ? roomWait : .20;
            double idle = Math.Max(floor, Math.Min(2, .004 * roundTripMs));
            // A newly approved room has already answered on all three hops.
            // Don't charge it the backoff for a previous, abandoned room.
            if (stage == Stage.FirstSnapshot)
            {
                if (progress) idle = Math.Max(.625, idle);
            }
            else if (stage == lastFailure) idle += .375 * consecutive;

            // Receiving packets helps on a slow connection, but keep-alive
            // traffic must never extend a stuck stage indefinitely.
            double limit = Math.Max(1.5, idle * 2);
            if (stage == Stage.Join)
            {
                // The server checks for a live owner for up to 1.25 s. A
                // missing reply must still be retried before hello expires.
                idle = Math.Max(1.5, idle);
                limit = 3.75;
            }
            if (stage == Stage.FirstSnapshot) limit = 8;
            if (now - since < idle && now - entered < limit)
                return false;

            consecutive = stage == lastFailure ? consecutive + 1 : 1;
            lastFailure = stage;
            ++retries;
            current = Stage.None;
            return true;
        }
    }
}
