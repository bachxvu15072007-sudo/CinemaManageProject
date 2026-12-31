<#
.SYNOPSIS
    Tái tạo tệp SQLite cinema.db từ CinemaManageDB.sql và SeedData.sql mà không cần cài sqlite3.exe.

.DESCRIPTION
    Sử dụng chính engine Microsoft.Data.Sqlite trong CinemaManageProject để dựng mới cinema.db
    từ nguồn SQL chuẩn. Hỗ trợ tạo CSDL trống (-SchemaOnly), làm mới dữ liệu mẫu với ngày hiện tại,
    và tự động đồng bộ bản sao runtime trong bin/.

.EXAMPLE
    .\scripts\Rebuild-Database.ps1
    Dựng lại CinemaManageProject\Database\cinema.db kèm dữ liệu mẫu mới nhất và đồng bộ bản runtime.

.EXAMPLE
    .\scripts\Rebuild-Database.ps1 -SchemaOnly
    Dựng CSDL trống chỉ gồm 10 bảng lược đồ (không nạp dữ liệu mẫu).

.EXAMPLE
    .\scripts\Rebuild-Database.ps1 -RuntimeOnly
    Chỉ reset nhanh bản runtime trong bin\Debug\net10.0-windows\Database\cinema.db từ file gốc.
#>
[CmdletBinding()]
param(
    [switch]$SchemaOnly,
    [switch]$RuntimeOnly,
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [string]$OutputPath
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appProject = Join-Path $repoRoot 'CinemaManageProject\CinemaManageProject.csproj'
$dbSourceDir = Join-Path $repoRoot 'CinemaManageProject\Database'
$sourceDbPath = Join-Path $dbSourceDir 'cinema.db'
$schemaPath = Join-Path $dbSourceDir 'CinemaManageDB.sql'
$seedPath = Join-Path $dbSourceDir 'SeedData.sql'
$binDir = Join-Path $repoRoot "CinemaManageProject\bin\$Configuration\net10.0-windows"
$appExe = Join-Path $binDir 'CinemaManageProject.exe'
$runtimeDbPath = Join-Path $binDir 'Database\cinema.db'

$runningApp = Get-Process -Name 'CinemaManageProject' -ErrorAction SilentlyContinue
if ($runningApp) {
    throw 'CINEVERSE CINEMA đang chạy. Vui lòng đóng hoàn toàn ứng dụng trước khi tái tạo cinema.db.'
}

if ($RuntimeOnly) {
    if (-not (Test-Path $sourceDbPath)) {
        throw "Không tìm thấy tệp gốc $sourceDbPath. Hãy chạy lại không có cờ -RuntimeOnly để dựng mới."
    }

    $runtimeDbDir = Split-Path -Parent $runtimeDbPath
    New-Item -ItemType Directory -Force -Path $runtimeDbDir | Out-Null
    foreach ($suffix in @('', '-wal', '-shm', '-journal')) {
        $candidate = $runtimeDbPath + $suffix
        if (Test-Path $candidate) {
            Remove-Item -Force $candidate
        }
    }

    Copy-Item -Path $sourceDbPath -Destination $runtimeDbPath -Force
    Write-Host "[OK] Đã làm mới bản runtime tại: $runtimeDbPath" -ForegroundColor Green
    exit 0
}

if (-not (Test-Path $appExe)) {
    Write-Host "[1/3] Đang build CinemaManageProject ($Configuration)..." -ForegroundColor Cyan
    dotnet build $appProject -c $Configuration -p:UseSharedCompilation=false --nologo
    if ($LASTEXITCODE -ne 0) {
        throw 'Build CinemaManageProject thất bại.'
    }
}

$targetDb = if ([string]::IsNullOrWhiteSpace($OutputPath)) { $sourceDbPath } else { [System.IO.Path]::GetFullPath($OutputPath) }

$cliArgs = @(
    '--rebuild-db',
    "`"--db-path=$targetDb`"",
    "`"--schema=$schemaPath`""
)

if ($SchemaOnly) {
    $cliArgs += '--schema-only'
    Write-Host "[2/3] Đang dựng CSDL trống (chỉ 10 bảng lược đồ) tại: $targetDb" -ForegroundColor Cyan
} else {
    $cliArgs += "`"--seed=$seedPath`""
    Write-Host "[2/3] Đang dựng CSDL kèm dữ liệu mẫu tại: $targetDb" -ForegroundColor Cyan
}

$proc = Start-Process -FilePath $appExe -ArgumentList $cliArgs -Wait -PassThru -NoNewWindow
if ($proc.ExitCode -ne 0) {
    throw "Tái tạo CSDL thất bại (ExitCode=$($proc.ExitCode)). Kiểm tra cú pháp trong CinemaManageDB.sql / SeedData.sql."
}

if ([string]::IsNullOrWhiteSpace($OutputPath) -and (Test-Path $binDir)) {
    Write-Host "[3/3] Đang đồng bộ bản runtime tại: $runtimeDbPath" -ForegroundColor Cyan
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $runtimeDbPath) | Out-Null
    Copy-Item -Path $targetDb -Destination $runtimeDbPath -Force
}

Write-Host "[OK] Hoàn tất tái tạo cinema.db thành công!" -ForegroundColor Green
