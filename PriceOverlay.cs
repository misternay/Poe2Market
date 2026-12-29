using System.Diagnostics;
using System.Numerics;
using ImGuiNET;

namespace Poe2Market;

public sealed partial class Poe2MarketCore
{
    // PoE2 dark obsidian + antique gold + emerald palette
    private static readonly Vector4 Gold=new(.93f,.76f,.42f,1);
    private static readonly Vector4 GoldDim=new(.62f,.50f,.28f,1);
    private static readonly Vector4 Mint=new(.36f,.88f,.70f,1);
    private static readonly Vector4 Muted=new(.58f,.62f,.69f,1);
    private static readonly Vector4 Subtle=new(.44f,.48f,.55f,1);
    private static readonly Vector4 Coral=new(.92f,.42f,.40f,1);
    private static readonly Vector4 Bright=new(.94f,.95f,.97f,1);
    private static readonly Vector4 ExaltBlue=new(.68f,.80f,.96f,1);
    private static readonly Vector4 PanelBg=new(.082f,.094f,.122f,1);
    private static readonly Vector4 PanelBorder=new(.22f,.20f,.17f,.85f);

    private bool quickInteracted,quickPositioned,quickHasRect,quickHovered,quickComboOpen;
    private Vector2 quickRectMin,quickRectMax;
    private string copyNotice="";
    private long copyNoticeUntil;

    private void ShowNotice(string text)
    {
        copyNotice=text;
        copyNoticeUntil=Environment.TickCount64+2400;
    }

    private void OpenTradeLink(string link)
    {
        if(!link.StartsWith("https://www.pathofexile.com/trade2/",StringComparison.OrdinalIgnoreCase))return;
        try { Process.Start(new ProcessStartInfo(link){UseShellExecute=true}); }
        catch(Exception)
        {
            ImGui.SetClipboardText(link);
            ShowNotice("Link copied to clipboard.");
        }
    }

