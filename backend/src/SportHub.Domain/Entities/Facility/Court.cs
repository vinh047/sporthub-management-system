using SportHub.Domain.Common;

namespace SportHub.Domain.Entities.Facility;

public class Court : BaseEntity
{
    public int FacilityId { get; set; }
    public int SportId { get; set; }
    public string CourtName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public Facility Facility { get; set; } = null!;
    public Sport Sport { get; set; } = null!;
    public ICollection<CourtMaintenance> Maintenances { get; set; } = [];
    public ICollection<Booking.BookingDetail> BookingDetails { get; set; } = [];
}
