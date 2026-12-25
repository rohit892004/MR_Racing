#if ROOMRACER_META_XR && ROOMRACER_ISDK
using System.Collections.Generic;
using System.Linq;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.GrabAPI;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>
    /// Lets hands and controllers take the car. On the camera rig it puts Meta's hands, with what they need to grab from
    /// nearby and from a distance. On the car it puts the parts that a right click > Interaction SDK > Add Distance Grab
    /// Interaction and Add Grab Interaction would add. Hands also hide the car now when they are in front of it.
    /// </summary>
    static class HandMaker
    {
        const string Rig = "Packages/com.meta.xr.sdk.interaction.ovr/Runtime/Prefabs/";
        const string Parts = "Packages/com.meta.xr.sdk.interaction/Runtime/Prefabs/";

        // The car floats this far in front of a controller, so it doesn't cover it (metres).
        static readonly Vector3 InFrontOfController = new Vector3(0f, 0.01f, 0.085f);

        /// <summary>False when the scene has no camera rig or no car, or when Meta's parts are missing.</summary>
        public static bool AddToScene()
        {
            var rig = Object.FindAnyObjectByType<OVRCameraRig>();
            var racer = Object.FindAnyObjectByType<CarOnTrack>();
            if (rig == null || racer == null) return false;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Rig + "OVRInteraction.prefab") == null)
            {
                Debug.LogWarning("Holding the car needs Meta XR Interaction SDK 210 or newer. Update it in the Package Manager.");
                return false;
            }

            if (Object.FindAnyObjectByType<OVRCameraRigRef>() == null) AddHands(rig);
            Car car = racer.GetComponentInChildren<Car>(true);
            if (car.GetComponent<Grabbable>() == null) AddHandles(car);
            if (racer.GetComponent<CarInHand>() == null) racer.gameObject.AddComponent<CarInHand>();
            if (racer.GetComponent<QuestHoldInput>() == null) racer.gameObject.AddComponent<QuestHoldInput>();
            QuestProject.AllowEmptyHands();
            EditorSceneManager.MarkSceneDirty(racer.gameObject.scene);
            return true;
        }

        // ------------------------------------------------------------------ on the camera rig

        static void AddHands(OVRCameraRig rig)
        {
            GameObject root = Place(Rig + "OVRInteraction.prefab", rig.transform, "Hands And Controllers");
            var cameraRig = root.GetComponent<OVRCameraRigRef>();
            var tracking = root.GetComponent<TrackingToWorldTransformerOVR>();
            TrackAssets.Fill(cameraRig, "_ovrCameraRig", rig);
            cameraRig.InjectRequireHands(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cameraRig);
            var head = root.GetComponentInChildren<Hmd>();

            GameObject hands = Place(Rig + "Hands/OVRHandsDataSource.prefab", root.transform, "Hands");
            foreach (var source in hands.GetComponentsInChildren<FromOVRHandDataSource>()) Connect(source, cameraRig, tracking);
            GameObject controllers = Place(Rig + "Controller/OVRControllersDataSource.prefab", root.transform, "Controllers");
            foreach (var source in controllers.GetComponentsInChildren<FromOVRControllerDataSource>()) Connect(source, cameraRig, tracking);

            foreach (string side in new[] { "Left", "Right" })
            {
                Hand hand = OfSide(hands.GetComponents<Hand>(), side);
                AddShape(hand, side, root.transform);
                Group(root.transform, side + " Hand Grabs",
                    ForHand("HandGrab/HandGrabInteractor.prefab", hand, head),
                    ForHand("DistanceHandGrab/DistanceHandGrabInteractor.prefab", hand, head));

                Controller controller = OfSide(controllers.GetComponents<Controller>(), side);
                Group(root.transform, side + " Controller Grabs",
                    ForController("Grab/ControllerGrabInteractor.prefab", controller),
                    ForController("DistanceHandGrab/ControllerDistanceGrabInteractor.prefab", controller));
            }
        }

        static void Connect(MonoBehaviour source, OVRCameraRigRef cameraRig, TrackingToWorldTransformerOVR tracking)
        {
            TrackAssets.Fill(source, "_cameraRigRef", cameraRig);
            TrackAssets.Fill(source, "_trackingToWorldTransformer", tracking);
        }

        // Both sides sit on the same object. Each one knows the object that its data comes from.
        static T OfSide<T>(T[] both, string side) where T : MonoBehaviour =>
            both.First(one => new SerializedObject(one).FindProperty("_iModifyDataFromSourceMono").objectReferenceValue.name.EndsWith(side));

        static GameObject ForHand(string prefab, Hand hand, Hmd head)
        {
            GameObject part = Place(Parts + prefab, null, null);
            TrackAssets.Fill(part.GetComponent<HandRef>(), "_hand", hand);
            if (part.TryGetComponent(out HmdRef eyes)) TrackAssets.Fill(eyes, "_hmd", head);
            return part;
        }

        static GameObject ForController(string prefab, Controller controller)
        {
            GameObject part = Place(Parts + prefab, null, null);
            TrackAssets.Fill(part.GetComponent<ControllerRef>(), "_controller", controller);
            return part;
        }

        // Only one of a group can grab at a time. The first one goes first: from nearby.
        static void Group(Transform parent, string name, params GameObject[] parts)
        {
            var group = new GameObject(name).AddComponent<BestHoverInteractorGroup>();
            group.transform.SetParent(parent, false);
            foreach (GameObject part in parts) part.transform.SetParent(group.transform, false);
            group.InjectInteractors(parts.Select(part => part.GetComponent<IInteractor>()).ToList());
            EditorUtility.SetDirty(group);
        }

        // The shape of the real hand. It draws nothing itself, but it hides the car and the road behind it.
        static void AddShape(Hand hand, string side, Transform parent)
        {
            GameObject shape = Place(Parts + $"Hands/OVRHandVisual{side}.prefab", parent, side + " Hand Shape");
            TrackAssets.Fill(shape.GetComponent<HandVisual>(), "_hand", hand);
            foreach (Renderer view in shape.GetComponentsInChildren<Renderer>(true))
            {
                view.sharedMaterial = TrackAssets.HandOccluder();
                view.shadowCastingMode = ShadowCastingMode.Off;
                view.receiveShadows = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(view);
            }
        }

        static GameObject Place(string path, Transform parent, string name)
        {
            var part = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            part.transform.SetParent(parent, false);
            if (name != null) part.name = name;
            return part;
        }

        // ------------------------------------------------------------------ on the car

        static void AddHandles(Car car)
        {
            var body = car.GetComponent<Rigidbody>();

            // Follows the hand that holds it. The size is up to Car In Hand.
            var follow = car.gameObject.AddComponent<GrabFreeTransformer>();
            follow.InjectOptionalScaleConstraints(new TransformerUtils.ScaleConstraints
            {
                XAxis = new TransformerUtils.ConstrainedAxis(),
                YAxis = new TransformerUtils.ConstrainedAxis(),
                ZAxis = new TransformerUtils.ConstrainedAxis(),
            });

            // One hand at a time: the other one takes it over. The physics are up to Car In Hand too.
            var grabbable = car.gameObject.AddComponent<Grabbable>();
            grabbable.MaxGrabPoints = 1;
            grabbable.TransferOnSecondSelection = true;
            grabbable.InjectOptionalTargetTransform(car.transform);
            grabbable.InjectOptionalOneGrabTransformer(follow);
            grabbable.InjectOptionalTwoGrabTransformer(follow);
            grabbable.InjectOptionalRigidbody(null);
            grabbable.InjectOptionalKinematicWhileSelected(false);
            grabbable.InjectOptionalThrowWhenUnselected(false);

            // From a distance: the middle of the car flies to the fingers, or to the front of the controller.
            var far = new GameObject("ISDK_DistanceHandGrabInteraction");
            far.transform.SetParent(car.transform, false);
            far.transform.localPosition = Vector3.up * (car.Size.y * 0.5f);
            var toHand = far.AddComponent<FlyToHand>();
            toHand.SetUp(Vector3.zero, true);
            var toController = far.AddComponent<FlyToHand>();
            toController.SetUp(InFrontOfController, false);

            // Only a real pinch, with the index finger. A hand around an Xbox controller doesn't look like that.
            var pinch = new GrabbingRule(HandFingerFlags.Index, GrabbingRule.DefaultPinchRule);
            pinch[HandFinger.Index] = FingerRequirement.Required;
            var farHand = far.AddComponent<DistanceHandGrabInteractable>();
            farHand.InjectAllDistanceHandGrabInteractable(GrabTypeFlags.Pinch, body, pinch, GrabbingRule.DefaultPalmRule);
            farHand.InjectOptionalPointableElement(grabbable);
            farHand.InjectOptionalMovementProvider(toHand);
            var farController = far.AddComponent<DistanceGrabInteractable>();
            farController.InjectAllGrabInteractable(body);
            farController.InjectOptionalPointableElement(grabbable);
            farController.InjectOptionalGrabSource(far.transform);
            farController.InjectOptionalMovementProvider(toController);

            // From nearby: it stays in the hand the way it was grabbed.
            var near = new GameObject("ISDK_HandGrabInteraction");
            near.transform.SetParent(car.transform, false);
            var nearHand = near.AddComponent<HandGrabInteractable>();
            nearHand.InjectAllHandGrabInteractable(GrabTypeFlags.All, body, GrabbingRule.DefaultPinchRule, GrabbingRule.DefaultPalmRule);
            nearHand.InjectOptionalPointableElement(grabbable);
            var nearController = near.AddComponent<GrabInteractable>();
            nearController.InjectAllGrabInteractable(body);
            nearController.InjectOptionalPointableElement(grabbable);

            // Rays from the pointer and from the wheels look past these too.
            foreach (GameObject part in new[] { far, near }) part.layer = car.gameObject.layer;
            foreach (MonoBehaviour part in car.GetComponentsInChildren<MonoBehaviour>(true)) EditorUtility.SetDirty(part);
        }
    }
}
#endif
