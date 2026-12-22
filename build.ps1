# Builds AVO evo and deploys it to the local Mods folder.
# The toolchain's ModPostProcessor targets .NET 6; DOTNET_ROLL_FORWARD lets it run on a newer runtime
# when .NET 6 is not installed. Only set for this build process.
if (Get-Process -Name 'Cities2' -ErrorAction SilentlyContinue) {
    # Deploying deletes the mod folder first; with the game running that fails halfway and leaves the mod broken.
    Write-Error 'Cities: Skylines II is running. Close the game before building.'
    exit 1
}

# Texts in the code and in Translations\*.csv must match.
node "$PSScriptRoot\UI\tools\check-texts.mjs"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$env:DOTNET_ROLL_FORWARD = 'Major'
dotnet build "$PSScriptRoot\AdvancedVehicleOptions\AdvancedVehicleOptions.csproj" -c Release @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# UI module (AVO window): built with webpack into the same Mods folder (AdvancedVehicleOptions.mjs + .css).
# After the C# deploy, which replaces the folder contents. Needs "npm install" once in UI\.
$ui = "$PSScriptRoot\UI"
if (Test-Path "$ui\node_modules") {
    Push-Location $ui
    npm run build
    $code = $LASTEXITCODE
    if ($code -eq 0) {
        # An error while loading would only show in the game as a missing AVO button.
        node tools\load-test.mjs "$env:USERPROFILE\AppData\LocalLow\Colossal Order\Cities Skylines II\Mods\AdvancedVehicleOptions\AdvancedVehicleOptions.mjs"
        $code = $LASTEXITCODE
    }
    Pop-Location
    exit $code
}
Write-Warning "UI module not built: run 'npm install' in $ui once."
