using System;
using System.Collections.Generic;
using UnityEngine;
using Tier = BON.Editor.WeaponForge.Tier;
using WeaponType = BON.Editor.WeaponForge.WeaponType;

namespace BON.Editor
{
    /// <summary>
    /// Shape recipes for every weapon type x tier. Weapon space matches the existing hand-held prefabs:
    /// +Y runs from the grip toward the tip/head, the hand sits at the origin, +X is the leading (cutting) edge in the
    /// swing animations, and shields face +Z with the handle bar along X at the origin.
    /// </summary>
    internal static class ForgeDesigns
    {
        private const int P = ForgeMeshKit.Primary, F = ForgeMeshKit.Fitting, G = ForgeMeshKit.Grip, H = ForgeMeshKit.Haft, A = ForgeMeshKit.Accent;
        private static readonly Matrix4x4 I = Matrix4x4.identity;

        public static void Build(ForgeMeshKit k, Tier tier, WeaponType type, System.Random rng)
        {
            switch (type)
            {
                case WeaponType.Shortsword: Sword(k, tier, rng, 0.56f, 0.036f, 0.13f, false); break;
                case WeaponType.Sword: Sword(k, tier, rng, 0.88f, 0.033f, 0.15f, false); break;
                case WeaponType.Greatsword: Sword(k, tier, rng, 1.28f, 0.042f, 0.34f, true); break;
                case WeaponType.Axe: Axe(k, tier, rng, false); break;
                case WeaponType.Greataxe: Axe(k, tier, rng, true); break;
                case WeaponType.Mace: Mace(k, tier, rng, false); break;
                case WeaponType.GreatMace: Mace(k, tier, rng, true); break;
                case WeaponType.Shield: Shield(k, tier, rng); break;
                default: throw new ArgumentOutOfRangeException(nameof(type), type, null);
            }
        }

        // =================================================================== swords

        private static void Sword(ForgeMeshKit k, Tier tier, System.Random rng, float bladeLen, float hw, float gripLen, bool two)
        {
            float gripBottom = -gripLen * (two ? 0.68f : 0.55f);
            float gripTop = gripBottom + gripLen;
            float gripR = two ? 0.0165f : 0.015f;
            Wrap(k, tier == Tier.Stone ? F : G, gripBottom, gripTop, gripR, two ? 0.017f : 0.013f, 8);
            if (tier >= Tier.Bronze)
            {
                Ring(k, F, gripTop - 0.004f, gripR * 1.3f, 0.008f, 12);
                Ring(k, F, gripBottom + 0.004f, gripR * 1.3f, 0.008f, 12);
            }
            float guardTop = Guard(k, tier, rng, gripTop, hw * (two ? 4f : 2.9f));
            Blade(k, tier, rng, guardTop - 0.006f, bladeLen, hw, two);
            Pommel(k, tier, rng, gripBottom, two ? 1.2f : 1f);
        }

