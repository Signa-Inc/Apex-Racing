using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ApexRacing
{
    // Прогресс сюжета: деньги, победы и купленные машины с деталями. Отдельный файл рядом с конфигами.
    [Serializable]
    public class StorySave
    {
        [Serializable]
        public class OwnedCar
        {
            public string id;
            public int[] stages = new int[StoryParts.All.Length];
            public int engine;                                 // какой мотор стоит, 0 — свой
            public List<int> engines = new List<int>();        // купленные для этой машины
        }

        public int money = StoryBook.FirstMoney;
        public string car = StoryBook.FirstCar;
        public float drift = StoryOdds.FirstDrift;             // очков за заезд игрок набирает обычно
        public float launch, pace;                             // на сколько игрок быстрее расчёта: на прямой и на круге, доля времени
        public List<string> won = new List<string>();
        public int deal;                                       // предложение Марка: 0 — ещё не было, 1 — взял деньги, 2 — отказался
        public List<int> met = new List<int>();                // главы, вступление к которым уже прочитано
        public List<OwnedCar> cars = new List<OwnedCar>();

        private static string FilePath => Path.Combine(SetupStore.Folder, "Story", "progress.json");

        public static StorySave Load()
        {
            StorySave save = null;
            try
            {
                if (File.Exists(FilePath)) save = JsonUtility.FromJson<StorySave>(File.ReadAllText(FilePath));
            }
            catch (Exception error)
            {
                Debug.LogWarning($"Не удалось прочитать сюжет: {error.Message}");
                // Испорченный файл откладываем: новое сохранение его не затрёт.
                try { File.Copy(FilePath, FilePath + ".broken", true); }
                catch (Exception second) { Debug.LogWarning(second.Message); }
            }
            save ??= new StorySave();
            save.Repair();
            return save;
        }

        // Файл мог быть от другой версии: убираем незнакомое, недостающее добавляем.
        public void Repair()
        {
            won ??= new List<string>();
            met ??= new List<int>();
            cars ??= new List<OwnedCar>();
            money = Mathf.Max(0, money);
            deal = Mathf.Clamp(deal, 0, 2);
            // Девять тысяч — прежняя прикидка для тех, кто ещё не дрифтовал.
            if (!(drift > 0f) || drift == 9000f) drift = StoryOdds.FirstDrift;
            launch = float.IsNaN(launch) ? 0f : Mathf.Clamp(launch, -Habit, Habit);
            pace = float.IsNaN(pace) ? 0f : Mathf.Clamp(pace, -Habit, Habit);
            cars.RemoveAll(c => c == null || StoryBook.Car(c.id) == null);
            foreach (OwnedCar one in cars)
            {
                one.engines ??= new List<int>();
                one.engines.RemoveAll(e => EngineSwap.Clean(CarLibrary.Find(one.id), e) == 0);
                if (!one.engines.Contains(one.engine)) one.engine = 0;
                Array.Resize(ref one.stages, StoryParts.All.Length);
                for (int i = 0; i < one.stages.Length; i++) one.stages[i] = Mathf.Clamp(one.stages[i], 0, StoryParts.Stages);
            }
            if (Owned(StoryBook.FirstCar) == null) cars.Insert(0, new OwnedCar { id = StoryBook.FirstCar });
            if (Owned(car) == null) car = StoryBook.FirstCar;
        }

        // Оценка соперника учится на заездах игрока: кто всё время едет быстрее расчёта, тому и обещаем меньше трудностей.
        private const float Habit = 0.08f;
        public float HabitOf(RaceKind kind) => kind == RaceKind.Drag ? launch : kind == RaceKind.Circuit ? pace : 0f;

        public void Learn(RaceKind kind, float better)
        {
            float next = Mathf.Lerp(HabitOf(kind), Mathf.Clamp(better, -Habit, Habit), 0.5f);
            if (kind == RaceKind.Drag) launch = next;
            else if (kind == RaceKind.Circuit) pace = next;
        }

        public OwnedCar Owned(string id) => cars.Find(c => c.id == id);
        public OwnedCar Current => Owned(car);

        public bool Write()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string draft = FilePath + ".tmp";
                File.WriteAllText(draft, JsonUtility.ToJson(this, true));
                if (File.Exists(FilePath)) File.Replace(draft, FilePath, null);
                else File.Move(draft, FilePath);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Не удалось сохранить сюжет: {error.Message}");
                return false;
            }
        }

        // --- Лестница ---

        public bool Sold => deal == 1;
        // Взял деньги за проигрыш: заезд считается пройденным, хотя его и не было.
        public void TakeDeal(StoryEvent one)
        {
            deal = 1;
            money += one.deal;
            if (!Won(one)) won.Add(one.id);
        }

        public bool Won(StoryEvent one) => won.Contains(one.id);
        public bool Finished(int chapter) => Array.TrueForAll(StoryBook.Chapters[chapter].events, Won);
        public bool ChapterOpen(int chapter) => chapter == 0 || Finished(chapter - 1);
        // Последняя открытая глава.
        public int Chapter
        {
            get
            {
                int chapter = 0;
                while (chapter + 1 < StoryBook.Chapters.Length && ChapterOpen(chapter + 1)) chapter++;
                return chapter;
            }
        }

        public bool Open(StoryEvent one)
        {
            StoryChapter chapter = StoryBook.ChapterOf(one);
            if (!ChapterOpen(Array.IndexOf(StoryBook.Chapters, chapter))) return false;
            int index = Array.IndexOf(chapter.events, one);
            return index <= 0 || Won(chapter.events[index - 1]);
        }

        // Заезд, до которого дошла история в этой главе. Глава пройдена — null.
        public StoryEvent NextIn(int chapter) => ChapterOpen(chapter) ? Array.Find(StoryBook.Chapters[chapter].events, e => !Won(e)) : null;

        // --- Деньги ---

        public static int Round(float money) => Mathf.RoundToInt(money / 50f) * 50;

        public int RewardFor(StoryEvent one, bool victory)
        {
            float pay = one.reward;
            if (!victory) return Round(pay * 0.15f);
            return Round(one.side || !Won(one) ? pay : pay * 0.25f);
        }

        // Записывает итог заезда. Возвращает, сколько заплатили.
        public int Settle(StoryEvent one, bool victory, out bool first)
        {
            int pay = RewardFor(one, victory);
            first = victory && !one.side && !Won(one);
            money += pay;
            if (!first) return pay;
            won.Add(one.id);
            if (one.prize == null) return pay;
            OwnedCar gift = Owned(one.prize);
            if (gift == null) cars.Add(gift = new OwnedCar { id = one.prize });
            for (int i = 0; i < gift.stages.Length; i++) gift.stages[i] = Mathf.Max(gift.stages[i], Mathf.RoundToInt(one.prizeStage));
            return pay;
        }

        public int NextPrice(int part)
        {
            int stage = Current.stages[part];
            return stage >= StoryParts.Stages ? 0 : StoryParts.Price(part, stage + 1, StoryBook.Car(car).price);
        }

        // Какие детали купить на свои деньги: каждый раз ту, что за свою цену больше всего поднимает рейтинг. Ничего не покупает.
        public int[] Advise(string id, out int spent)
        {
            CarInfo info = CarLibrary.Find(id);
            OwnedCar own = Owned(id);
            int[] stages = own != null ? (int[])own.stages.Clone() : new int[StoryParts.All.Length];
            int price = StoryBook.Car(id).price, engine = own?.engine ?? 0;
            spent = 0;
            while (true)
            {
                float[] now = Array.ConvertAll(stages, s => (float)s);
                int rating = StoryParts.Rating(StoryParts.Setup(info, now, false, engine).Build(info.Stock)), best = -1, cost = 0;
                float most = 0f;
                for (int i = 0; i < stages.Length; i++)
                {
                    if (stages[i] >= StoryParts.Stages) continue;
                    int ask = StoryParts.Price(i, stages[i] + 1, price);
                    if (ask > money - spent) continue;
                    now[i]++;
                    float value = (0.3f + StoryParts.Rating(StoryParts.Setup(info, now, false, engine).Build(info.Stock)) - rating) / ask;
                    now[i]--;
                    if (value <= most) continue;
                    (most, best, cost) = (value, i, ask);
                }
                if (best < 0) return stages;
                stages[best]++;
                spent += cost;
            }
        }

        public bool BuyPart(int part)
        {
            int price = NextPrice(part);
            if (price <= 0 || money < price) return false;
            money -= price;
            Current.stages[part]++;
            return true;
        }

        // Мотор другой машины. Уже купленный ставится бесплатно, свой возвращается всегда.
        public bool EngineOpen(int number) => EngineSwap.Chapter(number) < StoryBook.Chapters.Length ? ChapterOpen(EngineSwap.Chapter(number)) : Finished(StoryBook.Chapters.Length - 1);
        public bool HasEngine(int number) => number == 0 || Current.engines.Contains(number);

        public bool PutEngine(int number)
        {
            number = EngineSwap.Clean(CarLibrary.Find(car), number);
            if (number == Current.engine) return false;
            if (!HasEngine(number))
            {
                int price = EngineSwap.Price(number);
                if (!EngineOpen(number) || money < price) return false;
                money -= price;
                Current.engines.Add(number);
            }
            Current.engine = number;
            return true;
        }

        public bool ForSale(StoryCar one) => !one.prize && ChapterOpen(one.chapter);

        public bool BuyCar(StoryCar one)
        {
            if (Owned(one.id) != null || !ForSale(one) || money < one.price) return false;
            money -= one.price;
            cars.Add(new OwnedCar { id = one.id });
            car = one.id;
            return true;
        }

        public CarSetup SetupOf(string id, bool drift, bool dirt = false) => Owned(id) is OwnedCar own
            ? StoryParts.Setup(CarLibrary.Find(id), Fitted(own), drift, own.engine, dirt)
            : StoryParts.Setup(CarLibrary.Find(id), StoryParts.Even(0f), drift, 0, dirt);      // ещё не куплена: приедет заводской
        // Для замеров и подбора соперников: обычный игрок покупает с умом, но не идеально. Пока детали не лучшие, каждая в среднем на четверть ступени слабее.
        // Прямая зависит от деталей намного сильнее круга, и без этой поправки драг выходил бы на деле труднее соседних заездов.
        public static bool Modest;
        private static float[] Fitted(OwnedCar own)
        {
            float[] result = Array.ConvertAll(own.stages, s => (float)s);
            if (!Modest) return result;
            // Игрок выбирал только докупленные детали.
            StoryEvent gift = StoryBook.Events.FirstOrDefault(e => e.prize == own.id);
            int given = Mathf.RoundToInt(gift?.prizeStage ?? 0f);
            int tires = StoryParts.IndexOf("tires");               // состав шин меняется целыми ступенями
            for (int i = 0; i < result.Length; i++)
                if (i != tires && result[i] > given && result[i] < StoryParts.Stages) result[i] -= 0.25f;
            return result;
        }

        // На чём игрок поедет этот заезд: на своей машине или на той, что дали всем.
        public CarSpec SpecFor(StoryEvent one, string id) => one.loan != null ? StoryParts.Lent(one).Build(CarLibrary.Find(one.loan).Stock) : SpecOf(id, one.Drift, one.Dirt);
        public CarSpec SpecOf(string id, bool drift, bool dirt = false) => SetupOf(id, drift, dirt).Build(CarLibrary.Find(id).Stock);
    }
}
