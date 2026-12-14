namespace Svitac;

/// <summary>Unaprijed pripremljena paleta: osam boja koje se redom prelijevaju.</summary>
public sealed record PaletteDef(string Id, string Name, string Category, string[] Colors);

/// <summary>Ugrađene palete boja (kartica „Palete boja“).</summary>
public static class Palettes
{
    /// <summary>Kategorije redom kako se prikazuju (nazivi na hrvatskom, prevode se s L.T).</summary>
    public static readonly string[] Categories = { L.N("Neon"), L.N("Priroda"), L.N("Vatra i led"), L.N("Igre"), L.N("Pastel"), L.N("Jednobojno"), L.N("Zastave"), L.N("Božić") };

    public static readonly PaletteDef[] All =
    {
        new("cyberpunk", L.N("Cyberpunk"), L.N("Neon"), new[] { "#FF2BD6", "#C22BFF", "#7A2BFF", "#3B4BFF", "#00A8FF", "#00E5FF", "#00FFC8", "#00FF9C" }),
        new("synth", L.N("Sintval"), L.N("Neon"), new[] { "#FF3E9A", "#FF6AD5", "#E070E0", "#C774E8", "#AD8CFF", "#8795E8", "#5F6FD8", "#2D2A6E" }),
        new("tokio", L.N("Neonski grad"), L.N("Neon"), new[] { "#FF0080", "#FF3D4D", "#FF8C00", "#FFD000", "#00F0FF", "#0090FF", "#7B00FF", "#D000FF" }),
        new("laser", L.N("Laser"), L.N("Neon"), new[] { "#00FFE0", "#00D0FF", "#00A3FF", "#4A5CFF", "#A03CFF", "#FF00D4", "#FF7AE8", "#FFFFFF" }),
        new("vaporwave", L.N("Vaporwave"), L.N("Neon"), new[] { "#FF71CE", "#FF9DE6", "#B967FF", "#8A6BFF", "#01CDFE", "#4DF0FF", "#05FFA1", "#FFFB96" }),
        new("neonnoc", L.N("Neonska noć"), L.N("Neon"), new[] { "#0D0221", "#261447", "#541388", "#A100F2", "#F706CF", "#FF2A6D", "#05D9E8", "#D1F7FF" }),
        new("kiselina", L.N("Kiselina"), L.N("Neon"), new[] { "#CCFF00", "#99FF00", "#00FF66", "#00FFCC", "#00CCFF", "#FF00FF", "#FF0099", "#FFEE00" }),
        new("arkada", L.N("Arkada"), L.N("Neon"), new[] { "#FF004D", "#FF7700", "#FFEC27", "#00E436", "#29ADFF", "#83769C", "#FF77A8", "#FFCCAA" }),
        new("suma", L.N("Šuma"), L.N("Priroda"), new[] { "#06371A", "#0B5D2A", "#1F7A3E", "#2E8B57", "#5AAE3F", "#9ACD32", "#C8E86B", "#E0F5A0" }),
        new("ocean", L.N("Ocean"), L.N("Priroda"), new[] { "#011F3F", "#013A6B", "#02569B", "#0277BD", "#1B8FE0", "#2A9DF4", "#6CC4FF", "#A9E4FF" }),
        new("aurora", L.N("Polarna svjetlost"), L.N("Priroda"), new[] { "#00FF87", "#00F0B0", "#00D4FF", "#2F8CFF", "#5B4DFF", "#7B2FF7", "#C43AE0", "#FF3CAC" }),
        new("zalazak", L.N("Zalazak sunca"), L.N("Priroda"), new[] { "#FF2E4D", "#FF5E3A", "#FF7B3A", "#FF9A3C", "#FFBB3C", "#FFD23C", "#D36BD0", "#A23CFF" }),
        new("proljece", L.N("Proljeće"), L.N("Priroda"), new[] { "#FF9ECD", "#FFC2A8", "#FFE39E", "#FFF59E", "#D4F5A0", "#B7F0AD", "#A8E6DC", "#9ED8FF" }),
        new("jesen", L.N("Jesen"), L.N("Priroda"), new[] { "#5C1A00", "#8B2500", "#B33C00", "#D2691E", "#E08A2A", "#F0B13A", "#C9A227", "#7A5C1F" }),
        new("pustinja", L.N("Pustinja"), L.N("Priroda"), new[] { "#5A3214", "#8B5A2B", "#C08040", "#E0A96D", "#F4D19B", "#FBE7C6", "#D97941", "#A84B2A" }),
        new("tropi", L.N("Tropi"), L.N("Priroda"), new[] { "#00A86B", "#00D084", "#7AE582", "#F9F871", "#FFC75F", "#FF9671", "#FF6F91", "#00C9D1" }),
        new("lagune", L.N("Laguna"), L.N("Priroda"), new[] { "#004E64", "#00A5CF", "#25A18E", "#7AE582", "#9FFFCB", "#E0FBFC", "#5BC0EB", "#1B6CA8" }),
        new("vatra", L.N("Vatra"), L.N("Vatra i led"), new[] { "#3A0000", "#7A0000", "#C40000", "#FF1E00", "#FF5200", "#FF8200", "#FFB400", "#FFDC3C" }),
        new("lava", L.N("Lava"), L.N("Vatra i led"), new[] { "#200000", "#4A0000", "#800000", "#B30000", "#E62600", "#FF4500", "#FF7A00", "#FFAE00" }),
        new("led", L.N("Led"), L.N("Vatra i led"), new[] { "#FFFFFF", "#E0F7FF", "#C2EFFF", "#9EE7FF", "#6FD2FF", "#3FB8FF", "#1A88FF", "#0057FF" }),
        new("plazma", L.N("Plazma"), L.N("Vatra i led"), new[] { "#2400FF", "#5A00FF", "#A100FF", "#D000E8", "#FF00C8", "#FF2A8A", "#FF4A40", "#FF6A00" }),
        new("zar", L.N("Žar"), L.N("Vatra i led"), new[] { "#1A0000", "#4D0000", "#990000", "#CC3300", "#FF6600", "#FF9933", "#FFCC66", "#FFF2CC" }),
        new("plavivatra", L.N("Plava vatra"), L.N("Vatra i led"), new[] { "#000033", "#000080", "#0033CC", "#0066FF", "#3399FF", "#66CCFF", "#CCF2FF", "#FFFFFF" }),
        new("ledenjak", L.N("Ledenjak"), L.N("Vatra i led"), new[] { "#0B1D2E", "#123A5A", "#1D5F8A", "#3A8FC0", "#7CC4E8", "#B8E6F7", "#E8F8FF", "#9AD0EC" }),
        new("vatraled", L.N("Vatra i led"), L.N("Vatra i led"), new[] { "#FF2A00", "#FF7A00", "#FFC400", "#FFFFFF", "#9EE7FF", "#3FB8FF", "#0057FF", "#6A00FF" }),
        new("toksicno", L.N("Toksično"), L.N("Igre"), new[] { "#0F6B0F", "#1FA31F", "#39FF14", "#7DFF0A", "#B4FF00", "#5CFF5C", "#00FF9D", "#00C97A" }),
        new("alarm", L.N("Crveni alarm"), L.N("Igre"), new[] { "#FF0000", "#D00000", "#A00000", "#7A0000", "#3A0000", "#7A0000", "#FF4D4D", "#FF9A9A" }),
        new("kraljevski", L.N("Kraljevski"), L.N("Igre"), new[] { "#2A0A4E", "#4A148C", "#6A1B9A", "#7B1FA2", "#9C3FB8", "#BA68C8", "#D39BE0", "#E1BEE7" }),
        new("zlato", L.N("Zlato"), L.N("Igre"), new[] { "#3A2A00", "#6B4E00", "#9A7200", "#B8860B", "#E0A800", "#FFD700", "#FFE766", "#FFF3B0" }),
        new("zombi", L.N("Zombi"), L.N("Igre"), new[] { "#0B1A0B", "#1F3D12", "#3F6B1A", "#6B9A1F", "#A3C92A", "#D8F05A", "#7A1F1F", "#3A0A0A" }),
        new("robot", L.N("Robot"), L.N("Igre"), new[] { "#0A0F14", "#1F2A36", "#3A4F63", "#5F7F99", "#9AB8CC", "#E0F0FF", "#FF3B30", "#FFCC00" }),
        new("hologram", L.N("Hologram"), L.N("Igre"), new[] { "#00FFF0", "#00C8FF", "#7A9CFF", "#C58CFF", "#FF8CF0", "#FFFFFF", "#9CFFF0", "#3AFFD0" }),
        new("pakao", L.N("Pakao"), L.N("Igre"), new[] { "#000000", "#2A0000", "#5C0000", "#9E0000", "#FF1A00", "#FF6A00", "#5C0000", "#000000" }),
        new("grozd", L.N("Ljubičasta borba"), L.N("Igre"), new[] { "#12001F", "#3A0066", "#7A00CC", "#C200FF", "#FF00AA", "#FF3366", "#7A00CC", "#12001F" }),
        new("nocnivid", L.N("Noćni vid"), L.N("Igre"), new[] { "#000A00", "#002200", "#004400", "#007A00", "#00B300", "#33FF33", "#99FF99", "#E6FFE6" }),
        new("stealth", L.N("Prikrivanje"), L.N("Igre"), new[] { "#0A0F0A", "#1C2A1C", "#2F4A2F", "#4F6F3F", "#7A8B4F", "#A3A86B", "#5A6B3A", "#1C2A1C" }),
        new("svemir", L.N("Svemir"), L.N("Igre"), new[] { "#05001A", "#1A0A4A", "#3A1A8A", "#6A3AD0", "#A07AFF", "#FFFFFF", "#FFD27A", "#FF7AA8" }),
        new("led8bit", L.N("Pikseli"), L.N("Igre"), new[] { "#000000", "#1D2B53", "#7E2553", "#008751", "#AB5236", "#5F574F", "#FF004D", "#29ADFF" }),
        new("esport", L.N("Esport"), L.N("Igre"), new[] { "#FF0055", "#FF5500", "#FFCC00", "#00FFCC", "#0099FF", "#6600FF", "#FF00FF", "#FFFFFF" }),
        new("pastel", L.N("Pastelna duga"), L.N("Pastel"), new[] { "#FFB3BA", "#FFCBB0", "#FFDFBA", "#FFFFBA", "#BAFFC9", "#BAF2FF", "#BAC8FF", "#E4BAFF" }),
        new("bombon", L.N("Bombon"), L.N("Pastel"), new[] { "#FF9DE2", "#FFB8EC", "#E0B0FF", "#C4A7FF", "#A8C0FF", "#9AD7FF", "#C8F0FF", "#FFFFFF" }),
        new("lavanda", L.N("Lavanda"), L.N("Pastel"), new[] { "#F4F0FF", "#E6E6FA", "#D4C8F0", "#C3B1E1", "#B0A0E8", "#9F8FEF", "#8D7BF0", "#7B68EE" }),
        new("sladoled", L.N("Sladoled"), L.N("Pastel"), new[] { "#FFF1E6", "#FDE2E4", "#FAD2E1", "#E2ECE9", "#BEE1E6", "#DFE7FD", "#CDDAFD", "#F0EFEB" }),
        new("makaroni", L.N("Makaroni"), L.N("Pastel"), new[] { "#FFADAD", "#FFD6A5", "#FDFFB6", "#CAFFBF", "#9BF6FF", "#A0C4FF", "#BDB2FF", "#FFC6FF" }),
        new("jutro", L.N("Jutarnja magla"), L.N("Pastel"), new[] { "#F8EDEB", "#FAE1DD", "#FCD5CE", "#FEC5BB", "#E8E8E4", "#D8E2DC", "#C9E4DE", "#B8D8E8" }),
        new("mentol", L.N("Mentol"), L.N("Pastel"), new[] { "#E0FFF4", "#B8F5E0", "#90ECD0", "#6EE0C0", "#A8E6CF", "#DCEDC1", "#FFD3B6", "#FFAAA5" }),
        new("plava", L.N("Samo plava"), L.N("Jednobojno"), new[] { "#00052B", "#000F55", "#001A80", "#0026AA", "#0033D5", "#1A53FF", "#668CFF", "#B3C6FF" }),
        new("narancasta", L.N("Samo narančasta"), L.N("Jednobojno"), new[] { "#2B1000", "#552000", "#803000", "#AA4000", "#D55000", "#FF661A", "#FF9966", "#FFCCB3" }),
        new("ruzicasta", L.N("Samo ružičasta"), L.N("Jednobojno"), new[] { "#2B0018", "#550030", "#800048", "#AA0060", "#D50078", "#FF1A94", "#FF66B8", "#FFB3DB" }),
        new("zuta", L.N("Samo žuta"), L.N("Jednobojno"), new[] { "#2B2600", "#554C00", "#807200", "#AA9800", "#D5BE00", "#FFE01A", "#FFEB66", "#FFF5B3" }),
        new("tirkizna", L.N("Samo tirkizna"), L.N("Jednobojno"), new[] { "#002B26", "#00554C", "#008072", "#00AA98", "#00D5BE", "#1AFFE0", "#66FFEB", "#B3FFF5" }),
        new("topla", L.N("Toplo bijela"), L.N("Jednobojno"), new[] { "#FFF4E0", "#FFE8C2", "#FFDBA3", "#FFCF85", "#FFC266", "#FFB547", "#FFA829", "#FF9B0A" }),
        new("hud", L.N("SVITAC cijan"), L.N("Jednobojno"), new[] { "#001F2B", "#004B63", "#006D8C", "#0090B3", "#20AEE0", "#4CC2FF", "#9BE0FF", "#E6F9FF" }),
        new("bijela", L.N("Bijelo i sivo"), L.N("Jednobojno"), new[] { "#FFFFFF", "#ECEFF1", "#CFD8DC", "#B0BEC5", "#90A4AE", "#78909C", "#607D8B", "#455A64" }),
        new("crvenocrno", L.N("Crveno-crno"), L.N("Jednobojno"), new[] { "#FF1744", "#120000", "#FF1744", "#120000", "#FF1744", "#120000", "#FF1744", "#120000" }),
        new("crvena", L.N("Samo crvena"), L.N("Jednobojno"), new[] { "#2B0000", "#550000", "#800000", "#AA0000", "#D50000", "#FF1A1A", "#FF6666", "#FFB3B3" }),
        new("zelena", L.N("Samo zelena"), L.N("Jednobojno"), new[] { "#002B0E", "#00551C", "#00802A", "#00AA38", "#00D546", "#1AFF60", "#66FF99", "#B3FFCC" }),
        new("ljubicasta", L.N("Samo ljubičasta"), L.N("Jednobojno"), new[] { "#1A0033", "#33005F", "#4D008C", "#6600B8", "#8000E6", "#9933FF", "#BB77FF", "#DDBBFF" }),
        new("jantar", L.N("Jantar"), L.N("Jednobojno"), new[] { "#2B1600", "#552C00", "#804200", "#AA5800", "#D56E00", "#FF8C1A", "#FFB366", "#FFD9B3" }),
        new("sahovnica", L.N("Šahovnica"), L.N("Zastave"), new[] { "#FF0000", "#FFFFFF", "#FF0000", "#FFFFFF", "#0033CC", "#FFFFFF", "#0033CC", "#FFFFFF" }),
        new("italija", L.N("Italija"), L.N("Zastave"), new[] { "#009246", "#009246", "#FFFFFF", "#FFFFFF", "#CE2B37", "#CE2B37", "#FFFFFF", "#009246" }),
        new("njemacka", L.N("Njemačka"), L.N("Zastave"), new[] { "#000000", "#000000", "#DD0000", "#DD0000", "#FFCE00", "#FFCE00", "#DD0000", "#000000" }),
        new("francuska", L.N("Francuska"), L.N("Zastave"), new[] { "#0055A4", "#0055A4", "#FFFFFF", "#FFFFFF", "#EF4135", "#EF4135", "#FFFFFF", "#0055A4" }),
        new("bih", L.N("Bosna i Hercegovina"), L.N("Zastave"), new[] { "#002395", "#002395", "#FECB00", "#FFFFFF", "#002395", "#FECB00", "#FFFFFF", "#002395" }),
        new("duga", L.N("Klasična duga"), L.N("Zastave"), new[] { "#FF0000", "#FF7A00", "#FFDD00", "#7DDC00", "#00CC44", "#00B5D8", "#0055FF", "#8A2BE2" }),
        new("bozic", L.N("Klasični Božić"), L.N("Božić"), new[] { "#8E0016", "#D7192E", "#FF5A3C", "#FFC94A", "#FFF1C9", "#7BD36B", "#1E9E4A", "#0B5E2B" }),
        new("stapic", L.N("Slatki štapić"), L.N("Božić"), new[] { "#FF1E3C", "#FFFFFF", "#FF1E3C", "#FFFFFF", "#FF1E3C", "#FFFFFF", "#2EB85C", "#FFFFFF" }),
        new("snjeznanoc", L.N("Snježna noć"), L.N("Božić"), new[] { "#020A24", "#0B2A66", "#1F5FBF", "#5FA8FF", "#A9D6FF", "#E6F4FF", "#FFFFFF", "#C7D3E8" }),
        new("zlatnisjaj", L.N("Zlatni sjaj"), L.N("Božić"), new[] { "#3A2200", "#7A4A00", "#B8860B", "#E6B422", "#FFD75E", "#FFF0B3", "#FFFAF0", "#FFC15E" }),
        new("starelampice", L.N("Stare lampice"), L.N("Božić"), new[] { "#FF2A1A", "#FF8A00", "#FFD000", "#2EE65A", "#1E90FF", "#B04AFF", "#FF4FA0", "#FFF2D0" }),
        new("imela", L.N("Imela"), L.N("Božić"), new[] { "#06301A", "#0E5A2C", "#1E7F3C", "#4FAE4F", "#A6D96A", "#F2F7E6", "#E0102E", "#8E0016" }),
        new("licitar", L.N("Licitar"), L.N("Božić"), new[] { "#B0001E", "#E3172F", "#FFFFFF", "#FFD400", "#2DB34A", "#1E6FD9", "#FFFFFF", "#E3172F" }),
        new("nordijski", L.N("Nordijski Božić"), L.N("Božić"), new[] { "#FFFFFF", "#D9DEE5", "#9AA6B5", "#4E5D6E", "#1F3A2E", "#2F6B4A", "#A3123A", "#E0446A" }),
        new("dosasce", L.N("Došašće"), L.N("Božić"), new[] { "#2A0A4A", "#4B1A7A", "#6E2A9E", "#9A4CC6", "#E07AB8", "#FFB3D0", "#FFD27A", "#FFF2D6" }),
    };

    /// <summary>Boje palete (ugrađene ili vlastite) kao hex; null ako je nema.</summary>
    public static string[] ColorsOf(string id, AppSettings s)
    {
        if (string.IsNullOrEmpty(id)) return null;
        var c = All.FirstOrDefault(p => p.Id == id)?.Colors ?? s?.CustomPalettes?.FirstOrDefault(p => p.Id == id)?.Colors;
        return c is { Length: > 0 } ? c : null;
    }

    /// <summary>Naziv palete za prikaz (preveden); Id ako je nema.</summary>
    public static string NameOf(string id, AppSettings s) =>
        All.FirstOrDefault(p => p.Id == id) is { } d ? L.T(d.Name) : s?.CustomPalettes?.FirstOrDefault(p => p.Id == id)?.Name ?? id;
}
