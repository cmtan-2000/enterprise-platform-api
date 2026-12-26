using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EnterprisePlatform.Application.Abstractions.Auth;
using EnterprisePlatform.Application.Features.Auth.LoginUser;
using EnterprisePlatform.Application.Features.Auth.Logout;
using EnterprisePlatform.Application.Features.Auth.RefreshToken;
using EnterprisePlatform.Application.Features.Auth.RegisterUser;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace EnterprisePlatform.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly ISender _sender;
        private readonly IWebHostEnvironment _environment;


        public AuthController(ISender sender, IWebHostEnvironment environment)
        {
            _sender = sender;
            _environment = environment;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterUserCommand command, CancellationToken cancellationToken)
        {
            var result = await _sender.Send(command, cancellationToken);
            return Ok(result);
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginUserCommand command, CancellationToken cancellationToken)
        {
            var result = await _sender.Send(command, cancellationToken);

            Response.Cookies.Append(
                    "refreshToken",
                    result.RefreshToken,
                    new CookieOptions
                    {
                        HttpOnly = true,
                        Secure = !_environment.IsDevelopment()
                            ? true
                            : false,
                        SameSite = SameSiteMode.Lax,
                        Expires = DateTimeOffset.UtcNow.AddDays(7),
                        Path = "/api/auth"
                    });

            return Ok(new
            {
                result.AccessToken,
                result.UserId,
                result.Email,
                result.Role
            });
        }

        [HttpPost("refresh")]
        public async Task<IActionResult> RefreshToken(CancellationToken cancellationToken)
        {
            var refreshToken = Request.Cookies["refreshToken"];

            if (string.IsNullOrWhiteSpace(refreshToken))
                return Unauthorized();

            var result = await _sender.Send(new RefreshTokenCommand(refreshToken), cancellationToken);


            if (result is null)
                return Unauthorized();

            Response.Cookies.Append(
                "refreshToken",
                result.RefreshToken,
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = !_environment.IsDevelopment(),
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.UtcNow.AddDays(7),
                    Path = "/api/auth"
                });

            return Ok(new
            {
                result.AccessToken,
                result.UserId,
                result.Email,
                result.Role
            });
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout(CancellationToken cancellationToken)
        {
            var refreshToken = Request.Cookies["refreshToken"];

            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                await _sender.Send(
                    new LogoutCommand(refreshToken),
                    cancellationToken);
            }

            Response.Cookies.Delete(
                "refreshToken",
                new CookieOptions
                {
                    HttpOnly = true,
                    Secure = !_environment.IsDevelopment(),
                    SameSite = SameSiteMode.Lax,
                    Path = "/api/auth"
                });

            return NoContent();
        }

        // [HttpGet("me")]
        // public async Task<IActionResult> Logout(CreateCustomerCommand command, CancellationToken cancellationToken)
        // {
        //     var result = await _sender.Send(command, cancellationToken);
        //     return Created($"/api/customers/{result.Id}", result);
        // }
    }
}