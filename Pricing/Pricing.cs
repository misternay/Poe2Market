using System.Text.Json;
using System.Text;
using System.Globalization;
using System.Text.RegularExpressions;
namespace Poe2Market;

public record Offer(
    double Amount,
    string Unit,
    string Seller,
    int ItemLevel=0,
    DateTimeOffset? Indexed=null,
    bool Corrupted=false,
    string ItemName="",
    string BaseType="",
    string[]? ImplicitMods=null,
    string[]? ExplicitMods=null,
    string[]? ExtraMods=null,
    string IconUrl="");

public record PriceResult(string Link,string Suggestion,string Detail,string[] Examples)
{
    public int ComparableCount { get; init; }
    public int TotalMatches { get; init; }
    public Offer[] Offers { get; init; } = Array.Empty<Offer>();
    // Set when a requested filter was dropped, so the result is broader than what was asked for.
    public string FilterNote { get; init; } = "";
}
public record PriceComparison(PriceResult Matched, PriceResult? Reference=null, string? ReferenceLabel=null, string? ReferenceWarning=null);

public static class Pricing
{
    private const string Site="https://www.pathofexile.com";
    // Replaceable so offline tests can supply responses.
    internal static HttpClient Client { get; set; }=new() {Timeout=TimeSpan.FromSeconds(12)};
    private static readonly TradeRateLimiter SearchLimiter=new((5,10),(15,60),(30,300),(600,21600));
    private static readonly TradeRateLimiter FetchLimiter=new((12,6),(20,10),(60,60));
    static Pricing() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("Poe2Market/1.6");

    public static int RateLimitWaitSeconds() => Math.Max(SearchLimiter.WaitSeconds(),FetchLimiter.WaitSeconds());

    public static string FormatAge(DateTimeOffset? indexed)
    {
        if(indexed is not { } time)return "";
        var elapsed=DateTimeOffset.UtcNow-time;
        if(elapsed.TotalMinutes<1)return "<1m";
        if(elapsed.TotalHours<1)return $"{(int)elapsed.TotalMinutes}m";
        if(elapsed.TotalDays<1)return $"{(int)elapsed.TotalHours}h";
        return $"{(int)elapsed.TotalDays}d";
    }

    private sealed class TradeApiException(int statusCode,int errorCode,string message) : InvalidOperationException(message)
    {
        public int StatusCode { get; } = statusCode;
        public int ErrorCode { get; } = errorCode;
    }

