[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
if(![Environment]::Is64BitProcess -or [Threading.Thread]::CurrentThread.ApartmentState -ne 'STA'){throw 'Use x64 Windows PowerShell with -STA.'}
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$dest=Join-Path $PSScriptRoot 'bin'
$obj=Join-Path $PSScriptRoot 'obj'
[void][IO.Directory]::CreateDirectory($dest)
[void][IO.Directory]::CreateDirectory($obj)
# Rasterize this project's solid SVG paths at each native ICO size.
[xml]$svg=Get-Content -LiteralPath "$PSScriptRoot\icon.svg" -Raw -Encoding UTF8
$sizes=16,24,32,48,64,128,256
$images=@()
foreach($size in $sizes) {
    $visual=New-Object Windows.Media.DrawingVisual
    $dc=$visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size/128.0,$size/128.0))
    foreach($path in $svg.svg.path) {
        $dc.DrawGeometry([Windows.Media.Brush]$path.fill,$null,[Windows.Media.Geometry]::Parse($path.d))
    }
    $dc.Pop(); $dc.Close()
    $bm=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bm.Render($visual)
    $png=New-Object Windows.Media.Imaging.PngBitmapEncoder
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bm))
    $mem=New-Object IO.MemoryStream
    $png.Save($mem)
    $images+=,($mem.ToArray())
    $mem.Dispose()
}
$ico=Join-Path $obj 'Weir.ico'
$writer=[IO.BinaryWriter]::new([IO.File]::Create($ico))
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    for($i=0;$i -lt $sizes.Count;$i++){
        $size=[byte]($sizes[$i]%256)
        $writer.Write($size); $writer.Write($size); $writer.Write([uint16]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([int]$images[$i].Length); $writer.Write([int]$offset)
        $offset+=$images[$i].Length
    }
    foreach($image in $images){$writer.Write([byte[]]$image)}
} finally {$writer.Dispose()}
$references=@('WindowsBase','PresentationCore','PresentationFramework','System.Xaml','System.Security','System.Drawing','System.Web.Extensions')|ForEach-Object {
    if(Test-Path "$fx\WPF\$_.dll"){"/r:$fx\WPF\$_.dll"}else{"/r:$fx\$_.dll"}
}
$sources=(Get-ChildItem -LiteralPath "$PSScriptRoot\src" -Filter '*.cs' -File).FullName
& "$fx\csc.exe" /nologo /noconfig /target:winexe /platform:x64 /optimize+ /warnaserror+ /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Xml.dll @references "/win32icon:$ico" "/resource:$ico,Weir.ico" "/resource:$PSScriptRoot\icon.svg,icon.svg" "/resource:$PSScriptRoot\src\messages.json,messages.json" "/resource:$PSScriptRoot\src\Shell.xaml,Shell.xaml" "/out:$dest\LXLaunchWeir.exe" $sources
if($LASTEXITCODE){throw 'Compilation failed'}
Write-Output 'Built bin\LXLaunchWeir.exe'
