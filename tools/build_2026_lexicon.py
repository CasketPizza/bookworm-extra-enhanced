#!/usr/bin/env python3
"""Build the English word-game list and educational definitions.

Usage: python tools/build_2026_lexicon.py dictionary-en.json enable2k.txt.gz wordnet.zip dictionary.jsonl.gz
Sources and licenses are documented in Bookworm/Content/dict/README.md.
"""

import gzip
import json
import re
import sys
from pathlib import Path
from zipfile import ZipFile


DICT_DIR = Path(__file__).resolve().parents[1] / "Bookworm" / "Content" / "dict"
INDEX_STRIDE = 256
WORD = re.compile(r"[a-z]+")
HEADWORD = re.compile(r"[^\W\d_]+")
FRONT_CODE = re.compile(r"([0-9]*)(.*)")
LABELS = re.compile(r"^(?:\([^)]+\)\s*)+")
PUNCTUATION = str.maketrans("‘’“”–—", "''\"\"--")
RARE = re.compile(r"\b(?:archaic|obsolete|rare|dated|dialectal|historical|nonstandard|misspelling|trademark|slang)\b")
HEADING = re.compile(r"^(?:terms? relating to\b|from .+:$|used in phrasal verbs:|the action of the verb\b)", re.I)
REFERENCE = re.compile(
    r"^(?P<kind>(?:a |the )?(?:feminine |masculine |neuter )?(?:plural|singular)|"
    r"(?:simple )?past(?: tense| and past participle)?|"
    r"(?:past|present) participle(?: and gerund)?|gerund|"
    r"(?:first|second|third)-person [^:]+?|(?:comparative|superlative)(?: degree| form)?|"
    r"(?:alternative|obsolete|archaic|dated|nonstandard) (?:letter-case |case )?(?:form|spelling)|"
    r"variant|synonym|inflected form|form|feminine|masculine)"
    r" of (?P<base>[^\W\d_]+)(?=$|[ .,:;(])"
)
VARIANT = re.compile(
    r"^(?i:(?:a )?(?:non-oxford |oxford |british |english |uk |us |and |standard |dialectal |"
    r"elongated |pronunciation |rare |less common, sometimes deprecated |liturgical or variant )+"
    r"(?:spelling|form) of )(?P<base>[^\W\d_]+)(?=$|[ .,:;(])"
)
NON_DEFINITION = re.compile(
    r"^(?:(?:an? |the )?(?:(?:\w+ ){0,2})?(?:acronym|abbreviation|initialism|contraction|clipping|"
    r"ellipsis|short form|shortening|misconstruction|misspelling|eye dialect|"
    r"(?:alternative|obsolete|archaic|dated|nonstandard) (?:form|spelling)) (?:of|for)\b|"
    r"(?:a |an )?(?:surname|given name)\b|same as\b|see(?: also)?\s+[a-z-]+[.!]?$)",
    re.I,
)
TRAILING_GRAMMAR = re.compile(r"(?:[;:.]\s*|\s+)plural of [^\W\d_]+\.?$", re.I)
PUBLISHED_POS = {"adjective": "adj", "adverb": "adv"}
LEXICAL_POS = {
    "adj", "adv", "art", "aux", "conj", "det", "intj", "noun", "num",
    "part", "particle", "postp", "prep", "pron", "verb",
}

# Individual additions verified in Merriam-Webster's Scrabble Word Finder.
MODERN_WORDS = set("""
    blog blogged blogging blogs
    chatbot chatbots cosplay cosplayed cosplaying cosplays deepfake deepfakes
    emoji emojis hangrier hangriest hangry hashtag hashtags meme memes
    podcast podcasted podcasting podcasts selfie selfies
    vlog vlogged vlogger vloggers vlogging vlogs
""".split())

