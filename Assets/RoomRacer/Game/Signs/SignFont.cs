using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoomRacer
{
    /// <summary>The letters and icons for signs. The Room Racer menu fills it from Fonts/Letters.json.</summary>
    public sealed class SignFont : ScriptableObject
    {
        [Serializable]
        public struct Glyph
        {
            public int code;
            public int x, y, w, h;
            public float left, top, advance;
        }

        public Material material;
        public int em = 64;
        public int width = 1024;
        public int height = 512;

        [Tooltip("Height of a capital letter, for a text size of 1.")]
        public float capitals = 0.64f;

        public Glyph[] glyphs = new Glyph[0];

        Dictionary<int, Glyph> byCode;

        // The same four buttons and the shoulders have other names on every gamepad. [A] is always the lower one.
        static readonly Dictionary<PadBrand, (string name, char code)[]> Brands = new Dictionary<PadBrand, (string, char)[]>
        {
            [PadBrand.PlayStation] = new[]
            {
                ("[A]", '\uE021'), ("[B]", '\uE022'), ("[X]", '\uE023'), ("[Y]", '\uE024'),
                ("[RT]", '\uE025'), ("[LT]", '\uE026'), ("[RB]", '\uE027'), ("[LB]", '\uE028'),
            },
            [PadBrand.Nintendo] = new[]
            {
                ("[A]", '\uE002'), ("[B]", '\uE001'), ("[X]", '\uE004'), ("[Y]", '\uE003'),
                ("[RT]", '\uE029'), ("[LT]", '\uE02A'), ("[RB]", '\uE02D'), ("[LB]", '\uE02E'),
            },
            [PadBrand.LeftQuest] = new[] { ("[A]", '\uE003'), ("[B]", '\uE004') },
        };

        const int MostKept = 600;
        static readonly Dictionary<string, string> kept = new Dictionary<string, string>();
        static PadBrand keptFor;

        // In a text, write these for an icon.
        static readonly (string name, char code)[] Icons =
        {
            ("[A]", '\uE001'), ("[B]", '\uE002'), ("[X]", '\uE003'), ("[Y]", '\uE004'), ("[RT]", '\uE005'), ("[LT]", '\uE006'),
            ("[stick]", '\uE007'), ("[star]", '\uE008'), ("[no star]", '\uE009'), ("[spark]", '\uE00A'), ("[clock]", '\uE00B'),
            ("[flag]", '\uE00C'), ("[menu]", '\uE00D'), ("[next]", '\uE00E'), ("[gate]", '\uE00F'), ("[driver]", '\uE010'),
            ("[check]", '\uE011'), ("[crown]", '\uE012'), ("[lock]", '\uE013'), ("[wifi]", '\uE014'), ("[globe]", '\uE015'),
            ("[bars0]", '\uE016'), ("[bars1]", '\uE017'), ("[bars2]", '\uE018'), ("[bars3]", '\uE019'), ("[pad]", '\uE01A'), ("[RB]", '\uE02B'), ("[LB]", '\uE02C'),
            ("[quest]", '\uE01B'), ("[robot]", '\uE01C'), ("[people]", '\uE01D'), ("[delete]", '\uE01E'), ("[moon]", '\uE01F'),
            ("[keys]", '\uE020'),
        };

        public bool TryGet(int code, out Glyph glyph)
        {
            if (byCode == null)
            {
                byCode = new Dictionary<int, Glyph>();
                foreach (Glyph one in glyphs) byCode[one.code] = one;
            }
            return byCode.TryGetValue(code, out glyph);
        }

        /// <summary>Puts the icons into a text. The buttons look like those of the controller that is in use.</summary>
        public static string WithIcons(string text)
        {
            if (text.IndexOf('[') < 0) return text;
            if (keptFor != InHands.Brand || kept.Count > MostKept)
            {
                kept.Clear();
                keptFor = InHands.Brand;
            }
            if (kept.TryGetValue(text, out string known)) return known;
            string with = text;
            if (Brands.TryGetValue(keptFor, out (string name, char code)[] buttons))
                foreach ((string name, char code) in buttons) with = with.Replace(name, code.ToString());
            foreach ((string name, char code) in Icons) with = with.Replace(name, code.ToString());
            return kept[text] = with;
        }

        /// <summary>Call this after the list has changed.</summary>
        public void Refresh() => byCode = null;

        void OnValidate() => Refresh();
    }
}
