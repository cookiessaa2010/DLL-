$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$src = Join-Path $PSScriptRoot 'KaiCleave'
$checks = Join-Path $PSScriptRoot 'KaiCleaveChecks'
$version = '1.3.15.32'
$root = Join-Path (Split-Path $PSScriptRoot) 'artifacts-kai-cleave'
$name = "KaiCleave-v$version-LIVE-TEST"
$stage = Join-Path $root ([guid]::NewGuid().ToString('N'))
$module = Join-Path $stage 'KaiCleave'
$bin = Join-Path $module 'bin/Win64_Shipping_Client'
[xml]$xml = Get-Content -LiteralPath "$src/SubModule.xml" -Raw -Encoding UTF8
if ($xml.Module.Id.value -cne 'KaiCleave' -or $xml.Module.Version.value -cne "v$version" -or
    $xml.Module.SubModules.SubModule.DLLName.value -cne 'KaiCleave.dll' -or
    $xml.Module.SubModules.SubModule.SubModuleClassType.value -cne 'KaiCleave.SubModule') { throw 'Incorrect module metadata' }
function Assert-KaiText([string]$FileName, [string[]]$Patterns) {
    $source = Get-Content -Raw -Encoding UTF8 -LiteralPath "$src/$FileName"
    foreach ($value in $Patterns) {
        if (-not $source.Contains($value)) { throw "$FileName missing $value" }
    }
}
Assert-KaiText 'CoopRuntime.cs' @('CoopPeer','CoopCampaignServer','/server','/coopsave','TryGetControlledObjectInfo','IsControlled','PlayerOnly=false is not enabled')
Assert-KaiText 'SubModule.cs' @('CombatPatchesAllowed','GetPatchInfo','CheckNative','FlushAndStop','InputKey.F10','InGameSettings.OpenRoot',"v$version")
Assert-KaiText 'KaiSettings.cs' @('HeavyShieldContinue','HeavyWeaponBlockContinue','IsHeavyTraversalWeapon','TwoHandedSword','TwoHandedAxe','TwoHandedMace','OneHandedPolearm','TwoHandedPolearm','LowGripPolearm','ConfigFile.Save')
Assert-KaiText 'ConfigFile.cs' @('File.WriteAllText','File.Replace')
Assert-KaiText 'CleavePatch.cs' @('TraceStage.Register','__runOriginal','AttackBlockedWithShield','CombatCollisionResult.Blocked','CombatCollisionResult.Parried','CombatCollisionResult.ChamberBlocked','HeavyShieldContinue','HeavyWeaponBlockContinue','heavy-shield-continue','heavy-weapon-block-continue','DebugLogger.WriteBlock')
Assert-KaiText 'InGameSettings.cs' @('MBInformationManager.ShowMultiSelectionInquiry','Двуручное / древковое проходит через щит','Двуручное / древковое проходит через блок оружием','Максимум целей за взмах','Классы оружия','Настройки сохранены','ВКЛ','ВЫКЛ','KaiSettings.Save','Debug log','Keep momentum','Force swing continuation')
Assert-KaiText 'LogWriter.cs' @('ConcurrentQueue','BlockingCollection','TryAdd','File.AppendAllText')
Assert-KaiText 'DebugLogger.cs' @('AsyncLogging=True','CLEAVE_TIMING','WriteBlock','deny stage=')
Assert-KaiText 'TorCompatibility.cs' @('target.DeclaringType != torType','incompatible-signature')
if ((Get-Content "$src/KaiCleave.csproj" -Raw) -match 'Coop.Core|GameInterface.dll|Missions.dll|Bannerlord.MCM|ButterLib|UIExtender') { throw 'Unexpected runtime dependency' }
if ((Get-Content "$src/DebugLogger.cs" -Raw) -match 'File.AppendAllText') { throw 'Synchronous logging in combat' }
Assert-KaiText 'KaiCleave.ini' @('DebugLogging=false','PlayerOnly=true','Enabled=true','MaxTargetsPerSwing=12','FullMomentum=true','ForceSlicedThrough=true')
foreach ($project in @("$src/KaiCleave.csproj","$checks/KaiCleaveChecks.csproj")) {
    & dotnet build $project -c Release --nologo
    if ($LASTEXITCODE -ne 0) { throw "Build failed $project" }
}
& "$checks/bin/Release/net472/KaiCleaveChecks.exe" "$src/obj/Release/net472/KaiCleave.references.txt" "$src/bin/Release/net472/KaiCleave.dll"
if ($LASTEXITCODE -ne 0) { throw 'Checks failed' }
$dll = "$src/bin/Release/net472/KaiCleave.dll"
$identity = [System.Reflection.AssemblyName]::GetAssemblyName($dll)
if ($identity.Name -cne 'KaiCleave' -or $identity.Version.ToString() -ne $version) { throw 'DLL version mismatch' }
$files = @('SubModule.xml','KaiCleave.ini','README_RU.txt','README_ENG.txt','LANGUAGE.current.txt','LANGUAGE_SWITCH_RU_ENG.bat')
New-Item -ItemType Directory -Force -Path $bin | Out-Null
foreach ($item in $files) { Copy-Item -LiteralPath "$src/$item" -Destination $module }
Copy-Item -LiteralPath $dll -Destination $bin
# Run the actual batch script in an isolated folder with a standard-input choice.
$languageTest = Join-Path $root ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $languageTest | Out-Null
Copy-Item "$module/LANGUAGE_SWITCH_RU_ENG.bat" $languageTest
Push-Location $languageTest
try {
    foreach ($key in @('1','2','1','2')) {
        $want = if ($key -eq '1') { 'RU' } else { 'ENG' }
        $key | & cmd.exe /d /c LANGUAGE_SWITCH_RU_ENG.bat
        if ($LASTEXITCODE -ne 0 -or (Get-Content 'LANGUAGE.current.txt' -Raw).Trim() -cne $want) { throw "Language switch failed $want" }
        Write-Host "Language test passed $want"
    }
} finally { Pop-Location }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = Join-Path $root "$name.zip"
$built = Join-Path $root "$([guid]::NewGuid()).zip"
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage,$built)
$archive = [System.IO.Compression.ZipFile]::OpenRead($built)
try {
    $expected = @($files | ForEach-Object { "KaiCleave/$_" }) + @('KaiCleave/bin/Win64_Shipping_Client/KaiCleave.dll')
    $actual = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\','/') })
    if ($actual.Count -ne $expected.Count -or (Compare-Object $actual $expected -CaseSensitive)) { throw 'Unexpected ZIP contents' }
} finally { $archive.Dispose() }
Move-Item -LiteralPath $built -Destination $zip -Force
$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $name.zip" | Set-Content -Path "$root/SHA256.txt" -Encoding ASCII
Write-Host "DLL SHA256 = $((Get-FileHash $dll -Algorithm SHA256).Hash)"
Write-Host "ZIP SHA256 = $hash"
Write-Host "Test package = $zip"
