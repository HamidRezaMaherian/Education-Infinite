using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.Order.Infrastructure.Commands;
using Edu_Infinite.Order.Infrastructure.Database;
using Edu_Infinite.Order.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Order.Infrastructure.Tests;

public class CreatePendingOrderTests
{
    private SqliteConnection _connection = null!;
    private DbContextOptions<OrderAppDbContext> _options = null!;

    [SetUp]
    public async Task OpenDatabase()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();
        _options = new DbContextOptionsBuilder<OrderAppDbContext>().UseSqlite(_connection).Options;

        await using var db = new OrderAppDbContext(_options);
        await db.Database.EnsureCreatedAsync();
    }

    [TearDown]
    public async Task CloseDatabase() => await _connection.DisposeAsync();

    [Test]
    public async Task Persists_the_buyer_total_and_every_catalog_item_as_one_pending_order()
    {
        var first = Course(12.34m);
        var second = Course(0m);
        var unrelated = Course(20m);

        var id = await Create("synthetic-buyer", [second.Id, first.Id], first, unrelated, second);

        await using var db = new OrderAppDbContext(_options);
        var saved = await db.Orders.Include(i => i.Items).SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(saved.Id, Is.EqualTo(id));
            Assert.That(saved.UserName, Is.EqualTo("synthetic-buyer"));
            Assert.That(saved.TotalPrice, Is.EqualTo(12.34m));
            Assert.That(saved.PaymentTrackingNumber, Is.Null);
            Assert.That(saved.Items.Select(i => i.ItemId), Is.EquivalentTo(new[] { first.Id, second.Id }));
            Assert.That(saved.Items.All(i => i.OrderId == id), Is.True);
        });
    }

    [TestCase("missing")]
    [TestCase("draft")]
    [TestCase("inactive")]
    [TestCase("duplicates")]
    [TestCase("empty")]
    [TestCase("empty-id")]
    [TestCase("missing-buyer")]
    [TestCase("total-out-of-range")]
    public async Task Rejects_an_invalid_cart_without_saving_any_rows(string reason)
    {
        var price = reason == "total-out-of-range" ? 5000m : 10m;
        var first = Course(price);
        var second = reason == "draft" ? Draft() : Course(price);
        second.IsActive = reason != "inactive";
        var ids = reason switch
        {
            "missing" => new[] { first.Id, Guid.NewGuid() },
            "duplicates" => new[] { first.Id, first.Id },
            "empty" => Array.Empty<Guid>(),
            "empty-id" => new[] { Guid.Empty },
            _ => new[] { first.Id, second.Id }
        };
        var buyer = reason == "missing-buyer" ? " " : "synthetic-buyer";

        Assert.CatchAsync<ArgumentException>(async () => await Create(buyer, ids, first, second));

        await AssertDatabaseEmpty();
    }

    [Test]
    public async Task Rolls_back_the_order_and_the_first_item_if_a_later_item_cannot_be_saved()
    {
        await using (var db = new OrderAppDbContext(_options))
        {
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER fail_second_order_item
                BEFORE INSERT ON OrderItems
                WHEN (SELECT COUNT(*) FROM OrderItems) > 0
                BEGIN
                    SELECT RAISE(ABORT, 'Synthetic database failure');
                END;
                """);
        }

        var first = Course(1m);
        var second = Course(2m);
        Assert.ThrowsAsync<DbUpdateException>(async () =>
            await Create("synthetic-buyer", [first.Id, second.Id], first, second));

        await AssertDatabaseEmpty();
    }

    private async Task<Guid> Create(string buyer, IReadOnlyList<Guid> ids, params CourseDefinition[] catalog)
    {
        var courses = new Mock<IQueryRepository<CourseDefinition>>(MockBehavior.Strict);
        courses.Setup(i => i.ListAsync(It.IsAny<ISpecification<CourseDefinition>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ISpecification<CourseDefinition> spec, CancellationToken _) => spec.Evaluate(catalog).ToList());

        var services = new ServiceCollection();
        services.AddSingleton(courses.Object);
        services.AddScoped(_ => new OrderAppDbContext(_options));
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(CreatePendingOrder).Assembly));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(new CreatePendingOrder(buyer, ids));
    }

    private async Task AssertDatabaseEmpty()
    {
        await using var db = new OrderAppDbContext(_options);
        Assert.That(await db.Orders.AnyAsync(), Is.False);
        Assert.That(await db.OrderItems.AnyAsync(), Is.False);
    }

    private static CourseDefinition Course(decimal price) =>
        new(Guid.NewGuid(), "Course", "Summary", "Description", price, Image(), Video(),
            Guid.NewGuid(), "synthetic-instructor", SkillLevel.BEGINNER);

    private static CourseDefinition Draft() =>
        CourseDefinition.CreateDraft(new CourseDraftDetails("Draft", "Summary", "Description", 5m, Image(), Video(),
            Guid.NewGuid(), SkillLevel.BEGINNER), "synthetic-instructor");

    private static Blob Image() => new("https://example.invalid/cover.png");
    private static Blob Video() => new("https://example.invalid/intro.mp4");
}
