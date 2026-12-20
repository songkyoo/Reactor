#requires -Version 7.0

param(
    [string] $PackageSource = 'https://api.nuget.org/v3/index.json'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$packages = Join-Path $root 'Unity/Packages'
$core = Get-Content -Raw -LiteralPath "$packages/com.macaron-games.reactor/package.json" | ConvertFrom-Json
$extension = Get-Content -Raw -LiteralPath "$packages/com.macaron-games.reactor.r3/package.json" | ConvertFrom-Json
$version = $core.version

$requiredCore = $extension.dependencies.'com.macaron-games.reactor'

if (!$version -or $extension.version -cne $version -or $requiredCore -cne $version) {
    throw "Version mismatch. Reactor $version, Reactor R3 $($extension.version), required Reactor $requiredCore."
}

function New-ReactorPackage([string] $project) {
    $path = Join-Path $root "src/$project/Macaron.$project.csproj"
    $options = @(
        '--configuration', 'Release'
        '--artifacts-path', "$work/build"
        '--output', $feed
        "-p:Version=$version"
        '-p:PackWithLocalCore=true'
        "-p:RestorePackagesPath=$work/packages"
        "-p:RestoreConfigFile=$work/NuGet.Config"
    )

    dotnet pack $path @options

    if ($LASTEXITCODE -ne 0) {
        throw "Failed to pack Macaron.$project."
    }
}

function Read-ReactorPackage([string] $id) {
    $archive = [IO.Compression.ZipFile]::OpenRead("$feed/$id.$version.nupkg")

    try {
        $spec = [xml]::new()
        $spec.Load($archive.GetEntry("$id.nuspec").Open())
        $metadata = $spec.package.metadata

        if ($metadata.id -cne $id -or $metadata.version -cne $version) {
            throw "Expected $id $version."
        }

        return $metadata
    }
    finally {
        $archive.Dispose()
    }
}

# 같은 버전을 다시 만들어도 이전 패키지나 개발용 프로젝트 참조가 섞이지 않게 한다.
$work = Join-Path $root 'obj/pack' ([IO.Path]::GetRandomFileName())
$feed = Join-Path $work 'feed'
$output = Join-Path $root 'nupkg'
New-Item -ItemType Directory -Path $feed | Out-Null

try {
    # 코어는 이번에 만든 패키지에서만 복원한다.
    $local = [Security.SecurityElement]::Escape($feed)
    $external = [Security.SecurityElement]::Escape($PackageSource)
    @"
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="$local" />
    <add key="external" value="$external" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="Macaron.Reactor" /></packageSource>
    <packageSource key="external"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
"@ | Set-Content -LiteralPath "$work/NuGet.Config"

    New-ReactorPackage 'Reactor'
    Read-ReactorPackage 'Macaron.Reactor' | Out-Null
    New-ReactorPackage 'Reactor.R3'
    $metadata = Read-ReactorPackage 'Macaron.Reactor.R3'
    $dependency = $metadata.dependencies.group.dependency | Where-Object { $_.id -eq 'Macaron.Reactor' }

    if (!$dependency -or $dependency.version -cne "[$version]") {
        throw "Expected an exact dependency on Macaron.Reactor [$version]."
    }

    New-Item -ItemType Directory -Path $output -Force | Out-Null
    $artifacts = "$feed/Macaron.Reactor.$version.nupkg", "$feed/Macaron.Reactor.R3.$version.nupkg"
    Copy-Item -LiteralPath $artifacts -Destination $output -Force
    Write-Host "Reactor $version -> $output"
}
finally {
    Remove-Item -LiteralPath $work -Recurse -Force
}
