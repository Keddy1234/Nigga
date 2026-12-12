# Guía de Despliegue y Operación en la Nube — Posada del Roble

La solución ya se encuentra publicada y operativa en **MonsterASP.NET** con **ASP.NET Core 9 + SQL Server** en producción (sin archivos `.aspx`).

---

## 1. Arquitectura Activa en Producción

- **Hosting Web & API (`.NET 9`):** MonsterASP.NET
  - **Portal Web de Huéspedes:** `https://posadadelroble.runasp.net/` (servido desde `Hotel.Api/wwwroot/index.html`)
  - **Swagger UI (con `Authorize`):** `https://posadadelroble.runasp.net/swagger`
  - **Healthcheck API + BD:** `https://posadadelroble.runasp.net/api/health` (`"estado": "ok"`, `"baseDatosConectada": true`)
- **Base de Datos SQL Server en la Nube:** `db87147` en MonsterASP.NET, inicializada con [docs/script_hotel_nube.sql](./script_hotel_nube.sql).
  - Las credenciales de conexión reales viven únicamente en `appsettings.Production.json` dentro del directorio `/wwwroot/` del servidor y nunca se suben al repositorio Git.
- **Aplicación de Escritorio (`Hotel.WindowsForms`):**
  - Configurada en [Hotel.WindowsForms/appsettings.json](../Hotel.WindowsForms/appsettings.json) apuntando directamente a `https://posadadelroble.runasp.net/` (`TimeoutSegundos: 30`) con autenticación previa mediante `FrmLoginAdmin` (`administrador` / `admin123`, máx. 3 intentos).
- **Respaldo Vercel (`https://hotelroble.vercel.app`):**
  - Se mantiene como sitio estático independiente y **desconectado** de `Hotel.Api` (`vercel.json` sin proxy `/api/*` y origen removido de CORS) hasta nuevo aviso.

---

## 2. Cómo Re-publicar Actualizaciones de `Hotel.Api`

1. Publicar en modo `Release` desde la raíz de la solución (o con *Publicar* en Visual Studio):
   ```powershell
   dotnet publish Hotel.Api\Hotel.Api.csproj -c Release -o .\publish_api
   ```
2. Copiar los artefactos publicados al directorio `/wwwroot/` del sitio en MonsterASP.NET manteniendo intacto el `appsettings.Production.json` del servidor con la cadena de conexión de `db87147` y `ASPNETCORE_ENVIRONMENT=Production`.
3. Verificar en `https://posadadelroble.runasp.net/api/health` que responda HTTP `200` con `"baseDatosConectada": true`.

---

## 3. Alternativas Documentadas en el Repositorio

- **Docker / Render:** El repositorio conserva [Dockerfile](../Dockerfile), [.dockerignore](../.dockerignore) y [render.yaml](../render.yaml) listos para despliegue en contenedor configurando las variables de entorno `ConnectionStrings__HotelDb`, `Seguridad__AdminApiKey` y `Seguridad__ClaveToken`.
- **Desarrollo local con LocalDB:** Ejecutar [script_hotel.sql](../script_hotel.sql) o iniciar `Hotel.Api` en `http://localhost:5158` contra `(localdb)\MSSQLLocalDB`.
