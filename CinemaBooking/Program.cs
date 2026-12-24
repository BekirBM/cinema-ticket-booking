namespace CinemaBooking;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        // Two open copies would save over each other's bookings.
        using var onlyCopy = new Mutex(true, "CinemaBookingCombined", out bool isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Lumen Cinema is already open.", "Lumen Cinema", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Application.Run(new MainForm());
    }
}
