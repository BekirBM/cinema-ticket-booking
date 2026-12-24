using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace CinemaBooking;

public static class SeatColors
{
    public static readonly Color Theater = Color.FromArgb(24, 26, 36);
    public static readonly Color Screen = Color.FromArgb(226, 234, 248);
    public static readonly Color Label = Color.FromArgb(150, 158, 180);
    public static readonly Color Free = Color.FromArgb(64, 160, 106);
    public static readonly Color Vip = Color.FromArgb(150, 92, 212);
    public static readonly Color Accessible = Color.FromArgb(50, 132, 216);
    public static readonly Color Booked = Color.FromArgb(178, 64, 70);
    public static readonly Color Selected = Color.FromArgb(255, 178, 36);
    public static readonly Color Highlight = Color.FromArgb(0, 229, 255);

    public static Color ForFree(SeatClass seatClass) =>
        seatClass == SeatClass.VIP ? Vip : seatClass == SeatClass.Accessible ? Accessible : Free;

    public static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

/// <summary>
/// Custom control that draws a cinema hall with GDI+: the screen, rows A-J,
/// the centre aisle and every seat. Free seats can be clicked to select
/// several at once; hovering highlights a seat and shows a tooltip.
/// </summary>
public class SeatMapControl : Control
{
    private const float Pad = 12, ScreenHeight = 64, LegendHeight = 34, LabelWidth = 26, AisleUnits = 1.3f;
    private readonly Dictionary<string, RectangleF> seatBounds = new();
    private readonly List<string> selected = new();
    private readonly ToolTip toolTip = new() { InitialDelay = 250, ReshowDelay = 100 };
    private IReadOnlyList<Seat> seats = Array.Empty<Seat>();
    private HashSet<string> booked = new();
    private HashSet<string> highlighted = new();
    private RectangleF screenBounds;
    private float cell;
    private string? hoverId;
    private string caption = "";
    private bool closed;

    public SeatMapControl()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = SeatColors.Theater;
    }

    public event EventHandler? SelectionChanged;

    /// <summary>Lets the form supply the tooltip text (prices live in the form's Cinema).</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<Seat, bool, string>? TooltipText { get; set; }

    /// <summary>A show that has started: seats are dimmed and cannot be selected.</summary>
    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Closed
    {
        get => closed;
        set { closed = value; if (closed) ClearSelection(); Invalidate(); }
    }

    public IReadOnlyList<string> SelectedSeatIds => selected;
    public Seat? GetSeat(string id) => seats.FirstOrDefault(s => s.Id == id);

