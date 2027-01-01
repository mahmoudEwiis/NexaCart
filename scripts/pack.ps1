# Packs the whole store into one file for a Windows hosting with IIS, such as MonsterASP.NET:
#   powershell -ExecutionPolicy Bypass -File scripts/pack.ps1
# Unzip it into the folder wwwroot of the site. It has no keys in it: those are environment variables of the site.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$web = Join-Path $root 'frontend/nexacart-web'
$output = Join-Path $root 'publish'
$site = Join-Path $output 'site'
$zip = Join-Path $output 'nexacart.zip'

function Invoke-Step([scriptblock] $step) {
    & $step
    if ($LASTEXITCODE -ne 0) { throw "This failed:$step" }
}

if (Test-Path $output) { Remove-Item $output -Recurse -Force }

Push-Location $web
try {
    if (-not (Test-Path 'node_modules')) { Invoke-Step { npm.cmd ci } }
    Invoke-Step { npm.cmd run build }
}
finally { Pop-Location }

# Without the options of a big server, because such a site only gets little memory.
Invoke-Step {
    dotnet publish (Join-Path $root 'backend/src/NexaCart.API') --configuration Release --output $site `
        -p:ServerGarbageCollection=false -p:ConcurrentGarbageCollection=false
}
# Other systems, and what only helps to look into those libraries. 32 and 64 bits both stay, as the hosting has a switch.
Get-ChildItem (Join-Path $site 'runtimes') -Directory |
    Where-Object { $_.Name -notin 'win', 'win-x86', 'win-x64' } |
    Remove-Item -Recurse -Force
Get-ChildItem (Join-Path $site 'runtimes') -Recurse -Filter '*.pdb' | Remove-Item
# Only for development.
Remove-Item (Join-Path $site 'appsettings.Development.json')
Copy-Item (Join-Path $root 'hosting/appsettings.Production.json') $site
Copy-Item (Join-Path $web 'dist/nexacart-web/browser') (Join-Path $site 'wwwroot') -Recurse
Invoke-Step { node (Join-Path $PSScriptRoot 'compress-web.mjs') (Join-Path $site 'wwwroot') }

if (Get-ChildItem $site -Recurse -Filter 'appsettings.Local*') { throw 'Keys of a developer got into the package.' }

# One by one, because Windows PowerShell would write names with backslashes, which not every program can unzip.
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($file in Get-ChildItem $site -Recurse -File) {
        $name = $file.FullName.Substring((Get-Item $site).FullName.Length + 1).Replace('\', '/')
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $name)
    }
}
finally { $archive.Dispose() }
Write-Host "Ready: $zip ($([math]::Round((Get-Item $zip).Length / 1MB)) MB)"
