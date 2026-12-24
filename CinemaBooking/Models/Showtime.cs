namespace CinemaBooking;

/// <summary>One screening of a movie in a hall. Booking closes when it starts.</summary>
public class Showtime
{
    public int Id { get; set; }
    public int MovieId { get; set; }
    public int Hall { get; set; }
    public DateTime Start { get; set; }

    public bool IsClosed(DateTime now) => now >= Start;
}
