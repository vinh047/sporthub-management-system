using SportHub.Application.Services;
using SportHub.Domain.Entities.Facility;

namespace SportHub.Tests;

public sealed class SocialTimeSlotPolicyTests
{
    private static readonly TimeSlot[] Slots =
    [
        new() { SlotIndex = 1, StartTime = new TimeOnly(8, 0), EndTime = new TimeOnly(9, 0) },
        new() { SlotIndex = 2, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 0) },
        new() { SlotIndex = 3, StartTime = new TimeOnly(11, 0), EndTime = new TimeOnly(12, 0) }
    ];

    [Theory]
    [InlineData(8, 0, 9, 0)]
    [InlineData(8, 0, 10, 0)]
    [InlineData(9, 0, 10, 0)]
    public void Accepts_exact_single_or_contiguous_slot_boundaries(int startHour, int startMinute, int endHour, int endMinute)
        => Assert.True(SocialTimeSlotPolicy.IsConfiguredContiguousRange(
            Slots, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute)));

    [Theory]
    [InlineData(8, 30, 9, 0)]
    [InlineData(8, 0, 9, 30)]
    [InlineData(8, 0, 12, 0)]
    [InlineData(10, 0, 10, 30)]
    [InlineData(10, 0, 9, 0)]
    public void Rejects_partial_reversed_or_gapped_boundaries(int startHour, int startMinute, int endHour, int endMinute)
        => Assert.False(SocialTimeSlotPolicy.IsConfiguredContiguousRange(
            Slots, new TimeOnly(startHour, startMinute), new TimeOnly(endHour, endMinute)));
}
