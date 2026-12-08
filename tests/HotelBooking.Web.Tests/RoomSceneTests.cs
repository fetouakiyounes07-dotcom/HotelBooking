using FluentAssertions;
using HotelBooking.Web.Illustrations;
using Xunit;

namespace HotelBooking.Web.Tests;

public sealed class RoomSceneTests
{
    [Theory]
    [InlineData("Simple", 1, RoomSceneKind.Simple)]
    [InlineData("Double", 2, RoomSceneKind.Double)]
    [InlineData("Suite", 4, RoomSceneKind.Suite)]
    [InlineData("suite junior", 2, RoomSceneKind.Suite)]
    [InlineData("DOUBLE CONFORT", 3, RoomSceneKind.Double)]
    [InlineData("Chambre individuelle", 2, RoomSceneKind.Simple)]
    public void For_uses_the_room_type_name_first(string name, int capacity, RoomSceneKind expected)
        => RoomScene.For(name, capacity).Should().Be(expected);

    [Theory]
    [InlineData(1, RoomSceneKind.Simple)]
    [InlineData(2, RoomSceneKind.Double)]
    [InlineData(3, RoomSceneKind.Suite)]
    [InlineData(6, RoomSceneKind.Suite)]
    public void For_falls_back_to_capacity_for_an_unknown_name(int capacity, RoomSceneKind expected)
        => RoomScene.For("Familiale", capacity).Should().Be(expected);
}
