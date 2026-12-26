namespace SmartSolutionsLab.Roomy.TestSupport;

public static class HttpClientAuthenticationExtensions
{
    public static HttpClient AuthenticateAs(this HttpClient client, Guid subject, params string[] roles)
    {
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubjectHeader, subject.ToString());
        if (roles.Length > 0) client.DefaultRequestHeaders.Add(TestAuthHandler.RolesHeader, string.Join(',', roles));

        return client;
    }

    public static HttpClient AsAdministrator(this HttpClient client) => client.AuthenticateAs(Guid.NewGuid(), "administrator");
}
