param(
    [Parameter(Mandatory=$true)][string]$GamePath,
    [string]$SyncLibPath='',
    [string]$CompilerPath='C:\Program Files\Unity\Hub\Editor\2020.3.23f1\Editor\Data\Tools\Roslyn\csc.exe',
    [switch]$CompileOnly
)
$ErrorActionPreference='Stop'
if([string]::IsNullOrWhiteSpace($SyncLibPath)){
    $SyncLibPath=Join-Path $PSScriptRoot 'Dependencies\SyncLib.dll'
}
if(-not(Test-Path -LiteralPath $SyncLibPath -PathType Leaf)){throw 'Provide SyncLib 1.1.1 with -SyncLibPath or Dependencies\SyncLib.dll.'}
$SyncLibPath=(Resolve-Path -LiteralPath $SyncLibPath).Path
$GamePath=(Resolve-Path -LiteralPath $GamePath).Path
$CompilerPath=(Resolve-Path -LiteralPath $CompilerPath).Path
$bundle=Join-Path $PSScriptRoot 'Builds\hang-glider'
if(-not(Test-Path -LiteralPath $bundle) -and -not $CompileOnly){throw 'Build the hang glider visual bundle in Unity first.'}
$serverGeometry=Join-Path $PSScriptRoot 'Builds\hang-glider-workbench.bin'
if(-not(Test-Path -LiteralPath $serverGeometry -PathType Leaf) -and -not $CompileOnly){
    throw 'Restore the released Workbench/v1 asset at src/Builds/hang-glider-workbench.bin. See README.md.'
}
New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot 'bin') -Force | Out-Null
foreach($role in @('Client')){
    $sources=@(Join-Path $PSScriptRoot 'AssemblyInfo.cs';Join-Path $PSScriptRoot 'Core.cs')
    $sources+=Join-Path $PSScriptRoot '../Unity/Assets/Editor/GliderAirframe.cs'
    foreach($folder in @('Runtime','Client')){
        $folderPath=Join-Path $PSScriptRoot $folder
        if(Test-Path -LiteralPath $folderPath){$sources+=Get-ChildItem -LiteralPath $folderPath -Filter '*.cs' | ForEach-Object {$_.FullName}}
    }
    $arguments=@('/nologo','/target:library','/langversion:latest','/nostdlib+','/optimize+',('/define:'+$role.ToUpperInvariant()),('/out:"'+(Join-Path $PSScriptRoot ('bin\HangGlider.dll'))+'"'))
    if(Test-Path -LiteralPath $bundle){$arguments+='/resource:"'+$bundle+'",HangGlider.Resources.glider'}
    if(Test-Path -LiteralPath $serverGeometry){$arguments+='/resource:"'+$serverGeometry+'",HangGlider.Resources.workbench'}
    $arguments+=Get-ChildItem -LiteralPath (Join-Path $GamePath 'A Township Tale_Data\Managed') -Filter '*.dll' | ForEach-Object {'/reference:"'+$_.FullName+'"'}
    foreach($name in @('MelonLoader.dll','0Harmony.dll')){$arguments+='/reference:"'+(Join-Path $GamePath ('MelonLoader\net35\'+$name))+'"'}
    $arguments+='/reference:"'+$SyncLibPath+'"'
    $arguments+='/reference:"'+(Join-Path $PSScriptRoot 'Dependencies\ATT-Workshop-Utilities.dll')+'"'
    $arguments+=$sources | ForEach-Object {'"'+$_+'"'}
    $response=Join-Path $PSScriptRoot ('bin\'+$role+'.rsp');Set-Content -LiteralPath $response -Value $arguments
    & $CompilerPath ('@'+$response)
    if($LASTEXITCODE -ne 0){throw "$role hang glider compilation failed"}
}

