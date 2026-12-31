using System.Text;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
namespace Poe2Market;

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

    internal static readonly (string Value, string Label)[] CurrencyOptions =
    [
        ("", "Any currency"),
        ("exalted_divine", "Exalted / Divine"),
        ("chaos", "Chaos"),
        ("exalted", "Exalted"),
        ("divine", "Divine")
    ];

    internal static readonly (string Value, string Label)[] ListedOptions =
    [
        ("", "Any age"),
        ("1day", "1 day"),
        ("3days", "3 days"),
        ("1week", "1 week"),
        ("2weeks", "2 weeks")
    ];

    private static readonly Lazy<Dictionary<string,string>> Index=new(()=>
    {
        using var stream=typeof(Trade).Assembly.GetManifestResourceStream("stats.json")!;
        return JsonSerializer.Deserialize<Dictionary<string,string>>(stream)!;
    });

    public static List<PropertyFilter> BuildProperties(Request item)
    {
        var props=new List<PropertyFilter>();
        if(item.ItemLevel>0 && !item.IsCurrencyLike)
            props.Add(new("type_filters","ilvl","Item Level",item.ItemLevel));
        if(item.GemLevel>0 && item.Rarity=="Gem")
            props.Add(new("misc_filters","gem_level","Gem Level",item.GemLevel));
        if(item.TotalDps>0)
        {
            double pdps=Math.Round(Request.AtFullQuality(item.PhysicalDps,item.Quality),1);
            double edps=Math.Round(item.ElementalDps,1);
            double cdps=Math.Round(item.ChaosDamage*item.AttacksPerSecond,1);
            double tdps=Math.Round(pdps+edps+cdps,1);
            if(tdps>0)props.Add(new("equipment_filters","dps","Total DPS (Q20)",tdps,decimals:true));
            if(pdps>0 && pdps<tdps*0.95)props.Add(new("equipment_filters","pdps","Phys DPS (Q20)",pdps,decimals:true));
            if(edps>0 && edps<tdps*0.95)props.Add(new("equipment_filters","edps","Ele DPS",edps,decimals:true));
            if(item.AttacksPerSecond>0)props.Add(new("equipment_filters","aps","Attacks / sec",Math.Round(item.AttacksPerSecond,2),decimals:true));
            if(item.CritChance>0)props.Add(new("equipment_filters","crit","Crit Chance %",Math.Round(item.CritChance,2),decimals:true));
        }
        if(item.Armour>0)props.Add(new("equipment_filters","ar","Armour (Q20)",Math.Floor(Request.AtFullQuality(item.Armour,item.Quality))));
        if(item.Evasion>0)props.Add(new("equipment_filters","ev","Evasion (Q20)",Math.Floor(Request.AtFullQuality(item.Evasion,item.Quality))));
        if(item.EnergyShield>0)props.Add(new("equipment_filters","es","Energy Shield (Q20)",Math.Floor(Request.AtFullQuality(item.EnergyShield,item.Quality))));
        if(item.RunicWard>0)props.Add(new("equipment_filters","ward","Runic Ward (Q20)",Math.Floor(Request.AtFullQuality(item.RunicWard,item.Quality))));
        if(item.BlockChance>0)props.Add(new("equipment_filters","block","Block %",item.BlockChance));
        if(item.Spirit>0)props.Add(new("equipment_filters","spirit","Spirit",item.Spirit));
        return props;
    }

    public static List<ModFilter> Match(Request item,List<string>? skipped=null)
    {
        var result=new List<ModFilter>();
        bool formation=item.Rarity=="Unique" && item.Name=="The Fallen Formation";
        bool implicitBlock=false,modifierBlock=false,unscalableBlock=false;
        char currentAffix='\0';
        int currentTier=0;
        var currentTags=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var (catalystTag,catalystAmount)=item.CatalystQuality;
        bool weapon=item.Mods.Any(l=>l.StartsWith("Attacks per Second:",StringComparison.OrdinalIgnoreCase));
        // Trade sums repeated stats on one item, so Rare and Magic lines sharing an ID are combined.
        bool gear=item.Rarity is "Rare" or "Magic";
        // Text above the item level describes the item. Without that line, only leading numbers mark a modifier.
        bool pastItemLevel=false,hasItemLevel=item.ItemLevel>0;
        var rollValues=new Dictionary<string,double[]>();
        bool HasProperty(string name)=>item.Mods.Any(l=>l.StartsWith(name+":",StringComparison.OrdinalIgnoreCase));

        static bool CatalystMatches(string catTag,HashSet<string> modTags)
        {
            if(catTag.Length==0 || modTags.Count==0)return false;
            if(modTags.Contains(catTag))return true;
            if(catTag.Equals("Elemental",StringComparison.OrdinalIgnoreCase))
                return modTags.Contains("Fire") || modTags.Contains("Cold") || modTags.Contains("Lightning") || modTags.Contains("Elemental");
            if(catTag.Equals("Defence",StringComparison.OrdinalIgnoreCase))
                return modTags.Contains("Defences") || modTags.Contains("Armour") || modTags.Contains("Evasion") || modTags.Contains("Energy Shield");
            if(catTag.Equals("Attribute",StringComparison.OrdinalIgnoreCase))
                return modTags.Contains("Attribute") || modTags.Contains("Attributes");
            return false;
        }

        foreach(string line in item.Mods)
        {
            if(line.StartsWith("{"))
            {
                modifierBlock=line.Contains("Modifier",StringComparison.OrdinalIgnoreCase);
                implicitBlock=line.StartsWith("{ Implicit Modifier",StringComparison.OrdinalIgnoreCase);
                unscalableBlock=line.Contains("Unscalable",StringComparison.OrdinalIgnoreCase);
                currentAffix=line.StartsWith("{ Prefix Modifier",StringComparison.OrdinalIgnoreCase)?'P'
                    :line.StartsWith("{ Suffix Modifier",StringComparison.OrdinalIgnoreCase)?'S':'\0';
                var tm=Regex.Match(line,@"Tier:\s*(\d+)",RegexOptions.IgnoreCase);
                currentTier=tm.Success && int.TryParse(tm.Groups[1].Value,out int t)?t:0;
                currentTags.Clear();
                var tagSplit=Regex.Match(line,@"[—–-]\s*([^}]+)\}$");
                if(tagSplit.Success)
                    foreach(string tName in tagSplit.Groups[1].Value.Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries))
                        currentTags.Add(tName);
                continue;
            }
            if(line.StartsWith("Grants Skill:") || line=="Corrupted" || line.StartsWith('"'))
            {
                modifierBlock=false;
                implicitBlock=false;
                unscalableBlock=false;
                currentAffix='\0';
                currentTier=0;
                currentTags.Clear();
            }
            else if(implicitBlock && line.Contains(':'))implicitBlock=false;

            var tag=Regex.Match(line,@"\s*\((implicit|fractured|crafted|rune|enchant|desecrated)\)$",RegexOptions.IgnoreCase);
            string kind=tag.Success?tag.Groups[1].Value.ToLowerInvariant():"explicit";
            if(!tag.Success && implicitBlock)kind="implicit";

            // Extract roll percentage from advanced tooltip range e.g. 32(25-35)
            int rollPct=-1;
            bool advancedRange=false;
            bool alreadyAboveRange=false;
            var rangeMatch=Regex.Match(line,@"([+-]?\d+(?:\.\d+)?)\(([+-]?\d+(?:\.\d+)?)-([+-]?\d+(?:\.\d+)?)\)");
            if(rangeMatch.Success &&
               double.TryParse(rangeMatch.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double curV) &&
               double.TryParse(rangeMatch.Groups[2].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double loV) &&
               double.TryParse(rangeMatch.Groups[3].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out double hiV))
            {
                advancedRange=true;
                alreadyAboveRange=curV>hiV;
                if(hiV>loV)
                    rollPct=(int)Math.Clamp(Math.Round((curV-loV)/(hiV-loV)*100.0),0,100);
            }

            if(line.StartsWith("Item Level:",StringComparison.OrdinalIgnoreCase))pastItemLevel=true;
            string clean=tag.Success?line[..tag.Index]:line;
            clean=Regex.Replace(clean,@"(?<=\d)\([+-]?\d+(?:\.\d+)?-[+-]?\d+(?:\.\d+)?\)","");
            clean=clean.Replace(" (augmented)","");
            bool track=item.Rarity=="Unique" && (modifierBlock || line.StartsWith("Grants Skill: Level ") ||
                line.StartsWith("+") || line.StartsWith("-") || char.IsDigit(line.FirstOrDefault())) &&
                !(formation && line.Contains("of the total Evasion on your equipped Armour Items") && result.Any(x=>x.Id=="explicit.stat_1004313259")) && kind!="rune" &&
                line.Any(char.IsDigit);
            // Properties, seller notes, reminder text and base-granted skills are not comparable modifiers.
            if(gear)
                track=(modifierBlock || tag.Success || pastItemLevel || !hasItemLevel && (line[0] is '+' or '-' || char.IsDigit(line[0]))) &&
                    kind!="rune" && line[0]!='(' && !Regex.IsMatch(line,@"^[^\d:]+:") && line.Any(char.IsDigit) &&
                    // Localized rune tags have no translation, so an unknown trailing tag is not reported.
                    (item.Language=="en" || tag.Success || !Regex.IsMatch(line,@"\([^()\d]+\)$"));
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
                        result.Add(new ModFilter("pseudo.pseudo_number_of_uses_remaining",$"{uses:0} uses remaining (Tablets)",uses,uses){RollPercent=rollPct});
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
            bool paired=gear && !fixedText && rolls.Count==2 && template.Contains("# to #",StringComparison.Ordinal);
            var values=!fixedText && (rolls.Count==1 || paired)
                ? rolls.Select(r=>double.Parse(r.Value,NumberStyles.Float,CultureInfo.InvariantCulture)).ToArray()
                : Array.Empty<double>();
            var repeated=result.FirstOrDefault(x=>x.Id==id);
            bool combine=gear && repeated!=null && values.Length>0 &&
                rollValues.TryGetValue(id,out var previous) && previous.Length==values.Length;
            if(repeated!=null && !combine)
            {
                if(track || id.StartsWith("explicit.stat_264262054|"))skipped?.Add("Repeated: "+line);
                continue;
            }
            double rollValue=0,minimum=0;
            bool catalystScaled=false;
            if(values.Length>0)
            {
                // Ctrl+Alt+C prints pre-catalyst base rolls (e.g. 44(37-44) at +40% Minion Quality),
                // while PoE2 Trade indexes the effective catalyst-scaled value (61).
                if(catalystAmount>0 && modifierBlock && !unscalableBlock && !alreadyAboveRange &&
                   (advancedRange || currentTags.Count>0) && CatalystMatches(catalystTag,currentTags))
                {
                    for(int i=0;i<values.Length;i++)
                    {
                        double scaled=Math.Floor(values[i]*(1.0+catalystAmount/100.0)+1e-9);
                        if(scaled>values[i]){values[i]=scaled;catalystScaled=true;}
                    }
                }
                if(combine)
                    for(int i=0;i<values.Length;i++)values[i]+=rollValues[id][i];
                rollValues[id]=values;
                // Trade compares "Adds # to #" by the average of both numbers.
                rollValue=values.Average();
                minimum=item.Rarity=="Unique"?rollValue:Math.Floor(rollValue*.85);
            }
            if((track || gear) && !fixedText && rolls.Count>1 && !paired)skipped?.Add("Rolls not compared: "+line);
            string displayLine=Regex.Replace(line,@"(?<=\d)\([+-]?\d+(?:\.\d+)?-[+-]?\d+(?:\.\d+)?\)","");
            if(catalystScaled || combine)
            {
                int next=0;
                displayLine=new Regex(@"\d+(?:\.\d+)?").Replace(displayLine,_=>values[next++].ToString("0.##",CultureInfo.InvariantCulture),values.Length);
            }
            if(combine)
            {
                repeated!.Roll=rollValue;
                repeated.Minimum=minimum;
                repeated.Label=displayLine;
                // Tier and roll quality describe a single modifier.
                repeated.Affix='\0';
                repeated.Tier=0;
                repeated.RollPercent=-1;
                continue;
            }
            string label=id=="explicit.stat_1004313259"
                ? $"Allies gain {rollValue}% of equipped Armour and Evasion" : displayLine;
            result.Add(new ModFilter(id,label,minimum,rollValue)
            {
                Alternatives=candidates[1..],
                Affix=currentAffix,
                Tier=currentTier,
                RollPercent=paired?-1:rollPct
            });
        }

        if(item.Rarity=="Rare" && !item.IsTablet)
            AddPseudoTotals(result);

        return result;
    }

    internal static void AddPseudoTotals(List<ModFilter> mods)
    {
        var nonRune=mods.Where(m=>!m.Id.StartsWith("rune.",StringComparison.Ordinal) && m.Roll>0).ToList();
        var pseudos=new List<ModFilter>();
        // Whole-line match, so minion, ally, enemy and conditional bonuses never count toward the wearer.
        static bool Own(string label,string stat)=>
            Regex.IsMatch(label,@"^\+?\d+(?:\.\d+)?"+stat+@"(?: \((?:implicit|fractured|crafted|enchant|desecrated)\))?$");

        // 1. Total Elemental Resistance
        double eleRes=0;
        var eleSources=new List<ModFilter>();
        foreach(var m in nonRune)
        {
            string l=m.Label.ToLowerInvariant();
            if(Own(l,"% to all elemental resistances"))
            {
                eleRes+=m.Roll*3;
                eleSources.Add(m);
            }
            else if(Own(l,"% to (?:fire|cold|lightning) resistance"))
            {
                eleRes+=m.Roll;
                eleSources.Add(m);
            }
            else if(Own(l,"% to (?:fire and cold|fire and lightning|cold and lightning) resistances"))
            {
                eleRes+=m.Roll*2;
                eleSources.Add(m);
            }
        }
        if(eleSources.Count>=2 && eleRes>0)
        {
            pseudos.Add(new ModFilter("pseudo.pseudo_total_elemental_resistance",$"+{eleRes:0}% total Elemental Resistance",Math.Floor(eleRes*.85),eleRes));
            foreach(var src in eleSources)src.CoveredByPseudo=true;
        }

        // 2. Total Attributes (Strength / Dexterity / Intelligence / All Attributes)
        double attr=0;
        var attrSources=new List<ModFilter>();
        foreach(var m in nonRune)
        {
            string l=m.Label.ToLowerInvariant();
            if(Own(l," to all attributes"))
            {
                attr+=m.Roll*3;
                attrSources.Add(m);
            }
            else if(Own(l," to (?:strength|dexterity|intelligence)(?:(?:,| and|, and) (?:strength|dexterity|intelligence))*"))
            {
                int mult=(l.Contains("strength")?1:0)+(l.Contains("dexterity")?1:0)+(l.Contains("intelligence")?1:0);
                attr+=m.Roll*Math.Max(1,mult);
                attrSources.Add(m);
            }
        }
        if(attrSources.Count>=2 && attr>0)
        {
            pseudos.Add(new ModFilter("pseudo.pseudo_total_attributes",$"+{attr:0} total Attributes",Math.Floor(attr*.85),attr));
            foreach(var src in attrSources)src.CoveredByPseudo=true;
        }

        // 3. Total maximum Life (Life + Strength * 2 in PoE2)
        double flatLife=0,strForLife=0;
        var lifeSources=new List<ModFilter>();
        foreach(var m in nonRune)
        {
            string l=m.Label.ToLowerInvariant();
            if(Own(l," to maximum life"))
            {
                flatLife+=m.Roll;
                lifeSources.Add(m);
            }
            else if(Own(l," to (?:strength(?: and (?:dexterity|intelligence))?|all attributes)"))
            {
                strForLife+=m.Roll;
            }
        }
        if(flatLife>0 && strForLife>0)
        {
            double totalLife=flatLife+strForLife*2;
            pseudos.Add(new ModFilter("pseudo.pseudo_total_life",$"+{totalLife:0} total maximum Life",Math.Floor(totalLife*.85),totalLife));
            foreach(var src in lifeSources)src.CoveredByPseudo=true;
        }

        if(pseudos.Count>0)
            mods.InsertRange(0,pseudos);
    }

    private static string StatKey(string kind,string text)=>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(kind+"|"+text))).ToLowerInvariant();

    public static SearchPreset DefaultPresetFor(Request item,bool exactRareDefault=false)
    {
        if(item.Rarity=="Normal")return SearchPreset.Base;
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
        {
            options.MinSockets=item.AugmentSockets;
            // A gem's level sets its price, so it is always part of the default search.
            foreach(var p in options.Properties){p.Selected=p.Field=="gem_level";p.Minimum=p.Value;}
        }

        if(preset==SearchPreset.Base)
        {
            foreach(var mod in mods)mod.Selected=false;
            if(options!=null)
            {
                options.Corrupted=item.Corrupted?CorruptedOption.Corrupted:CorruptedOption.NotCorrupted;
                options.MatchSockets=item.AugmentSockets>0;
                var ilvl=options.Properties.FirstOrDefault(p=>p.Field=="ilvl");
                if(ilvl!=null && ilvl.Value>=75){ilvl.Selected=true;ilvl.Minimum=ilvl.Value;}
            }
            return;
        }

        if(preset==SearchPreset.Exact)
        {
            foreach(var mod in mods)
            {
                mod.Minimum=mod.Roll;
                mod.Selected=item.Rarity=="Unique"
                    ? IsUniqueDefault(mod)
                    : !IsRune(mod) && (!mod.IsPseudo || mod.IsUsesRemaining);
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
                foreach(var p in options.Properties)
                    if(p.Field is not ("ilvl" or "gem_level"))p.Minimum=p.ScaledMinimum(.85);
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
        if(options!=null)
        {
            options.Corrupted=CorruptedOption.Any;
            options.MatchSockets=false;
            // On rare weapons, enable Total DPS (at 90%) in Quick mode automatically when DPS is meaningful.
            var dps=options.Properties.FirstOrDefault(p=>p.Field=="dps");
            if(dps!=null && dps.Value>=150){dps.Selected=true;dps.Minimum=dps.ScaledMinimum(.90);}
        }
    }

    private static void SelectTopRareMods(List<ModFilter> mods)
    {
        var eligible=mods.Where(m=>!m.Id.StartsWith("implicit.",StringComparison.Ordinal)
            && !m.Id.StartsWith("rune.",StringComparison.Ordinal)
            && !m.CoveredByPseudo);
        foreach(var mod in eligible
            .OrderByDescending(m=>m.IsPseudo || m.Label.Contains("Level of") || m.Label.Contains("maximum Life") || m.Label.Contains("Resistance"))
            .Take(3))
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

        var typeFilters=new Dictionary<string,object>();
        if(item.Rarity is ("Normal" or "Magic" or "Rare" or "Unique"))
            typeFilters["rarity"]=new {option=item.Rarity.ToLowerInvariant()};
        var equipFilters=new Dictionary<string,object>();
        var miscFilters=new Dictionary<string,object>();
        var tradeFilters=new Dictionary<string,object>();

        if(options!=null)
        {
            foreach(var p in options.Properties.Where(p=>p.Selected && p.Minimum>0))
            {
                double val=p.Field=="ilvl" || p.Field=="gem_level"?p.Minimum:Math.Round(p.Minimum*minimumScale,p.Decimals?2:0);
                var target=p.Group switch
                {
                    "type_filters"=>typeFilters,
                    "equipment_filters"=>equipFilters,
                    "misc_filters"=>miscFilters,
                    _=>equipFilters
                };
                target[p.Field]=new {min=val};
            }
            if(options.MatchSockets && options.MinSockets>0)
                equipFilters["total_augment_sockets"]=new {min=options.MinSockets};
            if(options.Corrupted!=CorruptedOption.Any)
                miscFilters["corrupted"]=new {option=options.Corrupted==CorruptedOption.Corrupted?"true":"false"};
            if(!string.IsNullOrEmpty(options.Currency))
                tradeFilters["price"]=new {option=options.Currency};
            if(!string.IsNullOrEmpty(options.ListedWithin))
                tradeFilters["indexed"]=new {option=options.ListedWithin};
        }
        else if(item.Rarity=="Unique")
        {
            int sockets=item.AugmentSockets;
            if(sockets>0)equipFilters["total_augment_sockets"]=new {min=sockets};
            miscFilters["corrupted"]=new {option=item.Corrupted?"true":"false"};
        }

        var groups=new Dictionary<string,object>();
        if(typeFilters.Count>0)groups["type_filters"]=new {filters=typeFilters};
        if(equipFilters.Count>0)groups["equipment_filters"]=new {filters=equipFilters};
        if(miscFilters.Count>0)groups["misc_filters"]=new {filters=miscFilters};
        if(tradeFilters.Count>0)groups["trade_filters"]=new {filters=tradeFilters};

        var query=new Dictionary<string,object>
        {
            ["status"]=new {option=StatusOptions.Any(option=>option.Value==status)?status:DefaultStatus},
            ["type"]=baseType.Trim(),
            ["stats"]=stats,
            ["filters"]=groups
        };
        // An unidentified Unique starts with its base as its name until it is identified or chosen.
        bool named=!item.Unidentified || !item.Name.Equals(item.Base,StringComparison.OrdinalIgnoreCase);
        if(item.Rarity=="Unique" && named && !string.IsNullOrWhiteSpace(item.Name))
            query["name"]=item.Name;
        return JsonSerializer.Serialize(new {query,sort=new {price="asc"}});
    }

    public static string? SimplifyComplexPayload(string payload,out string note)
    {
        note="";
        try
        {
            var root=System.Text.Json.Nodes.JsonNode.Parse(payload)?.AsObject();
            var filters=root?["query"]?["filters"]?.AsObject();
            if(root==null || filters==null)return null;

            // 1. Unauthenticated PoE2 Trade often rejects combining type_filters + misc_filters.corrupted
            //    on broad 1-2 mod Magic/Rare searches ("Query is too complex").
            var misc=filters["misc_filters"]?["filters"]?.AsObject();
            if(misc!=null && misc.ContainsKey("corrupted"))
            {
                misc.Remove("corrupted");
                if(misc.Count==0)filters.Remove("misc_filters");
                note="Corrupted filter omitted (Trade guest limit). Add it again on the Trade page.";
                return root.ToJsonString();
            }

            // 2. Fallback: drop rarity on Magic/Rare searches if still over guest complexity budget.
            var tf=filters["type_filters"]?["filters"]?.AsObject();
            string? rarity=tf?["rarity"]?["option"]?.GetValue<string>();
            if(tf!=null && rarity is ("magic" or "rare"))
            {
                tf.Remove("rarity");
                if(tf.Count==0)filters.Remove("type_filters");
                note="Rarity filter omitted (Trade guest limit). Add it again on the Trade page.";
                return root.ToJsonString();
            }
        }
        catch(Exception){}
        return null;
    }
}
