#!/usr/bin/env python3
"""Build the expanded definitions for both shipped English word lists.

Usage: python tools/build_2026_lexicon.py full-wiktionary-en.jsonl.gz wordnet.zip dictionary.jsonl.gz simplewiktionary.jsonl.gz core-wordnet.txt dictionary-en.json
Sources and licenses are documented in Bookworm/Content/dict/README.md.
"""

from collections import Counter, defaultdict
from dataclasses import dataclass
from functools import cache
import gzip
import json
import re
import sys
from pathlib import Path
from zipfile import ZipFile


DICT_DIR = Path(__file__).resolve().parents[1] / "Bookworm" / "Content" / "dict"
INDEX_STRIDE = 256
HEADWORD = re.compile(r"[^\W\d_]+")
BASE_WORD = re.compile(r"[^\W\d_]+(?:[ -][^\W\d_]+){0,3}")
FRONT_CODE = re.compile(r"([0-9]*)(.*)")
LABELS = re.compile(r"^(?:\([^)]+\)\s*)+")
PUNCTUATION = str.maketrans("‘’“”–—", "''\"\"--")
RARE = re.compile(r"\b(?:archaic|obsolete|rare|dated|dialect(?:al)?|historical|nonstandard|misspelling|trademark|slang|offensive)\b", re.I)
GRAMMAR = re.compile(r"\b(?:countable|uncountable|transitive|intransitive|ambitransitive|attributive|predicative|usually|chiefly|formal|informal|figurative|literally|by extension)\b", re.I)
HEADING = re.compile(r"^(?:terms? relating to\b|from .+:$|used in phrasal verbs:|the action of the verb\b)", re.I)
REFERENCE = re.compile(
    r"^(?:a |the )?(?P<kind>(?:feminine |masculine |neuter )?(?:plural|singular)|"
    r"(?:simple )?past(?: tense)?(?: and past participle)?|"
    r"(?:past|present) participle(?: and gerund)?|gerund|"
    r"(?:first|second|third)-person [^:]+?|(?:comparative|superlative)(?: degree| form)?|"
    r"(?:alternative|obsolete|archaic|dated|nonstandard) (?:letter-case |case )?(?:form|spelling)|"
    r"variant|synonym|inflected form|feminine|masculine|clipping)"
    r"(?: (?:form|form and past participle))? of (?P<base>[^\W\d_]+)(?=$|[ .,:;(])", re.I
)
VARIANT = re.compile(
    r"^(?i:(?:a )?(?:non-oxford |oxford |british |english |uk |us |and |standard |dialectal |"
    r"elongated |pronunciation |rare |less common, sometimes deprecated |liturgical or variant )+"
    r"(?:spelling|form) of )(?P<base>[^\W\d_]+)(?=$|[ .,:;(])"
)
NON_DEFINITION = re.compile(
    r"^(?:(?:an? |the )?(?:(?:English|informal|common|written|spoken) )?(?:acronym|abbreviation|initialism|contraction|clipping|"
    r"ellipsis|short form|shortening|misconstruction|misspelling|eye dialect|"
    r"(?:alternative|obsolete|archaic|dated|nonstandard) (?:form|spelling)) (?:of|for)\b|"
    r"(?:a |an )?(?:surname|given name)\b|same as\b|see(?: also)?\s+[\w -]+[.!]?$)",
    re.I,
)
TRAILING_GRAMMAR = re.compile(r"(?:[;:.]\s*|\s+)plural of [^\W\d_]+\.?$", re.I)
ABBREVIATION_REFERENCE = re.compile(
    r"^(?:an? |the )?(?:abbreviation|contraction|clipping|shortening|short form) (?:of|for) "
    r"(?:the word )?[\"']?(?P<base>[^\W\d_]+)(?:[\"']?[.!]?$|[\"']?[,;:])", re.I
)
PUBLISHED_POS = {"adjective": "adj", "adverb": "adv"}
LEXICAL_POS = {
    "adj", "adv", "art", "aux", "conj", "det", "intj", "name", "noun", "num",
    "part", "particle", "postp", "prep", "prep_phrase", "pron", "verb",
}

