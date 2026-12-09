$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot 'tools'
New-Item -ItemType Directory -Path $dest -Force | Out-Null
$sources = @{
  'electron-v45.0.0-darwin-arm64.zip' = 'https://github.com/electron/electron/releases/download/v45.0.0/electron-v45.0.0-darwin-arm64.zip'
  'electron-v45.0.0-darwin-x64.zip' = 'https://github.com/electron/electron/releases/download/v45.0.0/electron-v45.0.0-darwin-x64.zip'
  'electron-v45.0.0-win32-x64.zip' = 'https://github.com/electron/electron/releases/download/v45.0.0/electron-v45.0.0-win32-x64.zip'
  'SHASUMS256.txt' = 'https://github.com/electron/electron/releases/download/v45.0.0/SHASUMS256.txt'
  'rcodesign.tar.gz' = 'https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign/0.29.0/apple-codesign-0.29.0-x86_64-unknown-linux-musl.tar.gz'
  'rcodesign.sha256' = 'https://github.com/indygreg/apple-platform-rs/releases/download/apple-codesign/0.29.0/apple-codesign-0.29.0-x86_64-unknown-linux-musl.tar.gz.sha256'
}
foreach ($name in $sources.Keys) {
  $path = Join-Path $dest $name
  if (!(Test-Path -LiteralPath $path)) {
    Write-Output "Downloading $name"
    & curl.exe -fL --retry 3 --silent --show-error -o "$path.part" $sources[$name]
    if ($LASTEXITCODE -ne 0) { throw "Download failed: $name" }
    Move-Item -LiteralPath "$path.part" -Destination $path
  }
}
foreach ($name in $sources.Keys | Where-Object { $_ -like 'electron-*.zip' }) {
  $line = Get-Content -LiteralPath (Join-Path $dest 'SHASUMS256.txt') | Where-Object { $_.EndsWith(" $name") -or $_.EndsWith(" *$name") }
  if (!$line -or (Get-FileHash -LiteralPath (Join-Path $dest $name) -Algorithm SHA256).Hash -ne $line.Split(' ')[0]) { throw "Checksum failed: $name" }
  Write-Output "Verified $name"
}
$expected = (Get-Content -Raw -LiteralPath (Join-Path $dest 'rcodesign.sha256')).Trim().Split(' ')[0]
if ((Get-FileHash -LiteralPath (Join-Path $dest 'rcodesign.tar.gz') -Algorithm SHA256).Hash -ne $expected) { throw 'Signer checksum failed' }
Write-Output 'Verified rcodesign'
