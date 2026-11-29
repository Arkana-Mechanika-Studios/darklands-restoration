using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Darklands.Workshop.Cards;

/// <summary>
/// Where the card database is kept between runs: an SQLite file in the Workshop's own folder (<see cref="FileName"/>), one table per
/// kind of row (cards, blocks, texts, exits with their conditions, world-state access, state items, their writers and readers, the
/// scripts' notes, meta), built again when the game folder, the sources or the tables' version changed. It holds the player's texts,
/// so it stays on the player's computer; nothing ships it. Lists inside a row (themes, pictures, option lines) are JSON arrays.
/// </summary>
public static class CardDatabaseStore
{
    /// <summary>The file name of the stored database.</summary>
    public const string FileName = "cards.db";

    private const string Schema = """
        CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
        CREATE TABLE cards (number INTEGER PRIMARY KEY, msg_name TEXT NOT NULL, class TEXT NOT NULL, summary TEXT NOT NULL,
            src_file TEXT NOT NULL, src_line INTEGER NOT NULL, text_source TEXT NOT NULL, status TEXT NOT NULL,
            themes TEXT NOT NULL, flags TEXT NOT NULL, pictures TEXT NOT NULL, files TEXT NOT NULL, other_entries TEXT NOT NULL,
            mode_entries TEXT NOT NULL);
        CREATE TABLE blocks (file TEXT NOT NULL, idx INTEGER NOT NULL, opening TEXT NOT NULL, options TEXT NOT NULL, text TEXT NOT NULL,
            status TEXT NOT NULL, refs TEXT NOT NULL, menu_twins TEXT NOT NULL, themes TEXT NOT NULL, PRIMARY KEY (file, idx));
        CREATE TABLE texts (id INTEGER PRIMARY KEY, card INTEGER NOT NULL, block INTEGER, expression TEXT NOT NULL, file TEXT NOT NULL,
            via TEXT NOT NULL, menu_line INTEGER, src_file TEXT NOT NULL, src_line INTEGER NOT NULL, verdict TEXT NOT NULL);
        CREATE TABLE exits (id INTEGER PRIMARY KEY, from_card INTEGER NOT NULL, to_card INTEGER, special TEXT NOT NULL, expression TEXT NOT NULL,
            menu_line INTEGER, src_file TEXT NOT NULL, src_line INTEGER NOT NULL, verdict TEXT NOT NULL);
        CREATE TABLE conditions (owner TEXT NOT NULL, owner_id INTEGER NOT NULL, ord INTEGER NOT NULL, text TEXT NOT NULL,
            verdict TEXT NOT NULL, why TEXT NOT NULL, PRIMARY KEY (owner, owner_id, ord));
        CREATE TABLE access (id INTEGER PRIMARY KEY, card INTEGER NOT NULL, key TEXT NOT NULL, kind TEXT NOT NULL, expression TEXT NOT NULL,
            detail TEXT NOT NULL, menu_line INTEGER, src_file TEXT NOT NULL, src_line INTEGER NOT NULL, verdict TEXT NOT NULL, why TEXT NOT NULL);
        CREATE TABLE states (key TEXT PRIMARY KEY, label TEXT NOT NULL, category TEXT NOT NULL, verdict TEXT NOT NULL,
            state_values TEXT NOT NULL, bits TEXT NOT NULL, data TEXT NOT NULL);
        CREATE TABLE sites (id INTEGER PRIMARY KEY, key TEXT NOT NULL, role TEXT NOT NULL, kind TEXT NOT NULL, place TEXT NOT NULL,
            card INTEGER, detail TEXT NOT NULL, src_file TEXT NOT NULL, src_line INTEGER NOT NULL, live INTEGER NOT NULL, verdict TEXT NOT NULL);
        CREATE TABLE notes (id INTEGER PRIMARY KEY, card INTEGER NOT NULL, kind TEXT NOT NULL, text TEXT NOT NULL,
            src_file TEXT NOT NULL, src_line INTEGER NOT NULL, annotates TEXT NOT NULL);
        CREATE INDEX texts_block ON texts (file, block);
        CREATE INDEX exits_to ON exits (to_card);
        CREATE INDEX sites_key ON sites (key);
        """;

