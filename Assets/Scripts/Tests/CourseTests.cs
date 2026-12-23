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

        [TestCase("track"), TestCase("city"), TestCase("rally"), TestCase("pass"), TestCase("forest"), TestCase("cityring")]
        public void RoadIsWholeAndClear(string id)
        {
            Course course = Load(id);
            TrackPath path = course.path;
            Assert.IsNotNull(path);
            for (int i = 0; i < path.points.Length; i++)
            {
                Vector3 middle = path.Point(i), side = path.Side(i);
                foreach (float across in new[] { -0.35f, 0f, 0.35f })
                {
                    Vector3 spot = middle + side * (across * path.width);
                    Assert.IsTrue(Physics.Raycast(spot + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 6f, 1, QueryTriggerInteraction.Ignore), $"{id}: нет дороги в точке {i}, {spot}");
                    Assert.AreEqual(middle.y, hit.point.y, across == 0f ? 0.25f : 0.8f, $"{id}: ступенька в точке {i}, {spot}, попали в {hit.collider.name}");
                }
                Collider[] things = Physics.OverlapBox(middle + Vector3.up * 1.6f, new Vector3(path.width * 0.38f, 0.7f, 1.5f), Quaternion.LookRotation(path.Direction(i)), 1, QueryTriggerInteraction.Ignore);
                Assert.IsEmpty(things.Where(t => !(t is TerrainCollider) && !t.GetComponent<Surface>()).Select(t => t.name), $"{id}: помеха на дороге в точке {i}, {middle}");
            }
        }

        [TestCase("pass", 5000f, 12, 28f), TestCase("forest", 3800f, 10, 32f), TestCase("cityring", 3500f, 10, 40f)]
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
