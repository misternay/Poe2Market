using System.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace Poe2Market;

public enum SearchPreset
{
    Quick,
    Exact,
    Broad
}

public enum CorruptedOption
{
    Any,
    NotCorrupted,
    Corrupted
}

public sealed class SearchOptions
{
    public CorruptedOption Corrupted = CorruptedOption.Any;
    public bool MatchSockets;
    public int MinSockets;
}

public sealed class ModFilter(string id,string line,double min,double? roll=null)
{
    public string Id=id, Label=line;
    public double Roll=roll ?? min;
    public double Minimum=min;
    public bool Selected;
    public bool UsesMaximum => Id=="explicit.stat_2905515354";
    public bool IsUsesRemaining => Id=="pseudo.pseudo_number_of_uses_remaining";
    public string[] Alternatives=Array.Empty<string>();
    public bool ExactLevel => Id.StartsWith("skill.",StringComparison.Ordinal);
    public string SkillName => Regex.Replace(Label,@"^Grants Skill: Level [\d.]+(?:\([^)]*\))? ","",RegexOptions.IgnoreCase);
    public bool Legacy => Id.StartsWith("explicit.stat_264262054|",StringComparison.Ordinal);
    public bool KeepsVariant => ExactLevel || Legacy || Id=="explicit.stat_1004313259"
        || Id.StartsWith("enchant.",StringComparison.Ordinal)
        || Id.StartsWith("desecrated.",StringComparison.Ordinal)
        || Id.StartsWith("implicit.",StringComparison.Ordinal) && Roll==0;
    public bool IsCharmSlot => Id.StartsWith("implicit.",StringComparison.Ordinal)
        && Label.Contains("Charm Slot",StringComparison.OrdinalIgnoreCase);
    public bool KeepsExactRoll => UsesMaximum || ExactLevel || IsCharmSlot || Legacy || Roll<=0;
    public double ScaledMinimum(double scale) => KeepsExactRoll ? Roll : Math.Floor(Roll*scale);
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
    public static List<ModFilter> Match(Request item,List<string>? skipped=null)
    {
        var result=new List<ModFilter>();
        bool formation=item.Rarity=="Unique" && item.Name=="The Fallen Formation";
        bool implicitBlock=false,modifierBlock=false;
        bool weapon=item.Mods.Any(l=>l.StartsWith("Attacks per Second:",StringComparison.OrdinalIgnoreCase));
        bool HasProperty(string name)=>item.Mods.Any(l=>l.StartsWith(name+":",StringComparison.OrdinalIgnoreCase));
        foreach(string line in item.Mods)
        {
            if(line.StartsWith("{"))
            {
                modifierBlock=line.Contains("Modifier",StringComparison.OrdinalIgnoreCase);
                implicitBlock=line.StartsWith("{ Implicit Modifier",StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if(line.StartsWith("Grants Skill:") || line=="Corrupted" || line.StartsWith('"'))
            {
                modifierBlock=false;
                implicitBlock=false;
            }
            else if(implicitBlock && line.Contains(':'))implicitBlock=false;
            var tag=Regex.Match(line,@"\s*\((implicit|fractured|crafted|rune|enchant|desecrated)\)$",RegexOptions.IgnoreCase);
            string kind=tag.Success?tag.Groups[1].Value.ToLowerInvariant():"explicit";
            if(!tag.Success && implicitBlock)kind="implicit";
            string clean=tag.Success?line[..tag.Index]:line;
            clean=Regex.Replace(clean,@"(?<=\d)\([+]?\d+(?:\.\d+)?-\d+(?:\.\d+)?\)","");
            clean=clean.Replace(" (augmented)","");
            bool track=item.Rarity=="Unique" && (modifierBlock || line.StartsWith("Grants Skill: Level ") ||
                line.StartsWith("+") || line.StartsWith("-") || char.IsDigit(line.FirstOrDefault())) &&
                !(formation && line.Contains("of the total Evasion on your equipped Armour Items") && result.Any(x=>x.Id=="explicit.stat_1004313259")) && kind!="rune" &&
                line.Any(char.IsDigit);
            // Negative rolls need an explicit direction before they can be priced safely.
            if(Regex.IsMatch(clean,@"-\d")){if(track)skipped?.Add(line);continue;}
            string normalized=Regex.Replace(clean.Trim().ToLowerInvariant(),@"\s+"," ");
            if(item.IsTablet)
            {
                var usesMatch=Regex.Match(normalized,@"^(?:uses remaining:\s*(\d+)|(\d+)\s+uses?\s+remaining)$");
                if(usesMatch.Success)
                {
                    string numText=usesMatch.Groups[1].Success?usesMatch.Groups[1].Value:usesMatch.Groups[2].Value;
                    if(double.TryParse(numText,NumberStyles.Float,CultureInfo.InvariantCulture,out double uses) && uses>0
                        && !result.Any(x=>x.Id=="pseudo.pseudo_number_of_uses_remaining"))
                        result.Add(new ModFilter("pseudo.pseudo_number_of_uses_remaining",$"{uses:0} uses remaining (Tablets)",uses,uses));
                    continue;
                }
            }
            if(item.Rarity=="Unique" && normalized.StartsWith("grants skill: level ",StringComparison.Ordinal))kind="skill";
            if(!tag.Success && item.Base.EndsWith(" Belt",StringComparison.OrdinalIgnoreCase)
                && (Regex.IsMatch(normalized,@"^has \d+ charm slots?$") ||
                    item.Base=="Utility Belt" && normalized.EndsWith("% of flask recovery applied instantly")))kind="implicit";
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
            var template=Regex.Replace(normalized,@"\+?\d+(?:\.\d+)?","#");
            if(formation && kind=="explicit")
            {
                // Trade represents the two defence aura lines as one shared roll.
                if(template=="allies in your presence gain #% of the total armour on your equipped armour items")
                    id="explicit.stat_1004313259";
                else if(template=="# to spirit")id="explicit.stat_3981240776";
                else if(template=="#% increased cooldown recovery rate")id="implicit.stat_1004011302";
            }
            // Local and global rolls share the same clipboard text.
            bool local=kind=="explicit" && (template switch
            {
                "# to armour" or "#% increased armour" => HasProperty("Armour"),
                "# to evasion rating" or "#% increased evasion rating" => HasProperty("Evasion Rating"),
                "# to maximum energy shield" => HasProperty("Energy Shield"),
                "#% increased block chance" => HasProperty("Block chance"),
                "# to accuracy rating" or "#% increased attack speed" => weapon,
                _=>false
            });
            if(local && Index.Value.TryGetValue(StatKey(kind,template+" (local)"),out var localId))id=localId;
            else if(kind=="explicit" && template=="# to maximum runic ward" && HasProperty("Runic Ward"))
                id="explicit.stat_774059442";
            else if(id==null && !Index.Value.TryGetValue(StatKey(kind,template),out id))
            {
                if(track)skipped?.Add(line);
                continue;
            }
            string[] candidates=id.Split(';');
            id=candidates[0];
            if(result.Any(x=>x.Id==id))
            {
                if(track || id.StartsWith("explicit.stat_264262054|"))skipped?.Add("Repeated: "+line);
                continue;
            }
            double rollValue=0,minimum=0;
            if(!fixedText && rolls.Count==1 && double.TryParse(rolls[0].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double roll)
                && double.IsFinite(roll))
            {
                rollValue=roll;
                minimum=item.Rarity=="Unique"?roll:Math.Floor(roll*.85);
            }
            if(track && !fixedText && rolls.Count>1)skipped?.Add("Rolls not compared: "+line);
            string label=id=="explicit.stat_1004313259"
                ? $"Allies gain {rollValue}% of equipped Armour and Evasion" : line;
            result.Add(new ModFilter(id,label,minimum,rollValue){Alternatives=candidates[1..]});
        }
        return result;
    }
    private static string StatKey(string kind,string text)=>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(kind+"|"+text))).ToLowerInvariant();

