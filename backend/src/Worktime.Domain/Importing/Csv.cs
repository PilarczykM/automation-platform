using System.Text;
using Worktime.Domain.Errors;

namespace Worktime.Domain.Importing;

public sealed record RawRow(int Line, string Raw, IReadOnlyList<string> Values);

public static class Csv
{
    public const string Separator = ";";

    public static readonly IReadOnlyList<string> RealizationHeader = ["NUMER_EWIDENCYJNY", "DATA", "PLAN_OD", "PLAN_DO", "KOMENTARZ"];
    public static readonly IReadOnlyList<string> WorkTimeHeader = ["NUMER_KARTY_RCP", "DATA", "WEJSCIE", "WYJSCIE"];

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static IReadOnlyList<RawRow> Parse(ReadOnlySpan<byte> content, IReadOnlyList<string> header)
    {
        if (content.StartsWith("﻿"u8))
        {
            content = content[3..];
        }
        string text;
        try
        {
            text = StrictUtf8.GetString(content);
        }
        catch (DecoderFallbackException)
        {
            throw AppError.Validation(ErrorCodes.I2InvalidEncoding, "file", "Plik musi być zapisany w kodowaniu UTF-8.");
        }
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        var rows = new List<RawRow>();
        var headerSeen = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (line.Trim().Length == 0)
            {
                continue;
            }
            var values = SplitTrim(line);
            if (!headerSeen)
            {
                if (!values.SequenceEqual(header, StringComparer.Ordinal))
                {
                    throw AppError.Validation(ErrorCodes.I2InvalidHeader, "file",
                        $"Błędny nagłówek pliku. Oczekiwano: {string.Join(Separator, header)}.");
                }
                headerSeen = true;
                continue;
            }
            rows.Add(new RawRow(i + 1, line.TrimEnd('\r'), values));
        }
        if (!headerSeen)
        {
            throw AppError.Validation(ErrorCodes.I2EmptyFile, "file", "Plik jest pusty.");
        }
        return rows;
    }

    private static string[] SplitTrim(string line)
    {
        var parts = line.Split(Separator);
        for (var i = 0; i < parts.Length; i++)
        {
            parts[i] = parts[i].Trim();
        }
        return parts;
    }
}
