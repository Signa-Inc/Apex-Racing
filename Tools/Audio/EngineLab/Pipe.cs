// Труба: волны давления бегут по ней в обе стороны. Сильная волна бежит быстрее слабой, поэтому фронт становится острым.
// Отсюда звонкий «металлический» звук на полном газу.
class Pipe
{
    public readonly double admittance;            // чем толще труба, тем легче идёт газ
    private readonly double[] right, left;
    private readonly double delay, steep, damp, loss;
    private int now;
    private double softRight, softLeft;

    public Pipe(double length, double diameter, double temperature, double rate, double damp = 0.12, double loss = 0.985)
    {
        double sound = Math.Sqrt(1.35 * 287 * temperature);
        delay = Math.Max(2, length / sound * rate);
        int size = 16;
        while (size < delay * 1.5 + 16) size *= 2;
        right = new double[size];
        left = new double[size];
        double density = 101325 / (287 * temperature);
        admittance = Math.PI * diameter * diameter / 4 / (density * sound);
        steep = 2.35 / 2.7 / 101325;              // насколько волна ускоряет сама себя
        this.damp = damp;
        this.loss = loss;
    }

    public double AtEnd { get; private set; }     // волна, пришедшая к дальнему концу
    public double AtStart { get; private set; }   // волна, вернувшаяся к началу

    public void Read()
    {
        softRight += (Take(right) - softRight) * (1 - damp);
        softLeft += (Take(left) - softLeft) * (1 - damp);
        AtEnd = softRight * loss;
        AtStart = softLeft * loss;
    }

    public void Write(double fromStart, double fromEnd)
    {
        right[now] = fromStart;
        left[now] = fromEnd;
        now = (now + 1) & (right.Length - 1);
    }

    // Отражение от дальнего конца, посчитанное позже, чем записано начало.
    public void Patch(double fromEnd) => left[(now - 1) & (left.Length - 1)] = fromEnd;

    private double Take(double[] line)
    {
        double first = At(line, delay);
        double faster = Math.Clamp(first * steep, -0.25, 0.3);
        return At(line, Math.Max(1, delay * (1 - faster)));
    }

    private double At(double[] line, double back)
    {
        double place = now - back + line.Length * 2;
        int whole = (int)place;
        double part = place - whole;
        int mask = line.Length - 1;
        return line[whole & mask] * (1 - part) + line[(whole + 1) & mask] * part;
    }
}
