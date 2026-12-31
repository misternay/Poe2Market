using Poe2Market;
var cachePath = args.Length == 0
    ? Path.Combine(AppContext.BaseDirectory, "fixtures", "price-cache.json")
    : Path.Combine(File.ReadAllText("gamehelper.txt").Trim(), "Plugins", "LootValue", "price_cache.json");
var m = Market.Read(cachePath);
var copy=Request.Parse("Item Class: Stackable Currency\r\nRarity: Currency\r\nDivine Orb\r\n--------\r\nStack Size: 8/10");
if(copy?.Quantity!=8 || m.Quotes[Market.Key(copy.Name)].Chaos!=m.Divine)throw new Exception("stack");
if(Request.Parse("not a PoE item")!=null) throw new Exception("clipboard");
if(Request.Parse("Rarity: Rare\nTest Ring\nRuby Ring\n--------\n+32 to Strength")?.Base!="Ruby Ring")throw new Exception("rare");
if(m.Search("mageb").First().Name!="Mageblood" || Market.Key("Berek's Grip")!="bereksgrip")throw new Exception("search");
Console.WriteLine($"{m.League} {m.Updated} {m.Quotes.Count} quotes");
foreach(var k in new[]{"divineorb","exaltedorb","chaosorb","mageblood","irongrasp"})Console.WriteLine(m.Quotes[k]);
Console.WriteLine("PASS");
var ring=Request.Parse("Rarity: Rare\nApocalypse Nail\nRuby Ring\n--------\n+135 to maximum Life\n+33 to Strength\n+26% to Fire Resistance (implicit)")!;
var mods=Trade.Match(ring);
Console.WriteLine(string.Join(" ",mods.Select(x=>x.Id)));
if(!mods.Any(x=>x.Id=="explicit.stat_3299347043" && x.Minimum==114)||!mods.Any(x=>x.Id=="explicit.stat_4080418644"))throw new Exception("mod filters");
foreach(var mod in mods)mod.Selected=true;
var url=Trade.Payload(ring,"Conquerors of Wraeclast",ring.Base,mods);
using var searchQuery=System.Text.Json.JsonDocument.Parse(url);
if(searchQuery.RootElement.GetProperty("query").GetProperty("status").GetProperty("option").GetString()!="securable")
    throw new Exception("Expected Instant Buyout only");
foreach(var (option,expected) in new[] {("available","available"),("onlineleague","onlineleague"),
    ("online","online"),("any","any"),("invalid","securable")})
{
    using var payload=System.Text.Json.JsonDocument.Parse(Trade.Payload(ring,m.League,ring.Base,mods,option));
    if(payload.RootElement.GetProperty("query").GetProperty("status").GetProperty("option").GetString()!=expected)
        throw new Exception($"Unexpected Trade status for {option}");
}
if(url.Contains("Apocalypse Nail")||!url.Contains("Ruby Ring")||!url.Contains("explicit.stat_3299347043"))throw new Exception("rare query");
var unique=Request.Parse("Rarity: Unique\nMageblood\nUtility Belt\n--------")!;
if(!Trade.Payload(unique,"Standard",unique.Base,new()).Contains("Mageblood"))throw new Exception("unique");
Console.WriteLine("TRADE PASS");
var quote=Pricing.Estimate("",[new(1,"exalted","a"),new(1,"exalted","a"),new(4,"exalted","b"),new(9,"exalted","c")],null);
if(!quote.Suggestion.Contains("4 exalted"))throw new Exception("median");
if(args.Contains("--live")){
 var result=await Pricing.Lookup(m.League,Trade.Payload(ring,m.League,ring.Base,mods.Take(2).ToList()),m,CancellationToken.None);
 Console.WriteLine(result.Suggestion+" "+result.Detail);
 Console.WriteLine(string.Join(", ",result.Examples));
 File.WriteAllText("tests/last-search.txt",result.Link);
}
var advanced=Request.Parse("Rarity: Rare\nTest\nRuby Ring\n--------\n+135(120-139) to maximum Life")!;
if(Trade.Match(advanced).Single().Minimum!=114) throw new Exception("advanced");
if(!Pricing.Estimate("",[new(1,"exalted","a")],null).Suggestion.Contains("1 exalted"))throw new Exception("insufficient");
Console.WriteLine("ALL PASS");
if(!Pricing.Estimate("",[],null).Suggestion.Contains("No priced"))throw new Exception("empty");
if(!Pricing.Estimate("",[new(5,"chaos","a"),new(8,"chaos","b")],null).Suggestion.Contains("5 - 8 chaos"))throw new Exception("two");
Console.WriteLine("DISPLAY PASS");
var magic=Request.Parse("Item Class: Rings\r\nRarity: Magic\r\nVigorous Ruby Ring of the Bear\r\n--------\r\n+135 to maximum Life\r\n+33 to Strength")!;
if(magic.Base!="Ruby Ring" || Trade.Match(magic).Count!=2)throw new Exception("magic parse");
if(Request.ResolveBase("Sapping Gargantuan Life Flask of the Ample")!="Gargantuan Life Flask")throw new Exception("flask");
if(Request.ResolveBase("Mysterious Ruby Ringlet of the Bear","Rings")!="")throw new Exception("partial word");
if(Request.ResolveBase("Glowing Sapphire of the Fox")!="Sapphire")throw new Exception("jewel");
var longRing = string.Join(" ", Enumerable.Repeat("unknown", 18)) + " Ruby Ring "
    + string.Join(" ", Enumerable.Repeat("other", 20));
if (Request.ResolveBase(longRing, "Rings") != "Ruby Ring" || Request.ResolveBase(longRing + " extra", "Rings") != "")
    throw new Exception("Base resolution must find a whole-word match at the 40-word limit");
if (Request.ResolveBase("  Vigorous\tRuby\u00a0Ring   of the Bear  ", "Rings") != "Ruby Ring")
    throw new Exception("Base resolution must normalize whitespace between words");
if(args.Contains("--magic")){
 var selected=Trade.Match(magic);
 foreach(var f in selected)f.Selected=true;
 var price=await Pricing.Lookup(m.League,Trade.Payload(magic,m.League,magic.Base,selected),m,CancellationToken.None);
 Console.WriteLine(magic.Base+" "+price.Suggestion+" "+price.Detail);
}
Console.WriteLine("MAGIC PASS");