    /// <summary>Writes <paramref name="database"/> to <paramref name="path"/> (a temporary file first, then moved over).</summary>
    public static void Save(CardDatabase database, string path, string stamp)
    {
        ArgumentNullException.ThrowIfNull(database);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.Delete(temporary);
        using (var connection = Open(temporary, SqliteOpenMode.ReadWriteCreate))
        {
            Run(connection, Schema);
            using var transaction = connection.BeginTransaction();
            var meta = new Dictionary<string, string>(database.Meta) { ["stamp"] = stamp };
            Insert(connection, "INSERT INTO meta VALUES ($a, $b)", meta.Select(m => new object?[] { m.Key, m.Value }));
            Insert(connection, "INSERT INTO cards VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i, $j, $k, $l, $m, $n)", database.Cards.Select(c => new object?[]
            {
                c.Number, c.MsgName, c.Class, c.Summary, c.At.File, c.At.Line, c.TextSource, c.Status, Json(c.Themes), Json(c.Flags), Json(c.Pictures), Json(c.Files), Json(c.OtherEntries), Json(c.ModeEntries),
            }));
            Insert(connection, "INSERT INTO blocks VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i)", database.Blocks.Select(b => new object?[]
            {
                b.File, b.Index, b.Opening, Json(b.Options), b.Text, b.Status, Json(b.Refs), Json(b.MenuTwins), Json(b.Themes),
            }));
            Insert(connection, "INSERT INTO texts VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i, $j)", database.Texts.Select((t, i) => new object?[]
            {
                i, t.Card, t.Block, t.Expression, t.File, t.Via, t.MenuLine, t.At.File, t.At.Line, t.Verdict,
            }));
            Insert(connection, "INSERT INTO exits VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i)", database.Exits.Select((e, i) => new object?[]
            {
                i, e.From, e.To, e.Special, e.Expression, e.MenuLine, e.At.File, e.At.Line, e.Verdict,
            }));
            Insert(connection, "INSERT INTO conditions VALUES ($a, $b, $c, $d, $e, $f)",
                database.Texts.SelectMany((t, i) => t.Conditions.Select((c, k) => new object?[] { "text", i, k, c.Text, c.Verdict, c.Why }))
                .Concat(database.Exits.SelectMany((e, i) => e.Conditions.Select((c, k) => new object?[] { "exit", i, k, c.Text, c.Verdict, c.Why }))));
            Insert(connection, "INSERT INTO access VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i, $j, $k)", database.Access.Select((a, i) => new object?[]
            {
                i, a.Card, a.Key, a.Kind, a.Expression, a.Detail, a.MenuLine, a.At.File, a.At.Line, a.Verdict, a.Why,
            }));
            Insert(connection, "INSERT INTO states VALUES ($a, $b, $c, $d, $e, $f, $g)", database.States.Select(s => new object?[]
            {
                s.Key, s.Label, s.Category, s.Verdict, Json(s.Values), Json(s.Bits), s.Data,
            }));
            Insert(connection, "INSERT INTO sites VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i, $j, $k)", database.Sites.Select((s, i) => new object?[]
            {
                i, s.Key, s.Role, s.Kind, s.Where, s.Card, s.Detail, s.At.File, s.At.Line, s.Live ? 1 : 0, s.Verdict,
            }));
            Insert(connection, "INSERT INTO notes VALUES ($a, $b, $c, $d, $e, $f, $g)", database.Notes.Select((n, i) => new object?[]
            {
                i, n.Card, n.Kind, n.Text, n.At.File, n.At.Line, n.Annotates,
            }));
            transaction.Commit();
        }
        // the file is free once its connections are gone from the pool
        SqliteConnection.ClearAllPools();
        File.Move(temporary, path, overwrite: true);
    }

