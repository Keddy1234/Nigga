# Manual Técnico — Sistema de Reservaciones y Gestión Hotelera

> Versión imprimible en Word: [Manual_Tecnico.docx](./Manual_Tecnico.docx)

---

## 1. Requisitos del Entorno

- **SDK / Runtime:** `.NET 9` (`net9.0` para Dominio, AccesoDatos, LogicaNegocios y API; `net9.0-windows` para Windows Forms).
- **Motor de Base de Datos:** Microsoft SQL Server (LocalDB `(localdb)\MSSQLLocalDB` en desarrollo local, y **SQL Server en nube `db87147`** en **MonsterASP.NET** para producción).
- **ORM y Paquetes:**
  - `Microsoft.EntityFrameworkCore.SqlServer` `9.0.9` y `Microsoft.EntityFrameworkCore.Design` `9.0.9` en `Hotel.AccesoDatos` / `Hotel.Api`.
  - `Swashbuckle.AspNetCore` `6.5.0` (habilitado en desarrollo y en producción mediante `Swagger:HabilitadoEnProduccion = true` con definiciones de seguridad `AdminKey` y `Bearer`).
  - `WinForms.DataVisualization` `1.10.2` y `Microsoft.AspNet.WebApi.Client` `6.0.0` en `Hotel.WindowsForms`.

---

## 2. Estructura de la Solución y Configuración Externa

| Proyecto | Responsabilidad |
| :--- | :--- |
| `Hotel.Dominio` | Entidades, Value Objects (`RangoFechas`), DTOs, enums, reglas (`CalculadoraCosto`, `ConversorMoneda`, `GeneradorFacturaPdf`), excepciones e interfaces. |
| `Hotel.AccesoDatos` | `HotelDbContext`, `UnidadTrabajo` y 8 repositorios EF Core + LINQ. |
| `Hotel.LogicaNegocios` | Implementación de servicios (`ClienteServicio`, `TipoHabitacionServicio`, `HabitacionServicio`, `ReservacionServicio`, `PagoServicio`, `PlatilloServicio`, `PedidoServicio`, `ReporteServicio`). |
| `Hotel.Api` | Controladores REST, middleware de seguridad y errores, `SeguridadApiServicio`, `TipoCambioServicio`, Swagger UI y portal web estático puro `.NET 9` (`wwwroot`). |
| `Hotel.WindowsForms` | Interfaz de escritorio administrativa (`FrmLoginAdmin` + 8 módulos); consume `Hotel.Api` mediante `ApiClient`. |

### Configuración fuera del código fuente
- **Base de datos y secretos API:** [Hotel.Api/appsettings.json](../Hotel.Api/appsettings.json) define `ConnectionStrings:HotelDb`, `Seguridad:AdminApiKey`, `Seguridad:ClaveToken`, `Seguridad:DuracionSesionMinutos`, `Swagger:HabilitadoEnProduccion` y `Cors:AllowedOrigins`. En producción (MonsterASP.NET) la cadena real de `db87147` se almacena exclusivamente en `appsettings.Production.json` en el servidor (nunca en el repositorio).
- **Resiliencia EF Core sin conflictos transaccionales:** `Hotel.Api/Program.cs` configura `UseSqlServer(..., sql => sql.CommandTimeout(60))` sin `EnableRetryOnFailure()`, permitiendo que `UnidadTrabajo` abra transacciones explícitas con niveles de aislamiento (`BeginTransactionAsync(IsolationLevel)`).
- **URL de API para Windows Forms:** [Hotel.WindowsForms/appsettings.json](../Hotel.WindowsForms/appsettings.json) apunta a `https://posadadelroble.runasp.net/` (`ApiBaseUrl`, `AdminApiKey`, `TimeoutSegundos: 30`), también configurables por `HOTEL_API_URL` y `HOTEL_ADMIN_KEY`. No contiene cadenas de conexión SQL.

---

## 3. Diferencia entre `IEnumerable` e `IQueryable`

*(Requerimiento académico de la especificación, pág. 10)*

