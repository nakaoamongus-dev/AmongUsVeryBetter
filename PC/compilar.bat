@echo off
chcp 65001 >nul
cd /d "%~dp0"
set "JOGO=%~1"
if "%JOGO%"=="" set "JOGO=C:\Program Files (x86)\Steam\steamapps\common\Among Us"
if not exist "%JOGO%\BepInEx\interop" (
  echo Nao achei "%JOGO%\BepInEx\interop".
  echo Instale o BepInEx IL2CPP, abra o jogo uma vez e tente de novo.
  echo Outra pasta: arraste a pasta do Among Us em cima deste arquivo.
  pause & exit /b 1
)
dotnet build -c Release -p:AmongUs="%JOGO%"
if errorlevel 1 ( pause & exit /b 1 )
if not exist "%JOGO%\BepInEx\plugins" mkdir "%JOGO%\BepInEx\plugins"
copy /y "bin\Release\net6.0\AmongUsVeryBetter.dll" "%JOGO%\BepInEx\plugins\"
echo Compilando o reconhecimento de voz...
dotnet publish VozHelper\VozHelper.csproj -c Release -r win-x64 --self-contained false -o "%JOGO%\BepInEx\VozHelper"
if errorlevel 1 ( pause & exit /b 1 )
set "MODELO=%JOGO%\BepInEx\VozHelper\ggml-base.bin"
if not exist "%MODELO%" (
  echo Baixando o modelo de voz, cerca de 150 MB, so na primeira vez...
  curl -L --fail -o "%MODELO%.tmp" https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.bin
  if errorlevel 1 ( echo Falha no download. Verifique a internet. & pause & exit /b 1 )
  move /y "%MODELO%.tmp" "%MODELO%" >nul
)
echo Pronto! Abra o Among Us.
pause
