using GameHelper;
using System.Runtime.InteropServices;
using System.Numerics;
using System.Text.Json;
using GameHelper.Plugin;
using ImGuiNET;
namespace Poe2Market;

public sealed class MarketSettings : IPSettings
{
    public bool QuickOverlay { get; set; } = true;
    public int Hotkey { get; set; } = 0x43;
    public int Modifiers { get; set; } = 1;
    public string TradeStatus { get; set; } = Trade.DefaultStatus;
    public bool ExactRareDefault { get; set; }
}

public sealed partial class Poe2MarketCore : PCore<MarketSettings>
{
    private static readonly string VersionLabel=typeof(Poe2MarketCore).Assembly.GetName().Version!.ToString(3);
    private Market? market;
    private Request? item;
    private string cache="", league="", baseType="", warning="";
    private bool window;
    private MarketSettings preferences=new();
    private bool held,armed,visible,leftMouseHeld,escHeld;
    private long copyReleaseDeadline;
    private nint copyWindow,lastGameWindow;
    private List<ModFilter> mods=new();
    private readonly List<string> skipped=new();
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
    private long until,readUntil,pendingClipboardUntil,searchStartedAt,lastCacheCheck;
    private DateTime lastCacheWrite;
    private int cacheLoading;
    private readonly object reportLock=new();
    private Vector2 anchor;
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window,out uint processId);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hwnd);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count,[In] Input[] input,int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputData Data;
    }
    [StructLayout(LayoutKind.Explicit)]
    private struct InputData
    {
        [FieldOffset(0)] public KeyboardInput Keyboard;
        // The union must be large enough for MOUSEINPUT even for keyboard events.
        [FieldOffset(0)] public MouseInput Mouse;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key, Scan;
        public uint Flags, Time;
        public nuint ExtraInfo;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int X, Y;
        public uint MouseData, Flags, Time;
        public nuint ExtraInfo;
    }

    private static bool Down(int key)=>GetAsyncKeyState(key)<0;
    private static int CurrentModifiers()=>(Down(0x11)?1:0)|(Down(0x10)?2:0)|(Down(0x12)?4:0);
    private static bool WindowsKeyDown()=>Down(0x5B)||Down(0x5C);
    private bool IsNativeCopy=>preferences.Hotkey==0x43 && preferences.Modifiers==1;
    private bool HotkeyDown()=>!WindowsKeyDown() && Down(preferences.Hotkey) && CurrentModifiers()==preferences.Modifiers;
    private bool OverlayFocused()
    {
        GetWindowThreadProcessId(GetForegroundWindow(),out uint owner);
        return owner==Environment.ProcessId;
    }
    private static bool CopyItem()
    {
        static Input Key(ushort key,uint flags=0)=>new()
        {
            Type=1,
            Data=new InputData {Keyboard=new KeyboardInput {Key=key,Flags=flags}}
        };
        Input[] keys=[Key(0x11),Key(0x43),Key(0x43,2),Key(0x11,2)];
        return SendInput((uint)keys.Length,keys,Marshal.SizeOf<Input>())==keys.Length;
    }
    private void CloseQuick(bool restoreGame)
    {
        visible=false;
        quickInteracted=false;
        quickPositioned=false;
        quickHasRect=false;
        quickHovered=false;
        quickComboOpen=false;
        if(restoreGame && OverlayFocused() && lastGameWindow!=0)
            SetForegroundWindow(lastGameWindow);
    }
    private void ResetQuick()
    {
        visible=armed=false;
        quickInteracted=quickPositioned=quickHasRect=quickHovered=quickComboOpen=false;
        held=HotkeyDown();
        copyReleaseDeadline=0;
        pendingClipboardSeq=0;
        leftMouseHeld=Down(0x01);
        escHeld=Down(0x1B);
        sequence=GetClipboardSequenceNumber();
    }
    private void QuickPrice()
    {
        if(!preferences.QuickOverlay)return;
        bool gameFocus=Core.Process.Foreground;
        if(gameFocus)lastGameWindow=GetForegroundWindow();
        bool keepOpen=gameFocus || (visible && OverlayFocused());
        if(!keepOpen){ResetQuick();return;}

        bool leftMouseDown=Down(0x01);
        bool leftClicked=leftMouseDown && !leftMouseHeld;
        leftMouseHeld=leftMouseDown;
        bool escDown=Down(0x1B);
        bool escPressed=escDown && !escHeld;
        escHeld=escDown;

        long now=Environment.TickCount64;
        uint current=GetClipboardSequenceNumber();
        bool pressed=gameFocus && HotkeyDown();
        if(pressed && !held)
        {
            anchor=ImGui.GetMousePos();
            if(IsNativeCopy)
            {
                armed=true;
                readUntil=now+1200;
            }
            else
            {
                armed=false;
                copyWindow=GetForegroundWindow();
                copyReleaseDeadline=now+2500;
            }
        }
        held=pressed;
        if(copyReleaseDeadline!=0)
        {
            if(now>copyReleaseDeadline || escPressed || leftClicked)
                copyReleaseDeadline=0;
            else if(!Down(preferences.Hotkey) && CurrentModifiers()==0 && !WindowsKeyDown())
            {
                copyReleaseDeadline=0;
                if(copyWindow!=0 && GetForegroundWindow()==copyWindow && Core.Process.Foreground)
                {
                    sequence=current;
                    armed=CopyItem();
                    readUntil=now+1200;
                    if(!armed)Report("could not send copy hotkey");
                }
            }
        }
        if(now>readUntil)armed=false;

        // In native Ctrl+C mode, watch clipboard sequence directly while PoE2 is focused
        // so fast taps and Ctrl+Alt+C copies are never missed between frames.
        bool canWatchClipboard=gameFocus && (IsNativeCopy || armed);
        if(canWatchClipboard && current!=sequence)
        {
            if(pendingClipboardSeq!=current)
            {
                pendingClipboardSeq=current;
                pendingClipboardUntil=now+400;
                anchor=ImGui.GetMousePos();
            }
            string text="";
            bool readOk=false;
            try
            {
                text=ImGui.GetClipboardText();
                readOk=!string.IsNullOrEmpty(text);
            }
            catch { readOk=false; }

            if(readOk)
            {
                sequence=current;
                pendingClipboardSeq=0;
                armed=false;
                if(text.Contains("Rarity: ",StringComparison.OrdinalIgnoreCase) && text.Contains("--------"))
                {
                    Import(false,text);
                    visible=true;
                    quickInteracted=false;
                    quickPositioned=false;
                    quickHasRect=false;
                    until=now+8000;
                }
            }
            else if(now>=pendingClipboardUntil)
            {
                sequence=current;
                pendingClipboardSeq=0;
                armed=false;
            }
        }
        else if(!canWatchClipboard)
        {
            sequence=current;
            pendingClipboardSeq=0;
        }
        if(!visible)return;

        if(escPressed && !ImGui.GetIO().WantTextInput)
        {
            CloseQuick(restoreGame:true);
            return;
        }
        var mouse=ImGui.GetMousePos();
        bool mouseInside=quickHasRect && mouse.X>=quickRectMin.X && mouse.X<=quickRectMax.X
            && mouse.Y>=quickRectMin.Y && mouse.Y<=quickRectMax.Y;
        if(mouseInside || quickHovered || quickComboOpen || ImGui.IsAnyItemActive())
            quickInteracted=true;
        if(leftClicked && !mouseInside && !quickHovered && !quickComboOpen)
        {
            CloseQuick(restoreGame:false);
            return;
        }
        if(!quickInteracted)
        {
            if(pending!=null)until=now+8000;
            else if(now>=until){CloseQuick(restoreGame:false);return;}
        }
        DrawQuickCard();
    }

    public override void OnEnable(bool isGameOpened)
    {
        cache=Path.GetFullPath(Path.Combine(DllDirectory,"..","LootValue","price_cache.json"));
        LoadSettings();
        ResetQuick();
        Refresh(force:true);
        Report("ready");
    }
    private void Report(string state)
    {
        var path=Path.Combine(DllDirectory,"status.json");
        var info=new {version=VersionLabel,time=DateTimeOffset.Now,state,rarity=item?.Rarity,
            preset=activePreset?.ToString(),corruptedFilter=searchOptions.Corrupted.ToString(),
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
    private CancellationTokenSource? cancel;
    private Task<PriceComparison>? pending;
    private volatile PriceResult? interimResult;
    private PriceResult? result;
    private PriceComparison? comparison;
    private bool filtersDirty;
    private bool FiltersDirty=>item!=null && pending==null && filtersDirty;
    private void Invalidate()
    {
        cancel?.Cancel();cancel?.Dispose();cancel=null;
        pending=null;interimResult=null;result=null;comparison=null;warning="";
        filtersDirty=item!=null;
    }
    public override void OnDisable(){ResetQuick();Invalidate();window=false;item=null;mods.Clear();}

    private void SelectPresetAndSearch(SearchPreset preset)
    {
        if(item==null)return;
        Trade.ApplyPreset(item,mods,preset,searchOptions);
        activePreset=preset;
        Invalidate();
        Check();
    }

    private void Check()
    {
        if(item==null || pending!=null)return;
        if(string.IsNullOrWhiteSpace(league))
        {warning="Enter your league, then click Search.";Report("missing league");return;}
        if(string.IsNullOrWhiteSpace(baseType))
        {warning="Base not recognized. Enter the base without affixes, then click Search.";Report("missing base");return;}
        if(item.Rarity is "Rare" or "Magic" && !mods.Any(m=>m.Selected))
        {warning="Select at least one comparable mod before pricing.";Report("no selected mods");return;}
        Invalidate();
        filtersDirty=false;
        searchStartedAt=Environment.TickCount64;
        string region=league.Trim(),payload=Trade.Payload(item,region,baseType,mods,preferences.TradeStatus,searchOptions);
        bool compareNearby=(item.Rarity=="Unique" || activePreset==SearchPreset.Exact) && mods.Any(m=>m.Selected);
        string? nearby=compareNearby?Trade.NearbyRollPayload(item,baseType,mods,preferences.TradeStatus,searchOptions):null;
        string? partialRolls=compareNearby?Trade.PartialRollPayload(item,baseType,mods,preferences.TradeStatus,searchOptions):null;
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        var rates=market;
        Report("searching");
        pending=Task.Run(()=>Pricing.Compare(region,payload,nearby,partialRolls,rates,token,matched=>
        {
            if(!token.IsCancellationRequested)interimResult=matched;
        }),token);
    }
    private void PollPrice()
    {
        if(item==null)return;
        if(pending!=null)
        {
            var interim=interimResult;
            if(interim!=null && result==null)result=interim;
        }
        if(pending is { IsCompleted:true } t)
        {
            pending=null;
            interimResult=null;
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

    private void LoadSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(DllDirectory,"config"));
            var legacy=Path.Combine(DllDirectory,"settings.json");
            if(!File.Exists(SettingsPath) && File.Exists(legacy)) File.Copy(legacy,SettingsPath);
            if(File.Exists(SettingsPath))
                preferences=JsonSerializer.Deserialize<MarketSettings>(File.ReadAllText(SettingsPath))??new();
        }
        catch(IOException){}
        catch(UnauthorizedAccessException){}
        catch(JsonException){}
        if(!Hotkeys.Contains(preferences.Hotkey))preferences.Hotkey=0x43;
        if(preferences.Modifiers<0 || preferences.Modifiers>=ModifierNames.Length)preferences.Modifiers=1;
        if(!Trade.StatusOptions.Any(option=>option.Value==preferences.TradeStatus))
            preferences.TradeStatus=Trade.DefaultStatus;
    }
    private bool settingsSaveFailed;
    public override void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(DllDirectory,"config"));
            var temporary=SettingsPath+".tmp";
            File.WriteAllText(temporary,JsonSerializer.Serialize(preferences));
            File.Move(temporary,SettingsPath,true);
            settingsSaveFailed=false;
        }
        catch(IOException){settingsSaveFailed=true;}
        catch(UnauthorizedAccessException){settingsSaveFailed=true;}
    }
    public override void DrawSettings()
    {
        PushMarketStyle();
        ImGui.PushID("Poe2MarketSettings");
        try { DrawPreferences(); }
        finally { ImGui.PopID(); PopMarketStyle(); }
    }
    private void DrawPreferences()
    {
        Pair("Poe2Market","v"+VersionLabel,Mint);
        ImGui.Separator();
        bool quick=preferences.QuickOverlay;
        if(ImGui.Checkbox("Floating price check overlay",ref quick))
        {
            preferences.QuickOverlay=quick;
            ResetQuick();
            SaveSettings();
        }
        if(quick)ColoredWrap(Muted,$"Hover an item and press {HotkeyName}. Hover to pin, click outside or Esc to close.");
        bool exactDefault=preferences.ExactRareDefault;
        if(ImGui.Checkbox("Start Rare/Magic gear at Exact (100%)",ref exactDefault))
        {
            preferences.ExactRareDefault=exactDefault;
            SaveSettings();
        }
        ColoredWrap(Muted,"Tablets and Uniques always start at Exact (100%). Switch between Quick, Exact and Broad on the overlay.");
        if(ImGui.TreeNode($"Price hotkey   /   {HotkeyName}###PriceHotkey"))
        {
            int modifiers=preferences.Modifiers;
            bool changed=ImGui.Combo("Modifiers",ref modifiers,ModifierNames,ModifierNames.Length);
            int key=preferences.Hotkey;
            if(ImGui.BeginCombo("Key",KeyName(key)))
            {
                foreach(int option in Hotkeys)
                    if(ImGui.Selectable(KeyName(option),key==option))key=option;
                ImGui.EndCombo();
            }
            if(ImGui.Button("Reset to Ctrl+C")){modifiers=1;key=0x43;}
            if(changed || key!=preferences.Hotkey || modifiers!=preferences.Modifiers)
            {
                preferences.Modifiers=modifiers;
                preferences.Hotkey=key;
                ResetQuick();
                SaveSettings();
            }
            ImGui.TreePop();
        }
        DrawTradeStatusSetting();
        if(settingsSaveFailed)ColoredWrap(Gold,"Could not save Poe2Market settings.");
        ImGui.Checkbox("Open in separate window",ref window);
        ImGui.Spacing();
        ImGui.Separator();
        if(!window) DrawMarket();
    }
    private void DrawTradeStatusSetting()
    {
        ImGui.SetNextItemWidth(Math.Max(80,ImGui.GetContentRegionAvail().X-ImGui.CalcTextSize("Listing type").X-12));
        if(!ImGui.BeginCombo("Listing type",TradeStatusName))return;
        foreach(var option in Trade.StatusOptions)
        {
            if(ImGui.Selectable(option.Label,option.Value==preferences.TradeStatus) && option.Value!=preferences.TradeStatus)
            {
                preferences.TradeStatus=option.Value;
                Invalidate();
                SaveSettings();
            }
        }
        ImGui.EndCombo();
    }
    public override void DrawUI()
    {
        if(pending!=null)PollPrice();
        QuickPrice();
        if(!window)return;
        ImGui.SetNextWindowSize(new Vector2(490,620),ImGuiCond.FirstUseEver);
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
        visible=false;Invalidate();mods.Clear();skipped.Clear();searchOptions=new();activePreset=null;
        Report(test?"test requested":"reading clipboard");
        try
        {
            item=Request.Parse(test?"Rarity: Rare\nTest item\nRuby Ring\n--------\n+135 to maximum Life\n+33 to Strength":copied??ImGui.GetClipboardText());
        }
        catch(Exception e){item=null;warning="Cannot read item: "+e.GetType().Name;Report(warning);return;}
        if(item==null || item.Rarity is not ("Rare" or "Unique" or "Magic" or "Normal"))
        {
            item=null;warning="Copy an English equipment tooltip with Ctrl+C first.";Report("clipboard not recognized");return;
        }
        Refresh();
        if(league=="" && market!=null)league=market.League;
        baseType=item.Base!=""?item.Base:item.Rarity=="Normal"?item.Name:"";
        try {mods=Trade.Match(item,skipped);}
        catch(Exception e){warning="Stat matching failed: "+e.GetType().Name;Report(warning);return;}
        activePreset=Trade.DefaultPresetFor(item,preferences.ExactRareDefault);
        Trade.ApplyPreset(item,mods,activePreset.Value,searchOptions);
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
            if(ImGui.SmallButton("Clear item")){CloseQuick(restoreGame:false);Invalidate();item=null;mods.Clear();}
        }
        else if(ImGui.SmallButton("Try example item"))Import(true);
        if(item==null)
        {
            ColoredWrap(Muted,"Copy equipment in PoE2 with Ctrl+C, then choose Price clipboard item.");
            DrawQueryFields();
            if(warning!="")ColoredWrap(Gold,warning);
            return;
        }
        ImGui.Spacing();
        DrawItemBanner();
        ImGui.Spacing();
        DrawInteractiveFilters(compact:false);
        DrawPresetBar();
        ImGui.Spacing();
        DrawPriceSummary();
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
