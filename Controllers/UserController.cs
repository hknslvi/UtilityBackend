using DatabaseCrudApi.Models;
using Microsoft.AspNetCore.Mvc;
using System.Security.Principal;

namespace DatabaseCrudApi.Controllers;

[ApiController]
[Route("api")]
public class UserController : ControllerBase
{
    [HttpGet("user")]
    public IActionResult GetUser()
    {
        try
        {
            var username = Environment.UserName;
            return Ok(new { success = true, username });
        }
        catch
        {
            return Ok(new { success = true, username = "Kullanıcı" });
        }
    }
}

