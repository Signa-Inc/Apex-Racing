// Звук моторов для игры: dotnet run -c Release --project Tools/Audio/EngineLab -- <папка звуков> [машина]
// Каждый мотор — свои цилиндры, порядок вспышек, трубы и глушитель. Записи откликов труб из engine-sim (MIT).
using System.Numerics;

string output = args[0];
string only = args.Length > 1 ? args[1] : null;
string here = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Responses");

double[] Even(int count) => Enumerable.Range(0, count).Select(i => i * 720.0 / count).ToArray();
int[] One(int count) => new int[count];

var motors = new[]
{
    // SR20DET: чугунный коллектор, одна турбина, прямоток. Сухая злая «четвёрка».
    new MotorSpec
    {
        id = "s15", limiter = 8000, firing = Even(4), bank = One(4), header = new[] { 0.30, 0.24, 0.25, 0.33 },
        bore = 0.086, stroke = 0.086, headerDiameter = 0.040, pipeDiameter = 0.074, tailDiameter = 0.095, middle = 1.9, tail = 0.9,
        muffler = 2.1, mufflerLength = 0.42, turbine = 0.42, pressure = 5.6, rough = 0.05, intake = 0.12, intakeLength = 0.25,
        air = 0.5, drive = 1.9, high = 1.15, rooms = new[] { ("minimal_muffling_02", 0.8), ("sharp_01", 0.35) }, dry = 0.4
    },
    // RB26DETT: две турбины по три цилиндра, шесть дросселей. Плотный воющий рык.
    new MotorSpec
    {
        id = "r34", limiter = 8500, firing = Even(6), bank = new[] { 0, 1, 0, 1, 0, 1 }, header = new[] { 0.26, 0.31, 0.22, 0.27, 0.24, 0.35 },
        bore = 0.086, stroke = 0.0737, headerDiameter = 0.038, pipeDiameter = 0.066, tailDiameter = 0.10, middle = 1.5, tail = 1.1,
        muffler = 2.3, mufflerLength = 0.5, turbine = 0.34, pressure = 5.4, rough = 0.045, intake = 0.34, intakeLength = 0.21,
        air = 0.42, drive = 1.7, high = 1.05, rooms = new[] { ("minimal_muffling_01", 0.9), ("mild_exhaust", 0.3) }, dry = 0.35
    },
    // 2JZ-GTE: длинный ход, большая банка. Ниже, глаже и толще, чем RB26.
    new MotorSpec
    {
        id = "supra", limiter = 7600, firing = Even(6), bank = One(6), header = new[] { 0.42, 0.38, 0.34, 0.34, 0.38, 0.42 },
        bore = 0.086, stroke = 0.086, headerDiameter = 0.044, pipeDiameter = 0.09, tailDiameter = 0.115, middle = 2.4, tail = 1.3,
        muffler = 2.0, mufflerLength = 0.62, turbine = 0.38, pressure = 6.0, rough = 0.03, intake = 0.1, intakeLength = 0.4,
        air = 0.36, drive = 1.8, low = 1.5, high = 0.8, rooms = new[] { ("mild_exhaust", 0.7), ("smooth_39", 0.5) }, dry = 0.4
    },
    // S38B38: атмосферная «шестёрка», стальной паук 6-3-1, дроссель на каждый цилиндр. Чистый металлический крик и рёв впуска.
    new MotorSpec
    {
        id = "m5e34", limiter = 7700, firing = Even(6), bank = One(6), header = new[] { 0.82, 0.80, 0.81, 0.82, 0.80, 0.81 },
        bore = 0.0946, stroke = 0.09, headerDiameter = 0.045, pipeDiameter = 0.07, tailDiameter = 0.07, middle = 2.1, tail = 0.7,
        muffler = 2.8, mufflerLength = 0.55, turbine = 0, pressure = 5.2, rough = 0.025, intake = 0.7, intakeLength = 0.36,
        air = 0.22, drive = 1.5, high = 1.1, rooms = new[] { ("minimal_muffling_03", 0.8), ("mild_exhaust", 0.25) }, dry = 0.45
    },
    // Оппозитная «шестёрка» 911: два коллектора по три цилиндра, каждый со своим глушителем. Хриплый звонкий вой.
    new MotorSpec
    {
        id = "p911", limiter = 8400, firing = Even(6), bank = new[] { 0, 1, 0, 1, 0, 1 }, header = new[] { 0.52, 0.46, 0.61, 0.55, 0.47, 0.63 },
        bore = 0.102, stroke = 0.0775, headerDiameter = 0.045, pipeDiameter = 0.06, tailDiameter = 0.085, middle = 0.55, tail = 0.35,
        muffler = 2.2, mufflerLength = 0.33, turbine = 0, pressure = 5.0, rough = 0.03, intake = 0.4, intakeLength = 0.45,
        air = 0.3, drive = 1.7, low = 0.85, high = 1.25, rooms = new[] { ("sharp_01", 0.8), ("minimal_muffling_01", 0.4) }, dry = 0.5
    },
    // Пятицилиндровый турбомотор Audi S1: вспышка каждые 144 градуса, поэтому нота неровная, с переливом.
    new MotorSpec
    {
        id = "s1", limiter = 8200, firing = Even(5), bank = One(5), header = new[] { 0.34, 0.25, 0.22, 0.27, 0.38 },
        bore = 0.0793, stroke = 0.0864, headerDiameter = 0.040, pipeDiameter = 0.076, tailDiameter = 0.095, middle = 1.1, tail = 0.6,
        muffler = 1.6, mufflerLength = 0.3, turbine = 0.38, pressure = 6.0, rough = 0.05, intake = 0.2, intakeLength = 0.25,
        air = 0.45, drive = 2.1, low = 1.1, high = 1.15, rooms = new[] { ("minimal_muffling_02", 0.7), ("sharp_01", 0.4) }, dry = 0.45
    },
    // 4A-GE: атмосферная «четвёрка» с четырьмя дросселями, кричит до девяти тысяч.
    new MotorSpec
    {
        id = "ae86", limiter = 9300, firing = Even(4), bank = One(4), header = new[] { 0.62, 0.6, 0.61, 0.63 },
        bore = 0.081, stroke = 0.077, headerDiameter = 0.04, pipeDiameter = 0.06, tailDiameter = 0.06, middle = 1.6, tail = 0.6,
        muffler = 1.9, mufflerLength = 0.35, turbine = 0, pressure = 5.0, rough = 0.03, intake = 0.85, intakeLength = 0.3,
        air = 0.2, drive = 1.7, low = 0.8, high = 1.35, rooms = new[] { ("sharp_01", 0.7), ("minimal_muffling_03", 0.4) }, dry = 0.5
    },
    // Роторный 13B: вспышка на каждый оборот ротора, отрывистый злой треск.
    new MotorSpec
    {
        id = "rx7", limiter = 8400, firing = Even(4), bank = One(4), header = new[] { 0.2, 0.21, 0.2, 0.21 },
        bore = 0.1, stroke = 0.07, headerDiameter = 0.055, pipeDiameter = 0.08, tailDiameter = 0.11, middle = 1.2, tail = 0.5,
        muffler = 1.3, mufflerLength = 0.25, turbine = 0.4, pressure = 6.6, rough = 0.09, intake = 0.15, intakeLength = 0.2,
        air = 0.5, drive = 2.6, low = 0.9, high = 1.5, rooms = new[] { ("minimal_muffling_02", 0.9), ("sharp_01", 0.4) }, dry = 0.55
    },
    // VR38DETT: два ряда по три цилиндра, две турбины. Низкий хриплый рёв.
    new MotorSpec
    {
        id = "r35", limiter = 7100, firing = Even(6), bank = new[] { 0, 1, 0, 1, 0, 1 }, header = new[] { 0.24, 0.36, 0.29, 0.41, 0.33, 0.27 },
        bore = 0.0955, stroke = 0.0884, headerDiameter = 0.044, pipeDiameter = 0.08, tailDiameter = 0.12, middle = 1.6, tail = 0.8,
        muffler = 1.7, mufflerLength = 0.45, turbine = 0.38, pressure = 6.2, rough = 0.06, intake = 0.14, intakeLength = 0.3,
        air = 0.46, drive = 2.1, low = 1.35, high = 0.9, rooms = new[] { ("minimal_muffling_01", 0.8), ("mild_exhaust", 0.4) }, dry = 0.4
    },
    // S63: V8 с крестовым коленвалом и двумя турбинами. Густой рокот с хрипотцой.
    new MotorSpec
    {
        id = "m5f90", limiter = 7150, firing = new double[] { 0, 90, 180, 270, 360, 450, 540, 630 }, bank = new[] { 0, 1, 1, 0, 1, 0, 0, 1 }, header = new[] { 0.3, 0.38, 0.33, 0.29, 0.36, 0.31, 0.4, 0.34 },
        bore = 0.089, stroke = 0.0883, headerDiameter = 0.045, pipeDiameter = 0.08, tailDiameter = 0.115, middle = 1.7, tail = 0.9,
        muffler = 2.0, mufflerLength = 0.5, turbine = 0.36, pressure = 6.1, rough = 0.045, intake = 0.12, intakeLength = 0.3,
        air = 0.42, drive = 1.9, low = 1.5, high = 0.9, rooms = new[] { ("mild_exhaust", 0.7), ("minimal_muffling_01", 0.4) }, dry = 0.4
    },
    // Восьмиклапанная «четвёрка» с турбиной и прямотоком из водосточной трубы.
    new MotorSpec
    {
        id = "vaz2107", limiter = 7500, firing = Even(4), bank = One(4), header = new[] { 0.28, 0.22, 0.24, 0.35 },
        bore = 0.082, stroke = 0.084, headerDiameter = 0.036, pipeDiameter = 0.06, tailDiameter = 0.08, middle = 2.2, tail = 0.5,
        muffler = 1.4, mufflerLength = 0.3, turbine = 0.4, pressure = 5.6, rough = 0.1, intake = 0.2, intakeLength = 0.25,
        air = 0.55, drive = 2.4, low = 1.1, high = 1.05, rooms = new[] { ("minimal_muffling_02", 0.9), ("mild_exhaust", 0.3) }, dry = 0.45
    },
    // Predator V8: крестовый вал, компрессор. Американский гром.
    new MotorSpec
    {
        id = "gt500", limiter = 7550, firing = Even(8), bank = new[] { 0, 1, 1, 0, 1, 0, 0, 1 }, header = new[] { 0.5, 0.62, 0.55, 0.47, 0.6, 0.52, 0.66, 0.57 },
        bore = 0.0938, stroke = 0.093, headerDiameter = 0.047, pipeDiameter = 0.085, tailDiameter = 0.12, middle = 1.8, tail = 0.7,
        muffler = 1.5, mufflerLength = 0.4, turbine = 0, pressure = 6.6, rough = 0.06, intake = 0.3, intakeLength = 0.35,
        air = 0.4, drive = 2.2, low = 1.7, high = 0.95, rooms = new[] { ("minimal_muffling_03", 0.8), ("mild_exhaust", 0.4) }, dry = 0.45
    },
    // Атмосферная оппозитная «шестёрка» 4.0: шесть дросселей, девять тысяч. Металлический вопль.
    new MotorSpec
    {
        id = "gt3", limiter = 9050, firing = Even(6), bank = new[] { 0, 1, 0, 1, 0, 1 }, header = new[] { 0.7, 0.66, 0.74, 0.69, 0.65, 0.73 },
        bore = 0.102, stroke = 0.0815, headerDiameter = 0.046, pipeDiameter = 0.065, tailDiameter = 0.09, middle = 0.4, tail = 0.3,
        muffler = 1.4, mufflerLength = 0.22, turbine = 0, pressure = 5.4, rough = 0.025, intake = 0.8, intakeLength = 0.32,
        air = 0.24, drive = 1.9, low = 0.8, high = 1.45, rooms = new[] { ("sharp_01", 0.8), ("minimal_muffling_03", 0.4) }, dry = 0.55
    },
    // F120A: V8 с плоским валом, две турбины, три трубы по центру. Рвёт воздух.
    new MotorSpec
    {
        id = "f40", limiter = 7700, firing = Even(8), bank = new[] { 0, 1, 0, 1, 0, 1, 0, 1 }, header = new[] { 0.33, 0.36, 0.31, 0.38, 0.35, 0.32, 0.37, 0.34 },
        bore = 0.082, stroke = 0.0695, headerDiameter = 0.04, pipeDiameter = 0.07, tailDiameter = 0.1, middle = 0.6, tail = 0.35,
        muffler = 1.35, mufflerLength = 0.25, turbine = 0.4, pressure = 6.0, rough = 0.05, intake = 0.2, intakeLength = 0.24,
        air = 0.5, drive = 2.2, low = 1.0, high = 1.25, rooms = new[] { ("minimal_muffling_02", 0.8), ("sharp_01", 0.4) }, dry = 0.5
    },
    // V10 5.2: пять плюс пять, равные трубы. Высокая чистая нота с рыком внизу.
    new MotorSpec
    {
        id = "vanta", limiter = 9200, firing = Even(10), bank = new[] { 0, 1, 0, 1, 0, 1, 0, 1, 0, 1 }, header = new[] { 0.58, 0.6, 0.57, 0.61, 0.59, 0.58, 0.6, 0.57, 0.61, 0.59 },
        bore = 0.0845, stroke = 0.0928, headerDiameter = 0.044, pipeDiameter = 0.075, tailDiameter = 0.09, middle = 0.7, tail = 0.35,
        muffler = 1.4, mufflerLength = 0.28, turbine = 0, pressure = 5.8, rough = 0.03, intake = 0.55, intakeLength = 0.3,
        air = 0.26, drive = 1.9, low = 1.0, high = 1.4, rooms = new[] { ("sharp_01", 0.7), ("minimal_muffling_03", 0.6) }, dry = 0.5
    },
    // Apex Ronin: рядная «шестёрка» 3.0, одна большая турбина и прямая труба. Хриплый рёв, на верху переходит в вой.
    new MotorSpec
    {
        id = "ronin", limiter = 8200, firing = Even(6), bank = One(6), header = new[] { 0.42, 0.36, 0.45, 0.38, 0.43, 0.35 },
        bore = 0.087, stroke = 0.084, headerDiameter = 0.042, pipeDiameter = 0.08, tailDiameter = 0.12, middle = 1.6, tail = 0.4,
        muffler = 1.35, mufflerLength = 0.25, turbine = 0.42, pressure = 6.3, rough = 0.06, intake = 0.3, intakeLength = 0.26,
        air = 0.5, drive = 2.5, low = 1.3, high = 1.2, rooms = new[] { ("minimal_muffling_02", 0.9), ("sharp_01", 0.35) }, dry = 0.5
    },
    // W16 8.0 с четырьмя турбинами: шестнадцать мягких вспышек сливаются в низкий плотный гул.
    new MotorSpec
    {
        id = "chiron", limiter = 6900, firing = Even(16), bank = Enumerable.Range(0, 16).Select(i => i % 2).ToArray(),
        header = Enumerable.Range(0, 16).Select(i => 0.24 + 0.021 * (i * 5 % 8)).ToArray(),
        bore = 0.086, stroke = 0.086, headerDiameter = 0.042, pipeDiameter = 0.085, tailDiameter = 0.13, middle = 1.3, tail = 0.8,
        muffler = 2.0, mufflerLength = 0.6, turbine = 0.4, pressure = 6.4, rough = 0.05, intake = 0.12, intakeLength = 0.3,
        air = 0.5, drive = 2.0, low = 1.7, high = 0.75, rooms = new[] { ("mild_exhaust", 0.7), ("minimal_muffling_01", 0.4) }, dry = 0.4
    },
    // V12 LaFerrari: равные трубы 6-в-1 на каждую сторону. Высокая чистая нота до 9250.
    new MotorSpec
    {
        id = "laferrari", limiter = 9250, firing = Even(12), bank = Enumerable.Range(0, 12).Select(i => i % 2).ToArray(),
        header = Enumerable.Range(0, 12).Select(i => 0.62 + 0.006 * (i * 7 % 5)).ToArray(),
        bore = 0.094, stroke = 0.0752, headerDiameter = 0.044, pipeDiameter = 0.075, tailDiameter = 0.08, middle = 0.9, tail = 0.4,
        muffler = 1.7, mufflerLength = 0.35, turbine = 0, pressure = 5.4, rough = 0.018, intake = 0.6, intakeLength = 0.28,
        air = 0.2, drive = 1.6, low = 0.8, high = 1.4, rooms = new[] { ("sharp_01", 0.7), ("minimal_muffling_03", 0.45) }, dry = 0.5
    },
    // V12 Revuelto: трубы разной длины и почти нет глушителя. Грубый рвущийся крик.
    new MotorSpec
    {
        id = "revuelto", limiter = 9500, firing = Even(12), bank = Enumerable.Range(0, 12).Select(i => i % 2).ToArray(),
        header = Enumerable.Range(0, 12).Select(i => 0.40 + 0.035 * (i * 5 % 7)).ToArray(),
        bore = 0.095, stroke = 0.0764, headerDiameter = 0.046, pipeDiameter = 0.08, tailDiameter = 0.1, middle = 0.5, tail = 0.3,
        muffler = 1.4, mufflerLength = 0.25, turbine = 0, pressure = 5.8, rough = 0.045, intake = 0.45, intakeLength = 0.3,
        air = 0.34, drive = 2.2, low = 1.1, high = 1.3, rooms = new[] { ("minimal_muffling_02", 0.8), ("sharp_01", 0.4) }, dry = 0.5
    },
    // V8 Koenigsegg: плоский коленвал, две большие турбины. Злой ровный рёв с басом.
    new MotorSpec
    {
        id = "gemera", limiter = 8300, firing = Even(8), bank = new[] { 0, 1, 0, 1, 0, 1, 0, 1 }, header = new[] { 0.36, 0.33, 0.40, 0.37, 0.34, 0.39, 0.35, 0.41 },
        bore = 0.092, stroke = 0.0952, headerDiameter = 0.048, pipeDiameter = 0.085, tailDiameter = 0.12, middle = 0.9, tail = 0.6,
        muffler = 1.6, mufflerLength = 0.4, turbine = 0.36, pressure = 6.6, rough = 0.04, intake = 0.15, intakeLength = 0.25,
        air = 0.42, drive = 2.3, low = 1.35, high = 1.05, rooms = new[] { ("minimal_muffling_03", 0.8), ("smooth_39", 0.3) }, dry = 0.45
    },
    // V8 McLaren: 3.8, короткий выхлоп с одной большой трубой. Сухой, резкий, со свистом турбин.
    new MotorSpec
    {
        id = "p1", limiter = 8250, firing = Even(8), bank = new[] { 0, 1, 0, 1, 0, 1, 0, 1 }, header = new[] { 0.28, 0.31, 0.27, 0.33, 0.30, 0.26, 0.32, 0.29 },
        bore = 0.093, stroke = 0.0699, headerDiameter = 0.042, pipeDiameter = 0.07, tailDiameter = 0.11, middle = 0.6, tail = 0.35,
        muffler = 1.6, mufflerLength = 0.3, turbine = 0.38, pressure = 5.6, rough = 0.035, intake = 0.2, intakeLength = 0.22,
        air = 0.4, drive = 1.8, low = 0.9, high = 1.25, rooms = new[] { ("minimal_muffling_01", 0.7), ("sharp_01", 0.45) }, dry = 0.45
    },
    // V12 AMG в Zonda: длинные трубы, четыре среза в центре, без глушителя. Гоночный вой.
    new MotorSpec
    {
        id = "zonda", limiter = 8300, firing = Even(12), bank = Enumerable.Range(0, 12).Select(i => i % 2).ToArray(),
        header = Enumerable.Range(0, 12).Select(i => 0.78 + 0.012 * (i * 5 % 7)).ToArray(),
        bore = 0.0893, stroke = 0.08, headerDiameter = 0.043, pipeDiameter = 0.078, tailDiameter = 0.085, middle = 0.4, tail = 0.3,
        muffler = 1.25, mufflerLength = 0.2, turbine = 0, pressure = 5.7, rough = 0.03, intake = 0.75, intakeLength = 0.34,
        air = 0.26, drive = 2.1, low = 1.0, high = 1.35, rooms = new[] { ("minimal_muffling_03", 0.9), ("sharp_01", 0.25) }, dry = 0.5
    }
};

