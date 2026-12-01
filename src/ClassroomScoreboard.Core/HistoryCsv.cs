using System.Globalization;
using System.Text;

namespace ClassroomScoreboard.Core;

public sealed record HistoryRow(Operation Operation, TeamChange? Change)
{
    public long Sequence => Operation.Sequence;
    public string Time => Operation.Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    public string Type => OperationKindLabel;
    private string OperationKindLabel => Core.Operation.Label(Operation.Kind);
    public string Name => Change?.TeamName ?? (Operation.Kind is OperationKind.Reset or OperationKind.Undo ? "全部" : "—");
    public string Delta => Change?.Delta?.ToString("+#;-#;0", CultureInfo.InvariantCulture) ?? "—";
    public int? Before => Change?.Before?.Score;
    public int? After => Change?.After?.Score;
    public string Description => Operation.Description;

    public static IEnumerable<HistoryRow> For(Operation operation) => operation.Changes.IsEmpty
        ? [new(operation, null)] : operation.Changes.Select(change => new HistoryRow(operation, change));
}

public static class HistoryCsv
{
    public static void Write(string path, IEnumerable<HistoryRow> rows)
    {
        using var file = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        file.WriteLine("順序,本機時間,操作,組別,變動,變更前,變更後,說明,事件 ID,組別 ID,撤銷事件 ID");
        foreach (var row in rows)
        {
            string[] cells = [row.Sequence.ToString(CultureInfo.InvariantCulture), Escape(row.Time), Escape(row.Type),
                Escape(row.Name), row.Delta == "—" ? "" : row.Delta.TrimStart('+'),
                row.Before?.ToString(CultureInfo.InvariantCulture) ?? "",
                row.After?.ToString(CultureInfo.InvariantCulture) ?? "",
                Escape(row.Description), row.Operation.Id.ToString(), row.Change?.TeamId.ToString() ?? "",
                row.Operation.Undoes?.ToString() ?? ""];
            file.WriteLine(string.Join(',', cells));
        }
    }

    private static string Escape(string value)
    {
        var trimmed = value.TrimStart();
        if ((trimmed.Length > 0 && "=+-@＝＋－＠".Contains(trimmed[0])) ||
            (value.Length > 0 && value[0] is '\t' or '\r' or '\n'))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
