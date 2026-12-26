using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoomRacer
{
    /// <summary>
    /// Adds the game to a scene that has a track and a car: story, menus, races, effects and sound. The first time it
    /// makes the assets for that. After that they are yours to change, and nothing here overwrites them.
    /// </summary>
    static class GameMaker
    {
        const string Letters = TrackAssets.Root + "/Fonts/Letters";
        const string GamePath = "Prefabs/Game.prefab";

        public static GameObject AddToScene()
        {
            var there = Object.FindAnyObjectByType<Game>();
            if (there != null) return there.gameObject;

            BringUpToDate();
            var game = (GameObject)PrefabUtility.InstantiatePrefab(GamePrefab());
            if (Object.FindAnyObjectByType<MouseTrackInput>() != null)
            {
                game.AddComponent<KeyboardMenuInput>();
                game.AddComponent<TestRoomName>();
            }
#if ROOMRACER_META_XR
            if (Object.FindAnyObjectByType<QuestTrackInput>() != null)
            {
                game.AddComponent<QuestMenuInput>();
                QuestProject.UseClearSound();
#if ROOMRACER_MRUK
                game.AddComponent<QuestRoomName>();
#endif
            }

            // The game has its own signs that say what to do.
            var hint = Object.FindAnyObjectByType<ControllerHint>();
            if (hint != null) Object.DestroyImmediate(hint);
#endif
            EditorSceneManager.MarkSceneDirty(game.scene);
            return game;
        }

        static GameObject GamePrefab() => TrackAssets.LoadOrMakePrefab(GamePath, () =>
        {
            var root = new GameObject("Game", typeof(Game), typeof(MenuButtons), typeof(GamepadMenuInput), typeof(Radio), typeof(Music),
                typeof(Sounds), typeof(RoomLight), typeof(BoostTank), typeof(RoadKeeper));
            Child(root, "Card", typeof(MeshFilter), typeof(MeshRenderer), typeof(Sign), typeof(Card));
            Child(root, "Car Sign", typeof(MeshFilter), typeof(MeshRenderer), typeof(Sign), typeof(CarSign));
            AddPadSign(root);
            Child(root, "Road Glow", typeof(MeshFilter), typeof(MeshRenderer), typeof(RoadGlow));
            Child(root, "Skid Marks", typeof(MeshFilter), typeof(MeshRenderer), typeof(SkidMarks));
            Child(root, "Gates", typeof(GateArches));
            Child(root, "Sparks", typeof(SparkField));
            Child(root, "Echo", typeof(Echo));
            Child(root, "Portal", typeof(Portal));
            Child(root, "Car Lights", typeof(CarLights));
            Child(root, "Car Sounds", typeof(CarSounds));
            GameLook look = Look();
            EffectMaker.AddParticles(Child(root, "Effects", typeof(CarEffects)).GetComponent<CarEffects>(), look);

            foreach (MonoBehaviour part in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                FillIfThere(part, "look", look);
                FillIfThere(part, "sounds", SoundMaker.Book());
                FillIfThere(part, "story", Story());
            }
            return root;
        });

        static GameObject Child(GameObject parent, string name, params Type[] parts)
        {
            var child = new GameObject(name, parts);
            child.transform.SetParent(parent.transform, false);
            return child;
        }

        static void FillIfThere(Object target, string slot, Object value)
        {
            if (new SerializedObject(target).FindProperty(slot) != null) TrackAssets.Fill(target, slot, value);
        }

        static Story Story()
        {
            Story story = TrackAssets.LoadOrMake("Settings/Story.asset", () =>
            {
                var made = ScriptableObject.CreateInstance<Story>();
                made.chapters = StoryText.Chapters();
                return made;
            });
            AddNewLines(story);
            return story;
        }

        // A newer version of the kit can have lines that an older story doesn't know. Your own words stay as they are.
        static void AddNewLines(Story story)
        {
            var lines = new List<Line>(story.lines);
            foreach (Line line in StoryText.Lines())
                if (story.Find(line.name) == null) lines.Add(line);
            if (lines.Count == story.lines.Length) return;
            story.lines = lines.ToArray();
            SoundMaker.AddVoices(story);
            EditorUtility.SetDirty(story);
        }

        /// <summary>Adds what is new in the kit to a game that was made with an older one.</summary>
        public static void BringUpToDate()
        {
            SoundMaker.Book();
            Story();
            UpdateLetters();
            UpdateRoad();
            GamePrefab();
            AddNewParts();
#if ROOMRACER_NETCODE
            OnlineMaker.AddToGame(GamePath);
#endif
#if ROOMRACER_PLATFORM
            AddStorePass();
#endif
#if ROOMRACER_META_XR
            QuestProject.UsePictures();
            QuestProject.SendNoReports();
#endif
            AssetDatabase.SaveAssets();
        }

        // A game from before the sign about controllers.
        static void AddNewParts()
        {
            string path = $"{TrackAssets.Root}/{GamePath}";
            GameObject game = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (game.GetComponentInChildren<PadSign>(true) != null) return;
                FillIfThere(AddPadSign(game), "look", Look());
                PrefabUtility.SaveAsPrefabAsset(game, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(game);
            }
        }

        static PadSign AddPadSign(GameObject game) => Child(game, "Controller Sign", typeof(MeshFilter), typeof(MeshRenderer), typeof(Sign), typeof(PadSign)).GetComponent<PadSign>();

#if ROOMRACER_PLATFORM
        // Meta wants every game in its store to ask whether the player owns it.
        static void AddStorePass()
        {
            string path = $"{TrackAssets.Root}/{GamePath}";
            GameObject game = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (game.GetComponentInChildren<StorePass>(true) != null) return;
                game.AddComponent<MetaStorePass>();
                PrefabUtility.SaveAsPrefabAsset(game, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(game);
            }
        }
#endif

        // In the beginning a ball could stand on the side of a chair. Whoever chose another number keeps it.
        static void UpdateRoad()
        {
            const float Before = 65f;
            foreach (string found in AssetDatabase.FindAssets("t:TrackSettings"))
            {
                var road = AssetDatabase.LoadAssetAtPath<TrackSettings>(AssetDatabase.GUIDToAssetPath(found));
                if (road.steepestSurface != Before) continue;
                road.steepestSurface = ScriptableObject.CreateInstance<TrackSettings>().steepestSurface;
                EditorUtility.SetDirty(road);
            }
        }

        // New icons come with a new picture, and a new list of where they are on it.
        static void UpdateLetters()
        {
            SignFont font = Font();
            string before = JsonUtility.ToJson(font);
            JsonUtility.FromJsonOverwrite(AssetDatabase.LoadAssetAtPath<TextAsset>(Letters + ".json").text, font);
            font.Refresh();
            if (JsonUtility.ToJson(font) != before) EditorUtility.SetDirty(font);
        }

        static GameLook Look() => TrackAssets.LoadOrMake("Settings/GameLook.asset", () =>
        {
            var look = ScriptableObject.CreateInstance<GameLook>();
            look.glow = Glow("Glow", 0f, 1f);
            look.star = Glow("Star", 3f, 1.4f);
            look.beam = Glow("Beam", 2f, 1f);
            look.smoke = Material("Smoke", "RoomRacer/Smoke");
            look.neon = Material("Neon", "RoomRacer/Neon", neon => neon.SetColor("_BaseColor", look.good));
            look.hologram = Material("Echo", "RoomRacer/Hologram", echo => echo.SetColor("_BaseColor", look.rival));
            look.portalDisc = Material("Portal", "RoomRacer/Portal", portal => portal.SetColor("_OuterColor", look.portal));
            look.skidMark = Material("SkidMark", "RoomRacer/Skid Mark");
            look.letters = Font();
            return look;
        });

        static Material Glow(string name, float shape, float strength) => Material(name, "RoomRacer/Glow", glow =>
        {
            glow.SetFloat("_Shape", shape);
            glow.SetFloat("_Strength", strength);
        });

        static Material Material(string name, string shader, Action<Material> set = null) => TrackAssets.LoadOrMake($"Materials/Game/{name}.mat", () =>
        {
            var material = new Material(Shader.Find(shader));
            set?.Invoke(material);
            return material;
        });

        // The picture with the letters, and a list that says where each one is.
        static SignFont Font() => TrackAssets.LoadOrMake("Settings/Letters.asset", () =>
        {
            PrepareLetters();
            var list = AssetDatabase.LoadAssetAtPath<TextAsset>(Letters + ".json");
            var font = ScriptableObject.CreateInstance<SignFont>();
            JsonUtility.FromJsonOverwrite(list.text, font);
            font.material = Material("Sign", "RoomRacer/Sign", sign => sign.SetTexture("_Letters", AssetDatabase.LoadAssetAtPath<Texture2D>(Letters + ".png")));
            return font;
        });

        // It stores distances, not colours, so Unity must leave the numbers alone.
        static void PrepareLetters()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Letters + ".png");
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.textureType = TextureImporterType.SingleChannel;
            settings.textureShape = TextureImporterShape.Texture2D;
            settings.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            settings.sRGBTexture = false;
            settings.mipmapEnabled = true;
            settings.filterMode = FilterMode.Trilinear;
            settings.wrapMode = TextureWrapMode.Clamp;
            settings.npotScale = TextureImporterNPOTScale.None;
            importer.SetTextureSettings(settings);
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
    }
}
