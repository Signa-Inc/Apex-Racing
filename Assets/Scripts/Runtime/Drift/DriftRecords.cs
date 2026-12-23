using System;
using System.IO;
using UnityEngine;

namespace ApexRacing
{
    // Лучший заезд. Лежит в своей папке рядом с конфигами, чтобы не попасть в их список.
    public static class DriftRecords
    {
        [Serializable]
        private class Data { public float best; }

        private static string FilePath => Path.Combine(SetupStore.Folder, "Records", "drift.json");

        public static float Load()
        {
            try
            {
                return File.Exists(FilePath) ? JsonUtility.FromJson<Data>(File.ReadAllText(FilePath)).best : 0f;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Не удалось прочитать рекорд: {error.Message}");
                return 0f;
            }
        }

        public static void Save(float best)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string draft = FilePath + ".tmp";
                File.WriteAllText(draft, JsonUtility.ToJson(new Data { best = best }));
                if (File.Exists(FilePath)) File.Replace(draft, FilePath, null);
                else File.Move(draft, FilePath);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не удалось сохранить рекорд: {error.Message}");
            }
        }
    }
}
