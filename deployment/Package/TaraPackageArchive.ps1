function New-TaraVersionedPackageZip {
    <#
    .SYNOPSIS
        ZIP with one root folder (package directory name). Uses tar -a on Windows; flat fallback if tar is missing.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $SourceDirectory,
        [Parameter(Mandatory)]
        [string] $ZipFilePath
    )
    if (-not (Test-Path -LiteralPath $SourceDirectory)) {
        throw "Package directory not found: $SourceDirectory"
    }
    $fileCount = @(Get-ChildItem -LiteralPath $SourceDirectory -Recurse -File).Count
    if ($fileCount -lt 5) {
        throw "Package directory '$SourceDirectory' has too few files ($fileCount). Build may have failed."
    }
    $parent = Split-Path -Path $SourceDirectory -Parent
    $folderName = Split-Path -Path $SourceDirectory -Leaf
    $dest = [System.IO.Path]::GetFullPath($ZipFilePath)
    if (Test-Path -LiteralPath $dest) {
        Remove-Item -LiteralPath $dest -Force
    }
    $tar = Get-Command tar.exe -ErrorAction SilentlyContinue
    if ($tar) {
        & tar.exe -a -cf $dest -C $parent $folderName
        if ($LASTEXITCODE -ne 0) {
            throw "tar.exe failed creating '$dest' (exit $LASTEXITCODE)."
        }
    }
    else {
        Write-Warning @"
tar.exe not found. Creating a flat ZIP (files at archive root; no '$folderName\' folder).
After Expand-Archive, cd to the destination folder that contains Update-TaraSite.ps1.
"@
        Compress-Archive -Path (Join-Path $SourceDirectory '*') -DestinationPath $dest -CompressionLevel Optimal
    }
    if (-not (Test-Path -LiteralPath $dest)) {
        throw "ZIP was not created at '$dest'."
    }
    $minBytes = if ($fileCount -gt 200) { 1MB } else { 10KB }
    $length = (Get-Item -LiteralPath $dest).Length
    if ($length -lt $minBytes) {
        throw "ZIP '$dest' is too small ($length bytes; expected at least $minBytes). Archive is likely corrupt."
    }
}