GLOSS_WORDS = re.compile(r"[a-z]+")
STOP_WORDS = set("a an the and or of to be is are for in on by as with which that from it any one used often usually very".split())
INFLECTION_TAGS = {"plural", "past", "participle", "gerund", "third-person", "comparative", "superlative"}

# Edited explanations for common senses and modern words missing from WordNet.
# See the dictionary README for the references used for the modern entries.
COMMON_GLOSSES = {
    "bank": ("noun", "A business that holds and lends money; also, the land beside a river."),
    "be": ("verb", "To exist, or to have a particular identity, quality, or state."),
    "blazoning": ("noun", "A formal description or depiction of a coat of arms according to heraldic rules."),
    "car": ("noun", "A motor vehicle, usually with four wheels, used mainly to carry people on roads."),
    "cat": ("noun", "A small domesticated feline, often kept as a pet."),
    "chatbot": ("noun", "A computer program that can converse with people by text or speech."),
    "cosplay": ("verb", "To dress up as a character from a book, game, film, or other work of fiction."),
    "deepfake": ("noun", "An image, recording, or video altered to make someone appear to say or do something they did not."),
    "do": ("verb", "To perform an action or carry out a task."),
    "dog": ("noun", "A domesticated mammal related to wolves, often kept as a pet or working animal."),
    "fluid extract": ("noun", "A concentrated liquid made by extracting the active ingredients of a medicinal plant, usually with alcohol."),
    "forex": ("noun", "The market for exchanging one country's currency for another's."),
    "hangry": ("adj", "Irritable or angry because of hunger."),
    "lead": ("verb", "To guide someone or something, often by going first or showing the way."),
    "matins": ("noun", "A Christian service of morning prayer."),
    "mattins": ("noun", "A Christian service of morning prayer."),
    "meme": ("noun", "An image, phrase, or joke that spreads online, often with variations."),
    "mouse": ("noun", "A small rodent with a pointed nose and usually a long tail."),
    "multimegawatts": ("noun", "Power totaling several million watts."),
    "nail": ("noun", "A hard covering at the end of a finger or toe; also, a pointed metal fastener."),
    "parsec": ("noun", "A unit of distance used in astronomy, equal to about 3.26 light-years."),
    "romcom": ("noun", "A comedy centered on a love story."),
    "run": ("verb", "To move on foot faster than walking, with both feet briefly off the ground in each stride."),
    "running": ("noun", "The activity of moving faster than walking, often for exercise or sport."),
    "saw": ("noun", "A tool with a toothed blade used to cut wood, metal, or other materials."),
    "seely": ("adj", "An archaic word for feeble, helpless, or deserving of pity."),
    "selfie": ("noun", "A photograph you take of yourself, often with a phone camera."),
    "sitcom": ("noun", "A comedy series with recurring characters who find themselves in funny situations."),
    "tea": ("noun", "A drink made by steeping tea leaves in hot water."),
    "vlog": ("verb", "To publish videos as entries in an online journal."),
    "zero": ("noun", "The number that represents none or nothing."),
}


def read_words(name):
    words = set()
    previous = ""
    keep = 0
    for line in (DICT_DIR / name).read_text(encoding="latin-1").splitlines():
        if not line.strip():
            continue
        prefix, suffix = FRONT_CODE.fullmatch(line.strip()).groups()
        if prefix:
            keep = int(prefix)
        previous = previous[:keep] + suffix
        words.add(previous.lower())
    return words


def clean_gloss(text):
    text = " ".join(text.translate(PUNCTUATION).split()).lstrip(", ")
    # Some dictionary templates leave a broken leading ordinal annotation.
    text = re.sub(r"^ordinal [a-z-]+\)\s*", "", text, flags=re.I)
    power = re.fullmatch(r"(?:the number )?10([⁰¹²³⁴⁵⁶⁷⁸⁹]+)\.?", text, re.I)
    if power:
        exponent = power[1].translate(str.maketrans("⁰¹²³⁴⁵⁶⁷⁸⁹", "0123456789"))
        return f"The number 1 followed by {exponent} zeros."
    match = TRAILING_GRAMMAR.search(text)
    if match and not REFERENCE.match(text.lower()):
        text = text[:match.start()].rstrip(";:. ")
    return text


