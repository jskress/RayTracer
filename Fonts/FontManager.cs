using RayTracer.Extensions;
using RayTracer.Utils;
using Typography.OpenFont;

namespace RayTracer.Fonts;

/// <summary>
/// This class provides a singleton that manages fonts known by the ray tracer for the
/// text primitive.
/// </summary>
public class FontManager
{
    private static readonly string FontsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".rayTracer", "Fonts");

    private static readonly Lazy<FontManager> LazyInstance = new (() => new FontManager(FontsDirectory));

    /// <summary>
    /// This property provides the singleton instance of the font catalog.
    /// </summary>
    public static FontManager Instance => LazyInstance.Value;

    /// <summary>
    /// This property holds the catalog of known font information, as it stood when this run last had cause to read
    /// it.  Other runs may have added to it since.
    /// </summary>
    public FontCatalog Catalog { get; private set; }

    private readonly FontFolder _folder;
    private readonly Func<string, HttpResponseMessage> _get;
    private readonly Dictionary<string, Kerning> _kerning;

    // The faces this run has already failed to find, by name, so that a scene using one font in a
    // dozen places asks the network for it once rather than a dozen times before falling back.
    private readonly HashSet<string> _unavailable = [];

    /// <summary>
    /// This makes a manager of the fonts in the given folder.  Everything but the tests uses the one
    /// <see cref="Instance"/>, whose folder is the user's own.
    /// </summary>
    /// <param name="directory">The folder the fonts are kept in.</param>
    /// <param name="get">What gets a URL, when a font is to be fetched.</param>
    internal FontManager(string directory, Func<string, HttpResponseMessage> get = null)
    {
        _folder = new FontFolder(directory);
        _get = get ?? HttpUtils.Get;
        _kerning = new Dictionary<string, Kerning>();

        Catalog = _folder.Read();
    }

    /// <summary>
    /// This method is used to retrieve the typeface for the given font face.
    /// It is required that both the family and face come from our catalog.
    /// This guarantees that no unwanted fetching attempt is made.
    /// </summary>
    /// <param name="family">The family the face belongs to.</param>
    /// <param name="face">The desired face.</param>
    /// <returns>The typeface for the requested font face.</returns>
    public Typeface GetExistingTypeFace(FontFamily family, FontFace face)
    {
        FaceIdentifier id = new FaceIdentifier
        {
            FamilyName = family.Name,
            Weight = face.Weight,
            Italic = face.Italic,
        };

        return GetTypeFace(id, false);
    }

    /// <summary>
    /// This method is used to retrieve the typeface for the given font face.
    /// It is required that both the family and face come from our catalog.
    /// This guarantees that no unwanted fetching attempt is made.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <returns>The typeface for the requested font face.</returns>
    public Typeface GetExistingTypeFace(FaceIdentifier id)
    {
        return GetTypeFace(id, false);
    }

    /// <summary>
    /// This method determines whether we know of the font face known by the information
    /// given.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <returns><c>true</c>, if we have a font face that matches, or <c>false</c>. if not.</returns>
    public bool IsKnownTypeFace(FaceIdentifier id)
    {
        return GetFontFace(id, false) != null;
    }

    /// <summary>
    /// This method returns the typeface for the first of the given families that can be had, in the
    /// given weight and style, the way a CSS font list is read.
    /// <para>
    /// A face can be had if it is already in the catalog or Google Fonts carries it, in which case it
    /// is fetched, exactly as for a single name.  So a scene may ask first for a face the user
    /// installed by hand, which is not everyone's to have -- one whose license allows it to be used
    /// but not passed on, say -- and name one anyone can fetch to stand in for it.
    /// </para>
    /// </summary>
    /// <param name="familyNames">The families to try, in order of preference.</param>
    /// <param name="weight">The weight wanted.</param>
    /// <param name="italic">Whether the italic face is wanted.</param>
    /// <returns>The typeface of the first family that can be had.</returns>
    public Typeface GetFirstAvailableTypeFace(IReadOnlyList<string> familyNames, FontWeight weight, bool italic)
    {
        return GetFirstAvailableTypeFace(familyNames, weight, italic, id => GetTypeFace(id));
    }

    /// <summary>
    /// The same, with what finds each face given rather than assumed, so that the order of trying
    /// can be checked without a network.
    /// </summary>
    /// <param name="familyNames">The families to try, in order of preference.</param>
    /// <param name="weight">The weight wanted.</param>
    /// <param name="italic">Whether the italic face is wanted.</param>
    /// <param name="find">What finds one face, returning it, or <c>null</c> or throwing if it cannot
    /// be had.</param>
    /// <returns>The typeface of the first family that can be had.</returns>
    internal Typeface GetFirstAvailableTypeFace(
        IReadOnlyList<string> familyNames, FontWeight weight, bool italic, Func<FaceIdentifier, Typeface> find)
    {
        List<string> reasons = [];
        Exception only = null;

        foreach (string familyName in familyNames)
        {
            FaceIdentifier id = new () { FamilyName = familyName, Weight = (int) weight, Italic = italic };
            string name = id.ForDisplay();

            lock (_unavailable)
            {
                if (_unavailable.Contains(name))
                {
                    reasons.Add($"{name} could not be found earlier in this run");

                    continue;
                }
            }

            try
            {
                Typeface typeface = find(id);

                if (typeface is not null)
                    return typeface;

                reasons.Add($"{name} is not in the catalog");
            }
            catch (Exception exception)
            {
                only = exception;

                reasons.Add($"{name}: {exception.Message}");
            }

            lock (_unavailable)
                _unavailable.Add(name);
        }

        // A single name fails just as it always has, so its message is the one it always gave.
        if (familyNames.Count == 1 && only is not null)
            throw only;

        throw new Exception($"None of the fonts asked for could be found.\n    {string.Join("\n    ", reasons)}");
    }

    /// <summary>
    /// This returns a <c>Typeface</c> object for the given font family, face weight and
    /// normal or italic style.  An appropriate exception will be thrown if the requested
    /// font face cannot be made available.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="fetchFromGoogle">A flag noting whether the font should be fetched from
    /// Google if we don't know about it.</param>
    /// <returns>The typeface for the requested font face, or <c>null</c>, if we don't know
    /// the font and were not asked to fetch it.</returns>
    public Typeface GetTypeFace(FaceIdentifier id, bool fetchFromGoogle = true)
    {
        FontFace face = GetFontFace(id, fetchFromGoogle);

        if (face == null)
            return null;

        string path = _folder.PathTo(face.FileName);
        Typeface typeface = LoadTypeFace(path);

        if (typeface == null)
        {
            string option = face.IsLocal ? "--import" : "--fetch";

            throw new Exception(
                $"The file for the {id.ForDisplay()} font face, '{path}', is missing or damaged.  Use the " +
                $"'fonts' verb's {option} option, with --overwrite, to replace it.");
        }

        _kerning[face.FileName] = face.GetKerning();

        typeface.Filename = face.FileName;

        return typeface;
    }

    /// <summary>
    /// This method is used to import a local true type font file into the font catalog.
    /// Once verified to exist as a valid font file, it is copied to the font cache and
    /// registered in the catalog.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="path">The path to the true type font file to import.</param>
    /// <param name="replace">Whether to replace a face of that ID that is already registered, keeping its kerning
    /// pairs, rather than refuse.</param>
    public void ImportTypeFace(FaceIdentifier id, string path, bool replace = false)
    {
        if (!File.Exists(path))
            throw new Exception($"The file, '{path}', does not exist.");

        string aside = _folder.PathAside();

        try
        {
            File.Copy(path, aside);

            if (LoadTypeFace(aside) == null)
                throw new Exception($"The file, '{path}', does not appear to be a true type font file.");

            FontFace face = new FontFace
            {
                Weight = id.Weight,
                Italic = id.Italic,
                FileName = id.AsFileName(Path.GetExtension(path)),
                IsLocal = true
            };

            if (!RegisterFontFace(id, face, aside, replace))
                throw new Exception("The specified font face is already registered.");
        }
        finally
        {
            File.Delete(aside);
        }
    }

    /// <summary>
    /// This method is used to fetch a font face from Google Fonts, whether or not we have it already.  If we do, it
    /// is replaced, keeping its kerning pairs; if it cannot be fetched, then the one we have is left as it was.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    public void FetchTypeFace(FaceIdentifier id)
    {
        FetchFontFace(id, true);
    }

    /// <summary>
    /// This method is used to load a file as a type face.  If it cannot be loaded, then
    /// <c>null</c> will be returned.
    /// </summary>
    /// <param name="fileName">The name of the file to load.</param>
    /// <returns>The representative type face or <c>null</c>.</returns>
    public static Typeface LoadTypeFace(string fileName)
    {
        try
        {
            using Stream input = File.OpenRead(fileName);
            OpenFontReader reader = new OpenFontReader();

            return reader.Read(input);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// This method is used to ensure that we have a true-type font file available for the
    /// given font family, face weight and normal or italic style.  An appropriate exception
    /// will be thrown if the requested font face cannot be made available.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="fetchFromGoogle">A flag noting whether the font should be fetched from
    /// Google if we don't know about it.</param>
    /// <returns>The typeface for the requested font face, or <c>null</c>, if we don't know
    /// the font and were not asked to fetch it.</returns>
    public FontFace GetFontFace(FaceIdentifier id, bool fetchFromGoogle = true)
    {
        FontFace face = FindFace(Catalog, id);

        // If we don't have the specific font face, we need to go fetch it -- unless another run has
        // done so since we last looked.
        if (face == null && fetchFromGoogle)
        {
            Catalog = _folder.Read();

            face = FindFace(Catalog, id) ?? FetchFontFace(id, false);
        }

        return face;
    }

    /// <summary>
    /// This method is used to find a font face in a catalog.
    /// </summary>
    /// <param name="catalog">The catalog to look in.</param>
    /// <param name="id">The ID of the font face.</param>
    /// <returns>The font face, or <c>null</c>, if it is not in the catalog.</returns>
    private static FontFace FindFace(FontCatalog catalog, FaceIdentifier id)
    {
        return catalog.FontFamilies
            .FirstOrDefault(id.BelongsTo)?.Faces
            .FirstOrDefault(id.MatchesFace);
    }

    /// <summary>
    /// This method is used to fetch a font face from Google and register it.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="replace">Whether to replace a face of that ID that is already registered.  If not, and
    /// another run registers one while we are fetching ours, theirs is the one kept.</param>
    /// <returns>The font face that is now registered.</returns>
    private FontFace FetchFontFace(FaceIdentifier id, bool replace)
    {
        string aside = _folder.PathAside();

        try
        {
            FontFace face = new FontFaceLoader(id, _get).Fetch(aside);

            RegisterFontFace(id, face, aside, replace);

            return FindFace(Catalog, id);
        }
        finally
        {
            File.Delete(aside);
        }
    }

    /// <summary>
    /// This method is used to register a font face, moving its file into place.  A face it replaces hands on its
    /// kerning pairs.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="face">The font face to register.</param>
    /// <param name="aside">The path to the face's file, which has yet to be given its own name.</param>
    /// <param name="replace">Whether to replace a face of that ID that is already registered.</param>
    /// <returns><c>false</c>, if there was already a face of that ID and we were not to replace it, or
    /// <c>true</c>, if the face was registered.</returns>
    private bool RegisterFontFace(FaceIdentifier id, FontFace face, string aside, bool replace)
    {
        bool registered = false;

        Catalog = _folder.Change(catalog =>
        {
            FontFace old = FindFace(catalog, id);

            if (old != null && !replace)
                return;

            FontFamily family = catalog.FontFamilies.FirstOrDefault(id.BelongsTo);

            if (family == null)
            {
                family = new FontFamily { Name = id.FamilyName, Faces = [] };

                catalog.FontFamilies.Add(family);
            }

            if (old != null)
            {
                face.KerningData = old.KerningData;

                family.Faces.Remove(old);
            }

            // Names made from a family's, as an imported font's is, can come out alike for two families.
            FontFamily sharing = face.IsLocal
                ? catalog.FontFamilies.FirstOrDefault(other => other.Faces.Any(
                    one => string.Equals(one.FileName, face.FileName, StringComparison.OrdinalIgnoreCase)))
                : null;

            if (sharing != null)
            {
                throw new Exception(
                    $"The file name, '{face.FileName}', is already that of a {sharing.Name} font face.");
            }

            family.Faces.Add(face);

            _folder.MoveIntoPlace(aside, face.FileName);

            registered = true;
        });

        return registered;
    }

    /// <summary>
    /// This method is used to add a new kerning pair for the indicated font.
    /// If the pair already exists, it will be replaced.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="pair">The kerning pair to add.</param>
    public void AddKerningPair(FaceIdentifier id, KerningPair pair)
    {
        if (pair == null)
            throw new ArgumentException("A kerning pair must be provided.");

        ChangeKerning(id, kerning => kerning.AddKerning(pair.Left, pair.Right, pair.Kern));
    }

    /// <summary>
    /// This method is used to remove a kerning pair from the indicated font.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="pair">The kerning pair to remove.</param>
    public void RemoveKerningPair(FaceIdentifier id, KerningPair pair)
    {
        ChangeKerning(id, kerning => kerning.RemoveKern(pair.Left, pair.Right));
    }

    /// <summary>
    /// This method is used to change the kerning pairs of the indicated font.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="change">What makes the change.</param>
    private void ChangeKerning(FaceIdentifier id, Action<Kerning> change)
    {
        Catalog = _folder.Change(catalog =>
        {
            Kerning kerning = FindFace(catalog, id)?.GetKerning();

            if (kerning == null)
                throw new ArgumentException("The specified font face is not registered.");

            change(kerning);

            kerning.UpdateFontFace();
        });
    }

    /// <summary>
    /// This method is used to remove a font face from our catalog.
    /// If the face is the last face in its family, the family is also removed.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    public void RemoveFontFace(FaceIdentifier id)
    {
        Catalog = _folder.Change(catalog =>
        {
            FontFamily family = catalog.FontFamilies.FirstOrDefault(id.BelongsTo);

            family?.Faces.RemoveAll(id.MatchesFace);

            if (family?.Faces.Count == 0)
                catalog.FontFamilies.Remove(family);
        });
    }

    /// <summary>
    /// This method is used to determine what the kerning adjustment, if any, there should
    /// be between the two specified code points within the typeface.
    /// </summary>
    /// <param name="typeface">The typeface that gives us our kerning context.</param>
    /// <param name="kerningOverrides">A collection of kerning pairs that may override everything.</param>
    /// <param name="left">The code point of the left glyph the kerning is for.</param>
    /// <param name="right">The code point of the right glyph the kerning is for.</param>
    /// <returns>The amount to adjust the space between the two code points.</returns>
    public short GetKerningFor(Typeface typeface, Kerning kerningOverrides, int left, int right)
    {
        short result = 0;
        
        if (kerningOverrides != null)
            result = kerningOverrides.GetKern(left, right);

        if (result == 0 && _kerning.TryGetValue(typeface.Filename, out Kerning kerning))
            result = kerning.GetKern(left, right);

        if (result == 0 && typeface.HasKernTable())
        {
            ushort leftCp = typeface.LookupIndex(left);
            ushort rightCp = typeface.LookupIndex(right);

            result = typeface.GetKernDistance(leftCp, rightCp);
        }

        return result;
    }
}
