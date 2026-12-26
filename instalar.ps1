# Instalador de Monitor de Temperaturas (requiere administrador)
# (Alternativo) El instalador principal es MonitorTemp-Setup.exe / INSTALAR.bat. Este script hace lo mismo en PowerShell.
$ErrorActionPreference = 'Stop'
$origen  = Join-Path $PSScriptRoot 'build'
$destino = Join-Path $env:ProgramFiles 'MonitorTemp'
$exe     = Join-Path $destino 'MonitorTemp.exe'

$ver = (Get-Item (Join-Path $origen 'MonitorTemp.exe')).VersionInfo.FileVersion
Write-Host "== Monitor de Temperaturas $ver ==" -ForegroundColor Cyan

# 1) Cerrar versión anterior si está abierta
Get-Process MonitorTemp -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 800

# 2) Copiar programa
Write-Host "Copiando programa a $destino ..."
New-Item -ItemType Directory -Force -Path $destino | Out-Null
Copy-Item -Path (Join-Path $origen '*') -Destination $destino -Recurse -Force

# 3) Driver PawnIO (lo usan LibreHardwareMonitor, FanControl, etc. para leer la temperatura del CPU)
$pawn = Get-Service -Name 'PawnIO' -ErrorAction SilentlyContinue
if (-not $pawn) {
  Write-Host "Instalando driver PawnIO (namazso.PawnIO) con winget..."
  $winget = Get-Command winget -ErrorAction SilentlyContinue
  if ($winget) {
    & winget install --id namazso.PawnIO -e --silent --accept-package-agreements --accept-source-agreements
  } else {
    Write-Host "No se encontró winget. Instala PawnIO desde https://pawnio.eu para ver la temperatura del CPU." -ForegroundColor Yellow
  }
} else { Write-Host "PawnIO ya está instalado." }

# 4) Tarea programada: inicia con Windows, con permisos de administrador y sin preguntar
$usuario = "$env:USERDOMAIN\$env:USERNAME"
$accion  = New-ScheduledTaskAction -Execute $exe
$inicio  = New-ScheduledTaskTrigger -AtLogOn -User $usuario
$princ   = New-ScheduledTaskPrincipal -UserId $usuario -LogonType Interactive -RunLevel Highest
$ajustes = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
           -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -StartWhenAvailable
Register-ScheduledTask -TaskName 'MonitorTemp' -Action $accion -Trigger $inicio -Principal $princ `
           -Settings $ajustes -Description 'Monitor de temperaturas en la bandeja' -Force | Out-Null
Write-Host "Inicio automático configurado."

# 5) Acceso directo en el menú Inicio (abre el programa sin pedir permiso cada vez)
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'Monitor de Temperaturas.lnk'
$ws = New-Object -ComObject WScript.Shell
$lnk = $ws.CreateShortcut($menu)
$lnk.TargetPath = Join-Path $env:WINDIR 'System32\schtasks.exe'
$lnk.Arguments = '/run /tn MonitorTemp'
$lnk.IconLocation = "$exe,0"
$lnk.WindowStyle = 7
$lnk.Save()

# 6) Iniciar ahora
Start-ScheduledTask -TaskName 'MonitorTemp'
Write-Host ""
Write-Host "Listo. El ícono con la temperatura queda en la barra de tareas, junto al reloj." -ForegroundColor Green
Write-Host "Clic izquierdo: todos los sensores. Clic derecho: ventiladores y protección."
