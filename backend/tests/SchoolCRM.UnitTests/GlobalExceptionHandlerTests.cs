using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SchoolCRM.Api;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task ExceptionDetailsAreNotExposedInPublicResponse()
    {
        await using var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Request.Headers.Accept = "application/json";
        await using var body = new MemoryStream();
        context.Response.Body = body;
        var secret = Guid.NewGuid().ToString("N");
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance,
            services.GetRequiredService<IProblemDetailsService>());

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException(secret), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);
        body.Position = 0;
        var text = await new StreamReader(body).ReadToEndAsync();
        Assert.DoesNotContain(secret, text);
        Assert.DoesNotContain(nameof(InvalidOperationException), text);
        using var document = JsonDocument.Parse(text);
        Assert.Equal(500, document.RootElement.GetProperty("status").GetInt32());
        Assert.False(document.RootElement.TryGetProperty("detail", out _));
        Assert.False(document.RootElement.TryGetProperty("stackTrace", out _));
    }
}
