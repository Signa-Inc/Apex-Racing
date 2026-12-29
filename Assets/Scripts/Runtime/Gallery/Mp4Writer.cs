using System;
using System.Runtime.InteropServices;

namespace ApexRacing
{
    // MP4 (H.264 + AAC) встроенным кодировщиком Windows (Media Foundation): ничего не нужно класть рядом с игрой.
    // Методы COM-объектов зовём по номеру в их таблице: так не нужны описания интерфейсов.
    public sealed class Mp4Writer : IDisposable
    {
        [DllImport("mfplat.dll")] private static extern int MFStartup(uint version, uint flags);
        [DllImport("mfplat.dll")] private static extern int MFShutdown();
        [DllImport("mfplat.dll")] private static extern int MFCreateMediaType(out IntPtr type);
        [DllImport("mfplat.dll")] private static extern int MFCreateSample(out IntPtr sample);
        [DllImport("mfplat.dll")] private static extern int MFCreateMemoryBuffer(int size, out IntPtr buffer);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] private static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attributes, out IntPtr writer);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetInt(IntPtr self, ref Guid key, int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetLong(IntPtr self, ref Guid key, long value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetGuid(IntPtr self, ref Guid key, ref Guid value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AddStreamCall(IntPtr self, IntPtr type, out int index);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int InputCall(IntPtr self, int index, IntPtr type, IntPtr parameters);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Plain(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int WriteCall(IntPtr self, int stream, IntPtr sample);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int TimeCall(IntPtr self, long time);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int AddBufferCall(IntPtr self, IntPtr buffer);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int LockCall(IntPtr self, out IntPtr data, IntPtr max, IntPtr current);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int LengthCall(IntPtr self, int length);

        private static readonly Guid Major = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
            Bitrate = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
            FrameSize = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FrameRate = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
            Aspect = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), Stride = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6"),
            Video = new Guid("73646976-0000-0010-8000-00AA00389B71"), Audio = new Guid("73647561-0000-0010-8000-00AA00389B71"),
            H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"), Rgb32 = new Guid("00000016-0000-0010-8000-00AA00389B71"),
            Aac = new Guid("00001610-0000-0010-8000-00AA00389B71"), Pcm = new Guid("00000001-0000-0010-8000-00AA00389B71"),
            Channels = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), SampleRate = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"),
            Bits = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), BlockAlign = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d"),
            BytesPerSecond = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731");

        private IntPtr writer;
        private readonly int width, height, fps, rate;
        private readonly int picture, sound = -1;
        private long frames, samples;
        private readonly byte[] flipped;
        private bool started;

        // rate — частота звука (44100 или 48000, два канала); 0 — без звука.
        public Mp4Writer(string path, int width, int height, int fps, int rate, int bits = 12_000_000)
        {
            (this.width, this.height, this.fps, this.rate) = (width, height, fps, rate);
            flipped = new byte[width * height * 4];
            Check(MFStartup(0x00020070, 0));
            started = true;
            Check(MFCreateSinkWriterFromURL(path, IntPtr.Zero, IntPtr.Zero, out writer));

            IntPtr output = VideoType(H264);
            Int(output, Bitrate, bits);
            picture = AddStream(output);
            IntPtr input = VideoType(Rgb32);
            Int(input, Stride, width * 4);
            SetInput(picture, input);

            if (rate == 44100 || rate == 48000)
            {
                IntPtr aac = AudioType(Aac);
                Int(aac, BytesPerSecond, 24000);
                sound = AddStream(aac);
                IntPtr pcm = AudioType(Pcm);
                Int(pcm, BlockAlign, 4);
                Int(pcm, BytesPerSecond, rate * 4);
                SetInput(sound, pcm);
            }
            Check(Method<Plain>(writer, 5)(writer));
        }

        private IntPtr VideoType(Guid format)
        {
            Check(MFCreateMediaType(out IntPtr type));
            Id(type, Major, Video);
            Id(type, Sub, format);
            Long(type, FrameSize, (long)width << 32 | (uint)height);
            Long(type, FrameRate, (long)fps << 32 | 1u);
            Long(type, Aspect, 1L << 32 | 1u);
            Int(type, Interlace, 2);
            return type;
        }

        private IntPtr AudioType(Guid format)
        {
            Check(MFCreateMediaType(out IntPtr type));
            Id(type, Major, Audio);
            Id(type, Sub, format);
            Int(type, Channels, 2);
            Int(type, SampleRate, rate);
            Int(type, Bits, 16);
            return type;
        }

        private int AddStream(IntPtr type)
        {
            Check(Method<AddStreamCall>(writer, 3)(writer, type, out int index));
            Marshal.Release(type);
            return index;
        }

        private void SetInput(int stream, IntPtr type)
        {
            Check(Method<InputCall>(writer, 4)(writer, stream, type, IntPtr.Zero));
            Marshal.Release(type);
        }

        // Кадр как из ReadPixels (BGRA, строки снизу вверх).
        public void AddFrame(byte[] bgra)
        {
            int line = width * 4;
            for (int y = 0; y < height; y++) Buffer.BlockCopy(bgra, (height - 1 - y) * line, flipped, y * line, line);
            long start = frames * 10_000_000L / fps;
            frames++;
            Write(picture, flipped, flipped.Length, start, frames * 10_000_000L / fps - start);
        }

        // Звук: пары левый-правый, 16 бит.
        public void AddSound(byte[] pcm, int length)
        {
            if (sound < 0 || length < 4) return;
            long start = samples * 10_000_000L / rate;
            samples += length / 4;
            Write(sound, pcm, length, start, samples * 10_000_000L / rate - start);
        }

        private void Write(int stream, byte[] data, int length, long time, long duration)
        {
            Check(MFCreateMemoryBuffer(length, out IntPtr buffer));
            Check(Method<LockCall>(buffer, 3)(buffer, out IntPtr memory, IntPtr.Zero, IntPtr.Zero));
            Marshal.Copy(data, 0, memory, length);
            Check(Method<Plain>(buffer, 4)(buffer));
            Check(Method<LengthCall>(buffer, 6)(buffer, length));
            Check(MFCreateSample(out IntPtr sample));
            Check(Method<AddBufferCall>(sample, 42)(sample, buffer));
            Check(Method<TimeCall>(sample, 36)(sample, time));
            Check(Method<TimeCall>(sample, 38)(sample, duration));
            int result = Method<WriteCall>(writer, 6)(writer, stream, sample);
            Marshal.Release(sample);
            Marshal.Release(buffer);
            Check(result);
        }

        // Дописывает оглавление файла. Без этого MP4 не откроется.
        public void Finish()
        {
            if (writer != IntPtr.Zero && frames > 0) Check(Method<Plain>(writer, 11)(writer));
        }

        public void Dispose()
        {
            if (writer != IntPtr.Zero) Marshal.Release(writer);
            writer = IntPtr.Zero;
            if (started) MFShutdown();
            started = false;
        }

        private static T Method<T>(IntPtr target, int number) where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(target), number * IntPtr.Size));

        private static void Int(IntPtr type, Guid key, int value) => Check(Method<SetInt>(type, 21)(type, ref key, value));
        private static void Long(IntPtr type, Guid key, long value) => Check(Method<SetLong>(type, 22)(type, ref key, value));
        private static void Id(IntPtr type, Guid key, Guid value) => Check(Method<SetGuid>(type, 24)(type, ref key, ref value));

        private static void Check(int result)
        {
            if (result < 0) throw new System.IO.IOException($"Кодировщик видео Windows: ошибка 0x{result:X8}");
        }
    }
}
