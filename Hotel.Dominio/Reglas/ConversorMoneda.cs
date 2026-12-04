using Hotel.Dominio.Enums;

namespace Hotel.Dominio.Reglas;

public static class ConversorMoneda
{
    public const decimal TipoCambioUsdDefecto = 442.39m;
    private static readonly object _tcSync = new();
    private static decimal _tipoCambioUsdActual = TipoCambioUsdDefecto;

    public static decimal TipoCambioUsdActual
    {
        get
        {
            lock (_tcSync)
                return _tipoCambioUsdActual;
        }
    }

    public static void ActualizarTipoCambio(decimal nuevoTipoCambio)
    {
        if (nuevoTipoCambio <= 0m) return;
        lock (_tcSync)
            _tipoCambioUsdActual = Math.Round(nuevoTipoCambio, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal NormalizarTipoCambio(decimal tipoCambio)
        => tipoCambio > 0 ? tipoCambio : TipoCambioUsdActual;

    public static decimal ColonesADolares(decimal montoCrc, decimal tipoCambio = 0m)
        => Math.Round(montoCrc / NormalizarTipoCambio(tipoCambio), 2, MidpointRounding.AwayFromZero);

    public static decimal DolaresAColones(decimal montoUsd, decimal tipoCambio = 0m)
        => Math.Round(montoUsd * NormalizarTipoCambio(tipoCambio), 2, MidpointRounding.AwayFromZero);

    public static decimal ConvertirDesdeColones(decimal montoCrc, Moneda destino, decimal tipoCambio = 0m)
        => destino == Moneda.USD
            ? ColonesADolares(montoCrc, tipoCambio)
            : Math.Round(montoCrc, 2, MidpointRounding.AwayFromZero);

    public static decimal ConvertirAColones(decimal monto, Moneda origen, decimal tipoCambio = 0m)
        => origen == Moneda.USD
            ? DolaresAColones(monto, tipoCambio)
            : Math.Round(monto, 2, MidpointRounding.AwayFromZero);

    public static string Simbolo(Moneda moneda)
        => moneda == Moneda.USD ? "$" : "₡";

    public static string Formatear(decimal monto, Moneda moneda)
        => $"{Simbolo(moneda)}{monto:N2}";

    public static Moneda DetectarMonedaDesdeObservaciones(string? observaciones)
    {
        if (string.IsNullOrWhiteSpace(observaciones))
            return Moneda.CRC;

        return observaciones.Contains("Moneda: USD", StringComparison.OrdinalIgnoreCase)
               || observaciones.Contains("[USD]", StringComparison.OrdinalIgnoreCase)
            ? Moneda.USD
            : Moneda.CRC;
    }

    public static string AdjuntarEtiquetaMoneda(string? observaciones, Moneda moneda, decimal tipoCambio = 0m)
    {
        decimal tc = NormalizarTipoCambio(tipoCambio);
        string etiqueta = moneda == Moneda.USD
            ? $"Moneda: USD (TC ₡{tc:N2})"
            : "Moneda: CRC";

        string obs = (observaciones ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(obs))
            return etiqueta;

        if (obs.Contains("Moneda: USD", StringComparison.OrdinalIgnoreCase)
            || obs.Contains("Moneda: CRC", StringComparison.OrdinalIgnoreCase))
        {
            return obs.Length <= 500 ? obs : obs[..500];
        }

        string separador = " | ";
        string combinada = $"{obs}{separador}{etiqueta}";
        if (combinada.Length <= 500)
            return combinada;

        int maxObs = Math.Max(0, 500 - separador.Length - etiqueta.Length);
        return $"{obs[..maxObs].TrimEnd()}{separador}{etiqueta}";
    }
}