| Característica | `IQueryable<T>` | `IEnumerable<T>` |
| :--- | :--- | :--- |
| **Espacio de nombres** | `System.Linq` (proveedores EF Core) | `System.Collections.Generic` / `System.Linq` |
| **Árbol de expresión vs delegado** | Almacena un árbol de expresión (`Expression<Func<...>>`) que EF Core traduce a **T-SQL**. | Usa delegados compilados (`Func<...>`) ejecutados en **memoria (.NET)**. |
| **Dónde ocurre el filtrado (`Where`, `OrderBy`, `GroupBy`)** | **En el servidor SQL Server**, devolviendo solo las filas o agregados solicitados. | **En la memoria RAM de la aplicación**, luego de traer todos los datos desde SQL. |
| **Uso óptimo** | Consultas dinámicas contra tablas grandes antes de materializar con `ToListAsync()`. | Transformaciones finales en memoria sobre colecciones ya filtradas y pequeñas. |

### Aplicación concreta en el proyecto
- En [HabitacionRepositorio.cs](../Hotel.AccesoDatos/Repositorios/HabitacionRepositorio.cs#L17-L29), `ListarConTipoAsync` construye dinámicamente `IQueryable<Habitacion>` encadenando `Where(...)` condicionales y `OrderBy(...)` para que SQL Server ejecute el filtro antes de llamar a `ToListAsync()`.
- En [ReservacionRepositorio.cs](../Hotel.AccesoDatos/Repositorios/ReservacionRepositorio.cs#L29-L89), `BuscarAsync` y `ResumenPorMesAsync` mantienen la consulta como `IQueryable` (incluyendo `GroupBy`, `Count`, `Sum` y `EF.Functions.DateDiffDay`) para delegar las agregaciones al motor de base de datos, evitando cargar toda la tabla `Reservaciones` en memoria.
- Por contraste, una vez traídos únicamente los registros que cruzan el período solicitado, [ReporteServicio.cs](../Hotel.LogicaNegocios/Servicios/ReporteServicio.cs#L18-L39) (`OcupacionPorPeriodoAsync`) usa `IEnumerable<DateTime>` (`rango.Dias().Select(...)`) en memoria para proyectar día por día el conteo sobre una lista pequeña.

---

## 4. Catálogo de Consultas LINQ Requeridas (PDF pág. 9)

| Consulta Requerida | Método y Ubicación Exacta | Operadores LINQ Utilizados |
| :--- | :--- | :--- |
| Filtrar habitaciones disponibles por rango de fechas y huéspedes | `HabitacionRepositorio.ListarDisponiblesAsync` | `.Where()`, `.Any()`, `.OrderBy()`, `.Select()`, `.ToListAsync()` |
| Buscar reservaciones por cliente, rango de fechas y estado | `ReservacionRepositorio.BuscarAsync` | `IQueryable`, `.Include()`, `.Where()`, `.OrderByDescending()` |
| Ordenar habitaciones por tarifa y capacidad | `HabitacionRepositorio.ListarOrdenadasPorTarifaYCapacidadAsync` | `.OrderBy()`, `.ThenByDescending()`, `.Include()` |
| Agrupar reservaciones por mes (resumen de ocupación) | `ReservacionRepositorio.ResumenPorMesAsync` | `.Where()`, `.GroupBy()`, `.Select()`, `.Count()`, `.Sum()`, `EF.Functions.DateDiffDay` |
| Calcular ingresos por período | `PagoRepositorio.IngresosPorPeriodoAsync` | `.Where()`, `.GroupBy()`, `.Select()`, `.Sum()` |
| Platillos más solicitados | `PlatilloRepositorio.MasSolicitadosAsync` | `.Where()`, `.GroupBy()`, `.Select()`, `.OrderByDescending()`, `.Take()` |
| Total de cada pedido y saldo pendiente | `PedidoRepositorio.TotalesPorReservacionAsync` y `PagoRepositorio.TotalPagadoAsync` / `PedidoRepositorio.TotalConsumosAsync` | `.Select()` + `.Sum()` en detalles, `.SumAsync()` agregado |

---

## 5. Referencia de Endpoints REST (`Hotel.Api`)

| Controlador / Ruta Base | Método y Ruta | Autorización | Descripción |
| :--- | :--- | :--- | :--- |
| Salud | `GET /api/health` | Pública | Verifica disponibilidad de API y conexión a SQL Server (`CanConnectAsync`) |
| `TiposHabitacionController` | `GET /api/tiposhabitacion` | Pública | Lista tipos, capacidades y tarifas base |
| `TiposHabitacionController` | `POST / PUT / DELETE /api/tiposhabitacion` | Admin (`X-Hotel-Admin-Key`) | CRUD de categorías de habitación |
| `HabitacionesController` | `GET /api/habitaciones/disponibles` | Pública | Disponibilidad filtrada por `entrada`, `salida`, `huespedes`, `tipoId` |
| `HabitacionesController` | `GET / POST / PUT / PATCH / DELETE /api/habitaciones` | Admin | Gestión física, ordenadas (`ordenadas`) y cambio de estado operativo |
| `ClientesController` | `POST /api/clientes/login` y `/logout` | Pública / Token (Rate limit `auth`) | Login por correo (requiere reserva previa) o revocación de token |
| `ClientesController` | `POST /api/clientes` | Pública (Rate limit `auth`) | Registro validado (emite `X-Session-Token` para primera reserva) |
| `ClientesController` | `GET / PUT /api/clientes` | Admin | Búsqueda y edición de huéspedes |
| `ReservacionesController` | `POST /api/reservaciones/cotizar` | Pública | Cotización con temporada, personas extra, descuento frecuente e IVA |
| `ReservacionesController` | `GET /api/reservaciones/tipo-cambio` | Pública | Tasa vigente (`?actualizar=true` consulta `open.er-api.com`) |
| `ReservacionesController` | `PUT /api/reservaciones/tipo-cambio` | Admin | Actualiza manualmente el tipo de cambio USD/CRC |
| `ReservacionesController` | `GET /api/reservaciones/mis-reservaciones` | Huésped (Bearer) | Lista solo las reservaciones del cliente autenticado |
| `ReservacionesController` | `POST /api/reservaciones` y `/{id}/cancelar` | Huésped (Anti-IDOR) o Admin | Crear reserva o cancelarla dentro de 15 días desde `FechaCreacion` |
| `ReservacionesController` | `GET /api/reservaciones/{id}/factura` y `/factura/pdf` | Huésped (Anti-IDOR) o Admin | Factura dual `CRC/USD` en JSON o PDF 1.4 descargable |
| `ReservacionesController` | `POST /{id}/checkin`, `/{id}/checkout`, `GET /{id}/cuenta`, `PUT /{id}` | Admin | Flujo de ingreso (hora Costa Rica `UTC-6`), liquidación y salida |
| `PagosController` | `GET /api/pagos/reservacion/{id}`, `POST /api/pagos` | Admin | Historial y registro de abonos en `CRC` o `USD` |
| `PlatillosController` | `GET /api/platillos`, `GET /api/platillos/categorias` | Pública | Catálogo y categorías gastronómicas |
| `PlatillosController` | `POST / PUT / DELETE /api/platillos` y `/categorias` | Admin | Administración del menú |
| `PedidosController` | `GET / POST / PUT / PATCH estado / POST cancelar /api/pedidos` | Admin | Órdenes Room Service (`+10%`) y mesa asociadas a estadía `EnCurso` |
| `ReportesController` | `GET /api/reportes/{ocupacion, ocupacion-mes, reservaciones, ingresos, pedidos, platillos-mas-solicitados}` | Admin | Los 6 reportes gerenciales de ocupación, finanzas y restaurante |

---

## 6. Despliegue en Nube y Ejecución Local

1. **Producción en vivo (MonsterASP.NET):**
   - Portal de huéspedes: `https://posadadelroble.runasp.net/`
   - Documentación interactiva Swagger: `https://posadadelroble.runasp.net/swagger`
   - Verificación de salud y BD (`db87147`): `https://posadadelroble.runasp.net/api/health`
2. **Base de datos local (desarrollo):** Ejecutar [script_hotel.sql](../script_hotel.sql) en SQL Server / SSMS, o iniciar `Hotel.Api` para que `EnsureCreated()` cree y siembre `HotelDb` automáticamente en `(localdb)\MSSQLLocalDB`.
3. **Compilar la solución:**
   ```powershell
   dotnet build Hotel.sln
   ```
4. **Ejecutar WinForms:** Abrir [Hotel.sln](../Hotel.sln) en Visual Studio, seleccionar `Hotel.WindowsForms` y presionar **F5** (acceso inicial con `administrador` / `admin123`, máx. 3 intentos).
