[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$Exe, [string]$Screens)
$ErrorActionPreference='Stop'
if (![Environment]::Is64BitProcess -or [Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {throw 'Use 64-bit Windows PowerShell with -STA.'}
$inputExe=(Resolve-Path -LiteralPath $Exe).ProviderPath
$fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $fx csc.exe
$base=[IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$token='WeirTests-'+[Guid]::NewGuid().ToString('N')
$root=Join-Path $base $token
New-Item -ItemType Directory -Path $root | Out-Null
$junction=Join-Path $root 'Alias'
try {
    $copy=Join-Path $root LXLaunchWeir.exe
    Copy-Item -LiteralPath $inputExe -Destination $copy
    if((Get-FileHash -LiteralPath $inputExe).Hash -ne (Get-FileHash -LiteralPath $copy).Hash){throw 'Copy differs'}
    Add-Type -AssemblyName System.Drawing
    $sample='using System.IO; class Fixture { static void Main(){ File.WriteAllText(Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory,"ran.flag"),"unexpected"); } }'
    [IO.File]::WriteAllText((Join-Path $root 'Sample.cs'),$sample)
    $index=0
    foreach($name in 'Leafpad','Lens','Chime','Quartz'){
        $bmp=New-Object Drawing.Bitmap 48,48
        $g=[Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode='AntiAlias'
        $g.FillEllipse([Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml(@('#00866F','#3665C8','#A44F25','#7651AD')[$index])),1,1,46,46)
        $pen=[Drawing.Pen]::new([Drawing.Color]::White,3)
        switch($index) {
          0 {$g.DrawRectangle($pen,15,12,18,24); $g.DrawLine($pen,20,20,28,20); $g.DrawLine($pen,20,26,28,26)}
          1 {$g.DrawEllipse($pen,12,12,18,18); $g.DrawLine($pen,28,28,36,36)}
          2 {foreach($i in 0..4){$h=@(4,8,12,7,4)[$i]; $g.DrawLine($pen,12+$i*6,24-$h,12+$i*6,24+$h)}}
          3 {$g.DrawPolygon($pen,[Drawing.Point[]]@([Drawing.Point]::new(24,10),[Drawing.Point]::new(36,24),[Drawing.Point]::new(24,38),[Drawing.Point]::new(12,24)))}
        }
        $iconPath=Join-Path $root "$name.ico"
        $out=[IO.File]::Create($iconPath)
        $png=[IO.MemoryStream]::new()
        $bmp.Save($png,[Drawing.Imaging.ImageFormat]::Png)
        $writer=[IO.BinaryWriter]::new($out)
        $writer.Write([byte[]](0,0,1,0,1,0,48,48,0,0,1,0,32,0))
        $writer.Write([int]$png.Length)
        $writer.Write([int]22)
        $writer.Write($png.ToArray())
        $writer.Dispose(); $png.Dispose(); $g.Dispose(); $bmp.Dispose(); $pen.Dispose()
        & $compiler /nologo /target:winexe /platform:x64 "/win32icon:$iconPath" "/out:$root\$name.exe" "$root\Sample.cs"
        if($LASTEXITCODE){throw 'Fixture failed to compile'}
        $index++
    }
    $ref=@('PresentationFramework','PresentationCore','WindowsBase','System.Xaml','UIAutomationProvider','UIAutomationTypes')|ForEach-Object {
        if(Test-Path "$fx\WPF\$_.dll"){"/r:$fx\WPF\$_.dll"}else{"/r:$fx\$_.dll"}
    }
    & $compiler /nologo /platform:x64 /codepage:65001 /target:winexe "/out:$root\Check.exe" "/r:$copy" @ref "$PSScriptRoot\Check.cs"
    if($LASTEXITCODE){throw 'Tests failed to compile'}
    New-Item -ItemType Directory -Path "$root\Library" | Out-Null
    New-Item -ItemType Junction -Path $junction -Target "$root\Library" | Out-Null
    Add-Type -Path "$PSScriptRoot\Private.cs"
    $code=[PrivateScreen]::Run($root)
    if(Test-Path "$root\result.log"){Get-Content "$root\result.log" -Encoding UTF8}
    if($code -ne 0){throw "Test process failed ($code)"}
    if($Screens){
        [void][IO.Directory]::CreateDirectory($Screens)
        foreach($file in 'en.png','action.png','zh.png'){Copy-Item -LiteralPath "$root\$file" -Destination (Join-Path $Screens $file)}
    }
    Write-Output 'PASS  Windows x64 | private desktop | released assembly'
} finally {
    $actual=(Get-Item -LiteralPath $root -Force).FullName
    if($actual -ne [IO.Path]::GetFullPath((Join-Path $base $token)) -or (Get-Item -LiteralPath $actual -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected temporary path'}
    if([IO.Directory]::Exists($junction)){[IO.Directory]::Delete($junction)}
    Remove-Item -LiteralPath $actual -Recurse -Force
}
