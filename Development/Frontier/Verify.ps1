param(
    [string]$Project = (Split-Path (Split-Path $PSScriptRoot)),
    [string]$EditorData = 'C:\Program Files\Unity\Hub\Editor\2022.3.62f1\Editor\Data'
)
$ErrorActionPreference = 'Stop'
$Project = (Resolve-Path $Project).Path
$scratch = Join-Path ([IO.Path]::GetTempPath()) ("NTO-frontier-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $scratch | Out-Null
$originalMonoPath = $env:MONO_PATH
Push-Location $Project
try {
    $compiler = "$EditorData/DotNetSdkRoslyn/csc.dll"
    foreach ($kind in 'E','P') {
        $baseRsp = "Library/Bee/artifacts/1900b0a$kind.dag/Assembly-CSharp.rsp"
        $rsp = Get-Content -LiteralPath $baseRsp | Where-Object { $_ -notmatch '^[-/](out|refout|pdb|errorlog|doc):' }
        if ($kind -eq 'P') {
            # Refresh the stale Player source list after NTO renamed a tutorial script.
            $rsp = @($rsp | Where-Object { $_ -notlike '"Assets/*' })
            $rsp += Get-Content 'Library/Bee/artifacts/1900b0aE.dag/Assembly-CSharp.rsp' | Where-Object { $_ -like '"Assets/*' }
        }

        $rsp += '-out:"' + "$scratch/Front$kind.dll" + '"'
        foreach ($file in Get-ChildItem "$Project/Assets/Scripts/Frontier" -Filter '*.cs') {
            $entry='"Assets/Scripts/Frontier/'+$file.Name+'"'
            if ($rsp -notcontains $entry) { $rsp += $entry }
        }
        Set-Content -LiteralPath "$scratch/$kind.rsp" -Value $rsp -Encoding utf8
        & "$EditorData/NetCoreRuntime/dotnet.exe" $compiler /noconfig /nostdlib+ "@$scratch/$kind.rsp"
        if ($LASTEXITCODE) { throw "Compile failed for $kind" }
    }
    $env:MONO_PATH="$EditorData/Managed/UnityEngine;$Project/Library/ScriptAssemblies"
    & "$EditorData/NetCoreRuntime/dotnet.exe" $compiler /nologo /noconfig /nostdlib+ /target:exe "/out:$scratch/Checks.exe" "/r:$EditorData/NetStandard/ref/2.1.0/netstandard.dll" "/r:$EditorData/Managed/UnityEngine/UnityEngine.CoreModule.dll" "/r:$scratch/FrontP.dll" "$PSScriptRoot/Tests/Checks.cs"
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & "$EditorData/MonoBleedingEdge/bin/mono.exe" "$scratch/Checks.exe"
    if ($LASTEXITCODE) { throw 'Simulation failed' }
} finally {
    $env:MONO_PATH = $originalMonoPath
    Pop-Location
}
