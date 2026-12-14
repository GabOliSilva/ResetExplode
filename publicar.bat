@echo off
rem Gera o RESET EXPLODE pronto para levar a outro PC (nao precisa instalar o .NET la).
rem Saida: ..\ResetExplode-dist\ com o .exe, LEIA-ME.txt, LICENSE.txt, THIRD-PARTY-NOTICES.txt, PRIVACY.md, SECURITY.md e SHA256SUMS.txt
rem (uma arquitetura por vez, sem zip nem SBOM: nao e identico ao pacote da release).
rem A geracao roda em staging (scripts\distribuicao\publicar-local.ps1): o pacote
rem novo so troca pelo anterior depois de provado; se falhar, o anterior fica intacto.
rem Para Windows de 32 bits: publicar.bat x86  (gera ResetExplode-x86.exe)
cd /d "%~dp0"
if not "%~2"=="" (echo Uso: publicar.bat [x64^|x86] - argumento extra recusado: %~2 & pause & exit /b 1)
if /i "%~1"=="x86" (set ARQ=x86& set EXE=ResetExplode-x86.exe) else if /i "%~1"=="x64" (set ARQ=x64& set EXE=ResetExplode.exe) else if "%~1"=="" (set ARQ=x64& set EXE=ResetExplode.exe) else (echo Uso: publicar.bat [x64^|x86] & pause & exit /b 1)
echo ATENCAO: se o %EXE% estiver aberto, ele sera FECHADO A FORCA no fim, antes da troca da pasta (a outra arquitetura nao e tocada). Salve o que estiver fazendo nele.
pause
echo Aviso: este .bat nao roda testes nem gera zip/SBOM; isso e o workflow manual.
rem ExecutionPolicy Bypass vale so para este processo: sem ele, o padrao
rem Restricted do Windows bloquearia o script local nao assinado.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\distribuicao\publicar-local.ps1" -Arquitetura %ARQ%
set CODIGO=%ERRORLEVEL%
if not "%CODIGO%"=="0" (echo FALHOU. O pacote anterior ficou intacto; veja a mensagem acima. & pause & exit /b %CODIGO%)
pause
exit /b 0
