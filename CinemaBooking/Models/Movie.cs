using System.Text.Json.Serialization;

namespace CinemaBooking;

public class Movie
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Genre { get; set; } = "";
    public int DurationMinutes { get; set; }
    public string AgeRating { get; set; } = "PG";

    /// <summary>Price of an adult ticket on a standard seat. Other prices are worked out from it.</summary>
    public decimal BasePrice { get; set; }

    // Shown on the web page. Image is a file in the Web folder; without one the page draws a simple poster.
    public string Description { get; set; } = "";
    public string Image { get; set; } = "";

    [JsonIgnore] public string DurationText => $"{DurationMinutes / 60}h {DurationMinutes % 60:00}m";

    // Children cannot buy tickets for these ratings.
    [JsonIgnore] public bool IsAdultsOnly => AgeRating is "16+" or "18+";
}
