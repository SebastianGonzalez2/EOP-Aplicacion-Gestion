<#
  Permite tu IP actual en los recursos de Azure de EOP.

  Corrélo cuando desde tu PC no puedas subir archivos o conectarte a la base de Azure:
  la IP de casa cambia sola cada tanto, y el firewall solo conoce las que anotamos.

  Una sola vez, antes de usarlo:
    1. Instalar Azure CLI:            winget install Microsoft.AzureCLI
    2. Iniciar sesión con la de ORT:  az login

  Después, parado en la carpeta del repositorio:
    powershell -ExecutionPolicy Bypass -File .\scripts\desarrollo\permitir-mi-ip.ps1
#>

$grupo = 'eop-dev'
$cuentaArchivos = 'eopstorage245'
$servidorSql = 'eop-sql-dev'

function Stop-ConMensaje($mensaje) {
    Write-Host $mensaje -ForegroundColor Red
    exit 1
}

if (-not (Get-Command az -ErrorAction SilentlyContinue)) {
    Stop-ConMensaje 'Falta Azure CLI. Instalalo con: winget install Microsoft.AzureCLI (y abrí PowerShell de nuevo).'
}

# Podés tener más de una suscripción, así que buscamos la que tiene los recursos de EOP.
$suscripcion = $null
foreach ($candidata in (az account list -o json | ConvertFrom-Json | ForEach-Object { $_ })) {
    az storage account show -g $grupo -n $cuentaArchivos --subscription $candidata.id -o none 2>$null
    if ($LASTEXITCODE -eq 0) {
        $suscripcion = $candidata.id
        $usuario = $candidata.user.name
        break
    }
}
if (-not $suscripcion) {
    Stop-ConMensaje 'No encontré los recursos de EOP. Iniciá sesión con tu cuenta de ORT: az login'
}

# Le preguntamos a un servicio público con qué IP salimos a internet.
try {
    $ip = (Invoke-RestMethod -Uri 'https://api.ipify.org' -TimeoutSec 20).Trim()
} catch {
    Stop-ConMensaje 'No pude averiguar tu IP. Revisá la conexión a internet y probá de nuevo.'
}
if ($ip -notmatch '^\d{1,3}(\.\d{1,3}){3}$') {
    Stop-ConMensaje "La respuesta no parece una IP: $ip"
}

# Cada persona tiene su propia regla en SQL (por ejemplo "Desarrollo-SG123456").
# Además de dar acceso, nos sirve para recordar cuál era tu IP anterior.
$nombreRegla = 'Desarrollo-' + ($usuario -split '@')[0]
$reglasSql = az sql server firewall-rule list -g $grupo -s $servidorSql --subscription $suscripcion -o json | ConvertFrom-Json | ForEach-Object { $_ }
if ($LASTEXITCODE -ne 0) { Stop-ConMensaje 'No pude leer el firewall de la base.' }
$ipAnterior = ($reglasSql | Where-Object { $_.name -eq $nombreRegla }).startIpAddress

# 1. Archivos (Storage)
$ipsArchivos = az storage account network-rule list -g $grupo -n $cuentaArchivos --subscription $suscripcion --query ipRules -o json | ConvertFrom-Json | ForEach-Object { $_.ipAddressOrRange }
if ($LASTEXITCODE -ne 0) { Stop-ConMensaje 'No pude leer el firewall de los archivos.' }
if ($ipsArchivos -notcontains $ip) {
    az storage account network-rule add -g $grupo --account-name $cuentaArchivos --ip-address $ip --subscription $suscripcion -o none
    if ($LASTEXITCODE -ne 0) { Stop-ConMensaje 'No pude agregar tu IP a los archivos.' }
}

# 2. Base de datos (SQL). Si la regla ya existe, este mismo comando la actualiza.
az sql server firewall-rule create -g $grupo -s $servidorSql -n $nombreRegla --start-ip-address $ip --end-ip-address $ip --subscription $suscripcion -o none
if ($LASTEXITCODE -ne 0) { Stop-ConMensaje 'No pude agregar tu IP a la base.' }

# 3. Limpieza: sacamos tu IP vieja de los archivos, para que no se vayan juntando.
# Si otra regla la sigue usando (tu compañero en la misma red, o el sitio publicado), se queda.
if ($ipAnterior -and $ipAnterior -ne $ip -and $ipsArchivos -contains $ipAnterior) {
    $laUsaOtro = $reglasSql | Where-Object { $_.name -ne $nombreRegla -and $_.startIpAddress -eq $ipAnterior }
    if (-not $laUsaOtro) {
        az storage account network-rule remove -g $grupo --account-name $cuentaArchivos --ip-address $ipAnterior --subscription $suscripcion -o none
    }
}

Write-Host "Listo: tu IP $ip quedó permitida en los archivos y en la base (regla $nombreRegla)." -ForegroundColor Green
Write-Host 'Si todavía falla, esperá unos minutos: el cambio puede tardar en aplicarse.'
