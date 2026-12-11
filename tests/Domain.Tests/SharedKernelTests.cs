using Edu_Infinite.SharedKernel;
using Edu_Infinite.SharedKernel.Specifications;
using Edu_Infinite.SharedKernel.ValueObjects;
using NUnit.Framework;

namespace Domain.Tests;

public class SharedKernelTests
{
    private sealed class Item : BaseEntity<int> { }

    [Test]
    public void Pagination_filters_inactive_items_before_selecting_the_page()
    {
        var items = Enumerable.Range(1, 7)
            .Select(id => new Item { Id = id, IsActive = id != 2 }).ToArray();
        var result = new BasePaginationSpec<Item>(2, 2).Evaluate(items);
        Assert.That(result.Select(x => x.Id), Is.EqualTo(new[] { 4, 5 }));
    }

    [Test]
    public void Administrative_pagination_can_include_inactive_items()
    {
        var items = new[] { new Item { Id = 1, IsActive = false }, new Item { Id = 2 } };
        Assert.That(new BasePaginationSpec<Item>(1, 10, false).Evaluate(items), Has.Count.EqualTo(2));
    }

    [Test]
    public void Page_after_the_last_item_is_empty()
    {
        Assert.That(new BasePaginationSpec<Item>(2, 10).Evaluate(new[] { new Item() }), Is.Empty);
    }

    [Test]
    public void Equivalent_blob_locations_have_equal_values_and_hashes()
    {
        var first = new Blob("https://example.invalid/lessons/intro.mp4");
        var second = new Blob("https://example.invalid/lessons/intro.mp4");
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
            Assert.That(first.Name, Is.EqualTo("intro.mp4"));
            Assert.That(first.ToString(), Is.EqualTo("https://example.invalid/lessons/intro.mp4"));
        });
    }

    [TestCase("https://other.invalid/lessons/intro.mp4")]
    [TestCase("https://example.invalid/other/intro.mp4")]
    public void Different_blob_locations_are_not_equal(string location)
    {
        Assert.That(new Blob(location), Is.Not.EqualTo(new Blob("https://example.invalid/lessons/intro.mp4")));
    }

    [Test]
    public void Blob_is_not_equal_to_null_or_an_unrelated_type()
    {
        var blob = new Blob("https://example.invalid/lesson.pdf");
        Assert.Multiple(() =>
        {
            Assert.That(blob.Equals(null), Is.False);
            Assert.That(blob!.Equals("https://example.invalid/lesson.pdf"), Is.False);
        });
    }
}
