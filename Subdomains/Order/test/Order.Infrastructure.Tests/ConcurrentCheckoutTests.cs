using System.Collections.Concurrent;
using System.Data.Common;
using System.Security.Claims;
using Ardalis.Specification;
using Edu_Infinite.Course.Core.Aggregates.Constants;
using Edu_Infinite.Course.Core.Aggregates.Course;
using Edu_Infinite.Order.Core.Aggregates.Order;
using Edu_Infinite.Order.Core.Interfaces;
using Edu_Infinite.Order.Infrastructure.Commands;
using Edu_Infinite.Order.Infrastructure.Database;
using Edu_Infinite.Order.Infrastructure.Database.Repositories;
using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.ValueObjects;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;

namespace Order.Infrastructure.Tests;

public class ConcurrentCheckoutTests
{
    [Test]
    public async Task Two_concurrent_checkout_requests_return_the_same_owned_order_and_save_one_cart()
    {
        // A named in-memory database lets independent DbContexts and connections share only the test data.
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = $"checkout-{Guid.NewGuid():N}",
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            Pooling = false,
            DefaultTimeout = 10
        }.ToString();
        await using var anchor = new SqliteConnection(connectionString);
        await anchor.OpenAsync();

        var options = new DbContextOptionsBuilder<OrderAppDbContext>().UseSqlite(connectionString).Options;
        await using (var db = new OrderAppDbContext(options))
            await db.Database.EnsureCreatedAsync();

        var first = Course(12.34m);
        var second = Course(5.66m);
        var catalog = new[] { first, second };
        var courses = new Mock<IQueryRepository<CourseDefinition>>(MockBehavior.Strict);
        courses.Setup(repository => repository.ListAsync(It.IsAny<ISpecification<CourseDefinition>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ISpecification<CourseDefinition> spec, CancellationToken _) => spec.Evaluate(catalog).ToList());

        var gate = new TwoCheckoutWriters();
        var services = new ServiceCollection();
        services.AddHttpContextAccessor();
        services.AddSingleton(courses.Object);
        services.AddDbContext<OrderAppDbContext>(builder => builder.UseSqlite(connectionString).AddInterceptors(gate));
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddMediatR(config => config.RegisterServicesFromAssembly(typeof(CreatePendingOrder).Assembly));
        await using var provider = services.BuildServiceProvider();

        using var completion = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var requestId = Guid.NewGuid();
        var request = new CreatePendingOrder(requestId, [first.Id, second.Id]);

        var firstRequest = Task.Run(() => Send(provider, "synthetic-buyer", request, completion.Token));
        var secondRequest = Task.Run(() => Send(provider, "synthetic-buyer", request, completion.Token));
        var responses = await Task.WhenAll(firstRequest, secondRequest);

        Assert.Multiple(() =>
        {
            Assert.That(gate.Contexts.Count, Is.EqualTo(2), "Both requests must reach saving a new order.");
            Assert.That(gate.Contexts.Values.Distinct().Count(), Is.EqualTo(2), "Each request must have its own database connection.");
            Assert.That(responses.Select(r => r.OrderId).Distinct().Count(), Is.EqualTo(1));
            Assert.That(responses[0].OrderId, Is.Not.EqualTo(Guid.Empty));
            Assert.That(responses.Select(r => r.Replayed), Is.EquivalentTo(new[] { false, true }));
        });

        await using var check = new OrderAppDbContext(options);
        var saved = await check.Orders.Include(order => order.Items).SingleAsync();
        Assert.Multiple(() =>
        {
            Assert.That(saved.Id, Is.EqualTo(responses[0].OrderId));
            Assert.That(saved.CheckoutRequestId, Is.EqualTo(requestId));
            Assert.That(saved.TotalPrice, Is.EqualTo(18m));
            Assert.That(saved.PaymentTrackingNumber, Is.Null);
            Assert.That(saved.Items.Select(item => item.ItemId), Is.EquivalentTo(new[] { first.Id, second.Id }));
        });
        Assert.That(await check.OrderItems.CountAsync(), Is.EqualTo(2));

        var owner = await Send(provider, "synthetic-buyer", new GetPendingCheckoutOrder(saved.Id), completion.Token);
        Assert.That(owner, Is.EqualTo(new PendingCheckoutOrder(saved.Id, 18m)));
        Assert.That(await Send(provider, "different-synthetic-buyer", new GetPendingCheckoutOrder(saved.Id), completion.Token), Is.Null);
    }

    private static async Task<TResult> Send<TResult>(IServiceProvider provider, string subject,
        IRequest<TResult> request, CancellationToken cancellationToken)
    {
        await using var scope = provider.CreateAsyncScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim("iss", "https://identity.example.invalid"),
                new Claim(ClaimTypes.NameIdentifier, subject),
                new Claim(ClaimTypes.Name, "Synthetic Buyer")
            }, "synthetic-authentication"))
        };
        try
        {
            return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, cancellationToken);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    private static CourseDefinition Course(decimal price) =>
        new(Guid.NewGuid(), "Synthetic course", "Summary", "Description", price,
            new Blob("https://example.invalid/cover.png"), new Blob("https://example.invalid/intro.mp4"),
            Guid.NewGuid(), "synthetic-instructor", SkillLevel.BEGINNER);

    private sealed class TwoCheckoutWriters : SaveChangesInterceptor
    {
        private readonly TaskCompletionSource _bothReady = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ConcurrentDictionary<Guid, DbConnection> Contexts { get; } = new();

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            if (context.ChangeTracker.Entries<OrderDefinition>().Any(entry => entry.State == EntityState.Added))
            {
                // Neither request can commit until both have passed the lookup and reached their first save.
                Contexts.TryAdd(context.ContextId.InstanceId, context.Database.GetDbConnection());
                if (Contexts.Count == 2)
                    _bothReady.TrySetResult();

                await _bothReady.Task.WaitAsync(cancellationToken);
            }

            return result;
        }
    }
}