def direct_gloss(text):
    return (
        text and not HEADING.match(text) and not NON_DEFINITION.match(text)
        and not REFERENCE.match(text.lower()) and not VARIANT.match(text) and not text.endswith(":")
    )


@dataclass(frozen=True, slots=True)
class Sense:
    gloss: str
    pos: str | None
    scope: int = 0
    core: bool = False
    count: int = 0
    order: int = 0


def unpack_gloss(gloss):
    text = clean_gloss(gloss)
    label = LABELS.match(text)
    if not label:
        return text, 0
    tags = label.group().strip()
    if RARE.search(tags):
        scope = 2
    else:
        # Grammatical labels say how a word is used; other labels may limit the
        # sense to a particular subject, region, register, or historical period.
        scope = int(bool(GLOSS_WORDS.search(GRAMMAR.sub("", tags.lower()))))
    return text[label.end():].lstrip(", "), scope


def base_reference(body, part=None):
    reference = REFERENCE.match(body) or VARIANT.match(body) or ABBREVIATION_REFERENCE.match(body)
    if not reference:
        return None
    kind = reference.groupdict().get("kind", "").lower()
    pos = None
    if re.search(r"\b(?:past|participle|person|gerund)\b", kind):
        pos = "verb"
    elif "plural" in kind or "singular" in kind:
        pos = part if part in ("noun", "num") else "noun"
    elif kind.startswith(("comparative", "superlative")):
        pos = "adv" if part == "adv" else "adj"
    base = reference["base"]
    tail = body[reference.end():].rstrip(".")
    if pos is None and tail.startswith(" ") and tail == tail.lower() and BASE_WORD.fullmatch(base + tail):
        base += tail
    return base, pos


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


def read_wiktionary(path, target_words, *, learner=False):
    entries = defaultdict(list)
    references = defaultdict(list)
    inflections = defaultdict(list)
    with gzip.open(path, "rt", encoding="utf-8") as source:
        for order, line in enumerate(source):
            entry = json.loads(line)
            if entry.get("lang_code") != "en":
                continue
            word, pos = entry["word"], entry["pos"]
            if not BASE_WORD.fullmatch(word) or pos not in LEXICAL_POS:
                continue
            for sense in entry.get("senses", ()):
                for gloss in sense.get("glosses", ()):
                    body, scope = unpack_gloss(gloss)
                    if RARE.search(" ".join(sense.get("tags", ()))):
                        scope = 2
                    elif sense.get("topics"):
                        scope = max(scope, 1)
                    reference = base_reference(body, pos)
                    if sense.get("form_of") or sense.get("alt_of"):
                        for link in sense.get("form_of") or sense["alt_of"]:
                            if BASE_WORD.fullmatch(link["word"]):
                                references[word].append((scope, order, link["word"], pos))
                            elif reference:
                                references[word].append((scope, order, *reference))
                        # No explanatory gloss for a form-only record.
                        continue
                    elif reference:
                        references[word].append((scope, order, *reference))
                        continue
                    elif not direct_gloss(body):
                        continue
                    if learner:
                        if len(GLOSS_WORDS.findall(body.lower())) < 3:
                            continue
                        # The learner dictionary often repeats the headword before the definition.
                        body = re.sub(rf"^(?:an? |the )?{re.escape(word)} (?:is|are) ", "", body, flags=re.I)
                        if not direct_gloss(body):
                            continue
                    entries[word].append(Sense(body, pos, scope, order=order))
            for form in entry.get("forms", ()):
                spelling = form.get("form")
                if spelling in target_words and spelling != word and INFLECTION_TAGS.intersection(form.get("tags", ())):
                    inflections[spelling].append((word, pos))
    return entries, references, inflections


