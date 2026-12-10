using FluentAssertions;
using HotelBooking.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace HotelBooking.Web.Tests;

public class HomeStatusCodePageTests
{
    private static HomeController CreateController() =>
        new(NullLogger<HomeController>.Instance)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

    [Fact]
    public void Not_found_shows_the_french_not_found_view()
    {
        var result = CreateController().StatusCodePage(404);

        result.Should().BeOfType<ViewResult>()
            .Which.ViewName.Should().Be("NotFound");
    }

    [Fact]
    public void Other_status_codes_show_the_generic_error_view()
    {
        var result = CreateController().StatusCodePage(500);

        result.Should().BeOfType<ViewResult>()
            .Which.ViewName.Should().Be("Error");
    }
}
