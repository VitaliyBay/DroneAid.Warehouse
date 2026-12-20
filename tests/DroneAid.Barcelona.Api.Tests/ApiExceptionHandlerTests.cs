using System.Text.Json;
using DroneAid.Barcelona.Api.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace DroneAid.Barcelona.Api.Tests;

public sealed class ApiExceptionHandlerTests
{
    private static async Task<(DefaultHttpContext Context, JsonElement Body)> Handle(
        Exception exception,
        ILogger<ApiExceptionHandler>? logger = null,
        CancellationToken requestAborted = default)
    {
        var context = new DefaultHttpContext { TraceIdentifier = "trace-123" };
        context.Response.Body = new MemoryStream();
        context.RequestAborted = requestAborted;

        var handled = await new ApiExceptionHandler(logger ?? NullLogger<ApiExceptionHandler>.Instance)
            .TryHandleAsync(context, exception, CancellationToken.None);

        Assert.True(handled);
        context.Response.Body.Position = 0;
        var body = context.Response.Body.Length == 0
            ? default
            : await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body, cancellationToken: CancellationToken.None);
        return (context, body);
    }

    [Fact]
    public async Task An_unexpected_error_becomes_a_500_in_the_standard_shape_with_a_trace_id()
    {
        var (context, body) = await Handle(new InvalidOperationException("secret connection detail"));

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("server.error", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("message").GetString()));
        Assert.Equal("trace-123", body.GetProperty("args").GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task The_response_never_contains_details_of_the_exception()
    {
        var (context, _) = await Handle(new InvalidOperationException("secret connection detail"));

        context.Response.Body.Position = 0;
        var text = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.DoesNotContain("secret", text);
        Assert.DoesNotContain("InvalidOperationException", text);
    }

    [Fact]
    public async Task An_unexpected_error_is_logged_with_its_exception()
    {
        var logger = new ListLogger<ApiExceptionHandler>();
        var exception = new InvalidOperationException("boom");

        await Handle(exception, logger);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public async Task A_unique_violation_from_the_database_becomes_a_409_conflict()
    {
        var (context, body) = await Handle(UniqueViolationInterceptor.CreateException());

        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Equal("request.conflict", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_failed_save_that_is_not_a_unique_violation_is_still_a_500()
    {
        var (context, body) = await Handle(new DbUpdateException("other", new InvalidOperationException()));

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("server.error", body.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest)]
    [InlineData(StatusCodes.Status413PayloadTooLarge)]
    public async Task A_request_the_server_refused_keeps_its_status_and_is_not_logged_as_an_error(int status)
    {
        var logger = new ListLogger<ApiExceptionHandler>();

        var (context, body) = await Handle(new BadHttpRequestException("secret header detail", status), logger);

        Assert.Equal(status, context.Response.StatusCode);
        Assert.Equal("request.invalid", body.GetProperty("code").GetString());
        Assert.DoesNotContain(logger.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("secret"));
    }

    [Fact]
    public async Task A_unique_violation_is_logged_without_a_stack_trace()
    {
        var logger = new ListLogger<ApiExceptionHandler>();

        await Handle(UniqueViolationInterceptor.CreateException(), logger);

        Assert.DoesNotContain(logger.Entries, entry => entry.Exception is not null || entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task A_request_cancelled_by_the_client_is_not_an_error()
    {
        var logger = new ListLogger<ApiExceptionHandler>();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var (context, _) = await Handle(new OperationCanceledException(), logger, cancelled.Token);

        Assert.Equal(499, context.Response.StatusCode);
        Assert.DoesNotContain(logger.Entries, entry => entry.Level >= LogLevel.Warning);
    }
}
