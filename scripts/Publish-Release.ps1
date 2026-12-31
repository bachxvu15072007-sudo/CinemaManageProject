<#
.SYNOPSIS
    Đóng gói ứng dụng CINEVERSE CINEMA thành bản Portable Windows (.zip, self-contained .NET 10) sẵn sàng tải và chạy ngay.

.DESCRIPTION
    Tự động chạy kiểm thử xUnit, publish self-contained win-x64 (không yêu cầu máy người dùng cài .NET 10 SDK/Runtime),
    đóng gói kèm Database/cinema.db, Posters/ và hướng dẫn nhanh HUONG_DAN_CHAY.txt thành tệp .zip trong thư mục dist/.

.EXAMPLE
    .\scripts\Publish-Release.ps1
    Build, test và tạo tệp dist\CineverseCinema-win-x64-v1.0.0.zip.

.EXAMPLE
    .\scripts\Publish-Release.ps1 -Version 1.1.0 -SkipTests
    Đóng gói nhanh phiên bản v1.1.0 (bỏ qua bước test nếu vừa test xong).
#>
[CmdletBinding()]
param(
    [string]$Version = '1.0.0',
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',
    [switch]$SkipTests
)

$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$solutionPath = Join-Path $repoRoot 'CinemaManageProject.slnx'
$appProject = Join-Path $repoRoot 'CinemaManageProject\CinemaManageProject.csproj'
$distDir = Join-Path $repoRoot 'dist'
$packageName = "CineverseCinema-$Runtime-v$Version"
$stageDir = Join-Path $distDir $packageName
$zipPath = Join-Path $distDir "$packageName.zip"
$checksumPath = Join-Path $distDir "$packageName.sha256.txt"

if (-not $SkipTests) {
    Write-Host "[1/4] Đang chạy kiểm thử tự động xUnit..." -ForegroundColor Cyan
    dotnet test $solutionPath -p:UseSharedCompilation=false --nologo
    if ($LASTEXITCODE -ne 0) {
        throw 'Bộ kiểm thử xUnit thất bại — dừng đóng gói bản phát hành.'
    }
}

Write-Host "[2/4] Đang dọn thư mục đóng gói: $stageDir" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $distDir | Out-Null
if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }

Write-Host "[3/4] Đang publish self-contained ($Runtime, SingleFile, không cần cài .NET 10)..." -ForegroundColor Cyan
dotnet publish $appProject `
    -c Release `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -p:Version=$Version `
    -p:UseSharedCompilation=false `
    -o $stageDir `
    --nologo

if ($LASTEXITCODE -ne 0) {
    throw 'dotnet publish thất bại.'
}

# Ghi tệp hướng dẫn nhanh cho người dùng tải về
$quickStart = @"
============================================================
CINEVERSE CINEMA v$Version — Bản Portable Windows ($Runtime)
============================================================

1. CÁCH CHẠY NGAY (KHÔNG CẦN CÀI .NET HAY SQL SERVER)
   - Giải nén toàn bộ thư mục này ra một nơi bất kỳ (giữ nguyên thư mục Database\ và Posters\ cạnh tệp .exe).
   - Nhấn đúp tệp: CinemaManageProject.exe

2. TÀI KHOẢN MẪU (CÓ SẴN 3 NÚT ĐIỀN NHANH TRÊN MÀN ĐĂNG NHẬP)
   - Quản trị (Admin) : admin  / Admin@123
   - Nhân viên (Staff): staff1 / Staff@123
   - Hội viên (Khách) : khach1 / Khach@123  (SĐT: 0901000001)

3. TÍNH NĂNG NỔI BẬT
   - 5 giao diện trực tiếp trên thanh trên cùng: Xuân, Hạ, Thu, Đông và Nguyên bản (#5).
   - Admin: Biểu đồ doanh thu theo ngày, Donut PTTT, xuất báo cáo Excel 3 sheet (.xlsx), in/PDF báo cáo & hóa đơn.
   - Staff: Bán vé POS kèm xem trước/in hóa đơn & cuống vé có mã QR, soát vé check-in chống soát trùng.
   - Customer: Duyệt phim, tự đặt vé online, cuống vé điện tử có mã QR check-in và in/xuất PDF vé.

4. LƯU Ý WINDOWS SMARTSCREEN
   - Nếu Windows hiện cảnh báo "Windows protected your PC" do ứng dụng chưa ký chứng thư số thương mại,
     bấm "More info" -> "Run anyway".
"@
Set-Content -Path (Join-Path $stageDir 'HUONG_DAN_CHAY.txt') -Value $quickStart -Encoding UTF8

Write-Host "[4/4] Đang nén gói phát hành: $zipPath" -ForegroundColor Cyan
Compress-Archive -Path "$stageDir\*" -DestinationPath $zipPath -CompressionLevel Optimal -Force

$zipSizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
$hash = (Get-FileHash -Path $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path $checksumPath -Value "$hash  $(Split-Path -Leaf $zipPath)" -Encoding Ascii

Write-Host "[OK] Đóng gói thành công!" -ForegroundColor Green
Write-Host "     File : $zipPath ($zipSizeMb MB)" -ForegroundColor Green
Write-Host "     SHA256: $hash" -ForegroundColor Green
