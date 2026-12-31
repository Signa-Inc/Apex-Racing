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
            // Начальные значения прежних версий.
            if (!(drift > 0f) || drift == 9000f || drift == 12000f) drift = StoryOdds.FirstDrift;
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
            // В старом сохранении не закрываем пройденную главу добавленным квалификационным кругом.
            foreach (StoryChapter chapter in StoryBook.Chapters)
            {
                int last = Array.FindLastIndex(chapter.events, Won);
                foreach (StoryEvent one in chapter.events.Take(last))
                    if (one.timed && !Won(one)) won.Add(one.id);
            }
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

        // В новой главе доступна одна ступень сверх комплекта приза. Старые покупки остаются.
        public int Limit(string id, int part = -1)
        {
            if (id == StoryBook.FirstCar && part == StoryParts.IndexOf("nitro") && Chapter == 0) return 2;
            if (Finished(StoryBook.Chapters.Length - 1)) return StoryParts.Stages;
            StoryEvent gift = StoryBook.Events.FirstOrDefault(e => e.prize == id);
            // В школе Нины все машины выдаются на старт, комплект K1 открывается после экзамена.
            if (id == "p1" && Chapter == 6) return (int)gift.prizeStage;
            int start = gift == null ? 0 : StoryBook.IndexOf(gift) + 1;
            return Mathf.Clamp((int)(gift?.prizeStage ?? 0f) + 1 + Chapter - start, 1, StoryParts.Stages);
        }

        public int NextPrice(int part)
        {
            int stage = Current.stages[part];
            return stage >= Limit(car, part) ? 0 : StoryParts.Price(part, stage + 1, StoryBook.Car(car).price);
        }

        // На призовой машине советуем только недостающие детали этого заезда. Иначе подбираем по рейтингу.
        public int[] Advise(StoryEvent one, string id, out int spent)
        {
            CarInfo info = CarLibrary.Find(id);
            OwnedCar own = Owned(id);
            int[] stages = own != null ? (int[])own.stages.Clone() : new int[StoryParts.All.Length];
            int price = StoryBook.Car(id).price, engine = own?.engine ?? 0;
            spent = 0;
            if (one.loan == null && id == one.mark && one.Parts.Any())
            {
                int given = (int)(StoryBook.PrizeBefore(one)?.prizeStage ?? 0f);
                foreach (var group in one.Parts.GroupBy(name => name))
                {
                    int i = StoryParts.IndexOf(group.Key);
                    int goal = Mathf.Min(Limit(id, i), given + group.Count());
                    while (stages[i] < goal)
                    {
                        int ask = StoryParts.Price(i, stages[i] + 1, price);
                        if (ask > money - spent) break;
                        stages[i]++;
                        spent += ask;
                    }
                }
                if (spent > 0) return stages;
            }
            while (true)
            {
                float[] now = Array.ConvertAll(stages, s => (float)s);
                int rating = StoryParts.Rating(StoryParts.Road(info, now, engine).Build(info.Stock)), best = -1, cost = 0;
                float most = 0f;
                for (int i = 0; i < stages.Length; i++)
                {
                    if (stages[i] >= Limit(id, i)) continue;
                    int ask = StoryParts.Price(i, stages[i] + 1, price);
                    if (ask > money - spent) continue;
                    now[i]++;
                    float value = (0.3f + StoryParts.Rating(StoryParts.Road(info, now, engine).Build(info.Stock)) - rating) / ask;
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

        public CarSetup SetupOf(string id, bool drift, bool dirt = false, bool drag = false)
        {
            OwnedCar own = Owned(id);
            CarInfo info = CarLibrary.Find(id);
            float[] parts = own == null ? StoryParts.Even(0f) : Array.ConvertAll(own.stages, stage => (float)stage);
            return drift || drag ? StoryParts.Setup(info, parts, drift, own?.engine ?? 0)
                : StoryParts.Road(info, parts, own?.engine ?? 0, dirt);
        }

        // На чём игрок поедет этот заезд: на своей машине или на той, что дали всем.
        public CarSpec SpecFor(StoryEvent one, string id) => one.loan != null ? StoryParts.Lent(one).Build(CarLibrary.Find(one.loan).Stock) : SetupOf(id, one.Drift, one.Dirt, one.kind == RaceKind.Drag).Build(CarLibrary.Find(id).Stock);
        public CarSpec SpecOf(string id, bool drift, bool dirt = false) => SetupOf(id, drift, dirt).Build(CarLibrary.Find(id).Stock);
    }
}
