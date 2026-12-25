using Rts.Client.Ui;
using UnityEngine;

namespace Rts.Client
{
    // Shows the right screen at the right time and gives the interface its sounds
    public sealed partial class GameApp
    {
        private MainMenu menu;
        private GameHud hud;
        private MenuScene scene;
        private Announcer announcer;

        public GameHud Hud => hud;
        public MainMenu Menu => menu;
        public MenuScene Scene => scene;

        partial void OpenMenu()
        {
            if (menu == null)
            {
                menu = new GameObject("Main Menu").AddComponent<MainMenu>();
                menu.transform.SetParent(transform, false);
                menu.SoundRequested += PlayInterfaceSound;
            }
            if (scene == null)
            {
                scene = new GameObject("Menu Scene").AddComponent<MenuScene>();
                scene.transform.SetParent(transform, false);
            }
            menu.Show(this);
        }

        partial void HideMenu()
        {
            if (menu != null) { menu.Hide(); }
            if (scene != null) { scene.gameObject.SetActive(false); Destroy(scene.gameObject); scene = null; }
        }

        partial void ShowInterface()
        {
            if (hud == null)
            {
                hud = new GameObject("Interface").AddComponent<GameHud>();
                hud.transform.SetParent(transform, false);
                hud.SoundRequested += PlayInterfaceSound;
            }
            hud.Show(match);
            match.SetInterface(() => hud.IsPointerOverUi, () => hud.IsTyping);
            announcer = new Announcer(match, sound);
        }

        partial void HideInterface()
        {
            announcer?.Dispose();
            announcer = null;
            if (hud != null) { hud.Hide(); }
        }

        private void PlayInterfaceSound(UiSound request)
        {
            switch (request)
            {
                case UiSound.Hover: sound.Play("UiHover", 0.6f); break;
                case UiSound.Click: sound.Play("UiClick"); break;
                case UiSound.Error: sound.Play("UiError"); break;
                case UiSound.ChatMessage: sound.Play("ChatMessage"); break;
                case UiSound.ChatNotify: sound.Play("ChatNotify"); break;
            }
        }
    }
}
