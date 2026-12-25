using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Проверки сами шагают физикой, а редактор пишет этот режим в настройки проекта. Оборвалась проверка — и в сборке машины стоят.
    [SetUpFixture]
    public class PhysicsGuard
    {
        [OneTimeSetUp, OneTimeTearDown]
        public void Restore() => Physics.simulationMode = SimulationMode.FixedUpdate;
    }
}
