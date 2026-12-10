# Diagrama de Arquitectura y Capas — Posada del Roble

El sistema sigue **Arquitectura Limpia (Clean Architecture) en 5 proyectos**, donde las capas externas dependen únicamente hacia el interior y ninguna capa de presentación se conecta directamente a SQL Server.

---

## 1. Arquitectura en 5 Capas y Clientes

```mermaid
flowchart TD
    WF["5a. Hotel.WindowsForms (Escritorio Personal)"]
    WEB["5b. Portal Web (Hotel.Api/wwwroot y Vercel)"]
    API["4. Hotel.Api (ASP.NET Core 9 Web API REST)"]
    APP["2. Hotel.LogicaNegocios (Casos de Uso y Reglas Aplicadas)"]
    DAT["3. Hotel.AccesoDatos (HotelDbContext, Repositorios, UnidadTrabajo)"]
    DOM["1. Hotel.Dominio (Entidades, Enums, DTOs, Interfaces, Reglas Puras)"]
    SQL["SQL Server / LocalDB (HotelDb)"]

    WF -->|"HTTP / REST + X-Hotel-Admin-Key"| API
    WEB -->|"HTTP / REST + Bearer HMAC-SHA256"| API
    API -->|"Inyecta I*Servicio"| APP
    API -->|"Referencia DTOs y Reglas"| DOM
    APP -->|"Usa IUnidadTrabajo"| DOM
    DAT -->|"Implementa IRepositorios e IUnidadTrabajo"| DOM
    DAT -->|"EF Core 9 (Consultas Parametrizadas)"| SQL
```

### Regla de inversión de dependencias

1. **`Hotel.Dominio`**: cero referencias a proyectos externos o NuGet; define entidades, `RangoFechas`, `CalculadoraCosto`, `ConversorMoneda`, `GeneradorFacturaPdf`, excepciones de dominio e interfaces (`IRepositorio<T>`, `IUnidadTrabajo`, `I*Servicio`).
2. **`Hotel.LogicaNegocios`**: depende únicamente de `Hotel.Dominio`. Implementa los casos de uso (`ClienteServicio`, `HabitacionServicio`, `ReservacionServicio`, `PagoServicio`, `PlatilloServicio`, `PedidoServicio`, `ReporteServicio`).
3. **`Hotel.AccesoDatos`**: depende únicamente de `Hotel.Dominio`. Implementa `HotelDbContext`, los repositorios EF Core + LINQ y `UnidadTrabajo` con transacciones ACID.
4. **`Hotel.Api`**: punto de composición (DI). Conecta `Hotel.LogicaNegocios` con `Hotel.AccesoDatos`, aplica seguridad (`SeguridadApiServicio`, rate limiting, cabeceras CSP/HSTS, CORS y mapeo uniforme de excepciones a códigos HTTP `400/404/409`) y publica los endpoints REST + `/api/health`.
5. **Presentación (`Hotel.WindowsForms` y Portal Web)**: solo consumen la API vía HTTP mediante `ApiClient` (`HttpClient`) y `fetch`. Nunca referencian `Hotel.AccesoDatos` ni cadenas de conexión SQL.

---

## 2. Flujo Transaccional: Creación y Confirmación de Reservación

```mermaid
sequenceDiagram
    participant U as Huésped / Recepción
    participant API as ReservacionesController
    participant SRV as ReservacionServicio
    participant UOW as UnidadTrabajo (EF Core)
    participant DB as SQL Server (HotelDb)

    U->>API: POST /api/reservaciones (Token Bearer o AdminKey)
    API->>API: Verifica autenticación y Anti-IDOR (ClienteId == sesion)
    API->>SRV: CrearAsync(dto)
    SRV->>UOW: IniciarTransaccionAsync(IsolationLevel.Serializable)
    UOW->>DB: BEGIN TRANSACTION (SERIALIZABLE)
    SRV->>DB: ObtenerConTipoAsync(HabitacionId)
    SRV->>SRV: ValidarHabitacionReservable y ValidarCapacidad
    SRV->>DB: ExisteTraslapeAsync(habId, Entrada, Salida)
    alt Existe traslape en [FechaInicio, FechaFin)
        SRV->>UOW: RevertirAsync()
        UOW->>DB: ROLLBACK
        API-->>U: HTTP 409 Conflict
    else Habitación libre y cupo válido
        SRV->>SRV: CalculadoraCosto.Calcular(...)
        SRV->>DB: INSERT Reservaciones (FechaCreacion = Now)
        SRV->>UOW: ConfirmarAsync()
        UOW->>DB: COMMIT
        API-->>U: HTTP 201 Created + Reservacion
    end
```
