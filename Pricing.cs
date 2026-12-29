using System.Text.Json;
using System.Text;
using System.Globalization;
namespace Poe2Market;

public record Offer(double Amount,string Unit,string Seller,int ItemLevel=0,DateTimeOffset? Indexed=null,bool Corrupted=false);
public record PriceResult(string Link,string Suggestion,string Detail,string[] Examples)
{
    public int ComparableCount { get; init; }
    public int TotalMatches { get; init; }
    public Offer[] Offers { get; init; } = Array.Empty<Offer>();
}
public record PriceComparison(PriceResult Matched, PriceResult? Reference=null, string? ReferenceLabel=null, string? ReferenceWarning=null);

public static class Pricing
{
    private const string Site="https://www.pathofexile.com";
    private static readonly HttpClient Client=new() {Timeout=TimeSpan.FromSeconds(12)};
    private static long resume;
    static Pricing() => Client.DefaultRequestHeaders.UserAgent.ParseAdd("Poe2Market/1.1");
    public static string FormatAge(DateTimeOffset? indexed)
    {
        if(indexed is not { } time)return "";
        var elapsed=DateTimeOffset.UtcNow-time;
        if(elapsed.TotalMinutes<1)return "<1m";
        if(elapsed.TotalHours<1)return $"{(int)elapsed.TotalMinutes}m";
        if(elapsed.TotalDays<1)return $"{(int)elapsed.TotalHours}h";
        return $"{(int)elapsed.TotalDays}d";
    }
    private static async Task<JsonDocument> Send(string path,string? body,CancellationToken cancel)
    {
        using var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,Site+"/api/trade2/"+path);
        if(body!=null)req.Content=new StringContent(body,Encoding.UTF8,"application/json");
        using var response=await Client.SendAsync(req,cancel).ConfigureAwait(false);
        if((int)response.StatusCode==429)
        {
            var delay=Math.Max(60,response.Headers.RetryAfter?.Delta?.TotalSeconds??60);
            Interlocked.Exchange(ref resume,Environment.TickCount64+(long)(delay*1000));
            throw new InvalidOperationException("Trade rate limit. Wait before requesting another price.");
        }
        if(!response.IsSuccessStatusCode) throw new InvalidOperationException($"Trade HTTP {(int)response.StatusCode}. Check league, base and filters.");
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel).ConfigureAwait(false));
    }
    public static PriceResult Estimate(string link,List<Offer> offers,Market? rates,int totalMatches=0)
    {
        var shown=offers.Select(o=>$"{o.Amount:0.####} {o.Unit}").ToArray();
        var offerList=offers.ToArray();
        int total=Math.Max(totalMatches,offerList.Length);
        bool convert=rates!=null && rates.Divine>0 && rates.Exalted>0 &&
            DateTimeOffset.UtcNow-rates.Updated<TimeSpan.FromMinutes(30);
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
            if(nearby!=null && nearby!=primary)
            {
                reference=await Lookup(league,nearby,rates,cancel).ConfigureAwait(false);
                if(reference.ComparableCount>0)label="Nearby rolls (90% minimum)";
            }
            if(label==null && partialRolls!=primary && partialRolls!=nearby)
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

    public static async Task<PriceResult> Lookup(string league,string payload,Market? rates,CancellationToken cancel)
    {
        var now=Environment.TickCount64;
        long delay=Interlocked.Read(ref resume)-now;
        if(delay>0)
            throw new InvalidOperationException($"Trade rate limit. Try again in {Math.Ceiling(delay/1000.0):0}s.");
        var encoded=Uri.EscapeDataString(league.Trim());
        using var search=await Send("search/poe2/"+encoded,payload,cancel).ConfigureAwait(false);
        var id=Uri.EscapeDataString(search.RootElement.GetProperty("id").GetString()!);
        int totalMatches=search.RootElement.TryGetProperty("total",out var totalProp) && totalProp.TryGetInt32(out int totalValue)?totalValue:0;
        string link=Site+"/trade2/search/poe2/"+encoded+"/"+id;
        var ids=search.RootElement.GetProperty("result").EnumerateArray().Take(10)
            .Select(x=>Uri.EscapeDataString(x.GetString()!)).ToArray();
        var offers=new List<Offer>();
        if(ids.Length>0)
        {
            using var fetch=await Send("fetch/"+string.Join(",",ids)+"?query="+id+"&realm=poe2",null,cancel).ConfigureAwait(false);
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
                if(row.TryGetProperty("item",out var itemObj) && itemObj.ValueKind==JsonValueKind.Object)
                {
                    if(itemObj.TryGetProperty("ilvl",out var lv) && lv.TryGetInt32(out int parsedLevel))itemLevel=parsedLevel;
                    if(itemObj.TryGetProperty("corrupted",out var corr) && corr.ValueKind==JsonValueKind.True)corrupted=true;
                }
                offers.Add(new(a,cur.GetString()??"",seller,itemLevel,indexed,corrupted));
            }
        }
        return Estimate(link,offers,rates?.League==league?rates:null,totalMatches);
    }
}
