using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>
    /// The looks of the car. Models usually arrive dull, and with white sheets where the lights should glow. This makes
    /// new materials with the same colours and textures: shiny paint, dark glass, metal rims and real lights.
    /// </summary>
    static class CarPaint
    {
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BumpMap = Shader.PropertyToID("_BumpMap");

        /// <summary>The car has new colours. Paint from before is replaced, and stays the same file.</summary>
        public static bool IsNew { get; set; }

        public static void Dress(List<Renderer> parts, string modelPath)
        {
            foreach (Renderer part in parts)
                part.sharedMaterials = part.sharedMaterials.Select(old => old == null ? null : Repaint(old, modelPath)).ToArray();
        }

        public static bool IsGlow(Renderer part) => part.sharedMaterials.Any(material => material != null && IsGlow(material.name));

        static bool IsGlow(string name) => CarMaker.HasWord(name, "alphaadd", "additive", "glow");

        static Material Repaint(Material old, string modelPath)
        {
            string name = old.name;
            string file = string.Concat(name.Select(letter => char.IsLetterOrDigit(letter) ? letter : '_'));
            Material mine = TrackAssets.LoadOrMake($"Materials/Car/{file}.mat", () => Mix(old, modelPath));
            if (!IsNew) return mine;
            Material mixed = Mix(old, modelPath);
            mixed.name = mine.name;
            EditorUtility.CopySerialized(mixed, mine);
            EditorUtility.SetDirty(mine);
            Object.DestroyImmediate(mixed);
            return mine;
        }

        static Material Mix(Material old, string modelPath)
        {
            string name = old.name;
            if (IsGlow(name)) return Glow(name, modelPath);

            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Texture picture = old.HasProperty(BaseMap) ? old.GetTexture(BaseMap) : old.mainTexture;
            Color color = old.HasProperty(BaseColor) ? old.GetColor(BaseColor) : old.color;
            Texture bumps = old.HasProperty(BumpMap) ? old.GetTexture(BumpMap) : null;
            paint.SetTexture(BaseMap, picture);
            paint.SetColor(BaseColor, color);
            if (bumps != null)
            {
                paint.SetTexture(BumpMap, bumps);
                paint.EnableKeyword("_NORMALMAP");
            }

            bool solid = CarMaker.HasWord(name, "opaque");
            if (CarMaker.HasWord(name, "glass", "window", "windows", "windshield", "acrylic"))
            {
                Shine(paint, 0f, 0.95f);
                if (!solid) SeeThrough(paint, new Color(0.02f, 0.03f, 0.035f, 0.55f));
            }
            else if (CarMaker.HasWord(name, "chrome")) Shine(paint, 1f, 0.92f);
            else if (CarMaker.HasWord(name, "steel", "stainlesssteel", "metal", "rim", "rims", "rotor", "alloy")) Shine(paint, 0.85f, 0.7f);
            else if (CarMaker.HasWord(name, "paint", "body", "gloss")) Shine(paint, 0.35f, 0.85f);
            else if (CarMaker.HasWord(name, "headlight", "taillight")) Shine(paint, 0f, 0.6f);
            else Shine(paint, 0f, 0.2f);

            // Badges and number plates are pictures with holes.
            if (!solid && CarMaker.HasWord(name, "alpha") && !CarMaker.HasWord(name, "glass", "window", "acrylic")) CutOut(paint);
            return paint;
        }

        static void Shine(Material paint, float metal, float smooth)
        {
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat("_Smoothness", smooth);
        }

        static void SeeThrough(Material paint, Color tint)
        {
            paint.SetTexture(BaseMap, null);
            paint.SetColor(BaseColor, tint);
            Blend(paint, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, BlendMode.One, BlendMode.OneMinusSrcAlpha);
        }

        static void CutOut(Material paint)
        {
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", 0.4f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.SetOverrideTag("RenderType", "TransparentCutout");
            paint.renderQueue = (int)RenderQueue.AlphaTest;
        }

        // Light adds to what is behind it. The picture of the light is next to the model, but models often forget it.
        static Material Glow(string name, string modelPath)
        {
            var light = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            string kind = CarMaker.HasWord(name, "headlight", "headlights") ? "headlight" : "taillight";
            light.SetTexture(BaseMap, FindGlowPicture(kind, modelPath));
            light.SetColor(BaseColor, kind == "headlight" ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 0.25f, 0.2f, 1f));
            light.SetFloat("_Blend", 2f);
            light.SetFloat("_Cull", (float)CullMode.Off);
            Blend(light, BlendMode.SrcAlpha, BlendMode.One, BlendMode.Zero, BlendMode.One);
            return light;
        }

        static Texture FindGlowPicture(string kind, string modelPath)
        {
            string folder = Path.GetDirectoryName(modelPath);
            if (string.IsNullOrEmpty(folder)) return null;
            foreach (string id in AssetDatabase.FindAssets("t:Texture", new[] { folder.Replace('\\', '/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                string file = Path.GetFileName(path).ToLowerInvariant();
                if (file.Contains(kind) && (file.Contains("additive") || file.Contains("glow"))) return AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
            return null;
        }

        static void Blend(Material material, BlendMode source, BlendMode behind, BlendMode sourceAlpha, BlendMode behindAlpha)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)source);
            material.SetFloat("_DstBlend", (float)behind);
            material.SetFloat("_SrcBlendAlpha", (float)sourceAlpha);
            material.SetFloat("_DstBlendAlpha", (float)behindAlpha);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.SetShaderPassEnabled("DepthOnly", false);
            material.SetShaderPassEnabled("SHADOWCASTER", false);

            // After the track, which is see-through as well.
            material.renderQueue = (int)RenderQueue.Transparent + 20;
        }

        public static Material Shadow() => TrackAssets.LoadOrMake("Materials/CarShadow.mat", () => new Material(Shader.Find("RoomRacer/Soft Shadow")));

        /// <summary>A square of one metre that lies flat.</summary>
        public static Mesh FlatSquare() => TrackAssets.LoadOrMake("Materials/FlatSquare.asset", () =>
        {
            var mesh = new Mesh
            {
                name = "Flat Square",
                vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            return mesh;
        });

        /// <summary>
        /// Shiny things need something to mirror, and a scene without a sky has nothing. This gives it a plain bright
        /// room, unless you already chose something.
        /// </summary>
        public static void LightScene()
        {
            if (RenderSettings.skybox != null || RenderSettings.customReflectionTexture != null) return;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = BrightRoom();
        }

        static Cubemap BrightRoom() => TrackAssets.LoadOrMake("Materials/BrightRoom.cubemap", () =>
        {
            const int Size = 64;
            var room = new Cubemap(Size, TextureFormat.RGBAHalf, true) { name = "Bright Room", filterMode = FilterMode.Trilinear };
            var pixels = new Color[Size * Size];
            for (int face = 0; face < 6; face++)
            {
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        pixels[y * Size + x] = RoomColour(Direction((CubemapFace)face, (x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f));
                room.SetPixels(pixels, (CubemapFace)face);
            }
            room.Apply(true);
            return room;
        });

        static Vector3 Direction(CubemapFace face, float x, float y)
        {
            switch (face)
            {
                case CubemapFace.PositiveX: return new Vector3(1f, -y, -x).normalized;
                case CubemapFace.NegativeX: return new Vector3(-1f, -y, x).normalized;
                case CubemapFace.PositiveY: return new Vector3(x, 1f, y).normalized;
                case CubemapFace.NegativeY: return new Vector3(x, -1f, -y).normalized;
                case CubemapFace.PositiveZ: return new Vector3(x, -y, 1f).normalized;
                default: return new Vector3(-x, -y, -1f).normalized;
            }
        }

        // Dark floor, light walls, and two long lamps on the ceiling.
        static Color RoomColour(Vector3 look)
        {
            float bright = Mathf.Lerp(0.16f, 0.5f, Mathf.InverseLerp(-0.25f, 0.2f, look.y));
            bright = Mathf.Lerp(bright, 0.75f, Mathf.InverseLerp(0.3f, 0.9f, look.y));
            if (look.y > 0.5f && Mathf.Abs(Mathf.Abs(look.x / look.y) - 0.45f) < 0.14f && Mathf.Abs(look.z / look.y) < 0.9f) bright = 3f;
            return new Color(bright * 0.97f, bright * 0.99f, bright, 1f);
        }
    }
}
