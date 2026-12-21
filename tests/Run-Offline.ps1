# Run from the repository root on Windows:
# powershell -NoProfile -File .\tests\Run-Offline.ps1
# No installation, Codex process, account or network connection is needed.
[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The .NET Framework 4.8 x64 compiler is required.'
}

# Patch only the temporary build. Fail closed if a test seam changes upstream.
function Set-TestSeam([string]$source, [string]$needle, [string]$replacement) {
    if ([regex]::Matches($source, [regex]::Escape($needle)).Count -ne 1) {
        throw "Expected exactly one isolation point: $needle"
    }
    return $source.Replace($needle, $replacement)
}

$code = [IO.File]::ReadAllText((Join-Path (Split-Path -Parent $PSScriptRoot) 'Hub.cs'))
$code = Set-TestSeam $code 'static Preferences prefs=Preferences.Load();' 'static Preferences prefs=new Preferences();'
$code = Set-TestSeam $code 'Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)' 'Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings")'
$code = Set-TestSeam $code 'Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)' 'Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"profile")'
# Offline.cs supplies cli() and runs the mock stdio server in this same test executable.
$code = Set-TestSeam $code 'static string cli(){' 'static string UnusedInstalledCli(){'
# Keep diagnostic details inside the synthetic test client. The public app still
# suppresses any output from real account processes.
$code = Set-TestSeam $code 'c.child.ErrorDataReceived += delegate { };' 'c.child.ErrorDataReceived += (s,e) => { if(e.Data != null) Console.Error.WriteLine(e.Data); };'
$code = Set-TestSeam $code 'catch { throw new ChatReadError("读取失败，请检查来源实例的登录状态后刷新。"); }' 'catch (Exception ex) { throw new Exception("Mock reader failed", ex); }'

$parent = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$name = 'PaneDeck-test-' + [guid]::NewGuid().ToString('N')
$stage = [IO.Path]::Combine($parent, $name)
$directory = New-Item -Path $stage -ItemType Directory -ErrorAction Stop
try {
    $copy = Join-Path $stage 'Hub.Offline.cs'
    $exe = Join-Path $stage 'Offline.exe'
    [IO.File]::WriteAllText($copy, $code, [Text.UTF8Encoding]::new($true))
    $test = Join-Path $PSScriptRoot 'Offline.cs'
    $build = @(
        '/nologo', '/target:exe', '/platform:x64', '/codepage:65001', '/define:PANEDECK_OFFLINE', '/main:Offline',
        '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll', '/r:System.Web.dll',
        '/r:System.Management.dll', '/r:System.Security.dll', '/r:Microsoft.CSharp.dll', "/out:$exe", $copy, $test
    )
    & $compiler @build
    if ($LASTEXITCODE -ne 0) { throw 'Offline test build failed.' }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Offline regression failed.' }
} finally {
    $resolved = Get-Item -LiteralPath $directory.FullName -Force
    if ($resolved.Parent.FullName.TrimEnd('\') -ne $parent.TrimEnd('\') -or $resolved.Name -ne $name -or
        ($resolved.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Could not verify the temporary directory. Cleanup skipped.'
    }
    Remove-Item -LiteralPath $resolved.FullName -Recurse -Force
}
