namespace TMP.Work.CommunicatorPSDTU.Common;

using System;

/// <summary>
/// Результат выполнения текстовой команды служебного канала устройства.
/// </summary>
public sealed class TextCommandResult(string command, string response, bool isSuccess, string payload, string? error)
{
    /// <summary>
    /// Команда, которая выполнялась.
    /// </summary>
    public string Command { get; } = command;

    /// <summary>
    /// Полный ответ устройства без завершающих CR/LF.
    /// </summary>
    public string Response { get; } = response;

    /// <summary>
    /// <see langword="true"/>, если устройство ответило <c>OK ...</c> или не служебной
    /// строкой ошибки.
    /// </summary>
    public bool IsSuccess { get; } = isSuccess;

    /// <summary>
    /// Текст после <c>OK</c> (или весь нестандартный ответ).
    /// </summary>
    public string Payload { get; } = payload;

    /// <summary>
    /// Причина ошибки для <c>ERR ...</c> или текст исключения.
    /// </summary>
    public string? Error { get; } = error;

    public static TextCommandResult Parse(string command, string response)
    {
        string normalized = (response ?? string.Empty).TrimEnd('\r', '\n');

        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Fail(command, "empty response");
        }

        if (normalized.StartsWith("ERR", StringComparison.OrdinalIgnoreCase))
        {
            string error = normalized.Length > 3 ? normalized[3..].Trim() : "error";

            return new TextCommandResult(command, normalized, isSuccess: false, payload: error, error: error);
        }

        if (normalized.StartsWith("OK", StringComparison.OrdinalIgnoreCase))
        {
            string payload = normalized.Length > 2 ? normalized[2..].TrimStart(' ', '\r', '\n') : string.Empty;

            return new TextCommandResult(command, normalized, isSuccess: true, payload, error: null);
        }

        // URCS и некоторые диагностические команды отвечают строкой без префикса OK.
        return new TextCommandResult(command, normalized, isSuccess: true, payload: normalized, error: null);
    }

    public static TextCommandResult Fail(string command, string error)
    {
        return new TextCommandResult(command, string.Empty, isSuccess: false, payload: string.Empty, error);
    }
}
