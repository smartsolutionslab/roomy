using System.Net;

namespace SmartSolutionsLab.Roomy.Gateway.IntegrationTests;

public sealed class Browser(HttpMessageHandler gateway) : IDisposable
{
    private readonly HttpMessageInvoker gatewayClient = new(gateway);
    private readonly HttpMessageInvoker network = new(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false });
    private readonly CookieContainer cookies = new();
    private readonly List<Page> gatewayPages = [];

    public IReadOnlyList<Page> GatewayPages => gatewayPages;

    public Task<Page> OpenAsync(string gatewayPath) => OpenAsync(new Uri(GatewayHost.PublicAddress, gatewayPath));

    public Task<Page> OpenAsync(Uri address) => NavigateAsync(HttpMethod.Get, address);

    public Task<Page> PostAsync(string gatewayPath) =>
        NavigateAsync(HttpMethod.Post, new Uri(GatewayHost.PublicAddress, gatewayPath));

    public Task<Page> SubmitAsync(Page page, params (string Name, string Value)[] entries)
    {
        var fields = page.HiddenFields;
        foreach (var (name, value) in entries)
        {
            fields[name] = value;
        }

        return NavigateAsync(HttpMethod.Post, page.FormAction, new FormUrlEncodedContent(fields));
    }

    public void TakeCookie(string setCookie) => TakeCookie(setCookie, GatewayHost.PublicAddress);

    private void TakeCookie(string setCookie, Uri origin) => cookies.SetCookies(AsSecureOrigin(origin), setCookie);

    // Follows redirects between Keycloak's own pages, but stops at every answer that comes from the gateway or leads to it.
    private async Task<Page> NavigateAsync(HttpMethod method, Uri address, HttpContent? content = null)
    {
        var page = await SendAsync(method, address, content);
        while (page.RedirectsTo is { } next && !IsGateway(page.Address) && !IsGateway(next))
        {
            page = await SendAsync(HttpMethod.Get, next);
        }

        return page;
    }

    private async Task<Page> SendAsync(HttpMethod method, Uri address, HttpContent? content = null)
    {
        using var request = new HttpRequestMessage(method, address) { Content = content };
        var cookieHeader = cookies.GetCookieHeader(AsSecureOrigin(address));
        if (cookieHeader.Length > 0) request.Headers.Add("Cookie", cookieHeader);

        using var response = await (IsGateway(address) ? gatewayClient : network)
            .SendAsync(request, TestContext.Current.CancellationToken);

        var setCookies = response.Headers.TryGetValues("Set-Cookie", out var values) ? values.ToArray() : [];
        foreach (var setCookie in setCookies)
        {
            TakeCookie(setCookie, address);
        }

        var page = new Page(
            address,
            response.StatusCode,
            response.Headers.Location is { } location ? new Uri(address, location) : null,
            setCookies,
            response.Headers.ToString(),
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        if (IsGateway(address)) gatewayPages.Add(page);
        return page;
    }

    private static bool IsGateway(Uri address) => address.Authority == GatewayHost.PublicAddress.Authority;

    // Browsers treat http://localhost as a secure origin and send it Secure cookies; CookieContainer does not.
    private static Uri AsSecureOrigin(Uri address) => new UriBuilder(address) { Scheme = Uri.UriSchemeHttps }.Uri;

    public void Dispose()
    {
        gatewayClient.Dispose();
        network.Dispose();
    }
}
