[CmdletBinding()]
param(
    [string]$OutDir = (Join-Path $PSScriptRoot 'dist')
)

# Build only from the checked-out source and icons. This never installs or starts
# PaneDeck. The test desktop, temporary compiler files and application are isolated.
$ErrorActionPreference = 'Stop'
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$destination = [IO.Directory]::CreateDirectory($destination).FullName
$file = 'PaneDeck-2.5.0-Setup.exe'
$output = Join-Path $destination $file
$stage = Join-Path $destination ('build-' + [Guid]::NewGuid().ToString('N'))
$null = [IO.Directory]::CreateDirectory($stage)
$candidate = Join-Path $stage $file
$oldTemp = $env:TEMP
$oldTmp = $env:TMP
try {
    $env:TEMP = $stage
    $env:TMP = $stage
    & (Join-Path $PSScriptRoot 'Install.cmd') --build $stage
    if ($LASTEXITCODE -ne 0 -or -not [IO.File]::Exists($candidate)) {
        throw 'PaneDeck compilation failed.'
    }
    $test = Start-Process -FilePath $candidate -WorkingDirectory $stage -ArgumentList '--check' -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode -ne 0) {
        throw "Installer self-test failed with code $($test.ExitCode)."
    }
    if ([IO.File]::Exists($output)) {
        if (([IO.File]::GetAttributes($output) -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw 'Output file is a link. Choose a different output directory.'
        }
        # Windows PowerShell 5.1 converts a null path to an empty string.
        $previous = Join-Path $stage 'previous-setup.bak'
        [IO.File]::Replace($candidate, $output, $previous)
        [IO.File]::Delete($previous)
    } else {
        [IO.File]::Move($candidate, $output)
    }
    Get-FileHash -LiteralPath $output -Algorithm SHA256
} finally {
    $env:TEMP = $oldTemp
    $env:TMP = $oldTmp
    # Never recursively remove a user-supplied path or unexpected files.
    if ([IO.File]::Exists($candidate)) { [IO.File]::Delete($candidate) }
    if ([IO.Directory]::GetFileSystemEntries($stage).Length -eq 0) {
        [IO.Directory]::Delete($stage)
    }
}
