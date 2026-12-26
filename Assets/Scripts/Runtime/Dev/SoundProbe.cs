using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ApexRacing
{
    // Для проверок без человека: записывает общий звук игры в файл, а в колонки отдаёт тишину.
    [RequireComponent(typeof(AudioListener))]
    public class SoundProbe : MonoBehaviour
    {
        private readonly List<float> samples = new List<float>();
        private int channels = 2;
        private volatile bool recording;

        public void Record()
        {
            lock (samples) samples.Clear();
            recording = true;
        }

        public float Save(string file)
        {
            recording = false;
            float[] copy;
            lock (samples) copy = samples.ToArray();
            using var writer = new BinaryWriter(File.Create(file));
            int rate = AudioSettings.outputSampleRate, bytes = copy.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' }); writer.Write(36 + bytes); writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16); writer.Write((short)1); writer.Write((short)channels); writer.Write(rate); writer.Write(rate * channels * 2);
            writer.Write((short)(channels * 2)); writer.Write((short)16); writer.Write(new[] { 'd', 'a', 't', 'a' }); writer.Write(bytes);
            float peak = 0f;
            foreach (float s in copy)
            {
                peak = Mathf.Max(peak, Mathf.Abs(s));
                writer.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767f));
            }
            return peak;
        }

        private void OnAudioFilterRead(float[] data, int count)
        {
            channels = count;
            if (recording) lock (samples) samples.AddRange(data);
            // Пока пишется видео, звук идёт в запись, а не в колонки: глушить его нельзя, иначе ролик выйдет немым.
            if (!VideoExport.Capturing) System.Array.Clear(data, 0, data.Length);
        }
    }
}
