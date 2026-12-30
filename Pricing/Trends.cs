using System.Globalization;
using System.Text.Json;

namespace Poe2Market;

public sealed record UniqueCandidate(string Name,double Divines,double Chaos,string IconUrl);

public sealed record TrendInfo(
    string Name,
    string BaseType,
    double Divines,
    double Chaos,
    double ChangePercent,
    float[] Points,
    int Listings,
    string IconUrl)
{
    internal string NameKey { get; } = Market.Key(Name);
    internal string BaseKey { get; } = Market.Key(BaseType);
}

public static class Trends
{
    private sealed class Page
    {
        public bool Loading;
        public long NextFetchAt;
        public double ChaosPerDivine;
        public double ExaltedPerDivine;
        public List<TrendInfo> Entries=new();
        public Dictionary<string,List<TrendInfo>> ByName=new(StringComparer.Ordinal);
    }

    private static readonly HttpClient Client=new() {Timeout=TimeSpan.FromSeconds(10)};
    private static readonly object Gate=new();
    private static readonly Dictionary<string,Page> Pages=new(StringComparer.OrdinalIgnoreCase);
    private static string detectedLeague="";
    private static int leagueLoading;
    private static long leagueNextCheck;

    private static readonly string[] CurrencyKinds=["Currency","Fragments","Runes","Essences","SoulCores","Delirium","Breach","Ritual","Abyss","Expedition","UncutGems","LineageSupportGems"];
    private static readonly string[] UniqueKinds=["UniqueAccessories","UniqueArmours","UniqueWeapons","UniqueJewels","UniqueFlasks","UniqueCharms","UniqueTablets"];

    static Trends() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("Poe2Market/1.6");

    public static string DetectedLeague => detectedLeague;

