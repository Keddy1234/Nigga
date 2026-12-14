using System.Data;
using Hotel.Dominio.DTOs;
using Hotel.Dominio.Entidades;
using Hotel.Dominio.Enums;
using Hotel.Dominio.Excepciones;
using Hotel.Dominio.Interfaces;
using Hotel.Dominio.Reglas;
using Hotel.Dominio.ValueObjects;

namespace Hotel.LogicaNegocios.Servicios;

public class ReservacionServicio : IReservacionServicio
{
    private const int EstadiasParaClienteFrecuente = 3;
    public const int DiasMaximoCancelacion = 15;
    private readonly IUnidadTrabajo _uow;

    public ReservacionServicio(IUnidadTrabajo uow)
    {
        _uow = uow;
    }

    public Task<List<Reservacion>> BuscarAsync(FiltroReservacionDto filtro) => _uow.Reservaciones.BuscarAsync(filtro);

    public async Task<Reservacion> ObtenerAsync(int id)
        => await _uow.Reservaciones.ObtenerDetalleAsync(id) ?? throw new NoEncontradoException("Reservación no encontrada.");

    public async Task<Reservacion> ObtenerPorCodigoAsync(string codigo)
        => await _uow.Reservaciones.ObtenerPorCodigoAsync(codigo.Trim().ToUpper())
           ?? throw new NoEncontradoException("No existe una reservación con ese código.");

    public Task<List<Reservacion>> ActivasPorDocumentoAsync(string numeroDocumento)
        => _uow.Reservaciones.ListarActivasPorDocumentoAsync(numeroDocumento.Trim());

    public async Task<CotizacionDto> CotizarAsync(CotizarReservacionDto dto)
    {
        if (!Enum.IsDefined(typeof(Moneda), dto.Moneda))
            throw new ReglaNegocioException("La moneda seleccionada no es válida (use CRC o USD).");

        var rango = new RangoFechas(dto.FechaInicio, dto.FechaFin);
        var hab = await _uow.Habitaciones.ObtenerConTipoAsync(dto.HabitacionId)
                  ?? throw new NoEncontradoException("Habitación no encontrada.");
        int cantHabitaciones = Math.Max(1, dto.CantidadHabitaciones);
        ValidarCapacidad(hab, dto.CantidadHuespedes, cantHabitaciones);

        bool frecuente = dto.ClienteId.HasValue && await EsClienteFrecuenteAsync(dto.ClienteId.Value);
        return CalculadoraCosto.Calcular(rango, hab.TipoHabitacion!.PrecioBasePorNoche, dto.CantidadHuespedes, frecuente, dto.Moneda, cantHabitaciones);
    }

    public async Task<Reservacion> CrearAsync(CrearReservacionDto dto)
    {
        if (!Enum.IsDefined(typeof(Moneda), dto.Moneda))
            throw new ReglaNegocioException("La moneda seleccionada no es válida (use CRC o USD).");

        var rango = new RangoFechas(dto.FechaInicio, dto.FechaFin);
        if (rango.Entrada < DateTime.Today)
            throw new ReglaNegocioException("No se permiten reservaciones con fecha de entrada pasada.");

        if (await _uow.Clientes.ObtenerPorIdAsync(dto.ClienteId) == null)
            throw new NoEncontradoException("Cliente no encontrado.");

        // Serializable: la verificación de traslape y la inserción quedan protegidas frente a reservas simultáneas
        await _uow.IniciarTransaccionAsync(IsolationLevel.Serializable);
        try
        {
            var habitaciones = await ResolverHabitacionesMismoTipoAsync(dto, rango, excluirReservacionId: null);
            var habPrincipal = habitaciones[0];
            ValidarCapacidad(habPrincipal, dto.CantidadHuespedes, habitaciones.Count);

            bool frecuente = await EsClienteFrecuenteAsync(dto.ClienteId);
            var cotizacion = CalculadoraCosto.Calcular(
                rango,
                habPrincipal.TipoHabitacion!.PrecioBasePorNoche,
                dto.CantidadHuespedes,
                frecuente,
                dto.Moneda,
                habitaciones.Count);

            string? obsCombinada = ConstruirObservacionesReserva(dto.Observaciones, habitaciones);
            var reservacion = new Reservacion
            {
                Codigo = await GenerarCodigoAsync(rango.Entrada.Year),
                ClienteId = dto.ClienteId,
                HabitacionId = habPrincipal.Id,
                FechaInicio = dto.FechaInicio,
                FechaFin = rango.Salida,
                CantidadHuespedes = dto.CantidadHuespedes,
                Observaciones = ConversorMoneda.AdjuntarEtiquetaMoneda(obsCombinada, dto.Moneda),
                CostoTotal = cotizacion.Total,
                Estado = EstadoReservacion.PendientePago,
                FechaCreacion = DateTime.Now,
                HabitacionesAsignadas = habitaciones
                    .Select(h => new ReservacionHabitacion { HabitacionId = h.Id })
                    .ToList()
            };

            await _uow.Reservaciones.AgregarAsync(reservacion);
            await _uow.GuardarAsync();
            await _uow.ConfirmarAsync();
            return await _uow.Reservaciones.ObtenerDetalleAsync(reservacion.Id) ?? reservacion;
        }
        catch
        {
            await _uow.RevertirAsync();
            throw;
        }
    }

