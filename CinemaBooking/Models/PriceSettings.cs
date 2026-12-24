namespace CinemaBooking;

/// <summary>How ticket prices are derived from a movie's base (adult, standard seat) price.</summary>
public class PriceSettings
{
    public int StudentPercent { get; set; } = 90;
    public int ChildPercent { get; set; } = 60;
    public decimal VipSurcharge { get; set; } = 60m;
    public decimal AccessibleDiscount { get; set; } = 20m;

    public int PercentFor(TicketType type) => type switch
    {
        TicketType.Student => StudentPercent,
        TicketType.Child => ChildPercent,
        _ => 100
    };
}
