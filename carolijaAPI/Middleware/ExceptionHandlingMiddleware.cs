using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace carolijaAPI.Middleware
{
    public class ExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionHandlingMiddleware> _logger;

        public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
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
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // Klijent je prekinuo zahtjev – nema potrebe logovati gresku.
                context.Response.StatusCode = 499;
            }
            catch (Exception ex)
            {
                if (context.Response.HasStarted)
                {
                    throw;
                }

                var (status, message) = ex switch
                {
                    DbUpdateConcurrencyException => (HttpStatusCode.Conflict, "Podaci su u međuvremenu izmijenjeni. Osvježite stranicu i pokušajte ponovo."),
                    DbUpdateException => (HttpStatusCode.Conflict, "Promjenu nije moguće sačuvati zbog povezanih podataka."),
                    InvalidOperationException => (HttpStatusCode.InternalServerError, ex.Message),
                    _ => (HttpStatusCode.InternalServerError, "Greška na serveru. Pokušajte ponovo.")
                };

                _logger.LogError(ex, "Unhandled exception for {Path}", context.Request.Path);
                context.Response.StatusCode = (int)status;
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync(JsonSerializer.Serialize(new { message }));
            }
        }
    }
}
