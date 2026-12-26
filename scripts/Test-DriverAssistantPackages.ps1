$ErrorActionPreference='Stop'
$root=Join-Path $PWD ('.tooling\smoke-'+[guid]::NewGuid())
New-Item -Type Directory "$root\portable"|Out-Null
tar.exe -xf dist/DriverAssistant-Portable-x64.zip -C "$root\portable"
if($LASTEXITCODE){throw 'ZIP failed'}
$custom='自定义目录 01\DriverAssistant'
$p=Start-Process -FilePath "$PWD\dist\DriverAssistant-Setup-x64.exe" -ArgumentList "/S /TESTONLY /D=$root\$custom" -PassThru -WindowStyle Hidden -Wait
if($p.ExitCode){throw 'extract failed'}
$orig=(Resolve-Path .tooling/publish).Path
$files=Get-ChildItem $orig -Recurse -File
if(!(Test-Path -LiteralPath "$root\$custom\Uninstall.exe")){throw 'Uninstaller missing'}
foreach($name in 'portable',$custom,'direct'){
    $folder=if($name -eq 'direct'){Join-Path $PWD 'dist\DriverAssistant'}else{Join-Path $root $name}
    foreach($file in $files){
        $copy=Join-Path "$folder" $file.FullName.Substring($orig.Length+1)
        if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash $copy).Hash){throw $copy}
    }
    $p=Start-Process -FilePath "$folder\DriverAssistant.exe" -ArgumentList '--check' -PassThru -WindowStyle Hidden -Wait
    "$name matched $($files.Count) files, check exit=$($p.ExitCode)"
    if($p.ExitCode){throw 'scan failed'}
}
