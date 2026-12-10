# Manual de Usuario — Posada del Roble

Guía práctica de operación tanto para el **personal del hotel** (`Hotel.WindowsForms`) como para los **huéspedes** (Portal Web).

---

## 1. Portal Web de Huéspedes (`https://hotelroble.vercel.app` o `http://localhost:5158`)

### 1.1 Acceso e inicio de sesión
- **Clientes nuevos:** Seleccione la pestaña **Crear Cuenta**, complete tipo y número de documento (`Cedula`, `Pasaporte` o `DNI`), nombre, apellidos, teléfono y correo electrónico válido, y presione **Crear Cuenta y Pasar a Reservar**.
- **Clientes con reservas previas:** En **Iniciar Sesión**, ingrese su correo electrónico. Por seguridad, solo pueden iniciar sesión los correos que ya tengan al menos una reservación registrada.

### 1.2 Cotizar y confirmar una reservación
1. Seleccione las fechas de **Check-In** y **Check-Out** y la **categoría de habitación** deseada (o haga clic en **Reservar esta categoría** desde la galería).
2. Elija la **moneda de reserva** (`Colones CRC` o `Dólares USD`) según la tasa vigente mostrada en pantalla (`1 USD = ₡442.39 CRC` o su valor actualizado).
3. Ajuste libremente la cantidad de **Adultos** y **Niños** dentro del máximo de la habitación; el resumen actualiza automáticamente las noches, tarifa base, recargo de **Personas adicionales** (a partir del segundo huésped) e IVA (`16%`).
4. Escoja la modalidad de pago (**Contado** o **Tasa Cero a 3, 6 o 12 meses**) y haga clic en **Confirmar Reservación**.
5. Al confirmar se abre de inmediato la **factura electrónica** de la reservación.

### 1.3 Consultar, convertir factura y cancelar
- En la tabla **Mis Reservaciones** puede presionar **Factura** para consultar el detalle en línea, alternar entre `CRC` y `USD`, imprimir o descargar en **`.pdf`** o **`.txt`**.
- Las reservaciones en estado `Pendiente de Pago` o `Confirmada` muestran el botón **Cancelar** durante un plazo máximo de **15 días** a partir de su fecha de creación.

---

## 2. Aplicación de Escritorio Administrativa (`Hotel.WindowsForms`)

### 2.1 `FrmPrincipal` — Tablero Principal
Muestra indicadores clave del día (ocupación, llegadas pendientes, salidas programadas, habitaciones por limpiar e ingresos) y el menú lateral para abrir cada módulo.

### 2.2 `FrmTipoHabitacion` — Tipos de Habitación
Permite crear, editar y consultar las 5 categorías (`Simple`, `Doble Estándar`, `Suite Ejecutiva`, `Suite Presidencial`, `Familiar`), definiendo capacidades y tarifa base por noche.

### 2.3 `FrmHabitaciones` — Mapa de Habitaciones
Panel visual con tarjetas de colores por estado operativo:
- **Verde:** `Disponible`
- **Azul:** `Reservada`
- **Rojo:** `Ocupada`
- **Amarillo:** `EnLimpieza`
- **Gris:** `EnMantenimiento` o `Bloqueada`

Permite registrar nuevas habitaciones, editar amenidades (`Jacuzzi`, `Vista al Mar`) y actualizar el estado operativo.

### 2.4 `FrmNuevaReservacion` — Asistente de Reservación
1. Busque al cliente por documento o cree uno nuevo.
2. Elija fechas en el calendario, categoría, habitación disponible, moneda (`CRC`/`USD`) y distribución de huéspedes.
3. Revise la cotización automática en tiempo real, seleccione modalidad de pago y confirme la reserva.

### 2.5 `FrmCheckInOut` — Recepción, Cobros y Facturación
- Busque reservas por documento del huésped o código (`RES-AAAA-NNNN`).
- **Registrar Ingreso (Check-In):** disponible para reservas `Confirmada` dentro de la política de llegada (día de entrada o un día después); pasa la habitación a `Ocupada`.
- **Registrar Pago:** acepta abonos parciales o totales en `CRC` o `USD` (`Efectivo`, `Tarjeta` o `Transferencia`); al alcanzar al menos el `30%`, confirma automáticamente reservas `PendientePago`.
- **Registrar Salida (Check-Out):** exige saldo `0.00`, completa la estadía y pasa la habitación a `EnLimpieza`.
- **Factura (.pdf / .txt):** genera el comprobante dual en colones o dólares listo para exportar.

### 2.6 `FrmPlatillos` — Menú Gastronómico
Administra categorías (`Desayuno`, `Almuerzo`, `Cena`, `Bebidas`, `Postres`) y platillos (precio, tiempo de preparación y disponibilidad).

### 2.7 `FrmRestauranteHuespedes` — Pedidos y Room Service
- Permite seleccionar una estadía activa en estado `EnCurso`, escoger uno o varios platillos con cantidades e instrucciones especiales y elegir entre **Mesa en Restaurante** o **Room Service** (`+10%` de recargo por servicio).
- Permite avanzar el estado del pedido (`Recibido -> EnCocina -> EnCamino -> Entregado`) o cancelarlo únicamente mientras esté en estado `Recibido`.

### 2.8 `FrmReportesOcupacion` — Reportes y Analítica
Ofrece 5 reportes gráficos y tabulares por rango de fechas (ocupación por período, reservaciones por fecha/estado, ingresos por hospedaje/pagos, pedidos de restaurante y platillos más solicitados), botón manual **`Actualizar Reportes`** con hora de última carga y exportación a **Excel (`.csv`)** y **PDF (`.pdf`)**.
