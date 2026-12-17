using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class MonstroGame
{
    // Keep the low three bits compatible with existing saves. Higher bits
    // select the position of the flaw, so reopening a recipe cannot move it.
    const int WingChip = 1;
    const int StarChip = 2;
    const int BentRing = 4;
    const float SealSize = 344f;
    const float RingRadius = 146f;

    static int[] RollSeals(int night)
    {
        var seals = new int[VisitsPerNight];
        int remaining = Random.Range(1, 4);
        while (remaining > 0)
        {
            int index = Random.Range(night == 1 ? 1 : 0, seals.Length);
            if (seals[index] != 0)
                continue;
            int layer = Random.Range(0, 3);
            seals[index] = (1 << layer) | (Random.Range(0, 360) << 3);
            remaining--;
        }
        return seals;
    }

    sealed class SealPrint
    {
        readonly int faults;
        readonly int stars;
        readonly int variant;
        static readonly Color Ink = new Color32(48, 79, 156, 255);

        public SealPrint(int code, int night)
        {
            faults = code & 7;
            variant = code >> 3;
            stars = night % 2 == 1 ? 2 : 4;
        }

        static Vector2 Polar(float degrees, float radius)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        Vector2 StarCenter(int i) => Polar(i * 90f * (4 / stars), 114);
        float ChipX => 41 + variant / 2 % 30;
        int WingSide => variant % 2 == 0 ? 1 : -1;
        static float WingTop(float x) => -18 - (x - 30) * .34f;

        public void Mount(VisualElement parent)
        {
            AddLayer("central-bat", DrawBat);
            AddLayer("additional-stars", DrawStars);
            AddLayer("outline", DrawRing);

            void AddLayer(string name, System.Action<InkPath, float> draw)
            {
                var layer = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
                layer.StretchToParentSize();
                layer.generateVisualContent += context =>
                {
                    float scale = context.visualElement.contentRect.width / SealSize;
                    if (scale > 0)
                        draw(new InkPath(context.painter2D), scale);
                };
                parent.Add(layer);
            }
        }

        // All drawing and hit testing use the same coordinates relative to the seal centre.
        static Vector2 Point(Vector2 offset, float scale)
        {
            return (offset + Vector2.one * (SealSize / 2)) * scale;
        }

        void DrawBat(InkPath p, float scale)
        {

            p.BeginPath();
            p.MoveTo(Point(new Vector2(0, -22), scale));
            foreach (int side in new[] { 1, -1 })
            {
                Vector2 At(float x, float y) => Point(new Vector2(side * x, y), scale);
                if (side == -1)
                    p.MoveTo(At(0, -22));
                p.LineTo(At(11, -32));
                p.LineTo(At(14, -14));
                p.LineTo(At(20, -9));
                p.LineTo(At(30, -18));
                if ((faults & WingChip) != 0 && side == WingSide)
                {
                    p.LineTo(At(ChipX - 3, WingTop(ChipX - 3)));
                    p.LineTo(At(ChipX, WingTop(ChipX) + 6));
                    p.LineTo(At(ChipX + 3, WingTop(ChipX + 3)));
                }
                p.LineTo(At(82, WingTop(82)));
                p.LineTo(At(89, -43));
                p.QuadraticCurveTo(At(82, 0), At(88, 30));
                p.QuadraticCurveTo(At(65, 7), At(47, 33));
                p.QuadraticCurveTo(At(27, 21), At(17, 44));
                p.LineTo(At(0, 55));
                p.ClosePath();
            }
            p.Fill();
        }

        void DrawStars(InkPath p, float scale)
        {

            for (int i = 0; i < stars; i++)
            {
                Vector2 At(float x, float y) => Point(StarCenter(i) + new Vector2(x, y), scale);
                p.BeginPath();
                p.MoveTo(At(0, -18));
                p.QuadraticCurveTo(At(3, -3), At(17, 0));
                p.QuadraticCurveTo(At(3, 3), At(0, 18));
                if ((faults & StarChip) != 0 && i == variant % stars)
                {
                    p.QuadraticCurveTo(At(-3, 4), At(-13, 1));
                    p.LineTo(At(-8, 0));
                    p.LineTo(At(-12, -3));
                    p.QuadraticCurveTo(At(-3, -4), At(0, -18));
                }
                else
                {
                    p.QuadraticCurveTo(At(-3, 3), At(-17, 0));
                    p.QuadraticCurveTo(At(-3, -3), At(0, -18));
                }
                p.ClosePath();
                p.Fill();
            }
        }

        void DrawRing(InkPath p, float scale)
        {
            p.BeginPath();
            for (int angle = -180; angle <= 180; angle += 2)
                p.LineTo(Edge(angle, 2));
            for (int angle = 180; angle >= -180; angle -= 2)
                p.LineTo(Edge(angle, -2));
            p.ClosePath();
            p.Fill();

            Vector2 Edge(int angle, float side)
            {
                float dent = angle == 0 && (faults & BentRing) != 0 ? 6 : 0;
                return Point(Polar(variant + angle, RingRadius + side - dent), scale);
            }
        }

        // A circular mesh avoids the stencil mask used by rounded overflow clipping.
        const int Sides = 64;
        static Vector2 Unit(int i) => Polar(360f * i / Sides, 1);

        public void DrawLens(MeshGenerationContext ctx, Texture2D paper, Vector2 focus, float zoom)
        {
            var box = ctx.visualElement.contentRect;
            float radius = box.width / 2;
            if (radius <= 0)
                return;
            if (paper)
            {
                var mesh = ctx.Allocate(Sides + 1, Sides * 3, paper);
                void AddVertex(Vector2 delta)
                {
                    Vector2 sample = focus + delta / zoom;
                    var uv = new Vector2((303 + sample.x) / 609, 1 - (297 + sample.y) / 599);
                    Vector2 pos = box.center + delta;
                    mesh.SetNextVertex(new Vertex
                    {
                        position = new Vector3(pos.x, pos.y, Vertex.nearZ),
                        tint = Color.white,
                        uv = uv
                    });
                }

                AddVertex(Vector2.zero);
                for (int i = 0; i < Sides; i++)
                {
                    AddVertex(Unit(i) * radius);
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex((ushort)(i + 1));
                    mesh.SetNextIndex((ushort)((i + 1) % Sides + 1));
                }
            }

            var offset = box.center - (focus + Vector2.one * (SealSize / 2)) * zoom;
            var path = new InkPath(ctx.painter2D, offset, box.center, radius);
            DrawBat(path, zoom);
            DrawStars(path, zoom);
            DrawRing(path, zoom);
        }

        // Both views use identical outlines. Clip only the magnified view to the glass.
        sealed class InkPath
        {
            readonly Painter2D painter;
            readonly Vector2 offset;
            readonly Vector2 center;
            readonly float radius;
            List<Vector2> points = new List<Vector2>(384);
            List<Vector2> scratch = new List<Vector2>(384);

            public InkPath(Painter2D painter, Vector2 offset = default, Vector2 center = default, float radius = 0)
            {
                this.painter = painter;
                this.offset = offset;
                this.center = center;
                this.radius = radius;
            }

            public void BeginPath()
            {
                painter.fillColor = Ink;
                painter.BeginPath();
            }

            public void MoveTo(Vector2 point) => points.Add(point + offset);
            public void LineTo(Vector2 point) => points.Add(point + offset);

            public void QuadraticCurveTo(Vector2 control, Vector2 end)
            {
                Vector2 start = points[points.Count - 1];
                for (int i = 1; i <= 12; i++)
                {
                    float t = i / 12f;
                    float u = 1 - t;
                    points.Add(u * u * start + 2 * t * u * (control + offset) + t * t * (end + offset));
                }
            }

            public void ClosePath()
            {
                if (radius > 0)
                {
                    for (int i = 0; i < Sides && points.Count >= 3; i++)
                        Clip(Unit(i));
                }
                if (points.Count >= 3)
                {
                    painter.MoveTo(points[0]);
                    for (int i = 1; i < points.Count; i++)
                        painter.LineTo(points[i]);
                    painter.ClosePath();
                }
                points.Clear();
            }

            void Clip(Vector2 normal)
            {
                scratch.Clear();
                Vector2 previous = points[points.Count - 1];
                float before = Vector2.Dot(previous - center, normal) - radius;
                foreach (Vector2 current in points)
                {
                    float after = Vector2.Dot(current - center, normal) - radius;
                    if ((before <= 0) != (after <= 0))
                        scratch.Add(Vector2.Lerp(previous, current, before / (before - after)));
                    if (after <= 0)
                        scratch.Add(current);
                    previous = current;
                    before = after;
                }
                (points, scratch) = (scratch, points);
            }

            public void Fill() => painter.Fill();
        }


        public int FindFlaw(Vector2 point)
        {
            bool Near(Vector2 target) => Vector2.Distance(point, target) <= 8;
            if ((faults & WingChip) != 0 && Near(new Vector2(WingSide * ChipX, WingTop(ChipX) + 2)))
                return 0;
            if ((faults & StarChip) != 0 && Near(StarCenter(variant % stars) + new Vector2(-12, 0)))
                return 1;
            if ((faults & BentRing) != 0 && Near(Polar(variant, RingRadius - 3)))
                return 2;
            return -1;
        }

        public int PartAt(Vector2 point)
        {
            if (Mathf.Abs(point.magnitude - RingRadius) < 11)
                return 2;
            for (int i = 0; i < stars; i++)
                if (Vector2.Distance(point, StarCenter(i)) <= 21)
                    return 1;
            if (Mathf.Abs(point.x) <= 90 && Mathf.Abs(point.y) <= 35)
                return 0;
            return -1;
        }
    }

    void DrawSeal()
    {
        new SealPrint(Seal, s.night).Mount(view.Q("seal"));
    }

    void InspectSeal()
    {
        var seal = view.Q("seal");

        var next = view.Q<Button>("next");
        var print = new SealPrint(Seal, s.night);
        print.Mount(seal);

        new SealPrint(0, s.night).Mount(view.Q("seal-sample"));

        var loupe = view.Q("loupe");
        var glass = view.Q("seal-lens");
        var parchment = Resources.Load<Texture2D>("Watercolor/paper");
        Text("heading", "Осмотр печати");
        Text("sub", $"Рецепт № {14 + s.visitor:000}");
        Text("caption", "Ищите сколы и изломы под лупой.");
        Text("stars", s.night % 2 == 1 ? "Две звезды" : "Четыре звезды");
        Text("feedback", "Перетащите лупу и проверьте три части печати.");
        next.text = "Осмотрено 0 из 3";
        next.SetEnabled(false);

        bool defectFound = false;
        int count = 0;
        var inspected = new bool[3];

        const float zoom = 2;

        Vector2 focus = Vector2.zero;
        Vector2 press = Vector2.zero;
        Vector2 origin = Vector2.zero;
        int pointer = -1;
        bool dragged = false;
        bool onGlass = false;

        glass.generateVisualContent += ctx => print.DrawLens(ctx, parchment, focus, zoom);

        void MoveLens(Vector2 offset)
        {
            focus = Vector2.ClampMagnitude(offset, 158);
            loupe.style.translate = new Translate(focus.x, focus.y);
            glass.MarkDirtyRepaint();
        }

        // Use the fixed seal as the coordinate space even while the loupe moves.
        Vector2 Position(Vector3 world) => seal.WorldToLocal(world) - seal.contentRect.center;

        MoveLens(new Vector2(49, -24));
        loupe.RegisterCallback<PointerDownEvent>(e =>
        {
            if (busy || defectFound || pointer != -1 || e.button != 0)
                return;
            pointer = e.pointerId;
            press = Position(e.position);
            origin = focus;
            dragged = false;
            onGlass = e.target == glass && Vector2.Distance(press, focus) < 73;
            loupe.CapturePointer(pointer);
            e.StopPropagation();
        });

        void Drag(Vector2 delta)
        {
            if (delta.sqrMagnitude > 16)
                dragged = true;
            if (dragged)
                MoveLens(origin + delta);
        }

        loupe.RegisterCallback<PointerMoveEvent>(e =>
        {
            if (e.pointerId == pointer)
                Drag(Position(e.position) - press);
        });
        loupe.RegisterCallback<PointerUpEvent>(e =>
        {
            if (e.pointerId != pointer)
                return;
            Vector2 release = Position(e.position);
            Drag(release - press);
            pointer = -1;
            loupe.ReleasePointer(e.pointerId);
            if (!dragged && onGlass && !busy && !defectFound)
                InspectPoint(focus + (release - focus) / zoom);
        });
        loupe.RegisterCallback<PointerCaptureOutEvent>(e =>
        {
            if (e.pointerId == pointer)
                pointer = -1;
        });
        loupe.RegisterCallback<PointerCancelEvent>(e =>
        {
            if (e.pointerId != pointer)
                return;
            pointer = -1;
            loupe.ReleasePointer(e.pointerId);
        });

        void ReportDefect(int flaw)
        {
            defectFound = true;
            string[] reasons = { "Зазубрина на крыле", "Скол на луче звезды", "Излом обводки" };
            Text("mark" + flaw, "×");
            view.Q("mark" + flaw).AddToClassList("danger");
            loupe.AddToClassList("found");
            Text("caption", reasons[flaw]);
            Text("heading", "Печать поддельная");
            Text("feedback", "Дефект подтверждён. Откажите в приготовлении.");
            view.Q("feedback").AddToClassList("danger");
            next.RemoveFromClassList("secondary");
            next.RemoveFromClassList("primary");
            next.AddToClassList("danger");
            next.text = "Оформить отказ";
            next.SetEnabled(true);
        }

        void InspectPoint(Vector2 point)
        {
            int flaw = print.FindFlaw(point);
            if (flaw >= 0)
            {
                MoveLens(point);
                ReportDefect(flaw);
                return;
            }

            int part = print.PartAt(point);
            if (part < 0)
            {
                Text("feedback", "Нажмите на мышь, звезду или кольцо.");
                return;
            }
            if (!inspected[part])
            {
                inspected[part] = true;
                Text("mark" + part, "✓");
                next.text = $"Осмотрено {++count} из 3";
            }
            if (count < 3)
                Text("feedback", "Сравните оставшиеся детали с образцом.");
            else
            {
                Text("feedback", $"Можно перепроверить. Штраф за подделку — {ForgeryFine} монет.");
                next.RemoveFromClassList("secondary");
                next.AddToClassList("primary");
                next.text = "К приготовлению";
                next.SetEnabled(true);
            }
        }
        Btn("next", () =>
        {
            if (!defectFound && count < 3)
                return;
            if (defectFound)
            {
                s.refusals++;
                Go("result");
            }
            else
            {
                s.verified = true;
                Go("alchemy");
            }
        });
        Btn("back", () => Go("recipe"));
    }
}