    public async Task ModificarAsync(int id, CrearReservacionDto dto)
    {
        if (!Enum.IsDefined(typeof(Moneda), dto.Moneda))
            throw new ReglaNegocioException("La moneda seleccionada no es válida (use CRC o USD).");

        var rango = new RangoFechas(dto.FechaInicio, dto.FechaFin);

        await _uow.IniciarTransaccionAsync(IsolationLevel.Serializable);
        try
        {
            var reservacion = await _uow.Reservaciones.ObtenerDetalleAsync(id)
                              ?? throw new NoEncontradoException("Reservación no encontrada.");
            if (reservacion.Estado is not (EstadoReservacion.PendientePago or EstadoReservacion.Confirmada))
                throw new ReglaNegocioException($"No se puede modificar una reservación en estado {reservacion.Estado}.");
            if (rango.Entrada < DateTime.Today)
                throw new ReglaNegocioException("No se permiten fechas de entrada pasadas.");

            var habitaciones = await ResolverHabitacionesMismoTipoAsync(dto, rango, excluirReservacionId: id);
            var habPrincipal = habitaciones[0];
            ValidarCapacidad(habPrincipal, dto.CantidadHuespedes, habitaciones.Count);

            bool frecuente = await EsClienteFrecuenteAsync(reservacion.ClienteId);
            var cotizacion = CalculadoraCosto.Calcular(
                rango,
                habPrincipal.TipoHabitacion!.PrecioBasePorNoche,
                dto.CantidadHuespedes,
                frecuente,
                dto.Moneda,
                habitaciones.Count);

            string? obsCombinada = ConstruirObservacionesReserva(dto.Observaciones, habitaciones);
            reservacion.HabitacionId = habPrincipal.Id;
            reservacion.FechaInicio = dto.FechaInicio;
            reservacion.FechaFin = rango.Salida;
            reservacion.CantidadHuespedes = dto.CantidadHuespedes;
            reservacion.Observaciones = ConversorMoneda.AdjuntarEtiquetaMoneda(obsCombinada, dto.Moneda);
            reservacion.CostoTotal = cotizacion.Total;
            var nuevosIds = habitaciones.Select(h => h.Id).ToHashSet();
            foreach (var quitar in reservacion.HabitacionesAsignadas.Where(x => !nuevosIds.Contains(x.HabitacionId)).ToList())
            {
                reservacion.HabitacionesAsignadas.Remove(quitar);
            }
            foreach (var h in habitaciones)
            {
                if (!reservacion.HabitacionesAsignadas.Any(x => x.HabitacionId == h.Id))
                {
                    reservacion.HabitacionesAsignadas.Add(new ReservacionHabitacion
                    {
                        ReservacionId = reservacion.Id,
                        HabitacionId = h.Id
                    });
                }
            }

            await _uow.GuardarAsync();
            await _uow.ConfirmarAsync();
        }
        catch
        {
            await _uow.RevertirAsync();
            throw;
        }
    }

    public async Task CancelarAsync(int id)
    {
        var reservacion = await _uow.Reservaciones.ObtenerPorIdAsync(id)
                          ?? throw new NoEncontradoException("Reservación no encontrada.");
        if (reservacion.Estado is not (EstadoReservacion.PendientePago or EstadoReservacion.Confirmada))
            throw new ReglaNegocioException($"No se puede cancelar una reservación en estado {reservacion.Estado}.");
        if (DateTime.Now > reservacion.FechaCreacion.AddDays(DiasMaximoCancelacion))
            throw new ReglaNegocioException($"El plazo máximo de cancelación es de {DiasMaximoCancelacion} días a partir de la fecha en que se realizó la reservación.");

        reservacion.Estado = EstadoReservacion.Cancelada;
        await _uow.GuardarAsync();
    }

