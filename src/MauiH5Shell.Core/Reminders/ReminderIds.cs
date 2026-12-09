namespace MauiH5Shell.Core.Reminders;

public static class ReminderIds
{
    public const int LegacyId = 1001;
    public const int FirstId = 1_000_000;
    public const int LastId = 1_009_999;

    public static bool IsOwned(int id)
    {
        return id == LegacyId || id is >= FirstId and <= LastId;
    }

    public static int Allocate(IEnumerable<int> occupiedIds)
    {
        ArgumentNullException.ThrowIfNull(occupiedIds);
        var occupied = occupiedIds.ToHashSet();
        for (var id = FirstId; id <= LastId; id++)
        {
            if (!occupied.Contains(id))
            {
                return id;
            }
        }

        throw new InvalidOperationException("No reminder identifiers are available.");
    }
}
