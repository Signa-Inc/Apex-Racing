using System;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ApexRacing
{
    // Пишет повтор в MP4. Время игры идёт ровными шагами по 1/30 секунды, поэтому видео плавное,
    // даже если компьютер рисует медленнее, а звук берётся из того же шага и не расходится с картинкой.
    [DefaultExecutionOrder(1000)]
    public class VideoExport : MonoBehaviour
    {
        public const int Fps = 30, Width = 1920, Height = 1080;

        public GameSession session;
        public bool Active { get; private set; }
        public bool Live { get; private set; }                 // игрок сам переключает камеры и машины
        public float Seconds { get; private set; }             // сколько уже записано
        public string LastFile { get; private set; }

        private Mp4Writer writer;
        private RenderTexture target;
        private Texture2D picture;
        private byte[] pixels, pcm = new byte[0];
        private Action<string> done;
        private int channels, skip;
        private bool sound;
        private int vsync, frameCap;

        public bool Begin(bool live, Action<string> finished)
        {
            if (Active || !session.replay.IsOpen) return false;
            done = finished;
            Live = live;
            try
            {
                Directory.CreateDirectory(GalleryFiles.Videos);
                LastFile = Path.Combine(GalleryFiles.Videos, GalleryFiles.NewName() + ".mp4");
                int rate = AudioSettings.outputSampleRate;
                writer = new Mp4Writer(LastFile, Width, Height, Fps, rate);
                AudioSpeakerMode mode = AudioSettings.speakerMode;
                channels = mode == AudioSpeakerMode.Mono ? 1 : mode == AudioSpeakerMode.Stereo ? 2 : 0;
            }
            catch (Exception problem)
            {
                Release();
                finished?.Invoke("Видео не записать: " + problem.Message);
                return false;
            }
            target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            picture = new Texture2D(Width, Height, TextureFormat.BGRA32, false);
            pixels = new byte[Width * Height * 4];
            session.chaseCamera.GetComponent<Camera>().aspect = Width / (float)Height;
            // За шторой экран не нужен: кадр рисуется один раз, только в файл.
            session.chaseCamera.GetComponent<Camera>().enabled = live;
            session.replay.Restart();
            // Пока пишем, кадры не ждут монитора: видео готовится быстрее.
            (vsync, frameCap) = (QualitySettings.vSyncCount, Application.targetFrameRate);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = 1f / Fps;
            sound = AudioRenderer.Start();
            Capturing = sound;
            peak = 0f;
            Seconds = 0f;
            skip = 1;
            Active = true;
            return true;
        }

        private float peak;
        public static volatile bool Capturing;       // звук сейчас уходит в запись

        private void LateUpdate()
        {
            if (!Active) return;
            try
            {
                if (skip > 0) { skip--; DrainSound(false); return; }
                bool ended = !session.replay.Playing && session.replay.At >= session.replay.CutTo - 0.001f;
                bool write = session.replay.Playing || ended;
                if (write) Frame();
                DrainSound(write);
                if (ended) Finish();
            }
            catch (Exception problem)
            {
                Cancel("Запись видео прервалась: " + problem.Message);
            }
        }

        private void Frame()
        {
            Camera view = session.chaseCamera.GetComponent<Camera>();
            var request = new RenderPipeline.StandardRequest { destination = target };
            RenderPipeline.SubmitRenderRequest(view, request);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = old;
            picture.GetRawTextureData<byte>().CopyTo(pixels);
            if (Seconds == 0f) GalleryFiles.SaveThumb(LastFile, view);
            writer.AddFrame(pixels);
            Seconds += 1f / Fps;
        }

        private void DrainSound(bool write)
        {
            if (!sound) return;
            int count = AudioRenderer.GetSampleCountForCaptureFrame();
            if (count <= 0) return;
            int wide = channels > 0 ? channels : Mathf.Max(2, DriverChannels());
            using var buffer = new NativeArray<float>(count * wide, Allocator.Temp);
            if (!AudioRenderer.Render(buffer) || !write) return;
            for (int i = 0; i < buffer.Length; i++) peak = Mathf.Max(peak, Mathf.Abs(buffer[i]));
            if (pcm.Length < count * 4) pcm = new byte[count * 4];
            for (int i = 0; i < count; i++)
                for (int side = 0; side < 2; side++)
                {
                    short value = (short)(Mathf.Clamp(buffer[i * wide + Mathf.Min(side, wide - 1)], -1f, 1f) * 32767f);
                    pcm[i * 4 + side * 2] = (byte)value;
                    pcm[i * 4 + side * 2 + 1] = (byte)(value >> 8);
                }
            writer.AddSound(pcm, count * 4);
        }

        private static int DriverChannels() => AudioSettings.speakerMode == AudioSpeakerMode.Quad ? 4 : AudioSettings.speakerMode == AudioSpeakerMode.Mode5point1 ? 6
            : AudioSettings.speakerMode == AudioSpeakerMode.Mode7point1 ? 8 : 2;

        // Сохранить то, что уже записано.
        public void Finish()
        {
            if (!Active) return;
            string message;
            try
            {
                writer.Finish();
                message = Seconds > 0f ? "Видео сохранено: Видео\\Full Lock. Оно есть и в «Галерее»" : "Записывать было нечего";
            }
            catch (Exception problem) { message = "Видео не сохранилось: " + problem.Message; }
            bool empty = Seconds <= 0f;
            Debug.Log($"[VIDEO] {Seconds:0.0} с, звук до {peak:0.000}, пауза {AudioListener.pause}, громкость {AudioListener.volume:0.00}, каналов {(channels > 0 ? channels : DriverChannels())}, {AudioSettings.outputSampleRate} Гц");
            Release();
            if (empty) TryDelete();
            done?.Invoke(message);
        }

        public void Cancel(string message = "Запись отменена")
        {
            if (!Active) return;
            Release();
            TryDelete();
            done?.Invoke(message);
        }

        private void TryDelete()
        {
            try { if (LastFile != null) GalleryFiles.Delete(LastFile); }
            catch (IOException) { }
            LastFile = null;
        }

        private void Release()
        {
            if (Active) (QualitySettings.vSyncCount, Application.targetFrameRate) = (vsync, frameCap);
            Active = false;
            writer?.Dispose();
            writer = null;
            Capturing = false;
            if (sound) AudioRenderer.Stop();
            sound = false;
            Time.captureDeltaTime = 0f;
            // Игру могли закрыть прямо во время записи: камеры тогда уже нет.
            if (session != null && session.chaseCamera != null && session.chaseCamera.TryGetComponent(out Camera lens))
            {
                lens.ResetAspect();
                lens.enabled = true;
            }
            if (target != null) { target.Release(); Destroy(target); }
            if (picture != null) Destroy(picture);
        }

        private void OnDestroy() => Cancel();
    }
}
