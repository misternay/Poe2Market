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
}
public sealed class Poe2MarketCore : PCore<MarketSettings>
{
    private static readonly string VersionLabel=typeof(Poe2MarketCore).Assembly.GetName().Version!.ToString(3);
    private Market? market;
    private Request? item;
    private string cache="", league="", baseType="", warning="";
    private bool window;
    private MarketSettings preferences=new();
    private bool held,armed,visible,leftMouseHeld;
    private long copyReleaseDeadline;
    private nint copyWindow;
    private static readonly string[] ModifierNames=
        ["None","Ctrl","Shift","Ctrl+Shift","Alt","Ctrl+Alt","Shift+Alt","Ctrl+Shift+Alt"];
    private static readonly int[] Hotkeys=[..Enumerable.Range(0x70,12),..Enumerable.Range(0x41,26),..Enumerable.Range(0x30,10)];
    private static string KeyName(int key)=>key>=0x70?$"F{key-0x70+1}":((char)key).ToString();
    private string HotkeyName=>preferences.Modifiers==0
        ?KeyName(preferences.Hotkey):ModifierNames[preferences.Modifiers]+"+"+KeyName(preferences.Hotkey);
    private string TradeStatusName=>Trade.StatusOptions.First(option=>option.Value==preferences.TradeStatus).Label;
    private string SettingsPath=>Path.Combine(DllDirectory,"config","settings.json");
    private uint sequence;
    private long until,readUntil;
    private Vector2 anchor;
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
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
    private void ResetQuick()
    {
        visible=armed=false;
        held=HotkeyDown();
        copyReleaseDeadline=0;
        leftMouseHeld=Down(0x01);
        sequence=GetClipboardSequenceNumber();
    }
    private void QuickPrice()
    {
        if(!preferences.QuickOverlay)return;
        if(!Core.Process.Foreground){ResetQuick();return;}
        bool leftMouseDown=Down(0x01);
        bool leftClicked=leftMouseDown&&!leftMouseHeld;
        leftMouseHeld=leftMouseDown;
        long now=Environment.TickCount64;
        uint current=GetClipboardSequenceNumber();
        bool pressed=HotkeyDown();
        if(pressed&&!held)
        {
            armed=false;
            anchor=ImGui.GetMousePos();
            if(IsNativeCopy)
            {
                armed=true;
                readUntil=now+1000;
            }
            else
            {
                copyWindow=GetForegroundWindow();
                copyReleaseDeadline=now+2500;
            }
        }
        held=pressed;
        if(copyReleaseDeadline!=0)
        {
            if(now>copyReleaseDeadline || Down(0x1B) || leftClicked)
                copyReleaseDeadline=0;
            else if(!Down(preferences.Hotkey) && CurrentModifiers()==0 && !WindowsKeyDown())
            {
                copyReleaseDeadline=0;
                if(copyWindow!=0 && GetForegroundWindow()==copyWindow && Core.Process.Foreground)
                {
                    sequence=current;
                    armed=CopyItem();
                    readUntil=now+1000;
                    if(!armed)Report("could not send copy hotkey");
                }
            }
        }
        if(now>readUntil)armed=false;
        if(armed && current!=sequence)
        {
            string text;
            try{text=ImGui.GetClipboardText();}
            catch{return;}
            if(string.IsNullOrEmpty(text))return;
            armed=false;
            if(text.Contains("Rarity: ",StringComparison.OrdinalIgnoreCase) && text.Contains("--------"))
            {
                Import(false,text);
                visible=true;
                until=now+7000;
            }
        }
        sequence=current;
        if(!visible)return;
        if(leftClicked||Down(0x1B)||now>=until)
        {
            visible=false;
            return;
        }
        if(pending!=null)until=now+7000;
        DrawQuickCard();
    }
    private void DrawQuickCard()
    {
        var size=ImGui.GetIO().DisplaySize;
        if(size.X<48 || size.Y<48)return;
        float width=Math.Min(340,size.X-16);
        float x=anchor.X+20+width<=size.X-8?anchor.X+20:anchor.X-width-20;
        bool above=anchor.Y+315>size.Y && anchor.Y>size.Y/2;
        float y=Math.Clamp(anchor.Y+(above?-14:14),8,size.Y-8);
        ImGui.SetNextWindowPos(new Vector2(Math.Clamp(x,8,size.X-width-8),y),ImGuiCond.Always,
            new Vector2(0,above?1:0));
        ImGui.SetNextWindowSize(new Vector2(width,0));
        PushMarketStyle();
        bool draw=ImGui.Begin("##Poe2MarketQuick",ImGuiWindowFlags.NoDecoration|ImGuiWindowFlags.NoInputs|
            ImGuiWindowFlags.NoSavedSettings|ImGuiWindowFlags.NoFocusOnAppearing|ImGuiWindowFlags.AlwaysAutoResize);
        try
        {
            if(!draw)return;
            ColoredWrap(Mint,TradeStatusName);
            ImGui.Separator();
            DrawItemHeading();
            ImGui.Spacing();
            DrawPriceSummary();
        }
        finally
        {
            ImGui.End();
            PopMarketStyle();
        }
    }
    private List<ModFilter> mods=new();
    private static readonly Vector4 Gold=new(.98f,.77f,.4f,1);
    private static readonly Vector4 Mint=new(.4f,.9f,.75f,1);
    private static readonly Vector4 Muted=new(.66f,.72f,.78f,1);
    private static void PushMarketStyle()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(15,13));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,9);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize,1);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,5);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(9,5));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(8,7));
        ImGui.PushStyleColor(ImGuiCol.WindowBg,new Vector4(.064f,.084f,.11f,.98f));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.25f,.34f,.39f,1));
        ImGui.PushStyleColor(ImGuiCol.Separator,new Vector4(.20f,.27f,.32f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBg,new Vector4(.12f,.17f,.21f,1));
        ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.12f,.27f,.27f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,new Vector4(.17f,.38f,.36f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,new Vector4(.22f,.45f,.41f,1));
        ImGui.PushStyleColor(ImGuiCol.CheckMark,Mint);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive,new Vector4(.096f,.15f,.18f,1));
    }
    private static void PopMarketStyle()
    {
        ImGui.PopStyleColor(9);
        ImGui.PopStyleVar(6);
    }
    private static void ColoredWrap(Vector4 color,string value)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,color);
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(value);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }
    private void DrawItemHeading()
    {
        if(item==null)return;
        var label=baseType=="" || item.Name.Equals(baseType,StringComparison.OrdinalIgnoreCase)
            ?item.Rarity: item.Rarity+"  /  "+baseType;
        var color=item.Rarity switch
        {
            "Unique"=>new Vector4(1,.66f,.37f,1),
            "Rare"=>Gold,
            "Magic"=>new Vector4(.56f,.73f,1,1),
            _=>Muted
        };
        ColoredWrap(color,item.Name);
        ColoredWrap(Muted,label);
    }
    private void DrawPriceSummary()
    {
        if(pending!=null)
        {
            ColoredWrap(Mint,"Checking Trade listings...");
            return;
        }
        if(result!=null)
        {
            if(item?.Rarity=="Unique")
                ColoredWrap(Muted,mods.Any(m=>m.Selected)?"Selected mods":"Base market");
            string suggestion=result.Suggestion;
            int split=suggestion.IndexOf("   ",StringComparison.Ordinal);
            if(split>=0)
            {
                ColoredWrap(Muted,suggestion[..split]);
                suggestion=suggestion[(split+3)..];
            }
            ImGui.SetWindowFontScale(1.3f);
            try { ColoredWrap(result.ComparableCount>=3?Mint:Gold,suggestion); }
            finally { ImGui.SetWindowFontScale(1); }
            ColoredWrap(Muted,result.Detail);
            if(comparison?.Reference is { } reference)
            {
                ImGui.Separator();
                ColoredWrap(Muted,comparison.ReferenceLabel!);
                ColoredWrap(Gold,reference.Suggestion.Replace("Suggested   ","Median   "));
                ColoredWrap(Muted,reference.Detail);
            }
            if(comparison?.ReferenceWarning is { } referenceWarning)
                ColoredWrap(Muted,referenceWarning);
        }
        else if(warning=="")
            ColoredWrap(Muted,"Filters changed. Check selected mods again.");
        if(warning!="")ColoredWrap(Gold,warning);
    }
    public override void OnEnable(bool isGameOpened)
    {
        cache=Path.GetFullPath(Path.Combine(DllDirectory,"..","LootValue","price_cache.json"));
        LoadSettings();
        ResetQuick();
        Refresh();
        Report("ready");
    }
    private void Report(string state)
    {
        try
        {
            var info=new {version=VersionLabel,time=DateTimeOffset.Now,state,rarity=item?.Rarity,
                matched=mods.Count,selected=mods.Count(m=>m.Selected),offers=result?.ComparableCount,
                corrupted=item?.Corrupted,unique=item?.Rarity=="Unique"?item.Name:null,baseType,league,listingType=preferences.TradeStatus,
                filters=mods.Where(m=>m.Selected).Select(m=>new {id=m.Id,min=m.Minimum}),
                referenceOffers=comparison?.Reference?.ComparableCount};
            File.WriteAllText(Path.Combine(DllDirectory,"status.json"),System.Text.Json.JsonSerializer.Serialize(info));
        }
        catch(IOException){}
        catch(UnauthorizedAccessException){}
    }
    private void Refresh()
    {
        try { market=Market.Read(cache); if(league=="")league=market.League; }
        catch(Exception){market=null;}
    }
    private CancellationTokenSource? cancel;
    private Task<PriceComparison>? pending;
    private PriceResult? result;
    private PriceComparison? comparison;
    private string requested="";
    private void Invalidate()
    {
        cancel?.Cancel();cancel?.Dispose();cancel=null;
        pending=null;result=null;comparison=null;requested="";warning="";
    }
    public override void OnDisable(){ResetQuick();Invalidate();window=false;item=null;mods.Clear();}
    private void Check()
    {
        if(item==null || pending!=null)return;
        if(string.IsNullOrWhiteSpace(league))
        {warning="Enter your league, then click Check selected mods.";Report("missing league");return;}
        if(string.IsNullOrWhiteSpace(baseType))
        {warning="Base not recognized. Enter the base without affixes, then click Check selected mods.";Report("missing base");return;}
        if(item.Rarity is "Rare" or "Magic" && !mods.Any(m=>m.Selected))
        {warning="Select at least one comparable mod before pricing.";Report("no selected mods");return;}
        Invalidate();
        string region=league.Trim(),payload=Trade.Payload(item,region,baseType,mods,preferences.TradeStatus);
        bool compareUnique=item.Rarity=="Unique" && mods.Any(m=>m.Selected);
        string? nearby=compareUnique?Trade.NearbyRollPayload(item,baseType,mods,preferences.TradeStatus):null;
        string? partialRolls=compareUnique?Trade.PartialRollPayload(item,baseType,mods,preferences.TradeStatus):null;
        requested=region+" "+payload;
        cancel=new CancellationTokenSource();
        var token=cancel.Token;
        var rates=market;
        Report("searching");
        pending=Task.Run(()=>Pricing.Compare(region,payload,nearby,partialRolls,rates,token),token);
    }
    private void PollPrice()
    {
        if(item==null)return;
        if(requested!="" && requested!=league.Trim()+" "+Trade.Payload(item,league,baseType,mods,preferences.TradeStatus)) Invalidate();
        if(pending is { IsCompleted:true } t)
        {
            pending=null;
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
    private void DrawPrice()
    {
        PollPrice();
        DrawPriceSummary();
        if(pending!=null)return;
        if(result!=null)
        {
            if(ImGui.Button("Copy Trade search link"))
            {
                ImGui.SetClipboardText(result.Link);
                warning="Copied the official search link.";
            }
            if(comparison?.Reference is { } reference && ImGui.Button("Copy reference search link"))
                ImGui.SetClipboardText(reference.Link);
            if(result.Examples.Length>0 && ImGui.TreeNode($"Asking prices ({result.Examples.Length})###MarketAsks"))
            {
                foreach(var line in result.Examples) ImGui.BulletText(line);
                ImGui.TreePop();
            }
        }
        if(ImGui.Button("Check selected mods")) Check();
        if(result!=null && item?.Rarity!="Unique" && result.ComparableCount<3 && mods.Count(m=>m.Selected)>1)
        {
            ImGui.SameLine();
            if(ImGui.Button("Drop last mod")) {mods.Last(m=>m.Selected).Selected=false;Invalidate();}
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
        ImGui.TextColored(Mint,"Poe2Market v"+VersionLabel);
        bool quick=preferences.QuickOverlay;
        if(ImGui.Checkbox("Quick price overlay",ref quick))
        {
            preferences.QuickOverlay=quick;
            ResetQuick();
            SaveSettings();
        }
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
            ImGui.TextWrapped("Press and release the hotkey while hovering an item. Left-click or Esc hides the price.");
            ImGui.TreePop();
        }
        DrawTradeStatus();
        if(settingsSaveFailed)ColoredWrap(Gold,"Could not save Poe2Market settings.");
        ImGui.Checkbox("Show item price window",ref window);
        if(!window) DrawMarket();
    }
    private void DrawTradeStatus()
    {
        if(!ImGui.BeginCombo("Listing type",TradeStatusName))return;
        foreach(var option in Trade.StatusOptions)
        {
            if(ImGui.Selectable(option.Label,option.Value==preferences.TradeStatus) && option.Value!=preferences.TradeStatus)
            {
                preferences.TradeStatus=option.Value;
                Invalidate();
                visible=false;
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
        ImGui.SetNextWindowSize(new Vector2(535,565),ImGuiCond.FirstUseEver);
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
        visible=false;Invalidate();mods.Clear();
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
        baseType=item.Base!=""?item.Base:item.Rarity=="Normal"?item.Name:"";
        try {mods=Trade.Match(item);}
        catch(Exception e){warning="Stat matching failed: "+e.GetType().Name;Report(warning);return;}
        Trade.SelectDefaultMods(item,mods);
        Check();
    }
    private void DrawMarket()
    {
        ColoredWrap(Mint,TradeStatusName);
        ImGui.Separator();
        if(ImGui.Button("Read item + price"))Import();
        ImGui.SameLine();
        if(ImGui.Button("Test price"))Import(true);
        if(item!=null)
        {
            ImGui.SameLine();
            if(ImGui.Button("Clear")){visible=false;Invalidate();item=null;mods.Clear();}
        }
        if(item==null)
        {
            ColoredWrap(Muted,$"Hover an item in PoE2 and press {HotkeyName} to check its price.");
            DrawQueryFields();
            if(warning!="")ColoredWrap(Gold,warning);
            return;
        }
        ImGui.Spacing();
        DrawItemHeading();
        DrawPrice();
        if(item.Rarity=="Unique" && market!=null && market.League==league &&
           market.Quotes.TryGetValue(Market.Key(item.Name),out var quote) && quote.Unique &&
           Market.Key(quote.Base)==Market.Key(baseType))
            ColoredWrap(Muted,$"LootValue reference   {market.Convert(quote.Chaos)}   ({market.Updated.LocalDateTime:dd MMM HH:mm})");

        ImGui.Spacing();
        ImGui.Separator();
        if(ImGui.CollapsingHeader($"Trade filters   /   {mods.Count(m=>m.Selected)} mods selected###TradeFilters"))
        {
            ImGui.PushID("itemTradeFilters");
            DrawTradeStatus();
            ImGui.PopID();
            DrawQueryFields();
            DrawModFilters();
        }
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
    private void DrawModFilters()
    {
        if(mods.Count==0)
        {
            ColoredWrap(Muted,"No matching mods found.");
            return;
        }
        ImGui.Separator();
        if(item?.Rarity=="Unique")
            ColoredWrap(Muted,"Unique searches start at the copied rolls. Nearby and relaxed roll prices are shown separately when matches are scarce.");
        else
            ColoredWrap(Muted,"Min defaults to 85% of the copied roll.");
        ColoredWrap(Muted,"Set Min to 0 to match the mod at any roll.");
        if(ImGui.Button("Clear filters")){foreach(var mod in mods)mod.Selected=false;Invalidate();}
        for(int i=0;i<mods.Count;i++)
        {
            var m=mods[i];
            ImGui.PushID(i);
            if(ImGui.Checkbox("##use",ref m.Selected))Invalidate();ImGui.SameLine();
            ColoredWrap(m.Selected?new Vector4(.94f,.96f,.98f,1):Muted,m.Label);
            if(m.Selected){ImGui.SetNextItemWidth(125);if(ImGui.InputDouble("Min",ref m.Minimum,0,0,"%.3f"))Invalidate();
                if(!double.IsFinite(m.Minimum) || m.Minimum<0)m.Minimum=0;}
            ImGui.PopID();
        }
    }
}
