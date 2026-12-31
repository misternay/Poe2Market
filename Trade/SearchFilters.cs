using System.Text;
using System.Text.RegularExpressions;

namespace Poe2Market;

public enum SearchPreset
{
    Quick,
    Exact,
    Broad,
    Base
}

public enum CorruptedOption
{
    Any,
    NotCorrupted,
    Corrupted
}

public sealed class PropertyFilter(string group,string field,string label,double value,bool decimals=false)
{
    public string Group=group, Field=field, Label=label;
    public double Value=value;
    public double Minimum=value;
    public bool Selected;
    public bool Decimals=decimals;
    public double ScaledMinimum(double scale) => Decimals ? Math.Round(Value*scale,2) : Math.Floor(Value*scale);
}

public sealed class SearchOptions
{
    public CorruptedOption Corrupted = CorruptedOption.Any;
    public bool MatchSockets;
    public int MinSockets;
    public string Currency = "";
    public string ListedWithin = "";
    public List<PropertyFilter> Properties = new();
}

public sealed class ModFilter(string id,string line,double min,double? roll=null)
{
    public string Id=id, Label=line;
    public double Roll=roll ?? min;
    public double Minimum=min;
    public bool Selected;
    public char Affix;
    public int Tier;
    public int RollPercent=-1;
    public bool IsPseudo => Id.StartsWith("pseudo.",StringComparison.Ordinal);
    public bool CoveredByPseudo;
    public bool UsesMaximum => Id=="explicit.stat_2905515354";
    public bool IsUsesRemaining => Id=="pseudo.pseudo_number_of_uses_remaining";
    public string[] Alternatives=Array.Empty<string>();
    public bool ExactLevel => Id.StartsWith("skill.",StringComparison.Ordinal);
    public string SkillName => Regex.Replace(Label,@"^Grants Skill: Level [\d.]+(?:\([^)]*\))? ","",RegexOptions.IgnoreCase);
    public bool Legacy => Id.StartsWith("explicit.stat_264262054|",StringComparison.Ordinal);
    public bool KeepsVariant => ExactLevel || Legacy || Id=="explicit.stat_1004313259"
        || Id.StartsWith("enchant.",StringComparison.Ordinal)
        || Id.StartsWith("desecrated.",StringComparison.Ordinal)
        || Id.StartsWith("implicit.",StringComparison.Ordinal) && Roll==0;
    public bool IsCharmSlot => Id.StartsWith("implicit.",StringComparison.Ordinal)
        && Label.Contains("Charm Slot",StringComparison.OrdinalIgnoreCase);
    public bool IsSkillLevel => Label.Contains("to Level of",StringComparison.OrdinalIgnoreCase);
    public bool KeepsExactRoll => UsesMaximum || ExactLevel || IsSkillLevel || IsCharmSlot || Legacy || Roll<=0;
    public double ScaledMinimum(double scale) => KeepsExactRoll ? Roll : Math.Floor(Roll*scale);
    public string BadgeText()
    {
        var sb=new StringBuilder();
        if(Affix is 'P' or 'S')sb.Append(Tier>0?$"{Affix}{Tier}":Affix.ToString());
        if(RollPercent>=0)
        {
            if(sb.Length>0)sb.Append(' ');
            sb.Append(RollPercent).Append('%');
        }
        return sb.ToString();
    }
}
