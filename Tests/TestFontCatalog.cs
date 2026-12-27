using System.Net;
using System.Text;
using RayTracer.Fonts;
using Typography.OpenFont;

namespace Tests;

/// <summary>
/// These tests cover the font catalog being shared by several runs of the ray tracer at once: each finds it whole
/// whenever it looks, and none loses what another has added.  Each run is stood for by a manager of its own, all of
/// them on a folder made for the test -- never the user's own -- and Google by something that answers as it does.
/// </summary>
[TestClass]
public class TestFontCatalog
{
    private string _directory;
    private byte[] _font;

    [TestInitialize]
    public void MakeFolder()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"font-catalog-{Guid.NewGuid():N}");
        _font = SmallestFont();
    }

    [TestCleanup]
    public void RemoveFolder()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    private string CatalogPath => Path.Combine(_directory, "fonts.json");

    private static FaceIdentifier Face(string family, FontWeight weight = FontWeight.Regular)
    {
        return new FaceIdentifier { FamilyName = family, Weight = (int) weight, Italic = false };
    }

    private static List<string> FamiliesIn(FontManager manager)
    {
        return manager.Catalog.FontFamilies.Select(family => family.Name).Order().ToList();
    }

    /// <summary>
    /// The names of everything in the folder but the catalog and its lock.
    /// </summary>
    private List<string> FontFiles()
    {
        return Directory.GetFiles(_directory)
            .Select(Path.GetFileName)
            .Where(name => name is not "fonts.json" and not "fonts.lock")
            .Order()
            .ToList();
    }

    private string FontToImport()
    {
        string path = Path.Combine(_directory, "..", $"font-to-import-{Guid.NewGuid():N}.ttf");

        File.WriteAllBytes(path, _font);

        return path;
    }

    /// <summary>
    /// Answers for a font's style sheet and for its file as Google does, the file's name being the family's.
    /// </summary>
    private HttpResponseMessage Google(string url)
    {
        const string family = "?family=";

        if (!url.Contains(family))
            return new HttpResponseMessage { Content = new ByteArrayContent(_font) };

        string name = url[(url.IndexOf(family, StringComparison.Ordinal) + family.Length)..]
            .Replace(":ital,wght@", "-").Replace(',', '-').Replace("+", "");

        return new HttpResponseMessage
        {
            Content = new StringContent($"@font-face {{\n  src: url(https://fonts/{name}.ttf) format('truetype');\n}}")
        };
    }

    private static HttpResponseMessage NothingThere(string url)
    {
        return new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("Not here.") };
    }

    /// <summary>
    /// The smallest font file the reader will take: one empty glyph, and the tables that say so.
    /// </summary>
    private static byte[] SmallestFont()
    {
        (string Tag, byte[] Data)[] tables =
        [
            ("OS/2", new byte[96]),
            ("cmap", Shorts(0, 1, 3, 1, 0, 12, 4, 24, 0, 2, 2, 0, 0, 0xFFFF, 0, 0xFFFF, 1, 0)),
            ("glyf", new byte[4]),
            ("head", Shorts(
                1, 0, 1, 0, 0, 0, 0x5F0F, 0x3CF5, 0, 1000, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 2, 0, 0)),
            ("hhea", Shorts(1, 0, 800, 0xFF38, 0, 500, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1)),
            ("hmtx", Shorts(500, 0)),
            ("loca", Shorts(0, 0)),
            ("maxp", Shorts(1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
            ("name", Shorts(0, 0, 6)),
            ("post", Shorts(3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0))
        ];
        List<byte> header = [..Shorts(1, 0, tables.Length, 128, 3, 32)];
        List<byte> body = [];
        int start = 12 + 16 * tables.Length;

        foreach ((string tag, byte[] data) in tables)
        {
            int at = start + body.Count;

            header.AddRange(Encoding.ASCII.GetBytes(tag));
            header.AddRange(Shorts(0, 0, at >> 16, at & 0xFFFF, 0, data.Length));
            body.AddRange(data);

            while (body.Count % 4 != 0)
                body.Add(0);
        }

        return [..header, ..body];
    }

    private static byte[] Shorts(params int[] values)
    {
        return values.SelectMany(value => new[] { (byte) (value >> 8), (byte) value }).ToArray();
    }

    /// <summary>
    /// Runs things at the same moment, each on a thread of its own, and passes on the first failure.
    /// </summary>
    private static void AtOnce(int count, Action<int> action)
    {
        using Barrier start = new (count);
        List<Exception> failures = [];
        List<Thread> threads = Enumerable.Range(0, count)
            .Select(index => new Thread(() =>
            {
                try
                {
                    start.SignalAndWait();
                    action(index);
                }
                catch (Exception exception)
                {
                    lock (failures)
                        failures.Add(exception);
                }
            }))
            .ToList();

        threads.ForEach(thread => thread.Start());
        threads.ForEach(thread => thread.Join());

        if (failures.Count > 0)
            Assert.Fail($"{failures.Count} of {count} failed, the first with: {failures[0]}");
    }

    [TestMethod]
    public void TestTheCatalogIsNeverFoundEmptyOrInPart()
    {
        // One run adds and removes a kerning pair over and over, rewriting the catalog each time, while others
        // start up.  Rewritten where it stood, the catalog was empty for a moment, and a run that read it then
        // died with nothing said but that an object reference was not set.
        FontManager writer = new (_directory, Google);
        KerningPair pair = new () { Left = 'A', Right = 'V', Kern = -80 };

        for (int family = 0; family < 40; family++)
            writer.FetchTypeFace(Face($"Family {family}"));

        bool done = false;

        AtOnce(4, index =>
        {
            if (index == 0)
            {
                try
                {
                    for (int time = 0; time < 100; time++)
                    {
                        writer.AddKerningPair(Face("Family 0"), pair);
                        writer.RemoveKerningPair(Face("Family 0"), pair);
                    }
                }
                finally
                {
                    Volatile.Write(ref done, true);
                }

                return;
            }

            while (!Volatile.Read(ref done))
            {
                string text = File.ReadAllText(CatalogPath);

                Assert.IsTrue(text.StartsWith('{') && text.EndsWith('}'), $"part of a catalog was read: '{text}'");
                Assert.HasCount(40, new FontManager(_directory, NothingThere).Catalog.FontFamilies);
            }
        });
    }

    [TestMethod]
    public void TestRunsAddingFontsTogetherLoseNone()
    {
        // Every run has read the catalog, as empty, before any of them adds to it.
        const int count = 12;
        List<FontManager> runs = Enumerable.Range(0, count)
            .Select(_ => new FontManager(_directory, Google))
            .ToList();

        AtOnce(count, index =>
        {
            Assert.IsNotNull(runs[index].GetTypeFace(Face($"Family {index}")));
            Assert.IsNotNull(runs[index].GetTypeFace(
                Face("In Common", index % 2 == 0 ? FontWeight.Regular : FontWeight.Bold)));
        });

        List<string> expected = Enumerable.Range(0, count).Select(index => $"Family {index}")
            .Append("In Common").Order().ToList();
        FontManager after = new (_directory, NothingThere);

        CollectionAssert.AreEqual(expected, FamiliesIn(after));

        // A face they all wanted is there once, not once for each that fetched it.
        Assert.HasCount(2, after.Catalog.FontFamilies.Single(family => family.Name == "In Common").Faces);

        // Every font file is there under its own name, with nothing left over from writing it.
        Assert.HasCount(count + 2, FontFiles());
        Assert.IsTrue(FontFiles().All(name => name.EndsWith(".ttf")), string.Join(", ", FontFiles()));
    }

    [TestMethod]
    public void TestRunsFetchingOneFontTogetherAllGetItWhole()
    {
        // Each once wrote the file where it stood, emptying it under any that had it already and was reading it.
        for (int time = 0; time < 10; time++)
        {
            FaceIdentifier face = Face($"Family {time}");
            List<FontManager> runs = Enumerable.Range(0, 8)
                .Select(_ => new FontManager(_directory, Google))
                .ToList();

            AtOnce(runs.Count, index => Assert.IsNotNull(runs[index].GetTypeFace(face)));
        }

        Assert.HasCount(10, FontFiles());
    }

    [TestMethod]
    public void TestAFontBeingReplacedIsAlwaysFoundWhole()
    {
        // The other runs go on reading the font's file while one fetches it again and again.
        FaceIdentifier face = Face("Replaced");
        FontManager writer = new (_directory, Google);

        writer.FetchTypeFace(face);

        bool done = false;

        AtOnce(4, index =>
        {
            if (index == 0)
            {
                try
                {
                    for (int time = 0; time < 100; time++)
                        writer.FetchTypeFace(face);
                }
                finally
                {
                    Volatile.Write(ref done, true);
                }

                return;
            }

            FontManager reader = new (_directory, NothingThere);

            while (!Volatile.Read(ref done))
                Assert.IsNotNull(reader.GetTypeFace(face));
        });
    }

    [TestMethod]
    public void TestAFontAnotherRunHasAddedIsNotFetchedAgain()
    {
        FontManager early = new (_directory, url => throw new Exception($"{url} was fetched."));

        new FontManager(_directory, Google).FetchTypeFace(Face("Late"));

        Assert.IsNotNull(early.GetTypeFace(Face("Late")));
    }

    [TestMethod]
    public void TestAnUnreadableCatalogIsSaidToBeSo()
    {
        Directory.CreateDirectory(_directory);

        foreach (string damaged in new[] { "", "{ \"FontFamilies\": [ { \"Na", "{ \"FontFamilies\": [] }] }" })
        {
            File.WriteAllText(CatalogPath, damaged);

            Exception refusal = Assert.ThrowsExactly<Exception>(() => new FontManager(_directory, Google));

            StringAssert.Contains(refusal.Message, CatalogPath);
            StringAssert.Contains(refusal.Message, "cannot be read");

            // What is there may hold kerning pairs worth mending it for, so it is left alone.
            Assert.AreEqual(damaged, File.ReadAllText(CatalogPath));
        }

        // One with nothing in it is not damaged; nor is there anything wrong with there being none.
        File.WriteAllText(CatalogPath, "{ }");
        Assert.HasCount(0, new FontManager(_directory, Google).Catalog.FontFamilies);

        File.Delete(CatalogPath);
        Assert.HasCount(0, new FontManager(_directory, Google).Catalog.FontFamilies);
    }

    [TestMethod]
    public void TestACatalogBeingWrittenByAnOlderRayTracerIsWaitedFor()
    {
        // An older one empties the catalog and then fills it.
        new FontManager(_directory, Google).FetchTypeFace(Face("Kept"));

        string whole = File.ReadAllText(CatalogPath);

        File.WriteAllText(CatalogPath, "");

        Thread older = new (() =>
        {
            Thread.Sleep(100);
            File.WriteAllText(CatalogPath, whole);
        });

        older.Start();

        CollectionAssert.AreEqual(new[] { "Kept" }, FamiliesIn(new FontManager(_directory, Google)));

        older.Join();
    }

    [TestMethod]
    public void TestAFontFileThatIsNotThereIsSaidToBeSo()
    {
        FontManager manager = new (_directory, Google);

        manager.FetchTypeFace(Face("Gone"));

        File.Delete(Path.Combine(_directory, FontFiles().Single()));

        Exception refusal = Assert.ThrowsExactly<Exception>(() => manager.GetTypeFace(Face("Gone")));

        StringAssert.Contains(refusal.Message, "Gone, Regular");
        StringAssert.Contains(refusal.Message, "missing or damaged");
        StringAssert.Contains(refusal.Message, "--fetch");

        // And doing as it says mends it.
        manager.FetchTypeFace(Face("Gone"));

        Assert.IsNotNull(manager.GetTypeFace(Face("Gone")));
    }

    [TestMethod]
    public void TestAFontReplacedKeepsItsKerningAndOneThatCannotBeHadIsLeft()
    {
        FontManager manager = new (_directory, Google);
        FaceIdentifier face = Face("Kerned");

        manager.FetchTypeFace(face);
        manager.AddKerningPair(face, new KerningPair { Left = 'A', Right = 'V', Kern = -80 });

        // Fetched again, it comes under another name; the old file, which nothing names now, goes.
        string before = FontFiles().Single();
        const string newer = "src: url(https://fonts/newer.ttf) format('truetype');";
        FontManager later = new (_directory, url => url.Contains("?family=")
            ? new HttpResponseMessage { Content = new StringContent(newer) }
            : Google(url));

        later.FetchTypeFace(face);

        Assert.AreNotEqual("newer.ttf", before);
        Assert.AreEqual("newer.ttf", FontFiles().Single());
        Assert.AreEqual(-80, later.GetFontFace(face, false).GetKerning().GetKern('A', 'V'));

        // Neither one that is not there, nor one that is not a font, takes its place.
        foreach (Func<string, HttpResponseMessage> get in new Func<string, HttpResponseMessage>[]
                 {
                     NothingThere,
                     url => url.Contains("?family=")
                         ? Google(url)
                         : new HttpResponseMessage { Content = new StringContent("<html>Please sign in.</html>") }
                 })
        {
            Assert.ThrowsExactly<Exception>(() => new FontManager(_directory, get).FetchTypeFace(face));

            FontManager after = new (_directory, NothingThere);

            Assert.AreEqual("newer.ttf", FontFiles().Single());
            Assert.IsNotNull(after.GetTypeFace(face));
            Assert.AreEqual(-80, after.GetFontFace(face, false).GetKerning().GetKern('A', 'V'));
        }
    }

    [TestMethod]
    public void TestImportingAndRemovingAFont()
    {
        string path = FontToImport();

        try
        {
            FontManager manager = new (_directory, NothingThere);

            manager.ImportTypeFace(Face("My Own"), path);

            Assert.AreEqual("my-own-regular.ttf", FontFiles().Single());
            Assert.IsNotNull(manager.GetTypeFace(Face("My Own")));

            // It is not imported twice unless that is asked for, and nor is the file of another font's taken, though
            // the two come out with the one name.
            StringAssert.Contains(
                Assert.ThrowsExactly<Exception>(() => manager.ImportTypeFace(Face("My Own"), path)).Message,
                "already registered");
            StringAssert.Contains(
                Assert.ThrowsExactly<Exception>(() => manager.ImportTypeFace(Face("my-own"), path)).Message,
                "already that of a My Own font face");

            manager.ImportTypeFace(Face("My Own"), path, true);
            manager.ImportTypeFace(Face("My Own", FontWeight.Bold), path);

            CollectionAssert.AreEqual(new[] { "My Own" }, FamiliesIn(manager));
            CollectionAssert.AreEqual(new[] { "my-own-bold.ttf", "my-own-regular.ttf" }, FontFiles());

            // Each file goes with its face, and the family with the last of them.
            manager.RemoveFontFace(Face("My Own"));
            CollectionAssert.AreEqual(new[] { "my-own-bold.ttf" }, FontFiles());

            manager.RemoveFontFace(Face("My Own", FontWeight.Bold));
            Assert.HasCount(0, FontFiles());
            Assert.HasCount(0, new FontManager(_directory, NothingThere).Catalog.FontFamilies);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void TestAChangeThatFailsChangesNothingAndLetsGoOfTheLock()
    {
        FontManager manager = new (_directory, Google);

        manager.FetchTypeFace(Face("Kept"));

        string before = File.ReadAllText(CatalogPath);

        Assert.ThrowsExactly<ArgumentException>(() => manager.AddKerningPair(
            Face("Unknown"), new KerningPair { Left = 'A', Right = 'V', Kern = -80 }));

        Assert.AreEqual(before, File.ReadAllText(CatalogPath));

        // Still held, the lock would keep this waiting until it was refused.
        manager.FetchTypeFace(Face("Added"));

        CollectionAssert.AreEqual(new[] { "Added", "Kept" }, FamiliesIn(manager));
    }
}
