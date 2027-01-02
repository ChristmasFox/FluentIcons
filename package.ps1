$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    & ./build.ps1
    $out=New-Item -ItemType Directory -Force -Path bin
    Compress-Archive -Path FluentIcons.exe,Guide.txt,Fluent-Redraw-Guide.md -DestinationPath "$out/FluentIcons-1.0.1-x64.zip" -Force
    if(Test-Path Icons){
        $pack=Join-Path $out ("stage-"+[guid]::NewGuid().ToString("N"))
        New-Item -Type Directory $pack |Out-Null
        try {
        Copy-Item Icons $pack -Recurse
        $manifest=foreach($f in Get-ChildItem "$pack/Icons" -File -Filter *.ico){
            $b=[IO.File]::ReadAllBytes($f.FullName)
            $h=[Security.Cryptography.SHA1]::Create()
            $prefix=[Text.Encoding]::ASCII.GetBytes("blob $($b.Length)`0")
            [void]$h.TransformBlock($prefix,0,$prefix.Length,$prefix,0)
            [void]$h.TransformFinalBlock($b,0,$b.Length)
            [BitConverter]::ToString($h.Hash).Replace("-","").ToLowerInvariant()+" "+$f.BaseName
            $h.Dispose()
        }
        $manifest|Set-Content "$pack/Icons/versions.txt" -Encoding UTF8
        Compress-Archive -Path "$pack/Icons" -DestinationPath "$out/FluentIcons-Library-1.0.1.zip" -Force
        } finally {if((Split-Path $pack -Parent) -eq $out.FullName -and (Split-Path $pack -Leaf) -match "^stage-[a-f0-9]{32}$"){Remove-Item -LiteralPath $pack -Recurse -Force}}
    }
} finally { Pop-Location }
