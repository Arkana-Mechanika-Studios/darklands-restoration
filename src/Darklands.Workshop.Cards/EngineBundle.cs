using System.IO.Compression;
using System.Reflection;
using Darklands.CardMap;

namespace Darklands.Workshop.Cards;

/// <summary>
/// The card engine's bundle: everything the card map's engine reads, carried inside the Workshop so that a published single-file
/// Workshop can build the card database on the player's machine, from the player's own game folder.
/// </summary>
/// <remarks>
/// <para>
/// The database itself is never shipped: it holds the original card texts and place names from the player's files. What is
/// shipped instead is what the engine needs to build it, embedded at build time by the <c>CardsBundle</c> target of this project:
/// </para>
/// <list type="bullet">
/// <item><c>cards-sources.zip</c>: <c>src/**/*.cs</c> exactly as committed at the Workshop's commit (our own code; no game text);</item>
/// <item><c>cards-references.zip</c>: the .NET reference assemblies to compile those sources against, because a single-file
/// program does not list the runtime's own assemblies;</item>
/// <item><c>cards-commit.txt</c>: the commit both were made at.</item>
/// </list>
/// <para>
/// The first time the Cards page needs them, they are unpacked into the Workshop's data folder, one folder per commit
/// (<c>engine-&lt;commit&gt;</c>). A Workshop run from the repository reads the repository and the runtime's assemblies instead.
/// </para>
/// </remarks>
// Not in the original: the Workshop's Cards page (design 2026-11-29, the user's option A).
public static class EngineBundle
{
    // the embedded resources' names (LogicalName in the project file)
    private const string SourcesResource = "cards-sources.zip";
    private const string ReferencesResource = "cards-references.zip";
    private const string CommitResource = "cards-commit.txt";

    // inside an unpacked folder: the reference assemblies' subfolder, and the file that says the unpacking finished
    private const string ReferencesSubfolder = "ref";
    private const string CompleteMarker = ".complete";

    private static Assembly ThisAssembly => typeof(EngineBundle).Assembly;

    /// <summary>The commit the bundle was made at, or null when this build carries no bundle.</summary>
    public static string? Commit => ReadCommit();

    /// <summary>
    /// Does this build carry the bundle? A build made where git could see the repository does; one made from a source tarball
    /// does not, and the Cards page then says so.
    /// </summary>
    public static bool Available =>
        Commit is not null
        && HasResource(SourcesResource)
        && HasResource(ReferencesResource);

    /// <summary>
    /// Does the runtime list its own assemblies (a normal program does; a single-file program does not)? When it does, the engine
    /// compiles the card scripts against them and needs no reference assemblies of the bundle.
    /// </summary>
    public static bool RuntimeListsAssemblies =>
        AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string { Length: > 0 };

    /// <summary>Can the engine compile the card scripts now: with the runtime's assemblies, or with the bundle's reference assemblies.</summary>
    public static bool CanBind => RuntimeListsAssemblies || SourceSet.ReferencesFolder is not null;

    /// <summary>The folder this bundle's commit is unpacked into, under the Workshop's data folder <paramref name="dataFolder"/>.</summary>
    public static string FolderIn(string dataFolder) => Path.Combine(dataFolder, $"engine-{Commit}");

    /// <summary>
    /// Unpacks the bundle into <paramref name="dataFolder"/> (once per commit: a folder unpacked before is used as it is) and lets the
    /// engine use its reference assemblies when the runtime lists none. Returns the folder that holds the sources' <c>src/</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">This build carries no bundle.</exception>
    /// <exception cref="IOException">The data folder cannot be written (no space, read only).</exception>
    public static string Unpack(string dataFolder)
    {
        if (!Available)
        {
            throw new InvalidOperationException("this Workshop carries no card engine bundle");
        }
        var target = FolderIn(dataFolder);
        if (!IsUnpacked(target))
        {
            UnpackInto(target);
        }
        UseReferences(target);
        return target;
    }

    /// <summary>
    /// Lets the engine compile against the reference assemblies unpacked in <paramref name="unpackedFolder"/>, when the runtime lists
    /// none of its own (a single-file program).
    /// </summary>
    public static void UseReferences(string unpackedFolder)
    {
        if (!RuntimeListsAssemblies || SourceSet.ReferencesFolderFirst)
        {
            SourceSet.ReferencesFolder = Path.Combine(unpackedFolder, ReferencesSubfolder);
        }
    }

    /// <summary>
    /// For the tests: makes the engine compile against the bundle's reference assemblies even though the test process lists the
    /// runtime's (as a single-file program must); <c>false</c> puts it back.
    /// </summary>
    internal static void BindAsSingleFile(bool on)
    {
        SourceSet.ReferencesFolderFirst = on;
        if (!on)
        {
            SourceSet.ReferencesFolder = null;
        }
    }

    private static bool IsUnpacked(string folder) => File.Exists(Path.Combine(folder, CompleteMarker));

    // Unpacks into a new folder beside the target first and moves it into place only when it is whole, so a Workshop closed
    // halfway never leaves a half-unpacked folder in use. A target left by such a run (it has no marker) is replaced: it is the
    // Workshop's own data, made again from the bundle.
    private static void UnpackInto(string target)
    {
        var partial = $"{target}.partial-{Guid.NewGuid():N}";
        Directory.CreateDirectory(partial);
        Extract(SourcesResource, partial);
        Extract(ReferencesResource, Path.Combine(partial, ReferencesSubfolder));
        File.WriteAllText(Path.Combine(partial, CompleteMarker), Commit);

        if (Directory.Exists(target))
        {
            Directory.Delete(target, recursive: true);
        }
        Directory.Move(partial, target);
    }

    private static void Extract(string resource, string folder)
    {
        using var stream = ThisAssembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"the card engine bundle lacks {resource}");
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        Directory.CreateDirectory(folder);
        zip.ExtractToDirectory(folder, overwriteFiles: true);
    }

    private static bool HasResource(string name) => ThisAssembly.GetManifestResourceInfo(name) is not null;

    private static string? ReadCommit()
    {
        using var stream = ThisAssembly.GetManifestResourceStream(CommitResource);
        if (stream is null)
        {
            return null;
        }
        using var reader = new StreamReader(stream);
        var commit = reader.ReadToEnd().Trim();
        return commit.Length > 0 ? commit : null;
    }
}
