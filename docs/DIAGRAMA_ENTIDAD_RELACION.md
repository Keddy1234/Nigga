# Diagrama Entidad-Relación y Diccionario de Datos — Posada del Roble

> Versión imprimible en Word: [Diagrama_Entidad_Relacion.docx](./Diagrama_Entidad_Relacion.docx)

Modelo relacional normalizado en **SQL Server** (`HotelDb` local / `db87147` en la nube MonsterASP.NET), configurado mediante Fluent API en `HotelDbContext` y replicado en los scripts `script_hotel.sql` (local) y `docs/script_hotel_nube.sql` (nube).

---

## 1. Diagrama Entidad-Relación (ER)

![Modelo Entidad-Relación SQL Server](./imagenes/diagrama_entidad_relacion.png)

```mermaid
erDiagram
    Clientes {
        INT Id PK
        NVARCHAR_20 TipoDocumento "DNI | Pasaporte | Cedula"
        NVARCHAR_20 NumeroDocumento UK
        NVARCHAR_100 Nombres
        NVARCHAR_100 Apellidos
        NVARCHAR_150 Email
        NVARCHAR_20 Telefono
        DATETIME2 FechaRegistro
    }

    TiposHabitacion {
        INT Id PK
        NVARCHAR_60 Nombre
        NVARCHAR_300 Descripcion
        INT CapacidadAdultos
        INT CapacidadNinos
        DECIMAL_18_2 PrecioBasePorNoche "CHECK > 0"
    }

    Habitaciones {
        INT Id PK
        NVARCHAR_10 Numero UK
        INT Piso
        INT TipoHabitacionId FK
        NVARCHAR_20 EstadoOperativo
        BIT TieneJacuzzi
        BIT TieneVistaMar
    }

    Reservaciones {
        INT Id PK
        NVARCHAR_20 Codigo UK
        INT ClienteId FK
        INT HabitacionId FK
        DATETIME2 FechaInicio
        DATETIME2 FechaFin "CHECK FechaFin > FechaInicio"
        NVARCHAR_20 Estado
        DECIMAL_18_2 CostoTotal
        INT CantidadHuespedes
        NVARCHAR_500 Observaciones
        DATETIME2 FechaCheckIn
        DATETIME2 FechaCheckOut
        DATETIME2 FechaCreacion
    }

    Pagos {
        INT Id PK
        INT ReservacionId FK
        DECIMAL_18_2 Monto "CHECK > 0"
        NVARCHAR_20 MetodoPago
        DATETIME2 FechaPago
        NVARCHAR_60 ReferenciaTransaccion
    }

    CategoriasPlatillo {
        INT Id PK
        NVARCHAR_50 Nombre
        NVARCHAR_200 Descripcion
        BIT Activo
    }

    Platillos {
        INT Id PK
        INT CategoriaId FK
        NVARCHAR_100 Nombre
        NVARCHAR_300 Descripcion
        DECIMAL_18_2 Precio "CHECK >= 0"
        INT TiempoPreparacionMinutos
        BIT Disponible
    }

    PedidosRestaurante {
        INT Id PK
        INT ReservacionId FK
        DATETIME2 FechaPedido
        DATETIME2 FechaHoraDeseada
        NVARCHAR_20 EstadoPedido
        DECIMAL_18_2 Total
        BIT EsRoomService
        NVARCHAR_300 Instrucciones
    }

    DetallePedidos {
        INT Id PK
        INT PedidoId FK
        INT PlatilloId FK
        INT Cantidad "CHECK > 0"
        DECIMAL_18_2 PrecioUnitario
        DECIMAL_18_2 Subtotal
    }

    Clientes ||--o{ Reservaciones : "realiza"
    TiposHabitacion ||--o{ Habitaciones : "clasifica"
    Habitaciones ||--o{ Reservaciones : "asigna"
    Reservaciones ||--o{ Pagos : "registra"
    Reservaciones ||--o{ PedidosRestaurante : "consume"
    CategoriasPlatillo ||--o{ Platillos : "agrupa"
    PedidosRestaurante ||--|{ DetallePedidos : "contiene"
    Platillos ||--o{ DetallePedidos : "figura en"
```

