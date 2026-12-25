using NUnit.Framework;

namespace RoomRacer.Tests
{
    public class FloorFinderTests
    {
        // The same "random" numbers every time.
        static float Noise(int i, float size) => ((i * 7919) % 101 / 50f - 1f) * size;

        [Test]
        public void FewLooksAreNotEnough()
        {
            var finder = new FloorFinder();
            for (int i = 0; i < 20; i++) finder.Add(-0.29f);
            Assert.IsFalse(finder.TryGetHeight(out _));
        }

        [Test]
        public void TheFloorIsFoundNextToATable()
        {
            var finder = new FloorFinder();
            for (int i = 0; i < 200; i++) finder.Add(i % 4 == 0 ? -0.29f + Noise(i, 0.025f) : 0.2f + Noise(i, 0.01f));
            Assert.IsTrue(finder.TryGetHeight(out float height));
            Assert.AreEqual(-0.29f, height, 0.015f);
        }

        [Test]
        public void WrongLooksUnderTheFloorDoNotCount()
        {
            var finder = new FloorFinder();
            for (int i = 0; i < 200; i++) finder.Add(i % 20 == 0 ? -1.2f + Noise(i, 0.4f) : Noise(i, 0.03f));
            Assert.IsTrue(finder.TryGetHeight(out float height));
            Assert.AreEqual(0f, height, 0.015f);
        }

        [Test]
        public void NewLooksReplaceOldOnes()
        {
            var finder = new FloorFinder();
            for (int i = 0; i < 300; i++) finder.Add(0f);
            for (int i = 0; i < 300; i++) finder.Add(-0.4f);
            Assert.IsTrue(finder.TryGetHeight(out float height));
            Assert.AreEqual(-0.4f, height, 0.001f);
        }
    }
}
