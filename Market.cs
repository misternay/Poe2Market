using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Market;

public record Quote(string Key,string Name,string Base,double Chaos,bool Unique);
public record Request(string Name,string Base,int Quantity,string Rarity,string[] Mods)
{
    public int AugmentSockets => Mods.FirstOrDefault(l=>l.StartsWith("Sockets:",StringComparison.OrdinalIgnoreCase))
        is string sockets ? Regex.Matches(sockets[8..],@"\bS\b").Count : 0;
    public int ItemLevel => Mods.FirstOrDefault(l=>l.StartsWith("Item Level:",StringComparison.OrdinalIgnoreCase))
        is string level && int.TryParse(level[11..].Trim(),out int n) ? n : 0;
    public bool Corrupted => Mods.Contains("Corrupted",StringComparer.OrdinalIgnoreCase);
    public bool IsTablet => Base.EndsWith(" Tablet",StringComparison.OrdinalIgnoreCase);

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
        var lines=text.Split('\n').Select(s=>s.Trim()).Where(s=>s.Length>0).ToArray();
        int r=Array.FindIndex(lines,l=>l.StartsWith("Rarity: ",StringComparison.OrdinalIgnoreCase));
        if(r<0 || r+1>=lines.Length) return null;
        var rarity=lines[r][8..].Trim();
        var header=lines.Skip(r+1).TakeWhile(l=>l!="--------").ToArray();
        if(header.Length==0) return null;
        int qty=1;
        var stack=Regex.Match(text,@"Stack Size:\s*([\d,]+)");
        if(stack.Success && int.TryParse(stack.Groups[1].Value.Replace(",",""),out int n)) qty=Math.Clamp(n,1,1000000);
        var mods=lines.Skip(r+1+header.Length).Where(l=>l!="--------" && l.Length<300).Take(50).ToArray();
        string basis=header.Length>1?header[1]:"";
        if(rarity is "Magic" or "Normal")
        {
            var itemClass=lines.FirstOrDefault(l=>l.StartsWith("Item Class:",StringComparison.OrdinalIgnoreCase))?[11..].Trim() ?? "";
            var match=ResolveBase(basis.Length>0?basis:header[0],itemClass);
            if(match.Length>0)basis=match;
        }
        return new(header[0],basis,qty,rarity,mods);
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
    public static Market Read(string file)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(file));
        var root=doc.RootElement;
        var market=new Market {League=root.GetProperty("League").GetString()??"Unknown",
            Updated=root.GetProperty("LastFetchUtc").GetDateTimeOffset(),
            Divine=root.GetProperty("ChaosPerDivine").GetDouble(),Exalted=root.GetProperty("ChaosPerExalted").GetDouble()};
        var names=new Dictionary<string,string>();
        foreach(var e in root.GetProperty("PathBasenameToItemName").EnumerateObject())
            if(e.Value.GetString() is string name) names[Key(name)]=name;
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
            market.Quotes[e.Name]=new(e.Name,known?listing.Name:names.GetValueOrDefault(e.Name,e.Name),known?listing.Base:"",price,known);
        }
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
