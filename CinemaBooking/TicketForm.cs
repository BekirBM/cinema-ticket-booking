using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Text;

namespace CinemaBooking;

/// <summary>
/// Shows a booking as a ticket drawn with GDI+: the main part on the left and
/// a tear-off stub with the booking code and a barcode on the right.
/// </summary>
public class TicketForm : Form
{
    private static readonly Color Paper = Color.FromArgb(255, 251, 240);
    private static readonly Color Band = Color.FromArgb(150, 28, 44);
    private static readonly Color Ink = Color.FromArgb(40, 36, 32);
    private static readonly Color Faded = Color.FromArgb(130, 120, 110);
    private readonly Booking booking;
    private readonly Movie? movie;
    private readonly int ticketHeight;

    public TicketForm(Booking booking, Movie? movie)
    {
        this.booking = booking;
        this.movie = movie;
        ticketHeight = 300 + Math.Max(0, booking.Seats.Count - 3) * 20;
        Text = $"Ticket {booking.Code}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowInTaskbar = false;
        Font = new Font("Segoe UI", 10);
        BackColor = Color.FromArgb(236, 239, 243);
        ClientSize = new Size(720, ticketHeight + 100);
        DoubleBuffered = true;

        var saveButton = new Button { Text = "Save as .txt...", Location = new Point(420, ticketHeight + 40), Size = new Size(150, 42) };
        saveButton.Click += (_, _) => SaveTicket();
        var closeButton = new Button { Text = "Close", DialogResult = DialogResult.OK, Location = new Point(580, ticketHeight + 40), Size = new Size(120, 42) };
        Controls.AddRange(new Control[] { saveButton, closeButton });
        AcceptButton = CancelButton = closeButton;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var body = new RectangleF(24, 24, 672, ticketHeight - 12);
        float cutX = body.Right - 190;

        using var shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0));
        using var paper = new SolidBrush(Paper);
        using var band = new SolidBrush(Band);
        using var notch = new SolidBrush(BackColor);
        using var dots = new Pen(Faded, 2) { DashPattern = new[] { 2f, 3f } };
        g.FillRectangle(shadow, body.X + 5, body.Y + 5, body.Width, body.Height);
        g.FillRectangle(paper, body);
        g.FillRectangle(band, body.X, body.Y, body.Width, 46);
        g.FillEllipse(notch, cutX - 10, body.Y - 10, 20, 20);       // perforation notches
        g.FillEllipse(notch, cutX - 10, body.Bottom - 10, 20, 20);
        g.DrawLine(dots, cutX, body.Y + 14, cutX, body.Bottom - 14);

        using var bandFont = new Font("Segoe UI", 13, FontStyle.Bold);
        using var titleFont = new Font("Segoe UI", 17, FontStyle.Bold);
        using var labelFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        using var valueFont = new Font("Segoe UI", 11, FontStyle.Bold);
        using var lineFont = new Font("Segoe UI", 9.5f);
        using var codeFont = new Font("Consolas", 15, FontStyle.Bold);
        using var white = new SolidBrush(Color.White);
        using var ink = new SolidBrush(Ink);
        using var faded = new SolidBrush(Faded);
        using var right = new StringFormat { Alignment = StringAlignment.Far };
        using var rule = new Pen(Color.FromArgb(220, 210, 195));
        g.DrawString("LUMEN CINEMA", bandFont, white, body.X + 18, body.Y + 10);
        g.DrawString($"ADMIT {booking.Seats.Count}", bandFont, white, cutX + 18, body.Y + 10);

        // Main part: title, details and the four key fields.
        float x = body.X + 18, y = body.Y + 58, width = cutX - body.X - 36;
        g.DrawString(booking.MovieTitle, titleFont, ink, new RectangleF(x, y, width, 34));
        if (movie is not null) g.DrawString($"{movie.Genre}  ·  {movie.AgeRating}  ·  {movie.DurationText}", lineFont, faded, x, y + 34);
        var fields = new[] { ("HALL", booking.Hall.ToString(), 60f), ("DATE", booking.ShowStart.ToString("ddd d MMM"), 110f),
                             ("TIME", booking.ShowStart.ToString("HH:mm"), 70f), ("SEATS", booking.SeatList, width - 240) };
        float fx = x;
        foreach (var (label, value, w) in fields)
        {
            g.DrawString(label, labelFont, faded, fx, y + 64);
            g.DrawString(value, valueFont, ink, new RectangleF(fx, y + 78, w, 24));
            fx += w;
        }

        // Price breakdown, one line per seat, then the total.
        float ly = y + 116;
        g.DrawLine(rule, x, ly - 6, x + width, ly - 6);
        foreach (var seat in booking.Seats)
        {
            g.DrawString(TicketPrinter.LineText(seat), lineFont, ink, x, ly);
            g.DrawString(Formatting.Money(seat.Price), lineFont, ink, new RectangleF(x, ly, width, 20), right);
            ly += 20;
        }
        g.DrawLine(rule, x, ly + 2, x + width, ly + 2);
        g.DrawString("TOTAL", valueFont, ink, x, ly + 6);
        g.DrawString(Formatting.Money(booking.Total), valueFont, ink, new RectangleF(x, ly + 6, width, 24), right);

        // Stub: code, customer and a barcode made from the code, so every ticket looks different.
        float sx = cutX + 18;
        g.DrawString("BOOKING CODE", labelFont, faded, sx, y);
        g.DrawString(booking.Code, codeFont, ink, sx - 2, y + 14);
        g.DrawString("CUSTOMER", labelFont, faded, sx, y + 50);
        g.DrawString(booking.CustomerName, lineFont, ink, new RectangleF(sx, y + 64, 154, 20));
        g.DrawString($"Hall {booking.Hall}  ·  {booking.ShowStart:HH:mm}", lineFont, ink, sx, y + 86);
        var random = new Random(booking.Code.Aggregate(17, (h, c) => h * 31 + c));
        for (float bx = sx; bx < sx + 150; )
        {
            float w = random.Next(1, 4);
            g.FillRectangle(ink, bx, body.Bottom - 70, w, 46);
            bx += w + random.Next(1, 4);
        }
        if (booking.Cancelled) DrawCancelledStamp(g, body);
    }

    private static void DrawCancelledStamp(Graphics g, RectangleF body)
    {
        var state = g.Save();
        g.TranslateTransform(body.X + body.Width * 0.42f, body.Y + body.Height * 0.55f);
        g.RotateTransform(-18);
        using var font = new Font("Segoe UI", 36, FontStyle.Bold);
        using var pen = new Pen(Color.FromArgb(170, 200, 30, 30), 4);
        using var brush = new SolidBrush(Color.FromArgb(170, 200, 30, 30));
        SizeF size = g.MeasureString("CANCELLED", font);
        g.DrawRectangle(pen, -size.Width / 2 - 8, -size.Height / 2 - 4, size.Width + 16, size.Height + 8);
        g.DrawString("CANCELLED", font, brush, -size.Width / 2, -size.Height / 2);
        g.Restore(state);
    }

    private void SaveTicket()
    {
        using var dialog = new SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = $"ticket-{booking.Code}.txt" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dialog.FileName, TicketPrinter.Build(booking, movie));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save ticket", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}

