using System;
using System.Collections.Generic;
using UnityEngine;

namespace BON.Editor
{
    /// <summary>
    /// Small procedural mesh builder used by <see cref="WeaponForge"/>.
    /// Every primitive takes an "outward" hint so triangle winding is always correct for Unity
    /// (clockwise front faces), regardless of how the source points were ordered.
    /// </summary>
    internal sealed class ForgeMeshKit
    {
        public const int Primary = 0, Fitting = 1, Grip = 2, Haft = 3, Accent = 4, SlotCount = 5;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int>[] _triangles = new List<int>[SlotCount];

        /// <summary>Texture repeats per metre for box-projected UVs.</summary>
        public float UvScale = 3f;

        public ForgeMeshKit()
        {
            for (int i = 0; i < SlotCount; i++) _triangles[i] = new List<int>();
        }

        public int TriangleCount
        {
            get { int n = 0; foreach (List<int> t in _triangles) n += t.Count / 3; return n; }
        }

        public bool HasSlot(int slot) => _triangles[slot].Count > 0;

        /// <summary>Moves every vertex built so far (used to re-centre shields on their face).</summary>
        public void Translate(Vector3 offset)
        {
            for (int i = 0; i < _vertices.Count; i++) _vertices[i] += offset;
        }

        // ------------------------------------------------------------------ core

        private static Vector2 BoxUv(Vector3 p, Vector3 n, float scale)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return new Vector2(p.z, p.y) * scale;
            if (az >= ay) return new Vector2(p.x, p.y) * scale;
            return new Vector2(p.x, p.z) * scale;
        }

