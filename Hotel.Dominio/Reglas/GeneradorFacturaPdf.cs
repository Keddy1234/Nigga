using System.Globalization;
using System.Text;
using Hotel.Dominio.DTOs;
using Hotel.Dominio.Enums;

namespace Hotel.Dominio.Reglas;

/// <summary>
/// Genera documentos PDF 1.4 autocontenidos para facturas de estadía sin dependencias externas.
/// </summary>
public static class GeneradorFacturaPdf
{
    private static readonly CultureInfo CulturaNum = CultureInfo.InvariantCulture;

    public static byte[] Generar(FacturaDto factura)
    {
        ArgumentNullException.ThrowIfNull(factura);

        var content = new StringBuilder();

        // Marco exterior
        content.AppendLine("0.847 0.796 0.722 RG 0.9 w");
        content.AppendLine("36 36 540 720 re S");

        // Encabezado nogal oscuro y acento latón
        content.AppendLine("0.165 0.114 0.078 rg");
        content.AppendLine("36 676 540 80 re f");
        content.AppendLine("0.725 0.553 0.231 rg");
        content.AppendLine("36 673 540 3 re f");

        DrawText(content, "F2", 18, 52, 722, 0.98f, 0.96f, 0.92f, "POSADA DEL ROBLE - FACTURA");
        DrawText(content, "F1", 10, 52, 700, 0.886f, 0.761f, 0.471f, "Hotel Boutique · Costa Rica | Facturación Dual CRC / USD");
        DrawText(content, "F2", 10, 412, 722, 0.98f, 0.96f, 0.92f, $"No. {factura.NumeroFactura}");
        DrawText(content, "F1", 9, 412, 704, 0.85f, 0.78f, 0.68f, $"Emisión: {factura.FechaEmision:dd/MM/yyyy HH:mm}");
        DrawText(content, "F1", 9, 412, 690, 0.85f, 0.78f, 0.68f, $"Moneda Factura: {factura.MonedaFacturacion}");

        // Bloque de metadatos de reservación y huésped
        content.AppendLine("0.980 0.969 0.949 rg");
        content.AppendLine("48 544 516 114 re f");
        content.AppendLine("0.875 0.831 0.761 RG 0.7 w");
        content.AppendLine("48 544 516 114 re S");

        DrawMeta(content, 58, 638, "Reservación:", factura.CodigoReservacion);
        DrawMeta(content, 58, 619, "Huésped:", Truncar(factura.ClienteNombre, 34));
        DrawMeta(content, 58, 600, "Documento:", factura.ClienteDocumento);
        DrawMeta(content, 58, 581, "Habitación:", Truncar(factura.Habitacion, 38));
        DrawMeta(content, 58, 562, "Estadía:", $"{factura.FechaInicio:dd/MM/yyyy} al {factura.FechaFin:dd/MM/yyyy} ({factura.CantidadHuespedes} hués.)");

        DrawMeta(content, 326, 638, "Estado:", factura.Estado);
        DrawMeta(content, 326, 619, "Moneda Reserva:", factura.MonedaReserva.ToString());
        DrawMeta(content, 326, 600, "Tipo Cambio USD:", $"CRC {Fmt(factura.TipoCambioUsd)}");
        DrawMeta(content, 326, 581, "Conversión:", factura.ConversionAplicada ? "Aplicada CRC <-> USD" : "Moneda base CRC");
        DrawMeta(content, 326, 562, "Notas / Plan:", Truncar(factura.Observaciones ?? "Estándar", 28));

        // Tabla comparativa CRC y USD
        const float tblX = 48f;
        const float tblW = 516f;
        float rowY = 498f;
        const float rowH = 24f;

        content.AppendLine("0.165 0.114 0.078 rg");
        content.AppendLine($"{tblX:0.##} {rowY:0.##} {tblW:0.##} {rowH:0.##} re f");
        DrawText(content, "F2", 10, 58, rowY + 8, 0.98f, 0.96f, 0.92f, "Concepto Facturado");
        DrawText(content, "F2", 10, 322, rowY + 8, 0.98f, 0.96f, 0.92f, "Colones (CRC)");
        DrawText(content, "F2", 10, 456, rowY + 8, 0.98f, 0.96f, 0.92f, "Dólares (USD)");

        string subLabel = factura.CantidadHabitaciones > 1
            ? $"Subtotal Hospedaje ({factura.CantidadHabitaciones} habs.)"
            : "Subtotal Hospedaje";

        var filas = new (string Concepto, decimal Crc, decimal Usd, bool Destacar)[]
        {
            (subLabel, factura.SubtotalHospedajeCrc, factura.SubtotalHospedajeUsd, false),
            ("IVA (16%)", factura.IvaHospedajeCrc, factura.IvaHospedajeUsd, false),
            ("Total Hospedaje", factura.HospedajeCrc, factura.HospedajeUsd, true),
            ("Consumos Restaurante / Room Service", factura.ConsumosCrc, factura.ConsumosUsd, false),
            ("TOTAL GENERAL", factura.TotalGeneralCrc, factura.TotalGeneralUsd, true),
            ("Total Pagado", factura.PagadoCrc, factura.PagadoUsd, false),
            ("Saldo Pendiente", factura.SaldoCrc, factura.SaldoUsd, true)
        };

        for (int i = 0; i < filas.Length; i++)
        {
            rowY -= rowH;
            var f = filas[i];
            if (f.Destacar)
                content.AppendLine("0.965 0.941 0.894 rg");
            else if (i % 2 == 1)
                content.AppendLine("0.988 0.980 0.965 rg");
            else
                content.AppendLine("1 1 1 rg");

            content.AppendLine($"{tblX:0.##} {rowY:0.##} {tblW:0.##} {rowH:0.##} re f");
            content.AppendLine("0.875 0.831 0.761 RG 0.5 w");
            content.AppendLine($"{tblX:0.##} {rowY:0.##} {tblW:0.##} {rowH:0.##} re S");

            string font = f.Destacar ? "F2" : "F1";
            DrawText(content, font, 10, 58, rowY + 8, 0.17f, 0.12f, 0.08f, f.Concepto);
            DrawText(content, font, 10, 322, rowY + 8, 0.17f, 0.12f, 0.08f, $"CRC {Fmt(f.Crc)}");
            DrawText(content, font, 10, 456, rowY + 8, 0.17f, 0.12f, 0.08f, $"${Fmt(f.Usd)} USD");
        }

        // Caja destacada del total en la moneda de facturación
        content.AppendLine("0.965 0.941 0.894 rg");
        content.AppendLine("48 220 516 82 re f");
        content.AppendLine("0.725 0.553 0.231 RG 1.2 w");
        content.AppendLine("48 220 516 82 re S");

        string etiquetaMoneda = factura.MonedaFacturacion == Moneda.USD ? "Dólares (USD)" : "Colones (CRC)";
        string totalFacturadoStr = factura.MonedaFacturacion == Moneda.USD
            ? $"${Fmt(factura.TotalFacturado)} USD"
            : $"CRC {Fmt(factura.TotalFacturado)}";
        string saldoFacturadoStr = factura.MonedaFacturacion == Moneda.USD
            ? $"${Fmt(factura.SaldoFacturado)} USD"
            : $"CRC {Fmt(factura.SaldoFacturado)}";

        DrawText(content, "F2", 11, 60, 280, 0.43f, 0.28f, 0.16f, $"RESUMEN EN MONEDA FACTURADA: {etiquetaMoneda.ToUpperInvariant()}");
        DrawText(content, "F2", 16, 60, 256, 0.165f, 0.290f, 0.196f, $"TOTAL FACTURADO: {totalFacturadoStr}");
        DrawText(content, "F1", 10, 60, 234, 0.28f, 0.22f, 0.17f,
            $"Saldo pendiente: {saldoFacturadoStr}   |   Equivalente: CRC {Fmt(factura.TotalGeneralCrc)} / ${Fmt(factura.TotalGeneralUsd)} USD");

        // Pie de página
        content.AppendLine("0.847 0.796 0.722 RG 0.6 w");
        content.AppendLine("48 84 m 564 84 l S");
        DrawText(content, "F1", 9, 48, 64, 0.45f, 0.40f, 0.35f,
            "Posada del Roble — Hotel Boutique, Costa Rica | Tel. +506 2645-8000 · reservas@posadadelroble.cr");
        DrawText(content, "F1", 8.5f, 48, 50, 0.52f, 0.47f, 0.42f,
            "Comprobante generado electrónicamente con conversión automática al tipo de cambio vigente.");

        return ConstruirDocumentoPdf(content.ToString());
    }

