using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // Все трассы: дорога без дыр и ступенек, на ней ничего не стоит, на новых картах есть настоящие крутые повороты.
    public class CourseTests
    {
        private static Course Load(string id)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            // Машины стоят на старте, проверяем саму дорогу.
            foreach (Rigidbody car in Object.FindObjectsByType<Rigidbody>(FindObjectsInactive.Include, FindObjectsSortMode.None)) car.gameObject.SetActive(false);
            Physics.SyncTransforms();
            return Object.FindFirstObjectByType<GameSession>().courses.First(c => c.id == id);
        }

        [TestCase("track"), TestCase("city"), TestCase("rally"), TestCase("pass"), TestCase("forest"), TestCase("cityring"), TestCase("country")]
        public void RoadIsWholeAndClear(string id) => Check(Load(id).path, id, 0);

        // Полотно лежит ровно по всей ширине: ни провалов к краю, ни торчащей земли. На скорости такая ямка подбрасывает машину.
        [Test]
        public void SurfaceIsLevelAcrossTheRoad()
        {
            Load("track");
            GameSession game = Object.FindFirstObjectByType<GameSession>();
            foreach (TrackPath path in game.courses.Select(c => c.path).Concat(game.links).Distinct())
                for (int i = 0; i < (path.open ? path.points.Length - 1 : path.points.Length); i++)
                    foreach (float side in new[] { -0.8f, -0.4f, 0f, 0.4f, 0.8f })
                    {
                        Vector3 p = path.Point(i) + path.Side(i) * (path.width * 0.5f * side);
                        Assert.That(Physics.Raycast(p + Vector3.up, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore), $"{path.name}, точка {i}: дыра");
                        Assert.That(Mathf.Abs(hit.point.y - p.y), Is.LessThan(0.2f), $"{path.name}, точка {i} {p}, сбоку {side}: {hit.collider.name}");
                    }
        }

        // Дороги между местами: последние метры лежат на чужом полотне, там стыки проверяем мягче.
        [Test]
        public void ConnectingRoadsAreWholeAndClear()
        {
            Load("track");
            TrackPath[] links = Object.FindFirstObjectByType<GameSession>().links;
            Assert.AreEqual(7, links.Length);
            foreach (TrackPath link in links)
            {
                Assert.IsTrue(link.open);
                Check(link, link.name, 2);
            }
            TrackPath strip = Object.FindFirstObjectByType<GameSession>().dragway;
            Assert.IsTrue(strip.open);
            Assert.Greater(strip.points.Length * strip.spacing, 2200f);
            Check(strip, strip.name, 2);
        }

        [Test]
        public void EveryPlaceOnTheMapStandsOnARoad()
        {
            Load("track");
            var session = Object.FindFirstObjectByType<GameSession>();
            MapPlace[] places = MapPlace.Collect(session);
            CollectionAssert.AllItemsAreUnique(places.Select(p => p.id));
            CollectionAssert.IsSubsetOf(new[] { "country", "rally", "drag", "drift", "garage", "story-town", "story-drift" }, places.Select(p => p.id));
            foreach (MapPlace place in places)
                Assert.IsTrue(Physics.Raycast(place.position + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f, 1, QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<Surface>(), place.id);
        }

        // Дороги сходятся только на съездах: нигде больше полотно одной не лежит на полотне другой.
        [Test]
        public void RoadsMeetOnlyAtJunctions()
        {
            Load("track");
            var session = Object.FindFirstObjectByType<GameSession>();
            TrackPath[] all = session.courses.Select(c => c.path).Append(session.driftCourse.Path).Append(session.dragway).Concat(session.links).Distinct().ToArray();
            var ends = session.links.SelectMany(l => new[] { l.points[0], l.points[l.points.Length - 1] }).ToArray();
            var wrong = new System.Collections.Generic.List<string>();
            foreach (TrackPath path in all)
            {
                string last = null;
                int together = 0;
                for (int i = 0; i < path.points.Length; i++)
                {
                    Vector3 middle = path.Point(i), side = path.Side(i);
                    if (ends.Any(e => Vector3.Distance(e, middle) < 22f)) continue;
                    bool shared = false;
                    foreach (float across in new[] { -0.5f, -0.25f, 0f, 0.25f, 0.5f })
                    {
                        Vector3 spot = middle + side * (across * path.width);
                        Collider[] under = Physics.RaycastAll(spot + Vector3.up * 2.5f, Vector3.down, 4.5f, 1, QueryTriggerInteraction.Ignore)
                            .Where(h => h.collider.GetComponent<Surface>()).Select(h => h.collider).ToArray();
                        // Своя дорога лежит кусками и на своей обочине, круги по городу — на его улицах.
                        string[] roads = under.Select(c => c.name).Where(n => n != "Land" && n != "Sidewalks" && !n.EndsWith("Verge") && !n.EndsWith("Kerbs")).Distinct().OrderBy(n => n).ToArray();
                        if (roads.Length < 2) continue;
                        shared = true;
                        last = $"{path.name} {i}: {string.Join(" + ", roads)}, место {spot}";
                    }
                    // Съезд занимает несколько метров. Всё, что длиннее, — дороги лежат одна на другой.
                    together = shared ? together + 1 : 0;
                    if (together == 5) wrong.Add(last);
                }
            }
            Assert.IsEmpty(wrong);
        }

        private static void Check(TrackPath path, string id, int skip)
        {
            Assert.IsNotNull(path);
            for (int i = skip; i < path.points.Length - skip; i++)
            {
                Vector3 middle = path.Point(i), side = path.Side(i);
                foreach (float across in new[] { -0.35f, 0f, 0.35f })
                {
                    Vector3 spot = middle + side * (across * path.width);
                    Assert.IsTrue(Physics.Raycast(spot + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f, 1, QueryTriggerInteraction.Ignore), $"{id}: нет дороги в точке {i}, {spot}");
                    Assert.AreEqual(middle.y, hit.point.y, across == 0f ? 0.25f : 0.8f, $"{id}: ступенька в точке {i}, {spot}, попали в {hit.collider.name}");
                }
                Collider[] things = Physics.OverlapBox(middle + Vector3.up * 1.6f, new Vector3(path.width * 0.38f, 0.7f, 1.5f), Quaternion.LookRotation(path.Direction(i)), 1, QueryTriggerInteraction.Ignore);
                Assert.IsEmpty(things.Where(t => !(t is TerrainCollider) && !t.GetComponent<Surface>() && !t.GetComponentInParent<DragTree>()).Select(t => t.name), $"{id}: помеха на дороге в точке {i}, {middle}");
            }
        }

        [TestCase("pass", 5000f, 12, 28f), TestCase("forest", 3800f, 10, 32f), TestCase("cityring", 3500f, 10, 40f), TestCase("country", 2700f, 5, 45f)]
        public void NewMapsAreLongAndTwisty(string id, float length, int bends, float radius)
        {
            Course course = Load(id);
            Assert.Greater(course.Length, length);
            int count = 0;
            bool inside = false;
            for (int i = 0; i < course.path.points.Length; i++)
            {
                bool sharp = Mathf.Abs(course.path.Curvature(i)) > 1f / radius;
                if (sharp && !inside) count++;
                inside = sharp;
            }
            Assert.GreaterOrEqual(count, bends, $"крутых поворотов круче {radius} м");
        }
    }
}
