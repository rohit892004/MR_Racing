using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    public enum SignAlign { Left, Middle, Right }

    /// <summary>
    /// One sign in the room: panels, bars and text in a single mesh. Clear it, add things from back to front, then
    /// call Apply. Sizes are in metres, from the middle of the sign.
    /// </summary>
    /// <remarks>
    /// In a text, [A] is an icon (see SignFont) and a letter in pointed brackets changes the colour from there on,
    /// like &lt;good&gt;. The names are in the list below.
    /// </remarks>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Sign : MonoBehaviour
    {
        const float LineHeight = 1.12f;

        static readonly int Visible = Shader.PropertyToID("_Visible");

        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> spots = new List<Vector4>();
        readonly List<Vector4> boxes = new List<Vector4>();
        readonly List<Vector4> borders = new List<Vector4>();
        readonly List<int> triangles = new List<int>();

        GameLook look;
        SignFont font;
        Mesh mesh;
        MeshRenderer view;
        MaterialPropertyBlock block;

        public void SetUp(GameLook gameLook)
        {
            look = gameLook;
            font = look.letters;
            mesh = new Mesh { name = "Sign" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            view = GetComponent<MeshRenderer>();
            view.sharedMaterial = font.material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            block = new MaterialPropertyBlock();
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
        }

        /// <summary>0 is gone, 1 is there.</summary>
        public void Fade(float visible)
        {
            view.enabled = visible > 0.01f;
            block.SetFloat(Visible, visible);
            view.SetPropertyBlock(block);
        }

        public void Clear()
        {
            vertices.Clear();
            colors.Clear();
            spots.Clear();
            boxes.Clear();
            borders.Clear();
            triangles.Clear();
        }

        public void Apply()
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, spots);
            mesh.SetUVs(1, boxes);
            mesh.SetUVs(2, borders);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }

        public void Panel(Rect area, float radius, Color fill, Color border = default, float borderWidth = 0f) =>
            AddBox(area, radius, fill, border, borderWidth, 2f);

        /// <summary>A bar that is filled from the left, 0 to 1.</summary>
        public void Bar(Rect area, float filled, Color full, Color empty) =>
            AddBox(area, area.height * 0.5f, full, empty, 0f, Mathf.Clamp(filled, 0f, 0.9999f));

        void AddBox(Rect area, float radius, Color fill, Color border, float borderWidth, float filled)
        {
            // A little bigger, so the soft edge fits.
            const float Extra = 0.002f;
            Vector2 half = area.size * 0.5f;
            Vector2 outer = half + Vector2.one * Extra;
            var box = new Vector4(half.x, half.y, borderWidth, filled);
            for (int i = 0; i < 4; i++)
            {
                var spot = new Vector2(i % 2 == 0 ? -outer.x : outer.x, i < 2 ? -outer.y : outer.y);
                Add(area.center + spot, fill, new Vector4(spot.x, spot.y, Mathf.Min(radius, half.x, half.y), 1f), box, border);
            }
            CloseQuad();
        }

        /// <summary>
        /// Writes text. The spot is the top of the first line's capitals. Returns where the next line would start.
        /// Pass a width to break long lines, and a number of letters to write only the first ones.
        /// </summary>
        public float Text(string text, Vector2 spot, float size, Color color, SignAlign align = SignAlign.Left, float width = float.PositiveInfinity, int letters = int.MaxValue)
        {
            text = SignFont.WithIcons(text);
            float y = spot.y - font.capitals * size;
            Color ink = color;
            int start = 0;
            while (start < text.Length)
            {
                int end = FindLineEnd(text, start, width / size, out int next, out float length);
                float x = align == SignAlign.Left ? spot.x : align == SignAlign.Middle ? spot.x - length * size * 0.5f : spot.x - length * size;
                for (int i = start; i < end; i++)
                {
                    if (TrySkipTag(text, ref i, color, ref ink)) continue;
                    if (letters-- <= 0) return y;
                    if (!font.TryGet(text[i], out SignFont.Glyph glyph)) continue;
                    if (glyph.w > 0) AddLetter(glyph, new Vector2(x, y), size, ink);
                    x += glyph.advance * size;
                }
                start = next;
                y -= LineHeight * size;
            }
            return y + font.capitals * size;
        }

        /// <summary>How wide a text is, without line breaks (metres).</summary>
        public float WidthOf(string text, float size)
        {
            FindLineEnd(SignFont.WithIcons(text), 0, float.PositiveInfinity, out _, out float length);
            return length * size;
        }

        /// <summary>How many lines a text takes at this width.</summary>
        public int LinesIn(string text, float size, float width)
        {
            text = SignFont.WithIcons(text);
            int lines = 0;
            for (int start = 0; start < text.Length; lines++) FindLineEnd(text, start, width / size, out start, out _);
            return lines;
        }

        // Finds how much fits on a line. Lines break at spaces.
        int FindLineEnd(string text, int start, float width, out int next, out float length)
        {
            float x = 0f;
            int lastSpace = -1;
            float lengthAtSpace = 0f;
            Color unused = default;
            for (int i = start; i < text.Length; i++)
            {
                if (TrySkipTag(text, ref i, unused, ref unused)) continue;
                if (text[i] == '\n')
                {
                    next = i + 1;
                    length = x;
                    return i;
                }
                if (text[i] == ' ')
                {
                    lastSpace = i;
                    lengthAtSpace = x;
                }
                if (font.TryGet(text[i], out SignFont.Glyph glyph)) x += glyph.advance;
                if (x <= width || lastSpace < 0) continue;
                next = lastSpace + 1;
                length = lengthAtSpace;
                return lastSpace;
            }
            next = text.Length;
            length = x;
            return text.Length;
        }

        bool TrySkipTag(string text, ref int i, Color normal, ref Color ink)
        {
            if (text[i] != '<') return false;
            int end = text.IndexOf('>', i);
            if (end < 0) return false;
            switch (text.Substring(i + 1, end - i - 1))
            {
                case "good": ink = look.good; break;
                case "warm": ink = look.warm; break;
                case "rival": ink = look.rival; break;
                case "danger": ink = look.danger; break;
                case "": ink = normal; break;
                default: return false;
            }
            i = end;
            return true;
        }

        void AddLetter(SignFont.Glyph glyph, Vector2 baseline, float size, Color color)
        {
            float metres = size / font.em;
            Vector2 topLeft = baseline + new Vector2(glyph.left, glyph.top) * size;
            for (int i = 0; i < 4; i++)
            {
                float right = i % 2;
                float up = i / 2;
                var spot = topLeft + new Vector2(right * glyph.w, (up - 1f) * glyph.h) * metres;
                var picture = new Vector4((glyph.x + right * glyph.w) / font.width, 1f - (glyph.y + (1f - up) * glyph.h) / font.height, 0f, 0f);
                Add(spot, color, picture, Vector4.zero, Color.clear);
            }
            CloseQuad();
        }

        void Add(Vector2 position, Color color, Vector4 spot, Vector4 box, Color border)
        {
            vertices.Add(position);
            colors.Add(GameLook.ForMesh(color));
            spots.Add(spot);
            boxes.Add(box);
            borders.Add(GameLook.ForMesh(border));
        }

        void CloseQuad()
        {
            int first = vertices.Count - 4;
            triangles.Add(first);
            triangles.Add(first + 2);
            triangles.Add(first + 1);
            triangles.Add(first + 1);
            triangles.Add(first + 2);
            triangles.Add(first + 3);
        }
    }
}
