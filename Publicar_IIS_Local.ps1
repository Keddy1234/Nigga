#Requires -Version 5.1
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$SiteName = 'PosadaDelRoble'
$PoolName = 'PosadaDelRoblePool'
$Port = 8085
$PublishDir = 'C:\inetpub\wwwroot\PosadaDelRoble'
$SqlServerInstance = '.\SQLEXPRESS'
$DatabaseName = 'HotelDb'
$ProjectDir = $PSScriptRoot
$ApiProject = Join-Path $ProjectDir 'Hotel.Api\Hotel.Api.csproj'
$SqlInitScript = Join-Path $ProjectDir 'script_hotel.sql'
$AppCmd = Join-Path $env:windir 'system32\inetsrv\appcmd.exe'
$AncmDll = 'C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll'

function Write-Paso {
    param([string]$Mensaje)
    Write-Host ""
    Write-Host "=== $Mensaje ===" -ForegroundColor Cyan
}

$principal = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Error 'Este script debe ejecutarse como Administrador. Usa Publicar_IIS_Local.bat (clic derecho -> Ejecutar como administrador).'
    exit 1
}

Write-Paso '1/6 Activando caracteristicas de IIS en Windows'
$iisFeatures = @(
    'IIS-WebServerRole',
    'IIS-WebServer',
    'IIS-CommonHttpFeatures',
    'IIS-HttpErrors',
    'IIS-StaticContent',
    'IIS-DefaultDocument',
    'IIS-HttpLogging',
    'IIS-RequestFiltering',
    'IIS-WebSockets',
    'IIS-ManagementConsole'
)
$restartNeeded = $false
foreach ($feat in $iisFeatures) {
    $estadoFeat = Get-WindowsOptionalFeature -Online -FeatureName $feat -ErrorAction SilentlyContinue
    if ($null -eq $estadoFeat -or $estadoFeat.State -ne 'Enabled') {
        Write-Host "  Habilitando $feat..."
        $res = Enable-WindowsOptionalFeature -Online -FeatureName $feat -All -NoRestart
        if ($res.RestartNeeded) { $restartNeeded = $true }
    }
    else {
        Write-Host "  Ya habilitada: $feat"
    }
}

if (-not (Test-Path $AppCmd)) {
    throw "No se encontró appcmd.exe en $AppCmd después de activar IIS."
}

Write-Paso '2/6 Verificando .NET 9 ASP.NET Core Hosting Bundle (AspNetCoreModuleV2)'
$modulesList = (& $AppCmd list module 2>$null) -join "`n"
$necesitaHostingBundle = (-not (Test-Path $AncmDll)) -or ($modulesList -notmatch 'AspNetCoreModuleV2')

if ($necesitaHostingBundle) {
    Write-Host '  Instalando Microsoft.DotNet.HostingBundle.9 vía winget...'
    & winget install --id Microsoft.DotNet.HostingBundle.9 --exact --source winget --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0 -and -not (Test-Path $AncmDll)) {
        throw "Error al instalar Microsoft.DotNet.HostingBundle.9 (código $LASTEXITCODE)."
    }

    Write-Host '  Reiniciando servicios WAS y W3SVC de IIS para registrar AspNetCoreModuleV2...'
    & net stop was /y 2>$null | Out-Null
    Start-Sleep -Seconds 1
    & net start w3svc
}
else {
    Write-Host '  AspNetCoreModuleV2 ya está instalado y registrado.'
}

if (-not (Test-Path $AncmDll)) {
    throw "No se encontró $AncmDll tras instalar el Hosting Bundle."
}

Write-Paso "3/6 Publicando Hotel.Api (Release) en $PublishDir"
$poolCheck = & $AppCmd list apppool "$PoolName" 2>$null
if ($LASTEXITCODE -eq 0 -and $poolCheck) {
    Write-Host "  Deteniendo AppPool $PoolName para liberar archivos..."
    & $AppCmd stop apppool /apppool.name:"$PoolName" 2>$null | Out-Null
    Start-Sleep -Seconds 2
}

if (-not (Test-Path $PublishDir)) {
    New-Item -ItemType Directory -Path $PublishDir -Force | Out-Null
}

& dotnet publish $ApiProject -c Release -o $PublishDir
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish falló con código $LASTEXITCODE."
}

$apiDll = Join-Path $PublishDir 'Hotel.Api.dll'
$webConfig = Join-Path $PublishDir 'web.config'
if (-not (Test-Path $apiDll) -or -not (Test-Path $webConfig)) {
    throw "Faltan Hotel.Api.dll o web.config en $PublishDir."
}

Write-Paso "4/6 Configurando AppPool '$PoolName' y sitio '$SiteName' en http://localhost:$Port/"
$poolExists = & $AppCmd list apppool "$PoolName" 2>$null
if ($LASTEXITCODE -ne 0 -or -not $poolExists) {
    & $AppCmd add apppool /name:"$PoolName"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo crear el AppPool $PoolName." }
}
& $AppCmd set apppool "$PoolName" '/managedRuntimeVersion:' '/managedPipelineMode:Integrated' '/enable32BitAppOnWin64:false'
if ($LASTEXITCODE -ne 0) { throw "No se pudo configurar el AppPool $PoolName." }

$siteExists = & $AppCmd list site "$SiteName" 2>$null
if ($LASTEXITCODE -eq 0 -and $siteExists) {
    & $AppCmd delete site "$SiteName"
    if ($LASTEXITCODE -ne 0) { throw "No se pudo recrear el sitio existente $SiteName." }
}

