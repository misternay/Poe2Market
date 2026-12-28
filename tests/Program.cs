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
