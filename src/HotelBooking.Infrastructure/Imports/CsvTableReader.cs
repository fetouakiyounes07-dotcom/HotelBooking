using System.Text;
using HotelBooking.Application.Imports;

namespace HotelBooking.Infrastructure.Imports;

/// <summary>
/// Lecture d'un CSV (RFC 4180) : UTF-8 avec ou sans BOM, séparateur point-virgule ou virgule (détecté sur l'en-tête),
/// guillemets doublés à l'intérieur d'un champ, lignes vides ignorées (leur numéro reste celui du fichier).
/// </summary>
public static class CsvTableReader
{
    public static ImportedTable Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(content);
        if (text.Length > 0 && text[0] == '﻿')
        {
            text = text[1..];
        }

        var firstLine = text.Split('\n', 2)[0];
        var separator = firstLine.Contains(';') ? ';' : ',';

        var records = Parse(text, separator);
        if (records.Count == 0)
        {
            return new ImportedTable(Array.Empty<string>(), Array.Empty<ImportedRow>(), Array.Empty<RoomImportIssue>());
        }

        var headers = records[0].Cells;
        return new ImportedTable(headers, records.Skip(1).ToList(), Array.Empty<RoomImportIssue>());
    }

    private static List<ImportedRow> Parse(string text, char separator)
    {
        var rows = new List<ImportedRow>();
        var cells = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var rowLine = 1;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];

            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < text.Length && text[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (character == '\n')
                    {
                        line++;
                    }

                    field.Append(character);
                }

                continue;
            }

            if (character == '"')
            {
                inQuotes = true;
            }
            else if (character == separator)
            {
                cells.Add(field.ToString());
                field.Clear();
            }
            else if (character == '\n')
            {
                cells.Add(field.ToString());
                field.Clear();
                AddRow(rows, rowLine, cells);
                cells = new List<string>();
                line++;
                rowLine = line;
            }
            else if (character != '\r')
            {
                field.Append(character);
            }
        }

        if (field.Length > 0 || cells.Count > 0)
        {
            cells.Add(field.ToString());
            AddRow(rows, rowLine, cells);
        }

        return rows;
    }

    private static void AddRow(List<ImportedRow> rows, int line, List<string> cells)
    {
        if (cells.All(cell => string.IsNullOrWhiteSpace(cell)))
        {
            return;
        }

        rows.Add(new ImportedRow(line, cells));
    }
}
