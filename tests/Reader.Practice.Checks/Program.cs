using Reader.Application;
using Reader.Domain;

try
{
    var bookmark = new Bookmark("story", "uk", 3, "uk.base.1");
    var item = new PracticeItem("uk.transfer.1", "recipient", "Марко дає ___ листа.",
        ["брату", "братові"], "Both answers are dative singular.");
    var policy = new PracticePolicy(
        [new("братом", "This is instrumental singular. The recipient takes the dative.")],
        ["Identify who receives the letter."],
        IgnoreAcuteAccent: true);
    var session = new PracticeSession(item, bookmark, policy);
    Check(session.Prompt == item.Prompt, "The session retains the shared prompt.");
    var miss = session.SubmitChoice(session.Choices.ToList().IndexOf("братом"));
    Check(miss.Result == PracticeResult.Partial && miss.Explanation.Contains("instrumental"),
        "A curated distractor gets specific partial feedback.");
    Check(session.RevealHint() == policy.Hints[0], "The curated hint is available.");
    var assisted = session.SubmitTyped("  бра́тові  ");
    Check(assisted.Result == PracticeResult.Correct && assisted.UsedHint && assisted.IsRetry,
        "Normalized typed production records hint use and retry.");
    Check(session.Attempts.SequenceEqual([miss, assisted]), "Retry preserves the first miss.");
    Check(ReferenceEquals(session.ReturnBookmark, bookmark), "The original bookmark is returned.");
    var independent = new PracticeSession(item, bookmark, policy).SubmitTyped("брату");
    Check(independent.Result == PracticeResult.Correct && !independent.UsedHint && !independent.IsRetry,
        "The other recipient form is accepted independently.");

    var verbatim = new PracticeSession(item, bookmark, policy with { VerbatimTarget = "братові" });
    var alternative = verbatim.SubmitTyped("брату");
    Check(alternative.Result == PracticeResult.ValidAlternative && alternative.Expected.Contains("братові"),
        "A grammatical alternative receives distinct verbatim feedback.");
    Check(verbatim.SubmitTyped("братові").Result == PracticeResult.Correct, "The recorded target is accepted.");

    var latin = new PracticeItem("la.case", "recipient", "Name the case of puellae.", ["dative"],
        "The dative identifies a recipient.");
    var ambiguous = new PracticeSession(latin, bookmark, new PracticePolicy([], [],
        AmbiguityExplanation: "Without context, puellae could have several readings."));
    Check(ambiguous.SubmitTyped("dative").Result == PracticeResult.Unassessable,
        "An unsupported distinction earns no credit or penalty.");

    var macron = new PracticeItem("la.form", "recipient", "Supply the recipient.", ["amīcō"], "Use the dative.");
    var strict = new PracticeSession(macron, bookmark, new PracticePolicy([], []));
    Check(strict.SubmitTyped("amico").Result == PracticeResult.Retry, "Length is preserved by default.");
    Check(strict.SubmitTyped("ami\u0304co\u0304").Result == PracticeResult.Correct, "NFC is applied.");
    var lenient = new PracticeSession(macron, bookmark, new PracticePolicy([], [], IgnoreMacron: true));
    Check(lenient.SubmitTyped("amico").Result == PracticeResult.Correct, "Optional length can be ignored.");

    var apostrophe = new PracticeItem("uk.apostrophe", "recipient", "Supply the form.", ["п’ять", "їй"],
        "Keep the spelling of the Ukrainian forms.");
    var spelling = new PracticeSession(apostrophe, bookmark,
        new PracticePolicy([], [], NormalizeApostrophes: true, IgnoreAcuteAccent: true));
    Check(spelling.SubmitTyped("п'ять").Result == PracticeResult.Correct, "Configured apostrophes are equivalent.");
    Check(spelling.SubmitTyped("ій").Result == PracticeResult.Retry, "Normalizing accents preserves Ukrainian letters.");
    Check(session.Attempts[0].Mode == PracticeMode.Choice && assisted.Mode == PracticeMode.Typed,
        "Changing modes preserves the evidence type of each attempt.");

    Console.WriteLine("Practice checks passed.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
