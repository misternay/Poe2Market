using GameHelper;
using GameHelper.RemoteObjects.Components;

namespace Poe2Market;

public static class UnidentifiedLookup
{
    public static string? TryIdentifyUnique(Market? market,string league,string baseType,out List<UniqueCandidate> candidates)
    {
        candidates=Trends.GetUniqueCandidates(market,league,baseType);

        // 1. Check MouseOverEntity RenderItem art path via public GameHelper API
        try
        {
            var hovered=Core.States.InGameStateObject?.MouseOverEntity;
            if(hovered!=null && hovered.IsValid &&
               hovered.TryGetComponent<RenderItem>(out var ri) && !string.IsNullOrWhiteSpace(ri.ResourcePath))
            {
                string basename=Path.GetFileNameWithoutExtension(ri.ResourcePath);
                if(!string.IsNullOrWhiteSpace(basename))
                {
                    if(market!=null && market.ArtBasenameToName.TryGetValue(basename,out var nameFromLoot) && !string.IsNullOrWhiteSpace(nameFromLoot))
                        return nameFromLoot;
                    if(Trends.LookupUniqueByArtBasename(league,basename) is { } trend && !string.IsNullOrWhiteSpace(trend.Name))
                        return trend.Name;
                }
            }
        }
        catch(Exception){}

        // 2. If only one Unique exists for this base type, identify it directly
        if(candidates.Count==1)
            return candidates[0].Name;

        return null;
    }
}