# Edited explanations for common senses and modern words missing from WordNet.
# See the dictionary README for the references used for the modern entries.
COMMON_GLOSSES = {
    "bank": ("noun", "A business that holds and lends money; also, the land beside a river."),
    "be": ("verb", "To exist, or to have a particular identity, quality, or state."),
    "car": ("noun", "A motor vehicle, usually with four wheels, used mainly to carry people on roads."),
    "cat": ("noun", "A small domesticated feline, often kept as a pet."),
    "chatbot": ("noun", "A computer program that can converse with people by text or speech."),
    "cosplay": ("verb", "To dress up as a character from a book, game, film, or other work of fiction."),
    "deepfake": ("noun", "An image, recording, or video altered to make someone appear to say or do something they did not."),
    "do": ("verb", "To perform an action or carry out a task."),
    "dog": ("noun", "A domesticated mammal related to wolves, often kept as a pet or working animal."),
    "forex": ("noun", "The market for exchanging one country's currency for another's."),
    "hangry": ("adj", "Irritable or angry because of hunger."),
    "lead": ("verb", "To guide someone or something, often by going first or showing the way."),
    "meme": ("noun", "An image, phrase, or joke that spreads online, often with variations."),
    "mouse": ("noun", "A small rodent with a pointed nose and usually a long tail."),
    "nail": ("noun", "A hard covering at the end of a finger or toe; also, a pointed metal fastener."),
    "parsec": ("noun", "A unit of distance used in astronomy, equal to about 3.26 light-years."),
    "romcom": ("noun", "A comedy centered on a love story."),
    "run": ("verb", "To move on foot faster than walking, with both feet briefly off the ground in each stride."),
    "running": ("noun", "The activity of moving faster than walking, often for exercise or sport."),
    "saw": ("noun", "A tool with a toothed blade used to cut wood, metal, or other materials."),
    "selfie": ("noun", "A photograph you take of yourself, often with a phone camera."),
    "sitcom": ("noun", "A comedy series with recurring characters who find themselves in funny situations."),
    "tea": ("noun", "A drink made by steeping tea leaves in hot water."),
    "vlog": ("verb", "To publish videos as entries in an online journal."),
    "zero": ("noun", "The number that represents none or nothing."),
}


def read_original_words():
    words = set()
    previous = ""
    keep = 0
    for line in (DICT_DIR / "oed_encoded.txt").read_text(encoding="latin-1").splitlines():
        if not line.strip():
            continue
        prefix, suffix = FRONT_CODE.fullmatch(line.strip()).groups()
        if prefix:
            keep = int(prefix)
        previous = previous[:keep] + suffix
        words.add(previous.lower())
    return words


def read_game_words(path):
    with gzip.open(path, "rt", encoding="ascii") as source:
        words = {line.strip().lower() for line in source}
    return {word for word in words | MODERN_WORDS if 3 <= len(word) <= 20 and WORD.fullmatch(word)}


def clean_gloss(text):
    text = " ".join(text.translate(PUNCTUATION).split()).lstrip(", ")
    match = TRAILING_GRAMMAR.search(text)
    if match and not REFERENCE.match(text.lower()):
        text = text[:match.start()].rstrip(";:. ")
    return text


def direct_gloss(text):
    return (
        text and not HEADING.match(text) and not NON_DEFINITION.match(text)
        and not REFERENCE.match(text.lower()) and not VARIANT.match(text) and not text.endswith(":")
    )


def documented_inflections(word, forms, parts):
    """Use only Wiktionary forms consistent with ordinary English inflection."""
    candidates = {}
    for pos in ("noun", "verb"):
        if pos not in parts:
            continue
        for form in (word + "s", word + "es"):
            candidates.setdefault(form, pos)
        if word.endswith("y"):
            candidates.setdefault(word[:-1] + "ies", pos)
    if "verb" in parts:
        for suffix in ("ed", "ing"):
            candidates[word + suffix] = "verb"
            if word.endswith("e"):
                candidates[word[:-1] + suffix] = "verb"
            candidates[word + word[-1] + suffix] = "verb"
        if word.endswith("y"):
            candidates[word[:-1] + "ied"] = "verb"
    return [(form, candidates[form]) for form in forms if form in candidates and form != word]