    private static string Fmt(decimal monto) => monto.ToString("#,##0.00", CulturaNum);

    private static string Truncar(string? texto, int max)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "-";
        string limpio = texto.Trim().Replace("\r", " ").Replace("\n", " ");
        return limpio.Length <= max ? limpio : limpio[..(max - 3)] + "...";
    }

    private static void DrawMeta(StringBuilder sb, float x, float y, string label, string value)
    {
        DrawText(sb, "F2", 9.5f, x, y, 0.36f, 0.26f, 0.18f, label);
        DrawText(sb, "F1", 9.5f, x + 92, y, 0.14f, 0.11f, 0.08f, value);
    }

    private static void DrawText(StringBuilder sb, string font, float size, float x, float y, float r, float g, float b, string text)
    {
        sb.AppendLine($"BT /{font} {size.ToString("0.##", CulturaNum)} Tf {r.ToString("0.###", CulturaNum)} {g.ToString("0.###", CulturaNum)} {b.ToString("0.###", CulturaNum)} rg {x.ToString("0.##", CulturaNum)} {y.ToString("0.##", CulturaNum)} Td ({EscaparPdfWinAnsi(text)}) Tj ET");
    }

    private static string EscaparPdfWinAnsi(string texto)
    {
        if (string.IsNullOrEmpty(texto)) return string.Empty;
        string normalizado = texto
            .Replace("₡", "CRC ")
            .Replace("↔", " <-> ")
            .Replace("•", "*");

        var sb = new StringBuilder(normalizado.Length * 2);
        foreach (char ch in normalizado)
        {
            if (ch == '\\') { sb.Append("\\\\"); continue; }
            if (ch == '(') { sb.Append("\\("); continue; }
            if (ch == ')') { sb.Append("\\)"); continue; }
            if (ch >= 0x20 && ch <= 0x7E)
            {
                sb.Append(ch);
                continue;
            }

            byte b = MapearWinAnsi(ch);
            sb.Append('\\');
            sb.Append(Convert.ToString(b, 8).PadLeft(3, '0'));
        }
        return sb.ToString();
    }

    private static byte MapearWinAnsi(char ch) => ch switch
    {
        >= '\u00A0' and <= '\u00FF' => (byte)ch,
        '\u20AC' => 0x80,
        '\u2018' => 0x91,
        '\u2019' => 0x92,
        '\u201C' => 0x93,
        '\u201D' => 0x94,
        '\u2013' => 0x96,
        '\u2014' => 0x97,
        _ => (byte)'?'
    };

    private static byte[] ConstruirDocumentoPdf(string streamAscii)
    {
        byte[] streamBytes = Encoding.ASCII.GetBytes(streamAscii);
        var objects = new string[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n",
            "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R /F2 5 0 R >> >> /Contents 6 0 R >>\nendobj\n",
            "4 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>\nendobj\n",
            "5 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>\nendobj\n"
        };

        using var ms = new MemoryStream();
        void WriteAscii(string s)
        {
            byte[] b = Encoding.ASCII.GetBytes(s);
            ms.Write(b, 0, b.Length);
        }

        WriteAscii("%PDF-1.4\n");
        var offsets = new List<long> { 0 };

        foreach (var obj in objects)
        {
            offsets.Add(ms.Position);
            WriteAscii(obj);
        }

        offsets.Add(ms.Position);
        WriteAscii($"6 0 obj\n<< /Length {streamBytes.Length} >>\nstream\n");
        ms.Write(streamBytes, 0, streamBytes.Length);
        WriteAscii("endstream\nendobj\n");

        long xrefPos = ms.Position;
        WriteAscii($"xref\n0 {offsets.Count}\n");
        WriteAscii("0000000000 65535 f \n");
        for (int i = 1; i < offsets.Count; i++)
            WriteAscii($"{offsets[i]:D10} 00000 n \n");

        WriteAscii($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        return ms.ToArray();
    }
}
