# Manual de Usuario — Posada del Roble

> Versión imprimible en Word: [Manual_de_Usuario.docx](./Manual_de_Usuario.docx)

Guía práctica de operación para el **personal del hotel** (`Hotel.WindowsForms`), los **huéspedes** (Portal Web `.NET 9`) y pruebas mediante **Swagger**.

---

## 1. Portal Web de Huéspedes (`https://posadadelroble.runasp.net/`)

> La copia estática en Vercel se mantiene aparte y desconectada de la API en producción; el portal oficial conectado en tiempo real a SQL Server vive directamente en `https://posadadelroble.runasp.net/`.

### 1.1 Acceso e inicio de sesión
- **Clientes nuevos:** Seleccione la pestaña **Crear Cuenta**, complete tipo y número de documento (`Cedula`, `Pasaporte` o `DNI`), nombre, apellidos, teléfono y correo electrónico válido, y presione **Crear Cuenta y Pasar a Reservar**.
- **Clientes con reservas previas:** En **Iniciar Sesión**, ingrese su correo electrónico. Por seguridad, solo pueden iniciar sesión los correos que ya tengan al menos una reservación registrada.
- **Límite de seguridad e inactividad:** Tras **3 intentos fallidos consecutivos** (`MAX_INTENTOS_FALLIDOS = 3`) se bloquea temporalmente el acceso, y la sesión se cierra automáticamente tras **15 minutos** de inactividad.

### 1.2 Cotizar y confirmar una reservación
1. Seleccione las fechas de **Check-In** y **Check-Out** y la **categoría de habitación** deseada (o haga clic en **Reservar esta categoría** desde la galería).
2. Elija la **moneda de reserva** (`Colones CRC` o `Dólares USD`) según la tasa vigente mostrada en pantalla (`1 USD = ₡442.39 CRC` o su valor actualizado).
3. Ajuste libremente la cantidad de **Adultos** y **Niños** dentro del máximo de la habitación; el resumen actualiza automáticamente noches, tarifa base, recargo de **Personas adicionales** (`₡18,000`/noche desde el 2.º huésped) e **IVA (`16%`)**.
4. Escoja la modalidad de pago (**Contado** o **Tasa Cero a 3, 6 o 12 meses**) y haga clic en **Confirmar Reservación**.
5. Al confirmar se abre de inmediato la **factura electrónica** de la reservación.

### 1.3 Consultar, convertir factura y cancelar
- En la tabla **Mis Reservaciones** puede presionar **Factura** para consultar el detalle en línea, alternar entre `CRC` y `USD`, imprimir o descargar en **`.pdf`** o **`.txt`**.
- Las reservaciones en estado `PendientePago` o `Confirmada` muestran el botón **Cancelar** durante un plazo máximo de **15 días naturales** a partir de su fecha de creación (`FechaCreacion`).

---

## 2. Aplicación de Escritorio Administrativa (`Hotel.WindowsForms`)

### 2.1 `FrmLoginAdmin` — Acceso Administrativo Seguro
- Al iniciar `Hotel.WindowsForms`, el sistema solicita credenciales:
  - **Usuario:** `administrador`
  - **Contraseña:** `admin123` (incluye casilla **Mostrar contraseña**)
- **Límite de intentos:** Máximo **3 intentos fallidos** (`MaxIntentosLogin = 3`). Al tercer fallo, bloquea los controles y cierra la aplicación por seguridad.

### 2.2 `FrmPrincipal` — Tablero Principal
Muestra indicadores clave del día (ocupación, llegadas pendientes, salidas programadas, habitaciones por limpiar e ingresos) y el menú lateral para abrir cada módulo.

### 2.3 `FrmTipoHabitacion` — Tipos de Habitación
Permite crear, editar y consultar las 5 categorías (`Simple`, `Doble Estándar`, `Suite Ejecutiva`, `Suite Presidencial`, `Familiar`), definiendo capacidades y tarifa base por noche.

