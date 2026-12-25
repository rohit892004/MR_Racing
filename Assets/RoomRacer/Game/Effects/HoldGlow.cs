using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>
    /// Shows that the car can be picked up: a ring of light around it, and a bow of light from the hand that points at
    /// it. While it is in the hand, the ring lies where the car will land.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    [AddComponentMenu("Room Racer/Hold Glow")]
    public sealed class HoldGlow : MonoBehaviour
    {
        const float Radius = 0.29f;
        const float Width = 0.07f;
        const float AboveRoad = 0.012f;
        const int BowSteps = 24;
        const float BowWidth = 0.007f;
        const float Pulse = 1.3f;

        static readonly int Strength = Shader.PropertyToID("_Strength");

        GameLook look;
        CarOnTrack racer;
        CarInHand hand;
        Transform ring;
        Renderer ringView;
        Material ringMaterial;
        LineRenderer bow;
        Material bowMaterial;
        float ringNow;
        float bowNow;
        Vector3 bowFrom;

        /// <summary>The game makes it by itself. There is nothing to set.</summary>
        public static HoldGlow Add(GameObject game, GameLook look, CarOnTrack racer, CarInHand hand)
        {
            var thing = new GameObject("Hold Glow");
            thing.transform.SetParent(game.transform, false);
            var glow = thing.AddComponent<HoldGlow>();
            glow.look = look;
            glow.racer = racer;
            glow.hand = hand;
            glow.MakeRing();
            glow.MakeBow();
            return glow;
        }

        void OnDestroy()
        {
            Destroy(ringMaterial);
            Destroy(bowMaterial);
        }

        void LateUpdate()
        {
            float time = Time.deltaTime;
            bool isThere = hand.Car.gameObject.activeInHierarchy;
            bool isPointedAt = hand.PointedFrom.HasValue && isThere && !hand.IsBusy;
            float wanted = 0f;
            if (isThere && hand.IsBusy) wanted = 0.9f;
            else if (isPointedAt) wanted = 1.2f;
            else if (isThere && hand.Invites) wanted = 0.55f + 0.35f * Mathf.Sin(Time.time * Pulse * 2f * Mathf.PI);
            ringNow = Mathf.Lerp(ringNow, wanted, 1f - Mathf.Exp(-10f * time));
            bowNow = Mathf.MoveTowards(bowNow, isPointedAt ? 1f : 0f, time * 7f);
            PlaceRing();
            PlaceBow();
        }

        void PlaceRing()
        {
            ringView.enabled = ringNow > 0.01f && racer.Path.Length > 0f;
            if (!ringView.enabled) return;
            Transform car = hand.Car.transform;
            Pose spot = hand.IsBusy ? racer.AboveHome(AboveRoad) : new Pose(car.position + car.up * AboveRoad, car.rotation);

            // It draws in a little while somebody holds the car, like a target.
            float size = hand.IsBusy ? 0.92f + 0.08f * Mathf.Sin(Time.time * Pulse * 2f * Mathf.PI) : 1f;
            ring.SetPositionAndRotation(spot.position, spot.rotation);
            ring.localScale = new Vector3(size, 1f, size);
            ringMaterial.SetFloat(Strength, ringNow);
        }

        void PlaceBow()
        {
            bow.enabled = bowNow > 0f;
            if (!bow.enabled) return;
            if (hand.PointedFrom.HasValue) bowFrom = hand.PointedFrom.Value;
            Vector3 to = hand.Car.transform.position + Vector3.up * (hand.Car.Size.y * 0.5f);
            Vector3 over = Vector3.Lerp(bowFrom, to, 0.5f) + Vector3.up * (0.12f * Vector3.Distance(bowFrom, to));
            for (int i = 0; i < BowSteps; i++)
            {
                float t = (float)i / (BowSteps - 1);
                bow.SetPosition(i, Vector3.Lerp(Vector3.Lerp(bowFrom, over, t), Vector3.Lerp(over, to, t), t));
            }
            bowMaterial.SetFloat(Strength, bowNow);
        }

        void MakeRing()
        {
            const int Steps = 48;
            Color color = GameLook.ForMesh(look.good);
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (int i = 0; i <= Steps; i++)
            {
                float angle = 2f * Mathf.PI * i / Steps;
                var out_ = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                for (int row = 0; row < 4; row++)
                {
                    // Sharp on the inside, soft on the outside.
                    float reach = row == 0 ? 0f : row == 1 ? 0.12f : row == 2 ? 0.3f : 1f;
                    color.a = row == 0 || row == 3 ? 0f : row == 1 ? 1f : 0.5f;
                    vertices.Add(out_ * (Radius + Width * reach));
                    colors.Add(color);
                }
            }
            for (int i = 0; i < Steps; i++)
                for (int row = 0; row < 3; row++)
                {
                    int a = i * 4 + row;
                    triangles.AddRange(new[] { a, a + 1, a + 4, a + 4, a + 1, a + 5 });
                }
            var mesh = new Mesh { name = "Hold Ring" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);

            var thing = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring = thing.transform;
            ring.SetParent(transform, false);
            thing.GetComponent<MeshFilter>().sharedMesh = mesh;
            ringMaterial = new Material(look.beam);
            ringView = thing.GetComponent<MeshRenderer>();
            ringView.sharedMaterial = ringMaterial;
            ringView.shadowCastingMode = ShadowCastingMode.Off;
            ringView.enabled = false;
        }

        void MakeBow()
        {
            var thing = new GameObject("Bow", typeof(LineRenderer));
            thing.transform.SetParent(transform, false);
            bowMaterial = new Material(look.beam);
            bow = thing.GetComponent<LineRenderer>();
            bow.sharedMaterial = bowMaterial;
            bow.useWorldSpace = true;
            bow.positionCount = BowSteps;
            bow.widthMultiplier = BowWidth;
            bow.widthCurve = new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.7f, 1f), new Keyframe(1f, 0.6f));
            bow.shadowCastingMode = ShadowCastingMode.Off;
            bow.receiveShadows = false;
            bow.numCapVertices = 2;
            var colors = new Gradient();
            colors.SetKeys(
                new[] { new GradientColorKey(look.light, 0f), new GradientColorKey(look.good, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.7f, 0.25f), new GradientAlphaKey(0.9f, 1f) });
            bow.colorGradient = colors;
            bow.enabled = false;
        }
    }
}
