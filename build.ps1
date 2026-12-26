param([switch]$Test,[switch]$FlowTest,[switch]$Preview,[string]$Previous09,[string]$Previous10,[string]$Previous11,[string]$Previous12,[string]$Previous13,[string]$Previous14,[string]$Previous15)
$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
foreach($dir in @('build','out','docs')){
 if(!(Test-Path -LiteralPath $dir)){ $null=New-Item -Path $dir -ItemType Directory }
}
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fx 'csc.exe'
$flags=@('/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Drawing.dll','/r:System.Xaml.dll',"/r:$fx\System.Runtime.dll","/r:$fx\System.Runtime.WindowsRuntime.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\WindowsBase.dll")
$flags+="/r:$fx\System.Runtime.InteropServices.WindowsRuntime.dll"
foreach($name in @('Foundation','Globalization','Graphics','Storage','Media')){
 $flags+="/r:$env:WINDIR\System32\WinMetadata\Windows.$name.winmd"
}
function Build-Sonar {
 & $csc @flags @args
 if($LASTEXITCODE -ne 0){throw 'Compile error'}
}
# The browser and the Windows window share the same local artwork.
$panelText=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src\Panel.html'))
$artPaths=[regex]::Matches($panelText,'assets/(?:[0-9]{8}|realms)\.(png|webp)') | ForEach-Object { $_.Value } | Sort-Object -Unique
$images=foreach ($name in $artPaths) {
 $source=Join-Path 'src' $name
 if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing art: $name" }
 "/resource:$source,$name"
}
# Setup needs only the top illustration. It also embeds the tracker as an unmodified file.
. {
 Add-Type -AssemblyName PresentationCore
 $source=[System.Windows.Media.Imaging.BitmapImage]::new()
 $source.BeginInit()
 $source.CacheOption=[System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad
 $source.UriSource=[uri](Resolve-Path -LiteralPath 'src\assets\realms.png').Path
 $source.EndInit()
 $bounds=[System.Windows.Int32Rect]::new(0,0,$source.PixelWidth,340)
 $banner=[System.Windows.Media.Imaging.CroppedBitmap]::new($source,$bounds)
 $encoder=[System.Windows.Media.Imaging.PngBitmapEncoder]::new()
 $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($banner))
 $asset=[System.IO.File]::Create((Join-Path $PSScriptRoot 'build\Apostle.png'))
 try{$encoder.Save($asset)}finally{$asset.Dispose()}
}
$core=@('src\Core.cs','src\Costs.cs','src\Party.cs')
$main=$core+@('src\Style.cs','src\Meter.cs','src\RepairTracking.cs','src\Optics.cs','src\WindowCapture.cs','src\Main.cs','src\Session.cs','src\Pages.cs','src\Farm.cs','src\LocalPanel.cs','/r:System.Web.Extensions.dll','/resource:src\Panel.html,Panel.html')
Build-Sonar '/out:build\Art.exe' 'src\Style.cs' 'tests\Art.cs'
& .\build\Art.exe
if($LASTEXITCODE -ne 0){throw 'Icon error'}
$gui=@('/target:winexe','/win32icon:build\Sonar.ico','/win32manifest:app.manifest')
$main+=@('src\QuickPeek.cs','/r:System.Windows.Forms.dll')
Build-Sonar @images @gui '/out:out\SonarItemTakip.exe' @main
Build-Sonar @gui '/resource:build\Apostle.png,Apostle' '/out:out\SonarItemTakip-Setup.exe' '/resource:out\SonarItemTakip.exe,Tracker' 'src\Style.cs' 'src\Setup.cs'
if($Test){
 Build-Sonar '/out:build\WindowCaptureTests.exe' 'src\WindowCapture.cs' 'tests\WindowCaptureTests.cs'
 & .\build\WindowCaptureTests.exe
 if($LASTEXITCODE -ne 0){throw 'Window capture tests failed'}
 Build-Sonar @images '/out:build\LocalPanelTests.exe' @core '/r:System.Web.Extensions.dll' '/resource:src\Panel.html,Panel.html' 'src\LocalPanel.cs' 'tests\LocalPanelTests.cs'
 & .\build\LocalPanelTests.exe
 if($LASTEXITCODE -ne 0){throw 'Local panel tests failed'}
 Build-Sonar '/out:build\CoreTests.exe' @core 'tests\CoreTests.cs'
 & .\build\CoreTests.exe
 if($LASTEXITCODE -ne 0){throw 'Core tests failed'}
 Build-Sonar '/out:build\PartyRegressionTests.exe' @core 'tests\PartyRegressionTests.cs'
 & .\build\PartyRegressionTests.exe
 if($LASTEXITCODE -ne 0){throw 'Party tests failed'}
 Build-Sonar @images '/out:build\PeekTests.exe' '/main:Sonar.PeekTests' @main 'tests\PeekTests.cs'
 & .\build\PeekTests.exe
 if($LASTEXITCODE -ne 0){throw 'Quick view tests failed'}
 Build-Sonar '/out:build\OpticsTests.exe' @core 'src\Optics.cs' 'src\Meter.cs' 'tests\OpticsTests.cs'
 & .\build\OpticsTests.exe
 if($LASTEXITCODE -ne 0){throw 'OCR tests failed'}
 Build-Sonar '/out:build\MeterTests.exe' 'src\Meter.cs' 'tests\MeterTests.cs'
 & .\build\MeterTests.exe
 if($LASTEXITCODE -ne 0){throw 'Meter tests failed'}
 Build-Sonar '/out:build\CostTests.exe' @core 'src\Meter.cs' 'tests\CostTests.cs'
 & .\build\CostTests.exe
 if($LASTEXITCODE -ne 0){throw 'Cost tests failed'}
}
if ($FlowTest) {
 Build-Sonar '/out:build\FlowTests.exe' @core 'src\Optics.cs' 'tests\FlowTests.cs'
 & .\build\FlowTests.exe
 if($LASTEXITCODE -ne 0){throw 'Combat log replay failed'}
}
if ($Previous09 -or $Previous10 -or $Previous11 -or $Previous12 -or $Previous13 -or $Previous14 -or $Previous15) {
 if ($Previous15 -and !$Previous14) {throw 'Provide Previous14 before Previous15.'}
 if ($Previous14 -and !$Previous13) {throw 'Provide Previous13 before Previous14.'}
 if ($Previous13 -and !$Previous12) {throw 'Provide Previous12 before Previous13.'}
 if (!$Previous09 -or !$Previous10) {throw 'Provide both previous release files.'}
 if ($Previous12 -and !$Previous11) {throw 'Provide Previous11 before Previous12.'}
 Build-Sonar '/out:build\UpgradeTests.exe' '/main:Sonar.UpgradeTests' '/resource:out\SonarItemTakip.exe,Tracker' 'src\Style.cs' 'src\Setup.cs' 'tests\UpgradeTests.cs'
 $previous=@($Previous09,$Previous10)
 if ($Previous11) { $previous+=$Previous11 }
 if ($Previous12) { $previous+=$Previous12 }
 if ($Previous13) { $previous+=$Previous13 }
 if ($Previous14) { $previous+=$Previous14 }
 if ($Previous15) { $previous+=$Previous15 }
 & .\build\UpgradeTests.exe @previous
 if($LASTEXITCODE -ne 0){throw 'Upgrade tests failed'}
}
if($Preview){
 Build-Sonar @images '/out:build\Preview.exe' '/main:Sonar.Preview' '/resource:out\SonarItemTakip.exe,Tracker' @main 'src\Setup.cs' 'tests\Preview.cs'
 & .\build\Preview.exe
 if($LASTEXITCODE -ne 0){throw 'Preview failed'}
}
Get-FileHash -LiteralPath 'out\SonarItemTakip.exe','out\SonarItemTakip-Setup.exe' -Algorithm SHA256 | ForEach-Object { $_.Hash.ToLower()+'  '+(Split-Path -Leaf $_.Path) } | Set-Content -Encoding ASCII -LiteralPath 'out\SHA256SUMS.txt'
