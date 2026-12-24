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
        public float power;                          // сила соперника: ступень деталей у Silvia S15
        public float skill;                          // мастерство в дрифте, 0–3
        public float hand = 0.92f;                   // насколько чисто едет соперник на круге
        public float temper = 0.3f;                  // характер на круге: 0 — уступает, 1 — перекрывает дорогу и толкается
        public int reward;
        public string prize;                         // машина в подарок
        public float prizeStage;
        public bool sharp;                           // на круге едет на управлении игрока: заметно быстрее
        public bool boss, side;                      // side — заезд на деньги, его можно повторять
        public StoryLine[] before = new StoryLine[0], won = new StoryLine[0], lost = new StoryLine[0];

        public IEnumerable<string> Rivals => new[] { rival }.Concat(others);
        public bool Drift => kind == RaceKind.Drift;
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
            new StoryPerson { id = "timur", name = "Тимур", car = "s15", about = "Уверен, что его Silvia в городе главная" },
            new StoryPerson { id = "zhanna", name = "Жанна", car = "supra", about = "Говорит мало, тормозит поздно" },
            new StoryPerson { id = "arsen", name = "Арсен", car = "m5e34", about = "Хозяин старого города. Двадцать лет на одной машине" },
            new StoryPerson { id = "yura", name = "Юра", car = "vaz2107", about = "Учит дрифту всех, кто спросит" },
            new StoryPerson { id = "sonya", name = "Соня", car = "ae86", about = "В наушниках даже за рулём" },
            new StoryPerson { id = "gleb", name = "Глеб", car = "supra", about = "Молчит. Зато Supra у него громкая" },
            new StoryPerson { id = "mila", name = "Мила", car = "s15", about = "Проходит ближе всех к отбойнику" },
            new StoryPerson { id = "fox", name = "Лис", car = "rx7", about = "Шутит, никуда не торопится, в заносе не ошибается" }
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
            new StoryCar { id = "rx7", price = 48000, chapter = 1, prize = true }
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
                    Say("rita", "Привет. Я Рита, это мой гараж. Место для твоей Silvia есть, а денег у тебя, вижу, немного"),
                    Say("rita", "В долине каждый район живёт своими гонками. Здесь, в старом городе, главный Арсен. Просто так он с новичком не поедет"),
                    Say("rita", "Сначала обгони его людей, они едут по очереди. За победы платят. Деньги неси в мастерскую: на заводской машине до Арсена не доехать")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "town-1", title = "Первый круг", rival = "kostya", kind = RaceKind.Circuit, course = "track", power = 0f, hand = 0.76f, temper = 0f, reward = 2500,
                        about = "Один круг по автодрому, один на один",
                        before = new[] { Say("kostya", "О, новенький! Поехали кружок? Я не быстрый, зато весёлый"), Say("rita", "Тормози до поворота, а не в нём. На выходе сразу газ") },
                        won = new[] { Say("kostya", "Ну ты даёшь! Скажу Дине, пусть готовится"), Say("rita", "Первые деньги есть. Загляни в мастерскую, начни с мотора или шин") },
                        lost = new[] { Say("kostya", "Бывает! Давай ещё раз, мне понравилось") }
                    },
                    new StoryEvent
                    {
                        id = "town-2", title = "Секундомер", rival = "dina", kind = RaceKind.Drag, power = 0.4f, reward = 3000,
                        about = "Четверть мили по прямой, один на один",
                        before = new[] { Say("dina", "Четверть мили. Я стартую через две десятых после зелёного. А ты?"), Say("rita", "Держи газ и ручник, на зелёный отпускай ручник. Раньше зелёного нельзя") },
                        won = new[] { Say("dina", "Реакция хорошая. Запишу твоё время к себе"), Say("rita", "На прямой решают мотор, шины и вес. Запомни, с Арсеном пригодится") },
                        lost = new[] { Say("dina", "Ты теряешь на старте. Или мотору не хватает сил. Проверь и то и другое") }
                    },
                    new StoryEvent
                    {
                        id = "town-3", title = "Чья Silvia быстрее", rival = "timur", kind = RaceKind.Circuit, course = "city", day = 1, power = 0.8f, hand = 0.83f, temper = 0.4f, reward = 4000,
                        about = "Круг по городу на закате, один на один",
                        before = new[] { Say("timur", "Тоже Silvia? Смешно. В этом городе одна настоящая, и она моя"), Say("rita", "Машины у вас одинаковые. Выиграет тот, у кого лучше детали и холоднее голова") },
                        won = new[] { Say("timur", "Мне просто светофор помешал. Ладно, ладно. Ты в порядке") },
                        lost = new[] { Say("timur", "Говорю же, одна настоящая. Приходи, когда поменяешь мотор") }
                    },
                    new StoryEvent
                    {
                        id = "town-4", title = "Без слов", rival = "zhanna", kind = RaceKind.Drag, day = 2, power = 1.4f, reward = 5000,
                        about = "Ночной драг на четверть мили",
                        before = new[] { Say("zhanna", "Одна попытка. Не опаздывай на зелёный"), Say("rita", "У её Supra длинное дыхание, к концу прямой она догоняет. Уходи вперёд сразу") },
                        won = new[] { Say("zhanna", "Хорошо"), Say("rita", "Это она тебя похвалила. От неё и такого не дождёшься") },
                        lost = new[] { Say("zhanna", "Рано") }
                    },
                    new StoryEvent
                    {
                        id = "town-5", title = "Вся команда", rival = "zhanna", others = new[] { "timur", "dina", "kostya" }, kind = RaceKind.Circuit, course = "track", laps = 2, day = 1, power = 1f, hand = 0.88f, temper = 0.4f, top = 2,
                        reward = 7000, about = "Два круга по автодрому против всей команды. Нужно первое или второе место",
                        before = new[] { Say("kostya", "Едем все вместе! Арсен будет смотреть с трибуны"), Say("rita", "Не лезь в толпу на первом повороте. Кругов два, успеешь") },
                        won = new[] { Say("arsen", "Я видел. Приезжай вечером на прямую, поговорим") },
                        lost = new[] { Say("dina", "В этот раз без тебя. Но темп у тебя уже наш") }
                    },
                    new StoryEvent
                    {
                        id = "town-6", title = "Арсен. Прямая", rival = "arsen", kind = RaceKind.Drag, day = 1, power = 2.1f, reward = 6000, boss = true,
                        about = "Босс района, первый заезд из двух: драг",
                        before = new[] { Say("arsen", "Двадцать лет люди приезжают и говорят, что они быстрые. Потом уезжают"), Say("arsen", "Сначала прямая. Выиграешь – поговорим в городе") },
                        won = new[] { Say("arsen", "Неплохо. Но по прямой ездить умеют многие. Жду ночью в городе") },
                        lost = new[] { Say("arsen", "Машина сырая. Рита хороший механик, слушай её") }
                    },
                    new StoryEvent
                    {
                        id = "town-7", title = "Арсен. Ночной город", rival = "arsen", kind = RaceKind.Circuit, course = "city", laps = 2, day = 2, power = 2f, hand = 0.85f, temper = 0.8f, reward = 15000, boss = true,
                        prize = "m5e34", prizeStage = 1f, about = "Босс района, второй заезд: два круга по ночному городу. Приз – его BMW M5",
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
                next = "Дальше деревня и Семёныч. Глава 3 ещё не готова",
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
                        id = "drift-3", title = "Лесная дорога", rival = "gleb", kind = RaceKind.Circuit, course = "forest", day = 1, power = 3f, hand = 1f, sharp = true, temper = 0.8f, reward = 7000,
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
                        about = "Босс района: два заезда на очки. Приз – его RX-7",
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
            }
        };

        public static IEnumerable<StoryEvent> Events => Chapters.SelectMany(c => c.events.Append(c.side));
        public static StoryChapter ChapterOf(StoryEvent one) => System.Array.Find(Chapters, c => c.side == one || System.Array.IndexOf(c.events, one) >= 0);
    }
}
