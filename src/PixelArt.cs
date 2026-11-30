namespace Svitac;

/// <summary>Slike od piksela za efekt "Slika": 23 stupca × 6 redova, jedna tipka = jedan piksel.</summary>
public sealed class PixelArt
{
    public const int Cols = 23, Rows = 6;

    public string Id { get; init; }
    public string Name { get; init; }           // hrvatski naziv (prevodi se s L.T)
    public string[] Pixels { get; init; }       // 6 redaka po 23 znaka
    public Dictionary<char, Color> Palette { get; init; }
    public Dictionary<char, string> Live { get; init; } = new();   // znak → twinkle, pulse, shimmer, flicker, blink

    /// <summary>Boja piksela u trenutku t; ph je pomak faze da zvijezde ne trepću sve zajedno.</summary>
    public Color Pixel(int r, int c, double t, double ph)
    {
        string row = Pixels[Math.Clamp(r, 0, Rows - 1)];
        char ch = c >= 0 && c < row.Length ? row[c] : '.';
        if (!Palette.TryGetValue(ch, out var col) && !Palette.TryGetValue('.', out col)) col = Color.Black;
        if (!Live.TryGetValue(ch, out var mode)) return col;
        return mode switch
        {
            "twinkle" => ColorUtil.Scale(col, 0.45 + 0.55 * Math.Abs(Math.Sin(t * 1.3 + ph))),
            "pulse" => ColorUtil.Scale(col, 0.5 + 0.25 * (1 + Math.Sin(t * 2.2))),
            "shimmer" => ColorUtil.Scale(col, 0.75 + 0.25 * Math.Sin(t * 3 + ph * 0.5)),
            "flicker" => ColorUtil.Scale(col, 0.6 + 0.4 * Flick(t * 9, ph)),
            "blink" => t % 4 < 0.18 && Palette.TryGetValue('K', out var lid) ? lid : col,
            _ => col
        };
    }

    private static double Flick(double x, double y)
    {
        unchecked
        {
            int h = (int)Math.Floor(x) * 374761393 + (int)Math.Floor(y * 10) * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            double a = ((h ^ (h >> 16)) & 0x7fffffff) / (double)int.MaxValue;
            return a;
        }
    }

    private static Dictionary<char, Color> Pal(params (char Ch, string Hex)[] p) =>
        p.ToDictionary(x => x.Ch, x => ColorUtil.Parse(x.Hex));

    private static string[] Fit(params string[] rows) =>
        rows.Select(r => (r + new string('.', Cols)).Substring(0, Cols)).ToArray();

    private static string[] RainbowRows()
    {
        var rows = new string[Rows];
        for (int r = 0; r < Rows; r++)
        {
            var sb = new System.Text.StringBuilder();
            for (int c = 0; c < Cols; c++)
            {
                double d = Math.Sqrt(Math.Pow((c - 11) / 1.8, 2) + Math.Pow(r - 6.5, 2));
                int band = (int)Math.Floor(d - 2.2);
                sb.Append(r >= 4 && (c < 6 || c > 16) ? (r == 5 || c % 5 != 0 ? 'C' : 'c')
                    : band >= 0 && band < 6 ? "roygbv"[5 - band] : '.');
            }
            rows[r] = sb.ToString();
        }
        return rows;
    }

    private static string[] CheckerRows() =>
        Enumerable.Range(0, Rows).Select(r => new string(Enumerable.Range(0, Cols).Select(c => (r + c) % 2 == 1 ? 'W' : 'r').ToArray())).ToArray();

