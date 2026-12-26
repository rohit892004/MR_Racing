using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    public class TrackLayoutTests
    {
        TrackLayout layout;

        [SetUp]
        public void SetUp()
        {
            layout = new TrackLayout();
            layout.Add(Vector3.zero);
            layout.Add(Vector3.forward);
        }

        [Test]
        public void TwoPointsCannotClose()
        {
            Assert.IsFalse(layout.Close());
            Assert.IsFalse(layout.IsClosed);
        }

        [Test]
        public void ClosedLoopTakesNoMorePoints()
        {
            layout.Add(Vector3.right);

            Assert.IsTrue(layout.Close());
            Assert.IsFalse(layout.Add(Vector3.back));
            Assert.AreEqual(3, layout.Points.Count);
        }

        [Test]
        public void UndoOpensTheLoopBeforeRemovingAPoint()
        {
            layout.Add(Vector3.right);
            layout.Close();

            layout.Undo();
            Assert.IsFalse(layout.IsClosed);
            Assert.AreEqual(3, layout.Points.Count);

            layout.Undo();
            Assert.AreEqual(2, layout.Points.Count);
        }

        [Test]
        public void ChangedIsRaisedOncePerChange()
        {
            int changes = 0;
            layout.Changed += () => changes++;

            layout.Add(Vector3.right);
            layout.Move(0, Vector3.left);
            layout.Move(0, Vector3.left);
            layout.Close();
            layout.Clear();

            Assert.AreEqual(4, changes);
        }

        [Test]
        public void ItClosesWithoutTheBallThatLiesOnTheFirstOne()
        {
            var layout = new TrackLayout();
            layout.Set(new[] { Vector3.zero, Vector3.right, Vector3.forward, Vector3.right * 0.05f }, false);
            Assert.IsTrue(layout.CloseWithout(3));
            Assert.IsTrue(layout.IsClosed);
            Assert.AreEqual(3, layout.Points.Count);

            // Three balls are the fewest for a loop.
            layout.Set(new[] { Vector3.zero, Vector3.right, Vector3.right * 0.05f }, false);
            Assert.IsFalse(layout.CloseWithout(2));
            Assert.AreEqual(3, layout.Points.Count);
        }
    }
}