def read_wiktionary(path, target_words):
    entries = {}
    inflections = {}
    with path.open(encoding="utf-8") as source:
        for line in source:
            entry = json.loads(line)
            word = entry.get("", "")
            parts = LEXICAL_POS.intersection(entry.get("p", []))
            if not HEADWORD.fullmatch(word) or word != word.lower() or not parts:
                continue
            senses = []
            for gloss in entry.get("d", []):
                text = clean_gloss(gloss)
                label = LABELS.match(text)
                body = text[label.end():].lstrip(", ") if label else text
                uncommon = bool(label and RARE.search(label.group().lower()))
                reference = REFERENCE.match(body[:1].lower() + body[1:])
                variant = VARIANT.match(body)
                if reference or variant:
                    # A few entries give a real explanation after the cross-reference.
                    base = (reference or variant)["base"]
                    _, _, explanation = body.partition(": ")
                    if direct_gloss(explanation) and not re.search(rf"\b{base}\b", explanation, re.I):
                        senses.append((uncommon, explanation, None, None))
                    elif base == base.lower():
                        kind = reference["kind"] if reference else "variant"
                        part = "noun" if kind.endswith(("plural", "singular")) else None
                        if "past" in kind or "participle" in kind or "person" in kind or kind == "gerund":
                            part = "verb"
                        senses.append((uncommon, base, part or "any", None))
                elif direct_gloss(body):
                    is_verb = "verb" in parts and (body.lower().startswith("to ") or
                        bool(label and re.search(r"\b(?:in)?transitive\b", label.group())))
                    sense_pos = "verb" if is_verb else next(iter(parts)) if len(parts) == 1 else None
                    senses.append((uncommon, body, None, sense_pos))
            if senses:
                entries[word] = sorted(senses, key=lambda sense: sense[0])
                for form, pos in documented_inflections(word, entry.get("f", []), parts):
                    if form in target_words:
                        inflections.setdefault(form, []).append((word, pos))
    return entries, inflections


def read_princeton_index(path):
    exceptions = {}
    frequencies = {}
    with ZipFile(path) as archive:
        for pos in ("noun", "verb", "adj", "adv"):
            for line in archive.read(f"wordnet/{pos}.exc").decode("ascii").splitlines():
                form, *bases = line.split()
                exceptions.setdefault(form, []).extend((base, pos) for base in bases)
        for line in archive.read("wordnet/index.sense").decode("ascii").splitlines():
            key, _, sense_number, count = line.split()
            frequencies[key] = (int(count), -int(sense_number))
    return frequencies, exceptions


def read_published_glosses(path, frequencies):
    wordnet = {}
    webster = {}
    with gzip.open(path, "rt", encoding="utf-8") as source:
        for order, line in enumerate(source):
            row = json.loads(line)
            word = row["word"]
            if word != word.lower() or not HEADWORD.fullmatch(word):
                continue
            gloss = LABELS.sub("", clean_gloss(row["definition"])).lstrip(", ")
            if not direct_gloss(gloss):
                continue
            if row["source"] == "webster1913":
                webster.setdefault(word, gloss)
            elif row["source"] == "oewn":
                pos = PUBLISHED_POS.get(row["pos"], row["pos"])
                sense = row["id"].rsplit("__", 1)[-1].replace(".", ":")
                count, sense_order = frequencies.get(f"{word}%{sense}", (0, -order))
                candidate = (count, sense_order, gloss)
                for key in ((word, pos), (word, None)):
                    if key not in wordnet or candidate > wordnet[key]:
                        wordnet[key] = candidate
    return wordnet, webster


def read_original_glosses():
    glosses = {}
    for line in (DICT_DIR / "oed_definitions.txt").read_text(encoding="cp1252").splitlines():
        fields = line.split(None, 1)
        if len(fields) == 2:
            word, definition = fields
            body = LABELS.sub("", clean_gloss(definition))
            if direct_gloss(body):
                glosses[word.lower()] = body
    return glosses


