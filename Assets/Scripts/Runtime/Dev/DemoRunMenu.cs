using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace ApexRacing
{
    // Меню, как его трогает игрок: машины, окна, возврат в сюжет, повтор, призраки, сброс прогресса, клавиша коробки.
    public partial class DemoRun
    {
        private IEnumerator MenuRun(RenderTexture ui, VisualElement root)
        {
            RaceControl race = session.race;
            session.OpenMenu();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot(ui, "a_menu");

            // Номера подряд, не дожидаясь, пока лента доедет.
            int taken = 0, asked = 0;
            foreach (string id in new[] { "supra", "r34", "vaz2107", "p1", "s15", "turbos", "ae86", "f40", "s15" })
            {
                Button number = root.Q<Button>("car-" + id);
                Rect window = number.parent.parent.worldBound;
                if (!window.Overlaps(number.worldBound) || number.worldBound.center.x > window.xMax || number.worldBound.center.x < window.xMin) continue;
                asked++;
                Vector2 spot = ScreenSpot(number, 0.5f);
                yield return MouseTo(spot, true);
                yield return MouseTo(spot + Vector2.right * 40f, false);       // рука дёрнулась, пока кнопка была нажата
                if (session.Info.id == id) taken++;
            }
            Check("машина берётся с первого нажатия", asked >= 4 && taken == asked, taken);

            yield return Click(ButtonNamed(root, "Одиночная игра"));
            Check("одиночная игра открыта", ButtonNamed(root, "Свободная езда") != null && ButtonNamed(root, "Карта") != null && ButtonNamed(root, "Авторы") == null, 0f);
            yield return Shot(ui, "b_single");
            yield return Hold(0.08f, Key.Escape);
            yield return null;
            Check("Esc: снова главный список", ButtonNamed(root, "Авторы") != null, 0f);

            yield return Click(ButtonNamed(root, "Мультиплеер"));
            yield return Shot(ui, "c_online");
            Check("мультиплеер открыт", session.InMenuPanel, 0f);
            yield return Hold(0.08f, Key.Escape);

            // Призраки: соперник стоит ровно на машине игрока, и ничего не происходит.
            GameOptions.Set(GameOptions.Find("ghosts"), 1);
            race.Place.Value = 0;
            session.menu.Close(true);
            race.StartCircuit();
            yield return new WaitForSeconds(0.5f);
            Check("призраки включены", Vehicle.GhostRace, 0f);
            Vehicle other = race.rivals.First(r => r.gameObject.activeSelf);
            other.Place(session.car.transform.position, session.car.transform.rotation);
            yield return new WaitForSeconds(0.7f);
            float apart = Vector3.Distance(other.transform.position, session.car.transform.position);
            Check("соперник проезжает насквозь", apart < 0.6f && session.car.transform.up.y > 0.99f, apart);
            GameOptions.Set(GameOptions.Find("ghosts"), 0);

            // «Повтор» с паузы — весь заезд с начала.
            yield return new WaitForSeconds(4f);
            float clock = race.Circuit.Clock;
            yield return Hold(0.08f, Key.Escape);
            yield return Shot(ui, "d_pause");
            yield return Click(ButtonNamed(root, "Повтор"));
            yield return null;
            Check("«Повтор» начинает заезд заново", race.Circuit != null && race.Circuit.Clock < clock - 1f && race.Circuit.State == CircuitRace.Phase.Countdown && Time.timeScale == 1f, race.Circuit.Clock);
            Check("без призраков машины снова твёрдые", !Vehicle.GhostRace, 0f);

            // T меняет коробку на ходу и обратно.
            yield return new WaitForSeconds(4f);
            bool manual = GameOptions.ManualGearbox;
            yield return Hold(0.08f, Key.T);
            Check("T: другая коробка", GameOptions.ManualGearbox != manual && session.car.AutoGearbox.enabled == manual, 0f);
            yield return Hold(0.08f, Key.T);
            Check("T: прежняя коробка", GameOptions.ManualGearbox == manual && session.car.AutoGearbox.enabled != manual, 0f);

            // Арка финиша стоит только в драге.
            Check("на круге арки драга нет", !race.dragFinish.activeSelf, 0f);
            session.OpenMenu();
            session.menu.Close(true);
            race.StartDrag();
            yield return null;
            Check("на драге финиш виден", race.dragFinish.activeSelf, race.dragFinish.transform.position.z);

            // Из заезда сюжета «Меню» возвращает в сюжет.
            session.OpenMenu();
            session.story.Begin(StoryBook.Chapters[0].events[0]);
            yield return new WaitForSeconds(0.5f);
            Check("заезд сюжета начался", session.story.Seated && race.Order != null, 0f);
            yield return Hold(0.08f, Key.Escape);
            yield return Shot(ui, "e_story_pause");
            Button menu = ButtonNamed(root, "К сюжету") ?? ButtonNamed(root, "Главное меню");
            yield return Click(menu);
            yield return new WaitForSecondsRealtime(0.4f);
            Check("«Меню» вернуло к сюжету", session.InMenuPanel && ButtonNamed(root, "В меню") != null, 0f);
            yield return Shot(ui, "f_story");

            // Сброс прогресса: сначала передумать, потом согласиться.
            session.story.Save.Settle(StoryBook.Chapters[0].events[0], true, out _);
            int won = session.story.Save.won.Count;
            session.OpenMenu();
            session.OpenOptions();
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Click(ButtonNamed(root, "Игра"));
            yield return Shot(ui, "g_options_game");
            yield return Click(ButtonNamed(root, "Сбросить прогресс"));
            yield return Shot(ui, "h_confirm");
            yield return Click(root.Q<Button>("confirm-no"));
            Check("передумал: прогресс цел", won > 0 && session.story.Save.won.Count == won, won);
            yield return Click(ButtonNamed(root, "Сбросить прогресс"));
            yield return Click(root.Q<Button>("confirm-yes"));
            Check("согласился: прогресс сброшен", session.story.Save.won.Count == 0 && StorySave.Load().won.Count == 0 && session.story.Save.cars.Count == 1, session.story.Save.won.Count);
            foreach (string tab in new[] { "Графика", "Тени и эффекты", "Экран", "Приборы", "Управление", "Клавиши", "Звук" })
            {
                Button one = ButtonNamed(root, tab);
                Check($"раздел «{tab}»", one != null, 0f);
                yield return Click(one);
                yield return Shot(ui, "i_" + tab.Replace(' ', '_'));
            }
        }
    }
}
