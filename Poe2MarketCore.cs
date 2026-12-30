using GameHelper;
using System.Numerics;
using System.Text.Json;
using GameHelper.Plugin;
using ImGuiNET;
namespace Poe2Market;

public sealed partial class Poe2MarketCore : PCore<MarketSettings>
{
    private static readonly string VersionLabel=typeof(Poe2MarketCore).Assembly.GetName().Version!.ToString(3);
    private Market? market;
    private IconCache? iconCache;
    private Request? item;
    private string cache="", league="", baseType="", warning="";
    private bool window;
    private MarketSettings preferences=new();
    private bool held,armed,visible,leftMouseHeld,escHeld;
    private long copyReleaseDeadline;
    private nint copyWindow,lastGameWindow;
    private string? savedClipboard;
    private List<ModFilter> mods=new();
    private readonly List<string> skipped=new();
    private List<UniqueCandidate> uniqueCandidates=new();
    private string identifiedNote="";
    private SearchOptions searchOptions=new();
    private SearchPreset? activePreset;
    private static readonly string[] ModifierNames=
        ["None","Ctrl","Shift","Ctrl+Shift","Alt","Ctrl+Alt","Shift+Alt","Ctrl+Shift+Alt"];
    private static readonly int[] Hotkeys=[..Enumerable.Range(0x70,12),..Enumerable.Range(0x41,26),..Enumerable.Range(0x30,10)];
    private static string KeyName(int key)=>key>=0x70?$"F{key-0x70+1}":((char)key).ToString();
    private string HotkeyName=>preferences.Modifiers==0
        ?KeyName(preferences.Hotkey):ModifierNames[preferences.Modifiers]+"+"+KeyName(preferences.Hotkey);
    private string TradeStatusName=>Trade.StatusOptions.First(option=>option.Value==preferences.TradeStatus).Label;
    private string SettingsPath=>Path.Combine(DllDirectory,"config","settings.json");
    private uint sequence,pendingClipboardSeq;
    private long until,readUntil,pendingClipboardUntil,searchStartedAt,lastCacheCheck,nextFocusRestore;
    private DateTime lastCacheWrite;
    private int cacheLoading;
    private readonly object reportLock=new();
    private Vector2 anchor;
    public override void OnEnable(bool isGameOpened)
    {
        cache=Path.GetFullPath(Path.Combine(DllDirectory,"..","LootValue","price_cache.json"));
        iconCache=new IconCache(DllDirectory);
        LoadSettings();
        ResetQuick();
        Trends.EnsureLeague();
        Refresh(force:true);
        Report("ready");
    }

    public override void OnDisable(){ResetQuick();Invalidate();window=false;item=null;mods.Clear();uniqueCandidates.Clear();}

    private Market? EffectiveRates()
    {
        if(market!=null && market.League==league && market.Divine>0)return market;
        return Trends.GetFallbackRates(league);
    }

