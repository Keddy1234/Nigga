# Diagrama de Arquitectura y Capas — Posada del Roble

> Versión imprimible en Word: [Diagrama_Arquitectura_y_Capas.docx](./Diagrama_Arquitectura_y_Capas.docx)

El sistema sigue **Arquitectura Limpia (Clean Architecture) en 5 proyectos**, donde las capas externas dependen únicamente hacia el interior y ninguna capa de presentación se conecta directamente a SQL Server.

---

## 1. Diagrama Visual de Arquitectura

![Arquitectura Limpia en 5 capas](./imagenes/diagrama_arquitectura_capas.png)

```mermaid
flowchart TD
    WF["5a. Hotel.WindowsForms (FrmLoginAdmin + 8 módulos)"]
    WEB["5b. Portal Web (Hotel.Api/wwwroot puro .NET 9)"]
    API["4. Hotel.Api (ASP.NET Core 9 Web API + Swagger + Seguridad)"]
    APP["2. Hotel.LogicaNegocios (Casos de Uso y Reglas Aplicadas)"]
    DAT["3. Hotel.AccesoDatos (HotelDbContext, 8 Repositorios, UnidadTrabajo)"]
    DOM["1. Hotel.Dominio (Entidades, Enums, DTOs, Interfaces, Reglas Puras)"]
    SQL["SQL Server (db87147 MonsterASP.NET / HotelDb local)"]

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
2. **`Hotel.LogicaNegocios`**: depende únicamente de `Hotel.Dominio`. Implementa los casos de uso (`ClienteServicio`, `TipoHabitacionServicio`, `HabitacionServicio`, `ReservacionServicio`, `PagoServicio`, `PlatilloServicio`, `PedidoServicio`, `ReporteServicio`).
3. **`Hotel.AccesoDatos`**: depende únicamente de `Hotel.Dominio`. Implementa `HotelDbContext`, los 8 repositorios EF Core + LINQ y `UnidadTrabajo` con transacciones ACID.
4. **`Hotel.Api`**: punto de composición (DI) hospedado en **MonsterASP.NET** (`https://posadadelroble.runasp.net/`). Conecta `Hotel.LogicaNegocios` con `Hotel.AccesoDatos`, aplica seguridad (`SeguridadApiServicio`, rate limiting, cabeceras CSP/HSTS, CORS y mapeo uniforme de excepciones a códigos HTTP `400/404/409`), expone Swagger (`/swagger`) y sirve el portal cliente puro `.NET 9`.
5. **Presentación (`Hotel.WindowsForms` y Portal Web)**: solo consumen la API vía HTTP mediante `ApiClient` (`HttpClient`) y `fetch`. Nunca referencian `Hotel.AccesoDatos` ni cadenas de conexión SQL. *(La copia estática de Vercel se mantiene desconectada de la API).*

---

## 2. Flujo Transaccional: Creación y Confirmación de Reservación

```mermaid
sequenceDiagram
    participant U as Huésped / Recepción
    participant API as ReservacionesController
    participant SRV as ReservacionServicio
    participant UOW as UnidadTrabajo (EF Core)
    participant DB as SQL Server (db87147 / HotelDb)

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