---

## 2. Diccionario de Datos, Restricciones e Índices

### 2.1 `Clientes`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `TipoDocumento` | `NVARCHAR(20)` | NO | Enum persistido como texto: `DNI`, `Pasaporte`, `Cedula` |
| `NumeroDocumento` | `NVARCHAR(20)` | NO | `UNIQUE` (`UQ_Clientes_NumeroDocumento`) |
| `Nombres` | `NVARCHAR(100)` | NO | Nombres del huésped |
| `Apellidos` | `NVARCHAR(100)` | NO | Apellidos del huésped |
| `Email` | `NVARCHAR(150)` | SÍ | Validado en negocio para login del portal web |
| `Telefono` | `NVARCHAR(20)` | SÍ | Teléfono de contacto |
| `FechaRegistro` | `DATETIME2` | NO | Fecha de creación del registro (`SYSDATETIME()`) |

### 2.2 `TiposHabitacion`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `Nombre` | `NVARCHAR(60)` | NO | `Simple`, `Doble Estándar`, `Suite Ejecutiva`, `Suite Presidencial`, `Familiar` |
| `Descripcion` | `NVARCHAR(300)` | SÍ | Descripción de amenidades base |
| `CapacidadAdultos` | `INT` | NO | Referencia de adultos (`>= 1` en script SQL) |
| `CapacidadNinos` | `INT` | NO | Referencia de niños (`>= 0` en script SQL); la suma define `CapacidadTotal` (ignorado en BD) |
| `PrecioBasePorNoche` | `DECIMAL(18,2)` | NO | `CHECK (PrecioBasePorNoche > 0)` (`CK_TiposHabitacion_Precio`) |