    private static void PushMarketStyle()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(14,12));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,10);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize,1);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,5);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(8,4));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(7,6));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding,new Vector2(6,4));
        ImGui.PushStyleColor(ImGuiCol.WindowBg,new Vector4(.055f,.063f,.082f,.975f));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.38f,.31f,.21f,.82f));
        ImGui.PushStyleColor(ImGuiCol.Separator,new Vector4(.20f,.21f,.25f,.9f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg,new Vector4(.11f,.125f,.16f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered,new Vector4(.155f,.175f,.22f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive,new Vector4(.19f,.22f,.27f,1));
        ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.13f,.15f,.195f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,new Vector4(.19f,.22f,.28f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,new Vector4(.24f,.28f,.34f,1));
        ImGui.PushStyleColor(ImGuiCol.Header,new Vector4(.12f,.14f,.18f,1));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered,new Vector4(.17f,.20f,.26f,1));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive,new Vector4(.22f,.26f,.32f,1));
        ImGui.PushStyleColor(ImGuiCol.Text,Bright);
        ImGui.PushStyleColor(ImGuiCol.CheckMark,Gold);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive,new Vector4(.10f,.11f,.14f,1));
        ImGui.PushStyleColor(ImGuiCol.TableRowBg,new Vector4(0,0,0,0));
        ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt,new Vector4(1,1,1,.028f));
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg,new Vector4(.10f,.115f,.15f,1));
        ImGui.PushStyleColor(ImGuiCol.TableBorderLight,new Vector4(1,1,1,.055f));
        ImGui.PushStyleColor(ImGuiCol.PopupBg,new Vector4(.075f,.085f,.11f,.99f));
    }

    private static void PopMarketStyle()
    {
        ImGui.PopStyleColor(20);
        ImGui.PopStyleVar(7);
    }

    private static void ColoredWrap(Vector4 color,string value)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,color);
        ImGui.PushTextWrapPos(0);
        ImGui.TextUnformatted(value);
        ImGui.PopTextWrapPos();
        ImGui.PopStyleColor();
    }

    private static bool StyledButton(string label,Vector4 bg,Vector4 hover,Vector4 text,float width=0)
    {
        ImGui.PushStyleColor(ImGuiCol.Button,bg);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,hover);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,hover);
        ImGui.PushStyleColor(ImGuiCol.Text,text);
        bool clicked=ImGui.Button(label,new Vector2(width,0));
        ImGui.PopStyleColor(4);
        return clicked;
    }

    private static void Pair(string label,string value,Vector4 color)
    {
        float start=ImGui.GetCursorPosX();
        float width=ImGui.GetContentRegionAvail().X;
        float right=ImGui.CalcTextSize(value).X;
        ColoredWrap(Muted,label);
        if(width>ImGui.CalcTextSize(label).X+right+14)ImGui.SameLine(start+width-right);
        ColoredWrap(color,value);
    }

    private static (Vector4 Text,Vector4 TopBg,Vector4 BotBg,Vector4 Border) RarityTheme(string rarity)=>rarity switch
    {
        "Unique"=>(new Vector4(.96f,.58f,.28f,1), new Vector4(.23f,.12f,.06f,.95f), new Vector4(.11f,.075f,.06f,.95f), new Vector4(.68f,.38f,.17f,.85f)),
        "Rare"  =>(new Vector4(.96f,.82f,.45f,1), new Vector4(.21f,.17f,.08f,.95f), new Vector4(.10f,.095f,.075f,.95f), new Vector4(.62f,.50f,.24f,.85f)),
        "Magic" =>(new Vector4(.56f,.74f,1f,1),   new Vector4(.09f,.14f,.24f,.95f), new Vector4(.075f,.095f,.14f,.95f), new Vector4(.34f,.48f,.78f,.85f)),
        _       =>(new Vector4(.82f,.85f,.90f,1), new Vector4(.13f,.145f,.175f,.95f), new Vector4(.085f,.095f,.12f,.95f), new Vector4(.34f,.37f,.43f,.75f))
    };

    private static Vector4 CurrencyColor(string unit,bool corrupted)
    {
        if(corrupted)return Coral;
        return unit.ToLowerInvariant() switch
        {
            "divine"=>Gold,
            "mirror"=>new Vector4(1,.92f,.68f,1),
            "exalted"=>ExaltBlue,
            "chaos"=>new Vector4(.92f,.90f,.84f,1),
            _=>Bright
        };
    }

    private void DrawItemBanner()
    {
        if(item==null)return;
        var (textCol,topBg,botBg,borderCol)=RarityTheme(item.Rarity);
        string subtitle=baseType=="" || item.Name.Equals(baseType,StringComparison.OrdinalIgnoreCase)
            ? item.Rarity : $"{item.Rarity}  /  {baseType}";

        var badges=new List<(string Label,Vector4 Color)>();
        if(item.ItemLevel>0)badges.Add(($"iLvl {item.ItemLevel}",Muted));
        if(item.AugmentSockets>0)badges.Add(($"{item.AugmentSockets}S",ExaltBlue));
        if(item.Corrupted)badges.Add(("Corrupted",Coral));

        var pos=ImGui.GetCursorScreenPos();
        float width=ImGui.GetContentRegionAvail().X;
        float line=ImGui.GetTextLineHeight();
        float height=line*2.15f+18;
        var dl=ImGui.GetWindowDrawList();
        uint cTop=ImGui.GetColorU32(topBg), cBot=ImGui.GetColorU32(botBg), cBorder=ImGui.GetColorU32(borderCol);

        // Gradient rarity header card with subtle antique frame
        dl.AddRectFilledMultiColor(pos+new Vector2(1,1),pos+new Vector2(Math.Max(2,width-1),height-1),cTop,cTop,cBot,cBot);
        dl.AddRect(pos,pos+new Vector2(width,height),cBorder,6,ImDrawFlags.None,1.2f);
        // Decorative accent bar on left
        dl.AddRectFilled(pos+new Vector2(1,6),pos+new Vector2(4,height-6),ImGui.GetColorU32(textCol),2);

        bool clip=width>24;
        if(clip)dl.PushClipRect(pos+new Vector2(2,0),pos+new Vector2(width-8,height),true);
        // Slightly larger item name
        float nameScale=ImGui.CalcTextSize(item.Name).X*1.12f<=width-24?1.12f:1f;
        dl.AddText(ImGui.GetFont(),line*nameScale,pos+new Vector2(13,7),ImGui.GetColorU32(textCol),item.Name);
        dl.AddText(pos+new Vector2(13,line*1.12f+10),ImGui.GetColorU32(Muted),subtitle);

        // Right-aligned compact badges on bottom line
        float subEnd=13+ImGui.CalcTextSize(subtitle).X+12;
        float rx=width-10;
        for(int i=badges.Count-1;i>=0;i--)
        {
            var (bText,bCol)=badges[i];
            float bw=ImGui.CalcTextSize(bText).X+10;
            if(rx-bw<subEnd)break;
            var bp=new Vector2(pos.X+rx-bw,pos.Y+line*1.12f+8);
            dl.AddRectFilled(bp,bp+new Vector2(bw,line+4),ImGui.GetColorU32(new Vector4(.05f,.06f,.08f,.68f)),4);
            dl.AddText(bp+new Vector2(5,2),ImGui.GetColorU32(bCol),bText);
            rx-=bw+5;
        }
        if(clip)dl.PopClipRect();
        ImGui.Dummy(new Vector2(width,height));
    }

    private void DrawQuickCard()
    {
        var size=ImGui.GetIO().DisplaySize;
        if(size.X<64 || size.Y<64)return;
        float width=Math.Min(438,size.X-16);
        if(!quickPositioned)
        {
            bool openLeft=anchor.X>size.X*0.48f;
            float x=openLeft?anchor.X-width-24:anchor.X+24;
            if(x<10)x=anchor.X+24;
            if(x+width>size.X-10)x=size.X-width-10;
            float y=Math.Clamp(anchor.Y-90,10,Math.Max(10,size.Y-560));
            ImGui.SetNextWindowPos(new Vector2(Math.Clamp(x,8,Math.Max(8,size.X-width-8)),y),ImGuiCond.Always);
            quickPositioned=true;
        }
        ImGui.SetNextWindowSize(new Vector2(width,0),ImGuiCond.Always);
        PushMarketStyle();
        var flags=ImGuiWindowFlags.NoTitleBar|ImGuiWindowFlags.NoSavedSettings|
            ImGuiWindowFlags.NoFocusOnAppearing|ImGuiWindowFlags.AlwaysAutoResize;
        bool draw=ImGui.Begin("##Poe2MarketQuick",flags);
        quickComboOpen=false;
        try
        {
            if(!draw)return;
            quickRectMin=ImGui.GetWindowPos();
            quickRectMax=quickRectMin+ImGui.GetWindowSize();
            quickHasRect=true;
            quickHovered=ImGui.IsWindowHovered(ImGuiHoveredFlags.RootAndChildWindows|ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
            if(quickRectMax.Y>size.Y-8 && !ImGui.IsMouseDragging(ImGuiMouseButton.Left))
            {
                float clampedY=Math.Max(8,size.Y-ImGui.GetWindowSize().Y-8);
                ImGui.SetWindowPos(new Vector2(quickRectMin.X,clampedY));
                quickRectMin=ImGui.GetWindowPos();
                quickRectMax=quickRectMin+ImGui.GetWindowSize();
            }

            // Sleek header bar
            float closeW=24;
            float rowStart=ImGui.GetCursorPosX();
            float rowWidth=ImGui.GetContentRegionAvail().X;
            ImGui.TextColored(Gold,"Poe2Market");
            if(!string.IsNullOrWhiteSpace(league))
            {
                ImGui.SameLine(0,6);
                ImGui.TextColored(Subtle,"|");
                ImGui.SameLine(0,6);
                ImGui.TextColored(Muted,league);
            }
            ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(),rowStart+rowWidth-closeW));
            if(StyledButton("x##CloseQuick",new Vector4(.11f,.12f,.15f,.9f),new Vector4(.58f,.20f,.20f,1),Muted,closeW))
            {
                CloseQuick(restoreGame:true);
                return;
            }

            ImGui.Spacing();
            DrawItemBanner();
            if(item!=null)
            {
                ImGui.Spacing();
                DrawInteractiveFilters(compact:true);
                ImGui.Spacing();
                DrawPresetBar();
            }
            ImGui.Spacing();
            DrawPriceSummary();
            ImGui.Spacing();
            DrawTradeActions(compact:true);
            DrawListingsTable(maxHeight:176);

            // Subtle footer bar
            ImGui.Spacing();
            var sepPos=ImGui.GetCursorScreenPos();
            float footW=ImGui.GetContentRegionAvail().X;
            ImGui.GetWindowDrawList().AddLine(sepPos,sepPos+new Vector2(footW,0),ImGui.GetColorU32(new Vector4(1,1,1,.07f)));
            ImGui.Dummy(new Vector2(0,3));

            var dotPos=ImGui.GetCursorScreenPos()+new Vector2(4,ImGui.GetTextLineHeight()*0.52f);
            ImGui.GetWindowDrawList().AddCircleFilled(dotPos,3.2f,ImGui.GetColorU32(quickInteracted?Mint:Subtle));
            ImGui.SetCursorPosX(ImGui.GetCursorPosX()+12);
            float winBtnW=56;
            string hint=quickInteracted?"Pinned  |  Esc or click outside":"Hover to pin  |  Esc or click outside";
            ImGui.TextColored(Subtle,hint);
            if(footW>ImGui.CalcTextSize(hint).X+winBtnW+24)
            {
                ImGui.SameLine(rowStart+footW-winBtnW);
                if(StyledButton("Window##openWin",new Vector4(.10f,.115f,.15f,1),new Vector4(.16f,.19f,.25f,1),Muted,winBtnW))
                {
                    window=true;
                    CloseQuick(restoreGame:false);
                }
            }
        }
        finally
        {
            ImGui.End();
            PopMarketStyle();
        }
    }

    private void DrawPresetBar()
    {
        if(item==null || mods.Count==0)return;
        var trackPos=ImGui.GetCursorScreenPos();
        float avail=ImGui.GetContentRegionAvail().X;
        float pad=3;
        float btnH=ImGui.GetFrameHeight();
        var dl=ImGui.GetWindowDrawList();
        dl.AddRectFilled(trackPos,trackPos+new Vector2(avail,btnH+pad*2),ImGui.GetColorU32(PanelBg),7);
        dl.AddRect(trackPos,trackPos+new Vector2(avail,btnH+pad*2),ImGui.GetColorU32(PanelBorder),7);

        ImGui.SetCursorScreenPos(trackPos+new Vector2(pad,pad));
        float gap=4;
        float btnW=(avail-pad*2-gap*2)/3f;
        DrawPresetSegment("Quick##preset",SearchPreset.Quick,btnW,new Vector4(.18f,.23f,.32f,1),ExaltBlue);
        ImGui.SameLine(0,gap);
        DrawPresetSegment("Exact (100%)##preset",SearchPreset.Exact,btnW,new Vector4(.13f,.34f,.29f,1),Mint);
        ImGui.SameLine(0,gap);
        DrawPresetSegment("Broad (-15%)##preset",SearchPreset.Broad,btnW,new Vector4(.30f,.24f,.12f,1),Gold);
        ImGui.SetCursorScreenPos(new Vector2(trackPos.X,trackPos.Y+btnH+pad*2));
        ImGui.Dummy(new Vector2(0,0));
    }

    private void DrawPresetSegment(string label,SearchPreset preset,float width,Vector4 activeBg,Vector4 accent)
    {
        bool active=activePreset==preset;
        var pos=ImGui.GetCursorScreenPos();
        var bg=active?activeBg:new Vector4(0,0,0,0);
        var hover=active?activeBg+new Vector4(.04f,.05f,.05f,0):new Vector4(.14f,.16f,.21f,.8f);
        if(StyledButton(label,bg,hover,active?Bright:Muted,width))
            SelectPresetAndSearch(preset);
        if(active)
        {
            float h=ImGui.GetItemRectSize().Y;
            ImGui.GetWindowDrawList().AddRectFilled(
                new Vector2(pos.X+10,pos.Y+h-2),
                new Vector2(pos.X+width-10,pos.Y+h),
                ImGui.GetColorU32(accent),1);
        }
    }

    private void DrawInteractiveFilters(bool compact)
    {
        if(item==null)return;
        if(mods.Count>0)
        {
            var boxStart=ImGui.GetCursorScreenPos();
            float boxW=ImGui.GetContentRegionAvail().X;
            float rowEst=ImGui.GetFrameHeightWithSpacing()+2;
            float maxH=compact?206:260;
            float tableH=Math.Min(maxH,mods.Count*rowEst+16);
            bool scroll=mods.Count*rowEst+16>maxH;

            ImGui.PushStyleColor(ImGuiCol.ChildBg,PanelBg);
            ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding,6);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(6,4));
            if(scroll)ImGui.BeginChild("##ModScroll",new Vector2(0,tableH),ImGuiChildFlags.None);
            if(ImGui.BeginTable("##rolls",2,ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerH|ImGuiTableFlags.PadOuterX))
            {
                ImGui.TableSetupColumn("Modifier",ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn(mods.Any(m=>m.UsesMaximum || m.ExactLevel)?"Limit":"Min",ImGuiTableColumnFlags.WidthFixed,72);
                if(!compact)ImGui.TableHeadersRow();
                for(int i=0;i<mods.Count;i++)
                {
                    var m=mods[i];
                    ImGui.PushID(i);
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    if(ImGui.Checkbox("##use",ref m.Selected))
                    {
                        activePreset=null;
                        Invalidate();
                    }
                    ImGui.SameLine(0,7);
                    string text=m.UsesMaximum?"Max: "+m.Label:m.ExactLevel?"Exact: "+m.Label:m.Label;
                    ColoredWrap(m.Selected?Bright:Subtle,text);
                    ImGui.TableNextColumn();
                    if(m.Selected)
                    {
                        if(m.Roll<=0 && !m.UsesMaximum && !m.ExactLevel)
                            ImGui.TextColored(Subtle,"Fixed");
                        else
                        {
                            ImGui.SetNextItemWidth(-1);
                            if(ImGui.InputDouble("##min",ref m.Minimum,0,0,"%.6g"))
                            {
                                activePreset=null;
                                Invalidate();
                            }
                            if(!double.IsFinite(m.Minimum) || m.Minimum<0)m.Minimum=0;
                        }
                    }
                    ImGui.PopID();
                }
                ImGui.EndTable();
            }
            if(scroll)ImGui.EndChild();
            ImGui.PopStyleVar(2);
            ImGui.PopStyleColor();

            // Subtle inset border around mod list
            var boxEnd=new Vector2(boxStart.X+boxW,ImGui.GetItemRectMax().Y+2);
            if(boxEnd.Y>boxStart.Y+8)
                ImGui.GetWindowDrawList().AddRect(boxStart,boxEnd,ImGui.GetColorU32(PanelBorder),6);
        }
        else
            ColoredWrap(Muted,"No comparable modifiers matched.");

        // Filter chips row: Corrupted + Sockets + All/None
        ImGui.Dummy(new Vector2(0,1));
        float pillStart=ImGui.GetCursorPosX();
        float pillRowWidth=ImGui.GetContentRegionAvail().X;
        string corrLabel=searchOptions.Corrupted switch
        {
            CorruptedOption.NotCorrupted=>"Not Corrupted",
            CorruptedOption.Corrupted=>"Corrupted",
            _=>"Corrupted: Any"
        };
        var (corrBg,corrHover,corrText)=searchOptions.Corrupted switch
        {
            CorruptedOption.NotCorrupted=>(new Vector4(.11f,.24f,.21f,1), new Vector4(.15f,.32f,.28f,1), Mint),
            CorruptedOption.Corrupted   =>(new Vector4(.34f,.12f,.13f,1), new Vector4(.44f,.16f,.17f,1), Coral),
            _                           =>(new Vector4(.10f,.115f,.15f,1), new Vector4(.15f,.175f,.22f,1), Muted)
        };
        if(StyledButton(corrLabel+"##corr",corrBg,corrHover,corrText))
        {
            searchOptions.Corrupted=searchOptions.Corrupted switch
            {
                CorruptedOption.Any=>CorruptedOption.NotCorrupted,
                CorruptedOption.NotCorrupted=>CorruptedOption.Corrupted,
                _=>CorruptedOption.Any
            };
            activePreset=null;
            Invalidate();
        }
        if(item.AugmentSockets>0)
        {
            ImGui.SameLine(0,6);
            string sockLabel=$"Sockets >= {item.AugmentSockets}";
            bool active=searchOptions.MatchSockets;
            if(StyledButton(sockLabel+"##sock",
                active?new Vector4(.14f,.20f,.31f,1):new Vector4(.10f,.115f,.15f,1),
                active?new Vector4(.19f,.27f,.40f,1):new Vector4(.15f,.175f,.22f,1),
                active?ExaltBlue:Muted))
            {
                searchOptions.MatchSockets=!active;
                searchOptions.MinSockets=item.AugmentSockets;
                activePreset=null;
                Invalidate();
            }
        }
        if(mods.Count>0)
        {
            float toolsW=ImGui.CalcTextSize("All").X+ImGui.CalcTextSize("None").X+34;
            float usedW=ImGui.CalcTextSize(corrLabel).X+22+(item.AugmentSockets>0?ImGui.CalcTextSize($"Sockets >= {item.AugmentSockets}").X+26:0);
            if(pillRowWidth>usedW+toolsW+10)
                ImGui.SameLine(pillStart+pillRowWidth-toolsW);
            else
                ImGui.SameLine();
            if(StyledButton("All##allMods",new Vector4(.09f,.105f,.135f,1),new Vector4(.15f,.18f,.23f,1),Muted))
            {
                foreach(var mod in mods)mod.Selected=!mod.Id.StartsWith("rune.",StringComparison.Ordinal);
                activePreset=null;
                Invalidate();
            }
            ImGui.SameLine(0,4);
            if(StyledButton("None##noneMods",new Vector4(.09f,.105f,.135f,1),new Vector4(.15f,.18f,.23f,1),Muted))
            {
                foreach(var mod in mods)mod.Selected=false;
                activePreset=null;
                Invalidate();
            }
        }

        if(skipped.Count>0)
        {
            ColoredWrap(Gold,$"Incomplete comparison ({skipped.Count}) - hover to inspect");
            if(ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                foreach(string line in skipped)ImGui.TextUnformatted(line);
                ImGui.EndTooltip();
            }
        }
    }

    private static void HeroPriceCard(string title,string scope,string value,string subLeft,string subRight,Vector4 accent,float? progressPhase=null)
    {
        var pos=ImGui.GetCursorScreenPos();
        float width=ImGui.GetContentRegionAvail().X;
        float line=ImGui.GetTextLineHeight();
        bool hasSub=subLeft.Length>0 || subRight.Length>0;
        float valScale=ImGui.CalcTextSize(value).X*1.52f<=width-28?1.52f:ImGui.CalcTextSize(value).X*1.25f<=width-28?1.25f:1f;
        float height=line*(1f+valScale+(hasSub?1.05f:0f))+(hasSub?28:22);
        if(width<160)
        {
            ColoredWrap(Muted,title+" / "+scope);
            ColoredWrap(accent,value);
            return;
        }
        var dl=ImGui.GetWindowDrawList();
        uint topBg=ImGui.GetColorU32(new Vector4(.10f,.12f,.16f,1));
        uint botBg=ImGui.GetColorU32(new Vector4(.075f,.088f,.115f,1));
        dl.AddRectFilledMultiColor(pos+new Vector2(1,1),pos+new Vector2(width-1,height-1),topBg,topBg,botBg,botBg);
        dl.AddRect(pos,pos+new Vector2(width,height),ImGui.GetColorU32(new Vector4(accent.X,accent.Y,accent.Z,.32f)),7,ImDrawFlags.None,1f);
        dl.AddRectFilled(pos+new Vector2(1,8),pos+new Vector2(4,height-8),ImGui.GetColorU32(accent),2);

        // Top row: title on left, scope chip on right
        dl.AddText(pos+new Vector2(14,8),ImGui.GetColorU32(Muted),title);
        if(scope.Length>0)
        {
            float sw=ImGui.CalcTextSize(scope).X+12;
            if(14+ImGui.CalcTextSize(title).X+sw+16<width)
            {
                var sp=new Vector2(pos.X+width-sw-10,pos.Y+6);
                dl.AddRectFilled(sp,sp+new Vector2(sw,line+4),ImGui.GetColorU32(new Vector4(accent.X,accent.Y,accent.Z,.14f)),4);
                dl.AddText(sp+new Vector2(6,2),ImGui.GetColorU32(accent),scope);
            }
        }

        // Main hero price
        float valY=pos.Y+line+12;
        dl.AddText(ImGui.GetFont(),line*valScale,new Vector2(pos.X+14,valY),ImGui.GetColorU32(accent),value);

        // Bottom metadata row inside card
        if(hasSub)
        {
            float subY=valY+line*valScale+6;
            dl.AddLine(new Vector2(pos.X+12,subY-3),new Vector2(pos.X+width-12,subY-3),ImGui.GetColorU32(new Vector4(1,1,1,.06f)));
            if(subLeft.Length>0)dl.AddText(new Vector2(pos.X+14,subY),ImGui.GetColorU32(Muted),subLeft);
            if(subRight.Length>0)
            {
                float rw=ImGui.CalcTextSize(subRight).X;
                if(14+ImGui.CalcTextSize(subLeft).X+rw+18<width)
                    dl.AddText(new Vector2(pos.X+width-rw-12,subY),ImGui.GetColorU32(Bright),subRight);
            }
        }

        // Animated gliding progress rail at bottom edge while loading
        if(progressPhase is { } phase)
        {
            float railY=pos.Y+height-3;
            dl.AddRectFilled(new Vector2(pos.X+4,railY),new Vector2(pos.X+width-4,railY+2),ImGui.GetColorU32(new Vector4(1,1,1,.08f)),1);
            float seg=(width-8)*0.30f;
            float x0=pos.X+4+(width-8-seg)*(0.5f-0.5f*MathF.Cos(phase*MathF.PI*2f));
            dl.AddRectFilled(new Vector2(x0,railY),new Vector2(x0+seg,railY+2),ImGui.GetColorU32(accent),1);
        }

        ImGui.Dummy(new Vector2(width,height));
    }

    private void DrawPriceSummary()
    {
        double elapsedSec=Math.Max(0,(Environment.TickCount64-searchStartedAt)/1000.0);
        string dots=(((int)(elapsedSec*3))%3) switch { 0=>".", 1=>"..", _=>"..." };
        if(pending!=null && result==null)
        {
            HeroPriceCard("TRADE SEARCH",$"{elapsedSec:0.0}s",$"Checking listings{dots}","","",Mint,(float)((elapsedSec*0.85)%1.0));
            return;
        }
        if(result!=null)
        {
            var parts=result.Suggestion.Split("   ",2);
            int count=result.ComparableCount;
            int selected=mods.Count(m=>m.Selected);
            int totalNonRune=mods.Count(m=>!m.Id.StartsWith("rune.",StringComparison.Ordinal));
            bool omitted=item?.Rarity is ("Rare" or "Magic") && totalNonRune>0 && selected>0 && selected<totalNonRune;
            string modScope=selected==0?"Base market":omitted?$"{selected} of {totalNonRune} mods":selected==1?"1 mod":$"{selected} mods";
            string modeTag=activePreset switch
            {
                SearchPreset.Exact=>"Exact",
                SearchPreset.Broad=>"Broad",
                SearchPreset.Quick=>"Quick",
                _=>"Custom"
            };
            string scope=mods.Count>0?$"{modScope} | {modeTag}":modScope;
            string title=parts.Length==1?"TRADE SEARCH":parts[0]=="Suggested"?"LOW ASK MEDIAN":parts[0].ToUpperInvariant();
            bool nearbyOnly=count==0 && comparison?.Reference!=null;
            bool strong=count>=5 && skipped.Count==0 && !omitted;
            var accent=nearbyOnly?Gold:strong?Mint:Gold;

            var details=result.Detail.Split("   |   ");
            string subLeft="",subRight="",extraNote="";
            if(details.Length>=2)
            {
                subLeft=result.TotalMatches>0?$"{details[0]} ({result.TotalMatches:N0} matched)":details[0];
                subRight=details[1];
                if(details.Length>2)extraNote=details[2];
            }
            else if(!nearbyOnly)
            {
                subLeft=result.TotalMatches>0?$"{result.Detail} ({result.TotalMatches:N0} matched)":result.Detail;
            }
            HeroPriceCard(title,scope,nearbyOnly?"No exact matches":parts[^1],subLeft,subRight,accent);
            if(extraNote.Length>0)ColoredWrap(Gold,extraNote);
            if(pending!=null)
                ColoredWrap(Mint,$"Checking nearby reference{dots} ({elapsedSec:0.0}s)");

            if(item?.Rarity=="Unique" && mods.Any(m=>m.Selected && m.UsesMaximum))
                ColoredWrap(Muted,$"Blocked hit damage taken: at most {mods.First(m=>m.Selected && m.UsesMaximum).Minimum:0.###}%");
            foreach(var skill in mods.Where(m=>m.Selected && m.ExactLevel && m.Minimum>0))
                ColoredWrap(Muted,$"{skill.SkillName}: level {skill.Minimum:0} only");
            if(item?.Rarity=="Unique" && searchOptions.MatchSockets && searchOptions.MinSockets>0)
                ColoredWrap(Muted,$"At least {searchOptions.MinSockets} sockets. Socketed items may differ.");
            if(item?.Rarity=="Normal")ColoredWrap(Gold,"Normal base only. No Unique modifiers priced.");
            if(item?.Rarity=="Unique" && selected==0)ColoredWrap(Gold,"No rolls compared. Base market only.");

            if(comparison?.Reference is { } reference)
            {
                ImGui.Dummy(new Vector2(0,2));
                var rPos=ImGui.GetCursorScreenPos();
                float rw=ImGui.GetContentRegionAvail().X;
                string refPrice=reference.Suggestion.Replace("Suggested   ","Median ");
                string refTitle=$"Reference  |  {comparison.ReferenceLabel}";
                float line=ImGui.GetTextLineHeight();
                float rh=line*2+16;
                var dl=ImGui.GetWindowDrawList();
                dl.AddRectFilled(rPos,rPos+new Vector2(rw,rh),ImGui.GetColorU32(new Vector4(.11f,.10f,.08f,.95f)),6);
                dl.AddRect(rPos,rPos+new Vector2(rw,rh),ImGui.GetColorU32(new Vector4(.55f,.44f,.22f,.65f)),6);
                dl.AddText(rPos+new Vector2(10,6),ImGui.GetColorU32(Muted),refTitle);
                dl.AddText(rPos+new Vector2(10,line+9),ImGui.GetColorU32(Gold),refPrice);
                ImGui.Dummy(new Vector2(rw,rh));
                if(StyledButton("Open ref##openRef",new Vector4(.12f,.13f,.17f,1),new Vector4(.18f,.20f,.26f,1),Muted))
                    OpenTradeLink(reference.Link);
                ImGui.SameLine(0,5);
                if(StyledButton("Copy ref##copyRef",new Vector4(.12f,.13f,.17f,1),new Vector4(.18f,.20f,.26f,1),Muted))
                {
                    ImGui.SetClipboardText(reference.Link);
                    ShowNotice("Copied reference link.");
                }
            }
            if(comparison?.ReferenceWarning is { } referenceWarning)
                ColoredWrap(Muted,referenceWarning);
        }
        else if(warning=="")
            ColoredWrap(Gold,"Filters changed - click Search.");

        if(item!=null && item.Rarity=="Unique" && market!=null && market.League==league &&
           market.Quotes.TryGetValue(Market.Key(item.Name),out var quote) && quote.Unique &&
           Market.Key(quote.Base)==Market.Key(baseType))
            ColoredWrap(Muted,$"LootValue ref: {market.Convert(quote.Chaos)} ({market.Updated.LocalDateTime:dd MMM HH:mm})");
        if(warning!="")ColoredWrap(Gold,warning);
        if(copyNotice!="" && Environment.TickCount64<copyNoticeUntil)ColoredWrap(Mint,copyNotice);
    }

    private void DrawTradeActions(bool compact)
    {
        if(item==null)return;
        bool dirty=FiltersDirty;
        if(pending==null && dirty)
        {
            if(StyledButton("Search##applyDirty",new Vector4(.14f,.38f,.31f,1),new Vector4(.18f,.48f,.39f,1),Bright,-1))
                Check();
        }
        else if(!compact && pending==null)
        {
            if(StyledButton("Check price##recheck",new Vector4(.14f,.30f,.27f,1),new Vector4(.18f,.40f,.35f,1),Bright,-1))
                Check();
        }

        float avail=ImGui.GetContentRegionAvail().X;
        float openW=84,copyW=52,gap=6;
        float comboW=Math.Max(110,avail-openW-copyW-gap*2);
        ImGui.SetNextItemWidth(comboW);
        if(ImGui.BeginCombo("##listingStatus",TradeStatusName))
        {
            if(compact)quickComboOpen=true;
            foreach(var option in Trade.StatusOptions)
            {
                if(ImGui.Selectable(option.Label,option.Value==preferences.TradeStatus) && option.Value!=preferences.TradeStatus)
                {
                    preferences.TradeStatus=option.Value;
                    SaveSettings();
                    Invalidate();
                    Check();
                }
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine(0,gap);
        ImGui.BeginDisabled(result==null);
        if(StyledButton("Trade##openTrade",new Vector4(.22f,.18f,.11f,1),new Vector4(.33f,.26f,.15f,1),Gold,openW) && result!=null)
            OpenTradeLink(result.Link);
        ImGui.SameLine(0,gap);
        if(StyledButton("Copy##copyTrade",new Vector4(.12f,.135f,.175f,1),new Vector4(.18f,.205f,.26f,1),Bright,copyW) && result!=null)
        {
            ImGui.SetClipboardText(result.Link);
            ShowNotice("Copied official Trade link.");
        }
        ImGui.EndDisabled();
    }

    private void DrawListingsTable(float maxHeight)
    {
        if(result==null || result.Offers.Length==0)return;
        var offers=result.Offers;
        ImGui.Spacing();
        string header=result.TotalMatches>offers.Length
            ? $"Listings ({offers.Length} of {result.TotalMatches:N0})"
            : $"Listings ({offers.Length})";
        ImGui.TextColored(GoldDim,header);

        var boxStart=ImGui.GetCursorScreenPos();
        float boxW=ImGui.GetContentRegionAvail().X;
        float estH=offers.Length*(ImGui.GetTextLineHeight()+9)+28;
        bool scroll=estH>maxHeight;
        ImGui.PushStyleColor(ImGuiCol.ChildBg,PanelBg);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding,6);
        if(scroll)ImGui.BeginChild("##OffersScroll",new Vector2(0,maxHeight),ImGuiChildFlags.None);
        if(ImGui.BeginTable("##offers",4,ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerH|ImGuiTableFlags.PadOuterX|ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Price",ImGuiTableColumnFlags.WidthFixed,106);
            ImGui.TableSetupColumn("iLvl",ImGuiTableColumnFlags.WidthFixed,36);
            ImGui.TableSetupColumn("Seller",ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Age",ImGuiTableColumnFlags.WidthFixed,42);
            ImGui.TableHeadersRow();
            foreach(var o in offers)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                string priceText=$"{o.Amount:0.####} {o.Unit}"+(o.Corrupted?" [C]":"");
                ImGui.TextColored(CurrencyColor(o.Unit,o.Corrupted),priceText);
                ImGui.TableNextColumn();
                ImGui.TextColored(Muted,o.ItemLevel>0?o.ItemLevel.ToString():"-");
                ImGui.TableNextColumn();
                ImGui.TextColored(Muted,o.Seller);
                ImGui.TableNextColumn();
                ImGui.TextColored(Subtle,Pricing.FormatAge(o.Indexed));
            }
            ImGui.EndTable();
        }
        if(scroll)ImGui.EndChild();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor();

        var boxEnd=new Vector2(boxStart.X+boxW,ImGui.GetItemRectMax().Y+1);
        if(boxEnd.Y>boxStart.Y+8)
            ImGui.GetWindowDrawList().AddRect(boxStart,boxEnd,ImGui.GetColorU32(PanelBorder),6);
    }
}