    private void Report(string state)
    {
        var path=Path.Combine(DllDirectory,"status.json");
        var info=new {version=VersionLabel,time=DateTimeOffset.Now,state,rarity=item?.Rarity,language=item?.Language,
            preset=activePreset?.ToString(),corruptedFilter=searchOptions.Corrupted.ToString(),
            currencyFilter=searchOptions.Currency,listedFilter=searchOptions.ListedWithin,
            skipped=skipped.Count,sockets=item?.AugmentSockets,matched=mods.Count,selected=mods.Count(m=>m.Selected),offers=result?.ComparableCount,
            totalMatches=result?.TotalMatches,corrupted=item?.Corrupted,unique=item?.Rarity=="Unique"?item.Name:null,baseType,league,listingType=preferences.TradeStatus,
            filters=mods.Where(m=>m.Selected).Select(m=>new {id=m.Id,alternatives=m.Alternatives,min=m.UsesMaximum?(double?)null:m.Minimum,max=m.UsesMaximum || m.ExactLevel && m.Minimum>0?m.Minimum:(double?)null}).ToArray(),
            referenceOffers=comparison?.Reference?.ComparableCount};
        _ = Task.Run(()=>
        {
            try
            {
                string json=JsonSerializer.Serialize(info);
                lock(reportLock)File.WriteAllText(path,json);
            }
            catch(IOException){}
            catch(UnauthorizedAccessException){}
        });
    }
    private void Refresh(bool force=false)
    {
        long now=Environment.TickCount64;
        if(!force && market!=null && now-lastCacheCheck<15000)return;
        lastCacheCheck=now;
        if(Interlocked.Exchange(ref cacheLoading,1)!=0)return;
        string cachePath=cache;
        DateTime prevWrite=lastCacheWrite;
        _ = Task.Run(()=>
        {
            try
            {
                if(!File.Exists(cachePath))return;
                var write=File.GetLastWriteTimeUtc(cachePath);
                if(!force && market!=null && write==prevWrite)return;
                var loaded=Market.Read(cachePath);
                lastCacheWrite=write;
                market=loaded;
                if(string.IsNullOrEmpty(league))league=loaded.League;
            }
            catch(Exception){}
            finally{Interlocked.Exchange(ref cacheLoading,0);}
        });
    }
    public override void DrawUI()
    {
        if(pending!=null)PollPrice();
        QuickPrice();
        if(!window)return;
        ImGui.SetNextWindowSize(new Vector2(500,660),ImGuiCond.FirstUseEver);
        PushMarketStyle();
        bool draw=ImGui.Begin("Poe2Market###Poe2MarketPrice",ref window);
        try{if(draw)DrawMarket();}
        finally
        {
            ImGui.End();
            PopMarketStyle();
        }
    }
    private void Import(bool test=false,string? copied=null)
    {
        visible=false;Invalidate();mods.Clear();skipped.Clear();uniqueCandidates.Clear();identifiedNote="";
        searchOptions=new();activePreset=null;
        Report(test?"test requested":"reading clipboard");
        try
        {
            item=Request.Parse(test?"Rarity: Rare\nTest item\nRuby Ring\n--------\nItem Level: 82\n--------\n+135 to maximum Life\n+33 to Strength\n+38% to Fire Resistance\n+34% to Cold Resistance":copied??ImGui.GetClipboardText());
        }
        catch(Exception e){item=null;warning="Cannot read item: "+e.GetType().Name;Report(warning);return;}
        if(item==null || item.Rarity is not ("Rare" or "Unique" or "Magic" or "Normal" or "Currency" or "Gem" or "Divination Card"))
        {
            item=null;warning="Copy a PoE2 item tooltip with Ctrl+C first.";Report("clipboard not recognized");return;
        }
        Refresh();
        Trends.EnsureLeague();
        if(league=="" && market!=null)league=market.League;
        if(league=="" && !string.IsNullOrEmpty(Trends.DetectedLeague))league=Trends.DetectedLeague;
        baseType=item.Base!=""?item.Base:item.Name;

        // Unidentified Unique detection via RenderItem art or single-unique base
        if(item.Rarity=="Unique" && item.Unidentified)
        {
            string? identified=UnidentifiedLookup.TryIdentifyUnique(market,league,baseType,out uniqueCandidates);
            if(!string.IsNullOrEmpty(identified))
            {
                item=item with { Name=identified };
                identifiedNote="Auto-identified Unique";
            }
        }

        searchOptions.Properties=Trade.BuildProperties(item);
        if(item.IsCurrencyLike && item.Rarity!="Gem")
        {
            // Currency/Fragments/Runes/Essences: show instant poe.ninja/LootValue economy price without spending Trade quota automatically.
            filtersDirty=true;
            Trends.Lookup(league,item,baseType);
            Report("economy");
            return;
        }

        try {mods=Trade.Match(item,skipped);}
        catch(Exception e){warning="Stat matching failed: "+e.GetType().Name;Report(warning);return;}
        activePreset=Trade.DefaultPresetFor(item,preferences.ExactRareDefault);
        Trade.ApplyPreset(item,mods,activePreset.Value,searchOptions);
        if(item.Rarity=="Unique" && item.Unidentified && item.Name.Equals(baseType,StringComparison.OrdinalIgnoreCase))
        {
            filtersDirty=false;
            Report("unidentified unique");
            return;
        }
        Check();
    }
    private void DrawMarket()
    {
        PollPrice();
        Pair(league,TradeStatusName,Mint);
        ImGui.Separator();
        if(ImGui.Button("Price clipboard item",new Vector2(-1,0)))Import();
        if(item!=null)
        {
            if(ImGui.SmallButton("Clear item")){CloseQuick(restoreGame:false);Invalidate();item=null;mods.Clear();uniqueCandidates.Clear();}
        }
        else if(ImGui.SmallButton("Try example item"))Import(true);
        if(item==null)
        {
            ColoredWrap(Muted,"Copy an item in PoE2 with Ctrl+C, then choose Price clipboard item.");
            DrawQueryFields();
            if(warning!="")ColoredWrap(Gold,warning);
            return;
        }
        ImGui.Spacing();
        DrawItemBanner();
        DrawUnidentifiedCandidates();
        DrawPriceSummary();
        DrawTrendCard();
        ImGui.Spacing();
        if(!item.IsCurrencyLike || item.Rarity=="Gem")
        {
            DrawPresetBar();
            DrawInteractiveFilters(compact:false);
            ImGui.Spacing();
        }
        DrawGoldDivider();
        DrawTradeActions(compact:false);
        DrawListingsTable(maxHeight:210);
        ImGui.Spacing();
        ImGui.Separator();
        if(ImGui.CollapsingHeader("League & base type"))
            DrawQueryFields();
        if(ImGui.CollapsingHeader("All copied properties"))
            foreach(var line in item.Mods)ColoredWrap(Muted,line);
    }
    private void DrawQueryFields()
    {
        ImGui.TextUnformatted("League");
        ImGui.SetNextItemWidth(-1);
        if(ImGui.InputTextWithHint("##league","League name",ref league,100))Invalidate();
        if(item==null)return;
        ImGui.TextUnformatted("Base type");
        ImGui.SetNextItemWidth(-1);
        if(ImGui.InputTextWithHint("##base","e.g. Ruby Ring",ref baseType,160))Invalidate();
    }
}
