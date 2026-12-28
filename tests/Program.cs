using Poe2Market;
var m=Market.Read(Path.Combine(File.ReadAllText("gamehelper.txt").Trim(),"Plugins","LootValue","price_cache.json"));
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
