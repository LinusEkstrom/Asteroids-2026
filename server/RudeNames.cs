using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Asteroids.Server;

/// <summary>Recognizes nicknames that are rude in Swedish or English. It stops the obvious ones, and somebody who really wants to can still get around it.</summary>
public static partial class RudeNames
{
    // A star stands for any letters, also none. Words without one only count on their own, so that Scunthorpe and Hancock are fine.
    // Words that are also harmless in the other language, or are names, are left out on purpose: slut, sex, fan, prick, Dick.
    // Write new words in lower case, with å, ä and ö but no other accents.
    private const string Words = """
        *fuck* fuk fck shit shits shitty shithead *bullshit cunt cunts bitch* *bitch *bitches whore whores *whore
        ass asses arse *asshole* *arsehole* *dickhead* *cocksuck* cock cocks pussy pussies penis vagina dildo dildos tits titties boobs
        cum cumshot jizz wank *wanker* twat twats bastard slutty sluts blowjob* handjob* anal anus porn porno
        rape raped raper rapist rapists pedo pedos *pedofil* *pedophil* *paedophil*
        *nigger* *nigga* *faggot* fag fags retard retards retarded tranny chink chinks spic spics gook gooks paki pakis
        nazi nazis nazist nazister *hitler* heil kkk

        fitta* *fitta *fittor kuk kuken kukar kukhuvud* kuksug* *knulla* knull hora horan horor horunge*
        röv röven rövhål* rövknull* runka runkar runkare porr porrig kåt kåta luder ludret subba subban slampa slampan slampor
        neger negern negrer negrerna blatte blattar svartskalle svartskallar bögjävel* bögjävlar cpunge cpungar
        våldta våldtar våldtäkt* våldtog
        """;

    private static readonly Regex Rude = new(
        $"^(?:{string.Join('|', Words.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(w => w.Replace("*", ".*")))})$",
        RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

    public static bool IsRude(string name)
    {
        var plain = WithoutDisguise(name);
        // Digits and signs can stand for letters, as in sh1t, or be something around the word, as in shit1.
        return new[] { plain, string.Concat(plain.Select(LetterFor)) }.Any(text =>
        {
            var words = NotLetters().Split(text).Where(w => w.Length > 0).ToList();
            return words.Concat(words.SelectMany(w => NewWord().Split(w))).Concat(SpelledOut(words))
                .Select(w => w.ToLowerInvariant())
                // Nobody spells with three of the same letter, so shiiit is shit, and asss is ass.
                .SelectMany(w => new[] { w, Stretched().Replace(w, "$1"), Stretched().Replace(w, "$1$1") })
                .Any(Rude.IsMatch);
        });
    }

    /// <summary>Turns fancy letters and look-alikes into ordinary ones. Å, ä and ö are letters of their own: kåt isn't Kat.</summary>
    private static string WithoutDisguise(string name)
    {
        var plain = new StringBuilder();
        foreach (var letter in name.Normalize(NormalizationForm.FormKC))
        {
            if ("åäöÅÄÖ".Contains(letter)) plain.Append(letter);
            else if ("аеорсхкіѕАЕОРСХКІЅТН".IndexOf(letter) is >= 0 and var cyrillic) plain.Append("aeopcxkisAEOPCXKISTH"[cyrillic]);
            // Half of a character outside the usual ones, such as an emoji, can't be taken apart on its own.
            else if (char.IsSurrogate(letter)) plain.Append(letter);
            else foreach (var part in letter.ToString().Normalize(NormalizationForm.FormKD))
                if (CharUnicodeInfo.GetUnicodeCategory(part) != UnicodeCategory.NonSpacingMark) plain.Append(part);
        }
        return plain.ToString();
    }

    private static char LetterFor(char sign) => "013457@$!".IndexOf(sign) is >= 0 and var i ? "oieastasi"[i] : sign;

    /// <summary>Puts letters that stand alone together, as in f u c k.</summary>
    private static IEnumerable<string> SpelledOut(List<string> words)
    {
        var word = "";
        foreach (var next in words.Append("  "))
        {
            if (next.Length == 1) word += next;
            else
            {
                if (word.Length > 2) yield return word;
                word = "";
            }
        }
    }

    [GeneratedRegex(@"\P{L}+")]
    private static partial Regex NotLetters();

    /// <summary>Between the words in BigShip.</summary>
    [GeneratedRegex(@"(?<=\p{Ll})(?=\p{Lu})")]
    private static partial Regex NewWord();

    [GeneratedRegex(@"(.)\1{2,}")]
    private static partial Regex Stretched();
}
