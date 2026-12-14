namespace Backend.Services;

public static class SessionSettings
{
    public static int GetLifetimeDays(IConfiguration configuration)
    {
        int days = configuration.GetValue<int>(
            "Authentication:SessionLifetimeDays", 30);

        if (days < 1 || days > 30)
        {
            throw new ArgumentOutOfRangeException(
                nameof(days),
                "Session lifetime must be between 1 and 30 days.");
        }

        return days;
    }
}