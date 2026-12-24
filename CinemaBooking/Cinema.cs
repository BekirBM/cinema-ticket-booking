using System.Text;

namespace CinemaBooking;

public class BookingException : Exception
{
    public BookingException(string message) : base(message) { }
}

/// <summary>Everything that is saved to the JSON file.</summary>
public class CinemaData
{
    public List<Movie> Movies { get; set; } = new();
    public List<Showtime> Showtimes { get; set; } = new();
    public List<Booking> Bookings { get; set; } = new();
    public PriceSettings Prices { get; set; } = new();
}

public record SeatOrder(Seat Seat, TicketType Type);

/// <summary>
/// The business logic of the cinema: hall layouts, prices, booking and
/// cancelling seats, managing movies and showtimes, and the sales numbers.
/// </summary>
public class Cinema
{
    public const string Rows = "ABCDEFGHIJ";
    public const int MaxSeatsPerBooking = 10;
    public static readonly TimeSpan CleaningTime = TimeSpan.FromMinutes(15);
    public static readonly string[] AgeRatings = { "G", "PG", "PG-13", "16+", "18+" };

    // Seats per row in each hall (every hall has rows A to J).
    public static readonly IReadOnlyDictionary<int, int> Halls = new Dictionary<int, int> { [1] = 14, [2] = 12, [3] = 10 };

    private const string CodeLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private readonly Dictionary<int, List<Seat>> layouts = new();
    private readonly Random random = new();

    public Cinema(CinemaData data) => Data = data;

    public CinemaData Data { get; set; }
    public List<Movie> Movies => Data.Movies;
    public List<Showtime> Showtimes => Data.Showtimes;
    public List<Booking> Bookings => Data.Bookings;
    public PriceSettings Prices => Data.Prices;

    // ------------------------------------------------------------------ seats and shows

    /// <summary>VIP seats fill the middle of rows F and G; accessible seats sit at both ends of the back row, next to the doors.</summary>
    public IReadOnlyList<Seat> SeatsFor(int hall)
    {
        if (layouts.TryGetValue(hall, out var seats)) return seats;
        int perRow = Halls.TryGetValue(hall, out int count) ? count : 12;
        seats = new List<Seat>();
        foreach (char row in Rows)
            for (int n = 1; n <= perRow; n++)
            {
                bool edge = n <= 2 || n > perRow - 2;
                var seatClass = row == 'J' && edge ? SeatClass.Accessible
                    : (row == 'F' || row == 'G') && !edge ? SeatClass.VIP : SeatClass.Standard;
                seats.Add(new Seat(row, n, seatClass));
            }
        return layouts[hall] = seats;
    }

    public Movie? MovieOf(Showtime show) => Movies.FirstOrDefault(m => m.Id == show.MovieId);
    public Showtime? GetShowtime(int id) => Showtimes.FirstOrDefault(s => s.Id == id);
    public string TitleOf(Showtime show) => MovieOf(show)?.Title ?? "(deleted movie)";
    public DateTime EndOf(Showtime show) => show.Start.AddMinutes(MovieOf(show)?.DurationMinutes ?? 120);

    public IEnumerable<Booking> ActiveBookingsFor(int showtimeId) =>
        Bookings.Where(b => b.ShowtimeId == showtimeId && !b.Cancelled);

    public HashSet<string> BookedSeatIds(int showtimeId) =>
        ActiveBookingsFor(showtimeId).SelectMany(b => b.Seats).Select(s => s.SeatId).ToHashSet();

    public int SeatsLeft(Showtime show) => SeatsFor(show.Hall).Count - BookedSeatIds(show.Id).Count;
    public double OccupancyPercent(Showtime show) => 100.0 * BookedSeatIds(show.Id).Count / SeatsFor(show.Hall).Count;
    public Showtime? NextShowtime(DateTime now) => Showtimes.Where(s => s.Start > now).MinBy(s => s.Start);

    /// <summary>Adult on a standard seat pays the base price; other ticket types pay a percentage, and the seat class adds or takes off a fixed amount.</summary>
    public decimal PriceFor(Movie movie, SeatClass seatClass, TicketType type)
    {
        decimal price = Math.Round(movie.BasePrice * Prices.PercentFor(type) / 100m, 2);
        if (seatClass == SeatClass.VIP) price += Prices.VipSurcharge;
        if (seatClass == SeatClass.Accessible) price -= Prices.AccessibleDiscount;
        return Math.Max(0, price);
    }

