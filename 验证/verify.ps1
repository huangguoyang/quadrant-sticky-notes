param([string]$BuildDirectory = '构建-v2')
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$exe = Join-Path (Join-Path $PSScriptRoot ('..\' + $BuildDirectory)) '四象限便利贴.exe'
Copy-Item -LiteralPath $exe -Destination (Join-Path $PSScriptRoot '四象限便利贴.exe') -Force
$references = @($exe,(Join-Path $framework 'System.Web.Extensions.dll'),(Join-Path $framework 'System.Xaml.dll'),(Join-Path $framework 'WPF\WindowsBase.dll'),(Join-Path $framework 'WPF\PresentationCore.dll'),(Join-Path $framework 'WPF\PresentationFramework.dll'))
foreach ($name in @('V2Tests','RenderPreview')) {
    $arguments = @('/nologo','/target:exe','/utf8output',('/out:' + (Join-Path $PSScriptRoot ($name + '.exe'))))
    foreach ($reference in $references) { $arguments += '/reference:' + $reference }
    $arguments += Join-Path $PSScriptRoot ($name + '.cs')
    & $compiler @arguments
    if ($LASTEXITCODE -ne 0) { throw ('Failed to compile ' + $name) }
}
& (Join-Path $PSScriptRoot 'V2Tests.exe') $PSScriptRoot
if ($LASTEXITCODE -ne 0) { throw 'V2 tests failed' }
& (Join-Path $PSScriptRoot 'RenderPreview.exe') $PSScriptRoot 740 610 1.5 (Join-Path $PSScriptRoot '..\界面预览-v2.png')
if ($LASTEXITCODE -ne 0) { throw 'Preview render failed' }
& (Join-Path $PSScriptRoot 'RenderPreview.exe') $PSScriptRoot 560 460 1.5 (Join-Path $PSScriptRoot '最小窗口预览-v2.png')
if ($LASTEXITCODE -ne 0) { throw 'Minimum-size render failed' }