var headhunter=Request.Parse("Rarity: Unique\nHeadhunter\nHeavy Belt\n--------\nHas 2 Charm Slots (implicit)\n+60 to maximum Life\n+20 to Strength\nWhen you kill a Rare monster, you gain its Modifiers for 60 seconds")!;
var headhunterMods=Trade.Match(headhunter);
Trade.SelectDefaultMods(headhunter,headhunterMods);
if(headhunterMods.Count(mod=>mod.Selected)!=3 ||
    headhunterMods.Single(mod=>mod.Id=="explicit.stat_3299347043").Minimum!=60 ||
    headhunterMods.Single(mod=>mod.Id=="explicit.stat_2913235441").Selected)
    throw new Exception("Headhunter must keep charm capacity and high rolls without filtering the fixed duration");
var strict=Trade.Payload(headhunter,m.League,headhunter.Base,headhunterMods);
var near=Trade.NearbyRollPayload(headhunter,headhunter.Base,headhunterMods,Trade.DefaultStatus);
var partialRolls=Trade.PartialRollPayload(headhunter,headhunter.Base,headhunterMods,Trade.DefaultStatus);
static (string Id,double Min)[] Thresholds(string body)
{
    using var json=System.Text.Json.JsonDocument.Parse(body);
    return json.RootElement.GetProperty("query").GetProperty("stats")[0].GetProperty("filters").EnumerateArray()
        .Select(f=>(f.GetProperty("id").GetString()!,f.GetProperty("value").GetProperty("min").GetDouble())).ToArray();
}
if(!Thresholds(strict).Contains(("explicit.stat_3299347043",60)) ||
    !Thresholds(near).Contains(("explicit.stat_3299347043",54)) ||
    !Thresholds(near).Contains(("implicit.stat_1416292992",2)) ||
    !partialRolls.Contains("\"type\":\"count\"") || !partialRolls.Contains("explicit.stat_3299347043") ||
    !Trade.Payload(headhunter with {Mods=["Corrupted"]},m.League,headhunter.Base,[]).Contains("\"corrupted\":{\"option\":\"true\"}"))
    throw new Exception("Unique comparison payload lost a tier or a variant constraint");
if(args.Contains("--headhunter"))
{
    var price=await Pricing.Compare(m.League,strict,near,partialRolls,m,CancellationToken.None);
    Console.WriteLine($"Selected rolls: {price.Matched.Suggestion} | {price.Matched.Detail} | {price.Matched.Link}");
    Console.WriteLine($"{price.ReferenceLabel}: {price.Reference?.Suggestion} | {price.Reference?.Detail}");
    if(price.Matched.ComparableCount==0 && (price.Reference?.ComparableCount??0)==0)
        throw new Exception("No live Headhunter offers");
}
if(args.Contains("--scarce-unique"))
{
    headhunterMods.Single(mod=>mod.Id=="explicit.stat_3299347043").Minimum=10000;
    var scarce=await Pricing.Compare(m.League,Trade.Payload(headhunter,m.League,headhunter.Base,headhunterMods),
        Trade.NearbyRollPayload(headhunter,headhunter.Base,headhunterMods,Trade.DefaultStatus),
        Trade.PartialRollPayload(headhunter,headhunter.Base,headhunterMods,Trade.DefaultStatus),m,CancellationToken.None);
    Console.WriteLine(scarce.ReferenceWarning);
    Console.WriteLine($"Sparse: {scarce.Matched.Suggestion} | {scarce.ReferenceLabel}: {scarce.Reference?.Suggestion}");
    if(scarce.Matched.ComparableCount!=0 || scarce.Reference?.ComparableCount<3 ||
        scarce.ReferenceLabel!="All mods present, one roll relaxed")
        throw new Exception("Sparse rolls should keep the reference separate");
}

if(args.Contains("--partial-rolls"))
{
    headhunterMods.Single(mod=>mod.Id=="explicit.stat_3299347043").Minimum=10000;
    var query=Trade.PartialRollPayload(headhunter,headhunter.Base,headhunterMods,Trade.DefaultStatus);
    var response=await Pricing.Lookup(m.League,query,m,CancellationToken.None);
    Console.WriteLine(query);
    Console.WriteLine(response.Detail);
    if(response.ComparableCount==0)throw new Exception("No offers after relaxing one roll");
}

var belt=Request.Parse("Rarity: Unique\nHeadhunter\nHeavy Belt\n--------\n29% increased Stun Threshold\n+55 to maximum Life\n+12 to Strength\n+13 to Dexterity")!;
var beltMods=Trade.Match(belt);
Trade.SelectDefaultMods(belt,beltMods);
if(beltMods.Count(x=>x.Selected)!=4 || !beltMods.Any(x=>x.Id=="implicit.stat_680068163" && x.Minimum==29))
    throw new Exception("Untagged Heavy Belt implicit");
