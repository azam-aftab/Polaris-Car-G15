using System.Globalization;
using System.Text;
using System.Data.Common;
using Car.Domain.Entities;
using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.VisualBasic.FileIO;

namespace Car.Infrastructure.Seed;

public sealed record CsvSeedImportSummary(
    int Inserted,
    int Skipped,
    IReadOnlyList<string> Conflicts);

public sealed class CsvSeedImporter(CarDbContext dbContext, TimeProvider timeProvider)
{
    private static readonly string[] ExpectedHeaders =
    [
        "Number", "Title", "Description", "Source", "Severity", "Plant", "Line", "PartNumber",
        "Initiator", "Owner", "Approver", "DueDate", "ContainmentAction", "RootCause",
        "CorrectiveActionPlan", "VerificationNotes", "Status", "CreatedAt", "ClosedAt",
        "CancellationComment"
    ];

    public async Task<CsvSeedImportSummary> ImportAsync(
        string csvPath,
        CancellationToken cancellationToken = default)
    {
        var rows = ReadRows(csvPath);
        if (dbContext.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException("CSV seed import requires a DbContext with no pending changes.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        var existingCars = await dbContext.CorrectiveActions
            .ToDictionaryAsync(car => car.Number, StringComparer.Ordinal, cancellationToken);
        var userResolution = await ResolveUsersAsync(rows, cancellationToken);
        var conflicts = new List<string>(userResolution.Conflicts);
        var roleKeys = await EnsureRolesAsync(rows, userResolution.AliasToUserId, cancellationToken);
        var importTimestamp = timeProvider.GetUtcNow();
        var insertedCount = 0;
        var skippedCount = 0;
        foreach (var row in rows)
        {
            if (userResolution.Conflicts.Count > 0
                && row.UserEmails.Any(email => userResolution.Conflicts.Any(
                    conflict => conflict.StartsWith($"{email}:", StringComparison.OrdinalIgnoreCase))))
            {
                conflicts.Add($"{row.Number}: one or more user aliases could not be resolved.");
                continue;
            }

            var car = ToCorrectiveAction(row, userResolution.AliasToUserId);
            if (existingCars.TryGetValue(row.Number, out var existingCar))
            {
                if (MatchesSeedSnapshot(existingCar, car))
                {
                    skippedCount++;
                }
                else
                {
                    conflicts.Add(
                        $"{row.Number}: an existing CAR has values that differ from the seed snapshot; it was left unchanged.");
                }

                continue;
            }

            dbContext.CorrectiveActions.Add(car);
            dbContext.CarHistory.Add(new CarHistory
            {
                CarId = car.Id,
                Timestamp = importTimestamp,
                UserId = "system:seed-import",
                Action = "SeedImport",
                ToStatus = car.Status,
                Comment = $"Imported from {Path.GetFileName(csvPath)}."
            });
            insertedCount++;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await ReconcileCarNumberSequenceAsync(rows, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new CsvSeedImportSummary(insertedCount, skippedCount, conflicts);
    }

    private static List<SeedRow> ReadRows(string csvPath)
    {
        using var parser = new TextFieldParser(csvPath, Encoding.UTF8)
        {
            TextFieldType = FieldType.Delimited,
            HasFieldsEnclosedInQuotes = true,
            TrimWhiteSpace = false
        };
        parser.SetDelimiters(",");

        var headers = parser.ReadFields();
        if (headers is null || !headers.SequenceEqual(ExpectedHeaders, StringComparer.Ordinal))
        {
            throw new InvalidDataException("Seed CSV headers do not match the expected CAR seed schema.");
        }

        var rows = new List<SeedRow>();
        var lineNumber = 1;
        while (!parser.EndOfData)
        {
            lineNumber++;
            var fields = parser.ReadFields();
            if (fields is null)
            {
                continue;
            }

            if (fields.Length != ExpectedHeaders.Length)
            {
                throw new InvalidDataException($"Seed CSV row {lineNumber} has {fields.Length} columns; expected 20.");
            }

            rows.Add(SeedRow.From(fields, lineNumber));
        }

        if (rows.Count != 20)
        {
            throw new InvalidDataException($"Seed CSV contains {rows.Count} records; expected 20.");
        }

        if (rows.Select(row => row.Number).Distinct(StringComparer.Ordinal).Count() != rows.Count)
        {
            throw new InvalidDataException("Seed CSV contains duplicate CAR numbers.");
        }

        return rows;
    }

    private async Task<UserResolution> ResolveUsersAsync(
        IReadOnlyList<SeedRow> rows,
        CancellationToken cancellationToken)
    {
        var aliases = rows
            .SelectMany(row => row.UserEmails)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        foreach (var alias in aliases)
        {
            if (!alias.EndsWith("@acme.test", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(
                    $"Seed user '{alias}' is not a synthetic @acme.test identity.");
            }
        }

        var existingUsers = await dbContext.Users.ToListAsync(cancellationToken);
        var aliasToUserId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var conflicts = new List<string>();
        foreach (var row in rows)
        {
            foreach (var email in row.UserEmails)
            {
                if (aliasToUserId.ContainsKey(email) || conflicts.Any(
                    conflict => conflict.StartsWith($"{email}:", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                var matchingUsers = existingUsers
                    .Where(user => string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(user.Id, email, StringComparison.OrdinalIgnoreCase))
                    .DistinctBy(user => user.Id, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (matchingUsers.Length > 1)
                {
                    conflicts.Add($"{email}: alias matches multiple existing application users.");
                    continue;
                }

                if (matchingUsers.Length == 1)
                {
                    aliasToUserId[email] = matchingUsers[0].Id;
                    continue;
                }

                var user = new CarUser
                {
                    Id = email,
                    UserName = email,
                    DisplayName = email[..email.IndexOf('@')],
                    Email = email
                };
                dbContext.Users.Add(user);
                existingUsers.Add(user);
                aliasToUserId[email] = user.Id;
            }
        }

        return new UserResolution(aliasToUserId, conflicts);
    }

    private async Task<HashSet<string>> EnsureRolesAsync(
        IEnumerable<SeedRow> rows,
        IReadOnlyDictionary<string, string> aliasToUserId,
        CancellationToken cancellationToken)
    {
        var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            AddRole(roles, row.Initiator, "Car.Initiator", aliasToUserId);
            AddRole(roles, row.Owner, "Car.Owner", aliasToUserId);
            AddRole(roles, row.Approver, "Car.Approver", aliasToUserId);
        }

        var targetRoles = roles
            .Select(key => key.Split('\0', 2))
            .Select(parts => new CarUserRole { UserId = parts[0], Role = parts[1] })
            .ToArray();
        var userIds = targetRoles.Select(role => role.UserId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var existingRoles = await dbContext.UserRoles
            .Where(role => userIds.Contains(role.UserId))
            .Select(role => new { role.UserId, role.Role })
            .ToListAsync(cancellationToken);
        var existingKeys = existingRoles
            .Select(role => RoleKey(role.UserId, role.Role))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var role in targetRoles)
        {
            if (existingKeys.Add(RoleKey(role.UserId, role.Role)))
            {
                dbContext.UserRoles.Add(role);
            }
        }

        return roles;
    }

    private static void AddRole(
        ISet<string> roles,
        string? alias,
        string role,
        IReadOnlyDictionary<string, string> aliasToUserId)
    {
        if (!string.IsNullOrWhiteSpace(alias) && aliasToUserId.TryGetValue(alias, out var userId))
        {
            roles.Add(RoleKey(userId, role));
        }
    }

    private static string RoleKey(string userId, string role) => $"{userId}\0{role}";

    private static CorrectiveAction ToCorrectiveAction(
        SeedRow row,
        IReadOnlyDictionary<string, string> aliasToUserId) => new()
    {
        Number = row.Number,
        Title = row.Title,
        Description = row.Description,
        Source = ParseEnum<CarSource>(row.Source, row.LineNumber),
        Severity = ParseEnum<CarSeverity>(row.Severity, row.LineNumber),
        Plant = row.Plant,
        Line = row.Line,
        PartNumber = row.PartNumber,
        InitiatorId = ResolveAlias(row.Initiator, aliasToUserId),
        OwnerId = ResolveAlias(row.Owner, aliasToUserId),
        ApproverId = ResolveAlias(row.Approver, aliasToUserId),
        DueDate = ParseDateOnly(row.DueDate, row.LineNumber),
        ContainmentAction = row.ContainmentAction,
        RootCause = row.RootCause,
        CorrectiveActionPlan = row.CorrectiveActionPlan,
        VerificationNotes = row.VerificationNotes,
        Status = ParseEnum<CarStatus>(row.Status, row.LineNumber),
        CreatedAt = ParseTimestamp(row.CreatedAt, row.LineNumber),
        ClosedAt = ParseOptionalTimestamp(row.ClosedAt, row.LineNumber),
        CancellationComment = row.CancellationComment
    };

    private static string? ResolveAlias(
        string? alias,
        IReadOnlyDictionary<string, string> aliasToUserId) =>
        string.IsNullOrWhiteSpace(alias) ? null : aliasToUserId.GetValueOrDefault(alias);

    private static bool MatchesSeedSnapshot(CorrectiveAction existing, CorrectiveAction seeded) =>
        existing.Number == seeded.Number
        && existing.Title == seeded.Title
        && existing.Description == seeded.Description
        && existing.Source == seeded.Source
        && existing.Severity == seeded.Severity
        && existing.Plant == seeded.Plant
        && existing.Line == seeded.Line
        && existing.PartNumber == seeded.PartNumber
        && existing.InitiatorId == seeded.InitiatorId
        && existing.OwnerId == seeded.OwnerId
        && existing.ApproverId == seeded.ApproverId
        && existing.DueDate == seeded.DueDate
        && existing.ContainmentAction == seeded.ContainmentAction
        && existing.RootCause == seeded.RootCause
        && existing.CorrectiveActionPlan == seeded.CorrectiveActionPlan
        && existing.VerificationNotes == seeded.VerificationNotes
        && existing.Status == seeded.Status
        && existing.CreatedAt == seeded.CreatedAt
        && existing.ClosedAt == seeded.ClosedAt
        && existing.CancellationComment == seeded.CancellationComment;

    private async Task ReconcileCarNumberSequenceAsync(
        IReadOnlyList<SeedRow> rows,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(
                dbContext.Database.ProviderName,
                "Microsoft.EntityFrameworkCore.SqlServer",
                StringComparison.Ordinal))
        {
            return;
        }

        var yearPrefix = $"CAR-{timeProvider.GetUtcNow().Year:D4}-";
        var existingNumbers = await dbContext.CorrectiveActions.AsNoTracking()
            .Select(car => car.Number)
            .ToListAsync(cancellationToken);
        var greatestSeedNumber = rows.Select(row => row.Number)
            .Concat(existingNumbers)
            .Where(number => number.StartsWith(yearPrefix, StringComparison.Ordinal))
            .Select(number => ParseSequenceSuffix(number, yearPrefix))
            .DefaultIfEmpty(20)
            .Max();

        var connection = dbContext.Database.GetDbConnection();
        var closeConnection = connection.State != System.Data.ConnectionState.Open;
        if (closeConnection)
        {
            await dbContext.Database.OpenConnectionAsync(cancellationToken);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText =
                "SELECT COUNT(*) FROM sys.sequences "
                + "WHERE name = @sequenceName AND schema_id = SCHEMA_ID(N'dbo');";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@sequenceName";
            parameter.Value = "CarNumberSequence";
            command.Parameters.Add(parameter);
            var sequenceCount = Convert.ToInt32(
                await command.ExecuteScalarAsync(cancellationToken),
                CultureInfo.InvariantCulture);
            if (sequenceCount != 1)
            {
                throw new InvalidOperationException(
                    "The dbo.CarNumberSequence sequence is missing; apply EF migrations before importing seed data.");
            }

            var nextValue = Math.Max(21L, greatestSeedNumber + 1);

            await using var restartCommand = connection.CreateCommand();
            restartCommand.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
            restartCommand.CommandText =
                $"ALTER SEQUENCE [dbo].[CarNumberSequence] RESTART WITH {nextValue.ToString(CultureInfo.InvariantCulture)};";
            await restartCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        finally
        {
            if (closeConnection)
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }
    }

    private static long ParseSequenceSuffix(string number, string prefix) =>
        long.TryParse(number.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var suffix)
            ? suffix
            : throw new InvalidDataException($"Seed CAR number '{number}' has an invalid sequence suffix.");

    private static T ParseEnum<T>(string value, int lineNumber) where T : struct, Enum
    {
        var normalizedValue = typeof(T) == typeof(CarSource)
            ? value.Replace(" ", string.Empty, StringComparison.Ordinal)
            : value;

        if (Enum.TryParse<T>(normalizedValue, ignoreCase: true, out var result)
            && Enum.IsDefined(result))
        {
            return result;
        }

        throw new InvalidDataException($"Invalid {typeof(T).Name} '{value}' on seed CSV row {lineNumber}.");
    }

    private static DateOnly? ParseDateOnly(string value, int lineNumber) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                ? date
                : throw new InvalidDataException($"Invalid DueDate '{value}' on seed CSV row {lineNumber}.");

    private static DateTimeOffset ParseTimestamp(string value, int lineNumber) =>
        DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var timestamp)
            ? timestamp.ToUniversalTime()
            : throw new InvalidDataException($"Invalid timestamp '{value}' on seed CSV row {lineNumber}.");

    private static DateTimeOffset? ParseOptionalTimestamp(string value, int lineNumber) =>
        string.IsNullOrWhiteSpace(value) ? null : ParseTimestamp(value, lineNumber);

    private sealed record SeedRow(
        int LineNumber,
        string Number,
        string Title,
        string Description,
        string Source,
        string Severity,
        string Plant,
        string Line,
        string PartNumber,
        string? Initiator,
        string? Owner,
        string? Approver,
        string DueDate,
        string? ContainmentAction,
        string? RootCause,
        string? CorrectiveActionPlan,
        string? VerificationNotes,
        string Status,
        string CreatedAt,
        string ClosedAt,
        string? CancellationComment)
    {
        public IEnumerable<string> UserEmails =>
            new[] { Initiator, Owner, Approver }.OfType<string>().Where(email => !string.IsNullOrWhiteSpace(email));

        public static SeedRow From(string[] fields, int lineNumber)
        {
            string? Optional(int index) => string.IsNullOrWhiteSpace(fields[index]) ? null : fields[index];

            return new SeedRow(
                lineNumber,
                fields[0],
                fields[1],
                fields[2],
                fields[3],
                fields[4],
                fields[5],
                fields[6],
                fields[7],
                Optional(8),
                Optional(9),
                Optional(10),
                fields[11],
                Optional(12),
                Optional(13),
                Optional(14),
                Optional(15),
                fields[16],
                fields[17],
                fields[18],
                Optional(19));
        }
    }

    private sealed record UserResolution(
        IReadOnlyDictionary<string, string> AliasToUserId,
        IReadOnlyList<string> Conflicts);
}
