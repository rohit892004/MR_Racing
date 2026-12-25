using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// The program that runs on a computer instead of a headset. Without anything behind its name it is a server for the
    /// Wi-Fi at home. With -digit it is one of the servers on the internet. With -robot it is a player that drives by itself.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ServerMain : MonoBehaviour
    {
        [SerializeField] OnlineSettings settings;

        RoomServer server;
        ServerWords words;
        StreamWriter diary;
        readonly List<BadNetwork> badNetworks = new List<BadNetwork>();
        float healthAt;
        bool saidGoodbye;

        public RoomServer Server => server;

        void Start()
        {
            words = new ServerWords(Environment.GetCommandLineArgs());
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Application.wantsToQuit += SayGoodbye;
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            if (words.Has("diary")) diary = new StreamWriter(words.Text("diary"), false) { AutoFlush = true };
            if (words.Has("robot")) gameObject.AddComponent<Robot>().Begin(settings, words, Say);
            else if (words.Has("badnetwork")) StartBadNetwork();
            else StartServer();
        }

        // -badnetwork 7901 -to 127.0.0.1:7801 -delay 0.08 -jitter 0.04 -loss 0.05: like the server on 7801, but bad.
        void StartBadNetwork()
        {
            int port = words.Number("badnetwork", 7901);
            string[] to = words.Text("to", "127.0.0.1:7777").Split(':');
            for (int i = 0; i < 2; i++)
                badNetworks.Add(new BadNetwork(port - i, to[0], int.Parse(to[1]) - i, words.Decimal("delay", 0.06f), words.Decimal("jitter", 0.04f), words.Decimal("loss", 0.03f)));
            Say($"Bad network on port {port}.");
        }

        void StartServer()
        {
            int digit = words.Number("digit", 0);
            var plan = new ServerPlan
            {
                kind = digit > 0 ? ServerKind.Internet : ServerKind.Computer,
                digit = digit,
                name = FinderPackets.PlainName(words.Text("name", digit > 0 ? "Server " + digit : "This computer")),
                port = words.Number("gameport", ServerList.UsualPort),
                listensOn = words.Text("listen", "0.0.0.0"),
                mostRooms = Mathf.Clamp(words.Number("rooms", digit > 0 ? 50 : 8), 1, 500),
                next = Digits(words.Text("next", "")),
                others = ServerList.Parse(words.Has("servers") ? words.Text("servers").Replace(';', '\n') : settings.servers),
                secret = words.Text("secret"),
                certificate = ReadFile("certificate"),
                certificateKey = ReadFile("key"),
            };
            if (plan.kind == ServerKind.Internet && string.IsNullOrEmpty(plan.secret)) Say("No RACER_SECRET is set. When another server goes down, its rooms can't move here.");
            if (plan.kind == ServerKind.Internet && plan.certificate == null) Say("No certificate is set. The connection is not encrypted.");
            server = RoomServer.Launch(settings, Wire.Make(settings), plan, false);
            if (server == null)
            {
                Say($"Port {plan.port} is taken. Is another server running?");
                Application.Quit(1);
                return;
            }
            server.Log = Say;
            Say($"Server '{plan.name}' is open on port {server.Plan.port}, for up to {plan.mostRooms} rooms.");
            if (!Application.isBatchMode) gameObject.AddComponent<ServerWindow>().Show(this);
        }

        string ReadFile(string word)
        {
            string path = words.Text(word);
            if (path == null) return null;
            if (File.Exists(path)) return File.ReadAllText(path);
            Say($"There is no file {path}.");
            return null;
        }

        static byte[] Digits(string list)
        {
            var digits = new List<byte>();
            foreach (string one in list.Split(','))
                if (byte.TryParse(one.Trim(), out byte digit) && digit > 0 && digit < 10) digits.Add(digit);
            return digits.ToArray();
        }

        void Say(string text)
        {
            string line = $"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss.fff} {text}";
            Debug.Log(line);
            diary?.WriteLine(line);
        }

        // Whoever looks after the server can see that it is alive: this file is never older than a few seconds.
        void Update()
        {
            float hole = words.Decimal("holeat", float.PositiveInfinity);
            foreach (BadNetwork network in badNetworks) network.isDown = Time.unscaledTime > hole && Time.unscaledTime < hole + words.Decimal("holefor", 3f);
            if (server == null || Time.unscaledTime < healthAt) return;
            healthAt = Time.unscaledTime + 5f;
            string file = words.Text("health");
            if (file != null) File.WriteAllText(file, $"rooms {server.House.Rooms.Count}\nplayers {server.DeviceCount}\n");
        }

        // The goodbye needs a moment to get out. With it, everybody is on the next server a second later.
        bool SayGoodbye()
        {
            if (saidGoodbye || server == null) return true;
            saidGoodbye = true;
            server.Close();
            Invoke(nameof(Quit), 0.6f);
            return false;
        }

        void Quit() => Application.Quit(0);

        void OnDestroy() => Application.wantsToQuit -= SayGoodbye;

        void OnApplicationQuit()
        {
            foreach (BadNetwork network in badNetworks)
            {
                Say($"Bad network: passed {network.Passed}, lost {network.Lost}");
                network.Dispose();
            }
            diary?.Dispose();
        }
    }
}
