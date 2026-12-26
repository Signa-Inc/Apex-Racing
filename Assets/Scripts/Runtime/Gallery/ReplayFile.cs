using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace ApexRacing
{
    // Повтор, сохранённый в игре: кто ехал, где, и вся запись. Смотреть можно с любой камеры.
    public class ReplayFile
    {
        public const int Version = 1;

        [Serializable]
        public class Who
        {
            public int slot;             // 0 — игрок, дальше соперники по порядку
            public string car, name, setup, look;
        }

        [Serializable]
        public class Head
        {
            public int version = Version, area, day, race, dragLength, frames;
            public string place;
            public float seconds;
            public List<Who> cars = new List<Who>();
        }

        public Head head = new Head();
        public CarFrame[][] cars;            // [машина из head.cars][кадр]
        public TrafficFrame[][] traffic;     // [машина потока][кадр]
        public float[] clocks;
        public int[] lamps;

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var file = File.Create(path);
            using var writer = new BinaryWriter(file);
            writer.Write(JsonUtility.ToJson(head));          // описание не сжато: список читает только его
            using var zip = new GZipStream(file, System.IO.Compression.CompressionLevel.Fastest);
            using var data = new BinaryWriter(zip);
            foreach (CarFrame[] one in cars) foreach (CarFrame frame in one) Write(data, frame);
            data.Write(traffic.Length);
            foreach (TrafficFrame[] one in traffic)
                foreach (TrafficFrame t in one)
                {
                    data.Write(t.on);
                    if (!t.on) continue;
                    data.Write(t.loose); data.Write(t.braking);
                    Write(data, t.position); Write(data, t.rotation);
                    data.Write(t.speed); data.Write(t.steer);
                }
            foreach (float clock in clocks) data.Write(clock);
            foreach (int lamp in lamps) data.Write(lamp);
        }

        public static Head ReadHead(string path)
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            return JsonUtility.FromJson<Head>(reader.ReadString());
        }

        public static ReplayFile Load(string path)
        {
            var result = new ReplayFile();
            using var file = File.OpenRead(path);
            using var reader = new BinaryReader(file);
            result.head = JsonUtility.FromJson<Head>(reader.ReadString());
            if (result.head.version != Version) throw new InvalidDataException("повтор от другой версии игры");
            using var zip = new GZipStream(file, CompressionMode.Decompress);
            using var data = new BinaryReader(zip);
            int frames = result.head.frames;
            result.cars = new CarFrame[result.head.cars.Count][];
            for (int i = 0; i < result.cars.Length; i++)
            {
                result.cars[i] = new CarFrame[frames];
                for (int f = 0; f < frames; f++) result.cars[i][f] = ReadCar(data);
            }
            result.traffic = new TrafficFrame[data.ReadInt32()][];
            for (int i = 0; i < result.traffic.Length; i++)
            {
                result.traffic[i] = new TrafficFrame[frames];
                for (int f = 0; f < frames; f++)
                {
                    if (!data.ReadBoolean()) continue;
                    result.traffic[i][f] = new TrafficFrame
                    {
                        on = true, loose = data.ReadBoolean(), braking = data.ReadBoolean(),
                        position = ReadVector(data), rotation = ReadRotation(data), speed = data.ReadSingle(), steer = data.ReadSingle()
                    };
                }
            }
            result.clocks = new float[frames];
            for (int f = 0; f < frames; f++) result.clocks[f] = data.ReadSingle();
            result.lamps = new int[frames];
            for (int f = 0; f < frames; f++) result.lamps[f] = data.ReadInt32();
            return result;
        }

        private static void Write(BinaryWriter data, CarFrame c)
        {
            data.Write(c.on);
            if (!c.on) return;
            Write(data, c.position); Write(data, c.velocity); Write(data, c.angular); Write(data, c.rotation);
            data.Write(c.throttle); data.Write(c.brake); data.Write(c.handbrake); data.Write(c.rpm); data.Write(c.boost); data.Write(c.torque); data.Write(c.discHeat);
            data.Write(c.gear); data.Write(c.nitro);
            for (int i = 0; i < 4; i++)
            {
                CarFrame.WheelFrame w = c.Wheel(i);
                data.Write(w.compression); data.Write(w.steer); data.Write(w.spin); data.Write(w.angle);
                data.Write(w.slip); data.Write(w.slide); data.Write(w.load); data.Write(w.grip); data.Write(w.grounded);
            }
        }

        private static CarFrame ReadCar(BinaryReader data)
        {
            var c = new CarFrame();
            if (!data.ReadBoolean()) return c;
            c.on = true;
            c.position = ReadVector(data); c.velocity = ReadVector(data); c.angular = ReadVector(data); c.rotation = ReadRotation(data);
            c.throttle = data.ReadSingle(); c.brake = data.ReadSingle(); c.handbrake = data.ReadSingle(); c.rpm = data.ReadSingle();
            c.boost = data.ReadSingle(); c.torque = data.ReadSingle(); c.discHeat = data.ReadSingle();
            c.gear = data.ReadInt32(); c.nitro = data.ReadBoolean();
            for (int i = 0; i < 4; i++)
                c.SetWheel(i, new CarFrame.WheelFrame
                {
                    compression = data.ReadSingle(), steer = data.ReadSingle(), spin = data.ReadSingle(), angle = data.ReadSingle(),
                    slip = data.ReadSingle(), slide = data.ReadSingle(), load = data.ReadSingle(), grip = data.ReadSingle(), grounded = data.ReadBoolean()
                });
            return c;
        }

        private static void Write(BinaryWriter data, Vector3 v) { data.Write(v.x); data.Write(v.y); data.Write(v.z); }
        private static void Write(BinaryWriter data, Quaternion q) { data.Write(q.x); data.Write(q.y); data.Write(q.z); data.Write(q.w); }
        private static Vector3 ReadVector(BinaryReader data) => new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
        private static Quaternion ReadRotation(BinaryReader data) => new Quaternion(data.ReadSingle(), data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
    }
}