& $AppCmd add site /name:"$SiteName" /bindings:"http/*:${Port}:" /physicalPath:"$PublishDir"
if ($LASTEXITCODE -ne 0) { throw "No se pudo crear el sitio IIS $SiteName." }
& $AppCmd set app "$SiteName/" /applicationPool:"$PoolName"
if ($LASTEXITCODE -ne 0) { throw "No se pudo asignar el AppPool al sitio $SiteName." }

Write-Host "  Asignando permisos NTFS de lectura/ejecución al AppPool sobre $PublishDir..."
& icacls $PublishDir /grant "IIS AppPool\${PoolName}:(OI)(CI)RX" /T /Q
if ($LASTEXITCODE -ne 0) { throw 'No se pudieron asignar permisos NTFS al AppPool.' }
& icacls $PublishDir /grant "IIS_IUSRS:(OI)(CI)RX" /T /Q | Out-Null

Write-Paso "5/6 Configurando SQL Server ($SqlServerInstance -> $DatabaseName) para IIS AppPool"
$sqlSvc = Get-Service -Name 'MSSQL$SQLEXPRESS' -ErrorAction SilentlyContinue
if ($sqlSvc -and $sqlSvc.Status -ne 'Running') {
    Start-Service -Name 'MSSQL$SQLEXPRESS'
}

$dbExists = (& sqlcmd -S $SqlServerInstance -E -h -1 -W -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$DatabaseName') IS NULL THEN 0 ELSE 1 END" 2>&1 | Select-Object -First 1).ToString().Trim()
if ($dbExists -ne '1') {
    Write-Host "  Base de datos $DatabaseName no encontrada en $SqlServerInstance; ejecutando script_hotel.sql..."
    & sqlcmd -S $SqlServerInstance -E -i $SqlInitScript -b
    if ($LASTEXITCODE -ne 0) { throw 'Falló la inicialización de script_hotel.sql en SQLEXPRESS.' }
}

$sqlPermisos = @"
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'IIS APPPOOL\$PoolName')
    CREATE LOGIN [IIS APPPOOL\$PoolName] FROM WINDOWS WITH DEFAULT_DATABASE=[$DatabaseName];
GO
USE [$DatabaseName];
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'IIS APPPOOL\$PoolName')
    CREATE USER [IIS APPPOOL\$PoolName] FOR LOGIN [IIS APPPOOL\$PoolName];
GO
ALTER ROLE [db_owner] ADD MEMBER [IIS APPPOOL\$PoolName];
GO
"@
$tempSql = Join-Path $env:TEMP 'posada_iis_permisos.sql'
Set-Content -Path $tempSql -Value $sqlPermisos -Encoding UTF8
try {
    & sqlcmd -S $SqlServerInstance -E -i $tempSql -b
    if ($LASTEXITCODE -ne 0) { throw 'No se pudieron otorgar permisos en SQL Server al AppPool de IIS.' }
}
finally {
    Remove-Item $tempSql -Force -ErrorAction SilentlyContinue
}

Write-Paso '6/6 Iniciando sitio IIS y verificando endpoints locales'
& $AppCmd start apppool /apppool.name:"$PoolName" 2>$null | Out-Null
& $AppCmd start site /site.name:"$SiteName" 2>$null | Out-Null

$baseUrl = "http://localhost:$Port"
$healthOk = $false
$healthContent = ''
for ($i = 1; $i -le 12; $i++) {
    try {
        $resp = Invoke-WebRequest -Uri "$baseUrl/api/health" -UseBasicParsing -TimeoutSec 5
        if ($resp.StatusCode -eq 200) {
            $healthOk = $true
            $healthContent = $resp.Content
            break
        }
    }
    catch {
        Start-Sleep -Seconds 2
    }
}

if (-not $healthOk) {
    throw "El sitio IIS no respondió HTTP 200 en $baseUrl/api/health. Revisa Visor de Eventos o IIS."
}

$swaggerResp = Invoke-WebRequest -Uri "$baseUrl/swagger/index.html" -UseBasicParsing -TimeoutSec 10
$portalResp = Invoke-WebRequest -Uri "$baseUrl/" -UseBasicParsing -TimeoutSec 10

Write-Host ""
Write-Host "============================================================" -ForegroundColor Green
Write-Host " IIS LOCAL CONFIGURADO Y PUBLICADO CORRECTAMENTE" -ForegroundColor Green
Write-Host "============================================================" -ForegroundColor Green
Write-Host " Sitios activos:"
Write-Host "  - Portal web de huespedes : $baseUrl/"
Write-Host "  - Swagger API             : $baseUrl/swagger"
Write-Host "  - Salud API / BD          : $baseUrl/api/health -> $healthContent"
Write-Host "  - Swagger Status          : HTTP $($swaggerResp.StatusCode)"
Write-Host "  - Portal contiene MultiHab: $($portalResp.Content -match 'cmbCantidadHab')"
Write-Host "  - Base de datos           : $SqlServerInstance -> $DatabaseName"
Write-Host "  - Carpeta IIS             : $PublishDir"
if ($restartNeeded) {
    Write-Host ""
    Write-Host " AVISO: Windows indico que alguna caracteristica podria requerir reinicio posterior." -ForegroundColor Yellow
}
Write-Host "============================================================" -ForegroundColor Green
