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
        public float ease;                           // запас для подбора соперника в драге
        public bool timed;                           // одиночный круг с места
        public string parts = "";                    // детали сверх приза, на которых рассчитан заезд
        public float margin;                         // запас времени у опорного игрока, доля
        public int score;                            // очки за круг на последнем проходном месте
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
        public int length;                           // драг: четверть, половина или целая миля
        public string loan;                          // машина, которую дают всем на этот заезд: свои детали здесь не помогут
        public float loanStage;                      // ступень её деталей
        public bool knockout;                        // последний на каждом круге выбывает
        public float delay;                          // фора игроку, секунды
        public int deal;                             // столько предлагают за проигрыш
        public StoryLine offer;                      // сам вопрос
        public StoryLine[] taken = new StoryLine[0], refused = new StoryLine[0], soldBefore = new StoryLine[0], soldWon = new StoryLine[0];
        public string[] soldTo = new string[0];      // кто едет вместо друзей, если деньги взял
        public string[] leaves = new string[0];      // где сворачивают остальные: track, city, country, pass
        public string[] byes = new string[0], soldByes = new string[0];      // и что говорят
        public StoryLine[] before = new StoryLine[0], won = new StoryLine[0], lost = new StoryLine[0];

        public IEnumerable<string> Parts => parts.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        public IEnumerable<string> Rivals => new[] { rival }.Concat(others);
        public IEnumerable<string> RivalsFor(bool sold) => new[] { rival }.Concat(sold && soldTo.Length > 0 ? soldTo : others);
        public StoryLine[] BeforeFor(bool sold) => sold && soldBefore.Length > 0 ? soldBefore : before;
        public StoryLine[] WonFor(bool sold) => sold && soldWon.Length > 0 ? soldWon : won;

        // Сколько метров от старта едет этот гонщик, прежде чем свернуть к себе.
        public float LeaveAt(int index) => leaves[index] switch
        {
            "track" => WorldRun.Places.track,
            "city" => WorldRun.Places.city,
            "country" => WorldRun.Places.country,
            _ => WorldRun.Places.pass
        };
        public string Farewell(int index, string name)
        {
            string[] words = name == StoryBook.Person(others[index]).name ? byes : soldByes;
            return index < words.Length ? $"{name}: {words[index]}" : $"{name} сворачивает";
        }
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
        public const int FirstMoney = 0;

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
            new StoryPerson { id = "vera", name = "Вера", car = "gt3", about = "Лучшая в долине. Едет чисто и никуда не торопится" },
            new StoryPerson { id = "mark", name = "Марк", car = "chiron", about = "Деньги, гиперкары и уверенность, что новичкам тут не место" },
            new StoryPerson { id = "ella", name = "Элла", car = "f40", about = "Покупает машины как картины. Но ездит на них" },
            new StoryPerson { id = "stas", name = "Стас", car = "m5f90", about = "Возит Марка по будням. По выходным отдыхает быстрее" },
            new StoryPerson { id = "nina", name = "Нина Сергеевна", car = "gemera", about = "Сорок лет учит ездить. Отлично поставила один раз" },
            new StoryPerson { id = "fedya", name = "Федя", car = "r34", about = "Разбивает машины по работе. Свою бережёт" },
            new StoryPerson { id = "liza", name = "Лиза", car = "r35", about = "Телеметрист. Видит ошибку раньше того, кто ошибся" },
            new StoryPerson { id = "boris", name = "Борис", car = "gt500", about = "Дальнобойщик. Днём восемнадцать колёс, ночью четыре" },
            new StoryPerson { id = "asya", name = "Ася", car = "turbos", about = "Водит скорую. Без сирены едет ещё быстрее" },
            new StoryPerson { id = "tihon", name = "Тихон", car = "revuelto", about = "Диспетчер аэропорта. Говорит тихо, разгоняется громко" },
            new StoryPerson { id = "denis", name = "Денис", car = "p1", about = "Из соседней долины. Здешних дорог не знает и не боится" },
            new StoryPerson { id = "avgusta", name = "Августа", car = "laferrari", about = "Шесть лет подряд вторая. Больше не хочет" },
            new StoryPerson { id = "hozyain", name = "Хозяин", car = "zonda", about = "Одиннадцать побед. За рулём его видела только Рита" }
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
            new StoryCar { id = "p911", price = 68000, chapter = 3 },
            new StoryCar { id = "gt500", price = 70000, chapter = 3, prize = true },
            new StoryCar { id = "r35", price = 78000, chapter = 3 },
            new StoryCar { id = "m5f90", price = 82000, chapter = 3 },
            new StoryCar { id = "gt3", price = 110000, chapter = 4, prize = true },
            new StoryCar { id = "turbos", price = 120000, chapter = 4 },
            new StoryCar { id = "f40", price = 160000, chapter = 4 },
            new StoryCar { id = "p1", price = 220000, chapter = 5, prize = true },
            new StoryCar { id = "gemera", price = 260000, chapter = 6, prize = true },
            new StoryCar { id = "revuelto", price = 240000, chapter = 7, prize = true },
            new StoryCar { id = "laferrari", price = 280000, chapter = 8, prize = true },
            new StoryCar { id = "chiron", price = 380000, chapter = 9 },
            new StoryCar { id = "zonda", price = 500000, chapter = 9, prize = true }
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
                        id = "town-1", margin = 0.025f, sharp = true, title = "Первый круг", rival = "kostya", kind = RaceKind.Circuit, course = "track", temper = 0f, reward = 700,
                        about = "Один круг по автодрому, один на один",
                        before = new[] { Say("kostya", "О, новенький! Поехали кружок? Я не быстрый, зато весёлый"), Say("rita", "Тормози до поворота, а не в нём. На выходе сразу газ") },
                        won = new[] { Say("kostya", "Ну ты даёшь! Рита уже с секундомером стоит"), Say("rita", "Первые деньги есть. Ещё один заезд, и хватит на мотор") },
                        lost = new[] { Say("kostya", "Бывает! Давай ещё раз, мне понравилось") }
                    },
                    new StoryEvent
                    {
                        id = "town-time", margin = 0.0055f, title = "Против секундомера", rival = "rita", kind = RaceKind.Circuit, timed = true, course = "track", mark = "s15", reward = 1000,
                        about = "Один круг на время со старта с места",
                        before = new[] { Say("rita", "Покажи чистый круг. За победу хватит на первую ступень мотора") },
                        won = new[] { Say("rita", "Уложился. Время записала") },
                        lost = new[] { Say("rita", "Лимит тот же. Попробуй раньше открыть газ на выходе") }
                    },
                    new StoryEvent
                    {
                        id = "town-3", parts = "engine", margin = 0.0095f, sharp = true, title = "Чья Sylph быстрее", rival = "timur", kind = RaceKind.Circuit, course = "city", day = 1, temper = 0.4f, reward = 700,
                        about = "Круг по городу на закате, один на один",
                        before = new[] { Say("timur", "Тоже Sylph? Смешно. В этом городе одна настоящая, и она моя"), Say("rita", "Машины у вас одинаковые. Выиграет тот, у кого лучше детали и холоднее голова") },
                        won = new[] { Say("timur", "Мне просто светофор помешал. Ладно, ладно. Ты в порядке") },
                        lost = new[] { Say("timur", "Говорю же, одна настоящая. Приходи, когда поменяешь мотор") }
                    },
                    new StoryEvent
                    {
                        id = "town-2", ease = 2.5f, parts = "engine", title = "Секундомер", rival = "dina", kind = RaceKind.Drag, power = 0.103f, real = 0.2f, start = 0.2f, reward = 800,
                        about = "Четверть мили по прямой, один на один",
                        before = new[] { Say("dina", "Четверть мили. Я стартую через две десятых после зелёного. А ты?"), Say("rita", "Держи газ и ручник, на зелёный отпускай ручник. Раньше зелёного нельзя") },
                        won = new[] { Say("dina", "Реакция хорошая. Запишу твоё время к себе"), Say("rita", "На прямой решают мотор, шины и вес. Запомни, с Арсеном пригодится") },
                        lost = new[] { Say("dina", "Ты теряешь на старте. Или мотору не хватает сил. Проверь и то и другое") }
                    },
                    new StoryEvent
                    {
                        id = "town-4", ease = 2.3f, parts = "engine tires", title = "Без слов", rival = "zhanna", kind = RaceKind.Drag, day = 2, real = 0.797f, power = 0.562f, start = 0.3f, reward = 1200,
                        about = "Ночной драг на четверть мили",
                        before = new[] { Say("zhanna", "Одна попытка. Не опаздывай на зелёный"), Say("rita", "У её Zenith длинное дыхание, к концу прямой она догоняет. Уходи вперёд сразу") },
                        won = new[] { Say("zhanna", "Хорошо"), Say("rita", "Это она тебя похвалила. От неё и такого не дождёшься") },
                        lost = new[] { Say("zhanna", "Рано") }
                    },
                    new StoryEvent
                    {
                        id = "town-5", parts = "engine tires chassis", margin = 0.0095f, sharp = true, title = "Вся команда", rival = "zhanna", others = new[] { "timur", "dina", "kostya" }, kind = RaceKind.Circuit, course = "track", laps = 2, day = 1, temper = 0.4f, top = 2,
                        reward = 5800, about = "Два круга по автодрому против всей команды. Нужно первое или второе место",
                        before = new[] { Say("kostya", "Едем все вместе! Арсен будет смотреть с трибуны"), Say("rita", "Не лезь в толпу на первом повороте. Кругов два, успеешь") },
                        won = new[] { Say("arsen", "Я видел. Приезжай вечером на прямую, поговорим") },
                        lost = new[] { Say("dina", "В этот раз без тебя. Но темп у тебя уже наш") }
                    },
                    new StoryEvent
                    {
                        id = "town-6", ease = 1.9f, parts = "engine tires chassis weight gearbox nitro nitro", title = "Арсен. Прямая", rival = "arsen", kind = RaceKind.Drag, day = 1, power = 1.153f, real = 1f, start = 0.25f, reward = 1300, boss = true,
                        about = "Босс района, первый заезд из двух: драг",
                        before = new[] { Say("arsen", "Двадцать лет люди приезжают и говорят, что они быстрые. Потом уезжают"), Say("arsen", "Сначала прямая. Выиграешь – поговорим в городе") },
                        won = new[] { Say("arsen", "Неплохо. Но по прямой ездить умеют многие. Жду ночью в городе") },
                        lost = new[] { Say("arsen", "Машина сырая. Рита хороший механик, слушай её") }
                    },
                    new StoryEvent
                    {
                        id = "town-7", parts = "engine tires chassis weight gearbox nitro nitro", margin = 0.0012f, sharp = true, title = "Арсен. Ночной город", rival = "arsen", kind = RaceKind.Circuit, course = "city", laps = 2, day = 2, temper = 0.8f, reward = 1400, boss = true,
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
                    id = "town-side", title = "Заезд на деньги", rival = "kostya", side = true, kind = RaceKind.Drag, reward = 450,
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
                        id = "drift-1", score = 22000, title = "Урок Юры", rival = "yura", kind = RaceKind.Drift, mark = "m5e34", skill = 3f, reward = 1300,
                        about = "Один заезд на очки, один на один",
                        before = new[] { Say("yura", "Запоминай. Газ, руль в поворот, на миг ручник. Дальше держи газом"), Say("yura", "Очки дают за угол и скорость. Чем дольше занос без паузы, тем больше множитель") },
                        won = new[] { Say("yura", "Вот! А говорят, учитель я плохой") },
                        lost = new[] { Say("yura", "Не бросай газ посреди дуги. Ещё разок?") }
                    },
                    new StoryEvent
                    {
                        id = "drift-2", score = 24000, title = "Под музыку", rival = "sonya", kind = RaceKind.Drift, day = 1, mark = "m5e34", skill = 3f, reward = 1300,
                        about = "Один заезд на закате",
                        before = new[] { Say("sonya", "Что? А, привет! Я в наушниках. Поехали, у меня как раз припев") },
                        won = new[] { Say("sonya", "Ого. Ты попадаешь в ритм без музыки") },
                        lost = new[] { Say("sonya", "Ты дёргаешь руль. Слушай мотор, он сам подскажет") }
                    },
                    new StoryEvent
                    {
                        id = "drift-3", parts = "tires", margin = 0.017f, sharp = true, title = "Лесная дорога", rival = "gleb", kind = RaceKind.Circuit, course = "forest", day = 1, mark = "m5e34", temper = 0.8f, reward = 1700,
                        about = "Обычная гонка по лесному кольцу, один на один",
                        before = new[] { Say("gleb", "…"), Say("sonya", "Глеб говорит, что боком ездить умеют все. Он хочет наперегонки. По лесу") },
                        won = new[] { Say("gleb", "Нормально"), Say("sonya", "Он сказал слово! Запомните этот день") },
                        lost = new[] { Say("gleb", "…") }
                    },
                    new StoryEvent
                    {
                        id = "drift-4", parts = "tires", score = 26400, title = "Общий сбор", rival = "mila", others = new[] { "sonya", "yura" }, kind = RaceKind.Drift, runs = 2, mark = "m5e34", skill = 3f, top = 2, reward = 1800,
                        about = "Два заезда на очки против троих. Нужно первое или второе место",
                        before = new[] { Say("mila", "Два заезда, очки складываются. Ошибся в первом – исправляй во втором"), Say("rita", "Не рискуй с самого начала. Ровный заезд лучше одного красивого поворота") },
                        won = new[] { Say("mila", "Ладно. Завтра только ты и я") },
                        lost = new[] { Say("mila", "Слишком далеко от отбойника. Смелее") }
                    },
                    new StoryEvent
                    {
                        id = "drift-5", parts = "tires", score = 24500, title = "Ближе к стене", rival = "mila", kind = RaceKind.Drift, day = 2, mark = "m5e34", skill = 3f, reward = 1800,
                        about = "Ночной заезд, один на один",
                        before = new[] { Say("mila", "Ночью отбойник видно хуже. Зато искры красивее") },
                        won = new[] { Say("mila", "Лис тебя ждёт. Не верь ни одному его слову") },
                        lost = new[] { Say("mila", "Рано отпускаешь. Держи до самого края") }
                    },
                    new StoryEvent
                    {
                        id = "drift-6", parts = "tires", score = 27000, title = "Лис", rival = "fox", kind = RaceKind.Drift, runs = 2, day = 1, mark = "m5e34", skill = 3f, reward = 2600, boss = true, prize = "rx7", prizeStage = 2f,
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
                    id = "drift-side", title = "Заезд на деньги", rival = "yura", side = true, kind = RaceKind.Drift, reward = 800,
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
                        id = "village-1", margin = 0.022f, sharp = true, title = "По деревне", rival = "mitya", kind = RaceKind.Circuit, course = "country", mark = "rx7", temper = 0.4f, reward = 3000,
                        about = "Круг по деревенским дорогам, один на один",
                        before = new[] { Say("mitya", "Здорово! Тут правило одно: кур не давить. Остальное можно"), Say("rita", "Дорога узкая, за холмами повороты не видно. Поглядывай на карту") },
                        won = new[] { Say("mitya", "Вот это да! А я ведь тут каждую кочку по имени знаю") },
                        lost = new[] { Say("mitya", "Ты на гребне газ сбрасывай, а то летишь дольше, чем едешь") }
                    },
                    new StoryEvent
                    {
                        id = "village-2", margin = 0.006f, sharp = true, title = "Первая пыль", rival = "lyuba", kind = RaceKind.Circuit, course = "rally", day = 1, mark = "rx7", temper = 0.4f, reward = 3500,
                        about = "Круг по грунтовому кольцу, один на один",
                        before = new[] { Say("lyuba", "Грунт не любит резких. Повернул раньше, чем хочется, и жди"), Say("rita", "Тормозной путь здесь вдвое длиннее. Зато занос помогает повернуть") },
                        won = new[] { Say("lyuba", "Чисто. Дед будет спрашивать, кто ты") },
                        lost = new[] { Say("lyuba", "Торопишься. Земля всё равно быстрее тебя") }
                    },
                    new StoryEvent
                    {
                        id = "village-time", parts = "chassis", margin = 0.0095f, title = "Сельский спринт", rival = "rita", kind = RaceKind.Circuit, timed = true, course = "country", mark = "rx7", reward = 5600,
                        about = "Один круг на время со старта с места",
                        before = new[] { Say("rita", "На трассе только ты. Пройди все ворота и уложись в лимит") },
                        won = new[] { Say("rita", "Уложился. Время записала") },
                        lost = new[] { Say("rita", "Лимит тот же. Попробуй раньше открыть газ на выходе") }
                    },
                    new StoryEvent
                    {
                        id = "village-3", ease = -0.15f, parts = "chassis engine", title = "Захар меряется", rival = "zahar", kind = RaceKind.Drag, day = 1, mark = "rx7", power = 1.9902f, real = 1.9902f, lag = 0f, realLag = 0f, start = 0.28f, reward = 5500,
                        about = "Драг на четверть мили, один на один",
                        before = new[] { Say("zahar", "Я трактором столбы дёргаю. А это так, легковая. Поехали, померяемся"), Say("rita", "М5 у него злая, как он сам. Не зевай на старте") },
                        won = new[] { Say("zahar", "Хм. Сильная. Уважаю") },
                        lost = new[] { Say("zahar", "Каши мало ест твоя машина") }
                    },
                    new StoryEvent
                    {
                        id = "village-4", parts = "chassis engine", margin = 0.0045f, sharp = true, title = "Тася и трамплины", rival = "tasya", kind = RaceKind.Circuit, course = "rally", laps = 2, mark = "rx7", temper = 0.5f, reward = 5700,
                        about = "Два круга по грунту, один на один",
                        before = new[] { Say("tasya", "Перед трамплином выровняй руль, иначе приземлишься в поле. Проверено мной, дважды") },
                        won = new[] { Say("tasya", "Красиво летаешь. И, что важнее, красиво садишься") },
                        lost = new[] { Say("tasya", "Видишь, поле мягкое. Давай ещё раз") }
                    },
                    new StoryEvent
                    {
                        id = "village-5", parts = "chassis engine tires", margin = 0.01f, sharp = true, title = "Ярмарка", rival = "lyuba", others = new[] { "mitya", "zahar", "tasya" }, kind = RaceKind.Circuit, course = "country", laps = 2, day = 1, mark = "rx7", temper = 0.4f, top = 2,
                        reward = 4200, about = "Два круга против всей деревни. Нужно первое или второе место",
                        before = new[] { Say("mitya", "Все пришли смотреть, даже председатель! Не подведи"), Say("rita", "Четверо на узкой дороге. Первый поворот лучше уступить, чем ловить в нём забор") },
                        won = new[] { Say("semyonych", "Видел я тебя. Приходи утром на кольцо. Свою машину помой, моя и так хороша") },
                        lost = new[] { Say("tasya", "Почти! Председатель за тебя болел, между прочим") }
                    },
                    new StoryEvent
                    {
                        id = "village-6", parts = "chassis engine tires", margin = 0.0011f, sharp = true, title = "Семёныч", rival = "semyonych", kind = RaceKind.Circuit, course = "rally", laps = 2, mark = "rx7", temper = 0.6f, reward = 5000, boss = true,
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
                    id = "village-side", title = "Заезд на деньги", rival = "mitya", side = true, kind = RaceKind.Circuit, course = "rally", reward = 1300,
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
                        id = "strip-1", ease = 1.5f, title = "Нижняя ступенька", rival = "gosha", kind = RaceKind.Drag, mark = "s1", power = 2.0378f, real = 2.0142f, lag = 0f, realLag = 0f, start = 0.51f, reward = 3600,
                        about = "Драг на четверть мили, один на один",
                        before = new[] { Say("gosha", "Я тут самый медленный. Это я не прибедняюсь, это ты сейчас про остальных подумай") },
                        won = new[] { Say("gosha", "Ну всё, иди выше. Инну не разглядывай, она формулы считает") },
                        lost = new[] { Say("gosha", "Я самый медленный, помнишь? Загляни к Рите") }
                    },
                    new StoryEvent
                    {
                        id = "strip-2", ease = 1.05f, title = "По формуле", rival = "inna", kind = RaceKind.Drag, day = 1, mark = "s1", power = 2.0333f, real = 2.0225f, lag = 0f, realLag = 0f, start = 0.42f, reward = 4000,
                        about = "Драг на закате, один на один",
                        before = new[] { Say("inna", "Я посчитала твоё время по весу и мощности. Хочешь, скажу заранее, чем кончится?") },
                        won = new[] { Say("inna", "Значит, в формуле не хватает водителя. Исправлю") },
                        lost = new[] { Say("inna", "Совпало до сотой. Меняй вес или мощность, и формула изменится") }
                    },
                    new StoryEvent
                    {
                        id = "strip-3", ease = 0.4f, title = "Тысяча сил Рашида", rival = "rashid", kind = RaceKind.Drag, day = 2, mark = "s1", power = 2.0019f, real = 1.9964f, lag = 0f, realLag = 0f, start = 0.34f, reward = 4300,
                        about = "Ночной драг, один на один",
                        before = new[] { Say("rashid", "Мотор собирали три года. Проигрывать ему нельзя, он обидится"), Say("rita", "Zenith раскручивается к середине прямой. Всё решит твой старт") },
                        won = new[] { Say("rashid", "Мотор я успокою. А тебе скажу спасибо: давно так не ехал") },
                        lost = new[] { Say("rashid", "Не расстраивайся. Три года – и у тебя будет такой же") }
                    },
                    new StoryEvent
                    {
                        id = "strip-4", ease = -0.2f, title = "Кира считает до ста", rival = "kira", kind = RaceKind.Drag, day = 2, mark = "s1", power = 1.9998f, real = 2.002f, lag = 0f, realLag = 0f, start = 0.28f, reward = 4400,
                        about = "Ночной драг, один на один",
                        before = new[] { Say("kira", "Сотня за две с половиной секунды. Успеешь моргнуть один раз") },
                        won = new[] { Say("kira", "Моргнула я. Бывает. Ноль уже греет резину") },
                        lost = new[] { Say("kira", "У меня полный привод. Ищи сцепление, а не силы") }
                    },
                    new StoryEvent
                    {
                        id = "strip-5", parts = "chassis", margin = 0.01f, sharp = true, title = "Большое кольцо", rival = "kira", others = new[] { "rashid", "inna", "gosha" }, kind = RaceKind.Circuit, course = "cityring", day = 1, mark = "s1", temper = 0.5f, top = 2,
                        reward = 3500, about = "Круг по городскому кольцу против всей лестницы. Нужно первое или второе место",
                        before = new[] { Say("gosha", "Раз в год едем с поворотами. Чтобы не забыть, зачем нужен руль"), Say("rita", "На длинных прямых держись за чужой машиной: там воздух легче") },
                        won = new[] { Say("zero", "Поворачивать умеешь. Теперь покажи, умеешь ли прямо") },
                        lost = new[] { Say("inna", "Ты теряешь на торможении одиннадцать процентов времени. Я записала") }
                    },
                    new StoryEvent
                    {
                        id = "strip-6", ease = -1.01f, parts = "chassis engine", title = "Ноль. Прямая", rival = "zero", kind = RaceKind.Drag, day = 2, mark = "s1", power = 2.0284f, real = 2.0504f, lag = 0f, realLag = 0f, start = 0.21f, reward = 4900, boss = true,
                        about = "Босс района, первый заезд из двух: драг",
                        before = new[] { Say("zero", "Триста двенадцать заездов. Триста двенадцать побед. Садись"), Say("rita", "Он не волнуется вообще. Зато и рисковать не привык") },
                        won = new[] { Say("zero", "Триста двенадцать и одно. Интересное чувство. Давай ещё, но с поворотами") },
                        lost = new[] { Say("zero", "Триста тринадцать") }
                    },
                    new StoryEvent
                    {
                        id = "strip-7", parts = "chassis engine", margin = 0.001f, sharp = true, title = "Ноль. Два круга ночи", rival = "zero", kind = RaceKind.Circuit, course = "cityring", laps = 2, day = 2, mark = "s1", temper = 0.7f, reward = 5500, boss = true,
                        prize = "gt500", prizeStage = 1f, about = "Босс района, второй заезд: два круга по ночному кольцу. Приз – его Rattler 500",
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
                    id = "strip-side", title = "Заезд на деньги", rival = "gosha", side = true, kind = RaceKind.Drag, reward = 1600,
                    about = "Драг или круг по городу со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Спуск", place = "Перевал и лес", crew = "Горная команда Веры", marker = "story-pass",
                next = "Перевал твой. В деловом центре ждёт Марк",
                intro = new[]
                {
                    Say("vera", "Все, кто сюда доехал, хорошо ездят. Поэтому про скорость мы тут не говорим"),
                    Say("vera", "Говорим про тормоза, про сцепление и про то, что за ограждением двести метров воздуха"),
                    Say("rita", "Горная команда. Проверь тормоза и подвеску, на спуске они важнее мотора")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "pass-1", margin = 0.019f, sharp = true, title = "Старый волк", rival = "oleg", kind = RaceKind.Circuit, course = "forest", mark = "gt500", temper = 0.5f, reward = 2500,
                        about = "Круг по лесному кольцу, один на один",
                        before = new[] { Say("oleg", "Я тут спасателем двадцать лет. Знаю, где вылетают. Тебя предупреждать не буду") },
                        won = new[] { Say("oleg", "И не вылетаешь. Скучная у меня с тобой работа") },
                        lost = new[] { Say("oleg", "Живой, целый. Уже хорошо. Едем снова?") }
                    },
                    new StoryEvent
                    {
                        id = "pass-2", margin = 0.0045f, sharp = true, title = "Яна улыбается", rival = "yana", kind = RaceKind.Circuit, course = "pass", day = 1, mark = "gt500", temper = 0.5f, reward = 2600,
                        about = "Горный перевал на закате, один на один",
                        before = new[] { Say("yana", "Вид отличный! Посмотри сейчас, потом будет некогда"), Say("rita", "В гору решает мотор, на спуске – тормоза. Перегреешь их, и машина не остановится") },
                        won = new[] { Say("yana", "Ха! Теперь ты понимаешь, почему я всегда улыбаюсь?") },
                        lost = new[] { Say("yana", "Закат виноват, да? Я в первый раз тоже на него засмотрелась") }
                    },
                    new StoryEvent
                    {
                        id = "pass-3", parts = "tires", margin = 0.01f, sharp = true, title = "Перевал ночью", rival = "oleg", kind = RaceKind.Circuit, course = "pass", day = 2, mark = "gt500", temper = 0.6f, reward = 2800,
                        about = "Ночной перевал, один на один",
                        before = new[] { Say("oleg", "Ночью видно только то, что освещают фары. Остальное надо помнить") },
                        won = new[] { Say("oleg", "Запомнилась дорога. Вере понравится") },
                        lost = new[] { Say("oleg", "Третий поворот после моста. Его все забывают") }
                    },
                    new StoryEvent
                    {
                        id = "pass-4", parts = "tires", margin = 0.004f, sharp = true, title = "Вся гора", rival = "vera", others = new[] { "yana", "oleg", "zero" }, kind = RaceKind.Circuit, course = "forest", laps = 2, day = 1, mark = "gt500", temper = 0.5f, top = 2,
                        reward = 3000, about = "Два круга по лесу против команды Веры и гостя. Нужно первое или второе место",
                        before = new[] { Say("zero", "Вера позвала и меня. Хочу научиться поворачивать, пока ты рядом"), Say("vera", "Посмотрим, как ты едешь, когда вокруг тесно") },
                        won = new[] { Say("vera", "Хорошо. Осталось двое: ты и я") },
                        lost = new[] { Say("yana", "Ты справишься. Мы все сюда со второго раза попали") }
                    },
                    new StoryEvent
                    {
                        id = "pass-time", parts = "tires chassis", margin = 0.01f, title = "Контрольный спуск", rival = "rita", kind = RaceKind.Circuit, timed = true, course = "pass", mark = "gt500", reward = 3200,
                        about = "Один круг на время со старта с места",
                        before = new[] { Say("rita", "На трассе только ты. Пройди все ворота и уложись в лимит") },
                        won = new[] { Say("rita", "Уложился. Время записала") },
                        lost = new[] { Say("rita", "Лимит тот же. Попробуй раньше открыть газ на выходе") }
                    },
                    new StoryEvent
                    {
                        id = "pass-5", parts = "tires chassis", margin = 0.0009f, sharp = true, title = "Вера. Лес", rival = "vera", kind = RaceKind.Circuit, course = "forest", laps = 2, mark = "gt500", temper = 0.6f, reward = 3600, boss = true,
                        about = "Босс района, первый заезд из двух: два круга по лесу",
                        before = new[] { Say("vera", "Я не буду ждать твоей ошибки. Я просто поеду чисто. Попробуй так же"), Say("rita", "Её Neun RS крутится до девяти тысяч и держит дорогу, как никто. Терпение, и всё получится") },
                        won = new[] { Say("vera", "Чисто. Тогда ночью на перевале. Там и решим") },
                        lost = new[] { Say("vera", "Одна лишняя коррекция в каждом повороте. Убери их, и ты быстрее меня") }
                    },
                    new StoryEvent
                    {
                        id = "pass-6", parts = "tires chassis", margin = 0.0008f, sharp = true, title = "Вера. Последний спуск", rival = "vera", kind = RaceKind.Circuit, course = "pass", day = 2, mark = "gt500", temper = 0.7f, reward = 4100, boss = true,
                        prize = "gt3", prizeStage = 3f, about = "Босс района, второй заезд: ночной перевал. Приз – Falkner Neun RS Веры",
                        before = new[]
                        {
                            Say("vera", "Все, кто тебе проиграл, сейчас стоят внизу и смотрят на огни. Арсен пришёл пешком"),
                            Say("rita", "Помнишь первый день? Заводская Sylph и пустые карманы. Поезжай. Я подожду внизу")
                        },
                        won = new[]
                        {
                            Say("vera", "Вот и всё. Neun RS твоя, и гора тоже. Береги тормоза"),
                            Say("arsen", "Двадцать лет ждал, кто нас всех объедет. Хорошо, что дождался"),
                            Say("fox", "А машину мне так никто и не помыл. Ладно, сегодня прощаю"),
                            Say("rita", "Все районы твои, кроме одного. Звонили из делового центра. Голос вежливый, ничего хорошего")
                        },
                        lost = new[] { Say("vera", "Никто никуда не уходит. Поднимайся ещё раз") }
                    }
                },
                side = new StoryEvent
                {
                    id = "pass-side", title = "Заезд на деньги", rival = "yana", side = true, kind = RaceKind.Circuit, course = "pass", reward = 1800,
                    about = "Драг, лес или перевал со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Большой город", place = "Деловой центр", crew = "Клуб Марка", marker = "story-center",
                next = "Деловой центр твой. На полигоне ждёт Нина Сергеевна",
                intro = new[]
                {
                    Say("mark", "Добрый вечер. Марк. Деловой центр, верхний этаж. Весь верхний этаж. Слышал про перевал. Мило"),
                    Say("mark", "У нас тут клуб. Новичкам в нём не место, но ради смеха дверь откроем"),
                    Say("rita", "Не обижайся, он со всеми так. Моторы у них большие, на старте бывает тесно. Детали для сильных машин стоят дорого, трать с умом")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "center-1", margin = 0.018f, sharp = true, title = "Дресс-код", rival = "stas", kind = RaceKind.Circuit, course = "city", laps = 2, day = 1, mark = "gt3", temper = 0.4f, reward = 5300,
                        about = "Два круга по кварталам, один на один",
                        before = new[] { Say("stas", "Марк Андреевич просил передать, что без галстука не пускают. Я передал. Поехали?"), Say("rita", "Стас возит его каждый день. Плавно возит. Не обманись") },
                        won = new[] { Say("stas", "Передам, что галстук не нужен") },
                        lost = new[] { Say("stas", "Плавнее. Представь, что сзади человек пьёт кофе") }
                    },
                    new StoryEvent
                    {
                        id = "center-2", margin = 0.004f, sharp = true, title = "Пробка", rival = "ella", kind = RaceKind.Circuit, others = new[] { "kira", "yana", "stas", "rashid" }, course = "cityring", laps = 2, day = 0, mark = "gt3", temper = 0.5f, top = 2, reward = 5500,
                        about = "Два круга по большому кольцу, на старте шестеро. Нужно первое или второе место",
                        before = new[] { Say("ella", "Шесть машин на одной улице. У нас это называется пробкой"), Say("rashid", "О, знакомое лицо! Не толкайся, мотор у меня нервный") },
                        won = new[] { Say("ella", "Аккуратно. Ни одной царапины на чужом искусстве") },
                        lost = new[] { Say("ella", "Место было. Ты его всем уступаешь, это вежливо, но медленно") }
                    },
                    new StoryEvent
                    {
                        id = "center-3", ease = -0.2f, title = "До светофора", rival = "ella", kind = RaceKind.Drag, length = 0, day = 2, mark = "gt3", power = 2.9957f, real = 2.9993f, lag = 0f, realLag = 0f, start = 0.28f, reward = 6000,
                        about = "Ночной драг на четверть мили",
                        before = new[] { Say("ella", "Такую машину вешают на стену. А я на ней езжу"), Say("rita", "Она лёгкая, а турбины просыпаются поздно. Уходи вперёд сразу") },
                        won = new[] { Say("ella", "Красиво. Я бы это купила, если бы продавалось") },
                        lost = new[] { Say("ella", "Картины не торопятся. А я тороплюсь") }
                    },
                    new StoryEvent
                    {
                        id = "center-4", parts = "chassis", margin = 0.01f, sharp = true, title = "Фора", rival = "mark", kind = RaceKind.Circuit, course = "cityring", laps = 1, day = 2, mark = "gt3", temper = 0.5f, delay = 6f, reward = 6500,
                        about = "Круг по большому кольцу. Марк стартует на шесть секунд позже",
                        before = new[] { Say("mark", "Начинать вместе скучно. Даю тебе шесть секунд. Потом догоню"), Say("rita", "У Titan полторы тысячи сил. На прямой он тебя съест, а в поворотах ему тяжело. Не трать фору на ошибки") },
                        won = new[] { Say("mark", "Секундомер врёт. Бывает. Давай обсудим кое-что другое") },
                        lost = new[] { Say("mark", "Шесть секунд. И куда они делись?") }
                    },
                    new StoryEvent
                    {
                        id = "center-5", parts = "chassis tires", margin = 0.01f, sharp = true, title = "Предложение", rival = "ella", kind = RaceKind.Circuit, others = new[] { "stas", "yana", "kira" }, course = "city", laps = 3, day = 2, mark = "gt3", temper = 0.6f, deal = 20000,
                        offer = Say("mark", "Займи второе место, и двадцать тысяч твои. Никто не узнает. Берёшь?"),
                        taken = new[] { Say("mark", "Приятно иметь дело. Деньги уже на счету. Титул я защищу сам, приезжай ночью на кольцо"), Say("rita", "Второе место, как заказывали. Деньги пустим на детали. А люди такое помнят") },
                        refused = new[] { Say("mark", "Жаль. Гордость плохо меняется на деньги"), Say("rita", "Вот теперь поехали. Арсен звонил: наши все смотрят") },
                        reward = 7500,
                        about = "Три круга по ночным кварталам против клуба. Нужна только победа",
                        before = new[] { Say("mark", "В субботу весь клуб ставит на тебя. Это большие деньги, и текут они не туда"), Say("rita", "Мне это уже не нравится") },
                        won = new[] { Say("ella", "Я ставила на тебя. Теперь есть на что купить раму"), Say("mark", "Значит, по-плохому. Большое кольцо, ночь, и поеду я сам") },
                        lost = new[] { Say("ella", "Проиграть бесплатно. Это уже почти искусство") }
                    },
                    new StoryEvent
                    {
                        id = "center-6", parts = "chassis tires", margin = 0.0008f, sharp = true, title = "Марк. Большое кольцо", rival = "mark", kind = RaceKind.Circuit, course = "cityring", laps = 2, day = 2, mark = "gt3", temper = 0.7f, boss = true, prize = "p1", prizeStage = 2f, reward = 9000,
                        about = "Босс района: два круга по ночному кольцу. Приз – Kestrel K1 из его коллекции",
                        before = new[] { Say("mark", "Titan стоит как три этажа. Я не привык, чтобы такие вещи кого-то ждали"), Say("rita", "Он тяжёлый. На торможении ты быстрее. Там и обгоняй") },
                        won = new[] { Say("mark", "Titan отдать не могу, он в залоге у банка. Держи Kestrel из коллекции. Он точно мой, я проверял"), Say("mark", "И не улыбайся. В большом заезде деньги не помогают. Я пробовал"), Say("rita", "Гиперкар. В моём гараже. Погоди, я сяду. И тебе записка с полигона: «Явиться к восьми. Нина Сергеевна»") },
                        lost = new[] { Say("mark", "Я же говорил, не место. Кофе на первом этаже бесплатный") }
                    }
                },
                side = new StoryEvent
                {
                    id = "center-side", title = "Заезд на деньги", rival = "stas", side = true, kind = RaceKind.Circuit, course = "city", reward = 2200,
                    about = "Драг или круг по городу со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Равные", place = "Полигон", crew = "Школа Нины Сергеевны", marker = "story-equal",
                next = "Экзамен сдан. На драг-полосе ждёт ночная смена",
                intro = new[]
                {
                    Say("nina", "Опоздание четыре минуты. Садись. Меня зовут Нина Сергеевна, я сорок лет учу людей ездить. Веру тоже учила я"),
                    Say("nina", "Свою машину оставь за воротами. Здесь у всех одинаковые, поэтому жаловаться будет не на что"),
                    Say("rita", "Детали тут не помогут, все едут на одном и том же. Зато деньги целее. Слушай её, я у неё дважды пересдавала")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "equal-1", margin = 0.017f, sharp = true, title = "Четыре Ладьи", rival = "kostya", kind = RaceKind.Circuit, others = new[] { "yura", "mitya" }, loan = "vaz2107", loanStage = 2f, course = "track", laps = 2, day = 0, mark = "vaz2107", temper = 0.2f, reward = 1200,
                        about = "Два круга по полигону, все на одинаковых «Ладьях»",
                        before = new[] { Say("kostya", "Помнишь меня? Теперь все на таких! Наконец-то честно"), Say("nina", "Четыре одинаковые машины. Разница только в том, кто сидит за рулём") },
                        won = new[] { Say("kostya", "Опять ты! Зато я второй. Или третий. Не считал") },
                        lost = new[] { Say("kostya", "Я тебя обогнал?! Подожди, я позвоню дедушке") }
                    },
                    new StoryEvent
                    {
                        id = "equal-2", margin = 0.0045f, sharp = true, title = "Краш-тест", rival = "fedya", kind = RaceKind.Circuit, loan = "ae86", loanStage = 3f, course = "forest", laps = 1, day = 0, mark = "ae86", temper = 0.4f, reward = 1300,
                        about = "Круг по лесу на Torune 86, один на один",
                        before = new[] { Say("fedya", "Я испытатель. По будням разбиваю машины. Сегодня выходной, постараюсь не разбивать"), Say("nina", "Машина лёгкая, мотор слабый. Сбросишь скорость лишний раз – обратно не наберёшь") },
                        won = new[] { Say("fedya", "Обе машины целы. На работе мне не поверят") },
                        lost = new[] { Say("fedya", "Рано тормозишь. Я вот обычно совсем не торможу, но это по работе") }
                    },
                    new StoryEvent
                    {
                        id = "equal-3", ease = 1.22f, title = "Рефлекс", rival = "liza", kind = RaceKind.Drag, loan = "r35", loanStage = 2f, length = 0, day = 1, mark = "r35", power = 2f, real = 2f, lag = 0f, realLag = 0.0003f, start = 0.4379f, reward = 1400,
                        about = "Четверть мили на одинаковых Raijin R5",
                        before = new[] { Say("liza", "Машины одинаковые до последнего болта. Всё, что различается, – это ты"), Say("rita", "Моторы равны. Выиграет тот, кто раньше уйдёт на зелёный. Но не раньше зелёного") },
                        won = new[] { Say("liza", "Несколько сотых. Вот они, на графике. Красивые") },
                        lost = new[] { Say("liza", "Реакция. Больше искать негде, остальное совпало") }
                    },
                    new StoryEvent
                    {
                        id = "equal-4", score = 27200, title = "Пересдача", rival = "fox", kind = RaceKind.Drift, loan = "rx7", loanStage = 3f, runs = 2, mark = "rx7", skill = 3f, reward = 1500,
                        about = "Два заезда на очки, оба на Kaze 7",
                        before = new[] { Say("nina", "Лис пересдаёт восьмой год. Боком умеет, по учебнику – нет"), Say("fox", "Учебник скучный. Там ни одной картинки с дымом") },
                        won = new[] { Say("fox", "Опять завалил. Ничего, девятый год счастливый") },
                        lost = new[] { Say("fox", "Сдал! Меня наконец отпускают? Нет? Опять нет?") }
                    },
                    new StoryEvent
                    {
                        id = "equal-5", margin = 0.0035f, sharp = true, title = "Колонна", rival = "vera", kind = RaceKind.Circuit, others = new[] { "liza", "oleg", "fedya" }, loan = "p911", loanStage = 2f, course = "country", laps = 2, day = 1, mark = "p911", temper = 0.4f, top = 2, reward = 1600,
                        about = "Два круга по сельским дорогам на Neun 4S против четверых. Нужно первое или второе место",
                        before = new[] { Say("vera", "Привет. Я здесь тоже ученица. Это на всю жизнь"), Say("nina", "Пятеро, дорога узкая. Обгон – это решение, а не надежда") },
                        won = new[] { Say("nina", "Удовлетворительно. Это высокая оценка. Завтра экзамен") },
                        lost = new[] { Say("vera", "Ты идёшь на обгон там, где места нет. Подожди один поворот") }
                    },
                    new StoryEvent
                    {
                        id = "equal-6", margin = 0.0008f, sharp = true, title = "Экзамен. Грунт", rival = "nina", kind = RaceKind.Circuit, loan = "s1", loanStage = 2f, course = "rally", laps = 1, day = 0, mark = "s1", temper = 0.4f, boss = true, reward = 1800,
                        about = "Босс района, первая часть экзамена: круг по грунту на Quadra S1",
                        before = new[] { Say("nina", "Экзамен из двух частей. Первая – земля. Семёныч сдал её с третьего раза и до сих пор спорит") },
                        won = new[] { Say("nina", "Руль спокойный, взгляд далеко. Готовься ко второй части") },
                        lost = new[] { Say("nina", "Смотришь на капот. Смотри туда, где будешь через три секунды") }
                    },
                    new StoryEvent
                    {
                        id = "equal-7", margin = 0.0007f, sharp = true, title = "Экзамен. Скорость", rival = "nina", kind = RaceKind.Circuit, loan = "gemera", loanStage = 2f, course = "track", laps = 3, day = 1, mark = "gemera", temper = 0.5f, boss = true, prize = "gemera", prizeStage = 2f, reward = 2200,
                        about = "Босс района, вторая часть: три круга по полигону на Gemini. Она же и приз",
                        before = new[] { Say("nina", "Nordhelm Gemini. Четыре места. Я вожу на ней учеников, и они всю дорогу молчат"), Say("rita", "На полигоне её никто не обгонял. Она этот полигон и строила") },
                        won = new[] { Say("nina", "Отлично. Второй раз в жизни ставлю эту оценку. Первую получил Хозяин"), Say("nina", "Gemini забирай, тебе нужнее. Пассажиров пристёгивай"), Say("rita", "Про Хозяина потом. Тебя зовут на драг-полосу. Ночью, конечно") },
                        lost = new[] { Say("nina", "Хорошо, но не отлично. Приходи завтра, я всегда здесь") }
                    }
                },
                side = new StoryEvent
                {
                    id = "equal-side", title = "Заезд на деньги", rival = "fedya", side = true, kind = RaceKind.Circuit, course = "track", reward = 2400,
                    about = "Драг, круг по полигону или по лесу на своей машине. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Миля", place = "Драг-полоса", crew = "Ночная смена", marker = "story-mile",
                next = "Полоса твоя. Начинается отбор на большой заезд",
                intro = new[]
                {
                    Say("boris", "Здорово. Фуру поставил, до утра свободен. У нас все такие: кто со смены, кто перед сменой"),
                    Say("asya", "Четверть мили – это для тех, кто торопится. У нас половина и целая"),
                    Say("rita", "На длинной прямой решает не старт, а конец: мощность, передачи и воздух. Закись включай, когда машина уже держится за дорогу")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "mile-1", ease = 1.5f, title = "Порожняком", rival = "boris", kind = RaceKind.Drag, length = 1, day = 2, mark = "gemera", power = 2.0648f, real = 1.9248f, lag = 0f, realLag = 0f, start = 0.56f, reward = 4200,
                        about = "Половина мили ночью, один на один",
                        before = new[] { Say("boris", "Без прицепа она у меня летает. С прицепом тоже, но штрафуют") },
                        won = new[] { Say("boris", "Вот это тяга. Тебе бы фуру водить") },
                        lost = new[] { Say("boris", "На длинной дороге нужно терпение. И литры") }
                    },
                    new StoryEvent
                    {
                        id = "mile-2", margin = 0.004f, sharp = true, title = "Вызов", rival = "asya", kind = RaceKind.Circuit, course = "track", laps = 2, day = 2, mark = "gemera", temper = 0.5f, delay = 4f, reward = 4400,
                        about = "Два круга по полигону. Ася выезжает на четыре секунды позже",
                        before = new[] { Say("asya", "Вызов приняла. У тебя четыре секунды, потом выезжаю. Мне все уступают"), Say("rita", "Догонять – её работа. Твоя – не смотреть в зеркало") },
                        won = new[] { Say("asya", "Не догнала. Пульс сто сорок, давно такого не было") },
                        lost = new[] { Say("asya", "Жить будешь. Едем ещё раз") }
                    },
                    new StoryEvent
                    {
                        id = "mile-3", ease = -0.25f, title = "Новая арифметика", rival = "zero", kind = RaceKind.Drag, length = 2, day = 2, mark = "gemera", power = 2.0271f, real = 2.0483f, lag = 0f, realLag = 0f, start = 0.26f, reward = 4800,
                        about = "Целая миля, один на один",
                        before = new[] { Say("zero", "Побед много, поражений мало. Для статистики это плохо"), Say("rita", "Он теперь учится поворачивать. Но миля по-прежнему прямая") },
                        won = new[] { Say("zero", "Поражений прибавилось. Начинаю привыкать") },
                        lost = new[] { Say("zero", "Ещё одна победа. Спасибо, мне это было нужно") }
                    },
                    new StoryEvent
                    {
                        id = "mile-time", parts = "chassis", margin = 0.01f, title = "Ночная квалификация", day = 2, rival = "rita", kind = RaceKind.Circuit, timed = true, course = "track", mark = "gemera", reward = 5000,
                        about = "Один круг на время со старта с места",
                        before = new[] { Say("rita", "На трассе только ты. Пройди все ворота и уложись в лимит") },
                        won = new[] { Say("rita", "Уложился. Время записала") },
                        lost = new[] { Say("rita", "Лимит тот же. Попробуй раньше открыть газ на выходе") }
                    },
                    new StoryEvent
                    {
                        id = "mile-4", parts = "chassis", margin = 0.0038f, sharp = true, title = "Пересменка", rival = "boris", kind = RaceKind.Circuit, others = new[] { "asya", "zero", "kira" }, course = "track", laps = 3, day = 0, mark = "gemera", temper = 0.6f, top = 2, reward = 5200,
                        about = "Три круга по полигону против всей смены. Нужно первое или второе место",
                        before = new[] { Say("boris", "Шесть утра. Все со смены, все злые. Лучшее время для гонки"), Say("asya", "Кто разобьётся, того везу я. Так что давайте без этого") },
                        won = new[] { Say("tihon", "Видел вас с башни. Ночью полоса свободна. Прошу на старт") },
                        lost = new[] { Say("boris", "Поспи и приезжай. Спящим тут нельзя") }
                    },
                    new StoryEvent
                    {
                        id = "mile-5", ease = -1.04f, parts = "chassis engine weight", title = "Тихон. Половина", rival = "tihon", kind = RaceKind.Drag, length = 1, day = 2, mark = "gemera", power = 1.5867f, real = 1.3526f, lag = -0.01f, realLag = -0.01f, start = 0.22f, boss = true, reward = 5700,
                        about = "Босс района, первый заезд из двух: половина мили",
                        before = new[] { Say("tihon", "Полоса свободна. Ветер слабый. Взлёт разрешаю"), Say("rita", "Он со всеми так разговаривает. А Furioso поёт на двенадцать цилиндров, не заслушайся") },
                        won = new[] { Say("tihon", "Принято. Набирайте высоту. Следующая полоса – миля") },
                        lost = new[] { Say("tihon", "Посадка жёсткая. Заходите ещё раз") }
                    },
                    new StoryEvent
                    {
                        id = "mile-6", ease = -1.05f, parts = "chassis engine weight", title = "Тихон. Миля", rival = "tihon", kind = RaceKind.Drag, length = 2, day = 2, mark = "gemera", power = 1.6946f, real = 1.6153f, lag = -0.01f, realLag = -0.01f, start = 0.2f, boss = true, prize = "revuelto", prizeStage = 2f, reward = 6000,
                        about = "Босс района, второй заезд: целая миля. Приз – его Torrente Furioso",
                        before = new[] { Say("tihon", "Я каждую ночь сажаю самолёты. Они тяжёлые, а садятся мягко. Хочу проиграть так же"), Say("rita", "Проигрывать он не собирается, не верь. Держи газ до самой линии") },
                        won = new[] { Say("tihon", "Мягкая посадка. Furioso ваш, документы в башне"), Say("tihon", "По рации передали: открыт отбор на большой заезд. Вы в списке"), Say("rita", "Это раз в год. Кто пройдёт отбор, едет против Хозяина. И там на каждом круге кто-то лишний") },
                        lost = new[] { Say("tihon", "Полоса длинная. На середине вы устали") }
                    }
                },
                side = new StoryEvent
                {
                    id = "mile-side", title = "Заезд на деньги", rival = "boris", side = true, kind = RaceKind.Drag, length = 1, reward = 2600,
                    about = "Половина мили или круг со случайным соперником. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "На вылет", place = "Лес, деревня и город", crew = "Отборочный турнир", marker = "story-cup",
                next = "Отбор пройден. Остался Хозяин",
                intro = new[]
                {
                    Say("avgusta", "Августа. Шесть лет подряд прохожу отбор и шесть лет подряд прихожу второй. Седьмого раза не будет"),
                    Say("avgusta", "Правила простые. Кончился круг – последний едет домой"),
                    Say("rita", "Рваться вперёд сразу не нужно. Нужно не оказаться последним. А на последнем круге останетесь вдвоём")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "cup-1", margin = 0.016f, sharp = true, title = "Первый тур", rival = "timur", kind = RaceKind.Circuit, others = new[] { "lyuba", "zhanna" }, course = "country", laps = 3, day = 1, mark = "revuelto", temper = 0.5f, knockout = true, reward = 4400,
                        about = "Три круга по сельскому кольцу на вылет, на старте четверо",
                        before = new[] { Say("timur", "Светофор помнишь? Я с тех пор тренируюсь на светофорах"), Say("lyuba", "Дед просил тебе не поддаваться. Я и не собиралась") },
                        won = new[] { Say("timur", "Ладно, ладно. Зато звук у меня лучше") },
                        lost = new[] { Say("lyuba", "Здесь терпят до последнего круга. Попробуй ещё раз") }
                    },
                    new StoryEvent
                    {
                        id = "cup-2", margin = 0.0038f, sharp = true, title = "Сосед", rival = "denis", kind = RaceKind.Circuit, course = "rally", laps = 1, day = 0, mark = "revuelto", temper = 0.5f, reward = 4800,
                        about = "Круг по раллийной трассе, один на один",
                        before = new[] { Say("denis", "У нас горы выше. И пыль мягче. И шашлык лучше. Поехали?"), Say("oleg", "Я буду у третьего трамплина. С носилками. На всякий случай") },
                        won = new[] { Say("denis", "Хорошо, пыль у вас лучше. Но шашлык!") },
                        lost = new[] { Say("denis", "У нас так дети ездят. Шучу. Дети у нас ездят быстрее") }
                    },
                    new StoryEvent
                    {
                        id = "cup-3", parts = "tires", margin = 0.01f, sharp = true, title = "Второй тур", rival = "kira", kind = RaceKind.Circuit, others = new[] { "denis", "rashid", "stas" }, course = "city", laps = 4, day = 2, mark = "revuelto", temper = 0.6f, knockout = true, reward = 5400,
                        about = "Четыре круга по ночным кварталам на вылет, на старте пятеро",
                        before = new[] { Say("kira", "Четыре круга, и каждый раз кто-то уезжает. Моргать не советую"), Say("stas", "Марк Андреевич смотрит из окна. Просил не царапать бордюры") },
                        won = new[] { Say("kira", "Моргнула. Опять. Сдаю глаза в ремонт") },
                        lost = new[] { Say("kira", "В городе нельзя отставать даже на метр") }
                    },
                    new StoryEvent
                    {
                        id = "cup-4", parts = "tires", margin = 0.0036f, sharp = true, title = "Полуфинал", rival = "vera", kind = RaceKind.Circuit, others = new[] { "denis" }, course = "forest", laps = 2, day = 1, mark = "revuelto", temper = 0.5f, knockout = true, reward = 5700,
                        about = "Два круга по лесу на вылет, на старте трое",
                        before = new[] { Say("vera", "Перевал ты у меня забираешь каждый раз. Посмотрим, чей лес"), Say("denis", "А я всё ещё тут. Остался ради леса. И ради обеда") },
                        won = new[] { Say("vera", "Дальше едешь ты. Так правильно. Своё место я знаю, и оно хорошее") },
                        lost = new[] { Say("vera", "Ты торопишься. Здесь два круга, а не один поворот") }
                    },
                    new StoryEvent
                    {
                        id = "cup-5", parts = "tires chassis", margin = 0.0007f, sharp = true, title = "Августа. Перевал", rival = "avgusta", kind = RaceKind.Circuit, course = "pass", laps = 1, day = 2, mark = "revuelto", temper = 0.6f, boss = true, reward = 6000,
                        about = "Финал отбора, первый заезд из двух: ночной перевал",
                        before = new[] { Say("avgusta", "Шесть лет я смотрю на его габаритные огни. Знаю о них всё. Сегодня посмотришь на мои"), Say("rita", "Regina лёгкая и злая. Августа тоже") },
                        won = new[] { Say("avgusta", "Хорошо. Остался полигон. Три круга, и всё ясно") },
                        lost = new[] { Say("avgusta", "Круглые, красные, по два с каждой стороны. Запоминай") }
                    },
                    new StoryEvent
                    {
                        id = "cup-6", parts = "tires chassis", margin = 0.0006f, sharp = true, title = "Августа. Три круга", rival = "avgusta", kind = RaceKind.Circuit, course = "track", laps = 3, day = 1, mark = "revuelto", temper = 0.7f, boss = true, prize = "laferrari", prizeStage = 3f, reward = 7000,
                        about = "Финал отбора, второй заезд: три круга по полигону. Приз – её Cavallari Regina",
                        before = new[] { Say("avgusta", "Если проиграю, к Хозяину поедешь ты. Сделай так, чтобы я об этом не жалела") },
                        won = new[] { Say("avgusta", "Забирай Regina. Надоело приезжать второй на такой красивой машине"), Say("avgusta", "Он стартует спокойно. Он всё делает спокойно. Давить начинает только на горе"), Say("rita", "Отбор пройден. Приезжай в гараж, есть разговор. Про Хозяина") },
                        lost = new[] { Say("avgusta", "Рано. Но до финала ещё есть время. Возвращайся") }
                    }
                },
                side = new StoryEvent
                {
                    id = "cup-side", title = "Заезд на деньги", rival = "denis", side = true, kind = RaceKind.Circuit, course = "country", reward = 2800,
                    about = "Драг или круг по деревне, лесу или грунту. Ехать можно сколько угодно"
                }
            },
            new StoryChapter
            {
                title = "Хозяин", place = "Вся долина", crew = "Финал большого заезда", marker = "story-final",
                next = "Долина твоя. Можно ехать на деньги и добирать детали",
                intro = new[]
                {
                    Say("rita", "Хозяина никто не видел за рулём. Кроме меня. Мотор в его Zephyr собирала я"),
                    Say("rita", "Раз в год он выигрывает большой заезд, убирает машину под чехол и ждёт следующего года"),
                    Say("hozyain", "Рита много говорит, но моторы собирает хорошо. Готовься спокойно. Гора подождёт, и я тоже")
                },
                events = new[]
                {
                    new StoryEvent
                    {
                        id = "final-1", margin = 0.015f, sharp = true, title = "Последняя ставка", rival = "mark", kind = RaceKind.Circuit, course = "cityring", laps = 2, day = 1, mark = "laferrari", temper = 0.8f, reward = 18000,
                        about = "Два круга по большому кольцу на закате, один на один",
                        before = new[] { Say("mark", "В понедельник банк забирает Titan. Значит, сегодня он ещё мой"), Say("rita", "Терять ему нечего. Такие едут быстрее всего") },
                        won = new[] { Say("mark", "Titan будет стоять в салоне. Можешь купить, если совесть позволит. Скидку не дам") },
                        lost = new[] { Say("mark", "Видишь? Когда не жалко, едется легко") }
                    },
                    new StoryEvent
                    {
                        id = "final-2", score = 27400, title = "Спор на мойку", rival = "fox", kind = RaceKind.Drift, others = new[] { "mila", "sonya" }, runs = 2, day = 1, mark = "laferrari", skill = 3f, reward = 21000,
                        about = "Два заезда на очки против Лиса, Милы и Сони. Нужна только победа",
                        before = new[] { Say("fox", "Спорим на мойку, как тогда. Только теперь я тренировался, честное слово"), Say("mila", "Не верь ни одному его слову. Он тренировался каждую ночь") },
                        won = new[] { Say("fox", "Ладно. Где у тебя губка?") },
                        lost = new[] { Say("fox", "Губка в багажнике. Теперь не шучу") }
                    },
                    new StoryEvent
                    {
                        id = "final-3", parts = "chassis", margin = 0.01f, sharp = true, title = "Репетиция", rival = "avgusta", kind = RaceKind.Circuit, others = new[] { "nina" }, course = "pass", laps = 1, day = 1, mark = "laferrari", temper = 0.5f, reward = 27000,
                        about = "Перевал против двоих. Нужна только победа",
                        before = new[] { Say("avgusta", "На горе он начинает давить. Я покажу как. Держись рядом"), Say("nina", "Места мало. Решение, а не надежда. Помнишь?") },
                        won = new[] { Say("avgusta", "Вот так. Теперь то же самое, только он не ошибётся") },
                        lost = new[] { Say("nina", "Плохо. Ещё раз. Гору можно выучить, я проверяла") }
                    },
                    new StoryEvent
                    {
                        id = "final-time", parts = "chassis tires", margin = 0.0035f, title = "Последняя проверка", rival = "rita", kind = RaceKind.Circuit, timed = true, course = "cityring", mark = "laferrari", reward = 30000,
                        about = "Один круг на время со старта с места",
                        before = new[] { Say("rita", "На трассе только ты. Пройди все ворота и уложись в лимит") },
                        won = new[] { Say("rita", "Уложился. Время записала") },
                        lost = new[] { Say("rita", "Лимит тот же. Попробуй раньше открыть газ на выходе") }
                    },
                    new StoryEvent
                    {
                        id = "final-4", ease = -1.06f, parts = "chassis tires engine weight gearbox nitro", title = "Хозяин. Миля", rival = "hozyain", kind = RaceKind.Drag, length = 2, day = 2, mark = "laferrari", power = 2.8257f, real = 2.7816f, lag = -0.012f, realLag = -0.012f, start = 0.2f, boss = true, reward = 11000,
                        about = "Последний босс, первый заезд из двух: целая миля",
                        before = new[] { Say("hozyain", "Миля прямой. Хочу услышать твой мотор. Свой я уже слышал"), Say("rita", "Zephyr построен для поворотов, а он зовёт тебя на прямую. Это проверка") },
                        won = new[] { Say("hozyain", "Хороший звук. Завтра на закате. От леса до вершины") },
                        lost = new[] { Say("hozyain", "На верхах фальшивит. Рита поймёт") }
                    },
                    new StoryEvent
                    {
                        id = "final-5", parts = "chassis tires engine weight gearbox nitro", margin = 0.0005f, sharp = true, title = "Большой заезд", rival = "hozyain", kind = RaceKind.Circuit, others = new[] { "fox", "zero", "arsen", "semyonych" }, course = "valley", laps = 1, day = 1, mark = "laferrari", temper = 0.2f, boss = true, prize = "zonda", prizeStage = 3f, leaves = new[] { "track", "city", "country", "pass" },
                        soldTo = new[] { "ella", "stas", "mark", "denis" },
                        byes = new[] { "дальше скучный асфальт. Езжай красиво", "прямая кончилась. Повороты – это твоё", "мой город позади. Слово держи", "поля проводил, а горы пусть молодые едут" },
                        soldByes = new[] { "дальше без меня. Это была работа", "просили мешать до города. Я мешал", "на двадцать тысяч я тебе уже помешал", "ничего личного. Мне обещали обед" },
                        soldBefore = new[] { Say("rita", "Друзья не приедут. Про ту субботу все узнали. Зато приехали люди Марка, и уступать они не будут"), Say("rita", "На гору всё равно поедете вдвоём. Там деньги не помогают"), Say("hozyain", "Одиннадцать побед, и ни разу не было интересно. Не подведи") },
                        soldWon = new[] { Say("hozyain", "Вот оно. Одиннадцать лет ждал, за кем придётся гнаться"), Say("hozyain", "Держи ключи от Zephyr. Раз в год за ними кто-нибудь приедет. Встречай как следует"), Say("mark", "Двадцать тысяч. Лучшее вложение в моей жизни, и оно меня обогнало"), Say("rita", "Наши смотрели снизу. Лис сказал, что сердится до вторника. Возвращайся в гараж, там уже накрывают на стол") },
                        reward = 15000,
                        about = "От леса до вершины перевала через всю долину. Приз – Ventara Zephyr R",
                        before = new[] { Say("rita", "Лис, Ноль, Арсен и Семёныч проводят тебя, каждый до своего поворота. На гору поедете вдвоём"), Say("hozyain", "Одиннадцать побед, и ни разу не было интересно. Не подведи") },
                        won = new[] { Say("hozyain", "Вот оно. Одиннадцать лет ждал, за кем придётся гнаться"), Say("hozyain", "Держи ключи от Zephyr. Раз в год за ними кто-нибудь приедет. Встречай как следует"), Say("vera", "Отсюда видно всю долину. Днём некогда было посмотреть"), Say("fox", "Zephyr я мыть не буду. Даже не проси"), Say("rita", "Помнишь первый день? Заводская Sylph и пустые карманы. Возвращайся в гараж. Он теперь наполовину твой") },
                        lost = new[] { Say("hozyain", "Гора никуда не денется. И я тоже") }
                    }
                },
                side = new StoryEvent
                {
                    id = "final-side", title = "Заезд на деньги", rival = "avgusta", side = true, kind = RaceKind.Circuit, course = "pass", reward = 3200,
                    about = "Драг, лес, перевал или большое кольцо. Ехать можно сколько угодно"
                }
            }
        };

        // На чём начинают главу. В первой главе призовой машины ещё нет.
        public static StoryEvent PrizeBefore(StoryEvent one)
        {
            int chapter = IndexOf(one);
            return chapter > 0 ? Chapters[chapter - 1].events.Last() : null;
        }

        public static IEnumerable<StoryEvent> Events => Chapters.SelectMany(c => c.events.Append(c.side));
        public static int IndexOf(StoryEvent one) => System.Array.IndexOf(Chapters, ChapterOf(one));
        public static StoryChapter ChapterOf(StoryEvent one) => System.Array.Find(Chapters, c => c.side == one || System.Array.IndexOf(c.events, one) >= 0);
    }
}
