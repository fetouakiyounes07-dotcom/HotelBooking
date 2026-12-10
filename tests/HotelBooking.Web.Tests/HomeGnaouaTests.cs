using FluentAssertions;
using HotelBooking.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HotelBooking.Web.Tests;

/// <summary>Page des soirées Gnaoua du samedi : elle existe et n'exige aucune donnée de la base.</summary>
public class HomeGnaouaTests
{
    [Fact]
    public void Gnaoua_page_shows_the_gnaoua_view_without_any_model()
    {
        var controller = new HomeController(NullLogger<HomeController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = controller.Gnaoua();

        result.Should().BeOfType<ViewResult>().Which.Model.Should().BeNull();
    }
}
