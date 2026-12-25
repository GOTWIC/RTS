using System;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Builds short texts without garbage. One instance is shared; finish a text before starting the next.</summary>
    public sealed class TextBuffer
    {
        private char[] data = new char[128];
        private int length;

        public int Length => length;

        public TextBuffer Clear() { length = 0; return this; }

        public TextBuffer Add(char c)
        {
            if (length == data.Length) { Array.Resize(ref data, length * 2); }
            data[length++] = c;
            return this;
        }

        public TextBuffer Add(string text)
        {
            if (text == null) { return this; }
            foreach (char c in text) { Add(c); }
            return this;
        }

        /// <summary>Whole number with a comma between thousands.</summary>
        public TextBuffer Add(long value)
        {
            if (value < 0) { Add('-'); value = -value; }
            long unit = 1;
            int digits = 1;
            while (value / unit >= 10) { unit *= 10; digits++; }
            for (; unit > 0; unit /= 10, digits--)
            {
                Add((char)('0' + value / unit % 10));
                if (digits > 1 && digits % 3 == 1) { Add(','); }
            }
            return this;
        }

        public TextBuffer AddFixed(float value, int decimals)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) { return Add('0'); }
            long scale = 1;
            for (int i = 0; i < decimals; i++) { scale *= 10; }
            long scaled = (long)Math.Round((double)value * scale, MidpointRounding.AwayFromZero);
            if (scaled < 0) { Add('-'); scaled = -scaled; }
            Add(scaled / scale);
            if (decimals == 0) { return this; }
            Add('.');
            for (long unit = scale / 10; unit > 0; unit /= 10) { Add((char)('0' + scaled / unit % 10)); }
            return this;
        }

        /// <summary>Drops the decimals when they are zero: 0.35, 2.5, 4.</summary>
        public TextBuffer AddShort(float value, int maxDecimals = 2)
        {
            int decimals = maxDecimals;
            for (float power = 1, i = 0; i < maxDecimals; i++, power *= 10)
            {
                if (Math.Abs(value * power - Math.Round(value * power)) < 1e-3 * power) { decimals = (int)i; break; }
            }
            return AddFixed(value, decimals);
        }

        /// <summary>1:05, 12:40 or 1:02:09.</summary>
        public TextBuffer AddClock(int seconds)
        {
            if (seconds < 0) { seconds = 0; }
            int hours = seconds / 3600, minutes = seconds / 60 % 60;
            if (hours > 0) { Add(hours).Add(':').AddTwo(minutes); }
            else { Add(minutes); }
            return Add(':').AddTwo(seconds % 60);
        }

        private TextBuffer AddTwo(int value) => Add((char)('0' + value / 10 % 10)).Add((char)('0' + value % 10));

        public void To(TextElement element) => element.SetText(data, 0, length);

        public override string ToString() => new string(data, 0, length);
    }
}
