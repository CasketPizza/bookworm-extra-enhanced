using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace Sexy
{
    /// <summary>Port addition: an &lt;entry image link game&gt; of a More Games catalog.</summary>
    public sealed class MoreGamesEntry
    {
        public string mImage;

        public string mLink;

        /// <summary>The game the entry is for, if any (game="..."); Bookworm leaves out its own.</summary>
        public string mGame;

        public bool IsThisGame => string.Equals(mGame, "bookworm", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Port addition: a parsed more_games.xml, and the folder its banners are in (null: packaged in Content).</summary>
    public sealed class MoreGamesCatalog
    {
        public string mDirectory;

        public string mText = "";

        public List<MoreGamesEntry> mEntries = new List<MoreGamesEntry>();

        /// <summary>A downloaded catalog's files (the site's name for its XML, and its banners) and their SHA-256, as
        /// the site's manifest gave them; null when unknown.</summary>
        public Dictionary<string, string> mHashes;

        public static MoreGamesCatalog Parse(byte[] theXml, string theDirectory = null)
        {
            using MemoryStream aStream = new MemoryStream(theXml);
            using XmlReader aReader = XmlReader.Create(aStream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            XDocument aDocument = XDocument.Load(aReader);
            if (aDocument.Root?.Name != "moreGames")
            {
                throw new InvalidDataException("Invalid More Games catalog.");
            }
            MoreGamesCatalog aCatalog = new MoreGamesCatalog { mDirectory = theDirectory, mText = (string)aDocument.Root.Element("lexText") ?? "" };
            foreach (XElement anEntry in aDocument.Root.Elements("entry"))
            {
                string anImage = (string)anEntry.Attribute("image") ?? "";
                string aLink = (string)anEntry.Attribute("link") ?? "";
                if (anImage.Length == 0 || aLink.Length == 0)
                {
                    throw new InvalidDataException("Incomplete More Games entry.");
                }
                anImage = anImage.Replace('\\', '/');
                if (anImage.Contains(':') || anImage.Contains('?') || anImage.Contains('#') || anImage.Contains('%') ||
                    anImage.Split('/').Any(part => part is "" or "." or ".."))
                {
                    throw new InvalidDataException("Invalid banner filename.");
                }
                aCatalog.mEntries.Add(new MoreGamesEntry { mImage = anImage, mLink = aLink, mGame = (string)anEntry.Attribute("game") });
            }
            return aCatalog;
        }
    }

    /// <summary>
    /// Port addition (as Bejeweled 2 Enhanced's): once per launch, in the background, downloads this platform's
    /// More Games catalog (more_games_&lt;platform&gt;.xml, or the Android one when there is none) and its banners
    /// from the more-games site into net_content in the save folder. The site's manifest (file hashes) limits that
    /// to what changed: nothing when the site wasn't deployed since (a 304 for the manifest) or this catalog's files
    /// are the same; otherwise only changed files are downloaded and the rest copied. A complete catalog is published with one
    /// atomic pointer update (current.txt) and used from then on, also offline on later launches; until then the
    /// packaged Content/net_content one is. The game thread loads the images; the download never touches graphics.
    /// </summary>
    public sealed class MoreGamesContent : IDisposable
    {
        public const string SITE = "https://aidrum.github.io/more-games/";

        private const string MANIFEST = "more_games_manifest.json";

        /// <summary>In a catalog folder: the hashes it was built from.</summary>
        private const string HASHES = "hashes.json";

        /// <summary>In net_content: the platform and the ETag of the manifest the current catalog matches.</summary>
        private const string ETAG_FILE = "manifest-etag.txt";

        public static string Platform =>
            OperatingSystem.IsAndroid() ? "android" :
            OperatingSystem.IsIOS() ? "ios" :
            OperatingSystem.IsMacOS() ? "mac" :
            OperatingSystem.IsLinux() ? "linux" : "windows";

        private readonly string mRoot;

        private readonly string mPlatform;

        private readonly Uri mSite = new Uri(SITE);

        private readonly HttpClient mClient;

        private readonly CancellationTokenSource mCancellation = new CancellationTokenSource();

        private readonly object mGate = new object();

        private Task mRefresh;

        private MoreGamesCatalog mCurrent;

        /// <summary>The newest complete downloaded catalog, or null.</summary>
        public MoreGamesCatalog Current => Volatile.Read(ref mCurrent);

        public MoreGamesContent(string theStorageDirectory)
        {
            mRoot = Path.GetFullPath(Path.Combine(theStorageDirectory, "net_content"));
            mPlatform = Platform;
            mClient = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            mClient.DefaultRequestHeaders.UserAgent.ParseAdd("BookwormEnhanced/" + UpdateChecker.LocalVersion().ToString(3));
            mCurrent = ReadCached();
        }

        public Task StartAsync()
        {
            lock (mGate)
            {
                return mRefresh ??= Task.Run(DownloadAsync);
            }
        }

        private static bool NetworkAvailable()
        {
            try
            {
                return NetworkInterface.GetIsNetworkAvailable();
            }
            catch (PlatformNotSupportedException)
            {
                return true;
            }
            catch (NetworkInformationException)
            {
                return true;
            }
        }

        private MoreGamesCatalog ReadCached()
        {
            try
            {
                string aName = File.ReadAllText(Path.Combine(mRoot, "current.txt")).Trim();
                if (!IsCatalogName(aName))
                {
                    return null;
                }
                string aDirectory = Path.Combine(mRoot, aName);
                MoreGamesCatalog aCatalog = MoreGamesCatalog.Parse(File.ReadAllBytes(Path.Combine(aDirectory, "more_games.xml")), aDirectory);
                if (!aCatalog.mEntries.All(anEntry => File.Exists(Path.Combine(aDirectory, anEntry.mImage))))
                {
                    return null;
                }
                // Without its hashes (built before the site had a manifest, or the file is damaged) the catalog is
                // still shown, but the next download takes everything.
                string aHashes = Path.Combine(aDirectory, HASHES);
                if (File.Exists(aHashes))
                {
                    try
                    {
                        aCatalog.mHashes = ParseHashes(File.ReadAllBytes(aHashes));
                    }
                    catch (InvalidDataException)
                    {
                    }
                }
                return aCatalog;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException or ArgumentException or InvalidDataException)
            {
                Debug.OutputDebug("More Games cache unavailable: {0}", e.Message);
                return null;
            }
        }

        /// <summary>
        /// The site's more_games_manifest.json (the SHA-256 of every file it serves, made when it is deployed):
        /// NotModified when it is the one the current catalog was checked against (its ETag, kept per platform in
        /// manifest-etag.txt, changes with every deploy); Files null when the site has none.
        /// </summary>
        private async Task<(bool NotModified, Dictionary<string, string> Files, string ETag)> ManifestAsync(bool theConditional, CancellationToken theToken)
        {
            using HttpRequestMessage aRequest = new HttpRequestMessage(HttpMethod.Get, new Uri(mSite, MANIFEST));
            string anETag = theConditional ? ReadETag() : null;
            if (anETag != null)
            {
                aRequest.Headers.TryAddWithoutValidation("If-None-Match", anETag);
            }
            using HttpResponseMessage aResponse = await mClient.SendAsync(aRequest, theToken).ConfigureAwait(false);
            if (aResponse.StatusCode == HttpStatusCode.NotModified && anETag != null)
            {
                return (true, null, anETag);
            }
            if (aResponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return (false, null, null);
            }
            aResponse.EnsureSuccessStatusCode();
            byte[] aBytes = await aResponse.Content.ReadAsByteArrayAsync(theToken).ConfigureAwait(false);
            return (false, ParseHashes(aBytes), aResponse.Headers.ETag?.ToString());
        }

        /// <summary>{"version": 1, "files": {"name": "sha256 hex"}}: the site's manifest, and a catalog's hashes.json.</summary>
        private static Dictionary<string, string> ParseHashes(byte[] theJson)
        {
            try
            {
                using JsonDocument aDocument = JsonDocument.Parse(theJson);
                JsonElement aRoot = aDocument.RootElement;
                if (!aRoot.TryGetProperty("version", out JsonElement aVersion) || aVersion.GetInt32() != 1)
                {
                    throw new InvalidDataException("Unknown More Games manifest version.");
                }
                Dictionary<string, string> aFiles = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (JsonProperty aFile in aRoot.GetProperty("files").EnumerateObject())
                {
                    string aHash = aFile.Value.GetString();
                    if (aHash == null || aHash.Length != 64 || !aHash.All(Uri.IsHexDigit))
                    {
                        throw new InvalidDataException("Invalid hash for " + aFile.Name);
                    }
                    aFiles[aFile.Name] = aHash.ToLowerInvariant();
                }
                return aFiles;
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
            {
                throw new InvalidDataException("Invalid More Games manifest: " + e.Message, e);
            }
        }

        private static byte[] WriteHashes(Dictionary<string, string> theFiles)
        {
            using MemoryStream aStream = new MemoryStream();
            using (Utf8JsonWriter aWriter = new Utf8JsonWriter(aStream, new JsonWriterOptions { Indented = true }))
            {
                aWriter.WriteStartObject();
                aWriter.WriteNumber("version", 1);
                aWriter.WriteStartObject("files");
                foreach (KeyValuePair<string, string> aFile in theFiles.OrderBy(aFile => aFile.Key, StringComparer.Ordinal))
                {
                    aWriter.WriteString(aFile.Key, aFile.Value);
                }
                aWriter.WriteEndObject();
                aWriter.WriteEndObject();
            }
            return aStream.ToArray();
        }

        private static string Sha256(byte[] theBytes)
        {
            return Convert.ToHexString(SHA256.HashData(theBytes)).ToLowerInvariant();
        }

        /// <summary>True when the hashes have theName at theHash.</summary>
        private static bool HasHash(Dictionary<string, string> theHashes, string theName, string theHash)
        {
            return theHashes != null && theHashes.TryGetValue(theName, out string aHash) && aHash == theHash;
        }

        /// <summary>Downloads a file the manifest lists, and checks it is that file.</summary>
        private async Task<byte[]> FetchVerifiedAsync(string theName, string theHash, CancellationToken theToken)
        {
            byte[] aBytes = await mClient.GetByteArrayAsync(new Uri(mSite, theName), theToken).ConfigureAwait(false);
            if (Sha256(aBytes) != theHash)
            {
                // A deploy still reaching the CDN (the site caches for up to 10 minutes): next launch.
                throw new InvalidDataException(theName + " does not match the manifest yet.");
            }
            return aBytes;
        }

        private string ReadETag()
        {
            try
            {
                string[] aLines = File.ReadAllLines(Path.Combine(mRoot, ETAG_FILE));
                return aLines.Length == 2 && aLines[0] == mPlatform && aLines[1].Length > 0 ? aLines[1] : null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>Remembers the manifest the current catalog matches (or forgets, given null).</summary>
        private void WriteETag(string theETag)
        {
            string aPath = Path.Combine(mRoot, ETAG_FILE);
            if (theETag == null)
            {
                File.Delete(aPath);
                return;
            }
            Directory.CreateDirectory(mRoot);
            File.WriteAllText(aPath, mPlatform + "\n" + theETag + "\n");
        }

        private async Task<byte[]> CatalogAsync(string theName, CancellationToken theToken)
        {
            using HttpResponseMessage aResponse = await mClient.GetAsync(new Uri(mSite, theName), theToken).ConfigureAwait(false);
            if (aResponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return null;
            }
            aResponse.EnsureSuccessStatusCode();
            return await aResponse.Content.ReadAsByteArrayAsync(theToken).ConfigureAwait(false);
        }

        private async Task DownloadAsync()
        {
            string aPending = null;
            string aPointer = null;
            try
            {
                if (!NetworkAvailable())
                {
                    return;
                }
                CancellationToken aToken = mCancellation.Token;
                // The catalog the game shows now: what is unchanged is taken from it, not downloaded again.
                MoreGamesCatalog aCurrent = Current;
                var (aNotModified, aFiles, aManifestETag) = await ManifestAsync(aCurrent?.mHashes != null, aToken).ConfigureAwait(false);
                if (aNotModified)
                {
                    Console.WriteLine("[more-games] site not deployed since the last check; nothing to download");
                    return;
                }
                string anXmlName = "more_games_" + mPlatform + ".xml";
                byte[] anXml;
                // The hashes of the new catalog's files (null without a manifest: everything is downloaded, unchecked).
                Dictionary<string, string> aHashes = null;
                if (aFiles == null)
                {
                    anXml = await CatalogAsync(anXmlName, aToken).ConfigureAwait(false);
                    if (anXml == null && mPlatform != "android")
                    {
                        anXmlName = "more_games_android.xml";
                        anXml = await CatalogAsync(anXmlName, aToken).ConfigureAwait(false);
                    }
                }
                else
                {
                    if (!aFiles.ContainsKey(anXmlName))
                    {
                        anXmlName = "more_games_android.xml";
                    }
                    if (!aFiles.TryGetValue(anXmlName, out string anXmlHash))
                    {
                        return;
                    }
                    // The same catalog file, and the same banners it names: nothing to do until the next deploy.
                    if (HasHash(aCurrent?.mHashes, anXmlName, anXmlHash) &&
                        aCurrent.mEntries.All(anEntry => aFiles.TryGetValue(anEntry.mImage, out string aHash) && HasHash(aCurrent.mHashes, anEntry.mImage, aHash)))
                    {
                        WriteETag(aManifestETag);
                        Console.WriteLine($"[more-games] catalog unchanged ({anXmlName}); nothing to download");
                        return;
                    }
                    aHashes = new Dictionary<string, string>(StringComparer.Ordinal) { [anXmlName] = anXmlHash };
                    anXml = HasHash(aCurrent?.mHashes, anXmlName, anXmlHash) ?
                        File.ReadAllBytes(Path.Combine(aCurrent.mDirectory, "more_games.xml")) :
                        await FetchVerifiedAsync(anXmlName, anXmlHash, aToken).ConfigureAwait(false);
                }
                if (anXml == null)
                {
                    return;
                }
                MoreGamesCatalog aCatalog = MoreGamesCatalog.Parse(anXml);
                Directory.CreateDirectory(mRoot);
                aPending = Path.Combine(mRoot, "download-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(aPending);
                int aDownloaded = 0;
                int aKept = 0;
                foreach (string anImage in aCatalog.mEntries.Select(anEntry => anEntry.mImage).Distinct(StringComparer.Ordinal))
                {
                    string aPath = Path.Combine(aPending, anImage);
                    Directory.CreateDirectory(Path.GetDirectoryName(aPath));
                    byte[] aBytes;
                    if (aHashes != null)
                    {
                        if (!aFiles.TryGetValue(anImage, out string aHash))
                        {
                            throw new InvalidDataException("More Games banner not in the manifest: " + anImage);
                        }
                        aHashes[anImage] = aHash;
                        string aKeptPath = aCurrent?.mDirectory == null ? null : Path.Combine(aCurrent.mDirectory, anImage);
                        if (HasHash(aCurrent?.mHashes, anImage, aHash) && File.Exists(aKeptPath))
                        {
                            File.Copy(aKeptPath, aPath);
                            aKept++;
                            continue;
                        }
                        aBytes = await FetchVerifiedAsync(anImage, aHash, aToken).ConfigureAwait(false);
                    }
                    else
                    {
                        aBytes = await mClient.GetByteArrayAsync(new Uri(mSite, anImage), aToken).ConfigureAwait(false);
                    }
                    if (!IsImage(aBytes))
                    {
                        throw new InvalidDataException("Invalid More Games banner: " + anImage);
                    }
                    await File.WriteAllBytesAsync(aPath, aBytes, aToken).ConfigureAwait(false);
                    aDownloaded++;
                }
                await File.WriteAllBytesAsync(Path.Combine(aPending, "more_games.xml"), anXml, aToken).ConfigureAwait(false);
                if (aHashes != null)
                {
                    await File.WriteAllBytesAsync(Path.Combine(aPending, HASHES), WriteHashes(aHashes), aToken).ConfigureAwait(false);
                    aCatalog.mHashes = aHashes;
                }
                aToken.ThrowIfCancellationRequested();
                string aName = "catalog-" + Guid.NewGuid().ToString("N");
                string aDirectory = Path.Combine(mRoot, aName);
                Directory.Move(aPending, aDirectory);
                aPending = aDirectory;
                aCatalog.mDirectory = aDirectory;
                aPointer = Path.Combine(mRoot, "current-" + Guid.NewGuid().ToString("N") + ".tmp");
                await File.WriteAllTextAsync(aPointer, aName, aToken).ConfigureAwait(false);
                File.Move(aPointer, Path.Combine(mRoot, "current.txt"), true);
                aPointer = null;
                MoreGamesCatalog aPrevious = Interlocked.Exchange(ref mCurrent, aCatalog);
                aPending = null;
                WriteETag(aHashes != null ? aManifestETag : null);
                Console.WriteLine($"[more-games] {anXmlName}: downloaded {aDownloaded} banners, kept {aKept}; complete catalog cached");
                // The previous snapshot stays while the game thread may still be reading it; older ones can't be in
                // use this launch.
                foreach (string anOld in Directory.EnumerateDirectories(mRoot, "catalog-*"))
                {
                    if (IsCatalogName(Path.GetFileName(anOld)) && anOld != aDirectory && anOld != aPrevious?.mDirectory)
                    {
                        TryDelete(anOld);
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException or
                UnauthorizedAccessException or XmlException or ArgumentException or ObjectDisposedException or InvalidDataException)
            {
                Debug.OutputDebug("More Games download skipped: {0}", e.Message);
            }
            finally
            {
                if (aPending != null)
                {
                    TryDelete(aPending);
                }
                if (aPointer != null)
                {
                    try
                    {
                        File.Delete(aPointer);
                    }
                    catch (IOException)
                    {
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                }
            }
        }

        private static bool IsImage(byte[] theBytes)
        {
            ReadOnlySpan<byte> aBytes = theBytes;
            return aBytes.Length >= 12 && (
                aBytes.StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                aBytes.StartsWith(new byte[] { 255, 216, 255 }) ||
                aBytes.StartsWith("GIF87a"u8) || aBytes.StartsWith("GIF89a"u8) || aBytes.StartsWith("BM"u8));
        }

        private static bool IsCatalogName(string theName)
        {
            return theName.StartsWith("catalog-", StringComparison.Ordinal) && Guid.TryParseExact(theName.Substring(8), "N", out _);
        }

        /// <summary>Deletes a generated cache folder, only ever one directly in net_content.</summary>
        private void TryDelete(string theDirectory)
        {
            if (Path.GetDirectoryName(Path.GetFullPath(theDirectory)) != mRoot)
            {
                return;
            }
            try
            {
                Directory.Delete(theDirectory, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public void Dispose()
        {
            mCancellation.Cancel();
            mClient.Dispose();
        }
    }
}