if(args.Contains("--belt"))
{
    var check=await Pricing.Lookup(m.League,Trade.Payload(belt,m.League,belt.Base,beltMods),m,CancellationToken.None);
    Console.WriteLine(check.Suggestion+" "+check.Detail);
}
var svalinnText="""
Item Class: Tower Shields
Rarity: Unique
Svalinn
Crucible Tower Shield
--------
Block chance: 33% (augmented)
Armour: 480 (augmented)
Runic Ward: 76 (augmented)
--------
Requires: Level 60, 61 (augmented) Str
--------
Sockets: S S
--------
Item Level: 81
--------
30% increased Block chance (rune)
--------
Grants Skill: Raise Shield
Grants Skill: Level 18 Cast on Block
--------
{ Unique Modifier }
+76(50-100) to maximum Runic Ward
{ Unique Modifier — Armour }
231(200-300)% increased Armour
{ Unique Modifier }
Chance to Block Damage is Lucky
{ Unique Modifier }
You take 5(0-20)% of damage from Blocked Hits
--------
Corrupted
""";
foreach(int taken in new[]{5,0})
{
    var shield=Request.Parse(svalinnText.Replace("take 5(","take "+taken+"("))!;
    var shieldMods=Trade.Match(shield);
    Trade.SelectDefaultMods(shield,shieldMods);
    var exact=Trade.Payload(shield,m.League,shield.Base,shieldMods);
    foreach(var json in new[]{exact,Trade.NearbyRollPayload(shield,shield.Base,shieldMods,Trade.DefaultStatus),
        Trade.PartialRollPayload(shield,shield.Base,shieldMods,Trade.DefaultStatus)})
    {
        using var doc=System.Text.Json.JsonDocument.Parse(json);
        var q=doc.RootElement.GetProperty("query");
        var filters=q.GetProperty("stats")[0].GetProperty("filters").EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
        var cap=filters["explicit.stat_2905515354"].GetProperty("value");
        if(cap.GetProperty("max").GetInt32()!=taken || cap.TryGetProperty("min",out _) ||
            q.GetProperty("filters").GetProperty("misc_filters").GetProperty("filters").GetProperty("corrupted").GetProperty("option").GetString()!="true")
            throw new Exception("Svalinn damage cap or corruption lost");
        if(json==exact && (filters["explicit.stat_1062208444"].GetProperty("value").GetProperty("min").GetInt32()!=231 ||
            filters["explicit.stat_774059442"].GetProperty("value").GetProperty("min").GetInt32()!=76))
            throw new Exception("Svalinn local defences");
    }
    if(taken==5 && args.Contains("--svalinn")){
        var live=await Pricing.Lookup(m.League,exact,m,CancellationToken.None);
        Console.WriteLine(live.Suggestion+" "+live.Detail+" "+live.Link);
    }
}
Console.WriteLine("SVALINN PASS");
var formation=Request.Parse("""
Item Class: Body Armours
Rarity: Unique
The Fallen Formation
Lamellar Mail
--------
Quality: +20% (augmented)
Armour: 535 (augmented)
Evasion Rating: 484 (augmented)
--------
Requires: Level 54, 46 (augmented) Str, 46 (augmented) Dex
--------
Sockets: S S S
--------
Item Level: 81
--------
Hits against you have 50% reduced Critical Damage Bonus (rune)
+13% to Chaos Resistance (rune)
15% of Damage is taken from Mana before Life (rune)
--------
{ Implicit Modifier }
19(15-20)% increased Cooldown Recovery Rate
--------
Grants Skill: Level 18 Enduring Legacy
--------
{ Unique Modifier — Armour, Evasion }
94(90-125)% increased Armour and Evasion
{ Unique Modifier }
+60 to Spirit
{ Unique Modifier — Attribute }
+18(10-20) to Strength and Dexterity
{ Unique Modifier — Life }
11(8-12) Life Regeneration per second
{ Unique Modifier — Aura }
Allies in your Presence gain 15(15-25)% of the total Armour on your equipped Armour Items
Allies in your Presence gain 15(15-25)% of the total Evasion on your equipped Armour Items
--------
Corrupted
""")!;
var fm=Trade.Match(formation);
Trade.SelectDefaultMods(formation,fm);
var full=Trade.Payload(formation,m.League,formation.Base,fm);
foreach(var json in new[]{full,Trade.NearbyRollPayload(formation,formation.Base,fm,Trade.DefaultStatus),
    Trade.PartialRollPayload(formation,formation.Base,fm,Trade.DefaultStatus)})
{
    using var doc=System.Text.Json.JsonDocument.Parse(json);
    var q=doc.RootElement.GetProperty("query");
    var groups=q.GetProperty("filters");
    var stats=q.GetProperty("stats")[0].GetProperty("filters").EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
    int MinRoll(string id)=>stats[id].GetProperty("value").GetProperty("min").GetInt32();
    if(groups.GetProperty("equipment_filters").GetProperty("filters").GetProperty("total_augment_sockets").GetProperty("min").GetInt32()!=3 ||
       groups.GetProperty("misc_filters").GetProperty("filters").GetProperty("corrupted").GetProperty("option").GetString()!="true" ||
       MinRoll("explicit.stat_1004313259")!=15 || MinRoll("skill.enduring_legacy_reservation")!=18 ||
       stats["skill.enduring_legacy_reservation"].GetProperty("value").GetProperty("max").GetInt32()!=18 ||
       MinRoll("explicit.stat_3981240776")!=60 || stats.ContainsKey("explicit.stat_1004011302") || stats.Count!=7 ||
       json==full && (MinRoll("implicit.stat_1004011302")!=19 || MinRoll("explicit.stat_3981240776")!=60 ||
        MinRoll("explicit.stat_2451402625")!=94 || MinRoll("explicit.stat_538848803")!=18 || MinRoll("explicit.stat_3325883026")!=11))
        throw new Exception("Fallen Formation filters: "+json);
}
Console.WriteLine("FORMATION PASS");
if(args.Contains("--formation")){
    var prices=await Pricing.Compare(m.League,full,Trade.NearbyRollPayload(formation,formation.Base,fm,Trade.DefaultStatus),
        Trade.PartialRollPayload(formation,formation.Base,fm,Trade.DefaultStatus),m,CancellationToken.None);
    Console.WriteLine(prices.Matched.Suggestion+" "+prices.Matched.Detail);
    Console.WriteLine(prices.ReferenceLabel+" "+prices.Reference?.Suggestion+" "+prices.Reference?.Detail+" "+prices.ReferenceWarning);
    File.WriteAllText("tests/last-search.txt",prices.Reference?.Link??prices.Matched.Link);
}
if(args.Contains("--audit"))
{
    using var data=System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(File.ReadAllText("gamehelper.txt").Trim(),"Plugins","LootValue","price_cache.json")));
    var missing=new Dictionary<string,int>();
    int items=0,lines=0,recognized=0,used=0,empty=0;
    foreach(var entry in data.RootElement.GetProperty("UniqueListings").EnumerateObject())
    {
        foreach(var row in entry.Value.EnumerateArray())
        {
            var raw=row.GetProperty("ExplicitMods").EnumerateArray().Select(x=>x.GetString()!).ToArray();
            if(raw.Length==0)continue;
            items++;
            var sample=new Request(row.GetProperty("Name").GetString()!,row.GetProperty("BaseType").GetString()!,1,"Unique",[]);
            int active=0;
            foreach(var line in raw)
            {
                lines++;
                var text=System.Text.RegularExpressions.Regex.Replace(line,@"\(([+-]?\d+(?:\.\d+)?)-[+-]?\d+(?:\.\d+)?\)","$1");
                var match=Trade.Match(sample with {Mods=[text]});
                Trade.SelectDefaultMods(sample,match);
                if(match.Count>0)recognized++;
                else missing[line]=missing.GetValueOrDefault(line)+1;
                if(match.Any(x=>x.Selected)){used++;active++;}
            }
            if(active==0)empty++;
        }
    }
    Console.WriteLine($"Sampled {items} items with {lines} individual lines. Matched {recognized}, selected {used}, items without defaults {empty}");
    foreach(var pair in missing.OrderByDescending(x=>x.Value).Take(22))Console.WriteLine($"{pair.Value} {pair.Key}");
}
var astramentis=Request.Parse("Rarity: Unique\nAstramentis\nStellar Amulet\n--------\n+5 to all Attributes (implicit)\n+81 to all Attributes")!;
var am=Trade.Match(astramentis);
Trade.SelectDefaultMods(astramentis,am);
using(var parsed=System.Text.Json.JsonDocument.Parse(Trade.Payload(astramentis,m.League,astramentis.Base,am)))
{
    var group=parsed.RootElement.GetProperty("query").GetProperty("stats")[1];
    if(group.GetProperty("type").GetString()!="count" || group.GetProperty("value").GetProperty("min").GetInt32()!=1 ||
        group.GetProperty("filters").GetArrayLength()!=2 || group.GetProperty("filters").EnumerateArray().Any(x=>x.GetProperty("value").GetProperty("min").GetInt32()!=81))
        throw new Exception("Ambiguous all attributes ids");
}
var skippedLines=new List<string>();
var mage=Request.Parse("Rarity: Unique\nMageblood\nUtility Belt\n--------\nHas 2 Charm Slots\n20% of Flask Recovery applied Instantly\nLegacy of Jade\nLegacy of Jade\nLegacy of Gold\n+123 to Unknown Stat")!;
var mageMods=Trade.Match(mage,skippedLines);
Trade.SelectDefaultMods(mage,mageMods);
if(mageMods.Count(x=>x.Selected && x.Legacy)!=2 || !mageMods.Any(x=>x.IsCharmSlot && x.Selected) ||
   !mageMods.Any(x=>x.Id=="implicit.stat_462041840") || skippedLines.Count!=2)throw new Exception("Legacy coverage");