def add_archived_entries(path, lexicon, target_words):
    """Use an older Wiktionary snapshot for entries omitted by the current extract."""
    with path.open(encoding="utf-8") as source:
        for order, line in enumerate(source):
            entry = json.loads(line)
            word = entry.get("", "")
            parts = LEXICAL_POS.intersection(entry.get("p", ()))
            if not BASE_WORD.fullmatch(word) or not parts:
                continue
            part = next(iter(parts)) if len(parts) == 1 else None
            for gloss in entry.get("d", ()):
                body, scope = unpack_gloss(gloss)
                reference = base_reference(body, part)
                if reference:
                    lexicon.wiki_refs[word].append((scope, order, *reference))
                elif direct_gloss(body):
                    pos = "verb" if "verb" in parts and body.lower().startswith("to ") else part
                    lexicon.wiki[word].append(Sense(body, pos, scope, order=order))
            for form, pos in documented_inflections(word, entry.get("f", ()), parts):
                if form in target_words:
                    lexicon.inflections[form].append((word, pos))


def read_princeton_index(path, core_path):
    exceptions = defaultdict(list)
    frequencies = {}
    core = set(re.findall(r"\[([^\]\s]+%[^\]\s]+)\]", core_path.read_text(encoding="utf-8-sig")))
    with ZipFile(path) as archive:
        for pos in ("noun", "verb", "adj", "adv"):
            for line in archive.read(f"wordnet/{pos}.exc").decode("ascii").splitlines():
                form, *bases = line.split()
                exceptions[form].extend((base, pos) for base in bases)
        for line in archive.read("wordnet/index.sense").decode("ascii").splitlines():
            key, _, sense_number, count = line.split()
            frequencies[key] = (key in core, int(count), int(sense_number))
    return frequencies, exceptions


def read_published_glosses(path, frequencies):
    wordnet = defaultdict(list)
    webster = defaultdict(list)
    with gzip.open(path, "rt", encoding="utf-8") as source:
        for order, line in enumerate(source):
            row = json.loads(line)
            word = row["word"]
            if not HEADWORD.fullmatch(word):
                continue
            gloss, scope = unpack_gloss(row["definition"])
            if not direct_gloss(gloss):
                continue
            pos = PUBLISHED_POS.get(row["pos"], row["pos"])
            if row["source"] == "webster1913":
                webster[word].append(Sense(gloss, pos, scope, order=order))
            elif row["source"] == "oewn":
                sense = row["id"].rsplit("__", 1)[-1].replace(".", ":")
                core, count, sense_order = frequencies.get(f"{word}%{sense}", (False, 0, 100 + order))
                wordnet[word].append(Sense(gloss, pos, scope, core, count, sense_order))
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


def senses_for(entries, word, pos):
    return [sense for sense in entries.get(word, ()) if pos is None or sense.pos in (None, pos)]


def wordnet_rank(sense):
    return sense.scope, not sense.core, -sense.count, sense.order


@cache
def keywords(gloss):
    return {word.removesuffix("s") if len(word) > 4 else word
            for word in GLOSS_WORDS.findall(gloss.lower()) if word not in STOP_WORDS}


def matching_gloss(editorial, published):
    """Reuse WordNet wording when there is clear overlap with the modern sense."""
    reference = keywords(editorial.gloss)
    best, best_score = None, 0.0
    for sense in published:
        if sense.scope > editorial.scope or editorial.pos not in (None, sense.pos):
            continue
        words = keywords(sense.gloss)
        shared = len(reference.intersection(words))
        if shared < 2:
            continue
        score = 2 * shared / (len(reference) + len(words))
        if score >= 0.55 and score > best_score:
            best, best_score = sense, score
    return best


