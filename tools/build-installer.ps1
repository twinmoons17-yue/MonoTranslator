# 构建 MonoTranslator 安装包（NSIS）
# 依赖：.installer-tools/nsis/nsis-3.10/makensis.exe
# 用法：powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$makensis = Join-Path $root ".installer-tools\nsis\nsis-3.10\makensis.exe"
if (-not (Test-Path -LiteralPath $makensis)) {
    throw "缺少 NSIS：请将 NSIS 3.10 解压到 .installer-tools\nsis\nsis-3.10"
}

$release = Join-Path $root "release"
New-Item -ItemType Directory -Force -Path $release | Out-Null

Push-Location (Join-Path $root "installer")
try {
    & $makensis "MonoTranslator.nsi"
    if ($LASTEXITCODE -ne 0) { throw "makensis 失败：$LASTEXITCODE" }
} finally {
    Pop-Location
}

$setup = Join-Path $release "MonoTranslator-Setup-0.4.22.exe"
if (-not (Test-Path -LiteralPath $setup)) { throw "未生成安装包：$setup" }

# 若本机存在 Monotober 代码签名证书，则签名安装包
$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\signtool.exe$" } |
    Select-Object -First 1 -ExpandProperty FullName
$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert -ErrorAction SilentlyContinue |
    Where-Object { $_.Subject -match "Monotober" } |
    Select-Object -First 1

if ($signtool -and $cert) {
    & $signtool sign /sha1 $cert.Thumbprint /fd SHA256 /td SHA256 $setup
    if ($LASTEXITCODE -ne 0) { throw "安装包签名失败" }
}

Get-AuthenticodeSignature -LiteralPath $setup | Select-Object Status, StatusMessage | Format-List
Get-Item -LiteralPath $setup | Select-Object FullName, Length, LastWriteTime | Format-List