var cast=Trade.Match(Request.Parse(svalinnText)!).Single(x=>x.ExactLevel);
if(cast.Minimum!=18 || cast.SkillName!="Cast on Block" || cast.Id!="skill.cast_on_block")throw new Exception("Cast on Block");
Console.WriteLine("UNIQUE COVERAGE PASS");

// Abyss Tablet matching, presets and exact 100% item search
var abyssTabletText="""
Item Class: Tablet
Rarity: Rare
Empyrean Summons
Abyss Tablet
--------
Adds Abysses to a Map (implicit)
10 uses remaining (implicit)
--------
Item Level: 80
--------
Map has 32% increased number of Rare Monsters
Monsters have 13% increased Effectiveness
Abysses in Map spawn 28% increased Monsters
3 additional Rare Monsters are spawned from Abysses in Map
--------
Can be used in a personal Map Device to add modifiers to a Map.
""";
var tablet=Request.Parse(abyssTabletText)!;
if(!tablet.IsTablet || tablet.ItemLevel!=80 || tablet.Corrupted)throw new Exception("Tablet parse");
var tabletMods=Trade.Match(tablet);
if(tabletMods.Count!=5 || !tabletMods.Any(x=>x.Id=="pseudo.pseudo_number_of_uses_remaining" && x.Roll==10))
    throw new Exception("Tablet uses remaining or explicit mods missing: "+string.Join(", ",tabletMods.Select(x=>x.Id)));
if(Trade.DefaultPresetFor(tablet)!=SearchPreset.Exact)throw new Exception("Tablet should default to Exact");
var tabletOpts=new SearchOptions();
Trade.ApplyPreset(tablet,tabletMods,SearchPreset.Exact,tabletOpts);
if(tabletMods.Count(x=>x.Selected)!=5 ||
   tabletMods.Single(x=>x.Id=="pseudo.pseudo_number_of_uses_remaining").Minimum!=10 ||
   tabletMods.Single(x=>x.Id=="explicit.stat_3793155082").Minimum!=32 ||
   tabletMods.Single(x=>x.Id=="explicit.stat_2065500219").Minimum!=13 ||
   tabletMods.Single(x=>x.Id=="explicit.stat_944630113").Minimum!=28 ||
   tabletMods.Single(x=>x.Id=="explicit.stat_243380454").Minimum!=3 ||
   tabletOpts.Corrupted!=CorruptedOption.NotCorrupted)
    throw new Exception("Tablet Exact preset mismatch");
var tabletExactJson=Trade.Payload(tablet,m.League,tablet.Base,tabletMods,Trade.DefaultStatus,tabletOpts);
using(var doc=System.Text.Json.JsonDocument.Parse(tabletExactJson))
{
    var q=doc.RootElement.GetProperty("query");
    if(q.GetProperty("filters").GetProperty("misc_filters").GetProperty("filters").GetProperty("corrupted").GetProperty("option").GetString()!="false")
        throw new Exception("Tablet Exact should filter Not Corrupted");
    var filters=q.GetProperty("stats")[0].GetProperty("filters").EnumerateArray().ToDictionary(x=>x.GetProperty("id").GetString()!);
    if(filters.Count!=5 || filters["pseudo.pseudo_number_of_uses_remaining"].GetProperty("value").GetProperty("min").GetInt32()!=10 ||
       filters["explicit.stat_243380454"].GetProperty("value").GetProperty("min").GetInt32()!=3)
        throw new Exception("Tablet Exact payload stats mismatch");
}
// Advanced tooltip Ctrl+Alt+C + singular 1 use remaining
var advancedTablet=Request.Parse("""
Rarity: Rare
Test Tablet
Abyss Tablet
--------
{ Implicit Modifier }
Adds Abysses to a Map
1(1-10) use remaining
{ Prefix Modifier }
Map has 32(25-35)% increased number of Rare Monsters
""")!;
var advTabletMods=Trade.Match(advancedTablet);
if(advTabletMods.Count!=2 || advTabletMods.Single(x=>x.IsUsesRemaining).Roll!=1)
    throw new Exception("Advanced multiline tablet implicit failed");
// Broad preset relaxes rolls and clears Rare corrupted lock
Trade.ApplyPreset(tablet,tabletMods,SearchPreset.Broad,tabletOpts);
if(tabletMods.Count(x=>x.Selected)!=5 || tabletOpts.Corrupted!=CorruptedOption.Any ||
   tabletMods.Single(x=>x.Id=="explicit.stat_243380454").Minimum!=2 ||
   tabletMods.Single(x=>x.Id=="pseudo.pseudo_number_of_uses_remaining").Minimum!=8)
    throw new Exception("Tablet Broad preset mismatch");
var tabletBroadJson=Trade.Payload(tablet,m.League,tablet.Base,tabletMods,Trade.DefaultStatus,tabletOpts);
if(tabletBroadJson.Contains("\"corrupted\""))throw new Exception("Broad Rare search should not force corrupted filter");

// Rare gear Quick vs Exact (100% same item) including sockets, implicit and corrupted
var rareGear=Request.Parse("""
Rarity: Rare
Dread Band
Ruby Ring
--------
Sockets: S S
--------
Item Level: 82
--------
+26% to Fire Resistance (implicit)
--------
+135 to maximum Life
+33 to Strength
+40% to Cold Resistance
+38% to Lightning Resistance
--------
Corrupted
""")!;
var gearMods=Trade.Match(rareGear);
var gearOpts=new SearchOptions();
if(Trade.DefaultPresetFor(rareGear)!=SearchPreset.Quick || Trade.DefaultPresetFor(rareGear,exactRareDefault:true)!=SearchPreset.Exact)
    throw new Exception("Rare gear default preset");