def learner_gloss(learner_senses, published):
    """Use the learner dictionary to identify everyday meanings."""
    general = sorted((sense for sense in learner_senses if sense.scope == 0),
                     key=lambda sense: sense.order)
    if not general:
        return None

    favorite = general[0]
    match = matching_gloss(favorite, published)
    # A better-attested core sense can override dictionary order when the
    # learner dictionary independently lists the same meaning.
    if published and published[0].scope == 0 and published[0].core:
        strongest = published[0]
        if strongest.count >= max(6, 4 * (match.count if match else 0)):
            for candidate in general[1:]:
                if candidate.pos == strongest.pos and (
                        matching_gloss(candidate, published) == strongest
                        or (match is None and len(keywords(candidate.gloss).intersection(keywords(strongest.gloss))) >= 2)):
                    return candidate.gloss, "Simple English Wiktionary"
            if strongest.count >= 15 and strongest.pos == favorite.pos and len(strongest.gloss) <= max(120, 2 * len(favorite.gloss)):
                return strongest.gloss, "Open English WordNet"
    if match and len(match.gloss) <= max(100, 1.4 * len(favorite.gloss)):
        return match.gloss, "Open English WordNet"

    reference = keywords(favorite.gloss)
    same_pos = [sense for sense in published if sense.scope == 0 and sense.core
                and sense.pos == favorite.pos and keywords(sense.gloss).intersection(reference)]
    if len(reference) <= 4 and len(same_pos) == 1:
        return same_pos[0].gloss, "Open English WordNet"
    return favorite.gloss, "Simple English Wiktionary"


class Definitions:
    def __init__(self, learner, learner_refs, wordnet, wiki, wiki_refs, inflections, webster, original):
        self.learner = learner
        self.learner_refs = learner_refs
        self.wordnet = wordnet
        self.wiki = wiki
        self.wiki_refs = wiki_refs
        self.inflections = inflections
        self.webster = webster
        self.original = original

    def follow(self, links, pos, trail, max_scope):
        for scope, _, base, base_pos in sorted(links, key=lambda link: link[:2]):
            if scope <= max_scope and (pos is None or base_pos in (pos, None)):
                result = self.choose(base, base_pos or pos, trail)
                if result:
                    return result
        return None

    def choose(self, word, pos=None, trail=()):
        if word in trail or len(trail) >= 8:
            return None
        trail = (*trail, word)
        common = COMMON_GLOSSES.get(word)
        if common and (pos is None or pos == common[0]):
            return common[1], "edited"

        published = sorted(senses_for(self.wordnet, word, pos), key=wordnet_rank)
        learner_senses = senses_for(self.learner, word, pos)
        earliest = min((sense.order for sense in learner_senses if sense.scope == 0), default=float("inf"))
        early_links = [link for link in self.learner_refs.get(word, ()) if link[1] < earliest]
        result = self.follow(early_links, pos, trail, 0)
        if result:
            return result
        result = learner_gloss(learner_senses, published)
        if result:
            return result
        result = self.follow(self.learner_refs.get(word, ()), pos, trail, 0)
        if result:
            return result

        wiki = min(senses_for(self.wiki, word, pos), key=lambda sense: (sense.scope, sense.order), default=None)
        reference = self.wiki_refs.get(word, ())
        if published and published[0].scope == 0 and published[0].core:
            return published[0].gloss, "Open English WordNet"
        # A documented inflection is usually a better reading than a rare
        # independent sense. Earlier direct senses and tagged corpus usage can
        # still establish a separate common meaning for an inflected spelling.
        grammatical = [link for link in reference if link[3] is not None
                       and (wiki is None or wiki.scope > 0 or link[1] <= wiki.order)]
        if grammatical and not (published and published[0].scope == 0 and published[0].count >= 5):
            result = self.follow(grammatical, pos, trail, 0)
            if result:
                return result

        if wiki and wiki.scope == 0:
            match = matching_gloss(wiki, published)
            if match:
                return match.gloss, "Open English WordNet"
            if published and published[0].scope == 0 and (
                    len(published) == 1 or published[0].count >= 5):
                return published[0].gloss, "Open English WordNet"
            return wiki.gloss, "English Wiktionary"

        if published and (wiki is None and published[0].scope < 2 or published[0].scope == 0):
            return published[0].gloss, "Open English WordNet"
        result = self.follow(reference, pos, trail, 1)
        if result:
            return result
        for base, base_pos in self.inflections.get(word, ()):
            if pos is None or pos == base_pos:
                result = self.choose(base, base_pos, trail)
                if result:
                    return result
        learner = min(learner_senses, key=lambda sense: (sense.scope, sense.order), default=None)
        for sense, source in ((learner, "Simple English Wiktionary"), (wiki, "English Wiktionary"),
                              (published[0] if published else None, "Open English WordNet")):
            if sense:
                return sense.gloss, source
        historical = min(senses_for(self.webster, word, pos), key=lambda sense: (sense.scope, sense.order), default=None)
        if historical:
            return historical.gloss, "Webster 1913"
        if word in self.original:
            return self.original[word], "Original Bookworm"
        result = self.follow(reference, pos, trail, 2)
        if result:
            return result
        # Some headwords have different parts of speech across dictionaries.
        # Use the documented base if the expected part of speech is unavailable.
        neutral_links = [(scope, order, base, None) for scope, order, base, base_pos in reference
                         if base_pos in ("adj", "adv", "num") and pos is None]
        return self.follow(neutral_links, pos, trail, 2)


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
            if gloss[-1].isalnum():
                gloss += "."
            data.write(f"{word}\t{gloss}\n".encode("utf-8"))


