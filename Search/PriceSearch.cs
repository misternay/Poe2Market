namespace Poe2Market;

public sealed partial class Poe2MarketCore
{
    private CancellationTokenSource? cancel;
    private Task<PriceComparison>? pending;
    private sealed class PriceProgress
    {
        public volatile PriceResult? Matched;
    }
    private PriceProgress? pendingProgress;
    private PriceResult? result;
    private PriceComparison? comparison;
    private bool filtersDirty;
    private bool FiltersDirty=>item!=null && pending==null && filtersDirty;
    private void Invalidate()
    {
        cancel?.Cancel();cancel?.Dispose();cancel=null;
        pending=null;pendingProgress=null;result=null;comparison=null;warning="";
        filtersDirty=item!=null;
    }
    private void SelectPresetAndSearch(SearchPreset preset)
    {
        if(item==null)return;
        Trade.ApplyPreset(item,mods,preset,searchOptions);
        activePreset=preset;
        Invalidate();
        Check();
    }

    private void SelectUniqueCandidate(string uniqueName)
    {
        if(item==null)return;
        item=item with { Name=uniqueName };
        identifiedNote="Selected Unique";
        activePreset=SearchPreset.Exact;
        Trade.ApplyPreset(item,mods,SearchPreset.Exact,searchOptions);
        Invalidate();
        Check();
    }

    private void Check()
    {
        if(item==null || pending!=null)return;
        if(string.IsNullOrWhiteSpace(league))
        {
            if(!string.IsNullOrWhiteSpace(Trends.DetectedLeague))league=Trends.DetectedLeague;
            else {warning="Enter your league, then click Search.";Report("missing league");return;}
        }
        if(item.Rarity=="Unique" && item.Unidentified && item.Name.Equals(baseType,StringComparison.OrdinalIgnoreCase) && uniqueCandidates.Count>1)
        {
            warning="Unidentified Unique - pick one of the possible Uniques above.";
            filtersDirty=false;
            return;
        }
        if(string.IsNullOrWhiteSpace(baseType))
        {warning="Base not recognized. Enter the base without affixes, then click Search.";Report("missing base");return;}
        bool anyProp=searchOptions.Properties.Any(p=>p.Selected);
        if(item.Rarity is "Rare" or "Magic" && activePreset!=SearchPreset.Base && !mods.Any(m=>m.Selected) && !anyProp)
        {warning="Select at least one mod or stat (or use Base mode).";Report("no selected mods");return;}
        Invalidate();
        filtersDirty=false;
        searchStartedAt=Environment.TickCount64;
        string region=league.Trim(),payload=Trade.Payload(item,region,baseType,mods,preferences.TradeStatus,searchOptions);
        bool compareNearby=(item.Rarity=="Unique" || activePreset==SearchPreset.Exact) && mods.Any(m=>m.Selected);
        string? nearby=compareNearby?Trade.NearbyRollPayload(item,baseType,mods,preferences.TradeStatus,searchOptions):null;
        string? partialRolls=compareNearby?Trade.PartialRollPayload(item,baseType,mods,preferences.TradeStatus,searchOptions):null;
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        var rates=EffectiveRates();
        var progress = new PriceProgress();
        pendingProgress = progress;
        Report("searching");
        pending = Task.Run(() => Pricing.Compare(region, payload, nearby, partialRolls, rates, token,
            matched => progress.Matched = matched), token);
    }
    private void PollPrice()
    {
        if(item==null)return;
        if (pendingProgress != null) result ??= pendingProgress.Matched;
        if(pending is { IsCompleted:true } t)
        {
            pending=null;
            pendingProgress = null;
            cancel?.Dispose();
            cancel = null;
            if(t.IsCompletedSuccessfully)
            {
                comparison=t.Result;
                result=comparison.Matched;
                Report(result.Suggestion);
            }
            else
            {
                var error=t.Exception?.GetBaseException();
                warning=error?.Message??"Search timed out. Try again.";
                Report(error is InvalidOperationException ? warning : error?.GetType().Name??"timeout");
            }
        }
    }
}