### 2.3 `Habitaciones`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `Numero` | `NVARCHAR(10)` | NO | `UNIQUE` (`UQ_Habitaciones_Numero`) |
| `Piso` | `INT` | NO | Nivel del edificio |
| `TipoHabitacionId` | `INT` | NO | `FK` → `TiposHabitacion(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `EstadoOperativo` | `NVARCHAR(20)` | NO | Enum texto: `Disponible`, `Reservada`, `Ocupada`, `EnLimpieza`, `EnMantenimiento`, `Bloqueada` |
| `TieneJacuzzi` | `BIT` | NO | Indicador de jacuzzi |
| `TieneVistaMar` | `BIT` | NO | Indicador de vista al mar |

### 2.4 `Reservaciones`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `Codigo` | `NVARCHAR(20)` | NO | `UNIQUE`, formato `RES-AAAA-NNNN` |
| `ClienteId` | `INT` | NO | `FK` → `Clientes(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `HabitacionId` | `INT` | NO | `FK` → `Habitaciones(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `FechaInicio` | `DATETIME2` | NO | Fecha de Check-In |
| `FechaFin` | `DATETIME2` | NO | Fecha de Check-Out; `CHECK (FechaFin > FechaInicio)` (`CK_Reservaciones_Fechas`) |
| `Estado` | `NVARCHAR(20)` | NO | Enum texto: `PendientePago`, `Confirmada`, `EnCurso`, `Completada`, `Cancelada` |
| `CostoTotal` | `DECIMAL(18,2)` | NO | Total proyectado en colones (CRC) |
| `CantidadHuespedes` | `INT` | NO | Total de personas (`CK_Reservaciones_Huespedes`: `>= 1` en script SQL) |
| `Observaciones` | `NVARCHAR(500)` | SÍ | Notas y etiqueta `Moneda: USD (TC ...)` o `Moneda: CRC` |
| `FechaCheckIn` | `DATETIME2` | SÍ | Marca real de ingreso |
| `FechaCheckOut` | `DATETIME2` | SÍ | Marca real de salida |
| `FechaCreacion` | `DATETIME2` | NO | Fecha de creación; controla el plazo máximo de cancelación de 15 días |

- **Índice compuesto:** `IX_Reservaciones_Habitacion_Fechas` sobre `(HabitacionId, FechaInicio, FechaFin)` para acelerar consultas de disponibilidad y traslapes `[FechaInicio, FechaFin)`.

### 2.5 `Pagos`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `ReservacionId` | `INT` | NO | `FK` → `Reservaciones(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `Monto` | `DECIMAL(18,2)` | NO | Monto en colones (CRC); `CHECK (Monto > 0)` (`CK_Pagos_Monto`) |
| `MetodoPago` | `NVARCHAR(20)` | NO | Enum texto: `Efectivo`, `Tarjeta`, `Transferencia` |
| `FechaPago` | `DATETIME2` | NO | Fecha y hora de registro |
| `ReferenciaTransaccion` | `NVARCHAR(60)` | SÍ | Comprobante o referencia bancaria / USD |

### 2.6 `CategoriasPlatillo`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `Nombre` | `NVARCHAR(50)` | NO | Nombre de categoría gastronómica |
| `Descripcion` | `NVARCHAR(200)` | SÍ | Descripción de la categoría |
| `Activo` | `BIT` | NO | Habilita o desactiva el uso de la categoría |

### 2.7 `Platillos`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `CategoriaId` | `INT` | NO | `FK` → `CategoriasPlatillo(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `Nombre` | `NVARCHAR(100)` | NO | Nombre del platillo o bebida |
| `Descripcion` | `NVARCHAR(300)` | SÍ | Detalle culinario |
| `Precio` | `DECIMAL(18,2)` | NO | `CHECK (Precio >= 0)` (`CK_Platillos_Precio`, permite bebidas gratuitas a `0.00`) |
| `TiempoPreparacionMinutos` | `INT` | NO | Tiempo estimado en cocina |
| `Disponible` | `BIT` | NO | Disponibilidad activa en menú |

### 2.8 `PedidosRestaurante`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `ReservacionId` | `INT` | NO | `FK` → `Reservaciones(Id)` (la estadía debe estar `EnCurso`), `ON DELETE RESTRICT / NO ACTION` |
| `FechaPedido` | `DATETIME2` | NO | Fecha/hora de creación del pedido |
| `FechaHoraDeseada` | `DATETIME2` | SÍ | Hora solicitada por el huésped |
| `EstadoPedido` | `NVARCHAR(20)` | NO | Enum texto: `Recibido`, `EnCocina`, `EnCamino`, `Entregado`, `Cancelado` |
| `Total` | `DECIMAL(18,2)` | NO | Suma de subtotales + `10%` si `EsRoomService = 1` |
| `EsRoomService` | `BIT` | NO | `1` = servicio a la habitación (`+10%`), `0` = mesa en restaurante |
| `Instrucciones` | `NVARCHAR(300)` | SÍ | Comentarios especiales |

### 2.9 `DetallePedidos`

| Columna | Tipo SQL Server | Nulable | Restricción / Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT IDENTITY(1,1)` | NO | `PRIMARY KEY` |
| `PedidoId` | `INT` | NO | `FK` → `PedidosRestaurante(Id)`, `ON DELETE CASCADE` |
| `PlatilloId` | `INT` | NO | `FK` → `Platillos(Id)`, `ON DELETE RESTRICT / NO ACTION` |
| `Cantidad` | `INT` | NO | `CHECK (Cantidad > 0)` (`CK_DetallePedidos_Cantidad`) |
| `PrecioUnitario` | `DECIMAL(18,2)` | NO | Precio unitario al momento del pedido |
| `Subtotal` | `DECIMAL(18,2)` | NO | `PrecioUnitario * Cantidad` |
