using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // Город и повтор: правила движения, гоночный круг и точность записи.
    public class CityTests
    {
        private static City Load()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/ProvingGround.unity");
            return Object.FindFirstObjectByType<City>();
        }

        [Test]
        public void LightsNeverLetBothStreetsGo()
        {
            float half = TrafficLights.Cycle * 0.5f;
            int green = 0;
            for (float t = 0f; t < TrafficLights.Cycle; t += 0.1f)
            {
                TrafficLights.Signal z = TrafficLights.At(t), x = TrafficLights.At(Mathf.Repeat(t - half, TrafficLights.Cycle));
                Assert.IsTrue(z == TrafficLights.Signal.Red || x == TrafficLights.Signal.Red, $"на {t:0.0} с обе улицы едут");
                if (z == TrafficLights.Signal.Green) green++;
            }
            Assert.Greater(green, 100, "зелёного почти нет");
        }

        [Test]
        public void ReturnPutsTheCarOnItsOwnLane()
        {
            City city = Load();
            foreach (Vector3 facing in City.Ways)
                foreach (Vector3 from in new[] { city.Node(1, 1) + new Vector3(3f, 0f, 45f), city.Node(3, 2) + new Vector3(-40f, 0f, 2f), city.Node(0, 0) + new Vector3(-20f, 0f, -20f) })
                {
                    city.NearestLane(from, facing, out Vector3 place, out Quaternion rotation);
                    Assert.IsTrue(city.Contains(place));
                    Vector3 forward = rotation * Vector3.forward, right = rotation * Vector3.right;
                    float street = Mathf.Abs(forward.x) > 0.5f ? city.zs.Min(z => Mathf.Abs(place.z - z)) : city.xs.Min(x => Mathf.Abs(place.x - x));
                    Assert.AreEqual(City.LaneOffset(0), street, 0.01f, "не на полосе");
                    // Справа от машины край дороги, а не середина: движение правостороннее.
                    float axis = Mathf.Abs(forward.x) > 0.5f ? city.zs.OrderBy(z => Mathf.Abs(place.z - z)).First() - place.z : city.xs.OrderBy(x => Mathf.Abs(place.x - x)).First() - place.x;
                    float side = Mathf.Abs(forward.x) > 0.5f ? right.z : right.x;
                    Assert.Less(axis * side, 0f, "встречная полоса");
                }
        }

        [Test]
        public void CityCircuitFitsBetweenTheKerbs()
        {
            City city = Load();
            var line = new RacingLine(city.circuit);
            for (int i = 0; i < line.Count; i++)
            {
                Assert.Less(Mathf.Abs(line.offset[i]), city.circuit.width * 0.5f - 1f, $"точка {i}");
                Assert.IsTrue(Physics.Raycast(line.points[i] + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, 1), $"нет дороги в точке {i}");
                Assert.Less(hit.point.y, 0.06f, $"траектория идёт по тротуару в точке {i}");
            }
        }

        [Test]
        public void EverythingIsConnected()
        {
            City city = Load();
            var session = Object.FindFirstObjectByType<GameSession>();
            foreach (System.Reflection.FieldInfo field in typeof(GameSession).GetFields())
                if (typeof(Object).IsAssignableFrom(field.FieldType)) Assert.IsNotNull(field.GetValue(session) as Object, field.Name);
            Assert.AreEqual(32, city.traffic.cars.Length);
            foreach (TrafficCar car in city.traffic.cars)
            {
                Assert.AreEqual(4, car.rims.Count(r => r != null), car.name);
                Assert.IsNotNull(car.horn.clip);
            }
        }

        [Test]
        public void ReplayShowsTheCarWhereItWas()
        {
            using var lab = new CarLab(CarLibrary.SilviaS15());
            Vehicle car = lab.car;
            lab.Run(3f, () => { car.throttle = 1f; car.steer = 3f; });
            CarFrame a = car.Record();
            lab.Run(0.0199f, null);
            Vector3 middle = car.Body.position;
            float spin = car.Wheels[2].spinAngle, compression = car.Wheels[2].compression;
            lab.Run(0.0199f, null);
            CarFrame b = car.Record();
            lab.Run(2f, () => car.brake = 1f);
            car.SetPuppet(true);
            car.Show(a, b, 0.5f, 0.04f);
            Assert.Less(Vector3.Distance(middle, car.transform.position), 0.02f, "место");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(spin, car.Wheels[2].spinAngle)), 6f, "поворот колеса");
            Assert.AreEqual(compression, car.Wheels[2].compression, 0.004f, "подвеска");
            Assert.AreEqual(a.rpm, car.Powertrain.Rpm, 250f, "обороты");
        }

        [Test]
        public void TeleportIsNotSmoothed()
        {
            Assert.IsTrue(ReplayMath.Jumped(Vector3.zero, new Vector3(30f, 0f, 0f), 20f, 0.04f));
            Assert.IsFalse(ReplayMath.Jumped(Vector3.zero, new Vector3(2.4f, 0f, 0f), 60f, 0.04f));
        }
    }
}
