using GameHelper;
using GameHelper.Plugin;
using System.Numerics;
using System.Text.Json;
using ImGuiNET;

namespace Poe2Market;

public sealed class MarketSettings : IPSettings
{
    public bool QuickOverlay { get; set; } = true;
    public int Hotkey { get; set; } = 0x43;
    public int Modifiers { get; set; } = 1;
    public string TradeStatus { get; set; } = Trade.DefaultStatus;
    public bool ExactRareDefault { get; set; }
    public bool RestoreClipboard { get; set; } = true;
    public bool ShowIcons { get; set; } = true;
}

public sealed partial class Poe2MarketCore
{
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
        bool showIcons=preferences.ShowIcons;
        if(ImGui.Checkbox("Show item icons (PoE CDN cache)",ref showIcons))
        {
            preferences.ShowIcons=showIcons;
            SaveSettings();
        }
        bool restoreClip=preferences.RestoreClipboard;
        if(ImGui.Checkbox("Restore clipboard after custom hotkey",ref restoreClip))
        {
            preferences.RestoreClipboard=restoreClip;
            SaveSettings();
        }
        ColoredWrap(Muted,"Tablets & Uniques start at Exact (100%). Custom hotkeys send Ctrl+Alt+C for Tier & Roll%. Supports EN/TH/PT/RU/ES/KO/DE/FR/JA.");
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
}
