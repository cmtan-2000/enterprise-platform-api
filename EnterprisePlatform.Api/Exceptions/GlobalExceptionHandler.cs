using EnterprisePlatform.Application.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Polly.CircuitBreaker;

namespace EnterprisePlatform.Api.Exceptions;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        _logger.LogError(
            exception,
            "An exception occurred. TraceId: {TraceId}",
            httpContext.TraceIdentifier);

        // Temporary debugging
        Console.WriteLine(exception.ToString());

        ProblemDetails problemDetails = exception switch
        {
            ValidationException validationException
                => CreateValidationProblem(
                    httpContext,
                    validationException),

            NotFoundException notFoundException
                => CreateNotFoundProblem(
                    httpContext,
                    notFoundException),

            ConflictException conflictException
                => CreateConflictProblem(
                    httpContext,
                    conflictException),

            DbUpdateConcurrencyException
                => CreateConcurrencyProblem(
                    httpContext),

            DownstreamTimeoutException downstreamTimeoutException
                => CreateDownstreamTimeoutException(
                    httpContext,
                    downstreamTimeoutException),

            BrokenCircuitException
                => CreateCircuitBreakerProblem(httpContext),

            UnauthorizedAccessException
                => CreateUnauthorizedProblem(httpContext),

            _ => CreateInternalServerError(
                httpContext)
        };

        httpContext.Response.StatusCode =
            problemDetails.Status
            ?? StatusCodes.Status500InternalServerError;

        await httpContext.Response.WriteAsJsonAsync(
            problemDetails,
            cancellationToken);

        return true;
    }

    private static ProblemDetails CreateValidationProblem(HttpContext context, ValidationException exception)
    {
        var errors = exception.Errors
            .GroupBy(x => x.PropertyName)
            .ToDictionary(
                group => group.Key,
                group => group
                    .Select(x => x.ErrorMessage)
                    .ToArray());

        return new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed.",
            Type = "https://httpstatuses.com/400",
            Extensions =
            {
                ["code"] = "validation.failed",
                ["traceId"] = context.TraceIdentifier,
                ["errors"] = errors
            }
        };
    }

    private static ProblemDetails CreateNotFoundProblem(HttpContext context, NotFoundException exception)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status404NotFound,
            Title = "Resource not found.",
            Type = "https://httpstatuses.com/404",
            Detail = exception.Message,
            Extensions =
            {
                ["code"] = "resource.not_found",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateConflictProblem(HttpContext context, ConflictException exception)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict occurred.",
            Type = "https://httpstatuses.com/409",
            Detail = exception.Message,
            Extensions =
            {
                ["code"] = "resource.conflict",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateInternalServerError(HttpContext context)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://httpstatuses.com/500",
            Extensions =
            {
                ["code"] = "internal_server_error",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateConcurrencyProblem(HttpContext context)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status409Conflict,
            Title = "Concurrency conflict.",
            Type = "https://httpstatuses.com/409",
            Detail = "The resource was modified by another request. Please retrieve the latest version and try again.",
            Instance = context.Request.Path,
            Extensions =
            {
                ["code"] = "resource.concurrency_conflict",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateDownstreamTimeoutException(HttpContext context, DownstreamTimeoutException ex)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status504GatewayTimeout,
            Title = "Gateway Timeout",
            Type = "https://httpstatuses.com/504",
            Detail = "A downstream service did not respond within the expected time.",
            Instance = context.Request.Path,
            Extensions =
            {
                ["code"] = "downstream.timeout",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateCircuitBreakerProblem(HttpContext context)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "Service temporarily unavailable.",
            Type = "https://httpstatuses.com/503",
            Detail = "The downstream service is temporarily unavailable. Please try again later.",
            Instance = context.Request.Path,
            Extensions =
            {
                ["code"] = "downstream.circuit_open",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }

    private static ProblemDetails CreateUnauthorizedProblem(HttpContext context)
    {
        return new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized.",
            Type = "https://httpstatuses.com/401",
            Detail = "Invalid email or password.",
            Instance = context.Request.Path,
            Extensions =
            {
                ["code"] = "authentication.unauthorized",
                ["traceId"] = context.TraceIdentifier
            }
        };
    }
}