    public static SearchPreset DefaultPresetFor(Request item,bool exactRareDefault=false)
    {
        if(item.Rarity=="Unique" || item.IsTablet || exactRareDefault && item.Rarity is ("Rare" or "Magic"))
            return SearchPreset.Exact;
        return SearchPreset.Quick;
    }

    public static void ApplyPreset(Request item,List<ModFilter> mods,SearchPreset preset,SearchOptions? options=null)
    {
        bool IsRune(ModFilter mod)=>mod.Id.StartsWith("rune.",StringComparison.Ordinal);
        bool IsUniqueDefault(ModFilter mod)=>mod.UsesMaximum || mod.Id.StartsWith("implicit.",StringComparison.Ordinal)
            || mod.KeepsVariant || mod.IsCharmSlot || (mod.Roll>0 && mod.Id.StartsWith("explicit.",StringComparison.Ordinal));
        if(options!=null)
            options.MinSockets=item.AugmentSockets;

        if(preset==SearchPreset.Exact)
        {
            foreach(var mod in mods)
            {
                mod.Minimum=mod.Roll;
                mod.Selected=item.Rarity=="Unique"?IsUniqueDefault(mod):!IsRune(mod);
            }
            if(options!=null)
            {
                options.Corrupted=item.Corrupted?CorruptedOption.Corrupted:CorruptedOption.NotCorrupted;
                options.MatchSockets=item.AugmentSockets>0;
            }
            return;
        }

        if(preset==SearchPreset.Broad)
        {
            bool anySelected=mods.Any(m=>m.Selected);
            foreach(var mod in mods)
            {
                mod.Minimum=mod.ScaledMinimum(.85);
                if(!anySelected)
                    mod.Selected=item.Rarity=="Unique"?IsUniqueDefault(mod):item.IsTablet && !IsRune(mod);
            }
            if(!anySelected && item.Rarity is ("Rare" or "Magic") && !item.IsTablet)
                SelectTopRareMods(mods);
            if(options!=null)
            {
                options.Corrupted=item.Rarity=="Unique"
                    ?(item.Corrupted?CorruptedOption.Corrupted:CorruptedOption.NotCorrupted)
                    :CorruptedOption.Any;
                options.MatchSockets=item.Rarity=="Unique" && item.AugmentSockets>0;
            }
            return;
        }

        // Quick preset
        if(item.Rarity=="Unique")
        {
            foreach(var mod in mods)
            {
                mod.Minimum=mod.Roll;
                mod.Selected=IsUniqueDefault(mod);
            }
            if(options!=null)
            {
                options.Corrupted=item.Corrupted?CorruptedOption.Corrupted:CorruptedOption.NotCorrupted;
                options.MatchSockets=item.AugmentSockets>0;
            }
            return;
        }
        foreach(var mod in mods)
        {
            mod.Selected=false;
            mod.Minimum=mod.IsUsesRemaining?mod.Roll:mod.ScaledMinimum(.85);
        }
        if(item.Rarity is not ("Rare" or "Magic"))
        {
            if(options!=null){options.Corrupted=CorruptedOption.Any;options.MatchSockets=false;}
            return;
        }
        if(item.IsTablet)
        {
            foreach(var mod in mods.Where(m=>!IsRune(m)))mod.Selected=true;
            if(options!=null){options.Corrupted=CorruptedOption.Any;options.MatchSockets=false;}
            return;
        }
        SelectTopRareMods(mods);
        if(options!=null){options.Corrupted=CorruptedOption.Any;options.MatchSockets=false;}
    }

