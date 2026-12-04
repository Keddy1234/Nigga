using Hotel.Api.Servicios;
using Hotel.Dominio.DTOs;
using Hotel.Dominio.Enums;
using Hotel.Dominio.Interfaces;
using Hotel.Dominio.Reglas;
using Microsoft.AspNetCore.Mvc;

namespace Hotel.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ReservacionesController : ApiControllerBase
{
    private readonly IReservacionServicio _servicio;
    private readonly TipoCambioServicio _tipoCambio;

    public ReservacionesController(IReservacionServicio servicio, TipoCambioServicio tipoCambio)
    {
        _servicio = servicio;
        _tipoCambio = tipoCambio;
    }

    [HttpGet]
    public async Task<IActionResult> Buscar([FromQuery] FiltroReservacionDto filtro)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.BuscarAsync(filtro)));
    }

    [HttpGet("mis-reservaciones")]
    public async Task<IActionResult> MisReservaciones()
    {
        var sesion = ObtenerSesionHuesped();
        if (sesion == null)
            return Unauthorized(new { mensaje = "Debe iniciar sesión para consultar sus reservaciones." });

        return await EjecutarAsync(async () =>
            Ok(await _servicio.BuscarAsync(new FiltroReservacionDto { ClienteId = sesion.ClienteId })));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Obtener(int id)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.ObtenerAsync(id)));
    }

    [HttpGet("codigo/{codigo}")]
    public async Task<IActionResult> ObtenerPorCodigo(string codigo)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.ObtenerPorCodigoAsync(codigo)));
    }

    [HttpGet("documento/{numeroDocumento}")]
    public async Task<IActionResult> PorDocumento(string numeroDocumento)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.ActivasPorDocumentoAsync(numeroDocumento)));
    }

    [HttpPost("cotizar")]
    public async Task<IActionResult> Cotizar(CotizarReservacionDto dto)
        => await EjecutarAsync(async () => Ok(await _servicio.CotizarAsync(dto)));

    [HttpPost]
    public async Task<IActionResult> Crear(CrearReservacionDto dto)
    {
        if (RequerirHuespedOAdmin(out var sesion) is { } authError) return authError;
        if (sesion != null && dto.ClienteId != sesion.ClienteId)
            return StatusCode(403, new { mensaje = "No tiene autorización para crear reservaciones a nombre de otro cliente." });

        return await EjecutarAsync(async () =>
        {
            var creada = await _servicio.CrearAsync(dto);
            return CreatedAtAction(nameof(Obtener), new { id = creada.Id }, creada);
        });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Modificar(int id, CrearReservacionDto dto)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () =>
        {
            await _servicio.ModificarAsync(id, dto);
            return NoContent();
        });
    }

    [HttpPost("{id:int}/cancelar")]
    public async Task<IActionResult> Cancelar(int id)
    {
        if (RequerirHuespedOAdmin(out var sesion) is { } authError) return authError;
        return await EjecutarAsync(async () =>
        {
            if (sesion != null)
            {
                var reserva = await _servicio.ObtenerAsync(id);
                if (reserva.ClienteId != sesion.ClienteId)
                    return StatusCode(403, new { mensaje = "No tiene autorización para cancelar esta reservación." });
            }
            await _servicio.CancelarAsync(id);
            return NoContent();
        });
    }

    [HttpPost("{id:int}/checkin")]
    public async Task<IActionResult> CheckIn(int id, CheckInDto dto)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () =>
        {
            await _servicio.CheckInAsync(id, dto);
            return NoContent();
        });
    }

    [HttpPost("{id:int}/checkout")]
    public async Task<IActionResult> CheckOut(int id)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.CheckOutAsync(id)));
    }

    [HttpGet("{id:int}/cuenta")]
    public async Task<IActionResult> EstadoCuenta(int id)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.EstadoCuentaAsync(id)));
    }

    [HttpGet("tipo-cambio")]
    public async Task<IActionResult> ObtenerTipoCambio([FromQuery] bool actualizar = false)
        => Ok(await _tipoCambio.ObtenerAsync(actualizar));

    [HttpPut("tipo-cambio")]
    public async Task<IActionResult> ActualizarTipoCambio(ActualizarTipoCambioDto dto)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(() => Task.FromResult<IActionResult>(Ok(_tipoCambio.ActualizarManual(dto.TipoCambioUsd))));
    }

    [HttpGet("{id:int}/factura")]
    public async Task<IActionResult> Factura(int id, [FromQuery] Moneda? moneda)
    {
        if (RequerirHuespedOAdmin(out var sesion) is { } authError) return authError;
        return await EjecutarAsync(async () =>
        {
            if (sesion != null)
            {
                var reserva = await _servicio.ObtenerAsync(id);
                if (reserva.ClienteId != sesion.ClienteId)
                    return StatusCode(403, new { mensaje = "No tiene autorización para consultar esta factura." });
            }
            return Ok(await _servicio.GenerarFacturaAsync(id, moneda));
        });
    }

    [HttpGet("{id:int}/factura/pdf")]
    public async Task<IActionResult> FacturaPdf(int id, [FromQuery] Moneda? moneda)
    {
        if (RequerirHuespedOAdmin(out var sesion) is { } authError) return authError;
        return await EjecutarAsync(async () =>
        {
            if (sesion != null)
            {
                var reserva = await _servicio.ObtenerAsync(id);
                if (reserva.ClienteId != sesion.ClienteId)
                    return StatusCode(403, new { mensaje = "No tiene autorización para descargar esta factura." });
            }
            var factura = await _servicio.GenerarFacturaAsync(id, moneda);
            var pdfBytes = GeneradorFacturaPdf.Generar(factura);
            return File(pdfBytes, "application/pdf", $"Factura_{factura.CodigoReservacion}_{factura.MonedaFacturacion}.pdf");
        });
    }
}

[ApiController]
[Route("api/[controller]")]
public class PagosController : ApiControllerBase
{
    private readonly IPagoServicio _servicio;

    public PagosController(IPagoServicio servicio)
    {
        _servicio = servicio;
    }

    [HttpGet("reservacion/{reservacionId:int}")]
    public async Task<IActionResult> ListarPorReservacion(int reservacionId)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.ListarPorReservacionAsync(reservacionId)));
    }

    [HttpPost]
    public async Task<IActionResult> Registrar(RegistrarPagoDto dto)
    {
        if (RequerirAdmin() is { } authError) return authError;
        return await EjecutarAsync(async () => Ok(await _servicio.RegistrarAsync(dto)));
    }
}
