using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace RoomRacer
{
    /// <summary>Which button is for what, for gamepads that are known and for some that nobody has heard of.</summary>
    public sealed class PadMapTests
    {
        const string Mine = "test pad of the first player";
        const string Yours = "test pad of the second player";

        static readonly List<string> Gamepad = new List<string>
        {
            "leftStick/x", "leftStick/y", "rightStick/x", "rightStick/y", "dpad/x", "dpad/y", "dpad/up", "dpad/down", "dpad/left", "dpad/right", "buttonSouth", "buttonEast", "buttonWest",
            "buttonNorth", "leftShoulder", "rightShoulder", "leftTrigger", "rightTrigger", "leftStickPress", "rightStickPress", "start", "select",
        };

        // How an old gamepad without any known layout looks like.
        static readonly List<string> Strange = new List<string> { "stick/x", "stick/y", "z", "rz", "hat/x", "hat/y", "trigger", "button2", "button3", "button4", "button5", "button6", "button7", "button8" };

        [SetUp, TearDown]
        public void Forget()
        {
            foreach (string key in new[] { Mine, Yours }) PadMap.For(key, true, Gamepad).Reset();
        }

        static PadMap Usual(string key = Mine) => PadMap.For(key, true, Gamepad);

        [Test]
        public void AUsualGamepadHasTheUsualButtons()
        {
            PadMap map = Usual();
            Assert.AreEqual("leftStick/x", map.PathsFor(PadUse.Steer)[0]);
            Assert.AreEqual("rightTrigger", map.PathsFor(PadUse.Gas)[0]);
            Assert.AreEqual("leftTrigger", map.PathsFor(PadUse.Brake)[0]);
            Assert.IsFalse(map.IsChanged);
        }

        [Test]
        public void AnUnknownGamepadGetsAControlForEverything()
        {
            foreach (List<string> controls in new[] { Strange, new List<string> { "x", "y", "button1", "button2", "button3", "button4", "button5", "button6", "button7" }, new List<string> { "wheel", "gas", "brake", "button1", "button2", "button3", "button4", "button5" } })
            {
                PadMap map = PadMap.For(Mine, false, controls);
                var used = new List<string>();
                foreach (PadUse use in PadMap.Changeable)
                {
                    Assert.AreEqual(1, map.PathsFor(use).Count, $"{use} with {string.Join(" ", controls)}");
                    string path = map.PathsFor(use)[0];
                    Assert.Contains(path, controls);
                    Assert.IsFalse(used.Contains(path), $"{path} is for two things");
                    used.Add(path);
                }
                foreach (PadUse use in new[] { PadUse.Choose, PadUse.Back, PadUse.Menu }) Assert.AreEqual(1, map.PathsFor(use).Count, $"{use} with {string.Join(" ", controls)}");
                Assert.AreNotEqual(map.PathsFor(PadUse.Choose)[0], map.PathsFor(PadUse.Back)[0]);
                Assert.AreNotEqual(map.PathsFor(PadUse.Choose)[0], map.PathsFor(PadUse.Menu)[0]);
            }
        }

        [Test]
        public void AWheelSteersWithTheWheel()
        {
            PadMap map = PadMap.For(Mine, false, new List<string> { "wheel", "gas", "brake", "button1", "button2", "button3" });
            Assert.AreEqual("wheel", map.PathsFor(PadUse.Steer)[0]);
            Assert.AreEqual("gas", map.PathsFor(PadUse.Gas)[0]);
            Assert.AreEqual("brake", map.PathsFor(PadUse.Brake)[0]);
        }

        [Test]
        public void TwoUsesChangePlaces()
        {
            PadMap map = Usual();
            map.Set(PadUse.Gas, "buttonSouth");
            Assert.AreEqual("buttonSouth", map.PathsFor(PadUse.Gas)[0]);
            Assert.AreEqual("rightTrigger", map.PathsFor(PadUse.Boost)[0], "boost gets what gas had");
            Assert.IsTrue(map.IsChanged);
        }

        [Test]
        public void EveryUseKeepsAControl()
        {
            var dice = new Random(5);
            for (int round = 0; round < 200; round++)
            {
                PadMap map = round % 2 == 0 ? Usual() : PadMap.For(Yours, false, Strange);
                List<string> controls = round % 2 == 0 ? Gamepad : Strange;
                PadUse use = PadMap.Changeable[dice.Next(PadMap.Changeable.Length)];
                string path = controls[dice.Next(controls.Count)];
                if (!PadMap.Fits(use, path, !path.EndsWith("/x") && !path.EndsWith("/y") && path != "z" && path != "rz")) continue;
                map.Set(use, path);
                Assert.AreEqual(path, map.PathsFor(use)[0]);
                foreach (PadUse other in PadMap.Changeable)
                {
                    if (other == use) continue;
                    CollectionAssert.DoesNotContain(map.PathsFor(other), path, $"{path} is for {use} and {other}");
                    Assert.Greater(map.PathsFor(other).Count, 0, $"{other} has nothing after {use} got {path}");
                }
            }
        }

        [Test]
        public void ItStaysForThisKindOfGamepadOnly()
        {
            Usual().Set(PadUse.Boost, "rightShoulder");
            Assert.AreEqual("rightShoulder", Usual().PathsFor(PadUse.Boost)[0], "after it was plugged in again");
            Assert.AreEqual("buttonSouth", Usual(Yours).PathsFor(PadUse.Boost)[0], "another gamepad");
            Usual(Yours).Set(PadUse.Boost, "buttonWest");
            Assert.AreEqual("rightShoulder", Usual().PathsFor(PadUse.Boost)[0]);
            Usual().Reset();
            Assert.AreEqual("buttonSouth", Usual().PathsFor(PadUse.Boost)[0]);
            Assert.AreEqual("buttonWest", Usual(Yours).PathsFor(PadUse.Boost)[0]);
        }

        [Test]
        public void AControlThatIsGoneIsNotKept()
        {
            Usual().Set(PadUse.PutBack, "select");
            var less = new List<string>(Gamepad);
            less.Remove("select");
            Assert.AreEqual("buttonNorth", PadMap.For(Mine, true, less).PathsFor(PadUse.PutBack)[0]);
        }

        [Test]
        public void EveryControlHasAName()
        {
            foreach (List<string> controls in new[] { Gamepad, Strange })
                foreach (string path in controls)
                    Assert.IsFalse(string.IsNullOrWhiteSpace(PadMap.LabelOf(path)), path);
            Assert.AreEqual("[RT]", Usual().Label(PadUse.Gas));
        }
    }
}
