using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>Makes the particle systems for the car. After that you can change each one in the Inspector.</summary>
    static class EffectMaker
    {
        public static void AddParticles(CarEffects effects, GameLook look)
        {
            var white = new Color(0.86f, 0.88f, 0.93f);
            Add(effects, "smoke", "Tyre Smoke", look.smoke, 220, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f);
                main.startColor = new Color(white.r, white.g, white.b, 0.3f);
                main.gravityModifier = -0.015f;
            }, Grow(1f, 3f), Fade(white, white, 0.12f));

            var floor = new Color(0.68f, 0.64f, 0.58f);
            Add(effects, "dust", "Dust", look.smoke, 120, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.035f);
                main.startColor = new Color(floor.r, floor.g, floor.b, 0.28f);
            }, Grow(1f, 2.4f), Fade(floor, floor, 0.1f));

            Add(effects, "flame", "Boost Flame", look.glow, 90, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.09f, 0.2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
                main.startColor = Color.white;
            }, Grow(1f, 0.15f), Fade(look.light, look.warm, 0f));

            ParticleSystem hits = Add(effects, "hits", "Hit Sparks", look.star, 60, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.026f);
                main.startColor = look.warm;
                main.gravityModifier = 0.35f;
            }, Grow(1f, 0f), Fade(Color.white, look.warm, 0f));
            Shape(hits, ParticleSystemShapeType.Cone, 0.006f, 55f);

            ParticleSystem catches = Add(effects, "catches", "Catch Burst", look.star, 160, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.8f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.045f);
                main.startColor = look.good;
                main.gravityModifier = 0.08f;
            }, Grow(1f, 0f), Fade(Color.white, Color.white, 0f));
            Shape(catches, ParticleSystemShapeType.Sphere, 0.012f, 0f);

            ParticleSystem confetti = Add(effects, "confetti", "Confetti", look.beam, 400, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 2f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.014f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
                main.startColor = AnyOf(look.good, look.warm, look.rival, look.light);
                main.gravityModifier = 0.16f;
            }, Grow(1f, 0.6f), Fade(Color.white, Color.white, 0f));
            Shape(confetti, ParticleSystemShapeType.Cone, 0.04f, 32f);
            ParticleSystem.RotationOverLifetimeModule spin = confetti.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            ParticleSystem.LimitVelocityOverLifetimeModule air = confetti.limitVelocityOverLifetime;
            air.enabled = true;
            air.limit = 0.35f;
            air.dampen = 0.08f;

            ParticleSystem arrival = Add(effects, "arrival", "Arrival", look.star, 120, main =>
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.7f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.04f);
                main.startColor = AnyOf(look.good, look.light, look.portal);
            }, Grow(1f, 0f), Fade(Color.white, Color.white, 0f));
            Shape(arrival, ParticleSystemShapeType.Cone, 0.11f, 6f);
        }

        // Every system waits. Car Effects says when particles appear, and where.
        static ParticleSystem Add(CarEffects effects, string slot, string name, Material material, int most, Action<ParticleSystem.MainModule> set, AnimationCurve size, Gradient color)
        {
            var thing = new GameObject(name, typeof(ParticleSystem));
            thing.transform.SetParent(effects.transform, false);
            var system = thing.GetComponent<ParticleSystem>();
            ParticleSystem.MainModule main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = most;
            main.startSpeed = 0f;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
            set(main);

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule grow = system.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, size);
            ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
            fade.enabled = true;
            fade.color = color;

            // The last one gives every puff of smoke its own shape.
            var view = thing.GetComponent<ParticleSystemRenderer>();
            view.sharedMaterial = material;
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX,
            });
            TrackAssets.Fill(effects, slot, system);
            return system;
        }

        static void Shape(ParticleSystem system, ParticleSystemShapeType type, float radius, float angle)
        {
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = true;
            shape.shapeType = type;
            shape.radius = radius;
            shape.angle = angle;
        }

        static AnimationCurve Grow(float from, float to) => AnimationCurve.EaseInOut(0f, from, 1f, to);

        // Appears within the first part of its life, then fades out.
        static Gradient Fade(Color from, Color to, float appear)
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(appear > 0f ? 0f : 1f, 0f), new GradientAlphaKey(1f, Mathf.Max(appear, 0.01f)), new GradientAlphaKey(0f, 1f) });
            return gradient;
        }

        static ParticleSystem.MinMaxGradient AnyOf(params Color[] colors)
        {
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / keys.Length);
            var gradient = new Gradient { mode = GradientMode.Fixed };
            gradient.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return new ParticleSystem.MinMaxGradient(gradient) { mode = ParticleSystemGradientMode.RandomColor };
        }
    }
}
