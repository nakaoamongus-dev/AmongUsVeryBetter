@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "JOGO=%~1"
if "%JOGO%"=="" set "JOGO=C:\Program Files (x86)\Steam\steamapps\common\Among Us"
if not exist "%JOGO%\BepInEx\interop" (
  echo Nao achei a pasta BepInEx\interop do jogo. Arraste a pasta do Among Us em cima deste arquivo.
  pause & exit /b 1
)
dotnet build AmongUsVeryBetter.csproj -c Release -p:AmongUs="%JOGO%"
if errorlevel 1 ( pause & exit /b 1 )
if not exist android mkdir android
copy /y "bin\Release\net6.0\AmongUsVeryBetter.dll" "android\AmongUsVeryBetterAndroid.dll"
echo.
echo Pronto! O arquivo esta na pasta android.
pause
