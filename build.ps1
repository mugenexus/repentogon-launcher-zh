$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $csc)) {
    throw "csc.exe not found at $csc"
}
$out = Join-Path $PSScriptRoot 'REPENTOGONLauncherZH.exe'
$src = Join-Path $PSScriptRoot 'Launcher.cs'
& $csc /nologo /target:winexe /optimize+ "/out:$out" `
    /reference:System.Web.Extensions.dll `
    /reference:System.Windows.Forms.dll `
    $src
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Output "Built $out"
