using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;

namespace RoomRacer.Online
{
    /// <summary>One of the servers on the internet.</summary>
    public sealed class ServerEntry
    {
        /// <summary>1 to 8. The codes of its rooms start with it. 0 is a room on the Wi-Fi, and 9 one behind a relay.</summary>
        public int digit;
        /// <summary>The city, as the players see it.</summary>
        public string name;
        public string host;
        /// <summary>The game's port. The port before it answers questions.</summary>
        public int port;
        /// <summary>The connection is encrypted, and the server has to show a certificate for its host name.</summary>
        public bool isSecure;

        IPAddress resolved;
        DateTime resolvedAt;

        /// <summary>The number address of the host, or null. It can take a while, so only call it from another thread.</summary>
        public IPAddress Resolve()
        {
            if (resolved != null && (DateTime.UtcNow - resolvedAt).TotalMinutes < 10.0) return resolved;
            if (resolved == null && (DateTime.UtcNow - resolvedAt).TotalSeconds < 5.0) return null;
            resolvedAt = DateTime.UtcNow;
            if (IPAddress.TryParse(host, out IPAddress number)) return resolved = number;
            try
            {
                foreach (IPAddress address in Dns.GetHostAddresses(host))
                    if (address.AddressFamily == AddressFamily.InterNetwork) return resolved = address;
            }
            catch (Exception)
            {
                // No internet, or the name is wrong.
            }
            return resolved;
        }
    }

    /// <summary>
    /// The list of servers is a small text, one server in a line: digit | city | host | port | secure. The game brings one
    /// along and looks for a newer one online. So a new city needs no new version of the game.
    /// </summary>
    public static class ServerList
    {
        public const int UsualPort = 7777;

        public static ServerEntry[] Parse(string text)
        {
            var list = new List<ServerEntry>();
            foreach (string line in (text ?? "").Split('\n'))
            {
                string[] part = line.Split('|');
                if (line.TrimStart().StartsWith("#") || part.Length < 3) continue;
                var entry = new ServerEntry { name = FinderPackets.PlainName(part[1]), host = part[2].Trim(), port = UsualPort };
                if (!int.TryParse(part[0].Trim(), out entry.digit) || entry.digit < 1 || entry.digit > 8) continue;
                if (part.Length > 3 && int.TryParse(part[3].Trim(), out int port) && port > 1 && port < 65536) entry.port = port;
                entry.isSecure = part.Length > 4 && part[4].Trim() == "secure";
                if (entry.host.Length == 0 || entry.host.Length > 200 || list.Exists(one => one.digit == entry.digit)) continue;
                list.Add(entry);
            }
            return list.ToArray();
        }
    }
}
