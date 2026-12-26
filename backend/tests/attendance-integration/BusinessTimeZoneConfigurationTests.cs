using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SmartSolutionsLab.Roomy.Attendance.Api;
using SmartSolutionsLab.Roomy.Attendance.Application.Ports;
using SmartSolutionsLab.Roomy.TestSupport;

namespace SmartSolutionsLab.Roomy.Attendance.IntegrationTests;

public sealed class BusinessTimeZoneConfigurationTests
{
    private static readonly DateTimeOffset lateEveningInUtc = new(2026, 6, 9, 23, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null, 10)]
    [InlineData("America/New_York", 9)]
    public async Task The_business_day_follows_the_configured_time_zone(string? timeZone, int expectedDay)
    {
        await using var app = Host(timeZone);

        app.Services.GetRequiredService<IBusinessClock>().Today.Value.ShouldBe(new DateOnly(2026, 6, expectedDay));
    }

    [Fact]
    public async Task An_unknown_time_zone_stops_the_start()
    {
        await using var app = Host("Not/AZone");

        Should.Throw<TimeZoneNotFoundException>(() => app.Services);
    }

    private static WebApplicationFactory<AttendanceApiHost> Host(string? timeZone) =>
        new WebApplicationFactory<AttendanceApiHost>().WithWebHostBuilder(webHost =>
        {
            webHost.UseSetting("ConnectionStrings:attendance", "Host=localhost;Database=attendance;Username=ci;Password=ci");
            webHost.UseSetting("Keycloak:BaseAddress", "http://keycloak.localhost");
            webHost.UseSetting("Attendance:CompanyId", "00000000-0000-0000-0000-000000000001");
            webHost.UseSetting("Attendance:TimeZone", timeZone);
            webHost.UseSetting("Messaging:Enabled", "false");

            webHost.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedTimeProvider(lateEveningInUtc)));
        });
}
