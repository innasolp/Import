# ==========================================
# SETTINGS (Specify your paths)
# ==========================================
$SolutionPath = Join-Path $PSScriptRoot "./Import.slnx"
$SourcePackagesDir = Join-Path $PSScriptRoot "./packages"
$TargetPackagesDir = Join-Path $PSScriptRoot "../ShopImport/packages"
# Resolve NuGet global packages directory: honor NUGET_PACKAGES > dotnet nuget locals > USERPROFILE default
if ($null -ne $env:NUGET_PACKAGES -and (Test-Path $env:NUGET_PACKAGES)) {
    $NugetCacheDir = $env:NUGET_PACKAGES
} else {
    try {
        $result = dotnet nuget locals global-packages -l 2>$null
        if ($LASTEXITCODE -eq 0 -and $result.Count -gt 0) {
            $line = ($result | Where-Object { $_.Trim() -ne '' } | Select-Object -Last 1).Trim()
            if ($line -match 'global-packages:\s*(.+)') {
                $NugetCacheDir = $matches[1].Trim()
            } else {
                $NugetCacheDir = $line
            }
        } else {
            $NugetCacheDir = Join-Path $HOME '.nuget/packages'
        }
    } catch {
        $NugetCacheDir = Join-Path $HOME '.nuget/packages'
    }
}

# Name of your library/packages to remove from the NuGet cache
# (Supports wildcards, e.g. "MyCompany.*")
$PackageFilter = "Import.*" 

# ==========================================
# 1. CLEAN SourcePackagesDir
# ==========================================
Write-Host ">>> Шаг 1: Очистка $SourcePackagesDir..." -ForegroundColor Cyan

if (Test-Path $SourcePackagesDir) {
    Get-ChildItem -Path $SourcePackagesDir -File | ForEach-Object {
        Remove-Item -Path $_.FullName -Force -ErrorAction Stop
        Write-Host "  [Удалён] $($_.Name)" -ForegroundColor Gray
    }
    Write-Host "✔ Очистка завершена.`n" -ForegroundColor Green
} else {
    New-Item -ItemType Directory -Path $SourcePackagesDir | Out-Null
    Write-Host "✔ Папка создана: $SourcePackagesDir`n" -ForegroundColor Green
}

# ==========================================
# 2. BUILD PROJECT (Rebuild)
# ==========================================
Write-Host ">>> Шаг 2: Очистка и сборка решения $SolutionPath..." -ForegroundColor Cyan

# dotnet build with the --no-incremental flag performs a full rebuild (equivalent to rebuild)
dotnet build $SolutionPath --configuration Release --no-incremental
if ($LASTEXITCODE -ne 0) {
    Write-Error "Ошибка сборки решения. Скрипт остановлен."
    exit $LASTEXITCODE
}
Write-Host "✔ Сборка успешно завершена.`n" -ForegroundColor Green

# ==========================================
# 3. CLEAN TARGET FOLDER AND COPY PACKAGES
# ==========================================
Write-Host ">>> Шаг 3: Очистка $TargetPackagesDir и копирование пакетов из $SourcePackagesDir..." -ForegroundColor Cyan

if (-not (Test-Path $SourcePackagesDir)) {
    Write-Warning "Исходная папка пакетов не найдена: $SourcePackagesDir. Проверьте путь генерации артефактов."
} else {
    # Create the target folder if it doesn't exist
    if (-not (Test-Path $TargetPackagesDir)) {
        New-Item -ItemType Directory -Path $TargetPackagesDir | Out-Null
    }

    # Remove old package versions from the target: each build produces a new version number,
    # so Copy-Item does not overwrite files from previous releases and they keep accumulating in the local feed
    $StalePackages = @(Get-ChildItem -Path $TargetPackagesDir -File |
        Where-Object { $_.Name -like "$PackageFilter.nupkg" -or $_.Name -like "$PackageFilter.snupkg" })

    if ($StalePackages.Count -eq 0) {
        Write-Host "  Пакетов по фильтру '$PackageFilter' в целевой папке не найдено." -ForegroundColor Yellow
    } else {
        foreach ($pkg in $StalePackages) {
            Remove-Item -Path $pkg.FullName -Force -ErrorAction Stop
            Write-Host "  [Удалён из цели] $($pkg.Name)" -ForegroundColor Gray
        }
        Write-Host "✔ Целевая папка очищена от старых пакетов ($($StalePackages.Count) шт.).`n" -ForegroundColor Green
    }

    # Copy all .nupkg and .snupkg files
    Get-ChildItem -Path $SourcePackagesDir -Filter *.nupkg -Recurse | ForEach-Object {
        $destFile = Join-Path $TargetPackagesDir $_.Name
        Copy-Item -Path $_.FullName -Destination $destFile -Force -ErrorAction Stop
        Write-Host "  [Скопирован] $_.Name" -ForegroundColor Gray
    }
    Write-Host "✔ Копирование пакетов завершено.`n" -ForegroundColor Green
}

# ==========================================
# 4. CLEAN GLOBAL NUGET CACHE
# ==========================================
Write-Host ">>> Шаг 4: Удаление старых пакетов из глобального кэша NuGet ($NugetCacheDir)..." -ForegroundColor Cyan

if (Test-Path $NugetCacheDir) {
    # Find package folders matching the filter
    $CachedPackages = Get-ChildItem -Path $NugetCacheDir -Directory -Filter $PackageFilter

    if ($CachedPackages.Count -eq 0) {
        Write-Host "  Пакетов по фильтру '$PackageFilter' в кэше не найдено." -ForegroundColor Yellow
    } else {
        foreach ($pkg in $CachedPackages) {
            Write-Host "  [Удаление из кэша] $($pkg.FullName)" -ForegroundColor Yellow
            Remove-Item -Path $pkg.FullName -Recurse -Force
        }
        Write-Host "✔ Кэш NuGet успешно очищен от целевых пакетов.`n" -ForegroundColor Green
    }
} else {
    Write-Warning "Глобальный кэш NuGet не найден по пути: $NugetCacheDir"
}

Write-Host "=== Все операции успешно выполнены! ===" -ForegroundColor Green
