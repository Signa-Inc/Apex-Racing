using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;
using static ApexRacing.UiKit;

namespace ApexRacing
{
    // Всё, что игрок сохранил: снимки из фоторежима, видео и повторы.
    public class GalleryPanel : VisualElement
    {
        private static readonly string[] Titles = { "Снимки", "Видео", "Повторы" };

        private readonly GameSession session;
        private readonly ScrollView list;
        private readonly VisualElement tabs, viewer;
        private readonly Image big;
        private readonly Label empty;
        private readonly ConfirmBox confirm = new ConfirmBox();
        private readonly List<Texture2D> loaded = new List<Texture2D>();
        private Texture2D shown;
        private int tab;

        public bool IsOpen => style.display == DisplayStyle.Flex;

        public GalleryPanel(GameSession session)
        {
            this.session = session;
            name = "gallery";
            VisualElement sheet = PanelSheet.Create(this);
            PanelSheet.Heading(sheet, "Галерея");
            tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.flexShrink = 0;
            tabs.style.marginLeft = PanelSheet.Inset;
            sheet.Add(tabs);
            for (int i = 0; i < Titles.Length; i++)
            {
                int index = i;
                Button button = MakeButton(Titles[i], () => Show(index));
                button.name = "gallery-tab" + i;
                button.style.marginRight = 8;
                button.style.marginBottom = 8;
                tabs.Add(button);
            }
            list = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.style.minHeight = 0;
            list.style.flexShrink = 1;
            list.style.flexGrow = 1;
            list.style.marginLeft = PanelSheet.Inset;
            list.style.maxWidth = 1240;
            list.contentContainer.style.paddingRight = 16;
            sheet.Add(list);
            empty = Text("", 22, Soft);
            empty.style.whiteSpace = WhiteSpace.Normal;

            VisualElement footer = PanelSheet.Line(sheet);
            footer.AddToClassList("sheet-footer");
            var back = new PlateButton("Назад", Close, true);
            back.style.flexShrink = 0;
            footer.Add(back);
            var folder = new PlateButton("Открыть папку", OpenFolder, false);
            folder.style.flexShrink = 0;
            footer.Add(folder);

            // Снимок на весь экран: щелчок закрывает.
            viewer = new VisualElement { name = "gallery-view" };
            Place(viewer, 0f, 0f, 0f, 0f);
            viewer.style.backgroundColor = new Color(0.02f, 0.02f, 0.025f, 0.97f);
            viewer.RegisterCallback<PointerDownEvent>(e => HidePicture());
            big = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            Place(big, 24f, 24f, 24f, 24f);
            viewer.Add(big);
            viewer.style.display = DisplayStyle.None;
            Add(viewer);
            Add(confirm);
        }

        public void Open()
        {
            session.menu.ShowCard(false);
            style.display = DisplayStyle.Flex;
            BringToFront();
            Show(tab);
        }

        // Esc: сначала закрывает то, что поверх списка.
        public void Back()
        {
            if (confirm.IsOpen) confirm.Close();
            else if (viewer.style.display == DisplayStyle.Flex) HidePicture();
            else Close();
        }

        public void Close()
        {
            Hide();
            session.menu.ShowCard(true);
        }

        public void Hide()
        {
            HidePicture();
            Forget();
            style.display = DisplayStyle.None;
        }

        private string Folder => tab == 0 ? GalleryFiles.Photos : tab == 1 ? GalleryFiles.Videos : GalleryFiles.Replays;

        private void Show(int index)
        {
            tab = index;
            for (int i = 0; i < tabs.childCount; i++) tabs[i].EnableInClassList("btn--main", i == tab);
            Forget();
            list.Clear();
            FileInfo[] files = GalleryFiles.List(Folder, tab == 0 ? "*.png" : tab == 1 ? "*.mp4" : "*.apexreplay");
            if (files.Length == 0)
            {
                empty.text = tab == 0 ? "Снимков пока нет. На паузе или в повторе нажми P" : tab == 1
                    ? "Видео пока нет. Открой повтор и нажми «Сохранить»" : "Повторов пока нет. Открой повтор и нажми «Сохранить»";
                list.Add(empty);
                return;
            }
            // Больше сорока строк не показываем: картинки занимают память. Остальное видно в папке.
            for (int i = 0; i < Mathf.Min(files.Length, 40); i++) Row(files[i]);
            list.scrollOffset = Vector2.zero;
        }

