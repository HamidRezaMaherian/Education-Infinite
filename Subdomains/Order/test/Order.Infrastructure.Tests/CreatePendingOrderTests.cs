using System.Security.Claims;
using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.Order.Core.Specs;
using Edu_Infinite.Order.Infrastructure.Commands;
using Edu_Infinite.Order.Infrastructure.Database;
using Edu_Infinite.Order.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Http;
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
        const string buyer = "synthetic-buyer";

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

    [Test]
    public async Task Checkout_read_follows_the_authenticated_subject_when_the_display_name_changes()
    {
        var course = Course(12.34m);
        var owner = Buyer("owner", "same display name", mapped: true);
        var id = await Send(owner, new CreatePendingOrder([course.Id]), course);
        var result = await Send(Buyer("owner", "changed display name"), new GetPendingCheckoutOrder(id));

        Assert.That(result, Is.EqualTo(new PendingCheckoutOrder(id, 12.34m)));
        Assert.That(await Send(Buyer("other", "same display name"), new GetPendingCheckoutOrder(id)), Is.Null);
        Assert.That(await Send(Buyer("OWNER", "same display name"), new GetPendingCheckoutOrder(id)), Is.Null);
        Assert.That(await Send(Buyer("owner", "same display name", issuer: "https://other-identity.example.invalid"),
            new GetPendingCheckoutOrder(id)), Is.Null);
        Assert.That(await Send(owner, new GetPendingCheckoutOrder(Guid.NewGuid())), Is.Null);
    }

    [Test]
    public async Task Checkout_and_legacy_queries_keep_their_own_orders()
    {
        var course = Course(1m);
        var owner = Buyer("synthetic-buyer", "synthetic-buyer");
        var checkoutId = await Send(owner, new CreatePendingOrder([course.Id]), course);
        Guid legacyId;
        await using (var db = new OrderAppDbContext(_options))
        {
            var legacy = new OrderDefinition(null, "synthetic-buyer", 2m);
            db.Orders.Add(legacy);
            await db.SaveChangesAsync();
            legacyId = legacy.Id;

            var list = await new OrderRepository(db).ListAsync(new LegacyOrderListSpec(1, 10));
            Assert.That(list.Select(order => order.Id), Is.EqualTo(new[] { legacyId }));

            var checkout = await db.Orders.FindAsync(checkoutId);
            checkout!.SetPaymentTrackingNumber(123);
            await db.SaveChangesAsync();
        }

        Assert.That(await Send(owner, new GetPendingCheckoutOrder(legacyId)), Is.Null);
        Assert.That(await Send(owner, new GetPendingCheckoutOrder(checkoutId)), Is.Null);
    }

    [TestCase("anonymous")]
    [TestCase("no-subject")]
    [TestCase("no-issuer")]
    public async Task Checkout_requires_an_authenticated_identity_with_issuer_and_subject(string reason)
    {
        var course = Course(1m);
        var buyer = reason switch
        {
            "anonymous" => new ClaimsPrincipal(new ClaimsIdentity()),
            "no-subject" => Buyer("", "display name"),
            _ => Buyer("subject", "display name", issuer: "")
        };

        Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            await Send(buyer, new CreatePendingOrder([course.Id]), course));
        Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            await Send(buyer, new GetPendingCheckoutOrder(Guid.NewGuid())));
        await AssertDatabaseEmpty();
    }

    private static ClaimsPrincipal Buyer(string subject, string name, bool mapped = false,
        string issuer = "https://identity.example.invalid") =>
        new(new ClaimsIdentity(new[]
        {
            new Claim("iss", issuer),
            new Claim(mapped ? ClaimTypes.NameIdentifier : "sub", subject),
            new Claim(ClaimTypes.Name, name)
        }, "synthetic-authentication"));

    private Task<Guid> Create(string buyer, IReadOnlyList<Guid> ids, params CourseDefinition[] catalog) =>
        Send(Buyer(buyer, buyer), new CreatePendingOrder(ids), catalog);

    private async Task<TResult> Send<TResult>(ClaimsPrincipal buyer, IRequest<TResult> request, params CourseDefinition[] catalog)
    {
        var courses = new Mock<IQueryRepository<CourseDefinition>>(MockBehavior.Strict);
        courses.Setup(i => i.ListAsync(It.IsAny<ISpecification<CourseDefinition>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ISpecification<CourseDefinition> spec, CancellationToken _) => spec.Evaluate(catalog).ToList());

        var services = new ServiceCollection();
        services.AddSingleton(courses.Object);
        services.AddSingleton<IHttpContextAccessor>(new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = buyer }
        });
        services.AddScoped(_ => new OrderAppDbContext(_options));
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(CreatePendingOrder).Assembly));
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        try
        {
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
        }
        finally
        {
            scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = null;
        }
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
