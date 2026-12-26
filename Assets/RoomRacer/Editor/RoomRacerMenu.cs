using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>
    /// The Room Racer menu at the top of the Unity Editor. The scenes are yours to change, so each one is only
    /// built when it isn't there yet.
    /// </summary>
    static class RoomRacerMenu
    {
        const string OpenTestRoom = "Room Racer/Open Test Room";
        const string OpenQuestScene = "Room Racer/Open Quest Scene";
        const string AddCar = "Room Racer/Add The Car";
        const string AddOtherCar = "Room Racer/Add Car From Selected Model";
        const string AddGame = "Room Racer/Add The Game";
        const string AddHands = "Room Racer/Add Hands";
        const string BringUpToDate = "Room Racer/Bring Up To Date";

        [MenuItem(OpenTestRoom)]
        static void OpenTestRoomClicked()
        {
            if (!UsesUrp() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (IsMissing(TestRoomScene.Path)) TestRoomScene.Create();
            else EditorSceneManager.OpenScene(TestRoomScene.Path);
        }

        [MenuItem(OpenQuestScene)]
        static void OpenQuestSceneClicked()
        {
#if ROOMRACER_META_XR && ROOMRACER_MRUK
            if (!UsesUrp() || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (IsMissing(QuestScene.Path))
            {
                QuestProject.Prepare();
                QuestScene.Create();
                Debug.Log("The Quest scene is ready. Before you build, fix what Window > Meta > Tools > Project Setup Tool lists.");
            }
            else EditorSceneManager.OpenScene(QuestScene.Path);
#else
            Say("This needs Meta's SDK. Add \"Meta XR All-in-One SDK\" to the project, then click this again.");
#endif
        }

        [MenuItem(AddCar)]
        static void AddCarClicked()
        {
            if (!UsesUrp() || !HasTrack()) return;
            if (CarMaker.MakeOwn()) Selection.activeObject = CarMaker.AddToScene();
            else Say("The model of the car is missing. Import the kit again.");
        }

        [MenuItem(AddOtherCar)]
        static void AddOtherCarClicked()
        {
            GameObject model = SelectedModel();
            if (model == null)
            {
                Say("Click your car model in the Project window first, then click this again.");
                return;
            }
            if (!UsesUrp() || !HasTrack()) return;

            // A model that stands in the scene makes room for the toy.
            GameObject standIn = PrefabUtility.GetOutermostPrefabInstanceRoot(Selection.activeGameObject);
            CarMaker.MakeFrom(model);
            Selection.activeObject = CarMaker.AddToScene();
            if (standIn != null) Undo.DestroyObjectImmediate(standIn);
        }

        static bool HasTrack()
        {
            if (Object.FindAnyObjectByType<TrackBuilder>() != null) return true;
            Say("Open the test room or the Quest scene first. The car needs a track to drive on.");
            return false;
        }

        [MenuItem(AddGame)]
        static void AddGameClicked()
        {
            if (!UsesUrp()) return;
            if (Object.FindAnyObjectByType<TrackBuilder>() == null || Object.FindAnyObjectByType<CarOnTrack>() == null)
            {
                Say("The game needs a track and a car. Open the test room or the Quest scene, and add the car first.");
                return;
            }
            Selection.activeObject = GameMaker.AddToScene();
        }

        [MenuItem(AddHands)]
        static void AddHandsClicked()
        {
            var racer = Object.FindAnyObjectByType<CarOnTrack>();
            if (racer == null)
            {
                Say("Hands need a car to hold. Open the test room or the Quest scene, and add the car first.");
                return;
            }
            GameMaker.BringUpToDate();
            if (Object.FindAnyObjectByType<MouseTrackInput>() != null)
            {
                CarMaker.AddMouseHold(racer.gameObject);
                EditorSceneManager.MarkSceneDirty(racer.gameObject.scene);
                Selection.activeObject = racer;
                return;
            }
#if ROOMRACER_META_XR && ROOMRACER_ISDK
            if (HandMaker.AddToScene()) Selection.activeObject = racer;
            else Say("The hands could not be added. They need the Quest scene, and Meta XR Interaction SDK 210 or newer.");
#else
            Say("This needs Meta's SDK. Add \"Meta XR All-in-One SDK\" to the project, then click this again.");
#endif
        }

        // After a newer version of the kit was imported: adds what is new to the game that is already there.
        [MenuItem(BringUpToDate)]
        static void BringUpToDateClicked()
        {
            if (!UsesUrp()) return;
            GameMaker.BringUpToDate();
            Debug.Log("Room Racer is up to date.");
        }

        // The model itself, or the model that the selected object in the scene was made from.
        static GameObject SelectedModel()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null) return null;
            if (!EditorUtility.IsPersistent(selected)) selected = PrefabUtility.GetCorrespondingObjectFromOriginalSource(selected);
            if (selected == null) return null;
            selected = selected.transform.root.gameObject;
            return PrefabUtility.GetPrefabAssetType(selected) == PrefabAssetType.Model ? selected : null;
        }

        [MenuItem(OpenTestRoom, true)]
        [MenuItem(OpenQuestScene, true)]
        [MenuItem(AddCar, true)]
        [MenuItem(AddOtherCar, true)]
        [MenuItem(AddGame, true)]
        [MenuItem(AddHands, true)]
        [MenuItem(BringUpToDate, true)]
        static bool NotPlaying() => !EditorApplication.isPlayingOrWillChangePlaymode;

        static bool IsMissing(string scene) => AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null;

        static bool UsesUrp()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.currentRenderPipeline;
            if (pipeline != null && pipeline.GetType().Name == "UniversalRenderPipelineAsset") return true;
            Say("The track shader needs the Universal Render Pipeline (URP). The easiest way is a new project from the Universal 3D template.");
            return false;
        }

        static void Say(string message) => EditorUtility.DisplayDialog("Room Racer", message, "OK");
    }
}