    public static readonly PixelArt[] All =
    {
        new()
        {
            Id = "firefly", Name = "Svitac",
            Palette = Pal(('.', "#020414"), ('*', "#C8D2FF"), ('o', "#F4F0C8"), ('w', "#B4D2F0"), ('b', "#B4703C"), ('y', "#E6FF3C"), ('g', "#A0F03C"), ('G', "#2EB42E"), ('d', "#1E7A28")),
            Pixels = Fit("..*.....*.........oo...", ".....www.......*..ooo..", "..*.bbyyyg.........oo.*", "......yyg...g......*...", "G.d.G..G.dG..G.d..G.G.d", "GGGGdGGGGGdGGGGGGdGGGGG"),
            Live = new() { ['*'] = "twinkle", ['y'] = "pulse", ['g'] = "pulse" }
        },
        new()
        {
            Id = "sunset", Name = "Zalazak na moru",
            Palette = Pal(('p', "#3C1464"), ('m', "#C8287A"), ('o', "#FF7A1E"), ('S', "#FFD23C"), ('~', "#1E5AA0"), ('=', "#14417A"), ('-', "#0A2850"), ('y', "#FFB43C")),
            Pixels = Fit("ppppppppppppppppppppppp", "mmmmmmmmmSSSSmmmmmmmmmm", "oooooooSSSSSSSSoooooooo", "~~~~~~~~yyyyyyy~~~~~~~~", "========~yy~yy~========", "--------=-y--y-=-------"),
            Live = new() { ['y'] = "shimmer" }
        },
        new()
        {
            Id = "checker", Name = "Šahovnica",
            Palette = Pal(('r', "#FF1428"), ('W', "#FFFFFF")),
            Pixels = CheckerRows()
        },
        new()
        {
            Id = "peaks", Name = "Planine pod mjesecom",
            Palette = Pal(('.', "#04061A"), ('*', "#B4C8FF"), ('o', "#FFF5D2"), ('^', "#E6F0FF"), ('M', "#4A6490"), ('n', "#2E3E66")),
            Pixels = Fit("..*......*....oo....*..", ".....*.......oooo......", "....^.........oo...^...", "...^M^.....^.......MM^.", "..MMMMM...^MM^....MMMMM", "nnMMMnnMMMnnnMMMnnMMnnM"),
            Live = new() { ['*'] = "twinkle" }
        },
        new()
        {
            Id = "cat", Name = "Mačka",
            Palette = Pal(('.', "#1A0A2A"), ('K', "#FF8C1E"), ('e', "#3CFF6E"), ('n', "#FF78A0"), ('w', "#FFFFFF"), ('B', "#3C8CFF"), ('b', "#1E5AC8")),
            Pixels = Fit("........K.....K........", "........KK...KK........", "........KeKKKeK........", "........KKKnKKK.....BB.", ".........KwKwK.....BbBB", "..........KKK.......BB."),
            Live = new() { ['e'] = "blink" }
        },
        new()
        {
            Id = "ocean", Name = "Podmorje",
            Palette = Pal(('~', "#46B4FF"), ('.', "#0A3C8C"), (',', "#062A64"), ('o', "#C8F0FF"), ('F', "#FF8C14"), ('e', "#FFFFFF"), ('w', "#28B450"), ('S', "#D2B464")),
            Pixels = Fit("~~~~~~~~~~~~~~~~~~~~~~~", "....o.......o......o...", "....FFF.F.......o..w...", ",,,FeFFFF,,,,,w,,,,w,w,", ",,,,FFF,F,,,,,w,,w,w,w,", "SSSSSSSSSSSSSSwSSwSSwSS"),
            Live = new() { ['o'] = "twinkle", ['~'] = "shimmer" }
        },
        new()
        {
            Id = "rocket", Name = "Raketa",
            Palette = Pal(('.', "#03030C"), ('*', "#DCDCFF"), ('f', "#FF6414"), ('Y', "#FFDC3C"), ('R', "#D2D7E1"), ('w', "#3CB4FF"), ('r', "#FF2840")),
            Pixels = Fit("....*.........*.....*..", "..*....rR.........*....", "fYYfRRRRwRRRRr.....*...", ".fYfRRRRRRRRRRr......*.", "..*....rR.....*........", "*.........*.........*.."),
            Live = new() { ['*'] = "twinkle", ['f'] = "flicker", ['Y'] = "flicker" }
        },
        new()
        {
            Id = "rainbow", Name = "Duga nad oblacima",
            Palette = Pal(('.', "#3C9CFF"), ('C', "#FFFFFF"), ('c', "#D2E6FF"), ('r', "#FF2828"), ('o', "#FF8C00"), ('y', "#FFE600"), ('g', "#28D23C"), ('b', "#2864FF"), ('v', "#9628FF")),
            Pixels = RainbowRows()
        }
    };

    public static PixelArt Find(string id) => All.FirstOrDefault(a => a.Id == id) ?? All[0];
}
