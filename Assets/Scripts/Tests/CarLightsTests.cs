using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    public class CarLightsTests
    {
        [Test]
        public void BeamStartsBeyondTheBumper()
        {
            var car = new GameObject("Car");
            try
            {
                car.transform.SetPositionAndRotation(new Vector3(12f, 4f, -23f), Quaternion.Euler(5f, 72f, -8f));
                var shell = new GameObject("Shell").transform;
                shell.SetParent(car.transform, false);
                shell.localPosition = Vector3.down * 0.05f;
                var bumper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bumper.transform.SetParent(shell, false);
                bumper.transform.localPosition = Vector3.forward * 2f;
                bumper.transform.localScale = new Vector3(0.6f, 0.5f, 1.8f);
                bumper.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                var light = new GameObject("Headlight").AddComponent<Light>();
                light.transform.SetParent(shell, false);
                light.transform.localPosition = new Vector3(-0.7f, 0.65f, 1.75f);
                light.type = LightType.Spot;

                Light beam = CarLights.Make(light, car.transform);
                Vector3 position = beam.transform.localPosition;
                Assert.That(position.z, Is.InRange(2.31f, 2.35f));
                Assert.That(position.x, Is.Zero);
                Assert.That(position.y, Is.EqualTo(0.6f).Within(0.001f));
                Assert.That(light.transform.localPosition.z, Is.EqualTo(1.75f));
            }
            finally
            {
                Object.DestroyImmediate(car);
            }
        }
    }
}
