param([switch]$Tests,[switch]$Probe,[switch]$CheckUI,[switch]$PhoneTests)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$fw="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if(!(Test-Path "$fw\csc.exe")){$fw="$env:windir\Microsoft.NET\Framework\v4.0.30319"}
foreach($d in 'work','dist'){if(!(Test-Path $d)){New-Item -ItemType Directory -Path $d | Out-Null}}
if(!$Probe -and !$Tests){& .\tools\icon.ps1}
$refs=@('System','System.Core','System.Xaml','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Security','Microsoft.CSharp','System.Xml','System.IO.Compression.FileSystem')|ForEach-Object {"/r:$fw\$_.dll"}
$refs+=@('PresentationCore','PresentationFramework','WindowsBase')|ForEach-Object {"/r:$fw\WPF\$_.dll"}
$opts=@('/nologo','/target:winexe','/platform:anycpu','/optimize+','/codepage:65001','/out:dist\ShiQi.exe','/main:ShiQi.App','/win32manifest:tools\app.manifest','/win32icon:work\logo.ico','/resource:work\logo.ico,logo.ico')
if($Tests -or $Probe){$target=if($Probe){'Probe'}else{'Tests'};$opts=@('/nologo','/target:exe','/platform:anycpu','/codepage:65001',"/out:work\$target.exe","/main:ShiQi.$target","tests\$target.cs")}
if($Tests){$opts+='/define:SHIQI_TESTS'}
if($PhoneTests){$opts=@('/nologo','/target:exe','/platform:anycpu','/codepage:65001','/out:work\TestHost.exe','/main:ShiQi.TestHost','tests\TestHost.cs')}
if($CheckUI){$opts=$opts -replace '^/out:.*','/out:work\CheckUI.exe';$opts+='/define:CHECK_UI'}
$web=Join-Path $PWD 'vendor\WebView2'
$dest=if($Tests -or $Probe -or $CheckUI -or $PhoneTests){'work'}else{'dist'}
foreach($file in Get-ChildItem -LiteralPath $web -File -Recurse){
 $rel=$file.FullName.Substring($web.Length+1)
 if($rel -eq 'LICENSE.txt'){$rel='WebView2-LICENSE.txt'}
 $output=Join-Path $PWD $dest $rel
 [void][IO.Directory]::CreateDirectory((Split-Path -Parent $output))
 Copy-Item -LiteralPath $file.FullName -Destination $output -Force
}
$refs+=@("/r:$web\Microsoft.Web.WebView2.Core.dll","/r:$web\Microsoft.Web.WebView2.Wpf.dll","/r:$fw\System.Net.Http.dll")
$opts+='/resource:extension\scheduled.js,schedule.js'
$opts+='/resource:extension\verify.js,verify.js'
$opts+='/resource:extension\cleanup.js,cleanup.js'
$opts+='/resource:extension\chat.js,chat.js'
$opts+='/resource:extension\mutate.js,mutate.js'
$opts+='/resource:..\android\app\src\main\assets\usage.js,usage.js'
& "$fw\csc.exe" @opts @refs src\*.cs
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
if($PhoneTests){& .\work\TestHost.exe --checks;exit $LASTEXITCODE}
if($Tests){& .\work\Tests.exe;exit $LASTEXITCODE}
if($Probe){& .\work\Probe.exe;exit $LASTEXITCODE}