Trade.ApplyPreset(rareGear,gearMods,SearchPreset.Quick,gearOpts);
if(gearMods.Count(x=>x.Selected)!=3 || gearOpts.Corrupted!=CorruptedOption.Any || gearOpts.MatchSockets)
    throw new Exception("Rare gear Quick preset");
Trade.ApplyPreset(rareGear,gearMods,SearchPreset.Exact,gearOpts);
if(gearMods.Count(x=>x.Selected)!=5 || gearMods.Single(x=>x.Id=="explicit.stat_3299347043").Minimum!=135 ||
   gearOpts.Corrupted!=CorruptedOption.Corrupted || !gearOpts.MatchSockets || gearOpts.MinSockets!=2)
    throw new Exception("Rare gear Exact preset");
var gearExactJson=Trade.Payload(rareGear,m.League,rareGear.Base,gearMods,Trade.DefaultStatus,gearOpts);
if(!gearExactJson.Contains("\"corrupted\":{\"option\":\"true\"}") || !gearExactJson.Contains("\"total_augment_sockets\":{\"min\":2}"))
    throw new Exception("Rare gear Exact payload missing corrupted or sockets");

// Listing details and age formatting
var offers=new List<Offer>
{
    new(6,"divine","sellerA",80,DateTimeOffset.UtcNow.AddHours(-2),false),
    new(12,"divine","sellerB",81,DateTimeOffset.UtcNow.AddDays(-1),false),
    new(15,"divine","sellerC",80,DateTimeOffset.UtcNow.AddMinutes(-15),true)
};
var est=Pricing.Estimate("https://www.pathofexile.com/trade2/search/poe2/test/abc",offers,null,totalMatches:42);
if(est.TotalMatches!=42 || est.Offers.Length!=3 || est.Offers[0].ItemLevel!=80 || !est.Offers[2].Corrupted ||
   Pricing.FormatAge(offers[0].Indexed)!="2h" || Pricing.FormatAge(offers[1].Indexed)!="1d")
    throw new Exception("Listing metadata preservation failed");
Console.WriteLine("TABLET & PRESET PASS");

// 1. RateLimiter proactive pacing & header parsing
var limiter=new TradeRateLimiter((5,10),(15,60));
long t0=100_000;
for (int i = 0; i < 3; i++)
    if (!limiter.TryReserveRequest(out _, out _, t0 + i * 100))
        throw new Exception("RateLimiter rejected a request within budget");
if(limiter.WaitSeconds(t0+300)<=0)throw new Exception("RateLimiter should pace at 65% of 5/10s window");
limiter.Block(12,t0+300);
if (limiter.TryReserveRequest(out int wait, out bool serverBlocked, t0 + 500) || !serverBlocked || wait < 11)
    throw new Exception("RateLimiter block duration failed");
var concurrentLimiter = new TradeRateLimiter((5, 10), (15, 60));
int reserved = 0;
Parallel.For(0, 32, _ =>
{
    if (concurrentLimiter.TryReserveRequest(out int _, out bool _, t0))
        Interlocked.Increment(ref reserved);
});
if (reserved != 3) throw new Exception($"Concurrent requests reserved {reserved} slots instead of 3");

// 2. Weapon DPS (20% quality normalized) + PropertyFilter + Base preset + Currency/Age filters
var weapon=Request.Parse("""
Item Class: Bows
Rarity: Rare
Storm Song
Dualstring Bow
--------
Quality: +10% (augmented)
Physical Damage: 110-220 (augmented)
Elemental Damage: 40-80 (augmented)
Critical Hit Chance: 6.50%
Attacks per Second: 1.50
--------
Sockets: S S
--------
Item Level: 82
--------
{ Prefix Modifier "Flaring" (Tier: 1) }
140(120-160)% increased Physical Damage
{ Suffix Modifier "of the Tempest" (Tier: 2) }
+36(30-40)% to Lightning Resistance
{ Suffix Modifier "of the Furnace" (Tier: 1) }
+42(36-45)% to Fire Resistance
""")!;
if(weapon.Quality!=10 || Math.Abs(weapon.PhysicalDamage-165)>0.1 || Math.Abs(weapon.TotalDps-337.5)>0.5)
    throw new Exception($"Weapon parse mismatch: q={weapon.Quality} phys={weapon.PhysicalDamage} dps={weapon.TotalDps}");
var wProps=Trade.BuildProperties(weapon);
if(!wProps.Any(p=>p.Field=="dps" && p.Value>350) || !wProps.Any(p=>p.Field=="ilvl" && p.Value==82))
    throw new Exception("Weapon Q20 normalized properties missing");
var wMods=Trade.Match(weapon);
// Check Tier (P1/S2/S1), Roll% (50%, 60%, 67%), and Pseudo Total Elemental Resistance (78%)
var pseudoRes=wMods.FirstOrDefault(x=>x.Id=="pseudo.pseudo_total_elemental_resistance");
if(pseudoRes==null || pseudoRes.Roll!=78)throw new Exception("Pseudo total elemental resistance missing");
var fireMod=wMods.First(x=>x.Label.Contains("Fire Resistance"));
if(fireMod.Affix!='S' || fireMod.Tier!=1 || fireMod.RollPercent!=67)
    throw new Exception($"Tier/Roll% mismatch: {fireMod.Affix}{fireMod.Tier} {fireMod.RollPercent}%");

var wOpts=new SearchOptions {Properties=wProps,Currency="divine",ListedWithin="3days"};
Trade.ApplyPreset(weapon,wMods,SearchPreset.Base,wOpts);
if(wMods.Any(x=>x.Selected) || !wProps.Single(p=>p.Field=="ilvl").Selected || wOpts.Corrupted!=CorruptedOption.NotCorrupted)
    throw new Exception("Base preset mismatch");
var baseJson=Trade.Payload(weapon,m.League,weapon.Base,wMods,Trade.DefaultStatus,wOpts);
if(!baseJson.Contains("\"ilvl\":{\"min\":82}") || !baseJson.Contains("\"price\":{\"option\":\"divine\"}") || !baseJson.Contains("\"indexed\":{\"option\":\"3days\"}"))
    throw new Exception("Base / currency / age payload filters missing: "+baseJson);

