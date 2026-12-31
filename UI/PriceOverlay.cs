using System.Diagnostics;
using System.Numerics;
using ImGuiNET;

namespace Poe2Market;

public sealed partial class Poe2MarketCore
{
    // PoE2 native HUD dark obsidian + antique gold + emerald palette
    private static readonly Vector4 Gold=new(.93f,.76f,.42f,1);
    private static readonly Vector4 GoldMid=new(.70f,.55f,.27f,1);
    private static readonly Vector4 GoldDim=new(.52f,.42f,.24f,1);
    private static readonly Vector4 Mint=new(.33f,.88f,.66f,1);
    private static readonly Vector4 Muted=new(.55f,.59f,.66f,1);
    private static readonly Vector4 Subtle=new(.38f,.42f,.49f,1);
    private static readonly Vector4 Coral=new(.92f,.42f,.40f,1);
    private static readonly Vector4 Bright=new(.94f,.95f,.97f,1);
    private static readonly Vector4 ExaltBlue=new(.61f,.75f,.97f,1);
    private static readonly Vector4 PanelBg=new(.072f,.084f,.114f,1);
    private static readonly Vector4 PanelBgHover=new(.095f,.110f,.148f,1);
    private static readonly Vector4 PanelBorder=new(.28f,.24f,.18f,.70f);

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
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(12,10));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding,10);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize,1);
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding,5);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding,new Vector2(7,4));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(6,5));
        ImGui.PushStyleVar(ImGuiStyleVar.CellPadding,new Vector2(6,4));
        ImGui.PushStyleColor(ImGuiCol.WindowBg,new Vector4(.044f,.052f,.072f,.975f));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.56f,.44f,.25f,.62f));
        ImGui.PushStyleColor(ImGuiCol.Separator,new Vector4(.20f,.21f,.25f,.8f));
        ImGui.PushStyleColor(ImGuiCol.FrameBg,new Vector4(.085f,.098f,.132f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgHovered,new Vector4(.13f,.15f,.20f,1));
        ImGui.PushStyleColor(ImGuiCol.FrameBgActive,new Vector4(.17f,.20f,.26f,1));
        ImGui.PushStyleColor(ImGuiCol.Button,new Vector4(.11f,.13f,.17f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered,new Vector4(.16f,.19f,.25f,1));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive,new Vector4(.21f,.25f,.32f,1));
        ImGui.PushStyleColor(ImGuiCol.Header,new Vector4(.12f,.14f,.18f,1));
        ImGui.PushStyleColor(ImGuiCol.HeaderHovered,new Vector4(.23f,.20f,.14f,.72f));
        ImGui.PushStyleColor(ImGuiCol.HeaderActive,new Vector4(.28f,.24f,.16f,.85f));
        ImGui.PushStyleColor(ImGuiCol.Text,Bright);
        ImGui.PushStyleColor(ImGuiCol.CheckMark,Gold);
        ImGui.PushStyleColor(ImGuiCol.TitleBgActive,new Vector4(.09f,.10f,.13f,1));
        ImGui.PushStyleColor(ImGuiCol.TableRowBg,new Vector4(0,0,0,0));
        ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt,new Vector4(1,1,1,.025f));
        ImGui.PushStyleColor(ImGuiCol.TableHeaderBg,new Vector4(.060f,.072f,.100f,1));
        ImGui.PushStyleColor(ImGuiCol.TableBorderLight,new Vector4(1,1,1,.045f));
        ImGui.PushStyleColor(ImGuiCol.PopupBg,new Vector4(.065f,.075f,.100f,.99f));
    }

    private static void PopMarketStyle()
    {
        ImGui.PopStyleColor(20);
        ImGui.PopStyleVar(7);
    }

    private static void TextCol(Vector4 color,string value)
    {
        ImGui.PushStyleColor(ImGuiCol.Text,color);
        ImGui.TextUnformatted(value);
        ImGui.PopStyleColor();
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

    private static void DrawGoldDivider()
    {
        var pos=ImGui.GetCursorScreenPos();
        float w=ImGui.GetContentRegionAvail().X;
        if(w>16)
        {
            var dl=ImGui.GetWindowDrawList();
            float mid=pos.X+w*0.5f;
            uint clear=ImGui.GetColorU32(new Vector4(.70f,.55f,.27f,0));
            uint gold=ImGui.GetColorU32(new Vector4(.70f,.55f,.27f,.48f));
            dl.AddRectFilledMultiColor(pos,new Vector2(mid,pos.Y+1),clear,gold,gold,clear);
            dl.AddRectFilledMultiColor(new Vector2(mid,pos.Y),new Vector2(pos.X+w,pos.Y+1),gold,clear,clear,gold);
        }
        ImGui.Dummy(new Vector2(0,3));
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
        "Unique"  =>(new Vector4(.96f,.59f,.28f,1), new Vector4(.26f,.13f,.06f,.96f), new Vector4(.09f,.06f,.05f,.96f), new Vector4(.76f,.41f,.18f,.62f)),
        "Rare"    =>(new Vector4(.96f,.83f,.47f,1), new Vector4(.24f,.19f,.08f,.96f), new Vector4(.08f,.07f,.06f,.96f), new Vector4(.70f,.55f,.27f,.58f)),
        "Magic"   =>(new Vector4(.56f,.74f,1f,1),   new Vector4(.09f,.14f,.25f,.96f), new Vector4(.06f,.08f,.12f,.96f), new Vector4(.34f,.50f,.80f,.62f)),
        "Currency"=>(new Vector4(.86f,.76f,.56f,1), new Vector4(.20f,.17f,.11f,.96f), new Vector4(.08f,.075f,.06f,.96f), new Vector4(.58f,.48f,.31f,.60f)),
        "Gem"     =>(new Vector4(.30f,.82f,.76f,1), new Vector4(.07f,.19f,.18f,.96f), new Vector4(.05f,.09f,.10f,.96f), new Vector4(.24f,.58f,.54f,.62f)),
        _         =>(new Vector4(.82f,.85f,.90f,1), new Vector4(.13f,.145f,.175f,.96f), new Vector4(.07f,.08f,.10f,.96f), new Vector4(.34f,.37f,.43f,.58f))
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

    private string ResolveCurrentIconUrl()
    {
        if(item==null)return "";
        var trend=Trends.Lookup(league,item,baseType);
        if(trend!=null && !string.IsNullOrEmpty(trend.IconUrl))return trend.IconUrl;
        if(result!=null)
            foreach(var o in result.Offers)
                if(!string.IsNullOrEmpty(o.IconUrl))return o.IconUrl;
        return "";
    }

    private void DrawItemBanner()
    {
        if(item==null)return;
        var (textCol,topBg,botBg,borderCol)=RarityTheme(item.Rarity);
        string subtitle=baseType=="" || item.Name.Equals(baseType,StringComparison.OrdinalIgnoreCase)
            ? item.Rarity : $"{item.Rarity}  /  {baseType}";
        if(!string.IsNullOrEmpty(identifiedNote))subtitle+=$"  ({identifiedNote})";

        var badges=new List<(string Label,Vector4 Color)>();
        if(!string.IsNullOrEmpty(item.Language) && item.Language!="en")badges.Add((item.Language.ToUpperInvariant(),Mint));
        if(item.Quantity>1)badges.Add(($"x{item.Quantity}",Gold));
        if(item.ItemLevel>0)badges.Add(($"iLvl {item.ItemLevel}",Muted));
        if(item.AugmentSockets>0)badges.Add(($"{item.AugmentSockets}S",ExaltBlue));
        if(item.Corrupted)badges.Add(("Corrupted",Coral));

        var pos=ImGui.GetCursorScreenPos();
        float width=ImGui.GetContentRegionAvail().X;
        float line=ImGui.GetTextLineHeight();
        float height=line*2.25f+18;
        var dl=ImGui.GetWindowDrawList();
        uint cTop=ImGui.GetColorU32(topBg), cBot=ImGui.GetColorU32(botBg), cBorder=ImGui.GetColorU32(borderCol);

        dl.AddRectFilledMultiColor(pos+new Vector2(1,1),pos+new Vector2(Math.Max(2,width-1),height-1),cTop,cTop,cBot,cBot);
        dl.AddRect(pos,pos+new Vector2(width,height),cBorder,7,ImDrawFlags.None,1.1f);
        dl.AddRectFilled(pos+new Vector2(1,6),pos+new Vector2(4,height-6),ImGui.GetColorU32(textCol),2);

        float textLeft=13;
        if(preferences.ShowIcons && iconCache!=null)
        {
            string iconUrl=ResolveCurrentIconUrl();
            if(iconCache.TryGet(iconUrl,out nint tex,out uint iw,out uint ih))
            {
                float box=height-12;
                var framePos=new Vector2(pos.X+9,pos.Y+6);
                dl.AddRectFilled(framePos,framePos+new Vector2(box,box),ImGui.GetColorU32(new Vector4(.03f,.04f,.06f,.65f)),5);
                dl.AddRect(framePos,framePos+new Vector2(box,box),cBorder,5);
                float inner=box-4;
                float aspect=iw/(float)Math.Max(1u,ih);
                float drawW=aspect>=1?inner:inner*aspect;
                float drawH=aspect>=1?inner/aspect:inner;
                var iconPos=framePos+new Vector2((box-drawW)*0.5f,(box-drawH)*0.5f);
                dl.AddImage(tex,iconPos,iconPos+new Vector2(drawW,drawH));
                textLeft=16+box;
            }
        }

        bool clip=width>textLeft+16;
        if(clip)dl.PushClipRect(pos+new Vector2(2,0),pos+new Vector2(width-8,height),true);
        float nameScale=ImGui.CalcTextSize(item.Name).X*1.16f<=width-textLeft-12?1.16f:1f;
        dl.AddText(ImGui.GetFont(),line*nameScale,pos+new Vector2(textLeft,7),ImGui.GetColorU32(textCol),item.Name);
        dl.AddText(pos+new Vector2(textLeft,line*1.16f+10),ImGui.GetColorU32(Muted),subtitle);

        float subEnd=textLeft+ImGui.CalcTextSize(subtitle).X+10;
        float rx=width-9;
        for(int i=badges.Count-1;i>=0;i--)
        {
            var (bText,bCol)=badges[i];
            float bw=ImGui.CalcTextSize(bText).X+10;
            if(rx-bw<subEnd)break;
            var bp=new Vector2(pos.X+rx-bw,pos.Y+line*1.16f+8);
            dl.AddRectFilled(bp,bp+new Vector2(bw,line+4),ImGui.GetColorU32(new Vector4(.03f,.04f,.06f,.72f)),4);
            dl.AddText(bp+new Vector2(5,2),ImGui.GetColorU32(bCol),bText);
            rx-=bw+4;
        }
        if(clip)dl.PopClipRect();
        ImGui.Dummy(new Vector2(width,height));
    }

    private void DrawUnidentifiedCandidates()
    {
        if(item==null || !item.Unidentified || uniqueCandidates.Count<=1)return;
        ImGui.Spacing();
        TextCol(Gold,"Unidentified Unique - click to price:");
        foreach(var c in uniqueCandidates.Take(5))
        {
            string priceStr=c.Divines>=1?$"{c.Divines:0.##} div":c.Chaos>0?$"{c.Chaos:0.#} c":"?";
            bool selected=item.Name.Equals(c.Name,StringComparison.OrdinalIgnoreCase);
            if(StyledButton($"{c.Name}  ({priceStr})##cand_{c.Name}",
                selected?new Vector4(.22f,.17f,.10f,1):new Vector4(.09f,.105f,.14f,1),
                new Vector4(.25f,.20f,.12f,1),selected?Gold:Bright,-1))
                SelectUniqueCandidate(c.Name);
        }
    }

    private static void DrawAreaSparkline(ImDrawListPtr dl,float cx,float cy,float chartW,float chartH,float[] pts,Vector4 col)
    {
        if(pts.Length<2 || chartW<24)return;
        float minV=pts.Min(),maxV=pts.Max();
        float span=Math.Max(0.001f,maxV-minV);
        uint lineCol=ImGui.GetColorU32(col);
        uint topFill=ImGui.GetColorU32(new Vector4(col.X,col.Y,col.Z,.22f));
        uint botFill=ImGui.GetColorU32(new Vector4(col.X,col.Y,col.Z,0f));
        float baseY=cy+chartH;
        Vector2 prev=default;
        for(int i=0;i<pts.Length;i++)
        {
            float px=cx+(chartW*i/(pts.Length-1));
            float py=cy+chartH-((pts[i]-minV)/span*chartH);
            var cur=new Vector2(px,py);
            if(i>0)
            {
                dl.AddQuadFilled(prev,cur,new Vector2(cur.X,baseY),new Vector2(prev.X,baseY),topFill);
                dl.AddLine(prev,cur,lineCol,1.8f);
            }
            prev=cur;
        }
        // Subtle baseline fade
        dl.AddLine(new Vector2(cx,baseY),new Vector2(cx+chartW,baseY),botFill,1f);
        dl.AddCircleFilled(prev,2.6f,lineCol);
    }

    private void DrawTrendCard()
    {
        if(item==null)return;
        var trend=Trends.Lookup(league,item,baseType);
        Quote? lootQuote=null;
        if(market!=null && market.League==league && market.Quotes.TryGetValue(Market.Key(item.Name),out var q) &&
           (!q.Unique || Market.Key(q.Base)==Market.Key(baseType)))
            lootQuote=q;
        if(trend==null && lootQuote==null)return;

        var pos=ImGui.GetCursorScreenPos();
        float width=ImGui.GetContentRegionAvail().X;
        float line=ImGui.GetTextLineHeight();
        bool hasSpark=trend!=null && trend.Points.Length>=2;
        bool hasStack=item.Quantity>1 && (trend!=null || lootQuote!=null);
        float height=line*(hasStack?2.85f:2.05f)+14;
        var dl=ImGui.GetWindowDrawList();
        dl.AddRectFilled(pos,pos+new Vector2(width,height),ImGui.GetColorU32(PanelBg),6);
        dl.AddRect(pos,pos+new Vector2(width,height),ImGui.GetColorU32(PanelBorder),6);

        var rates=EffectiveRates();
        double unitDiv=trend?.Divines ?? (lootQuote!=null && rates?.Divine>0?lootQuote.Chaos/rates.Divine:0);
        double unitChaos=trend!=null && trend.Chaos>0?trend.Chaos:(lootQuote?.Chaos ?? (rates?.Divine>0?unitDiv*rates.Divine:0));
        string priceLabel=unitDiv>=1?$"{unitDiv:0.##} div" + (unitChaos>0?$"  ({unitChaos:0.#} c)":"")
            : unitChaos>0?$"{unitChaos:0.##} chaos" : $"{unitDiv:0.####} div";
        string sourceTag=trend!=null?"poe.ninja":"LootValue";
        dl.AddText(pos+new Vector2(10,5),ImGui.GetColorU32(Subtle),sourceTag);
        dl.AddText(pos+new Vector2(10,line+7),ImGui.GetColorU32(Gold),priceLabel);

        if(hasStack)
        {
            double stackDiv=unitDiv*item.Quantity;
            double stackChaos=unitChaos*item.Quantity;
            string stackText=stackDiv>=1?$"Stack x{item.Quantity}: {stackDiv:0.##} div ({stackChaos:0.#} c)"
                : $"Stack x{item.Quantity}: {stackChaos:0.##} chaos";
            dl.AddText(pos+new Vector2(10,line*2+9),ImGui.GetColorU32(Mint),stackText);
        }

        if(trend!=null)
        {
            bool up=trend.ChangePercent>=0;
            var chCol=up?Mint:Coral;
            string chText=$"{(up?"+":"")}{trend.ChangePercent:0.#}% 7d";
            float chW=ImGui.CalcTextSize(chText).X;
            dl.AddText(new Vector2(pos.X+width-chW-10,pos.Y+5),ImGui.GetColorU32(chCol),chText);

            if(hasSpark && width>230)
            {
                float chartW=Math.Min(108,width*0.28f);
                float chartH=line*1.35f;
                DrawAreaSparkline(dl,pos.X+width-chartW-10,pos.Y+line+8,chartW,chartH,trend.Points,chCol);
            }
        }
        ImGui.Dummy(new Vector2(width,height));
    }

    private void DrawQuickCard()
    {
        var size=ImGui.GetIO().DisplaySize;
        if(size.X<64 || size.Y<64)return;
        float width=Math.Min(440,size.X-16);
        if(!quickPositioned)
        {
            bool openLeft=anchor.X>size.X*0.48f;
            float x=openLeft?anchor.X-width-24:anchor.X+24;
            if(x<10)x=anchor.X+24;
            if(x+width>size.X-10)x=size.X-width-10;
            float y=Math.Clamp(anchor.Y-90,10,Math.Max(10,size.Y-580));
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

            // Compact top bar
            float closeW=22;
            float rowStart=ImGui.GetCursorPosX();
            float rowWidth=ImGui.GetContentRegionAvail().X;
            TextCol(Gold,"POE2MARKET");
            if(!string.IsNullOrWhiteSpace(league))
            {
                ImGui.SameLine(0,6);
                TextCol(Subtle,"|");
                ImGui.SameLine(0,6);
                TextCol(Muted,league);
            }
            int rlWait=Pricing.RateLimitWaitSeconds();
            if(rlWait>0)
            {
                ImGui.SameLine(0,8);
                TextCol(Coral,$"Wait {rlWait}s");
            }
            ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(),rowStart+rowWidth-closeW));
            if(StyledButton("x##CloseQuick",new Vector4(.10f,.11f,.15f,.9f),new Vector4(.60f,.19f,.19f,1),Muted,closeW))
            {
                CloseQuick(restoreGame:true);
                return;
            }

            // 1. Item Header Banner (with real PoE icon)
            DrawItemBanner();
            DrawUnidentifiedCandidates();

            // 2. Price-First Hero Card + poe.ninja Trend (instant 0.2s glance!)
            DrawPriceSummary();
            DrawTrendCard();

            // 3. Preset Bar + Clickable Mod Strips
            if(item!=null && (!item.IsCurrencyLike || item.Rarity=="Gem"))
            {
                DrawPresetBar();
                DrawInteractiveFilters(compact:true);
            }

            // 4. Ornamental Gold Divider + 1-Row Micro Toolbar + Listings
            DrawGoldDivider();
            DrawTradeActions(compact:true);
            DrawListingsTable(maxHeight:168);

            // 5. Minimal Footer
            ImGui.Dummy(new Vector2(0,2));
            var dotPos=ImGui.GetCursorScreenPos()+new Vector2(4,ImGui.GetTextLineHeight()*0.52f);
            ImGui.GetWindowDrawList().AddCircleFilled(dotPos,3f,ImGui.GetColorU32(quickInteracted?Mint:Subtle));
            ImGui.SetCursorPosX(ImGui.GetCursorPosX()+12);
            float winBtnW=54;
            string hint=quickInteracted?"Pinned  |  Click mod to toggle  |  Esc to close":"Hover to pin  |  Esc or click outside";
            TextCol(Subtle,hint);
            if(rowWidth>ImGui.CalcTextSize(hint).X+winBtnW+24)
            {
                ImGui.SameLine(rowStart+rowWidth-winBtnW);
                if(StyledButton("Window##openWin",new Vector4(.09f,.105f,.14f,1),new Vector4(.15f,.18f,.24f,1),Muted,winBtnW))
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
        if(item==null || (mods.Count==0 && item.Rarity!="Normal"))return;
        bool showBase=item.Rarity is ("Normal" or "Magic" or "Rare") && !item.IsTablet;
        var trackPos=ImGui.GetCursorScreenPos();
        float avail=ImGui.GetContentRegionAvail().X;
        float pad=3,gap=3;
        float btnH=ImGui.GetFrameHeight();
        var dl=ImGui.GetWindowDrawList();
        dl.AddRectFilled(trackPos,trackPos+new Vector2(avail,btnH+pad*2),ImGui.GetColorU32(new Vector4(.055f,.063f,.090f,1)),7);
        dl.AddRect(trackPos,trackPos+new Vector2(avail,btnH+pad*2),ImGui.GetColorU32(PanelBorder),7);

        ImGui.SetCursorScreenPos(trackPos+new Vector2(pad,pad));
        int cols=showBase?4:3;
        float btnW=(avail-pad*2-gap*(cols-1))/cols;
        DrawPresetSegment("Quick##preset",SearchPreset.Quick,btnW,new Vector4(.14f,.19f,.28f,1),ExaltBlue);
        ImGui.SameLine(0,gap);
        DrawPresetSegment("Exact 100%##preset",SearchPreset.Exact,btnW,new Vector4(.10f,.30f,.24f,1),Mint);
        ImGui.SameLine(0,gap);
        DrawPresetSegment("Broad -15%##preset",SearchPreset.Broad,btnW,new Vector4(.27f,.21f,.10f,1),Gold);
        if(showBase)
        {
            ImGui.SameLine(0,gap);
            DrawPresetSegment("Base##preset",SearchPreset.Base,btnW,new Vector4(.20f,.14f,.26f,1),new Vector4(.76f,.62f,.95f,1));
        }
        ImGui.SetCursorScreenPos(new Vector2(trackPos.X,trackPos.Y+btnH+pad*2));
        ImGui.Dummy(new Vector2(0,0));
    }

    private void DrawPresetSegment(string label,SearchPreset preset,float width,Vector4 activeBg,Vector4 accent)
    {
        bool active=activePreset==preset;
        var pos=ImGui.GetCursorScreenPos();
        var bg=active?activeBg:new Vector4(0,0,0,0);
        var hover=active?activeBg+new Vector4(.04f,.05f,.05f,0):new Vector4(.13f,.15f,.20f,.85f);
        if(StyledButton(label,bg,hover,active?Bright:Muted,width))
            SelectPresetAndSearch(preset);
        if(active)
        {
            float h=ImGui.GetItemRectSize().Y;
            ImGui.GetWindowDrawList().AddRectFilled(
                new Vector2(pos.X+7,pos.Y+h-2),
                new Vector2(pos.X+width-7,pos.Y+h),
                ImGui.GetColorU32(accent),1);
        }
    }

    private void DrawInteractiveFilters(bool compact)
    {
        if(item==null)return;

        // Compact filter chips bar: Corrupted + iLvl + Sockets + All/None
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
            CorruptedOption.NotCorrupted=>(new Vector4(.10f,.24f,.20f,1), new Vector4(.14f,.31f,.26f,1), Mint),
            CorruptedOption.Corrupted   =>(new Vector4(.34f,.12f,.13f,1), new Vector4(.44f,.16f,.17f,1), Coral),
            _                           =>(new Vector4(.09f,.105f,.14f,1), new Vector4(.14f,.16f,.21f,1), Muted)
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
        float usedW=ImGui.CalcTextSize(corrLabel).X+20;

        var ilvlProp=searchOptions.Properties.FirstOrDefault(p=>p.Field=="ilvl");
        if(ilvlProp!=null)
        {
            ImGui.SameLine(0,5);
            string ilvlLbl=$"iLvl >= {ilvlProp.Minimum:0}";
            bool on=ilvlProp.Selected;
            if(StyledButton(ilvlLbl+"##chipIlvl",
                on?new Vector4(.14f,.21f,.32f,1):new Vector4(.09f,.105f,.14f,1),
                on?new Vector4(.18f,.27f,.40f,1):new Vector4(.14f,.16f,.21f,1),
                on?ExaltBlue:Muted))
            {
                ilvlProp.Selected=!on;
                activePreset=null;
                Invalidate();
            }
            usedW+=ImGui.CalcTextSize(ilvlLbl).X+22;
        }
        if(item.AugmentSockets>0)
        {
            ImGui.SameLine(0,5);
            string sockLbl=$"{item.AugmentSockets}S+";
            bool on=searchOptions.MatchSockets;
            if(StyledButton(sockLbl+"##sock",
                on?new Vector4(.14f,.21f,.32f,1):new Vector4(.09f,.105f,.14f,1),
                on?new Vector4(.18f,.27f,.40f,1):new Vector4(.14f,.16f,.21f,1),
                on?ExaltBlue:Muted))
            {
                searchOptions.MatchSockets=!on;
                searchOptions.MinSockets=item.AugmentSockets;
                activePreset=null;
                Invalidate();
            }
            usedW+=ImGui.CalcTextSize(sockLbl).X+22;
        }
        if(mods.Count>0)
        {
            float toolsW=ImGui.CalcTextSize("All").X+ImGui.CalcTextSize("None").X+32;
            if(pillRowWidth>usedW+toolsW+10)ImGui.SameLine(pillStart+pillRowWidth-toolsW);
            else ImGui.SameLine(0,6);
            if(StyledButton("All##allMods",new Vector4(.08f,.095f,.125f,1),new Vector4(.14f,.17f,.22f,1),Muted))
            {
                foreach(var mod in mods)mod.Selected=!mod.Id.StartsWith("rune.",StringComparison.Ordinal) && (!mod.IsPseudo || mod.IsUsesRemaining);
                activePreset=null;
                Invalidate();
            }
            ImGui.SameLine(0,4);
            if(StyledButton("None##noneMods",new Vector4(.08f,.095f,.125f,1),new Vector4(.14f,.17f,.22f,1),Muted))
            {
                foreach(var mod in mods)mod.Selected=false;
                activePreset=null;
                Invalidate();
            }
        }

        // Combined scrollable strip list for Equipment Stats (non-iLvl) + Modifiers
        var equipProps=searchOptions.Properties.Where(p=>p.Field!="ilvl").ToList();
        int totalRows=equipProps.Count+mods.Count;
        if(totalRows>0)
        {
            float rowEst=ImGui.GetFrameHeight()+7;
            float maxH=compact?192:250;
            float listH=Math.Min(maxH,totalRows*rowEst+8);
            bool scroll=totalRows*rowEst+8>maxH;
            if(scroll)ImGui.BeginChild("##ModScroll",new Vector2(0,listH),ImGuiChildFlags.None);

            for(int i=0;i<equipProps.Count;i++)
            {
                var p=equipProps[i];
                ImGui.PushID("ep"+i);
                string statText=$"{p.Label}: {(p.Decimals?$"{p.Value:0.##}":$"{p.Value:0}")}";
                if(DrawFilterStrip("STAT",statText,ref p.Selected,ref p.Minimum,hasNumeric:true,rollPct:-1,Mint,Mint))
                {
                    activePreset=null;
                    Invalidate();
                }
                ImGui.PopID();
            }

            for(int i=0;i<mods.Count;i++)
            {
                var m=mods[i];
                ImGui.PushID("md"+i);
                string badge=m.IsUsesRemaining?"USES"
                    :m.IsPseudo?"SUM"
                    :m.BadgeText();
                Vector4 barCol=m.IsUsesRemaining?Mint:m.IsPseudo?ExaltBlue:Gold;
                Vector4 badgeCol=m.IsUsesRemaining || m.RollPercent>=90?Mint:m.IsPseudo?ExaltBlue:GoldMid;
                string text=m.UsesMaximum?"Max: "+m.Label:m.ExactLevel?"Exact: "+m.Label:m.Label;
                bool hasNum=m.Roll>0 || m.UsesMaximum || m.ExactLevel;
                if(DrawFilterStrip(badge,text,ref m.Selected,ref m.Minimum,hasNum,m.RollPercent,barCol,badgeCol))
                {
                    activePreset=null;
                    Invalidate();
                }
                ImGui.PopID();
            }

            if(scroll)ImGui.EndChild();
        }
        else if(item.Rarity!="Normal")
            ColoredWrap(Muted,"No comparable modifiers matched.");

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

    private static bool DrawFilterStrip(string badge,string text,ref bool selected,ref double minimum,bool hasNumeric,int rollPct,Vector4 barColor,Vector4 badgeColor)
    {
        bool changed=false;
        float width=ImGui.GetContentRegionAvail().X;
        float inputW=selected && hasNumeric?62:0;
        float rowH=ImGui.GetFrameHeight()+4;
        var pos=ImGui.GetCursorScreenPos();
        var dl=ImGui.GetWindowDrawList();

        // Clickable left/body zone toggles selection
        float clickW=Math.Max(40,width-(inputW>0?inputW+8:0));
        ImGui.InvisibleButton("##toggle",new Vector2(clickW,rowH));
        bool hovered=ImGui.IsItemHovered();
        if(ImGui.IsItemClicked())
        {
            selected=!selected;
            changed=true;
        }

        // Strip background & glowing left indicator bar
        var bgCol=hovered?PanelBgHover:PanelBg;
        dl.AddRectFilled(pos,pos+new Vector2(width,rowH),ImGui.GetColorU32(bgCol),5);
        uint borderCol=ImGui.GetColorU32(selected
            ? new Vector4(barColor.X,barColor.Y,barColor.Z,.26f)
            : new Vector4(1,1,1,hovered?.10f:.04f));
        dl.AddRect(pos,pos+new Vector2(width,rowH),borderCol,5);
        if(selected)
        {
            dl.AddRectFilled(pos+new Vector2(1,3),pos+new Vector2(4,rowH-3),ImGui.GetColorU32(barColor),2);
            if(rollPct>0)
            {
                float meterW=Math.Max(6,(width-6)*(Math.Clamp(rollPct,0,100)/100f));
                dl.AddRectFilled(new Vector2(pos.X+4,pos.Y+rowH-2),new Vector2(pos.X+4+meterW,pos.Y+rowH-0.5f),
                    ImGui.GetColorU32(new Vector4(barColor.X,barColor.Y,barColor.Z,.45f)),1);
            }
        }

        // Badge + truncated mod text inside clip rect
        float tx=pos.X+9;
        float ty=pos.Y+(rowH-ImGui.GetTextLineHeight())*0.5f;
        float textMaxX=pos.X+clickW-4;
        if(textMaxX>tx+8)
        {
            dl.PushClipRect(new Vector2(pos.X+5,pos.Y),new Vector2(textMaxX,pos.Y+rowH),true);
            if(badge.Length>0)
            {
                float bw=ImGui.CalcTextSize(badge).X+8;
                var bp=new Vector2(tx,pos.Y+3);
                dl.AddRectFilled(bp,bp+new Vector2(bw,rowH-6),ImGui.GetColorU32(new Vector4(0,0,0,.45f)),3);
                dl.AddText(new Vector2(tx+4,ty),ImGui.GetColorU32(selected?badgeColor:Subtle),badge);
                tx+=bw+6;
            }
            dl.AddText(new Vector2(tx,ty),ImGui.GetColorU32(selected?Bright:Subtle),text);
            dl.PopClipRect();
        }
        if(hovered && ImGui.CalcTextSize(text).X>textMaxX-tx)
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(340);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }

        // Compact numeric input on right when selected
        if(selected && hasNumeric)
        {
            ImGui.SetCursorScreenPos(new Vector2(pos.X+width-inputW-4,pos.Y+2));
            ImGui.SetNextItemWidth(inputW);
            ImGui.PushStyleColor(ImGuiCol.Text,Gold);
            if(ImGui.InputDouble("##min",ref minimum,0,0,"%.6g"))
                changed=true;
            ImGui.PopStyleColor();
            if(!double.IsFinite(minimum) || minimum<0)minimum=0;
            ImGui.SetCursorScreenPos(new Vector2(pos.X,pos.Y+rowH+3));
            ImGui.Dummy(Vector2.Zero);
        }
        else
        {
            ImGui.SetCursorScreenPos(new Vector2(pos.X,pos.Y+rowH+3));
            ImGui.Dummy(Vector2.Zero);
        }
        return changed;
    }

    private static void HeroPriceCard(string title,string scope,string value,string subLeft,string subRight,Vector4 accent,float? progressPhase=null)
    {
        var pos=ImGui.GetCursorScreenPos();
        float width=ImGui.GetContentRegionAvail().X;
        float line=ImGui.GetTextLineHeight();
        bool hasSub=subLeft.Length>0 || subRight.Length>0;
        float valScale=ImGui.CalcTextSize(value).X*1.58f<=width-28?1.58f:ImGui.CalcTextSize(value).X*1.28f<=width-28?1.28f:1f;
        float height=line*(1f+valScale+(hasSub?1.05f:0f))+(hasSub?26:20);
        if(width<160)
        {
            ColoredWrap(Muted,title+" / "+scope);
            ColoredWrap(accent,value);
            return;
        }
        var dl=ImGui.GetWindowDrawList();
        uint topBg=ImGui.GetColorU32(new Vector4(.105f,.128f,.172f,1));
        uint botBg=ImGui.GetColorU32(new Vector4(.068f,.080f,.110f,1));
        dl.AddRectFilledMultiColor(pos+new Vector2(1,1),pos+new Vector2(width-1,height-1),topBg,topBg,botBg,botBg);
        dl.AddRect(pos,pos+new Vector2(width,height),ImGui.GetColorU32(new Vector4(accent.X,accent.Y,accent.Z,.36f)),7,ImDrawFlags.None,1f);
        dl.AddRectFilled(pos+new Vector2(1,7),pos+new Vector2(4,height-7),ImGui.GetColorU32(accent),2);

        dl.AddText(pos+new Vector2(13,7),ImGui.GetColorU32(Muted),title);
        if(scope.Length>0)
        {
            float sw=ImGui.CalcTextSize(scope).X+12;
            if(13+ImGui.CalcTextSize(title).X+sw+16<width)
            {
                var sp=new Vector2(pos.X+width-sw-9,pos.Y+5);
                dl.AddRectFilled(sp,sp+new Vector2(sw,line+4),ImGui.GetColorU32(new Vector4(accent.X,accent.Y,accent.Z,.14f)),4);
                dl.AddText(sp+new Vector2(6,2),ImGui.GetColorU32(accent),scope);
            }
        }

        float valY=pos.Y+line+10;
        dl.AddText(ImGui.GetFont(),line*valScale,new Vector2(pos.X+13,valY),ImGui.GetColorU32(accent),value);

        if(hasSub)
        {
            float subY=valY+line*valScale+5;
            dl.AddLine(new Vector2(pos.X+12,subY-3),new Vector2(pos.X+width-12,subY-3),ImGui.GetColorU32(new Vector4(1,1,1,.06f)));
            if(subLeft.Length>0)dl.AddText(new Vector2(pos.X+13,subY),ImGui.GetColorU32(Muted),subLeft);
            if(subRight.Length>0)
            {
                float rw=ImGui.CalcTextSize(subRight).X;
                if(13+ImGui.CalcTextSize(subLeft).X+rw+18<width)
                    dl.AddText(new Vector2(pos.X+width-rw-11,subY),ImGui.GetColorU32(Bright),subRight);
            }
        }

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
            int totalReal=mods.Count(m=>!m.Id.StartsWith("rune.",StringComparison.Ordinal) && (!m.IsPseudo || m.IsUsesRemaining));
            bool omitted=item?.Rarity is ("Rare" or "Magic") && activePreset!=SearchPreset.Base && totalReal>0 && selected>0 && selected<totalReal && !mods.Any(m=>m.Selected && m.IsPseudo && !m.IsUsesRemaining);
            var gemLevel=searchOptions.Properties.FirstOrDefault(p=>p.Field=="gem_level" && p.Selected && p.Minimum>0);
            string modScope=activePreset==SearchPreset.Base?"Crafting base":gemLevel!=null && selected==0?$"Level {gemLevel.Minimum:0}+":selected==0?(item is {Rarity:"Unique",Unidentified:true}?"Any rolls":"Base market"):omitted?$"{selected} of {totalReal} mods":selected==1?"1 mod":$"{selected} mods";
            string modeTag=activePreset switch
            {
                SearchPreset.Exact=>"Exact",
                SearchPreset.Broad=>"Broad",
                SearchPreset.Quick=>"Quick",
                SearchPreset.Base=>"Base",
                _=>"Custom"
            };
            string scope=activePreset==SearchPreset.Base?"Base":mods.Count>0?$"{modScope} | {modeTag}":modScope;
            string title=parts.Length==1?"TRADE SEARCH":parts[0]=="Suggested"?"LOW ASK MEDIAN":parts[0].ToUpperInvariant();
            bool nearbyOnly=count==0 && comparison?.Reference!=null;
            bool strong=count>=5 && skipped.Count==0 && !omitted && result.FilterNote.Length==0;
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
                subLeft=result.TotalMatches>0?$"{result.Detail} ({result.TotalMatches:N0} matched)":result.Detail;

            HeroPriceCard(title,scope,nearbyOnly?"No exact matches":parts[^1],subLeft,subRight,accent);
            if(extraNote.Length>0)ColoredWrap(Gold,extraNote);
            if(result.FilterNote.Length>0)ColoredWrap(Gold,result.FilterNote);
            if(pending!=null)
                ColoredWrap(Mint,$"Checking nearby reference{dots} ({elapsedSec:0.0}s)");

            if(item?.Rarity=="Unique" && mods.Any(m=>m.Selected && m.UsesMaximum))
                ColoredWrap(Muted,$"Blocked hit damage taken: at most {mods.First(m=>m.Selected && m.UsesMaximum).Minimum:0.###}%");
            foreach(var skill in mods.Where(m=>m.Selected && m.ExactLevel && m.Minimum>0))
                ColoredWrap(Muted,$"{skill.SkillName}: level {skill.Minimum:0} only");
            if(item?.Rarity=="Unique" && searchOptions.MatchSockets && searchOptions.MinSockets>0)
                ColoredWrap(Muted,$"At least {searchOptions.MinSockets} sockets. Socketed items may differ.");
            if(item?.Rarity=="Normal")ColoredWrap(Gold,"Normal crafting base only.");
            if(item?.Rarity=="Unique" && selected==0 && !item.Unidentified)ColoredWrap(Gold,"No rolls compared. Base market only.");

            if(comparison?.Reference is { } reference)
            {
                var rPos=ImGui.GetCursorScreenPos();
                float rw=ImGui.GetContentRegionAvail().X;
                string refPrice=reference.Suggestion.Replace("Suggested   ","Median ");
                string refTitle=$"Reference  |  {comparison.ReferenceLabel}";
                float line=ImGui.GetTextLineHeight();
                float rh=line*2+14;
                var dl=ImGui.GetWindowDrawList();
                dl.AddRectFilled(rPos,rPos+new Vector2(rw,rh),ImGui.GetColorU32(new Vector4(.11f,.095f,.075f,.95f)),6);
                dl.AddRect(rPos,rPos+new Vector2(rw,rh),ImGui.GetColorU32(new Vector4(.55f,.44f,.22f,.60f)),6);
                dl.AddText(rPos+new Vector2(10,5),ImGui.GetColorU32(Muted),refTitle);
                dl.AddText(rPos+new Vector2(10,line+8),ImGui.GetColorU32(Gold),refPrice);
                ImGui.Dummy(new Vector2(rw,rh));
                if(reference.FilterNote.Length>0)ColoredWrap(Gold,"Reference: "+reference.FilterNote);
                if(StyledButton("Open ref##openRef",new Vector4(.11f,.12f,.16f,1),new Vector4(.17f,.19f,.25f,1),Muted))
                    OpenTradeLink(reference.Link);
                ImGui.SameLine(0,5);
                if(StyledButton("Copy ref##copyRef",new Vector4(.11f,.12f,.16f,1),new Vector4(.17f,.19f,.25f,1),Muted))
                {
                    ImGui.SetClipboardText(reference.Link);
                    ShowNotice("Copied reference link.");
                }
            }
            if(comparison?.ReferenceWarning is { } referenceWarning)
                ColoredWrap(Muted,referenceWarning);
        }
        else if(warning=="" && item!=null && item.IsCurrencyLike && item.Rarity!="Gem")
            ColoredWrap(Muted,"Economy price shown below. Click Search live Trade for listings.");
        else if(warning=="")
            ColoredWrap(Gold,"Filters changed - click Search.");

        if(warning!="")ColoredWrap(Gold,warning);
        if(copyNotice!="" && Environment.TickCount64<copyNoticeUntil)ColoredWrap(Mint,copyNotice);
    }

    private static string ShortStatusLabel(string status)=>status switch
    {
        "securable"=>"Instant",
        "available"=>"Instant+InP",
        "onlineleague"=>"Online Lg",
        "online"=>"Online",
        _=>"Any"
    };

    private static string ShortCurrencyLabel(string cur)=>cur switch
    {
        "exalted_divine"=>"Ex/Div",
        "chaos"=>"Chaos",
        "exalted"=>"Exalted",
        "divine"=>"Divine",
        _=>"Any cur"
    };

    private static string ShortAgeLabel(string age)=>age switch
    {
        "1day"=>"1d",
        "3days"=>"3d",
        "1week"=>"1w",
        "2weeks"=>"2w",
        _=>"Any age"
    };

    private void DrawTradeActions(bool compact)
    {
        if(item==null)return;
        bool dirty=FiltersDirty;
        if(pending==null && dirty)
        {
            string searchLabel=item.IsCurrencyLike && result==null?"Search live Trade##applyDirty":"Search##applyDirty";
            if(StyledButton(searchLabel,new Vector4(.13f,.37f,.30f,1),new Vector4(.17f,.46f,.37f,1),Bright,-1))
                Check();
        }
        else if(!compact && pending==null)
        {
            if(StyledButton("Check price##recheck",new Vector4(.13f,.29f,.25f,1),new Vector4(.17f,.38f,.33f,1),Bright,-1))
                Check();
        }

        // Sleek 1-row micro toolbar: [Status] [Cur] [Age] [Trade] [Copy]
        float avail=ImGui.GetContentRegionAvail().X;
        float tradeW=58,copyW=44,gap=4;
        float combosAvail=Math.Max(150,avail-tradeW-copyW-gap*4);
        float statusW=combosAvail*0.40f;
        float curW=combosAvail*0.30f;
        float ageW=combosAvail-statusW-curW;

        ImGui.SetNextItemWidth(statusW);
        if(ImGui.BeginCombo("##listingStatus",ShortStatusLabel(preferences.TradeStatus)))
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
        ImGui.SetNextItemWidth(curW);
        if(ImGui.BeginCombo("##currencyFilter",ShortCurrencyLabel(searchOptions.Currency)))
        {
            if(compact)quickComboOpen=true;
            foreach(var opt in Trade.CurrencyOptions)
            {
                if(ImGui.Selectable(opt.Label,opt.Value==searchOptions.Currency) && opt.Value!=searchOptions.Currency)
                {
                    searchOptions.Currency=opt.Value;
                    Invalidate();
                    Check();
                }
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine(0,gap);
        ImGui.SetNextItemWidth(ageW);
        if(ImGui.BeginCombo("##ageFilter",ShortAgeLabel(searchOptions.ListedWithin)))
        {
            if(compact)quickComboOpen=true;
            foreach(var opt in Trade.ListedOptions)
            {
                if(ImGui.Selectable(opt.Label,opt.Value==searchOptions.ListedWithin) && opt.Value!=searchOptions.ListedWithin)
                {
                    searchOptions.ListedWithin=opt.Value;
                    Invalidate();
                    Check();
                }
            }
            ImGui.EndCombo();
        }
        ImGui.SameLine(0,gap);
        string fallbackTradeLink=string.IsNullOrWhiteSpace(league)
            ? "https://www.pathofexile.com/trade2/search/poe2"
            : "https://www.pathofexile.com/trade2/search/poe2/"+Uri.EscapeDataString(league.Trim());
        string tradeUrl=result?.Link ?? fallbackTradeLink;
        if(StyledButton("Trade##openTrade",new Vector4(.26f,.20f,.10f,1),new Vector4(.38f,.29f,.14f,1),Gold,tradeW))
            OpenTradeLink(tradeUrl);
        ImGui.SameLine(0,gap);
        ImGui.BeginDisabled(result==null);
        if(StyledButton("Copy##copyTrade",new Vector4(.11f,.125f,.165f,1),new Vector4(.17f,.195f,.25f,1),Bright,copyW) && result!=null)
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
        string header=result.TotalMatches>offers.Length
            ? $"Listings ({offers.Length} of {result.TotalMatches:N0})  -  hover to inspect"
            : $"Listings ({offers.Length})  -  hover to inspect";
        TextCol(GoldMid,header);

        var boxStart=ImGui.GetCursorScreenPos();
        float boxW=ImGui.GetContentRegionAvail().X;
        float estH=offers.Length*(ImGui.GetTextLineHeight()+9)+26;
        bool scroll=estH>maxHeight;
        ImGui.PushStyleColor(ImGuiCol.ChildBg,PanelBg);
        ImGui.PushStyleVar(ImGuiStyleVar.ChildRounding,6);
        if(scroll)ImGui.BeginChild("##OffersScroll",new Vector2(0,maxHeight),ImGuiChildFlags.None);
        if(ImGui.BeginTable("##offers",4,ImGuiTableFlags.RowBg|ImGuiTableFlags.BordersInnerH|ImGuiTableFlags.PadOuterX|ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Price",ImGuiTableColumnFlags.WidthFixed,104);
            ImGui.TableSetupColumn("iLvl",ImGuiTableColumnFlags.WidthFixed,34);
            ImGui.TableSetupColumn("Seller",ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Age",ImGuiTableColumnFlags.WidthFixed,38);
            ImGui.TableHeadersRow();
            for(int i=0;i<offers.Length;i++)
            {
                var o=offers[i];
                ImGui.PushID("o"+i);
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                string priceText=$"{o.Amount:0.####} {o.Unit}"+(o.Corrupted?" [C]":"");
                ImGui.PushStyleColor(ImGuiCol.Text,CurrencyColor(o.Unit,o.Corrupted));
                ImGui.Selectable(priceText+"##row",false,ImGuiSelectableFlags.SpanAllColumns);
                ImGui.PopStyleColor();
                if(ImGui.IsItemHovered())DrawOfferTooltip(o);
                ImGui.TableNextColumn();
                TextCol(Muted,o.ItemLevel>0?o.ItemLevel.ToString():"-");
                ImGui.TableNextColumn();
                TextCol(Bright,o.Seller);
                ImGui.TableNextColumn();
                TextCol(Muted,Pricing.FormatAge(o.Indexed));
                ImGui.PopID();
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

    private void DrawOfferTooltip(Offer o)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding,new Vector2(14,11));
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing,new Vector2(6,5));
        ImGui.PushStyleColor(ImGuiCol.PopupBg,new Vector4(.052f,.060f,.084f,.99f));
        ImGui.PushStyleColor(ImGuiCol.Border,new Vector4(.68f,.54f,.30f,.85f));
        ImGui.BeginTooltip();
        try
        {
            ImGui.PushTextWrapPos(400);
            string title=string.IsNullOrWhiteSpace(o.ItemName)?o.BaseType:$"{o.ItemName}  ({o.BaseType})";
            if(!string.IsNullOrWhiteSpace(title))TextCol(Gold,title);
            TextCol(CurrencyColor(o.Unit,o.Corrupted),$"{o.Amount:0.####} {o.Unit}");
            ImGui.SameLine(0,10);
            TextCol(Muted,$"iLvl {(o.ItemLevel>0?o.ItemLevel.ToString():"-")}  |  {o.Seller}  ({Pricing.FormatAge(o.Indexed)})");
            if(o.Corrupted)TextCol(Coral,"Corrupted");
            if(o.ImplicitMods is { Length:>0 })
            {
                DrawGoldDivider();
                foreach(string m in o.ImplicitMods)TextCol(ExaltBlue,m);
            }
            if(o.ExplicitMods is { Length:>0 })
            {
                DrawGoldDivider();
                foreach(string m in o.ExplicitMods)TextCol(Bright,m);
            }
            if(o.ExtraMods is { Length:>0 })
            {
                DrawGoldDivider();
                foreach(string m in o.ExtraMods)TextCol(Gold,m);
            }
            ImGui.PopTextWrapPos();
        }
        finally
        {
            ImGui.EndTooltip();
            ImGui.PopStyleColor(2);
            ImGui.PopStyleVar(2);
        }
    }
}
