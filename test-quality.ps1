$ErrorActionPreference="Stop"
Push-Location $PSScriptRoot
try {
    Add-Type -AssemblyName PresentationCore,System.Drawing
    $app=[Reflection.Assembly]::LoadFile((Resolve-Path FluentIcons.exe).Path)
    $qc=$app.GetType("IconQuality")
    $src=$qc.GetMethod("Source")
    function Test-Frame([int]$n,[bool]$empty,[bool]$expectPass) {
        $buf=New-Object byte[] ($n*$n*4)
        if(!$empty){for($i=16;$i -lt $n-16;$i++){for($j=16;$j -lt $n-16;$j++){$buf[4*($i*$n+$j)+3]=255}}}
        $bmp=[Windows.Media.Imaging.BitmapSource]::Create($n,$n,96,96,[Windows.Media.PixelFormats]::Bgra32,$null,$buf,4*$n)
        $passed=$true
        try { $null=$src.Invoke($null,@($bmp,$false)) } catch {if($_.Exception.GetBaseException() -isnot [IO.InvalidDataException]){throw};$passed=$false}
        if($passed -ne $expectPass){throw "Unexpected quality check result"}
    }
    Test-Frame 256 $true $false
    Test-Frame 48 $false $false
    Test-Frame 256 $false $true
    $method=$app.GetType('DesignPrompts').GetMethod('Software',[Type[]]@([string]))
    if(!$method.Invoke($null,@('test')).Contains('88%')){throw "Missing design prompt"}
    $gemMethod=$app.GetType('DesignPrompts').GetMethod('Software',[Type[]]@([string],[bool]))
    if(!$gemMethod.Invoke($null,@('test',$true)).Contains('Gemini')){throw "Missing Gemini prompt"}
    $studio=$app.GetType('Studio')
    $prep=$studio.GetMethod('PrepareAiArt',[Reflection.BindingFlags]'Public,Static')
    $w=256;$solid=New-Object byte[] ($w*$w*4)
    for($y=0;$y -lt $w;$y++){for($x=0;$x -lt $w;$x++){
        $k=4*($y*$w+$x)
        if($x -ge 20 -and $x -lt $w-20 -and $y -ge 20 -and $y -lt $w-20){$solid[$k]=220;$solid[$k+1]=120;$solid[$k+2]=40;$solid[$k+3]=255}
        else{$solid[$k]=255;$solid[$k+1]=255;$solid[$k+2]=255;$solid[$k+3]=255}
    }}
    $solidBmp=[Windows.Media.Imaging.BitmapSource]::Create($w,$w,96,96,[Windows.Media.PixelFormats]::Bgra32,$null,$solid,4*$w)
    $cleaned=$prep.Invoke($null,@($solidBmp,$true,$true))
    $null=$src.Invoke($null,@($cleaned,$false))
    $px=New-Object byte[] 4
    $cleaned.CopyPixels([Windows.Int32Rect]::new(0,0,1,1),$px,4,0)
    if($px[3] -ne 0){throw "Solid background was not removed"}
    $cleaned.CopyPixels([Windows.Int32Rect]::new(128,128,1,1),$px,4,0)
    if($px[3] -ne 255 -or $px[0] -eq 220){throw "Soft palette was not applied"}
    if($app.GetManifestResourceNames() -contains 'GameArt'){throw "Embedded library"}
    Write-Output "Quality tests passed"
}finally{Pop-Location}
