using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Один результат. Полей хватает, чтобы без изменений отправить его в общую таблицу на сервере.
    [Serializable]
    public class RecordEntry
    {
        public string id;                    // свой у каждого результата: повторная отправка не создаст второй
        public string player, mode, course, car, setup, version, when;
        public bool arcade;                  // аркада и реализм — разные таблицы
        public float value;                  // секунды, а в дрифте очки
    }

    // Где лежат результаты. Сейчас это файл, для сетевой игры понадобится ещё одна такая же реализация поверх сервера.
    public interface IRecordStore
    {
        void Add(RecordEntry entry);
        List<RecordEntry> Top(string mode, string course, bool arcade, int count);
    }

    // Общий вход для всех рекордов игры: заезды отдают результат сюда и не знают, куда он попадёт дальше.
    public static class RecordBook
    {
        public const string Lap = "lap", Drag = "drag", Drift = "drift";
        public const int NameLength = 16;
        private const string PlayerKey = "player-name";

        private static IRecordStore store;
        public static IRecordStore Store { get => store ??= new LocalRecords(); set => store = value; }

        public static string Player
        {
            get => DemoRun.Active ? "Гонщик" : PlayerPrefs.GetString(PlayerKey, "Гонщик");
            set
            {
                string name = Clean(value);
                if (!DemoRun.Active) PlayerPrefs.SetString(PlayerKey, name);
            }
        }

        public static string Clean(string name)
        {
            name = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (name.Length > NameLength) name = name.Substring(0, NameLength).Trim();
            return name == "" ? "Гонщик" : name;
        }

        // На круге и в драге лучше меньшее, в дрифте большее.
        public static bool Better(string mode, float a, float b) => mode == Drift ? a > b : a < b;

        public static void Submit(string mode, string course, string car, string setup, float value)
        {
            if (!(value > 0f) || float.IsInfinity(value)) return;
            Store.Add(new RecordEntry
            {
                id = Guid.NewGuid().ToString("N"), player = Player, mode = mode, course = course, car = car, setup = setup, arcade = GameOptions.Arcade, value = value,
                version = Application.version, when = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
            });
        }
    }

    // Лучшие результаты на этом компьютере: по одному на гонщика, место и машину.
    public class LocalRecords : IRecordStore
    {
        [Serializable]
        private class Data { public List<RecordEntry> entries = new List<RecordEntry>(); }

        private readonly Data data;
        private static string Folder => Path.Combine(SetupStore.Folder, "Records");
        private static string FilePath => Path.Combine(Folder, "book.json");

        public LocalRecords()
        {
            try
            {
                if (File.Exists(FilePath)) data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Не удалось прочитать книгу рекордов: {error.Message}");
            }
            if (data?.entries != null)
            {
                data.entries.RemoveAll(e => e == null || !(e.value > 0f));
                return;
            }
            data = new Data();
            ImportOld();
        }

        // Рекорды прежних версий: круги лежали по файлу на трассу и машину, дрифт отдельно.
        private void ImportOld()
        {
            if (!Directory.Exists(Folder)) return;
            foreach (string file in Directory.GetFiles(Folder, "*.lap"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                string[] parts = name.Split('-');
                TrackRecord old = parts.Length < 2 ? null : TrackRecords.Load(name);
                if (old != null) Keep(Old(RecordBook.Lap, parts[1], parts[0], old.setup, old.time, parts.Length > 2, file));
            }
            Write();

            static RecordEntry Old(string mode, string course, string car, string setup, float value, bool arcade, string file) => new RecordEntry
            {
                id = Guid.NewGuid().ToString("N"), player = RecordBook.Player, mode = mode, course = course, car = car, setup = setup, arcade = arcade, value = value,
                version = "", when = File.GetLastWriteTimeUtc(file).ToString("yyyy-MM-ddTHH:mm:ssZ")
            };
        }

        public void Add(RecordEntry entry)
        {
            if (Keep(entry)) Write();
        }

        private bool Keep(RecordEntry entry)
        {
            RecordEntry old = data.entries.Find(e => e.player == entry.player && e.mode == entry.mode && e.course == entry.course && e.car == entry.car && e.arcade == entry.arcade);
            if (old != null && !RecordBook.Better(entry.mode, entry.value, old.value)) return false;
            data.entries.Remove(old);
            data.entries.Add(entry);
            return true;
        }

        public List<RecordEntry> Top(string mode, string course, bool arcade, int count)
        {
            IEnumerable<RecordEntry> found = data.entries.Where(e => e.mode == mode && e.course == course && e.arcade == arcade);
            return (mode == RecordBook.Drift ? found.OrderByDescending(e => e.value) : found.OrderBy(e => e.value)).Take(count).ToList();
        }

        private void Write()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string draft = FilePath + ".tmp";
                File.WriteAllText(draft, JsonUtility.ToJson(data));
                if (File.Exists(FilePath)) File.Replace(draft, FilePath, null);
                else File.Move(draft, FilePath);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не удалось сохранить книгу рекордов: {error.Message}");
            }
        }
    }
}