### 2.4 `FrmHabitaciones` — Mapa de Habitaciones
Panel visual con tarjetas de colores por estado operativo:
- **Verde:** `Disponible`
- **Azul:** `Reservada`
- **Rojo:** `Ocupada`
- **Amarillo:** `EnLimpieza`
- **Gris:** `EnMantenimiento` o `Bloqueada`

Permite registrar nuevas habitaciones, editar amenidades (`Jacuzzi`, `Vista al Mar`) y actualizar el estado operativo.

### 2.5 `FrmNuevaReservacion` — Asistente de Reservación
1. Busque al cliente por documento o cree uno nuevo.
2. Elija fechas en el calendario, categoría, habitación disponible, moneda (`CRC`/`USD`) y distribución libre de adultos y niños.
3. Revise la cotización automática en tiempo real, seleccione modalidad de pago y confirme la reserva.

### 2.6 `FrmCheckInOut` — Recepción, Cobros y Facturación
- Busque reservas por documento del huésped, código (`RES-AAAA-NNNN`) o el selector **Pendientes Check-In**.
- **Acompañantes y Llave Magnética:** El campo de **Acompañantes** permanece habilitado y editable antes del ingreso (en `PendientePago` y `Confirmada`). Además, se preasigna automáticamente la **llave magnética `1`** de la habitación (ejemplo: habitación `201` → `20101`). Tras realizar Check-In, ambos campos pasan a solo lectura.
- **Registrar Ingreso (Check-In):** disponible únicamente para reservas `Confirmada` dentro de la política de llegada (día de entrada o un día después, hora oficial de Costa Rica `UTC-6`); pasa la habitación a `Ocupada` y la habilita al instante en **Restaurante**.
- **Registrar Pago:** acepta abonos parciales o totales en `CRC` o `USD` (`Efectivo`, `Tarjeta` o `Transferencia`); al alcanzar al menos el `30%`, confirma automáticamente reservas `PendientePago`.
- **Registrar Salida (Check-Out):** exige saldo `0.00`, completa la estadía (`Completada`), bloquea la reserva permanentemente para impedir un segundo Check-In y pasa la habitación a `EnLimpieza`.
- **Factura (.pdf / .txt):** genera el comprobante dual en colones o dólares listo para exportar.

### 2.7 `FrmPlatillos` — Menú Gastronómico
Administra categorías (`Desayuno`, `Almuerzo`, `Cena`, `Bebidas`, `Postres`) y platillos (precio, tiempo de preparación y disponibilidad).

### 2.8 `FrmRestauranteHuespedes` — Pedidos y Room Service
- Permite seleccionar una estadía activa en estado `EnCurso` (actualizada automáticamente cuando se confirma un Check-In), escoger uno o varios platillos con cantidades e instrucciones especiales y elegir entre **Mesa en Restaurante** o **Room Service** (`+10%` de recargo por servicio).
- Permite avanzar el estado del pedido (`Recibido -> EnCocina -> EnCamino -> Entregado`) o cancelarlo únicamente mientras esté en estado `Recibido`.

### 2.9 `FrmReportesOcupacion` — Reportes y Analítica
Ofrece 5 reportes gráficos y tabulares por rango de fechas (ocupación por período, reservaciones por fecha/estado, ingresos por hospedaje/pagos, pedidos de restaurante y platillos más solicitados), botón manual **`Actualizar Reportes`** (más refresco automático cada 8 segundos) con hora de última carga y exportación a **Excel (`.csv`)** y **PDF (`.pdf`)**.

---

## 3. Pruebas mediante Swagger (`https://posadadelroble.runasp.net/swagger`)

- Swagger está habilitado en producción con soporte para **`Authorize`**:
  - **Endpoints de personal:** Autorizar con `X-Hotel-Admin-Key`.
  - **Endpoints de huésped:** Iniciar sesión en `POST /api/clientes/login` y autorizar con el token recibido en `Bearer`.
