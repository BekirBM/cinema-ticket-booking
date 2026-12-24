namespace CinemaBooking;

/// <summary>Dialog to add, edit and delete movies, change the price rules and add showtimes.</summary>
public class MoviesForm : Form
{
    private readonly Cinema cinema;
    private readonly DataGridView movieGrid = new()
    {
        Location = new Point(20, 20), Size = new Size(560, 290), ReadOnly = true, AllowUserToAddRows = false,
        RowHeadersVisible = false, MultiSelect = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Color.White
    };
    private readonly TextBox titleBox = new();
    private readonly TextBox descriptionBox = new();
    private readonly ComboBox genreBox = new();
    private readonly ComboBox ratingBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown durationBox = new() { Minimum = 30, Maximum = 300, Value = 110 };
    private readonly NumericUpDown priceBox = new() { Minimum = 1, Maximum = 2000, DecimalPlaces = 2, Increment = 5, Value = 200 };
    private readonly NumericUpDown studentBox = new() { Minimum = 10, Maximum = 100 };
    private readonly NumericUpDown childBox = new() { Minimum = 10, Maximum = 100 };
    private readonly NumericUpDown vipBox = new() { Maximum = 500, DecimalPlaces = 2, Increment = 5 };
    private readonly NumericUpDown accessibleBox = new() { Maximum = 200, DecimalPlaces = 2, Increment = 5 };
    private readonly ComboBox hallBox = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly DateTimePicker startPicker = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd d MMM  HH:mm" };

    public MoviesForm(Cinema cinema)
    {
        this.cinema = cinema;
        Text = "Manage movies and prices";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(900, 560);

        foreach (string column in new[] { "Title", "Genre", "Length", "Rating", "Base price", "Upcoming shows" })
            movieGrid.Columns.Add(column.Replace(" ", ""), column);
        movieGrid.Columns[0].FillWeight = 200;
        movieGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        movieGrid.ColumnHeadersHeight = 28;
        movieGrid.SelectionChanged += (_, _) => LoadSelectedMovie();

        // Movie details.
        var details = new GroupBox { Text = "Movie details", Location = new Point(20, 320), Size = new Size(560, 212) };
        genreBox.Items.AddRange(new object[] { "Action", "Adventure", "Animation", "Comedy", "Drama", "Horror", "Sci-Fi", "Thriller" });
        ratingBox.Items.AddRange(Cinema.AgeRatings);
        ratingBox.SelectedIndex = 1;
        AddField(details, "Title", titleBox, 20, 30, 80, 440);
        AddField(details, "Genre", genreBox, 20, 66, 80, 160);
        AddField(details, "Rating", ratingBox, 290, 66, 80, 150);
        AddField(details, "Minutes", durationBox, 20, 102, 80, 160);
        AddField(details, "Base price", priceBox, 290, 102, 80, 150);
        AddField(details, "Web text", descriptionBox, 20, 138, 80, 440);
        AddButton(details, "Add as new", 20, 172, () => SaveMovie(null));
        AddButton(details, "Save changes", 170, 172, () => SaveMovie(SelectedMovie ?? throw new BookingException("Select a movie first.")));
        AddButton(details, "Delete", 400, 172, DeleteMovie).ForeColor = Color.Firebrick;

        // Price rules.
        var prices = new GroupBox { Text = "Ticket prices", Location = new Point(600, 20), Size = new Size(280, 230) };
        (studentBox.Value, childBox.Value) = (cinema.Prices.StudentPercent, cinema.Prices.ChildPercent);
        (vipBox.Value, accessibleBox.Value) = (cinema.Prices.VipSurcharge, cinema.Prices.AccessibleDiscount);
        AddField(prices, "Student %", studentBox, 16, 30, 150, 100);
        AddField(prices, "Child %", childBox, 16, 66, 150, 100);
        AddField(prices, "VIP extra", vipBox, 16, 102, 150, 100);
        AddField(prices, "Accessible off", accessibleBox, 16, 138, 150, 100);
        AddButton(prices, "Apply prices", 16, 180, ApplyPrices).Width = 248;

        // New showtime for the selected movie.
        var shows = new GroupBox { Text = "Add a showtime for the selected movie", Location = new Point(600, 265), Size = new Size(280, 150) };
        foreach (var (hall, perRow) in Cinema.Halls) hallBox.Items.Add($"Hall {hall}  ({perRow * Cinema.Rows.Length} seats)");
        hallBox.SelectedIndex = 0;
        startPicker.Value = DateTime.Today.AddHours(DateTime.Now.Hour + 2);
        AddField(shows, "Hall", hallBox, 16, 30, 60, 190);
        AddField(shows, "Starts", startPicker, 16, 66, 60, 190);
        AddButton(shows, "Add showtime", 16, 104, AddShowtime).Width = 248;

        var closeButton = new Button { Text = "Close", DialogResult = DialogResult.OK, Location = new Point(770, 506), Size = new Size(110, 38) };
        Controls.AddRange(new Control[] { movieGrid, details, prices, shows, closeButton });
        CancelButton = closeButton;
        RefreshMovies(null);
    }

