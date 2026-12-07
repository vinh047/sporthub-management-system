namespace SportHub.Application.DTOs.Social;

public record SocialTimeSlotDto(int Id, int SlotIndex, TimeOnly StartTime, TimeOnly EndTime);
