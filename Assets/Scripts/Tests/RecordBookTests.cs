using System.IO;
using System.Linq;
using NUnit.Framework;

namespace ApexRacing.Tests
{
    // Книга рекордов: основа общей таблицы для сетевой игры.
    public class RecordBookTests
    {
        private string oldFolder;

        [SetUp]
        public void OwnFolder()
        {
            oldFolder = SetupStore.Folder;
            SetupStore.Folder = Path.Combine(Path.GetTempPath(), "ApexRacingTests", System.Guid.NewGuid().ToString("N"));
            RecordBook.Store = null;
        }

        [TearDown]
        public void Clean()
        {
            if (Directory.Exists(SetupStore.Folder)) Directory.Delete(SetupStore.Folder, true);
            SetupStore.Folder = oldFolder;
            RecordBook.Store = null;
        }

        [Test]
        public void OnlyTheBestResultOfACarStays()
        {
            RecordBook.Submit(RecordBook.Lap, "ring", "s15", "Сток", 92f);
            RecordBook.Submit(RecordBook.Lap, "ring", "s15", "Кольцо", 90f);
            RecordBook.Submit(RecordBook.Lap, "ring", "s15", "Кольцо", 95f);
            RecordBook.Submit(RecordBook.Lap, "ring", "r34", "Сток", 88f);
            RecordBook.Submit(RecordBook.Lap, "ring", "ae86", "Сток", 0f);
            RecordBook.Submit(RecordBook.Drift, "drift", "s15", "Дрифт", 5000f);
            RecordBook.Submit(RecordBook.Drift, "drift", "s15", "Дрифт", 7000f);
            RecordBook.Submit(RecordBook.Drift, "drift", "s15", "Дрифт", 6000f);
            RecordBook.Store = null;              // как после перезапуска игры
            CollectionAssert.AreEqual(new[] { 88f, 90f }, RecordBook.Store.Top(RecordBook.Lap, "ring", GameOptions.Arcade, 10).Select(e => e.value));
            CollectionAssert.AreEqual(new[] { 7000f }, RecordBook.Store.Top(RecordBook.Drift, "drift", GameOptions.Arcade, 10).Select(e => e.value));
            Assert.IsEmpty(RecordBook.Store.Top(RecordBook.Lap, "ring", !GameOptions.Arcade, 10), "аркада и реализм не смешиваются");
            RecordEntry best = RecordBook.Store.Top(RecordBook.Lap, "ring", GameOptions.Arcade, 1)[0];
            Assert.AreEqual(32, best.id.Length);
            StringAssert.EndsWith("Z", best.when);
        }

        [Test]
        public void BrokenBookDoesNotStopTheGame()
        {
            Directory.CreateDirectory(Path.Combine(SetupStore.Folder, "Records"));
            File.WriteAllText(Path.Combine(SetupStore.Folder, "Records", "book.json"), "{ мусор");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("книгу рекордов"));
            RecordBook.Submit(RecordBook.Drag, "strip", "s15", "Сток", 12f);
            Assert.AreEqual(1, RecordBook.Store.Top(RecordBook.Drag, "strip", GameOptions.Arcade, 5).Count);
        }

        [TestCase("  Вася  ", "Вася"), TestCase("", "Гонщик"), TestCase(null, "Гонщик"), TestCase("Очень-очень длинное имя", "Очень-очень длин")]
        public void NamesAreTidied(string typed, string kept) => Assert.AreEqual(kept, RecordBook.Clean(typed));
    }
}
