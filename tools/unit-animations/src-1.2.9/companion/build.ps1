param(
    [string]$GameRoot='D:/SteamLibrary/steamapps/common/broken_arrow',
    [string]$RefPath=(Join-Path $PSScriptRoot '../../.build/ref/net6.0'),
    [string]$Output=(Join-Path $PSScriptRoot 'FA099bAnimationFix.dll'),
    [switch]$WheelTest,
    [switch]$PoolProbe
)
$ErrorActionPreference='Stop'
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
$paths=@((Get-ChildItem "$RefPath/*.dll").FullName)
foreach($name in 'MelonLoader','0Harmony','Il2CppInterop.Runtime'){$paths+="$GameRoot/MelonLoader/net6/$name.dll"}
foreach($name in 'Assembly-CSharp','Il2CppBrokenArrow','Il2CppDefaultEcs','Il2CppGalaxyCoreCommon','Il2CppNetworkCommon','Il2Cppmscorlib','Il2CppSystem','Il2CppSystem.Core','Il2CppUniTask','Il2CppGalaxyCoreLib','Unity.ResourceManager','Unity.Addressables','UnityEngine.CoreModule','UnityEngine.ParticleSystemModule','UnityEngine.AnimationModule'){
    $paths+="$GameRoot/MelonLoader/Il2CppAssemblies/$name.dll"
}
$refs=[Microsoft.CodeAnalysis.MetadataReference[]]@($paths|ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_)})
$source=@("$PSScriptRoot/AnimationFix.cs","$PSScriptRoot/WheelRoll.cs")
$parse=[Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithPreprocessorSymbols([string[]]@('FA129_COMPANION'))
if($WheelTest){$parse=$parse.WithPreprocessorSymbols([string[]]@('WHEEL_TEST'))}
else{$source+=@("$PSScriptRoot/ScopedFlash.cs","$PSScriptRoot/muzzles/MuzzleVisuals.cs","$PSScriptRoot/muzzles/MuzzleRecipes.g.cs")}
$assembly='FA099bAnimationFix'
if($PoolProbe){$source=@("$PSScriptRoot/../QA/pool/PoolProbe.cs");$assembly='PoolProbe'}
$trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@($source|ForEach-Object {
  [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($_),$parse,[IO.Path]::GetFileName($_))})
$opt=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithAllowUnsafe($true).WithDeterministic($true)
$comp=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create($assembly,$trees,$refs,$opt)
$buf=[IO.MemoryStream]::new()
try{$r=$comp.Emit($buf);if(!$r.Success){throw (($r.Diagnostics | Where-Object Severity -eq Error) -join [Environment]::NewLine)}
    [IO.File]::WriteAllBytes($Output,$buf.ToArray())}finally{$buf.Dispose()}
Get-FileHash -LiteralPath $Output
