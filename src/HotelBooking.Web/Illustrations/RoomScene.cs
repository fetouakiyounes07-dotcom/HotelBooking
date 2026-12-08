using System.Globalization;

namespace HotelBooking.Web.Illustrations;

/// <summary>Scène dessinée pour un type de chambre (Views/Shared/_RoomScene.cshtml).</summary>
public enum RoomSceneKind
{
    Simple,
    Double,
    Suite
}

/// <summary>
/// Choix de l'illustration d'un type de chambre lu en base. Règle de présentation seulement :
/// le nom du type décide d'abord (« Suite », « Double », « Simple »…), la capacité sert de repli
/// pour un type au nom libre.
/// </summary>
public static class RoomScene
{
    private static readonly CompareInfo Compare = CultureInfo.InvariantCulture.CompareInfo;
    private const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    public static RoomSceneKind For(string roomTypeName, int capacity)
    {
        if (Contains(roomTypeName, "suite"))
        {
            return RoomSceneKind.Suite;
        }

        if (Contains(roomTypeName, "double") || Contains(roomTypeName, "twin")
            || Contains(roomTypeName, "lits jumeaux"))
        {
            return RoomSceneKind.Double;
        }

        if (Contains(roomTypeName, "simple") || Contains(roomTypeName, "single")
            || Contains(roomTypeName, "individuelle"))
        {
            return RoomSceneKind.Simple;
        }

        return capacity switch
        {
            <= 1 => RoomSceneKind.Simple,
            2 => RoomSceneKind.Double,
            _ => RoomSceneKind.Suite
        };
    }

    private static bool Contains(string? text, string value)
        => !string.IsNullOrEmpty(text) && Compare.IndexOf(text, value, Loose) >= 0;
}