    /// <summary>The database at <paramref name="path"/> when it is there, of this version and of <paramref name="stamp"/>; else null.</summary>
    public static CardDatabase? Load(string path, string stamp)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            using var connection = Open(path, SqliteOpenMode.ReadOnly);
            var meta = Rows(connection, "SELECT key, value FROM meta", r => (r.GetString(0), r.GetString(1))).ToDictionary(m => m.Item1, m => m.Item2);
            if (meta.GetValueOrDefault("stamp") != stamp || meta.GetValueOrDefault("schema") != CardDatabaseBuilder.SchemaVersion.ToString(CultureInfo.InvariantCulture))
            {
                return null;
            }
            var conditions = Rows(connection, "SELECT owner, owner_id, text, verdict, why FROM conditions ORDER BY owner, owner_id, ord",
                r => (Owner: r.GetString(0), Id: r.GetInt32(1), Condition: new Condition(r.GetString(2), r.GetString(3), r.GetString(4))))
                .ToLookup(c => (c.Owner, c.Id), c => c.Condition);
            return new CardDatabase
            {
                Meta = meta,
                Cards = Rows(connection, "SELECT * FROM cards ORDER BY number", r => new CardRow
                {
                    Number = r.GetInt32(0),
                    MsgName = r.GetString(1),
                    Name = r.GetString(1),
                    Class = r.GetString(2),
                    Summary = r.GetString(3),
                    At = new Spot(r.GetString(4), r.GetInt32(5)),
                    TextSource = r.GetString(6),
                    Status = r.GetString(7),
                    Themes = List<string>(r, 8),
                    Flags = List<string>(r, 9),
                    Pictures = List<string>(r, 10),
                    Files = List<string>(r, 11),
                    OtherEntries = List<string>(r, 12),
                    ModeEntries = List<string>(r, 13),
                }),
                Blocks = Rows(connection, "SELECT * FROM blocks ORDER BY file, idx", r => new BlockRow
                {
                    File = r.GetString(0),
                    Index = r.GetInt32(1),
                    Opening = r.GetString(2),
                    Options = List<string>(r, 3),
                    Text = r.GetString(4),
                    Status = r.GetString(5),
                    Refs = List<string>(r, 6),
                    MenuTwins = List<int>(r, 7),
                    Themes = List<string>(r, 8),
                }),
                Texts = Rows(connection, "SELECT * FROM texts ORDER BY id", r => new TextUse
                {
                    Card = r.GetInt32(1),
                    Block = Int(r, 2),
                    Expression = r.GetString(3),
                    File = r.GetString(4),
                    Via = r.GetString(5),
                    MenuLine = Int(r, 6),
                    At = new Spot(r.GetString(7), r.GetInt32(8)),
                    Verdict = r.GetString(9),
                    Conditions = [.. conditions[("text", r.GetInt32(0))]],
                }),
                Exits = Rows(connection, "SELECT * FROM exits ORDER BY id", r => new ExitRow
                {
                    From = r.GetInt32(1),
                    To = Int(r, 2),
                    Special = r.GetString(3),
                    Expression = r.GetString(4),
                    MenuLine = Int(r, 5),
                    At = new Spot(r.GetString(6), r.GetInt32(7)),
                    Verdict = r.GetString(8),
                    Conditions = [.. conditions[("exit", r.GetInt32(0))]],
                }),
                Access = Rows(connection, "SELECT * FROM access ORDER BY id", r => new AccessRow
                {
                    Card = r.GetInt32(1),
                    Key = r.GetString(2),
                    Kind = r.GetString(3),
                    Expression = r.GetString(4),
                    Detail = r.GetString(5),
                    MenuLine = Int(r, 6),
                    At = new Spot(r.GetString(7), r.GetInt32(8)),
                    Verdict = r.GetString(9),
                    Why = r.GetString(10),
                }),
                States = Rows(connection, "SELECT * FROM states", r => new StateRow
                {
                    Key = r.GetString(0),
                    Label = r.GetString(1),
                    Category = r.GetString(2),
                    Verdict = r.GetString(3),
                    Values = List<string>(r, 4),
                    Bits = List<string>(r, 5),
                    Data = r.GetString(6),
                }),
                Sites = Rows(connection, "SELECT * FROM sites ORDER BY id", r => new StateSiteRow
                {
                    Key = r.GetString(1),
                    Role = r.GetString(2),
                    Kind = r.GetString(3),
                    Where = r.GetString(4),
                    Card = Int(r, 5),
                    Detail = r.GetString(6),
                    At = new Spot(r.GetString(7), r.GetInt32(8)),
                    Live = r.GetInt32(9) != 0,
                    Verdict = r.GetString(10),
                }),
                Notes = Rows(connection, "SELECT * FROM notes ORDER BY id", r => new NoteRow(r.GetInt32(1), r.GetString(2), r.GetString(3), new Spot(r.GetString(4), r.GetInt32(5)), r.GetString(6))),
            };
        }
        catch (Exception e) when (e is SqliteException or IOException or JsonException or InvalidCastException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            SqliteConnection.ClearAllPools();
        }
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Run(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static readonly string[] Names = ["$a", "$b", "$c", "$d", "$e", "$f", "$g", "$h", "$i", "$j", "$k", "$l", "$m", "$n"];

    private static void Insert(SqliteConnection connection, string sql, IEnumerable<object?[]> rows)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        SqliteParameter[]? parameters = null;
        foreach (var row in rows)
        {
            if (parameters is null)
            {
                parameters = [.. row.Select((_, i) => command.Parameters.Add(new SqliteParameter { ParameterName = Names[i] }))];
                command.Prepare();
            }
            for (var i = 0; i < row.Length; i++)
            {
                parameters[i].Value = row[i] ?? DBNull.Value;
            }
            command.ExecuteNonQuery();
        }
    }

    private static List<T> Rows<T>(SqliteConnection connection, string sql, Func<SqliteDataReader, T> read)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
        {
            result.Add(read(reader));
        }
        return result;
    }

    private static int? Int(SqliteDataReader r, int column) => r.IsDBNull(column) ? null : r.GetInt32(column);

    private static string Json<T>(IEnumerable<T> list) => JsonSerializer.Serialize(list);

    private static List<T> List<T>(SqliteDataReader r, int column) => JsonSerializer.Deserialize<List<T>>(r.GetString(column)) ?? [];

    /// <summary>
    /// What the stored database was built from: the game folder, its MSGFILES and DARKLAND.LOC, and the newest card script. A change
    /// of any builds it again.
    /// </summary>
    public static string Stamp(string sourceRoot, string? gameFolder)
    {
        var parts = new List<string> { $"schema {CardDatabaseBuilder.SchemaVersion}", Path.GetFullPath(sourceRoot) };
        if (gameFolder is not null)
        {
            parts.Add(Path.GetFullPath(gameFolder));
            foreach (var name in new[] { "MSGFILES", "DARKLAND.LOC", "DARKLAND.CTY" })
            {
                var file = Directory.Exists(gameFolder) ? Directory.EnumerateFiles(gameFolder).FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) : null;
                parts.Add(file is null ? name + " -" : $"{name} {new FileInfo(file).Length} {File.GetLastWriteTimeUtc(file).Ticks}");
            }
        }
        var src = Path.Combine(sourceRoot, "src");
        if (Directory.Exists(src))
        {
            var newest = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
            parts.Add(newest.Ticks.ToString(CultureInfo.InvariantCulture));
        }
        return string.Join("|", parts);
    }
}