def choose_gloss(word, entries, ranked, exceptions, original, pos=None, trail=()):
    if word in trail or len(trail) >= 8:
        return ""
    common = COMMON_GLOSSES.get(word)
    if common and (pos is None or pos == common[0]):
        return common[1]
    wordnet = ranked.get((word, pos))
    if wordnet and (wordnet[0] > 0 or pos is not None):
        return wordnet[2]
    senses = entries.get(word, ())
    if pos and senses:
        senses = sorted(senses, key=lambda sense: (sense[3] not in (pos, None), sense[3] != pos, sense[0]))
    for _, value, reference_pos, _ in senses:
        if reference_pos is None:
            return value
        gloss = choose_gloss(value, entries, ranked, exceptions, original,
                             None if reference_pos == "any" else reference_pos, trail + (word,))
        if gloss:
            return gloss
    if wordnet:
        return wordnet[2]
    for base, base_pos in exceptions.get(word, ()):
        gloss = choose_gloss(base, entries, ranked, exceptions, original, base_pos, trail + (word,))
        if gloss:
            return gloss
    return original.get(word, "")


def write_words(words):
    previous = ""
    previous_keep = 0
    with (DICT_DIR / "oed_encoded_expanded.txt").open("w", encoding="ascii", newline="\n") as output:
        for word in sorted(words):
            keep = 0
            for prior_letter, letter in zip(previous, word):
                if prior_letter != letter:
                    break
                keep += 1
            prefix = "" if keep == previous_keep else str(keep)
            output.write(prefix + word[keep:].upper() + "\n")
            previous, previous_keep = word, keep


def write_definitions(definitions):
    data_path = DICT_DIR / "english_definitions.dat"
    index_path = DICT_DIR / "english_definitions.idx"
    rows = sorted((word.upper(), gloss) for word, gloss in definitions.items())
    with data_path.open("wb") as data, index_path.open("w", encoding="utf-8", newline="\n") as index:
        for number, (word, gloss) in enumerate(rows):
            if number % INDEX_STRIDE == 0:
                index.write(f"{word}\t{data.tell()}\n")
            if len(gloss) > 360:
                gloss = gloss[:357].rsplit(" ", 1)[0].rstrip(",;:") + "..."
            gloss = gloss[:1].upper() + gloss[1:]
            data.write(f"{word}\t{gloss}\n".encode("utf-8"))


def main():
    if len(sys.argv) != 5:
        raise SystemExit(__doc__)
    wiktionary, enable, princeton, published = map(Path, sys.argv[1:])
    original_words = read_original_words()
    candidates = read_game_words(enable)
    words_to_define = original_words | candidates
    entries, inflections = read_wiktionary(wiktionary, words_to_define)
    frequencies, exceptions = read_princeton_index(princeton)
    ranked, webster = read_published_glosses(published, frequencies)
    for form, bases in inflections.items():
        exceptions.setdefault(form, []).extend(bases)
    original = read_original_glosses()
    # Wiktionary is an English attestation source, but only its base-word links
    # are used for the definitions shown in the game.
    game_words = {word for word in candidates if choose_gloss(
        word, entries, ranked, exceptions, original)}
    references = {
        word: [sense for sense in senses if sense[2] is not None]
        for word, senses in entries.items() if any(sense[2] is not None for sense in senses)
    }
    definitions = {}
    for word in game_words | original_words:
        gloss = choose_gloss(word, references, ranked, exceptions, webster)
        if gloss:
            definitions[word] = gloss
    write_words(game_words)
    write_definitions(definitions)
    print(f"Word-game entries: {len(game_words):,}; new to Bookworm: {len(game_words - original_words):,}")
    print(f"Published definitions: {len(definitions):,} across both lists")
    print(f"Word-game coverage: {len(game_words & definitions.keys()):,} of {len(game_words):,}")
    print(f"Omitted {len(candidates - game_words):,} entries without a sourced English definition")


if __name__ == "__main__":
    main()
