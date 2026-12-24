using System.Text.Json.Serialization;

namespace CinemaBooking;

public enum TicketType { Adult, Student, Child }

/// <summary>One seat inside a booking, with the price that was charged for it.</summary>
public class BookedSeat
{
    public string SeatId { get; set; } = "";
    public SeatClass SeatClass { get; set; }
    public TicketType TicketType { get; set; }
    public decimal Price { get; set; }
}

public class Booking
{
    public string Code { get; set; } = "";
    public int ShowtimeId { get; set; }
    public string CustomerName { get; set; } = "";
    public DateTime BookedAt { get; set; }
    public List<BookedSeat> Seats { get; set; } = new();
    public bool Online { get; set; }    // booked on the web page, not at the desk
    public bool Cancelled { get; set; }
    public DateTime? CancelledAt { get; set; }

    // A copy of the show details, so the ticket still reads correctly if the movie is deleted later.
    public string MovieTitle { get; set; } = "";
    public int Hall { get; set; }
    public DateTime ShowStart { get; set; }

    [JsonIgnore] public decimal Total => Seats.Sum(s => s.Price);
    [JsonIgnore] public string SeatList => string.Join(", ", Seats.Select(s => s.SeatId));
}