const int Layers = 10;
Parallel.ForEach(motors.Where(m => only == null || m.id == only), new ParallelOptions { MaxDegreeOfParallelism = 6 }, spec =>
{
    string folder = Path.Combine(output, "Engine_" + spec.id);
    Directory.CreateDirectory(folder);
    foreach (string old in Directory.GetFiles(folder, "engine_*.wav")) File.Delete(old);
    double top = spec.limiter * 1.04;
    for (int layer = 0; layer < Layers; layer++)
        foreach (int load in new[] { 1, 0 })
        {
            double rpm = spec.idle * Math.Pow(top / spec.idle, layer / (Layers - 1.0));
            int cycle = (int)Math.Round(120.0 / rpm * Motor.Rate);
            rpm = 120.0 * Motor.Rate / cycle;
            int cycles = Math.Max(10, (int)Math.Round(2.2 * Motor.Rate / cycle));
            var motor = new Motor(spec, layer * 2 + load + 11);
            motor.Run(cycle, cycles, load, out double[] exhaust, out double[] intake);
            double[] sound = Finish(spec, exhaust, intake, cycle, rpm, load);
            Wave.Save(Path.Combine(folder, $"engine_{rpm:00000}_{cycles}_{(load == 1 ? "on" : "off")}.wav"), sound);
        }
    Console.WriteLine(spec.id + " готов");
});
if (only == null) Bangs(Path.Combine(output, "Shots"));

