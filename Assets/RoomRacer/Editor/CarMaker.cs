using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Turns a car model into a toy that drives. It finds the wheels by their names and places, gives each one its own
    /// middle to turn around, and adds the physics. The model itself is not changed.
    /// </summary>
    static class CarMaker
    {
        const string Prefab = TrackAssets.Root + "/Prefabs/Racer.prefab";

        // The car of the game, drawn for it: BAWANDAR 01.
        const string OwnModel = TrackAssets.Root + "/Car/Model/Bawandar.fbx";
        const int IgnoreRaycastLayer = 2;

        // About 1:12, like many remote controlled cars. It leaves room for steering on a 45 cm road (metres).
        const float ToyLength = 0.42f;

        static readonly string[] WheelWords = { "wheel", "wheels", "tire", "tires", "tyre", "tyres", "rim", "rims", "rotor", "disc", "disk", "hubcap", "caliper", "brake" };
        static readonly string[] NotWheelWords = { "arch", "steering", "spare", "well", "light", "lights", "brakelight", "brakelights", "pedal" };
        static readonly string[] FanWords = { "turbine", "fan" };
        static readonly string[] StandsStillWords = { "caliper", "logo" };
        static readonly string[] FrontWords = { "headlight", "headlights", "hood", "bonnet", "windshield", "front" };
        static readonly string[] BackWords = { "taillight", "taillights", "brakelight", "brakelights", "trunk", "boot", "exhaust", "rear", "back" };

        /// <summary>Is there a car? If nobody chose one, this makes the one that comes with the game.</summary>
        public static bool IsReady() => AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) != null || MakeOwn();

        /// <summary>Makes the car that comes with the game, also when there was another one.</summary>
        public static bool MakeOwn()
        {
            KeepPaintInModel();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(OwnModel);
            if (model == null) return false;
            CarPaint.IsNew = true;
            try
            {
                MakeFrom(model);
            }
            finally
            {
                CarPaint.IsNew = false;
            }
            return true;
        }

        // Unity can also put the paint of a model into files of its own. It would go on using those, with the old colours, when
        // the car gets new ones.
        static void KeepPaintInModel()
        {
            if (!(AssetImporter.GetAtPath(OwnModel) is ModelImporter importer) || importer.materialLocation == ModelImporterMaterialLocation.InPrefab) return;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.SaveAndReimport();
            AssetDatabase.DeleteAsset(TrackAssets.Root + "/Car/Model/Materials");
        }

        /// <summary>Adds the car to the open scene, with the controls that belong there.</summary>
        public static GameObject AddToScene()
        {
            var there = Object.FindAnyObjectByType<CarOnTrack>();
            if (there != null) return there.gameObject;

            var racer = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            TrackAssets.Fill(racer.GetComponent<CarOnTrack>(), "builder", Object.FindAnyObjectByType<TrackBuilder>());
            if (Object.FindAnyObjectByType<MouseTrackInput>() != null)
            {
                racer.AddComponent<KeyboardCarInput>();
                AddMouseHold(racer);
            }
#if ROOMRACER_META_XR
            if (Object.FindAnyObjectByType<QuestTrackInput>() != null)
            {
                racer.AddComponent<QuestCarInput>();
                racer.AddComponent<ControllerHint>();
                QuestProject.AllowEmptyHands();
            }
#endif
            CarPaint.LightScene();
            EditorSceneManager.MarkSceneDirty(racer.scene);
            return racer;
        }

        /// <summary>For the test room: the G key takes the car, because there are no hands.</summary>
        public static void AddMouseHold(GameObject racer)
        {
            if (racer.GetComponent<CarInHand>() == null) racer.AddComponent<CarInHand>();
            if (racer.GetComponent<MouseHoldInput>() == null) racer.AddComponent<MouseHoldInput>();
        }

        /// <summary>Makes the prefab. An older one is replaced, and the scenes that use it get the new car.</summary>
        public static void MakeFrom(GameObject model)
        {
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(model);
            if (PrefabUtility.IsPartOfPrefabInstance(copy))
                PrefabUtility.UnpackPrefabInstance(copy, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (Component extra in copy.GetComponentsInChildren<Component>(true))
                if (!(extra is Transform || extra is Renderer || extra is MeshFilter)) Object.DestroyImmediate(extra);

            List<Renderer> parts = copy.GetComponentsInChildren<Renderer>(true).ToList();
            FaceForward(copy.transform, parts);
            Build(copy, parts, AssetDatabase.GetAssetPath(model));
        }

        static void Build(GameObject copy, List<Renderer> parts, string modelPath)
        {
            Bounds all = BoundsOf(parts);
            Corner[] corners = FindWheels(parts, all);
            float scale = ToyLength / all.size.z;

            // The ground is where the wheels end, and the middle of the car is halfway between the axles.
            float ground = corners.Average(corner => corner.centre.y - corner.radius);
            var middle = new Vector3(corners.Average(corner => corner.centre.x), ground, corners.Average(corner => corner.centre.z));

            var root = new GameObject("Racer", typeof(CarDriver), typeof(CarOnTrack), typeof(CarInHand), typeof(GamepadCarInput));
            var car = new GameObject("Car", typeof(Rigidbody), typeof(Car), typeof(CarView));
            car.transform.SetParent(root.transform, false);

            CarPaint.Dress(parts, modelPath);
            CarNumber.Show(copy, 1);
            var hubs = new CarView.WheelParts[corners.Length];
            var wheels = new Wheel[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                Corner corner = corners[i];
                Transform hub = new GameObject(corner.name).transform;
                Transform rolling = new GameObject("Rolling").transform;
                hub.position = corner.centre;
                rolling.SetParent(hub, false);
                foreach (Renderer part in corner.parts)
                    part.transform.SetParent(HasWord(part.name, StandsStillWords) ? hub : rolling, true);

                wheels[i] = new Wheel { isFront = corner.isFront, radius = corner.radius * scale };
                wheels[i].centre = (corner.centre - middle) * scale;
                wheels[i].centre.y = wheels[i].radius;
                hub.SetParent(car.transform, false);
                hub.localPosition = wheels[i].centre;
                hub.localScale = Vector3.one * scale;
                hubs[i] = new CarView.WheelParts { hub = hub, rolling = rolling };
            }

            Transform[] fans = parts.Where(part => HasWord(part.name, FanWords)).Select(FanFor).ToArray();
            copy.name = "Body";
            copy.transform.SetParent(car.transform, false);
            copy.transform.localPosition = -middle * scale;
            copy.transform.localScale = Vector3.one * scale;

            var size = new Vector3(all.size.x * scale, (all.max.y - ground) * scale, ToyLength);
            float back = (all.min.z - middle.z) * scale;
            AddBoxes(car, size, back, wheels);

            car.GetComponent<Car>().SetUp(CarSettings(), TrackAssets.Settings(), wheels, size);
            car.GetComponent<CarView>().SetUp(hubs, parts.Where(part => HasWord(part.name, "brakelight", "brakelights")).Where(CarPaint.IsGlow).ToArray(), fans);
            TrackAssets.Fill(root.GetComponent<CarDriver>(), "car", car.GetComponent<Car>());
            TrackAssets.Fill(root.GetComponent<CarOnTrack>(), "car", car.GetComponent<Car>());
            AddShadow(root, car.GetComponent<Car>());

            // Rays from the pointer and from the wheels look past the car itself.
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = IgnoreRaycastLayer;

            TrackAssets.MakeFolderFor(Prefab);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            Object.DestroyImmediate(root);
        }

        // A turbine gets its own middle to turn around, and looks along the car.
        static Transform FanFor(Renderer part)
        {
            Transform fan = new GameObject("Fan").transform;
            fan.position = part.bounds.center;
            fan.SetParent(part.transform.parent, true);
            part.transform.SetParent(fan, true);
            return fan;
        }

        // Three boxes, higher at the front and the back, so the bumpers clear the start of a ramp.
        static void AddBoxes(GameObject car, Vector3 size, float back, Wheel[] wheels)
        {
            float radius = wheels.Max(wheel => wheel.radius);
            float axle = wheels.Max(wheel => wheel.centre.z);
            float middle = back + size.z * 0.5f;
            Box(car, new Vector3(size.x * 0.75f, radius * 1.2f, axle * 2f - radius * 2.4f), new Vector3(0f, radius * 1.25f, 0f));
            Box(car, new Vector3(size.x * 0.96f, size.y * 0.6f - radius * 1.5f, size.z * 0.97f), new Vector3(0f, (size.y * 0.6f + radius * 1.5f) * 0.5f, middle));
            Box(car, new Vector3(size.x * 0.7f, size.y * 0.42f, size.z * 0.45f), new Vector3(0f, size.y * 0.77f, middle));
        }

        static void Box(GameObject car, Vector3 size, Vector3 centre)
        {
            var box = car.AddComponent<BoxCollider>();
            box.size = size;
            box.center = centre;
            box.sharedMaterial = Slippery();
        }

        static void AddShadow(GameObject root, Car car)
        {
            var shadow = new GameObject("Shadow", typeof(MeshFilter), typeof(MeshRenderer), typeof(CarShadow));
            shadow.transform.SetParent(root.transform, false);
            shadow.transform.localScale = new Vector3(car.Size.x * 1.35f, 1f, car.Size.z * 1.15f);
            shadow.GetComponent<MeshFilter>().sharedMesh = CarPaint.FlatSquare();
            var patch = shadow.GetComponent<MeshRenderer>();
            patch.sharedMaterial = CarPaint.Shadow();
            patch.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            patch.receiveShadows = false;
            TrackAssets.Fill(shadow.GetComponent<CarShadow>(), "car", car);
        }

        static CarSettings CarSettings() => TrackAssets.LoadOrMake("Settings/CarSettings.asset", ScriptableObject.CreateInstance<CarSettings>);

        static PhysicsMaterial Slippery() => TrackAssets.LoadOrMake("Settings/CarBody.physicMaterial", () => new PhysicsMaterial
        {
            dynamicFriction = 0.15f,
            staticFriction = 0.15f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum,
        });

        sealed class Corner
        {
            public string name;
            public bool isFront;
            public Vector3 centre;
            public float radius;
            public readonly List<Renderer> parts = new List<Renderer>();
        }

        // Every part with a wheel word in its name goes to the corner it is in. The biggest part there, the tyre,
        // gives the middle and the size.
        static Corner[] FindWheels(List<Renderer> parts, Bounds all)
        {
            var corners = new Corner[4];
            for (int i = 0; i < 4; i++) corners[i] = new Corner { isFront = i < 2, name = $"Wheel {(i < 2 ? "Front" : "Back")} {(i % 2 == 0 ? "Left" : "Right")}" };

            foreach (Renderer part in parts)
            {
                if (!HasWord(part.name, WheelWords) || HasWord(part.name, NotWheelWords)) continue;
                Vector3 offset = part.bounds.center - all.center;
                bool oneWheel = part.bounds.size.x < all.size.x * 0.4f && part.bounds.size.z < all.size.z * 0.3f;
                if (oneWheel) corners[(offset.z > 0f ? 0 : 2) + (offset.x < 0f ? 0 : 1)].parts.Add(part);
            }

            for (int i = 0; i < 4; i++)
            {
                Corner corner = corners[i];
                if (corner.parts.Count > 0)
                {
                    Bounds tyre = corner.parts.OrderByDescending(part => part.bounds.size.y).First().bounds;
                    corner.centre = tyre.center;
                    corner.radius = tyre.extents.y;
                    continue;
                }

                // No separate wheel here. The car still drives, but you won't see this wheel turn.
                corner.radius = all.size.y * 0.27f;
                corner.centre = new Vector3(
                    all.center.x + all.extents.x * (i % 2 == 0 ? -0.82f : 0.82f), all.min.y + corner.radius,
                    all.center.z + all.extents.z * (i < 2 ? 0.6f : -0.6f));
            }
            return corners;
        }

        // The car has to look along +z. Its lights and bumpers tell which end is the front.
        static void FaceForward(Transform model, List<Renderer> parts)
        {
            Bounds all = BoundsOf(parts);
            if (all.size.x > all.size.z)
            {
                model.Rotate(0f, 90f, 0f, Space.World);
                all = BoundsOf(parts);
            }

            float front = 0f;
            foreach (Renderer part in parts)
            {
                float ahead = (part.bounds.center.z - all.center.z) / all.extents.z;
                if (HasWord(part.name, FrontWords)) front += ahead;
                if (HasWord(part.name, BackWords)) front -= ahead;
            }
            if (front < 0f) model.Rotate(0f, 180f, 0f, Space.World);
        }

        static Bounds BoundsOf(List<Renderer> parts)
        {
            Bounds all = parts[0].bounds;
            foreach (Renderer part in parts) all.Encapsulate(part.bounds);
            return all;
        }

        public static bool HasWord(string name, params string[] words)
        {
            foreach (string word in Regex.Split(name.ToLowerInvariant(), "[^a-z]+"))
                if (words.Contains(word)) return true;
            return false;
        }
    }
}
