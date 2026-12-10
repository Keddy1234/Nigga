# Guía de Despliegue en la Nube — Posada del Roble

Esta guía explica cómo publicar **SQL Server (`HotelDb`)** y **`Hotel.Api`** en la nube para que el portal web en **Vercel (`https://hotelroble.vercel.app`)** y **`Hotel.WindowsForms`** compartan la misma base de datos real desde cualquier computadora.

> Todo el código, el `Dockerfile`, `render.yaml`, `Hotel.WindowsForms/appsettings.json` y el script `docs/script_hotel_nube.sql` ya están preparados en el repositorio.

---

## Opción A — MonsterASP.NET / SmarterASP.NET *(Recomendada, sin tarjeta por 60 días)*

Permite hospedar **ASP.NET Core 9 + SQL Server** en el mismo panel gratuito de prueba.

1. **Crear cuenta y base de datos SQL Server:**
   - Cree una cuenta en MonsterASP.NET / SmarterASP.NET y cree un sitio **ASP.NET Core 9**.
   - En la sección **Databases → MSSQL**, cree una base de datos vacía y copie su cadena de conexión (`Server=...;Database=...;User Id=...;Password=...;Encrypt=True;TrustServerCertificate=True;`).
2. **Inicializar tablas y datos:**
   - Desde SSMS o el editor SQL del panel, conéctese a esa base de datos y ejecute completo el archivo [docs/script_hotel_nube.sql](./script_hotel_nube.sql).
3. **Publicar `Hotel.Api`:**
   ```powershell
   dotnet publish Hotel.Api\Hotel.Api.csproj -c Release -o .\publish_api
   ```
   - Suba el contenido de `publish_api` al sitio mediante File Manager / FTP / Web Deploy.
   - Configure en el `appsettings.json` publicado o variables de entorno del hosting:
     - `ConnectionStrings:HotelDb`: cadena de conexión copiada en el paso 1.
     - `ASPNETCORE_ENVIRONMENT`: `Production`.
4. **Verificar API y BD en vivo:**
   - Abra `https://SU-DOMINIO-API/api/health` y confirme `"estado": "ok"` y `"baseDatosConectada": true`.

---

## Opción B — Microsoft Azure for Students *(Gratis con correo universitario)*

1. En **Azure Portal** (con suscripción *Azure for Students*):
   - Cree un **Azure SQL Database** (puede activar el nivel gratuito de Azure SQL) y permita acceso a servicios de Azure + su IP en el firewall del servidor SQL.
   - Ejecute [docs/script_hotel_nube.sql](./script_hotel_nube.sql) conectado a esa base de datos desde SSMS o Query Editor.
2. Cree un **Azure App Service** con runtime **.NET 9 (LTS/STS)**:
   - Configure en **Settings → Environment variables**:
     - `ConnectionStrings__HotelDb`: cadena ADO.NET de Azure SQL.
     - `ASPNETCORE_ENVIRONMENT`: `Production`.
     - `Seguridad__AdminApiKey`: clave administrativa deseada.
     - `Seguridad__ClaveToken`: clave secreta larga de mínimo 32 caracteres para firmar tokens HMAC-SHA256.
   - Publique `Hotel.Api` desde Visual Studio (*Publish → Azure App Service*) o con `dotnet publish`.
3. Verifique `https://SU-APP.azurewebsites.net/api/health`.

---

## Opción C — Render (Docker con `render.yaml`) + SQL Server Externo

El repositorio ya incluye [Dockerfile](../Dockerfile), [.dockerignore](../.dockerignore) y [render.yaml](../render.yaml) listos para usar:

1. Tenga una base de datos SQL Server accesible en internet (por ejemplo **Azure SQL Free Tier**, **MonsterASP** o **Somee**) e inicializada con [docs/script_hotel_nube.sql](./script_hotel_nube.sql).
2. En **Render.com**, seleccione **New → Blueprint** (o **Web Service → Docker**) apuntando al repositorio en GitHub.
3. Defina las 3 variables de entorno secretas:
   - `ConnectionStrings__HotelDb`
   - `Seguridad__AdminApiKey`
   - `Seguridad__ClaveToken`
4. Espere a que Render construya la imagen Docker y confirme que `/api/health` responde `HTTP 200` con `"baseDatosConectada": true`.

---

## Paso Final — Conectar Vercel y Windows Forms con la API en la Nube

Una vez que tenga su URL pública (ejemplo: `https://posada-del-roble-api.onrender.com`):

1. **Conectar el portal web (`vercel.json`):**
   En [vercel.json](../vercel.json), agregue una regla *antes* del fallback de `index.html` para reenviar las peticiones `/api/*` a su backend:
   ```json
   "rewrites": [
     { "source": "/api/:path*", "destination": "https://SU-DOMINIO-API/api/:path*" },
     { "source": "/((?!img/).*)", "destination": "/index.html" }
   ]
   ```
   Al hacer push a `main`, https://hotelroble.vercel.app leerá y guardará en la base de datos SQL Server real en la nube.

2. **Conectar `Hotel.WindowsForms`:**
   Edite [Hotel.WindowsForms/appsettings.json](../Hotel.WindowsForms/appsettings.json) (o defina la variable de entorno `HOTEL_API_URL`) sin recompilar ni incluir ninguna cadena SQL en WinForms:
   ```json
   {
     "ApiBaseUrl": "https://SU-DOMINIO-API/",
     "AdminApiKey": "LA_MISMA_ADMIN_KEY_DE_LA_API",
     "TimeoutSegundos": 20
   }
   ```
