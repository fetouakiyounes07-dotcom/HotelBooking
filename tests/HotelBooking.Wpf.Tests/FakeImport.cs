using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Imports;
using HotelBooking.Wpf.Dialogs;

namespace HotelBooking.Wpf.Tests;

/// <summary>Boîte d'ouverture factice : renvoie le chemin prévu, ou null pour une annulation.</summary>
public sealed class FakeFileOpenDialog : IFileOpenDialog
{
    public string? PathToReturn { get; set; }
    public int Calls { get; private set; }

    public string? ChooseImportFile()
    {
        Calls++;
        return PathToReturn;
    }
}

/// <summary>Service d'import factice : renvoie le résultat prévu ou lève l'exception demandée.</summary>
public sealed class FakeRoomImportService : IRoomImportService
{
    public RoomImportOutcome Outcome { get; set; } = RoomImportOutcome.Imported(0);
    public Exception? ThrowOnImport { get; set; }
    public List<(int StaffUserId, ImportFileFormat Format, int Bytes)> Calls { get; } = new();

    public Task<RoomImportOutcome> ImportAsync(
        int staffUserId, ImportFileFormat format, byte[] content, CancellationToken cancellationToken = default)
    {
        Calls.Add((staffUserId, format, content.Length));
        if (ThrowOnImport is not null)
        {
            throw ThrowOnImport;
        }

        return Task.FromResult(Outcome);
    }
}
