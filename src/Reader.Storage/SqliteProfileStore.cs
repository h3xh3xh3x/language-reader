using Microsoft.Data.Sqlite;
using Reader.Application;
using Reader.Domain;

namespace Reader.Storage;

public sealed class SqliteProfileStore : IProfileStore
{
    private readonly string connectionString;

    public SqliteProfileStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = Path.GetFullPath(databasePath),
            Pooling = false
        }.ToString();

        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var getVersion = Command(connection, transaction, "PRAGMA user_version");
        var version = (long)getVersion.ExecuteScalar()!;
        if (version == 0)
        {
            using var create = Command(connection, transaction, InitialSchema);
            create.ExecuteNonQuery();
        }
        else if (version != 1)
            throw new InvalidOperationException($"Unsupported reader profile schema version {version}.");
        transaction.Commit();
    }

    public ReaderSettings GetSettings()
    {
        using var connection = Open();
        using var command = Command(connection, null,
            "SELECT text_scale, playback_speed, follow_audio FROM profile WHERE id = 1");
        using var row = command.ExecuteReader();
        if (!row.Read())
            throw new InvalidDataException("Reader settings are missing.");
        return new ReaderSettings(row.GetDouble(0), row.GetDouble(1), row.GetBoolean(2));
    }

    public void SaveSettings(ReaderSettings settings)
    {
        if (!double.IsFinite(settings.TextScale) || settings.TextScale <= 0
            || !double.IsFinite(settings.PlaybackSpeed) || settings.PlaybackSpeed <= 0)
            throw new ArgumentOutOfRangeException(nameof(settings), "Scale and playback speed must be finite and positive.");

        using var connection = Open();
        using var command = Command(connection, null, """
            UPDATE profile SET text_scale = $scale, playback_speed = $speed, follow_audio = $follow WHERE id = 1
            """, ("$scale", settings.TextScale), ("$speed", settings.PlaybackSpeed), ("$follow", settings.FollowAudio));
        command.ExecuteNonQuery();
    }

    public ReadingPosition? GetPosition()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT r.work_id, r.edition_id, r.revision, r.sentence_id, r.variant_id, r.audio_ms
            FROM reading_position r JOIN profile p ON r.work_id = p.last_work AND r.edition_id = p.last_edition
            WHERE p.id = 1
            """);
        return ReadPosition(command);
    }

    public ReadingPosition? GetPosition(string workId, string editionId)
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT work_id, edition_id, revision, sentence_id, variant_id, audio_ms
            FROM reading_position WHERE work_id = $work AND edition_id = $edition
            """, ("$work", workId), ("$edition", editionId));
        return ReadPosition(command);
    }

    public IReadOnlyList<ReadingPosition> ListPositions()
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT work_id, edition_id, revision, sentence_id, variant_id, audio_ms
            FROM reading_position ORDER BY work_id, edition_id
            """);
        using var rows = command.ExecuteReader();
        var positions = new List<ReadingPosition>();
        while (rows.Read())
            positions.Add(ReadPositionRow(rows));
        return positions;
    }

    public void SavePosition(ReadingPosition position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position.AudioPositionMs);
        var bookmark = position.Bookmark;
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var savePosition = Command(connection, transaction, """
            INSERT INTO reading_position (work_id, edition_id, revision, sentence_id, variant_id, audio_ms)
            VALUES ($work, $edition, $revision, $sentence, $variant, $audio)
            ON CONFLICT (work_id, edition_id) DO UPDATE SET
                revision = excluded.revision, sentence_id = excluded.sentence_id,
                variant_id = excluded.variant_id, audio_ms = excluded.audio_ms
            """, ("$work", bookmark.WorkId), ("$edition", bookmark.EditionId), ("$revision", bookmark.Revision),
            ("$sentence", bookmark.SentenceId), ("$variant", position.VariantId), ("$audio", position.AudioPositionMs));
        savePosition.ExecuteNonQuery();
        using var selectLast = Command(connection, transaction, """
            UPDATE profile SET last_work = $work, last_edition = $edition WHERE id = 1
            """, ("$work", bookmark.WorkId), ("$edition", bookmark.EditionId));
        selectLast.ExecuteNonQuery();
        transaction.Commit();
    }

    public bool RecordAttempt(PracticeEvent practice)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(practice.EventId);
        var attempt = practice.Attempt;
        var selectedChoice = attempt.Mode == PracticeMode.Choice ? practice.SelectedChoice : null;
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var insert = Command(connection, transaction, """
            INSERT INTO attempt (id, utc_ticks, language, concept, construction, skill_mode, work_id, edition_id,
                revision, scene_id, item_id, rubric_version, practice_mode, selected_choice, result, used_hint, is_retry, disputed)
            VALUES ($id, $utc, $language, $concept, $construction, $skill, $work, $edition,
                $revision, $scene, $item, $rubric, $mode, $choice, $result, $hint, $retry, $disputed)
            ON CONFLICT (id) DO NOTHING
            """, [
                .. SkillParameters(practice.Skill), ("$id", practice.EventId), ("$utc", practice.OccurredAt.UtcTicks),
                ("$work", practice.WorkId), ("$edition", practice.EditionId), ("$revision", practice.Revision),
                ("$scene", practice.SceneId), ("$item", practice.ItemId), ("$rubric", practice.RubricVersion),
                ("$mode", attempt.Mode.ToString()), ("$choice", (object?)selectedChoice ?? DBNull.Value),
                ("$result", attempt.Result.ToString()), ("$hint", attempt.UsedHint),
                ("$retry", attempt.IsRetry), ("$disputed", practice.Disputed)
            ]);
        if (insert.ExecuteNonQuery() == 0)
            return false;

        if (practice.Evidence != ReviewEvidence.ExposureOnly)
        {
            using var seen = Command(connection, transaction, """
                SELECT EXISTS (SELECT 1 FROM attempt
                    WHERE language = $language AND work_id = $work AND scene_id = $scene AND id <> $id)
                """, [
                    ("$language", practice.Skill.Language), ("$work", practice.WorkId),
                    ("$scene", practice.SceneId), ("$id", practice.EventId)
                ]);
            var freshScene = (long)seen.ExecuteScalar()! == 0;
            var current = ReadSchedule(connection, transaction, practice.Skill);
            var updated = ReviewPolicy.Apply(current, practice.Evidence, freshScene, practice.OccurredAt)!;
            WriteSchedule(connection, transaction, practice.Skill, updated);
        }

        transaction.Commit();
        return true;
    }

    public ReviewSchedule? GetSchedule(SkillKey skill)
    {
        using var connection = Open();
        return ReadSchedule(connection, null, skill);
    }

    public TransferExample? ChooseTransfer(SkillKey skill, IEnumerable<TransferExample> candidates)
    {
        using var connection = Open();
        using var command = Command(connection, null, """
            SELECT DISTINCT work_id, scene_id FROM attempt
            WHERE language = $language
            """, ("$language", skill.Language));
        using var rows = command.ExecuteReader();
        var seen = new HashSet<(string Work, string Scene)>();
        while (rows.Read())
            seen.Add((rows.GetString(0), rows.GetString(1)));
        return candidates.FirstOrDefault(example => !seen.Contains((example.WorkId, example.SceneId)));
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static ReadingPosition? ReadPosition(SqliteCommand command)
    {
        using var row = command.ExecuteReader();
        if (!row.Read())
            return null;
        return ReadPositionRow(row);
    }

    private static ReadingPosition ReadPositionRow(SqliteDataReader row)
    {
        var bookmark = new Bookmark(row.GetString(0), row.GetString(1), row.GetInt32(2), row.GetString(3));
        return new ReadingPosition(bookmark, row.GetString(4), row.GetInt32(5));
    }

    private static ReviewSchedule? ReadSchedule(SqliteConnection connection, SqliteTransaction? transaction, SkillKey skill)
    {
        using var command = Command(connection, transaction, """
            SELECT step, due_utc_ticks, independent, fresh, assisted, misses FROM review_schedule
            WHERE language = $language AND concept = $concept AND construction = $construction AND skill_mode = $skill
            """, SkillParameters(skill));
        using var row = command.ExecuteReader();
        if (!row.Read())
            return null;
        return new ReviewSchedule(row.GetInt32(0), new DateTimeOffset(row.GetInt64(1), TimeSpan.Zero),
            row.GetInt32(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5));
    }

    private static void WriteSchedule(SqliteConnection connection, SqliteTransaction transaction,
        SkillKey skill, ReviewSchedule schedule)
    {
        using var command = Command(connection, transaction, """
            INSERT INTO review_schedule
                (language, concept, construction, skill_mode, step, due_utc_ticks, independent, fresh, assisted, misses)
            VALUES ($language, $concept, $construction, $skill, $step, $due, $independent, $fresh, $assisted, $misses)
            ON CONFLICT (language, concept, construction, skill_mode) DO UPDATE SET
                step = excluded.step, due_utc_ticks = excluded.due_utc_ticks, independent = excluded.independent,
                fresh = excluded.fresh, assisted = excluded.assisted, misses = excluded.misses
            """, [
                .. SkillParameters(skill), ("$step", schedule.Step), ("$due", schedule.DueUtc.UtcTicks),
                ("$independent", schedule.IndependentSuccesses), ("$fresh", schedule.FreshSuccesses),
                ("$assisted", schedule.AssistedSuccesses), ("$misses", schedule.Misses)
            ]);
        command.ExecuteNonQuery();
    }

    private static (string Name, object Value)[] SkillParameters(SkillKey skill) =>
        [("$language", skill.Language), ("$concept", skill.Concept),
         ("$construction", skill.Construction), ("$skill", skill.Mode.ToString())];

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command;
    }

    private const string InitialSchema = """
        CREATE TABLE profile (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            text_scale REAL NOT NULL,
            playback_speed REAL NOT NULL,
            follow_audio INTEGER NOT NULL,
            last_work TEXT,
            last_edition TEXT
        );
        INSERT INTO profile (id, text_scale, playback_speed, follow_audio) VALUES (1, 1, 1, 1);
        CREATE TABLE reading_position (
            work_id TEXT NOT NULL,
            edition_id TEXT NOT NULL,
            revision INTEGER NOT NULL,
            sentence_id TEXT NOT NULL,
            variant_id TEXT NOT NULL,
            audio_ms INTEGER NOT NULL CHECK (audio_ms >= 0),
            PRIMARY KEY (work_id, edition_id)
        );
        CREATE TABLE attempt (
            id TEXT PRIMARY KEY NOT NULL,
            utc_ticks INTEGER NOT NULL,
            language TEXT NOT NULL,
            concept TEXT NOT NULL,
            construction TEXT NOT NULL,
            skill_mode TEXT NOT NULL,
            work_id TEXT NOT NULL,
            edition_id TEXT NOT NULL,
            revision INTEGER NOT NULL,
            scene_id TEXT NOT NULL,
            item_id TEXT NOT NULL,
            rubric_version TEXT NOT NULL,
            practice_mode TEXT NOT NULL,
            selected_choice TEXT CHECK (selected_choice IS NULL OR practice_mode = 'Choice'),
            result TEXT NOT NULL,
            used_hint INTEGER NOT NULL,
            is_retry INTEGER NOT NULL,
            disputed INTEGER NOT NULL
        );
        CREATE INDEX attempt_scene ON attempt (language, work_id, scene_id);
        CREATE TABLE review_schedule (
            language TEXT NOT NULL,
            concept TEXT NOT NULL,
            construction TEXT NOT NULL,
            skill_mode TEXT NOT NULL,
            step INTEGER NOT NULL,
            due_utc_ticks INTEGER NOT NULL,
            independent INTEGER NOT NULL,
            fresh INTEGER NOT NULL,
            assisted INTEGER NOT NULL,
            misses INTEGER NOT NULL,
            PRIMARY KEY (language, concept, construction, skill_mode)
        );
        PRAGMA user_version = 1;
        """;
}
