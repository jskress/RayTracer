namespace RayTracer.Fonts;

/// <summary>
/// This class is used to load the file that Google provides for a font face.
/// </summary>
internal class FontFaceLoader
{
    private const string BaseUrl = "https://fonts.googleapis.com/css2";

    private readonly string _name;
    private readonly int _weight;
    private readonly bool _italic;
    private readonly string _url;
    private readonly Func<string, HttpResponseMessage> _get;

    /// <summary>
    /// This makes a loader for one font face.
    /// </summary>
    /// <param name="id">The ID of the font face.</param>
    /// <param name="get">What gets a URL.</param>
    internal FontFaceLoader(FaceIdentifier id, Func<string, HttpResponseMessage> get)
    {
        string marker = id.Italic ? "1" : "0";

        _name = id.FamilyName;
        _weight = id.Weight;
        _italic = id.Italic;

        string name = _name.Replace(' ', '+');

        // ReSharper disable once StringLiteralTypo
        _url = $"{BaseUrl}?family={name}:ital,wght@{marker},{_weight}";
        _get = get;
    }

    /// <summary>
    /// This method is used to load the font face we were created with from Google.
    /// </summary>
    /// <param name="aside">The path to write its file at.  It is for whoever registers the face to give the file the
    /// name the face says it has.</param>
    /// <returns>The font face that represents the font we just downloaded.</returns>
    internal FontFace Fetch(string aside)
    {
        string content = LoadCssFile();
        (string path, string fileName) = ParseCssContent(content);

        DownloadFontFile(path + fileName, aside);

        if (FontManager.LoadTypeFace(aside) == null)
            throw new Exception($"Error fetching font named, {_name}; what was sent is not a true-type font.");

        return new FontFace
        {
            Weight = _weight,
            Italic = _italic,
            FileName = fileName
        };
    }

    /// <summary>
    /// This method is used to download Google's CSS file that describes the font face we
    /// want.
    /// </summary>
    /// <returns>The content of Google's CSS file for the font face.</returns>
    private string LoadCssFile()
    {
        using HttpResponseMessage message = _get(_url);
        string content = message.Content.ReadAsStringAsync()
            .GetAwaiter()
            .GetResult();

        if (!message.IsSuccessStatusCode)
        {
            int p = content.IndexOf("</ins></p><p>", StringComparison.Ordinal);

            if (p > 0)
            {
                int q = content.IndexOf(", {", p, StringComparison.Ordinal);
                
                content = content[(p + "</ins></p><p>".Length)..q].Replace("<p>", "\n       ");
            }

            throw new Exception($"Error fetching font named, {_name}\nError: {content}");
        }

        return content;
    }

    /// <summary>
    /// This method is used to parse the CSS file that Google provides us about our font
    /// face.  We return the URL path and file name of the actual font file to download.
    /// </summary>
    /// <param name="content">The CSS content to parse.</param>
    /// <returns>A tuple containing the URL path and file name for the font file we need
    /// to download.</returns>
    private (string, string) ParseCssContent(string content)
    {
        string line = content.Split('\n')
            .FirstOrDefault(line => line.Trim().StartsWith("src: url("));

        if (line == null)
            throw new Exception($"Error fetching font named, {_name}; could not find source attribute.");

        // ReSharper disable once StringLiteralTypo
        if (!line.Trim().Contains("format('truetype')"))
            throw new Exception($"Error fetching font named, {_name}; font format is not true-type.");

        int p = line.IndexOf('(') + 1;
        int q = line.IndexOf(')', p);

        line = line[p..q];

        p = line.LastIndexOf('/') + 1;
        
        return (line[..p], line[p..]);
    }

    /// <summary>
    /// This method is used to actually download the indicated true-type font file.
    /// </summary>
    /// <param name="url">The URL of the file.</param>
    /// <param name="aside">The path to write it at.</param>
    private void DownloadFontFile(string url, string aside)
    {
        using HttpResponseMessage message = _get(url);

        if (message.IsSuccessStatusCode)
        {
            using FileStream fileStream = new FileStream(aside, FileMode.CreateNew, FileAccess.Write);

            message.Content.ReadAsStream().CopyTo(fileStream);
        }
        else
        {
            string content = message.Content.ReadAsStringAsync()
                .GetAwaiter()
                .GetResult();

            throw new Exception($"Error downloading font file for font named, {_name}\nError: {content}");
        }
    }
}
