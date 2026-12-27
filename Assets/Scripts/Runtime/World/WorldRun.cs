using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Длинный заезд через весь мир: лес, дрифт-трасса, полигон, город, поля с деревней и подъём на перевал.
    // Новых дорог нет: путь собран из тех, что уже стоят в сцене. Поэтому сцену ради него пересобирать не нужно.
    public static class WorldRun
    {
        public const string Id = "valley";
        private const float Step = 4f, Behind = 60f, After = 700f;      // м: шаг точек, место для решётки и дорога за финишем

        // Метры от старта, где начинается каждое место: здесь сворачивают те, кто провожал игрока.
        public class Marks { public float track, city, country, pass; }
        public static Marks Places { get; private set; }

        public static Course Make(GameSession session)
        {
            TrackPath Of(string id) => Array.Find(session.courses, c => c.id == id).path;
            TrackPath Link(string id) => Array.Find(session.links, l => l.name.StartsWith(id, StringComparison.OrdinalIgnoreCase));
            Course woods = Array.Find(session.courses, c => c.id == "forest");
            TrackPath forest = woods.path, track = Of("track"), country = Of("country"), pass = Of("pass"), drift = session.driftCourse.Path;
            TrackPath grove = Link("grove"), south = Link("south"), field = Link("field");
            City city = session.city;

            var way = new Line();
            // Лес: от стартовой прямой до съезда.
            int start = forest.NearestIndex(woods.StartLine);
            way.Along(forest, start - Mathf.RoundToInt(Behind / forest.spacing), forest.NearestIndex(End(grove, forest)), 1);
            way.Turn(13f);
            way.Along(grove, grove.NearestIndex(End(grove, forest)), grove.NearestIndex(End(grove, drift)));
            way.Turn(15f);
            // Дрифт-трасса, площадка и длинная прямая полигона.
            int gate = drift.NearestIndex(new Vector3(-320f, 0f, 0f));
            way.Along(drift, drift.NearestIndex(End(grove, drift)), gate, 1);
            way.Turn(16f);
            way.To(new Vector3(-45f, 0f, 3f));
            way.To(new Vector3(0f, 0f, 3f));
            way.Turn(34f);
            Vector3 exit = new Vector3(City.LinkFrom, 0f, City.LinkZ);
            way.Along(track, track.NearestIndex(new Vector3(0f, 0f, 0f)), track.NearestIndex(exit), -1);
            float onTrack = way.Length;
            way.Turn(18f);
            // Город: через деловой центр к южному выезду.
            int west = city.WestGate;
            way.To(new Vector3(city.xs[0], 0f, City.LinkZ));
            float inCity = way.Length;
            foreach ((int i, int j) in new[] { (3, west), (3, west - 2), (5, west - 2), (5, west - 4), (7, west - 4) })
            {
                way.To(city.Node(i, j));
                way.Turn(15f);
            }
            Vector3 meet = End(south, country);
            way.Along(south, south.NearestIndex(city.Node(7, 0)), south.NearestIndex(meet));
            float inFields = way.Length;
            way.Turn(13f);
            // Поля: дальней стороной, через деревню.
            Vector3 leave = End(field, country);
            int from = country.NearestIndex(meet);
            way.Along(country, from, country.NearestIndex(leave), Vector3.Dot(country.Direction(from), Vector3.right) > 0f ? 1 : -1);
            way.Turn(13f);
            way.Along(field, field.NearestIndex(leave), field.NearestIndex(End(field, pass)));
            float onPass = way.Length;
            way.Turn(13f);
            // Перевал: серпантином вверх. Финиш на самом верху, дальше спуск, чтобы было где остановиться.
            int foot = pass.NearestIndex(End(field, pass)), top = 0;
            for (int i = 0; i < pass.points.Length; i++) if (pass.points[i].y > pass.points[top].y) top = i;
            int climb = Vector3.Dot(pass.Direction(foot), Vector3.back) > 0f ? 1 : -1;
            way.Along(pass, foot, top, climb);
            float finish = way.Length;
            way.Along(pass, top, top + climb * Mathf.RoundToInt(After / pass.spacing), climb);

            var path = new GameObject("World Run Path").AddComponent<TrackPath>();
            path.points = way.Resample(Step);
            path.spacing = Step;
            path.width = 8f;                                    // самая узкая дорога на пути
            path.open = true;
            path.begin = Mathf.RoundToInt(Behind / Step);
            path.finish = Mathf.RoundToInt(finish * way.Shrink / Step);
            float At(float length) => length * way.Shrink - Behind;
            Places = new Marks { track = At(onTrack), city = At(inCity), country = At(inFields), pass = At(onPass) };
            return new Course { id = Id, area = Area.Pass, title = "Вся долина", about = "Лес, полигон, город, поля и подъём на перевал", path = path, startLine = path.Point(path.begin) };
        }

        // Тот конец съезда, который ближе к этой дороге.
        private static Vector3 End(TrackPath link, TrackPath road)
        {
            Vector3 a = link.points[0], b = link.points[link.points.Length - 1];
            return Vector3.Distance(road.Point(road.NearestIndex(a)), a) < Vector3.Distance(road.Point(road.NearestIndex(b)), b) ? a : b;
        }

        // Ломаная, у которой углы на развилках скруглены.
        private class Line
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<(int at, float cut)> turns = new List<(int, float)>();
            public float Length { get; private set; }
            public float Shrink { get; private set; } = 1f;         // скруглённые углы короче ломаной

            public void To(Vector3 p)
            {
                if (points.Count > 0)
                {
                    Vector3 last = points[points.Count - 1];
                    float far = Vector3.Distance(last, p);
                    if (far < 0.5f) return;
                    for (float d = Step; d < far; d += Step) points.Add(Vector3.Lerp(last, p, d / far));      // длинные отрезки тоже по точкам
                    Length += far;
                }
                points.Add(p);
            }

            public void Along(TrackPath path, int from, int to, int way = 0)
            {
                if (way == 0) way = to > from ? 1 : -1;
                int count = path.points.Length;
                if (!path.open)
                {
                    from = (from % count + count) % count;
                    to = (to % count + count) % count;
                }
                for (int i = from; ; i += way)
                {
                    if (!path.open) i = (i % count + count) % count;
                    To(path.Point(i));
                    if (i == to) break;
                }
            }

            public void Turn(float cut) => turns.Add((points.Count - 1, cut));

            public Vector3[] Resample(float step)
            {
                var smooth = new List<Vector3>();
                int next = 0;
                foreach ((int at, float cut) in turns)
                {
                    int a = at, b = at;
                    while (a > next && Vector3.Distance(points[a], points[at]) < cut) a--;
                    while (b < points.Count - 1 && Vector3.Distance(points[b], points[at]) < cut) b++;
                    Vector3 p = points[at] + (points[a] - points[at]).normalized * cut, q = points[at] + (points[b] - points[at]).normalized * cut;
                    for (int i = next; i <= a; i++) smooth.Add(points[i]);
                    // Угол дороги лежит на пересечении двух прямых: их и касается дуга.
                    for (int k = 0; k <= 12; k++)
                    {
                        float t = k / 12f;
                        smooth.Add(Vector3.Lerp(Vector3.Lerp(p, points[at], t), Vector3.Lerp(points[at], q, t), t));
                    }
                    next = b;
                }
                for (int i = next; i < points.Count; i++) smooth.Add(points[i]);

                float whole = 0f;
                for (int i = 1; i < smooth.Count; i++) whole += Vector3.Distance(smooth[i - 1], smooth[i]);
                Shrink = whole / Length;
                var even = new List<Vector3> { smooth[0] };
                float walked = 0f;
                for (int i = 1; i < smooth.Count; i++)
                {
                    float part = Vector3.Distance(smooth[i - 1], smooth[i]);
                    while (part > 0f && even.Count * step <= walked + part) even.Add(Vector3.Lerp(smooth[i - 1], smooth[i], (even.Count * step - walked) / part));
                    walked += part;
                }
                return even.ToArray();
            }
        }
    }
}
