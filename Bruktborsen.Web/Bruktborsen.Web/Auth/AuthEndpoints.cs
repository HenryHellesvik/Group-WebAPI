using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Bruktborsen.Web.Auth;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // POST /logout fra et skjema med antiforgery-token
        app.MapPost("/logout", async (HttpContext context, [FromForm] string? returnUrl) =>
        {
            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.LocalRedirect(ReturnUrls.Sanitize(returnUrl));
        });

        // BFF-proxy: WebAssembly-komponenter kaller /bff/api/..., og serveren
        // videresender til API-et med token fra cookien.
        app.Map("/bff/{**path}", ForwardToApiAsync);

        return app;
    }

    private static async Task ForwardToApiAsync(HttpContext context, string? path, IHttpClientFactory httpClientFactory)
    {
        // Ikke la feilsidene (HTML) overta. Klienten skal få API-ets svar som det er.
        var statusCodePages = context.Features.Get<IStatusCodePagesFeature>();
        if (statusCodePages is not null) statusCodePages.Enabled = false;

        // Bare vanlige API-kall. Login/registrering går via serveren, ikke via proxyen.
        if (path is null || !path.StartsWith("api/")
            || (path.StartsWith("api/auth/") && path != "api/auth/me"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var request = new HttpRequestMessage(
            new HttpMethod(context.Request.Method),
            path + context.Request.QueryString.Value);

        if (context.Request.ContentLength > 0 || context.Request.Headers.TransferEncoding.Count > 0)
        {
            request.Content = new StreamContent(context.Request.Body);
            if (context.Request.ContentType is not null)
                request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(context.Request.ContentType);
        }

        var token = context.User.FindFirst(AuthClaims.AccessToken)?.Value;
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        try
        {
            var http = httpClientFactory.CreateClient(AuthService.ApiClientName);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, context.RequestAborted);

            context.Response.StatusCode = (int)response.StatusCode;
            if (response.Content.Headers.ContentType is { } contentType)
                context.Response.ContentType = contentType.ToString();

            await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
        }
        catch (HttpRequestException)
        {
            await Results.Problem(
                detail: "Får ikke kontakt med Bruktbørsen akkurat nå. Prøv igjen om litt.",
                statusCode: StatusCodes.Status502BadGateway).ExecuteAsync(context);
        }
    }
}