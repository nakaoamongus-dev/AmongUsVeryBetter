@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "JOGO=%~1"
if "%JOGO%"=="" set "JOGO=C:\Program Files (x86)\Steam\steamapps\common\Among Us"
if not exist "%JOGO%\BepInEx\interop" (
  echo Nao achei a pasta BepInEx\interop do jogo.
  echo Abra o jogo com o BepInEx uma vez, ou arraste a pasta do Among Us em cima deste arquivo.
  pause & exit /b 1
)
where dotnet >nul 2>nul
if errorlevel 1 ( echo Instale o .NET SDK primeiro. Veja o LEIA-ME. & pause & exit /b 1 )

if exist pacote rmdir /s /q pacote
mkdir "pacote\BepInEx\plugins"

echo Compilando o mod...
dotnet build AmongUsVeryBetter.csproj -c Release -p:AmongUs="%JOGO%"
if errorlevel 1 ( pause & exit /b 1 )
copy /y "bin\Release\net6.0\AmongUsVeryBetter.dll" "pacote\BepInEx\plugins\" >nul

echo Compilando o microfone, com o .NET junto para o amigo nao precisar instalar...
dotnet publish VozHelper\VozHelper.csproj -c Release -r win-x64 --self-contained true -o "pacote\BepInEx\VozHelper"
if errorlevel 1 ( pause & exit /b 1 )

set "MODELO=%JOGO%\BepInEx\VozHelper\ggml-base.bin"
if exist "%MODELO%" (
  copy /y "%MODELO%" "pacote\BepInEx\VozHelper\" >nul
) else (
  echo Baixando o modelo de voz, cerca de 150 MB...
  curl -L --fail -o "pacote\BepInEx\VozHelper\ggml-base.bin" https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin
  if errorlevel 1 ( echo Falha no download. & pause & exit /b 1 )
)

copy /y "LEIA-ME.txt" "pacote\" >nul
echo Criando o zip...
if exist "AmongUsVeryBetter_para_amigos.zip" del "AmongUsVeryBetter_para_amigos.zip"
powershell -NoProfile -Command "Compress-Archive -Path 'pacote\*' -DestinationPath 'AmongUsVeryBetter_para_amigos.zip'"
if errorlevel 1 ( pause & exit /b 1 )
echo.
echo Pronto! Envie o arquivo AmongUsVeryBetter_para_amigos.zip
pause
