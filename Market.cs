using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Market;

public record Quote(string Key,string Name,string Base,double Chaos,bool Unique);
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

    private static readonly Lazy<HashSet<string>> Bases=new(()=>
    {
        using var reader=new StreamReader(typeof(Request).Assembly.GetManifestResourceStream("bases.txt")!);
        return new HashSet<string>(reader.ReadToEnd().Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries),StringComparer.OrdinalIgnoreCase);
    });
    public static string ResolveBase(string name,string itemClass="")
    {
        var words=Regex.Split(name.Trim(),@"\s+");
        if(words.Length>40)return "";
        // Longest whole-word match keeps multiword bases intact, including names with "of".
        for(int n=words.Length;n>0;n--)
            for(int i=0;i+n<=words.Length;i++)
                if(Bases.Value.TryGetValue(string.Join(" ",words,i,n),out var found)
                    && (!itemClass.Equals("Rings",StringComparison.OrdinalIgnoreCase) || found.EndsWith(" Ring",StringComparison.OrdinalIgnoreCase)))return found;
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

public sealed class Market
{
    public static string Key(string name)=>Regex.Replace(name.ToLowerInvariant(),"[^a-z0-9]","");
    public string League {get;set;}="";
    public DateTimeOffset Updated {get;set;}
    public double Divine {get;set;}
    public double Exalted {get;set;}
    public Dictionary<string,Quote> Quotes {get;}=new();
    public Dictionary<string,string> ArtBasenameToName {get;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,List<(string Name,double Chaos)>> BaseToUniques {get;}=new(StringComparer.OrdinalIgnoreCase);

    public static Market Read(string file)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
        var root=doc.RootElement;
        var market=new Market {League=root.GetProperty("League").GetString()??"Unknown",
            Updated=root.GetProperty("LastFetchUtc").GetDateTimeOffset(),
            Divine=root.GetProperty("ChaosPerDivine").GetDouble(),Exalted=root.GetProperty("ChaosPerExalted").GetDouble()};
        var names=new Dictionary<string,string>();
        foreach(var e in root.GetProperty("PathBasenameToItemName").EnumerateObject())
            if(e.Value.GetString() is string name)
            {
                names[Key(name)]=name;
                market.ArtBasenameToName[e.Name]=name;
            }
        var unique=new Dictionary<string,(string Name,string Base)>();
        foreach(var e in root.GetProperty("UniqueListings").EnumerateObject())
            if(e.Value.GetArrayLength()>0)
            {
                var row=e.Value[0];
                unique[e.Name]=(row.GetProperty("Name").GetString()??e.Name,row.GetProperty("BaseType").GetString()??"");
            }
        foreach(var e in root.GetProperty("FlatPricesChaos").EnumerateObject())
        {
            if(!e.Value.TryGetDouble(out double price)|| !double.IsFinite(price)||price<=0) continue;
            bool known=unique.TryGetValue(e.Name,out var listing);
            string resolvedName=known?listing.Name:names.GetValueOrDefault(e.Name,e.Name);
            string resolvedBase=known?listing.Base:"";
            market.Quotes[e.Name]=new(e.Name,resolvedName,resolvedBase,price,known);
            if(known && resolvedBase!="")
            {
                if(!market.BaseToUniques.TryGetValue(resolvedBase,out var list))
                    market.BaseToUniques[resolvedBase]=list=new();
                if(!list.Any(u=>u.Name.Equals(resolvedName,StringComparison.OrdinalIgnoreCase)))
                    list.Add((resolvedName,price));
            }
        }
        foreach(var list in market.BaseToUniques.Values)
            list.Sort((a,b)=>b.Chaos.CompareTo(a.Chaos));
        return market;
    }
    public IEnumerable<Quote> Search(string input)
    {
        string key=Key(input);
        if(key.Length==0) return Array.Empty<Quote>();
        return Quotes.Values.Where(q=>q.Key.Contains(key)).OrderBy(q=>q.Key==key?0:q.Key.StartsWith(key)?1:2)
            .ThenBy(q=>q.Name.Length).Take(8);
    }
    public string Convert(double chaos)=> $"{chaos:0.####} c  |  "+(Divine>0?$"{chaos/Divine:0.####} div":"-- div")
        +"  |  "+(Exalted>0?$"{chaos/Exalted:0.##} ex":"-- ex");
}
