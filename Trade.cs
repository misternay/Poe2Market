using System.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace Poe2Market;

public sealed class ModFilter(string id,string line,double min)
{
    public string Id=id, Label=line;
    public double Minimum=min;
    public bool Selected;
    public bool KeepsVariant => Id.StartsWith("enchant.",StringComparison.Ordinal)
        || Id.StartsWith("desecrated.",StringComparison.Ordinal)
        || Id.StartsWith("implicit.",StringComparison.Ordinal) && Minimum==0;
    public bool IsCharmSlot => Id.StartsWith("implicit.",StringComparison.Ordinal)
        && Label.Contains("Charm Slot",StringComparison.OrdinalIgnoreCase);
}

public static class Trade
{
    public const string DefaultStatus = "securable";
    internal static readonly (string Value, string Label)[] StatusOptions =
    [
        (DefaultStatus, "Instant Buyout"),
        ("available", "Instant Buyout and In Person"),
        ("onlineleague", "In Person (Online in League)"),
        ("online", "In Person (Online)"),
        ("any", "Any")
    ];

    private static readonly Lazy<Dictionary<string,string>> Index=new(()=>
    {
        using var stream=typeof(Trade).Assembly.GetManifestResourceStream("stats.json")!;
        return JsonSerializer.Deserialize<Dictionary<string,string>>(stream)!;
    });
    public static List<ModFilter> Match(Request item)
    {
        var result=new List<ModFilter>();
        foreach(string line in item.Mods)
        {
            var tag=Regex.Match(line,@"\s*\((implicit|fractured|crafted|rune|enchant|desecrated)\)$",RegexOptions.IgnoreCase);
            string kind=tag.Success?tag.Groups[1].Value.ToLowerInvariant():"explicit";
            string clean=tag.Success?line[..tag.Index]:line;
            clean=Regex.Replace(clean,@"(?<=\d)\([+]?\d+(?:\.\d+)?-\d+(?:\.\d+)?\)","");
            clean=clean.Replace(" (augmented)","");
            if(clean.Contains('(') || clean.Contains('-')) continue;
            string normalized=Regex.Replace(clean.Trim().ToLowerInvariant(),@"\s+"," ");
            // Standard clipboard text can omit the implicit tag on Heavy Belt base stats.
            if(!tag.Success && item.Base.Equals("Heavy Belt",StringComparison.OrdinalIgnoreCase)
                && (Regex.IsMatch(normalized,@"^\d+% increased stun threshold$")
                    || Regex.IsMatch(normalized,@"^has \d+ charm slots?$")))
                kind="implicit";
            // The copy text pluralizes the implicit, while Trade uses a singular template.
            if(kind=="implicit" && Regex.IsMatch(normalized,@"^has \d+ charm slots$"))
                normalized=normalized[..^1];
            var rolls=Regex.Matches(normalized,@"\+?\d+(?:\.\d+)?");
            // An exact stat template with a literal number is matched by presence.
            bool fixedText=Index.Value.TryGetValue(StatKey(kind,normalized),out var id);
            if(!fixedText && !Index.Value.TryGetValue(
                StatKey(kind,Regex.Replace(normalized,@"\+?\d+(?:\.\d+)?","#")),out id))continue;
            if(result.Any(x=>x.Id==id))continue;
            double minimum=0;
            if(!fixedText && rolls.Count==1 && double.TryParse(rolls[0].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double roll)
                && double.IsFinite(roll))
                minimum=item.Rarity=="Unique"?roll:Math.Floor(roll*.85);
            result.Add(new ModFilter(id!,line,minimum));
        }
        return result;
    }
    private static string StatKey(string kind,string text)=>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(kind+"|"+text))).ToLowerInvariant();

    public static void SelectDefaultMods(Request item,List<ModFilter> mods)
    {
        if(item.Rarity=="Unique")
        {
            foreach(var mod in mods)
                mod.Selected=mod.Id.StartsWith("implicit.",StringComparison.Ordinal) || mod.KeepsVariant || mod.IsCharmSlot || (mod.Minimum>0 && mod.Id.StartsWith("explicit.",StringComparison.Ordinal));
            return;
        }
        if(item.Rarity is not ("Rare" or "Magic"))return;
        foreach(var mod in mods.Where(m=>!m.Id.StartsWith("implicit."))
            .OrderByDescending(m=>m.Label.Contains("Level of")||m.Label.Contains("maximum Life")||m.Label.Contains("Resistance")).Take(3))
            mod.Selected=true;
    }

    public static string Payload(Request item,string league,string baseType,List<ModFilter> mods,string status=DefaultStatus)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:1);
    }

    public static string NearbyRollPayload(Request item,string baseType,List<ModFilter> mods,string status)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:.9);
    }

    public static string PartialRollPayload(Request item,string baseType,List<ModFilter> mods,string status)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:.9,allowOneLower:true);
    }

    private static string BuildPayload(Request item,string baseType,IEnumerable<ModFilter> mods,string status,
        double minimumScale,bool allowOneLower=false)
    {
        var required=new List<object>();
        var thresholds=new List<object>();
        foreach(var mod in mods.Where(m=>m.Selected))
        {
            bool locked=mod.KeepsVariant || mod.IsCharmSlot;
            double minimum=locked?mod.Minimum:Math.Round(mod.Minimum*minimumScale,6);
            var presence=new {id=mod.Id,disabled=false};
            var threshold=new {id=mod.Id,disabled=false,value=new {min=minimum}};
            if(allowOneLower && !locked && minimum>0)
            {
                required.Add(presence);
                thresholds.Add(threshold);
            }
            else if(minimum>0)required.Add(threshold);
            else required.Add(presence);
        }
        var stats=new List<object>{new {type="and",disabled=false,filters=required}};
        if(thresholds.Count>1)
            stats.Add(new {type="count",disabled=false,value=new {min=thresholds.Count-1},filters=thresholds});
        var groups=new Dictionary<string,object>
        {
            ["type_filters"]=new {filters=new {rarity=new {option=item.Rarity.ToLowerInvariant()}}}
        };
        var query=new Dictionary<string,object>
        {
            ["status"]=new {option=StatusOptions.Any(option=>option.Value==status)?status:DefaultStatus},
            ["type"]=baseType.Trim(),
            ["stats"]=stats,
            ["filters"]=groups
        };
        if(item.Rarity=="Unique")
        {
            query["name"]=item.Name;
            groups["misc_filters"]=new {filters=new {corrupted=new {option=item.Corrupted?"true":"false"}}};
        }
        return JsonSerializer.Serialize(new {query,sort=new {price="asc"}});
    }
}
