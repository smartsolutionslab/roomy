using Microsoft.Extensions.Configuration;
using Shouldly;
using SmartSolutionsLab.Roomy.Web.Http;

namespace SmartSolutionsLab.Roomy.Web.Http.Tests;

public class MessagingConfigurationTests
{
    [Theory]
    [InlineData(null, null, true)]
    [InlineData("true", null, true)]
    [InlineData("false", null, false)]
    [InlineData(null, "true", false)]
    [InlineData("true", "true", false)]
    public void Messaging_is_on_unless_it_is_disabled_or_the_openapi_document_is_emitted(string? enabled, string? emitting, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:Enabled"] = enabled,
                ["OpenApi:EmitDocument"] = emitting,
            })
            .Build();

        configuration.IsMessagingEnabled().ShouldBe(expected);
    }
}
