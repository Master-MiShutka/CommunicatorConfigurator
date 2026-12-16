namespace TMP.Work.CommunicatorPSDTU.Common.Model;

using System.Collections.ObjectModel;

/// <summary>
/// Строка таблицы диагностики.
/// </summary>
public sealed class DiagnosticParameter(
    string name,
    string value,
    DiagnosticValueStatus status = DiagnosticValueStatus.Normal,
    string hint = "")
{
    public string Name { get; } = name;

    public string Value { get; } = value;

    public DiagnosticValueStatus Status { get; } = status;

    public string Hint { get; } = hint;

    public bool HasHint => string.IsNullOrWhiteSpace(this.Hint) == false;
}

/// <summary>
/// Группа строк таблицы диагностики.
/// </summary>
public sealed class DiagnosticSection(string title)
{
    public string Title { get; } = title;

    public ObservableCollection<DiagnosticParameter> Items { get; } = [];
}

public enum DiagnosticValueStatus
{
    Normal,
    Good,
    Warning,
    Error,
}
