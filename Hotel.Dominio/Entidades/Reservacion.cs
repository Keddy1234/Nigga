using Hotel.Dominio.Enums;

namespace Hotel.Dominio.Entidades;

public class Reservacion
{
    public int Id { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public int ClienteId { get; set; }
    public int HabitacionId { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public EstadoReservacion Estado { get; set; } = EstadoReservacion.PendientePago;
    public decimal CostoTotal { get; set; }
    public int CantidadHuespedes { get; set; }
    public string? Observaciones { get; set; }
    public DateTime? FechaCheckIn { get; set; }
    public DateTime? FechaCheckOut { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.Now;

    public Cliente? Cliente { get; set; }
    public Habitacion? Habitacion { get; set; }
    public ICollection<ReservacionHabitacion> HabitacionesAsignadas { get; set; } = new List<ReservacionHabitacion>();
    public ICollection<Pago> Pagos { get; set; } = new List<Pago>();
    public ICollection<PedidoRestaurante> Pedidos { get; set; } = new List<PedidoRestaurante>();

    public int CantidadHabitaciones => HabitacionesAsignadas.Count > 0
        ? HabitacionesAsignadas.Select(rh => rh.HabitacionId).Distinct().Count()
        : 1;

    public bool EstaActiva =>
        Estado is EstadoReservacion.PendientePago or EstadoReservacion.Confirmada or EstadoReservacion.EnCurso;

    public IReadOnlyList<int> ObtenerHabitacionIds()
    {
        if (HabitacionesAsignadas.Count > 0)
        {
            var ids = HabitacionesAsignadas
                .Select(rh => rh.HabitacionId)
                .Where(id => id > 0)
                .Distinct()
                .ToList();
            if (ids.Count > 0)
                return ids;
        }

        return HabitacionId > 0 ? new[] { HabitacionId } : Array.Empty<int>();
    }

    public string ResumenHabitaciones()
    {
        var habs = HabitacionesAsignadas
            .Select(rh => rh.Habitacion)
            .Where(h => h != null)
            .DistinctBy(h => h!.Id)
            .OrderBy(h => h!.Numero)
            .ToList();

        if (habs.Count > 1)
        {
            string nums = string.Join(", ", habs.Select(h => h!.Numero));
            string? tipo = habs.Select(h => h!.TipoHabitacion?.Nombre).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            return string.IsNullOrWhiteSpace(tipo)
                ? $"Habs. {nums} ({habs.Count}x)"
                : $"Habs. {nums} ({habs.Count}x {tipo})";
        }

        if (HabitacionesAsignadas.Count > 1)
        {
            string ids = string.Join(", ", HabitacionesAsignadas.Select(rh => $"#{rh.HabitacionId}").Distinct());
            return $"Habs. {ids} ({CantidadHabitaciones}x)";
        }

        var unica = habs.FirstOrDefault() ?? Habitacion;
        return unica != null
            ? $"Hab. {unica.Numero} (Piso {unica.Piso})"
            : $"Hab. #{HabitacionId}";
    }
}
