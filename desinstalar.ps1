# Desinstalador de Monitor de Temperaturas
$ErrorActionPreference = 'SilentlyContinue'
Get-Process MonitorTemp | Stop-Process -Force
Unregister-ScheduledTask -TaskName 'MonitorTemp' -Confirm:$false
Remove-Item (Join-Path ([Environment]::GetFolderPath('Programs')) 'Monitor de Temperaturas.lnk') -Force
Start-Sleep -Milliseconds 800
Remove-Item (Join-Path $env:ProgramFiles 'MonitorTemp') -Recurse -Force
Write-Host "Monitor de Temperaturas desinstalado."
Write-Host "La configuración queda en $env:APPDATA\MonitorTemp (puedes borrarla)."
Write-Host "El driver PawnIO no se quitó (lo pueden usar otros programas); se desinstala desde Configuración > Aplicaciones."