    public static void EnsureLeague()
    {
        long now=Environment.TickCount64;
        if(now<leagueNextCheck || Interlocked.Exchange(ref leagueLoading,1)!=0)return;
        leagueNextCheck=now+1_800_000;
        _ = Task.Run(async ()=>
        {
            try
            {
                using var res=await Client.GetAsync("https://poe.ninja/poe2/api/data/index-state").ConfigureAwait(false);
                if(!res.IsSuccessStatusCode)return;
                using var doc=JsonDocument.Parse(await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                if(doc.RootElement.TryGetProperty("economyLeagues",out var leagues) && leagues.ValueKind==JsonValueKind.Array)
                {
                    foreach(var l in leagues.EnumerateArray())
                    {
                        string? name=l.TryGetProperty("name",out var np)?np.GetString():null;
                        if(!string.IsNullOrWhiteSpace(name) && !name.StartsWith("HC ",StringComparison.OrdinalIgnoreCase) && !name.Equals("Standard",StringComparison.OrdinalIgnoreCase))
                        {
                            detectedLeague=name;
                            return;
                        }
                    }
                    if(leagues.GetArrayLength()>0 && leagues[0].TryGetProperty("name",out var first))
                        detectedLeague=first.GetString()??"";
                }
            }
            catch(Exception){leagueNextCheck=Environment.TickCount64+120_000;}
            finally{Interlocked.Exchange(ref leagueLoading,0);}
        });
    }

    public static Market? GetFallbackRates(string league)
    {
        if(string.IsNullOrWhiteSpace(league))return null;
        var page=TouchPage(league,"Currency");
        lock(Gate)
        {
            if(page.ChaosPerDivine<=0 || page.ExaltedPerDivine<=0)return null;
            return new Market
            {
                League=league,
                Updated=DateTimeOffset.UtcNow,
                Divine=page.ChaosPerDivine,
                Exalted=page.ChaosPerDivine/page.ExaltedPerDivine
            };
        }
    }

    private static string[] CandidateKinds(Request item,string baseType)
    {
        if(item.Rarity=="Unique")
        {
            string ic=item.ItemClass;
            if(ic.Contains("Ring",StringComparison.OrdinalIgnoreCase) || ic.Contains("Amulet",StringComparison.OrdinalIgnoreCase) || ic.Contains("Belt",StringComparison.OrdinalIgnoreCase))
                return ["UniqueAccessories"];
            if(ic.Contains("Jewel",StringComparison.OrdinalIgnoreCase))return ["UniqueJewels"];
            if(ic.Contains("Flask",StringComparison.OrdinalIgnoreCase))return ["UniqueFlasks"];
            if(ic.Contains("Charm",StringComparison.OrdinalIgnoreCase))return ["UniqueCharms"];
            if(item.IsTablet)return ["UniqueTablets"];
            if(ic.Contains("Armour",StringComparison.OrdinalIgnoreCase) || ic.Contains("Helmet",StringComparison.OrdinalIgnoreCase) ||
               ic.Contains("Glove",StringComparison.OrdinalIgnoreCase) || ic.Contains("Boot",StringComparison.OrdinalIgnoreCase) ||
               ic.Contains("Shield",StringComparison.OrdinalIgnoreCase) || ic.Contains("Focus",StringComparison.OrdinalIgnoreCase) ||
               ic.Contains("Quiver",StringComparison.OrdinalIgnoreCase) || ic.Contains("Buckler",StringComparison.OrdinalIgnoreCase))
                return ["UniqueArmours"];
            if(item.AttacksPerSecond>0)return ["UniqueWeapons"];
            return UniqueKinds;
        }
        if(!item.IsCurrencyLike)return Array.Empty<string>();
        string cls=item.ItemClass;
        if(cls.Contains("Gem",StringComparison.OrdinalIgnoreCase) || item.Rarity=="Gem")return ["UncutGems","LineageSupportGems"];
        if(cls.Contains("Rune",StringComparison.OrdinalIgnoreCase))return ["Runes"];
        if(cls.Contains("Soul Core",StringComparison.OrdinalIgnoreCase))return ["SoulCores"];
        if(cls.Contains("Fragment",StringComparison.OrdinalIgnoreCase))return ["Fragments","Breach","Delirium","Ritual","Expedition","Abyss"];
        return CurrencyKinds;
    }

    public static TrendInfo? Lookup(string league,Request item,string baseType)
    {
        if(string.IsNullOrWhiteSpace(league))return null;
        var kinds=CandidateKinds(item,baseType);
        if(kinds.Length==0)return null;

        string nameKey=Market.Key(item.Name);
        string baseKey=Market.Key(baseType);
        TrendInfo? best=null;
        foreach(string kind in kinds)
        {
            var page=TouchPage(league,kind);
            lock(Gate)
            {
                if(page.ByName.TryGetValue(nameKey,out var bucket))
                {
                    foreach(var entry in bucket)
                    {
                        if(item.Rarity=="Unique" && baseKey.Length>0 && entry.BaseKey.Length>0 && entry.BaseKey!=baseKey)continue;
                        if(best==null || entry.Listings>best.Listings)best=entry;
                    }
                }
            }
            if(best!=null)return best;
        }
        return null;
    }

    public static List<TrendInfo> LookupUniquesByBase(string league,string baseType)
    {
        var matches=new List<TrendInfo>();
        if(string.IsNullOrWhiteSpace(league) || string.IsNullOrWhiteSpace(baseType))return matches;
        string baseKey=Market.Key(baseType);
        foreach(string kind in UniqueKinds)
        {
            var page=TouchPage(league,kind);
            lock(Gate)
            {
                foreach(var entry in page.Entries)
                {
                    if(entry.BaseType.Length>0 && Market.Key(entry.BaseType)==baseKey &&
                       !matches.Any(m=>m.Name.Equals(entry.Name,StringComparison.OrdinalIgnoreCase)))
                        matches.Add(entry);
                }
            }
        }
        matches.Sort((a,b)=>b.Divines.CompareTo(a.Divines));
        return matches;
    }

    public static List<UniqueCandidate> GetUniqueCandidates(Market? market,string league,string baseType)
    {
        var list=new List<UniqueCandidate>();
        if(string.IsNullOrWhiteSpace(baseType))return list;
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var t in LookupUniquesByBase(league,baseType))
        {
            if(seen.Add(t.Name))
                list.Add(new UniqueCandidate(t.Name,t.Divines,t.Chaos,t.IconUrl));
        }
        if(market!=null && market.BaseToUniques.TryGetValue(baseType,out var fromMarket))
        {
            foreach(var (name,chaos) in fromMarket)
            {
                if(seen.Add(name))
                {
                    double divs=market.Divine>0?chaos/market.Divine:0;
                    list.Add(new UniqueCandidate(name,divs,chaos,""));
                }
            }
        }
        list.Sort((a,b)=>b.Chaos.CompareTo(a.Chaos));
        return list;
    }

