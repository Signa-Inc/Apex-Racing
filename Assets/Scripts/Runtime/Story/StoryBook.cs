using System.Collections.Generic;
using System.Linq;

namespace ApexRacing
{
    // Герой сюжета: портрет лежит в Resources/Story под его id.
    public class StoryPerson
    {
        public string id, name, car, about;
    }

    public class StoryLine
    {
        public readonly string who, text;
        public StoryLine(string who, string text) { this.who = who; this.text = text; }
    }

    // Один заезд сюжета.
    public class StoryEvent
    {
        public string id, title, about;
        public string rival;                         // кто смотрит с портрета
        public string[] others = new string[0];      // кто едет ещё
        public RaceKind kind;
        public string course;                        // для гонки по кругу
        public int laps = 1, runs = 1, day;          // день, закат, ночь
        public int top = 1;                          // какое место засчитывается за победу
        public string mark = "s15";                  // мерка силы: с этой машиной сравнивают соперника
        public float power;                          // ступень деталей на ней
        public float start = 0.3f;                   // реакция соперника в драге, секунды от зелёного до ухода со старта
        public float skill;                          // мастерство в дрифте, 0–3
        public float hand = 0.92f;                   // насколько чисто едет соперник на круге
        public float real = -1f;                     // «Реализм»: ступень деталей в драге или рука на круге. Меньше нуля – как в «Аркаде»
        public float realLag;                        // то же, что lag, для «Реализма»
        public float lag;                            // на какую долю времени он на деле медленнее расчёта: замерено заездами
        public float temper = 0.3f;                  // характер на круге: 0 — уступает, 1 — перекрывает дорогу и толкается
        public int reward;
        public string prize;                         // машина в подарок
        public float prizeStage;
        public bool sharp;                           // на круге едет на управлении игрока: заметно быстрее
        public bool boss, side;                      // side — заезд на деньги, его можно повторять
        public StoryLine[] before = new StoryLine[0], won = new StoryLine[0], lost = new StoryLine[0];

        public IEnumerable<string> Rivals => new[] { rival }.Concat(others);
        public float Power => kind == RaceKind.Drag && real >= 0f && !GameOptions.Arcade ? real : power;
        public float Hand => kind == RaceKind.Circuit && real >= 0f && !GameOptions.Arcade ? real : hand;
        public float Lag => GameOptions.Arcade ? lag : realLag;
        public bool Drift => kind == RaceKind.Drift;
        public bool Dirt => kind == RaceKind.Circuit && course == "rally";
    }

    public class StoryChapter
    {
        public string title, place, crew, marker, next;   // marker — метка на карте
        public StoryEvent[] events;
        public StoryEvent side;
        public StoryLine[] intro;
    }

    public class StoryCar
    {
        public string id;
        public int price, chapter;                   // с какой главы продаётся
        public bool prize;                           // не продаётся, её отдаёт босс
    }

    // Весь текст и все условия сюжета в одном месте.
    public static class StoryBook
    {
        public const string FirstCar = "s15";
        public const int FirstMoney = 2000;

        public static readonly StoryPerson[] People =
        {
            new StoryPerson { id = "rita", name = "Рита", car = "vaz2107", about = "Механик. Знает каждую машину в долине" },
            new StoryPerson { id = "kostya", name = "Костя", car = "vaz2107", about = "Ездит на дедушкиной «семёрке» и всем доволен" },
            new StoryPerson { id = "dina", name = "Дина", car = "ae86", about = "Старты отрабатывает по секундомеру" },
            new StoryPerson { id = "timur", name = "Тимур", car = "s15", about = "Уверен, что его Sylph в городе главная" },
            new StoryPerson { id = "zhanna", name = "Жанна", car = "supra", about = "Говорит мало, тормозит поздно" },
            new StoryPerson { id = "arsen", name = "Арсен", car = "m5e34", about = "Хозяин старого города. Двадцать лет на одной машине" },
            new StoryPerson { id = "yura", name = "Юра", car = "vaz2107", about = "Учит дрифту всех, кто спросит" },
            new StoryPerson { id = "sonya", name = "Соня", car = "ae86", about = "В наушниках даже за рулём" },
            new StoryPerson { id = "gleb", name = "Глеб", car = "supra", about = "Молчит. Зато Zenith у него громкая" },
            new StoryPerson { id = "mila", name = "Мила", car = "s15", about = "Проходит ближе всех к отбойнику" },
            new StoryPerson { id = "fox", name = "Лис", car = "rx7", about = "Шутит, никуда не торопится, в заносе не ошибается" },
            new StoryPerson { id = "mitya", name = "Митя", car = "vaz2107", about = "Первый парень на деревне и последний, кто моет машину" },
            new StoryPerson { id = "lyuba", name = "Люба", car = "r34", about = "Внучка Семёныча. Слышит камни под колёсами" },
            new StoryPerson { id = "zahar", name = "Захар", car = "m5e34", about = "Чинит трактора голыми руками" },
            new StoryPerson { id = "tasya", name = "Тася", car = "p911", about = "Летает с трамплинов и любит это" },
            new StoryPerson { id = "semyonych", name = "Семёныч", car = "s1", about = "Сорок лет на грунте. Всё видел, всех помнит, кроме Лиса" },
            new StoryPerson { id = "gosha", name = "Гоша", car = "m5e34", about = "Самый медленный на лестнице и самый весёлый" },
            new StoryPerson { id = "inna", name = "Инна", car = "rx7", about = "Считает заезд раньше, чем он начался" },
            new StoryPerson { id = "rashid", name = "Рашид", car = "supra", about = "Три года собирал один мотор" },
            new StoryPerson { id = "kira", name = "Кира", car = "r35", about = "Стартует раньше, чем ты моргнёшь" },
            new StoryPerson { id = "zero", name = "Ноль", car = "gt500", about = "Ни одного поражения. Пока" },
            new StoryPerson { id = "oleg", name = "Олег", car = "m5f90", about = "Горный спасатель. Знает, где вылетают" },
            new StoryPerson { id = "yana", name = "Яна", car = "turbos", about = "Улыбается даже на скорости триста" },
            new StoryPerson { id = "vera", name = "Вера", car = "gt3", about = "Лучшая в долине. Едет чисто и никуда не торопится" }
        };