double[] Finish(MotorSpec spec, double[] exhaust, double[] intake, int cycle, double rpm, int load)
{
    int n = exhaust.Length;
    Complex[] pipe = Spectrum(exhaust), air = Spectrum(intake);
    var response = new Complex[pipe.Length];
    foreach ((string name, double mix) in spec.rooms)
    {
        double[] room = Wave.Load(Path.Combine(here, name + ".wav"));
        var wrapped = new double[n];
        double power = Math.Sqrt(room.Sum(v => v * v));
        for (int i = 0; i < room.Length; i++) wrapped[i % n] += room[i] / power;
        Complex[] part = Spectrum(wrapped);
        for (int i = 0; i < part.Length; i++) response[i] += part[i] * mix;
    }
    // Записи труб сделаны разными микрофонами: оставляем их характер, но сглаживаем самые резкие пики.
    double usual = Math.Sqrt(response.Average(v => v.Magnitude * v.Magnitude));
    for (int i = 0; i < response.Length; i++) response[i] *= Math.Pow(usual / Math.Max(1e-6, response[i].Magnitude), 0.45);
    double exhaustPower = Math.Sqrt(exhaust.Average(v => v * v)), intakePower = Math.Max(1e-9, Math.Sqrt(intake.Average(v => v * v)));
    var sum = new Complex[pipe.Length];
    for (int i = 1; i < sum.Length; i++)
    {
        double f = (double)i * Motor.Rate / n;
        Complex colour = response[i] + spec.dry * 0.6;
        // Срез трубы звучит слишком ярко: рядом с машиной верх гасит воздух и кузов.
        double tilt = 1 / Math.Sqrt(1 + Math.Pow(f / (load == 1 ? 2300 * spec.high * (0.7 + 0.5 * rpm / spec.limiter) : 850), 3.2)) * Math.Pow(f / 40, 2) / (1 + Math.Pow(f / 40, 2));
        tilt *= 1 + (spec.low * 1.4 - 0.4) * 1.6 / (1 + Math.Pow((f - 95) / 55, 2));      // «тело» звука
        sum[i] = pipe[i] / exhaustPower * colour * tilt;
        double growl = spec.intake * (load == 1 ? 1 : 0.35) / Math.Sqrt(1 + Math.Pow(f / 2600, 2)) * f * f / (f * f + 90 * 90);
        sum[i] += air[i] / intakePower * growl * 1.2;
    }
    double[] sound = Back(sum, n);
    double level = Math.Sqrt(sound.Average(v => v * v));
    var random = new Random((int)rpm);
    double turn = 2 * Math.PI / cycle, soft = 0, slow = 0;
    double speed = rpm / spec.limiter;
    for (int i = 0; i < n; i++)
    {
        // Механика: клапаны цокают, шестерни подвывают. Громче слышно на сбросе газа.
        double white = random.NextDouble() * 2 - 1;
        soft += (white - soft) * 0.6;
        slow += (soft - slow) * 0.25;
        double tick = Math.Pow(Math.Max(0, Math.Cos(turn * i * spec.firing.Length * 2)), 24);
        double mechanics = (soft - slow) * (tick * 2 + 0.3) * spec.ticks * (load == 1 ? 0.5 : 1.3)
                           + (Math.Sin(turn * i * 46) + 0.5 * Math.Sin(turn * i * 92 + 1)) * spec.whine * speed * (load == 1 ? 1 : 1.6);
        double x = sound[i] / level + mechanics;
        // Насыщение: под газом звук жёстче и плотнее.
        double push = load == 1 ? spec.drive * (0.75 + 0.5 * speed) : spec.drive * 0.45;
        sound[i] = Math.Tanh(x * push * 0.4 + 0.1 * push) - Math.Tanh(0.1 * push);
    }
    double mean = sound.Average(), rms = Math.Sqrt(sound.Average(v => (v - mean) * (v - mean)));
    double peak = 0;
    for (int i = 0; i < n; i++) { sound[i] = (sound[i] - mean) / rms * 0.2; peak = Math.Max(peak, Math.Abs(sound[i])); }
    if (peak > 0.97) for (int i = 0; i < n; i++) sound[i] = sound[i] / peak * 0.97;
    return sound;
}

