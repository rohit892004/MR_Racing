// Temporary. Written by Claude to test the grabbing without a headset: hands and controllers that follow a script.
// Goes away with the Setup Check folder.
using System.Collections;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>A head that looks at the car. Without a headset Meta's parts don't know where the player looks.</summary>
    [DefaultExecutionOrder(-85)]
    public sealed class PretendHead : DataSource<HmdDataAsset>
    {
        readonly HmdDataAsset data = new HmdDataAsset();
        ITrackingToWorldTransformer tracking;
        Transform eyes;
        Transform target;

        protected override HmdDataAsset DataAsset => data;

        public static void Add(Transform eyes, Transform target)
        {
            var head = FindAnyObjectByType<Hmd>();
            var made = new GameObject("Pretend Head").AddComponent<PretendHead>();
            made.eyes = eyes;
            made.target = target;
            made.tracking = FindAnyObjectByType<TrackingToWorldTransformerOVR>();
            made.InjectUpdateMode(UpdateModeFlags.UnityUpdate);
            head.enabled = false;
            head.InjectAllDataModifier(UpdateModeFlags.AfterPreviousStep, made, made, false);
            head.enabled = true;
        }

        protected override void UpdateData()
        {
            data.Config = new HmdDataSourceConfig { TrackingToWorldTransformer = tracking };
            data.Root = tracking.ToTrackingPose(new Pose(eyes.position, Quaternion.LookRotation(target.position - eyes.position)));
            data.IsTracked = true;
            data.FrameId = Time.frameCount;
        }
    }

    [DefaultExecutionOrder(-85)]
    public sealed class PretendHand : DataSource<HandDataAsset>
    {
        readonly HandDataAsset data = new HandDataAsset();
        ITrackingToWorldTransformer tracking;
        HandSkeleton skeleton;
        Handedness side;

        public Pose wrist = Pose.identity;
        public Vector3 aim;
        public bool isThere;
        public bool pinches;

        protected override HandDataAsset DataAsset => data;

        public static PretendHand Add(Handedness side)
        {
            var root = FindAnyObjectByType<HandSkeletonOVR>();
            Hand[] hands = root.GetComponents<Hand>();
            var made = new GameObject("Pretend Hand " + side).AddComponent<PretendHand>();
            made.side = side;
            made.tracking = FindAnyObjectByType<TrackingToWorldTransformerOVR>();
            made.skeleton = root[side];
            made.InjectUpdateMode(UpdateModeFlags.UnityUpdate);
            // Switched off and on, it listens to the new source.
            hands[(int)side].enabled = false;
            hands[(int)side].InjectAllDataModifier(UpdateModeFlags.AfterPreviousStep, made, made, false);
            hands[(int)side].enabled = true;
            return made;
        }

        protected override void UpdateData()
        {
            data.Config = new HandDataSourceConfig { Handedness = side, TrackingToWorldTransformer = tracking, HandSkeleton = skeleton };
            data.IsDataValid = true;
            data.IsConnected = data.IsTracked = data.IsHighConfidence = isThere;
            data.HandScale = 1f;
            data.RootPoseOrigin = data.PointerPoseOrigin = isThere ? PoseOrigin.RawTrackedPose : PoseOrigin.None;
            data.Root = tracking.ToTrackingPose(wrist);
            Vector3 from = wrist.position + wrist.rotation * new Vector3(0f, 0f, 0.09f);
            data.PointerPose = tracking.ToTrackingPose(new Pose(from, Quaternion.LookRotation(aim - from)));
            for (int i = 0; i < data.JointPoses.Length; i++) data.JointPoses[i] = FromWrist(i);
            if (pinches)
            {
                // From nearby Meta looks at the finger tips themselves.
                MoveTip(HandJointId.HandIndexTip, new Vector3(0f, -0.028f, 0.104f));
                MoveTip(HandJointId.HandThumbTip, new Vector3(0f, -0.034f, 0.098f));
            }
            for (int i = 0; i < data.IsFingerPinching.Length; i++)
            {
                data.IsFingerPinching[i] = pinches && i <= 1;
                data.IsFingerHighConfidence[i] = true;
                data.FingerPinchStrength[i] = pinches && i <= 1 ? 1f : 0f;
            }
        }

        void MoveTip(HandJointId tip, Vector3 to)
        {
            Vector3 move = to - data.JointPoses[(int)tip].position;
            for (int joint = (int)tip, i = 0; i < 3; i++, joint = skeleton.joints[joint].parent)
                data.JointPoses[joint].position += move * (1f - 0.3f * i);
        }

        Pose FromWrist(int joint)
        {
            Pose pose = Pose.identity;
            for (int guard = 0; joint >= 0 && joint != (int)HandJointId.HandWristRoot && guard < 8; guard++)
            {
                Pose local = skeleton.joints[joint].pose;
                pose = new Pose(local.position + local.rotation * pose.position, local.rotation * pose.rotation);
                joint = skeleton.joints[joint].parent;
            }
            return pose;
        }
    }

    [DefaultExecutionOrder(-85)]
    public sealed class PretendController : DataSource<ControllerDataAsset>
    {
        readonly ControllerDataAsset data = new ControllerDataAsset();
        ITrackingToWorldTransformer tracking;
        Handedness side;

        public Pose place = Pose.identity;
        public bool isThere;
        public bool grips;
        public bool pullsTrigger;

        protected override ControllerDataAsset DataAsset => data;

        public static PretendController Add(Handedness side)
        {
            Controller[] both = GameObject.Find("Controllers").GetComponents<Controller>();
            var made = new GameObject("Pretend Controller " + side).AddComponent<PretendController>();
            made.side = side;
            made.tracking = FindAnyObjectByType<TrackingToWorldTransformerOVR>();
            made.InjectUpdateMode(UpdateModeFlags.UnityUpdate);
            both[(int)side].enabled = false;
            both[(int)side].InjectAllDataModifier(UpdateModeFlags.AfterPreviousStep, made, made, false);
            both[(int)side].enabled = true;
            return made;
        }

        protected override void UpdateData()
        {
            data.Config = new ControllerDataSourceConfig { Handedness = side, TrackingToWorldTransformer = tracking };
            data.IsDataValid = true;
            data.IsConnected = data.IsTracked = isThere;
            data.RootPoseOrigin = data.PointerPoseOrigin = isThere ? PoseOrigin.RawTrackedPose : PoseOrigin.None;
            data.RootPose = data.PointerPose = tracking.ToTrackingPose(place);
            data.Input.Clear();
            data.Input.SetButton(ControllerButtonUsage.GripButton, grips);
            data.Input.SetButton(ControllerButtonUsage.TriggerButton, pullsTrigger);
        }
    }

    /// <summary>Takes the car with pretend hands, passes it on, lets go, and says for each step whether it went well.</summary>
    public static class HoldCheck
    {
        static CarInHand hold;
        static CarOnTrack racer;
        static Grabbable grabbable;
        static int failed;

        static void Check(string what, bool good, string more = "")
        {
            if (!good) failed++;
            Show.Say($"{(good ? "OK  " : "BAD ")} {what} {more}");
        }

        static string Where()
        {
            Transform car = racer.Car.transform;
            return $"| car {car.position:0.00} size {car.localScale.x:0.00} up {car.up.y:0.0} held {racer.Car.IsHeld} grabbed {grabbable.SelectingPointsCount} busy {hold.IsBusy}";
        }

        static IEnumerator Wait(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        // As in a race. The game would allow it again when the car stands still.
        static IEnumerator Forbid(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                hold.CanTake = false;
                yield return null;
            }
        }

        static Pose HandAt(Vector3 spot, Vector3 at, float roll = 0f) => new Pose(spot, Quaternion.LookRotation(at - spot) * Quaternion.Euler(0f, 0f, roll));

        static IEnumerator Aim(PretendHand hand, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                hand.aim = racer.Car.transform.position + Vector3.up * 0.05f;
                hand.wrist = HandAt(hand.wrist.position, hand.aim);
                yield return null;
            }
        }

        // What each of Meta's parts thinks, for when nothing happens.
        static void Explain()
        {
            var head = Object.FindAnyObjectByType<Hmd>();
            Show.Say($"  head known {head.TryGetRootPose(out Pose eyes)} {eyes.position:0.00} looks {eyes.forward:0.00}");
            foreach (Hand hand in Object.FindObjectsByType<Hand>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Show.Say($"  {hand.name} {hand.Handedness} active {hand.isActiveAndEnabled} valid {hand.IsTrackedDataValid} sure {hand.IsHighConfidence} root {(hand.GetRootPose(out Pose root) ? root.position.ToString("0.00") : "none")} points {(hand.GetPointerPose(out Pose point) ? point.position.ToString("0.00") + point.forward.ToString("0.00") : "none")}");
            foreach (var far in Object.FindObjectsByType<Oculus.Interaction.HandGrab.DistanceHandGrabInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Show.Say($"  far {far.transform.parent?.name}/{far.name} active {far.isActiveAndEnabled} state {far.State} candidate {far.Candidate}");
            foreach (var part in racer.Car.GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true))
                Show.Say($"  handle {part.name} active {part.isActiveAndEnabled} state {part.State} colliders {part.Colliders?.Length}");
        }

        static bool IsHome(out string more)
        {
            Pose home = racer.AboveHome(0f);
            Transform car = racer.Car.transform;
            float far = Vector3.Distance(home.position, car.position);
            float turn = Quaternion.Angle(home.rotation, car.rotation);
            more = $"| {far * 100f:0.0} cm from its place, {turn:0} degrees off, wheels {racer.Car.WheelsOnGround}, size {car.localScale.x:0.00}";
            return far < 0.04f && turn < 6f && racer.Car.WheelsOnGround == 4 && !hold.IsBusy && car.localScale.x == 1f && !racer.Car.IsHeld;
        }

        public static IEnumerator Run(CarOnTrack onTrack, Transform eyes, System.Func<string, IEnumerator> snap)
        {
            racer = onTrack;
            hold = racer.GetComponent<CarInHand>();
            grabbable = racer.Car.GetComponent<Grabbable>();
            failed = 0;
            PretendHead.Add(eyes, racer.Car.transform);
            PretendHand right = PretendHand.Add(Handedness.Right);
            PretendHand left = PretendHand.Add(Handedness.Left);
            yield return Wait(0.3f);

            Vector3 eye = eyes.position;
            Vector3 ahead = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, ahead);
            right.wrist = HandAt(eye + ahead * 0.28f + side * 0.16f - Vector3.up * 0.3f, racer.Car.transform.position);
            right.isThere = true;
            yield return Aim(right, 0.8f);
            Check("the hand points at the car", hold.PointedFrom.HasValue, Where());
            if (!hold.PointedFrom.HasValue) Explain();
            yield return snap("hold1_point");

            right.pinches = true;
            yield return Aim(right, 0.06f);
            Check("a pinch takes it", hold.IsInHand, Where());
            yield return Wait(0.5f);
            Vector3 pinch = right.wrist.position + right.wrist.rotation * new Vector3(0f, -0.03f, 0.1f);
            Check("it is small and in the hand", Mathf.Abs(racer.Car.transform.localScale.x - hold.SizeInHand) < 0.01f && Vector3.Distance(pinch, racer.Car.transform.position) < 0.12f, $"{Vector3.Distance(pinch, racer.Car.transform.position) * 100f:0} cm from the fingers {Where()}");
            Check("it is level", racer.Car.transform.up.y > 0.97f, Where());
            Check("no wheel smokes", racer.Car.WheelsOnGround == 0 && System.Array.TrueForAll(racer.Car.Wheels, wheel => wheel.Slip == 0f && !wheel.OnGround));
            yield return snap("hold2_inhand");

            // Move and turn the hand: the car has to come along.
            Pose before = right.wrist;
            Vector3 carBefore = racer.Car.transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                right.wrist = new Pose(before.position + Vector3.up * (0.12f * t), Quaternion.AngleAxis(170f * t, ahead) * before.rotation);
                yield return null;
            }
            yield return Wait(0.8f);
            Check("it turns over with the hand", racer.Car.transform.up.y < -0.7f, Where());
            Check("it moves with the hand", racer.Car.transform.position.y > carBefore.y + 0.04f, Where());
            yield return snap("hold3_upsidedown");
            right.wrist = new Pose(right.wrist.position, before.rotation);
            yield return Wait(0.3f);

            // The other hand takes it over from nearby.
            Vector3 spot = racer.Car.transform.position + Vector3.up * 0.03f;
            Quaternion look = Quaternion.LookRotation(Vector3.Cross(Vector3.up, side) * -1f + side * 0.6f);
            left.isThere = true;
            left.wrist = new Pose(spot - look * new Vector3(0f, -0.03f, 0.1f), look);
            left.aim = spot;
            yield return Wait(0.4f);
            left.pinches = true;
            yield return Wait(0.4f);
            Check("the other hand can take it", grabbable.SelectingPointsCount == 1 && hold.IsInHand, Where());
            foreach (var near in Object.FindObjectsByType<Oculus.Interaction.HandGrab.HandGrabInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int touched = 0;
                foreach (var _ in Oculus.Interaction.HandGrab.HandGrabInteractable.Registry.List(near)) touched++;
                Show.Say($"  near {near.Hand?.Handedness} active {near.isActiveAndEnabled} state {near.State} touches {touched} pinch {near.HandGrabApi.GetFingerPinchStrength(HandFinger.Index):0.00} palm {near.HandGrabApi.GetFingerPalmStrength(HandFinger.Index):0.00}");
                foreach (SphereCollider ball in near.Rigidbody.GetComponentsInChildren<SphereCollider>(true))
                    Show.Say($"    ball {ball.transform.parent.name} on {ball.enabled && ball.gameObject.activeInHierarchy} at {ball.transform.position:0.00} radius {ball.radius * ball.transform.lossyScale.x:0.000} layer {ball.gameObject.layer} body {near.Rigidbody.transform.position:0.00} sleeps {near.Rigidbody.IsSleeping()}");
                foreach (BoxCollider box in racer.Car.GetComponentsInChildren<BoxCollider>())
                    Show.Say($"    box {box.bounds.center:0.00} {box.bounds.size:0.00} layer {box.gameObject.layer} on {box.enabled} body {box.attachedRigidbody.name} kinematic {box.attachedRigidbody.isKinematic} broadcaster {racer.Car.GetComponents<InteractableTriggerBroadcaster>().Length}");
            }
            right.pinches = false;
            yield return Wait(0.3f);
            Check("it stays when the first hand opens", hold.IsInHand && grabbable.SelectingPointsCount == 1, Where());
            yield return snap("hold4_otherhand");
            right.isThere = false;

            left.pinches = false;
            yield return Wait(0.05f);
            Check("it flies when the hand opens", hold.IsFlying, Where());
            yield return Wait(0.12f);
            yield return snap("hold5_flying");
            yield return Wait(0.42f);
            yield return snap("hold6_growing");
            yield return Wait(1.2f);
            Check("it stands on the start line and looks along the road", IsHome(out string more), more);
            yield return snap("hold7_home");
            left.isThere = false;

            // Controllers, with the grip.
            PretendController pad = PretendController.Add(Handedness.Right);
            yield return Wait(0.2f);
            pad.isThere = true;
            hold.CanTake = true;
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                pad.place = HandAt(eye + ahead * 0.3f + side * 0.15f - Vector3.up * 0.3f, racer.Car.transform.position + Vector3.up * 0.05f);
                hold.CanTake = true;
                yield return null;
            }
            Check("the controller points at the car", hold.PointedFrom.HasValue, Where());
            pad.grips = true;
            yield return Wait(0.5f);
            Check("the grip button takes it", hold.IsInHand, $"{Vector3.Distance(pad.place.position, racer.Car.transform.position) * 100f:0} cm from the controller {Where()}");
            yield return snap("hold8_controller");

            // The other controller takes it over from nearby.
            PretendController other = PretendController.Add(Handedness.Left);
            other.place = new Pose(racer.Car.transform.position + Vector3.up * 0.02f, Quaternion.LookRotation(ahead));
            other.isThere = true;
            yield return Wait(0.5f);
            other.grips = true;
            yield return Wait(0.3f);
            pad.grips = false;
            yield return Wait(0.3f);
            Check("the other controller takes it over", hold.IsInHand && grabbable.SelectingPointsCount == 1, Where());
            yield return snap("hold9_othercontroller");

            // The race starts: the hand has to let go of it.
            hold.SendHome();
            yield return Forbid(1.6f);
            Check("the race takes it out of the hand", IsHome(out more) && grabbable.SelectingPointsCount == 0, more);
            pad.grips = other.grips = false;
            other.isThere = false;
            yield return Forbid(0.2f);
            pad.grips = true;
            yield return Forbid(0.4f);
            Check("nobody can take it during a race", !hold.IsBusy, Where());
            pad.grips = false;
            pad.isThere = false;
            Show.Say($"holding: {failed} checks failed");
        }
    }
}
