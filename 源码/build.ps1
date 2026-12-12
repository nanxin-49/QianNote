param([switch]$Test)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $lib = 'vendor\ICSharpCode.AvalonEdit.dll'
    if ((Get-FileHash $lib).Hash -ne 'B0032716709359F7361D5A2DDC8E2AD457A1448A093FB4900E0336312B0A10C7') { throw 'Unexpected AvalonEdit DLL' }
    $iconFile = Join-Path ([IO.Path]::GetTempPath()) ("Note-" + [guid]::NewGuid().ToString('N') + ".ico")
    Add-Type -AssemblyName System.Drawing
    $bmp = [Drawing.Bitmap]::new(64,64)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $ink = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(24,33,41))
    $signal = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(50,214,250))
    $g.FillRectangle($ink,1,1,62,62)
    $g.FillRectangle($signal,1,57,46,6)
    $g.DrawRectangle([Drawing.Pens]::LightSlateGray,1,1,62,62)
    $g.TranslateTransform(10,9)
    $g.ScaleTransform(1.32,1.32)
    foreach ($points in @('0,30 17,0 21,7 9,30','14,30 23,14 32,30 25,30 23,26 21,30','24,0 33,0 28,8')) {
        [Drawing.Point[]]$vertices = $points.Split(' ') | ForEach-Object {
            $x,$y = $_.Split(',')
            [Drawing.Point]::new([int]$x,[int]$y)
        }
        $g.FillPolygon([Drawing.Brushes]::White,$vertices)
    }
    $ink.Dispose()
    $signal.Dispose()
    $icon = [Drawing.Icon]::FromHandle($bmp.GetHicon())
    $file = [IO.File]::Create($iconFile)
    $icon.Save($file)
    $file.Dispose()
    $g.Dispose()
    $bmp.Dispose()
    $opts = @('/nologo','/codepage:65001','/optimize+','/platform:x64',"/win32icon:$iconFile",
        "/lib:$framework\WPF",'/r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll',
        "/r:$lib","/resource:$lib,Editor.dll",'/resource:src\Note.xaml,Note.xaml','/resource:THIRD-PARTY.txt,Notices.txt')
    if ($Test) {
        New-Item -ItemType Directory -Force -Path bin | Out-Null
        & "$framework\csc.exe" @opts /target:exe /out:bin\NoteTests.exe /main:QianNote.Tests src\*.cs tests\*.cs
        if ($LASTEXITCODE) { throw 'Test build failed' }
        & .\bin\NoteTests.exe
        if ($LASTEXITCODE) { throw 'Tests failed' }
    } else {
        $output = Join-Path (Split-Path -Parent $PSScriptRoot) '随手记.exe'
        & "$framework\csc.exe" @opts /target:winexe "/out:$output" src\*.cs
        if ($LASTEXITCODE) { throw 'Build failed' }
        $package = Join-Path (Split-Path -Parent $PSScriptRoot) '随手记-Windows.zip'
        Compress-Archive -LiteralPath $output,'..\使用说明.txt','THIRD-PARTY.txt' -DestinationPath $package -Force
        Get-Item -LiteralPath $output,$package | Select-Object FullName,Length
    }
} finally {
    if ($iconFile -and (Test-Path -LiteralPath $iconFile)) { Remove-Item -LiteralPath $iconFile }
    Pop-Location
}