/// <summary>Builds the plain-text version of a ticket, used when saving it as a .txt file.</summary>
public static class TicketPrinter
{
    private const int Width = 42;

    public static string LineText(BookedSeat seat) => $"{seat.SeatId}  {seat.SeatClass} · {seat.TicketType}";

    public static string Build(Booking booking, Movie? movie)
    {
        string Row(string left, string right) => left.PadRight(Math.Max(1, Width - right.Length)) + right;
        string Center(string text) => text.PadLeft((Width + text.Length) / 2);
        var sb = new StringBuilder();
        sb.AppendLine(Center("LUMEN CINEMA"));
        sb.AppendLine(Center(booking.Cancelled ? "*** CANCELLED TICKET ***" : "Admission ticket"));
        sb.AppendLine(new string('-', Width));
        sb.AppendLine(Row("Booking code", booking.Code));
        sb.AppendLine(Row("Customer", booking.CustomerName));
        sb.AppendLine(Row("Movie", booking.MovieTitle));
        if (movie is not null) sb.AppendLine(Row("", $"{movie.Genre} · {movie.AgeRating} · {movie.DurationText}"));
        sb.AppendLine(Row("Hall", booking.Hall.ToString()));
        sb.AppendLine(Row("Date and time", booking.ShowStart.ToString("ddd d MMM yyyy  HH:mm")));
        sb.AppendLine(Row("Seats", booking.SeatList));
        sb.AppendLine(new string('-', Width));
        foreach (var seat in booking.Seats) sb.AppendLine(Row(LineText(seat), Formatting.Money(seat.Price)));
        sb.AppendLine(new string('=', Width));
        sb.AppendLine(Row($"TOTAL ({booking.Seats.Count} tickets)", Formatting.Money(booking.Total)));
        sb.AppendLine(new string('=', Width));
        sb.AppendLine(Row("Booked", booking.BookedAt.ToString("dd MMM yyyy HH:mm")));
        sb.AppendLine();
        sb.Append(Center("Please arrive 10 minutes early. Enjoy!"));
        return sb.ToString();
    }
}
