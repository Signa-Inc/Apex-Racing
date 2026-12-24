using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Снимки экрана загрузки без окна: ApexRacing.exe -batchmode -loadingshot папка
    public static class LoadingShot
    {
        private static readonly int At = Array.IndexOf(Environment.GetCommandLineArgs(), "-loadingshot");
        public static bool Wanted => At >= 0;

        public static IEnumerator Take(UIDocument document, Action<float> show)
        {
            string folder = Environment.GetCommandLineArgs()[At + 1];
            Directory.CreateDirectory(folder);
            foreach (Vector2Int size in new[] { new Vector2Int(1920, 1080), new Vector2Int(2560, 1080), new Vector2Int(1080, 1920) })
            {
                var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                document.panelSettings.targetTexture = target;
                show(0.64f);
                for (int i = 0; i < 5; i++) yield return null;
                yield return new WaitForEndOfFrame();
                RenderTexture.active = target;
                var picture = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0f, 0f, size.x, size.y), 0, 0);
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(folder, $"loading_{size.x}x{size.y}.png"), picture.EncodeToPNG());
            }
            document.panelSettings.targetTexture = null;
        }
    }
}
