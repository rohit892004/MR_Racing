using UnityEngine;

namespace RoomRacer
{
    /// <summary>Shows the controls and what is wrong with the track. Press L for a finished example.</summary>
    [AddComponentMenu("Room Racer/Test Room Help")]
    public sealed class TestRoomHelp : MonoBehaviour
    {
        const string Controls =
            "Left click: add a point, or drag a ball\n" +
            "Click the first ball: close the loop\n" +
            "Z: undo     C: clear     L: load the example\n" +
            "Right mouse + W A S D Q E: move around\n\n" +
            "Arrow keys or Xbox controller: drive\n" +
            "Space or A: boost     R or Y: back on the track\n" +
            "F: follow the car     T: let the car drive itself\n" +
            "Hold G: take the car in your hand";

        [SerializeField] TrackBuilder builder;

        GUIStyle style;

        void Update()
        {
            if (DesktopControls.ExamplePressed) builder.Layout.Set(TestRoomPlan.ExampleTrack(builder.Settings.lift), true);
            if (DesktopControls.RobotPressed) SwitchRobot();
        }

        static void SwitchRobot()
        {
            var racer = FindAnyObjectByType<CarOnTrack>();
            if (racer == null) return;
            if (racer.TryGetComponent(out RobotCarInput robot)) robot.enabled = !robot.enabled;
            else racer.gameObject.AddComponent<RobotCarInput>();
        }

        void OnGUI()
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 16, wordWrap = false };
                style.normal.textColor = Color.white;
                style.padding = new RectOffset(12, 12, 10, 10);
            }

            TrackPath path = builder.Path;
            string status = $"{builder.Layout.Points.Count} points, {path.Length:0.0} m{(path.IsClosed ? ", closed loop" : "")}";
            var text = new GUIContent($"{Controls}\n\n{status}{Describe(path.Issues)}");
            GUI.Box(new Rect(new Vector2(12f, 12f), style.CalcSize(text)), text, style);
        }

        static string Describe(TrackIssue issues)
        {
            string text = "";
            if ((issues & TrackIssue.TooSteep) != 0) text += "\nRed: too steep";
            if ((issues & TrackIssue.TurnTooTight) != 0) text += "\nRed: bend too tight";
            if ((issues & TrackIssue.NotEnoughHeadroom) != 0) text += "\nRed: too low for the car to pass under";
            if ((issues & TrackIssue.SomethingInTheWay) != 0) text += "\nRed: something is in the way";
            return text;
        }
    }
}