// 3. poe.ninja overview parser (Currency + Unique sparkline)
using(var doc=System.Text.Json.JsonDocument.Parse("""
{"core":{"rates":{"chaos":16.5,"exalted":370}},"items":[{"id":"alch","name":"Orb of Alchemy","image":"https://web.poecdn.com/test.png"}],"lines":[{"id":"alch","primaryValue":0.003,"sparkline":{"totalChange":-12.5,"data":"0 -5 -12.5"}}]}
"""))
{
    var parsedTrends=new List<TrendInfo>();
    if(!Trends.ParseOverview(doc.RootElement,parsedTrends,out double cpd,out double epd) || parsedTrends.Count!=1 ||
       parsedTrends[0].Name!="Orb of Alchemy" || parsedTrends[0].Points.Length!=3 || Math.Abs(cpd-16.5)>0.01)
        throw new Exception("Trends.ParseOverview failed");
}

// 4. Multi-language Thai clipboard normalization -> English -> Trade.Match
var thaiCopy="""
ชนิดไอเทม: แหวน
ความหายาก: แรร์
วงแหวนทดสอบ
Ruby Ring
--------
เลเวลไอเทม: 81
--------
+135 พลังชีวิตสูงสุด
มีมลทิน
""";
if(!Localization.LooksLikeItemText(thaiCopy))throw new Exception("Thai item detection failed");
var thaiItem=Request.Parse(thaiCopy)!;
if(thaiItem.Language!="th" || thaiItem.Rarity!="Rare" || thaiItem.ItemLevel!=81 || !thaiItem.Corrupted)
    throw new Exception($"Thai item parse failed: lang={thaiItem.Language} rarity={thaiItem.Rarity} ilvl={thaiItem.ItemLevel} corr={thaiItem.Corrupted}");

// 5. Unidentified Unique single-base candidate resolution
var unidCandidates=Trends.GetUniqueCandidates(m,"","Utility Belt");
if(!unidCandidates.Any(c=>c.Name=="Mageblood"))throw new Exception("Unidentified Unique candidate lookup failed");

// 6. Catalyst Quality scaling on Ctrl+Alt+C advanced tooltip (+40% Minion Modifiers: 44 -> 61, 6 -> 8)
var catalystRing=Request.Parse("""
Item Class: Rings
Rarity: Rare
Foe Coil
Prismatic Ring
--------
Quality (Minion Modifiers): +40% (augmented)
--------
Item Level: 81
--------
{ Suffix Modifier "of Direction" (Tier: 1) — Attack, Caster, Speed, Minion }
Minions have 6(5-6)% increased Attack and Cast Speed
{ Suffix Modifier "of Lacinating" (Tier: 1) — Critical, Minion }
Minions have 44(37-44)% increased Critical Hit Chance
{ Prefix Modifier "Amanamu's" (Tier: 1) — Damage, Minion }
Minions deal 24(15-25)% increased Damage if you've Hit Recently
""")!;
var (catTag,catAmt)=catalystRing.CatalystQuality;
if(catTag!="Minion" || catAmt!=40)throw new Exception($"Catalyst parse failed: {catTag} {catAmt}");
var catMods=Trade.Match(catalystRing);
var critMod=catMods.Single(x=>x.Id=="explicit.stat_491450213");
var spdMod=catMods.Single(x=>x.Id=="explicit.stat_3091578504");
if(critMod.Roll!=61 || critMod.RollPercent!=100 || spdMod.Roll!=8)
    throw new Exception($"Catalyst scaling failed: crit={critMod.Roll} ({critMod.RollPercent}%), spd={spdMod.Roll}");
Trade.ApplyPreset(catalystRing,catMods,SearchPreset.Exact);
if(critMod.Minimum!=61 || spdMod.Minimum!=8)throw new Exception("Catalyst Exact minimum mismatch");

// 7. SimplifyComplexPayload drops corrupted first, then magic/rare rarity on HTTP 400 code 2
var complexSceptre="""{"query":{"status":{"option":"securable"},"type":"Rattling Sceptre","stats":[{"type":"and","disabled":false,"filters":[{"id":"explicit.stat_2347036682","disabled":false}]}],"filters":{"type_filters":{"filters":{"rarity":{"option":"magic"}}},"misc_filters":{"filters":{"corrupted":{"option":"false"}}}}},"sort":{"price":"asc"}}""";
var step1=Trade.SimplifyComplexPayload(complexSceptre,out string note1);
if(step1==null || step1.Contains("\"corrupted\"") || !step1.Contains("\"magic\"") || !note1.Contains("Corrupted"))
    throw new Exception("SimplifyComplexPayload step 1 failed: "+step1);
var step2=Trade.SimplifyComplexPayload(step1,out string note2);
if(step2==null || step2.Contains("\"magic\"") || !note2.Contains("Rarity"))
    throw new Exception("SimplifyComplexPayload step 2 failed: "+step2);

if(args.Contains("--sceptre"))
{
    var live=await Pricing.Lookup(m.League,complexSceptre,m,CancellationToken.None);
    Console.WriteLine($"Sceptre Auto-Simplify: {live.Suggestion} | {live.Detail} | total={live.TotalMatches}");
    if(live.ComparableCount<3)throw new Exception("Sceptre auto-simplify should return live matches");
}

Console.WriteLine("V1.6 FULL SUITE PASS");

if(args.Contains("--tablet"))
{
    Trade.ApplyPreset(tablet,tabletMods,SearchPreset.Exact,tabletOpts);
    var p=Trade.Payload(tablet,m.League,tablet.Base,tabletMods,Trade.DefaultStatus,tabletOpts);
    var live=await Pricing.Compare(m.League,p,
        Trade.NearbyRollPayload(tablet,tablet.Base,tabletMods,Trade.DefaultStatus,tabletOpts),
        Trade.PartialRollPayload(tablet,tablet.Base,tabletMods,Trade.DefaultStatus,tabletOpts),m,CancellationToken.None);
    Console.WriteLine($"Tablet Exact: {live.Matched.Suggestion} | {live.Matched.Detail} | total={live.Matched.TotalMatches}");
    foreach(var o in live.Matched.Offers)
        Console.WriteLine($"  {o.Amount} {o.Unit} | iLvl {o.ItemLevel} | {o.Seller} | {Pricing.FormatAge(o.Indexed)}");
}

// V1.6.4 regressions. Failures are collected so one broken fix cannot hide another.
var regressions=new List<string>();
void Expect(bool ok,string what){if(!ok)regressions.Add(what);}
static System.Text.Json.JsonElement Query(string payload)=>System.Text.Json.JsonDocument.Parse(payload).RootElement.GetProperty("query");
(List<ModFilter> Mods,SearchOptions Options,List<string> Skipped) Prepare(Request source,SearchPreset? preset=null)
{
    var missed=new List<string>();
    var matched=Trade.Match(source,missed);
    var options=new SearchOptions {Properties=Trade.BuildProperties(source)};
    Trade.ApplyPreset(source,matched,preset??Trade.DefaultPresetFor(source),options);
    return (matched,options,missed);
}

