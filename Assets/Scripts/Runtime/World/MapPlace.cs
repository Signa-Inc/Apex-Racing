using System.Collections.Generic;
using UnityEngine;

namespace ApexRacing
{
    // Место на карте, где что-то начинается: гонка, драг, дрифт или гараж.
    public class MapPlace
    {
        public const float Reach = 9f;               // м: ближе — уже на метке

        public string id, title, about, icon;        // icon — картинка в Resources/Map
        public RaceKind kind;                        // None — гараж или сюжет
        public int story = -1;                       // глава сюжета, которая здесь начинается
        public Course course;
        public Vector3 position;
        public Quaternion facing;

        public string Call => story >= 0 ? "открыть сюжет" : kind == RaceKind.None ? "открыть тюнинг" : "начать заезд";

        public static MapPlace[] Collect(GameSession session)
        {
            var places = new List<MapPlace>();
            foreach (Course course in session.courses)
            {
                int start = course.path.NearestIndex(course.StartLine);
                places.Add(new MapPlace
                {
                    id = course.id, title = course.title, about = course.about, icon = course.Dirt ? "rally" : "race", kind = RaceKind.Circuit, course = course,
                    position = course.path.Point(start), facing = Quaternion.LookRotation(course.path.Direction(start), Vector3.up)
                });
            }
            places.Add(new MapPlace
            {
                id = "drag", title = "Драг-полоса", about = "Один на один по прямой: четверть, половина или целая миля", icon = "drag", kind = RaceKind.Drag,
                position = session.race.startLine + Vector3.back * 26f, facing = Quaternion.identity
            });
            TrackPath drift = session.driftCourse.Path;
            places.Add(new MapPlace
            {
                id = "drift", title = "Дрифт-трасса", about = "Соревнование за очки или спокойная тренировка", icon = "drift", kind = RaceKind.Drift,
                position = drift.Point(-3), facing = Quaternion.LookRotation(drift.Direction(-3), Vector3.up)
            });
            City city = session.city;
            places.Add(new MapPlace
            {
                id = "garage", title = "Гараж", about = "Тюнинг, цвет и смена машины", icon = "garage", kind = RaceKind.None,
                position = city.Node(2, city.WestGate) + new Vector3(-55f, 0f, -City.LaneOffset(1)), facing = Quaternion.LookRotation(Vector3.right)
            });
            // Сюжет: главы начинаются там, где живут их герои.
            places.Add(new MapPlace
            {
                id = "story-town", title = "Сюжет: Приезд", about = "Глава 1. Старый город и команда Арсена", icon = "story", story = 0,
                position = city.Node(5, city.WestGate) + new Vector3(-30f, 0f, -City.LaneOffset(1)), facing = Quaternion.LookRotation(Vector3.right)
            });
            places.Add(new MapPlace
            {
                id = "story-drift", title = "Сюжет: Занос", about = "Глава 2. Дрифт-трасса и компания Лиса", icon = "story", story = 1,
                position = drift.Point(drift.points.Length / 2), facing = Quaternion.LookRotation(drift.Direction(drift.points.Length / 2), Vector3.up)
            });
            AtCourse("story-village", 2, "country", "Сюжет: Земля", "Глава 3. Деревня, холмы и раллисты Семёныча");
            AtCourse("story-strip", 3, "cityring", "Сюжет: Четверть мили", "Глава 4. Промзона и лестница Ноля");
            AtCourse("story-pass", 4, "pass", "Сюжет: Спуск", "Глава 5. Перевал, лес и команда Веры");
            places.Add(new MapPlace
            {
                id = "story-center", title = "Сюжет: Большой город", about = "Глава 6. Деловой центр и клуб Марка", icon = "story", story = 5,
                position = city.Node(5, city.WestGate - 2) + new Vector3(-45f, 0f, -City.LaneOffset(1)), facing = Quaternion.LookRotation(Vector3.right)
            });
            AtCourse("story-equal", 6, "track", "Сюжет: Равные", "Глава 7. Полигон и школа Нины Сергеевны");
            TrackPath strip = session.dragway;
            int beside = strip.points.Length / 4;
            places.Add(new MapPlace
            {
                id = "story-mile", title = "Сюжет: Миля", about = "Глава 8. Драг-полоса и ночная смена", icon = "story", story = 7,
                position = strip.Point(beside), facing = Quaternion.LookRotation(strip.Direction(beside), Vector3.up)
            });
            AtCourse("story-cup", 8, "forest", "Сюжет: На вылет", "Глава 9. Отборочный турнир долины");
            AtCourse("story-final", 9, "pass", "Сюжет: Вся долина", "Глава 10. Хозяин долины", 0.25f);
            return places.ToArray();

            void AtCourse(string id, int chapter, string on, string title, string about, float part = 0.5f)
            {
                TrackPath path = System.Array.Find(session.courses, c => c.id == on).path;
                int half = (int)(path.points.Length * part);
                places.Add(new MapPlace
                {
                    id = id, title = title, about = about, icon = "story", story = chapter,
                    position = path.Point(half), facing = Quaternion.LookRotation(path.Direction(half), Vector3.up)
                });
            }
        }
    }
}
