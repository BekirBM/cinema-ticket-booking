using System.Diagnostics;
using System.Net;

namespace CinemaBooking;

public class MainForm : Form
{
    private record DateItem(string Text, DateTime? Date)
    {
        public override string ToString() => Text;
    }

    private const string AllGenres = "All genres";
    private static readonly Color PageBack = Color.FromArgb(242, 244, 247);
    private static readonly Color Ink = Color.FromArgb(33, 37, 41);
    private static readonly Color Accent = Color.FromArgb(150, 28, 44);
    private static readonly Color Good = Color.FromArgb(39, 150, 86);

    private readonly Cinema cinema = new(CinemaStorage.Load());
    private readonly WebServer web;
    private readonly SeatMapControl map = new() { Dock = DockStyle.Fill, AccessibleName = "Seat map", Margin = new Padding(0, 0, 0, 8) };
    private readonly DataGridView showGrid = new();
    private readonly DataGridView historyGrid = new();
    private readonly DataGridView orderGrid = new();
    private readonly ComboBox dateFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
    private readonly ComboBox genreFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 150 };
    private readonly TextBox searchBox = new() { Width = 260, PlaceholderText = "Search booking code or customer name" };
    private readonly Button viewTicketButton = new() { Text = "View ticket", Size = new Size(110, 28) };
    private readonly Button cancelBookingButton = new() { Text = "Cancel booking", Size = new Size(130, 28), ForeColor = Color.Firebrick };
    private readonly Label showTitleLabel = new()
    {
        Dock = DockStyle.Top, Height = 28, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold), ForeColor = Ink, AutoEllipsis = true
    };
    private readonly Label showInfoLabel = new() { Dock = DockStyle.Fill, ForeColor = Color.DimGray };
    private readonly Label countdownLabel = new() { Dock = DockStyle.Bottom, Height = 26, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
    private readonly TextBox nameBox = new() { Dock = DockStyle.Fill, PlaceholderText = "Customer's full name", MaxLength = 40 };
    private readonly Label totalLabel = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 11, FontStyle.Bold), ForeColor = Ink
    };
    private readonly Button confirmButton = new() { Dock = DockStyle.Fill };
    private readonly Button clearSeatsButton = new() { Text = "Clear seats", Dock = DockStyle.Fill };
    private readonly Label occupancyLabel = new() { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly ProgressBar occupancyBar = new() { Dock = DockStyle.Fill, Maximum = 100 };
    private readonly Label statsValuesLabel = new() { Dock = DockStyle.Fill, ForeColor = Ink, Font = new Font("Segoe UI", 10, FontStyle.Bold) };
    private readonly Label popularLabel = new() { Dock = DockStyle.Fill, ForeColor = Accent, AutoEllipsis = true };
    private readonly Label clockLabel = new() { AutoSize = true, Font = new Font("Segoe UI", 13, FontStyle.Bold), ForeColor = Ink };
    private readonly Label nextShowLabel = new() { AutoSize = true, ForeColor = Color.DimGray };
    private readonly TabPage showsPage = new();
    private readonly TabPage historyPage = new();
    private readonly ToolStripStatusLabel statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel webLabel = new() { IsLink = true, Text = "Web page: " + WebServer.Address };
    private readonly System.Windows.Forms.Timer clockTimer = new() { Interval = 1000 };
    private readonly Dictionary<string, TicketType> ticketTypes = new();
    private Showtime? selectedShow;
    private Booking? selectedBooking;
    private bool updatingGrids;
    private int lastMinute = -1;
    private int closedCount = -1;

    public MainForm()
    {
        Text = "Lumen Cinema - Ticket Booking";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1150, 780);
        Size = new Size(1360, 900);
        Font = new Font("Segoe UI", 10);
        BackColor = PageBack;
        KeyPreview = true;
        DoubleBuffered = true;

        web = new WebServer(cinema);
        web.BookingMade += OnWebBooking;
        BuildLayout();
        RefreshFilters();
        SelectShow(null);
        RefreshAll();

        clockTimer.Tick += (_, _) => OnClockTick();
        clockTimer.Start();
        OnClockTick();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        showGrid.ClearSelection();
        historyGrid.ClearSelection();
        StartWebServer();
        if (cinema.Movies.Count == 0 &&
            MessageBox.Show(this, "There are no movies yet. Load the demo cinema (10 movies, 3 days of shows)?", "Welcome",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            LoadDemoData();
        else
            SetStatus($"Loaded {cinema.Movies.Count} movies, {cinema.Showtimes.Count} showtimes and {cinema.Bookings.Count} bookings.");
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Escape) return;
        map.ClearSelection();
        e.Handled = true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        clockTimer.Stop();
        web.Stop();
        base.OnFormClosing(e);
    }

    // ------------------------------------------------------------------ layout

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8), ColumnCount = 2, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 370));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = BuildHeader();
        root.Controls.Add(header, 0, 0);
        root.SetColumnSpan(header, 2);
        root.Controls.Add(BuildLeftSide(), 0, 1);
        root.Controls.Add(BuildSidePanel(), 1, 1);

        // Order matters: the Fill control must be added first so the menu and status bar dock around it.
        Controls.Add(root);
        var strip = new StatusStrip { BackColor = Color.White, SizingGrip = false };
        strip.Items.Add(statusLabel);
        strip.Items.Add(webLabel);
        webLabel.Click += (_, _) => OpenWebPage();
        Controls.Add(strip);
        Controls.Add(BuildMenu());
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill };
        var title = new Label
        {
            Text = "Lumen Cinema", Font = new Font("Segoe UI", 20, FontStyle.Bold), ForeColor = Accent, AutoSize = true, Location = new Point(0, 6)
        };
        var subtitle = new Label
        {
            Text = "Pick a showtime  ·  click seats  ·  choose ticket types  ·  confirm",
            ForeColor = Color.DimGray, AutoSize = true, Location = new Point(220, 20)
        };
        header.Controls.AddRange(new Control[] { title, subtitle, clockLabel, nextShowLabel });

        // The clock and the next-show countdown stay right-aligned.
        void PlaceRight()
        {
            clockLabel.Location = new Point(header.ClientSize.Width - clockLabel.Width, 2);
            nextShowLabel.Location = new Point(header.ClientSize.Width - nextShowLabel.Width, 32);
        }
        header.Resize += (_, _) => PlaceRight();
        clockLabel.SizeChanged += (_, _) => PlaceRight();
        nextShowLabel.SizeChanged += (_, _) => PlaceRight();
        return header;
    }

    private Control BuildLeftSide()
    {
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 10, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 58));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 42));
        map.SelectionChanged += (_, _) => OnSeatSelectionChanged();
        map.TooltipText = SeatTooltip;
        left.Controls.Add(map, 0, 0);

        SetUpGrid(showGrid, "Title", "Genre", "Duration", "Hall", "Date", "Time", "Seats left", "Status");
        SetUpGrid(historyGrid, "Code", "Customer", "Movie", "Show", "Hall", "Seats", "Total", "From", "Status");
        showGrid.Columns[0].FillWeight = 200;
        int[] widths = { 85, 115, 165, 130, 45, 105, 80, 55, 80 };
        for (int i = 0; i < widths.Length; i++) historyGrid.Columns[i].FillWeight = widths[i];
        showGrid.SelectionChanged += (_, _) =>
        {
            if (!updatingGrids) SelectShow(showGrid.CurrentRow?.Tag as Showtime);
        };
        historyGrid.SelectionChanged += (_, _) =>
        {
            if (!updatingGrids) SelectBooking(historyGrid.CurrentRow?.Tag as Booking);
        };
        historyGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) ShowTicket();
        };

        dateFilter.SelectedIndexChanged += (_, _) => RefreshShowGrid();
        genreFilter.SelectedIndexChanged += (_, _) => RefreshShowGrid();
        searchBox.TextChanged += (_, _) => RefreshHistory();
        viewTicketButton.Click += (_, _) => ShowTicket();
        cancelBookingButton.Click += (_, _) => CancelSelectedBooking();
        showsPage.Controls.Add(WithToolbar(showGrid, MakeBarLabel("Date"), dateFilter, MakeBarLabel("Genre"), genreFilter));
        historyPage.Controls.Add(WithToolbar(historyGrid, MakeBarLabel("Find"), searchBox, viewTicketButton, cancelBookingButton));

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(showsPage);
        tabs.TabPages.Add(historyPage);
        left.Controls.Add(tabs, 0, 1);
        return left;
    }

    private static Control WithToolbar(Control grid, params Control[] tools)
    {
        var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 0), WrapContents = false };
        bar.Controls.AddRange(tools);
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0) };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(bar, 0, 0);
        panel.Controls.Add(grid, 0, 1);
        return panel;
    }

    private static void SetUpGrid(DataGridView grid, params string[] columns)
    {
        grid.Dock = DockStyle.Fill;
        grid.ReadOnly = true;
        grid.AllowUserToAddRows = false;
        grid.AllowUserToDeleteRows = false;
        grid.AllowUserToResizeRows = false;
        grid.RowHeadersVisible = false;
        grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        grid.MultiSelect = false;
        grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        grid.BackgroundColor = Color.White;
        grid.BorderStyle = BorderStyle.None;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(230, 234, 239);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(230, 234, 239);
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 32;
        grid.RowTemplate.Height = 28;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 249, 251);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(205, 232, 250);
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        foreach (string column in columns)
            grid.Columns.Add(column.Replace(" ", ""), column);
    }

    private Control BuildSidePanel()
    {
        var side = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(0) };
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        side.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        side.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));

        var showBox = new GroupBox { Text = "Selected show", Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 6) };
        showBox.Controls.AddRange(new Control[] { showInfoLabel, countdownLabel, showTitleLabel });
        side.Controls.Add(showBox, 0, 0);
        side.Controls.Add(BuildBookingBox(), 0, 1);
        side.Controls.Add(BuildStatsBox(), 0, 2);
        return side;
    }

    private Control BuildBookingBox()
    {
        var box = new GroupBox { Text = "New booking", Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 8) };
        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));

        // Selected seats; only the ticket type column can be edited.
        SetUpGrid(orderGrid, "Seat", "Class");
        orderGrid.ReadOnly = false;
        orderGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        var typeColumn = new DataGridViewComboBoxColumn { Name = "Ticket", HeaderText = "Ticket", FlatStyle = FlatStyle.Flat };
        typeColumn.Items.AddRange(Enum.GetNames<TicketType>());
        orderGrid.Columns.Add(typeColumn);
        orderGrid.Columns.Add("Price", "Price");
        foreach (DataGridViewColumn column in orderGrid.Columns) column.ReadOnly = column != typeColumn;
        orderGrid.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (orderGrid.IsCurrentCellDirty) orderGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        orderGrid.CellValueChanged += (_, e) => OnTicketTypeChanged(e.RowIndex, e.ColumnIndex);
        orderGrid.DataError += (_, e) => e.ThrowException = false;

        nameBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            ConfirmBooking();
        };
        StyleButton(confirmButton, "Confirm booking", Good);
        confirmButton.Click += (_, _) => ConfirmBooking();
        clearSeatsButton.Click += (_, _) => map.ClearSelection();
        var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
        buttons.Controls.Add(confirmButton, 0, 0);
        buttons.Controls.Add(clearSeatsButton, 1, 0);

        grid.Controls.Add(orderGrid, 0, 0);
        grid.SetColumnSpan(orderGrid, 2);
        grid.Controls.Add(new Label { Text = "Customer", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DimGray }, 0, 1);
        grid.Controls.Add(nameBox, 1, 1);
        grid.Controls.Add(totalLabel, 0, 2);
        grid.SetColumnSpan(totalLabel, 2);
        grid.Controls.Add(buttons, 0, 3);
        grid.SetColumnSpan(buttons, 2);
        box.Controls.Add(grid);
        return box;
    }

    private Control BuildStatsBox()
    {
        var box = new GroupBox { Text = "Today at a glance", Dock = DockStyle.Fill, Padding = new Padding(10, 6, 10, 8) };
        var stack = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var statsLabel = new Label { Dock = DockStyle.Fill, ForeColor = Color.DimGray, Text = "Tickets sold today\nRevenue today", Padding = new Padding(0, 6, 0, 0) };
        statsValuesLabel.Padding = statsLabel.Padding;

        stack.Controls.Add(occupancyLabel, 0, 0);
        stack.Controls.Add(occupancyBar, 0, 1);
        stack.Controls.Add(statsLabel, 0, 2);
        stack.Controls.Add(statsValuesLabel, 1, 2);
        stack.Controls.Add(popularLabel, 0, 3);
        foreach (var wide in new Control[] { occupancyLabel, occupancyBar, popularLabel }) stack.SetColumnSpan(wide, 2);
        box.Controls.Add(stack);
        return box;
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { BackColor = Color.White };
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.Add(new ToolStripMenuItem("Open &web page", null, (_, _) => OpenWebPage()) { ShortcutKeys = Keys.Control | Keys.W });
        file.DropDownItems.Add(new ToolStripMenuItem("&Export sales report...", null, (_, _) => ExportReport()) { ShortcutKeys = Keys.Control | Keys.E });
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(new ToolStripMenuItem("E&xit", null, (_, _) => Close()));

        var manage = new ToolStripMenuItem("&Manage");
        manage.DropDownItems.Add(new ToolStripMenuItem("&Movies and prices...", null, (_, _) => ManageMovies()) { ShortcutKeys = Keys.Control | Keys.M });
        manage.DropDownItems.Add(new ToolStripMenuItem("Load &demo data", null, (_, _) => LoadDemoData()));

        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add(new ToolStripMenuItem("&Prices and rules", null, (_, _) => ShowRules()));
        help.DropDownItems.Add(new ToolStripMenuItem("&About", null, (_, _) =>
            MessageBox.Show(this, "Lumen Cinema - Ticket Booking\nC# Windows Forms app (.NET 8) with a web page (HTML, CSS, JavaScript)\n\n" +
                                  $"Data file:\n{CinemaStorage.FilePath}", "About", MessageBoxButtons.OK, MessageBoxIcon.Information)));

        menu.Items.AddRange(new ToolStripItem[] { file, manage, help });
        MainMenuStrip = menu;
        return menu;
    }

    private static Label MakeBarLabel(string text) =>
        new() { Text = text, AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(6, 6, 2, 0) };

    private static void StyleButton(Button button, string text, Color color)
    {
        button.Text = text;
        button.BackColor = color;
        button.ForeColor = Color.White;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        button.Cursor = Cursors.Hand;
    }

    // ------------------------------------------------------------------ actions

    private void ConfirmBooking()
    {
        if (selectedShow is not { } show) return;
        var orders = map.SelectedSeatIds
            .Select(id => new SeatOrder(map.GetSeat(id)!, ticketTypes.GetValueOrDefault(id, TicketType.Adult))).ToList();
        try
        {
            var booking = cinema.Book(show, orders, nameBox.Text, DateTime.Now);
            Save();
            nameBox.Clear();
            map.SetBooked(cinema.BookedSeatIds(show.Id));
            map.ClearSelection();
            map.SetHighlight(booking.Seats.Select(s => s.SeatId));
            RefreshAll();
            SetStatus($"Booking {booking.Code}: {booking.CustomerName}, seats {booking.SeatList}, {Formatting.Money(booking.Total)}.");
            using var ticket = new TicketForm(booking, cinema.MovieOf(show));
            ticket.ShowDialog(this);
        }
        catch (BookingException ex)
        {
            MessageBox.Show(this, ex.Message, "Cannot book", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            nameBox.Focus();
        }
    }

    private void CancelSelectedBooking()
    {
        if (selectedBooking is not { } booking) return;
        if (MessageBox.Show(this, $"Cancel booking {booking.Code} for {booking.CustomerName}?\n\n" +
                                  $"{booking.MovieTitle}, {booking.ShowStart:ddd d MMM HH:mm}\n" +
                                  $"Seats {booking.SeatList} ({Formatting.Money(booking.Total)}) will be released.",
                "Cancel booking", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        try
        {
            cinema.Cancel(booking, DateTime.Now);
            Save();
            if (selectedShow?.Id == booking.ShowtimeId)
            {
                map.SetBooked(cinema.BookedSeatIds(booking.ShowtimeId));
                map.SetHighlight(Array.Empty<string>());
            }
            RefreshAll();
            SetStatus($"Booking {booking.Code} cancelled. Refund {Formatting.Money(booking.Total)} to {booking.CustomerName}.");
        }
        catch (BookingException ex)
        {
            MessageBox.Show(this, ex.Message, "Cannot cancel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowTicket()
    {
        if (selectedBooking is not { } booking) return;
        var show = cinema.GetShowtime(booking.ShowtimeId);
        using var ticket = new TicketForm(booking, show is null ? null : cinema.MovieOf(show));
        ticket.ShowDialog(this);
    }

    private void ManageMovies()
    {
        using var dialog = new MoviesForm(cinema);
        dialog.ShowDialog(this);
        if (!dialog.Changed) return;
        Save();
        RefreshFilters();
        // The selected show may have been deleted, or its prices changed.
        SelectShow(selectedShow is null ? null : cinema.GetShowtime(selectedShow.Id));
        RefreshAll();
        SetStatus("Movies, showtimes and prices updated.");
    }

    private void ExportReport()
    {
        using var dialog = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = $"sales-report-{DateTime.Now:yyyy-MM-dd}.txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, cinema.BuildSalesReport(DateTime.Now));
            SetStatus($"Report saved to {dialog.FileName}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save report", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadDemoData()
    {
        if (cinema.Bookings.Count > 0 &&
            MessageBox.Show(this, "Replace all movies, shows and bookings with demo data?", "Load demo data",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;
        cinema.Data = DemoData.Create(DateTime.Now);
        Save();
        closedCount = -1;
        selectedBooking = null;
        RefreshFilters();
        SelectShow(null);
        RefreshAll();
        SetStatus($"Demo data loaded: {cinema.Movies.Count} movies, {cinema.Showtimes.Count} shows, {cinema.Bookings.Count} bookings.");
    }

    private void ShowRules()
    {
        var p = cinema.Prices;
        MessageBox.Show(this,
            "Adult ticket on a standard seat = the movie's base price.\n" +
            $"• Student: {p.StudentPercent}%, Child: {p.ChildPercent}% (no child tickets for 16+ and 18+ movies)\n" +
            $"• VIP seat (middle of rows F-G): +{Formatting.Money(p.VipSurcharge)}\n" +
            $"• Accessible seat (ends of row J): -{Formatting.Money(p.AccessibleDiscount)}\n\n" +
            $"Up to {Cinema.MaxSeatsPerBooking} seats per booking. Booking and cancelling stop when the show starts.",
            "Prices and rules", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Save()
    {
        try
        {
            CinemaStorage.Save(cinema.Data);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Could not save data:\n" + ex.Message, "Save error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ------------------------------------------------------------------ web page

    private void StartWebServer()
    {
        try
        {
            web.Start();
        }
        catch (HttpListenerException ex)
        {
            // Usually another program is already using this address.
            webLabel.Enabled = false;
            webLabel.Text = "Web page is off";
            MessageBox.Show(this, $"The web page could not start at {WebServer.Address}\n{ex.Message}\n\nYou can still sell tickets at the desk.",
                "Web page", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenWebPage()
    {
        if (webLabel.Enabled) Process.Start(new ProcessStartInfo(WebServer.Address) { UseShellExecute = true });
    }

    /// <summary>A customer booked in the browser: save it and show it here straight away.</summary>
    private void OnWebBooking(Booking booking)
    {
        Save();
        if (selectedShow?.Id == booking.ShowtimeId) map.SetBooked(cinema.BookedSeatIds(booking.ShowtimeId));
        RefreshAll();
        SetStatus($"Web booking {booking.Code}: {booking.CustomerName}, {booking.MovieTitle}, seats {booking.SeatList}, {Formatting.Money(booking.Total)}.");
    }

    // ------------------------------------------------------------------ selection

    private void SelectShow(Showtime? show)
    {
        selectedShow = show;
        ticketTypes.Clear();
        if (show is null)
            map.ShowSeats(Array.Empty<Seat>(), Array.Empty<string>(), false, "");
        else
            map.ShowSeats(cinema.SeatsFor(show.Hall), cinema.BookedSeatIds(show.Id), show.IsClosed(DateTime.Now),
                $"Hall {show.Hall}  ·  {cinema.TitleOf(show)}  ·  {show.Start:ddd d MMM HH:mm}");
        RefreshShowInfo();
        RefreshStats();
    }

    /// <summary>Picking a booking in the history opens its show and outlines its seats.</summary>
    private void SelectBooking(Booking? booking)
    {
        selectedBooking = booking;
        viewTicketButton.Enabled = booking is not null;
        cancelBookingButton.Enabled = booking is { Cancelled: false } && booking.ShowStart > DateTime.Now;
        if (booking is null || cinema.GetShowtime(booking.ShowtimeId) is not { } show) return;
        if (selectedShow?.Id != show.Id)
        {
            SelectShow(show);
            SelectShowRow();
        }
        map.SetHighlight(booking.Cancelled ? Array.Empty<string>() : booking.Seats.Select(s => s.SeatId));
    }

    private void SelectShowRow()
    {
        updatingGrids = true;
        showGrid.ClearSelection();
        foreach (DataGridViewRow row in showGrid.Rows)
            if (row.Tag == selectedShow)
                showGrid.CurrentCell = row.Cells[0];
        updatingGrids = false;
    }

    private void OnSeatSelectionChanged()
    {
        var ids = map.SelectedSeatIds;
        foreach (string id in ticketTypes.Keys.Except(ids).ToList()) ticketTypes.Remove(id);
        foreach (string id in ids) ticketTypes.TryAdd(id, TicketType.Adult);
        if (ids.Count > 0) map.SetHighlight(Array.Empty<string>());

        orderGrid.Rows.Clear();
        var movie = selectedShow is null ? null : cinema.MovieOf(selectedShow);
        foreach (string id in ids)
        {
            if (movie is null || map.GetSeat(id) is not { } seat) continue;
            int index = orderGrid.Rows.Add(seat.Id, seat.Class, ticketTypes[id].ToString(), Formatting.Money(cinema.PriceFor(movie, seat.Class, ticketTypes[id])));
            orderGrid.Rows[index].Tag = seat;
        }
        UpdateTotal();
    }

    private void OnTicketTypeChanged(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || orderGrid.Columns[columnIndex].Name != "Ticket" || selectedShow is null) return;
        var row = orderGrid.Rows[rowIndex];
        if (row.Tag is not Seat seat || !Enum.TryParse(row.Cells["Ticket"].Value as string, out TicketType type)) return;
        ticketTypes[seat.Id] = type;
        if (cinema.MovieOf(selectedShow) is { } movie)
            row.Cells["Price"].Value = Formatting.Money(cinema.PriceFor(movie, seat.Class, type));
        UpdateTotal();
    }

    private void UpdateTotal()
    {
        var movie = selectedShow is null ? null : cinema.MovieOf(selectedShow);
        int count = map.SelectedSeatIds.Count;
        decimal total = movie is null ? 0 : map.SelectedSeatIds.Select(map.GetSeat).OfType<Seat>()
            .Sum(seat => cinema.PriceFor(movie, seat.Class, ticketTypes.GetValueOrDefault(seat.Id, TicketType.Adult)));
        totalLabel.Text = count == 0 ? "Click free seats on the map" : $"{count} ticket{(count == 1 ? "" : "s")}  ·  Total {Formatting.Money(total)}";
        bool canBook = selectedShow is not null && !map.Closed && count > 0;
        confirmButton.Enabled = canBook;
        confirmButton.BackColor = canBook ? Good : Color.FromArgb(190, 190, 190);
        clearSeatsButton.Enabled = count > 0;
    }

    private string SeatTooltip(Seat seat, bool isBooked)
    {
        if (selectedShow is null || cinema.MovieOf(selectedShow) is not { } movie) return seat.Id;
        if (isBooked) return $"Seat {seat.Id}  ·  {seat.Class}\nAlready booked";
        var prices = Enum.GetValues<TicketType>().Where(t => t != TicketType.Child || !movie.IsAdultsOnly)
            .Select(t => $"{t}: {Formatting.Money(cinema.PriceFor(movie, seat.Class, t))}");
        return $"Seat {seat.Id}  ·  {seat.Class}\n{string.Join("   ", prices)}";
    }

    // ------------------------------------------------------------------ clock

    private void OnClockTick()
    {
        DateTime now = DateTime.Now;
        clockLabel.Text = now.ToString("ddd d MMM  HH:mm:ss");
        var next = cinema.NextShowtime(now);
        nextShowLabel.Text = next is null
            ? "No upcoming shows"
            : $"Next: {cinema.TitleOf(next)} (Hall {next.Hall}) in {Formatting.Countdown(next.Start - now)}";
        UpdateCountdown(now);

        // When a show starts it closes for booking.
        int closedNow = cinema.Showtimes.Count(s => s.IsClosed(now));
        if (closedNow != closedCount)
        {
            bool firstTick = closedCount < 0;
            closedCount = closedNow;
            if (!firstTick) OnShowsClosed();
        }
        if (now.Minute == lastMinute) return;
        lastMinute = now.Minute;
        RefreshShowGrid();
    }

    private void OnShowsClosed()
    {
        RefreshShowGrid();
        RefreshHistory();
        if (selectedShow is null || !selectedShow.IsClosed(DateTime.Now) || map.Closed) return;
        map.Closed = true;
        UpdateTotal();
        SetStatus($"\"{cinema.TitleOf(selectedShow)}\" has started in Hall {selectedShow.Hall}. Booking is now closed.");
    }

    private void UpdateCountdown(DateTime now)
    {
        if (selectedShow is null)
        {
            countdownLabel.Text = "";
            return;
        }
        TimeSpan left = selectedShow.Start - now;
        countdownLabel.Text = left > TimeSpan.Zero ? $"Starts in {Formatting.Countdown(left)}"
            : now < cinema.EndOf(selectedShow) ? "Playing now · closed for booking" : "Finished · closed for booking";
        countdownLabel.ForeColor = left <= TimeSpan.Zero ? Color.Firebrick : left.TotalMinutes < 30 ? Color.DarkOrange : Good;
    }

    // ------------------------------------------------------------------ refresh

    private void RefreshAll()
    {
        RefreshShowGrid();
        RefreshHistory();
        RefreshStats();
        RefreshShowInfo();
    }

    private void RefreshFilters()
    {
        DateTime today = DateTime.Today;
        var oldDate = (dateFilter.SelectedItem as DateItem)?.Date ?? today;
        string oldGenre = genreFilter.SelectedItem as string ?? AllGenres;
        updatingGrids = true;

        dateFilter.Items.Clear();
        dateFilter.Items.Add(new DateItem("All dates", null));
        foreach (var day in cinema.Showtimes.Select(s => s.Start.Date).Distinct().OrderBy(d => d))
        {
            string name = day == today ? "Today" : day == today.AddDays(1) ? "Tomorrow" : day.ToString("dddd");
            dateFilter.Items.Add(new DateItem($"{name}, {day:d MMM}", day));
        }
        dateFilter.SelectedItem = dateFilter.Items.Cast<DateItem>().FirstOrDefault(i => i.Date == oldDate) ?? dateFilter.Items[0];

        genreFilter.Items.Clear();
        genreFilter.Items.Add(AllGenres);
        genreFilter.Items.AddRange(cinema.Movies.Select(m => m.Genre).Distinct().OrderBy(g => g).ToArray<object>());
        genreFilter.SelectedItem = genreFilter.Items.Contains(oldGenre) ? oldGenre : AllGenres;
        updatingGrids = false;
    }

    private void RefreshShowGrid()
    {
        DateTime now = DateTime.Now;
        var date = (dateFilter.SelectedItem as DateItem)?.Date;
        string genre = genreFilter.SelectedItem as string ?? AllGenres;
        int scroll = showGrid.FirstDisplayedScrollingRowIndex;
        updatingGrids = true;

        showGrid.Rows.Clear();
        foreach (var s in cinema.Showtimes.Where(s => (date is null || s.Start.Date == date) && (genre == AllGenres || cinema.MovieOf(s)?.Genre == genre))
                     .OrderBy(s => s.Start).ThenBy(s => s.Hall))
        {
            var movie = cinema.MovieOf(s);
            int left = cinema.SeatsLeft(s);
            bool closed = s.IsClosed(now);
            string status = closed ? "Closed" : left == 0 ? "Sold out" : $"Open · in {Formatting.Countdown(s.Start - now, seconds: false)}";
            int index = showGrid.Rows.Add(movie?.Title, movie?.Genre, movie?.DurationText, s.Hall,
                s.Start.ToString("ddd d MMM"), s.Start.ToString("HH:mm"), left, status);
            showGrid.Rows[index].Tag = s;
            if (closed || left == 0) showGrid.Rows[index].DefaultCellStyle.ForeColor = closed ? Color.Gray : Color.Firebrick;
        }
        showsPage.Text = $"Showtimes ({showGrid.Rows.Count})";
        if (scroll >= 0 && scroll < showGrid.Rows.Count) showGrid.FirstDisplayedScrollingRowIndex = scroll;
        updatingGrids = false;
        SelectShowRow();
    }

    private void RefreshHistory()
    {
        DateTime now = DateTime.Now;
        updatingGrids = true;
        historyGrid.Rows.Clear();
        foreach (var b in cinema.Search(searchBox.Text))
        {
            string status = b.Cancelled ? "Cancelled" : b.ShowStart <= now ? "Used" : "Active";
            int index = historyGrid.Rows.Add(b.Code, b.CustomerName, b.MovieTitle, b.ShowStart.ToString("ddd d MMM HH:mm"),
                b.Hall, b.SeatList, Formatting.Money(b.Total), b.Online ? "Web" : "Desk", status);
            historyGrid.Rows[index].Tag = b;
            if (b.Cancelled) historyGrid.Rows[index].DefaultCellStyle.ForeColor = Color.Gray;
            if (b == selectedBooking) historyGrid.CurrentCell = historyGrid.Rows[index].Cells[0];
        }
        historyPage.Text = $"Bookings history ({historyGrid.Rows.Count})";
        if (!historyGrid.Rows.Cast<DataGridViewRow>().Any(r => r.Tag == selectedBooking))
        {
            historyGrid.ClearSelection();
            selectedBooking = null;
        }
        updatingGrids = false;
        viewTicketButton.Enabled = selectedBooking is not null;
        cancelBookingButton.Enabled = selectedBooking is { Cancelled: false } sb && sb.ShowStart > now;
    }

    private void RefreshShowInfo()
    {
        UpdateCountdown(DateTime.Now);
        if (selectedShow is not { } s || cinema.MovieOf(s) is not { } movie)
        {
            showTitleLabel.Text = "No show selected";
            showInfoLabel.Text = "Choose a showtime in the list below.\nUse the Date and Genre filters to narrow it down.";
            return;
        }
        showTitleLabel.Text = movie.Title;
        showInfoLabel.Text =
            $"{movie.Genre}  ·  {movie.AgeRating}  ·  {movie.DurationText}\n" +
            $"Hall {s.Hall}  ·  {s.Start:ddd d MMM}  ·  {s.Start:HH:mm}-{cinema.EndOf(s):HH:mm}\n" +
            $"Adult standard seat {Formatting.Money(movie.BasePrice)}  ·  {cinema.SeatsLeft(s)} seats left";
    }

    private void RefreshStats()
    {
        DateTime now = DateTime.Now;
        var sold = cinema.SoldOn(now);
        double percent = selectedShow is null ? 0 : cinema.OccupancyPercent(selectedShow);
        occupancyLabel.Text = selectedShow is null ? "Occupancy: select a show"
            : $"Show occupancy {percent:0}%  ·  {cinema.SeatsFor(selectedShow.Hall).Count - cinema.SeatsLeft(selectedShow)} of {cinema.SeatsFor(selectedShow.Hall).Count} seats";
        occupancyBar.Value = (int)Math.Round(percent);
        statsValuesLabel.Text = $"{sold.Sum(b => b.Seats.Count)}\n{Formatting.Money(sold.Sum(b => b.Total))}";
        popularLabel.Text = "Most popular today:\n" + (cinema.MostPopularOn(now) is { } top ? $"{top.Title} ({top.Tickets} tickets)" : "no tickets sold yet");
    }

    private void SetStatus(string message) => statusLabel.Text = message;
}
