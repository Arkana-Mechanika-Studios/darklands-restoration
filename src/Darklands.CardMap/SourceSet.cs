using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Darklands.CardMap;

/// <summary>
/// The C# of the repository's src/ folder, parsed and bound as one compilation (as the faithfulness structure scan does):
/// every card script, the card engine and the rules they call, with their constants and symbols.
/// </summary>
internal sealed class SourceSet
{
    private readonly Dictionary<SyntaxTree, SemanticModel> _models = [];

    private SourceSet(string root, CSharpCompilation compilation)
    {
        Root = root;
        Compilation = compilation;
        foreach (var tree in compilation.SyntaxTrees)
        {
            _models[tree] = compilation.GetSemanticModel(tree);
        }
        // references the map cannot bind (package types of the hosts) leave those calls out
        BindingErrors = compilation.GetDiagnostics().Count(d => d.Severity == DiagnosticSeverity.Error);
    }

    /// <summary>The repository root (the folder holding src/).</summary>
    public string Root { get; }

    public CSharpCompilation Compilation { get; }

    /// <summary>How many binding errors the compilation has (the hosts' package types; they do not touch the cards).</summary>
    public int BindingErrors { get; }

    public IEnumerable<SyntaxTree> Trees => _models.Keys;

    /// <summary>
    /// A folder of reference assemblies to compile the sources against when the runtime does not list its own (a single-file
    /// program lists none; the Workshop's card engine bundle sets this to the reference assemblies it carries). Null: the
    /// runtime's own assemblies are used.
    /// </summary>
    public static string? ReferencesFolder { get; set; }

    /// <summary>
    /// For the tests: use <see cref="ReferencesFolder"/> even where the runtime lists its own assemblies, as a single-file program
    /// must.
    /// </summary>
    internal static bool ReferencesFolderFirst { get; set; }

    /// <summary>Parses and binds every .cs file under <paramref name="root"/>/src (bin and obj left out).</summary>
    public static SourceSet Load(string root)
    {
        root = Path.GetFullPath(root);
        var options = new CSharpParseOptions(LanguageVersion.Preview);
        var sep = Path.DirectorySeparatorChar;
        var trees = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{sep}obj{sep}") && !f.Contains($"{sep}bin{sep}"))
            .Order(StringComparer.Ordinal)
            .Select(f => CSharpSyntaxTree.ParseText(File.ReadAllText(f), options, f))
            .ToList();
        trees.Add(CSharpSyntaxTree.ParseText(
            "global using System; global using System.Collections.Generic; global using System.IO; global using System.Linq;"
            + " global using System.Threading; global using System.Threading.Tasks;", options, "GlobalUsings.cs"));
        var references = ReferenceAssemblyPaths().Select(p => MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create("card-map", trees, references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));
        return new SourceSet(root, compilation);
    }

    // The assemblies to compile the sources against: the runtime's own, as it lists them (TRUSTED_PLATFORM_ASSEMBLIES), or, where
    // it lists none (a single-file program), the reference assemblies of ReferencesFolder.
    private static string[] ReferenceAssemblyPaths()
    {
        var listed = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
        if (listed is { Length: > 0 } && !ReferencesFolderFirst)
        {
            return listed.Split(Path.PathSeparator);
        }
        if (ReferencesFolder is { } folder && Directory.Exists(folder))
        {
            return Directory.GetFiles(folder, "*.dll");
        }
        throw new InvalidOperationException(
            "no assemblies to compile the card scripts against: a single-file program lists none, and no SourceSet.ReferencesFolder is set");
    }

    public SemanticModel Model(SyntaxNode node) => _models[node.SyntaxTree];

    public ISymbol? Symbol(SyntaxNode node)
    {
        var info = Model(node).GetSymbolInfo(node);
        return info.Symbol ?? (info.CandidateSymbols.Length > 0 ? info.CandidateSymbols[0] : null);
    }

    /// <summary>The repository-relative path of a tree, with forward slashes.</summary>
    public string Relative(SyntaxTree tree) =>
        tree.FilePath.Length == 0 || !Path.IsPathRooted(tree.FilePath)
            ? tree.FilePath
            : Path.GetRelativePath(Root, tree.FilePath).Replace('\\', '/');

    public SourceSpot Spot(SyntaxNode node) =>
        new(Relative(node.SyntaxTree), node.GetLocation().GetLineSpan().StartLinePosition.Line + 1);

    public INamedTypeSymbol? Type(string metadataName) => Compilation.GetTypeByMetadataName(metadataName);

    /// <summary>The project a tree belongs to (the folder under src/), e.g. Darklands.Cards.</summary>
    public string Project(SyntaxTree tree)
    {
        var rel = Relative(tree);
        var parts = rel.Split('/');
        return parts.Length > 1 && parts[0] == "src" ? parts[1] : "";
    }
}
