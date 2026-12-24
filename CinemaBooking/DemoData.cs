namespace CinemaBooking;

/// <summary>Fills the cinema with made-up movies, three days of shows and some bookings, so the app can be presented quickly.</summary>
public static class DemoData
{
    private static readonly string[] FirstNames = { "Lina", "Omar", "Sara", "Yusuf", "Maya", "Adam", "Noor", "Karim", "Elif", "Hana", "Zaid", "Leyla" };
    private static readonly string[] LastNames = { "Haddad", "Demir", "Khalil", "Aydin", "Nasser", "Kaya", "Saleh", "Yilmaz" };

    public static CinemaData Create(DateTime now)
    {
        var cinema = new Cinema(new CinemaData());
        var random = new Random(7);

        void Add(string title, string genre, int minutes, string rating, decimal price, string description, string image = "") =>
            cinema.SaveMovie(null, title, genre, minutes, rating, price, description).Image = image;

        Add("The Lost City", "Adventure", 112, "PG", 200, "An explorer follows an old map into the misty mountains and finds a city that was never meant to be found.", "images/lost-city.jpg");
        Add("Space Adventure", "Sci-Fi", 125, "PG-13", 250, "A young crew sets off for a distant planet, and their first mission does not go to plan.", "images/space-adventure.jpg");
        Add("The Last Journey", "Drama", 118, "PG", 300, "An old traveller takes the long road home, meeting the people they left behind along the way.", "images/last-journey.jpg");
        Add("The Lantern Keeper", "Drama", 128, "PG-13", 220, "The last keeper of a lonely lighthouse has one winter to teach a stranger how to keep the flame alive.");
        Add("Orbit of Ash", "Sci-Fi", 142, "PG-13", 260, "A repair crew above a burned-out planet picks up a signal from the surface.");
        Add("Midnight at Velvet Pier", "Thriller", 116, "16+", 240, "A night guard finds the same locked suitcase on the pier three nights in a row.");
        Add("Pocket Dragons", "Animation", 94, "G", 180, "Two sisters hide a family of tiny dragons in the school greenhouse.");
        Add("Laughing Gas Station", "Comedy", 101, "PG", 190, "The worst petrol station on the motorway has one weekend to win an award.");
        Add("Hollow Pines", "Horror", 108, "18+", 240, "Four friends rent a cabin in a forest where no birds sing.");
        Add("Ten Miles of Paper Kites", "Adventure", 120, "PG", 210, "A boy follows a line of paper kites across the country to find who is flying them.");

        // Three days of shows: each hall starts at a different time and runs films back to back.
        int next = 0;
        for (int day = 0; day < 3; day++)
            foreach (int hall in Cinema.Halls.Keys)
            {
                DateTime start = now.Date.AddDays(day).AddHours(10).AddMinutes(30 * hall);
                while (true)
                {
                    var movie = cinema.Movies[next++ % cinema.Movies.Count];
                    DateTime end = start.AddMinutes(movie.DurationMinutes);
                    if (end > now.Date.AddDays(day + 1).AddMinutes(-10)) break;
                    cinema.Showtimes.Add(new Showtime { Id = cinema.Showtimes.Count + 1, MovieId = movie.Id, Hall = hall, Start = start });
                    end += Cinema.CleaningTime;
                    start = end.Date.AddHours(end.Hour).AddMinutes(Math.Ceiling(end.Minute / 15.0) * 15); // round up to :00/:15/:30/:45
                }
            }

        // Bookings: groups of 1-4 sitting together. Shows today are busier than later ones.
        foreach (var show in cinema.Showtimes)
        {
            var movie = cinema.MovieOf(show)!;
            bool today = show.Start.Date == now.Date;
            for (int i = random.Next(today ? 6 : 2, today ? 16 : 8); i > 0; i--)
            {
                var rowSeats = cinema.SeatsFor(show.Hall).Where(s => s.Row == Cinema.Rows[random.Next(Cinema.Rows.Length)]).ToList();
                int size = random.Next(1, 5);
                var orders = rowSeats.Skip(random.Next(rowSeats.Count - size + 1)).Take(size).Select(s => new SeatOrder(s,
                    random.Next(100) switch { < 60 => TicketType.Adult, < 82 => TicketType.Student, _ when movie.IsAdultsOnly => TicketType.Student, _ => TicketType.Child })).ToList();
                // Booked some time before the show, and never in the future.
                DateTime latest = show.Start.AddMinutes(-10) < now ? show.Start.AddMinutes(-10) : now;
                string name = $"{FirstNames[random.Next(FirstNames.Length)]} {LastNames[random.Next(LastNames.Length)]}";
                try
                {
                    var booking = cinema.Book(show, orders, name, latest.AddMinutes(-random.Next(5, 600)), online: random.Next(3) == 0);
                    if (random.Next(13) == 0 && booking.BookedAt.AddMinutes(20) < now && booking.ShowStart > booking.BookedAt.AddMinutes(30))
                        cinema.Cancel(booking, booking.BookedAt.AddMinutes(20)); // a few customers changed their minds
                }
                catch (BookingException)
                {
                    // One of the seats was already taken: skip this group.
                }
            }
        }
        return cinema.Data;
    }
}
