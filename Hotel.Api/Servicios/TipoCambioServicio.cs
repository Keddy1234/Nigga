using System.Text.Json;
using Hotel.Dominio.DTOs;
using Hotel.Dominio.Excepciones;
using Hotel.Dominio.Reglas;

namespace Hotel.Api.Servicios;

public class TipoCambioServicio
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private string _fuente = "Referencia BCCR / CRC-USD";
    private DateTime _ultimaActualizacion = DateTime.Now;

    public async Task<TipoCambioDto> ObtenerAsync(bool actualizarEnLinea = false)
    {
        if (actualizarEnLinea)
        {
            await IntentarActualizarEnLineaAsync();
        }

        return new TipoCambioDto
        {
            MonedaBase = "CRC",
            MonedaExtranjera = "USD",
            TipoCambioUsd = ConversorMoneda.TipoCambioUsdActual,
            Fuente = _fuente,
            FechaConsulta = _ultimaActualizacion
        };
    }

    public TipoCambioDto ActualizarManual(decimal nuevaTasa)
    {
        if (nuevaTasa < 100m || nuevaTasa > 2000m)
            throw new ReglaNegocioException("El tipo de cambio USD/CRC debe estar entre ₡100.00 y ₡2,000.00.");

        ConversorMoneda.ActualizarTipoCambio(nuevaTasa);
        _fuente = "Actualizado manualmente por administración";
        _ultimaActualizacion = DateTime.Now;

        return new TipoCambioDto
        {
            MonedaBase = "CRC",
            MonedaExtranjera = "USD",
            TipoCambioUsd = ConversorMoneda.TipoCambioUsdActual,
            Fuente = _fuente,
            FechaConsulta = _ultimaActualizacion
        };
    }

    private async Task IntentarActualizarEnLineaAsync()
    {
        await _lock.WaitAsync();
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var resp = await http.GetAsync("https://open.er-api.com/v6/latest/USD");
            if (!resp.IsSuccessStatusCode) return;

            using var stream = await resp.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);
            if (doc.RootElement.TryGetProperty("rates", out var rates)
                && rates.TryGetProperty("CRC", out var crcProp)
                && crcProp.TryGetDecimal(out decimal tasa)
                && tasa >= 200m && tasa <= 1500m)
            {
                ConversorMoneda.ActualizarTipoCambio(tasa);
                _fuente = "Actualización en línea (open.er-api.com)";
                _ultimaActualizacion = DateTime.Now;
            }
        }
        catch
        {
            // Mantiene el tipo de cambio vigente si no hay conectividad externa
        }
        finally
        {
            _lock.Release();
        }
    }
}
