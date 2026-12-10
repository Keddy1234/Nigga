# Decisiones de Diseño — Sistema Hotelero Posada del Roble

Este documento resume las decisiones arquitectónicas, reglas de negocio y controles técnicos adoptados en el desarrollo del sistema conforme a la especificación académica.

---

## 1. Arquitectura Limpia e Inyección de Dependencias

- **Separación estricta en 5 capas:** `Hotel.Dominio` concentra el modelo y las reglas matemáticas puras sin depender de EF Core ni de infraestructura. `Hotel.LogicaNegocios` depende solo de interfaces (`IUnidadTrabajo`), mientras `Hotel.AccesoDatos` implementa la persistencia SQL Server mediante `HotelDbContext`.
- **Desacoplamiento total en UI:** `Hotel.WindowsForms` solo referencia `Hotel.Dominio` (para DTOs, enums y reglas locales de vista) y consume `Hotel.Api` mediante `ApiClient` (`HttpClient`). Su dirección base se lee de variables de entorno (`HOTEL_API_URL`) o `Hotel.WindowsForms/appsettings.json`.
- **Resiliencia en nube sin romper transacciones manuales:** En `Hotel.Api/Program.cs`, `UseSqlServer` configura `CommandTimeout(60)` y omite `EnableRetryOnFailure`, ya que `UnidadTrabajo` inicia transacciones explícitas con niveles de aislamiento (`BeginTransactionAsync(IsolationLevel)`), evitando conflictos con estrategias de reintento incompatibles.

---

## 2. Patrón Repositorio, Unidad de Trabajo y Transacciones ACID

- `IUnidadTrabajo` (`UnidadTrabajo`) agrupa los 8 repositorios bajo un mismo `HotelDbContext` para ejecutar `GuardarAsync()` o transacciones explícitas (`IniciarTransaccionAsync`, `ConfirmarAsync`, `RevertirAsync`).
- **Prevención de concurrencia y doble reserva (`IsolationLevel.Serializable`):** `ReservacionServicio.CrearAsync` y `ModificarAsync` ejecutan la consulta `ExisteTraslapeAsync` y el guardado dentro de una transacción `Serializable`. Una consulta previa en UI no garantiza exclusividad por sí sola.
- **Consistencia financiera (`IsolationLevel.RepeatableRead`):** `PagoServicio.RegistrarAsync` y `ReservacionServicio.CheckOutAsync` bloquean lecturas inconsistentes sobre pagos acumulados, consumos y saldo pendiente antes de confirmar la operación o liberar la habitación a `EnLimpieza`.
- **Atomicidad de comandas (`IsolationLevel.ReadCommitted`):** `PedidoServicio.CrearAsync` y `ModificarAsync` guardan `PedidosRestaurante` y sus `DetallePedidos` en una sola transacción tras verificar que la estadía esté `EnCurso` y cada platillo disponible.

---

## 3. Reglas de Negocio Centralizadas en `Hotel.Dominio`

### 3.1 Control de traslapes con intervalo semiabierto `[Entrada, Salida)`
- Implementado en el Value Object `RangoFechas` (`Entrada < salidaExistente && Salida > entradaExistente`) y replicado en EF Core en `HabitacionRepositorio.ListarDisponiblesAsync` y `ReservacionRepositorio.ExisteTraslapeAsync`.
- Permite que un huésped realice Check-Out el mismo día en que otro realiza Check-In sin generar falsos conflictos.

### 3.2 Fórmula financiera (`CalculadoraCosto`)
$$\text{Total} = \text{Round}(\text{Hospedaje} + \text{RecargoPersonasExtra} - \text{Descuento}, 2) \times (1 + 0.16)$$

- **Hospedaje base por día:** suma por cada noche de `TarifaBase × FactorTemporada(día)`, aplicando `+15%` los viernes/sábados (`RecargoFinDeSemana`) y `+25%` en temporada alta (`julio-agosto`, `15 dic - 6 ene` y `Semana Santa`).
- **Personas adicionales:** `PersonasIncluidas = 1`; cada huésped adicional suma `₡18,000.00` por noche (`RecargoPorPersonaExtraNoche`). En la capacidad máxima manda el cupo total (`CapacidadAdultos + CapacidadNinos`), permitiendo al huésped distribuir libremente adultos y niños dentro del máximo de la categoría (`Simple: 2`, `Doble Estándar: 4`, `Suite Ejecutiva: 4`, `Suite Presidencial: 6`, `Familiar: 8`).
- **Descuento y anticipo:** `5%` de descuento para clientes frecuentes (`>= 3` estadías `Completada`); anticipo mínimo del `30%` para confirmar una reserva `PendientePago`.
- **Room Service:** recargo del `10%` cuando `EsRoomService = true` (`CalculadoraCosto.CalcularTotalPedido`).

### 3.3 Conversión dual `CRC / USD` dinámica y facturación PDF sin dependencias
- `ConversorMoneda` utiliza `₡442.39 CRC = 1 USD` como tasa inicial (`TipoCambioUsdDefecto`) con actualización segura en memoria (`TipoCambioServicio`) vía consulta en línea opcional (`GET /api/reservaciones/tipo-cambio?actualizar=true`) o ajuste administrativo (`PUT /api/reservaciones/tipo-cambio`).
- `PagoServicio` contempla tolerancia de redondeo de hasta `1` centavo USD (`TipoCambioUsdActual * 0.01m`) para liquidar exactamente saldos pagados en dólares sin dejar residuos en colones.
- `GeneradorFacturaPdf` construye facturas PDF versión `1.4` directamente en memoria en `byte[]` sin librerías externas de terceros, manteniendo `Hotel.Dominio` libre de dependencias.

### 3.4 Cancelación dentro de 15 días
- `Reservacion.FechaCreacion` registra la creación de la reserva. `ReservacionServicio.CancelarAsync` permite cancelar únicamente en estado `PendientePago` o `Confirmada` y dentro de `DiasMaximoCancelacion = 15` días naturales desde `FechaCreacion`.

---

## 4. Seguridad en API y Portal Web

- **Autenticación diferenciada:**
  - Personal administrativo (`Hotel.WindowsForms`): cabecera `X-Hotel-Admin-Key` validada en tiempo constante (`CryptographicOperations.FixedTimeEquals`) en `SeguridadApiServicio`.
  - Huéspedes (Portal Web): token **HMAC-SHA256** (`X-Session-Token` enviado luego como `Authorization: Bearer ...`) emitido solo si el cliente ya tiene al menos una reservación al hacer login o tras registrarse, con revocación explícita al hacer `logout`.
- **Protección Anti-IDOR:** en `ClientesController`, `ReservacionesController` y endpoints de facturación, todo huésped autenticado solo puede crear, consultar, facturar o cancelar registros cuyo `ClienteId` coincida con su `SesionHuesped`.
- **Control de abuso, cabeceras y saneamiento:** rate limiting diferenciado (`10/min` en `auth`, `180/min` global para clientes), CSP estricto (`default-src 'self'`, `frame-ancestors 'none'`, `X-Content-Type-Options: nosniff`), Swagger deshabilitado en `Production` y bloqueo de caracteres `<`, `>` y de control en `ClienteServicio` y `ReservacionServicio`. Todas las consultas pasan por EF Core parametrizado contra inyección SQL.