    private static void SelectTopRareMods(List<ModFilter> mods)
    {
        foreach(var mod in mods.Where(m=>!m.Id.StartsWith("implicit.",StringComparison.Ordinal) && !m.Id.StartsWith("rune.",StringComparison.Ordinal))
            .OrderByDescending(m=>m.Label.Contains("Level of")||m.Label.Contains("maximum Life")||m.Label.Contains("Resistance")).Take(3))
            mod.Selected=true;
    }

    public static void SelectDefaultMods(Request item,List<ModFilter> mods)
    {
        ApplyPreset(item,mods,DefaultPresetFor(item));
    }

    public static string Payload(Request item,string league,string baseType,List<ModFilter> mods,string status=DefaultStatus,SearchOptions? options=null)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:1,options:options);
    }

    public static string NearbyRollPayload(Request item,string baseType,List<ModFilter> mods,string status,SearchOptions? options=null)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:.9,options:options);
    }

    public static string PartialRollPayload(Request item,string baseType,List<ModFilter> mods,string status,SearchOptions? options=null)
    {
        return BuildPayload(item,baseType,mods,status,minimumScale:.9,allowOneLower:true,options:options);
    }

    private static string BuildPayload(Request item,string baseType,IEnumerable<ModFilter> mods,string status,
        double minimumScale,bool allowOneLower=false,SearchOptions? options=null)
    {
        var required=new List<object>();
        var thresholds=new List<object>();
        var alternatives=new List<object>();
        foreach(var mod in mods.Where(m=>m.Selected))
        {
            bool locked=mod.KeepsVariant || mod.IsCharmSlot ||
                (item.Name=="The Fallen Formation" && mod.Id=="explicit.stat_3981240776");
            if(mod.Alternatives.Length>0)
            {
                // Same text, multiple Trade ids. Require any one with the same roll bound.
                var bound=locked?mod.Minimum:Math.Round(mod.Minimum*minimumScale,6);
                var choices=mod.Alternatives.Prepend(mod.Id).Select(id=>bound>0
                    ? (object)new {id,disabled=false,value=new {min=bound}}
                    : new {id,disabled=false}).ToArray();
                alternatives.Add(new {type="count",disabled=false,value=new {min=1},filters=choices});
                continue;
            }
            if(mod.ExactLevel && mod.Minimum>0)
            {
                required.Add(new {id=mod.Id,disabled=false,value=new {min=mod.Minimum,max=mod.Minimum}});
                continue;
            }
            double minimum=locked?mod.Minimum:Math.Round(mod.Minimum*minimumScale,6);
            var presence=new {id=mod.Id,disabled=false};
            // Lower damage taken is better. Zero is a perfect roll, even for reference searches.
            if(mod.UsesMaximum)
            {
                required.Add(new {id=mod.Id,disabled=false,value=new {max=mod.Minimum}});
                continue;
            }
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
        stats.AddRange(alternatives);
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
        if(item.Rarity=="Unique") query["name"]=item.Name;
        if(options!=null)
        {
            if(options.MatchSockets && options.MinSockets>0)
                groups["equipment_filters"]=new {filters=new {total_augment_sockets=new {min=options.MinSockets}}};
            if(options.Corrupted!=CorruptedOption.Any)
                groups["misc_filters"]=new {filters=new {corrupted=new {option=options.Corrupted==CorruptedOption.Corrupted?"true":"false"}}};
        }
        else if(item.Rarity=="Unique")
        {
            int sockets=item.AugmentSockets;
            if(sockets>0)
                groups["equipment_filters"]=new {filters=new {total_augment_sockets=new {min=sockets}}};
            groups["misc_filters"]=new {filters=new {corrupted=new {option=item.Corrupted?"true":"false"}}};
        }
        return JsonSerializer.Serialize(new {query,sort=new {price="asc"}});
    }
}
