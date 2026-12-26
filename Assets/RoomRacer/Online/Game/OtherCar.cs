using UnityEngine;

namespace RoomRacer.Online
{
    /// <summary>
    /// Another player's car on this road, with a name over it. It drives through the player's own car. While they are in the
    /// same spot it turns into a ghost, so it is clear which one is which.
    /// </summary>
    sealed class OtherCar
    {
        const float AppearTime = 0.35f;
        const float AboveCar = 0.2f;

        // Closer than this it is a ghost, and farther than this it is solid again (metres).
        const float GhostWithin = 0.19f;
        const float SolidBeyond = 0.27f;
        const float MostSteering = 28f;

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int Visible = Shader.PropertyToID("_Visible");
        static readonly int Tear = Shader.PropertyToID("_Tear");

        readonly CarCopy solid;
        readonly CarCopy ghost;
        readonly PaintJob paint;
        readonly Material ghostPaint;
        readonly NameTag tag;
        readonly TrailRenderer flame;
        readonly Transform home;
        float size;
        bool isGhost;

        public OtherCar(CarCopy model, GameLook look, int seat)
        {
            Color color = CarColors.Of(seat);
            home = new GameObject($"Player {seat + 1}").transform;
            solid = new CarCopy(model, home);
            paint = new PaintJob(solid.Transform.gameObject, seat);
            ghostPaint = new Material(look.hologram);
            ghostPaint.SetColor(BaseColor, color);
            ghostPaint.SetFloat(Visible, 0.8f);
            ghostPaint.SetFloat(Tear, 0f);
            ghost = new CarCopy(model, home, ghostPaint);
            CarNumber.Show(ghost.Transform.gameObject, seat + 1);
            ghost.Show(false);
            tag = new NameTag(home, look, color);

            flame = new GameObject("Boost", typeof(TrailRenderer)).GetComponent<TrailRenderer>();
            flame.transform.SetParent(home, false);
            flame.sharedMaterial = look.beam;
            flame.time = 0.28f;
            flame.widthMultiplier = 0.085f;
            flame.minVertexDistance = 0.015f;
            flame.startColor = new Color(color.r, color.g, color.b, 0.7f);
            flame.endColor = new Color(color.r, color.g, color.b, 0f);
            flame.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            flame.emitting = false;
        }

        public Vector3 Position { get; private set; }

        /// <summary>It is on the road, or was just now.</summary>
        public bool IsShown => size > 0f;

        /// <summary>One frame with news. Own is where the player's own car is.</summary>
        public void Show(in CarReport car, Pose pose, string name, Vector3 own, Vector3 eyes, float time)
        {
            bool isNew = size <= 0f;
            size = Mathf.MoveTowards(size, 1f, time / AppearTime);
            Position = pose.position;
            float apart = Vector3.Distance(own, pose.position);
            isGhost = apart < (isGhost ? SolidBeyond : GhostWithin);
            CarCopy now = isGhost ? ghost : solid;
            (isGhost ? solid : ghost).Show(false);
            now.Show(true);

            // Out of nothing, with a small bounce.
            float grown = 1f + 2f * Mathf.Pow(size - 1f, 3f) + Mathf.Pow(size - 1f, 2f);
            now.Transform.localScale = Vector3.one * Mathf.Max(grown, 0.01f);
            now.MoveTo(pose.position, pose.rotation, car.speed * time);
            now.Steer(car.steer * MostSteering);
            flame.transform.position = pose.position - pose.rotation * Vector3.forward * 0.2f + pose.rotation * Vector3.up * 0.05f;
            if (isNew) flame.Clear();
            flame.emitting = car.Has(CarFlags.Boosts) && !isNew;
            tag.Write(name);
            tag.Place(pose.position + Vector3.up * AboveCar, eyes, size);
        }

        /// <summary>One frame without news. It shrinks away.</summary>
        public void Hide(float time)
        {
            if (size <= 0f) return;
            size = Mathf.MoveTowards(size, 0f, time / AppearTime);
            flame.emitting = false;
            CarCopy now = isGhost ? ghost : solid;
            now.Transform.localScale = Vector3.one * Mathf.Max(size, 0.01f);
            now.Show(size > 0f);
            tag.Place(Position + Vector3.up * AboveCar, Camera.main.transform.position, size);
        }

        public void Remove()
        {
            paint.Dispose();
            Object.Destroy(ghostPaint);
            if (home != null) Object.Destroy(home.gameObject);
        }
    }
}
