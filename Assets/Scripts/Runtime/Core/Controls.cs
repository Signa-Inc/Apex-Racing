using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexRacing
{
    public enum Act
    {
        Gas, Stop, Left, Right, Handbrake, Nitro, ShiftUp, ShiftDown, Gearbox, Headlights, Horn, Camera, LookBack, Return, Tuning, Replay, Photo, Map, Clean
    }

    // Все клавиши игры в одном месте. Игрок меняет их в настройках, а остальной код спрашивает только действие.
    // Всё, что не нужно на ходу, живёт в настройках без клавиш. Esc и Enter не меняются: без них можно запереть себя в меню.
    public static class Controls
    {
        public class Bind
        {
            public Act act;
            public string title;
            public Key standard, spare;             // spare — вторая клавиша, стрелки у газа и руля
            public Key Key { get; internal set; }
        }

        public static readonly Bind[] All =
        {
            New(Act.Gas, "Газ", Key.W, Key.UpArrow), New(Act.Stop, "Тормоз и задний ход", Key.S, Key.DownArrow),
            New(Act.Left, "Налево", Key.A, Key.LeftArrow), New(Act.Right, "Направо", Key.D, Key.RightArrow),
            New(Act.Handbrake, "Ручник", Key.Space), New(Act.Nitro, "Закись азота", Key.F),
            New(Act.ShiftUp, "Передача выше", Key.E), New(Act.ShiftDown, "Передача ниже", Key.Q),
            New(Act.Gearbox, "Коробка: автомат или ручная", Key.T),
            New(Act.Headlights, "Фары", Key.H), New(Act.Horn, "Сигнал", Key.G),
            New(Act.Camera, "Сменить камеру", Key.V), New(Act.LookBack, "Смотреть назад", Key.C), New(Act.Return, "Вернуться на дорогу", Key.R),
            New(Act.Tuning, "Тюнинг", Key.Tab), New(Act.Replay, "Реплей", Key.O), New(Act.Photo, "Фоторежим", Key.P), New(Act.Map, "Карта", Key.M),
            New(Act.Clean, "Чистый экран", Key.I)
        };

        private const string Prefix = "key-";

        // До девятой версии камера была на C. Кто хоть раз менял клавиши, у того записана она: переводим на V, а C отдаём виду назад.
        static Controls()
        {
            if (DemoRun.Active) return;
            if (!PlayerPrefs.HasKey(Prefix + Act.Gearbox)) FindRoom(All, Act.Gearbox);
            bool saved = PlayerPrefs.HasKey(Prefix + Act.Camera), old = !PlayerPrefs.HasKey(Prefix + Act.LookBack);
            if (old) Renew(All);
            // С девятой версии по 12.1 камера была на B. Переводим один раз: кто потом сам вернёт B, у того она и останется.
            if (!PlayerPrefs.HasKey(CameraMoved)) MoveCamera(All, Key.B);
            PlayerPrefs.SetInt(CameraMoved, 1);
            if (!PlayerPrefs.HasKey(Prefix + Act.Clean)) FindRoom(All, Act.Clean);
            if (saved) Save();
        }

        private const string CameraMoved = "camera-on-v";

        // Камера стоит на прежней клавише, а V никем не занята — ставим V.
        public static void MoveCamera(Bind[] binds, Key from)
        {
            Bind camera = Array.Find(binds, b => b.act == Act.Camera);
            if (camera.Key == from && !Array.Exists(binds, b => b.Key == Key.V)) camera.Key = Key.V;
        }

        // Новое действие появилось, а его клавишу игрок уже отдал другому: берём ближайшую свободную.
        public static void FindRoom(Bind[] binds, Act act)
        {
            Bind fresh = Array.Find(binds, b => b.act == act);
            foreach (Key key in new[] { fresh.Key, Key.X, Key.Z, Key.V, Key.N, Key.L, Key.K, Key.J, Key.Y, Key.U })
            {
                if (Array.Exists(binds, b => b != fresh && b.Key == key)) continue;
                fresh.Key = key;
                return;
            }
        }

        public static void Renew(Bind[] binds)
        {
            MoveCamera(binds, Key.C);
            Bind back = Array.Find(binds, b => b.act == Act.LookBack);
            bool Taken(Key key, Bind me) => Array.Exists(binds, b => b != me && b.Key == key);
            foreach (Key key in new[] { Key.C, Key.V, Key.X, Key.Z, Key.N, Key.B, Key.L, Key.K, Key.J })
            {
                back.Key = key;
                if (!Taken(key, back)) return;
            }
        }
        private static Bind New(Act act, string title, Key key, Key spare = Key.None)
        {
            var bind = new Bind { act = act, title = title, standard = key, spare = spare, Key = key };
            if (!DemoRun.Active) bind.Key = (Key)PlayerPrefs.GetInt(Prefix + act, (int)key);
            if (!Allowed(bind.Key)) bind.Key = key;
            return bind;
        }

        public static Bind Find(Act act) => All[(int)act];

        public static bool Held(Act act)
        {
            Keyboard keys = Keyboard.current;
            Bind bind = Find(act);
            return keys != null && (keys[bind.Key].isPressed || Free(bind) && keys[bind.spare].isPressed);
        }

        public static bool Pressed(Act act) => Keyboard.current != null && Keyboard.current[Find(act).Key].wasPressedThisFrame;

        // Стрелку отдали другому действию — запасной она больше не работает.
        private static bool Free(Bind bind) => bind.spare != Key.None && !Array.Exists(All, b => b.Key == bind.spare);

        public static bool Allowed(Key key) => key > Key.None && key < Key.IMESelected
            && key != Key.Escape && key != Key.Enter && key != Key.NumpadEnter && !(key >= Key.F1 && key <= Key.F12)
            && key != Key.LeftMeta && key != Key.RightMeta && key != Key.ContextMenu && key != Key.LeftAlt && key != Key.RightAlt && key != Key.PrintScreen;

        // Клавиша уже занята — действия меняются клавишами, и ни одно не остаётся без своей. Возвращает того, с кем поменялись.
        public static Bind Set(Act act, Key key)
        {
            if (!Allowed(key)) return null;
            Bind bind = Find(act), other = Array.Find(All, b => b.Key == key && b.act != act);
            if (other != null) other.Key = bind.Key;
            bind.Key = key;
            Save();
            return other;
        }

        public static void Reset()
        {
            foreach (Bind bind in All) bind.Key = bind.standard;
            Save();
        }

        private static void Save()
        {
            if (DemoRun.Active) return;
            foreach (Bind bind in All) PlayerPrefs.SetInt(Prefix + bind.act, (int)bind.Key);
            PlayerPrefs.Save();
        }

        public static string Name(Act act) => Name(Find(act).Key);

        // Свои названия: Windows на русской раскладке назвала бы W буквой «Ц».
        public static string Name(Key key)
        {
            if (key >= Key.A && key <= Key.Z) return key.ToString();
            if (key >= Key.Digit1 && key <= Key.Digit0) return ((key - Key.Digit1 + 1) % 10).ToString();
            if (key >= Key.Numpad0 && key <= Key.Numpad9) return "Num " + (key - Key.Numpad0);
            switch (key)
            {
                case Key.Space: return "Пробел";
                case Key.UpArrow: return "↑";
                case Key.DownArrow: return "↓";
                case Key.LeftArrow: return "←";
                case Key.RightArrow: return "→";
                case Key.LeftShift: return "Shift";
                case Key.RightShift: return "Shift справа";
                case Key.LeftCtrl: return "Ctrl";
                case Key.RightCtrl: return "Ctrl справа";
                case Key.CapsLock: return "Caps Lock";
                case Key.Minus: return "−";
                case Key.Equals: return "=";
                case Key.Comma: return ",";
                case Key.Period: return ".";
                case Key.Slash: return "/";
                case Key.Backslash: return "\\";
                case Key.Semicolon: return ";";
                case Key.Quote: return "'";
                case Key.LeftBracket: return "[";
                case Key.RightBracket: return "]";
                case Key.Backquote: return "`";
                case Key.NumpadPlus: return "Num +";
                case Key.NumpadMinus: return "Num −";
                case Key.NumpadMultiply: return "Num *";
                case Key.NumpadDivide: return "Num /";
                case Key.NumpadPeriod: return "Num .";
                default: return key.ToString();
            }
        }
    }
}
