using System.Globalization;
using HotelBooking.Application.Common;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using QuestPDF.Fluent;
using QuestPDF.Helpers;

namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>Mise en page du bon de réservation (A5) : détails du séjour et QR Code, en français.</summary>
public static class ReservationVoucherPdf
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private const string Ink = "#2b2019";
    private const string Olive = "#3f4f2c";

    public static byte[] Render(ReservationVoucherData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        VoucherPdfSettings.Configure();

        var details = new (string Label, string Value)[]
        {
            ("Client", data.GuestName),
            ("Chambre", $"{data.RoomNumber} ({data.RoomTypeName})"),
            ("Arrivée", data.CheckIn.ToString("d MMMM yyyy", French)),
            ("Départ", data.CheckOut.ToString("d MMMM yyyy", French)),
            ("Durée", Nights(ReservationRules.CountNights(data.CheckIn, data.CheckOut))),
            ("Occupants", Occupants(data.Adults, data.Children)),
            ("Prix par nuit", data.NightlyPrice.ToString("C", French)),
            ("Montant total", data.TotalAmount.ToString("C", French)),
            ("Statut", StatusLabel(data.Status))
        };

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A5);
                page.Margin(28);
                page.DefaultTextStyle(text => text.FontSize(10).FontColor(Ink));

                page.Header().Column(column =>
                {
                    column.Item().Text(HotelIdentity.Name).FontSize(20).SemiBold().FontColor(Olive);
                    column.Item().Text("Bon de réservation").FontSize(12);
                    column.Item().PaddingTop(6).Text($"Référence : {data.Reference}").Bold().FontSize(12);
                });

                page.Content().PaddingTop(14).Row(row =>
                {
                    row.RelativeItem().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(2);
                            columns.RelativeColumn(3);
                        });

                        foreach (var (label, value) in details)
                        {
                            table.Cell().PaddingVertical(3).Text(label).SemiBold().FontColor(Olive);
                            table.Cell().PaddingVertical(3).Text(value);
                        }
                    });

                    row.ConstantItem(124).PaddingLeft(12).Column(qr =>
                    {
                        qr.Item().Image(data.QrCodePng).FitWidth();
                        qr.Item().PaddingTop(4).AlignCenter().Text("Présentez ce code à l'accueil").FontSize(8);
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("Page ").FontSize(8);
                    text.CurrentPageNumber().FontSize(8);
                });
            });
        }).GeneratePdf();
    }

    private static string Nights(int nights) => nights > 1 ? $"{nights} nuits" : $"{nights} nuit";

    private static string Occupants(int adults, int children)
    {
        var text = adults > 1 ? $"{adults} adultes" : $"{adults} adulte";
        return children switch
        {
            0 => text,
            1 => $"{text}, 1 enfant",
            _ => $"{text}, {children} enfants"
        };
    }

    private static string StatusLabel(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Séjour en cours",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        ReservationStatus.NoShow => "Non présenté",
        _ => status.ToString()
    };
}
