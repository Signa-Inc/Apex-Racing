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
            style.overflow = Overflow.Hidden;
            face = new VisualElement { pickingMode = PickingMode.Ignore };
            Place(face, 0f, 0f, 0f, 0f);
            face.generateVisualContent += Draw;
            Add(face);
        }

        public void Refresh()
        {
            bool on = GameOptions.ShowMap;
            style.visibility = on && !session.race.ShowResults && session.race.Kind != RaceKind.Drag ? Visibility.Visible : Visibility.Hidden;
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
            bool wide = area == Area.Ground || area == Area.Rally;
            float reach = Mathf.Lerp(wide ? 190f : 120f, wide ? 330f : 200f, session.car.SpeedKmh / 200f);
            scale = Size * 0.5f / reach;
            pen.lineJoin = LineJoin.Round;
            pen.lineCap = LineCap.Round;

            RaceControl race = session.race;
            City city = session.city;
            // Около города видны и улицы, и дорога к полигону.
            if (area == Area.City || race.Kind == RaceKind.None && city.Contains(center, 330f))
            {
                Street(pen, new Vector3(City.LinkFrom, 0f, City.LinkZ), new Vector3(city.xs[0], 0f, City.LinkZ));
                foreach (float x in city.xs) Street(pen, new Vector3(x, 0f, city.zs[0]), new Vector3(x, 0f, city.zs[city.zs.Length - 1]));
                foreach (float z in city.zs) Street(pen, new Vector3(city.xs[0], 0f, z), new Vector3(city.xs[city.xs.Length - 1], 0f, z));
                if (race.Kind != RaceKind.None) Loop(pen, city.circuit, Paper, 5f);
            }
            if (area != Area.City || race.Kind == RaceKind.None && center.x < city.xs[0])
            {
                Loop(pen, session.rally.path, race.Kind != RaceKind.None && race.InRally ? Paper : Road, Mathf.Max(4f, session.rally.path.width * scale));
                Loop(pen, session.path, race.Kind != RaceKind.None && !race.InRally ? Paper : Road, Mathf.Max(4f, session.path.width * scale));
                Loop(pen, session.driftCourse.Path, Road, Mathf.Max(4f, session.driftCourse.Path.width * scale));
            }

            if (race.Kind == RaceKind.None)
                foreach (TrafficCar other in city.traffic.cars)
                    if (other.gameObject.activeSelf) Dot(pen, other.transform.position, 3f, Other);
            if (race.Kind != RaceKind.None)
                foreach (Vehicle rival in race.rivals)
                    if (rival.gameObject.activeSelf) Dot(pen, rival.transform.position, 5f, Accent);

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

        private void Street(Painter2D pen, Vector3 from, Vector3 to)
        {
            pen.strokeColor = Faint;
            pen.lineWidth = Mathf.Max(4f, City.RoadHalf * 2f * scale);
            pen.BeginPath();
            pen.MoveTo(Spot(from));
            pen.LineTo(Spot(to));
            pen.Stroke();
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
            if (spot.x > -9f && spot.y > -9f && spot.x < Size + 9f && spot.y < Size + 9f) Dot(pen, spot, radius, color);
        }

        // Рисуем только ту часть трассы, которая попадает на карту.
        private void Loop(Painter2D pen, TrackPath path, Color color, float width)
        {
            int step = Mathf.Max(1, Mathf.RoundToInt(8f / path.spacing));
            pen.strokeColor = color;
            pen.lineWidth = width;
            line.Clear();
            for (int i = 0; i <= path.points.Length + step - 1; i += step)
            {
                Vector2 spot = Spot(path.Point(i));
                bool near = spot.x > -40f && spot.y > -40f && spot.x < Size + 40f && spot.y < Size + 40f;
                if (near) line.Add(spot);
                if (near && i + step <= path.points.Length + step - 1) continue;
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
}
