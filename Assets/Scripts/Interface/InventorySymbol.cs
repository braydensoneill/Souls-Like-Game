using UnityEngine;
using UnityEngine.UI;

namespace BON
{
    /// <summary>Resolution-independent monochrome symbols; no font glyph dependencies.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class InventorySymbol : MaskableGraphic
    {
        public enum Kind
        {
            Circle, Coins, Weight, Sword, FilledHand, EmptyHand, Mana, Bow,
            Helmet, LeftShoulder, Amulet, RightShoulder, Chest, LeftHand, Legs, RightHand, Boots, MainHand, OffHand,
            Spellbook, Potion, Materials, Square2D, Cube3D, Heart, Shield, Arrow,
            ShortSword, LongSword, GreatSword, Axe, GreatAxe, Mace, GreatMace, Staff, Scroll
        }
        public Kind symbol;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            switch (symbol)
            {
                case Kind.ShortSword:
                case Kind.LongSword:
                case Kind.GreatSword:
                {
                    bool heavy = symbol == Kind.GreatSword;
                    float guard = heavy ? .33f : .24f;
                    float tip = symbol == Kind.ShortSword ? .78f : .98f;
                    float width = heavy ? .13f : .075f;
                    Polygon(mesh, new Vector2(.5f-width,guard+.06f), new Vector2(.5f+width,guard+.06f),
                        new Vector2(.5f+width,tip-.17f), new Vector2(.5f,tip), new Vector2(.5f-width,tip-.17f));
                    Stroke(mesh,.055f,.28f,guard+.04f,.36f,guard,.64f,guard,.72f,guard+.04f);
                    Block(mesh,.47f,.07f,.06f,guard-.07f);
                    Ellipse(mesh,.50f,.065f,.06f,.05f);
                    break;
                }
                case Kind.Axe:
                case Kind.GreatAxe:
                {
                    bool heavy = symbol == Kind.GreatAxe;
                    Block(mesh,.46f,heavy ? .03f : .14f,.08f,heavy ? .89f : .75f);
                    for (int side = 1; side >= (heavy ? -1 : 1); side -= 2)
                    {
                        Vector2 Edge(float x, float y) => new Vector2(.5f + x * side, y);
                        Polygon(mesh, Edge(0,.80f),Edge(.24f,.91f),Edge(.30f,.75f),Edge(.29f,.59f),Edge(.23f,.49f),Edge(0,.67f));
                    }
                    if (!heavy) Block(mesh,.33f,.66f,.14f,.13f);
                    break;
                }
                case Kind.Mace:
                case Kind.GreatMace:
                {
                    bool heavy = symbol == Kind.GreatMace;
                    float radius = heavy ? .26f : .18f;
                    Block(mesh,.46f,heavy ? .04f : .14f,.08f,.57f);
                    Block(mesh,.40f,heavy ? .04f : .14f,.20f,.06f);
                    Polygon(mesh,new Vector2(.40f,.55f),new Vector2(.60f,.55f),new Vector2(.50f+radius,.71f),
                        new Vector2(.50f+radius*.72f,.90f),new Vector2(.50f-radius*.72f,.90f),new Vector2(.50f-radius,.71f));
                    if (heavy) Block(mesh,.43f,.93f,.14f,.055f);
                    break;
                }
                case Kind.Staff:
                    Stroke(mesh,.07f,.5f,.06f,.5f,.55f,.34f,.73f,.38f,.90f);
                    Stroke(mesh,.07f,.5f,.55f,.66f,.73f,.62f,.90f);
                    Polygon(mesh,new Vector2(.5f,.70f),new Vector2(.57f,.82f),new Vector2(.5f,.98f),new Vector2(.43f,.82f));
                    break;
                case Kind.Scroll:
                    Stroke(mesh,.055f,.26f,.76f,.26f,.87f,.80f,.87f,.85f,.76f,.70f,.76f,.70f,.22f,.63f,.13f,.18f,.13f,.14f,.25f,.58f,.25f);
                    Block(mesh,.23f,.25f,.06f,.51f);
                    Block(mesh,.36f,.63f,.22f,.05f); Block(mesh,.36f,.48f,.16f,.05f);
                    break;
                case Kind.Circle: Ellipse(mesh, .5f, .5f, .35f, .35f); break;
                case Kind.Coins:
                    Ellipse(mesh, .4f, .25f, .33f, .13f);
                    Ellipse(mesh, .4f, .43f, .33f, .13f);
                    Ellipse(mesh, .62f, .65f, .31f, .13f);
                    break;
                case Kind.Weight:
                    Ring(mesh, .5f, .77f, .14f, .06f);
                    Polygon(mesh, new Vector2(.16f, .16f), new Vector2(.84f, .16f), new Vector2(.70f, .66f), new Vector2(.30f, .66f));
                    break;
                case Kind.Sword:
                    // Blade halves split by a fuller, faceted guard, wrapped grip and round pommel.
                    Polygon(mesh, new Vector2(.385f, .46f), new Vector2(.488f, .46f), new Vector2(.488f, .80f), new Vector2(.385f, .80f));
                    Polygon(mesh, new Vector2(.512f, .46f), new Vector2(.615f, .46f), new Vector2(.615f, .80f), new Vector2(.512f, .80f));
                    Polygon(mesh, new Vector2(.385f, .80f), new Vector2(.615f, .80f), new Vector2(.5f, .97f));
                    Polygon(mesh, new Vector2(.18f, .385f), new Vector2(.24f, .335f), new Vector2(.76f, .335f),
                        new Vector2(.82f, .385f), new Vector2(.76f, .435f), new Vector2(.24f, .435f));
                    Block(mesh, .45f, .27f, .10f, .05f); Block(mesh, .45f, .205f, .10f, .05f); Block(mesh, .45f, .14f, .10f, .05f);
                    Ellipse(mesh, .5f, .085f, .075f, .06f); break;
                case Kind.FilledHand:
                case Kind.EmptyHand:
                    // Keep the fingers and cuff legible even at inventory-row scale.
                    for (int i = 0; i < 4; i++)
                    {
                        float h = i == 1 ? .46f : i == 3 ? .28f : .39f;
                        Block(mesh, .21f + i * .18f, .51f, .11f, h);
                    }
                    Stroke(mesh, .12f, .06f,.52f, .24f,.30f);
                    Block(mesh, .31f,.01f,.45f,.08f);
                    if (symbol == Kind.FilledHand)
                        Polygon(mesh, new Vector2(.21f,.56f), new Vector2(.86f,.56f), new Vector2(.86f,.32f),
                            new Vector2(.74f,.15f), new Vector2(.33f,.15f), new Vector2(.21f,.32f));
                    else
                        Stroke(mesh, .07f, .25f,.52f, .82f,.52f, .82f,.33f, .72f,.19f, .35f,.19f, .25f,.33f, .25f,.52f);
                    break;
                case Kind.Mana:
                    Polygon(mesh, new Vector2(.52f, .96f), new Vector2(.23f, .39f), new Vector2(.47f, .42f), new Vector2(.37f, .04f), new Vector2(.80f, .62f), new Vector2(.55f, .59f));
                    break;
                case Kind.Bow:
                    // Limb thickest at the grip and tapering to nocked tips, with a fletched arrow.
                    for (int i = 0; i < 20; i++)
                    {
                        float a = -.5f * Mathf.PI + i * Mathf.PI / 20, b = -.5f * Mathf.PI + (i + 1) * Mathf.PI / 20;
                        float ta = .03f + .06f * Mathf.Cos(a), tb = .03f + .06f * Mathf.Cos(b);
                        Polygon(mesh, new Vector2(.26f + Mathf.Cos(a) * .44f, .5f + Mathf.Sin(a) * .44f),
                            new Vector2(.26f + Mathf.Cos(b) * .44f, .5f + Mathf.Sin(b) * .44f),
                            new Vector2(.26f + Mathf.Cos(b) * (.44f - tb), .5f + Mathf.Sin(b) * (.44f - tb)),
                            new Vector2(.26f + Mathf.Cos(a) * (.44f - ta), .5f + Mathf.Sin(a) * (.44f - ta)));
                    }
                    Ellipse(mesh, .265f, .075f, .035f, .035f); Ellipse(mesh, .265f, .925f, .035f, .035f);
                    Block(mesh, .256f, .075f, .016f, .85f);
                    Block(mesh, .12f, .485f, .66f, .03f);
                    Polygon(mesh, new Vector2(.76f, .43f), new Vector2(.97f, .5f), new Vector2(.76f, .57f));
                    Polygon(mesh, new Vector2(.04f, .60f), new Vector2(.12f, .60f), new Vector2(.22f, .515f), new Vector2(.14f, .515f));
                    Polygon(mesh, new Vector2(.04f, .40f), new Vector2(.14f, .485f), new Vector2(.22f, .485f), new Vector2(.12f, .40f));
                    break;
                case Kind.Spellbook:
                    // Mirrored pages with a narrow spine and a star rising above the fold.
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 Page(float x, float y) => new Vector2(.5f + side * x, y);
                        Polygon(mesh, Page(.04f,.20f), Page(.36f,.30f), Page(.36f,.70f),
                            Page(.22f,.67f), Page(.04f,.54f));
                    }
                    Stroke(mesh,.05f, .045f,.60f, .045f,.21f, .25f,.17f, .50f,.075f,
                        .75f,.17f, .955f,.21f, .955f,.60f);
                    Polygon(mesh, new Vector2(.50f,.99f), new Vector2(.555f,.79f),
                        new Vector2(.50f,.60f), new Vector2(.445f,.79f));
                    Polygon(mesh, new Vector2(.33f,.79f), new Vector2(.50f,.845f),
                        new Vector2(.67f,.79f), new Vector2(.50f,.735f));
                    break;
                case Kind.Potion:
                    Ellipse(mesh, .50f, .35f, .30f, .28f);
                    Block(mesh, .40f, .55f, .20f, .21f);
                    Block(mesh, .34f, .83f, .32f, .10f);
                    break;
                case Kind.Materials:
                    Ellipse(mesh, .50f, .70f, .16f, .16f);
                    Ellipse(mesh, .28f, .32f, .16f, .16f);
                    Ellipse(mesh, .72f, .32f, .16f, .16f);
                    break;
                case Kind.Arrow:
                    Stroke(mesh,.07f,.16f,.16f,.79f,.79f);
                    Stroke(mesh,.08f,.57f,.77f,.88f,.88f,.77f,.57f);
                    Stroke(mesh,.08f,.15f,.36f,.15f,.15f,.36f,.15f);
                    break;
                case Kind.Shield:
                    Stroke(mesh,.075f,.50f,.93f,.86f,.79f,.82f,.43f,.71f,.23f,.50f,.07f,.29f,.23f,.18f,.43f,.14f,.79f,.50f,.93f);
                    Polygon(mesh,new Vector2(.5f,.80f),new Vector2(.73f,.71f),new Vector2(.69f,.43f),new Vector2(.5f,.24f));
                    break;
                case Kind.Heart:
                    Ellipse(mesh, .32f, .64f, .22f, .22f);
                    Ellipse(mesh, .68f, .64f, .22f, .22f);
                    Polygon(mesh, new Vector2(.105f, .575f), new Vector2(.895f, .575f), new Vector2(.5f, .10f));
                    break;
                case Kind.Square2D:
                    Stroke(mesh,.09f,.16f,.16f,.84f,.16f,.84f,.84f,.16f,.84f,.16f,.16f);
                    break;
                case Kind.Cube3D:
                    Stroke(mesh,.075f,.5f,.92f,.86f,.72f,.86f,.29f,.5f,.08f,.14f,.29f,.14f,.72f,.5f,.92f);
                    Stroke(mesh,.065f,.14f,.72f,.50f,.51f,.86f,.72f);
                    Stroke(mesh,.065f,.50f,.51f,.50f,.08f);
                    break;
                case Kind.Helmet:
                    Stroke(mesh,.075f,.18f,.51f,.23f,.74f,.39f,.87f,.61f,.87f,.77f,.74f,.82f,.51f,.18f,.51f);
                    Block(mesh,.455f,.55f,.09f,.40f);
                    Block(mesh,.16f,.16f,.17f,.29f); Block(mesh,.67f,.16f,.17f,.29f);
                    Block(mesh,.46f,.18f,.08f,.42f);
                    Polygon(mesh,new Vector2(.16f,.16f),new Vector2(.33f,.16f),new Vector2(.4f,.07f),new Vector2(.16f,.1f));
                    Polygon(mesh,new Vector2(.67f,.16f),new Vector2(.84f,.16f),new Vector2(.84f,.1f),new Vector2(.6f,.07f));
                    break;
                case Kind.LeftShoulder:
                case Kind.RightShoulder:
                    Polygon(mesh,new Vector2(.12f,.58f),new Vector2(.22f,.8f),new Vector2(.48f,.89f),new Vector2(.76f,.79f),new Vector2(.88f,.58f));
                    Polygon(mesh,new Vector2(.13f,.51f),new Vector2(.85f,.51f),new Vector2(.77f,.35f),new Vector2(.22f,.35f));
                    Polygon(mesh,new Vector2(.22f,.28f),new Vector2(.76f,.28f),new Vector2(.68f,.12f),new Vector2(.31f,.12f));
                    Ellipse(mesh,.22f,.35f,.052f,.052f); Ellipse(mesh,.72f,.35f,.052f,.052f);
                    break;
                case Kind.Amulet:
                    Stroke(mesh,.045f,.46f,.40f,.17f,.82f,.34f,.90f,.66f,.90f,.83f,.82f,.54f,.40f);
                    Ring(mesh,.5f,.44f,.085f,.04f);
                    Polygon(mesh,new Vector2(.5f,.05f),new Vector2(.68f,.22f),new Vector2(.5f,.4f),new Vector2(.32f,.22f));
                    break;
                case Kind.Chest:
                    // Cuirass: separate pauldrons, V neckline, centre ridge and a belt.
                    Polygon(mesh,new Vector2(.08f,.62f),new Vector2(.20f,.57f),new Vector2(.33f,.66f),new Vector2(.38f,.80f),new Vector2(.29f,.86f),new Vector2(.13f,.78f));
                    Polygon(mesh,new Vector2(.92f,.62f),new Vector2(.87f,.78f),new Vector2(.71f,.86f),new Vector2(.62f,.80f),new Vector2(.67f,.66f),new Vector2(.80f,.57f));
                    Polygon(mesh,new Vector2(.27f,.62f),new Vector2(.27f,.40f),new Vector2(.32f,.22f),new Vector2(.485f,.22f),new Vector2(.485f,.70f),new Vector2(.40f,.76f));
                    Polygon(mesh,new Vector2(.73f,.62f),new Vector2(.60f,.76f),new Vector2(.515f,.70f),new Vector2(.515f,.22f),new Vector2(.68f,.22f),new Vector2(.73f,.40f));
                    Block(mesh,.30f,.10f,.40f,.085f);
                    break;
                case Kind.LeftHand:
                case Kind.RightHand:
                    Hand(mesh,.15f,.12f,.8f); Block(mesh,.32f,.05f,.28f,.09f);
                    break;
                case Kind.Legs:
                    Block(mesh,.23f,.81f,.54f,.08f);
                    Block(mesh,.19f,.05f,.25f,.05f); Block(mesh,.56f,.05f,.25f,.05f);
                    Polygon(mesh,new Vector2(.25f,.76f),new Vector2(.48f,.76f),new Vector2(.44f,.13f),new Vector2(.2f,.13f));
                    Polygon(mesh,new Vector2(.52f,.76f),new Vector2(.75f,.76f),new Vector2(.8f,.13f),new Vector2(.56f,.13f));
                    break;
                case Kind.Boots:
                    Boot(mesh,.07f); Boot(mesh,.53f); break;
                case Kind.MainHand:
                case Kind.OffHand:
                    Stroke(mesh,.065f,.25f,.42f,.25f,.78f,.36f,.93f,.47f,.78f,.47f,.42f);
                    Stroke(mesh,.085f,.13f,.43f,.21f,.37f,.51f,.37f,.59f,.43f);
                    Block(mesh,.32f,.15f,.08f,.20f); Ellipse(mesh,.36f,.10f,.07f,.06f);
                    Hand(mesh,.55f,.10f,.54f);
                    break;
            }
        }

        // Normalized polyline with overlapping ends to keep corners closed at small sizes.
        private void Stroke(VertexHelper mesh, float width, params float[] xy)
        {
            for (int i = 2; i < xy.Length; i += 2)
            {
                var a = new Vector2(xy[i - 2], xy[i - 1]);
                var b = new Vector2(xy[i], xy[i + 1]);
                var tangent = (b - a).normalized * (width * .5f);
                var normal = new Vector2(-tangent.y, tangent.x);
                a -= tangent; b += tangent;
                Polygon(mesh, a - normal, b - normal, b + normal, a + normal);
            }
        }

        private void Boot(VertexHelper mesh, float x)
        {
            Block(mesh,x+.075f,.79f,.30f,.10f);
            Block(mesh,x+.02f,.035f,.39f,.055f);
            Polygon(mesh,new Vector2(x+.10f,.73f),new Vector2(x+.35f,.73f),new Vector2(x+.35f,.21f),
                new Vector2(x+.40f,.13f),new Vector2(x+.03f,.13f),new Vector2(x+.03f,.25f),new Vector2(x+.10f,.34f));
        }

        private void Hand(VertexHelper mesh, float x, float y, float scale)
        {
            Polygon(mesh, new Vector2(x + .16f * scale, y + .53f * scale), new Vector2(x + .77f * scale, y + .53f * scale),
                new Vector2(x + .75f * scale, y + .31f * scale), new Vector2(x + .63f * scale, y + .13f * scale),
                new Vector2(x + .30f * scale, y + .13f * scale), new Vector2(x + .16f * scale, y + .30f * scale));
            Block(mesh, x + .25f * scale, y, .43f * scale, .075f * scale);
            for (int finger = 0; finger < 4; finger++)
            {
                float height = finger == 1 ? .44f : finger == 3 ? .25f : .36f;
                float fx = x + (.17f + finger * .17f) * scale;
                Block(mesh, fx, y + .50f * scale, .085f * scale, height * scale);
            }
            Polygon(mesh, new Vector2(x, y + .48f * scale), new Vector2(x + .11f * scale, y + .54f * scale),
                new Vector2(x + .33f * scale, y + .27f * scale), new Vector2(x + .18f * scale, y + .17f * scale));
        }

        private void Block(VertexHelper mesh, float x, float y, float width, float height)
        {
            Polygon(mesh, new Vector2(x, y), new Vector2(x + width, y), new Vector2(x + width, y + height), new Vector2(x, y + height));
        }
        private void Ellipse(VertexHelper mesh, float x, float y, float rx, float ry)
        {
            var points = new Vector2[32];
            for (int i = 0; i < points.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / points.Length;
                points[i] = new Vector2(x + Mathf.Cos(angle) * rx, y + Mathf.Sin(angle) * ry);
            }
            Polygon(mesh, points);
        }
        private void Ring(VertexHelper mesh, float x, float y, float radius, float thickness)
        {
            for (int i = 0; i < 32; i++)
            {
                float a = i * Mathf.PI / 16, b = (i + 1) * Mathf.PI / 16;
                Vector2 center = new Vector2(x, y), first = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), second = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                Polygon(mesh, center + first * radius, center + second * radius, center + second * (radius - thickness), center + first * (radius - thickness));
            }
        }
        private const float Feather = 1f;

        private void Polygon(VertexHelper mesh, params Vector2[] points)
        {
            Rect rect = rectTransform.rect;
            bool mirror = symbol == Kind.RightShoulder || symbol == Kind.RightHand || symbol == Kind.OffHand;
            int count = points.Length;
            var p = new Vector2[count];
            for (int i = 0; i < count; i++)
                p[i] = new Vector2(rect.xMin + (mirror ? 1 - points[i].x : points[i].x) * rect.width, rect.yMin + points[i].y * rect.height);
            int start = mesh.currentVertCount;
            foreach (Vector2 point in p) mesh.AddVert(point, color, Vector2.zero);
            for (int i = 1; i < count - 1; i++) mesh.AddTriangle(start, start + i, start + i + 1);

            // Soft 1-unit edge on convex outlines (concave ones keep their hard edge).
            float area = 0;
            for (int i = 0; i < count; i++) area += p[i].x * p[(i + 1) % count].y - p[(i + 1) % count].x * p[i].y;
            if (Mathf.Abs(area) < 1e-4f) return;
            float s = Mathf.Sign(area);
            for (int i = 0; i < count; i++)
            {
                Vector2 a = p[i] - p[(i - 1 + count) % count], b = p[(i + 1) % count] - p[i];
                if ((a.x * b.y - a.y * b.x) * s < -1e-4f) return;
            }
            Color edge = color; edge.a = 0;
            int outer = mesh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                Vector2 e1 = (p[i] - p[(i - 1 + count) % count]).normalized, e2 = (p[(i + 1) % count] - p[i]).normalized;
                Vector2 n1 = s * new Vector2(e1.y, -e1.x), n2 = s * new Vector2(e2.y, -e2.x);
                Vector2 normal = (n1 + n2).sqrMagnitude > 1e-6f ? (n1 + n2).normalized : n1;
                float miter = Feather / Mathf.Max(.35f, Vector2.Dot(normal, n1.sqrMagnitude > 0 ? n1 : n2));
                mesh.AddVert(p[i] + normal * miter, edge, Vector2.zero);
            }
            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;
                mesh.AddTriangle(start + i, start + next, outer + next);
                mesh.AddTriangle(start + i, outer + next, outer + i);
            }
        }
    }
}