    public static TrendInfo? LookupUniqueByArtBasename(string league,string artBasename)
    {
        if(string.IsNullOrWhiteSpace(league) || string.IsNullOrWhiteSpace(artBasename))return null;
        string clean=Path.GetFileNameWithoutExtension(artBasename);
        foreach(string kind in UniqueKinds)
        {
            var page=TouchPage(league,kind);
            lock(Gate)
            {
                foreach(var entry in page.Entries)
                {
                    if(entry.IconUrl.Length==0)continue;
                    string iconBase=Path.GetFileNameWithoutExtension(entry.IconUrl.Split('?')[0]);
                    if(iconBase.Equals(clean,StringComparison.OrdinalIgnoreCase))
                        return entry;
                }
            }
        }
        return null;
    }

    private static Page TouchPage(string league,string kind)
    {
        string key=league+"\n"+kind;
        long now=Environment.TickCount64;
        Page page;
        bool shouldFetch=false;
        lock(Gate)
        {
            if(!Pages.TryGetValue(key,out page!))
                Pages[key]=page=new Page();
            if(!page.Loading && now>=page.NextFetchAt)
            {
                page.Loading=true;
                shouldFetch=true;
            }
        }
        if(shouldFetch)
            _ = Task.Run(()=>FetchPageAsync(league,kind,key));
        return page;
    }

    private static async Task FetchPageAsync(string league,string kind,string key)
    {
        bool ok=false;
        double chaosPerDiv=0,exPerDiv=0;
        var entries=new List<TrendInfo>();
        try
        {
            string route=kind.StartsWith("Unique",StringComparison.Ordinal)?"stash/current/item":"exchange/current";
            string url=$"https://poe.ninja/poe2/api/economy/{route}/overview?league={Uri.EscapeDataString(league)}&type={Uri.EscapeDataString(kind)}";
            using var res=await Client.GetAsync(url).ConfigureAwait(false);
            if(res.IsSuccessStatusCode)
            {
                using var doc=JsonDocument.Parse(await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false));
                ok=ParseOverview(doc.RootElement,entries,out chaosPerDiv,out exPerDiv);
            }
        }
        catch(Exception){}

