using System.Globalization;

namespace CinemaBooking;

public static class Formatting
{
    // The web page writes prices the same way (see money() in Web/script.js).
    public static string Money(decimal amount) => amount.ToString("0.##", CultureInfo.InvariantCulture) + " TL";

    /// <summary>Countdown text; seconds are shown only when asked for (the clock), not in the grids.</summary>
    public static string Countdown(TimeSpan span, bool seconds = true)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        if (span.TotalDays >= 1) return $"{(int)span.TotalDays}d {span.Hours}h";
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours}h {span.Minutes:00}m" + (seconds ? $" {span.Seconds:00}s" : "");
        return $"{span.Minutes}m" + (seconds ? $" {span.Seconds:00}s" : "");
    }
}