        /// <summary>Flat-shaded triangle; winding is flipped if needed so the normal agrees with <paramref name="outward"/>.</summary>
        public void Tri(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, outward) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            n.Normalize();
            int i = _vertices.Count;
            _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
            _normals.Add(n); _normals.Add(n); _normals.Add(n);
            _uvs.Add(BoxUv(a, n, UvScale)); _uvs.Add(BoxUv(b, n, UvScale)); _uvs.Add(BoxUv(c, n, UvScale));
            _triangles[slot].Add(i); _triangles[slot].Add(i + 1); _triangles[slot].Add(i + 2);
        }

        public void Quad(int slot, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(slot, a, b, c, outward);
            Tri(slot, a, c, d, outward);
        }

        private int AddVertex(Vector3 p, Vector3 n, Vector2 uv)
        {
            _vertices.Add(p); _normals.Add(n); _uvs.Add(uv);
            return _vertices.Count - 1;
        }

        private void AddSmoothTri(int slot, int a, int b, int c)
        {
            Vector3 pa = _vertices[a], pb = _vertices[b], pc = _vertices[c];
            Vector3 n = Vector3.Cross(pb - pa, pc - pa);
            if (n.sqrMagnitude < 1e-16f) return;
            Vector3 avg = _normals[a] + _normals[b] + _normals[c];
            if (Vector3.Dot(n, avg) < 0f) { int t = b; b = c; c = t; }
            _triangles[slot].Add(a); _triangles[slot].Add(b); _triangles[slot].Add(c);
        }

        // ------------------------------------------------------------------ primitives

        /// <summary>Axis-aligned unit cube (centre 0, size 1) transformed by <paramref name="m"/>.</summary>
        public void Box(int slot, Matrix4x4 m)
        {
            Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x, y, z));
            Vector3 D(float x, float y, float z) => m.MultiplyVector(new Vector3(x, y, z));
            const float h = 0.5f;
            Quad(slot, P(h, -h, -h), P(h, h, -h), P(h, h, h), P(h, -h, h), D(1, 0, 0));
            Quad(slot, P(-h, -h, -h), P(-h, h, -h), P(-h, h, h), P(-h, -h, h), D(-1, 0, 0));
            Quad(slot, P(-h, h, -h), P(h, h, -h), P(h, h, h), P(-h, h, h), D(0, 1, 0));
            Quad(slot, P(-h, -h, -h), P(h, -h, -h), P(h, -h, h), P(-h, -h, h), D(0, -1, 0));
            Quad(slot, P(-h, -h, h), P(h, -h, h), P(h, h, h), P(-h, h, h), D(0, 0, 1));
            Quad(slot, P(-h, -h, -h), P(h, -h, -h), P(h, h, -h), P(-h, h, -h), D(0, 0, -1));
        }

        public void Box(int slot, Vector3 center, Vector3 size, Quaternion rotation)
        {
            Box(slot, Matrix4x4.TRS(center, rotation, size));
        }

        public void Box(int slot, Vector3 center, Vector3 size)
        {
            Box(slot, Matrix4x4.TRS(center, Quaternion.identity, size));
        }

        /// <summary>
        /// Surface of revolution around local +Y. Profile = (radius, y) listed from the bottom pole upward to the
        /// top pole. Repeating a point creates a hard crease when <paramref name="smooth"/> is true.
        /// </summary>
        public void Lathe(int slot, IList<Vector2> profile, int segments, Matrix4x4 m, bool smooth, float phaseDeg = 0f)
        {
            int count = profile.Count;
            float[] arc = new float[count];
            for (int i = 1; i < count; i++) arc[i] = arc[i - 1] + Vector2.Distance(profile[i], profile[i - 1]);
            float phase = phaseDeg * Mathf.Deg2Rad;
            Matrix4x4 normalMatrix = m.inverse.transpose;

            Vector2 ProfileNormal(int i)
            {
                bool dupPrev = i > 0 && (profile[i] - profile[i - 1]).sqrMagnitude < 1e-12f;
                bool dupNext = i < count - 1 && (profile[i + 1] - profile[i]).sqrMagnitude < 1e-12f;
                // A duplicated point marks a crease: use a one-sided difference so each side keeps its own normal.
                Vector2 prev = i > 0 && !dupPrev ? profile[i - 1] : profile[i];
                Vector2 next = i < count - 1 && !dupNext ? profile[i + 1] : profile[i];
                Vector2 t = next - prev;
                if (t.sqrMagnitude < 1e-12f) t = new Vector2(0f, 1f);
                Vector2 n = new Vector2(t.y, -t.x);
                return n.normalized;
            }

            Vector3 Point(int i, float angle) =>
                m.MultiplyPoint3x4(new Vector3(profile[i].x * Mathf.Cos(angle), profile[i].y, profile[i].x * Mathf.Sin(angle)));

            if (smooth)
            {
                int[,] index = new int[count, segments + 1];
                for (int i = 0; i < count; i++)
                {
                    Vector2 pn = ProfileNormal(i);
                    for (int s = 0; s <= segments; s++)
                    {
                        float a = phase + s * Mathf.PI * 2f / segments;
                        Vector3 n = normalMatrix.MultiplyVector(new Vector3(pn.x * Mathf.Cos(a), pn.y, pn.x * Mathf.Sin(a))).normalized;
                        Vector2 uv = new Vector2((float)s / segments * 2f, arc[i] * UvScale);
                        index[i, s] = AddVertex(Point(i, a), n, uv);
                    }
                }
                for (int i = 0; i < count - 1; i++)
                {
                    if ((profile[i + 1] - profile[i]).sqrMagnitude < 1e-12f) continue;
                    for (int s = 0; s < segments; s++)
                    {
                        AddSmoothTri(slot, index[i, s], index[i + 1, s], index[i + 1, s + 1]);
                        AddSmoothTri(slot, index[i, s], index[i + 1, s + 1], index[i, s + 1]);
                    }
                }
                return;
            }

            for (int i = 0; i < count - 1; i++)
            {
                if ((profile[i + 1] - profile[i]).sqrMagnitude < 1e-12f) continue;
                Vector2 t = profile[i + 1] - profile[i];
                Vector2 pn = new Vector2(t.y, -t.x).normalized;
                for (int s = 0; s < segments; s++)
                {
                    float a0 = phase + s * Mathf.PI * 2f / segments;
                    float a1 = phase + (s + 1) * Mathf.PI * 2f / segments;
                    float am = (a0 + a1) * 0.5f;
                    Vector3 hint = normalMatrix.MultiplyVector(new Vector3(pn.x * Mathf.Cos(am), pn.y, pn.x * Mathf.Sin(am)));
                    Quad(slot, Point(i, a0), Point(i + 1, a0), Point(i + 1, a1), Point(i, a1), hint);
                }
            }
        }

        /// <summary>Closed loft along +Y. Each ring is a closed loop in the (x, z) plane at its own y. Ends are capped
        /// (fan to ring centroid), or collapsed to <paramref name="tip"/> when provided.</summary>
        public void Loft(int slot, IList<Vector3[]> rings, Vector3? tip, Matrix4x4 m)
        {
            Vector3 T(Vector3 p) => m.MultiplyPoint3x4(p);
            Vector3 Centroid(Vector3[] r) { Vector3 c = Vector3.zero; foreach (Vector3 p in r) c += p; return c / r.Length; }

            for (int i = 0; i < rings.Count - 1; i++)
            {
                Vector3[] r0 = rings[i], r1 = rings[i + 1];
                Vector3 c0 = Centroid(r0), c1 = Centroid(r1);
                for (int k = 0; k < r0.Length; k++)
                {
                    int k1 = (k + 1) % r0.Length;
                    Vector3 mid = (r0[k] + r0[k1] + r1[k] + r1[k1]) * 0.25f;
                    Vector3 axisCenter = Vector3.Lerp(c0, c1, 0.5f);
                    Vector3 outward = mid - axisCenter; outward.y = 0f;
                    outward = m.MultiplyVector(outward);
                    Quad(slot, T(r0[k]), T(r1[k]), T(r1[k1]), T(r0[k1]), outward);
                }
            }

            Vector3[] first = rings[0];
            Vector3 fc = Centroid(first);
            for (int k = 0; k < first.Length; k++)
                Tri(slot, T(fc), T(first[k]), T(first[(k + 1) % first.Length]), m.MultiplyVector(Vector3.down));

            Vector3[] last = rings[rings.Count - 1];
            if (tip.HasValue)
            {
                Vector3 lc = Centroid(last);
                for (int k = 0; k < last.Length; k++)
                {
                    int k1 = (k + 1) % last.Length;
                    Vector3 outward = (last[k] + last[k1]) * 0.5f - lc; outward.y = 0f;
                    outward += (tip.Value - lc).normalized * 0.05f;
                    Tri(slot, T(last[k]), T(tip.Value), T(last[k1]), m.MultiplyVector(outward));
                }
            }
            else
            {
                Vector3 lc = Centroid(last);
                for (int k = 0; k < last.Length; k++)
                    Tri(slot, T(lc), T(last[k]), T(last[(k + 1) % last.Length]), m.MultiplyVector(Vector3.up));
            }
        }

        /// <summary>
        /// Extrudes a 2D outline (in local XY) along ±Z with a bevelled rim. The inner (inset) face sits at
        /// ±<paramref name="coreHalf"/>(p) and the outer rim at ±<paramref name="edgeHalf"/> — a small edgeHalf gives a sharp edge.
        /// </summary>
        public void ExtrudeBevel(int slot, IList<Vector2> outline, Func<Vector2, float> coreHalf, float edgeHalf, float bevel,
            Matrix4x4 m, Func<Vector3, Vector3> deform = null)
        {
            List<Vector2> outer = new List<Vector2>(outline);
            RemoveDuplicates(outer);
            if (SignedArea(outer) < 0f) outer.Reverse();
            int n = outer.Count;
            if (n < 3) return;

            List<Vector2> inner = bevel > 0f ? Inset(outer, bevel) : new List<Vector2>(outer);

            Vector3 W(Vector2 p, float z)
            {
                Vector3 v = new Vector3(p.x, p.y, z);
                if (deform != null) v = deform(v);
                return m.MultiplyPoint3x4(v);
            }

            Vector3 front = m.MultiplyVector(Vector3.forward), back = -front;
            List<int> tris = Triangulate(inner);
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector2 a = inner[tris[t]], b = inner[tris[t + 1]], c = inner[tris[t + 2]];
                Tri(slot, W(a, coreHalf(a)), W(b, coreHalf(b)), W(c, coreHalf(c)), front);
                Tri(slot, W(a, -coreHalf(a)), W(b, -coreHalf(b)), W(c, -coreHalf(c)), back);
            }

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Vector2 e = outer[j] - outer[i];
                Vector3 edgeOut = m.MultiplyVector(new Vector3(e.y, -e.x, 0f));
                Vector2 oi = outer[i], oj = outer[j], ii = inner[i], ij = inner[j];
                if (bevel > 0f)
                {
                    Quad(slot, W(ii, coreHalf(ii)), W(ij, coreHalf(ij)), W(oj, edgeHalf), W(oi, edgeHalf), edgeOut + front);
                    Quad(slot, W(ii, -coreHalf(ii)), W(ij, -coreHalf(ij)), W(oj, -edgeHalf), W(oi, -edgeHalf), edgeOut + back);
                    Quad(slot, W(oi, edgeHalf), W(oj, edgeHalf), W(oj, -edgeHalf), W(oi, -edgeHalf), edgeOut);
                }
                else
                {
                    Quad(slot, W(oi, coreHalf(oi)), W(oj, coreHalf(oj)), W(oj, -coreHalf(oj)), W(oi, -coreHalf(oi)), edgeOut);
                }
            }
        }

        /// <summary>
        /// A plate whose outline is described per row: for each y the plate spans [-halfWidth(y), +halfWidth(y)].
        /// Front surface z = frontZ(x, y); back = front - thickness. Good for shields (allows dome / bend).
        /// </summary>
        public void Plate(int slot, Func<float, float> halfWidth, float yMin, float yMax, int rows, int cols,
            Func<float, float, float> frontZ, float thickness, Matrix4x4 m, int edgeSlot = -1)
        {
            if (edgeSlot < 0) edgeSlot = slot;
            Vector3[,] f = new Vector3[rows + 1, cols + 1];
            Vector3[,] b = new Vector3[rows + 1, cols + 1];
            for (int i = 0; i <= rows; i++)
            {
                float y = Mathf.Lerp(yMin, yMax, (float)i / rows);
                float hw = Mathf.Max(0f, halfWidth(y));
                for (int j = 0; j <= cols; j++)
                {
                    float x = Mathf.Lerp(-hw, hw, (float)j / cols);
                    float z = frontZ(x, y);
                    f[i, j] = m.MultiplyPoint3x4(new Vector3(x, y, z));
                    b[i, j] = m.MultiplyPoint3x4(new Vector3(x, y, z - thickness));
                }
            }
            Vector3 fwd = m.MultiplyVector(Vector3.forward);
            for (int i = 0; i < rows; i++)
            for (int j = 0; j < cols; j++)
            {
                Quad(slot, f[i, j], f[i + 1, j], f[i + 1, j + 1], f[i, j + 1], fwd);
                Quad(slot, b[i, j], b[i + 1, j], b[i + 1, j + 1], b[i, j + 1], -fwd);
            }

            List<Vector2Int> loop = new List<Vector2Int>();
            for (int j = 0; j < cols; j++) loop.Add(new Vector2Int(0, j));
            for (int i = 0; i < rows; i++) loop.Add(new Vector2Int(i, cols));
            for (int j = cols; j > 0; j--) loop.Add(new Vector2Int(rows, j));
            for (int i = rows; i > 0; i--) loop.Add(new Vector2Int(i, 0));
            Vector3 center = m.MultiplyPoint3x4(new Vector3(0f, (yMin + yMax) * 0.5f, 0f));
            for (int k = 0; k < loop.Count; k++)
            {
                Vector2Int p = loop[k], q = loop[(k + 1) % loop.Count];
                Vector3 mid = (f[p.x, p.y] + f[q.x, q.y]) * 0.5f;
                Vector3 outward = mid - center;
                outward -= Vector3.Project(outward, fwd);
                Quad(edgeSlot, f[p.x, p.y], f[q.x, q.y], b[q.x, q.y], b[p.x, p.y], outward);
            }
        }

        /// <summary>Faceted, jittered icosphere — knapped stone heads, gems.</summary>
        public void Rock(int slot, Matrix4x4 m, System.Random rng, float jitter, int subdivisions = 1)
        {
            List<Vector3> verts; List<int> tris;
            Icosphere(subdivisions, out verts, out tris);
            Dictionary<Vector3, float> scale = new Dictionary<Vector3, float>();
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 key = new Vector3(Mathf.Round(verts[i].x * 1000f), Mathf.Round(verts[i].y * 1000f), Mathf.Round(verts[i].z * 1000f));
                if (!scale.TryGetValue(key, out float s)) { s = 1f + ((float)rng.NextDouble() * 2f - 1f) * jitter; scale[key] = s; }
                verts[i] = verts[i] * s;
            }
            Vector3 c = m.MultiplyPoint3x4(Vector3.zero);
            for (int t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = m.MultiplyPoint3x4(verts[tris[t]]), b = m.MultiplyPoint3x4(verts[tris[t + 1]]), d = m.MultiplyPoint3x4(verts[tris[t + 2]]);
                Tri(slot, a, b, d, (a + b + d) / 3f - c);
            }
        }

        public void Sphere(int slot, Vector3 center, float radius, int segments = 8, bool smooth = true)
        {
            Sphere(slot, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one * radius), segments, smooth);
        }

        public void Sphere(int slot, Matrix4x4 m, int segments = 8, bool smooth = true)
        {
            int rings = Mathf.Max(3, segments / 2);
            Vector2[] profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * i / rings;
                profile[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            }
            profile[0].x = 0f; profile[rings].x = 0f;
            Lathe(slot, profile, segments, m, smooth);
        }

        /// <summary>Cone along local +Y from base radius 1 at y=0 to a point at y=1.</summary>
        public void Spike(int slot, Matrix4x4 m, int segments = 6)
        {
            Lathe(slot, new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f) }, segments, m, false);
        }

        // ------------------------------------------------------------------ output

        public Mesh ToMesh(string name, out int[] usedSlots)
        {
            Mesh mesh = new Mesh { name = name };
            if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetUVs(0, _uvs);
            List<int> used = new List<int>();
            for (int s = 0; s < SlotCount; s++) if (_triangles[s].Count > 0) used.Add(s);
            mesh.subMeshCount = used.Count;
            for (int i = 0; i < used.Count; i++) mesh.SetTriangles(_triangles[used[i]], i);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            usedSlots = used.ToArray();
            return mesh;
        }

        // ------------------------------------------------------------------ 2D helpers

        public static float SignedArea(IList<Vector2> poly)
        {
            float a = 0f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                a += p.x * q.y - q.x * p.y;
            }
            return a * 0.5f;
        }

        private static void RemoveDuplicates(List<Vector2> poly)
        {
            for (int i = poly.Count - 1; i >= 0 && poly.Count > 3; i--)
            {
                int j = (i + 1) % poly.Count;
                if ((poly[i] - poly[j]).sqrMagnitude < 1e-10f) poly.RemoveAt(i);
            }
        }

        /// <summary>Miter inset of a CCW polygon (clamped so sharp points don't explode).</summary>
        private static List<Vector2> Inset(List<Vector2> poly, float d)
        {
            int n = poly.Count;
            List<Vector2> result = new List<Vector2>(n);
            for (int i = 0; i < n; i++)
            {
                Vector2 prev = poly[(i - 1 + n) % n], cur = poly[i], next = poly[(i + 1) % n];
                Vector2 e0 = (cur - prev).normalized, e1 = (next - cur).normalized;
                Vector2 n0 = new Vector2(-e0.y, e0.x), n1 = new Vector2(-e1.y, e1.x); // inward normals for CCW
                Vector2 bis = (n0 + n1);
                if (bis.sqrMagnitude < 1e-8f) bis = n0;
                bis.Normalize();
                float cos = Mathf.Max(0.35f, Vector2.Dot(bis, n0));
                float len = Mathf.Min(d / cos, Mathf.Min((cur - prev).magnitude, (next - cur).magnitude) * 0.45f);
                result.Add(cur + bis * len);
            }
            return result;
        }

        /// <summary>Ear-clipping triangulation of a simple polygon. Falls back to a centroid fan if clipping stalls.</summary>
        public static List<int> Triangulate(IList<Vector2> poly)
        {
            List<int> result = new List<int>();
            List<int> idx = new List<int>();
            for (int i = 0; i < poly.Count; i++) idx.Add(i);
            bool ccw = SignedArea(poly) > 0f;
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i - 1 + idx.Count) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    float cross = Cross(poly[b] - poly[a], poly[c] - poly[b]);
                    if (ccw ? cross <= 1e-12f : cross >= -1e-12f) continue;
                    bool contains = false;
                    for (int k = 0; k < idx.Count && !contains; k++)
                    {
                        int p = idx[k];
                        if (p == a || p == b || p == c) continue;
                        contains = PointInTriangle(poly[p], poly[a], poly[b], poly[c]);
                    }
                    if (contains) continue;
                    result.Add(a); result.Add(b); result.Add(c);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { result.Add(idx[0]); result.Add(idx[1]); result.Add(idx[2]); return result; }
            if (idx.Count > 3)
            {
                // Degenerate leftovers: fan from the first remaining vertex (visually acceptable for thin slivers).
                for (int i = 1; i < idx.Count - 1; i++) { result.Add(idx[0]); result.Add(idx[i]); result.Add(idx[i + 1]); }
            }
            return result;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(c - b, p - b), d3 = Cross(a - c, p - c);
            bool hasNeg = d1 < 0 || d2 < 0 || d3 < 0, hasPos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(hasNeg && hasPos);
        }

        /// <summary>Builds a closed outline around a 2D centre-line: left side forward, right side back.</summary>
        public static List<Vector2> StripOutline(Func<float, Vector2> centre, Func<float, float> halfWidth, int samples)
        {
            List<Vector2> left = new List<Vector2>(), right = new List<Vector2>();
            for (int i = 0; i <= samples; i++)
            {
                float t = (float)i / samples;
                Vector2 p = centre(t);
                Vector2 d = centre(Mathf.Min(1f, t + 0.01f)) - centre(Mathf.Max(0f, t - 0.01f));
                Vector2 nrm = new Vector2(-d.y, d.x).normalized;
                float w = halfWidth(t);
                left.Add(p + nrm * w);
                right.Add(p - nrm * w);
            }
            right.Reverse();
            left.AddRange(right);
            return left;
        }

        private static void Icosphere(int subdivisions, out List<Vector3> verts, out List<int> tris)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            verts = new List<Vector3>
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            tris = new List<int>
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            for (int s = 0; s < subdivisions; s++)
            {
                List<int> next = new List<int>();
                Dictionary<long, int> cache = new Dictionary<long, int>();
                List<Vector3> vs = verts;
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int m)) return m;
                    vs.Add(((vs[a] + vs[b]) * 0.5f).normalized);
                    cache[key] = vs.Count - 1;
                    return vs.Count - 1;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
        }
    }
}
