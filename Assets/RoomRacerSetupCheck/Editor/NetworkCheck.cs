// Temporary. Written by Claude, goes away with the Setup Check folder.
// Why do the laptop and the headset not find each other? Looks at the addresses of both and tries the way between them.
using System;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using RoomRacer.Online;

namespace RoomRacer.SetupCheck
{
    static class NetworkCheck
    {
        public static void Run(Func<string, string> adb)
        {
            var text = new StringBuilder($"{DateTime.Now:HH:mm:ss}\n");
            string laptop = null;
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                bool hasGateway = card.GetIPProperties().GatewayAddresses.Count > 0;
                foreach (UnicastIPAddressInformation one in card.GetIPProperties().UnicastAddresses)
                {
                    if (one.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    text.AppendLine($"laptop {card.NetworkInterfaceType} '{card.Description}': {one.Address} mask {one.IPv4Mask} gateway {hasGateway}");
                    if (hasGateway && laptop == null) laptop = one.Address.ToString();
                }
            }
            string all = adb("shell ip -4 -o addr show");
            string headset = null;
            foreach (Match found in Regex.Matches(all, @"\d+: (\S+)\s+inet (\d+\.\d+\.\d+\.\d+)/(\d+)"))
            {
                if (found.Groups[1].Value == "lo") continue;
                text.AppendLine($"headset {found.Groups[1].Value}: {found.Groups[2].Value}/{found.Groups[3].Value}");
                if (headset == null || found.Groups[1].Value.StartsWith("wlan")) headset = found.Groups[2].Value;
            }
            if (headset == null) text.AppendLine("the headset has no address: " + all);
            else
            {
                using (var ping = new Ping())
                    for (int i = 0; i < 3; i++)
                    {
                        PingReply reply = ping.Send(headset, 1500);
                        text.AppendLine($"laptop to headset: {reply.Status} {reply.RoundtripTime} ms");
                    }
                if (laptop != null) text.AppendLine("headset to laptop: " + adb("shell ping -c 3 -W 2 " + laptop).Trim().Replace("\r", "").Replace("\n", " / "));
                text.AppendLine("headset to the internet: " + adb("shell ping -c 2 -W 2 8.8.8.8").Trim().Replace("\r", "").Replace("\n", " / "));

                // The game's own question, straight to the headset and to everybody.
                using (var direct = new Finder(new[] { new ServerEntry { digit = 1, name = "Headset", host = headset, port = 7777 } }, false))
                using (var wifi = new Finder())
                {
                    Thread.Sleep(5500);
                    foreach (FoundServer one in direct.Found()) text.AppendLine($"asked directly: {one.card.name} at {one.address}, {one.ping * 1000.0:0} ms, {one.card.rooms.Count} rooms");
                    foreach (FoundServer one in wifi.Found()) text.AppendLine($"asked everybody: {one.card.name} at {one.address}, {one.ping * 1000.0:0} ms, {one.card.rooms.Count} rooms");
                    text.AppendLine($"direct {direct.Found().Count}, everybody {wifi.Found().Count}");
                }
            }
            File.WriteAllText("Logs/RoomRacer/network.txt", text.ToString());
        }
    }
}
