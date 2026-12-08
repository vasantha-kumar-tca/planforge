namespace ReqMapper.Application.Helpers.WhatIf;

/// <summary>
/// Turns a name the user wrote into people. People on the plan come first: a full name match wins over a first name
/// match, case does not matter, and only when nobody on the plan fits are the pool members tried the same way.
/// Zero people is an unknown name; two or more is a question for the user.
/// </summary>
public static class WhatIfPersonResolver
{
    public static IReadOnlyList<WhatIfPerson> Resolve(string name, WhatIfPeople people)
    {
        ArgumentNullException.ThrowIfNull(people);

        string wanted = name.Trim();
        foreach (bool onPlan in new[] { true, false })
        {
            List<WhatIfPerson> group = [.. people.All.Where(person => person.OnPlan == onPlan)];
            List<WhatIfPerson> byFullName = [.. group.Where(person => string.Equals(person.Name, wanted, StringComparison.OrdinalIgnoreCase))];
            if (byFullName.Count > 0)
            {
                return byFullName;
            }

            List<WhatIfPerson> byFirstName = [.. group.Where(person => string.Equals(FirstName(person.Name), wanted, StringComparison.OrdinalIgnoreCase))];
            if (byFirstName.Count > 0)
            {
                return byFirstName;
            }
        }

        return [];
    }

    private static string FirstName(string fullName)
    {
        string trimmed = fullName.Trim();
        int space = trimmed.IndexOf(' ', StringComparison.Ordinal);
        return space < 0 ? trimmed : trimmed[..space];
    }
}