        private void Row(FileInfo file)
        {
            VisualElement row = PanelSheet.Line(list);
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.paddingTop = row.style.paddingBottom = 8;
            var picture = new Image { scaleMode = ScaleMode.ScaleAndCrop };
            picture.style.width = 160;
            picture.style.height = 90;
            picture.style.flexShrink = 0;
            picture.style.backgroundColor = new Color(1f, 1f, 1f, 0.06f);
            picture.image = Load(tab == 0 ? file.FullName : GalleryFiles.ThumbOf(file.FullName), 320);
            row.Add(picture);

            var words = new VisualElement();
            words.style.flexGrow = 1;
            words.style.flexShrink = 1;
            words.style.minWidth = 0;
            words.style.marginLeft = words.style.marginRight = 16;
            row.Add(words);
            Label when = Text(file.LastWriteTime.ToString("d MMMM, HH:mm", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")), 22, Paper);
            when.style.whiteSpace = WhiteSpace.Normal;
            words.Add(when);
            Label about = Text(About(file), 18, Soft);
            about.style.whiteSpace = WhiteSpace.Normal;
            words.Add(about);

            string path = file.FullName;
            Button open = MakeButton(tab == 0 ? "Открыть" : "Смотреть", () => Watch(path), "btn--main");
            open.name = "gallery-open";
            open.style.flexShrink = 0;
            row.Add(open);
            Button remove = MakeButton("Удалить", () => confirm.Ask("Удалить?", file.Name, "Удалить", () => { Remove(path); Show(tab); }));
            remove.style.flexShrink = 0;
            remove.style.marginLeft = 8;
            row.Add(remove);
        }

        private string About(FileInfo file)
        {
            if (tab != 2) return $"{file.Length / 1048576f:0.0} МБ";
            try
            {
                ReplayFile.Head head = ReplayFile.ReadHead(file.FullName);
                CarInfo car = CarLibrary.Find(head.cars[0].car);
                return $"{head.place}, {car.title}, {(int)head.seconds / 60}:{(int)head.seconds % 60:00}";
            }
            catch (Exception problem) when (problem is IOException || problem is ArgumentException) { return "файл не читается"; }
        }

        private Texture2D Load(string path, int widest)
        {
            if (!File.Exists(path)) return null;
            var full = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!full.LoadImage(File.ReadAllBytes(path))) { UnityEngine.Object.Destroy(full); return null; }
            if (full.width <= widest) { loaded.Add(full); return full; }
            // Большие снимки уменьшаем: сорок 4K-картинок заняли бы гигабайт.
            var small = RenderTexture.GetTemporary(widest, widest * full.height / full.width, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(full, small);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = small;
            var result = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
            result.Apply();
            RenderTexture.active = old;
            RenderTexture.ReleaseTemporary(small);
            UnityEngine.Object.Destroy(full);
            loaded.Add(result);
            return result;
        }

        private void Watch(string path)
        {
            if (tab == 0)
            {
                HidePicture();
                shown = new Texture2D(2, 2);
                if (!shown.LoadImage(File.ReadAllBytes(path))) return;
                big.image = shown;
                viewer.style.display = DisplayStyle.Flex;
            }
            else if (tab == 1) Application.OpenURL(new Uri(path).AbsoluteUri);      // обычный проигрыватель Windows
            else
            {
                try { session.WatchSaved(ReplayFile.Load(path)); }
                catch (Exception problem) when (problem is IOException || problem is ArgumentException) { confirm.Ask("Повтор не открылся", problem.Message, "Понятно", () => { }); }
            }
        }

        private void HidePicture()
        {
            viewer.style.display = DisplayStyle.None;
            big.image = null;
            if (shown != null) UnityEngine.Object.Destroy(shown);
            shown = null;
        }

        private void Remove(string path)
        {
            try { GalleryFiles.Delete(path); }
            catch (Exception problem) when (problem is IOException || problem is UnauthorizedAccessException) { Debug.LogWarning(problem.Message); }
        }

        private void Forget()
        {
            foreach (Texture2D one in loaded) UnityEngine.Object.Destroy(one);
            loaded.Clear();
        }

        private void OpenFolder()
        {
            Directory.CreateDirectory(Folder);
            Application.OpenURL(new Uri(Folder).AbsoluteUri);
        }
    }
}
