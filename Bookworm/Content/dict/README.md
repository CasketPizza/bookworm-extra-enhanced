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
on demand. Definitions come primarily from [Open English WordNet 2025+](https://en-word.net/downloads),
with [Webster's Revised Unabridged Dictionary (1913)](https://www.gutenberg.org/ebooks/29765)
as a fallback and a small set of edited explanations. Princeton WordNet's
sense frequencies help select everyday meanings. Wiktionary helps verify
English words and link inflections and variants to their base words; its
definition text is not displayed. A missing definition does not make an
otherwise valid English word unplayable.

## Rebuilding the English data

Download [dictionary-en.json](https://gitlab.com/tdulcet/compact-dictionary/-/raw/main/wiktionary/dictionary-en.json),
[enable2k.txt.gz](https://raw.githubusercontent.com/BartMassey/wordlists/main/enable2k.txt.gz),
[wordnet.zip](https://raw.githubusercontent.com/nltk/nltk_data/gh-pages/packages/corpora/wordnet.zip),
and [dictionary.jsonl.gz](https://raw.githubusercontent.com/CloudBytes-Academy/English-Dictionary-Open-Source/main/v2/dictionary.jsonl.gz).
From the repository root:

```text
python tools/build_2026_lexicon.py dictionary-en.json enable2k.txt.gz wordnet.zip dictionary.jsonl.gz
```

See the [ENABLE 2K release notice](https://github.com/BartMassey/wordlists/blob/main/README-enable2k.txt)
for its public-domain dedication. The additions were checked against
[Merriam-Webster's Scrabble Word Finder](https://scrabble.merriam.com/),
which also serves as a reference for edited explanations of modern words
such as *selfie*, *deepfake*, and *chatbot*. The edited glosses are paraphrases.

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

English Wiktionary content is available under the
[Creative Commons Attribution-ShareAlike 3.0 Unported License](https://creativecommons.org/licenses/by-sa/3.0/)
and the [GNU Free Documentation License](https://www.gnu.org/licenses/fdl-1.3.html).
Wiktionary contributors are the authors; the
[compact-dictionaries project](https://github.com/tdulcet/compact-dictionaries)
preprocesses the data. Entry revision histories are available through
the corresponding headwords on [English Wiktionary](https://en.wiktionary.org/).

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
