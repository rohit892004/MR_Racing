// Temporary. Written by Claude to find out why furniture isn't detected. Goes away with the Setup Check folder.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Meta.XR;
using Meta.XR.MRUtilityKit;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]

namespace RoomRacer
{
    sealed class RoomReport : MonoBehaviour
    {
        readonly Dictionary<string, int> seen = new Dictionary<string, int>();
        EnvironmentRaycastManager sensors;
        Transform aim;
        float nextCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Application.isEditor && !Application.isBatchMode) new GameObject("Room Report").AddComponent<RoomReport>();
        }

        static string file;

        // Into a file of the game's own, because the headset's log only goes back a few seconds.
        static void Say(string text)
        {
            if (file == null)
            {
                file = System.IO.Path.Combine(Application.persistentDataPath, "report.txt");
                System.IO.File.WriteAllText(file, "");
            }
            System.IO.File.AppendAllText(file, $"{System.DateTime.Now:HH:mm:ss} {text}\n");
        }

        static string V(Vector3 v) => $"({v.x:0.00} {v.y:0.00} {v.z:0.00})";

        void Start()
        {
            Say($"report starts, first picture {Time.realtimeSinceStartup:0.0} s after the start of Unity");
            foreach (InputDevice device in InputSystem.devices) Say("input there: " + Describe(device));
            InputSystem.onDeviceChange += (device, change) => Say($"input {change}: {Describe(device)}");
            Show.Say = Say;
            OVRManager.InputFocusLost += () => Say("Meta: buttons gone");
            OVRManager.InputFocusAcquired += () => Say("Meta: buttons back");
            OVRManager.VrFocusLost += () => Say("Meta: covered");
            OVRManager.VrFocusAcquired += () => Say("Meta: in front");
            OVRManager.HMDUnmounted += () => Say("Meta: headset off");
            OVRManager.HMDMounted += () => Say("Meta: headset on");
            if (MRUK.Instance != null) MRUK.Instance.RegisterSceneLoadedCallback(() => StartCoroutine(Report()));
            var rig = FindAnyObjectByType<OVRCameraRig>();
            if (rig != null) aim = rig.rightControllerAnchor;
            Application.logMessageReceived += (text, stack, type) => { if (type != LogType.Log) Say($"[{type}] {text}"); };
            var builder = FindAnyObjectByType<TrackBuilder>();
            if (builder == null) return;
            builder.TrackChanged += () =>
            {
                var line = new StringBuilder($"track closed={builder.Path.IsClosed} issues={builder.Path.Issues} length={builder.Path.Length:0.00} points");
                foreach (Vector3 point in builder.Layout.Points) line.Append(' ').Append(V(point));
                Say(line.ToString());
            };
        }

        static string Describe(InputDevice device) =>
            $"{device.GetType().Name} '{device.displayName}' {device.description.product} {device.description.capabilities}";

        string lastPad = "";
        float nextCar;
        Car car;
        Game game;
        Race race;
        string page = "";
        int frames;
        int slow;
        float worst;

        static T Get<T>(object from, string name) => (T)from.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(from);

        readonly float[] heard = new float[1024];
        float nextListen;
        float loudest;

        // Is there really sound coming out of the game?
        void Listen()
        {
            AudioListener.GetOutputData(heard, 0);
            foreach (float sample in heard) loudest = Mathf.Max(loudest, Mathf.Abs(sample));
            if (Time.unscaledTime < nextListen) return;
            nextListen = Time.unscaledTime + 3f;
            var line = new StringBuilder($"sound: loudest {loudest:0.000} volume {AudioListener.volume:0.0} paused {AudioListener.pause} rate {AudioSettings.outputSampleRate} mode {AudioSettings.speakerMode} plugin {AudioSettings.GetSpatializerPluginName()} |");
            loudest = 0f;
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (source.isPlaying) line.Append($" {(source.clip != null ? source.clip.name : "?")}:{source.volume:0.00}{(source.spatialize ? "s" : "")}{(source.isVirtual ? "v" : "")}@{source.time:0.0}");
            Say(line.ToString());
        }

        // Which card is shown, and how each race goes.
        void WatchGame()
        {
            if (game == null) game = FindAnyObjectByType<Game>();
            if (game == null) return;
            CardPage shown = game.Stage?.Card.Page;
            string now = shown == null ? "none" : shown.line != null ? "line " + shown.line.name : $"{shown.small} | {shown.title} | {shown.text}";
            if (now != page) Say("card: " + now);
            page = now;
            if (game.Race == race) return;
            race = game.Race;
            if (race == null) { Say("race: none"); return; }
            Say($"race: {race.Goal} laps {race.Laps} gates {race.GatesToPass} sparks {race.SparksToCatch} time {race.TimeLeft:0.0}");
            Race this_ = race;
            race.Ended += () => Say($"race ended: won {this_.HasWon} laps {this_.LapsDone}/{this_.Laps} gates {this_.GatesPassed}/{this_.GatesToPass} sparks {this_.SparksCaught}/{this_.SparksToCatch} time {this_.Seconds:0.0} left {this_.TimeLeft:0.0} best {this_.BestLap:0.0}");
        }

        RoomRacer.Online.Together together;
        RoomRacer.Online.RoomClient client;
        float nextOnline;

        // What the online part does: every attempt to connect, and every two seconds how it is going.
        void WatchOnline()
        {
            if (together == null) together = FindAnyObjectByType<RoomRacer.Online.Together>();
            if (together == null) return;
            if (client != together.Client)
            {
                client = together.Client;
                if (client != null) client.Log = text => Say("online: " + text);
                Say(client != null ? $"online: on, name {client.Name}, network {Application.internetReachability}" : "online: off");
            }
            if (client == null || Time.unscaledTime < nextOnline) return;
            nextOnline = Time.unscaledTime + 2f;
            var line = new StringBuilder($"online: {client.State} ping {client.Ping * 1000.0:0} silence {client.Silence:0.0} host {client.IsHost} seat {client.MySeat} phase {client.Sheet?.phase} epoch {client.Sheet?.epoch} seats");
            if (client.Sheet != null) foreach (var seat in client.Sheet.seats) line.Append($" {seat.number}:{seat.Label}{(seat.isConnected ? "" : "!")}{(seat.isReady ? "+" : "")}{(seat.races ? "r" : "")}");
            line.Append(" | servers");
            foreach (var server in client.Finder.Found()) line.Append($" {server.card.name}@{server.address}:{server.card.gamePort} {server.ping * 1000.0:0}ms rooms {server.card.rooms.Count}");
            Say(line.ToString());
        }

        bool wasHere = true;

        void Update()
        {
            if (Attention.IsHere != wasHere)
            {
                wasHere = Attention.IsHere;
                Say($"player is {(wasHere ? "back" : "away")}, time {Time.timeScale}");
            }
            frames++;
            if (Time.unscaledDeltaTime > 0.0155f) slow++;
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            WatchGame();
            WatchOnline();
            Listen();
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                string now = $"go {pad.rightTrigger.ReadValue():0.0} brake {pad.leftTrigger.ReadValue():0.0} steer {pad.leftStick.x.ReadValue():0.0} A {pad.buttonSouth.isPressed} B {pad.buttonEast.isPressed} Y {pad.buttonNorth.isPressed}";
                if (now != lastPad) Say("pad: " + now);
                lastPad = now;
            }

            if (car == null) car = FindAnyObjectByType<Car>();
            if (car == null || Time.time < nextCar) return;
            nextCar = Time.time + 1f;
            Say($"car at {V(car.transform.position)} speed {car.Speed:0.00} wheels {car.WheelsOnGround} on road {car.IsOnRoad} up {car.transform.up.y:0.00} fps {1f / Time.smoothDeltaTime:0} frames {frames} slow {slow} worst {worst * 1000f:0} ms");
            frames = slow = 0;
            worst = 0f;
        }

        void OnApplicationFocus(bool focus) => Say("focus " + focus);
        void OnApplicationPause(bool paused) => Say("paused " + paused);

        IEnumerator Report()
        {
            yield return new WaitForSeconds(1f);
            foreach (MRUKRoom room in MRUK.Instance.Rooms)
            {
                MRUKAnchor scan = room.GlobalMeshAnchor;
                Mesh mesh = scan != null ? scan.GlobalMesh : null;
                Say($"room local={room.IsLocal} parts={room.Anchors.Count} scan={(scan != null)} vertices={(mesh != null ? mesh.vertexCount : 0)}");
                foreach (MRUKAnchor part in room.Anchors)
                {
                    string plane = part.PlaneRect.HasValue ? $"plane {part.PlaneRect.Value.width:0.00}x{part.PlaneRect.Value.height:0.00}" : "no plane";
                    string volume = part.VolumeBounds.HasValue ? "volume " + V(part.VolumeBounds.Value.size) : "no volume";
                    Say($"  {part.Label} at {V(part.transform.position)} {plane} {volume}");
                }
            }

            Physics.SyncTransforms();
            Bounds floor = default;
            bool any = false;
            foreach (Collider part in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                var shape = part as MeshCollider;
                Say($"  collider {part.name} {part.GetType().Name} on={part.enabled} layer={part.gameObject.layer} centre={V(part.bounds.center)} size={V(part.bounds.size)} vertices={(shape != null && shape.sharedMesh != null ? shape.sharedMesh.vertexCount : 0)}");
                if (!part.name.StartsWith("FLOOR")) continue;
                if (any) floor.Encapsulate(part.bounds); else floor = part.bounds;
                any = true;
            }
            if (!any) yield break;

            // How high the scan is above the floor, in steps of 10 cm, seen from above.
            var heights = new SortedDictionary<int, int>();
            var hitBy = new Dictionary<string, int>();
            for (float x = floor.min.x; x <= floor.max.x; x += 0.1f)
                for (float z = floor.min.z; z <= floor.max.z; z += 0.1f)
                {
                    var top = new Vector3(x, floor.max.y + 1.9f, z);
                    if (!Physics.Raycast(top, Vector3.down, out RaycastHit hit, 2.5f)) { Add(hitBy, "nothing"); continue; }
                    int step = Mathf.RoundToInt((hit.point.y - floor.max.y) * 10f);
                    heights.TryGetValue(step, out int n);
                    heights[step] = n + 1;
                    Add(hitBy, hit.collider.name);
                }
            var line = new StringBuilder("heights above floor (dm:count)");
            foreach (var pair in heights) line.Append($" {pair.Key}:{pair.Value}");
            Say(line.ToString());
            Say("hit by " + Text(hitBy));
        }

        static void Add(Dictionary<string, int> counts, string key)
        {
            counts.TryGetValue(key, out int n);
            counts[key] = n + 1;
        }

        static string Text(Dictionary<string, int> counts)
        {
            var line = new StringBuilder();
            foreach (var pair in counts) line.Append($"{pair.Key}={pair.Value} ");
            return line.ToString();
        }

        void LateUpdate()
        {
            if (aim == null) return;
            if (sensors == null) sensors = FindAnyObjectByType<EnvironmentRaycastManager>();
            var ray = new Ray(aim.position, aim.forward);

            string live = "no sensors";
            EnvironmentRaycastHit real = default;
            if (sensors != null && sensors.enabled)
            {
                sensors.Raycast(ray, out real, 8f);
                live = real.status.ToString();
            }
            Add(seen, live);

            if (OVRInput.GetDown(OVRInput.RawButton.RIndexTrigger))
            {
                string scan = Physics.Raycast(ray, out RaycastHit hit, 8f, ~((1 << 2) | (1 << 6)))
                    ? $"{hit.collider.name} at {V(hit.point)} {hit.distance:0.00} m, tilt {Vector3.Angle(hit.normal, Vector3.up):0}" : "nothing";
                Say($"trigger from {V(ray.origin)} to {V(ray.direction)} | scan: {scan} | live: {live} at {V(real.point)} {Vector3.Distance(ray.origin, real.point):0.00} m, tilt {Vector3.Angle(real.normal, Vector3.up):0}, sure {real.normalConfidence:0.0}");
            }

            if (Time.time < nextCount) return;
            nextCount = Time.time + 20f;
            Say("live view in the last 20 s: " + Text(seen));
            seen.Clear();
        }
    }
}
