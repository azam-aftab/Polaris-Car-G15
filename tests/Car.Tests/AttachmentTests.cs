using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Car.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;

namespace Car.Tests;

public sealed class AttachmentTests
{
    [Fact]
    public async Task Upload_AcceptsFileExactly25Megabytes()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(CarStatus.Open);
        await factory.SeedAsync([car]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");
        using var form = new MultipartFormDataContent();
        var bytes = new byte[25 * 1024 * 1024];
        Array.Fill(bytes, (byte)'x');
        form.Add(new ByteArrayContent(bytes), "files", "maximum.txt");

        using var response = await client.PostAsync($"/api/v1/cars/{car.Id:D}/attachments", form);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsFileLargerThan25Megabytes()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(CarStatus.Open);
        await factory.SeedAsync([car]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");
        using var form = new MultipartFormDataContent();
        var bytes = new byte[25 * 1024 * 1024 + 1];
        Array.Fill(bytes, (byte)'x');
        form.Add(new ByteArrayContent(bytes), "files", "oversized.txt");

        using var response = await client.PostAsync($"/api/v1/cars/{car.Id:D}/attachments", form);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsTheTwentyFirstAttachmentForOneCar()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(CarStatus.Open);
        await factory.SeedAsync([car]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");

        using (var form = new MultipartFormDataContent())
        {
            for (var index = 0; index < 20; index++)
            {
                form.Add(
                    new StringContent($"Synthetic attachment {index}"),
                    "files",
                    $"file-{index}.txt");
            }

            using var response = await client.PostAsync($"/api/v1/cars/{car.Id:D}/attachments", form);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        using var overflowForm = CreateTextUpload("extra.txt");
        using var overflowResponse = await client.PostAsync(
            $"/api/v1/cars/{car.Id:D}/attachments",
            overflowForm);

        Assert.Equal(HttpStatusCode.Conflict, overflowResponse.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsExecutableRenamedAsPdf()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(CarStatus.Open);
        await factory.SeedAsync([car]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent([0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00]), "files", "report.pdf");

        using var response = await client.PostAsync($"/api/v1/cars/{car.Id:D}/attachments", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Download_RejectsSignedInUserWithoutCarRole()
    {
        using var factory = new IntegrationTestFactory();
        using var client = factory.CreateAuthenticatedClient("user-without-car-role");

        using var response = await client.GetAsync(
            "/api/v1/cars/11111111-1111-4111-8111-111111111111/attachments/22222222-2222-4222-8222-222222222222");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ClosedCar_IsReadOnlyForAttachmentUploadAndRemoval()
    {
        using var factory = new IntegrationTestFactory();
        var car = factory.CreateCar(CarStatus.Closed);
        var attachmentId = Guid.NewGuid();
        var attachment = new CarAttachment
        {
            Id = attachmentId,
            CarId = car.Id,
            FileName = "retained.txt",
            ContentType = "text/plain",
            SizeBytes = 10,
            Sha256 = new string('A', 64),
            StoredName = $"{car.Id:D}/{attachmentId:D}",
            UploadedBy = IntegrationTestFactory.OwnerId,
            UploadedAt = factory.Clock.GetUtcNow()
        };
        await factory.SeedAsync([car], [attachment]);
        using var client = factory.CreateAuthenticatedClient(
            IntegrationTestFactory.OwnerId,
            "Car.Owner");

        using var uploadForm = CreateTextUpload("after-close.txt");
        using var uploadResponse = await client.PostAsync(
            $"/api/v1/cars/{car.Id:D}/attachments",
            uploadForm);
        using var removeResponse = await client.DeleteAsync(
            $"/api/v1/cars/{car.Id:D}/attachments/{attachmentId:D}");

        Assert.Equal(HttpStatusCode.Forbidden, uploadResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, removeResponse.StatusCode);

        using var scope = factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Car.Infrastructure.Persistence.CarDbContext>();
        var persistedAttachment = await dbContext.CarAttachments.FindAsync(attachmentId);
        Assert.Null(persistedAttachment?.DeletedAt);
    }

    private static MultipartFormDataContent CreateTextUpload(string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new StringContent("Synthetic attachment content.", Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        form.Add(content, "files", fileName);
        return form;
    }
}
