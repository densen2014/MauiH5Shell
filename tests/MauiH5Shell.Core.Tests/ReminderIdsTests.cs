using MauiH5Shell.Core.Reminders;

namespace MauiH5Shell.Core.Tests;

public class ReminderIdsTests
{
    [Fact]
    public void AllocatesFirstFreeIdAndDoesNotReuseOccupiedIds()
    {
        Assert.Equal(ReminderIds.FirstId + 1, ReminderIds.Allocate([ReminderIds.LegacyId, ReminderIds.FirstId, ReminderIds.FirstId + 2]));
    }

    [Theory]
    [InlineData(ReminderIds.LegacyId, true)]
    [InlineData(ReminderIds.FirstId, true)]
    [InlineData(ReminderIds.LastId, true)]
    [InlineData(ReminderIds.FirstId - 1, false)]
    [InlineData(ReminderIds.LastId + 1, false)]
    public void RecognizesOwnedIds(int id, bool expected)
    {
        Assert.Equal(expected, ReminderIds.IsOwned(id));
    }

    [Fact]
    public void FailsExplicitlyWhenAllIdsAreOccupied()
    {
        var occupied = Enumerable.Range(ReminderIds.FirstId, ReminderIds.LastId - ReminderIds.FirstId + 1);
        Assert.Throws<InvalidOperationException>(() => ReminderIds.Allocate(occupied));
    }
}
