@echo off
rem Gera o RESET EXPLODE pronto para levar a outro PC (nao precisa instalar o .NET la).
rem Saida: ..\ResetExplode-dist\ com o .exe, LEIA-ME.txt, LICENSE.txt, THIRD-PARTY-NOTICES.txt, PRIVACY.md, SECURITY.md e SHA256SUMS.txt
rem (uma arquitetura por vez, sem zip nem SBOM: nao e identico ao pacote da release).
rem Para Windows de 32 bits: publicar.bat x86  (gera ResetExplode-x86.exe)
cd /d "%~dp0"
if not "%~2"=="" (echo Uso: publicar.bat [x64^|x86] - argumento extra recusado: %~2 & pause & exit /b 1)
if /i "%~1"=="x86" (set RID=win-x86& set EXE=ResetExplode-x86.exe) else if /i "%~1"=="x64" (set RID=win-x64& set EXE=ResetExplode.exe) else if "%~1"=="" (set RID=win-x64& set EXE=ResetExplode.exe) else (echo Uso: publicar.bat [x64^|x86] & pause & exit /b 1)
echo ATENCAO: se o %EXE% estiver aberto, ele sera FECHADO A FORCA agora (a outra arquitetura nao e tocada). Salve o que estiver fazendo nele.
pause
taskkill /f /im %EXE% >nul 2>&1
echo Aviso: este .bat nao roda testes nem gera zip/SBOM; isso e o workflow manual.
echo Gerando %EXE% a partir do codigo atual ...
rmdir /s /q obj\Release >nul 2>&1
rem Remove apenas as saidas conhecidas, para nao reaproveitar residuo antigo.
if not exist "..\ResetExplode-dist" mkdir "..\ResetExplode-dist"
if errorlevel 1 (echo FALHOU ao criar a pasta ResetExplode-dist & pause & exit /b 1)
rem So a arquitetura pedida e refeita: o .exe da outra fica intacto.
for %%F in (%EXE% LEIA-ME.txt LICENSE.txt THIRD-PARTY-NOTICES.txt PRIVACY.md SECURITY.md SHA256SUMS.txt) do del /q "..\ResetExplode-dist\%%F" >nul 2>&1
rem A DLL do iCUE e x64: so a geracao x64 a remove/refaz; x86 nao apaga a do pacote x64.
if /i "%EXE%"=="ResetExplode.exe" del /q "..\ResetExplode-dist\iCUESDK.x64_2019.dll" >nul 2>&1
dotnet restore ResetExplode.csproj --locked-mode -nologo -v q
if errorlevel 1 (echo FALHOU no restore travado pelo lockfile. & pause & exit /b 1)
dotnet publish -c Release -r %RID% --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:ContinuousIntegrationBuild=true -p:RestoreLockedMode=true -o "..\ResetExplode-dist" -nologo -v q
if errorlevel 1 (
    echo.
    echo FALHOU. Veja os erros acima. O %EXE% anterior ja tinha sido removido; rode de novo para gerar.
    pause
    exit /b 1
)
if /i "%EXE%"=="ResetExplode-x86.exe" ren "..\ResetExplode-dist\ResetExplode.exe" ResetExplode-x86.exe
if errorlevel 1 (echo FALHOU ao renomear o executavel x86 & pause & exit /b 1)
rem Prova do binario antes de hashear: --versao precisa responder a
rem versao exata do csproj. O exe da outra arquitetura, se ja estiver
rem na pasta, tambem precisa ser da mesma versao (nada de pasta mista
rem sob um SHA256SUMS novo). Sem poder executar (x64 num Windows x86),
rem confere o FileVersion e avisa, nunca silencio.
powershell -NoProfile -Command "$versao = ([xml](Get-Content 'ResetExplode.csproj')).Project.PropertyGroup.Version | Select-Object -First 1; if (-not $versao) { Write-Host 'Versao nao encontrada no csproj.'; exit 1 }; $esperado = 'RESET EXPLODE ' + $versao; foreach ($nome in @('%EXE%', 'ResetExplode.exe', 'ResetExplode-x86.exe')) { $f = Join-Path '..\ResetExplode-dist' $nome; if (-not (Test-Path $f)) { continue }; $saida = & $f --versao 2>$null; if ($LASTEXITCODE -eq 0 -and $saida -eq $esperado) { Write-Host ($nome + ' respondeu: ' + $saida); continue }; $fv = (Get-Item $f).VersionInfo.FileVersion; if ($fv -eq ($versao + '.0')) { Write-Host ('Aviso: ' + $nome + ' nao executou aqui; FileVersion confere (' + $fv + ').'); continue }; Write-Host ('FALHOU: ' + $nome + ' nao respondeu ' + $esperado + ' (saida: ' + $saida + ', FileVersion: ' + $fv + '). Apague o exe antigo da pasta e gere de novo.'); exit 1 }"
if errorlevel 1 (echo FALHOU na prova do binario --versao. & pause & exit /b 1)
copy /y "LEIA-ME.txt" "..\ResetExplode-dist\LEIA-ME.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar LEIA-ME.txt & pause & exit /b 1)
copy /y "LICENSE" "..\ResetExplode-dist\LICENSE.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar LICENSE & pause & exit /b 1)
copy /y "THIRD-PARTY-NOTICES.txt" "..\ResetExplode-dist\THIRD-PARTY-NOTICES.txt" >nul
if errorlevel 1 (echo FALHOU ao copiar THIRD-PARTY-NOTICES.txt & pause & exit /b 1)
copy /y "PRIVACY.md" "..\ResetExplode-dist\PRIVACY.md" >nul
if errorlevel 1 (echo FALHOU ao copiar PRIVACY.md & pause & exit /b 1)
copy /y "SECURITY.md" "..\ResetExplode-dist\SECURITY.md" >nul
if errorlevel 1 (echo FALHOU ao copiar SECURITY.md & pause & exit /b 1)
rem Gera e reconfere os hashes; residuo desconhecido na pasta reprova.
powershell -NoProfile -Command "$d='..\ResetExplode-dist'; $esperados=@('%EXE%','LEIA-ME.txt','LICENSE.txt','THIRD-PARTY-NOTICES.txt','PRIVACY.md','SECURITY.md'); foreach ($extra in @('ResetExplode.exe','ResetExplode-x86.exe','iCUESDK.x64_2019.dll')) { if ($esperados -notcontains $extra -and (Test-Path (Join-Path $d $extra))) { $esperados += $extra } }; $conhecidos=$esperados + @('ResetExplode.exe','ResetExplode-x86.exe'); $subpastas=Get-ChildItem $d -Directory; if ($subpastas) { Write-Host ('Subpasta inesperada em ResetExplode-dist: ' + ($subpastas.Name -join ', ')); exit 1 }; $extras=Get-ChildItem $d -File | Where-Object { $conhecidos -notcontains $_.Name }; if ($extras) { Write-Host ('Residuo desconhecido em ResetExplode-dist: ' + ($extras.Name -join ', ')); exit 1 }; foreach ($n in $esperados) { $f=Join-Path $d $n; if (-not (Test-Path $f) -or (Get-Item $f).Length -eq 0) { Write-Host ('Ausente ou vazio: ' + $n); exit 1 } }; $linhas=foreach ($n in $esperados) { (Get-FileHash (Join-Path $d $n) -Algorithm SHA256).Hash.ToLower() + '  ' + $n }; $linhas | Out-File (Join-Path $d 'SHA256SUMS.txt') -Encoding ascii; foreach ($linha in Get-Content (Join-Path $d 'SHA256SUMS.txt')) { $p=$linha -split '  ',2; if ((Get-FileHash (Join-Path $d $p[1]) -Algorithm SHA256).Hash.ToLower() -ne $p[0]) { Write-Host ('Hash divergente: ' + $p[1]); exit 1 } }"
if errorlevel 1 (echo FALHOU ao gerar ou conferir SHA256SUMS.txt & pause & exit /b 1)
echo.
echo Pronto: %~dp0..\ResetExplode-dist
for %%F in ("..\ResetExplode-dist\%EXE%") do echo Arquivo gerado em %%~tF (confira se e de agora^)
pause
