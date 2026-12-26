using NUnit.Framework;
using UnityEngine;

namespace RoomRacer.Tests
{
    /// <summary>Every player's car wears its own start number.</summary>
    public class CarNumberTests
    {
        GameObject car;

        [SetUp]
        public void SetUp()
        {
            car = new GameObject("Car");
            foreach (string name in new[] { "body", "number_1", "number_2", "number_3", "number_plate" }) new GameObject(name).transform.SetParent(car.transform);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(car);

        [Test]
        public void OnlyTheChosenNumberShows()
        {
            CarNumber.Show(car, 2);
            Assert.AreEqual("body number_2 number_plate", Shown());
        }

        [Test]
        public void ItTellsWhichOneWasThereBefore()
        {
            CarNumber.Show(car, 1);
            Assert.AreEqual(1, CarNumber.Show(car, 3));
            Assert.AreEqual(3, CarNumber.Show(car, 1));
        }

        [Test]
        public void ACarWithoutNumbersStaysAsItIs()
        {
            foreach (string name in new[] { "number_1", "number_2", "number_3" }) Object.DestroyImmediate(car.transform.Find(name).gameObject);
            Assert.AreEqual(0, CarNumber.Show(car, 1));
            Assert.AreEqual("body number_plate", Shown());
        }

        string Shown()
        {
            string names = "";
            foreach (Transform part in car.transform)
                if (part.gameObject.activeSelf) names += (names == "" ? "" : " ") + part.name;
            return names;
        }
    }
}
