using System;
using System.Collections.Generic;
using System.Globalization;

namespace RoomRacer.Online
{
    /// <summary>
    /// What was written behind the program's name when it was started: -name Mumbai -digit 1. Everything can also be a
    /// variable of the computer, with RACER_ in front: RACER_NAME=Mumbai. Secrets belong there, because other programs can
    /// read what stands behind a name.
    /// </summary>
    public sealed class ServerWords
    {
        readonly Dictionary<string, string> words = new Dictionary<string, string>();

        public ServerWords(string[] line)
        {
            for (int i = 1; i < line.Length; i++)
            {
                if (!line[i].StartsWith("-")) continue;
                bool hasValue = i + 1 < line.Length && (!line[i + 1].StartsWith("-") || double.TryParse(line[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out _));
                words[line[i].TrimStart('-').ToLowerInvariant()] = hasValue ? line[++i] : "yes";
            }
        }

        public bool Has(string word) => Text(word) != null;

        public string Text(string word, string otherwise = null)
        {
            if (words.TryGetValue(word, out string value)) return value;
            value = Environment.GetEnvironmentVariable("RACER_" + word.ToUpperInvariant());
            return string.IsNullOrEmpty(value) ? otherwise : value;
        }

        public int Number(string word, int otherwise) => int.TryParse(Text(word), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) ? value : otherwise;

        public float Decimal(string word, float otherwise) => float.TryParse(Text(word), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) ? value : otherwise;
    }
}
