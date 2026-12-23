// Описание мотора: сколько цилиндров, в каком порядке вспыхивают, какие у него трубы.
class MotorSpec
{
    public string id;
    public double limiter = 7500, idle = 850;
    public double[] firing;                  // градусы коленвала, когда открывается выпуск каждого цилиндра
    public int[] bank;                       // в какой коллектор он выходит
    public double[] header;                  // м, длина приёмной трубы каждого цилиндра
    public double bore = 0.086, stroke = 0.086, valve = 0.030;
    public double headerDiameter = 0.042, pipeDiameter = 0.07, tailDiameter = 0.08;
    public double middle = 1.6, tail = 0.8;  // м, до глушителя и после него
    public double muffler = 3.2;             // во сколько раз банка толще трубы: больше — тише и глуше
    public double mufflerLength = 0.45;
    public double turbine = 0;               // 0 — нет турбины, 1 — сильно глушит и смазывает импульсы
    public double pressure = 4.6;            // бар в цилиндре в момент открытия выпуска на полном газу
    public double rough = 0.035;             // разброс вспышек
    public double intake = 0.25, intakeLength = 0.32;   // громкость и длина впуска: у атмосферника с дросселями на цилиндр он рычит
    public double whine = 0.02, ticks = 0.05;
    public double air = 0.35;                // шум газа
    public double drive = 1.3;               // насыщение: насколько звук «злой»
    public double low = 1, high = 1;
    public (string name, double mix)[] rooms;
    public double dry = 0.5;
}

class Motor
{
    private const int Over = 4;              // считаем в 4 раза чаще, чем пишем
    public const int Rate = 44100;
    private readonly MotorSpec spec;
    private readonly Random random;

    public Motor(MotorSpec spec, int seed) { this.spec = spec; random = new Random(seed); }

