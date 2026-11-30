# Builds a signed EmoTracker Android release APK.
#
# Run build-release-apk.cmd (double-click) or this script directly. It asks for
# the keystore password, builds a clean Release APK signed with the release key,
# checks the signature and 16 KB alignment, and copies the APK to
#   EmoTracker.Android\bin\Release\EmoTracker-Android-<version>.apk
#
# The keystore is never part of the repo. By default it is
#   %USERPROFILE%\.android-keys\emotracker-release.jks
# (see create-release-key.cmd); set EMOTRACKER_ANDROID_KEYSTORE to use another.
# Release process: docs/android-build-setup.md, "Making a release APK".

$ErrorActionPreference = 'Stop'

$projectDir = Split-Path -Parent $PSScriptRoot
$repoRoot = Split-Path -Parent $projectDir
$csproj = Join-Path $projectDir 'EmoTracker.Android.csproj'
$buildTools = Join-Path $env:LOCALAPPDATA 'Android\Sdk\build-tools\36.0.0'

function Fail($message) {
    Write-Host ''
    Write-Host "ERROR: $message" -ForegroundColor Red
    exit 1
}

# --- Keystore -----------------------------------------------------------------

$keystore = $env:EMOTRACKER_ANDROID_KEYSTORE
if ([string]::IsNullOrWhiteSpace($keystore)) {
    $keystore = Join-Path $env:USERPROFILE '.android-keys\emotracker-release.jks'
}
if (-not (Test-Path $keystore)) {
    Fail "Keystore not found: $keystore`nCreate it with create-release-key.cmd, or set EMOTRACKER_ANDROID_KEYSTORE."
}

$version = ([xml](Get-Content $csproj)).Project.PropertyGroup |
    ForEach-Object { $_.ApplicationDisplayVersion } | Where-Object { $_ } | Select-Object -First 1
$versionCode = ([xml](Get-Content $csproj)).Project.PropertyGroup |
    ForEach-Object { $_.ApplicationVersion } | Where-Object { $_ } | Select-Object -First 1

Write-Host "EmoTracker Android $version (version code $versionCode)"
Write-Host "Keystore: $keystore"
Write-Host ''

# Only for this process and the build it starts.
$env:EMOTRACKER_ANDROID_KEYSTORE = $keystore

# Automated builds can set EMOTRACKER_ANDROID_KEYSTORE_PASS beforehand;
# otherwise ask.
$passFromEnvironment = -not [string]::IsNullOrEmpty($env:EMOTRACKER_ANDROID_KEYSTORE_PASS)
if (-not $passFromEnvironment) {
    $secure = Read-Host 'Keystore password' -AsSecureString
    $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try {
        $env:EMOTRACKER_ANDROID_KEYSTORE_PASS = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
    }
    finally {
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
    }
}

# --- Build --------------------------------------------------------------------

try {
    Push-Location $repoRoot

    Write-Host ''
    Write-Host 'Cleaning...'
    & dotnet clean $csproj -f net10.0-android -c Release -v q -nologo
    if ($LASTEXITCODE -ne 0) { Fail 'dotnet clean failed.' }

    Write-Host 'Building the release APK (this takes a few minutes)...'
    & dotnet publish $csproj -f net10.0-android -c Release -v q -nologo
    if ($LASTEXITCODE -ne 0) { Fail 'The build failed. A wrong keystore password shows up here as a signing error.' }
}
finally {
    Pop-Location
    if (-not $passFromEnvironment) {
        Remove-Item Env:EMOTRACKER_ANDROID_KEYSTORE_PASS -ErrorAction SilentlyContinue
    }
}

$apk = Join-Path $projectDir 'bin\Release\net10.0-android\publish\com.emotracker.android-Signed.apk'
if (-not (Test-Path $apk)) { Fail "The build did not produce $apk" }

# --- Verify -------------------------------------------------------------------

Write-Host ''
Write-Host 'Checking the signature...'
$certs = & (Join-Path $buildTools 'apksigner.bat') verify --print-certs $apk 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { Fail "apksigner could not verify the APK:`n$certs" }
if ($certs -match 'CN=Android Debug') { Fail 'The APK is signed with the debug key, not the release key.' }
($certs -split "`r?`n" | Where-Object { $_ -match 'certificate DN' }) | ForEach-Object { Write-Host "  $_" }

Write-Host 'Checking 16 KB alignment...'
$align = & (Join-Path $buildTools 'zipalign.exe') -c -P 16 -v 4 $apk 2>&1 | Out-String
if ($align -notmatch 'Verification successful') { Fail "The APK is not 16 KB aligned:`n$align" }
Write-Host '  OK'

# --- Output -------------------------------------------------------------------

$output = Join-Path $projectDir "bin\Release\EmoTracker-Android-$version.apk"
Copy-Item $apk $output -Force

Write-Host ''
Write-Host 'Done.' -ForegroundColor Green
Write-Host "  $output"
Write-Host ''
Write-Host 'Before sharing it, install it over the previous release (adb install -r) and'
Write-Host 'check that saves, packs and settings are still there.'
