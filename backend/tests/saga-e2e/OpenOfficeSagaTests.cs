using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Shouldly;

namespace SmartSolutionsLab.Roomy.Saga.E2ETests;

public sealed class OpenOfficeSagaTests(SagaStackFixture fixture)
{
    [Fact]
    public async Task A_room_of_a_new_office_can_be_booked_on_a_stack_without_demo_data()
    {
        var office = await PostAsync("offices", new { name = $"Office {Guid.CreateVersion7():n}", location = "Berlin" });
        var room = await PostAsync($"offices/{office["id"]}/rooms", new { name = "Polaris", capacity = 4 });

        await fixture.WaitForBookableRoomAsync(room["id"]!.GetValue<Guid>(), TestContext.Current.CancellationToken);
    }

    private async Task<JsonNode> PostAsync(string path, object body)
    {
        var token = await fixture.AcquireUserTokenAsync(
            SagaStackFixture.AdminEmail, SagaStackFixture.AdminPassword, TestContext.Current.CancellationToken);
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await fixture.Organization.SendAsync(request, TestContext.Current.CancellationToken);
        var answer = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.IsSuccessStatusCode.ShouldBeTrue($"{path}: {(int)response.StatusCode} {answer}");

        return JsonNode.Parse(answer)!;
    }
}
