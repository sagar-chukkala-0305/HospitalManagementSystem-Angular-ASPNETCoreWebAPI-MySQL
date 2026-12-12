using MySql.Data.MySqlClient;
using HospitalManagement.DAL.Exceptions;
using HospitalManagement.API.AI;

namespace HospitalManagement.API.Middleware;

public sealed class ErrorHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorHandlingMiddleware> _logger;

    public ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception exception)
        {
            var (statusCode, message) = exception switch
            {
                MySqlException { Number: 1062 } =>
                    (StatusCodes.Status409Conflict, "A record with the same unique value already exists."),
                MySqlException { Number: 1452 } =>
                    (StatusCodes.Status400BadRequest, "A referenced record does not exist."),
                ResourceConflictException =>
                    (StatusCodes.Status409Conflict, "The request conflicts with the current resource state."),
                AiConfigurationException =>
                    (StatusCodes.Status503ServiceUnavailable, "AI provider configuration is incomplete."),
                AiProviderException =>
                    (StatusCodes.Status502BadGateway, "An AI or document-search provider could not complete the request."),
                HttpRequestException =>
                    (StatusCodes.Status502BadGateway, "A configured external service could not be reached."),
                ArgumentException =>
                    (StatusCodes.Status400BadRequest, "The request contains an invalid value."),
                NotSupportedException =>
                    (StatusCodes.Status405MethodNotAllowed, "This operation is not supported for the resource."),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.")
            };
            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(exception, "An unhandled exception occurred while processing the request.");
            }
            else
            {
                _logger.LogWarning(exception, "A database constraint rejected the request.");
            }

            if (context.Response.HasStarted)
            {
                throw;
            }

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                success = false,
                message
            });
        }
    }
}
