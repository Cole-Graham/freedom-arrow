#requires -Version 7.0
param(
    [string]$ReferenceRoot,
    [string]$Output,
    [string]$SourceFile = 'PivotDriver.cs',
    [string]$GameRoot,
    [string]$Net6ReferencePath
)

$ErrorActionPreference = 'Stop'
if ($ReferenceRoot -and $GameRoot) { throw 'Choose -GameRoot or -ReferenceRoot.' }
if (!$ReferenceRoot -and !$GameRoot) {
    $ReferenceRoot = Join-Path $PSScriptRoot '../.build'
    if (!(Test-Path -LiteralPath $ReferenceRoot)) {
        throw 'Pass -GameRoot pointing to the game development copy and -Net6ReferencePath pointing to ref/net6.0.'
    }
}
[xml]$project = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'FAUnitAnimationPivots.csproj') -Raw
if ($GameRoot) {
    $game = (Resolve-Path -LiteralPath $GameRoot).Path
    if (!$Net6ReferencePath) {
        $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
        if ($dotnet) {
            $packs = Join-Path (Split-Path $dotnet.Source) 'packs/Microsoft.NETCore.App.Ref'
            $pack = Get-ChildItem -LiteralPath $packs -Directory -Filter '6.0.*' -ErrorAction SilentlyContinue |
                Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
            if ($pack) { $Net6ReferencePath = Join-Path $pack.FullName 'ref/net6.0' }
        }
    }
    if (!$Net6ReferencePath) { throw 'Pass -Net6ReferencePath pointing to the .NET 6 reference pack ref/net6.0 directory.' }
} else {
    $build = (Resolve-Path -LiteralPath $ReferenceRoot).Path
    if (!$Net6ReferencePath) { $Net6ReferencePath = Join-Path $build 'ref/net6.0' }
}
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
$paths = @((Get-ChildItem -LiteralPath $Net6ReferencePath -Filter '*.dll' -File).FullName)
foreach ($reference in $project.Project.ItemGroup.Reference) {
    if ($GameRoot) {
        $path = $reference.HintPath.Replace('$(GameRoot)', $game)
    } else {
        $relative = $reference.HintPath.Replace('$(GameRoot)/','').Replace('MelonLoader/Il2CppAssemblies/','Il2CppAssemblies/')
        $path = Join-Path $build $relative
    }
    $paths += (Resolve-Path -LiteralPath $path).Path
}
$probe = [IO.Path]::GetFileName($SourceFile)
if (!$Output) {
    $leaf = if ($probe -eq 'PivotDriver.cs') { 'FAUnitAnimationPivots.dll' } else { [IO.Path]::ChangeExtension($probe,'.dll') }
    $Output = Join-Path $PSScriptRoot $leaf
}
if ($probe -ne 'PivotDriver.cs') {
    $assemblies = if ($GameRoot) { Join-Path $game 'MelonLoader/Il2CppAssemblies' } else { Join-Path $build 'Il2CppAssemblies' }
    foreach ($name in 'Assembly-CSharp','Il2CppSystem','Il2CppSystem.Core','Il2CppUniTask') {
        $paths += (Resolve-Path -LiteralPath (Join-Path $assemblies "$name.dll")).Path
    }
}
$references = [Microsoft.CodeAnalysis.MetadataReference[]]@(
    $paths | ForEach-Object { [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_) })
$file = Join-Path $PSScriptRoot $SourceFile
$sources = @($file)
if ($SourceFile -eq 'PivotDriver.cs') {
    $sources = @($project.Project.ItemGroup.Compile | ForEach-Object { Join-Path $PSScriptRoot $_.Include })
}
if ($probe -in 'StationCheck.cs','HeliCabinCheck.cs','HeliPodCheck.cs','RackArmoryDemo.cs','PhotoFleetCheck.cs') {
    $sources += Join-Path $PSScriptRoot 'QA/NativeAssembly.cs'
}
if ($probe -eq 'StationCheck.cs') {
    $sources += Join-Path $PSScriptRoot 'QA/DetailCheck.cs'
    $sources += Join-Path $PSScriptRoot 'QA/NativeVisualCheck.cs'
    $sources += Join-Path $PSScriptRoot 'QA/AxisGeometry.cs'
}
$Output = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
$trees = foreach ($source in $sources) {
    $sourceName = [IO.Path]::GetRelativePath($PSScriptRoot, $source).Replace('\','/')
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
        [IO.File]::ReadAllText($source), [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default, $sourceName)
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true).WithAllowUnsafe($true)
$compiler = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create(([IO.Path]::GetFileNameWithoutExtension($Output)),
    [Microsoft.CodeAnalysis.SyntaxTree[]]@($trees), $references, $options)
$stream = [IO.MemoryStream]::new()
try {
    $result = $compiler.Emit($stream)
    if (!$result.Success) {
        throw (($result.Diagnostics | Where-Object Severity -eq 'Error') -join [Environment]::NewLine)
    }
    [IO.Directory]::CreateDirectory((Split-Path -Parent $Output)) | Out-Null
    [IO.File]::WriteAllBytes($Output, $stream.ToArray())
    Get-FileHash -LiteralPath $Output
} finally {
    $stream.Dispose()
}

