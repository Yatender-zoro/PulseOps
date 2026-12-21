using Moq;
using PulseOps.Application.DTOs;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Security;
using PulseOps.Application.Services;
using PulseOps.Domain.Entities;
using Xunit;

namespace PulseOps.Tests;

public sealed class ProjectAndEventServiceTests
{
    [Fact]
    public async Task CreateProject_returns_key_once_and_persists_only_hash()
    {
        Project? stored = null;
        var repository = new Mock<IProjectRepository>();
        repository.Setup(x => x.AddAsync(It.IsAny<Project>()))
            .Callback<Project>(project => stored = project).Returns(Task.CompletedTask);

        var result = await new ProjectService(repository.Object)
            .CreateAsync(new CreateProjectRequest(" Demo ", " Description "));

        Assert.StartsWith("pulseops_live_", result.ApiKey);
        Assert.Equal(ApiKeyGenerator.Hash(result.ApiKey), stored!.ApiKeyHash);
        Assert.DoesNotContain(result.ApiKey, stored.ApiKeyHash);
        Assert.Equal("Demo", result.Name);
        repository.Verify(x => x.AddAsync(It.IsAny<Project>()), Times.Once);
    }

    [Fact]
    public async Task ProjectService_retrieves_project_by_id()
    {
        var project = Project.Create("Demo", "", ApiKeyGenerator.Hash("key"));
        var repository = new Mock<IProjectRepository>();
        repository.Setup(x => x.GetByIdAsync(project.Id)).ReturnsAsync(project);

        var result = await new ProjectService(repository.Object).GetByIdAsync(project.Id);

        Assert.NotNull(result);
        Assert.Equal(project.Id, result.Id);
        Assert.Equal(project.Name, result.Name);
    }

    [Fact]
    public async Task CreateEvent_persists_then_publishes()
    {
        var calls = new List<string>();
        var repository = new Mock<IEventRepository>();
        repository.Setup(x => x.AddAsync(It.IsAny<Event>()))
            .Callback(() => calls.Add("persist")).Returns(Task.CompletedTask);
        var publisher = new Mock<IEventPublisher>();
        publisher.Setup(x => x.PublishAsync(It.IsAny<Event>()))
            .Callback(() => calls.Add("publish")).Returns(Task.CompletedTask);

        var result = await new EventService(repository.Object, publisher.Object)
            .CreateAsync(Guid.NewGuid(), new CreateEventRequest(" created ", "{\"ok\":true}"));

        Assert.Equal(new[] { "persist", "publish" }, calls);
        Assert.Equal("created", result.EventType);
        repository.Verify(x => x.AddAsync(It.Is<Event>(e => e.Id == result.Id)), Times.Once);
        publisher.Verify(x => x.PublishAsync(It.Is<Event>(e => e.Id == result.Id)), Times.Once);
    }

    [Fact]
    public async Task CreateEvent_rejects_invalid_json_without_side_effects()
    {
        var repository = new Mock<IEventRepository>();
        var publisher = new Mock<IEventPublisher>();

        var error = await Assert.ThrowsAsync<ArgumentException>(() =>
            new EventService(repository.Object, publisher.Object)
                .CreateAsync(Guid.NewGuid(), new CreateEventRequest("created", "{bad")));

        Assert.Equal("Invalid JSON payload.", error.Message);
        repository.Verify(x => x.AddAsync(It.IsAny<Event>()), Times.Never);
        publisher.Verify(x => x.PublishAsync(It.IsAny<Event>()), Times.Never);
    }

    [Fact]
    public async Task CreateEvent_leaves_persisted_row_when_publishing_fails()
    {
        var repository = new Mock<IEventRepository>();
        repository.Setup(x => x.AddAsync(It.IsAny<Event>())).Returns(Task.CompletedTask);
        var publisher = new Mock<IEventPublisher>();
        publisher.Setup(x => x.PublishAsync(It.IsAny<Event>())).ThrowsAsync(new InvalidOperationException("Redis unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new EventService(repository.Object, publisher.Object)
                .CreateAsync(Guid.NewGuid(), new CreateEventRequest("created", "{}")));

        repository.Verify(x => x.AddAsync(It.IsAny<Event>()), Times.Once);
    }
}
