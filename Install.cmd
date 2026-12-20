@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "action=--install"
if /i "%~1"=="--check" set "action=--check"
if /i "%~1"=="--uninstall" set "action=--uninstall"
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" (
  echo Microsoft .NET Framework 4.8 x64 is required.
  goto fail
)
set "stage=%TEMP%\PD-%RANDOM%-%RANDOM%-%RANDOM%"
mkdir "%stage%" || goto fail
set "result=1"
set "build=winexe"
if "%action%"=="--check" set "build=exe"
"%csc%" /nologo /target:%build% /platform:x64 /codepage:65001 /optimize+ /out:"%stage%\Setup.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll "%~dp0Setup.cs"
if errorlevel 1 goto cleanup
if "%action%"=="--uninstall" goto run
set "brand="
if exist "%~dp00.ico" set brand=/win32icon:"%~dp00.ico"
"%csc%" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ %brand% /out:"%stage%\CodexHub.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Web.dll /r:System.Management.dll /r:Microsoft.CSharp.dll "%~dp0Hub.cs"
if errorlevel 1 goto cleanup
:run
if "%action%"=="--check" (
  "%stage%\Setup.exe" --check "%~dp0."
) else (
  start "" /wait "%stage%\Setup.exe" %action% "%~dp0."
)
set "result=%errorlevel%"
:cleanup
if exist "%stage%\Setup.exe" del "%stage%\Setup.exe"
if exist "%stage%\CodexHub.exe" del "%stage%\CodexHub.exe"
rmdir "%stage%"
if "%result%"=="0" (
  echo PaneDeck OK
  exit /b 0
)
:fail
echo PaneDeck setup failed. Check the extracted ZIP and close running copies before retrying.
if not "%action%"=="--check" pause
exit /b 1
