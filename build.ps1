param(
    [switch]$Release,
    [switch]$SkipTest
)

# 在隔离目录构建并自检轻阅 4.0，不会影响当前已安装程序与书架。
$ErrorActionPreference = 'Stop'

$net = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$wm = 'C:\Windows\System32\WinMetadata'
$csc = Join-Path $net 'csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "未找到 .NET Framework 64 位编译器：$csc"
}

$srcDir = Join-Path $PSScriptRoot 'src'
$iconPath = Join-Path $PSScriptRoot 'assets\QuietReader.ico'
$distDir = Join-Path $PSScriptRoot 'dist'
$buildRoot = Join-Path $PSScriptRoot ('build-' + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $buildRoot 'stage4'

New-Item -ItemType Directory -Path $stage -Force | Out-Null

try {
    $sources = @(
        'QuietReader.cs',
        'Reader.cs',
        'Library.cs',
        'Formats.cs',
        'Preferences.cs',
        'Tools.cs',
        'Verification.cs'
    )
    foreach ($file in $sources) {
        Copy-Item -LiteralPath (Join-Path $srcDir $file) -Destination $stage
    }
    Copy-Item -LiteralPath $iconPath -Destination (Join-Path $stage 'QuietReader.ico')

    Push-Location -LiteralPath $stage
    try {
        $refs = @(
            "/r:$net\System.Runtime.WindowsRuntime.dll",
            "/r:$net\System.Runtime.InteropServices.WindowsRuntime.dll"
        )
        foreach ($winmd in 'Windows.Foundation','Windows.Data','Windows.Storage','Windows.Graphics','Windows.Globalization','Windows.Media','Windows.System') {
            $winmdPath = Join-Path $wm "$winmd.winmd"
            if (-not (Test-Path -LiteralPath $winmdPath)) {
                throw "缺少 Windows 运行时元数据：$winmdPath"
            }
            $refs += "/r:$winmdPath"
        }
        $runtime = Get-ChildItem 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Runtime\*\System.Runtime.dll' | Select-Object -First 1
        if ($null -eq $runtime) {
            throw "未找到 GAC 中的 System.Runtime.dll"
        }
        $refs += "/r:$($runtime.FullName)"

        $baseRefs = @(
            "/r:$net\System.Threading.Tasks.dll",
            "/r:$net\System.Collections.dll",
            "/r:$net\WPF\PresentationCore.dll",
            "/r:$net\WPF\WindowsBase.dll",
            "/r:$net\WPF\PresentationFramework.dll",
            "/r:System.Xaml.dll",
            "/r:System.Drawing.dll",
            "/r:System.Windows.Forms.dll",
            "/r:System.Xml.Linq.dll",
            "/r:System.IO.Compression.dll",
            "/r:System.IO.Compression.FileSystem.dll",
            "/r:System.Net.Http.dll"
        )

        & $csc /nologo /utf8output /target:winexe /platform:x64 /optimize+ /win32icon:QuietReader.ico /out:轻阅.exe @refs @baseRefs @sources
        if ($LASTEXITCODE -ne 0) {
            throw "编译失败（退出码 $LASTEXITCODE）"
        }

        $testLog = @()
        if (-not $SkipTest) {
            Set-Content -LiteralPath '.test-folder' -Value 'test' -Encoding ASCII
            $proc = Start-Process -FilePath (Join-Path $stage '轻阅.exe') -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
            if (Test-Path -LiteralPath 'test-result.log') {
                $testLog = Get-Content -LiteralPath 'test-result.log' -Encoding UTF8
                $testLog | ForEach-Object { Write-Output $_ }
            }
            if ($proc.ExitCode -ne 0) {
                throw "自检未通过（退出码 $($proc.ExitCode)）"
            }
            Remove-Item -LiteralPath '.test-folder' -Force
        }

        New-Item -ItemType Directory -Path $distDir -Force | Out-Null
        $outExe = Join-Path $distDir '轻阅.exe'
        Copy-Item -LiteralPath (Join-Path $stage '轻阅.exe') -Destination $outExe -Force
        Write-Output "已生成：$outExe"

        if ($Release) {
            $releaseDir = Join-Path $distDir 'release'
            New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

            $installerExe = Join-Path $releaseDir 'QuietReader-4.0-Setup.exe'
            Copy-Item -LiteralPath $outExe -Destination $installerExe -Force

            $portableStage = Join-Path $buildRoot 'portable'
            New-Item -ItemType Directory -Path $portableStage -Force | Out-Null
            Copy-Item -LiteralPath $outExe -Destination (Join-Path $portableStage '轻阅.exe') -Force
            Copy-Item -LiteralPath (Join-Path $PSScriptRoot '说明.txt') -Destination (Join-Path $portableStage '说明.txt') -Force

            $zipPath = Join-Path $releaseDir 'QuietReader-4.0-Portable.zip'
            if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            [System.IO.Compression.ZipFile]::CreateFromDirectory($portableStage, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

            if ($testLog.Count -gt 0) {
                Set-Content -LiteralPath (Join-Path $releaseDir '验证记录.txt') -Value $testLog -Encoding UTF8
            }

            Write-Output "已打包发布文件："
            Write-Output "  - $zipPath"
            Write-Output "  - $installerExe"
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    if (Test-Path -LiteralPath $buildRoot) {
        Remove-Item -LiteralPath $buildRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
