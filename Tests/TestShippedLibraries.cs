using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using RayTracer.Basics;
using RayTracer.Graphics;
using RayTracer.ImageIO;
using RayTracer.Options;
using RayTracer.Parser;
using RayTracer.Pigments;
using RayTracer.Renderer;

namespace Tests;

/// <summary>
/// These tests cover the libraries that ship with the ray tracer.
/// <para>
/// A shipped library is documentation that runs.  Every other kind of example can go stale quietly --
/// a snippet in a page is only read by people -- but this one is imported by scenes, so a name that
/// stops resolving is a scene that stops rendering.  What is checked here is therefore not that the
/// skies look nice, which no test can say, but that every name the library holds out is a name a scene
/// can actually take, and that the file travels inside the assembly so that installing it works
/// wherever the ray tracer was installed to.
/// </para>
/// </summary>
[TestClass]
public class TestShippedLibraries
{
    private string _directory;

    [TestInitialize]
    public void CreateWorkingDirectory()
    {
        _directory = Path.Combine(Path.GetTempPath(), $"library-tests-{Guid.NewGuid():N}");

        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void RemoveWorkingDirectory()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    /// <summary>
    /// Walks up from wherever the tests are running to find the root of the repository.
    /// </summary>
    private static string RepositoryRoot
    {
        get
        {
            DirectoryInfo directory = new (AppContext.BaseDirectory);

            while (directory is not null &&
                   !File.Exists(Path.Combine(directory.FullName, "RayTracer.csproj")))
                directory = directory.Parent;

            Assert.IsNotNull(directory, "could not find the repository root from the test's location");

            return directory.FullName;
        }
    }

    /// <summary>
    /// The libraries as they sit in the repository, which is where they are written and read.
    /// </summary>
    private static string[] Shipped => Directory
        .EnumerateFiles(Path.Combine(RepositoryRoot, "Libraries"), "*.igl")
        .Order()
        .ToArray();

    [TestMethod]
    public void TestEveryShippedLibraryTravelsInsideTheAssembly()
    {
        // They are embedded rather than copied beside the program, so that installing them does not
        // depend on where the ray tracer was put or what directory it was run from.  A library added
        // to the folder and left out of the project file would install as nothing at all.
        Assembly assembly = typeof(LibraryLocator).Assembly;
        string prefix = $"{assembly.GetName().Name}.Libraries.";
        HashSet<string> carried = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix))
            .Select(name => name[prefix.Length..])
            .ToHashSet();

        foreach (string library in Shipped)
        {
            Assert.IsTrue(carried.Contains(Path.GetFileName(library)),
                $"{Path.GetFileName(library)} is in the Libraries folder but not in the assembly");
        }

