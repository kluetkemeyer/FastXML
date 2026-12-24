#Requires -Version 7.2
using namespace Microsoft.CodeAnalysis
param([string]$Directory)
$ErrorActionPreference = 'Stop'

# Read metadata without running module initializers from the consumer or its dependencies.
$format = [SymbolDisplayFormat]::CSharpErrorMessageFormat.
    WithMemberOptions('IncludeAccessibility,IncludeParameters,IncludeType,IncludeModifiers,IncludeConstantValue,IncludeRef').
    WithParameterOptions('IncludeModifiers,IncludeType,IncludeName,IncludeDefaultValue').
    WithGenericsOptions('IncludeTypeParameters,IncludeTypeConstraints,IncludeVariance').
    WithKindOptions('IncludeTypeKeyword')
$format = [SymbolDisplayFormat]::new($format.GlobalNamespaceStyle, $format.TypeQualificationStyle,
    $format.GenericsOptions, $format.MemberOptions, $format.DelegateStyle, $format.ExtensionMethodStyle,
    $format.ParameterOptions, 'ShowReadWriteDescriptor', $format.LocalOptions, $format.KindOptions, $format.MiscellaneousOptions)
$references = foreach ($file in Get-ChildItem "$Directory/FastXml.*.dll") {
    [MetadataReference]::CreateFromFile($file.FullName)
}
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('Api').AddReferences([MetadataReference[]]$references)
$compilation = $compilation.AddReferences([MetadataReference]::CreateFromFile([object].Assembly.Location),
    [MetadataReference]::CreateFromFile("$PSHOME/System.Runtime.dll"))
# Traverse nested namespaces such as FastXml.Generation.
function Get-ApiNamespace($root) {
    foreach ($child in $root.GetNamespaceMembers()) {
        $child
        Get-ApiNamespace $child
    }
}
foreach ($reference in $references) {
    $assembly = $compilation.GetAssemblyOrModuleSymbol($reference)
    "[$($assembly.Name)]"
    foreach ($namespace in Get-ApiNamespace $assembly.GlobalNamespace) {
        foreach ($type in ([INamespaceOrTypeSymbol]$namespace).GetTypeMembers() | Sort-Object MetadataName -CaseSensitive) {
            if ($type.DeclaredAccessibility -ne 'Public') { continue }
            $modifier = if ($type.IsStatic) { 'static ' } elseif ($type.TypeKind -eq 'Class' -and $type.IsSealed) { 'sealed ' } elseif ($type.TypeKind -eq 'Class' -and $type.IsAbstract) { 'abstract ' }
            $modifier + [Microsoft.CodeAnalysis.CSharp.SymbolDisplay]::ToDisplayString($type, $format)
            $members = foreach ($member in ([INamespaceOrTypeSymbol]$type).GetMembers()) {
                if ($member.DeclaredAccessibility -in 'Public','Protected','ProtectedOrInternal' -and !$member.AssociatedSymbol) {
                    '    ' + [Microsoft.CodeAnalysis.CSharp.SymbolDisplay]::ToDisplayString($member, $format)
                }
            }
            $lines = [string[]]@($members)
            [Array]::Sort($lines, [StringComparer]::Ordinal)
            $lines
        }
    }
}