// Отстрелы: несгоревшая смесь взрывается прямо в выпускной трубе. Короткий удар, гул трубы и раскат.
void Bangs(string folder)
{
    string[] rooms = { "minimal_muffling_01", "minimal_muffling_02", "sharp_01", "mild_exhaust" };
    double[] far = Wave.Load(Path.Combine(here, "mild_exhaust_reverb.wav"));
    for (int k = 0; k < 10; k++)
    {
        bool big = k >= 6;
        var random = new Random(100 + k);
        int n = (int)(Motor.Rate * (big ? 0.9 : 0.42));
        var burst = new double[n];
        int blasts = big ? 1 + k % 2 : 1 + random.Next(2);
        double at = 0;
        for (int b = 0; b < blasts; b++)
        {
            double size = b == 0 ? 1 : 0.55 + 0.3 * random.NextDouble();
            double length = (big ? 0.0042 : 0.0022) * (0.8 + 0.5 * random.NextDouble());
            for (int i = (int)at; i < n; i++)
            {
                double t = (i - at) / Motor.Rate;
                if (t > 0.08) break;
                // Взрыв: мгновенный скачок давления, потом разрежение, и шум горящего газа.
                burst[i] += size * ((1 - t / length) * Math.Exp(-t / length) * (big ? 1.6 : 1.2) + (random.NextDouble() * 2 - 1) * Math.Exp(-t / (length * 2.2)) * 0.75);
            }
            at += Motor.Rate * (0.045 + 0.05 * random.NextDouble());
        }
        double[] near = Convolve(burst, Wave.Load(Path.Combine(here, rooms[k % 4] + ".wav")));
        double[] echo = Convolve(burst, far);
        var bang = new double[n];
        double low = 0, phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Motor.Rate;
            phase += 2 * Math.PI * ((big ? 48 : 75) + 90 * Math.Exp(-t / 0.018)) / Motor.Rate;
            double thump = Math.Sin(phase) * Math.Exp(-t / (big ? 0.085 : 0.035)) * Math.Min(1, t / 0.0008) * (big ? 0.95 : 0.6);
            low += (burst[i] - low) * 0.5;
            bang[i] = Math.Tanh((near[i] * 1.5 + echo[i] * (big ? 0.55 : 0.2) + thump + low * 0.4) * (big ? 2.4 : 1.9));
            bang[i] *= Math.Min(1, (n - i) / (0.06 * Motor.Rate));
        }
        double peak = bang.Max(Math.Abs);
        for (int i = 0; i < n; i++) bang[i] *= 0.95 / peak;
        Wave.Save(Path.Combine(folder, $"{(big ? "bang" : "crack")}_{(big ? k - 6 : k)}.wav"), bang);
    }
    Console.WriteLine("отстрелы готовы");
}

