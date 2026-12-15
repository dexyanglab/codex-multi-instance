@echo off
setlocal
set "action=--install"
if /i "%~1"=="--uninstall" set "action=--uninstall"
if /i "%~1"=="--check" set "action=--check"
set "csc=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%csc%" (
  echo Microsoft .NET Framework 4.8 x64 is required.
  goto fail
)
set "stage=%TEMP%\DexHub-%RANDOM%-%RANDOM%-%RANDOM%"
mkdir "%stage%" || goto fail
"%csc%" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /out:"%stage%\Setup.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Management.dll /r:Microsoft.CSharp.dll "%~dp0Hub.cs" "%~dp0Setup.cs"
if errorlevel 1 goto fail
start "" /wait "%stage%\Setup.exe" %action%
set "result=%errorlevel%"
del "%stage%\Setup.exe"
rmdir "%stage%"
if not "%result%"=="0" goto fail
echo OK
exit /b 0
:fail
echo Setup failed.
if /i not "%action%"=="--check" pause
exit /b 1