    public async Task CheckInAsync(int id, CheckInDto dto)
    {
        await _uow.IniciarTransaccionAsync();
        try
        {
            var reservacion = await _uow.Reservaciones.ObtenerDetalleAsync(id)
                              ?? throw new NoEncontradoException("Reservación no encontrada.");

            if (reservacion.Estado == EstadoReservacion.Completada || reservacion.FechaCheckOut.HasValue)
                throw new ReglaNegocioException("Esta reservación ya realizó Check-Out y no se puede volver a hacer Check-In.");
            if (reservacion.Estado == EstadoReservacion.EnCurso)
                throw new ReglaNegocioException("Esta reservación ya tiene un Check-In activo (En Curso).");
            if (reservacion.Estado != EstadoReservacion.Confirmada)
                throw new ReglaNegocioException("Solo se permite el check-in de reservaciones confirmadas.");

            var idsAsignadas = reservacion.ObtenerHabitacionIds();
            if (!idsAsignadas.Contains(dto.HabitacionId))
                throw new ReglaNegocioException("La habitación no corresponde a la reservación.");

            // Política de llegada: desde el día de entrada hasta un día después (hora oficial Costa Rica UTC-6)
            var hoy = DateTime.UtcNow.AddHours(-6).Date;
            if (hoy < reservacion.FechaInicio.Date || hoy > reservacion.FechaInicio.Date.AddDays(1))
                throw new ReglaNegocioException("El check-in está fuera de la política de llegada.");

            var habitaciones = await ObtenerHabitacionesDeReservacionAsync(reservacion);
            foreach (var hab in habitaciones)
            {
                if (hab.FueraDeServicio || hab.EstadoOperativo == EstadoHabitacion.Ocupada)
                    throw new ReglaNegocioException($"La habitación {hab.Numero} no está lista (estado: {hab.EstadoOperativo}).");
            }

            reservacion.Estado = EstadoReservacion.EnCurso;
            reservacion.FechaCheckIn = DateTime.Now;
            reservacion.Observaciones = AdjuntarNotasCheckIn(reservacion.Observaciones, dto.Acompanantes, dto.NumeroLlave);
            foreach (var hab in habitaciones)
                hab.EstadoOperativo = EstadoHabitacion.Ocupada;

            await _uow.GuardarAsync();
            await _uow.ConfirmarAsync();
        }
        catch
        {
            await _uow.RevertirAsync();
            throw;
        }
    }

