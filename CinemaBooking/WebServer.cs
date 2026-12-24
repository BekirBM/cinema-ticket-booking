using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CinemaBooking;

public record SeatRequest(string? Id, TicketType Type);
public record BookingRequest(int ShowId, string? Name, List<SeatRequest>? Seats);

/// <summary>
/// A small web server inside the desktop app. It sends the files in the Web
/// folder to the browser and answers the page's questions (/api/...) from the
/// same Cinema object the main window uses, so both always show the same data.
/// It only listens on this computer (localhost).
/// </summary>
public class WebServer
{
    public const string Address = "http://localhost:5080/";
    private const int MaxRequestBytes = 20_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private readonly string webFolder = Path.Combine(AppContext.BaseDirectory, "Web");
    private readonly HttpListener listener = new();
    private readonly Cinema cinema;

    public WebServer(Cinema cinema) => this.cinema = cinema;

    /// <summary>Raised after a customer books on the web page.</summary>
    public event Action<Booking>? BookingMade;

    /// <summary>
    /// Call this from the window's own thread. Every "await" below then continues on that
    /// thread, so web requests and button clicks never change the cinema at the same time.
    /// </summary>
    public void Start()
    {
        listener.Prefixes.Add(Address);
        listener.Start();
        _ = AcceptRequestsAsync();
    }

    public void Stop() => listener.Close();

    private async Task AcceptRequestsAsync()
    {
        while (listener.IsListening)
        {
            try
            {
                _ = AnswerAsync(await listener.GetContextAsync());
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                // Happens when the app closes; the loop then ends.
            }
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        int status = 200;
        string type = "application/json; charset=utf-8";
        byte[] body;
        try
        {
            string path = context.Request.Url!.AbsolutePath;
            if (path.StartsWith("/api/"))
                body = JsonSerializer.SerializeToUtf8Bytes(await AnswerApiAsync(path, context.Request), Json);
            else
                (body, type) = ReadWebFile(path);
        }
        catch (Exception ex)
        {
            status = ex is BookingException or JsonException ? 400 : ex is FileNotFoundException ? 404 : 500;
            string message = ex is BookingException ? ex.Message : "Sorry, that did not work. Please try again.";
            body = JsonSerializer.SerializeToUtf8Bytes(new { error = message }, Json);
            type = "application/json; charset=utf-8";
        }

        try
        {
            context.Response.StatusCode = status;
            context.Response.ContentType = type;
            context.Response.Headers["Cache-Control"] = "no-cache";
            context.Response.ContentLength64 = body.Length;
            await context.Response.OutputStream.WriteAsync(body);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
        {
            // The browser closed the page before the answer arrived.
        }
    }

    private (byte[] Body, string Type) ReadWebFile(string path)
    {
        string name = path == "/" ? "index.html" : Uri.UnescapeDataString(path.TrimStart('/'));
        string file = Path.GetFullPath(Path.Combine(webFolder, name));
        // Never send anything from outside the Web folder.
        if (!file.StartsWith(webFolder + Path.DirectorySeparatorChar) || !File.Exists(file)) throw new FileNotFoundException();
        string type = Path.GetExtension(file) switch
        {
            ".html" => "text/html; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".js" => "text/javascript; charset=utf-8",
            ".jpg" => "image/jpeg",
            _ => "application/octet-stream"
        };
        return (File.ReadAllBytes(file), type);
    }

    // ------------------------------------------------------------------ api

    private async Task<object> AnswerApiAsync(string path, HttpListenerRequest request) => (request.HttpMethod, path) switch
    {
        ("GET", "/api/cinema") => DescribeCinema(DateTime.Now),
        ("GET", "/api/seats") => DescribeSeats(request.QueryString["show"], DateTime.Now),
        ("POST", "/api/bookings") => await BookAsync(request),
        _ => throw new FileNotFoundException()
    };

    /// <summary>Every movie with its prices and the shows that can still be booked.</summary>
    private object DescribeCinema(DateTime now) => new
    {
        maxSeats = Cinema.MaxSeatsPerBooking,
        vipSurcharge = cinema.Prices.VipSurcharge,
        accessibleDiscount = cinema.Prices.AccessibleDiscount,
        movies = cinema.Movies.Select(m => new
        {
            m.Id, m.Title, m.Genre, m.AgeRating, m.Description, m.Image,
            duration = m.DurationText,
            prices = PricesFor(m, SeatClass.Standard),
            shows = cinema.Showtimes.Where(s => s.MovieId == m.Id && !s.IsClosed(now)).OrderBy(s => s.Start)
                .Select(s => new { s.Id, label = ShowLabelWithSeats(s) })
        })
    };

    private object DescribeSeats(string? showId, DateTime now)
    {
        var show = FindShow(int.TryParse(showId, out int id) ? id : 0);
        if (show.IsClosed(now)) throw new BookingException("This show has already started, so booking is closed.");
        var movie = cinema.MovieOf(show)!;
        var booked = cinema.BookedSeatIds(show.Id);
        return new
        {
            show.Id,
            label = ShowLabelWithSeats(show),
            seats = cinema.SeatsFor(show.Hall).Select(s => new { s.Id, s.Row, s.Number, seatClass = s.Class, booked = booked.Contains(s.Id) }),
            prices = Enum.GetValues<SeatClass>().ToDictionary(c => c.ToString(), c => PricesFor(movie, c))
        };
    }

    private async Task<object> BookAsync(HttpListenerRequest request)
    {
        // Asking for JSON also stops other websites from sending bookings here behind the user's back.
        if (request.ContentType?.StartsWith("application/json") != true || request.ContentLength64 is < 0 or > MaxRequestBytes)
            throw new BookingException("The booking could not be read.");
        var order = await JsonSerializer.DeserializeAsync<BookingRequest>(request.InputStream, Json)
            ?? throw new BookingException("The booking could not be read.");

        var show = FindShow(order.ShowId);
        var seats = cinema.SeatsFor(show.Hall);
        var orders = (order.Seats ?? new()).Select(r => new SeatOrder(
            seats.FirstOrDefault(s => s.Id == r?.Id) ?? throw new BookingException("One of the seats does not exist."), r.Type)).ToList();
        var booking = cinema.Book(show, orders, order.Name ?? "", DateTime.Now, online: true);
        BookingMade?.Invoke(booking);
        return new
        {
            booking.Code, name = booking.CustomerName, movie = booking.MovieTitle, show = ShowLabel(show),
            seats = booking.Seats.Select(s => $"{s.SeatId} ({s.TicketType})"), booking.Total
        };
    }

    private Showtime FindShow(int id) => cinema.GetShowtime(id) is { } show && cinema.MovieOf(show) is not null
        ? show : throw new BookingException("This show is no longer available. Please choose another one.");

    /// <summary>Ticket type and price. Child is left out when the movie is not for children.</summary>
    private Dictionary<string, decimal> PricesFor(Movie movie, SeatClass seatClass) => Enum.GetValues<TicketType>()
        .Where(t => t != TicketType.Child || !movie.IsAdultsOnly)
        .ToDictionary(t => t.ToString(), t => cinema.PriceFor(movie, seatClass, t));

    private static string ShowLabel(Showtime show) =>
        show.Start.ToString("ddd d MMM HH:mm", CultureInfo.InvariantCulture) + $", Hall {show.Hall}";

    private string ShowLabelWithSeats(Showtime show) => $"{ShowLabel(show)} ({cinema.SeatsLeft(show)} seats left)";
}
