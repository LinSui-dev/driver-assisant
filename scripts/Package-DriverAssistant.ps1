$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if(Test-Path .tooling/sdk/dotnet.exe){
    $env:DOTNET_ROOT="$PWD\.tooling\sdk"
    $env:Path="$env:DOTNET_ROOT;$env:Path"
}
New-Item -Type Directory -Force dist,.tooling | Out-Null
if(!(Test-Path .tooling/nsis/makensis.exe)){
    curl.exe -fsSL https://github.com/electron-userland/electron-builder-binaries/releases/download/nsis-3.0.4.1/nsis-3.0.4.1.7z -o .tooling/nsis.7z
    if((Get-FileHash .tooling/nsis.7z).Hash -ne '9877DF902530F96357D13A7A31AE2B9DF67F48B11FFC9A1700A7C961574EC5FA'){throw 'NSIS hash mismatch'}
    New-Item -Type Directory -Force .tooling/nsis | Out-Null
    tar.exe -xf .tooling/nsis.7z -C .tooling/nsis
    if($LASTEXITCODE){throw 'extract NSIS'}
}
if(Test-Path .tooling/publish){
    Move-Item -LiteralPath .tooling/publish -Destination (Join-Path .tooling ("previous-"+[guid]::NewGuid()))
}
dotnet publish src/DriverAssistant -c Release -r win-x64 --self-contained true -o .tooling/publish -p:DebugType=None -p:DebugSymbols=false -p:SatelliteResourceLanguages=zh-Hans -m:1
if($LASTEXITCODE){throw 'publish failed'}
Copy-Item LICENSE .tooling/publish/LICENSE.txt
Copy-Item docs/DriverAssistant.md .tooling/publish/README.md
$base=(Resolve-Path .tooling/publish).Path
$items=Get-ChildItem .tooling/publish -Recurse | Sort-Object FullName -Descending
$items | ForEach-Object {
    $verb=if($_.PSIsContainer){'RMDir'}else{'Delete'}
    $verb+' "$INSTDIR\'+$_.FullName.Substring($base.Length+1)+'"'
} | Set-Content .tooling/remove-files.nsh -Encoding utf8
& .tooling/nsis/makensis.exe /V2 scripts/DriverAssistant.nsi
if($LASTEXITCODE){throw 'NSIS failed'}
tar.exe -a -cf dist/DriverAssistant-Portable-x64.zip -C .tooling/publish .
if($LASTEXITCODE){throw 'ZIP failed'}
$direct=Join-Path $PWD 'dist\DriverAssistant'
if(Test-Path -LiteralPath $direct){
    if(!(Test-Path -LiteralPath "$direct\DriverAssistant.exe") -or
        ((Get-Item -LiteralPath $direct).Attributes -band [IO.FileAttributes]::ReparsePoint)){
        throw 'Unexpected output folder'
    }
    Move-Item -LiteralPath $direct -Destination (Join-Path .tooling ("previous-app-"+[guid]::NewGuid()))
}
Copy-Item -LiteralPath .tooling/publish -Destination $direct -Recurse
Get-FileHash dist/DriverAssistant-Setup-x64.exe,dist/DriverAssistant-Portable-x64.zip | ForEach-Object {$_.Hash+'  '+[IO.Path]::GetFileName($_.Path)} | Set-Content dist/SHA256SUMS.txt -Encoding ascii
