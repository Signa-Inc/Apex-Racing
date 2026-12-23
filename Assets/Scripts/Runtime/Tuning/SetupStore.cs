using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ApexRacing
{
    // Свои конфиги лежат отдельными файлами JSON: их можно скопировать на другой компьютер или прислать другу.
    public static class SetupStore
    {
        public const int MaxNameLength = 24;
        private const string LastFile = "_last.json";
        private static string folder;

        public static string Folder
        {
            get => folder ??= Path.Combine(Application.persistentDataPath, "Setups");
            set => folder = value;
        }

        // У каждой машины своя папка. Конфиги первой лежат в общей: так они лежали, когда машина была одна.
        public static string Car { get; set; } = "s15";
        private static string CarFolder => Car == "s15" ? Folder : Path.Combine(Folder, Car);

        public static List<CarSetup> LoadAll()
        {
            var setups = new List<CarSetup>();
            if (!Directory.Exists(CarFolder)) return setups;
            string[] files;
            try
            {
                files = Directory.GetFiles(CarFolder, "*.json");
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не удалось открыть папку конфигов: {error.Message}");
                return setups;
            }
            foreach (string file in files)
            {
                if (string.Equals(Path.GetFileName(file), LastFile, StringComparison.OrdinalIgnoreCase)) continue;
                CarSetup setup = Read(file);
                if (setup == null) continue;
                setup.name = Path.GetFileNameWithoutExtension(file); // имя файла главнее: его могли переименовать
                setups.Add(setup);
            }
            setups.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.CurrentCultureIgnoreCase));
            return setups;
        }

        public static bool Save(CarSetup setup) => Write(PathOf(setup.name), setup);

        // Удаляет ровно тот файл, который показан в списке, даже если его переименовали вручную.
        public static bool Delete(string name)
        {
            if (string.IsNullOrEmpty(name) || Path.GetFileName(name) != name
                || string.Equals(name + ".json", LastFile, StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                File.Delete(Path.Combine(CarFolder, name + ".json"));
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не удалось удалить конфиг: {error.Message}");
                return false;
            }
        }

        // Последняя настройка: с ней игра запускается в следующий раз.
        public static void SaveLast(CarSetup setup) => Write(Path.Combine(CarFolder, LastFile), setup);
        public static CarSetup LoadLast() => Read(Path.Combine(CarFolder, LastFile));

        // Убирает из имени то, что нельзя использовать в имени файла.
        public static string CleanName(string name)
        {
            var clean = new System.Text.StringBuilder();
            foreach (char letter in name ?? "")
                if (letter >= ' ' && Array.IndexOf(Path.GetInvalidFileNameChars(), letter) < 0) clean.Append(letter);
            string result = clean.ToString().Trim(' ', '.', '_');
            if (result.Length > MaxNameLength) result = result.Substring(0, MaxNameLength).Trim(' ', '.', '_');
            string upper = result.ToUpperInvariant();
            bool reserved = upper == "CON" || upper == "PRN" || upper == "AUX" || upper == "NUL"
                            || upper.Length == 4 && (upper.StartsWith("COM") || upper.StartsWith("LPT")) && char.IsDigit(upper[3]);
            return result == "" || reserved ? "Мой конфиг" : result;
        }

        private static string PathOf(string name) => Path.Combine(CarFolder, CleanName(name) + ".json");

        private static CarSetup Read(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var setup = JsonUtility.FromJson<CarSetup>(File.ReadAllText(file));
                if (setup == null) return null;
                setup.values ??= new List<CarSetup.Value>();
                setup.look ??= new CarLook();
                if (string.IsNullOrEmpty(setup.name)) setup.name = "Мой конфиг";
                return setup;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Не удалось прочитать конфиг {file}: {error.Message}");
                KeepBroken(file);
                return null;
            }
        }

        // Испорченный файл откладываем в сторону: новое сохранение его не затрёт, и значения можно будет спасти руками.
        private static void KeepBroken(string file)
        {
            try { File.Copy(file, file + ".broken", true); }
            catch (Exception error) { Debug.LogWarning(error.Message); }
        }

        // Сначала пишем рядом, потом подменяем: если компьютер выключится посередине, старый файл уцелеет.
        private static bool Write(string file, CarSetup setup)
        {
            try
            {
                Directory.CreateDirectory(CarFolder);
                string draft = file + ".tmp";
                File.WriteAllText(draft, JsonUtility.ToJson(setup, true));
                if (File.Exists(file)) File.Replace(draft, file, null);
                else File.Move(draft, file);
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Не удалось сохранить конфиг {file}: {error.Message}");
                return false;
            }
        }
    }
}
