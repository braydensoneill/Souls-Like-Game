using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BON
{
    /// <summary>
    /// Rounds a solid UI Image without masking its children or shrinking its hit area.
    /// Optional outline-only mode, a left-to-right alpha fade and a soft anti-aliased edge.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class UIRoundedCorners : BaseMeshEffect
    {
        private const int Segments = 10;
        private const float Feather = 1f;
        [SerializeField, Min(0)] private float radius;
        [SerializeField, Min(0)] private float border;
        [SerializeField, Range(0, 1)] private float rightAlpha = 1;

        public float Radius { get => radius; set => Set(ref radius, Mathf.Max(0, value)); }
        /// <summary>0 = filled; otherwise only an outline of this width is drawn.</summary>
        public float Border { get => border; set => Set(ref border, Mathf.Max(0, value)); }
        /// <summary>Alpha multiplier at the right edge; 1 = uniform, lower fades left-to-right.</summary>
        public float RightAlpha { get => rightAlpha; set => Set(ref rightAlpha, Mathf.Clamp01(value)); }

        private void Set(ref float field, float value)
        {
            if (Mathf.Approximately(field, value)) return;
            field = value;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || radius <= 0 || graphic == null) return;
            Rect rect = graphic.GetPixelAdjustedRect();
            if (rect.width <= 0 || rect.height <= 0) return;
            float r = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) * .5f);
            mesh.Clear();
            Color colour = graphic.color;
            if (border <= 0)
            {
                int centre = Vertex(mesh, rect, rect.center, colour, 1);
                int fill = AddLoop(mesh, rect, r, 0, colour, 1);
                for (int i = 0; i < LoopCount; i++) mesh.AddTriangle(centre, fill + i, fill + (i + 1) % LoopCount);
                Strip(mesh, fill, AddLoop(mesh, rect, r, Feather, colour, 0));
                return;
            }
            float b = Mathf.Min(border, r);
            int outer = AddLoop(mesh, rect, r, 0, colour, 1);
            int inner = AddLoop(mesh, rect, r, -b, colour, 1);
            Strip(mesh, outer, inner);
            Strip(mesh, outer, AddLoop(mesh, rect, r, Feather, colour, 0));
            Strip(mesh, inner, AddLoop(mesh, rect, r, -b - Feather, colour, 0));
        }

        private const int LoopCount = 4 * (Segments + 1);

        // Loops share corner centres and vertex counts, so they stitch index-to-index;
        // 'grow' offsets the whole outline outward (positive) or inward (negative).
        private int AddLoop(VertexHelper mesh, Rect rect, float r, float grow, Color colour, float alpha)
        {
            int start = mesh.currentVertCount;
            float cr = Mathf.Max(0, r + grow);
            for (int corner = 0; corner < 4; corner++)
            {
                Vector2 centre = new Vector2(corner == 0 || corner == 3 ? rect.xMax - r : rect.xMin + r,
                    corner < 2 ? rect.yMax - r : rect.yMin + r);
                for (int step = 0; step <= Segments; step++)
                {
                    float angle = (corner * 90f + step * 90f / Segments) * Mathf.Deg2Rad;
                    Vertex(mesh, rect, centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * cr, colour, alpha);
                }
            }
            return start;
        }

        private int Vertex(VertexHelper mesh, Rect rect, Vector2 point, Color colour, float alpha)
        {
            float t = Mathf.Clamp01((point.x - rect.xMin) / rect.width);
            colour.a *= alpha * Mathf.Lerp(1, rightAlpha, t);
            mesh.AddVert(point, colour, Vector2.zero);
            return mesh.currentVertCount - 1;
        }

        private static void Strip(VertexHelper mesh, int a, int b)
        {
            for (int i = 0; i < LoopCount; i++)
            {
                int next = (i + 1) % LoopCount;
                mesh.AddTriangle(a + i, a + next, b + next);
                mesh.AddTriangle(a + i, b + next, b + i);
            }
        }
    }
}