# English word and definition data

**Word Game List** uses ENABLE 2K, a public-domain word list compiled by
Alan Beale and M. Cooper for Scrabble-style games, plus individually verified
modern words. Entries must also have a substantive meaning in an English
dictionary source; established English loanwords such as *croissant* remain
playable. This is an independent list, with Bookworm's three-letter
minimum. It is not an exact copy of either commercial game's current list.
The original Bookworm word list is still available with this setting off.

**Expanded Definitions** works with either word list. The app reads the
UTF-8 definitions and byte offsets in `english_definitions.dat` and `.idx`
on demand. The generator uses everyday senses from
[Simple English Wiktionary](https://simple.wiktionary.org/) and cross-checks
them against [Open English WordNet 2025+](https://en-word.net/downloads)
and Princeton's Core WordNet and corpus sense counts. It prefers
general-use meanings over specialized, dialectal, and obsolete senses.
English Wiktionary fills gaps in modern coverage, and
[Webster's Revised Unabridged Dictionary (1913)](https://www.gutenberg.org/ebooks/29765)
is a historical fallback. Documented inflections and variants can use
the meaning of their base word. The word lists are unchanged. The
original Bookworm definitions remain available with this setting off.

## Rebuilding expanded definitions

Download the [English Wiktionary extract](https://kaikki.org/dictionary/English/kaikki.org-dictionary-English.jsonl.gz)
as `full-wiktionary-en.jsonl.gz`, the
[Simple English Wiktionary extract](https://kaikki.org/simplewiktionary/raw-wiktextract-data.jsonl.gz)
as `simplewiktionary.jsonl.gz`,
[wordnet.zip](https://raw.githubusercontent.com/nltk/nltk_data/gh-pages/packages/corpora/wordnet.zip),
[core-wordnet.txt](https://wordnetcode.princeton.edu/standoff-files/core-wordnet.txt),
[dictionary.jsonl.gz](https://raw.githubusercontent.com/CloudBytes-Academy/English-Dictionary-Open-Source/main/v2/dictionary.jsonl.gz),
and the [archived compact extract](https://gitlab.com/tdulcet/compact-dictionary/-/raw/main/wiktionary/dictionary-en.json)
as `dictionary-en.json`.
From the repository root:

```text
python tools/build_2026_lexicon.py full-wiktionary-en.jsonl.gz wordnet.zip dictionary.jsonl.gz simplewiktionary.jsonl.gz core-wordnet.txt dictionary-en.json
```

See the [ENABLE 2K release notice](https://github.com/BartMassey/wordlists/blob/main/README-enable2k.txt)
for its public-domain dedication. The additions were checked against
[Merriam-Webster's Scrabble Word Finder](https://scrabble.merriam.com/),
which also serves as a reference for edited explanations of modern words
such as *selfie*, *deepfake*, and *chatbot*. The edited glosses are paraphrases.
Edited senses for specialized and historical terms draw on Merriam-Webster's
entries for [*blazon*](https://www.merriam-webster.com/dictionary/blazon),
[*fluid extract*](https://www.merriam-webster.com/dictionary/fluidextract),
[*matins*](https://www.merriam-webster.com/dictionary/matins), and
[*seely*](https://www.merriam-webster.com/dictionary/seely). The power unit
*megawatt* follows the SI definition of *mega* as one million.

Webster's 1913 data comes from Project Gutenberg via the Online Plain Text
English Dictionary (OPTED), the SourceForge MySQL English Dictionary, and
the [English Dictionary Open Source v2 export](https://github.com/CloudBytes-Academy/English-Dictionary-Open-Source).
The underlying Webster's text remains in the public domain in the U.S.
The same export supplies the modern Open English WordNet glosses. The
[export's data notices](https://github.com/CloudBytes-Academy/English-Dictionary-Open-Source/blob/main/v2/LICENSE-DATA.md)
describe the sources and terms. Bookworm selects a sense, normalizes and
sometimes shortens its gloss, and may reuse it for a related form.

Open English WordNet 2025+, copyright (c) 2019-present, The Open English
WordNet Team, is licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
Citation: John P. McCrae, Alexandre Rademaker, Francis Bond, Ewa Rudnicka,
and Christiane Fellbaum (2019), [English WordNet 2019 – An Open-Source
WordNet for English](https://aclanthology.org/2019.gwc-1.31/).

English and Simple English Wiktionary extracts are from [Kaikki.org](https://kaikki.org/),
via Tatu Ylönen's [Wiktextract](https://aclanthology.org/2022.lrec-1.140/).
An older snapshot from [compact-dictionaries](https://github.com/tdulcet/compact-dictionaries)
supplies entries missing from the current extract.
The corresponding headword or base-word pages on [English Wiktionary](https://en.wiktionary.org/)
and [Simple English Wiktionary](https://simple.wiktionary.org/) provide entry
histories and attribution to the Wiktionary contributors. The Wiktionary-derived
text in the generated definitions is licensed under
[Creative Commons Attribution-ShareAlike 4.0](https://creativecommons.org/licenses/by-sa/4.0/).

Princeton's [Core WordNet](https://wordnetcode.princeton.edu/standoff-files/core-wordnet.txt)
is described in Jordan Boyd-Graber, Christiane Fellbaum, Daniel Osherson,
and Robert Schapire (2006), *Adding Dense, Weighted Connections to WordNet*.

## Open English WordNet / WordNet 3.1 notice

This software and database is being provided to you, the LICENSEE, by
the Open English Wordnet team under the Creative Commons Attribution 4.0
International License (CC-BY 4.0).

Open English Wordnet 2023 Copyright 2023 by the Open English Wordnet team.

Permission to use, copy, modify and distribute this software and
database and its documentation for any purpose and without fee or
royalty is hereby granted, provided that you agree to comply with
the following copyright notice and statements, including the disclaimer,
and that the same appear on ALL copies of the software, database and
documentation, including modifications that you make for internal
use or for distribution.

WordNet 3.1 Copyright 2011 by Princeton University. All rights reserved.

THIS SOFTWARE AND DATABASE IS PROVIDED "AS IS" AND PRINCETON
UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES, EXPRESS OR
IMPLIED. BY WAY OF EXAMPLE, BUT NOT LIMITATION, PRINCETON
UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES OF MERCHANT-
ABILITY OR FITNESS FOR ANY PARTICULAR PURPOSE OR THAT THE USE
OF THE LICENSED SOFTWARE, DATABASE OR DOCUMENTATION WILL NOT
INFRINGE ANY THIRD PARTY PATENTS, COPYRIGHTS, TRADEMARKS OR
OTHER RIGHTS.

The name of Princeton University or Princeton may not be used in
advertising or publicity pertaining to distribution of the software
and/or database. Title to copyright in this software, database and
any associated documentation shall at all times remain with
Princeton University and LICENSEE agrees to preserve same.

## WordNet 3.0 license

This software and database is being provided to you, the LICENSEE, by
Princeton University under the following license. By obtaining, using
and/or copying this software and database, you agree that you have
read, understood, and will comply with these terms and conditions.:

Permission to use, copy, modify and distribute this software and
database and its documentation for any purpose and without fee or
royalty is hereby granted, provided that you agree to comply with
the following copyright notice and statements, including the disclaimer,
and that the same appear on ALL copies of the software, database and
documentation, including modifications that you make for internal
use or for distribution.

WordNet 3.0 Copyright 2006 by Princeton University. All rights reserved.

THIS SOFTWARE AND DATABASE IS PROVIDED "AS IS" AND PRINCETON
UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES, EXPRESS OR
IMPLIED. BY WAY OF EXAMPLE, BUT NOT LIMITATION, PRINCETON
UNIVERSITY MAKES NO REPRESENTATIONS OR WARRANTIES OF MERCHANT-
ABILITY OR FITNESS FOR ANY PARTICULAR PURPOSE OR THAT THE USE
OF THE LICENSED SOFTWARE, DATABASE OR DOCUMENTATION WILL NOT
INFRINGE ANY THIRD PARTY PATENTS, COPYRIGHTS, TRADEMARKS OR
OTHER RIGHTS.

The name of Princeton University or Princeton may not be used in
advertising or publicity pertaining to distribution of the software
and/or database. Title to copyright in this software, database and
any associated documentation shall at all times remain with
Princeton University and LICENSEE agrees to preserve same.
