# 初始化 MonoTranslator 的本机信任：安装代码签名证书到当前用户的根/受信任发布者存储
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$cer = Join-Path $root "assets\Monotober-CodeSigning.cer"
if (-not (Test-Path -LiteralPath $cer)) {
    throw "找不到代码签名公钥证书：$cer"
}

Write-Host "正在将 MonoTranslator 代码签名证书加入当前用户受信任存储..."
certutil -user -addstore Root $cer | Out-Null
certutil -user -addstore TrustedPublisher $cer | Out-Null
Write-Host "完成：单面性拾月 / Monotober 证书已受信任。"

$exe = Join-Path $root "dist\MonoTranslator.exe"
if (Test-Path -LiteralPath $exe) {
    $sig = Get-AuthenticodeSignature -LiteralPath $exe
    Write-Host ("签名状态：" + $sig.Status)
    Write-Host ("发布者：" + $(if ($sig.SignerCertificate) { $sig.SignerCertificate.Subject } else { "无" }))
}
