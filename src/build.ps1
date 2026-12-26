param([switch]$Test,[string]$FromRelease)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot)
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$argsList=@('/nologo','/platform:x64','/optimize+','/utf8output','/codepage:65001','/r:System.Web.Extensions.dll','/r:System.Security.dll','/r:System.Management.dll','/resource:src\flags.json,flags','/resource:src\DNS.ps1,dns-script','/resource:src\earth_atmos_2048.jpg,day','/resource:src\earth_clouds_4096.png,clouds','/resource:src\earth_specular_2048.jpg,water','/resource:src\scene.js,scene','/resource:src\extras.js,extras','/resource:src\extra.css,extra','/r:System.Net.Http.dll','/r:Microsoft.Web.WebView2.Core.dll','/r:Microsoft.Web.WebView2.WinForms.dll','/resource:src\index.html,index','/resource:src\app.js,js','/resource:src\app.css,css','/win32icon:src\LiveDPI.ico')
if ($FromRelease) {
    $assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $FromRelease).Path))
    $stream=$assembly.GetManifestResourceStream('public-presets')
    if (!$stream) { throw 'Use the official portable LiveDPI 3.2.0 build.' }
    try {
        $dest=[IO.File]::Create((Join-Path $PWD 'presets.bundle'))
        try { $stream.CopyTo($dest) } finally { $dest.Dispose() }
    } finally { $stream.Dispose() }
}
if (!(Test-Path -LiteralPath 'presets.bundle')) {
    throw 'Missing presets. Use -FromRelease with the path to the official LiveDPI.exe. See src/BUILD.md.'
}
$argsList+='/resource:presets.bundle,public-presets'
if ($Test) { $argsList+='/target:exe','/out:Check.exe','/define:CHECK' }
else { $argsList+='/target:winexe','/out:LiveDPI.exe','/win32manifest:src\LiveDPI.manifest' }
& $compiler @argsList 'src\*.cs'
if ($LASTEXITCODE) {throw 'Build failed'}