double[] Convolve(double[] x, double[] room)
{
    int size = 1;
    while (size < x.Length + room.Length) size *= 2;
    var a = new Complex[size];
    var b = new Complex[size];
    double power = Math.Sqrt(room.Sum(v => v * v));
    for (int i = 0; i < x.Length; i++) a[i] = x[i];
    for (int i = 0; i < room.Length; i++) b[i] = room[i] / power;
    Wave.Transform(a, false); Wave.Transform(b, false);
    for (int i = 0; i < size; i++) a[i] *= b[i];
    Wave.Transform(a, true);
    return Enumerable.Range(0, x.Length).Select(i => a[i].Real).ToArray();
}

// Спектр петли любой длины (алгоритм Блюстейна): свёртка выходит замкнутой, и на стыке петли нет щелчка.
Complex[] Spectrum(double[] x) => Wave.Any(x.Select(v => new Complex(v, 0)).ToArray(), false).Take(x.Length / 2 + 1).ToArray();
double[] Back(Complex[] half, int n)
{
    var full = new Complex[n];
    for (int i = 0; i < half.Length; i++) { full[i] = half[i]; if (i > 0 && i < n - i) full[n - i] = Complex.Conjugate(half[i]); }
    return Wave.Any(full, true).Select(v => v.Real).ToArray();
}
