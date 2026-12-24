namespace CinemaBooking;

public enum SeatClass { Standard, VIP, Accessible }

public class Seat
{
    public Seat(char row, int number, SeatClass seatClass)
    {
        Row = row;
        Number = number;
        Class = seatClass;
    }

    public char Row { get; }
    public int Number { get; }
    public SeatClass Class { get; }
    public string Id => $"{Row}{Number}";
}
