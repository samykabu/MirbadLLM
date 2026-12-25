using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MirbadLLM.Core;
using MirbadLLM.Web;
using MirbadLLM.Web.Components.Layout;

namespace MirbadLLM.UnitTests.Auth;

#pragma warning disable CA1707 // underscore test names read better for these scenarios.

/// <summary>What each role gets from the real app: every <c>/api</c> route as it is mapped, and every page of the menu.</summary>
public sealed partial class ApiRoleTests(ApiRoleTests.Host host) : IClassFixture<ApiRoleTests.Host>
{
    /// <summary>One master with the three seeded users; a request carries the session of the role it asks for.</summary>
    public sealed class Host : IDisposable
    {
        internal AuthWebFactory Factory { get; } = new();

        internal HttpClient Client { get; }

        public Host() => Client = Factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        internal async Task<HttpResponseMessage> SendAsync(string method, string path, UserRole? role)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (role is { } r)
            {
                request.Headers.Add("Cookie", TestAdmin.CookieHeader(Factory.Services, TestAdmin.Session(r)));
            }

            if (method is not ("GET" or "HEAD"))
            {
                request.Content = new StringContent("{}", Encoding.UTF8, "application/json");
            }

            return await Client.SendAsync(request, TestContext.Current.CancellationToken);
        }

        public void Dispose()
        {
            Client.Dispose();
            Factory.Dispose();
        }
    }

    // Every console route under /api as mapped: (method, pattern).
    private List<(string Method, string Pattern)> Mapped() =>
        [.. host.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => ApiRoles.Normal(e.RoutePattern.RawText).StartsWith("/api/", StringComparison.Ordinal) && e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Select(m => (m, ApiRoles.Normal(e.RoutePattern.RawText))) ?? [])
            .Distinct()];

    [Fact]
    public void EveryApiRoute_IsInTheTable_AndTheTableNamesNoOther()
    {
        var mapped = Mapped();

        Assert.Equal([], mapped.Where(r => !ApiRoles.Routes.ContainsKey(r)));
        Assert.Equal([], ApiRoles.Routes.Keys.Except(mapped));
        // Looking is for everyone but keys, audit and backup files; what a Viewer may post is a calculation.
        Assert.Equal([("POST", "/api/nodes/{id}/fit")], ApiRoles.Routes.Where(r => r.Key.Method != "GET" && r.Value == UserRole.Viewer).Select(r => r.Key));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(UserRole.Viewer)]
    [InlineData(UserRole.Operator)]
    public async Task EveryApiRouteAboveARole_AnswersIt403_AndNoSession401(UserRole? role)
    {
        var wrong = new List<string>();
        int tried = 0;
        foreach (var (method, pattern) in Mapped().Where(r => role is null || ApiRoles.For(r.Method, r.Pattern) > role))
        {
            string path = Parameter().Replace(pattern, "1");
            using var response = await host.SendAsync(method, path, role);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            tried++;
            if (role is null ? response.StatusCode != HttpStatusCode.Unauthorized
                : response.StatusCode != HttpStatusCode.Forbidden || !body.Contains($"Needs the {ApiRoles.For(method, pattern)} role", StringComparison.Ordinal))
            {
                wrong.Add($"{method} {path}: {(int)response.StatusCode} {body}");
            }
        }

        Assert.Equal([], wrong);
        Assert.True(tried > 20, $"Only {tried} routes were tried.");
    }

    [Theory]
    [InlineData(UserRole.Viewer)]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Admin)]
    public async Task WhatARoleMayRead_IsNotRefused(UserRole role)
    {
        foreach (var (method, pattern) in Mapped().Where(r => r.Method == "GET" && ApiRoles.For(r.Method, r.Pattern) <= role))
        {
            using var response = await host.SendAsync(method, Parameter().Replace(pattern, "1"), role);
            Assert.False(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"{pattern} as {role}: {response.StatusCode}");
        }
    }

    [Theory]
    [InlineData(UserRole.Viewer)]
    [InlineData(UserRole.Operator)]
    [InlineData(UserRole.Admin)]
    public async Task EveryPageOfTheMenu_OpensForItsRole_AndSaysWhatItNeedsToTheOthers(UserRole role)
    {
        foreach (var item in NavMap.Goals.Where(g => g != NavMap.Development).SelectMany(g => g.Items))
        {
            using var response = await host.SendAsync("GET", "/" + item.Href, role);
            string html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            bool may = item.Needs <= role;
            Assert.True(response.StatusCode == (may ? HttpStatusCode.OK : HttpStatusCode.Forbidden), $"/{item.Href} as {role}: {response.StatusCode}");
            Assert.Equal(!may, html.Contains("data-testid=\"needs-role\"", StringComparison.Ordinal));
            // The menu offers only what opens.
            if (!may)
            {
                Assert.Contains($"This page needs the {item.Needs} role", html, StringComparison.Ordinal);
                Assert.DoesNotContain($" href=\"{item.Href}\"", html, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task ApiClientsWithAKey_AreNotAskedForARole()
    {
        // /v1 and the Ollama routes have their own rules (no key exists here, so they are open), also with a Viewer's cookie.
        foreach (string path in new[] { "/v1/models", "/api/tags", "/api/version" })
        {
            using var response = await host.SendAsync("GET", path, UserRole.Viewer);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex Parameter();
}
