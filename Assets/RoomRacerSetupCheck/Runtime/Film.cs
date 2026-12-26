// Temporary. Written by Claude to film the game for the trailer. Goes away with the Setup Check folder.
// Everything that is filmed is the game itself: its road, cars, lamps and signs, driven by its own physics. Only the room is
// drawn, and the cars of the other players drive as they did in a real race over the internet that FilmRace wrote down.
#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using RoomRacer.Online;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The robot, with a boost button and a lane of its own.</summary>
    public sealed class FilmDriver : CarInput
    {
        public float gas = 1f;
        public float lane;
        public bool boosts;
        public bool stops;
        CarOnTrack racer;

        public override bool PutBackPressed => false;

        public override CarControls Controls
        {
            get
            {
                if (racer == null) racer = GetComponent<CarOnTrack>();
                if (racer.Path.Length <= 0f) return default;
                CarControls hands = RobotCarInput.Drive(racer.Car, racer.Path, racer.Place, gas);
                hands.steer = RobotCarInput.SteerForRoad(racer.Car, racer.Path, racer.Place, lane);
                hands.boost = boosts;
                // A brake that is held on turns into the reverse gear, so the hand brake takes over when it stands.
                if (stops) hands = racer.Car.Speed > 0.25f ? new CarControls { brake = 0.75f, steer = -0.25f } : new CarControls { handbrake = true };
                return hands;
            }
        }
    }

    [DefaultExecutionOrder(-200)]
    public sealed class Film : MonoBehaviour
    {
        struct View
        {
            public Vector3 eye;
            public Vector3 at;
            public float fov;
            public float lens;
            public float roll;
        }

        const string Out = "Logs/RoomRacer/film/";
        const float Bar = 240f / 118f;

        Game game;
        TrackBuilder builder;
        CarOnTrack racer;
        AutoButtons buttons;
        Action done;
        string[] wanted;
        Stage stage;
        Steps steps;
        Camera eyes;
        Camera eye;
        FilmTape tape;
        FilmDriver driver;

        // Quality: so many steps of time for one frame, so many of them while the shutter is open, and so many pictures in each.
        int stepsInFrame = 8;
        int openFor = 4;
        int rays = 4;
        int bits = 80000000;

        Func<float, View> looks;
        View seenNow;
        int[] photoAt = Array.Empty<int>();
        Pose last;
        readonly List<(float at, Action what)> cues = new List<(float, Action)>();
        string shot = "";
        float clock;
        int step;
        int frame;
        int frames;
        bool rolls;
        bool records;
        readonly StringBuilder heard = new StringBuilder();
        readonly StringBuilder driven = new StringBuilder();
        readonly Dictionary<AudioSource, (AudioClip clip, int at)> playing = new Dictionary<AudioSource, (AudioClip, int)>();

        static T Get<T>(object from, string name) => (T)from.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from);

        CardPage Page() => game.Stage?.Card.Page;

        public void Begin(Game game, TrackBuilder builder, CarOnTrack racer, AutoButtons buttons, string what, Action done)
        {
            this.game = game;
            this.builder = builder;
            this.racer = racer;
            this.buttons = buttons;
            this.done = done;
            wanted = what.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
            buttons.rests = true;
            StartCoroutine(Show.Guard(Play(), Finish));
        }

        static readonly string[] Kinds = { "small", "photos" };

        bool Wants(string name) => wanted.All(word => Kinds.Contains(word)) || wanted.Any(word => !Kinds.Contains(word) && name.StartsWith(word));

        // Photos for the store: one sharp moment instead of a moving scene, some of them from where the player stands.
        bool takesPhotos;

        Dictionary<string, (float[] at, Func<float, View> view)> Photos() => new Dictionary<string, (float[], Func<float, View>)>
        {
            // The hand that draws moves along with the scene's own view.
            ["b_draw"] = (new[] { 2.6f, 3.4f, 4.2f, 4.9f, 5.3f, 6.2f }, null),
            ["c_grid"] = (new[] { 1.5f, 2.6f, 3.4f }, t => Look(new Vector3(1.40f, 0.12f, -1.02f), new Vector3(1.6f, 0.145f, 0.40f), 38f, 0.0015f)),
            ["d2_box"] = (new[] { 1.3f, 1.4f, 1.45f, 1.5f, 1.55f, 1.6f }, t => Look(new Vector3(-0.36f, 0.26f, -3.40f), new Vector3(-0.62f, 0.17f, -2.28f), 52f, 0.0015f)),
            ["d3_orbit"] = (new[] { 0.1f, 0.5f, 0.9f, 1.3f, 1.8f, 2.3f, 2.6f, 2.95f }, t => Look(new Vector3(0.12f, 1.42f, -2.72f), new Vector3(-0.98f, 0f, -0.28f), 50f)),
            ["d4_table"] = (new[] { 1.7f, 2.0f, 2.25f }, t => Look(new Vector3(0.36f, 0.20f, 0.92f), new Vector3(-0.85f, 0.15f, 1.60f), 50f, 0.0015f)),
            ["e1_night"] = (new[] { 0.9f, 1.9f, 2.5f }, t => Chase(0.70f, 0.36f, 0.70f, 0.05f, 56f)),
            ["e2_night"] = (new[] { 1.2f, 1.5f, 1.75f, 1.9f, 2.1f, 2.4f }, t => Look(new Vector3(0.62f, 1.12f, -1.72f), new Vector3(-0.72f, 0f, -0.18f), 52f)),
            ["f_finish"] = (new[] { 1.15f, 1.5f, 2.7f }, t => Look(new Vector3(1.06f, 0.14f, -1.06f), new Vector3(1.62f, 0.24f, -0.28f), 50f, 0.0015f)),
        };

        void Finish()
        {
            Time.captureDeltaTime = 0f;
            tape?.Dispose();
            tape = null;
            Directory.CreateDirectory(Out);
            if (takesPhotos)
            {
                done();
                return;
            }
            string kind = wanted.Contains("small") ? "small" : "big";
            File.WriteAllText($"{Out}{kind}/sounds.txt", heard.ToString());
            File.WriteAllText($"{Out}{kind}/speed.txt", driven.ToString());
            done();
        }

        // ------------------------------------------------------------------ the camera

        IEnumerator Play()
        {
            Progress.HasMetMira = true;
            bool isSmall = wanted.Contains("small");
            takesPhotos = wanted.Contains("photos");
            if (isSmall)
            {
                stepsInFrame = 4;
                openFor = 1;
                rays = 1;
                bits = 9000000;
            }
            if (takesPhotos) stepsInFrame = 4;
            tape = isSmall ? new FilmTape(960, 540) : new FilmTape(2560, 1440);
            Directory.CreateDirectory(Out + (isSmall ? "small" : "big"));
            float start = Time.unscaledTime;
            while ((Page() == null || Page().title != "ROOM RACER") && Time.unscaledTime < start + 25f) yield return null;
            stage = game.Stage;
            steps = Get<Steps>(game, "steps");

            // The game's own eyes stay switched on, because all signs turn to them. The film camera follows them and takes the pictures.
            eyes = Camera.main;
            foreach (MonoBehaviour one in eyes.GetComponents<MonoBehaviour>())
                if (one.GetType().Name == "FlyCamera") one.enabled = false;
            eye = new GameObject("Film Camera", typeof(Camera)).GetComponent<Camera>();
            eye.CopyFrom(eyes);
            eye.enabled = false;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = Color.black;
            eye.nearClipPlane = 0.02f;
            eye.allowMSAA = true;
            eyes.cullingMask = 0;
            driver = racer.gameObject.AddComponent<FilmDriver>();
            StartCoroutine(TakePictures());

            Idle();
            Time.captureDeltaTime = 1f / (FilmTape.Rate * stepsInFrame);
            yield return Wait(2f);
            Show.Say($"road {builder.Path.Length:0.00} m, {builder.Path.Issues}, narrowest {builder.Path.Narrowest:0.00}");
            if (Wants("a")) yield return RoomAndPortal();
            if (Wants("b")) yield return Drawing();
            if (Wants("c") || Wants("d")) yield return Racing();
            if (Wants("e")) yield return Night();
            if (Wants("f")) yield return Finishing();
            Finish();
        }

        // Nothing goes on in the game but what the film asks for.
        void Idle()
        {
            steps.Run(Nothing());
            stage.CleanUp();
            stage.Card.Hide();
            stage.Music.Play(Tune.None);
        }

        static IEnumerator Nothing()
        {
            for (;;) yield return null;
        }

        static IEnumerator Wait(float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime) yield return null;
        }

        void Cue(float at, Action what) => cues.Add((at, what));

        IEnumerator Roll(string name, int count, Func<float, View> view)
        {
            shot = name;
            looks = view;
            clock = 0f;
            step = frame = 0;
            frames = count;
            records = Wants(name);
            if (takesPhotos)
            {
                records = false;
                if (Photos().TryGetValue(name, out var photo) && Wants(name))
                {
                    looks = photo.view ?? view;
                    photoAt = photo.at.Select(at => Mathf.RoundToInt(at * FilmTape.Rate)).ToArray();
                }
                else photoAt = Array.Empty<int>();
            }
            if (records) tape.Open($"{Out}{(wanted.Contains("small") ? "small" : "big")}/{name}.mp4", bits);
            rolls = true;
            float started = Time.realtimeSinceStartup;
            while (rolls) yield return null;
            cues.Clear();
            if (!records) yield break;
            Show.Say($"{name}: {tape.Frames} frames in {Time.realtimeSinceStartup - started:0} s");
            tape.Close();
        }

        void Update()
        {
            if (!rolls) return;
            for (int i = 0; i < cues.Count; i++)
            {
                if (cues[i].at > clock + 0.0001f) continue;
                Action what = cues[i].what;
                cues.RemoveAt(i--);
                what();
            }
        }

        void LateUpdate()
        {
            if (looks == null || eyes == null) return;
            View view = seenNow = looks(clock);
            Quaternion turn = Quaternion.LookRotation(view.at - view.eye) * Quaternion.Euler(0f, 0f, view.roll);
            eyes.transform.SetPositionAndRotation(view.eye, turn);
            eyes.fieldOfView = view.fov;
            if (rolls) Listen();
        }

        IEnumerator TakePictures()
        {
            var end = new WaitForEndOfFrame();
            for (;;)
            {
                yield return end;
                if (!rolls || tape == null || eyes == null) continue;
                var now = new Pose(eyes.transform.position, eyes.transform.rotation);
                // A new scene begins somewhere else.
                Pose before = step == 0 && frame == 0 ? now : last;
                last = now;
                if (takesPhotos && step == 0 && photoAt.Contains(frame))
                {
                    const int Sharp = 48;
                    eye.fieldOfView = seenNow.fov;
                    tape.Expose(eye, now, now, Sharp, seenNow.lens, Vector3.Distance(seenNow.eye, seenNow.at), Sharp);
                    tape.Next($"{Out}photos/{shot}_{Array.IndexOf(photoAt, frame) + 1}.png");
                }
                if (records && step < openFor)
                {
                    View view = seenNow;
                    eye.fieldOfView = view.fov;
                    tape.Expose(eye, before, now, rays, view.lens, Vector3.Distance(view.eye, view.at), rays * openFor);
                    if (step == openFor - 1)
                    {
                        string still = frame == 0 || frame == frames / 2 || frame == frames - 1 ? $"{Out}{(wanted.Contains("small") ? "small" : "big")}/{shot}_{frame:000}.png" : null;
                        tape.Next(still);
                        driven.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.0000} {2:0.000} {3:0.000} {4}", shot, clock, racer.Car.isActiveAndEnabled ? racer.Car.Speed : 0f, Vector3.Distance(view.eye, racer.Car.transform.position), stage.Tank.IsBurning ? 1 : 0));
                    }
                }
                clock += Time.captureDeltaTime;
                if (++step < stepsInFrame) continue;
                step = 0;
                if (++frame >= frames) rolls = false;
            }
        }

        // Which sound starts when. The film is silent; its sound is put together from this list.
        void Listen()
        {
            foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (!source.isPlaying || source.clip == null)
                {
                    playing.Remove(source);
                    continue;
                }
                int at = source.timeSamples;
                bool isNew = !playing.TryGetValue(source, out var before) || before.clip != source.clip || at < before.at && !source.loop;
                playing[source] = (source.clip, at);
                if (!isNew) continue;
                Vector3 to = eyes.transform.InverseTransformPoint(source.transform.position);
                heard.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0} {1:0.000} {2} {3:0.000} {4:0.000} {5} {6:0.00} {7:0.00} {8:0.00}", shot, clock, source.clip.name.Replace(' ', '_'), source.volume, source.pitch, source.loop ? "loop" : "once", source.spatialBlend > 0f ? to.x : 0f, source.spatialBlend > 0f ? to.y : 0f, source.spatialBlend > 0f ? to.z : 0f));
            }
        }

        static View Look(Vector3 eye, Vector3 at, float fov, float lens = 0f, float roll = 0f) => new View { eye = eye, at = at, fov = fov, lens = lens, roll = roll };

        static float Soft(float t) => Mathf.Clamp01(t) * Mathf.Clamp01(t) * (3f - 2f * Mathf.Clamp01(t));

        static Vector3 Between(Vector3 from, Vector3 to, float t) => Vector3.LerpUnclamped(from, to, t);

        static int Frames(float bars) => Mathf.RoundToInt(bars * Bar * FilmTape.Rate);

        // ------------------------------------------------------------------ a: the room, and the door of light

        IEnumerator RoomAndPortal()
        {
            Idle();
            builder.Layout.Clear();
            racer.SetAway(true);
            stage.Room.Darkness = 0f;
            looks = t => Look(new Vector3(0.6f, 1.4f, -3.5f), new Vector3(-0.2f, 0.3f, 1.2f), 50f);
            yield return Wait(2f);
            Cue(2.05f, () => stage.Room.Darkness = 0.75f);
            yield return Roll("a1_room", Frames(3f) - 107, t => Look(Between(new Vector3(0.62f, 1.42f, -3.55f), new Vector3(0.42f, 1.10f, -2.95f), Soft(t / 3.2f)), new Vector3(-0.2f, 0.32f, 1.2f), 50f));

            var spot = new Vector3(0.05f, 0f, 0.35f);
            var lens = new Vector3(1.0f, 0.13f, -1.25f);
            Vector3 ahead = Vector3.ProjectOnPlane(spot - lens, Vector3.up).normalized;
            Vector3 aside = Vector3.Cross(Vector3.up, ahead);
            Cue(0.02f, () =>
            {
                Sounds.PlayAt(Sound.Zap, spot);
                stage.Effects.Arrive(spot);
            });
            Cue(0.30f, () => stage.Portal.Open(spot, -ahead, Vector3.up));
            Cue(1.42f, () => steps.Run(DriveOut(spot, ahead)));
            Cue(2.85f, () => stage.Portal.Close());
            Cue(3.05f, () => stage.Room.Darkness = 0f);
            yield return Roll("a2_portal", 107, t => Look(lens + aside * (0.10f - 0.05f * t) + Vector3.up * (0.03f * t), spot + Vector3.up * 0.13f - ahead * (0.12f * Soft(t / 3f)), 34f, 0.004f));
            stage.Visitor?.Show(false);
            stage.EndVisit();
        }

        // The same steps as in the game's own arrival.
        IEnumerator DriveOut(Vector3 spot, Vector3 ahead)
        {
            CarCopy arrived = stage.Invite(game.transform);
            arrived.Show(true);
            Lamp light = Lamp.Add(arrived.Transform.gameObject, "Headlight", stage.Look.light, 1.6f, 0.9f, 0.9f);
            light.angle = 42f;
            light.transform.localPosition = new Vector3(0f, 0.06f, racer.Car.Size.z * 0.22f);
            light.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            Vector3 aside = Vector3.Cross(Vector3.up, ahead);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
            {
                float way = 1f - (1f - t) * (1f - t);
                arrived.Transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(t * 1.8f));
                Quaternion turn = Quaternion.LookRotation(-ahead + aside * (0.35f * way));
                arrived.MoveTo(spot - ahead * Mathf.Lerp(-0.1f, 0.62f, way), turn, 0.72f * 2f * (1f - t) * Time.deltaTime / 1.3f);
                arrived.Steer(-18f * way);
                yield return null;
            }
            arrived.Transform.localScale = Vector3.one;
            for (;;) yield return null;
        }

        // ------------------------------------------------------------------ b: pulling a road through the room

        IEnumerator Drawing()
        {
            Idle();
            racer.SetAway(true);
            builder.Layout.Clear();
            builder.RoadWidth = 0.61f;
            List<Vector3> way = Evenly(FilmRoom.Road(), 0.04f);
            var hand = gameObject.AddComponent<PullingHand>();
            FieldInfo slot = typeof(TrackBuilder).GetField("input", BindingFlags.Instance | BindingFlags.NonPublic);
            object mouse = slot.GetValue(builder);
            slot.SetValue(builder, hand);
            Func<float, View> stands = t => Look(new Vector3(0.30f - 0.10f * Soft(t / 8f), 1.72f, -3.62f), new Vector3(-0.42f, 0f, 0.05f), 56f);
            looks = stands;
            hand.at = way[0];
            stage.Room.Darkness = 0f;
            yield return Wait(1.2f);
            builder.IsLocked = false;
            const float Starts = 0.35f;
            const float Speed = 3.6f;
            Cue(Starts - 0.05f, hand.Press);
            float closedAt = -1f;
            yield return Roll("b_draw", Frames(4f), t =>
            {
                View view = stands(t);
                hand.from = view.eye + Quaternion.LookRotation(view.at - view.eye) * new Vector3(0.24f, -0.30f, 0.42f);
                float far = Mathf.Max(0f, t - Starts) * Speed;
                int index = Mathf.FloorToInt(far / 0.04f);
                hand.at = index < way.Count - 1 ? Vector3.Lerp(way[index], way[index + 1], far / 0.04f - index) : way[0];
                if (builder.Layout.IsClosed && closedAt < 0f)
                {
                    closedAt = t;
                    hand.LetGo();
                    Show.Say($"the road closed after {t:0.00} s with {builder.Layout.Points.Count} balls, {builder.Path.Length:0.0} m, {builder.Path.Issues}");
                }
                if (closedAt >= 0f && t > closedAt + 0.25f) builder.IsLocked = true;
                return view;
            });
            Show.Say($"after drawing: closed {builder.Layout.IsClosed}, mending {builder.IsMending}, {builder.Path.Length:0.0} m, {builder.Path.Issues}");
            slot.SetValue(builder, mouse);
            Destroy(hand);
            builder.IsLocked = true;
        }

        // The line through the balls, as spots that lie evenly.
        static List<Vector3> Evenly(List<Vector3> balls, float gap)
        {
            var fine = new List<Vector3>();
            int n = balls.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = balls[(i + n - 1) % n], b = balls[i], c = balls[(i + 1) % n], d = balls[(i + 2) % n];
                for (int k = 0; k < 40; k++)
                {
                    float t = k / 40f;
                    fine.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }
            fine.Add(balls[0]);
            var even = new List<Vector3> { fine[0] };
            float left = gap;
            for (int i = 1; i < fine.Count; i++)
            {
                Vector3 from = fine[i - 1];
                float length = Vector3.Distance(from, fine[i]);
                while (length >= left && length > 0f)
                {
                    from = Vector3.MoveTowards(from, fine[i], left);
                    even.Add(from);
                    length -= left;
                    left = gap;
                }
                left -= length;
            }
            even.Add(balls[0]);
            return even;
        }

        // ------------------------------------------------------------------ c and d: four cars

        // A race over the internet, written down by FilmRace: where each car of the others was, thirty times a second.
        sealed class Rival
        {
            public int seat;
            public string name;
            public readonly List<(float at, CarReport car)> way = new List<(float, CarReport)>();
            public object car;

            public CarReport At(float time)
            {
                int i = way.FindIndex(one => one.at >= time);
                if (i <= 0) return way[i == 0 ? 0 : way.Count - 1].car;
                (float at, CarReport car) a = way[i - 1], b = way[i];
                float t = Mathf.InverseLerp(a.at, b.at, time);
                CarReport now = b.car;
                now.way = Mathf.Lerp(a.car.way, b.car.way, t);
                now.side = Mathf.Lerp(a.car.side, b.car.side, t);
                now.height = Mathf.Lerp(a.car.height, b.car.height, t);
                now.turn = Mathf.LerpAngle(a.car.turn, b.car.turn, t);
                now.nose = Mathf.LerpAngle(a.car.nose, b.car.nose, t);
                now.lean = Mathf.LerpAngle(a.car.lean, b.car.lean, t);
                now.speed = Mathf.Lerp(a.car.speed, b.car.speed, t);
                return now;
            }
        }

        static readonly Type OtherCarType = typeof(Together).Assembly.GetType("RoomRacer.Online.OtherCar");
        static readonly MethodInfo ShowOther = OtherCarType.GetMethod("Show");
        static readonly MethodInfo RemoveOther = OtherCarType.GetMethod("Remove");

        List<Rival> ReadRace()
        {
            var rivals = new List<Rival>();
            foreach (string line in File.ReadAllLines(Out + "race.txt"))
            {
                string[] words = line.Split(' ');
                if (words[0] == "name") rivals.Add(new Rival { seat = int.Parse(words[1]), name = string.Join(" ", words.Skip(2)) });
                if (words[0] != "car") continue;
                float[] n = words.Skip(3).Select(word => float.Parse(word, CultureInfo.InvariantCulture)).ToArray();
                rivals.Find(one => one.seat == int.Parse(words[1])).way.Add((float.Parse(words[2], CultureInfo.InvariantCulture), new CarReport
                {
                    way = n[0], side = n[1], height = n[2], turn = n[3], nose = n[4], lean = n[5], speed = n[6], steer = n[7], flags = (CarFlags)(int)n[8],
                }));
            }
            return rivals;
        }

        static readonly string[] Places = { "1st", "2nd", "3rd", "4th" };

        Course course;
        RoadRun run;
        float since;
        int lampsOn;
        bool isSigned;

        // The road can start at any of its balls. The rival of the story counts its metres from there.
        void LayRoad(float width, int first = 0)
        {
            List<Vector3> balls = FilmRoom.Road();
            builder.RoadWidth = width;
            builder.Layout.Set(balls.Skip(first).Concat(balls.Take(first)).ToList(), true);
        }

        void MakeOthers(List<Rival> rivals)
        {
            var model = new CarCopy(racer.Car, null);
            model.Transform.name = "Model For Other Cars";
            model.Show(false);
            foreach (Rival rival in rivals)
                rival.car = Activator.CreateInstance(OtherCarType, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { model, stage.Look, rival.seat }, null);
        }

        // One race: the lamps go on by the beat of the music, then all of them drive. Since is the time after GO.
        IEnumerator Conduct(List<Rival> rivals, float startPlace)
        {
            for (;;)
            {
                since += Time.deltaTime;
                int lamps = since >= 0f ? 3 : Mathf.Clamp(4 - Mathf.CeilToInt(-since / (Bar * 0.5f)), 0, 3);
                if (lamps > lampsOn || since >= 0f && stage.Seat.Driver != Driver.Player)
                {
                    lampsOn = lamps;
                    bool goes = since >= 0f;
                    stage.Arches.SetLamps(lamps, goes);
                    Sounds.Play(goes ? Sound.Go : Sound.Count);
                    if (goes)
                    {
                        stage.CarSign.Shout("GO!", stage.Look.good, 1f, 0.15f);
                        stage.Seat.Driver = Driver.Player;
                    }
                    else stage.CarSign.Shout((4 - lamps).ToString(), stage.Look.light, 0.8f, 0.13f);
                }
                Vector3 own = racer.Car.transform.position;
                run.Tick(racer.Place, own);
                float wanted = rivals.Average(one => one.At(since).way) + Lead(since);
                driver.gas = Mathf.Clamp(0.78f + (wanted - run.Way) * 0.7f, 0.3f, 1f);
                driver.boosts = since > 9.7f && since < 11.4f;
                int place = 1;
                foreach (Rival rival in rivals)
                {
                    CarReport car = rival.At(since);
                    if (car.way > Mathf.Max(run.Way, -0.3f)) place++;
                    Pose pose = OnRoad.PoseOf(car, builder.Path.Evaluate(startPlace + car.way));
                    ShowOther.Invoke(rival.car, new object[] { car, pose, rival.name, own, eyes.transform.position, Time.deltaTime });
                }
                if (isSigned) stage.CarSign.Show(new CarSignPage { left = $"{(place == 1 ? "<good>" : "")}{Places[Mathf.Clamp(place, 1, 4) - 1]}<> / {rivals.Count + 1}", right = $"[flag] {Mathf.Max(0f, run.MetresToGo):0} m", boost = stage.Tank.Level });
                yield return null;
            }
        }

        // How far ahead of the middle of the others the own car drives (metres).
        static float Lead(float time)
        {
            if (time < 1f) return 0.35f;
            if (time < 5.2f) return 0.50f;
            if (time < 8.6f) return Mathf.Lerp(0.50f, -0.62f, (time - 5.2f) / 2.6f);
            return time < 9.7f ? -0.62f : 1.8f;
        }

        IEnumerator Racing()
        {
            Idle();
            List<Rival> rivals = ReadRace();
            stage.Room.Darkness = 0f;
            LayRoad(0.95f);
            racer.SetAway(false);
            yield return Wait(0.3f);
            const float StartPlace = 0.85f;
            course = new Course();
            course.LayOut(builder.Path, StartPlace);
            run = new RoadRun(course, course.Length * 2f);
            run.GatePassed += gate =>
            {
                stage.Arches.Pass(gate, run.NextGate);
                stage.Effects.Catch(course.Gates[gate].position + course.Gates[gate].up * 0.1f, 8);
                if (gate != 0) Sounds.PlayAt(Sound.Gate, course.Gates[gate].position, Stage.Note(gate % 8));
            };
            builder.MarkStart(StartPlace);
            stage.Arches.Show(course, builder.Path.Evaluate(StartPlace));
            TrackSample line = builder.Path.Evaluate(StartPlace - StartGrid.Behind(0));
            racer.Home = new Vector2(Mathf.Repeat(StartPlace - StartGrid.Behind(0), builder.Path.Length), StartGrid.Aside(0, 4, line.half));
            racer.OffRoadLimit = 2.2f;
            stage.Seat.Driver = Driver.Nobody;
            stage.Hand.CanTake = false;
            stage.Tank.Set(0.7f);
            Show.Say($"race road {builder.Path.Length:0.00} m, {builder.Path.Issues}, narrowest {builder.Path.Narrowest:0.00}, half at the line {line.half:0.00}, at the box {builder.Path.Evaluate(builder.Path.Nearest(FilmRoom.Box)).half:0.00}");
            racer.PutHome();
            looks = Grid;
            yield return Wait(0.8f);
            MakeOthers(rivals);
            driver.lane = StartGrid.Aside(0, 4, line.half) * 0.92f;
            since = -2f * Bar;
            lampsOn = 0;
            isSigned = false;
            racer.PutHome(0.16f);
            steps.Run(Conduct(rivals, StartPlace));

            // They come out of nothing one after the other, so the picture starts when they are there.
            yield return Wait(0.45f);
            since = -2f * Bar;
            yield return Roll("c_grid", Frames(2f), Grid);
            isSigned = true;
            yield return Roll("d1_launch", Frames(1f), Launch);
            Say("launch", rivals);
            yield return Roll("d2_box", Frames(2.5f) - Frames(1f), OverTheBox);
            Say("box", rivals);
            yield return Roll("d3_orbit", Frames(4f) - Frames(2.5f), Orbit);
            Say("orbit", rivals);
            yield return Roll("d4_table", Frames(6f) - Frames(4f), UnderTheTable);
            Say("table", rivals);
            driver.boosts = false;
            driver.gas = 1f;
            isSigned = false;
            foreach (Rival rival in rivals) RemoveOther.Invoke(rival.car, null);
            Idle();
        }

        void Say(string what, List<Rival> rivals) => Show.Say($"{what}: {since:0.0} s after GO, own way {run.Way:0.0} at {racer.Car.Speed:0.0} m/s, others {string.Join(" ", rivals.Select(one => one.At(since).way.ToString("0.0", CultureInfo.InvariantCulture)))}");

        View Grid(float t) => Look(Between(new Vector3(0.98f, 0.085f, -1.18f), new Vector3(1.98f, 0.17f, -0.98f), Soft(t / 4.4f)), new Vector3(1.6f, 0.135f, 0.40f), 37f, 0.0035f);

        // From the inside of the first bend: they come at the camera, and it turns after them.
        View Launch(float t) => Look(new Vector3(0.90f, 0.10f + 0.03f * t, -1.12f), Vector3.Lerp(new Vector3(1.6f, 0.12f, 0.25f), SmoothCar(0.09f), 0.8f), 46f, 0.003f);

        // From the side of the television: they come from the right, over the box, with the sofa and the window behind.
        View OverTheBox(float t) => Look(Between(new Vector3(-0.12f, 0.27f, -3.38f), new Vector3(-0.72f, 0.24f, -3.40f), Soft(t / 3.05f)), Vector3.Lerp(FilmRoom.Box + new Vector3(0.12f, 0.07f, 0f), SmoothCar(0.10f), 0.62f), 47f, 0.003f);

        // The whole road from above, in a slow turn.
        View Orbit(float t)
        {
            float turn = Mathf.Lerp(-58f, -88f, Soft(t / 3.2f)) * Mathf.Deg2Rad;
            var middle = new Vector3(-0.75f, 0f, -0.35f);
            return Look(middle + new Vector3(Mathf.Cos(turn) * 2.95f, 1.62f - 0.22f * Soft(t / 3.2f), Mathf.Sin(turn) * 2.95f), middle + new Vector3(-0.05f, 0.02f, 0.30f), 46f);
        }

        // At the end of the table: they come towards the camera, between its legs.
        View UnderTheTable(float t)
        {
            Vector3 car = SmoothCar(0.08f);
            return Look(Between(new Vector3(0.20f, 0.12f, 0.98f), new Vector3(0.42f, 0.15f, 0.90f), Soft(t / 4f)), Vector3.Lerp(new Vector3(-1.32f, 0.17f, 1.58f), car, 0.80f * Soft((t - 1.5f) / 1.0f)), 46f, 0.003f);
        }

        float chasedAt;
        Vector3 smooth;
        string smoothFor = "";

        // A spot that follows the car, without its small shakes.
        Vector3 SmoothCar(float above)
        {
            Vector3 car = racer.Car.transform.position + Vector3.up * above;
            if (smoothFor != shot || !rolls) smooth = car;
            smoothFor = shot;
            smooth = Vector3.Lerp(smooth, car, 1f - Mathf.Exp(-14f * Time.deltaTime));
            return smooth;
        }

        // How far along the road the car is, without steps.
        float Along()
        {
            TrackSample road = builder.Path.Evaluate(racer.Place);
            return racer.Place + Mathf.Clamp(Vector3.Dot(racer.Car.transform.position - road.position, road.forward), -0.2f, 0.2f);
        }

        // Behind the car, at the height of a small drone.
        View Chase(float behind, float above, float ahead, float aside, float fov)
        {
            float now = Along();
            if (float.IsNaN(chasedAt)) chasedAt = now;
            float gap = Mathf.Repeat(now - chasedAt + builder.Path.Length * 0.5f, builder.Path.Length) - builder.Path.Length * 0.5f;
            chasedAt = Mathf.Repeat(chasedAt + gap * (1f - Mathf.Exp(-7f * Time.deltaTime)), builder.Path.Length);
            Vector3 from = Middle(chasedAt - behind, 0.35f), to = Middle(chasedAt + ahead, 0.25f);
            Vector3 right = Vector3.Cross(Vector3.up, (to - from).normalized);
            return Look(from + Vector3.up * above + right * aside, to + Vector3.up * 0.09f, fov);
        }

        // The middle of a stretch of road, so the camera takes bends and ramps softly.
        Vector3 Middle(float place, float reach)
        {
            Vector3 sum = Vector3.zero;
            for (int i = -4; i <= 4; i++) sum += builder.Path.Evaluate(place + reach * i / 4f).position;
            return sum / 9f;
        }

        // ------------------------------------------------------------------ e: the lights go out

        IEnumerator NightDrive(float startPlace)
        {
            for (;;)
            {
                since += Time.deltaTime;
                Vector3 own = racer.Car.transform.position;
                run.Tick(racer.Place, own);
                stage.Sparks.Catch(own, 12f);
                stage.Echo.Race(Time.deltaTime, run.Way);
                stage.CarSign.Show(new CarSignPage { left = "LAP 1/2", right = run.Way >= stage.Echo.Distance ? "<good>1st" : "<rival>2nd", boost = stage.Tank.Level });
                yield return null;
            }
        }

        // The car comes out of the dark with its lamps on, and turns away in front of the camera.
        View Hairpin(float t) => Look(Between(new Vector3(0.30f, 0.17f, -0.66f), new Vector3(0.26f, 0.27f, -0.05f), Soft(t / 4f)), Vector3.Lerp(new Vector3(-1.1f, 0.06f, -0.45f), SmoothCar(0.10f), 0.66f), 48f, 0.003f);

        IEnumerator Night()
        {
            Idle();
            LayRoad(0.61f, 18);
            racer.SetAway(false);
            yield return Wait(0.3f);
            const float StartPlace = 0f;
            course = new Course();
            course.LayOut(builder.Path, StartPlace);
            run = new RoadRun(course, course.Length * 2f);
            run.GatePassed += gate =>
            {
                stage.Arches.Pass(gate, run.NextGate);
                stage.Effects.Catch(course.Gates[gate].position + course.Gates[gate].up * 0.1f, 8);
                Sounds.PlayAt(Sound.Gate, course.Gates[gate].position, Stage.Note(gate % 8));
            };
            stage.Sparks.Spread(builder.Path, 14);
            stage.Arches.Show(course);
            stage.Room.Darkness = 1f;
            stage.Tank.Set(0.8f);
            racer.Home = new Vector2(Mathf.Repeat(StartPlace - Stage.BehindStart, builder.Path.Length), -0.1f);
            racer.OffRoadLimit = 2.2f;
            racer.PutHome();
            stage.Echo.Appear(builder.Path, Stage.BehindStart, 1.06f);
            driver.lane = -0.08f;
            driver.gas = 0.86f;
            stage.Seat.Driver = Driver.Nobody;
            chasedAt = float.NaN;
            looks = t => Chase(0.75f, 0.34f, 0.7f, 0f, 52f);
            yield return Wait(2.2f);
            since = 0f;
            stage.Echo.IsRacing = true;
            stage.Seat.Driver = Driver.Player;
            steps.Run(NightDrive(StartPlace));
            yield return Wait(0.9f);
            Cue(1.6f, () => driver.boosts = true);
            Cue(2.7f, () => driver.boosts = false);
            yield return Roll("e1_night", Frames(2f), t => Chase(0.62f, 0.27f, 0.75f, 0.05f, 54f));
            Show.Say($"night: way {run.Way:0.0}, place {racer.Place:0.0}, at {racer.Car.transform.position}, echo {stage.Echo.Distance:0.0}");
            looks = Hairpin;
            yield return Wait(2.75f);
            yield return Roll("e2_night", Frames(4f) - Frames(2f), Hairpin);
            Show.Say($"night: way {run.Way:0.0}, place {racer.Place:0.0}, at {racer.Car.transform.position}, echo {stage.Echo.Distance:0.0}");
            Idle();
            stage.Room.Darkness = 0f;
        }

        // ------------------------------------------------------------------ f: over the line

        IEnumerator Finishing()
        {
            Idle();
            stage.Room.Darkness = 0f;
            LayRoad(0.61f);
            racer.SetAway(false);
            const float Line = 0.85f;
            yield return Wait(2f);
            course = new Course();
            course.LayOut(builder.Path, Line);
            builder.MarkStart(Line);
            stage.Arches.Show(course);
            racer.Home = new Vector2(Mathf.Repeat(Line - 2.35f, builder.Path.Length), 0f);
            racer.PutHome();
            driver.lane = 0f;
            driver.gas = 1f;
            stage.Tank.Set(1f);
            stage.Seat.Driver = Driver.Nobody;
            Gate gate = course.Gates[0];
            Func<float, View> view = t => Look(Between(new Vector3(1.16f, 0.085f, -1.16f), new Vector3(1.00f, 0.15f, -1.00f), Soft(t / 4.2f)), Vector3.Lerp(gate.position + Vector3.up * 0.16f, SmoothCar(0.17f), 0.58f), 46f, 0.004f);
            looks = view;
            yield return Wait(0.8f);
            stage.Seat.Driver = Driver.Player;
            driver.boosts = true;
            yield return Wait(0.45f);
            Vector3 before = racer.Car.transform.position;
            float over = -1f;
            bool isStill = false;
            foreach (float burst in new[] { 1.75f, 2.45f, 3.15f }) Cue(burst, () => stage.Effects.Celebrate(racer.Car.transform.position + new Vector3(burst > 2f && burst < 3f ? 0.35f : -0.25f, 0.22f, 0.25f)));
            yield return Roll("f_finish", Frames(2f), t =>
            {
                Vector3 now = racer.Car.transform.position;
                if (over < 0f && course.Passes(0, before, now))
                {
                    over = t;
                    Show.Say($"over the line after {t:0.00} s with {racer.Car.Speed:0.0} m/s");
                    driver.boosts = false;
                    Sounds.Play(Sound.Win);
                    stage.Arches.Pass(0, 1);
                    stage.CarSign.Shout("YOU WIN!", stage.Look.warm, 4.5f, 0.12f);
                    stage.Effects.Celebrate(now + Vector3.up * 0.1f);
                    stage.Effects.Celebrate(gate.position + Vector3.up * 0.3f);
                    stage.RoadGlow.SendWave();
                }
                if (over >= 0f && t > over + 0.16f) driver.stops = true;
                if (driver.stops && !isStill && racer.Car.Speed < 0.3f)
                {
                    isStill = true;
                    Show.Say($"it stands after {t:0.00} s at {now}");
                    stage.Effects.Celebrate(now + Vector3.up * 0.12f);
                }
                before = now;
                return view(t);
            });
            driver.boosts = driver.stops = false;
            Idle();
        }
    }
}
#endif
