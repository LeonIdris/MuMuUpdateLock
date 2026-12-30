param([switch]$Test, [switch]$Package)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
    if (!(Test-Path $compiler)) { throw '未找到 .NET Framework C# 编译器。' }
    New-Item -ItemType Directory -Force build | Out-Null
    & $compiler /nologo /optimize+ /target:winexe /win32icon:src\App.ico /out:build\MuMuUpdateLock.exe src\Program.cs
    if ($LASTEXITCODE) { throw '编译失败' }
    if ($Test -or $Package) {
        & $compiler /nologo /main:Tests /out:build\Tests.exe src\Program.cs tests\Tests.cs
        if ($LASTEXITCODE) { throw '测试编译失败' }
        & .\build\Tests.exe
        if ($LASTEXITCODE) { throw '测试失败' }
    }
    if ($Package) {
        $folder = 'build\v1.0.0-beta.1'
        New-Item -ItemType Directory -Force $folder | Out-Null
        $exe = Join-Path $folder 'MuMuUpdateLock.exe'
        Copy-Item build\MuMuUpdateLock.exe $exe -Force
        $hash = (Get-FileHash $exe -Algorithm SHA256).Hash
        "$hash  MuMuUpdateLock.exe" | Set-Content (Join-Path $folder 'SHA256SUMS.txt') -Encoding ascii
    }
} finally { Pop-Location }
