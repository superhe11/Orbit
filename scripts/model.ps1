$ErrorActionPreference = 'Stop'
$model = Join-Path (Split-Path $PSScriptRoot) 'isnet-general-use.onnx'
$expected = '60920e99c45464f2ba57bee2ad08c919a52bbf852739e96947fbb4358c0d964a'
if (Test-Path -LiteralPath $model) {
    if ((Get-FileHash -LiteralPath $model -Algorithm SHA256).Hash -ne $expected) {
        throw 'Unexpected IS-Net model. Move it out of the project and run this script again.'
    }
    return
}

$url = 'https://github.com/danielgatis/rembg/releases/download/v0.0.0/isnet-general-use.onnx'
$part = "$model.part"
try {
    & curl.exe -fLsS --retry 3 --max-time 600 --proto '=https' --proto-redir '=https' -o $part $url
    if ($LASTEXITCODE -ne 0) { throw 'IS-Net download failed.' }
    if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash -ne $expected) {
        throw 'IS-Net checksum mismatch.'
    }
    Move-Item -LiteralPath $part -Destination $model
} finally {
    if (Test-Path -LiteralPath $part) { Remove-Item -LiteralPath $part }
}