    // ------------------------------------------------------------------ booking

    public Booking Book(Showtime show, IReadOnlyList<SeatOrder> orders, string customerName, DateTime now, bool online = false)
    {
        string name = customerName.Trim();
        var movie = MovieOf(show) ?? throw new BookingException("This movie no longer exists.");
        if (show.IsClosed(now))
            throw new BookingException("This show has already started, so booking is closed.");
        if (orders.Count == 0)
            throw new BookingException("Select at least one seat on the map.");
        if (orders.Count > MaxSeatsPerBooking)
            throw new BookingException($"One booking can hold at most {MaxSeatsPerBooking} seats.");
        if (orders.DistinctBy(o => o.Seat.Id).Count() < orders.Count)
            throw new BookingException("The same seat was chosen twice.");
        if (name.Length < 3 || name.Length > 40 || name.Any(char.IsDigit))
            throw new BookingException("Please enter a full name (3 to 40 letters, no numbers).");
        if (movie.IsAdultsOnly && orders.Any(o => o.Type == TicketType.Child))
            throw new BookingException($"\"{movie.Title}\" is rated {movie.AgeRating}: child tickets cannot be sold for it.");
        var taken = BookedSeatIds(show.Id);
        var clash = orders.Where(o => taken.Contains(o.Seat.Id)).Select(o => o.Seat.Id).ToList();
        if (clash.Count > 0)
            throw new BookingException($"Already booked: {string.Join(", ", clash)}. Please pick other seats.");

        string code;
        do code = "CB-" + new string(Enumerable.Range(0, 5).Select(_ => CodeLetters[random.Next(CodeLetters.Length)]).ToArray());
        while (Bookings.Any(b => b.Code == code));

        var booking = new Booking
        {
            Code = code, ShowtimeId = show.Id, CustomerName = name, BookedAt = now, Online = online,
            MovieTitle = movie.Title, Hall = show.Hall, ShowStart = show.Start,
            Seats = orders.OrderBy(o => o.Seat.Row).ThenBy(o => o.Seat.Number).Select(o => new BookedSeat
            {
                SeatId = o.Seat.Id, SeatClass = o.Seat.Class, TicketType = o.Type,
                Price = PriceFor(movie, o.Seat.Class, o.Type)
            }).ToList()
        };
        Bookings.Add(booking);
        return booking;
    }

    public void Cancel(Booking booking, DateTime now)
    {
        if (booking.Cancelled) throw new BookingException($"Booking {booking.Code} is already cancelled.");
        if (booking.ShowStart <= now)
            throw new BookingException("The show has already started, so this booking can no longer be cancelled.");
        booking.Cancelled = true;
        booking.CancelledAt = now;
    }

