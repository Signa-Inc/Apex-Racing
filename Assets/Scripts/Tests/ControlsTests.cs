using System;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace ApexRacing.Tests
{
    // Клавиши по умолчанию и перевод старых настроек на новые.
    public class ControlsTests
    {
        private static Controls.Bind[] Binds(params (Act act, Key key)[] changed) => Array.ConvertAll(Controls.All, b =>
        {
            var bind = new Controls.Bind { act = b.act, title = b.title, standard = b.standard };
            int own = Array.FindIndex(changed, c => c.act == b.act);
            typeof(Controls.Bind).GetProperty("Key").SetValue(bind, own < 0 ? b.standard : changed[own].key);
            return bind;
        });

        private static Key Of(Controls.Bind[] binds, Act act) => Array.Find(binds, b => b.act == act).Key;

        [Test]
        public void CameraIsOnVAndNothingClashes()
        {
            Assert.That(Controls.Find(Act.Camera).standard, Is.EqualTo(Key.V));
            Assert.That(Array.ConvertAll(Controls.All, b => b.standard), Is.Unique);
        }

        [Test]
        public void CleanScreenKeepsExistingKeys()
        {
            Assert.AreEqual(Key.I, Controls.Find(Act.Clean).standard);
            Controls.Bind[] binds = Binds((Act.Horn, Key.I));
            Controls.FindRoom(binds, Act.Clean);
            Assert.AreEqual(Key.I, Of(binds, Act.Horn));
            Assert.IsTrue(Controls.Allowed(Of(binds, Act.Clean)));
            Assert.That(Array.ConvertAll(binds, b => b.Key), Is.Unique);
        }

        [Test]
        public void OldCameraKeyMovesToV()
        {
            Controls.Bind[] binds = Binds((Act.Camera, Key.B));
            Controls.MoveCamera(binds, Key.B);
            Assert.That(Of(binds, Act.Camera), Is.EqualTo(Key.V));

            // Совсем старые настройки: камера на C, вида назад ещё нет.
            binds = Binds((Act.Camera, Key.C));
            Controls.Renew(binds);
            Assert.That(Of(binds, Act.Camera), Is.EqualTo(Key.V));
            Assert.That(Of(binds, Act.LookBack), Is.EqualTo(Key.C));
        }

        [Test]
        public void OwnChoiceStays()
        {
            Controls.Bind[] binds = Binds((Act.Camera, Key.N));
            Controls.MoveCamera(binds, Key.B);
            Assert.That(Of(binds, Act.Camera), Is.EqualTo(Key.N));

            // Игрок отдал V сигналу: не отбираем.
            binds = Binds((Act.Camera, Key.B), (Act.Horn, Key.V));
            Controls.MoveCamera(binds, Key.B);
            Assert.That(Of(binds, Act.Camera), Is.EqualTo(Key.B));
        }
    }
}