def main():
    if len(sys.argv) != 7:
        raise SystemExit(__doc__)
    wiktionary, princeton, published, simple, core, archived = map(Path, sys.argv[1:])
    original_words = read_words("oed_encoded.txt")
    game_words = read_words("oed_encoded_expanded.txt")
    words_to_define = original_words | game_words
    entries, references, inflections = read_wiktionary(wiktionary, words_to_define)
    learner, learner_refs, _ = read_wiktionary(simple, words_to_define, learner=True)
    frequencies, exceptions = read_princeton_index(princeton, core)
    wordnet, webster = read_published_glosses(published, frequencies)
    for form, bases in inflections.items():
        exceptions[form].extend(bases)
    lexicon = Definitions(learner, learner_refs, wordnet, entries, references, exceptions, webster,
                          read_original_glosses())
    definitions = {}
    sources = Counter()

    def define_remaining():
        for word in sorted(words_to_define - definitions.keys()):
            result = lexicon.choose(word)
            if not result:
                result = lexicon.choose(word.capitalize()) or lexicon.choose(word.upper())
            if result:
                gloss, source = result
                definitions[word] = gloss
                sources[source] += 1

    define_remaining()
    add_archived_entries(archived, lexicon, words_to_define - definitions.keys())
    define_remaining()
    # Legacy Bookworm contains English names and borrowings in all caps.
    # Recover mixed-case headwords from their attested spellings when needed.
    missing = words_to_define - definitions.keys()
    spellings = sorted({word for lookup in (learner, wordnet, entries, references, webster)
                        for word in lookup if word != word.lower() and word.lower() in missing})
    for spelling in spellings:
        word = spelling.lower()
        if word not in definitions:
            result = lexicon.choose(spelling)
            if result:
                gloss, source = result
                definitions[word] = gloss
                sources[source] += 1
    write_definitions(definitions)
    print(f"Sourced definitions: {len(definitions):,} of {len(words_to_define):,} across both lists")
    print(f"Word-game coverage: {len(game_words & definitions.keys()):,} of {len(game_words):,}")
    print(f"Original list coverage: {len(original_words & definitions.keys()):,} of {len(original_words):,}")
    for source, count in sources.most_common():
        print(f"{source}: {count:,}")
    for label, words in (("Word-game", game_words), ("Original", original_words)):
        missing = sorted(words - definitions.keys())
        if missing:
            print(f"{label} missing examples: {', '.join(missing[:30])}")


if __name__ == "__main__":
    main()
