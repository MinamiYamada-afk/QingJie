param([switch]$Test,[switch]$BuildSmoke,[switch]$Portable)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fx 'csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'Requires Windows & .NET Framework 4.8 (x64)'}
foreach($dir in 'release','build'){[void][System.IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot $dir))}
$common=@('/nologo','/utf8output','/codepage:65001','/optimize+','/platform:x64','/r:System.Drawing.dll','/r:System.Windows.Forms.dll')
& $csc $common /out:build\MakeIcon.exe tests\MakeIcon.cs
if($LASTEXITCODE -ne 0){throw 'Icon compile failed'}
& .\build\MakeIcon.exe src\AppIcon.png build\app.ico
if($LASTEXITCODE -ne 0){throw 'Icon failed'}
$refs='Foundation','Graphics','Media','Globalization','Storage','AI' | ForEach-Object {"/r:$env:WINDIR\System32\WinMetadata\Windows.$_.winmd"}
$flags=$common+$refs+@('/r:System.Runtime.dll','/r:System.Runtime.WindowsRuntime.dll','/r:System.Runtime.InteropServices.WindowsRuntime.dll','/r:lib\zxing.dll','/resource:lib\zxing.dll,zxing.dll','/resource:lib\Apache-2.0.txt,Apache.txt','/win32manifest:src\App.manifest','/win32icon:build\app.ico')
$flags+=@('/r:System.Web.Extensions.dll','/r:lib\Microsoft.Web.WebView2.Core.dll','/resource:lib\Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Core.dll')
$flags+='/resource:build\app.ico,QingJie.ico'
foreach($file in (Get-Content -LiteralPath .\lib\models.json -Raw | ConvertFrom-Json)){
    $check=Get-FileHash -LiteralPath (Join-Path 'lib\language' $file.name) -Algorithm SHA256
    if($check.Hash -ne $file.sha256){throw ('Invalid translation model: '+$file.name)}
}
foreach($asset in (Get-ChildItem -File -Path 'lib\language\*','lib\WebView2Loader.dll','src\translation.html','src\translation.js')){
    $type=if($Portable -and $asset.Extension -in '.bin','.spm'){'/linkresource:'}else{'/resource:'}
    $flags+=$type+$asset.FullName+',offline.'+$asset.Name
}
foreach($notice in 'MPL-2.0.txt','WebView2-LICENSE.txt','WebView2-NOTICE.txt'){
    $flags+='/resource:lib\'+$notice+','+$notice
}
$flags+='/resource:THIRD-PARTY.md,Notices.txt'
$flags+='/resource:src\stickers.bin,stickers.bin'
# This specific opset-14 graph uses no IR 10 extensions. Windows ML on Windows 11
# accepts up to IR 9. Only lower the version tag of the verified build copy.
$ocr='lib\ch_PP-OCRv5_rec_mobile.onnx'
if((Get-FileHash -LiteralPath $ocr -Algorithm SHA256).Hash -ne '5825fc7ebf84ae7a412be049820b4d86d77620f204a041697b0494669b1742c5'){throw 'Invalid OCR model'}
$graph=[IO.File]::ReadAllBytes((Join-Path $PSScriptRoot $ocr))
if($graph[0] -ne 8 -or $graph[1] -ne 10){throw 'Unexpected ONNX header'}
$graph[1]=9
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'build\ocr.onnx'),$graph)
$flags+='/resource:build\ocr.onnx,ocr.onnx'
$exe='release\'+[char]0x8f7b+[char]0x622a+'.exe'
if($Portable){
    $dir=Join-Path $PSScriptRoot 'build\portable'
    [void][IO.Directory]::CreateDirectory($dir)
    Copy-Item -Path 'lib\language\*.bin','lib\language\*.spm','release\*.txt' -Destination $dir -Force
    $exe=Join-Path $dir ([IO.Path]::GetFileName($exe))
}
& $csc $flags /target:winexe "/out:$exe" /main:QingJie.Program src\*.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
if($Portable -and ($Test -or $BuildSmoke)){
    Copy-Item -Path 'lib\language\*.bin','lib\language\*.spm' -Destination 'build' -Force
}
if($BuildSmoke){
    & $csc $flags /target:exe /out:build\DesktopSmoke.exe /main:QingJie.DesktopSmoke src\*.cs tests\DesktopSmoke.cs tests\ScrollSmoke.cs
    if($LASTEXITCODE -ne 0){throw 'Smoke test compile failed'}
}
if($Test) {
    & $csc $flags /target:exe /out:build\Tests.exe /main:QingJie.Tests src\*.cs tests\Tests.cs tests\TranslationTests.cs tests\LongCaptureTests.cs tests\FeatureTests.cs tests\QualityTests.cs tests\BugRegressionTests.cs tests\InteractionTests.cs tests\OcrBenchmark.cs
    if($LASTEXITCODE -ne 0){throw 'Test compile failed'}
    & .\build\Tests.exe
    if($LASTEXITCODE -ne 0){throw 'Failed tests'}
}
Get-Item -LiteralPath $exe | Select-Object FullName,Length,LastWriteTime