    public IEnumerable<Booking> Search(string query) => Bookings
        .Where(b => b.Code.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    b.CustomerName.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
        .OrderByDescending(b => b.BookedAt);

    // ------------------------------------------------------------------ movies and showtimes

    /// <summary>Adds a movie when <paramref name="movie"/> is null, otherwise edits it.</summary>
    public Movie SaveMovie(Movie? movie, string title, string genre, int minutes, string rating, decimal price, string description)
    {
        title = title.Trim();
        if (title.Length == 0 || genre.Trim().Length == 0) throw new BookingException("Please enter a title and a genre.");
        if (minutes < 30 || minutes > 300) throw new BookingException("The duration must be between 30 and 300 minutes.");
        if (price <= 0) throw new BookingException("The base price must be more than zero.");
        if (Movies.Any(m => m != movie && m.Title.Equals(title, StringComparison.OrdinalIgnoreCase)))
            throw new BookingException($"A movie called \"{title}\" already exists.");
        if (movie is null)
        {
            movie = new Movie { Id = Movies.Count == 0 ? 1 : Movies.Max(m => m.Id) + 1 };
            Movies.Add(movie);
        }
        (movie.Title, movie.Genre, movie.DurationMinutes, movie.AgeRating, movie.BasePrice) = (title, genre.Trim(), minutes, rating, price);
        movie.Description = description.Trim();
        return movie;
    }

    /// <summary>Deletes a movie and its showtimes. Not allowed while customers hold tickets for an upcoming show.</summary>
    public void DeleteMovie(Movie movie, DateTime now)
    {
        int sold = Showtimes.Where(s => s.MovieId == movie.Id && !s.IsClosed(now)).Sum(s => ActiveBookingsFor(s.Id).Count());
        if (sold > 0)
            throw new BookingException($"\"{movie.Title}\" has {sold} active booking(s) for upcoming shows. Cancel them first.");
        Showtimes.RemoveAll(s => s.MovieId == movie.Id);
        Movies.Remove(movie);
    }

    public Showtime AddShowtime(Movie movie, int hall, DateTime start, DateTime now)
    {
        if (start <= now) throw new BookingException("A new showtime must be in the future.");
        DateTime end = start.AddMinutes(movie.DurationMinutes);
        if (Showtimes.FirstOrDefault(s => s.Hall == hall && start < EndOf(s) + CleaningTime && s.Start < end + CleaningTime) is { } clash)
            throw new BookingException($"Hall {hall} is busy: \"{TitleOf(clash)}\" runs {clash.Start:HH:mm}-{EndOf(clash):HH:mm} " +
                                       $"(plus {CleaningTime.TotalMinutes:0} min cleaning).");
        var show = new Showtime { Id = Showtimes.Count == 0 ? 1 : Showtimes.Max(s => s.Id) + 1, MovieId = movie.Id, Hall = hall, Start = start };
        Showtimes.Add(show);
        return show;
    }

    // ------------------------------------------------------------------ statistics

    public List<Booking> SoldOn(DateTime day) =>
        Bookings.Where(b => !b.Cancelled && b.BookedAt.Date == day.Date).OrderBy(b => b.BookedAt).ToList();

    public (string Title, int Tickets)? MostPopularOn(DateTime day) => SoldOn(day)
        .GroupBy(b => b.MovieTitle)
        .Select(g => ((string, int)?)(g.Key, g.Sum(b => b.Seats.Count)))
        .MaxBy(x => x!.Value.Item2);

    public string BuildSalesReport(DateTime now)
    {
        var sold = SoldOn(now);
        var seats = sold.SelectMany(b => b.Seats).ToList();
        var sb = new StringBuilder();
        sb.AppendLine("LUMEN CINEMA - SALES REPORT");
        sb.AppendLine(new string('=', 70));
        sb.AppendLine($"Date: {now:dddd d MMMM yyyy}          Generated at {now:HH:mm}");
        sb.AppendLine();
        sb.AppendLine($"Bookings today      : {sold.Count}");
        sb.AppendLine($"  on the web page   : {sold.Count(b => b.Online)}");
        sb.AppendLine($"Tickets sold today  : {seats.Count}");
        sb.AppendLine($"Revenue today       : {Formatting.Money(seats.Sum(s => s.Price))}");
        sb.AppendLine($"Cancelled today     : {Bookings.Count(b => b.CancelledAt?.Date == now.Date)}");
        if (MostPopularOn(now) is { } top) sb.AppendLine($"Most popular movie  : {top.Title} ({top.Tickets} tickets)");
        sb.AppendLine();

        sb.AppendLine($"{"BY MOVIE",-34}{"Tickets",9}{"Revenue",12}");
        foreach (var g in sold.GroupBy(b => b.MovieTitle).OrderByDescending(g => g.Sum(b => b.Total)))
            sb.AppendLine($"  {g.Key,-32}{g.Sum(b => b.Seats.Count),9}{Formatting.Money(g.Sum(b => b.Total)),12}");
        sb.AppendLine();
        sb.AppendLine($"{"BY TICKET TYPE / SEAT CLASS",-34}{"Tickets",9}{"Revenue",12}");
        var groups = seats.GroupBy(s => s.TicketType.ToString()).Concat(seats.GroupBy(s => s.SeatClass.ToString()));
        foreach (var g in groups)
            sb.AppendLine($"  {g.Key,-32}{g.Count(),9}{Formatting.Money(g.Sum(s => s.Price)),12}");
        sb.AppendLine();

        sb.AppendLine("BOOKINGS MADE TODAY");
        foreach (var b in sold)
            sb.AppendLine($"  {b.Code,-10}{b.BookedAt,-7:HH:mm}{b.CustomerName,-18}{b.MovieTitle,-26}{b.Seats.Count,3}{Formatting.Money(b.Total),10}");
        if (sold.Count == 0) sb.AppendLine("  (none yet)");
        return sb.ToString();
    }
}
