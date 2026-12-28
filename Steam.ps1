param(
    [Parameter(Mandatory=$true)]
    [string]$LocalConfigPath,
    [Parameter(Mandatory=$true)]
    [string]$OfficialLauncher,
    [Parameter(Mandatory=$true)]
    [string]$ZhLauncher,
    [switch]$Undo,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$from = $OfficialLauncher.Replace('\', '\\')
$to = $ZhLauncher.Replace('\', '\\')
if ($Undo) { $from, $to = $to, $from }
$utf8 = [Text.UTF8Encoding]::new($false, $true)

function Get-UpdatedConfig([string]$data) {
    $field = '"LaunchOptions"' + [char]9 + [char]9 + '"\"' + $from + '\" --isaac=%command%"'
    $at = $data.IndexOf($field, [StringComparison]::Ordinal)
    if ($at -lt 0 -or $data.LastIndexOf($field, [StringComparison]::Ordinal) -ne $at) {
        throw 'Launch options changed or not matched. Nothing written.'
    }
    $apps = [regex]::Matches($data.Substring(0, $at), '(?m)^\t{5}"(\d+)"\s*\{')
    if ($apps.Count -eq 0 -or $apps[-1].Groups[1].Value -ne '250900') {
        throw 'Unexpected app section (expected 250900).'
    }
    $data.Replace($field, $field.Replace($from, $to))
}

$log = Join-Path $PSScriptRoot 'steam-status.txt'
try {
    $old = $utf8.GetString([IO.File]::ReadAllBytes($LocalConfigPath))
    $new = Get-UpdatedConfig $old
    if ($new.Replace($to, $from) -cne $old) { throw 'Round-trip failed' }
    if ($Test) { Write-Output 'Verified Steam app 250900'; return }
    if (!(Test-Path -LiteralPath $to.Replace('\\', '\'))) { throw 'Target launcher missing' }

    Set-Content -LiteralPath $log -Value 'Waiting for Steam to exit normally'
    while ($steam = Get-Process -Name steam -ErrorAction SilentlyContinue) { $steam[0].WaitForExit() }

    $old = $utf8.GetString([IO.File]::ReadAllBytes($LocalConfigPath))
    $new = Get-UpdatedConfig $old
    $tmp = $LocalConfigPath + '.' + [guid]::NewGuid() + '.tmp'
    [IO.File]::WriteAllBytes($tmp, $utf8.GetBytes($new))
    try {
        if ((Get-Process -Name steam -ErrorAction SilentlyContinue) -or $old -cne $utf8.GetString([IO.File]::ReadAllBytes($LocalConfigPath))) {
            throw 'Steam restarted or configuration changed'
        }
        [IO.File]::Replace($tmp, $LocalConfigPath, $LocalConfigPath + '.before-launcherzh-' + [DateTime]::Now.Ticks + '.bak')
        if ($utf8.GetString([IO.File]::ReadAllBytes($LocalConfigPath)) -cne $new) { throw 'Verification failed' }
        Set-Content -LiteralPath $log -Value "Verified $to"
    } finally {
        if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp }
    }
} catch {
    Set-Content -LiteralPath $log -Value $_.Exception.Message
    throw
}
