param(
    [string]$SdkPath = (Join-Path $PSScriptRoot '..\extern\webview2'),
    [string]$OutputPath = (Join-Path $PSScriptRoot 'release')
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$SdkPath = (Resolve-Path -LiteralPath $SdkPath).Path
$managed = Join-Path $SdkPath 'lib\net462'
$native = Join-Path $SdkPath 'runtimes\win-x64\native\WebView2Loader.dll'
$core = Join-Path $managed 'Microsoft.Web.WebView2.Core.dll'
$forms = Join-Path $managed 'Microsoft.Web.WebView2.WinForms.dll'
$null = New-Item -ItemType Directory -Path $OutputPath -Force
$OutputPath = (Resolve-Path -LiteralPath $OutputPath).Path
$executable = Join-Path $OutputPath 'GGamer.exe'
$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'host') -Filter '*.cs').FullName
$manifest = Join-Path $PSScriptRoot 'host\app.manifest'
$appIcon = Join-Path $PSScriptRoot 'host\GGamer.ico'
$payload = Join-Path $OutputPath ('.GGamer-' + [guid]::NewGuid().ToString('N') + '.zip')
try {
    $assets = @(
        $core, $forms, $native,
        (Join-Path $SdkPath 'LICENSE.txt'),
        (Join-Path $SdkPath 'NOTICE.txt'),
        (Join-Path $PSScriptRoot 'ui')
    )
    $toolAssets = Join-Path $PSScriptRoot 'tools'
    & (Join-Path $PSScriptRoot 'RestoreTools.ps1')
    $assets += $toolAssets
    Compress-Archive -LiteralPath $assets -DestinationPath $payload
    & $compiler /nologo /platform:x64 /optimize+ /target:winexe /codepage:65001 "/win32manifest:$manifest" "/win32icon:$appIcon" "/out:$executable" "/resource:$payload,GGamer.Payload.zip" "/reference:$core" "/reference:$forms" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /reference:System.Net.Http.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:Microsoft.VisualBasic.dll $sources
    if ($LASTEXITCODE -ne 0) { throw "GGamer 编译失败（$LASTEXITCODE）。" }
} finally {
    if (Test-Path -LiteralPath $payload) { Remove-Item -LiteralPath $payload }
}
