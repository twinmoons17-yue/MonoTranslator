# MonoTranslator 本地代码签名（自签名证书仅本机受信任）
# 首次使用若没有证书，请以当前用户运行：
#   $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject "CN=单面性拾月 (Monotober), O=Monotober, C=CN" -CertStoreLocation Cert:\CurrentUser\My -KeyExportPolicy Exportable -KeyUsage DigitalSignature -KeySpec Signature -NotAfter (Get-Date).AddYears(5) -HashAlgorithm SHA256 -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3")
#   Export-Certificate -Cert $cert -FilePath Monotober-CodeSigning.cer
#   certutil -user -addstore Root Monotober-CodeSigning.cer
#   certutil -user -addstore TrustedPublisher Monotober-CodeSigning.cer
param([string]$Exe = "")

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($Exe)) { $Exe = Join-Path $root "dist\MonoTranslator.exe" }
if (-not (Test-Path -LiteralPath $Exe)) { throw "找不到要签名的 exe：$Exe" }

$cert = Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Subject -match "Monotober" } | Select-Object -First 1
if (-not $cert) { throw "未找到 Monotober 代码签名证书，请按脚本顶部注释创建并信任证书。" }

$signtool = Get-ChildItem "C:\Program Files (x86)\Windows Kits\10\bin" -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match "\\x64\\signtool.exe$" } | Select-Object -First 1 -ExpandProperty FullName
if (-not $signtool) { throw "未找到 signtool.exe，请安装 Windows SDK Signing Tools。" }

& $signtool sign /sha1 $cert.Thumbprint /fd SHA256 /td SHA256 /v $Exe
Get-AuthenticodeSignature -LiteralPath $Exe | Select-Object Status, StatusMessage, @{Name="Subject";Expression={$_.SignerCertificate.Subject}} | Format-List