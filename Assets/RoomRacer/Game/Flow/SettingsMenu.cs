using System.Collections;

namespace RoomRacer
{
    /// <summary>The page with the settings. A press changes a line, and so does pushing the stick to the side.</summary>
    public sealed class SettingsMenu
    {
        const string Privacy = "Playing alone, nothing leaves this headset. Playing together, the others see a made-up name, your car and which kind of "
            + "controller you use. For friends in other places, Unity's servers pass that on. They see the internet address of your headset and give it a "
            + "number. Your room, your real name and your voice are never sent.";

        readonly PadMenu pads = new PadMenu();

        /// <summary>Shows it until the player goes back.</summary>
        public IEnumerator Show(Stage stage)
        {
            var page = new CardPage { title = "Settings", footer = "[B] Back" };
            stage.Card.Show(page);
            yield return null;
            for (;;)
            {
                page.items = new[] { "Driving help", "Road", "Music", "Sounds", "Voices", "Controller", "Privacy" };
                page.details = new[]
                {
                    stage.Help.enabled ? "on" : "off", RoadSize.Name, Volumes.Show(Volumes.Music), Volumes.Show(Volumes.Effects), Volumes.Show(Volumes.Voices), PadMenu.Status, "[next]",
                };
                bool pressed = stage.MoveThrough(page);
                int side = pressed ? 1 : stage.Buttons.StepAside;
                if (stage.Buttons.Back) break;
                yield return null;
                if (side == 0) continue;
                switch (page.selected)
                {
                    case 0: stage.SwitchHelp(); break;
                    case 1:
                        RoadSize.Next(side);
                        stage.Builder.RoadWidth = RoadSize.For(stage.Builder.Settings.width);
                        break;
                    case 2: Volumes.Music = Volumes.Next(Volumes.Music, side); break;
                    case 3: Volumes.Effects = Volumes.Next(Volumes.Effects, side); break;
                    case 4: Volumes.Voices = Volumes.Next(Volumes.Voices, side); break;
                    case 5:
                        if (!pressed) continue;
                        yield return pads.Show(stage);
                        stage.Card.Show(page);
                        yield return null;
                        continue;
                    case 6:
                        if (!pressed) continue;
                        yield return stage.Choose(new CardPage { title = "Privacy", text = Privacy, items = new[] { "OK" } }, true);
                        stage.Card.Show(page);
                        yield return null;
                        continue;
                }
                if (!pressed) Sounds.Play(Sound.Move);
            }
            Sounds.Play(Sound.Undo);
            stage.Card.Hide();
        }
    }
}
