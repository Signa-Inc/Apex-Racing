using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    public sealed class UpdateBox : VisualElement
    {
        private readonly GameUpdate release;
        private readonly Uri feed;
        private readonly CancellationToken quit;
        private readonly Action close;
        private readonly Label status;
        private readonly VisualElement bar, fill;
        private readonly PlateButton start, later;
        private CancellationTokenSource download;
        private bool retry;

        public UpdateBox(GameUpdate release, Uri feed, CancellationToken quit, Action close)
        {
            this.release = release;
            this.feed = feed;
            this.quit = quit;
            this.close = close;
            Place(this, 0f, 0f, 0f, 0f);
            style.backgroundColor = new Color(0.03f, 0.032f, 0.036f, 0.8f);
            style.justifyContent = Justify.Center;
            style.alignItems = Align.Center;
            var box = Card();
            box.style.backgroundColor = SolidPanel;
            box.style.width = 760f;
            box.style.maxWidth = Length.Percent(90f);
            Padding(box, 40f, 36f);
            Add(box);
            var title = Big("Вышла версия " + release.Version, 60f, Paper);
            title.style.whiteSpace = WhiteSpace.Normal;
            box.Add(title);
            status = Text("После установки игра перезапустится.", 24f, Soft);
            status.style.whiteSpace = WhiteSpace.Normal;
            status.style.marginTop = 12f;
            box.Add(status);
            bar = new VisualElement();
            bar.style.backgroundColor = Hairline;
            bar.style.marginTop = 18f;
            bar.style.display = DisplayStyle.None;
            fill = new VisualElement();
            fill.style.backgroundColor = Accent;
            fill.style.height = 8f;
            bar.Add(fill);
            box.Add(bar);
            var row = new VisualElement();
            row.style.marginTop = 30f;
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            box.Add(row);
            start = new PlateButton("Обновить", Install, true);
            start.style.marginRight = 8f;
            row.Add(start);
            later = new PlateButton("Позже", Cancel, false);
            row.Add(later);
        }

        private void Cancel()
        {
            if (download == null) close();
            else download.Cancel();
        }

        private void Progress(int percent)
        {
            fill.style.width = Length.Percent(percent);
            status.text = percent == 100 ? "Загрузка 100%. Проверяем файл…" : $"Загрузка {percent}%";
        }

        private async void Install()
        {
            if (download != null) return;
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(quit);
            download = attempt;
            start.style.display = DisplayStyle.None;
            later.text = "Отменить";
            bar.style.display = DisplayStyle.Flex;
            Progress(0);
            string path = null;
            string error = "Не удалось скачать обновление. Проверьте подключение и свободное место.";
            try
            {
                string current = Application.version;
                var progress = new Progress<int>(p => { if (download == attempt) Progress(p); });
                path = Path.Combine(Path.GetTempPath(), $"FullLock_{Guid.NewGuid():N}.exe");
                using var verified = await Task.Run(async () =>
                {
                    var update = retry ? await GameUpdate.Check(feed, current, attempt.Token) : release;
                    if (update?.Version != release.Version) throw new InvalidDataException("Не удалось подтвердить версию обновления.");
                    return await update.Download(feed, path, progress, attempt.Token);
                });
                attempt.Token.ThrowIfCancellationRequested();
                error = "Не удалось запустить установщик. Проверьте права на запуск файла.";
                Launch(verified.Name);
                path = null;
                later.SetEnabled(false);
                Application.Quit();
                return;
            }
            catch (InvalidDataException e) { error = e.Message; }
            catch (Exception) { }
            finally
            {
                if (path != null)
                {
                    try { File.Delete(path); }
                    catch (Exception) { error += " Не удалось удалить временный файл."; }
                }
            }
            download = null;
            if (attempt.IsCancellationRequested) { close(); return; }
            retry = true;
            status.text = error;
            bar.style.display = DisplayStyle.None;
            start.text = "Повторить";
            start.style.display = DisplayStyle.Flex;
            later.text = "Позже";
        }

        // В IL2CPP для Windows у Process.Start нет реализации.
        [DllImport("kernel32")] private static extern uint GetCurrentProcessId();
        [DllImport("shell32", CharSet = CharSet.Unicode)]
        private static extern IntPtr ShellExecute(IntPtr window, string verb, string file, string args, string directory, int show);

        private void Launch(string path)
        {
            // FullLock.exe загружает UnityPlayer.dll в свой процесс. Установщик дождётся выхода по PID.
            string folder = Path.GetDirectoryName(Application.dataPath).Replace('/', '\\');
            string args = $"/SILENT /SP- /NORESTART /NORESTARTAPPLICATIONS /DIR=\"{folder}\" /GAMEPID={GetCurrentProcessId()}";
            if (feed.Scheme == "http") args += $" /TESTPORT={feed.Port}";
            if (ShellExecute(IntPtr.Zero, "open", path, args, Path.GetDirectoryName(path), 1).ToInt64() <= 32)
                throw new IOException();
        }
    }
}
