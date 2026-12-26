$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319";
$wm="$env:windir\System32\WinMetadata";
$refs=@("/r:$fx\System.Runtime.WindowsRuntime.dll","/r:$fx\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$wm\Windows.Media.winmd","/r:$wm\Windows.Foundation.winmd","/r:$wm\Windows.Storage.winmd","/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\PresentationFramework.dll","/r:System.Xaml.dll","/r:System.Windows.Forms.dll");
$refs+=@(Get-ChildItem "$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\*\System.Runtime.dll","$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.Threading.Tasks\*\System.Threading.Tasks.dll","$env:windir\Microsoft.NET\assembly\GAC_MSIL\System.IO\*\System.IO.dll" | ForEach-Object {"/r:"+$_.FullName});

& "$fx\csc.exe" /nologo /out:Art.exe /r:System.Drawing.dll Art.cs
if($LASTEXITCODE -ne 0){throw 'Icon build failed'}
& .\Art.exe
if($LASTEXITCODE -ne 0){throw 'Icon creation failed'}
& "$fx\csc.exe" /nologo /unsafe /optimize+ /target:winexe /win32icon:Ripple.ico /out:Ripple.exe /res:Ripple.xaml,Ripple.xaml @refs Audio.cs Main.cs Export.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
if($args -contains '-Test'){
    & "$fx\csc.exe" /nologo /unsafe /out:Check.exe @refs Audio.cs Export.cs Check.cs
    if($LASTEXITCODE -ne 0){throw 'Test build failed'}
    & .\Check.exe
    if($LASTEXITCODE -ne 0){throw 'Tests failed'}
}

