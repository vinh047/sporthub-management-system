using SportHub.Domain.Entities.Facility;

namespace SportHub.Application.Services;

public static class SocialTimeSlotPolicy
{
    public static bool IsConfiguredContiguousRange(
        IEnumerable<TimeSlot> configuredSlots,
        TimeOnly start,
        TimeOnly end)
    {
        if (start >= end)
            return false;

        var slots = configuredSlots.OrderBy(slot => slot.SlotIndex).ToList();
        for (var startIndex = 0; startIndex < slots.Count; startIndex++)
        {
            if (slots[startIndex].StartTime != start)
                continue;

            var boundary = start;
            for (var index = startIndex; index < slots.Count; index++)
            {
                var slot = slots[index];
                if (slot.StartTime != boundary || slot.EndTime <= slot.StartTime)
                    break;

                boundary = slot.EndTime;
                if (boundary == end)
                    return true;
                if (boundary > end)
                    break;
            }
        }

        return false;
    }
}