    public async Task<EstadoCuentaDto> CheckOutAsync(int id)
    {
        await _uow.IniciarTransaccionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var reservacion = await _uow.Reservaciones.ObtenerDetalleAsync(id)
                              ?? throw new NoEncontradoException("Reservación no encontrada.");
            if (reservacion.Estado != EstadoReservacion.EnCurso || reservacion.FechaCheckIn == null)
                throw new ReglaNegocioException("No se puede hacer check-out sin check-in previo.");

            var cuenta = await CalcularCuentaAsync(reservacion);
            if (cuenta.Saldo > 0)
                throw new ReglaNegocioException($"Hay un saldo pendiente de {cuenta.Saldo:N2}. Registre el pago antes del check-out.");

            reservacion.Estado = EstadoReservacion.Completada;
            reservacion.FechaCheckOut = DateTime.Now;
            foreach (var hab in await ObtenerHabitacionesDeReservacionAsync(reservacion))
                hab.EstadoOperativo = EstadoHabitacion.EnLimpieza;

            await _uow.GuardarAsync();
            await _uow.ConfirmarAsync();
            return cuenta;
        }
        catch
        {
            await _uow.RevertirAsync();
            throw;
        }
    }

    public async Task<EstadoCuentaDto> EstadoCuentaAsync(int id)
    {
        var reservacion = await ObtenerAsync(id);
        return await CalcularCuentaAsync(reservacion);
    }

    public async Task<FacturaDto> GenerarFacturaAsync(int id, Moneda? monedaFacturacion = null)
    {
        if (monedaFacturacion.HasValue && !Enum.IsDefined(typeof(Moneda), monedaFacturacion.Value))
            throw new ReglaNegocioException("La moneda de facturación no es válida (use CRC o USD).");

        var r = await ObtenerAsync(id);
        var cuenta = await CalcularCuentaAsync(r);
        var monedaReserva = cuenta.MonedaReserva;
        var destino = monedaFacturacion ?? monedaReserva;
        decimal tc = ConversorMoneda.TipoCambioUsdActual;

        decimal hospedajeCrc = Math.Round(cuenta.Hospedaje, 2, MidpointRounding.AwayFromZero);
        decimal subtotalCrc = Math.Round(hospedajeCrc / (1m + CalculadoraCosto.Iva), 2, MidpointRounding.AwayFromZero);
        decimal ivaCrc = Math.Round(hospedajeCrc - subtotalCrc, 2, MidpointRounding.AwayFromZero);
        decimal consumosCrc = Math.Round(cuenta.Consumos, 2, MidpointRounding.AwayFromZero);
        decimal totalGeneralCrc = Math.Round(hospedajeCrc + consumosCrc, 2, MidpointRounding.AwayFromZero);
        decimal pagadoCrc = Math.Round(cuenta.Pagado, 2, MidpointRounding.AwayFromZero);
        decimal saldoCrc = Math.Max(0m, Math.Round(cuenta.Saldo, 2, MidpointRounding.AwayFromZero));

        decimal hospedajeUsd = ConversorMoneda.ColonesADolares(hospedajeCrc, tc);
        decimal subtotalUsd = Math.Round(hospedajeUsd / (1m + CalculadoraCosto.Iva), 2, MidpointRounding.AwayFromZero);
        decimal ivaUsd = Math.Round(hospedajeUsd - subtotalUsd, 2, MidpointRounding.AwayFromZero);
        decimal consumosUsd = ConversorMoneda.ColonesADolares(consumosCrc, tc);
        decimal totalGeneralUsd = Math.Round(hospedajeUsd + consumosUsd, 2, MidpointRounding.AwayFromZero);
        decimal pagadoUsd = ConversorMoneda.ColonesADolares(pagadoCrc, tc);
        decimal saldoUsd = Math.Max(0m, ConversorMoneda.ColonesADolares(saldoCrc, tc));

        bool enDolares = destino == Moneda.USD;

        return new FacturaDto
        {
            NumeroFactura = $"FAC-{r.Codigo}",
            FechaEmision = DateTime.Now,
            ReservacionId = r.Id,
            CodigoReservacion = r.Codigo,
            ClienteNombre = r.Cliente?.NombreCompleto ?? $"Cliente #{r.ClienteId}",
            ClienteDocumento = r.Cliente?.NumeroDocumento ?? string.Empty,
            ClienteEmail = r.Cliente?.Email,
            Habitacion = r.ResumenHabitaciones(),
            FechaInicio = r.FechaInicio,
            FechaFin = r.FechaFin,
            CantidadHuespedes = r.CantidadHuespedes,
            CantidadHabitaciones = r.CantidadHabitaciones,
            Estado = r.Estado.ToString(),
            Observaciones = r.Observaciones,

            MonedaReserva = monedaReserva,
            MonedaFacturacion = destino,
            SimboloMoneda = ConversorMoneda.Simbolo(destino),
            TipoCambioUsd = tc,
            ConversionAplicada = destino != Moneda.CRC || monedaReserva != Moneda.CRC,

            SubtotalHospedajeFacturado = enDolares ? subtotalUsd : subtotalCrc,
            IvaHospedajeFacturado = enDolares ? ivaUsd : ivaCrc,
            HospedajeFacturado = enDolares ? hospedajeUsd : hospedajeCrc,
            ConsumosFacturados = enDolares ? consumosUsd : consumosCrc,
            TotalFacturado = enDolares ? totalGeneralUsd : totalGeneralCrc,
            PagadoFacturado = enDolares ? pagadoUsd : pagadoCrc,
            SaldoFacturado = enDolares ? saldoUsd : saldoCrc,

            SubtotalHospedajeCrc = subtotalCrc,
            IvaHospedajeCrc = ivaCrc,
            HospedajeCrc = hospedajeCrc,
            ConsumosCrc = consumosCrc,
            TotalGeneralCrc = totalGeneralCrc,
            PagadoCrc = pagadoCrc,
            SaldoCrc = saldoCrc,

            SubtotalHospedajeUsd = subtotalUsd,
            IvaHospedajeUsd = ivaUsd,
            HospedajeUsd = hospedajeUsd,
            ConsumosUsd = consumosUsd,
            TotalGeneralUsd = totalGeneralUsd,
            PagadoUsd = pagadoUsd,
            SaldoUsd = saldoUsd
        };
    }

    private async Task<List<Habitacion>> ResolverHabitacionesMismoTipoAsync(CrearReservacionDto dto, RangoFechas rango, int? excluirReservacionId)
    {
        var habPrincipal = await _uow.Habitaciones.ObtenerConTipoAsync(dto.HabitacionId)
                           ?? throw new NoEncontradoException("Habitación no encontrada.");
        ValidarHabitacionReservable(habPrincipal);

        var idsExplicitos = new List<int> { habPrincipal.Id };
        if (dto.HabitacionIds != null)
        {
            foreach (int idExtra in dto.HabitacionIds)
            {
                if (idExtra > 0 && !idsExplicitos.Contains(idExtra))
                    idsExplicitos.Add(idExtra);
            }
        }

        int cantidadSolicitada = Math.Max(1, Math.Max(dto.CantidadHabitaciones, idsExplicitos.Count));
        var seleccionadas = new List<Habitacion>();

        foreach (int hid in idsExplicitos)
        {
            var hab = hid == habPrincipal.Id
                ? habPrincipal
                : await _uow.Habitaciones.ObtenerConTipoAsync(hid)
                  ?? throw new NoEncontradoException($"Habitación #{hid} no encontrada.");

            ValidarHabitacionReservable(hab);
            if (hab.TipoHabitacionId != habPrincipal.TipoHabitacionId)
            {
                throw new ReglaNegocioException(
                    "Solo se pueden reservar múltiples habitaciones en una misma factura cuando todas pertenecen al mismo tipo de habitación.");
            }
            seleccionadas.Add(hab);
        }

        if (seleccionadas.Count < cantidadSolicitada)
        {
            var disponiblesMismoTipo = await _uow.Habitaciones.ListarDisponiblesAsync(
                rango.Entrada, rango.Salida, 1, habPrincipal.TipoHabitacionId);

            foreach (var cand in disponiblesMismoTipo)
            {
                if (seleccionadas.Any(h => h.Id == cand.Id))
                    continue;

                var extra = await _uow.Habitaciones.ObtenerConTipoAsync(cand.Id);
                if (extra == null || extra.FueraDeServicio || extra.TipoHabitacionId != habPrincipal.TipoHabitacionId)
                    continue;

                seleccionadas.Add(extra);
                if (seleccionadas.Count >= cantidadSolicitada)
                    break;
            }
        }

        if (seleccionadas.Count < cantidadSolicitada)
        {
            throw new ConflictoException(
                $"Solo hay {seleccionadas.Count} habitación(es) disponible(s) de tipo {habPrincipal.TipoHabitacion!.Nombre} para esas fechas (se solicitaron {cantidadSolicitada}).");
        }

        foreach (var hab in seleccionadas)
        {
            if (await _uow.Reservaciones.ExisteTraslapeAsync(hab.Id, rango.Entrada, rango.Salida, excluirReservacionId))
                throw new ConflictoException($"La habitación {hab.Numero} ya tiene una reservación en esas fechas.");
        }

        return seleccionadas;
    }

    private async Task<List<Habitacion>> ObtenerHabitacionesDeReservacionAsync(Reservacion reservacion)
    {
        var lista = reservacion.HabitacionesAsignadas
            .Select(rh => rh.Habitacion)
            .Where(h => h != null)
            .Cast<Habitacion>()
            .DistinctBy(h => h.Id)
            .ToList();

        if (lista.Count == 0 && reservacion.Habitacion != null)
            lista.Add(reservacion.Habitacion);

        if (lista.Count == 0 && reservacion.HabitacionId > 0)
        {
            var hab = await _uow.Habitaciones.ObtenerConTipoAsync(reservacion.HabitacionId);
            if (hab != null) lista.Add(hab);
        }

        return lista;
    }

    private static string? ConstruirObservacionesReserva(string? observacionesUsuario, IReadOnlyList<Habitacion> habitaciones)
    {
        string? notasLimpias = SanitizarObservaciones(observacionesUsuario);
        if (habitaciones.Count <= 1)
            return notasLimpias;

        string tipo = habitaciones[0].TipoHabitacion?.Nombre ?? "Habitación";
        string nums = string.Join(", ", habitaciones.OrderBy(h => h.Numero).Select(h => h.Numero));
        string etiquetaMulti = $"{habitaciones.Count} habitaciones ({tipo}): Habs. {nums}";

        if (string.IsNullOrWhiteSpace(notasLimpias))
            return etiquetaMulti;

        if (notasLimpias.Contains($"Habs. {nums}", StringComparison.OrdinalIgnoreCase))
            return notasLimpias;

        return $"{etiquetaMulti} | {notasLimpias}";
    }

    private static string? AdjuntarNotasCheckIn(string? actual, string? acompanantes, string? numeroLlave)
    {
        string extras = string.Empty;
        if (!string.IsNullOrWhiteSpace(acompanantes))
            extras += $"Acompañantes: {acompanantes.Trim()}";
        if (!string.IsNullOrWhiteSpace(numeroLlave))
            extras = string.IsNullOrWhiteSpace(extras)
                ? $"Llave: {numeroLlave.Trim()}"
                : $"{extras} | Llave: {numeroLlave.Trim()}";

        if (string.IsNullOrWhiteSpace(extras))
            return actual;

        string baseObs = (actual ?? string.Empty).Trim(' ', '|');
        if (string.IsNullOrWhiteSpace(baseObs))
            return extras.Length <= 500 ? extras : extras[..500];

        string separador = " | ";
        if (baseObs.Length + separador.Length + extras.Length <= 500)
            return $"{baseObs}{separador}{extras}";

        int maxExtra = Math.Max(0, 500 - baseObs.Length - separador.Length);
        return maxExtra > 0 ? $"{baseObs}{separador}{extras[..maxExtra]}" : baseObs[..Math.Min(500, baseObs.Length)];
    }

    private async Task<EstadoCuentaDto> CalcularCuentaAsync(Reservacion r)
    {
        var monedaReserva = ConversorMoneda.DetectarMonedaDesdeObservaciones(r.Observaciones);
        return new EstadoCuentaDto
        {
            ReservacionId = r.Id,
            Codigo = r.Codigo,
            Hospedaje = r.CostoTotal,
            Consumos = await _uow.Pedidos.TotalConsumosAsync(r.Id),
            Pagado = await _uow.Pagos.TotalPagadoAsync(r.Id),
            MonedaReserva = monedaReserva,
            MonedaFacturacion = monedaReserva,
            TipoCambioUsd = ConversorMoneda.TipoCambioUsdActual
        };
    }

    private async Task<bool> EsClienteFrecuenteAsync(int clienteId)
        => await _uow.Clientes.ContarEstadiasCompletadasAsync(clienteId) >= EstadiasParaClienteFrecuente;

    private async Task<string> GenerarCodigoAsync(int anio)
    {
        int siguiente = await _uow.Reservaciones.ContarDelAnioAsync(anio) + 1;
        return $"RES-{anio}-{siguiente:D4}";
    }

    private static void ValidarHabitacionReservable(Habitacion hab)
    {
        if (hab.FueraDeServicio)
            throw new ReglaNegocioException("La habitación está fuera de servicio o en mantenimiento.");
    }

    private static void ValidarCapacidad(Habitacion hab, int huespedes, int cantidadHabitaciones = 1)
    {
        if (huespedes < 1)
            throw new ReglaNegocioException("La cantidad de huéspedes debe ser al menos 1.");

        int cantHab = Math.Max(1, cantidadHabitaciones);
        int capPorHab = hab.TipoHabitacion!.CapacidadTotal;
        int capTotal = capPorHab * cantHab;
        if (huespedes > capTotal)
        {
            throw new ReglaNegocioException(cantHab > 1
                ? $"Las {cantHab} habitaciones de tipo {hab.TipoHabitacion.Nombre} admiten como máximo {capTotal} huéspedes ({capPorHab} por habitación)."
                : $"La habitación admite como máximo {capPorHab} huéspedes.");
        }
    }

    private static string? SanitizarObservaciones(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        string limpio = new string(texto.Where(ch => !char.IsControl(ch) && ch != '<' && ch != '>').ToArray()).Trim();
        return string.IsNullOrWhiteSpace(limpio) ? null : limpio;
    }
}
