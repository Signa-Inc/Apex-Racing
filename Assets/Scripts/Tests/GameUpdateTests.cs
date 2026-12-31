using System;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace ApexRacing.Tests
{
    public class GameUpdateTests
    {
        private static readonly Uri GitHub = GameUpdate.Feed(Array.Empty<string>(), false, false);
        private const string Hash = "sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        private const string Json = "{\"tag_name\":\"v15.10\",\"assets\":[{\"name\":\"FullLock_v15.10.zip\"},"
            + "{\"name\":\"FullLock_Setup_v15.10.exe\",\"size\":3,\"digest\":\"" + Hash + "\","
            + "\"browser_download_url\":\"https://github.com/Signa-Inc/Full-Lock/releases/download/v15.10/FullLock_Setup_v15.10.exe\"}]}";

        [TestCase("15.1", "15", true)]
        [TestCase("15.10", "15.3", true)]
        [TestCase("16", "15.10", true)]
        [TestCase("15.3", "15.10", false)]
        [TestCase("15.3.0", "15.3", false)]
        [TestCase("16.1-beta", "15", false)]
        [TestCase("16..1", "15", false)]
        public void ComparesNumbers(string version, string current, bool expected)
        {
            Assert.That(GameUpdate.Newer(version, current), Is.EqualTo(expected));
        }

        [Test]
        public void OnlyTheInstallerForThisTag()
        {
            Assert.That(GameUpdate.Parse(Json, "15.3", GitHub).Version, Is.EqualTo("15.10"));
            Assert.That(GameUpdate.Parse(Json, "15.10", GitHub), Is.Null);
            Assert.That(GameUpdate.Parse(Json.Replace("Setup_v15.10", "Setup_v15.9"), "15", GitHub), Is.Null);
            Assert.That(GameUpdate.Parse(Json.Replace("github.com", "github.com.example.org"), "15", GitHub), Is.Null);
            Assert.That(GameUpdate.Parse("{}", "15", GitHub), Is.Null);
            Assert.That(GameUpdate.Parse("broken", "15", GitHub), Is.Null);
        }

        [Test]
        public void ChecksSizeAndDigest()
        {
            GameUpdate update = GameUpdate.Parse(Json, "15", GitHub);
            using var sha = SHA256.Create();
            byte[] hash = sha.ComputeHash(Encoding.ASCII.GetBytes("abc"));
            Assert.That(update.Matches(3, hash), Is.True);
            Assert.That(update.Matches(2, hash), Is.False);
            Assert.That(GameUpdate.Parse(Json.Replace(Hash, ""), "15", GitHub).Matches(3, hash), Is.False);
            hash[0] ^= 1;
            Assert.That(update.Matches(3, hash), Is.False);
        }

        [TestCase("https://127.0.0.1:8765/latest")]
        [TestCase("http://127.0.0.1/latest")]
        [TestCase("http://127.1:8765/latest")]
        [TestCase("http://localhost:8765/latest")]
        [TestCase("http://127.0.0.1:8765@example.org/latest")]
        [TestCase("http://127.0.0.1.example.org:8765/latest")]
        [TestCase("http://127.0.0.1:0/latest")]
        [TestCase("https://github.com/latest")]
        public void RejectsForeignFeed(string url)
        {
            Assert.That(GameUpdate.Feed(new[] { "-updatefeed", url }, false, false), Is.Null);
        }

        [Test]
        public void BatchAndDemoNeedLocalFeed()
        {
            Assert.That(GameUpdate.Feed(Array.Empty<string>(), true, false), Is.Null);
            Assert.That(GameUpdate.Feed(Array.Empty<string>(), false, true), Is.Null);
            Uri feed = GameUpdate.Feed(new[] { "-updatefeed", "http://127.0.0.1:8765/latest" }, true, true);
            Assert.That(feed, Is.Not.Null);
            Assert.That(GameUpdate.Allowed(new Uri("http://127.0.0.1:8765/setup"), feed, false), Is.True);
            Assert.That(GameUpdate.Allowed(new Uri("http://127.0.0.1:8766/setup"), feed, true), Is.False);
            Assert.That(GameUpdate.Allowed(new Uri("https://github.com/setup"), feed, true), Is.False);
        }

        [Test]
        public void ChecksEveryRedirect()
        {
            var cdn = new Uri("https://release-assets.githubusercontent.com/file");
            Assert.That(GameUpdate.Allowed(cdn, GitHub, false), Is.False);
            Assert.That(GameUpdate.Allowed(cdn, GitHub, true), Is.True);
            Assert.That(GameUpdate.Allowed(new Uri("https://release-assets.githubusercontent.com.example.org/file"), GitHub, true), Is.False);
            Assert.That(GameUpdate.Allowed(new Uri("http://github.com/file"), GitHub, true), Is.False);
            Assert.That(GameUpdate.Allowed(new Uri("http://127.0.0.1:8765/file"), GitHub, true), Is.False);
        }
    }
}
