param([switch]$VersionTests)
$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
$net="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"
$refs=@("/r:$net/WPF/PresentationFramework.dll","/r:$net/WPF/PresentationCore.dll","/r:$net/WPF/WindowsBase.dll","/r:System.Xaml.dll")
$target=if($VersionTests){@("/target:exe","/out:VersionTests.exe","/main:VersionTests",".github\VersionTests.cs")}else{@("/target:winexe","/out:FluentIcons.exe")}
& "$net/csc.exe" /nologo /platform:x64 /win32icon:App.ico  @target @refs Versions.cs Community.cs IconQuality.cs LibraryPath.cs DesignPrompts.cs /resource:Design\Common.md,Design.Common /resource:Design\Software.md,Design.Software /resource:Design\Game.md,Design.Game /resource:Design\Gemini.md,Design.Gemini Studio.cs Engine.cs Design.cs Sync.cs Public.cs Store.cs Special.cs AI.cs  /r:System.Net.Http.dll /r:System.Web.Extensions.dll Render.cs GameSR.cs ApiSettings.cs /r:System.Security.dll /r:System.Drawing.dll
if ($LASTEXITCODE -ne 0) {throw "Compilation failed"}
} finally {Pop-Location}