        Assert.IsNotEmpty(Shipped, "there are no shipped libraries at all");
    }

    [TestMethod]
    public void TestEveryNameAShippedLibraryHoldsCanBeImported()
    {
        // The whole promise of a library, checked by keeping it: every name it defines is asked for by
        // name, all at once, and the scene has to render.  A definition that was renamed, or that
        // leans on something the library forgot to define, fails here rather than in somebody's scene.
        foreach (string library in Shipped)
        {
            string[] names = NamesDefinedIn(library);

            Assert.IsNotEmpty(names, $"{Path.GetFileName(library)} defines nothing");

            // Both ways a library is reached.  A scene may keep one beside it, and that is the case
            // this test used to check; but the way a *shipped* library is actually used is from
            // somewhere else entirely, and a library that leant on being beside the scene -- one
            // naming an image by a relative path, say -- would pass the first and fail the second.
            AssertEveryNameImports(library, names, beside: true);
            AssertEveryNameImports(library, names, beside: false);
        }
    }

    /// <summary>
    /// **What a documented example runs, and why this exists.**  Importing a name is not the same as
    /// using it.  A value is worked out as the library is read, so a broken one fails on import and
    /// the test above catches it; a `function` and a `primitive` are not -- they carry their body
    /// until something calls them, so one leaning on a name that is not there imports perfectly well
    /// and fails in the scene that first calls it.  Measured, not assumed: pointing `Flag`'s body at
    /// a function that does not exist leaves every import test passing.
    /// <para>
    /// So the bodies are reached the only way they can be, by calling them -- and what calls them is
    /// the example each library's documentation shows, which has to work anyway.  It keeps the
    /// documentation honest in the same motion.
    /// </para>
    /// <para>
    /// **What it still does not reach**, and the number is worth knowing rather than assuming: a
    /// definition no documented example calls.  Breaking `Flag`'s body fails this test, because the
    /// cloth example flies a flag; breaking `SheetRise`'s does not, because nothing shown calls it.
    /// Closing that gap the rest of the way would mean calling every primitive with arguments of the
    /// right shape, which nothing here can guess -- so what a library shows is what a library is held
    /// to.
    /// </para>
    /// </summary>
    [TestMethod]
    public void TestEveryExampleTheLibraryDocumentationShowsStillRuns()
    {
        string page = Path.Combine(RepositoryRoot, "docs", "libraries.md");
        HashSet<string> shipped = Shipped
            .Select(Path.GetFileNameWithoutExtension)
            .ToHashSet();

        foreach (string library in Shipped)
            File.Copy(library, Path.Combine(_directory, Path.GetFileName(library)), true);

        int ran = 0;

        foreach (string example in ScenesShownIn(page))
        {
            string named = Regex.Match(example, "^import '([^']+)'").Groups[1].Value;

            // The page also shows a library of the reader's own making, and the ones brought across
            // from POV-Ray, neither of which ships here.
            if (!shipped.Contains(named))
                continue;

            string scene = Path.Combine(_directory, "example.igl");

            File.WriteAllText(scene,
                "camera { location [0, 2, -8]  look at [0, 0.5, 0] }\n" +
                "point light { location [-5, 8, -7] }\n" + example + "\n");

            string error = Render(scene);

            Assert.IsNull(error, $"the '{named}' example in libraries.md no longer runs: {error}");

            ran++;
        }

        Assert.IsTrue(ran >= 15,
            $"only {ran} documented examples were found to run, which is too few to be reading the " +
            "page properly");
    }

    /// <summary>
    /// The scene examples a documentation page shows: its plain fenced blocks -- not the ones marked
    /// as shell commands -- that begin by importing something.
    /// </summary>
    private static IEnumerable<string> ScenesShownIn(string page)
    {
        List<string> lines = [];
        bool inside = false;
        bool plain = false;

        foreach (string line in File.ReadAllLines(page))
        {
            if (line.StartsWith("```"))
            {
                if (inside)
                {
                    string block = string.Join("\n", lines);

                    if (plain && block.TrimStart().StartsWith("import '"))
                        yield return block;

                    lines.Clear();
                    inside = false;
                }
                else
                {
                    inside = true;
                    plain = line.Trim() == "```";
                }

                continue;
            }

            if (inside)
                lines.Add(line);
        }
    }

    /// <summary>
    /// Every name a library holds out, whichever sort it is.
    /// <para>
    /// **All three sorts, which is the point.**  This used to look only for <c>Name =</c>, so it saw
    /// the values and things a library defines and none of its primitives or functions.  That is a
    /// weaker check for those two than it looks -- a primitive's body is not read until it is called,
    /// so this says only that the name is there to be had, and
    /// <see cref="TestEveryExampleTheLibraryDocumentationShowsStillRuns"/> is what reaches the body.
    /// </para>
    /// </summary>
    private static string[] NamesDefinedIn(string library)
    {
        string text = File.ReadAllText(library);

        // Only at the start of a line, so that an assignment inside a primitive's body -- which is
        // a local of that primitive and not a name the library holds out -- is passed over.
        return Regex.Matches(text, @"(?m)^([A-Za-z_][A-Za-z0-9_]*)\s*=")
            .Concat(Regex.Matches(text, @"(?m)^(?:primitive|function)\s+([A-Za-z_][A-Za-z0-9_]*)"))
            .Select(match => match.Groups[1].Value)
            .Distinct()
            .Order()
            .ToArray();
    }

    /// <summary>
    /// Writes a scene that asks a library for every name at once and checks that it renders, with the
    /// library either beside the scene or in a directory of its own.
    /// </summary>
    private void AssertEveryNameImports(string library, string[] names, bool beside)
    {
        string name = Path.GetFileNameWithoutExtension(library);
        string where = beside ? "beside the scene" : "away from the scene";
        string sceneDirectory = Path.Combine(_directory, beside ? "beside" : "scene");
        string libraryDirectory = beside ? sceneDirectory : Path.Combine(_directory, "libraries");

        Directory.CreateDirectory(sceneDirectory);
        Directory.CreateDirectory(libraryDirectory);
        File.Copy(library, Path.Combine(libraryDirectory, Path.GetFileName(library)), true);

        string scene = Path.Combine(sceneDirectory, "scene.igl");
        string asked = beside ? name : $"../libraries/{name}";

        File.WriteAllText(scene,
            $"import '{asked}' {{ {string.Join(", ", names)} }}\n" +
            "camera { location [0, 1, -5]  look at [0, 0, 0] }\n" +
            "point light { location [-5, 5, -5] }\n" +
            "sphere { material { pigment Red } }\n");

        string error = Render(scene);

        Assert.IsNull(error, $"{Path.GetFileName(library)}, {where}: {error}");
    }

    [TestMethod]
    public void TestEverySkyInTheDaylightLibraryLightsAScene()
    {
        // A sky and the light that goes with it are two halves of one thing, and the pairing is by
        // name -- "ClearMorning" and "ClearMorningLight".  A sky whose light was misnamed would import
        // perfectly well and then leave the scene lit by nothing, so the pairs are rendered rather
        // than merely read.
        string library = Shipped.First(path => Path.GetFileName(path) == "daylight.igl");
        string[] skies = Regex
            .Matches(File.ReadAllText(library), @"(?m)^([A-Za-z]+) = pigment ")
            .Select(match => match.Groups[1].Value)
            .ToArray();

        Assert.IsTrue(skies.Length >= 6, $"expected a spread of skies, and found {skies.Length}");

        File.Copy(library, Path.Combine(_directory, "daylight.igl"), true);

        foreach (string sky in skies)
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'daylight' { {{sky}}, {{sky}}Light }
                context { angles are degrees }
                camera { location [0, 2, -8]  look at [0, 1, 0]  field of view 45 }
                background {{sky}}
                light {{sky}}Light
                plane { material { pigment [0.45, 0.45, 0.42] } }
                sphere { material { pigment [0.8, 0.3, 0.2] }  translate Y 1 }
                """);

            Assert.IsNull(Render(scene), $"{sky} and {sky}Light should make a scene together");
        }
    }

    [TestMethod]
    public void TestEverySkyKeepsItsSunOnTheSideTheDocumentationSaysItIs()
    {
        // The documentation tells an author to face what they want lit toward +Z, because every sky
        // here has its sun on that side.  That is a promise about six numbers in one file, and a
        // number is exactly the sort of thing that gets nudged -- so it is checked rather than
        // trusted.  An author who followed the advice and got a silhouette would have no way of
        // knowing the advice had gone stale.
        MatchCollection suns = Regex.Matches(
            File.ReadAllText(Shipped.First(path => Path.GetFileName(path) == "daylight.igl")),
            @"(?m)^([A-Za-z]+) = pigment physical sky \{\s*sun elevation ([-\d.]+)\s+sun azimuth ([-\d.]+)");

        Assert.IsTrue(suns.Count >= 6, $"expected the physical skies, and found {suns.Count}");

        foreach (Match sun in suns)
        {
            PhysicalSkyPigment sky = new ()
            {
                SunElevation = double.Parse(sun.Groups[2].Value),
                SunAzimuth = double.Parse(sun.Groups[3].Value)
            };

            Assert.IsTrue(sky.TowardSun.Z >= 0,
                $"{sun.Groups[1].Value} has its sun toward {sky.TowardSun}, which the documentation " +
                "says no sky here does; either move it back or rewrite what libraries.md promises");
        }
    }

    [TestMethod]
    public void TestAnAzimuthPointsWhereTheDocumentationSaysItDoes()
    {
        // The table in libraries.md, held against the thing it describes.  A compass with -Z for north.
        foreach ((double azimuth, double x, double z) in new[]
                 {
                     (0.0, 0.0, -1.0), (90.0, 1.0, 0.0), (180.0, 0.0, 1.0), (270.0, -1.0, 0.0)
                 })
        {
            Vector toward = new PhysicalSkyPigment { SunElevation = 0, SunAzimuth = azimuth }.TowardSun;

            Assert.IsTrue(Math.Abs(toward.X - x) < 0.001 && Math.Abs(toward.Z - z) < 0.001,
                $"an azimuth of {azimuth} points {toward}, and the documentation says [{x}, 0, {z}]");
        }
    }

    /// <summary>
    /// The trees the library holds out, written down rather than read out of the library.
    /// <para>
    /// Naming them here is the point.  A test that learns the species from the file it is testing
    /// cannot notice a rename -- it simply tests whatever it finds -- and these names are a promise to
    /// every scene that imports them, so changing one should be a failure and not a shrug.
    /// </para>
    /// </summary>
    private static readonly string[] Species =
    [
        "Elm", "Oak", "Birch", "Fir", "Pine", "Willow", "Poplar", "Maple", "Palm", "Beech", "Aspen",
        "UmbrellaPine", "Cypress"
    ];

    /// <summary>
    /// The ones that do not answer the season the way a broadleaf does.  The conifers keep their
    /// needles and take snow; a palm ignores the word altogether.
    /// </summary>
    private static readonly string[] Evergreens = ["Fir", "Pine", "UmbrellaPine", "Cypress"];

    /// <summary>
    /// A snag, the dead tree, is no species -- it keeps no leaves to answer the season by -- but it grows in every
    /// season and every variant, and its variants are trees of their own: the margin of a field stands variant 4.
    /// </summary>
    [TestMethod]
    public void TestASnagGrowsInEverySeasonAndVariant()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trees.igl"),
            Path.Combine(_directory, "trees.igl"), true);

        foreach (string season in new[] { "summer", "autumn", "winter", "spring" })
        {
            foreach (int variant in new[] { 1, 2, 3, 4 })
                Assert.IsNull(Grow("Snag", season, variant), $"a snag should grow in {season}, variant {variant}");
        }

        Assert.IsTrue(Differs(Picture("Snag", "summer", 1), Picture("Snag", "summer", 4)),
            "a snag's variants 1 and 4 grew the same tree");
    }

    [TestMethod]
    public void TestEveryTreeGrowsInEverySeason()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trees.igl"),
            Path.Combine(_directory, "trees.igl"), true);

        foreach (string tree in Species)
        {
            foreach (string season in new[] { "summer", "autumn", "fall", "winter", "spring" })
                Assert.IsNull(Grow(tree, season), $"{tree} should grow in {season}");
        }
    }

    [TestMethod]
    public void TestEachSeasonLooksLikeItselfAndNoOther()
    {
        // That a tree renders in winter says nothing.  A season whose name stopped matching falls
        // through to the default and grows a spring tree instead, which renders perfectly well and is
        // wrong -- and comparing it against summer would not notice, since spring does not look like
        // summer either.  So every season is held against every other, which is the only comparison
        // that catches one quietly becoming another.
        //
        // "fall" is the exception and is held the other way: it names the same arm as "autumn", so the
        // two must come out *identical*.  Drop one of the two words and this is what says so.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trees.igl"),
            Path.Combine(_directory, "trees.igl"), true);

        string[] seasons = ["summer", "autumn", "winter", "spring"];

        foreach (string tree in Species)
        {
            // A fir makes a different promise from the others and is held to that one.  It keeps its
            // needles, so spring, summer and autumn are the same tree -- and it takes snow, so winter
            // is not.  Both halves matter: a fir that differed in autumn would have lost its needles,
            // and one that did not differ in winter would have lost its snow.
            // A palm makes no promise about the season at all -- it sheds and grows fronds the year
            // round -- so every season must come out *identical*, winter included.  This is the only
            // one held that way, and it is worth holding: a palm that quietly answered the word would
            // be a palm that had picked up a broadleaf's habits.
            if (tree == "Palm")
            {
                Canvas always = Picture(tree, "summer");

                foreach (string season in new[] { "autumn", "spring", "winter" })
                {
                    Assert.IsFalse(Differs(always, Picture(tree, season)),
                        $"a palm takes no notice of the season and should look the same in {season}");
                }

                continue;
            }

            if (Evergreens.Contains(tree))
            {
                Canvas evergreen = Picture(tree, "summer");

                foreach (string season in new[] { "autumn", "spring" })
                {
                    Assert.IsFalse(Differs(evergreen, Picture(tree, season)),
                        $"a {tree} keeps its needles and should look the same in {season}");
                }

                Assert.IsTrue(Differs(evergreen, Picture(tree, "winter")),
                    $"a {tree} should carry snow in winter");

                continue;
            }

            Canvas[] pictures = seasons.Select(season => Picture(tree, season)).ToArray();

            for (int one = 0; one < seasons.Length; one++)
            {
                for (int other = one + 1; other < seasons.Length; other++)
                {
                    Assert.IsTrue(Differs(pictures[one], pictures[other]),
                        $"a {tree} in {seasons[other]} looks exactly like one in {seasons[one]}");
                }
            }

            Assert.IsFalse(Differs(pictures[1], Picture(tree, "fall")),
                $"a {tree} in the fall should be the same as one in the autumn");
        }
    }

    /// <summary>
    /// Grows one tree of one species in one season, and hands back whatever stopped it.
    /// </summary>
    private string Grow(string tree, string season, int? variant = 2)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        // A null leaves that argument off altogether, which is how the defaults get tested.  They are
        // positional, so leaving the season off leaves the variant off too.
        string call = $"{tree}(8" +
                      (season is null ? "" : $", \'{season}\'") +
                      (season is null || variant is null ? "" : $", {variant}") + ")";

        File.WriteAllText(scene, $$"""
            import 'trees' { {{tree}} }
            context { angles are degrees  no gamma }
            camera { location [10, 5, -16]  look at [0, 4, 0]  field of view 45 }
            point light { location [-10, 14, -12] }
            background [0.5, 0.6, 0.8]
            object {{call}}
            """);

        return Render(scene);
    }

    /// <summary>
    /// Grows one and hands back the picture of it.
    /// </summary>
    private Canvas Picture(string tree, string season, int? variant = 2)
    {
        Assert.IsNull(Grow(tree, season, variant), $"{tree} should grow in {season}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// Reports whether two pictures differ anywhere worth noticing.
    /// </summary>
    private static bool Differs(Canvas first, Canvas second)
    {
        for (int x = 0; x < first.Width; x++)
        {
            for (int y = 0; y < first.Height; y++)
            {
                Color one = first.GetPixel(x, y);
                Color other = second.GetPixel(x, y);

                if (Math.Abs(one.Red - other.Red) + Math.Abs(one.Green - other.Green) +
                    Math.Abs(one.Blue - other.Blue) > 0.05)
                    return true;
            }
        }

        return false;
    }

    [TestMethod]
    public void TestATreeAskedForWithNoSeasonGrowsInSummer()
    {
        // Every tree takes the season last and defaults it, so most scenes never write one -- which
        // makes the default the season most trees in most scenes are actually in, and it should be the
        // same one for all of them.  A single tree defaulting differently is invisible while nothing
        // depends on the season and becomes a snow-laden fir in a summer stand the moment something
        // does.  That is not hypothetical: the fir defaulted to winter, harmlessly, right up until
        // winter grew snow.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trees.igl"),
            Path.Combine(_directory, "trees.igl"), true);

        foreach (string tree in Species)
        {
            Assert.IsFalse(Differs(Picture(tree, null), Picture(tree, "summer", null)),
                $"a {tree} asked for with no season should be the same as one in summer");
        }
    }

    [TestMethod]
    public void TestAGrownTreeStandsAsTallAsAskedInTheShapeOfItsKind()
    {
        // A grown tree's height is the room it was given less what its twigs stop short of, so it was
        // measured for every species and folded in, as the built trees' was against a post: asked for nine,
        // five oaks must stand nine on the whole, a single tree within an eighth either way.  (Unfolded, the
        // snags stood 7.89 for a nine and the boxwoods 10.8 for a ten.)  The shapes are the promise the names
        // make -- a beech about as broad as it is tall, a poplar barely a quarter as broad -- held to the
        // range five variants came out in, with room to spare; and the variant is a different tree.
        foreach (string library in new[] { "trees.igl", "undergrowth.igl" })
        {
            File.Copy(
                Shipped.First(path => Path.GetFileName(path) == library),
                Path.Combine(_directory, library), true);
        }

        foreach ((string library, string tree, double height, double narrowest, double broadest) in GrownKinds)
        {
            List<(double Up, double Across)> grown = Enumerable.Range(1, 5)
                .Select(variant => TreeSilhouette(library, tree, height, variant))
                .ToList();

            foreach ((double up, double across) in grown)
            {
                Assert.AreEqual(height, up, height * 0.12, $"a {tree}({height}) stands {up} tall");
                Assert.IsTrue(across >= height * narrowest && across <= height * broadest,
                    $"a {tree}({height}) is {across} across");
            }

            Assert.AreEqual(height, grown.Average(one => one.Up), height * 0.025,
                $"{tree}s asked for {height} stand {grown.Average(one => one.Up)} on the whole");
            Assert.IsTrue(grown.Distinct().Count() == grown.Count, $"two variants of a {tree} grew alike");
        }
    }

    /// <summary>
    /// Every plant grown rather than built, the library it is in, the height it is measured at, and how narrow
    /// and how broad one may come out, as a share of its height.
    /// </summary>
    private static readonly (string Library, string Tree, double Height, double Narrowest, double Broadest)[] GrownKinds =
    [
        // Broad ones: five variants came out between these, as a share of their height --
        ("trees", "Elm", 10, 0.75, 1.05),        // 0.87 to 0.93
        ("trees", "Oak", 9, 0.85, 1.40),         // 0.97 to 1.26: the broadest, its clumps flung wide
        ("trees", "Maple", 9, 0.72, 1.02),       // 0.84 to 0.91
        ("trees", "Beech", 9, 0.80, 1.15),       // 0.92 to 1.03
        ("trees", "Willow", 10, 0.75, 1.25),     // 0.86 to 1.10
        ("undergrowth", "Boxwood", 1.2, 0.92, 1.20), // 1.05 to 1.08: a dome a shade wider than tall
        // -- conifers and the dead in between --
        ("trees", "Fir", 11, 0.62, 0.86),        // 0.72 to 0.75
        ("trees", "Pine", 12, 0.50, 0.82),       // 0.59 to 0.71
        ("trees", "Snag", 9, 0.50, 0.95),        // 0.62 to 0.83
        ("trees", "UmbrellaPine", 12, 0.55, 0.83), // 0.64 to 0.72
        // -- and the narrow ones.
        ("trees", "Birch", 9, 0.35, 0.60),       // 0.44 to 0.49
        ("trees", "Aspen", 12, 0.25, 0.42),      // 0.30 to 0.36
        ("trees", "Poplar", 13, 0.20, 0.37),     // 0.27 to 0.31
        ("trees", "Cypress", 12, 0.18, 0.27)     // 0.22 to 0.23
    ];

    /// <summary>
    /// Grows one plant in summer and reports how tall it stands above the ground and how broad it is, looked at
    /// square on from far enough off that the view is parallel.  A snag takes no season, being dead.
    /// </summary>
    private (double Up, double Across) TreeSilhouette(string library, string tree, double height, int variant)
    {
        // Twenty-four times the height of a unit across 480 pixels -- a twentieth of a unit to each for a
        // tree, and less for a shrub -- the ground line across the middle of the picture's lower quarter.
        const int Pixels = 480;
        double across = height < 3 ? height * 2.4 : 24.0;
        double middle = across / 2 - across / 8;
        string scene = Path.Combine(_directory, "scene.igl");
        string call = $"{tree}({height}, 'summer', {variant})";

        File.WriteAllText(scene, $$"""
            import '{{library}}' { {{tree}} }
            context { angles are degrees  no gamma }
            orthographic camera { location [0, {{middle}}, -100]  look at [0, {{middle}}, 0]  field of view {{2 * Math.Atan(across / 200) * 180 / Math.PI}} }
            background [1, 1, 1]
            point light { location [0, 30, -100] }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, Pixels, Pixels), $"{tree} should grow");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int ground = (int) Math.Round(Pixels / 2.0 + middle * Pixels / across);
        int leftmost = Pixels, rightmost = -1, topmost = Pixels;

        for (int x = 0; x < Pixels; x++)
        for (int y = 0; y < ground; y++)
        {
            Color pixel = picture.GetPixel(x, y);

            if (pixel.Red >= 0.97 && pixel.Green >= 0.97 && pixel.Blue >= 0.97)
                continue;

            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
            topmost = Math.Min(topmost, y);
        }

        Assert.IsTrue(rightmost > leftmost, $"{tree} grew nothing at all");

        return ((ground - topmost) * across / Pixels, (rightmost - leftmost + 1) * across / Pixels);
    }

    /// <summary>
    /// What the undergrowth library holds out, written down here rather than read out of the file, for
    /// the same reason the tree species are: a test that learns the names from the thing it is testing
    /// cannot notice a rename.
    /// </summary>
    private static readonly string[] Plants =
        ["Grass", "Tuft", "Boxwood", "Bramble", "Lavender", "Fern", "Reed", "Stalk"];

    /// <summary>
    /// How big to ask for each, since these are not all measured in the same thing: what <c>Grass</c>
    /// is given is the outline it fills, and everything else is given a height.
    /// </summary>
    private static string SizeOf(string plant) => plant switch
    {
        "Grass" => "GrassOutline",
        "Tuft" => "0.5",
        _ => "1.1"
    };

    /// <summary>
    /// The outline <c>Grass</c> is handed, which nothing else needs.
    /// </summary>
    private const string GrassOutline =
        "GrassOutline = path { move to -1, -1  line to 1, -1  line to 1, 1  line to -1, 1  close }";

    /// <summary>
    /// Grows one plant in one season, and hands back whatever stopped it.
    /// </summary>
    private string Sprout(string plant, string season)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string call = season is null
            ? $"{plant}({SizeOf(plant)})"
            : $"{plant}({SizeOf(plant)}, '{season}', 3)";

        File.WriteAllText(scene, $$"""
            import 'undergrowth' { {{plant}} }
            context { angles are degrees  no gamma }
            camera { location [1.4, 1.1, -2.4]  look at [0, 0.28, 0]  field of view 46 }
            point light { location [-4, 6, -5] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            {{(plant == "Grass" ? GrassOutline : "")}}
            object {{call}}
            """);

        return Render(scene, 90, 70);
    }

    /// <summary>
    /// Grows one and hands back the picture of it.
    /// </summary>
    private Canvas Sprouted(string plant, string season)
    {
        Assert.IsNull(Sprout(plant, season), $"{plant} should grow in {season}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryPlantGrowsInEverySeason()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "undergrowth.igl"),
            Path.Combine(_directory, "undergrowth.igl"), true);

        foreach (string plant in Plants)
        {
            foreach (string season in new[] { "summer", "autumn", "fall", "winter", "spring" })
                Assert.IsNull(Sprout(plant, season), $"{plant} should grow in {season}");

            Assert.IsNull(Sprout(plant, null), $"{plant} should grow with no season named");
        }
    }

    [TestMethod]
    public void TestEachPlantsSeasonsLookLikeThemselves()
    {
        // The same rule the trees are held to, and it matters more here: what a season does differs by
        // plant, so there is no single change to look for.  Grass goes tawny and lies down, a bramble
        // fruits and then goes bare, lavender flowers and fades -- and every one of those has to be a
        // real difference rather than a word that fell through to the wrong arm.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "undergrowth.igl"),
            Path.Combine(_directory, "undergrowth.igl"), true);

        string[] seasons = ["summer", "autumn", "winter", "spring"];

        foreach (string plant in Plants)
        {
            // A boxwood is evergreen and so makes the promise the fir makes: three seasons alike, and
            // snow in the fourth.  Both halves are held, since one without the other is a boxwood that
            // has either lost its leaves or lost its snow.
            if (plant == "Boxwood")
            {
                Canvas evergreen = Sprouted(plant, "summer");

                foreach (string season in new[] { "autumn", "spring" })
                {
                    Assert.IsFalse(Differs(evergreen, Sprouted(plant, season)),
                        $"a boxwood is evergreen and should look the same in {season}");
                }

                Assert.IsTrue(Differs(evergreen, Sprouted(plant, "winter")),
                    "a boxwood should carry snow in winter");

                continue;
            }

            Canvas[] pictures = seasons.Select(season => Sprouted(plant, season)).ToArray();

            for (int one = 0; one < seasons.Length; one++)
            {
                for (int other = one + 1; other < seasons.Length; other++)
                {
                    Assert.IsTrue(Differs(pictures[one], pictures[other]),
                        $"a {plant} in {seasons[other]} looks exactly like one in {seasons[one]}");
                }
            }

            Assert.IsFalse(Differs(pictures[1], Sprouted(plant, "fall")),
                $"a {plant} in the fall should be the same as one in the autumn");
        }
    }

    [TestMethod]
    public void TestGrassTurnsTheColorTheSeasonSaysItDoes()
    {
        // Held apart from the test above because that one asks only whether the seasons *differ*, and
        // grass differs in two ways at once: it changes color and it lies down.  Take the color away
        // and the pictures still differ, by shape alone, so that test goes on passing while a summer
        // green August lawn stands in for a February one.  This asks what the library actually
        // promises: green while it is growing, and not green once it is not.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "undergrowth.igl"),
            Path.Combine(_directory, "undergrowth.igl"), true);

        foreach ((string season, bool green) in new[]
                 {
                     ("summer", true), ("spring", true), ("autumn", false), ("winter", false)
                 })
        {
            string scene = Path.Combine(_directory, "scene.igl");

            // Straight down at a patch, so nothing but grass and the gaps between it are in shot, and
            // the ground is a gray that leans neither way.
            File.WriteAllText(scene, $$"""
                import 'undergrowth' { Grass }
                context { angles are degrees  no gamma }
                camera { location [0, 2.4, 0]  look at [0, 0, 0]  up [0, 0, 1]  field of view 50 }
                point light { location [-3, 6, -3] }
                background [0.5, 0.5, 0.5]
                plane { material { pigment [0.5, 0.5, 0.5] } }
                Field = path { move to -2, -2  line to 2, -2  line to 2, 2  line to -2, 2  close }
                object Grass(Field, '{{season}}', 1)
                """);

            Assert.IsNull(Render(scene, 110, 110), $"grass should render in {season}");

            Canvas image = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            double lean = 0;

            for (int x = 0; x < image.Width; x++)
            {
                for (int y = 0; y < image.Height; y++)
                {
                    Color pixel = image.GetPixel(x, y);

                    lean += pixel.Green - pixel.Red;
                }
            }

            Assert.AreEqual(green, lean > 0,
                $"grass in {season} leans {(lean > 0 ? "green" : "brown")}, and should not");
        }
    }

    [TestMethod]
    public void TestHowMuchGrassThereIsCanBeTurnedDown()
    {
        // The knob the documentation tells an author to reach for when a scene has become slow, so it
        // has to do something.  Fewer tufts is less of the picture covered, and the three settings must
        // give three different pictures rather than one picture and two claims about it.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "undergrowth.igl"),
            Path.Combine(_directory, "undergrowth.igl"), true);

        List<double> covered = [];

        foreach (string density in new[] { "0.4", "0.7", "1" })
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'undergrowth' { Grass }
                context { angles are degrees  no gamma }
                camera { location [0, 1.6, -2.6]  look at [0, 0, 0]  field of view 50 }
                point light { location [-4, 6, -5] }
                background [0.5, 0.6, 0.8]
                plane { material { pigment [0.9, 0.1, 0.1] } }
                Field = path { move to -1.5, -1.5  line to 1.5, -1.5  line to 1.5, 1.5  line to -1.5, 1.5  close }
                object Grass(Field, 'summer', 1, 0.3, {{density}})
                """);

            Assert.IsNull(Render(scene, 120, 90), $"grass at a density of {density} should render");

            Canvas image = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            int green = 0;

            for (int x = 0; x < image.Width; x++)
            {
                for (int y = 0; y < image.Height; y++)
                {
                    Color pixel = image.GetPixel(x, y);

                    // The ground is red on purpose, so a pixel is either grass or a gap.
                    if (pixel.Green > pixel.Red)
                        green++;
                }
            }

            covered.Add(green);
        }

        Assert.IsTrue(covered[0] < covered[1] && covered[1] < covered[2],
            $"more density should cover more ground, and got {string.Join(", ", covered)}");
    }

    [TestMethod]
    public void TestTheUndergrowthKeepsItsOwnWorkings()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "undergrowth.igl"),
            Path.Combine(_directory, "undergrowth.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'undergrowth' { Boxwood }
            camera { location [0, 1, -4]  look at [0, 0.4, 0] }
            point light { location [-5, 5, -5] }
            object Boxwood(1)
            sphere { scale UnderBladeHeight('summer') }
            """);

        string error = Render(scene);

        Assert.IsNotNull(error, "the library's own workings should not have reached the scene");
        StringAssert.Contains(error, "UnderBladeHeight");
    }

    /// <summary>
    /// What the rocks library holds out, written down here rather than read out of the file.
    /// </summary>
    private static readonly string[] Stones = ["Boulder", "Cobble", "Scree"];

    /// <summary>
    /// Grows one stone in one season, and hands back whatever stopped it.
    /// </summary>
    private string Quarry(string stone, string season)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string size = stone == "Scree" ? "Heap" : "1";
        string call = season is null
            ? $"{stone}({size})"
            : $"{stone}({size}, '{season}', 3)";

        File.WriteAllText(scene, $$"""
            import 'rocks' { {{stone}} }
            context { angles are degrees  no gamma }
            camera { location [1.2, 1.1, -2.2]  look at [0, 0.16, 0]  field of view 46 }
            point light { location [-4, 6, -5] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            {{(stone == "Scree" ? Heap : "")}}
            object {{call}}
            """);

        return Render(scene, 90, 70);
    }

    /// <summary>
    /// The outline <c>Scree</c> is handed, which the single stones do not need.
    /// </summary>
    private const string Heap =
        "Heap = path { move to -0.8, -0.8  line to 0.8, -0.8  line to 0.8, 0.8  line to -0.8, 0.8  close }";

    /// <summary>
    /// Makes one stone of one variant in one season and hands back the picture.
    /// </summary>
    private Canvas StoneIn(string stone, string season, int variant)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string size = stone == "Scree" ? "Heap" : "1";

        File.WriteAllText(scene, $$"""
            import 'rocks' { {{stone}} }
            context { angles are degrees  no gamma }
            camera { location [1.2, 1.1, -2.2]  look at [0, 0.16, 0]  field of view 46 }
            point light { location [-4, 6, -5] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            {{(stone == "Scree" ? Heap : "")}}
            object {{stone}}({{size}}, '{{season}}', {{variant}})
            """);

        Assert.IsNull(Render(scene, 90, 70), $"{stone} {variant} should be made in {season}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryStoneIsMadeInEverySeason()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "rocks.igl"),
            Path.Combine(_directory, "rocks.igl"), true);

        foreach (string stone in Stones)
        {
            foreach (string season in new[] { "summer", "autumn", "fall", "winter", "spring" })
                Assert.IsNull(Quarry(stone, season), $"{stone} should be made in {season}");

            Assert.IsNull(Quarry(stone, null), $"{stone} should be made with no season named");
        }
    }

    [TestMethod]
    public void TestAStoneTakesSnowInWinterAndInNoOtherSeason()
    {
        // The whole of what a season does to a rock, and it is worth holding to both halves.  A stone
        // is not deciduous, so three of the four must be the *same* stone -- a rock that changed in
        // autumn would be a rock pretending to be a leaf -- and the fourth must not be, or the word
        // has been taken and ignored, which is the fault the fir was pulled up for.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "rocks.igl"),
            Path.Combine(_directory, "rocks.igl"), true);

        foreach (string stone in Stones)
        {
            // Snow lies unevenly on purpose -- about a third of stones catch none, so that a scree
            // does not read as a field of eggs.  That makes "this stone differs in winter" the wrong
            // thing to assert: pick the wrong variant and it is false about a library working just
            // as intended.  So several are asked and what is held is that *most* take snow.
            //
            // Deliberately not tested: what that fraction is.  A first attempt asked that not all six
            // were snowy, and it could not fail reliably -- with only six samples the count lands on
            // five by chance often enough that the assertion passes while the rule it checks is gone.
            // Enough samples to make it sound would be enough renders to make the suite slow, and the
            // fraction is a tuning choice like how a birch branches.  The sweep guards that.
            int snowy = 0;

            for (int variant = 1; variant <= 6; variant++)
            {
                Canvas bare = StoneIn(stone, "summer", variant);

                foreach (string season in new[] { "autumn", "spring" })
                {
                    Assert.IsFalse(Differs(bare, StoneIn(stone, season, variant)),
                        $"a {stone} should be the same stone in {season} as in summer");
                }

                if (Differs(bare, StoneIn(stone, "winter", variant)))
                    snowy++;
            }

            Assert.IsTrue(snowy >= 3,
                $"only {snowy} of six {stone} variants took any snow in winter");

        }
    }

    [TestMethod]
    public void TestAMossyStoneIsGreenerThanABareOne()
    {
        // The moss is hair grown over the stone, and the whole of what the word promises: a mossy stone
        // that came out as bare as the other -- the hair grown nowhere, or grown and not drawn -- would be
        // the library taking the word and ignoring it.  Winter too, since the snow is put on afterward.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "rocks.igl"),
            Path.Combine(_directory, "rocks.igl"), true);

        foreach ((string stone, string season) in new[] { ("Boulder", "summer"), ("Cobble", "winter") })
        {
            int bare = GreenIn(StoneIn(stone, season, 3));
            int mossy = GreenIn(StoneIn($"Mossy{stone}", season, 3));

            Assert.IsTrue(mossy > bare + 40, $"a mossy {stone} in {season} had {mossy} green pixels to a bare one's {bare}");
        }

        static int GreenIn(Canvas canvas)
        {
            int green = 0;

            for (int x = 0; x < canvas.Width; x++)
            {
                for (int y = 0; y < canvas.Height; y++)
                {
                    Color color = canvas.GetPixel(x, y);

                    if (color.Green > color.Red * 1.15 && color.Green > color.Blue * 1.3)
                        green++;
                }
            }

            return green;
        }
    }

    [TestMethod]
    public void TestOneStoneIsNotAnother()
    {
        // The variant has to do something, or a scree of them is one stone repeated -- which is what a
        // field of identical rocks announces at a glance.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "rocks.igl"),
            Path.Combine(_directory, "rocks.igl"), true);

        foreach (string stone in new[] { "Boulder", "Cobble" })
        {
            List<Canvas> stones = [];

            foreach (int variant in new[] { 1, 2, 3 })
            {
                string scene = Path.Combine(_directory, "scene.igl");

                File.WriteAllText(scene, $$"""
                    import 'rocks' { {{stone}} }
                    context { angles are degrees  no gamma }
                    camera { location [1.2, 1.1, -2.2]  look at [0, 0.16, 0]  field of view 46 }
                    point light { location [-4, 6, -5] }
                    background [0.5, 0.6, 0.8]
                    plane { material { pigment [0.3, 0.3, 0.3] } }
                    object {{stone}}(1, 'summer', {{variant}})
                    """);

                Assert.IsNull(Render(scene, 90, 70), $"{stone} {variant} should render");

                stones.Add(new ImageFile(Path.Combine(_directory, "out.png")).Load()[0]);
            }

            for (int one = 0; one < stones.Count; one++)
            {
                for (int other = one + 1; other < stones.Count; other++)
                {
                    Assert.IsTrue(Differs(stones[one], stones[other]),
                        $"{stone} variants {one + 1} and {other + 1} came out the same stone");
                }
            }
        }
    }

    [TestMethod]
    public void TestTheRocksKeepTheirOwnWorkings()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "rocks.igl"),
            Path.Combine(_directory, "rocks.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'rocks' { Boulder }
            camera { location [0, 1, -4]  look at [0, 0.2, 0] }
            point light { location [-5, 5, -5] }
            object Boulder(1)
            object RockCap('winter', 1, 1, 1)
            """);

        string error = Render(scene);

        Assert.IsNotNull(error, "the library's own workings should not have reached the scene");
        StringAssert.Contains(error, "RockCap");
    }

    /// <summary>
    /// What the fire library holds out, written down rather than read out of the file.
    /// </summary>
    private static readonly string[] Fires = ["Flame", "Campfire", "Torch", "Embers"];

    /// <summary>
    /// Lights one fire and hands back the picture.  A fire is a medium, so the scene has to say how
    /// many places along a crossing to stop and ask; the library cannot say it.
    /// </summary>
    private Canvas Lit(string fire, double size, int variant)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'fire' { {{fire}} }
            context { angles are degrees  no gamma  medium samples 80 }
            camera { location [0, 0.55, -2.2]  look at [0, 0.5, 0]  field of view 44 }
            background Black
            object {{fire}}({{size}}, {{variant}})
            """);

        Assert.IsNull(Render(scene, 100, 100), $"{fire} should light");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryFireLights()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "fire.igl"),
            Path.Combine(_directory, "fire.igl"), true);

        foreach (string fire in Fires)
            Assert.IsNotNull(Lit(fire, 1, 1), $"{fire} should light");

        // And a fire's variant is another fire: two beds of embers, or two torches, side by side are not one twice.
        foreach (string fire in (string[]) ["Embers", "Torch"])
            Assert.IsTrue(Differs(Lit(fire, 1, 1), Lit(fire, 1, 2)), $"{fire}'s variants 1 and 2 came out the same");
    }

    [TestMethod]
    public void TestAFlameIsHotterAtItsFootThanAtItsTip()
    {
        // The whole reason `emission` was taught to take a pigment.  A flame is white at the heart and
        // red at the tip, and one flat color cannot say it -- so this is the claim that would quietly
        // stop being true if the pigment were dropped and a color put back.
        //
        // Read as *how blue* rather than how bright: the foot is white-hot and so carries blue, the tip
        // is red and carries almost none.  Brightness alone would not do, since a flame is thicker at
        // the foot and would be brighter there whatever color it was.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "fire.igl"),
            Path.Combine(_directory, "fire.igl"), true);

        Canvas flame = Lit("Flame", 1, 1);

        // Where the flame actually is, rather than where it is assumed to be.  Hard-coded rows are how
        // this test first failed: they sat below the flame entirely and compared nothing with nothing,
        // which reads exactly like the feature being broken.
        List<int> lit = [];

        for (int y = 0; y < flame.Height; y++)
        {
            double red = 0;

            for (int x = 0; x < flame.Width; x++)
                red += flame.GetPixel(x, y).Red;

            if (red > 1)
                lit.Add(y);
        }

        Assert.IsTrue(lit.Count >= 10, $"the flame covers only {lit.Count} rows, so there is little to read");

        double tip = Blueness(flame, lit[0], lit[lit.Count / 5]);
        double foot = Blueness(flame, lit[^(lit.Count / 5 + 1)], lit[^1]);

        Assert.IsTrue(foot > tip * 1.5,
            $"the foot should be the whiter, and got {foot:F3} against {tip:F3} at the tip");
    }

    /// <summary>
    /// How much blue a band of the picture carries next to its red, which is how white-hot it is.
    /// <para>
    /// Summed over the band and then divided, rather than divided per pixel and averaged: a flame's
    /// edge is nearly black, and a per-pixel ratio there is noise divided by noise.
    /// </para>
    /// </summary>
    private static double Blueness(Canvas image, int from, int to)
    {
        double red = 0;
        double blue = 0;

        for (int y = from; y <= to; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                red += image.GetPixel(x, y).Red;
                blue += image.GetPixel(x, y).Blue;
            }
        }

        return blue / (red + 0.0001);
    }

    [TestMethod]
    public void TestOneFireIsNotAnother()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "fire.igl"),
            Path.Combine(_directory, "fire.igl"), true);

        foreach (string fire in new[] { "Flame", "Campfire" })
        {
            Assert.IsTrue(Differs(Lit(fire, 1, 1), Lit(fire, 1, 2)),
                $"two {fire} variants came out the same fire");
        }
    }

    [TestMethod]
    public void TestTheFiresKeepTheirOwnWorkings()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "fire.igl"),
            Path.Combine(_directory, "fire.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'fire' { Flame }
            camera { location [0, 0.5, -3]  look at [0, 0.5, 0] }
            point light { location [-5, 5, -5] }
            object Flame(1)
            sphere { scale FireLobe(0, 0, 0, 0, 0, 1, 1) }
            """);

        string error = Render(scene);

        Assert.IsNotNull(error, "the library's own workings should not have reached the scene");
        StringAssert.Contains(error, "FireLobe");
    }

    /// <summary>
    /// Renders pieces of a blast seven meters across its fireball's radius, seen from the side against a gray sky --
    /// across a pale floor that nothing lights but the blast, on the ground; with nothing for its scraps to strike,
    /// in space -- and hands back the picture.  The clock stands at nought, so a blast <c>age</c> seconds old is one
    /// that went off at <c>-age</c>.
    /// </summary>
    private Canvas Blast(
        string pieces, double age, string where = "ground", int variant = 1, string camera = null, int wide = 60,
        int high = 45, int depth = 8)
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "explosions.igl"),
            Path.Combine(_directory, "explosions.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");
        string calls = string.Join("\n", pieces.Split(' ')
            .Select(piece => $"object {piece}(7, {-age}, '{where}', {variant})"));

        File.WriteAllText(scene, $$"""
            import 'explosions' { Explosion, Debris, Sparks }
            context { angles are degrees  no gamma  color depth {{depth}}  medium samples 40  gravity {{(where == "space" ? "[0, 0, 0]" : "[0, -9.81, 0]")}} }
            {{camera ?? "camera { location [0, 6, -45]  look at [0, 6, 0]  field of view 60 }"}}
            background [0.3, 0.3, 0.3]
            {{(where == "space" ? "" : Floor)}}
            {{calls}}
            """);

        Assert.IsNull(Render(scene, wide, high), $"{pieces} at {age} s should render");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// The pale floor a blast on the ground stands on.
    /// </summary>
    private const string Floor = "plane { material { pigment White  ambient 0  diffuse 1  specular 0 } }";

    /// <summary>
    /// The same view with no blast in it, on the ground or in space.
    /// </summary>
    private Canvas NoBlast(string camera = null, string where = "ground", int wide = 60, int high = 45)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            context { angles are degrees  no gamma }
            {{camera ?? "camera { location [0, 6, -45]  look at [0, 6, 0]  field of view 60 }"}}
            background [0.3, 0.3, 0.3]
            {{(where == "space" ? "" : Floor)}}
            """);

        Assert.IsNull(Render(scene, wide, high), "the empty scene should render");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// How much light falls on the floor in the bottom rows of a picture, nothing else lighting it.
    /// </summary>
    private static double FloorLight(Canvas picture)
    {
        double light = 0;

        for (int y = picture.Height * 4 / 5; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
                light += picture.GetPixel(x, y).Red + picture.GetPixel(x, y).Green;
        }

        return light;
    }

    [TestMethod]
    public void TestABlastIsNothingBeforeItGoesOff()
    {
        // Its moment is on the scene's clock, so a blast whose moment is yet to come is not there at all: not a
        // small fireball, not the debris lying ready, nothing.
        Assert.IsFalse(Differs(Blast("Explosion Debris Sparks", -0.5), NoBlast()),
            "a blast half a second off already shows");
        Assert.IsFalse(Differs(Blast("Explosion Debris Sparks", -0.5, "space"), NoBlast(null, "space")),
            "a blast in space half a second off already shows");
    }

    [TestMethod]
    public void TestABlastLightsTheGroundLessAsItCools()
    {
        // Nothing lights the floor but the fireball, in the colors it burns in -- so the floor is bright while it
        // burns, dimmer as it cools, and dark once it has gone out.  It is a dim light, the soot keeping most of it: a
        // level or two of 255 out here, so the floor is read in sixteen bits.
        double burning = FloorLight(Blast("Explosion", 0.3, depth: 16));
        double cooling = FloorLight(Blast("Explosion", 1.5, depth: 16));
        double cold = FloorLight(Blast("Explosion", 3, depth: 16));

        Assert.IsTrue(burning > cooling * 2, $"the floor should be brighter while it burns: {burning:F2} against {cooling:F2}");
        Assert.IsTrue(cooling > cold * 2, $"and brighter while it cools than once it is out: {cooling:F2} against {cold:F2}");
        Assert.IsTrue(cold < 0.01, $"once it is out the floor should be dark, and has {cold:F3}");
    }

    [TestMethod]
    public void TestABlastOnTheGroundLeavesACloudAndOneInSpaceDoesNot()
    {
        // On the ground the smoke is the fire gone out, and it stays; in space the burning gas thins as it swells
        // and nothing is left of it.
        Assert.IsTrue(Differs(Blast("Explosion", 3), NoBlast()), "a blast on the ground should leave its cloud");
        Assert.IsFalse(Differs(Blast("Explosion", 3, "space"), NoBlast(null, "space")),
            "a blast in space should leave nothing");
    }

    [TestMethod]
    public void TestABlastInSpaceThatHasBurnedOutIsNotThere()
    {
        // Nothing is left of it to see, and nothing is left to walk through either.  Kept, its shell went on swelling
        // until it held the camera, every ray walking it and every place lit from sixty-four places in it, for
        // nothing: the gallery's blast in space spent forty seconds a frame so, against two without it.
        Assert.IsTrue(Regex.IsMatch(BlastCensus(0.3), @"Lights\s+1: 1 volume light"),
            "a burning blast in space should light what is round it");

        string census = BlastCensus(3);

        Assert.IsTrue(Regex.IsMatch(census, @"Surfaces\s+none"), $"a burned-out blast in space is still there: {census}");
        Assert.IsTrue(Regex.IsMatch(census, @"Lights\s+none"), $"a burned-out blast in space still gives light: {census}");
    }

    /// <summary>
    /// Renders a fireball in space seven meters across its radius, <c>age</c> seconds old, with nothing else in the
    /// scene, and hands back the counts the render reports of what the scene held.
    /// </summary>
    private string BlastCensus(double age)
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "explosions.igl"),
            Path.Combine(_directory, "explosions.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");
        StringWriter captured = new ();
        TextWriter was = Console.Out;

        File.WriteAllText(scene, $$"""
            import 'explosions' { Explosion }
            context { angles are degrees  no gamma  medium samples 40 }
            camera { location [0, 6, -45]  look at [0, 6, 0]  field of view 60 }
            object Explosion(7, {{-age}}, 'space')
            """);

        Console.SetOut(captured);

        try
        {
            new LanguageParser(scene).Parse().Render(new RenderOptions
            {
                OutputFileName = Path.Combine(_directory, "out.png"), Width = 12, Height = 9, ProgressStyleText = "none",
                ReportStatistics = true
            });
        }
        finally
        {
            Console.SetOut(was);
        }

        return captured.ToString();
    }

    [TestMethod]
    public void TestDebrisComesDownOnTheGroundAndFliesOnInSpace()
    {
        // Looked at from low down, a quarter of a minute after the blast and again five seconds later: on the ground
        // the rock and earth thrown up have come down and lie where they stopped, so the two pictures are the same;
        // in space nothing stops the scraps of hull, so they are not.  A clod is fifteen centimeters, so the picture is
        // large enough for one to cover a pixel or so, and a lamp lights the floor, which nothing else here does once
        // the fire is out.
        const string low = "camera { location [0, 4, -30]  look at [0, 0, 0]  field of view 50 }\n" +
                           "point light { location [-20, 40, -30] }";
        Canvas fallen = Blast("Debris", 15, "ground", 1, low, 240, 180);

        Assert.IsTrue(Differs(fallen, NoBlast(low, "ground", 240, 180)), "debris on the ground should be seen there");
        Assert.IsFalse(Differs(fallen, Blast("Debris", 20, "ground", 1, low, 240, 180)),
            "debris on the ground should lie where it fell");
        Assert.IsTrue(Differs(Blast("Debris", 15, "space", 1, low, 240, 180), Blast("Debris", 20, "space", 1, low, 240, 180)),
            "debris in space should fly on");
    }

    [TestMethod]
    public void TestOneBlastIsNotAnother()
    {
        foreach (string where in (string[]) ["ground", "space"])
        {
            Assert.IsTrue(Differs(Blast("Explosion", 0.3, where, 1), Blast("Explosion", 0.3, where, 2)),
                $"two blasts {(where == "space" ? "in space" : "on the ground")} came out the same");
        }
    }

    [TestMethod]
    public void TestSmokeStandsOnItsOwn()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "explosions.igl"),
            Path.Combine(_directory, "explosions.igl"), true);

        Canvas empty = NoBlast();
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'explosions' { Smoke }
            context { angles are degrees  no gamma  medium samples 40 }
            camera { location [0, 6, -45]  look at [0, 6, 0]  field of view 60 }
            background [0.3, 0.3, 0.3]
            plane { material { pigment White  ambient 0  diffuse 1  specular 0 } }
            object Smoke(14)
            """);

        Assert.IsNull(Render(scene, 60, 45), "the smoke should render");
        Assert.IsTrue(Differs(new ImageFile(Path.Combine(_directory, "out.png")).Load()[0], empty),
            "a column of smoke should show against the sky");
    }

    [TestMethod]
    public void TestTheBlastsKeepTheirOwnWorkings()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "explosions.igl"),
            Path.Combine(_directory, "explosions.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'explosions' { Explosion }
            camera { location [0, 5, -30]  look at [0, 5, 0] }
            point light { location [-5, 5, -5] }
            object Explosion(7, -0.5)
            sphere { scale BlastBall(0, 0, 0, 0, 1, 0, 0, 0) }
            """);

        string error = Render(scene);

        Assert.IsNotNull(error, "the library's own workings should not have reached the scene");
        StringAssert.Contains(error, "BlastBall");
    }

    [TestMethod]
    public void TestATreeKeepsItsOwnWorkings()
    {
        // The reason the library could not be written before the scoping went in.  A tree is a crown and
        // clusters and leaf sizes and barks, and a scene that asked for an elm used to get all of them.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trees.igl"),
            Path.Combine(_directory, "trees.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'trees' { Elm }
            camera { location [12, 6, -18]  look at [0, 4, 0] }
            point light { location [-10, 14, -12] }
            object Elm(8)
            sphere { scale TreeLeaf('elm') }
            """);

        string error = Render(scene);

        Assert.IsNotNull(error, "the library's own workings should not have reached the scene");
        StringAssert.Contains(error, "TreeLeaf");
    }

    /// <summary>
    /// What the buildings library holds out, written down here rather than read out of the file, for
    /// the same reason the tree species are: a test that learns the names from the thing it is testing
    /// cannot notice a rename.
    /// </summary>
    private static readonly string[] Buildings = ["House", "Row", "Tower"];

    /// <summary>
    /// How big to ask for each, since the first number does not mean the same thing to all three: to a
    /// <c>Row</c> it is how many houses, and to the other two it is a height.
    /// </summary>
    private static string BuildingSizeOf(string building) => building switch
    {
        "Row" => "3",
        "Tower" => "9",
        _ => "4"
    };

    /// <summary>
    /// Raises one building, from in front of it unless asked otherwise, and hands back whatever
    /// stopped it.  The camera looks at the -Z face because that is the face these put their windows
    /// and doors on.
    /// </summary>
    private string Raise(string building, string season, int? variant = 2, bool fromBehind = false)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string call = season is null
            ? $"{building}({BuildingSizeOf(building)})"
            : variant is null
                ? $"{building}({BuildingSizeOf(building)}, '{season}')"
                : $"{building}({BuildingSizeOf(building)}, '{season}', {variant})";
        string where = fromBehind ? "[0, 9, 26]" : "[0, 9, -26]";

        File.WriteAllText(scene, $$"""
            import 'buildings' { {{building}} }
            context { angles are degrees  no gamma }
            camera { location {{where}}  look at [0, 4, 0]  field of view 46 }
            point light { location [-9, 20, -12] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            object {{call}}
            """);

        // Big enough to resolve a pane of glass.  At 110 by 84 a building is fifty pixels tall and a
        // window a couple, which was fine while a window was one dark sheet -- but the windows library
        // divides them with glazing bars, and six panes across two pixels average out to the color of
        // the frame.  The glass then counts as nothing and a test that looks for it reports a building
        // with no windows on either side.
        return Render(scene, 320, 240);
    }

    /// <summary>
    /// Raises one and hands back the picture of it.
    /// </summary>
    private Canvas Raised(string building, string season, int? variant = 2, bool fromBehind = false)
    {
        Assert.IsNull(Raise(building, season, variant, fromBehind),
            $"{building} should stand in {season ?? "no season at all"}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryBuildingStandsInEverySeason()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        foreach (string building in Buildings)
        {
            foreach (string season in new[] { "summer", "autumn", "fall", "winter", "spring" })
                Assert.IsNull(Raise(building, season), $"{building} should stand in {season}");
        }
    }

    [TestMethod]
    public void TestWinterPutsSnowOnEveryBuilding()
    {
        // The season is the one word these take that has to *do* something, and it very nearly did
        // not: the snow was laid at the roof slope's own offset rather than pushed out along that
        // slope's normal, so every flake of it sat inside the roof and the only trace was a faint
        // change in the shadows.  A test that merely rendered winter would have passed throughout.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        foreach (string building in Buildings)
        {
            Assert.IsTrue(Differs(Raised(building, "summer"), Raised(building, "winter")),
                $"a {building} in winter should not look like one in summer");
        }
    }

    [TestMethod]
    public void TestABuildingAskedForWithNoSeasonStandsInSummer()
    {
        // These take the season last and default it, so most scenes never write one.  The default has
        // to be the season a scene that says nothing actually gets, and in the trees library one
        // species quietly defaulted to a different one from all the rest.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        foreach (string building in Buildings)
        {
            Assert.IsFalse(Differs(Raised(building, null), Raised(building, "summer", null)),
                $"a {building} asked for with no season should be the same as one in summer");
        }
    }

    /// <summary>
    /// Counts the glass in a picture.  The glass in this library is the one dark, cool thing in it --
    /// the walls and trim are all warm, the ground is neutral gray and the sky is bright -- so a pixel
    /// that is dark and bluer than it is red is a window.
    /// </summary>
    private static int Windows(Canvas canvas)
    {
        int found = 0;

        for (int x = 0; x < canvas.Width; x++)
        {
            for (int y = 0; y < canvas.Height; y++)
            {
                Color pixel = canvas.GetPixel(x, y);

                if (pixel.Blue > pixel.Red + 0.02 && pixel.Blue < 0.45)
                    found++;
            }
        }

        return found;
    }

    [TestMethod]
    public void TestABuildingPutsItsWindowsOnTheFaceASceneLooksAt()
    {
        // Every one of these is built to be looked at from -Z, and the windows, the door and the sills
        // all go on that face.  They were first written onto the far side, which renders perfectly
        // well and gives a scene a row of blank walls -- nothing errored, and nothing showed.
        //
        // This counts the glass rather than comparing the two pictures, and the difference matters: a
        // building is not symmetric -- the chimney stands off to one side and the whole thing is set a
        // few degrees off square -- so front and back differ *whatever* face the windows are on.  The
        // first version of this test compared the pictures, passed, and proved nothing.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        foreach (string building in Buildings)
        {
            int front = Windows(Raised(building, "summer"));
            int behind = Windows(Raised(building, "summer", 2, true));

            Assert.IsTrue(front > behind * 3,
                $"a {building} shows {front} pixels of glass from the front and {behind} from " +
                "behind; its windows are not on the face a scene looks at");
        }
    }

    [TestMethod]
    public void TestTheVariantChangesABuilding()
    {
        // A number a scene may pass has to be a number that does something; a knob wired to nothing is
        // worse than no knob, since a scene will pass it and believe it worked.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        foreach (string building in Buildings)
        {
            Assert.IsTrue(Differs(Raised(building, "summer", 1), Raised(building, "summer", 4)),
                $"two {building}s of different variants should not be the same building");
        }
    }

    [TestMethod]
    public void TestARowIsCountedRatherThanMeasured()
    {
        // The first number means something different here than everywhere else in these libraries, and
        // the documentation says so -- a terrace is counted.  So more houses has to mean a longer row.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "buildings.igl"),
            Path.Combine(_directory, "buildings.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");
        int[] widths = new int[2];

        foreach ((int houses, int index) in new[] { (2, 0), (5, 1) })
        {
            File.WriteAllText(scene, $$"""
                import 'buildings' { Row }
                context { angles are degrees  no gamma }
                camera { location [0, 6, -46]  look at [0, 3, 0]  field of view 46 }
                point light { location [-9, 14, -12] }
                background [0.2, 0.35, 0.9]
                object Row({{houses}}, 'summer', 2)
                """);

            Assert.IsNull(Render(scene, 180, 60), $"a row of {houses} should stand");

            Canvas canvas = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            int left = canvas.Width;
            int right = -1;

            // The background is the only strongly blue thing in the picture, so anything else is the
            // terrace.  There is deliberately no ground plane here, for that reason.
            for (int x = 0; x < canvas.Width; x++)
            {
                for (int y = 0; y < canvas.Height; y++)
                {
                    Color pixel = canvas.GetPixel(x, y);

                    if (pixel.Blue - pixel.Red > 0.2)
                        continue;

                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }

            widths[index] = right - left;
        }

        Assert.IsTrue(widths[1] > widths[0],
            $"a row of five ({widths[1]} across) should be wider than a row of two ({widths[0]})");
    }

    /// <summary>
    /// The buildings built by rules, and what each takes for its first number: a terrace how many shops, an
    /// apartment block how many floors, and a chapel nothing at all, a chapel being the size a chapel is.
    /// </summary>
    private static readonly (string Building, string Size)[] RuledBuildings =
        [("Terrace", "3"), ("Apartments", "4"), ("Chapel", null)];

    private static string RuledCall(string building, string size, string season, int? variant)
    {
        List<string> arguments = size is null ? [] : [size];

        if (season is not null)
            arguments.Add($"'{season}'");

        if (variant is not null)
            arguments.Add(variant.ToString());

        return $"{building}({string.Join(", ", arguments)})";
    }

    private void CopyTheBuildings()
    {
        foreach (string library in new[] { "buildings.igl", "windows.igl", "doors.igl" })
        {
            File.Copy(
                Shipped.First(path => Path.GetFileName(path) == library),
                Path.Combine(_directory, library), true);
        }
    }

    /// <summary>
    /// Raises one building built by rules, seen from in front and above so its roof shows, and hands back the
    /// picture, or fails with whatever stopped it.
    /// </summary>
    private Canvas RaisedByRules(string building, string call)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'buildings' { {{building}} }
            context { angles are degrees  no gamma }
            camera { location [0, 24, -46]  look at [0, 8, 0]  field of view 50 }
            point light { location [-20, 40, -30] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, 160, 120), $"{call} should stand");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryBuildingBuiltByRulesStandsInEverySeason()
    {
        // The season is the one word these take that has to do something -- snow on whatever faces up -- and
        // asked for with none they stand in summer, like every other building.  The variant is a different
        // building: other bricks, other paint, other windows.
        CopyTheBuildings();

        foreach ((string building, string size) in RuledBuildings)
        {
            Canvas summer = RaisedByRules(building, RuledCall(building, size, "summer", 2));

            foreach (string season in new[] { "autumn", "fall", "spring" })
            {
                Assert.IsFalse(Differs(summer, RaisedByRules(building, RuledCall(building, size, season, 2))),
                    $"a {building} in {season} should look as it does in summer");
            }

            Assert.IsTrue(Differs(summer, RaisedByRules(building, RuledCall(building, size, "winter", 2))),
                $"a {building} in winter should not look like one in summer");
            Assert.IsFalse(Differs(RaisedByRules(building, RuledCall(building, size, null, null)),
                    RaisedByRules(building, RuledCall(building, size, "summer", null))),
                $"a {building} asked for with no season should be the same as one in summer");
            Assert.IsTrue(Differs(summer, RaisedByRules(building, RuledCall(building, size, "summer", 1))),
                $"two variants of a {building} came out alike");
        }
    }

    [TestMethod]
    public void TestABuildingBuiltByRulesIsAsBigAsItsRulesSay()
    {
        // A terrace is six meters to a shop, and nothing reaches past the ends of its plots, so its width is
        // its count exactly; its height is a shop of four and a half and two or three floors of three point one,
        // under a roof.  An apartment block is three meters to a floor, so two more floors stand six taller,
        // and it is five, six or seven bays of three point six wide by its variant, whatever its height -- and
        // the coping along its parapet six centimeters more at either end.  A chapel is fourteen meters across
        // its walls, with its buttresses seventy centimeters out on its open side and the spire's eaves a
        // quarter of a meter past the tower's on the other, and its spire stands well over twenty.
        CopyTheBuildings();

        foreach (int shops in new[] { 2, 4 })
        {
            (double up, double across) = RuledSilhouette("Terrace", $"Terrace({shops}, 'summer', 3)");

            Assert.AreEqual(shops * 6, across, 0.15, $"a terrace of {shops} is {across} across");
            Assert.IsTrue(up is > 4.5 + 2 * 3.1 and < 4.5 + 3 * 3.1 + 5.5, $"a terrace stands {up} tall");
        }

        (double low, double narrow) = RuledSilhouette("Apartments", "Apartments(3, 'summer', 2)");
        (double high, double wide) = RuledSilhouette("Apartments", "Apartments(5, 'summer', 2)");

        Assert.AreEqual(6, high - low, 0.15, $"two floors more stood {high - low} taller");
        Assert.AreEqual(narrow, wide, 0.11, "the floors changed the block's width");
        Assert.IsTrue(new[] { 18, 21.6, 25.2 }.Any(width => Math.Abs(width + 0.12 - wide) < 0.15),
            $"an apartment block is {wide} across");

        (double spire, double chapel) = RuledSilhouette("Chapel", "Chapel('summer', 2)");

        Assert.AreEqual(14 + 0.7 + 0.25, chapel, 0.15, $"a chapel is {chapel} across");
        Assert.IsTrue(spire is > 22 and < 27, $"a chapel's spire stands {spire} tall");
    }

    /// <summary>
    /// Raises one building built by rules in summer and reports how tall it stands and how wide it is, looked at
    /// square on from far enough off that the view is parallel, a tenth of a meter to a pixel.
    /// </summary>
    private (double Up, double Across) RuledSilhouette(string building, string call)
    {
        const int Pixels = 600;
        const double Across = 60;
        const double Middle = Across / 2 - Across / 8;
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'buildings' { {{building}} }
            context { angles are degrees  no gamma }
            orthographic camera { location [0, {{Middle}}, -100]  look at [0, {{Middle}}, 0]  field of view {{2 * Math.Atan(Across / 200) * 180 / Math.PI}} }
            background [1, 1, 1]
            point light { location [0, 30, -100] }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, Pixels, Pixels), $"{call} should stand");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int ground = (int) Math.Round(Pixels / 2.0 + Middle * Pixels / Across);
        int leftmost = Pixels, rightmost = -1, topmost = Pixels;

        for (int x = 0; x < Pixels; x++)
        for (int y = 0; y < ground; y++)
        {
            Color pixel = picture.GetPixel(x, y);

            if (pixel.Red >= 0.97 && pixel.Green >= 0.97 && pixel.Blue >= 0.97)
                continue;

            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
            topmost = Math.Min(topmost, y);
        }

        Assert.IsTrue(rightmost > leftmost, $"{call} built nothing at all");

        return ((ground - topmost) * Across / Pixels, (rightmost - leftmost + 1) * Across / Pixels);
    }

    /// <summary>
    /// What the vehicles library holds out, written down here rather than read out of the file, for
    /// the same reason the tree species are: a test that learns the names from the thing it is testing
    /// cannot notice a rename.
    /// </summary>
    private static readonly string[] Vehicles = ["Car", "Van", "Truck"];

    /// <summary>
    /// How long to ask for each.  These are the one library measured by length rather than height, so
    /// the numbers are the lengths a vehicle of that sort actually is.
    /// </summary>
    private static string VehicleLengthOf(string vehicle) => vehicle switch
    {
        "Van" => "5.6",
        "Truck" => "8.5",
        _ => "4.4"
    };

    /// <summary>
    /// Drives one vehicle out, and hands back whatever stopped it.  The camera stands off the front
    /// quarter, which is where a scene puts one and where its glass has to be visible from.
    /// </summary>
    private string Drive(string vehicle, string season, int? variant = 2)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string call = season is null
            ? $"{vehicle}({VehicleLengthOf(vehicle)})"
            : variant is null
                ? $"{vehicle}({VehicleLengthOf(vehicle)}, '{season}')"
                : $"{vehicle}({VehicleLengthOf(vehicle)}, '{season}', {variant})";

        File.WriteAllText(scene, $$"""
            import 'vehicles' { {{vehicle}} }
            context { angles are degrees  no gamma }
            camera { location [7, 5.5, -13]  look at [0, 0.9, 0]  field of view 46 }
            point light { location [6, 12, -10] }
            background [0.35, 0.45, 0.75]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            object {{call}}
            """);

        return Render(scene, 130, 100);
    }

    /// <summary>
    /// Drives one out and hands back the picture of it.
    /// </summary>
    private Canvas Driven(string vehicle, string season, int? variant = 2)
    {
        Assert.IsNull(Drive(vehicle, season, variant),
            $"{vehicle} should stand in {season ?? "no season at all"}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestEveryVehicleStandsInEverySeason()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        foreach (string vehicle in Vehicles)
        {
            foreach (string season in new[] { "summer", "autumn", "fall", "winter", "spring" })
                Assert.IsNull(Drive(vehicle, season), $"{vehicle} should stand in {season}");
        }
    }

    [TestMethod]
    public void TestWinterLaysSnowOnEveryVehicle()
    {
        // A vehicle takes the season so that a street whose houses are white-roofed does not have
        // bare-roofed cars parked along it.  A word taken and ignored is worse than a word not asked
        // for, so what winter does has to be visible from where a scene stands.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        foreach (string vehicle in Vehicles)
        {
            Assert.IsTrue(Differs(Driven(vehicle, "summer"), Driven(vehicle, "winter")),
                $"a {vehicle} in winter should not look like one in summer");
        }
    }

    [TestMethod]
    public void TestAVehicleAskedForWithNoSeasonIsInSummer()
    {
        // These take the season last and default it, so most scenes never write one.  The default has
        // to be the season a scene that says nothing actually gets.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        foreach (string vehicle in Vehicles)
        {
            Assert.IsFalse(Differs(Driven(vehicle, null), Driven(vehicle, "summer", null)),
                $"a {vehicle} asked for with no season should be the same as one in summer");
        }
    }

    [TestMethod]
    public void TestTheVariantChangesAVehicle()
    {
        // Six paints, so a street is not one car repeated.  A knob wired to nothing is worse than no
        // knob, since a scene will pass it and believe it worked.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        foreach (string vehicle in Vehicles)
        {
            Assert.IsTrue(Differs(Driven(vehicle, "summer", 1), Driven(vehicle, "summer", 4)),
                $"two {vehicle}s of different variants should not be the same vehicle");
        }
    }

    [TestMethod]
    public void TestEveryVehicleShowsItsGlass()
    {
        // The glass on a van and on a truck first sat *just inside* the body's width, where it renders
        // perfectly and cannot be seen from any angle a scene uses -- a blank painted wall where a
        // windscreen should be.  Nothing errored and nothing showed, which is the same fault the
        // buildings library's windows had on the far wall.
        //
        // The glass is the one thing here that is dark and clearly cooler than it is warm: the paint is
        // bright, the tires are near-black and neutral, and the ground is gray.  So counting the cool
        // dark pixels counts glass.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        foreach (string vehicle in Vehicles)
        {
            Canvas canvas = Driven(vehicle, "summer");
            int glass = 0;

            for (int x = 0; x < canvas.Width; x++)
            {
                for (int y = 0; y < canvas.Height; y++)
                {
                    Color pixel = canvas.GetPixel(x, y);

                    if (pixel.Blue > pixel.Red + 0.02 && pixel.Blue < 0.30)
                        glass++;
                }
            }

            Assert.IsTrue(glass > 12,
                $"a {vehicle} shows only {glass} pixels of glass; its windows are buried in its body");
        }
    }

    [TestMethod]
    public void TestTheFirstNumberIsALength()
    {
        // Every other library measures its things by height, and this one does not -- a vehicle is
        // described by how long it is.  The documentation says so, so it is worth holding to.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "vehicles.igl"),
            Path.Combine(_directory, "vehicles.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");
        int[] widths = new int[2];

        foreach ((string length, int index) in new[] { ("3", 0), ("7", 1) })
        {
            File.WriteAllText(scene, $$"""
                import 'vehicles' { Car }
                context { angles are degrees  no gamma }
                camera { location [0, 3, -22]  look at [0, 0.7, 0]  field of view 46 }
                point light { location [6, 12, -10] }
                background [0.2, 0.35, 0.9]
                object Car({{length}}, 'summer', 2)
                """);

            Assert.IsNull(Render(scene, 180, 70), $"a car of {length} should stand");

            Canvas canvas = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            int left = canvas.Width;
            int right = -1;

            // The background is the only strongly blue thing in the picture -- there is deliberately
            // no ground plane here -- so anything else is the car.
            for (int x = 0; x < canvas.Width; x++)
            {
                for (int y = 0; y < canvas.Height; y++)
                {
                    Color pixel = canvas.GetPixel(x, y);

                    if (pixel.Blue - pixel.Red > 0.2)
                        continue;

                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                }
            }

            widths[index] = right - left;
        }

        Assert.IsTrue(widths[1] > widths[0] * 1.6,
            $"a car of seven ({widths[1]} across) should be much longer than one of three " +
            $"({widths[0]}); the first number is a length");
    }

    /// <summary>
    /// Renders a scene small and fast, and hands back whatever stopped it.
    /// </summary>
    private string Render(string path, int wide = 40, int high = 30)
    {
        StringWriter captured = new ();
        TextWriter was = Console.Out;

        Console.SetOut(captured);

        try
        {
            ImageRenderer renderer = new LanguageParser(path).Parse();

            if (renderer is null)
                return captured.ToString();

            renderer.Render(new RenderOptions
            {
                OutputFileName = Path.Combine(_directory, "out.png"), Width = wide, Height = high
            });

            return captured.ToString().Contains("Error") ? captured.ToString() : null;
        }
        catch (Exception exception)
        {
            return exception.ToString();
        }
        finally
        {
            Console.SetOut(was);
        }
    }
    /// <summary>
    /// What the trains library holds out, written down here rather than read out of the library, so
    /// that a renamed primitive fails a test rather than quietly stopping being offered.
    /// </summary>
    private static readonly string[] RollingStock = ["Locomotive", "Tender"];

    [TestMethod]
    public void TestEveryPieceOfRollingStockBuilds()
    {
        // A library's primitives are not covered by the sweep above, which finds names by looking for
        // assignments -- a primitive is declared, not assigned.  So each one is asked for by name and
        // built, which is the only way a mistake inside one of them shows up as a test failure rather
        // than as a locomotive nobody can render.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trains.igl"),
            Path.Combine(_directory, "trains.igl"), true);

        foreach (string piece in RollingStock)
        foreach (string season in (string[]) ["summer", "winter"])
            Assert.IsNull(Run(piece, season), $"{piece} should build in {season}");
    }

    [TestMethod]
    public void TestATrackIsLaidToStandardGaugeWhateverLengthIsAskedFor()
    {
        // The gauge is the one number in this library that must not move with the size of anything,
        // because an engine dropped onto a length of line has to fit it.  Two very different lengths
        // of track are laid and the rails have to come out the same distance apart in both.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trains.igl"),
            Path.Combine(_directory, "trains.igl"), true);

        foreach (int length in (int[]) [12, 90])
        {
            string scene = Path.Combine(_directory, "scene.igl");

            // Looking straight down the rails from above, so the two bright heads are the only thing
            // in the picture and their spacing can be measured off it.
            File.WriteAllText(scene, $$"""
                import 'trains' { Track }
                context { angles are degrees  no gamma }
                camera { location [0, 9, 0]  look at [0, 0, 0]  up [1, 0, 0]  field of view 30 }
                point light { location [0, 14, 0] }
                background [0, 0, 0]
                object Track({{length}})
                """);

            Assert.IsNull(Render(scene), $"a track of {length} should lay");

            Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];

            // Each column is summed down the whole picture rather than sampled on one row, and the
            // brightest column in each half is taken as that rail.  Sampling a single row and calling
            // everything above a threshold "rail" does not work: the ballast comes close enough to the
            // threshold to be caught by it, and where the sleepers fall depends on how many there are,
            // so the same gauge measured 11 pixels at one length and 26 at another.  A rail runs the
            // whole height of this picture and nothing else does, so a column total tells them apart
            // with room to spare.
            int half = picture.Width / 2;
            int left = BrightestColumn(picture, 0, half);
            int right = BrightestColumn(picture, half, picture.Width);

            int measured = right - left;
            int expected = _gauge ?? (_gauge = measured).Value;

            Assert.IsTrue(Math.Abs(measured - expected) <= 1,
                $"a track of {length} measured {measured} pixels between the rails where the one " +
                $"before it measured {expected} -- the gauge is moving with the length");
        }
    }

    [TestMethod]
    public void TestATrackAlongAStraightSplineIsTheStraightTrack()
    {
        // `TrackAlong` sweeps the same cross-sections along a spline that `Track` lays straight, so along a
        // straight spline its rails must fall where the straight track's do -- the same gauge, the same place --
        // and round a bend, with a train on it, it must lay at all, summer or winter.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "trains.igl"),
            Path.Combine(_directory, "trains.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");
        List<(int Left, int Right)> rails = [];

        foreach (string laid in new[] { "object Track(12)", "object TrackAlong(Straight)" })
        {
            File.WriteAllText(scene, $$"""
                import 'trains' { Track, TrackAlong }
                context { angles are degrees  no gamma }
                camera { location [0, 9, 0]  look at [0, 0, 0]  up [1, 0, 0]  field of view 30 }
                point light { location [0, 14, 0] }
                background [0, 0, 0]
                Straight = spline { move to -6, 0, 0  line to 6, 0, 0 }
                {{laid}}
                """);

            Assert.IsNull(Render(scene), $"{laid} should lay");

            Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            int half = picture.Width / 2;

            rails.Add((BrightestColumn(picture, 0, half), BrightestColumn(picture, half, picture.Width)));
        }

        Assert.IsTrue(Math.Abs(rails[0].Left - rails[1].Left) <= 1 && Math.Abs(rails[0].Right - rails[1].Right) <= 1,
            $"the straight track's rails are at {rails[0]} and the swept track's at {rails[1]}");

        foreach (string season in (string[]) ["summer", "winter"])
        {
            File.WriteAllText(scene, $$"""
                import 'trains' { Locomotive, Tender, TrackAlong }
                camera { location [0, 30, -30]  look at [0, 0, 0] }
                point light { location [-10, 40, -20] }
                Bend = spline {
                    move to -20, 0, -20
                    line to 0, 0, -20
                    curve 11.05, 0, -20, 20, 0, -11.05 to 20, 0, 0
                }
                object TrackAlong(Bend, '{{season}}')
                object Locomotive(11.6, '{{season}}') { along Bend by 20  wheelbase 7 }
                object Tender(8.05, '{{season}}') { along Bend by 20 - 10.35  wheelbase 4.5 }
                """);

            Assert.IsNull(Render(scene), $"a train on a bend should stand in {season}");
        }
    }

    private int? _gauge;

    /// <summary>
    /// Finds the brightest column of a picture over a range of it, by total rather than by any one
    /// pixel, so that what is being looked for has to be bright all the way down.
    /// </summary>
    private static int BrightestColumn(Canvas picture, int from, int to)
    {
        int best = from;
        double most = -1;

        for (int x = from; x < to; x++)
        {
            double total = 0;

            for (int y = 0; y < picture.Height; y++)
                total += picture.GetPixel(x, y).Red;

            if (total > most)
            {
                most = total;
                best = x;
            }
        }

        Assert.IsTrue(most > 0, "this picture has nothing in it at all");

        return best;
    }

    /// <summary>
    /// Builds one piece of rolling stock and hands back whatever stopped it.
    /// </summary>
    private string Run(string piece, string season)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'trains' { {{piece}}, Track }
            context { angles are degrees  no gamma }
            camera { location [14, 6, -18]  look at [0, 2, 0]  field of view 46 }
            point light { location [-12, 16, -20] }
            background [0.5, 0.6, 0.8]
            object Track(30)
            object {{piece}}(11.6, '{{season}}')
            """);

        return Render(scene);
    }

    /// <summary>
    /// What the roads library holds out, written down here rather than read out of the library.
    /// </summary>
    private static readonly string[] RoadPieces =
    [
        "Road", "Curb", "Pavement", "Junction", "CurbCorner", "Crossing",
        "Crossroads", "Roundabout", "CurbArc", "CurbRing", "ParkingLot"
    ];

    [TestMethod]
    public void TestEveryRoadPieceBuilds()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "roads.igl"),
            Path.Combine(_directory, "roads.igl"), true);

        foreach (string piece in RoadPieces)
        foreach (string season in (string[]) ["summer", "winter", "wet"])
        foreach (int variant in (int[]) [0, 1, 2])
        {
            Assert.IsNull(Lay(piece, season, variant),
                $"{piece} should build in {season} as variant {variant}");
        }
    }

    [TestMethod]
    public void TestTheThreeRoadSurfacesAreActuallyDifferent()
    {
        // A variant that changes nothing is a lie in the documentation, and this one promises a good
        // deal: new asphalt nearly black, worn asphalt grayed, concrete pale.  So the three are not
        // merely required to differ -- they are required to come out in that *order*, brightest last,
        // which is the part that would break quietly if a color map were nudged.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "roads.igl"),
            Path.Combine(_directory, "roads.igl"), true);

        List<double> brightness = [];

        foreach (int variant in (int[]) [0, 1, 2])
        {
            Assert.IsNull(Lay("Road", "summer", variant), $"variant {variant} should lay");

            Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            double total = 0;
            int counted = 0;

            // The middle of the picture, which is carriageway and nothing else.
            for (int x = picture.Width / 3; x < picture.Width * 2 / 3; x++)
            for (int y = picture.Height / 2; y < picture.Height * 3 / 4; y++)
            {
                total += picture.GetPixel(x, y).Red;
                counted++;
            }

            brightness.Add(total / counted);
        }

        Assert.IsTrue(brightness[0] < brightness[1] - 0.01,
            $"new asphalt came out at {brightness[0]:F3} against worn at {brightness[1]:F3}, and new " +
            "asphalt is meant to be the darker of the two by a clear margin");
        Assert.IsTrue(brightness[1] < brightness[2] - 0.01,
            $"worn asphalt came out at {brightness[1]:F3} against concrete at {brightness[2]:F3}, and " +
            "concrete is meant to be the palest surface the library offers");
    }

    [TestMethod]
    public void TestAWetRoadIsDarkerFromAboveAndBrightAtAGraze()
    {
        // The library's account of a wet road is two claims, and each half would break alone.  Water
        // soaks in and darkens the surface, so looked down on, a wet road is darker than a dry one; and
        // the film on top mirrors by Fresnel, so looked across at a graze, it is brighter, carrying the
        // sky.  A wet road that only darkened would read as a dirty one, and one that only mirrored as a
        // dry road with a sheen.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "roads.igl"),
            Path.Combine(_directory, "roads.igl"), true);

        foreach (int variant in (int[]) [0, 1, 2])
        {
            const string above = "location [0, 10, -6]  look at [0, 0, 0]";
            const string graze = "location [0, 0.5, -16]  look at [0, 0, 0]";
            (double dryAbove, double wetAbove) = DryAndWet(variant, above);
            (double dryGraze, double wetGraze) = DryAndWet(variant, graze);

            Assert.IsTrue(wetAbove < dryAbove * 0.85,
                $"variant {variant} from above: wet {wetAbove:F4} against dry {dryAbove:F4}");
            Assert.IsTrue(wetGraze > dryGraze * 1.15,
                $"variant {variant} at a graze: wet {wetGraze:F4} against dry {dryGraze:F4}");
        }
    }

    /// <summary>
    /// Lays a road dry and wet, seen from the given place under a bright sky, and returns how bright the
    /// road itself is in each: the pixels where the dry picture shows something other than the sky.
    /// </summary>
    private (double Dry, double Wet) DryAndWet(int variant, string camera)
    {
        Canvas dry = RoadPicture("summer", variant, camera);
        Canvas wet = RoadPicture("wet", variant, camera);
        double dryTotal = 0;
        double wetTotal = 0;
        int counted = 0;

        for (int x = 0; x < dry.Width; x++)
        for (int y = 0; y < dry.Height; y++)
        {
            // The sky's red is 0.5, as near as eight bits hold it.
            if (Math.Abs(dry.GetPixel(x, y).Red - 0.5) < 0.004)
                continue;

            dryTotal += dry.GetPixel(x, y).Red;
            wetTotal += wet.GetPixel(x, y).Red;
            counted++;
        }

        Assert.IsTrue(counted > 100, $"too little road was seen from {camera}: {counted} pixels");

        return (dryTotal / counted, wetTotal / counted);
    }

    /// <summary>
    /// Lays a road in the given season and returns the picture of it.
    /// </summary>
    private Canvas RoadPicture(string season, int variant, string camera)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'roads' { Road }
            context { angles are degrees  no gamma }
            camera { {{camera}}  field of view 40 }
            point light { location [-10, 14, -14] }
            background [0.5, 0.6, 0.8]
            object Road(30, 7, '{{season}}', {{variant}})
            """);

        Assert.IsNull(Render(scene, 80, 60), $"the {season} road should lay");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// Lays one piece of road and hands back whatever stopped it.
    /// </summary>
    private string Lay(string piece, string season, int variant)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        // `Pavement` and `Road` take a width; `Curb` does not.
        // The pieces do not all take the same shape of call, and that is deliberate rather than untidy:
        // a curb has a length and no width, a corner has a radius, and a crossing has no variant of its
        // own because road paint is road paint.
        string call = piece switch
        {
            "Curb" => $"Curb(30, '{season}', {variant})",
            "CurbCorner" => $"CurbCorner(2.5, '{season}', {variant})",
            "Crossing" => $"Crossing(7, 3.5, '{season}')",
            "Junction" => $"Junction(7, 8, '{season}', {variant})",
            "Crossroads" => $"Crossroads(7, 6, 1.5, '{season}', {variant})",
            "Roundabout" => $"Roundabout(4.5, 6, '{season}', {variant})",
            "CurbArc" => $"CurbArc(6, 20, 50, 1, '{season}', {variant})",
            "CurbRing" => $"CurbRing(4.5, 0, '{season}', {variant})",
            "ParkingLot" => $"ParkingLot(13, 14, '{season}', {variant})",
            _ => $"{piece}(30, 7, '{season}', {variant})"
        };

        File.WriteAllText(scene, $$"""
            import 'roads' { {{piece}} }
            context { angles are degrees  no gamma }
            camera { location [0, 6, -13]  look at [0, 0, 0]  field of view 44 }
            point light { location [-10, 14, -14] }
            background [0.5, 0.6, 0.8]
            object {{call}}
            """);

        return Render(scene);
    }

    [TestMethod]
    public void TestACurbCornerIsExactlyTheNinetyDegreeCaseOfAnArc()
    {
        // The library says `CurbCorner` is the ninety-degree case of `CurbArc`, and says it to explain
        // why both exist.  A claim like that rots the moment one of them is touched and the other is not,
        // and nothing about a picture of a curb would make the drift obvious -- so the two are rendered
        // and held against each other pixel for pixel.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "roads.igl"),
            Path.Combine(_directory, "roads.igl"), true);

        Canvas corner = CurbPicture("CurbCorner(2.5)");
        Canvas arc = CurbPicture("CurbArc(2.5, 0, 90, 0)");

        Assert.AreEqual(corner.Width, arc.Width);
        Assert.AreEqual(corner.Height, arc.Height);

        for (int x = 0; x < corner.Width; x++)
        for (int y = 0; y < corner.Height; y++)
        {
            Assert.AreEqual(corner.GetPixel(x, y).Red, arc.GetPixel(x, y).Red, 1e-9,
                $"a corner and a ninety-degree arc differ at ({x},{y}); one of them has been changed " +
                "without the other, and the library claims they are the same thing");
        }
    }

    /// <summary>
    /// Renders one piece of curb from straight above and hands back the picture.
    /// </summary>
    private Canvas CurbPicture(string call)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'roads' { Curb, CurbCorner, CurbArc }
            context { angles are degrees  no gamma }
            camera { location [1.2, 7, 1.2]  look at [1.2, 0, 1.2]  up [1, 0, 0]
                     field of view 44 }
            point light { location [-6, 9, -8] }
            background [0, 0, 0]
            object {{call}}
            """);

        Assert.IsNull(Render(scene), $"{call} should build");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }


    /// <summary>
    /// What the windows and doors libraries hold out, written down rather than read out of them.
    /// </summary>
    private static readonly string[] Openings =
        ["Sash", "Casement", "Shutters", "Door", "GlazedDoor", "DoubleDoor", "Fanlight"];

    [TestMethod]
    public void TestEveryOpeningBuilds()
    {
        foreach (string name in (string[]) ["windows.igl", "doors.igl"])
        {
            File.Copy(
                Shipped.First(path => Path.GetFileName(path) == name),
                Path.Combine(_directory, name), true);
        }

        foreach (string opening in Openings)
        foreach (string season in (string[]) ["summer", "winter"])
        foreach (int variant in (int[]) [0, 1, 2, 3])
            Assert.IsNull(Fit(opening, season, variant), $"{opening} should fit in {season} as {variant}");
    }

    [TestMethod]
    public void TestASashsGlassShowsAndItsBarsDivideIt()
    {
        // The one fault these libraries are prone to, and it does not look like a fault -- it looks like
        // the geometry was never made.  The depths have to stack: glass deepest, bars in front of it,
        // frame in front of those.  Wrong one way and the glass hides the bars; wrong the other and the
        // wall hides the glass.
        //
        // **Two earlier versions of this test passed in both broken states**, which is worse than having
        // no test.  Counting dark pixels caught the shadow the sill throws; counting where a row crosses
        // the picture's midpoint caught the jambs and the sill's edge.  Scanning a whole picture for one
        // feature keeps finding everything except that feature.
        //
        // So the glass is *marked* instead.  The test owns its copy of the library, so it paints the
        // glass magenta and then looks at nothing else: magenta appearing at all means the wall is not
        // hiding it, and magenta appearing in three separate runs along a row means two glazing bars are
        // standing in front of it dividing it into three lights.
        string library = Path.Combine(_directory, "windows.igl");

        File.Copy(Shipped.First(path => Path.GetFileName(path) == "windows.igl"), library, true);

        // The *whole* material is replaced, not just its pigment.  Appending `ambient 1` after the
        // pigment does nothing, because the material's own `ambient 0.04` comes later in the block and
        // wins -- which rendered the marked glass almost black and had this test reporting no glass at
        // all when the geometry was perfectly correct.
        File.WriteAllText(library, File.ReadAllText(library).Replace(
            """
            WindowGlass = material {
                pigment [0.075, 0.095, 0.115]
                specular 0.58  shininess 150  reflective 0.04  fresnel  ambient 0.04
            }
            """.Replace("\n            ", "\n").Trim(),
            "WindowGlass = material { pigment [1, 0, 1]  ambient 1  diffuse 0  specular 0 }"));

        Assert.DoesNotContain("0.075, 0.095, 0.115", File.ReadAllText(library),
            "the glass material was not replaced, so this test would prove nothing");

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'windows' { Sash }
            context { angles are degrees  no gamma }
            camera { location [0, 1.05, -2.4]  look at [0, 1.05, 0]  field of view 40 }
            point light { location [-4, 5, -6] }
            background [0, 0, 0]
            cube { material { pigment [0.55, 0.5, 0.44] }  scale [1.2, 0.9, 0.14]  translate Y 1.0 }
            object Sash(0.30, 0.46, 0.14) { translate [0, 1.05, -0.14] }
            """);

        Assert.IsNull(Render(scene, 220, 170), "the sash should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int magenta = 0;
        int mostRuns = 0;

        for (int y = 0; y < picture.Height; y++)
        {
            int runs = 0;
            bool inRun = false;

            for (int x = 0; x < picture.Width; x++)
            {
                Color pixel = picture.GetPixel(x, y);
                bool isGlass = pixel.Red > 0.6 && pixel.Blue > 0.6 && pixel.Green < 0.3;

                if (isGlass)
                    magenta++;

                if (isGlass && !inRun)
                    runs++;

                inRun = isGlass;
            }

            mostRuns = Math.Max(mostRuns, runs);
        }

        Assert.IsTrue(magenta > 100,
            $"only {magenta} pixels of glass are visible; the wall is hiding it, which is what happens " +
            "when the glass is placed at positive Z");
        Assert.IsTrue(mostRuns >= 3,
            $"the glass shows as {mostRuns} run(s) across its widest row; a sash has two glazing bars " +
            "standing in front of it, so it should show as three.  One run means the glass is in front " +
            "of the bars and hiding them");
    }

    [TestMethod]
    public void TestABrokenWindowShowsTheRoomThroughTheRightPanes()
    {
        // The test owns its copy of the library, and paints the dark of the room magenta, so a hole in a
        // pane is the only thing on the window that can show magenta.  A sash asked for three broken panes
        // must show it in exactly three of its twelve, and a casement asked for one in exactly one of its
        // three; a window asked for none must show none, and must be the very window it always was.
        string library = Path.Combine(_directory, "windows.igl");

        File.Copy(Shipped.First(path => Path.GetFileName(path) == "windows.igl"), library, true);
        File.WriteAllText(library, File.ReadAllText(library).Replace(
            "WindowDark = material { pigment [0.008, 0.008, 0.010]  specular 0  ambient 0 }",
            "WindowDark = material { pigment [1, 0, 1]  ambient 1  diffuse 0  specular 0 }"));

        Assert.Contains("pigment [1, 0, 1]  ambient 1", File.ReadAllText(library),
            "the room's dark was not replaced, so this test would prove nothing");

        // How many of a window's panes show magenta, the window filling the picture square on: panes are the
        // cells of a grid across it, columns by rows.
        int BrokenPanes(string call, int columns, int rows, double wide, double tall)
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'windows' { Sash, Casement }
                context { angles are degrees  no gamma }
                orthographic camera { location [0, 0, -50]  look at [0, 0, 0]  field of view {{2 * Math.Atan(wide / 50) * 180 / Math.PI}} }
                point light { location [-4, 5, -6] }
                background [0, 0, 0]
                cube { material { pigment [0.55, 0.5, 0.44] }  scale [2, 2, 0.14]  translate Z 0.14 }
                object {{call}}
                """);

            Assert.IsNull(Render(scene, 240, 240), $"{call} should render");

            Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            HashSet<(int, int)> panes = [];

            for (int x = 0; x < picture.Width; x++)
            for (int y = 0; y < picture.Height; y++)
            {
                Color pixel = picture.GetPixel(x, y);

                if (pixel.Red < 0.8 || pixel.Green > 0.2 || pixel.Blue < 0.8)
                    continue;

                // The picture spans the window's width; its panes lie across [-wide, wide] and [-tall, tall].
                double across = (x + 0.5) / picture.Width * 2 * wide - wide;
                double up = wide - (y + 0.5) / picture.Height * 2 * wide;

                panes.Add(((int) Math.Floor((across + wide) / (2 * wide) * columns),
                    (int) Math.Floor((up + tall) / (2 * tall) * rows)));
            }

            return panes.Count;
        }

        Assert.AreEqual(3, BrokenPanes("Sash(0.45, 0.65, 0.14, 'summer', 1, 3)", 3, 4, 0.45, 0.65));
        Assert.AreEqual(5, BrokenPanes("Sash(0.45, 0.65, 0.14, 'summer', 2, 5)", 3, 4, 0.45, 0.65));
        Assert.AreEqual(0, BrokenPanes("Sash(0.45, 0.65, 0.14, 'summer', 1, 0)", 3, 4, 0.45, 0.65));
        Assert.AreEqual(1, BrokenPanes("Casement(0.45, 0.65, 0.14, 'summer', 1, 1)", 2, 1, 0.45, 0.65) +
                           BrokenPanes("Casement(0.45, 0.65, 0.14, 'summer', 1, 0)", 2, 1, 0.45, 0.65));

        // Unbroken, a window is the very picture it was before it could break.
        Canvas Pictured(string call)
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'windows' { Sash, Casement }
                context { angles are degrees  no gamma }
                camera { location [0.4, 0.3, -3.5]  look at [0, 0, 0]  field of view 50 }
                point light { location [-3, 4, -5] }
                background [0.7, 0.8, 0.9]
                cube { material { pigment [0.6, 0.55, 0.5] }  scale [2, 1.2, 0.08]  translate Z 0.08 }
                object {{call}}
                """);

            Assert.IsNull(Render(scene, 160, 120), $"{call} should render");

            return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        }

        Assert.IsFalse(Differs(Pictured("Sash(0.4, 0.6, 0.08)"), Pictured("Sash(0.4, 0.6, 0.08, 'summer', 1, 0)")));
        Assert.IsTrue(Differs(Pictured("Sash(0.4, 0.6, 0.08)"), Pictured("Sash(0.4, 0.6, 0.08, 'summer', 1, 2)")));
    }

    [TestMethod]
    public void TestADryStoneWallStandsAsLongAndTallAsAsked()
    {
        // A wall is asked for by its length and its height to the top of its coping, and stands both, square
        // on to a camera looking down its face.  Its stones are turned a little, so it may stand a hair over;
        // never under, and never by more than a stone's tilt.  Winter lays snow along its coping, and the
        // variant lays every stone afresh.
        File.Copy(Shipped.First(path => Path.GetFileName(path) == "rocks.igl"), Path.Combine(_directory, "rocks.igl"), true);

        (double Across, double Up) Wall(double length, double height, string season, int variant) => Measured(
            "rocks", "DryStoneWall", $"DryStoneWall({length}, {height}, '{season}', {variant})", 8, 1);

        foreach ((double length, double height) in new[] { (5.0, 1.2), (3.0, 0.9) })
        {
            (double across, double up) = Wall(length, height, "summer", 1);

            Assert.AreEqual(length, across, 0.08, $"a wall {length} long is {across}");
            Assert.AreEqual(height, up, 0.05, $"a wall {height} high is {up}");
        }

        Assert.IsTrue(Differs(Snapshot("rocks", "DryStoneWall", "DryStoneWall(3, 1, 'summer', 1)"),
            Snapshot("rocks", "DryStoneWall", "DryStoneWall(3, 1, 'winter', 1)")), "a wall in winter took no snow");
        Assert.IsTrue(Differs(Snapshot("rocks", "DryStoneWall", "DryStoneWall(3, 1, 'summer', 1)"),
            Snapshot("rocks", "DryStoneWall", "DryStoneWall(3, 1, 'summer', 2)")), "two variants of a wall were laid alike");
    }

    [TestMethod]
    public void TestRubbleLiesInEverySeason()
    {
        File.Copy(Shipped.First(path => Path.GetFileName(path) == "rocks.igl"), Path.Combine(_directory, "rocks.igl"), true);

        (double across, _) = Measured("rocks", "Rubble", "Rubble(2, 'summer', 1)", 4, 0.5);

        Assert.AreEqual(2, across, 0.4, $"a heap two across is {across}");
        Assert.IsTrue(Differs(Snapshot("rocks", "Rubble", "Rubble(1.5, 'summer', 1)"),
            Snapshot("rocks", "Rubble", "Rubble(1.5, 'winter', 1)")), "rubble in winter took no snow");
        Assert.IsTrue(Differs(Snapshot("rocks", "Rubble", "Rubble(1.5, 'summer', 1)"),
            Snapshot("rocks", "Rubble", "Rubble(1.5, 'summer', 2)")), "two heaps fell alike");
    }

    [TestMethod]
    public void TestCrazyPavingIsLaidToTheSizeAsked()
    {
        // Looked at from straight above, a path is as long and as wide as it was asked to be; after rain it
        // is wet, in winter it is snowed on along its edges, and each of those is a different path.
        File.Copy(Shipped.First(path => Path.GetFileName(path) == "roads.igl"), Path.Combine(_directory, "roads.igl"), true);

        (double along, double across) = Measured("roads", "CrazyPaving", "CrazyPaving(4, 1.2, 'summer', 1)", 6, 0, above: true);

        Assert.AreEqual(4, along, 0.06, $"a path 4 long is {along}");
        Assert.AreEqual(1.2, across, 0.06, $"a path 1.2 wide is {across}");

        Canvas dry = Snapshot("roads", "CrazyPaving", "CrazyPaving(3, 1, 'summer', 1)");

        Assert.IsTrue(Differs(dry, Snapshot("roads", "CrazyPaving", "CrazyPaving(3, 1, 'wet', 1)")), "a path after rain is not wet");
        Assert.IsTrue(Differs(dry, Snapshot("roads", "CrazyPaving", "CrazyPaving(3, 1, 'winter', 1)")), "a path in winter took no snow");
    }

    /// <summary>
    /// Measures one thing's silhouette, square on and far enough off that the view is parallel: how wide it is and
    /// how tall, looking down -Z at its face -- or, from above, how long along X and how wide along Z.
    /// </summary>
    private (double, double) Measured(string library, string name, string call, double span, double middle,
        bool above = false)
    {
        const int Pixels = 600;
        string scene = Path.Combine(_directory, "scene.igl");
        string camera = above
            ? $"orthographic camera {{ location [0, 100, 0]  look at [0, 0, 0]  up [0, 0, 1]  field of view {2 * Math.Atan(span / 200) * 180 / Math.PI} }}"
            : $"orthographic camera {{ location [0, {middle}, -100]  look at [0, {middle}, 0]  field of view {2 * Math.Atan(span / 200) * 180 / Math.PI} }}";

        File.WriteAllText(scene, $$"""
            import '{{library}}' { {{name}} }
            context { angles are degrees  no gamma }
            {{camera}}
            background [1, 1, 1]
            point light { location [0, 30, -100] }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, Pixels, Pixels), $"{call} should be made");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int leftmost = Pixels, rightmost = -1, topmost = Pixels, bottommost = -1;
        int ground = above ? Pixels : (int) Math.Round(Pixels / 2.0 + middle * Pixels / span);

        for (int x = 0; x < Pixels; x++)
        for (int y = 0; y < Math.Min(ground, Pixels); y++)
        {
            Color pixel = picture.GetPixel(x, y);

            if (pixel.Red >= 0.97 && pixel.Green >= 0.97 && pixel.Blue >= 0.97)
                continue;

            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
            topmost = Math.Min(topmost, y);
            bottommost = Math.Max(bottommost, y);
        }

        Assert.IsTrue(rightmost > leftmost, $"{call} was made of nothing at all");

        double wide = (rightmost - leftmost + 1) * span / Pixels;

        return above
            ? (wide, (bottommost - topmost + 1) * span / Pixels)
            : (wide, (ground - topmost) * span / Pixels);
    }

    /// <summary>
    /// Renders one thing small, lit and looked at from the front and a little above, and hands back the picture.
    /// </summary>
    private Canvas Snapshot(string library, string name, string call)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import '{{library}}' { {{name}} }
            context { angles are degrees  no gamma }
            camera { location [0.5, 2.2, -4.5]  look at [0, 0.5, 0]  field of view 50 }
            point light { location [-4, 8, -6] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, 160, 120), $"{call} should be made");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// Fits one opening into a plain wall and hands back whatever stopped it.
    /// </summary>
    private string Fit(string opening, string season, int variant)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string library = opening is "Sash" or "Casement" or "Shutters" ? "windows" : "doors";

        File.WriteAllText(scene, $$"""
            import '{{library}}' { {{opening}} }
            context { angles are degrees  no gamma }
            camera { location [0, 1.05, -3] look at [0, 1.05, 0]  field of view 44 }
            point light { location [-4, 5, -6] }
            background [0.5, 0.6, 0.8]
            cube { material { pigment [0.55, 0.5, 0.44] }  scale [1.2, 0.9, 0.14]  translate Y 1.0 }
            object {{opening}}(0.30, 0.46, 0.14, '{{season}}', {{variant}}) { translate [0, 1.05, -0.14] }
            """);

        return Render(scene);
    }

    /// <summary>
    /// What the outdoor lights library holds out, written down rather than read out of it.
    /// </summary>
    private static readonly string[] Lamps = ["StreetLamp", "WallLantern", "BollardLight"];

    [TestMethod]
    public void TestEveryLampStandsLitAndUnlit()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "outdoor-lights.igl"),
            Path.Combine(_directory, "outdoor-lights.igl"), true);

        foreach (string lamp in Lamps)
        foreach (string season in (string[]) ["summer", "winter"])
        foreach (int variant in (int[]) [0, 1])
        foreach (int lit in (int[]) [0, 1])
            Assert.IsNull(Erect(lamp, season, variant, lit), $"{lamp} should stand ({season}, {lit})");
    }

    [TestMethod]
    public void TestALitLampActuallyLightsTheGroundAndAnUnlitOneDoesNot()
    {
        // The whole promise of this library, and the one thing about it that could break silently.  A
        // lamp is emissive rather than a light -- an emitting medium inside a shell marked `gives
        // light` -- so there is nothing in the scene to fail loudly if that stops working.  The fitting
        // would go on rendering perfectly and simply stop lighting anything.
        //
        // So the same lamp is stood over the same ground in a scene with no light of its own, twice, and
        // the ground is required to be far brighter with it burning than with it out.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "outdoor-lights.igl"),
            Path.Combine(_directory, "outdoor-lights.igl"), true);

        double dark = GroundUnder(0);
        double lit = GroundUnder(1);

        // The numbers are small because the pool of light is a small part of the frame -- what matters
        // is that one of them is flatly zero and the other is not.
        Assert.IsTrue(dark < 0.005,
            $"the ground under an unlit lamp measured {dark:F4}; nothing should be lighting it");
        Assert.IsTrue(lit > 0.015,
            $"the ground under a lit lamp measured {lit:F4} against {dark:F4} unlit -- the lamp is not " +
            "lighting anything, which is what happens when its shell stops giving light or its lantern " +
            "closes over its own globe");
    }

    /// <summary>
    /// Stands one lamp over a plain floor in a scene with no light in it, and reports how bright the
    /// floor came out directly beneath it.
    /// </summary>
    private double GroundUnder(int lit)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'outdoor-lights' { StreetLamp }
            context { angles are degrees  no gamma  medium samples 24 }
            // Angled rather than straight down: a camera looking along its own up vector is degenerate,
            // and renders black, which reads exactly like a lamp that is not lighting anything.
            camera { location [4, 6, -5]  look at [0, 0.4, 0]  field of view 44 }
            background [0, 0, 0]
            plane { material { pigment [0.6, 0.6, 0.6]  ambient 0 } }
            object StreetLamp(5, 'summer', 1, {{lit}})
            """);

        Assert.IsNull(Render(scene, 120, 90), $"a lamp with lit = {lit} should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        double total = 0;

        // The whole picture: there is nothing in it but the floor and one lamp, so its mean is the
        // floor's brightness to within the small area the column covers -- and that area is the same
        // whether the lamp is burning or not, which is what makes the two readings comparable.
        for (int x = 0; x < picture.Width; x++)
        for (int y = 0; y < picture.Height; y++)
            total += picture.GetPixel(x, y).Red;

        return total / (picture.Width * picture.Height);
    }

    /// <summary>
    /// Erects one lamp and hands back whatever stopped it.
    /// </summary>
    private string Erect(string lamp, string season, int variant, int lit)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        double size = lamp == "StreetLamp" ? 5 : lamp == "BollardLight" ? 1 : 1.4;

        File.WriteAllText(scene, $$"""
            import 'outdoor-lights' { {{lamp}} }
            context { angles are degrees  no gamma  medium samples 12 }
            camera { location [6, 4, -8]  look at [0, 2, 0]  field of view 46 }
            point light { location [-6, 9, -9] }
            background [0.1, 0.1, 0.14]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            object {{lamp}}({{size}}, '{{season}}', {{variant}}, {{lit}})
            """);

        return Render(scene, 60, 45);
    }

    /// <summary>
    /// What the indoor lights library holds out, written down rather than read out of it.
    /// </summary>
    private static readonly string[] Fittings = ["TableLamp", "FloorLamp", "Pendant", "Sconce"];

    [TestMethod]
    public void TestEveryIndoorFittingStandsLitAndUnlit()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "indoor-lights.igl"),
            Path.Combine(_directory, "indoor-lights.igl"), true);

        // The variants run in fours: brass, steel and bronze under a tungsten bulb, then steel under the cool one.
        foreach (string fitting in Fittings)
        foreach (int variant in (int[]) [0, 1, 2, 3])
        foreach (int lit in (int[]) [0, 1])
            Assert.IsNull(Fit(fitting, variant, lit), $"{fitting} should stand ({variant}, {lit})");
    }

    /// <summary>
    /// The desk lamp stands lit and unlit in each of its enamels, turned to look at what it is told to.
    /// </summary>
    [TestMethod]
    public void TestTheAnglepoiseStandsLitAndUnlit()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "indoor-lights.igl"),
            Path.Combine(_directory, "indoor-lights.igl"), true);

        foreach (int variant in (int[]) [0, 1, 2, 3])
        foreach (int lit in (int[]) [0, 1])
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'indoor-lights' { Anglepoise }
                context { angles are degrees  no gamma  medium samples 12 }
                camera { location [0.6, 0.6, -1.2]  look at [0, 0.2, 0]  field of view 50 }
                background [0, 0, 0]
                plane { material { pigment [0.6, 0.6, 0.6]  ambient 0.05 } }
                object Anglepoise([0.35, 0, 0.1], 0.32, {{variant}}, {{lit}})
                """);

            Assert.IsNull(Render(scene, 60, 45), $"the anglepoise should stand ({variant}, {lit})");
        }
    }

    [TestMethod]
    public void TestALitFittingLightsTheRoomAndAnUnlitOneDoesNot()
    {
        // The same promise the street lamps make, and the same silent way of breaking it: a fitting is
        // emissive rather than a light, so nothing in the scene fails loudly when it stops lighting.
        // It would go on rendering perfectly and simply leave the room black.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "indoor-lights.igl"),
            Path.Combine(_directory, "indoor-lights.igl"), true);

        double dark = RoomUnder(0);
        double lit = RoomUnder(1);

        Assert.IsTrue(dark < 0.005,
            $"the floor under an unlit lamp measured {dark:F4}; nothing should be lighting it");
        Assert.IsTrue(lit > 0.02,
            $"the floor under a lit lamp measured {lit:F4} against {dark:F4} unlit -- the fitting is " +
            "not lighting anything, which is what happens when its shell stops giving light or its " +
            "shade closes over its own bulb");
    }

    [TestMethod]
    public void TestAShadeSendsFarMoreLightPastItsEndsThanThroughItsSide()
    {
        // This is the whole design of the library, and neither half of it is safe on its own.
        //
        // A shade is *supposed* to block: what makes a lamp read as a lamp is the cone it throws at the
        // ceiling and the pool it throws on the floor, with the wall beside it left comparatively dark.
        // Build the shade out of anything clear and that shape is gone -- the fitting becomes a bare
        // bulb in a room and lights everything evenly.
        //
        // But it must not block *everything* either.  Linen is not tin, and a shade that passes nothing
        // sideways leaves a hard-edged pool with black around it, which reads as a spotlight rather than
        // as a lamp.  So the side is required to be lit, and required to be much dimmer than the top.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "indoor-lights.igl"),
            Path.Combine(_directory, "indoor-lights.igl"), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'indoor-lights' { TableLamp }
            context { angles are degrees  no gamma  medium samples 20 }
            camera { location [0, 1.25, -2.6]  look at [0, 1.25, 0] }
            background [0, 0, 0]
            // The wall faces the camera.  Turned the other way it renders black however well the lamp
            // works, which looks exactly like a lamp that does not.
            plane {
                material { pigment [0.75, 0.75, 0.75]  specular 0  ambient 0 }
                rotate X -90  translate Z 0.35
            }
            object TableLamp(0.60) { translate [0, 0.95, 0] }
            """);

        Assert.IsNull(Render(scene, 300, 300), "the lamp should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        double above = Patch(picture, 130, 170, 45, 75);
        double beside = Patch(picture, 40, 70, 140, 170);

        Assert.IsTrue(beside > 0.002,
            $"the wall beside the shade measured {beside:F4}; linen is not tin, and a shade that " +
            "passes nothing sideways leaves a spotlight rather than a lamp");
        Assert.IsTrue(above > beside * 3,
            $"the wall above the shade measured {above:F4} against {beside:F4} beside it -- a shade " +
            "has to block far more than it passes, or the fitting is only a bare bulb");
    }

    /// <summary>
    /// The mean brightness of one rectangle of a picture.
    /// </summary>
    private static double Patch(Canvas picture, int fromX, int toX, int fromY, int toY)
    {
        double total = 0;

        for (int x = fromX; x < toX; x++)
        for (int y = fromY; y < toY; y++)
            total += picture.GetPixel(x, y).Red;

        return total / ((toX - fromX) * (toY - fromY));
    }

    /// <summary>
    /// Stands one table lamp over a plain floor in a room with no light of its own, and reports how
    /// bright the floor came out.
    /// </summary>
    private double RoomUnder(int lit)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'indoor-lights' { TableLamp }
            context { angles are degrees  no gamma  medium samples 20 }
            camera { location [1.1, 1.2, -1.9]  look at [0, 0.4, 0]  field of view 50 }
            background [0, 0, 0]
            plane { material { pigment [0.6, 0.6, 0.6]  ambient 0 } }
            object TableLamp(0.60, 1, {{lit}}) { translate Y 0.02 }
            """);

        Assert.IsNull(Render(scene, 120, 90), $"a fitting with lit = {lit} should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];

        return Patch(picture, 0, picture.Width, 0, picture.Height);
    }

    /// <summary>
    /// Stands one fitting in a room and hands back whatever stopped it.
    /// </summary>
    private string Fit(string fitting, int variant, int lit)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        // A pendant hangs from where it is put; everything else stands there.
        double size = fitting == "FloorLamp" ? 1.5 : fitting == "Sconce" ? 0.34 : 0.6;
        string place = fitting == "Pendant"
            ? "translate Y 2.6"
            : fitting == "Sconce" ? "translate [0, 1.7, 1.19]" : "translate Y 0.02";

        File.WriteAllText(scene, $$"""
            import 'indoor-lights' { {{fitting}} }
            context { angles are degrees  no gamma  medium samples 12 }
            camera { location [1.6, 1.5, -3.2]  look at [0, 1.1, 0]  field of view 50 }
            background [0, 0, 0]
            plane { material { pigment [0.6, 0.6, 0.6]  ambient 0.05 } }
            plane { material { pigment [0.6, 0.6, 0.6]  ambient 0.05 }  rotate X -90  translate Z 1.2 }
            object {{fitting}}({{size}}, {{variant}}, {{lit}}) { {{place}} }
            """);

        return Render(scene, 60, 45);
    }

    /// <summary>
    /// What the street furniture library holds out, written down rather than read out of it.
    /// </summary>
    private static readonly string[] Furniture =
        ["Bench", "LitterBin", "Bollard", "Railing", "PostBox", "BusShelter", "CycleStand"];

    [TestMethod]
    public void TestEveryPieceOfStreetFurnitureStandsInBothSeasons()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "street-furniture.igl"),
            Path.Combine(_directory, "street-furniture.igl"), true);

        foreach (string piece in Furniture)
        foreach (string season in (string[]) ["summer", "winter"])
        foreach (int variant in (int[]) [0, 1, 2])
            Assert.IsNull(Stand(piece, season, variant), $"{piece} should stand ({season}, {variant})");
    }

    [TestMethod]
    public void TestWinterPutsSnowOnTopOfAThingAndNotDownItsSides()
    {
        // Both halves matter and neither is safe alone.
        //
        // If nothing settles, `'winter'` is a parameter that does nothing and a snowy street renders as
        // a summer one -- the failure a season is there to prevent.
        //
        // If it settles *everywhere*, which is what painting the whole piece white would do, the result
        // is worse than nothing: it reads as a scene dusted in icing sugar rather than snowed on,
        // because real snow lies on the horizontal and is shrugged off everything else. So the top is
        // required to change a great deal and the side is required to barely change at all.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "street-furniture.igl"),
            Path.Combine(_directory, "street-furniture.igl"), true);

        (double summerTop, double summerSide) = Bollard("summer");
        (double winterTop, double winterSide) = Bollard("winter");

        Assert.IsTrue(winterTop > summerTop + 0.25,
            $"the top of the bollard measured {summerTop:F4} in summer and {winterTop:F4} in winter; " +
            "nothing settled on it, so the season is doing nothing");
        Assert.IsTrue(Math.Abs(winterSide - summerSide) < 0.05,
            $"the side of the bollard measured {summerSide:F4} in summer and {winterSide:F4} in " +
            "winter -- snow lies on the horizontal, and a piece whitened all over reads as icing " +
            "sugar rather than as snow");
    }

    [TestMethod]
    public void TestATurnedPieceIsAboutAsWideAsTheRealThing()
    {
        // A `lathe` is drawn to a radius of one and whatever height it needs, so scaling it *uniformly*
        // ties its width to its height -- and a bin, a bollard and a post are each about the same width
        // whatever height they are asked for. This shipped wrong: a metre-tall bin came out 840 across,
        // which is a water butt, and it looked entirely reasonable next to nothing.
        //
        // So the silhouette is measured. A litter bin is about 450 across for a metre of height; the
        // bounds here are wide enough that a redesign will not trip them and narrow enough that
        // uniform scaling, which would give 0.84, does.
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "street-furniture.igl"),
            Path.Combine(_directory, "street-furniture.igl"), true);

        double across = SilhouetteWidth("LitterBin", 1.0);

        Assert.IsTrue(across is > 0.32 and < 0.58,
            $"a litter bin a metre tall measured {across:F3} across; a real one is about 0.45, and " +
            "0.84 is what scaling its lathe uniformly would give");
    }

    /// <summary>
    /// Renders one piece head-on against a bright background and reports how wide its silhouette is,
    /// in the same units the piece was asked for.
    /// </summary>
    private double SilhouetteWidth(string piece, double height)
    {
        // A square picture of a known slice of the world, looked at down -Z from far enough that the
        // perspective across the piece is small: 8 units of camera distance across 2 units of view.
        const int Pixels = 400;
        const double Across = 2.0;
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'street-furniture' { {{piece}} }
            context { angles are degrees  no gamma }
            camera { location [0, {{height / 2}}, -8]  look at [0, {{height / 2}}, 0]  field of view 14.25 }
            background [1, 1, 1]
            point light { location [0, 6, -8] }
            object {{piece}}({{height}}, 'summer', 0)
            """);

        Assert.IsNull(Render(scene, Pixels, Pixels), $"{piece} should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int leftmost = Pixels;
        int rightmost = -1;

        for (int x = 0; x < Pixels; x++)
        for (int y = 0; y < Pixels; y++)
        {
            // Anything not the white background is the piece.
            if (picture.GetPixel(x, y).Red >= 0.9)
                continue;

            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
        }

        Assert.IsTrue(rightmost > leftmost, $"{piece} rendered as nothing at all");

        return (rightmost - leftmost + 1) * Across / Pixels;
    }

    /// <summary>
    /// Stands one cast-iron bollard and reports how bright its crown and its shaft came out.  The iron
    /// is nearly black, so anything that settles on it shows plainly.
    /// </summary>
    private (double Top, double Side) Bollard(string season)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'street-furniture' { Bollard }
            context { angles are degrees  no gamma }
            // Looking down on it a little, so the crown is in the picture as well as the shaft.
            camera { location [0, 1.75, -1.5]  look at [0, 0.60, 0]  field of view 42 }
            background [0.15, 0.16, 0.18]
            plane { material { pigment [0.30, 0.30, 0.30]  ambient 0.05 } }
            point light { location [-3, 5, -4] }
            object Bollard(0.95, '{{season}}', 0)
            """);

        Assert.IsNull(Render(scene, 200, 200), $"a bollard in {season} should render");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];

        // The crown, and a stretch of the shaft well below it.  Both were found by rendering the two
        // seasons and asking where they actually differ, rather than by guessing at the geometry: the
        // cap occupies x 93..105, y 51..58, and nothing else in the picture changes but the cap's own
        // faint shadow on the ground to its right.  (It was x 94..105, y 63..70 while the camera still
        // saw wider than its field of view: tilted down this far, by about a quarter.)
        return (Patch(picture, 93, 106, 51, 59), Patch(picture, 92, 110, 100, 140));
    }

    /// <summary>
    /// Stands one piece of furniture and hands back whatever stopped it.
    /// </summary>
    private string Stand(string piece, string season, int variant)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        // The three that run along a pavement are given a length; the rest a height.
        double size = piece is "Bench" or "Railing" or "BusShelter" ? 3.0
            : piece == "CycleStand" ? 0.72 : 1.1;

        File.WriteAllText(scene, $$"""
            import 'street-furniture' { {{piece}} }
            context { angles are degrees  no gamma }
            camera { location [3.4, 2.6, -5.2]  look at [0, 0.9, 0]  field of view 50 }
            background [0.55, 0.62, 0.72]
            plane { material { pigment [0.55, 0.54, 0.52]  ambient 0.08 } }
            point light { location [-4, 7, -6] }
            object {{piece}}({{size}}, '{{season}}', {{variant}})
            """);

        return Render(scene, 60, 45);
    }

    // -- Plans -----------------------------------------------------------------------------------

    /// <summary>
    /// The plan the buried-window tests are built on, written as a scene would write it.
    /// <para>
    /// A long range, and a cross wing whose flank runs out from under one of the range's windows.  The
    /// range covers x -3..3 and z -15..15; the cross wing, turned a quarter, covers x 1.5..11.5 and
    /// z -1.6..7.6.  The range's right wall carries three windows, at z -8, 0 and 8: one well clear of
    /// the cross wing, one swallowed whole, and one straddling its edge.
    /// </para>
    /// </summary>
    private const string LongRange = "list(   6, 4.4, 30,  0,   0, 0, FaceFront)";
    private const string CrossWing = "list( 9.2, 3.4, 10, 90, 6.5, 3, NoDoor)";

    /// <summary>
    /// Raises a plan and hands back the picture, looked at from over the inside corner where the two
    /// wings meet.  Wings given as one plan know what the other swallows; given a plan apiece they do
    /// not, and that pair is what the buried-window tests compare.
    /// </summary>
    private Canvas Planned(
        string wings, bool together, string where = "[21, 7.5, 23]", string at = "[4.5, 2.6, 6.5]")
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string raised = together
            ? $"object Plan(list({wings.Replace(";", ", ")}))"
            : string.Join("\n", wings.Split(";").Select(wing => $"object Plan(list({wing}))"));

        File.WriteAllText(scene, $$"""
            import 'plans' { Plan, NoDoor, FaceFront }
            context { angles are degrees  no gamma }
            camera { location {{where}}  look at {{at}}  field of view 46 }
            point light { location [16, 26, 22] }
            background [0.5, 0.6, 0.8]
            plane { material { pigment [0.3, 0.3, 0.3] } }
            {{raised}}
            """);

        Assert.IsNull(Render(scene, 360, 260), "the plan should build");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// Copies the plans library into the working directory, so that these test the one in the
    /// repository rather than whatever is installed.
    /// </summary>
    private void UsePlans()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "plans.igl"),
            Path.Combine(_directory, "plans.igl"), true);
    }

    [TestMethod]
    public void TestAPlanTellsABuriedSpotFromAnOpenOne()
    {
        // The whole library rests on one question -- is this spot out in the open, or inside another
        // wing -- so that question is asked directly here, at spots worked out by hand from the two
        // rectangles, rather than inferred from a picture of a house.
        //
        // The two spots either side of z = 8 are the ones that matter, and they are why this is a
        // table rather than a single case: the cross wing's flank ends at z = 7.6, so a window centred
        // on 8 and reaching 0.66 either way has one end buried and one end in daylight.  Ask about its
        // middle alone and the answer is a confident, wrong "open".
        UsePlans();

        (double X, double Z, bool Open, string Why)[] spots =
        [
            (3.066, -8.66, true,  "past the cross wing, at the near end of the far window"),
            (3.066, -7.34, true,  "past the cross wing, at the far end of the far window"),
            (3.066, -0.66, false, "one end of the window the cross wing swallows whole"),
            (3.066,  0.66, false, "the other end of it"),
            (3.066,  7.34, false, "the buried end of the window straddling the cross wing's flank"),
            (3.066,  8.66, true,  "the daylit end of that same window"),
            (3.066, 20.00, true,  "beyond the end of both wings"),
            (-3.066, 0.00, true,  "the range's other wall, which nothing stands against")
        ];

        // A sphere per spot, put down only where the library says there is daylight, against the same
        // row written out with the spheres it should have -- so the comparison is of pictures that are
        // either identical or not, and no color has to be recognised.
        string asked = string.Join("\n", spots.Select((spot, at) =>
            $"if (OpenAir(plan, {spot.X}, {spot.Z}) == 1) {{ sphere {{ scale 0.8  translate X {at * 2 - 7} }} }}"));
        string expected = string.Join("\n", spots
            .Select((spot, at) => (spot, at))
            .Where(pair => pair.spot.Open)
            .Select(pair => $"sphere {{ scale 0.8  translate X {pair.at * 2 - 7} }}"));

        Assert.IsFalse(Differs(Probed(asked), Probed(expected)),
            "the library disagrees with the spots worked out by hand: " +
            string.Join("; ", spots.Select(spot =>
                $"({spot.X}, {spot.Z}) should be {(spot.Open ? "open" : "buried")} -- {spot.Why}")));
    }

    /// <summary>
    /// Renders a row of probe spheres, whichever way they were arrived at.
    /// </summary>
    private Canvas Probed(string body)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'plans' { OpenAir }
            context { angles are degrees  no gamma }
            camera { location [0, 0, -30]  look at [0, 0, 0]  field of view 40 }
            point light { location [-6, 8, -10] }
            background [0.5, 0.6, 0.8]
            plan = list({{LongRange}}, {{CrossWing}})
            group {
            {{body}}
            }
            """);

        Assert.IsNull(Render(scene, 300, 120), "the probe scene should build");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    [TestMethod]
    public void TestAWingLosesTheWindowsTheWingNextDoorBuries()
    {
        // The same two wings twice: once as one plan, where each knows what the other swallows, and
        // once as a plan apiece, where neither does.
        //
        // The camera is over the inside corner, and that is not decoration.  A window buried *whole*
        // sits inside solid masonry and shows nothing either way, so a picture framed anywhere else
        // comes out identical whether or not the library does its job -- which is exactly what the
        // first version of this test did, and it passed on a library that was leaving the wrong
        // windows in.  What shows here is the one the cross wing's flank runs out from under: half
        // swallowed, half hanging in the corner with its sill in mid-air.
        UsePlans();

        Assert.IsTrue(
            Differs(Planned($"{LongRange};{CrossWing}", true),
                    Planned($"{LongRange};{CrossWing}", false)),
            "two wings raised as one plan look exactly like two wings that know nothing of each " +
            "other; the windows at the join are not being left out");
    }

    [TestMethod]
    public void TestAPlanRaisesEveryWingInIt()
    {
        // A plan walks its list, and the wing it hands to each turn has to be *that* turn's wing.  This
        // is the one thing the library gained when the language grew a list, and it is the one thing
        // that is invisible when it goes wrong: a plan that handed every turn the same wing raises a
        // building each time and draws them all in the same place, which reads as one building rather
        // than as a mistake.
        //
        // Three houses, standing well apart so that none of them buries anything of another's, built
        // once as one plan and once as a plan apiece.  Those have to come out the same picture.  They
        // are far apart on purpose: this is about the walk and not about the burying, and the camera
        // is pulled back far enough to hold all three, since a wing left out of shot is a wing this
        // cannot speak for -- which is how the first version of this test came to pass on a plan that
        // raised its first wing three times.
        UsePlans();

        const string Three = "list(6, 4.4, 10, 0, -16, 0, FaceFront);" +
                             "list(5, 3.6,  8, 0,   0, 0, FaceFront);" +
                             "list(7, 5.0, 12, 0,  17, 0, FaceFront)";

        Assert.IsFalse(
            Differs(Planned(Three, true, "[0, 16, -52]", "[0, 3, 0]"),
                    Planned(Three, false, "[0, 16, -52]", "[0, 3, 0]")),
            "three wings named in one plan do not look like the same three raised one at a time; " +
            "the plan is not walking its list and giving each turn its own wing");
    }

    [TestMethod]
    public void TestAPlanPutsEachWingWhereItSays()
    {
        // Four of the seven numbers a wing is written with are its size, and three place it.  A number
        // a scene may pass has to be a number that does something, and `x` and `z` are the two that
        // would go unnoticed if they did not: the picture would still be a building.
        UsePlans();

        string scene = Path.Combine(_directory, "scene.igl");
        Canvas[] pictures = new Canvas[2];

        foreach (int at in new[] { 0, 1 })
        {
            File.WriteAllText(scene, $$"""
                import 'plans' { Plan, FaceFront }
                context { angles are degrees  no gamma }
                camera { location [0, 9, -26]  look at [0, 4, 0]  field of view 46 }
                point light { location [-9, 20, -12] }
                background [0.5, 0.6, 0.8]
                plane { material { pigment [0.3, 0.3, 0.3] } }
                object Plan(list(list(6, 4.4, 10, 0, {{at * 5}}, {{at * 3}}, FaceFront)))
                """);

            Assert.IsNull(Render(scene, 320, 240), "the plan should build");

            pictures[at] = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        }

        Assert.IsTrue(Differs(pictures[0], pictures[1]),
            "a wing told to stand somewhere else stood in the same place; the plan's x and z are " +
            "not reaching the geometry");
    }

    [TestMethod]
    public void TestAPlanTurnsEachWingTheWayItSays()
    {
        // And the third of the three that place a wing.  A turn is the one a scene is most likely to
        // get away with writing and never notice, since a wing turned a half looks much like a wing
        // that is not -- so this asks for a quarter, which changes the silhouette outright.
        UsePlans();

        string scene = Path.Combine(_directory, "scene.igl");
        Canvas[] pictures = new Canvas[2];

        foreach (int at in new[] { 0, 1 })
        {
            File.WriteAllText(scene, $$"""
                import 'plans' { Plan, NoDoor }
                context { angles are degrees  no gamma }
                camera { location [0, 9, -26]  look at [0, 4, 0]  field of view 46 }
                point light { location [-9, 20, -12] }
                background [0.5, 0.6, 0.8]
                plane { material { pigment [0.3, 0.3, 0.3] } }
                object Plan(list(list(6, 4.4, 10, {{at * 90}}, 0, 0, NoDoor)))
                """);

            Assert.IsNull(Render(scene, 320, 240), "the plan should build");

            pictures[at] = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        }

        Assert.IsTrue(Differs(pictures[0], pictures[1]),
            "a wing turned a quarter looks exactly like one that was not turned at all; the plan's " +
            "turn is not reaching the geometry");
    }

    /// <summary>
    /// Copies the instruments library beside the scenes this class writes.
    /// </summary>
    private void UseInstruments()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "instruments.igl"),
            Path.Combine(_directory, "instruments.igl"), true);
    }

    [TestMethod]
    public void TestEveryGuitarIsAsBigAsTheRealThing()
    {
        // Each guitar seen square on against white, from far enough off that the view is a plan of it, and
        // measured: how wide it stands and how tall.  The widths are the published ones -- a 16 in lower bout
        // on the acoustic, 12.75 on the electric with the jack a little proud of its rim, 13 on the bass --
        // and the heights the ones the documentation gives, which are each within a few percent of what the
        // dealers list.  A body drawn at the wrong scale, or a neck run out a fret too far, fails here.
        UseInstruments();

        (string guitar, double wide, double tall)[] expected =
        [
            ("AcousticGuitar", 16.0, 40.55),
            ("ElectricGuitar", 12.85, 38.3),
            ("BassGuitar", 13.0, 45.0)
        ];

        foreach ((string guitar, double wide, double tall) in expected)
        {
            (double across, double up) = GuitarSilhouette(guitar);

            Assert.IsTrue(Math.Abs(across - wide) < 0.25,
                $"{guitar} measured {across:F2} across where it should be {wide:F2}");
            Assert.IsTrue(Math.Abs(up - tall) < 0.3,
                $"{guitar} measured {up:F2} tall where it should be {tall:F2}");
        }
    }

    /// <summary>
    /// Renders one guitar square on against white and reports how wide and how tall its silhouette is, in
    /// inches, checking that its lowest point stands on the ground.
    /// </summary>
    private (double Across, double Up) GuitarSilhouette(string guitar)
    {
        (double across, double up, double bottom) = Silhouette(guitar, $"{guitar}()", 23);

        // Its lowest point is the end pin or strap button it stands on, on the ground.
        Assert.IsTrue(Math.Abs(bottom) < 0.15, $"{guitar} stands at {bottom:F2}, not on the ground");

        return (across, up);
    }

    /// <summary>
    /// Renders one piece of the instruments library square on from in front against white, looking at
    /// `middle` inches up, and reports how wide and how tall its silhouette is and where its lowest point is.
    /// </summary>
    private (double Across, double Up, double Bottom) Silhouette(string name, string call, double middle,
        string camera = null)
    {
        // Fifty inches across 500 pixels, a tenth of an inch to each, looked at from far enough off that
        // the view is all but parallel.
        const int Pixels = 500;
        const double Across = 50.0;
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'instruments' { {{name}}, DrumRedSparkle }
            context { angles are degrees  no gamma }
            {{camera ?? $"orthographic camera {{ location [0, {middle}, -100]  look at [0, {middle}, 0]  field of view 28.0725 }}"}}
            background [1, 1, 1]
            point light { location [0, 30, -100] }
            object {{call}}
            """);

        Assert.IsNull(Render(scene, Pixels, Pixels), $"{call} should build");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int leftmost = Pixels, rightmost = -1, topmost = Pixels, bottommost = -1;

        for (int x = 0; x < Pixels; x++)
        for (int y = 0; y < Pixels; y++)
        {
            Color pixel = picture.GetPixel(x, y);

            if (pixel.Red >= 0.97 && pixel.Green >= 0.97 && pixel.Blue >= 0.97)
                continue;

            leftmost = Math.Min(leftmost, x);
            rightmost = Math.Max(rightmost, x);
            topmost = Math.Min(topmost, y);
            bottommost = Math.Max(bottommost, y);
        }

        Assert.IsTrue(rightmost > leftmost, $"{call} rendered as nothing at all");

        return ((rightmost - leftmost + 1) * Across / Pixels, (bottommost - topmost + 1) * Across / Pixels,
            middle - (bottommost + 1 - Pixels / 2.0) * Across / Pixels);
    }

    [TestMethod]
    public void TestEveryDrumAndCymbalIsAsBigAsItIsAskedFor()
    {
        // The drums are pieces made to whatever sizes they are asked for, so the sizes have to be what makes
        // them: a drum is its diameter across plus the flanges of its hoops, 0.84 in all, and its depth plus
        // its hoops standing over its heads, 0.99; a cymbal is its diameter across and its bow and bell
        // high.  A size that stopped reaching the geometry -- a hoop drawn at a fixed radius, say -- fails here.
        UseInstruments();

        (string name, string call, double wide, double tall)[] expected =
        [
            ("Drum", "Drum(10, 8, 6, DrumRedSparkle)", 10.84, 8.99),
            ("Drum", "Drum(16, 12, 8, DrumRedSparkle)", 16.84, 12.99),
            // The snare's strainer lever stands 0.3 past its hoop's flange on the one side.
            ("SnareDrum", "SnareDrum(14, 5.5, DrumRedSparkle)", 15.14, 6.49),
            ("Cymbal", "Cymbal(18)", 18.0, 1.57)
        ];

        foreach ((string name, string call, double wide, double tall) in expected)
        {
            (double across, double up, _) = Silhouette(name, call, 0);

            Assert.IsTrue(Math.Abs(across - wide) < 0.25, $"{call} measured {across:F2} across where it should be {wide:F2}");
            Assert.IsTrue(Math.Abs(up - tall) < 0.25, $"{call} measured {up:F2} tall where it should be {tall:F2}");
        }
    }

    [TestMethod]
    public void TestAGrandPianoIsAsBigAsTheRealThing()
    {
        // Seen from straight above with its lid down, a grand is its case's outline, which is drawn to the
        // published size of a six-foot grand: 58.7 across and 73.2 from its keys' front to its tail, the key
        // slip standing a quarter inch further forward.  Eighty inches across 500 pixels here, the picture
        // centered over the case.
        UseInstruments();

        (double across, double along, _) = Silhouette("GrandPiano", "GrandPiano(0)", 0,
            "orthographic camera { location [0, 200, 36.6]  look at [0, 0, 36.6]  up [0, 0, 1]  field of view 22.62 }");
        double scale = 80.0 / 50.0;

        Assert.IsTrue(Math.Abs(across * scale - 58.7) < 0.4, $"the grand measured {across * scale:F2} across where it should be 58.7");
        Assert.IsTrue(Math.Abs(along * scale - 73.45) < 0.4, $"the grand measured {along * scale:F2} long where it should be 73.45");
    }

    [TestMethod]
    public void TestASpeakerStackIsTheSizeTheDocumentationSays()
    {
        // 24 across with its steel corners 0.4 proud either side, and 64 tall standing on the floor: the corners
        // stand proud at the front and sides only, so the cabinets stand on one another and on the ground.  A
        // hundred inches across 500 pixels here.
        UseInstruments();

        (double across, double up, double bottom) = Silhouette("SpeakerStack", "SpeakerStack()", 0,
            "orthographic camera { location [0, 35, -200]  look at [0, 35, 0]  field of view 28.0725 }");

        Assert.IsTrue(Math.Abs(across * 2 - 24.8) < 0.4, $"the stack measured {across * 2:F2} across where it should be 24.8");
        Assert.IsTrue(Math.Abs(up * 2 - 64) < 0.4, $"the stack measured {up * 2:F2} tall where it should be 64");
        // The helper measures from the middle it was told, nought, at its own scale; this camera looks at 35 up at
        // twice that scale.
        double footing = 35 + bottom * 2;

        Assert.IsTrue(Math.Abs(footing) < 0.25, $"the stack stands at {footing:F2}, not on the ground");
    }

    [TestMethod]
    public void TestAPianoBenchsSeatIsAsHighAsItIsAskedFor()
    {
        // The height asked for is the top of the seat; the bench is 22.5 across with its knobs a little
        // further out, whatever its height.
        UseInstruments();

        foreach (double height in new[] { 19.5, 22.0 })
        {
            (double across, double up, double bottom) = Silhouette("PianoBench", $"PianoBench({height})", 12);

            Assert.IsTrue(Math.Abs(up - height) < 0.25, $"a bench asked for {height} high measured {up:F2}");
            Assert.IsTrue(Math.Abs(bottom) < 0.15, $"a bench {height} high stands at {bottom:F2}, not on the floor");
            Assert.IsTrue(Math.Abs(across - 24.2) < 0.3, $"a bench {height} high measured {across:F2} across");
        }
    }

    [TestMethod]
    public void TestAKeyboardIsAsWideAsItsKeysAndItsStandAndBenchAsHigh()
    {
        // A keyboard is its white keys across, 0.925 each, and 8.4 of cheeks and wheels; its stand's arms and its
        // bench's seat stand as high as they are asked.  A hundred inches across 500 pixels here.
        UseInstruments();

        const string Camera = "orthographic camera { location [0, 20, -200]  look at [0, 20, 0]  field of view 28.0725 }";

        foreach ((int keys, double wide) in new[] { (61, 41.7), (88, 56.5) })
        {
            (double across, _, _) = Silhouette("StageKeyboard", $"StageKeyboard({keys})", 0, Camera);

            Assert.IsTrue(Math.Abs(across * 2 - wide) < 0.4, $"a {keys}-key keyboard measured {across * 2:F2} across where it should be {wide}");
        }

        foreach ((string name, double height) in new[] { ("KeyboardStand", 26.0), ("KeyboardStand", 32.0), ("KeyboardBench", 20.0) })
        {
            (_, double up, double bottom) = Silhouette(name, $"{name}({height})", 0, Camera);
            double footing = 20 + bottom * 2;

            Assert.IsTrue(Math.Abs(up * 2 - height) < 0.4, $"{name}({height}) measured {up * 2:F2} high");
            Assert.IsTrue(Math.Abs(footing) < 0.25, $"{name}({height}) stands at {footing:F2}, not on the floor");
        }
    }

    [TestMethod]
    public void TestAnAcousticsLowerFourStringsAreBronzeAndItsTopTwoSteel()
    {
        // A steel-string acoustic's low E, A, D and G are phosphor bronze wound over steel, and its B and high
        // E plain steel -- silver against gold, which is what a close look at one shows first.  Seen square
        // on across the neck, over the dark board, each string's brightest pixels should carry its metal's
        // color: the bronze strongly warm, the steel neutral.
        UseInstruments();

        const int Wide = 600;
        const int High = 60;
        const double Across = 3.0;
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, """
            import 'instruments' { AcousticGuitar }
            context { angles are degrees  no gamma }
            orthographic camera { location [0, 27.28, -100]  look at [0, 27.28, 0]  field of view 1.7186 }
            background [0.5, 0.5, 0.5]
            point light { location [-20, 40, -100]  color [0.3, 0.3, 0.3] }
            object AcousticGuitar()
            """);

        // Lit dimly against gray, so that neither the strings' highlights nor the backdrop they mirror
        // reach white, where every metal looks alike.
        Assert.IsNull(Render(scene, Wide, High), "the acoustic should build");

        Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];

        for (int k = 0; k < 6; k++)
        {
            // Where the string crosses 27 in up the body, between the saddle and the nut.
            double atSaddle = -1.09 + k * 0.436;
            double saddleY = 8.83 + 0.055 * atSaddle;
            double atNut = -0.725 + k * 0.29;
            double x = atSaddle + (atNut - atSaddle) * (27 - saddleY) / (34.31 - saddleY);
            int column = (int) Math.Round(Wide / 2.0 + x * Wide / Across);
            double red = 0, blue = 0;
            int counted = 0;

            // The string's own pixels -- brighter than the dark board behind it -- leaving out the glint
            // down its middle, where its round mirrors the lamp: that clips to white in every channel,
            // and white says nothing about which metal it is.
            for (int c = column - 6; c <= column + 6; c++)
            for (int r = 5; r < High - 5; r++)
            {
                Color pixel = picture.GetPixel(c, r);

                if (pixel.Red + pixel.Green + pixel.Blue < 0.3 || Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue)) >= 0.99)
                    continue;

                red += pixel.Red;
                blue += pixel.Blue;
                counted++;
            }

            Assert.IsTrue(counted > 20, $"string {k} was not found where it should cross the neck");

            double warmth = red / Math.Max(blue, 1e-6);

            if (k < 4)
                Assert.IsTrue(warmth > 1.5, $"string {k} should be bronze, but it is only {warmth:F2} as red as blue");
            else
                Assert.IsTrue(warmth < 1.15, $"string {k} should be plain steel, but it is {warmth:F2} as red as blue");
        }
    }

    /// <summary>
    /// Copies the eagle library beside the scenes this class writes.
    /// </summary>
    private void UseEagle()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "eagle.igl"),
            Path.Combine(_directory, "eagle.igl"), true);
    }

    /// <summary>
    /// Whether a pixel of a picture of the eagle library's things is the backdrop they stand against: a green that
    /// nothing in the library is, counted only where it is that green and nothing else.  White will not do here, as it
    /// does for the instruments, since the Eagle's windows and lamps are glass, and glass seen at a graze mirrors
    /// whatever is behind it.
    /// </summary>
    private static bool IsTheBackdrop(Color pixel) => pixel.Red < 0.03 && pixel.Blue < 0.03 && pixel.Green > 0.97;

    /// <summary>
    /// Renders things from the eagle library, each written out whole, against the backdrop, through an orthographic
    /// camera looking at `at` from the way `back` points with `up` up, `size` meters to a pixel and `wide` by `high`
    /// pixels, lit from the way `light` points by a dim light, so that nothing in it reaches white.
    /// </summary>
    private Canvas EagleView(IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high, string light)
    {
        return OrthographicView("import 'eagle' { Eagle, EaglePod, EagleLaunchPad }", things, at, back, up, size,
            wide, high, light);
    }

    /// <summary>
    /// Renders things after the given import, as <see cref="EagleView"/> does: each written out whole, against the
    /// backdrop, through an orthographic camera.
    /// </summary>
    private Canvas OrthographicView(string import, IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high, string light)
    {
        // An orthographic camera's field of view spans the picture's longer side.
        const double Distance = 200;
        double angle = 2 * Math.Atan(Math.Max(wide, high) * size / 2 / Distance) * 180 / Math.PI;
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene,
            import + "\n" +
            "context { angles are degrees  no gamma }\n" +
            $"orthographic camera {{ location [{at.X + back.X * Distance}, {at.Y + back.Y * Distance}, " +
            $"{at.Z + back.Z * Distance}]  look at [{at.X}, {at.Y}, {at.Z}]  up {up}  field of view {angle:F10} }}\n" +
            "background [0, 1, 0]\n" +
            $"distant light {{ direction {light}  color [0.5, 0.5, 0.5] }}\n" +
            string.Join("\n", things) + "\n");

        Assert.IsNull(Render(scene, wide, high), "the library's things should build");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// How far what stands in the columns `from` to `to` of a picture from <see cref="EagleView"/> reaches, in meters
    /// from the picture's middle along its right and its up, `size` meters to a pixel: each to the outer edge of the
    /// outermost pixel that is not the backdrop.
    /// </summary>
    private static (double Left, double Right, double Bottom, double Top) ReachIn(Canvas picture, int from, int to,
        double size)
    {
        int left = int.MaxValue, right = -1, top = int.MaxValue, bottom = -1;

        for (int x = from; x < to; x++)
        for (int y = 0; y < picture.Height; y++)
        {
            if (IsTheBackdrop(picture.GetPixel(x, y)))
                continue;

            left = Math.Min(left, x);
            right = Math.Max(right, x);
            top = Math.Min(top, y);
            bottom = Math.Max(bottom, y);
        }

        Assert.IsTrue(right >= 0, $"nothing was rendered between columns {from} and {to}");

        return ((left - picture.Width / 2.0) * size, (right + 1 - picture.Width / 2.0) * size,
            (picture.Height / 2.0 - bottom - 1) * size, (picture.Height / 2.0 - top) * size);
    }

    /// <summary>
    /// Stands things from the eagle library in a row along X, 40 meters apart, the first at the origin, and reports how
    /// far each reaches along X and up, in meters, seen square on from their port sides `size` meters to a pixel, over
    /// a band from a meter under the ground to seven over it.
    /// </summary>
    private (double From, double To, double Bottom, double Top)[] EagleLineUp(string[] things, double size)
    {
        const double Apart = 40;
        int across = (int) Math.Round(Apart / size);
        double middle = (things.Length - 1) * Apart / 2;
        Canvas picture = EagleView(
            things.Select((thing, k) => $"group {{ object {thing}  translate X {k * Apart} }}"),
            (middle, 3, 0), (0, 0, 1), "[0, 1, 0]", size, things.Length * across, (int) Math.Round(8 / size),
            "[0, -1, -1]");

        return things
            .Select((_, k) =>
            {
                // Seen from port, +X runs to the picture's left, so the first thing stands at its right.
                int from = (things.Length - 1 - k) * across;
                (double left, double right, double bottom, double top) = ReachIn(picture, from, from + across, size);

                return (middle - right, middle - left, 3 + bottom, 3 + top);
            })
            .ToArray();
    }

    [TestMethod]
    public void TestAnEagleIsAsBigAsItIsAskedForAndStandsOnItsPads()
    {
        // Mandel's particulars make the craft 23.16 m from its engine bells' mouths to its nose and 4.26 high from its
        // pads' soles to the top of its spine, and the library grows it to a hundred feet unless asked otherwise.
        // Across, it reaches 4.725 either side of its middle at the drawings' size, to the lamps on its leg pods'
        // thrusters.  Seen square on from their port sides, four centimeters to a pixel, each Eagle here has to be as
        // long and as high as that says, its middle over its own place and its soles on the ground -- the third turned
        // a quarter, so that its width shows.  An Eagle grown wrong, drawn off its middle or standing in the ground fails.
        UseEagle();

        const double Grown = 30.48 / 23.16;
        string[] eagles = ["Eagle()", "Eagle(23.16)", "Eagle() { rotate Y 90 }"];
        (double Long, double High)[] expected = [(30.48, 4.26 * Grown), (23.16, 4.26), (2 * 4.725 * Grown, 4.26 * Grown)];
        (double From, double To, double Bottom, double Top)[] reached = EagleLineUp(eagles, 0.04);

        for (int k = 0; k < eagles.Length; k++)
        {
            (double from, double to, double bottom, double top) = reached[k];
            double middle = (from + to) / 2 - k * 40;

            Assert.AreEqual(expected[k].Long, to - from, 0.06, $"{eagles[k]} measured {to - from:F3} along X");
            Assert.AreEqual(expected[k].High, top - bottom, 0.06, $"{eagles[k]} measured {top - bottom:F3} high");
            Assert.AreEqual(0, middle, 0.06, $"{eagles[k]}'s middle stands {middle:F3} off its place along X");
            Assert.AreEqual(0, bottom, 0.06, $"{eagles[k]} stands at {bottom:F3}, not on the ground");
        }
    }

    [TestMethod]
    public void TestAnEaglesLegsRunOutAsFarAsTheyAreToldAndStowIntoTheirPods()
    {
        // Hanging free, its legs' shock struts run out EagleLegTravel, 0.15 at the drawings' size, and its pads' soles
        // hang that much under the ground it would stand on, grown with it; stowed, each pad fills the cutout in its
        // pod's underside, so that nothing stands below the leg pods' undersides, 0.99 up at the drawings' size.  The
        // Eagles here carry no pod, since the passenger module hangs lower than the leg pods.  Two centimeters to a pixel.
        UseEagle();

        const double Grown = 30.48 / 23.16;
        string[] eagles = ["Eagle(30.48, 'none', 1)", "Eagle(30.48, 'none', 0, 1)"];
        double[] lowest = [-0.15 * Grown, 0.99 * Grown];
        (double From, double To, double Bottom, double Top)[] reached = EagleLineUp(eagles, 0.02);

        for (int k = 0; k < eagles.Length; k++)
        {
            Assert.AreEqual(lowest[k], reached[k].Bottom, 0.03,
                $"{eagles[k]}'s lowest point stands at {reached[k].Bottom:F3}, where it should be {lowest[k]:F3}");
        }
    }

    [TestMethod]
    public void TestEveryPodIsItsOwnAndOneNotKnownIsNone()
    {
        // The pods an Eagle may carry, side by side and seen from their port sides: each has to look unlike every other
        // -- a pod that stopped reaching its geometry, or two names that came to the same pod, fails -- and a name the
        // library does not know has to carry nothing at all, exactly as 'none' does.  They are asked of `EaglePod`, which
        // `Eagle` hands its second argument to, at the drawings' size: building a whole Eagle round each, its command
        // module's grooves and all, would take twenty seconds to say the same thing.
        UseEagle();

        const double Size = 0.05;
        const double Apart = 12;
        string[] pods = ["transporter", "rescue", "laboratory", "freighter", "none", "shuttle"];
        int across = (int) Math.Round(Apart / Size);
        Canvas picture = EagleView(
            pods.Select((pod, k) => $"group {{ object EaglePod('{pod}')  translate X {k * Apart} }}"),
            ((pods.Length - 1) * Apart / 2, 2.5, 0), (0, 0, 1), "[0, 1, 0]", Size, pods.Length * across,
            (int) Math.Round(5 / Size), "[0, -1, -1]");

        // How many pixels differ between the places of two pods.  Neither the light nor the camera has any part along X,
        // so the same thing stood in two places looks the same in both.
        int Differing(int one, int other)
        {
            int first = (pods.Length - 1 - one) * across;
            int second = (pods.Length - 1 - other) * across;
            int count = 0;

            for (int x = 0; x < across; x++)
            for (int y = 0; y < picture.Height; y++)
            {
                Color a = picture.GetPixel(first + x, y);
                Color b = picture.GetPixel(second + x, y);

                if (Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) > 0.05)
                    count++;
            }

            return count;
        }

        for (int one = 0; one < 5; one++)
        for (int other = one + 1; other < 5; other++)
        {
            Assert.IsTrue(Differing(one, other) > 100,
                $"the '{pods[one]}' pod looks just like the '{pods[other]}' pod");
        }

        Assert.AreEqual(0, Differing(4, 5), "a pod named 'shuttle', which the library does not know, should be none at all");
    }

    [TestMethod]
    public void TestTheBoardingTubeRunsOutToAnEaglesSideAndNoFurther()
    {
        // An Eagle of the usual length docked as the documentation says -- nose west on the deck, 4.6 up, 0.1875 west of
        // the pad's middle -- has to have its door square with the boarding tube, and the tube's cab, run all the way
        // out, has to stand against its side without passing into it: its face just clear of the bullnose along the eave
        // of the pod's window panel, the furthest out the Eagle's side reaches within the cab's height (3.07 from the
        // middle, the upright wall below it 2.99).  Each is cut by a slab and seen square on to the cut, the cab and the
        // Eagle apart: cut together, a CSG would count where they overlapped as outside both.
        UseEagle();

        const string Docked = "object Eagle() { rotate Y 180  translate [-0.1875, 4.6, 0] }";

        // A thing cut across the cab's door frame, x 1.0 to 1.1, clear of the recess in its middle, and seen end on
        // from the west, four millimeters to a pixel, over the cab's height and from `near` to `far` toward the tube:
        // how near and how far it reaches.
        (double Nearest, double Furthest) AcrossTheDoorFrame(string thing, double near, double far)
        {
            const double Size = 0.004;
            double middle = (near + far) / 2;
            Canvas picture = EagleView(
                [$"intersection {{ {thing}  cube {{ scale [0.05, 20, 20]  translate X 1.05 }} }}"],
                (0, 7.6, middle), (-1, 0, 0), "[0, 1, 0]", Size, (int) Math.Round((far - near) / Size),
                (int) Math.Round(3.4 / Size), "[1, -1, 0]");
            (double left, double right, _, _) = ReachIn(picture, 0, picture.Width, Size);

            // Seen from the west, north -- +Z, toward the tube -- runs to the picture's left.
            return (middle - right, middle - left);
        }

        double side = AcrossTheDoorFrame(Docked, 2.6, 3.4).Furthest;
        double cab = AcrossTheDoorFrame("object EagleLaunchPad(1)", 2.6, 9.4).Nearest;
        double drawnBack = AcrossTheDoorFrame("object EagleLaunchPad(0)", 2.6, 9.4).Nearest;

        Assert.AreEqual(3.072, side, 0.008, $"the docked Eagle's side reaches {side:F3} toward the tube");
        Assert.IsTrue(cab > side && cab - side < 0.02,
            $"run out, the cab's face stands at {cab:F3}, where the Eagle's side reaches {side:F3}");
        Assert.AreEqual(5.92, drawnBack - cab, 0.01, $"drawn back, the cab stands only {drawnBack - cab:F3} further off");

        // Cut level through the pod's side at the door's height and seen from above, along one line 2.925 from the
        // middle -- inside the upright wall, 2.99, and the ribbed panels' recesses either side of the door, 2.95, but
        // outside the door's, 2.89 -- the door is the gap in the cut, and its middle has to be the tube's, x = 0.
        const double Across = 0.004;
        Canvas line = EagleView(
            [$"intersection {{ {Docked}  cube {{ scale [20, 0.05, 20]  translate Y 7.4 }} }}"],
            (0, 7.4, 2.925), (0, 1, 0), "[0, 0, 1]", Across, 1000, 1, "[0, -1, 0]");
        int[] open = Enumerable.Range(0, line.Width).Where(x => IsTheBackdrop(line.GetPixel(x, 0))).ToArray();

        Assert.IsNotEmpty(open, "no door was found in the docked Eagle's side");

        double door = ((open.Min() + open.Max() + 1) / 2.0 - line.Width / 2.0) * Across;

        Assert.AreEqual(0, door, 0.01, $"the docked Eagle's door stands {door:F3} off the tube's line");
    }

    /// <summary>
    /// Copies the Star Wars library beside the scenes this class writes.
    /// </summary>
    private void UseDroids()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "star-wars.igl"),
            Path.Combine(_directory, "star-wars.igl"), true);
    }

    /// <summary>
    /// The columns of a picture `wide` across, `size` to a pixel, that show the span `from` to `to` of whatever runs
    /// to the picture's LEFT, measured from its middle.
    /// </summary>
    private static (int From, int To) ColumnsOf(int wide, double size, double from, double to) =>
        ((int) Math.Round(wide / 2.0 - to / size), (int) Math.Round(wide / 2.0 - from / size));

    [TestMethod]
    public void TestAnR2FootsSideIsSunkWithinItsRimButForItsBandAndPads()
    {
        // A foot's outer side, cut level 2.5 up -- through the rim, the sunken face, a pad either end and the wheel's
        // housing with its block -- and seen from above, +X up the picture, so its back, +Z, runs to the left.  The
        // side leans in by 1.5 over 4.9, so the cut's foot, 2.49 up, is where it reaches furthest: 3.6 less 1.69 x
        // 1.5 / 4.9; sunk 0.08 square to the side, it stands 0.08 / cos 17.02 less.
        UseDroids();

        const double Size = 0.005;
        const double Face = 3.6 - 1.69 * 1.5 / 4.9;
        const double Sunk = Face - 0.08 / 0.95620;
        Canvas cut = OrthographicView("import 'star-wars' { R2Foot }",
            ["intersection { object R2Foot()  cube { scale [8, 0.01, 8]  translate Y 2.5 } }"],
            (3, 2.5, 0), (0, 1, 0), "[1, 0, 0]", Size, 2700, 300, "[0, -1, 0]");

        // Column by column, so that a part present over only some of its span is caught: the nearest and furthest
        // any column of the span reaches.
        (double Least, double Most) OutAt(double from, double to)
        {
            (int first, int last) = ColumnsOf(cut.Width, Size, from, to);
            double[] reach = Enumerable.Range(first, last - first)
                .Select(column => 3 + ReachIn(cut, column, column + 1, Size).Top)
                .ToArray();

            return (reach.Min(), reach.Max());
        }

        (string Part, double From, double To, double Out)[] parts =
        [
            ("rim", 5.12, 5.2, Face), ("sunken face by the rim", 4.93, 5.03, Sunk), ("pad", 3.7, 4.75, Face),
            ("sunken face by the housing", 3.2, 3.45, Sunk), ("housing", 1.5, 2.9, 3.294), ("block", 0.1, 1.1, 3.354)
        ];

        foreach ((string part, double from, double to, double expected) in parts)
        foreach (int end in new[] { 1, -1 })
        {
            (double least, double most) = end == 1 ? OutAt(from, to) : OutAt(-to, -from);
            string where = $"the {part} {(end == 1 ? "behind" : "before")} the middle";

            Assert.AreEqual(expected, least, 0.012, $"{where} reaches only {least:F3} out in places, not {expected:F3}");
            Assert.AreEqual(expected, most, 0.012, $"{where} reaches {most:F3} out in places, not {expected:F3}");
        }

        // Cut again 5.18 up, through the band across the top: it stands at the face, with the face sunk between its
        // ends and the rim.
        const double High = 3.6 - 4.37 * 1.5 / 4.9;
        Canvas top = OrthographicView("import 'star-wars' { R2Foot }",
            ["intersection { object R2Foot()  cube { scale [8, 0.01, 8]  translate Y 5.18 } }"],
            (2.2, 5.18, 0), (0, 1, 0), "[1, 0, 0]", Size, 2700, 300, "[0, -1, 0]");

        foreach ((string part, double from, double to, double expected) in new[]
                 {
                     ("band", -3.1, 3.1, High), ("sunken face past the band's back", 3.3, 3.5, High - 0.08 / 0.95620),
                     ("sunken face past the band's front", -3.5, -3.3, High - 0.08 / 0.95620), ("rim", 3.6, 3.75, High)
                 })
        {
            (int first, int last) = ColumnsOf(top.Width, Size, from, to);

            for (int column = first; column < last; column++)
            {
                double reach = 2.2 + ReachIn(top, column, column + 1, Size).Top;

                Assert.AreEqual(expected, reach, 0.012, $"the {part} reaches {reach:F3} out in places, not {expected:F3}");
            }
        }

        // Cut upright down its middle and seen from in front, +X up the picture, so up runs to the left: the block's
        // face 3.354 out but in its two slots, sunk 0.04 at 4.52 and 4.02 up.
        Canvas upright = OrthographicView("import 'star-wars' { R2Foot }",
            ["intersection { object R2Foot()  cube { scale [8, 8, 0.01] } }"],
            (3.2, 4, 0), (0, 0, -1), "[1, 0, 0]", Size, 740, 120, "[0, 0, 1]");

        void AssertFaceAt(double from, double to, double expected, string what)
        {
            (int first, int last) = ColumnsOf(upright.Width, Size, from - 4, to - 4);

            for (int column = first; column < last; column++)
            {
                double reach = 3.2 + ReachIn(upright, column, column + 1, Size).Top;

                Assert.AreEqual(expected, reach, 0.012, $"{what}: {reach:F3} out in places");
            }
        }

        AssertFaceAt(4.49, 4.55, 3.314, "the upper slot is not sunk 0.04 into the block");
        AssertFaceAt(3.99, 4.05, 3.314, "the lower slot is not sunk 0.04 into the block");
        AssertFaceAt(4.2, 4.35, 3.354, "the block between the slots does not stand 0.06 out");
        AssertFaceAt(2.5, 3.8, 3.354, "the block under the slots does not stand 0.06 out");
    }

    [TestMethod]
    public void TestAnR2FootHasAPlateUnderItsSlotAtEitherEnd()
    {
        // A foot cut upright down its middle and seen from its outer side, +Z up the picture: below its slot, from 2
        // up to 2.8, its back has to reach as far as its front, each sloping end with a plate 0.16 thick lying on it.
        UseDroids();

        const double Size = 0.01;
        Canvas cut = OrthographicView("import 'star-wars' { R2Foot }",
            ["intersection { object R2Foot()  cube { scale [0.01, 8, 8] } }"],
            (0, 2.4, 0), (1, 0, 0), "[0, 0, 1]", Size, 200, 1400, "[-1, 0, 0]");
        (int first, int last) = ColumnsOf(cut.Width, Size, 2 - 2.4, 2.8 - 2.4);
        (_, _, double front, double back) = ReachIn(cut, first, last, Size);
        double bare = 6.3 - 1.2 * 2.8 / 4.9;

        Assert.AreEqual(-front, back, 0.02, $"the foot's back reaches {back:F3}, where its front reaches {-front:F3}");
        Assert.AreEqual(bare + 0.16 / Math.Cos(29.74 * Math.PI / 180), back, 0.02,
            $"the plate on the foot's back stands out to {back:F3}");
    }

    /// <summary>
    /// Grows one climber in one season up a stretch of wall, and hands back the picture of it.
    /// </summary>
    private Canvas Climbed(string plant, string season)
    {
        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene, $$"""
            import 'climbers' { {{plant}} }
            context { angles are degrees  no gamma }
            camera { location [0.3, 0.7, -2.2]  look at [0, 0.6, 0]  field of view 46 }
            point light { location [-4, 6, -5] }
            background [0.5, 0.6, 0.8]
            cube { material { pigment [0.6, 0.58, 0.55] }  scale [1, 0.8, 0.1]  translate [0, 0.8, 0.1]  named 'wall' }
            object {{plant}}('wall', 0.9, '{{season}}', 2) { translate [0, 0.03, -0.03] }
            """);

        Assert.IsNull(Render(scene, 90, 70), $"{plant} should grow in {season}");

        return new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
    }

    /// <summary>
    /// Every climber grows in every season, and each season looks like itself: ivy is evergreen, the same in summer
    /// and autumn, with some leaves bronzed in winter and fresh in spring; a creeper is green, then crimson, then
    /// bare, then bronzed, and the fall is the autumn.
    /// </summary>
    [TestMethod]
    public void TestEveryClimberGrowsInEverySeasonAsItself()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "climbers.igl"),
            Path.Combine(_directory, "climbers.igl"), true);

        Canvas ivy = Climbed("Ivy", "summer");

        Assert.IsFalse(Differs(ivy, Climbed("Ivy", "autumn")), "ivy is evergreen, the same in autumn as in summer");
        Assert.IsTrue(Differs(ivy, Climbed("Ivy", "winter")), "ivy should bronze in places in winter");
        Assert.IsTrue(Differs(ivy, Climbed("Ivy", "spring")), "ivy should have fresh leaves in spring");

        string[] seasons = ["summer", "autumn", "winter", "spring"];
        Canvas[] creeper = seasons.Select(season => Climbed("Creeper", season)).ToArray();

        for (int one = 0; one < seasons.Length; one++)
        {
            for (int other = one + 1; other < seasons.Length; other++)
            {
                Assert.IsTrue(Differs(creeper[one], creeper[other]),
                    $"a creeper in {seasons[other]} looks exactly like one in {seasons[one]}");
            }
        }

        Assert.IsFalse(Differs(creeper[1], Climbed("Creeper", "fall")),
            "a creeper in the fall should be the same as one in the autumn");
    }

    /// <summary>
    /// Copies the Hogwarts library beside the scenes this class writes.
    /// </summary>
    private void UseHogwarts()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "hogwarts.igl"),
            Path.Combine(_directory, "hogwarts.igl"), true);
    }

    [TestMethod]
    public void TestHogwartsStandsOnItsCragOverTheLake()
    {
        // How high the grounds stand at five places, each shown as a ball stood there and seen from the front, a
        // quarter of a meter to a pixel: the courtyards fifty meters up under the Great Hall and the Astronomy Tower,
        // the lake's bed under its water in front, the knoll the covered bridge lands on near its deck, two over the
        // courtyards, and the ravine it crosses well below that.
        UseHogwarts();

        (string Name, double X, double Z, double Low, double High)[] places =
        [
            ("the Great Hall's floor", -95, 28, 49.9, 50.1),
            ("the Astronomy Tower's foot", 66, 84, 49.9, 50.1),
            ("the lake in front of the crag", 0, -300, -13, -1),
            ("where the bridge lands", -276, 152, 46, 56),
            ("the ravine under the bridge", -205, 152, -10, 25)
        ];
        const double Size = 0.25;
        IEnumerable<string> balls = places.Select((place, k) =>
            $"sphere {{ scale 1  translate [{k * 10}, HogwartsLand({place.X}, {place.Z}), 0]  material {{ pigment Red }} }}");
        Canvas front = OrthographicView("import 'hogwarts' { HogwartsLand }", balls, (20, 20, 0), (0, 0, -1),
            "[0, 1, 0]", Size, 200, 480, "[0, 0, 1]");

        for (int k = 0; k < places.Length; k++)
        {
            int column = (int) Math.Round(100 + (k * 10 - 20) / Size);
            List<int> rows = Enumerable.Range(0, front.Height)
                .Where(row => !IsTheBackdrop(front.GetPixel(column, row)))
                .ToList();

            Assert.IsNotEmpty(rows, $"no ball was found standing at {places[k].Name}");

            double height = 20 + (front.Height / 2.0 - (rows.Min() + rows.Max() + 1) / 2.0) * Size;

            Assert.IsTrue(height >= places[k].Low && height <= places[k].High,
                $"{places[k].Name} stands {height:F2} up, not within {places[k].Low} to {places[k].High}");
        }
    }

    [TestMethod]
    public void TestHogwartsWindowsAreDarkByDayAndLitAtDusk()
    {
        // The castle from across the lake with nothing to light it, so all that can show is its windows' own light: none
        // with `lit` nought, and a warm light in most of them with it one.
        UseHogwarts();

        double[] Seen(string share)
        {
            string scene = Path.Combine(_directory, "scene.igl");

            File.WriteAllText(scene, $$"""
                import 'hogwarts' { Hogwarts }
                context { angles are degrees  no gamma  scale ambient by 0 }
                camera { location [-100, 4, -470]  look at [15, 78, 80]  field of view 44 }
                background Black
                object Hogwarts({{share}})
                """);

            Assert.IsNull(Render(scene, 160, 90), "the castle should build");

            Canvas picture = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
            double red = 0, blue = 0, bright = 0;

            for (int x = 0; x < picture.Width; x++)
            for (int y = 0; y < picture.Height; y++)
            {
                Color pixel = picture.GetPixel(x, y);

                red += pixel.Red;
                blue += pixel.Blue;
                bright += pixel.Red > 0.2 ? 1 : 0;
            }

            return [red, blue, bright];
        }

        double[] day = Seen("0");
        double[] dusk = Seen("1");

        Assert.AreEqual(0, day[0], 1e-9, "by day, with nothing to light it, the castle should show nothing");
        Assert.IsTrue(dusk[2] > 60, $"at dusk only {dusk[2]} pixels showed a lit window");
        Assert.IsTrue(dusk[0] > 1.6 * dusk[1], $"the windows' light should be warm: red {dusk[0]:F1}, blue {dusk[1]:F1}");
    }

    [TestMethod]
    public void TestTheGreatHallIsOneRoomAndLitAsOne()
    {
        // The Great Hall's lake side from the front, a quarter of a meter to a pixel, its end turrets left out: with a
        // third of the castle's windows lit, the hall's are lit exactly as they are with every window lit, since they are
        // all one room's.  Until 2026-11-05 each was drawn for alone, and the hall at dusk was lit in patches.
        UseHogwarts();

        Canvas Hall(string lit) => OrthographicView("import 'hogwarts' { HogwartsGreatHall }",
            [$"object HogwartsGreatHall({lit})"], (0, 14, 0), (0, 0, -1), "[0, 1, 0]", 0.25, 320, 160, "[0, -0.5, 1]");

        Canvas third = Hall("0.3"), every = Hall("1"), none = Hall("0");
        int differing = 0, glowing = 0;

        for (int x = 44; x < 300; x++)
        for (int y = 0; y < third.Height; y++)
        {
            Color a = third.GetPixel(x, y), b = every.GetPixel(x, y), dark = none.GetPixel(x, y);

            differing += Math.Abs(a.Red - b.Red) + Math.Abs(a.Green - b.Green) + Math.Abs(a.Blue - b.Blue) > 1e-6 ? 1 : 0;
            glowing += b.Red > dark.Red + 0.3 ? 1 : 0;
        }

        Assert.IsTrue(glowing > 300, $"only {glowing} pixels of the hall's windows were lit");
        Assert.AreEqual(0, differing, "a third of the castle lit should light the hall as all of it lit does");
    }

    /// <summary>
    /// Where a place `across` meters along the Quidditch pitch's length and `along` meters across it stands in the
    /// grounds, as `Hogwarts` stands the pitch: at [500, 230], turned -130 degrees about Y.
    /// </summary>
    private static (double X, double Z) OnThePitch(double across, double along)
    {
        double turn = -130 * Math.PI / 180;

        return (500 + across * Math.Cos(turn) + along * Math.Sin(turn), 230 - across * Math.Sin(turn) + along * Math.Cos(turn));
    }

    [TestMethod]
    public void TestTheQuidditchPitchStandsOnGroundCutLevelAndNoWhereElse()
    {
        // How far the grounds stand from where they should, a million times over, each shown as a ball stood at that
        // height and seen from the front a quarter of a meter to a pixel: on the pitch, at a hoop's foot, behind the
        // stands and at the edge of the cut, exactly the level it is cut to; past the twenty-two meters it eases back
        // over, exactly the ground as it lay, so nothing else in the grounds moves by so much as a millionth.
        UseHogwarts();

        (string Name, double Across, double Along, bool Cut)[] places =
        [
            ("the middle of the pitch", 0, 0, true),
            ("a hoop's foot", 70, 0, true),
            ("behind the stands at an end", 91, 0, true),
            ("behind the stands at a side", 0, -43, true),
            ("the end of the cut", 97, 0, true),
            ("past the cut beyond an end", 122, 0, false),
            ("past the cut beyond a side", 0, -75, false),
            ("past the cut toward the bay", 0, 75, false)
        ];
        const double Size = 0.25;
        IEnumerable<string> balls = places.Select((place, k) =>
        {
            (double x, double z) = OnThePitch(place.Across, place.Along);
            string should = place.Cut ? "39.5" : $"max(HogCrag({x}, {z}), HogHills({x}, {z}) + HogMountains({x}, {z}))";

            return $"sphere {{ scale 1  translate [{k * 10}, 1000000 * (HogwartsLand({x}, {z}) - {should}), 0]  material {{ pigment Red }} }}";
        });
        Canvas front = OrthographicView("import 'hogwarts' { HogwartsLand, HogCrag, HogHills, HogMountains }", balls,
            (35, 0, 0), (0, 0, -1), "[0, 1, 0]", Size, 400, 120, "[0, 0, 1]");

        for (int k = 0; k < places.Length; k++)
        {
            int column = (int) Math.Round(200 + (k * 10 - 35) / Size);
            List<int> rows = Enumerable.Range(0, front.Height)
                .Where(row => !IsTheBackdrop(front.GetPixel(column, row)))
                .ToList();

            Assert.IsNotEmpty(rows, $"the ground at {places[k].Name} is more than 15 micrometers from where it should be");

            double height = (front.Height / 2.0 - (rows.Min() + rows.Max() + 1) / 2.0) * Size;

            Assert.AreEqual(0, height, Size, $"the ground at {places[k].Name} is {height / 1e6:E1} meters from where it should be");
        }
    }

    [TestMethod]
    public void TestTheQuidditchStandsAreFull()
    {
        // A stretch of the stands along one long side of the pitch, from straight above, five centimeters to a pixel,
        // past the staff's tower in its middle: the people in them, dropped onto the benches, show the blue of the
        // Ravenclaws' scarves among them -- about two hundred pixels of it, the tower's shadow over some.  Nothing else
        // in the pitch is blue, so with nobody sitting there there would be none.
        UseHogwarts();

        Canvas above = OrthographicView("import 'hogwarts' { HogwartsQuidditchPitch }", ["object HogwartsQuidditchPitch()"],
            (11.5, 0, 40.2), (0, 1, 0), "[0, 0, 1]", 0.05, 340, 104, "[0.2, -1, 0.3]");
        int blue = 0, seen = 0;

        for (int x = 0; x < above.Width; x++)
        for (int y = 0; y < above.Height; y++)
        {
            Color pixel = above.GetPixel(x, y);

            seen += IsTheBackdrop(pixel) ? 0 : 1;
            blue += pixel.Blue > 1.8 * pixel.Red && pixel.Blue > 1.8 * pixel.Green && pixel.Blue > 0.05 ? 1 : 0;
        }

        Assert.IsTrue(seen > 0.95 * above.Width * above.Height, $"the stands should fill the view: {seen} pixels did");
        Assert.IsTrue(blue > 100, $"only {blue} pixels showed a Ravenclaw's scarf in the stands");
    }

    [TestMethod]
    public void TestAQuidditchPlayerSitsTheirBroomInTheirHousesRobes()
    {
        // Two players from the side, a centimeter to a pixel, their brooms along X: each stretches from the bristles a
        // meter and a quarter behind where they sit to the handle's end a meter in front, with their head well above
        // the handle; and a Gryffindor's robes are scarlet where a Slytherin's show none.
        UseHogwarts();

        (double Left, double Right, double Top, int Scarlet) Seen(int house)
        {
            Canvas side = OrthographicView("import 'hogwarts' { HogwartsQuidditchPlayer }",
                [$"object HogwartsQuidditchPlayer({house}, 1)"], (0, 0.1, 0), (0, 0, -1), "[0, 1, 0]", 0.01, 300, 200,
                "[0.3, -0.5, 1]");
            int left = int.MaxValue, right = -1, top = int.MaxValue, scarlet = 0;

            for (int x = 0; x < side.Width; x++)
            for (int y = 0; y < side.Height; y++)
            {
                Color pixel = side.GetPixel(x, y);

                if (IsTheBackdrop(pixel))
                    continue;

                left = Math.Min(left, x);
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                scarlet += pixel.Red > 2.5 * pixel.Green && pixel.Red > 2.5 * pixel.Blue && pixel.Red > 0.05 ? 1 : 0;
            }

            return ((left - 150) * 0.01, (right + 1 - 150) * 0.01, 0.1 + (100 - top) * 0.01, scarlet);
        }

        (double Left, double Right, double Top, int Scarlet) gryffindor = Seen(1), slytherin = Seen(2);

        Assert.AreEqual(-1.2, gryffindor.Left, 0.1, "the bristles should reach a meter and a fifth behind the seat");
        Assert.AreEqual(1.05, gryffindor.Right, 0.05, "the handle should reach a meter in front of the seat");
        Assert.IsTrue(gryffindor.Top > 0.5 && gryffindor.Top < 0.95, $"the rider's head stood {gryffindor.Top:F2} over the handle");
        Assert.IsTrue(gryffindor.Scarlet > 500, $"only {gryffindor.Scarlet} pixels of a Gryffindor's robes were scarlet");
        Assert.AreEqual(0, slytherin.Scarlet, "a Slytherin should wear no scarlet");
    }

    /// <summary>
    /// Copies the Ringworld library beside the scenes this class writes.
    /// </summary>
    private void UseRingworld()
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "ringworld.igl"),
            Path.Combine(_directory, "ringworld.igl"), true);
    }

    /// <summary>
    /// The light seen along one look from two meters over the Ringworld's floor, `up` degrees up toward spinward, at
    /// what `body` builds, as it stands (no curve) to sixteen bits, with the camera's exposure raised `exposure` stops.
    /// </summary>
    private Color SeenOnTheRing(string import, string body, double up, double exposure = 0)
    {
        string scene = Path.Combine(_directory, "scene.igl");
        string output = Path.Combine(_directory, "ring.png");

        File.WriteAllText(scene, $$"""
            import 'ringworld' { {{import}} }
            context { angles are degrees  no gamma }
            camera {
                location [0, 2, 0]
                look at [0, 2 + 1000 * sin({{up}}°), 1000 * cos({{up}}°)]
                up [1, 0, 0]
                field of view 0.01
                exposure {{exposure}}
            }
            background Black
            {{body}}
            """);

        StringWriter captured = new ();
        TextWriter was = Console.Out;

        Console.SetOut(captured);

        try
        {
            ImageRenderer renderer = new LanguageParser(scene).Parse();

            Assert.IsNotNull(renderer, captured.ToString());

            renderer.Render(new RenderOptions { OutputFileName = output, Width = 1, Height = 1, BitsPerChannel = 16 });
        }
        finally
        {
            Console.SetOut(was);
        }

        Assert.DoesNotContain("Error", captured.ToString(), captured.ToString());

        return new ImageFile(output).Load()[0].GetPixel(0, 0);
    }

    [TestMethod]
    public void TestTheRingworldsNightsLieUnderItsShadowSquares()
    {
        // Looks up the Arch at four heights, at the floor alone, at three times of day: when that place is at noon,
        // at midnight, and at the edge of a square's shadow, where the star's disc is half hidden.  A place `e` up the
        // Arch is `2e` round the Ring, and a square's spacing is eighteen degrees, so its time of day is the origin's
        // plus 2e / 18; the shadow's edge lies under the square's end, 4.18 of the 13.84 million kilometers from one
        // square to the next being square, so a half of 0.151 either side of its middle.
        UseRingworld();

        const string floor = "group { object RingFloor(DAY, 0)  translate [0, -RingFloorDrop, 0] }";
        const double edge = 0.5 - 4.18 / (2 * 13.84);

        foreach (double up in new[] { 5.0, 12, 20, 30 })
        {
            double there = 2 * up / 18;

            double Seen(double share) =>
                SeenOnTheRing("RingFloor, RingFloorDrop", floor.Replace("DAY", $"{(share - there + 10) % 1:R}"), up)
                    .Green;

            double noon = Seen(0), midnight = Seen(0.5), dusk = Seen(edge);

            Assert.IsTrue(noon > 0.01, $"{up} degrees up the Arch at noon showed {noon}");
            Assert.IsTrue(midnight < 0.01 * noon, $"{up} degrees up the Arch at midnight showed {midnight} of {noon}");
            Assert.AreEqual(0.5, dusk / noon, 0.08, $"{up} degrees up the Arch at the shadow's edge");
        }
    }

    [TestMethod]
    public void TestAShadowSquareHidesTheStarAtMidnight()
    {
        // Straight up from the origin: the star at noon, and at midnight the square between, which is black.
        UseRingworld();

        double noon = SeenOnTheRing("Ringworld", "object Ringworld(0, 0)", 89.99).Green;
        double midnight = SeenOnTheRing("Ringworld", "object Ringworld(0, 0.5)", 89.99).Green;

        Assert.IsTrue(noon > 0.99, $"the star at noon showed only {noon}");
        Assert.IsTrue(midnight < 0.01, $"the square at midnight let {midnight} through");
    }

    [TestMethod]
    public void TestTheArchLightsTheNightAboutAThousandthOfTheDay()
    {
        // A white level floor at midnight, lit by the Arch alone and seen straight down with the exposure raised eight
        // stops: the light on it is the Arch's strips' light, each W / 2R wide over its distance and lighting a level
        // place by the sine of its height, over the pi such light comes to from a whole sky.  Green, that is
        // 0.34 x 0.005247 x the seven tenths of it by day, less what the air takes: 0.00097, and about a thousandth of
        // the star's.  It was once without the pi, and three times that.
        UseRingworld();

        double green = SeenOnTheRing("RingArchLights", """
            object RingArchLights(0.5)
            plane { material { pigment White  ambient 0  diffuse 1  specular 0 }  translate Y -1 }
            """, -89.99, 8).Green / 256;

        Assert.AreEqual(0.00097, green, 0.00005, "what the Arch lit a white floor to at midnight");
    }

    [TestMethod]
    public void TestEveryPieceOfTheRingworldBuilds()
    {
        // The documented examples, all at once: the whole Ring, its night lights, a row of spill mountains and
        // Fist-of-God, which only a scene that makes them can find out about.
        UseRingworld();

        Color seen = SeenOnTheRing("Ringworld, RingArchLights, SpillMountains, FistOfGod", """
            object Ringworld(0, 0.5)
            object RingArchLights(0.5)
            object SpillMountains(0, 1, 0, 2)
            object FistOfGod() { translate [0, -250, 5000000] }
            """, 10);

        Assert.IsNotNull(seen);
    }

    /// <summary>
    /// Copies the sailing ships library beside the scenes this class writes, with the cloth library it flies its
    /// colors from.
    /// </summary>
    private void UseSailingShips()
    {
        foreach (string name in new[] { "sailing-ships.igl", "cloth.igl" })
            File.Copy(Shipped.First(path => Path.GetFileName(path) == name), Path.Combine(_directory, name), true);
    }

    [TestMethod]
    public void TestTheEnterpriseIsAsBroadAndDrawsAsMuchAsHerBuilderMadeHer()
    {
        // Her hull alone, from straight above and from her starboard side, two and a half centimeters to a pixel: 22 ft
        // 6 in in the beam, and drawing 9 ft 6 in aft, at the heel of her sternpost.
        UseSailingShips();
        const double Size = 0.025;
        Canvas top = OrthographicView("import 'sailing-ships' { EntHull }", ["object EntHull()"], (0, 0, 0), (0, 1, 0),
            "[1, 0, 0]", Size, 320, 1200, "[0, -1, 0]");
        (double left, double right, _, _) = ReachIn(top, 0, top.Width, Size);

        Assert.AreEqual(6.858, right - left, 0.06, "her beam");

        Canvas side = OrthographicView("import 'sailing-ships' { EntHull }", ["object EntHull()"], (0, 0, 0), (0, 0, -1),
            "[0, 1, 0]", Size, 1200, 320, "[0, 0, 1]");
        (_, _, double bottom, _) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(-2.896, bottom, 0.04, "her draft aft");
    }

    [TestMethod]
    public void TestTheEnterprisesBandFollowsHerSheer()
    {
        // Her hull from her starboard side, two centimeters to a pixel.  The ochre band her ports are cut in runs along
        // her sheer, which rises four tenths of a meter from her waist to her bow: half a meter over her deck is ochre at
        // both, and the band's height at her waist is black at her bow, under the band there.  A band drawn level -- or
        // a decal in her paint blend laid in her planking's own space, which faded it to nothing -- fails one or the
        // other.
        UseSailingShips();
        const double Size = 0.02;
        Canvas side = OrthographicView("import 'sailing-ships' { EntHull }", ["object EntHull()"], (0, 1.5, 0),
            (0, 0, -1), "[0, 1, 0]", Size, 1400, 300, "[0, 0, 1]");

        Color At(double x, double y) =>
            side.GetPixel((int) Math.Floor(700 + x / Size), (int) Math.Floor(150 - (y - 1.5) / Size));

        static double Deck(double x) => 1.29 + 0.0029 * (x + 2) * (x + 2);
        static bool Ochre(Color color) => color.Red > 0.08 && color.Red > 1.6 * color.Blue;
        // Her black paint is glossy, and where she is broadest it faces the light square on: dark and colorless, then.
        static bool Black(Color color) => color.Red < 0.2 && Math.Abs(color.Red - color.Blue) < 0.03;

        Assert.IsTrue(Ochre(At(-2, Deck(-2) + 0.5)), $"her waist half a meter over her deck was {At(-2, Deck(-2) + 0.5)}");
        Assert.IsTrue(Ochre(At(10, Deck(10) + 0.5)), $"her bow half a meter over her deck was {At(10, Deck(10) + 0.5)}");
        Assert.IsTrue(Black(At(10, Deck(-2) + 0.5)), $"her bow at the height of her waist's band was {At(10, Deck(-2) + 0.5)}");
        Assert.IsTrue(Black(At(-2, Deck(-2) - 0.5)), $"her waist under her band was {At(-2, Deck(-2) - 0.5)}");
    }

    [TestMethod]
    public void TestTheEnterprisesTrimSwingsHerMainBoomToTheSideAsked()
    {
        // From straight above, five centimeters to a pixel, the four meters of water past her taffrail where her main boom
        // reaches: swung to port by a positive trim and to starboard by a negative one, nothing on the other side.
        UseSailingShips();
        const double Size = 0.05;

        (int Port, int Starboard) Swung(int trim)
        {
            Canvas top = OrthographicView("import 'sailing-ships' { SchoonerEnterprise }", [$"object SchoonerEnterprise({trim})"],
                (-15, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 360, 80, "[0, -1, 0]");
            int port = 0, starboard = 0;

            // Seen from above with her bow up, her starboard side is to the right.
            for (int x = 0; x < top.Width; x++)
            for (int y = 0; y < top.Height; y++)
            {
                if (IsTheBackdrop(top.GetPixel(x, y)))
                    continue;

                if (x < 130)
                    port++;
                else if (x >= 230)
                    starboard++;
            }

            return (port, starboard);
        }

        (int port, int starboard) = Swung(30);

        Assert.IsTrue(port > 100 && starboard == 0, $"trimmed to port, {port} pixels showed to port and {starboard} to starboard");

        (port, starboard) = Swung(-30);

        Assert.IsTrue(starboard > 100 && port == 0, $"trimmed to starboard, {port} pixels showed to port and {starboard} to starboard");
    }

    [TestMethod]
    public void TestTheTripoliHasLostHerMizzenAndKeptHerMain()
    {
        // From her starboard side, ten centimeters to a pixel: nothing stands over the stump of her mizzen, at 9 m abaft
        // her middle, from five and a half meters up; her mainmast, a single pole, reaches past twenty-four.
        UseSailingShips();
        const double Size = 0.1;
        Canvas side = OrthographicView("import 'sailing-ships' { PolaccaTripoli }", ["object PolaccaTripoli(-25)"],
            (-4, 14, 0), (0, 0, -1), "[0, 1, 0]", Size, 140, 260, "[0, 0, 1]");

        int Column(double x) => (int) Math.Floor(70 + (x + 4) / Size);
        int Row(double y) => (int) Math.Floor(130 - (y - 14) / Size);

        for (int x = Column(-9.6); x <= Column(-8.4); x++)
        for (int y = Row(26); y <= Row(5.5); y++)
            Assert.IsTrue(IsTheBackdrop(side.GetPixel(x, y)), $"something stands over her mizzen's stump at {x}, {y}");

        (_, _, _, double top) = ReachIn(side, Column(-1.6), Column(-0.2), Size);

        Assert.IsTrue(top + 14 > 24.5, $"her mainmast reaches only {top + 14:F2} m");
    }

    /// <summary>
    /// Copies the vessels library beside the scenes this class writes, with the aircraft library her air wing comes
    /// from.
    /// </summary>
    private void UseVessels()
    {
        foreach (string name in new[] { "vessels.igl", "aircraft.igl" })
            File.Copy(Shipped.First(path => Path.GetFileName(path) == name), Path.Combine(_directory, name), true);
    }

    [TestMethod]
    public void TestTheCarrierEnterpriseIsAsLongAndAsBroadAsHerFlightDeck()
    {
        // From straight above, half a meter to a pixel, her bow to the right and her port side up: 342.3 m on her
        // flight deck and 78.4 m across it, and the catwalks round its edge reaching 1.8 m further all round --
        // 345.9 m long and 82.1 m across, from the catwalk outside her island's sponson to the one by her port
        // quarter.  The sponson of three domes beside her island (X -14 to -6) stands 1.6 m further out than the
        // catwalk, so her breadth is taken fore and aft of it.
        UseVessels();
        const double Size = 0.5;
        Canvas top = OrthographicView("import 'vessels' { CarrierEnterprise }", ["object CarrierEnterprise(0)"],
            (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 760, 240, "[0, -1, 0]");
        (double aft, double ahead, _, _) = ReachIn(top, 0, top.Width, Size);
        int domesFrom = (int) (top.Width / 2.0 - 16 / Size), domesTo = (int) (top.Width / 2.0 - 4 / Size);
        (_, _, double starboardAft, double portAft) = ReachIn(top, 0, domesFrom, Size);
        (_, _, double starboardFore, double portFore) = ReachIn(top, domesTo, top.Width, Size);

        Assert.AreEqual(345.9, ahead - aft, 1.5, "her length");
        Assert.AreEqual(82.1, Math.Max(portAft, portFore) - Math.Min(starboardAft, starboardFore), 1.5,
            "her breadth");
    }

    [TestMethod]
    public void TestTheCarrierEnterprisesIslandAndMastStandToStarboard()
    {
        // From dead ahead, a quarter of a meter to a pixel: what stands highest is her mast, 57 m over the water and
        // 27.75 m to starboard of her middle -- which, seen from ahead, is to the left.
        UseVessels();
        const double Size = 0.25;
        Canvas ahead = OrthographicView("import 'vessels' { CarrierEnterprise }", ["object CarrierEnterprise(0)"],
            (0, 30, 0), (1, 0, 0), "[0, 1, 0]", Size, 400, 240, "[-1, -1, 0]");
        int high = int.MaxValue, column = -1;

        for (int y = 0; y < ahead.Height && column < 0; y++)
        for (int x = 0; x < ahead.Width; x++)
        {
            if (!IsTheBackdrop(ahead.GetPixel(x, y)))
            {
                (high, column) = (y, x);

                break;
            }
        }

        double up = 30 + (ahead.Height / 2.0 - high) * Size;
        double across = (column + 0.5 - ahead.Width / 2.0) * Size;

        Assert.AreEqual(57, up, 0.5, "her masthead");
        Assert.AreEqual(-27.75, across, 0.5, "her mast across her");
    }

    [TestMethod]
    public void TestCarrierAircraftParkNarrowerThanTheyFly()
    {
        // From straight above, five centimeters to a pixel, across each: a Hornet 8.38 m with her outer wings folded
        // and wider than 11.5 m with them spread; a Tomcat 19.55 m with her wings at 20 degrees and no wider than her
        // tailplanes' 10.15 m, give or take her swept wingtips, overswept to park.
        UseVessels();
        const double Size = 0.05;

        double Across(string aircraft)
        {
            Canvas top = OrthographicView("import 'aircraft' { Hornet, Tomcat }", [$"object {aircraft}"],
                (0, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 440, 440, "[0, -1, 0]");
            (double left, double right, _, _) = ReachIn(top, 0, top.Width, Size);

            return right - left;
        }

        Assert.AreEqual(8.38, Across("Hornet(1)"), 0.4, "a Hornet folded");
        Assert.IsTrue(Across("Hornet(0)") > 11.5, "a Hornet spread is no wider than she folds");
        Assert.AreEqual(19.55, Across("Tomcat(20)"), 0.5, "a Tomcat spread");
        Assert.IsTrue(Across("Tomcat(75)") < 10.7, "a Tomcat overswept is wider than her tailplanes");
    }

    [TestMethod]
    public void TestTheCarrierEnterprisesWakeLiesAsternOfHerWhereverSheIsTurned()
    {
        // The sea with her wake in it, from straight above, two meters to a pixel: white astern of her, and dark ahead
        // and abeam -- and turned a quarter, astern is where the turn puts it.
        UseVessels();
        const double Size = 2;

        double Red(int turn, double x, double z)
        {
            Canvas top = OrthographicView("import 'vessels' { CarrierEnterpriseWake }",
                [$"plane {{ material CarrierEnterpriseWake(0, 0, {turn}) }}"],
                (0, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 400, 400, "[0, -1, 0]");
            double sum = 0;
            int count = 0;

            // Seen from above with X up the picture, -Z is to the right.
            for (double dx = -30; dx <= 30; dx += Size)
            for (double dz = -8; dz <= 8; dz += Size)
            {
                sum += top.GetPixel((int) Math.Floor(200 - (z + dz) / Size), (int) Math.Floor(200 - (x + dx) / Size)).Red;
                count++;
            }

            return sum * (1.0 / count);
        }

        Assert.IsTrue(Red(0, -230, 0) > 0.12, $"astern of her was {Red(0, -230, 0):F3}");
        Assert.IsTrue(Red(0, 230, 0) < 0.05, $"ahead of her was {Red(0, 230, 0):F3}");
        Assert.IsTrue(Red(0, 0, -150) < 0.05, $"abeam of her was {Red(0, 0, -150):F3}");
        Assert.IsTrue(Red(90, 0, 230) > 0.12, $"astern of her turned a quarter was {Red(90, 0, 230):F3}");
        Assert.IsTrue(Red(90, -230, 0) < 0.05, $"where astern was before she was turned was {Red(90, -230, 0):F3}");
    }

    /// <summary>
    /// Copies the spacecraft library beside the scenes this class writes.
    /// </summary>
    private void UseSpacecraft()
    {
        File.Copy(Shipped.First(path => Path.GetFileName(path) == "spacecraft.igl"),
            Path.Combine(_directory, "spacecraft.igl"), true);
    }

    [TestMethod]
    public void TestTheShuttleEnterpriseIsAsLongAndAsBroadAsTheOrbiter()
    {
        // From straight above, a tenth of a meter to a pixel, her nose to the right and her port wing up: NASA gives
        // the orbiter 37.24 m from her nose to her fin's tip and 23.79 m across her wings, and her origin is the
        // middle of her length.
        UseSpacecraft();
        const double Size = 0.1;
        Canvas top = OrthographicView("import 'spacecraft' { ShuttleEnterprise }", ["object ShuttleEnterprise()"],
            (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 400, 260, "[0, -1, 0]");
        (double aft, double nose, double starboard, double port) = ReachIn(top, 0, top.Width, Size);

        Assert.AreEqual(18.6, nose, 0.25, "her nose");
        Assert.AreEqual(37.24, nose - aft, 0.3, "her length");
        Assert.AreEqual(23.79, port - starboard, 0.25, "her span");
        Assert.AreEqual(0, port + starboard, 0.2, "her wings either side of her middle");
    }

    [TestMethod]
    public void TestTheShuttleEnterprisesTailConeLengthensHer()
    {
        // The tail cone of her first three free flights stands in place of her engines, 11.5 m aft of her base: with
        // it on, from her nose to its point is 44.1 m.
        UseSpacecraft();
        const double Size = 0.12;
        Canvas top = OrthographicView("import 'spacecraft' { ShuttleEnterprise }", ["object ShuttleEnterprise(0, 1, 0)"],
            (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 480, 240, "[0, -1, 0]");
        (double aft, double nose, _, _) = ReachIn(top, 0, top.Width, Size);

        Assert.AreEqual(-25.55, aft, 0.3, "the cone's point");
        Assert.AreEqual(44.1, nose - aft, 0.4, "her length with the cone on");
    }

    [TestMethod]
    public void TestTheShuttleEnterprisesBayDoorsOpenOutward()
    {
        // From her port side, a twentieth of a meter to a pixel, the column at her middle: shut, her doors are her
        // top, 2.96 m over her middle; open, they lie out past her sills, and nothing there stands much above the
        // hinge line 0.91 m up.
        UseSpacecraft();
        const double Size = 0.05;

        double Highest(string doors)
        {
            Canvas side = OrthographicView("import 'spacecraft' { ShuttleEnterprise }",
                [$"object ShuttleEnterprise({doors})"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 160, 160, "[0, 0, -1]");
            (_, _, _, double up) = ReachIn(side, 78, 82, Size);

            return up;
        }

        Assert.AreEqual(2.96, Highest("0"), 0.08, "her top, shut");
        Assert.IsTrue(Highest("1") < 1.3, $"her top, open, was {Highest("1"):F2}");
    }

    [TestMethod]
    public void TestTheShuttleArmIsFiftyFeetLong()
    {
        // Stowed, the arm lies aft along her port sill from its shoulder at 7.35 m forward of her middle; its end
        // effector's tip is 15.28 m from the shoulder.  Raised straight up it stands from the shoulder, 1.37 m over her
        // middle, to 16.65 m.
        UseSpacecraft();
        const double Size = 0.05;
        Canvas top = OrthographicView("import 'spacecraft' { ShuttleArm }", ["object ShuttleArm()"],
            (0, 0, 2.5), (0, 1, 0), "[0, 0, 1]", Size, 360, 60, "[0, -1, 0]");
        (double tip, _, _, _) = ReachIn(top, 0, top.Width, Size);
        Canvas side = OrthographicView("import 'spacecraft' { ShuttleArm }", ["object ShuttleArm(0, 90)"],
            (7.35, 9, 0), (0, 0, 1), "[0, 1, 0]", Size, 60, 400, "[0, 0, -1]");
        (_, _, _, double up) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(15.28, 7.353 - tip, 0.1, "stowed, from shoulder to tip");
        Assert.AreEqual(16.65, 9 + up, 0.1, "raised, the tip's height");
    }

    [TestMethod]
    public void TestTheSatelliteCradleSpansHerBay()
    {
        // From ahead: the cradle rests on her sills by trunnions reaching 2.5 m either side of her middle, over the
        // sills' 2.29 to 2.69 m, and the satellite in it, on its upper stage and spin table, stands 5.32 m over the
        // cradle's floor.
        UseSpacecraft();
        const double Size = 0.025;
        Canvas ahead = OrthographicView("import 'spacecraft' { SatelliteCradle }", ["object SatelliteCradle(1)"],
            (0, 3, 0), (1, 0, 0), "[0, 1, 0]", Size, 240, 260, "[-1, -1, 0]");
        (double left, double right, double bottom, double up) = ReachIn(ahead, 0, ahead.Width, Size);

        Assert.AreEqual(5.0, right - left, 0.05, "its trunnions");
        Assert.AreEqual(5.32, 3 + up, 0.05, "the satellite's top");
        Assert.AreEqual(0, 3 + bottom, 0.05, "the cradle's floor");
    }

    /// <summary>
    /// Renders X-wings from the star-wars library through <see cref="OrthographicView"/>, lit dimly from above.
    /// </summary>
    private Canvas XWingView(IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high)
    {
        UseDroids();

        return OrthographicView("import 'star-wars' { XWing }", things, at, back, up, size, wide, high, "[0.3, -1, 0.2]");
    }

    [TestMethod]
    public void TestAnXWingOnItsGearStandsOnTheGroundWhateverItsWings()
    {
        // Down, its three legs reach XWingGround, 2.05 under its middle, whether its S-foils are folded or open: the main
        // legs hang from the lower wings' engines, upright, as long as the wings' angle leaves them to be.  Up, nothing of
        // it reaches so low; open, its lower cannons hang lowest, their flash suppressors 2.02 down.  Seen from port,
        // side by side, two centimeters to a pixel.
        const double Size = 0.02;
        const double Apart = 20;
        string[] ships = ["XWing(0, 1)", "XWing(1, 1)", "XWing(1, 0)"];
        double[] lowest = [-2.05, -2.05, -2.018];
        int across = (int) Math.Round(Apart / Size);
        double middle = (ships.Length - 1) * Apart / 2;
        Canvas picture = XWingView(ships.Select((ship, k) => $"group {{ object {ship}  translate X {k * Apart} }}"),
            (middle, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, ships.Length * across, (int) Math.Round(5 / Size));

        for (int k = 0; k < ships.Length; k++)
        {
            // Seen from port, +X runs to the picture's left, so the first ship stands at its right.
            int from = (ships.Length - 1 - k) * across;
            (_, _, double bottom, _) = ReachIn(picture, from, from + across, Size);

            Assert.AreEqual(lowest[k], bottom, 0.03, $"{ships[k]}'s lowest point");
        }
    }

    [TestMethod]
    public void TestAnXWingFoldsItsWingsFlatInPairs()
    {
        // Closed, each side's wings lie flat together, 0.19 above and below its middle, and their cannons, 0.38 out from
        // the wings' planes, stand 0.57 above and below it, 5.42 out, their flash suppressors reaching 0.29 farther, to
        // 0.86; locked in attack position, the cannons are 1.716 up and 5.224 out, and their suppressors, tilted with the
        // wings, the highest and lowest of anything, 2.02 up and down.  Seen from behind, a centimeter to a pixel.
        const double Size = 0.01;
        Canvas closed = XWingView(["object XWing(0)"], (0, 0, 0), (-1, 0, 0), "[0, 1, 0]", Size, 1200, 500);

        foreach ((int first, int last) in new[] { ColumnsOf(1200, Size, 5.30, 5.60), ColumnsOf(1200, Size, -5.60, -5.30) })
        {
            (_, _, double bottom, double top) = ReachIn(closed, first, last, Size);

            Assert.AreEqual(0.857, top, 0.02, "closed, the upper suppressor's top");
            Assert.AreEqual(-0.857, bottom, 0.02, "closed, the lower suppressor's bottom");
        }

        Canvas open = XWingView(["object XWing(1)"], (0, 0, 0), (-1, 0, 0), "[0, 1, 0]", Size, 1200, 500);
        (double left, double right, double low, double high) = ReachIn(open, 0, open.Width, Size);

        Assert.AreEqual(2.018, high, 0.02, "open, the upper suppressors' tops");
        Assert.AreEqual(-2.018, low, 0.02, "open, the lower suppressors' bottoms");
        Assert.AreEqual(2 * (5.224 + 0.215), right - left, 0.04, "open, from cannon to cannon");
    }

    [TestMethod]
    public void TestAnXWingCarriesAsManyStripesAsItsNumber()
    {
        // Behind the L on each wing, as many red stripes as its number in Red Squadron: from above, along a line across
        // the upper port wing through their middles, as many red runs as `red` says.  A centimeter to a pixel.
        const double Size = 0.01;

        foreach (int red in new[] { 1, 3, 5 })
        {
            Canvas top = XWingView([$"object XWing(1, 0, 0, 0, {red})"], (-3.97, 0, 3.1), (0, 1, 0), "[1, 0, 0]",
                Size, 200, 40);
            int runs = 0;
            bool inside = false;

            for (int x = 0; x < top.Width; x++)
            {
                Color pixel = top.GetPixel(x, top.Height / 2);
                bool painted = pixel.Red > 0.05 && pixel.Red > 3 * pixel.Green;

                if (painted && !inside)
                    runs++;

                inside = painted;
            }

            Assert.AreEqual(red, runs, $"Red {red} should carry {red} stripes");
        }
    }

    /// <summary>
    /// Renders TIE fighters from the star-wars library through <see cref="OrthographicView"/>, lit dimly from above.
    /// </summary>
    private Canvas TieView(IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high)
    {
        UseDroids();

        return OrthographicView("import 'star-wars' { TIEFighter, TIEAdvanced, TIEWing }", things, at, back, up, size,
            wide, high, "[0.3, -1, 0.2]");
    }

    [TestMethod]
    public void TestATieFightersWingIsTheStudioModelsHexagon()
    {
        // Seen from port, the wing is a hexagon 8.99 tall and 7.15 long, the studio model's height and length at the
        // scale its height takes; and from ahead its hubs stand 6.9 apart outside, the model's span.  Five centimeters
        // to a pixel.
        const double Size = 0.05;
        Canvas side = TieView(["object TIEFighter()"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 200, 200);
        (double left, double right, double bottom, double top) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(7.15, right - left, 0.1, "from the wing's front corner to its back");
        Assert.AreEqual(8.99, top - bottom, 0.1, "from the wing's top to its bottom");

        Canvas ahead = TieView(["object TIEFighter()"], (0, 0, 0), (1, 0, 0), "[0, 1, 0]", Size, 200, 200);
        (left, right, _, _) = ReachIn(ahead, 0, ahead.Width, Size);

        Assert.AreEqual(6.9, right - left, 0.15, "from hub to hub");
    }

    [TestMethod]
    public void TestATieFightersHatchSwingsOpen()
    {
        // Shut, the hatch's shallow dome is the top of the ball, 1.13 over its middle; open, it stands up off its back
        // edge, over two meters.  From ahead, between the wings, two centimeters to a pixel.
        const double Size = 0.02;

        double Top(string hatch)
        {
            Canvas ahead = TieView([$"object TIEFighter(0, 0, {hatch})"], (0, 1, 0), (1, 0, 0), "[0, 1, 0]", Size, 120,
                200);
            (_, _, _, double up) = ReachIn(ahead, 0, ahead.Width, Size);

            return 1 + up;
        }

        Assert.AreEqual(1.13, Top("0"), 0.03, "the hatch shut");
        Assert.IsTrue(Top("1") > 2, $"the hatch open reached {Top("1"):F2}");
    }

    [TestMethod]
    public void TestABatteredTieFighterIsHoled()
    {
        // Hit, its solar panels are holed through: a wing on its own, seen square on from port, shows the backdrop
        // through inside its outline where an untouched wing shows none.  Five centimeters to a pixel.
        const double Size = 0.05;

        int Through(string damage)
        {
            Canvas side = TieView([$"object TIEWing(1, {damage})"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 200, 200);
            int count = 0;

            // Within the hexagon's inner frame, and clear of its hub.
            for (int y = 30; y < 170; y++)
            for (int x = 40; x < 160; x++)
            {
                double across = (x - 100) * Size, up = (100 - y) * Size;

                if (Math.Abs(up) < 4.2 && Math.Abs(across) < 3.3 - Math.Abs(up) * 0.24 && across * across + up * up > 4 &&
                    IsTheBackdrop(side.GetPixel(x, y)))
                    count++;
            }

            return count;
        }

        Assert.AreEqual(0, Through("0"), "an untouched wing");
        Assert.IsTrue(Through("1") > 20, $"a battered wing showed {Through("1")} pixels through");
    }

    [TestMethod]
    public void TestVadersTieAdvancedBendsItsWingsIn()
    {
        // From ahead: its hubs stand 6.6 apart outside, and the tips of its bent wings 4.7 apart up and down, 4 apart
        // across, well in from the bends; from port it runs 4.75 from its wings' fronts to its engines.  Five
        // centimeters to a pixel.
        const double Size = 0.05;
        Canvas ahead = TieView(["object TIEAdvanced()"], (0, 0, 0), (1, 0, 0), "[0, 1, 0]", Size, 200, 200);
        (double left, double right, double bottom, double top) = ReachIn(ahead, 0, ahead.Width, Size);

        Assert.AreEqual(6.6, right - left, 0.1, "from hub to hub");
        Assert.AreEqual(4.74, top - bottom, 0.1, "from tip to tip");

        // Across its top few rows, its upper tips.
        int highest = (int) Math.Round(ahead.Height / 2.0 - top / Size), near = int.MaxValue, far = -1;

        for (int y = highest; y < highest + 4; y++)
        for (int x = 0; x < ahead.Width; x++)
        {
            if (IsTheBackdrop(ahead.GetPixel(x, y)))
                continue;

            near = Math.Min(near, x);
            far = Math.Max(far, x);
        }

        Assert.IsTrue((far + 1 - near) * Size < 0.7 * (right - left),
            $"its tips were {(far + 1 - near) * Size:F2} apart, its hubs {right - left:F2}");

        Canvas side = TieView(["object TIEAdvanced()"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 200, 200);
        (left, right, _, _) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(4.75, right - left, 0.1, "from the wings' fronts to the engines");
    }

    /// <summary>
    /// Renders the Millennium Falcon from the star-wars library through <see cref="OrthographicView"/>, lit from above.
    /// </summary>
    private Canvas FalconView(IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high)
    {
        UseDroids();

        return OrthographicView("import 'star-wars' { MillenniumFalcon }", things, at, back, up, size, wide, high,
            "[0.3, -1, 0.2]");
    }

    [TestMethod]
    public void TestTheFalconIsThirtyFourMetersLong()
    {
        // From above, bow up the picture: 34.75 from the back of its saucer to the tips of its mandibles, the length
        // StarWars.com gives, and across, its saucer's 25.6, its docking ring standing out past it to port and its
        // cockpit further still to starboard (a quarter of it past the ring there, as the drawings have it).  Ten
        // centimeters to a pixel.
        const double Size = 0.1;
        Canvas above = FalconView(["object MillenniumFalcon()"], (4.6, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 300,
            380);
        (double left, double right, double bottom, double top) = ReachIn(above, 0, above.Width, Size);

        Assert.AreEqual(34.75, top - bottom, 0.4, "from the stern to the mandibles' tips");
        Assert.AreEqual(27.5, right - left, 0.3, "across the docking ring and the cockpit");
    }

    [TestMethod]
    public void TestTheFalconsGearStandsItOnTheGround()
    {
        // From port: with its gear up its lowest point is the lower guns' mount, about three and a half meters under
        // its middle; with its gear down the feet stand it on y = -FalconGround, 4.1 under.  Five centimeters to a
        // pixel.
        const double Size = 0.05;

        double Lowest(string gear)
        {
            Canvas side = FalconView([$"object MillenniumFalcon(0, {gear})"], (4.6, 0, 0), (0, 0, 1), "[0, 1, 0]",
                Size, 720, 200);
            (_, _, double bottom, _) = ReachIn(side, 0, side.Width, Size);

            return bottom;
        }

        Assert.AreEqual(-4.1, Lowest("1"), 0.06, "the gear down");
        Assert.IsTrue(Lowest("0") > -3.6, $"the gear up, its lowest point was {Lowest("0"):F2}");
    }

    [TestMethod]
    public void TestTheFalconsRampComesDownToTheGround()
    {
        // From astern, across the band the ramp's foot comes down in, 11.6 out to starboard, behind the cockpit's middle:
        // stowed, nothing of the ship reaches down there, its gear down; lowered, the ramp's foot rests on the ground.
        // Two centimeters to a pixel, from a meter and a half under the middle down to below the ground.
        const double Size = 0.02;

        int Lowest(string ramp)
        {
            Canvas astern = FalconView([$"object MillenniumFalcon(0, 1, {ramp})"], (0, -3.6, -11.6), (-1, 0, 0),
                "[0, 1, 0]", Size, 60, 100);
            int lowest = -1;

            for (int y = 0; y < astern.Height; y++)
            for (int x = 0; x < astern.Width; x++)
            {
                if (!IsTheBackdrop(astern.GetPixel(x, y)))
                    lowest = y;
            }

            return lowest;
        }

        Assert.AreEqual(-1, Lowest("0"), "the ramp stowed");

        int row = Lowest("1");

        Assert.IsTrue(row >= 0, "the ramp lowered should show");
        Assert.AreEqual(-4.1, -3.6 + (100 / 2.0 - row - 1) * Size, 0.05, "the ramp's foot");
    }

    /// <summary>
    /// Renders Colonial Vipers, or what else is named, from the battlestar-galactica library through
    /// <see cref="OrthographicView"/>, lit from above.
    /// </summary>
    private Canvas ViperView(IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high, string name = "Viper")
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "battlestar-galactica.igl"),
            Path.Combine(_directory, "battlestar-galactica.igl"), true);

        return OrthographicView($"import 'battlestar-galactica' {{ {name} }}", things, at, back, up, size, wide, high,
            "[0.3, -1, 0.2]");
    }

    [TestMethod]
    public void TestAViperIsTheMockUpsSize()
    {
        // The full-size mock-up's blueprints, in feet: from the tip of its nose to its wings' trailing edges at their
        // roots, 28.4 (8.66 m); across its wingtips, 14.57 (4.44 m); its fin's top 8.79 over the water line (2.68 m).
        // A centimeter to a pixel.
        const double Size = 0.01;
        Canvas above = ViperView(["object Viper()"], (0, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 500, 1000);
        (double left, double right, double bottom, double top) = ReachIn(above, 0, above.Width, Size);

        Assert.AreEqual(8.66, top - bottom, 0.03, "from its nose to its wings' trailing edges");
        Assert.AreEqual(4.44, right - left, 0.03, "across its wingtips");

        Canvas side = ViperView(["object Viper()"], (0, 0.5, 0), (0, 0, 1), "[0, 1, 0]", Size, 1000, 500);
        (_, _, _, double fin) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(2.68, 0.5 + fin, 0.02, "its fin's top");
    }

    [TestMethod]
    public void TestAViperOnItsGearStandsOnItsSkis()
    {
        // From port: with its gear up its lowest points are its wingtips, 0.29 under its water line; down, its three
        // skis stand it on y = -ViperGround, 2.4 ft (0.73 m) under.  A centimeter to a pixel.
        const double Size = 0.01;

        double Lowest(string gear)
        {
            Canvas side = ViperView([$"object Viper({gear})"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 1000, 400);
            (_, _, double bottom, _) = ReachIn(side, 0, side.Width, Size);

            return bottom;
        }

        Assert.AreEqual(-0.7315, Lowest("1"), 0.015, "the gear down");
        Assert.AreEqual(-0.29, Lowest("0"), 0.02, "the gear up");
    }

    [TestMethod]
    public void TestAViperCanopyOpensUpward()
    {
        // From port, over the canopy's front, from the middle of the ship's length to 0.42 ahead of it: shut, the glass
        // reaches 1.24 over the water line; open, swung 35 degrees up about its back, 1.90.  A centimeter to a pixel.
        const double Size = 0.01;

        double Top(string canopy)
        {
            Canvas side = ViperView([$"object Viper(0, {canopy})"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 1000,
                400);
            (int from, int to) = ColumnsOf(side.Width, Size, 0, 0.42);
            (_, _, _, double top) = ReachIn(side, from, to, Size);

            return top;
        }

        Assert.AreEqual(1.24, Top("0"), 0.02, "the canopy shut");
        Assert.AreEqual(1.90, Top("1"), 0.02, "the canopy open");
    }

    [TestMethod]
    public void TestAViperLightsItsEngines()
    {
        // From astern, a ring round the middle of its top exhaust, between its hub and its rim: cold, nearly black;
        // lit, glowing orange, red over green over blue.  A centimeter to a pixel.
        const double Size = 0.01;

        Color Ring(string thrust)
        {
            Canvas astern = ViperView([$"object Viper(0, 0, 0, {thrust})"], (0, 1.356, 0), (-1, 0, 0), "[0, 1, 0]",
                Size, 100, 100);
            Color sum = Colors.Black;
            int count = 0;

            for (int y = 0; y < astern.Height; y++)
            for (int x = 0; x < astern.Width; x++)
            {
                double r = Math.Sqrt(Math.Pow(x + 0.5 - 50, 2) + Math.Pow(y + 0.5 - 50, 2)) * Size;

                if (r is > 0.12 and < 0.32)
                {
                    sum += astern.GetPixel(x, y);
                    count++;
                }
            }

            return sum * (1.0 / count);
        }

        Color cold = Ring("0");
        Color lit = Ring("1");

        Assert.IsTrue(cold.Red < 0.05 && cold.Green < 0.05 && cold.Blue < 0.05, $"cold, the exhaust was {cold}");
        Assert.IsTrue(lit.Red > 0.6 && lit.Red > lit.Green && lit.Green > lit.Blue, $"lit, the exhaust was {lit}");
    }

    [TestMethod]
    public void TestACylonRaiderIsTheFullSizeCraftsSize()
    {
        // The full-size craft, 50.5 feet across its wings (15.39 m) and 41 long, here 12.30 from the edge of its nose
        // to the end of its tail; 3.20 from the bottom of its engines, 1.77 under its origin, to the top of its
        // window block.  Two centimeters to a pixel.
        const double Size = 0.02;
        Canvas above = ViperView(["object CylonRaider()"], (0, 0, 0), (0, 1, 0), "[1, 0, 0]", Size, 900, 700,
            "CylonRaider");
        (double left, double right, double bottom, double top) = ReachIn(above, 0, above.Width, Size);

        Assert.AreEqual(15.40, right - left, 0.05, "across its wings");
        Assert.AreEqual(12.30, top - bottom, 0.05, "from its nose to its tail");

        Canvas side = ViperView(["object CylonRaider()"], (0, 0, 0), (0, 0, 1), "[0, 1, 0]", Size, 700, 300,
            "CylonRaider");
        (int from, int to) = ColumnsOf(side.Width, Size, 2.3, 2.9);
        (_, _, double under, double block) = ReachIn(side, from, to, Size);

        Assert.AreEqual(-1.77, under, 0.03, "the bottom of its engines");
        Assert.AreEqual(1.43, block, 0.03, "the top of its window block");
    }

    [TestMethod]
    public void TestACylonRaiderLightsItsEngines()
    {
        // From astern, the middle of its port exhaust, an octagon 1.44 across: cold, nearly black; lit, glowing
        // orange, red over green over blue.  A centimeter to a pixel.
        const double Size = 0.01;

        Color Face(string thrust)
        {
            Canvas astern = ViperView([$"object CylonRaider({thrust})"], (0, -0.83, 2.3), (-1, 0, 0), "[0, 1, 0]",
                Size, 100, 100, "CylonRaider");
            Color sum = Colors.Black;
            int count = 0;

            for (int y = 0; y < astern.Height; y++)
            for (int x = 0; x < astern.Width; x++)
            {
                double r = Math.Sqrt(Math.Pow(x + 0.5 - 50, 2) + Math.Pow(y + 0.5 - 50, 2)) * Size;

                if (r < 0.4)
                {
                    sum += astern.GetPixel(x, y);
                    count++;
                }
            }

            return sum * (1.0 / count);
        }

        Color cold = Face("0");
        Color lit = Face("1");

        Assert.IsTrue(cold.Red < 0.05 && cold.Green < 0.05 && cold.Blue < 0.05, $"cold, the exhaust was {cold}");
        Assert.IsTrue(lit.Red > 0.6 && lit.Red > lit.Green && lit.Green > lit.Blue, $"lit, the exhaust was {lit}");
    }

    /// <summary>
    /// Renders what is named from the apollo library through <see cref="OrthographicView"/>, lit from above.
    /// </summary>
    private Canvas ApolloView(string names, IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high)
    {
        File.Copy(
            Shipped.First(path => Path.GetFileName(path) == "apollo.igl"),
            Path.Combine(_directory, "apollo.igl"), true);

        return OrthographicView($"import 'apollo' {{ {names} }}", things, at, back, up, size, wide, high,
            "[0.3, -1, 0.2]");
    }

    /// <summary>
    /// The rows of a picture from <see cref="ApolloView"/>, centered on `at` `high` pixels high `size` to a pixel, in
    /// which nothing but the backdrop shows between the heights `from` and `to`.
    /// </summary>
    private static bool NothingBetween(Canvas picture, double at, double size, double from, double to)
    {
        int first = (int) Math.Round(picture.Height / 2.0 - (to - at) / size);
        int last = (int) Math.Round(picture.Height / 2.0 - (from - at) / size);

        for (int y = first; y < last; y++)
        for (int x = 0; x < picture.Width; x++)
        {
            if (!IsTheBackdrop(picture.GetPixel(x, y)))
                return false;
        }

        return true;
    }

    [TestMethod]
    public void TestTheSaturnVIsItsOwnHeight()
    {
        // From its side, from the exits of its five F-1s, 5.80 under the plane of its hold-downs (its origin), to the
        // tip of its escape tower's nose cone, 104.85 over it: 110.65, the 363 ft the press kit gives.  Ten
        // centimeters to a pixel.  And its first stage is 33 ft (10.06) across, here at the middle of its fuel tank,
        // two centimeters to a pixel.
        const double Size = 0.1;
        Canvas side = ApolloView("SaturnV", ["object SaturnV()"], (0, 50, 0), (0, 0, 1), "[0, 1, 0]", Size, 220,
            1140);
        (_, _, double bottom, double top) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(-5.80, 50 + bottom, 0.12, "the exits of the F-1s");
        Assert.AreEqual(104.85, 50 + top, 0.12, "the tip of the escape tower");

        Canvas band = ApolloView("SaturnIC", ["object SaturnIC()"], (0, 10, 0), (0, 0, 1), "[0, 1, 0]", 0.02, 600,
            40);
        (double left, double right, _, _) = ReachIn(band, 0, band.Width, 0.02);

        Assert.AreEqual(10.06, right - left, 0.05, "across the first stage");
    }

    [TestMethod]
    public void TestTheSaturnVDrawsApartWhereItCameApart()
    {
        // Drawn four meters apart at each of the five planes it came apart at in flight, the escape tower's tip is
        // 20 higher than stacked, and between the first stage's top, 36.85 over its hold-downs, and the interstage's
        // foot four meters over that, there is nothing.  Ten centimeters to a pixel.
        const double Size = 0.1;
        Canvas side = ApolloView("SaturnV", ["object SaturnV(0, 4)"], (0, 60, 0), (0, 0, 1), "[0, 1, 0]", Size, 220,
            1340);
        (_, _, _, double top) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(124.85, 60 + top, 0.12, "the tip of the escape tower");
        Assert.IsTrue(NothingBetween(side, 60, Size, 37.2, 40.5), "the gap over the first stage should be empty");
        Assert.IsFalse(NothingBetween(side, 60, Size, 41.2, 43.5), "the interstage should stand over the gap");
    }

    [TestMethod]
    public void TestTheAdapterOpensAndThrowsItsPanelsAway()
    {
        // From its side: shut, 28 ft tall (8.53), 260 in across its foot (6.60); its upper panels swung out 45
        // degrees on their hinges, as they opened to free the spacecraft, reaching far out past its foot either side;
        // thrown away, only the fixed lower panels left, 84 in (2.13) tall.  Five centimeters to a pixel.
        const double Size = 0.05;

        (double Across, double Top) Reach(string open, string panels)
        {
            Canvas side = ApolloView("ApolloSLA", [$"object ApolloSLA({open}, {panels})"], (0, 5, 0), (0, 0, 1),
                "[0, 1, 0]", Size, 400, 240);
            (double left, double right, _, double top) = ReachIn(side, 0, side.Width, Size);

            return (right - left, 5 + top);
        }

        (double across, double top) = Reach("0", "1");

        Assert.AreEqual(6.60, across, 0.06, "across its foot, shut");
        Assert.AreEqual(8.53, top, 0.06, "its top, shut");

        (double openAcross, _) = Reach("45", "1");

        Assert.IsTrue(openAcross > across + 5, $"opened 45 degrees, it was {openAcross:F2} across");

        (double bareAcross, double bareTop) = Reach("0", "0");

        Assert.AreEqual(6.60, bareAcross, 0.06, "across its foot, its panels gone");
        Assert.AreEqual(2.13, bareTop, 0.06, "its top, its panels gone");
    }

    [TestMethod]
    public void TestEagleIsTheSizeThePressKitGives()
    {
        // Its legs down, from its side, over the ground its footpads stand on: 31 ft (9.45) across them, and 22 ft 11
        // in (6.98) tall, as the press kit gives them -- to the top of the rendezvous radar's dish, forward on the
        // roof, its highest part but the EVA antenna's thin whip, which stands 10 cm higher.  (The contact probes
        // hang under the pads, below the picture; landed, they lie bent along the ground, half a meter past the
        // pads.)  Folded as it rode in the adapter, it fits inside the adapter's 260 in (6.60).  Two centimeters to
        // a pixel.
        const double Size = 0.02;

        (double Across, double Top) Reach(string call)
        {
            Canvas side = ApolloView("ApolloLM", [$"object {call}"], (0, 4.02, 0), (0, 0, 1), "[0, 1, 0]", Size, 600,
                400);
            (double left, double right, _, _) = ReachIn(side, 0, side.Width, Size);
            (int from, int to) = ColumnsOf(side.Width, Size, 1.6, 2.8);
            (_, _, _, double top) = ReachIn(side, from, to, Size);

            return (right - left, 4.02 + top);
        }

        (double across, double top) = Reach("ApolloLM()");

        Assert.AreEqual(9.45, across, 0.06, "across its footpads");
        Assert.AreEqual(6.98, top, 0.03, "the top of its radar's dish");

        (double folded, _) = Reach("ApolloLM(0)");

        Assert.IsTrue(folded < 6.5, $"folded, it was {folded:F2} across");
    }

    [TestMethod]
    public void TestEaglesTankHousingTapersAtItsEnds()
    {
        // From above, +Z up the picture: the crew's left housing stands out 97 in (2.46) over the middle of its
        // length, and its outer face draws in 19 in over the last 23.5 in at either end, as NASA's model's does, so
        // that 0.70 to 0.80 m forward of the ascent stage's middle it reaches out 83.2 in (2.11) at most.  A
        // centimeter to a pixel.
        const double Size = 0.01;
        Canvas above = ApolloView("ApolloLMAscent", ["object ApolloLMAscent()"], (0, 1, 0), (0, 1, 0), "[0, 0, 1]",
            Size, 600, 600);

        double Reach(double from, double to)
        {
            // The picture's right is +X, so the columns of -X from -to to -from.
            (int first, int last) = ColumnsOf(above.Width, Size, -to, -from);
            (_, _, _, double top) = ReachIn(above, first, last, Size);

            return top;
        }

        Assert.AreEqual(2.46, Reach(-0.2, 0.2), 0.02, "the housing's middle");
        Assert.AreEqual(2.11, Reach(0.70, 0.80), 0.02, "the housing's front end, drawn in");
    }

    [TestMethod]
    public void TestTheEscapeTowerFliesAwayWhenJettisoned()
    {
        // From its side: half way through its flight away (`tower` 0.5) the tower has climbed 20 x 0.25 = 5 m and
        // tipped 3 degrees about a point 5 m up it, its nose's tip 5.06 m over that point, so the tip stands 109.84
        // over the hold-downs rather than 104.85; gone (`tower` 1), the vehicle's top is the tip of the docking probe
        // on the command module's nose, 156 + 127 in over the service module's foot at 88.53: 95.73.  Ten
        // centimeters to a pixel, the axis on a pixel's middle so that the probe's fine tip is seen.
        const double Size = 0.1;

        double Top(string call)
        {
            Canvas side = ApolloView("SaturnV", [$"object {call}"], (Size / 2, 55, 0), (0, 0, 1), "[0, 1, 0]", Size,
                220, 1240);
            (_, _, _, double top) = ReachIn(side, 0, side.Width, Size);

            return 55 + top;
        }

        Assert.AreEqual(109.84, Top("SaturnV(0, 0, 1, 0, 1, 0.5)"), 0.12, "the tower's tip, flying away");
        Assert.AreEqual(95.73, Top("SaturnV(0, 0, 1, 0, 1, 1)"), 0.12, "the tower gone, the docking probe's tip");
    }

    [TestMethod]
    public void TestTheFirstStagesRetrorocketsFireUpAlongIt()
    {
        // From its side: the eight retrorockets in the fins' fairings, 7.18 m over the hold-downs, fire up and out
        // along the stage for 17.8 m.  Lit, their smoke stands beside the stage 16 to 22 m up and 6 to 8 m out from
        // its axis, where the stage, 5.03 m round, has nothing; cold, nothing stands there.  Ten centimeters to a
        // pixel.
        const double Size = 0.1;

        bool Smoke(string retro)
        {
            Canvas side = ApolloView("SaturnIC", [$"object SaturnIC(0, {retro})"], (0, 15, 0), (0, 0, 1),
                "[0, 1, 0]", Size, 240, 300);
            (int first, int last) = ColumnsOf(side.Width, Size, 6, 8);
            int high = (int) Math.Round(side.Height / 2.0 - (22 - 15) / Size);
            int low = (int) Math.Round(side.Height / 2.0 - (16 - 15) / Size);

            for (int x = first; x < last; x++)
            for (int y = high; y < low; y++)
            {
                if (!IsTheBackdrop(side.GetPixel(x, y)))
                    return true;
            }

            return false;
        }

        Assert.IsFalse(Smoke("0"), "cold, nothing should stand beside the stage");
        Assert.IsTrue(Smoke("1"), "lit, the retrorockets' smoke should stand beside the stage");
    }

    [TestMethod]
    public void TestColumbiasCommandModuleIsTheSizeTheDocumentsGive()
    {
        // Without its probe, from its side: 154 in (3.91) across its shoulder and 108.5 in (2.76) from its heat
        // shield's lowest point, its origin, to its top.  A centimeter to a pixel.
        const double Size = 0.01;
        Canvas side = ApolloView("ApolloCM", ["object ApolloCM(0)"], (0, 1.4, 0), (0, 0, 1), "[0, 1, 0]", Size, 460,
            320);
        (double left, double right, double bottom, double top) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(3.91, right - left, 0.03, "across its shoulder");
        Assert.AreEqual(0, 1.4 + bottom, 0.02, "its heat shield's lowest point");
        Assert.AreEqual(2.76, 1.4 + top, 0.02, "its top");
    }

    [TestMethod]
    public void TestTheServiceModuleLightsItsEngine()
    {
        // From straight under it, the middle of its engine's bell, 117 in under its aft end and 93 across its exit:
        // cold, nearly black; lit, glowing.  Two centimeters to a pixel.
        const double Size = 0.02;

        Color Middle(string thrust)
        {
            Canvas under = ApolloView("ApolloSM", [$"object ApolloSM(1, 0, {thrust})"], (0, -3, 0), (0, -1, 0),
                "[1, 0, 0]", Size, 100, 100);
            Color sum = Colors.Black;
            int count = 0;

            for (int y = 0; y < under.Height; y++)
            for (int x = 0; x < under.Width; x++)
            {
                double r = Math.Sqrt(Math.Pow(x + 0.5 - 50, 2) + Math.Pow(y + 0.5 - 50, 2)) * Size;

                if (r < 0.6)
                {
                    sum += under.GetPixel(x, y);
                    count++;
                }
            }

            return sum * (1.0 / count);
        }

        Color cold = Middle("0");
        Color lit = Middle("1");

        Assert.IsTrue(cold.Red < 0.08 && cold.Green < 0.08 && cold.Blue < 0.08, $"cold, the bell was {cold}");
        Assert.IsTrue(lit.Red > 0.8 && lit.Green > 0.5, $"lit, the bell was {lit}");
    }

    [TestMethod]
    public void TestTheLaunchersTowerStandsItsHeight()
    {
        // From its side: the barrel roof of the crane's machinery house, here over its far half, 398 ft (121.31) over
        // the launcher's deck, its origin, as the press kit gives it; and the lightning mast over the house to its
        // lamp's top, 431.4 ft (131.49).  A quarter of a meter to a pixel.
        const double Size = 0.25;
        Canvas side = ApolloView("ApolloMobileLauncher", ["object ApolloMobileLauncher()"], (10, 65, 0), (0, 0, 1),
            "[0, 1, 0]", Size, 320, 560);
        (int from, int to) = ColumnsOf(side.Width, Size, 18, 21);
        (_, _, _, double roof) = ReachIn(side, from, to, Size);
        (_, _, _, double mast) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(121.31, 65 + roof, 0.3, "the top of the crane's house");
        Assert.AreEqual(131.49, 65 + mast, 0.3, "the top of the lightning mast");
    }

    /// <summary>
    /// Renders what is named from the rome library, and what else is written out beside it, through
    /// <see cref="OrthographicView"/>, lit from above unless said.
    /// </summary>
    private Canvas RomeView(string names, IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high,
        string light = "[0.3, -1, 0.2]")
    {
        // The square's trees, hedges and cars come from three other libraries, and the vehicles' from more.
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        return OrthographicView($"import 'rome' {{ {names} }}", things, at, back, up, size, wide, high, light);
    }

    /// <summary>
    /// The places, in meters, of the pixels of a view straight down onto the origin, +X to its right and +Z up it,
    /// that are not the backdrop.
    /// </summary>
    private static (double X, double Z)[] PlacesIn(Canvas above, double size) =>
        Enumerable.Range(0, above.Width * above.Height)
            .Select(k => (X: k % above.Width, Y: k / above.Width))
            .Where(pixel => !IsTheBackdrop(above.GetPixel(pixel.X, pixel.Y)))
            .Select(pixel => ((pixel.X + 0.5 - above.Width / 2.0) * size, (above.Height / 2.0 - pixel.Y - 0.5) * size))
            .ToArray();

    /// <summary>
    /// The middle color of a square patch of a picture `across` pixels a side, its middle at the given pixel.
    /// </summary>
    private static Color PatchAt(Canvas picture, int middleX, int middleY, int across)
    {
        Color sum = Colors.Black;

        for (int x = 0; x < across; x++)
        for (int y = 0; y < across; y++)
            sum += picture.GetPixel(middleX - across / 2 + x, middleY - across / 2 + y);

        return sum * (1.0 / (across * across));
    }

    [TestMethod]
    public void TestTheColosseumIsTheSizeItsSurveysGive()
    {
        // From above, 188.6 by 156.3 across the faces of its piers, about the middle of the arena, and 1.2 more each
        // way to the edge of its steps and cornices; from the south, Desgodetz's 50.70 less the 1.04 of plinth he
        // measured from under the corridors' floor, `y = 0`.  A quarter of a meter to a pixel.
        const double Size = 0.25;
        Canvas above = RomeView("Colosseum", ["object Colosseum()"], (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 800,
            660);
        (double left, double right, double bottom, double top) = ReachIn(above, 0, above.Width, Size);

        Assert.AreEqual(188.6 + 2.4, right - left, 0.6, "along its long axis");
        Assert.AreEqual(156.3 + 2.4, top - bottom, 0.6, "along its short axis");
        Assert.AreEqual(0, right + left, 0.3, "its middle along the long axis");
        Assert.AreEqual(0, top + bottom, 0.3, "its middle along the short axis");

        Canvas side = RomeView("Colosseum", ["object Colosseum()"], (0, 25, 0), (0, 0, -1), "[0, 1, 0]", Size, 800,
            260);
        (_, _, _, double crown) = ReachIn(side, 0, side.Width, Size);

        Assert.AreEqual(50.70 - 1.04, 25 + crown, 0.2, "its crown over the corridors' floor");
    }

    [TestMethod]
    public void TestTheRuinHasLostItsSouthSide()
    {
        // From the west, the north side to the left: the outer ring still stands to its full height there, 79 m out,
        // and on the south both outer rings are gone, so that the building ends at ring C, 14 m further in and
        // about 30 high.  Half a meter to a pixel.
        const double Size = 0.5;
        Canvas side = RomeView("ColosseumToday", ["object ColosseumToday()"], (0, 25, 0), (-1, 0, 0), "[0, 1, 0]",
            Size, 360, 140);
        (double north, double south, _, _) = ReachIn(side, 0, side.Width, Size);
        (int from, int to) = ColumnsOf(side.Width, Size, 70, 76);
        (_, _, _, double standing) = ReachIn(side, from, to, Size);
        (from, to) = ColumnsOf(side.Width, Size, -62, -58);
        (_, _, _, double lost) = ReachIn(side, from, to, Size);

        Assert.AreEqual(-79.3, north, 0.8, "how far north it reaches");
        Assert.AreEqual(65, south, 1, "how far south it reaches");
        Assert.IsTrue(25 + standing > 48, $"its north side stood {25 + standing:F1} high");
        Assert.IsTrue(25 + lost < 34, $"its south side stood {25 + lost:F1} high");
    }

    [TestMethod]
    public void TestTheVomitoriaOpenThroughTheSeats()
    {
        // A bay of the seats that has them, its middle on +X, seen from the arena: each opens through the wall at the
        // back of a walkway and under the rows beyond it, so that a panel of the backdrop's green stood in the way
        // through is seen from the arena, past the crowd, who leave the rows over the opening clear.  Until
        // 2026-12-22 the openings were cut from the air before the wall, and their landings lay over the two rows in
        // front, the heads of those who sat there coming through them.  Five centimeters to a pixel.
        const double Size = 0.05;
        const string Green = "material { pigment [0, 1, 0]  emission 1  ambient 0  diffuse 0  specular 0 }";
        const string Names = "ColCavea, ColCrowd, ColBox, RomeR1, RomeA1, RomeMarble";
        const string Bay = "group { object ColCavea(RomeR1, RomeA1, 1, -1)  object ColCrowd(RomeR1, RomeA1, 1, 1)  " +
            "rotate Y RomeA1 / 2  material RomeMarble }";
        Canvas bay = RomeView(Names,
            [
                Bay,
                $"object ColBox(RomeR1 - 37.6, RomeR1 - 37.5, 8.9, 10.95, -0.85, 0.85) {{ {Green} }}",
                $"object ColBox(RomeR1 - 24, RomeR1 - 23.9, 16.7, 18.7, -0.85, 0.85) {{ {Green} }}"
            ], (30, 13, 0), (-1, 0, 0), "[0, 1, 0]", Size, 200, 300, "[1, -0.4, 0.1]");

        foreach ((string which, double height) in new[] { ("lower", 10.2), ("upper", 18.0) })
        {
            int row = (int) Math.Round(bay.Height / 2.0 - (height - 13) / Size);

            for (int x = bay.Width / 2 - 12; x <= bay.Width / 2 + 12; x++)
                Assert.IsTrue(IsTheBackdrop(bay.GetPixel(x, row)), $"the {which} vomitorium should be open");
        }

        // And from above, a plate laid over the two rows before the lower walkway has nothing over it.
        const double FacadeRadius = 67.054;
        Canvas above = RomeView(Names,
            [
                Bay.Replace("object ColCrowd(RomeR1, RomeA1, 1, 1)", ""),
                $"object ColBox(RomeR1 - 44.4, RomeR1 - 43.4, 8.43, 8.45, -0.85, 0.85) {{ {Green} }}"
            ], (FacadeRadius - 43.9, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 100, 60);

        Assert.IsTrue(IsTheBackdrop(above.GetPixel(above.Width / 2, above.Height / 2)),
            "nothing should lie over the seats before a walkway");
    }

    [TestMethod]
    public void TestTheCrowdFillsTheSeatsAndLeavesTheArenaClear()
    {
        // From above, a quarter of a meter to a pixel: nobody on the sand, 79.3 by 45.5, nor outside the building, and
        // the seats full.  Nine places in ten taken, half a meter of a row 0.74 deep to each, somebody seen from above
        // covers about 0.16 square meters, so a wedge of the seats is some two fifths people.
        const double Size = 0.25;
        Canvas above = RomeView("ColosseumCrowd", ["object ColosseumCrowd()"], (0, 0, 0), (0, 1, 0), "[0, 0, 1]",
            Size, 800, 660);
        (double X, double Z)[] people = PlacesIn(above, Size);

        Assert.IsFalse(people.Any(at => Math.Pow(at.X / 39.6, 2) + Math.Pow(at.Z / 22.7, 2) < 1),
            "nobody should sit on the sand");
        Assert.IsFalse(people.Any(at => Math.Abs(at.X) > 94 || Math.Abs(at.Z) > 78), "nobody should sit outside");

        double Share(Func<(double X, double Z), bool> here) =>
            people.Count(here) / (double) Enumerable.Range(0, above.Width * above.Height)
                .Count(k => here(((k % above.Width + 0.5 - above.Width / 2.0) * Size,
                    (above.Height / 2.0 - k / above.Width - 0.5) * Size)));

        double seated = Share(at => Math.Abs(at.Z) < 2.4 && Math.Abs(at.X) is > 56.5 and < 62);

        Assert.AreEqual(0.4, seated, 0.12, "how much of the second tier was people");
    }

    [TestMethod]
    public void TestTheGamesAreOnTheSand()
    {
        // From above, a quarter of a meter to a pixel: the fighters well inside the arena's edge, the emperor's box
        // on its -Z side, and nothing past the podium.
        const double Size = 0.25;
        (double X, double Z)[] there = PlacesIn(
            RomeView("ColosseumGames", ["object ColosseumGames()"], (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 440, 320),
            Size);

        Assert.IsTrue(there.Any(at => Math.Pow(at.X / 30, 2) + Math.Pow(at.Z / 16, 2) < 1), "nobody was fighting");
        Assert.IsTrue(there.Any(at => Math.Abs(at.X) < 5 && at.Z is < -23 and > -34), "the emperor's box was gone");
        Assert.IsFalse(there.Any(at => Math.Abs(at.X) > 50 || Math.Abs(at.Z) > 36), "something stood in the seats");
    }

    [TestMethod]
    public void TestTheVisitorsKeepToTheWaysOpenToThem()
    {
        // From above, a quarter of a meter to a pixel: those inside the walkway's rail are on the paved ring round the
        // arena, between its edge, 39.65 by 22.75, and the podium's blocks, which begin 50.5 m in from the facade.
        // Until 2026-12-22 they were strung along a line through the blocks, one standing inside the stone.
        const double Size = 0.25;
        (double X, double Z)[] visitors = PlacesIn(
            RomeView("ColosseumVisitors", ["object ColosseumVisitors()"], (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 640,
                480), Size);
        (double X, double Z)[] below = visitors
            .Where(at => Math.Pow(at.X / 60, 2) + Math.Pow(at.Z / 44, 2) < 1)
            .ToArray();

        Assert.IsTrue(visitors.Length > below.Length, "nobody was on the walkway");
        Assert.IsTrue(below.Length > 40, "hardly anybody was round the arena");
        Assert.IsFalse(below.Any(at => Math.Pow(at.X / 39.65, 2) + Math.Pow(at.Z / 22.75, 2) < 1),
            "somebody was standing over the works");
        Assert.IsFalse(below.Any(at => Math.Pow(at.X / 44.2, 2) + Math.Pow(at.Z / 27.9, 2) > 1.03),
            "somebody was standing among the podium's blocks");
    }

    [TestMethod]
    public void TestTheAwningCoversTheSeatsAndNotTheSand()
    {
        // From above, a meter to a pixel, under a sun straight overhead: spread, the awning changes the look of the
        // seats and leaves the arena's middle as it was.
        Canvas Seen(int awning) => RomeView("Colosseum", [$"object Colosseum(1, {awning})"], (0, 0, 0), (0, 1, 0),
            "[0, 0, 1]", 1, 200, 170, "[0, -1, 0]");

        Canvas furled = Seen(0);
        Canvas spread = Seen(1);

        double Change(int x, int z)
        {
            Color before = PatchAt(furled, 100 + x, 85 - z, 5);
            Color after = PatchAt(spread, 100 + x, 85 - z, 5);

            return Math.Abs(before.Red - after.Red) + Math.Abs(before.Green - after.Green) +
                Math.Abs(before.Blue - after.Blue);
        }

        Assert.IsTrue(Change(0, 0) < 0.01, "the arena's middle should lie open to the sky");
        Assert.IsTrue(Change(62, 0) > 0.05, $"the seats changed by {Change(62, 0):F3}");
        Assert.IsTrue(Change(0, 46) > 0.05, $"the seats changed by {Change(0, 46):F3}");
    }

    [TestMethod]
    public void TestTheFloodlightsLightThePavement()
    {
        // A white floor seen from above, the only other light under it: dark until the lamps are on, and then lit
        // round the building's foot.  A meter to a pixel.
        Canvas Seen(params string[] lamps) => RomeView("ColosseumFloodlights",
            ["plane { translate Y -0.4  material { pigment [1, 1, 1]  ambient 0  specular 0 } }", .. lamps], (0, 0, 0),
            (0, 1, 0), "[0, 0, 1]", 1, 240, 200, "[0, 1, 0]");

        Color off = PatchAt(Seen(), 120, 100 - 82, 7);
        Color on = PatchAt(Seen("object ColosseumFloodlights()"), 120, 100 - 82, 7);

        Assert.IsTrue(off.Red < 0.01, $"with no lamps the floor was {off}");
        Assert.IsTrue(on.Red > 0.05, $"floodlit, the floor was {on}");
        Assert.IsTrue(on.Red > on.Blue * 1.2, $"the lamps should be warm, and the floor was {on}");
    }

    [TestMethod]
    public void TestTheArchOfConstantineIsTheSizeDesgodetzGives()
    {
        // From before it, 21.4 high, standing on `y = 0`; and along a line five meters up, between its steps and its
        // cornice, 24.7 wide, its middle arch open to the backdrop 6.5 across and its side ones 3.35.  Five
        // centimeters to a pixel.
        const double Size = 0.05;
        Canvas front = RomeView("ArchOfConstantine", ["object ArchOfConstantine()"], (0, 11, 0), (0, 0, -1),
            "[0, 1, 0]", Size, 600, 500);
        (_, _, double foot, double top) = ReachIn(front, 0, front.Width, Size);

        Assert.AreEqual(0, 11 + foot, 0.1, "its foot");
        Assert.AreEqual(21.4, 11 + top, 0.4, "its top");

        int row = (int) Math.Round(front.Height / 2.0 + (11 - 5) / Size);
        int[] stone = Enumerable.Range(0, front.Width).Where(x => !IsTheBackdrop(front.GetPixel(x, row))).ToArray();

        Assert.AreEqual(24.7, (stone[^1] + 1 - stone[0]) * Size, 0.15, "across it");

        // The widths of the gaps in the stone.
        double[] arches = stone.Zip(stone.Skip(1), (one, next) => (next - one - 1) * Size).Where(wide => wide > 1)
            .ToArray();

        Assert.AreEqual(3, arches.Length, "how many arches it has");
        Assert.AreEqual(3.35, arches[0], 0.15, "its first side arch");
        Assert.AreEqual(6.5, arches[1], 0.15, "its middle arch");
        Assert.AreEqual(3.35, arches[2], 0.15, "its other side arch");
    }

    [TestMethod]
    public void TestThePantheonIsTheSizeDesgodetzGives()
    {
        // From the east, a tenth of a meter to a pixel: its eye's rim 45.1 over the room's floor, and the ridge of its
        // porch 24.97, out over the front columns.
        const double Size = 0.1;
        Canvas side = RomeView("Pantheon", ["object Pantheon()"], (0, 22, 10), (1, 0, 0), "[0, 1, 0]", Size, 960, 520);
        (_, _, _, double crown) = ReachIn(side, 0, side.Width, Size);
        // Looking west, north lies to the right, which `ColumnsOf` counts as below nought.
        (int from, int to) = ColumnsOf(side.Width, Size, -(47 - 10), -(44 - 10));
        (_, _, _, double ridge) = ReachIn(side, from, to, Size);

        Assert.AreEqual(45.1, 22 + crown, 0.3, "the top of its dome");
        Assert.AreEqual(24.97, 22 + ridge, 0.6, "the ridge of its porch");
    }

    [TestMethod]
    public void TestThePantheonsEyeIsOpen()
    {
        // From straight above, with a sheet of the backdrop's green laid over the floor: what shows of it is the eye,
        // 4.43 in radius less the 0.13 its bronze lining stands in, about the middle of the room.  A twentieth of a
        // meter to a pixel.
        const double Size = 0.05;
        Canvas above = RomeView("Pantheon",
        [
            "object Pantheon()",
            "disc { center [0, 0.2, 0]  normal [0, 1, 0]  radius 10  " +
            "material { pigment [0, 1, 0]  emission 1  ambient 0  diffuse 0  specular 0 } }"
        ], (0, 0, 0), (0, 1, 0), "[0, 0, 1]", Size, 240, 240);
        (double X, double Z)[] open = Enumerable.Range(0, above.Width * above.Height)
            .Select(k => (X: k % above.Width, Y: k / above.Width))
            .Where(pixel => IsTheBackdrop(above.GetPixel(pixel.X, pixel.Y)))
            .Select(pixel => ((pixel.X + 0.5 - 120) * Size, (120 - pixel.Y - 0.5) * Size))
            .ToArray();

        Assert.AreEqual(4.43 - 0.13, Math.Sqrt(open.Length * Size * Size / Math.PI), 0.06, "the eye's radius");
        Assert.AreEqual(0, open.Average(at => at.X), 0.05, "the eye's middle across");
        Assert.AreEqual(0, open.Average(at => at.Z), 0.05, "the eye's middle along");
    }

    [TestMethod]
    public void TestTheNoonSunFindsThePantheonsDoorOnApril21()
    {
        // From the middle of the room toward the door, nothing lit but by a sun 59.9 degrees up behind the camera: its
        // disc lies on the floor of the doorway, not on the floor before the shrines either side, nor on the attic.
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        double up = 59.9 * Math.PI / 180;
        string scene = Path.Combine(_directory, "noon.igl");

        File.WriteAllText(scene,
            "import 'rome' { Pantheon }\n" +
            "context { angles are degrees  scale ambient by 0  no gamma }\n" +
            "camera { location [0, 8, -10]  look at [0, 8, 21]  field of view 60 }\n" +
            "background [0, 0, 0]\n" +
            $"distant light {{ direction [0, {-Math.Sin(up):F6}, {Math.Cos(up):F6}]  color [1, 1, 1] }}\n" +
            "object Pantheon(0)\n");
        Assert.IsNull(Render(scene, 120, 120), "the Pantheon should build");

        Canvas noon = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        // What the camera sees at a place, 120 pixels taking in 60 degrees.
        double Light(double x, double y, double z)
        {
            double pixels = 60 / Math.Tan(Math.PI / 6) / (z + 10);

            return PatchAt(noon, (int) (60 + x * pixels), (int) (60 - (y - 8) * pixels), 3).Green;
        }

        Assert.IsTrue(Light(0, 0, 24) > 0.1, $"the floor of the doorway got {Light(0, 0, 24):F3}");
        Assert.IsTrue(Light(-9, 0, 17) < 0.01, $"the floor to the one side got {Light(-9, 0, 17):F3}");
        Assert.IsTrue(Light(9, 0, 17) < 0.01, $"the floor to the other side got {Light(9, 0, 17):F3}");
        Assert.IsTrue(Light(-9, 17.5, 19.8) < 0.01, $"the attic got {Light(-9, 17.5, 19.8):F3}");
    }

    [TestMethod]
    public void TestThePantheonOpensAlongItsAxis()
    {
        // Cut open and seen from behind, everything west of the axis but the floor is gone, and the rest stands as it
        // did.  A fifth of a meter to a pixel.
        const double Size = 0.2;
        Canvas behind = RomeView("PantheonToday", ["object PantheonToday(78, 1)"], (0, 24, 0), (0, 0, -1), "[0, 1, 0]",
            Size, 320, 240);
        // From the south looking north, east lies to the right.
        double[] standing = Enumerable.Range(0, behind.Width)
            .Where(x => Enumerable.Range(0, (int) ((24 - 2) / Size) + 120)
                .Any(y => !IsTheBackdrop(behind.GetPixel(x, y))))
            .Select(x => (x + 0.5 - behind.Width / 2.0) * Size)
            .ToArray();

        Assert.AreEqual(0, standing.Min(), 0.4, "how far west it reaches");
        Assert.AreEqual(28.8, standing.Max(), 0.8, "how far east it reaches");
    }

    [TestMethod]
    public void TestTheSquaresLampsLightIt()
    {
        // A white floor over the square seen from above, the only other light under it: dark until the lamps are on.
        // Half a meter to a pixel.
        Canvas Seen(params string[] lamps) => RomeView("PantheonSquareLights",
            ["plane { translate Y -1  material { pigment [1, 1, 1]  ambient 0  specular 0 } }", .. lamps], (0, 0, 80),
            (0, 1, 0), "[0, 0, 1]", 0.5, 160, 160, "[0, 1, 0]");
        Color Whole(Canvas picture) => PatchAt(picture, 80, 80, 121);

        Color off = Whole(Seen());
        Color on = Whole(Seen("object PantheonSquareLights()"));

        Assert.IsTrue(off.Red < 0.01, $"with no lamps the floor was {off}");
        Assert.IsTrue(on.Red > 0.01, $"with the lamps on, the floor was {on}");
        Assert.IsTrue(on.Red > on.Blue * 1.2, $"the lamps should be warm, and the floor was {on}");
    }

    /// <summary>
    /// A picture of things from the `athens` library, seen as <see cref="OrthographicView"/> sees them.
    /// </summary>
    private Canvas AthensView(string names, IEnumerable<string> things, (double X, double Y, double Z) at,
        (double X, double Y, double Z) back, string up, double size, int wide, int high, string light = "[-1, -2, -1]")
    {
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        return OrthographicView($"import 'athens' {{ {names} }}", things, at, back, up, size, wide, high, light);
    }

    [TestMethod]
    [DataRow("Parthenon")]
    [DataRow("ParthenonToday")]
    public void TestTheParthenonIsTheSizePenroseGives(string name)
    {
        // From the north, along a line a quarter of a meter under its floor: its upper step, 69.537 long.  From the
        // west, the same step, 30.889 across.  Two centimeters to a pixel.
        const double Size = 0.02;
        double Across((double, double, double) back, int wide)
        {
            Canvas picture = AthensView(name, [$"object {name}()"], (0, -0.25, 0), back, "[0, 1, 0]", Size, wide, 6);
            int[] stone = Enumerable.Range(0, picture.Width)
                .Where(x => !IsTheBackdrop(picture.GetPixel(x, picture.Height / 2)))
                .ToArray();

            return (stone[^1] + 1 - stone[0]) * Size;
        }

        Assert.AreEqual(69.537, Across((0, 0, 1), 3700), 0.08, "along its upper step");
        Assert.AreEqual(30.889, Across((-1, 0, 0), 1700), 0.08, "across its upper step");
    }

    [TestMethod]
    public void TestTheParthenonHasSeventeenColumnsASide()
    {
        // The columns by themselves from the north, five meters up: those of the two sides one behind another, and the
        // porches' behind the ends'.
        const double Size = 0.05;
        Canvas side = AthensView("PthColonnade", ["object PthColonnade()"], (0, 5, 0), (0, 0, 1), "[0, 1, 0]", Size,
            1500, 4);
        bool[] stone = Enumerable.Range(0, side.Width).Select(x => !IsTheBackdrop(side.GetPixel(x, 2))).ToArray();
        int columns = Enumerable.Range(1, stone.Length - 1).Count(x => stone[x] && !stone[x - 1]);

        Assert.AreEqual(17, columns);
    }

    [TestMethod]
    [DataRow("PthEastGroup")]
    [DataRow("PthWestGroup")]
    public void TestTheGablesGodsFitUnderTheirRoof(string group)
    {
        // From before it, a centimeter to a pixel: nobody through the slope of the gable, 3.47 high at its middle and
        // falling six in twenty-five, nor out past its corners.
        const double Size = 0.01;
        Canvas front = AthensView(group, [$"object {group}(1)"], (0, 1.75, 0), (0, 0, 1), "[0, 1, 0]", Size, 3000, 420);

        for (int x = 0; x < front.Width; x++)
        {
            int top = Enumerable.Range(0, front.Height).FirstOrDefault(y => !IsTheBackdrop(front.GetPixel(x, y)), -1);

            if (top < 0)
                continue;

            double across = Math.Abs((x + 0.5 - front.Width / 2.0) * Size);
            double reach = 1.75 + (front.Height / 2.0 - top) * Size;

            Assert.IsTrue(reach < 3.47 + 0.03 - 0.24 * across,
                $"{across:F2} from the middle something reached {reach:F2}");
        }
    }

    [TestMethod]
    public void TestAthenaStandsAsTallAsTheStatueDid()
    {
        // From before her, two centimeters to a pixel: her sandals on `y = 0`, and the top of her helmet's crests about
        // ten meters up -- the eleven and a half or so she is said to have stood, less her base.
        const double Size = 0.02;
        Canvas front = AthensView("AthenaParthenos", ["object AthenaParthenos()"], (0, 5, 0), (0, 0, 1), "[0, 1, 0]",
            Size, 500, 640);
        (int from, int to) = ColumnsOf(front.Width, Size, -0.9, 0.9);
        (_, _, double foot, double top) = ReachIn(front, from, to, Size);

        Assert.AreEqual(0, 5 + foot, 0.1, "her feet");
        Assert.AreEqual(9.9, 5 + top, 0.5, "the top of her crests");
    }

    [TestMethod]
    public void TestTheEasternDoorsOpenAndShut()
    {
        // From the east along its axis, a sheet of the backdrop's green standing in the great room: seen through the
        // doorway, and not when its doors are shut.
        Canvas Seen(int open) => AthensView("Parthenon",
        [
            $"object Parthenon({open})",
            "cube { scale [0.1, 6, 6]  translate [10, 6, 0]  " +
            "material { pigment [0, 1, 0]  emission 1  ambient 0  diffuse 0  specular 0 } }"
        ], (0, 4, 0), (1, 0, 0), "[0, 1, 0]", 0.05, 40, 60);

        Assert.IsTrue(IsTheBackdrop(Seen(1).GetPixel(20, 30)), "open, the doorway should show the room");
        Assert.IsFalse(IsTheBackdrop(Seen(0).GetPixel(20, 30)), "shut, it should not");
    }

    [TestMethod]
    public void TestTheRocksFloodlightsLightIt()
    {
        // A white wall standing where the south wall does, the only other light behind it: dark until the lamps are on.
        Canvas Seen(params string[] lamps) => AthensView("AcropolisFloodlights",
            ["cube { scale [80, 8, 0.5]  translate [50, -12, -44]  " +
             "material { pigment [1, 1, 1]  ambient 0  specular 0 } }", .. lamps], (50, -12, 0), (0, 0, -1), "[0, 1, 0]", 0.5, 120, 24, "[0, 0, -1]");

        Color off = PatchAt(Seen(), 60, 12, 9);
        Color on = PatchAt(Seen("object AcropolisFloodlights()"), 60, 12, 9);

        Assert.IsTrue(off.Red < 0.01, $"with no lamps the wall was {off}");
        Assert.IsTrue(on.Red > 0.05, $"floodlit, the wall was {on}");
        Assert.IsTrue(on.Red > on.Blue * 1.2, $"the lamps should be warm, and the wall was {on}");
    }

    /// <summary>
    /// A picture of things from the `new-york` or the `manhattan` library, seen as <see cref="OrthographicView"/> sees
    /// them.  Only the libraries those two draw on are copied beside the scene.
    /// </summary>
    private Canvas NewYorkView(string library, string names, IEnumerable<string> things,
        (double X, double Y, double Z) at, (double X, double Y, double Z) back, string up, double size, int wide,
        int high, string light = "[-1, -2, -1]")
    {
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        return OrthographicView($"import '{library}' {{ {names} }}", things, at, back, up, size, wide, high, light);
    }

    [TestMethod]
    [DataRow(0, 381.85, DisplayName = "1931, to the top of the mast")]
    [DataRow(1, 443.18, DisplayName = "today, to the antenna's tip")]
    public void TestTheEmpireStateBuildingIsAsTallAsItWasAndIs(int today, double tall)
    {
        // From Fifth Avenue, the last few meters of it, two centimeters to a pixel: 1,252.8 feet to the mast's top as
        // it was built, and 1,454 to the tip of the antenna that stands on it now.
        const double Size = 0.02;
        Canvas top = NewYorkView("new-york", "EmpireState", [$"object EmpireState({today})"], (0, tall - 2, 0),
            (1, 0, 0), "[0, 1, 0]", Size, 60, 400);
        (_, _, _, double reach) = ReachIn(top, 0, top.Width, Size);

        Assert.AreEqual(tall, tall - 2 + reach, 0.08);
    }

    [TestMethod]
    public void TestTheEmpireStateBuildingFillsItsLot()
    {
        // From above, a fifth of a meter to a pixel: 425 feet along 34th Street and 197 along Fifth Avenue, with a few
        // feet of shop fronts and canopies beyond.
        const double Size = 0.2;
        Canvas above = NewYorkView("new-york", "EmpireState", ["object EmpireState()"], (0, 300, 0), (0, 1, 0),
            "[0, 0, 1]", Size, 700, 380);
        (double left, double right, double bottom, double top) = ReachIn(above, 0, above.Width, Size);

        Assert.AreEqual(129.7 + 2.7, right - left, 1, "along 34th Street");
        Assert.AreEqual(60.2 + 7.6, top - bottom, 1, "along Fifth Avenue");
    }

    [TestMethod]
    public void TestTheGangStandsOnTheTopmostSteel()
    {
        // From the south, five centimeters to a pixel: the floor under the topmost is 236.6 up, and nobody on the
        // topmost, 240.2, reaches as high as two and a quarter meters over it.
        const double Size = 0.05;
        Canvas gang = NewYorkView("new-york", "EmpireStateGang", ["object EmpireStateGang(66)"], (0, 238, 0),
            (0, 0, -1), "[0, 1, 0]", Size, 1400, 300);
        (_, _, double bottom, double top) = ReachIn(gang, 0, gang.Width, Size);

        Assert.AreEqual(236.6, 238 + bottom, 0.15, "the lowest foot");
        Assert.IsTrue(238 + top is > 241.5 and < 242.5, $"the highest hand was {238 + top:F2} up");
    }

    [TestMethod]
    public void TestTheAirshipIsAsLongAndAsBroadAsTheLosAngeles()
    {
        // From her side, a tenth of a meter to a pixel: 658 feet 4 inches and the cone at her bow; and from ahead of
        // the cars and abaft the fins' tips, where nothing hangs from her, 90 feet 8 inches deep.
        const double Size = 0.1;
        Canvas side = NewYorkView("new-york", "LosAngelesAirship", ["object LosAngelesAirship()"], (0, 0, 0),
            (0, 0, 1), "[0, 1, 0]", Size, 2100, 400);
        (double left, double right, _, _) = ReachIn(side, 0, side.Width, Size);
        (int from, int to) = ColumnsOf(side.Width, Size, 24, 30);
        (_, _, double bottom, double top) = ReachIn(side, from, to, Size);

        Assert.AreEqual(200.7 + 1.1, right - left, 0.4, "her length");
        Assert.AreEqual(27.6, top - bottom, 0.5, "her depth");
    }

    [TestMethod]
    public void TestTheLobbysLampsLightItsFloor()
    {
        // A white floor where the hall's is: dark until its lamps are on.
        Canvas Seen(params string[] lamps) => NewYorkView("new-york", "EmpireStateLobbyLights",
            ["cube { scale [14, 0.1, 3.6]  translate [13.7, -0.1, 0]  " +
             "material { pigment [1, 1, 1]  ambient 0  specular 0 } }", .. lamps], (13.7, 0, 0), (0, 1, 0),
            "[0, 0, 1]", 0.2, 120, 30, "[0, 1, 0]");

        Color off = PatchAt(Seen(), 60, 15, 9);
        Color on = PatchAt(Seen("object EmpireStateLobbyLights()"), 60, 15, 9);

        Assert.IsTrue(off.Red < 0.01, $"with no lamps the floor was {off}");
        Assert.IsTrue(on.Red > 0.03, $"with the lamps on, the floor was {on}");
    }

    [TestMethod]
    public void TestTheCityLeavesRoomForTheEmpireStateBuilding()
    {
        // From above, half a meter to a pixel: nothing of either city's stands on the lot but its neighbor to the west.
        Canvas lot = NewYorkView("manhattan", "NyOld, NyNew, NyInfill, NyLost",
            ["object NyOld(0)", "object NyNew(0)", "object NyInfill()", "object NyLost()"], (0, 600, 0), (0, 1, 0),
            "[0, 0, 1]", 0.5, 252, 116);

        for (int x = 0; x < lot.Width; x++)
        for (int y = 0; y < lot.Height; y++)
            Assert.IsTrue(IsTheBackdrop(lot.GetPixel(x, y)), $"something stands on the lot at pixel {x}, {y}");
    }

    [TestMethod]
    [DataRow("ChryslerBuilding()", DisplayName = "finished")]
    [DataRow("ChryslerRising(1)", DisplayName = "going up, its spire in place")]
    public void TestTheChryslerBuildingIsAsTallAsItWas(string building)
    {
        // From Lexington Avenue, the last few meters of it, two centimeters to a pixel: 1,046 feet to the needle's
        // tip, its last few centimeters too thin to see.
        const double Size = 0.02;
        const double Tall = 1046 * 0.3048;
        string name = building[..building.IndexOf('(')];
        Canvas top = NewYorkView("new-york", name, [$"object {building}"], (0, Tall - 2, 0), (-1, 0, 0), "[0, 1, 0]",
            Size, 40, 300);
        (_, _, _, double reach) = ReachIn(top, 0, top.Width, Size);

        Assert.AreEqual(Tall, Tall - 2 + reach, 0.25);
    }

    [TestMethod]
    public void TestTheChryslerBuildingFillsTheLotTheCityLeavesIt()
    {
        // From above, a fifth of a meter to a pixel, about its tower's middle: the detailed building, and the plain one
        // the city stands on the same lot unless told not to, whose outline is the city's survey.
        const double Size = 0.2;
        const string Names = "ChryslerBuilding }\nimport 'manhattan' { NyChryslerWalls";
        Canvas detailed = NewYorkView("new-york", Names, ["object ChryslerBuilding()"], (0, 500, 0), (0, 1, 0),
            "[0, 0, 1]", Size, 360, 360);
        Canvas plain = NewYorkView("new-york", Names,
            ["object NyChryslerWalls() { translate [-592.05, 0, -732.35] }"], (0, 500, 0), (0, 1, 0), "[0, 0, 1]",
            Size, 360, 360);
        (double left, double right, double bottom, double top) = ReachIn(detailed, 0, detailed.Width, Size);
        (double west, double east, double south, double north) = ReachIn(plain, 0, plain.Width, Size);

        Assert.AreEqual(west, left, 0.8, "its west side");
        Assert.AreEqual(east, right, 0.8, "its east side");
        Assert.AreEqual(south, bottom, 0.8, "its south side");
        Assert.AreEqual(north, top, 0.8, "its north side");
    }

    [TestMethod]
    public void TestTheCityLeavesRoomForTheChryslerBuilding()
    {
        // From above, half a meter to a pixel: nothing of either city's stands under the tower or the wings.
        Canvas lot = NewYorkView("manhattan", "NyOld, NyNew, NyInfill, NyLost, NyRoofs, NyCrownsOf1931",
            ["object NyOld(0)", "object NyNew(0)", "object NyInfill()", "object NyLost()", "object NyRoofs()",
             "object NyCrownsOf1931()"], (589, 600, 732), (0, 1, 0), "[0, 0, 1]", 0.5, 92, 110);

        for (int x = 0; x < lot.Width; x++)
        for (int y = 0; y < lot.Height; y++)
            Assert.IsTrue(IsTheBackdrop(lot.GetPixel(x, y)), $"something stands on the lot at pixel {x}, {y}");
    }

    [TestMethod]
    [DataRow("manhattan", "NyChryslerCrown", "object NyChryslerCrown(1) { translate [-592.05, 0, -732.35] }",
        DisplayName = "the city's")]
    [DataRow("new-york", "ChryslerBuilding", "object ChryslerBuilding(0, 1) { translate Y -2.74 }",
        DisplayName = "the detailed one's")]
    public void TestTheChryslersCrownIsLitByItsTriangles(string library, string name, string crown)
    {
        // From Lexington Avenue, a quarter of a meter to a pixel, the only lamp behind it: each stage of the crown shows
        // bright windows either side of its middle.  The city's were once laid out by degrees taken for radians.
        const double Size = 0.25;
        Canvas seen = NewYorkView(library, name, [crown], (0, 247, 0), (-1, 0, 0), "[0, 1, 0]", Size, 100, 160,
            "[-1, 0, 0]");
        int Lit(int from, int to) => Enumerable.Range(from, to - from)
            .Sum(x => Enumerable.Range(0, seen.Height).Count(y => seen.GetPixel(x, y).Red > 0.6));
        int left = Lit(0, 50);
        int right = Lit(50, 100);

        Assert.IsTrue(left > 60, $"{left} pixels of the left half were lit");
        Assert.AreEqual(1, left / (double) right, 0.15, "the two halves should be alike");
    }

    [TestMethod]
    public void TestTheRiggersStandOnTheChryslersPlatform()
    {
        // From the south, five centimeters to a pixel: the platform is 886.3 feet up, and one of the riggers rides the
        // spire over it.
        const double Size = 0.05;
        Canvas gang = NewYorkView("new-york", "ChryslerGang", ["object ChryslerGang(0.7)"], (0, 276, 0), (0, 0, -1),
            "[0, 1, 0]", Size, 240, 420);
        (_, _, double bottom, double top) = ReachIn(gang, 0, gang.Width, Size);

        Assert.AreEqual(886.35 * 0.3048 - 0.44, 276 + bottom, 0.25, "the lowest foot, of the one who sits");
        Assert.AreEqual((711 + 162 * 0.7 + 96) * 0.3048 + 1.75, 276 + top, 0.25, "the highest head");
    }

    [TestMethod]
    public void TestThePhotographerKneelsOnTheGround()
    {
        // From the side, a centimeter to a pixel.
        const double Size = 0.01;
        Canvas seen = NewYorkView("new-york", "PhotographerOf1931", ["object PhotographerOf1931()"], (0, 0.7, 0), (1, 0, 0),
            "[0, 1, 0]", Size, 160, 160);
        (_, _, double bottom, double top) = ReachIn(seen, 0, seen.Width, Size);

        Assert.AreEqual(0, 0.7 + bottom, 0.03, "the lowest of them");
        Assert.AreEqual(1.3, 0.7 + top, 0.1, "the top of the hat");
    }

    [TestMethod]
    public void TestTheChryslerLobbysLampsLightItsFloor()
    {
        // A white floor where the lobby's is: dark until its lamps are on, and then warm.
        Canvas Seen(params string[] lamps) => NewYorkView("new-york", "ChryslerLobbyLights",
            ["cube { scale [12, 0.1, 14]  translate [-14, -0.1, 0]  " +
             "material { pigment [1, 1, 1]  ambient 0  specular 0 } }", .. lamps], (-14, 0, 0), (0, 1, 0),
            "[0, 0, 1]", 0.2, 100, 120, "[0, 1, 0]");

        Color off = PatchAt(Seen(), 50, 60, 9);
        Color on = PatchAt(Seen("object ChryslerLobbyLights()"), 50, 60, 9);

        Assert.IsTrue(off.Red < 0.01, $"with no lamps the floor was {off}");
        Assert.IsTrue(on.Red > 0.03 && on.Red > on.Blue * 1.3, $"with the lamps on, the floor was {on}");
    }

    [TestMethod]
    public void TestTheChryslerBuildingsNeedleIsAsHighAsItWas()
    {
        // From Fifth Avenue, two centimeters to a pixel: 1,046 feet over a street 2.7 meters below this one.  Its last
        // half meter is too thin to see.
        const double Size = 0.02;
        Canvas tip = NewYorkView("manhattan", "NyChryslerCrown", ["object NyChryslerCrown()"], (592.05, 314, 732.35),
            (1, 0, 0), "[0, 1, 0]", Size, 60, 300);
        (_, _, _, double reach) = ReachIn(tip, 0, tip.Width, Size);

        Assert.AreEqual(1046 * 0.3048 - 2.74, 314 + reach, 0.6);
    }

    [TestMethod]
    public void TestNothingStoodTallerThanTheChryslerBuildingInTheCityOf1931()
    {
        // From beyond the Battery, two and a half meters to a pixel, too coarse to see the needle, but not the crown
        // that holds it up, 592 east of the Empire State Building's middle.  Until the towers built since on old
        // buildings' lots were told from them, one of 435 meters stood on 57th Street.
        const double Size = 2.5;
        Canvas skyline = NewYorkView("manhattan",
            "NyOld, NyInfill, NyLost, NyCrownsOf1931, NyChryslerWalls, NyChryslerCrown, NyRoofs",
            ["object NyOld(0)", "object NyInfill()", "object NyLost()", "object NyCrownsOf1931()",
             "object NyChryslerWalls()", "object NyChryslerCrown()", "object NyRoofs()"],
            (0, 300, -12000), (0, 0, -1), "[0, 1, 0]", Size, 1600, 120);
        (_, _, _, double top) = ReachIn(skyline, 0, skyline.Width, Size);
        int row = (int) Math.Round(skyline.Height / 2.0 - top / Size);
        int[] highest = Enumerable.Range(0, skyline.Width)
            .Where(x => !IsTheBackdrop(skyline.GetPixel(x, row)))
            .ToArray();

        Assert.IsTrue(300 + top is > 270 and < 317, $"the highest thing in the city was {300 + top:F1} up");
        Assert.AreEqual(592, (highest.Average() + 0.5 - skyline.Width / 2.0) * Size, 5, "and it stood elsewhere");
    }

    [TestMethod]
    public void TestTheTowerBesideTheBrooklynBridgeIsNotInTheCityOf1931()
    {
        // From New Jersey, over the roofs and between the Woolworth Building's place and the Municipal Building's: the
        // telephone company's tower of the 1970s, 165 meters tall, stands on a lot the city's records date 1912.
        Canvas Seen(string city) => NewYorkView("manhattan", city, [$"object {city}(0)"], (600, 135, -4287), (-1, 0, 0),
            "[0, 1, 0]", 1, 40, 40);
        Canvas then = Seen("NyOld");
        Canvas since = Seen("NyNew");

        for (int x = 0; x < then.Width; x++)
        for (int y = 0; y < then.Height; y++)
            Assert.IsTrue(IsTheBackdrop(then.GetPixel(x, y)), $"something stood there in 1931, at pixel {x}, {y}");

        Assert.IsFalse(IsTheBackdrop(since.GetPixel(20, 20)), "the tower stands there now");
    }

    [TestMethod]
    public void TestTheBlocksOf1931AreBuiltUp()
    {
        // From above, a meter to a pixel.  The Public Library was opened in 1911, though the city's records date it
        // 1940; and the block from Madison Avenue to Park, 36th Street to 37th, whose buildings have mostly gone since,
        // was no empty lot: when only the largest roof of each later building was filled, much of it was left bare.
        Canvas Seen(double x, double z, int width, int height, params string[] parts) => NewYorkView("manhattan",
            string.Join(", ", parts), [.. parts.Select(part => $"object {part}(0)")], (x, 600, z), (0, 1, 0),
            "[0, 0, 1]", 1, width, height);
        static double BuiltUp(Canvas seen) => Enumerable.Range(0, seen.Width * seen.Height)
            .Count(at => !IsTheBackdrop(seen.GetPixel(at % seen.Width, at / seen.Width))) /
            (double) (seen.Width * seen.Height);

        double library = BuiltUp(Seen(-1, 603, 60, 80, "NyOld"));
        double block = BuiltUp(Seen(310, 176, 122, 70, "NyOld", "NyInfill"));

        Assert.IsTrue(library > 0.9, $"{library:P0} of the Public Library's ground was built on");
        Assert.IsTrue(block > 0.55, $"{block:P0} of the block was built on");
    }

    [TestMethod]
    [DataRow(455.6, -5012.6, 253, 276.7, DisplayName = "40 Wall Street's")]
    [DataRow(275.7, -4424.9, 226, 236.2, DisplayName = "the Woolworth Building's")]
    public void TestTheSpiresDowntownStandOnTheirTowers(double x, double z, double from, double to)
    {
        // From the south, a quarter of a meter to a pixel, the spire and the ten meters under it.  Placed by the slant
        // of the streets downtown rather than the city's, 40 Wall Street's hung in the air over Brooklyn.
        const double Size = 0.25;
        double bottom = from - 10;
        int high = (int) ((to - 2 - bottom) / Size);
        Canvas seen = NewYorkView("manhattan", "NyOld, NyCrownsOf1931", ["object NyOld(0)", "object NyCrownsOf1931(0)"],
            (x, bottom + high * Size / 2, z), (0, 0, -1), "[0, 1, 0]", Size, 9, high);

        for (int y = 0; y < seen.Height; y++)
            Assert.IsTrue(Enumerable.Range(0, seen.Width).Any(at => !IsTheBackdrop(seen.GetPixel(at, y))),
                $"nothing stands {to - 2 - (y + 0.5) * Size:F1} up");
    }

    [TestMethod]
    public void TestTheHudsonRanWhereBatteryParkCityStandsIn1931()
    {
        // From above, two meters to a pixel: the river there was not filled in until the 1970s.
        Canvas river = NewYorkView("manhattan", "NyOld, NyInfill, NyLost",
            ["object NyOld(0)", "object NyInfill()", "object NyLost()"], (-430, 600, -4600), (0, 1, 0), "[0, 0, 1]", 2,
            80, 200);

        for (int x = 0; x < river.Width; x++)
        for (int y = 0; y < river.Height; y++)
            Assert.IsTrue(IsTheBackdrop(river.GetPixel(x, y)), $"a building stands in the river at pixel {x}, {y}");
    }

    [TestMethod]
    public void TestLibertyStandsOnHerFort()
    {
        // From the south, half a meter to a pixel: 93 meters from the island to the torch, over the middle of the
        // star-shaped fort.  The city's records give the fort as a block as tall as her pedestal.
        const double Size = 0.5;
        Canvas seen = NewYorkView("manhattan", "NyLiberty, NyFortWood", ["object NyLiberty()", "object NyFortWood()"],
            (-1170, 30, -8163), (0, 0, -1), "[0, 1, 0]", Size, 260, 240);
        (double left, double right, _, double top) = ReachIn(seen, 0, seen.Width, Size);
        int row = (int) Math.Round(seen.Height / 2.0 - top / Size) + 1;
        double torch = Enumerable.Range(0, seen.Width)
            .Where(x => !IsTheBackdrop(seen.GetPixel(x, row)))
            .Average();

        Assert.AreEqual(93, 30 + top + 12, 2, "from the island to the torch");
        Assert.AreEqual(95, right - left, 2, "the fort from point to point");
        Assert.AreEqual(seen.Width / 2.0, torch, 16, "the torch stands over the fort's middle");
    }

    [TestMethod]
    public void TestRiversideChurchIsAsTallAsItWasBuilt()
    {
        // From the south, a quarter of a meter to a pixel: 392 feet, over a hill 22 meters above 34th Street.  Its spire's
        // last few meters are too thin for the city's records.
        const double Size = 0.25;
        Canvas tower = NewYorkView("upper-manhattan", "NyUpOld", ["object NyUpOld(0)"], (-1736, 130, 7105), (0, 0, -1),
            "[0, 1, 0]", Size, 160, 160);
        (_, _, _, double top) = ReachIn(tower, 0, tower.Width, Size);

        Assert.AreEqual(392 * 0.3048 + 22, 130 + top, 3);
    }

    [TestMethod]
    public void TestTheTowerOverTheVictoriaTheaterIsNotInTheCityOf1931()
    {
        // From the north, over 125th Street: a hundred meters tall, on a lot the city's records date 1917.
        Canvas Seen(string city) => NewYorkView("upper-manhattan", city, [$"object {city}(0)"], (-626, 75, 7457),
            (0, 0, 1), "[0, 1, 0]", 1, 16, 20);
        Canvas then = Seen("NyUpOld");
        Canvas since = Seen("NyUpNew");

        for (int x = 0; x < then.Width; x++)
        for (int y = 0; y < then.Height; y++)
            Assert.IsTrue(IsTheBackdrop(then.GetPixel(x, y)), $"something stood there in 1931, at pixel {x}, {y}");

        Assert.IsFalse(IsTheBackdrop(since.GetPixel(8, 10)), "the tower stands there now");
    }

    [TestMethod]
    public void TestCentralParksLakesShowAmongItsTrees()
    {
        // From above, four meters to a pixel: water at the Lake's middle and all over the Reservoir, with no hill of the
        // park's ground, nor any tree, standing up through it.
        const int Wide = 220, High = 1060;
        Canvas park = NewYorkView("upper-manhattan", "CentralPark", ["object CentralPark(1)"], (-412, 300, 3303),
            (0, 1, 0), "[0, 0, 1]", 4, Wide, High);

        foreach ((double x, double z) in new (double, double)[]
                 { (-492, 3223), (-276, 4575), (-500, 4560), (-150, 4400), (-120, 4850), (-60, 4600) })
        {
            Color water = PatchAt(park, Wide / 2 + (int) ((x + 412) / 4), High / 2 - (int) ((z - 3303) / 4), 3);

            Assert.IsTrue(water.Green > water.Red * 1.5 && water.Blue > water.Red,
                $"at {x}, {z} there was {water} rather than water");
        }
    }

    [TestMethod]
    public void TestRooseveltIslandIsNotLitAsTheStreetsAre()
    {
        // From above, four meters to a pixel, a strip from Park Avenue across the river to the island's grassy south
        // end, after nightfall.  Laid with the streets it glowed from end to end as brightly as they do, 0.10; it is
        // 0.03 now, where one in four of the places among the streets is over 0.09.
        const double Size = 4;
        const int Wide = 340, High = 10;
        Canvas strip = NewYorkView("manhattan", "Manhattan", ["object Manhattan(1, 1, 0)"], (1160, 600, 1290),
            (0, 1, 0), "[0, 0, 1]", Size, Wide, High);
        double[] RedBetween(double west, double east) => Enumerable.Range(0, Wide)
            .Where(x => 1160 + (x + 0.5 - Wide / 2.0) * Size is var place && place > west && place < east)
            .SelectMany(x => Enumerable.Range(0, High).Select(y => strip.GetPixel(x, y).Red))
            .Order()
            .ToArray();
        double[] island = RedBetween(1735, 1775);
        double[] streets = RedBetween(490, 1200);

        double alight = streets[streets.Length * 3 / 4], middle = island[island.Length / 2];

        Assert.IsTrue(alight > 0.07, $"the streets should be alight, and were {alight:F3}");
        Assert.IsTrue(middle < alight / 2, $"the island was {middle:F3} bright, and the streets {alight:F3}");
        Assert.IsTrue(island[0] > 0.01, "the island should be there");
    }

    [TestMethod]
    public void TestTheIslandsTwoHalvesMeet()
    {
        // From above, four meters to a pixel, over the line where one library's ground ends and the other's begins: no
        // gap shows between them from the Hudson's shore to the East River's.
        Canvas seam = NewYorkView("manhattan",
            "NyManhattanGround }\nimport 'upper-manhattan' { NyUptownStreets, NyUptownGreen, CentralPark",
            ["object NyManhattanGround()", "object NyUptownStreets()", "object NyUptownGreen()", "object CentralPark()"],
            (-200, 600, 2200), (0, 1, 0), "[0, 0, 1]", 4, 600, 400);
        int bare = Enumerable.Range(0, seam.Width * seam.Height)
            .Count(at => IsTheBackdrop(seam.GetPixel(at % seam.Width, at / seam.Width)));

        Assert.IsTrue(bare < seam.Width * seam.Height / 1000, $"{bare} places showed no ground");
    }

    [TestMethod]
    public void TestTheQueensboroBridgeSpansTheEastRiver()
    {
        // From the south, a meter to a pixel: 109 meters from the water to its finials, and 1,135 from anchorage to
        // anchorage, with the ways up to it on either shore.
        Canvas bridge = NewYorkView("upper-manhattan", "NyQueensboro", ["object NyQueensboro()"], (1900, 40, 2100),
            (0, 0, -1), "[0, 1, 0]", 1, 2400, 160);
        (double left, double right, _, double top) = ReachIn(bridge, 0, bridge.Width, 1);

        Assert.AreEqual(109 - 15.24, 40 + top, 1.5);
        Assert.IsTrue(right - left > 1135, $"it was {right - left:F0} meters long");
    }

    /// <summary>
    /// A picture of things from the `paris` or the `central-paris` library, seen as <see cref="OrthographicView"/> sees
    /// them.
    /// </summary>
    private Canvas ParisView(string library, string names, IEnumerable<string> things,
        (double X, double Y, double Z) at, (double X, double Y, double Z) back, string up, double size, int wide,
        int high, string light = "[1, -2, 1]")
    {
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        return OrthographicView($"import '{library}' {{ {names} }}", things, at, back, up, size, wide, high, light);
    }

    [TestMethod]
    [DataRow(1, 96, DisplayName = "Viollet-le-Duc's, as it was raised again")]
    [DataRow(0, 80.5, DisplayName = "the first, as the Monographie draws it")]
    public void TestNotreDamesSpireIsAsTallAsItIsAndWas(int today, double tall)
    {
        // From the south, over the crossing, a twentieth of a meter to a pixel.
        const double Size = 0.05;
        Canvas spire = ParisView("paris", "NotreDame", [$"object NotreDame({today})"], (0, tall - 8, 0), (0, 0, -1),
            "[0, 1, 0]", Size, 80, 400);
        (_, _, _, double top) = ReachIn(spire, 0, spire.Width, Size);

        Assert.AreEqual(tall, tall - 8 + top, 1);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(0)]
    public void TestNotreDamesFrontIsTheSizeTheMonographieDraws(int today)
    {
        // From the west, a tenth of a meter to a pixel: 49.2 meters across with the buttresses at its sides, as plate
        // 26 has it, and its two towers as tall as each other, with the sky between them.
        const double Size = 0.1;
        Canvas front = ParisView("paris", "NdWestEnd", [$"object NdWestEnd({today}, 0)"], (-69, 40, 0), (-1, 0, 0),
            "[0, 1, 0]", Size, 600, 900);
        bool Stands(double across, double high) => !IsTheBackdrop(front.GetPixel(
            (int) (front.Width / 2.0 + across / Size), (int) (front.Height / 2.0 - (high - 40) / Size)));
        double[] wall = Enumerable.Range(-290, 580).Select(at => at * Size).Where(at => Stands(at, 24)).ToArray();

        Assert.AreEqual(49.2, wall.Max() - wall.Min(), 0.7, "across its front");

        foreach (int side in new[] { -1, 1 })
        {
            double top = Enumerable.Range(500, 340)
                .Select(at => at * Size)
                .Where(high => Stands(side * 13.5, high))
                .Max();

            Assert.AreEqual(67.2, top, 1, $"the top of the tower on side {side}");
        }

        Assert.IsFalse(Stands(0, 55), "there should be sky between the towers");
    }

    [TestMethod]
    public void TestNotreDamesVaultIsThirtyThreeMetersUp()
    {
        // From the floor of the nave looking up, a sheet of the backdrop's green hung just under the vault and then
        // just over it: seen, and then not.
        Canvas Seen(double high) => ParisView("paris", "NdNaveVault",
        [
            "object NdNaveVault()",
            $"cube {{ scale [5, 0.01, 5]  translate [-30, {high}, 0]  " +
            "material { pigment [0, 1, 0]  emission 1  ambient 0  diffuse 0  specular 0 } }"
        ], (-30, 10, 0), (0, -1, 0), "[1, 0, 0]", 0.1, 20, 20);

        Assert.IsTrue(IsTheBackdrop(Seen(31).GetPixel(10, 10)), "a sheet at 31 meters should hang under the vault");
        Assert.IsFalse(IsTheBackdrop(Seen(34.5).GetPixel(10, 10)), "a sheet at 34.5 meters should lie over it");
    }

    [TestMethod]
    public void TestThePortalsWerePaintedAndAreNot()
    {
        // From the west, over the middle door: how far from gray what is carved there is, then and now.
        double Color(int paint)
        {
            Canvas portal = ParisView("paris", "NdWestEnd", [$"object NdWestEnd(1, {paint})"], (-69, 9, 0), (-1, 0, 0),
                "[0, 1, 0]", 0.1, 90, 80);

            return Enumerable.Range(0, portal.Width * portal.Height)
                .Select(at => portal.GetPixel(at % portal.Width, at / portal.Width))
                .Where(pixel => !IsTheBackdrop(pixel))
                .Average(pixel => Math.Max(pixel.Red, Math.Max(pixel.Green, pixel.Blue)) -
                                  Math.Min(pixel.Red, Math.Min(pixel.Green, pixel.Blue)));
        }

        double bare = Color(0), painted = Color(1);

        Assert.IsTrue(painted > bare * 1.5, $"painted it was {painted:F3} from gray, and bare {bare:F3}");
    }

    [TestMethod]
    public void TestTheSouthRoseColorsTheFloor()
    {
        // The south transept by itself under a winter noon's sun, and no other light: the rose lands past its open end,
        // on a white floor seen from above, an eighth of a meter to a pixel.
        Canvas floor = ParisView("paris", "NdArm, NdGlassBlue, NdGlassRed",
        [
            "object NdArm(-1, 1, NdGlassBlue, NdGlassRed, 12, 1)",
            "plane { material { pigment [1, 1, 1]  ambient 0  specular 0 } }"
        ], (0, 0, 16), (0, 1, 0), "[0, 0, 1]", 0.125, 104, 104, "[0, -0.552, 0.834]");
        Color[] pixels = Enumerable.Range(0, floor.Width * floor.Height)
            .Select(at => floor.GetPixel(at % floor.Width, at / floor.Width))
            .ToArray();
        int red = pixels.Count(pixel => pixel.Red > 0.03 && pixel.Red > 3 * pixel.Blue);
        int blue = pixels.Count(pixel => pixel.Blue > 0.03 && pixel.Blue > 2 * pixel.Red);
        int dark = pixels.Count(pixel => pixel.Red + pixel.Green + pixel.Blue < 0.02);

        Assert.IsTrue(red > pixels.Length / 50, $"{red} places of {pixels.Length} were red");
        Assert.IsTrue(blue > pixels.Length / 50, $"{blue} places of {pixels.Length} were blue");
        Assert.IsTrue(dark > pixels.Length / 10, $"{dark} places of {pixels.Length} lay in the tracery's shadow");
    }

    [TestMethod]
    public void TestTheChoirsCandlesLightItsFloor()
    {
        // The choir of 1350 by itself from above, the only other light under it: dark until its candles are lit.
        Canvas Seen(int lit) => ParisView("paris", "NotreDameChoirOf1350",
            ["plane { translate Y 0.6  material { pigment [1, 1, 1]  ambient 0  specular 0 } }",
             $"object NotreDameChoirOf1350({lit})"], (24, 0.6, 0), (0, 1, 0), "[0, 0, 1]", 0.1, 120, 60, "[0, 1, 0]");

        Color off = PatchAt(Seen(0), 60, 30, 31), on = PatchAt(Seen(1), 60, 30, 31);

        Assert.IsTrue(off.Red < 0.02, $"with no candle lit the floor was {off}");
        Assert.IsTrue(on.Red > 0.05, $"with its candles lit, the floor was {on}");
        Assert.IsTrue(on.Red > on.Blue * 1.5, $"candles are warm, and the floor was {on}");
    }

    [TestMethod]
    [DataRow("NotreDameSquare")]
    [DataRow("NotreDameSquareOf1350")]
    public void TestTheSquaresLieBeforeTheFront(string square)
    {
        // From above, half a meter to a pixel: nothing of either square's reaches past the front and into the nave.
        Canvas above = ParisView("paris", square, [$"object {square}(60)"], (-35, 200, 0), (0, 1, 0), "[0, 0, 1]", 0.5,
            60, 40);

        for (int x = 0; x < above.Width; x++)
        for (int y = 0; y < above.Height; y++)
            Assert.IsTrue(IsTheBackdrop(above.GetPixel(x, y)), $"something stands in the nave at pixel {x}, {y}");
    }

    [TestMethod]
    public void TestTheCityLeavesRoomForNotreDame()
    {
        // From above, half a meter to a pixel: no building and no tree of the city's stands where the cathedral does.
        Canvas lot = ParisView("central-paris", "PaNear, PaTreesNear",
            ["object PaNear(0)", "object PaTreesNear('summer')"], (-6, 300, 0), (0, 1, 0), "[0, 0, 1]", 0.5, 236, 68);

        for (int x = 0; x < lot.Width; x++)
        for (int y = 0; y < lot.Height; y++)
            Assert.IsTrue(IsTheBackdrop(lot.GetPixel(x, y)), $"something stands on it at pixel {x}, {y}");
    }

    [TestMethod]
    public void TestTheSainteChapelleStandsUnderItsSpire()
    {
        // From the south, where the chapel is by its latitude and longitude: its spire's tip 75 meters over the ground,
        // on the chapel's own roof.
        Canvas chapel = ParisView("central-paris", "PaNear, PaChapelSpire, PaChapelPlace",
            ["object PaNear(0)", "object PaChapelSpire(37) { translate PaChapelPlace }"], (-443.2, 50, 82.3),
            (0, 0, -1), "[0, 1, 0]", 0.1, 200, 600);
        (double left, double right, _, double top) = ReachIn(chapel, 0, chapel.Width, 0.1);

        Assert.AreEqual(75, 50 + top, 1.5, "its tip");
        Assert.IsTrue(right - left > 15, "a roof should stand under it");

        // And nothing but the sky either side of it halfway up.
        int row = (int) (300 - (60 - 50) / 0.1);
        int[] stone = Enumerable.Range(0, chapel.Width).Where(x => !IsTheBackdrop(chapel.GetPixel(x, row))).ToArray();

        Assert.IsTrue(stone.Length is > 2 and < 40, $"{stone.Length} pixels of spire at sixty meters");
        Assert.AreEqual(0, (stone.Average() - 99.5) * 0.1, 4, "it should stand over the chapel");
    }

    [TestMethod]
    public void TestNoWallOfTheCitysIsCutThroughAWindow()
    {
        // Every wall's rows of windows stand at the middles of its stories, counted from nought: none may end among
        // them, nor at the very sills, or a line of lit slivers runs along under the eaves.
        string text = File.ReadAllText(Shipped.Single(path => Path.GetFileName(path) == "central-paris.igl"));
        List<double> tops = [];
        int walls = 0;

        foreach (Match match in Regex.Matches(text,
                     @"object PaW\('[^']*',\s*(?<top>[-\d.]+)|material PaBlind|" +
                     @"material PaStyle\(\d+, [\d.]+, (?<story>[\d.]+), [\d.]+, (?<tall>[\d.]+), lit\)"))
        {
            if (match.Groups["top"].Success)
                tops.Add(double.Parse(match.Groups["top"].Value, CultureInfo.InvariantCulture));
            else
            {
                if (match.Groups["story"].Success)
                {
                    double story = double.Parse(match.Groups["story"].Value, CultureInfo.InvariantCulture);
                    double tall = double.Parse(match.Groups["tall"].Value, CultureInfo.InvariantCulture);

                    foreach (double top in tops)
                    {
                        double over = top / story - Math.Floor(top / story);

                        Assert.IsFalse(Math.Abs(over - 0.5) * story < tall / 2 * story + 0.10,
                            $"a wall {top} meters up ends {over:F2} of the way up a story of {story}");
                    }

                    walls += tops.Count;
                }

                tops.Clear();
            }
        }

        Assert.IsTrue(walls > 15000, $"only {walls} walls with windows were found");
    }

    [TestMethod]
    public void TestTheCitysDormersLookOutOverTheStreet()
    {
        // A front on the right bank from the south, five centimeters to a pixel, its walls dark and its dormers with
        // their lamps lit, two of those wholly in view having somebody at home.  Turned about, they showed blank backs.
        Canvas roof = ParisView("central-paris", "PaNearBlocks, PaNearDormers",
            ["object PaNearBlocks(0)", "object PaNearDormers(1)"], (-287, 24, 75), (0, 0, -1), "[0, 1, 0]", 0.05, 400,
            80);
        int lit = Enumerable.Range(0, roof.Width * roof.Height)
            .Select(at => roof.GetPixel(at % roof.Width, at / roof.Width))
            .Count(pixel => pixel.Red > 0.9 && pixel.Blue < pixel.Red * 0.8 && !IsTheBackdrop(pixel));

        // Each is a meter across and a little taller, less its bars.
        Assert.IsTrue(lit > 2 * 350, $"{lit} pixels of lit window");
    }

    [TestMethod]
    [DataRow("NdArcade", "2.88, 11.4", new[] { 0, 9.5, -1.5, 7.6, 1.5, 7.6 }, DisplayName = "the nave's arcade")]
    [DataRow("NdTribune", "", new[] { 0, 17.3, -1.47, 16.9, 1.47, 16.9 }, DisplayName = "its triforium")]
    [DataRow("NdChoirTribune", "", new[] { -1.04, 16.6, 1.04, 16.6 }, DisplayName = "the choir's triforium")]
    public void TestNotreDamesArchesStandOpen(string wall, string numbers, double[] places)
    {
        // From the nave, square to the wall and a fiftieth of a meter to a pixel: nothing in the heads of its arches.
        // An arch's inner order is two arcs about one opening, and with one of them drawn the wrong way round it was a
        // slab across it.
        const double Size = 0.02;
        const double Middle = 13;
        Canvas seen = ParisView("paris", wall, [$"object {wall}({numbers})"], (0, Middle, 0), (0, 0, -1), "[0, 1, 0]",
            Size, 300, 900);

        for (int i = 0; i < places.Length; i += 2)
        {
            int x = (int) (seen.Width / 2.0 + places[i] / Size);
            int y = (int) (seen.Height / 2.0 - (places[i + 1] - Middle) / Size);

            Assert.IsTrue(IsTheBackdrop(seen.GetPixel(x, y)), $"something stands at {places[i]}, {places[i + 1]}");
        }
    }

    [TestMethod]
    [DataRow(-50, 0, DisplayName = "the nave, by the towers")]
    [DataRow(0, 17, DisplayName = "the transept's north arm")]
    [DataRow(12, -9.5, DisplayName = "the choir's south aisle, by the transept")]
    [DataRow(48.5, 0.5, DisplayName = "the turn of the ambulatory")]
    public void TestNotreDameIsClosedAllRound(double x, double z)
    {
        // Every way from one place in it, with no light in it and a green sky: glass takes some of the green, so
        // whatever shows the whole of it is a hole.  The choir's first bays had no end to them, nor the transept's
        // blind arches a wall behind, and the sky's light came in.
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene,
            "import 'paris' { NotreDameInside }\n" +
            "context { angles are degrees  no gamma }\n" +
            $"spherical camera {{ location [{x}, 1.7, {z}]  look at [{x + 5}, 1.7, {z}] }}\n" +
            "background [0, 1, 0]\n" +
            "object NotreDameInside()\n");

        Assert.IsNull(Render(scene, 400, 200), "the cathedral should build");

        Canvas seen = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int holes = 0, glass = 0;

        for (int row = 0; row < seen.Height; row++)
        for (int column = 0; column < seen.Width; column++)
        {
            Color color = seen.GetPixel(column, row);

            if (color.Green >= 1 && color.Red <= 0 && color.Blue <= 0)
                holes++;
            else if (color.Green > 0)
                glass++;
        }

        Assert.IsTrue(glass > 50, "its windows should be seen");
        Assert.AreEqual(0, holes, "ways straight out of it");
    }

    [TestMethod]
    [DataRow(-45, 1.75, -0.5, DisplayName = "down the nave")]
    [DataRow(12, 1.7, -9.5, DisplayName = "up the choir's south aisle")]
    public void TestNotreDamesVaultsReachTheirWalls(double x, double y, double z)
    {
        // Over every cell of every vault stands a second that glows green, 35 centimeters up and reaching 30 past its
        // corners.  Where a vault stops short of its wall the second shows round the edge of it: each did, and the gap
        // was a black line along every arch.
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        string file = Path.Combine(_directory, "paris.igl");
        string library = File.ReadAllText(file);
        string half = PrimitiveIn(library, "NdHalfCell");
        string cell = PrimitiveIn(library, "NdCell");
        string over = half
            .Replace("NdHalfCell", "GlowingHalf")
            .Replace("material NdWeb", GlowingGreen);
        string glowing = cell.Replace("NdHalfCell", "GlowingHalf").Replace("NdCell", "GlowingCell");
        string both = cell.Replace("return group {",
            "pushA = 1 + 0.3 / NdFar(ax, az, kx, kz)\n" +
            "pushB = 1 + 0.3 / NdFar(bx, bz, kx, kz)\n" +
            "return group {\n" +
            "object GlowingCell(kx + (ax - kx) * pushA, kz + (az - kz) * pushA, kx + (bx - kx) * pushB,\n" +
            "    kz + (bz - kz) * pushB, kx, kz, hs, stilt, hk) { translate Y 0.35 }");

        Assert.AreNotEqual(half.Replace("NdHalfCell", "GlowingHalf"), over, "the web's material should be found");
        Assert.AreNotEqual(cell, both, "the cell's group should be found");
        File.WriteAllText(file, library.Replace(cell, over + glowing + both));

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene,
            "import 'paris' { NotreDameInside }\n" +
            "context { angles are degrees  no gamma }\n" +
            $"spherical camera {{ location [{x}, {y}, {z}]  look at [{x + 5}, {y}, {z}] }}\n" +
            "object NotreDameInside()\n");

        Assert.IsNull(Render(scene, 600, 300), "the cathedral should build");

        Canvas seen = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int shown = Enumerable.Range(0, seen.Width * seen.Height)
            .Count(at => IsTheBackdrop(seen.GetPixel(at % seen.Width, at / seen.Width)));

        // At the foot of a vault its cells are narrow, and the second comes a hair through the first.
        Assert.IsTrue(shown < 12, $"{shown} ways past the edge of a vault");
    }

    [TestMethod]
    [DataRow(-60, 18, -75, -27, DisplayName = "beside the south tower")]
    [DataRow(-30, 60, 60, -27, DisplayName = "over the nave's north side")]
    [DataRow(60, 60, -75, 27, DisplayName = "over the choir's south side")]
    [DataRow(115, 40, 0, 30, DisplayName = "behind the apse")]
    public void TestNotreDamesRoofsCoverItsVaults(double x, double y, double z, double toward)
    {
        // Every vault, rib and boss glows green, and none of it should be seen from outside.  The tribunes' bosses came
        // up through the lead, the bay beside each tower had no walls, and the apse's roof hung clear of its own.
        foreach (string path in Shipped)
            File.Copy(path, Path.Combine(_directory, Path.GetFileName(path)), true);

        string file = Path.Combine(_directory, "paris.igl");
        string library = File.ReadAllText(file);

        foreach (string name in (string[]) ["NdHalfCell", "NdRib", "NdKey", "NdWallArch", "NdCross"])
        {
            string drawn = PrimitiveIn(library, name);
            string glowing = Regex.Replace(drawn, @"\bmaterial Nd\w+", GlowingGreen);

            Assert.AreNotEqual(drawn, glowing, $"{name}'s material should be found");
            library = library.Replace(drawn, glowing);
        }

        File.WriteAllText(file, library);

        string scene = Path.Combine(_directory, "scene.igl");

        File.WriteAllText(scene,
            "import 'paris' { NotreDame }\n" +
            "context { angles are degrees  no gamma }\n" +
            $"camera {{ location [{x}, {y}, {z}]  look at [{toward}, 16, 0]  field of view 55 }}\n" +
            $"point light {{ location [{x}, {y + 5}, {z}]  color [0.6, 0.6, 0.6] }}\n" +
            "object NotreDame()\n");

        Assert.IsNull(Render(scene, 800, 560), "the cathedral should build");

        Canvas seen = new ImageFile(Path.Combine(_directory, "out.png")).Load()[0];
        int shown = Enumerable.Range(0, seen.Width * seen.Height)
            .Count(at => IsTheBackdrop(seen.GetPixel(at % seen.Width, at / seen.Width)));

        // The transepts' gables are pierced, and through them a place or two of the crossing's vault is seen.
        Assert.IsTrue(shown < 5, $"{shown} places where a vault has come through");
    }

    /// <summary>
    /// This is a material that shows the same pure green whatever light there is.
    /// </summary>
    private const string GlowingGreen =
        "material { pigment [0, 1, 0]  ambient 0  diffuse 0  specular 0  emission 1 }";

    /// <summary>
    /// This method is used to find the whole of a primitive in a library's text.
    /// </summary>
    /// <param name="library">The library's text.</param>
    /// <param name="name">The name of the primitive.</param>
    /// <returns>The primitive, from its name to its last brace.</returns>
    private static string PrimitiveIn(string library, string name)
    {
        int start = library.IndexOf($"primitive {name}(", StringComparison.Ordinal);

        return library[start..(library.IndexOf("\n}\n", start, StringComparison.Ordinal) + 3)];
    }

    [TestMethod]
    public void TestTheStrygesWingsHaveNoHolesInThem()
    {
        // His right wing from the side, five millimeters to a pixel: whole, all over its middle.
        Canvas wing = ParisView("paris", "NdStryge", ["object NdStryge()"], (0.3, 0.45, -0.4), (1, 0, 0), "[0, 1, 0]",
            0.005, 90, 260);

        for (int y = 0; y < wing.Height; y++)
        {
            double high = 0.45 + (wing.Height / 2.0 - 0.5 - y) * 0.005;
            double middle = -0.40 - 0.10 * (high - 0.3);

            for (int x = 0; x < wing.Width; x++)
            {
                double back = -0.4 + (x + 0.5 - wing.Width / 2.0) * 0.005;
                double out2 = Math.Pow((high - 0.36) / 0.80, 2) + Math.Pow((back - middle) / 0.21, 2);

                if (out2 < 0.95 * 0.95)
                    Assert.IsFalse(IsTheBackdrop(wing.GetPixel(x, y)), $"a hole {high:F2} up and {back:F2} back");
            }
        }
    }

    [TestMethod]
    public void TestNoDaylightShowsBetweenTheQuaysStones()
    {
        // The walls of the island's south side by themselves, five centimeters to a pixel, from across the river: one
        // length meets the next with nothing showing between them.
        Canvas wall = ParisView("central-paris", "PaParapets", ["object PaParapets()"], (76, -4, -73), (0, 0, -1),
            "[0, 1, 0]", 0.05, 600, 40);

        for (int x = 0; x < wall.Width; x++)
            Assert.IsFalse(IsTheBackdrop(wall.GetPixel(x, 20)), $"daylight shows at pixel {x}");
    }
}
