# Builds a self-contained, single-file Windows x64 release of the overlay and zips it.
# Usage:  ./publish.ps1            (version defaults to 'dev')
#         ./publish.ps1 v0.20.2.6
param([string]$Version = "dev")

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

$versionArgs = @()
if ($Version -ne 'dev') {
    if ($Version -cnotmatch '^v[0-9]+\.[0-9]+\.[0-9]+\.[0-9]+$') { throw 'Expected vX.Y.Z.N' }
    $number = $Version.Substring(1)
    $versionArgs = @("-p:Version=$number")
}

dotnet publish @versionArgs "$root/src/POE2Radar.Overlay/POE2Radar.Overlay.csproj" `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -p:DebugType=none -p:DebugSymbols=false `
    -p:Deterministic=true -p:ContinuousIntegrationBuild=true `
    -o "$root/publish"

if ($LASTEXITCODE) { throw "dotnet publish failed ($LASTEXITCODE)" }
$exe = Get-Item -LiteralPath "$root/publish/POE2Radar.Overlay.exe"
if ($Version -ne 'dev' -and $exe.VersionInfo.FileVersion -ne $number) {
    throw "Expected $number but got $($exe.VersionInfo.FileVersion)"
}

# Belt-and-suspenders: never ship .pdb (they embed the build path / dev username).
Remove-Item "$root/publish/*.pdb" -Force -ErrorAction SilentlyContinue

Copy-Item "$root/README.md", "$root/LICENSE" "$root/publish/" -Force
$zip = "$root/POE2Radar-$Version-win-x64.zip"
$releaseFiles = @('POE2Radar.Overlay.exe', 'README.md', 'LICENSE') | ForEach-Object { Join-Path "$root/publish" $_ }
Compress-Archive -LiteralPath $releaseFiles -DestinationPath $zip -Force
$archive = [System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    $expected = @('POE2Radar.Overlay.exe', 'README.md', 'LICENSE')
    if (Compare-Object $expected $archive.Entries.FullName) { throw 'Unexpected ZIP contents' }
    if ($archive.GetEntry('POE2Radar.Overlay.exe').Length -ne $exe.Length) { throw 'Incomplete EXE' }
} finally { $archive.Dispose() }
Write-Host "Built: $zip"