        public static StoryPerson Person(string id) => System.Array.Find(People, p => p.id == id);

        // Машины, которые можно купить или выиграть. Сильные ждут следующих глав.
        public static readonly StoryCar[] Cars =
        {
            new StoryCar { id = "s15", price = 10000 },
            new StoryCar { id = "ae86", price = 14000 },
            new StoryCar { id = "vaz2107", price = 14000 },
            new StoryCar { id = "m5e34", price = 24000, prize = true },
            new StoryCar { id = "supra", price = 32000, chapter = 1 },
            new StoryCar { id = "r34", price = 42000, chapter = 1 },
            new StoryCar { id = "rx7", price = 48000, chapter = 1, prize = true },
            new StoryCar { id = "s1", price = 52000, chapter = 2, prize = true },
            new StoryCar { id = "p911", price = 56000, chapter = 2 },
            new StoryCar { id = "gt500", price = 70000, chapter = 3, prize = true },
            new StoryCar { id = "r35", price = 78000, chapter = 3 },
            new StoryCar { id = "m5f90", price = 82000, chapter = 3 },
            new StoryCar { id = "gt3", price = 110000, chapter = 4, prize = true },
            new StoryCar { id = "turbos", price = 120000, chapter = 4 },
            new StoryCar { id = "f40", price = 160000, chapter = 4 }
        };

        public static StoryCar Car(string id) => System.Array.Find(Cars, c => c.id == id);

        private static StoryLine Say(string who, string text) => new StoryLine(who, text);

