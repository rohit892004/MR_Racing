using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// Gives a car the colour and the number of a player. Glass, tyres and lamps stay as they are. Dispose brings the old look back.
    /// </summary>
    public sealed class PaintJob : IDisposable
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly string[] BodyWords = { "paint", "body", "stainless", "carpaint", "coat" };
        static readonly string[] OtherWords = { "black", "glass", "window", "light", "tire", "tyre", "wheel", "interior" };

        readonly List<(Renderer part, Material[] before)> parts = new List<(Renderer, Material[])>();
        readonly Dictionary<Material, Material> painted = new Dictionary<Material, Material>();
        readonly GameObject car;
        readonly int numberBefore;

        public PaintJob(GameObject car, int seat)
        {
            this.car = car;
            numberBefore = CarNumber.Show(car, seat + 1);
            Color color = CarColors.Of(seat);
            Renderer[] all = car.GetComponentsInChildren<Renderer>(true);
            HashSet<Material> body = FindBody(all);
            foreach (Renderer part in all)
            {
                Material[] before = part.sharedMaterials;
                Material[] after = null;
                for (int i = 0; i < before.Length; i++)
                {
                    if (before[i] == null || !body.Contains(before[i])) continue;
                    if (after == null) after = (Material[])before.Clone();
                    after[i] = Paint(before[i], color);
                }
                if (after == null) continue;
                parts.Add((part, before));
                part.sharedMaterials = after;
            }
        }

        public void Dispose()
        {
            foreach ((Renderer part, Material[] before) in parts)
                if (part != null) part.sharedMaterials = before;
            foreach (Material material in painted.Values) UnityEngine.Object.Destroy(material);
            if (car != null && numberBefore > 0) CarNumber.Show(car, numberBefore);
            parts.Clear();
            painted.Clear();
        }

        Material Paint(Material old, Color color)
        {
            if (painted.TryGetValue(old, out Material known)) return known;
            var paint = new Material(old) { name = old.name + " (painted)" };
            if (paint.HasProperty(BaseColor)) paint.SetColor(BaseColor, new Color(color.r, color.g, color.b, old.GetColor(BaseColor).a));

            // Bare metal only mirrors the room. A colour needs less of that.
            if (paint.HasProperty(Metallic)) paint.SetFloat(Metallic, Mathf.Min(paint.GetFloat(Metallic), 0.25f));
            painted[old] = paint;
            return paint;
        }

        // By name, or else what covers the most of the car.
        static HashSet<Material> FindBody(Renderer[] all)
        {
            var body = new HashSet<Material>();
            var sizes = new Dictionary<Material, long>();
            foreach (Renderer part in all)
            {
                var filter = part.GetComponent<MeshFilter>();
                Mesh mesh = filter != null ? filter.sharedMesh : null;
                Material[] materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null || material.renderQueue >= 3000) continue;
                    string name = material.name.ToLowerInvariant();
                    if (Array.Exists(OtherWords, word => name.Contains(word))) continue;
                    if (Array.Exists(BodyWords, word => name.Contains(word))) body.Add(material);
                    if (mesh == null || i >= mesh.subMeshCount) continue;
                    sizes.TryGetValue(material, out long size);
                    sizes[material] = size + mesh.GetIndexCount(i);
                }
            }
            if (body.Count > 0) return body;
            Material biggest = null;
            foreach (KeyValuePair<Material, long> one in sizes)
                if (biggest == null || one.Value > sizes[biggest]) biggest = one.Key;
            if (biggest != null) body.Add(biggest);
            return body;
        }
    }
}
