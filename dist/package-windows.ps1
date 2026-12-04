# Run from Windows with Visual Studio MSBuild, .NET 10 and Windows SDK 10.0.26100.
param(
    [Parameter(Mandatory)]
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$repository = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repository 'src/Sefirah/Sefirah.csproj'
$manifest = Join-Path $repository 'src/Sefirah/Package.appxmanifest'
$programFiles = [Environment]::GetFolderPath('ProgramFilesX86')
$vswhere = Join-Path $programFiles 'Microsoft Visual Studio/Installer/vswhere.exe'
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\amd64\MSBuild.exe' |
    Select-Object -First 1
if (-not $msbuild) {
    throw 'Visual Studio x64 MSBuild is required.'
}

$output = [IO.Path]::GetFullPath($OutputDirectory)
[IO.Directory]::CreateDirectory($output) | Out-Null
$buildOutput = Join-Path $output ('msbuild-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($buildOutput) | Out-Null
$originalManifest = [IO.File]::ReadAllBytes($manifest)
$identityName = 'sleeper-lfy.MoreSefirah'
$publisher = 'CN=More Sefirah, OID.2.25.311729368913984317654407730594956997722=1'

try {
    # Give the unsigned preview its own package identity.
    $previewManifest = [xml](Get-Content -LiteralPath $manifest -Raw)
    $previewManifest.Package.Identity.Name = $identityName
    $previewManifest.Package.Identity.Publisher = $publisher
    $previewManifest.Package.Properties.DisplayName = 'More Sefirah'
    $previewManifest.Package.Properties.PublisherDisplayName = 'More Sefirah'
    $previewManifest.Package.Applications.Application.VisualElements.DisplayName = 'More Sefirah'
    $previewManifest.Save($manifest)

    $buildArguments = @(
        $project, '-restore', '-t:Build', '-m',
        '-p:Configuration=Release', '-p:Platform=x64',
        '-p:TargetFramework=net10.0-windows10.0.26100', '-p:RuntimeIdentifier=win-x64',
        '-p:SelfContained=true', '-p:WindowsAppSDKSelfContained=true',
        '-p:GenerateAppxPackageOnBuild=true', '-p:AppxBundle=Never',
        '-p:UapAppxPackageBuildMode=Sideloading', '-p:AppxPackageSigningEnabled=false',
        "-p:AppxPackageDir=$($buildOutput.Replace('\', '/'))/"
    )
    Push-Location (Join-Path $repository 'src')
    try {
        & $msbuild @buildArguments
        if ($LASTEXITCODE -ne 0) {
            throw "Windows packaging failed with exit code $LASTEXITCODE."
        }
    } finally {
        Pop-Location
    }
} finally {
    [IO.File]::WriteAllBytes($manifest, $originalManifest)
}

$packages = @(Get-ChildItem -LiteralPath $buildOutput -Recurse -Filter '*.msix' -File |
    Where-Object { $_.DirectoryName -notmatch '[\\/]Dependencies([\\/]|$)' })
if ($packages.Count -ne 1) {
    throw "Expected one Windows MSIX, found $($packages.Count)."
}

$archive = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
try {
    $entry = $archive.GetEntry('AppxManifest.xml')
    if (-not $entry) {
        throw 'The MSIX does not contain AppxManifest.xml.'
    }
    $reader = [IO.StreamReader]::new($entry.Open())
    try {
        $packagedManifest = [xml]$reader.ReadToEnd()
    } finally {
        $reader.Dispose()
    }
    $identity = $packagedManifest.Package.Identity
    if ($identity.Name -ne $identityName -or $identity.Publisher -ne $publisher -or
            $identity.ProcessorArchitecture -ne 'x64' -or $archive.GetEntry('AppxSignature.p7x')) {
        throw 'The generated MSIX does not match the unsigned x64 preview identity.'
    }
} finally {
    $archive.Dispose()
}

$version = [version]$identity.Version
$versionName = $version.ToString(3)
$filename = "More-Sefirah-$versionName-windows-x64-unsigned.msix"
$destination = Join-Path $output $filename
Copy-Item -LiteralPath $packages[0].FullName -Destination $destination
$hash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
Set-Content -LiteralPath "$destination.sha256" -Value "$hash  $filename" -Encoding ascii
Write-Host "Packaged $destination"
