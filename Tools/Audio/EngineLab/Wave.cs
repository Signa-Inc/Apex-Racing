using System.Numerics;

// Чтение и запись wav, быстрое преобразование Фурье.
static class Wave
{
    public static double[] Load(string path)
    {
        byte[] data = File.ReadAllBytes(path);
        int at = 12;
        while (System.Text.Encoding.ASCII.GetString(data, at, 4) != "data") at += 8 + BitConverter.ToInt32(data, at + 4);
        int count = Math.Min(BitConverter.ToInt32(data, at + 4), data.Length - at - 8) / 2;
        var sound = new double[count];
        for (int i = 0; i < count; i++) sound[i] = BitConverter.ToInt16(data, at + 8 + i * 2) / 32768.0;
        return sound;
    }

    public static void Save(string path, double[] sound)
    {
        using var file = new BinaryWriter(File.Create(path));
        int size = sound.Length * 2;
        file.Write("RIFF"u8); file.Write(36 + size); file.Write("WAVEfmt "u8); file.Write(16);
        file.Write((short)1); file.Write((short)1); file.Write(44100); file.Write(88200); file.Write((short)2); file.Write((short)16);
        file.Write("data"u8); file.Write(size);
        foreach (double v in sound) file.Write((short)Math.Clamp(v * 32767, -32767, 32767));
    }

    public static void Transform(Complex[] a, bool back)
    {
        int n = a.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (a[i], a[j]) = (a[j], a[i]);
        }
        for (int size = 2; size <= n; size *= 2)
        {
            double angle = 2 * Math.PI / size * (back ? 1 : -1);
            int half = size / 2;
            var turns = new Complex[half];
            for (int k = 0; k < half; k++) turns[k] = Complex.FromPolarCoordinates(1, angle * k);
            for (int i = 0; i < n; i += size)
                for (int k = 0; k < half; k++)
                {
                    Complex u = a[i + k], v = a[i + k + half] * turns[k];
                    a[i + k] = u + v;
                    a[i + k + half] = u - v;
                }
        }
        if (back) for (int i = 0; i < n; i++) a[i] /= n;
    }

    public static Complex[] Any(Complex[] x, bool back)
    {
        int n = x.Length, size = 1;
        while (size < 2 * n) size *= 2;
        double sign = back ? 1 : -1;
        var chirp = new Complex[n];
        for (int i = 0; i < n; i++) chirp[i] = Complex.FromPolarCoordinates(1, sign * Math.PI * ((long)i * i % (2L * n)) / n);
        var a = new Complex[size];
        var b = new Complex[size];
        for (int i = 0; i < n; i++) a[i] = x[i] * chirp[i];
        b[0] = 1;
        for (int i = 1; i < n; i++) b[i] = b[size - i] = Complex.Conjugate(chirp[i]);
        Transform(a, false); Transform(b, false);
        for (int i = 0; i < size; i++) a[i] *= b[i];
        Transform(a, true);
        var result = new Complex[n];
        for (int i = 0; i < n; i++) result[i] = a[i] * chirp[i] * (back ? 1.0 / n : 1);
        return result;
    }
}
