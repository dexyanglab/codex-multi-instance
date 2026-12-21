@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "action=--install"
if /i "%~1"=="--install" goto valid
if /i "%~1"=="--check" set "action=--check"
if /i "%~1"=="--uninstall" set "action=--uninstall"
if /i "%~1"=="--build" set "action=--build"
if not "%~1"=="" if "%action%"=="--install" exit /b 2
if "%action%"=="--build" if "%~2"=="" exit /b 2
:valid
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" (
  echo Microsoft .NET Framework 4.8 x64 is required.
  goto fail
)
set "stage=%TEMP%\PD-%RANDOM%-%RANDOM%-%RANDOM%"
mkdir "%stage%" || goto fail
set "result=1"
set "destination=%~f2"
set "package=PaneDeck-2.5.1-Setup.exe"
pushd "%stage%" || goto fail
set "build=winexe"
if "%action%"=="--check" set "build=exe"
set "payload="
if "%action%"=="--uninstall" goto setup
for %%I in (0 1 2 3 4 5) do (
  copy /b /y "%~dp0%%I.ico" "%%I.ico" >nul || goto cleanup
)
"%csc%" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32icon:0.ico /out:CodexHub.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Web.dll /r:System.Management.dll /r:System.Security.dll /r:Microsoft.CSharp.dll "%~dp0Hub.cs"
if errorlevel 1 goto cleanup
set "payload=/win32icon:0.ico /resource:CodexHub.exe,PaneDeck.CodexHub.exe /resource:0.ico,PaneDeck.0.ico /resource:1.ico,PaneDeck.1.ico /resource:2.ico,PaneDeck.2.ico /resource:3.ico,PaneDeck.3.ico /resource:4.ico,PaneDeck.4.ico /resource:5.ico,PaneDeck.5.ico"
:setup
"%csc%" /nologo /target:%build% /platform:x64 /codepage:65001 /optimize+ %payload% /out:"%package%" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll "%~dp0Setup.cs"
if errorlevel 1 goto cleanup
if "%action%"=="--build" goto export
"%stage%\%package%" %action%
set "result=%errorlevel%"
goto cleanup
:export
if not exist "%destination%\." goto cleanup
if exist "%destination%\%package%" goto cleanup
copy /b "%package%" "%destination%\%package%" >nul || goto cleanup
set "result=0"
:cleanup
for %%F in ("%package%" CodexHub.exe 0.ico 1.ico 2.ico 3.ico 4.ico 5.ico) do if exist "%%~F" del "%%~F"
popd
rmdir "%stage%"
if "%result%"=="0" (
  echo PaneDeck OK
  exit /b 0
)
:fail
echo PaneDeck setup failed. Check the extracted ZIP and close running copies before retrying.
if not "%action%"=="--check" if not "%action%"=="--build" pause
exit /b 1
