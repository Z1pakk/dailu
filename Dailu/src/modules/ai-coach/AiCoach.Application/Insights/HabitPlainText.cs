namespace AiCoach.Application.Insights;

/// <summary>A plain line about one habit, for when the AI wrote none.</summary>
public static class HabitPlainText
{
    public static string From(int planned, int done, int logged)
    {
        if (logged == 0)
        {
            return "Nothing was logged.";
        }

        if (planned == 0)
        {
            return $"Logged on {Days(logged)}. It has no weekly plan.";
        }

        // fewer done than logged: some days stayed below the target
        if (done < logged)
        {
            return $"Logged on {Days(logged)}, reached the target on {done}.";
        }

        return $"Done on {Days(done)}, planned {planned}.";
    }

    private static string Days(int count)
    {
        if (count == 1)
        {
            return "1 day";
        }

        return $"{count} days";
    }
}
