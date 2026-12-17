param([ValidateSet('Restore','VerifyPackages','Build','Test','Handwritten','HandwrittenBuild','SignedPackage','ReleaseTests')][string]$Action)
$ErrorActionPreference='Stop'
$taskRoot=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$taskProject=Join-Path $taskRoot 'IVSoftware.Portable.Xml.Linq.XBoundObject\IVSoftware.Portable.Xml.Linq.XBoundObject.csproj'
$taskSolution=Join-Path $taskRoot 'IVSoftware.Portable.Xml.Linq.XBoundObject.sln'
$taskFlags=@('/p:GeneratePackageOnBuild=false','/p:TreatWarningsAsErrors=false','/p:WarningsAsErrors=','/m:1','/nr:false')
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:TESTINGPLATFORM_TELEMETRY_OPTOUT='1'
$env:NUGET_CERT_REVOCATION_MODE='offline'
$env:DOTNET_NOLOGO='1'
function Invoke-Checked([string]$Exe,[string[]]$Arguments,[string]$LogName) {
    & $Exe @Arguments *> (Join-Path $PSScriptRoot $LogName)
    $taskExit=$LASTEXITCODE
    Get-Content -LiteralPath (Join-Path $PSScriptRoot $LogName) | Select-Object -Last 14
    if($taskExit -ne 0) { throw "$LogName failed with exit $taskExit; no automatic retry, packaging or launch follows." }
}
if($Action -eq 'Restore') {
    Invoke-Checked 'dotnet' (@('restore',$taskSolution,'--configfile',(Join-Path $PSScriptRoot 'NuGet.Offline.Config'),'/p:NuGetAudit=false','/p:SignAssembly=false','--verbosity','minimal')+$taskFlags) 'restore-solution.log'
}
elseif($Action -eq 'VerifyPackages') {
    $taskSeen=@{}
    $taskRecords=[Collections.Generic.List[object]]::new()
    $taskGraphPaths=@('IVSoftware.Portable.Xml.Linq.XBoundObject','MSTestProject','XBoundObject.Nemesis.Tests','XBoundObject.2.0.Witness.MSTest')
    $taskSignatureLog=Join-Path $PSScriptRoot 'package-signatures.log'
    Set-Content -LiteralPath $taskSignatureLog -Value "Machine: $env:COMPUTERNAME. Offline revocation checks; installed packages only."
    $taskVersion=(& dotnet --version).Trim()
    $taskSdk=Join-Path (Split-Path (Get-Command dotnet).Source) ('sdk\'+$taskVersion)
    foreach($taskName in @('NuGet.Common','NuGet.Versioning','NuGet.Frameworks','NuGet.Packaging')) { Add-Type -Path (Join-Path $taskSdk ($taskName+'.dll')) }
    foreach($taskGraphPath in $taskGraphPaths) {
        $taskGraph=Get-Content -LiteralPath (Join-Path $taskRoot ($taskGraphPath+'\obj\project.assets.json')) -Raw | ConvertFrom-Json
        foreach($taskLibrary in $taskGraph.libraries.PSObject.Properties) {
            if($taskLibrary.Value.type -ne 'package' -or $taskSeen.ContainsKey($taskLibrary.Name)) { continue }
            $taskFolder=Join-Path $taskGraph.project.restore.packagesPath $taskLibrary.Value.path
            $taskMetadata=Get-Content -LiteralPath (Join-Path $taskFolder '.nupkg.metadata') -Raw | ConvertFrom-Json
            $taskSdkWitness=$taskLibrary.Name -in @('Newtonsoft.Json/13.0.1','System.Reflection.Metadata/1.6.0') -and $taskMetadata.source -eq 'C:\Program Files (x86)\Microsoft SDKs\NuGetPackages\'
            if($taskMetadata.source -ne 'https://api.nuget.org/v3/index.json' -and !$taskSdkWitness) { throw "Unexpected package source: $($taskLibrary.Name); $taskFolder; $($taskMetadata.source)" }
            $taskArchive=@(Get-ChildItem -LiteralPath $taskFolder -Filter '*.nupkg')
            if($taskArchive.Count -ne 1) { throw "Expected one installed archive: $taskFolder" }
            $taskReader=[NuGet.Packaging.PackageArchiveReader]::new($taskArchive[0].FullName)
            try { $taskContentHash=$taskReader.GetContentHash([Threading.CancellationToken]::None,$null) }
            finally { $taskReader.Dispose() }
            if($taskContentHash -ne $taskMetadata.contentHash -or $taskContentHash -ne $taskLibrary.Value.sha512) { throw "Content-hash conflict: $($taskLibrary.Name); $taskFolder" }
            $taskRawHash=[Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([IO.File]::ReadAllBytes($taskArchive[0].FullName)))
            if($taskRawHash -ne (Get-Content -LiteralPath ($taskArchive[0].FullName+'.sha512') -Raw).Trim()) { throw "Archive SHA512 conflict: $taskFolder" }
            $taskSignature=@(& dotnet nuget verify $taskArchive[0].FullName --all --verbosity normal 2>&1)
            $taskSignatureExit=$LASTEXITCODE
            $taskSignature | Add-Content -LiteralPath $taskSignatureLog
            if($taskSignatureExit -ne 0) { throw "Package signature check failed: $($taskLibrary.Name)" }
            if($taskLibrary.Name -like 'IVSoftware.*' -and !(($taskSignature -join "`n").Contains('Service index: https://api.nuget.org/v3/index.json'))) { throw "Canonical nuget.org signature not established: $($taskLibrary.Name)" }
            $taskZip=[IO.Compression.ZipFile]::OpenRead($taskArchive[0].FullName)
            try {
                foreach($taskFile in $taskLibrary.Value.files) {
                    $taskEntry=$taskZip.GetEntry($taskFile)
                    if($null -eq $taskEntry) { continue }
                    $taskStream=$taskEntry.Open()
                    try { $taskExpected=[Security.Cryptography.SHA256]::HashData($taskStream) }
                    finally { $taskStream.Dispose() }
                    $taskActual=[Security.Cryptography.SHA256]::HashData([IO.File]::ReadAllBytes((Join-Path $taskFolder $taskFile)))
                    if([Convert]::ToHexString($taskExpected) -ne [Convert]::ToHexString($taskActual)) { throw "Installed-file conflict: $taskFolder\$taskFile" }
                }
            }
            finally { $taskZip.Dispose() }
            $taskSeen[$taskLibrary.Name]=$true
            $taskRecords.Add(@{identity=$taskLibrary.Name;path=$taskFolder;source=$taskMetadata.source;contentHash=$taskContentHash})
        }
    }
    @{passed=$true;machine=$env:COMPUTERNAME;verifiedUtc=[DateTime]::UtcNow.ToString('o');packages=$taskRecords} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'package-provenance.json')
    Write-Output "Verified $($taskSeen.Count) installed package identities; canonical IVSoftware nuget.org packages and two existing Microsoft SDK witnesses."
}
elseif($Action -eq 'Build') {
    Invoke-Checked 'dotnet' (@('build',$taskSolution,'--no-restore','-c','Debug','/p:SignAssembly=false','/p:UseSharedCompilation=false','--verbosity','minimal')+$taskFlags) 'debug-build.log'
}
elseif($Action -eq 'Test') {
    $taskRunner=Join-Path $taskRoot 'XBoundObject.Nemesis.Tests\bin\Debug\net8.0-windows\XBoundObject.Nemesis.Tests.exe'
    Invoke-Checked $taskRunner @('--results-directory',(Join-Path $PSScriptRoot 'nemesis-results')) 'nemesis.log'
}
elseif($Action -eq 'HandwrittenBuild') {
    # Build the original suite as a direct runner without editing its source or project.
    # Do not propagate the executable override into a library build.
    $taskTests=Join-Path $taskRoot 'MSTestProject\XBoundObject.MSTest.csproj'
    Invoke-Checked 'dotnet' (@('restore',$taskTests,'--configfile',(Join-Path $PSScriptRoot 'NuGet.Offline.Config'),'/p:NuGetAudit=false','/p:SignAssembly=false','/p:EnableMSTestRunner=true','/p:TestingPlatformDotnetTestSupport=true','--verbosity','minimal')+$taskFlags) 'handwritten-restore.log'
    Invoke-Checked 'dotnet' (@('build',$taskTests,'--no-restore','-t:Rebuild','-c','Debug','/p:SignAssembly=false','/p:BuildProjectReferences=false','/p:OutputType=Exe','/p:EnableMSTestRunner=true','/p:TestingPlatformDotnetTestSupport=true','/p:UseSharedCompilation=false','--verbosity','minimal')+$taskFlags) 'handwritten-build.log'
}
elseif($Action -eq 'Handwritten') {
    $taskRunner=Join-Path $taskRoot 'MSTestProject\bin\Debug\net8.0-windows\XBoundObject.MSTest.exe'
    Invoke-Checked $taskRunner @('--results-directory',(Join-Path $PSScriptRoot 'handwritten-results')) 'handwritten.log'
}
elseif($Action -eq 'SignedPackage') {
    $taskPackage=Join-Path $taskRoot 'IVSoftware.Portable.Xml.Linq.XBoundObject\bin\Release\IVSoftware.Portable.Xml.Linq.XBoundObject.2.1.3-beta.0.nupkg'
    $taskMSBuild='C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe'
    Invoke-Checked $taskMSBuild (@($taskProject,'/t:Build','/p:Configuration=Release','/p:Restore=false','/p:UseSharedCompilation=false','/verbosity:minimal')+$taskFlags) 'release-build.log'
    # The developer explicitly requested the corrected local candidate under beta.0.
    # Preserve the earlier draft byte-for-byte; never touch an installed package or feed.
    if(Test-Path -LiteralPath $taskPackage) {
        $taskPrevious=Get-Content -LiteralPath (Join-Path $taskRoot 'verification\release-2.1.3-beta.0\package-inspection.json') -Raw | ConvertFrom-Json
        if((Get-FileHash -LiteralPath $taskPackage -Algorithm SHA256).Hash -ne $taskPrevious.sha256) { throw 'Unexpected beta.0 candidate; stopped before archiving or packing.' }
        $taskArchive=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'previous-draft\IVSoftware.Portable.Xml.Linq.XBoundObject.2.1.3-beta.0.nupkg'))
        $taskResolvedRoot=[IO.Path]::GetFullPath($taskRoot).TrimEnd('\')+'\'
        foreach($taskMovePath in @([IO.Path]::GetFullPath($taskPackage),$taskArchive)) {
            if(!$taskMovePath.StartsWith($taskResolvedRoot,[StringComparison]::OrdinalIgnoreCase)) { throw 'Draft move escapes the authorized repository.' }
        }
        if(Test-Path -LiteralPath $taskArchive) { throw 'The previous-draft archive already exists; no overwrite.' }
        New-Item -ItemType Directory -Path (Split-Path $taskArchive -Parent) -Force | Out-Null
        Move-Item -LiteralPath $taskPackage -Destination $taskArchive
        @{package=$taskArchive;sha256=$taskPrevious.sha256;reason='Earlier local draft preserved for corrected beta.0 release preparation.'} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot 'previous-draft.json')
    }
    Invoke-Checked $taskMSBuild (@($taskProject,'/t:Pack','/p:Configuration=Release','/p:NoBuild=true','/p:Restore=false','/verbosity:minimal')+$taskFlags) 'pack.log'
}
elseif($Action -eq 'ReleaseTests') {
    # Reuse the signed Release library without rebuilding or replacing its bytes.
    $taskTests=Join-Path $taskRoot 'XBoundObject.Nemesis.Tests\XBoundObject.Nemesis.Tests.csproj'
    Invoke-Checked 'dotnet' (@('build',$taskTests,'--no-restore','-c','Release','/p:SignAssembly=false','/p:BuildProjectReferences=false','/p:UseSharedCompilation=false','--verbosity','minimal')+$taskFlags) 'release-tests-build.log'
    $taskInspection=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'package-inspection.json') -Raw | ConvertFrom-Json
    $taskTestBin=Join-Path $taskRoot 'XBoundObject.Nemesis.Tests\bin\Release\net8.0-windows'
    $taskDll=Join-Path $taskTestBin 'IVSoftware.Portable.Xml.Linq.XBoundObject.dll'
    if((Get-FileHash -LiteralPath $taskDll -Algorithm SHA256).Hash -ne $taskInspection.assemblySha256) { throw 'Release test output does not match the packaged signed DLL.' }
    Invoke-Checked (Join-Path $taskTestBin 'XBoundObject.Nemesis.Tests.exe') @('--results-directory',(Join-Path $PSScriptRoot 'release-nemesis-results')) 'release-nemesis.log'
}