        lock(Gate)
        {
            if(!Pages.TryGetValue(key,out var page))return;
            page.Loading=false;
            page.NextFetchAt=Environment.TickCount64+(ok?3_600_000:300_000);
            if(ok)
            {
                var byName=new Dictionary<string,List<TrendInfo>>(StringComparer.Ordinal);
                foreach(var entry in entries)
                {
                    if(!byName.TryGetValue(entry.NameKey,out var bucket))
                        byName[entry.NameKey]=bucket=new();
                    bucket.Add(entry);
                }
                page.Entries=entries;
                page.ByName=byName;
                if(chaosPerDiv>0)page.ChaosPerDivine=chaosPerDiv;
                if(exPerDiv>0)page.ExaltedPerDivine=exPerDiv;
            }
        }
    }

    internal static bool ParseOverview(JsonElement root,List<TrendInfo> entries,out double chaosPerDiv,out double exPerDiv)
    {
        chaosPerDiv=0;exPerDiv=0;
        if(!root.TryGetProperty("lines",out var lines) || lines.ValueKind!=JsonValueKind.Array)return false;
        if(root.TryGetProperty("core",out var core) && core.ValueKind==JsonValueKind.Object &&
           core.TryGetProperty("rates",out var rates) && rates.ValueKind==JsonValueKind.Object)
        {
            if(rates.TryGetProperty("chaos",out var cp) && cp.TryGetDouble(out double c))chaosPerDiv=c;
            if(rates.TryGetProperty("exalted",out var ep) && ep.TryGetDouble(out double e))exPerDiv=e;
        }
        var idToItem=new Dictionary<string,(string Name,string Icon)>(StringComparer.OrdinalIgnoreCase);
        if(root.TryGetProperty("items",out var items) && items.ValueKind==JsonValueKind.Array)
        {
            foreach(var it in items.EnumerateArray())
            {
                if(it.ValueKind!=JsonValueKind.Object)continue;
                string? id=it.TryGetProperty("id",out var ip)?ip.GetString():null;
                string? nm=it.TryGetProperty("name",out var np)?np.GetString():null;
                string img=it.TryGetProperty("image",out var imp)?imp.GetString()??"":"";
                if(!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(nm))
                    idToItem[id]=(nm,img);
            }
        }
        foreach(var line in lines.EnumerateArray())
        {
            if(line.ValueKind!=JsonValueKind.Object)continue;
            if(line.TryGetProperty("corrupted",out var corr) && corr.ValueKind==JsonValueKind.True)continue;
            if(!line.TryGetProperty("primaryValue",out var pv) || !pv.TryGetDouble(out double divines) || !double.IsFinite(divines) || divines<=0)continue;
            string name="",baseType="",icon="";
            if(line.TryGetProperty("id",out var idProp) && idProp.ValueKind==JsonValueKind.String &&
               idToItem.TryGetValue(idProp.GetString()??"",out var mapped))
            {
                name=mapped.Name;
                icon=mapped.Icon;
            }
            else
            {
                name=line.TryGetProperty("name",out var np)?np.GetString()??"":"";
                baseType=line.TryGetProperty("baseType",out var bp)?bp.GetString()??"":"";
                icon=line.TryGetProperty("icon",out var icp)?icp.GetString()??"":"";
            }
            if(string.IsNullOrWhiteSpace(name))continue;
            int listings=line.TryGetProperty("listingCount",out var lc) && lc.TryGetInt32(out int lCount)?lCount:0;
            double change=0;
            var pts=new List<float>();
            foreach(string key in new[]{"sparkline","sparkLine"})
            {
                if(!line.TryGetProperty(key,out var sp) || sp.ValueKind!=JsonValueKind.Object)continue;
                if(sp.TryGetProperty("totalChange",out var tc) && tc.TryGetDouble(out double ch))change=ch;
                if(sp.TryGetProperty("data",out var dp))
                {
                    if(dp.ValueKind==JsonValueKind.Array)
                    {
                        foreach(var p in dp.EnumerateArray())
                            if(p.ValueKind==JsonValueKind.Number && p.TryGetSingle(out float f) && float.IsFinite(f))pts.Add(f);
                    }
                    else if(dp.ValueKind==JsonValueKind.String)
                    {
                        foreach(string tok in (dp.GetString()??"").Split(' ',StringSplitOptions.RemoveEmptyEntries))
                            if(float.TryParse(tok,NumberStyles.Float,CultureInfo.InvariantCulture,out float f) && float.IsFinite(f))pts.Add(f);
                    }
                }
                break;
            }
            double chaos=chaosPerDiv>0?divines*chaosPerDiv:0;
            entries.Add(new TrendInfo(name,baseType,divines,chaos,change,pts.ToArray(),listings,icon));
        }
        return entries.Count>0;
    }
}
