using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Makes the simple shapes of the game: tubes of light, rings, crystals and beams.</summary>
    public static class Shapes
    {
        static readonly Color Solid = new Color(1f, 1f, 1f, 1f);
        static readonly Color OnlyLight = new Color(1f, 1f, 1f, 0f);

        /// <summary>A gate over the road: two posts with a round top. It stands on y = 0 and looks along z.</summary>
        public static Mesh Arch(float width, float height, float thickness)
        {
            const int Steps = 14;
            float corner = Mathf.Min(width * 0.5f, height * 0.6f);
            var line = new List<Vector3> { new Vector3(-width * 0.5f, 0f, 0f) };
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i <= Steps; i++)
                {
                    float angle = Mathf.PI * 0.5f * (side < 0 ? i : Steps - i) / Steps;
                    line.Add(new Vector3(side * (width * 0.5f - corner + corner * Mathf.Cos(angle)), height - corner + corner * Mathf.Sin(angle), 0f));
                }
            }
            line.Add(new Vector3(width * 0.5f, 0f, 0f));
            return Tube("Arch", line, false, thickness);
        }

        /// <summary>A ring around z.</summary>
        public static Mesh Ring(float radius, float thickness)
        {
            const int Steps = 48;
            var line = new List<Vector3>();
            for (int i = 0; i < Steps; i++)
            {
                float angle = 2f * Mathf.PI * i / Steps;
                line.Add(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius);
            }
            return Tube("Ring", line, true, thickness);
        }

        /// <summary>A thin solid tube along a line, with a wider shell of light around it. For the Neon shader.</summary>
        public static Mesh Tube(string name, List<Vector3> line, bool closed, float thickness)
        {
            const float Shell = 4.5f;
            var mesh = new Builder();
            AddTube(mesh, line, closed, thickness * 0.5f, 6, Solid);
            AddTube(mesh, line, closed, thickness * 0.5f * Shell, 8, OnlyLight);
            return mesh.ToMesh(name);
        }

        static void AddTube(Builder mesh, List<Vector3> line, bool closed, float radius, int sides, Color color)
        {
            int rings = line.Count + (closed ? 1 : 0);
            int first = mesh.vertices.Count;
            float along = 0f;
            for (int i = 0; i < rings; i++)
            {
                Vector3 here = line[i % line.Count];
                Vector3 before = closed ? line[(i - 1 + line.Count) % line.Count] : line[Mathf.Max(i - 1, 0)];
                Vector3 after = closed ? line[(i + 1) % line.Count] : line[Mathf.Min(i + 1, line.Count - 1)];
                Vector3 ahead = (after - before).normalized;
                Vector3 side = Vector3.forward;
                Vector3 up = Vector3.Cross(ahead, side);
                if (i > 0) along += Vector3.Distance(line[(i - 1) % line.Count], here);
                for (int k = 0; k <= sides; k++)
                {
                    float angle = 2f * Mathf.PI * k / sides;
                    Vector3 out_ = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                    mesh.Add(here + out_ * radius, out_, new Vector2(along, 0f), color);
                }
            }
            for (int i = 0; i < rings - 1; i++)
                for (int k = 0; k < sides; k++) mesh.Quad(first + i * (sides + 1) + k, first + i * (sides + 1) + k + 1, first + (i + 1) * (sides + 1) + k, first + (i + 1) * (sides + 1) + k + 1);
        }

        /// <summary>A spark: a small pointed crystal in a ball of light.</summary>
        public static Mesh Crystal(float size)
        {
            var mesh = new Builder();
            Vector3 top = Vector3.up * size;
            Vector3 bottom = Vector3.down * size;
            const int Sides = 5;
            for (int i = 0; i < Sides; i++)
            {
                Vector3 a = Around(i, Sides) * size * 0.5f;
                Vector3 b = Around(i + 1, Sides) * size * 0.5f;
                mesh.Triangle(top, b, a, Solid);
                mesh.Triangle(bottom, a, b, Solid);
            }
            AddBall(mesh, size * 1.9f, OnlyLight);
            return mesh.ToMesh("Crystal");
        }

        static Vector3 Around(int step, int steps)
        {
            float angle = 2f * Mathf.PI * step / steps;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        static void AddBall(Builder mesh, float radius, Color color)
        {
            const int Rows = 6;
            const int Sides = 10;
            int first = mesh.vertices.Count;
            for (int i = 0; i <= Rows; i++)
            {
                float up = Mathf.PI * i / Rows;
                for (int k = 0; k <= Sides; k++)
                {
                    float around = 2f * Mathf.PI * k / Sides;
                    var out_ = new Vector3(Mathf.Sin(up) * Mathf.Cos(around), Mathf.Cos(up), Mathf.Sin(up) * Mathf.Sin(around));
                    mesh.Add(out_ * radius, out_, Vector2.zero, color);
                }
            }
            for (int i = 0; i < Rows; i++)
                for (int k = 0; k < Sides; k++) mesh.Quad(first + i * (Sides + 1) + k, first + i * (Sides + 1) + k + 1, first + (i + 1) * (Sides + 1) + k, first + (i + 1) * (Sides + 1) + k + 1);
        }

        /// <summary>
        /// A beam of light along +z: one sheet lying down and one standing up. Both fade out to the sides and to the
        /// far end, so there is no edge to see.
        /// </summary>
        public static Mesh Beam(float length, float from, float to, float strength)
        {
            const int Rows = 6;
            const int Columns = 8;
            var mesh = new Builder();
            for (int sheet = 0; sheet < 2; sheet++)
            {
                Vector3 side = sheet == 0 ? Vector3.right : Vector3.up;
                Vector3 normal = sheet == 0 ? Vector3.up : Vector3.right;
                int first = sheet * (Rows + 1) * (Columns + 1);
                for (int i = 0; i <= Rows; i++)
                {
                    float t = (float)i / Rows;
                    for (int k = 0; k <= Columns; k++)
                    {
                        float across = 2f * k / Columns - 1f;
                        float soft = Mathf.Cos(across * Mathf.PI * 0.5f);
                        float bright = strength * (sheet == 0 ? 1f : 0.6f) * (1f - t) * (1f - t) * soft * soft;
                        mesh.Add(side * (across * Mathf.Lerp(from, to, t)) + Vector3.forward * (length * t), normal, Vector2.zero, new Color(1f, 1f, 1f, bright));
                    }
                }
                for (int i = 0; i < Rows; i++)
                    for (int k = 0; k < Columns; k++)
                    {
                        int at = first + i * (Columns + 1) + k;
                        mesh.Quad(at, at + 1, at + Columns + 1, at + Columns + 2);
                    }
            }
            return mesh.ToMesh("Beam");
        }

        /// <summary>A square that looks along z, with its picture the right way up from behind (-z).</summary>
        public static Mesh Square(float size) => Square(size, Solid);

        /// <summary>The same with a colour in the mesh.</summary>
        public static Mesh Square(float size, Color color)
        {
            var mesh = new Builder();
            float half = size * 0.5f;
            mesh.Add(new Vector3(-half, -half, 0f), Vector3.back, new Vector2(0f, 0f), color);
            mesh.Add(new Vector3(half, -half, 0f), Vector3.back, new Vector2(1f, 0f), color);
            mesh.Add(new Vector3(-half, half, 0f), Vector3.back, new Vector2(0f, 1f), color);
            mesh.Add(new Vector3(half, half, 0f), Vector3.back, new Vector2(1f, 1f), color);
            mesh.Quad(0, 1, 2, 3);
            return mesh.ToMesh("Square");
        }

        sealed class Builder
        {
            public readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> triangles = new List<int>();

            public void Add(Vector3 position, Vector3 normal, Vector2 uv, Color color)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(uv);
                colors.Add(color);
            }

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
            {
                int first = vertices.Count;
                Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                Add(a, normal, Vector2.zero, color);
                Add(b, normal, Vector2.zero, color);
                Add(c, normal, Vector2.zero, color);
                triangles.AddRange(new[] { first, first + 1, first + 2 });
            }

            public void Quad(int a, int b, int c, int d) => triangles.AddRange(new[] { a, c, b, b, c, d });

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