// 1. An identified or chosen Unique must be searched by name, an unresolved one must not.
var unidentified=Request.Parse("Item Class: Belts\nRarity: Unique\nUtility Belt\n--------\nItem Level: 80\n--------\nUnidentified")!;
var chosenQuery=Query(Trade.Payload(unidentified with {Name="Mageblood"},m.League,"Utility Belt",new()));
Expect(chosenQuery.TryGetProperty("name",out var chosenName) && chosenName.GetString()=="Mageblood","chosen Unique name missing from query");
Expect(!Query(Trade.Payload(unidentified,m.League,"Utility Belt",new())).TryGetProperty("name",out _),"unresolved Unique must not send a name");
Expect(!Query(Trade.Payload(unidentified,m.League,"Edited Base",new())).TryGetProperty("name",out _),"editing the base must not turn it into a name");

// 2. Gem level is part of the default gem search and is never relaxed.
var spark=Request.Parse("Item Class: Skill Gems\nRarity: Gem\nSpark\n--------\nLevel: 20 (Max)\nQuality: +20% (augmented)")!;
foreach(var preset in new[]{SearchPreset.Quick,SearchPreset.Exact,SearchPreset.Broad})
{
    var gem=Prepare(spark,preset);
    Expect(Trade.Payload(spark,m.League,"Spark",gem.Mods,options:gem.Options).Contains("\"gem_level\":{\"min\":20}"),$"gem level missing in {preset}");
}
var levelless=Request.Parse("Item Class: Support Gems\nRarity: Gem\nMartial Tempo\n--------\nSupport")!;
Expect(!Trade.Payload(levelless,m.League,"Martial Tempo",new(),options:Prepare(levelless).Options).Contains("gem_level"),"gem without a level must not filter it");

