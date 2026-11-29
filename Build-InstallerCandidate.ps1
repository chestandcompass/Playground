#requires -Version 7.0
param(
    [string]$InputsFile = (Join-Path $PSScriptRoot 'signing/candidate-inputs.json'),
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '.local/signpath-candidate/output')
)
$ErrorActionPreference = 'Stop'
$inputs = Get-Content -LiteralPath $InputsFile -Raw | ConvertFrom-Json
$release = Get-Content (Join-Path $PSScriptRoot 'release.json') -Raw | ConvertFrom-Json
if ($inputs.schema -ne 1 -or $inputs.version -notmatch '^\d+\.\d+\.\d+$' -or
    $inputs.build -lt 1 -or $inputs.build -gt 65534 -or $inputs.gameAssemblySha256 -notmatch '^[a-f0-9]{64}$' -or
    $inputs.modSourceCommit -notmatch '^[a-f0-9]{40}$') { throw 'Invalid candidate inputs.' }
if ($inputs.version -ne $release.version -or $inputs.build -ne $release.build -or $inputs.gameVersion -ne $release.gameVersion) {
    throw 'Candidate inputs must match release.json. Review and pin the new release payload first.'
}
$cache = Join-Path $PSScriptRoot '.local/signpath-candidate/downloads'
$work = Join-Path $PSScriptRoot ('.local/signpath-candidate/work/' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $work 'payload'
New-Item -ItemType Directory -Force $cache,$OutputDirectory,"$stage/Mods","$stage/Dependencies" | Out-Null
function Fetch-Pinned($entry, [string]$name, [string]$algorithm, [string]$expectedUrl) {
    if ($entry.url -cne $expectedUrl) { throw "Unexpected download URL for $name" }
    $expected = if ($algorithm -eq 'SHA512') { $entry.sha512 } else { $entry.sha256 }
    $length = if ($algorithm -eq 'SHA512') { 128 } else { 64 }
    if ($expected -notmatch ('^[a-f0-9]{' + $length + '}$')) { throw "Invalid hash for $name" }
    $path = Join-Path $cache $name
    if (!(Test-Path -LiteralPath $path)) { Invoke-WebRequest $entry.url -OutFile $path }
    if ((Get-FileHash -LiteralPath $path -Algorithm $algorithm).Hash.ToLowerInvariant() -cne $expected) {
        throw "Pinned dependency hash mismatch: $name"
    }
    return $path
}
$modUrl = 'https://github.com/robertbrania-code/Playground/releases/download/v' + $inputs.version + '-preview.' + $inputs.build + '/Playground.dll'
$mod = Fetch-Pinned $inputs.mod 'Playground.dll' 'SHA256' $modUrl
$loader = Fetch-Pinned $inputs.loader 'MelonLoader-0.7.3-x64.zip' 'SHA256' 'https://github.com/LavaGang/MelonLoader/releases/download/v0.7.3/MelonLoader.x64.zip'
$runtime = Fetch-Pinned $inputs.runtime 'dotnet-runtime-6.0.36-win-x64.exe' 'SHA512' 'https://builds.dotnet.microsoft.com/dotnet/Runtime/6.0.36/dotnet-runtime-6.0.36-win-x64.exe'
Copy-Item $mod "$stage/Mods/Playground.dll"
Copy-Item $loader "$stage/Dependencies/MelonLoader-0.7.3-x64.zip"
Copy-Item $runtime "$stage/Dependencies/dotnet-runtime-6.0.36-win-x64.exe"
Copy-Item (Join-Path $PSScriptRoot 'LICENSE') "$stage/LICENSE"
$manifest = [ordered]@{
    schema=1; version=$inputs.version; build=$inputs.build; gameVersion=$inputs.gameVersion; channel='preview-online';
    dllUrl=$modUrl; sha256=$inputs.mod.sha256; gameAssemblySha256=$inputs.gameAssemblySha256
}
[IO.File]::WriteAllText("$stage/update.json", ($manifest | ConvertTo-Json) + "`n", [Text.UTF8Encoding]::new($false))
$zip = Join-Path $work 'payload.zip'
Compress-Archive -Path "$stage/*" -DestinationPath $zip
$payloadHash = (Get-FileHash $zip).Hash.ToLowerInvariant()
$archive = [IO.Compression.ZipFile]::OpenRead($loader)
try {
    $stream = $archive.GetEntry('version.dll').Open()
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try { $proxyHash = [Convert]::ToHexString($algorithm.ComputeHash($stream)).ToLowerInvariant() }
    finally { $algorithm.Dispose(); $stream.Dispose() }
} finally { $archive.Dispose() }
$version = $inputs.version + '.' + $inputs.build
$generated = Join-Path $work 'PayloadInfo.cs'
[IO.File]::WriteAllText($generated, ('namespace PlaygroundSetup { internal static class PayloadInfo { internal const string Version = "' + $version + '"; internal const string Sha256 = "' + $payloadHash + '"; internal const string ProxySha256 = "' + $proxyHash + '"; } }'))
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$exe = Join-Path $work 'PlaygroundSetup.exe'
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /utf8output `
    /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll `
    /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll `
    "/resource:$zip,Payload" "/out:$exe" `
    (Join-Path $PSScriptRoot 'installer/AssemblyInfo.cs') (Join-Path $PSScriptRoot 'installer/Program.cs') `
    (Join-Path $PSScriptRoot 'installer/Maintenance.cs') (Join-Path $PSScriptRoot 'installer/GameDiscovery.cs') `
    (Join-Path $PSScriptRoot 'SR2MP/Shared/Utils/UpdateRepository.cs') $generated
if ($LASTEXITCODE -ne 0) { throw 'Candidate installer compilation failed.' }
$info = (Get-Item $exe).VersionInfo
if ($info.ProductName -ne 'Ranch Pals' -or $info.CompanyName -ne 'Chest & Compass' -or $info.ProductVersion -ne $version -or $info.FileVersion -ne $version) { throw 'Installer metadata mismatch.' }
Copy-Item $exe (Join-Path $OutputDirectory 'PlaygroundSetup.exe') -Force
$audit = [ordered]@{
    status='unsigned-review-candidate-not-a-release'; installerSourceCommit=((& git -C $PSScriptRoot rev-parse HEAD) -join '').Trim();
    installerSourceDirty= [bool]((& git -C $PSScriptRoot status --porcelain --untracked-files=normal) -join '');
    modSourceCommit=$inputs.modSourceCommit; modBuiltInThisWorkflow=$false; inputsSha256=(Get-FileHash $InputsFile).Hash.ToLowerInvariant();
    productVersion=$version; installerSha256=(Get-FileHash $exe).Hash.ToLowerInvariant(); payloadSha256=$payloadHash;
    note='Only installer source is compiled here. The pinned public mod DLL was built locally using game references. Foundation approval of this scope is required.'
}
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'provenance.json'), ($audit | ConvertTo-Json) + "`n", [Text.UTF8Encoding]::new($false))
Write-Output "PASS: installer compiled from source; pinned payload and metadata checked. Unsigned review candidate: $OutputDirectory"
