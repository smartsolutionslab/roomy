using Microsoft.Extensions.Configuration;

namespace SmartSolutionsLab.Roomy.Web.Http;

public static class MessagingConfiguration
{
    public static bool IsMessagingEnabled(this IConfiguration configuration) =>
        !configuration.IsEmittingOpenApiDocument() && configuration.GetValue("Messaging:Enabled", defaultValue: true);
}
