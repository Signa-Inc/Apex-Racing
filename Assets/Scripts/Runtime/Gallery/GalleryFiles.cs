using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Где лежит всё, что сохранил игрок: снимки, видео и повторы.
    public static class GalleryFiles
    {
        public static string Photos => PhotoMode.Folder;
        public static string Videos => DemoRun.Active ? Path.Combine(Application.temporaryCachePath, "TestVideos")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Full Lock");
        public static string Replays => Path.Combine(DemoRun.Active ? Application.temporaryCachePath : Application.persistentDataPath, "Replays");
        private static string Thumbs => Path.Combine(DemoRun.Active ? Application.temporaryCachePath : Application.persistentDataPath, "Thumbs");

        public static string NewName() => $"Full Lock {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
        public static string ThumbOf(string file) => Path.Combine(Thumbs, Path.GetFileName(file) + ".png");

        public static FileInfo[] List(string folder, string pattern) =>
            Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles(pattern).OrderByDescending(f => f.LastWriteTime).ToArray() : new FileInfo[0];

        // Маленькая картинка для списка из того, что сейчас видит камера.
        public static void SaveThumb(string file, Camera view)
        {
            var target = new RenderTexture(320, 180, 24, RenderTextureFormat.ARGB32);
            var request = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target };
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(view, request);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(320, 180, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, 320, 180), 0, 0);
            RenderTexture.active = old;
            Directory.CreateDirectory(Thumbs);
            File.WriteAllBytes(ThumbOf(file), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
            target.Release();
            UnityEngine.Object.Destroy(target);
        }

        public static void Delete(string file)
        {
            File.Delete(file);
            if (File.Exists(ThumbOf(file))) File.Delete(ThumbOf(file));
        }
    }
}
