using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Market;

public record Quote(string Key,string Name,string Base,double Chaos,bool Unique);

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
