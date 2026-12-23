using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ApexRacing.Tests
{
    // Полигон для тестов: ровная дорога и машина. Физика идёт быстрее реального времени, без окна игры.
    public sealed class CarLab : IDisposable
    {
        public const float Dt = 0.01f;
        public readonly Vehicle car;
        public float time;
        private readonly SimulationMode oldMode;

        public CarLab(CarSpec spec, float slopeDegrees = 0f)
        {
            oldMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.transform.localScale = new Vector3(1000f, 1f, 12000f);
            Quaternion slope = Quaternion.Euler(-slopeDegrees, 0f, 0f);
            road.transform.SetPositionAndRotation(slope * new Vector3(0f, -0.5f, 0f), slope);

            var carObject = new GameObject("Car", typeof(Rigidbody));
            car = carObject.AddComponent<Vehicle>();
            car.Setup(spec);
            car.Place(slope * new Vector3(0f, 0f, slopeDegrees == 0f ? -5500f : 0f), slope);
            Physics.SyncTransforms();
            Run(1f, () => car.brake = 1f);
            car.brake = 0f;
            time = 0f;
        }

        public void Tick()
        {
            car.Simulate(Dt);
            Physics.Simulate(Dt);
            time += Dt;
        }

        public void Run(float seconds, Action control)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                control?.Invoke();
                Tick();
            }
        }

        public bool RunUntil(Func<bool> done, float limit, Action control)
        {
            for (float t = 0f; t < limit; t += Dt)
            {
                control?.Invoke();
                Tick();
                if (done()) return true;
            }
            return false;
        }

        // Едет с постоянной скоростью: простой регулятор газа.
        public void HoldSpeed(float metersPerSecond)
        {
            float error = metersPerSecond - car.ForwardSpeed;
            car.throttle = Mathf.Clamp01(0.2f + error * 0.5f);
            car.brake = Mathf.Clamp01(-error * 0.2f - 0.2f);
        }

        public void Dispose() => Physics.simulationMode = oldMode;
    }
}
