using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace ApexRacing.Tests
{
    // Звуки в сборке сжаты. Моторы играют по кругу, поэтому сжатие не должно ни менять звук, ни щёлкать на стыке.
    public class SoundTests
    {
        private static float[] Source(string path, out int channels)
        {
            byte[] file = File.ReadAllBytes(path);
            int at = 12, bits = 0, format = 0;
            channels = 0;
            while (true)
            {
                string name = System.Text.Encoding.ASCII.GetString(file, at, 4);
                int size = BitConverter.ToInt32(file, at + 4);
                at += 8;
                if (name == "fmt ")
                {
                    format = BitConverter.ToInt16(file, at);
                    channels = BitConverter.ToInt16(file, at + 2);
                    bits = BitConverter.ToInt16(file, at + 14);
                }
                if (name == "data")
                {
                    Assert.AreEqual(16, bits, path + ", формат " + format);
                    var samples = new float[Mathf.Min(size, file.Length - at) / 2];
                    for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(file, at + i * 2) / 32768f;
                    return samples;
                }
                at += size + (size & 1);
            }
        }

        [Test]
        public void CompressedSoundsKeepTheirShapeAndLoop()
        {
            double worst = 0;
            string worstName = "";
            var bad = new System.Collections.Generic.List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Art/Audio" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".wav")) continue;
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                float[] source = Source(path, out int channels);
                Assert.AreEqual(channels, clip.channels, path);
                Assert.AreEqual(source.Length / channels, clip.samples, 0, path + ": длина изменилась, круг собьётся");
                var played = new float[source.Length];
                Assert.IsTrue(clip.LoadAudioData() && clip.GetData(played, 0), path);

                double error = 0, power = 1e-9, step = 0;
                for (int i = 0; i < source.Length; i++)
                {
                    error += (played[i] - source[i]) * (played[i] - source[i]);
                    power += source[i] * source[i];
                    if (i >= channels) step = Math.Max(step, Math.Abs(played[i] - played[i - channels]));
                }
                double noise = Math.Sqrt(error / power), seam = Math.Abs(played[0] - played[played.Length - channels]);
                double own = Math.Abs(source[0] - source[source.Length - channels]);
                if (noise > worst) (worst, worstName) = (noise, path);
                if (noise >= 0.2) bad.Add($"{path}: звук изменился на {noise * 100:0}%");
                if (seam > Math.Max(own + 0.03, step)) bad.Add(path + ": щелчок на стыке");
            }
            Debug.Log($"[INFO] сильнее всего изменился {worstName}: {worst * 100:0.0}% от громкости");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
