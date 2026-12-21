using Microsoft.Data.Sqlite;
using Reader.Application;
using Reader.Domain;
using Reader.Storage;

var folder = Path.Combine(Path.GetTempPath(), $"reader-profile-checks-{Guid.NewGuid():N}");
Directory.CreateDirectory(folder);
var database = Path.Combine(folder, "profile.db");
var time = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
var recognition = new SkillKey("uk", "recipient", "give-dative", SkillMode.Recognition);
var production = recognition with { Mode = SkillMode.Production };
var latin = production with { Language = "la" };
var settings = new ReaderSettings(1.5, 0.8, false);
var firstPosition = new ReadingPosition(new Bookmark("work", "uk", 1, "line-a"), "base", 20);
var lastPosition = new ReadingPosition(new Bookmark("work", "la", 2, "line-b"), "past", 30);

try
{
    IProfileStore store = new SqliteProfileStore(database);
    Check(store.GetPosition() is null && store.GetSettings() == new ReaderSettings(1, 1, true), "new profile defaults");
    store.SaveSettings(settings);
    store.SavePosition(firstPosition);
    store.SavePosition(lastPosition);
    var first = Create("first", recognition) with
    {
        OccurredAt = time.ToOffset(TimeSpan.FromHours(3)),
        SelectedChoice = "authored choice"
    };
    Check(store.RecordAttempt(first), "first attempt");
    var schedule = store.GetSchedule(recognition);
    Check(schedule is { Step: 0, FreshSuccesses: 1 }
          && schedule.DueUtc == time.AddDays(1), "first fresh success");
    store = new SqliteProfileStore(database);
    Check(store.GetSettings() == settings && store.GetPosition() == lastPosition
          && store.GetPosition("work", "uk") == firstPosition, "restart restores settings and positions");
    Check(!store.RecordAttempt(first) && store.GetSchedule(recognition) == schedule, "duplicate after restart");

    var repeated = Create("same-scene", recognition) with { ItemId = "variant" };
    Check(store.RecordAttempt(repeated) && store.GetSchedule(recognition) is
        { Step: 0, IndependentSuccesses: 2, FreshSuccesses: 1 }, "same scene grants no advancement");
    var candidate = new TransferExample("work", "transfer", "transfer-item");
    Check(store.ChooseTransfer(recognition, [new("work", "original", "variant"), candidate]) == candidate,
        "transfer selects different scene");
    Check(store.ChooseTransfer(recognition, [new("work", "original", "variant")]) is null,
        "cannot return an already seen scene as transfer");

    for (var step = 1; step <= 5; step++)
    {
        var transfer = Create($"transfer-{step}", recognition, $"new-scene-{step}");
        Check(store.RecordAttempt(transfer), "record transfer");
        var next = store.GetSchedule(recognition);
        Check(next?.Step == Math.Min(step, 4)
              && next.DueUtc == time.AddDays(new[] { 3, 7, 14, 30, 30 }[step - 1]), "full review ladder");
    }

    var miss = Create("miss", recognition, result: PracticeResult.Partial);
    Check(store.RecordAttempt(miss) && store.GetSchedule(recognition) is
        { Step: 3, Misses: 1 } missed && missed.DueUtc == time.AddDays(1), "miss steps down");
    var assisted = Create("assisted", recognition, result: PracticeResult.Correct, hint: true, retry: true);
    Check(store.RecordAttempt(assisted) && store.GetSchedule(recognition) is
        { Step: 3, Misses: 1, AssistedSuccesses: 1 } helped && helped.DueUtc == time.AddDays(1),
        "assisted retry retains initial miss");

    var prior = store.GetSchedule(recognition);
    Check(store.RecordAttempt(Create("ambiguous", recognition, result: PracticeResult.Unassessable))
          && store.RecordAttempt(Create("disputed", recognition, result: PracticeResult.Retry) with { Disputed = true })
          && store.GetSchedule(recognition) == prior, "ambiguous and disputed outcomes preserve schedule");
    Check(store.ChooseTransfer(production, [new("work", "original", "original-typed")]) is null
          && store.RecordAttempt(Create("same-scene-typed", production))
          && store.GetSchedule(production) is { Step: -1, IndependentSuccesses: 1, FreshSuccesses: 0 },
        "recognition exposure precludes fresh production credit on the same scene");
    Check(store.RecordAttempt(Create("production", production, "production-scene") with { SelectedChoice = "typed response" })
          && store.RecordAttempt(Create("latin", latin, result: PracticeResult.Retry))
          && store.GetSchedule(production) is { Step: 0, Misses: 0 }
          && store.GetSchedule(latin) is { Step: -1, Misses: 1 }
          && store.GetSchedule(recognition) == prior, "mode and language isolation");

    using var connection = new SqliteConnection($"Data Source={database};Pooling=False");
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = """
        SELECT utc_ticks, work_id, edition_id, revision, rubric_version, selected_choice FROM attempt WHERE id = 'first'
        """;
    using (var row = command.ExecuteReader())
        Check(row.Read() && row.GetInt64(0) == time.UtcTicks && row.GetString(1) == "work"
              && row.GetString(2) == "edition" && row.GetInt32(3) == 1 && row.GetString(4) == "rubric-v1"
              && row.GetString(5) == "authored choice", "attempt provenance and authored choice");
    command.CommandText = "SELECT selected_choice FROM attempt WHERE id = 'production'";
    Check(command.ExecuteScalar() is DBNull, "typed response is not retained");
    command.CommandText = """
        CREATE TRIGGER fail_schedule BEFORE UPDATE ON review_schedule
        BEGIN SELECT RAISE(ABORT, 'forced schedule failure'); END;
        """;
    command.ExecuteNonQuery();
    var rollback = Create("rollback", recognition, "new");
    try
    {
        store.RecordAttempt(rollback);
        throw new Exception("Expected the schedule write to fail.");
    }
    catch (SqliteException e) when (e.SqliteErrorCode == 19)
    {
        Check(store.GetSchedule(recognition) == prior, "failed transaction preserves schedule");
    }
    command.CommandText = "DROP TRIGGER fail_schedule";
    command.ExecuteNonQuery();
    Check(store.RecordAttempt(rollback), "failed transaction rolled back attempt too");

    var simultaneous = Create("simultaneous", production, "concurrent-scene");
    var replay = await Task.WhenAll(Enumerable.Range(0, 4)
        .Select(_ => Task.Run(() => new SqliteProfileStore(database).RecordAttempt(simultaneous))));
    Check(replay.Count(recorded => recorded) == 1 && store.GetSchedule(production) is
        { FreshSuccesses: 2 }, "concurrent replay is atomic");
    Console.WriteLine("Profile checks passed.");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    return 1;
}
finally
{
    Directory.Delete(folder, recursive: true);
}

PracticeEvent Create(string id, SkillKey skill, string scene = "original",
    PracticeResult result = PracticeResult.Correct, bool hint = false, bool retry = false) =>
    new(id, time, skill, "work", "edition", 1, scene, id, "rubric-v1",
        new(skill.Mode == SkillMode.Recognition ? PracticeMode.Choice : PracticeMode.Typed,
            result, hint, retry, "Explain the answer", ["expected"]));

static void Check(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}