        public static readonly StoryChapter[] Chapters =
        {
            new StoryChapter
            {
                title = "Приезд", place = "Старый город", crew = "Команда Арсена", marker = "story-town",
                next = "Старый город твой. Лис ждёт на дрифт-трассе",
                intro = new[]
                {
                    Say("rita", "Привет. Я Рита, это мой гараж. Место для твоей Sylph есть, а денег у тебя, вижу, немного"),
                    Say("rita", "В долине каждый район живёт своими гонками. Здесь, в старом городе, главный Арсен. Просто так он с новичком не поедет"),
                    Say("rita", "Сначала обгони его людей, они едут по очереди. За победы платят. Деньги неси в мастерскую: на заводской машине до Арсена не доехать")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "town-1", title = "Первый круг", rival = "kostya", kind = RaceKind.Circuit, course = "track", power = 0f, realLag = -0.041f, real = 0.675f, hand = 0.765f, lag = 0.004f, temper = 0f, reward = 2500,
                        about = "Один круг по автодрому, один на один",
                        before = new[] { Say("kostya", "О, новенький! Поехали кружок? Я не быстрый, зато весёлый"), Say("rita", "Тормози до поворота, а не в нём. На выходе сразу газ") },
                        won = new[] { Say("kostya", "Ну ты даёшь! Скажу Дине, пусть готовится"), Say("rita", "Первые деньги есть. Загляни в мастерскую, начни с мотора или шин") },
                        lost = new[] { Say("kostya", "Бывает! Давай ещё раз, мне понравилось") }
                    },
                    new StoryEvent
                    {
                        id = "town-2", title = "Секундомер", rival = "dina", kind = RaceKind.Drag, power = 0.38f, real = 0.47f, start = 0.2f, reward = 3000,
                        about = "Четверть мили по прямой, один на один",
                        before = new[] { Say("dina", "Четверть мили. Я стартую через две десятых после зелёного. А ты?"), Say("rita", "Держи газ и ручник, на зелёный отпускай ручник. Раньше зелёного нельзя") },
                        won = new[] { Say("dina", "Реакция хорошая. Запишу твоё время к себе"), Say("rita", "На прямой решают мотор, шины и вес. Запомни, с Арсеном пригодится") },
                        lost = new[] { Say("dina", "Ты теряешь на старте. Или мотору не хватает сил. Проверь и то и другое") }
                    },
                    new StoryEvent
                    {
                        id = "town-3", title = "Чья Sylph быстрее", rival = "timur", kind = RaceKind.Circuit, course = "city", day = 1, power = 0.8f, realLag = -0.008f, real = 0.851f, hand = 0.869f, lag = 0.003f, temper = 0.4f, reward = 4000,
                        about = "Круг по городу на закате, один на один",
                        before = new[] { Say("timur", "Тоже Sylph? Смешно. В этом городе одна настоящая, и она моя"), Say("rita", "Машины у вас одинаковые. Выиграет тот, у кого лучше детали и холоднее голова") },
                        won = new[] { Say("timur", "Мне просто светофор помешал. Ладно, ладно. Ты в порядке") },
                        lost = new[] { Say("timur", "Говорю же, одна настоящая. Приходи, когда поменяешь мотор") }
                    },
                    new StoryEvent
                    {
                        id = "town-4", title = "Без слов", rival = "zhanna", kind = RaceKind.Drag, day = 2, power = 1.11f, start = 0.3f, reward = 5000,
                        about = "Ночной драг на четверть мили",
                        before = new[] { Say("zhanna", "Одна попытка. Не опаздывай на зелёный"), Say("rita", "У её Zenith длинное дыхание, к концу прямой она догоняет. Уходи вперёд сразу") },
                        won = new[] { Say("zhanna", "Хорошо"), Say("rita", "Это она тебя похвалила. От неё и такого не дождёшься") },
                        lost = new[] { Say("zhanna", "Рано") }
                    },
                    new StoryEvent
                    {
                        id = "town-5", title = "Вся команда", rival = "zhanna", others = new[] { "timur", "dina", "kostya" }, kind = RaceKind.Circuit, course = "track", laps = 2, day = 1, power = 1.1f, realLag = 0.021f, real = 1.19f, hand = 1.25f, lag = 0.02f, temper = 0.4f, sharp = true, top = 2,
                        reward = 7000, about = "Два круга по автодрому против всей команды. Нужно первое или второе место",
                        before = new[] { Say("kostya", "Едем все вместе! Арсен будет смотреть с трибуны"), Say("rita", "Не лезь в толпу на первом повороте. Кругов два, успеешь") },
                        won = new[] { Say("arsen", "Я видел. Приезжай вечером на прямую, поговорим") },
                        lost = new[] { Say("dina", "В этот раз без тебя. Но темп у тебя уже наш") }
                    },
                    new StoryEvent
                    {
                        id = "town-6", title = "Арсен. Прямая", rival = "arsen", kind = RaceKind.Drag, day = 1, power = 1.65f, real = 1.49f, start = 0.25f, reward = 6000, boss = true,
                        about = "Босс района, первый заезд из двух: драг",
                        before = new[] { Say("arsen", "Двадцать лет люди приезжают и говорят, что они быстрые. Потом уезжают"), Say("arsen", "Сначала прямая. Выиграешь – поговорим в городе") },
                        won = new[] { Say("arsen", "Неплохо. Но по прямой ездить умеют многие. Жду ночью в городе") },
                        lost = new[] { Say("arsen", "Машина сырая. Рита хороший механик, слушай её") }
                    },
                    new StoryEvent
                    {
                        id = "town-7", title = "Арсен. Ночной город", rival = "arsen", kind = RaceKind.Circuit, course = "city", laps = 2, day = 2, power = 2f, realLag = -0.012f, real = 0.893f, hand = 1.033f, lag = 0.038f, temper = 0.8f, reward = 15000, boss = true,
                        prize = "m5e34", prizeStage = 1f, about = "Босс района, второй заезд: два круга по ночному городу. Приз – его Bergwerk B5",
                        before = new[] { Say("arsen", "Эту машину я собирал сам. Обгонишь – она твоя. Слово"), Say("rita", "Он никогда её не ставил. Удачи тебе") },
                        won = new[]
                        {
                            Say("arsen", "Слово есть слово. Ключи в замке. Масло меняй раз в пять тысяч"),
                            Say("rita", "Весь город уже знает. Тебе пишет Лис с дрифт-трассы, он там главный шутник и лучший водитель")
                        },
                        lost = new[] { Say("arsen", "Город не любит спешки. Возвращайся, когда поймёшь его повороты") }
                    }
                },
                side = new StoryEvent
                {
                    id = "town-side", title = "Заезд на деньги", rival = "kostya", side = true, kind = RaceKind.Drag, reward = 1500,
                    about = "Драг или круг со случайным соперником. Его машина равна твоей, ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Занос", place = "Дрифт-трасса", crew = "Компания Лиса", marker = "story-drift",
                next = "Дрифт-трасса твоя. В деревне ждёт Семёныч",
                intro = new[]
                {
                    Say("fox", "Слышал, у Арсена теперь нет машины. Он ходит пешком и улыбается. Что у вас там было?"),
                    Say("fox", "У нас тут не важно, кто первый приехал. Важно, как. Боком, долго и красиво"),
                    Say("rita", "Для заноса я каждый раз перенастраиваю машину: заваренный дифференциал, большой выворот. Мотор помогает держать дым")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "drift-1", title = "Урок Юры", rival = "yura", kind = RaceKind.Drift, skill = 1.5f, reward = 4500,
                        about = "Один заезд на очки, один на один",
                        before = new[] { Say("yura", "Запоминай. Газ, руль в поворот, на миг ручник. Дальше держи газом"), Say("yura", "Очки дают за угол и скорость. Чем дольше занос без паузы, тем больше множитель") },
                        won = new[] { Say("yura", "Вот! А говорят, учитель я плохой") },
                        lost = new[] { Say("yura", "Не бросай газ посреди дуги. Ещё разок?") }
                    },
                    new StoryEvent
                    {
                        id = "drift-2", title = "Под музыку", rival = "sonya", kind = RaceKind.Drift, day = 1, skill = 1.8f, reward = 5500,
                        about = "Один заезд на закате",
                        before = new[] { Say("sonya", "Что? А, привет! Я в наушниках. Поехали, у меня как раз припев") },
                        won = new[] { Say("sonya", "Ого. Ты попадаешь в ритм без музыки") },
                        lost = new[] { Say("sonya", "Ты дёргаешь руль. Слушай мотор, он сам подскажет") }
                    },
                    new StoryEvent
                    {
                        id = "drift-3", title = "Лесная дорога", rival = "gleb", kind = RaceKind.Circuit, course = "forest", day = 1, power = 3f, realLag = 0.021f, real = 0.988f, hand = 0.983f, lag = 0.008f, sharp = true, temper = 0.8f, reward = 7000,
                        about = "Обычная гонка по лесному кольцу, один на один",
                        before = new[] { Say("gleb", "…"), Say("sonya", "Глеб говорит, что боком ездить умеют все. Он хочет наперегонки. По лесу") },
                        won = new[] { Say("gleb", "Нормально"), Say("sonya", "Он сказал слово! Запомните этот день") },
                        lost = new[] { Say("gleb", "…") }
                    },
                    new StoryEvent
                    {
                        id = "drift-4", title = "Общий сбор", rival = "mila", others = new[] { "sonya", "yura" }, kind = RaceKind.Drift, runs = 2, skill = 2f, top = 2, reward = 9000,
                        about = "Два заезда на очки против троих. Нужно первое или второе место",
                        before = new[] { Say("mila", "Два заезда, очки складываются. Ошибся в первом – исправляй во втором"), Say("rita", "Не рискуй с самого начала. Ровный заезд лучше одного красивого поворота") },
                        won = new[] { Say("mila", "Ладно. Завтра только ты и я") },
                        lost = new[] { Say("mila", "Слишком далеко от отбойника. Смелее") }
                    },
                    new StoryEvent
                    {
                        id = "drift-5", title = "Ближе к стене", rival = "mila", kind = RaceKind.Drift, day = 2, skill = 2.15f, reward = 9000,
                        about = "Ночной заезд, один на один",
                        before = new[] { Say("mila", "Ночью отбойник видно хуже. Зато искры красивее") },
                        won = new[] { Say("mila", "Лис тебя ждёт. Не верь ни одному его слову") },
                        lost = new[] { Say("mila", "Рано отпускаешь. Держи до самого края") }
                    },
                    new StoryEvent
                    {
                        id = "drift-6", title = "Лис", rival = "fox", kind = RaceKind.Drift, runs = 2, day = 1, skill = 2.4f, reward = 25000, boss = true, prize = "rx7", prizeStage = 2f,
                        about = "Босс района: два заезда на очки. Приз – его Rotari Kaze",
                        before = new[] { Say("fox", "Давай так. Проиграешь – моешь мне машину. Выиграешь – моешь её сам, потому что она будет твоя"), Say("rita", "Он не ошибается. Значит, нужны и угол, и скорость, и ни одной паузы") },
                        won = new[]
                        {
                            Say("fox", "Нет, вы видели? Ладно. Она любит высокие обороты и не любит дождь. Береги"),
                            Say("fox", "За холмами есть деревня, а в ней Семёныч. Ездит сорок лет. Скажешь, что от меня, – он всё равно не вспомнит")
                        },
                        lost = new[] { Say("fox", "Губка в багажнике. Шучу. Приезжай ещё") }
                    }
                },
                side = new StoryEvent
                {
                    id = "drift-side", title = "Заезд на деньги", rival = "yura", side = true, kind = RaceKind.Drift, reward = 3000,
                    about = "Драг, круг или дрифт со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Земля", place = "Деревня и холмы", crew = "Раллисты Семёныча", marker = "story-village",
                next = "Деревня тебя признала. В промзоне ждёт Гоша",
                intro = new[]
                {
                    Say("semyonych", "Лис, говоришь, прислал? Не помню такого. Рыжий? А, рыжих тут много ездило"),
                    Say("semyonych", "У нас просто. Кончился асфальт – началась дорога. Кто на ней не хнычет, с тем я и разговариваю"),
                    Say("rita", "Для грунта я подниму машину и смягчу подвеску. Полный привод здесь в цене: присмотрись к Horizon")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "village-1", title = "По деревне", rival = "mitya", kind = RaceKind.Circuit, course = "country", power = 4f, realLag = 0.02f, real = 0.992f, hand = 1.17f, lag = 0.041f, sharp = true, temper = 0.4f, reward = 9000,
                        about = "Круг по деревенским дорогам, один на один",
                        before = new[] { Say("mitya", "Здорово! Тут правило одно: кур не давить. Остальное можно"), Say("rita", "Дорога узкая, за холмами повороты не видно. Поглядывай на карту") },
                        won = new[] { Say("mitya", "Вот это да! А я ведь тут каждую кочку по имени знаю") },
                        lost = new[] { Say("mitya", "Ты на гребне газ сбрасывай, а то летишь дольше, чем едешь") }
                    },
                    new StoryEvent
                    {
                        id = "village-2", title = "Первая пыль", rival = "lyuba", kind = RaceKind.Circuit, course = "rally", day = 1, power = 4f, realLag = -0.034f, real = 0.823f, hand = 1.101f, lag = 0.024f, sharp = true, temper = 0.4f, reward = 10000,
                        about = "Круг по грунтовому кольцу, один на один",
                        before = new[] { Say("lyuba", "Грунт не любит резких. Повернул раньше, чем хочется, и жди"), Say("rita", "Тормозной путь здесь вдвое длиннее. Зато занос помогает повернуть") },
                        won = new[] { Say("lyuba", "Чисто. Дед будет спрашивать, кто ты") },
                        lost = new[] { Say("lyuba", "Торопишься. Земля всё равно быстрее тебя") }
                    },
                    new StoryEvent
                    {
                        id = "village-3", title = "Захар меряется", rival = "zahar", kind = RaceKind.Drag, day = 1, mark = "rx7", power = 2.75f, real = 2.58f, start = 0.35f, reward = 11000,
                        about = "Драг на четверть мили, один на один",
                        before = new[] { Say("zahar", "Я трактором столбы дёргаю. А это так, легковая. Поехали, померяемся"), Say("rita", "М5 у него злая, как он сам. Не зевай на старте") },
                        won = new[] { Say("zahar", "Хм. Сильная. Уважаю") },
                        lost = new[] { Say("zahar", "Каши мало ест твоя машина") }
                    },
                    new StoryEvent
                    {
                        id = "village-4", title = "Тася и трамплины", rival = "tasya", kind = RaceKind.Circuit, course = "rally", laps = 2, mark = "rx7", power = 2f, realLag = -0.03f, real = 0.825f, hand = 0.975f, lag = -0.005f, sharp = true, temper = 0.5f, reward = 13000,
                        about = "Два круга по грунту, один на один",
                        before = new[] { Say("tasya", "Перед трамплином выровняй руль, иначе приземлишься в поле. Проверено мной, дважды") },
                        won = new[] { Say("tasya", "Красиво летаешь. И, что важнее, красиво садишься") },
                        lost = new[] { Say("tasya", "Видишь, поле мягкое. Давай ещё раз") }
                    },
                    new StoryEvent
                    {
                        id = "village-5", title = "Ярмарка", rival = "lyuba", others = new[] { "mitya", "zahar", "tasya" }, kind = RaceKind.Circuit, course = "country", laps = 2, day = 1, mark = "rx7", power = 2f, realLag = 0.021f, real = 1.03f, hand = 1.218f, lag = 0.029f, sharp = true, temper = 0.4f, top = 2,
                        reward = 15000, about = "Два круга против всей деревни. Нужно первое или второе место",
                        before = new[] { Say("mitya", "Все пришли смотреть, даже председатель! Не подведи"), Say("rita", "Четверо на узкой дороге. Первый поворот лучше уступить, чем ловить в нём забор") },
                        won = new[] { Say("semyonych", "Видел я тебя. Приходи утром на кольцо. Свою машину помой, моя и так хороша") },
                        lost = new[] { Say("tasya", "Почти! Председатель за тебя болел, между прочим") }
                    },
                    new StoryEvent
                    {
                        id = "village-6", title = "Семёныч", rival = "semyonych", kind = RaceKind.Circuit, course = "rally", laps = 2, mark = "s1", power = 0.5f, realLag = -0.029f, real = 0.804f, hand = 0.912f, lag = -0.005f, sharp = true, temper = 0.6f, reward = 24000, boss = true,
                        prize = "s1", prizeStage = 2f, about = "Босс района: два круга по грунту. Приз – его Quadra S1",
                        before = new[] { Say("semyonych", "Сорок лет на ней езжу. Она старше тебя, так что поздоровайся"), Say("rita", "Он помнит каждый камень на этом кольце. Не гонись за ним в первом круге, жди ошибки") },
                        won = new[]
                        {
                            Say("semyonych", "Ну вот и всё. Забирай. Мне врач давно говорил: пешком полезнее"),
                            Say("semyonych", "А в промзоне сидит один, зовут Ноль. Ездит только прямо, зато очень быстро. Ты ему про повороты расскажи")
                        },
                        lost = new[] { Say("semyonych", "Рано. Поживи тут недельку, молока попей") }
                    }
                },
                side = new StoryEvent
                {
                    id = "village-side", title = "Заезд на деньги", rival = "mitya", side = true, kind = RaceKind.Circuit, course = "rally", reward = 5000,
                    about = "Драг, круг по деревне или по грунту со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Четверть мили", place = "Промзона", crew = "Лестница Ноля", marker = "story-strip",
                next = "Лестница твоя. На перевале ждёт Вера",
                intro = new[]
                {
                    Say("gosha", "О, это про тебя Семёныч звонил? Он ещё трубку вверх ногами держал. Заходи"),
                    Say("gosha", "У нас лестница. Четыре ступеньки, наверху Ноль. Его так зовут, потому что ноль поражений"),
                    Say("rita", "Здесь решает прямая: мотор, шины, коробка и азот. Sylph дошла далеко, но дальше может понадобиться машина посильнее")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "strip-1", title = "Нижняя ступенька", rival = "gosha", kind = RaceKind.Drag, mark = "r35", power = 2f, real = 1.43f, start = 0.35f, reward = 14000,
                        about = "Драг на четверть мили, один на один",
                        before = new[] { Say("gosha", "Я тут самый медленный. Это я не прибедняюсь, это ты сейчас про остальных подумай") },
                        won = new[] { Say("gosha", "Ну всё, иди выше. Инну не разглядывай, она формулы считает") },
                        lost = new[] { Say("gosha", "Я самый медленный, помнишь? Загляни к Рите") }
                    },
                    new StoryEvent
                    {
                        id = "strip-2", title = "По формуле", rival = "inna", kind = RaceKind.Drag, day = 1, mark = "r35", power = 1.93f, real = 1.34f, start = 0.25f, reward = 16000,
                        about = "Драг на закате, один на один",
                        before = new[] { Say("inna", "Я посчитала твоё время по весу и мощности. Хочешь, скажу заранее, чем кончится?") },
                        won = new[] { Say("inna", "Значит, в формуле не хватает водителя. Исправлю") },
                        lost = new[] { Say("inna", "Совпало до сотой. Меняй вес или мощность, и формула изменится") }
                    },
                    new StoryEvent
                    {
                        id = "strip-3", title = "Тысяча сил Рашида", rival = "rashid", kind = RaceKind.Drag, day = 2, mark = "r35", power = 2f, real = 1.62f, start = 0.3f, reward = 18000,
                        about = "Ночной драг, один на один",
                        before = new[] { Say("rashid", "Мотор собирали три года. Проигрывать ему нельзя, он обидится"), Say("rita", "Zenith раскручивается к середине прямой. Всё решит твой старт") },
                        won = new[] { Say("rashid", "Мотор я успокою. А тебе скажу спасибо: давно так не ехал") },
                        lost = new[] { Say("rashid", "Не расстраивайся. Три года – и у тебя будет такой же") }
                    },
                    new StoryEvent
                    {
                        id = "strip-4", title = "Кира считает до ста", rival = "kira", kind = RaceKind.Drag, day = 2, mark = "r35", power = 1.93f, real = 1.34f, start = 0.15f, reward = 20000,
                        about = "Ночной драг, один на один",
                        before = new[] { Say("kira", "Сотня за две с половиной секунды. Успеешь моргнуть один раз") },
                        won = new[] { Say("kira", "Моргнула я. Бывает. Ноль уже греет резину") },
                        lost = new[] { Say("kira", "У меня полный привод. Ищи сцепление, а не силы") }
                    },
                    new StoryEvent
                    {
                        id = "strip-5", title = "Большое кольцо", rival = "kira", others = new[] { "rashid", "inna", "gosha" }, kind = RaceKind.Circuit, course = "cityring", day = 1, mark = "r35", power = 3f, realLag = 0.053f, real = 1.17f, hand = 1.48f, lag = 0.105f, sharp = true, temper = 0.5f, top = 2,
                        reward = 22000, about = "Круг по городскому кольцу против всей лестницы. Нужно первое или второе место",
                        before = new[] { Say("gosha", "Раз в год едем с поворотами. Чтобы не забыть, зачем нужен руль"), Say("rita", "На длинных прямых держись за чужой машиной: там воздух легче") },
                        won = new[] { Say("zero", "Поворачивать умеешь. Теперь покажи, умеешь ли прямо") },
                        lost = new[] { Say("inna", "Ты теряешь на торможении одиннадцать процентов времени. Я записала") }
                    },
                    new StoryEvent
                    {
                        id = "strip-6", title = "Ноль. Прямая", rival = "zero", kind = RaceKind.Drag, day = 2, mark = "r35", power = 2.25f, real = 1.74f, start = 0.2f, reward = 24000, boss = true,
                        about = "Босс района, первый заезд из двух: драг",
                        before = new[] { Say("zero", "Триста двенадцать заездов. Триста двенадцать побед. Садись"), Say("rita", "Он не волнуется вообще. Зато и рисковать не привык") },
                        won = new[] { Say("zero", "Триста двенадцать и одно. Интересное чувство. Давай ещё, но с поворотами") },
                        lost = new[] { Say("zero", "Триста тринадцать") }
                    },
                    new StoryEvent
                    {
                        id = "strip-7", title = "Ноль. Два круга ночи", rival = "zero", kind = RaceKind.Circuit, course = "cityring", laps = 2, day = 2, mark = "s1", power = 2.5f, realLag = 0.036f, real = 1.08f, hand = 1.188f, lag = 0.044f, sharp = true, temper = 0.7f, reward = 34000, boss = true,
                        prize = "gt500", prizeStage = 3f, about = "Босс района, второй заезд: два круга по ночному кольцу. Приз – его Rattler 500",
                        before = new[] { Say("zero", "Если проиграю и здесь, забирай Rattler. Мне нужна машина, у которой есть поворотники") },
                        won = new[]
                        {
                            Say("zero", "Всё честно. Знаешь, проигрывать не страшно. Надо было попробовать раньше"),
                            Say("zero", "Осталась Вера. Она живёт на перевале и вниз спускается быстрее, чем падает камень")
                        },
                        lost = new[] { Say("zero", "На прямой с тобой было труднее") }
                    }
                },
                side = new StoryEvent
                {
                    id = "strip-side", title = "Заезд на деньги", rival = "gosha", side = true, kind = RaceKind.Drag, reward = 7000,
                    about = "Драг или круг по городу со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Спуск", place = "Перевал и лес", crew = "Горная команда Веры", marker = "story-pass",
                next = "Долина твоя. Можно ехать на деньги и добирать детали",
                intro = new[]
                {
                    Say("vera", "Все, кто сюда доехал, хорошо ездят. Поэтому про скорость мы тут не говорим"),
                    Say("vera", "Говорим про тормоза, про сцепление и про то, что за ограждением двести метров воздуха"),
                    Say("rita", "Последняя команда. Проверь тормоза и подвеску, на спуске они важнее мотора")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "pass-1", title = "Старый волк", rival = "oleg", kind = RaceKind.Circuit, course = "forest", mark = "s1", power = 2f, realLag = -0.007f, real = 0.95f, hand = 1.261f, lag = 0.062f, sharp = true, temper = 0.5f, reward = 24000,
                        about = "Круг по лесному кольцу, один на один",
                        before = new[] { Say("oleg", "Я тут спасателем двадцать лет. Знаю, где вылетают. Тебя предупреждать не буду") },
                        won = new[] { Say("oleg", "И не вылетаешь. Скучная у меня с тобой работа") },
                        lost = new[] { Say("oleg", "Живой, целый. Уже хорошо. Едем снова?") }
                    },
                    new StoryEvent
                    {
                        id = "pass-2", title = "Яна улыбается", rival = "yana", kind = RaceKind.Circuit, course = "pass", day = 1, mark = "s1", power = 3f, realLag = 0.023f, real = 1.04f, hand = 1.5f, lag = 0.125f, sharp = true, temper = 0.5f, reward = 26000,
                        about = "Горный перевал на закате, один на один",
                        before = new[] { Say("yana", "Вид отличный! Посмотри сейчас, потом будет некогда"), Say("rita", "В гору решает мотор, на спуске – тормоза. Перегреешь их, и машина не остановится") },
                        won = new[] { Say("yana", "Ха! Теперь ты понимаешь, почему я всегда улыбаюсь?") },
                        lost = new[] { Say("yana", "Закат виноват, да? Я в первый раз тоже на него засмотрелась") }
                    },
                    new StoryEvent
                    {
                        id = "pass-3", title = "Перевал ночью", rival = "oleg", kind = RaceKind.Circuit, course = "pass", day = 2, mark = "s1", power = 2f, realLag = 0.019f, real = 1.04f, hand = 1.301f, lag = 0.067f, sharp = true, temper = 0.6f, reward = 28000,
                        about = "Ночной перевал, один на один",
                        before = new[] { Say("oleg", "Ночью видно только то, что освещают фары. Остальное надо помнить") },
                        won = new[] { Say("oleg", "Запомнилась дорога. Вере понравится") },
                        lost = new[] { Say("oleg", "Третий поворот после моста. Его все забывают") }
                    },
                    new StoryEvent
                    {
                        id = "pass-4", title = "Вся гора", rival = "vera", others = new[] { "yana", "oleg", "zero" }, kind = RaceKind.Circuit, course = "forest", laps = 2, day = 1, mark = "s1", power = 3f, realLag = -0.004f, real = 0.999f, hand = 1.36f, lag = 0.087f, sharp = true, temper = 0.5f, top = 2,
                        reward = 32000, about = "Два круга по лесу против команды Веры и гостя. Нужно первое или второе место",
                        before = new[] { Say("zero", "Вера позвала и меня. Хочу научиться поворачивать, пока ты рядом"), Say("vera", "Посмотрим, как ты едешь, когда вокруг тесно") },
                        won = new[] { Say("vera", "Хорошо. Осталось двое: ты и я") },
                        lost = new[] { Say("yana", "Ты справишься. Мы все сюда со второго раза попали") }
                    },
                    new StoryEvent
                    {
                        id = "pass-5", title = "Вера. Лес", rival = "vera", kind = RaceKind.Circuit, course = "forest", laps = 2, mark = "s1", power = 3f, realLag = 0f, real = 0.99f, hand = 1.35f, lag = 0.084f, sharp = true, temper = 0.6f, reward = 36000, boss = true,
                        about = "Последний босс, первый заезд из двух: два круга по лесу",
                        before = new[] { Say("vera", "Я не буду ждать твоей ошибки. Я просто поеду чисто. Попробуй так же"), Say("rita", "Её Neun RS крутится до девяти тысяч и держит дорогу, как никто. Терпение, и всё получится") },
                        won = new[] { Say("vera", "Чисто. Тогда ночью на перевале. Там и решим") },
                        lost = new[] { Say("vera", "Одна лишняя коррекция в каждом повороте. Убери их, и ты быстрее меня") }
                    },
                    new StoryEvent
                    {
                        id = "pass-6", title = "Вера. Последний спуск", rival = "vera", kind = RaceKind.Circuit, course = "pass", day = 2, mark = "s1", power = 3f, realLag = 0.088f, real = 1.1f, hand = 1.6f, lag = 0.144f, sharp = true, temper = 0.7f, reward = 60000, boss = true,
                        prize = "gt3", prizeStage = 3f, about = "Последний заезд: ночной перевал. Приз – Falkner Neun RS Веры",
                        before = new[]
                        {
                            Say("vera", "Все, кто тебе проиграл, сейчас стоят внизу и смотрят на огни. Арсен пришёл пешком"),
                            Say("rita", "Помнишь первый день? Заводская Sylph и две тысячи в кармане. Поезжай. Я подожду внизу")
                        },
                        won = new[]
                        {
                            Say("vera", "Вот и всё. Neun RS твоя, и гора тоже. Береги тормоза"),
                            Say("arsen", "Двадцать лет ждал, кто нас всех объедет. Хорошо, что дождался"),
                            Say("fox", "А машину мне так никто и не помыл. Ладно, сегодня прощаю"),
                            Say("rita", "Долина твоя. Гараж открыт, моторы посильнее уже едут. Куда теперь?")
                        },
                        lost = new[] { Say("vera", "Никто никуда не уходит. Поднимайся ещё раз") }
                    }
                },
                side = new StoryEvent
                {
                    id = "pass-side", title = "Заезд на деньги", rival = "yana", side = true, kind = RaceKind.Circuit, course = "pass", reward = 10000,
                    about = "Драг, лес или перевал со случайным соперником. Ехать можно сколько угодно"
                }
            }
        };

        public static IEnumerable<StoryEvent> Events => Chapters.SelectMany(c => c.events.Append(c.side));
        public static int IndexOf(StoryEvent one) => System.Array.IndexOf(Chapters, ChapterOf(one));
        public static StoryChapter ChapterOf(StoryEvent one) => System.Array.Find(Chapters, c => c.side == one || System.Array.IndexOf(c.events, one) >= 0);
    }
}
