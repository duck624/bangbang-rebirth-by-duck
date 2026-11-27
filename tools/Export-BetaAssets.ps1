param(
    [Parameter(Mandatory = $true)]
    [string]$OutputDir,
    [switch]$RehashClient
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$outputFull = [System.IO.Path]::GetFullPath($OutputDir)

if (Test-Path -LiteralPath $outputFull) {
    throw "OutputDir already exists: $outputFull. Use a fresh versioned directory (e.g. /path/bangbang-<sha>)."
}

$gitSha = (git -C $projectRoot rev-parse HEAD 2>$null)
if (-not $gitSha) { $gitSha = 'unknown' } else { $gitSha = $gitSha.Trim() }
$gitBranch = (git -C $projectRoot rev-parse --abbrev-ref HEAD 2>$null)
if (-not $gitBranch) { $gitBranch = 'unknown' } else { $gitBranch = $gitBranch.Trim() }

$requiredFiles = @(
    'client\www\html5\index.html',
    'client\www\html5\m81314_assets_catalog.json',
    'client\www\html5\m8_garage_catalog.json',
    'client\www\html5\m8_account_catalog.json',
    'client\www\html5\m81331_locale_catalog.json',
    'client\www\html5\m81333_lac_skin_catalog.json',
    'client\import-manifest.json',
    'content\catalog.json',
    'content\skin-effects.json',
    'content\maps\source-map-catalog.json',
    'content\maps\world-boss-40002.json'
)

foreach ($rel in $requiredFiles) {
    $full = Join-Path $projectRoot $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
        throw "Missing required runtime file: $rel"
    }
}

foreach ($dir in @('client\www\html5', 'client\www\rez', 'content\templates', 'content\public', 'content\maps')) {
    $full = Join-Path $projectRoot $dir
    if (-not (Test-Path -LiteralPath $full -PathType Container)) {
        throw "Missing required runtime directory: $dir"
    }
}

function Copy-TreeExact([string]$Source, [string]$Dest) {
    New-Item -ItemType Directory -Path $Dest -Force | Out-Null
    & robocopy $Source $Dest /E /COPY:DAT /R:2 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "robocopy failed ($LASTEXITCODE) copying $Source -> $Dest"
    }
}

Write-Host "Exporting immutable beta assets for $gitBranch @ $gitSha -> $outputFull"
Copy-TreeExact (Join-Path $projectRoot 'client\www') (Join-Path $outputFull 'client\www')
Copy-Item -LiteralPath (Join-Path $projectRoot 'client\import-manifest.json') -Destination (Join-Path $outputFull 'client\import-manifest.json')

New-Item -ItemType Directory -Path (Join-Path $outputFull 'content') -Force | Out-Null
foreach ($f in @('catalog.json', 'skin-effects.json', 'import-manifest.json')) {
    $src = Join-Path $projectRoot "content\$f"
    if (Test-Path -LiteralPath $src -PathType Leaf) {
        Copy-Item -LiteralPath $src -Destination (Join-Path $outputFull "content\$f")
    }
}
Copy-TreeExact (Join-Path $projectRoot 'content\maps') (Join-Path $outputFull 'content\maps')
Copy-TreeExact (Join-Path $projectRoot 'content\templates') (Join-Path $outputFull 'content\templates')
Copy-TreeExact (Join-Path $projectRoot 'content\public') (Join-Path $outputFull 'content\public')

# Always emit full SHA-256 checksums for ALL runtime assets:
# 1) client/import-manifest.json + all content/** files (freshly hashed)
# 2) EVERY file declared in client/import-manifest.json (both html5/ and rez/), verifying existence and size (and hash when -RehashClient is set).
$checksumLines = New-Object System.Collections.Generic.List[string]

$manifestJsonPath = Join-Path $outputFull 'client\import-manifest.json'
$manifestHash = (Get-FileHash -LiteralPath $manifestJsonPath -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumLines.Add("$manifestHash  client/import-manifest.json")

foreach ($item in (Get-ChildItem -Path (Join-Path $outputFull 'content') -Recurse -File | Sort-Object FullName)) {
    $hash = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    $rel = $item.FullName.Substring($outputFull.Length + 1).Replace('\', '/')
    $checksumLines.Add("$hash  $rel")
}

$clientManifest = Get-Content -LiteralPath $manifestJsonPath -Raw | ConvertFrom-Json
if (-not $clientManifest.files -or $clientManifest.files.Count -eq 0) {
    throw "client/import-manifest.json has no file entries."
}

foreach ($entry in $clientManifest.files) {
    $relPath = ([string]$entry.path).Replace('\', '/')
    $expectedSha = ([string]$entry.sha256).ToLowerInvariant()
    $expectedBytes = [long]$entry.bytes
    $targetPath = Join-Path $outputFull ("client/www/" + $relPath)
    if (-not (Test-Path -LiteralPath $targetPath -PathType Leaf)) {
        throw "Exported asset missing file required by client/import-manifest.json: client/www/$relPath"
    }
    $fi = Get-Item -LiteralPath $targetPath
    if ($fi.Length -ne $expectedBytes) {
        throw "Size mismatch for client/www/$relPath (expected $expectedBytes, actual $($fi.Length))."
    }
    if ($RehashClient) {
        $actualSha = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actualSha -ne $expectedSha) {
            throw "SHA-256 mismatch for client/www/$relPath (expected $expectedSha, actual $actualSha)."
        }
    }
    $checksumLines.Add("$expectedSha  client/www/$relPath")
}

$checksumPath = Join-Path $outputFull 'release-checksums.sha256'
[System.IO.File]::WriteAllText($checksumPath, ($checksumLines -join "`n") + "`n", [System.Text.UTF8Encoding]::new($false))

$wwwFiles = Get-ChildItem -Path (Join-Path $outputFull 'client\www') -Recurse -File
$contentFiles = Get-ChildItem -Path (Join-Path $outputFull 'content') -Recurse -File
$manifest = [ordered]@{
    gitSha                = $gitSha
    gitBranch             = $gitBranch
    exportedAtUtc         = (Get-Date).ToUniversalTime().ToString('o')
    rehashedClient        = [bool]$RehashClient
    clientManifestEntries = $clientManifest.files.Count
    hashedFiles           = $checksumLines.Count
    clientWwwFiles        = $wwwFiles.Count
    clientWwwBytes        = ($wwwFiles | Measure-Object -Property Length -Sum).Sum
    contentFiles          = $contentFiles.Count
    contentBytes          = ($contentFiles | Measure-Object -Property Length -Sum).Sum
}
$manifestPath = Join-Path $outputFull 'release-manifest.json'
[System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 4) + "`n", [System.Text.UTF8Encoding]::new($false))

Write-Host "Export complete: $($manifest.clientWwwFiles) client/www files, $($manifest.contentFiles) content files, $($manifest.hashedFiles) SHA-256 entries (including all $($manifest.clientManifestEntries) client manifest entries)."
Write-Host "Manifest: $manifestPath"
Write-Host "Checksums: $checksumPath"
