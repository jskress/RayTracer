using System.Diagnostics;
using Newtonsoft.Json;

namespace RayTracer.Fonts;

/// <summary>
/// This class looks after the folder that fonts are kept in: the font files, and the <c>fonts.json</c> that
/// catalogs them.
/// <para>
/// Any number of ray tracers may be running at once, all using the one folder, so nothing in it is ever written
/// where it stands.  A file is written under a name of its own and then moved into place, which takes the place of
/// what was there in one step, so that another run finds the old file or the new one and never part of either.
/// The catalog is changed by one run at a time, each reading it afresh first, so that no run writes over a font
/// another has just added.
/// </para>
/// </summary>
internal class FontFolder
{
    private const string CatalogName = "fonts.json";
    private const string LockName = "fonts.lock";

    /// <summary>
    /// How long to go on trying to read a catalog that makes no sense.  Nothing here ever leaves one so, even for a
    /// moment, but a ray tracer from before this class was written empties the catalog before it fills it again.
    /// </summary>
    private static readonly TimeSpan ReadPatience = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// How long to wait for another run to finish changing the catalog, which takes it a few thousandths of a
    /// second.
    /// </summary>
    private static readonly TimeSpan LockPatience = TimeSpan.FromSeconds(10);

    private readonly string _directory;
    private readonly string _catalogPath;

    internal FontFolder(string directory)
    {
        _directory = directory;
        _catalogPath = Path.Combine(directory, CatalogName);

        Directory.CreateDirectory(directory);
    }

    /// <summary>
    /// This method returns where in the folder a file of the given name is kept.
    /// </summary>
    /// <param name="fileName">The name of the file.</param>
    /// <returns>The path to the file.</returns>
    internal string PathTo(string fileName)
    {
        return Path.Combine(_directory, fileName);
    }

    /// <summary>
    /// This method returns a path in the folder that nothing else is using, for a file to be written at before it is
    /// moved into place.  It is in the same folder because a file can only be moved in one step within one disk.
    /// </summary>
    /// <returns>A path at which there is no file.</returns>
    internal string PathAside()
    {
        return PathTo($"{Guid.NewGuid():N}.tmp");
    }

    /// <summary>
    /// This method reads the catalog as it now stands.  If there is none yet, an empty one is returned.
    /// </summary>
    /// <returns>The catalog, which is never <c>null</c>, and nor is any list in it.</returns>
    internal FontCatalog Read()
    {
        return Patiently(ReadPatience, ReadOnce, exception => new Exception(
            $"The font catalog, '{_catalogPath}', cannot be read: {exception.Message}\nIf it is damaged, mend it, or " +
            "delete it to begin a new one: fonts from Google are fetched again as scenes ask for them, but any you " +
            "imported, and any kerning pairs you added, will need adding again.", exception));
    }

    /// <summary>
    /// This method changes the catalog, by itself: no other run can change it until this is done.  The change is
    /// made to the catalog as it stands at that moment, whatever this run last read, and if making it throws, then
    /// nothing is changed.  A font file that no face in the catalog names any longer is deleted.
    /// </summary>
    /// <param name="change">What makes the change, to the catalog it is given.</param>
    /// <returns>The catalog as it stands after the change.</returns>
    internal FontCatalog Change(Action<FontCatalog> change)
    {
        using FileStream held = Patiently(LockPatience, TakeTheLock, exception => new Exception(
            $"The font catalog, '{_catalogPath}', could not be locked to be changed: {exception.Message}", exception));

        FontCatalog catalog = Read();
        HashSet<string> files = FilesNamedBy(catalog);

        change(catalog);

        Write(catalog);

        files.ExceptWith(FilesNamedBy(catalog));

        foreach (string file in files)
            File.Delete(PathTo(file));

        return catalog;
    }

    /// <summary>
    /// This method takes the lock that whoever changes the catalog must hold, or throws an <c>IOException</c> if it
    /// is taken.  The system lets go of it when the stream is closed, or when the run holding it ends, however it
    /// ends, so it can never be left behind.  The file itself stays, since taking away a file others may be about to
    /// lock would let two of them each lock one of their own.
    /// </summary>
    /// <returns>The lock, held until it is disposed of.</returns>
    private FileStream TakeTheLock()
    {
        return new FileStream(PathTo(LockName), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>
    /// This method reads the catalog, or throws if what is there is not one.
    /// </summary>
    /// <returns>The catalog.</returns>
    private FontCatalog ReadOnce()
    {
        FontCatalog catalog;

        try
        {
            using FileStream stream = new (
                _catalogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new (stream);

            catalog = JsonConvert.DeserializeObject<FontCatalog>(reader.ReadToEnd());
        }
        catch (FileNotFoundException)
        {
            catalog = new FontCatalog();
        }

        if (catalog == null)
            throw new InvalidDataException("There is nothing in it.");

        catalog.FontFamilies ??= [];

        foreach (FontFamily family in catalog.FontFamilies)
            family.Faces ??= [];

        return catalog;
    }

    /// <summary>
    /// This method puts the given catalog in place of the one that is there.
    /// </summary>
    /// <param name="catalog">The catalog to write.</param>
    private void Write(FontCatalog catalog)
    {
        string aside = PathAside();

        try
        {
            using (FileStream stream = new (aside, FileMode.CreateNew, FileAccess.Write))
            using (StreamWriter writer = new (stream))
            {
                writer.Write(JsonConvert.SerializeObject(catalog));
                writer.Flush();

                // All the way to the disk, or losing power just after the move could leave an empty catalog.
                stream.Flush(true);
            }

            MoveIntoPlace(aside, CatalogName);
        }
        finally
        {
            File.Delete(aside);
        }
    }

    /// <summary>
    /// This method moves a file written aside to the name it is to be known by, in place of any file already there.
    /// </summary>
    /// <param name="aside">The path the file was written at.</param>
    /// <param name="fileName">The name it is to have.</param>
    internal void MoveIntoPlace(string aside, string fileName)
    {
        string path = PathTo(fileName);

        // Windows will not move a file over one that another run has open at that moment.
        Patiently(ReadPatience, () =>
        {
            File.Move(aside, path, true);

            return path;
        }, exception => new Exception($"The file, '{path}', could not be written: {exception.Message}", exception));
    }

    /// <summary>
    /// This method lists the files that the faces in a catalog name.  Case is ignored, as many a disk ignores it, so
    /// that a file is never taken for one no longer named when it is one that is, spelled another way.
    /// </summary>
    /// <param name="catalog">The catalog to look through.</param>
    /// <returns>The names of its files.</returns>
    private static HashSet<string> FilesNamedBy(FontCatalog catalog)
    {
        return catalog.FontFamilies
            .SelectMany(family => family.Faces)
            .Select(face => face.FileName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// This method does something that another run may be standing in the way of, trying again until it can be done
    /// or patience runs out.
    /// </summary>
    /// <param name="patience">How long to go on trying.</param>
    /// <param name="attempt">What to try.</param>
    /// <param name="refusal">What makes the exception to throw in the end, from the one last met.</param>
    /// <returns>What the attempt returned.</returns>
    private static T Patiently<T>(TimeSpan patience, Func<T> attempt, Func<Exception, Exception> refusal)
    {
        Stopwatch waited = Stopwatch.StartNew();

        while (true)
        {
            try
            {
                return attempt();
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
            {
                if (waited.Elapsed > patience)
                    throw refusal(exception);
            }

            // Not all alike, or runs that met once would go on meeting.
            Thread.Sleep(Random.Shared.Next(2, 20));
        }
    }
}