    private static async Task<JsonDocument> Send(string path,string? body,TradeRateLimiter limiter,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if (!limiter.TryReserveRequest(out int wait, out bool serverBlocked))
            throw new InvalidOperationException(serverBlocked
                ? $"Trade rate limit. Try again in {wait}s."
                : $"Pacing Trade requests. Ready in {wait}s.");
        using var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,Site+"/api/trade2/"+path);
        if(body!=null)req.Content=new StringContent(body,Encoding.UTF8,"application/json");
        using var response=await Client.SendAsync(req,cancel).ConfigureAwait(false);
        limiter.UpdateFromHeaders(response.Headers);
        if((int)response.StatusCode==429)
        {
            int retry=(int)Math.Ceiling(Math.Max(60,response.Headers.RetryAfter?.Delta?.TotalSeconds??60));
            limiter.Block(retry);
            throw new InvalidOperationException($"Trade rate limit. Try again in {retry}s.");
        }
        if(!response.IsSuccessStatusCode)
        {
            int status=(int)response.StatusCode;
            int errCode=0;
            string errMsg="";
            try
            {
                byte[] errBytes=await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false);
                using var errDoc=JsonDocument.Parse(errBytes);
                if(errDoc.RootElement.TryGetProperty("error",out var errObj) && errObj.ValueKind==JsonValueKind.Object)
                {
                    if(errObj.TryGetProperty("code",out var cProp) && cProp.TryGetInt32(out int c))errCode=c;
                    if(errObj.TryGetProperty("message",out var mProp) && mProp.ValueKind==JsonValueKind.String)
                        errMsg=(mProp.GetString()??"").Split('\n')[0].Trim();
                }
            }
            catch (JsonException) { }
            string display=errCode==2
                ? "Query too complex for guest Trade API. Try fewer filters, or click Trade to search while logged in."
                : !string.IsNullOrEmpty(errMsg)
                    ? $"Trade HTTP {status}: {errMsg}"
                    : $"Trade HTTP {status}. Check league, base and filters.";
            throw new TradeApiException(status,errCode,display);
        }
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false));
    }

    public static PriceResult Estimate(string link,List<Offer> offers,Market? rates,int totalMatches=0)
    {
        var shown=offers.Select(o=>$"{o.Amount:0.####} {o.Unit}").ToArray();
        var offerList=offers.ToArray();
        int total=Math.Max(totalMatches,offerList.Length);
        bool convert=rates!=null && rates.Divine>0 && rates.Exalted>0 &&
            DateTimeOffset.UtcNow-rates.Updated<TimeSpan.FromHours(2);
        string unit=offers.GroupBy(o=>o.Unit).OrderByDescending(g=>g.Count()).FirstOrDefault()?.Key??"";
        double Factor(string currency)=>currency switch{
            "chaos"=>1,"divine"=>rates?.Divine??0,"exalted"=>rates?.Exalted??0,_=>0};
        convert=convert && Factor(unit)>0 && offers.All(o=>Factor(o.Unit)>0);
        var seen=new HashSet<string>();
        var prices=new List<double>();
        foreach(var o in offers)
        {
            if(!convert && o.Unit!=unit)continue;
            if(o.Seller!="" && !seen.Add(o.Seller))continue;
            prices.Add(convert?o.Amount*Factor(o.Unit)/Factor(unit):o.Amount);
        }
        prices.Sort();
        int n=prices.Count;
        if(n==0)return new(link,"No priced matches","Try Broad (-15%) or fewer mods.",shown) {TotalMatches=total,Offers=offerList};
        if(n<3)return new(link,n==1?$"Only ask   {prices[0]:0.####} {unit}":$"Asks   {prices[0]:0.####} - {prices[1]:0.####} {unit}",
            "Too few comparable offers to recommend a price.",shown) {ComparableCount=n,TotalMatches=total,Offers=offerList};
        double median=(prices[(n-1)/2]+prices[n/2])/2;
        return new(link,$"Suggested   {median:0.####} {unit}",
            $"Median of {n} low asks   |   {prices[0]:0.####} - {prices[^1]:0.####} {unit}"+(n<5?"   |   Thin sample":""),shown) {ComparableCount=n,TotalMatches=total,Offers=offerList};
    }

    public static async Task<PriceComparison> Compare(string league,string primary,string? nearby,string? partialRolls,
        Market? rates,CancellationToken cancel,Action<PriceResult>? onMatched=null)
    {
        var matched=await Lookup(league,primary,rates,cancel).ConfigureAwait(false);
        onMatched?.Invoke(matched);
        if(matched.ComparableCount>=3 || partialRolls==null)return new(matched);

        PriceResult? reference=null;
        string? label=null;
        try
        {
            if(nearby!=null && nearby!=primary && SearchLimiter.WaitSeconds()==0)
            {
                reference=await Lookup(league,nearby,rates,cancel).ConfigureAwait(false);
                if(reference.ComparableCount>0)label="Nearby rolls (90% minimum)";
            }
            if(label==null && partialRolls!=primary && partialRolls!=nearby && SearchLimiter.WaitSeconds()==0)
            {
                reference=await Lookup(league,partialRolls,rates,cancel).ConfigureAwait(false);
                if(reference.ComparableCount>0)label="All mods present, one roll relaxed";
            }
        }
        catch(Exception error) when (!cancel.IsCancellationRequested &&
            error is HttpRequestException or InvalidOperationException or JsonException or OperationCanceledException)
        {
            return new(matched,ReferenceWarning:"Reference price unavailable: "+error.Message);
        }
        return label==null?new(matched):new(matched,reference,label);
    }

    private static string CleanModText(string raw)
    {
        // PoE2 trade API embeds [Keyword|Display Text] markup in mod descriptions.
        string text=Regex.Replace(raw,@"\[[^|\]]+\|([^\]]+)\]","$1");
        text=Regex.Replace(text,@"\[([^\]]+)\]","$1");
        return text.Replace("\r","").Trim();
    }

    private static string[] ReadModArray(JsonElement itemObj,string propName)
    {
        if(!itemObj.TryGetProperty(propName,out var arr) || arr.ValueKind!=JsonValueKind.Array)
            return Array.Empty<string>();
        var lines=new List<string>();
        foreach(var el in arr.EnumerateArray())
        {
            string? text=el.ValueKind==JsonValueKind.String
                ? el.GetString()
                : el.ValueKind==JsonValueKind.Object && el.TryGetProperty("description",out var desc)
                    ? desc.GetString() : null;
            if(string.IsNullOrWhiteSpace(text))continue;
            foreach(string part in CleanModText(text).Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
                if(part.Length>0)lines.Add(part);
        }
        return lines.ToArray();
    }

    public static async Task<PriceResult> Lookup(string league,string payload,Market? rates,CancellationToken cancel)
    {
        var encoded=Uri.EscapeDataString(league.Trim());
        var notes=new List<string>();
        JsonDocument? found=null;
        while(found==null)
        {
            try
            {
                found=await Send("search/poe2/"+encoded,payload,SearchLimiter,cancel).ConfigureAwait(false);
            }
            catch(TradeApiException ex) when (ex.StatusCode==400 && ex.ErrorCode==2)
            {
                // Each pass removes one filter, so this ends once nothing is left to drop.
                string? simpler=Trade.SimplifyComplexPayload(payload,out string note);
                if(simpler==null)throw;
                payload=simpler;
                notes.Add(note);
            }
        }
        JsonDocument search=found;
        using(search)
        {
            var id=Uri.EscapeDataString(search.RootElement.GetProperty("id").GetString()!);
            int totalMatches=search.RootElement.TryGetProperty("total",out var totalProp) && totalProp.TryGetInt32(out int totalValue)?totalValue:0;
            string link=Site+"/trade2/search/poe2/"+encoded+"/"+id;
            var ids=search.RootElement.GetProperty("result").EnumerateArray().Take(10)
                .Select(x=>Uri.EscapeDataString(x.GetString()!)).ToArray();
            var offers=new List<Offer>();
            if(ids.Length>0)
            {
                using var fetch=await Send("fetch/"+string.Join(",",ids)+"?query="+id+"&realm=poe2",null,FetchLimiter,cancel).ConfigureAwait(false);
                foreach(var row in fetch.RootElement.GetProperty("result").EnumerateArray())
                {
                    if(row.ValueKind!=JsonValueKind.Object||!row.TryGetProperty("listing",out var listing)||
                       !listing.TryGetProperty("price",out var price)||price.ValueKind!=JsonValueKind.Object||
                       !price.TryGetProperty("amount",out var amt)||!double.TryParse(amt.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var a)||
                       !double.IsFinite(a)||a<=0||!price.TryGetProperty("currency",out var cur))continue;
                    string seller=listing.TryGetProperty("account",out var acc)&&acc.ValueKind==JsonValueKind.Object &&
                        acc.TryGetProperty("name",out var name)?name.GetString()??"":"";
                    DateTimeOffset? indexed=listing.TryGetProperty("indexed",out var idx) &&
                        DateTimeOffset.TryParse(idx.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind,out var ts)?ts:null;
                    int itemLevel=0;
                    bool corrupted=false;
                    string itemName="",itemBase="",iconUrl="";
                    string[] implicits=Array.Empty<string>(),explicits=Array.Empty<string>(),extras=Array.Empty<string>();
                    if(row.TryGetProperty("item",out var itemObj) && itemObj.ValueKind==JsonValueKind.Object)
                    {
                        if(itemObj.TryGetProperty("ilvl",out var lv) && lv.TryGetInt32(out int parsedLevel))itemLevel=parsedLevel;
                        if(itemObj.TryGetProperty("corrupted",out var corr) && corr.ValueKind==JsonValueKind.True)corrupted=true;
                        if(itemObj.TryGetProperty("name",out var nm) && nm.ValueKind==JsonValueKind.String)itemName=nm.GetString()??"";
                        if(itemObj.TryGetProperty("baseType",out var bt) && bt.ValueKind==JsonValueKind.String)itemBase=bt.GetString()??"";
                        if(itemObj.TryGetProperty("icon",out var ic) && ic.ValueKind==JsonValueKind.String)iconUrl=ic.GetString()??"";
                        implicits=ReadModArray(itemObj,"implicitMods");
                        explicits=ReadModArray(itemObj,"explicitMods");
                        var extraList=new List<string>();
                        foreach(string f in ReadModArray(itemObj,"fracturedMods"))extraList.Add(f+" (fractured)");
                        foreach(string e in ReadModArray(itemObj,"enchantMods"))extraList.Add(e+" (enchant)");
                        foreach(string d in ReadModArray(itemObj,"desecratedMods"))extraList.Add(d+" (desecrated)");
                        foreach(string r in ReadModArray(itemObj,"runeMods"))extraList.Add(r+" (rune)");
                        extras=extraList.ToArray();
                    }
                    offers.Add(new(a,cur.GetString()??"",seller,itemLevel,indexed,corrupted,itemName,itemBase,implicits,explicits,extras,iconUrl));
                }
            }
            var est=Estimate(link,offers,rates?.League==league?rates:null,totalMatches);
            return est with { FilterNote=string.Join("\n",notes) };
        }
    }
}
