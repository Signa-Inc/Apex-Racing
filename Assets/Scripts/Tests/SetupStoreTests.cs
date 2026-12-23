using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ApexRacing.Tests
{
    // Сохранения игрока: ничего не теряется и не затирается.
    public class SetupStoreTests
    {
        // У каждой машины свои конфиги, а конфиги первой лежат там же, где лежали раньше.
        [Test]
        public void CarsKeepSetupsApart()
        {
            try
            {
                SetupStore.Save(new CarSetup { name = "Мой" });
                SetupStore.Car = "supra";
                Assert.That(SetupStore.LoadAll(), Is.Empty);
                SetupStore.Save(new CarSetup { name = "Супра" });
                Assert.That(SetupStore.LoadAll()[0].name, Is.EqualTo("Супра"));
                SetupStore.Car = "s15";
                Assert.That(SetupStore.LoadAll().Count, Is.EqualTo(1));
                Assert.That(File.Exists(Path.Combine(SetupStore.Folder, "Мой.json")));
            }
            finally
            {
                SetupStore.Car = "s15";
            }
        }

        private string oldFolder;

        [SetUp]
        public void UseTemporaryFolder()
        {
            oldFolder = SetupStore.Folder;
            SetupStore.Folder = Path.Combine(Path.GetTempPath(), "ApexRacingTests", System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void RemoveTemporaryFolder()
        {
            if (Directory.Exists(SetupStore.Folder)) Directory.Delete(SetupStore.Folder, true);
            SetupStore.Folder = oldFolder;
        }

        [Test]
        public void SavedSetupComesBackTheSame()
        {
            CarSetup setup = SetupLibrary.Presets[2].Copy("Мой дрифт: 1/2");
            setup.look.paint = new Color(0.3f, 0.1f, 0.7f);
            Assert.That(SetupStore.Save(setup));
            Assert.That(SetupStore.Save(setup), "второе сохранение поверх первого");
            CarSetup loaded = SetupStore.LoadAll()[0];
            Assert.That(loaded.name, Is.EqualTo("Мой дрифт 12"));
            Assert.That(loaded.SameTuning(setup, CarLibrary.SilviaS15()));
            Assert.That(loaded.look.paint, Is.EqualTo(setup.look.paint));
        }

        [Test]
        public void BrokenFileIsKeptAside()
        {
            Directory.CreateDirectory(SetupStore.Folder);
            string file = Path.Combine(SetupStore.Folder, "_last.json");
            File.WriteAllText(file, "{ \"name\": \"Гонка\", \"values\": [ { \"id\"");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Не удалось прочитать"));
            Assert.That(SetupStore.LoadLast(), Is.Null);
            SetupStore.SaveLast(SetupLibrary.Stock());
            Assert.That(File.ReadAllText(file + ".broken"), Does.Contain("Гонка"));
        }

        [Test]
        public void DeleteRemovesExactlyTheShownFile()
        {
            SetupStore.Save(new CarSetup { name = "Race" });
            File.Copy(Path.Combine(SetupStore.Folder, "Race.json"), Path.Combine(SetupStore.Folder, "_Race.json"));
            Assert.That(SetupStore.Delete("_Race"));
            Assert.That(File.Exists(Path.Combine(SetupStore.Folder, "Race.json")));
            Assert.That(SetupStore.Delete("../Race"), Is.False);
            Assert.That(SetupStore.Delete("_last"), Is.False);
        }

        [TestCase("CON", "Мой конфиг")]
        [TestCase("  ", "Мой конфиг")]
        [TestCase("a<b>:c", "abc")]
        [TestCase("Очень длинное название конфига", "Очень длинное название к")]
        public void NamesAreSafeForFiles(string typed, string expected) =>
            Assert.That(SetupStore.CleanName(typed), Is.EqualTo(expected));
    }
}
