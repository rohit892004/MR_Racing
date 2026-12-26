using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>The game finds out by itself what the player drives with.</summary>
    public class InHandsTests
    {
        sealed class Device : CarInput
        {
            public string label = "";
            public InputKind kind = InputKind.Gamepad;
            public bool isThere = true;
            public bool isUsed;

            public override CarControls Controls => default;
            public override bool PutBackPressed => false;
            public override InputKind Kind => kind;
            public override bool IsThere => isThere;
            public override bool IsUsed => isUsed;
            public override string Name => label;
        }

        readonly List<CarInput> inputs = new List<CarInput>();
        GameObject car;
        Device pad, quest, robot;

        [SetUp]
        public void SetUp()
        {
            InHands.Forget();
            inputs.Clear();
            car = new GameObject("Car");
            robot = Add("Robot", InputKind.None);
            pad = Add("Pad", InputKind.Gamepad);
            quest = Add("Quest", InputKind.QuestControllers);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(car);
            InHands.Forget();
        }

        Device Add(string name, InputKind kind)
        {
            var device = car.AddComponent<Device>();
            device.label = name;
            device.kind = kind;
            inputs.Add(device);
            return device;
        }

        string Look()
        {
            InHands.Look(inputs);
            return InHands.Now == null ? "nothing" : InHands.Now.Name;
        }

        [Test]
        public void TheFirstOneThatIsThereCountsUntilOneIsUsed()
        {
            Assert.AreEqual("Pad", Look());
            pad.isThere = false;
            Assert.AreEqual("Quest", Look());
            quest.isThere = false;
            Assert.AreEqual("nothing", Look());
            Assert.AreEqual(InputKind.None, InHands.Kind);
        }

        [Test]
        public void TheOneThatWasUsedLastCounts()
        {
            Look();
            quest.isUsed = true;
            Assert.AreEqual("Quest", Look());
            quest.isUsed = false;
            Assert.AreEqual("Quest", Look(), "It stays when nobody touches anything.");
            pad.isUsed = true;
            Assert.AreEqual("Pad", Look());
        }

        [Test]
        public void WhoeverDrivesIsNotDisturbedByAnotherOne()
        {
            pad.isUsed = true;
            Look();
            quest.isUsed = true;
            Assert.AreEqual("Pad", Look());
        }

        [Test]
        public void WhenOneGoesOffTheOneBeforeItComesBack()
        {
            Device stick = Add("Stick", InputKind.Joystick);
            foreach (Device one in new[] { stick, quest, pad })
            {
                one.isUsed = true;
                Look();
                one.isUsed = false;
            }
            pad.isThere = false;
            Assert.AreEqual("Quest", Look());
            quest.isThere = false;
            Assert.AreEqual("Stick", Look());
        }

        [Test]
        public void TheRobotIsNothingToHold()
        {
            robot.isUsed = true;
            pad.isThere = quest.isThere = false;
            Assert.AreEqual("nothing", Look());
            Assert.AreEqual(0, InHands.There.Count);
        }

        [Test]
        public void OneThatIsSwitchedOffInUnityDoesNotCount()
        {
            pad.enabled = false;
            Assert.AreEqual("Quest", Look());
        }
    }
}