    public void ShowSeats(IReadOnlyList<Seat> hallSeats, IEnumerable<string> bookedIds, bool isClosed, string text)
    {
        (seats, booked, closed, caption, hoverId) = (hallSeats, bookedIds.ToHashSet(), isClosed, text, null);
        highlighted.Clear();
        selected.Clear();
        ComputeLayout();
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetBooked(IEnumerable<string> bookedIds)
    {
        booked = bookedIds.ToHashSet();
        if (selected.RemoveAll(booked.Contains) > 0) SelectionChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    /// <summary>Seats of the booking picked in the history grid get a cyan outline.</summary>
    public void SetHighlight(IEnumerable<string> seatIds)
    {
        highlighted = seatIds.ToHashSet();
        Invalidate();
    }

    public void ClearSelection()
    {
        if (selected.Count == 0) return;
        selected.Clear();
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void ComputeLayout()
    {
        seatBounds.Clear();
        if (seats.Count == 0) return;
        int perRow = seats.Max(s => s.Number);
        float areaTop = Pad + ScreenHeight;
        float areaHeight = ClientSize.Height - areaTop - LegendHeight - Pad;
        cell = Math.Min(46, Math.Min((ClientSize.Width - 2 * (Pad + LabelWidth)) / (perRow + AisleUnits), areaHeight / Cinema.Rows.Length));
        if (cell < 8) return;

        float totalWidth = cell * (perRow + AisleUnits);
        float left = (ClientSize.Width - totalWidth) / 2;
        float top = areaTop + (areaHeight - cell * Cinema.Rows.Length) / 2;
        float gap = cell * 0.16f;
        foreach (var seat in seats)
        {
            // The aisle splits each row in half.
            float x = left + (seat.Number - 1) * cell + (seat.Number > perRow / 2 ? cell * AisleUnits : 0);
            float y = top + Cinema.Rows.IndexOf(seat.Row) * cell;
            seatBounds[seat.Id] = new RectangleF(x + gap / 2, y + gap / 2, cell - gap, cell - gap);
        }
        screenBounds = new RectangleF(left + totalWidth * 0.06f, Pad + 10, totalWidth * 0.88f, 28);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ComputeLayout();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var centered = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var labelBrush = new SolidBrush(SeatColors.Label);
        if (seatBounds.Count == 0) ComputeLayout();
        if (seats.Count == 0 || seatBounds.Count == 0)
        {
            using var font = new Font("Segoe UI", 13);
            g.DrawString(seats.Count == 0 ? "Select a showtime below to see its seat map" : "", font, labelBrush, ClientRectangle, centered);
            return;
        }

        // The screen is a gentle glowing curve.
        var r = screenBounds;
        using (var path = new GraphicsPath())
        {
            path.AddBezier(r.Left, r.Bottom, r.Left + r.Width * 0.3f, r.Top, r.Right - r.Width * 0.3f, r.Top, r.Right, r.Bottom);
            for (int i = 3; i >= 0; i--)
            {
                using var pen = new Pen(i == 0 ? SeatColors.Screen : Color.FromArgb(28, SeatColors.Screen), i == 0 ? 4 : i * 5)
                    { StartCap = LineCap.Round, EndCap = LineCap.Round };
                g.DrawPath(pen, path);
            }
        }
        using (var font = new Font("Segoe UI", 9, FontStyle.Bold))
        {
            g.DrawString("S C R E E N", font, labelBrush, new RectangleF(r.X, r.Bottom - 2, r.Width, 22), centered);
            g.DrawString(caption, font, labelBrush, 10, 8);
        }

        // Row letters on both sides.
        using (var rowFont = new Font("Segoe UI", Math.Clamp(cell * 0.34f, 8, 14), FontStyle.Bold, GraphicsUnit.Pixel))
        {
            foreach (var group in seatBounds.GroupBy(kv => kv.Key[0]))
            {
                float minX = group.Min(kv => kv.Value.Left), maxX = group.Max(kv => kv.Value.Right), y = group.First().Value.Y;
                g.DrawString(group.Key.ToString(), rowFont, labelBrush, new RectangleF(minX - LabelWidth - 4, y, LabelWidth, cell), centered);
                g.DrawString(group.Key.ToString(), rowFont, labelBrush, new RectangleF(maxX + 4, y, LabelWidth, cell), centered);
            }
        }

        float px = Math.Clamp(cell * 0.30f, 7, 13);
        using var numberFont = new Font("Segoe UI", px, FontStyle.Bold, GraphicsUnit.Pixel);
        using var symbolFont = new Font("Segoe UI Symbol", px * 1.15f, FontStyle.Regular, GraphicsUnit.Pixel);
        foreach (var seat in seats)
            DrawSeat(g, seat, seatBounds[seat.Id], seat.Class == SeatClass.Accessible ? symbolFont : numberFont, centered);
        DrawLegend(g, labelBrush);

        if (!closed) return;
        var band = new RectangleF(0, ClientSize.Height / 2f - 26, ClientSize.Width, 52);
        using var back = new SolidBrush(Color.FromArgb(200, 20, 20, 26));
        using var bannerFont = new Font("Segoe UI", 14, FontStyle.Bold);
        using var red = new SolidBrush(Color.FromArgb(255, 120, 110));
        g.FillRectangle(back, band);
        g.DrawString("Booking closed: this show has already started", bannerFont, red, band, centered);
    }

    private void DrawSeat(Graphics g, Seat seat, RectangleF r, Font font, StringFormat centered)
    {
        bool isBooked = booked.Contains(seat.Id);
        Color fill = isBooked ? SeatColors.Booked : selected.Contains(seat.Id) ? SeatColors.Selected : SeatColors.ForFree(seat.Class);
        if (closed) fill = SeatColors.Blend(fill, SeatColors.Theater, 0.55f);
        else if (seat.Id == hoverId && !isBooked) fill = ControlPaint.Light(fill, 0.4f);

        // Seat cushion with a darker back rest across the top.
        using (var path = RoundedRect(r, r.Width * 0.22f))
        using (var brush = new SolidBrush(fill))
            g.FillPath(brush, path);
        var backRest = new RectangleF(r.X + r.Width * 0.14f, r.Y + r.Height * 0.08f, r.Width * 0.72f, r.Height * 0.26f);
        using (var path = RoundedRect(backRest, backRest.Height * 0.4f))
        using (var brush = new SolidBrush(SeatColors.Blend(fill, Color.Black, 0.22f)))
            g.FillPath(brush, path);

        if (highlighted.Contains(seat.Id))
        {
            using var pen = new Pen(SeatColors.Highlight, 3);
            using var path = RoundedRect(RectangleF.Inflate(r, 2, 2), r.Width * 0.25f);
            g.DrawPath(pen, path);
        }
        if (r.Width < 14) return;
        string text = isBooked ? "✕" : seat.Class == SeatClass.Accessible ? "♿" : seat.Number.ToString();
        using var textBrush = new SolidBrush(Color.FromArgb(isBooked || closed ? 150 : 255, Color.White));
        g.DrawString(text, font, textBrush, new RectangleF(r.X, r.Y + r.Height * 0.32f, r.Width, r.Height * 0.62f), centered);
    }

    private void DrawLegend(Graphics g, Brush textBrush)
    {
        var items = new (string Text, Color Color)[]
        {
            ("Standard", SeatColors.Free), ("VIP", SeatColors.Vip), ("Accessible", SeatColors.Accessible),
            ("Booked", SeatColors.Booked), ("Selected", SeatColors.Selected), ("Booking", SeatColors.Highlight)
        };
        using var font = new Font("Segoe UI", 8.5f);
        float x = Math.Max(Pad, (ClientSize.Width - items.Sum(i => 34 + g.MeasureString(i.Text, font).Width)) / 2);
        float y = ClientSize.Height - LegendHeight + 6;
        foreach (var (text, color) in items)
        {
            using var path = RoundedRect(new RectangleF(x, y + 2, 15, 15), 4);
            using var brush = new SolidBrush(color);
            using var pen = new Pen(color, 2.5f);
            if (text == "Booking") g.DrawPath(pen, path); else g.FillPath(brush, path);
            g.DrawString(text, font, textBrush, x + 20, y + 1);
            x += 34 + g.MeasureString(text, font).Width;
        }
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Max(1, radius * 2);
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private string? HitTest(Point point) => seatBounds.FirstOrDefault(kv => kv.Value.Contains(point)).Key;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string? id = HitTest(e.Location);
        Cursor = id is not null && !closed && !booked.Contains(id) ? Cursors.Hand : Cursors.Default;
        if (id == hoverId) return;
        hoverId = id;
        toolTip.SetToolTip(this, id is not null && GetSeat(id) is { } seat ? TooltipText?.Invoke(seat, booked.Contains(id)) ?? id : "");
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hoverId = null;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || closed || HitTest(e.Location) is not { } id || booked.Contains(id)) return;
        if (!selected.Remove(id))
        {
            if (selected.Count >= Cinema.MaxSeatsPerBooking)
            {
                System.Media.SystemSounds.Beep.Play();
                return;
            }
            selected.Add(id);
        }
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) toolTip.Dispose();
        base.Dispose(disposing);
    }
}
