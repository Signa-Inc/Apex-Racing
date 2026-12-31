using System;
using System.IO;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ApexRacing
{
    public sealed class GameUpdate
    {
        private const string Latest = "https://api.github.com/repos/Signa-Inc/Full-Lock/releases/latest";

        [DataContract]
        private class Release
        {
            [DataMember] public string tag_name;
            [DataMember] public Asset[] assets;
        }

        [DataContract]
        private class Asset
        {
            [DataMember] public string name, browser_download_url, digest;
            [DataMember] public long size;
        }

        public string Version { get; private set; }
        private Uri address;
        private long size;
        private string digest;

        public static Uri Feed(string[] args, bool batch, bool demo)
        {
            int index = Array.IndexOf(args, "-updatefeed");
            if (index < 0) return batch || demo ? null : new Uri(Latest);
            if (index + 1 >= args.Length || !Uri.TryCreate(args[index + 1], UriKind.Absolute, out Uri url)) return null;
            // Uri понимает и сокращённые адреса вроде 127.1. Принимаем только буквальную запись с портом.
            return url.Port > 0 && url.OriginalString.StartsWith($"http://127.0.0.1:{url.Port}/", StringComparison.Ordinal)
                && url.Host == "127.0.0.1" && url.IsWellFormedOriginalString() ? url : null;
        }

        public static bool Allowed(Uri url, Uri feed, bool redirect)
        {
            if (!url.IsAbsoluteUri || url.UserInfo.Length != 0) return false;
            if (feed.Scheme == "http")
                return url.Scheme == "http" && url.Host == "127.0.0.1" && url.Port == feed.Port;
            if (url.Scheme != "https" || !url.IsDefaultPort) return false;
            return url.Host == "github.com" || redirect && (url.Host == "release-assets.githubusercontent.com"
                || url.Host == "objects.githubusercontent.com" || url.Host == "github-releases.githubusercontent.com");
        }

        public static bool Newer(string version, string current)
        {
            if (string.IsNullOrEmpty(version) || string.IsNullOrEmpty(current)) return false;
            string[] a = version.Split('.'), b = current.Split('.');
            int order = 0;
            for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
            {
                if (!Part(a, i, out int x) || !Part(b, i, out int y)) return false;
                if (order == 0) order = x.CompareTo(y);
            }
            return order > 0;
        }

        private static bool Part(string[] parts, int index, out int value)
        {
            value = 0;
            return index >= parts.Length || int.TryParse(parts[index], System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out value);
        }

        public static GameUpdate Parse(string json, string current, Uri feed)
        {
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
            Release release;
            try { release = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(input); }
            catch (SerializationException) { return null; }
            if (release?.assets == null || release.tag_name?.StartsWith("v", StringComparison.Ordinal) != true) return null;
            string version = release.tag_name.Substring(1);
            if (!Newer(version, current)) return null;
            foreach (Asset asset in release.assets)
                if (asset?.name == $"FullLock_Setup_v{version}.exe" && asset.size > 0
                    && Uri.TryCreate(asset.browser_download_url, UriKind.Absolute, out Uri url) && Allowed(url, feed, false))
                    return new GameUpdate { Version = version, address = url, size = asset.size, digest = asset.digest };
            return null;
        }

        private static HttpClient Client(Uri feed)
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = feed.Scheme == "https" };
            var client = new HttpClient(handler) { MaxResponseContentBufferSize = 1024 * 1024 };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FullLock");
            return client;
        }

        public static async Task<GameUpdate> Check(Uri feed, string current, CancellationToken stop)
        {
            using var client = Client(feed);
            client.Timeout = TimeSpan.FromSeconds(6);
            using var response = await client.GetAsync(feed, stop);
            return response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(), current, feed) : null;
        }

        public bool Matches(long length, byte[] hash) => length == size && hash.Length == 32 &&
            string.Equals(digest, "sha256:" + BitConverter.ToString(hash).Replace("-", ""), StringComparison.OrdinalIgnoreCase);

        public async Task<FileStream> Download(Uri feed, string path, IProgress<int> progress, CancellationToken stop)
        {
            if (digest == null || digest.Length != 71 || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("В релизе нет контрольной суммы SHA-256. Установка отменена.");
            using var client = Client(feed);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
            Uri url = address;
            for (int hop = 0; hop <= 5 && Allowed(url, feed, hop > 0); hop++)
            {
                timeout.CancelAfter(30000);
                using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                if ((int)response.StatusCode is 301 or 302 or 303 or 307 or 308 && response.Headers.Location != null)
                {
                    url = new Uri(url, response.Headers.Location);
                    continue;
                }
                response.EnsureSuccessStatusCode();
                using var input = await response.Content.ReadAsStreamAsync();
                using var cancel = timeout.Token.Register(input.Dispose);
                byte[] buffer = new byte[128 * 1024];
                int count, percent = 0;
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    while ((count = await input.ReadAsync(buffer, 0, buffer.Length, timeout.Token)) > 0)
                    {
                        timeout.CancelAfter(30000);
                        if (count > size - file.Position) throw new InvalidDataException("Размер установщика больше указанного в релизе.");
                        file.Write(buffer, 0, count);
                        int next = (int)(100.0 * file.Position / size);
                        if (next != percent) progress.Report(percent = next);
                    }
                }
                return Verify(path, stop);
            }
            throw new InvalidDataException("Недопустимый адрес установщика. Загрузка отменена.");
        }

        // Проверяем файл на диске и не разрешаем заменить его до запуска.
        private FileStream Verify(string path, CancellationToken stop)
        {
            var file = File.OpenRead(path);
            try
            {
                using var hash = SHA256.Create();
                using var cancel = stop.Register(file.Dispose);
                if (file.Length != size || !Matches(file.Length, hash.ComputeHash(file)))
                    throw new InvalidDataException("Размер или SHA-256 не совпадает. Установка отменена.");
                return file;
            }
            catch
            {
                file.Dispose();
                throw;
            }
        }
    }
}
