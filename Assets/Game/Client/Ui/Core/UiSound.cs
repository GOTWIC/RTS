using System;

namespace Rts.Client.Ui
{
    public enum UiSound { Hover, Click, Error, ChatMessage, ChatNotify }

    /// <summary>Controls report sounds here; whichever screen is showing passes them on.</summary>
    internal static class UiSounds
    {
        public static event Action<UiSound> Requested;
        public static void Play(UiSound sound) => Requested?.Invoke(sound);
    }
}