        private static float Guard(ForgeMeshKit k, Tier tier, System.Random rng, float y, float span)
        {
            switch (tier)
            {
                case Tier.Wood:
                    k.Box(F, new Vector3(0f, y + 0.0175f, 0f), new Vector3(span * 1.5f, 0.035f, 0.045f));
                    return y + 0.035f;

                case Tier.Stone:
                    k.Box(H, new Vector3(0f, y + 0.012f, 0f), new Vector3(span * 1.6f, 0.024f, 0.03f));
                    k.Box(F, new Vector3(0f, y + 0.012f, 0f), new Vector3(0.012f, 0.06f, 0.036f), Quaternion.Euler(0f, 0f, 40f));
                    k.Box(F, new Vector3(0f, y + 0.012f, 0f), new Vector3(0.012f, 0.06f, 0.036f), Quaternion.Euler(0f, 0f, -40f));
                    return y + 0.024f;

                case Tier.Bronze:
                {
                    List<Vector2> outline = ForgeMeshKit.StripOutline(
                        t => V(Mathf.Lerp(-span, span, t), y + 0.012f + 0.03f * Sq(2f * t - 1f)),
                        t => 0.004f + 0.009f * (1f - Mathf.Abs(2f * t - 1f)), 14);
                    k.ExtrudeBevel(F, outline, p => 0.011f, 0.006f, 0.003f, I);
                    return y + 0.02f;
                }

                case Tier.Iron:
                {
                    List<Vector2> outline = new List<Vector2>
                    {
                        V(-span, y + 0.006f), V(span, y + 0.006f), V(span + 0.008f, y + 0.013f),
                        V(span, y + 0.02f), V(-span, y + 0.02f), V(-span - 0.008f, y + 0.013f),
                    };
                    k.ExtrudeBevel(F, outline, p => 0.012f, 0.008f, 0.003f, I);
                    k.Box(F, new Vector3(0f, y + 0.013f, 0f), new Vector3(0.034f, 0.028f, 0.028f));
                    return y + 0.026f;
                }

                case Tier.Steel:
                {
                    List<Vector2> outline = ForgeMeshKit.StripOutline(
                        t => { float u = 2f * t - 1f; return V(span * u, y + 0.012f + 0.024f * Mathf.Pow(Mathf.Abs(u), 3f)); },
                        t => 0.0055f + 0.004f * (1f - Mathf.Abs(2f * t - 1f)), 18);
                    k.ExtrudeBevel(F, outline, p => 0.01f, 0.006f, 0.0025f, I);
                    List<Vector2> diamond = new List<Vector2> { V(0f, y - 0.012f), V(0.022f, y + 0.012f), V(0f, y + 0.038f), V(-0.022f, y + 0.012f) };
                    k.ExtrudeBevel(F, diamond, p => 0.013f, 0.008f, 0.004f, I);
                    k.Sphere(F, new Vector3(span, y + 0.036f, 0f), 0.008f, 8);
                    k.Sphere(F, new Vector3(-span, y + 0.036f, 0f), 0.008f, 8);
                    k.Sphere(A, new Vector3(0f, y + 0.012f, 0.0135f), 0.006f, 8);
                    k.Sphere(A, new Vector3(0f, y + 0.012f, -0.0135f), 0.006f, 8);
                    return y + 0.022f;
                }

                default: // Elvish — swept crescent wings with a gem on each face
                {
                    float s = span * 1.05f;
                    List<Vector2> outline = ForgeMeshKit.StripOutline(
                        t => { float u = 2f * t - 1f; return V(s * u, y + 0.01f + 0.075f * Mathf.Pow(Mathf.Abs(u), 2.2f)); },
                        t => 0.0015f + 0.011f * Mathf.Pow(1f - Mathf.Abs(2f * t - 1f), 0.7f), 22);
                    k.ExtrudeBevel(F, outline, p => 0.008f, 0.003f, 0.003f, I);
                    Vector3 gemSize = new Vector3(0.008f, 0.01f, 0.005f);
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, y + 0.016f, 0.008f), Quaternion.identity, gemSize), rng, 0f, 0);
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, y + 0.016f, -0.008f), Quaternion.identity, gemSize), rng, 0f, 0);
                    return y + 0.02f;
                }
            }
        }

        private static void Blade(ForgeMeshKit k, Tier tier, System.Random rng, float y0, float len, float hw, bool two)
        {
            float[] ws, wv;
            Vector4 z; // cross-section half-thickness at |x|/w = 0, 0.2, 0.5, 1 (centre, inner, mid, edge)
            int n;
            float fullerEnd = 0f, fullerDepth = 0f, curve = 0f, jitter = 0f;
            switch (tier)
            {
                case Tier.Wood: // blunt training blade with a rounded tip
                    ws = new[] { 0f, 0.85f, 0.93f, 0.98f, 1f }; wv = new[] { 1f, 1f, 0.85f, 0.5f, 0f };
                    z = new Vector4(0.012f, 0.012f, 0.011f, 0.007f); n = 14; break;
                case Tier.Stone: // knapped flint, chunky and irregular
                    ws = new[] { 0f, 0.3f, 0.6f, 0.85f, 1f }; wv = new[] { 0.85f, 1f, 1.05f, 0.7f, 0f };
                    z = new Vector4(0.013f, 0.011f, 0.008f, 0.003f); n = 8; jitter = 0.16f; break;
                case Tier.Bronze: // leaf blade with a raised midrib
                    ws = new[] { 0f, 0.3f, 0.62f, 0.82f, 0.94f, 1f }; wv = new[] { 0.78f, 0.82f, 1.12f, 0.95f, 0.5f, 0f };
                    z = new Vector4(0.009f, 0.0065f, 0.0045f, 0.0012f); n = 14; break;
                case Tier.Iron: // plain, slightly tapering lenticular blade
                    ws = new[] { 0f, 0.75f, 0.9f, 1f }; wv = new[] { 1f, 0.88f, 0.6f, 0f };
                    z = new Vector4(0.0062f, 0.0058f, 0.0045f, 0.0012f); n = 10; break;
                case Tier.Steel: // refined, fullered, acute point
                    ws = new[] { 0f, 0.7f, 0.88f, 1f }; wv = new[] { 1f, 0.82f, 0.55f, 0f };
                    z = new Vector4(0.006f, 0.006f, 0.0048f, 0.001f); n = 12; fullerEnd = 0.6f; fullerDepth = 0.0025f; break;
                default: // Elvish — slender, gently curved, thin fuller
                    ws = new[] { 0f, 0.35f, 0.72f, 0.9f, 1f }; wv = new[] { 0.72f, 0.78f, 0.86f, 0.6f, 0f };
                    z = new Vector4(0.005f, 0.005f, 0.0036f, 0.0008f); n = 16; fullerEnd = 0.65f; fullerDepth = 0.0013f; curve = 0.085f; break;
            }

            float ts = two ? 1.25f : 1f;
            List<Vector3[]> rings = new List<Vector3[]>();
            for (int i = 0; i < n; i++)
            {
                float s = (float)i / n;
                float y = y0 + s * len;
                float w = hw * Interp(ws, wv, s);
                float wr = w * (1f + Jit(rng, jitter)), wl = w * (1f + Jit(rng, jitter));
                float c = -curve * len * s * s; // curving toward -X keeps the +X (leading) edge convex
                float th = ts * Mathf.Lerp(1f, 0.6f, s) * (1f + Jit(rng, jitter * 0.75f));
                float zc = (z.x - fullerDepth * Mathf.Clamp01((fullerEnd - s) / 0.08f)) * th;
                float zi = z.y * th, zm = z.z * th, ze = z.w * th;
                rings.Add(new[]
                {
                    new Vector3(c + wr, y, ze), new Vector3(c + 0.5f * wr, y, zm), new Vector3(c + 0.2f * wr, y, zi), new Vector3(c, y, zc),
                    new Vector3(c - 0.2f * wl, y, zi), new Vector3(c - 0.5f * wl, y, zm), new Vector3(c - wl, y, ze),
                    new Vector3(c - wl, y, -ze), new Vector3(c - 0.5f * wl, y, -zm), new Vector3(c - 0.2f * wl, y, -zi), new Vector3(c, y, -zc),
                    new Vector3(c + 0.2f * wr, y, -zi), new Vector3(c + 0.5f * wr, y, -zm), new Vector3(c + wr, y, -ze),
                });
            }
            k.Loft(P, rings, new Vector3(-curve * len, y0 + len, 0f), I);
        }

        private static void Pommel(ForgeMeshKit k, Tier tier, System.Random rng, float y, float s)
        {
            switch (tier)
            {
                case Tier.Wood:
                    k.Lathe(F, new[] { V(0f, y - 0.04f * s), V(0.016f * s, y - 0.038f * s), V(0.024f * s, y - 0.024f * s), V(0.02f * s, y - 0.008f * s), V(0.012f * s, y), V(0f, y) }, 12, I, true);
                    break;
                case Tier.Stone:
                    k.Rock(P, Matrix4x4.TRS(new Vector3(0f, y - 0.022f * s, 0f), RandRot(rng), new Vector3(0.028f, 0.026f, 0.026f) * s), rng, 0.18f, 0);
                    Ring(k, F, y - 0.004f, 0.019f * s, 0.012f, 8);
                    break;
                case Tier.Bronze:
                    k.Lathe(F, new[] { V(0f, y - 0.03f * s), V(0.02f * s, y - 0.03f * s), V(0.03f * s, y - 0.022f * s), V(0.03f * s, y - 0.016f * s), V(0.012f * s, y - 0.004f * s), V(0.01f * s, y), V(0f, y) }, 14, I, true);
                    break;
                case Tier.Iron: // wheel pommel
                    Ring(k, F, y - 0.004f, 0.012f * s, 0.008f, 10);
                    k.Lathe(F, new[] { V(0f, -0.012f), V(0.026f, -0.012f), V(0.032f, -0.005f), V(0.032f, 0.005f), V(0.026f, 0.012f), V(0f, 0.012f) }, 14,
                        Matrix4x4.TRS(new Vector3(0f, y - 0.034f * s, 0f), Quaternion.FromToRotation(Vector3.up, Vector3.forward), Vector3.one * s), false);
                    break;
                case Tier.Steel: // faceted scent-stopper
                    k.Lathe(F, new[] { V(0f, y - 0.05f * s), V(0.016f * s, y - 0.046f * s), V(0.026f * s, y - 0.03f * s), V(0.024f * s, y - 0.016f * s), V(0.012f * s, y - 0.004f * s), V(0.012f * s, y), V(0f, y) }, 8, I, false, 22.5f);
                    k.Sphere(A, new Vector3(0f, y - 0.05f * s, 0f), 0.007f * s, 8);
                    break;
                default: // Elvish teardrop + gem
                    k.Lathe(F, new[] { V(0f, y - 0.085f * s), V(0.006f * s, y - 0.082f * s), V(0.016f * s, y - 0.065f * s), V(0.02f * s, y - 0.045f * s), V(0.014f * s, y - 0.02f * s), V(0.009f * s, y - 0.006f * s), V(0.011f * s, y), V(0f, y) }, 12, I, true);
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, y - 0.09f * s, 0f), Quaternion.identity, new Vector3(0.009f, 0.013f, 0.009f) * s), rng, 0f, 0);
                    break;
            }
        }

        // =================================================================== axes

        private static void Axe(ForgeMeshKit k, Tier tier, System.Random rng, bool two)
        {
            float s = two ? 1.45f : 1f;
            float bottom = two ? -0.46f : -0.2f, top = two ? 1.1f : 0.6f;
            float r = two ? 0.019f : 0.016f;
            float headY = top - 0.085f * s;
            Haft(k, H, bottom, top, r);
            if (tier != Tier.Wood) Wrap(k, tier == Tier.Stone ? F : G, two ? -0.3f : -0.12f, two ? 0.12f : 0.1f, r * 1.08f, 0.016f, 8);
            if (tier >= Tier.Bronze) ButtCap(k, F, bottom, r);
            Matrix4x4 hm = Matrix4x4.TRS(new Vector3(0f, headY, 0f), Quaternion.identity, Vector3.one * s);

            List<Vector2> outline;
            float eye = 0.02f, cheek = 0.005f, edge = 0.0012f, bevel = 0.012f;
            switch (tier)
            {
                case Tier.Wood:
                    outline = new List<Vector2> { V(-0.035f, -0.04f), V(0.03f, -0.035f), V(0.11f, -0.06f), V(0.135f, -0.03f), V(0.14f, 0f), V(0.135f, 0.03f), V(0.11f, 0.06f), V(0.03f, 0.035f), V(-0.035f, 0.04f) };
                    eye = 0.022f; cheek = 0.014f; edge = 0.008f; bevel = 0.006f;
                    break;
                case Tier.Stone:
                    outline = new List<Vector2> { V(-0.04f, -0.035f), V(0.02f, -0.04f), V(0.08f, -0.055f), V(0.125f, -0.045f), V(0.145f, -0.015f), V(0.148f, 0.015f), V(0.13f, 0.045f), V(0.085f, 0.055f), V(0.02f, 0.042f), V(-0.04f, 0.035f) };
                    for (int i = 0; i < outline.Count; i++) outline[i] += V(Jit(rng, 0.006f), Jit(rng, 0.006f));
                    eye = 0.024f; cheek = 0.01f; edge = 0.003f; bevel = 0.01f;
                    break;
                case Tier.Bronze: // socketed crescent
                    outline = new List<Vector2> { V(0.015f, -0.022f), V(0.06f, -0.03f), V(0.1f, -0.06f), V(0.125f, -0.095f), V(0.145f, -0.1f), V(0.16f, -0.06f), V(0.168f, 0f), V(0.16f, 0.06f), V(0.145f, 0.1f), V(0.125f, 0.095f), V(0.1f, 0.06f), V(0.06f, 0.03f), V(0.015f, 0.022f) };
                    break;
                case Tier.Iron: // bearded
                    outline = new List<Vector2> { V(-0.03f, -0.032f), V(0.035f, -0.034f), V(0.085f, -0.055f), V(0.115f, -0.1f), V(0.135f, -0.115f), V(0.155f, -0.075f), V(0.162f, -0.02f), V(0.155f, 0.03f), V(0.14f, 0.055f), V(0.09f, 0.036f), V(0.035f, 0.04f), V(-0.03f, 0.035f) };
                    break;
                case Tier.Steel: // bearded with a back spike
                    outline = new List<Vector2> { V(-0.115f, -0.004f), V(-0.03f, -0.026f), V(-0.03f, -0.036f), V(0.035f, -0.036f), V(0.08f, -0.065f), V(0.11f, -0.12f), V(0.13f, -0.135f), V(0.15f, -0.1f), V(0.165f, -0.05f), V(0.168f, 0f), V(0.158f, 0.05f), V(0.135f, 0.075f), V(0.08f, 0.042f), V(0.035f, 0.04f), V(-0.03f, 0.036f), V(-0.03f, 0.026f), V(-0.115f, 0.004f) };
                    break;
                default: // Elvish — long sweeping beard, upper horn, hooked back curl
                    outline = new List<Vector2> { V(-0.02f, -0.03f), V(0.03f, -0.026f), V(0.06f, -0.055f), V(0.085f, -0.11f), V(0.1f, -0.16f), V(0.12f, -0.175f), V(0.145f, -0.14f), V(0.162f, -0.09f), V(0.17f, -0.03f), V(0.168f, 0.03f), V(0.155f, 0.08f), V(0.14f, 0.12f), V(0.125f, 0.135f), V(0.1f, 0.1f), V(0.065f, 0.05f), V(0.03f, 0.024f), V(-0.02f, 0.03f), V(-0.065f, 0.015f), V(-0.09f, 0.03f), V(-0.06f, -0.01f) };
                    cheek = 0.004f;
                    break;
            }

            bool doubleBit = two && (tier == Tier.Bronze || tier == Tier.Steel || tier == Tier.Elvish);
            if (doubleBit) outline = outline.FindAll(p => p.x >= -0.035f);

            float eyeHalf = eye, cheekHalf = cheek;
            Func<Vector2, float> core = p => p.x >= 0.02f
                ? Mathf.Lerp(eyeHalf, cheekHalf, Mathf.Clamp01((p.x - 0.02f) / 0.1f))
                : p.x >= -0.035f ? eyeHalf : Mathf.Lerp(eyeHalf, 0.004f, Mathf.Clamp01((-0.035f - p.x) / 0.08f));
            k.ExtrudeBevel(P, outline, core, edge, bevel, hm);
            if (doubleBit)
            {
                List<Vector2> mirrored = outline.ConvertAll(p => V(-p.x, p.y));
                k.ExtrudeBevel(P, mirrored, p => core(V(-p.x, p.y)) * 0.9f, edge, bevel, hm);
            }

            Vector2[] socket = { V(0f, -0.045f), V(0.024f, -0.045f), V(0.027f, -0.03f), V(0.027f, 0.03f), V(0.024f, 0.045f), V(0f, 0.045f) };
            switch (tier)
            {
                case Tier.Wood:
                    Ring(k, A, headY - 0.06f * s, r * 1.25f, 0.01f, 10);
                    break;
                case Tier.Stone:
                    Vector3 c = new Vector3(0f, headY, 0f);
                    k.Box(F, c, new Vector3(0.012f, 0.12f, 0.055f) * s, Quaternion.Euler(0f, 0f, 35f));
                    k.Box(F, c, new Vector3(0.012f, 0.12f, 0.055f) * s, Quaternion.Euler(0f, 0f, -35f));
                    Ring(k, F, headY - 0.055f * s, r * 1.25f, 0.016f, 8);
                    Ring(k, F, headY + 0.055f * s, r * 1.25f, 0.016f, 8);
                    break;
                case Tier.Steel:
                    k.Lathe(P, socket, 12, hm, false);
                    k.Box(F, new Vector3(0f, headY - 0.1f * s, r + 0.002f), new Vector3(0.012f, 0.11f * s, 0.004f));
                    k.Box(F, new Vector3(0f, headY - 0.1f * s, -r - 0.002f), new Vector3(0.012f, 0.11f * s, 0.004f));
                    break;
                case Tier.Elvish:
                    k.Lathe(F, socket, 12, hm, false);
                    Vector3 gem = new Vector3(0.008f, 0.011f, 0.004f) * s;
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, headY, 0.028f * s), Quaternion.identity, gem), rng, 0f, 0);
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, headY, -0.028f * s), Quaternion.identity, gem), rng, 0f, 0);
                    break;
                default:
                    k.Lathe(P, socket, 12, hm, false);
                    break;
            }
        }

        // =================================================================== maces

        private static void Mace(ForgeMeshKit k, Tier tier, System.Random rng, bool two)
        {
            float s = two ? 1.55f : 1f;
            float bottom = two ? -0.5f : -0.2f;
            float headY = two ? 0.98f : 0.47f;
            float r = two ? 0.02f : 0.016f;
            float wrap0 = two ? -0.3f : -0.12f, wrap1 = two ? 0.12f : 0.1f;
            Vector3 hc = new Vector3(0f, headY, 0f);
            Matrix4x4 hm = Matrix4x4.TRS(hc, Quaternion.identity, Vector3.one * s);

            switch (tier)
            {
                case Tier.Wood: // carved club with iron studs
                {
                    float hr = 0.045f * s;
                    k.Lathe(P, new[]
                    {
                        V(0f, bottom), V(r * 1.3f, bottom), V(r * 1.3f, bottom), V(r * 1.35f, bottom + 0.015f), V(r, bottom + 0.04f),
                        V(r * 1.05f, 0.1f), V(r * 1.7f, headY - 0.14f * s), V(hr, headY - 0.02f * s), V(hr * 0.95f, headY + 0.04f * s),
                        V(hr * 0.65f, headY + 0.07f * s), V(0f, headY + 0.08f * s),
                    }, 12, I, true);
                    Wrap(k, G, wrap0, wrap1, r * 1.12f, 0.014f, 8);
                    for (int ring = 0; ring < 2; ring++)
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i * 60f + ring * 30f) * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        float y = headY + (ring == 0 ? -0.02f : 0.03f) * s;
                        float rr = ring == 0 ? hr : hr * 0.97f;
                        k.Spike(A, Matrix4x4.TRS(new Vector3(0f, y, 0f) + dir * rr * 0.97f, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.007f, 0.012f, 0.007f) * s), 5);
                    }
                    break;
                }

                case Tier.Stone: // lashed rock head (maul-shaped when two-handed)
                    Haft(k, H, bottom, headY + 0.03f * s, r);
                    Wrap(k, F, wrap0, wrap1, r * 1.08f, 0.016f, 8);
                    if (two)
                        k.Rock(P, Matrix4x4.TRS(hc + new Vector3(0f, 0.01f * s, 0f), Quaternion.Euler(Jit(rng, 8f), Jit(rng, 12f), Jit(rng, 8f)), new Vector3(0.11f, 0.065f, 0.07f) * s), rng, 0.14f, 1);
                    else
                        k.Rock(P, Matrix4x4.TRS(hc + new Vector3(0f, 0.01f, 0f), RandRot(rng), new Vector3(0.058f, 0.052f, 0.055f)), rng, 0.16f, 1);
                    Ring(k, F, headY - 0.055f * s, r * 1.3f, 0.02f * s, 8);
                    Ring(k, F, headY - 0.085f * s, r * 1.25f, 0.012f * s, 8);
                    k.Box(F, new Vector3(0f, headY - 0.03f * s, r + 0.002f), new Vector3(0.014f, 0.08f * s, 0.004f));
                    k.Box(F, new Vector3(0f, headY - 0.03f * s, -r - 0.002f), new Vector3(0.014f, 0.08f * s, 0.004f));
                    break;

                case Tier.Bronze: // knobbed ball on a socket
                    Haft(k, H, bottom, headY, r);
                    Wrap(k, G, wrap0, wrap1, r * 1.08f, 0.014f, 8);
                    Ring(k, F, wrap1 + 0.006f, r * 1.3f, 0.01f, 10);
                    Ring(k, F, wrap0 - 0.006f, r * 1.3f, 0.01f, 10);
                    ButtCap(k, F, bottom, r);
                    k.Lathe(P, new[] { V(0f, -0.075f), V(0.022f, -0.075f), V(0.026f, -0.06f), V(0.02f, -0.04f), V(0f, -0.04f) }, 12, hm, true);
                    k.Sphere(P, Matrix4x4.TRS(hc, Quaternion.identity, Vector3.one * 0.045f * s), 14, true);
                    for (int ring = -1; ring <= 1; ring += 2)
                    for (int i = 0; i < 5; i++)
                    {
                        float lat = ring * 25f * Mathf.Deg2Rad, lon = (i * 72f + (ring > 0 ? 36f : 0f)) * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                        k.Sphere(P, hc + dir * 0.045f * s, 0.014f * s, 8);
                    }
                    k.Sphere(P, hc + Vector3.up * 0.045f * s, 0.014f * s, 8);
                    break;

                case Tier.Iron: // six-flanged
                    Haft(k, F, bottom, headY + 0.07f * s, r);
                    Wrap(k, G, wrap0, wrap1, r * 1.1f, 0.014f, 8);
                    ButtCap(k, F, bottom, r);
                    FlangedHead(k, P, hm, 6, new List<Vector2> { V(0f, -0.065f), V(0.028f, -0.06f), V(0.056f, -0.022f), V(0.06f, 0.018f), V(0.036f, 0.058f), V(0f, 0.068f) });
                    Ring(k, F, headY - 0.08f * s, r * 1.35f, 0.012f * s, 12);
                    break;

                case Tier.Steel:
                    Haft(k, F, bottom, headY + 0.07f * s, r);
                    Wrap(k, G, wrap0, wrap1, r * 1.1f, 0.012f, 8);
                    ButtCap(k, F, bottom, r);
                    Ring(k, F, wrap1 + 0.006f, r * 1.3f, 0.01f, 10);
                    if (two)
                    {
                        // Morning star: spiked ball
                        k.Sphere(P, Matrix4x4.TRS(hc, Quaternion.identity, Vector3.one * 0.06f * s), 14, true);
                        const int count = 18;
                        for (int i = 0; i < count; i++)
                        {
                            float y = 1f - (i + 0.5f) * 2f / count;
                            if (y < -0.7f) continue; // leave room for the haft
                            float rad = Mathf.Sqrt(1f - y * y), phi = i * 2.39996f;
                            Vector3 dir = new Vector3(Mathf.Cos(phi) * rad, y, Mathf.Sin(phi) * rad);
                            k.Spike(P, Matrix4x4.TRS(hc + dir * 0.052f * s, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.013f, 0.05f, 0.013f) * s), 6);
                        }
                        Ring(k, F, headY - 0.06f * s, r * 1.4f, 0.02f * s, 12);
                    }
                    else
                    {
                        FlangedHead(k, P, hm, 8, new List<Vector2> { V(0f, -0.07f), V(0.025f, -0.064f), V(0.062f, -0.012f), V(0.07f, 0.012f), V(0.05f, 0.034f), V(0.036f, 0.07f), V(0f, 0.078f) });
                        k.Spike(P, Matrix4x4.TRS(hc + Vector3.up * 0.075f * s, Quaternion.identity, new Vector3(0.012f, 0.04f, 0.012f) * s), 8);
                        Ring(k, F, headY - 0.085f * s, r * 1.4f, 0.014f * s, 12);
                    }
                    break;

                default: // Elvish — swept leaf flanges and a gem finial
                    Haft(k, H, bottom, headY + 0.05f * s, r);
                    Wrap(k, G, wrap0, wrap1, r * 1.08f, 0.014f, 8);
                    Ring(k, F, wrap1 + 0.006f, r * 1.3f, 0.01f, 12);
                    Ring(k, F, wrap0 - 0.006f, r * 1.3f, 0.01f, 12);
                    Ring(k, F, (wrap1 + headY) * 0.5f, r * 1.25f, 0.008f, 12);
                    ButtCap(k, F, bottom, r);
                    k.Lathe(F, new[] { V(0f, -0.08f), V(0.018f, -0.08f), V(0.016f, -0.05f), V(0.016f, 0.05f), V(0.01f, 0.065f), V(0f, 0.065f) }, 12, hm, true);
                    List<Vector2> leaf = new List<Vector2> { V(0f, -0.06f), V(0.02f, -0.055f), V(0.045f, -0.025f), V(0.058f, 0.015f), V(0.062f, 0.05f), V(0.072f, 0.09f), V(0.045f, 0.062f), V(0.025f, 0.048f), V(0f, 0.05f) };
                    for (int i = 0; i < 5; i++)
                        k.ExtrudeBevel(P, leaf, p => 0.005f, 0.0012f, 0.004f, hm * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 72f, 0f)));
                    k.Rock(A, Matrix4x4.TRS(hc + Vector3.up * 0.075f * s, Quaternion.identity, new Vector3(0.013f, 0.022f, 0.013f) * s), rng, 0f, 0);
                    break;
            }
        }

        private static void FlangedHead(ForgeMeshKit k, int slot, Matrix4x4 hm, int count, List<Vector2> flange)
        {
            k.Lathe(slot, new[] { V(0f, -0.07f), V(0.02f, -0.07f), V(0.022f, -0.06f), V(0.022f, 0.06f), V(0.016f, 0.075f), V(0f, 0.08f) }, 12, hm, false);
            for (int i = 0; i < count; i++)
                k.ExtrudeBevel(slot, flange, p => 0.0055f, 0.0018f, 0.003f, hm * Matrix4x4.Rotate(Quaternion.Euler(0f, i * 360f / count, 0f)));
        }

        // =================================================================== shields

        private static void Shield(ForgeMeshKit k, Tier tier, System.Random rng)
        {
            float back;
            switch (tier)
            {
                case Tier.Wood: // plain round plank shield
                {
                    const float R = 0.31f;
                    Func<float, float, float> fz = (x, y) => 0.09f + 0.012f * (1f - (x * x + y * y) / (R * R));
                    k.Plate(P, y => Circle(R, y), -R, R, 14, 14, fz, 0.024f, I);
                    Boss(k, F, fz(0f, 0f) - 0.004f, 0.065f, 0.04f, 16);
                    float bz = fz(0f, 0.12f) - 0.024f - 0.01f;
                    k.Box(F, new Vector3(0f, 0.12f, bz), new Vector3(0.46f, 0.04f, 0.02f));
                    k.Box(F, new Vector3(0f, -0.12f, bz), new Vector3(0.46f, 0.04f, 0.02f));
                    back = fz(0f, 0f) - 0.024f;
                    Handle(k, G, F, back);
                    break;
                }

                case Tier.Stone: // rough-hewn slab
                {
                    const float R = 0.28f;
                    float[] jitter = new float[11];
                    for (int i = 0; i < jitter.Length; i++) jitter[i] = Jit(rng, 0.08f);
                    float[] stops = new float[jitter.Length];
                    for (int i = 0; i < stops.Length; i++) stops[i] = (float)i / (stops.Length - 1);
                    float seed = (float)rng.NextDouble() * 100f;
                    Func<float, float, float> fz = (x, y) => 0.1f + 0.012f * (1f - (x * x + y * y) / (R * R)) + 0.008f * (Mathf.PerlinNoise(x * 18f + seed, y * 18f + seed) - 0.5f);
                    k.Plate(P, y => 0.93f * Circle(R, y) * (1f + Interp(stops, jitter, (y + R) / (2f * R))), -R, R, 10, 10, fz, 0.045f, I);
                    back = fz(0f, 0f) - 0.045f;
                    Handle(k, G, H, back);
                    break;
                }

                case Tier.Bronze: // domed hoplon with a riveted rim
                {
                    const float R = 0.33f, Rf = R - 0.028f;
                    k.Plate(F, y => Circle(R, y), -R, R, 16, 16, (x, y) => 0.092f, 0.014f, I);
                    Func<float, float, float> fz = (x, y) => 0.098f + 0.055f * Mathf.Max(0f, 1f - (x * x + y * y) / (Rf * Rf));
                    k.Plate(P, y => Circle(Rf, y), -Rf, Rf, 16, 16, fz, 0.03f, I);
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI * 2f / 14f;
                        k.Sphere(F, new Vector3(Mathf.Cos(a) * (R - 0.014f), Mathf.Sin(a) * (R - 0.014f), 0.092f), 0.006f, 6);
                    }
                    Boss(k, A, fz(0f, 0f) - 0.003f, 0.04f, 0.015f, 14);
                    back = 0.092f - 0.014f;
                    Handle(k, G, F, back);
                    break;
                }

                case Tier.Iron: // planked round shield, iron rim and boss
                {
                    const float R = 0.32f;
                    Func<float, float, float> fz = (x, y) => 0.09f + 0.006f * (1f - (x * x + y * y) / (R * R));
                    k.Plate(H, y => Circle(R, y), -R, R, 16, 16, fz, 0.022f, I);
                    k.Lathe(F, new[] { V(R - 0.012f, -0.014f), V(R + 0.005f, -0.014f), V(R + 0.005f, 0.014f), V(R - 0.012f, 0.014f), V(R - 0.012f, -0.014f) }, 32,
                        Matrix4x4.TRS(new Vector3(0f, 0f, 0.079f), Quaternion.FromToRotation(Vector3.up, Vector3.forward), Vector3.one), false);
                    Boss(k, P, fz(0f, 0f) - 0.004f, 0.08f, 0.05f, 18);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI * 2f / 12f;
                        Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (R - 0.03f);
                        k.Sphere(F, new Vector3(p.x, p.y, fz(p.x, p.y)), 0.006f, 6);
                    }
                    back = fz(0f, 0f) - 0.022f;
                    Handle(k, G, F, back);
                    break;
                }

                case Tier.Steel: // heater with a brass cross
                {
                    Func<float, float> hw = y => y >= 0.06f ? 0.29f : 0.29f * Mathf.Sqrt(Mathf.Max(0f, 1f - Sq((0.06f - y) / 0.48f)));
                    Func<float, float, float> fz = (x, y) => 0.06f + 0.04f * (1f - Sq(x / 0.3f));
                    k.Plate(F, hw, -0.42f, 0.36f, 16, 12, fz, 0.016f, I);
                    k.Plate(P, y => hw(y) - 0.022f, -0.385f, 0.338f, 16, 12, (x, y) => fz(x, y) + 0.006f, 0.02f, I);
                    k.Plate(A, y => 0.014f, -0.3f, 0.3f, 8, 2, (x, y) => fz(x, y) + 0.011f, 0.008f, I);
                    k.Plate(A, y => 0.2f, 0.12f, 0.15f, 2, 10, (x, y) => fz(x, y) + 0.011f, 0.008f, I);
                    back = fz(0f, 0f) - 0.016f;
                    Handle(k, G, F, back);
                    break;
                }

                default: // Elvish almond kite with a gold ridge and a central gem
                {
                    const float yMin = -0.46f, yMax = 0.4f;
                    Func<float, float> hw = y => 0.25f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Clamp01((y - yMin) / (yMax - yMin)), 0.85f))), 0.7f);
                    Func<float, float, float> fz = (x, y) => 0.06f + 0.04f * (1f - Sq(x / 0.25f)) + 0.008f * (1f - Sq((y + 0.03f) / 0.43f));
                    k.Plate(F, hw, yMin, yMax, 18, 12, fz, 0.016f, I);
                    k.Plate(P, y => hw(y) - 0.02f, yMin + 0.03f, yMax - 0.03f, 18, 12, (x, y) => fz(x, y) + 0.006f, 0.02f, I);
                    const float rMin = yMin + 0.06f, rMax = yMax - 0.06f;
                    k.Plate(F, y => 0.012f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((y - rMin) / (rMax - rMin))), rMin, rMax, 14, 2, (x, y) => fz(x, y) + 0.011f, 0.008f, I);
                    Boss(k, F, fz(0f, 0f) + 0.008f, 0.034f, 0.01f, 16);
                    k.Rock(A, Matrix4x4.TRS(new Vector3(0f, 0f, fz(0f, 0f) + 0.02f), Quaternion.identity, new Vector3(0.024f, 0.034f, 0.012f)), rng, 0f, 1);
                    back = fz(0f, 0f) - 0.016f;
                    Handle(k, G, F, back);
                    break;
                }
            }
        }

        private static void Boss(ForgeMeshKit k, int slot, float z, float radius, float height, int segments)
        {
            k.Lathe(slot, new[]
            {
                V(0f, 0f), V(radius, 0f), V(radius, 0f), V(radius * 0.95f, height * 0.25f), V(radius * 0.75f, height * 0.7f), V(radius * 0.4f, height * 0.95f), V(0f, height),
            }, segments, Matrix4x4.TRS(new Vector3(0f, 0f, z), Quaternion.FromToRotation(Vector3.up, Vector3.forward), Vector3.one), true);
        }

        /// <summary>Horizontal grip bar at the origin plus two posts reaching back to the board.</summary>
        private static void Handle(ForgeMeshKit k, int gripSlot, int postSlot, float backZ)
        {
            k.Box(gripSlot, Vector3.zero, new Vector3(0.13f, 0.03f, 0.024f));
            float z0 = -0.012f, z1 = backZ + 0.004f;
            for (int sx = -1; sx <= 1; sx += 2)
                k.Box(postSlot, new Vector3(sx * 0.075f, 0f, (z0 + z1) * 0.5f), new Vector3(0.022f, 0.032f, z1 - z0));
        }

        // =================================================================== shared parts

        private static void Haft(ForgeMeshKit k, int slot, float bottom, float top, float r)
        {
            k.Lathe(slot, new[]
            {
                V(0f, bottom), V(r * 1.25f, bottom), V(r * 1.25f, bottom), V(r * 1.3f, bottom + 0.02f), V(r * 0.95f, bottom + 0.06f),
                V(r, (bottom + top) * 0.5f), V(r * 1.05f, top - 0.03f), V(r * 0.9f, top), V(r * 0.9f, top), V(0f, top),
            }, 10, I, true);
        }

        private static void ButtCap(ForgeMeshKit k, int slot, float bottom, float r)
        {
            k.Lathe(slot, new[] { V(0f, bottom - 0.012f), V(r * 1.2f, bottom - 0.01f), V(r * 1.4f, bottom + 0.01f), V(r * 1.25f, bottom + 0.025f), V(0f, bottom + 0.025f) }, 10, I, false);
        }

        /// <summary>Ridged leather/cord wrap.</summary>
        private static void Wrap(ForgeMeshKit k, int slot, float y0, float y1, float r, float spacing, int segments)
        {
            int bands = Mathf.Max(3, Mathf.RoundToInt((y1 - y0) / spacing));
            List<Vector2> profile = new List<Vector2> { V(0f, y0), V(r, y0) };
            for (int i = 0; i < bands; i++)
            {
                float a = Mathf.Lerp(y0, y1, (float)i / bands), b = Mathf.Lerp(y0, y1, (float)(i + 1) / bands);
                profile.Add(V(r * 1.1f, (a + b) * 0.5f));
                profile.Add(V(r, b));
            }
            profile.Add(V(0f, y1));
            k.Lathe(slot, profile, segments, I, false, 22.5f);
        }

        private static void Ring(ForgeMeshKit k, int slot, float y, float r, float h, int segments)
        {
            k.Lathe(slot, new[] { V(0f, y - h * 0.5f), V(r, y - h * 0.5f), V(r, y + h * 0.5f), V(0f, y + h * 0.5f) }, segments, I, false);
        }

        // =================================================================== math

        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private static float Sq(float x) => x * x;
        private static float Circle(float r, float y) => Mathf.Sqrt(Mathf.Max(0f, r * r - y * y));

        private static float Jit(System.Random rng, float amount) =>
            amount <= 0f ? 0f : ((float)rng.NextDouble() * 2f - 1f) * amount;

        private static Quaternion RandRot(System.Random rng) =>
            Quaternion.Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);

        private static float Interp(float[] xs, float[] ys, float x)
        {
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
                if (x <= xs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / (xs[i] - xs[i - 1]));
            return ys[ys.Length - 1];
        }
    }
}
