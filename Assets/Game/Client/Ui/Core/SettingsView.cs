using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Every option of <see cref="GameSettings"/>. Changes apply at once. Used by the menu and in a match.</summary>
    internal sealed class SettingsView : VisualElement
    {
        private static readonly float[] Scales = { 0.8f, 0.9f, 1f, 1.15f, 1.3f };

        public SettingsView()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("settings");

            VisualElement sound = Group("Sound");
            Percent(sound, "Master volume", GameSettings.MasterVolume, v => GameSettings.MasterVolume = v);
            Percent(sound, "Music", GameSettings.MusicVolume, v => GameSettings.MusicVolume = v);
            Percent(sound, "Effects", GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v);
            Percent(sound, "Interface", GameSettings.InterfaceVolume, v => GameSettings.InterfaceVolume = v);

            VisualElement picture = Group("Picture");
            Row(picture, "Quality", new UiChoice(new[] { "Low", "Medium", "High" }, GameSettings.Quality, i => GameSettings.Quality = i));
            Row(picture, "Fullscreen", new UiSwitch(GameSettings.Fullscreen, v => GameSettings.Fullscreen = v));
            var names = new string[Scales.Length];
            int current = 2;
            for (int i = 0; i < Scales.Length; i++)
            {
                names[i] = Mathf.RoundToInt(Scales[i] * 100f) + "%";
                if (Mathf.Abs(Scales[i] - GameSettings.InterfaceScale) < 0.05f) { current = i; }
            }
            Row(picture, "Interface size", new UiChoice(names, current, i => GameSettings.InterfaceScale = Scales[i]).AddClasses("choice--tight"));

            VisualElement control = Group("Controls");
            Row(control, "Camera speed", new UiSlider(0.25f, 3f, 0.05f, GameSettings.CameraSpeed, v => Mathf.RoundToInt(v * 100f) + "%", v => GameSettings.CameraSpeed = v));
            Row(control, "Move camera at screen edge", new UiSwitch(GameSettings.EdgeScroll, v => GameSettings.EdgeScroll = v));
            Row(control, "Always show health bars", new UiSwitch(GameSettings.ShowHealthBars, v => GameSettings.ShowHealthBars = v));

            VisualElement chat = Group("Chat");
            Row(chat, "Computer players", new UiChoice(new[] { "Silent", "Short lines", "Free talk" }, GameSettings.AiChat, i => GameSettings.AiChat = i).AddClasses("choice--tight"));

            VisualElement help = Group("Help");
            Row(help, "Show first steps", new UiSwitch(GameSettings.FirstSteps, v => GameSettings.FirstSteps = v));

            this.With(Ui.Box("settings__column").With(sound, control), Ui.Box("settings__column settings__column--last").With(picture, chat, help));
        }

        private static VisualElement Group(string title) => Ui.Box("settings__group").With(Ui.Text(title, "heading"));

        private static void Percent(VisualElement group, string name, float value, Action<float> changed) =>
            Row(group, name, new UiSlider(0f, 1f, 0.05f, value, v => Mathf.RoundToInt(v * 100f) + "%", changed));

        internal static void Row(VisualElement group, string name, VisualElement control) =>
            group.Add(Ui.Box("field").With(Ui.Text(name, "field__name"), control));
    }
}
