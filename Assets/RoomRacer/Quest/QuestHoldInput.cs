#if ROOMRACER_ISDK
using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Input;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>
    /// Lets bare hands and Quest controllers take the car, with Meta's Interaction SDK. That finds out what the player
    /// points at and grabs, and moves the car along. This tells the game about it, and switches the grabbing off when
    /// a race starts.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CarInHand))]
    [DefaultExecutionOrder(-55)]
    [AddComponentMenu("Room Racer/Quest Hold Input")]
    public sealed class QuestHoldInput : HoldInput
    {
        // After its last button, the hands are still around the Xbox controller for this long (seconds).
        const float HandsAreFullFor = 2.5f;

        // One hand or one controller, with what it needs to grab from nearby and from a distance.
        sealed class Grabber
        {
            public GameObject parts;
            public IDistanceInteractor far;
            public ControllerRef controller;
            public HandRef hand;
            public ControllerSelector[] buttons;

            public bool IsPointing => parts.activeInHierarchy && far.State == InteractorState.Hover;
        }

        static OVRPlugin.HandState state;

        readonly List<Grabber> grabbers = new List<Grabber>();
        readonly List<GameObject> handles = new List<GameObject>();
        CarInHand hand;
        Grabbable grabbable;
        TrackBuilder builder;
        Grabber heldBy;
        float handsFullUntil;
        OVRInput.Controller buzzing;
        float buzzUntil;

        bool HasControllers => OVRInput.IsControllerConnected(OVRInput.Controller.RTouch) || OVRInput.IsControllerConnected(OVRInput.Controller.LTouch);

        public override string HowTo => HasControllers
            ? "Point a Quest controller at the car. Hold the grip button to take it."
            : "Point your hand at the car and pinch. Keep pinching to hold it.";

        // About the controller that also works the menus. That is the right one, or the left one when it is alone.
        public override bool NeedsConfirmButton => MayUseTrigger && grabbers.Exists(grabber =>
            grabber.controller != null && grabber.controller.Handedness == (QuestPads.IsLeftAlone ? Handedness.Left : Handedness.Right) && (grabber.IsPointing || grabber == heldBy && hand.IsInHand));

        // While the road can be changed, the trigger is for that. And while the player drives, it means go.
        bool MayUseTrigger => (builder == null || builder.IsLocked) && !hand.OnlyGrip;

        void Start()
        {
            hand = GetComponent<CarInHand>();
            builder = FindAnyObjectByType<TrackBuilder>();
            grabbable = hand.Car.GetComponent<Grabbable>();
            if (grabbable == null)
            {
                Debug.LogError("The car has no parts to grab. Open the Quest scene and click Room Racer > Add Hands.", this);
                enabled = false;
                return;
            }
            grabbable.WhenPointerEventRaised += OnPointerEvent;
            AddHandles(hand.Car.GetComponentsInChildren<HandGrabInteractable>(true));
            AddHandles(hand.Car.GetComponentsInChildren<DistanceHandGrabInteractable>(true));
            foreach (DistanceHandGrabInteractor far in FindObjectsByType<DistanceHandGrabInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) AddGrabber(far, far);
            foreach (DistanceGrabInteractor far in FindObjectsByType<DistanceGrabInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)) AddGrabber(far, far);
        }

        void OnDestroy()
        {
            if (grabbable != null) grabbable.WhenPointerEventRaised -= OnPointerEvent;
        }

        void OnDisable() => StopBuzz();

        void AddHandles(Component[] parts)
        {
            foreach (Component part in parts)
                if (!handles.Contains(part.gameObject)) handles.Add(part.gameObject);
        }

        void AddGrabber(MonoBehaviour part, IDistanceInteractor far)
        {
            // Near and far belong together: the group picks one of them.
            var group = part.GetComponentInParent<BestHoverInteractorGroup>(true);
            GameObject parts = group != null ? group.gameObject : part.gameObject;
            grabbers.Add(new Grabber
            {
                parts = parts,
                far = far,
                controller = part.GetComponent<ControllerRef>(),
                hand = part.GetComponent<HandRef>(),
                buttons = parts.GetComponentsInChildren<ControllerSelector>(true),
            });
        }

        void OnPointerEvent(PointerEvent pointer)
        {
            if (pointer.Type != PointerEventType.Select || !hand.Take()) return;
            var part = pointer.Data as Component;
            heldBy = part != null ? grabbers.Find(grabber => part.transform.IsChildOf(grabber.parts.transform)) : null;
            if (heldBy?.controller != null) Buzz(heldBy.controller.Handedness == Handedness.Right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch);
        }

        void Update()
        {
            if (Pad.IsInUse) handsFullUntil = Time.unscaledTime + HandsAreFullFor;
            if (Time.unscaledTime > buzzUntil) StopBuzz();

            // Until the car has been in the room for the first time, Meta's part doesn't have its list yet.
            bool isGrabbed = grabbable.SelectingPoints != null && grabbable.SelectingPointsCount > 0;
            if (hand.IsInHand && !isGrabbed) hand.LetGo();

            // The game took the car out of the hand, so the hand has to open too.
            bool mustOpen = isGrabbed && !hand.IsInHand;
            bool wanted = (hand.CanTake || hand.IsInHand) && Attention.IsHere;
            foreach (GameObject handle in handles) SetActive(handle, wanted && !mustOpen);

            ControllerButtonUsage buttons = ControllerButtonUsage.GripButton | (MayUseTrigger ? ControllerButtonUsage.TriggerButton : 0);
            hand.PointedFrom = null;
            foreach (Grabber grabber in grabbers)
            {
                bool isBusy = grabber.controller == null && !hand.IsInHand && (Time.unscaledTime < handsFullUntil || WantsMeta(grabber.hand));
                SetActive(grabber.parts, wanted && !isBusy);
                foreach (ControllerSelector selector in grabber.buttons) selector.ControllerButtonUsage = buttons;
                if (!hand.IsInHand && grabber.IsPointing) hand.PointedFrom = grabber.far.Origin.position;
            }
        }

        // Whoever looks into the palm and pinches wants Meta's menu, and not the car.
        static bool WantsMeta(IHand bare) =>
            OVRPlugin.GetHandState(OVRPlugin.Step.Render, bare.Handedness == Handedness.Left ? OVRPlugin.Hand.HandLeft : OVRPlugin.Hand.HandRight, ref state)
            && (state.Status & OVRPlugin.HandStatus.SystemGestureInProgress) != 0;

        static void SetActive(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }

        void Buzz(OVRInput.Controller controller)
        {
            StopBuzz();
            buzzing = controller;
            buzzUntil = Time.unscaledTime + 0.07f;
            OVRInput.SetControllerVibration(1f, 0.6f, controller);
        }

        void StopBuzz()
        {
            if (buzzing == OVRInput.Controller.None) return;
            OVRInput.SetControllerVibration(0f, 0f, buzzing);
            buzzing = OVRInput.Controller.None;
        }
    }
}
#endif
