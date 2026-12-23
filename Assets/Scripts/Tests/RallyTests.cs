using NUnit.Framework;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Ралли: машина прыгает с гребня и остаётся на колёсах, штурман верно называет повороты.
    public class RallyTests
    {
        [TestCase("s15", 110f)]
        [TestCase("s15", 150f)]
        [TestCase("r34", 140f)]
        [TestCase("p911", 140f)]
        public void LandsOnItsWheels(string id, float kmh)
        {
            CarInfo info = CarLibrary.Find(id);
            using var lab = new CarLab(info.Presets[5].Build(info.Stock));
            // Гребень 2 м высотой и 50 м длиной поперёк пути.
            var points = new Vector3[2 * 51];
            var triangles = new int[50 * 6];
            float start = lab.car.transform.position.z + 40f;
            for (int i = 0; i <= 50; i++)
                for (int k = 0; k < 2; k++) points[i * 2 + k] = new Vector3(k * 30f - 15f, 0.02f + 1f - Mathf.Cos(i / 50f * Mathf.PI * 2f), start + i);
            for (int i = 0; i < 50; i++)
                new[] { i * 2, i * 2 + 2, i * 2 + 1, i * 2 + 1, i * 2 + 2, i * 2 + 3 }.CopyTo(triangles, i * 6);
            var crest = new GameObject("Crest").AddComponent<MeshCollider>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(crest.gameObject, lab.car.gameObject.scene);
            var mesh = new Mesh { vertices = points, triangles = triangles };
            mesh.RecalculateNormals();
            crest.sharedMesh = mesh;
            Physics.SyncTransforms();
            lab.car.PlaceRolling(lab.car.transform.position, Quaternion.identity, kmh / 3.6f);
            float air = 0f, worst = 0f;
            lab.Run(6f, () =>
            {
                lab.HoldSpeed(kmh / 3.6f);
                if (lab.car.GroundedWheels == 0) air += CarLab.Dt;
                worst = Mathf.Max(worst, Vector3.Angle(lab.car.transform.up, Vector3.up));
            });
            Debug.Log($"[PASSPORT] прыжок {id} {kmh:0} км/ч: в воздухе {air:0.00} с, наибольший наклон {worst:0}°");
            Assert.That(air, Is.GreaterThan(0.1f));
            Assert.That(worst, Is.LessThan(30f));
            Assert.That(lab.car.GroundedWheels, Is.EqualTo(4));
            Assert.That(Mathf.Abs(lab.car.SlipAngle), Is.LessThan(8f));
        }

        [TestCase(25f, 1)]
        [TestCase(60f, 3)]
        [TestCase(200f, 6)]
        public void NoteMatchesTheRadius(float radius, int grade) => Assert.That(Rally.Grade(radius), Is.EqualTo(grade));
    }
}