    /// <summary>True when anything was changed, so the main window knows to save and refresh.</summary>
    public bool Changed { get; private set; }

    private Movie? SelectedMovie => movieGrid.CurrentRow?.Tag as Movie;

    private static void AddField(Control parent, string label, Control input, int x, int y, int labelWidth, int inputWidth)
    {
        parent.Controls.Add(new Label { Text = label, Location = new Point(x, y + 3), Size = new Size(labelWidth, 24), ForeColor = Color.DimGray });
        input.Location = new Point(x + labelWidth, y);
        input.Width = inputWidth;
        parent.Controls.Add(input);
    }

    /// <summary>Adds a button whose action runs with validation errors shown in a message box.</summary>
    private Button AddButton(Control parent, string text, int x, int y, Action action)
    {
        var button = new Button { Text = text, Location = new Point(x, y), Size = new Size(140, 34) };
        button.Click += (_, _) =>
        {
            try
            {
                action();
            }
            catch (BookingException ex)
            {
                MessageBox.Show(this, ex.Message, "Cannot do that", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        parent.Controls.Add(button);
        return button;
    }

    private void SaveMovie(Movie? movie)
    {
        movie = cinema.SaveMovie(movie, titleBox.Text, genreBox.Text, (int)durationBox.Value, (string)ratingBox.SelectedItem!, priceBox.Value, descriptionBox.Text);
        Changed = true;
        RefreshMovies(movie);
    }

    private void DeleteMovie()
    {
        if (SelectedMovie is not { } movie) throw new BookingException("Select a movie first.");
        if (MessageBox.Show(this, $"Delete \"{movie.Title}\" and all of its showtimes?", "Delete movie",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        cinema.DeleteMovie(movie, DateTime.Now);
        Changed = true;
        RefreshMovies(null);
    }

    private void ApplyPrices()
    {
        (cinema.Prices.StudentPercent, cinema.Prices.ChildPercent) = ((int)studentBox.Value, (int)childBox.Value);
        (cinema.Prices.VipSurcharge, cinema.Prices.AccessibleDiscount) = (vipBox.Value, accessibleBox.Value);
        Changed = true;
        MessageBox.Show(this, "New prices apply to future bookings. Sold tickets keep their price.", "Prices updated",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void AddShowtime()
    {
        if (SelectedMovie is not { } movie) throw new BookingException("Select a movie first.");
        int hall = Cinema.Halls.Keys.ElementAt(hallBox.SelectedIndex);
        var show = cinema.AddShowtime(movie, hall, startPicker.Value, DateTime.Now);
        Changed = true;
        RefreshMovies(movie);
        MessageBox.Show(this, $"\"{movie.Title}\" added in Hall {hall} on {show.Start:ddd d MMM} at {show.Start:HH:mm}.",
            "Showtime added", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void RefreshMovies(Movie? select)
    {
        movieGrid.Rows.Clear();
        foreach (var m in cinema.Movies.OrderBy(m => m.Title))
        {
            int upcoming = cinema.Showtimes.Count(s => s.MovieId == m.Id && !s.IsClosed(DateTime.Now));
            int index = movieGrid.Rows.Add(m.Title, m.Genre, m.DurationText, m.AgeRating, Formatting.Money(m.BasePrice), upcoming);
            movieGrid.Rows[index].Tag = m;
            if (m == select) movieGrid.CurrentCell = movieGrid.Rows[index].Cells[0];
        }
        LoadSelectedMovie();
    }

    private void LoadSelectedMovie()
    {
        if (SelectedMovie is not { } movie) return;
        (titleBox.Text, genreBox.Text, ratingBox.SelectedItem) = (movie.Title, movie.Genre, movie.AgeRating);
        descriptionBox.Text = movie.Description;
        durationBox.Value = movie.DurationMinutes;
        priceBox.Value = Math.Clamp(movie.BasePrice, priceBox.Minimum, priceBox.Maximum);
    }
}
