@echo off
rem Gera o RESET EXPLODE pronto para levar a outro PC (nao precisa instalar o .NET la).
rem Saida: ..\ResetExplode-dist\ com o .exe, LEIA-ME.txt, LICENSE.txt, THIRD-PARTY-NOTICES.txt e SHA256SUMS.txt
rem (mesmo conteudo do pacote da release). Sempre recompila do zero.
rem Para Windows de 32 bits: publicar.bat x86  (gera ResetExplode-x86.exe)
cd /d "%~dp0"
if /i "%~1"=="x86" (set RID=win-x86& set EXE=ResetExplode-x86.exe) else (set RID=win-x64& set EXE=ResetExplode.exe)
echo Fechando o ResetExplode se estiver aberto ...
taskkill /f /im ResetExplode.exe >nul 2>&1
taskkill /f /im ResetExplode-x86.exe >nul 2>&1
echo Gerando %EXE% a partir do codigo atual ...
rmdir /s /q obj\Release >nul 2>&1
rem Remove apenas as saidas conhecidas, para nao reaproveitar residuo antigo.
if not exist "..\ResetExplode-dist" mkdir "..\ResetExplode-dist"
for %%F in (ResetExplode.exe ResetExplode-x86.exe LEIA-ME.txt LICENSE.txt THIRD-PARTY-NOTICES.txt SHA256SUMS.txt) do del /q "..\ResetExplode-dist\%%F" >nul 2>&1
dotnet publish -c Release -r %RID% --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:ContinuousIntegrationBuild=true -o "..\ResetExplode-dist" -nologo -v q
if errorlevel 1 (
    echo.
    echo FALHOU. Veja os erros acima. O .exe antigo NAO foi atualizado.
    pause
    exit /b 1
)
if /i "%EXE%"=="ResetExplode-x86.exe" ren "..\ResetExplode-dist\ResetExplode.exe" ResetExplode-x86.exe
copy /y "LEIA-ME.txt" "..\ResetExplode-dist\LEIA-ME.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar LEIA-ME.txt & pause & exit /b 1)
copy /y "LICENSE" "..\ResetExplode-dist\LICENSE.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar LICENSE & pause & exit /b 1)
copy /y "THIRD-PARTY-NOTICES.txt" "..\ResetExplode-dist\THIRD-PARTY-NOTICES.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar THIRD-PARTY-NOTICES.txt & pause & exit /b 1)
powershell -NoProfile -Command "$d='..\ResetExplode-dist'; foreach ($n in @('%EXE%','LEIA-ME.txt','LICENSE.txt','THIRD-PARTY-NOTICES.txt')) { $h=(Get-FileHash (Join-Path $d $n) -Algorithm SHA256).Hash.ToLower(); \"$h  $n\" | Out-File (Join-Path $d 'SHA256SUMS.txt') -Encoding ascii -Append }"
if errorlevel 1 (echo FALHOU ao gerar SHA256SUMS.txt & pause & exit /b 1)
echo.
echo Pronto: %~dp0..\ResetExplode-dist
for %%F in ("..\ResetExplode-dist\%EXE%") do echo Arquivo gerado em %%~tF (confira se e de agora^)
pause
