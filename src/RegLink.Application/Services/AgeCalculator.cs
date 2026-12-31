using RegLink.Application.Models;

namespace RegLink.Application.Services;

public static class AgeCalculator
{
    public static int CalculateCompletedYears(DateOnly dateOfBirth, DateOnly asOfDate)
    {
        var age = asOfDate.Year - dateOfBirth.Year;
        if (dateOfBirth > asOfDate.AddYears(-age))
        {
            age--;
        }
        return age;
    }

    public static bool MatchesCategory(int age, AgeCategoryRule rule)
    {
        if (rule.MinAge.HasValue && age < rule.MinAge.Value)
        {
            return false;
        }
        if (rule.MaxAge.HasValue && age > rule.MaxAge.Value)
        {
            return false;
        }
        return true;
    }

    public static AgeCategoryRule? SuggestCategory(int age, IReadOnlyList<AgeCategoryRule> rules)
    {
        return rules.FirstOrDefault(r => MatchesCategory(age, r));
    }
}
