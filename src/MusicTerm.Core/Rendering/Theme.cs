using System;
using System.Collections.Generic;
using System.Globalization;

namespace MusicTerm.Rendering
{
    public readonly record struct Rgb(byte R, byte G, byte B)
    {
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";

        public static Rgb FromHex(string hex)
        {
            hex = hex.TrimStart('#');
            return new Rgb(
                byte.Parse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        }

        public static Rgb Lerp(Rgb a, Rgb b, double t)
        {
            t = Math.Clamp(t, 0, 1);
            return new Rgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }
    }

    /// <summary>A colour scheme: window background, selection background and one colour per <see cref="Tone"/>.</summary>
    public sealed class Theme
    {
        public string Name { get; }
        public bool IsDark { get; }
        public Rgb Background { get; }
        public Rgb SelectionBackground { get; }
        public Rgb Border { get; }
        /// <summary>Colour the accent drifts toward when the music is loud and "Reactive accent" is on.</summary>
        public Rgb AccentHot { get; }
        private readonly Dictionary<Tone, Rgb> _colors;

        public Theme(string name, bool isDark, Rgb background, Rgb selection, Rgb border, Rgb accentHot, Dictionary<Tone, Rgb> colors)
        {
            Name = name; IsDark = isDark; Background = background; SelectionBackground = selection;
            Border = border; AccentHot = accentHot; _colors = colors;
        }

        public Rgb Color(Tone tone) => _colors.TryGetValue(tone, out var c) ? c : _colors[Tone.Normal];

        /// <summary>Copy of this theme whose accent colours are pushed toward <see cref="AccentHot"/> by <paramref name="amount"/> (0..1).</summary>
        public Theme WithReactiveAccent(double amount)
        {
            if (amount <= 0.001) return this;
            var colors = new Dictionary<Tone, Rgb>(_colors);
            foreach (var t in new[] { Tone.Accent, Tone.Progress, Tone.Title })
                colors[t] = Rgb.Lerp(Color(t), AccentHot, amount * 0.85);
            return new Theme(Name, IsDark, Background, SelectionBackground, Border, AccentHot, colors);
        }
    }

    public static class Themes
    {
        private static Theme Make(string name, bool dark, string bg, string sel, string border, string hot,
            string normal, string dim, string bright, string accent, string good, string warn, string error,
            string title, string progress, string progressDim, string heart, string s1, string s2, string s3)
        {
            var c = new Dictionary<Tone, Rgb>
            {
                [Tone.Normal] = Rgb.FromHex(normal), [Tone.Dim] = Rgb.FromHex(dim), [Tone.Bright] = Rgb.FromHex(bright),
                [Tone.Accent] = Rgb.FromHex(accent), [Tone.Good] = Rgb.FromHex(good), [Tone.Warn] = Rgb.FromHex(warn),
                [Tone.Error] = Rgb.FromHex(error), [Tone.Selected] = Rgb.FromHex(bright), [Tone.Title] = Rgb.FromHex(title),
                [Tone.Progress] = Rgb.FromHex(progress), [Tone.ProgressDim] = Rgb.FromHex(progressDim),
                [Tone.Heart] = Rgb.FromHex(heart), [Tone.Spec1] = Rgb.FromHex(s1), [Tone.Spec2] = Rgb.FromHex(s2),
                [Tone.Spec3] = Rgb.FromHex(s3),
            };
            return new Theme(name, dark, Rgb.FromHex(bg), Rgb.FromHex(sel), Rgb.FromHex(border), Rgb.FromHex(hot), c);
        }

        /// <summary>The original MusicTerm look (#1e1e1e), now with real colour.</summary>
        public static readonly Theme ClassicDark = Make("Classic Dark", true, "#1E1E1E", "#2F3B4A", "#404040", "#FF5C5C",
            "#D4D4D4", "#808080", "#FFFFFF", "#4FC1FF", "#6BD98A", "#E5C07B", "#F2646A",
            "#4FC1FF", "#4FC1FF", "#4A4A4A", "#F2646A", "#4FC1FF", "#6BD98A", "#E5C07B");

        public static readonly Theme FedoraBlue = Make("Fedora Blue", true, "#10192B", "#233B63", "#2B4A7A", "#F5A525",
            "#D6E2F5", "#6E83A6", "#FFFFFF", "#51A2DA", "#6BD98A", "#F5A525", "#F2646A",
            "#7DB8E8", "#51A2DA", "#2B3F63", "#FF6B8B", "#294172", "#51A2DA", "#9CCBF0");

        public static readonly Theme SolarizedDark = Make("Solarized Dark", true, "#002B36", "#0B4552", "#17505C", "#CB4B16",
            "#93A1A1", "#586E75", "#FDF6E3", "#2AA198", "#859900", "#B58900", "#DC322F",
            "#268BD2", "#2AA198", "#124855", "#D33682", "#268BD2", "#2AA198", "#B58900");

        public static readonly Theme PaperLight = Make("Paper Light", false, "#FAF8F3", "#DCE6F2", "#C9C4B8", "#C0392B",
            "#2B2B2B", "#8A8A8A", "#000000", "#0B6BCB", "#1E8E3E", "#B26A00", "#C5221F",
            "#0B6BCB", "#0B6BCB", "#D9D5CA", "#D81B60", "#0B6BCB", "#1E8E3E", "#B26A00");

        public static readonly Theme AmberTerminal = Make("Amber Terminal", true, "#120C02", "#3A2A06", "#4A3508", "#FFE08A",
            "#E3A62B", "#7A5A14", "#FFD27A", "#FFB000", "#B8D96B", "#FFB000", "#FF6A4D",
            "#FFB000", "#FFB000", "#3A2A06", "#FF7A59", "#8A5F00", "#FFB000", "#FFE08A");

        public static readonly IReadOnlyList<Theme> All = new[] { ClassicDark, FedoraBlue, SolarizedDark, PaperLight, AmberTerminal };

        public static Theme ByName(string? name)
        {
            if (!string.IsNullOrWhiteSpace(name))
                foreach (var t in All)
                    if (string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)) return t;
            return ClassicDark;
        }

        public static Theme Next(Theme current, int delta)
        {
            int i = 0;
            for (int k = 0; k < All.Count; k++) if (ReferenceEquals(All[k], current) || All[k].Name == current.Name) i = k;
            return All[((i + delta) % All.Count + All.Count) % All.Count];
        }
    }

    /// <summary>The window grid sizes the user can choose between.</summary>
    public enum GridSize { Compact, Comfortable, Large }

    public static class GridSizes
    {
        public static (int Cols, int Rows) Dimensions(GridSize s) => s switch
        {
            GridSize.Comfortable => (60, 18),
            GridSize.Large => (80, 24),
            _ => (44, 13),       // the original widget size
        };
    }
}
