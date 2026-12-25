using UnityEngine;
using UnityEngine.Rendering;

namespace RoomRacer
{
    /// <summary>A thin beam of light from the hand or the controller to the card, while the player points at it.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    [AddComponentMenu("Room Racer/Menu Beam")]
    public sealed class MenuBeam : MonoBehaviour
    {
        // It starts a bit in front of the hand, so it doesn't come out of a finger (metres).
        const float StartsAfter = 0.04f;
        const float Width = 0.0045f;

        static readonly int Strength = Shader.PropertyToID("_Strength");

        MenuButtons buttons;
        Card card;
        LineRenderer line;
        Material paint;
        float strength;

        /// <summary>The game makes it by itself. There is nothing to set.</summary>
        public static MenuBeam Add(GameObject game, GameLook look, MenuButtons buttons, Card card)
        {
            var thing = new GameObject("Menu Beam", typeof(LineRenderer));
            thing.transform.SetParent(game.transform, false);
            var beam = thing.AddComponent<MenuBeam>();
            beam.buttons = buttons;
            beam.card = card;
            beam.paint = new Material(look.beam);
            beam.line = thing.GetComponent<LineRenderer>();
            beam.line.sharedMaterial = beam.paint;
            beam.line.useWorldSpace = true;
            beam.line.positionCount = 2;
            beam.line.widthMultiplier = Width;
            beam.line.shadowCastingMode = ShadowCastingMode.Off;
            beam.line.receiveShadows = false;
            beam.line.startColor = new Color(look.light.r, look.light.g, look.light.b, 0.1f);
            beam.line.endColor = new Color(look.warm.r, look.warm.g, look.warm.b, 0.9f);
            beam.line.enabled = false;
            return beam;
        }

        void OnDestroy() => Destroy(paint);

        void LateUpdate()
        {
            bool points = card.IsPointedAt && buttons.Ray.HasValue;
            strength = Mathf.MoveTowards(strength, points ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            line.enabled = points && strength > 0f;
            if (!line.enabled) return;
            Ray ray = buttons.Ray.Value;
            line.SetPosition(0, ray.origin + ray.direction * StartsAfter);
            line.SetPosition(1, card.Pointer);
            paint.SetFloat(Strength, strength);
        }
    }
}
