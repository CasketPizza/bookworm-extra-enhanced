using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Sexy
{
    /// <summary>
    /// Sexy::Definitionator (0x17868, BookWormApp + 0xdc4): word definitions shown for the words the player
    /// makes, from dict/oed_definitions.txt ("WORD&lt;tab&gt;(n.) definition" per line).
    /// </summary>
    public class Definitionator : System.IDisposable
    {
        public BookWormApp mApp; // 0x04

        /// <summary>std::map&lt;string, string&gt; (0x08), sorted like the original's.</summary>
        public SortedDictionary<string, string> mDefinitions = new SortedDictionary<string, string>(System.StringComparer.Ordinal);

        private Stream mIndexedDefinitions;

        private readonly List<(string Word, long Offset)> mDefinitionIndex = new List<(string, long)>();

        public Definitionator(BookWormApp theApp)
        {
            mApp = theApp;
        }

        /// <summary>
        /// FUN_00017ae8: reads the definitions. Each line splits at its first space or tab; the rest, trimmed
        /// of spaces, tabs and line ends, is the definition. Lines missing either part are skipped.
        /// </summary>
        public void Load(string thePath)
        {
            byte[] aData = ContentFS.ReadAllBytes(thePath);
            if (aData == null)
            {
                return;
            }
            // The file is Windows-1252: its curly quotes (0x91-0x94) and dashes (0x96, 0x97) are control
            // characters in Latin-1 with no glyph in any font, so they'd draw blank. Use plain ones.
            string aText = Encoding.Latin1.GetString(aData)
                .Replace('\u0091', '\'').Replace('\u0092', '\'')
                .Replace('\u0093', '"').Replace('\u0094', '"')
                .Replace('\u0096', '-').Replace('\u0097', '-');
            foreach (string aLine in aText.Split('\n'))
            {
                if (aLine.Length == 0)
                {
                    continue;
                }
                int aSplit = aLine.IndexOfAny(new[] { ' ', '\t' });
                if (aSplit < 0)
                {
                    continue;
                }
                string aWord = aLine.Substring(0, aSplit);
                string aDefinition = aLine.Substring(aSplit).Trim(' ', '\t', '\r', '\n');
                if (aWord.Length != 0 && aDefinition.Length != 0)
                {
                    mDefinitions[aWord] = aDefinition;
                }
            }
            System.Console.Error.WriteLine("Loaded " + mDefinitions.Count + " definitions (" + thePath + ")");
        }

        /// <summary>
        /// Opens the large expanded dictionary for indexed, on-demand lookups. The definition file is sorted and
        /// stored uncompressed on Android so looking up one word does not load hundreds of thousands of entries
        /// into memory.
        /// </summary>
        public bool LoadIndexed(string thePath, string theIndexPath)
        {
            byte[] anIndexData = ContentFS.ReadAllBytes(theIndexPath);
            if (anIndexData == null)
            {
                return false;
            }
            string anIndexText = Encoding.UTF8.GetString(anIndexData);
            foreach (string aLine in anIndexText.Split('\n'))
            {
                int aSplit = aLine.IndexOf('\t');
                if (aSplit <= 0 || !long.TryParse(aLine.Substring(aSplit + 1).Trim(), out long anOffset))
                {
                    continue;
                }
                mDefinitionIndex.Add((aLine.Substring(0, aSplit), anOffset));
            }
            if (mDefinitionIndex.Count == 0)
            {
                return false;
            }
            mIndexedDefinitions = ContentFS.OpenRead(thePath);
            if (mIndexedDefinitions == null || !mIndexedDefinitions.CanSeek)
            {
                mIndexedDefinitions?.Dispose();
                mIndexedDefinitions = null;
                mDefinitionIndex.Clear();
                System.Console.Error.WriteLine("Expanded definitions need a seekable content stream (" + thePath + ")");
                return false;
            }
            System.Console.Error.WriteLine("Opened indexed expanded definitions (" + thePath + ")");
            return true;
        }

        /// <summary>FUN_0001796c: a word's definition, or "" when it has none.</summary>
        public string GetDefinition(string theWord)
        {
            if (mDefinitions.TryGetValue(theWord, out string aDefinition))
            {
                return aDefinition;
            }
            return GetIndexedDefinition(theWord);
        }

        private string GetIndexedDefinition(string theWord)
        {
            if (mIndexedDefinitions == null || mDefinitionIndex.Count == 0)
            {
                return "";
            }
            int aLow = 0;
            int aHigh = mDefinitionIndex.Count - 1;
            int anEntry = -1;
            while (aLow <= aHigh)
            {
                int aMiddle = aLow + (aHigh - aLow) / 2;
                int aCompare = System.String.CompareOrdinal(mDefinitionIndex[aMiddle].Word, theWord);
                if (aCompare <= 0)
                {
                    anEntry = aMiddle;
                    aLow = aMiddle + 1;
                }
                else
                {
                    aHigh = aMiddle - 1;
                }
            }
            if (anEntry < 0)
            {
                return "";
            }
            lock (mIndexedDefinitions)
            {
                mIndexedDefinitions.Position = mDefinitionIndex[anEntry].Offset;
                using (StreamReader aReader = new StreamReader(mIndexedDefinitions, Encoding.UTF8, false, 4096, true))
                {
                    // The generated sparse index has an entry every 256 rows.
                    for (int i = 0; i < 256; i++)
                    {
                        string aLine = aReader.ReadLine();
                        if (aLine == null)
                        {
                            break;
                        }
                        int aSplit = aLine.IndexOf('\t');
                        if (aSplit <= 0)
                        {
                            continue;
                        }
                        int aCompare = System.String.CompareOrdinal(aLine.Substring(0, aSplit), theWord);
                        if (aCompare == 0)
                        {
                            return aLine.Substring(aSplit + 1);
                        }
                        if (aCompare > 0)
                        {
                            break;
                        }
                    }
                }
            }
            return "";
        }

        public void Dispose()
        {
            mIndexedDefinitions?.Dispose();
            mIndexedDefinitions = null;
            mDefinitionIndex.Clear();
        }

        /// <summary>Sexy::Definitionator::size.</summary>
        public int Size()
        {
            return mDefinitions.Count;
        }
    }
}
