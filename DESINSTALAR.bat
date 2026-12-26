@echo off
REM Desinstala Monitor de Temperaturas (mantiene configuracion y registros en %%APPDATA%%\MonitorTemp)
start "" "%~dp0MonitorTemp-Setup.exe" /uninstall
