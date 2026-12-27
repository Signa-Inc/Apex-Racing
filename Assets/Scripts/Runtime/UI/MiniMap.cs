using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Круглая карта: дорога вокруг машины, соперники и направление. Вверху всегда то, что впереди.
    public class MiniMap : VisualElement
    {
        private const float Size = 230f;
        public static readonly Color Ghost = new Color(0.45f, 0.8f, 1f);
        private static readonly Color Road = new Color(0.925f, 0.914f, 0.886f, 0.5f), Faint = new Color(0.925f, 0.914f, 0.886f, 0.22f), Other = new Color(0.925f, 0.914f, 0.886f, 0.8f);

        private readonly GameSession session;
        private readonly VisualElement face;
        private readonly List<Vector2> line = new List<Vector2>();
        private Vector3 center;
        private Quaternion turn;
        private float scale;                       // точек экрана на метр

        public MiniMap(GameSession session)
        {
            this.session = session;
            name = "mini-map";
            pickingMode = PickingMode.Ignore;
            Place(this, left: 36f, bottom: 96f);
            style.width = style.height = Size;
            Round(this, Size * 0.5f);
            style.backgroundColor = Panel;
            // Круглой маской не обрезаем: на некоторых видеокартах она не работает, и улицы лезут через весь экран. Всё лишнее отсекает сам рисунок.
            face = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(face, 0f, 0f, 0f, 0f);
            face.generateVisualContent += Draw;
            Add(face);
        }

        public void Refresh()
        {
            bool on = GameOptions.ShowMap && !session.race.ShowResults && session.race.Kind != RaceKind.Drag;
            style.visibility = on ? Visibility.Visible : Visibility.Hidden;
            if (on) face.MarkDirtyRepaint();
        }

        private Vector2 Spot(Vector3 world)
        {
            Vector3 local = turn * (world - center);
            return new Vector2(Size * 0.5f + local.x * scale, Size * 0.62f - local.z * scale);   // машина чуть ниже середины: вперёд видно дальше
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D pen = context.painter2D;
            Transform car = session.car.transform;
            center = car.position;
            turn = Quaternion.Inverse(Quaternion.Euler(0f, car.eulerAngles.y, 0f));
            Area area = session.Place;
            // Чем быстрее едем, тем дальше видно.
            bool wide = area != Area.City && area != Area.Drift;
            float reach = Mathf.Lerp(wide ? 190f : 120f, wide ? 330f : 200f, session.car.SpeedKmh / 200f);
            scale = Size * 0.5f / reach;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Butt;

            RaceControl race = session.race;
            City city = session.city;
            // Около города видны и улицы, и дорога к полигону.
            if (area == Area.City || race.Kind == RaceKind.None && city.Contains(center, 330f))
            {
                Street(pen, new Vector3(City.LinkFrom, 0f, City.LinkZ), new Vector3(city.xs[0], 0f, City.LinkZ));
                foreach (float x in city.xs) Street(pen, new Vector3(x, 0f, city.zs[0]), new Vector3(x, 0f, city.zs[city.zs.Length - 1]));
                foreach (float z in city.zs) Street(pen, new Vector3(city.xs[0], 0f, z), new Vector3(city.xs[city.xs.Length - 1], 0f, z));
                if (race.Kind != RaceKind.None && (race.InCity || race.Path.Run)) Loop(pen, race.Path, Paper, 5f);
            }
            if (area != Area.City || race.Kind == RaceKind.None && !city.Contains(center, -60f))
            {
                foreach (TrackPath link in session.links) Loop(pen, link, Road, Mathf.Max(4f, link.width * scale));
                foreach (Course course in session.courses)
                    if (!course.InCity) Loop(pen, course.path, race.Kind != RaceKind.None && race.Path == course.path ? Paper : Road, Mathf.Max(4f, course.path.width * scale));
                if (race.Kind == RaceKind.Circuit && race.Path.Run) Loop(pen, race.Path, Paper, Mathf.Max(4f, race.Path.width * scale));
                Loop(pen, session.dragway, Road, Mathf.Max(4f, session.dragway.width * scale));
                Loop(pen, session.driftCourse.Path, race.Kind == RaceKind.Drift ? Paper : Road, Mathf.Max(4f, session.driftCourse.Path.width * scale));
            }

            if (race.Kind == RaceKind.None)
                foreach (TrafficCar other in city.traffic.cars)
                    if (other.gameObject.activeSelf) Dot(pen, other.transform.position, 3f, Other);
            if (race.Kind != RaceKind.None)
                foreach (Vehicle rival in race.rivals)
                    if (rival.gameObject.activeSelf) Dot(pen, rival.transform.position, 5f, Accent);

            // Призрак лучшего круга, того же голубого цвета, что и на трассе.
            if (race.Trial != null && race.ghost.gameObject.activeSelf) Dot(pen, race.ghost.transform.position, 5f, Ghost);

            Checkpoints gates = race.Kind == RaceKind.None ? null : GateFlags.Current(race);
            if (gates != null && gates.Missed) Goal(pen, gates.Target.place);

            // Места с карты мира. Выбранная цель видна всегда: если она далеко, прижимается к краю.
            if (race.Kind == RaceKind.None)
            {
                foreach (MapPlace place in session.Places)
                    if (place != session.Target) Dot(pen, place.position, 5f, Accent);
                if (session.Target != null) Goal(pen, session.Target.position);
            }

            // Игрок: стрелка вверх.
            Vector2 me = Spot(center);
            pen.fillColor = Paper;
            pen.BeginPath();
            pen.MoveTo(me + new Vector2(0f, -11f));
            pen.LineTo(me + new Vector2(8f, 9f));
            pen.LineTo(me + new Vector2(0f, 4f));
            pen.LineTo(me + new Vector2(-8f, 9f));
            pen.ClosePath();
            pen.Fill();
        }

        private void Goal(Painter2D pen, Vector3 world)
        {
            Vector2 middle = Vector2.one * (Size * 0.5f), way = Spot(world) - middle;
            Vector2 spot = middle + Vector2.ClampMagnitude(way, Size * 0.5f - 13f);
            Dot(pen, spot, 10f, Paper);
            Dot(pen, spot, 6.5f, Accent);
        }

        private void Street(Painter2D pen, Vector3 from, Vector3 to)
        {
            pen.strokeColor = Faint;
            pen.lineWidth = Mathf.Max(4f, City.RoadHalf * 2f * scale);
            Vector2 a = Spot(from), b = Spot(to);
            if (!CutToFace(ref a, ref b, pen.lineWidth * 0.3f + 2f)) return;        // края широкой улицы тоже внутри
            pen.BeginPath();
            pen.MoveTo(a);
            pen.LineTo(b);
            pen.Stroke();
        }

        // Оставляет от отрезка только то, что внутри круга карты. false — весь отрезок снаружи.
        public static bool CutToFace(ref Vector2 a, ref Vector2 b, float margin = 0f)
        {
            const float middle = Size * 0.5f;
            float radius = middle - margin;
            float lo = middle - radius, hi = middle + radius;      // отрезок целиком за краем круга — дальше не считаем
            if (a.x < lo && b.x < lo || a.x > hi && b.x > hi || a.y < lo && b.y < lo || a.y > hi && b.y > hi) return false;
            Vector2 from = a - Vector2.one * middle, way = b - a;
            float length = way.sqrMagnitude;
            if (length < 1e-6f) return from.sqrMagnitude < radius * radius;
            float half = Vector2.Dot(from, way) / length, rest = half * half - (from.sqrMagnitude - radius * radius) / length;
            if (rest <= 0f) return false;
            rest = Mathf.Sqrt(rest);
            float enter = Mathf.Max(0f, -half - rest), leave = Mathf.Min(1f, -half + rest);
            if (enter >= leave) return false;
            Vector2 start = a;
            a = start + way * enter;
            b = start + way * leave;
            return true;
        }

        private static void Dot(Painter2D pen, Vector2 place, float radius, Color color)
        {
            pen.fillColor = color;
            pen.BeginPath();
            pen.Arc(place, radius, 0f, 360f);
            pen.Fill();
        }

        private void Dot(Painter2D pen, Vector3 world, float radius, Color color)
        {
            Vector2 spot = Spot(world);
            if ((spot - Vector2.one * (Size * 0.5f)).magnitude < Size * 0.5f - radius) Dot(pen, spot, radius, color);
        }

        // Рисуем только ту часть трассы, которая попадает на карту.
        private void Loop(Painter2D pen, TrackPath path, Color color, float width)
        {
            int step = Mathf.Max(1, Mathf.RoundToInt(8f / path.spacing));
            pen.strokeColor = color;
            pen.lineWidth = width;
            line.Clear();
            Vector2 last = Spot(path.Point(0));
            for (int i = step; i <= path.points.Length + step - 1; i += step)
            {
                Vector2 next = Spot(path.Point(i)), a = last, b = next;
                bool seen = CutToFace(ref a, ref b, width * 0.3f + 2f);
                if (seen)
                {
                    if (line.Count == 0) line.Add(a);
                    line.Add(b);
                }
                if (!seen || b != next) Finish(pen);       // дорога вышла за край карты
                last = next;
            }
            Finish(pen);
        }

        private void Finish(Painter2D pen)
        {
            if (line.Count > 1)
            {
                pen.BeginPath();
                pen.MoveTo(line[0]);
                for (int k = 1; k < line.Count; k++) pen.LineTo(line[k]);
                pen.Stroke();
            }
            line.Clear();
        }
    }
}
