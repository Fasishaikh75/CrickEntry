using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace RegLink.Web.Controllers;

[AllowAnonymous]
public sealed class ErrorController : Controller
{
    [HttpGet("/error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index()
    {
        ViewData["StatusCode"] = 500;
        ViewData["Title"] = "Something went wrong";
        ViewData["Message"] = "An unexpected error occurred. Please try again in a moment.";
        return View("Error");
    }

    [HttpGet("/error/{statusCode:int}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult StatusCodePage(int statusCode)
    {
        ViewData["StatusCode"] = statusCode;
        (ViewData["Title"], ViewData["Message"]) = statusCode switch
        {
            403 => ("Access denied", "You do not have permission to view this page."),
            404 => ("Page not found", "The link you followed may be incorrect or no longer available."),
            429 => ("Too many requests", "Please wait a moment and try again."),
            _ => ("Unable to complete request", "Please try again or contact the tournament organiser.")
        };
        return View("Error");
    }
}
