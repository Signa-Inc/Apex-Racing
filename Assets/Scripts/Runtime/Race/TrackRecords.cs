using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ApexRacing
{
    // Одна точка записи круга.
    public struct GhostPoint
    {
        public float time, distance;
        public Vector3 position;
        public Quaternion rotation;
    }

    // Лучший круг вместе с записью движения: по ней едет призрак.
    public class TrackRecord
    {
        public float time;
        public string setup = "";
        public float[] sectors = new float[LapCounter.Sectors];
        public List<GhostPoint> points = new List<GhostPoint>();

        // Сколько прошло секунд, когда машина-рекордсмен была на этом же месте круга.
        public float TimeAt(float distance)
        {
            int low = 0, high = points.Count - 1;
            if (high < 1) return 0f;
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (points[middle].distance <= distance) low = middle;
                else high = middle;
            }
            float part = Mathf.InverseLerp(points[low].distance, points[high].distance, distance);
            return Mathf.Lerp(points[low].time, points[high].time, part);
        }

        public void PoseAt(float seconds, out Vector3 position, out Quaternion rotation)
        {
            int low = 0, high = points.Count - 1;
            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (points[middle].time <= seconds) low = middle;
                else high = middle;
            }
            float part = Mathf.InverseLerp(points[low].time, points[high].time, seconds);
            position = Vector3.Lerp(points[low].position, points[high].position, part);
            rotation = Quaternion.Slerp(points[low].rotation, points[high].rotation, part);
        }
    }

    // Файлы рекордов: по одному на трассу и машину.
    public static class TrackRecords
    {
        private const int Version = 1;

        private static string FilePath(string name) => Path.Combine(SetupStore.Folder, "Records", name + ".lap");

        public static TrackRecord Load(string name)
        {
            string file = FilePath(name);
            if (!File.Exists(file)) return null;
            try
            {
                using var reader = new BinaryReader(File.OpenRead(file));
                if (reader.ReadInt32() != Version) return null;
                var record = new TrackRecord { time = reader.ReadSingle(), setup = reader.ReadString() };
                for (int i = 0; i < record.sectors.Length; i++) record.sectors[i] = reader.ReadSingle();
                int count = Mathf.Clamp(reader.ReadInt32(), 0, 100000);
                for (int i = 0; i < count; i++)
                    record.points.Add(new GhostPoint
                    {
                        time = reader.ReadSingle(), distance = reader.ReadSingle(),
                        position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()),
                        rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle())
                    });
                return record.time > 0f && count > 1 ? record : null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is FormatException)
            {
                Debug.LogWarning($"Рекорд не прочитан: {error.Message}");
                return null;
            }
        }

        // Получилось ли записать на диск.
        public static bool Save(string name, TrackRecord record)
        {
            string file = FilePath(name), draft = file + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                using (var writer = new BinaryWriter(File.Create(draft)))
                {
                    writer.Write(Version);
                    writer.Write(record.time);
                    writer.Write(record.setup);
                    foreach (float sector in record.sectors) writer.Write(sector);
                    writer.Write(record.points.Count);
                    foreach (GhostPoint point in record.points)
                    {
                        writer.Write(point.time); writer.Write(point.distance);
                        writer.Write(point.position.x); writer.Write(point.position.y); writer.Write(point.position.z);
                        writer.Write(point.rotation.x); writer.Write(point.rotation.y); writer.Write(point.rotation.z); writer.Write(point.rotation.w);
                    }
                }
                if (File.Exists(file)) File.Replace(draft, file, null);
                else File.Move(draft, file);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Рекорд не сохранён: {error.Message}");
                return false;
            }
        }
    }
}
