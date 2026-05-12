using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using QuiptMapping.Api.Security;
using Xunit;

namespace QuiptMapping.Tests.Security;

public class ApiKeyMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_WhenDisabled_CallsNext()
    {
        var opts = new ApiSecurityOptions();
        var nextCalled = false;
        var mw = new ApiKeyMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }, opts,
            NullLogger<ApiKeyMiddleware>.Instance);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/Mapping/generate";
        await mw.InvokeAsync(ctx);
        Assert.True(nextCalled);
        Assert.Equal(200, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenRequiredAndMissingKey_Returns401()
    {
        var opts = new ApiSecurityOptions
        {
            RequireApiKey = true,
            HeaderName = "X-Api-Key",
            ValidKeySet = new HashSet<string>(StringComparer.Ordinal) { "secret-key" }
        };
        var nextCalled = false;
        var mw = new ApiKeyMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }, opts,
            NullLogger<ApiKeyMiddleware>.Instance);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/Ml/status";
        ctx.Response.Body = new MemoryStream();
        await mw.InvokeAsync(ctx);
        Assert.False(nextCalled);
        Assert.Equal(401, ctx.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_WhenRequiredAndValidKey_CallsNext()
    {
        var opts = new ApiSecurityOptions
        {
            RequireApiKey = true,
            HeaderName = "X-Api-Key",
            ValidKeySet = new HashSet<string>(StringComparer.Ordinal) { "secret-key" }
        };
        var nextCalled = false;
        var mw = new ApiKeyMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }, opts,
            NullLogger<ApiKeyMiddleware>.Instance);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/api/Ml/status";
        ctx.Request.Headers["X-Api-Key"] = "secret-key";
        await mw.InvokeAsync(ctx);
        Assert.True(nextCalled);
    }

    [Fact]
    public async Task InvokeAsync_NonApiPath_BypassesKey()
    {
        var opts = new ApiSecurityOptions
        {
            RequireApiKey = true,
            HeaderName = "X-Api-Key",
            ValidKeySet = new HashSet<string>(StringComparer.Ordinal) { "secret-key" }
        };
        var nextCalled = false;
        var mw = new ApiKeyMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }, opts,
            NullLogger<ApiKeyMiddleware>.Instance);
        var ctx = new DefaultHttpContext();
        ctx.Request.Path = "/health";
        await mw.InvokeAsync(ctx);
        Assert.True(nextCalled);
    }
}
