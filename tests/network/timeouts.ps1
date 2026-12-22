# Run with PowerShell 7.4+ and the prepared Unity 6 Managed directory from BUILD.md.
# Example: pwsh -NoProfile -File tests/network/timeouts.ps1 -Managed $managed
# No SDK, Steam login, native game process or writable game directory required.
param([Parameter(Mandatory)][string] $Managed)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path "$PSScriptRoot/../../SeamlessCoop").Path
$managedPath = (Resolve-Path -LiteralPath $Managed).Path
$test = Join-Path $PSScriptRoot 'TimeoutTests.cs'

# Compile production sources and the fixture together so the test can use internal APIs.
$compiler = @'
using System;
using System.IO;
using System.Linq;
using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

public static class NetworkTestRunner {
    public static void Run(string source, string test, string[] libraries) {
        var options = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.CSharp12)
            .WithPreprocessorSymbols("HK_UNITY6");
        var files = Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories)
            .Where(file => !Path.GetRelativePath(source, file).Split(Path.DirectorySeparatorChar)
                .Any(part => part == "bin" || part == "obj")).Append(test);
        var compilation = CSharpCompilation.Create("HKMP",
            files.Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file), options, file)),
            libraries.Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var resources = Directory.EnumerateFiles(Path.Combine(source, "Resource"), "*.json")
            .Select(path => new ResourceDescription("Hkmp.Resource." + Path.GetFileName(path),
                () => File.OpenRead(path), true));
        using var image = new MemoryStream();
        var result = compilation.Emit(image, manifestResources: resources);
        if (!result.Success) throw new Exception(string.Join(Environment.NewLine,
            result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
        Console.WriteLine("PASS in-memory compilation");

        image.Position = 0;
        var context = new AssemblyLoadContext("network-tests", isCollectible: true);
        context.Resolving += (loader, name) => {
            var path = libraries.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name.Name);
            return path == null ? null : loader.LoadFromAssemblyPath(path);
        };
        try {
            var entry = context.LoadFromStream(image).GetType("TimeoutTests", true).GetMethod("Run");
            ((Action)entry.CreateDelegate(typeof(Action)))();
        } finally {
            context.Unload();
        }
    }
}
'@
$refs = @("$PSHOME/Microsoft.CodeAnalysis.dll", "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll")
$refs += (Get-ChildItem "$PSHOME/ref" -Filter '*.dll').FullName
Add-Type -TypeDefinition $compiler -ReferencedAssemblies $refs -CompilerOptions '/nowarn:1701,1702'

[xml] $project = Get-Content -Raw "$source/SeamlessCoop.csproj"
$libraries = foreach ($hint in $project.SelectNodes('//Reference/HintPath')) {
    Join-Path $managedPath ($hint.InnerText -replace '^.*[\\/]', '')
}
$libraries += (Get-ChildItem -LiteralPath $managedPath -Filter 'System*.dll').FullName
$libraries += 'mscorlib.dll', 'netstandard.dll', 'Mods/SeamlessCoop/BouncyCastle.Cryptography.dll' |
    ForEach-Object { Join-Path $managedPath $_ }
[NetworkTestRunner]::Run($source, $test, $libraries)
