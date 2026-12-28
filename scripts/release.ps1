param([string]$Wix = 'wix', [string]$Photo)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    & ./scripts/model.ps1
    $version = ([xml](Get-Content Orbit.csproj -Raw)).Project.PropertyGroup.Version
    $out = Join-Path $PWD 'artifacts'
    $run = Join-Path $out ([guid]::NewGuid().ToString('N'))
    $publish = Join-Path $run 'publish'
    $payload = Join-Path $run 'portable'
    New-Item -ItemType Directory -Path $payload -Force | Out-Null
    dotnet restore Orbit.csproj --locked-mode
    if ($LASTEXITCODE) { throw 'Restore failed.' }
    dotnet publish Orbit.csproj --no-restore -c Release -o $publish
    if ($LASTEXITCODE) { throw 'Publish failed.' }

    Copy-Item "$publish/Orbit.exe" $payload
    Copy-Item LICENSE "$payload/LICENSE.txt"
    $notices = @('THIRD-PARTY.md','licenses/Lucide-LICENSE.txt','licenses/ISNet-LICENSE.txt','licenses/SkiaSharp-LICENSE.txt',
        'licenses/Skia-Notices.txt','licenses/ONNXRuntime-LICENSE.txt','licenses/ONNXRuntime-NOTICES.txt',
        'licenses/PDFsharp-LICENSE.txt','licenses/Microsoft-Extensions-LICENSE.txt','licenses/PDFium-NOTICES.txt')
    $dotnet = Split-Path (Get-Command dotnet.exe).Source
    $notices += @("$dotnet/LICENSE.txt","$dotnet/ThirdPartyNotices.txt")
    $text = foreach ($file in $notices) {
        (Split-Path $file -Leaf)
        [IO.File]::ReadAllText((Resolve-Path $file).Path)
    }
    [IO.File]::WriteAllText("$payload/ThirdPartyNotices.txt", ($text -join [Environment]::NewLine))
    $testArgs = @('--check', ('"' + $run + '\checks"'))
    if ($Photo) { $testArgs += ('"' + (Resolve-Path $Photo).Path + '"') }
    $test = Start-Process "$payload/Orbit.exe" -ArgumentList $testArgs -WindowStyle Hidden -PassThru -Wait
    if ($test.ExitCode) {
        if (Test-Path "$run/checks/checks.txt") {
            Get-Content "$run/checks/checks.txt" -Encoding utf8 -Tail 18 | Write-Output
        }
        throw "Checks failed (exit $($test.ExitCode)). See $run/checks/checks.txt"
    }
    Write-Output "Passed $((Get-Content "$run/checks/checks.txt").Count) checks."

    $msi = "$out/Orbit-Setup-x64.msi"
    $zip = "$out/Orbit-Portable-x64.zip"
    & $Wix build installer/Orbit.wxs -arch x64 -d "Version=$version" -d "Payload=$payload" -intermediateFolder "$run/wix" -o $msi
    if ($LASTEXITCODE) { throw 'Installer build failed.' }
    Compress-Archive -Path "$payload/*" -DestinationPath $zip -Force -CompressionLevel Optimal
    Get-FileHash $msi,$zip -Algorithm SHA256 | ForEach-Object {
        $_.Hash.ToLowerInvariant() + '  ' + (Split-Path $_.Path -Leaf)
    } | Set-Content "$out/SHA256SUMS.txt" -Encoding ascii
    Write-Output "Orbit $version in $out"
} finally {
    Pop-Location
}
