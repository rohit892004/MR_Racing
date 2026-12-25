using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>Drives a real car with real physics, faster than real time.</summary>
    public class CarTests
    {
        const float StepTime = 1f / 120f;
        const int TrackLayer = 6;

        readonly List<Object> made = new List<Object>();
        SimulationMode modeBefore;
        TrackSettings track;
        CarSettings settings;
        Car car;
        Rigidbody body;

        [SetUp]
        public void SetUp()
        {
            modeBefore = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;

            track = Keep(ScriptableObject.CreateInstance<TrackSettings>());
            track.roomLayers = ~(1 << 2 | 1 << TrackLayer);
            settings = Keep(ScriptableObject.CreateInstance<CarSettings>());

            var toy = new GameObject("Car", typeof(Rigidbody), typeof(BoxCollider), typeof(Car)) { layer = 2 };
            Keep(toy);
            var box = toy.GetComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.07f, 0f);
            box.size = new Vector3(0.16f, 0.05f, 0.4f);
            body = toy.GetComponent<Rigidbody>();
            car = toy.GetComponent<Car>();
            car.SetUp(settings, track, new[] { NewWheel(-1f, 1f), NewWheel(1f, 1f), NewWheel(-1f, -1f), NewWheel(1f, -1f) }, new Vector3(0.17f, 0.12f, 0.42f));
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object thing in made) Object.DestroyImmediate(thing);
            made.Clear();
            Physics.simulationMode = modeBefore;
        }

        static Wheel NewWheel(float side, float end) => new Wheel
        {
            radius = 0.03f,
            centre = new Vector3(side * 0.072f, 0.03f, end * 0.12f),
            isFront = end > 0f,
        };

        T Keep<T>(T thing) where T : Object
        {
            made.Add(thing);
            return thing;
        }

        void AddBox(Vector3 centre, Vector3 size, float tilt)
        {
            GameObject box = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
            box.transform.SetPositionAndRotation(centre, Quaternion.Euler(tilt, 0f, 0f));
            box.transform.localScale = size;
            Physics.SyncTransforms();
        }

        void AddGround(float tilt = 0f)
        {
            Quaternion turn = Quaternion.Euler(tilt, 0f, 0f);
            AddBox(turn * new Vector3(0f, -0.5f, 0f), new Vector3(100f, 1f, 100f), tilt);
            car.Place(turn * new Vector3(0f, 0.005f, 0f), turn);
        }

        void Drive(float seconds, CarControls controls = default)
        {
            car.Controls = controls;
            for (float t = 0f; t < seconds; t += StepTime)
            {
                car.Step(StepTime);
                Physics.Simulate(StepTime);
            }
        }

        [Test]
        public void StandsStillOnItsWheels()
        {
            AddGround();
            Drive(1f);
            Vector3 before = body.position;
            Drive(2f);

            Assert.AreEqual(4, car.WheelsOnGround);
            Assert.AreEqual(0f, body.position.y, 0.003f);
            Assert.Less(Vector3.Distance(before, body.position), 0.001f);
        }

        [Test]
        public void ReachesTopSpeedAndBrakes()
        {
            AddGround();
            Drive(2f, new CarControls { gas = 1f });
            Assert.AreEqual(settings.topSpeed, car.Speed, 0.1f);

            float before = body.position.z;
            Drive(0.5f, new CarControls { brake = 1f });
            Assert.Less(car.Speed, 0.2f);
            Assert.Less(body.position.z - before, 0.35f);
        }

        [Test]
        public void HalfGasIsHalfSpeed()
        {
            AddGround();
            Drive(2f, new CarControls { gas = 0.5f });
            Assert.AreEqual(settings.topSpeed * 0.5f, car.Speed, 0.1f);
        }

        [Test]
        public void BrakeDrivesBackwardsFromStandstill()
        {
            AddGround();
            Drive(2f, new CarControls { brake = 1f });
            Assert.AreEqual(-settings.reverseSpeed, car.Speed, 0.1f);
        }

        [Test]
        public void SteersTheRightWay()
        {
            AddGround();
            Drive(1f, new CarControls { gas = 0.5f, steer = 1f });
            Assert.Greater(body.position.x, 0.05f);
            Assert.Greater(body.angularVelocity.y, 0f);
            Assert.Greater(car.transform.up.y, 0.98f);
        }

        [Test]
        public void StaysParkedOnARampAndClimbsIt()
        {
            AddGround(-35f);
            Drive(1f);
            Vector3 before = body.position;
            Drive(3f);
            Assert.Less(Vector3.Distance(before, body.position), 0.003f);

            Drive(1.5f, new CarControls { gas = 1f });
            Assert.Greater(body.position.y, before.y + 0.8f);
        }

        [Test]
        public void LandsOnItsWheels()
        {
            AddGround();
            car.Place(new Vector3(0f, 0.6f, 0f), Quaternion.Euler(-25f, 0f, 15f));
            Drive(2f);
            Assert.AreEqual(4, car.WheelsOnGround);
            Assert.Greater(car.transform.up.y, 0.99f);
        }

        [Test]
        public void InTheHandItHasNoPhysics()
        {
            AddGround();
            Drive(1f, new CarControls { gas = 1f });
            car.Hold(true);
            car.transform.position = new Vector3(0f, 1f, 0f);
            Physics.Simulate(StepTime);

            Assert.IsTrue(body.isKinematic);
            Assert.AreEqual(1f, car.transform.position.y, 0.001f);
            Assert.AreEqual(0, car.WheelsOnGround);
            Assert.AreEqual(0f, car.Speed);
            foreach (Wheel wheel in car.Wheels)
            {
                Assert.IsFalse(wheel.OnGround);
                Assert.AreEqual(0f, wheel.Slip);
            }
        }

        [Test]
        public void PutDownFromTheHandItDrivesAgain()
        {
            AddGround();
            car.Hold(true);
            car.transform.SetPositionAndRotation(new Vector3(0f, 1f, 0f), Quaternion.Euler(0f, 0f, 170f));
            car.Place(new Vector3(0f, 0.09f, 0f), Quaternion.identity);
            Assert.IsFalse(car.IsHeld);

            Drive(1f);
            Assert.AreEqual(4, car.WheelsOnGround);
            Drive(2f, new CarControls { gas = 1f });
            Assert.AreEqual(settings.topSpeed, car.Speed, 0.1f);
        }

        [Test]
        public void DrivesALapOverTheBridgeAndThroughTheTunnel()
        {
            foreach (TestRoomPlan.Piece piece in TestRoomPlan.Pieces) AddBox(piece.centre, piece.size, piece.tilt);
            TrackPath path = AddTrack(TestRoomPlan.ExampleTrack(track.lift));

            float place = 0.3f;
            TrackSample start = path.Evaluate(place);
            car.Place(start.position + start.up * 0.02f, Quaternion.LookRotation(start.forward, start.up));

            float driven = 0f;
            float widest = 0f;
            for (float t = 0f; t < 20f && driven < path.Length; t += StepTime)
            {
                Drive(StepTime * 0.5f, RobotCarInput.Drive(car, path, place, 1f));
                float next = path.Nearest(body.position, place, 0.5f);
                driven += Mathf.DeltaAngle(place / path.Length * 360f, next / path.Length * 360f) / 360f * path.Length;
                place = next;
                widest = Mathf.Max(widest, Vector3.Distance(path.Evaluate(place).position, body.position));
            }

            Assert.GreaterOrEqual(driven, path.Length);
            Assert.Less(widest, 0.2f);
        }

        TrackPath AddTrack(List<Vector3> points)
        {
            var path = new TrackPath();
            path.Build(points, true, track, new PhysicsSurfaceProbe(track));
            var builder = new TrackMeshBuilder();
            builder.Fill(path, 0f, 0f, TrackMeshBuilder.NoPreview);
            Mesh mesh = Keep(new Mesh());
            builder.CopyTo(mesh);
            GameObject road = Keep(new GameObject("Road", typeof(MeshCollider)) { layer = TrackLayer });
            road.GetComponent<MeshCollider>().sharedMesh = mesh;
            return path;
        }
    }
}
