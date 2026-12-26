@echo off
REM Instala o actualiza Monitor de Temperaturas (pide permiso de administrador solo).
REM Si el programa esta abierto, el instalador lo cierra, lo actualiza y lo vuelve a abrir.
start "" "%~dp0MonitorTemp-Setup.exe" %*