// 4. Rare and Magic rolls: repeated stats add up, damage ranges compare, unknown mods are reported.
var hybridBow=Request.Parse("""
Item Class: Bows
Rarity: Rare
Storm Song
Dualstring Bow
--------
Physical Damage: 100-200 (augmented)
Attacks per Second: 1.20
--------
Requires: Level 78, 163 Dex
--------
Item Level: 82
--------
{ Prefix Modifier "A" (Tier: 1) — Damage, Physical, Attack }
170(170-179)% increased Physical Damage
{ Prefix Modifier "B" (Tier: 1) — Damage, Physical, Attack }
75(65-74)% increased Physical Damage
+150(124-150) to Accuracy Rating
{ Prefix Modifier "C" (Tier: 1) — Damage, Physical, Attack }
Adds 30(26-39) to 50(44-66) Physical Damage
(Attack Damage is damage from hits within 2 metres)
{ Suffix Modifier "E" (Tier: 1) }
Gain 9% increased Critical Hit Chance each second, up to 40%
{ Suffix Modifier "D" (Tier: 1) }
12% increased Made Up Stat
""")!;
var bow=Prepare(hybridBow,SearchPreset.Exact);
var physical=bow.Mods.Where(x=>x.Id=="explicit.stat_1509134228").ToList();
Expect(physical.Count==1 && physical[0].Roll==245 && physical[0].Minimum==245 && physical[0].Label.StartsWith("245%"),"repeated physical rolls must add up");
Expect(physical.Count==1 && physical[0].BadgeText()=="","a combined roll must not show one mod's tier");
var addedDamage=bow.Mods.Single(x=>x.Id=="explicit.stat_1940865751");
Expect(addedDamage.Roll==40 && addedDamage.Minimum==40 && addedDamage.Label=="Adds 30 to 50 Physical Damage","added damage must compare its average");
Expect(bow.Skipped.Count==2 && bow.Skipped.Count(x=>x.Contains("Made Up Stat"))==1 && bow.Skipped.Count(x=>x.Contains("each second"))==1,"unknown or uncompared Rare mods must each be reported once: "+string.Join(" ; ",bow.Skipped));
var twoAdds=Prepare(Request.Parse("Rarity: Rare\nX\nDualstring Bow\n--------\nAttacks per Second: 1.20\n--------\nAdds 30 to 50 Physical Damage\nAdds 10 to 20 Physical Damage")!,SearchPreset.Exact);
Expect(twoAdds.Mods.Count==1 && twoAdds.Mods[0].Roll==55 && twoAdds.Mods[0].Label=="Adds 40 to 70 Physical Damage","repeated added damage must add up");
Expect(Prepare(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\nItem Level: 80\n--------\nMinions have 12% increased Made Up Stat")!).Skipped.Count==1,"plain copy must report an unknown mod");
var catalystAdds=Prepare(Request.Parse("""
Item Class: Rings
Rarity: Rare
X
Ruby Ring
--------
Quality (Physical Modifiers): +20% (augmented)
--------
Item Level: 80
--------
{ Prefix Modifier "A" (Tier: 1) — Damage, Physical, Attack }
Adds 7(5-7) to 13(10-13) Physical Damage to Attacks
""")!,SearchPreset.Exact).Mods.Single();
Expect(catalystAdds.Roll==11.5 && catalystAdds.Label=="Adds 8 to 15 Physical Damage to Attacks" && catalystAdds.RollPercent==-1,$"catalyst must scale each number: {catalystAdds.Roll} {catalystAdds.Label}");
Expect(Prepare(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\nItem Level: 80\n--------\n12% made up (руна)")! with {Language="ru"}).Skipped.Count==0,"an untranslated rune tag is not a modifier of the item");
// Text that is not a comparable modifier, and modifiers that must be reported.
Expect(Prepare(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\nItem Level: 80\n--------\n12% increased Made Up Stat (rune)")!).Skipped.Count==0,"an unknown rune is not a modifier of the item");
Expect(Prepare(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\nItem Level: 80\n--------\n-15% to Fire Resistance")!).Skipped.Count==1,"negative Rare roll must be reported");
Expect(Prepare(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\n12% increased Made Up Stat")!).Skipped.Count==1,"unknown mod must be reported without an item level");
foreach(var (clean,name) in new[] {
    (Request.Parse("Rarity: Magic\nGargantuan Life Flask\n--------\n3秒かけて920ライフを回復する\n75チャージ中10チャージを使用時に消費\n--------\nItem Level: 80")!,"flask text starting with a number"),
    (Request.Parse("Item Class: Wands\nRarity: Rare\nX\nWithered Wand\n--------\nItem Level: 80\n--------\nGrants Skill: Level 18 Chaos Bolt\n--------\n{ Suffix Modifier \"A\" (Tier: 1) }\n+30(26-30)% to Fire Resistance\n--------\nNote: ~price 10 divine")!,"priced wand"),
    (rareGear,"rare ring"),(tablet,"tablet"),(advancedTablet,"advanced tablet"),(weapon,"weapon"),(catalystRing,"catalyst ring"),(magic,"magic ring"),
    (Request.Parse("Item Class: Sceptres\nRarity: Rare\nX\nRattling Sceptre\n--------\nSpirit: 100\n--------\nItem Level: 80\n--------\nGrants Skill: Level 18 Skeletal Warrior Minion\n--------\n+30% to Fire Resistance")!,"sceptre"),
    (Request.Parse("Item Class: Life Flasks\nRarity: Magic\nSapping Gargantuan Life Flask of the Ample\n--------\nRecovers 920 Life over 3 Seconds\nConsumes 10 of 75 Charges on use\nCurrently has 75 Charges\n--------\nItem Level: 80\n--------\nRight click to drink. Can only hold charges while in belt.")!,"flask")})
{
    var missed=Prepare(clean).Skipped;
    Expect(missed.Count==0,$"false incomplete warning on {name}: "+string.Join(" ; ",missed));
}

// 5. Only the wearer's own resistance and attributes count toward totals.
foreach(var (holder,total) in new[] {("Minions have",61),("Allies in your Presence have",61),("Enemies in your Storms have",61)})
{
    var sceptre=Request.Parse($"Item Class: Sceptres\nRarity: Rare\nX\nRattling Sceptre\n--------\n{holder} +20% to all Elemental Resistances\n+30% to Fire Resistance\n+31% to Cold Resistance")!;
    var sum=Trade.Match(sceptre).SingleOrDefault(x=>x.Id=="pseudo.pseudo_total_elemental_resistance");
    Expect(sum?.Roll==total,$"'{holder}' resistance counted: {sum?.Roll}");
}
Expect(!Trade.Match(Request.Parse("Rarity: Rare\nX\nRattling Sceptre\n--------\nAllies in your Presence have +15% to all Elemental Resistances\n+30% to Fire Resistance")!).Any(x=>x.IsPseudo),"one own resistance must not create a total");

Expect(!Trade.Match(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\n+20% to Fire Resistance while on Low Life\n+31% to Cold Resistance")!).Any(x=>x.IsPseudo),"conditional resistance must not count");
var ownTotals=Trade.Match(Request.Parse("Rarity: Rare\nX\nRuby Ring\n--------\n+26% to Fire Resistance (implicit)\n+10% to all Elemental Resistances\n+12% to Fire and Cold Resistances\n+18 to Strength and Dexterity\n+5 to all Attributes\n+100 to maximum Life")!).Where(x=>x.IsPseudo).ToDictionary(x=>x.Id,x=>x.Roll);
Expect(ownTotals.GetValueOrDefault("pseudo.pseudo_total_elemental_resistance")==80 && ownTotals.GetValueOrDefault("pseudo.pseudo_total_attributes")==51 && ownTotals.GetValueOrDefault("pseudo.pseudo_total_life")==146,"own totals: "+string.Join(", ",ownTotals));

foreach(var (foreign,own,id) in new[] {
    ("Small Passive Skills in Radius also grant +5 to maximum Life","+20 to Strength","pseudo.pseudo_total_life"),
    ("+5 to maximum Life per Charm","+20 to Strength","pseudo.pseudo_total_life"),
    ("Minions have +5 to Strength","+50 to maximum Life","pseudo.pseudo_total_life"),
    ("Minions have +5 to all Attributes","+20 to Strength","pseudo.pseudo_total_attributes"),
    ("Minions have +5 to Dexterity","+20 to Strength","pseudo.pseudo_total_attributes")})
{
    var lines=new List<ModFilter> {new("explicit.a",foreign,5),new("explicit.b",own,20)};
    Trade.AddPseudoTotals(lines);
    Expect(!lines.Any(x=>x.Id==id),$"'{foreign}' counted toward {id}");
}

// 6. Skill levels are not rounded down.
var amulet=Request.Parse("Item Class: Amulets\nRarity: Rare\nX\nStellar Amulet\n--------\n+3 to Level of all Melee Skills")!;
foreach(var preset in new[]{SearchPreset.Quick,SearchPreset.Broad})
    Expect(Prepare(amulet,preset).Mods.Single().Minimum==3,$"skill level relaxed in {preset}");

// 3. A dropped filter is always reported, whatever the sample size.
var realClient=Pricing.Client;
try
{
    foreach(var (count,rejections) in new[]{(2,1),(4,1),(6,1),(6,2),(6,0)})
    {
        Pricing.Client=new HttpClient(new FakeTrade(count,rejections));
        var reply=await Pricing.Lookup("Test",complexSceptre,null,CancellationToken.None);
        Expect(reply.ComparableCount==count && reply.FilterNote.Contains("Corrupted")==(rejections>0) &&
            reply.FilterNote.Contains("Rarity")==(rejections>1) && !reply.Detail.Contains("omitted"),
            $"filter note with {count} offers and {rejections} rejections: '{reply.FilterNote}'");
    }
}
finally {Pricing.Client=realClient;}

if(regressions.Count>0)throw new Exception("V1.6.4 regressions:\n - "+string.Join("\n - ",regressions));
Console.WriteLine("V1.6.4 PASS");

// Rejects the first searches as too complex, then lists priced offers. Wide limits keep pacing out of the test.
sealed class FakeTrade(int offers,int rejections) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel)
    {
        // Accepts the retry only if the filter it was meant to drop is really gone.
        string sent=request.Content==null?"":await request.Content.ReadAsStringAsync(cancel);
        bool rejected=request.Method==HttpMethod.Post &&
            (rejections>0 && sent.Contains("\"corrupted\"") || rejections>1 && sent.Contains("\"rarity\""));
        string body=rejected?"{\"error\":{\"code\":2,\"message\":\"Query is too complex\"}}"
            :request.Method==HttpMethod.Post
                ?"{\"id\":\"q\",\"total\":"+offers+",\"result\":["+string.Join(",",Enumerable.Range(1,offers).Select(i=>$"\"r{i}\""))+"]}"
                :"{\"result\":["+string.Join(",",Enumerable.Range(1,offers).Select(i=>
                    "{\"listing\":{\"price\":{\"amount\":"+i+",\"currency\":\"divine\"},\"account\":{\"name\":\"s"+i+"\"}}}"))+"]}";
        var response=new HttpResponseMessage(rejected?System.Net.HttpStatusCode.BadRequest:System.Net.HttpStatusCode.OK) {Content=new StringContent(body)};
        response.Headers.Add("X-Rate-Limit-Rules","Ip");
        response.Headers.Add("X-Rate-Limit-Ip","1000:10:60");
        response.Headers.Add("X-Rate-Limit-Ip-State","1:10:0");
        return response;
    }
}
