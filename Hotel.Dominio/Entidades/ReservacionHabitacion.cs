namespace Hotel.Dominio.Entidades;

public class ReservacionHabitacion
{
    public int Id { get; set; }
    public int ReservacionId { get; set; }
    public int HabitacionId { get; set; }

    public Reservacion? Reservacion { get; set; }
    public Habitacion? Habitacion { get; set; }
}
