using System.Text;
using ClosedXML.Excel;
using FluentAssertions;
using HotelBooking.Infrastructure.Imports;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>Lecture pure des fichiers d'import (sans base de données).</summary>
public class ImportReadersTests
{
    private static byte[] Utf8WithBom(string text)
        => new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(text);

    [Fact]
    public void Csv_reads_headers_quoted_fields_and_original_line_numbers()
    {
        var text = "﻿Numéro;Étage;Type de chambre\r\n"
            + "\r\n"
            + "101;1;\"Simple; vue \"\"jardin\"\"\"\r\n"
            + "102;2;Double\r\n";

        var table = CsvTableReader.Read(Utf8WithBom(text));

        table.Headers.Should().Equal("Numéro", "Étage", "Type de chambre");
        table.Rows.Should().HaveCount(2);
        table.Rows[0].Line.Should().Be(3, "la ligne vide 2 est ignorée mais ne décale pas les numéros");
        table.Rows[0].Cells.Should().Equal("101", "1", "Simple; vue \"jardin\"");
        table.Rows[1].Line.Should().Be(4);
        table.CellIssues.Should().BeEmpty();
    }

    [Fact]
    public void Csv_detects_a_comma_separator_from_the_header()
    {
        var table = CsvTableReader.Read(Encoding.UTF8.GetBytes("Numéro,Étage,Type de chambre\n201,2,Double\n"));

        table.Headers.Should().Equal("Numéro", "Étage", "Type de chambre");
        table.Rows.Single().Cells.Should().Equal("201", "2", "Double");
    }

    [Fact]
    public void Csv_that_is_not_utf8_is_rejected_as_unreadable()
    {
        var invalid = new byte[] { 0x4E, 0x75, 0x6D, 0xE9, 0x72, 0x6F, 0x3B, 0xFF };

        var act = () => CsvTableReader.Read(invalid);

        act.Should().Throw<Exception>();
    }

    [Fact]
    public void Excel_reads_the_first_sheet_as_displayed_values()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chambres");
        sheet.Cell(1, 1).Value = "Numéro";
        sheet.Cell(1, 2).Value = "Étage";
        sheet.Cell(1, 3).Value = "Type de chambre";
        sheet.Cell(2, 1).Value = "301";
        sheet.Cell(2, 2).Value = 3;
        sheet.Cell(2, 3).Value = "Suite";

        var table = ExcelTableReader.Read(ToBytes(workbook));

        table.Headers.Should().Equal("Numéro", "Étage", "Type de chambre");
        table.Rows.Single().Cells.Should().Equal("301", "3", "Suite");
        table.CellIssues.Should().BeEmpty();
    }

    [Fact]
    public void Excel_formulas_are_never_evaluated_and_are_reported()
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chambres");
        sheet.Cell(1, 1).Value = "Numéro";
        sheet.Cell(2, 1).FormulaA1 = "1+1";

        var table = ExcelTableReader.Read(ToBytes(workbook));

        table.CellIssues.Should().ContainSingle(issue => issue.Line == 2 && issue.Message.Contains("formule"));
    }

    private static byte[] ToBytes(XLWorkbook workbook)
    {
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
