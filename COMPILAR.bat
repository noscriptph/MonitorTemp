@echo off
REM Compila MonitorTemp y su instalador (requiere .NET SDK 8 o superior: winget install Microsoft.DotNet.SDK.8)
REM Resultado: build\ (programa) y MonitorTemp-Setup.exe (instalador/actualizador de un solo archivo)
cd /d "%~dp0"
dotnet publish src\MonitorTemp.csproj -c Release -o build || goto :error
del /q build\*.pdb 2>nul
powershell -NoProfile -Command "Compress-Archive -Path build\* -DestinationPath instalador\payload.zip -Force" || goto :error
dotnet publish instalador\Instalador.csproj -c Release -o instalador\salida || goto :error
copy /y instalador\salida\MonitorTemp-Setup.exe MonitorTemp-Setup.exe >nul
del /q instalador\payload.zip 2>nul
rmdir /s /q instalador\salida src\bin src\obj instalador\bin instalador\obj 2>nul
echo Listo: MonitorTemp-Setup.exe
pause
exit /b 0
:error
echo ERROR al compilar.
pause
exit /b 1
