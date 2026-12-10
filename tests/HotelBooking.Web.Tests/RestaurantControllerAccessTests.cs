using System.Reflection;
using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;

namespace HotelBooking.Web.Tests;

/// <summary>
/// Accès au contrôleur du restaurant, vérifié par réflexion : rôle Customer exigé sur toute la classe
/// (un visiteur non connecté est donc redirigé vers la connexion par le schéma de cookies),
/// et jeton anti-forgery validé sur toute requête non sûre.
/// </summary>
public sealed class RestaurantControllerAccessTests
{
    private static readonly Type Controller = typeof(RestaurantController);

    private static IEnumerable<MethodInfo> Actions => Controller
        .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
        .Where(m => m.GetCustomAttribute<NonActionAttribute>() is null);

    [Fact]
    public void Class_requires_the_customer_role()
    {
        var authorize = Controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).ToList();

        authorize.Should().ContainSingle()
            .Which.Roles.Should().Be(nameof(UserRole.Customer));
    }

    [Fact]
    public void Class_validates_the_antiforgery_token()
        => Controller.GetCustomAttribute<AutoValidateAntiforgeryTokenAttribute>(inherit: true)
            .Should().NotBeNull();

    [Fact]
    public void No_action_or_class_allows_anonymous_access()
    {
        Controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true).Should().BeNull();
        Actions.Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(m => m.Name)
            .Should().BeEmpty();
    }

    [Fact]
    public void No_action_ignores_the_antiforgery_token()
        => Actions.Where(m => m.GetCustomAttribute<IgnoreAntiforgeryTokenAttribute>() is not null)
            .Select(m => m.Name)
            .Should().BeEmpty();

    [Fact]
    public void Every_action_declares_its_http_method()
        => Actions.Where(m => m.GetCustomAttribute<HttpMethodAttribute>() is null)
            .Select(m => m.Name)
            .Should().BeEmpty();

    [Theory]
    [InlineData(nameof(RestaurantController.Book))]
    [InlineData(nameof(RestaurantController.Cancel))]
    public void Writes_are_post_only(string action)
    {
        var method = Controller.GetMethod(action)!;

        method.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.Should().Equal("POST");
    }
}
