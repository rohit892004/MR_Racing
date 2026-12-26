using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>While Meta's menu is open or the headset is off, no button does anything in the game.</summary>
    public class AttentionTests
    {
        sealed class Pedal : CarInput
        {
            public float gas;

            public override CarControls Controls => new CarControls { gas = gas };
            public override bool PutBackPressed => gas > 0f;
            public override InputKind Kind => InputKind.Gamepad;
            public override bool IsThere => true;
            public override bool IsUsed => gas > 0f;
            public override string Name => "Pedal";
        }

        sealed class Keys : MenuInput
        {
            public override bool ConfirmPressed => true;
            public override bool BackPressed => true;
            public override bool MenuPressed => true;
            public override float Stick => 1f;
            public override bool PointPressed => true;

            public override bool TryGetRay(out Ray ray)
            {
                ray = new Ray(Vector3.zero, Vector3.forward);
                return true;
            }
        }

        GameObject things;

        [SetUp]
        public void SetUp()
        {
            Attention.IsHere = true;
            InHands.Forget();
            things = new GameObject("Things");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(things);
            Attention.IsHere = true;
            InHands.Forget();
        }

        static void Tick(MonoBehaviour part) => part.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(part, null);

        static void Set(object part, string field, object value) => part.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(part, value);

        [Test]
        public void TheCarRollsOutWhileNobodyLooks()
        {
            var car = things.AddComponent<Car>();
            var pedal = things.AddComponent<Pedal>();
            var driver = things.AddComponent<CarDriver>();
            Set(driver, "car", car);
            Tick(driver);
            pedal.gas = 1f;
            Tick(driver);
            Assert.AreEqual(1f, car.Controls.gas);
            Assert.IsTrue(driver.SteppedOnGas);

            Attention.IsHere = false;
            Tick(driver);
            Assert.AreEqual(0f, car.Controls.gas);
            Assert.IsFalse(driver.IsDriving || driver.PutBackPressed || driver.SteppedOnGas);
            Assert.AreEqual("Pedal", InHands.Now.Name, "The signs still know what is in the hands.");

            Attention.IsHere = true;
            Tick(driver);
            Assert.AreEqual(1f, car.Controls.gas);
            Assert.IsFalse(driver.SteppedOnGas, "The foot was on it all the time.");
        }

        [Test]
        public void ARobotDrivesOn()
        {
            var car = things.AddComponent<Car>();
            var driver = things.AddComponent<CarDriver>();
            Set(driver, "car", car);
            driver.Rules.Add(new Robot());
            Attention.IsHere = false;
            Tick(driver);
            Assert.AreEqual(0.5f, car.Controls.gas);
        }

        sealed class Robot : ICarRule
        {
            public CarControls Apply(CarControls wish) => new CarControls { gas = 0.5f };
        }

        [Test]
        public void NoButtonChoosesAnything()
        {
            things.AddComponent<Keys>();
            var buttons = things.AddComponent<MenuButtons>();
            Tick(buttons);
            Assert.IsTrue(buttons.Confirm && buttons.Back && buttons.Menu && buttons.PointPressed);
            Assert.IsTrue(buttons.Ray.HasValue);

            Attention.IsHere = false;
            Tick(buttons);
            Assert.IsFalse(buttons.Confirm || buttons.Back || buttons.Menu || buttons.PointPressed);
            Assert.IsFalse(buttons.Ray.HasValue);
            Assert.AreEqual(0, buttons.Step);

            // The press that closed Meta's menu is still down.
            Attention.IsHere = true;
            Tick(buttons);
            Assert.IsFalse(buttons.Confirm || buttons.Back || buttons.PointPressed);
            Assert.AreEqual(0, buttons.Step, "A stick has to be let go first.");

            Set(buttons, "restsUntil", float.NegativeInfinity);
            Tick(buttons);
            Assert.IsTrue(buttons.Confirm);
        }
    }
}
