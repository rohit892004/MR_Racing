using System;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The start number on a car. A model can have several, as parts with the names number_1, number_2 and so on.</summary>
    public static class CarNumber
    {
        const string PartName = "number_";

        /// <summary>Shows this one and hides the others. Gives the one that was there before, or 0 if the car has none.</summary>
        public static int Show(GameObject car, int number)
        {
            int before = 0;
            foreach (Transform part in car.GetComponentsInChildren<Transform>(true))
            {
                if (!part.name.StartsWith(PartName, StringComparison.Ordinal) || !int.TryParse(part.name.Substring(PartName.Length), out int its)) continue;
                if (part.gameObject.activeSelf && before == 0) before = its;
                part.gameObject.SetActive(its == number);
            }
            return before;
        }
    }
}
