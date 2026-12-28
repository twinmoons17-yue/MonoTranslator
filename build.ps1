#requires -Version 5.1
<#
.SYNOPSIS
  MonoTranslator 构建脚本：构建 / 自测 / 发布
.EXAMPLE
  .\build.ps1
  .\build.ps1 -Test
  .\build.ps1 -Configuration Release -Publish
  .\build.ps1 -Sandbox -Test          # 本 DSH 沙箱环境（命名管道受限）
#>
param(
    [ValidateSet('Debug', 'Release')] [string]$Configuration = 'Debug',
    [switch]$Test,
    [switch]$Publish,
    [switch]$Sandbox
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$sln = Join-Path $root 'MonoTranslator.sln'
$env:DOTNET_CLI_HOME = Join-Path $root '.dotnet-home'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'

function Invoke-NormalBuild {
    dotnet build $sln -c $Configuration --nologo -v:m
    if ($LASTEXITCODE -ne 0) { throw "dotnet build 失败（exit $LASTEXITCODE）" }
}

function Invoke-SandboxBuild {
    $msbuild = Get-ChildItem 'C:\Program Files\Microsoft Visual Studio' -Recurse -Filter MSBuild.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\MSBuild\\Current\\Bin\\MSBuild.exe$' } |
        Select-Object -First 1 -ExpandProperty FullName
    if (-not $msbuild) { throw '未找到 Visual Studio MSBuild.exe' }
    Write-Host "[sandbox] $msbuild"
    & $msbuild $sln /t:Restore,Build /p:Configuration=$Configuration /p:UseSharedCompilation=false /nodeReuse:false /m:1 /v:m /nologo
    if ($LASTEXITCODE -ne 0) { throw "MSBuild 失败（exit $LASTEXITCODE）" }
}

if ($Sandbox) { Invoke-SandboxBuild } else { Invoke-NormalBuild }

if ($Test) {
    $testExe = Join-Path $root "tests\MonoTranslator.Tests\bin\$Configuration\net10.0\MonoTranslator.Tests.exe"
    if (-not (Test-Path $testExe)) { throw "未找到测试程序: $testExe" }
    & $testExe
    if ($LASTEXITCODE -ne 0) { throw "自测失败（exit $LASTEXITCODE）" }
}

if ($Publish) {
    $dist = Join-Path $root 'dist'
    # 发布时保留受限环境的回退配置（.monoTranslator），避免升级后重新要求输入 API Key
    $preservedUserData = Join-Path $root '.publish-userdata'
    $userData = Join-Path $dist '.monoTranslator'
    if (Test-Path $userData) {
        if (Test-Path $preservedUserData) { Remove-Item $preservedUserData -Recurse -Force }
        Move-Item $userData $preservedUserData -Force
    }
    if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
    New-Item -ItemType Directory -Path $dist | Out-Null
    dotnet publish (Join-Path $root 'src\MonoTranslator.App\MonoTranslator.App.csproj') -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -p:DebugType=None -p:DebugSymbols=false -o $dist
    if ($LASTEXITCODE -ne 0) { throw "发布失败（exit $LASTEXITCODE）" }
    if (Test-Path $preservedUserData) {
        Move-Item $preservedUserData (Join-Path $dist '.monoTranslator') -Force
    }
    Copy-Item (Join-Path $root 'README.md') $dist -Force
    # 安装脚本（installer\MonoTranslator.nsi）会打包这些文件
    Copy-Item (Join-Path $root 'assets\icon.ico') $dist -Force
    Copy-Item (Join-Path $root 'assets\Monotober-CodeSigning.cer') $dist -Force
    Copy-Item (Join-Path $root 'assets\Run-MonoTranslator.cmd') $dist -Force
    Copy-Item (Join-Path $root 'assets\Initialize-MonoTranslator.cmd') $dist -Force
    Write-Host "发布产物: $dist"
}