    private double Gauss() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());

    // Звук на постоянных оборотах. Возвращает выхлоп и впуск, целое число циклов длиной cycle отсчётов.
    public void Run(int cycle, int cycles, double load, out double[] exhaust, out double[] intake)
    {
        double rate = Rate * Over;
        int warm = Math.Max(6, (int)(0.5 * Rate / cycle));
        int total = (cycles + warm + 1) * cycle;
        exhaust = new double[total];
        intake = new double[total];
        int count = spec.firing.Length, banks = spec.bank.Max() + 1;
        double hot = 700 + 420 * load, gamma = 1.33, gas = 287;
        double area = Math.PI * spec.bore * spec.bore / 4, clearance = area * spec.stroke / 8.5;
        double rpm = 120.0 * Rate / cycle, omega = rpm * Math.PI / 30;

        var headers = new Pipe[count];
        for (int i = 0; i < count; i++) headers[i] = new Pipe(spec.header[i], spec.headerDiameter, hot, rate, 0.10);
        var middles = new Pipe[banks];
        var cans = new Pipe[banks];
        var tails = new Pipe[banks];
        for (int b = 0; b < banks; b++)
        {
            double uneven = 1 + 0.03 * b;
            middles[b] = new Pipe(spec.middle * uneven, spec.pipeDiameter, hot * 0.8, rate, 0.18 + 0.3 * spec.turbine, 0.97);
            cans[b] = new Pipe(spec.mufflerLength * uneven, spec.pipeDiameter * spec.muffler, hot * 0.65, rate, 0.45, 0.88);
            tails[b] = new Pipe(spec.tail * uneven, spec.tailDiameter, hot * 0.6, rate, 0.2, 0.98);
        }
        var runners = new Pipe[count];
        for (int i = 0; i < count; i++) runners[i] = new Pipe(spec.intakeLength * (1 + 0.02 * (i % 3)), 0.045, 310, rate, 0.12, 0.96);

        var pressure = new double[count];
        var port = new double[count];
        var strength = new double[count];
        var lastPhase = new double[count];
        for (int i = 0; i < count; i++) { pressure[i] = 101325; strength[i] = 1; lastPhase[i] = -1; }
        var shift = new double[count];
        var turbine = new double[banks];
        var endSoft = new double[banks];
        var lastFlow = new double[banks];
        var meet = new double[banks];
        var weight = new double[banks];
        double valveArea = 2 * Math.PI * spec.valve * 0.009;
        double airSoft = 0, airSlow = 0, sumOut = 0, sumIn = 0, breath = 0;
        double step = 720.0 / (cycle * Over);

        for (long n = 0; n < (long)total * Over; n++)
        {
            double crank = n * step % 720;
            double white = Gauss();
            airSoft += (white - airSoft) * 0.35;
            airSlow += (airSoft - airSlow) * 0.02;
            double turbulence = airSoft - airSlow;
            for (int b = 0; b < banks; b++) { meet[b] = weight[b] = 0; middles[b].Read(); cans[b].Read(); tails[b].Read(); }
            double suck = 0;

            for (int i = 0; i < count; i++)
            {
                headers[i].Read();
                runners[i].Read();
                double phase = (crank - spec.firing[i] - shift[i] + 1440) % 720;       // 0 — открылся выпускной клапан
                if (phase < lastPhase[i] - 360)
                {
                    // Новая вспышка: каждая чуть сильнее или слабее прежней. На сбросе газа смесь горит через раз.
                    double spread = load > 0.5 ? spec.rough : spec.rough * 4.5;
                    strength[i] = Math.Max(0.1, 1 + Gauss() * spread);
                    shift[i] = Gauss() * (load > 0.5 ? 0.8 : 2.2);
                    double full = 1.05 + (spec.pressure - 1.05) * (0.13 + 0.87 * load) * strength[i];
                    pressure[i] = full * 101325;
                }
                lastPhase[i] = phase;

                // Поршень: выпуск открывается за 50° до нижней точки.
                double angle = (phase - 50) * Math.PI / 180;
                double volume = clearance + area * spec.stroke * 0.5 * (1 + Math.Cos(angle));
                double change = -area * spec.stroke * 0.5 * Math.Sin(angle) * omega;
                double flow = 0;
                if (phase < 250)
                {
                    double lift = Math.Sin(Math.PI * phase / 250);
                    double open = valveArea * Math.Min(1, lift * lift * 1.6);
                    double inside = pressure[i], outside = Math.Max(20000, 101325 + port[i]);
                    double temperature = hot * Math.Pow(Math.Max(0.3, inside / 101325), 0.22);
                    flow = Orifice(inside, outside, temperature, open * 0.7);
                    pressure[i] += gamma / volume * (-flow * gas * temperature - inside * change) / rate;
                    pressure[i] = Math.Clamp(pressure[i], 30000, 12e5);
                    flow *= gas * temperature / outside;                                 // м³/с
                    flow *= 1 + spec.air * 0.3 * turbulence * lift;
                }
                double back = headers[i].AtStart;
                double wave = Math.Clamp(flow / headers[i].admittance + back, -90000, 250000);
                port[i] = wave + back;
                headers[i].Write(wave, 0);                                               // дальний конец допишем после коллектора
                meet[spec.bank[i]] += 2 * headers[i].admittance * headers[i].AtEnd;
                weight[spec.bank[i]] += headers[i].admittance;

                // Впуск: поршень тянет воздух через свою трубу.
                double suction = (phase - 230 + 720) % 720;
                double pull = 0;
                if (suction < 240)
                {
                    double lift = Math.Sin(Math.PI * suction / 240);
                    pull = Math.Max(0, Math.Sin((suction - 10) * Math.PI / 180)) * area * spec.stroke * 0.5 * omega * lift * (0.12 + 0.88 * load);
                    pull *= 1 + 0.25 * turbulence * load;
                }
                double toValve = runners[i].AtEnd;
                runners[i].Write(-0.93 * runners[i].AtStart, 0.9 * toValve - pull / runners[i].admittance);
                suck += runners[i].AtStart * 1.93;
            }

            double outside2 = 0;
            for (int b = 0; b < banks; b++)
            {
                // Коллектор: все трубы встречаются с общей. Турбина пропускает давление с запозданием и смазывает его.
                double middleBack = middles[b].AtStart;
                double joint = (meet[b] + 2 * middles[b].admittance * middleBack) / (weight[b] + middles[b].admittance);
                for (int i = 0; i < count; i++) if (spec.bank[i] == b) headers[i].Patch(joint - headers[i].AtEnd);
                double into = joint - middleBack;
                turbine[b] += (into - turbine[b]) * (1 - 0.93 * spec.turbine);
                double sent = into * (1 - spec.turbine) + turbine[b] * spec.turbine;

                double arrive = middles[b].AtEnd, fromCan = cans[b].AtStart;
                double p1 = (2 * middles[b].admittance * arrive + 2 * cans[b].admittance * fromCan) / (middles[b].admittance + cans[b].admittance);
                double throughCan = cans[b].AtEnd, fromTail = tails[b].AtStart;
                double p2 = (2 * cans[b].admittance * throughCan + 2 * tails[b].admittance * fromTail) / (cans[b].admittance + tails[b].admittance);
                double leave = tails[b].AtEnd;
                endSoft[b] += (leave - endSoft[b]) * 0.4;
                double returned = -0.9 * endSoft[b];
                middles[b].Write(sent, p1 - arrive);
                cans[b].Write(p1 - fromCan, p2 - throughCan);
                tails[b].Write(p2 - fromTail, returned);
                // Слышим скорость изменения потока на срезе и шипение самой струи.
                double jet = (leave - returned) * tails[b].admittance;
                double heard = (jet - lastFlow[b]) * rate;
                lastFlow[b] = jet;
                outside2 += heard + spec.air * turbulence * Math.Abs(jet) * rate * 0.004;
            }
            breath += (suck - breath) * 0.3;
            sumOut += outside2;
            sumIn += breath;
            if ((n + 1) % Over == 0)
            {
                exhaust[n / Over] = sumOut / Over;
                intake[n / Over] = sumIn / Over;
                sumOut = sumIn = 0;
            }
        }
        exhaust = Seam(exhaust, warm * cycle, cycles * cycle, cycle);
        intake = Seam(intake, warm * cycle, cycles * cycle, cycle);
    }

    // Поток газа через клапан: когда давление внутри намного выше, он упирается в скорость звука.
    private static double Orifice(double inside, double outside, double temperature, double open)
    {
        double sign = 1;
        if (outside > inside) { (inside, outside) = (outside, inside); sign = -1; }
        double ratio = Math.Max(outside / inside, 0.54);
        const double k = 1.33;
        double speed = Math.Sqrt(Math.Max(0, 2 * k / (k - 1) * (Math.Pow(ratio, 2 / k) - Math.Pow(ratio, (k + 1) / k))));
        return sign * open * inside / Math.Sqrt(287 * temperature) * speed;
    }

    // Конец петли плавно переходит в её начало: последний цикл смешивается с тем, что был перед первым.
    private static double[] Seam(double[] all, int from, int length, int cycle)
    {
        var loop = new double[length];
        Array.Copy(all, from, loop, 0, length);
        for (int i = 0; i < cycle; i++)
        {
            double t = (double)i / cycle, a = Math.Sin(t * Math.PI / 2), b = Math.Cos(t * Math.PI / 2);
            double mine = loop[length - cycle + i], before = all[from - cycle + i];
            // Ритм у обоих кусков одинаковый, поэтому складываем по амплитуде, а не по мощности.
            loop[length - cycle + i] = mine * (1 - t) + before * t;
        }
        return loop;
    }
}
