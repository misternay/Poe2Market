using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Market;

public record Request(string Name,string Base,int Quantity,string Rarity,string[] Mods,string ItemClass="",string Language="en")
{
    public int AugmentSockets => Mods.FirstOrDefault(l=>l.StartsWith("Sockets:",StringComparison.OrdinalIgnoreCase))
        is string sockets ? Regex.Matches(sockets[8..],@"\bS\b").Count : 0;
    public int ItemLevel => ParseIntProperty("Item Level:");
    public int Quality => ParseIntProperty("Quality:");
    public (string Tag,int Amount) CatalystQuality
    {
        get
        {
            foreach(string line in Mods)
            {
                var m=Regex.Match(line,@"^Quality\s*\(([^()]+?)\s+Modifiers\):\s*\+?(\d+)%",RegexOptions.IgnoreCase);
                if(m.Success && int.TryParse(m.Groups[2].Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int q) && q>0)
                    return (m.Groups[1].Value.Trim(),q);
            }
            return ("",0);
        }
    }
    public int GemLevel => ParseIntProperty("Level:");
    public bool Corrupted => Mods.Contains("Corrupted",StringComparer.OrdinalIgnoreCase);
    public bool Unidentified => Mods.Contains("Unidentified",StringComparer.OrdinalIgnoreCase);
    public bool Mirrored => Mods.Contains("Mirrored",StringComparer.OrdinalIgnoreCase);
    public bool Sanctified => Mods.Contains("Sanctified",StringComparer.OrdinalIgnoreCase);
    public bool IsTablet => Base.EndsWith(" Tablet",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Equals("Tablet",StringComparison.OrdinalIgnoreCase);
    public bool IsCurrencyLike => Rarity is "Currency" or "Gem" or "Divination Card"
        || ItemClass.Contains("Currency",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Contains("Fragment",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Contains("Rune",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Contains("Soul Core",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Contains("Gem",StringComparison.OrdinalIgnoreCase)
        || ItemClass.Contains("Omen",StringComparison.OrdinalIgnoreCase);

    public double PhysicalDamage => ParseDamageAverage("Physical Damage:");
    public double ElementalDamage => ParseDamageAverage("Elemental Damage:") + ParseDamageAverage("Fire Damage:")
        + ParseDamageAverage("Cold Damage:") + ParseDamageAverage("Lightning Damage:");
    public double ChaosDamage => ParseDamageAverage("Chaos Damage:");
    public double AttacksPerSecond => ParseDoubleProperty("Attacks per Second:");
    public double CritChance => ParseDoubleProperty("Critical Hit Chance:");
    public int Armour => ParseIntProperty("Armour:");
    public int Evasion => ParseIntProperty("Evasion Rating:");
    public int EnergyShield => ParseIntProperty("Energy Shield:");
    public int RunicWard => ParseIntProperty("Runic Ward:");
    public int BlockChance => ParseIntProperty("Block chance:");
    public int Spirit => ParseIntProperty("Spirit:");

    public double PhysicalDps => PhysicalDamage*AttacksPerSecond;
    public double ElementalDps => ElementalDamage*AttacksPerSecond;
    public double TotalDps => (PhysicalDamage+ElementalDamage+ChaosDamage)*AttacksPerSecond;

    public static double AtFullQuality(double value,int quality)
    {
        if(value<=0 || quality>=20)return value;
        double currentMult=1.0+Math.Max(0,quality)/100.0;
        return value/currentMult*1.20;
    }

    private int ParseIntProperty(string prefix)
    {
        string? line=Mods.FirstOrDefault(l=>l.StartsWith(prefix,StringComparison.OrdinalIgnoreCase));
        if(line==null)return 0;
        var m=Regex.Match(line[prefix.Length..],@"\d+");
        return m.Success && int.TryParse(m.Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out int v)?v:0;
    }

    private double ParseDoubleProperty(string prefix)
    {
        string? line=Mods.FirstOrDefault(l=>l.StartsWith(prefix,StringComparison.OrdinalIgnoreCase));
        if(line==null)return 0;
        var m=Regex.Match(line[prefix.Length..],@"\d+(?:\.\d+)?");
        return m.Success && double.TryParse(m.Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double v)?v:0;
    }

    private double ParseDamageAverage(string prefix)
    {
        string? line=Mods.FirstOrDefault(l=>l.StartsWith(prefix,StringComparison.OrdinalIgnoreCase));
        if(line==null)return 0;
        double sum=0;
        foreach(Match m in Regex.Matches(line[prefix.Length..],@"(\d+(?:\.\d+)?)-(\d+(?:\.\d+)?)"))
        {
            if(double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double lo) &&
               double.TryParse(m.Groups[2].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double hi))
                sum+=(lo+hi)*0.5;
        }
        return sum;
    }

    private static readonly Lazy<(HashSet<string> Names, int MaxWords)> Bases = new(() =>
    {
        using var reader = new StreamReader(typeof(Request).Assembly.GetManifestResourceStream("bases.txt")!);
        var names = reader.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        int maxWords = names.Length == 0 ? 0 : names.Max(name => name.Count(c => c == ' ') + 1);
        return (new HashSet<string>(names, StringComparer.OrdinalIgnoreCase), maxWords);
    });
    public static string ResolveBase(string name,string itemClass="")
    {
        string normalized = Regex.Replace(name.Trim(), @"\s+", " ");
        if (normalized.Length == 0) return "";

        // Bound the search and keep word offsets so candidates can be read without allocating strings.
        Span<int> wordStarts = stackalloc int[40];
        wordStarts[0] = 0;
        int wordCount = 1;
        for (int i = 0; i < normalized.Length; i++)
        {
            if (normalized[i] != ' ') continue;
            if (wordCount == wordStarts.Length) return "";
            wordStarts[wordCount++] = i + 1;
        }

        var (bases, maxWords) = Bases.Value;
        var lookup = bases.GetAlternateLookup<ReadOnlySpan<char>>();
        bool ringsOnly = itemClass.Equals("Rings", StringComparison.OrdinalIgnoreCase);
        // Longest whole-word match keeps multiword bases intact, including names with "of".
        for (int length = Math.Min(wordCount, maxWords); length > 0; length--)
        for (int first = 0; first + length <= wordCount; first++)
        {
            int next = first + length;
            int end = next == wordCount ? normalized.Length : wordStarts[next] - 1;
            var candidate = normalized.AsSpan(wordStarts[first], end - wordStarts[first]);
            if (lookup.TryGetValue(candidate, out var found) &&
                (!ringsOnly || found.EndsWith(" Ring", StringComparison.OrdinalIgnoreCase))) return found;
        }
        return "";
    }
    public static Request? Parse(string text)
    {
        if(string.IsNullOrWhiteSpace(text) || text.Length>32000) return null;
        string normalized=Localization.NormalizeClipboard(text,out string language);
        var lines=normalized.Split('\n').Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        int r=Array.FindIndex(lines,l=>l.StartsWith("Rarity: ",StringComparison.OrdinalIgnoreCase));
        if(r<0 || r+1>=lines.Length) return null;
        var rarity=lines[r][8..].Trim();
        var header=lines.Skip(r+1).TakeWhile(l=>l!="--------").ToArray();
        if(header.Length==0) return null;
        int qty=1;
        var stack=Regex.Match(normalized,@"Stack Size:\s*([\d,]+)");
        if(stack.Success && int.TryParse(stack.Groups[1].Value.Replace(",",""),out int n)) qty=Math.Clamp(n,1,1000000);
        var itemClass=lines.FirstOrDefault(l=>l.StartsWith("Item Class:",StringComparison.OrdinalIgnoreCase))?[11..].Trim() ?? "";
        var mods=lines.Skip(r+1+header.Length).Where(l=>l!="--------" && l.Length<300).Take(60).ToArray();
        string name=header[0];
        string basis=header.Length>1?header[1]:"";
        if(rarity is "Magic" or "Normal")
        {
            var match=ResolveBase(basis.Length>0?basis:name,itemClass);
            if(match.Length>0)basis=match;
        }
        else if(rarity=="Unique" && mods.Contains("Unidentified",StringComparer.OrdinalIgnoreCase) && basis=="")
        {
            basis=name;
        }
        return new(name,basis,qty,rarity,mods,itemClass,language);
    }
}
