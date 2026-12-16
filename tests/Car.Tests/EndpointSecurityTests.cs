using System.Net;
using System.Net.Http.Json;
using Car.Web.Contracts;

namespace Car.Tests;

public sealed class EndpointSecurityTests
{
    private static readonly Guid CarId = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid AttachmentId = Guid.Parse("22222222-2222-4222-8222-222222222222");

    public static IEnumerable<object[]> ApiEndpoints()
    {
        yield return [HttpMethod.Get, "/api/v1/me"];
        yield return [HttpMethod.Get, "/api/v1/users/assignees?role=Car.Owner"];
        yield return [HttpMethod.Get, "/api/v1/cars/summary"];
        yield return [HttpMethod.Get, "/api/v1/cars"];
        yield return [HttpMethod.Get, $"/api/v1/cars/{CarId:D}"];
        yield return [HttpMethod.Get, $"/api/v1/cars/{CarId:D}/transitions"];
        yield return [HttpMethod.Post, "/api/v1/cars"];
        yield return [HttpMethod.Put, $"/api/v1/cars/{CarId:D}"];
        yield return [HttpMethod.Post, $"/api/v1/cars/{CarId:D}/transitions"];
        yield return [HttpMethod.Get, $"/api/v1/cars/{CarId:D}/attachments"];
        yield return [HttpMethod.Post, $"/api/v1/cars/{CarId:D}/attachments"];
        yield return [HttpMethod.Get, $"/api/v1/cars/{CarId:D}/attachments/{AttachmentId:D}"];
        yield return [HttpMethod.Delete, $"/api/v1/cars/{CarId:D}/attachments/{AttachmentId:D}"];
    }

    [Theory]
    [MemberData(nameof(ApiEndpoints))]
    public async Task EveryApiEndpoint_RequiresAuthenticationAndCarRole(HttpMethod method, string path)
    {
        using var factory = new IntegrationTestFactory();
        using var anonymousClient = factory.CreateClient();
        using var anonymousResponse = await SendAsync(anonymousClient, method, path);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        using var noRoleClient = factory.CreateAuthenticatedClient("user-without-car-role");
        using var noRoleResponse = await SendAsync(noRoleClient, method, path);

        Assert.Equal(HttpStatusCode.Forbidden, noRoleResponse.StatusCode);
    }

    [Fact]
    public async Task AssigneesEndpoint_ReturnsUsersForRequestedRole()
    {
        using var factory = new IntegrationTestFactory();
        await factory.SeedAsync([]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");

        var response = await client.GetAsync("/api/v1/users/assignees?role=Car.Owner");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var assignees = await response.Content.ReadFromJsonAsync<CarAssigneeResponse[]>();
        Assert.NotNull(assignees);
        var assignee = Assert.Single(assignees);
        Assert.Equal(IntegrationTestFactory.OwnerId, assignee.Id);
        Assert.Equal("Test Owner", assignee.DisplayName);
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path)
    {
        var request = new HttpRequestMessage(method, path);
        if (method == HttpMethod.Post || method == HttpMethod.Put)
        {
            request.Content = JsonContent.Create(new { });
        }

        return client.SendAsync(request);
    }
}
