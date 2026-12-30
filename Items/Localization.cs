using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Poe2Market;

public static class Localization
{
    private sealed class LangPack
    {
        public Dictionary<string,string> Words { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> Classes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> Items { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> Stats { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Lazy<Dictionary<string,LangPack>> Packs=new(LoadPacks);

    private static Dictionary<string,LangPack> LoadPacks()
    {
        var packs=new Dictionary<string,LangPack>(StringComparer.OrdinalIgnoreCase);
        using var stream=typeof(Localization).Assembly.GetManifestResourceStream("lang-packs.json.gz");
        if(stream==null)return packs;
        using var gz=new GZipStream(stream,CompressionMode.Decompress);
        using var doc=JsonDocument.Parse(gz);
        foreach(var langProp in doc.RootElement.EnumerateObject())
        {
            var pack=new LangPack();
            var obj=langProp.Value;
            if(obj.TryGetProperty("words",out var words) && words.ValueKind==JsonValueKind.Object)
                foreach(var w in words.EnumerateObject())
                    if(w.Value.ValueKind==JsonValueKind.String)
                        pack.Words[w.Name]=w.Value.GetString()??"";
            if(obj.TryGetProperty("classes",out var classes) && classes.ValueKind==JsonValueKind.Object)
                foreach(var c in classes.EnumerateObject())
                    if(c.Value.ValueKind==JsonValueKind.String)
                        pack.Classes[c.Name]=c.Value.GetString()??"";
            if(obj.TryGetProperty("items",out var items) && items.ValueKind==JsonValueKind.Object)
                foreach(var it in items.EnumerateObject())
                    if(it.Value.ValueKind==JsonValueKind.String)
                        pack.Items[it.Name]=it.Value.GetString()??"";
            if(obj.TryGetProperty("stats",out var stats) && stats.ValueKind==JsonValueKind.Object)
                foreach(var st in stats.EnumerateObject())
                    if(st.Value.ValueKind==JsonValueKind.String)
                        pack.Stats[st.Name]=st.Value.GetString()??"";
            packs[langProp.Name]=pack;
        }
        return packs;
    }

    public static bool LooksLikeItemText(string text)
    {
        if(string.IsNullOrWhiteSpace(text) || !text.Contains("--------"))return false;
        if(text.Contains("Rarity: ",StringComparison.OrdinalIgnoreCase))return true;
        foreach(var pack in Packs.Value.Values)
            if(pack.Words.TryGetValue("rarity",out var r) && r.Length>0 &&
               text.Contains(r+": ",StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public static string NormalizeClipboard(string text,out string language)
    {
        language="en";
        if(text.Contains("Rarity: ",StringComparison.OrdinalIgnoreCase))
            return text;

        LangPack? matched=null;
        foreach(var (code,pack) in Packs.Value)
        {
            if(pack.Words.TryGetValue("rarity",out var r) && r.Length>0 &&
               text.Contains(r+": ",StringComparison.OrdinalIgnoreCase))
            {
                language=code;
                matched=pack;
                break;
            }
        }
        if(matched==null)return text;

        string W(string key,string fallback)=>matched.Words.TryGetValue(key,out var v) && v.Length>0?v:fallback;
        var propMap=new (string Key,string English)[]
        {
            ("itemClass","Item Class"),("itemLevel","Item Level"),("gemLevel","Level"),
            ("stackSize","Stack Size"),("sockets","Sockets"),("quality","Quality"),
            ("physicalDamage","Physical Damage"),("elementalDamage","Elemental Damage"),
            ("fireDamage","Fire Damage"),("coldDamage","Cold Damage"),
            ("lightningDamage","Lightning Damage"),("chaosDamage","Chaos Damage"),
            ("critChance","Critical Hit Chance"),("attackSpeed","Attacks per Second"),
            ("reloadTime","Reload Time"),("armour","Armour"),("evasion","Evasion Rating"),
            ("energyShield","Energy Shield"),("ward","Runic Ward"),("block","Block chance"),
            ("spirit","Spirit"),("required","Requires"),("grantsSkill","Grants Skill")
        };
        var rarityMap=new (string Key,string English)[]
        {
            ("normal","Normal"),("magic","Magic"),("rare","Rare"),("unique","Unique"),
            ("currency","Currency"),("gem","Gem")
        };
        var tagMap=new (string Key,string English)[]
        {
            ("implicit","implicit"),("fractured","fractured"),("crafted","crafted"),
            ("desecrated","desecrated"),("enhancement","enchant"),("corruption","enchant")
        };

        string rarityPrefix=W("rarity","Rarity")+":";
        string classPrefix=W("itemClass","Item Class")+":";
        string prefixWord=W("prefix","Prefix Modifier");
        string suffixWord=W("suffix","Suffix Modifier");
        string implicitWord=W("implicit","Implicit Modifier");
        string tierWord=W("tier","Tier");

        var lines=text.Replace("\r","").Split('\n');
        var sb=new StringBuilder(text.Length+128);
        bool inHeader=false;
        foreach(string raw in lines)
        {
            string line=raw.Trim();
            if(line=="--------")
            {
                inHeader=false;
                sb.AppendLine(line);
                continue;
            }
            if(line.Length==0){sb.AppendLine();continue;}

            // Rarity line
            if(line.StartsWith(rarityPrefix,StringComparison.OrdinalIgnoreCase))
            {
                string val=line[rarityPrefix.Length..].Trim();
                foreach(var (k,eng) in rarityMap)
                    if(val.Equals(W(k,""),StringComparison.OrdinalIgnoreCase)){val=eng;break;}
                sb.Append("Rarity: ").AppendLine(val);
                inHeader=true;
                continue;
            }

            // Item Class line
            if(line.StartsWith(classPrefix,StringComparison.OrdinalIgnoreCase))
            {
                string val=line[classPrefix.Length..].Trim();
                if(matched.Classes.TryGetValue(val,out var engClass))val=engClass;
                sb.Append("Item Class: ").AppendLine(val);
                continue;
            }

            // Header name / base translation
            if(inHeader)
            {
                if(matched.Items.TryGetValue(line,out var engItem))sb.AppendLine(engItem);
                else sb.AppendLine(line);
                continue;
            }

            // Advanced modifier header { ... }
            if(line.StartsWith("{"))
            {
                string header=line;
                if(header.Contains(prefixWord,StringComparison.OrdinalIgnoreCase))
                    header=Regex.Replace(header,Regex.Escape(prefixWord),"Prefix Modifier",RegexOptions.IgnoreCase);
                else if(header.Contains(suffixWord,StringComparison.OrdinalIgnoreCase))
                    header=Regex.Replace(header,Regex.Escape(suffixWord),"Suffix Modifier",RegexOptions.IgnoreCase);
                else if(header.Contains(implicitWord,StringComparison.OrdinalIgnoreCase))
                    header=Regex.Replace(header,Regex.Escape(implicitWord),"Implicit Modifier",RegexOptions.IgnoreCase);
                if(tierWord.Length>0 && !tierWord.Equals("Tier",StringComparison.OrdinalIgnoreCase))
                    header=header.Replace(tierWord+":","Tier:",StringComparison.OrdinalIgnoreCase);
                sb.AppendLine(header);
                continue;
            }

            // Standalone status lines
            if(line.Equals(W("corrupted","Corrupted"),StringComparison.OrdinalIgnoreCase)){sb.AppendLine("Corrupted");continue;}
            if(line.Equals(W("unidentified","Unidentified"),StringComparison.OrdinalIgnoreCase)){sb.AppendLine("Unidentified");continue;}
            if(line.Equals(W("mirrored","Mirrored"),StringComparison.OrdinalIgnoreCase)){sb.AppendLine("Mirrored");continue;}
            if(line.Equals(W("sanctified","Sanctified"),StringComparison.OrdinalIgnoreCase)){sb.AppendLine("Sanctified");continue;}

            // Property lines
            bool handledProp=false;
            foreach(var (k,eng) in propMap)
            {
                string loc=W(k,"");
                if(loc.Length>0 && line.StartsWith(loc+":",StringComparison.OrdinalIgnoreCase))
                {
                    sb.Append(eng).Append(':').AppendLine(line[(loc.Length+1)..]);
                    handledProp=true;
                    break;
                }
            }
            if(handledProp)continue;

            // Modifier lines: translate localized tag and stat template back to English preserving rolled numbers & ranges
            string suffixTag="";
            string body=line;
            var parenTag=Regex.Match(body,@"\s*\(([^()]+)\)$");
            if(parenTag.Success)
            {
                string rawTag=parenTag.Groups[1].Value.Trim();
                foreach(var (k,eng) in tagMap)
                {
                    if(rawTag.Equals(W(k,""),StringComparison.OrdinalIgnoreCase) ||
                       rawTag.Equals(eng,StringComparison.OrdinalIgnoreCase))
                    {
                        suffixTag=$" ({eng})";
                        body=body[..parenTag.Index];
                        break;
                    }
                }
            }

            string noRanges=Regex.Replace(body,@"(?<=\d)\([+-]?\d+(?:\.\d+)?-[+-]?\d+(?:\.\d+)?\)","");
            var rollMatches=Regex.Matches(body,@"[+-]?\d+(?:\.\d+)?(?:\([+-]?\d+(?:\.\d+)?-[+-]?\d+(?:\.\d+)?\))?");
            string tplKey=Regex.Replace(noRanges.Trim().ToLowerInvariant(),@"\+?\d+(?:\.\d+)?","#");
            tplKey=Regex.Replace(tplKey,@"\s+"," ");
            if(matched.Stats.TryGetValue(tplKey,out var engTemplate))
            {
                int idx=0;
                string rebuilt=Regex.Replace(engTemplate,"#",_=>idx<rollMatches.Count?rollMatches[idx++].Value:"#");
                sb.Append(rebuilt).AppendLine(suffixTag);
            }
            else
            {
                sb.Append(body).AppendLine(suffixTag);
            }
        }
        return sb.ToString();
    }
}
